using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The three healing staffs, drawn from numbers: Eir's root, Eir's sheaf and Eir's ember. In metres; the foot is at
    /// 0,0,0, up is y and the front is +z. Flat-shaded and chunky, each with its own small blocky texture, to sit well
    /// beside the game's own things. Only plain sums here (nothing that needs the game running), so they can be drawn
    /// outside it too, and their icons are drawn from the same shapes.
    /// </summary>
    internal class StaffShape
    {
        public const int TexSize = 64;
        public const float GripY = 0.95f;   // where a hand holds it
        private const int StripWidth = 8;   // eight paints side by side

        public readonly List<Vector3> Verts = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<int> Tris = new List<int>();
        public float Height { get; private set; }

        private struct Paint { public int R, G, B; public float Rough; public bool Glows; }
        private readonly List<Paint> m_paints = new List<Paint>();

        private int Add(int r, int g, int b, float rough, bool glows = false)
        {
            m_paints.Add(new Paint { R = r, G = g, B = b, Rough = rough, Glows = glows });
            return m_paints.Count - 1;
        }

        /// <summary>1 the root, 2 the sheaf, 3 the ember.</summary>
        public static StaffShape Make(int tier)
        {
            var s = new StaffShape();
            if (tier == 1) s.Root();
            else if (tier == 2) s.Sheaf();
            else s.Ember();
            foreach (Vector3 v in s.Verts) s.Height = Mathf.Max(s.Height, v.y);
            return s;
        }

        // ---------- the three ----------

        /// <summary>Three dark roots twisted together, opening at the top into claws round a green bead.</summary>
        private void Root()
        {
            int bark = Add(92, 66, 46, 0.5f), pale = Add(122, 92, 64, 0.45f), iron = Add(104, 104, 108, 0.25f);
            int bead = Add(116, 206, 74, 0.2f, true), cloth = Add(134, 58, 40, 0.3f), bone = Add(222, 210, 180, 0.15f), cord = Add(70, 52, 38, 0.2f);
            for (int r = 0; r < 3; r++)
            {
                float start = r * Mathf.PI * 2f / 3f;
                var pts = new List<Vector3>();
                var rad = new List<float>();
                const int n = 26;
                for (int i = 0; i <= n; i++)
                {
                    float y = 1.16f * i / n;
                    float a = start + y * 5.2f;
                    float off = 0.019f + 0.004f * Mathf.Sin(y * 17f + r * 2f);
                    pts.Add(new Vector3(Mathf.Cos(a) * off, y, Mathf.Sin(a) * off));
                    rad.Add((0.021f + 0.004f * Mathf.Sin(y * 23f + r)) * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(y / 0.25f)));
                }
                float top = start + 1.16f * 5.2f;
                // the claw: out round the bead, in over it, and a tip curling away
                float[] cy = { 1.23f, 1.30f, 1.38f, 1.46f, 1.525f, 1.58f }, co = { 0.050f, 0.082f, 0.094f, 0.078f, 0.050f, 0.062f }, cr = { 0.021f, 0.019f, 0.017f, 0.014f, 0.010f, 0.003f };
                for (int i = 0; i < cy.Length; i++)
                {
                    float a = top + 0.14f * (i + 1);
                    pts.Add(new Vector3(Mathf.Cos(a) * co[i], cy[i], Mathf.Sin(a) * co[i]));
                    rad.Add(cr[i]);
                }
                Tube(pts, rad, 6, r == 1 ? pale : bark);
                // a side shoot on each root
                Vector3 at = pts[8 + r * 5];
                Vector3 outward = new Vector3(at.x, 0f, at.z).normalized;
                Spike(at, at + outward * 0.060f + Vector3.up * 0.050f, 0.010f, 5, r == 1 ? pale : bark);
            }
            Gem(new Vector3(0f, 1.375f, 0f), 0.060f, 0.078f, 7, bead);
            Band(0.34f, 0.036f, 0.049f, 9, iron);
            Band(1.10f, 0.044f, 0.052f, 9, iron);
            Ribbon(new Vector3(0.036f, 1.09f, 0.034f), new Vector3(0.075f, 0.80f, 0.050f), 0.044f, cloth);
            Ribbon(new Vector3(0.020f, 1.09f, 0.044f), new Vector3(0.030f, 0.88f, 0.066f), 0.034f, cloth);
            Charm(new Vector3(-0.046f, 1.09f, 0.022f), 0.13f, cord, bone);
        }

        /// <summary>A straight pale pole with black-metal collars, and a fan of barley tied on in linen with cloudberries.</summary>
        private void Sheaf()
        {
            int wood = Add(196, 156, 104, 0.35f), black = Add(62, 72, 66, 0.3f), straw = Add(214, 176, 92, 0.3f), ear = Add(232, 190, 88, 0.35f);
            int linen = Add(226, 218, 196, 0.15f), berry = Add(240, 138, 44, 0.2f), leaf = Add(92, 128, 60, 0.3f), trim = Add(120, 136, 122, 0.2f);
            Tube(new List<Vector3> { new Vector3(0f, 0.05f, 0f), new Vector3(0f, 0.6f, 0f), new Vector3(0f, 1.24f, 0f) }, new List<float> { 0.021f, 0.024f, 0.022f }, 8, wood);
            Spike(new Vector3(0f, 0.10f, 0f), Vector3.zero, 0.028f, 8, black);
            Band(0.115f, 0.030f, 0.032f, 8, black);
            foreach (float y in new[] { 0.62f, 1.02f })
            {
                Band(y, 0.050f, 0.034f, 8, black);
                Band(y + 0.032f, 0.010f, 0.038f, 8, trim);
                Band(y - 0.032f, 0.010f, 0.038f, 8, trim);
            }
            Vector3 tie = new Vector3(0f, 1.19f, 0f);
            const int stalks = 15;
            for (int i = 0; i < stalks; i++)
            {
                float side = (i - (stalks - 1) * 0.5f) / ((stalks - 1) * 0.5f);
                float z = ((i % 3) - 1) * 0.030f;
                float lean = side * 0.46f;
                float len = 0.30f - 0.050f * Mathf.Abs(side) + (i % 2) * 0.030f;
                Vector3 dir = new Vector3(Mathf.Sin(lean), Mathf.Cos(lean), z * 2.2f).normalized;
                Vector3 from = tie + new Vector3(side * 0.030f, 0f, z * 0.8f), to = from + dir * len;
                Tube(new List<Vector3> { from, to }, new List<float> { 0.0055f, 0.0045f }, 4, straw);
                // the cut ends under the tie, spread the other way
                Tube(new List<Vector3> { from, from + new Vector3(-side * 0.045f + side * 0.075f, -0.095f, z * 0.6f) }, new List<float> { 0.0055f, 0.0055f }, 4, straw);
                Vector3 bow = new Vector3(side * 0.030f, 0f, z * 0.4f);
                Ear(to - dir * 0.01f, to + dir * 0.105f + bow, ear, straw);
            }
            Tube(new List<Vector3> { tie - Vector3.up * 0.032f, tie, tie + Vector3.up * 0.032f }, new List<float> { 0.047f, 0.041f, 0.050f }, 9, linen);
            Ribbon(new Vector3(-0.026f, 1.18f, 0.040f), new Vector3(-0.074f, 0.93f, 0.052f), 0.030f, linen);
            Ribbon(new Vector3(-0.012f, 1.18f, 0.046f), new Vector3(-0.022f, 0.99f, 0.062f), 0.028f, linen);
            Leaf(new Vector3(0.010f, 1.19f, 0.046f), new Vector3(0.090f, 1.215f, 0.056f), 0.038f, leaf);
            Leaf(new Vector3(0.010f, 1.18f, 0.046f), new Vector3(0.070f, 1.120f, 0.060f), 0.034f, leaf);
            Gem(new Vector3(0.012f, 1.205f, 0.062f), 0.021f, 0.021f, 6, berry);
            Gem(new Vector3(0.044f, 1.185f, 0.058f), 0.019f, 0.019f, 6, berry);
            Gem(new Vector3(0.016f, 1.168f, 0.064f), 0.018f, 0.018f, 6, berry);
        }

        /// <summary>A charred pole with fire in its cracks, and a spiked ring of flametal round an ember.</summary>
        private void Ember()
        {
            int char_ = Add(54, 48, 48, 0.5f), ash = Add(92, 84, 80, 0.5f), fire = Add(255, 132, 36, 0.25f, true), metal = Add(150, 74, 52, 0.35f);
            int ember = Add(255, 92, 34, 0.35f, true), bone = Add(206, 196, 172, 0.25f), cord = Add(80, 62, 52, 0.2f), dark = Add(92, 48, 40, 0.3f);
            var pts = new List<Vector3>();
            var rad = new List<float>();
            for (int i = 0; i <= 12; i++)
            {
                pts.Add(PoleAt(1.20f * i / 12f));
                rad.Add(i == 0 ? 0.017f : 0.027f + 0.003f * Mathf.Sin(i * 2.3f));
            }
            Tube(pts, rad, 7, char_);
            Spike(PoleAt(0.42f), PoleAt(0.42f) + new Vector3(-0.058f, 0.052f, 0.010f), 0.014f, 5, ash);
            Spike(PoleAt(0.78f), PoleAt(0.78f) + new Vector3(0.050f, 0.045f, -0.020f), 0.012f, 5, ash);
            // the cracks: thin crooked lines of fire standing just out of the bark
            for (int c = 0; c < 6; c++)
            {
                float a = 1.1f + c * 2.2f, y0 = 0.14f + c * 0.155f;
                var line = new List<Vector3>();
                var thin = new List<float>();
                for (int i = 0; i <= 4; i++)
                {
                    float b = a + (i % 2 == 0 ? -0.16f : 0.16f), y = y0 + i * 0.040f;
                    line.Add(PoleAt(y) + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * 0.0275f);
                    thin.Add(i == 0 || i == 4 ? 0.0015f : 0.0050f);
                }
                Tube(line, thin, 4, fire);
            }
            Vector3 mid = new Vector3(0f, 1.42f, 0f);
            const float ring = 0.128f;
            Band(1.185f, 0.075f, 0.040f, 8, metal);
            Band(1.228f, 0.014f, 0.045f, 8, dark);
            Band(1.142f, 0.014f, 0.045f, 8, dark);
            // runes round the collar
            for (int i = 0; i < 8; i++)
            {
                float a = Mathf.PI * 2f * (i + 0.5f) / 8f, r = 0.0385f;
                Vector3 o = new Vector3(Mathf.Cos(a) * r, 1.185f, Mathf.Sin(a) * r), t = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                Tube(new List<Vector3> { o - Vector3.up * 0.020f, o + Vector3.up * 0.020f }, new List<float> { 0.0032f, 0.0032f }, 4, fire);
                float s = i % 2 == 0 ? 1f : -1f;
                Tube(new List<Vector3> { o + Vector3.up * (0.014f * s), o + t * 0.011f }, new List<float> { 0.0030f, 0.0030f }, 4, fire);
            }
            // two prongs from the collar up to the ring
            for (int s = -1; s <= 1; s += 2)
                Tube(new List<Vector3> { new Vector3(s * 0.018f, 1.21f, 0f), new Vector3(s * 0.050f, 1.265f, 0f), mid + new Vector3(s * 0.082f, -0.098f, 0f) },
                    new List<float> { 0.018f, 0.015f, 0.013f }, 6, metal);
            var loop = new List<Vector3>();
            var thick = new List<float>();
            const int around = 20;
            for (int i = 0; i <= around; i++)
            {
                float a = Mathf.PI * 2f * i / around;
                loop.Add(mid + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * ring);
                thick.Add(0.0155f);
            }
            Tube(loop, thick, 6, metal);
            for (int i = 0; i < 9; i++)
            {
                float a = -Mathf.PI * 0.5f + Mathf.PI * 2f * (i + 0.5f) / 9f;
                if (Mathf.Sin(a) < -0.80f) continue; // none where it joins the staff
                Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Spike(mid + d * ring, mid + d * (ring + (Mathf.Sin(a) > 0.9f ? 0.095f : 0.066f)), 0.0165f, 5, dark);
            }
            Gem(mid, 0.058f, 0.088f, 6, ember);
            // four short claws from the ring hold the ember
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * 0.25f + i * Mathf.PI * 0.5f;
                Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Spike(mid + d * ring, mid + d * 0.046f, 0.010f, 5, metal);
            }
            Charm(mid + new Vector3(-0.112f, -0.062f, 0.012f), 0.15f, cord, bone);
            Charm(mid + new Vector3(0.112f, -0.062f, 0.012f), 0.11f, cord, bone);
        }

        private static Vector3 PoleAt(float y) => new Vector3(0.010f * Mathf.Sin(y * 5.3f), y, 0.008f * Mathf.Sin(y * 7.1f + 1f)) * 1f;

        // ---------- the parts ----------

        /// <summary>A round bar through these points, closed at both ends.</summary>
        private void Tube(List<Vector3> pts, List<float> rad, int sides, int paint)
        {
            int n = pts.Count;
            var rings = new Vector3[n][];
            Vector3 side = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Vector3 along = Unit(pts[Math.Min(n - 1, i + 1)] - pts[Math.Max(0, i - 1)]);
                if (i == 0) side = Mathf.Abs(along.z) < 0.9f ? Vector3.forward : Vector3.right;
                if (n > 2 && Same(pts[0], pts[n - 1]) && (i == 0 || i == n - 1)) along = Unit(pts[1] - pts[n - 2]); // a closed loop
                side = Unit(side - along * Vector3.Dot(side, along)); // carried along, so it doesn't twist
                Vector3 other = Vector3.Cross(along, side);
                rings[i] = new Vector3[sides];
                for (int s = 0; s < sides; s++)
                {
                    float a = Mathf.PI * 2f * s / sides;
                    rings[i][s] = pts[i] + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * rad[i];
                }
            }
            for (int i = 0; i + 1 < n; i++)
                for (int s = 0; s < sides; s++)
                {
                    int t = (s + 1) % sides;
                    Vector3 outward = (rings[i][s] + rings[i][t] + rings[i + 1][s] + rings[i + 1][t]) * 0.25f - (pts[i] + pts[i + 1]) * 0.5f;
                    Tri(rings[i][s], rings[i][t], rings[i + 1][t], outward, paint);
                    Tri(rings[i][s], rings[i + 1][t], rings[i + 1][s], outward, paint);
                }
            if (Same(pts[0], pts[n - 1])) return;
            for (int s = 0; s < sides; s++)
            {
                int t = (s + 1) % sides;
                Tri(pts[0], rings[0][s], rings[0][t], pts[0] - pts[1], paint);
                Tri(pts[n - 1], rings[n - 1][s], rings[n - 1][t], pts[n - 1] - pts[n - 2], paint);
            }
        }

        private void Spike(Vector3 from, Vector3 to, float r, int sides, int paint) =>
            Tube(new List<Vector3> { from, from + (to - from) * 0.4f, to }, new List<float> { r, r * 0.8f, r * 0.08f }, sides, paint);

        /// <summary>A collar round the pole.</summary>
        private void Band(float y, float high, float r, int sides, int paint)
        {
            float h = high * 0.5f, cut = Mathf.Min(0.006f, h * 0.6f);
            Vector3 c = new Vector3(0f, y, 0f), u = Vector3.up;
            Tube(new List<Vector3> { c - u * h, c - u * (h - cut), c + u * (h - cut), c + u * h }, new List<float> { r - cut, r, r, r - cut }, sides, paint);
        }

        /// <summary>A cut stone: pointed at both ends, with a wide waist.</summary>
        private void Gem(Vector3 c, float r, float high, int sides, int paint)
        {
            Vector3 up = new Vector3(0f, high, 0f);
            for (int s = 0; s < sides; s++)
            {
                float a = Mathf.PI * 2f * s / sides, b = Mathf.PI * 2f * (s + 1) / sides, m = (a + b) * 0.5f;
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, q = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * r;
                Vector3 outward = new Vector3(Mathf.Cos(m), 0f, Mathf.Sin(m));
                for (int e = -1; e <= 1; e += 2)
                {
                    Vector3 lift = up * (0.28f * e), shoulder = up * (0.72f * e);
                    Tri(c + p, c + q, c + q + lift, outward, paint);
                    Tri(c + p, c + q + lift, c + p + lift, outward, paint);
                    Tri(c + p + lift, c + q + lift, c + q * 0.62f + shoulder, outward, paint);
                    Tri(c + p + lift, c + q * 0.62f + shoulder, c + p * 0.62f + shoulder, outward, paint);
                    Tri(c + p * 0.62f + shoulder, c + q * 0.62f + shoulder, c + up * e, outward + up * (e / high), paint);
                }
            }
        }

        /// <summary>An ear of barley: a plump spindle with three long hairs.</summary>
        private void Ear(Vector3 from, Vector3 to, int paint, int hair)
        {
            Vector3 along = to - from, dir = Unit(along);
            Tube(new List<Vector3> { from, from + along * 0.25f, from + along * 0.65f, to }, new List<float> { 0.006f, 0.0165f, 0.0140f, 0.003f }, 5, paint);
            Vector3 side = Unit(Vector3.Cross(dir, Vector3.forward));
            for (int i = -1; i <= 1; i++)
                Tube(new List<Vector3> { from + along * 0.7f, to + dir * 0.055f + side * (0.026f * i) }, new List<float> { 0.0028f, 0.0008f }, 3, hair);
        }

        /// <summary>A strip of cloth hanging from one point to another, a little wavy, with a ragged end.</summary>
        private void Ribbon(Vector3 from, Vector3 to, float wide, int paint)
        {
            const int n = 5;
            Vector3 half = new Vector3(wide * 0.5f, 0f, 0f);
            for (int i = 0; i < n; i++)
            {
                Vector3 a = At(i), b = At(i + 1);
                float wa = 0.75f + 0.25f * i / n, wb = 0.75f + 0.25f * (i + 1) / n;
                foreach (Vector3 face in new[] { Vector3.forward, Vector3.back })
                {
                    Vector3 off = face * 0.0015f;
                    if (i == n - 1) // a notch in the end
                    {
                        Tri(a - half * wa + off, a + off, b - half * wb + off, face, paint);
                        Tri(a + half * wa + off, a + off, b + half * wb + off, face, paint);
                        continue;
                    }
                    Tri(a - half * wa + off, a + half * wa + off, b + half * wb + off, face, paint);
                    Tri(a - half * wa + off, b + half * wb + off, b - half * wb + off, face, paint);
                }
            }

            Vector3 At(int i)
            {
                float t = i / (float)n;
                return Vector3.Lerp(from, to, t) + new Vector3(0f, 0f, 0.010f * Mathf.Sin(t * 7f));
            }
        }

        private void Leaf(Vector3 from, Vector3 to, float wide, int paint)
        {
            Vector3 mid = Vector3.Lerp(from, to, 0.45f), across = Unit(Vector3.Cross(to - from, Vector3.forward)) * (wide * 0.5f);
            foreach (Vector3 face in new[] { Vector3.forward, Vector3.back })
            {
                Vector3 off = face * 0.0015f;
                Tri(from + off, mid + across + off, to + off, face, paint);
                Tri(from + off, mid - across + off, to + off, face, paint);
            }
        }

        /// <summary>A bone tooth on a cord.</summary>
        private void Charm(Vector3 at, float cordLength, int cord, int bone)
        {
            Vector3 end = at - Vector3.up * cordLength;
            Tube(new List<Vector3> { at, end }, new List<float> { 0.0035f, 0.0035f }, 4, cord);
            Tube(new List<Vector3> { end + Vector3.up * 0.010f, end - Vector3.up * 0.014f, end + new Vector3(0.007f, -0.042f, 0f), end + new Vector3(0.018f, -0.070f, 0f) },
                new List<float> { 0.008f, 0.0135f, 0.0100f, 0.0015f }, 5, bone);
        }

        // ---------- triangles ----------

        private static bool Same(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-10f;

        private static Vector3 Unit(Vector3 v)
        {
            float m = Mathf.Sqrt(v.sqrMagnitude);
            return m > 1e-6f ? v / m : v;
        }

        /// <summary>One flat triangle, wound so it is seen from the outward side.</summary>
        private void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, int paint)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-16f) return;
            if (Vector3.Dot(n, outward) < 0f) { Vector3 t = b; b = c; c = t; n = -n; }
            n = n / Mathf.Sqrt(n.sqrMagnitude);
            Add(a, n, paint);
            Add(b, n, paint);
            Add(c, n, paint);
        }

        // about 25 mm to a pixel up the staff, and a few pixels round it, inside the paint's strip
        private void Add(Vector3 v, Vector3 n, int paint)
        {
            float across = Mathf.Abs(n.x) > 0.7f ? v.z : v.x;
            float u = Mathf.Repeat(across * 40f + 0.5f, 1f);
            Tris.Add(Verts.Count);
            Verts.Add(v);
            Normals.Add(n);
            Uvs.Add(new Vector2((paint * StripWidth + 0.5f + u * (StripWidth - 1f)) / TexSize, Mathf.Clamp(v.y / 1.62f, 0.01f, 0.99f)));
        }

        /// <summary>The texture, row by row from the bottom: a strip for each paint.</summary>
        public Color32[] Pixels() => Paints(false);

        /// <summary>What shines by itself: the same, black where nothing glows.</summary>
        public Color32[] Glow() => Paints(true);

        private Color32[] Paints(bool glow)
        {
            var px = new Color32[TexSize * TexSize];
            for (int y = 0; y < TexSize; y++)
                for (int x = 0; x < TexSize; x++)
                {
                    int i = x / StripWidth;
                    Color32 c = new Color32(0, 0, 0, 255);
                    if (i < m_paints.Count && (!glow || m_paints[i].Glows))
                    {
                        Paint p = m_paints[i];
                        float k = 1f - p.Rough * 0.5f + p.Rough * (0.7f * Hash(x, y / 3 + i * 31) + 0.3f * Hash(x, y));
                        if (glow) k *= 0.6f;
                        c = new Color32((byte)Mathf.Clamp(p.R * k, 0f, 255f), (byte)Mathf.Clamp(p.G * k, 0f, 255f), (byte)Mathf.Clamp(p.B * k, 0f, 255f), 255);
                    }
                    px[y * TexSize + x] = c;
                }
            return px;
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        // ---------- the picture ----------

        /// <summary>
        /// The staff drawn slantwise on a clear ground, row by row from the bottom: from fromY up to its top, corner to
        /// corner. Drawn here rather than by the game's camera, so a server without a screen has it too.
        /// </summary>
        public Color32[] Picture(int size, float fromY)
        {
            const int fine = 3; // drawn three times as large, then smoothed
            int big = size * fine;
            var depth = new float[big * big];
            var col = new Vector3[big * big];
            for (int i = 0; i < depth.Length; i++) depth[i] = float.MinValue;
            Color32[] paint = Pixels(), glow = Glow();
            float turn = 0.45f, ct = Mathf.Cos(turn), st = Mathf.Sin(turn), half = Mathf.Sqrt(0.5f);
            float scale = big * 1.16f / (Height - fromY);
            float midY = (Height + fromY) * 0.5f;
            Vector3 light = Unit(new Vector3(-0.35f, 0.75f, 0.75f));
            for (int t = 0; t < Tris.Count; t += 3)
            {
                var p = new Vector3[3];
                for (int k = 0; k < 3; k++)
                {
                    Vector3 v = Verts[t + k];
                    float x = v.x * ct + v.z * st, z = v.z * ct - v.x * st, y = v.y - midY;
                    p[k] = new Vector3((x * half + y * half) * scale + big * 0.5f, (y * half - x * half) * scale + big * 0.5f, z);
                }
                Vector3 n = Normals[t];
                float nx = n.x * ct + n.z * st, nz = n.z * ct - n.x * st;
                if (nz <= 0f) continue; // turned away
                float lit = 0.50f + 0.72f * Mathf.Max(0f, nx * light.x + n.y * light.y + nz * light.z);
                float area = (p[1].x - p[0].x) * (p[2].y - p[0].y) - (p[2].x - p[0].x) * (p[1].y - p[0].y);
                if (Mathf.Abs(area) < 1e-6f) continue;
                int x0 = Mathf.Max(0, (int)Mathf.Min(p[0].x, Mathf.Min(p[1].x, p[2].x))), x1 = Mathf.Min(big - 1, (int)Mathf.Max(p[0].x, Mathf.Max(p[1].x, p[2].x)) + 1);
                int y0 = Mathf.Max(0, (int)Mathf.Min(p[0].y, Mathf.Min(p[1].y, p[2].y))), y1 = Mathf.Min(big - 1, (int)Mathf.Max(p[0].y, Mathf.Max(p[1].y, p[2].y)) + 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float b = ((px - p[0].x) * (p[2].y - p[0].y) - (p[2].x - p[0].x) * (py - p[0].y)) / area;
                        float c = ((p[1].x - p[0].x) * (py - p[0].y) - (px - p[0].x) * (p[1].y - p[0].y)) / area;
                        float a = 1f - b - c;
                        if (a < 0f || b < 0f || c < 0f) continue;
                        float z = p[0].z * a + p[1].z * b + p[2].z * c;
                        int at = y * big + x;
                        if (z <= depth[at]) continue;
                        depth[at] = z;
                        Vector2 uv = Uvs[t] * a + Uvs[t + 1] * b + Uvs[t + 2] * c;
                        int tx = Mathf.Clamp((int)(uv.x * TexSize), 0, TexSize - 1), ty = Mathf.Clamp((int)(uv.y * TexSize), 0, TexSize - 1);
                        Color32 q = paint[ty * TexSize + tx], g = glow[ty * TexSize + tx];
                        col[at] = new Vector3(q.r * lit + g.r * 0.45f, q.g * lit + g.g * 0.45f, q.b * lit + g.b * 0.45f);
                    }
            }
            var px2 = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector3 sum = Vector3.zero;
                    int hit = 0;
                    for (int j = 0; j < fine; j++)
                        for (int i = 0; i < fine; i++)
                        {
                            int at = (y * fine + j) * big + x * fine + i;
                            if (depth[at] == float.MinValue) continue;
                            sum += col[at];
                            hit++;
                        }
                    if (hit == 0) continue;
                    sum /= hit;
                    px2[y * size + x] = new Color32((byte)Mathf.Clamp(sum.x, 0f, 255f), (byte)Mathf.Clamp(sum.y, 0f, 255f), (byte)Mathf.Clamp(sum.z, 0f, 255f),
                        (byte)(255 * hit / (fine * fine)));
                }
            return px2;
        }
    }
}
