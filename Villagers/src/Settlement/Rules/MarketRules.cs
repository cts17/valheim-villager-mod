namespace Villagers
{
    /// <summary>How a trader's price for one item falls as you sell. No game is in here, so the tests can run it.</summary>
    internal static class MarketRules
    {
        /// <summary>
        /// The share of the full price paid for the next one, with 'used' sold already (less what has recovered): all of it
        /// for the first 'grace', then steadily less, to nothing at 'limit'.
        /// </summary>
        public static float Share(float used, int grace, int limit)
        {
            if (used >= limit) return 0f;
            if (used <= grace) return 1f;
            return 1f - (used - grace) / (limit - grace); // here grace < used < limit
        }

        /// <summary>How many more of one item the trader takes right now, of 'limit': whole lots only, for what's bought ten at a time.</summary>
        public static int Room(float used, int limit, int lot)
        {
            int room = (int)System.Math.Ceiling(limit - System.Math.Max(0f, used));
            if (room <= 0) return 0;
            return lot > 1 ? room - room % lot : room;
        }
    }
}
