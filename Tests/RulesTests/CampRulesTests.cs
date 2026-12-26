using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Work camp trips past the Black Forest: what each takes, whose armor will do, and what fills up a load.</summary>
    internal static class CampRulesTests
    {
        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string name, Action a) => tests.Add(new KeyValuePair<string, Action>("camp: " + name, a));
            bool Wears(int biome, string chest) => CampRules.WillDo(CampRules.Of(biome).ArmorTier, CampRules.ArmorTierOf(chest), -1, false);

            Add("the Meadows, Black Forest, Plains and Deep North take no guards", () =>
            {
                foreach (int b in new[] { 0, 1, 4, 7 }) T.True(CampRules.Of(b) == null, "biome " + b);
            });

            Add("each biome's own item, and only the Ashlands' drakkar", () =>
            {
                T.Eq("CryptKey", CampRules.Of(2).Item, "Swamp");
                T.Eq("Wishbone", CampRules.Of(3).Item, "Mountain");
                T.Eq("Demister", CampRules.Of(5).Item, "Mistlands");
                T.Eq("", CampRules.Of(6).Item, "Ashlands");
                foreach (int b in new[] { 2, 3, 5, 6 }) T.Eq(b == 6, CampRules.Of(b).Drakkar, "drakkar " + b);
            });

            Add("any set from the biome before, light or heavy, or a later one", () =>
            {
                foreach (string a in new[] { "ArmorTrollLeatherChest", "ArmorBronzeLegs", "ArmorBerserkerChest", "ArmorRootChest", "ArmorCarapaceLegs" }) T.True(Wears(2, a), "Swamp in " + a);
                T.False(Wears(2, "ArmorLeatherChest"), "Swamp in leather");
                foreach (string a in new[] { "ArmorRootChest", "ArmorIronLegs", "ArmorFenringChest" }) T.True(Wears(3, a), "Mountain in " + a);
                foreach (string a in new[] { "ArmorTrollLeatherChest", "ArmorBronzeChest" }) T.False(Wears(3, a), "Mountain in " + a);
                foreach (string a in new[] { "ArmorPaddedCuirass", "ArmorLoxLegs", "ArmorBerserkerUndeadChest", "ArmorMageChest" }) T.True(Wears(5, a), "Mistlands in " + a);
                T.False(Wears(5, "ArmorWolfChest"), "Mistlands in wolf");
                foreach (string a in new[] { "ArmorCarapaceChest", "ArmorMageLegs", "ArmorAshlandsMediumlegs", "ArmorDeepNorthHeavylegs" }) T.True(Wears(6, a), "Ashlands in " + a);
                T.False(Wears(6, "ArmorPaddedCuirass"), "Ashlands in padded");
            });

            Add("armor from another mod: by its recipe, or by how much it protects", () =>
            {
                T.Eq(-1, CampRules.ArmorTierOf("ArmorSomeModChest"), "not the game's");
                T.True(CampRules.WillDo(4, -1, 4, false), "made of Plains goods");
                T.True(CampRules.WillDo(4, -1, -1, true), "unknown recipe, as good as padded");
                T.False(CampRules.WillDo(4, -1, 3, false), "neither");
                T.False(CampRules.WillDo(4, 3, 7, true), "the game's own goes by its biome alone");
            });

            Add("what's missing, in words", () =>
            {
                T.Eq("", CampRules.Missing(CampRules.Of(3), true, 2, 3, 2, true, true), "all there");
                T.Eq("the Mountain work camp is waiting for a wishbone in a settlement chest", CampRules.Missing(CampRules.Of(3), true, 2, 3, 2, false, true), "item");
                T.Eq("the Mountain work camp is waiting for 2 guards in root, iron or later armor (only 1 of the 3 on duty wears it) and a wishbone in a settlement chest",
                    CampRules.Missing(CampRules.Of(3), true, 2, 3, 1, false, true), "armor and item");
                T.Eq("the Swamp work camp is waiting for 2 guards in troll, bronze or later armor (none is on duty and free to go)",
                    CampRules.Missing(CampRules.Of(2), true, 2, 0, 0, true, true), "no guards");
                T.Eq("the Ashlands work camp is waiting for a drakkar at a Dock (no cart or other ship goes there)",
                    CampRules.Missing(CampRules.Of(6), true, 2, 2, 2, true, false), "ship");
                T.Eq("", CampRules.Missing(CampRules.Of(2), true, 0, 0, 0, true, true), "guards set to 0");
            });

            Add("what it takes, in words", () =>
            {
                T.Eq("Mistlands ore takes 2 guards in padded, lox or later armor and a wisplight from a chest", CampRules.Takes(CampRules.Of(5), 2), "Mistlands");
                T.Eq("Ashlands ore takes a drakkar (no other way)", CampRules.Takes(CampRules.Of(6), 0), "Ashlands, no guards");
            });

            Add("metal before stone, and no black metal from hunters", () =>
            {
                foreach (string s in new[] { "BlackMarble", "Grausten", "Obsidian" }) T.True(CampRules.Filler(s), s);
                foreach (string s in new[] { "SilverOre", "FlametalOreNew", "CopperScrap", "IronScrap", "Softtissue" }) T.False(CampRules.Filler(s), s);
                T.True(CampRules.NeverHunted("BlackMetalScrap"), "scrap");
                T.False(CampRules.NeverHunted("LoxMeat"), "meat");
            });
        }
    }
}
