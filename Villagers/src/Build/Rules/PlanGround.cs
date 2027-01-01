using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Villagers
{
    /// <summary>A piece seen from above: a turned rectangle.</summary>
    internal struct PlanBox
    {
        public float X, Z, HalfX, HalfZ, Bottom, Top;
        /// <summary>Degrees about the upright axis, as the game turns things.</summary>
        public float Yaw;
    }

    /// <summary>The ground a building covers, in squares of a metre, for levelling, for what's in the way and for its sign's outline.</summary>
    internal static class PlanGround
    {
        public static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
        public static int X(long k) => (int)(k >> 32);
        public static int Z(long k) => (int)(k & 0xffffffffL);

        /// <summary>The squares whose middle is under one of these, or that hold a piece too small to reach a middle.</summary>
        public static HashSet<long> Cells(IEnumerable<PlanBox> boxes)
        {
            var set = new HashSet<long>();
            foreach (PlanBox b in boxes)
            {
                double a = b.Yaw * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a);
                double ex = Math.Abs(c) * b.HalfX + Math.Abs(s) * b.HalfZ, ez = Math.Abs(s) * b.HalfX + Math.Abs(c) * b.HalfZ;
                set.Add(Key((int)Math.Floor(b.X), (int)Math.Floor(b.Z)));
                for (int x = (int)Math.Floor(b.X - ex); x <= (int)Math.Floor(b.X + ex); x++)
                    for (int z = (int)Math.Floor(b.Z - ez); z <= (int)Math.Floor(b.Z + ez); z++)
                    {
                        double dx = x + 0.5 - b.X, dz = z + 0.5 - b.Z;
                        double lx = dx * c - dz * s, lz = dx * s + dz * c; // back into the piece's own directions
                        if (Math.Abs(lx) <= b.HalfX + 0.01 && Math.Abs(lz) <= b.HalfZ + 0.01) set.Add(Key(x, z));
                    }
            }
            return set;
        }

        /// <summary>Adds the squares walled in by the others: no way out from them without crossing one.</summary>
        public static void Fill(HashSet<long> cells)
        {
            if (cells.Count == 0) return;
            int x0 = cells.Min(X) - 1, x1 = cells.Max(X) + 1, z0 = cells.Min(Z) - 1, z1 = cells.Max(Z) + 1;
            var outside = new HashSet<long> { Key(x0, z0) };
            var todo = new Queue<long>(outside);
            while (todo.Count > 0)
            {
                long k = todo.Dequeue();
                int x = X(k), z = Z(k);
                foreach (long n in new[] { Key(x + 1, z), Key(x - 1, z), Key(x, z + 1), Key(x, z - 1) })
                {
                    int nx = X(n), nz = Z(n);
                    if (nx < x0 || nx > x1 || nz < z0 || nz > z1 || cells.Contains(n) || !outside.Add(n)) continue;
                    todo.Enqueue(n);
                }
            }
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++) { long k = Key(x, z); if (!outside.Contains(k)) cells.Add(k); }
        }

        /// <summary>The squares round these, up to steps away, each with how many steps it is.</summary>
        public static Dictionary<long, int> Around(HashSet<long> cells, int steps)
        {
            var d = new Dictionary<long, int>();
            var edge = new List<long>(cells);
            for (int s = 1; s <= steps; s++)
            {
                var next = new List<long>();
                foreach (long k in edge)
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            long n = Key(X(k) + dx, Z(k) + dz);
                            if (cells.Contains(n) || d.ContainsKey(n)) continue;
                            d[n] = s;
                            next.Add(n);
                        }
                edge = next;
            }
            return d;
        }

        /// <summary>A building sign's saved outline, as one drawn by hand (which stays as it is).</summary>
        public static string Outline(HashSet<long> cells, float low, float high)
        {
            CultureInfo ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder("d|").Append(low.ToString("0.##", ci)).Append('|').Append(high.ToString("0.##", ci)).Append("|0|");
            foreach (IGrouping<int, long> row in cells.GroupBy(Z).OrderBy(g => g.Key))
            {
                sb.Append(row.Key.ToString(ci)).Append(':');
                int[] xs = row.Select(X).OrderBy(x => x).ToArray();
                for (int i = 0; i < xs.Length; i++)
                {
                    int a = i;
                    while (i + 1 < xs.Length && xs[i + 1] == xs[i] + 1) i++;
                    if (a > 0) sb.Append(',');
                    sb.Append(xs[a].ToString(ci)).Append('-').Append(xs[i].ToString(ci));
                }
                sb.Append(';');
            }
            return sb.ToString();
        }

        /// <summary>
        /// Where to level: middles of circles of radius r that together cover the squares, as few as that takes on a plain grid.
        /// </summary>
        public static List<KeyValuePair<float, float>> Circles(HashSet<long> cells, float r)
        {
            float step = r; // a grid this wide leaves no gap between the circles
            var at = new HashSet<long>();
            foreach (long k in cells) at.Add(Key((int)Math.Round((X(k) + 0.5f) / step), (int)Math.Round((Z(k) + 0.5f) / step)));
            return at.OrderBy(Z).ThenBy(X).Select(k => new KeyValuePair<float, float>(X(k) * step, Z(k) * step)).ToList();
        }
    }
}
