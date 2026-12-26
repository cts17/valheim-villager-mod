// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;

namespace Villagers
{
    /// <summary>When a farmer goes on picking, and which picked spots are sown together from one place.</summary>
    internal static class SowRules
    {
        /// <summary>A ripe crop this close to a picked spot is part of the same field (metres).</summary>
        public const float SameField = 12f;

        /// <summary>dx, dz: from a picked spot to a ripe crop. True when it's picked before any of the field is sown.</summary>
        public static bool PickFirst(float dx, float dz) => dx * dx + dz * dz <= SameField * SameField;

        /// <summary>How many more are sown at a stop after the first, for a square of 'grid' by 'grid'.</summary>
        public static int More(int grid) => Math.Max(0, grid * grid - 1);

        /// <summary>dx, dz: from where the first was sown. True when the spot is inside the square sown from there.</summary>
        public static bool InSquare(float dx, float dz, int grid, float spacing)
        {
            float half = grid / 2 * spacing + 0.1f;
            return grid > 1 && Math.Abs(dx) <= half && Math.Abs(dz) <= half;
        }
    }
}
