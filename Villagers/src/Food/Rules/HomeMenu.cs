using System;
using System.Collections.Generic;

namespace Villagers
{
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
    /// time, a porridge or a pottage for each biome from the Black Forest on, a bread for each from the Plains
    /// on, then a beer for each biome too, twenty at a time. No game is in here, so the tests can run it.
    /// </summary>
    internal static class HomeMenu
    {
        public const float DishSeconds = 2700f; // 45 minutes, a day and a half: two a day keep someone fed
        public const float DishRegen = 1f;
        public const int Batch = 10;            // of every rye dish
        public const int BeerBatch = 20;        // of every beer, from one base

        // the crop: every new wanderer carries a little of the grain, which is its own seed, and traders of the Black Forest sell it
        public const string Rye = "vlg_rye", Flour = "vlg_rye_flour", Sapling = "vlg_sapling_rye", Plant = "vlg_pickable_rye";
        public const int CarriedLeast = 1, CarriedMost = 2, RyeSold = 5; // sold: how many at a time, as carrots
        public const int RyeBiome = 1, FlourBiome = 4; // the Black Forest's traders, the Plains' windmill
        private const int FlourKept = 10, RyeLeft = 20;

        /// <summary>
        /// How much rye may go to the mill while nobody set an amount of flour: enough flour for two batches of bread, and never
        /// the last of the rye, which is for porridge, beer and the next sowing. More when the breads players ordered take more.
        /// </summary>
        public static int ToMill(int rye, int flour, int ordered = 0) => Math.Max(0, Math.Min(rye - RyeLeft, Math.Max(FlourKept, ordered) - flour));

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

        /// <summary>Health and stamina, by biome.</summary>
        private static readonly int[] s_good = { 14, 18, 26, 27, 32, 34, 39, 44 };

        public static readonly HomeDish[] Dishes =
        {
            Skewers("mushroom", "Mushroom", "Mushroom", "One mushroom goes a long way when it's shared out on sticks.",
                FoodLooks.Skewer(0x5c2014, 0xa84a2c, 0xa07c50, 0xe0c090, 0x5c2014, 0xa84a2c), FoodLooks.Skewer(0x8c2418, 0xc83c28, 0xbcaa8c, 0xece0c8, 0x8c2418, 0xc83c28)),
            Skewers("neck", "Neck", "NeckTail", "Small bites of neck tail, crisp at the edges.",
                FoodLooks.Skewer(0x6a3c22, 0xb87a4c, 0x3c4424, 0x7c7c44, 0x6a3c22, 0xb87a4c), FoodLooks.Skewer(0x94443c, 0xd0827a, 0x3c5a34, 0x78965c, 0x94443c, 0xd0827a)),

            Porridge("blueberry", "Blueberry", 1, "Blueberries", null, "Rye boiled soft, blue all the way down.", FoodLooks.Porridge(1, 0x2c2850, 0x5c5490,
                Berry(-0.03f, 0.206f, -0.04f), Berry(0.05f, 0.207f, 0.0f), Berry(0.03f, 0.201f, -0.08f), Berry(0.12f, 0.191f, -0.05f), Berry(-0.02f, 0.185f, -0.125f))),
            Pottage("carrot", "Carrot", 1, "Mushroom", "Carrot", "The pot never leaves the fire. Someone keeps adding carrots.", new FoodLook
            {
                Model = "CarrotSoup", Dabs = new[] { new Dab(0f, 0f, 1f, 1f, 0x3a2a1e, 0x8c6846), new Dab(0.44f, 0f, 1f, 0.56f, 0x7a4c1c, 0xb8843c, true) },
                On = new[] { new Topping("Mushroom", 0.02f, 0.126f, 0.07f, 0.12f, 20f, 40f), new Topping("Mushroom", -0.06f, 0.117f, -0.01f, 0.11f, -30f, 100f, 20f) }
            }),

            Porridge("thistle", "Thistle", 2, "Honey", "Thistle", "The thistles are boiled first. The honey hides the rest.", FoodLooks.Porridge(2, 0x9c6414, 0xe0a83c,
                new Topping("Thistle", 0.05f, 0.210f, -0.05f, 0.25f, 84f, 50f), new Topping("Thistle", 0.0f, 0.215f, -0.01f, 0.22f, 84f, 200f))),
            Pottage("turnip", "Turnip", 2, "Mushroom", "Turnip", "Turnips from the bog, mushrooms from wherever it's dry.", FoodLooks.Pottage(2, 0x6a5a24, 0xf0e6bc,
                new Topping("Mushroom", 0.09f, 0.145f, 0.0f, 0.13f, 20f, 40f), new Topping("Turnip", 0.0f, 0.152f, -0.02f, 0.30f, 84f, 40f))),

            Porridge("onion", "Onion", 3, "Onion", "Honey", "Onions fried in honey. Worth coming in out of the snow for.", FoodLooks.Porridge(3, 0x9c6414, 0xe0a83c,
                new Topping("Onion", 0.05f, 0.186f, -0.06f, 0.10f, 10f, 20f, 20f), new Topping("Onion", -0.04f, 0.194f, -0.02f, 0.09f, -10f, 140f), new Topping("Onion", 0.05f, 0.193f, 0.05f, 0.09f, 20f, 250f, -10f))),
            Pottage("onion", "Onion", 3, "Onion", "Turnip", "Onions, with whatever root is left in the cellar.", FoodLooks.Ringed(3, 0x8a6c3c, 0xd0b078)),

            Porridge("cloudberry", "Cloudberry", 4, "Cloudberry", null, "A cloudberry in the middle, for whoever eats fastest.", FoodLooks.Porridge(4, 0x9c4a10, 0xd8842c,
                new Topping("Cloudberry", 0f, 0.198f, -0.01f, 0.12f, 0f, 30f), new Topping("Cloudberry", 0.115f, 0.188f, -0.05f, 0.075f, 20f, 100f), new Topping("Cloudberry", -0.03f, 0.176f, -0.12f, 0.07f, 0f, 200f))),
            Pottage("cloudberry", "Cloudberry", 4, "Cloudberry", "Carrot", "Thick enough to stand a spoon in.", new FoodLook
            {
                Model = "CarrotSoup", Dabs = new[] { new Dab(0f, 0f, 1f, 1f, 0x5e3826, 0xb07a54), new Dab(0.44f, 0f, 1f, 0.56f, 0xa86820, 0xdca44c, true) },
                On = new[] { new Topping("Cloudberry", 0.0f, 0.121f, -0.05f, 0.10f, 0f, 30f), new Topping("Cloudberry", -0.02f, 0.121f, 0.07f, 0.09f, 0f, 160f) }
            }),
            Bread("rye", "Rye", 4, null, "Dark, dense, good for days.", FoodLooks.Loaf(0x2e1a0c, 0xb47c44), FoodLooks.Dough(0x7c6850, 0xccb898)),

            Porridge("magecap", "Magecap", 5, "MushroomMagecap", null, "Blue, and a little loud.", FoodLooks.Porridge(5, 0x5a5a70, 0x9c9cb4,
                new Topping("MushroomMagecap", 0.06f, 0.190f, -0.06f, 0.27f, 84f, 60f), new Topping("MushroomMagecap", 0.0f, 0.199f, 0.0f, 0.24f, 84f, 230f))),
            Pottage("jotunpuff", "Jotun puff", 5, "MushroomJotunPuffs", null, "It glows a little. Eat it anyway.", FoodLooks.Pottage(5, 0x6a4a28, 0xe4c088,
                new Topping("MushroomJotunPuffs", 0.05f, 0.138f, -0.05f, 0.22f, 48f, 60f), new Topping("MushroomJotunPuffs", -0.08f, 0.139f, 0.06f, 0.20f, 48f, 200f))),
            Bread("magecap", "Magecap rye", 5, "MushroomMagecap", "Blue in the middle. Don't ask it questions.",
                FoodLooks.Loaf(0x2a201c, 0x947a68, new Topping("MushroomMagecap", 0.06f, 0.252f, -0.05f, 0.32f, 93f, 190f), new Topping("MushroomMagecap", -0.04f, 0.254f, 0.05f, 0.32f, 93f, 350f)),
                FoodLooks.Dough(0x6c6660, 0xbcb4aa, new Topping("MushroomMagecap", 0.01f, 0.186f, -0.02f, 0.28f, 88f, 200f))),

            Porridge("fiddlehead", "Fiddlehead", 6, "Fiddleheadfern", "Honey", "Curled ferns in honey, on rye.", FoodLooks.Porridge(6, 0x9c6414, 0xe0a83c,
                new Topping("Fiddleheadfern", 0f, 0.199f, 0f, 0.13f, 0f, 30f), new Topping("Fiddleheadfern", 0.10f, 0.170f, -0.10f, 0.09f, 0f, 160f))),
            Pottage("smokepuff", "Smoke puff", 6, "MushroomSmokePuff", "Onion", "Smoke puffs with onion. It tastes of campfire.", FoodLooks.Ringed(6, 0x4c2c1c, 0x94603c,
                new Topping("MushroomSmokePuff", 0.05f, 0.166f, -0.07f, 0.13f, 15f, 30f), new Topping("MushroomSmokePuff", -0.10f, 0.171f, 0.03f, 0.11f, -20f, 120f))),
            Bread("fiddlehead", "Fiddlehead rye", 6, "Fiddleheadfern", "Green where it's cut.",
                FoodLooks.Loaf(0x2c2012, 0xa07c40, new Topping("Fiddleheadfern", 0.02f, 0.241f, -0.17f, 0.16f, 0f, 30f), new Topping("Fiddleheadfern", 0f, 0.257f, 0.04f, 0.17f, 0f, 150f)),
                FoodLooks.Dough(0x70684c, 0xbcb490, new Topping("Fiddleheadfern", 0f, 0.187f, 0f, 0.13f, 0f, 30f))),

            Porridge("lingonberry", "Lingonberry", 7, "Lingonberry", null, "Sour red berries on warm rye.", FoodLooks.Porridge(7, 0x6c0c14, 0xb42028,
                new Topping("Lingonberry", 0f, 0.206f, -0.02f, 0.13f, 0f, 30f), new Topping("Lingonberry", 0.115f, 0.192f, -0.045f, 0.09f, 0f, 120f), new Topping("Lingonberry", -0.02f, 0.182f, -0.118f, 0.08f, 0f, 220f))),
            Pottage("kale", "Kale", 7, "Kale", null, "Kale thickened with rye, for the longest nights.", FoodLooks.Pottage(7, 0x4c5c20, 0xd8d8a0,
                new Topping("Kale", 0.05f, 0.155f, -0.04f, 0.25f, -14f, 330f), new Topping("Kale", -0.06f, 0.156f, 0.04f, 0.26f, -18f, 290f), new Topping("Kale", 0.0f, 0.152f, -0.10f, 0.18f, -14f, 20f))),
            Bread("oat", "Oat rye", 7, "Oat", "Oats on the crust, oats in the crumb.",
                FoodLooks.Loaf(0x4c3018, 0xcc9854, Oats(0f, 0.250f, -0.2f, 30f), Oats(0.02f, 0.268f, 0f, 100f), Oats(0f, 0.248f, 0.2f, 200f)),
                FoodLooks.Dough(0x8c785c, 0xd8c8a8, Oats(0f, 0.182f, -0.09f, 30f), Oats(0f, 0.182f, 0.09f, 120f)))
        };

        private static Topping Berry(float x, float y, float z) => new Topping("Blueberries", x, y, z, 0.065f, 20f, x * 900f, 0f, true);
        private static Topping Oats(float x, float y, float z, float yaw) => new Topping("Oat", x, y, z, 0.19f, 0f, yaw);

        public static readonly HomeBeer[] Beers =
        {
            Beer("blueberry", "Blueberry rye beer", 1, "Blueberries", "It turns your teeth blue.", FoodLooks.Tankard(1, 0x4a2844, 0xe4d8dc,
                new Topping("Blueberries", 0.035f, 0.294f, -0.03f, 0.042f, 20f, 0f, 0f, true), new Topping("Blueberries", 0f, 0.287f, -0.045f, 0.038f, 0f, 90f, 0f, true)),
                FoodLooks.Wort(0x3a2438, 0x7c5a7c, new Topping("Blueberries", 0.06f, 0.199f, -0.06f, 0.07f, 20f, 0f, 0f, true), new Topping("Blueberries", -0.08f, 0.197f, 0f, 0.07f, 0f, 50f, 0f, true), new Topping("Blueberries", 0.02f, 0.197f, 0.09f, 0.07f, 0f, 90f, 0f, true))),
            Beer("thistle", "Thistle rye beer", 2, "Thistle", "Dark, bitter, a little bit alive.", FoodLooks.Tankard(2, 0x4a3a14, 0xd8c8a0, new Topping("Thistle", 0.02f, 0.300f, -0.02f, 0.15f, 84f, 50f)),
                FoodLooks.Wort(0x3a3214, 0x86743c, new Topping("Thistle", 0f, 0.210f, 0f, 0.34f, 84f, 60f))),
            Beer("frost", "Frost rye beer", 3, "FreezeGland", "Cold to the last drop.", FoodLooks.Tankard(3, 0xc8b878, 0xf0f0ec, new Topping("FreezeGland", 0.02f, 0.292f, -0.02f, 0.06f, 20f, 30f)),
                FoodLooks.Wort(0x8c8258, 0xd8d0a4, new Topping("FreezeGland", 0.02f, 0.196f, -0.02f, 0.17f, 0f, 30f))),
            Beer("cloudberry", "Cloudberry rye beer", 4, "Cloudberry", "What every other beer is measured against.", FoodLooks.Tankard(4, 0xd08a1c, 0xf6e8c8, new Topping("Cloudberry", 0.02f, 0.290f, -0.02f, 0.055f, 0f, 30f)),
                FoodLooks.Wort(0x945c14, 0xe0a840, new Topping("Cloudberry", 0.05f, 0.187f, -0.05f, 0.11f, 0f, 30f), new Topping("Cloudberry", -0.07f, 0.188f, 0.05f, 0.10f, 0f, 160f))),
            Beer("sap", "Sap rye beer", 5, "Sap", "Black as the mist at night, with a shine in it.", FoodLooks.Tankard(5, 0x24140c, 0xc49c6c), FoodLooks.Wort(0x1e120c, 0x5c3c24)),
            Beer("vineberry", "Vineberry rye beer", 6, "Vineberry", "Green as the berries, twice as sharp.", FoodLooks.Tankard(6, 0x98a83c, 0xe8ecc8, new Topping("Vineberry", 0.01f, 0.294f, -0.01f, 0.13f, 0f, 100f)),
                FoodLooks.Wort(0x5c6424, 0xb0b860, new Topping("Vineberry", 0f, 0.198f, 0f, 0.26f, 0f, 60f))),
            Beer("lingonberry", "Lingonberry rye beer", 7, "Lingonberry", "Pale, smooth, with a red berry at the bottom.", FoodLooks.Tankard(7, 0xd8a868, 0xf8ece0, new Topping("Lingonberry", 0.02f, 0.295f, -0.02f, 0.065f, 0f, 30f)),
                FoodLooks.Wort(0x9c6844, 0xd8b080, new Topping("Lingonberry", 0.05f, 0.196f, -0.05f, 0.11f, 0f, 30f), new Topping("Lingonberry", -0.07f, 0.196f, 0.05f, 0.10f, 0f, 160f)))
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

        private static HomeDish Bread(string id, string of, int biome, string a, string text, FoodLook look, FoodLook dough) => new HomeDish
        {
            Prefab = "vlg_" + id + "_bread", Name = of + " bread", Biome = biome, Good = s_good[biome], Needs = With(Flour, 5, a, null), Text = text, Look = look,
            RawPrefab = "vlg_" + id + "_dough", RawName = of + " dough", RawText = "Bake it in a stone oven.", RawLook = dough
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
