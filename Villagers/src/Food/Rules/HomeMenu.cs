using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>Which game model something borrows, and its colours.</summary>
    internal class FoodLook
    {
        public string Model = "";
        public Dab[] Dabs = new Dab[0];
        public int Drink = -1, Foam = -1; // a tankard's beer and the foam on it, each a colour of its own (-1: none)
    }

    internal class Ingredient
    {
        public readonly string Item;
        public readonly int Amount;
        public Ingredient(string item, int amount) { Item = item; Amount = amount; }
    }

    internal class HomeDish
    {
        public string Prefab = "", Name = "", Text = "";
        public int Biome, Good, Makes;     // Good: health and stamina alike
        public Ingredient[] Needs = new Ingredient[0];
        public FoodLook Look;
        public string RawPrefab = "", RawName = "", RawText = ""; // cut up by hand, then roasted
        public FoodLook RawLook;

        /// <summary>
        /// The cauldron level it needs, as the game's own meals do: 1 in the Black Forest, then one more for each biome.
        /// Each upgrade of the cauldron is built from things of the biome it's for, up to the smoker (7) in the Deep North.
        /// </summary>
        public int CauldronLevel => Math.Max(1, Biome);
    }

    internal class HomeBeer
    {
        public string Prefab = "", Name = "", Text = "";
        public string BasePrefab = "", BaseName = ""; // none: ready as it's made
        public int Biome, Makes;
        public Ingredient[] Needs = new Ingredient[0];
        public FoodLook Look, BaseLook;
    }

    /// <summary>The home dishes and the beers: two dishes and a beer for each biome. No game is in here, so the tests can run it.</summary>
    internal static class HomeMenu
    {
        public const float DishSeconds = 2700f; // 45 minutes, a day and a half: two a day keep someone fed
        public const float DishRegen = 1f;
        public const int Fermented = 18;        // from one base, three times a mead's

        private static readonly Dictionary<string, HomeDish> s_dishes = new Dictionary<string, HomeDish>(StringComparer.Ordinal);
        private static readonly Dictionary<string, HomeBeer> s_beers = new Dictionary<string, HomeBeer>(StringComparer.Ordinal);
        private static readonly HashSet<string> s_ours = new HashSet<string>(StringComparer.Ordinal);

        public static bool IsDish(string prefab) => prefab != null && s_dishes.ContainsKey(prefab);
        public static bool IsBeer(string prefab) => prefab != null && s_beers.ContainsKey(prefab);

        /// <summary>Any of these, raw skewers and beer bases too. Traders don't stock them.</summary>
        public static bool IsOurs(string prefab) => prefab != null && s_ours.Contains(prefab);

        private static Ingredient[] Of(string a, int n, string b = null, int m = 0, string c = null, int k = 0)
        {
            var l = new List<Ingredient> { new Ingredient(a, n) };
            if (b != null) l.Add(new Ingredient(b, m));
            if (c != null) l.Add(new Ingredient(c, k));
            return l.ToArray();
        }

        private static FoodLook Skewer(int capLow, int capHigh, int sliceLow, int sliceHigh, int ballLow, int ballHigh) => new FoodLook
        {
            Model = "WolfMeatSkewer",
            Dabs = new[]
            {
                new Dab(0f, 0f, 0.32f, 0.44f, sliceLow, sliceHigh), new Dab(0.46f, 0f, 0.76f, 0.28f, ballLow, ballHigh),
                new Dab(0f, 0.36f, 0.72f, 0.88f, capLow, capHigh)
            }
        };

        private static FoodLook Oatmeal(int bowlLow, int bowlHigh, int mealLow, int mealHigh, int jamLow, int jamHigh) => new FoodLook
        {
            Model = "OatmealLingonberryJam",
            Dabs = new[]
            {
                new Dab(0f, 0f, 0.26f, 1f, bowlLow, bowlHigh), new Dab(0.26f, 0.62f, 0.62f, 1f, mealLow, mealHigh), new Dab(0.48f, 0.05f, 0.9f, 0.45f, jamLow, jamHigh)
            }
        };

        private static FoodLook Plate(int plateLow, int plateHigh, int mashLow, int mashHigh, int bitsLow, int bitsHigh) => new FoodLook
        {
            Model = "MinceMeatSauce",
            Dabs = new[]
            {
                new Dab(0f, 0f, 1f, 1f, plateLow, plateHigh), new Dab(0f, 0f, 0.35f, 0.33f, mashLow, mashHigh), new Dab(0.53f, 0.05f, 0.73f, 0.29f, bitsLow, bitsHigh)
            }
        };

        private static FoodLook Tankard(int woodLow, int woodHigh, int drink, int foam) => new FoodLook
        {
            Model = "Tankard", Drink = drink, Foam = foam, Dabs = new[] { new Dab(0.1f, 0.18f, 0.8f, 0.35f, woodLow, woodHigh) }
        };

        private static FoodLook Base(int low, int high) => new FoodLook { Model = "MeadBaseTasty", Dabs = new[] { new Dab(0.44f, 0f, 1f, 0.56f, low, high, true) } };

        public static readonly HomeDish[] Dishes =
        {
            new HomeDish
            {
                Prefab = "vlg_mushroom_skewers", Name = "Mushroom skewers", Biome = 0, Good = 14, Makes = 3, Needs = Of("Mushroom", 1),
                Text = "One mushroom goes a long way when it's shared out on sticks.",
                RawPrefab = "vlg_mushroom_skewers_raw", RawName = "Raw mushroom skewers", RawText = "Roast them over a fire.",
                Look = Skewer(0x7a2412, 0xc4552a, 0xb58a55, 0xe8c48c, 0x8a2c14, 0xc85a30), RawLook = Skewer(0xa82412, 0xe8432a, 0xc9bca4, 0xf2e8d4, 0xb02a16, 0xe8482e)
            },
            new HomeDish
            {
                Prefab = "vlg_neck_skewers", Name = "Neck skewers", Biome = 0, Good = 14, Makes = 3, Needs = Of("NeckTail", 1),
                Text = "Small bites of neck tail, crisp at the edges.",
                RawPrefab = "vlg_neck_skewers_raw", RawName = "Raw neck skewers", RawText = "Roast them over a fire.",
                Look = Skewer(0x4a5a2a, 0x8a8a48, 0xa8683c, 0xdc9c62, 0x5a4a24, 0x94783c), RawLook = Skewer(0x4a7038, 0x86b068, 0xb05048, 0xdc8878, 0x4a7038, 0x86b068)
            },
            new HomeDish
            {
                Prefab = "vlg_forest_soup", Name = "Forest soup", Biome = 1, Good = 18, Makes = 4, Needs = Of("Carrot", 1, "RawMeat", 1),
                Text = "Boar and carrot, with plenty of water.",
                Look = new FoodLook { Model = "CarrotSoup", Dabs = new[] { new Dab(0f, 0f, 1f, 1f, 0x3e2a1a, 0x7a5636), new Dab(0.44f, 0f, 1f, 0.56f, 0x7c3c14, 0xd88c3c, true) } }
            },
            new HomeDish
            {
                Prefab = "vlg_miners_hash", Name = "Miner's hash", Biome = 1, Good = 18, Makes = 4, Needs = Of("MushroomYellow", 1, "DeerMeat", 1),
                Text = "Yellow mushrooms mashed with deer, eaten by those who dig.",
                Look = new FoodLook { Model = "MeatballsMashedPoteitr", Dabs = new[]
                {
                    new Dab(0f, 0f, 0.54f, 0.64f, 0xd0a010, 0xf8dc40), new Dab(0.53f, 0f, 1f, 0.5f, 0x4e4a46, 0x86807a), new Dab(0.47f, 0.5f, 1f, 1f, 0x4e4a46, 0x86807a),
                    new Dab(0f, 0.64f, 0.27f, 1f, 0x5a3010, 0x8a5020), new Dab(0.27f, 0.62f, 0.47f, 0.86f, 0x5a2c18, 0x8c4c2c)
                } }
            },
            new HomeDish
            {
                Prefab = "vlg_bog_stew", Name = "Bog stew", Biome = 2, Good = 26, Makes = 4, Needs = Of("Turnip", 1, "Entrails", 1),
                Text = "It's better not to ask which part.",
                Look = new FoodLook { Model = "SerpentStew", Dabs = new[] { new Dab(0f, 0f, 1f, 1f, 0x2e2a22, 0x6a5e48), new Dab(0.44f, 0f, 1f, 0.56f, 0x3e4a1c, 0xb8706a, true) } }
            },
            new HomeDish
            {
                Prefab = "vlg_root_mash", Name = "Root mash", Biome = 2, Good = 26, Makes = 4, Needs = Of("Turnip", 1, "Carrot", 1),
                Text = "Turnip and carrot, boiled soft.",
                Look = new FoodLook { Model = "SpicyMarmalade", Dabs = new[]
                {
                    new Dab(0f, 0f, 0.4f, 0.43f, 0xd07020, 0xf8a850), new Dab(0.66f, 0.68f, 1f, 1f, 0xd8c070, 0xf8ecb0), new Dab(0f, 0.52f, 0.64f, 1f, 0x54402c, 0x8a6c48)
                } }
            },
            new HomeDish
            {
                Prefab = "vlg_onion_broth", Name = "Onion broth", Biome = 3, Good = 27, Makes = 5, Needs = Of("Onion", 1, "WolfMeat", 1),
                Text = "Thin and hot, for coming in out of the snow.",
                Look = new FoodLook { Model = "OnionSoup", Dabs = new[]
                {
                    new Dab(0f, 0f, 0.73f, 1f, 0x4c5560, 0x8c98a4), new Dab(0.62f, 0.62f, 1f, 1f, 0x7a4218, 0xb87434), new Dab(0.74f, 0f, 1f, 0.4f, 0xd8c8a0, 0xfcf4dc)
                } }
            },
            new HomeDish
            {
                Prefab = "vlg_hunters_hash", Name = "Hunter's hash", Biome = 3, Good = 27, Makes = 5, Needs = Of("Onion", 1, "DeerMeat", 1),
                Text = "Whatever the hunter brought back, fried with onion.",
                Look = new FoodLook { Model = "FierySvinstew", Dabs = new[]
                {
                    new Dab(0f, 0f, 0.63f, 0.63f, 0x6a4a2c, 0xa87c50), new Dab(0.5f, 0.54f, 1f, 1f, 0x6a3c1c, 0xa06a34), new Dab(0.7f, 0.13f, 0.95f, 0.44f, 0x6a3020, 0xa05838),
                    new Dab(0.09f, 0.7f, 0.28f, 0.9f, 0xe0b878, 0xfce8b8), new Dab(0.29f, 0.7f, 0.46f, 0.9f, 0x4a2014, 0x84402a)
                } }
            },
            new HomeDish
            {
                Prefab = "vlg_barley_porridge", Name = "Barley porridge", Biome = 4, Good = 32, Makes = 5, Needs = Of("BarleyFlour", 1, "Cloudberry", 1),
                Text = "A cloudberry in the middle, for whoever eats fastest.",
                Look = Oatmeal(0x6a4a2a, 0xa07a4a, 0xd8bc80, 0xf4e0b0, 0xe08418, 0xffc050)
            },
            new HomeDish
            {
                Prefab = "vlg_lox_hash", Name = "Lox hash", Biome = 4, Good = 32, Makes = 5, Needs = Of("LoxMeat", 1, "Onion", 1),
                Text = "One lox feeds the whole village for a week.",
                Look = new FoodLook { Model = "PulledBear", Dabs = new[]
                {
                    new Dab(0f, 0f, 1f, 1f, 0x5a3c22, 0x96683c), new Dab(0.67f, 0f, 1f, 0.46f, 0x6e2a1c, 0xb8604a), new Dab(0.29f, 0.68f, 0.64f, 1f, 0x6e2a1c, 0xb8604a),
                    new Dab(0.04f, 0.76f, 0.29f, 1f, 0xe0c088, 0xfcecc4)
                } }
            },
            new HomeDish
            {
                Prefab = "vlg_puff_hash", Name = "Puff hash", Biome = 5, Good = 34, Makes = 6, Needs = Of("MushroomJotunPuffs", 1, "HareMeat", 1),
                Text = "Jotun puffs burst in the pan. Stand back.",
                Look = Plate(0x3c4452, 0x707c90, 0xd88c18, 0xffc848, 0x8a4438, 0xc07c6a)
            },
            new HomeDish
            {
                Prefab = "vlg_magecap_broth", Name = "Magecap broth", Biome = 5, Good = 34, Makes = 6, Needs = Of("MushroomMagecap", 1, "ChickenMeat", 1),
                Text = "Blue all the way through. The chicken doesn't mind.",
                Look = new FoodLook { Model = "BlackSoup", Dabs = new[]
                {
                    new Dab(0.28f, 0f, 1f, 1f, 0x5a4c40, 0x9a8670), new Dab(0f, 0f, 0.44f, 0.4f, 0x284c94, 0x4c80cc), new Dab(0f, 0.62f, 0.27f, 0.8f, 0x203c88, 0x4060b8),
                    new Dab(0f, 0.8f, 0.27f, 0.95f, 0xe0b890, 0xf8dcc0)
                } }
            },
            new HomeDish
            {
                Prefab = "vlg_fiddlehead_broth", Name = "Fiddlehead broth", Biome = 6, Good = 39, Makes = 6, Needs = Of("Fiddleheadfern", 1, "AsksvinMeat", 1),
                Text = "Asksvin tail and curled ferns. It bites a little.",
                Look = new FoodLook { Model = "FishSoup", Dabs = new[]
                {
                    new Dab(0.53f, 0f, 1f, 1f, 0x2c2624, 0x5c504a), new Dab(0f, 0.2f, 0.58f, 0.76f, 0x9c2c1c, 0xe0683c), new Dab(0f, 0f, 0.54f, 0.18f, 0x6a3424, 0xa86048),
                    new Dab(0f, 0.75f, 0.24f, 1f, 0x7c2450, 0xc05088), new Dab(0.27f, 0.8f, 0.47f, 1f, 0x4c8030, 0x90c458)
                } }
            },
            new HomeDish
            {
                Prefab = "vlg_vineberry_porridge", Name = "Vineberry porridge", Biome = 6, Good = 39, Makes = 6, Needs = Of("Vineberry", 1, "BarleyFlour", 1),
                Text = "The only thing in the Ashlands that isn't burnt.",
                Look = Oatmeal(0x2c2826, 0x5a5048, 0xc8b898, 0xece0c8, 0x6ca050, 0xb8e890)
            },
            new HomeDish
            {
                Prefab = "vlg_kale_stew", Name = "Kale stew", Biome = 7, Good = 44, Makes = 6, Needs = Of("Kale", 1, "MooseMeat", 1),
                Text = "Moose and kale, thick enough to stand a spoon in.",
                Look = new FoodLook { Model = "SealSoup", Dabs = new[]
                {
                    new Dab(0f, 0f, 0.36f, 1f, 0x4c5a68, 0x8494a4), new Dab(0.36f, 0f, 0.67f, 0.33f, 0x2c5a24, 0x5c9444), new Dab(0.42f, 0.46f, 0.61f, 0.86f, 0x5ca040, 0xa4dc78),
                    new Dab(0.67f, 0.7f, 0.87f, 1f, 0x501c18, 0x8a4036), new Dab(0.87f, 0.66f, 1f, 1f, 0x5ca040, 0xa4dc78)
                } }
            },
            new HomeDish
            {
                Prefab = "vlg_oat_porridge", Name = "Oat porridge", Biome = 7, Good = 44, Makes = 6, Needs = Of("Oat", 1, "Lingonberry", 1),
                Text = "Oats with a few lingonberries on top.",
                Look = Plate(0x7a828a, 0xb8c0c8, 0xdcc8a0, 0xf8ecd0, 0xa01020, 0xe03040)
            }
        };

        public static readonly HomeBeer[] Beers =
        {
            new HomeBeer
            {
                Prefab = "vlg_beer_dandelion", Name = "Dandelion beer", Biome = 0, Makes = 6, Needs = Of("Honey", 3, "Raspberry", 3, "Dandelion", 1),
                Text = "Sweet, cloudy, and ready the moment it's stirred.", Look = Tankard(0x6a4a2c, 0xc89c64, 0xf0d850, 0xfcf8dc)
            },
            Brewed("blueberry", "Blueberry ale", 1, Of("Honey", 9, "Blueberries", 9, "Carrot", 3), "It turns your teeth blue.", Tankard(0x3c3a44, 0x8c8498, 0x5850c8, 0xd4ccf4), Base(0x342c80, 0x7c78e0)),
            Brewed("bog", "Bog beer", 2, Of("Honey", 9, "ElderBark", 9, "Turnip", 3), "Dark, bitter, and a little bit alive.", Tankard(0x2a2a1c, 0x6c6844, 0x5a6420, 0xd0cc9c), Base(0x2c3010, 0x748030)),
            Brewed("frost", "Frost ale", 3, Of("Honey", 9, "Raspberry", 9, "FreezeGland", 3), "Cold to the last drop.", Tankard(0x6c7884, 0xd4e0e8, 0xa8e0f8, 0xf4fcff), Base(0x5ca0c8, 0xd0f0fc)),
            Brewed("barley", "Barley beer", 4, Of("Honey", 9, "Barley", 9, "Cloudberry", 3), "What every other beer is measured against.", Tankard(0x7a4c1c, 0xdca048, 0xf0a020, 0xfff4d8), Base(0xb87010, 0xf8c040)),
            Brewed("sap", "Sap stout", 5, Of("Honey", 9, "Barley", 9, "Sap", 3), "Black as the mist at night, with a shine in it.", Tankard(0x241c20, 0x64505a, 0x3c1c14, 0xc89c70), Base(0x201010, 0x643828)),
            Brewed("vineberry", "Vineberry ale", 6, Of("Honey", 9, "Vineberry", 9, "MushroomSmokePuff", 3), "It smokes a little. That's how it should be.", Tankard(0x4a1c14, 0x9c4c38, 0x98d858, 0xe4f8d0), Base(0x4c8028, 0xacec70)),
            Brewed("oat", "Oat beer", 7, Of("Honey", 9, "Oat", 9, "Lingonberry", 3), "Pale and smooth, with a red berry at the bottom.", Tankard(0x5c2c2c, 0xb06a60, 0xe8c890, 0xfffaf0), Base(0xc8a878, 0xf8ecc8))
        };

        private static HomeBeer Brewed(string id, string name, int biome, Ingredient[] needs, string text, FoodLook look, FoodLook baseLook) => new HomeBeer
        {
            Prefab = "vlg_beer_" + id, Name = name, Text = text, BasePrefab = "vlg_beerbase_" + id, BaseName = name + " base", Biome = biome, Makes = Fermented,
            Needs = needs, Look = look, BaseLook = baseLook
        };

        static HomeMenu()
        {
            foreach (HomeDish d in Dishes)
            {
                s_dishes[d.Prefab] = d;
                s_ours.Add(d.Prefab);
                if (d.RawPrefab.Length > 0) s_ours.Add(d.RawPrefab);
            }
            foreach (HomeBeer b in Beers)
            {
                s_beers[b.Prefab] = b;
                s_ours.Add(b.Prefab);
                if (b.BasePrefab.Length > 0) s_ours.Add(b.BasePrefab);
            }
        }
    }
}
