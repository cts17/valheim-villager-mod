using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers
{
    /// <summary>
    /// The job outfits as they come with the mod, which pieces take a dye, and how a looks file with older outfits gets
    /// the new ones. Text only, nothing of the game's.
    /// </summary>
    internal static class LookRules
    {
        /// <summary>Which outfits a file holds (settings, outfits). A file without the line is from before 1.6.3: 1.
        /// 2 and 3 are the first 1.6.3 test builds. Raise it when a default outfit changes, and put the old one in OldOutfits.</summary>
        public const int Outfits = 4;
        public const string OutfitsKey = "outfits";

        // ---------- one choice: "Item colour man" ----------

        /// <summary>"ArmorTunic10 lightwalnut man": the item, its colour ("" for its own) and who it's for (0 a man, 1 a woman, -1 both).</summary>
        public static void Option(string text, out string item, out string colour, out int body)
        {
            item = colour = ""; body = -1;
            string[] words = (text ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return;
            item = words[0];
            var rest = new List<string>();
            for (int i = 1; i < words.Length; i++)
            {
                if (words[i].Equals("man", StringComparison.OrdinalIgnoreCase)) body = 0;
                else if (words[i].Equals("woman", StringComparison.OrdinalIgnoreCase)) body = 1;
                else rest.Add(words[i]);
            }
            colour = string.Join(" ", rest);
        }

        /// <summary>Which of a slot's choices a villager keeps: one for their body type, always the same one. All of them when none is.</summary>
        public static int Pick(IList<int> bodies, int body, ulong seed)
        {
            var fits = new List<int>();
            for (int i = 0; i < bodies.Count; i++) if (bodies[i] < 0 || bodies[i] == body) fits.Add(i);
            if (fits.Count == 0) return bodies.Count == 0 ? -1 : (int)(seed % (ulong)bodies.Count);
            return fits[(int)(seed % (ulong)fits.Count)];
        }

        // ---------- what takes a dye ----------

        /// <summary>Cloth and leather pieces of one main colour, which take a colour well.</summary>
        public static readonly HashSet<string> Tintable = new HashSet<string>(new[]
        {
            "HelmetLeather", "ArmorLeatherChest", "ArmorLeatherLegs", "HelmetTrollLeather", "ArmorTrollLeatherChest", "ArmorTrollLeatherLegs",
            "CapeTrollHide", "CapeLinen", "ArmorHarvester1", "ArmorHarvester2", "HelmetMage", "ArmorMageChest", "ArmorMageLegs",
            "HelmetHat1", "HelmetHat2", "HelmetHat4", "HelmetHat5", "HelmetHat6", "HelmetHat7", "HelmetHat9", "HelmetHat10",
            "CapeDeerHide", "CapeFeather", "HelmetAshlandsMediumHood", "ArmorAshlandsMediumChest", "ArmorAshlandsMediumlegs", "CapeAsksvin",
            "HelmetMage_Ashlands", "ArmorMageChest_Ashlands", "ArmorMageLegs_Ashlands", "HelmetPadded", "ArmorPaddedCuirass", "ArmorPaddedGreaves",
        }.Concat(Enumerable.Range(1, 10).Select(i => "ArmorDress" + i)).Concat(Enumerable.Range(1, 10).Select(i => "ArmorTunic" + i)));

        // ---------- older outfits ----------

        /// <summary>Job, helmet, chest, legs, then every cape it came with (the first test builds had one on most).</summary>
        private static readonly string[][] Before =
        {
            new[] { "Woodcutter", "HelmetAshlandsMediumHood", "ArmorAshlandsMediumChest", "ArmorAshlandsMediumlegs", "none", "CapeLinen red" },
            new[] { "Hunter", "HelmetFenring", "ArmorTrollLeatherChest green", "ArmorTrollLeatherLegs green", "none", "CapeWolf" },
            new[] { "Tanner", "HelmetHat3", "ArmorTrollLeatherChest", "ArmorTrollLeatherLegs", "none", "CapeDeerHide" },
            new[] { "Miner", "HelmetDverger", "ArmorLeatherChest grey", "ArmorBronzeLegs", "none", "CapeLinen grey" },
            new[] { "Blacksmith", "HelmetBronze", "ArmorTrollLeatherChest black", "ArmorIronLegs", "none", "CapeLinen darkred" },
            new[] { "Farmer", "HelmetStrawHat", "ArmorHarvester1 | ArmorHarvester2", "ArmorLeatherLegs brown", "none", "CapeLinen green" },
            new[] { "Keeper", "HelmetHat2", "ArmorTunic10", "ArmorWolfLegs", "none", "CapeLox" },
            new[] { "Gatherer", "HelmetMidsummerCrown", "ArmorDress7 | ArmorTunic7", "ArmorLeatherLegs green", "none", "CapeLinen yellow" },
            new[] { "Fisher", "HelmetTrollLeather yellow", "ArmorTunic1", "ArmorLeatherLegs black", "none", "CapeLinen teal" },
            new[] { "Cook", "HelmetHat5 white", "ArmorTunic10 white | ArmorDress10 white", "ArmorLeatherLegs white", "none", "CapeLinen orange" },
            new[] { "Brewer", "HelmetHat7", "ArmorRootChest", "ArmorLeatherLegs", "none", "CapeLinen amber" },
            new[] { "Bard", "HelmetHat5", "ArmorTunic5", "ArmorLeatherLegs yellow", "CapeFeather" },
            new[] { "Healer", "HelmetHat1 white", "ArmorDress2 palegreen | ArmorTunic1 palegreen", "ArmorLeatherLegs white", "none", "CapeLinen white" },
            new[] { "Priest", "HelmetMage", "ArmorMageChest", "ArmorMageLegs", "CapeLinen gold" },
            new[] { "Steward", "HelmetHat4 purple", "ArmorPaddedCuirass", "ArmorPaddedGreaves", "CapeLinen purple" },
            new[] { "Trader", "HelmetHat9", "ArmorMageChest_Ashlands", "ArmorLeatherLegs", "none", "CapeAsksvin" },
        };

        private static readonly string[]
            BearHunter = { "Hunter", "HelmetBerserkerHood", "ArmorAshlandsMediumChest", "ArmorAshlandsMediumlegs", "none" },
            PlumSteward = { "Steward", "HelmetHat10", "ArmorPaddedCuirass deepheather", "ArmorPaddedGreaves deepheather", "CapeLinen darkheather" };

        /// <summary>The first 1.6.3 test build's, only the ones that have changed since.</summary>
        private static readonly string[][] FirstTest =
        {
            BearHunter, PlumSteward,
            new[] { "Farmer", "HelmetStrawHat", "ArmorHarvester1 man | ArmorHarvester2 woman", "ArmorLeatherLegs", "none" },
            new[] { "Gatherer", "HelmetMidsummerCrown", "ArmorTunic7 man | ArmorDress7 woman", "ArmorLeatherLegs", "none" },
        };

        /// <summary>The second's.</summary>
        private static readonly string[][] SecondTest =
        {
            BearHunter, PlumSteward,
            new[] { "Farmer", "HelmetStrawHat", "ArmorTunic7 man | ArmorDress7 woman", "ArmorWolfLegs man | ArmorLeatherLegs woman", "none" },
            new[] { "Gatherer", "HelmetMidsummerCrown", "ArmorRootChest", "ArmorFenringLegs", "CapeLinen deepmoss" },
        };

        /// <summary>By the file's number (from 1): the outfits in it that have changed since.</summary>
        private static readonly string[][][] OldOutfits = { Before, FirstTest, SecondTest };

        private static readonly string[] Slots = { "helmet", "chest", "legs", "cape" };

        private static string Plain(string value) =>
            string.Join(" ", (value ?? "").Replace("|", " | ").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

        /// <summary>What this job wore in the given older outfits, or null when that hasn't changed since.</summary>
        private static string[] Worn(string[][] outfits, string job) =>
            outfits.FirstOrDefault(o => o[0].Equals(job, StringComparison.OrdinalIgnoreCase));

        /// <summary>The slots given are exactly that older outfit.</summary>
        private static bool Same(string[] old, Dictionary<string, string> slots)
        {
            if (old == null || slots.Count != Slots.Length) return false;
            for (int i = 0; i < 3; i++)
                if (!slots.TryGetValue(Slots[i], out string v) || Plain(v) != Plain(old[i + 1])) return false;
            return slots.TryGetValue("cape", out string cape) && old.Skip(4).Any(c => Plain(c) == Plain(cape));
        }

        private sealed class Block
        {
            public string Job = "";
            public int From, To; // its lines: the one after "Job:" up to and with its last slot
            public bool Odd;     // a slot twice, or something that isn't a slot
            public readonly Dictionary<string, string> Slots = new Dictionary<string, string>();
        }

        private static List<Block> Blocks(string[] lines)
        {
            var all = new List<Block>();
            string section = "";
            Block now = null;
            for (int n = 0; n < lines.Length; n++)
            {
                if (!YamlText.Split(lines[n], out int indent, out string key, out string value)) continue;
                if (value.Length == 0)
                {
                    now = null;
                    if (indent == 0) section = key.ToLowerInvariant();
                    else if (section == "jobs") all.Add(now = new Block { Job = key, From = n + 1, To = n });
                    continue;
                }
                if (now == null) continue;
                key = key.ToLowerInvariant();
                now.Odd |= Array.IndexOf(Slots, key) < 0 || now.Slots.ContainsKey(key);
                now.Slots[key] = value;
                now.To = n;
            }
            return all;
        }

        /// <summary>
        /// A looks file with older outfits, with the new outfit for every job still in its old one. A job the player
        /// changed stays as it is (its name goes in kept), and so do a job they took out and every setting. Null when
        /// the file already has these outfits: a job set back to its old outfit after that stays so too.
        /// </summary>
        public static string Upgrade(string text, List<string> kept)
        {
            string[] lines = (text ?? "").Replace("\r", "").Split('\n');
            string section = "";
            int settings = -1, marked = -1, from = 1;
            for (int n = 0; n < lines.Length; n++)
            {
                if (!YamlText.Split(lines[n], out int indent, out string key, out string value)) continue;
                if (indent == 0 && value.Length == 0)
                {
                    section = key.ToLowerInvariant();
                    if (section == "settings" && settings < 0) settings = n;
                }
                else if (section == "settings" && key.Equals(OutfitsKey, StringComparison.OrdinalIgnoreCase)
                         && int.TryParse(value, out int has))
                {
                    if (has >= Outfits) return null;
                    marked = n;
                    from = Math.Max(1, has);
                }
            }
            string[][] older = OldOutfits[from - 1];

            string[] fresh = DefaultText.Replace("\r", "").Split('\n');
            var news = Blocks(fresh).ToDictionary(b => b.Job, StringComparer.OrdinalIgnoreCase);
            var outLines = new List<string>(lines);
            List<Block> had = Blocks(lines);
            string mark = $"  {OutfitsKey}: {Outfits}                  # the new outfits are in, leave this line; 'man' or 'woman' after a piece says who wears it";
            // in place, so the jobs' line numbers stay right wherever the settings stand
            if (marked >= 0) outLines[marked] = mark;
            else if (settings >= 0) outLines[settings] += "\n" + mark;
            else outLines[0] = "settings:\n" + mark + "\n\n" + outLines[0];
            foreach (Block b in Enumerable.Reverse(had)) // from the bottom, so the line numbers above stay right
            {
                bool twice = had.Count(o => o.Job.Equals(b.Job, StringComparison.OrdinalIgnoreCase)) > 1;
                string[] old = Worn(older, b.Job);
                if (old == null && from > 1) continue; // nothing new for this job since
                if (b.Odd || twice || !Same(old, b.Slots) || !news.TryGetValue(b.Job, out Block to)) { kept?.Insert(0, b.Job); continue; }
                outLines.RemoveRange(b.From, b.To - b.From + 1);
                outLines.InsertRange(b.From, fresh.Skip(to.From).Take(to.To - to.From + 1));
            }
            return string.Join("\n", outLines);
        }

        // ---------- the outfits ----------

        public const string DefaultText =
@"# Villagers: what each job wears, for looks only. Armour always comes from what a villager really has equipped.
# Each piece: an item name and, if you like, a colour (red, darkred, orange, amber, yellow, gold, green, palegreen,
# teal, blue, darkblue, purple, brown, black, grey, white, a dye from the Looks window's palette written as one word,
# such as deepwoad or richmadder (light, mid, rich, deep, dark + madder, rust, weld, olive, moss, sea, woad, indigo,
# heather, berry, walnut, undyed), or #rrggbb). A colour recolours the piece's main colour only.
# 'none' shows nothing there. '-' shows their real gear.
# Several choices with | between them: each villager keeps one. 'man' or 'woman' after a piece says who wears it.
# Healer is what the Apothecary wears, Steward what the Bailiff wears.
# Edits are read while you play. In multiplayer the server's file counts.

settings:
  outfits: 4                  # which outfits these are; leave it, or jobs in their old outfit get the new one again
  jobLooks: true
  realGearInFight: true       # while fighting, show what they really wear
  fightHold: 8                # seconds after a fight before the look comes back
  guardsShowRealGear: true
  followersShowRealGear: true # villagers out with you

jobs:
  Woodcutter:
    helmet: HelmetHat3            # brown fur cap
    chest: ArmorTunic4            # red tunic, blue and white check
    legs: ArmorIronLegs           # baggy dark trousers, strapped boots
    cape: none
  Hunter:
    helmet: HelmetAshlandsMediumHood # green hood
    chest: ArmorAshlandsMediumChest # green shirt under a leather bib
    legs: ArmorLeatherLegs
    cape: CapeDeerHide            # a deer hide over the shoulders
  Tanner:
    helmet: HelmetLeather
    chest: ArmorLeatherChest
    legs: ArmorWolfLegs           # baggy fur trousers
    cape: CapeDeerHide            # a hide over the shoulders
  Miner:
    helmet: HelmetDverger         # its lamp
    chest: ArmorTrollLeatherChest # slate-blue hide, belted
    legs: ArmorBronzeLegs
    cape: none
  Blacksmith:
    helmet: HelmetSweatBand       # leather headband
    chest: ArmorAshlandsMediumChest darkundyed # leather apron, sooty
    legs: ArmorIronLegs
    cape: none
  Farmer:
    helmet: HelmetStrawHat
    chest: ArmorTunic10 deeprust man | ArmorDress10 deeprust woman # russet homespun, pale trim
    legs: ArmorWolfLegs man | ArmorLeatherLegs woman # baggy tan trousers, wrapped shins; plain ones under the dress
    cape: none
  Keeper:
    helmet: HelmetHat8            # grey wool cap, fur brim
    chest: ArmorLoxChest          # shaggy lox jacket
    legs: ArmorLeatherLegs
    cape: none
  Gatherer:
    helmet: HelmetHat7            # twisted headscarf, red
    chest: ArmorHarvester1 man | ArmorHarvester2 woman # green over linen, pouches on the belt
    legs: ArmorLeatherLegs
    cape: none
  Fisher:
    helmet: HelmetFishingHat      # brimmed hat with a lure
    chest: ArmorTunic2            # blue tunic, brown wool mantle
    legs: ArmorLeatherLegs darkwoad
    cape: none
  Cook:
    helmet: HelmetHat6            # yellow tied headscarf
    chest: ArmorTunic10 lightwalnut man | ArmorDress10 lightwalnut woman # pale linen
    legs: ArmorLeatherLegs darkwalnut
    cape: none
  Brewer:
    helmet: HelmetHat2            # twisted headscarf, green
    chest: ArmorTunic10 deepberry man | ArmorDress10 deepberry woman # stained with berry mead
    legs: ArmorLeatherLegs
    cape: none
  Bard:
    helmet: HelmetHat4            # green feathered cap
    chest: ArmorTunic5 man | ArmorDress5 woman # red and blue under a green mantle
    legs: ArmorMageLegs_Ashlands  # dark blue, red boots
    cape: none
  Healer:
    helmet: HelmetHat1            # blue tied headscarf
    chest: ArmorMageChest_Ashlands # long blue and white coat, belt pouch
    legs: ArmorMageLegs_Ashlands
    cape: none
  Priest:
    helmet: HelmetMage lightwalnut # hood
    chest: ArmorDeepNorthMageChest # pale robe, purple and gold stole
    legs: ArmorDeepNorthMagelegs
    cape: CapeDeepNorth           # pale hide, gold trim
  Steward:
    helmet: HelmetHat10 darkwoad  # navy cap
    chest: ArmorPaddedCuirass     # dark blue quilted coat, gold studs
    legs: ArmorPaddedGreaves
    cape: CapeLinen darkmadder    # wine red
  Trader:
    helmet: HelmetHat9            # extravagant cap, orange
    chest: ArmorDeepNorthMediumChest # fur collar, gold knotwork
    legs: ArmorDeepNorthMediumlegs
    cape: none
";
    }
}
