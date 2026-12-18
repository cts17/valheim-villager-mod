using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.117.0: Esc closes every Villagers window that's open (the settlement panel, a villager's panel, the shop, the
    /// quest board, the villager list, a building sign's window, a building's list and the companion wheel), and stops
    /// setting a patrol route, without the game's menu opening on the same press. With none of ours open, Esc does what
    /// it always does.
    /// </summary>
    [HarmonyPatch(typeof(Menu), "Update")]
    internal static class EscCloses
    {
        private static int s_frame = -1;

        [HarmonyPrefix]
        private static bool Prefix()
        {
            // 0.121.1: not Menu.IsVisible or TextInput.IsVisible: Jötunn makes both say yes while our window blocks the
            // game's input, so Esc never closed anything of ours.
            if (GameMenuUp() || !Pressed()) return true;
            if (s_frame == Time.frameCount) return false; // already handled this press
            if (global::Console.IsVisible() || TextBoxUp() || (Chat.instance != null && Chat.instance.HasFocus())) return true;
            bool any = CloseAll();
            if (Patrol.Editing && Player.m_localPlayer != null) { Patrol.StartOrCancel(Player.m_localPlayer, null); any = true; }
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

        private static bool TextBoxUp()
        {
            TextInput t = TextInput.instance;
            return t != null && t.m_panel != null && t.m_panel.gameObject.activeInHierarchy;
        }

        /// <summary>0.118.0: the close key (CloseWindowsKey, Esc by default).</summary>
        private static bool Pressed()
        {
            KeyboardShortcut k = VillagerConfig.CloseWindowsKey.Value;
            if (k.MainKey == KeyCode.None) return false;
            if (k.MainKey == KeyCode.Escape && !k.Modifiers.Any()) return ZInput.GetKeyDown(KeyCode.Escape);
            return k.IsDown();
        }

        /// <summary>Closes every Villagers window that's open. True when one was.</summary>
        internal static bool CloseAll()
        {
            bool any = SettlementPanel.IsOpen || VillagerPanel.IsOpen || TradeWindow.IsOpen || QuestWindow.IsOpen || RosterWindow.IsOpen
                       || BuildingWindow.IsOpen || KeepListWindow.IsOpen || CompanionWheel.IsOpen || CommandsWindow.IsOpen || SongWindow.IsOpen
                       || SpecWindow.IsOpen || LooksWindow.IsOpen || CampWindow.IsOpen || PrestigeWindow.IsOpen;
            if (!any) return false;
            SettlementPanel.Close();
            VillagerPanel.Close();
            TradeWindow.Close();
            QuestWindow.Close();
            RosterWindow.Close();
            BuildingWindow.Close();
            KeepListWindow.Close();
            CompanionWheel.Close();
            CommandsWindow.Close(); // 0.118.0
            SongWindow.Close(); // 0.121.0: the Close buttons are gone, so Esc closes every window
            SpecWindow.Close(); // 0.124.0
            LooksWindow.Close(); // 0.126.0
            CampWindow.Close();
            PrestigeWindow.Close();
            return true;
        }
    }
}
