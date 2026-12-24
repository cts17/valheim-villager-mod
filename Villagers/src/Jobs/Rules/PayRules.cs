namespace Villagers
{
    /// <summary>Who takes a worker's wages out of the chests. No game is in here, so the tests can run it.</summary>
    internal static class PayRules
    {
        /// <summary>
        /// With a Steward in the settlement, workers wait to be paid in person. One who has stopped working over it doesn't:
        /// the Steward missed them for days (asleep, busy with the hurt, no way through), so they help themselves.
        /// </summary>
        public static bool TakesOwn(bool isSteward, bool stewardThere, bool onStrike) => isSteward || !stewardThere || onStrike;
    }
}
