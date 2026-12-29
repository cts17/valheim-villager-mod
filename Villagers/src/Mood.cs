using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What a worker remembers for a while, each lifting or lowering their happiness until it fades: a feast,
    /// news the Bard brought, a quest done or given up, a friend who fell, a raid, a level reached, being knocked out, the
    /// settlement growing. The same thing again refreshes it rather than adding up.
    ///
    /// Kept on the villager (vlg_moods: key~label~value~until|..., until in game seconds), written by its runner; other
    /// games send theirs (Rpc).
    /// </summary>
    internal static class Mood
    {
        internal static readonly int K_Moods = "vlg_moods".GetStableHashCode();
        internal const string Rpc = "VLG_Mood";
        private static float Day => EnvMan.instance != null && EnvMan.instance.m_dayLengthSec > 0 ? (float)EnvMan.instance.m_dayLengthSec : 1200f; // a game day in seconds

        public class Entry { public string Key, Label; public float Value; public double Until; }

        // Common keys (a fixed name each, so the same event refreshes)
        public const string Feast = "feast", News = "news", Quest = "quest", QuestLost = "questlost", Fell = "fell",
            Raid = "raid", Level = "level", Down = "down", Tier = "tier", Pastime = "pastime", Leaving = "leaving", Beer = "beer",
            Gathering = "gathering", Visit = "visit", Slept = "slept", Grief = "grief", Missed = "missed";

        private static double Now => ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;

        public static List<Entry> Of(Villager v)
        {
            var list = new List<Entry>();
            if (v == null || !v.IsValid) return list;
            string t = v.Zdo.GetString(K_Moods, "");
            if (t.Length == 0) return list;
            double now = Now;
            foreach (string part in t.Split('|'))
            {
                string[] f = part.Split('~');
                if (f.Length < 4) continue;
                if (!float.TryParse(f[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float val)) continue;
                if (!double.TryParse(f[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double until)) continue;
                if (until < now) continue;
                list.Add(new Entry { Key = f[0], Label = f[1], Value = val, Until = until });
            }
            return list;
        }

        public static float Sum(Villager v)
        {
            float s = 0f;
            foreach (Entry e in Of(v)) s += e.Value;
            return s;
        }

        /// <summary>Remembers something for this many game days (from any game: sent to the villager's runner).</summary>
        public static void Add(Villager v, string key, string label, float value, float days)
        {
            if (v == null || !v.IsValid || !Needs.On || v.CurrentMode == Villager.Mode.Wild) return;
            if (v.IsRunHere) Apply(v, key, label, value, days);
            else v.m_nview.InvokeRPC(Rpc, key, label, value, days);
        }

        /// <summary>The same for every worker of the settlement covering this spot.</summary>
        public static void AddAll(Vector3 pos, string key, string label, float value, float days, Villager except = null)
        {
            SettlementBanner b = SettlementBanner.FindCovering(pos);
            if (b == null) return;
            foreach (Villager v in Villager.Instances)
                if (v != null && v != except && v.IsValid && v.HasHome && v.CurrentMode == Villager.Mode.Work
                    && SettlementBanner.FindCovering(v.HomePos) == b)
                    Add(v, key, label, value, days);
        }

        private static bool IsGrief(Entry e) => (e.Value < 0f && (e.Key == Grief || e.Key == Missed || e.Key == Fell)) || IsKinGrief(e);

        /// <summary>For a husband or wife, a parent or a child who fell (FamilyLife.Fell). The same keys are glad ones once they're back.</summary>
        internal static bool IsKinGrief(Entry e) => e.Value < 0f && e.Key.StartsWith("grief-", System.StringComparison.Ordinal);

        /// <summary>What grief takes from their happiness now: a friend, neighbour or one of their family who fell, or a friend who left (0 or less).</summary>
        public static float GriefOf(Villager v)
        {
            float s = 0f;
            foreach (Entry e in Of(v)) if (IsGrief(e)) s += e.Value;
            return s;
        }

        /// <summary>Halves what's left of their grief, for the days it still had.</summary>
        public static void EaseGrief(Villager v)
        {
            foreach (Entry e in Of(v))
                if (IsGrief(e)) Add(v, e.Key, e.Label, e.Value * 0.5f, (float)((e.Until - Now) / Day));
        }

        internal static void RPC_Add(Villager v, string key, string label, float value, float days)
        {
            if (v.IsRunHere) Apply(v, key, label, value, days);
        }

        private static void Apply(Villager v, string key, string label, float value, float days)
        {
            List<Entry> list = Of(v);
            list.RemoveAll(e => e.Key == key);
            list.Add(new Entry { Key = key, Label = Clean(label), Value = Mathf.Clamp(value, -50f, 50f), Until = Now + Mathf.Clamp(days, 0.05f, 30f) * Day });
            if (list.Count > 12) list.RemoveAt(0);
            var sb = new StringBuilder();
            foreach (Entry e in list)
            {
                if (sb.Length > 0) sb.Append('|');
                sb.Append(e.Key).Append('~').Append(e.Label).Append('~')
                  .Append(e.Value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)).Append('~')
                  .Append(e.Until.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
            }
            v.Zdo.Set(K_Moods, sb.ToString());
        }

        private static string Clean(string s) => (s ?? "").Replace("|", " ").Replace("~", " ");

        /// <summary>
        /// Everything behind a worker's happiness, one line each with its share ("+18  food"), for the panel's tooltip.
        /// </summary>
        public static string Breakdown(Villager v)
        {
            var sb = new StringBuilder();
            foreach (KeyValuePair<string, float> kv in Needs.Parts(v))
                sb.Append(Sign(kv.Value)).Append("  ").Append(kv.Key).Append('\n');
            double now = Now;
            foreach (Entry e in Of(v))
            {
                float days = (float)((e.Until - now) / Day);
                sb.Append(Sign(e.Value)).Append("  ").Append(e.Label)
                  .Append(days >= 1f ? $" ({days:0} d)" : " (today)").Append('\n');
            }
            return sb.ToString().TrimEnd('\n');
        }

        private static string Sign(float x)
        {
            string n = Mathf.Abs(x).ToString("0");
            return x >= 0f ? $"<color={UiKit.HexGreen}>+{n}</color>" : $"<color={UiKit.HexRed}>-{n}</color>";
        }
    }
}
