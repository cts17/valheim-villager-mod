// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;

namespace Villagers
{
    /// <summary>Directions as the panels write them: N, NE, E and so on.</summary>
    internal static class CompassWords
    {
        private static readonly string[] s_points = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        /// <summary>The way from here to something this far east (x) and north (z).</summary>
        public static string Point(float x, float z)
        {
            double a = Math.Atan2(x, z) * 180.0 / Math.PI;
            if (a < 0.0) a += 360.0;
            return s_points[(int)Math.Floor(a / 45.0 + 0.5) % 8];
        }

        /// <summary>"389 m NW": how far as well as which way.</summary>
        public static string Way(float x, float z) => $"{Math.Round(Math.Sqrt((double)x * x + (double)z * z)):0} m {Point(x, z)}";
    }
}
