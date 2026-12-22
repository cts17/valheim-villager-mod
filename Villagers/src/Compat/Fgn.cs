using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Fire's Ghetto Networking (FGN), or Oris Networking (its fork, which keeps FGN's API under the same type name and
    /// version), as a soft dependency. Nothing here is needed: without either, settlements are kept running by
    /// KeepLoaded's own loading. "FGN" below means whichever of the two is installed (Oris refuses to load next to FGN).
    /// SimActive also decides Net.ServerCanRun's Auto: with Server-Side Simulation on, the server builds the world
    /// round its players and can run the villagers there.
    ///
    /// Only FGN's public API (FgnApi, version 10 or newer) is called, by reflection: no reference to its DLL and nothing of
    /// its code. We read only the API's method names and parameter types. When FGN's server-side simulation is on:
    ///  - villagers and their packs are left out of FGN's server simulation (ExcludeFromServerSimulation), as FGN does for
    ///    its own companions, so Villagers' rules decide which game runs a villager and the two mods don't take turns;
    ///  - each kept settlement and each worker out beyond it is handed to FGN as a keep-alive area (AddKeepAlive, pinned
    ///    and exempt), and KeepLoaded's own loading stands down for it, so only one mod decides what the server loads there.
    ///    The area's position comes from the saved object each time FGN asks; it's null once we no longer keep it.
    /// Every call is wrapped: if FGN's API changes, we log it once and KeepLoaded loads settlements itself again.
    ///
    /// FGN's keep-alive can refuse an area (its frame and memory guards). A settlement whose area is refused is loaded
    /// by KeepLoaded itself instead, so it keeps running either way (see Refused).
    ///
    /// On a dedicated server FGN's Server-Side Simulation unloads objects in small slices, but only when no other mod
    /// patches ZNetScene.RemoveObjects. KeepLoaded does, so it registers a removal keep (FgnApi version 7): FGN then
    /// asks it which instances to keep and its sliced unloading stays on.
    /// </summary>
    internal static class Fgn
    {
        private const string ApiType = "FiresGhettoNetworkMod.Api.FgnApi";
        private static bool s_checked, s_broken, s_excluded;
        private static Type s_api;
        private static MethodInfo s_simActive, s_add, s_remove, s_exclude, s_state, s_removalKeep;
        private static bool s_keepRegistered;
        private static float s_simCheckAt;
        private static bool s_sim;

        /// <summary>The areas FGN keeps for us: our id -> the saved object whose position it follows.</summary>
        private static readonly Dictionary<string, ZDOID> s_areas = new Dictionary<string, ZDOID>();
        private static readonly HashSet<string> s_wanted = new HashSet<string>();

        private static Type Api
        {
            get
            {
                if (s_checked) return s_api;
                s_checked = true;
                try
                {
                    Type t = AccessTools.TypeByName(ApiType);
                    if (t == null) return null;
                    FieldInfo ver = t.GetField("Version", BindingFlags.Public | BindingFlags.Static);
                    int v = ver != null ? (int)ver.GetValue(null) : 0;
                    if (v < 10) { Plugin.Log.LogInfo($"Villagers: FGN found, but its API is version {v} (10 needed); settlements are kept running by Villagers itself"); return null; }
                    s_simActive = t.GetMethod("IsSimulationActive", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                    s_add = t.GetMethod("AddKeepAlive", BindingFlags.Public | BindingFlags.Static, null,
                        new[] { typeof(string), typeof(Func<Vector3?>), typeof(bool), typeof(bool) }, null);
                    s_remove = t.GetMethod("RemoveKeepAlive", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                    s_exclude = t.GetMethod("ExcludeFromServerSimulation", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string), typeof(string[]) }, null);
                    if (s_simActive == null || s_add == null || s_remove == null || s_exclude == null)
                    {
                        Plugin.Log.LogWarning("Villagers: FGN found, but its keep-alive API isn't as expected; settlements are kept running by Villagers itself");
                        return null;
                    }
                    // optional: without these, an area counts as accepted and FGN's own removal runs as it decides
                    s_state = t.GetMethod("GetKeepAliveState", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                    s_removalKeep = t.GetMethod("RegisterServerRemovalKeep", BindingFlags.Public | BindingFlags.Static, null,
                        new[] { typeof(string), typeof(Func<int>), typeof(Func<ZDO, bool>) }, null);
                    s_api = t;
                    Plugin.Log.LogInfo($"Villagers: FGN found (API {v}); kept settlements go through its keep-alive while its server-side simulation is on");
                }
                catch (Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't read FGN's API: {e.Message}"); }
                return s_api;
            }
        }

        public static bool Present => Api != null && !s_broken;

        /// <summary>FGN is installed and its server-side simulation is running (checked every 5 s).</summary>
        public static bool SimActive
        {
            get
            {
                if (!Present) return false;
                if (Time.time < s_simCheckAt) return s_sim;
                s_simCheckAt = Time.time + 5f;
                try { s_sim = (bool)s_simActive.Invoke(null, null); }
                catch (Exception e) { Broke(e); s_sim = false; }
                return s_sim;
            }
        }

        private static void Broke(Exception e)
        {
            if (s_broken) return;
            s_broken = true;
            Plugin.Log.LogWarning($"Villagers: a call to FGN failed ({(e.InnerException ?? e).Message}); settlements are kept running by Villagers itself from now on");
        }

        /// <summary>Once per world: villagers and their packs stay out of FGN's server simulation.</summary>
        public static void ExcludeVillagers()
        {
            if (s_excluded || !Present) return;
            s_excluded = true;
            try
            {
                s_exclude.Invoke(null, new object[] { Plugin.PluginGUID, new[] { VillagerPrefab.PrefabName, VillagerPack.PrefabName } });
                Plugin.Log.LogInfo("Villagers: villagers and their packs are left out of FGN's server simulation");
            }
            catch (Exception e) { Broke(e); }
        }

        /// <summary>
        /// True when FGN won't keep this area now (its frame or memory guard said no). Read each plan (every 2 s);
        /// "unknown" (not looked at yet) and "covered" (a player is there: see Covered) are not refusals.
        /// </summary>
        public static bool Refused(string id) => StateIs(id, "refused");

        /// <summary>True when FGN doesn't load this area because a player is near it by its own measure, wider than the game's.</summary>
        public static bool Covered(string id) => StateIs(id, "covered");

        private static bool StateIs(string id, string start)
        {
            if (!Present || s_state == null || !s_areas.ContainsKey(id)) return false;
            try
            {
                string state = s_state.Invoke(null, new object[] { id }) as string;
                return state != null && state.StartsWith(start, StringComparison.Ordinal);
            }
            catch (Exception e) { Broke(e); return false; }
        }

        /// <summary>
        /// Once per game, on a dedicated server: tells FGN which instances KeepLoaded keeps, so FGN's sliced unloading
        /// leaves them and needn't fall back to the game's whole unload pass because KeepLoaded patches it.
        /// </summary>
        public static void RegisterRemovalKeep(Func<int> refresh, Func<ZDO, bool> isKept)
        {
            if (s_keepRegistered || !Present || s_removalKeep == null) return;
            s_keepRegistered = true;
            try
            {
                object ok = s_removalKeep.Invoke(null, new object[] { Plugin.PluginGUID, refresh, isKept });
                if (ok is bool b && b) Plugin.Log.LogInfo("Villagers: FGN's server unloading asks Villagers which kept settlement objects to leave loaded");
            }
            catch (Exception e) { Broke(e); }
        }

        /// <summary>Starts a new list of wanted areas (KeepLoaded's plan, every 2 s).</summary>
        public static void BeginPlan() => s_wanted.Clear();

        /// <summary>Asks FGN to keep the area round this saved object (a settlement stone or a worker) loaded.</summary>
        public static void Want(string id, ZDOID follow)
        {
            if (!Present) return;
            s_wanted.Add(id);
            if (s_areas.ContainsKey(id)) return;
            s_areas[id] = follow;
            try
            {
                Func<Vector3?> where = () => Where(id);
                s_add.Invoke(null, new object[] { id, where, true, true });
            }
            catch (Exception e) { Broke(e); }
        }

        /// <summary>Areas no longer wanted are given back to FGN.</summary>
        public static void EndPlan()
        {
            if (s_areas.Count == 0) return;
            var gone = new List<string>();
            foreach (string id in s_areas.Keys) if (!s_wanted.Contains(id)) gone.Add(id);
            foreach (string id in gone) Remove(id);
        }

        private static void Remove(string id)
        {
            s_areas.Remove(id);
            if (!Present) return;
            try { s_remove.Invoke(null, new object[] { id }); }
            catch (Exception e) { Broke(e); }
        }

        private static Vector3? Where(string id)
        {
            if (!s_wanted.Contains(id) || !s_areas.TryGetValue(id, out ZDOID zid) || ZDOMan.instance == null) return null;
            ZDO z = ZDOMan.instance.GetZDO(zid);
            if (z == null || !z.IsValid()) return null;
            return z.GetPosition();
        }

        /// <summary>Leaving a world: give every area back.</summary>
        internal static void ResetWorld()
        {
            foreach (string id in new List<string>(s_areas.Keys)) Remove(id);
            s_areas.Clear();
            s_wanted.Clear();
            s_excluded = false;
            s_simCheckAt = 0f;
        }
    }
}
