using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// A window's frame: its picture, its name, its level on a star, the tabs with their line, the search box and the
    /// columns under them. Shows any Page.
    /// </summary>
    internal class PageView
    {
        private const float ColGap = 10f, SideW = 200f, ListW = 212f, PickW = 340f;

        private readonly RectTransform m_root;
        private readonly bool m_wide;
        private readonly Image m_icon, m_star, m_line, m_pickBack;
        private readonly Text m_title, m_sub, m_level;
        private readonly List<TabView> m_tabs = new List<TabView>();
        private readonly GameObject m_keyQ, m_keyE;
        private readonly FindBox m_find;
        private readonly KitColumn m_left, m_mid, m_body;
        private readonly KitStack m_leftFoot, m_foot;
        private readonly RectTransform m_leftFootRoot, m_footRoot;

        public PageView(RectTransform root, bool wide)
        {
            m_root = root;
            m_wide = wide;
            Transform t = root;
            m_icon = UiKit.Icon(t, null, 0f, 0f, 56f);
            m_title = KitLook.Words(t, 32, KitLook.Title, TextAnchor.MiddleCenter);
            m_title.font = UiKit.TitleFont;
            m_title.resizeTextForBestFit = true;
            m_title.resizeTextMinSize = 18;
            m_title.resizeTextMaxSize = 34;
            m_sub = KitLook.Line(t, UiKit.SizeSmall, KitLook.Soft, TextAnchor.MiddleCenter);
            m_star = UiKit.Icon(t, null, 0f, 0f, 56f);
            m_level = KitLook.Words(t, 23, Color.white, TextAnchor.MiddleCenter);
            Outline edge = m_level.gameObject.AddComponent<Outline>(); // white on gold needs one
            edge.effectColor = new Color(0f, 0f, 0f, 0.9f);
            edge.effectDistance = new Vector2(1.5f, -1.5f);
            m_line = KitLook.Line(t);
            m_keyQ = Key(t, "Q");
            m_keyE = Key(t, "E");
            m_find = new FindBox(t);
            m_left = new KitColumn(t, 2f);
            m_mid = new KitColumn(t, 4f);
            m_pickBack = KitLook.Box(t, "picked", KitLook.Dark, true);
            m_body = new KitColumn(m_pickBack.transform, 0f);
            m_body.NoBack();
            m_footRoot = (RectTransform)UiKit.Group(m_pickBack.transform, 0f, 0f, 10f, 10f);
            m_foot = new KitStack(m_footRoot);
            m_leftFootRoot = (RectTransform)UiKit.Group(t, 0f, 0f, 10f, 10f);
            m_leftFoot = new KitStack(m_leftFootRoot);
        }

        public string Find => m_find.Text;
        public bool HasFind => m_find.Shown;
        public void ClearFind() => m_find.Clear();
        public void StartFind() => m_find.Start();

        /// <summary>One of the game's key pictures with a letter on it.</summary>
        internal static GameObject Key(Transform parent, string s)
        {
            Image i = UiKit.SpriteBox(parent, "key_base", Color.white, new Color(0.15f, 0.13f, 0.11f, 0.95f));
            i.gameObject.name = "key";
            Text t = KitLook.Words(i.transform, UiKit.SizeSmall, Color.white, TextAnchor.MiddleCenter);
            UiKit.Fill(t.gameObject);
            t.text = s;
            return i.gameObject;
        }

        public void Show(Page p)
        {
            float w = m_root.sizeDelta.x, h = m_root.sizeDelta.y, e = KitLook.Edge, inW = w - 2f * e;
            KitLook.SetIcon(m_icon, p.Icon);
            UiKit.Place(m_icon.gameObject, e, e, 56f, 56f);
            KitLook.Say(m_title, p.Title);
            KitLook.Say(m_sub, p.Sub);
            bool sub = !string.IsNullOrEmpty(p.Sub);
            KitLook.Show(m_sub, sub);
            UiKit.Place(m_title.gameObject, e + 62f, e, inW - 124f, sub ? 38f : 56f);
            UiKit.Place(m_sub.gameObject, e + 62f, e + 37f, inW - 124f, 20f);
            bool level = !string.IsNullOrEmpty(p.Level);
            KitLook.SetIcon(m_star, level ? KitLook.LevelStar : null);
            m_star.color = KitLook.LevelStarColor;
            UiKit.Place(m_star.gameObject, w - e - 56f, e, 56f, 56f);
            KitLook.Say(m_level, p.Level);
            KitLook.Show(m_level, level);
            UiKit.Place(m_level.gameObject, w - e - 56f, e + 2f, 56f, 54f);

            float y = e + KitLook.HeadH + 6f;
            bool tabs = p.Tabs.Count > 0, keys = tabs && m_wide && p.Tabs.Count > 1;
            if (m_keyQ.activeSelf != keys) m_keyQ.SetActive(keys);
            if (m_keyE.activeSelf != keys) m_keyE.SetActive(keys);
            if (tabs)
            {
                float side = keys ? 36f : 0f, step = (inW - 2f * side + 6f) / p.Tabs.Count;
                if (keys)
                {
                    UiKit.Place(m_keyQ, e, y + 2f, 30f, 30f);
                    UiKit.Place(m_keyE, w - e - 30f, y + 2f, 30f, 30f);
                }
                while (m_tabs.Count < p.Tabs.Count) m_tabs.Add(new TabView(m_root));
                for (int i = 0; i < m_tabs.Count; i++)
                    m_tabs[i].Show(i < p.Tabs.Count ? p.Tabs[i] : null, e + side + i * step, y, step - 6f);
                y += KitLook.TabH;
            }
            else foreach (TabView t in m_tabs) t.Show(null, 0f, 0f, 0f);
            UiKit.Place(m_line.gameObject, e, y + 2f, inW, 4f);
            y += 14f;

            float bottom = h - e, tall = bottom - y, leftW = m_wide ? SideW : ListW, x = e;
            if (p.Left.Count > 0 || p.Find != null)
            {
                float ly = y;
                m_find.Show(p.Find, x, y, leftW);
                if (p.Find != null) ly += 46f;
                float lf = 0f;
                if (p.LeftFoot.Count > 0) lf = m_leftFoot.Show(p.LeftFoot, leftW - 8f) + 8f;
                else m_leftFoot.Show(p.LeftFoot, leftW);
                m_left.Show(p.Left, p.Id, x, ly, leftW, bottom - ly - lf);
                UiKit.Place(m_leftFootRoot.gameObject, x + 4f, bottom - lf + 6f, leftW - 8f, Mathf.Max(1f, lf - 6f));
                x += leftW + ColGap;
            }
            else { m_find.Show(null, 0f, 0f, 0f); m_left.Hide(); m_leftFoot.Show(p.LeftFoot, leftW); }

            bool pick = p.Body.Count > 0 || p.Foot.Count > 0;
            float pickW = !pick ? 0f : p.Mid.Count > 0 ? PickW : w - e - x;
            if (p.Mid.Count > 0) m_mid.Show(p.Mid, p.Id, x, y, w - e - x - (pick ? pickW + ColGap : 0f), tall);
            else m_mid.Hide();
            KitLook.Show(m_pickBack, pick);
            if (!pick) return;
            UiKit.Place(m_pickBack.gameObject, w - e - pickW, y, pickW, tall);
            const float pad = 10f;
            float fw = pickW - 2f * pad, fh = m_foot.Show(p.Foot, fw, 7f);
            UiKit.Place(m_footRoot.gameObject, pad, tall - pad - fh, fw, Mathf.Max(1f, fh));
            m_body.Show(p.Body, p.Id + "/" + p.PickId, pad, pad, fw, tall - 2f * pad - (fh > 0f ? fh + 8f : 0f));
        }

        /// <summary>One tab: its name, and a count when something waits there.</summary>
        private class TabView
        {
            private readonly Image m_img;
            private readonly Button m_b;
            private readonly Text m_t;
            private PageTab m_p;

            public TabView(Transform parent)
            {
                m_img = KitLook.Box(parent, "tab", Color.white, true);
                m_b = m_img.gameObject.AddComponent<Button>();
                KitWindows.Plain(m_b, m_img, () => { if (m_p != null) m_p.Open?.Invoke(); });
                m_t = KitLook.Line(m_img.transform, UiKit.SizeBody, KitLook.Ink, TextAnchor.MiddleCenter);
            }

            public void Show(PageTab p, float x, float y, float w)
            {
                m_p = p;
                KitLook.Show(m_img, p != null);
                if (p == null) return;
                UiKit.Place(m_img.gameObject, x, y, w, KitLook.TabH);
                KitLook.TabLook(m_img, m_b, p.On);
                KitLook.Say(m_t, string.IsNullOrEmpty(p.Count) ? p.Name : p.Name + "  " + UiKit.Col(KitLook.HexNeeds, p.Count));
                m_t.color = p.On ? KitLook.Title : KitLook.Ink;
                UiKit.Place(m_t.gameObject, 4f, 0f, w - 8f, KitLook.TabH);
            }
        }

        /// <summary>The search box, drawn as the hammer's.</summary>
        private class FindBox
        {
            private readonly Image m_back;
            private readonly InputField m_in;
            private readonly Text m_text, m_hint;
            private readonly GameObject m_key;

            public FindBox(Transform parent)
            {
                m_back = UiKit.SpriteBox(parent, "text_field", Color.white, new Color(0f, 0f, 0f, 0.7f));
                m_back.gameObject.name = "find";
                m_back.raycastTarget = true;
                m_text = KitLook.Words(m_back.transform, UiKit.SizeButton, KitLook.Ink);
                m_text.supportRichText = false;
                m_hint = KitLook.Words(m_back.transform, UiKit.SizeSmall, KitLook.Off);
                m_key = Key(m_back.transform, "F");
                m_in = m_back.gameObject.AddComponent<InputField>();
                m_in.textComponent = m_text;
                m_in.placeholder = m_hint;
                m_in.targetGraphic = m_back;
                m_in.lineType = InputField.LineType.SingleLine;
                m_in.characterLimit = 24;
                Navigation nav = m_in.navigation;
                nav.mode = Navigation.Mode.None;
                m_in.navigation = nav;
                m_in.onValueChanged.AddListener(_ => KitWindows.Changed());
                UiKit.Click(m_back.gameObject, _ => Start());
            }

            public bool Shown => m_back.gameObject.activeSelf;
            public string Text => Shown ? (m_in.text ?? "").Trim() : "";
            public void Clear() { if (!string.IsNullOrEmpty(m_in.text)) m_in.text = ""; }
            public void Start() => KitWindows.StartTyping(m_in);

            public void Show(string hint, float x, float y, float w)
            {
                bool on = hint != null;
                KitLook.Show(m_back, on);
                if (!on) return;
                UiKit.Place(m_back.gameObject, x, y, w, 38f);
                UiKit.Place(m_text.gameObject, 9f, 4f, w - 48f, 30f);
                UiKit.Place(m_hint.gameObject, 9f, 4f, w - 48f, 30f);
                UiKit.Place(m_key, w - 34f, 5f, 28f, 28f);
                KitLook.Say(m_hint, hint);
            }
        }
    }
}
