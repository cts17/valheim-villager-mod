using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Villagers talk, on the game that runs them. Each looks round about every two seconds and may:
    ///
    /// - greet a player who comes within 6 m by name, turning to them with a wave, and call after one who leaves;
    /// - talk with one or two others near them (each at most every ChatterSeconds): about the settlement's saga, the weather, their work, each
    ///   other. With time on their hands they stop and face each other; at work side by side they talk over it; passing by, a word.
    ///   Rivals only snipe. Companions out with you talk on the road;
    /// - say something to themselves, about how they are or what they're doing;
    /// - shift about while standing: stretch, flex, count, shiver, by their traits, mood and the weather;
    /// - remark on what changes: morning, the end of work, the weather, a new biome, dusk, a boss, you badly hurt.
    ///
    /// Only one talk or remark at a time within earshot, with a quiet spell after it for each player who heard it
    /// (Speech.MayChat), and only with a player near enough to hear. What there is to say
    /// is in LineBook, picked by the facts of the moment and not repeated soon; reactions to events are in Reactions.
    /// "Hungry" and "No bed" float over a resident who lacks them, on each game near enough, taking turns with what they say.
    /// Our own code; the idea of villagers who gossip about what happened is common to colony games.
    /// </summary>
    internal static class Chatter
    {
        private class Seen { public float NextHail, NearSince = -1f, LastNear = -1f; }
        private static readonly Dictionary<long, Seen> s_seen = new Dictionary<long, Seen>();  // by villager and player
        private static readonly Dictionary<long, float> s_hailedAt = new Dictionary<long, float>(); // by player: one greeting at a time
        private static readonly Dictionary<string, float> s_once = new Dictionary<string, float>(); // things said once a while for a whole party
        private static float s_lookAt, s_tagAt;
        private static string s_sky;          // null: not known yet
        private static int s_skyLeft;         // remarks left about the change
        private static float s_skyUntil;

        internal static void ResetWorld()
        {
            s_seen.Clear(); s_hailedAt.Clear(); s_once.Clear();
            s_sky = null; s_skyLeft = 0;
            Speech.ResetWorld(); Talks.ResetWorld(); Reactions.ResetWorld();
        }

        /// <summary>The Liveliness setting: 2 is twice as much small talk.</summary>
        internal static float Liveliness => Mathf.Clamp(VillagerConfig.Liveliness.Value, 0.1f, 5f);

        internal static void Tick()
        {
            Talks.Tick();
            if (Time.time >= s_tagAt) { s_tagAt = Time.time + 3f; NeedTags(); }
            if (Time.time < s_lookAt) return;
            s_lookAt = Time.time + 0.25f;
            Reactions.WatchPlayers();
            WatchSky();
            for (int i = 0; i < Villager.Instances.Count; i++)
            {
                Villager v = Villager.Instances[i];
                if (v == null || !v.IsValid || !v.IsRunHere || Time.time < v.m_social.NextLook) continue;
                v.m_social.NextLook = Time.time + Random.Range(1.6f, 2.4f);
                try { Look(v); }
                catch (System.Exception e) { VLog.Once("chatter", "A villager couldn't chat: " + e.Message); }
            }
        }

        private static void Look(Villager v)
        {
            Social me = v.m_social;
            if (!Social.Usable(v)) { me.FightFrom = -1f; me.StoodSince = -1f; return; }
            bool heard = Social.Heard(v.transform.position);
            bool wild = v.CurrentMode == Villager.Mode.Wild;
            if (!wild) Fights(v, heard);
            if (heard && v.CurrentMode == Villager.Mode.Follow) Road(v);
            if (v.InCombat) return;
            if (!wild) Hours(v, heard);
            if (Social.Occupied(v) || Talks.Talking(v)) return;
            if (v.HasHome && v.CurrentMode == Villager.Mode.Work && RaidAlarm.On(v.Center, v.Radius)) return;
            if (heard)
            {
                if (VillagerConfig.Greetings.Value && Hello(v)) return;
                if (VillagerConfig.Reactions.Value && s_skyLeft > 0 && Time.time < s_skyUntil && Reactions.Remark(v, "weather", null, null, s_sky)) { s_skyLeft--; return; }
            }
            if (wild) return;
            if (VillagerConfig.Chatter.Value && Talk(v, heard)) return;
            if (!heard) return;
            if (VillagerConfig.Chatter.Value && Mutter(v)) return;
            if (VillagerConfig.Fidgets.Value) Fidget(v);
        }

        /// <summary>True once every so many seconds for this key.</summary>
        private static bool Once(string key, float seconds)
        {
            if (s_once.TryGetValue(key, out float next) && Time.time < next) return false;
            if (s_once.Count > 500) s_once.Clear();
            s_once[key] = Time.time + seconds;
            return true;
        }

        // ---------- what changes ----------

        private static void WatchSky()
        {
            string now = Social.Sky();
            if (now == s_sky) return;
            string was = s_sky;
            s_sky = now;
            // clearing up is only news after bad weather
            bool news = was != null && now.Length > 0 && (now != "clear" || was == "rain" || was == "storm" || was == "snow");
            s_skyLeft = news && Once("sky:" + now, 180f) ? 2 : 0;
            s_skyUntil = Time.time + 45f;
        }

        private static void Fights(Villager v, bool heard)
        {
            Social me = v.m_social;
            if (v.InCombat)
            {
                if (me.FightFrom < 0f) me.FightFrom = Time.time;
                me.FoughtAt = Time.time;
                me.StoodSince = -1f;
                return;
            }
            if (me.FightFrom < 0f || Time.time - me.FoughtAt < 2.5f) return;
            bool fight = me.FoughtAt - me.FightFrom >= 5f; // not just a look at something passing
            me.FightFrom = -1f;
            if (fight && heard) Reactions.FightOver(v);
        }

        /// <summary>Getting up, and the end of the working day.</summary>
        private static void Hours(Villager v, bool heard)
        {
            Social me = v.m_social;
            if (v.CurrentMode != Villager.Mode.Work || !Routine.Enabled) { me.Phase = -1; return; }
            var now = Routine.PhaseOf(v);
            int was = me.Phase;
            me.Phase = (int)now;
            if (was < 0 || was == (int)now || !heard || !VillagerConfig.Reactions.Value) return;
            if (was == (int)Routine.Phase.Sleep && now == Routine.Phase.Work && v.Part == ShiftRules.Part.Day && Random.value < 0.6f)
                Talks.Later(Random.Range(2f, 5f), () => Reactions.Remark(v, "wake"));
            else if (was == (int)Routine.Phase.Work && now == Routine.Phase.Evening && Random.value < 0.5f)
                Reactions.Remark(v, "dayend");
        }

        /// <summary>Out with you: a new biome, nightfall, a boss, and you badly hurt.</summary>
        private static void Road(Villager v)
        {
            Social me = v.m_social;
            string biome = Social.BiomeAt(v.transform.position);
            string from = me.Biome;
            me.Biome = biome;
            float day = Routine.DayFraction();
            bool night = day >= 0.76f || day < 0.22f, fell = night && me.NightKnown && !me.Night;
            me.Night = night;
            me.NightKnown = true;
            if (!VillagerConfig.CompanionBanter.Value) return;

            Player p = v.FindOwnerPlayer();
            if (p == null || p.IsDead() || Vector3.Distance(p.transform.position, v.transform.position) > 30f) return;
            string who = v.OwnerId.ToString();
            Vector3 at = v.transform.position;
            if (v.InCombat && p.GetHealthPercentage() < 0.3f && Once("hurt:" + who, 60f)) { Reactions.Remark(v, "ownerhurt"); return; }
            List<Nearby.Entry> all = Nearby.All;
            for (int i = 0; i < all.Count; i++)
            {
                Character c = all[i].C;
                if (all[i].Player || all[i].Villager || c == null || (all[i].Pos - at).sqrMagnitude > 2025f || !c.IsBoss() || c.IsDead()) continue;
                if (Once("boss:" + who, 300f)) Reactions.Remark(v, "boss");
                return;
            }
            if (v.InCombat) return;
            if (from != null && from != biome && Once("biome:" + who + biome, 600f)) { Reactions.Remark(v, "biome", null, null, "biome:" + biome); return; }
            if (fell && !Character.InInterior(at) && Once("dusk:" + who, 600f)) Reactions.Remark(v, "dusk");
        }

        // ---------- hello and goodbye ----------

        private static bool Hello(Villager v)
        {
            if (v.CurrentMode == Villager.Mode.Follow) return false;
            foreach (Player p in Player.GetAllPlayers())
            {
                if (p == null || p.IsDead()) continue;
                float d = Vector3.Distance(p.transform.position, v.transform.position);
                if (d > 25f) continue;
                long pid = p.GetPlayerID(), key = ((long)v.Zdo.m_uid.ID << 32) ^ pid;
                if (!s_seen.TryGetValue(key, out Seen seen))
                {
                    if (d > 6f) continue;
                    if (s_seen.Count > 5000) s_seen.Clear();
                    s_seen[key] = seen = new Seen();
                }
                bool away = seen.LastNear >= 0f && Time.time - seen.LastNear > 1200f;
                if (d <= 7f)
                {
                    if (seen.NearSince < 0f) seen.NearSince = Time.time;
                    seen.LastNear = Time.time;
                }
                else if (d > 10f && seen.NearSince >= 0f)
                {
                    bool stayed = Time.time - seen.NearSince > 20f;
                    seen.NearSince = -1f;
                    if (stayed && Random.value < 0.35f && Leaving(p, v) && Once("bye:" + pid, 90f) && Speak(v, p, "bye", away)) return true;
                    continue;
                }
                if (d > 6f) continue;
                bool quiet = Speech.MayChat(v.transform.position);
                if (Time.time >= seen.NextHail && quiet && !(s_hailedAt.TryGetValue(pid, out float last) && Time.time - last < 20f)) // a crowd doesn't all speak at once
                {
                    if (!Speak(v, p, "greet", away)) continue;
                    seen.NextHail = Time.time + Mathf.Max(1f, VillagerConfig.GreetMinutes.Value) * 60f;
                    s_hailedAt[pid] = Time.time;
                    return true;
                }
                // greeted already: a glance as you go by
                if (d < 5f && Time.time >= v.m_social.NextGlance && Social.Free(v) && Social.Standing(v))
                {
                    v.m_social.NextGlance = Time.time + Random.Range(25f, 60f);
                    v.m_social.Hold(Random.Range(1.2f, 2.5f), p.transform);
                    return false;
                }
            }
            return false;
        }

        private static bool Leaving(Player p, Villager v)
        {
            Vector3 vel = p.GetVelocity();
            vel.y = 0f;
            return vel.magnitude > 1f && Vector3.Dot(vel, p.transform.position - v.transform.position) > 0f;
        }

        private static bool Speak(Villager v, Player p, string category, bool away)
        {
            var extra = new List<string>();
            if (v.IsMine(p)) extra.Add("owner");
            if (away) extra.Add("longaway");
            if (p.GetHealthPercentage() < 0.35f) extra.Add("p:hurt");
            bool wild = v.CurrentMode == Villager.Mode.Wild;
            if (wild && category != "greet") return false;
            HashSet<string> f = Social.Facts(v);
            foreach (string e in extra) f.Add(e);
            if (!Reactions.Remark(v, category, wild ? null : new Dictionary<string, string> { ["p"] = p.GetPlayerName() }, extra.ToArray(), Collector.Is(v) ? "collector" : v.IsResident ? "resident" : wild ? "wild" : null)) return false;
            if (Social.Free(v) || (Social.Still(v) && !v.m_social.Stopped && Time.time >= v.HurryUntil)) v.m_social.Hold(3f, p.transform);
            Talks.Later(0.4f, () => Social.Gesture(v, category == "bye" ? "wave" : EmoteRules.Greeting(f, Talks.Rng)));
            return true;
        }

        // ---------- talk ----------

        private static bool Together(Villager v, Villager o) =>
            v.CurrentMode == Villager.Mode.Follow ? o.CurrentMode == Villager.Mode.Follow && o.OwnerId == v.OwnerId
            : o.CurrentMode == Villager.Mode.Work && o.HasHome && Vector3.Distance(o.HomePos, v.HomePos) < 1f;

        private static bool CanChat(Villager o) =>
            Social.Usable(o) && !o.InCombat && !Social.Occupied(o) && !Talks.Talking(o) && !o.m_social.Held;

        private static bool Talk(Villager v, bool heard)
        {
            bool road = v.CurrentMode == Villager.Mode.Follow;
            if (road ? !VillagerConfig.CompanionBanter.Value : v.CurrentMode != Villager.Mode.Work || !v.HasHome) return false;
            Social me = v.m_social;
            if (Time.time < me.NextTalk || me.Held) return false;
            Vector3 at = v.transform.position;
            float reach = road ? Formation.TalkReach : 5f;
            List<Villager> near = Villager.Instances.Where(o => o != null && o != v && o.IsValid && Together(v, o) && CanChat(o)
                    && Vector3.Distance(o.transform.position, at) < reach && Mathf.Abs(o.transform.position.y - at.y) < (road ? 4f : 2f) && Time.time >= o.m_social.NextTalk)
                .OrderBy(o => Vector3.Distance(o.transform.position, at) - (Bonds.IsFriend(v, o) ? 2f : 0f)).Take(2).ToList();
            if (near.Count == 0) return false;
            Villager other = near[0];
            float gap = Mathf.Max(30f, VillagerConfig.ChatterSeconds.Value) / Liveliness;
            void Wait(Villager x) => x.m_social.NextTalk = Time.time + gap * Random.Range(0.8f, 1.3f);
            if (!heard) // nobody to hear it, but it brings them closer (or not) all the same
            {
                Wait(v); Wait(other);
                Bonds.Shared(v, other, Bonds.Event.Talk);
                return true;
            }
            if (!Speech.MayChat(at)) return false;

            HashSet<string> f = Social.Facts(v);
            bool time = Social.Free(v) && Social.Free(other);
            Social.About(other, "b:", f);
            if (v.DutyJob == other.DutyJob) f.Add("samejob");
            if (Families.Love(v, other)) f.Add("couple");
            bool rival = Bonds.IsRival(v, other);
            if (rival) f.Add("rival"); else if (Bonds.IsFriend(v, other)) f.Add("friend");
            var names = new Dictionary<string, string> { ["a"] = v.VName, ["b"] = other.VName };
            if (road) names["p"] = v.OwnerName;
            var cast = new List<Villager> { v, other };

            if (!road && !time && !(Social.Still(v) && Social.Still(other))) // on their way somewhere: a word in passing
            {
                if (Time.time < me.NextPassing || Time.time < other.m_social.NextPassing) return false;
                me.NextPassing = other.m_social.NextPassing = Time.time + Random.Range(60f, 150f) / Liveliness;
                if (Random.value > 0.5f) return false;
                return Talks.Start(Talks.Pick("passing", f, 2, rival ? "rival" : null), cast, names, false) > 0f;
            }

            if (near.Count > 1 && (!time || Social.Free(near[1]))) { cast.Add(near[1]); names["c"] = near[1].VName; }
            Exchange x = null;
            string topic = null;
            if (rival) x = Talks.Pick("talk", f, cast.Count, "rival");
            else if (!road && Random.value < 0.5f) x = News(v, other, f, names, cast.Count, out topic);
            if (x == null) x = Talks.Pick("talk", f, cast.Count, rival ? "rival" : road ? "road" : "home");
            if (Talks.Start(x, cast, names, time) <= 0f) { Wait(v); return false; }
            for (int i = 0; i < x.People; i++) Wait(cast[i]);
            if (topic != null) { me.LastTopic = topic; other.m_social.LastTopic = topic; }
            Bonds.Shared(v, other, Bonds.Event.Talk);
            return true;
        }

        /// <summary>A talk about the last two days of the settlement's saga.</summary>
        private static Exchange News(Villager v, Villager other, HashSet<string> f, Dictionary<string, string> names, int people, out string topic)
        {
            topic = null;
            SettlementBanner b = SettlementBanner.FindAtHome(v.HomePos);
            if (b == null) return null;
            string last = v.m_social.LastTopic, last2 = other.m_social.LastTopic;
            List<Saga.Entry> fresh = Saga.Recent(b, 2).Where(e => e.Text != last && e.Text != last2).ToList();
            if (fresh.Count == 0) return null;
            topic = fresh[Random.Range(Mathf.Max(0, fresh.Count - 4), fresh.Count)].Text;
            string about = LineBook.News(topic, v.FullName, other.FullName, names, Saga.BossOf(topic));
            Exchange x = null;
            if (about != null)
            {
                f.Add(about);
                x = Talks.Pick("talk", f, people, about);
                f.Remove(about);
            }
            if (x == null) topic = null;
            return x;
        }

        // ---------- alone ----------

        /// <summary>A word to themselves: about the job while at it, else about how they are.</summary>
        private static bool Mutter(Villager v)
        {
            Social me = v.m_social;
            if (Time.time < me.NextRemark || me.Held) return false;
            bool road = v.CurrentMode == Villager.Mode.Follow;
            if (road && !VillagerConfig.CompanionBanter.Value) return false;
            if (!Speech.MayChat(v.transform.position, 14f)) { me.NextRemark = Time.time + Random.Range(6f, 15f); return false; }
            me.NextRemark = Time.time + Random.Range(80f, 180f) / Liveliness;
            bool busy = v.CurrentMode == Villager.Mode.Work && (v.OnDuty(Villager.JobType.Guard) || !Social.Free(v));
            return Reactions.Remark(v, road ? "road" : busy ? "work" : "idle");
        }

        private static void Fidget(Villager v)
        {
            Social me = v.m_social;
            if (!Social.Standing(v)) { me.StoodSince = -1f; return; }
            if (me.StoodSince < 0f) me.StoodSince = Time.time;
            if (Time.time < me.NextFidget || Time.time - me.StoodSince < 5f || me.Held || !Social.Free(v)) return;
            me.NextFidget = Time.time + Random.Range(18f, 45f) / Liveliness;
            HashSet<string> f = Social.Facts(v);
            if (Cover.IsUnderRoof(v.transform.position + Vector3.up)) f.Add("indoors");
            Social.Gesture(v, EmoteRules.Fidget(f, Talks.Rng));
        }

        // ---------- needs over their heads (this game only) ----------

        private static void NeedTags()
        {
            if (!VillagerConfig.NeedTags.Value) return;
            Player p = Player.m_localPlayer;
            if (p == null) return;
            const float range = 12f;
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || !v.IsValid || v.CurrentMode != Villager.Mode.Work || v.IsDown) continue;
                if (Vector3.Distance(p.transform.position, v.transform.position) > range) continue;
                if (Speech.SaidUntil.TryGetValue(v.GetInstanceID(), out float until) && Time.time < until + 0.5f) continue;
                bool hungry = v.m_food.IsHungry, bed = Needs.HasBed(v);
                if (!hungry && bed) continue;
                string tag = hungry && !bed ? "Hungry · No bed" : hungry ? "Hungry" : "No bed";
                Speech.Show(v, $"<color=#ffb75c><size=14>{tag}</size></color>", 3.6f, range);
            }
        }
    }
}
