using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Using beds, chairs and workstations only from their own side: on their floor and in sight, with no wall, floor
    /// or other piece in between. A piece that can't be reached that way is left alone for 2 minutes. Getting up goes
    /// to a free spot on the same floor, on the near side of any wall, with ground under it.
    /// </summary>
    internal static class Furniture
    {
        /// <summary>How long a piece nobody can get to properly is left alone (seconds).</summary>
        public const float SkipSeconds = 120f;

        /// <summary>Pieces used from where the villager stands: they must be in sight and on its floor.</summary>
        public static bool NeedsSight(Object key) =>
            key is Bed || key is Chair || key is CraftingStation || key is Smelter || key is Fermenter || key is CookingStation;

        /// <summary>Where the villager uses the piece from: a bed's or chair's own point, else the piece itself.</summary>
        public static Vector3 UsePoint(Component piece)
        {
            Transform t = null;
            if (piece is Chair ch) t = ch.m_attachPoint;
            else if (piece is Bed bed) t = bed.m_spawnPoint;
            return t != null ? t.position : piece.transform.position;
        }

        private static readonly RaycastHit[] s_hits = new RaycastHit[32];

        /// <summary>
        /// Nothing but the piece between the villager standing at 'foot' and the point: from eye height to a little
        /// above it, or from chest height to just above it (a table in front of a chair hides only one of them).
        /// </summary>
        public static bool InSight(Vector3 foot, Component piece, Vector3 at)
        {
            if (piece == null) return false;
            return LineClear(foot + Vector3.up * 1.5f, at + Vector3.up * 0.9f, piece)
                || LineClear(foot + Vector3.up * 1.1f, at + Vector3.up * 0.5f, piece);
        }

        private static bool LineClear(Vector3 from, Vector3 to, Component piece)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.3f) return true;
            int n = Physics.RaycastNonAlloc(from, d / len, s_hits, len, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            RaycastHit[] hits = s_hits;
            if (n >= s_hits.Length) { hits = Physics.RaycastAll(from, d / len, len, Mover.SolidMask, QueryTriggerInteraction.Ignore); n = hits.Length; }
            for (int i = 0; i < n; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || PartOf(col, piece)) continue;
                if (col.GetComponentInParent<Character>() != null || col.GetComponentInParent<ItemDrop>() != null) continue;
                return false;
            }
            return true;
        }

        private static bool PartOf(Collider col, Component piece)
        {
            if (col.transform.IsChildOf(piece.transform)) return true;
            ZNetView a = col.GetComponentInParent<ZNetView>();
            return a != null && a == piece.GetComponentInParent<ZNetView>();
        }

        /// <summary>Can it be used from here: close (flat), on its floor and in sight?</summary>
        public static bool UsableFrom(Vector3 foot, Component piece, Vector3 at, float reach) =>
            piece != null && Geo.FlatLen(at - foot) <= reach && Mover.SameFloor(foot, at) && InSight(foot, piece, at);

        /// <summary>
        /// Ground a villager can stand on here: a floor or the terrain within a step of the spot (not the piece itself),
        /// not too steep, on the point's floor, room for a body and the point in sight. The foot, or null.
        /// </summary>
        public static Vector3? StandAt(Component piece, Vector3 at, Vector3 p)
        {
            if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out RaycastHit g, 2.4f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) return null;
            if (g.collider != null && PartOf(g.collider, piece)) return null;            // on the bed or chair itself
            if (Vector3.Angle(g.normal, Vector3.up) > 40f) return null;                   // too steep to stand on
            Vector3 foot = g.point;
            if (at.y - foot.y > 1.2f || foot.y - at.y > 0.8f || !Mover.SameFloor(foot, at)) return null; // off a ledge, or another floor
            if (Physics.CheckCapsule(foot + Vector3.up * 0.55f, foot + Vector3.up * 1.6f, 0.3f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) return null;
            if (FireZones.Inside(foot, out _) || !InSight(foot, piece, at)) return null; // in a fire, or behind a wall
            return foot;
        }

        private static readonly float[] s_rings = { 0.9f, 1.3f, 1.7f };

        /// <summary>The free spot round the point (StandAt) nearest to 'near', or null when there is none.</summary>
        public static Vector3? SpotBy(Component piece, Vector3 at, Vector3 near)
        {
            Vector3? best = null;
            float bd = float.MaxValue;
            foreach (float r in s_rings)
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 30f * Mathf.Deg2Rad;
                    Vector3? foot = StandAt(piece, at, at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
                    if (!foot.HasValue) continue;
                    float d = (foot.Value - near).sqrMagnitude;
                    if (d < bd) { bd = d; best = foot; }
                }
                if (best.HasValue) return best;
            }
            return best;
        }

        // pieces a villager couldn't get to properly: (villager, piece) to the time it may try again
        private static readonly Dictionary<long, float> s_skip = new Dictionary<long, float>();

        private static long Key(Villager v, Component piece) => ((long)v.GetInstanceID() << 32) ^ (uint)piece.GetInstanceID();

        public static void Skip(Villager v, Component piece)
        {
            if (v == null || piece == null) return;
            if (s_skip.Count > 256) s_skip.Clear();
            s_skip[Key(v, piece)] = Time.time + SkipSeconds;
        }

        public static bool Skipped(Villager v, Component piece) =>
            v != null && piece != null && s_skip.TryGetValue(Key(v, piece), out float until) && Time.time < until;

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld() => s_skip.Clear();
    }

    /// <summary>
    /// Walking up to a bed or chair to use it. Close, on its floor and in sight: there. Close but a wall or another piece
    /// in the way: to a free spot beside it (looked for once a trip). No such spot, or no closer for 25 s: blocked, and
    /// the caller leaves the piece alone for a while.
    /// </summary>
    internal sealed class FurnitureWalk
    {
        public enum Step { Walking, There, Blocked }

        private Component m_for;
        private Vector3? m_spot;
        private bool m_looked;
        private float m_best, m_bestAt;

        public Step Reach(Villager v, Component piece, float reach, float dt)
        {
            if (piece == null || !piece) return Blocked();
            if (piece != m_for) { m_for = piece; m_spot = null; m_looked = false; m_best = float.MaxValue; m_bestAt = Time.time; }
            Vector3 me = v.transform.position;
            Vector3 at = Furniture.UsePoint(piece);
            float flat = Geo.FlatLen(at - me);
            float dist = Vector3.Distance(at, me); // not flat: climbing stairs straight under it counts as getting closer
            if (dist < m_best - 0.3f) { m_best = dist; m_bestAt = Time.time; }
            bool floor = Mover.SameFloor(me, at);
            if (flat <= reach && floor && Furniture.InSight(me, piece, at)) { v.StopMoving(); return Step.There; }
            if (m_spot.HasValue && Geo.FlatLen(m_spot.Value - me) <= 0.6f && Mover.SameFloor(me, m_spot.Value))
            {
                if (Furniture.InSight(me, piece, at)) { v.StopMoving(); return Step.There; }
                return Blocked(); // the spot was in sight when picked: something stands there now
            }
            // close and on its floor but out of sight (a wall, or its back to us), or no closer for a while: a spot beside it.
            if (!m_looked && ((flat <= reach + 0.5f && floor) || (Time.time - m_bestAt > 6f && flat < 4f)))
            {
                m_looked = true;
                m_bestAt = Time.time;
                m_spot = Furniture.SpotBy(piece, at, me);
                if (!m_spot.HasValue) return Blocked();
            }
            if (Time.time - m_bestAt > 25f) return Blocked();
            if (m_spot.HasValue) v.MoveTo(m_spot.Value, 0.4f, dt);
            else v.MoveTo(at, Mathf.Max(0.5f, reach * 0.8f), dt);
            return Step.Walking;
        }

        // the next trip to this piece (after its wait) starts afresh
        private Step Blocked() { m_for = null; return Step.Blocked; }
    }
}
