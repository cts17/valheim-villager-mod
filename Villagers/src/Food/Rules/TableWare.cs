using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>A wooden plate and a wooden spoon, drawn from numbers. In metres, up is y, lying at y = 0; the spoon points along z.</summary>
    internal class TableWare
    {
        public readonly List<float> Points = new List<float>();
        public readonly List<float> Normals = new List<float>();
        public const float PlateFloor = 0.014f; // how high food stands on it

        public static TableWare Plate()
        {
            var w = new TableWare();
            const int sides = 14;
            // from the foot, out under the rim, over it and down to the floor of the plate
            float[] r = { 0.135f, 0.245f, 0.250f, 0.238f, 0.170f, 0f }, y = { 0f, 0.022f, 0.030f, 0.032f, PlateFloor, PlateFloor };
            float[] outX = { 0.4f, 1f, 0f, -0.3f, 0f }, outY = { -1f, 0.2f, 1f, 1f, 1f };
            for (int i = 0; i < sides; i++)
            {
                double a = Math.PI * 2 * i / sides, b = Math.PI * 2 * (i + 1) / sides, m = (a + b) / 2;
                float ca = (float)Math.Cos(a), sa = (float)Math.Sin(a), cb = (float)Math.Cos(b), sb = (float)Math.Sin(b), cm = (float)Math.Cos(m), sm = (float)Math.Sin(m);
                for (int k = 0; k + 1 < r.Length; k++)
                    w.Quad(ca * r[k], y[k], sa * r[k], cb * r[k], y[k], sb * r[k], cb * r[k + 1], y[k + 1], sb * r[k + 1], ca * r[k + 1], y[k + 1], sa * r[k + 1], cm * outX[k], outY[k], sm * outX[k]);
            }
            return w;
        }

        public static TableWare Spoon()
        {
            var w = new TableWare();
            // half widths and heights along its length: the handle, then the bowl, hollow on top
            float[] z = { -0.13f, -0.10f, 0.02f, 0.045f, 0.075f, 0.105f, 0.125f }, half = { 0.008f, 0.010f, 0.007f, 0.018f, 0.027f, 0.020f, 0.006f };
            float[] top = { 0.020f, 0.022f, 0.014f, 0.016f, 0.018f, 0.018f, 0.016f }, low = { 0.010f, 0.012f, 0.005f, 0.002f, 0f, 0.003f, 0.010f }, mid = { 0.022f, 0.025f, 0.017f, 0.011f, 0.006f, 0.010f, 0.016f };
            for (int i = 0; i + 1 < z.Length; i++)
                for (int s = -1; s <= 1; s += 2)
                {
                    w.Quad(0f, mid[i], z[i], half[i] * s, top[i], z[i], half[i + 1] * s, top[i + 1], z[i + 1], 0f, mid[i + 1], z[i + 1], 0f, 1f, 0f);
                    w.Quad(half[i] * s, top[i], z[i], 0f, low[i], z[i], 0f, low[i + 1], z[i + 1], half[i + 1] * s, top[i + 1], z[i + 1], s, -0.3f, 0f);
                }
            return w;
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
