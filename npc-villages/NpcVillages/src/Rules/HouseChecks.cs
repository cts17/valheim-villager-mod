using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcVillages
{
    /// <summary>A direction or a place, in full precision (P3 is for what's saved and set down).</summary>
    public struct V3
    {
        public double X, Y, Z;
        public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator *(V3 a, double f) => new V3(a.X * f, a.Y * f, a.Z * f);
        public static double Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public double Length => Math.Sqrt(Dot(this, this));
        public double this[int i] => i == 0 ? X : i == 1 ? Y : Z;
        /// <summary>Turned about the upright axis, the game's way.</summary>
        public V3 Turned(double yaw) { double t = yaw * Math.PI / 180, c = Math.Cos(t), s = Math.Sin(t); return new V3(X * c + Z * s, Y, -X * s + Z * c); }
    }

    /// <summary>A solid box: its middle, half its size along each of its own axes, and those axes.</summary>
    public sealed class SolidBox
    {
        public int Piece;
        public V3 C, H, A0, A1, A2;
        public bool Solid = true, Leaky, Mesh;
        public V3 E; // half its size along the world's axes

        public V3 Axis(int i) => i == 0 ? A0 : i == 1 ? A1 : A2;

        public SolidBox Ready()
        {
            E = new V3(Math.Abs(A0.X) * H.X + Math.Abs(A1.X) * H.Y + Math.Abs(A2.X) * H.Z, Math.Abs(A0.Y) * H.X + Math.Abs(A1.Y) * H.Y + Math.Abs(A2.Y) * H.Z, Math.Abs(A0.Z) * H.X + Math.Abs(A1.Z) * H.Y + Math.Abs(A2.Z) * H.Z);
            return this;
        }

        public SolidBox At(int piece, V3 at, double yaw)
        {
            var b = new SolidBox { Piece = piece, C = at + C.Turned(yaw), H = H, A0 = A0.Turned(yaw), A1 = A1.Turned(yaw), A2 = A2.Turned(yaw), Solid = Solid, Leaky = Leaky, Mesh = Mesh }.Ready();
            if (Mesh) { b.H = b.E; b.A0 = new V3(1, 0, 0); b.A1 = new V3(0, 1, 0); b.A2 = new V3(0, 0, 1); } // (only its outline is known)
            return b;
        }

        /// <summary>Do they touch, the first one made larger by grow on every side?</summary>
        public static bool Touch(SolidBox a, double grow, SolidBox b)
        {
            V3 d = b.C - a.C, h = a.H + new V3(grow, grow, grow);
            bool Apart(V3 v) => Math.Abs(V3.Dot(d, v)) > Math.Abs(V3.Dot(a.A0, v)) * h.X + Math.Abs(V3.Dot(a.A1, v)) * h.Y + Math.Abs(V3.Dot(a.A2, v)) * h.Z
                + Math.Abs(V3.Dot(b.A0, v)) * b.H.X + Math.Abs(V3.Dot(b.A1, v)) * b.H.Y + Math.Abs(V3.Dot(b.A2, v)) * b.H.Z - 1e-4;
            for (int i = 0; i < 3; i++) if (Apart(a.Axis(i)) || Apart(b.Axis(i))) return false;
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    V3 v = V3.Cross(a.Axis(i), b.Axis(j));
                    double l = v.Length;
                    if (l > 1e-4 && Apart(v * (1 / l))) return false;
                }
            return true;
        }
    }

    /// <summary>What the checks have to know of a piece. In the game it's read from the piece itself, in the tests from a list.</summary>
    public sealed class PieceShape
    {
        public readonly List<SolidBox> Boxes = new List<SolidBox>();
        public int Material;        // WearNTear.MaterialType
        public bool Supports = true;
        public bool Door, Fire, Used; // villagers open it; it smokes; they have to be able to walk up to it
        public bool Bed;
        public bool Roof;             // a tile of a roof, not a wall under one; nor a corner tile, whose solid parts are only the battens under it
        public double Warms;          // how far a fire's heat reaches: a bed out of its reach can't be slept in
        public bool Stair;            // one walks up it, its foot at +z and its top at -z

        /// <summary>What only its name tells.</summary>
        public PieceShape Named(string n)
        {
            Stair = n.EndsWith("_stair", StringComparison.Ordinal);
            Roof = n.Contains("_roof") && !n.Contains("wall") && !n.Contains("corner");
            return this;
        }
    }

    /// <summary>
    /// Judges a house before its first piece is set down: does it stand by the game's own rules of support, can villagers walk in
    /// and to every room without jumping, does the smoke get out. Needs no game and touches nothing in it, so it can run on
    /// another thread. A model of the game's rules, not the game's physics.
    /// </summary>
    public sealed class HouseChecks
    {
        /// <summary>Most, least, and what's lost a metre up and sideways, by material (WearNTear.GetMaterialProperties).</summary>
        private static readonly double[][] Materials =
        {
            new[] { 100, 10, .125, .2 }, new[] { 1000, 100, .125, 1 }, new[] { 1500, 20, 1 / 13.0, 1 / 13.0 }, new[] { 140, 10, .1, 1 / 6.0 }, new[] { 1500, 100, .125, .5 },
            new[] { 2000, 100, .1, 1 / 3.0 }, new[] { 5000, 100, 1 / 15.0, .25 }, new[] { 1000, 100, .125, 1 / 3.0 }, new[] { 200, 10, 1 / 13.0, 1 / 13.0 },
        };

        public readonly List<HousePart> Parts;
        public readonly List<SolidBox> Boxes = new List<SolidBox>();
        private readonly PieceShape[] m_shape;
        private readonly Func<double, double, double> m_ground;

        /// <summary>ground: its height at x, z, in the house's own measure (0 is where it's meant to stand).</summary>
        public HouseChecks(List<HousePart> parts, Func<string, PieceShape> shapes, Func<double, double, double> ground = null)
        {
            Parts = parts;
            m_ground = ground ?? ((x, z) => 0);
            m_shape = new PieceShape[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                m_shape[i] = shapes(parts[i].Prefab);
                if (m_shape[i] == null) { Unknown.Add(parts[i].Prefab); m_shape[i] = new PieceShape(); continue; }
                foreach (SolidBox b in m_shape[i].Boxes) Boxes.Add(b.At(i, new V3(parts[i].X, parts[i].Y, parts[i].Z), parts[i].Yaw));
            }
        }

        public readonly HashSet<string> Unknown = new HashSet<string>();

        /// <summary>Everything that's wrong, in words. Empty: it may be built.</summary>
        public List<string> Problems(HouseRecipe r)
        {
            var bad = new List<string>();
            foreach (string n in Unknown) bad.Add("this game has no piece " + n);
            if (bad.Count > 0) return bad;
            double[] s = Support();
            int fall = 0;
            for (int i = 0; i < s.Length; i++) if (s[i] < Least(i)) fall++;
            if (fall > 0) bad.Add($"{fall} pieces would fall");
            for (int i = 0; i < Parts.Count; i++) if (m_shape[i].Fire && !SmokeGetsOut(i)) bad.Add("the smoke of the fire can't get out");
            bad.AddRange(WalkProblems(HouseOne.Rooms(r)));
            foreach (int i in ThroughRoof()) bad.Add($"the {Parts[i].Prefab} at ({Parts[i].X:0.#}, {Parts[i].Y:0.#}, {Parts[i].Z:0.#}) comes through the roof");
            for (int i = 0; i < Parts.Count; i++)
                if (m_shape[i].Bed && !Enumerable.Range(0, Parts.Count).Any(f => m_shape[f].Warms > 0 && Far(i, f) < m_shape[f].Warms)) bad.Add($"no fire warms the bed at ({Parts[i].X:0.#}, {Parts[i].Z:0.#})");
            int beds = m_shape.Count(s1 => s1.Bed);
            if (beds != r.Beds) bad.Add($"{beds} beds instead of {r.Beds}");
            return bad;
        }

        private double Far(int a, int b) => (new V3(Parts[a].X, Parts[a].Y, Parts[a].Z) - new V3(Parts[b].X, Parts[b].Y, Parts[b].Z)).Length;

        // ---- support ----

        private double[] Material(int i) { int m = m_shape[i].Material; return Materials[m >= 0 && m < Materials.Length ? m : 0]; }
        public double Least(int i) => Material(i)[1];

        private sealed class Rest { public int On; public double Down, Flat = double.NaN, Dx, Dz; }
        private sealed class Pair { public int A, B; public double Fa, Fb; }

        /// <summary>The support each piece ends up with, as WearNTear.UpdateSupport works it out.</summary>
        public double[] Support()
        {
            int n = Parts.Count;
            const double near = .15;
            var standing = new bool[n];
            var on = new List<Rest>[n];
            var pairs = new List<Pair>[n];
            var own = new List<SolidBox>[n];
            for (int i = 0; i < n; i++) { on[i] = new List<Rest>(); pairs[i] = new List<Pair>(); own[i] = new List<SolidBox>(); }
            foreach (SolidBox b in Boxes) own[b.Piece].Add(b);
            for (int i = 0; i < n; i++)
            {
                double[] m = Material(i);
                var me = new V3(Parts[i].X, Parts[i].Y, Parts[i].Z);
                foreach (SolidBox a in own[i])
                {
                    V3 g = new V3((Math.Abs(a.A0.X) + Math.Abs(a.A1.X) + Math.Abs(a.A2.X)) * near, (Math.Abs(a.A0.Y) + Math.Abs(a.A1.Y) + Math.Abs(a.A2.Y)) * near, (Math.Abs(a.A0.Z) + Math.Abs(a.A1.Z) + Math.Abs(a.A2.Z)) * near) + a.E;
                    if (g.Y >= a.C.Y - m_ground(a.C.X, a.C.Z)) standing[i] = true;
                    foreach (SolidBox b in Boxes)
                    {
                        if (b.Piece == i || !b.Solid || !m_shape[b.Piece].Supports) continue;
                        if (Math.Abs(b.C.X - a.C.X) > b.E.X + g.X || Math.Abs(b.C.Y - a.C.Y) > b.E.Y + g.Y || Math.Abs(b.C.Z - a.C.Z) > b.E.Z + g.Z) continue;
                        if (!SolidBox.Touch(a, near, b)) continue;
                        V3 rel = me - b.C, q = b.C;
                        for (int k = 0; k < 3; k++) q += b.Axis(k) * Math.Max(-b.H[k], Math.Min(b.H[k], V3.Dot(b.Axis(k), rel)));
                        HousePart o = Parts[b.Piece];
                        double dist = (me - new V3(o.X, o.Y, o.Z)).Length + .1;
                        V3 to = q - me;
                        var rest = new Rest { On = b.Piece, Down = 1 - m[3] * dist, Dx = to.X, Dz = to.Z }; // (Flat stays NaN for what it only hangs from)
                        if (to.Y < .05)
                        {
                            double l = to.Length, ny = l > 1e-6 ? to.Y / l : 0;
                            if (ny < 0) rest.Down = Math.Max(rest.Down, 1 - (m[3] + (m[2] - m[3]) * Math.Acos(1 - Math.Abs(ny)) / (Math.PI / 2)) * dist);
                            rest.Flat = 1 - m[2] * dist;
                        }
                        on[i].Add(rest);
                    }
                }
                for (int a = 0; a < on[i].Count; a++)
                    for (int b = a + 1; b < on[i].Count; b++)
                    {
                        Rest p = on[i][a], q = on[i][b];
                        if (double.IsNaN(p.Flat) || double.IsNaN(q.Flat)) continue;
                        double l = Math.Sqrt(p.Dx * p.Dx + p.Dz * p.Dz) * Math.Sqrt(q.Dx * q.Dx + q.Dz * q.Dz);
                        if (l > 1e-8 && (p.Dx * q.Dx + p.Dz * q.Dz) / l <= Math.Cos(100 * Math.PI / 180)) pairs[i].Add(new Pair { A = p.On, Fa = p.Flat, B = q.On, Fb = q.Flat });
                    }
            }
            var s = new double[n];
            for (int i = 0; i < n; i++) s[i] = standing[i] ? Material(i)[0] : 0;
            bool more = true;
            for (int round = 0; more && round < 400; round++)
            {
                more = false;
                for (int i = 0; i < n; i++)
                {
                    if (standing[i]) continue;
                    double best = 0;
                    foreach (Rest q in on[i]) best = Math.Max(best, s[q.On] * q.Down);
                    foreach (Pair p in pairs[i]) best = Math.Max(best, (s[p.A] * p.Fa + s[p.B] * p.Fb) / 2);
                    best = Math.Min(best, Material(i)[0]);
                    if (best > s[i] + .01) { s[i] = best; more = true; }
                }
            }
            return s;
        }

        // ---- looks ----

        /// <summary>
        /// Level beams on windows and walls, and the walls of gables, that show above the tiles over them. Only those: beams on gables, ridges and chimney
        /// caps (they're part of the frame, or loose) are meant to, and so are posts.
        /// </summary>
        public List<int> ThroughRoof()
        {
            const double cell = .05, least = .05;
            var list = new List<int>();
            List<SolidBox> tiles = Boxes.Where(b => m_shape[b.Piece].Roof).ToList();
            foreach (SolidBox b in Boxes)
            {
                HousePart p = Parts[b.Piece];
                bool gable = p.Prefab.Contains("wall_roof"), beam = !p.Loose && (p.Stage == "windows" || p.Stage == "walls" || p.Stage == "trim") && p.Prefab.Contains("beam") && b.E.Y <= .3;
                if (!gable && !beam || list.Contains(b.Piece)) continue;
                int seen = 0;
                for (double x = b.C.X - b.E.X; x <= b.C.X + b.E.X; x += cell)
                    for (double z = b.C.Z - b.E.Z; z <= b.C.Z + b.E.Z; z += cell)
                    {
                        if (!Column(b, x, z, out double low, out double high)) continue;
                        double top = double.NegativeInfinity;
                        foreach (SolidBox t in tiles) if (Column(t, x, z, out double a, out double c) && a < high + 1) top = Math.Max(top, c); // (not the chimney cap, far above)
                        if (top > b.C.Y - .6 && high > top + .01) seen++;
                    }
                if (seen * cell * cell > least) list.Add(b.Piece);
            }
            return list;
        }

        /// <summary>From where to where a box reaches above a point on the ground.</summary>
        private static bool Column(SolidBox b, double x, double z, out double lo, out double hi)
        {
            lo = -1e9; hi = 1e9;
            if (Math.Abs(x - b.C.X) > b.E.X || Math.Abs(z - b.C.Z) > b.E.Z) return false;
            var o = new V3(x - b.C.X, 0, z - b.C.Z);
            for (int k = 0; k < 3; k++)
            {
                double q = V3.Dot(b.Axis(k), o), d = b.Axis(k).Y;
                if (Math.Abs(d) < 1e-6) { if (Math.Abs(q) > b.H[k]) return false; continue; }
                double s = (-b.H[k] - q) / d, t = (b.H[k] - q) / d;
                lo = Math.Max(lo, Math.Min(s, t)); hi = Math.Min(hi, Math.Max(s, t));
            }
            lo += b.C.Y; hi += b.C.Y;
            return hi > lo;
        }

        // ---- smoke ----

        /// <summary>Fills the open space upwards from a fire: up is free, sideways isn't far, never down.</summary>
        public bool SmokeGetsOut(int fire) { double d = SmokeDrift(fire); return d >= 0 && d <= 5; }

        /// <summary>How many metres it drifts sideways to get out; -1 when it never does.</summary>
        public double SmokeDrift(int fire)
        {
            const double cell = .25, puff = .2;
            V3 lo = new V3(1e9, 0, 1e9), hi = new V3(-1e9, -1e9, -1e9);
            foreach (SolidBox b in Boxes)
                if (b.Solid)
                {
                    lo = new V3(Math.Min(lo.X, b.C.X - b.E.X - 2), 0, Math.Min(lo.Z, b.C.Z - b.E.Z - 2));
                    hi = new V3(Math.Max(hi.X, b.C.X + b.E.X + 1.5), Math.Max(hi.Y, b.C.Y + b.E.Y + 1.5), Math.Max(hi.Z, b.C.Z + b.E.Z + 1.5));
                }
            int nx = (int)Math.Ceiling((hi.X - lo.X) / cell), ny = (int)Math.Ceiling(hi.Y / cell), nz = (int)Math.Ceiling((hi.Z - lo.Z) / cell);
            var full = new bool[nx, ny, nz];
            foreach (SolidBox b in Boxes)
            {
                if (!b.Solid || m_shape[b.Piece].Fire) continue;
                for (int x = Math.Max(0, (int)((b.C.X - b.E.X - puff - lo.X) / cell)); x < nx && lo.X + (x + .5) * cell <= b.C.X + b.E.X + puff + cell; x++)
                    for (int y = Math.Max(0, (int)Math.Floor((b.C.Y - b.E.Y - puff) / cell)); y < ny && (y + .5) * cell <= b.C.Y + b.E.Y + puff + cell; y++)
                        for (int z = Math.Max(0, (int)((b.C.Z - b.E.Z - puff - lo.Z) / cell)); z < nz && lo.Z + (z + .5) * cell <= b.C.Z + b.E.Z + puff + cell; z++)
                        {
                            V3 q = new V3(lo.X + (x + .5) * cell, (y + .5) * cell, lo.Z + (z + .5) * cell) - b.C;
                            if (Math.Abs(V3.Dot(b.A0, q)) <= b.H.X + puff && Math.Abs(V3.Dot(b.A1, q)) <= b.H.Y + puff && Math.Abs(V3.Dot(b.A2, q)) <= b.H.Z + puff) full[x, y, z] = true;
                        }
            }
            var d = new double[nx, nz];
            for (int x = 0; x < nx; x++) for (int z = 0; z < nz; z++) d[x, z] = double.PositiveInfinity;
            d[(int)((Parts[fire].X - lo.X) / cell), (int)((Parts[fire].Z - lo.Z) / cell)] = 0;
            for (int y = (int)((Parts[fire].Y + .7) / cell); y < ny; y++)
            {
                var todo = new Queue<int>();
                for (int x = 0; x < nx; x++) for (int z = 0; z < nz; z++) if (full[x, y, z]) d[x, z] = double.PositiveInfinity; else if (d[x, z] < 1e9) todo.Enqueue(x * nz + z);
                if (todo.Count == 0) return -1;
                while (todo.Count > 0)
                {
                    int at = todo.Dequeue(), x = at / nz, z = at % nz;
                    for (int k = 0; k < 4; k++)
                    {
                        int u = x + Dx[k], v = z + Dz[k];
                        if (u < 0 || v < 0 || u >= nx || v >= nz || full[u, y, v] || d[u, v] <= d[x, z] + cell) continue;
                        d[u, v] = d[x, z] + cell;
                        todo.Enqueue(u * nz + v);
                    }
                }
            }
            double least = double.PositiveInfinity;
            foreach (double v in d) least = Math.Min(least, v);
            return double.IsInfinity(least) ? -1 : least;
        }

        private static readonly int[] Dx = { 1, -1, 0, 0 }, Dz = { 0, 0, 1, -1 };

        // ---- walking: the same map the villagers' own one is made by (1.8 m high, 0.4 m to every side, steps up to 0.6 m) ----

        private const double Cell = .4 / 3, High = 1.8, Step = .62, NoJump = .2;

        private sealed class Map
        {
            public int Nx, Nz;
            public double X0, Z0;
            public List<double[]>[] Spans; // for each column: floor and ceiling of every place to stand, from the ground up
            public int[] First; // where a column's spans start in the lists below
            public double X(int x) => X0 + Cell * (x + .5);
            public double Z(int z) => Z0 + Cell * (z + .5);
        }

        /// <summary>Which places hang together, for a body that steps up to climb and keeps `away` cells from every edge.</summary>
        private sealed class Ways
        {
            public Map M;
            public int[] Area;      // of each span, -1 where nobody can stand
            public HashSet<int> Outside = new HashSet<int>();

            /// <summary>Can someone who comes from outside stand within reach of this place?</summary>
            public bool Reach(V3 p, double reach, double up)
            {
                for (int x = Math.Max(0, (int)((p.X - reach - M.X0) / Cell) - 1); x < M.Nx && M.X(x) <= p.X + reach; x++)
                    for (int z = Math.Max(0, (int)((p.Z - reach - M.Z0) / Cell) - 1); z < M.Nz && M.Z(z) <= p.Z + reach; z++)
                    {
                        if ((M.X(x) - p.X) * (M.X(x) - p.X) + (M.Z(z) - p.Z) * (M.Z(z) - p.Z) > reach * reach) continue;
                        int c = x * M.Nz + z;
                        for (int k = 0; k < M.Spans[c].Count; k++)
                            if (Area[M.First[c] + k] >= 0 && Outside.Contains(Area[M.First[c] + k]) && Math.Abs(M.Spans[c][k][0] - p.Y) <= up) return true;
                    }
                return false;
            }

            public double Floor(double least) // square metres under a roof that can be reached
            {
                int n = 0;
                for (int c = 0; c < M.Spans.Length; c++)
                    for (int k = 0; k < M.Spans[c].Count; k++) if (M.Spans[c][k][1] < 1e8 && M.Spans[c][k][0] > least && Outside.Contains(Area[M.First[c] + k])) n++;
                return n * Cell * Cell;
            }
        }

        private Map MakeMap()
        {
            const double pad = 2.6;
            var m = new Map { X0 = Parts.Min(p => p.X) - pad, Z0 = Parts.Min(p => p.Z) - pad };
            m.Nx = (int)((Parts.Max(p => p.X) + pad - m.X0) / Cell) + 1;
            m.Nz = (int)((Parts.Max(p => p.Z) + pad - m.Z0) / Cell) + 1;
            var solid = new List<double[]>[m.Nx * m.Nz];
            for (int i = 0; i < solid.Length; i++) solid[i] = new List<double[]>();
            foreach (SolidBox b in Boxes)
            {
                if (!b.Solid || m_shape[b.Piece].Door) continue; // (they open doors)
                V3 h = m_shape[b.Piece].Fire ? b.H + new V3(.3, 0, .3) : b.H;
                double ex = Math.Abs(b.A0.X) * h.X + Math.Abs(b.A1.X) * h.Y + Math.Abs(b.A2.X) * h.Z, ez = Math.Abs(b.A0.Z) * h.X + Math.Abs(b.A1.Z) * h.Y + Math.Abs(b.A2.Z) * h.Z;
                for (int x = Math.Max(0, (int)((b.C.X - ex - m.X0) / Cell) - 1); x < m.Nx && m.X(x) < b.C.X + ex; x++)
                    for (int z = Math.Max(0, (int)((b.C.Z - ez - m.Z0) / Cell) - 1); z < m.Nz && m.Z(z) < b.C.Z + ez; z++)
                    {
                        var o = new V3(m.X(x) - b.C.X, 0, m.Z(z) - b.C.Z);
                        double lo = -1e9, hi = 1e9;
                        for (int k = 0; k < 3; k++)
                        {
                            double q = V3.Dot(b.Axis(k), o), d = b.Axis(k).Y;
                            if (Math.Abs(d) < 1e-6) { if (Math.Abs(q) > h[k]) lo = 1e9; continue; }
                            double s = (-h[k] - q) / d, t = (h[k] - q) / d;
                            lo = Math.Max(lo, Math.Min(s, t)); hi = Math.Min(hi, Math.Max(s, t));
                        }
                        if (b.Mesh && m_shape[b.Piece].Stair && hi > lo)
                        {
                            // all that's known of it is the block round it: what one walks on is the slope through that
                            HousePart p = Parts[b.Piece];
                            double deep = m_shape[b.Piece].Boxes.Max(a => a.C.Z + a.E.Z), along = new V3(m.X(x) - p.X, 0, m.Z(z) - p.Z).Turned(-p.Yaw).Z;
                            hi = lo + (hi - lo) * Math.Max(0, Math.Min(1, .5 - along / (2 * deep)));
                        }
                        if (hi > lo) solid[x * m.Nz + z].Add(new[] { b.C.Y + lo, b.C.Y + hi });
                    }
            }
            m.Spans = new List<double[]>[solid.Length];
            m.First = new int[solid.Length + 1];
            for (int c = 0; c < solid.Length; c++)
            {
                double top = m_ground(m.X(c / m.Nz), m.Z(c % m.Nz));
                var free = new List<double[]>();
                foreach (double[] s in solid[c].OrderBy(s => s[0]).ThenBy(s => s[1]))
                {
                    if (s[1] <= top) continue;
                    if (s[0] - top >= High) free.Add(new[] { top, s[0] });
                    top = s[1];
                }
                free.Add(new[] { top, 1e9 });
                m.Spans[c] = free;
                m.First[c + 1] = m.First[c] + free.Count;
            }
            return m;
        }

        private static Ways Walk(Map m, double climb, int away)
        {
            int n = m.First[m.First.Length - 1];
            var next = new int[4][]; // the span one steps to in each direction, -1 for none
            var column = new int[n];
            var edge = new bool[n];
            for (int k = 0; k < 4; k++) next[k] = new int[n];
            for (int c = 0; c < m.Spans.Length; c++)
                for (int i = 0; i < m.Spans[c].Count; i++)
                {
                    int a = m.First[c] + i;
                    column[a] = c;
                    for (int k = 0; k < 4; k++)
                    {
                        int x = c / m.Nz + Dx[k], z = c % m.Nz + Dz[k];
                        next[k][a] = -1;
                        if (x < 0 || z < 0 || x >= m.Nx || z >= m.Nz) continue;
                        int o = x * m.Nz + z;
                        for (int j = 0; j < m.Spans[o].Count && next[k][a] < 0; j++)
                            if (Math.Abs(m.Spans[c][i][0] - m.Spans[o][j][0]) <= climb && Math.Min(m.Spans[c][i][1], m.Spans[o][j][1]) - Math.Max(m.Spans[c][i][0], m.Spans[o][j][0]) >= High) next[k][a] = m.First[o] + j;
                        if (next[k][a] < 0) edge[a] = true;
                    }
                }
            bool[] Grow(bool[] from, bool corners)
            {
                var to = (bool[])from.Clone();
                for (int a = 0; a < n; a++)
                {
                    if (!from[a]) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        int b = next[k][a];
                        if (b < 0) continue;
                        to[b] = true;
                        if (!corners) continue;
                        for (int q = k < 2 ? 2 : 0; q < (k < 2 ? 4 : 2); q++) if (next[q][b] >= 0) to[next[q][b]] = true;
                    }
                }
                return to;
            }
            bool[] gone = Grow(Grow(edge, true), false);
            for (int i = 0; i < away; i++) gone = Grow(gone, i % 2 == 0);
            var w = new Ways { M = m, Area = new int[n] };
            for (int a = 0; a < n; a++) w.Area[a] = -1;
            int areas = 0;
            var todo = new Stack<int>();
            for (int s = 0; s < n; s++)
            {
                if (gone[s] || w.Area[s] >= 0) continue;
                w.Area[s] = areas;
                todo.Push(s);
                while (todo.Count > 0)
                {
                    int a = todo.Pop(), x = column[a] / m.Nz, z = column[a] % m.Nz;
                    if (m.First[column[a]] == a && (x == 0 || z == 0 || x == m.Nx - 1 || z == m.Nz - 1)) w.Outside.Add(areas);
                    for (int k = 0; k < 4; k++) { int b = next[k][a]; if (b >= 0 && !gone[b] && w.Area[b] < 0) { w.Area[b] = areas; todo.Push(b); } }
                }
                areas++;
            }
            return w;
        }

        /// <summary>Square metres of floor under a roof that villagers get to.</summary>
        public double FloorReached() => Walk(MakeMap(), Step, 0).Floor(-1e9);

        public List<string> WalkProblems(List<P3> rooms)
        {
            var bad = new List<string>();
            Map m = MakeMap();
            Ways usual = Walk(m, Step, 0), wide = Walk(m, Step, 2), noJump = Walk(m, NoJump, 0);
            foreach (P3 r in rooms)
            {
                var p = new V3(r.X, r.Y, r.Z);
                if (!usual.Reach(p, .8, .7)) bad.Add($"villagers can't get to the room at {r}");
                else if (!wide.Reach(p, 1, .7)) bad.Add($"the way to the room at {r} is narrower than 1.3 m");
                else if (!noJump.Reach(p, .8, .7)) bad.Add($"one has to jump to get to the room at {r}");
            }
            for (int i = 0; i < Parts.Count; i++)
            {
                if (!m_shape[i].Used || m_shape[i].Boxes.Count == 0) continue;
                // somewhere round it, half a metre off
                V3 lo = new V3(1e9, 1e9, 1e9), hi = new V3(-1e9, -1e9, -1e9), at = new V3(Parts[i].X, Parts[i].Y, Parts[i].Z);
                foreach (SolidBox b in m_shape[i].Boxes)
                {
                    lo = new V3(Math.Min(lo.X, b.C.X - b.E.X), Math.Min(lo.Y, b.C.Y - b.E.Y), Math.Min(lo.Z, b.C.Z - b.E.Z));
                    hi = new V3(Math.Max(hi.X, b.C.X + b.E.X), Math.Max(hi.Y, b.C.Y + b.E.Y), Math.Max(hi.Z, b.C.Z + b.E.Z));
                }
                bool got = false;
                for (int u = -2; u <= 2 && !got; u++)
                    for (int v = -2; v <= 2 && !got; v++)
                        if (Math.Max(Math.Abs(u), Math.Abs(v)) == 2)
                            got = usual.Reach(at + new V3((lo.X + hi.X) / 2 + u / 2.0 * ((hi.X - lo.X) / 2 + .55), lo.Y, (lo.Z + hi.Z) / 2 + v / 2.0 * ((hi.Z - lo.Z) / 2 + .55)).Turned(Parts[i].Yaw), .45, 1.3);
                if (!got) bad.Add($"villagers can't get to the {Parts[i].Prefab} at ({Parts[i].X:0.#}, {Parts[i].Z:0.#})");
            }
            return bad;
        }
    }
}
