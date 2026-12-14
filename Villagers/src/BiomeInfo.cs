using System;

namespace Villagers
{
    /// <summary>The world's biomes in the order they're reached (tier 0 Meadows .. 7 Deep North), and each one's boss.</summary>
    internal static class BiomeInfo
    {
        public static readonly string[] Ids = { "meadows", "blackforest", "swamp", "mountain", "plains", "mistlands", "ashlands", "deepnorth" };
        public static readonly string[] Names = { "Meadows", "Black Forest", "Swamp", "Mountain", "Plains", "Mistlands", "Ashlands", "Deep North" };

        // By tier (Deep North has no boss yet): the key the game sets when it's beaten, its name, its trophy.
        public static readonly string[] BossKeys =
            { "defeated_eikthyr", "defeated_gdking", "defeated_bonemass", "defeated_dragon", "defeated_goblinking", "defeated_queen", "defeated_fader" };
        public static readonly string[] BossNames = { "Eikthyr", "The Elder", "Bonemass", "Moder", "Yagluth", "The Queen", "Fader" };
        public static readonly string[] BossTrophies =
            { "TrophyEikthyr", "TrophyTheElder", "TrophyBonemass", "TrophyDragonQueen", "TrophyGoblinKing", "TrophySeekerQueen", "TrophyFader" };

        /// <summary>The boss of the biome with this id ("" for none).</summary>
        public static string BossKeyOf(string id)
        {
            int i = Array.IndexOf(Ids, id);
            return i >= 0 && i < BossKeys.Length ? BossKeys[i] : "";
        }

        /// <summary>The boss's name for its key; anything else passes through.</summary>
        public static string BossName(string key)
        {
            int i = Array.IndexOf(BossKeys, key);
            return i >= 0 ? BossNames[i] : key;
        }
    }
}
