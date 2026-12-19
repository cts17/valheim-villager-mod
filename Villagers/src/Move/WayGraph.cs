using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace Villagers
{
    /// <summary>
    /// The way graph: a small map of the places that matter for getting around buildings, laid over the walking map
    /// (navmesh), so long trips and trips through doors and up stairs are planned from a few hundred points instead of
    /// searched step by step.
    ///
    /// Points (nodes):
    /// - both sides of every door (1 m in front and 1 m behind it, on the floor), joined by a door crossing;
    /// - the foot and top of every stair and ladder near villagers (the ends NavLinks finds; also the ones the walking
    ///   map couldn't take), joined by a climb;
    /// - every settlement stone and building sign, as places villagers often go to and from.
    /// Ways between points (edges) are found a little each frame: a straight walk when the floor carries it the whole way
    /// (looked at with rays, so it also works upstairs where the walking map has gaps), otherwise one search on the
    /// villager walking map. Each way keeps its corners, so following it needs no search at all.
    ///
    /// Planning a trip looks at the graph only (an A* over the points): doors closed to villagers, locked or behind
    /// someone else's ward are left out for the villager asking, and a way someone got stuck on counts four times as
    /// long for two minutes (and is dropped after three times). The mover walks to the first point, follows the ways,
    /// and searches the last stretch from the last point as usual. When the graph has no way (or only a silly one), the
    /// trip goes on exactly as before: the walking map, then the settlement map.
    ///
    /// The door list also serves the mover's doorway line-up (no physics query every steer).
    /// Nothing is saved or sent: each game builds its own graph around the villagers it runs. Our own code.
    /// </summary>
    internal static class WayGraph
    {
        internal enum NodeKind : byte { DoorSide, StairEnd, LadderEnd, Banner, Sign }
        internal enum EdgeKind : byte { Walk, Door, Stairs, Ladder }

        internal sealed class Node
        {
            public int Id;
            public Vector3 Pos;
            public NodeKind Kind;
            public int Owner;                  // instance id of the door, stair, ladder, stone or sign it belongs to
            public int Pair = -1;              // the other end of its door or climb
            public readonly List<int> Edges = new List<int>();
            public long Cell;
            public bool Queued;
            public float LinkAfter;            // not looked at for ways again before this
            public int Rounds;                 // times it looked and found fewer than two ways (looks again later, a few times)
        }

        internal sealed class Edge
        {
            public int Id;
            public int A, B;
            public EdgeKind Kind;
            public float Len;                  // what it costs: metres, plus a little for doors and climbs
            public readonly List<Vector3> Corners = new List<Vector3>(); // from A to B, without A, with B
            public Door Door;                  // a door crossing: the door
            public Ladder Ladder;              // a ladder climb: the ladder
            public List<Door> Through;         // a walk that passes a doorway on the way (null: none)
            public float BadUntil;
            public int Fails;
        }

        internal sealed class DoorRec
        {
            public Door Door;
            public Vector3 C, N;               // bottom middle of the frame, and its facing (flat)
            public long Cell;
            public int In = -1, Out = -1;      // its two side nodes, once placed
            public int Tries;
            public float Next;
        }

        /// <summary>A planned trip, filled by Route (reused by each mover).</summary>
        internal sealed class Plan
        {
            public readonly List<Vector3> Pts = new List<Vector3>();
            public readonly List<Component> LadderAt = new List<Component>(); // entry i: ladder from Pts[i] to Pts[i+1]
            public readonly List<int> EdgeAt = new List<int>();               // entry i: the way that arrives at Pts[i]
            public bool EntryStraight;   // the first point is a straight walk from the start
            public bool ExitStraight;    // the goal is a straight walk from the last point (and is the last of Pts)
            public float Cost;
            public int Ways;
            public void Clear() { Pts.Clear(); LadderAt.Clear(); EdgeAt.Clear(); EntryStraight = ExitStraight = false; Cost = 0f; Ways = 0; }
        }

        // ---------- what's kept ----------

        private const float Cell = 8f;
        private const int MaxNodes = 4000;
        private const int MaxLinksPerNode = 8;
        private const float WalkRange = 16f;      // straight walks are looked at up to this far
        private const float EntryRange = 24f;     // a trip's start and goal join points this close
        private const float NearVillagers = 80f;  // ways are only looked for this close to a villager this game runs
        private const float BadSeconds = 120f;

        private static readonly List<Node> s_nodes = new List<Node>();    // by id; null where one was removed
        private static readonly List<Edge> s_edges = new List<Edge>();    // by id; null where one was removed
        private static readonly Stack<int> s_freeNodes = new Stack<int>();
        private static readonly Stack<int> s_freeEdges = new Stack<int>();
        private static readonly Dictionary<long, List<int>> s_cells = new Dictionary<long, List<int>>();
        private static readonly Dictionary<int, DoorRec> s_doors = new Dictionary<int, DoorRec>();       // by door instance id
        private static readonly Dictionary<long, List<DoorRec>> s_doorCells = new Dictionary<long, List<DoorRec>>();
        private static readonly Dictionary<int, int> s_lifts = new Dictionary<int, int>();             // stair or ladder piece -> its first node
        private static readonly Dictionary<int, Component> s_liftOwner = new Dictionary<int, Component>();
        private static readonly Dictionary<int, int> s_spots = new Dictionary<int, int>();             // stone or sign -> node
        private static readonly Dictionary<int, Component> s_spotOwner = new Dictionary<int, Component>();
        private static readonly List<Piece> s_newDoors = new List<Piece>();
        private static readonly Queue<int> s_queue = new Queue<int>();
        private static int s_nodeCount, s_edgeCount;

        // what it has done, for vlg_ways.
        public static int Planned, Used, Failed, NoWay, Linked, LinkTries;

        public static bool On => VillagerConfig.WayGraph != null && VillagerConfig.WayGraph.Value;
        /// <summary>The door list is kept (whether or not the graph is on) and stands in for physics queries near doors.</summary>
        public static bool DoorIndexOn => true;
        public static int NodeCount => s_nodeCount;
        public static int EdgeCount => s_edgeCount;
        public static int DoorCount => s_doors.Count;
        public static int QueueCount => s_queue.Count;

        internal static void ResetWorld()
        {
            ResetGraph();
            s_doors.Clear(); s_doorCells.Clear(); s_newDoors.Clear();
            s_sweepAt = 0f;
            Planned = Used = Failed = NoWay = Linked = LinkTries = 0;
        }

        /// <summary>The points and ways only (the door list stays): the graph was turned off.</summary>
        private static void ResetGraph()
        {
            s_nodes.Clear(); s_edges.Clear(); s_freeNodes.Clear(); s_freeEdges.Clear(); s_cells.Clear();
            s_lifts.Clear(); s_liftOwner.Clear(); s_spots.Clear(); s_spotOwner.Clear(); s_queue.Clear();
            foreach (DoorRec r in s_doors.Values) { r.In = r.Out = -1; r.Tries = 0; r.Next = 0f; }
            s_nodeCount = s_edgeCount = 0;
            s_cur = null; s_curNode = -1;
            s_spotsAt = s_doorsAt = s_searchAt = 0f;
        }

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
        private static long KeyOf(Vector3 p) => Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));

        private static int s_mask;
        private static int Mask => s_mask != 0 ? s_mask : (s_mask = Mover.SolidMask);

        // ---------- doors ----------

        [HarmonyPatch(typeof(Piece), "Awake")]
        private static class SeenDoor
        {
            private static void Postfix(Piece __instance)
            {
                if (__instance.GetComponent<Door>() != null) s_newDoors.Add(__instance); // looked at next tick (ghosts are left out then)
            }
        }

        /// <summary>The door's frame middle and facing, from the list (no component lookups). False if not listed.</summary>
        internal static bool TryDoor(Door d, out Vector3 c, out Vector3 n)
        {
            if (!ReferenceEquals(d, null) && s_doors.TryGetValue(d.GetInstanceID(), out DoorRec r))
            {
                c = r.C; n = r.N;
                return true;
            }
            c = n = Vector3.zero;
            return false;
        }

        /// <summary>Doors whose frame middle is within r of p (flat), into a reused list.</summary>
        internal static void DoorsNear(Vector3 p, float r, List<Door> into)
        {
            into.Clear();
            int x0 = Mathf.FloorToInt((p.x - r) / Cell), x1 = Mathf.FloorToInt((p.x + r) / Cell);
            int z0 = Mathf.FloorToInt((p.z - r) / Cell), z1 = Mathf.FloorToInt((p.z + r) / Cell);
            float r2 = r * r;
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    if (!s_doorCells.TryGetValue(Key(x, z), out List<DoorRec> l)) continue;
                    for (int i = 0; i < l.Count; i++)
                    {
                        DoorRec d = l[i];
                        if (d.Door == null) continue;
                        float dx = d.C.x - p.x, dz = d.C.z - p.z;
                        if (dx * dx + dz * dz < r2 && Mathf.Abs(d.C.y - p.y) < 4f) into.Add(d.Door);
                    }
                }
        }

        private static void TakeNewDoors()
        {
            if (s_newDoors.Count == 0) return;
            int ghost = Piece.s_ghostLayer;
            for (int i = 0; i < s_newDoors.Count; i++)
            {
                Piece p = s_newDoors[i];
                if (p == null || p.gameObject.layer == ghost || p.m_nview == null || !p.m_nview.IsValid()) continue;
                Door d = p.GetComponent<Door>();
                if (d == null) continue;
                int id = d.GetInstanceID();
                if (s_doors.ContainsKey(id)) continue;
                Vector3 f = p.transform.forward; f.y = 0f;
                var rec = new DoorRec { Door = d, C = p.transform.position, N = f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward };
                rec.Cell = KeyOf(rec.C);
                s_doors[id] = rec;
                if (!s_doorCells.TryGetValue(rec.Cell, out List<DoorRec> l)) s_doorCells[rec.Cell] = l = new List<DoorRec>();
                l.Add(rec);
            }
            s_newDoors.Clear();
        }

        /// <summary>A door's two side nodes and the crossing between them, once the floor on both sides is found.</summary>
        private static float s_doorsAt;

        private static void PlaceDoorSides(float now)
        {
            if (now < s_doorsAt) return;
            s_doorsAt = now + 0.5f;
            foreach (DoorRec r in s_doors.Values)
            {
                if (r.In >= 0 || r.Door == null || now < r.Next || r.Tries >= 6) continue;
                if (!NearVillager(r.C, NearVillagers)) continue;
                if (!FloorAt(r.C + r.N * 1f, r.C.y, 0.6f, 0.8f, out Vector3 a) || !FloorAt(r.C - r.N * 1f, r.C.y, 0.6f, 0.8f, out Vector3 b))
                {
                    r.Tries++;
                    r.Next = now + 8f * r.Tries; // the floor may not be loaded yet, or the door opens onto nothing
                    continue;
                }
                int owner = r.Door.GetInstanceID();
                r.In = AddNode(a, NodeKind.DoorSide, owner);
                r.Out = AddNode(b, NodeKind.DoorSide, owner);
                if (r.In < 0 || r.Out < 0) { RemoveNode(r.In); RemoveNode(r.Out); r.In = r.Out = -1; return; }
                s_nodes[r.In].Pair = r.Out;
                s_nodes[r.Out].Pair = r.In;
                Edge e = AddEdge(r.In, r.Out, EdgeKind.Door, Vector3.Distance(a, b) + 1.5f);
                e.Door = r.Door;
                e.Corners.Add(b);
                return; // one door a tick is plenty
            }
        }

        // ---------- stairs and ladders (from NavLinks) ----------

        /// <summary>
        /// NavLinks found where a stair or ladder starts and ends (the floor past each end). Kept as a climb whether
        /// or not the walking map could take it. The same ends again change nothing.
        /// </summary>
        internal static void Lift(Piece p, Vector3 low, Vector3 high, Ladder ladder)
        {
            if (!On || p == null) return;
            try
            {
                if (high.y - low.y < 0.9f) return;
                int key = p.GetInstanceID();
                if (s_lifts.TryGetValue(key, out int first) && first >= 0 && first < s_nodes.Count && s_nodes[first] != null)
                {
                    Node a0 = s_nodes[first];
                    Node b0 = a0.Pair >= 0 ? s_nodes[a0.Pair] : null;
                    if (b0 != null && (a0.Pos - low).sqrMagnitude < 0.09f && (b0.Pos - high).sqrMagnitude < 0.09f) return;
                    RemoveNode(a0.Pair);
                    RemoveNode(first);
                    s_lifts.Remove(key);
                }
                Vector3 a = low, b = high;
                if (ladder != null)
                {
                    // a ladder's own points sit on its rungs: the floor at its foot and at its top.
                    if (!FloorAt(low, low.y, 0.6f, 1.5f, out a) || !FloorAt(high, high.y, 0.8f, 1.2f, out b)) return;
                    if (b.y - a.y < 0.9f) return;
                }
                NodeKind k = ladder != null ? NodeKind.LadderEnd : NodeKind.StairEnd;
                int na = AddNode(a, k, key), nb = AddNode(b, k, key);
                if (na < 0 || nb < 0) { RemoveNode(na); RemoveNode(nb); return; }
                s_nodes[na].Pair = nb;
                s_nodes[nb].Pair = na;
                float rise = b.y - a.y;
                Edge e = AddEdge(na, nb, ladder != null ? EdgeKind.Ladder : EdgeKind.Stairs,
                    ladder != null ? rise + 3f : Vector3.Distance(a, b) + 1f);
                e.Ladder = ladder;
                e.Corners.Add(b);
                s_lifts[key] = na;
                s_liftOwner[key] = p;
            }
            catch (Exception ex) { VLog.Once("ways-lift", "Couldn't add a stair or ladder to the way graph: " + ex.Message); }
        }

        // ---------- stones and signs ----------

        private static float s_spotsAt;
        private static readonly List<int> s_goneKeys = new List<int>();

        /// <summary>Every 5 s: settlement stones and building signs near villagers become points; gone ones are dropped.</summary>
        private static void TakeSpots(float now)
        {
            if (now < s_spotsAt) return;
            s_spotsAt = now + 5f;
            s_goneKeys.Clear();
            foreach (var kv in s_spotOwner)
                if (kv.Value == null) s_goneKeys.Add(kv.Key);
            foreach (int k in s_goneKeys)
            {
                if (s_spots.TryGetValue(k, out int n)) RemoveNode(n);
                s_spots.Remove(k);
                s_spotOwner.Remove(k);
            }
            s_goneKeys.Clear();
            foreach (SettlementBanner b in SettlementBanner.All) AddSpot(b, NodeKind.Banner);
            foreach (RoleSign s in RoleSign.All) AddSpot(s, NodeKind.Sign);
        }

        private static void AddSpot(Component c, NodeKind kind)
        {
            if (c == null) return;
            int key = c.GetInstanceID();
            if (s_spots.ContainsKey(key)) return;
            Vector3 p = c.transform.position;
            if (!NearVillager(p, NearVillagers)) return;
            // a sign hangs on a wall: the floor in front of it, else under it.
            Vector3 f = c.transform.forward; f.y = 0f;
            Vector3 at;
            if (!(f.sqrMagnitude > 0.01f && FloorAt(p + f.normalized * 0.8f, p.y, 0.5f, 3f, out at)) && !FloorAt(p, p.y, 0.5f, 3f, out at)) return;
            int n = AddNode(at, kind, key);
            if (n < 0) return;
            s_spots[key] = n;
            s_spotOwner[key] = c;
        }

        // ---------- nodes and edges ----------

        private static int AddNode(Vector3 pos, NodeKind kind, int owner)
        {
            if (s_nodeCount >= MaxNodes) { VLog.Once("ways-full", "The way graph is full; far-off places are left to the walking map."); return -1; }
            int id = s_freeNodes.Count > 0 ? s_freeNodes.Pop() : s_nodes.Count;
            var n = new Node { Id = id, Pos = pos, Kind = kind, Owner = owner, Cell = KeyOf(pos) };
            if (id == s_nodes.Count) s_nodes.Add(n); else s_nodes[id] = n;
            if (!s_cells.TryGetValue(n.Cell, out List<int> l)) s_cells[n.Cell] = l = new List<int>();
            l.Add(id);
            s_nodeCount++;
            Queue(n, 0f);
            return id;
        }

        private static void RemoveNode(int id)
        {
            if (id < 0 || id >= s_nodes.Count) return;
            Node n = s_nodes[id];
            if (n == null) return;
            for (int i = n.Edges.Count - 1; i >= 0; i--) RemoveEdge(n.Edges[i], true);
            if (s_cells.TryGetValue(n.Cell, out List<int> l)) l.Remove(id);
            if (n.Pair >= 0 && n.Pair < s_nodes.Count && s_nodes[n.Pair] != null) s_nodes[n.Pair].Pair = -1;
            s_nodes[id] = null;
            s_freeNodes.Push(id);
            s_nodeCount--;
        }

        private static Edge AddEdge(int a, int b, EdgeKind kind, float len)
        {
            int id = s_freeEdges.Count > 0 ? s_freeEdges.Pop() : s_edges.Count;
            var e = new Edge { Id = id, A = a, B = b, Kind = kind, Len = len };
            if (id == s_edges.Count) s_edges.Add(e); else s_edges[id] = e;
            s_nodes[a].Edges.Add(id);
            s_nodes[b].Edges.Add(id);
            s_edgeCount++;
            return e;
        }

        /// <summary>Drops a way. requeue: its two ends look for ways again (not when a node itself is going).</summary>
        private static void RemoveEdge(int id, bool nodeGoing = false)
        {
            if (id < 0 || id >= s_edges.Count) return;
            Edge e = s_edges[id];
            if (e == null) return;
            Node a = s_nodes[e.A], b = s_nodes[e.B];
            a?.Edges.Remove(id);
            b?.Edges.Remove(id);
            s_edges[id] = null;
            s_freeEdges.Push(id);
            s_edgeCount--;
            if (!nodeGoing && e.Kind == EdgeKind.Walk)
            {
                if (a != null) Queue(a, 0f);
                if (b != null) Queue(b, 0f);
            }
        }

        private static void Queue(Node n, float after)
        {
            n.LinkAfter = Mathf.Max(n.LinkAfter, after);
            if (n.Queued) return;
            n.Queued = true;
            s_queue.Enqueue(n.Id);
        }

        private static bool Joined(Node a, int b)
        {
            for (int i = 0; i < a.Edges.Count; i++)
            {
                Edge e = s_edges[a.Edges[i]];
                if (e != null && (e.A == b || e.B == b)) return true;
            }
            return false;
        }

        // ---------- a building change ----------

        private static readonly List<int> s_hit = new List<int>();

        /// <summary>
        /// Something was built or taken down at pos (from NavLinks' build hooks): ways that pass within 2.5 m are
        /// dropped and their ends look again, and points close by look for new ways (a new floor may join them up).
        /// </summary>
        internal static void Changed(Vector3 pos)
        {
            if (s_nodeCount == 0) return;
            try
            {
                s_hit.Clear();
                for (int i = 0; i < s_edges.Count; i++)
                {
                    Edge e = s_edges[i];
                    if (e == null || e.Kind != EdgeKind.Walk) continue;
                    if (Passes(e, pos, 2.5f)) s_hit.Add(i);
                }
                foreach (int i in s_hit) RemoveEdge(i);
                s_hit.Clear();
                float now = Time.time;
                int cx = Mathf.FloorToInt(pos.x / Cell), cz = Mathf.FloorToInt(pos.z / Cell);
                for (int x = cx - 1; x <= cx + 1; x++)
                    for (int z = cz - 1; z <= cz + 1; z++)
                    {
                        if (!s_cells.TryGetValue(Key(x, z), out List<int> l)) continue;
                        foreach (int id in l)
                        {
                            Node n = s_nodes[id];
                            if (n != null) { n.Rounds = 0; n.LinkAfter = now + 1f; Queue(n, now + 1f); } // a moment: the piece's colliders settle
                        }
                    }
            }
            catch (Exception ex) { VLog.Once("ways-changed", "Couldn't update the way graph after building: " + ex.Message); }
        }

        private static bool Passes(Edge e, Vector3 pos, float r)
        {
            Node a = s_nodes[e.A];
            if (a == null) return true;
            Vector3 prev = a.Pos;
            float r2 = r * r;
            for (int k = 0; k < e.Corners.Count; k++)
            {
                Vector3 c = e.Corners[k];
                if (FlatSqrDistance(pos, prev, c) < r2 && pos.y > Mathf.Min(prev.y, c.y) - 3f && pos.y < Mathf.Max(prev.y, c.y) + 4f) return true;
                prev = c;
            }
            return false;
        }

        private static float FlatSqrDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            float abx = b.x - a.x, abz = b.z - a.z;
            float len2 = abx * abx + abz * abz;
            float t = len2 > 1e-4f ? Mathf.Clamp01(((p.x - a.x) * abx + (p.z - a.z) * abz) / len2) : 0f;
            float dx = p.x - (a.x + abx * t), dz = p.z - (a.z + abz * t);
            return dx * dx + dz * dz;
        }

        /// <summary>Someone got stuck on this way: it counts four times as long for a while, and is dropped after three times.</summary>
        internal static void Fail(int edgeId)
        {
            Failed++;
            if (edgeId < 0 || edgeId >= s_edges.Count) return;
            Edge e = s_edges[edgeId];
            if (e == null) return;
            e.Fails++;
            e.BadUntil = Time.time + BadSeconds;
            if (e.Fails >= 3 && e.Kind == EdgeKind.Walk)
            {
                Node a = s_nodes[e.A], b = s_nodes[e.B];
                RemoveEdge(edgeId, true);
                if (a != null) Queue(a, Time.time + 60f);
                if (b != null) Queue(b, Time.time + 60f);
            }
        }

        // ---------- the tick ----------

        private static float s_sweepAt;
        private static readonly System.Diagnostics.Stopwatch s_watch = new System.Diagnostics.Stopwatch();

        private static double BudgetMs => Perf.High ? 1.0 : Perf.Low ? 0.25 : 0.5;

        /// <summary>From the village clock: new doors, stones and signs, gone ones dropped, and ways looked for within a time limit.</summary>
        internal static void Tick()
        {
            try
            {
                TakeNewDoors();
                float now = Time.time;
                Sweep(now);
                if (!On)
                {
                    if (s_nodeCount > 0) ResetGraph();
                    return;
                }
                if (Villager.Instances.Count == 0) return;
                TakeSpots(now);
                PlaceDoorSides(now);
                LinkSome(now);
            }
            catch (Exception e) { s_cur = null; VLog.Once("ways-tick", "The way graph failed this frame: " + e.Message); }
        }

        /// <summary>Every 4 s: doors, climbs and spots whose piece is gone are dropped.</summary>
        private static void Sweep(float now)
        {
            if (now < s_sweepAt) return;
            s_sweepAt = now + 4f;
            s_goneKeys.Clear();
            foreach (var kv in s_doors)
                if (kv.Value.Door == null) s_goneKeys.Add(kv.Key);
            foreach (int k in s_goneKeys)
            {
                DoorRec r = s_doors[k];
                RemoveNode(r.In);
                RemoveNode(r.Out);
                if (s_doorCells.TryGetValue(r.Cell, out List<DoorRec> l)) l.Remove(r);
                s_doors.Remove(k);
            }
            s_goneKeys.Clear();
            foreach (var kv in s_liftOwner)
                if (kv.Value == null) s_goneKeys.Add(kv.Key);
            foreach (int k in s_goneKeys)
            {
                if (s_lifts.TryGetValue(k, out int first) && first >= 0 && first < s_nodes.Count && s_nodes[first] != null)
                {
                    RemoveNode(s_nodes[first].Pair);
                    RemoveNode(first);
                }
                s_lifts.Remove(k);
                s_liftOwner.Remove(k);
            }
            s_goneKeys.Clear();
        }

        // the node whose ways are being looked for, and the points it may join, nearest first.
        private static Node s_cur;
        private static int s_curNode = -1, s_curIdx, s_curMade;
        private static readonly List<int> s_cands = new List<int>();
        private static readonly List<float> s_candDist = new List<float>();
        private static readonly List<Vector3> s_path = new List<Vector3>();

        private static void LinkSome(float now)
        {
            s_watch.Reset();
            s_watch.Start();
            int searches = 0; // at most one walking-map search a frame
            int guard = 64;
            while (guard-- > 0 && s_watch.Elapsed.TotalMilliseconds < BudgetMs)
            {
                if (s_cur == null && !NextToLink(now)) return;
                if (s_cur == null) continue;
                if (s_nodes[s_curNode] != s_cur) { s_cur = null; continue; } // removed meanwhile
                if (s_curIdx >= s_cands.Count || s_curMade >= MaxLinksPerNode)
                {
                    // few ways found: the walking map there may not have been built yet, or a piece was still loading
                    if (s_curMade < 2 && s_cur.Rounds < 4) { s_cur.Rounds++; Queue(s_cur, now + 15f * s_cur.Rounds); }
                    s_cur = null;
                    continue;
                }
                int other = s_cands[s_curIdx];
                Node o = other < s_nodes.Count ? s_nodes[other] : null;
                if (o == null || Joined(s_cur, other)) { s_curIdx++; continue; }
                int r = TryLink(s_cur, o, s_candDist[s_curIdx], ref searches);
                if (r < 0) return;      // a search is due and this frame has had one: go on next frame
                s_curIdx++;
                if (r > 0) s_curMade++;
            }
        }

        /// <summary>Takes the next queued node that is due and near a villager, and lists the points it may join.</summary>
        private static bool NextToLink(float now)
        {
            int n = s_queue.Count;
            while (n-- > 0)
            {
                int id = s_queue.Dequeue();
                Node node = id < s_nodes.Count ? s_nodes[id] : null;
                if (node == null || !node.Queued) continue; // gone, or a stale entry for a reused number
                if (now < node.LinkAfter || !NearVillager(node.Pos, NearVillagers)) { s_queue.Enqueue(id); if (now >= node.LinkAfter) node.LinkAfter = now + 8f; continue; }
                node.Queued = false;
                Candidates(node);
                s_cur = node;
                s_curNode = id;
                s_curIdx = 0;
                s_curMade = WalkWays(node);
                return true;
            }
            return false;
        }

        private static int WalkWays(Node n)
        {
            int c = 0;
            for (int i = 0; i < n.Edges.Count; i++)
            {
                Edge e = s_edges[n.Edges[i]];
                if (e != null && e.Kind == EdgeKind.Walk) c++;
            }
            return c;
        }

        private static float Range => VillagerConfig.WayGraphLinkRange != null ? Mathf.Clamp(VillagerConfig.WayGraphLinkRange.Value, 8f, 64f) : 32f;

        /// <summary>Points within reach of n, nearest first (not itself, not its door's or climb's other end).</summary>
        private static void Candidates(Node n)
        {
            s_cands.Clear();
            s_candDist.Clear();
            float range = Range, r2 = range * range;
            int cells = Mathf.CeilToInt(range / Cell);
            int cx = Mathf.FloorToInt(n.Pos.x / Cell), cz = Mathf.FloorToInt(n.Pos.z / Cell);
            for (int x = cx - cells; x <= cx + cells; x++)
                for (int z = cz - cells; z <= cz + cells; z++)
                {
                    if (!s_cells.TryGetValue(Key(x, z), out List<int> l)) continue;
                    foreach (int id in l)
                    {
                        if (id == n.Id || id == n.Pair) continue;
                        Node o = s_nodes[id];
                        if (o == null) continue;
                        float d2 = (o.Pos - n.Pos).sqrMagnitude;
                        if (d2 > r2 || d2 < 0.04f) continue;
                        // insertion by distance (the lists are short)
                        int at = s_candDist.Count;
                        while (at > 0 && s_candDist[at - 1] > d2) at--;
                        s_cands.Insert(at, id);
                        s_candDist.Insert(at, d2);
                    }
                }
            for (int i = 0; i < s_candDist.Count; i++) s_candDist[i] = Mathf.Sqrt(s_candDist[i]);
        }

        /// <summary>1: a way was made. 0: none. -1: it needs a walking-map search and this frame has had its one.</summary>
        private static int TryLink(Node a, Node b, float dist, ref int searches)
        {
            LinkTries++;
            // two sides of different doors, or two ends of different climbs, side by side: the straight walk is enough
            if (dist <= WalkRange && FloorWalk(a.Pos, b.Pos))
            {
                Edge e = AddEdge(a.Id, b.Id, EdgeKind.Walk, Vector3.Distance(a.Pos, b.Pos));
                e.Corners.Add(b.Pos);
                e.Through = DoorsCrossed(a.Pos, e.Corners);
                Linked++;
                return 1;
            }
            if (searches > 0 || Time.time < s_searchAt) return -1;
            searches++;
            s_searchAt = Time.time + (Perf.High ? 0.05f : Perf.Low ? 0.25f : 0.1f); // a few searches a second at most
            Pathfinding pf = Pathfinding.instance;
            if (pf == null) return 0;
            Pathfinding.AgentType agent = VillagerNavMesh.For(Pathfinding.AgentType.Humanoid);
            s_path.Clear();
            bool ok = pf.GetPath(a.Pos, b.Pos, s_path, agent, false, true, false) && s_path.Count > 0;
            if (!ok) return 0;
            Vector3 end = s_path[s_path.Count - 1];
            if (Geo.FlatLen(end - b.Pos) > 0.8f || Mathf.Abs(end.y - b.Pos.y) > 1f) return 0; // stops short (often another floor)
            if (Geo.FlatLen(s_path[0] - a.Pos) > 1f || Mathf.Abs(s_path[0].y - a.Pos.y) > 1f) return 0;
            float len = 0f;
            Vector3 prev = a.Pos;
            for (int i = 1; i < s_path.Count; i++) { len += Vector3.Distance(prev, s_path[i]); prev = s_path[i]; }
            if (len > dist * 2.5f + 4f) return 0; // a long way round: other points will carry it better
            Edge w = AddEdge(a.Id, b.Id, EdgeKind.Walk, len);
            for (int i = 1; i < s_path.Count; i++) w.Corners.Add(s_path[i]);
            if (w.Corners.Count == 0 || (w.Corners[w.Corners.Count - 1] - b.Pos).sqrMagnitude > 0.01f) w.Corners.Add(b.Pos);
            w.Through = DoorsCrossed(a.Pos, w.Corners);
            Linked++;
            return 1;
        }

        private static readonly List<Door> s_near = new List<Door>();
        private static float s_searchAt;

        /// <summary>The doors a walk passes through (its rules then apply to it), or null.</summary>
        private static List<Door> DoorsCrossed(Vector3 from, List<Vector3> corners)
        {
            List<Door> found = null;
            Vector3 prev = from;
            for (int k = 0; k < corners.Count; k++)
            {
                Vector3 c = corners[k];
                Vector3 mid = (prev + c) * 0.5f;
                DoorsNear(mid, Geo.FlatLen(c - prev) * 0.5f + 2f, s_near);
                foreach (Door d in s_near)
                {
                    if (!s_doors.TryGetValue(d.GetInstanceID(), out DoorRec r)) continue;
                    if (!Crosses(prev, c, r.C, r.N)) continue;
                    if (found == null) found = new List<Door>(1);
                    if (!found.Contains(d)) found.Add(d);
                }
                prev = c;
            }
            return found;
        }

        /// <summary>Does the stretch a-b pass through the doorway at c facing n?</summary>
        internal static bool Crosses(Vector3 a, Vector3 b, Vector3 c, Vector3 n)
        {
            float sa = Vector3.Dot(a - c, n), sb = Vector3.Dot(b - c, n);
            if (sa * sb > 0f || Mathf.Abs(sa - sb) < 0.001f) return false;
            Vector3 p = Vector3.Lerp(a, b, sa / (sa - sb));
            Vector3 across = Vector3.Cross(Vector3.up, n);
            return Mathf.Abs(Vector3.Dot(p - c, across)) <= 1.5f && p.y > c.y - 1.5f && p.y < c.y + 2.5f;
        }

        // ---------- looking at the floor ----------

        private const float MaxRiseStep = 0.5f;  // between two looks 0.5 m apart: about 45 degrees, a stair tread

        /// <summary>
        /// Is there floor the whole way from a to b, in a straight line, that a villager can walk (no gap, ledge, wall,
        /// water or steep slope)? Looks down every half metre, and across at knee and chest height.
        /// </summary>
        internal static bool FloorWalk(Vector3 a, Vector3 b)
        {
            float len = Geo.FlatLen(b - a);
            if (len < 0.05f) return Mathf.Abs(b.y - a.y) < MaxRiseStep;
            int steps = Mathf.CeilToInt(len / 0.5f);
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
            float y = a.y;
            for (int i = 1; i <= steps; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, (float)i / steps);
                Vector3 from = new Vector3(p.x, y + 1.1f, p.z);
                if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 1.1f + 1f, Mask, QueryTriggerInteraction.Ignore)) return false;
                if (hit.normal.y < 0.55f) return false;
                if (Mathf.Abs(hit.point.y - y) > MaxRiseStep) return false;
                if (hit.point.y < water - 0.3f) return false;
                y = hit.point.y;
            }
            if (Mathf.Abs(y - b.y) > MaxRiseStep) return false;
            return Mover.Clear(a, b);
        }

        /// <summary>The floor near a point: a ray down from just above 'y'; within 'above' over and 'below' under it, with room to stand.</summary>
        private static bool FloorAt(Vector3 flat, float y, float above, float below, out Vector3 at)
        {
            at = flat;
            Vector3 from = new Vector3(flat.x, y + above + 0.05f, flat.z);
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, above + below + 0.05f, Mask, QueryTriggerInteraction.Ignore)) return false;
            if (hit.normal.y < 0.6f) return false;
            if (Physics.CheckCapsule(hit.point + Vector3.up * 0.55f, hit.point + Vector3.up * 1.6f, 0.3f, Mask, QueryTriggerInteraction.Ignore)) return false;
            at = hit.point;
            return true;
        }

        private static bool NearVillager(Vector3 pos, float r)
        {
            float r2 = r * r;
            foreach (Villager v in Villager.Instances)
                if (v != null && (v.transform.position - pos).sqrMagnitude < r2) return true;
            return false;
        }

        // ---------- planning a trip ----------

        // A* state, kept between searches (sized to the node list).
        private static float[] s_g = new float[0];
        private static int[] s_from = new int[0], s_via = new int[0], s_stamp = new int[0];
        private static bool[] s_done = new bool[0];
        private static int s_run;
        private static readonly MinHeap s_open = new MinHeap();
        private static readonly List<int> s_entry = new List<int>(), s_exit = new List<int>();
        private static readonly List<float> s_entryCost = new List<float>(), s_exitCost = new List<float>();
        private static readonly List<bool> s_entryStraight = new List<bool>(), s_exitStraight = new List<bool>();
        private static readonly List<int> s_chain = new List<int>();
        private const int StartId = -2, GoalId = -3;

        private static float MinDistance => VillagerConfig.WayGraphMinDistance != null ? VillagerConfig.WayGraphMinDistance.Value : 20f;

        /// <summary>Is this a trip for the graph: long, or to another floor?</summary>
        internal static bool Suits(Vector3 from, Vector3 to)
        {
            if (!On || s_edgeCount == 0) return false;
            if (from.y > 4000f || to.y > 4000f) return false; // dungeons and other places in the sky
            return Geo.FlatLen(to - from) >= MinDistance || !Mover.SameFloor(from, to);
        }

        /// <summary>
        /// A way from 'from' to 'to' for this villager, on the graph. False when the graph has no way, or only one much
        /// longer than the straight line (the walking map will do better).
        /// </summary>
        internal static bool Route(Vector3 from, Vector3 to, Villager v, Plan plan)
        {
            plan.Clear();
            if (!On || s_nodeCount < 2) return false;
            try
            {
                Planned++;
                Ends(from, s_entry, s_entryCost, s_entryStraight, true);
                Ends(to, s_exit, s_exitCost, s_exitStraight, false);
                if (s_entry.Count == 0 || s_exit.Count == 0) { NoWay++; return false; }
                if (!Search(to, v, out int last)) { NoWay++; return false; }

                // the chain of nodes, start to goal
                s_chain.Clear();
                for (int n = last; n >= 0; n = s_from[n]) s_chain.Add(n);
                s_chain.Reverse();
                int ways = 0;
                for (int i = 1; i < s_chain.Count; i++) if (s_via[s_chain[i]] >= 0) ways++;
                if (ways == 0) { NoWay++; return false; } // start, one point, goal: nothing the graph adds

                float direct = Vector3.Distance(from, to);
                float cost = s_g[last] + ExitCost(last);
                if (cost > direct * 3f + 20f) { NoWay++; return false; }

                int first = s_chain[0];
                plan.Pts.Add(s_nodes[first].Pos);
                plan.LadderAt.Add(null);
                plan.EdgeAt.Add(-1);
                plan.EntryStraight = EntryStraight(first);
                for (int i = 1; i < s_chain.Count; i++)
                {
                    int to2 = s_chain[i], eid = s_via[to2];
                    Edge e = s_edges[eid];
                    bool forward = e.A == s_chain[i - 1];
                    if (e.Kind == EdgeKind.Ladder) plan.LadderAt[plan.LadderAt.Count - 1] = e.Ladder;
                    if (forward)
                    {
                        for (int k = 0; k < e.Corners.Count; k++) AddPt(plan, e.Corners[k], eid);
                    }
                    else
                    {
                        // walked the other way: its corners backwards, then its start
                        for (int k = e.Corners.Count - 2; k >= 0; k--) AddPt(plan, e.Corners[k], eid);
                        AddPt(plan, s_nodes[e.A].Pos, eid);
                    }
                }
                plan.ExitStraight = ExitStraight(last);
                if (plan.ExitStraight && Geo.FlatLen(to - plan.Pts[plan.Pts.Count - 1]) > 0.3f) AddPt(plan, to, -1);
                plan.Cost = cost;
                plan.Ways = ways;
                Used++;
                return true;
            }
            catch (Exception e)
            {
                VLog.Once("ways-route", "Couldn't plan a way on the way graph: " + e.Message);
                plan.Clear();
                return false;
            }
        }

        private static void AddPt(Plan plan, Vector3 p, int edge)
        {
            plan.Pts.Add(p);
            plan.LadderAt.Add(null);
            plan.EdgeAt.Add(edge);
        }

        /// <summary>
        /// The points a trip's start (or goal) can join: up to 6 within EntryRange on about its floor, each with a cost.
        /// A straight walk that the floor carries costs its length; otherwise half as much again (a guess; the mover
        /// searches that stretch on the walking map).
        /// </summary>
        private static void Ends(Vector3 p, List<int> ids, List<float> cost, List<bool> straight, bool fromP)
        {
            ids.Clear(); cost.Clear(); straight.Clear();
            float r2 = EntryRange * EntryRange;
            int cells = Mathf.CeilToInt(EntryRange / Cell);
            int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
            s_endCands.Clear(); s_endDist.Clear();
            for (int x = cx - cells; x <= cx + cells; x++)
                for (int z = cz - cells; z <= cz + cells; z++)
                {
                    if (!s_cells.TryGetValue(Key(x, z), out List<int> l)) continue;
                    foreach (int id in l)
                    {
                        Node o = s_nodes[id];
                        if (o == null || o.Edges.Count == 0) continue;
                        if (Mathf.Abs(o.Pos.y - p.y) > 2.5f) continue;
                        float d2 = (o.Pos - p).sqrMagnitude;
                        if (d2 > r2) continue;
                        int at = s_endDist.Count;
                        while (at > 0 && s_endDist[at - 1] > d2) at--;
                        s_endCands.Insert(at, id);
                        s_endDist.Insert(at, d2);
                    }
                }
            for (int i = 0; i < s_endCands.Count && ids.Count < 6; i++)
            {
                Node o = s_nodes[s_endCands[i]];
                float d = Mathf.Sqrt(s_endDist[i]);
                if (!Mover.SameFloor(p, o.Pos)) continue;
                bool walk = d <= WalkRange && (fromP ? FloorWalk(p, o.Pos) : FloorWalk(o.Pos, p));
                ids.Add(o.Id);
                cost.Add(walk ? d : d * 1.5f + 2f);
                straight.Add(walk);
            }
        }

        private static readonly List<int> s_endCands = new List<int>();
        private static readonly List<float> s_endDist = new List<float>();

        private static bool EntryStraight(int node)
        {
            int i = s_entry.IndexOf(node);
            return i >= 0 && s_entryStraight[i];
        }

        private static bool ExitStraight(int node)
        {
            int i = s_exit.IndexOf(node);
            return i >= 0 && s_exitStraight[i];
        }

        private static float ExitCost(int node)
        {
            int i = s_exit.IndexOf(node);
            return i >= 0 ? s_exitCost[i] : float.MaxValue;
        }

        private static void Grow()
        {
            int n = s_nodes.Count;
            if (s_g.Length >= n) return;
            int size = Mathf.Max(n, s_g.Length * 2, 64);
            s_g = new float[size]; s_from = new int[size]; s_via = new int[size]; s_stamp = new int[size]; s_done = new bool[size];
            s_run = 0;
        }

        /// <summary>A* from the start's points to any of the goal's points. 'last' is the goal-side point reached.</summary>
        private static bool Search(Vector3 goal, Villager v, out int last)
        {
            last = -1;
            Grow();
            s_run++;
            if (s_run == int.MaxValue) { Array.Clear(s_stamp, 0, s_stamp.Length); s_run = 1; }
            s_open.Clear();
            float now = Time.time;
            for (int i = 0; i < s_entry.Count; i++)
            {
                int id = s_entry[i];
                Touch(id);
                s_g[id] = s_entryCost[i];
                s_from[id] = -1;
                s_via[id] = -1;
                s_open.Push(id, s_g[id] + Vector3.Distance(s_nodes[id].Pos, goal));
            }
            float best = float.MaxValue;
            int expansions = 0;
            while (s_open.Count > 0 && expansions++ < 6000)
            {
                int cur = s_open.Pop(out float f);
                if (s_done[cur]) continue;
                if (f >= best) break; // nothing left can beat the best finish
                s_done[cur] = true;
                float exit = ExitCost(cur);
                if (exit < float.MaxValue && s_g[cur] + exit < best) { best = s_g[cur] + exit; last = cur; }
                Node n = s_nodes[cur];
                for (int k = 0; k < n.Edges.Count; k++)
                {
                    Edge e = s_edges[n.Edges[k]];
                    if (e == null) continue;
                    int to = e.A == cur ? e.B : e.A;
                    Node tn = s_nodes[to];
                    if (tn == null || !Usable(e, v)) continue;
                    float c = e.Len * (now < e.BadUntil ? 4f : 1f);
                    float g = s_g[cur] + c;
                    Touch(to);
                    if (s_done[to] || g >= s_g[to]) continue;
                    s_g[to] = g;
                    s_from[to] = cur;
                    s_via[to] = e.Id;
                    s_open.Push(to, g + Vector3.Distance(tn.Pos, goal));
                }
            }
            return last >= 0;
        }

        private static void Touch(int id)
        {
            if (s_stamp[id] == s_run) return;
            s_stamp[id] = s_run;
            s_g[id] = float.MaxValue;
            s_done[id] = false;
            s_from[id] = -1;
            s_via[id] = -1;
        }

        /// <summary>May this villager take this way now? Doors closed to villagers, locked, or behind another player's ward say no.</summary>
        private static bool Usable(Edge e, Villager v)
        {
            if (e.Kind == EdgeKind.Ladder && e.Ladder == null) return false;
            if (e.Kind == EdgeKind.Door) return DoorOpenTo(e.Door, v);
            if (e.Through != null)
                for (int i = 0; i < e.Through.Count; i++)
                    if (!DoorOpenTo(e.Through[i], v)) return false;
            return true;
        }

        internal static bool DoorOpenTo(Door d, Villager v)
        {
            if (d == null || d.m_nview == null || !d.m_nview.IsValid()) return false;
            bool follower = v != null && v.CurrentMode == Villager.Mode.Follow;
            if (!follower && KeepOut.Closed(d)) return false;
            if (d.m_nview.GetZDO().GetInt("state", 0) != 0) return true; // open already
            if (d.m_keyItem != null) return false;                         // locked: stays yours
            if (v != null && Wards.Blocks(d.transform.position, v.OwnerId)) return false;
            return true;
        }

        /// <summary>The nodes near p, nearest first, for vlg_ways.</summary>
        internal static void Describe(Vector3 p, float r, System.Text.StringBuilder sb, int max)
        {
            int cells = Mathf.CeilToInt(r / Cell);
            int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
            var near = new List<KeyValuePair<float, Node>>();
            for (int x = cx - cells; x <= cx + cells; x++)
                for (int z = cz - cells; z <= cz + cells; z++)
                {
                    if (!s_cells.TryGetValue(Key(x, z), out List<int> l)) continue;
                    foreach (int id in l)
                    {
                        Node o = s_nodes[id];
                        if (o == null) continue;
                        float d = Vector3.Distance(o.Pos, p);
                        if (d <= r) near.Add(new KeyValuePair<float, Node>(d, o));
                    }
                }
            near.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int i = 0; i < near.Count && i < max; i++)
            {
                Node o = near[i].Value;
                int walks = 0, bad = 0;
                foreach (int eid in o.Edges)
                {
                    Edge e = s_edges[eid];
                    if (e == null) continue;
                    if (e.Kind == EdgeKind.Walk) walks++;
                    if (Time.time < e.BadUntil) bad++;
                }
                sb.Append($"  {o.Kind} {near[i].Key:0.0} m away, {o.Pos.y - p.y:+0.0;-0.0} m up: {walks} walks, {o.Edges.Count - walks} door/climb" + (bad > 0 ? $", {bad} marked bad" : "") + "\n");
            }
        }

        private sealed class MinHeap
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
                    if (m_keys[p] <= key) break;
                    m_items[i] = m_items[p]; m_keys[i] = m_keys[p];
                    i = p;
                }
                m_items[i] = item; m_keys[i] = key;
            }

            public int Pop(out float key)
            {
                int top = m_items[0];
                key = m_keys[0];
                int last = m_items.Count - 1;
                int item = m_items[last];
                float k = m_keys[last];
                m_items.RemoveAt(last);
                m_keys.RemoveAt(last);
                if (last == 0) return top;
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, s = i;
                    float sk = k;
                    if (l < last && m_keys[l] < sk) { s = l; sk = m_keys[l]; }
                    if (r < last && m_keys[r] < sk) { s = r; sk = m_keys[r]; }
                    if (s == i) break;
                    m_items[i] = m_items[s]; m_keys[i] = m_keys[s];
                    i = s;
                }
                m_items[i] = item; m_keys[i] = k;
                return top;
            }
        }
    }
}
