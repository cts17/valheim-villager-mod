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

        // ---------- the whole year, for winter and the spring tax ----------

        private static bool s_yearRead;
        private static string s_yearWhy = "";
        private static MethodInfo s_day, s_lengthOf;
        private static FieldInfo s_ingame;       // false when Seasons follows the real calendar
        private static float s_yearAt = -10f;
        private static bool s_yearOk;
        private static YearRules.Now s_now;

        internal static void ResetWorld() { s_yearAt = s_checkedAt = -10f; s_yearOk = s_winter = false; }

        /// <summary>Everything a year needs is looked up at once: with a part missing there's no year here, rather than half of one.</summary>
        private static void ReadYear()
        {
            Read();
            if (s_yearRead) return;
            s_yearRead = true;
            if (!s_present) { s_yearWhy = "Needs the Seasons mod"; return; }
            const string moved = "Can't read this version of Seasons";
            if (s_state == null || !s_state.IsStatic || s_season == null) { s_yearWhy = moved; return; }
            Type t = s_state.FieldType;
            s_day = AccessTools.Method(t, "GetCurrentDay", Type.EmptyTypes);
            s_lengthOf = AccessTools.Method(t, "GetDaysInSeason", new[] { s_season.ReturnType });
            s_ingame = AccessTools.Field(t, "m_isUsingIngameDays");
            if (s_day == null || s_lengthOf == null || !s_season.ReturnType.IsEnum || Enum.GetNames(s_season.ReturnType).Length < 4)
            {
                s_yearWhy = moved;
                Plugin.Log.LogWarning("Villagers: this version of Seasons keeps its days elsewhere, so winter's hardship and the spring tax wait. Nothing is lost.");
            }
        }

        /// <summary>
        /// Today in Seasons' year, looked at every 5 s. False, with the reason in few words, when there's none to go by:
        /// Seasons isn't there, keeps its days elsewhere now, or follows the real calendar.
        /// </summary>
        public static bool Year(out YearRules.Now now, out string why)
        {
            ReadYear();
            now = s_now;
            why = s_yearWhy;
            if (s_yearWhy.Length > 0) return false;
            if (EnvMan.instance == null || ZNet.instance == null) return false;
            if (Time.time - s_yearAt < 5f && Time.time >= s_yearAt) { if (!s_yearOk) why = s_wait; return s_yearOk; }
            s_yearAt = Time.time;
            s_yearOk = false;
            s_wait = "";
            try
            {
                object state = s_state.GetValue(null);
                if (state == null) return false; // no world's season yet
                if (s_ingame != null && s_ingame.FieldType == typeof(bool) && !(bool)s_ingame.GetValue(state)) { why = s_wait = "Seasons follows the real calendar"; return false; }
                object season = s_season.Invoke(state, null);
                int at = SeasonAt(season.ToString());
                if (at < 0) { why = s_wait = "Can't read this version of Seasons"; return false; }
                var n = new YearRules.Now { Season = at, Day = Mathf.Max(1, (int)s_day.Invoke(state, null)), World = EnvMan.instance.GetDay(), Lengths = new int[4] };
                foreach (object x in Enum.GetValues(s_season.ReturnType))
                {
                    int i = SeasonAt(x.ToString());
                    if (i >= 0) n.Lengths[i] = (int)s_lengthOf.Invoke(state, new[] { x });
                }
                now = s_now = n;
                return s_yearOk = true;
            }
            catch (Exception e)
            {
                s_yearWhy = "Can't read this version of Seasons";
                Plugin.Log.LogWarning($"Villagers: Seasons couldn't say what day it is ({(e.InnerException ?? e).Message}), so winter's hardship and the spring tax wait. Nothing is lost.");
                why = s_yearWhy;
                return false;
            }
        }

        private static string s_wait = "";

        private static int SeasonAt(string name)
        {
            for (int i = 0; i < 4; i++) if (string.Equals(name, YearRules.Name(i), StringComparison.OrdinalIgnoreCase)) return i;
            return string.Equals(name, "Autumn", StringComparison.OrdinalIgnoreCase) ? YearRules.Fall : -1;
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
