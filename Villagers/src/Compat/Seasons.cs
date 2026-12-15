using System;
using System.Collections.Generic;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.99.1: the Seasons mod (shudnal), as a soft dependency. In its winter most crops die and fields turn back to dirt,
    /// so farmers with another job do that job instead, and nobody plants a crop that won't survive the winter.
    /// Only Seasons' own settings are read (which world key marks winter, which crops survive it), through BepInEx's
    /// config of the installed plugin; nothing of its code. Without Seasons, it's never winter here.
    /// </summary>
    internal static class Seasons
    {
        private const string Guid = "shudnal.Seasons";
        private static bool s_read;
        private static bool s_present;
        private static string s_key = "Season_Winter";
        private static readonly HashSet<string> s_survivors = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Pickable_Carrot", "Pickable_Barley", "Pickable_Barley_Wild", "Pickable_Flax", "Pickable_Flax_Wild",
            "Pickable_Thistle", "Pickable_Mushroom_Magecap"
        };
        private static float s_checkedAt = -10f;
        private static bool s_winter;

        private static void Read()
        {
            if (s_read) return;
            s_read = true;
            try
            {
                if (!Chainloader.PluginInfos.TryGetValue(Guid, out var info) || info?.Instance == null) return;
                s_present = true;
                ConfigFile cfg = info.Instance.Config;
                foreach (KeyValuePair<ConfigDefinition, ConfigEntryBase> kv in cfg)
                {
                    string value = kv.Value.BoxedValue as string;
                    if (value == null) continue;
                    if (kv.Key.Key == "Winter" && kv.Key.Section.IndexOf("Global keys", StringComparison.OrdinalIgnoreCase) >= 0 && value.Trim().Length > 0)
                        s_key = value.Trim();
                    else if (kv.Key.Key == "Crops will survive in winter")
                    {
                        s_survivors.Clear();
                        foreach (string part in value.Split(',')) if (part.Trim().Length > 0) s_survivors.Add(part.Trim());
                    }
                }
                Plugin.Log.LogInfo($"Villagers: Seasons found; in its winter ({s_key}) farmers with another job do that instead, and only crops that survive winter are planted ({s_survivors.Count})");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't read Seasons' settings ({e.Message}); its defaults are used"); }
        }

        /// <summary>Seasons is installed and it's winter in this world (checked every 5 s).</summary>
        public static bool Winter
        {
            get
            {
                if (!VillagerConfig.FarmersRestInWinter.Value) return false;
                Read();
                if (!s_present || ZoneSystem.instance == null) return false;
                if (Time.time - s_checkedAt < 5f) return s_winter;
                s_checkedAt = Time.time;
                s_winter = ZoneSystem.instance.GetGlobalKey(s_key) || ZoneSystem.instance.GetGlobalKey(s_key.ToLowerInvariant());
                return s_winter;
            }
        }

        /// <summary>A crop that winter would kill (trees and winter-hardy crops are fine).</summary>
        public static bool Kills(PlantInfo info)
        {
            if (info == null || info.IsTree || !Winter || info.Plant == null) return false;
            GameObject[] grown = info.Plant.m_grownPrefabs;
            if (grown == null || grown.Length == 0 || grown[0] == null) return true;
            return !s_survivors.Contains(grown[0].name);
        }
    }
}
