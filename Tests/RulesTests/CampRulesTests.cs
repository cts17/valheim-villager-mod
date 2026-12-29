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

            Add("the Meadows and Black Forest take no guards, and every later biome does", () =>
            {
                for (int b = 0; b < 8; b++) T.Eq(b >= 2, CampRules.Of(b) != null, "biome " + b);
            });

            Add("each biome's own item, and only the Ashlands' drakkar", () =>
            {
                T.Eq("CryptKey", CampRules.Of(2).Item, "Swamp");
                T.Eq("Wishbone", CampRules.Of(3).Item, "Mountain");
                T.Eq("Demister", CampRules.Of(5).Item, "Mistlands");
                foreach (int b in new[] { 4, 6, 7 }) T.Eq("", CampRules.Of(b).Item, "no item " + b);
                foreach (int b in new[] { 2, 3, 4, 5, 6, 7 }) T.Eq(b == 6, CampRules.Of(b).Drakkar, "drakkar " + b);
            });

            Add("any set from the biome itself, light or heavy, or a later one", () =>
            {
                foreach (string a in new[] { "ArmorRootChest", "ArmorIronLegs", "ArmorWolfChest", "ArmorCarapaceLegs" }) T.True(Wears(2, a), "Swamp in " + a);
                foreach (string a in new[] { "ArmorLeatherChest", "ArmorTrollLeatherChest", "ArmorBronzeLegs", "ArmorBerserkerChest" }) T.False(Wears(2, a), "Swamp in " + a);
                foreach (string a in new[] { "ArmorFenringChest", "ArmorWolfLegs", "ArmorPaddedCuirass" }) T.True(Wears(3, a), "Mountain in " + a);
                foreach (string a in new[] { "ArmorRootChest", "ArmorIronLegs" }) T.False(Wears(3, a), "Mountain in " + a);
                foreach (string a in new[] { "ArmorPaddedCuirass", "ArmorLoxLegs", "ArmorBerserkerUndeadChest", "ArmorMageChest" }) T.True(Wears(4, a), "Plains in " + a);
                T.False(Wears(4, "ArmorWolfChest"), "Plains in wolf");
                foreach (string a in new[] { "ArmorCarapaceLegs", "ArmorMageChest", "ArmorFlametalChest" }) T.True(Wears(5, a), "Mistlands in " + a);
                T.False(Wears(5, "ArmorPaddedCuirass"), "Mistlands in padded");
                foreach (string a in new[] { "ArmorFlametalChest", "ArmorMageLegs_Ashlands", "ArmorAshlandsMediumlegs", "ArmorDeepNorthHeavylegs" }) T.True(Wears(6, a), "Ashlands in " + a);
                T.False(Wears(6, "ArmorCarapaceChest"), "Ashlands in carapace");
                T.True(Wears(7, "ArmorDeepNorthMediumChest"), "Deep North in its own"); T.False(Wears(7, "ArmorFlametalChest"), "Deep North in flametal");
                for (int b = 2; b < 8; b++) T.True(CampRules.ArmorText(CampRules.Of(b).ArmorTier) != "any armor", "a name for " + b);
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
                T.Eq("", CampRules.Missing(CampRules.Of(3), true, 2, 3, 2, true, true, true), "all there");
                T.Eq("the Mountain work camp is waiting for a wishbone in a settlement chest", CampRules.Missing(CampRules.Of(3), true, 2, 3, 2, false, true, true), "item");
                T.Eq("the Mountain work camp is waiting for 2 guards in fenris, wolf or later armor (only 1 of the 3 on duty wears it) and a wishbone in a settlement chest",
                    CampRules.Missing(CampRules.Of(3), true, 2, 3, 1, false, true, true), "armor and item");
                T.Eq("the Swamp work camp is waiting for 2 guards in root, iron or later armor (none is on duty and free to go)",
                    CampRules.Missing(CampRules.Of(2), true, 2, 0, 0, true, true, true), "no guards");
                T.Eq("the Ashlands work camp is waiting for a drakkar at a Dock (no cart or other ship goes there)",
                    CampRules.Missing(CampRules.Of(6), true, 2, 2, 2, true, false, true), "ship");
                T.Eq("", CampRules.Missing(CampRules.Of(2), true, 0, 0, 0, true, true, true), "guards set to 0");
                T.Eq("the Swamp work camp is waiting for another guard on duty to stay on patrol", CampRules.Missing(CampRules.Of(2), true, 1, 1, 1, true, true, false), "the only guard would go");
            });

            Add("someone always stays on patrol", () =>
            {
                T.False(CampRules.KeepsWatch(2, 2), "both of two");
                T.True(CampRules.KeepsWatch(3, 2), "two of three");
                T.False(CampRules.KeepsWatch(1, 1), "the only one");
                T.True(CampRules.KeepsWatch(0, 0), "a trip without guards");
            });

            Add("what it takes, in words", () =>
            {
                T.Eq("Mistlands trips take 2 guards in carapace, eitr-weave or later armor, with another left on patrol; miners also a wisplight from a chest", CampRules.Takes(CampRules.Of(5), 2, true), "Mistlands");
                T.Eq("Mistlands trips take 1 guard in carapace, eitr-weave or later armor, with another left on patrol", CampRules.Takes(CampRules.Of(5), 1, false), "one guard");
                T.Eq("Mistlands trips take 2 guards in carapace, eitr-weave or later armor, with another left on patrol", CampRules.Takes(CampRules.Of(5), 2, false), "no ore there");
                T.Eq("Mountain trips take a wishbone from a chest for the miners", CampRules.Takes(CampRules.Of(3), 0, true), "Mountain, no guards");
                T.Eq("", CampRules.Takes(CampRules.Of(4), 0, false), "Plains, no guards");
                T.Eq("Ashlands trips take a drakkar (no other way)", CampRules.Takes(CampRules.Of(6), 0, true), "Ashlands, no guards");
            });

            Add("ore its builder picks up first, and never building stone", () =>
            {
                foreach (string o in new[] { "CopperOre", "TinOre", "IronScrap", "SilverOre", "CopperScrap", "Softtissue", "FlametalOreNew", "SomeModOre" }) T.True(CampRules.FindFirst(o), o);
                foreach (string o in new[] { "BlackMarble", "Grausten", "Obsidian" }) T.False(CampRules.FindFirst(o), o);
                T.Eq("Iron", CampRules.BarOf("IronScrap"), "iron"); T.Eq("FlametalNew", CampRules.BarOf("FlametalOreNew"), "flametal"); T.Eq("", CampRules.BarOf("Softtissue"), "no bar");
                T.Eq("a work camp is waiting for you to pick up Copper ore and Tin ore yourself first", CampRules.WaitsForFind(new List<string> { "Copper ore", "Tin ore" }), "idle line");
                T.Eq("Miners leave Silver ore until you've picked some up", CampRules.LeftForFind(new List<string> { "Silver ore" }, true), "window");
            });

            Add("what a trip has guards for", () =>
            {
                int alone = CampRules.Mark(0, true), mountain = CampRules.Mark(3, true), without = CampRules.Mark(3, false);
                T.Eq(3, CampRules.BiomeOf(mountain), "biome"); T.Eq(3, CampRules.BiomeOf(without), "biome without the item"); T.Eq(0, CampRules.BiomeOf(alone), "alone");
                T.True(CampRules.Covers(alone, true, 0), "ore that needs no guards"); T.False(CampRules.Covers(alone, false, 2), "Swamp wood alone");
                T.True(CampRules.Covers(mountain, true, 3), "silver"); T.False(CampRules.Covers(mountain, true, 2), "Swamp ore without its key");
                T.False(CampRules.Covers(without, true, 3), "silver without the wishbone"); T.True(CampRules.Covers(without, false, 3), "Mountain wood without it");
                T.True(CampRules.Covers(mountain, false, 2), "Swamp game with Mountain guards"); T.False(CampRules.Covers(mountain, false, 4), "Plains game with them");
            });

            Add("a trip from before the update brings back anything", () =>
            {
                for (int b = 0; b < 8; b++) { T.True(CampRules.Covers(0, true, b), "ore " + b); T.True(CampRules.Covers(0, false, b), "other " + b); }
            });

            Add("fish: a bait a cast, and what isn't used is left", () =>
            {
                T.Eq(25, CampRules.BaitFor(15, 0.6f), "bait for 15");
                T.Eq(15, CampRules.Catch(15f, 25, 0.6f, out int used), "all of them"); T.Eq(25, used, "used");
                T.Eq(6, CampRules.Catch(15f, 10, 0.6f, out used), "short of bait"); T.Eq(10, used, "all of it used");
                T.Eq(3, CampRules.Catch(3f, 25, 0.6f, out used), "few fish"); T.Eq(5, used, "the rest comes home");
                T.Eq(0, CampRules.Catch(15f, 0, 0.6f, out used), "no bait"); T.Eq(0, used, "none used");
            });

            Add("rocks shrink by whole pieces, and the rest stays owed", () =>
            {
                T.Eq(4, CampRules.Break(0.25f, 16, 16, out float rest), "a quarter of 16"); T.True(rest < 0.001f, "nothing left over");
                T.Eq(0, CampRules.Break(0.05f, 16, 16, out rest), "less than a piece"); T.True(rest == 0.05f, "kept for the next trip");
                T.Eq(1, CampRules.Break(0.1f, 16, 16, out rest), "one piece"); T.True(rest > 0.03f && rest < 0.04f, "and a bit owed");
                T.Eq(3, CampRules.Break(0.5f, 16, 3, out rest), "no more than there are"); T.True(rest == 0f, "used up");
                // the share a camp can take is the same before and after the pieces come off
                CampRules.Break(0.1f, 16, 12, out rest);
                T.True(Math.Abs(CampRules.Share(12, 16, 0.1f) - CampRules.Share(11, 16, rest)) < 0.001f, "the same share");
                T.True(CampRules.Share(2, 16, 0.5f) == 0f, "never below nothing");
            });

            Add("what a rock holds: the camp's list and its pieces, never subtracted twice", () =>
            {
                var full = new Dictionary<string, float> { ["CopperOre"] = 100f };
                Dictionary<string, float> Known(float n) => new Dictionary<string, float> { ["CopperOre"] = n };
                float Left(float? known, float share, out float unpaid) => CampRules.Left(full, known == null ? null : Known(known.Value), share, out unpaid)["CopperOre"];
                T.True(Left(null, 1f, out float u) == 100f && u == 0f, "a new rock");
                T.True(Left(null, 0.4f, out u) == 40f && u == 0f, "a new one, part mined by a player");
                T.True(Left(70f, 0.7f, out u) == 70f && u == 0f, "a trip took 30, and it's owed or off");
                T.True(Math.Abs(Left(70f, 0.5f, out u) - 50f) < 0.01f && u == 0f, "and a player 20 more");
                T.True(Left(60f, 1f, out u) == 60f && Math.Abs(u - 0.4f) < 0.001f, "worked before rocks shrank: 40 to come off");
                T.True(Left(99f, 1f, out u) == 99f && u == 0f, "rounding is no debt");
                // two metals: what's gone of one doesn't eat into the other
                var both = new Dictionary<string, float> { ["IronScrap"] = 20f, ["CopperScrap"] = 20f };
                Dictionary<string, float> two = CampRules.Left(both, new Dictionary<string, float> { ["IronScrap"] = 0f, ["CopperScrap"] = 20f }, 0.5f, out u);
                T.True(two["IronScrap"] == 0f && two["CopperScrap"] == 20f && u == 0f, "iron gone, copper whole");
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
