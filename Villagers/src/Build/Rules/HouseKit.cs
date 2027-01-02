using System;
using System.Collections.Generic;
using System.Linq;

// The same code as in NPC Villages, where the houses' checks are (HouseChecks). Change it there, then copy it: a test here
// fails when the houses are no longer the ones that were checked.
namespace Villagers
{
    /// <summary>One piece of a house the mod designs itself. Turned about the upright axis only, in degrees.</summary>
    internal sealed class HousePart
    {
        public string Prefab = "", Stage = "";
        public double X, Y, Z, Yaw;
        public bool Loose; // off the grid on purpose (log ends, overlaps)
        public bool Deco;  // something used as a lattice, not to sit on

        /// <summary>The same piece in the same place.</summary>
        public string Key => $"{Prefab} {Math.Round(X * 50)} {Math.Round(Y * 50)} {Math.Round(Z * 50)} {Math.Round(Yaw)}";
    }

    /// <summary>
    /// What the designs are drawn with: pieces on a wall line, roofs, trim. Everything is in metres with the ground at 0. While a
    /// house is drawn its front looks to -Z; Turned() puts it to +Z, the way the village files want it.
    /// </summary>
    internal sealed class HouseKit
    {
        public const double Front = 180, Back = 0, Right = 90, Left = 270;
        public static readonly int[] Sides = { -1, 1 };

        public readonly List<HousePart> Parts = new List<HousePart>();
        /// <summary>Plains resources are to be had: crystal, darkwood, shingles.</summary>
        public readonly bool Plains;
        /// <summary>What the roofs are made of: "wood" for thatch, "darkwood" for shingles.</summary>
        public readonly string Roofing;

        private string m_stage = "";
        private bool m_deco;
        private double m_x, m_z, m_yaw; // the frame things are drawn in

        public HouseKit(bool plains, string roofing) { Plains = plains; Roofing = roofing; }

        public void Stage(string name) { m_stage = name; }

        /// <summary>Draws with x, z as the middle, turned by yaw.</summary>
        public void Frame(double x, double z, double yaw, Action draw)
        {
            double ox = m_x, oz = m_z, oyaw = m_yaw, t = oyaw * Math.PI / 180;
            m_x = ox + x * Math.Cos(t) + z * Math.Sin(t); m_z = oz - x * Math.Sin(t) + z * Math.Cos(t); m_yaw = oyaw + yaw;
            draw();
            m_x = ox; m_z = oz; m_yaw = oyaw;
        }

        private static double Mod(double a) { a %= 360; return a < 0 ? a + 360 : a; }

        public void Add(string prefab, double x, double y, double z, double yaw = 0)
        {
            double t = m_yaw * Math.PI / 180;
            var q = new HousePart
            {
                Prefab = prefab, Stage = m_stage, Deco = m_deco, Yaw = Mod(yaw + m_yaw),
                X = Math.Round(m_x + x * Math.Cos(t) + z * Math.Sin(t), 3), Y = Math.Round(y, 3), Z = Math.Round(m_z - x * Math.Sin(t) + z * Math.Cos(t), 3),
            };
            bool pole = prefab == "wood_pole" || prefab == "wood_pole2"; // a square pole a quarter turn round is the same pole
            foreach (HousePart o in Parts)
            {
                if (o.Prefab != prefab) continue;
                double off = Math.Abs(o.X - q.X) + Math.Abs(o.Y - q.Y) + Math.Abs(o.Z - q.Z);
                if (off < .03 && o.Yaw == q.Yaw || pole && off < .05 && (o.Yaw - q.Yaw) % 90 == 0) return;
            }
            Parts.Add(q);
        }

        public int Mark => Parts.Count;
        /// <summary>The pieces since the mark lie off the grid on purpose.</summary>
        public void Loose(int mark) { for (int i = mark; i < Parts.Count; i++) Parts[i].Loose = true; }

        // ---- along a line: axis x or z, "line" where it lies on the other one ----

        public void Put(string n, char axis, double line, double u, double y) { if (axis == 'x') Add(n, u, y, line); else Add(n, line, y, u, 90); }

        /// <summary>Pieces of length l from lo to hi. Where that isn't whole they overlap, every other one 1 cm aside so nothing flickers.</summary>
        public void Lay(string n, char axis, double line, double lo, double hi, double y, double l = 2)
        {
            double times = (hi - lo) / l;
            int k = Math.Max(1, (int)Math.Ceiling(times - .01)), m = Mark;
            bool odd = Math.Abs(times - Math.Round(times)) > .01;
            for (int i = 0; i < k; i++)
                Put(n, axis, line + (odd ? .01 * (i % 2) : 0), k == 1 ? (lo + hi) / 2 : lo + l / 2 + (hi - lo - l) * i / (k - 1), y + (odd ? .004 * (i % 2) : 0));
            if (odd) Loose(m);
        }

        /// <summary>Whole pieces end to end.</summary>
        public void Run(string n, char axis, double line, double lo, double hi, double y) { for (double c = lo + 1; c < hi - .01; c += 2) Put(n, axis, line, c, y); }

        /// <summary>Courses of stone blocks with their joints alternating; rows: the middle of each.</summary>
        public void Stone(char axis, double line, double lo, double hi, params double[] rows)
        {
            const string one = "stone_wall_1x1", two = "stone_wall_2x1";
            double w = hi - lo;
            int n = (int)Math.Round(w);
            bool whole = Math.Abs(w - n) < .01;
            for (int r = 0; r < rows.Length; r++)
            {
                double y = rows[r], u = lo;
                if (!whole)
                {
                    if (w < 2) Lay(one, axis, line, lo, hi, y, 1);
                    else if (r % 2 == 1) { Put(one, axis, line, lo + .5, y); Lay(two, axis, line, w >= 3 ? lo + 1 : hi - 2, hi, y); }
                    else { Put(one, axis, line, hi - .5, y); Lay(two, axis, line, lo, w >= 3 ? hi - 1 : lo + 2, y); }
                    continue;
                }
                if (r % 2 == 1 && n > 1) { Put(one, axis, line, u + .5, y); u += 1; }
                while (hi - u > 1.9) { Put(two, axis, line, u + 1, y); u += 2; }
                if (hi - u > .5) Put(one, axis, line, u + .5, y);
            }
        }

        // ---- roofs, ridge along z ----

        /// <summary>45 degrees, eaves at h from the middle at height e. skip: no tile there (x with its side, and z).</summary>
        public void Roof45(double h, double e, IList<double> rows, Func<double, double, bool> skip)
        {
            double x = h - 1;
            for (; x > .49; x -= 2)
                foreach (int s in new[] { 1, -1 })
                    foreach (double z in rows)
                        if (!skip(s * x, z)) Add(Roofing + "_roof_45", s * x, e + h - x, z, s > 0 ? Right : Left);
            if (x > -.99) foreach (double z in rows) if (!skip(0, z)) Add(Roofing + "_roof_top_45", 0, e + h - 1, z, 90);
        }

        /// <summary>A small 26 degree roof, 4 m wide. CapEdge: the beams on one of its gables.</summary>
        public void Cap(double y, params double[] rows)
        {
            foreach (double z in rows) { Add(Roofing + "_roof", 1, y, z, Right); Add(Roofing + "_roof", -1, y, z, Left); }
        }
        public void CapEdge(double y, double z) { Add("wood_beam_26", 1, y, z, 180); Add("wood_beam_26", -1, y, z); }

        /// <summary>Raking beams on a 45 degree gable, crossed about a metre above the ridge.</summary>
        public void Edge(double h, double e, double z)
        {
            double x = h - 1, last = 0;
            for (; x > -.6; x -= 2)
            {
                foreach (int s in Sides) Add("wood_beam_45", s * x, e + h - x, z + (x < .4 ? .02 : 0), s > 0 ? 180 : 0);
                last = x;
            }
            if (last > .4) foreach (int s in Sides) Add("wood_beam_45", s * (last - 1), e + h - last + 1, z + .02 * s, s > 0 ? 180 : 0);
        }

        /// <summary>The wall under a 45 degree roof with side walls 3 m out, from t up; the middle 2 m is open below t+1. d: which way is out.</summary>
        public void Gable(double z, double t, int d)
        {
            const double drop = .28; // any higher and its edge shows through the roof
            int m = Mark;
            foreach (int s in Sides)
            {
                Add("wood_wall_roof_45", 2 * s, t - drop, z, s > 0 ? 180 : 0);
                Add("wood_wall_roof_45", s, t + 1 - drop, z + .03 * d, s > 0 ? 180 : 0);
            }
            Loose(m);
        }

        // ---- a wall: c the middle of a bay on its line, yaw outward, y its sill ----

        public HouseWall Wall(double x, double z, double yaw, double y) => new HouseWall(this, x, z, yaw, y);

        /// <summary>A level beam from p to q along one axis, its middle at height y: put on an edge of stone, half of it stands proud.</summary>
        public void Rail(double px, double pz, double qx, double qz, double y)
        {
            bool along = Math.Abs(qx - px) > Math.Abs(qz - pz);
            double a = along ? Math.Min(px, qx) : Math.Min(pz, qz), b = along ? Math.Max(px, qx) : Math.Max(pz, qz);
            (along ? Wall(0, pz, Back, 0) : Wall(px, 0, Left, 0)).Across(a, b, y, 0);
        }

        /// <summary>A pole on an upright edge of stone.</summary>
        public void Post(double x, double z, double y0, double y1) => Wall(x, z, Back, 0).Up(0, y0, y1, 0);

        public void AsDeco(Action draw) { m_deco = true; draw(); m_deco = false; }

        /// <summary>The house turned half round, its front to +Z, as a building the village can set down.</summary>
        public List<HousePart> Turned()
        {
            foreach (HousePart q in Parts) { q.X = -q.X + 0.0; q.Z = -q.Z + 0.0; q.Yaw = Mod(q.Yaw + 180); }
            return Parts;
        }
    }

    /// <summary>Trim on one wall: u along it, y up from its sill, d outward. Plain wood; in the Plains one member of each bay may be darkwood (accent).</summary>
    internal sealed class HouseWall
    {
        private readonly HouseKit m_kit;
        private readonly double m_x, m_z, m_yaw, m_y;

        public HouseWall(HouseKit kit, double x, double z, double yaw, double y) { m_kit = kit; m_x = x; m_z = z; m_yaw = yaw; m_y = y; }

        public void At(string n, double u, double y, double d, double turn = 0)
        {
            double t = m_yaw * Math.PI / 180;
            m_kit.Add(n, m_x + u * Math.Cos(t) + d * Math.Sin(t), m_y + y, m_z - u * Math.Sin(t) + d * Math.Cos(t), m_yaw + turn);
        }

        private static void Row(string two, string one, bool shorts, double a, double z, Action<string, double, double> put)
        {
            double l = z - a;
            bool whole = Math.Abs(l - Math.Round(l)) < .1;
            int i = 0;
            void Next(string n, double t) { put(n, t, i % 2 * .015); i++; }
            if (l >= 1.9 && (!shorts || !whole || Math.Round(l) % 2 == 0))
            {
                int k = (int)Math.Ceiling(l / 2 - .05);
                for (int j = 0; j < k; j++) Next(two, a + 1 + (l - 2) * j / Math.Max(k - 1, 1));
            }
            else if (l >= 1.9) { for (int j = 0; j < (int)(l / 2); j++) Next(two, a + 1 + 2 * j); Next(one, z - .5); }
            else
            {
                int k = Math.Max(1, (int)Math.Ceiling(l - .05));
                for (int j = 0; j < k; j++) Next(one, k == 1 ? (a + z) / 2 : a + .5 + (l - 1) * j / (k - 1));
            }
        }

        /// <summary>A level beam from u0 to u1.</summary>
        public void Across(double u0, double u1, double y, double d, bool accent = false)
        {
            bool dark = accent && m_kit.Plains;
            // (the middle of a darkwood beam lies a quarter of a metre above its own point)
            Row(dark ? "darkwood_beam" : "wood_beam", "wood_beam_1", !dark, u0, u1, (n, t, e) => At(n, t, y - (n == "darkwood_beam" ? .25 : 0), d - e));
        }

        /// <summary>An upright pole from y0 to y1.</summary>
        public void Up(double u, double y0, double y1, double d) => Row("wood_pole2", "wood_pole", true, y0, y1, (n, t, e) => At(n, u, t, d - e));

        /// <summary>A beam at 45 degrees with its middle on u, y; up = 1 rises towards +u.</summary>
        public void Slant(double u, double y, int up, double d) => At("wood_beam_45", u, y, d, up > 0 ? 0 : 180);

        /// <summary>Fills an opening, metre by metre (the middle u, the foot y of each): crystal behind iron bars in the Plains, else a lattice of stools.</summary>
        public void Fill(IEnumerable<double[]> cells, double d)
        {
            List<double[]> all = cells.OrderBy(c => c[0]).ThenBy(c => c[1]).ToList();
            if (m_kit.Plains)
            {
                foreach (double[] c in all) At("iron_wall_1x1", c[0], c[1], d + .2);
                foreach (double[] c in all) At("crystal_wall_1x1", c[0], c[1], d + .08);
                return;
            }
            m_kit.AsDeco(() =>
            {
                foreach (double[] c in all)
                    foreach (double i in new[] { -.25, .25 })
                        foreach (double j in new[] { 0, .5 }) At("piece_chair", c[0] + i, c[1] + j - .07, d);
            });
        }

        /// <summary>A window 2 m wide and 1 m high in a wall whose faces are `face` from its line: a closed frame on both sides, sill, shutters.</summary>
        public void Window(double face)
        {
            const double e = 1;
            foreach (double d in new[] { face + .06, -face - .06 })
            {
                foreach (int s in HouseKit.Sides) Up(s * (e + .08), 0, 1, d);
                Across(-e - .18, e + .18, -.06, d);
                Across(-e - .25, e + .25, d > 0 ? .94 : 1.08, d + .02, d > 0); // (outside lower, or it comes through the roof over it)
            }
            foreach (int s in HouseKit.Sides) At("wood_window", (e + .72) * s, .5, face + .06, s > 0 ? 0 : 180);
            Fill(new[] { new[] { -.5, 0.0 }, new[] { .5, 0.0 } }, face < .3 ? 0 : .1);
        }

        /// <summary>Two holes 1 x 2 m in stone with a pier between them: arches in the Plains, plain frames before.</summary>
        public void Arcade(double face = .5)
        {
            double f = face + .1;
            foreach (int u in HouseKit.Sides)
            {
                if (m_kit.Plains) { At("darkwood_arch", u - 1, 0, f + .02); At("darkwood_arch", u + 1, 0, f - .01, 180); }
                else foreach (int s in HouseKit.Sides) Up(u + .62 * s, 0, 2, f);
                Fill(new[] { new[] { (double)u, 0.0 }, new[] { (double)u, 1.0 } }, 0);
                At("wood_floor_1x1", u, .08, face + .4);
            }
            Across(-2, 2, 2.2, f + .1, true);
            Up(0, -.1, 2, f + .16);
            Across(-2, 2, -.12, f + .14);
            foreach (int s in HouseKit.Sides) Up(2 * s, -.1, 2, f + .12);
        }
    }
}
