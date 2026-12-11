using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Jotunn.Configs;
using UnityEngine;

namespace Villagers
{
    internal static class VillagerConfig
    {
        // Hiring
        public static ConfigEntry<int> MaxFollowers;
        public static ConfigEntry<int> HireCoinCost;
        public static ConfigEntry<int> HireFoodAmount;

        // Survival
        public static ConfigEntry<float> BaseHealth;
        public static ConfigEntry<float> FoodHealthMultiplier;
        public static ConfigEntry<float> FoodDurationMultiplier;
        public static ConfigEntry<float> RegenMultiplier;
        public static ConfigEntry<float> MeadHealthThreshold;
        public static ConfigEntry<float> MaxCarryWeight;
        public static ConfigEntry<float> RespawnMinutes;
        public static ConfigEntry<bool> WorkersNeedFood;

        // Spawning
        public static ConfigEntry<bool> SpawnEnabled;
        public static ConfigEntry<string> SpawnBiomes;
        public static ConfigEntry<float> SpawnChance;
        public static ConfigEntry<float> SpawnInterval;
        public static ConfigEntry<string> StarterWeapons;
        public static ConfigEntry<string> StarterArmor;
        public static ConfigEntry<string> StarterFood;

        // Settlement and jobs
        public static ConfigEntry<float> SettlementRadius;
        public static ConfigEntry<float> AvoidBuildingsDistance;
        public static ConfigEntry<string> WoodItems;
        public static ConfigEntry<string> MineItems;
        public static ConfigEntry<string> MineTargets;
        public static ConfigEntry<string> GatherItems;
        public static ConfigEntry<string> GatherExclude;
        public static ConfigEntry<bool> StokerFillFires;

        // Version 2 jobs
        public static ConfigEntry<string> TraderStock;
        public static ConfigEntry<bool> TraderPaysOwner;
        public static ConfigEntry<string> TraderBuys;
        public static ConfigEntry<int> MarketDefaultDemand;
        public static ConfigEntry<float> MarketRecoveryDays;
        public static ConfigEntry<int> FarmerSeedFetch;
        public static ConfigEntry<float> FieldRadius;
        public static ConfigEntry<float> ForestRadius;
        public static ConfigEntry<bool> RepairerFixesChests;

        // Keys (local, not synced)
        public static ConfigEntry<bool> DebugLog;
        public static ConfigEntry<KeyboardShortcut> JobKey;
        public static ConfigEntry<KeyboardShortcut> RecallKey;

        public static void Bind(ConfigFile cfg)
        {
            MaxFollowers = Admin(cfg, "1 - Hiring", "MaxFollowers", 3, "How many villagers can follow you at once. Settled workers don't count.");
            HireCoinCost = Admin(cfg, "1 - Hiring", "HireCoinCost", 50, "Coins it costs to hire a wandering villager.");
            HireFoodAmount = Admin(cfg, "1 - Hiring", "HireFoodAmount", 5, "How many of one food you hand over to hire a villager instead of coins.");

            BaseHealth = Admin(cfg, "2 - Survival", "BaseHealth", 25f, "Max health with no food eaten.");
            FoodHealthMultiplier = Admin(cfg, "2 - Survival", "FoodHealthMultiplier", 1f, "Multiplies the health each food gives.");
            FoodDurationMultiplier = Admin(cfg, "2 - Survival", "FoodDurationMultiplier", 1f, "Multiplies how long food lasts. 2 = twice as long.");
            RegenMultiplier = Admin(cfg, "2 - Survival", "RegenMultiplier", 1f, "Multiplies healing from food (applied every 10 seconds).");
            MeadHealthThreshold = Admin(cfg, "2 - Survival", "MeadHealthThreshold", 0.4f, "Drink a healing mead below this share of max health (0 to 1).");
            MaxCarryWeight = Admin(cfg, "2 - Survival", "MaxCarryWeight", 300f, "Workers go store their haul once the pack is this heavy.");
            RespawnMinutes = Admin(cfg, "2 - Survival", "RespawnMinutes", 10f, "Minutes before a dead villager comes back.");
            WorkersNeedFood = Admin(cfg, "2 - Survival", "WorkersNeedFood", true, "Workers with no food fetch it from settlement chests, and rest if there is none.");

            SpawnEnabled = Admin(cfg, "3 - Spawning", "SpawnEnabled", true, "Wandering villagers spawn in the world. Needs a restart.");
            SpawnBiomes = Admin(cfg, "3 - Spawning", "SpawnBiomes", "Meadows, BlackForest", "Biomes wanderers spawn in. Needs a restart.");
            SpawnChance = Admin(cfg, "3 - Spawning", "SpawnChance", 8f, "Percent chance per spawn check. Needs a restart.");
            SpawnInterval = Admin(cfg, "3 - Spawning", "SpawnInterval", 900f, "Seconds between spawn checks. Needs a restart.");
            StarterWeapons = Admin(cfg, "3 - Spawning", "StarterWeapons", "Club, AxeStone, KnifeFlint, SpearFlint", "A wanderer starts with one of these.");
            StarterArmor = Admin(cfg, "3 - Spawning", "StarterArmor", "ArmorRagsChest, ArmorRagsLegs, ArmorLeatherChest, ArmorLeatherLegs, HelmetLeather", "A wanderer may start wearing some of these.");
            StarterFood = Admin(cfg, "3 - Spawning", "StarterFood", "Raspberry:5, CookedMeat:2", "Food a wanderer starts with (Item:amount).");

            SettlementRadius = Admin(cfg, "4 - Settlement", "SettlementRadius", 30f, "Radius of a settlement banner, in meters.");
            AvoidBuildingsDistance = Admin(cfg, "4 - Settlement", "AvoidBuildingsDistance", 8f, "Woodcutters skip standing trees this close to a building piece.");
            WoodItems = Admin(cfg, "4 - Settlement", "WoodItems", "Wood, FineWood, RoundLog, ElderBark, YggdrasilWood, Blackwood, Resin, BeechSeeds, PineCone, FirCone, BirchSeeds, Acorn", "What woodcutters pick up and store.");
            MineItems = Admin(cfg, "4 - Settlement", "MineItems", "Stone, Flint, CopperOre, TinOre, IronScrap, SilverOre, Obsidian, BlackMarble, CopperScrap, Grausten", "What miners pick up and store.");
            MineTargets = Admin(cfg, "4 - Settlement", "MineTargets", "rock, copper, tin, silver, obsidian, marble, grausten", "Name parts of rocks and ore deposits miners will break.");
            GatherItems = Admin(cfg, "4 - Settlement", "GatherItems", "Raspberry, Blueberries, Cloudberry, Mushroom, MushroomYellow, MushroomBlue, Thistle, Dandelion, Flint, Stone, Wood, Feathers", "What gatherers pick up and store.");
            GatherExclude = Admin(cfg, "4 - Settlement", "GatherExclude", "Barley, Flax, Carrot, Turnip, Onion, Seed, Magecap, Jotun, Vineberry, Fiddlehead", "Gatherers leave pickables whose name contains any of these (your crops).");
            StokerFillFires = Admin(cfg, "4 - Settlement", "StokerFillFires", true, "Stokers also refuel campfires, hearths and torches.");

            TraderStock = Admin(cfg, "6 - Jobs v2", "TraderStock",
                "Resin:10:20, LeatherScraps:10:30, Feathers:10:40, ArrowWood:20:20, Honey:5:40, MeadHealthMinor:1:40, " +
                "ArrowFlint:20:40:eikthyr, Copper:5:120:eikthyr, Tin:5:80:eikthyr, QueenBee:1:150:eikthyr, " +
                "Bronze:5:200:elder, Iron:5:250:elder, CarrotSeeds:5:40:elder, " +
                "Silver:5:400:bonemass, TurnipSeeds:5:60:bonemass, WolfPelt:5:80:bonemass, " +
                "BlackMetal:5:500:moder, Barley:10:100:moder, Flax:10:100:moder, OnionSeeds:5:60:moder, " +
                "Eitr:5:300:yagluth, Carapace:5:250:yagluth",
                "What traders sell, as Item:amount:price, with an optional fourth part: the boss that must be beaten first " +
                "(eikthyr, elder, bonemass, moder, yagluth, queen, fader, or any game key like defeated_gdking).");
            TraderBuys = Admin(cfg, "6 - Jobs v2", "TraderBuys",
                "Wood:1:200, Stone:1:200, Coal:1:100, Resin:1:50, BoneFragments:1:50, DeerHide:2:40, TrollHide:5:20, " +
                "Raspberry:1:50, Blueberries:1:50, Mushroom:1:50, Carrot:2:50, Turnip:3:50, Onion:3:50, " +
                "CarrotSeeds:1:30, TurnipSeeds:1:30, OnionSeeds:1:30, Barley:2:60, Flax:2:60, " +
                "Amber:5:20, AmberPearl:10:20, Ruby:20:10, SilverNecklace:30:10",
                "What traders buy from you, as Item:price:demand, with an optional fourth part for a boss, as in TraderStock. " +
                "Price is coins for one item at full value. Every one you sell lowers the price, and after 'demand' of them it's worth nothing until it recovers.");
            MarketDefaultDemand = Admin(cfg, "6 - Jobs v2", "MarketDefaultDemand", 50, "Demand for TraderBuys entries that don't give one.");
            MarketRecoveryDays = Admin(cfg, "6 - Jobs v2", "MarketRecoveryDays", 3f, "In-game days for a price you've sold down to nothing to come all the way back.");
            TraderPaysOwner = Admin(cfg, "6 - Jobs v2", "TraderPaysOwner", true, "Coins other players pay your trader go into your settlement's chests. What you pay your own trader is spent.");
            FieldRadius = Admin(cfg, "6 - Jobs v2", "FieldRadius", 6f, "Size of the area a field marker gives your farmer to plant.");
            ForestRadius = Admin(cfg, "6 - Jobs v2", "ForestRadius", 10f, "Size of the area a forest marker gives your woodcutter to cut and replant.");
            FarmerSeedFetch = Admin(cfg, "6 - Jobs v2", "FarmerSeedFetch", 10, "How many seeds a farmer takes from a chest at a time.");
            RepairerFixesChests = Admin(cfg, "6 - Jobs v2", "RepairerFixesChests", true, "Repairers also repair worn gear stored in settlement chests.");

            DebugLog = cfg.Bind("7 - Debug", "DetailedLog", false, "Writes what each working villager scans for, targets and gives up on to the BepInEx log (LogOutput.log). Turn on when something doesn't work and send the log.");

            JobKey = cfg.Bind("5 - Keys", "JobKey", new KeyboardShortcut(KeyCode.J), "Look at your villager and press this to change their job.");
            RecallKey = cfg.Bind("5 - Keys", "RecallKey", new KeyboardShortcut(KeyCode.G), "Calls your following villagers to you.");

            SettingChanged();
            cfg.SettingChanged += (_, __) => SettingChanged();
        }

        private static ConfigEntry<T> Admin<T>(ConfigFile cfg, string section, string key, T value, string desc)
        {
            return cfg.Bind(section, key, value, new ConfigDescription(desc, null, new ConfigurationManagerAttributes { IsAdminOnly = true }));
        }

        // Parsed lists, refreshed when settings change
        public static HashSet<string> WoodSet = new HashSet<string>();
        public static HashSet<string> MineSet = new HashSet<string>();
        public static HashSet<string> GatherSet = new HashSet<string>();
        public static List<string> MineTargetParts = new List<string>();
        public static List<string> GatherExcludeParts = new List<string>();

        private static void SettingChanged()
        {
            WoodSet = ToSet(WoodItems.Value);
            MineSet = ToSet(MineItems.Value);
            GatherSet = ToSet(GatherItems.Value);
            MineTargetParts = Split(MineTargets.Value).Select(s => s.ToLowerInvariant()).ToList();
            GatherExcludeParts = Split(GatherExclude.Value).Select(s => s.ToLowerInvariant()).ToList();
        }

        public static IEnumerable<string> Split(string s)
        {
            return (s ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim()).Where(x => x.Length > 0);
        }

        private static HashSet<string> ToSet(string s) => new HashSet<string>(Split(s), StringComparer.OrdinalIgnoreCase);

        public static Heightmap.Biome ParseBiomes()
        {
            Heightmap.Biome result = Heightmap.Biome.None;
            foreach (string part in Split(SpawnBiomes.Value))
            {
                if (Enum.TryParse(part, true, out Heightmap.Biome b)) result |= b;
                else Plugin.Log.LogWarning($"Unknown biome in SpawnBiomes: {part}");
            }
            return result == Heightmap.Biome.None ? Heightmap.Biome.Meadows : result;
        }

        public struct StockLine
        {
            public string Prefab;
            public int Stack;    // TraderStock: how many come per purchase. TraderBuys: demand.
            public int Price;
            public string GlobalKey;
        }

        /// <summary>Turns a boss name into the game key that's set when it's beaten. Anything else passes through.</summary>
        public static string BossKey(string s)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "": return "";
                case "eikthyr": return "defeated_eikthyr";
                case "elder": case "theelder": return "defeated_gdking";
                case "bonemass": return "defeated_bonemass";
                case "moder": return "defeated_dragon";
                case "yagluth": return "defeated_goblinking";
                case "queen": case "seekerqueen": return "defeated_queen";
                case "fader": return "defeated_fader";
                default: return s.Trim();
            }
        }

        /// <summary>TraderBuys as Item:price[:demand[:boss]].</summary>
        public static List<StockLine> ParseBuys()
        {
            var list = new List<StockLine>();
            foreach (string part in Split(TraderBuys.Value))
            {
                string[] f = part.Split(':');
                if (f.Length < 2 || !int.TryParse(f[1].Trim(), out int price))
                {
                    Plugin.Log.LogWarning($"Can't read TraderBuys entry '{part}'. Use Item:price:demand.");
                    continue;
                }
                int demand = MarketDefaultDemand.Value;
                if (f.Length > 2) int.TryParse(f[2].Trim(), out demand);
                list.Add(new StockLine
                {
                    Prefab = f[0].Trim(),
                    Price = Mathf.Max(1, price),
                    Stack = Mathf.Max(1, demand),
                    GlobalKey = f.Length > 3 ? BossKey(f[3]) : ""
                });
            }
            return list;
        }

        /// <summary>Parses TraderStock. Bad lines are skipped with a warning.</summary>
        public static List<StockLine> ParseStock()
        {
            var list = new List<StockLine>();
            foreach (string part in Split(TraderStock.Value))
            {
                string[] f = part.Split(':');
                if (f.Length < 3 || !int.TryParse(f[1].Trim(), out int stack) || !int.TryParse(f[2].Trim(), out int price))
                {
                    Plugin.Log.LogWarning($"Can't read TraderStock entry '{part}'. Use Item:amount:price.");
                    continue;
                }
                list.Add(new StockLine
                {
                    Prefab = f[0].Trim(),
                    Stack = Mathf.Max(1, stack),
                    Price = Mathf.Max(1, price),
                    GlobalKey = f.Length > 3 ? BossKey(f[3]) : ""
                });
            }
            return list;
        }

        public static IEnumerable<KeyValuePair<string, int>> ParseAmounts(string s)
        {
            foreach (string part in Split(s))
            {
                string[] kv = part.Split(':');
                int amount = 1;
                if (kv.Length > 1) int.TryParse(kv[1].Trim(), out amount);
                yield return new KeyValuePair<string, int>(kv[0].Trim(), Mathf.Max(1, amount));
            }
        }
    }
}
