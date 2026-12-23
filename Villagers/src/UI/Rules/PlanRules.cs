using System;

namespace Villagers
{
    /// <summary>
    /// Drawing for the Zones map's picture, without the game: fills the shape a box leaves when seen straight from
    /// above. Points are in picture pixels, x right and y up, a pixel's middle at +0.5.
    /// </summary>
    internal static class PlanRules
    {
        /// <summary>
        /// The convex outline round the first n points, anticlockwise, written to hx/hy (which need room for 2n).
        /// Returns its number of corners; under 3 means there's no area.
        /// </summary>
        public static int Hull(float[] x, float[] y, int n, float[] hx, float[] hy)
        {
            // sorted by x, then y (a box has 8 corners, so a plain insertion sort)
            for (int i = 1; i < n; i++)
            {
                float px = x[i], py = y[i];
                int j = i - 1;
                while (j >= 0 && (x[j] > px || (x[j] == px && y[j] > py))) { x[j + 1] = x[j]; y[j + 1] = y[j]; j--; }
                x[j + 1] = px; y[j + 1] = py;
            }
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                while (k >= 2 && Cross(hx, hy, k, x[i], y[i]) <= 1e-6f) k--;
                hx[k] = x[i]; hy[k++] = y[i];
            }
            int low = k + 1;
            for (int i = n - 2; i >= 0; i--)
            {
                while (k >= low && Cross(hx, hy, k, x[i], y[i]) <= 1e-6f) k--;
                hx[k] = x[i]; hy[k++] = y[i];
            }
            return k - 1;
        }

        private static float Cross(float[] hx, float[] hy, int k, float px, float py) =>
            (hx[k - 1] - hx[k - 2]) * (py - hy[k - 2]) - (hy[k - 1] - hy[k - 2]) * (px - hx[k - 2]);

        /// <summary>
        /// Calls put(pixel index, on the edge) for each pixel of a size x size picture inside an anticlockwise convex
        /// outline, or up to grow pixels outside it (so a thin wall never slips between pixels). Edge pixels are those
        /// within edge pixels of the rim. Parts outside the picture are left out.
        /// </summary>
        public static void Fill(float[] hx, float[] hy, int n, int size, float grow, float edge, Action<int, bool> put)
        {
            if (n < 3) return;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                x0 = Math.Min(x0, hx[i]); x1 = Math.Max(x1, hx[i]);
                y0 = Math.Min(y0, hy[i]); y1 = Math.Max(y1, hy[i]);
            }
            int ax = Math.Max(0, (int)Math.Floor(x0 - grow)), bx = Math.Min(size - 1, (int)Math.Floor(x1 + grow));
            int ay = Math.Max(0, (int)Math.Floor(y0 - grow)), by = Math.Min(size - 1, (int)Math.Floor(y1 + grow));
            for (int py = ay; py <= by; py++)
                for (int px = ax; px <= bx; px++)
                {
                    float cx = px + 0.5f, cy = py + 0.5f, near = float.MaxValue;
                    for (int i = 0; i < n && near >= -grow; i++)
                    {
                        int j = i + 1 == n ? 0 : i + 1;
                        float ex = hx[j] - hx[i], ey = hy[j] - hy[i];
                        float len = (float)Math.Sqrt(ex * ex + ey * ey);
                        if (len < 1e-5f) continue;
                        near = Math.Min(near, (ex * (cy - hy[i]) - ey * (cx - hx[i])) / len);
                    }
                    if (near >= -grow) put(py * size + px, near < edge);
                }
        }
    }
}
