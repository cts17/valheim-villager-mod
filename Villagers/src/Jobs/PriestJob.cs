using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Religious site and what happens there. A building sign set to Religious site (no roof needed) has a
    /// style: a Nordic shrine (the default) or a Church. The style only changes words: the Priest is called a Godi at a
    /// shrine, the gathering an Offering instead of a Service, and the greeting.
    ///
    ///  - Blessed: E on a Priest at work (or Ask for a blessing in your own Priest's panel), once a game day for each player.
    ///    For BlessMinutes you lose no skills if you die. Only from a Priest who has said that day's morning prayers (at the
    ///    Religious site, or the settlement stone when there's none), and
    ///    a new Priest says their first the morning after being given the job.
    ///  - The gathering: every GatherEvery days, in the first hour after waking, the residents walk to the site instead of
    ///    starting work. Each gains GatherCheer happiness; players standing at the site are blessed for free.
    ///  - At dusk the Priest holds a rite at the site, which raises the settlement's fallen for free (see Respawner).
    ///  - A steward heals residents SiteHealing times faster inside the site.
    /// </summary>
    internal static class Faith
    {
        public enum Style { Nordic = 0, Church = 1 }

        public sealed class Words
        {
            public string Site, Job, Gathering, Greeting;
            public string[] Sayings;
        }

        private static readonly Words s_nordic = new Words
        {
            Site = "Nordic shrine", Job = "Godi", Gathering = "Offering", Greeting = "Odin sees you, friend.",
            Sayings = new[]
            {
                "The All-father sees every hand that works.", "May the gods keep your hearth warm.", "Hail to those who sail the long road.",
                "Every rune has its hour. Wait for yours.", "Give to the gods, and the gods give back.",
            }
        };

        private static readonly Words s_church = new Words
        {
            Site = "Church", Job = "Priest", Gathering = "Service", Greeting = "Peace be with you.",
            Sayings = new[]
            {
                "Bless this house and all who work in it.", "Rest comes to the faithful.", "Be kind to one another today.",
                "Light a candle for the ones who fell.", "There is room at the table for everyone.",
            }
        };

        public static Words Titles(Style s) => s == Style.Church ? s_church : s_nordic;

        /// <summary>The settlement's Religious site sign, or null.</summary>
        public static RoleSign SiteSign(Vector3 center, float radius) => Settlement.For(center, radius).SignOf(RoleSign.Role.ReligiousSite);

        public static Style StyleIn(Vector3 center, float radius)
        {
            RoleSign s = SiteSign(center, radius);
            return s != null ? s.Style : Style.Nordic;
        }

        /// <summary>How many times faster a steward heals someone standing here.</summary>
        public static float HealingAt(Vector3 pos)
        {
            RoleSign b = RoleSign.Owning(pos);
            return b != null && b.CurrentRole == RoleSign.Role.ReligiousSite ? Mathf.Max(1f, VillagerConfig.SiteHealing.Value) : 1f;
        }

        /// <summary>
        /// The site's focal point: an item stand first, then a standing brazier or fire, then a table, else the sign. Its
        /// position and which way it faces.
        /// </summary>
        public static Vector3 Focal(RoleSign site, out Vector3 forward)
        {
            // looked for every 10 s, and again once something is built there: everyone at a gathering asks four times a second
            if (Time.time >= site.FocalUntil || (site.Focal == null && !ReferenceEquals(site.Focal, null)))
            {
                site.Focal = FindFocal(site);
                site.FocalUntil = Time.time + 10f;
            }
            Piece best = site.Focal;
            Transform t = best != null ? best.transform : site.transform;
            forward = t.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();
            return t.position;
        }

        private static Piece FindFocal(RoleSign site)
        {
            Piece best = null;
            int rank = int.MaxValue;
            foreach (Piece p in site.PiecesInside())
            {
                if (p == null) continue;
                string n = p.gameObject.name.ToLowerInvariant();
                int r = p.GetComponent<ItemStand>() != null ? 0 : n.Contains("brazier") ? 1 : p.GetComponent<Fireplace>() != null && !n.Contains("torch") && !n.Contains("sconce") ? 2
                      : n.Contains("table") ? 3 : int.MaxValue;
                if (r < rank) { rank = r; best = p; }
            }
            return best;
        }

        /// <summary>For the building window: whether anyone serves here, then how many fallen wait for the rite.</summary>
        public static void SiteFacts(Parts b, RoleSign site)
        {
            Words w = Titles(site.Style);
            SettlementBanner banner = SettlementBanner.FindCovering(site.transform.position);
            Vector3 c = banner != null ? banner.transform.position : site.transform.position;
            float r = banner != null ? banner.Range : 40f;
            bool priest = PriestJob.Present(c, r);
            b.Fact(w.Job, priest ? "At work" : "Nobody yet", priest ? (Color?)null : KitLook.Needs);
            int waiting = Roster.List.Count(e => e.Waiting && e.HasHome && Vector3.Distance(e.Home, c) < 3f);
            b.Fact("Fallen who wait for dusk", waiting > 0 ? waiting.ToString() : "None");
            if (!priest) b.Text("Give a villager the Priest's job.");
        }

        // ---------- the gathering ----------

        public static bool IsGatheringDay(int day) =>
            VillagerConfig.Gatherings.Value && VillagerConfig.GatherEvery.Value > 0 && day > 0 && day % VillagerConfig.GatherEvery.Value == 0;

        /// <summary>The first hour (a 24th of the day) after waking.</summary>
        public static bool InGatheringHour(float shift)
        {
            float f = Routine.DayFraction();
            float wake = VillagerConfig.WakeAt.Value + shift;
            return f >= wake && f < wake + 1f / 24f;
        }

        /// <summary>The day of the next gathering (today if it hasn't happened yet).</summary>
        public static int NextGathering()
        {
            int n = Mathf.Max(1, VillagerConfig.GatherEvery.Value);
            int today = Pastimes.Today;
            int next = today % n == 0 && today > 0 ? today : today + (n - today % n);
            if (next == today && Routine.DayFraction() >= VillagerConfig.WakeAt.Value + 1f / 24f) next += n;
            return next;
        }

        /// <summary>From the routine: true while this resident should be at the gathering instead of at work.</summary>
        public static bool GatheringNow(Villager v)
        {
            if (!Routine.Enabled || !v.HasHome || v.IsDown) return false;
            if (!IsGatheringDay(Pastimes.Today) || !InGatheringHour(Traits.DayShift(v))) return false;
            if (v.InCombat) return false;
            return SiteSign(v.Center, v.Radius) != null && PriestJob.AnyWho(v.Center, v.Radius, MayPray);
        }

        private static readonly int K_Gathered = "vlg_gathered".GetStableHashCode(); // the day this villager last had the gathering's cheer
        private static readonly Dictionary<int, float> s_nextAct = new Dictionary<int, float>();

        /// <summary>Walks to the site and stays for the hour; the Priest leads. Returns the status to show.</summary>
        public static string Gather(Villager v, float dt)
        {
            RoleSign site = SiteSign(v.Center, v.Radius);
            if (site == null) return "gathering";
            Words w = Titles(site.Style);
            Vector3 at = Focal(site, out Vector3 fwd);
            bool leads = v.Holds(Villager.JobType.Priest) && PriestJob.IsLeader(v);
            uint id = v.Zdo.m_uid.ID;
            Vector3 spot = leads ? at + fwd * 1.3f
                : at + Quaternion.Euler(0f, (id % 9) * 25f - 100f, 0f) * fwd * (3.5f + (id % 3) * 1.2f);
            if (!Faith.At(v, spot))
            {
                if (v.m_pose.Active) v.m_pose.Release(true);
                v.MoveTo(spot, 0.9f, dt);
                return $"going to the {w.Gathering}";
            }
            v.StopMoving();
            v.Face(leads ? spot - at : at - v.transform.position);
            if (v.IsRunHere)
            {
                int today = Pastimes.Today;
                if (v.Zdo.GetInt(K_Gathered, -1) != today)
                {
                    v.Zdo.Set(K_Gathered, today);
                    if (v.Holds(Villager.JobType.Priest) && MayPray(v)) v.Zdo.Set(K_Prayed, today); // the gathering is the morning prayers
                    if (VillagerConfig.GatherCheer.Value > 0f) Needs.RPC_Cheer(v, VillagerConfig.GatherCheer.Value);
                    if (!leads) Emotes.Play(v, "kneel");
                    if (leads) Saga.Note(v.HomePos, $"{v.FullName} led the {w.Gathering}");
                }
                int key = v.GetInstanceID();
                if (leads && (!s_nextAct.TryGetValue(key, out float next) || Time.time >= next))
                {
                    s_nextAct[key] = Time.time + Random.Range(20f, 35f);
                    Speech.Chat(v, w.Sayings[Random.Range(0, w.Sayings.Length)]);
                }
            }
            return leads ? $"leading the {w.Gathering}" : $"at the {w.Gathering}";
        }

        /// <summary>Standing at this spot, going by the floor: the focal point itself may be a stand or a table higher up.</summary>
        internal static bool At(Villager v, Vector3 spot)
        {
            Vector3 d = v.transform.position - spot;
            float up = Mathf.Abs(d.y);
            d.y = 0f;
            return d.magnitude <= 1.4f && up < 2.5f;
        }

        // ---------- the morning prayers ----------

        private static readonly int K_Prayed = "vlg_prayed_day".GetStableHashCode();       // the day this Priest last said them
        private static readonly int K_FirstPrayers = "vlg_first_prayers".GetStableHashCode(); // a new Priest: the first day they can
        private const float PrayerSeconds = 45f;

        private class Prayer { public float Said, LastTick; public bool Kneeling; public int Day; }
        private static readonly Dictionary<ZDOID, Prayer> s_prayers = new Dictionary<ZDOID, Prayer>();

        /// <summary>
        /// On the game that runs the villager, just before their job changes: someone made a Priest during the day has
        /// missed the morning, so nobody can be made one for a quick blessing and then sent back to their own work.
        /// </summary>
        internal static void JobSet(ZDO z, int job)
        {
            if (job != (int)Villager.JobType.Priest) return;
            z.Set(K_FirstPrayers, DayRules.FirstPrayers(Pastimes.Today, Routine.DayFraction(), VillagerConfig.WakeAt.Value + Traits.DayShift(Traits.Of(z))));
        }

        /// <summary>A Priest since before this morning.</summary>
        public static bool MayPray(Villager v) => v.Zdo.GetInt(K_FirstPrayers, 0) <= Pastimes.Today;

        /// <summary>
        /// Said today's morning prayers: seen to it, or the hour for them is past. A Priest does it every morning, also
        /// when nobody is there and the settlement isn't running, so all that counts then is that they were one already.
        /// </summary>
        public static bool HasPrayed(Villager v) => MayPray(v) && (v.Zdo.GetInt(K_Prayed, -1) == Pastimes.Today
            || DayRules.PrayersOver(Routine.DayFraction(), VillagerConfig.WakeAt.Value + Traits.DayShift(v)));

        private static Prayer PrayerOf(Villager v)
        {
            ZDOID id = v.Zdo.m_uid;
            if (!s_prayers.TryGetValue(id, out Prayer p)) s_prayers[id] = p = new Prayer();
            if (p.Day != Pastimes.Today) { p.Day = Pastimes.Today; p.Said = 0f; p.Kneeling = false; }
            return p;
        }

        /// <summary>From the routine: the first thing a Priest does in the day, in the first hour after waking.</summary>
        public static bool PrayersDue(Villager v)
        {
            return v.IsRunHere && v.HasHome && !v.IsDown && !v.InCombat && MayPray(v) && !HasPrayed(v);
        }

        /// <summary>Walks to the Religious site, or the settlement stone when there is none, and kneels there until the prayers are said. Returns the status to show.</summary>
        public static string Pray(Villager v, float dt)
        {
            RoleSign site = SiteSign(v.Center, v.Radius);
            Prayer p = PrayerOf(v);
            if (Time.time - p.LastTick > 3f) p.Kneeling = false; // something came between: kneel again
            p.LastTick = Time.time;
            Vector3 at, fwd;
            if (site != null) at = Focal(site, out fwd);
            else at = Stone(v, out fwd);
            Vector3 spot = PriestJob.Spot(v, at, fwd, PriestJob.IsLeader(v));
            if (!Faith.At(v, spot))
            {
                if (v.m_pose.Active) v.m_pose.Release(true);
                p.Kneeling = false;
                v.MoveTo(spot, 0.9f, dt);
                return "going to say the morning prayers";
            }
            v.StopMoving();
            v.Face(at - v.transform.position);
            if (!p.Kneeling) { p.Kneeling = true; Emotes.Play(v, "kneel", PrayerSeconds - p.Said); }
            p.Said += dt;
            if (p.Said < PrayerSeconds) return "saying the morning prayers";
            v.Zdo.Set(K_Prayed, Pastimes.Today);
            Emotes.Stop(v);
            return "said the morning prayers";
        }

        private static Vector3 Stone(Villager v, out Vector3 forward)
        {
            SettlementBanner b = SettlementBanner.FindAtHome(v.HomePos);
            forward = b != null ? b.transform.forward : Vector3.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude < 0.01f ? Vector3.forward : forward.normalized;
            return b != null ? b.transform.position : v.HomePos;
        }

        /// <summary>Why this Priest can't bless anyone yet, or null when they can.</summary>
        private static string NotYet(Villager priest)
        {
            if (HasPrayed(priest)) return null;
            if (!MayPray(priest)) return "Blessings start tomorrow";
            return "After morning prayers";
        }

        private static float s_playerCheck;

        /// <summary>From Plugin.Update on your game: standing at a site during its gathering blesses you, free.</summary>
        public static void PlayerTick(Player p)
        {
            if (Time.time < s_playerCheck) return;
            s_playerCheck = Time.time + 2f;
            if (!IsGatheringDay(Pastimes.Today) || !InGatheringHour(0f) || BlessedToday(p)) return;
            SettlementBanner b = SettlementBanner.FindCovering(p.transform.position);
            if (b == null) return;
            RoleSign site = SiteSign(b.transform.position, b.Range);
            if (site == null || !PriestJob.AnyWho(b.transform.position, b.Range, HasPrayed)) return;
            Vector3 at = Focal(site, out _);
            if (Vector3.Distance(p.transform.position, at) > 12f && !site.Covers(p.transform.position)) return;
            Words w = Titles(site.Style);
            Apply(p);
            p.Message(MessageHud.MessageType.Center, $"You joined the {w.Gathering}. Blessed {VillagerConfig.BlessMinutes.Value:0} min: no skill loss");
        }

        // ---------- Blessed ----------

        public const string EffectName = "VLG_Blessed";
        private const string K_BlessDay = "vlg_blessed_day"; // on the player: the game day of their last blessing
        private static StatusEffect s_effect;
        private static float s_until;

        /// <summary>Plugin.Awake: the Blessed status effect, shown with the others.</summary>
        public static void RegisterEffect()
        {
            s_effect = ScriptableObject.CreateInstance<StatusEffect>();
            s_effect.name = EffectName;
            s_effect.m_name = "Blessed";
            s_effect.m_tooltip = "No skill loss";
            s_effect.m_ttl = 20f * 60f;
            Jotunn.Managers.ItemManager.Instance.AddStatusEffect(new Jotunn.Entities.CustomStatusEffect(s_effect, false));
        }

        public static bool BlessedToday(Player p) =>
            p != null && p.m_customData != null && p.m_customData.TryGetValue(K_BlessDay, out string d) && d == Pastimes.Today.ToString(CultureInfo.InvariantCulture);

        public static bool IsBlessed(Player p)
        {
            if (p == null) return false;
            if (p == Player.m_localPlayer && Time.time < s_until) return true;
            try { return s_effect != null && p.GetSEMan().GetStatusEffect(s_effect.NameHash()) != null; }
            catch { return false; }
        }

        /// <summary>E on a Priest at work (or the Priest's panel button): once a game day for each player.</summary>
        public static void Bless(Player p, Villager priest)
        {
            if (p == null) return;
            Words w = Titles(priest != null ? StyleIn(priest.Center, priest.Radius) : Style.Nordic);
            if (priest != null && (priest.CurrentMode != Villager.Mode.Work || priest.IsDown || priest.InCombat))
            {
                p.Message(MessageHud.MessageType.Center, $"{priest.VName} can't bless anyone right now");
                return;
            }
            if (BlessedToday(p))
            {
                p.Message(MessageHud.MessageType.Center, "Blessed already today");
                return;
            }
            string notYet = priest != null ? NotYet(priest) : null;
            if (notYet != null)
            {
                p.Message(MessageHud.MessageType.Center, notYet);
                return;
            }
            Apply(p);
            if (priest != null)
            {
                Speech.Say(priest, w.Greeting);
                priest.m_ai.LookAt(p.transform.position);
            }
            p.Message(MessageHud.MessageType.Center, $"{w.Greeting} Blessed {VillagerConfig.BlessMinutes.Value:0} min: no skill loss");
        }

        private static void Apply(Player p)
        {
            float seconds = Mathf.Max(60f, VillagerConfig.BlessMinutes.Value * 60f);
            if (p.m_customData != null) p.m_customData[K_BlessDay] = Pastimes.Today.ToString(CultureInfo.InvariantCulture);
            if (p == Player.m_localPlayer) s_until = Time.time + seconds;
            if (s_effect == null) return;
            try
            {
                SEMan seman = p.GetSEMan();
                if (s_effect.m_icon == null) s_effect.m_icon = VillagerIcons.Find("Thunderstone|TrophyEikthyr|SurtlingCore");
                s_effect.m_ttl = seconds;
                StatusEffect have = seman.GetStatusEffect(s_effect.NameHash());
                if (have != null) { have.m_ttl = seconds; have.ResetTime(); return; }
                seman.AddStatusEffect(s_effect, true);
            }
            catch (System.Exception e) { VLog.Once("blessed-se", "The Blessed effect couldn't be shown (the blessing still works): " + e.Message); }
        }

        /// <summary>A world left or joined: the timer belongs to the last character.</summary>
        internal static void ResetWorld() { s_until = 0f; s_nextAct.Clear(); s_prayers.Clear(); }
    }

    /// <summary>While Blessed, dying lowers no skills.</summary>
    [HarmonyPatch(typeof(Skills), nameof(Skills.OnDeath))]
    internal static class Skills_OnDeath_Blessed
    {
        private static bool Prefix(Skills __instance)
        {
            Player p = __instance.m_player;
            if (p == null || !Faith.IsBlessed(p)) return true;
            p.Message(MessageHud.MessageType.TopLeft, "You were blessed: no skills were lost");
            return false;
        }
    }

    /// <summary>
    /// The Priest (Godi at a Nordic shrine). Tends the Religious site: keeps its fires lit from the settlement's
    /// chests (the site's own first), then stands at its focal point. Players get a blessing from them (Faith.Bless); they
    /// lead the gathering every few mornings, read the omens at dusk in place of the steward, and hold the dusk rite that
    /// raises the settlement's fallen. With more than one Priest, the one with the lowest id leads and the others tend.
    /// </summary>
    internal class PriestJob : VillagerJob
    {
        public PriestJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Priest;
        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.ReligiousSite, RoleSign.Role.Storehouse };

        private Fireplace m_fire;
        private float m_lookAt, m_actAt;

        protected override bool Busy => m_fire != null;
        protected override string BusyWith => m_fire != null ? "the site's fire" : "the site";

        /// <summary>True when this settlement has a Priest at work.</summary>
        public static bool Present(Vector3 center, float radius) =>
            Requests.Around(center, radius).Any(v => v.CurrentMode == Villager.Mode.Work && v.Holds(Villager.JobType.Priest) && !v.IsDown);

        /// <summary>True when this settlement has a Priest at work of whom this holds.</summary>
        public static bool AnyWho(Vector3 center, float radius, System.Func<Villager, bool> holds) =>
            Requests.Around(center, radius).Any(v => v.CurrentMode == Villager.Mode.Work && v.Holds(Villager.JobType.Priest) && !v.IsDown && holds(v));

        /// <summary>Where a Priest stands at the site: the leader before its focal point, the others round it.</summary>
        internal static Vector3 Spot(Villager v, Vector3 at, Vector3 fwd, bool leads) =>
            leads ? at + fwd * 1.3f : at + Quaternion.Euler(0f, 70f + (v.Zdo.m_uid.ID % 3) * 60f, 0f) * fwd * 2.4f;

        /// <summary>A Priest who can see to it now: not at another job this evening, nor in bed after the night watch.</summary>
        internal static bool Serves(Villager v) => v.Holds(Villager.JobType.Priest)
            && (v.OnDuty(Villager.JobType.Priest) || v.Phase == Routine.Phase.Evening || v.Part == ShiftRules.Part.Day && v.Phase == Routine.Phase.Work);

        /// <summary>The Priest with the lowest id leads the gathering and the rite (one new today only when there's no other); the others only tend.</summary>
        public static bool IsLeader(Villager v)
        {
            ZDOID me = v.Zdo.m_uid;
            bool settled = Faith.MayPray(v);
            foreach (Villager o in Requests.Around(v.Center, v.Radius))
            {
                if (o == v || o.CurrentMode != Villager.Mode.Work || !Serves(o) || o.IsDown) continue;
                bool other = Faith.MayPray(o);
                if (other != settled) { if (other) return false; continue; }
                ZDOID id = o.Zdo.m_uid;
                if (id.UserID < me.UserID || (id.UserID == me.UserID && id.ID < me.ID)) return false;
            }
            return true;
        }

        public override void Tick(float dt)
        {
            RoleSign site = Faith.SiteSign(V.Center, V.Radius);
            if (site == null) { Idle("no Religious site: hang a building sign in it and choose Religious site", dt); return; }
            Faith.Words w = Faith.Titles(site.Style);
            if (V.Part == ShiftRules.Part.Evening) // on duty in the evening: the omens and the dusk rite, as for one with the evening off
            {
                Omens.Evening(V);
                if (Rite(V, dt, out string rite)) { V.SetStatus(rite); Progress(); return; }
            }
            if (TendFire(site, dt, w)) return;

            Vector3 at = Faith.Focal(site, out Vector3 fwd);
            bool leads = IsLeader(V);
            Vector3 spot = Spot(V, at, fwd, leads);
            Go g = GoTo(site, spot, 1.2f, dt, false);
            if (g == Go.GaveUp) { Idle($"can't reach the {w.Site.ToLowerInvariant()}", dt); return; }
            if (g != Go.Arrived) { V.SetStatus($"going to the {w.Site.ToLowerInvariant()}"); return; }
            V.StopMoving();
            V.Face(leads ? fwd : at - V.transform.position);
            V.SetStatus(leads ? $"keeping the {w.Site.ToLowerInvariant()}" : $"helping at the {w.Site.ToLowerInvariant()}");
            Progress();
            if (!V.IsRunHere || Time.time < m_actAt) return;
            m_actAt = Time.time + Random.Range(60f, 120f);
            if (Random.value < 0.5f) Emotes.Play(V, "kneel");
            else if (Players.AnyWithin(V.transform.position, 12f)) Speech.Chat(V, w.Sayings[Random.Range(0, w.Sayings.Length)]);
        }

        /// <summary>A fire, brazier or torch at the site that has gone out: fuel from the chests, then into it.</summary>
        private bool TendFire(RoleSign site, float dt, Faith.Words w)
        {
            if (m_fire != null && (!m_fire || !Refuel.Dead(Fuel(m_fire)))) m_fire = null;
            if (m_fire == null)
            {
                if (Time.time < m_lookAt) return false;
                m_lookAt = Time.time + 10f;
                foreach (Piece p in site.PiecesInside())
                {
                    Fireplace f = p != null ? p.GetComponent<Fireplace>() : null;
                    if (f == null || f.m_fuelItem == null || f.m_nview == null || !f.m_nview.IsValid() || !Free(f)) continue;
                    if (Refuel.Dead(Fuel(f)) && f.m_maxFuel >= 1f) { m_fire = f; break; }
                }
                if (m_fire == null) return false;
            }
            string fuel = m_fire.m_fuelItem.m_itemData.m_shared.m_name;
            int need = Mathf.Max(1, Mathf.FloorToInt(m_fire.m_maxFuel - Fuel(m_fire)));
            if (V.Pack.CountItems(fuel) <= 0)
            {
                if (FetchSiteFuel(dt, fuel, need)) return true;
                Ignore(m_fire, 120f);
                JobReport.Problem(V, $"the {Loc.Of(m_fire.m_name)} at the {w.Site.ToLowerInvariant()} is out: {NoneOf(fuel)}", false);
                m_fire = null;
                return false;
            }
            V.SetStatus($"lighting the {Loc.Of(m_fire.m_name)}");
            Go g = GoTo(m_fire, m_fire.transform.position, 2.2f, dt);
            if (g == Go.GaveUp) { Ignore(m_fire, 120f); m_fire = null; return false; }
            if (g != Go.Arrived) return true;
            int n = Mathf.Min(V.Pack.CountItems(fuel), need);
            for (int i = 0; i < n; i++) m_fire.m_nview.InvokeRPC("RPC_AddFuel");
            if (n > 0) { V.Pack.RemoveItem(fuel, n); Progress(); WorkLog.Add(V, "#lit", 1); }
            m_fire = null;
            return true;
        }

        private Container m_fuelChest;

        /// <summary>The site's own chests first, then any settlement chest.</summary>
        private bool FetchSiteFuel(float dt, string fuel, int need)
        {
            bool Same(ItemDrop.ItemData it) => it.m_shared.m_name == fuel;
            if (m_fuelChest == null || !ChestUtil.IsUsableChest(m_fuelChest))
                m_fuelChest = Here.ChestsIn(RoleSign.Role.ReligiousSite).FirstOrDefault(c => !IsIgnored(c) && c.GetInventory().CountItems(fuel) > 0 && StockControl.Spare(Here, fuel) > 0);
            if (m_fuelChest == null) return FetchFromChests(dt, fuel, need);
            V.SetStatus($"fetching {Loc.Of(fuel)} for the fire");
            Go g = GoTo(m_fuelChest, m_fuelChest.transform.position, 2f, dt);
            if (g == Go.GaveUp) { Ignore(m_fuelChest, 120f); m_fuelChest = null; return true; }
            if (g != Go.Arrived) return true;
            if (ChestUtil.Take(m_fuelChest, V.Pack, Same, need) > 0) Progress();
            m_fuelChest = null;
            return true;
        }

        private static float Fuel(Fireplace f) => f.m_nview != null && f.m_nview.GetZDO() != null ? f.m_nview.GetZDO().GetFloat(ZDOVars.s_fuel, 0f) : 0f;

        // ---------- the dusk rite ----------

        private static readonly int K_RiteDay = "vlg_rite_day".GetStableHashCode();

        /// <summary>
        /// From the evening routine: once each evening the leading Priest walks to the site's focal point and holds the
        /// rite (a new Priest not before their first morning prayers), which raises the settlement's fallen. True while it's under way (the status says what's happening).
        /// </summary>
        public static bool Rite(Villager v, float dt, out string status)
        {
            status = "";
            if (!VillagerConfig.PaidRaising.Value || !v.IsRunHere || !v.HasHome || v.InCombat) return false;
            int today = Pastimes.Today;
            if (v.Zdo.GetInt(K_RiteDay, -1) == today || !Faith.HasPrayed(v) || !IsLeader(v)) return false;
            RoleSign site = Faith.SiteSign(v.Center, v.Radius);
            if (site == null) return false;
            Faith.Words w = Faith.Titles(site.Style);
            Vector3 at = Faith.Focal(site, out Vector3 fwd);
            Vector3 spot = at + fwd * 1.3f;
            if (!Faith.At(v, spot))
            {
                if (v.m_pose.Active) v.m_pose.Release(true);
                v.MoveTo(spot, 0.9f, dt);
                status = $"evening: going to the {w.Site.ToLowerInvariant()} for the dusk rite";
                return true;
            }
            v.StopMoving();
            v.Face(at - v.transform.position);
            v.Zdo.Set(K_RiteDay, today);
            Emotes.Play(v, "kneel");
            Speech.Say(v, site.Style == Faith.Style.Church ? "Rise, all who fell in our service." : "Rise, you who fell. The All-father sends you back.");
            SettlementBanner b = SettlementBanner.FindAtHome(v.HomePos);
            if (b != null) Respawner.AskRite(b.transform.position, b.Range);
            status = "evening: holding the dusk rite";
            return true;
        }
    }
}
