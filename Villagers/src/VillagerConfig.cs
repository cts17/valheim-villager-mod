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

        // Server (phase 1)
        public enum ServerRunMode { Auto, On, Off }
        public static ConfigEntry<ServerRunMode> ServerCanRun;
        public static ConfigEntry<float> ClaimRange;
        public static ConfigEntry<float> KeepRange;
        public static ConfigEntry<float> MinHoldSeconds;
        public static ConfigEntry<bool> RunOnThisPC;

        // Movement (phase 2)
        public static ConfigEntry<int> PathSearchesPerFrame;
        public static ConfigEntry<float> FireMargin;
        public static ConfigEntry<float> TeleportMinPlayerDistance;

        // Jobs v3 (phase 3)
        public static ConfigEntry<int> SearchesPerFrame;
        public static ConfigEntry<float> GiveUpSeconds;
        public static ConfigEntry<float> ClaimSeconds;
        public static ConfigEntry<string> StockTargets;
        public static ConfigEntry<string> JobProducts;
        public static ConfigEntry<float> ShortageMargin;
        public static ConfigEntry<float> JobHoldSeconds;
        public static ConfigEntry<KeyboardShortcut> Job2Key;
        public static ConfigEntry<KeyboardShortcut> Job3Key;

        // Phase 4: homes, routine, stamina
        public static ConfigEntry<bool> Houses;
        public static ConfigEntry<bool> DailyRoutine;
        public static ConfigEntry<float> WakeAt;
        public static ConfigEntry<float> StopWorkAt;
        public static ConfigEntry<float> BedAt;
        public static ConfigEntry<bool> ShelterFromRain;
        public static ConfigEntry<float> RestedAfterSleep;
        public static ConfigEntry<float> RestedMinutes;
        public static ConfigEntry<int> FoodCarried;
        public static ConfigEntry<bool> Stamina;
        public static ConfigEntry<float> BaseStamina;
        public static ConfigEntry<float> StaminaRegen;
        public static ConfigEntry<float> RunStaminaPerSecond;
        public static ConfigEntry<float> SwingStamina;
        public static ConfigEntry<bool> FightMeads;
        public static ConfigEntry<KeyboardShortcut> MoveKey;

        // Phase 5: crafting and the trader
        public static ConfigEntry<float> CraftSeconds;
        public static ConfigEntry<bool> CookUsesCauldron;
        public static ConfigEntry<string> CauldronMeals;
        public static ConfigEntry<bool> BlacksmithRepairs;
        public static ConfigEntry<bool> BlacksmithMakesGear;
        public static ConfigEntry<float> GearCooldownSeconds;
        public static ConfigEntry<bool> TraderSkipsOwnGoods;
        public static ConfigEntry<int> TraderDailyStock;
        public static ConfigEntry<bool> TraderItemOfTheWeek;
        public static ConfigEntry<int> TraderWeeklyStock;
        public static ConfigEntry<float> TraderWeeklyPrice;
        public static ConfigEntry<string> TraderItemAges;
        public static ConfigEntry<bool> TraderWindow;
        public static ConfigEntry<float> TraderRisePerBuy;
        public static ConfigEntry<float> TraderMaxRise;
        public static ConfigEntry<bool> TraderSellsStorehouse;
        public static ConfigEntry<float> StorehouseMarkup;
        public static ConfigEntry<bool> TraderBuysValuables;
        public static ConfigEntry<int> TrophyPrice;

        // Keys (local, not synced)
        // 13 - Combat (phase 6)
        public static ConfigEntry<bool> SmartCombat;
        public static ConfigEntry<int> CombatDecisionsPerFrame;
        public static ConfigEntry<float> FollowerEngageRange;
        public static ConfigEntry<float> CorneredRange;
        public static ConfigEntry<float> RangedDistance;
        public static ConfigEntry<float> BlockChance;
        public static ConfigEntry<float> DodgeChance;    // 0.17.0
        public static ConfigEntry<float> DodgeStamina;   // 0.17.0
        public static ConfigEntry<bool> ArmorWorks;        // 0.17.2
        public static ConfigEntry<bool> PlayerDamageRules; // 0.17.2
        public static ConfigEntry<float> EitrRegen;
        public static ConfigEntry<float> HealerHelpsBelow;
        public static ConfigEntry<float> SupportStaffSeconds;
        public static ConfigEntry<bool> FocusFire;
        public static ConfigEntry<bool> KnockOut;
        public static ConfigEntry<float> DownSeconds;
        public static ConfigEntry<float> ReviveHealth;
        public static ConfigEntry<bool> Formations;
        public static ConfigEntry<bool> RaidAlarm;
        public static ConfigEntry<int> RaidEnemyCount;
        public static ConfigEntry<KeyboardShortcut> RoleKey;

        // 14 - Guards and patrols (phase 6)
        public static ConfigEntry<float> GuardEngageRange;
        public static ConfigEntry<int> MaxPatrolPoints;
        public static ConfigEntry<float> PatrolPause;
        public static ConfigEntry<float> PatrolLoopDistance;
        public static ConfigEntry<bool> GuardFuelTopUp;
        public static ConfigEntry<KeyboardShortcut> PatrolKey;
        public static ConfigEntry<KeyboardShortcut> ShiftKey;

        // 15 - While away (phase 7)
        public static ConfigEntry<bool> CatchUp;
        // Phase 8: settlement panel
        public static ConfigEntry<bool> ShowSettlementPanel;
        public static ConfigEntry<float> AlarmMinutes;
        public static ConfigEntry<KeyboardShortcut> PanelKey;
        // Phase 9: companion wheel
        public static ConfigEntry<bool> CompanionWheel;
        public static ConfigEntry<KeyboardShortcut> WheelKey;
        public static ConfigEntry<float> WheelReach;
        public static ConfigEntry<float> WheelAttackRange;
        // Phase 10: route memory
        public static ConfigEntry<bool> RouteMemory;
        public static ConfigEntry<int> MaxRoutes;
        public static ConfigEntry<float> MinRouteLength;
        public static ConfigEntry<int> TroubleCount;
        public static ConfigEntry<bool> Roads;               // 0.16.0
        public static ConfigEntry<int> MaxRoads;             // 0.16.0
        public static ConfigEntry<bool> SteerAroundTrouble;  // 0.16.0
        // 0.15.0: travel
        public static ConfigEntry<bool> FollowThroughPortals;
        public static ConfigEntry<float> FollowThroughRange;
        public static ConfigEntry<bool> FollowersObeyPortalRules;
        public static ConfigEntry<bool> FollowOnShips;
        public static ConfigEntry<float> BoardRange;
        public static ConfigEntry<float> CatchUpMinDays;
        public static ConfigEntry<float> CatchUpMaxDays;
        public static ConfigEntry<string> CatchUpOutput;
        public static ConfigEntry<float> CatchUpMealsPerDay;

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
                "Bronze:5:200:eikthyr, CarrotSeeds:5:40:eikthyr, " +
                "Iron:5:250:elder, TurnipSeeds:5:60:elder, " +
                "SilverOre:5:250:bonemass, Silver:5:400:bonemass, WolfPelt:5:80:bonemass, OnionSeeds:5:60:bonemass, " +
                "BlackMetal:5:500:moder, Barley:10:100:moder, Flax:10:100:moder, " +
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

            ServerCanRun = Admin(cfg, "8 - Server", "ServerRunsVillagers", ServerRunMode.Auto,
                "Whether a dedicated server runs villagers itself when no willing PC is near. Auto: yes when Serverbound is installed on it. " +
                "On: yes. Off: no, the game picks a nearby PC (use this if the server has no mod that runs creatures). A local world always can.");
            ClaimRange = Admin(cfg, "8 - Server", "ClaimRange", 40f,
                "A willing PC takes over a villager when its player comes this close (metres), if nobody nearer already runs it.");
            KeepRange = Admin(cfg, "8 - Server", "KeepRange", 64f,
                "A willing PC keeps running a villager until its player is this far away. Keep it larger than ClaimRange so villagers don't flip back and forth.");
            MinHoldSeconds = Admin(cfg, "8 - Server", "MinHoldSeconds", 10f,
                "After a villager changes hands, it stays put for at least this long.");
            RunOnThisPC = cfg.Bind("8 - Server", "RunVillagersOnThisPC", true,
                "Whether this PC is willing to run villagers near you (moving them, their fights and jobs). Turn off on a weaker PC: " +
                "the server, or a willing friend, runs them instead. Only this PC's setting counts for this PC.");

            PathSearchesPerFrame = Admin(cfg, "9 - Movement", "PathSearchesPerFrame", 2,
                "How many new path searches all villagers together may start in one frame. Others wait a frame (they don't give up).");
            FireMargin = Admin(cfg, "9 - Movement", "FireMargin", 0.8f,
                "How far (metres) villagers keep from the edge of campfires, hearths and other fires that hurt. Torches don't count.");
            TeleportMinPlayerDistance = Admin(cfg, "9 - Movement", "TeleportMinPlayerDistance", 40f,
                "A villager stuck for 20 seconds teleports to where it was going only when no player is this close (metres) to it or its goal.");

            SearchesPerFrame = Admin(cfg, "10 - Jobs v3", "SearchesPerFrame", 2,
                "How many area searches (for a tree, a rock, a bush, a dropped item) all villagers together may start in one frame. Others wait a frame.");
            GiveUpSeconds = Admin(cfg, "10 - Jobs v3", "GiveUpSeconds", 40f,
                "A villager that makes no progress on a target for this long (no swing landed, nothing picked up or stored) drops it and leaves it alone for 2 minutes.");
            ClaimSeconds = Admin(cfg, "10 - Jobs v3", "ClaimSeconds", 60f,
                "How long a villager's claim on a tree, rock, bush or station lasts without being renewed. Other villagers leave claimed targets alone.");
            StockTargets = Admin(cfg, "10 - Jobs v3", "StockTargets",
                "Wood:100, Stone:50, Coal:50, CopperOre:20, TinOre:20, Copper:20, Tin:20, Bronze:20, Iron:25, Raspberry:20, Blueberries:20, Mushroom:20, CookedMeat:20, Carrot:20, Turnip:20",
                "How much of each item a settlement wants, as Item:amount. Villagers with more than one job do the job whose products are furthest below target. " +
                "A Storehouse sign can set its own list, which then replaces this one for its settlement.");
            JobProducts = Admin(cfg, "10 - Jobs v3", "JobProducts",
                "Woodcutter: Wood FineWood RoundLog ElderBark; Miner: Stone CopperOre TinOre IronScrap SilverOre; " +
                "Gatherer: Raspberry Blueberries Cloudberry Mushroom MushroomYellow Thistle Dandelion; " +
                "Stoker: Coal Copper Tin Bronze Iron Silver BlackMetal; Farmer: Carrot Turnip Onion Barley Flax; " +
                "Cook: CookedMeat CookedDeerMeat CookedLoxMeat SerpentMeatCooked CookedWolfMeat CookedChickenMeat CookedHareMeat QueensJam CarrotSoup Sausages TurnipStew",
                "Which items each job makes, for choosing between a villager's jobs. Job: items separated by spaces; jobs separated by semicolons.");
            ShortageMargin = Admin(cfg, "10 - Jobs v3", "ShortageMargin", 0.15f,
                "A villager only switches to a later job on their list when its shortage is this much bigger (0 to 1) than the earlier job's. Stops flip-flopping.");
            JobHoldSeconds = Admin(cfg, "10 - Jobs v3", "JobHoldSeconds", 30f,
                "A villager keeps a job at least this long before switching to another of their jobs, unless the job has nothing to do.");

            Houses = Admin(cfg, "11 - Homes and routine", "Houses", true,
                "Working villagers get a bed of their own in a House (guards prefer a Guardhouse) and the nearest free chest in that building.");
            DailyRoutine = Admin(cfg, "11 - Homes and routine", "DailyRoutine", true,
                "Workers stop at dusk, spend the evening at the Tavern, sleep in their bed and start again at dawn. Off = they work around the clock as before.");
            WakeAt = Admin(cfg, "11 - Homes and routine", "WakeAt", 0.25f,
                "When villagers get up, as a part of the day (0 = midnight, 0.25 = dawn, 0.5 = noon).");
            StopWorkAt = Admin(cfg, "11 - Homes and routine", "StopWorkAt", 0.70f,
                "When villagers stop work for the evening, as a part of the day.");
            BedAt = Admin(cfg, "11 - Homes and routine", "BedAt", 0.76f,
                "When villagers go to bed, as a part of the day. Each villager goes a little later than this (up to 0.02).");
            ShelterFromRain = Admin(cfg, "11 - Homes and routine", "ShelterFromRain", true,
                "Woodcutters, miners, gatherers and farmers go indoors in rain and thunderstorms (not light rain or mist).");
            RestedAfterSleep = Admin(cfg, "11 - Homes and routine", "RestedAfterSleep", 30f,
                "Seconds a villager must spend in bed to wake up rested.");
            RestedMinutes = Admin(cfg, "11 - Homes and routine", "RestedMinutes", 10f,
                "How long being rested lasts (minutes). Rested villagers get back stamina 50% faster and health 25% faster.");
            FoodCarried = Admin(cfg, "11 - Homes and routine", "FoodCarried", 10,
                "How much food a villager carries. At bedtime it puts the rest in its own chest, or takes more from it.");
            Stamina = Admin(cfg, "11 - Homes and routine", "Stamina", true,
                "Villagers have stamina like a player: running and tool swings use it, and food adds to it.");
            BaseStamina = Admin(cfg, "11 - Homes and routine", "BaseStamina", 50f, "Stamina with no food.");
            StaminaRegen = Admin(cfg, "11 - Homes and routine", "StaminaRegen", 6f, "Stamina back per second after a second of rest.");
            RunStaminaPerSecond = Admin(cfg, "11 - Homes and routine", "RunStaminaPerSecond", 8f, "Stamina used per second of running.");
            SwingStamina = Admin(cfg, "11 - Homes and routine", "SwingStamina", 6f, "Stamina used per swing of an axe, pickaxe or weapon at work.");
            FightMeads = Admin(cfg, "11 - Homes and routine", "FightMeads", true,
                "Villagers drink a mead that raises their attack when they're in a fight.");

            CraftSeconds = Admin(cfg, "12 - Crafting and trade", "CraftSeconds", 3f, "Seconds a villager works at a station to make one thing.");
            CookUsesCauldron = Admin(cfg, "12 - Crafting and trade", "CookUsesCauldron", true,
                "Cooks make meals at the cauldron (in the Tavern if there is one) when the ingredients are in the chests.");
            CauldronMeals = Admin(cfg, "12 - Crafting and trade", "CauldronMeals",
                "QueensJam:10, CarrotSoup:10, Sausages:10, TurnipStew:10, BlackSoup:10, OnionSoup:10, ShocklateSmoothie:10, MinceMeatSauce:10",
                "Meals the cook keeps made, as Item:amount. A Tavern sign's list (Shift+E on it) replaces this for its settlement.");
            BlacksmithRepairs = Admin(cfg, "12 - Crafting and trade", "BlacksmithRepairs", true, "The Blacksmith repairs the worn gear of the settlement's workers.");
            BlacksmithMakesGear = Admin(cfg, "12 - Crafting and trade", "BlacksmithMakesGear", true,
                "The Blacksmith makes better armor, or a missing axe or pickaxe, for workers who need it when the materials are in the chests.");
            GearCooldownSeconds = Admin(cfg, "12 - Crafting and trade", "GearCooldownSeconds", 300f,
                "After making something for a villager, the Blacksmith waits this long before making them something else.");
            TraderSkipsOwnGoods = Admin(cfg, "12 - Crafting and trade", "TraderSkipsOwnGoods", true,
                "The trader doesn't sell what the settlement already has in its chests or what its workers make.");
            TraderDailyStock = Admin(cfg, "12 - Crafting and trade", "TraderDailyStock", 5,
                "How many times each item can be bought a day. Refilled every morning. 0 = no limit.");
            TraderItemOfTheWeek = Admin(cfg, "12 - Crafting and trade", "TraderItemOfTheWeek", true,
                "The trader also offers one item of the week at a lower price, a different one every 7 days. It comes from the newest age you've reached " +
                "(the stock lines of the last boss you've beaten), never from an age you haven't reached yet.");
            TraderWeeklyStock = Admin(cfg, "12 - Crafting and trade", "TraderWeeklyStock", 2, "How many times the item of the week can be bought that week, on top of the daily stock.");
            TraderWeeklyPrice = Admin(cfg, "12 - Crafting and trade", "TraderWeeklyPrice", 0.75f,
                "The item of the week's price, as a share of its normal price (0.75 = a quarter off).");
            TraderItemAges = Admin(cfg, "12 - Crafting and trade", "TraderItemAges",
                "CopperOre:eikthyr, Copper:eikthyr, TinOre:eikthyr, Tin:eikthyr, Bronze:eikthyr, BronzeNails:eikthyr, TrollHide:eikthyr, " +
                "SurtlingCore:eikthyr, CarrotSeeds:eikthyr, Carrot:eikthyr, " +
                "IronScrap:elder, IronOre:elder, Iron:elder, IronNails:elder, Chain:elder, ElderBark:elder, Ooze:elder, WitheredBone:elder, " +
                "TurnipSeeds:elder, Turnip:elder, " +
                "SilverOre:bonemass, Silver:bonemass, WolfPelt:bonemass, WolfFang:bonemass, WolfClaw:bonemass, Obsidian:bonemass, " +
                "FreezeGland:bonemass, Crystal:bonemass, JuteRed:bonemass, OnionSeeds:bonemass, Onion:bonemass, " +
                "BlackMetalScrap:moder, BlackMetal:moder, Barley:moder, BarleyFlour:moder, Flax:moder, LinenThread:moder, LoxPelt:moder, " +
                "Needle:moder, Tar:moder, DragonTear:moder, " +
                "Eitr:yagluth, Sap:yagluth, Softtissue:yagluth, Carapace:yagluth, BlackMarble:yagluth, BlackCore:yagluth, Wisp:yagluth, " +
                "RoyalJelly:yagluth, ScaleHide:yagluth, Mandible:yagluth, Bilebag:yagluth, YggdrasilWood:yagluth, JuteBlue:yagluth, " +
                "MushroomJotunPuffs:yagluth, MushroomMagecap:yagluth, " +
                "FlametalOreNew:queen, FlametalNew:queen, FlametalOre:queen, Flametal:queen, AskHide:queen, Grausten:queen, " +
                "MoltenCore:queen, CelestialFeather:queen, CharcoalResin:queen",
                "The boss each item's age opens with, as Item:boss. A trader never sells an item before its boss is beaten, even if a TraderStock line " +
                "says otherwise, and the Storehouse surplus follows it too. Beating Bonemass opens the Mountain (silver) age, Moder the Plains (black metal) age.");
            TraderWindow = Admin(cfg, "12 - Crafting and trade", "TraderWindow", true,
                "Talking to a trader opens the mod's trade window, with buying and selling side by side. Off: the game's shop window for buying, " +
                "and use an item on the trader to sell it.");
            TraderRisePerBuy = Admin(cfg, "12 - Crafting and trade", "TraderRisePerBuy", 0.1f,
                "How much an item's price goes up each time it's bought (0.1 = 10%). It eases back one step a day.");
            TraderMaxRise = Admin(cfg, "12 - Crafting and trade", "TraderMaxRise", 0.5f, "The most a price can go up (0.5 = 50%).");
            TraderSellsStorehouse = Admin(cfg, "12 - Crafting and trade", "TraderSellsStorehouse", true,
                "Other players can buy the Storehouse's surplus (above the stock targets) from your trader. The coins go into the treasury chest (a Market chest, else a Storehouse chest).");
            StorehouseMarkup = Admin(cfg, "12 - Crafting and trade", "StorehouseMarkup", 2f,
                "Storehouse goods sell for this many times what the trader would pay for them (TraderBuys, or the game's value).");
            TraderBuysValuables = Admin(cfg, "12 - Crafting and trade", "TraderBuysValuables", true,
                "The trader also buys anything with a value in the game (gems, amber, necklaces...) at that value, and trophies at TrophyPrice.");
            TrophyPrice = Admin(cfg, "12 - Crafting and trade", "TrophyPrice", 10, "What the trader pays for a trophy, falling as you sell more.");

            const string c13 = "13 - Combat";
            SmartCombat = Admin(cfg, c13, "SmartCombat", true,
                "Villagers fight like players (roles, blocking, bursts of swings) instead of with the monster AI. Off = the old way.");
            CombatDecisionsPerFrame = Admin(cfg, c13, "CombatDecisionsPerFrame", 2, "The most combat decisions made in one frame, across all villagers.");
            FollowerEngageRange = Admin(cfg, c13, "FollowerEngageRange", 20f, "How far from themselves following and waiting villagers go after enemies.");
            CorneredRange = Admin(cfg, c13, "CorneredRange", 6f,
                "Workers don't fight unless an enemy that is after them gets this close; otherwise they run for shelter.");
            RangedDistance = Admin(cfg, c13, "RangedDistance", 12f, "How far archers and mages try to stay from their target.");
            BlockChance = Admin(cfg, c13, "BlockChance", 0.85f, "How often a villager reacts in time to block a swing at them (0 to 1).");
            DodgeChance = Admin(cfg, c13, "DodgeChance", 0.3f,
                "How often a villager rolls out of the way of a swing at them instead of blocking (0 to 1). Tanks never roll.");
            DodgeStamina = Admin(cfg, c13, "DodgeStamina", 15f, "Stamina a roll costs (when villagers use stamina).");
            ArmorWorks = Admin(cfg, c13, "ArmorWorks", true,
                "Villagers' armor takes damage off hits the way a player's does, and worn armor loses durability when hit.");
            PlayerDamageRules = Admin(cfg, c13, "PlayerDamageRules", true,
                "Villagers take hits like a player: no sneak-attack bonus against them, and no double damage while they're staggered.");
            EitrRegen = Admin(cfg, c13, "EitrRegen", 2f, "Eitr a villager gets back per second, when its food gives eitr.");
            HealerHelpsBelow = Admin(cfg, c13, "HealerHelpsBelow", 0.5f, "Healers give a healing mead to you or a villager below this much health (0 to 1).");
            SupportStaffSeconds = Admin(cfg, c13, "SupportStaffSeconds", 20f, "How often a healer casts a support staff (shield or summons) while friends fight.");
            FocusFire = Admin(cfg, c13, "FocusFire", true, "When you hit something, your companions nearby go for it first.");
            KnockOut = Admin(cfg, c13, "KnockOut", true, "Hired villagers are knocked out instead of killed, and can be helped up.");
            DownSeconds = Admin(cfg, c13, "DownSeconds", 90f, "How long a knocked-out villager can lie there before it dies.");
            ReviveHealth = Admin(cfg, c13, "ReviveHealth", 0.25f, "The share of their health a villager gets back when helped up.");
            Formations = Admin(cfg, c13, "Formations", true, "Followers walk in a column on paths, a wedge in the open, and stand in a ring when you stop.");
            RaidAlarm = Admin(cfg, c13, "RaidAlarm", true, "A raid, or a crowd of enemies in the settlement, sends workers indoors and guards to the trouble.");
            RaidEnemyCount = Admin(cfg, c13, "RaidEnemyCount", 4, "How many enemies inside the settlement sound the raid alarm.");

            const string c14 = "14 - Guards and patrols";
            GuardEngageRange = Admin(cfg, c14, "GuardEngageRange", 25f, "How far a guard leaves its route or post to go after an enemy.");
            MaxPatrolPoints = Admin(cfg, c14, "MaxPatrolPoints", 12, "The most lights in one patrol route.");
            PatrolPause = Admin(cfg, c14, "PatrolPause", 3f, "Seconds a guard stops at each patrol point.");
            PatrolLoopDistance = Admin(cfg, c14, "PatrolLoopDistance", 15f,
                "A route whose last point is this close to its first is walked as a loop; otherwise there and back.");
            const string c15 = "15 - While away";
            CatchUp = Admin(cfg, c15, "CatchUp", true,
                "When a settlement loads again after a long time with nobody near, its workers' work for that time is added to the chests.");
            CatchUpMinDays = Admin(cfg, c15, "CatchUpMinDays", 0.25f, "The least time away (in game days) that counts.");
            CatchUpMaxDays = Admin(cfg, c15, "CatchUpMaxDays", 3f, "The most game days of work added at once.");
            CatchUpOutput = Admin(cfg, c15, "CatchUpOutput",
                "Woodcutter=Wood:30; Miner=Stone:20; Gatherer=Raspberry:8; Farmer=auto:6; Cook=CookedMeat:4<RawMeat:4",
                "What one worker adds per game day while away: Job=Item:amount, with <Input:amount for a job that uses something up. " +
                "Farmer=auto picks the crop your chests hold most of. Stokers and Blacksmiths refill fires and lights instead.");
            CatchUpMealsPerDay = Admin(cfg, c15, "CatchUpMealsPerDay", 2f, "Food each worker eats from the chests per game day while away.");
            const string c16 = "16 - Settlement panel";
            ShowSettlementPanel = cfg.Bind(c16, "SettlementPanel", true,
                "E on the settlement banner (or the panel key inside a settlement) opens the settlement panel. Off: E lists the workers as before.");
            AlarmMinutes = Admin(cfg, c16, "AlarmMinutes", 2f, "How long the raid alarm sounded from the panel lasts, in real minutes.");
            const string c18 = "18 - Route memory";
            RouteMemory = Admin(cfg, c18, "RouteMemory", true,
                "Each settlement remembers routes its villagers walked well and reuses them, with no path search, until something blocks them.");
            MaxRoutes = Admin(cfg, c18, "MaxRoutes", 40, "The most routes one settlement remembers (the least used go first).");
            MinRouteLength = Admin(cfg, c18, "MinRouteLength", 12f, "Only trips at least this long (in metres) are remembered.");
            TroubleCount = Admin(cfg, c18, "TroubleCount", 5, "A spot where villagers got stuck this many times is listed as a trouble spot.");
            Roads = Admin(cfg, c18, "Roads", true,
                "Trips from one settlement to another are remembered as roads and reused both ways (both settlements need to be loaded).");
            MaxRoads = Admin(cfg, c18, "MaxRoads", 20, "The most roads to other settlements one settlement remembers (the least used go first).");
            SteerAroundTrouble = Admin(cfg, c18, "SteerAroundTrouble", true,
                "A new path that runs through a trouble spot gets a corner beside it, when there's a clear way round.");
            const string c19 = "19 - Travel";
            FollowThroughPortals = Admin(cfg, c19, "FollowThroughPortals", true,
                "Your followers come with you through portals and dungeon doors.");
            FollowThroughRange = Admin(cfg, c19, "FollowThroughRange", 25f,
                "Followers within this many metres of you when you step through come along.");
            FollowersObeyPortalRules = Admin(cfg, c19, "FollowersObeyPortalRules", true,
                "A follower carrying something a portal won't take (ore, metal, eggs...) stays behind and waits, as you would have to.");
            FollowOnShips = Admin(cfg, c19, "FollowOnShips", true,
                "Your followers get on your ship and ride in a seat or on the deck, and get off when you're back on land.");
            BoardRange = Admin(cfg, c19, "BoardRange", 12f,
                "A follower within this many metres of you gets on when you board a ship.");
            const string c17 = "17 - Companion wheel";
            CompanionWheel = cfg.Bind(c17, "CompanionWheel", true, "Hold the wheel key for a wheel of orders for the villagers with you.");
            WheelReach = cfg.Bind(c17, "WheelReach", 40f, "Your villagers waiting within this many metres count as with you on the wheel (followers always do).");
            WheelAttackRange = Admin(cfg, c17, "WheelAttackRange", 40f, "How far a villager goes after a creature you pointed at with \"Attack my target\".");
            WheelKey = cfg.Bind("5 - Keys", "WheelKey", new KeyboardShortcut(KeyCode.T),
                "Hold for the companion wheel, point at a slice and let go. A slice with > opens more; then click. Look at a villager first for their own slices.");
            PanelKey = cfg.Bind("5 - Keys", "PanelKey", new KeyboardShortcut(KeyCode.Y), "Opens or closes the panel of the settlement you're standing in.");
            GuardFuelTopUp = Admin(cfg, c14, "GuardFuelTopUp", true, "Guards top up a light on their route when it is below 30% fuel.");

            DebugLog = cfg.Bind("7 - Debug", "DetailedLog", false, "Writes what each working villager scans for, targets and gives up on to the BepInEx log (LogOutput.log). Turn on when something doesn't work and send the log.");

            JobKey = cfg.Bind("5 - Keys", "JobKey", new KeyboardShortcut(KeyCode.J), "Look at your villager and press this to change their job.");
            RecallKey = cfg.Bind("5 - Keys", "RecallKey", new KeyboardShortcut(KeyCode.G), "Calls your following villagers to you.");
            Job2Key = cfg.Bind("5 - Keys", "SecondJobKey", new KeyboardShortcut(KeyCode.H), "Look at your villager and press this to change their second job (or clear it).");
            MoveKey = cfg.Bind("5 - Keys", "MoveToBedKey", new KeyboardShortcut(KeyCode.K), "Look at your villager and press this, then press E on a bed in a House to make it theirs.");
            RoleKey = cfg.Bind("5 - Keys", "RoleKey", new KeyboardShortcut(KeyCode.U), "Look at your villager and press this to change their fighting role.");
            PatrolKey = cfg.Bind("5 - Keys", "PatrolKey", new KeyboardShortcut(KeyCode.L),
                "Look at your guard and press this, then E on lights in order and E on the guard to set their patrol route. Again to cancel.");
            ShiftKey = cfg.Bind("5 - Keys", "ShiftKey", new KeyboardShortcut(KeyCode.L, KeyCode.LeftShift), "Look at your guard and press this to change their shift (all day, day, night).");
            Job3Key = cfg.Bind("5 - Keys", "ThirdJobKey", new KeyboardShortcut(KeyCode.H, KeyCode.LeftShift), "Look at your villager and press this to change their third job (or clear it).");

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
        public static Dictionary<string, int> DefaultTargets = new Dictionary<string, int>();
        public static Dictionary<string, int> DefaultMeals = new Dictionary<string, int>();
        public static Dictionary<Villager.JobType, List<string>> Products = new Dictionary<Villager.JobType, List<string>>();

        private static void SettingChanged()
        {
            WoodSet = ToSet(WoodItems.Value);
            MineSet = ToSet(MineItems.Value);
            GatherSet = ToSet(GatherItems.Value);
            MineTargetParts = Split(MineTargets.Value).Select(s => s.ToLowerInvariant()).ToList();
            GatherExcludeParts = Split(GatherExclude.Value).Select(s => s.ToLowerInvariant()).ToList();
            DefaultTargets = ParseTargets(StockTargets.Value);
            DefaultMeals = ParseTargets(CauldronMeals.Value);
            Products = ParseProducts(JobProducts.Value);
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

        /// <summary>TraderItemAges as prefab (lower case) to boss key. Bad entries are skipped.</summary>
        public static Dictionary<string, string> ParseAges()
        {
            var d = new Dictionary<string, string>();
            foreach (string part in Split(TraderItemAges.Value))
            {
                string[] f = part.Split(':');
                if (f.Length < 2 || f[0].Trim().Length == 0) continue;
                d[f[0].Trim().ToLowerInvariant()] = BossKey(f[1]);
            }
            return d;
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

        /// <summary>Item:amount list (comma, semicolon or new line between entries). Item names match prefab names, any case.</summary>
        public static Dictionary<string, int> ParseTargets(string s)
        {
            var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string part in (s ?? "").Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = part.Split(':');
                if (kv.Length < 2 || !int.TryParse(kv[1].Trim(), out int amount) || kv[0].Trim().Length == 0) continue;
                d[kv[0].Trim()] = Mathf.Max(0, amount);
            }
            return d;
        }

        public static string TargetsToText(Dictionary<string, int> d) => string.Join(", ", d.Select(kv => kv.Key + ":" + kv.Value));

        private static Dictionary<Villager.JobType, List<string>> ParseProducts(string s)
        {
            var d = new Dictionary<Villager.JobType, List<string>>();
            foreach (string part in (s ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = part.Split(':');
                if (kv.Length < 2 || !Enum.TryParse(kv[0].Trim(), true, out Villager.JobType job)) continue;
                d[job] = kv[1].Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList();
            }
            return d;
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
