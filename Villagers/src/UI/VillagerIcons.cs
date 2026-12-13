using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.60.7: a picture for each villager on the maps, from the game's own item icons: a worker's job (an axe for a
    /// woodcutter, a pickaxe for a miner...), or a follower's combat role (a sword, a shield, arrows, a staff, a mead).
    /// </summary>
    internal static class VillagerIcons
    {
        private static readonly string[] JobItems =
        {
            "SpearFlint",      // Guard
            "AxeStone",        // Woodcutter
            "PickaxeAntler",   // Miner
            "Raspberry",       // Gatherer
            "Coal",            // Stoker
            "Coins",           // Trader
            "Cultivator",      // Farmer
            "CookedMeat",      // Cook
            "Hammer",          // Repairer
            "Bronze",          // Blacksmith
            "Bow",             // Hunter
            "FishingRod",      // Fisher
            "TrophyBoar",      // Herder
            "Honey",           // Brewer
            "Amber",           // Steward
            "MeadHealthMinor", // Healer (0.73.0)
        };

        private static readonly string[] RoleItems =
        {
            "SwordBronze",     // Melee
            "ShieldWood",      // Tank
            "ArrowWood",       // Archer
            "StaffFireball",   // Mage
            "MeadHealthMinor", // Healer
        };

        private static readonly Dictionary<string, Sprite> s_cache = new Dictionary<string, Sprite>();

        private static Sprite Item(string prefab)
        {
            if (s_cache.TryGetValue(prefab, out Sprite s) && s != null) return s;
            s = UiKit.ItemIcon(prefab);
            if (s != null) s_cache[prefab] = s;
            return s;
        }

        public static string ItemFor(int mode, int job, int role) =>
            mode == (int)Villager.Mode.Work
                ? JobItems[Mathf.Clamp(job, 0, JobItems.Length - 1)]
                : RoleItems[Mathf.Clamp(role, 0, RoleItems.Length - 1)];

        /// <summary>The icon for a villager in this mode, job and combat role; null when the game has no such item.</summary>
        public static Sprite For(int mode, int job, int role) => Item(ItemFor(mode, job, role));

        public static Sprite For(Villager v) =>
            v == null ? null : For((int)v.CurrentMode, (int)v.Job, (int)CombatRole.Chosen(v));
    }
}
