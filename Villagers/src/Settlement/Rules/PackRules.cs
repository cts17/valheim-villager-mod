using System;

namespace Villagers
{
    /// <summary>Stacking what you carry into a companion's pack. No game code here.</summary>
    internal static class PackRules
    {
        /// <summary>How many of a stack go in: what there's room for, and no more than they can carry.</summary>
        public static int Takes(int stack, int room, float weightLeft, float each)
        {
            int n = Math.Min(stack, room);
            if (n <= 0) return 0;
            if (each <= 0f) return n;
            if (weightLeft <= 0f) return 0;
            double byWeight = Math.Floor(weightLeft / each + 0.001);
            return byWeight >= n ? n : (int)byWeight;
        }

        /// <summary>Only things that stack, and only what they already have some of. Gear stays with you.</summary>
        public static bool Stacks(int maxStack, bool quest, bool equipped, bool theyHaveSome) =>
            maxStack > 1 && !quest && !equipped && theyHaveSome;
    }
}
