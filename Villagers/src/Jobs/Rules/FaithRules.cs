// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>Whom a Priest goes to see, how well a Religious site is kept, and what a boss's trophy there protects from.</summary>
    internal static class FaithRules
    {
        // ---------- the daily round ----------

        /// <summary>What a visit is for, the most pressing first.</summary>
        internal enum Visit { Grief, Rivals, Low, None }

        /// <summary>Someone the Priest could go to.</summary>
        internal struct Soul
        {
            public float Grief;     // what their grief takes from their happiness (0 or less)
            public bool Rival;      // someone they've fallen out with is near, and nobody made peace between them lately
            public float Happy;     // 0 to 100
            public int LastVisit;   // the day of the last one
            public float Far;       // metres from the Priest
        }

        /// <summary>Days before the same person is visited again, and before the same two are talked round again.</summary>
        public const int VisitDays = 2, MendDays = 3;
        /// <summary>Less grief than this passes by itself; happier than that, they're fine.</summary>
        public const float GriefFrom = 4f, HappyBelow = 75f;

        public static Visit Why(Soul s, int today)
        {
            if (today - s.LastVisit < VisitDays) return Visit.None;
            if (s.Grief <= -GriefFrom) return Visit.Grief;
            if (s.Rival) return Visit.Rivals;
            return s.Happy < HappyBelow ? Visit.Low : Visit.None;
        }

        /// <summary>
        /// The one to see next, or -1: the grieving first (the deepest grief), then those with a rival near (the closest),
        /// then the unhappiest.
        /// </summary>
        public static int Next(IList<Soul> all, int today, out Visit why)
        {
            why = Visit.None;
            int best = -1;
            for (int i = 0; i < all.Count; i++)
            {
                Visit w = Why(all[i], today);
                if (w == Visit.None || w > why) continue;
                if (w < why || best < 0 || Before(all[i], all[best], w)) { best = i; why = w; }
            }
            return best;
        }

        private static bool Before(Soul a, Soul b, Visit w) =>
            w == Visit.Grief ? a.Grief < b.Grief : w == Visit.Rivals ? a.Far < b.Far : a.Happy < b.Happy;

        // ---------- the site ----------

        internal enum Grade { Plain = 0, Kept = 1, Hallowed = 2 }

        /// <summary>What stands in a Religious site.</summary>
        internal struct Site
        {
            public bool Centre;     // an item stand, brazier, fire or table to gather round
            public bool Fine;       // a shrine: a boss's trophy on a stand; a church: a table or stand under a roof
            public int Lights;      // burning
            public int Seats;
            public int Kinds;       // of decoration, each counted once
        }

        private static readonly int[] s_lights = { 0, 3, 6 }, s_seats = { 0, 4, 8 }, s_kinds = { 0, 3, 5 };
        public static int Lights(Grade g) => s_lights[(int)g];
        public static int Seats(Grade g) => s_seats[(int)g];
        public static int Kinds(Grade g) => s_kinds[(int)g];
        public static bool Centre(Site s, Grade g) => g == Grade.Plain || (g == Grade.Kept ? s.Centre : s.Fine);

        public static bool Meets(Site s, Grade g) => Centre(s, g) && s.Lights >= Lights(g) && s.Seats >= Seats(g) && s.Kinds >= Kinds(g);

        public static Grade Of(Site s) =>
            !Meets(s, Grade.Kept) ? Grade.Plain : Meets(s, Grade.Hallowed) ? Grade.Hallowed : Grade.Kept;

        /// <summary>
        /// The grade to keep: a better one counts at once, a worse one only at the day's first look, after the Priest has
        /// seen to the fires. So a torch that burns out by day takes nothing away.
        /// </summary>
        public static Grade Keep(Grade had, Grade now, bool firstToday) => now > had || firstToday ? now : had;

        /// <summary>A number that goes up with the grade; one that's off (0) stays off.</summary>
        public static float With(float plain, float each, Grade g) => plain <= 0f ? plain : plain + (each > 0f ? each : 0f) * (int)g;

        // ---------- the boss's trophy ----------

        /// <summary>The creatures of each boss's biome (0 Meadows .. 6 Ashlands), then the Deep North's that share a name with others.</summary>
        private static readonly string[] s_creatures =
        {
            "Eikthyr,Boar,Neck,Deer,Greyling,Skeleton_Meadows",
            "gd_king,TentaRoot,Greydwarf,Skeleton,Ghost,Bjorn,Troll",
            "Bonemass,Draugr,Blob,BlobElite,Leech,Wraith,Surtling,Abomination,Bat_Swamp,Skeleton_Swamps,BogWitchKvastur",
            "Dragon,Wolf,Hatchling,Ulv,Bat,Fenring,StoneGolem,Skeleton_Mountains",
            "GoblinKing,Goblin,GoblinArcher,GoblinShaman,GoblinBrute,GoblinBruteBros,Deathsquito,BlobTar,Lox,Unbjorn",
            "SeekerQueen,Seeker,SeekerBrood,SeekerBrute,Tick,Gjall,Hare,Dverger,DvergerMage,DvergerMageFire,DvergerMageIce,DvergerMageSupport",
            "Fader,Charred,Asksvin,Volture,Morgen,FallenValkyrie,BonemawSerpent,BlobLava,DvergerAshlands",
            "Greydwarf_Frozen,Greydwarf_Shaman_Frozen,Skeleton_DeepNorth",
        };

        /// <summary>The biome tier a creature belongs to, by the longest listed name that is it or the front of it up to a "_"; -1 for one that isn't listed.</summary>
        public static int BiomeOf(string creature)
        {
            int best = -1, length = 0;
            if (string.IsNullOrEmpty(creature)) return best;
            for (int i = 0; i < s_creatures.Length; i++)
                foreach (string c in s_creatures[i].Split(','))
                    if (c.Length > length && creature.StartsWith(c, StringComparison.OrdinalIgnoreCase) && (creature.Length == c.Length || creature[c.Length] == '_'))
                    {
                        best = i;
                        length = c.Length;
                    }
            return best;
        }

        /// <summary>What a creature's hit is multiplied by, for someone protected from this biome (-1: from none).</summary>
        public static float Shield(int biome, string creature, float share) =>
            biome < 0 || share <= 0f || BiomeOf(creature) != biome ? 1f : 1f - Math.Min(share, 0.9f);
    }
}
