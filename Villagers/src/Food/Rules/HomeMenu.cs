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
        public int Biome, Good, Makes = HomeMenu.Batch; // Good: health and stamina alike
        public Ingredient[] Needs = new Ingredient[0];
        public FoodLook Look;
        public string RawPrefab = "", RawName = "", RawText = ""; // a dough from the cauldron, then baked in the oven
        public bool ByHand;                // or raw skewers, cut up by hand, then roasted over a fire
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
        public string BasePrefab = "", BaseName = "";
        public int Biome;
        public Ingredient[] Needs = new Ingredient[0];
        public FoodLook Look, BaseLook;
    }

    /// <summary>
    /// Food to keep a settlement fed. The Meadows have skewers, three from one mushroom or neck tail. The rest is rye, ten at a
    /// time: a porridge, a pottage and a beer for each biome from the Black Forest on, a bread for each from the Plains
    /// on. No game is in here, so the tests can run it.
    /// </summary>
    internal static class HomeMenu
    {
        public const float DishSeconds = 2700f; // 45 minutes, a day and a half: two a day keep someone fed
        public const float DishRegen = 1f;
        public const int Batch = 10;            // of every rye dish, and of every beer from one base

        // the crop: every new wanderer carries a little of the grain, which is its own seed, and traders of the Black Forest sell it
        public const string Rye = "vlg_rye", Flour = "vlg_rye_flour", Sapling = "vlg_sapling_rye", Plant = "vlg_pickable_rye";
        public const int CarriedLeast = 1, CarriedMost = 2, RyeSold = 5; // sold: how many at a time, as carrots
        public const int RyeBiome = 1, FlourBiome = 4; // the Black Forest's traders, the Plains' windmill
        private const int FlourKept = 10, RyeLeft = 20;

        /// <summary>
        /// How much rye may go to the mill while nobody set an amount of flour: enough flour for two batches of bread, and never
        /// the last of the rye, which is for porridge, beer and the next sowing.
        /// </summary>
        public static int ToMill(int rye, int flour) => Math.Max(0, Math.Min(rye - RyeLeft, FlourKept - flour));

        private static readonly Dictionary<string, HomeDish> s_dishes = new Dictionary<string, HomeDish>(StringComparer.Ordinal);
        private static readonly Dictionary<string, HomeBeer> s_beers = new Dictionary<string, HomeBeer>(StringComparer.Ordinal);
        private static readonly HashSet<string> s_ours = new HashSet<string>(StringComparer.Ordinal);

        public static bool IsDish(string prefab) => prefab != null && s_dishes.ContainsKey(prefab);
        public static bool IsBeer(string prefab) => prefab != null && s_beers.ContainsKey(prefab);

        /// <summary>Any of these, the rye, its flour, dough, raw skewers and beer bases too. Of them all traders stock only the rye.</summary>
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

        private static FoodLook Bowl(int bowlLow, int bowlHigh, int soupLow, int soupHigh) => new FoodLook
        {
            Model = "CarrotSoup", Dabs = new[] { new Dab(0f, 0f, 1f, 1f, bowlLow, bowlHigh), new Dab(0.44f, 0f, 1f, 0.56f, soupLow, soupHigh, true) }
        };

        private static FoodLook All(string model, int low, int high) => new FoodLook { Model = model, Dabs = new[] { new Dab(0f, 0f, 1f, 1f, low, high) } };

        private static FoodLook Tankard(int woodLow, int woodHigh, int drink, int foam) => new FoodLook
        {
            Model = "Tankard", Drink = drink, Foam = foam, Dabs = new[] { new Dab(0.1f, 0.18f, 0.8f, 0.35f, woodLow, woodHigh) }
        };

        private static FoodLook Base(int low, int high) => new FoodLook { Model = "MeadBaseTasty", Dabs = new[] { new Dab(0.44f, 0f, 1f, 0.56f, low, high, true) } };

        public static readonly FoodLook RyeLook = All("Barley", 0x4c4a2c, 0xc4bc8c), FlourLook = All("BarleyFlour", 0x6a5c4c, 0xd8ccb8);
        public static readonly Dab[] PlantDabs = { new Dab(0f, 0f, 1f, 1f, 0x3c4a34, 0xb4b88c) };

        /// <summary>Health and stamina, by biome.</summary>
        private static readonly int[] s_good = { 14, 18, 26, 27, 32, 34, 39, 44 };

        public static readonly HomeDish[] Dishes =
        {
            Skewers("mushroom", "Mushroom", "Mushroom", "One mushroom goes a long way when it's shared out on sticks.",
                Skewer(0x7a2412, 0xc4552a, 0xb58a55, 0xe8c48c, 0x8a2c14, 0xc85a30), Skewer(0xa82412, 0xe8432a, 0xc9bca4, 0xf2e8d4, 0xb02a16, 0xe8482e)),
            Skewers("neck", "Neck", "NeckTail", "Small bites of neck tail, crisp at the edges.",
                Skewer(0x4a5a2a, 0x8a8a48, 0xa8683c, 0xdc9c62, 0x5a4a24, 0x94783c), Skewer(0x4a7038, 0x86b068, 0xb05048, 0xdc8878, 0x4a7038, 0x86b068)),

            Porridge("blueberry", "Blueberry", 1, "Blueberries", null, "Rye boiled soft, blue all the way down.", Oatmeal(0x5a3c22, 0x94683c, 0xa89070, 0xd8c8a8, 0x2c3a90, 0x7080dc)),
            Pottage("carrot", "Carrot", 1, "Mushroom", "Carrot", "The pot never leaves the fire. Someone keeps adding carrots.", Bowl(0x3e2a1a, 0x7a5636, 0x7c3c14, 0xd88c3c)),

            Porridge("thistle", "Thistle", 2, "Honey", "Thistle", "The thistles are boiled first. The honey hides the rest.", Oatmeal(0x2e2a22, 0x6a5e48, 0x9c9070, 0xd0c8a4, 0x4a5a9c, 0x9cb0e8)),
            Pottage("turnip", "Turnip", 2, "Mushroom", "Turnip", "Turnips from the bog, mushrooms from wherever it's dry.", Bowl(0x2e2a22, 0x6a5e48, 0x6a5a1c, 0xd8c85c)),

            Porridge("onion", "Onion", 3, "Onion", "Honey", "Onions fried in honey. Worth coming in out of the snow for.", Oatmeal(0x4c5560, 0x8c98a4, 0xb0a488, 0xe0d8c0, 0x9c6428, 0xe0b070)),
            Pottage("onion", "Onion", 3, "Onion", "Turnip", "Onions, with whatever root is left in the cellar.", Bowl(0x4c5560, 0x8c98a4, 0x8a7450, 0xe8dcb4)),

            Porridge("cloudberry", "Cloudberry", 4, "Cloudberry", null, "A cloudberry in the middle, for whoever eats fastest.", Oatmeal(0x6a4a2a, 0xa07a4a, 0xb8a078, 0xe4d4ac, 0xe08418, 0xffc050)),
            Pottage("cloudberry", "Cloudberry", 4, "Cloudberry", "Carrot", "Thick enough to stand a spoon in.", Bowl(0x6a4a2a, 0xa07a4a, 0x9c6c20, 0xecc878)),
            Bread("rye", "Rye", 4, null, "Dark, dense, good for days.", 0x2c1a10, 0x8a5c38, 0x6a5644, 0xc4b098),

            Porridge("magecap", "Magecap", 5, "MushroomMagecap", null, "Blue, and a little loud.", Oatmeal(0x3c4452, 0x707c90, 0xb0a084, 0xdcd0b4, 0x3c3c9c, 0x8898f0)),
            Pottage("jotunpuff", "Jotun puff", 5, "MushroomJotunPuffs", null, "It glows a little. Eat it anyway.", Bowl(0x3c4452, 0x707c90, 0x284c94, 0x80b0e0)),
            Bread("magecap", "Magecap rye", 5, "MushroomMagecap", "Blue in the middle. Don't ask it questions.", 0x1c1c34, 0x6c6890, 0x4c4c68, 0xb0acc8),

            Porridge("fiddlehead", "Fiddlehead", 6, "Fiddleheadfern", "Honey", "Curled ferns in honey, on rye.", Oatmeal(0x2c2826, 0x5a5048, 0xa89878, 0xd8ccac, 0x4c7428, 0xa4cc68)),
            Pottage("smokepuff", "Smoke puff", 6, "MushroomSmokePuff", "Onion", "Smoke puffs with onion. It tastes of campfire.", Bowl(0x2c2826, 0x5a5048, 0x9c2c1c, 0xe0683c)),
            Bread("fiddlehead", "Fiddlehead rye", 6, "Fiddleheadfern", "Green where it's cut.", 0x20240f, 0x74783c, 0x545c38, 0xb8bc8c),

            Porridge("lingonberry", "Lingonberry", 7, "Lingonberry", null, "Sour red berries on warm rye.", Oatmeal(0x7a828a, 0xb8c0c8, 0xb8a88c, 0xe8dcc0, 0xa01020, 0xe03040)),
            Pottage("kale", "Kale", 7, "Kale", null, "Kale thickened with rye, for the longest nights.", Bowl(0x7a828a, 0xb8c0c8, 0x2c5a24, 0x8cc868)),
            Bread("oat", "Oat rye", 7, "Oat", "Oats on the crust, oats in the crumb.", 0x4c3820, 0xc09c68, 0x8c7858, 0xdcccac)
        };

        public static readonly HomeBeer[] Beers =
        {
            Beer("blueberry", "Blueberry rye beer", 1, "Blueberries", "It turns your teeth blue.", Tankard(0x3c3a44, 0x8c8498, 0x5850c8, 0xd4ccf4), Base(0x342c80, 0x7c78e0)),
            Beer("thistle", "Thistle rye beer", 2, "Thistle", "Dark, bitter, a little bit alive.", Tankard(0x2a2a1c, 0x6c6844, 0x5a6420, 0xd0cc9c), Base(0x2c3010, 0x748030)),
            Beer("frost", "Frost rye beer", 3, "FreezeGland", "Cold to the last drop.", Tankard(0x6c7884, 0xd4e0e8, 0xa8e0f8, 0xf4fcff), Base(0x5ca0c8, 0xd0f0fc)),
            Beer("cloudberry", "Cloudberry rye beer", 4, "Cloudberry", "What every other beer is measured against.", Tankard(0x7a4c1c, 0xdca048, 0xf0a020, 0xfff4d8), Base(0xb87010, 0xf8c040)),
            Beer("sap", "Sap rye beer", 5, "Sap", "Black as the mist at night, with a shine in it.", Tankard(0x241c20, 0x64505a, 0x3c1c14, 0xc89c70), Base(0x201010, 0x643828)),
            Beer("vineberry", "Vineberry rye beer", 6, "Vineberry", "Green as the berries, twice as sharp.", Tankard(0x4a1c14, 0x9c4c38, 0x98d858, 0xe4f8d0), Base(0x4c8028, 0xacec70)),
            Beer("lingonberry", "Lingonberry rye beer", 7, "Lingonberry", "Pale, smooth, with a red berry at the bottom.", Tankard(0x5c2c2c, 0xb06a60, 0xe8c890, 0xfffaf0), Base(0xc8a878, 0xf8ecc8))
        };

        private static Ingredient[] With(string grain, int n, string a, string b) => a == null ? Of(grain, n) : b == null ? Of(grain, n, a, 2) : Of(grain, n, a, 2, b, 2);

        private static HomeDish Porridge(string id, string of, int biome, string a, string b, string text, FoodLook look) => new HomeDish
        {
            Prefab = "vlg_" + id + "_porridge", Name = of + " porridge", Biome = biome, Good = s_good[biome], Needs = With(Rye, 4, a, b), Text = text, Look = look
        };

        private static HomeDish Pottage(string id, string of, int biome, string a, string b, string text, FoodLook look) => new HomeDish
        {
            Prefab = "vlg_" + id + "_pottage", Name = of + " pottage", Biome = biome, Good = s_good[biome], Needs = With(Rye, 4, a, b), Text = text, Look = look
        };

        private static HomeDish Bread(string id, string of, int biome, string a, string text, int low, int high, int doughLow, int doughHigh) => new HomeDish
        {
            Prefab = "vlg_" + id + "_bread", Name = of + " bread", Biome = biome, Good = s_good[biome], Needs = With(Flour, 5, a, null), Text = text, Look = All("Bread", low, high),
            RawPrefab = "vlg_" + id + "_dough", RawName = of + " dough", RawText = "Bake it in a stone oven.", RawLook = All("BreadDough", doughLow, doughHigh)
        };

        private static HomeDish Skewers(string id, string of, string needs, string text, FoodLook look, FoodLook raw) => new HomeDish
        {
            Prefab = "vlg_" + id + "_skewers", Name = of + " skewers", Biome = 0, Good = s_good[0], Makes = 3, ByHand = true, Needs = Of(needs, 1), Text = text, Look = look,
            RawPrefab = "vlg_" + id + "_skewers_raw", RawName = "Raw " + of.ToLowerInvariant() + " skewers", RawText = "Roast them over a fire.", RawLook = raw
        };

        private static HomeBeer Beer(string id, string name, int biome, string flavour, string text, FoodLook look, FoodLook baseLook) => new HomeBeer
        {
            Prefab = "vlg_beer_" + id, Name = name, Text = text, BasePrefab = "vlg_beerbase_" + id, BaseName = name + " base", Biome = biome,
            Needs = Of(Rye, 5, "Honey", 5, flavour, 2), Look = look, BaseLook = baseLook
        };

        static HomeMenu()
        {
            s_ours.Add(Rye);
            s_ours.Add(Flour);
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
                s_ours.Add(b.BasePrefab);
            }
        }
    }
}
