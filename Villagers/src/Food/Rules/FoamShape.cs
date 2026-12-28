using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>
    /// The top of a full tankard, drawn from numbers to fit the game's own: the beer nearly to the brim, and foam heaped on
    /// one side of it that has run over. In the tankard model's own metres, up is y. Flat faces, three points each.
    /// </summary>
    internal class FoamShape
    {
        private const float Brim = 0.293f, BeerAt = 0.277f, Inside = 0.079f, Outside = 0.099f;

        public readonly List<float> Points = new List<float>();  // x, y, z
        public readonly List<float> Normals = new List<float>();
        public int BeerCount { get; private set; } // the first this many points are the beer's, the rest the foam's

        public FoamShape()
        {
            const int sides = 10;
            for (int i = 0; i < sides; i++)
            {
                double a = Math.PI * 2 * i / sides, b = Math.PI * 2 * (i + 1) / sides;
                Face(0f, BeerAt, 0f, X(a, Inside), BeerAt, Z(a, Inside), X(b, Inside), BeerAt, Z(b, Inside), 0f, 1f, 0f);
            }
            BeerCount = Points.Count / 3;
            Blob(-0.030f, BeerAt, -0.030f, 0.043f, 0.034f);
            Blob(-0.050f, BeerAt, 0.016f, 0.030f, 0.027f);
            Blob(0.020f, BeerAt, -0.050f, 0.029f, 0.026f);
            Blob(-0.004f, BeerAt, 0.006f, 0.026f, 0.017f);
            Blob(-0.036f, BeerAt, 0.046f, 0.020f, 0.017f);
            Run(3.9, 0.034f, 0.048f);
            Run(3.25, 0.024f, 0.030f);
        }

        private static float X(double a, float r) => (float)Math.Cos(a) * r;
        private static float Z(double a, float r) => (float)Math.Sin(a) * r;

        /// <summary>Half a ball, a little squashed.</summary>
        private void Blob(float x, float y, float z, float r, float high)
        {
            const int sides = 7;
            float[] at = { 0f, 0.55f, 1f }, wide = { 1f, 0.82f, 0.32f };
            for (int i = 0; i < sides; i++)
            {
                double a = Math.PI * 2 * i / sides, b = Math.PI * 2 * (i + 1) / sides, m = (a + b) / 2;
                for (int k = 0; k + 1 < at.Length; k++)
                {
                    float y0 = y + high * at[k], y1 = y + high * at[k + 1], r0 = r * wide[k], r1 = r * wide[k + 1];
                    Quad(x + X(a, r0), y0, z + Z(a, r0), x + X(b, r0), y0, z + Z(b, r0), x + X(b, r1), y1, z + Z(b, r1), x + X(a, r1), y1, z + Z(a, r1), X(m, 1f), 0.4f, Z(m, 1f));
                }
                float t = r * wide[2];
                Face(x, y + high, z, x + X(a, t), y + high, z + Z(a, t), x + X(b, t), y + high, z + Z(b, t), 0f, 1f, 0f);
            }
        }

        /// <summary>Foam that has run over the brim and down the outside.</summary>
        private void Run(double angle, float wide, float down)
        {
            float ox = X(angle, 1f), oz = Z(angle, 1f), sx = -oz * wide * 0.5f, sz = ox * wide * 0.5f;
            float top = Brim + 0.007f, low = Brim - down;
            float[] r = { Inside - 0.02f, Outside, Outside + 0.008f, Outside + 0.009f }, y = { top, top, Brim - 0.010f, low };
            float[] w = { 1f, 1f, 1f, 0.7f };
            for (int i = 0; i + 1 < r.Length; i++)
            {
                float ax = ox * r[i], az = oz * r[i], bx = ox * r[i + 1], bz = oz * r[i + 1], p = w[i], q = w[i + 1];
                Quad(ax - sx * p, y[i], az - sz * p, ax + sx * p, y[i], az + sz * p, bx + sx * q, y[i + 1], bz + sz * q, bx - sx * q, y[i + 1], bz - sz * q, ox, 1f, oz);
                for (int s = -1; s <= 1; s += 2) // its edges, down to the wood
                    Quad(ax + sx * p * s, y[i], az + sz * p * s, bx + sx * q * s, y[i + 1], bz + sz * q * s,
                        bx * 0.86f + sx * q * s, y[i + 1] - 0.012f, bz * 0.86f + sz * q * s, ax * 0.86f + sx * p * s, y[i] - 0.012f, az * 0.86f + sz * p * s, sx * s, 0f, sz * s);
            }
        }

        private void Quad(float ax, float ay, float az, float bx, float by, float bz, float cx, float cy, float cz, float dx, float dy, float dz, float ox, float oy, float oz)
        {
            Face(ax, ay, az, bx, by, bz, cx, cy, cz, ox, oy, oz);
            Face(ax, ay, az, cx, cy, cz, dx, dy, dz, ox, oy, oz);
        }

        /// <summary>One flat face, wound to be seen from the outward side.</summary>
        private void Face(float ax, float ay, float az, float bx, float by, float bz, float cx, float cy, float cz, float ox, float oy, float oz)
        {
            float ux = bx - ax, uy = by - ay, uz = bz - az, vx = cx - ax, vy = cy - ay, vz = cz - az;
            float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
            float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len < 1e-9f) return;
            bool turn = nx * ox + ny * oy + nz * oz < 0f;
            if (turn) len = -len;
            Point(ax, ay, az);
            if (turn) { Point(cx, cy, cz); Point(bx, by, bz); }
            else { Point(bx, by, bz); Point(cx, cy, cz); }
            for (int i = 0; i < 3; i++) { Normals.Add(nx / len); Normals.Add(ny / len); Normals.Add(nz / len); }
        }

        private void Point(float x, float y, float z) { Points.Add(x); Points.Add(y); Points.Add(z); }
    }
}
