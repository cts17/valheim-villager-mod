// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers
{
    /// <summary>Goods by ship from one settlement to another, in sums.</summary>
    internal static class CargoRules
    {
        public const float LieSeconds = 90f; // she lies at the other dock at least this long
        private const int IdsKept = 12;

        /// <summary>Slots a load fills.</summary>
        public static int Used(IDictionary<string, int> load, Func<string, int> stack) =>
            load.Sum(kv => kv.Value <= 0 ? 0 : (kv.Value + Math.Max(1, stack(kv.Key)) - 1) / Math.Max(1, stack(kv.Key)));

        /// <summary>The most of an item this load can hold: what's there, and what still fits.</summary>
        public static int Most(IDictionary<string, int> load, Func<string, int> stack, string item, int slots, int have)
        {
            load.TryGetValue(item, out int now);
            return Math.Max(0, Math.Min(have, now + TripPlanRules.Room(load, stack, item, slots)));
        }

        /// <summary>An earlier load again, as far as it's there and fits.</summary>
        public static Dictionary<string, int> Again(IEnumerable<KeyValuePair<string, int>> before, Func<string, int> have, Func<string, int> stack, int slots)
        {
            var load = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> kv in before)
            {
                int n = Math.Min(kv.Value, Most(load, stack, kv.Key, slots, have(kv.Key)));
                if (n > 0) load[kv.Key] = n;
            }
            return load;
        }

        /// <summary>Seconds one way, as a player's game worked it out; never far off what the way takes.</summary>
        public static float Travel(float metres, float said)
        {
            float t = TripPlanRules.Travel(metres, true);
            return float.IsNaN(said) ? t : Math.Min(t * 1.2f, Math.Max(t * 0.8f, said));
        }

        /// <summary>"Wood:50,CopperOre:30", and back.</summary>
        public static string Pack(IEnumerable<KeyValuePair<string, int>> load) => string.Join(",", load.Where(kv => kv.Value > 0).Select(kv => $"{kv.Key}:{kv.Value}"));

        public static Dictionary<string, int> Parse(string text)
        {
            var d = new Dictionary<string, int>();
            foreach (string part in (text ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int at = part.LastIndexOf(':');
                if (at > 0 && int.TryParse(part.Substring(at + 1), out int n) && n > 0) d[part.Substring(0, at)] = n;
            }
            return d;
        }

        // the last loads a settlement took in or gave out, so that one told of twice counts once
        public static bool Took(string ids, long id) => (ids ?? "").Split(',').Contains(id.ToString());

        public static string Take(string ids, long id)
        {
            List<string> l = (ids ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            l.Add(id.ToString());
            return string.Join(",", l.Skip(Math.Max(0, l.Count - IdsKept)));
        }
    }
}
