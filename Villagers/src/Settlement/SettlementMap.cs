using System;
using System.Collections.Generic;
using System.Threading;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.46.0: the settlement's own map of where a villager can stand and walk, floor by floor.
    ///
    /// The game's walking map (navmesh) often misses second floors: stairs too narrow for it, floors it never joined up.
    /// So each settlement samples its own area on a 1 m grid: every surface a villager could stand on (ground, floors,
    /// stair treads, ramps), with room for their head, links between neighbouring spots they can step between (a gentle rise
    /// on stairs or a ramp, no ledge, no wall; closed doors count as open), and the ladders and doors it found.
    /// When the game's walking map finds no way, or a way that ends on another floor, the mover asks this map instead.
    ///
    /// Built only when a villager first asks, spread over frames (0.65.0: MapMsPerFrame of each frame), and built again in the background when
    /// pieces are added or removed (the old map is used until the new one is ready). Each game keeps its own; nothing is
    /// saved or sent. Our own code.
    /// </summary>
    internal class SettlementMap
    {
        // 0.100.7: the grid is MapCellSize (0.33 m by default; 1 m before), read once per game session.
        private static float s_cell = -1f;
        private static float Cell => s_cell > 0f ? s_cell : (s_cell = Mathf.Clamp(VillagerConfig.MapCellSize.Value, 0.2f, 1f));
        // Between neighbouring spots, only on a slope (stairs, ramps): about as much as the spots are apart (45 degrees),
        // and never less than a tread's height on a fine grid.
        private static float MaxRise => Mathf.Max(0.6f, 1.05f * Cell);
        private const float Step = 0.45f;      // a rise this small needs no slope under it
        private const float BodyRadius = 0.35f; // 0.100.7: room around a spot to stand in (0.25 before, on the 1 m grid)
        /// <summary>0.100.7: how many squares make this many metres.</summary>
        private static int Squares(float metres) => Mathf.Max(1, Mathf.CeilToInt(metres / Cell));

        internal struct Spot
        {
            public int X, Z;
            public float Y;
            public bool Piece;
            public bool Path; // 0.92.0: paved ground or an outdoor floor
        }

        internal class Data
        {
            public readonly List<Spot> Spots = new List<Spot>();
            public readonly Dictionary<long, List<int>> ByColumn = new Dictionary<long, List<int>>();
            public List<int>[] Links;
            public readonly List<KeyValuePair<Vector3, Vector3>> Ladders = new List<KeyValuePair<Vector3, Vector3>>();
            public readonly List<Component> LadderParts = new List<Component>();
            public readonly Dictionary<long, int> LadderLink = new Dictionary<long, int>(); // 0.47.0: spot pair -> ladder
            public int StairLinks, DoorLinks, Floors, LadderLinks, DropLinks;
            public int PathSpots;       // 0.92.0
            public int PaintVersion;    // PathGround.PaintVersion when the ground's paths were last read
            public int[] Part;          // 0.100.7: which joined-up part of the map each spot is in (ways either way)
        }

        private readonly Settlement S;
        private Data m_ready;      // the map in use
        private Data m_build;      // the one being built
        private int m_half;
        private float m_top, m_bottom;
        private int m_next;
        private bool m_linking;
        private bool m_stale = true;
        private float m_nextBuild;
        private float m_buildStart;

        public int Builds { get; private set; }
        /// <summary>0.96.2: maps finished on this PC, and how long the last one took (for villager_perf).</summary>
        public static int AllBuilds;
        public static float LastAnySeconds;
        public int Routes, Misses;
        /// <summary>0.95.0: the last Route was turned away for this frame's share of searches, not for having no way.</summary>
        public bool LastBusy { get; private set; }
        public float LastBuildSeconds { get; private set; }
        public bool Ready => m_ready != null;
        public bool Building => m_build != null;

        private static readonly List<SettlementMap> s_building = new List<SettlementMap>();
        private static int s_frame = -1, s_routesThisFrame;

        public SettlementMap(Settlement s) { S = s; }

        /// <summary>0.17.1 pattern: leaving a world.</summary>
        internal static void ResetWorld()
        {
            s_building.Clear(); s_kindOf.Clear(); s_cell = -1f;
            s_epoch++; // 0.100.8: searches asked in the old world are dropped
            lock (s_queue) s_queue.Clear();
        }

        /// <summary>The map of the settlement at this home, or null when maps are off. Starts a build if needed.</summary>
        public static SettlementMap For(Vector3 center, float radius)
        {
            if (!VillagerConfig.SettlementMap.Value) return null;
            SettlementMap m = Settlement.For(center, radius).Map;
            m.Asked();
            return m;
        }

        /// <summary>0.92.0: the map is built and has paths (paved ground or outdoor floors) to prefer.</summary>
        public bool HasPaths
        {
            get
            {
                RefreshPaths();
                return m_ready != null && m_ready.PathSpots > 0;
            }
        }

        private float m_pathsAt;

        /// <summary>0.92.0: the ground was painted (or dug) since: read which ground spots are paved again, every few seconds at most.</summary>
        private void RefreshPaths()
        {
            Data d = m_ready;
            if (d == null || d.PaintVersion == PathGround.PaintVersion || Time.time < m_pathsAt) return;
            if (!s_lock.TryEnterWriteLock(0)) return; // 0.100.8: a search is reading the map: next time
            try { RefreshPathsLocked(d); }
            finally { s_lock.ExitWriteLock(); }
        }

        private void RefreshPathsLocked(Data d)
        {
            m_pathsAt = Time.time + 3f;
            int since = d.PaintVersion;
            d.PaintVersion = PathGround.PaintVersion;
            if (!PathGround.ChangedNear(S.Center, S.Radius, since)) return; // 0.95.0: ground elsewhere
            long t0 = PerfMeter.Begin();
            int count = 0;
            Heightmap hm = null;
            for (int i = 0; i < d.Spots.Count; i++)
            {
                Spot s = d.Spots[i];
                if (!s.Piece)
                {
                    Vector3 p = Pos(s);
                    if (hm == null || !hm.IsPointInside(p)) hm = Heightmap.FindHeightmap(p);
                    bool path = false;
                    if (hm != null)
                        try { Color c = hm.GetPaintMask(p); path = c.b > 0.5f && c.r < 0.5f; } catch { }
                    if (path != s.Path) { s.Path = path; d.Spots[i] = s; }
                }
                if (s.Path) count++;
            }
            d.PathSpots = count;
            PerfMeter.End(PerfMeter.Slot.PathPaint, t0);
        }

        /// <summary>
        /// 0.95.0: a well-joined spot (three or more ways on) near this point on the map, outdoors ground first: for guards'
        /// patrol points. Looks outward square by square up to 'search' metres. False with no map or nothing near.
        /// </summary>
        public bool WalkableNear(Vector3 p, int search, out Vector3 at)
        {
            at = p;
            Data d = m_ready;
            if (d == null || d.Links == null) return false;
            int cx = Mathf.RoundToInt((p.x - S.Center.x) / Cell), cz = Mathf.RoundToInt((p.z - S.Center.z) / Cell);
            int squares = Squares(search); // 0.100.7: search is in metres
            for (int r = 0; r <= squares; r++)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int dx = -r; dx <= r; dx++)
                    for (int dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                        if (!d.ByColumn.TryGetValue(ColumnKey(cx + dx, cz + dz), out List<int> col)) continue;
                        foreach (int i in col)
                        {
                            if (d.Links[i].Count < 3) continue;
                            float score = (dx * dx + dz * dz) * Cell * Cell + (d.Spots[i].Piece ? 50f : 0f);
                            if (score < bestD) { bestD = score; best = i; }
                        }
                    }
                if (best >= 0) { at = Pos(d.Spots[best]); return true; }
            }
            return false;
        }

        /// <summary>How many times this map has been built (a new one means new patrol points).</summary>
        public int Version => Builds;

        /// <summary>Pieces were added or removed: build again when next asked (the old map stays in use meanwhile).</summary>
        public void MarkStale() => m_stale = true;

        // ---------- 0.97.0: mending the map where something was built ----------

        private readonly List<Bounds> m_changes = new List<Bounds>();
        private float m_patchAt;
        public int Patches { get; private set; }
        public static int AllPatches;
        private const int MaxPatchColumns = 4000; // more changed than this at once: build the whole map again

        /// <summary>
        /// 0.97.0: a piece was built, taken down or moved within these bounds: the map is mended there (soon, a few changes
        /// at a time) instead of built again whole. Before the first map, or while one is being built, it waits for that one.
        /// </summary>
        public void Changed(Bounds b)
        {
            if (m_ready == null || m_build != null) { m_stale = true; return; }
            float top = b.max.y + 6f, bottom = b.min.y - 6f;
            if (top > m_top || bottom < m_bottom) { m_stale = true; return; } // above or below what the map reaches
            m_changes.Add(b);
            if (m_patchAt < Time.time) m_patchAt = Time.time + 1f;
        }

        private void PatchIfDue()
        {
            if (m_changes.Count == 0 || Time.time < m_patchAt) return;
            if (!s_lock.TryEnterWriteLock(0)) return; // 0.100.8: a search is reading the map: mend it next time, never wait
            try { PatchLocked(); }
            finally { s_lock.ExitWriteLock(); }
        }

        private void PatchLocked()
        {
            if (m_ready == null || m_build != null || m_stale) { m_changes.Clear(); m_stale = true; return; }
            var cols = new HashSet<long>();
            int margin = Squares(2f); // walls and doors change the ways between neighbours too
            foreach (Bounds b in m_changes)
            {
                int x0 = Mathf.FloorToInt((b.min.x - S.Center.x) / Cell) - margin, x1 = Mathf.CeilToInt((b.max.x - S.Center.x) / Cell) + margin;
                int z0 = Mathf.FloorToInt((b.min.z - S.Center.z) / Cell) - margin, z1 = Mathf.CeilToInt((b.max.z - S.Center.z) / Cell) + margin;
                if ((long)(x1 - x0 + 1) * (z1 - z0 + 1) > MaxPatchColumns) { cols = null; break; }
                for (int x = x0; x <= x1; x++)
                    for (int z = z0; z <= z1; z++)
                        if (x * x + z * z <= m_half * m_half) cols.Add(ColumnKey(x, z));
                if (cols.Count > MaxPatchColumns) { cols = null; break; }
            }
            m_changes.Clear();
            if (cols == null) { m_stale = true; return; }
            // A ladder there: its links run between far spots, so the whole map is built again.
            foreach (KeyValuePair<Vector3, Vector3> l in m_ready.Ladders)
                if (InCols(cols, l.Key) || InCols(cols, l.Value)) { m_stale = true; return; }
            long t0 = PerfMeter.Begin();
            try { Patch(m_ready, cols); Patches++; AllPatches++; }
            catch (Exception e) { VLog.Once("map-patch", "Couldn't mend a settlement map, building it again: " + e.Message); m_stale = true; }
            PerfMeter.End(PerfMeter.Slot.MapBuild, t0);
        }

        private bool InCols(HashSet<long> cols, Vector3 p) =>
            cols.Contains(ColumnKey(Mathf.RoundToInt((p.x - S.Center.x) / Cell), Mathf.RoundToInt((p.z - S.Center.z) / Cell)));

        /// <summary>
        /// Drops the spots of these columns (and every way to them), looks at the columns again, and joins what's there to
        /// its neighbours. Ways between spots outside the columns are kept as they were. Dropped spots stay in the list
        /// unreachable, so nothing else's numbering changes; the next whole build tidies them away.
        /// </summary>
        private void Patch(Data d, HashSet<long> cols)
        {
            var dead = new HashSet<int>();
            foreach (long k in cols)
                if (d.ByColumn.TryGetValue(k, out List<int> col)) { foreach (int i in col) dead.Add(i); d.ByColumn.Remove(k); }
            // Ways into the dropped spots: both-way links are listed at the other end; a drop (one way) from a neighbour too.
            var ring = new HashSet<long>();
            foreach (long k in cols)
            {
                int x = (int)(k >> 32), z = (int)(k & 0xffffffffL);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        long n = ColumnKey(x + dx, z + dz);
                        if (!cols.Contains(n)) ring.Add(n);
                    }
            }
            foreach (int i in dead) d.Links[i].Clear();
            foreach (long k in ring)
                if (d.ByColumn.TryGetValue(k, out List<int> col))
                    foreach (int i in col) d.Links[i].RemoveAll(dead.Contains);
            // Look again.
            int before = d.Spots.Count;
            foreach (long k in cols) SampleColumn(d, (int)(k >> 32), (int)(k & 0xffffffffL));
            if (d.Spots.Count > d.Links.Length)
            {
                var grown = new List<int>[Math.Max(d.Spots.Count, d.Links.Length + d.Links.Length / 4)];
                Array.Copy(d.Links, grown, d.Links.Length);
                for (int i = d.Links.Length; i < grown.Length; i++) grown[i] = new List<int>(4);
                d.Links = grown;
            }
            // Join: every pair with a new spot in it, once (LinkSpot looks one way round from each spot).
            m_patchCols = cols;
            try
            {
                foreach (long k in cols) if (d.ByColumn.TryGetValue(k, out List<int> col)) foreach (int i in col) LinkSpot(d, i);
                foreach (long k in ring) if (d.ByColumn.TryGetValue(k, out List<int> col)) foreach (int i in col) LinkSpot(d, i);
            }
            finally { m_patchCols = null; }
            d.Floors = CountFloors(d);
            Components(d); // 0.100.7
        }

        private HashSet<long> m_patchCols; // while mending: only pairs with a spot in these columns are joined

        private void Asked()
        {
            PatchIfDue(); // 0.97.0
            if (!m_stale || m_build != null || Time.time < m_nextBuild) return;
            m_stale = false;
            m_nextBuild = Time.time + 20f;
            Start();
        }

        // ---------- building ----------

        private void Start()
        {
            m_build = new Data();
            m_half = Mathf.CeilToInt(S.Radius / Cell);
            m_next = 0;
            m_linking = false;
            m_buildStart = Time.time;
            float top = S.Center.y + 10f, bottom = S.Center.y - 10f;
            foreach (Piece p in S.Pieces)
            {
                if (p == null) continue;
                float y = p.transform.position.y;
                top = Mathf.Max(top, y + 6f);
                bottom = Mathf.Min(bottom, y - 6f);
            }
            m_top = Mathf.Min(top, S.Center.y + 80f);
            m_bottom = Mathf.Max(bottom, S.Center.y - 60f);
            m_build.PaintVersion = PathGround.PaintVersion;
            FindLadders(m_build);
            if (!s_building.Contains(this)) s_building.Add(this);
        }

        /// <summary>Called every frame from the plugin: the maps being built get a little more done.</summary>
        internal static void TickAll()
        {
            if (s_building.Count == 0) return;
            // 0.65.0: by time, not by count: small batches until this frame's share (MapMsPerFrame) is used up.
            double ms = Perf.MapMs;
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            double freq = System.Diagnostics.Stopwatch.Frequency;
            for (int i = s_building.Count - 1; i >= 0; i--)
            {
                SettlementMap m = s_building[i];
                try
                {
                    bool more = true;
                    while ((System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / freq < ms)
                    {
                        int budget = 20;
                        if (m.m_build == null || !m.Work(ref budget)) { more = false; break; }
                    }
                    if (!more) s_building.RemoveAt(i);
                    if ((System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / freq >= ms) break;
                }
                catch (Exception e)
                {
                    VLog.Once("map-build", "Couldn't build a settlement map: " + e.Message);
                    m.m_build = null;
                    s_building.RemoveAt(i);
                }
            }
        }

        /// <summary>True while there is more to do.</summary>
        private bool Work(ref int budget)
        {
            int side = m_half * 2 + 1;
            if (!m_linking)
            {
                while (budget > 0 && m_next < side * side)
                {
                    int ix = m_next % side - m_half, iz = m_next / side - m_half;
                    m_next++;
                    if (ix * ix + iz * iz > m_half * m_half) continue;
                    budget--;
                    SampleColumn(m_build, ix, iz);
                }
                if (m_next < side * side) return true;
                m_linking = true;
                m_next = 0;
                m_build.Links = new List<int>[m_build.Spots.Count];
                for (int i = 0; i < m_build.Links.Length; i++) m_build.Links[i] = new List<int>(4);
            }
            while (budget > 0 && m_next < m_build.Spots.Count)
            {
                budget -= 2;
                LinkSpot(m_build, m_next++);
            }
            if (m_next < m_build.Spots.Count) return true;

            if (VillagerConfig.Ladders.Value) LinkLadders(m_build); // 0.47.0
            m_build.Floors = CountFloors(m_build);
            Components(m_build); // 0.100.7
            m_ready = m_build;
            m_build = null;
            Builds++;
            AllBuilds++;
            LastBuildSeconds = Time.time - m_buildStart;
            LastAnySeconds = LastBuildSeconds;
            if (VLog.On) Plugin.Log.LogInfo($"[Villagers] settlement map at {S.Center:F0}: {Text} (took {LastBuildSeconds:0.0} s)");
            return false;
        }

        private Vector3 CellCenter(int ix, int iz) => new Vector3(S.Center.x + ix * Cell, 0f, S.Center.z + iz * Cell);

        private static long ColumnKey(int ix, int iz) => ((long)ix << 32) ^ (uint)iz;

        private static readonly RaycastHit[] s_hits = new RaycastHit[64];
        private static readonly Dictionary<int, byte> s_kindOf = new Dictionary<int, byte>(); // 0.100.7: 1 piece, 2 door
        private static readonly Comparison<RaycastHit> s_byDistance = (a, b) => a.distance.CompareTo(b.distance);

        private void SampleColumn(Data d, int ix, int iz)
        {
            Vector3 c = CellCenter(ix, iz);
            Vector3 from = new Vector3(c.x, m_top, c.z);
            int n = Physics.RaycastNonAlloc(from, Vector3.down, s_hits, m_top - m_bottom, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            if (n == 0) return;
            var hits = new List<RaycastHit>(n);
            for (int i = 0; i < n; i++) hits.Add(s_hits[i]);
            hits.Sort(s_byDistance);
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : -10000f;
            float lastY = float.MaxValue;
            List<int> column = null;
            foreach (RaycastHit h in hits)
            {
                int cid = h.collider.GetInstanceID();
                // 0.100.7: what a collider is part of, looked up once per collider (a fine grid hits each many times).
                if (!s_kindOf.TryGetValue(cid, out byte kind))
                {
                    kind = (byte)((h.collider.GetComponentInParent<Piece>() != null ? 1 : 0) | (h.collider.GetComponentInParent<Door>() != null ? 2 : 0));
                    if (s_kindOf.Count > 300000) s_kindOf.Clear();
                    s_kindOf[cid] = kind;
                }
                bool piece = (kind & 1) != 0;
                bool walkable = h.normal.y >= 0.64f && h.point.y > water - 0.6f && lastY - h.point.y > 0.3f
                    && (kind & 2) == 0
                    && !Physics.CheckCapsule(h.point + Vector3.up * (BodyRadius + 0.2f), h.point + Vector3.up * 1.7f, BodyRadius, Mover.SolidMask, QueryTriggerInteraction.Ignore);
                if (walkable)
                {
                    if (column == null)
                    {
                        column = new List<int>(2);
                        d.ByColumn[ColumnKey(ix, iz)] = column;
                    }
                    column.Add(d.Spots.Count);
                    bool path = PathGround.IsPath(h.collider, h.point);
                    if (path) d.PathSpots++;
                    d.Spots.Add(new Spot { X = ix, Z = iz, Y = h.point.y, Piece = piece, Path = path });
                    lastY = h.point.y;
                }
                if (!piece) break; // the ground: nothing below it counts
            }
        }

        private static readonly int[,] s_dirs = { { 1, 0 }, { 0, 1 }, { 1, 1 }, { 1, -1 } };

        private void LinkSpot(Data d, int i)
        {
            Spot a = d.Spots[i];
            for (int k = 0; k < 4; k++)
            {
                if (!d.ByColumn.TryGetValue(ColumnKey(a.X + s_dirs[k, 0], a.Z + s_dirs[k, 1]), out List<int> col)) continue;
                foreach (int j in col)
                {
                    Spot b = d.Spots[j];
                    if (m_patchCols != null && !m_patchCols.Contains(ColumnKey(a.X, a.Z)) && !m_patchCols.Contains(ColumnKey(b.X, b.Z))) continue; // 0.97.0
                    float dy = b.Y - a.Y;
                    if (Mathf.Abs(dy) > MaxRise)
                    {
                        // 0.48.0: a safe drop is a way down only.
                        if (Mathf.Abs(dy) <= VillagerConfig.SafeDrop.Value)
                        {
                            int hi = dy < 0f ? i : j, lo = dy < 0f ? j : i;
                            if (DropOpen(Pos(d.Spots[hi]), Pos(d.Spots[lo]))) { d.Links[hi].Add(lo); d.DropLinks++; }
                        }
                        continue;
                    }
                    Vector3 pa = Pos(a), pb = Pos(b);
                    if (Mathf.Abs(dy) > Step && !SlopeBetween(pa, pb)) continue; // a ledge, not stairs
                    if (!Open(pa, pb, out bool door)) continue;
                    d.Links[i].Add(j);
                    d.Links[j].Add(i);
                    if (Mathf.Abs(dy) > 0.2f && (a.Piece || b.Piece)) d.StairLinks++;
                    if (door) d.DoorLinks++;
                }
            }
        }

        private Vector3 Pos(Spot s)
        {
            Vector3 c = CellCenter(s.X, s.Z);
            c.y = s.Y;
            return c;
        }

        /// <summary>Halfway between, the surface is about halfway up: a stair or ramp, not a ledge.</summary>
        private static bool SlopeBetween(Vector3 a, Vector3 b)
        {
            Vector3 mid = (a + b) * 0.5f;
            float top = Mathf.Max(a.y, b.y);
            if (!Physics.Raycast(new Vector3(mid.x, top + 0.6f, mid.z), Vector3.down, out RaycastHit h, Mathf.Abs(a.y - b.y) + 1.2f, Mover.SolidMask, QueryTriggerInteraction.Ignore))
                return false;
            return Mathf.Abs(h.point.y - mid.y) < 0.35f;
        }

        private static readonly RaycastHit[] s_wall = new RaycastHit[16];

        /// <summary>No wall between two spots at knee and chest height. Doors don't count: villagers open them.</summary>
        private static bool Open(Vector3 a, Vector3 b, out bool door)
        {
            door = false;
            foreach (float h in new[] { 0.6f, 1.4f })
            {
                Vector3 from = a + Vector3.up * h, to = b + Vector3.up * h;
                Vector3 d = to - from;
                int n = Physics.RaycastNonAlloc(from, d.normalized, s_wall, d.magnitude, Mover.SolidMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    if (s_wall[i].collider.GetComponentInParent<Door>() != null) { door = true; continue; }
                    return false;
                }
            }
            return true;
        }

        /// <summary>0.48.0: room to step off the edge at the top, and nothing in the way of the fall.</summary>
        private static bool DropOpen(Vector3 hi, Vector3 lo)
        {
            Vector3 over = new Vector3(lo.x, hi.y, lo.z);
            foreach (float h in new[] { 0.6f, 1.4f })
            {
                Vector3 a = hi + Vector3.up * h, b = over + Vector3.up * h;
                if (Physics.Raycast(a, (b - a).normalized, (b - a).magnitude, Mover.SolidMask, QueryTriggerInteraction.Ignore)) return false;
            }
            Vector3 top = over + Vector3.up * 0.6f, bottom = lo + Vector3.up * 0.6f;
            return !Physics.Raycast(top, Vector3.down, top.y - bottom.y, Mover.SolidMask, QueryTriggerInteraction.Ignore);
        }

        private static int CountFloors(Data d)
        {
            var levels = new HashSet<int>();
            foreach (Spot s in d.Spots) if (s.Piece) levels.Add(Mathf.RoundToInt(s.Y / 2f));
            return levels.Count;
        }

        private static Type s_ladderType;
        private static bool s_ladderLooked;

        /// <summary>The game's ladders (Ladder: use it and you're moved to its top), found by name so a game without them is fine.</summary>
        private void FindLadders(Data d)
        {
            if (!s_ladderLooked)
            {
                s_ladderLooked = true;
                s_ladderType = AccessTools.TypeByName("Ladder");
            }
            if (s_ladderType == null) return;
            foreach (Piece p in S.Pieces)
            {
                if (p == null) continue;
                Component l = p.GetComponentInChildren(s_ladderType);
                if (l == null) continue;
                Transform top = Traverse.Create(l).Field("m_targetPos").GetValue<Transform>();
                if (top == null) continue;
                d.Ladders.Add(new KeyValuePair<Vector3, Vector3>(l.transform.position, top.position));
                d.LadderParts.Add(l);
            }
        }

        private static long PairKey(int a, int b) => ((long)a << 32) ^ (uint)b;

        /// <summary>
        /// 0.47.0: each ladder joins the spot at its foot to the spot at its top, both ways (a villager climbs down the
        /// same ladder it can climb up). A ladder with no free spot near either end is left out.
        /// </summary>
        private void LinkLadders(Data d)
        {
            for (int k = 0; k < d.Ladders.Count; k++)
            {
                Vector3 foot = d.Ladders[k].Key, top = d.Ladders[k].Value;
                int a = NearestFree(d, foot, 1.5f), b = NearestFree(d, top, 1.2f);
                if (a < 0 || b < 0 || a == b || Mathf.Abs(d.Spots[a].Y - d.Spots[b].Y) < 1f) continue;
                if (!d.Links[a].Contains(b)) { d.Links[a].Add(b); d.Links[b].Add(a); }
                d.LadderLink[PairKey(a, b)] = k;
                d.LadderLink[PairKey(b, a)] = k;
                d.LadderLinks++;
            }
        }

        /// <summary>The nearest spot within 2 m that is about level with a point (linked or not: a ladder top may be a lone ledge).</summary>
        private int NearestFree(Data d, Vector3 p, float up)
        {
            int cx = Mathf.RoundToInt((p.x - S.Center.x) / Cell), cz = Mathf.RoundToInt((p.z - S.Center.z) / Cell);
            int best = -1;
            float bestD = 4f;
            int w = Squares(2f); // 0.100.7: 2 m whatever the grid
            for (int dx = -w; dx <= w; dx++)
                for (int dz = -w; dz <= w; dz++)
                {
                    if (!d.ByColumn.TryGetValue(ColumnKey(cx + dx, cz + dz), out List<int> col)) continue;
                    foreach (int i in col)
                    {
                        Vector3 q = Pos(d.Spots[i]);
                        float dy = q.y - p.y;
                        if (dy < -1.2f || dy > up) continue;
                        float dist = (q - p).sqrMagnitude;
                        if (dist < bestD) { bestD = dist; best = i; }
                    }
                }
            return best;
        }

        // ---------- finding a way ----------

        /// <summary>
        /// A way from one point to another over the map, as corners to walk to. False when the map isn't built yet, either
        /// point is off the map, or the map has no way between them (then nothing short of building stairs will help).
        /// </summary>
        // ---------- 0.100.8: searches on a background thread ----------
        //
        // The search itself only reads the map's own lists and does plain arithmetic, so it runs on one worker thread of
        // ours and never costs the game's main thread a frame. The main thread asks (picks the start and goal spots), the
        // worker searches, and the mover picks the way up a frame or two later and straightens it into corners (that part
        // casts rays, so it stays on the main thread). While the main thread mends a map (something built) or re-reads its
        // paths, it holds the write lock; a search holds the read lock, so neither sees the other half-done. A whole new map
        // is a new set of lists, so a search on the old one finishes undisturbed.

        /// <summary>One way asked for. Done once State is no longer Pending.</summary>
        internal sealed class RouteTicket
        {
            internal SettlementMap Map;
            internal Data D;
            internal int Start, Goal, Limit, Epoch;
            internal float Est, PathCost, MaxRise;
            internal List<int> Cells;
            internal volatile int State; // 0 waiting, 1 found, 2 no way
            internal string Error;
            public Vector3 To;
            public float AskedAt;
            public bool Done => State != 0;
            public bool Found => State == 1;
        }

        private static readonly ReaderWriterLockSlim s_lock = new ReaderWriterLockSlim(LockRecursionPolicy.NoRecursion);
        private static readonly Queue<RouteTicket> s_queue = new Queue<RouteTicket>();
        private static readonly AutoResetEvent s_wake = new AutoResetEvent(false);
        private static Thread s_worker;
        private static volatile int s_epoch;
        private const int MaxQueued = 24, MaxAskPerFrame = 4;
        public static int SearchesAsked, SearchesAnswered, WorkerErrors;
        private static long s_workerTicks;
        /// <summary>0.100.8: milliseconds the worker thread has spent searching (off the game's frame), for villager_perf.</summary>
        public static double WorkerMs => Interlocked.Read(ref s_workerTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        /// <summary>
        /// Asks for a way from one point to another, searched in the background. Null when the map isn't built, either point
        /// is off it, or too many are waiting this frame (LastBusy). A ticket may come back already done (no way at all).
        /// </summary>
        internal RouteTicket RouteAsync(Vector3 from, Vector3 to, int maxSteps = 25000)
        {
            long t0 = PerfMeter.Begin();
            try
            {
                LastBusy = false;
                Data d = m_ready;
                if (d == null || d.Links == null) return null;
                if (Time.frameCount != s_frame) { s_frame = Time.frameCount; s_routesThisFrame = 0; }
                int queued;
                lock (s_queue) queued = s_queue.Count;
                if (s_routesThisFrame >= MaxAskPerFrame || queued >= MaxQueued) { LastBusy = true; return null; }
                s_routesThisFrame++;
                int start = Nearest(d, from, 0.9f, 0.6f);
                int goal = Nearest(d, to, 1.2f, 1.2f);
                if (start < 0 || goal < 0) { Misses++; return null; }
                float pathCost = d.PathSpots > 0 && VillagerConfig.PreferPaths.Value ? Mathf.Clamp(VillagerConfig.PathCost.Value, 0.2f, 1f) : 1f;
                var t = new RouteTicket
                {
                    Map = this, D = d, Start = start, Goal = goal, To = to, Epoch = s_epoch, AskedAt = Time.time,
                    Limit = Mathf.Min(400000, Mathf.RoundToInt(maxSteps / (Cell * Cell))),
                    PathCost = pathCost, Est = Mathf.Min(1f, pathCost) * (Cell < 0.9f ? 1.25f : 1f), MaxRise = MaxRise,
                };
                // Parts of the map that never meet: no way, at once.
                if (d.Part != null && start < d.Part.Length && goal < d.Part.Length && d.Part[start] != d.Part[goal]) { t.State = 2; Misses++; return t; }
                SearchesAsked++;
                EnsureWorker();
                lock (s_queue) s_queue.Enqueue(t);
                s_wake.Set();
                return t;
            }
            finally { PerfMeter.End(PerfMeter.Slot.MapRoutes, t0); }
        }

        /// <summary>On the main thread, once the ticket is done: the way as corners (false when there was none).</summary>
        internal bool Finish(RouteTicket t, List<Vector3> into, List<Component> ladderAt = null)
        {
            into.Clear();
            ladderAt?.Clear();
            if (t == null || !t.Found || t.Cells == null) { if (t?.Error != null) VLog.Once("map-search", "A settlement-map search failed: " + t.Error); return false; }
            long t0 = PerfMeter.Begin();
            try
            {
                Data d = t.D;
                List<int> cells = t.Cells;
                Routes++;
                var pts = new List<Vector3>(cells.Count);
                var keep = new List<bool>(cells.Count);
                var ladder = new List<Component>(cells.Count);
                for (int k = 0; k < cells.Count; k++)
                {
                    pts.Add(Pos(d.Spots[cells[k]]));
                    int li = -1;
                    if (k + 1 < cells.Count && !d.LadderLink.TryGetValue(PairKey(cells[k], cells[k + 1]), out li)) li = -1;
                    ladder.Add(li >= 0 && li < d.LadderParts.Count ? d.LadderParts[li] : null);
                    keep.Add(li >= 0 || (k > 0 && !ReferenceEquals(ladder[k - 1], null))); // both ends of a ladder stay corners
                }
                // 0.92.0: on a map with paths, a straight stretch may not leave or join a path in its middle (it would cut across
                // the grass), and stays short along a path so the way follows its bends.
                List<bool> onPath = null;
                if (d.PathSpots > 0 && VillagerConfig.PreferPaths.Value)
                {
                    onPath = new List<bool>(cells.Count);
                    foreach (int c in cells) onPath.Add(d.Spots[c].Path);
                }
                Simplify(pts, keep, ladder, into, ladderAt, onPath);
                return into.Count > 0;
            }
            finally { PerfMeter.End(PerfMeter.Slot.MapRoutes, t0); }
        }

        private static void EnsureWorker()
        {
            if (s_worker != null && s_worker.IsAlive) return;
            s_worker = new Thread(WorkerLoop) { IsBackground = true, Name = "Villagers map search", Priority = System.Threading.ThreadPriority.BelowNormal };
            s_worker.Start();
        }

        private static void WorkerLoop()
        {
            while (true)
            {
                s_wake.WaitOne(500);
                while (true)
                {
                    RouteTicket t;
                    lock (s_queue)
                    {
                        if (s_queue.Count == 0) break;
                        t = s_queue.Dequeue();
                    }
                    if (t.Epoch != s_epoch) { t.State = 2; continue; } // left the world since
                    long w0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    try
                    {
                        s_lock.EnterReadLock();
                        try { t.Cells = t.Map.Search(t); }
                        finally { s_lock.ExitReadLock(); }
                        t.State = t.Cells != null ? 1 : 2;
                    }
                    catch (Exception e)
                    {
                        t.Error = e.Message;
                        WorkerErrors++;
                        t.State = 2;
                    }
                    SearchesAnswered++;
                    long ticks = System.Diagnostics.Stopwatch.GetTimestamp() - w0;
                    Interlocked.Add(ref s_workerTicks, ticks);
                }
            }
        }

        /// <summary>The nearest spot to a point, on its floor: at most `below` under it and `above` over it, within 2 m.</summary>
        private int Nearest(Data d, Vector3 p, float below, float above)
        {
            int cx = Mathf.RoundToInt((p.x - S.Center.x) / Cell), cz = Mathf.RoundToInt((p.z - S.Center.z) / Cell);
            int best = -1;
            float bestD = float.MaxValue;
            int w = Squares(2f); // 0.100.7: 2 m whatever the grid
            for (int dx = -w; dx <= w; dx++)
                for (int dz = -w; dz <= w; dz++)
                {
                    if (!d.ByColumn.TryGetValue(ColumnKey(cx + dx, cz + dz), out List<int> col)) continue;
                    foreach (int i in col)
                    {
                        Spot s = d.Spots[i];
                        float dy = s.Y - p.y;
                        if (dy < -below || dy > above || d.Links[i].Count == 0) continue;
                        Vector3 q = Pos(s);
                        float dist = new Vector2(q.x - p.x, q.z - p.z).sqrMagnitude + dy * dy * 4f;
                        if (dist < bestD) { bestD = dist; best = i; }
                    }
                }
            return best;
        }

        /// <summary>
        /// 0.100.7: the joined-up parts of the map (links taken both ways), so a search between two parts that never meet
        /// stops at once instead of looking at every spot it can reach.
        /// </summary>
        private static void Components(Data d)
        {
            int n = d.Spots.Count;
            int[] part = d.Part != null && d.Part.Length >= n ? d.Part : new int[n];
            for (int i = 0; i < n; i++) part[i] = i;
            int Find(int x)
            {
                while (part[x] != x) { part[x] = part[part[x]]; x = part[x]; }
                return x;
            }
            for (int i = 0; i < n && i < d.Links.Length; i++)
                foreach (int j in d.Links[i])
                {
                    int a = Find(i), b = Find(j);
                    if (a != b) part[a < b ? b : a] = a < b ? a : b;
                }
            for (int i = 0; i < n; i++) part[i] = Find(i);
            d.Part = part;
        }

        // 0.100.7: the search's working arrays, kept between searches (marked by search number instead of cleared).
        // 0.100.8: only the worker thread uses them.
        private static float[] s_g = new float[0];
        private static int[] s_came = new int[0], s_seen = new int[0], s_done = new int[0];
        private static int s_search;
        private static readonly Heap s_open = new Heap();

        /// <summary>
        /// A* over the spots. 0.100.7: arrays instead of dictionaries, a quick no when the two spots are in parts of the map
        /// that never meet, the step limit scaled to the grid, and on a fine grid the estimate leans on a little (the way
        /// found may be a few percent longer than the shortest, for far fewer spots looked at).
        /// </summary>
        private List<int> Search(RouteTicket t)
        {
            Data d = t.D;
            int start = t.Start, goal = t.Goal;
            int n = d.Spots.Count;
            if (s_g.Length < n)
            {
                int size = Math.Max(n, s_g.Length * 2);
                s_g = new float[size]; s_came = new int[size]; s_seen = new int[size]; s_done = new int[size];
            }
            if (++s_search == int.MaxValue) { s_search = 1; Array.Clear(s_seen, 0, s_seen.Length); Array.Clear(s_done, 0, s_done.Length); }
            int mark = s_search;
            Vector3 gp = Pos(d.Spots[goal]);
            // 0.92.0: a metre on a path costs PathCost of a metre off it, so villagers keep to paths (read on the main thread).
            float pathCost = t.PathCost, est = t.Est, maxRise = t.MaxRise;
            int limit = t.Limit;
            Heap open = s_open;
            open.Clear();
            s_g[start] = 0f; s_came[start] = -1; s_seen[start] = mark;
            open.Push(start, Vector3.Distance(Pos(d.Spots[start]), gp) * est);
            int steps = 0;
            while (open.Count > 0 && steps++ < limit)
            {
                int cur = open.Pop();
                if (cur == goal)
                {
                    var cells = new List<int>();
                    for (int c = cur; c >= 0; c = s_came[c]) cells.Add(c);
                    cells.Reverse();
                    return cells;
                }
                if (s_done[cur] == mark) continue;
                s_done[cur] = mark;
                Vector3 cp = Pos(d.Spots[cur]);
                float gc = s_g[cur];
                foreach (int nb in d.Links[cur])
                {
                    if (s_done[nb] == mark) continue;
                    Vector3 np = Pos(d.Spots[nb]);
                    float along = Vector3.Distance(cp, np);
                    if (pathCost < 1f)
                    {
                        bool a = d.Spots[cur].Path, b = d.Spots[nb].Path;
                        along *= a && b ? pathCost : a || b ? (1f + pathCost) * 0.5f : 1f;
                    }
                    float cost = gc + along + (Mathf.Abs(np.y - cp.y) > 0.2f ? 0.3f * Cell : 0f)
                        + (d.LadderLink.Count > 0 && d.LadderLink.ContainsKey(PairKey(cur, nb)) ? 2f : 0f) // 0.47.0: stairs first when both go
                        + (cp.y - np.y > maxRise ? 1f : 0f); // 0.48.0: a drop costs a little
                    if (s_seen[nb] == mark && s_g[nb] <= cost) continue;
                    s_seen[nb] = mark;
                    s_g[nb] = cost;
                    s_came[nb] = cur;
                    open.Push(nb, cost + Vector3.Distance(np, gp) * est);
                }
            }
            return null;
        }

        /// <summary>Keeps only the corners: a run of spots on one level that can be walked straight is one line.</summary>
        private static void Simplify(List<Vector3> pts, List<bool> keep, List<Component> ladder, List<Vector3> into, List<Component> ladderAt, List<bool> onPath = null)
        {
            if (pts.Count == 0) return;
            int i = 0;
            into.Add(pts[0]);
            ladderAt?.Add(ladder[0]);
            while (i < pts.Count - 1)
            {
                int j = i + 1;
                if (ReferenceEquals(ladder[i], null))
                    while (j + 1 < pts.Count && !keep[j] && Mathf.Abs(pts[j + 1].y - pts[i].y) < 0.25f && Mathf.Abs(pts[j].y - pts[i].y) < 0.25f
                           && Vector3.Distance(pts[i], pts[j + 1]) < (onPath != null && onPath[i] ? 5f : 12f)
                           && (onPath == null || onPath[j + 1] == onPath[i]) && Mover.Clear(pts[i], pts[j + 1]))
                        j++;
                into.Add(pts[j]);
                ladderAt?.Add(ladder[j]);
                i = j;
            }
        }

        /// <summary>A small binary heap (net462 has no priority queue).</summary>
        private class Heap
        {
            private readonly List<int> m_items = new List<int>();
            private readonly List<float> m_keys = new List<float>();
            public int Count => m_items.Count;
            public void Clear() { m_items.Clear(); m_keys.Clear(); }

            public void Push(int item, float key)
            {
                m_items.Add(item);
                m_keys.Add(key);
                int i = m_items.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (m_keys[p] <= m_keys[i]) break;
                    Swap(i, p);
                    i = p;
                }
            }

            public int Pop()
            {
                int top = m_items[0];
                int last = m_items.Count - 1;
                Swap(0, last);
                m_items.RemoveAt(last);
                m_keys.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < m_items.Count && m_keys[l] < m_keys[m]) m = l;
                    if (r < m_items.Count && m_keys[r] < m_keys[m]) m = r;
                    if (m == i) break;
                    Swap(i, m);
                    i = m;
                }
                return top;
            }

            private void Swap(int a, int b)
            {
                int t = m_items[a]; m_items[a] = m_items[b]; m_items[b] = t;
                float k = m_keys[a]; m_keys[a] = m_keys[b]; m_keys[b] = k;
            }
        }

        // ---------- for villager_debug and the next versions ----------

        public string Text
        {
            get
            {
                Data d = m_ready;
                if (d == null) return m_build != null ? "being built" : "not built yet";
                return $"{d.Spots.Count} spots on {d.Floors} built floor{(d.Floors == 1 ? "" : "s")}, {d.StairLinks} stair or ramp steps, " +
                       $"{d.DoorLinks} through doors, {d.Ladders.Count} ladder{(d.Ladders.Count == 1 ? "" : "s")} ({d.LadderLinks} usable), {d.DropLinks} safe drops, {d.PathSpots} on paths; {Routes} ways found, {Misses} not" +
                       (m_build != null ? "; a newer one is being built" : "");
            }
        }

        /// <summary>0.49.0: the links within range of a point, as lines, for villager_map.</summary>
        public void Lines(Vector3 near, float range, List<Vector3> a, List<Vector3> b, List<Color> col, Color level, Color stairs, Color ladder, Color drop)
        {
            Data d = m_ready;
            if (d == null || d.Links == null) return;
            int r = Mathf.CeilToInt(range / Cell);
            int cx = Mathf.RoundToInt((near.x - S.Center.x) / Cell), cz = Mathf.RoundToInt((near.z - S.Center.z) / Cell);
            for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                {
                    if (!d.ByColumn.TryGetValue(ColumnKey(cx + dx, cz + dz), out List<int> column)) continue;
                    foreach (int i in column)
                    {
                        Vector3 p = Pos(d.Spots[i]);
                        if (Mathf.Abs(p.y - near.y) > 8f) continue;
                        foreach (int j in d.Links[i])
                        {
                            Vector3 q = Pos(d.Spots[j]);
                            bool isLadder = d.LadderLink.ContainsKey(PairKey(i, j));
                            bool isDrop = !isLadder && p.y - q.y > MaxRise;
                            if (!isLadder && !isDrop && j < i) continue; // two-way links once
                            a.Add(p);
                            b.Add(isDrop || isLadder ? q : Vector3.Lerp(p, q, 0.9f));
                            col.Add(isLadder ? ladder : isDrop ? drop : Mathf.Abs(q.y - p.y) > 0.2f ? stairs : level);
                        }
                    }
                }
        }

        /// <summary>The ladders found (bottom, top), for 0.47.0.</summary>
        public IList<KeyValuePair<Vector3, Vector3>> Ladders => m_ready != null ? m_ready.Ladders : (IList<KeyValuePair<Vector3, Vector3>>)Array.Empty<KeyValuePair<Vector3, Vector3>>();
    }
}
