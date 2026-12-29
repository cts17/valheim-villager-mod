using System;

namespace Villagers
{
    /// <summary>What the game that runs a ship does with her course now.</summary>
    internal enum HelmDo
    {
        Steer,  // the companion at the helm holds the course
        Coast,  // nobody at the helm for a moment: rudder straight, half sail at most
        Halt,   // sails down until the player is back aboard
        End     // the course is over
    }

    internal enum HelmEnd { None, Taken, Gone, Nobody }

    /// <summary>Holding a course with a companion at the helm: who may, when it's over, how much sail. No game code here.</summary>
    internal static class CourseRules
    {
        public const float BackWithin = 60f;     // the player overboard: this long to climb back
        public const float HelmWithin = 20f;     // a companion on the way to the helm: this long to get there
        private const float NobodyFor = 3f;      // nobody to take it: over after this (one may still be loading)
        private const float TakenAfter = 1.5f;   // the player giving the order may still be letting go of the rudder

        public const int Back = 1; // the game's own number for backing oars; the others are in HelmRules

        /// <summary>
        /// playerSteers: a player has the rudder. given: seconds since the order. aboard: whoever gave it is on the ship; gone:
        /// seconds since they last were; ashore: they stand on land, or went off through a portal. manned: the companion is at the helm; unmanned: seconds since one was, or since the
        /// order; coming: one is on the way.
        /// </summary>
        public static HelmDo Decide(bool playerSteers, float given, bool aboard, float gone, bool ashore, bool manned, float unmanned, bool coming, out HelmEnd why)
        {
            why = HelmEnd.None;
            if (playerSteers && given >= TakenAfter) { why = HelmEnd.Taken; return HelmDo.End; }
            if (!aboard)
            {
                if (!ashore && gone < BackWithin) return HelmDo.Halt;
                why = HelmEnd.Gone;
                return HelmDo.End;
            }
            if (manned) return HelmDo.Steer;
            if (unmanned < (coming ? HelmWithin : NobodyFor)) return HelmDo.Coast;
            why = HelmEnd.Nobody;
            return HelmDo.End;
        }

        /// <summary>
        /// The sail to have up. most: what the player allows (HelmRules.Stop, Row, Half or Full). push: the wind's, on this heading.
        /// was: what's up now. off: degrees off course. speed: forward, metres a second.
        /// </summary>
        public static int Sail(int most, float push, int was, float off, float speed)
        {
            if (most <= HelmRules.Stop) return Brake(speed, was);
            if (most <= HelmRules.Row) return HelmRules.Row;
            bool wind = push > 0.3f || (push >= 0.1f && was >= HelmRules.Half); // between the two marks it stays as it was
            if (!wind) return HelmRules.Row;
            off = Math.Abs(off);
            if (off > 70f && speed < 1.5f) return HelmRules.Row; // the oars turn her on the spot, sails can't
            if (most >= HelmRules.Full && off < (was == HelmRules.Full ? 40f : 20f)) return HelmRules.Full;
            return HelmRules.Half;
        }

        /// <summary>Stopping: a ship drifts on a long way with her sails down, so the oars back until she has nearly stopped.</summary>
        public static int Brake(float speed, int was) => speed > (was == Back ? 0.3f : 0.8f) ? Back : HelmRules.Stop;

        /// <summary>Nobody at the helm: half sail at most, and nobody rows.</summary>
        public static int Coast(int was) => was >= HelmRules.Half ? HelmRules.Half : HelmRules.Stop;

        /// <summary>How far ahead to look for shallows and rocks. Nearly still and turning away, only what's right before the bow.</summary>
        public static float LookAhead(float speed, float off) =>
            Math.Abs(off) > 25f && speed < 3f ? 16f : 20f + Math.Max(0f, speed) * 5f;

        /// <summary>The next sail up or down from this one, for the wheel's Faster and Slower.</summary>
        public static int Step(int most, bool faster)
        {
            if (faster) return most < HelmRules.Row ? HelmRules.Row : most < HelmRules.Half ? HelmRules.Half : HelmRules.Full;
            return most > HelmRules.Half ? HelmRules.Half : most > HelmRules.Row ? HelmRules.Row : HelmRules.Stop;
        }

        public static string SailName(int most) =>
            most >= HelmRules.Full ? "full sail" : most == HelmRules.Half ? "half sail" : most == HelmRules.Row ? "oars only" : "stopped";

        /// <summary>Who makes the best helmsman, best first (0): one whose place in a fight at sea is a seat. By CombatRole.Role's numbers.</summary>
        public static int HelmRank(int role)
        {
            switch (role)
            {
                case 0: return 0;  // melee
                case 4: return 1;  // healer
                case 3: return 2;  // mage
                case 2: return 3;  // archer
                default: return 4; // tank
            }
        }

        private static readonly string[] s_ways = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
        public static string Compass(float heading) => s_ways[(int)Math.Floor(HelmRules.Wrap(heading + 22.5f) / 45f) % 8];
    }
}
