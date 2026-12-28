using System;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Builds the companion wheel ahead of time, hidden, a few seconds after the local player spawns, so neither the
    /// spawn nor its first use stutters. Only with BuildWindowsOnce and PrebuildWindows on. Stops trying after three failures.
    /// </summary>
    internal static class WindowCache
    {
        private static float s_next;
        private static int s_fails;

        /// <summary>Every frame from the plugin.</summary>
        public static void Tick()
        {
            if (!VillagerConfig.UiBuildOnce.Value || !VillagerConfig.UiPrebuild.Value || s_fails >= 3) return;
            Player p = Player.m_localPlayer;
            if (p == null) { s_next = Time.unscaledTime + 3f; return; }
            if (Time.unscaledTime < s_next) return;
            s_next = Time.unscaledTime + 4f;
            if (CompanionWheel.IsOpen || OpenWindows.Any) return;
            try
            {
                if (VillagerConfig.CompanionWheel.Value && !CompanionWheel.IsBuilt) { CompanionWheel.Prewarm(); if (!CompanionWheel.IsBuilt) s_fails++; return; }
            }
            catch (Exception e)
            {
                s_fails++;
                VLog.Once("ui-prebuild", "Couldn't build the companion wheel ahead of time: " + e.Message);
            }
        }

        /// <summary>For WorldReset: start over (a new world builds them again).</summary>
        public static void Reset() { s_fails = 0; s_next = 0f; }
    }
}
