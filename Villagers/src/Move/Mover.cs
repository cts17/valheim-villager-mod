using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The one mover every trip goes through. Nothing else calls the game's move functions while a villager works.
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
        private float m_pathAt; private Vector3 m_pathGoal, m_pathFrom; // when, from and to where the path was planned

        private Vector3 m_lastPos;
        private float m_stuckTimer;
        private int m_stuckCount;
        private float m_bestDist;
        private float m_progressAt;
        private float m_detourUntil;
        private Vector3 m_detourDir;

        // route memory. The trail walked this trip, and the remembered route being followed, if any.
        private readonly List<Vector3> m_trail = new List<Vector3>();
        private Vector3 m_tripStart;
        private bool m_searched;
        private int m_tripStuck;
        private bool m_triedMemory;
        private RouteMemory.Handle m_memRoute;
        private bool m_roadDone;   // the road is walked; the last stretch is searched as usual
        private const int MaxTrail = 400;

        // second floors.
        private float m_cornerNear = -1f;     // when the villager came within 0.8 m (flat) of a corner on another floor
        private int m_cornerNearIdx = -1;
        private float m_shortAt = -1f;        // when it reached the end of a route that stops short of the goal's floor
        /// <summary>The last path found ends on another floor than the goal (the navmesh doesn't reach it).</summary>
        public bool ShortRoute { get; private set; }
        /// <summary>How far above (+) or below (-) the route's end the goal is.</summary>
        public float ShortBy { get; private set; }

        // following a way from the settlement map.
        private bool m_mapRoute;
        private float m_mapOffUntil;
        private bool m_pathsFailed, m_mapBusy;
        private SettlementMap.RouteTicket m_mapTicket; // a settlement-map way being searched in the background
        private SettlementMap m_ticketMap;
        private bool m_ticketForPaths;

        // ladders on the map's way: entry i set means corner i to corner i+1 is that ladder.
        private readonly List<Component> m_ladderAt = new List<Component>();

        // following a way from the way graph (doors, stairs, ladders, stones and signs; see WayGraph).
        private bool m_graphRoute;     // the way being walked is the graph's (kept until stuck, like the map's)
        private bool m_graphTail;      // it ends at the graph's last point: the rest is searched as usual from there
        private bool m_graphTried;     // asked the graph this trip
        private bool m_usedGraph;      // this trip walked a graph way (not remembered as a route: it keeps to door rules)
        private float m_graphOffUntil; // stuck on a graph way: the walking map's way for a while
        private float m_graphPlanAt;   // plans at most every 1.5 s (a goal that keeps moving starts a new trip each metre)
        private readonly WayGraph.Plan m_plan = new WayGraph.Plan();
        private readonly List<int> m_edgeAt = new List<int>(); // entry i: the graph way that arrives at corner i (-1: none)

        // ledges, drops and doorways.
        private float m_ledgeCheck;
        private bool m_dropping;
        private Door m_lineDoor;
        private Vector3 m_lineIn, m_lineOut;
        private bool m_lineInDone;
        private float m_lineUntil;

        private bool m_arrived; // reached the goal and stopped there
        private bool m_goalMoved; // this trip's goal moved along (you, an enemy) and the trip went on
        public int Teleports { get; private set; }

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
        /// <summary>When MoveTo was last called (the job stuck watcher counts only while the villager is trying to walk).</summary>
        public float LastMoveCall { get; private set; } = -100f;
        public bool Walking => Time.time - LastMoveCall < 0.5f && !m_arrived;

        // the goal the last run of a throttled layer walked toward, kept up every frame until the next run.
        private bool m_want, m_continuing;
        private Vector3 m_wantPos;
        private float m_wantReach;
        private float m_steerAt, m_steerDt; // steered every Perf.SteerEvery between runs

        /// <summary>A throttled layer is about to run: it sets a new goal by walking, or none.</summary>
        public void BeginTick() => m_want = false;

        /// <summary>Between runs of a throttled layer: keeps walking toward the goal its last run walked to.</summary>
        public void Continue(float dt)
        {
            if (!m_want) return;
            m_steerDt += dt;
            // steered ten times a second; the game keeps them walking the way they were sent in between. Arriving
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

        /// <summary>A step from here to there ends in lava, or in a fire they aren't standing by already.</summary>
        internal static bool Burns(Vector3 me, Vector3 at) =>
            Lava.At(at) || (FireZones.Inside(at, out _) && !FireZones.Inside(me, out _));

        public bool MoveTo(Vector3 pos, float reach, float dt)
        {
            if (!m_continuing) { m_want = true; m_wantPos = pos; m_wantReach = reach; }
            LastMoveCall = Time.time;
            Vector3 me = V.transform.position;
            Vector3 goal = Lava.SafeGoal(FireZones.SafeGoal(pos, me), me); // lava too

            if (!m_hasGoal || (goal - m_goal).sqrMagnitude > 1f)
            {
                // a fight's goal moves with the enemy: the same trip goes on, so its way and its stuck check are kept
                // (started over each metre, a villager wedged on a corner never noticed it was stuck). A follower's goal moves
                // with you: the same whatever way it's on (the settlement's map, a remembered route, the way graph), and its way
                // is planned again every RepathMoving seconds (NextPoint).
                if (m_hasGoal && (goal - m_goal).sqrMagnitude < 16f && (V.CurrentMode == Villager.Mode.Follow
                        || (Hurry && !m_graphRoute && !m_mapRoute && m_mapTicket == null && m_memRoute == null)))
                {
                    m_goal = goal;
                    m_goalMoved = true;
                    m_bestDist = Geo.FlatLen(goal - me);
                    m_progressAt = Time.time;
                }
                else NewGoal(goal, me);
            }

            float dist = Geo.FlatLen(goal - me);
            if (dist <= reach && SameFloor(me, goal)) // not when it is one floor up or down
            {
                FinishTrip(goal, me);
                Stop();
                m_arrived = true;
                return true;
            }

            // doors are looked for along the way (its next corner), not toward the goal, which may be round a bend
            Vector3 way = m_path.Count > 0 ? m_path[Mathf.Clamp(m_corner, 0, m_path.Count - 1)] - me : goal - me;
            m_doors.Tick(dt, me, NoNewDoors ? Vector3.zero : way); // a fight opens no doors
            CheckProgress(dt, me, dist);
            if (!m_hasGoal) return false; // teleported this frame
            if (m_trail.Count < MaxTrail && Geo.FlatLen(me - m_trail[m_trail.Count - 1]) > 2.5f) m_trail.Add(me);

            // running uses stamina; in a fight (Hurry) it runs to the enemy from 3 m, keeping a third of its stamina for swings
            bool run = Hurry
                ? dist > 3f && (dist > 12f || V.m_food.Stamina > V.m_food.MaxStamina * 0.35f) && V.m_food.CanRun(dt)
                : dist > 12f && V.m_food.CanRun(dt);
            if (Time.time < m_detourUntil)
            {
                if ((VillagerConfig.LedgeCheck.Value && DropAhead(me, m_detourDir, 0.8f) > MaxStep) || Burns(me, me + m_detourDir)) m_detourUntil = 0f;
                else
                {
                    m_ai.MoveTowards(m_detourDir, false);
                    return false;
                }
            }

            Vector3 next = NextPoint(me, goal, dist);
            // dungeon doors aren't building pieces: where their frame's middle is isn't known, so no lining up for them
            if (VillagerConfig.DoorLineup.Value && !DungeonWays.Inside(me)) next = LineUpForDoor(me, next);
            Vector3 dir = next - me;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return false;
            dir = FireZones.Deflect(me, dir);
            dir = Lava.Deflect(me, dir);
            if (dir.sqrMagnitude < 0.0001f) { m_ai.StopMoving(); return false; } // nowhere firm ahead: or they'd keep going the way they last went
            if (VillagerConfig.LedgeCheck.Value && !LedgeOk(me, next, dir)) return false;
            // don't run into a sharp corner: within 3 m of a turn of more than 60 degrees, walk round it.
            if (run && next != goal)
            {
                Vector3 vel = V.m_humanoid.GetVelocity(); vel.y = 0f;
                if (Geo.FlatLen(next - me) < 3f && vel.sqrMagnitude > 1f && Vector3.Angle(vel, dir) > 60f) run = false;
            }
            m_ai.MoveTowards(dir.normalized, run);
            return false;
        }

        /// <summary>
        /// While the game's own AI walks the villager (on our walking map, which goes through doors), open the doors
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

        /// <summary>Called every frame, also when the villager isn't walking, so doors still close behind it (four times a second).</summary>
        public void Idle(float dt)
        {
            m_idleDoorsDt += dt;
            if (Time.time < m_idleDoorsAt) return;
            m_idleDoorsAt = Time.time + 0.25f;
            m_doors.Tick(m_idleDoorsDt, V.transform.position, Vector3.zero);
            m_idleDoorsDt = 0f;
        }

        /// <summary>The way ahead goes through a door closed to villagers.</summary>
        public bool KeptOut => Time.time < m_doors.KeptOutUntil;

        /// <summary>Set by a fight for one MoveTo: doors on the way stay shut (they still close behind).</summary>
        public bool NoNewDoors;
        /// <summary>
        /// Set by a patrol for one MoveTo: only by ways a guard's round may take (PatrolRules), so not through water or down a
        /// cliff, however far round that is. Inside the settlement, with its map built; elsewhere it walks as usual.
        /// </summary>
        public bool OnRound;
        /// <summary>There's no such way to the goal, or they got stuck on it.</summary>
        public bool NoRound { get; private set; }

        /// <summary>The map to keep to on a round, null when this trip isn't one or goes outside the settlement.</summary>
        private SettlementMap RoundMap(Vector3 me, Vector3 goal)
        {
            if (!OnRound || !V.HasHome || Geo.FlatLen(me - V.Center) > V.Radius + 2f || Geo.FlatLen(goal - V.Center) > V.Radius + 2f) return null;
            SettlementMap map = SettlementMap.For(V.Center, V.Radius);
            return map != null && map.Ready ? map : null;
        }

        /// <summary>Set by a fight for one MoveTo: it runs for anything over 3 m away, not only over 12 m.</summary>
        public bool Hurry;

        // in a dungeon: following a way along walked ground (see DungeonWays)
        private bool m_dungeonRoute;
        private float m_dungeonOffUntil; // not asked before this (stuck on its way, or it had none a moment ago)
        private static readonly List<Vector3> s_dungeonPath = new List<Vector3>();

        private bool m_dungeonMesh;            // following a walking map's way in a dungeon
        private float m_dungeonMeshOffUntil;   // stuck on one: the walked ground first
        private float m_dungeonPlanAt;

        /// <summary>
        /// A way through a dungeon that goes all the way, into s_dungeonPath: the villagers' walking map, else the ground
        /// you and they have walked, else the game's own map (its monsters keep that one built). The game also hands out
        /// ways that stop part-way, at a wall; those only count when nothing better is found (the usual search after this).
        /// </summary>
        private bool DungeonPlan(Vector3 me, Vector3 goal, out bool walked)
        {
            walked = false;
            Pathfinding.AgentType agent = VillagerNavMesh.For(m_ai.m_pathAgentType);
            if (Time.time >= m_dungeonMeshOffUntil)
            {
                PathBudget.Result r = PathBudget.Get(me, goal, agent, s_dungeonPath);
                if (r == PathBudget.Result.Wait) return false; // over this frame's limit: asked again next frame
                if (r == PathBudget.Result.Found && Whole(s_dungeonPath, goal)) return Planned("the villagers' map");
                if (r == PathBudget.Result.Found && Hurry) FightLog.GuardStep(V, "dungeon way: the villagers' map stops short");
                if (r == PathBudget.Result.NoPath && Hurry) FightLog.GuardStep(V, "dungeon way: none on the villagers' map");
            }
            if (Time.time >= m_dungeonOffUntil && DungeonWays.Route(me, goal, s_dungeonPath))
            {
                walked = true;
                return Planned("walked ground");
            }
            if (agent != m_ai.m_pathAgentType || agent == VillagerNavMesh.Agent)
            {
                PathBudget.Result r = PathBudget.Get(me, goal, Pathfinding.AgentType.Humanoid, s_dungeonPath);
                if (r == PathBudget.Result.Found && Whole(s_dungeonPath, goal)) return Planned("the game's map");
            }
            m_dungeonPlanAt = Time.time + 0.4f; // not every frame
            if (Hurry) FightLog.GuardStep(V, "dungeon way: none all the way");
            return false;
        }

        private bool Planned(string how)
        {
            if (Hurry) FightLog.GuardStep(V, "dungeon way: " + how);
            return true;
        }

        /// <summary>Does this way end at the goal (within 2 m, on its floor)?</summary>
        private static bool Whole(List<Vector3> path, Vector3 goal)
        {
            if (path.Count == 0) return false;
            Vector3 end = path[path.Count - 1];
            return Geo.FlatLen(end - goal) <= 2f && Mathf.Abs(end.y - goal.y) < 1.5f;
        }

        private void NewGoal(Vector3 goal, Vector3 me)
        {
            m_doors.KeptOutUntil = 0f; // a new trip may not need that door
            m_goal = goal;
            m_goalMoved = false;
            m_hasGoal = true;
            m_path.Clear();
            m_corner = 0;
            m_nextPath = 0f;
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
            NoRound = false;
            m_mapTicket = null; // an answer for the last trip isn't wanted
            m_ladderAt.Clear();
            m_lineDoor = null;
            m_dropping = false;
            m_graphRoute = false;
            m_graphTail = false;
            m_graphTried = false;
            m_usedGraph = false;
            m_edgeAt.Clear();
            m_dungeonRoute = false;
            m_dungeonMesh = false;
        }

        /// <summary>A trip that went well and needed a path search is remembered for next time.</summary>
        private void FinishTrip(Vector3 goal, Vector3 me)
        {
            if (!m_hasGoal) return;
            if (m_memRoute != null) { return; }
            if (m_goalMoved) return; // it went where you or an enemy led it: not the way between two places
            if (m_usedGraph) return; // the graph plans it again next time, with its door rules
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
            bool inside = DungeonWays.Inside(me);
            SettlementMap round = RoundMap(me, goal);
            if (dist < 8f && SameFloor(me, goal) && (inside ? ClearWide(me, goal) : Clear(me, goal)) && (round == null || round.RoundLine(me, goal))) // never straight at a goal on another floor
            {
                m_arrived = false;
                return goal;
            }

            // a remembered route from here to the goal saves the search (and the new searches every 2 s).
            if (m_path.Count == 0 && !m_triedMemory && !PathsFirst(me, goal)) // not inside a settlement with paths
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
                    m_pathAt = Time.time;
                    m_pathGoal = goal;
                    m_pathFrom = me;
                }
            }

            // A remembered route leads to where the goal was when it was taken up. Someone followed since, or near its end: the
            // rest is searched. A road is good for longer: it goes to the settlement, and the way on from its end is searched anyway.
            if (m_memRoute != null && m_goalMoved && !m_roadDone && Time.time >= m_pathAt + 2f)
            {
                float moved = Geo.FlatLen(goal - m_pathGoal);
                if (m_memRoute.Road ? moved > 20f : moved > 5f || (moved > 1f && m_corner >= m_path.Count - 1))
                {
                    m_memRoute = null;
                    m_path.Clear();
                    m_ladderAt.Clear();
                    m_corner = 0;
                    m_nextPath = 0f;
                }
            }

            // a road ends somewhere in the goal's settlement. At its last corner, search the rest of the way.
            if (m_memRoute != null && m_memRoute.Road && !m_roadDone && m_path.Count > 0 && m_corner >= m_path.Count - 1
                && Geo.FlatLen(m_path[m_path.Count - 1] - me) < 2f && Geo.FlatLen(m_path[m_path.Count - 1] - goal) > 0.5f)
            {
                m_roadDone = true;
                m_path.Clear();
                m_corner = 0;
                m_nextPath = 0f;
            }

            // the way graph's last point reached: the rest of the way, if it wasn't a straight walk, is searched as usual.
            if (m_graphRoute && m_graphTail && m_path.Count > 0 && m_corner >= m_path.Count - 1
                && Geo.FlatLen(m_path[m_path.Count - 1] - me) < 1.5f && SameFloor(m_path[m_path.Count - 1], me))
                DropGraph(false);
            // a goal that has moved on a good way since (someone being followed, a fleeing target): plan again.
            if (m_graphRoute && Geo.FlatLen(goal - m_pathGoal) > 5f && Time.time >= m_pathAt + 2f) { DropGraph(false); m_graphTried = false; }

            // long trips, and trips to another floor, ask the way graph first (doors, stairs and ladders as points).
            if (m_path.Count == 0 && !m_graphTried && m_memRoute == null && UseGraph(me, goal))
            {
                m_graphTried = true;
                if (TryGraph(me, goal) < 0) { m_graphTried = false; m_arrived = false; return goal; } // its first stretch waits for a search
            }

            // a new path soon when the goal moved on over a metre (you, an enemy), or
            // when the villager has drifted 6 m off the way (pushed, knocked back, detoured), at most every RepathMoving.
            // On the settlement's map for someone being followed too: the old way is kept until the new one is in.
            if ((!m_mapRoute || m_goalMoved) && !m_graphRoute && m_memRoute == null && m_path.Count > 0 && Time.time < m_nextPath && Time.time >= m_pathAt + Perf.RepathMoving
                && (Geo.FlatLen(goal - m_pathGoal) > 1f || OffPath(me) > 6f))
                m_nextPath = 0f;

            // in a dungeon: the first of the walking maps and the walked ground with a way all the way there (DungeonPlan).
            if (inside && !m_graphRoute && (m_path.Count == 0 || Time.time >= m_nextPath) && Time.time >= m_dungeonPlanAt
                && DungeonPlan(me, goal, out bool walked))
            {
                m_path.Clear();
                m_path.AddRange(s_dungeonPath);
                m_ladderAt.Clear();
                m_corner = 0;
                m_cornerNearIdx = -1;
                m_mapRoute = false;
                m_dungeonRoute = walked;
                m_dungeonMesh = !walked;
                m_searched = false; // not one to remember as a route
                ShortRoute = false;
                ShortBy = 0f;
                m_nextPath = Time.time + 1f; // the goal often moves in here (an enemy, you): planned again each second
                m_pathAt = Time.time;
                m_pathGoal = goal;
                m_pathFrom = me;
            }

            // a settlement-map way searched in the background has come back.
            bool pathsWay = PollMap(goal);
            bool waitMap = false;
            if (!pathsWay && !m_graphRoute && m_mapTicket == null && (m_path.Count == 0 || Time.time >= m_nextPath) && PathsFirst(me, goal))
            {
                pathsWay = TryMap(me, goal, true);
                if (!pathsWay && (m_mapTicket != null || (m_mapBusy && round != null))) waitMap = true; // being searched: wait a frame or two for it
                else if (!pathsWay && !m_mapBusy) PathsFail(); // no way on the map this trip: the game's way, without asking again
            }
            else if (!pathsWay && m_mapTicket != null && m_ticketForPaths) waitMap = true;
            if (waitMap)
            {
                if (m_path.Count == 0 && round != null) { m_arrived = false; m_ai.StopMoving(); return me; } // straight on may be the water
                if (m_path.Count == 0) { m_arrived = false; return goal; }
            }
            else if (pathsWay)
            {
                m_searched = true;
                m_pathAt = Time.time;
                m_pathGoal = goal;
                m_pathFrom = me;
            }
            else if (!m_graphRoute && (m_path.Count == 0 || Time.time >= m_nextPath))
            {
                m_searched = true;
                m_dungeonRoute = false;
                m_dungeonMesh = false;
                List<Vector3> fresh = s_route; // reused (PathBudget clears it; m_path takes a copy)
                switch (PathBudget.Get(me, goal, VillagerNavMesh.For(m_ai.m_pathAgentType), fresh))
                {
                    case PathBudget.Result.Found:
                        FireZones.PushOut(fresh, me);
                        try { RouteMemory.SteerAround(fresh, me, goal); }
                        catch (System.Exception e) { VLog.Once("routes-steer", "Couldn't steer round a trouble spot: " + e.Message); }
                        m_path.Clear();
                        m_path.AddRange(fresh);
                        m_corner = 0;
                        m_mapRoute = false;
                        NavLinks.MarkLadders(m_path, m_ladderAt); // a ladder on the game's way is climbed
                        m_cornerNearIdx = -1;
                        CheckShort(goal);
                        if (ShortRoute && !GraphLate(me, goal)) TryMap(me, goal); // the graph first: it may know the stairs
                        m_nextPath = Time.time + Perf.Repath;
                        m_pathAt = Time.time;
                        m_pathGoal = goal;
                        m_pathFrom = me;
                        break;
                    case PathBudget.Result.NoPath:
                        m_nextPath = Time.time + Perf.Repath;
                        if (!GraphLate(me, goal)) TryMap(me, goal);
                        break;
                    case PathBudget.Result.Wait:
                        // Over the village's limit this frame: keep the old path, or head straight for a frame.
                        if (m_path.Count == 0) { m_arrived = false; return goal; }
                        break;
                }
            }

            if (m_path.Count == 0)
            {
                // No path: walk straight and let the stuck check work it out.
                m_arrived = false;
                return goal;
            }

            if (m_ladderAt.Count > 0 && ClimbIfThere(me)) return m_path[Mathf.Min(m_corner, m_path.Count - 1)]; // any way
            if (m_path.Count == 0) return goal; // the map's way was dropped just now
            // a corner counts as reached only on its own floor. One straight above or below (stairs that turn back on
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
                && (inside ? ClearWide(me, m_path[m_corner + 1]) : Clear(me, m_path[m_corner + 1]))
                && (round == null || round.RoundLine(me, m_path[m_corner + 1]))) m_corner++;
            if (ShortRoute && m_corner >= m_path.Count - 1 && Geo.FlatLen(m_path[m_path.Count - 1] - me) < 1.5f)
            {
                // at the end of a way that stops on another floor: walking on won't help.
                if (m_shortAt < 0f) m_shortAt = Time.time;
                m_arrived = false;
                if (Time.time - m_shortAt > VillagerConfig.ShortRouteSeconds.Value)
                {
                    m_shortAt = Time.time;
                    LastResort(me);
                    if (m_path.Count == 0) return goal; // the teleport started a new trip (its way was cleared)
                }
                return m_path[m_path.Count - 1];
            }
            m_arrived = false;
            if (m_corner >= m_path.Count) m_corner = m_path.Count - 1; // never past the end
            return m_path[m_corner];
        }

        /// <summary>
        /// Should this trip ask the way graph first? Long trips (WayGraphMinDistance) and trips to another floor do,
        /// unless the settlement map is set to come first here: MapFirst, or a same-floor trip in a settlement with paths.
        /// </summary>
        private bool UseGraph(Vector3 me, Vector3 goal)
        {
            if (Time.time < m_graphOffUntil || !WayGraph.Suits(me, goal) || RoundMap(me, goal) != null) return false;
            if (PathsFirst(me, goal) && (VillagerConfig.MapFirst.Value || SameFloor(me, goal))) return false;
            return true;
        }

        /// <summary>The walking map found no way, or one that stops on another floor: the graph, if not asked yet. True: following its way.</summary>
        private bool GraphLate(Vector3 me, Vector3 goal)
        {
            if (m_graphTried || Time.time < m_graphOffUntil || !WayGraph.On || me.y > 4000f || goal.y > 4000f) return false;
            m_graphTried = true;
            int r = TryGraph(me, goal);
            if (r < 0) m_graphTried = false; // ask again at the next search
            return r > 0;
        }

        /// <summary>
        /// Plans the trip on the way graph and follows it. 1: following its way. 0: the graph has none. -1: its first
        /// stretch needs a walking-map search and this frame's searches are used up (try again next frame).
        /// </summary>
        private int TryGraph(Vector3 me, Vector3 goal)
        {
            if (Time.time < m_graphPlanAt) return 0;
            m_graphPlanAt = Time.time + 1.5f;
            if (!WayGraph.Route(me, goal, V, m_plan)) return 0;
            List<Vector3> lead = null;
            if (!m_plan.EntryStraight)
            {
                // the first stretch, to the graph's first point, on the walking map
                List<Vector3> fresh = s_route;
                switch (PathBudget.Get(me, m_plan.Pts[0], VillagerNavMesh.For(m_ai.m_pathAgentType), fresh))
                {
                    case PathBudget.Result.Wait: m_graphPlanAt = 0f; return -1;
                    case PathBudget.Result.NoPath: return 0;
                }
                if (fresh.Count == 0) return 0;
                Vector3 end = fresh[fresh.Count - 1];
                if (Geo.FlatLen(end - m_plan.Pts[0]) > 1.5f || !SameFloor(end, m_plan.Pts[0])) return 0; // can't reach its first point
                lead = fresh;
            }
            m_path.Clear();
            m_ladderAt.Clear();
            m_edgeAt.Clear();
            if (lead != null)
                for (int i = 0; i < lead.Count; i++)
                {
                    if (i == 0 && Geo.FlatLen(lead[0] - me) < 0.5f) continue;            // where it stands
                    if (i == lead.Count - 1 && Geo.FlatLen(lead[i] - m_plan.Pts[0]) < 0.5f) continue; // the first point follows
                    m_path.Add(lead[i]);
                    m_ladderAt.Add(null);
                    m_edgeAt.Add(-1);
                }
            int leadCount = m_path.Count;
            m_path.AddRange(m_plan.Pts);
            m_ladderAt.AddRange(m_plan.LadderAt);
            m_edgeAt.AddRange(m_plan.EdgeAt);
            for (int i = 0; i < leadCount; i++) m_ladderAt[i] = NavLinks.LadderBetween(m_path[i], m_path[i + 1]); // a ladder on the first stretch
            bool anyLadder = false;
            for (int i = 0; i < m_ladderAt.Count; i++) anyLadder |= m_ladderAt[i] != null;
            if (!anyLadder) m_ladderAt.Clear();
            m_corner = 0;
            m_cornerNearIdx = -1;
            m_graphRoute = true;
            m_usedGraph = true;
            m_graphTail = !m_plan.ExitStraight;
            m_mapRoute = false;
            m_mapTicket = null; // an answer for the map isn't wanted now
            m_nextPath = float.MaxValue;
            m_pathAt = Time.time;
            m_pathGoal = goal;
            m_pathFrom = me;
            ShortRoute = false;
            ShortBy = 0f;
            m_shortAt = -1f;
            return 1;
        }

        /// <summary>Stops following the graph's way. off: not again for 15 s (the walking map's way meanwhile).</summary>
        private void DropGraph(bool off)
        {
            m_graphRoute = false;
            m_graphTail = false;
            m_path.Clear();
            m_ladderAt.Clear();
            m_edgeAt.Clear();
            m_corner = 0;
            m_nextPath = 0f;
            if (off) m_graphOffUntil = Time.time + 15f;
        }

        /// <summary>
        /// The game found no way, or one that ends on another floor: ask the settlement's own map. Its way is kept
        /// (no new searches every 2 s) until the villager gets stuck on it.
        /// </summary>
        /// <summary>The map has no way there: not asked again this trip, unless the goal moves on a good way (someone followed).</summary>
        private void PathsFail() { m_pathsFailed = true; m_failedGoal = m_goal; NoRound = OnRound; }
        private Vector3 m_failedGoal;

        /// <summary>A trip inside a settlement that has paths: its map's way (which keeps to them) comes first.</summary>
        private bool PathsFirst(Vector3 me, Vector3 goal)
        {
            if (m_pathsFailed && m_goalMoved && Geo.FlatLen(goal - m_failedGoal) > 8f) m_pathsFailed = false;
            if (RoundMap(me, goal) != null) return !m_pathsFailed;
            bool first = VillagerConfig.MapFirst.Value; // the settlement map first for every trip inside it
            if (!(first || VillagerConfig.PreferPaths.Value) || !V.HasHome || Time.time < m_mapOffUntil || m_pathsFailed) return false;
            if (Geo.FlatLen(goal - me) < 6f) return false; // a few steps: straight there
            if (Geo.FlatLen(me - V.Center) > V.Radius + 2f || Geo.FlatLen(goal - V.Center) > V.Radius + 2f) return false;
            SettlementMap map = SettlementMap.For(V.Center, V.Radius);
            return map != null && map.Ready && (first || (VillagerConfig.PreferPaths.Value && map.HasPaths));
        }

        /// <summary>
        /// Asks the settlement map for a way, searched in the background; PollMap takes it up when it's back. True
        /// only when an answer was already there (a way at once is never the case now; kept for the callers' shape).
        /// </summary>
        private bool TryMap(Vector3 me, Vector3 goal, bool forPaths = false)
        {
            m_mapBusy = false;
            bool round = RoundMap(me, goal) != null;
            if ((Time.time < m_mapOffUntil && !round) || !V.HasHome) return false;
            if (Geo.FlatLen(me - V.Center) > V.Radius + 2f || Geo.FlatLen(goal - V.Center) > V.Radius + 2f) return false;
            if (m_mapTicket != null) return false; // one at a time
            SettlementMap map = SettlementMap.For(V.Center, V.Radius);
            if (map == null) return false;
            SettlementMap.RouteTicket t = map.RouteAsync(me, goal, round ? 60000 : forPaths && !VillagerConfig.MapFirst.Value ? 8000 : 25000, round);
            if (t == null) { m_mapBusy = map.LastBusy; return false; } // over this frame's share of searches: not a failure
            if (t.Done && !t.Found) return false; // parts of the map that never meet
            m_mapTicket = t;
            m_ticketMap = map;
            m_ticketForPaths = forPaths;
            return false;
        }

        /// <summary>The background search is done: follow its way (true), or note there was none.</summary>
        private bool PollMap(Vector3 goal)
        {
            SettlementMap.RouteTicket t = m_mapTicket;
            if (t == null) return false;
            if (!t.Done)
            {
                if (Time.time - t.AskedAt > 3f) { m_mapTicket = null; if (m_ticketForPaths) PathsFail(); } // never came back
                return false;
            }
            m_mapTicket = null;
            bool forPaths = m_ticketForPaths;
            // the goal moved on: ask again next time (someone running is a metre further by the time it's back, every time)
            if (Geo.FlatLen(t.To - goal) > (m_goalMoved ? 3f : 1f)) return false;
            List<Vector3> route = s_route;
            List<Component> ladders = s_ladders;
            if (!m_ticketMap.Finish(t, route, ladders) || route.Count == 0)
            {
                if (forPaths) PathsFail(); // no way on the map this trip: the game's way, without asking again
                return false;
            }
            m_searched = true;
            m_pathAt = Time.time;
            m_pathGoal = goal;
            m_pathFrom = V.transform.position;
            m_ladderAt.Clear();
            m_ladderAt.AddRange(ladders);
            return UseMapRoute(route, goal);
        }

        private static readonly List<Vector3> s_route = new List<Vector3>(); // reused (main thread only)
        private static readonly List<Component> s_ladders = new List<Component>();

        private bool UseMapRoute(List<Vector3> route, Vector3 goal)
        {
            Vector3 end = route[route.Count - 1];
            m_path.Clear();
            m_path.AddRange(route);
            if (Geo.FlatLen(end - goal) > 0.3f && SameFloor(end, goal)) { m_path.Add(goal); m_ladderAt.Add(null); }
            m_corner = 0;
            m_cornerNearIdx = -1;
            m_mapRoute = true;
            m_nextPath = float.MaxValue;
            ShortRoute = false;
            ShortBy = 0f;
            m_shortAt = -1f;
            return true;
        }

        /// <summary>
        /// At the foot (or top) of a ladder on the map's way: climb it the way a player does, straight to the other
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
                // a ladder on the game's (or the graph's) way, taken down since: search again.
                if (m_graphRoute) { DropGraph(true); return false; }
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
                return false;
            }
            Vector3 foot = m_path[c];
            if (Geo.FlatLen(foot - me) > 1.2f || !SameFloor(me, foot)) return false;
            Vector3 to = m_path[c + 1] + Vector3.up * 0.2f;
            bool up = to.y > me.y;
            V.TeleportTo(to);
            m_corner = c + 1;
            m_lastPos = to;
            m_progressAt = Time.time;
            m_bestDist = Geo.FlatLen(m_goal - to);
            m_arrived = false;
            return true;
        }

        private const float MaxStep = 1.05f;

        /// <summary>How far the ground falls (metres) a short way ahead in this direction. 12 when there is nothing below.</summary>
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
        /// Looks before it steps, five times a second. A drop it doesn't mean to take (the next corner isn't lower)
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
                if (!m_dropping) { m_dropping = true;  }
                return true;
            }
            m_ai.StopMoving();
            m_detourDir = -dir.normalized;
            m_detourUntil = Time.time + 0.4f;
            m_nextPath = 0f;
            PathBudget.Forget(me, m_goal, VillagerNavMesh.For(m_ai.m_pathAgentType));
            try { RouteMemory.Stuck(me); } catch { }
            m_arrived = false;
            return false;
        }

        /// <summary>
        /// A doorway is a 2 m corridor: a villager whose way goes through one first walks to a point 1 m in front of it
        /// on its middle line, then straight through to 1 m behind it, and only then turns toward where it's going.
        /// Corners of the way left on the near side are dropped, so it doesn't turn back for them.
        /// </summary>
        private const float DoorHalf = 1f;       // the corridor's length on each side of the door
        private const float DoorHalfWidth = 1.3f; // how far from a door's middle a way still goes through it
        private static readonly List<Door> s_lineSeen = new List<Door>();
        private static readonly List<Vector3> s_ahead = new List<Vector3>();
        private float m_lineScanAt;
        private Door m_lineLast;       // the door just walked through: not lined up for again at once
        private float m_lineLastUntil;
        private float m_lineSide;      // which side of the door it came from (+1 or -1 along the door's facing)

        private Vector3 LineUpForDoor(Vector3 me, Vector3 next)
        {
            if (m_lineDoor != null)
            {
                if (!m_lineDoor || Time.time > m_lineUntil) { m_lineDoor = null; return next; }
                if (!NoNewDoors && !m_doors.Open(m_lineDoor, me)) { m_lineDoor = null; return next; } // kept out, or locked
                Vector3 n = DoorNormal(m_lineDoor);
                Vector3 c = DoorCenter(m_lineDoor);
                float along = Vector3.Dot(me - c, n) * m_lineSide; // + on the near side, - once through
                if (!m_lineInDone)
                {
                    if (Geo.FlatLen(m_lineIn - me) < 0.35f || along < DoorHalf * 0.5f) m_lineInDone = true;
                    else return m_lineIn;
                }
                if (along > -DoorHalf + 0.1f) return m_lineOut; // still in the corridor: straight on
                // through: forget the corners left behind on the near side of the door.
                while (m_corner < m_path.Count - 1 && Vector3.Dot(m_path[m_corner] - c, n) * m_lineSide > -DoorHalf
                       && Geo.FlatLen(m_path[m_corner] - c) < 3f) m_corner++;
                m_lineLast = m_lineDoor;
                m_lineLastUntil = Time.time + 2f;
                m_lineDoor = null;
                return m_path.Count > 0 ? m_path[Mathf.Min(m_corner, m_path.Count - 1)] : next;
            }
            if (Time.time < m_lineScanAt) return next;
            m_lineScanAt = Time.time + 0.15f;

            // the way ahead, about 5 m of it: me, the point it's heading for, then the path's next corners.
            s_ahead.Clear();
            s_ahead.Add(me);
            s_ahead.Add(next);
            if (m_path.Count > 0 && m_corner < m_path.Count && (m_path[m_corner] - next).sqrMagnitude < 0.01f)
                for (int k = m_corner + 1; k < m_path.Count && k <= m_corner + 3; k++) s_ahead.Add(m_path[k]);

            WayGraph.DoorsNear(me, 3.5f, s_lineSeen); // the door list: no physics query, no component lookups
            for (int i = 0; i < s_lineSeen.Count; i++)
            {
                Door door = s_lineSeen[i];
                if (door == null) continue;
                if (door == m_lineLast && Time.time < m_lineLastUntil) continue;
                Vector3 n = DoorNormal(door), c = DoorCenter(door);
                if (!WayCrosses(c, n)) continue;
                if (!NoNewDoors && !m_doors.Open(door, me)) continue; // kept out, or locked: the stuck check works it out
                float sideMe = Vector3.Dot(me - c, n);
                float s = sideMe >= 0f ? 1f : -1f;
                m_lineDoor = door;
                m_lineSide = s;
                m_lineIn = c + n * s * DoorHalf;
                m_lineIn.y = me.y;
                m_lineOut = c - n * s * DoorHalf;
                // already in the doorway or close to its middle line: straight through from here
                Vector3 across = Vector3.Cross(Vector3.up, n);
                m_lineInDone = Mathf.Abs(sideMe) < DoorHalf * 0.5f
                    || (Mathf.Abs(Vector3.Dot(me - c, across)) < 0.25f && Mathf.Abs(sideMe) <= DoorHalf + 0.3f);
                m_lineUntil = Time.time + 8f;
                return m_lineInDone ? m_lineOut : m_lineIn;
            }
            return next;
        }

        /// <summary>Does the way ahead (s_ahead) pass through the door's opening?</summary>
        private static bool WayCrosses(Vector3 c, Vector3 n)
        {
            Vector3 across = Vector3.Cross(Vector3.up, n);
            float len = 0f;
            for (int k = 0; k + 1 < s_ahead.Count && len < 6f; k++)
            {
                Vector3 a = s_ahead[k], b = s_ahead[k + 1];
                len += Geo.FlatLen(b - a);
                float sa = Vector3.Dot(a - c, n), sb = Vector3.Dot(b - c, n);
                if (sa * sb > 0f || Mathf.Abs(sa - sb) < 0.001f) continue;
                Vector3 p = Vector3.Lerp(a, b, sa / (sa - sb));
                if (Mathf.Abs(Vector3.Dot(p - c, across)) <= DoorHalfWidth && p.y > c.y - 1.5f && p.y < c.y + 2.5f) return true;
            }
            return false;
        }

        /// <summary>The door piece's own position (the bottom middle of the frame) and its facing, flat.</summary>
        private static Vector3 DoorCenter(Door d)
        {
            if (WayGraph.TryDoor(d, out Vector3 c, out _)) return c;
            Piece p = d.GetComponentInParent<Piece>();
            return (p != null ? p.transform : d.transform).position;
        }

        private static Vector3 DoorNormal(Door d)
        {
            if (WayGraph.TryDoor(d, out _, out Vector3 n)) return n;
            Piece p = d.GetComponentInParent<Piece>();
            Vector3 f = (p != null ? p.transform : d.transform).forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward;
        }

        /// <summary>Does the path just found end on the goal's floor? If not, the navmesh doesn't reach it.</summary>
        private void CheckShort(Vector3 goal)
        {
            Vector3 end = m_path[m_path.Count - 1];
            bool shortNow = Geo.FlatLen(end - goal) > 1.5f || !SameFloor(end, goal);
            shortNow = shortNow && Mathf.Abs(goal.y - end.y) >= VillagerConfig.SameFloorHeight.Value; // flat misses are the stuck check's job
            if (!shortNow) m_shortAt = -1f;
            ShortRoute = shortNow;
            ShortBy = shortNow ? goal.y - end.y : 0f;
        }

        /// <summary>
        /// Are two points on the same floor? Yes when the height differs by less than SameFloorHeight; no from 2.5 m;
        /// in between, yes unless a floor or ceiling lies between them (straight above or below either point).
        /// </summary>
        internal static bool SameFloor(Vector3 a, Vector3 b)
        {
            float dy = Mathf.Abs(b.y - a.y);
            if (dy < VillagerConfig.SameFloorHeight.Value) return true;
            if (dy >= 2.5f) return false;
            return !FloorBetween(a, b);
        }

        private static readonly float[] s_landRings = { 1.2f, 2f, 0.7f, 3f }, s_clearHeights = { 0.5f, 1.4f }; // made once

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
        /// Where to land a teleport: a free spot on the goal's own floor, on this side of it, with no wall between,
        /// not the roof above it. A goal up on a roof counts as the floor beneath it, unless roofs is true (a companion
        /// going to you up there).
        /// </summary>
        internal static Vector3 LandingNear(Vector3 goal, Vector3 from, bool roofs = false)
        {
            if (!roofs && Floors.OnRoof(goal)) goal = Floors.Under(goal, from.y);
            Vector3 away = from - goal;
            away.y = 0f;
            Vector3 first = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            foreach (float r in s_landRings)
            {
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = goal + Quaternion.Euler(0f, (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 45f, 0f) * first * r;
                    RaycastHit hit;
                    if (roofs ? !Physics.Raycast(p + Vector3.up * 1.6f, Vector3.down, out hit, 3.2f, SolidMask, QueryTriggerInteraction.Ignore)
                              : !Floors.Down(p, 1.6f, 1.6f, out hit)) continue;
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
            // No free spot: a step toward where it comes from, or the goal itself when a wall is in the way (put down inside
            // a wall, the game pushes them out of it, on top as easily as beside it).
            Vector3 to = goal + first * 1.2f;
            if (!Clear(goal, to)) to = goal;
            to.y = (roofs || !Floors.Down(to, 1f, 2f, out RaycastHit under) ? goal.y + 0.1f : under.point.y) + 0.2f;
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

        /// <summary>Clear, with room for a body and not only a line: in a dungeon a thin line passes corners a villager catches on.</summary>
        internal static bool ClearWide(Vector3 a, Vector3 b)
        {
            if (!Clear(a, b)) return false;
            Vector3 d = b - a;
            float len = d.magnitude;
            return len < 0.5f || !Physics.SphereCast(a + Vector3.up * 0.95f, 0.3f, d / len, out _, len, SolidMask, QueryTriggerInteraction.Ignore);
        }

        // ---------- stuck check and last resort ----------

        private void CheckProgress(float dt, Vector3 me, float dist)
        {
            if (dist < m_bestDist - 1f)
            {
                m_bestDist = dist;
                m_progressAt = Time.time;
            }
            // reaching the next corner of the way counts too, so a way round a building (away from the goal for a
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
        /// How long without getting closer before they're moved there: StuckTeleportSeconds (5), or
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
            m_tripStuck++;
            m_nextPath = 0f; // ask for a new path next time
            try { RouteMemory.Stuck(me); } catch { }
            if (m_memRoute != null && !m_roadDone)
            {
                // Stuck on a remembered route: forget it and search like any other trip.
                RouteMemory.Failed(m_memRoute);
                m_memRoute = null;
                m_path.Clear();
            }
            PathBudget.Forget(me, m_goal, VillagerNavMesh.For(m_ai.m_pathAgentType));
            if (m_dungeonRoute)
            {
                // stuck on walked ground (a door shut since, someone in the way): the game's walking map for a few seconds.
                m_dungeonRoute = false;
                m_dungeonOffUntil = Time.time + 4f;
                m_path.Clear();
            }
            else if (m_dungeonMesh)
            {
                // stuck on the walking map's way: the walked ground first for a few seconds.
                m_dungeonMesh = false;
                m_dungeonMeshOffUntil = Time.time + 4f;
                m_path.Clear();
            }
            m_dungeonPlanAt = 0f;
            if (Hurry && FightLog.Active) FightLog.GuardStep(V, "stuck on the way: " + StuckOn(me));
            if (m_graphRoute)
            {
                // stuck on a graph way: it counts as longer for a while, and this trip takes the walking map's way.
                int c = Mathf.Clamp(m_corner, 0, m_edgeAt.Count - 1);
                WayGraph.Fail(m_edgeAt.Count > 0 ? m_edgeAt[c] : -1);
                DropGraph(true);
            }
            if (m_mapRoute)
            {
                // stuck on the map's way: back to the game's own for a while.
                m_mapRoute = false;
                m_mapOffUntil = Time.time + 15f;
                m_path.Clear();
                m_ladderAt.Clear();
                if (m_stuckCount > 3) NoRound = OnRound; // a round: the same way again a few times, then on to the next stop
            }

            Vector3 fwd = V.transform.forward;
            fwd.y = 0f;
            fwd.Normalize();
            bool lowBlocked = Physics.Raycast(me + Vector3.up * 0.35f, fwd, 1.2f, SolidMask, QueryTriggerInteraction.Ignore);
            bool highClear = !Physics.Raycast(me + Vector3.up * 1.6f, fwd, 1.2f, SolidMask, QueryTriggerInteraction.Ignore);

            if (lowBlocked && highClear && m_stuckCount <= 2 && m_char.IsOnGround() && !Burns(me, me + fwd * 1.5f))
            {
                m_char.Jump();
                m_arrived = false;
                return;
            }

            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            bool rightOpen = !Physics.Raycast(me + Vector3.up * 0.8f, right, 2f, SolidMask, QueryTriggerInteraction.Ignore);
            bool leftOpen = !Physics.Raycast(me + Vector3.up * 0.8f, -right, 2f, SolidMask, QueryTriggerInteraction.Ignore);
            if (VillagerConfig.LedgeCheck.Value) // never sidestep or back off a ledge
            {
                if (rightOpen && DropAhead(me, right, 1.5f) > MaxStep) rightOpen = false;
                if (leftOpen && DropAhead(me, -right, 1.5f) > MaxStep) leftOpen = false;
            }
            // nor into lava or a fire: the step is about this long
            if (rightOpen && Burns(me, me + right * 1.5f)) rightOpen = false;
            if (leftOpen && Burns(me, me - right * 1.5f)) leftOpen = false;
            if (rightOpen || leftOpen)
            {
                // Alternate sides on repeated tries so it doesn't bounce on the same spot.
                bool goRight = rightOpen && (!leftOpen || m_stuckCount % 2 == 1);
                m_detourDir = ((goRight ? right : -right) + fwd * 0.3f).normalized;
                m_arrived = false;
            }
            else if ((!VillagerConfig.LedgeCheck.Value || DropAhead(me, -fwd, 1.2f) <= MaxStep) && !Burns(me, me - fwd * 1.5f))
            {
                m_detourDir = -fwd;
                m_arrived = false;
            }
            else
            {
                m_arrived = false;
                return;
            }
            m_detourUntil = Time.time + 0.8f;
        }

        private static readonly RaycastHit[] s_stuckHits = new RaycastHit[8];

        /// <summary>Test builds: what's in the way it's trying to walk.</summary>
        private string StuckOn(Vector3 me)
        {
            Vector3 to = (m_path.Count > 0 ? m_path[Mathf.Clamp(m_corner, 0, m_path.Count - 1)] : m_goal) - me;
            to.y = 0f;
            if (to.sqrMagnitude < 0.04f) return "it's there";
            to.Normalize();
            foreach (float h in new[] { 0.9f, 0.35f })
            {
                int n = Physics.SphereCastNonAlloc(me + Vector3.up * h, 0.25f, to, s_stuckHits, 0.8f, SolidMask | LayerMask.GetMask("character", "character_net"), QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    Collider c = s_stuckHits[i].collider;
                    if (c == null || c.transform.IsChildOf(V.transform)) continue;
                    Character who = c.GetComponentInParent<Character>();
                    if (who != null) return who is Player ? "you" : who.GetComponent<Villager>() != null ? "a friend" : "a creature";
                    if (c.GetComponentInParent<Door>() != null) return "a door";
                    return (h < 0.5f ? "low " : "") + c.name;
                }
            }
            return Vector3.Angle(V.transform.forward, to) > 10f ? "not facing its way" : "nothing seen";
        }

        private void LastResort(Vector3 me)
        {
            m_progressAt = Time.time; // check again after the wait, whatever happens
            float wait = StuckWait(me);
            if (wait >= 999f) // the setting's way of saying never
            {
                return;
            }

            bool follow = V.CurrentMode == Villager.Mode.Follow; // you may be up on a roof yourself
            Vector3 to = LandingNear(m_goal, me, follow); // on the goal's floor, not its roof
            // the goal is up on a roof and they're under it already: nothing to gain by moving
            if (!follow && Geo.FlatLen(to - me) < 3f && SameFloor(to, me) && !SameFloor(m_goal, me) && Floors.OnRoof(m_goal)) return;
            if (FireZones.Inside(to, out _)) to = FireZones.SafeGoal(to, me);
            V.TeleportTo(to);
            Teleports++;
            NewGoal(m_goal, to);
        }

        /// <summary>How far (flat) the villager is from the stretch of the path it's walking.</summary>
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
    /// Opens doors on the way and closes them behind. Our own code; the design planned to bring in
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

        // when any villager on this game last opened or closed each door. The door's own message toggles it,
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

        // a door closed to villagers stands between this villager and where they're going.
        public float KeptOutUntil;

        public Doors(Villager v) { V = v; }

        private static readonly Collider[] s_doorCols = new Collider[32]; // reused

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
                    if (KeepOut.Closed(door) && V.CurrentMode != Villager.Mode.Follow)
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
            if (DungeonWays.Inside(me)) { m_opened.Clear(); return; } // left open in a dungeon: the others are coming through
            s_toClose.Clear();
            foreach (var kv in m_opened)
            {
                Door door = kv.Key;
                if (!door || door.m_nview == null || !door.m_nview.IsValid()) { s_toClose.Add(door); continue; }
                Vector3 dp = door.transform.position;
                if (Vector3.Distance(me, dp) < 3f && Time.time - kv.Value < 30f) continue;
                if (SomeoneIn(dp)) continue;
                if (JustTouched(door)) continue; // someone just used it; look again in half a second
                if (State(door) != 0) Toggle(door, true); // the door's own toggle: open → closed
                s_toClose.Add(door);
            }
            foreach (Door d in s_toClose) m_opened.Remove(d);
        }

        /// <summary>
        /// The door a villager is about to walk through: opened if it's shut (and they may), remembered to close behind.
        /// False when it's closed to villagers or locked.
        /// </summary>
        public bool Open(Door door, Vector3 me)
        {
            if (door == null || door.m_nview == null || !door.m_nview.IsValid()) return false;
            if (KeepOut.Closed(door) && V.CurrentMode != Villager.Mode.Follow) { KeptOutUntil = Time.time + 3f; return false; }
            if (State(door) != 0) return true; // open already
            if (m_opened.ContainsKey(door) || JustTouched(door)) return true; // opening now
            if (!TryOpen(door, me)) return door.m_keyItem == null && !Wards.Blocks(door.transform.position, V.OwnerId);
            m_opened[door] = Time.time;
            return true;
        }

        private bool TryOpen(Door door, Vector3 me)
        {
            if (door.m_nview == null || !door.m_nview.IsValid()) return false;
            if (door.m_keyItem != null) return false;          // locked doors stay yours
            if (Wards.Blocks(door.transform.position, V.OwnerId)) return false; // another player's ward
            if (State(door) != 0) return false;                 // already open: leave it as it is, don't close it later
            if (JustTouched(door)) return false;                // another villager is opening it right now
            bool forward = Vector3.Dot(door.transform.forward, (me - door.transform.position).normalized) < 0f;
            Toggle(door, forward);
            return true;
        }

        private static int State(Door door) => door.m_nview.GetZDO().GetInt("state", 0);

        private static bool SomeoneIn(Vector3 doorway)
        {
            Nearby.Near(doorway, 2.5f, s_near); // only the characters around the doorway (a margin: this frame may have moved them)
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
