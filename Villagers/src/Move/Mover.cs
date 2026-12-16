using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The one mover every trip goes through (phase 2). Nothing else calls the game's move functions while a villager works.
    ///
    /// - Route: a straight walk when the goal is close and clear, otherwise a path from the shared path budget,
    ///   asked again at most every 2 seconds (sooner if it gets stuck).
    /// - Fire: goals inside flames move to the edge, path corners are pushed out, and steering bends around fires.
    /// - Stuck check: moved less than 30 cm in a second while walking → jump over something low, sidestep to the open side,
    ///   or step back when both sides are blocked.
    /// - Doors: opened on the way, closed behind once nobody is in the doorway.
    /// - Last resort: after 20 s without getting closer, it teleports near the goal, but only when no player is within 40 m
    ///   of it or the goal, because the server can't see where you're looking.
    /// Steering (turning toward the next point) runs every frame and is cheap; path searches are rare and budgeted.
    /// </summary>
    internal class Mover
    {
        private readonly Villager V;
        private readonly BaseAI m_ai;
        private readonly Character m_char;
        private readonly Doors m_doors;

        private Vector3 m_goal;
        private bool m_hasGoal;
        private readonly List<Vector3> m_path = new List<Vector3>();
        private int m_corner;
        private float m_nextPath;
        private float m_pathAt; private Vector3 m_pathGoal, m_pathFrom; // 0.63.0: when, from and to where the path was planned
        private bool m_pathFailed;

        private Vector3 m_lastPos;
        private float m_stuckTimer;
        private int m_stuckCount;
        private float m_bestDist;
        private float m_progressAt;
        private float m_detourUntil;
        private Vector3 m_detourDir;

        // Phase 10: route memory. The trail walked this trip, and the remembered route being followed, if any.
        private readonly List<Vector3> m_trail = new List<Vector3>();
        private Vector3 m_tripStart;
        private bool m_searched;
        private int m_tripStuck;
        private bool m_triedMemory;
        private RouteMemory.Handle m_memRoute;
        private bool m_roadDone;   // 0.16.0: the road is walked; the last stretch is searched as usual
        private const int MaxTrail = 400;

        // 0.45.0: second floors.
        private float m_cornerNear = -1f;     // when the villager came within 0.8 m (flat) of a corner on another floor
        private int m_cornerNearIdx = -1;
        private float m_shortAt = -1f;        // when it reached the end of a route that stops short of the goal's floor
        /// <summary>0.45.0: the last path found ends on another floor than the goal (the navmesh doesn't reach it).</summary>
        public bool ShortRoute { get; private set; }
        /// <summary>0.45.0: how far above (+) or below (-) the route's end the goal is.</summary>
        public float ShortBy { get; private set; }
        public int ShortRoutes { get; private set; }

        // 0.46.0: following a way from the settlement map.
        private bool m_mapRoute;
        private float m_mapOffUntil;
        private bool m_pathsFailed, m_mapBusy; // 0.95.0
        private SettlementMap.RouteTicket m_mapTicket; // 0.100.8: a settlement-map way being searched in the background
        private SettlementMap m_ticketMap;
        private bool m_ticketForPaths;
        public int MapRoutes { get; private set; }
        public int PathRoutes { get; private set; } // 0.92.0: map ways taken to keep to paths

        // 0.47.0: ladders on the map's way: entry i set means corner i to corner i+1 is that ladder.
        private readonly List<Component> m_ladderAt = new List<Component>();
        public int LadderClimbs { get; private set; }

        // 0.48.0: ledges, drops and doorways.
        private float m_ledgeCheck;
        private bool m_dropping;
        public int LedgeStops { get; private set; }
        public int SafeDrops { get; private set; }
        private Door m_lineDoor;
        private Vector3 m_lineIn, m_lineOut;
        private bool m_lineInDone;
        private float m_lineUntil;
        public int DoorLineups { get; private set; }
        public int RememberedTrips { get; private set; }

        /// <summary>What the mover is doing, for villager_debug.</summary>
        // 0.101.0: the walking states written every tick are kept as numbers and put into words only when read.
        private string m_state = "idle";
        private int m_stateKind; // 0 m_state, 1 the way ends on another floor, 2 following a way
        private int m_stateCorners, m_stateSource; // 2: corners left; 0 map, 1 road, 2 route, 3 path
        private float m_stateShort;
        public string State
        {
            get
            {
                switch (m_stateKind)
                {
                    case 1: return $"the way there ends {Mathf.Abs(m_stateShort):0.0} m {(m_stateShort > 0f ? "below" : "above")} it";
                    case 2:
                        return m_stateSource == 0 ? $"following the settlement map ({m_stateCorners} corners left)"
                            : m_stateSource == 3 ? $"following a path ({m_stateCorners} corners left)"
                            : $"following a remembered {(m_stateSource == 1 ? "road" : "route")} ({m_stateCorners} corners left)";
                    default: return m_state;
                }
            }
            private set { m_state = value; m_stateKind = 0; }
        }
        public int Teleports { get; private set; }
        public int StuckEvents { get; private set; }

        private static int s_solidMask;
        internal static int SolidMask
        {
            get
            {
                if (s_solidMask == 0)
                    s_solidMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "piece_nonsolid", "terrain", "vehicle");
                return s_solidMask;
            }
        }

        public Mover(Villager v, BaseAI ai, Character c)
        {
            V = v;
            m_ai = ai;
            m_char = c;
            m_doors = new Doors(v);
        }

        /// <summary>Walks toward pos. True once within reach.</summary>
        /// <summary>0.41.0: when MoveTo was last called (the job stuck watcher counts only while the villager is trying to walk).</summary>
        public float LastMoveCall { get; private set; } = -100f;
        public bool Walking => Time.time - LastMoveCall < 0.5f && !(m_stateKind == 0 && m_state == "arrived");

        // 0.90.0: the goal the last run of a throttled layer walked toward, kept up every frame until the next run.
        private bool m_want, m_continuing;
        private Vector3 m_wantPos;
        private float m_wantReach;
        private float m_steerAt, m_steerDt; // 0.91.0: steered every Perf.SteerEvery between runs

        /// <summary>A throttled layer is about to run: it sets a new goal by walking, or none.</summary>
        public void BeginTick() => m_want = false;

        /// <summary>Between runs of a throttled layer: keeps walking toward the goal its last run walked to.</summary>
        public void Continue(float dt)
        {
            if (!m_want) return;
            m_steerDt += dt;
            // 0.91.0: steered ten times a second; the game keeps them walking the way they were sent in between. Arriving
            // is still noticed at once, so nobody overshoots.
            Vector3 me = V.transform.position;
            bool there = Geo.FlatLen(m_wantPos - me) <= m_wantReach;
            if (!there && Time.time < m_steerAt) return;
            m_steerAt = Time.time + Perf.SteerEvery;
            float step = m_steerDt;
            m_steerDt = 0f;
            m_continuing = true;
            try { MoveTo(m_wantPos, m_wantReach, step); }
            finally { m_continuing = false; }
        }

        public bool MoveTo(Vector3 pos, float reach, float dt)
        {
            if (!m_continuing) { m_want = true; m_wantPos = pos; m_wantReach = reach; }
            LastMoveCall = Time.time;
            Vector3 me = V.transform.position;
            Vector3 goal = Lava.SafeGoal(FireZones.SafeGoal(pos, me), me); // 0.53.0: lava too

            if (!m_hasGoal || (goal - m_goal).sqrMagnitude > 1f) NewGoal(goal, me);

            float dist = Geo.FlatLen(goal - me);
            if (dist <= reach && SameFloor(me, goal)) // 0.45.0: not when it is one floor up or down
            {
                FinishTrip(goal, me);
                Stop();
                State = "arrived";
                return true;
            }

            m_doors.Tick(dt, me, NoNewDoors ? Vector3.zero : goal - me); // 0.36.0: a fight opens no doors
            CheckProgress(dt, me, dist);
            if (!m_hasGoal) return false; // teleported this frame
            if (m_trail.Count < MaxTrail && Geo.FlatLen(me - m_trail[m_trail.Count - 1]) > 2.5f) m_trail.Add(me);

            bool run = dist > 12f && V.m_food.CanRun(dt); // phase 4: running uses stamina
            if (Time.time < m_detourUntil)
            {
                if (VillagerConfig.LedgeCheck.Value && DropAhead(me, m_detourDir, 0.8f) > MaxStep) m_detourUntil = 0f; // 0.48.0
                else
                {
                    m_ai.MoveTowards(m_detourDir, false);
                    return false;
                }
            }

            Vector3 next = NextPoint(me, goal, dist);
            if (VillagerConfig.DoorLineup.Value) next = LineUpForDoor(me, next); // 0.48.0
            Vector3 dir = next - me;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return false;
            dir = FireZones.Deflect(me, dir);
            dir = Lava.Deflect(me, dir); // 0.53.0
            if (dir.sqrMagnitude < 0.0001f) return false;
            if (VillagerConfig.LedgeCheck.Value && !LedgeOk(me, next, dir)) return false; // 0.48.0
            // 0.65.0: don't run into a sharp corner: within 3 m of a turn of more than 60 degrees, walk round it.
            if (run && next != goal)
            {
                Vector3 vel = V.m_humanoid.GetVelocity(); vel.y = 0f;
                if (Geo.FlatLen(next - me) < 3f && vel.sqrMagnitude > 1f && Vector3.Angle(vel, dir) > 60f) run = false;
            }
            m_ai.MoveTowards(dir.normalized, run);
            return false;
        }

        /// <summary>
        /// 0.66.0: while the game's own AI walks the villager (on our walking map, which goes through doors), open the doors
        /// in its way and close them behind, as on our own trips.
        /// </summary>
        public void VanillaDoors(float dt)
        {
            Vector3 vel = V.m_humanoid.GetVelocity();
            vel.y = 0f;
            m_doors.Tick(dt, V.transform.position, vel.sqrMagnitude > 0.25f ? vel : Vector3.zero);
        }

        public void Stop()
        {
            m_want = false;
            m_hasGoal = false;
            m_path.Clear();
            m_ai.StopMoving();
            m_doors.Tick(0f, V.transform.position, Vector3.zero);
        }

        private float m_idleDoorsAt, m_idleDoorsDt;

        /// <summary>Called every frame, also when the villager isn't walking, so doors still close behind it (0.91.0: four times a second).</summary>
        public void Idle(float dt)
        {
            m_idleDoorsDt += dt;
            if (Time.time < m_idleDoorsAt) return;
            m_idleDoorsAt = Time.time + 0.25f;
            m_doors.Tick(m_idleDoorsDt, V.transform.position, Vector3.zero);
            m_idleDoorsDt = 0f;
        }

        public int OpenDoors => m_doors.Count;

        /// <summary>0.56.0: the way ahead goes through a door closed to villagers.</summary>
        public bool KeptOut => Time.time < m_doors.KeptOutUntil;

        /// <summary>0.36.0: set by a fight for one MoveTo: doors on the way stay shut (they still close behind).</summary>
        public bool NoNewDoors;

        private void NewGoal(Vector3 goal, Vector3 me)
        {
            m_doors.KeptOutUntil = 0f; // 0.56.0: a new trip may not need that door
            m_goal = goal;
            m_hasGoal = true;
            m_path.Clear();
            m_corner = 0;
            m_nextPath = 0f;
            m_pathFailed = false;
            m_bestDist = Geo.FlatLen(goal - me);
            m_progressAt = Time.time;
            m_lastPos = me;
            m_stuckTimer = 0f;
            m_stuckCount = 0;
            m_trail.Clear();
            m_trail.Add(me);
            m_tripStart = me;
            m_searched = false;
            m_tripStuck = 0;
            m_triedMemory = false;
            m_memRoute = null;
            m_roadDone = false;
            m_cornerNear = -1f;
            m_cornerNearIdx = -1;
            m_shortAt = -1f;
            ShortRoute = false;
            ShortBy = 0f;
            m_mapRoute = false;
            m_pathsFailed = false;
            m_mapTicket = null; // 0.100.8: an answer for the last trip isn't wanted
            m_ladderAt.Clear();
            m_lineDoor = null;
            m_dropping = false;
        }

        /// <summary>Phase 10: a trip that went well and needed a path search is remembered for next time.</summary>
        private void FinishTrip(Vector3 goal, Vector3 me)
        {
            if (!m_hasGoal) return;
            if (m_memRoute != null) { RememberedTrips++; return; }
            if (!m_searched || m_tripStuck > 1) return;
            if (m_trail.Count >= MaxTrail) return; // too long to have kept every step
            var trail = new List<Vector3>(m_trail);
            if (Geo.FlatLen(trail[trail.Count - 1] - me) > 0.5f) trail.Add(me);
            try { RouteMemory.Remember(m_tripStart, goal, trail); }
            catch (System.Exception e) { VLog.Once("routes-remember", "Couldn't remember a route: " + e.Message); }
        }

        // ---------- route ----------

        private Vector3 NextPoint(Vector3 me, Vector3 goal, float dist)
        {
            // Close and nothing in the way: walk straight, no search at all.
            if (dist < 8f && SameFloor(me, goal) && Clear(me, goal)) // 0.45.0: never straight at a goal on another floor
            {
                State = "walking straight";
                return goal;
            }

            // Phase 10: a remembered route from here to the goal saves the search (and the new searches every 2 s).
            if (m_path.Count == 0 && !m_triedMemory && !PathsFirst(me, goal)) // 0.92.0: not inside a settlement with paths
            {
                m_triedMemory = true;
                var mem = new List<Vector3>();
                RouteMemory.Handle h = null;
                try { h = RouteMemory.TryGet(me, goal, mem); }
                catch (System.Exception e) { VLog.Once("routes-get", "Couldn't use a remembered route: " + e.Message); }
                if (h != null)
                {
                    m_path.Clear();
                    m_path.AddRange(mem);
                    m_corner = 0;
                    m_memRoute = h;
                    m_nextPath = float.MaxValue;
                }
            }

            // 0.16.0: a road ends somewhere in the goal's settlement. At its last corner, search the rest of the way.
            if (m_memRoute != null && m_memRoute.Road && !m_roadDone && m_path.Count > 0 && m_corner >= m_path.Count - 1
                && Geo.FlatLen(m_path[m_path.Count - 1] - me) < 2f && Geo.FlatLen(m_path[m_path.Count - 1] - goal) > 0.5f)
            {
                m_roadDone = true;
                m_path.Clear();
                m_corner = 0;
                m_nextPath = 0f;
            }

            // 0.63.0, 0.65.0 (every PerformanceMode): a new path soon when the goal moved on over a metre (you, an enemy), or
            // when the villager has drifted 6 m off the way (pushed, knocked back, detoured), at most every RepathMoving.
            if (!m_mapRoute && m_memRoute == null && m_path.Count > 0 && Time.time < m_nextPath && Time.time >= m_pathAt + Perf.RepathMoving
                && (Geo.FlatLen(goal - m_pathGoal) > 1f || OffPath(me) > 6f))
                m_nextPath = 0f;

            // 0.100.8: a settlement-map way searched in the background has come back.
            bool pathsWay = PollMap(goal);
            bool waitMap = false;
            if (!pathsWay && m_mapTicket == null && (m_path.Count == 0 || Time.time >= m_nextPath) && PathsFirst(me, goal))
            {
                pathsWay = TryMap(me, goal, true);
                if (!pathsWay && m_mapTicket != null) waitMap = true; // being searched: wait a frame or two for it
                else if (!pathsWay && !m_mapBusy) m_pathsFailed = true; // 0.95.0: no way on the map this trip: the game's way, without asking again
            }
            else if (!pathsWay && m_mapTicket != null && m_ticketForPaths) waitMap = true;
            if (waitMap)
            {
                if (m_path.Count == 0) { State = "waiting for the settlement map's way"; return goal; }
            }
            else if (pathsWay)
            {
                m_searched = true;
                m_pathAt = Time.time;
                m_pathGoal = goal;
                m_pathFrom = me;
            }
            else if (m_path.Count == 0 || Time.time >= m_nextPath)
            {
                m_searched = true;
                List<Vector3> fresh = s_route; // 0.101.0: reused (PathBudget clears it; m_path takes a copy)
                switch (PathBudget.Get(me, goal, VillagerNavMesh.For(m_ai.m_pathAgentType), fresh))
                {
                    case PathBudget.Result.Found:
                        FireZones.PushOut(fresh, me);
                        int detours = 0;
                        try { detours = RouteMemory.SteerAround(fresh, me, goal); }   // 0.16.0
                        catch (System.Exception e) { VLog.Once("routes-steer", "Couldn't steer round a trouble spot: " + e.Message); }
                        if ((detours > 0) && VLog.On) VLog.Job(V, "mover", $"steering round {detours} trouble spot{(detours == 1 ? "" : "s")}", 10f);
                        m_path.Clear();
                        m_path.AddRange(fresh);
                        m_corner = 0;
                        m_mapRoute = false;
                        NavLinks.MarkLadders(m_path, m_ladderAt); // 0.67.0: a ladder on the game's way is climbed
                        m_cornerNearIdx = -1;
                        m_pathFailed = false;
                        CheckShort(goal);
                        if (ShortRoute) TryMap(me, goal); // 0.46.0
                        m_nextPath = Time.time + Perf.Repath;
                        m_pathAt = Time.time;
                        m_pathGoal = goal;
                        m_pathFrom = me;
                        break;
                    case PathBudget.Result.NoPath:
                        m_pathFailed = true;
                        m_nextPath = Time.time + Perf.Repath;
                        TryMap(me, goal); // 0.46.0
                        break;
                    case PathBudget.Result.Wait:
                        // Over the village's limit this frame: keep the old path, or head straight for a frame.
                        if (m_path.Count == 0) { State = "waiting for a path"; return goal; }
                        break;
                }
            }

            if (m_path.Count == 0)
            {
                // No path: walk straight and let the stuck check work it out.
                State = m_pathFailed ? "no path, walking straight" : "walking straight";
                return goal;
            }

            if (m_ladderAt.Count > 0 && ClimbIfThere(me)) return m_path[Mathf.Min(m_corner, m_path.Count - 1)]; // 0.67.0: any way
            if (m_path.Count == 0) return goal; // the map's way was dropped just now
            // 0.45.0: a corner counts as reached only on its own floor. One straight above or below (stairs that turn back on
            // themselves) counts after 3 s, so it never stands still under it.
            while (m_corner < m_path.Count - 1 && Geo.FlatLen(m_path[m_corner] - me) < 0.8f)
            {
                if (Mathf.Abs(m_path[m_corner].y - me.y) < 1.2f) { m_corner++; continue; }
                if (m_cornerNearIdx != m_corner) { m_cornerNearIdx = m_corner; m_cornerNear = Time.time; }
                if (Time.time - m_cornerNear < 3f) break;
                m_corner++;
            }
            // Skip ahead when a later corner is in plain sight (smoother, fewer zigzags), but only on this floor.
            if (m_corner < m_path.Count - 1 && Geo.FlatLen(m_path[m_corner + 1] - me) < 6f && Mathf.Abs(m_path[m_corner + 1].y - me.y) < 1.2f
                && Clear(me, m_path[m_corner + 1])) m_corner++;
            if (ShortRoute && m_corner >= m_path.Count - 1 && Geo.FlatLen(m_path[m_path.Count - 1] - me) < 1.5f)
            {
                // 0.45.0: at the end of a way that stops on another floor: walking on won't help.
                if (m_shortAt < 0f) m_shortAt = Time.time;
                m_stateKind = 1; m_stateShort = ShortBy;
                if (Time.time - m_shortAt > VillagerConfig.ShortRouteSeconds.Value)
                {
                    m_shortAt = Time.time;
                    LastResort(me);
                    if (m_path.Count == 0) return goal; // 0.99.0: the teleport started a new trip (its way was cleared)
                }
                return m_path[m_path.Count - 1];
            }
            m_stateKind = 2;
            m_stateCorners = m_path.Count - m_corner;
            m_stateSource = m_mapRoute ? 0 : m_memRoute != null && !m_roadDone ? (m_memRoute.Road ? 1 : 2) : 3;
            if (m_corner >= m_path.Count) m_corner = m_path.Count - 1; // 0.99.0: never past the end
            return m_path[m_corner];
        }

        /// <summary>
        /// 0.46.0: the game found no way, or one that ends on another floor: ask the settlement's own map. Its way is kept
        /// (no new searches every 2 s) until the villager gets stuck on it.
        /// </summary>
        /// <summary>0.92.0: a trip inside a settlement that has paths: its map's way (which keeps to them) comes first.</summary>
        private bool PathsFirst(Vector3 me, Vector3 goal)
        {
            bool first = VillagerConfig.MapFirst.Value; // 0.100.7: the settlement map first for every trip inside it
            if (!(first || VillagerConfig.PreferPaths.Value) || !V.HasHome || Time.time < m_mapOffUntil || m_pathsFailed) return false;
            if (Geo.FlatLen(goal - me) < 6f) return false; // a few steps: straight there
            if (Geo.FlatLen(me - V.Center) > V.Radius + 2f || Geo.FlatLen(goal - V.Center) > V.Radius + 2f) return false;
            SettlementMap map = SettlementMap.For(V.Center, V.Radius);
            return map != null && map.Ready && (first || (VillagerConfig.PreferPaths.Value && map.HasPaths));
        }

        /// <summary>
        /// 0.100.8: asks the settlement map for a way, searched in the background; PollMap takes it up when it's back. True
        /// only when an answer was already there (a way at once is never the case now; kept for the callers' shape).
        /// </summary>
        private bool TryMap(Vector3 me, Vector3 goal, bool forPaths = false)
        {
            m_mapBusy = false;
            if (Time.time < m_mapOffUntil || !V.HasHome) return false;
            if (Geo.FlatLen(me - V.Center) > V.Radius + 2f || Geo.FlatLen(goal - V.Center) > V.Radius + 2f) return false;
            if (m_mapTicket != null) return false; // one at a time
            SettlementMap map = SettlementMap.For(V.Center, V.Radius);
            if (map == null) return false;
            SettlementMap.RouteTicket t = map.RouteAsync(me, goal, forPaths && !VillagerConfig.MapFirst.Value ? 8000 : 25000);
            if (t == null) { m_mapBusy = map.LastBusy; return false; } // over this frame's share of searches: not a failure
            if (t.Done && !t.Found) return false; // parts of the map that never meet
            m_mapTicket = t;
            m_ticketMap = map;
            m_ticketForPaths = forPaths;
            return false;
        }

        /// <summary>0.100.8: the background search is done: follow its way (true), or note there was none.</summary>
        private bool PollMap(Vector3 goal)
        {
            SettlementMap.RouteTicket t = m_mapTicket;
            if (t == null) return false;
            if (!t.Done)
            {
                if (Time.time - t.AskedAt > 3f) { m_mapTicket = null; if (m_ticketForPaths) m_pathsFailed = true; } // never came back
                return false;
            }
            m_mapTicket = null;
            bool forPaths = m_ticketForPaths;
            if (Geo.FlatLen(t.To - goal) > 1f) return false; // the goal moved on: ask again next time
            List<Vector3> route = s_route;
            List<Component> ladders = s_ladders;
            if (!m_ticketMap.Finish(t, route, ladders) || route.Count == 0)
            {
                if (forPaths) m_pathsFailed = true; // no way on the map this trip: the game's way, without asking again
                return false;
            }
            m_searched = true;
            m_pathAt = Time.time;
            m_pathGoal = goal;
            m_pathFrom = V.transform.position;
            m_ladderAt.Clear();
            m_ladderAt.AddRange(ladders);
            return UseMapRoute(route, goal, forPaths);
        }

        private static readonly List<Vector3> s_route = new List<Vector3>(); // 0.101.0: reused (main thread only)
        private static readonly List<Component> s_ladders = new List<Component>();

        private bool UseMapRoute(List<Vector3> route, Vector3 goal, bool forPaths)
        {
            Vector3 end = route[route.Count - 1];
            m_path.Clear();
            m_path.AddRange(route);
            if (Geo.FlatLen(end - goal) > 0.3f && SameFloor(end, goal)) { m_path.Add(goal); m_ladderAt.Add(null); }
            m_corner = 0;
            m_cornerNearIdx = -1;
            m_mapRoute = true;
            m_pathFailed = false;
            m_nextPath = float.MaxValue;
            ShortRoute = false;
            ShortBy = 0f;
            m_shortAt = -1f;
            MapRoutes++;
            if (forPaths) PathRoutes++;
            if (VLog.On) VLog.Job(V, "mover", forPaths ? $"settlement map's way to {goal:F1} ({route.Count} corners)"
                : $"the game's walking map has no way to {goal:F1}; following the settlement map ({route.Count} corners)", 10f);
            return true;
        }

        /// <summary>
        /// 0.47.0: at the foot (or top) of a ladder on the map's way: climb it the way a player does, straight to the other
        /// end. The ladder must still be there; if it's gone, the map's way is dropped and the map built again.
        /// </summary>
        private bool ClimbIfThere(Vector3 me)
        {
            int c = m_corner;
            if (c >= m_path.Count - 1 || c >= m_ladderAt.Count) return false;
            Component ladder = m_ladderAt[c];
            if (ReferenceEquals(ladder, null)) return false;
            if (ladder == null && !m_mapRoute)
            {
                // 0.67.0: a ladder on the game's way, taken down since: search again.
                m_path.Clear();
                m_ladderAt.Clear();
                m_nextPath = 0f;
                return false;
            }
            if (ladder == null)
            {
                // Taken down since the map was made.
                m_mapRoute = false;
                m_path.Clear();
                m_ladderAt.Clear();
                m_mapOffUntil = Time.time + 15f;
                if (V.HasHome) Settlement.For(V.Center, V.Radius).Map.MarkStale();
                if (VLog.On) VLog.Job(V, "mover", "the ladder on the settlement map's way is gone", 5f);
                return false;
            }
            Vector3 foot = m_path[c];
            if (Geo.FlatLen(foot - me) > 1.2f || !SameFloor(me, foot)) return false;
            Vector3 to = m_path[c + 1] + Vector3.up * 0.2f;
            bool up = to.y > me.y;
            V.TeleportTo(to);
            LadderClimbs++;
            m_corner = c + 1;
            m_lastPos = to;
            m_progressAt = Time.time;
            m_bestDist = Geo.FlatLen(m_goal - to);
            State = up ? "climbing a ladder" : "climbing down a ladder";
            if (VLog.On) VLog.Job(V, "mover", $"{State} to {to:F1}", 5f);
            return true;
        }

        private const float MaxStep = 1.05f;

        /// <summary>
        /// 0.49.0: for villager_path: the corners still ahead (and which of them end a ladder), the goal, and where the way
        /// came from: "game", "remembered", "map" or "straight". False when not walking.
        /// </summary>
        public bool CopyWay(List<Vector3> pts, List<bool> ladder, out Vector3 goal, out string source)
        {
            pts.Clear();
            ladder.Clear();
            goal = m_goal;
            source = m_mapRoute ? "map" : m_memRoute != null && !m_roadDone ? "remembered" : m_path.Count > 0 ? "game" : "straight";
            if (!m_hasGoal || !Walking) return false;
            for (int i = m_corner; i < m_path.Count; i++)
            {
                pts.Add(m_path[i]);
                ladder.Add(i - 1 >= 0 && i - 1 < m_ladderAt.Count && !ReferenceEquals(m_ladderAt[i - 1], null));
            }
            if (pts.Count == 0 || Geo.FlatLen(pts[pts.Count - 1] - m_goal) > 0.3f) { pts.Add(m_goal); ladder.Add(false); }
            return true;
        }

        /// <summary>0.48.0: how far the ground falls (metres) a short way ahead in this direction. 12 when there is nothing below.</summary>
        internal static float DropAhead(Vector3 me, Vector3 dir, float ahead)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return 0f;
            Vector3 p = me + dir.normalized * ahead + Vector3.up * 1f;
            if (Physics.Raycast(me + Vector3.up * 1f, dir.normalized, ahead, SolidMask, QueryTriggerInteraction.Ignore)) return 0f; // a wall, not a ledge
            if (!Physics.Raycast(p, Vector3.down, out RaycastHit h, 13f, SolidMask, QueryTriggerInteraction.Ignore)) return 12f;
            return me.y - h.point.y;
        }

        /// <summary>
        /// 0.48.0: looks before it steps, five times a second. A drop it doesn't mean to take (the next corner isn't lower)
        /// or one higher than SafeDrop stops it: it backs off a step and asks for a new way.
        /// </summary>
        private bool LedgeOk(Vector3 me, Vector3 next, Vector3 dir)
        {
            if (Time.time < m_ledgeCheck) return true;
            m_ledgeCheck = Time.time + 0.2f;
            if (!m_char.IsOnGround()) return true;
            float drop = DropAhead(me, dir, 0.9f);
            if (drop <= MaxStep) { m_dropping = false; return true; }
            bool meant = next.y < me.y - 0.9f && drop <= VillagerConfig.SafeDrop.Value + 0.3f;
            if (meant)
            {
                if (!m_dropping) { m_dropping = true; SafeDrops++; if (VLog.On) VLog.Job(V, "mover", $"jumping down {drop:0.0} m on purpose", 5f); }
                return true;
            }
            LedgeStops++;
            m_ai.StopMoving();
            m_detourDir = -dir.normalized;
            m_detourUntil = Time.time + 0.4f;
            m_nextPath = 0f;
            PathBudget.Forget(me, m_goal, VillagerNavMesh.For(m_ai.m_pathAgentType));
            try { RouteMemory.Stuck(me); } catch { }
            State = drop >= 12f ? "stopped at a cliff edge" : $"stopped at a {drop:0.0} m ledge";
            if (VLog.On) VLog.Job(V, "mover", $"{State}; asking for another way", 5f);
            return false;
        }

        /// <summary>
        /// 0.48.0: about to go through a doorway at an angle: first walk to a point straight in front of it, then straight
        /// through to a point behind it. Doors are found the way the door opener finds them.
        /// </summary>
        private static readonly Collider[] s_lineCols = new Collider[16];

        private Vector3 LineUpForDoor(Vector3 me, Vector3 next)
        {
            if (m_lineDoor != null)
            {
                if (!m_lineDoor || Time.time > m_lineUntil) { m_lineDoor = null; return next; }
                Vector3 n = DoorNormal(m_lineDoor);
                Vector3 c = DoorCenter(m_lineDoor);
                if (!m_lineInDone)
                {
                    if (Geo.FlatLen(m_lineIn - me) < 0.35f) m_lineInDone = true;
                    else return m_lineIn;
                }
                // Through once it's past the door's plane by half a metre.
                if (Vector3.Dot(me - c, n) * Vector3.Dot(m_lineIn - c, n) < 0f && Mathf.Abs(Vector3.Dot(me - c, n)) > 0.5f) { m_lineDoor = null; return next; }
                return m_lineOut;
            }
            Vector3 dir = next - me;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return next;
            int cnt = Physics.OverlapSphereNonAlloc(me + dir.normalized * 1.4f + Vector3.up, 1.2f, s_lineCols, SolidMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < cnt; i++)
            {
                Door door = s_lineCols[i].GetComponentInParent<Door>();
                if (door == null) continue;
                Vector3 n = DoorNormal(door), c = DoorCenter(door);
                float sideMe = Vector3.Dot(me - c, n), sideNext = Vector3.Dot(next - c, n);
                if (sideMe * sideNext >= 0f && Geo.FlatLen(next - c) > 1.5f) continue;   // not going through it
                Vector3 across = Vector3.Cross(Vector3.up, n);
                if (Mathf.Abs(Vector3.Dot(me - c, across)) < 0.3f && Mathf.Abs(Vector3.Angle(Flat3(dir), sideMe > 0f ? -n : n)) < 25f) return next; // already lined up
                float s = sideMe >= 0f ? 1f : -1f;
                m_lineDoor = door;
                m_lineIn = c + n * s * 1.1f;
                m_lineIn.y = me.y;
                m_lineOut = c - n * s * 1.1f;
                m_lineInDone = false;
                m_lineUntil = Time.time + 6f;
                DoorLineups++;
                if (VLog.On) VLog.Job(V, "mover", "lining up with a doorway", 5f);
                return m_lineIn;
            }
            return next;
        }

        private static Vector3 Flat3(Vector3 v) { v.y = 0f; return v; }

        /// <summary>The door piece's own position (the bottom middle of the frame) and its facing, flat.</summary>
        private static Vector3 DoorCenter(Door d)
        {
            Piece p = d.GetComponentInParent<Piece>();
            return (p != null ? p.transform : d.transform).position;
        }

        private static Vector3 DoorNormal(Door d)
        {
            Piece p = d.GetComponentInParent<Piece>();
            Vector3 f = (p != null ? p.transform : d.transform).forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward;
        }

        /// <summary>0.45.0: does the path just found end on the goal's floor? If not, the navmesh doesn't reach it.</summary>
        private void CheckShort(Vector3 goal)
        {
            Vector3 end = m_path[m_path.Count - 1];
            bool shortNow = Geo.FlatLen(end - goal) > 1.5f || !SameFloor(end, goal);
            shortNow = shortNow && Mathf.Abs(goal.y - end.y) >= VillagerConfig.SameFloorHeight.Value; // flat misses are the stuck check's job
            if (shortNow && !ShortRoute)
            {
                ShortRoutes++;
                if (VLog.On) VLog.Job(V, "mover", $"the way found ends at {end:F1}, {goal.y - end.y:0.0} m from the goal's height {goal:F1}: another floor the navmesh doesn't reach", 10f);
            }
            if (!shortNow) m_shortAt = -1f;
            ShortRoute = shortNow;
            ShortBy = shortNow ? goal.y - end.y : 0f;
        }

        /// <summary>
        /// 0.45.0: are two points on the same floor? Yes when the height differs by less than SameFloorHeight; no from 2.5 m;
        /// in between, yes unless a floor or ceiling lies between them (straight above or below either point).
        /// </summary>
        internal static bool SameFloor(Vector3 a, Vector3 b)
        {
            float dy = Mathf.Abs(b.y - a.y);
            if (dy < VillagerConfig.SameFloorHeight.Value) return true;
            if (dy >= 2.5f) return false;
            return !FloorBetween(a, b);
        }

        private static readonly float[] s_landRings = { 1.2f, 2f, 0.7f }, s_clearHeights = { 0.5f, 1.4f }; // 0.101.0: made once

        internal static bool FloorBetween(Vector3 a, Vector3 b)
        {
            float lo = Mathf.Min(a.y, b.y) + 0.15f;
            float hi = Mathf.Max(a.y, b.y) - 0.15f;
            if (hi <= lo) return false;
            for (int k = 0; k < 2; k++)
            {
                Vector3 at = k == 0 ? a : b;
                // Upward rays: a ray that starts inside something doesn't hit it, and terrain isn't hit from below,
                // so only floors and ceilings that are pieces count.
                if (Physics.Raycast(new Vector3(at.x, lo, at.z), Vector3.up, hi - lo, SolidMask, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }

        /// <summary>
        /// 0.45.0: where to land a teleport: a free spot on the goal's own floor, on this side of it, with no wall between,
        /// not the roof above it. Falls back to the ground height outdoors.
        /// </summary>
        internal static Vector3 LandingNear(Vector3 goal, Vector3 from)
        {
            Vector3 away = from - goal;
            away.y = 0f;
            Vector3 first = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            foreach (float r in s_landRings)
            {
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = goal + Quaternion.Euler(0f, (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 45f, 0f) * first * r;
                    if (!Physics.Raycast(new Vector3(p.x, goal.y + 1.6f, p.z), Vector3.down, out RaycastHit hit, 3.2f, SolidMask, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(hit.point.y - goal.y) > 1.2f || hit.normal.y < 0.7f) continue;
                    if (Physics.CheckCapsule(hit.point + Vector3.up * 0.5f, hit.point + Vector3.up * 1.7f, 0.35f, SolidMask, QueryTriggerInteraction.Ignore)) continue;
                    if (FireZones.Inside(hit.point, out _)) continue;
                    Vector3 eye = hit.point + Vector3.up * 1f;
                    Vector3 d = goal + Vector3.up * 1f - eye;
                    float len = d.magnitude - 0.6f;
                    if (len > 0.05f && Physics.Raycast(eye, d.normalized, len, SolidMask, QueryTriggerInteraction.Ignore)) continue; // a wall between
                    return hit.point + Vector3.up * 0.2f;
                }
            }
            Vector3 to = goal + first * 1.2f;
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetSolidHeight(to, out float h) && h < goal.y + 1.5f) to.y = h + 0.2f;
            else to.y = goal.y + 0.3f;
            return to;
        }

        /// <summary>Nothing solid between two points at knee and chest height.</summary>
        internal static bool Clear(Vector3 a, Vector3 b)
        {
            foreach (float h in s_clearHeights)
            {
                Vector3 from = a + Vector3.up * h;
                Vector3 to = b + Vector3.up * h;
                Vector3 d = to - from;
                if (Physics.Raycast(from, d.normalized, d.magnitude, SolidMask, QueryTriggerInteraction.Ignore)) return false;
            }
            return true;
        }

        // ---------- stuck check and last resort ----------

        private void CheckProgress(float dt, Vector3 me, float dist)
        {
            if (dist < m_bestDist - 1f)
            {
                m_bestDist = dist;
                m_progressAt = Time.time;
            }
            // 0.100.6: reaching the next corner of the way counts too, so a way round a building (away from the goal for a
            // while) isn't taken for being stuck now that the wait is short.
            if (m_corner != m_progressCorner)
            {
                m_progressCorner = m_corner;
                m_progressAt = Time.time;
            }

            m_stuckTimer += dt;
            if (m_stuckTimer >= 1f)
            {
                m_stuckTimer = 0f;
                float moved = Geo.FlatLen(me - m_lastPos);
                m_lastPos = me;
                if (moved < 0.3f && Time.time >= m_detourUntil) Unstick(me);
                else if (moved >= 0.3f) m_stuckCount = 0;
            }

            if (Time.time - m_progressAt > StuckWait(me)) LastResort(me);
        }

        private int m_progressCorner = -1;

        /// <summary>
        /// 0.100.6: how long without getting closer before they're moved there: StuckTeleportSeconds (5), or
        /// StuckTeleportSecondsWatched (10) while a player is within TeleportMinPlayerDistance of them or their goal.
        /// </summary>
        private float StuckWait(Vector3 me)
        {
            float far = VillagerConfig.TeleportMinPlayerDistance.Value;
            bool watched = Players.AnyWithin(me, far) || Players.AnyWithin(m_goal, far);
            return Mathf.Max(1f, watched ? VillagerConfig.StuckTeleportSecondsWatched.Value : VillagerConfig.StuckTeleportSeconds.Value);
        }

        private void Unstick(Vector3 me)
        {
            m_stuckCount++;
            StuckEvents++;
            m_tripStuck++;
            m_nextPath = 0f; // ask for a new path next time
            try { RouteMemory.Stuck(me); } catch { }
            if (m_memRoute != null && !m_roadDone)
            {
                // Stuck on a remembered route: forget it and search like any other trip.
                RouteMemory.Failed(m_memRoute);
                m_memRoute = null;
                m_path.Clear();
                if (VLog.On) VLog.Job(V, "mover", "stuck on a remembered route; forgetting it", 5f);
            }
            PathBudget.Forget(me, m_goal, VillagerNavMesh.For(m_ai.m_pathAgentType));
            if (m_mapRoute)
            {
                // 0.46.0: stuck on the map's way: back to the game's own for a while.
                m_mapRoute = false;
                m_mapOffUntil = Time.time + 15f;
                m_path.Clear();
                m_ladderAt.Clear();
                if (VLog.On) VLog.Job(V, "mover", "stuck on the settlement map's way; using the game's for 15 s", 5f);
            }

            Vector3 fwd = V.transform.forward;
            fwd.y = 0f;
            fwd.Normalize();
            bool lowBlocked = Physics.Raycast(me + Vector3.up * 0.35f, fwd, 1.2f, SolidMask, QueryTriggerInteraction.Ignore);
            bool highClear = !Physics.Raycast(me + Vector3.up * 1.6f, fwd, 1.2f, SolidMask, QueryTriggerInteraction.Ignore);

            if (lowBlocked && highClear && m_stuckCount <= 2 && m_char.IsOnGround())
            {
                m_char.Jump();
                State = "jumping over something";
                if (VLog.On) VLog.Job(V, "mover", "stuck: jumping over something low", 5f);
                return;
            }

            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            bool rightOpen = !Physics.Raycast(me + Vector3.up * 0.8f, right, 2f, SolidMask, QueryTriggerInteraction.Ignore);
            bool leftOpen = !Physics.Raycast(me + Vector3.up * 0.8f, -right, 2f, SolidMask, QueryTriggerInteraction.Ignore);
            if (VillagerConfig.LedgeCheck.Value) // 0.48.0: never sidestep or back off a ledge
            {
                if (rightOpen && DropAhead(me, right, 1.5f) > MaxStep) rightOpen = false;
                if (leftOpen && DropAhead(me, -right, 1.5f) > MaxStep) leftOpen = false;
            }
            if (rightOpen || leftOpen)
            {
                // Alternate sides on repeated tries so it doesn't bounce on the same spot.
                bool goRight = rightOpen && (!leftOpen || m_stuckCount % 2 == 1);
                m_detourDir = ((goRight ? right : -right) + fwd * 0.3f).normalized;
                State = "sidestepping";
            }
            else if (!VillagerConfig.LedgeCheck.Value || DropAhead(me, -fwd, 1.2f) <= MaxStep)
            {
                m_detourDir = -fwd;
                State = "stepping back";
            }
            else
            {
                State = "stuck with a ledge on every side";
                if (VLog.On) VLog.Job(V, "mover", "stuck: walls ahead and to the sides, a ledge behind; waiting for a new way", 5f);
                return;
            }
            m_detourUntil = Time.time + 0.8f;
            if (VLog.On) VLog.Job(V, "mover", $"stuck: {State}", 5f);
        }

        private void LastResort(Vector3 me)
        {
            m_progressAt = Time.time; // check again after the wait, whatever happens
            float wait = StuckWait(me);
            if (wait >= 999f) // the setting's way of saying never
            {
                if (VLog.On) VLog.Job(V, "mover", "no progress, but teleporting is off", 20f);
                return;
            }

            Vector3 to = LandingNear(m_goal, me); // 0.45.0: on the goal's floor, not its roof
            if (FireZones.Inside(to, out _)) to = FireZones.SafeGoal(to, me);
            if (VLog.On) VLog.Job(V, "mover", $"no progress for {wait:0} s: teleporting to {to}");
            V.TeleportTo(to);
            Teleports++;
            NewGoal(m_goal, to);
        }

        /// <summary>0.65.0: how far (flat) the villager is from the stretch of the path it's walking.</summary>
        private float OffPath(Vector3 me)
        {
            if (m_path.Count == 0) return 0f;
            int c = Mathf.Clamp(m_corner, 0, m_path.Count - 1);
            Vector3 b = m_path[c], a = c > 0 ? m_path[c - 1] : m_pathFrom;
            Vector2 p = new Vector2(me.x, me.z), pa = new Vector2(a.x, a.z), pb = new Vector2(b.x, b.z), ab = pb - pa;
            float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - pa, ab) / ab.sqrMagnitude) : 0f;
            return (p - (pa + ab * t)).magnitude;
        }
    }

    /// <summary>
    /// Opens doors on the way and closes them behind (phase 2). Our own code; the design planned to bring in
    /// Offline Companions' door handler, but ours is much smaller and uses the door's own network message,
    /// so it works on the server, where there is no local player to pass the door's access check.
    /// </summary>
    internal class Doors
    {
        private readonly Villager V;
        private readonly Dictionary<Door, float> m_opened = new Dictionary<Door, float>();
        private float m_scan;
        private float m_closeCheck;
        private static readonly List<Door> s_toClose = new List<Door>();

        // 0.53.0: when any villager on this game last opened or closed each door. The door's own message toggles it,
        // so two villagers acting on the same door within a moment would open it and shut it again in their faces.
        private static readonly Dictionary<int, float> s_touched = new Dictionary<int, float>();
        private const float TouchWait = 1.5f;

        internal static void ResetWorld() => s_touched.Clear();

        private static bool JustTouched(Door door) =>
            s_touched.TryGetValue(door.GetInstanceID(), out float t) && Time.time - t < TouchWait;

        private static void Toggle(Door door, bool forward)
        {
            s_touched[door.GetInstanceID()] = Time.time;
            if (s_touched.Count > 256)
            {
                var old = new List<int>();
                foreach (var kv in s_touched) if (Time.time - kv.Value > 30f) old.Add(kv.Key);
                foreach (int k in old) s_touched.Remove(k);
            }
            door.m_nview.InvokeRPC("UseDoor", forward);
        }

        public int Count => m_opened.Count;

        // 0.56.0: a door closed to villagers stands between this villager and where they're going.
        public float KeptOutUntil;

        public Doors(Villager v) { V = v; }

        private static readonly Collider[] s_doorCols = new Collider[32]; // 0.27.0: reused

        public void Tick(float dt, Vector3 me, Vector3 heading)
        {
            m_scan -= dt;
            if (heading.sqrMagnitude > 0.01f && m_scan <= 0f)
            {
                m_scan = 0.4f;
                heading.y = 0f;
                Vector3 probe = me + heading.normalized * 1.3f + Vector3.up * 1f;
                int n = Physics.OverlapSphereNonAlloc(probe, 1.1f, s_doorCols, Mover.SolidMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    Collider col = s_doorCols[i];
                    Door door = col.GetComponentInParent<Door>();
                    if (door == null || m_opened.ContainsKey(door)) continue;
                    if (KeepOut.Closed(door) && V.CurrentMode != Villager.Mode.Follow) // 0.56.0
                    {
                        if (KeepOut.Crosses(door, me, me + heading)) KeptOutUntil = Time.time + 3f;
                        continue;
                    }
                    if (TryOpen(door, me)) m_opened[door] = Time.time;
                }
            }

            m_closeCheck -= dt;
            if (m_closeCheck > 0f || m_opened.Count == 0) return;
            m_closeCheck = 0.5f;
            s_toClose.Clear();
            foreach (var kv in m_opened)
            {
                Door door = kv.Key;
                if (!door || door.m_nview == null || !door.m_nview.IsValid()) { s_toClose.Add(door); continue; }
                Vector3 dp = door.transform.position;
                if (Vector3.Distance(me, dp) < 3f && Time.time - kv.Value < 30f) continue;
                if (SomeoneIn(dp)) continue;
                if (JustTouched(door)) continue; // 0.53.0: someone just used it; look again in half a second
                if (State(door) != 0) Toggle(door, true); // the door's own toggle: open → closed
                s_toClose.Add(door);
            }
            foreach (Door d in s_toClose) m_opened.Remove(d);
        }

        private bool TryOpen(Door door, Vector3 me)
        {
            if (door.m_nview == null || !door.m_nview.IsValid()) return false;
            if (door.m_keyItem != null) return false;          // locked doors stay yours
            if (Wards.Blocks(door.transform.position, V.OwnerId)) return false; // 0.42.0: another player's ward
            if (State(door) != 0) return false;                 // already open: leave it as it is, don't close it later
            if (JustTouched(door)) return false;                // 0.53.0: another villager is opening it right now
            bool forward = Vector3.Dot(door.transform.forward, (me - door.transform.position).normalized) < 0f;
            Toggle(door, forward);
            if (VLog.On) VLog.Job(V, "mover", "opened a door", 5f);
            return true;
        }

        private static int State(Door door) => door.m_nview.GetZDO().GetInt("state", 0);

        private static bool SomeoneIn(Vector3 doorway)
        {
            Nearby.Near(doorway, 2.5f, s_near); // 0.104.2: only the characters around the doorway (a margin: this frame may have moved them)
            for (int i = 0; i < s_near.Count; i++)
            {
                Character c = s_near[i].C;
                if (c && Vector3.Distance(c.transform.position, doorway) < 1.6f) return true;
            }
            return false;
        }

        private static readonly List<Nearby.Entry> s_near = new List<Nearby.Entry>();
    }
}
