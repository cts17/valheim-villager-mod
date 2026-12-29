using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>The sea as the planner sees it: one depth for every square of the game's map, and which squares are explored.</summary>
    internal sealed class SeaMap
    {
        public int Size;                         // squares across; the world's centre is in the middle
        public float Cell;                       // metres to a square
        public byte[] Depth;                     // quarter metres of water, 0: dry
        public bool[] Seen;                      // explored
        public Func<float, float, bool> Hot;     // Ashlands water at x, z, for a ship that can't take it; null: any water will do

        public int At(float x, float z)
        {
            int cx = (int)Math.Floor(x / Cell) + Size / 2, cz = (int)Math.Floor(z / Cell) + Size / 2;
            cx = Math.Max(0, Math.Min(Size - 1, cx));
            cz = Math.Max(0, Math.Min(Size - 1, cz));
            return cz * Size + cx;
        }
        public float X(int i) => (i % Size - Size / 2 + 0.5f) * Cell;
        public float Z(int i) => (i / Size - Size / 2 + 0.5f) * Cell;
    }

    internal struct SeaPoint
    {
        public float X, Z;
        public byte Room;   // on a route: squares of deep water beside the leg from here, 1 (a narrow) to 3 or more; 0: not known
        public SeaPoint(float x, float z, byte room = 3) { X = x; Z = z; Room = room; }
        public float To(SeaPoint o) { float dx = o.X - X, dz = o.Z - Z; return (float)Math.Sqrt(dx * dx + dz * dz); }
    }

    internal enum SeaAnswer
    {
        Route,       // all the way, or to the nearest deep water when the spot is on land or in shallows
        Unexplored,  // the spot itself isn't explored
        Fog,         // unexplored water is in the way
        Hot,         // Ashlands water is in the way, or at the spot
        NoWay,       // no way by water
        NoSea        // the ship isn't near any deep water
    }

    internal sealed class SeaPlan
    {
        public SeaAnswer Answer;
        public List<SeaPoint> Route;   // for Route; otherwise as near as she can get, or null when that's no nearer than here
        public float Short;            // from the route's end to the spot
    }

    /// <summary>
    /// A ship's way over the map: through explored water at least 3 m deep, keeping off the shore where there is room, in as few
    /// straight legs as that allows. No game code here: it runs on a thread of its own, and in the tests on made-up maps.
    /// </summary>
    internal static class SeaRouteRules
    {
        private const int Deep = 12;             // quarter metres
        private const int Wet = 2;
        private const int Room = 6;              // squares off the shore from where nothing more is gained
        private const int EdgeRoom = 2;          // squares kept from the edge of the explored part
        private const int NearStart = 8;         // this close to the ship any water will do: she got there
        private const float WorldEdge = 10000f;
        private const int MostPoints = 120;

        /// <summary>blocks: places found in the way before, that aren't on the map (x, z, metres round it).</summary>
        public static SeaPlan Plan(SeaMap m, SeaPoint from, SeaPoint to, List<float[]> blocks = null)
        {
            int start = m.At(from.X, from.Z), pin = m.At(to.X, to.Z);
            var here = new Water(m, start, blocks, true, true);
            var got = new Flood(here, start, to);
            var plan = new SeaPlan();
            if (got.Best < 0) { plan.Answer = SeaAnswer.NoSea; return plan; }

            // the deep water nearest the spot, reachable or not, tells what a spot on land or in shallows is about
            bool seen = m.Seen[pin];
            int want = seen ? here.Nearest(to, Math.Max(got.BestAway, 60f) + 40f) : pin;
            bool there = seen && (want < 0 || got.Has(want) || got.BestAway <= Away(m, want, to) + 100f);
            if (m.Hot != null && m.Hot(to.X, to.Z)) { plan.Answer = SeaAnswer.Hot; there = false; }
            else if (there) plan.Answer = SeaAnswer.Route;
            else if (!seen) plan.Answer = SeaAnswer.Unexplored;
            else if (new Flood(new Water(m, start, blocks, false, true), start, to).Has(want)) plan.Answer = SeaAnswer.Fog;
            else if (m.Hot != null && new Flood(new Water(m, start, blocks, true, false), start, to).Has(want)) plan.Answer = SeaAnswer.Hot;
            else plan.Answer = SeaAnswer.NoWay;

            if (!there && from.To(to) - got.BestAway < 100f) { plan.Short = from.To(to); return plan; }
            List<int> path = Search(here, got, start, got.Best);
            plan.Route = Straighten(here, path, from);
            // in the very square of the spot: to the spot itself
            if (got.Best == pin) plan.Route[plan.Route.Count - 1] = new SeaPoint(to.X, to.Z);
            plan.Short = plan.Route[plan.Route.Count - 1].To(to);
            return plan;
        }

        /// <summary>What to plan round when something bars the way there: wider with every try, but never where the ship is.</summary>
        public static float[] Block(SeaPoint ship, SeaPoint at, int tries)
        {
            float wide = 26f + 20f * Math.Max(0, tries), d = ship.To(at), ahead = Math.Max(d, wide + 20f);
            if (d < 1f) return new[] { at.X, at.Z, 10f };
            return new[] { ship.X + (at.X - ship.X) / d * ahead, ship.Z + (at.Z - ship.Z) / d * ahead, wide };
        }

        private static float Away(SeaMap m, int i, SeaPoint p) => new SeaPoint(m.X(i), m.Z(i)).To(p);

        /// <summary>Which squares a ship may use, and what each costs.</summary>
        private sealed class Water
        {
            public readonly SeaMap M;
            public readonly byte[] Off;  // squares to the nearest that's too shallow, 0 to Room; 0: this one is
            private readonly byte[] m_in; // squares to the nearest unexplored, 0 to EdgeRoom; null: explored or not is all the same
            private readonly bool m_hot;
            private readonly int m_sx, m_sz;
            private readonly HashSet<int> m_blocked = new HashSet<int>();

            public Water(SeaMap m, int start, List<float[]> blocks, bool explored, bool hot)
            {
                M = m;
                m_hot = hot && m.Hot != null;
                m_sx = start % m.Size;
                m_sz = start / m.Size;
                Off = From(m.Size, i => m.Depth[i] < Deep, Room);
                if (explored) m_in = From(m.Size, i => !m.Seen[i], EdgeRoom);
                if (blocks == null) return;
                foreach (float[] b in blocks)
                {
                    int c = m.At(b[0], b[1]), r = (int)Math.Ceiling(b[2] / m.Cell);
                    for (int z = Math.Max(0, c / m.Size - r); z <= Math.Min(m.Size - 1, c / m.Size + r); z++)
                        for (int x = Math.Max(0, c % m.Size - r); x <= Math.Min(m.Size - 1, c % m.Size + r); x++)
                        {
                            int i = z * m.Size + x;
                            if (new SeaPoint(m.X(i), m.Z(i)).To(new SeaPoint(b[0], b[1])) <= b[2]) m_blocked.Add(i);
                        }
                }
            }

            /// <summary>Squares to the nearest marked one, counted as a chess king walks, up to most.</summary>
            private static byte[] From(int n, Func<int, bool> marked, int most)
            {
                var d = new byte[n * n];
                for (int z = 0, i = 0; z < n; z++)
                    for (int x = 0; x < n; x++, i++)
                    {
                        if (marked(i)) continue;
                        int v = most;
                        if (x > 0) v = Math.Min(v, d[i - 1] + 1);
                        if (z > 0)
                        {
                            v = Math.Min(v, d[i - n] + 1);
                            if (x > 0) v = Math.Min(v, d[i - n - 1] + 1);
                            if (x < n - 1) v = Math.Min(v, d[i - n + 1] + 1);
                        }
                        d[i] = (byte)v;
                    }
                for (int z = n - 1, i = n * n - 1; z >= 0; z--)
                    for (int x = n - 1; x >= 0; x--, i--)
                    {
                        int v = d[i];
                        if (v == 0) continue;
                        if (x < n - 1) v = Math.Min(v, d[i + 1] + 1);
                        if (z < n - 1)
                        {
                            v = Math.Min(v, d[i + n] + 1);
                            if (x < n - 1) v = Math.Min(v, d[i + n + 1] + 1);
                            if (x > 0) v = Math.Min(v, d[i + n - 1] + 1);
                        }
                        d[i] = (byte)v;
                    }
                return d;
            }

            /// <summary>Deep, explored and inside the edge.</summary>
            private bool Good(int i) => Off[i] > 0 && (m_in == null || m_in[i] >= EdgeRoom);

            /// <summary>What a square costs to cross, for each square's length; 0: she can't.</summary>
            public float Cost(int i)
            {
                int dx = Math.Abs(i % M.Size - m_sx), dz = Math.Abs(i / M.Size - m_sz), d = Math.Max(dx, dz);
                if (m_blocked.Count > 0 && d > 1 && m_blocked.Contains(i)) return 0f;
                if (Good(i))
                {
                    float x = M.X(i), z = M.Z(i);
                    if (x * x + z * z > WorldEdge * WorldEdge) return 0f;
                    if (m_hot && d > 2 && M.Hot(x, z)) return 0f;
                    return Off[i] == 1 ? 6f : 1f + 2f * (Room - Off[i]) / Room; // a narrow only when the way round is long
                }
                bool any = m_in == null || m_in[i] > 0;
                return any && ((d <= NearStart && M.Depth[i] >= Wet) || d <= 2) ? 8f : 0f;
            }

            /// <summary>The deep square nearest a spot, reachable or not, no further than that; -1: none.</summary>
            public int Nearest(SeaPoint p, float within)
            {
                int c = M.At(p.X, p.Z), cx = c % M.Size, cz = c / M.Size, best = -1;
                float bestAway = within;
                int most = Math.Min(M.Size, (int)Math.Ceiling(within / M.Cell) + 1);
                for (int r = 0; r <= most && (r - 1) * M.Cell <= bestAway; r++)
                    for (int z = Math.Max(0, cz - r); z <= Math.Min(M.Size - 1, cz + r); z++)
                    {
                        bool whole = z == cz - r || z == cz + r;
                        for (int x = cx - r; x <= cx + r; x += whole || r == 0 ? 1 : 2 * r)
                        {
                            if (x < 0 || x >= M.Size) continue;
                            int i = z * M.Size + x;
                            if (!Good(i)) continue;
                            float away = Away(M, i, p);
                            if (away < bestAway) { bestAway = away; best = i; }
                        }
                    }
                return best;
            }
        }

        /// <summary>Every square she can get to, and the best of them to stop in for the spot.</summary>
        private sealed class Flood
        {
            private readonly bool[] m_in;
            public readonly int Best = -1;
            public readonly float BestAway = float.MaxValue;
            public int MinX = int.MaxValue, MinZ = int.MaxValue, MaxX = -1, MaxZ = -1;
            public bool Has(int i) => i >= 0 && m_in[i];

            public Flood(Water w, int start, SeaPoint to)
            {
                SeaMap m = w.M;
                int n = m.Size;
                m_in = new bool[n * n];
                var queue = new Queue<int>();
                m_in[start] = true;
                queue.Enqueue(start);
                // a stop with room to lie in is better, as long as it's hardly further off
                int close = -1;
                float closeAway = float.MaxValue, roomAway = float.MaxValue;
                int room = -1;
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue(), x = i % n, z = i / n;
                    if (x < MinX) MinX = x;
                    if (x > MaxX) MaxX = x;
                    if (z < MinZ) MinZ = z;
                    if (z > MaxZ) MaxZ = z;
                    if (w.Off[i] > 0)
                    {
                        float away = Away(m, i, to);
                        if (away < closeAway) { closeAway = away; close = i; }
                        if (w.Off[i] >= 3 && away < roomAway) { roomAway = away; room = i; }
                    }
                    if (x > 0) Look(w, queue, i - 1);
                    if (x < n - 1) Look(w, queue, i + 1);
                    if (z > 0) Look(w, queue, i - n);
                    if (z < n - 1) Look(w, queue, i + n);
                }
                bool wide = room >= 0 && roomAway <= closeAway + 100f;
                Best = wide ? room : close;
                BestAway = wide ? roomAway : closeAway;
            }

            private void Look(Water w, Queue<int> queue, int i)
            {
                if (m_in[i] || w.Cost(i) <= 0f) return;
                m_in[i] = true;
                queue.Enqueue(i);
            }
        }

        /// <summary>The cheapest way between two squares that are known to be joined (A*).</summary>
        private static List<int> Search(Water w, Flood got, int start, int goal)
        {
            SeaMap m = w.M;
            int n = m.Size, ox = got.MinX, oz = got.MinZ, wide = got.MaxX - ox + 1, high = got.MaxZ - oz + 1;
            var g = new float[wide * high];
            var back = new int[wide * high];
            for (int i = 0; i < g.Length; i++) g[i] = float.MaxValue;
            int Slot(int i) => (i / n - oz) * wide + i % n - ox;
            int gx = goal % n, gz = goal / n;
            float Guess(int i)
            {
                int dx = Math.Abs(i % n - gx), dz = Math.Abs(i / n - gz);
                return Math.Max(dx, dz) + 0.4142f * Math.Min(dx, dz);
            }
            var open = new Heap();
            g[Slot(start)] = 0f;
            back[Slot(start)] = -1;
            open.Push(Guess(start), start);
            while (open.Count > 0)
            {
                int i = open.Pop(out float f);
                float gi = g[Slot(i)];
                if (f > gi + Guess(i) + 0.01f) continue; // an older, dearer entry
                if (i == goal) break;
                float ci = w.Cost(i);
                int x = i % n, z = i / n;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int nx = x + dx, nz = z + dz;
                        if (nx < ox || nx > got.MaxX || nz < oz || nz > got.MaxZ) continue;
                        int j = nz * n + nx;
                        if (!got.Has(j)) continue;
                        if (dx != 0 && dz != 0 && (!got.Has(z * n + nx) || !got.Has(nz * n + x))) continue; // not between two corners
                        float to = gi + (dx != 0 && dz != 0 ? 1.4142f : 1f) * 0.5f * (ci + w.Cost(j));
                        int s = Slot(j);
                        if (to >= g[s] - 0.0001f) continue;
                        g[s] = to;
                        back[s] = i;
                        open.Push(to + Guess(j), j);
                    }
            }
            var path = new List<int>();
            for (int i = goal; i >= 0; i = back[Slot(i)]) path.Add(i);
            path.Reverse();
            return path;
        }

        /// <summary>The squares as few straight legs: each as long as it may be without costing more than the way it replaces.</summary>
        private static List<SeaPoint> Straighten(Water w, List<int> path, SeaPoint from)
        {
            SeaMap m = w.M;
            var sum = new float[path.Count];
            for (int k = 1; k < path.Count; k++)
                sum[k] = sum[k - 1] + new SeaPoint(m.X(path[k - 1]), m.Z(path[k - 1])).To(new SeaPoint(m.X(path[k]), m.Z(path[k])))
                         / m.Cell * 0.5f * (w.Cost(path[k - 1]) + w.Cost(path[k]));
            List<SeaPoint> route = null;
            for (float slack = 1.03f; slack < 3f; slack *= 1.25f)
            {
                route = new List<SeaPoint> { from };
                int at = 0;
                while (at < path.Count - 1)
                {
                    int next = at + 1, step = 1;
                    // further and further, then closer in on the furthest that will do
                    while (at + step < path.Count && Leg(w, path[at], path[at + step]) <= (sum[at + step] - sum[at]) * slack + 0.5f) { next = at + step; step *= 2; }
                    int bad = Math.Min(path.Count, at + step);
                    while (bad - next > 1)
                    {
                        int mid = (bad + next) / 2;
                        if (Leg(w, path[at], path[mid]) <= (sum[mid] - sum[at]) * slack + 0.5f) next = mid; else bad = mid;
                    }
                    at = next;
                    route.Add(new SeaPoint(m.X(path[at]), m.Z(path[at])));
                }
                if (route.Count <= MostPoints) break;
            }
            if (route.Count == 1) route.Add(from);
            return Narrows(w, route);
        }

        /// <summary>Marks how much room each leg has, and splits legs where that changes, so she slows down only in the narrows.</summary>
        private static List<SeaPoint> Narrows(Water w, List<SeaPoint> route)
        {
            var o = new List<SeaPoint>();
            for (int i = 0; i < route.Count - 1; i++)
            {
                SeaPoint a = route[i], b = route[i + 1];
                float len = a.To(b);
                int n = Math.Max(1, (int)(len / 40f));
                byte last = 0;
                for (int k = 0; k < n; k++)
                {
                    int least = 3;
                    for (int s = -2; s <= 12; s++) // a little before the piece too, to be slow in time
                    {
                        float t = HelmRules.Clamp((k + s / 10f) / n, 0f, 1f);
                        least = Math.Min(least, Math.Max(1, (int)w.Off[w.M.At(a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t)]));
                    }
                    if (least == last) continue;
                    last = (byte)least;
                    float at = (float)k / n;
                    o.Add(new SeaPoint(a.X + (b.X - a.X) * at, a.Z + (b.Z - a.Z) * at, last));
                }
            }
            o.Add(route[route.Count - 1]);
            return o;
        }

        /// <summary>What a straight leg costs; more than anything when part of it can't be crossed.</summary>
        private static float Leg(Water w, int a, int b)
        {
            SeaMap m = w.M;
            var p = new SeaPoint(m.X(a), m.Z(a));
            var q = new SeaPoint(m.X(b), m.Z(b));
            float len = p.To(q) / m.Cell;
            int steps = Math.Max(1, (int)Math.Ceiling(len * 6f));
            float cost = 0f;
            for (int k = 0; k <= steps; k++)
            {
                float t = (float)k / steps, c = w.Cost(m.At(p.X + (q.X - p.X) * t, p.Z + (q.Z - p.Z) * t));
                if (c <= 0f) return float.MaxValue;
                cost += c * (k == 0 || k == steps ? 0.5f : 1f);
            }
            return cost * len / steps;
        }

        private sealed class Heap
        {
            private float[] m_f = new float[1024];
            private int[] m_i = new int[1024];
            public int Count;

            public void Push(float f, int i)
            {
                if (Count == m_f.Length) { Array.Resize(ref m_f, Count * 2); Array.Resize(ref m_i, Count * 2); }
                int k = Count++;
                while (k > 0)
                {
                    int up = (k - 1) / 2;
                    if (m_f[up] <= f) break;
                    m_f[k] = m_f[up]; m_i[k] = m_i[up];
                    k = up;
                }
                m_f[k] = f; m_i[k] = i;
            }

            public int Pop(out float f)
            {
                f = m_f[0];
                int top = m_i[0];
                float lf = m_f[--Count];
                int li = m_i[Count], k = 0;
                while (true)
                {
                    int c = 2 * k + 1;
                    if (c >= Count) break;
                    if (c + 1 < Count && m_f[c + 1] < m_f[c]) c++;
                    if (m_f[c] >= lf) break;
                    m_f[k] = m_f[c]; m_i[k] = m_i[c];
                    k = c;
                }
                m_f[k] = lf; m_i[k] = li;
                return top;
            }
        }
    }

    /// <summary>The spot a player means by looking somewhere at sea: the furthest deep water in sight that way. No game code here.</summary>
    internal static class SightRules
    {
        public const float Far = 2000f, Step = 10f;
        private const float LeastDepth = 3.5f, Edge = 36f; // deep enough for the planner; metres kept from the unexplored
        private const float Land = 60f;                    // low ground this wide is land, not a spit to look across

        /// <summary>
        /// Metres to it. eye: metres the eyes are above the water. depth: the water at so many metres (below 0: ground above it).
        /// known: explored there. Sight ends at ground higher than the eyes, at wide land, or where the map does; without deep
        /// water before that, it's the spot where it ends.
        /// </summary>
        public static float Spot(float eye, Func<float, float> depth, Func<float, bool> known)
        {
            float deep = 0f, dry = 0f;
            for (float d = Step; d <= Far; d += Step)
            {
                if (!known(d + Edge)) return deep > 0f ? deep : d;
                float w = depth(d);
                if (w >= LeastDepth) deep = d;
                dry = w < 0f ? dry + Step : 0f;
                if (-w >= eye || dry >= Land) return deep > 0f ? deep : d;
            }
            return deep > 0f ? deep : Far;
        }
    }

    /// <summary>Sailing along a route: where to point the bow, how far is left, how much sail that allows. No game code here.</summary>
    internal sealed class RouteFollower
    {
        public const float HalfWithin = 150f, RowWithin = 60f, ThereWithin = 14f;

        private readonly List<SeaPoint> m_p;
        private readonly float[] m_left; // from each point to the end
        private int m_leg = -1;          // on the leg from this point to the next
        public float Left { get; private set; }
        /// <summary>Sharpest turn within the next 60 m, degrees.</summary>
        public float Turn { get; private set; }
        /// <summary>Squares of deep water beside the way here and just ahead: 1 in a narrow.</summary>
        public int Room { get; private set; } = 3;
        public List<SeaPoint> Points => m_p;
        /// <summary>The last point of the way behind her.</summary>
        public int Passed => Math.Max(0, m_leg);

        public RouteFollower(List<SeaPoint> points)
        {
            m_p = points;
            m_left = new float[points.Count];
            for (int i = points.Count - 2; i >= 0; i--) m_left[i] = m_left[i + 1] + points[i].To(points[i + 1]);
            Left = m_left.Length > 0 ? m_left[0] : 0f;
        }

        /// <summary>The heading for a ship here, making this speed. Sets Left and Turn.</summary>
        public float Heading(float x, float z, float speed)
        {
            var at = new SeaPoint(x, z);
            if (m_p.Count == 0) { Left = 0f; return 0f; }
            if (m_p.Count == 1) { Left = at.To(m_p[0]); return Bearing(at, m_p[0]); }
            // the nearest spot on the route: anywhere the first time (another PC may have sailed her this far), then only onward
            int lo = m_leg < 0 ? 0 : m_leg, hi = m_leg < 0 ? m_p.Count - 2 : Math.Min(m_p.Count - 2, m_leg + 2);
            float best = float.MaxValue, bestT = 0f;
            int leg = lo;
            for (int i = lo; i <= hi; i++)
            {
                float t = Along(m_p[i], m_p[i + 1], at);
                float d = at.To(On(i, t));
                if (d >= best) continue;
                best = d; bestT = t; leg = i;
            }
            m_leg = leg;
            Left = m_left[leg + 1] + (1f - bestT) * m_p[leg].To(m_p[leg + 1]);
            if (Left < 1f) Left = Math.Max(Left, Math.Min(at.To(m_p[m_p.Count - 1]), best));
            // aim at a spot on the route a little ahead of that
            Room = m_p[leg].Room == 0 ? 3 : m_p[leg].Room;
            for (int i = leg + 1; i < m_p.Count - 1 && Left - m_left[i] < 50f; i++)
                if (m_p[i].Room > 0) Room = Math.Min(Room, m_p[i].Room); // slow in time
            float ahead = Room <= 1 ? 16f : HelmRules.Clamp(speed * 5f, 20f, Room == 2 ? 28f : 45f);
            int k = leg;
            float room = (1f - bestT) * m_p[leg].To(m_p[leg + 1]), kt = bestT;
            while (ahead > room && k < m_p.Count - 2) { ahead -= room; k++; kt = 0f; room = m_p[k].To(m_p[k + 1]); }
            float len = m_p[k].To(m_p[k + 1]);
            SeaPoint aim = len < 0.01f ? m_p[k + 1] : On(k, Math.Min(1f, kt + ahead / len));
            Turn = 0f;
            float walked = (1f - bestT) * m_p[leg].To(m_p[leg + 1]);
            for (int i = leg + 1; i < m_p.Count - 1 && walked <= 60f; i++)
            {
                Turn = Math.Max(Turn, Math.Abs(HelmRules.Off(Bearing(m_p[i - 1], m_p[i]), Bearing(m_p[i], m_p[i + 1]))));
                walked += m_p[i].To(m_p[i + 1]);
            }
            return at.To(aim) < 0.5f ? Bearing(m_p[leg], m_p[leg + 1]) : Bearing(at, aim);
        }

        /// <summary>The most sail for what's left of the way and the bends in it, up to what the player allows.</summary>
        public int Most(int allowed)
        {
            if (allowed <= HelmRules.Row) return allowed;
            if (Left < RowWithin || Room <= 1) return HelmRules.Row;
            return Left < HalfWithin || Room == 2 || Turn > 40f ? HelmRules.Half : allowed;
        }

        private SeaPoint On(int i, float t) => new SeaPoint(m_p[i].X + (m_p[i + 1].X - m_p[i].X) * t, m_p[i].Z + (m_p[i + 1].Z - m_p[i].Z) * t);

        private static float Along(SeaPoint a, SeaPoint b, SeaPoint p)
        {
            float dx = b.X - a.X, dz = b.Z - a.Z, l = dx * dx + dz * dz;
            return l < 0.01f ? 1f : HelmRules.Clamp(((p.X - a.X) * dx + (p.Z - a.Z) * dz) / l, 0f, 1f);
        }

        public static float Bearing(SeaPoint a, SeaPoint b) => HelmRules.Wrap((float)(Math.Atan2(b.X - a.X, b.Z - a.Z) * 180.0 / Math.PI));
    }

    /// <summary>The lookout of a ship on her way: four times a second, where to point her and how much sail that allows.</summary>
    internal sealed class Lookout
    {
        public float Way = float.NaN;      // the heading round something; NaN: straight along the way
        public float BackUntil = -1f;      // the oars back until then
        public float BlockAhead;           // when barred: metres ahead to what bars her
        private int m_side, m_backs;
        private float m_sideAt, m_backAt = -100f, m_bowRoom = LookoutRules.BowLook;

        /// <summary>stuck: seconds without getting on. room: clear metres on a heading, up to so many. False: no way past, and backing off didn't help.</summary>
        public bool Look(float now, float want, float bow, float speed, float left, float stuck, Func<float, float, float> room)
        {
            float need = LookoutRules.Need(speed, left), swing = LookoutRules.Swing(speed);
            Func<float, float> clear = h => room(h, need + 5f);
            m_bowRoom = room(bow, LookoutRules.BowLook);
            if (now - m_backAt > 40f) m_backs = 0;
            if (!LookoutRules.WayPast(want, bow, need, swing, m_side, clear, out float way, out int side)
                && !LookoutRules.WayPast(want, bow, Math.Max(18f, need * 0.45f), swing, m_side, clear, out way, out side))
            {
                Way = float.NaN;
                if (now < BackUntil) return true; // backing off already
                bool astern = room(HelmRules.Wrap(bow + 180f), 35f) >= 25f;
                if (astern && m_backs < 2) { m_backs++; m_backAt = now; BackUntil = now + 8f; return true; }
                if (astern) BackUntil = now + 8f;
                m_backs = 0;
                BlockAhead = Math.Max(34f, clear(want) + 6f);
                return false;
            }
            if (stuck > 25f && side != 0 && now >= BackUntil)
            {
                // to and fro before something wide: another way altogether
                Way = float.NaN;
                BlockAhead = Math.Max(34f, clear(want) + 6f);
                return false;
            }
            Way = side == 0 ? float.NaN : way;
            if (side != 0) { m_side = side; m_sideAt = now; }
            else if (now - m_sideAt > 10f) m_side = 0;
            if (LookoutRules.Astern(m_bowRoom, speed) && (speed > 1f || room(HelmRules.Wrap(bow + 180f), 30f) >= 25f)) BackUntil = Math.Max(BackUntil, now + 1.5f);
            return true;
        }

        public int Most(int allowed, float speed)
        {
            allowed = LookoutRules.Most(allowed, m_bowRoom, speed);
            return float.IsNaN(Way) ? allowed : Math.Min(allowed, HelmRules.Half);
        }
    }

    /// <summary>Steering round what lies ahead: the lookout's choice of a way past it.</summary>
    internal static class LookoutRules
    {
        /// <summary>
        /// The heading nearest 'want' with enough room that she can also turn to from where the bow points now without
        /// swinging into something beside her; the side taken last time first. room gives the clear metres on a heading,
        /// swing the metres that must be clear on the headings she turns through. side: -1 left, 1 right, 0 straight on.
        /// False: no way past.
        /// </summary>
        public static bool WayPast(float want, float bow, float need, float swing, int lastSide, Func<float, float> room, out float way, out int side)
        {
            way = want;
            side = 0;
            var known = new Dictionary<int, float>(); // looked at once each, to 5 degrees
            float Clear(float h)
            {
                int key = (int)Math.Round(HelmRules.Wrap(h) / 5f) % 72;
                if (!known.TryGetValue(key, out float r)) known[key] = r = room(key * 5f);
                return r;
            }
            swing = Math.Min(swing, need);
            if (Clear(want) >= need && Turn(bow, want, swing, Clear) == 0) return true;
            float best = float.MaxValue, foundWay = want;
            int foundSide = 0;
            void Try(float h)
            {
                float off = HelmRules.Off(want, h), cost = Math.Abs(off);
                int s = Math.Abs(off) < 1f ? 0 : off > 0f ? 1 : -1;
                if (lastSide != 0 && s == -lastSide) cost += 40f;
                if (cost >= best || Clear(h) < need) return;
                int through = Turn(bow, h, swing, Clear);
                if (through < 0) return;
                cost += through * 15f;
                if (cost >= best) return;
                best = cost;
                foundWay = h;
                foundSide = s;
            }
            for (int k = 0; k <= 8; k++)
            {
                Try(HelmRules.Wrap(want + 15f * k));
                if (k > 0) Try(HelmRules.Wrap(want - 15f * k));
            }
            if (Math.Abs(HelmRules.Off(want, bow)) <= 130f) Try(bow); // straight past it first, then the turn
            if (best == float.MaxValue) return false;
            way = foundWay;
            side = foundSide;
            return true;
        }

        /// <summary>
        /// Turning from the bow's heading to another: how many steps of the turn are still towards what's ahead now;
        /// -1 when the turn would swing her into something the bow is clear of.
        /// </summary>
        private static int Turn(float bow, float to, float swing, Func<float, float> clear)
        {
            float off = HelmRules.Off(bow, to);
            int steps = (int)(Math.Abs(off) / 10f), through = 0;
            bool free = false;
            for (int k = 0; k <= steps; k++)
            {
                bool open = clear(HelmRules.Wrap(bow + Math.Sign(off) * 10f * k)) >= swing;
                if (open) free = true;
                else if (free) return -1;
                else through++;
            }
            return through;
        }

        /// <summary>The metres that must be clear on every heading she turns through.</summary>
        public static float Swing(float speed) => 24f + Math.Max(0f, speed) * 3f;

        public const float BowLook = 70f; // how far the bow's own line is looked along

        /// <summary>The most sail with this much room before the bow as she points now, on the way round or not.</summary>
        public static int Most(int allowed, float bowRoom, float speed)
        {
            speed = Math.Max(0f, speed);
            if (bowRoom < 22f + speed * 5f) return Math.Min(allowed, HelmRules.Row);
            return bowRoom < 30f + speed * 7f ? Math.Min(allowed, HelmRules.Half) : allowed;
        }

        /// <summary>Too close before the bow to turn away in time: the oars back.</summary>
        public static bool Astern(float bowRoom, float speed) => bowRoom < 14f + Math.Max(0f, speed) * 3.5f;

        /// <summary>How far ahead must be clear: 80 m under full sail, less when slow or when the end of the way is nearer.</summary>
        public static float Need(float speed, float left) => Math.Min(HelmRules.Clamp(20f + speed * 9f, 30f, 80f), Math.Max(18f, left + 8f));
    }
}
