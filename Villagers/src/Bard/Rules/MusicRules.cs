using System;

namespace Villagers
{
    /// <summary>How loud a Bard is from here. No game in here, so the tests can run it.</summary>
    internal static class MusicRules
    {
        public const float ShortestFade = 20f; // near the edge of a small settlement it still dies away, never cuts off

        /// <summary>
        /// 1 as far as the music carries in full, then slowly down to nothing at the edge of the settlement.
        /// 'away' is how far the listener is from the Bard, 'toEdge' how far inside the settlement's edge (negative outside).
        /// </summary>
        public static float Loudness(float away, float carries, float toEdge)
        {
            float past = away - carries;
            if (past <= 0f) return 1f;
            float quick = 1f - past / ShortestFade;
            float slow = toEdge > 0f ? toEdge / (toEdge + past) : 0f;
            return Math.Max(0f, Math.Max(quick, slow));
        }
    }
}
