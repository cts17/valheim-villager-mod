namespace Villagers
{
    /// <summary>Where things from a drop-off chest go. No game is in here, so the tests can run it.</summary>
    internal static class DropOffRules
    {
        /// <summary>Stacks carried in one trip.</summary>
        public const int Stacks = 6;

        public const int Nowhere = int.MaxValue;

        /// <summary>
        /// How good a chest with room is for an item, lowest first: one labelled for it, one that holds it already, any in the
        /// Storehouse, any other, then one kept for a single other thing. fit is ChestLabels.Fit (below 0: labelled for others).
        /// </summary>
        public static int Rank(bool labelled, bool holds, bool storehouse, int fit)
        {
            if (fit < 0) return Nowhere;
            if (labelled) return 0;
            if (holds) return 1;
            if (fit == 2) return 4;
            return storehouse ? 2 : 3;
        }
    }
}
