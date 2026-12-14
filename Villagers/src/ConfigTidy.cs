using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// Tidies villagers.valheim.cfg once every setting is bound (VillagerConfig.Bind runs first). BepInEx keeps lines it
    /// no longer has a setting for ("orphaned" entries) and writes them back forever; here they're removed, each written
    /// to the log first.
    /// </summary>
    internal static class ConfigTidy
    {
        public static void Run(ConfigFile cfg)
        {
            try
            {
                PropertyInfo prop = AccessTools.Property(typeof(ConfigFile), "OrphanedEntries");
                if (prop == null) { Plugin.Log.LogInfo("Config tidy skipped: this BepInEx has no OrphanedEntries"); return; }
                if (!(prop.GetValue(cfg, null) is Dictionary<ConfigDefinition, string> orphans) || orphans.Count == 0) return;
                foreach (KeyValuePair<ConfigDefinition, string> kv in orphans)
                    Plugin.Log.LogInfo($"Config: removed the setting [{kv.Key.Section}] {kv.Key.Key} = {kv.Value}, which this version doesn't use");
                orphans.Clear();
                cfg.Save();
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Config tidy failed (nothing lost): {e.Message}"); }
        }
    }
}
