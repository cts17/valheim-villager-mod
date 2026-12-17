using System;
using System.Collections.Generic;
using System.Threading;
using HarmonyLib;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.46.0: the settlement's own map of where a villager can stand and walk, floor by floor.
    ///
    /// The game's walking map (navmesh) often misses second floors: stairs too narrow for it, floors it never joined up.
    /// So each settlement samples its own area on a grid (MapCellSize): every surface a villager could stand on (ground,
    /// floors, stair treads, ramps), with room for their body, links between neighbouring spots they can step between (a
    /// gentle rise on stairs or a ramp, no ledge, no wall; closed doors count as open), and the ladders and doors it found.
    ///
    /// 0.101.0: how it's kept.
    /// - The links are a frozen snapshot (Graph): flat arrays, one block of ways per spot, with each way's length and extra
    ///   cost worked out once. Searches (on our own thread) read a snapshot; a new map, or a mend where something was
    ///   built, makes a new snapshot and swaps it in whole. Nothing a search reads is ever changed under it, so there are no
    ///   locks and mends never wait.
    /// - Building and mending ask Unity's physics in batches (RaycastCommand, OverlapCapsuleCommand), which Unity runs on
    ///   its own worker threads: each frame queues the next batch and reads the last one. If batches ever fail, the map
    ///   falls back to asking one at a time within MapMsPerFrame of each frame.
    /// - Mends (0.97.0) are spread over frames like builds, instead of done all at once in one frame.
    /// Each game keeps its own map; nothing is saved or sent. Our own code.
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
        private const float BodyRadius = 0.35f; // 0.100.7: room around a spot to stand in
        /// <summary>0.100.7: how many squares make this many metres.</summary>
        private static int Squares(float metres) => Mathf.Max(1, Mathf.CeilToInt(metres / Cell));

        internal struct Spot
        {
            public int X, Z;
            public float Y;
            public bool Piece;
            public bool Path; // 0.92.0: paved ground or an outdoor floor
        }

        /// <summary>0.101.0: where a column's spots are in the spot list (a column's spots are always together).</summary>
        internal struct ColRange { public int Start, Count; }

        // Kinds of way.
        private const byte KLevel = 0, KStairs = 1, KDrop = 2, KLadder = 3;

        /// <summary>0.101.0: the frozen links searches read. Never changed once made (but for a spot's Path flag).</summary>
        internal sealed class Graph
        {
            public Spot[] Spots;
            public int Count;
            public int[] Off;      // spot i's ways are To[Off[i] .. Off[i+1]-1]
            public int[] To;
            public float[] Len;    // metres
            public float[] Extra;  // stairs, ladder, drop
            public byte[] Kind;
            public int[] Part;     // 0.100.7: which joined-up part of the map each spot is in (ways either way)
            public int Ways(int i) => Off[i + 1] - Off[i];
        }

        internal class Data
        {
            public volatile Graph G;
            public Dictionary<long, ColRange> ByColumn = new Dictionary<long, ColRange>();
            public readonly List<KeyValuePair<Vector3, Vector3>> Ladders = new List<KeyValuePair<Vector3, Vector3>>();
            public readonly List<Component> LadderParts = new List<Component>();
            public readonly Dictionary<long, int> LadderLink = new Dictionary<long, int>(); // 0.47.0: spot pair -> ladder
            public int StairLinks, DoorLinks, Floors, LadderLinks, DropLinks;
            public int PathSpots;       // 0.92.0
            public int PaintVersion;    // PathGround.PaintVersion when the ground's paths were last read
        }

        private readonly Settlement S;
        private Data m_ready;        // the map in use
        private Builder m_full;      // a whole new map being built
        private Builder m_mend;      // 0.101.0: a mend under way
        private int m_half;
        private float m_top, m_bottom;
        private bool m_stale = true;
        private float m_nextBuild;

        public int Builds { get; private set; }
        /// <summary>0.96.2: maps finished on this PC, and how long the last one took (for villager_perf).</summary>
        public static int AllBuilds;
        public static float LastAnySeconds;
        public int Routes, Misses;
        /// <summary>0.95.0: the last ask was turned away for this frame's share of searches, not for having no way.</summary>
        public bool LastBusy { get; private set; }
        public float LastBuildSeconds { get; private set; }
        public bool Ready => m_ready != null && m_ready.G != null;
        public bool Building => m_full != null;

        private static readonly List<Builder> s_building = new List<Builder>();
        private static int s_frame = -1, s_routesThisFrame;
        /// <summary>0.101.0: batched physics failed once: ask one at a time from then on.</summary>
        private static bool s_noBatch;
        public static int BatchesRun;
        public static int Overflows; // 0.106.1: rays that hit more than a batch slot held, checked again one at a time

        public SettlementMap(Settlement s) { S = s; }

        /// <summary>0.17.1 pattern: leaving a world.</summary>
        internal static void ResetWorld()
        {
            foreach (Builder b in s_building) b.Abort();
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
                return Ready && m_ready.PathSpots > 0;
            }
        }

        private float m_pathsAt;

        /// <summary>
        /// 0.92.0: the ground was painted (or dug) since: read which ground spots are paved again, every few seconds at most.
        /// 0.101.0: written straight into the snapshot's spots (one flag each; a search reading it meanwhile just sees the
        /// old or the new flag).
        /// </summary>
        private void RefreshPaths()
        {
            Data d = m_ready;
            Graph g = d?.G;
            if (g == null || d.PaintVersion == PathGround.PaintVersion || Time.time < m_pathsAt) return;
            m_pathsAt = Time.time + 3f;
            int since = d.PaintVersion;
            d.PaintVersion = PathGround.PaintVersion;
            if (!PathGround.ChangedNear(S.Center, S.Radius, since)) return; // 0.95.0: ground elsewhere
            long t0 = PerfMeter.Begin();
            int count = 0;
            Heightmap hm = null;
            for (int i = 0; i < g.Count; i++)
            {
                if (!g.Spots[i].Piece)
                {
                    Vector3 p = Pos(g.Spots[i]);
                    if (hm == null || !hm.IsPointInside(p)) hm = Heightmap.FindHeightmap(p);
                    bool path = false;
                    if (hm != null)
                        try { Color c = hm.GetPaintMask(p); path = c.b > 0.5f && c.r < 0.5f; } catch { }
                    g.Spots[i].Path = path;
                }
                if (g.Spots[i].Path) count++;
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
            Graph g = d?.G;
            if (g == null) return false;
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
                        if (!d.ByColumn.TryGetValue(ColumnKey(cx + dx, cz + dz), out ColRange col)) continue;
                        for (int i = col.Start; i < col.Start + col.Count; i++)
                        {
                            if (g.Ways(i) < 3) continue;
                            float score = (dx * dx + dz * dz) * Cell * Cell + (g.Spots[i].Piece ? 50f : 0f);
                            if (score < bestD) { bestD = score; best = i; }
                        }
                    }
                if (best >= 0) { at = Pos(g.Spots[best]); return true; }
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
        // More changed than this at once: build the whole map again. 0.101.0: by area, whatever the grid (about 1,500 m²).
        private static int MaxPatchColumns => Mathf.RoundToInt(1500f / (Cell * Cell));

        /// <summary>
        /// 0.97.0: a piece was built, taken down or moved within these bounds: the map is mended there (soon, a few changes
        /// at a time) instead of built again whole. Before the first map, or while one is being built, it waits for that one.
        /// </summary>
        public void Changed(Bounds b)
        {
            if (!Ready || m_full != null) { m_stale = true; return; }
            float top = b.max.y + 6f, bottom = b.min.y - 6f;
            if (top > m_top || bottom < m_bottom) { m_stale = true; return; } // above or below what the map reaches
            m_changes.Add(b);
            if (m_patchAt < Time.time) m_patchAt = Time.time + 1f;
        }

        private void PatchIfDue()
        {
            if (m_changes.Count == 0 || Time.time < m_patchAt || m_mend != null) return; // 0.101.0: one mend at a time
            if (!Ready || m_full != null || m_stale) { m_changes.Clear(); m_stale = true; return; }
            var cols = new HashSet<long>();
            int margin = Squares(2f); // walls and doors change the ways between neighbours too
            int max = MaxPatchColumns;
            foreach (Bounds b in m_changes)
            {
                int x0 = Mathf.FloorToInt((b.min.x - S.Center.x) / Cell) - margin, x1 = Mathf.CeilToInt((b.max.x - S.Center.x) / Cell) + margin;
                int z0 = Mathf.FloorToInt((b.min.z - S.Center.z) / Cell) - margin, z1 = Mathf.CeilToInt((b.max.z - S.Center.z) / Cell) + margin;
                if ((long)(x1 - x0 + 1) * (z1 - z0 + 1) > max) { cols = null; break; }
                for (int x = x0; x <= x1; x++)
                    for (int z = z0; z <= z1; z++)
                        if (x * x + z * z <= m_half * m_half) cols.Add(ColumnKey(x, z));
                if (cols.Count > max) { cols = null; break; }
            }
            m_changes.Clear();
            if (cols == null) { m_stale = true; return; }
            // A ladder there: its links run between far spots, so the whole map is built again.
            foreach (KeyValuePair<Vector3, Vector3> l in m_ready.Ladders)
                if (InCols(cols, l.Key) || InCols(cols, l.Value)) { m_stale = true; return; }
            m_mend = Builder.ForMend(this, m_ready, cols);
            s_building.Add(m_mend);
        }

        private bool InCols(HashSet<long> cols, Vector3 p) =>
            cols.Contains(ColumnKey(Mathf.RoundToInt((p.x - S.Center.x) / Cell), Mathf.RoundToInt((p.z - S.Center.z) / Cell)));

        private void Asked()
        {
            PatchIfDue(); // 0.97.0
            if (!m_stale || m_full != null || Time.time < m_nextBuild) return;
            m_stale = false;
            m_nextBuild = Time.time + 20f;
            Start();
        }

        // ---------- building ----------

        private void Start()
        {
            if (m_mend != null) { m_mend.Abort(); s_building.Remove(m_mend); m_mend = null; } // the new map covers it
            m_half = Mathf.CeilToInt(S.Radius / Cell);
            var d = new Data { PaintVersion = PathGround.PaintVersion };
            m_full = Builder.ForBuild(this, d);
            // 0.118.0: how high and low the pieces reach, and where the ladders are, is read a few hundred pieces a frame
            // (Prep) instead of all at once: in a settlement of thousands of pieces that one frame took about 100 ms.
            m_full.PrepPieces = new List<Piece>(S.Pieces);
            m_full.PrepTop = S.Center.y + 10f;
            m_full.PrepBottom = S.Center.y - 10f;
            m_full.Prepping = true;
            s_building.Add(m_full);
        }

        /// <summary>0.118.0: some more of a whole build's piece pass, within this frame's map time. True when it's done.</summary>
        private bool PrepStep(Builder b)
        {
            List<Piece> list = b.PrepPieces;
            int done = 0;
            while (b.PrepI < list.Count)
            {
                Piece p = list[b.PrepI++];
                done++;
                if (p != null)
                {
                    float y = p.transform.position.y;
                    b.PrepTop = Mathf.Max(b.PrepTop, y + 6f);
                    b.PrepBottom = Mathf.Min(b.PrepBottom, y - 6f);
                    LadderOf(b.Into, p);
                }
                if (done >= 64 && !TimeLeft()) return false;
            }
            m_top = Mathf.Min(b.PrepTop, S.Center.y + 80f);
            m_bottom = Mathf.Max(b.PrepBottom, S.Center.y - 60f);
            b.PrepPieces = null;
            b.Prepping = false;
            return true;
        }

        // 0.124.4 test: the longest single step of a map build or mend, and which part it was
        internal static double WorstStepMs;
        internal static string WorstStepWhat = "";

        private static long s_tickStart;
        private static double s_tickMs;
        private static bool TimeLeft() =>
            (System.Diagnostics.Stopwatch.GetTimestamp() - s_tickStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency < s_tickMs;

        /// <summary>Called every frame from the plugin: the maps being built or mended get a little more done.</summary>
        internal static void TickAll()
        {
            if (s_building.Count == 0) return;
            s_tickMs = Perf.MapMs;
            s_tickStart = System.Diagnostics.Stopwatch.GetTimestamp();
            bool queued = false;
            for (int i = s_building.Count - 1; i >= 0; i--)
            {
                Builder b = s_building[i];
                bool more;
                string phase = b.Phase; // 0.124.4 test
                long st = System.Diagnostics.Stopwatch.GetTimestamp();
                try
                {
                    if (b.Prepping) { b.Map.PrepStep(b); more = true; } // 0.118.0
                    else if (s_noBatch || b.Sync) more = b.StepSync();
                    else { more = b.StepBatched(); queued = true; }
                }
                catch (Exception e)
                {
                    b.Abort();
                    if (!s_noBatch && !b.Sync)
                    {
                        // The batched way failed: this one and every later map ask one at a time.
                        VLog.Once("map-batch", "Settlement maps: batched physics checks failed, checking one at a time: " + e.Message);
                        s_noBatch = true;
                        // 0.106.1: every other map being built has batches out too. Let go of them and start that map
                        // again one check at a time, or their buffers leak and the columns they held are never read.
                        for (int j = 0; j < s_building.Count; j++)
                        {
                            Builder o = s_building[j];
                            if (o.Sync) continue;
                            if (o != b) o.Abort();
                            o.Restart();
                        }
                        continue;
                    }
                    VLog.Once("map-build", "Couldn't build or mend a settlement map: " + e.Message);
                    s_building.RemoveAt(i);
                    b.Map.Dropped(b);
                    continue;
                }
                if (!more)
                {
                    s_building.RemoveAt(i);
                    b.Map.Done(b);
                }
                double stepMs = (System.Diagnostics.Stopwatch.GetTimestamp() - st) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (stepMs > WorstStepMs) { WorstStepMs = stepMs; WorstStepWhat = phase + (b.Cols == null ? ", whole build" : ", mend") + (!more ? ", last step" : ""); }
                if ((s_noBatch || b.Sync || b.Prepping) && !TimeLeft()) break;
            }
            if (queued) JobHandle.ScheduleBatchedJobs(); // start the batches queued this frame now
        }

        private void Dropped(Builder b)
        {
            if (b == m_full) m_full = null;
            if (b == m_mend) { m_mend = null; m_stale = true; }
        }

        private void Done(Builder b)
        {
            if (b == m_full)
            {
                m_full = null;
                m_ready = b.Into;
                Builds++;
                AllBuilds++;
                LastBuildSeconds = Time.time - b.Started;
                LastAnySeconds = LastBuildSeconds;
                if (VLog.On) Plugin.Log.LogInfo($"[Villagers] settlement map at {S.Center:F0}: {Text} (took {LastBuildSeconds:0.0} s)");
            }
            else if (b == m_mend)
            {
                m_mend = null;
                Patches++;
                AllPatches++;
            }
        }

        private Vector3 CellCenter(int ix, int iz) => new Vector3(S.Center.x + ix * Cell, 0f, S.Center.z + iz * Cell);

        private static long ColumnKey(int ix, int iz) => ((long)ix << 32) ^ (uint)iz;
        private static int KeyX(long k) => (int)(k >> 32);
        private static int KeyZ(long k) => (int)(uint)(k & 0xffffffffL);

        private Vector3 Pos(Spot s)
        {
            Vector3 c = CellCenter(s.X, s.Z);
            c.y = s.Y;
            return c;
        }

        private static readonly Dictionary<int, byte> s_kindOf = new Dictionary<int, byte>(); // 0.100.7: 1 piece, 2 door

        /// <summary>0.100.7: what a collider is part of (1 a piece, 2 a door), looked up once per collider.</summary>
        private static byte KindOf(int id, Collider c)
        {
            if (s_kindOf.TryGetValue(id, out byte kind)) return kind;
            if (c == null) return 0;
            kind = (byte)((c.GetComponentInParent<Piece>() != null ? 1 : 0) | (c.GetComponentInParent<Door>() != null ? 2 : 0));
            if (s_kindOf.Count > 300000) s_kindOf.Clear();
            s_kindOf[id] = kind;
            return kind;
        }

        /// <summary>A batched hit's kind, fetching its collider only when not known yet.</summary>
        private static byte KindOf(RaycastHit h) =>
            s_kindOf.TryGetValue(h.colliderInstanceID, out byte kind) ? kind : KindOf(h.colliderInstanceID, h.collider);

        private static QueryParameters Query => new QueryParameters(Mover.SolidMask, false, QueryTriggerInteraction.Ignore, false);

        /// <summary>
        /// 0.101.0: one build of a whole map, or one mend of some columns of the map in use. Samples its columns, then links
        /// the spots, then freezes the result into a new snapshot. In a mend, spots of the columns redone stay in the list
        /// unreachable, so nothing else's numbering changes; the next whole build tidies them away.
        /// </summary>
        private sealed class Builder
        {
            public SettlementMap Map;
            public Data Into;
            public Graph Base;            // a mend: the snapshot it starts from
            public int BaseCount;
            public bool[] Dead;           // a mend: base spots of the columns redone
            public HashSet<long> Cols;    // a mend: the columns redone (null: a whole build)
            public readonly List<long> Todo = new List<long>();
            public int NextCol;
            public readonly List<Spot> NewSpots = new List<Spot>();
            public readonly Dictionary<long, ColRange> NewCols = new Dictionary<long, ColRange>();
            public readonly List<int> LinkFrom = new List<int>();
            public int NextLink;
            public bool Linking, Sync;
            // 0.124.4 test: which part of the build the next step is
            public string Phase => Prepping ? "reading the pieces" : !Linking ? (Sync ? "column checks (one at a time)" : "column checks")
                : NextLink < LinkFrom.Count || m_linkPending ? "linking spots" : m_freeze == 0 ? "ladders, then handing the snapshot off"
                : m_freeze == 1 ? "waiting for the snapshot" : "swapping the new map in";
            public float Started;
            // 0.118.0: a whole build's first pass over the pieces (heights and ladders), spread over frames.
            public bool Prepping;
            public List<Piece> PrepPieces;
            public int PrepI;
            public float PrepTop, PrepBottom;
            // Ways found (one-way each; a two-way link is two of them).
            private readonly List<int> m_ef = new List<int>(), m_et = new List<int>();
            private readonly List<float> m_el = new List<float>(), m_ex = new List<float>();
            private readonly List<byte> m_ek = new List<byte>();
            private int m_stairs, m_doors, m_drops;

            public static Builder ForBuild(SettlementMap map, Data d)
            {
                var b = new Builder { Map = map, Into = d, Started = Time.time };
                int h = map.m_half;
                for (int iz = -h; iz <= h; iz++)
                    for (int ix = -h; ix <= h; ix++)
                        if (ix * ix + iz * iz <= h * h) b.Todo.Add(ColumnKey(ix, iz));
                return b;
            }

            public static Builder ForMend(SettlementMap map, Data d, HashSet<long> cols)
            {
                Graph g = d.G;
                var b = new Builder { Map = map, Into = d, Base = g, BaseCount = g.Count, Cols = cols, Started = Time.time };
                b.Dead = new bool[g.Count];
                foreach (long k in cols)
                {
                    b.Todo.Add(k);
                    if (d.ByColumn.TryGetValue(k, out ColRange r))
                        for (int i = r.Start; i < r.Start + r.Count; i++) b.Dead[i] = true;
                }
                return b;
            }

            /// <summary>Back to the start, to do it again one check at a time.</summary>
            public void Restart()
            {
                NextCol = 0; NextLink = 0; Linking = false; Sync = true;
                m_freeze = 0; m_freezeGen++; m_frozen = null; // 0.109.3: a freeze under way is ignored
                NewSpots.Clear(); NewCols.Clear(); LinkFrom.Clear();
                m_ef.Clear(); m_et.Clear(); m_el.Clear(); m_ex.Clear(); m_ek.Clear();
                m_stairs = m_doors = m_drops = 0;
            }

            public Spot SpotAt(int i) => i < BaseCount ? Base.Spots[i] : NewSpots[i - BaseCount];

            /// <summary>The spots of a column: redone ones from this build, the rest (in a mend) from the map in use.</summary>
            public bool ColumnOf(long key, out ColRange r)
            {
                if (Cols == null || Cols.Contains(key)) return NewCols.TryGetValue(key, out r);
                return Into.ByColumn.TryGetValue(key, out r);
            }

            // ---------- sampling, batched ----------

            private struct Candidate { public Vector3 Point; public bool Piece; public Collider Collider; public bool Room; }
            private readonly List<Candidate> m_cands = new List<Candidate>();
            private readonly List<int> m_candCols = new List<int>(); // per column of the batch: first candidate, count
            private readonly List<long> m_batchKeys = new List<long>();

            private const int ChunkCols = 2048, MaxHits = 16, ChunkSpots = 1024, OpenHits = 4;

            private NativeArray<RaycastCommand> m_rayCmds;
            private NativeArray<RaycastHit> m_rayHits;
            private JobHandle m_rayJob;
            private bool m_rayPending;
            private NativeArray<OverlapCapsuleCommand> m_capCmds;
            private NativeArray<ColliderHit> m_capHits;
            private JobHandle m_capJob;
            private bool m_capPending;
            private readonly List<Candidate> m_capCands = new List<Candidate>();
            private readonly List<int> m_capCandCols = new List<int>();
            private readonly List<long> m_capKeys = new List<long>();

            // ---------- linking ----------

            private struct PairRef { public int A, B; public bool Drop; }
            private struct Pair { public int A, B; public bool Drop; public int Multi, Single; public float MidY; }
            private readonly List<PairRef> m_found = new List<PairRef>();
            private readonly List<Pair> m_pairs = new List<Pair>();
            private NativeArray<RaycastCommand> m_openCmds, m_oneCmds;
            private NativeArray<RaycastHit> m_openHits, m_oneHits;
            private JobHandle m_openJob, m_oneJob;
            private bool m_linkPending;

            private static readonly RaycastHit[] s_sorted = new RaycastHit[64];

            /// <summary>One frame of the batched way: read what's back, queue what's next. False when finished.</summary>
            // 0.120.1: how many columns and spots go in one batch, sized from how long the last ones took on the main thread
            // (reading each hit's kind, the paved-ground check per spot, the pairs). A fixed 2,048 columns took over 100 ms in
            // one frame the first time a settlement of 10,000 pieces was built.
            private int m_chunkCols = 256, m_chunkSpots = 256, m_lastN;
            private bool m_lastLink;

            public bool StepBatched()
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                bool more = StepBatchedOnce();
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (more && m_lastN > 0 && ms > 0.05)
                {
                    double per = ms / m_lastN;
                    int want = (int)(Math.Max(0.5, s_tickMs) / per);
                    if (m_lastLink) m_chunkSpots = Math.Max(32, Math.Min(ChunkSpots, want));
                    else m_chunkCols = Math.Max(64, Math.Min(ChunkCols, want));
                }
                return more;
            }

            private bool StepBatchedOnce()
            {
                if (m_capPending) { m_capJob.Complete(); BatchesRun++; CommitCapsules(); }
                if (m_rayPending) { m_rayJob.Complete(); BatchesRun++; ReadRays(); ScheduleCapsules(); }
                if (!Linking)
                {
                    if (NextCol < Todo.Count) { ScheduleRays(); return true; }
                    if (m_rayPending || m_capPending) return true;
                    StartLinking();
                }
                if (m_linkPending) { m_openJob.Complete(); m_oneJob.Complete(); BatchesRun++; ReadLinks(); }
                if (NextLink < LinkFrom.Count) { ScheduleLinks(); return true; }
                if (m_linkPending) return true;
                return FinishStep(); // 0.109.3
            }

            private void ScheduleRays()
            {
                SettlementMap M = Map;
                int n = Math.Min(m_chunkCols, Todo.Count - NextCol);
                m_lastN = n; m_lastLink = false;
                m_batchKeys.Clear();
                m_rayCmds = new NativeArray<RaycastCommand>(n, Allocator.TempJob);
                m_rayHits = new NativeArray<RaycastHit>(n * MaxHits, Allocator.TempJob);
                m_rayPending = true;
                QueryParameters q = Query;
                float dist = M.m_top - M.m_bottom;
                for (int k = 0; k < n; k++)
                {
                    long key = Todo[NextCol + k];
                    m_batchKeys.Add(key);
                    Vector3 c = M.CellCenter(KeyX(key), KeyZ(key));
                    m_rayCmds[k] = new RaycastCommand(new Vector3(c.x, M.m_top, c.z), Vector3.down, q, dist);
                }
                NextCol += n;
                m_rayJob = RaycastCommand.ScheduleBatch(m_rayCmds, m_rayHits, 32, MaxHits, default(JobHandle));
            }

            /// <summary>The rays down each column are back: the surfaces worth a look, each needing a check for room.</summary>
            private void ReadRays()
            {
                m_rayPending = false;
                m_cands.Clear();
                m_candCols.Clear();
                float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : -10000f;
                try
                {
                    for (int k = 0; k < m_batchKeys.Count; k++)
                    {
                        int n = 0;
                        for (int h = 0; h < MaxHits; h++)
                        {
                            RaycastHit hit = m_rayHits[k * MaxHits + h];
                            if (hit.colliderInstanceID == 0) break; // 0.106.1: the first empty result ends the ray's hits
                            s_sorted[n++] = hit;
                        }
                        if (n == MaxHits)
                        {
                            // 0.106.1: the ray hit more than it could hold, and the ones dropped may be the floor or the
                            // ground. Ask again for this column alone, with room for 64 as the one-at-a-time way has.
                            Vector3 c = Map.CellCenter(KeyX(m_batchKeys[k]), KeyZ(m_batchKeys[k]));
                            n = Physics.RaycastNonAlloc(new Vector3(c.x, Map.m_top, c.z), Vector3.down, s_sorted, Map.m_top - Map.m_bottom,
                                Mover.SolidMask, QueryTriggerInteraction.Ignore);
                            Overflows++;
                        }
                        SortByDistance(s_sorted, n);
                        int first = m_cands.Count;
                        for (int h = 0; h < n; h++)
                        {
                            RaycastHit hit = s_sorted[h];
                            byte kind = KindOf(hit);
                            bool piece = (kind & 1) != 0;
                            if (hit.normal.y >= 0.64f && hit.point.y > water - 0.6f && (kind & 2) == 0)
                                m_cands.Add(new Candidate { Point = hit.point, Piece = piece, Collider = hit.collider });
                            if (!piece) break; // the ground: nothing below it counts
                        }
                        m_candCols.Add(first);
                        m_candCols.Add(m_cands.Count - first);
                    }
                }
                finally { m_rayCmds.Dispose(); m_rayHits.Dispose(); }
            }

            private static void SortByDistance(RaycastHit[] a, int n)
            {
                for (int i = 1; i < n; i++)
                {
                    RaycastHit x = a[i];
                    int j = i - 1;
                    while (j >= 0 && a[j].distance > x.distance) { a[j + 1] = a[j]; j--; }
                    a[j + 1] = x;
                }
            }

            private void ScheduleCapsules()
            {
                // Hand the candidates over to the capsule batch (the ray lists are reused for the next batch).
                m_capCands.Clear(); m_capCands.AddRange(m_cands);
                m_capCandCols.Clear(); m_capCandCols.AddRange(m_candCols);
                m_capKeys.Clear(); m_capKeys.AddRange(m_batchKeys);
                int n = m_capCands.Count;
                if (n == 0) { CommitColumns(); return; }
                m_capCmds = new NativeArray<OverlapCapsuleCommand>(n, Allocator.TempJob);
                m_capHits = new NativeArray<ColliderHit>(n, Allocator.TempJob);
                m_capPending = true;
                QueryParameters q = Query;
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = m_capCands[i].Point;
                    m_capCmds[i] = new OverlapCapsuleCommand(p + Vector3.up * (BodyRadius + 0.2f), p + Vector3.up * 1.7f, BodyRadius, q);
                }
                m_capJob = OverlapCapsuleCommand.ScheduleBatch(m_capCmds, m_capHits, 32, 1, default(JobHandle));
            }

            private void CommitCapsules()
            {
                m_capPending = false;
                try
                {
                    for (int i = 0; i < m_capCands.Count; i++)
                    {
                        Candidate c = m_capCands[i];
                        c.Room = m_capHits[i].instanceID == 0;
                        m_capCands[i] = c;
                    }
                }
                finally { m_capCmds.Dispose(); m_capHits.Dispose(); }
                CommitColumns();
            }

            /// <summary>Each column's surfaces, top down: one with room, well below the last kept, is a spot.</summary>
            private void CommitColumns()
            {
                for (int k = 0; k < m_capKeys.Count; k++)
                {
                    int first = m_capCandCols[k * 2], count = m_capCandCols[k * 2 + 1];
                    float lastY = float.MaxValue;
                    int start = BaseCount + NewSpots.Count;
                    long key = m_capKeys[k];
                    for (int i = first; i < first + count; i++)
                    {
                        Candidate c = m_capCands[i];
                        if (!c.Room || lastY - c.Point.y <= 0.3f) continue;
                        AddSpot(key, c.Point, c.Piece, c.Collider);
                        lastY = c.Point.y;
                    }
                    int added = BaseCount + NewSpots.Count - start;
                    if (added > 0) NewCols[key] = new ColRange { Start = start, Count = added };
                }
                m_capKeys.Clear();
            }

            private void AddSpot(long key, Vector3 p, bool piece, Collider col)
            {
                bool path = col != null && PathGround.IsPath(col, p);
                NewSpots.Add(new Spot { X = KeyX(key), Z = KeyZ(key), Y = p.y, Piece = piece, Path = path });
            }

            private void StartLinking()
            {
                Linking = true;
                NextLink = 0;
                LinkFrom.Clear();
                for (int i = 0; i < NewSpots.Count; i++) LinkFrom.Add(BaseCount + i);
                if (Cols != null)
                {
                    // The ring round the columns redone: ways from there into them are made again too.
                    var ring = new HashSet<long>();
                    foreach (long k in Cols)
                        for (int dx = -1; dx <= 1; dx++)
                            for (int dz = -1; dz <= 1; dz++)
                            {
                                long n = ColumnKey(KeyX(k) + dx, KeyZ(k) + dz);
                                if (!Cols.Contains(n)) ring.Add(n);
                            }
                    foreach (long k in ring)
                        if (Into.ByColumn.TryGetValue(k, out ColRange r))
                            for (int i = r.Start; i < r.Start + r.Count; i++) LinkFrom.Add(i);
                }
            }

            private static readonly int[,] s_dirs = { { 1, 0 }, { 0, 1 }, { 1, 1 }, { 1, -1 } };

            /// <summary>
            /// Every neighbouring pair from spot i that could be a way (looking one way round, so each pair comes once), with
            /// whether it's a drop, added to m_found. In a mend only pairs with a redone spot in them.
            /// </summary>
            private void CollectPairs(int i)
            {
                Spot a = SpotAt(i);
                float maxRise = MaxRise, safeDrop = VillagerConfig.SafeDrop.Value;
                for (int k = 0; k < 4; k++)
                {
                    if (!ColumnOf(ColumnKey(a.X + s_dirs[k, 0], a.Z + s_dirs[k, 1]), out ColRange col)) continue;
                    for (int j = col.Start; j < col.Start + col.Count; j++)
                    {
                        if (Cols != null && i < BaseCount && j < BaseCount) continue; // 0.97.0: both kept as they were
                        float dy = SpotAt(j).Y - a.Y;
                        if (Mathf.Abs(dy) > maxRise)
                        {
                            if (Mathf.Abs(dy) <= safeDrop) m_found.Add(new PairRef { A = i, B = j, Drop = true }); // 0.48.0: a way down only
                            continue;
                        }
                        m_found.Add(new PairRef { A = i, B = j });
                    }
                }
            }

            private void ScheduleLinks()
            {
                SettlementMap M = Map;
                m_found.Clear();
                int end = Math.Min(LinkFrom.Count, NextLink + m_chunkSpots);
                m_lastN = end - NextLink; m_lastLink = true;
                for (int n = NextLink; n < end; n++) CollectPairs(LinkFrom[n]);
                NextLink = end;
                m_pairs.Clear();
                int multi = 0, single = 0;
                foreach (PairRef f in m_found)
                {
                    var p = new Pair { A = f.A, B = f.B, Drop = f.Drop, Multi = -1, Single = -1 };
                    if (f.Drop) { p.Single = single; single += 3; }
                    else
                    {
                        p.Multi = multi; multi += 2;
                        if (Mathf.Abs(SpotAt(f.B).Y - SpotAt(f.A).Y) > Step) { p.Single = single; single++; }
                    }
                    m_pairs.Add(p);
                }
                m_openCmds = new NativeArray<RaycastCommand>(Math.Max(1, multi), Allocator.TempJob);
                m_openHits = new NativeArray<RaycastHit>(Math.Max(1, multi) * OpenHits, Allocator.TempJob);
                m_oneCmds = new NativeArray<RaycastCommand>(Math.Max(1, single), Allocator.TempJob);
                m_oneHits = new NativeArray<RaycastHit>(Math.Max(1, single), Allocator.TempJob);
                m_linkPending = true;
                QueryParameters q = Query;
                for (int k = 0; k < m_pairs.Count; k++)
                {
                    Pair p = m_pairs[k];
                    Vector3 pa = M.Pos(SpotAt(p.A)), pb = M.Pos(SpotAt(p.B));
                    if (p.Drop)
                    {
                        Vector3 hi = pa.y > pb.y ? pa : pb, lo = pa.y > pb.y ? pb : pa;
                        Vector3 over = new Vector3(lo.x, hi.y, lo.z);
                        m_oneCmds[p.Single] = Ray(hi + Vector3.up * 0.6f, over + Vector3.up * 0.6f, q);
                        m_oneCmds[p.Single + 1] = Ray(hi + Vector3.up * 1.4f, over + Vector3.up * 1.4f, q);
                        Vector3 top = over + Vector3.up * 0.6f;
                        m_oneCmds[p.Single + 2] = new RaycastCommand(top, Vector3.down, q, Mathf.Max(0.01f, top.y - (lo.y + 0.6f)));
                        continue;
                    }
                    m_openCmds[p.Multi] = Ray(pa + Vector3.up * 0.6f, pb + Vector3.up * 0.6f, q);
                    m_openCmds[p.Multi + 1] = Ray(pa + Vector3.up * 1.4f, pb + Vector3.up * 1.4f, q);
                    if (p.Single >= 0)
                    {
                        // Halfway between, the surface should be about halfway up: a stair or ramp, not a ledge.
                        Vector3 mid = (pa + pb) * 0.5f;
                        p.MidY = mid.y;
                        m_pairs[k] = p;
                        m_oneCmds[p.Single] = new RaycastCommand(new Vector3(mid.x, Mathf.Max(pa.y, pb.y) + 0.6f, mid.z), Vector3.down, q, Mathf.Abs(pa.y - pb.y) + 1.2f);
                    }
                }
                m_openJob = RaycastCommand.ScheduleBatch(m_openCmds, m_openHits, 32, OpenHits, default(JobHandle));
                m_oneJob = RaycastCommand.ScheduleBatch(m_oneCmds, m_oneHits, 32, 1, default(JobHandle));
            }

            private static RaycastCommand Ray(Vector3 from, Vector3 to, QueryParameters q)
            {
                Vector3 d = to - from;
                float len = d.magnitude;
                return new RaycastCommand(from, len > 0f ? d / len : Vector3.forward, q, len);
            }

            private void ReadLinks()
            {
                m_linkPending = false;
                try
                {
                    foreach (Pair p in m_pairs)
                    {
                        if (p.Drop)
                        {
                            if (m_oneHits[p.Single].colliderInstanceID != 0 || m_oneHits[p.Single + 1].colliderInstanceID != 0
                                || m_oneHits[p.Single + 2].colliderInstanceID != 0) continue;
                            AddDrop(p.A, p.B);
                            continue;
                        }
                        if (p.Single >= 0)
                        {
                            RaycastHit h = m_oneHits[p.Single];
                            if (h.colliderInstanceID == 0 || Mathf.Abs(h.point.y - p.MidY) >= 0.35f) continue; // a ledge, not stairs
                        }
                        bool open = true, door = false;
                        for (int r = 0; r < 2 && open; r++)
                            for (int h = 0; h < OpenHits; h++)
                            {
                                RaycastHit hit = m_openHits[(p.Multi + r) * OpenHits + h];
                                if (hit.colliderInstanceID == 0) break; // 0.106.1: the first empty result ends the ray's hits
                                if ((KindOf(hit) & 2) != 0)
                                {
                                    door = true;
                                    // 0.106.1: every slot a door, so a wall may have been left out: check this pair again.
                                    if (h == OpenHits - 1) { Overflows++; open = Open(Map.Pos(SpotAt(p.A)), Map.Pos(SpotAt(p.B)), out door); r = 2; break; }
                                    continue;
                                }
                                open = false;
                                break;
                            }
                        if (open) AddLink(p.A, p.B, door);
                    }
                }
                finally { m_openCmds.Dispose(); m_openHits.Dispose(); m_oneCmds.Dispose(); m_oneHits.Dispose(); }
            }

            // ---------- one check at a time (the fallback) ----------

            private static readonly RaycastHit[] s_hits = new RaycastHit[64];
            private static readonly RaycastHit[] s_wall = new RaycastHit[16];
            private static readonly float[] s_heights = { 0.6f, 1.4f };

            public bool StepSync()
            {
                SettlementMap M = Map;
                float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : -10000f;
                while (!Linking)
                {
                    if (NextCol >= Todo.Count) { StartLinking(); break; }
                    if (!TimeLeft()) return true;
                    for (int n = 0; n < 20 && NextCol < Todo.Count; n++) SampleSync(M, Todo[NextCol++], water);
                }
                while (NextLink < LinkFrom.Count)
                {
                    if (!TimeLeft()) return true;
                    m_found.Clear();
                    for (int n = 0; n < 10 && NextLink < LinkFrom.Count; n++) CollectPairs(LinkFrom[NextLink++]);
                    foreach (PairRef f in m_found)
                    {
                        Vector3 pa = M.Pos(SpotAt(f.A)), pb = M.Pos(SpotAt(f.B));
                        if (f.Drop)
                        {
                            bool down = pb.y < pa.y;
                            if (DropOpen(down ? pa : pb, down ? pb : pa)) AddDrop(f.A, f.B);
                            continue;
                        }
                        if (Mathf.Abs(pb.y - pa.y) > Step && !SlopeBetween(pa, pb)) continue;
                        if (Open(pa, pb, out bool door)) AddLink(f.A, f.B, door);
                    }
                }
                return FinishStep(); // 0.109.3
            }

            private void SampleSync(SettlementMap M, long key, float water)
            {
                Vector3 c = M.CellCenter(KeyX(key), KeyZ(key));
                int n = Physics.RaycastNonAlloc(new Vector3(c.x, M.m_top, c.z), Vector3.down, s_hits, M.m_top - M.m_bottom, Mover.SolidMask, QueryTriggerInteraction.Ignore);
                if (n == 0) return;
                SortByDistance(s_hits, n);
                float lastY = float.MaxValue;
                int start = BaseCount + NewSpots.Count;
                for (int i = 0; i < n; i++)
                {
                    RaycastHit h = s_hits[i];
                    byte kind = KindOf(h.collider.GetInstanceID(), h.collider);
                    bool piece = (kind & 1) != 0;
                    if (h.normal.y >= 0.64f && h.point.y > water - 0.6f && lastY - h.point.y > 0.3f && (kind & 2) == 0
                        && !Physics.CheckCapsule(h.point + Vector3.up * (BodyRadius + 0.2f), h.point + Vector3.up * 1.7f, BodyRadius, Mover.SolidMask, QueryTriggerInteraction.Ignore))
                    {
                        AddSpot(key, h.point, piece, h.collider);
                        lastY = h.point.y;
                    }
                    if (!piece) break; // the ground: nothing below it counts
                }
                int added = BaseCount + NewSpots.Count - start;
                if (added > 0) NewCols[key] = new ColRange { Start = start, Count = added };
            }

            /// <summary>No wall between two spots at knee and chest height. Doors don't count: villagers open them.</summary>
            private static bool Open(Vector3 a, Vector3 b, out bool door)
            {
                door = false;
                foreach (float h in s_heights)
                {
                    Vector3 from = a + Vector3.up * h, to = b + Vector3.up * h;
                    Vector3 d = to - from;
                    int n = Physics.RaycastNonAlloc(from, d.normalized, s_wall, d.magnitude, Mover.SolidMask, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                    {
                        if ((KindOf(s_wall[i].collider.GetInstanceID(), s_wall[i].collider) & 2) != 0) { door = true; continue; }
                        return false;
                    }
                }
                return true;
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

            /// <summary>0.48.0: room to step off the edge at the top, and nothing in the way of the fall.</summary>
            private static bool DropOpen(Vector3 hi, Vector3 lo)
            {
                Vector3 over = new Vector3(lo.x, hi.y, lo.z);
                foreach (float h in s_heights)
                {
                    Vector3 a = hi + Vector3.up * h, b = over + Vector3.up * h;
                    if (Physics.Raycast(a, (b - a).normalized, (b - a).magnitude, Mover.SolidMask, QueryTriggerInteraction.Ignore)) return false;
                }
                Vector3 top = over + Vector3.up * 0.6f, bottom = lo + Vector3.up * 0.6f;
                return !Physics.Raycast(top, Vector3.down, top.y - bottom.y, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            }

            // ---------- ways ----------

            private void AddWay(int from, int to, byte kind, float extra)
            {
                SettlementMap M = Map;
                Vector3 a = M.Pos(SpotAt(from)), b = M.Pos(SpotAt(to));
                m_ef.Add(from); m_et.Add(to);
                m_el.Add(Vector3.Distance(a, b));
                m_ex.Add(extra + (Mathf.Abs(b.y - a.y) > 0.2f ? 0.3f * Cell : 0f));
                m_ek.Add(kind);
            }

            private void AddLink(int i, int j, bool door)
            {
                Spot a = SpotAt(i), b = SpotAt(j);
                byte kind = Mathf.Abs(b.Y - a.Y) > 0.2f ? KStairs : KLevel;
                AddWay(i, j, kind, 0f);
                AddWay(j, i, kind, 0f);
                if (kind == KStairs && (a.Piece || b.Piece)) m_stairs++;
                if (door) m_doors++;
            }

            private void AddDrop(int i, int j)
            {
                bool down = SpotAt(j).Y < SpotAt(i).Y;
                AddWay(down ? i : j, down ? j : i, KDrop, 1f); // 0.48.0: a drop costs a little
                m_drops++;
            }

            /// <summary>0.47.0: each ladder joins the spot at its foot to the spot at its top, both ways. Whole builds only.</summary>
            private void LinkLadders()
            {
                Data d = Into;
                for (int k = 0; k < d.Ladders.Count; k++)
                {
                    int a = NearestFree(d.Ladders[k].Key, 1.5f), b = NearestFree(d.Ladders[k].Value, 1.2f);
                    if (a < 0 || b < 0 || a == b || Mathf.Abs(SpotAt(a).Y - SpotAt(b).Y) < 1f) continue;
                    bool up = SpotAt(b).Y > SpotAt(a).Y;
                    // 0.47.0: stairs first when both go; going down a ladder costs like a drop too.
                    AddWay(a, b, KLadder, 2f + (up ? 0f : 1f));
                    AddWay(b, a, KLadder, 2f + (up ? 1f : 0f));
                    d.LadderLink[PairKey(a, b)] = k;
                    d.LadderLink[PairKey(b, a)] = k;
                    d.LadderLinks++;
                }
            }

            /// <summary>The nearest spot within 2 m that is about level with a point (linked or not: a ladder top may be a lone ledge).</summary>
            private int NearestFree(Vector3 p, float up)
            {
                SettlementMap M = Map;
                int cx = Mathf.RoundToInt((p.x - M.S.Center.x) / Cell), cz = Mathf.RoundToInt((p.z - M.S.Center.z) / Cell);
                int best = -1;
                float bestD = 4f;
                int w = Squares(2f);
                for (int dx = -w; dx <= w; dx++)
                    for (int dz = -w; dz <= w; dz++)
                    {
                        if (!ColumnOf(ColumnKey(cx + dx, cz + dz), out ColRange col)) continue;
                        for (int i = col.Start; i < col.Start + col.Count; i++)
                        {
                            Vector3 q = M.Pos(SpotAt(i));
                            float dy = q.y - p.y;
                            if (dy < -1.2f || dy > up) continue;
                            float dist = (q - p).sqrMagnitude;
                            if (dist < bestD) { bestD = dist; best = i; }
                        }
                    }
                return best;
            }

            // ---------- freezing ----------

            // 0.109.3: the new snapshot is put together on a pool thread (it only reads the old snapshot, which never
            // changes, and this builder's own lists, which are finished): copying some 35,000 spots and their ways and
            // finding the joined-up parts took tens of milliseconds in one frame. The main thread then swaps it in.
            private volatile int m_freeze; // 0 not started, 1 under way, 2 done, 3 failed
            private int m_freezeGen;
            private Graph m_frozen;
            private string m_freezeError;

            /// <summary>False once the new snapshot is in use; true while it's still being put together.</summary>
            private bool FinishStep()
            {
                if (m_freeze == 0)
                {
                    if (Cols == null && VillagerConfig.Ladders.Value) LinkLadders(); // 0.47.0 (reads the map's columns: main thread)
                    m_freeze = 1;
                    int gen = ++m_freezeGen;
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        Graph g = null;
                        string error = null;
                        Dictionary<long, ColRange> cols = null;
                        int paths = 0, floors = 0;
                        try { g = Freeze(out cols, out paths, out floors); }
                        catch (Exception e) { error = e.Message; }
                        if (gen != m_freezeGen) return; // started over meanwhile
                        m_swapCols = cols; m_swapPaths = paths; m_swapFloors = floors; // 0.124.4
                        m_frozen = g;
                        m_freezeError = error;
                        m_freeze = error == null ? 2 : 3;
                    });
                    return true;
                }
                if (m_freeze == 1) return true;
                if (m_freeze == 3) throw new Exception("couldn't put the map together: " + m_freezeError);
                Swap(m_frozen);
                m_frozen = null;
                return false;
            }

            /// <summary>Pool thread: the new snapshot from the old one's kept ways and this builder's new ones.</summary>
            private Graph Freeze(out Dictionary<long, ColRange> cols, out int paths, out int floors)
            {
                int n = BaseCount + NewSpots.Count;
                var g = new Graph { Count = n, Spots = new Spot[n], Off = new int[n + 1] };
                if (Base != null) Array.Copy(Base.Spots, g.Spots, BaseCount);
                for (int i = 0; i < NewSpots.Count; i++) g.Spots[BaseCount + i] = NewSpots[i];
                // Count the ways out of each spot: the kept ones of the old snapshot, then the new.
                int[] deg = new int[n];
                if (Base != null)
                    for (int i = 0; i < BaseCount; i++)
                    {
                        if (Dead[i]) continue;
                        for (int e = Base.Off[i]; e < Base.Off[i + 1]; e++) if (!Dead[Base.To[e]]) deg[i]++;
                    }
                for (int e = 0; e < m_ef.Count; e++) deg[m_ef[e]]++;
                for (int i = 0; i < n; i++) g.Off[i + 1] = g.Off[i] + deg[i];
                int total = g.Off[n];
                g.To = new int[total]; g.Len = new float[total]; g.Extra = new float[total]; g.Kind = new byte[total];
                int[] at = deg; // reused: where each spot's next way goes
                for (int i = 0; i < n; i++) at[i] = g.Off[i];
                if (Base != null)
                    for (int i = 0; i < BaseCount; i++)
                    {
                        if (Dead[i]) continue;
                        for (int e = Base.Off[i]; e < Base.Off[i + 1]; e++)
                        {
                            int j = Base.To[e];
                            if (Dead[j]) continue;
                            int w = at[i]++;
                            g.To[w] = j; g.Len[w] = Base.Len[e]; g.Extra[w] = Base.Extra[e]; g.Kind[w] = Base.Kind[e];
                        }
                    }
                for (int e = 0; e < m_ef.Count; e++)
                {
                    int w = at[m_ef[e]]++;
                    g.To[w] = m_et[e]; g.Len[w] = m_el[e]; g.Extra[w] = m_ex[e]; g.Kind[w] = m_ek[e];
                }
                g.Part = Components(g);
                // 0.124.4: the column table and the counts for the swap, here instead of on the main thread (a whole
                // build's swap took 179 ms in one frame). Only this map's builder changes its table, and only in Swap.
                if (Cols == null) cols = new Dictionary<long, ColRange>(NewCols);
                else
                {
                    cols = new Dictionary<long, ColRange>(Into.ByColumn);
                    foreach (long k in Cols) cols.Remove(k);
                    foreach (KeyValuePair<long, ColRange> kv in NewCols) cols[kv.Key] = kv.Value;
                }
                paths = 0;
                var levels = new HashSet<int>();
                foreach (ColRange r in cols.Values)
                    for (int i = r.Start; i < r.Start + r.Count; i++)
                    {
                        if (g.Spots[i].Path) paths++;
                        if (g.Spots[i].Piece) levels.Add(Mathf.RoundToInt(g.Spots[i].Y / 2f));
                    }
                floors = levels.Count;
                return g;
            }

            private Dictionary<long, ColRange> m_swapCols;
            private int m_swapPaths, m_swapFloors;

            /// <summary>Main thread: the columns and counts brought up to date, and the new snapshot put in use.</summary>
            private void Swap(Graph g)
            {
                Data d = Into;
                d.ByColumn = m_swapCols; // 0.124.4: made on the pool thread with the snapshot
                m_swapCols = null;
                d.StairLinks += m_stairs; d.DoorLinks += m_doors; d.DropLinks += m_drops;
                d.PathSpots = m_swapPaths;
                d.Floors = m_swapFloors;
                d.G = g; // the swap: searches asked from now on use it
            }

            /// <summary>Waits for anything queued and lets go of it.</summary>
            public void Abort()
            {
                if (m_rayPending) { m_rayJob.Complete(); m_rayCmds.Dispose(); m_rayHits.Dispose(); m_rayPending = false; }
                if (m_capPending) { m_capJob.Complete(); m_capCmds.Dispose(); m_capHits.Dispose(); m_capPending = false; }
                if (m_linkPending)
                {
                    m_openJob.Complete(); m_oneJob.Complete();
                    m_openCmds.Dispose(); m_openHits.Dispose(); m_oneCmds.Dispose(); m_oneHits.Dispose();
                    m_linkPending = false;
                }
            }
        }

        /// <summary>
        /// 0.100.7: the joined-up parts of the map (links taken both ways), so a search between two parts that never meet
        /// stops at once instead of looking at every spot it can reach.
        /// </summary>
        private static int[] Components(Graph g)
        {
            int n = g.Count;
            var part = new int[n];
            for (int i = 0; i < n; i++) part[i] = i;
            for (int i = 0; i < n; i++)
                for (int e = g.Off[i]; e < g.Off[i + 1]; e++)
                {
                    int a = Root(part, i), b = Root(part, g.To[e]);
                    if (a != b) part[a < b ? b : a] = a < b ? a : b;
                }
            for (int i = 0; i < n; i++) part[i] = Root(part, i);
            return part;
        }

        private static int Root(int[] part, int x)
        {
            while (part[x] != x) { part[x] = part[part[x]]; x = part[x]; }
            return x;
        }

        private static Type s_ladderType;
        private static bool s_ladderLooked;

        // 0.118.0: which kinds of piece hold a ladder, by the piece's name, so the rest aren't searched every build.
        private static readonly Dictionary<string, bool> s_hasLadder = new Dictionary<string, bool>();

        /// <summary>
        /// The game's ladders (Ladder: use it and you're moved to its top), found by name so a game without them is fine.
        /// 0.118.0: one piece at a time, from the whole build's piece pass.
        /// </summary>
        private static void LadderOf(Data d, Piece p)
        {
            if (!s_ladderLooked)
            {
                s_ladderLooked = true;
                s_ladderType = AccessTools.TypeByName("Ladder");
            }
            if (s_ladderType == null || p == null) return;
            string kind = p.m_name ?? "";
            if (s_hasLadder.TryGetValue(kind, out bool has) && !has) return;
            Component l = p.GetComponentInChildren(s_ladderType);
            if (!has) s_hasLadder[kind] = l != null;
            if (l == null) return;
            Transform top = l is Ladder lad ? lad.m_targetPos : null; // 0.102.4: directly (was Traverse)
            if (top == null) return;
            d.Ladders.Add(new KeyValuePair<Vector3, Vector3>(l.transform.position, top.position));
            d.LadderParts.Add(l);
        }

        private static long PairKey(int a, int b) => ((long)a << 32) ^ (uint)b;

        // ---------- 0.100.8: searches on a background thread ----------
        //
        // The search only reads a frozen snapshot (Graph) and does plain arithmetic, so it runs on one worker thread of ours
        // and never costs the game's main thread a frame. The main thread asks (picks the start and goal spots), the worker
        // searches, and the mover picks the way up a frame or two later and straightens it into corners (that part casts
        // rays, so it stays on the main thread). 0.101.0: no locks: a mend makes a new snapshot instead of changing this one.

        /// <summary>One way asked for. Done once State is no longer 0.</summary>
        internal sealed class RouteTicket
        {
            internal SettlementMap Map;
            internal Data D;
            internal Graph G;
            internal int Start, Goal, Limit, Epoch;
            internal float Est, PathCost;
            internal List<int> Cells;
            internal volatile int State; // 0 waiting, 1 found, 2 no way
            internal string Error;
            public Vector3 To;
            public float AskedAt;
            public bool Done => State != 0;
            public bool Found => State == 1;
        }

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
                Graph g = d?.G;
                if (g == null) return null;
                if (Time.frameCount != s_frame) { s_frame = Time.frameCount; s_routesThisFrame = 0; }
                int queued;
                lock (s_queue) queued = s_queue.Count;
                if (s_routesThisFrame >= MaxAskPerFrame || queued >= MaxQueued) { LastBusy = true; return null; }
                s_routesThisFrame++;
                int start = Nearest(d, g, from, 0.9f, 0.6f);
                int goal = Nearest(d, g, to, 1.2f, 1.2f);
                if (start < 0 || goal < 0) { Misses++; return null; }
                float pathCost = d.PathSpots > 0 && VillagerConfig.PreferPaths.Value ? Mathf.Clamp(VillagerConfig.PathCost.Value, 0.2f, 1f) : 1f;
                var t = new RouteTicket
                {
                    Map = this, D = d, G = g, Start = start, Goal = goal, To = to, Epoch = s_epoch, AskedAt = Time.time,
                    Limit = Mathf.Min(400000, Mathf.RoundToInt(maxSteps / (Cell * Cell))),
                    PathCost = pathCost, Est = Mathf.Min(1f, pathCost) * (Cell < 0.9f ? 1.25f : 1f),
                };
                // Parts of the map that never meet: no way, at once.
                if (g.Part[start] != g.Part[goal]) { t.State = 2; Misses++; return t; }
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
                Graph g = t.G;
                List<int> cells = t.Cells;
                Routes++;
                var pts = new List<Vector3>(cells.Count);
                var keep = new List<bool>(cells.Count);
                var ladder = new List<Component>(cells.Count);
                for (int k = 0; k < cells.Count; k++)
                {
                    pts.Add(Pos(g.Spots[cells[k]]));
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
                    foreach (int c in cells) onPath.Add(g.Spots[c].Path);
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
                        t.Cells = t.Map.Search(t);
                        t.State = t.Cells != null ? 1 : 2;
                    }
                    catch (Exception e)
                    {
                        t.Error = e.Message;
                        WorkerErrors++;
                        t.State = 2;
                    }
                    SearchesAnswered++;
                    Interlocked.Add(ref s_workerTicks, System.Diagnostics.Stopwatch.GetTimestamp() - w0);
                }
            }
        }

        /// <summary>The nearest spot to a point, on its floor: at most `below` under it and `above` over it, within 2 m.</summary>
        private int Nearest(Data d, Graph g, Vector3 p, float below, float above)
        {
            int cx = Mathf.RoundToInt((p.x - S.Center.x) / Cell), cz = Mathf.RoundToInt((p.z - S.Center.z) / Cell);
            int best = -1;
            float bestD = float.MaxValue;
            int w = Squares(2f); // 0.100.7: 2 m whatever the grid
            for (int dx = -w; dx <= w; dx++)
                for (int dz = -w; dz <= w; dz++)
                {
                    if (!d.ByColumn.TryGetValue(ColumnKey(cx + dx, cz + dz), out ColRange col)) continue;
                    for (int i = col.Start; i < col.Start + col.Count; i++)
                    {
                        Spot s = g.Spots[i];
                        float dy = s.Y - p.y;
                        if (dy < -below || dy > above || g.Ways(i) == 0) continue;
                        Vector3 q = Pos(s);
                        float dist = new Vector2(q.x - p.x, q.z - p.z).sqrMagnitude + dy * dy * 4f;
                        if (dist < bestD) { bestD = dist; best = i; }
                    }
                }
            return best;
        }

        // 0.100.7: the search's working arrays, kept between searches (marked by search number instead of cleared).
        // 0.100.8: only the worker thread uses them.
        private static float[] s_g = new float[0];
        private static int[] s_came = new int[0], s_seen = new int[0], s_done = new int[0];
        private static int s_search;
        private static readonly Heap s_open = new Heap();

        /// <summary>
        /// A* over the spots. 0.100.7: arrays instead of dictionaries, the step limit scaled to the grid, and on a fine grid
        /// the estimate leans on a little (a few percent longer way, far fewer spots looked at). 0.101.0: over the snapshot's
        /// flat arrays, with each way's length and extra cost worked out when the map was made.
        /// </summary>
        private List<int> Search(RouteTicket t)
        {
            Graph d = t.G;
            int start = t.Start, goal = t.Goal;
            int n = d.Count;
            if (s_g.Length < n)
            {
                int size = Math.Max(n, s_g.Length * 2);
                s_g = new float[size]; s_came = new int[size]; s_seen = new int[size]; s_done = new int[size];
            }
            if (++s_search == int.MaxValue) { s_search = 1; Array.Clear(s_seen, 0, s_seen.Length); Array.Clear(s_done, 0, s_done.Length); }
            int mark = s_search;
            Spot[] spots = d.Spots;
            Vector3 gp = Pos(spots[goal]);
            // 0.92.0: a metre on a path costs PathCost of a metre off it, so villagers keep to paths (read on the main thread).
            float pathCost = t.PathCost, est = t.Est, mixed = (1f + pathCost) * 0.5f;
            int limit = t.Limit;
            int[] off = d.Off, to = d.To;
            float[] len = d.Len, extra = d.Extra;
            Heap open = s_open;
            open.Clear();
            s_g[start] = 0f; s_came[start] = -1; s_seen[start] = mark;
            open.Push(start, Vector3.Distance(Pos(spots[start]), gp) * est);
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
                float gc = s_g[cur];
                bool curPath = spots[cur].Path;
                for (int e = off[cur]; e < off[cur + 1]; e++)
                {
                    int nb = to[e];
                    if (s_done[nb] == mark) continue;
                    float along = len[e];
                    if (pathCost < 1f)
                    {
                        bool b = spots[nb].Path;
                        along *= curPath && b ? pathCost : curPath || b ? mixed : 1f;
                    }
                    float cost = gc + along + extra[e];
                    if (s_seen[nb] == mark && s_g[nb] <= cost) continue;
                    s_seen[nb] = mark;
                    s_g[nb] = cost;
                    s_came[nb] = cur;
                    open.Push(nb, cost + Vector3.Distance(Pos(spots[nb]), gp) * est);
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
                Graph g = d?.G;
                if (g == null) return m_full != null ? "being built" : "not built yet";
                int spots = 0;
                foreach (ColRange r in d.ByColumn.Values) spots += r.Count;
                return $"{spots} spots on {d.Floors} built floor{(d.Floors == 1 ? "" : "s")}, {d.StairLinks} stair or ramp steps, " +
                       $"{d.DoorLinks} through doors, {d.Ladders.Count} ladder{(d.Ladders.Count == 1 ? "" : "s")} ({d.LadderLinks} usable), {d.DropLinks} safe drops, {d.PathSpots} on paths; {Routes} ways found, {Misses} not" +
                       (s_noBatch ? "; checked one at a time" : "") +
                       (Overflows > 0 ? $"; {Overflows} crowded rays checked again" : "") +
                       (m_full != null ? "; a newer one is being built" : m_mend != null ? "; being mended" : "");
            }
        }

        /// <summary>0.49.0: the links within range of a point, as lines, for villager_map.</summary>
        public void Lines(Vector3 near, float range, List<Vector3> a, List<Vector3> b, List<Color> col, Color level, Color stairs, Color ladder, Color drop)
        {
            Data d = m_ready;
            Graph g = d?.G;
            if (g == null) return;
            int r = Mathf.CeilToInt(range / Cell);
            int cx = Mathf.RoundToInt((near.x - S.Center.x) / Cell), cz = Mathf.RoundToInt((near.z - S.Center.z) / Cell);
            for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                {
                    if (!d.ByColumn.TryGetValue(ColumnKey(cx + dx, cz + dz), out ColRange column)) continue;
                    for (int i = column.Start; i < column.Start + column.Count; i++)
                    {
                        Vector3 p = Pos(g.Spots[i]);
                        if (Mathf.Abs(p.y - near.y) > 8f) continue;
                        for (int e = g.Off[i]; e < g.Off[i + 1]; e++)
                        {
                            int j = g.To[e];
                            Vector3 q = Pos(g.Spots[j]);
                            bool isLadder = g.Kind[e] == KLadder, isDrop = g.Kind[e] == KDrop;
                            if (!isLadder && !isDrop && j < i) continue; // two-way links once
                            a.Add(p);
                            b.Add(isDrop || isLadder ? q : Vector3.Lerp(p, q, 0.9f));
                            col.Add(isLadder ? ladder : isDrop ? drop : g.Kind[e] == KStairs ? stairs : level);
                        }
                    }
                }
        }

        /// <summary>The ladders found (bottom, top), for 0.47.0.</summary>
        public IList<KeyValuePair<Vector3, Vector3>> Ladders => m_ready != null ? m_ready.Ladders : (IList<KeyValuePair<Vector3, Vector3>>)Array.Empty<KeyValuePair<Vector3, Vector3>>();
    }
}
