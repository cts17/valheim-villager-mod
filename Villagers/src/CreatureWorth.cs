using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What creatures and their trophies are worth in this game, for the quest board and the traders: QuestRules' sums with the
    /// game's own numbers in them.
    /// </summary>
    internal static class CreatureWorth
    {
        /// <summary>One kill before rarity and the elite bonus. tier: the biome, for a creature the game doesn't have.</summary>
        public static float Of(string creature, int tier)
        {
            Errands.Strength(creature, out float health, out float hit);
            return QuestRules.Worth(creature, health, hit, tier, Cllc.HealthPerStar, Cllc.HitPerStar);
        }

        public static float Ordinary(int tier) => Of(QuestRules.Ordinary[Mathf.Clamp(tier, 0, QuestRules.Ordinary.Length - 1)], tier);

        public static float Rarity(string creature) => QuestRules.Rarity(VillagerConfig.QuestRarity.Value, creature);

        public static bool Elite(string creature, int tier) => QuestRules.Elite(creature, Of(creature, tier), Ordinary(tier));

        /// <summary>How much likelier a trophy drops than the game's own chance (TrophyDropBoost; 0 works it out).</summary>
        private static float DropBoost
        {
            get
            {
                float b = VillagerConfig.TrophyDropBoost.Value;
                return b > 0f ? b : Cllc.On ? 2f : 1f;
            }
        }

        /// <summary>
        /// What a trader pays for a trophy: the trader file's own price if it has one, else by the creature that drops it and how
        /// often it does. A boss's, or one nothing drops, fetches the flat trophyPrice.
        /// </summary>
        public static float Trophy(string prefab)
        {
            TraderConfig c = TraderConfig.Current;
            if (string.IsNullOrEmpty(prefab)) return c.TrophyPrice;
            foreach (VillagerConfig.StockLine l in c.Buys)
                if (l.Prefab.Equals(prefab, System.StringComparison.OrdinalIgnoreCase)) return l.Price;
            c.Trophies.TryGetValue(prefab, out TraderConfig.TrophyLine line);
            if (line != null && line.Price > 0) return line.Price;
            string creature = Errands.DropperOf(prefab, out float chance);
            if (creature == null || Errands.IsBoss(creature)) return c.TrophyPrice;
            int tier = line != null ? System.Array.IndexOf(BiomeInfo.Ids, line.Biome) : QuestRules.TierOf(creature);
            float least = tier >= 0 && c.Values.TryGetValue(BiomeInfo.Ids[tier], out float v) ? v * c.TrophyMinimum : c.TrophyPrice;
            return QuestRules.TrophyPrice(Of(creature, Mathf.Max(0, tier)) * Rarity(creature), chance * DropBoost, c.TrophyShare, least);
        }
    }
}
