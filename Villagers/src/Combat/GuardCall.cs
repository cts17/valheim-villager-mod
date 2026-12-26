using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Calling the guards. A worker in danger (an enemy after them, or one close by) shouts for the guards and
    /// runs to the nearest guard of their settlement, and that settlement's guards run to the caller. Everyone else carries
    /// on. Only a real raid (or the alarm sounded by hand) sends workers indoors now.
    ///
    /// Whichever game runs the caller sends the call to every game (the guards may be run by another), and repeats it
    /// every few seconds while the danger lasts; a call ends CallSeconds after the last one.
    /// </summary>
    internal static class GuardCall
    {
        public const string Rpc = "VLG_GuardCall";
        private const float Repeat = 4f;

        private class Call
        {
            public ZDOID Caller;
            public string Name;
            public Vector3 Pos;
            public Vector3 Home;
            public float Until;
        }

        private static readonly List<Call> s_calls = new List<Call>();
        private static readonly Dictionary<ZDOID, float> s_sentAt = new Dictionary<ZDOID, float>();

        internal static void Register() => ZRoutedRpc.instance.Register<ZDOID, Vector3, Vector3, string>(Rpc, RPC_Call);

        internal static void ResetWorld()
        {
            s_calls.Clear();
            s_sentAt.Clear();
        }

        private static float Lasts => Mathf.Max(5f, VillagerConfig.GuardCallSeconds.Value);

        /// <summary>Where they'd call from and be called to: their settlement, or the work camp they're out at.</summary>
        private static Vector3 Post(Villager v) => Expedition.IsAway(v) ? Expedition.Base(v) : v.HomePos;

        private static bool SameHome(Villager a, Vector3 home) => a.HasHome && Vector3.Distance(Post(a), home) < 3f;

        private static bool OnDuty(Villager g) =>
            g != null && g.IsValid && g.Guarding
            && !g.IsDown && !g.m_humanoid.IsDead();

        /// <summary>The nearest guard on duty at this worker's settlement, among the villagers loaded here.</summary>
        public static Villager NearestGuard(Villager v)
        {
            if (!v.HasHome) return null;
            Villager best = null;
            float bestD = float.MaxValue;
            foreach (Villager g in Villager.Instances)
            {
                if (g == v || !OnDuty(g) || !SameHome(g, Post(v))) continue;
                float d = Vector3.Distance(g.transform.position, v.transform.position);
                if (d < bestD) { bestD = d; best = g; }
            }
            return best;
        }

        /// <summary>The worker calls (sent at most every few seconds while the danger lasts).</summary>
        public static void Raise(Villager v)
        {
            if (!v.IsValid || ZRoutedRpc.instance == null) return;
            ZDOID id = v.Zdo.m_uid;
            bool first = !s_sentAt.TryGetValue(id, out float at) || Time.time - at > Lasts;
            if (!first && Time.time - at < Repeat) return;
            s_sentAt[id] = Time.time;
            if (first)
            {
                Speech.Say(v, Pick("Guards! Guards!", "Help! Over here!", "To me, guards!", "Something's after me! Guards!"));
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, Rpc, id, v.transform.position, Post(v), v.VName);
        }

        private static void RPC_Call(long sender, ZDOID caller, Vector3 pos, Vector3 home, string name)
        {
            Call c = s_calls.Find(x => x.Caller == caller);
            if (c == null) s_calls.Add(c = new Call { Caller = caller });
            c.Name = name;
            c.Pos = pos;
            c.Home = home;
            c.Until = Time.time + Lasts;
            // guards this game runs decide at once, instead of at their next timed decision
            foreach (Villager v in Villager.Instances)
                if (v != null && v.IsRunHere && v.Guarding && v.m_combat != null)
                    v.m_combat.Nudge();
        }

        /// <summary>For a guard on duty: the nearest call at its settlement, and where the caller is now.</summary>
        public static bool For(Villager guard, out Vector3 where, out string who)
        {
            where = guard.transform.position;
            who = "";
            if (!VillagerConfig.CallGuards.Value || !OnDuty(guard) || s_calls.Count == 0) return false;
            s_calls.RemoveAll(c => Time.time > c.Until);
            float best = float.MaxValue;
            bool found = false;
            foreach (Call c in s_calls)
            {
                if (!SameHome(guard, c.Home)) continue;
                Vector3 p = c.Pos;
                Villager live = Find(c.Caller);
                if (live != null) p = live.transform.position; // loaded here: go where they are now
                float d = Vector3.Distance(p, guard.transform.position);
                if (d < best) { best = d; where = p; who = c.Name; found = true; }
            }
            return found;
        }

        private static Villager Find(ZDOID id)
        {
            foreach (Villager v in Villager.Instances)
                if (v != null && v.IsValid && v.Zdo.m_uid == id) return v;
            return null;
        }

        private static string Pick(params string[] lines) => lines[Random.Range(0, lines.Length)];
    }
}
