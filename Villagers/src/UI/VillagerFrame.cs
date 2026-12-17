using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.120.1: a villager's pack, gear view and settings column as one panel (OnePanel).
    /// 0.120.2: its own window, not the game's chest window. While a villager's pack is open the chest window is hidden
    /// (so no other mod's chest buttons show on it) and its item grid is moved into this window, right of the settings
    /// column with the gear strip under it. The game still runs the pack as a container (who has it open, saving,
    /// dragging items, shift-click); only the window is ours. Everything goes back as it was when anything else opens
    /// or the inventory closes. Drag the window by its background; it's kept on screen.
    /// </summary>
    internal static class VillagerFrame
    {
        public const float Gap = 10f, Pad = 18f;
        private const float TitleH = 50f;          // 0.124.2: the name over the whole window
        private static Text s_title;
        private const string Key = "VLG_VillagerWindow";

        private static readonly FieldInfo f_container = AccessTools.Field(typeof(InventoryGui), "m_currentContainer");
        private static GameObject s_win;
        private static RectTransform s_rt;
        private static bool s_open;
        private static readonly Vector3[] s_c = new Vector3[4];

        public static bool On => VillagerConfig.OnePanel != null && VillagerConfig.OnePanel.Value;

        /// <summary>The window the gear view and settings column are built in while a villager's pack is open, else null.</summary>
        public static Transform Root => s_open && s_win != null ? s_win.transform : null;

        /// <summary>The width of the pack grid in the window (for the gear strip under it).</summary>
        public static float GridW { get; private set; }

        /// <summary>A piece of the one panel: its own wood made see-through (still catching the mouse, so a drag on it moves the window).</summary>
        public static void Clear(GameObject panel)
        {
            Image img = panel != null ? panel.GetComponent<Image>() : null;
            if (img == null) return;
            Color c = img.color;
            img.color = new Color(c.r, c.g, c.b, 0f);
            img.raycastTarget = true;
        }

        /// <summary>From Plugin.Update, before GearView.Tick and VillagerSide.Tick: opens or closes the window and moves the grid.</summary>
        public static void Tick()
        {
            try { TickInner(); }
            catch (Exception e)
            {
                VLog.Once("villager-frame", "The villager window stopped: " + e.Message);
                Close();
            }
        }

        private static void TickInner()
        {
            InventoryGui gui = InventoryGui.instance;
            bool open = On && gui != null && gui.m_container != null && gui.m_containerGrid != null && f_container != null
                        && InventoryGui.IsVisible() && f_container.GetValue(gui) is Container c && c != null && c.GetComponent<VillagerPack>() != null;
            if (!open)
            {
                // 0.121.1: once per kind of container, why it didn't get the villager window (for the log).
                if (gui != null && f_container != null && InventoryGui.IsVisible() && f_container.GetValue(gui) is Container oc && oc != null
                    && (oc.GetComponent<VillagerPack>() != null || oc.GetComponentInParent<Villager>() != null))
                    VLog.Once("villager-frame-skip-" + oc.name, $"Villager window: not used for {oc.name} (pack {oc.GetComponent<VillagerPack>() != null}, "
                        + $"OnePanel {On}, chest window {gui.m_container != null}, grid {gui.m_containerGrid != null})");
                Close();
                return;
            }

            RectTransform parent = gui.m_container.parent as RectTransform;
            if (parent == null) { Close(); return; }
            if (s_win == null || s_win.transform.parent != parent) { Close(); Build(parent); }
            if (!s_win.activeSelf) s_win.SetActive(true);
            if (s_win.transform.GetSiblingIndex() != parent.childCount - 1) s_win.transform.SetAsLastSibling();
            Take(gui);
            s_open = true;
            GameUi.Dump(); // 0.124.2: once a game, the game's parts we borrow, for the log
        }

        /// <summary>From Plugin.Update, after GearView.Tick and VillagerSide.Tick: places the three parts and sizes the window.</summary>
        public static void Layout()
        {
            if (!s_open || s_win == null || s_grid == null) return;
            try
            {
                RectTransform side = VillagerSide.Rect, gear = GearView.Rect;
                bool hasSide = side != null && side.gameObject.activeSelf && side.parent == s_win.transform;
                bool hasGear = gear != null && gear.gameObject.activeSelf && gear.parent == s_win.transform;
                float sideW = hasSide ? side.sizeDelta.x : 0f, sideH = hasSide ? side.sizeDelta.y : 0f;
                float gearW = hasGear ? gear.sizeDelta.x : 0f, gearH = hasGear ? gear.sizeDelta.y : 0f;
                float gx = Pad + (hasSide ? sideW + Gap : 0f), gy = TitleH;

                if (hasSide) Put(side, Pad, TitleH);
                Title(gx, gy);
                Put(s_grid, gx, gy);
                s_grid.sizeDelta = new Vector2(GridW, s_gridH);
                if (hasGear) Put(gear, gx, gy + s_gridH + Gap);

                float w = gx + Mathf.Max(GridW, gearW) + Pad;
                float h = Mathf.Max(TitleH + sideH + Pad, gy + s_gridH + (hasGear ? Gap + gearH : 0f) + Pad);
                s_rt.sizeDelta = new Vector2(w, h);

                if (s_title != null)
                {
                    RectTransform tr = s_title.rectTransform;
                    tr.sizeDelta = new Vector2(w, TitleH);
                }
                // 0.124.2: where the chest window would be (its top-left corner); then wherever you dragged the window.
                InventoryGui gui = InventoryGui.instance;
                RectTransform parent = s_rt.parent as RectTransform;
                if (gui != null && gui.m_container != null && parent != null)
                {
                    gui.m_container.GetWorldCorners(s_c);
                    Vector3 topLeft = parent.InverseTransformPoint(s_c[1]);
                    s_rt.anchorMin = s_rt.anchorMax = new Vector2(0.5f, 0.5f);
                    s_rt.pivot = new Vector2(0f, 1f);
                    s_rt.anchoredPosition = new Vector2(topLeft.x, topLeft.y) - parent.rect.center + PanelMover.Offset(Key);
                }
                if (!s_logged) Log();
            }
            catch (Exception e) { VLog.Once("villager-frame-layout", "The villager window couldn't lay itself out: " + e.Message); }
        }

        /// <summary>0.124.2: the villager's name, centred over the window in the game's Norse capitals; what they're doing on its hover.</summary>
        private static void Title(float gx, float gy)
        {
            Villager v = VillagerSide.Current;
            if (s_title == null)
            {
                s_title = UiKit.Title(s_win.transform, "", 0f, 6f, 300f, false);
                s_title.alignment = TextAnchor.MiddleCenter;
                RectTransform tr = s_title.rectTransform;
                tr.anchorMin = tr.anchorMax = new Vector2(0f, 1f);
                tr.pivot = new Vector2(0f, 1f);
                tr.anchoredPosition = new Vector2(0f, -2f);
            }
            string name = v != null ? v.VName : "";
            if (s_title.text != name) s_title.text = name;
            if (v == null) return;
            string level = Leveling.On ? Leveling.Label(v, false) : "";
            HoverHint h = s_title.GetComponent<HoverHint>() ?? s_title.gameObject.AddComponent<HoverHint>();
            s_title.raycastTarget = true;
            string body = (level.Length > 0 ? level + "\n" : "") + VillagerSide.Doing + (GearView.StatsLine.Length > 0 ? "\n" + GearView.StatsLine : "");
            h.Set(v.FullName, body);
        }

        private static void Put(RectTransform r, float x, float y)
        {
            if (r == null) return;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
        }

        private static void Build(Transform parent)
        {
            if (s_win != null) UnityEngine.Object.Destroy(s_win);
            s_win = UiKit.WoodPanel(parent, Key, 0f, 0f, 400f, 300f, false);
            s_title = null;
            GameUi.DressPanel(s_win); // 0.121.0: the chest window's own art
            s_rt = s_win.GetComponent<RectTransform>();
            Image img = s_win.GetComponent<Image>();
            if (img != null) img.raycastTarget = true;
            PanelMover.Attach(s_win, Key, false);
            // 0.124.4: the armor and weight tabs stick out of the window's side, as they do from your own inventory.
            s_armorJut = GameUi.MakeJut(s_rt, false);
            s_weightJut = GameUi.MakeJut(s_rt, true);
        }

        private static GameUi.Jut s_armorJut, s_weightJut;
        public static bool HasJuts => s_win != null && s_armorJut != null;

        /// <summary>0.124.4: the villager's armor and their pack's weight on the tabs at the window's side.</summary>
        public static void SetJuts(string armor, string weight)
        {
            s_armorJut?.Set(armor);
            s_weightJut?.Set(weight);
        }

        // ---------- the chest window: hidden, its grid lent to us ----------

        private static RectTransform s_grid, s_gridParent;
        private static int s_gridSibling;
        private static Vector2 s_gAnchorMin, s_gAnchorMax, s_gPivot, s_gPos, s_gSize;
        private static float s_gridH;
        private static CanvasGroup s_hider;
        private static bool s_hiderAdded, s_hiderRays, s_hiderInteract;
        private static float s_hiderAlpha;
        private static readonly List<Behaviour> s_scrolls = new List<Behaviour>();
        private static bool s_logged;

        private static void Take(InventoryGui gui)
        {
            InventoryGrid grid = gui.m_containerGrid;
            float es = grid.m_elementSpace > 1f ? grid.m_elementSpace : 70f;
            GridW = GearSlots.Width * es;
            s_gridH = GearSlots.PackRows * es;
            if (s_grid != null) return;

            // Hide the chest window: see-through and not catching the mouse, its buttons (and other mods') with it.
            RectTransform pack = gui.m_container;
            s_hider = pack.GetComponent<CanvasGroup>();
            s_hiderAdded = s_hider == null;
            if (s_hiderAdded) s_hider = pack.gameObject.AddComponent<CanvasGroup>();
            s_hiderAlpha = s_hider.alpha; s_hiderRays = s_hider.blocksRaycasts; s_hiderInteract = s_hider.interactable;
            s_hider.alpha = 0f; s_hider.blocksRaycasts = false; s_hider.interactable = false;

            // Lend us its grid. A scroll view round it would keep moving it, so those wait until it's back.
            s_grid = grid.transform as RectTransform;
            s_gridParent = s_grid.parent as RectTransform;
            s_gridSibling = s_grid.GetSiblingIndex();
            s_gAnchorMin = s_grid.anchorMin; s_gAnchorMax = s_grid.anchorMax; s_gPivot = s_grid.pivot;
            s_gPos = s_grid.anchoredPosition; s_gSize = s_grid.sizeDelta;
            s_scrolls.Clear();
            foreach (ScrollRect sr in s_grid.GetComponentsInParent<ScrollRect>(true))
            {
                if (sr.content == null || !(sr.content == s_grid || sr.content.IsChildOf(s_grid))) continue;
                sr.verticalNormalizedPosition = 1f;
                if (sr.enabled) { sr.enabled = false; s_scrolls.Add(sr); }
            }
            foreach (ScrollRect sr in s_grid.GetComponentsInChildren<ScrollRect>(true))
                if (sr.enabled) { sr.verticalNormalizedPosition = 1f; sr.enabled = false; s_scrolls.Add(sr); }
            s_grid.SetParent(s_win.transform, false);
            s_grid.localScale = Vector3.one;
        }

        /// <summary>Puts the grid back in the chest window, shows that again, and hides ours.</summary>
        private static void Close()
        {
            s_open = false;
            if (s_grid != null)
            {
                try
                {
                    if (s_gridParent != null)
                    {
                        s_grid.SetParent(s_gridParent, false);
                        s_grid.SetSiblingIndex(Mathf.Min(s_gridSibling, s_gridParent.childCount - 1));
                    }
                    s_grid.anchorMin = s_gAnchorMin; s_grid.anchorMax = s_gAnchorMax; s_grid.pivot = s_gPivot;
                    s_grid.anchoredPosition = s_gPos; s_grid.sizeDelta = s_gSize;
                }
                catch (Exception e) { VLog.Once("villager-frame-back", "Couldn't put the chest grid back: " + e.Message); }
                foreach (Behaviour b in s_scrolls) if (b != null) b.enabled = true;
                s_scrolls.Clear();
                s_grid = null;
            }
            if (s_hider != null)
            {
                if (s_hiderAdded) UnityEngine.Object.Destroy(s_hider);
                else { s_hider.alpha = s_hiderAlpha; s_hider.blocksRaycasts = s_hiderRays; s_hider.interactable = s_hiderInteract; }
                s_hider = null;
            }
            if (s_win != null && s_win.activeSelf) s_win.SetActive(false);
        }

        /// <summary>Once a game: where the parts ended up, so a layout that goes wrong on someone's screen can be read from the log.</summary>
        private static void Log()
        {
            s_logged = true;
            string R(RectTransform r) => r == null ? "none" : $"{r.name} at {r.anchoredPosition} size {r.sizeDelta} active {r.gameObject.activeInHierarchy}";
            Plugin.Log.LogInfo($"Villager window: {R(s_rt)}; grid {R(s_grid)}; settings {R(VillagerSide.Rect)}; gear {R(GearView.Rect)}");
        }
    }
}
