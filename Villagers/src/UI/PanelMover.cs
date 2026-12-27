using System;
using System.Collections.Generic;
using System.Globalization;
using Jotunn.Entities;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Villagers
{
    /// <summary>
    /// Every Villagers panel can be dragged by its background, and stays where you put it. Other mods (Extended
    /// Player Inventory, Quick Slots and the like) push the inventory and the HUD about, so a panel placed beside them can
    /// end up off screen: drag it back, and the place is kept for next time.
    ///
    /// Each panel has a key (its name). The offset from where the mod would put it is kept per key in this computer's own
    /// settings for the game (PlayerPrefs). A config file is no place for it: a mod manager that updates or syncs a profile
    /// writes over those. An offset holds whatever the screen size. A panel that would still be off the screen, even in part,
    /// is pulled back onto it every frame (without changing what's saved, so it goes back if the other mod goes).
    ///
    /// Dragging starts anywhere on the panel that doesn't take a drag itself: a scroll list scrolls and a slider slides as
    /// before. Reset: vlg_panels_reset in the console, or ResetPanelPositions in the config.
    /// </summary>
    internal class PanelMover : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public string Key = "";

        private RectTransform m_rt;
        private bool m_dragging;

        private static readonly Dictionary<string, Vector2> s_offsets = new Dictionary<string, Vector2>(StringComparer.Ordinal);
        private static readonly List<PanelMover> s_live = new List<PanelMover>();
        private const string Pref = "VLG_PanelPositions";
        private static bool s_loaded;
        private static readonly Vector3[] s_corners = new Vector3[4], s_rootCorners = new Vector3[4];

        // ---------- attaching ----------

        /// <summary>
        /// Makes a panel movable under this key. With applyNow, the saved offset is added to where it stands now (a window
        /// placed once); without, the panel's own placing adds Offset(key) every frame (a panel that follows the inventory).
        /// </summary>
        public static PanelMover Attach(GameObject go, string key, bool applyNow)
        {
            if (go == null) return null;
            PanelMover m = go.GetComponent<PanelMover>();
            if (m == null) m = go.AddComponent<PanelMover>();
            m.Key = key ?? go.name;
            m.m_rt = go.GetComponent<RectTransform>();
            if (applyNow && m.m_rt != null) m.m_rt.anchoredPosition += Offset(m.Key);
            return m;
        }

        /// <summary>How far the player has moved this panel from where the mod puts it.</summary>
        public static Vector2 Offset(string key)
        {
            Load();
            return key != null && s_offsets.TryGetValue(key, out Vector2 v) ? v : Vector2.zero;
        }

        private void OnEnable() { if (!s_live.Contains(this)) s_live.Add(this); }
        private void OnDisable() { if (m_dragging) { m_dragging = false; Save(); } s_live.Remove(this); }

        // ---------- dragging ----------

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || m_rt == null) return;
            m_dragging = true;
        }

        public void OnDrag(PointerEventData e)
        {
            if (!m_dragging || m_rt == null) return;
            RectTransform parent = m_rt.parent as RectTransform;
            if (parent == null) return;
            Camera cam = e.pressEventCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, cam, out Vector2 now)) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position - e.delta, cam, out Vector2 before)) return;
            Vector2 d = now - before;
            if (d.sqrMagnitude < 0.0001f) return;
            // only as far as it really goes: a place past the screen's edge isn't one to remember
            Vector2 from = m_rt.anchoredPosition;
            m_rt.anchoredPosition = from + d;
            KeepOnScreen(m_rt);
            d = m_rt.anchoredPosition - from;
            Load();
            s_offsets[Key] = Offset(Key) + d;
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!m_dragging) return;
            m_dragging = false;
            Save();
        }

        // ---------- kept on screen ----------

        private void LateUpdate()
        {
            if (m_rt == null || m_dragging) return;
            try { KeepOnScreen(m_rt); }
            catch (Exception ex) { VLog.Once("panel-clamp", "Couldn't keep a panel on screen: " + ex.Message); }
        }

        /// <summary>Moves the panel the least it takes to be wholly on the screen (its top left when it's bigger).</summary>
        internal static void KeepOnScreen(RectTransform rt)
        {
            RectTransform root = UiKit.Root as RectTransform;
            if (root == null || rt == null) return;
            rt.GetWorldCorners(s_corners);       // 0 bottom left, 2 top right
            root.GetWorldCorners(s_rootCorners);
            float dx = 0f, dy = 0f;
            float minX = s_corners[0].x, maxX = s_corners[2].x, minY = s_corners[0].y, maxY = s_corners[2].y;
            float rMinX = s_rootCorners[0].x, rMaxX = s_rootCorners[2].x, rMinY = s_rootCorners[0].y, rMaxY = s_rootCorners[2].y;
            if (rMaxX - rMinX < 1f || rMaxY - rMinY < 1f) return;
            if (maxX - minX >= rMaxX - rMinX) dx = rMinX - minX;
            else if (minX < rMinX) dx = rMinX - minX;
            else if (maxX > rMaxX) dx = rMaxX - maxX;
            if (maxY - minY >= rMaxY - rMinY) dy = rMaxY - maxY;
            else if (maxY > rMaxY) dy = rMaxY - maxY;
            else if (minY < rMinY) dy = rMinY - minY;
            if (Mathf.Abs(dx) < 0.5f && Mathf.Abs(dy) < 0.5f) return;
            rt.position += new Vector3(dx, dy, 0f);
        }

        // ---------- saved places ----------

        private static void Load()
        {
            if (s_loaded) return;
            s_loaded = true;
            string text = PlayerPrefs.GetString(Pref, "");
            foreach (string part in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string[] xy = part.Substring(eq + 1).Split(',');
                if (xy.Length != 2
                    || !float.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
                    || !float.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)) continue;
                s_offsets[part.Substring(0, eq).Trim()] = new Vector2(x, y);
            }
        }

        private static void Save()
        {
            var parts = new List<string>();
            foreach (var kv in s_offsets)
            {
                if (kv.Value.sqrMagnitude < 0.25f) continue;
                parts.Add(kv.Key + "=" + kv.Value.x.ToString("0", CultureInfo.InvariantCulture) + "," + kv.Value.y.ToString("0", CultureInfo.InvariantCulture));
            }
            PlayerPrefs.SetString(Pref, string.Join(";", parts));
            PlayerPrefs.Save(); // now, not when the game closes (it may crash first)
        }

        /// <summary>Moves a key's saved offset by d (for a panel the game owns, like the pack window).</summary>
        internal static void Add(string key, Vector2 d)
        {
            Load();
            s_offsets[key] = Offset(key) + d;
        }

        internal static void SaveNow() => Save();

        /// <summary>Every panel back where the mod puts it.</summary>
        public static void ResetAll()
        {
            Load();
            foreach (PanelMover m in s_live.ToArray())
            {
                if (m == null || m.m_rt == null) continue;
                if (s_offsets.TryGetValue(m.Key, out Vector2 v)) m.m_rt.anchoredPosition -= v;
            }
            s_offsets.Clear();
            Save();
        }
    }

    /// <summary>Vlg_panels_reset puts every Villagers panel back where the mod puts it.</summary>
    internal class ResetPanelsCommand : ConsoleCommand
    {
        public override string Name => "vlg_panels_reset";
        public override string Help => "Puts every Villagers panel you've dragged back in its usual place.";

        public override void Run(string[] args)
        {
            PanelMover.ResetAll();
            global::Console.instance.Print("Every Villagers panel is back in its usual place.");
        }
    }
}
