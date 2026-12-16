using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.120.1: a villager's pack, gear view and settings column as one panel (OnePanel). The settings column sits flush on
    /// the left of the game's pack window and the gear view in a wide strip under it; this draws one wood frame round all
    /// three, behind them, and keeps it with the pack window. The pieces' own wood is cleared, so it reads as one panel.
    /// Dragging the frame (or the pack window's own frame, see PackWindowMover) moves all of it, and it's kept on screen.
    /// </summary>
    internal static class VillagerFrame
    {
        public const float Gap = 6f, Pad = 10f;
        private const string PackKey = "VLG_VillagerPack"; // PackWindowMover's saved place

        private static readonly FieldInfo f_container = AccessTools.Field(typeof(InventoryGui), "m_currentContainer");
        private static GameObject s_frame;
        private static RectTransform s_rt;
        private static readonly Vector3[] s_c = new Vector3[4];

        public static bool On => VillagerConfig.OnePanel != null && VillagerConfig.OnePanel.Value;

        /// <summary>A piece of the one panel: its own wood made see-through (still catching the mouse, so a drag on it moves the pack window).</summary>
        public static void Clear(GameObject panel)
        {
            Image img = panel != null ? panel.GetComponent<Image>() : null;
            if (img == null) return;
            Color c = img.color;
            img.color = new Color(c.r, c.g, c.b, 0f);
            img.raycastTarget = true;
        }

        /// <summary>From Plugin.Update, after GearView.Tick and VillagerSide.Tick.</summary>
        public static void Tick()
        {
            try { TickInner(); }
            catch (Exception e)
            {
                VLog.Once("villager-frame", "The villager panel's frame stopped: " + e.Message);
                Hide();
            }
        }

        private static void TickInner()
        {
            InventoryGui gui = InventoryGui.instance;
            bool open = On && gui != null && gui.m_container != null && f_container != null && InventoryGui.IsVisible()
                        && f_container.GetValue(gui) is Container c && c != null && c.GetComponent<VillagerPack>() != null;
            RectTransform gear = open ? GearView.Rect : null, side = open ? VillagerSide.Rect : null;
            Chrome(open ? gui : null);
            if (!open || (gear == null && side == null)) { Hide(); return; }

            RectTransform pack = gui.m_container;
            RectTransform parent = pack.parent as RectTransform;
            if (parent == null) { Hide(); return; }
            if (s_frame == null || s_frame.transform.parent != parent) Build(parent);
            if (!s_frame.activeSelf) s_frame.SetActive(true);

            // Behind the pack window (drawn before it).
            int at = pack.GetSiblingIndex();
            int mine = s_rt.GetSiblingIndex();
            if (mine != at - 1) s_rt.SetSiblingIndex(mine < at ? at - 1 : at);

            // Round all three, in the parent's space.
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            void Take(RectTransform r)
            {
                if (r == null) return;
                r.GetWorldCorners(s_c);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = parent.InverseTransformPoint(s_c[i]);
                    minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                    minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                }
            }
            // 0.120.1: the pack's grid and name, not its whole window (sized for 8 columns, its own wood cleared).
            if (s_gridRoot != null) Take(s_gridRoot); else Take(pack); // the name sits inside: the column beside it reaches the top
            Take(gear); Take(side);
            s_rt.anchorMin = s_rt.anchorMax = new Vector2(0.5f, 0.5f);
            s_rt.pivot = Vector2.zero;
            s_rt.localPosition = new Vector3(minX - Pad, minY - Pad, 0f);
            s_rt.sizeDelta = new Vector2(maxX - minX + Pad * 2f, maxY - minY + Pad * 2f);

            if (!ZInput.GetMouseButton(0)) KeepOnScreen(parent);
        }

        /// <summary>The whole panel on the screen: the pack window's saved place moved the least it takes.</summary>
        private static void KeepOnScreen(RectTransform parent)
        {
            RectTransform root = UiKit.Root as RectTransform;
            if (root == null) return;
            s_rt.GetWorldCorners(s_c);
            Vector3 lo = parent.InverseTransformPoint(s_c[0]), hi = parent.InverseTransformPoint(s_c[2]);
            root.GetWorldCorners(s_c);
            Vector3 rlo = parent.InverseTransformPoint(s_c[0]), rhi = parent.InverseTransformPoint(s_c[2]);
            if (rhi.x - rlo.x < 1f || rhi.y - rlo.y < 1f) return;
            float dx = 0f, dy = 0f;
            if (hi.x - lo.x >= rhi.x - rlo.x) dx = rlo.x - lo.x;
            else if (lo.x < rlo.x) dx = rlo.x - lo.x;
            else if (hi.x > rhi.x) dx = rhi.x - hi.x;
            if (hi.y - lo.y >= rhi.y - rlo.y) dy = rhi.y - hi.y;
            else if (hi.y > rhi.y) dy = rhi.y - hi.y;
            else if (lo.y < rlo.y) dy = rlo.y - lo.y;
            if (Mathf.Abs(dx) < 0.5f && Mathf.Abs(dy) < 0.5f) return;
            PanelMover.Add(PackKey, new Vector2(dx, dy)); // PackWindowMover moves the pack window, and the rest follows it
        }

        private static void Build(Transform parent)
        {
            if (s_frame != null) UnityEngine.Object.Destroy(s_frame);
            s_frame = UiKit.WoodPanel(parent, "VLG_VillagerFrame", 0f, 0f, 100f, 100f, false);
            s_rt = s_frame.GetComponent<RectTransform>();
            Image img = s_frame.GetComponent<Image>();
            if (img != null) img.raycastTarget = true;
            s_frame.AddComponent<DragToPack>();
        }

        private static void Hide()
        {
            if (s_frame != null && s_frame.activeSelf) s_frame.SetActive(false);
        }

        // ---------- 0.120.1: the pack window's own wood and buttons, hidden while it shows a villager's pack ----------

        private static readonly FieldInfo f_gridRoot = AccessTools.Field(typeof(InventoryGrid), "m_gridRoot");
        private static readonly FieldInfo f_name = AccessTools.Field(typeof(InventoryGui), "m_containerName");
        private static RectTransform s_gridRoot, s_name;
        private static readonly Dictionary<Image, float> s_cleared = new Dictionary<Image, float>();
        private static readonly List<GameObject> s_hidden = new List<GameObject>();
        private static float s_nextScan;

        /// <summary>The pack grid's corners in the pack window's space, as offsets from its bottom-left; false before it's found.</summary>
        public static bool Content(out Vector2 lo, out Vector2 hi)
        {
            lo = hi = Vector2.zero;
            InventoryGui gui = InventoryGui.instance;
            if (!On || s_gridRoot == null || gui == null || gui.m_container == null) return false;
            RectTransform c = gui.m_container;
            s_gridRoot.GetWorldCorners(s_c);
            Vector3 a = c.InverseTransformPoint(s_c[0]), b = c.InverseTransformPoint(s_c[2]);
            Rect r = c.rect;
            lo = new Vector2(a.x - r.xMin, a.y - r.yMin);
            hi = new Vector2(b.x - r.xMin, b.y - r.yMin);
            return hi.x - lo.x > 1f;
        }

        /// <summary>With a villager's pack open (gui set): the window's own wood see-through and every button on it hidden
        /// (Take all, Place stacks and other mods' ones such as Reclaim all), checked twice a second since mods may show
        /// theirs again. Put back as they were once it shows anything else.</summary>
        private static void Chrome(InventoryGui gui)
        {
            if (gui == null) { Restore(); return; }
            RectTransform pack = gui.m_container;
            if (s_gridRoot == null && gui.m_containerGrid != null && f_gridRoot != null) s_gridRoot = f_gridRoot.GetValue(gui.m_containerGrid) as RectTransform;
            if (s_name == null && f_name != null && f_name.GetValue(gui) is Component nc) s_name = nc.transform as RectTransform;
            if (Time.unscaledTime < s_nextScan) return;
            s_nextScan = Time.unscaledTime + 0.5f;
            Transform grid = gui.m_containerGrid != null ? gui.m_containerGrid.transform : null;
            foreach (Button b in pack.GetComponentsInChildren<Button>(false))
            {
                Transform t = b.transform;
                if ((grid != null && t.IsChildOf(grid)) || Ours(t, pack)) continue;
                if (!b.gameObject.activeSelf) continue;
                b.gameObject.SetActive(false);
                s_hidden.Add(b.gameObject);
            }
            foreach (Image img in pack.GetComponentsInChildren<Image>(false))
            {
                Transform t = img.transform;
                if (s_cleared.ContainsKey(img) || (grid != null && t.IsChildOf(grid)) || Ours(t, pack)) continue;
                if (t != pack && t.parent != pack) continue; // only the window's own wood and border, not the name's or weight's icons
                if (img.color.a <= 0.001f) continue;
                s_cleared[img] = img.color.a;
                Color col = img.color;
                img.color = new Color(col.r, col.g, col.b, 0f);
            }
        }

        private static bool Ours(Transform t, Transform pack)
        {
            for (; t != null && t != pack; t = t.parent) if (t.name.StartsWith("VLG_")) return true;
            return false;
        }

        private static void Restore()
        {
            if (s_hidden.Count == 0 && s_cleared.Count == 0) return;
            foreach (GameObject go in s_hidden) if (go != null) go.SetActive(true);
            s_hidden.Clear();
            foreach (KeyValuePair<Image, float> kv in s_cleared)
                if (kv.Key != null) { Color c = kv.Key.color; kv.Key.color = new Color(c.r, c.g, c.b, kv.Value); }
            s_cleared.Clear();
            s_nextScan = 0f;
        }

        /// <summary>A drag on the frame moves the pack window (and with it the whole panel).</summary>
        private class DragToPack : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            private static GameObject Mover()
            {
                InventoryGui gui = InventoryGui.instance;
                return gui != null && gui.m_container != null ? gui.m_container.gameObject : null;
            }

            public void OnBeginDrag(PointerEventData e) { GameObject m = Mover(); if (m != null) ExecuteEvents.Execute(m, e, ExecuteEvents.beginDragHandler); }
            public void OnDrag(PointerEventData e) { GameObject m = Mover(); if (m != null) ExecuteEvents.Execute(m, e, ExecuteEvents.dragHandler); }
            public void OnEndDrag(PointerEventData e) { GameObject m = Mover(); if (m != null) ExecuteEvents.Execute(m, e, ExecuteEvents.endDragHandler); }
        }
    }
}
