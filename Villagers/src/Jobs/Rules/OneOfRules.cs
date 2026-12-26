// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;

namespace Villagers
{
    /// <summary>Recipes that take any one of their ingredients (raw fish from whichever fish there is).</summary>
    internal static class OneOfRules
    {
        /// <summary>Which ingredient to use, by how many are needed and there: the one with most left over, or -1 for none.</summary>
        public static int Pick(int[] need, int[] have)
        {
            int best = -1;
            for (int i = 0; i < need.Length; i++)
                if (need[i] > 0 && have[i] >= need[i] && (best < 0 || have[i] - need[i] > have[best] - need[best])) best = i;
            return best;
        }

        /// <summary>How many come out, as the game counts it: more from an ingredient of a higher quality (a bigger fish).</summary>
        public static int Made(int amount, int quality, float perQuality, int extra) =>
            Math.Max(1, amount + (int)Math.Ceiling((Math.Max(1, quality) - 1) * amount * perQuality) + extra);
    }
}
