// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>What one kind of wanderer carries, as an archer or a mage.</summary>
    internal class Loadout
    {
        public string Name = "";
        public readonly List<KeyValuePair<string, int>> Items = new List<KeyValuePair<string, int>>();
    }

    /// <summary>The loadout lines of the hiring file, and which wanderer gets one.</summary>
    internal static class LoadoutRules
    {
        /// <summary>"archer = Bow, ArrowFlint:30, HelmetLeather". Null when it names no items.</summary>
        public static Loadout Parse(string line)
        {
            line = line ?? "";
            int eq = line.IndexOf('=');
            var l = new Loadout { Name = eq > 0 ? line.Substring(0, eq).Trim() : "" };
            foreach (string part in line.Substring(eq + 1).Split(','))
            {
                string item = part.Trim();
                int amount = 1, colon = item.IndexOf(':');
                if (colon >= 0)
                {
                    if (!int.TryParse(item.Substring(colon + 1).Trim(), out amount) || amount < 1) amount = 1;
                    item = item.Substring(0, colon).Trim();
                }
                if (item.Length > 0) l.Items.Add(new KeyValuePair<string, int>(item, amount));
            }
            return l.Items.Count > 0 ? l : null;
        }

        /// <summary>
        /// Which loadout a new wanderer gets, or -1 for the biome's weapons and armor. roll: 0 up to 100. The first 'chance'
        /// percent is shared evenly among them.
        /// </summary>
        public static int Pick(int count, int chance, float roll)
        {
            if (count <= 0 || chance <= 0 || roll >= chance) return -1;
            return Math.Min(count - 1, Math.Max(0, (int)(roll * count / chance)));
        }

        /// <summary>The percent chance of each armor piece: past the Meadows (tier 0) everyone wears the whole set.</summary>
        public static int ArmorChance(int tier, int chance) => tier > 0 ? 100 : chance;

        /// <summary>Whether a shield goes with the weapons someone carries: not when all of them take both hands.</summary>
        public static bool TakesShield(bool oneHanded, bool twoHanded) => oneHanded || !twoHanded;
    }
}
