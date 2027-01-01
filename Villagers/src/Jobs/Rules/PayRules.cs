namespace Villagers
{
    /// <summary>Who takes a worker's wages out of the chests. No game is in here, so the tests can run it.</summary>
    internal static class PayRules
    {
        /// <summary>
        /// With a Bailiff in the settlement, workers wait to be paid in person. One who has stopped working over it doesn't:
        /// the Bailiff missed them for days (asleep, no way through), so they help themselves.
        /// </summary>
        public static bool TakesOwn(bool isBailiff, bool bailiffThere, bool onStrike) => isBailiff || !bailiffThere || onStrike;
    }
}
