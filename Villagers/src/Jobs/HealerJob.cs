using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The settlement healer.
    ///
    /// - Tends hurt residents at home: the knocked-out first (helps them up), then whoever has the least health left
    ///   under HealerAbove (90%). Walks over and heals them each second by HealerRate of their health, more with the
    ///   healer's level, until they're well. The healer also mends themselves between patients. Fighting residents are
    ///   left alone until it's over, unless they're down.
    /// - Omens: at dusk, if the game's next roll for a raid comes before the next dusk, the healer warns the settlement
    ///   the night before ("the bones speak of trouble"). It's a chance, not a promise: the game still rolls, and
    ///   raids still need the game's own conditions. The server tells every game when that roll is due (Omens).
    /// Our own code; healers and seers are a common idea in colony games and other mods' public pages.
    /// </summary>
    internal class HealerJob : VillagerJob
    {
        public HealerJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Healer;

        private Villager m_patient;
        private float m_healAt;
        private bool m_knelt;

        protected override bool ChecksSlowly => false; // someone knocked out can't wait a minute
        protected override bool Busy => m_patient != null;
        protected override string BusyWith => m_patient != null ? "tending " + m_patient.VName : "the sick";

        private static bool Hurt(Villager v) =>
            v.IsDown || v.m_humanoid.GetHealth() < v.m_humanoid.GetMaxHealth() * Mathf.Clamp01(VillagerConfig.HealerAbove.Value);

        /// <summary>Who to tend first: someone knocked out, then the most hurt. One pass, no list.</summary>
        private Villager BestPatient()
        {
            Villager best = null;
            bool bestDown = false;
            float bestPct = float.MaxValue;
            foreach (Villager v in Villager.Instances)
            {
                if (!v || v == V || !v.IsValid || v.m_humanoid.IsDead() || !v.HasHome) continue;
                if (v.CurrentMode != Villager.Mode.Work && v.CurrentMode != Villager.Mode.Wait) continue;
                if (Vector3.Distance(v.HomePos, V.HomePos) >= 1f || Vector3.Distance(v.transform.position, V.Center) >= V.Radius + 5f) continue;
                if (!Hurt(v) || (!v.IsDown && v.InCombat)) continue;
                if (v.IsDown && KnockOut.JustRaised(V)) continue; // back on its own feet a moment ago
                float pct = v.m_humanoid.GetHealthPercentage();
                if (best == null || (v.IsDown && !bestDown) || (v.IsDown == bestDown && pct < bestPct))
                {
                    best = v; bestDown = v.IsDown; bestPct = pct;
                }
            }
            return best;
        }

        public override void Tick(float dt)
        {
            if (Tend(dt)) return;
            Mend();
            Idle("nobody to tend: everyone's well", dt);
        }

        internal bool HasPatient => m_patient != null;
        internal string PatientName => m_patient ? m_patient.VName : "";

        /// <summary>The healer between patients mends themselves (also called by the steward).</summary>
        internal void Mend()
        {
            if (V.m_humanoid.GetHealth() < V.m_humanoid.GetMaxHealth() && Time.time >= m_healAt)
            {
                m_healAt = Time.time + 1f;
                V.m_humanoid.Heal(Amount(V), false);
            }
        }

        /// <summary>Tends the next hurt resident. False when nobody needs it (the steward then does its other work).</summary>
        internal bool Tend(float dt)
        {
            if (m_patient != null && (!m_patient || !m_patient.IsValid || m_patient.m_humanoid.IsDead() || !Hurt(m_patient) || (m_patient.InCombat && !m_patient.IsDown)))
            {
                if (m_patient && m_patient.IsValid && !Hurt(m_patient)) Speech.Chat(V, Pick("There. Good as new.", "Off you go. Be more careful.", "That'll mend."));
                m_patient = null;
                if (m_knelt) Emotes.Stop(V); // off its knees (another helped them up, or they're mended)
                m_knelt = false;
                m_upSince = -1f;
            }
            if (m_patient == null)
            {
                m_patient = BestPatient();
                m_knelt = false;
                if (m_patient != null) Progress();
            }
            if (m_patient == null) return false;

            V.SetStatus(m_patient.IsDown ? $"running to help {m_patient.VName} up" : $"going to tend {m_patient.VName}");
            if (!m_patient.IsDown) m_upSince = -1f;
            Go g = GoTo(m_patient, m_patient.transform.position, 1.6f, dt, false);
            if (g == Go.GaveUp) { m_patient = null; return true; }
            if (g != Go.Arrived) { m_upSince = -1f; return true; }
            V.Face(m_patient.transform.position - V.transform.position);
            if (!m_knelt) { m_knelt = true; Emotes.Play(V, "kneel|comehere"); }
            if (m_patient.IsDown)
            {
                // it takes a healer 2 s (a Reviver 1 s), unless they are hurt too much meanwhile
                if (m_upSince < 0f || m_upHits.TooMuch(V.m_humanoid.GetHealth(), V.m_humanoid.GetMaxHealth()))
                {
                    m_upSince = Time.time;
                    m_upHits.Start(V.m_humanoid.GetHealth());
                }
                float need = KnockOut.HelpSeconds(V, true);
                V.SetStatus($"helping {m_patient.VName} up ({Mathf.Max(0f, need - (Time.time - m_upSince)):0.0} s)");
                if (Time.time - m_upSince < need) return true;
                m_upSince = -1f;
                m_patient.m_nview.InvokeRPC("VLG_Revive", V.VName);
                WorkLog.Add(V, "#revived", 1);
                Leveling.Work(V, 2f);
                Saga.Note(V.HomePos, $"{V.FullName} helped {m_patient.VName} back on their feet");
                return true;
            }
            V.SetStatus($"tending {m_patient.VName} ({m_patient.m_humanoid.GetHealthPercentage() * 100f:0}%)");
            if (Time.time < m_healAt) return true;
            m_healAt = Time.time + 1f;
            float hp = Amount(m_patient);
            m_patient.m_nview.InvokeRPC(HealRpc, hp);
            WorkLog.Add(V, "#healed", Mathf.RoundToInt(hp));
            Leveling.Work(V, 0.25f);
            return true;
        }

        private float m_upSince = -1f; // when it knelt to help a knocked-out patient up
        private HelpHits m_upHits;      // and what it has lost since

        internal const string HealRpc = "VLG_Heal";

        /// <summary>Health a second: HealerRate of the patient's, +5% of that for each of the healer's levels.</summary>
        private float Amount(Villager patient) =>
            Mathf.Max(1f, patient.m_humanoid.GetMaxHealth() * Mathf.Max(0f, VillagerConfig.HealerRate.Value) * (1f + 0.05f * (Leveling.Level(V) - 1))
                          * Faith.HealingAt(patient.transform.position)); // faster inside a Religious site

        internal static void RPC_Heal(Villager v, float hp)
        {
            if (v == null || !v.IsValid || !v.m_nview.IsOwner() || v.m_humanoid.IsDead() || hp <= 0f) return;
            v.m_humanoid.Heal(hp, true);
        }

        public override void Leave()
        {
            base.Leave();
            m_patient = null;
        }

        private static string Pick(params string[] s) => s[Random.Range(0, s.Length)];
    }

    /// <summary>
    /// The healer's omens. The server knows when the game will next roll for a raid (its random-event timer);
    /// every 30 s it tells every game how long until that roll and its chance. At dusk, a healer at work warns their
    /// settlement if the roll comes before the next dusk. Once an evening for each settlement.
    /// </summary>
    internal static class Omens
    {
        internal const string Rpc = "VLG_Omen";
        private static float s_rollIn = -1f, s_heardAt, s_chance, s_sendAt;
        private static readonly Dictionary<Vector3Int, int> s_warned = new Dictionary<Vector3Int, int>();

        internal static void Register() => ZRoutedRpc.instance.Register<float, float>(Rpc, RPC_Omen);
        internal static void ResetWorld() { s_rollIn = -1f; s_warned.Clear(); s_sendAt = 0f; }

        private static void RPC_Omen(long sender, float rollIn, float chance) { s_rollIn = rollIn; s_chance = chance; s_heardAt = Time.time; }

        /// <summary>Seconds until the game next rolls for a raid, or -1 if not known.</summary>
        public static float RollIn => s_rollIn < 0f || Time.time - s_heardAt > 120f ? -1f : Mathf.Max(0f, s_rollIn - (Time.time - s_heardAt));

        internal static void Tick()
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer() || RandEventSystem.instance == null || ZRoutedRpc.instance == null) return;
            if (Time.time < s_sendAt) return;
            s_sendAt = Time.time + 30f;
            RandEventSystem r = RandEventSystem.instance;
            // the world's raid setting stretches the time between rolls and shares out the chance; at 0 there are none
            float rate = Game.m_eventRate;
            float left = rate > 0f ? Mathf.Max(0f, r.m_eventIntervalMin * 60f * rate - r.m_eventTimer) : -1f;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, Rpc, left, rate > 0f ? Mathf.Min(100f, r.m_eventChance / rate) : 0f);
        }

        /// <summary>From the healer's evening: warns once an evening if the next roll comes before the next dusk.</summary>
        internal static void Evening(Villager healer)
        {
            if (!VillagerConfig.HealerOmens.Value || !healer.IsRunHere || !healer.HasHome || EnvMan.instance == null) return;
            var key = new Vector3Int(Mathf.RoundToInt(healer.HomePos.x), Mathf.RoundToInt(healer.HomePos.y), Mathf.RoundToInt(healer.HomePos.z));
            int day = EnvMan.instance.GetDay();
            if (s_warned.TryGetValue(key, out int d) && d == day) return;
            float rollIn = RollIn;
            if (rollIn < 0f || rollIn > EnvMan.instance.m_dayLengthSec) return; // not known yet, or not before then: asked again
            s_warned[key] = day;
            SettlementBanner b = SettlementBanner.FindAtHome(healer.HomePos);
            if (b != null && Saga.Recent(b, 0).Any(e => e.Text.Contains("warned of a raid"))) return; // another healer did tonight
            // the Priest (Godi) reads the omens where there is one; the steward otherwise.
            bool priest = healer.Holds(Villager.JobType.Priest);
            string who = priest ? Faith.Titles(Faith.StyleIn(healer.Center, healer.Radius)).Job.ToLowerInvariant() : "steward";
            Speech.Say(healer, priest ? "The signs are dark. Trouble comes before tomorrow's dusk. Keep your weapons close tonight."
                                      : "The bones speak of trouble before tomorrow's dusk. Keep your weapons close tonight.");
            Saga.Note(healer.HomePos, $"{healer.FullName} warned of a raid coming before the next dusk (a {s_chance:0}% chance)");
            Net.Tell(healer.OwnerId, $"{healer.VName} the {who} warns: a raid may come before tomorrow's dusk ({s_chance:0}% chance)", true);
        }
    }
}
