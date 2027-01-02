using System;

namespace Villagers
{
    /// <summary>A player building along with their hammer: which missing piece they look at, and whether one they placed themselves is the one the plan has there.</summary>
    internal static class PlanAim
    {
        /// <summary>
        /// How far along a line its first touch of a box is, or -1 when it misses or starts inside. All in the box's own directions:
        /// where the line starts, which way it goes, the box's middle and half its size, each as x, y, z.
        /// </summary>
        public static float Hit(float[] from, float[] dir, float[] mid, float[] half)
        {
            float a = float.MinValue, b = float.MaxValue;
            for (int k = 0; k < 3; k++)
            {
                float d = mid[k] - from[k], h = Math.Max(half[k], 0.05f); // a thin one can still be looked at
                if (Math.Abs(dir[k]) < 1e-6f) { if (Math.Abs(d) > h) return -1f; continue; }
                float t1 = (d - h) / dir[k], t2 = (d + h) / dir[k];
                a = Math.Max(a, Math.Min(t1, t2));
                b = Math.Min(b, Math.Max(t1, t2));
            }
            return a > b || a < 0f ? -1f : a;
        }

        private static readonly int[] s_one = { 0 }, s_half = { 0, 180 }, s_quarter = { 0, 90, 180, 270 };

        /// <summary>The ways a piece can be turned and still be the same to look at, in degrees.</summary>
        public static int[] Turns(string prefab)
        {
            bool Has(string s) => prefab.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0;
            if (Has("roof") || Has("stair") || Has("26") || Has("45") || Has("arch") || Has("window") || Has("triangle")) return s_one;
            if (Has("floor") || Has("pole")) return s_quarter;
            return Has("wall") || Has("beam") ? s_half : s_one;
        }
    }
}
