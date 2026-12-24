// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;

namespace Villagers
{
    /// <summary>When a villager stops for a player who walks up to them, and for how long (Approach does the rest).</summary>
    internal static class ApproachRules
    {
        /// <summary>Someone who stays about isn't a new arrival until they've been this much further off than the stopping distance.</summary>
        public const float Slack = 2f, FarSlack = 10f;
        /// <summary>Walking up to the same villager counts again after this long, also without having gone away.</summary>
        public const float Again = 15f;
        /// <summary>Hired villagers get this long between two stops, however many players are about.</summary>
        public const float Gap = 5f;

        /// <summary>What one villager remembers of one player.</summary>
        public class Met
        {
            public bool Inside;              // within the wide distance, and stopped for
            public bool Served;              // walked up already
            public float ServedAt = -1000f;
        }

        /// <summary>Moving, and towards them: toward is the cosine of the angle between the player's way and the villager.</summary>
        public static bool Comes(float speed, float toward) => speed > 0.5f && toward > 0.5f;

        /// <summary>
        /// A wanderer, from far off: once as you come within range, whichever way you're heading, and again only after you've been
        /// well outside it. can: free to stop now; if not, it still counts as your arrival when they are.
        /// </summary>
        public static bool Arrives(Met m, float away, float range, bool can)
        {
            if (away > range + FarSlack) m.Inside = false;
            if (m.Inside || !can || away > range) return false;
            m.Inside = true;
            return true;
        }

        /// <summary>
        /// Close by: when you walk up to them, never for someone standing or working near them, and not over and over: only
        /// after you've been away, or Again seconds later.
        /// </summary>
        public static bool WalksUp(Met m, float away, float range, bool comes, bool can, float now)
        {
            if (away > range + Slack) m.Served = false;
            if (!can || !comes || away > range) return false;
            if (m.Served && now - m.ServedAt < Again) return false;
            m.Served = true;
            m.ServedAt = now;
            return true;
        }

        /// <summary>Looked at, they stay a little longer, but no longer than 'most' after they stopped. Never sooner than 'until'.</summary>
        public static float Stay(float until, float stoppedAt, float most, float now, float more) =>
            Math.Max(until, Math.Min(now + more, stoppedAt + most));
    }
}
