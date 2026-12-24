using System;

namespace Villagers
{
    /// <summary>
    /// What raising one of the fallen costs, and where someone raised at their tombstone stands up. No game in here, so the
    /// tests can run it.
    /// </summary>
    internal static class RaiseRules
    {
        /// <summary>The owner this close (metres) to the grave counts as there, whoever pays.</summary>
        public const float OwnerNear = 60f;
        /// <summary>A grave this close to their settlement stone: they go straight back to work.</summary>
        public const float HomeNear = 100f;

        internal enum Stand
        {
            Follow,   // at the grave, with their owner
            Wait,     // at the grave, waiting there: their owner's party is full
            Work,     // at the grave, and off to work: it's in or beside their settlement
            AsUsual,  // their owner isn't there: at their settlement stone, or beside their owner, as when raised at a stone
        }

        /// <summary>Coins, as a share of what hiring someone from their biome costs.</summary>
        public static int Coins(int hire, float share) =>
            Math.Max(0, (int)Math.Ceiling(Math.Max(0, hire) * (double)Math.Max(0f, share) - 0.001));

        public static Stand Where(bool homeNear, bool ownerNear, bool room) =>
            homeNear ? Stand.Work : !ownerNear ? Stand.AsUsual : room ? Stand.Follow : Stand.Wait;
    }
}
