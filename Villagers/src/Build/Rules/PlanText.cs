using System;
using System.Collections.Generic;
using System.Globalization;

namespace Villagers
{
    /// <summary>One piece of a building from a file, in metres from the building's middle on the ground.</summary>
    internal struct PlanPart
    {
        public string Prefab;
        public float X, Y, Z;
        public float Qx, Qy, Qz, Qw;
        public float Sx, Sy, Sz;

        public bool Scaled => Math.Abs(Sx - 1f) + Math.Abs(Sy - 1f) + Math.Abs(Sz - 1f) > 0.01f;
    }

    /// <summary>A building read from a file.</summary>
    internal sealed class BuildPlan
    {
        public string Name = "", Creator = "", Description = "", Category = "";
        public readonly List<PlanPart> Parts = new List<PlanPart>();
        /// <summary>Lines that couldn't be read.</summary>
        public int Bad;
        /// <summary>How many pieces the file holds, also those past the limit (Parts stops there).</summary>
        public int Total;
        public float Width, Depth, Height;

        public bool TooBig => Total > PlanText.Most;
    }

    /// <summary>
    /// Reads the building files other mods write: PlanBuild's and Infinity Hammer's .blueprint (name;category;x;y;z;qx;qy;qz;qw;
    /// info;sx;sy;sz under #Pieces) and BuildShare's older .vbuild (name qx qy qz qw x y z). The building is turned round its
    /// middle along the ground. Height 0 in the file is the ground: what's under it was meant to be dug in. Only a file whose
    /// lowest piece is nowhere near 0 is set down on that piece.
    /// </summary>
    internal static class PlanText
    {
        public const int Most = 5000;
        private const float MostAbove = 1f, MostBelow = 8f;

        public static BuildPlan Read(string text, bool vbuild = false)
        {
            var b = new BuildPlan();
            bool pieces = true; // a file without headings holds pieces only
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim().TrimStart('\uFEFF');
                if (line.Length == 0) continue;
                if (line[0] == '#')
                {
                    if (!Header(b, line)) pieces = line.Equals("#Pieces", StringComparison.OrdinalIgnoreCase) || (pieces && line.IndexOf(':') > 0);
                    continue;
                }
                if (!pieces) continue;
                if (!(vbuild ? Old(line, out PlanPart p) : Piece(line, out p))) { b.Bad++; continue; }
                b.Total++;
                if (b.Total <= Most) b.Parts.Add(p);
            }
            Settle(b);
            return b;
        }

        /// <summary>True when the line was one of the headings that say something about the building.</summary>
        private static bool Header(BuildPlan b, string line)
        {
            int colon = line.IndexOf(':');
            if (colon < 0) return false;
            string value = line.Substring(colon + 1).Trim().Trim('"').Trim();
            switch (line.Substring(1, colon - 1).Trim().ToLowerInvariant())
            {
                case "name": b.Name = value; return true;
                case "creator": b.Creator = value; return true;
                case "description": b.Description = value; return true;
                case "category": b.Category = value; return true;
                default: return false;
            }
        }

        private static bool F(string s, out float v) =>
            float.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v)
            && !float.IsNaN(v) && !float.IsInfinity(v) && Math.Abs(v) < 10000f;

        private static bool Piece(string line, out PlanPart p)
        {
            p = new PlanPart { Sx = 1f, Sy = 1f, Sz = 1f };
            string[] f = line.Split(';');
            if (f.Length < 9 || f[0].Trim().Length == 0
                || !F(f[2], out p.X) || !F(f[3], out p.Y) || !F(f[4], out p.Z)
                || !F(f[5], out p.Qx) || !F(f[6], out p.Qy) || !F(f[7], out p.Qz) || !F(f[8], out p.Qw)) return false;
            p.Prefab = f[0].Trim();
            if (f.Length >= 13 && F(f[10], out float sx) && F(f[11], out float sy) && F(f[12], out float sz) && sx > 0f && sy > 0f && sz > 0f)
            {
                p.Sx = sx; p.Sy = sy; p.Sz = sz;
            }
            Straight(ref p);
            return true;
        }

        private static bool Old(string line, out PlanPart p)
        {
            p = new PlanPart { Sx = 1f, Sy = 1f, Sz = 1f };
            string[] f = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (f.Length < 8
                || !F(f[1], out p.Qx) || !F(f[2], out p.Qy) || !F(f[3], out p.Qz) || !F(f[4], out p.Qw)
                || !F(f[5], out p.X) || !F(f[6], out p.Y) || !F(f[7], out p.Z)) return false;
            p.Prefab = f[0];
            Straight(ref p);
            return true;
        }

        /// <summary>A turn of length 1, or no turn at all when the file's makes no sense.</summary>
        private static void Straight(ref PlanPart p)
        {
            double n = Math.Sqrt((double)p.Qx * p.Qx + (double)p.Qy * p.Qy + (double)p.Qz * p.Qz + (double)p.Qw * p.Qw);
            if (n < 1e-5) { p.Qx = p.Qy = p.Qz = 0f; p.Qw = 1f; return; }
            p.Qx = (float)(p.Qx / n); p.Qy = (float)(p.Qy / n); p.Qz = (float)(p.Qz / n); p.Qw = (float)(p.Qw / n);
        }

        private static void Settle(BuildPlan b)
        {
            if (b.Parts.Count == 0) return;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (PlanPart p in b.Parts)
            {
                x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X);
                y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y);
                z0 = Math.Min(z0, p.Z); z1 = Math.Max(z1, p.Z);
            }
            b.Width = x1 - x0; b.Depth = z1 - z0; b.Height = y1 - y0;
            float mx = (x0 + x1) / 2f, mz = (z0 + z1) / 2f, my = y0 > MostAbove || y0 < -MostBelow ? y0 : 0f;
            for (int i = 0; i < b.Parts.Count; i++)
            {
                PlanPart p = b.Parts[i];
                p.X -= mx; p.Y -= my; p.Z -= mz;
                b.Parts[i] = p;
            }
        }

        /// <summary>How many of each piece.</summary>
        public static Dictionary<string, int> Count(IEnumerable<PlanPart> parts)
        {
            var d = new Dictionary<string, int>();
            foreach (PlanPart p in parts) { d.TryGetValue(p.Prefab, out int n); d[p.Prefab] = n + 1; }
            return d;
        }
    }
}
