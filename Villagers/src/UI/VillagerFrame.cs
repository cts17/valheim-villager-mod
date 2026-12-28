using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// A villager's open pack, as a window of its own under your inventory: their pack, what they wear, what they use
    /// first (GearView). Their own window (VillagerPanel) stands at the right of it.
    ///
    /// While it's open the game's chest window is hidden (so no other mod's chest buttons show on it) and its item grid is
    /// lent to this one. The game still runs the pack as a container (who has it open, saving, dragging items,
    /// shift-click). Everything goes back as it was when anything else opens or the inventory closes. Drag the window by
    /// its background; it's kept on screen.
    /// </summary>
    internal static class VillagerFrame
    {
        public const float Gap = 6f, Pad = 16f;
        private const float TitleH = 52f, StackW = 130f;
        private static RectTransform s_stack;
        private static Text s_title;
        private const string Key = "VLG_VillagerWindow";

        private static readonly FieldInfo f_container = AccessTools.Field(typeof(InventoryGui), "m_currentContainer");
        private static GameObject s_win;
        private static RectTransform s_rt;
        private static bool s_open;
        private static readonly Vector3[] s_c = new Vector3[4];

        /// <summary>The window, for the gear under the pack, while a villager's pack is open; else null.</summary>
        public static Transform Root => s_open && s_win != null ? s_win.transform : null;

        /// <summary>The width of the pack grid in the window (for the gear strip under it).</summary>
        public static float GridW { get; private set; }

        /// <summary>From Plugin.Update, before GearView.Tick: opens or closes the window and moves the grid.</summary>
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
            // only while the pack is ours: once another game has it, what you move in this window isn't saved
            InventoryGui gui = InventoryGui.instance;
            bool open = gui != null && gui.m_container != null && gui.m_containerGrid != null && f_container != null
                        && InventoryGui.IsVisible() && f_container.GetValue(gui) is Container c && c != null && c.GetComponent<VillagerPack>() is VillagerPack vp && vp != null && vp.OwnedHere;
            if (!open)
            {
                // once per kind of container, why it didn't get the villager window (for the log).
                if (gui != null && f_container != null && InventoryGui.IsVisible() && f_container.GetValue(gui) is Container oc && oc != null
                    && (oc.GetComponent<VillagerPack>() != null || oc.GetComponentInParent<Villager>() != null))
                    VLog.Once("villager-frame-skip-" + oc.name, $"Villager window: not used for {oc.name} (pack {oc.GetComponent<VillagerPack>() != null}, "
                        + $"chest window {gui.m_container != null}, grid {gui.m_containerGrid != null})");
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
            if (AutoStore.KeyDown) PackStacking.IntoOpen(VillagerSide.Current);
        }

        /// <summary>From Plugin.Update, after GearView.Tick: places the parts and sizes the window.</summary>
        public static void Layout()
        {
            if (!s_open || s_win == null || s_grid == null) return;
            try
            {
                RectTransform gear = GearView.Rect;
                bool hasGear = gear != null && gear.parent == s_win.transform;
                Put(s_grid, Pad, TitleH);
                s_grid.sizeDelta = new Vector2(GridW, s_gridH);
                if (hasGear) Put(gear, Pad, TitleH + s_gridH + Gap);
                float w = Pad + Mathf.Max(GridW, hasGear ? gear.sizeDelta.x : 0f) + Pad;
                s_rt.sizeDelta = new Vector2(w, TitleH + s_gridH + (hasGear ? Gap + gear.sizeDelta.y : 0f) + Pad);

                Title(w);
                // where the chest window would be (its top-left corner); then wherever you dragged the window.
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
            }
            catch (Exception e) { VLog.Once("villager-frame-layout", "The villager window couldn't lay itself out: " + e.Message); }
        }

        /// <summary>Whose pack it is, and the button that fills up the stacks they have.</summary>
        private static void Title(float w)
        {
            if (s_title == null)
            {
                s_title = KitLook.Words(s_win.transform, 26, KitLook.Title);
                s_title.font = UiKit.TitleFont;
                s_stack = (RectTransform)UiKit.Btn(s_win.transform, "Place stacks", 0f, 0f, StackW, 32f, () => PackStacking.IntoOpen(VillagerSide.Current)).transform;
                s_stack.gameObject.AddComponent<HoverHint>().Set("Place stacks", "Tops up their stacks. Hotbar, favorites, worn gear stay");
            }
            Villager v = VillagerSide.Current;
            KitLook.Say(s_title, v != null ? v.VName + "'s pack" : "Their pack");
            UiKit.Place(s_title.gameObject, Pad + 4f, 12f, w - 2f * Pad - StackW - 12f, 34f);
            Put(s_stack, w - Pad - StackW, 13f);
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
            s_stack = null;
            GameUi.DressPanel(s_win); // the chest window's own art
            s_rt = s_win.GetComponent<RectTransform>();
            Image img = s_win.GetComponent<Image>();
            if (img != null) img.raycastTarget = true;
            PanelMover.Attach(s_win, Key, false);
            // the armor and weight tabs stick out of the window's side, as they do from your own inventory.
            s_armorJut = GameUi.MakeJut(s_rt, false);
            s_weightJut = GameUi.MakeJut(s_rt, true);
        }

        private static GameUi.Jut s_armorJut, s_weightJut;

        /// <summary>The villager's armor and their pack's weight on the tabs at the window's side.</summary>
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
    }
}
