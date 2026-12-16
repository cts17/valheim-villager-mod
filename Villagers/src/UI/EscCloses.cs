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
            if (Menu.IsVisible() || !ZInput.GetKeyDown(KeyCode.Escape)) return true;
            if (s_frame == Time.frameCount) return false; // already handled this press
            if (global::Console.IsVisible() || TextInput.IsVisible() || (Chat.instance != null && Chat.instance.HasFocus())) return true;
            bool any = CloseAll();
            if (Patrol.Editing && Player.m_localPlayer != null) { Patrol.StartOrCancel(Player.m_localPlayer, null); any = true; }
            if (!any) return true;
            s_frame = Time.frameCount;
            return false;
        }

        /// <summary>Closes every Villagers window that's open. True when one was.</summary>
        internal static bool CloseAll()
        {
            bool any = SettlementPanel.IsOpen || VillagerPanel.IsOpen || TradeWindow.IsOpen || QuestWindow.IsOpen || RosterWindow.IsOpen
                       || BuildingWindow.IsOpen || KeepListWindow.IsOpen || CompanionWheel.IsOpen;
            if (!any) return false;
            SettlementPanel.Close();
            VillagerPanel.Close();
            TradeWindow.Close();
            QuestWindow.Close();
            RosterWindow.Close();
            BuildingWindow.Close();
            KeepListWindow.Close();
            CompanionWheel.Close();
            return true;
        }
    }
}
