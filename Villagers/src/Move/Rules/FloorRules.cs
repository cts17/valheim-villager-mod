using System;

namespace Villagers
{
    /// <summary>Which floor someone should stand on, with the game's checks already done. No game code in here.</summary>
    internal static class FloorRules
    {
        /// <summary>Roof pieces have it in their name in every building set (wood_roof_45, darkwood_roof, piece_grausten_roof...).</summary>
        public static bool RoofName(string prefab) => prefab != null && prefab.IndexOf("roof", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>
        /// Of the floors under a spot, the one nearest a height: someone on the ground works from the ground, someone
        /// upstairs from upstairs. -1 when none will do.
        /// </summary>
        public static int Nearest(float[] heights, bool[] standable, int count, float y)
        {
            int best = -1;
            for (int i = 0; i < count; i++)
                if (standable[i] && (best < 0 || Math.Abs(heights[i] - y) < Math.Abs(heights[best] - y))) best = i;
            return best;
        }
    }
}
