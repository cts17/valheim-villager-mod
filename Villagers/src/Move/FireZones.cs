using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Keeps villagers' routes clear of fire.
    ///
    /// Campfires, hearths, bonfires and other burning pieces that hurt are kept a little distance from every route,
    /// and a goal inside their flames moves to the edge. Torches, sconces and braziers don't count (they don't hurt),
    /// so a doorway with a wall torch stays open.
    ///
    /// Our own code, written from the idea in Fire's Companions (Fires Unified Core, MIT, (c) 2025 fire-VA).
    /// Its source wasn't reachable when this was written, so nothing is copied from it.
    /// </summary>
    internal static class FireZones
    {
        public struct Fire
        {
            public Vector3 Pos;
            public float Radius;     // the whole fire piece (routes keep FireMargin from this)
            public Vector3 FlamePos; // where it actually burns (the game's damage area)
            public float Flame;
        }

        private class Cell
        {
            public float Time;
            public int Build = -1;                                   // BuildWatch.Version when the fireplaces were listed
            public List<Fireplace> Places = new List<Fireplace>();   // the fireplaces in the cell (listed again only after building)
            public List<Fire> Fires = new List<Fire>();              // the ones burning (checked every 5 s)
        }

        private static readonly Dictionary<Vector2Int, Cell> s_cells = new Dictionary<Vector2Int, Cell>();
        private static readonly List<Piece> s_pieces = new List<Piece>();

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_cells.Clear();
            s_pieces.Clear();
        }

        private const float CellSize = 32f;
        private const float Refresh = 5f;

        /// <summary>Extra distance kept from a fire's edge.</summary>
        private static float Margin => Mathf.Max(0f, VillagerConfig.FireMargin.Value);

        /// <summary>Fires within about 32 m of a point. Cached per 32 m cell for 5 seconds.</summary>
        public static List<Fire> Near(Vector3 pos)
        {
            var key = new Vector2Int(Mathf.FloorToInt(pos.x / CellSize), Mathf.FloorToInt(pos.z / CellSize));
            if (s_cells.TryGetValue(key, out Cell c) && Time.time - c.Time < Refresh) return c.Fires;
            if (c == null) s_cells[key] = c = new Cell();
            c.Time = Time.time;
            c.Fires.Clear();

            if (c.Build != BuildWatch.Version)
            {
                c.Build = BuildWatch.Version;
                c.Places.Clear();
                Vector3 center = new Vector3((key.x + 0.5f) * CellSize, pos.y, (key.y + 0.5f) * CellSize);
                s_pieces.Clear();
                Piece.GetAllPiecesInRadius(center, CellSize, s_pieces);
                foreach (Piece p in s_pieces)
                {
                    Fireplace fp = p ? p.GetComponent<Fireplace>() : null;
                    if (fp != null) c.Places.Add(fp);
                }
            }
            foreach (Fireplace fp in c.Places)
                if (fp && Hurts(fp))
                {
                    float r = RadiusOf(fp.GetComponent<Piece>());
                    Vector3 at = fp.transform.position;
                    float flame = FlameOf(fp, ref at, r);
                    c.Fires.Add(new Fire { Pos = fp.transform.position, Radius = r, FlamePos = at, Flame = flame });
                }
            return c.Fires;
        }

        /// <summary>A fireplace hurts when it's burning and has a damage area. Torches and braziers have none.</summary>
        private static bool Hurts(Fireplace fp)
        {
            if (!fp.IsBurning()) return false;
            string n = Utils.GetPrefabName(fp.gameObject).ToLowerInvariant();
            if (n.Contains("torch") || n.Contains("sconce") || n.Contains("brazier") || n.Contains("lantern") || n.Contains("candle"))
                return false;
            return fp.GetComponentInChildren<Aoe>(true) != null || n.Contains("fire") || n.Contains("hearth");
        }

        private static float RadiusOf(Piece p)
        {
            float r = 1f;
            foreach (Collider col in p.GetComponentsInChildren<Collider>())
            {
                if (col.isTrigger) continue;
                Vector3 e = col.bounds.extents;
                r = Mathf.Max(r, Mathf.Max(e.x, e.z));
            }
            return Mathf.Min(r, 4f);
        }

        /// <summary>The size of the fire's own damage area (its Aoe), or most of the piece when it has none.</summary>
        private static float FlameOf(Fireplace fp, ref Vector3 at, float pieceRadius)
        {
            float best = 0f;
            foreach (Aoe a in fp.GetComponentsInChildren<Aoe>(true))
            {
                float r = 0f;
                if (a.m_useCollider != null) { Vector3 e = a.m_useCollider.bounds.extents; r = Mathf.Max(e.x, e.z); at = a.m_useCollider.bounds.center; }
                else if (a.m_radius > 0f) { r = a.m_radius; at = a.transform.position; }
                else
                    foreach (Collider col in a.GetComponents<Collider>())
                    {
                        Vector3 e = col.bounds.extents;
                        if (Mathf.Max(e.x, e.z) > r) { r = Mathf.Max(e.x, e.z); at = col.bounds.center; }
                    }
                best = Mathf.Max(best, r);
            }
            return best > 0.05f ? Mathf.Min(best, pieceRadius) : pieceRadius * 0.6f;
        }

        /// <summary>True when a point is in the flames themselves (the game's damage area), not just near the fire.</summary>
        public static bool InFlames(Vector3 pos, float extra = 0f)
        {
            foreach (Fire f in Near(pos))
                if (Geo.FlatLen(pos - f.FlamePos) < f.Flame + extra && Mathf.Abs(pos.y - f.FlamePos.y) < 2f) return true;
            return false;
        }

        /// <summary>True when a point is inside a fire's danger area (with margin).</summary>
        public static bool Inside(Vector3 pos, out Fire fire, float extra = 0f)
        {
            foreach (Fire f in Near(pos))
            {
                if (Geo.FlatLen(pos - f.Pos) < f.Radius + Margin + extra && Mathf.Abs(pos.y - f.Pos.y) < 2.5f)
                {
                    fire = f;
                    return true;
                }
            }
            fire = default;
            return false;
        }

        /// <summary>A goal inside the flames moves to the edge, on the side the villager comes from.</summary>
        public static Vector3 SafeGoal(Vector3 goal, Vector3 from)
        {
            if (!Inside(goal, out Fire f)) return goal;
            Vector3 away = goal - f.Pos;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) { away = from - f.Pos; away.y = 0f; }
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            Vector3 g = f.Pos + away.normalized * (f.Radius + Margin + 0.2f);
            g.y = goal.y;
            return g;
        }

        /// <summary>Path corners that fall in a fire are pushed out to its edge.</summary>
        public static void PushOut(List<Vector3> path, Vector3 from)
        {
            for (int i = 0; i < path.Count; i++) path[i] = SafeGoal(path[i], i > 0 ? path[i - 1] : from);
        }

        /// <summary>
        /// Turns a walking direction away from any fire the next 2.5 m would pass through,
        /// toward the side of the fire the villager is already on.
        /// </summary>
        public static Vector3 Deflect(Vector3 pos, Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return dir;
            Vector3 d = dir.normalized;
            foreach (Fire f in Near(pos))
            {
                Vector3 to = f.Pos - pos;
                to.y = 0f;
                float along = Vector3.Dot(to, d);
                if (along < 0f || along > 2.5f + f.Radius) continue;
                float side = Geo.FlatLen(to - d * along);
                float keep = f.Radius + Margin;
                if (side >= keep) continue;
                // Pass on whichever side we're already leaning toward.
                float cross = d.x * to.z - d.z * to.x;
                float turn = cross > 0f ? 55f : -55f; // fire on the left: turn right, and the other way round
                return Quaternion.Euler(0f, turn, 0f) * d;
            }
            return d;
        }

    }
}
