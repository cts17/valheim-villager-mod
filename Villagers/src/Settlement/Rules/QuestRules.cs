using System;
using System.Globalization;

namespace Villagers
{
    /// <summary>
    /// What a quest board's quest is worth. A kill is worth its creature's health plus its strongest hit, both read from the
    /// game, times how rare it is, a fifth of that in coins. An elite quest pays a bonus on top: a dangerous creature, or
    /// starred ones ("Boar**"). Experience goes by the same worth, beside that of the biome's ordinary creature.
    /// No game in here, so the tests can run it.
    /// </summary>
    internal static class QuestRules
    {
        /// <summary>Behind a creature's name: only ones with a star count, or with as many as there are of these.</summary>
        public const char Star = '*';
        private const float WorthPerCoin = 5f;
        private const float OrdinaryHunt = 0.75f;  // the long hunts for ordinary creatures pay this much of each kill
        private const float KillsPerXp = 5f;       // the biome's experience is for this many ordinary creatures
        private const float EliteFrom = 2.5f;      // an unlisted creature worth this many ordinary ones is elite

        /// <summary>How rare creatures are, for the QuestRarity setting; anything else counts as 1. "*" is any starred one.</summary>
        public const string DefaultRarity = "Ghost:1.5, Bjorn:1.5, Troll:1.5, Wraith:1.5, Abomination:1.5, Fenring:1.5, Fenring_Cultist:1.5, StoneGolem:1.5, Unbjorn:1.5, Gjall:1.5, Morgen:1.5, FallenValkyrie:1.5, JotunWitch:1.5, ElakingMole:1.5, Barka:1.5, TrollFrost:1.5, Skeleton_Poison:2, *:2";

        /// <summary>The ordinary creature of each biome tier.</summary>
        public static readonly string[] Ordinary = { "Boar", "Greydwarf", "Draugr", "Wolf", "Goblin", "Seeker", "Charred_Melee", "Elaking" };

        /// <summary>About what an ordinary creature's health and hit come to in each biome, for when the game can't say.</summary>
        private static readonly float[] UsualWorth = { 20f, 54f, 148f, 150f, 260f, 300f, 730f, 500f };

        /// <summary>
        /// The quests of each biome tier (0 Meadows .. 7 Deep North), "prefix:kills". A name counts every creature that starts
        /// with it, so Greydwarf counts brutes too. "**": only with two stars or more, for a two-star one's pay; a
        /// board asks for fewer when that already pays the most a quest can. Ones the game doesn't have are skipped.
        /// </summary>
        public static readonly string[] Hunts =
        {
            "Boar:12, Deer:10, Neck:12, Greyling:16, Boar**:3, Deer**:3, Neck**:3, Greyling**:4",
            "Greydwarf:20, Skeleton:16, Ghost:4, Greydwarf_Shaman:6, Greydwarf_Elite:3, Skeleton_Poison:1, Bjorn:1, Troll:1, Greydwarf**:5, Skeleton**:4",
            "Draugr:16, Blob:12, Leech:10, Wraith:4, Surtling:8, Draugr_Elite:3, BlobElite:3, Abomination:1, Draugr**:4",
            "Wolf:12, Hatchling:8, Ulv:6, Bat:12, Wolf**:3, Fenring:2, Fenring_Cultist:2, StoneGolem:1",
            "Goblin:16, Deathsquito:10, BlobTar:8, GoblinShaman:6, GoblinBrute:2, Lox:2, Unbjorn:1, Goblin**:4, GoblinShaman**:2",
            "Seeker:10, Tick:12, Seeker**:3, SeekerBrute:1, Gjall:1",
            "Charred:16, Asksvin:8, Volture:8, Charred**:4, Asksvin**:2, Morgen:1, FallenValkyrie:1",
            "Elaking:10, Greydwarf_Frozen:16, Skeleton_DeepNorth:12, Moose:4, Elaking**:3, JotunWarrior:1, JotunWitch:1, ElakingMole:1, Barka:1, TrollFrost:1",
        };

        private static readonly string[] Elites =
        {
            "Greydwarf_Elite", "Skeleton_Poison", "Bjorn", "Troll", "Draugr_Elite", "BlobElite", "Abomination", "Fenring", "Fenring_Cultist",
            "StoneGolem", "GoblinBrute", "Lox", "Unbjorn", "SeekerBrute", "Gjall", "Morgen", "FallenValkyrie",
            "JotunWarrior", "JotunWitch", "ElakingMole", "Barka", "TrollFrost",
        };
        private static readonly string[] Normals =
        {
            "Boar", "Deer", "Neck", "Greyling", "Greydwarf", "Greydwarf_Shaman", "Skeleton", "Ghost", "Draugr", "Blob", "Leech", "Surtling",
            "Wraith", "Wolf", "Hatchling", "Ulv", "Bat", "Goblin", "GoblinArcher", "GoblinShaman", "Deathsquito", "BlobTar", "Seeker", "Tick",
            "Hare", "Charred", "Asksvin", "Volture", "Elaking", "Moose",
        };

        public static bool Starred(string target) => !string.IsNullOrEmpty(target) && target[target.Length - 1] == Star;

        /// <summary>The fewest stars that count: 0 for any creature.</summary>
        public static int Stars(string target) => (target ?? "").Length - Bare(target).Length;

        /// <summary>True when a kill ("Goblin_Archer***": that creature, with three stars) counts for a quest's target.</summary>
        public static bool Counts(string target, string killed) =>
            Stars(killed) >= Stars(target) && Bare(killed).StartsWith(Bare(target), StringComparison.OrdinalIgnoreCase);

        /// <summary>True when two quests would be for the same thing, however many stars they ask for.</summary>
        public static bool Same(string a, string b) =>
            Starred(a) == Starred(b) && Bare(a).Equals(Bare(b), StringComparison.OrdinalIgnoreCase);

        /// <summary>The biome tier whose quests list a creature, or -1.</summary>
        public static int TierOf(string creature)
        {
            for (int i = 0; i < Hunts.Length; i++)
                foreach (string line in Hunts[i].Split(','))
                    if (Fits(Bare(line.Trim().Split(':')[0]), Bare(creature))) return i;
            return -1;
        }

        /// <summary>The creature's name without the star mark.</summary>
        public static string Bare(string target) => (target ?? "").TrimEnd(Star);

        /// <summary>True when a listed name is this creature, or the front of it up to a "_" (Charred for Charred_Melee).</summary>
        private static bool Fits(string listed, string name) =>
            name.StartsWith(listed, StringComparison.OrdinalIgnoreCase) && (name.Length == listed.Length || name[listed.Length] == '_');

        private static int Longest(string[] list, string name)
        {
            int best = 0;
            foreach (string s in list) if (s.Length > best && Fits(s, name)) best = s.Length;
            return best;
        }

        /// <summary>What one kill is worth before rarity: health plus the strongest hit. Each star adds a share of both (the game: all of the health, half of the hit).</summary>
        public static float Worth(string target, float health, float hit, int tier, float healthPerStar = 1f, float hitPerStar = 0.5f)
        {
            if (health <= 0f) { health = Usual(tier); hit = 0f; }
            int stars = Stars(target);
            return health * (1f + healthPerStar * stars) + hit * (1f + hitPerStar * stars);
        }

        public static float Usual(int tier) => UsualWorth[Math.Max(0, Math.Min(UsualWorth.Length - 1, tier))];

        /// <summary>worth: from Worth. ordinary: the worth of the biome's ordinary creature.</summary>
        public static bool Elite(string target, float worth, float ordinary)
        {
            if (Starred(target)) return true;
            int elite = Longest(Elites, target), normal = Longest(Normals, target);
            if (elite > 0 || normal > 0) return elite > normal;
            return worth >= EliteFrom * ordinary;
        }

        /// <summary>How rare a creature is by the setting ("Troll:1.5, *:2"): the longest name that fits, a star's if that's higher.</summary>
        public static float Rarity(string setting, string target)
        {
            string name = Bare(target);
            float r = 1f, star = 1f;
            int best = 0;
            foreach (string part in (setting ?? "").Split(','))
            {
                int colon = part.LastIndexOf(':');
                if (colon <= 0 || !float.TryParse(part.Substring(colon + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float x) || !(x >= 0f)) continue;
                string who = part.Substring(0, colon).Trim();
                if (who == "*") star = x;
                else if (who.Length > best && Fits(who, name)) { best = who.Length; r = x; }
            }
            return Starred(target) ? Math.Max(r, star) : r;
        }

        /// <summary>How many kills one trophy counts as: the rarer it drops, the more. chance: 0 to 1, 0 when unknown.</summary>
        public static float KillsPerTrophy(float chance) => chance > 0f ? Clamp(0.25f / chance, 1f, 2.5f) : 2.5f;

        /// <summary>
        /// A trophy's price in coins: a share of what one kill pays, more for one that seldom drops, to the nearest 5 from 10 up.
        /// worth: one kill's, with rarity.
        /// </summary>
        public static int TrophyPrice(float worth, float chance, float share, float least)
        {
            float p = Math.Max(least, worth / WorthPerCoin * share * KillsPerTrophy(chance));
            return p >= 10f ? (int)Math.Round(p / 5f, MidpointRounding.AwayFromZero) * 5 : Math.Max(1, (int)Math.Round(p));
        }

        /// <summary>What a hunt is worth. kill: one kill, from Total.</summary>
        public static float HuntTotal(int kills, float kill, bool elite) => Math.Max(0, kills) * kill * (elite ? 1f : OrdinaryHunt);

        /// <summary>A star hunt's kills: no more than it takes to reach the cap (0: no cap).</summary>
        public static int KillsToCap(int kills, float kill, float multiplier, int cap)
        {
            float coins = kill / WorthPerCoin * multiplier;
            return cap <= 0 || coins <= 0f ? kills : Math.Max(1, Math.Min(kills, (int)Math.Ceiling(cap / coins)));
        }

        /// <summary>How many trophies a quest asks for where a hunt would ask for this many kills: 1 to 3.</summary>
        public static int Trophies(int kills, bool elite) => Math.Max(1, Math.Min(3, (int)Math.Ceiling(kills / (elite ? 4f : 8f))));

        /// <summary>What a trophy quest is worth: for each, one kill and the trader's price in coins.</summary>
        public static float TrophyTotal(int trophies, float kill, float price) => Math.Max(0, trophies) * (kill + price * WorthPerCoin);

        /// <summary>Everything the quest's kills are worth, rarity and the elite bonus included.</summary>
        public static float Total(float kills, float worth, float rarity, bool elite, float eliteBonus) =>
            Math.Max(0f, kills) * worth * rarity * (elite ? Math.Max(1f, eliteBonus) : 1f);

        /// <summary>Coins, to the nearest 5 and at least 5 (none when the multiplier is 0), at most the cap (0: no cap).</summary>
        public static int Coins(float total, float multiplier, int cap)
        {
            if (multiplier <= 0f) return 0;
            int coins = Math.Max(5, (int)Math.Round(total / WorthPerCoin * multiplier / 5f, MidpointRounding.AwayFromZero) * 5);
            return cap > 0 ? Math.Min(coins, cap) : coins;
        }

        /// <summary>How many times the biome's experience a quest gives.</summary>
        public static float Size(float total, float ordinary) => ordinary > 0f ? total / ordinary / KillsPerXp : 1f;

        /// <summary>Experience: half to three times the biome's, to the nearest 10, since it isn't cut by the soft cap.</summary>
        public static float Xp(float biome, float size) =>
            biome <= 0f ? 0f : (float)Math.Round(biome * Clamp(size, 0.5f, 3f) / 10f, MidpointRounding.AwayFromZero) * 10f;

        /// <summary>
        /// Two normal quests, then an elite one, on through the days: k is which of the 'add' quests now due it is, the last of them
        /// being today's last.
        /// </summary>
        public static bool EliteTurn(long today, int perDay, int add, int k)
        {
            long n = (today + 1) * perDay - add + k;
            return ((n % 3) + 3) % 3 == 2;
        }

        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
