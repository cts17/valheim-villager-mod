using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// 0.27.0: tidies villagers.valheim.cfg after the settings are bound (idea from a review of Offline Companions Reborn).
    /// BepInEx keeps lines it no longer has a setting for ("orphaned" entries) and writes them back forever. Here:
    ///  - a setting that was renamed or moved to another section gets its old value carried over (Moves; add a line when a
    ///    setting moves, so nobody loses a value they changed);
    ///  - settings no longer used are removed from the file (Dead). Their old values are written to the log first, so a
    ///    value someone had changed can still be copied into the trader or hiring file by hand.
    /// Anything else unknown in the file is left alone.
    /// </summary>
    internal static class ConfigTidy
    {
        // old section, old key -> new section, new key
        private static readonly string[][] Moves =
        {
            // none yet: e.g. new[] { "6 - Jobs v2", "OldName", "6 - Jobs v2", "NewName" },
            new[] { "23 - Animal keeper", "KeeperFoodFetch", "23 - Herder", "KeeperFoodFetch" }, // 0.62.0: the job is the herder now
            new[] { "23 - Animal keeper", "KeeperCollect", "23 - Herder", "KeeperCollect" },
            new[] { "23 - Animal keeper", "KeeperHatch", "23 - Herder", "KeeperHatch" },
        };

        // key -> where it went
        private static readonly Dictionary<string, string> Dead = new Dictionary<string, string>
        {
            { "HireCoinCost", "cost per biome in villagers.hiring.yaml (0.24.0)" },
            { "PathSearchesPerFrame", "PathMsPerFrame: a time per frame, not a count (0.65.0)" },
            { "MapWorkPerFrame", "MapMsPerFrame: a time per frame, not a count (0.65.0)" },
            { "QuestAbandonKey", "the Abandon button in the quest board's window (0.60.5)" },
            { "FarmerSeedFetch", "FarmerSeedTake, 200 by default (0.62.2)" },
            { "FarmerGrid", "FarmerGridMax: the square grows with the farmer's level (0.62.2)" },
            { "TraitCount", "TraitsPerVillager, 3 by default (0.60.4)" },
            { "QuestBoardSlots", "QuestBoardMax and QuestsPerDay (0.60.3)" },
            { "QuestRefreshMinutes", "QuestsPerDay (0.60.3)" },
            { "SpawnBiomes", "spawn per biome in villagers.hiring.yaml (0.23.0)" },
            { "StarterWeapons", "weapons per biome in villagers.hiring.yaml (0.23.0)" },
            { "StarterArmor", "armor per biome in villagers.hiring.yaml (0.23.0)" },
            { "StarterFood", "food per biome in villagers.hiring.yaml (0.23.0)" },
            { "TraderStock", "the biome lists in villagers.traders.yaml (0.18.0)" },
            { "TraderBuys", "buys in villagers.traders.yaml (0.18.0)" },
            { "TraderItemAges", "ages in villagers.traders.yaml (0.18.0)" },
            { "TraderWindow", "settings in villagers.traders.yaml (0.18.0)" },
            { "TraderPaysOwner", "settings in villagers.traders.yaml (0.18.0)" },
            { "TraderSkipsOwnGoods", "settings in villagers.traders.yaml (0.18.0)" },
            { "TraderDailyStock", "settings in villagers.traders.yaml (0.18.0)" },
            { "TraderItemOfTheWeek", "settings in villagers.traders.yaml (0.18.0)" },
            { "TraderWeeklyStock", "settings in villagers.traders.yaml (0.18.0)" },
            { "TraderWeeklyPrice", "settings in villagers.traders.yaml (0.18.0)" },
            { "TraderRisePerBuy", "settings in villagers.traders.yaml (0.18.0)" },
            { "TraderMaxRise", "settings in villagers.traders.yaml (0.18.0)" },
            { "TraderSellsStorehouse", "settings in villagers.traders.yaml (0.18.0)" },
            { "StorehouseMarkup", "settings in villagers.traders.yaml (0.18.0)" },
            { "TraderBuysValuables", "settings in villagers.traders.yaml (0.18.0)" },
            { "TrophyPrice", "settings in villagers.traders.yaml (0.18.0)" },
            { "MarketDefaultDemand", "settings in villagers.traders.yaml (0.18.0)" },
            { "MarketRecoveryDays", "settings in villagers.traders.yaml (0.18.0)" },
        };

        public static void Run(ConfigFile cfg)
        {
            try
            {
                PropertyInfo prop = AccessTools.Property(typeof(ConfigFile), "OrphanedEntries");
                if (prop == null) { Plugin.Log.LogInfo("Config tidy skipped: this BepInEx has no OrphanedEntries"); return; }
                if (!(prop.GetValue(cfg, null) is Dictionary<ConfigDefinition, string> orphans) || orphans.Count == 0) return;

                bool changed = false;
                foreach (string[] m in Moves)
                {
                    var from = new ConfigDefinition(m[0], m[1]);
                    if (!orphans.TryGetValue(from, out string value)) continue;
                    var toDef = new ConfigDefinition(m[2], m[3]);
                    if (cfg.ContainsKey(toDef))
                    {
                        ConfigEntryBase to = cfg[toDef];
                        to.SetSerializedValue(value);
                        Plugin.Log.LogInfo($"Config: carried [{m[0]}] {m[1]} = {value} over to [{m[2]}] {m[3]}");
                    }
                    orphans.Remove(from);
                    changed = true;
                }

                var drop = new List<ConfigDefinition>();
                foreach (KeyValuePair<ConfigDefinition, string> kv in orphans)
                    if (Dead.TryGetValue(kv.Key.Key, out string where))
                    {
                        Plugin.Log.LogInfo($"Config: removed the old setting [{kv.Key.Section}] {kv.Key.Key} = {kv.Value}; it's now {where}");
                        drop.Add(kv.Key);
                    }
                foreach (ConfigDefinition d in drop) orphans.Remove(d);
                if (drop.Count > 0) changed = true;

                if (changed) cfg.Save();
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Config tidy failed (nothing lost): {e.Message}"); }
        }
    }
}
