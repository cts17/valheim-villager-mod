using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Floors a villager may be sent to or put down on. A roof can be stood on, so any look straight down that starts
    /// above one finds it first. These looks go through roof pieces to the floor beneath.
    /// </summary>
    internal static class Floors
    {
        private const int Max = 32;
        private static readonly RaycastHit[] s_hits = new RaycastHit[Max];
        private static readonly float[] s_heights = new float[Max];
        private static readonly bool[] s_stand = new bool[Max];

        public static bool IsRoof(Collider c)
        {
            Piece p = c != null ? c.GetComponentInParent<Piece>() : null;
            return p != null && FloorRules.RoofName(Utils.GetPrefabName(p.gameObject));
        }

        /// <summary>Is the first thing under this spot a roof piece?</summary>
        public static bool OnRoof(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 2f, Mover.SolidMask, QueryTriggerInteraction.Ignore) && IsRoof(hit.collider);

        /// <summary>The first surface that isn't a roof, from 'above' over a spot to 'below' under it.</summary>
        public static bool Down(Vector3 p, float above, float below, out RaycastHit hit)
        {
            hit = default;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * above, Vector3.down, s_hits, above + below, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (s_hits[i].distance >= best || IsRoof(s_hits[i].collider)) continue;
                best = s_hits[i].distance;
                hit = s_hits[i];
            }
            return best < float.MaxValue;
        }

        public static bool Room(Vector3 feet) =>
            !Physics.CheckCapsule(feet + Vector3.up * 0.5f, feet + Vector3.up * 1.7f, 0.35f, Mover.SolidMask, QueryTriggerInteraction.Ignore);

        /// <summary>
        /// Where to stand for something that may be high up (a roof or an upper wall): the floor under it, or a step to
        /// the side, nearest the height y. The spot itself when there is none.
        /// </summary>
        public static Vector3 Under(Vector3 p, float y)
        {
            for (int i = -1; i < 8; i++)
            {
                Vector3 at = i < 0 ? p : p + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 1.3f;
                int n = Physics.RaycastNonAlloc(at + Vector3.up * 0.5f, Vector3.down, s_hits, 30f, Mover.SolidMask, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    RaycastHit h = s_hits[k];
                    s_heights[k] = h.point.y;
                    s_stand[k] = h.normal.y >= 0.7f && !IsRoof(h.collider) && Room(h.point) && Wide(h.point) && !FireZones.Inside(h.point, out _);
                }
                int best = FloorRules.Nearest(s_heights, s_stand, n, y);
                if (best >= 0) return s_hits[best].point;
            }
            return p;
        }

        /// <summary>Floor on every side, not the top of a wall or a beam.</summary>
        private static bool Wide(Vector3 feet)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 side = feet + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 0.6f;
                if (!Physics.Raycast(side + Vector3.up * 0.6f, Vector3.down, 1.2f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) return false;
            }
            return true;
        }
    }
}
