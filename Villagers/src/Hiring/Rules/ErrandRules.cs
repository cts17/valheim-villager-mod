namespace Villagers
{
    /// <summary>
    /// The keys on a wanderer: Shift+E takes them in (hired, or let into your settlement when they ask to join). On one for
    /// hire, E is for their errand and never pays for anything. What E does goes by how far the errand is, and the hover
    /// text asks here too, so the two can't disagree. No game in here, so the tests can run it.
    /// </summary>
    internal static class ErrandRules
    {
        public enum Step
        {
            None,     // they have no errand
            TakeOn,   // a hunt nobody's told them they'd do yet
            Hunting,  // on it: how many so far
            Bring,    // they want something you don't carry
            HandOver, // you carry some of what they want
            Done,     // done: they come for less
        }

        /// <summary>True when the key hires them; false when it's for their errand.</summary>
        public static bool Hires(bool shift) => shift;

        /// <summary>On a stranger asking to join a settlement: true lets them stay, false sends them away.</summary>
        public static bool Welcomes(bool shift) => shift;

        /// <summary>kills: yours since you took it on, or -1 when you haven't. given: handed over so far, by anyone.</summary>
        public static Step Next(bool any, bool slay, int amount, int kills, int given, int carried)
        {
            if (!any) return Step.None;
            if (slay) return kills < 0 ? Step.TakeOn : kills < amount ? Step.Hunting : Step.Done;
            return given >= amount ? Step.Done : carried > 0 ? Step.HandOver : Step.Bring;
        }

        /// <summary>How many go over: no more than they still want.</summary>
        public static int Hand(int amount, int given, int carried)
        {
            int left = amount - given;
            if (left <= 0 || carried <= 0) return 0;
            return carried < left ? carried : left;
        }
    }
}
