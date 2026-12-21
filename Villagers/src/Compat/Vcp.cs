using System;
using System.Reflection;

namespace Villagers
{
    /// <summary>
    /// Valheim Community Patch (VCP), as a soft dependency, through its public mod API (ValheimCommunityPatch.APIReceiver,
    /// whose methods VCP promises never to rename or change). No reference to its DLL and nothing of its code.
    ///
    /// VCP's "Zone Diff Removal" fix decides what the game unloads from a zone index round the game's own position. A kept
    /// settlement is somewhere else, so on the game that keeps settlements running (KeepLoaded's own loading) it could unload
    /// what KeepLoaded keeps. The first time KeepLoaded loads a settlement itself, that one fix is turned off for the rest of
    /// the session through VCP's API (VCP logs it; its config file is not changed). Config KeepLoadedVcp turns this off.
    /// With Oris Networking's Server-Side Simulation on, Oris turns it off itself.
    /// </summary>
    internal static class Vcp
    {
        private const string ReceiverType = "ValheimCommunityPatch.APIReceiver";
        private const string ZoneDiffRemoval = "ZoneDiffRemovalPatch";
        private const int StateActive = 1; // VCP: applied and running

        private static bool s_done;

        /// <summary>Once per game: VCP's Zone Diff Removal stands down while KeepLoaded loads settlements itself.</summary>
        public static void KeepLoadedStarts()
        {
            if (s_done) return;
            s_done = true;
            if (!VillagerConfig.KeepLoadedVcp.Value) return;
            try
            {
                Type t = HarmonyLib.AccessTools.TypeByName(ReceiverType);
                if (t == null) return;
                MethodInfo state = t.GetMethod("GetFixState", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                MethodInfo disable = t.GetMethod("DisableFix", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string), typeof(string) }, null);
                if (state == null || disable == null || state.ReturnType != typeof(int) || disable.ReturnType != typeof(bool))
                {
                    Plugin.Log.LogInfo("Villagers: Valheim Community Patch found, but not the API calls expected; its Zone Diff Removal is left as it is");
                    return;
                }
                if ((int)state.Invoke(null, new object[] { ZoneDiffRemoval }) != StateActive) return;
                bool off = (bool)disable.Invoke(null, new object[] { ZoneDiffRemoval,
                    "Villagers keeps settlements loaded away from this game's own position (KeepLoaded); set KeepLoadedVcp = false to keep this fix" });
                Plugin.Log.LogInfo(off
                    ? "Villagers: Valheim Community Patch's Zone Diff Removal is off for this session, so it doesn't unload kept settlements"
                    : "Villagers: Valheim Community Patch didn't let its Zone Diff Removal be turned off; kept settlements may be unloaded by it");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't ask Valheim Community Patch about Zone Diff Removal: {(e.InnerException ?? e).Message}"); }
        }
    }
}
