// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>
    /// A cart's way over land. The planner is the ships' one (SeaRouteRules): it gets a map where the ground a cart can take
    /// counts as deep water, and what it can't (the sea, cliffs) as dry land, so a cart keeps off both where there's room.
    /// </summary>
    internal static class RoadRules
    {
        public const float Wade = 0.6f;    // metres of water a cart goes through
        public const float Steep = 8f;     // metres up or down from one square of the map to the next
        public const float Stage = 25f;    // they walk from one spot on the way to another, this far apart

        /// <summary>The planner's map of the ground: 255 where a cart can go, else 0.</summary>
        public static byte[] Ground(int size, Func<int, float> height, float water)
        {
            var d = new byte[size * size];
            var h = new float[size * size];
            for (int i = 0; i < h.Length; i++) h[i] = height(i);
            for (int z = 0, i = 0; z < size; z++)
                for (int x = 0; x < size; x++, i++)
                {
                    if (h[i] < water - Wade) continue;
                    if (x > 0 && TooSteep(h[i], h[i - 1], water)) continue;
                    if (x < size - 1 && TooSteep(h[i], h[i + 1], water)) continue;
                    if (z > 0 && TooSteep(h[i], h[i - size], water)) continue;
                    if (z < size - 1 && TooSteep(h[i], h[i + size], water)) continue;
                    d[i] = 255;
                }
            return d;
        }

        // a shore drops off under the water: only what's above it counts
        private static bool TooSteep(float a, float b, float water) => Math.Abs(Math.Max(a, water) - Math.Max(b, water)) > Steep;

        /// <summary>A way that ends short of the camp goes on to it, up to a few steps before its fire.</summary>
        public static void Finish(List<SeaPoint> way, SeaPoint camp, float before)
        {
            SeaPoint last = way[way.Count - 1];
            float d = last.To(camp);
            if (d <= before + 1f) return;
            float t = (d - before) / d;
            way.Add(new SeaPoint(last.X + (camp.X - last.X) * t, last.Z + (camp.Z - last.Z) * t));
        }

        /// <summary>The next spot to walk to: kept until they're nearly there, so the way to it isn't looked for again at every step.</summary>
        public static float Next(float along, float now, float length) =>
            now - along > 6f && now - along <= Stage * 1.5f ? now : Math.Min(length, along + Stage);
    }
}
