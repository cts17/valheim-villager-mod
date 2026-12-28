namespace Villagers
{
    /// <summary>Which game model something borrows, its colours, and what lies on top.</summary>
    internal class FoodLook
    {
        public string Model = "";
        public Dab[] Dabs = new Dab[0];
        public Topping[] On = new Topping[0];
        public int Drink = -1, Foam = -1; // a tankard's beer and the foam on it, each a colour of its own (-1: none)
    }

    /// <summary>
    /// A game item lying on a dish, in its own colours: its middle in metres from the dish's own origin (up is y), its longest
    /// side in metres, and how it's turned.
    /// </summary>
    internal class Topping
    {
        public readonly string Item;
        public readonly float X, Y, Z, Size, Pitch, Yaw, Roll;
        public readonly bool One; // a single berry of the bunch

        public Topping(string item, float x, float y, float z, float size, float pitch = 0f, float yaw = 0f, float roll = 0f, bool one = false)
        {
            Item = item; X = x; Y = y; Z = z; Size = size; Pitch = pitch; Yaw = yaw; Roll = roll; One = one;
        }
    }

    /// <summary>
    /// How the home dishes, breads and beers look. As with the game's own food, bowls, wood and crusts keep natural colours, a
    /// shade for each biome, and what's in a dish is told by what lies on it: the game's own berries, mushrooms and leaves.
    /// </summary>
    internal static class FoodLooks
    {
        /// <summary>Clay and wood by biome: birch brown, bog oak, stone, red clay, slate, char, pale birch.</summary>
        private static readonly int[] s_low = { 0, 0x3a2a1e, 0x2a261e, 0x47474a, 0x5e3826, 0x2f3136, 0x221d1b, 0x6a5e50 };
        private static readonly int[] s_high = { 0, 0x8c6846, 0x6e6048, 0x94928e, 0xb07a54, 0x74767a, 0x5a4e46, 0xbcac92 };

        /// <summary>A heap of rye porridge with a spoonful of something on it, and more of it round the spoonful.</summary>
        public static FoodLook Porridge(int biome, int spoonLow, int spoonHigh, params Topping[] on) => new FoodLook
        {
            Model = "OatmealLingonberryJam", On = on,
            Dabs = new[]
            {
                new Dab(0f, 0f, 0.26f, 1f, s_low[biome], s_high[biome]), new Dab(0.26f, 0.62f, 0.62f, 1f, 0x8a7048, 0xc8ac7c),
                new Dab(0.48f, 0.05f, 0.9f, 0.45f, spoonLow, spoonHigh)
            }
        };

        /// <summary>A thick pottage with pieces in it, in a deep bowl.</summary>
        public static FoodLook Pottage(int biome, int low, int high, params Topping[] on) => new FoodLook
        {
            Model = "TurnipStew", On = on, Dabs = new[] { new Dab(0f, 0f, 1f, 1f, s_low[biome], s_high[biome]), new Dab(0.44f, 0f, 1f, 0.56f, low, high, true) }
        };

        /// <summary>One with onion rings and a sprig of green.</summary>
        public static FoodLook Ringed(int biome, int low, int high, params Topping[] on) => new FoodLook
        {
            Model = "OnionSoup", On = on, Dabs = new[] { new Dab(0f, 0f, 0.74f, 1f, s_low[biome], s_high[biome]), new Dab(0.64f, 0.65f, 1f, 1f, low, high) }
        };

        public static FoodLook Loaf(int low, int high, params Topping[] on) => new FoodLook { Model = "Bread", On = on, Dabs = Whole(low, high) };
        public static FoodLook Dough(int low, int high, params Topping[] on) => new FoodLook { Model = "BreadDough", On = on, Dabs = Whole(low, high) };

        /// <summary>A wooden tankard, full, with a head on it.</summary>
        public static FoodLook Tankard(int biome, int drink, int foam, params Topping[] on) => new FoodLook
        {
            Model = "Tankard", Drink = drink, Foam = foam, On = on, Dabs = new[] { new Dab(0.1f, 0.18f, 0.8f, 0.35f, s_woodLow[biome], s_woodHigh[biome]) }
        };

        private static readonly int[] s_woodLow = { 0, 0x4a3020, 0x33291c, 0x4c4238, 0x6a4424, 0x3a2c26, 0x2a201c, 0x75604a };
        private static readonly int[] s_woodHigh = { 0, 0xa87a52, 0x7c6848, 0x9c8c7a, 0xc4905a, 0x826a5a, 0x66524a, 0xc8b090 };

        /// <summary>What goes in the fermenter: a wooden bowl of wort with some of the flavour floating in it.</summary>
        public static FoodLook Wort(int low, int high, params Topping[] on) => new FoodLook
        {
            Model = "MeadBaseTasty", On = on, Dabs = new[] { new Dab(0.44f, 0f, 1f, 0.56f, low, high, true) }
        };

        public static FoodLook Skewer(int capLow, int capHigh, int sliceLow, int sliceHigh, int ballLow, int ballHigh) => new FoodLook
        {
            Model = "WolfMeatSkewer",
            Dabs = new[]
            {
                new Dab(0f, 0f, 0.32f, 0.44f, sliceLow, sliceHigh), new Dab(0.46f, 0f, 0.76f, 0.28f, ballLow, ballHigh),
                new Dab(0f, 0.36f, 0.72f, 0.88f, capLow, capHigh)
            }
        };

        public static Dab[] Whole(int low, int high) => new[] { new Dab(0f, 0f, 1f, 1f, low, high) };

        /// <summary>The grain, paler than barley. The plant is the same straw, and stands taller.</summary>
        public static readonly FoodLook Rye = new FoodLook { Model = "Barley", Dabs = Whole(0x6a5020, 0xf0d694) };
        public static readonly FoodLook Flour = new FoodLook
        {
            Model = "BarleyFlour", Dabs = new[] { new Dab(0.3f, 0.5f, 0.68f, 0.81f, 0x5c4a34, 0xa88c66), new Dab(0.58f, 0.81f, 0.8f, 1f, 0x9c8c74, 0xe0d4be) }
        };
        public static readonly FoodLook Ripe = new FoodLook { Dabs = Whole(0x6a5020, 0xf0d694) };
        public static readonly FoodLook Young = new FoodLook { Dabs = Whole(0x3c4a34, 0xa4b484) };
        public const float Taller = 1.25f; // than barley
    }
}
