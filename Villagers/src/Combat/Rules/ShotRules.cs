using System;
using System.Collections.Generic;
using System.Globalization;

namespace Villagers
{
    /// <summary>
    /// A bow shot's numbers: how long the draw takes, how far to draw, how high to aim, which arrows come back. No game in
    /// here, so the tests can run it.
    /// </summary>
    internal static class ShotRules
    {
        /// <summary>Seconds to a full draw, as the game works it out for a player: a fifth of the bow's own time at full skill.</summary>
        public static float DrawSeconds(float bowSeconds, float skill)
        {
            float s = Math.Min(1f, Math.Max(0f, skill));
            return Math.Max(0.01f, bowSeconds * (1f - 0.8f * s));
        }

        /// <summary>
        /// How far to draw before letting go. In full, so no arrow is spent on part of its damage, but for an enemy that gets
        /// here before the draw is done, or one that's near while breath is low: then the least draw.
        /// 'closing' is how fast it comes, in metres a second; 'left' the seconds the draw still needs.
        /// </summary>
        public static float ReleaseAt(float dist, float fullRange, float closing, float left, bool lowBreath, float least)
        {
            if (lowBreath && dist < fullRange) return least;
            if (dist < 8f && closing > 1f && (dist - 2f) / closing < left) return least;
            return 1f;
        }

        /// <summary>
        /// How far above the bow to aim, at 'x' metres off, to hit something 'y' metres higher than the bow; 'seconds' is how
        /// long the arrow flies. Out of reach: 45 degrees up.
        /// </summary>
        public static float AimRise(float x, float y, float speed, float gravity, out float seconds)
        {
            if (x < 0.5f || gravity <= 0.01f || speed < 1f)
            {
                seconds = (float)Math.Sqrt(x * x + y * y) / Math.Max(1f, speed);
                return y;
            }
            double v2 = (double)speed * speed, g = gravity;
            double root = v2 * v2 - g * (g * x * x + 2.0 * y * v2);
            double tan = root >= 0.0 ? (v2 - Math.Sqrt(root)) / (g * x) : 1.0; // the lower of the two ways up
            seconds = (float)(x * Math.Sqrt(1.0 + tan * tan) / speed);
            return (float)(x * tan);
        }

        /// <summary>What comes back of an arrow that hit: how often, and as which item.</summary>
        internal struct Return { public float Chance; public string Item; }

        /// <summary>Reads "ArrowIron=0.7;ArrowPoison=0.7>ArrowObsidian": the ammo, its chance, and what it comes back as.</summary>
        public static Dictionary<string, Return> ReadReturns(string text)
        {
            var list = new Dictionary<string, Return>();
            foreach (string part in (text ?? "").Split(';'))
            {
                string[] two = part.Split('=');
                if (two.Length != 2) continue;
                string ammo = two[0].Trim(), chance = two[1], item = ammo;
                int to = chance.IndexOf('>');
                if (to >= 0) { item = chance.Substring(to + 1).Trim(); chance = chance.Substring(0, to); }
                if (ammo.Length == 0 || item.Length == 0) continue;
                if (!float.TryParse(chance.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float c)) continue;
                list[ammo] = new Return { Chance = Math.Min(1f, Math.Max(0f, c)), Item = item };
            }
            return list;
        }
    }
}
