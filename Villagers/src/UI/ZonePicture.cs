using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The picture under the Zones map: the place seen straight from above, sharp enough to draw a building on. The
    /// game's own map has one pixel for every 12 m, so it only gives the ground its colour here. Near you, where the
    /// world is loaded, the ground's shape, paths, paving and tilled soil come from the terrain itself, then the trees and
    /// every built piece at its real size and angle: floors, then roofs half see-through, then walls.
    /// </summary>
    internal static class ZonePicture
    {
        private const int Size = 540; // the Zones map's own size
        private const float KeepSeconds = 10f;

        private static Texture2D s_tex;
        private static Vector3 s_at;
        private static float s_view, s_made = -100f;
        private static bool s_shaded;

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld() { s_made = -100f; }

        private struct Shape
        {
            public float[] X, Y;   // outline, in pixels
            public int N;
            public int Layer;      // 0 floors, 1 roofs, 2 the rest
            public float Top;
            public Color C;
        }

        private static readonly Color Dirt = new Color(0.44f, 0.35f, 0.25f), Paved = new Color(0.60f, 0.60f, 0.62f),
            Tilled = new Color(0.33f, 0.22f, 0.13f), Water = new Color(0.20f, 0.36f, 0.52f), Leaves = new Color(0.12f, 0.27f, 0.10f);

        /// <summary>
        /// The ground round a point, view metres each way. Null when the game's map isn't made yet or can't be read.
        /// </summary>
        public static Texture2D For(Minimap mm, Vector3 center, float view)
        {
            bool shaded = VillagerConfig.ZoneMapShaded.Value;
            if (s_tex != null && Time.unscaledTime - s_made < KeepSeconds && s_shaded == shaded
                && Mathf.Abs(s_view - view) < 0.01f && Geo.FlatLen(s_at - center) < 0.01f) return s_tex;
            if (mm.m_mapTexture == null || !mm.m_mapTexture.isReadable)
            {
                VLog.Once("zones-patch-unreadable", "The game's map can't be read; the zones map uses the big map's picture");
                return null;
            }
            var px = new Color[Size * Size];
            if (!Ground(mm, center, view, shaded, px))
            {
                VLog.Once("zones-patch-black", "The game's map isn't drawn yet; the zones map uses the big map's picture");
                return null;
            }
            // the ground alone is still a map, so a piece that can't be read doesn't lose it
            try { Trees(center, view, px); Pieces(center, view, px); }
            catch (System.Exception e) { VLog.Once("zones-pieces", "Couldn't draw the buildings on the zones map: " + e.Message); }
            if (s_tex == null) s_tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "VLG_zones", wrapMode = TextureWrapMode.Clamp };
            s_tex.SetPixels(px);
            s_tex.Apply();
            s_at = center;
            s_view = view;
            s_shaded = shaded;
            s_made = Time.unscaledTime;
            return s_tex;
        }

        /// <summary>The ground's colours, worked out about every metre and smoothed between. False when the map is still black.</summary>
        private static bool Ground(Minimap mm, Vector3 center, float view, bool shaded, Color[] px)
        {
            Texture2D colours = mm.m_mapTexture;
            Texture2D heights = mm.m_heightTexture != null && mm.m_heightTexture.isReadable ? mm.m_heightTexture : null;
            Texture2D forest = mm.m_forestMaskTexture != null && mm.m_forestMaskTexture.isReadable ? mm.m_forestMaskTexture : null;
            float span = mm.m_textureSize * mm.m_pixelSize;
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
            int n = Mathf.Clamp(Mathf.CeilToInt(2f * view), 32, 256); // squares across
            float step = 2f * view / n;
            int w = n + 3; // a point past each side, for the slopes
            var h = new float[w * w];
            var known = new bool[w * w];
            var paint = new Color[w * w];
            Heightmap hm = null;
            for (int y = 0; y < w; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    var at = new Vector3(center.x - view + (x - 1) * step, center.y, center.z - view + (y - 1) * step);
                    if (hm == null || !hm.IsPointInside(at)) hm = Heightmap.FindHeightmap(at);
                    if (hm != null && hm.GetWorldHeight(at, out float real))
                    {
                        h[i] = real;
                        known[i] = true;
                        // the paint of a point is kept half a metre before it
                        hm.WorldToVertexMask(at - new Vector3(0.5f, 0f, 0.5f), out int vx, out int vy);
                        paint[i] = hm.GetPaintMask(vx, vy);
                    }
                    else h[i] = heights != null ? heights.GetPixelBilinear(at.x / span + 0.5f, at.z / span + 0.5f).r : water + 1f;
                }

            var c = new Color[w * w];
            float sum = 0f;
            for (int y = 1; y < w - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int i = y * w + x;
                    float u = (center.x - view + (x - 1) * step) / span + 0.5f, v = (center.z - view + (y - 1) * step) / span + 0.5f;
                    Color g = colours.GetPixelBilinear(u, v);
                    sum += g.r + g.g + g.b;
                    if (known[i])
                    {
                        Color p = paint[i];
                        g = Color.Lerp(g, Dirt, 0.85f * Mathf.Clamp01(p.r));
                        g = Color.Lerp(g, Tilled, 0.85f * Mathf.Clamp01(p.g));
                        g = Color.Lerp(g, Paved, 0.90f * Mathf.Clamp01(p.b));
                    }
                    if (shaded)
                    {
                        if (h[i] < water) g = Color.Lerp(g, Water, 0.55f + 0.4f * Mathf.Clamp01((water - h[i]) / 6f));
                        else
                        {
                            float light = 1f + Mathf.Clamp((h[i + 1] - h[i - 1] - h[i + w] + h[i - w]) / (2f * step) * 0.6f, -0.35f, 0.35f); // lit from the north-west
                            g = new Color(g.r * light, g.g * light, g.b * light);
                            // where the world is loaded its real trees are drawn instead
                            if (!known[i] && forest != null && forest.GetPixelBilinear(u, v).r > 0.5f) g = Color.Lerp(g, Leaves, 0.35f);
                        }
                    }
                    c[i] = g;
                }
            if (sum <= 0.001f) return false;

            for (int y = 0; y < Size; y++)
            {
                float fy = (y + 0.5f) * n / Size;
                int gy = Mathf.Min(n - 1, (int)fy);
                for (int x = 0; x < Size; x++)
                {
                    float fx = (x + 0.5f) * n / Size;
                    int gx = Mathf.Min(n - 1, (int)fx);
                    int i = (gy + 1) * w + gx + 1;
                    Color g = Color.Lerp(Color.Lerp(c[i], c[i + 1], fx - gx), Color.Lerp(c[i + w], c[i + w + 1], fx - gx), fy - gy);
                    g.a = 1f;
                    px[y * Size + x] = g;
                }
            }
            return true;
        }

        private static void Trees(Vector3 center, float view, Color[] px)
        {
            float scale = Size / (2f * view);
            foreach (TreeBase t in Object.FindObjectsByType<TreeBase>(FindObjectsSortMode.None))
            {
                Vector3 d = t.transform.position - center;
                if (Mathf.Abs(d.x) > view + 2f || Mathf.Abs(d.z) > view + 2f) continue;
                float cx = (d.x + view) * scale, cy = (d.z + view) * scale, r = Mathf.Max(1.5f, 1.3f * scale);
                int x1 = Mathf.Min(Size - 1, (int)(cx + r)), y1 = Mathf.Min(Size - 1, (int)(cy + r));
                for (int y = Mathf.Max(0, (int)(cy - r)); y <= y1; y++)
                    for (int x = Mathf.Max(0, (int)(cx - r)); x <= x1; x++)
                    {
                        float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                        if (dx * dx + dy * dy <= r * r) Mix(px, y * Size + x, Leaves, 0.6f);
                    }
            }
        }

        private static void Pieces(Vector3 center, float view, Color[] px)
        {
            float scale = Size / (2f * view);
            var near = new List<Piece>();
            Piece.GetAllPiecesInRadius(center, view * 1.45f + 8f, near); // the square's corners too
            var shapes = new List<Shape>();
            var cols = new List<Collider>();
            float[] x = new float[8], y = new float[8], hx = new float[18], hy = new float[18];
            foreach (Piece p in near)
            {
                if (p == null) continue;
                WearNTear wear = p.GetComponent<WearNTear>();
                Color colour = Colour(p, wear);
                bool roof = p.name.IndexOf("roof", System.StringComparison.OrdinalIgnoreCase) >= 0;
                cols.Clear();
                p.GetComponentsInChildren(false, cols);
                foreach (Collider c in cols)
                {
                    if (c == null || c.isTrigger || !c.enabled) continue;
                    Bounds b;
                    Transform at = null; // the box's own axes; none for one that lies along the world's
                    if (c is BoxCollider box) { b = new Bounds(box.center, box.size); at = c.transform; }
                    else if (c is MeshCollider mesh && mesh.sharedMesh != null) { b = mesh.sharedMesh.bounds; at = c.transform; }
                    else b = c.bounds;
                    float lo = float.MaxValue, hi = float.MinValue;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 q = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                        if (at != null) q = at.TransformPoint(q);
                        x[i] = (q.x - center.x + view) * scale;
                        y[i] = (q.z - center.z + view) * scale;
                        lo = Mathf.Min(lo, q.y);
                        hi = Mathf.Max(hi, q.y);
                    }
                    int n = PlanRules.Hull(x, y, 8, hx, hy);
                    if (n < 3) continue;
                    var s = new Shape { X = new float[n], Y = new float[n], N = n, Top = hi, C = colour };
                    System.Array.Copy(hx, s.X, n);
                    System.Array.Copy(hy, s.Y, n);
                    bool flat = hi - lo < 0.6f && wear != null;
                    s.Layer = roof ? 1 : flat ? 0 : 2;
                    if (s.Layer == 0) s.C = Color.Lerp(colour, Color.white, 0.15f);
                    else if (s.Layer == 2) s.C = Color.Lerp(colour, Color.black, 0.35f); // walls stand out from floors
                    shapes.Add(s);
                }
            }
            shapes.Sort((a, b) => a.Layer != b.Layer ? a.Layer.CompareTo(b.Layer) : a.Top.CompareTo(b.Top));
            float edge = scale >= 6f ? 1f : 0f; // a dark rim round each piece, once there's room for one
            foreach (Shape s in shapes)
            {
                Color rim = Color.Lerp(s.C, Color.black, 0.45f);
                float a = s.Layer == 1 ? 0.5f : 1f;
                Color fill = s.C;
                PlanRules.Fill(s.X, s.Y, s.N, Size, 0.5f, edge, (i, onEdge) => Mix(px, i, onEdge ? rim : fill, a));
            }
        }

        private static Color Colour(Piece p, WearNTear wear)
        {
            if (wear == null) return new Color(0.55f, 0.48f, 0.38f);
            if (p.name.IndexOf("darkwood", System.StringComparison.OrdinalIgnoreCase) >= 0) return new Color(0.36f, 0.27f, 0.21f);
            switch (wear.m_materialType)
            {
                case WearNTear.MaterialType.Wood: return new Color(0.70f, 0.50f, 0.30f);
                case WearNTear.MaterialType.HardWood: return new Color(0.54f, 0.36f, 0.20f);
                case WearNTear.MaterialType.Stone: return new Color(0.66f, 0.66f, 0.68f);
                case WearNTear.MaterialType.Marble: return new Color(0.42f, 0.43f, 0.48f);
                case WearNTear.MaterialType.Iron: return new Color(0.42f, 0.45f, 0.50f);
                case WearNTear.MaterialType.Ashstone: return new Color(0.46f, 0.38f, 0.36f);
                default: return new Color(0.58f, 0.50f, 0.40f);
            }
        }

        private static void Mix(Color[] px, int i, Color c, float a)
        {
            Color g = px[i];
            px[i] = new Color(g.r + (c.r - g.r) * a, g.g + (c.g - g.g) * a, g.b + (c.b - g.b) * a, 1f);
        }
    }
}
