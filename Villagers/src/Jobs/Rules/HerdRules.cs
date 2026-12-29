// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Villagers
{
    /// <summary>How many of an animal kind a settlement keeps. -1: the server's own setting.</summary>
    internal struct HerdLimit
    {
        public int Min, Max;
        public static readonly HerdLimit None = new HerdLimit { Min = -1, Max = -1 };
        public bool Empty => Min < 0 && Max < 0;
    }

    /// <summary>The herd limits a settlement sets for itself, inside the server's. Saved as "Boar:2:6;Lox:-1:4".</summary>
    internal static class HerdRules
    {
        /// <summary>The server's most is a ceiling: a settlement can keep fewer, never more.</summary>
        public static HerdLimit Use(HerdLimit own, int serverMin, int serverMax)
        {
            serverMin = Math.Max(0, serverMin);
            serverMax = Math.Max(serverMin, serverMax);
            int max = own.Max < 0 ? serverMax : Math.Min(own.Max, serverMax);
            int min = Math.Min(own.Min < 0 ? serverMin : own.Min, max);
            return new HerdLimit { Min = min, Max = max };
        }

        /// <summary>One end moved. The other gives way when they'd cross.</summary>
        public static HerdLimit Set(HerdLimit own, bool max, int to, int serverMin, int serverMax)
        {
            HerdLimit now = Use(own, serverMin, serverMax);
            to = Math.Max(max ? 1 : 0, Math.Min(to, Math.Max(serverMin, serverMax)));
            if (max) { own.Max = to; if (now.Min > to) own.Min = to; }
            else { own.Min = to; if (now.Max < to) own.Max = to; }
            return own;
        }

        public static Dictionary<string, HerdLimit> Parse(string text)
        {
            var d = new Dictionary<string, HerdLimit>(StringComparer.Ordinal);
            foreach (string part in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = part.Split(':');
                if (f.Length != 3 || f[0].Length == 0 || !Number(f[1], out int min) || !Number(f[2], out int max)) continue;
                var l = new HerdLimit { Min = Math.Max(-1, min), Max = Math.Max(-1, max) };
                if (!l.Empty) d[f[0]] = l;
            }
            return d;
        }

        public static string Text(Dictionary<string, HerdLimit> d) =>
            string.Join(";", d.Where(kv => !kv.Value.Empty).OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => string.Format(CultureInfo.InvariantCulture, "{0}:{1}:{2}", kv.Key, kv.Value.Min, kv.Value.Max)));

        private static bool Number(string s, out int n) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
    }
}
