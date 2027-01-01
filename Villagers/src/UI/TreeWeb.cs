using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// The web of the Tree tab: the tiers as bands, a circle for each choice and the links between them. The wheel zooms
    /// around the mouse, dragging moves it. It keeps where you were for as long as the window is open.
    /// </summary>
    internal class TreeWeb
    {
        private const float StripH = 24f, MinX = -72f, MaxX = 1366f, MinY = -490f, MaxY = 506f, Closest = 1.3f, LabelsFrom = 0.7f;
        private const int Lanes = 12;

        private static readonly Color Dark = new Color(0.075f, 0.06f, 0.05f, 1f), DimRing = new Color(0.40f, 0.33f, 0.26f, 1f), PaleRing = new Color(1f, 0.84f, 0.60f, 1f);

        // what it shows
        private HashSet<string> m_owned = new HashSet<string>();
        private int m_tier, m_left;
        private string m_pick, m_shown = "";
        public Action<string> OnPick;

        // where it's looked at from: pixels a unit, and where the web's top left corner is
        private float m_scale;
        private Vector2 m_at;
        private string m_centre;

        // what's on screen
        private RectTransform m_view, m_web;
        private WebGraphic m_lines;
        private readonly List<Spot> m_spots = new List<Spot>();
        private readonly List<Text> m_tiers = new List<Text>();
        private float m_w, m_h;
        private bool m_dragged;

        private class Spot { public TreeChoice C; public GameObject Hit; public Image Icon; public Text Name; public HoverHint Hint; }

        /// <summary>What to show from now on.</summary>
        public void Look(HashSet<string> owned, int tier, int left, string pick)
        {
            m_owned = owned;
            m_tier = tier;
            m_left = left;
            m_pick = pick;
        }

        /// <summary>Close to this choice, in the middle, the next time it's drawn.</summary>
        public void Centre(string id) => m_centre = id;

        // ---------- its state ----------

        internal static Sprite IconOf(TreeChoice c)
        {
            if (c.Icon.Length > 0) return VillagerIcons.Find(c.Icon);
            if (c.Kind == TreeKind.Building && Enum.TryParse(c.Roles[0], out RoleSign.Role r)) return VillagerIcons.Building(r);
            return c.Jobs.Length > 0 && Enum.TryParse(c.Jobs[0], out Villager.JobType j) ? VillagerIcons.Job(j) : null;
        }

        internal static string Price(TreeChoice c) => $"{c.Price} point{(c.Price == 1 ? "" : "s")}";

        private bool Yours(TreeChoice c) => m_owned.Contains(c.Id);
        private bool Ready(TreeChoice c) => TreeRules.Open(c, m_owned, m_tier) && c.Price <= m_left;

        /// <summary>What the links to a choice come from.</summary>
        private IEnumerable<string> From(TreeChoice c)
        {
            if (c.Id == TreeRules.House) return new string[0];
            if (c.Small && c.Id != m_pick && m_pick != null && c.LinkFrom != m_pick && c.All.Concat(c.OneOf).Contains(m_pick)) return new[] { c.LinkFrom, m_pick };
            if (c.Small && c.Id != m_pick) return new[] { c.LinkFrom };
            string[] all = c.All.Concat(c.OneOf).ToArray();
            return all.Length > 0 ? all : new[] { TreeRules.House };
        }

        // ---------- making it ----------

        public Action Build(Transform t, float w, float h)
        {
            m_w = w;
            m_h = h - StripH;
            m_shown = "";
            m_spots.Clear();
            m_tiers.Clear();

            Image back = KitLook.Box(t, "web", new Color(0f, 0f, 0f, 0f), true);
            m_view = UiKit.Place(back.gameObject, 0f, StripH, w, m_h);
            back.gameObject.AddComponent<RectMask2D>();
            back.gameObject.AddComponent<Mover>().Web = this;
            UiKit.Click(back.gameObject, _ => Pick(null));
            m_web = (RectTransform)UiKit.Group(m_view, 0f, 0f, 10f, 10f);
            var lines = new GameObject("lines", typeof(RectTransform), typeof(CanvasRenderer));
            lines.transform.SetParent(m_web, false);
            m_lines = lines.AddComponent<WebGraphic>();
            m_lines.raycastTarget = false;
            m_lines.Draw = Draw;

            foreach (TreeChoice x in TreeChoices.All)
            {
                TreeChoice c = x;
                Image hit = KitLook.Box(m_web, c.Id, new Color(0f, 0f, 0f, 0f), true);
                UiKit.Click(hit.gameObject, _ => Pick(c.Id));
                Image icon = UiKit.Icon(hit.transform, IconOf(c), 0f, 0f, 10f);
                icon.raycastTarget = false;
                m_spots.Add(new Spot { C = c, Hit = hit.gameObject, Icon = icon, Hint = UiKit.Hint(hit, $"{c.Name}, {KindName(c).ToLowerInvariant()}, {Price(c)}") });
            }
            foreach (Spot s in m_spots) // over every circle
            {
                s.Name = KitLook.Words(m_web, 13, KitLook.Ink, TextAnchor.MiddleCenter);
                s.Name.horizontalOverflow = HorizontalWrapMode.Overflow;
                s.Name.verticalOverflow = VerticalWrapMode.Overflow;
                s.Name.text = s.C.Name;
            }

            Image strip = KitLook.Box(t, "tiers", new Color(0f, 0f, 0f, 0.55f), true);
            UiKit.Place(strip.gameObject, 0f, 0f, w, StripH);
            strip.gameObject.AddComponent<RectMask2D>();
            for (int i = 0; i <= TreeRules.Top; i++)
            {
                Text n = KitLook.Words(strip.transform, 13, KitLook.Ink, TextAnchor.MiddleCenter);
                n.horizontalOverflow = HorizontalWrapMode.Overflow;
                n.text = Tiers.Name(i);
                m_tiers.Add(n);
            }
            if (m_scale <= 0f) { m_scale = Whole; m_at = Vector2.zero; }
            return Show;
        }

        internal static string KindName(TreeChoice c) => c.Kind == TreeKind.Building ? "Building" : c.Kind == TreeKind.Job ? "Job" : "Feature";

        private void Pick(string id)
        {
            if (m_dragged) return; // the end of a drag, not a click
            OnPick?.Invoke(id);
            KitWindows.Changed();
        }

        /// <summary>Every time the window describes itself: only what changed is drawn again.</summary>
        private void Show()
        {
            if (m_centre != null)
            {
                TreeChoice c = TreeRules.Find(m_centre);
                m_centre = null;
                if (c != null)
                {
                    m_scale = Mathf.Max(m_scale, 0.85f);
                    m_at = new Vector2(m_w / 2f, m_h / 2f) - new Vector2(c.X - MinX, c.Y - MinY) * m_scale;
                    m_shown = "";
                }
            }
            string now = $"{m_tier} {m_left} {m_pick} {string.Join(",", m_owned.OrderBy(x => x, StringComparer.Ordinal).ToArray())}";
            if (now == m_shown) return;
            m_shown = now;
            Lay();
        }

        // ---------- placing it ----------

        private float Whole => Mathf.Min(m_w / (MaxX - MinX), m_h / (MaxY - MinY));

        private Vector2 On(float x, float y) => new Vector2(x - MinX, y - MinY) * m_scale;

        private void Lay()
        {
            float w = (MaxX - MinX) * m_scale, h = (MaxY - MinY) * m_scale;
            UiKit.Place(m_lines.gameObject, 0f, 0f, w, h);
            m_lines.SetVerticesDirty();
            bool near = m_scale >= LabelsFrom;
            int size = Mathf.RoundToInt(Mathf.Lerp(13f, 17f, Mathf.InverseLerp(Whole, Closest, m_scale)));
            foreach (Spot s in m_spots)
            {
                TreeChoice c = s.C;
                float r = c.R * m_scale, hit = Mathf.Max(r, 10f), pic = c.Small ? r * 1.35f : r * 1.2f;
                Vector2 at = On(c.X, c.Y);
                bool dim = !Yours(c) && !Ready(c);
                UiKit.Place(s.Hit, at.x - hit, at.y - hit, 2f * hit, 2f * hit);
                UiKit.Place(s.Icon.gameObject, hit - pic / 2f, hit - pic / 2f, pic, pic);
                KitLook.SetIcon(s.Icon, s.Icon.sprite, dim);
                KitLook.Show(s.Icon, s.Icon.sprite != null && (!c.Small || near));
                KitLook.Show(s.Name, !c.Small || near);
                s.Name.fontSize = c.Small ? size - 2 : size;
                s.Name.color = dim ? KitLook.Soft : KitLook.Ink;
                const float lh = 20f, lw = 160f;
                if (c.Small && c.Side == "right") Name(s.Name, TextAnchor.MiddleLeft, at.x + r + 5f, at.y - lh / 2f, lw, lh);
                else if (c.Small && c.Side == "left") Name(s.Name, TextAnchor.MiddleRight, at.x - r - 5f - lw, at.y - lh / 2f, lw, lh);
                else if (c.Small && c.Side == "above") Name(s.Name, TextAnchor.MiddleCenter, at.x - lw / 2f, at.y - r - lh, lw, lh);
                else Name(s.Name, TextAnchor.MiddleCenter, at.x - lw / 2f, c.Small ? at.y + r : at.y + r * 0.9f - lh / 2f, lw, lh);
            }
            for (int i = 0; i < m_tiers.Count; i++) m_tiers[i].color = i <= m_tier ? KitLook.Title : KitLook.Off;
            Move(m_at);
        }

        private static void Name(Text t, TextAnchor a, float x, float y, float w, float h)
        {
            t.alignment = a;
            UiKit.Place(t.gameObject, x, y, w, h);
        }

        /// <summary>Never past its edges, in the middle when there's room.</summary>
        private void Move(Vector2 to)
        {
            float w = (MaxX - MinX) * m_scale, h = (MaxY - MinY) * m_scale;
            m_at = new Vector2(w <= m_w ? (m_w - w) / 2f : Mathf.Clamp(to.x, m_w - w, 0f), h <= m_h ? (m_h - h) / 2f : Mathf.Clamp(to.y, m_h - h, 0f));
            UiKit.Place(m_web.gameObject, m_at.x, m_at.y, w, h);
            for (int i = 0; i < m_tiers.Count; i++)
            {
                float d = ((i == 0 ? 0f : TreeRules.BandFrom(i)) + TreeRules.BandFrom(i + 1)) / 2f;
                UiKit.Place(m_tiers[i].gameObject, m_at.x + On(TreeRules.X(-1f, d), 0f).x - 60f, 0f, 120f, StripH);
            }
        }

        private void Zoom(float by, PointerEventData e)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(m_view, e.position, e.enterEventCamera, out Vector2 p)) return;
            var mouse = new Vector2(p.x, -p.y); // from the top left, down
            float to = Mathf.Clamp(m_scale * Mathf.Pow(1.15f, Mathf.Clamp(by, -3f, 3f)), Whole, Closest);
            if (Mathf.Abs(to - m_scale) < 0.0001f) return;
            m_at = mouse - (mouse - m_at) * (to / m_scale);
            m_scale = to;
            Lay();
        }

        /// <summary>Takes the wheel and the drag, which would otherwise scroll the column or move the window.</summary>
        private class Mover : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
        {
            public TreeWeb Web;
            private Canvas m_canvas;

            public void OnBeginDrag(PointerEventData e) => Web.m_dragged = true;
            public void OnDrag(PointerEventData e)
            {
                if (!m_canvas) m_canvas = GetComponentInParent<Canvas>();
                float f = m_canvas ? Mathf.Max(0.01f, m_canvas.scaleFactor) : 1f;
                Web.Move(Web.m_at + new Vector2(e.delta.x, -e.delta.y) / f);
            }
            public void OnEndDrag(PointerEventData e) => StartCoroutine(Ended());
            public void OnScroll(PointerEventData e) => Web.Zoom(e.scrollDelta.y, e);
            private void OnDisable() { if (Web != null) Web.m_dragged = false; }

            private System.Collections.IEnumerator Ended() { yield return null; Web.m_dragged = false; } // after the click the drag may end with
        }

        // ---------- drawing it ----------

        private static readonly List<Vector2> s_line = new List<Vector2>();

        private Vector2 At(float v, float d) => On(TreeRules.X(v, d), TreeRules.Y(v, d));

        /// <summary>Where a band ends at v: between two threads it hangs back a little toward the House.</summary>
        private Vector2 Edge(float v, float d)
        {
            float lane = (v + 1f) / 2f * Lanes, in1 = lane - Mathf.Floor(lane), sag = Mathf.Min(20f, TreeRules.HalfAt(d) / 16f) * 4f * in1 * (1f - in1);
            return On(TreeRules.X(v, d) - sag * TreeRules.Stretch, TreeRules.Y(v, d));
        }

        private void Draw(Pen pen)
        {
            const float start = -20f;
            const int per = 9; // steps between two threads
            int top = TreeRules.Top;
            for (int i = top; i >= 0; i--) // the later ones first: each edge lies over the next band
            {
                float a = i == 0 ? start : TreeRules.BandFrom(i), b = TreeRules.BandFrom(i + 1);
                Color c = i <= m_tier ? new Color(0.27f + 0.022f * i, 0.175f + 0.016f * i, 0.125f + 0.013f * i) : new Color(0.145f + 0.008f * (i % 2), 0.095f + 0.006f * (i % 2), 0.065f + 0.005f * (i % 2));
                int along = i == 0 ? 16 : 5;
                for (int k = 0; k < Lanes * per; k++)
                {
                    float v0 = -1f + 2f * k / (Lanes * per), v1 = -1f + 2f * (k + 1) / (Lanes * per);
                    for (int s = 0; s < along; s++)
                    {
                        float d0 = Mathf.Lerp(a, b, (float)s / along), d1 = Mathf.Lerp(a, b, (float)(s + 1) / along);
                        pen.Quad(s == 0 && i > 0 ? Edge(v0, d0) : At(v0, d0), s == along - 1 ? Edge(v0, d1) : At(v0, d1), s == along - 1 ? Edge(v1, d1) : At(v1, d1), s == 0 && i > 0 ? Edge(v1, d0) : At(v1, d0), c);
                    }
                }
            }
            // the threads and the edges
            Color lit = new Color(KitLook.Title.r, KitLook.Title.g, KitLook.Title.b, 0.75f), dark = new Color(0.45f, 0.35f, 0.26f, 0.55f);
            for (int k = 0; k <= Lanes; k++)
            {
                float v = -1f + 2f * k / Lanes;
                bool rim = k == 0 || k == Lanes;
                float reach = TreeRules.BandFrom(m_tier + 1);
                Along(pen, v, start, reach, rim ? 1.4f : 1f, rim ? lit : new Color(0.75f, 0.58f, 0.40f, 0.16f));
                if (reach < TreeRules.Right) Along(pen, v, reach, TreeRules.Right, 1f, rim ? dark : new Color(0.45f, 0.35f, 0.26f, 0.25f));
            }
            for (int i = 1; i <= top + 1; i++)
            {
                s_line.Clear();
                for (int k = 0; k <= Lanes * per; k++) s_line.Add(Edge(-1f + 2f * k / (Lanes * per), TreeRules.BandFrom(i)));
                pen.Line(s_line, i <= m_tier + 1 ? 1.4f : 1f, i <= m_tier + 1 ? lit : dark);
            }
            // the links: the plain ones, then yours, then the picked one's
            for (int pass = 0; pass < 3; pass++)
                foreach (TreeChoice c in TreeChoices.All)
                    foreach (string from in From(c))
                    {
                        TreeChoice f = TreeRules.Find(from);
                        if (f == null) continue;
                        bool picked = m_pick != null && (c.Id == m_pick || f.Id == m_pick), both = Yours(c) && Yours(f);
                        if (pass != (picked ? 2 : both ? 1 : 0)) continue;
                        s_line.Clear();
                        for (int k = 0; k <= 14; k++) s_line.Add(At(Mathf.Lerp(f.V, c.V, k / 14f), Mathf.Lerp(f.D, c.D, k / 14f)));
                        pen.Line(s_line, picked ? 2.6f : both ? 2f : 1.3f, picked ? (c.Id == m_pick ? KitLook.Needs : KitLook.Ink) : both ? KitLook.Title : new Color(0.72f, 0.62f, 0.52f, 0.5f));
                    }
            foreach (TreeChoice c in TreeChoices.All)
            {
                Vector2 at = On(c.X, c.Y);
                float r = c.R * m_scale;
                Circle(pen, at, r, Yours(c), Ready(c));
                if (c.Id == m_pick) pen.Ring(at, r + 4f, 2.2f, KitLook.Needs);
            }
        }

        private void Along(Pen pen, float v, float from, float to, float w, Color c)
        {
            s_line.Clear();
            int n = Mathf.Max(2, Mathf.CeilToInt((to - from) / 35f));
            for (int i = 0; i <= n; i++) s_line.Add(At(v, Mathf.Lerp(from, to, (float)i / n)));
            pen.Line(s_line, w, c);
        }

        /// <summary>One circle as the web has them: yours, one you can unlock, or a closed one.</summary>
        private static void Circle(Pen pen, Vector2 at, float r, bool yours, bool ready)
        {
            pen.Disc(at, r, yours ? new Color(KitLook.Picked.r, KitLook.Picked.g, KitLook.Picked.b, 1f) : Dark);
            pen.Ring(at, r - 0.5f, yours || ready ? 2f : 1.4f, yours ? PaleRing : ready ? KitLook.Ink : DimRing);
        }

        /// <summary>The same three circles with their words, for the window's right side.</summary>
        internal static void Legend(Parts b)
        {
            string[] names = { "Yours", "Can unlock", "Closed" };
            b.Own("tree-legend", 64f, (t, w) =>
            {
                var go = new GameObject("circles", typeof(RectTransform), typeof(CanvasRenderer));
                go.transform.SetParent(t, false);
                WebGraphic g = go.AddComponent<WebGraphic>();
                g.raycastTarget = false;
                UiKit.Place(go, 0f, 0f, w, 64f);
                g.Draw = pen => { for (int i = 0; i < 3; i++) Circle(pen, new Vector2(15f + i % 2 * w / 2f, 16f + i / 2 * 32f), 11f, i == 0, i == 1); };
                for (int i = 0; i < 3; i++)
                {
                    Text n = KitLook.Words(t, UiKit.SizeButton, KitLook.Ink);
                    n.text = names[i];
                    UiKit.Place(n.gameObject, 34f + i % 2 * w / 2f, i / 2 * 32f, w / 2f - 36f, 32f);
                }
                return null;
            });
        }

        /// <summary>Writes lines, circles and areas into one mesh, each edge fading out over a screen pixel. Measured from the top left, down.</summary>
        internal class Pen
        {
            public VertexHelper Vh;
            public Vector2 Corner;
            public float Soft = 1f; // a screen pixel

            private int V(Vector2 p, Color c)
            {
                Vh.AddVert(new Vector3(Corner.x + p.x, Corner.y - p.y), c, Vector2.zero);
                return Vh.currentVertCount - 1;
            }

            public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
            {
                int i = V(a, col);
                V(b, col); V(c, col); V(d, col);
                Vh.AddTriangle(i, i + 1, i + 2);
                Vh.AddTriangle(i, i + 2, i + 3);
            }

            private static readonly List<Vector2> s_round = new List<Vector2>();

            public void Line(List<Vector2> at, float width, Color c, bool closed = false)
            {
                if (at.Count < 2) return;
                float half = Mathf.Max(0f, (width - Soft) / 2f), rim = half + Soft;
                Color none = new Color(c.r, c.g, c.b, 0f);
                int first = Vh.currentVertCount, n = at.Count;
                for (int i = 0; i < n; i++)
                {
                    Vector2 before = at[i > 0 ? i - 1 : closed ? n - 1 : 0], after = at[i < n - 1 ? i + 1 : closed ? 0 : n - 1], way = (after - before).normalized, side = new Vector2(-way.y, way.x);
                    V(at[i] - side * rim, none);
                    V(at[i] - side * half, c);
                    V(at[i] + side * half, c);
                    V(at[i] + side * rim, none);
                }
                for (int i = 0; i < (closed ? n : n - 1); i++)
                {
                    int p = first + 4 * i, q = first + 4 * ((i + 1) % n);
                    for (int k = 0; k < 3; k++)
                    {
                        Vh.AddTriangle(p + k, q + k, q + k + 1);
                        Vh.AddTriangle(p + k, q + k + 1, p + k + 1);
                    }
                }
            }

            private static int Steps(float r) => Mathf.Clamp(Mathf.RoundToInt(r * 1.6f), 20, 72);

            public void Ring(Vector2 at, float r, float width, Color c)
            {
                s_round.Clear();
                int n = Steps(r);
                for (int i = 0; i < n; i++) { float a = 2f * Mathf.PI * i / n; s_round.Add(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
                Line(s_round, width, c, true);
            }

            public void Disc(Vector2 at, float r, Color c)
            {
                int n = Steps(r), mid = V(at, c);
                for (int i = 0; i < n; i++) { float a = 2f * Mathf.PI * i / n; V(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, c); }
                for (int i = 0; i < n; i++) Vh.AddTriangle(mid, mid + 1 + i, mid + 1 + (i + 1) % n);
            }
        }

        private class WebGraphic : MaskableGraphic
        {
            public Action<Pen> Draw;

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                if (Draw == null) return;
                Rect r = rectTransform.rect;
                Draw(new Pen { Vh = vh, Corner = new Vector2(r.xMin, r.yMax), Soft = canvas != null ? 1f / Mathf.Max(0.25f, canvas.scaleFactor) : 1f });
            }
        }
    }
}
