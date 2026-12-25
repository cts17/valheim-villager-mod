using System;
using System.Collections;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Creature Level and Loot Control's item settings (ItemConfig*.yml: stack sizes, weights) on a dedicated server.
    ///
    /// It puts them on the items when a player first spawns on that PC (Game.RequestRespawn). A dedicated server has no
    /// player of its own, so there the items keep the game's stack sizes, and the villagers it runs would stack wood to
    /// 50 where players stack it to 200. Once the world is up, the server runs the mod's own two steps, in its order:
    /// remember each item's original values, then read the settings and put them on every item. Later changes to the
    /// files reach the server by the mod itself.
    ///
    /// Nothing is done when the mod has already been through the items (they carry its OriginalItemData), or on a
    /// player's PC.
    /// </summary>
    internal static class CllcItems
    {
        private const string Space = "CreatureLevelControl.";
        private const string Sample = "Wood";
        private const float Settle = 5f; // other mods add their items as the world starts

        private static bool s_done;
        private static float s_at = -1f;

        /// <summary>Every frame, from the village clock; once per game it does its work.</summary>
        public static void Tick()
        {
            if (s_done) return;
            if (!Cllc.On) { s_done = true; return; }
            if (ZNet.instance == null || ZNetScene.instance == null || ZoneSystem.instance == null || ObjectDB.instance == null) { s_at = -1f; return; }
            if (!ZNet.instance.IsServer() || !ZNet.instance.IsDedicated()) return; // this PC may host or join another world later
            if (s_at < 0f) { s_at = Time.realtimeSinceStartup + Settle; return; }
            if (Time.realtimeSinceStartup < s_at) return;
            s_done = true;
            try { Apply(); }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: couldn't put Creature Level and Loot Control's item settings on this server's items; "
                    + "villagers it runs may use the game's own stack sizes: " + (e.InnerException ?? e));
            }
        }

        private static void Apply()
        {
            GameObject sample = ObjectDB.instance.GetItemPrefab(Sample);
            if (sample == null) return;
            Assembly cllc = Chainloader.PluginInfos[Cllc.Guid].Instance.GetType().Assembly;
            Type original = cllc.GetType(Space + "OriginalItemData");
            MethodInfo remember = AccessTools.Method(cllc.GetType(Space + "ItemControl+PatchConfigReading"), "Postfix", new[] { typeof(bool) });
            FieldInfo loaders = AccessTools.Field(cllc.GetType(Space + "ConfigFile"), "loaders");
            Type itemLoader = cllc.GetType(Space + "ItemConfig+Loader");
            if (original == null || remember == null || loaders == null || itemLoader == null)
            {
                Plugin.Log.LogWarning("Villagers: this version of Creature Level and Loot Control sets up its items differently; "
                    + "villagers this server runs may use the game's own stack sizes");
                return;
            }
            if (sample.GetComponent(original) != null) return; // it has done this itself

            foreach (object loader in (IEnumerable)loaders.GetValue(null))
            {
                if (loader == null || loader.GetType() != itemLoader) continue;
                if (AccessTools.PropertyGetter(itemLoader, "ConfigFile").Invoke(loader, null) == null) return; // no settings file here
                remember.Invoke(null, new object[] { true });
                AccessTools.Method(itemLoader, "ProcessConfig").Invoke(loader, null);
                Plugin.Log.LogInfo("Villagers: Creature Level and Loot Control's item settings are on this server's items too ("
                    + Sample + " stacks to " + sample.GetComponent<ItemDrop>().m_itemData.m_shared.m_maxStackSize + ")");
                return;
            }
        }
    }
}
