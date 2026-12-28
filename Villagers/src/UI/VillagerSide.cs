using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// While a villager's pack is open: whose it is, and their own window (VillagerPanel) beside it, where the game's
    /// crafting window stands. The crafting window is hidden for that time, since nothing can be crafted into a pack.
    ///
    /// A settlement's chest has its own panel there in the same way (ChestPanel).
    ///
    /// A button there that needs the world or another window closes the inventory first, then does its part once that has
    /// gone (AfterClosing).
    /// </summary>
    internal static class VillagerSide
    {
        private static readonly FieldInfo f_container = AccessTools.Field(typeof(InventoryGui), "m_currentContainer");

        private static Villager s_v;
        private static VillagerPack s_pack;
        private static readonly Vector3[] s_c = new Vector3[4];

        private static CanvasGroup s_hider;
        private static bool s_added, s_rays, s_interact;
        private static float s_alpha;

        private static Action s_after;
        private static float s_afterUntil;

        /// <summary>The villager whose pack is open, else null.</summary>
        internal static Villager Current => s_v;

        /// <summary>From Plugin.Update on your own game, after GearView.Tick.</summary>
        public static void Tick(Player p)
        {
            try { TickInner(p); }
            catch (Exception e)
            {
                VLog.Once("villager-side", "The villager's window couldn't stand beside their pack: " + e.Message);
                Leave();
            }
            RunAfter();
        }

        private static void TickInner(Player p)
        {
            InventoryGui gui = InventoryGui.instance;
            VillagerPack pack = null;
            Container open = gui != null && f_container != null && InventoryGui.IsVisible() ? f_container.GetValue(gui) as Container : null;
            if (open) pack = open.GetComponent<VillagerPack>();
            if (open == null || gui.m_container == null || gui.m_crafting == null) { s_plain = null; Leave(); return; }
            if (pack == null || !pack.IsValid) { ChestSide(gui, open); return; }

            if (pack != s_pack) { Leave(); s_pack = pack; }
            if (s_v == null || !s_v.IsValid) s_v = Net.Find<Villager>(pack.VillagerId);
            if (s_v == null || !s_v.IsValid || !s_v.IsMine(p) || s_v.CurrentMode == Villager.Mode.Wild) { Leave(); return; }

            RectTransform host = gui.m_container.parent as RectTransform;
            if (host == null) return;
            if (!VillagerPanel.IsBeside || VillagerPanel.Of != s_v)
            {
                if (VillagerPanel.OpenBeside(s_v, host) == null) return;
            }
            HideCrafting(gui);
            Place(gui, host, VillagerPanel.BesideRect, VillagerPanel.BesideKey);
        }

        private static Container s_plain; // the chest you'd rather craft beside

        /// <summary>A settlement's chest is open: who it's for, what goes in, beside it.</summary>
        private static void ChestSide(InventoryGui gui, Container c)
        {
            if (c == s_plain || !ChestLabels.CanLabel(c)) { Leave(); return; }
            RectTransform host = gui.m_container.parent as RectTransform;
            if (host == null) return;
            if (ChestPanel.Of != c)
            {
                Leave();
                if (ChestPanel.OpenBeside(c, host) == null) { s_plain = c; return; }
            }
            HideCrafting(gui);
            Place(gui, host, ChestPanel.Rect, ChestPanel.Key);
        }

        /// <summary>The game's crafting window comes back for as long as this chest stays open.</summary>
        internal static void CraftBeside(Container c) { s_plain = c; Leave(); }

        /// <summary>The window's top left corner on the crafting window's, then wherever you dragged it.</summary>
        private static void Place(InventoryGui gui, RectTransform host, RectTransform w, string key)
        {
            if (w == null) return;
            gui.m_crafting.GetWorldCorners(s_c);
            Vector3 at = host.InverseTransformPoint(s_c[1]);
            w.anchorMin = w.anchorMax = new Vector2(0.5f, 0.5f);
            w.pivot = new Vector2(0f, 1f);
            w.anchoredPosition = new Vector2(at.x, at.y) - host.rect.center + PanelMover.Offset(key);
        }

        private static void HideCrafting(InventoryGui gui)
        {
            if (s_hider != null) return;
            GameObject go = gui.m_crafting.gameObject;
            s_hider = go.GetComponent<CanvasGroup>();
            s_added = s_hider == null;
            if (s_added) s_hider = go.AddComponent<CanvasGroup>();
            s_alpha = s_hider.alpha; s_rays = s_hider.blocksRaycasts; s_interact = s_hider.interactable;
            s_hider.alpha = 0f; s_hider.blocksRaycasts = false; s_hider.interactable = false;
        }

        private static void Leave()
        {
            s_v = null;
            s_pack = null;
            if (VillagerPanel.IsBeside) VillagerPanel.Close();
            ChestPanel.Close();
            if (s_hider == null) return;
            if (s_added) UnityEngine.Object.Destroy(s_hider);
            else { s_hider.alpha = s_alpha; s_hider.blocksRaycasts = s_rays; s_hider.interactable = s_interact; }
            s_hider = null;
        }

        /// <summary>Closes the inventory, then does the step once it has gone (a window opened at once would close with it).</summary>
        internal static void AfterClosing(Action a)
        {
            s_after = a;
            s_afterUntil = Time.unscaledTime + 1.5f;
            if (InventoryGui.instance != null) InventoryGui.instance.Hide();
        }

        private static void RunAfter()
        {
            if (s_after == null) return;
            if (Time.unscaledTime > s_afterUntil) { s_after = null; return; }
            if (InventoryGui.IsVisible()) return;
            Action a = s_after;
            s_after = null;
            try { a(); }
            catch (Exception e) { Plugin.Log.LogWarning("Villagers: a button in a villager's window failed: " + e); }
        }
    }
}
