using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Seasons mod (shudnal), as a soft dependency. In its winter most crops die and fields turn back to dirt,
    /// so farmers with another job do that job instead, and nobody plants a crop that won't survive the winter.
    /// Which season it is comes from Seasons itself (its seasonState), by reflection: the world key that marks winter is only
    /// set when an option of Seasons is on, and that's off by default. The key is still read when that way fails. Besides
    /// that only its settings are read (the key's name, which crops survive), through BepInEx's config of the installed plugin.
    /// Without Seasons, it's never winter here.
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
        private static bool s_keysOn = true;       // Seasons sets its season keys
        private static FieldInfo s_state;          // Seasons.seasonState
        private static MethodInfo s_season;        // SeasonState.GetCurrentSeason()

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
                    if (kv.Value.BoxedValue is bool on && kv.Key.Key.IndexOf("seasonal global keys", StringComparison.OrdinalIgnoreCase) >= 0) s_keysOn = on;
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
                s_state = AccessTools.Field(info.Instance.GetType(), "seasonState");
                s_season = s_state != null && s_state.IsStatic ? AccessTools.Method(s_state.FieldType, "GetCurrentSeason", Type.EmptyTypes) : null;
                if (s_season == null) OnlyByKey("this version of it keeps its season elsewhere");
                Plugin.Log.LogInfo($"Villagers: Seasons found; in its winter{(s_season == null ? $" ({s_key})" : "")} farmers with another job do that instead, and only crops that survive winter are planted ({s_survivors.Count})");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't read Seasons' settings ({e.Message}); its defaults are used"); }
        }

        /// <summary>The season can't be read from Seasons itself: from here on the world key tells, if Seasons sets it.</summary>
        private static void OnlyByKey(string why)
        {
            s_season = null;
            if (!s_keysOn)
                Plugin.Log.LogWarning($"Villagers: can't ask Seasons for the season ({why}), and its option for seasonal global keys is off, so farmers won't notice winter. Turn that option on in Seasons' settings.");
        }

        private static bool IsWinter()
        {
            if (s_season != null)
            {
                try
                {
                    object state = s_state.GetValue(null);
                    if (state == null) return false; // no world's season yet
                    return s_season.Invoke(s_season.IsStatic ? null : state, null)?.ToString() == "Winter";
                }
                catch (Exception e) { OnlyByKey((e.InnerException ?? e).Message); }
            }
            return ZoneSystem.instance.GetGlobalKey(s_key) || ZoneSystem.instance.GetGlobalKey(s_key.ToLowerInvariant());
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
                return s_winter = IsWinter();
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
