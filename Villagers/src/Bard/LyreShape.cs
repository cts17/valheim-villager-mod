using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Bard's lyre, drawn from numbers: a northern round lyre with a deep sound box, two arms curving up to a
    /// crossbar, six strings and bronze fittings. In metres; the middle of its foot is at 0,0,0, up is y, and the
    /// strings are on the +z side. Flat-shaded and chunky, with a small blocky texture, to sit well beside the game's
    /// own things. Only plain vector sums here (nothing that needs the game running), so it can be drawn outside it too.
    /// </summary>
    internal static class LyreShape
    {
        public const float Height = 0.56f;
        public const int Strings = 6;
        public const float StringZ = 0.047f;    // how far the strings stand in front of the middle of the box
        public const float StrumY = 0.235f;     // where the hand crosses the strings
        public const float GripY = 0.36f;       // where the other hand holds an arm
        public const int TexSize = 64;

        public static readonly List<Vector3> Verts = new List<Vector3>();
        public static readonly List<Vector3> Normals = new List<Vector3>();
        public static readonly List<Vector2> Uvs = new List<Vector2>();
        public static readonly List<int> Tris = new List<int>();

        // Strips of the texture, left to right, in pixels: from, width.
        private struct Paint { public int From, Width; }
        private static readonly Paint Wood = new Paint { From = 0, Width = 32 };
        private static readonly Paint Dark = new Paint { From = 32, Width = 16 };
        private static readonly Paint Bronze = new Paint { From = 48, Width = 8 };
        private static readonly Paint Gut = new Paint { From = 56, Width = 8 };

        /// <summary>Where string i crosses this height (they fan out a little towards the crossbar).</summary>
        public static Vector3 StringAt(int i, float y)
        {
            float t = Mathf.Clamp01((y - 0.075f) / (0.50f - 0.075f));
            float side = (i - (Strings - 1) * 0.5f) / ((Strings - 1) * 0.5f);
            return new Vector3(side * (0.030f + 0.024f * t), y, StringZ - 0.010f * t);
        }

        /// <summary>The middle line of an arm (side -1 or 1) at t 0..1, from inside the box to the crossbar.</summary>
        public static Vector3 ArmAt(float side, float t)
        {
            float x = 0.088f + 0.030f * Mathf.Sin(t * Mathf.PI * 0.80f) - 0.004f * t;
            return new Vector3(side * x, 0.225f + (0.515f - 0.225f) * t, 0f);
        }

        public static void Make()
        {
            if (Verts.Count > 0) return;
            Box();
            for (int s = -1; s <= 1; s += 2)
            {
                Arm(s);
                // a bronze boss where each arm meets the crossbar, front and back
                Vector3 top = ArmAt(s, 1f);
                Disc(new Vector3(top.x, 0.518f, 0.024f), 0.019f, 0.008f, 8, Bronze);
                Disc(new Vector3(top.x, 0.518f, -0.024f), 0.019f, -0.008f, 8, Bronze);
                // two round sound holes
                Disc(new Vector3(s * 0.066f, 0.185f, 0.0275f), 0.014f, 0.0012f, 8, Dark);
            }
            // the crossbar, a little proud of the arms at both ends
            Block(new Vector3(0f, 0.518f, 0f), new Vector3(0.148f, 0.019f, 0.024f), Dark, 0.006f);
            // the tailpiece at the foot, and the bridge that lifts the strings off the box
            Block(new Vector3(0f, 0.062f, 0.034f), new Vector3(0.040f, 0.012f, 0.012f), Bronze, 0.003f);
            Block(new Vector3(0f, 0.135f, 0.035f), new Vector3(0.050f, 0.007f, 0.0115f), Dark, 0.002f);
            for (int i = 0; i < Strings; i++)
            {
                Vector3 top = StringAt(i, 0.515f);
                Strand(StringAt(i, 0.066f), top, 0.0016f, Gut);
                // its peg, through the crossbar
                Block(new Vector3(top.x, 0.546f, 0f), new Vector3(0.0055f, 0.014f, 0.009f), i % 2 == 0 ? Bronze : Dark, 0.0015f);
            }
        }

        // ---------- the parts ----------

        /// <summary>The sound box: a rounded outline, thick, its front and back edges cut at a slant.</summary>
        private static void Box()
        {
            var o = new List<Vector2>();
            const int n = 14;
            // the round foot, from the right side under to the left
            for (int i = 0; i <= n; i++)
            {
                float a = -Mathf.PI * i / n;
                o.Add(new Vector2(Mathf.Cos(a) * 0.125f, 0.120f + Mathf.Sin(a) * 0.120f));
            }
            o.Add(new Vector2(-0.121f, 0.190f));
            o.Add(new Vector2(-0.108f, 0.240f));
            o.Add(new Vector2(-0.070f, 0.258f));
            o.Add(new Vector2(0.070f, 0.258f));
            o.Add(new Vector2(0.108f, 0.240f));
            o.Add(new Vector2(0.121f, 0.190f));
            Vector2 mid = new Vector2(0f, 0.13f);
            const float half = 0.028f, cut = 0.010f;
            var inner = new List<Vector2>();
            foreach (Vector2 p in o) inner.Add(mid + (p - mid) * 0.92f);
            for (int i = 0; i < o.Count; i++)
            {
                int j = (i + 1) % o.Count;
                Vector3 a = o[i], b = o[j], ai = inner[i], bi = inner[j], c = mid;
                Vector3 zf = new Vector3(0f, 0f, half), zc = new Vector3(0f, 0f, half - cut);
                Vector3 outward = (a + b) * 0.5f - c;
                Quad(a - zc, b - zc, b + zc, a + zc, outward, Dark);
                Quad(a + zc, b + zc, bi + zf, ai + zf, outward + Vector3.forward * 0.1f, Wood);
                Quad(a - zc, b - zc, bi - zf, ai - zf, outward - Vector3.forward * 0.1f, Wood);
                Tri(c + zf, ai + zf, bi + zf, Vector3.forward, Wood);
                Tri(c - zf, ai - zf, bi - zf, Vector3.back, Wood);
            }
        }

        private static void Arm(float side)
        {
            const int n = 7;
            const float hz = 0.020f;
            for (int i = 0; i < n; i++)
            {
                float t0 = i / (float)n, t1 = (i + 1) / (float)n;
                Vector3 p = ArmAt(side, t0), q = ArmAt(side, t1);
                Vector3 across0 = new Vector3(Thick(t0), 0f, 0f), across1 = new Vector3(Thick(t1), 0f, 0f);
                Vector3 z = new Vector3(0f, 0f, hz);
                Quad(p - across0 + z, p + across0 + z, q + across1 + z, q - across1 + z, Vector3.forward, Wood);
                Quad(p - across0 - z, p + across0 - z, q + across1 - z, q - across1 - z, Vector3.back, Wood);
                Quad(p + across0 - z, p + across0 + z, q + across1 + z, q + across1 - z, Vector3.right, Wood);
                Quad(p - across0 - z, p - across0 + z, q - across1 + z, q - across1 - z, Vector3.left, Wood);
            }
        }

        private static float Thick(float t) => 0.022f - 0.006f * t;

        /// <summary>A block with its front and back edges cut at a slant.</summary>
        private static void Block(Vector3 c, Vector3 h, Paint paint, float cut)
        {
            Vector3[] r = { new Vector3(-h.x, -h.y, 0f), new Vector3(h.x, -h.y, 0f), new Vector3(h.x, h.y, 0f), new Vector3(-h.x, h.y, 0f) };
            Vector3[] k = { new Vector3(-h.x + cut, -h.y + cut, 0f), new Vector3(h.x - cut, -h.y + cut, 0f), new Vector3(h.x - cut, h.y - cut, 0f), new Vector3(-h.x + cut, h.y - cut, 0f) };
            Vector3 f = new Vector3(0f, 0f, h.z), e = new Vector3(0f, 0f, h.z - cut);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Vector3 outward = r[i] + r[j];
                outward = i % 2 == 0 ? new Vector3(0f, outward.y, 0f) : new Vector3(outward.x, 0f, 0f);
                Quad(c + r[i] - e, c + r[j] - e, c + r[j] + e, c + r[i] + e, outward, paint);
                Quad(c + r[i] + e, c + r[j] + e, c + k[j] + f, c + k[i] + f, outward.normalized + Vector3.forward, paint);
                Quad(c + r[i] - e, c + r[j] - e, c + k[j] - f, c + k[i] - f, outward.normalized + Vector3.back, paint);
            }
            Quad(c + k[0] + f, c + k[1] + f, c + k[2] + f, c + k[3] + f, Vector3.forward, paint);
            Quad(c + k[0] - f, c + k[1] - f, c + k[2] - f, c + k[3] - f, Vector3.back, paint);
        }

        /// <summary>A flat round boss standing out by depth (towards -z when it's negative).</summary>
        private static void Disc(Vector3 c, float radius, float depth, int n, Paint paint)
        {
            Vector3 front = new Vector3(0f, 0f, depth);
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * 2f * i / n, b = Mathf.PI * 2f * (i + 1) / n;
                Vector3 p = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius, q = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0f) * radius;
                Quad(c + p, c + q, c + q * 0.8f + front, c + p * 0.8f + front, p + q, paint);
                Tri(c + front, c + p * 0.8f + front, c + q * 0.8f + front, front, paint);
            }
        }

        private static void Strand(Vector3 a, Vector3 b, float r, Paint paint)
        {
            Vector3 x = new Vector3(r, 0f, 0f), z = new Vector3(0f, 0f, r);
            Quad(a - x, a + z, b + z, b - x, new Vector3(-1f, 0f, 1f), paint);
            Quad(a + x, a + z, b + z, b + x, new Vector3(1f, 0f, 1f), paint);
            Quad(a - x, a + x, b + x, b - x, Vector3.back, paint);
        }

        // ---------- triangles ----------

        private static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Paint paint)
        {
            Tri(a, b, c, outward, paint);
            Tri(a, c, d, outward, paint);
        }

        /// <summary>One flat triangle, wound so it is seen from the outward side.</summary>
        private static void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Paint paint)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(n, outward) < 0f) { Vector3 t = b; b = c; c = t; n = -n; }
            n = n / Mathf.Sqrt(n.sqrMagnitude);
            foreach (Vector3 v in new[] { a, b, c })
            {
                Tris.Add(Verts.Count);
                Verts.Add(v);
                Normals.Add(n);
                Uvs.Add(Uv(v, n, paint));
            }
        }

        // The texture is laid on from the front (from the side on side faces), about 9 mm to a pixel, inside its strip.
        private static Vector2 Uv(Vector3 v, Vector3 n, Paint paint)
        {
            float across = Mathf.Abs(n.x) > 0.8f ? v.z : v.x;
            float u = Mathf.Clamp(across / 0.29f + 0.5f, 0f, 1f);
            float px = paint.From + 0.5f + u * (paint.Width - 1f);
            return new Vector2(px / TexSize, Mathf.Clamp(v.y / 0.58f, 0.01f, 0.99f));
        }

        /// <summary>The texture, row by row from the bottom: grained wood, dark wood, bronze and gut.</summary>
        public static Color32[] Pixels()
        {
            var px = new Color32[TexSize * TexSize];
            for (int y = 0; y < TexSize; y++)
                for (int x = 0; x < TexSize; x++)
                {
                    float speck = Hash(x, y);
                    float grain = Hash(x, y / 9) * 0.6f + Hash(x, (y + 4) / 17 + 90) * 0.4f; // long streaks along the grain
                    if (x < Dark.From) px[y * TexSize + x] = Shade(150, 98, 54, 0.74f + 0.34f * grain + 0.06f * speck);
                    else if (x < Bronze.From) px[y * TexSize + x] = Shade(84, 54, 34, 0.76f + 0.32f * grain + 0.06f * speck);
                    else if (x < Gut.From) px[y * TexSize + x] = Shade(186, 134, 62, 0.78f + 0.30f * speck);
                    else px[y * TexSize + x] = Shade(226, 212, 176, 0.92f + 0.08f * speck);
                }
            return px;
        }

        private static Color32 Shade(int r, int g, int b, float k) =>
            new Color32((byte)Mathf.Clamp(r * k, 0f, 255f), (byte)Mathf.Clamp(g * k, 0f, 255f), (byte)Mathf.Clamp(b * k, 0f, 255f), 255);

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }
    }
}
