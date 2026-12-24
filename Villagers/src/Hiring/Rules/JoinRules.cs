namespace Villagers
{
    /// <summary>
    /// Strangers who come to a settlement stone: which biomes they come from, what they ask to join, and when they offer
    /// to. No game in here, so the tests can run it.
    /// </summary>
    internal static class JoinRules
    {
        /// <summary>What an inn still lacks before a stranger offers to join, in the order it's looked at.</summary>
        public enum Lacks { Nothing, Room, Inn, Bed, Cook, Food }

        /// <summary>
        /// The biome tiers a player is working through: the last boss's biome and the next (the Meadows alone before the
        /// first boss). The quest board asks here too, so the two can't disagree. lastBoss: -1 for none.
        /// </summary>
        public static int[] Tiers(int lastBoss, int count)
        {
            if (lastBoss < 0) return new[] { 0 };
            if (lastBoss >= count) lastBoss = count - 1;
            return lastBoss + 1 < count ? new[] { lastBoss, lastBoss + 1 } : new[] { lastBoss };
        }

        /// <summary>A third of the hiring price, to the nearest 50 coins. Never free unless hiring is.</summary>
        public static int Cost(int hire)
        {
            if (hire <= 0) return 0;
            int c = (hire * 2 + 150) / 300 * 50;
            return c > 0 ? c : hire < 50 ? hire : 50;
        }

        /// <summary>room: the settlement has work for one more. meals: servings at the inn, of the 'needed' it takes.</summary>
        public static Lacks Offer(bool room, bool inn, bool bed, bool cook, int meals, int needed)
        {
            if (!room) return Lacks.Room;
            if (!inn) return Lacks.Inn;
            if (!bed) return Lacks.Bed;
            if (!cook) return Lacks.Cook;
            return meals < needed || meals <= 0 ? Lacks.Food : Lacks.Nothing;
        }
    }
}
