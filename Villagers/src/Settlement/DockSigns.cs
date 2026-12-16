using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A Dock is a building you build yourself (floors out over the water) with a building sign set to Dock. Within
    /// the sign's reach, the dock's edges are the places with a floor of yours underfoot, deep water beneath and open water
    /// beside: fishers fish from them, and miners board a karve or longship moored there for the work camp.
    /// </summary>
    internal static class DockSigns
    {
        private class Edges
        {
            public int Seen = -1; // the sign's Changes and reach at the last look
            public readonly List<FishSpots.Spot> Spots = new List<FishSpots.Spot>();
            public Look Pending;  // 0.109.1: a look over the dock under way (the old spots are used meanwhile)
        }

        /// <summary>0.109.1: one look over a dock, done a few points at a time within DockMsPerFrame of each frame.</summary>
        private class Look
        {
            public Vector3 Center;
            public float Water;
            public List<Vector3> Points;
            public int Next;
            public readonly List<KeyValuePair<Vector3, Vector3>> Found = new List<KeyValuePair<Vector3, Vector3>>(); // stand, water
        }

        private const double DockMsPerFrame = 1.0;
        private static int s_frame = -1;
        private static double s_usedMs;

        private static readonly Dictionary<RoleSign, Edges> s_edges = new Dictionary<RoleSign, Edges>();
        private static int s_mask;
        private const int MaxSpots = 6;

        /// <summary>The Dock signs of the settlement around this centre.</summary>
        public static IEnumerable<RoleSign> In(Vector3 center, float radius) =>
            RoleSign.All.Where(s => s && s.IsValid && s.CurrentRole == RoleSign.Role.Dock && Vector3.Distance(s.transform.position, center) <= radius + 5f);

        /// <summary>The dock's edges, nearest the sign first (looked for again only once something was built or removed there).</summary>
        public static List<FishSpots.Spot> Spots(RoleSign sign)
        {
            if (!s_edges.TryGetValue(sign, out Edges e)) { e = new Edges(); s_edges[sign] = e; }
            int now = sign.Changes * 4 + sign.ReachLevel;
            if (now != e.Seen)
            {
                e.Seen = now;
                // 0.109.1: start a new look (a newer change restarts it); the spots found last time stay in use until it's done.
                e.Pending = ZoneSystem.instance != null ? Begin(sign) : null;
            }
            if (e.Pending != null)
            {
                try
                {
                    if (Step(e.Pending))
                    {
                        foreach (FishSpots.Spot old in e.Spots) if (old.Key) Object.Destroy(old.Key);
                        e.Spots.Clear();
                        Finish(e.Pending, e.Spots);
                        e.Pending = null;
                    }
                }
                catch (System.Exception ex)
                {
                    VLog.Once("dock-edges", "Villagers: couldn't look over a dock: " + ex.Message);
                    e.Pending = null;
                }
            }
            return e.Spots;
        }

        /// <summary>0.109.1: a look over this dock is still under way and nothing was found before it.</summary>
        public static bool Looking(RoleSign sign) =>
            sign != null && s_edges.TryGetValue(sign, out Edges e) && e.Pending != null && e.Spots.Count == 0;

        /// <summary>Where miners leave from and come ashore at: the dock's edge nearest the sign, or the sign.</summary>
        public static Vector3 Point(RoleSign sign)
        {
            List<FishSpots.Spot> spots = Spots(sign);
            return spots.Count > 0 ? spots[0].Stand : sign.transform.position;
        }

        private static readonly RaycastHit[] s_hits = new RaycastHit[32];
        private static readonly Dictionary<int, bool> s_isPiece = new Dictionary<int, bool>(); // 0.109.1: per collider, once

        private static bool IsPiece(Collider c)
        {
            int id = c.GetInstanceID();
            if (s_isPiece.TryGetValue(id, out bool piece)) return piece;
            piece = c.GetComponentInParent<Piece>() != null;
            if (s_isPiece.Count > 50000) s_isPiece.Clear();
            s_isPiece[id] = piece;
            return piece;
        }

        private static bool FloorAt(Vector3 xz, float water, out Vector3 top)
        {
            top = xz;
            if (s_mask == 0) s_mask = LayerMask.GetMask("piece", "piece_nonsolid", "Default", "static_solid");
            // The lowest floor above the water (a roof over the dock isn't where anyone stands).
            bool any = false;
            int n = Physics.RaycastNonAlloc(new Vector3(xz.x, water + 8f, xz.z), Vector3.down, s_hits, 9f, s_mask); // 0.109.1: no array each time
            for (int k = 0; k < n; k++)
            {
                RaycastHit hit = s_hits[k];
                if (hit.point.y < water + 0.1f || !IsPiece(hit.collider)) continue;
                if (!any || hit.point.y < top.y) { top = hit.point; any = true; }
            }
            return any;
        }

        private static bool FloorAround(Vector3 p, float water, float y)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                Vector3 q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.6f;
                if (!FloorAt(q, water, out Vector3 t) || Mathf.Abs(t.y - y) > 0.3f) return false;
            }
            return true;
        }

        private static bool Deep(Vector3 p, float water) =>
            ZoneSystem.instance.GetGroundHeight(p, out float h) && h < water - 0.8f;

        private static Look Begin(RoleSign sign)
        {
            Vector3 c = sign.transform.position;
            float r = sign.Reach;
            // 0.95.0: over the dock's own footprint where the sign is on it, else a circle round the sign.
            List<Vector3> grid = sign.FootprintPoints();
            if (grid.Count == 0)
                for (float x = -r; x <= r; x += 1f)
                    for (float z = -r; z <= r; z += 1f)
                        if (x * x + z * z <= r * r) grid.Add(c + new Vector3(x, 0f, z));
            // 0.95.0: half-metre steps, and only where there's floor all round (0.6 m each way at the same height), so a
            // fisher standing there isn't on the very edge and doesn't step off it.
            var fine = new List<Vector3>(grid.Count * 4);
            foreach (Vector3 g in grid)
                for (int dx = 0; dx < 2; dx++)
                    for (int dz = 0; dz < 2; dz++)
                        fine.Add(new Vector3(Mathf.Floor(g.x) + 0.25f + dx * 0.5f, g.y, Mathf.Floor(g.z) + 0.25f + dz * 0.5f));
            return new Look { Center = c, Water = ZoneSystem.instance.m_waterLevel, Points = fine };
        }

        /// <summary>Looks at points until this frame's share is used (shared by every dock). True once every point was seen.</summary>
        private static bool Step(Look l)
        {
            if (ZoneSystem.instance == null) return false;
            if (Time.frameCount != s_frame) { s_frame = Time.frameCount; s_usedMs = 0.0; }
            if (s_usedMs >= DockMsPerFrame) return false;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            double freq = System.Diagnostics.Stopwatch.Frequency;
            float water = l.Water;
            while (l.Next < l.Points.Count)
            {
                Vector3 p = l.Points[l.Next++];
                if (Deep(p, water) && FloorAt(p, water, out Vector3 top) && FloorAround(p, water, top.y))
                {
                    // Open water beside it: no floor 2 m out, and deep.
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        Vector3 w = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2f;
                        if (!Deep(w, water) || FloorAt(w, water, out _)) continue;
                        l.Found.Add(new KeyValuePair<Vector3, Vector3>(top, new Vector3(w.x, water, w.z) + (w - p).normalized * 2f));
                        break;
                    }
                }
                if ((l.Next & 7) == 0 && s_usedMs + (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / freq >= DockMsPerFrame) break;
            }
            s_usedMs += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / freq;
            return l.Next >= l.Points.Count;
        }

        private static void Finish(Look l, List<FishSpots.Spot> into)
        {
            Vector3 c = l.Center;
            foreach (KeyValuePair<Vector3, Vector3> f in l.Found.OrderBy(f => Vector3.Distance(f.Key, c)))
            {
                if (into.Any(s => Vector3.Distance(s.Stand, f.Key) < 2.5f)) continue;
                string biome = WorldGenerator.instance != null ? TraderConfig.NormBiome(WorldGenerator.instance.GetBiome(f.Value).ToString()) : "meadows";
                var go = new GameObject("vlg_dockspot");
                go.transform.position = f.Key;
                into.Add(new FishSpots.Spot { Stand = f.Key, Water = f.Value, Biome = biome, Key = go });
                if (into.Count >= MaxSpots) break;
            }
        }

        /// <summary>Leaving a world.</summary>
        public static void ResetWorld()
        {
            foreach (Edges e in s_edges.Values) foreach (FishSpots.Spot s in e.Spots) if (s.Key) Object.Destroy(s.Key);
            s_edges.Clear();
            s_isPiece.Clear();
        }
    }
}
