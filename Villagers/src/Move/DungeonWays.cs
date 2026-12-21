using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Finding the way in dungeons (crypts, caves, anything the game puts up in the sky).
    ///
    /// The walking map may have no way through a dungeon's rooms and corridors (or isn't built yet), and a villager with no
    /// way walks straight at its goal, into the wall. But everywhere you and your villagers have walked in this dungeon is ground
    /// someone can walk. So while anyone is inside, each game keeps a small map of footsteps: a point every metre and a
    /// half someone walked, joined to the point they came from, and to points close by that can see each other
    /// (shortcuts, and where two trails cross). A trip the villagers' walking map has no full way for is planned on it: from a point the villager
    /// can see, along the walked ways, to a point that can see the goal. When it has no way either, the game's own map is
    /// asked. Nothing is saved or sent; the map is dropped when nobody has been inside for two minutes.
    /// </summary>
    internal static class DungeonWays
    {
        private sealed class Node
        {
            public Vector3 Pos;
            public long Cell;
            public readonly List<int> Links = new List<int>();
        }

        private const float Cell = 4f;
        private const float Step = 1.5f;      // a new point every 1.5 m walked
        private const float Same = 1.1f;      // a point this close (on the same floor) is reused
        private const float Shortcut = 3.5f;  // points this close that can see each other are joined
        private const float Reach = 10f;      // a trip's start and goal join points this close that they can see
        private const int MaxNodes = 3000;

        private static readonly List<Node> s_nodes = new List<Node>();
        private static readonly Dictionary<long, List<int>> s_cells = new Dictionary<long, List<int>>();
        private static readonly Dictionary<int, int> s_last = new Dictionary<int, int>(); // walker instance id -> its last point
        private static float s_tickAt, s_pokeAt, s_insideAt = -1000f;

        /// <summary>Up in the sky, where the game puts dungeon and house interiors.</summary>
        internal static bool Inside(Vector3 p) => p.y > FollowerCatchUp.InteriorHeight;

        internal static bool On => VillagerConfig.DungeonWays == null || VillagerConfig.DungeonWays.Value;

        internal static void ResetWorld()
        {
            s_nodes.Clear(); s_cells.Clear(); s_last.Clear();
            s_tickAt = 0f; s_pokeAt = 0f; s_insideAt = -1000f;
        }

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
        private static long KeyOf(Vector3 p) => Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));

        // ---------- recording footsteps ----------

        /// <summary>From the village clock, four times a second: where everyone inside a dungeon stands now.</summary>
        internal static void Tick()
        {
            if (Time.time < s_tickAt) return;
            s_tickAt = Time.time + 0.25f;
            KeepMapBuilt();
            if (!On) { if (s_nodes.Count > 0) ResetWorld(); return; }
            try
            {
                foreach (Player p in Player.GetAllPlayers()) Walked(p);
                foreach (Villager v in Villager.Instances)
                    if (v != null && v.IsValid && v.IsRunHere && !v.IsDown) Walked(v.m_humanoid);
                if (s_nodes.Count > 0 && Time.time - s_insideAt > 120f) ResetWorld(); // nobody inside for a while
            }
            catch (System.Exception e) { VLog.Once("dungeon-ways", "Couldn't record dungeon footsteps: " + e.Message); }
        }

        /// <summary>
        /// The game builds a walking map only where a way is asked for, square by square. While villagers this game runs are
        /// inside, the squares round them are asked for every 2 s, so the map is there before the fight starts.
        /// </summary>
        private static void KeepMapBuilt()
        {
            if (Time.time < s_pokeAt) return;
            s_pokeAt = Time.time + 2f;
            if (Pathfinding.instance == null) return;
            try
            {
                foreach (Villager v in Villager.Instances)
                    if (v != null && v.IsValid && v.IsRunHere && !v.IsDown && Inside(v.transform.position))
                        Pathfinding.instance.PokeArea(v.transform.position, VillagerNavMesh.For(Pathfinding.AgentType.Humanoid));
            }
            catch (System.Exception e) { VLog.Once("dungeon-poke", "Couldn't keep the dungeon's walking map built: " + e.Message); }
        }

        private static void Walked(Character c)
        {
            if (c == null || c.IsDead()) return;
            Vector3 pos = c.transform.position;
            int who = c.GetInstanceID();
            if (!Inside(pos)) { s_last.Remove(who); return; }
            s_insideAt = Time.time;
            if (!c.IsOnGround() || c.IsSwimming()) return; // jumping or falling: not ground to plan on
            bool had = s_last.TryGetValue(who, out int last) && last < s_nodes.Count;
            if (had && FlatDist(s_nodes[last].Pos, pos) < Step && Mathf.Abs(s_nodes[last].Pos.y - pos.y) < 1f) return; // not far enough yet
            int here = Nearest(pos, Same, false);
            if (here < 0)
            {
                if (s_nodes.Count >= MaxNodes) return;
                here = Add(pos);
                JoinNear(here);
            }
            // walked from its last point to here: they're joined (unless it was a teleport or a fall)
            if (had && here != last && Vector3.Distance(s_nodes[last].Pos, pos) < Step * 3f && Mathf.Abs(s_nodes[last].Pos.y - pos.y) < 1.5f)
                Link(last, here);
            s_last[who] = here;
        }

        private static int Add(Vector3 pos)
        {
            var n = new Node { Pos = pos, Cell = KeyOf(pos) };
            s_nodes.Add(n);
            int id = s_nodes.Count - 1;
            if (!s_cells.TryGetValue(n.Cell, out List<int> l)) s_cells[n.Cell] = l = new List<int>();
            l.Add(id);
            return id;
        }

        private static void Link(int a, int b)
        {
            if (a == b) return;
            List<int> la = s_nodes[a].Links;
            if (!la.Contains(b)) la.Add(b);
            List<int> lb = s_nodes[b].Links;
            if (!lb.Contains(a)) lb.Add(a);
        }

        /// <summary>A new point is joined to points close by, on its floor, with nothing between them.</summary>
        private static void JoinNear(int id)
        {
            Vector3 p = s_nodes[id].Pos;
            int made = 0;
            ForNear(p, Shortcut, o =>
            {
                if (o == id || made >= 6) return;
                Vector3 q = s_nodes[o].Pos;
                if (Mathf.Abs(q.y - p.y) > 0.6f || !Mover.ClearWide(p, q)) return;
                Link(id, o);
                made++;
            });
        }

        private static readonly List<int> s_near = new List<int>();

        private static void ForNear(Vector3 p, float r, System.Action<int> each)
        {
            s_near.Clear();
            int cells = Mathf.CeilToInt(r / Cell);
            int cx = Mathf.FloorToInt(p.x / Cell), cz = Mathf.FloorToInt(p.z / Cell);
            float r2 = r * r;
            for (int x = cx - cells; x <= cx + cells; x++)
                for (int z = cz - cells; z <= cz + cells; z++)
                {
                    if (!s_cells.TryGetValue(Key(x, z), out List<int> l)) continue;
                    foreach (int id in l)
                        if ((s_nodes[id].Pos - p).sqrMagnitude <= r2) s_near.Add(id);
                }
            foreach (int id in s_near) each(id);
        }

        /// <summary>The nearest point within r on about the same floor; seen: only one with nothing in between.</summary>
        private static int Nearest(Vector3 p, float r, bool seen)
        {
            int best = -1;
            float bestD = float.MaxValue;
            ForNear(p, r, id =>
            {
                Vector3 q = s_nodes[id].Pos;
                if (Mathf.Abs(q.y - p.y) > 1f) return;
                float d = (q - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = id; }
            });
            if (best >= 0 && seen && !Mover.Clear(p, s_nodes[best].Pos)) return -1;
            return best;
        }

        private static float FlatDist(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

        // ---------- planning a trip ----------

        private static readonly List<int> s_starts = new List<int>(), s_ends = new List<int>();
        private static readonly List<float> s_startCost = new List<float>(), s_endCost = new List<float>();
        private static float[] s_g = new float[0];
        private static int[] s_from = new int[0];
        private static bool[] s_done = new bool[0];
        private static readonly List<int> s_open = new List<int>();
        private static readonly List<int> s_chain = new List<int>();

        /// <summary>
        /// A way from 'from' to 'to' along walked ground, into 'path' (its points, then the goal). False when the map
        /// has no way: neither end can see a point, or the points aren't joined.
        /// </summary>
        internal static bool Route(Vector3 from, Vector3 to, List<Vector3> path)
        {
            path.Clear();
            if (!On || s_nodes.Count < 2 || !Inside(from)) return false;
            try
            {
                Ends(from, s_starts, s_startCost);
                if (s_starts.Count == 0) return false;
                Ends(to, s_ends, s_endCost);
                if (s_ends.Count == 0) return false;

                int n = s_nodes.Count;
                if (s_g.Length < n) { int size = Mathf.Max(n, s_g.Length * 2, 64); s_g = new float[size]; s_from = new int[size]; s_done = new bool[size]; }
                for (int i = 0; i < n; i++) { s_g[i] = float.MaxValue; s_from[i] = -1; s_done[i] = false; }
                s_open.Clear();
                for (int i = 0; i < s_starts.Count; i++) { s_g[s_starts[i]] = s_startCost[i]; s_open.Add(s_starts[i]); }

                float best = float.MaxValue;
                int last = -1, guard = 6000;
                while (s_open.Count > 0 && guard-- > 0)
                {
                    // the open point with the least cost plus the straight line left (the lists are short)
                    int at = 0;
                    float atF = float.MaxValue;
                    for (int i = 0; i < s_open.Count; i++)
                    {
                        int id = s_open[i];
                        float f = s_g[id] + Vector3.Distance(s_nodes[id].Pos, to);
                        if (f < atF) { atF = f; at = i; }
                    }
                    int cur = s_open[at];
                    s_open[at] = s_open[s_open.Count - 1];
                    s_open.RemoveAt(s_open.Count - 1);
                    if (s_done[cur]) continue;
                    if (atF >= best) break;
                    s_done[cur] = true;
                    int e = s_ends.IndexOf(cur);
                    if (e >= 0 && s_g[cur] + s_endCost[e] < best) { best = s_g[cur] + s_endCost[e]; last = cur; }
                    foreach (int o in s_nodes[cur].Links)
                    {
                        if (s_done[o]) continue;
                        float g = s_g[cur] + Vector3.Distance(s_nodes[cur].Pos, s_nodes[o].Pos);
                        if (g >= s_g[o]) continue;
                        s_g[o] = g;
                        s_from[o] = cur;
                        s_open.Add(o);
                    }
                }
                if (last < 0) return false;

                s_chain.Clear();
                for (int c = last; c >= 0; c = s_from[c]) s_chain.Add(c);
                s_chain.Reverse();
                foreach (int id in s_chain) path.Add(s_nodes[id].Pos);
                path.Add(to);
                return true;
            }
            catch (System.Exception e)
            {
                VLog.Once("dungeon-route", "Couldn't plan a way in the dungeon: " + e.Message);
                path.Clear();
                return false;
            }
        }

        /// <summary>Up to 5 points within Reach of p, on about its floor, that p can see, with what getting there costs.</summary>
        private static void Ends(Vector3 p, List<int> ids, List<float> cost)
        {
            ids.Clear();
            cost.Clear();
            s_byDist.Clear();
            ForNear(p, Reach, id =>
            {
                if (Mathf.Abs(s_nodes[id].Pos.y - p.y) <= 1.5f) s_byDist.Add(id);
            });
            s_byDist.Sort((a, b) => (s_nodes[a].Pos - p).sqrMagnitude.CompareTo((s_nodes[b].Pos - p).sqrMagnitude));
            int looked = 0;
            foreach (int id in s_byDist)
            {
                if (ids.Count >= 5 || looked++ >= 12) break;
                if (!Mover.Clear(p, s_nodes[id].Pos)) continue;
                ids.Add(id);
                cost.Add(Vector3.Distance(p, s_nodes[id].Pos));
            }
        }

        private static readonly List<int> s_byDist = new List<int>();
    }
}
