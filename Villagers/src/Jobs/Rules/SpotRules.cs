// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Villagers
{
    /// <summary>
    /// The spots a farmer has picked and not sown again yet, as saved on the farmer: "seed|x,y,z,turn|x,y,z,turn;seed|...".
    /// Places to the centimetre, so a sown field keeps its rows.
    /// </summary>
    internal static class SpotRules
    {
        /// <summary>No more than this many are saved: a very large field.</summary>
        public const int Most = 400;

        public struct Spot
        {
            public string Seed;
            public float X, Y, Z, Turn;
        }

        public static string Text(IList<Spot> spots)
        {
            var bySeed = new Dictionary<string, StringBuilder>();
            var order = new List<string>();
            int n = Math.Min(spots.Count, Most);
            for (int i = 0; i < n; i++)
            {
                Spot s = spots[i];
                if (string.IsNullOrEmpty(s.Seed)) continue;
                if (!bySeed.TryGetValue(s.Seed, out StringBuilder sb))
                {
                    bySeed[s.Seed] = sb = new StringBuilder(s.Seed);
                    order.Add(s.Seed);
                }
                sb.Append('|').Append(F(s.X, "0.##")).Append(',').Append(F(s.Y, "0.##")).Append(',').Append(F(s.Z, "0.##")).Append(',').Append(F(s.Turn, "0"));
            }
            var all = new StringBuilder();
            foreach (string seed in order)
            {
                if (all.Length > 0) all.Append(';');
                all.Append(bySeed[seed]);
            }
            return all.ToString();
        }

        /// <summary>What can't be read is left out.</summary>
        public static List<Spot> Parse(string text)
        {
            var list = new List<Spot>();
            if (string.IsNullOrEmpty(text)) return list;
            foreach (string crop in text.Split(';'))
            {
                string[] f = crop.Split('|');
                if (f[0].Length == 0) continue;
                for (int i = 1; i < f.Length && list.Count < Most; i++)
                {
                    string[] p = f[i].Split(',');
                    if (p.Length != 4 || !P(p[0], out float x) || !P(p[1], out float y) || !P(p[2], out float z) || !P(p[3], out float turn)) continue;
                    list.Add(new Spot { Seed = f[0], X = x, Y = y, Z = z, Turn = turn });
                }
            }
            return list;
        }

        private static string F(float v, string format) => v.ToString(format, CultureInfo.InvariantCulture);
        private static bool P(string s, out float v) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }
}
