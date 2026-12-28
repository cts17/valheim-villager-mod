using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The trader's sales book, saved on the trader villager. For each item: how many were bought today
    /// (the daily stock refills every morning), and how far its price has risen (10% a purchase, up to +50%,
    /// easing one step each day). Whoever runs the trader writes it; buyers ask them to with a message.
    /// </summary>
    internal static class TraderBook
    {
        private static readonly int K_Book = "vlg_tbook".GetStableHashCode();

        private class Line { public int Sold; public float Steps; public int Day; }

        private static float DayLength => EnvMan.instance ? Mathf.Max(60f, (float)EnvMan.instance.m_dayLengthSec) : 1800f;

        /// <summary>Day number, counting from dawn (the morning restock), not midnight.</summary>
        public static int Today
        {
            get
            {
                if (ZNet.instance == null) return 0;
                double t = ZNet.instance.GetTimeSeconds() / DayLength - VillagerConfig.WakeAt.Value;
                return (int)System.Math.Floor(t);
            }
        }

        public static int Week => Mathf.FloorToInt(Today / 7f);

        private static Dictionary<string, Line> Read(Villager v)
        {
            var d = new Dictionary<string, Line>();
            if (!v.IsValid) return d;
            foreach (string row in v.Zdo.GetString(K_Book, "").Split('\n'))
            {
                string[] f = row.Split('|');
                if (f.Length < 4) continue;
                int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int sold);
                float.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float steps);
                int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int day);
                d[f[0]] = new Line { Sold = sold, Steps = steps, Day = day };
            }
            return d;
        }

        private static void Write(Villager v, Dictionary<string, Line> d)
        {
            int today = Today;
            // Keep only lines that still matter: bought today or this week, or a price still above normal. The item of the week
            // ("week:" keys) counts by the week number, not the day.
            int week = Week;
            var rows = d.Where(kv => kv.Key.StartsWith("week:") ? kv.Value.Day >= week : kv.Value.Day >= today - 8 || StepsNow(kv.Value, today) > 0f)
                .Select(kv => string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3}", kv.Key, kv.Value.Sold, kv.Value.Steps, kv.Value.Day));
            v.Zdo.Set(K_Book, string.Join("\n", rows));
        }

        private static float StepsNow(Line l, int today) => Mathf.Max(0f, l.Steps - Mathf.Max(0, today - l.Day));

        // Purchases made from this game that the trader's runner may not have written yet (a few seconds).
        private static readonly Dictionary<string, KeyValuePair<int, float>> s_pending = new Dictionary<string, KeyValuePair<int, float>>();

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_pending.Clear();
        }


        private static int Pending(Villager v, string key)
        {
            string k = v.GetInstanceID() + "/" + key;
            return s_pending.TryGetValue(k, out var p) && Time.time < p.Value ? p.Key : 0;
        }

        /// <summary>Bought today ("week:" keys: this week).</summary>
        public static int Sold(Villager v, string key)
        {
            int period = key.StartsWith("week:") ? Week : Today;
            Read(v).TryGetValue(key, out Line l);
            int sold = l != null && l.Day == period ? l.Sold : 0;
            return sold + Pending(v, key);
        }

        /// <summary>The price multiplier for an item: 1 plus 10% per recent purchase, at most 1.5.</summary>
        /// more: after this many further purchases.
        public static float Markup(Villager v, string prefab, int more = 0)
        {
            Read(v).TryGetValue(prefab, out Line l);
            float steps = (l != null ? StepsNow(l, Today) : 0f) + Pending(v, prefab) + more;
            return 1f + Mathf.Min(VillagerConfig.TraderMaxRise.Value, VillagerConfig.TraderRisePerBuy.Value * steps);
        }

        /// <summary>On the buyer's game: note the purchase locally and tell whoever runs the trader.</summary>
        public static void Bought(Villager v, string key, string prefab)
        {
            if (!v.IsRunHere)
            {
                foreach (string k in new[] { key, prefab }.Distinct())
                {
                    string pk = v.GetInstanceID() + "/" + k;
                    int n = Pending(v, k);
                    s_pending[pk] = new KeyValuePair<int, float>(n + 1, Time.time + 5f);
                }
            }
            v.RequestRecordSale(key, prefab);
        }

        /// <summary>On whoever runs the trader.</summary>
        public static void Record(Villager v, string key, string prefab)
        {
            if (!v.IsRunHere) return;
            Dictionary<string, Line> d = Read(v);
            int today = Today;

            // The count for the daily (or weekly) stock.
            int period = key.StartsWith("week:") ? Week : today;
            if (!d.TryGetValue(key, out Line l)) d[key] = l = new Line { Day = period };
            if (l.Day != period) { l.Sold = 0; l.Steps = key == prefab ? StepsNow(l, today) : 0f; l.Day = period; }
            l.Sold++;

            // The price rise, kept on the item itself.
            if (!d.TryGetValue(prefab, out Line p)) d[prefab] = p = new Line { Day = today };
            if (p.Day != today && !ReferenceEquals(p, l)) { p.Steps = StepsNow(p, today); p.Sold = 0; p.Day = today; }
            p.Steps = StepsNow(p, today) + 1f;
            if (ReferenceEquals(p, l)) p.Day = today;
            Write(v, d);
        }
    }
}
