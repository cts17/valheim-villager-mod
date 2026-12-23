namespace Villagers
{
    /// <summary>
    /// Which bed a villager would rather have (lower is better, None is never). Where they work comes first, then guards to
    /// a Guardhouse and everyone else to a House, then the other of those two, then a free bed in the Tavern, as at an inn.
    /// Someone who works in the Tavern and has no bed takes a guest's, when nothing else is free. No game in here, so the
    /// tests can run it.
    /// </summary>
    internal static class BedRules
    {
        public const int Work = 0, Home = 1, OtherHome = 2, Inn = 3, FromGuest = 4, None = int.MaxValue;

        /// <summary>A free bed. home: in a House or Guardhouse.</summary>
        public static int Rank(bool atWork, bool home, bool guardhouse, bool guard, bool tavern)
        {
            if (atWork) return Work;
            if (home) return guard == guardhouse ? Home : OtherHome;
            return tavern ? Inn : None;
        }

        /// <summary>A bed someone has. Only a guest gives one up: not one of the Tavern's own, nor one you put there.</summary>
        public static int RankTaken(bool worksInTavern, bool holderWorksInTavern, bool holderPlaced, bool tavern) =>
            tavern && worksInTavern && !holderWorksInTavern && !holderPlaced ? FromGuest : None;

        /// <summary>Whether a guest at the Tavern moves out to this bed.</summary>
        public static bool MovesOut(int rank) => rank < Inn;
    }
}
