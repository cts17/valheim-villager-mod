using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.121.0: pieces borrowed from the game's own inventory screen, so our windows look like it: the item tooltip
    /// box, the item slot and the panel's background art. Each is found on the open inventory screen the first time
    /// it's wanted and kept. When one can't be found (a game update renamed it, or a UI mod replaced it) the caller
    /// gets null and draws its own, as before; the log says so once.
    /// The slot's text pieces are TextMeshPro, which this mod doesn't reference, so they're set by reflection.
    /// </summary>
    internal static class GameUi
    {
        private static GameObject s_tooltip, s_slot;
        private static Image s_panel;
        private static bool s_triedTooltip, s_triedSlot, s_triedPanel;

        private static InventoryGrid Grid()
        {
            InventoryGui gui = InventoryGui.instance;
            if (gui == null) return null;
            if (gui.m_playerGrid != null && gui.m_playerGrid.m_elementPrefab != null) return gui.m_playerGrid;
            return gui.m_containerGrid;
        }

        /// <summary>The game's tooltip box (the one items show in the inventory), or null.</summary>
        public static GameObject TooltipPrefab
        {
            get
            {
                if (s_tooltip != null) return s_tooltip;
                try
                {
                    InventoryGrid grid = Grid();
                    UITooltip t = grid != null && grid.m_elementPrefab != null ? grid.m_elementPrefab.GetComponent<UITooltip>() : null;
                    if (t != null) s_tooltip = t.m_tooltipPrefab;
                    if (s_tooltip == null && InventoryGui.instance != null)
                        foreach (UITooltip u in InventoryGui.instance.GetComponentsInChildren<UITooltip>(true))
                            if (u != null && u.m_tooltipPrefab != null) { s_tooltip = u.m_tooltipPrefab; break; }
                }
                catch (Exception e) { VLog.Once("game-tooltip", "Couldn't find the game's tooltip, using our own: " + e.Message); }
                if (s_tooltip == null && InventoryGui.instance != null && !s_triedTooltip)
                {
                    s_triedTooltip = true;
                    VLog.Once("game-tooltip-none", "The game's tooltip wasn't found; hover text uses our own box");
                }
                return s_tooltip;
            }
        }

        /// <summary>The game's inventory slot (frame, icon, amount, quality, durability bar), or null.</summary>
        public static GameObject SlotPrefab
        {
            get
            {
                if (s_slot != null) return s_slot;
                try { s_slot = Grid()?.m_elementPrefab; }
                catch (Exception e) { VLog.Once("game-slot", "Couldn't find the game's item slot, using our own: " + e.Message); }
                if (s_slot == null && InventoryGui.instance != null && !s_triedSlot)
                {
                    s_triedSlot = true;
                    VLog.Once("game-slot-none", "The game's item slot wasn't found; item cells use our own");
                }
                return s_slot;
            }
        }

        /// <summary>The background of the game's chest window: the art our windows are drawn with. Null when not found.</summary>
        public static Image PanelArt
        {
            get
            {
                if (s_panel != null) return s_panel;
                if (s_triedPanel) return null;
                InventoryGui gui = InventoryGui.instance;
                if (gui == null || gui.m_container == null) return null;
                s_triedPanel = true;
                try
                {
                    Image own = gui.m_container.GetComponent<Image>();
                    if (Usable(own)) s_panel = own;
                    else
                        foreach (Transform ch in gui.m_container)
                        {
                            Image img = ch.GetComponent<Image>();
                            string n = ch.name.ToLowerInvariant();
                            if (Usable(img) && (n.Contains("bkg") || n.Contains("background") || n.Contains("panel"))) { s_panel = img; break; }
                        }
                }
                catch (Exception e) { VLog.Once("game-panel", "Couldn't read the chest window's art: " + e.Message); }
                if (s_panel == null) VLog.Once("game-panel-none", "The chest window's background wasn't found; windows keep Jötunn's wood panel");
                return s_panel;
            }
        }

        private static bool Usable(Image img) => img != null && img.sprite != null && img.color.a > 0.2f;

        /// <summary>Draws a window's background with the chest window's art, when that was found.</summary>
        public static void DressPanel(GameObject go)
        {
            Image img = go != null ? go.GetComponent<Image>() : null;
            Image art = PanelArt;
            if (img == null || art == null) return;
            img.sprite = art.sprite;
            img.type = art.type;
            img.color = new Color(art.color.r, art.color.g, art.color.b, Mathf.Max(art.color.a, 0.9f));
            img.pixelsPerUnitMultiplier = art.pixelsPerUnitMultiplier;
            img.fillCenter = true;
        }

        /// <summary>Puts a tooltip in the game's own box on a part that takes the mouse. Single-line text shows as the body.</summary>
        public static bool SetTooltip(GameObject go, string topic, string text)
        {
            GameObject prefab = TooltipPrefab;
            if (go == null || prefab == null) return false;
            UITooltip t = go.GetComponent<UITooltip>();
            if (t == null) t = go.AddComponent<UITooltip>();
            if (t.m_tooltipPrefab == null) t.m_tooltipPrefab = prefab;
            t.m_topic = topic ?? "";
            t.m_text = text ?? "";
            bool any = t.m_topic.Length > 0 || t.m_text.Length > 0;
            if (t.enabled != any) t.enabled = any;
            return true;
        }

        private static MethodInfo s_hide;
        private static bool s_hideLooked;

        /// <summary>Hides the game's tooltip, whoever showed it (when one of our windows closes).</summary>
        public static void HideTooltip()
        {
            try
            {
                if (!s_hideLooked) { s_hideLooked = true; s_hide = typeof(UITooltip).GetMethod("HideTooltip", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static); }
                if (s_hide != null && s_hide.GetParameters().Length == 0) s_hide.Invoke(null, null);
            }
            catch { }
        }

        // ---------- TextMeshPro by reflection ----------

        /// <summary>The TextMeshPro text on a child (or the part itself), or null.</summary>
        public static Component Tmp(Transform t)
        {
            if (t == null) return null;
            foreach (Component c in t.GetComponents<Component>())
                if (c != null && c.GetType().Name.StartsWith("TextMeshPro", StringComparison.Ordinal)) return c;
            return null;
        }

        public static void SetTmp(Component tmp, string s)
        {
            if (tmp == null) return;
            try
            {
                PropertyInfo p = tmp.GetType().GetProperty("text");
                if (p != null && !Equals(p.GetValue(tmp, null), s)) p.SetValue(tmp, s ?? "", null);
            }
            catch { }
        }

        public static void SetTmpColor(Component tmp, Color c)
        {
            if (tmp == null) return;
            try { tmp.GetType().GetProperty("color")?.SetValue(tmp, c, null); } catch { }
        }

        /// <summary>Calls a method with one argument by name (the game's GuiBar has SetValue and SetColor).</summary>
        public static void Call(Component c, string method, object arg)
        {
            if (c == null) return;
            try { c.GetType().GetMethod(method, new[] { arg.GetType() })?.Invoke(c, new[] { arg }); } catch { }
        }
    }
}
