using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Villagers
{
    /// <summary>What a settlement's Stock tab says about one item.</summary>
    internal struct StockRule
    {
        /// <summary>Villagers leave this many in the chests (0: they may use them all).</summary>
        public int Min;
        /// <summary>Crafters stop making it at this many (NoMax: not set, 0: never made or gathered).</summary>
        public int Max;

        public const int NoMax = -1;
        public static StockRule None => new StockRule { Min = 0, Max = NoMax };
        public bool IsNone => Min <= 0 && Max < 0;
    }

    /// <summary>The kinds the Stock tab sorts items by, in the order it shows them.</summary>
    internal enum StockKind { Metal, Building, Animal, Pickable, Crop, Food, Mead, Ammo, Other }

    /// <summary>What the game's data says about an item the lists in StockRules don't name (another mod's).</summary>
    [Flags]
    internal enum StockTrait { None = 0, Smelted = 1, Dropped = 2, Picked = 4, Grown = 8, Cooked = 16, Brewed = 32, Eaten = 64, Ammo = 128 }

    /// <summary>The arithmetic behind the Stock tab, and how its rules are written down. No game is in here, so the tests can run it.</summary>
    internal static class StockRules
    {
        public const int Top = 9999;

        // ---------- as text, on the settlement stone: "Wood:50:500,Coal:20:-" (no maximum) ----------

        public static Dictionary<string, StockRule> Parse(string text)
        {
            var d = new Dictionary<string, StockRule>(StringComparer.OrdinalIgnoreCase);
            foreach (string part in (text ?? "").Split(','))
            {
                string[] f = part.Split(':');
                if (f.Length != 3 || f[0].Trim().Length == 0 || !Number(f[1], out int min)) continue;
                int max = Number(f[2], out int m) ? Clamp(m) : StockRule.NoMax;
                var r = new StockRule { Min = Clamp(min), Max = max };
                if (!r.IsNone) d[f[0].Trim()] = r;
            }
            return d;
        }

        public static string ToText(Dictionary<string, StockRule> rules)
        {
            var sb = new StringBuilder();
            foreach (KeyValuePair<string, StockRule> kv in rules)
            {
                if (kv.Value.IsNone) continue;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(kv.Key).Append(':').Append(kv.Value.Min.ToString(CultureInfo.InvariantCulture)).Append(':')
                    .Append(kv.Value.Max < 0 ? "-" : kv.Value.Max.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        private static bool Number(string s, out int n) =>
            int.TryParse(s.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out n);

        // ---------- setting them ----------

        public static int SetMin(int to) => Clamp(to);

        /// <summary>A maximum below 1 is none of your own; "never" has a switch of its own.</summary>
        public static int SetMax(int to) => to <= 0 ? StockRule.NoMax : Clamp(to);

        /// <summary>How far a slider goes: enough for what's usual for a stack this size, more once the number is there.</summary>
        public static int SliderTop(int stack, int now)
        {
            int top = stack <= 1 ? 20 : stack <= 20 ? 100 : 1000;
            while (top < now) top *= 10;
            return Math.Min(Top, top);
        }

        /// <summary>
        /// Running low: less than half of what it's made up to (or of the stock wanted when no maximum is set), or down to what's left for you.
        /// </summary>
        public static bool Low(int held, int min, int max, int wanted)
        {
            if (max == 0) return false;
            int goal = max > 0 ? max : wanted;
            return (goal > 0 && held * 2 < goal) || (min > 0 && held <= min);
        }

        private static int Clamp(int n) => Math.Max(0, Math.Min(Top, n));

        // ---------- what they mean ----------

        /// <summary>How many of 'held' may be used with 'min' kept back.</summary>
        public static int Spare(int held, int min) => Math.Max(0, held - Math.Max(0, min));

        /// <summary>The maximum is reached.</summary>
        public static bool Full(int held, int max) => max >= 0 && held >= max;

        /// <summary>
        /// Whether villagers make an item without being asked for it. A maximum of 0 is never. What isn't crafted (gathered,
        /// hunted, farmed) always may be. Crafted things need a maximum of their own, a place on a building's list, or the
        /// settlement's default crafts turned on.
        /// </summary>
        public static bool MayMake(int max, bool crafted, bool listed, bool defaults) =>
            max != 0 && (!crafted || max > 0 || listed || defaults);

        /// <summary>What the default crafts cover: of food and drink only what the config names, of anything else all of it.</summary>
        public static bool Usual(bool defaults, StockKind kind, bool named) =>
            defaults && (named || (kind != StockKind.Food && kind != StockKind.Mead));

        /// <summary>A maximum of 0: neither made nor gathered. Any other maximum is for crafting only, and gathering has no limit.</summary>
        public static bool Never(int max) => max == 0;

        /// <summary>How many more may be made.</summary>
        public static int Room(int held, int max) => max < 0 ? int.MaxValue : Math.Max(0, max - held);

        /// <summary>An amount another list asks for, never above the maximum.</summary>
        public static int Goal(int wanted, int max) => max < 0 ? wanted : Math.Min(wanted, max);

        /// <summary>A reserve of the config's on top of a minimum that's already held back: only what the minimum doesn't cover.</summary>
        public static int ExtraReserve(int reserve, int min) => Math.Max(0, reserve - Math.Max(0, min));

        // ---------- sorting by type ----------

        private static readonly string[] s_lists =
        {
            // Metal
            "CopperOre CopperScrap Copper TinOre Tin Bronze BronzeScrap BronzeNails IronOre IronScrap Iron IronNails SilverOre Silver " +
            "BlackMetalScrap BlackMetal FlametalOre Flametal FlametalOreNew FlametalNew Chain",
            // Building
            "Wood FineWood RoundLog ElderBark YggdrasilWood Blackwood Stone Flint Obsidian BlackMarble Grausten Coal Resin Tar " +
            "CharcoalResin SulfurStone Crystal",
            // Animal
            "LeatherScraps DeerHide TrollHide BjornHide WolfPelt LoxPelt ScaleHide AskHide RawMeat DeerMeat NeckTail BjornMeat WolfMeat LoxMeat " +
            "SerpentMeat HareMeat BugMeat ChickenMeat AsksvinMeat VoltureMeat BoneMawSerpentMeat FishRaw Feathers HardAntler BoneFragments GreydwarfEye " +
            "Chitin SerpentScale Bloodbag Entrails Ooze WitheredBone Root WolfFang WolfClaw WolfHairBundle FreezeGland Needle Carapace Mandible Bilebag " +
            "GiantBloodSack CharredBone CelestialFeather MorgenSinew MorgenHeart BonemawSerpentTooth ChickenEgg AsksvinEgg",
            // Pickable
            "Raspberry Blueberries Cloudberry Vineberry Mushroom MushroomYellow MushroomBlue MushroomJotunPuffs MushroomMagecap MushroomSmokePuff " +
            "Dandelion Thistle Fiddleheadfern Honey QueenBee RoyalJelly Guck Sap",
            // Crop
            "Carrot CarrotSeeds Turnip TurnipSeeds Onion OnionSeeds Barley BarleyFlour " + HomeMenu.Rye + " " + HomeMenu.Flour + " " + CompostNames.Item + " Flax LinenThread VineberrySeeds BeechSeeds BirchSeeds " +
            "PineCone FirCone Acorn AncientSeed",
        };

        private static Dictionary<string, StockKind> s_known;

        /// <summary>The kind an item is shown under: the lists above, else what the game's data says about it.</summary>
        public static StockKind KindOf(string prefab, StockTrait t)
        {
            if (s_known == null)
            {
                var d = new Dictionary<string, StockKind>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < s_lists.Length; i++)
                    foreach (string name in s_lists[i].Split(' ')) d[name] = (StockKind)i;
                s_known = d;
            }
            if (s_known.TryGetValue(prefab ?? "", out StockKind k)) return k;
            if ((t & StockTrait.Ammo) != 0) return StockKind.Ammo;
            if ((t & StockTrait.Brewed) != 0) return StockKind.Mead;
            if ((t & StockTrait.Smelted) != 0) return StockKind.Metal;
            if ((t & StockTrait.Grown) != 0) return StockKind.Crop;
            if ((t & StockTrait.Dropped) != 0) return StockKind.Animal;
            if ((t & StockTrait.Picked) != 0) return StockKind.Pickable;
            if ((t & (StockTrait.Cooked | StockTrait.Eaten)) != 0) return StockKind.Food;
            return StockKind.Other;
        }
    }
}
