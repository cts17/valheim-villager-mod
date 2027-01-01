namespace Villagers
{
    /// <summary>Food on the fire: how long a cook stays with it, and what a gap in time does to it. No game is in here, so the tests can run it.</summary>
    internal static class FireRules
    {
        /// <summary>The game works a station once a second; more than this at once is a gap (nobody was near, or the night flew by).</summary>
        public const float GapFrom = 5f;
        /// <summary>What a gap counts as.</summary>
        public const float GapCounts = 1f;
        /// <summary>How long after a cook put something on it's theirs: past the slowest dish, burning included.</summary>
        public const double Theirs = 180.0;
        /// <summary>Seconds past the cooking time a cook waits for what they put on, before they leave it.</summary>
        private const float Spare = 40f;

        /// <summary>
        /// The seconds a station cooks for. A cook can't take anything off during a gap, so for food a cook put on
        /// it hardly counts. <paramref name="putAgo"/> is how long before the gap that was.
        /// </summary>
        public static float Cooks(float seconds, double putAgo) =>
            seconds > GapFrom && putAgo >= 0.0 && putAgo <= Theirs ? GapCounts : seconds;

        /// <summary>How long a cook whose shift is over stays by what they put on.</summary>
        public static float StaysFor(float cookTime) => (cookTime > 0f ? cookTime : 0f) + Spare;
    }
}
