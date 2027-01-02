using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>Which way a building faces: in the same steps as the hammer's, in line with what stands near it.</summary>
    internal static class PlanTurn
    {
        /// <summary>The hammer's own step. A mod may set another.</summary>
        public const float GameStep = 22.5f;
        private const int Few = 4; // fewer pieces than this say nothing about how someone builds

        private static float Mod(float a, float n) { a %= n; return a < 0f ? a + n : a; }

        /// <summary>
        /// How far what stands near is turned away from the hammer's steps, from minus half a step to half a step. near: each
        /// piece's angle and how far off it is. Most of them decide, the near ones more. 0 with nothing much there.
        /// </summary>
        public static float Offset(IEnumerable<KeyValuePair<float, float>> near, float step)
        {
            var votes = new Dictionary<int, float>(); // by half degrees, as the game saves them
            int n = 0, steps = Math.Max(1, (int)Math.Round(step * 2f));
            foreach (KeyValuePair<float, float> p in near)
            {
                int k = (int)Mod((float)Math.Round(Mod(p.Key, step) * 2f), steps);
                votes.TryGetValue(k, out float had);
                votes[k] = had + 1f / (3f + Math.Max(0f, p.Value));
                n++;
            }
            if (n < Few) return 0f;
            int best = 0;
            float most = 0f;
            foreach (KeyValuePair<int, float> v in votes) if (v.Value > most || (v.Value == most && v.Key < best)) { most = v.Value; best = v.Key; }
            float off = best / 2f;
            return off > step / 2f ? off - step : off;
        }

        /// <summary>The step nearest to the way someone looks.</summary>
        public static int Nearest(float yaw, float step) => (int)Math.Round(yaw / step);

        /// <summary>The angle, 0 up to 360, to the half degree: the game saves no finer, and a house may not shift when it's loaded again.</summary>
        public static float Yaw(int steps, float step, float offset, float fine) => Mod((float)Math.Round((steps * step + offset + fine) * 2f) / 2f, 360f);
    }
}
