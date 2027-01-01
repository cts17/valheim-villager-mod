using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Esc closes every Villagers window that's open, then stops setting a patrol route, without the game's menu
    /// opening on the same press. With none of ours open, Esc does what it always does.
    /// </summary>
    [HarmonyPatch(typeof(Menu), "Update")]
    internal static class EscCloses
    {
        private static int s_frame = -1;

        [HarmonyPrefix]
        private static bool Prefix()
        {
            // not Menu.IsVisible or TextInput.IsVisible: Jötunn makes both say yes while our window blocks the
            // game's input, so Esc never closed anything of ours.
            if (GameMenuUp() || !Pressed()) return true;
            if (s_frame == Time.frameCount) return false; // already handled this press
            if (global::Console.IsVisible() || TextBoxUp() || (Chat.instance != null && Chat.instance.HasFocus())) return true;
            if (KitWindows.StopTyping()) { s_frame = Time.frameCount; return false; } // out of the search box first
            bool any = OpenWindows.CloseAll();
            if (CompanionWheel.IsOpen) { CompanionWheel.Close(); any = true; }
            if (Patrol.Editing && Player.m_localPlayer != null) { Patrol.StartOrCancel(Player.m_localPlayer, null); any = true; }
            if (PlanPlacer.On) { PlanPlacer.Stop(); any = true; }
            if (!any) return true;
            s_frame = Time.frameCount;
            return false;
        }

        private static bool GameMenuUp()
        {
            Menu m = Menu.instance;
            if (m == null) return false;
            return (m.m_root != null && m.m_root.gameObject.activeInHierarchy) || m.m_settingsInstance != null;
        }

        /// <summary>The game's text box is really up (a sign, a portal's name), whatever Jötunn says.</summary>
        internal static bool TextBoxUp()
        {
            TextInput t = TextInput.instance;
            return t != null && t.m_panel != null && t.m_panel.gameObject.activeInHierarchy;
        }

        /// <summary>The close key (CloseWindowsKey, Esc by default).</summary>
        private static bool Pressed()
        {
            KeyboardShortcut k = VillagerConfig.CloseWindowsKey.Value;
            if (k.MainKey == KeyCode.None) return false;
            if (k.MainKey == KeyCode.Escape && !k.Modifiers.Any()) return ZInput.GetKeyDown(KeyCode.Escape);
            return k.IsDown();
        }
    }
}
