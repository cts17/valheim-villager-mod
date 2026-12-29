using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// One shared list of hostile creatures near villagers, rebuilt every 0.3 s on each game, instead of
    /// every villager searching for enemies itself. Each entry remembers whom that creature is after, so a villager can
    /// tell "the troll is after me" from "the troll is after Cody".
    ///
    /// Each rebuild also marks what is new: a creature that wasn't on the list last time, or one that has just gone after
    /// someone (or after someone else). Villagers out of a fight look at those marks to decide at once instead of at their
    /// next timed decision (CombatDriver.CheckNews). The time each creature first went after anyone is kept, for the
    /// fight log's reaction times.
    /// </summary>
    internal static class Threats
    {
        internal class Entry
        {
            public Character C;
            public Character Target;   // whom it is after, if anyone
            public Vector3 Pos;
            public bool News;          // new on the list, or after someone new, since the last rebuild
        }

        /// <summary>Goes up by one each rebuild, so a villager can tell whether it has looked at this list yet.</summary>
        public static int Gen { get; private set; }

        /// <summary>This rebuild's list, as it is (for a quick look; Near filters by distance).</summary>
        public static List<Entry> All { get { Refresh(); return s_all; } }

        // whom each creature was after at the last rebuild, and when it first went after anyone
        private static Dictionary<Character, Character> s_was = new Dictionary<Character, Character>();
        private static Dictionary<Character, Character> s_now = new Dictionary<Character, Character>();
        private static readonly Dictionary<Character, float> s_alertAt = new Dictionary<Character, float>();

        /// <summary>When this creature first went after anyone since it came near a villager (-1: not known).</summary>
        public static float AlertAt(Character c) => c != null && s_alertAt.TryGetValue(c, out float t) ? t : -1f;

        private static readonly List<Entry> s_all = new List<Entry>();
        private static readonly List<Entry> s_result = new List<Entry>();
        private static float s_next;

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_all.Clear();
            s_result.Clear();
            s_next = 0f;
            s_was.Clear();
            s_now.Clear();
            s_alertAt.Clear();
        }


        public static int Count => s_all.Count;

        /// <summary>Rebuilds the list when it is older than Perf.ThreatRefresh (0.3 s on Balanced). Cheap to call often.</summary>
        public static void Refresh()
        {
            if (Time.time < s_next) return;
            s_next = Time.time + Perf.ThreatRefresh;
            Rebuild();
        }

        private static readonly List<Vector3> s_centres = new List<Vector3>();

        private static void Rebuild()
        {
            Gen++;
            s_all.Clear();
            Dictionary<Character, Character> swap = s_was; s_was = s_now; s_now = swap; // s_was: the last rebuild's
            s_now.Clear();
            try { Fill(); }
            finally
            {
                // a creature gone from the list forgets when it went after anyone, so coming back is news again
                if (s_alertAt.Count > 0)
                {
                    s_gone.Clear();
                    foreach (Character c in s_alertAt.Keys) if (c == null || !s_now.ContainsKey(c)) s_gone.Add(c);
                    foreach (Character c in s_gone) s_alertAt.Remove(c);
                }
            }
        }

        private static readonly List<Character> s_gone = new List<Character>();

        private static void Fill()
        {
            if (Villager.Instances.Count == 0) return;

            // Only creatures near a villager this game runs matter.
            List<Vector3> centres = s_centres; // one list kept, not a new one per rebuild
            centres.Clear();
            Villager probe = null;
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || !v.IsRunHere || (v.CurrentMode == Villager.Mode.Wild && !v.FightsFully)) continue;
                centres.Add(v.transform.position);
                if (probe == null && !v.IsDown) probe = v;
            }
            if (probe == null) return;

            const float range = 40f;
            List<Nearby.Entry> all = Nearby.All; // this frame's characters, villagers already known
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
                Character target = ai != null ? EnemyTargets.TargetOf(c) : null; // also when another game runs it
                bool listed = s_was.TryGetValue(c, out Character before);
                Entry e = new Entry();
                e.C = c;
                e.Pos = p;
                e.Target = target;
                e.News = !listed || (target != null && target != before);
                s_all.Add(e);
                s_now[c] = target;
                if (target != null && !s_alertAt.ContainsKey(c)) s_alertAt[c] = Time.time;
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
    /// At most a few combat decisions per frame, so a big fight doesn't cost one frame everything.
    /// Reactions (blocking) are not counted: they are cheap and can't wait.
    /// </summary>
    internal static class CombatBudget
    {
        private static int s_frame = -1;
        private static int s_used;

        public static bool Take()
        {
            if (Time.frameCount != s_frame) { s_frame = Time.frameCount; s_used = 0; }
            if (s_used >= Perf.CombatPerFrame) return false;
            s_used++;
            return true;
        }
    }
}
