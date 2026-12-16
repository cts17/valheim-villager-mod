using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Villagers
{
    /// <summary>
    /// 0.118.0: a villager's pack window can be dragged too. The pack opens in the game's own chest window, which never
    /// moves, so this sits on that window: while a villager's pack is open, drag the window by its frame or title (not
    /// by a slot, so moving items works as before) and it stays there for the next pack you open. Chests still open in
    /// their usual place: the window goes back when a chest is open, and comes out again for a pack. Kept with the other
    /// panels (PanelPositions), and villager_panels_reset puts it back too.
    /// </summary>
    internal class PackWindowMover : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const string Key = "VLG_VillagerPack";

        private static readonly FieldInfo f_container = AccessTools.Field(typeof(InventoryGui), "m_currentContainer");

        private RectTransform m_rt;
        private Vector2 m_applied; // the offset this window has from where the game (or another mod) put it
        private bool m_dragging;

        internal static void Ensure(InventoryGui gui)
        {
            if (gui == null || gui.m_container == null) return;
            GameObject go = gui.m_container.gameObject;
            if (go.GetComponent<PackWindowMover>() == null) go.AddComponent<PackWindowMover>().m_rt = gui.m_container;
        }

        private static bool PackOpen()
        {
            InventoryGui gui = InventoryGui.instance;
            if (gui == null || !InventoryGui.IsVisible() || f_container == null) return false;
            Container c = f_container.GetValue(gui) as Container;
            return c != null && c.GetComponent<VillagerPack>() != null;
        }

        private void LateUpdate()
        {
            if (m_rt == null || m_dragging) return;
            Vector2 want = PackOpen() ? PanelMover.Offset(Key) : Vector2.zero;
            if ((want - m_applied).sqrMagnitude < 0.01f) return;
            m_rt.anchoredPosition += want - m_applied;
            m_applied = want;
        }

        private bool OverSlot(PointerEventData e)
        {
            GameObject hit = e.pointerPressRaycast.gameObject;
            InventoryGui gui = InventoryGui.instance;
            if (hit == null || gui == null) return false;
            Transform grid = gui.m_containerGrid != null ? gui.m_containerGrid.transform : null;
            return grid != null && hit.transform.IsChildOf(grid);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || m_rt == null || !PackOpen() || OverSlot(e)) return;
            m_dragging = true;
        }

        public void OnDrag(PointerEventData e)
        {
            if (!m_dragging) return;
            RectTransform parent = m_rt.parent as RectTransform;
            if (parent == null) return;
            Camera cam = e.pressEventCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, cam, out Vector2 now)) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position - e.delta, cam, out Vector2 before)) return;
            Vector2 d = now - before;
            if (d.sqrMagnitude < 0.0001f) return;
            m_rt.anchoredPosition += d;
            m_applied += d;
            PanelMover.Add(Key, d);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!m_dragging) return;
            m_dragging = false;
            PanelMover.SaveNow();
        }

        [HarmonyPatch(typeof(InventoryGui), "Awake")]
        private static class InventoryGui_Awake_PackMover
        {
            private static void Postfix(InventoryGui __instance)
            {
                try { Ensure(__instance); }
                catch (Exception ex) { VLog.Once("pack-mover", "Couldn't make the pack window movable: " + ex.Message); }
            }
        }
    }
}
