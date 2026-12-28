using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// Parts one under another (or side by side, when they say so), kept between showings: a part of the same kind in the
    /// same place is changed, not made again.
    /// </summary>
    internal class KitStack
    {
        private readonly Transform m_root;
        private readonly List<PartView> m_views = new List<PartView>();
        private readonly List<Type> m_kinds = new List<Type>();

        public KitStack(Transform root) { m_root = root; }

        /// <summary>Shows these parts in this width; returns how tall they are together.</summary>
        public float Show(List<Part> parts, float w, float gap = KitLook.CellGap)
        {
            float x = 0f, y = 0f, line = 0f;
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                PartView v = i < m_views.Count ? m_views[i] : null;
                if (v == null || m_kinds[i] != p.GetType() || !v.Fits(p))
                {
                    if (v != null) UnityEngine.Object.Destroy(v.Go);
                    v = p.NewView();
                    v.MakeIn(m_root);
                    if (i < m_views.Count) { m_views[i] = v; m_kinds[i] = p.GetType(); }
                    else { m_views.Add(v); m_kinds.Add(p.GetType()); }
                }
                if (!v.Go.activeSelf) v.Go.SetActive(true);
                float pw = p.Px > 0f ? p.Px : p.Across > 1 ? Mathf.Floor((w - (p.Across - 1) * gap) / p.Across) : w;
                if (x > 0f && x + pw > w + 0.5f) { x = 0f; y += line + gap; line = 0f; }
                float h = v.Show(p, pw);
                UiKit.Place(v.Go, x, y, pw, h);
                line = Mathf.Max(line, h);
                x += pw + gap;
            }
            for (int i = m_views.Count - 1; i >= parts.Count; i--)
            {
                UnityEngine.Object.Destroy(m_views[i].Go);
                m_views.RemoveAt(i);
                m_kinds.RemoveAt(i);
            }
            return parts.Count > 0 ? y + line : 0f;
        }
    }

    /// <summary>A dark column holding parts, that scrolls when they're too many for it.</summary>
    internal class KitColumn
    {
        private const float BarW = 12f;
        private readonly GameObject m_go;
        private readonly RectTransform m_content, m_view;
        private readonly ScrollRect m_scroll;
        private readonly KitStack m_stack;
        private readonly float m_pad;
        private string m_id;

        public KitColumn(Transform parent, float pad)
        {
            m_pad = pad;
            Image back = KitLook.Box(parent, "column", KitLook.Dark, true);
            m_go = back.gameObject;
            UiKit.Place(m_go, 0f, 0f, 100f, 100f);
            m_content = UiKit.ScrollArea(m_go.transform, 0f, 0f, 100f, 100f, out m_scroll);
            m_view = m_scroll.viewport;
            m_stack = new KitStack(m_content);
        }

        public void Show(Parts parts, string id, float x, float y, float w, float h)
        {
            bool on = parts.Count > 0 || h > 0f;
            if (m_go.activeSelf != on) m_go.SetActive(on);
            if (!on) return;
            UiKit.Place(m_go, x, y, w, h);
            float inW = w - 2f * m_pad, inH = h - 2f * m_pad;
            UiKit.Place(m_scroll.gameObject, m_pad, m_pad, inW, inH);
            float tall = m_stack.Show(parts, m_bar ? inW - BarW - 3f : inW);
            bool bar = tall > inH + 0.5f;
            if (bar != m_bar)
            {
                m_bar = bar;
                tall = m_stack.Show(parts, m_bar ? inW - BarW - 3f : inW);
            }
            m_view.offsetMax = new Vector2(m_bar ? -(BarW + 3f) : 0f, 0f);
            UiKit.SetContentHeight(m_content, tall);
            if (m_id != id)
            {
                m_id = id;
                m_content.anchoredPosition = Vector2.zero;
            }
        }

        private bool m_bar;

        /// <summary>Drops its dark back, for a column on something dark already.</summary>
        public void NoBack()
        {
            m_go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
        }

        public void Hide() { if (m_go.activeSelf) m_go.SetActive(false); }
    }
}
