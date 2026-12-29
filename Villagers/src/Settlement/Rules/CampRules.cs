// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>What a trip to one biome asks for.</summary>
    internal sealed class CampNeed
    {
        public int Biome;           // 0 Meadows .. 7 Deep North, as BiomeInfo counts them
        public string Place = "";   // "Swamp"
        public string Item = "";    // for its ore: the prefab one of the miners carries along ("" for none); it isn't used up
        public string ItemName = "";
        public bool Drakkar;        // no cart and no other ship goes there

        /// <summary>The earliest biome whose armor will do for the guards: the trip's own, so nobody skips ahead of their gear.</summary>
        public int ArmorTier => Biome;
    }

    /// <summary>
    /// Work camp trips past the Black Forest: the guards' armor, the item to bring and the ship, by the biome the work
    /// is in; which armor counts as which biome's; what a full load leaves behind first; and the bait a fisher uses.
    /// </summary>
    internal static class CampRules
    {
        private static readonly CampNeed[] s_needs =
        {
            new CampNeed { Biome = 2, Place = "Swamp", Item = "CryptKey", ItemName = "a swamp key" },
            new CampNeed { Biome = 3, Place = "Mountain", Item = "Wishbone", ItemName = "a wishbone" },
            new CampNeed { Biome = 4, Place = "Plains" },
            new CampNeed { Biome = 5, Place = "Mistlands", Item = "Demister", ItemName = "a wisplight" },
            new CampNeed { Biome = 6, Place = "Ashlands", Drakkar = true },
            new CampNeed { Biome = 7, Place = "Deep North" },
        };

        /// <summary>What work in this biome asks for, or null when a worker can go alone. The item is for ore only.</summary>
        public static CampNeed Of(int biome)
        {
            foreach (CampNeed n in s_needs) if (n.Biome == biome) return n;
            return null;
        }

        // ---------- what a trip has guards for ----------

        /// <summary>A trip's mark, as it's saved: the biome it has guards for (0: none), and whether the miners have its item along.</summary>
        public static int Mark(int biome, bool item) => biome + 1 + (item ? 0 : 16);

        /// <summary>The biome of a mark (0: no guards along). Below 0: a trip from before there were marks.</summary>
        public static int BiomeOf(int mark) => mark <= 0 ? -1 : (mark & 15) - 1;

        /// <summary>
        /// Whether a trip with this mark may bring back something from a biome that needs guards (0: it doesn't). Guards for one
        /// biome will do for the easier ones, but ore takes its own biome's item. A trip from before there were marks may bring anything.
        /// </summary>
        public static bool Covers(int mark, bool ore, int needs) =>
            mark <= 0 || needs <= 0 || (ore ? mark < 16 && needs == BiomeOf(mark) : needs <= BiomeOf(mark));

        // ---------- armor ----------

        // The game's own chest and leg pieces, by the biome they're made from (as of 1.0). Other mods' armor isn't here: it
        // goes by its recipe, or by how much it protects.
        private static readonly Dictionary<string, int> s_armor = Armor(
            "ArmorRagsChest ArmorRagsLegs ArmorLeatherChest ArmorLeatherLegs",
            "ArmorBronzeChest ArmorBronzeLegs ArmorTrollLeatherChest ArmorTrollLeatherLegs ArmorBerserkerChest ArmorBerserkerLegs",
            "ArmorIronChest ArmorIronLegs ArmorRootChest ArmorRootLegs",
            "ArmorWolfChest ArmorWolfLegs ArmorFenringChest ArmorFenringLegs",
            "ArmorPaddedCuirass ArmorPaddedGreaves ArmorLoxChest ArmorLoxLegs ArmorBerserkerUndeadChest ArmorBerserkerUndeadLegs",
            "ArmorCarapaceChest ArmorCarapaceLegs ArmorMageChest ArmorMageLegs",
            "ArmorFlametalChest ArmorFlametalLegs ArmorAshlandsMediumChest ArmorAshlandsMediumLegs ArmorMageChest_Ashlands ArmorMageLegs_Ashlands",
            "ArmorDeepNorthHeavyChest ArmorDeepNorthHeavyLegs ArmorDeepNorthMediumChest ArmorDeepNorthMediumLegs ArmorDeepNorthMageChest ArmorDeepNorthMageLegs");

        private static Dictionary<string, int> Armor(params string[] byBiome)
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int t = 0; t < byBiome.Length; t++)
                foreach (string p in byBiome[t].Split(' ')) d[p] = t;
            return d;
        }

        /// <summary>The biome one of the game's own chest or leg pieces belongs to, or -1 when it isn't one of them.</summary>
        public static int ArmorTierOf(string prefab) => prefab != null && s_armor.TryGetValue(prefab, out int t) ? t : -1;

        /// <summary>
        /// Whether a piece will do. listed: ArmorTierOf. recipe: the latest biome in its recipe (-1: unknown). enough: it
        /// protects at least as well as the biome's own heavy armor. The last two count only for armor from other mods.
        /// </summary>
        public static bool WillDo(int need, int listed, int recipe, bool enough) =>
            need <= 0 || (listed >= 0 ? listed >= need : recipe >= need || enough);

        /// <summary>For the windows and idle lines: "troll, bronze or later armor".</summary>
        public static string ArmorText(int tier)
        {
            switch (tier)
            {
                case 1: return "troll, bronze or later armor";
                case 2: return "root, iron or later armor";
                case 3: return "fenris, wolf or later armor";
                case 4: return "padded, lox or later armor";
                case 5: return "carapace, eitr-weave or later armor";
                case 6: return "ask, flametal or later armor";
                case 7: return "Deep North armor";
                default: return "any armor";
            }
        }

        // ---------- the load ----------

        /// <summary>Building stone and the like, which only fills the room the metal leaves.</summary>
        public static bool Filler(string prefab) => prefab == "BlackMarble" || prefab == "Grausten" || prefab == "Obsidian";

        /// <summary>What hunters never bring home from a camp: players fight for black metal themselves.</summary>
        public static bool NeverHunted(string prefab) => prefab == "BlackMetalScrap" || prefab == "BlackMetal";

        // ---------- ore you've found yourself ----------

        /// <summary>
        /// Miners bring this only once the camp's builder has picked some up: you get to a metal yourself first. Building stone
        /// needs no such thing.
        /// </summary>
        public static bool FindFirst(string ore) => !Filler(ore);

        /// <summary>The bar an ore or scrap smelts into, which counts as having held it ("" when it has none, or isn't the game's).</summary>
        public static string BarOf(string ore)
        {
            switch (ore)
            {
                case "CopperOre": case "CopperScrap": return "Copper";
                case "TinOre": return "Tin";
                case "BronzeScrap": return "Bronze";
                case "IronOre": case "IronScrap": return "Iron";
                case "SilverOre": return "Silver";
                case "FlametalOreNew": return "FlametalNew";
                case "FlametalOre": return "Flametal";
                default: return "";
            }
        }

        /// <summary>For idle lines and the camp's window: a camp with nothing else to send miners for.</summary>
        public static string WaitsForFind(List<string> names) => $"a work camp is waiting for you to pick up {Join(names)} yourself first";

        /// <summary>For the camp's window: what its miners leave alone for now.</summary>
        public static string LeftForFind(List<string> names, bool you) =>
            $"Miners leave {Join(names)} until {(you ? "you've" : "whoever built this camp has")} picked some up";

        // ---------- fishing ----------

        /// <summary>Fewer baits than this aren't worth a trip (unless the camp has fewer fish than that).</summary>
        public const int LeastBait = 5;

        private static float Sure(float chance) => Math.Max(0.05f, Math.Min(1f, chance));

        /// <summary>The bait it takes to land this many fish, with this chance a cast.</summary>
        public static int BaitFor(int fish, float chance) => fish <= 0 ? 0 : (int)Math.Ceiling(fish / Sure(chance) - 0.001f);

        /// <summary>How many fish this much bait lands of what's there, and the bait that took.</summary>
        public static int Catch(float ready, int bait, float chance, out int used)
        {
            int fish = (int)Math.Floor(Math.Min(ready, bait * Sure(chance)) + 0.001f);
            if (fish < 0) fish = 0;
            used = Math.Min(bait, BaitFor(fish, chance));
            return fish;
        }

        // ---------- rocks that shrink ----------

        /// <summary>The share of an unworked rock a camp can still take: the pieces it has, less what's still to come off it.</summary>
        public static float Share(int alive, int of, float owed)
        {
            float s = (of > 0 ? (float)alive / of : 0f) - Math.Max(0f, owed);
            return s < 0f ? 0f : s > 1f ? 1f : s;
        }

        /// <summary>
        /// How many whole pieces to take off for what's owed (a share of the unworked rock), and what's still owed after. All
        /// that are left: the rock is used up.
        /// </summary>
        public static int Break(float owed, int of, int alive, out float rest)
        {
            int n = (int)Math.Floor(owed * of + 0.01f);
            rest = owed;
            if (n <= 0) return 0;
            rest = n >= alive ? 0f : Math.Max(0f, owed - (float)n / of);
            return Math.Min(n, alive);
        }

        /// <summary>
        /// What a camp's list says a rock holds now. full: unworked; share: of that, still there (Share); known: what the list
        /// said before (null: it's new). Never more than either says. unpaid: the share the list says was taken and the rock
        /// doesn't show, from before rocks shrank (0: none, or too little to tell from rounding).
        /// </summary>
        public static Dictionary<string, float> Left(Dictionary<string, float> full, Dictionary<string, float> known, float share, out float unpaid)
        {
            unpaid = 0f;
            var left = new Dictionary<string, float>();
            float total = 0f, sum = 0f;
            foreach (KeyValuePair<string, float> kv in full)
            {
                float n = kv.Value;
                if (known != null && known.TryGetValue(kv.Key, out float was)) n = Math.Min(n, was);
                left[kv.Key] = n;
                total += kv.Value;
                sum += n;
            }
            float have = total * share;
            if (sum > have)
                foreach (string k in new List<string>(left.Keys)) left[k] *= have / sum;
            else if (total > 0f && have - sum > Math.Max(2f, total * 0.05f)) unpaid = (have - sum) / total;
            return left;
        }

        // ---------- in words ----------

        private static string Guards(int n, int armorTier) => $"{n} guard{(n == 1 ? "" : "s")} in {ArmorText(armorTier)}";

        private const string DrakkarText = "a drakkar at a Dock (no cart or other ship goes there)";

        /// <summary>For the camp's window: everything a trip there takes ("" for nothing). ore: miners go there too.</summary>
        public static string Takes(CampNeed n, int guards, bool ore)
        {
            var l = new List<string>();
            if (guards > 0) l.Add(Guards(guards, n.ArmorTier) + ", with another left on patrol");
            if (n.Drakkar) l.Add("a drakkar (no other way)");
            string item = ore && n.Item.Length > 0 ? n.ItemName + " from a chest" : "";
            if (l.Count == 0) return item.Length > 0 ? $"{n.Place} trips take {item} for the miners" : "";
            return $"{n.Place} trips take {Join(l)}{(item.Length > 0 ? "; miners also " + item : "")}";
        }

        /// <summary>
        /// What's still missing for a trip, or "" when nothing is. free: guards at home on duty; ready: those of them in
        /// good enough armor; item: it's here, or this isn't for ore; watch: with those going gone, someone is still on patrol at home.
        /// </summary>
        public static string Missing(CampNeed n, bool homestead, int guards, int free, int ready, bool item, bool ship, bool watch)
        {
            var l = new List<string>();
            if (!homestead) l.Add("a settlement that has grown to a Homestead");
            if (ready < guards)
                l.Add(Guards(guards, n.ArmorTier) + (free < guards
                    ? $" ({(free == 0 ? "none is" : free == 1 ? "only 1 is" : $"only {free} are")} on duty and free to go)"
                    : $" ({(ready == 0 ? "none" : "only " + ready)} of the {free} on duty {(ready > 1 ? "wear" : "wears")} it)"));
            if (!watch) l.Add("another guard on duty to stay on patrol");
            if (n.Item.Length > 0 && !item) l.Add(n.ItemName + " in a settlement chest");
            if (n.Drakkar && !ship) l.Add(DrakkarText);
            return l.Count == 0 ? "" : $"the {n.Place} work camp is waiting for {Join(l)}";
        }

        /// <summary>Whether someone is left on patrol at home when these guards go. A trip that takes none leaves the watch as it is.</summary>
        public static bool KeepsWatch(int onDuty, int going) => going <= 0 || onDuty > going;

        private static string Join(List<string> l) =>
            l.Count == 0 ? "nothing special" : l.Count == 1 ? l[0] : string.Join(", ", l.GetRange(0, l.Count - 1)) + " and " + l[l.Count - 1];
    }
}
