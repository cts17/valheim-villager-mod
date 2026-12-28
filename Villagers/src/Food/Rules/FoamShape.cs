using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>
    /// The top of a full tankard, drawn from numbers to fit the game's own: the beer nearly to the brim, and a head of foam in
    /// soft heaps, open at one side, that has run over in two fat drops. In the tankard model's own metres, up is y. Flat faces, three points each.
    /// </summary>
    internal class FoamShape
    {
        private const float Brim = 0.293f, BeerAt = 0.277f, Inside = 0.079f, Outside = 0.099f;
        private const double Open = 0.55; // which way the bare beer shows, away from the drops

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
            Ball(X(Open + Math.PI, 0.016f), BeerAt, Z(Open + Math.PI, 0.016f), 0.060f, 0.022f, 0.070f, Open); // one soft head, short of the opening
            for (int i = 0; i < 6; i++) // low swells round the brim
            {
                double a = Open + 1.15 + (Math.PI * 2 - 2.3) * i / 5;
                Ball(X(a, 0.050f), BeerAt + 0.002f, Z(a, 0.050f), 0.032f, i % 2 == 0 ? 0.021f : 0.017f, 0.040f, a);
            }
            Ball(X(Open + 2.6, 0.022f), BeerAt + 0.008f, Z(Open + 2.6, 0.022f), 0.036f, 0.022f, 0.032f, 0.9);
            Drop(3.95, 0.021f, 0.040f);
            Drop(3.30, 0.016f, 0.026f);
        }

        private static float X(double a, float r) => (float)Math.Cos(a) * r;
        private static float Z(double a, float r) => (float)Math.Sin(a) * r;

        /// <summary>A ball drawn out along its own axes: across (a first radius that points along the turn), up and along.</summary>
        private void Ball(float x, float y, float z, float across, float high, float along, double turn)
        {
            const int sides = 8, rings = 5;
            float c = X(turn, 1f), s = Z(turn, 1f);
            for (int k = 0; k < rings; k++)
            {
                double low = Math.PI * k / rings - Math.PI / 2, up = Math.PI * (k + 1) / rings - Math.PI / 2;
                for (int i = 0; i < sides; i++)
                {
                    float[] p = new float[12];
                    for (int n = 0; n < 4; n++)
                    {
                        double a = Math.PI * 2 * (n == 0 || n == 3 ? i : i + 1) / sides, b = n < 2 ? low : up;
                        float u = X(a, across) * X(b, 1f), w = Z(a, along) * X(b, 1f);
                        p[n * 3] = x + u * c - w * s;
                        p[n * 3 + 1] = y + Z(b, high);
                        p[n * 3 + 2] = z + u * s + w * c;
                    }
                    float ox = (p[0] + p[3] + p[6] + p[9]) / 4 - x, oy = (p[1] + p[4] + p[7] + p[10]) / 4 - y, oz = (p[2] + p[5] + p[8] + p[11]) / 4 - z;
                    int from = Points.Count;
                    Quad(p[0], p[1], p[2], p[3], p[4], p[5], p[6], p[7], p[8], p[9], p[10], p[11], ox, oy, oz);
                    for (int n = from; n < Points.Count; n += 3) // round, not faceted: each point faces away from the middle
                    {
                        float nx = Points[n] - x, ny = (Points[n + 1] - y) * across / high, nz = Points[n + 2] - z, len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                        Normals[n] = nx / len; Normals[n + 1] = ny / len; Normals[n + 2] = nz / len;
                    }
                }
            }
        }

        /// <summary>Foam that has run over the brim: a heap across it, with a drop hanging down the outside.</summary>
        private void Drop(double angle, float wide, float down)
        {
            Ball(X(angle, Outside - 0.014f), Brim - 0.002f, Z(angle, Outside - 0.014f), 0.020f, 0.010f, wide * 1.5f, angle);
            Ball(X(angle, Outside - 0.001f), Brim - down * 0.42f, Z(angle, Outside - 0.001f), 0.007f, down * 0.68f, wide * 0.9f, angle);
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
