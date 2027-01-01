using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>A part on screen. Made once, then shown whatever part of its kind stands in its place.</summary>
    internal abstract class PartView
    {
        public GameObject Go;
        public RectTransform Rt;

        public void MakeIn(Transform parent)
        {
            Go = new GameObject("part", typeof(RectTransform));
            Go.transform.SetParent(parent, false);
            Rt = UiKit.Place(Go, 0f, 0f, 10f, 10f);
            Make();
        }

        protected abstract void Make();

        /// <summary>Shows it this wide; returns how tall it is.</summary>
        public abstract float Show(Part p, float w);

        /// <summary>Whether this view can take a part over from the one it shows.</summary>
        public virtual bool Fits(Part p) => true;

        /// <summary>A background that lights under the mouse and passes clicks on.</summary>
        protected Image Hot(Func<Color> idle, Action left, Action right = null)
        {
            Image back = Go.AddComponent<Image>();
            back.raycastTarget = true;
            back.color = idle();
            UiKit.OnHover(Go, () => { m_hot = true; back.color = Lit(idle()); }, () => { m_hot = false; back.color = idle(); });
            UiKit.Click(Go, b =>
            {
                if (b == PointerEventData.InputButton.Left) left?.Invoke();
                else if (b == PointerEventData.InputButton.Right) right?.Invoke();
                KitWindows.Changed();
            });
            return back;
        }

        protected bool m_hot;

        protected static Color Lit(Color c) => new Color(Mathf.Min(1f, c.r + 0.10f), Mathf.Min(1f, c.g + 0.09f), Mathf.Min(1f, c.b + 0.06f), Mathf.Min(1f, c.a + 0.14f));

        protected void Hover(string s)
        {
            HoverHint h = Go.GetComponent<HoverHint>();
            if (string.IsNullOrEmpty(s)) { if (h != null) h.Text = ""; return; }
            if (h == null) h = Go.AddComponent<HoverHint>();
            h.Text = s;
        }
    }

    internal class CapView : PartView
    {
        private Text m_t;
        protected override void Make() { m_t = KitLook.Words(Go.transform, UiKit.SizeSmall, KitLook.Title); }
        public override float Show(Part p, float w)
        {
            KitLook.Say(m_t, ((Cap)p).Text);
            UiKit.Place(m_t.gameObject, 4f, 5f, w - 8f, 20f);
            return 26f;
        }
    }

    internal class ParaView : PartView
    {
        private Text m_t;
        private string m_text;
        private float m_w, m_h;
        private int m_size;

        protected override void Make()
        {
            m_t = KitLook.Words(Go.transform, UiKit.SizeButton, KitLook.Ink, TextAnchor.UpperLeft);
            m_t.verticalOverflow = VerticalWrapMode.Overflow;
        }

        public override float Show(Part part, float w)
        {
            var p = (Para)part;
            m_t.color = p.Soft ? KitLook.Soft : KitLook.Ink;
            m_t.alignment = p.Centre ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
            if (m_text != p.Text || m_w != w || m_size != p.Size)
            {
                m_text = p.Text; m_w = w; m_size = p.Size;
                m_t.fontSize = p.Size;
                KitLook.Say(m_t, p.Text);
                UiKit.Place(m_t.gameObject, 2f, 3f, w - 4f, 20f);
                m_h = KitLook.Tall(m_t, w - 4f);
                UiKit.Place(m_t.gameObject, 2f, 3f, w - 4f, m_h);
            }
            return m_h + 7f;
        }
    }

    internal class HeadView : PartView
    {
        private const float AskSize = 24f;
        private Image m_icon, m_back, m_ask;
        private Text m_name, m_sub;

        protected override void Make()
        {
            m_back = Go.AddComponent<Image>(); // the whole head brings up what the ? does
            m_back.color = new Color(0f, 0f, 0f, 0f);
            m_icon = UiKit.Icon(Go.transform, null, 0f, 0f, 60f);
            m_name = KitLook.Words(Go.transform, 26, KitLook.Title);
            m_name.font = UiKit.TitleFont;
            m_name.resizeTextForBestFit = true;
            m_name.resizeTextMinSize = 17;
            m_name.resizeTextMaxSize = 28;
            m_sub = KitLook.Words(Go.transform, UiKit.SizeSmall, KitLook.Soft, TextAnchor.UpperLeft);
            m_ask = KitLook.Box(Go.transform, "ask", new Color(0.43f, 0.38f, 0.32f, 1f));
            Image inside = KitLook.Box(m_ask.transform, "inside", new Color(0.09f, 0.07f, 0.05f, 1f));
            UiKit.Place(inside.gameObject, 1f, 1f, AskSize - 2f, AskSize - 2f);
            Text mark = KitLook.Words(m_ask.transform, UiKit.SizeButton, KitLook.Title, TextAnchor.MiddleCenter);
            mark.text = "?";
            UiKit.Place(mark.gameObject, 0f, 0f, AskSize, AskSize);
        }

        public override float Show(Part part, float w)
        {
            var p = (Head)part;
            bool more = p.More.Length > 0;
            m_back.raycastTarget = more;
            KitLook.Show(m_ask, more);
            UiKit.Place(m_ask.gameObject, w - AskSize, 0f, AskSize, AskSize);
            Hover(more ? p.Name + "\n" + p.More : "");
            KitLook.SetIcon(m_icon, p.Icon);
            if (p.Icon != null && p.Icon == KitLook.LevelStar) m_icon.color = KitLook.LevelStarColor;
            float x = p.Icon != null ? 70f : 2f, room = w - x - (more ? AskSize + 4f : 0f);
            KitLook.Say(m_name, p.Name);
            KitLook.Say(m_sub, p.Sub);
            bool sub = !string.IsNullOrEmpty(p.Sub);
            KitLook.Show(m_sub, sub);
            float sh = sub ? Mathf.Min(58f, KitLook.Tall(m_sub, room)) : 0f;
            float nh = 34f, all = Mathf.Max(60f, nh + sh);
            float y = Mathf.Max(0f, (all - nh - sh) / 2f);
            UiKit.Place(m_name.gameObject, x, y, room, nh);
            UiKit.Place(m_sub.gameObject, x, y + nh, room, sh);
            return all + 6f;
        }
    }

    internal class RowView : PartView
    {
        private Image m_back, m_icon, m_star;
        private Text m_name, m_sub, m_right;
        private Row m_p = new Row();

        private Color Idle() => m_p.On ? KitLook.Picked : KitLook.RowBack;

        protected override void Make()
        {
            m_back = Hot(Idle, () => m_p.Click?.Invoke(), () => m_p.RightClick?.Invoke());
            m_icon = UiKit.Icon(Go.transform, null, 3f, 1f, 30f);
            m_name = KitLook.Line(Go.transform, UiKit.SizeButton, KitLook.Ink);
            m_sub = KitLook.Words(Go.transform, UiKit.SizeSmall - 1, KitLook.Soft, TextAnchor.UpperLeft);
            m_right = KitLook.Words(Go.transform, UiKit.SizeSmall - 1, KitLook.Soft, TextAnchor.MiddleRight);
            m_right.horizontalOverflow = HorizontalWrapMode.Overflow;
            m_star = UiKit.Icon(Go.transform, KitLook.Star, 0f, 0f, 15f);
            m_star.color = KitLook.Needs;
        }

        public override float Show(Part part, float w)
        {
            m_p = (Row)part;
            m_back.color = m_hot ? Lit(Idle()) : Idle();
            KitLook.SetIcon(m_icon, m_p.Icon, m_p.Grey);
            KitLook.Say(m_name, m_p.Name);
            KitLook.Say(m_sub, m_p.Sub);
            KitLook.Say(m_right, m_p.Right);
            m_name.color = m_p.Grey ? KitLook.Off : KitLook.Ink;
            m_sub.color = m_p.SubColor ?? (m_p.On ? KitLook.Ink : KitLook.Soft);
            m_right.color = m_p.RightColor ?? (m_p.On ? KitLook.Ink : KitLook.Soft);
            bool sub = !string.IsNullOrEmpty(m_p.Sub);
            KitLook.Show(m_sub, sub);
            float x = m_p.Icon != null ? 38f : 8f;
            float rw = string.IsNullOrEmpty(m_p.Right) ? 0f : Mathf.Min(w * 0.55f, m_right.preferredWidth + 2f);
            float room = w - x - 7f;
            float h = KitLook.RowH;
            if (sub)
            {
                float sh = Mathf.Min(36f, KitLook.Tall(m_sub, room - (rw > 0f ? rw + 6f : 0f)));
                h = Mathf.Max(40f, 22f + sh + 1f);
                UiKit.Place(m_name.gameObject, x, 2f, room - (rw > 0f ? rw + 6f : 0f), 20f);
                UiKit.Place(m_sub.gameObject, x, 21f, room - (rw > 0f ? rw + 6f : 0f), sh);
            }
            else UiKit.Place(m_name.gameObject, x, 0f, room - (rw > 0f ? rw + 6f : 0f), h);
            UiKit.Place(m_right.gameObject, w - 7f - rw, 0f, rw, h);
            UiKit.Place(m_icon.gameObject, 4f, (h - 30f) / 2f, 30f, 30f);
            KitLook.Show(m_star, m_p.Star && m_star.sprite != null);
            UiKit.Place(m_star.gameObject, 24f, 1f, 14f, 14f);
            Hover(m_p.Hover);
            return h;
        }
    }

    internal class TagView : PartView
    {
        private Image m_back;
        private Text m_name, m_count;
        private Tag m_p = new Tag();

        private Color Idle() => m_p.On ? KitLook.GroupOn : new Color(0f, 0f, 0f, 0f);

        protected override void Make()
        {
            m_back = Hot(Idle, () => m_p.Click?.Invoke());
            m_name = KitLook.Line(Go.transform, UiKit.SizeButton, KitLook.Ink);
            m_count = KitLook.Words(Go.transform, UiKit.SizeSmall, KitLook.Soft, TextAnchor.MiddleRight);
            m_count.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        public override float Show(Part part, float w)
        {
            m_p = (Tag)part;
            m_back.color = m_hot ? Lit(Idle()) : Idle();
            KitLook.Say(m_name, m_p.Name);
            KitLook.Say(m_count, m_p.Count);
            m_name.color = m_p.On ? Color.white : KitLook.Ink;
            m_count.color = m_p.Hot ? KitLook.Needs : m_p.On ? Color.white : KitLook.Soft;
            float rw = string.IsNullOrEmpty(m_p.Count) ? 0f : Mathf.Min(w * 0.5f, m_count.preferredWidth + 2f);
            UiKit.Place(m_name.gameObject, 9f, 0f, w - 18f - (rw > 0f ? rw + 5f : 0f), KitLook.TagH);
            UiKit.Place(m_count.gameObject, w - 9f - rw, 0f, rw, KitLook.TagH);
            Hover(m_p.Hover);
            return KitLook.TagH;
        }
    }

    internal class CellView : PartView
    {
        private Image m_back, m_fill, m_icon, m_star;
        private Text m_count, m_name;
        private Cell m_p = new Cell();

        private Color Idle() => m_p.On ? KitLook.Picked : KitLook.CellBack;

        protected override void Make()
        {
            m_back = Hot(Idle, () => m_p.Click?.Invoke(), () => m_p.RightClick?.Invoke());
            m_fill = KitLook.Box(Go.transform, "fill", Color.white);
            m_icon = UiKit.Icon(Go.transform, null, 0f, 0f, 10f);
            m_count = KitLook.Words(Go.transform, UiKit.SizeSmall, Color.white, TextAnchor.LowerCenter);
            m_count.horizontalOverflow = HorizontalWrapMode.Overflow;
            m_name = KitLook.Line(Go.transform, 13, KitLook.Ink, TextAnchor.UpperCenter);
            m_star = UiKit.Icon(Go.transform, KitLook.Star, 0f, 0f, 15f);
            m_star.color = KitLook.Needs;
        }

        public override float Show(Part part, float w)
        {
            m_p = (Cell)part;
            m_back.color = m_hot ? Lit(Idle()) : Idle();
            KitLook.Show(m_fill, m_p.Fill.HasValue);
            if (m_p.Fill.HasValue) { m_fill.color = m_p.Fill.Value; UiKit.Place(m_fill.gameObject, 3f, 3f, w - 6f, w - 6f); }
            KitLook.SetIcon(m_icon, m_p.Icon, m_p.Dim);
            if (m_p.Tint.HasValue) m_icon.color = m_p.Tint.Value;
            float pad = Mathf.Round(w * 0.06f);
            UiKit.Place(m_icon.gameObject, pad, pad, w - 2f * pad, w - 2f * pad);
            KitLook.Say(m_count, m_p.Count);
            m_count.color = m_p.Red ? KitLook.Bad : Color.white;
            UiKit.Place(m_count.gameObject, 0f, w - 21f, w, 20f);
            KitLook.Say(m_name, m_p.Name);
            KitLook.Show(m_name, !string.IsNullOrEmpty(m_p.Name));
            UiKit.Place(m_name.gameObject, 1f, 1f, w - 2f, 17f);
            KitLook.Show(m_star, m_p.Star && m_star.sprite != null);
            UiKit.Place(m_star.gameObject, w - 17f, 2f, 15f, 15f);
            Hover(m_p.Hover);
            return w;
        }
    }

    internal class FactView : PartView
    {
        private Image m_back;
        private Text m_name, m_value;

        protected override void Make()
        {
            m_back = Go.AddComponent<Image>(); // the whole line brings up its mouseover, when it has one
            m_back.color = new Color(0f, 0f, 0f, 0f);
            m_name = KitLook.Words(Go.transform, UiKit.SizeSmall, KitLook.Soft, TextAnchor.UpperLeft);
            m_name.horizontalOverflow = HorizontalWrapMode.Overflow;
            m_value = KitLook.Words(Go.transform, UiKit.SizeSmall, KitLook.Ink, TextAnchor.UpperRight);
        }

        public override float Show(Part part, float w)
        {
            var p = (Fact)part;
            m_back.raycastTarget = !string.IsNullOrEmpty(p.Hover);
            Hover(p.Hover);
            KitLook.Say(m_name, p.Name);
            KitLook.Say(m_value, p.Value);
            m_value.color = p.Color ?? KitLook.Ink;
            float nw = Mathf.Min(w * 0.7f, m_name.preferredWidth + 10f);
            float h = Mathf.Max(20f, KitLook.Tall(m_value, w - nw - 4f));
            UiKit.Place(m_name.gameObject, 2f, 0f, nw, 20f);
            UiKit.Place(m_value.gameObject, nw + 2f, 0f, w - nw - 4f, h);
            return h + 1f;
        }
    }

    internal class CostView : PartView
    {
        private Text m_label;
        private Image m_back;
        private readonly System.Collections.Generic.List<CellView> m_cells = new System.Collections.Generic.List<CellView>();

        protected override void Make()
        {
            m_label = KitLook.Words(Go.transform, UiKit.SizeSmall, KitLook.Soft);
            m_back = KitLook.Box(Go.transform, "slots", new Color(0f, 0f, 0f, 0.35f));
        }

        public override float Show(Part part, float w)
        {
            var p = (Cost)part;
            KitLook.Say(m_label, p.Label);
            bool label = !string.IsNullOrEmpty(p.Label);
            KitLook.Show(m_label, label);
            UiKit.Place(m_label.gameObject, 2f, 0f, w - 4f, 22f);
            float y = label ? 24f : 0f, step = KitLook.CellSize + KitLook.CellGap;
            int across = Mathf.Max(1, Mathf.FloorToInt((w + KitLook.CellGap) / step)), n = p.Needs.Count;
            int lines = Mathf.Max(1, (n + across - 1) / across);
            UiKit.Place(m_back.gameObject, 0f, y, w, lines * step - KitLook.CellGap);
            while (m_cells.Count < n) { var c = new CellView(); c.MakeIn(Go.transform); m_cells.Add(c); }
            for (int i = 0; i < m_cells.Count; i++)
            {
                bool on = i < n;
                if (m_cells[i].Go.activeSelf != on) m_cells[i].Go.SetActive(on);
                if (!on) continue;
                Need d = p.Needs[i];
                int line = i / across, inLine = Mathf.Min(across, n - line * across);
                float x = (w - (inLine * step - KitLook.CellGap)) / 2f + (i % across) * step;
                m_cells[i].Show(new Cell { Icon = d.Icon, Name = d.Name, Count = d.Count, Red = d.Short, Hover = d.Name }, KitLook.CellSize);
                UiKit.Place(m_cells[i].Go, x, y + line * step, KitLook.CellSize, KitLook.CellSize);
            }
            return y + lines * step + 6f;
        }
    }

    internal class CheckView : PartView
    {
        private Image m_box, m_tick;
        private Text m_name, m_sub;
        private Check m_p = new Check();

        protected override void Make()
        {
            Hot(() => new Color(0f, 0f, 0f, 0f), () => m_p.Click?.Invoke());
            m_box = UiKit.SpriteBox(Go.transform, "checkbox", Color.white, new Color(0f, 0f, 0f, 0.6f));
            m_box.type = Image.Type.Simple;
            m_tick = UiKit.Icon(Go.transform, KitLook.Tick, 0f, 0f, 22f);
            if (KitLook.Tick == null) { m_tick.gameObject.SetActive(true); m_tick.color = KitLook.Good; }
            m_name = KitLook.Words(Go.transform, UiKit.SizeButton, KitLook.Ink, TextAnchor.UpperLeft);
            m_sub = KitLook.Words(Go.transform, UiKit.SizeSmall - 1, KitLook.Soft, TextAnchor.UpperLeft);
        }

        public override float Show(Part part, float w)
        {
            m_p = (Check)part;
            float room = w - 40f;
            KitLook.Say(m_name, m_p.Name);
            KitLook.Say(m_sub, m_p.Sub);
            m_name.color = m_p.Grey ? KitLook.Off : KitLook.Ink;
            bool sub = !string.IsNullOrEmpty(m_p.Sub);
            KitLook.Show(m_sub, sub);
            float nh = KitLook.Tall(m_name, room), sh = sub ? KitLook.Tall(m_sub, room) : 0f, h = Mathf.Max(32f, nh + sh + 6f);
            float y = (h - nh - sh) / 2f;
            UiKit.Place(m_name.gameObject, 38f, y, room, nh);
            UiKit.Place(m_sub.gameObject, 38f, y + nh, room, sh);
            UiKit.Place(m_box.gameObject, 4f, (h - 26f) / 2f, 26f, 26f);
            UiKit.Place(m_tick.gameObject, 6f, (h - 22f) / 2f, 22f, 22f);
            KitLook.Show(m_tick, m_p.On);
            Hover(m_p.Hover);
            return h;
        }
    }

    internal class DoneView : PartView
    {
        private Image m_icon;
        private Text m_t;

        protected override void Make()
        {
            m_icon = UiKit.Icon(Go.transform, null, 4f, 3f, 24f);
            m_t = KitLook.Words(Go.transform, UiKit.SizeButton, KitLook.Ink, TextAnchor.UpperLeft);
        }

        public override float Show(Part part, float w)
        {
            var p = (Done)part;
            KitLook.SetIcon(m_icon, p.Ok ? KitLook.Tick : p.Maybe ? null : KitLook.Cross);
            KitLook.Say(m_t, p.Text);
            m_t.color = p.Ok ? KitLook.Ink : p.Maybe ? KitLook.Soft : KitLook.Title;
            float th = KitLook.Tall(m_t, w - 40f), h = Mathf.Max(31f, th + 6f);
            UiKit.Place(m_t.gameObject, 36f, (h - th) / 2f, w - 40f, th);
            return h;
        }
    }

    internal class MeterView : PartView
    {
        private Text m_name, m_value;
        private UiKit.Bar m_bar;

        protected override void Make()
        {
            m_name = KitLook.Words(Go.transform, UiKit.SizeSmall, KitLook.Ink);
            m_value = KitLook.Words(Go.transform, UiKit.SizeSmall, KitLook.Soft, TextAnchor.MiddleRight);
            m_bar = new UiKit.Bar(Go.transform, 0f, 22f, 10f, 9f, UiKit.Orange);
        }

        public override float Show(Part part, float w)
        {
            var p = (Meter)part;
            KitLook.Say(m_name, p.Name);
            KitLook.Say(m_value, p.Value);
            UiKit.Place(m_name.gameObject, 2f, 0f, w * 0.6f, 20f);
            UiKit.Place(m_value.gameObject, w * 0.4f, 0f, w * 0.6f - 2f, 20f);
            UiKit.Place(m_bar.Root, 2f, 22f, w - 4f, 9f);
            m_bar.Set(p.Frac, p.Color);
            return 36f;
        }
    }

    internal class ChoiceView : PartView
    {
        private Image m_img;
        private Button m_b;
        private Text m_t;
        private Choice m_p = new Choice();

        protected override void Make()
        {
            m_img = Go.AddComponent<Image>();
            m_b = Go.AddComponent<Button>();
            KitWindows.Plain(m_b, m_img, () => m_p.Click?.Invoke());
            m_t = KitLook.Line(Go.transform, UiKit.SizeButton, KitLook.Ink, TextAnchor.MiddleCenter);
        }

        public override float Show(Part part, float w)
        {
            m_p = (Choice)part;
            KitLook.TabLook(m_img, m_b, m_p.On);
            KitLook.Say(m_t, m_p.Name);
            m_t.color = m_p.Grey ? KitLook.Off : m_p.On ? KitLook.Title : KitLook.Ink;
            UiKit.Place(m_t.gameObject, 4f, 0f, w - 8f, KitLook.TabH);
            Hover(m_p.Hover);
            return KitLook.TabH;
        }
    }

    internal class RuleView : PartView
    {
        private Image m_i;
        protected override void Make() { m_i = KitLook.Line(Go.transform); }
        public override float Show(Part p, float w) { UiKit.Place(m_i.gameObject, 0f, 3f, w, 4f); return 10f; }
    }

    internal class GapView : PartView
    {
        protected override void Make() { }
        public override float Show(Part p, float w) => ((Gap)p).H;
    }

    internal class BtnView : PartView
    {
        private Image m_img;
        private Button m_b;
        private Text m_t;
        private Btn m_p = new Btn();
        private string m_asked;
        private float m_until;

        protected override void Make()
        {
            m_img = Go.AddComponent<Image>();
            m_b = Go.AddComponent<Button>();
            KitWindows.Plain(m_b, m_img, Press);
            m_t = KitLook.Line(Go.transform, 24, KitLook.Title, TextAnchor.MiddleCenter);
        }

        private void Press()
        {
            if (m_p.Grey) return;
            if (!string.IsNullOrEmpty(m_p.Sure) && !Asking)
            {
                m_asked = m_p.Name;
                m_until = Time.unscaledTime + 5f;
                return;
            }
            m_asked = null;
            m_p.Click?.Invoke();
        }

        /// <summary>Pressed once: the next press within five seconds does it.</summary>
        private bool Asking => m_asked != null && m_asked == m_p.Name && Time.unscaledTime < m_until;

        public override float Show(Part part, float w)
        {
            m_p = (Btn)part;
            float h = m_p.Big ? 52f : 36f;
            KitLook.ButtonLook(m_img, m_b, !m_p.Grey);
            KitLook.Say(m_t, Asking ? m_p.Sure : m_p.Name);
            m_t.resizeTextMaxSize = m_p.Big ? 23 : 17;
            m_t.color = m_p.Grey ? KitLook.Off : Asking ? KitLook.Needs : KitLook.Title;
            UiKit.Place(m_t.gameObject, 8f, 2f, w - 16f, h - 4f);
            Hover(m_p.Hover);
            return h;
        }
    }

    internal class OwnView : PartView
    {
        private string m_id;
        private Action m_refresh;
        private float m_w;
        protected override void Make() { }

        public override bool Fits(Part p) => m_id == null || m_id == ((Own)p).Id;

        public override float Show(Part part, float w)
        {
            var p = (Own)part;
            if (m_id == null || m_w != w)
            {
                for (int i = Go.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(Go.transform.GetChild(i).gameObject);
                m_id = p.Id;
                m_w = w;
                Rt.sizeDelta = new Vector2(w, p.H);
                m_refresh = p.Make(Go.transform, w);
            }
            m_refresh?.Invoke();
            return p.H;
        }
    }
}
