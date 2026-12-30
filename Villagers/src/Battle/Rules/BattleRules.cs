// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Villagers
{
    /// <summary>What vlg_battle was asked for.</summary>
    internal class BattleOrder
    {
        public int Raiders, Yours;
        public int Full;               // how many of yours fight with the full brain; the rest on the game's simple AI
        public int RaiderArchers, YourArchers;
        public string Gear = "";       // a biome's id, or "" for the one you stand in
        public float Distance = BattleRules.DefaultDistance;
        public bool OldArmor;          // this once without the least share (VikingHitShare)
        public bool Companions;        // your own people nearby may join in
        public string Error;           // what's wrong with it, or null

        public string Brains => Yours <= 0 ? "you alone" : Full >= Yours ? "full brain" : Full <= 0 ? "simple AI" : $"{Full} full, {Yours - Full} simple";
    }

    /// <summary>What one fighter carries.</summary>
    internal class BattleKit
    {
        public bool Archer;
        public string Weapon = "", Shield = "", Arrow = "", Side = ""; // Side: an archer's knife
        public int Arrows;
        public readonly List<string> Wear = new List<string>();
    }

    /// <summary>The battle test's own rules (vlg_battle): what may be asked for, who stands where with what, and the armor between Vikings.</summary>
    internal static class BattleRules
    {
        public const int MaxSide = 20;
        public const int MixFull = 8;           // "mix": the best eight think for themselves
        public const float DefaultDistance = 30f, MinDistance = 15f, MaxDistance = 45f;

        public const string Usage =
            "vlg_battle <raiders> [yours] [full|simple|mix|mix6] [archers=4] [gear=plains] [far=30] [armor=old] [companions]; vlg_battle clear; vlg_battle results";

        /// <summary>Reads the command: up to two numbers (raiders, then yours), and words in any order.</summary>
        public static BattleOrder Parse(IList<string> args, IList<string> biomes)
        {
            var o = new BattleOrder();
            int numbers = 0, archers = -1;
            string brains = "";
            int mix = MixFull;
            foreach (string raw in args)
            {
                string a = (raw ?? "").Trim().ToLowerInvariant();
                if (a.Length == 0) continue;
                if (int.TryParse(a, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                {
                    numbers++;
                    if (numbers == 1)
                    {
                        if (n < 1 || n > MaxSide) return Bad(o, $"Raiders: 1 to {MaxSide}.");
                        o.Raiders = n;
                    }
                    else if (numbers == 2)
                    {
                        if (n < 0 || n > MaxSide) return Bad(o, $"Your side: 0 to {MaxSide}.");
                        o.Yours = n;
                    }
                    else return Bad(o, "Two numbers at most: the raiders, then your side.");
                    continue;
                }
                int eq = a.IndexOf('=');
                string key = eq > 0 ? a.Substring(0, eq) : a, value = eq > 0 ? a.Substring(eq + 1) : "";
                switch (key)
                {
                    case "full": case "simple": if (eq > 0) return Bad(o, $"Not understood: {raw}"); brains = key; continue;
                    case "archers":
                        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out archers) || archers < 0 || archers > MaxSide) return Bad(o, $"archers=0 to {MaxSide}, for each side.");
                        continue;
                    case "gear":
                        if (biomes == null || !biomes.Contains(value)) return Bad(o, "gear= one of: " + string.Join(", ", biomes ?? new string[0]) + ".");
                        o.Gear = value;
                        continue;
                    case "far":
                        if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float far) || !(far >= MinDistance && far <= MaxDistance)) return Bad(o, $"far={MinDistance:0} to {MaxDistance:0} metres.");
                        o.Distance = far;
                        continue;
                    case "armor":
                        if (value != "old" && value != "new") return Bad(o, "armor=old or armor=new.");
                        o.OldArmor = value == "old";
                        continue;
                    case "companions": if (eq > 0) return Bad(o, $"Not understood: {raw}"); o.Companions = true; continue;
                }
                if (key.StartsWith("mix", StringComparison.Ordinal) && eq < 0)
                {
                    brains = "mix";
                    if (key.Length > 3 && (!int.TryParse(key.Substring(3), NumberStyles.None, CultureInfo.InvariantCulture, out mix) || mix < 1 || mix > MaxSide)) return Bad(o, $"mix1 to mix{MaxSide}: how many think for themselves.");
                    continue;
                }
                return Bad(o, $"Not understood: {raw}");
            }
            if (numbers == 0) return Bad(o, "How many raiders?");
            if (o.Yours == 0 && brains.Length > 0) return Bad(o, "full, simple and mix are for your side: give a second number too, like vlg_battle 10 10 " + brains + ".");
            o.Full = brains == "simple" ? 0 : brains == "mix" ? Math.Min(mix, o.Yours) : o.Yours;
            o.RaiderArchers = Archers(o.Raiders, archers);
            o.YourArchers = Archers(o.Yours, archers);
            return o;
        }

        private static BattleOrder Bad(BattleOrder o, string why) { o.Error = why; return o; }

        /// <summary>A fifth of a side shoots, at least one from five up, unless a number was given.</summary>
        public static int Archers(int side, int asked) => Math.Min(side, asked >= 0 ? asked : side / 5);

        /// <summary>The melee fighters come first, then the archers, so they stand behind.</summary>
        public static bool IsArcher(int i, int side, int archers) => i >= side - archers;

        /// <summary>Which of a side think for themselves: spread evenly over it, so archers get their share.</summary>
        public static bool IsFull(int i, int side, int full) =>
            side > 0 && (long)(i + 1) * full / side > (long)i * full / side;

        public const int RowOf = 10;
        public const float Gap = 1.8f, RowGap = 2.5f;

        /// <summary>Where someone stands in their line: to the side, and behind the front (0, then more). Rows of ten, each centred.</summary>
        public static void Spot(int i, int side, out float across, out float behind)
        {
            int row = i / RowOf, inRow = Math.Min(RowOf, side - row * RowOf);
            across = (i % RowOf - (inRow - 1) / 2f) * Gap;
            behind = row * RowGap;
        }

        /// <summary>
        /// Gear from the hiring file's lists for a biome. An archer gets the loadout with a bow; the rest get the weapons in turn
        /// (no spears: a thrown one would lie about afterwards), the armor and the shield. No bow in the file: melee.
        /// </summary>
        public static BattleKit Kit(int i, bool archer, IList<string> weapons, IList<string> armor, IList<KeyValuePair<string, int>> extras, IList<Loadout> loadouts)
        {
            var k = new BattleKit();
            if (archer)
                foreach (Loadout l in loadouts)
                {
                    string bow = l.Items.Find(x => Starts(x.Key, "Bow")).Key;
                    KeyValuePair<string, int> arrow = l.Items.Find(x => Starts(x.Key, "Arrow"));
                    if (bow == null || arrow.Key == null) continue;
                    k.Archer = true;
                    k.Weapon = bow;
                    k.Arrow = arrow.Key;
                    k.Arrows = Math.Max(1, arrow.Value);
                    foreach (KeyValuePair<string, int> x in l.Items)
                    {
                        if (x.Key == bow || x.Key == arrow.Key) continue;
                        if (Starts(x.Key, "Knife")) k.Side = x.Key;
                        else if (Starts(x.Key, "Helmet") || Starts(x.Key, "Armor") || Starts(x.Key, "Cape")) k.Wear.Add(x.Key);
                    }
                    return k;
                }
            var w = new List<string>();
            foreach (string x in weapons) if (!Starts(x, "Spear")) w.Add(x);
            if (w.Count == 0) w.AddRange(weapons);
            k.Weapon = w.Count > 0 ? w[i % w.Count] : "Club";
            k.Wear.AddRange(armor);
            foreach (KeyValuePair<string, int> x in extras) if (Starts(x.Key, "Shield")) { k.Shield = x.Key; break; }
            return k;
        }

        private static bool Starts(string s, string with) => s != null && s.StartsWith(with, StringComparison.OrdinalIgnoreCase);

        // ---------- armor and hits between Vikings ----------

        /// <summary>
        /// Between Vikings at least this share of a hit gets through armor (VikingHitShare, a quarter). before and after: the
        /// hit's damage before and after armor. What to multiply it by: 1 when enough got through already.
        /// </summary>
        public static float ShareFactor(float before, float after, float share)
        {
            if (!(share > 0f) || !(before > 0f) || !(after > 0f)) return 1f;
            float least = before * Math.Min(share, 1f);
            return after >= least ? 1f : least / after;
        }

        /// <summary>
        /// What a raider's weapon does, so that they hit as hard on average as a villager of that skill (0 to 1). The game
        /// rolls 0.75 to 1 of a weapon's damage for a creature, and about 0.4 + 0.6 x skill for a player or a villager.
        /// </summary>
        public static float RaiderHit(float skill)
        {
            float s = Math.Max(0f, Math.Min(1f, skill));
            return Math.Min(1f, (0.4f + 0.6f * s) / 0.875f);
        }

        // ---------- when it's the full fight, and when it's over ----------

        /// <summary>The figures to compare come from the time both sides are nearly whole: from the first hit until a quarter of either is down, 30 s at most.</summary>
        public const float FullFightSeconds = 30f, StillWhole = 0.75f;

        public static bool FullFight(int raidersUp, int raiders, int yoursUp, int yours, float sinceFirstHit) =>
            sinceFirstHit >= 0f && sinceFirstHit < FullFightSeconds && raidersUp >= raiders * StillWhole && yoursUp >= yours * StillWhole;

        public const float NeverMet = 45f, Longest = 300f;

        /// <summary>Why the battle is over, or null while it goes on. sinceFirstHit below 0: nobody has been hit yet.</summary>
        public static string Over(int raidersUp, int yoursUp, int yours, bool youDown, float since, float sinceFirstHit)
        {
            if (raidersUp <= 0) return "your side won";
            if (yours > 0 && yoursUp <= 0) return "the raiders won";
            if (yours <= 0 && youDown) return "the raiders put you down";
            if (sinceFirstHit < 0f && since > NeverMet) return "they never got to each other";
            return since > Longest ? "stopped after 5 minutes" : null;
        }
    }
}
