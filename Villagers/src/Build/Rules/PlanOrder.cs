using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers
{
    /// <summary>A piece as the building order sees it: where its underside is, where it stands, and whether it's the building or what goes in.</summary>
    internal struct PlanSpot
    {
        public float X, Z, Bottom, Top;
        /// <summary>A floor, by its name.</summary>
        public bool Floor;
        /// <summary>Part of what people walk on inside and what that lies on. All of it goes before the rest (PlanOrder.Ground).</summary>
        public bool Ground;
        /// <summary>0 the building itself, 1 doors, 2 what's put in it.</summary>
        public int Phase;
    }

    /// <summary>
    /// The order a building goes up in: the whole ground floor first, so builders can walk about in it. Then from the ground up in
    /// layers of a metre, each layer walked round from piece to the nearest next one, so a builder stays in one place for a while.
    /// Doors hang once the walls stand, furniture and fires come last.
    /// </summary>
    internal static class PlanOrder
    {
        public const float Layer = 1f;

        /// <summary>
        /// Marks the ground floor: the lowest floors, with a step between them at most, and whatever doesn't reach above those. In a
        /// house on posts that's its posts too.
        /// </summary>
        public static void Ground(IList<PlanSpot> spots)
        {
            const float step = 0.6f, over = 0.1f;
            float low = float.MaxValue, top = float.MinValue;
            foreach (PlanSpot s in spots) if (s.Floor && s.Phase == 0) low = Math.Min(low, s.Top);
            if (low == float.MaxValue) return;
            foreach (PlanSpot s in spots) if (s.Floor && s.Phase == 0 && s.Top <= low + step) top = Math.Max(top, s.Top);
            for (int i = 0; i < spots.Count; i++)
            {
                PlanSpot s = spots[i];
                s.Ground = s.Phase == 0 && s.Top <= top + over;
                spots[i] = s;
            }
        }

        public static List<int> Make(IList<PlanSpot> spots)
        {
            var order = new List<int>(spots.Count);
            float x = 0f, z = float.MinValue / 4f; // begins at the front
            z = spots.Count > 0 ? spots.Min(s => s.Z) : 0f;
            foreach (IGrouping<KeyValuePair<int, int>, int> g in Enumerable.Range(0, spots.Count)
                         .GroupBy(i => new KeyValuePair<int, int>(spots[i].Ground ? -1 : spots[i].Phase, Level(spots[i].Bottom)))
                         .OrderBy(g => g.Key.Key).ThenBy(g => g.Key.Value))
            {
                int[] left = g.ToArray();
                int n = left.Length;
                while (n > 0)
                {
                    int best = 0;
                    float bestD = float.MaxValue;
                    for (int k = 0; k < n; k++)
                    {
                        PlanSpot s = spots[left[k]];
                        float d = (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) + (s.Bottom - spots[g.First()].Bottom) * 0.001f;
                        if (d < bestD) { bestD = d; best = k; }
                    }
                    int at = left[best];
                    left[best] = left[--n];
                    order.Add(at);
                    x = spots[at].X; z = spots[at].Z;
                }
            }
            return order;
        }

        private static int Level(float y) => (int)Math.Floor((y + 0.05f) / Layer);

        /// <summary>One number for how far along the building a piece is: a whole phase counts more than any height.</summary>
        public static float Rank(PlanSpot s) => s.Phase * 1000f + s.Bottom;
    }

    /// <summary>What one kind of piece takes.</summary>
    internal sealed class PlanCost
    {
        public readonly List<KeyValuePair<string, int>> Needs = new List<KeyValuePair<string, int>>();
    }

    /// <summary>The state of a building, for choosing what a builder carries next. All lists go by the pieces' numbers.</summary>
    internal sealed class PlanView
    {
        public IList<PlanSpot> Spots;
        /// <summary>What each takes (null: it isn't built, and nothing waits for it).</summary>
        public IList<PlanCost> Costs;
        public Func<int, bool> Stands;
        /// <summary>Someone else is on it.</summary>
        public Func<int, bool> Taken;
    }

    internal static class PlanLoads
    {
        /// <summary>Above the lowest piece still missing, builders go on for this far while its material is out.</summary>
        public const float Ahead = 3f;
        /// <summary>One load stays within this of its first piece.</summary>
        public const float Near = 12f;
        /// <summary>The ground floor holds up all the rest, so it's shared out in small loads.</summary>
        public const int GroundLoad = 8;

        private static bool Missing(PlanView v, int i) => v.Costs[i] != null && !v.Stands(i);

        private static bool GroundMissing(PlanView v)
        {
            for (int i = 0; i < v.Spots.Count; i++) if (v.Spots[i].Ground && Missing(v, i)) return true;
            return false;
        }

        /// <summary>The missing pieces that may go up now, also those someone is on: the ground floor, and once that's there everything not far above the lowest gap.</summary>
        public static IEnumerable<int> Open(PlanView v)
        {
            bool ground = GroundMissing(v);
            float lowest = float.NaN;
            for (int i = 0; i < v.Spots.Count; i++)
            {
                if (!Missing(v, i) || (ground && !v.Spots[i].Ground)) continue;
                float rank = PlanOrder.Rank(v.Spots[i]);
                if (float.IsNaN(lowest)) lowest = rank; // the lowest gap, also when another builder is on it
                if (rank > lowest + Ahead) yield break;
                yield return i;
            }
        }

        /// <summary>
        /// The pieces a builder takes on next, in order, as many as they can carry and as there is material for. stock is what can
        /// be used (it's left as it is). Empty: nothing for them now; lacks then names what's missing first, or is null.
        /// </summary>
        public static List<int> Next(PlanView v, IDictionary<string, int> stock, Func<string, float> weight, float room, int kinds, int most, out KeyValuePair<string, int>? lacks)
        {
            lacks = null;
            var load = new List<int>();
            var used = new Dictionary<string, int>();
            float carried = 0f;
            foreach (int i in Open(v))
            {
                if (load.Count >= (v.Spots[i].Ground ? Math.Min(most, GroundLoad) : most)) break;
                PlanCost c = v.Costs[i];
                if (v.Taken(i)) continue;
                if (load.Count > 0)
                {
                    PlanSpot a = v.Spots[load[0]], b = v.Spots[i];
                    if ((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z) > Near * Near) continue;
                }
                bool all = true;
                float w = 0f;
                int fresh = 0;
                foreach (KeyValuePair<string, int> n in c.Needs)
                {
                    stock.TryGetValue(n.Key, out int have);
                    used.TryGetValue(n.Key, out int u);
                    if (have - u < n.Value) { all = false; if (!lacks.HasValue) lacks = new KeyValuePair<string, int>(n.Key, n.Value); break; }
                    w += weight(n.Key) * n.Value;
                    if (u == 0) fresh++;
                }
                if (!all) continue;
                if (load.Count > 0 && (carried + w > room || used.Count + fresh > kinds)) break; // one piece goes along however heavy it is
                foreach (KeyValuePair<string, int> n in c.Needs) { used.TryGetValue(n.Key, out int u); used[n.Key] = u + n.Value; }
                carried += w;
                load.Add(i);
            }
            return load;
        }

        /// <summary>What these pieces take together.</summary>
        public static Dictionary<string, int> Bill(IEnumerable<int> pieces, IList<PlanCost> costs)
        {
            var d = new Dictionary<string, int>();
            foreach (int i in pieces)
                if (costs[i] != null)
                    foreach (KeyValuePair<string, int> n in costs[i].Needs) { d.TryGetValue(n.Key, out int had); d[n.Key] = had + n.Value; }
            return d;
        }

        /// <summary>Two builders on two PCs picked the same piece in the same moment: the one with the lower number keeps it.</summary>
        public static bool Mine(long me, long other) => me < other;

        // ---------- which pieces a builder is on, as saved on them: "3-9,12" ----------

        public static string Write(IEnumerable<int> pieces)
        {
            var sb = new System.Text.StringBuilder();
            int a = int.MinValue, b = int.MinValue;
            void Flush() { if (a == int.MinValue) return; if (sb.Length > 0) sb.Append(','); sb.Append(a); if (b > a) sb.Append('-').Append(b); }
            foreach (int i in pieces.OrderBy(x => x))
            {
                if (i == b + 1 && a != int.MinValue) { b = i; continue; }
                Flush();
                a = b = i;
            }
            Flush();
            return sb.ToString();
        }

        public static HashSet<int> Read(string s)
        {
            var set = new HashSet<int>();
            foreach (string run in (s ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = run.Split('-');
                if (!int.TryParse(f[0], out int a)) continue;
                int b = f.Length > 1 && int.TryParse(f[1], out int x) ? x : a;
                for (int i = a; i <= b && i - a < PlanPart.Most; i++) set.Add(i);
            }
            return set;
        }

        /// <summary>Seconds between two pieces: a level 20 builder takes half as long as a level 1.</summary>
        public static float Seconds(float atLevelOne, int level) =>
            Math.Max(0.1f, atLevelOne * (1f - 0.5f * Math.Min(1f, Math.Max(0, level - 1) / 19f)));
    }
}
