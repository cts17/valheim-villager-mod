using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Phase 6: one shared list of hostile creatures near villagers, rebuilt twice a second on each game, instead of
    /// every villager searching for enemies itself. Each entry remembers whom that creature is after, so a villager can
    /// tell "the troll is after me" from "the troll is after Cody".
    /// </summary>
    internal static class Threats
    {
        internal class Entry
        {
            public Character C;
            public Character Target;   // whom it is after, if anyone
            public Vector3 Pos;
        }

        private static readonly List<Entry> s_all = new List<Entry>();
        private static readonly List<Entry> s_result = new List<Entry>();
        private static float s_next;

        /// <summary>0.17.1: leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_all.Clear();
            s_result.Clear();
            s_next = 0f;
        }


        public static int Count => s_all.Count;

        /// <summary>Rebuilds the list when it is older than half a second. Cheap to call often.</summary>
        public static void Refresh()
        {
            if (Time.time < s_next) return;
            s_next = Time.time + Perf.ThreatRefresh; // 0.63.0: was 0.5 s
            long t0 = PerfMeter.Begin();
            try { Rebuild(); }
            finally { PerfMeter.End(PerfMeter.Slot.Threats, t0); }
        }

        private static readonly List<Vector3> s_centres = new List<Vector3>();

        private static void Rebuild()
        {
            s_all.Clear();
            if (Villager.Instances.Count == 0) return;

            // Only creatures near a villager this game runs matter.
            List<Vector3> centres = s_centres; // 0.102.5: one list kept, not a new one per rebuild
            centres.Clear();
            Villager probe = null;
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || !v.IsRunHere || v.CurrentMode == Villager.Mode.Wild) continue;
                centres.Add(v.transform.position);
                if (probe == null && !v.IsDown) probe = v;
            }
            if (probe == null) return;

            const float range = 40f;
            List<Nearby.Entry> all = Nearby.All; // 0.104.2: this frame's characters, villagers already known
            for (int i = 0; i < all.Count; i++)
            {
                Character c = all[i].C;
                if (c == null || all[i].Villager || c.IsDead() || c is Player) continue;
                Vector3 p = all[i].Pos;
                bool near = false;
                foreach (Vector3 ctr in centres)
                    if ((p - ctr).sqrMagnitude < range * range) { near = true; break; }
                if (!near) continue;
                if (!SafeIsEnemy(probe.m_humanoid, c)) continue;
                BaseAI ai = c.GetBaseAI();
                s_all.Add(new Entry { C = c, Pos = p, Target = ai != null ? ai.GetTargetCreature() : null });
            }
        }

        private static bool SafeIsEnemy(Character a, Character b)
        {
            try { return BaseAI.IsEnemy(a, b); }
            catch { return false; }
        }

        /// <summary>Hostiles within r of a point (the list is shared: copy it if you keep it).</summary>
        public static List<Entry> Near(Vector3 pos, float r)
        {
            Refresh();
            s_result.Clear();
            float r2 = r * r;
            foreach (Entry e in s_all)
            {
                if (e.C == null || e.C.IsDead()) continue;
                if ((e.C.transform.position - pos).sqrMagnitude <= r2) s_result.Add(e);
            }
            return s_result;
        }

        /// <summary>Hostiles after this character, within r of it.</summary>
        public static List<Entry> After(Character who, float r)
        {
            List<Entry> near = Near(who.transform.position, r);
            List<Entry> mine = new List<Entry>();
            foreach (Entry e in near) if (e.Target == who) mine.Add(e);
            return mine;
        }

        public static int CountNear(Vector3 pos, float r) => Near(pos, r).Count;
    }

    /// <summary>
    /// Phase 6: at most a few combat decisions per frame, so a big fight doesn't cost one frame everything.
    /// Reactions (blocking) are not counted: they are cheap and can't wait.
    /// </summary>
    internal static class CombatBudget
    {
        private static int s_frame = -1;
        private static int s_used;

        public static bool Take()
        {
            if (Time.frameCount != s_frame) { s_frame = Time.frameCount; s_used = 0; }
            if (s_used >= Perf.CombatPerFrame) return false; // 0.63.0
            s_used++;
            return true;
        }
    }
}
