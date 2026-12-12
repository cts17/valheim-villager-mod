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
        public int RememberedTrips { get; private set; }

        /// <summary>What the mover is doing, for villager_debug.</summary>
        public string State { get; private set; } = "idle";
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
        public bool MoveTo(Vector3 pos, float reach, float dt)
        {
            Vector3 me = V.transform.position;
            Vector3 goal = FireZones.SafeGoal(pos, me);

            if (!m_hasGoal || (goal - m_goal).sqrMagnitude > 1f) NewGoal(goal, me);

            float dist = Flat(goal - me);
            if (dist <= reach && Mathf.Abs(goal.y - me.y) < 2.5f)
            {
                FinishTrip(goal, me);
                Stop();
                State = "arrived";
                return true;
            }

            m_doors.Tick(dt, me, NoNewDoors ? Vector3.zero : goal - me); // 0.36.0: a fight opens no doors
            CheckProgress(dt, me, dist);
            if (!m_hasGoal) return false; // teleported this frame
            if (m_trail.Count < MaxTrail && Flat(me - m_trail[m_trail.Count - 1]) > 2.5f) m_trail.Add(me);

            bool run = dist > 12f && V.m_food.CanRun(dt); // phase 4: running uses stamina
            if (Time.time < m_detourUntil)
            {
                m_ai.MoveTowards(m_detourDir, false);
                return false;
            }

            Vector3 next = NextPoint(me, goal, dist);
            Vector3 dir = next - me;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return false;
            dir = FireZones.Deflect(me, dir);
            m_ai.MoveTowards(dir.normalized, run);
            return false;
        }

        public void Stop()
        {
            m_hasGoal = false;
            m_path.Clear();
            m_ai.StopMoving();
            m_doors.Tick(0f, V.transform.position, Vector3.zero);
        }

        /// <summary>Called every frame, also when the villager isn't walking, so doors still close behind it.</summary>
        public void Idle(float dt)
        {
            m_doors.Tick(dt, V.transform.position, Vector3.zero);
        }

        public int OpenDoors => m_doors.Count;

        /// <summary>0.36.0: set by a fight for one MoveTo: doors on the way stay shut (they still close behind).</summary>
        public bool NoNewDoors;

        private void NewGoal(Vector3 goal, Vector3 me)
        {
            m_goal = goal;
            m_hasGoal = true;
            m_path.Clear();
            m_corner = 0;
            m_nextPath = 0f;
            m_pathFailed = false;
            m_bestDist = Flat(goal - me);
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
        }

        /// <summary>Phase 10: a trip that went well and needed a path search is remembered for next time.</summary>
        private void FinishTrip(Vector3 goal, Vector3 me)
        {
            if (!m_hasGoal) return;
            if (m_memRoute != null) { RememberedTrips++; return; }
            if (!m_searched || m_tripStuck > 1) return;
            if (m_trail.Count >= MaxTrail) return; // too long to have kept every step
            var trail = new List<Vector3>(m_trail);
            if (Flat(trail[trail.Count - 1] - me) > 0.5f) trail.Add(me);
            try { RouteMemory.Remember(m_tripStart, goal, trail); }
            catch (System.Exception e) { VLog.Once("routes-remember", "Couldn't remember a route: " + e.Message); }
        }

        // ---------- route ----------

        private Vector3 NextPoint(Vector3 me, Vector3 goal, float dist)
        {
            // Close and nothing in the way: walk straight, no search at all.
            if (dist < 8f && Clear(me, goal))
            {
                State = "walking straight";
                return goal;
            }

            // Phase 10: a remembered route from here to the goal saves the search (and the new searches every 2 s).
            if (m_path.Count == 0 && !m_triedMemory)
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
                && Flat(m_path[m_path.Count - 1] - me) < 2f && Flat(m_path[m_path.Count - 1] - goal) > 0.5f)
            {
                m_roadDone = true;
                m_path.Clear();
                m_corner = 0;
                m_nextPath = 0f;
            }

            if (m_path.Count == 0 || Time.time >= m_nextPath)
            {
                m_searched = true;
                var fresh = new List<Vector3>();
                switch (PathBudget.Get(me, goal, m_ai.m_pathAgentType, fresh))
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
                        m_pathFailed = false;
                        m_nextPath = Time.time + 2f;
                        break;
                    case PathBudget.Result.NoPath:
                        m_pathFailed = true;
                        m_nextPath = Time.time + 2f;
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

            while (m_corner < m_path.Count - 1 && Flat(m_path[m_corner] - me) < 0.8f) m_corner++;
            // Skip ahead when a later corner is in plain sight (smoother, fewer zigzags).
            if (m_corner < m_path.Count - 1 && Flat(m_path[m_corner + 1] - me) < 6f && Clear(me, m_path[m_corner + 1])) m_corner++;
            State = m_memRoute != null && !m_roadDone ? $"following a remembered {(m_memRoute.Road ? "road" : "route")} ({m_path.Count - m_corner} corners left)" : $"following a path ({m_path.Count - m_corner} corners left)";
            return m_path[m_corner];
        }

        /// <summary>Nothing solid between two points at knee and chest height.</summary>
        internal static bool Clear(Vector3 a, Vector3 b)
        {
            foreach (float h in new[] { 0.5f, 1.4f })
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

            m_stuckTimer += dt;
            if (m_stuckTimer >= 1f)
            {
                m_stuckTimer = 0f;
                float moved = Flat(me - m_lastPos);
                m_lastPos = me;
                if (moved < 0.3f && Time.time >= m_detourUntil) Unstick(me);
                else if (moved >= 0.3f) m_stuckCount = 0;
            }

            if (Time.time - m_progressAt > 20f) LastResort(me);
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
            PathBudget.Forget(me, m_goal, m_ai.m_pathAgentType);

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
            if (rightOpen || leftOpen)
            {
                // Alternate sides on repeated tries so it doesn't bounce on the same spot.
                bool goRight = rightOpen && (!leftOpen || m_stuckCount % 2 == 1);
                m_detourDir = ((goRight ? right : -right) + fwd * 0.3f).normalized;
                State = "sidestepping";
            }
            else
            {
                m_detourDir = -fwd;
                State = "stepping back";
            }
            m_detourUntil = Time.time + 0.8f;
            if (VLog.On) VLog.Job(V, "mover", $"stuck: {State}", 5f);
        }

        private void LastResort(Vector3 me)
        {
            m_progressAt = Time.time; // check again in 20 s whatever happens
            float far = VillagerConfig.TeleportMinPlayerDistance.Value;
            if (Players.AnyWithin(me, far) || Players.AnyWithin(m_goal, far))
            {
                if (VLog.On) VLog.Job(V, "mover", $"no progress for 20 s, but a player is within {far:0} m, so no teleport", 20f);
                return;
            }

            Vector3 to = m_goal + (me - m_goal).normalized * 1.2f;
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetSolidHeight(to, out float h)) to.y = h + 0.2f;
            if (FireZones.Inside(to, out _)) to = FireZones.SafeGoal(to, me);
            if (VLog.On) VLog.Job(V, "mover", $"no progress for 20 s and no player near: teleporting to {to}");
            V.TeleportTo(to);
            Teleports++;
            NewGoal(m_goal, to);
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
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

        public int Count => m_opened.Count;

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
                if (State(door) != 0) door.m_nview.InvokeRPC("UseDoor", true); // the door's own toggle: open → closed
                s_toClose.Add(door);
            }
            foreach (Door d in s_toClose) m_opened.Remove(d);
        }

        private bool TryOpen(Door door, Vector3 me)
        {
            if (door.m_nview == null || !door.m_nview.IsValid()) return false;
            if (door.m_keyItem != null) return false;          // locked doors stay yours
            if (State(door) != 0) return false;                 // already open: leave it as it is, don't close it later
            bool forward = Vector3.Dot(door.transform.forward, (me - door.transform.position).normalized) < 0f;
            door.m_nview.InvokeRPC("UseDoor", forward);
            if (VLog.On) VLog.Job(V, "mover", "opened a door", 5f);
            return true;
        }

        private static int State(Door door) => door.m_nview.GetZDO().GetInt("state", 0);

        private static bool SomeoneIn(Vector3 doorway)
        {
            foreach (Character c in Character.GetAllCharacters())
                if (c && Vector3.Distance(c.transform.position, doorway) < 1.6f) return true;
            return false;
        }
    }
}
