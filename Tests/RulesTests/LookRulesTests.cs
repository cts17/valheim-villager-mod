using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers.Tests
{
    /// <summary>The job outfits: every piece is one the game has, nobody looks like anybody else, and older looks files get them.</summary>
    internal static class LookRulesTests
    {
        /// <summary>The game's helmets, armour and capes (Valheim 1.0.7, from Jotunn's item list) the outfits may use.</summary>
        private static readonly HashSet<string> Game = new HashSet<string>((
            "HelmetAshlandsMediumHood HelmetBerserkerHood HelmetBerserkerUndead HelmetBronze HelmetCarapace HelmetDNHeavy HelmetDNMage HelmetDNMediumHood HelmetDrake " +
            "HelmetDverger HelmetFenring HelmetFishingHat HelmetFlametal HelmetHat1 HelmetHat2 HelmetHat3 HelmetHat4 HelmetHat5 HelmetHat6 HelmetHat7 HelmetHat8 " +
            "HelmetHat9 HelmetHat10 HelmetLeather HelmetLox HelmetMage HelmetMage_Ashlands HelmetMidsummerCrown HelmetPadded HelmetPointyHat HelmetStrawHat " +
            "HelmetSweatBand HelmetTrollLeather " +
            "ArmorAshlandsMediumChest ArmorAshlandsMediumlegs ArmorBerserkerChest ArmorBerserkerLegs ArmorBronzeChest ArmorBronzeLegs ArmorCarapaceChest " +
            "ArmorCarapaceLegs ArmorDeepNorthHeavyChest ArmorDeepNorthHeavylegs ArmorDeepNorthMageChest ArmorDeepNorthMagelegs ArmorDeepNorthMediumChest " +
            "ArmorDeepNorthMediumlegs ArmorFenringChest ArmorFenringLegs ArmorFlametalChest ArmorFlametalLegs ArmorHarvester1 ArmorHarvester2 ArmorIronChest " +
            "ArmorIronLegs ArmorLeatherChest ArmorLeatherLegs ArmorLoxChest ArmorLoxLegs ArmorMageChest ArmorMageChest_Ashlands ArmorMageLegs ArmorMageLegs_Ashlands " +
            "ArmorPaddedCuirass ArmorPaddedGreaves ArmorRootChest ArmorRootLegs ArmorTrollLeatherChest ArmorTrollLeatherLegs ArmorWolfChest ArmorWolfLegs " +
            "CapeAsh CapeAsksvin CapeDeepNorth CapeDeepNorthMage CapeDeerHide CapeFeather CapeLinen CapeLox CapeTrollHide").Split(' ')
            .Concat(Enumerable.Range(1, 10).Select(i => "ArmorDress" + i)).Concat(Enumerable.Range(1, 10).Select(i => "ArmorTunic" + i)));

        private static readonly string[] Jobs =
        {
            "Woodcutter", "Hunter", "Tanner", "Miner", "Blacksmith", "Farmer", "Keeper", "Gatherer", "Fisher", "Cook", "Brewer", "Bard", "Healer",
            "Priest", "Steward", "Trader",
        };

        private static Dictionary<string, Dictionary<string, string>> Read(string text)
        {
            var all = new Dictionary<string, Dictionary<string, string>>();
            string section = "", job = "";
            foreach (string line in text.Split('\n'))
            {
                if (!YamlText.Split(line, out int indent, out string key, out string value)) continue;
                if (value.Length == 0) { if (indent == 0) section = key; else all[job = key] = new Dictionary<string, string>(); }
                else if (section == "jobs") all[job][key] = value;
                else { if (!all.ContainsKey("")) all[""] = new Dictionary<string, string>(); all[""][key] = value; }
            }
            return all;
        }

        /// <summary>What a man (0) or a woman (1) of a job shows in a slot: "Item colour".</summary>
        private static string Shown(Dictionary<string, string> job, string slot, int body)
        {
            string[] opts = job[slot].Split('|');
            var bodies = opts.Select(o => { LookRules.Option(o, out _, out _, out int b); return b; }).ToArray();
            LookRules.Option(opts[LookRules.Pick(bodies, body, 0)], out string item, out string colour, out _);
            return (item + " " + colour).Trim();
        }

        private static void Pieces()
        {
            var now = Read(LookRules.DefaultText);
            T.Eq(string.Join(",", Jobs), string.Join(",", now.Keys.Where(k => k.Length > 0)), "every job, once");
            foreach (string job in Jobs)
                for (int body = 0; body < 2; body++)
                {
                    int worn = 0;
                    foreach (string slot in new[] { "helmet", "chest", "legs", "cape" })
                    {
                        string[] f = Shown(now[job], slot, body).Split(' ');
                        if (f[0] == "none") continue;
                        worn++;
                        T.True(Game.Contains(f[0]), $"{job}: the game has {f[0]}");
                        T.False(f[0].Contains("Rags"), $"{job}: no rags");
                        if (f.Length > 1) T.True(LookRules.Tintable.Contains(f[0]), $"{job}: {f[0]} takes a dye");
                    }
                    T.True(worn >= 3, $"{job}: three pieces or more");
                    bool dress = Shown(now[job], "chest", body).StartsWith("ArmorDress") || Shown(now[job], "chest", body).StartsWith("ArmorHarvester2");
                    T.True(!dress || body == 1, $"{job}: a dress only on a woman");
                }
        }

        private static void Apart()
        {
            var now = Read(LookRules.DefaultText);
            T.Eq(Jobs.Length, Jobs.Select(j => now[j]["helmet"].Split(' ')[0]).Distinct().Count(), "a head piece of their own each");
            for (int body = 0; body < 2; body++)
                T.Eq(Jobs.Length, Jobs.Select(j => Shown(now[j], "chest", body)).Distinct().Count(), "a body of their own each");
        }

        private static void Words()
        {
            LookRules.Option(" ArmorTunic10  lightwalnut man ", out string item, out string colour, out int body);
            T.Eq("ArmorTunic10|lightwalnut|0", item + "|" + colour + "|" + body, "all three");
            LookRules.Option("ArmorDress1 woman", out item, out colour, out body);
            T.Eq("ArmorDress1||1", item + "|" + colour + "|" + body, "no colour");
            LookRules.Option("CapeLinen deep woad", out item, out colour, out body);
            T.Eq("CapeLinen|deep woad|-1", item + "|" + colour + "|" + body, "a colour in two words, for both");
            for (ulong s = 0; s < 6; s++)
            {
                T.Eq(0, LookRules.Pick(new[] { 0, 1 }, 0, s), "his");
                T.Eq(1, LookRules.Pick(new[] { 0, 1 }, 1, s), "hers");
                T.Eq((int)(s % 2), LookRules.Pick(new[] { -1, -1 }, 0, s), "neither says: either, as before");
                T.Eq((int)(s % 2), LookRules.Pick(new[] { 1, 1 }, 0, s), "none for them: any of them");
            }
        }

        private static string Same(string text) =>
            string.Join(";", Read(text).Where(j => j.Key.Length > 0).OrderBy(j => j.Key).Select(j => j.Key + "=" + string.Join(",", j.Value.Select(s => s.Key + ":" + s.Value))));

        private static void Untouched()
        {
            var kept = new List<string>();
            foreach (string file in new[] { Old, Old.Replace("\n", "\r\n") })
            {
                string now = LookRules.Upgrade(file, kept);
                T.Eq(Same(LookRules.DefaultText), Same(now), "every job in its new outfit");
                T.Eq(0, kept.Count, "none left behind");
                T.True(LookRules.Upgrade(now, kept) == null, "and only once");
            }
            T.True(LookRules.Upgrade(LookRules.DefaultText, kept) == null, "a new file needs nothing");
            string caped = Old.Replace("legs: ArmorAshlandsMediumlegs\n    cape: none", "legs: ArmorAshlandsMediumlegs\n    cape: CapeLinen red");
            T.True(caped != Old, "a first test build's cape");
            T.Eq(Same(LookRules.DefaultText), Same(LookRules.Upgrade(caped, kept)), "counts as untouched too");
        }

        private static void Changed()
        {
            var kept = new List<string>();
            string mine = Old.Replace("helmet: HelmetBronze", "helmet: HelmetIron  # mine").Replace("  jobLooks: true", "  jobLooks: false")
                .Replace("  Miner:\n    helmet: HelmetDverger\n    chest: ArmorLeatherChest grey\n    legs: ArmorBronzeLegs\n    cape: none\n", "")
                + "  Guard:\n    helmet: HelmetDrake\n";
            string now = LookRules.Upgrade(mine, kept);
            var read = Read(now);
            T.Eq("Blacksmith,Guard", string.Join(",", kept), "the ones changed");
            T.Eq("HelmetIron", read["Blacksmith"]["helmet"], "a changed outfit stays");
            T.Eq("ArmorTrollLeatherChest black", read["Blacksmith"]["chest"], "all of it");
            T.True(now.Contains("HelmetIron  # mine"), "with its note");
            T.Eq("HelmetDrake", read["Guard"]["helmet"], "a job they added stays");
            T.False(read.ContainsKey("Miner"), "a job they took out stays out");
            T.Eq("HelmetHat3", read["Woodcutter"]["helmet"], "the rest are new");
            T.Eq("false", read[""]["jobLooks"], "settings stay");
            T.Eq("4", read[""]["outfits"], "and it's marked");
            // back to the old outfit by hand, afterwards: it stays
            string back = now.Replace("helmet: HelmetHat3 ", "helmet: HelmetAshlandsMediumHood ");
            T.True(LookRules.Upgrade(back, kept) == null, "their choice from now on");
            T.True(LookRules.Upgrade("jobs:\n  Cook:\n    chest: ArmorTunic1\n", kept).StartsWith("settings:\n  outfits: 4"), "no settings at all: marked anyway");
            T.True(LookRules.Upgrade("", kept).Contains("outfits: 4"), "an empty file is fine");
        }

        /// <summary>A default file as an earlier 1.6.3 test build wrote it.</summary>
        private static string TestBuild(int mark, params string[] blocks)
        {
            string text = LookRules.DefaultText.Replace("\r", "").Replace("outfits: 4 ", "outfits: " + mark + " ");
            foreach (string b in blocks)
            {
                string[] lines = text.Split('\n');
                int at = Array.IndexOf(lines, b.Substring(0, b.IndexOf('\n')));
                text = string.Join("\n", lines.Take(at)) + "\n" + b + string.Join("\n", lines.Skip(at + 5));
            }
            return text;
        }

        private static void FirstTest()
        {
            var kept = new List<string>();
            string first = TestBuild(2, Hunter, Steward, Farmer, Gatherer);
            string now = LookRules.Upgrade(first, kept);
            T.Eq(Same(LookRules.DefaultText), Same(now), "the four in their newest");
            T.Eq(0, kept.Count, "none left behind");
            T.Eq(1, now.Split('\n').Count(l => l.Trim().StartsWith("outfits:")), "marked once");
            T.True(LookRules.Upgrade(now, kept) == null, "and only once");

            // changed since: the Farmer's hat, and a Woodcutter back in the 1.6.2 outfit
            string mine = first.Replace("helmet: HelmetStrawHat", "helmet: HelmetHat7").Replace("helmet: HelmetHat3 ", "helmet: HelmetAshlandsMediumHood ")
                .Replace("chest: ArmorTunic4 ", "chest: ArmorAshlandsMediumChest ").Replace("legs: ArmorIronLegs           # baggy", "legs: ArmorAshlandsMediumlegs # baggy");
            var read = Read(LookRules.Upgrade(mine, kept));
            T.Eq("Farmer", string.Join(",", kept), "only the changed one is named");
            T.Eq("HelmetHat7", read["Farmer"]["helmet"], "their hat stays");
            T.Eq("ArmorHarvester1 man | ArmorHarvester2 woman", read["Farmer"]["chest"], "with the rest of it");
            T.Eq("HelmetAshlandsMediumHood", read["Woodcutter"]["helmet"], "an old outfit put back by hand stays");
            T.Eq("ArmorHarvester1 man | ArmorHarvester2 woman", read["Gatherer"]["chest"], "the Gatherer is new");
            T.Eq("HelmetAshlandsMediumHood", read["Hunter"]["helmet"], "so is the Hunter");

            // the second one
            kept.Clear();
            string second = TestBuild(3, Hunter, Steward, Farmer2, Gatherer2);
            now = LookRules.Upgrade(second, kept);
            T.Eq(Same(LookRules.DefaultText), Same(now), "the second build's four too");
            T.Eq(0, kept.Count, "none left behind there either");
            read = Read(LookRules.Upgrade(second.Replace("CapeLinen darkheather", "CapeLinen gold"), kept));
            T.Eq("Steward", string.Join(",", kept), "a changed Steward is kept");
            T.Eq("CapeLinen gold", read["Steward"]["cape"], "cape and all");

            // the settings below the jobs
            int jobs = first.IndexOf("jobs:");
            string turned = first.Substring(jobs) + first.Substring(0, jobs);
            T.Eq(Same(LookRules.DefaultText), Same(LookRules.Upgrade(turned, kept)), "in any order");
            T.True(LookRules.Upgrade(LookRules.Upgrade(turned, kept), kept) == null, "marked there too");
        }

        /// <summary>As the first 1.6.3 test build wrote them.</summary>
        private const string Farmer =
"  Farmer:\n    helmet: HelmetStrawHat\n    chest: ArmorHarvester1 man | ArmorHarvester2 woman # harvest tunic or dress\n    legs: ArmorLeatherLegs\n    cape: none\n";
        private const string Hunter =
"  Hunter:\n    helmet: HelmetBerserkerHood   # a bear's head\n    chest: ArmorAshlandsMediumChest # green shirt under a leather bib\n    legs: ArmorAshlandsMediumlegs # grey trousers, laced boots\n    cape: none\n";
        private const string Steward =
"  Steward:\n    helmet: HelmetHat10           # purple cap\n    chest: ArmorPaddedCuirass deepheather # quilted coat, gold studs\n    legs: ArmorPaddedGreaves deepheather\n    cape: CapeLinen darkheather\n";
        private const string Farmer2 =
"  Farmer:\n    helmet: HelmetStrawHat\n    chest: ArmorTunic7 man | ArmorDress7 woman # gold like ripe barley, green sleeves\n    legs: ArmorWolfLegs man | ArmorLeatherLegs woman # baggy tan trousers, wrapped shins; plain ones under the dress\n    cape: none\n";
        private const string Gatherer2 =
"  Gatherer:\n    helmet: HelmetMidsummerCrown\n    chest: ArmorRootChest         # bark, moss and roots\n    legs: ArmorFenringLegs        # dark brown, tied with cord\n    cape: CapeLinen deepmoss\n";
        private const string Gatherer =
"  Gatherer:\n    helmet: HelmetMidsummerCrown\n    chest: ArmorTunic7 man | ArmorDress7 woman # yellow over green\n    legs: ArmorLeatherLegs\n    cape: none\n";

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            tests.Add(new KeyValuePair<string, Action>("looks: pieces the game has, three or more, no rags", Pieces));
            tests.Add(new KeyValuePair<string, Action>("looks: no two jobs alike", Apart));
            tests.Add(new KeyValuePair<string, Action>("looks: colours and who wears it", Words));
            tests.Add(new KeyValuePair<string, Action>("looks: an older file gets the new outfits", Untouched));
            tests.Add(new KeyValuePair<string, Action>("looks: what the player changed stays", Changed));
            tests.Add(new KeyValuePair<string, Action>("looks: earlier 1.6.3 test builds' files get the newer ones", FirstTest));
        }

        /// <summary>The file as 1.0.0 to 1.6.2 wrote it.</summary>
        private const string Old =
@"# Villagers: what each job wears, for looks only. Armour always comes from what a villager really has equipped.
# Each piece: an item name and, if you like, a colour (red, darkred, orange, amber, yellow, gold, green, palegreen,
# teal, blue, darkblue, purple, brown, black, grey, white, a dye from the Looks window's palette written as one word,
# such as deepwoad or richmadder (light, mid, rich, deep, dark + madder, rust, weld, olive, moss, sea, woad, indigo,
# heather, berry, walnut, undyed), or #rrggbb). A colour recolours the piece's main colour only.
# 'none' shows nothing there. Several choices with | between them: each villager keeps one (dress or tunic). '-' shows their real gear.
# Edits are read while you play. In multiplayer the server's file counts.

settings:
  jobLooks: true
  realGearInFight: true       # while fighting, show what they really wear
  fightHold: 8                # seconds after a fight before the look comes back
  guardsShowRealGear: true
  followersShowRealGear: true # villagers out with you

jobs:
  Woodcutter:
    helmet: HelmetAshlandsMediumHood
    chest: ArmorAshlandsMediumChest
    legs: ArmorAshlandsMediumlegs
    cape: none
  Hunter:
    helmet: HelmetFenring
    chest: ArmorTrollLeatherChest green
    legs: ArmorTrollLeatherLegs green
    cape: none
  Tanner:
    helmet: HelmetHat3            # fur cap, brown
    chest: ArmorTrollLeatherChest
    legs: ArmorTrollLeatherLegs
    cape: none
  Miner:
    helmet: HelmetDverger
    chest: ArmorLeatherChest grey
    legs: ArmorBronzeLegs
    cape: none
  Blacksmith:
    helmet: HelmetBronze
    chest: ArmorTrollLeatherChest black
    legs: ArmorIronLegs
    cape: none
  Farmer:
    helmet: HelmetStrawHat
    chest: ArmorHarvester1 | ArmorHarvester2   # harvest tunic or dress
    legs: ArmorLeatherLegs brown
    cape: none
  Keeper:
    helmet: HelmetHat2            # twisted headscarf, green
    chest: ArmorTunic10           # simple tunic, natural
    legs: ArmorWolfLegs
    cape: none
  Gatherer:
    helmet: HelmetMidsummerCrown
    chest: ArmorDress7 | ArmorTunic7   # simple dress or tunic, yellow
    legs: ArmorLeatherLegs green
    cape: none
  Fisher:
    helmet: HelmetTrollLeather yellow
    chest: ArmorTunic1            # simple tunic, blue
    legs: ArmorLeatherLegs black
    cape: none
  Cook:
    helmet: HelmetHat5 white      # simple cap
    chest: ArmorTunic10 white | ArmorDress10 white
    legs: ArmorLeatherLegs white
    cape: none
  Brewer:
    helmet: HelmetHat7            # twisted headscarf, red
    chest: ArmorRootChest
    legs: ArmorLeatherLegs
    cape: none
  Bard:
    helmet: HelmetHat5            # simple cap, red
    chest: ArmorTunic5            # cape tunic, red
    legs: ArmorLeatherLegs yellow
    cape: CapeFeather
  Healer:
    helmet: HelmetHat1 white      # tied headscarf
    chest: ArmorDress2 palegreen | ArmorTunic1 palegreen
    legs: ArmorLeatherLegs white
    cape: none
  Priest:
    helmet: HelmetMage
    chest: ArmorMageChest
    legs: ArmorMageLegs
    cape: CapeLinen gold
  Steward:
    helmet: HelmetHat4 purple     # extravagant cap
    chest: ArmorPaddedCuirass
    legs: ArmorPaddedGreaves
    cape: CapeLinen purple
  Trader:
    helmet: HelmetHat9            # extravagant cap, orange
    chest: ArmorMageChest_Ashlands
    legs: ArmorLeatherLegs
    cape: none
";
    }
}
