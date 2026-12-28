using System;

namespace Villagers
{
    /// <summary>One area of a picture and its two colours: the darkest of it becomes Low, the brightest High (0xRRGGBB). Edges are 0 to 1 from the top left; a round one fills the oval between them.</summary>
    internal class Dab
    {
        public readonly float Left, Top, Right, Bottom;
        public readonly int Low, High;
        public readonly bool Round;

        public Dab(float left, float top, float right, float bottom, int low, int high, bool round = false)
        {
            Left = left; Top = top; Right = right; Bottom = bottom; Low = low; High = high; Round = round;
        }
    }

    /// <summary>Recolours a game picture area by area, keeping its light and dark. No game is in here, so the tests can run it.</summary>
    internal static class PaintRules
    {
        private const float LeastRange = 60f; // an area this even or evener keeps to the middle of its two colours
        private const int Empty = 24;         // the sum of a pixel nothing is drawn on (between the areas of a picture)

        /// <summary>The picture is RGBA, four bytes a pixel, row by row from the bottom, as the game gives it.</summary>
        public static void Paint(byte[] rgba, int width, int height, Dab[] dabs)
        {
            if (rgba == null || dabs == null || width <= 0 || height <= 0 || rgba.Length < width * height * 4) return;
            var was = (byte[])rgba.Clone();
            foreach (Dab d in dabs)
            {
                int x0 = Edge(d.Left, width), x1 = Edge(d.Right, width), y0 = Edge(1f - d.Bottom, height), y1 = Edge(1f - d.Top, height);
                float sum = 0f, least = 255f, most = 0f;
                int n = 0;
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        int i = (y * width + x) * 4;
                        if (!Within(d, x, y, x0, y0, x1, y1)) continue;
                        if (was[i] + was[i + 1] + was[i + 2] < Empty) continue;
                        float l = Light(was, i);
                        sum += l; n++;
                        least = Math.Min(least, l); most = Math.Max(most, l);
                    }
                if (n == 0) { sum = 0f; n = 1; least = most = 0f; } // a black area is all one shade
                float mean = sum / n, range = Math.Max(LeastRange, most - least);
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        int i = (y * width + x) * 4;
                        if (!Within(d, x, y, x0, y0, x1, y1)) continue;
                        float t = Math.Max(0f, Math.Min(1f, 0.5f + (Light(was, i) - mean) / range));
                        for (int c = 0; c < 3; c++)
                        {
                            int shift = 16 - c * 8;
                            float low = (d.Low >> shift) & 255, high = (d.High >> shift) & 255;
                            rgba[i + c] = (byte)(low + (high - low) * t + 0.5f);
                        }
                    }
            }
        }

        private static bool Within(Dab d, int x, int y, int x0, int y0, int x1, int y1)
        {
            if (!d.Round) return true;
            float u = (x + 0.5f - x0) / (x1 - x0) * 2f - 1f, v = (y + 0.5f - y0) / (y1 - y0) * 2f - 1f;
            return u * u + v * v <= 1f;
        }

        private static int Edge(float at, int size) => Math.Max(0, Math.Min(size, (int)Math.Round(at * size)));

        private static float Light(byte[] p, int i) => p[i] * 0.3f + p[i + 1] * 0.59f + p[i + 2] * 0.11f;
    }
}
