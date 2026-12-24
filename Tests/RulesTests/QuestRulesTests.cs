using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>What a quest board's quests are worth, and which are elite.</summary>
    internal static class QuestRulesTests
    {
        private static int Pay(string target, int kills, float health, float hit, int tier)
        {
            float worth = QuestRules.Worth(target, health, hit, tier);
            bool elite = QuestRules.Elite(target, worth, QuestRules.Usual(tier));
            return QuestRules.Coins(QuestRules.HuntTotal(kills, QuestRules.Total(1f, worth, QuestRules.Rarity(QuestRules.DefaultRarity, target), elite, 1.5f), elite), 1f, 0);
        }

        private static void Rated()
        {
            T.Eq(54f, QuestRules.Worth("Greydwarf", 40f, 14f, 1), "health plus hit");
            T.Eq(35f, QuestRules.Worth("Boar*", 10f, 10f, 0), "a star: twice the health, half as much hit again");
            T.Eq(70f, QuestRules.Worth("Boar***", 10f, 10f, 0, 1f, 1f) - 10f, "three stars, by the shares given");
            T.Eq(QuestRules.Usual(1), QuestRules.Worth("", 0f, 0f, 1), "unknown: as an ordinary one");
            T.Eq(1f, QuestRules.Rarity(QuestRules.DefaultRarity, "Greydwarf"), "not listed: common");
            T.Eq(1.5f, QuestRules.Rarity(QuestRules.DefaultRarity, "Troll"), "a troll is uncommon");
            T.Eq(2f, QuestRules.Rarity(QuestRules.DefaultRarity, "Skeleton_Poison"), "rancid remains are rare");
            T.Eq(2f, QuestRules.Rarity(QuestRules.DefaultRarity, "Boar*"), "so is a star");
            T.Eq(2f, QuestRules.Rarity(QuestRules.DefaultRarity, "Boar**"), "two stars are as rare as one");
            T.Eq(true, QuestRules.Same("Boar**", "boar***"), "star hunts for one creature are the same hunt");
            T.Eq(true, QuestRules.Counts("Goblin**", "Goblin*****"), "five stars count for a two-star hunt");
            T.Eq(true, QuestRules.Counts("Goblin**", "GoblinArcher**"), "so do its variants");
            T.Eq(false, QuestRules.Counts("Goblin**", "Goblin*"), "one star doesn't");
            T.Eq(true, QuestRules.Counts("Goblin", "Goblin***"), "stars count for a plain hunt");
            T.Eq(false, QuestRules.Counts("Goblin**", "Boar**"), "another creature doesn't");
            T.Eq(false, QuestRules.Same("Boar", "Boar*"), "a plain hunt isn't");
            T.Eq(7, QuestRules.TierOf("TrollFrost"), "a frost troll is from the Deep North");
            T.Eq(1, QuestRules.TierOf("Troll"), "a troll from the Black Forest");
            T.Eq(1f, QuestRules.Rarity("Troll:abc, :3, nonsense", "Troll"), "lines that make no sense are skipped");
            T.Eq(false, QuestRules.Elite("Greydwarf_Shaman", 1000f, 54f), "a listed creature goes by the list");
            T.Eq(true, QuestRules.Elite("Greydwarf_Elite", 180f, 54f), "a brute isn't just a greydwarf");
            T.Eq(true, QuestRules.Elite("SomeModBeast", 135f, 54f), "another mod's: elite from 2.5 ordinary ones");
            T.Eq(false, QuestRules.Elite("SomeModBeast", 134f, 54f), "and not below");
        }

        private static void Paid()
        {
            T.Eq(160, Pay("Greydwarf", 20, 40f, 14f, 1), "20 greydwarfs");
            T.Eq(625, Pay("Goblin", 16, 175f, 85f, 4), "16 fulings");
            T.Eq(300, Pay("Troll", 1, 600f, 65f, 1), "a troll");
            T.Eq(75, Pay("Deathsquito", 10, 10f, 40f, 4), "little health still pays for its sting");
            T.Eq(335, QuestRules.Coins(QuestRules.Total(1f, QuestRules.Worth("Goblin**", 175f, 85f, 4, 100f / 150f, 60f / 150f), 2f, true, 1.5f), 1f, 1000), "a two-star fuling with CLLC");
            T.Eq(3, QuestRules.KillsToCap(4, 336.8f * 5f, 1f, 1000), "three two-star fulings reach the cap, so not four");
            T.Eq(3, QuestRules.KillsToCap(3, 187.6f * 5f, 1f, 1000), "three wolves don't, so all three");
            T.Eq(1, QuestRules.KillsToCap(2, 1250f * 5f, 1f, 1000), "always at least one");
            T.Eq(4, QuestRules.KillsToCap(4, 5000f, 1f, 0), "no cap: as listed");
            T.Eq(3, QuestRules.Trophies(20, false), "20 greydwarfs: 3 trophies");
            T.Eq(1, QuestRules.Trophies(3, true), "3 brutes: 1 trophy");
            T.Eq(5, QuestRules.Coins(1f, 1f, 1000), "never less than 5");
            T.Eq(0, QuestRules.Coins(500f, 0f, 1000), "a multiplier of 0 pays nothing");
            T.Eq(1000, QuestRules.Coins(20000f, 1f, 1000), "no quest pays more than the cap");
            T.Eq(4000, QuestRules.Coins(20000f, 1f, 0), "a cap of 0 is none");
            T.Eq(105, QuestRules.TrophyPrice(560f * 1.5f, 0.2f, 0.5f, 10f), "a bear's trophy");
            T.Eq(5, QuestRules.TrophyPrice(10f, 1f, 0.5f, 5f), "a deer's fetches the least its biome pays");
            T.Eq(355, QuestRules.Coins(QuestRules.TrophyTotal(1, 560f * 1.5f * 1.5f, 105f), 1f, 1000), "a bear trophy quest: a kill and the trader's price");
            T.Eq(1f, QuestRules.Size(5f * 54f, 54f), "five ordinary creatures: the biome's experience");
            T.Eq(600f, QuestRules.Xp(200f, 9f), "experience stops at three times the biome's");
            T.Eq(100f, QuestRules.Xp(200f, 0.1f), "it's at least half");
            T.Eq(1f, QuestRules.KillsPerTrophy(0.5f), "a troll's trophy is one kill");
            T.Eq(2.5f, QuestRules.KillsPerTrophy(0.05f), "a rare trophy counts for more, up to a limit");
        }

        private static void EveryBiomeHasBoth()
        {
            for (int tier = 0; tier < QuestRules.Hunts.Length; tier++)
            {
                T.Eq(true, QuestRules.Hunts[tier].Contains("**:"), $"biome {tier} has a star hunt");
                int elite = 0, normal = 0;
                foreach (string line in QuestRules.Hunts[tier].Split(','))
                    if (QuestRules.Elite(line.Trim().Split(':')[0], 0f, 1f)) elite++; else normal++;
                T.Eq(true, elite >= 3 && normal >= 2, $"biome {tier} has normal and elite quests ({normal}, {elite})");
            }
        }

        private static void TwoToOne()
        {
            for (int perDay = 1; perDay <= 5; perDay++)
            {
                int elite = 0;
                for (long day = 0; day < 30; day++)
                    for (int k = 0; k < perDay; k++)
                        if (QuestRules.EliteTurn(day, perDay, perDay, k)) elite++;
                T.Eq(10 * perDay, elite, $"{perDay} a day: one in three");
            }
            int late = 0;
            for (int k = 0; k < 9; k++) if (QuestRules.EliteTurn(12, 3, 9, k)) late++;
            T.Eq(3, late, "three days at once: still one in three");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("quests: what a creature is worth", Rated));
            to.Add(new KeyValuePair<string, Action>("quests: what they pay", Paid));
            to.Add(new KeyValuePair<string, Action>("quests: every biome has normal and elite ones", EveryBiomeHasBoth));
            to.Add(new KeyValuePair<string, Action>("quests: two normal ones for each elite", TwoToOne));
        }
    }
}
