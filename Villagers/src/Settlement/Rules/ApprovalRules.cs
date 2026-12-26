using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>
    /// Which of a villager's requests a player has approved, kept as text on the villager. No game is in here, so the tests
    /// can run it.
    /// </summary>
    internal static class ApprovalRules
    {
        private const char Between = '\n';

        /// <summary>
        /// What an approval is for: the kind and the thing. An upgrade counts for one step only (its reason names the quality it
        /// starts from), so the next one is asked about again.
        /// </summary>
        public static string Key(int kind, string what, string why) =>
            $"{kind}|{what}" + (IsUpgrade(what) ? "|" + why : "");

        public static bool IsUpgrade(string what) => what != null && what.StartsWith("upgrade:", StringComparison.Ordinal);

        /// <summary>The reason an upgrade request gives, which its approval is tied to.</summary>
        public static string UpgradeWhy(int quality) => $"it's quality {quality}";

        public static List<string> Parse(string text)
        {
            var list = new List<string>();
            foreach (string s in (text ?? "").Split(Between))
                if (s.Length > 0 && !list.Contains(s)) list.Add(s);
            return list;
        }

        public static bool Has(string text, string key) => Parse(text).Contains(key);

        public static string Set(string text, string key, bool on)
        {
            List<string> list = Parse(text);
            list.Remove(key);
            if (on && !string.IsNullOrEmpty(key) && key.IndexOf(Between) < 0) list.Add(key);
            return string.Join(Between.ToString(), list);
        }

        /// <summary>
        /// The approvals still needed, given the keys of what a villager asks for now. One whose request is gone was filled, and
        /// goes with it. While arrows or an empty quick slot come first, the other requests of that kind are only waiting
        /// their turn: those keep theirs.
        /// </summary>
        public static string Keep(string text, List<string> asked)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var kept = new List<string>();
            foreach (string key in Parse(text))
            {
                string kind = key.Substring(0, key.IndexOf('|') + 1);
                bool waits = asked.Exists(a => a.StartsWith(kind + "ammo:", StringComparison.Ordinal) || a.StartsWith(kind + "item:", StringComparison.Ordinal));
                bool first = key.StartsWith(kind + "ammo:", StringComparison.Ordinal) || key.StartsWith(kind + "item:", StringComparison.Ordinal);
                if (asked.Contains(key) || (waits && !first)) kept.Add(key);
            }
            return string.Join(Between.ToString(), kept);
        }
    }
}
