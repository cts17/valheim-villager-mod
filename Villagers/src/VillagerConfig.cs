using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace Villagers
{
    internal static class VillagerConfig
    {
        // Hiring
        public static ConfigEntry<int> MaxFollowers;
        public static ConfigEntry<int> HireFoodAmount;

        // Survival
        public static ConfigEntry<float> BaseHealth;
        public static ConfigEntry<float> FoodHealthMultiplier;
        public static ConfigEntry<float> FoodDurationMultiplier;
        public static ConfigEntry<float> RegenMultiplier, CalmRegen;
        public static ConfigEntry<float> MeadHealthThreshold;
        public static ConfigEntry<float> MaxCarryWeight;
        public static ConfigEntry<float> RespawnMinutes;
        public static ConfigEntry<bool> ReclaimTombstone;
        public static ConfigEntry<float> ReclaimFollowRange, ReclaimHomeRange;
        public static ConfigEntry<int> DailyWage, WageStrikeDays;
        public static ConfigEntry<bool> WorkersNeedFood;

        // Spawning
        public static ConfigEntry<bool> SpawnEnabled;
        public static ConfigEntry<float> SpawnChance;
        public static ConfigEntry<float> SpawnInterval;

        // Settlement and jobs
        public static ConfigEntry<float> SettlementRadius;     // the default for a new stone (each has its own now)
        public static ConfigEntry<float> SettlementRadiusMax;  // the top of the panel's slider
        public static ConfigEntry<float> AvoidBuildingsDistance;
        public static ConfigEntry<string> WoodItems;
        public static ConfigEntry<string> MineItems;
        public static ConfigEntry<string> MineTargets;
        public static ConfigEntry<string> GatherItems;
        public static ConfigEntry<string> GatherExclude;
        public static ConfigEntry<bool> StokerFillFires;
        public static ConfigEntry<string> StokerKilnWood;
        public static ConfigEntry<float> ArmorScale;
        public static ConfigEntry<bool> LandingHold;
        public static ConfigEntry<float> LandingHoldSeconds;
        public static ConfigEntry<bool> AvoidLava;
        public static ConfigEntry<bool> NeedsOn, NeedsSkillGain, UnhappyBreaks, StewardGathersCoins;
        public static ConfigEntry<bool> Friendships, RivalArguments;
        public static ConfigEntry<bool> UnhappyLeave, Feasts, HuginTips, ChestLabels, BardCarries; public static ConfigEntry<int> UnhappyLeaveDays, FeastEveryDays;
        public static ConfigEntry<float> StewardTrainXp, StewardTrainSeconds, StewardTrainMinutes;
        public static ConfigEntry<bool> TraitsOn; public static ConfigEntry<int> TraitsPerVillager;
        public static ConfigEntry<bool> QuestBoardOn; public static ConfigEntry<int> QuestBoardMax, QuestsPerDay; public static ConfigEntry<string> QuestRarity;
        public static ConfigEntry<float> QuestHappiness, QuestAskerHappiness, QuestEliteBonus, QuestCoinMultiplier, TrophyDropBoost; public static ConfigEntry<int> QuestCoinCap; public static ConfigEntry<string> QuestXpByBiome; public static ConfigEntry<bool> StewardQuests;

        // Jobs
        public static readonly TraderValue<bool> TraderPaysOwner = new TraderValue<bool>(c => c.PaysOwner); // villagers.traders.yaml
        public static readonly TraderValue<int> MarketDefaultDemand = new TraderValue<int>(c => c.DefaultDemand); // villagers.traders.yaml
        public static readonly TraderValue<float> MarketRecoveryDays = new TraderValue<float>(c => c.SellLimitDays); // villagers.traders.yaml; SellLimitDays
        public static readonly TraderValue<int> MarketSellGrace = new TraderValue<int>(c => c.SellGrace);
        public static readonly TraderValue<int> MarketSellLimit = new TraderValue<int>(c => c.SellLimit);
        public static ConfigEntry<int> FarmerSeedFetch;
        public static ConfigEntry<float> FieldGateMaxSize;
        public static ConfigEntry<int> FarmerGrid;
        public static ConfigEntry<Perf.Mode> PerformanceMode;
        public static ConfigEntry<float> SimpleLooksBeyond;
        public static ConfigEntry<bool> VillagerNavMesh; public static ConfigEntry<float> NavMeshStep;
        public static ConfigEntry<float> NavMeshHeight;
        public static ConfigEntry<bool> StairLinks, PassThroughTames, PassThroughPeople, NoDigging; // people
        public static ConfigEntry<bool> Newcomers; public static ConfigEntry<float> NewcomerChance, NewcomerHappiness;
        public static ConfigEntry<int> NewcomerMeals, NewcomerMax;
        public static ConfigEntry<float> HealerRate, HealerAbove; public static ConfigEntry<bool> HealerOmens;
        public static ConfigEntry<bool> PaidRaising, RaiseAtTombstone, Gatherings;
        public static ConfigEntry<int> RaiseCost, TombRaiseCost;
        public static ConfigEntry<float> BlessMinutes, GatherCheer, SiteHealing;
        public static ConfigEntry<bool> PriestVisits, SiteGrades; public static ConfigEntry<float> VisitMinutes, VisitCheer, VisitMends, SiteGradeCheer, SiteGradeBless, SiteTrophyShield;
        public static ConfigEntry<int> GatherEvery, BardComfort; public static ConfigEntry<string> BardTracks;
        public static ConfigEntry<float> BardVolume, BardMusicDuck, BardFullWithin; // this PC
        public static ConfigEntry<bool> Expeditions, CampVoyages, CampSupplies, CampTrouble, CampGrowth, CampReplant; public static ConfigEntry<int> CampShaft; public static ConfigEntry<float> CampScanRadius;
        public static ConfigEntry<bool> CampWood, CampGathering, CampGame, CampFish; public static ConfigEntry<int> CampGameShare, CampFishShare;
        public static ConfigEntry<float> CartOre, ShipOre; // in place of ExpeditionOre
        public enum CouplesMode { ManAndWoman, Any }
        public static ConfigEntry<bool> Families, MarriageBlessing, PlayerMarriage, FamilyNames, FamilyChildren, ChildBodies, OneParentStays;
        public static ConfigEntry<bool> SettlementWinter, WinterDeaths;
        public static ConfigEntry<int> WinterWood, WinterSickDays, WinterDeathDays, WinterDeathsADay, WinterWarnDays, WinterGoodDay, WinterBadDay, WinterDeathReputation;
        public static ConfigEntry<float> WinterColdUnhappiness;
        public static ConfigEntry<bool> SpringTax, TaxSteward, TaxCollector;
        public static ConfigEntry<string> TaxRates;
        public static ConfigEntry<int> TaxPaid, TaxUnpaid, TaxWarnDays;
        public static ConfigEntry<CouplesMode> Couples;
        public static ConfigEntry<string> CourtGifts;
        public static ConfigEntry<float> MarriedHappiness, ApartUnhappiness, QuarrelUnhappiness, GriefUnhappiness;
        public static ConfigEntry<int> CourtFriendship, CourtChance, CourtDays, MarriedLearning, SpouseDefence, QuarrelChance, PartDays, GriefDays, PlayerCourtPoints, PlayerCourtDays,
            CourtGiftPoints, CourtTalkPoints, CourtTimePoints, CourtErrandPoints, AskAgainDays, RefusalDays, WeddingTries,
            ChildDays, ChildAfterDays, ChildChance, ChildGapDays, ChildrenPerCouple, ChildrenPerSettlement, ChildrenPerWorld, ChildLevelShare;
        public static ConfigEntry<bool> SettlementTiers, TierChecklist, PrestigeRaises; public static ConfigEntry<string> TierWorkerCaps, TierRanges, TierBosses; public static ConfigEntry<int> LateBossWorkers;
        public static ConfigEntry<float> ExpeditionCryptIron; public static ConfigEntry<int> ExpeditionCryptGuards, CryptHolds; public static ConfigEntry<bool> CampWorldRate, CampCarts;
        public static ConfigEntry<bool> SettlementReputation; public static ConfigEntry<string> ReputationMarks; public static ConfigEntry<int> ReputationQuest, ReputationRaid, ReputationFeast, ReputationNeighbour, ReputationBoss, ReputationLeaver, ReputationSeasonMax, ReputationSeasonDays;
        public static ConfigEntry<bool> KeepLoadedServer, KeepLoadedHost, KeepLoadedWorkers; public static ConfigEntry<int> KeepLoadedMax, KeepLoadedZones;
        public static ConfigEntry<bool> KeepLoadedViaFgn;
        public static ConfigEntry<bool> KeepLoadedVcp;
        public static ConfigEntry<bool> Chatter, Greetings, NeedTags; public static ConfigEntry<float> ChatterSeconds, ChatterGapAway, ChatterGapSettlement, GreetMinutes;
        public static ConfigEntry<float> StopRange, StopSeconds, WandererStopRange, WandererStopSeconds;
        public static ConfigEntry<bool> SocialPause, Reactions, AnswerEmotes, CompanionBanter, Fidgets; public static ConfigEntry<float> Liveliness;
        public static ConfigEntry<bool> Pastimes; public static ConfigEntry<float> PastimeCheer;
        public static ConfigEntry<bool> Saga, Bynames; public static ConfigEntry<int> SagaMax, BynameRaids; public static ConfigEntry<float> BynameHours;
        public static ConfigEntry<bool> Compost; public static ConfigEntry<string> CompostItems;
        public static ConfigEntry<int> CompostPer, CompostHolds, CompostCovers, CompostKept;
        public static ConfigEntry<float> CompostMinutes, CompostTwoExtra, CompostOneExtra;
        public static HashSet<string> CompostSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public static ConfigEntry<int> HerderMin, HerderMax, HerderMeatTarget; public static ConfigEntry<string> HerderButcher, HerderDrops;
        public static HashSet<string> HerderDropSet = new HashSet<string>();
        public static ConfigEntry<float> ForestRadius;
        public static ConfigEntry<float> ChestReach;
        public static ConfigEntry<float> FishMarkerRadius;

        // Server
        public enum ServerRunMode { Auto, On, Off }
        public static ConfigEntry<ServerRunMode> ServerCanRun;
        public static ConfigEntry<float> ClaimRange;
        public static ConfigEntry<float> KeepRange;
        public static ConfigEntry<float> MinHoldSeconds;
        public static ConfigEntry<bool> RunOnThisPC;

        // Movement
        public static ConfigEntry<float> PathMsPerFrame;
        public static ConfigEntry<float> FireMargin;
        public static ConfigEntry<float> TeleportMinPlayerDistance;
        public static ConfigEntry<float> StuckTeleportSeconds, StuckTeleportSecondsWatched;
        public static ConfigEntry<float> SameFloorHeight;
        public static ConfigEntry<float> ShortRouteSeconds;
        public static ConfigEntry<bool> SettlementMap;
        public static ConfigEntry<float> MapGridSize; public static ConfigEntry<bool> MapFirst;
        public static ConfigEntry<bool> UiLayer;
        public static ConfigEntry<int> UiSortingOrder;
        public static ConfigEntry<bool> UiBuildOnce, UiPrebuild;
        public static ConfigEntry<bool> ResetPanelPositions;
        public static ConfigEntry<int> TraderSellAllLimit;
        public static ConfigEntry<float> MapMsPerFrame;
        public static ConfigEntry<bool> Ladders;
        public static ConfigEntry<bool> LedgeCheck;
        public static ConfigEntry<float> SafeDrop;
        public static ConfigEntry<bool> PreferPaths, PathSpeed;
        public static ConfigEntry<float> PathCost;
        public static ConfigEntry<bool> DoorLineup;
        public static ConfigEntry<bool> WayGraph, DungeonWays, DungeonMainFloor; public static ConfigEntry<float> WayGraphMinDistance, WayGraphLinkRange;

        // Job running
        public static ConfigEntry<int> SearchesPerFrame;
        public static ConfigEntry<float> GiveUpSeconds;
        public static ConfigEntry<float> ClaimSeconds;
        public static ConfigEntry<string> StockTargets;
        public static ConfigEntry<string> JobProducts;
        public static ConfigEntry<float> JobHoldSeconds;

        // homes, routine, stamina
        public static ConfigEntry<bool> Houses;
        public static ConfigEntry<bool> DailyRoutine;
        public static ConfigEntry<float> WakeAt;
        public static ConfigEntry<float> DayShiftMinutes, EveningShiftMinutes, NoNightGuardPenalty, EveningJobPenalty;
        public static ConfigEntry<bool> ShiftRefusals, SleepWithYou;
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

        // crafting and the trader
        public static ConfigEntry<float> CraftSeconds;
        public static ConfigEntry<bool> CookUsesCauldron;
        public static ConfigEntry<string> AutoCraftDishes;
        public static ConfigEntry<string> AutoCraftBeers;
        public static ConfigEntry<bool> BlacksmithRepairs;
        public static ConfigEntry<int> ArmoryReserve;
        public static ConfigEntry<bool> ArmorySwaps;
        public static ConfigEntry<bool> ArmoryRecycle;
        public static ConfigEntry<bool> BlacksmithMakesGear;
        public static ConfigEntry<float> GearCooldownSeconds;
        public static ConfigEntry<bool> BlacksmithUpgrades, OnlyKnownRecipes;
        public static ConfigEntry<bool> VillagerRequests;
        public static ConfigEntry<float> AggressiveEngageRange, FollowerLeash;
        public static ConfigEntry<bool> FollowerCatchUp;
        public static ConfigEntry<float> CatchUpDistance, CatchUpMaxDistance;
        public static ConfigEntry<float> CatchUpCheckSeconds, CatchUpFarSeconds, CatchUpStuckDistance, CatchUpStuckSeconds;
        public static ConfigEntry<float> CatchUpSprintSeconds, CatchUpSprintSpeed, FollowerDisengageDistance;
        public static ConfigEntry<float> FollowerSpeed;
        public static ConfigEntry<bool> FollowerFreeRunning;
        public static ConfigEntry<bool> FollowersPickUp;
        public static ConfigEntry<float> FollowerPickupRange;
        public static ConfigEntry<int> VillagerQuickSlots;
        public static readonly TraderValue<bool> TraderSkipsOwnGoods = new TraderValue<bool>(c => c.SkipsOwnGoods); // villagers.traders.yaml
        public static readonly TraderValue<int> TraderDailyStock = new TraderValue<int>(c => c.DailyStock); // villagers.traders.yaml
        public static readonly TraderValue<bool> TraderItemOfTheWeek = new TraderValue<bool>(c => c.ItemOfTheWeek); // villagers.traders.yaml
        public static readonly TraderValue<int> TraderWeeklyStock = new TraderValue<int>(c => c.WeeklyStock); // villagers.traders.yaml
        public static readonly TraderValue<float> TraderWeeklyPrice = new TraderValue<float>(c => c.WeeklyPrice); // villagers.traders.yaml
        public static readonly TraderValue<bool> TraderWindow = new TraderValue<bool>(c => c.Window); // villagers.traders.yaml
        public static readonly TraderValue<float> TraderRisePerBuy = new TraderValue<float>(c => c.RisePerBuy); // villagers.traders.yaml
        public static readonly TraderValue<float> TraderMaxRise = new TraderValue<float>(c => c.MaxRise); // villagers.traders.yaml
        public static readonly TraderValue<bool> TraderSellsStorehouse = new TraderValue<bool>(c => c.SellsStorehouse); // villagers.traders.yaml
        public static readonly TraderValue<float> StorehouseMarkup = new TraderValue<float>(c => c.StorehouseMarkup); // villagers.traders.yaml
        public static readonly TraderValue<bool> TraderBuysValuables = new TraderValue<bool>(c => c.BuysValuables); // villagers.traders.yaml
        public static readonly TraderValue<int> TrophyPrice = new TraderValue<int>(c => c.TrophyPrice); // villagers.traders.yaml

        // Keys (local, not synced)
        // 13 - Combat
        public static ConfigEntry<bool> SmartCombat;
        public static ConfigEntry<int> CombatDecisionsPerFrame;
        public static ConfigEntry<float> FollowerEngageRange;
        public static ConfigEntry<float> CorneredRange;
        public static ConfigEntry<float> RangedDistance;
        public static ConfigEntry<float> BlockChance;
        public static ConfigEntry<float> DodgeChance;
        public static ConfigEntry<bool> MeleeTactics;
        public static ConfigEntry<int> ComboHits;
        public static ConfigEntry<bool> WeaponStamina;
        public static ConfigEntry<float> ParryChance, ParryChanceMax, StepOutChance, StaminaReserve, BlockReaction;
        public static ConfigEntry<bool> CombatSpacing;
        public static ConfigEntry<float> SpacingPatience;
        public static ConfigEntry<bool> BowAimFix;
        public static ConfigEntry<bool> WeaponAwareCombat, SpearThrow, AutoRole;
        public static ConfigEntry<bool> GroupClear, Flanking;
        public static ConfigEntry<int> GroupSize;
        public static ConfigEntry<bool> FightOnlyWhatTheySee;
        public static ConfigEntry<bool> BowDraw, BowLead;
        public static ConfigEntry<bool> ArrowsLikeBetterArchery;
        public static ConfigEntry<bool> EpicLootEffects;
        public static ConfigEntry<float> EpicLootStrength;
        public static ConfigEntry<float> BreakOffSeconds, DefendRange;
        public static ConfigEntry<float> RetreatSeconds, RetreatCooldown;
        public static ConfigEntry<float> SettlementStoneLower; // key SettlementStoneExtraDepth
        public static ConfigEntry<bool> IndoorFights;
        public static ConfigEntry<float> BowMinDraw, BowFullDrawRange;
        public static ConfigEntry<float> BowShootRange;
        public static ConfigEntry<int> ArcherArrows;
        public static ConfigEntry<float> DodgeStamina;
        public static ConfigEntry<bool> ArmorWorks;
        public static ConfigEntry<bool> PlayerDamageRules;
        public static ConfigEntry<float> EitrRegen;
        public static ConfigEntry<float> HealerHelpsBelow;
        public static ConfigEntry<float> SupportStaffSeconds;
        public static ConfigEntry<float> HealerMeadSeconds;
        public static ConfigEntry<bool> FocusFire;
        public static ConfigEntry<bool> KnockOut;
        public static ConfigEntry<float> DownSeconds;
        public static ConfigEntry<bool> PlayerKnockOut, PlayerDownAlone, DownBeacon;
        public static ConfigEntry<float> ReviveHealth, HelpUpWaitSeconds, SafeSeconds;
        public static ConfigEntry<bool> Formations;
        public static ConfigEntry<float> FollowDistance;
        public static ConfigEntry<bool> RaidAlarm;
        public static ConfigEntry<int> RaidEnemyCount;
        public static ConfigEntry<bool> CrowdAlarm, CallGuards; public static ConfigEntry<float> DangerRange, GuardCallSeconds;

        // 14 - Guards and patrols
        public static ConfigEntry<float> GuardEngageRange;
        public static ConfigEntry<int> MaxPatrolPoints;
        public static ConfigEntry<float> PatrolPause;
        public static ConfigEntry<bool> GuardAutoPatrol;
        public static ConfigEntry<float> PatrolLoopDistance;
        public static ConfigEntry<float> TrophyDamage, BossTrophyDamage;
        public static ConfigEntry<bool> TrainingYard; public static ConfigEntry<float> YardMinutes, YardXp; public static ConfigEntry<int> YardPastCap;
        public static ConfigEntry<bool> GuardFuelTopUp;

        // 15 - While away
        public static ConfigEntry<bool> CatchUp;
        // settlement panel
        public static ConfigEntry<bool> ShowSettlementPanel;
        public static ConfigEntry<float> AlarmMinutes;
        public static ConfigEntry<KeyboardShortcut> PanelKey;
        // companion wheel
        public static ConfigEntry<bool> CompanionWheel;
        public static ConfigEntry<bool> GameWheel;
        public static ConfigEntry<KeyboardShortcut> WheelKey;
        public static ConfigEntry<float> WheelReach;
        public static ConfigEntry<float> WheelAttackRange;
        public static ConfigEntry<bool> PointOrders;
        public static ConfigEntry<int> PointWorkers;
        public static ConfigEntry<float> PointWorkArea;
        public static ConfigEntry<bool> PointPickup;
        public static ConfigEntry<bool> MimicOrders;
        public static ConfigEntry<bool> DoorKeepOut;
        public static ConfigEntry<float> MimicRange;
        public static ConfigEntry<KeyboardShortcut> PointKey;
        public static ConfigEntry<float> PointRange, PointGiveUpSeconds;
        // route memory
        public static ConfigEntry<bool> RouteMemory;
        public static ConfigEntry<int> MaxRoutes;
        public static ConfigEntry<float> MinRouteLength;
        public static ConfigEntry<int> TroubleCount;
        public static ConfigEntry<bool> Roads;
        public static ConfigEntry<int> MaxRoads;
        public static ConfigEntry<bool> SteerAroundTrouble;
        // travel
        public static ConfigEntry<bool> FollowThroughPortals;
        public static ConfigEntry<float> FollowThroughRange;
        public static ConfigEntry<bool> FollowersObeyPortalRules;
        public static ConfigEntry<bool> FollowOnShips, CompanionsSteer, SailToPin, BringShips, CargoShips, FishingBoats, TradeVoyages; public static ConfigEntry<int> BoatFish;
        public static ConfigEntry<float> BoardRange; public static ConfigEntry<bool> BoardOnFoot; public static ConfigEntry<bool> TownVisits; public static ConfigEntry<bool> ShipCombat; public static ConfigEntry<float> ShipShootRange;
        public static ConfigEntry<float> CatchUpMinDays;
        public static ConfigEntry<float> CatchUpMaxDays;
        public static ConfigEntry<string> CatchUpOutput;

        // levels
        public static ConfigEntry<bool> Levels;
        public static ConfigEntry<bool> LevelsInWork;
        public static ConfigEntry<float> SkillPerLevel;
        public static ConfigEntry<int> StartLevel;
        public static ConfigEntry<int> StartLevelMax;
        public static ConfigEntry<string> XpTable, PrestigeTiers;
        public static ConfigEntry<float> CompanionXpFactor, KillXpPerHealth, AboveCapFactor, BossXpRange, BossRepeat;
        public static ConfigEntry<int> WorkerCapPerBoss, CompanionCapPerBoss, PrestigeLevel, MaxKeptSpecs;
        public static ConfigEntry<bool> BossXpOn, PrestigeOn;
        public static ConfigEntry<float> XpPerHit;
        public static ConfigEntry<float> XpPerWork;
        public static ConfigEntry<bool> LevelsSpeedWork;
        public static ConfigEntry<bool> LevelSteadyGains, LevelMilestones;
        public static ConfigEntry<float> LevelRunSpeed;
        public static ConfigEntry<bool> Specialisations;
        public static ConfigEntry<int> SpecFirstLevel, SpecSecondLevel;
        public static ConfigEntry<bool> MapPins;                    // the villager list
        public static ConfigEntry<int> PinIcon;
        public static ConfigEntry<bool> ZoneMapShaded, PinJobIcons;
        public static ConfigEntry<bool> FollowerHud; public static ConfigEntry<float> FollowerHudX, FollowerHudY;
        public static ConfigEntry<float> RosterSeconds;
        public static ConfigEntry<KeyboardShortcut> RosterKey;

        // hunting and fishing
        public static ConfigEntry<string> HuntTargets;
        public static ConfigEntry<string> HuntItems;
        public static ConfigEntry<float> HuntRange;
        public static ConfigEntry<float> HuntBowRange;
        public static ConfigEntry<float> FishRange;
        public static ConfigEntry<float> FishSeconds;
        public static ConfigEntry<float> FishChance;
        public static ConfigEntry<string> FishTable;
        public static ConfigEntry<int> FishBaitFetch;
        public static ConfigEntry<float> AwayMealsPerDay;

        public static ConfigEntry<float> StuckWatchSeconds;
        // "05 - Work, all jobs"
        public static ConfigEntry<bool> RespectWards;
        public static ConfigEntry<bool> ToolsFromChests;
        public static ConfigEntry<float> ToolReturnSeconds;
        public static ConfigEntry<float> StandSpotAfter;
        public static ConfigEntry<int> StandSpotTries;
        public static ConfigEntry<int> DrySwings;
        public static ConfigEntry<bool> LowChop;
        public static ConfigEntry<float> LowChopBelow;
        public static ConfigEntry<bool> TablesLookSet;
        public static ConfigEntry<string> CookStations;
        public static HashSet<string> CookStationSet = new HashSet<string>();
        // "05 - Work, all jobs", when to stop
        public static ConfigEntry<bool> DropJunk;
        public static ConfigEntry<string> JunkItems;
        public static HashSet<string> JunkSet = new HashSet<string>();
        public static ConfigEntry<int> CookRawReserve;
        public static ConfigEntry<int> FarmerSeedReserve;
        public static ConfigEntry<bool> FarmersRestInWinter;
        public static ConfigEntry<bool> IdleLife;
        public static ConfigEntry<bool> IdleTavern;
        public static ConfigEntry<float> IdleCheckSeconds;
        public static ConfigEntry<float> IdleStartSeconds;
        public static ConfigEntry<float> IdleRadius;
        public static ConfigEntry<bool> IdleChores;
        public static ConfigEntry<float> IdleChoreRadius;
        public static ConfigEntry<bool> IdleSit;
        public static ConfigEntry<bool> IdleWander;
        public static ConfigEntry<bool> IdleSpeech;
        public static ConfigEntry<float> IdleSpeechSeconds;
        public static ConfigEntry<float> IdleSpeechRange;
        public static ConfigEntry<KeyboardShortcut> RecallKey, FormPartyKey;
        public static ConfigEntry<KeyboardShortcut> WheelBackKey, CloseWindowsKey;

        public static void Bind(ConfigFile cfg)
        {
            // Old defaults are moved to new ones once, on the first start after the update that changed them. At every start, a
            // value an owner had chosen was put back whenever it happened to be an old default.
            ConfigEntry<int> version = cfg.Bind("01 - General", "ConfigVersion", 0,
                new ConfigDescription("Kept by the mod: which of its old defaults this file has been moved on from. Leave it as it is.", null,
                    new ConfigurationManagerAttributes { Browsable = false }));
            bool old = version.Value < 1;

            MaxFollowers = Admin(cfg, "01 - General", "MaxFollowers", 4, "How many villagers can follow you at once, and how many you can mark as companions. Settled workers don't count.");
            HireFoodAmount = Admin(cfg, "01 - General", "HireFoodAmount", 5, "How many of one food you hand over to hire a villager instead of coins. Only when hire_with_food is true in villagers.hiring.yaml.");

            BaseHealth = Admin(cfg, "10 - Needs, routine and levels", "BaseHealth", 25f, "Max health with no food eaten.");
            FoodHealthMultiplier = Admin(cfg, "10 - Needs, routine and levels", "FoodHealthMultiplier", 1f, "Multiplies the health each food gives.");
            FoodDurationMultiplier = Admin(cfg, "10 - Needs, routine and levels", "FoodDurationMultiplier", 1f, "Multiplies how long food lasts. 2 = twice as long.");
            RegenMultiplier = Admin(cfg, "10 - Needs, routine and levels", "RegenMultiplier", 1f, "Multiplies healing from food (applied every 10 seconds).");
            CalmRegen = Admin(cfg, "10 - Needs, routine and levels", "CalmRegen", 0.1f, "The share of their max health a villager gets back for every 10 seconds out of combat (0.1 = 10%), on top of what food, rest and Epic Loot give. 0: none.");
            MeadHealthThreshold = Admin(cfg, "10 - Needs, routine and levels", "MeadHealthThreshold", 0.4f, "Drink a healing mead below this share of max health (0 to 1).");
            MaxCarryWeight = Admin(cfg, "10 - Needs, routine and levels", "MaxCarryWeight", 300f, "Workers go store their haul once the pack is this heavy. Worn gear that lets them carry more, such as Megingjord, adds to it.");
            RespawnMinutes = Admin(cfg, "10 - Needs, routine and levels", "RespawnMinutes", 10f, "Minutes before a dead villager comes back.");
            ReclaimTombstone = Admin(cfg, "10 - Needs, routine and levels", "ReclaimTombstone", true,
                "A villager who comes back after dying walks to their tombstone and takes their things back. Off: you loot it yourself.");
            ReclaimFollowRange = Admin(cfg, "10 - Needs, routine and levels", "ReclaimFollowRange", 60f,
                "A follower goes for their tombstone when it's within this many metres of you.");
            ReclaimHomeRange = Admin(cfg, "10 - Needs, routine and levels", "ReclaimHomeRange", 200f,
                "A worker goes for their tombstone when it's within this many metres of their settlement.");
            DailyWage = Admin(cfg, "04 - Settlement", "DailyWage", 0,
                "Coins each worker at a settlement takes from its chests every game day (a Market chest first). 0 = no wages. The Life tab of a villager's window shows what they're owed, with a button to pay it from your own coins.");
            WageStrikeDays = Admin(cfg, "04 - Settlement", "WageStrikeDays", 2,
                "With wages on, a worker owed this many days of wages stops working until the chests have the coins. Guards on duty keep their watch all the same. 0 = they never stop.");
            WorkersNeedFood = Admin(cfg, "10 - Needs, routine and levels", "WorkersNeedFood", true,
                "Workers with no food fetch it from settlement chests, and rest if there is none. Once a settlement has a dining table they eat only what's set out on its tables. Only its Cook may eat from the chests then, when the tables have nothing left.");

            SpawnEnabled = Admin(cfg, "01 - General", "SpawnEnabled", true, "Wandering villagers spawn in the world. Changes count at once, for everyone.");
            SpawnChance = Admin(cfg, "01 - General", "SpawnChance", 8f, "Percent chance per spawn check.");
            SpawnInterval = Admin(cfg, "01 - General", "SpawnInterval", 900f, "Seconds between spawn checks.");

            // a new name, so configs that still say 30 take the new default of 60.
            SettlementRadius = Admin(cfg, "04 - Settlement", "DefaultSettlementRadius", 60f,
                "Radius of a settlement stone's area, in meters, until someone moves the Range slider in its window (each stone keeps its own).");
            SettlementRadiusMax = Admin(cfg, "04 - Settlement", "SettlementRadiusMax", 150f,
                "The largest range the slider in a settlement's window allows, in meters (the smallest is 15). A bigger area means more for villagers to look through and a bigger walking map.");
            // The build preview stands where the stone is built (PieceKit.ClipBelowBase), so it needs no lowering by default.
            SettlementStoneLower = cfg.Bind("04 - Settlement", "SettlementStoneExtraDepth", 0f,
                "(This game only, looks only) how much further below where it's placed (where the build preview showed it) the settlement stone is set, in metres (0 to 5). Its range ring stays on the ground.");
            AvoidBuildingsDistance = Admin(cfg, "05 - Work, all jobs", "AvoidBuildingsDistance", 8f, "Woodcutters skip standing trees this close to a building piece.");
            WoodItems = Admin(cfg, "05 - Work, all jobs", "WoodItems", "Wood, FineWood, RoundLog, ElderBark, YggdrasilWood, Blackwood, Resin, BeechSeeds, PineCone, FirCone, BirchSeeds, Acorn", "What woodcutters pick up and store.");
            const string oldMine = "Stone, Flint, CopperOre, TinOre, IronScrap, SilverOre, Obsidian, BlackMarble, CopperScrap, Grausten";
            MineItems = Admin(cfg, "05 - Work, all jobs", "MineItems", oldMine + ", Softtissue, FlametalOreNew", "What miners pick up and store, and what work camps count as ore.");
            // a file that still has the list from before 1.3.4 gets the new one; a list you've changed is left as it is
            if (old && ToSet(MineItems.Value).SetEquals(ToSet(oldMine))) MineItems.Value = (string)MineItems.DefaultValue;
            MineTargets = Admin(cfg, "05 - Work, all jobs", "MineTargets", "rock, copper, tin, silver, obsidian, marble, grausten", "Name parts of rocks and ore deposits miners will break.");
            GatherItems = Admin(cfg, "05 - Work, all jobs", "GatherItems", "Raspberry, Blueberries, Cloudberry, Mushroom, MushroomYellow, MushroomBlue, Thistle, Dandelion, Flint, Stone, Wood, Feathers", "What gatherers pick up and store.");
            GatherExclude = Admin(cfg, "05 - Work, all jobs", "GatherExclude", "Barley, Flax, Carrot, Turnip, Onion, Seed, Magecap, Jotun, Vineberry, Fiddlehead", "Gatherers leave pickables whose name contains any of these (your crops). They always leave rye.");
            StokerFillFires = Admin(cfg, "05 - Work, all jobs", "StokerFillFires", true, "Stokers also refuel campfires, hearths and torches.");
            StokerKilnWood = Admin(cfg, "05 - Work, all jobs", "StokerKilnWood", "Wood",
                "Item prefab names, comma separated, that stokers put in charcoal kilns. Fine wood, core wood and the rest stay in the chests. Smelters and furnaces are fed whatever they accept.");
            LandingHold = Admin(cfg, "09 - Movement", "LandingHold", true,
                "After a teleport (dungeon door, portal, recall) a villager waits in the air until there is ground under it, so it can't fall through a floor that hasn't loaded.");
            LandingHoldSeconds = Admin(cfg, "09 - Movement", "LandingHoldSeconds", 8f, "The longest a villager waits for the ground after a teleport.");
            QuestBoardOn = Admin(cfg, "04 - Settlement", "QuestBoardOn", true,
                "Quest boards (Hammer, Misc) give each player their own quests: kill creatures, or hand in their trophies (which are destroyed), from the biome of the last boss that player beat and the next one. Each player's quests are kept on their own character.");
            QuestBoardMax = Admin(cfg, "04 - Settlement", "QuestBoardMax", 12, "How many quests a board offers each player at most (1 to 20).");
            QuestsPerDay = Admin(cfg, "04 - Settlement", "QuestsPerDay", 3, "New quests a board offers each player every game day (the oldest untouched ones make room when it's full).");
            QuestHappiness = Admin(cfg, "04 - Settlement", "QuestHappiness", 4f, "Happiness every worker in the settlement gains when an official quest is finished (needs NeedsOn). Abandoning one takes half of it away.");
            if (old && Mathf.Approximately(QuestHappiness.Value, 10f)) QuestHappiness.Value = 4f; // official quests cheer a little
            // by the quest's biome, Meadows to Deep North (QuestXp, one number for all, is gone)
            QuestXpByBiome = Admin(cfg, "04 - Settlement", "QuestXpByBiome", "100,200,300,500,800,1200,2000,4000",
                "Experience the villager who asked for a quest gains when it's finished, by its biome (Meadows, Black Forest, Swamp, Mountain, Plains, Mistlands, Ashlands, Deep North), for a hunt of 5 ordinary creatures. Tougher or rarer creatures and bigger hunts give more, from half to three times this. It isn't cut by the soft cap.");
            StewardQuests = Admin(cfg, "04 - Settlement", "StewardQuests", true,
                "While a Steward is at work, each worker above level 10 asks for a quest on the settlement's boards once a game day, from the biome you're working towards (the one after your last boss).");
            QuestCoinMultiplier = Admin(cfg, "04 - Settlement", "QuestCoinMultiplier", 1f,
                "Multiplies the coins official quests pay. At 1, each kill pays a fifth of the creature's health plus its strongest hit, times its rarity (QuestRarity), and three quarters of that in hunts for ordinary creatures, rounded to 5 for the whole quest. 0 pays none.");
            QuestCoinCap = Admin(cfg, "04 - Settlement", "QuestCoinCap", 1000, "The most coins one official quest pays. 0 is no limit.");
            TrophyDropBoost = Admin(cfg, "04 - Settlement", "TrophyDropBoost", 0f,
                "How many times likelier than in the plain game trophies drop here, on average, which makes them cheaper. 0 works it out: 2 with Creature Level and Loot Control, since stars bring more trophies, else 1.");
            QuestRarity = Admin(cfg, "04 - Settlement", "QuestRarity", QuestRules.DefaultRarity,
                "How much more quests pay for creatures that are hard to find, and traders for their trophies, as Creature:multiplier, by their names in the game's files. * is any starred creature. Ones not listed count as 1. Works for creatures from other mods.");
            QuestEliteBonus = Admin(cfg, "04 - Settlement", "QuestEliteBonus", 1.5f,
                "Elite quests (dangerous creatures, or ones with 2 stars or more, about one in three on offer) pay this many times what their creature is worth. 1 is no bonus.");
            QuestAskerHappiness = Admin(cfg, "04 - Settlement", "QuestAskerHappiness", 20f,
                "Happiness the worker who asked for a quest gains when it's finished (needs NeedsOn). Abandoning it takes half of it away.");
            TraitsOn = Admin(cfg, "10 - Needs, routine and levels", "TraitsOn", true,
                "Every villager has personality traits (curious, intelligent, patient, impatient, strong, weak, nimble, clumsy, confident, nervous, sociable, loner, cheerful, grumpy) that change how they work, fight, learn and get along. They show on the Life tab of a villager's window.");
            TraitsPerVillager = Admin(cfg, "10 - Needs, routine and levels", "TraitsPerVillager", 3,
                "How many personality traits each villager has (0 to 5). Each villager's traits stay the same; raising this adds traits, lowering it drops the last ones.");
            NeedsOn = Admin(cfg, "10 - Needs, routine and levels", "NeedsOn", true,
                "Workers have four needs (food, a drink a day, a bed of their own, and their wages paid) and a happiness from 0 to 100 that follows them. Each worker has one drink a day, a beer first and then a Tasty mead, from their pack, else from a dining table, else from a settlement chest (the Tavern's first).");
            NeedsSkillGain = Admin(cfg, "10 - Needs, routine and levels", "NeedsSkillGain", true,
                "Workers learn from work at 25% of the usual rate with no needs met, up to 125% with all the needs met that their settlement's tier expects.");
            UnhappyBreaks = Admin(cfg, "10 - Needs, routine and levels", "UnhappyBreaks", true,
                "A worker under 35 happiness stops for 30 seconds now and then, more often the unhappier they are. Workers at 75 or more use a fifth less stamina per swing.");
            Friendships = Admin(cfg, "10 - Needs, routine and levels", "Friendships", true,
                "Workers become friends or rivals from working, sparring, eating and fighting together, by how their traits get on. Friends sit, spar and take breaks together, help each other in a fight, grieve each other and stay a day longer before leaving.");
            RivalArguments = Admin(cfg, "10 - Needs, routine and levels", "RivalArguments", true,
                "Rivals in the same Tavern now and then argue: both lose a little happiness for the evening. Off: they only keep apart.");
            UnhappyLeave = Admin(cfg, "10 - Needs, routine and levels", "UnhappyLeave", true,
                "A worker who stays under 20 happiness for UnhappyLeaveDays days warns you, and a day after the warning, if nothing is better, stores their things in the settlement's chests and leaves for good.");
            UnhappyLeaveDays = Admin(cfg, "10 - Needs, routine and levels", "UnhappyLeaveDays", 2,
                "Days under 20 happiness before a worker warns you that they're thinking of leaving (1 to 10).");
            TablesLookSet = Admin(cfg, "10 - Needs, routine and levels", "TablesLookSet", true,
                "The food and drink in a dining table can be seen on it, laid out as if people are eating there.");
            Feasts = Admin(cfg, "10 - Needs, routine and levels", "Feasts", true,
                "Once every FeastEveryDays days, or after a boss falls, the cook makes one of the game's Feasts and sets it on a dining table in the Tavern. Workers eat from it that evening and stay cheered for three days.");
            FeastEveryDays = Admin(cfg, "10 - Needs, routine and levels", "FeastEveryDays", 7, "Days between feasts (2 to 30).");
            ChestLabels = Admin(cfg, "04 - Settlement", "ChestLabels", true,
                "Use an item on a settlement chest to label it for that item (up to 4); workers store labelled items there and nothing else, and stop gathering an item once every chest labelled for it is full. A chest holding one kind of thing only is treated as that thing's chest. Shift+E on a chest keeps it for you: workers leave it alone. In a Tavern, Shift+E again sets it aside for guests: each one goes to a villager who sleeps there.");
            BardCarries = Admin(cfg, "06 - Work, single jobs", "BardCarries", true,
                "Between errands, the Bard carries what a crafter went looking for from other chests into that crafter's building (the Tavern, Blacksmith, Brewery, Tannery, Smelter), and brings news of finished quests and work camp trips to the Tavern.");
            HuginTips = cfg.Bind("01 - General", "HuginTips", true,
                "The game's raven explains each part of Villagers the first time you meet it (once per character).");
            StewardTrainXp = Admin(cfg, "06 - Work, single jobs", "StewardTrainXp", 10f,
                "A steward with nothing else to do trains a resident of a lower level; each second of it they gain this much for each of the Steward's levels (10: 200 a second from a level 20 Steward; 200 at most). 0 turns training off.");
            if (old && (Mathf.Approximately(StewardTrainXp.Value, 2f) || Mathf.Approximately(StewardTrainXp.Value, 36f))) StewardTrainXp.Value = 10f; // by the Steward's level
            if (old) version.Value = 1;
            StewardTrainSeconds = Admin(cfg, "06 - Work, single jobs", "StewardTrainSeconds", 10f, "How long one training session lasts.");
            StewardTrainMinutes = Admin(cfg, "06 - Work, single jobs", "StewardTrainMinutes", 10f, "Each resident is trained at most once in this many minutes.");
            StewardGathersCoins = Admin(cfg, "06 - Work, single jobs", "StewardGathersCoins", true,
                "With nobody to pay, a steward brings coins from other chests into a Market chest (the treasury). The steward only pays wages when DailyWage is above 0.");
            AvoidLava = Admin(cfg, "09 - Movement", "AvoidLava", true, "Villagers keep their routes and goals off Ashlands lava, and walk off it if they end up on it.");

            FieldGateMaxSize = Admin(cfg, "05 - Work, all jobs", "FieldGateMaxSize", 40f,
                "How far (metres) a field gate's fenced field may reach from the gate. Ground that runs on further isn't fenced in, so it's no field (6 to 100).");
            ForestRadius = Admin(cfg, "05 - Work, all jobs", "ForestRadius", 25f, "Size of the area a forest marker gives your woodcutter to cut and replant. The settlement's Map tab can set one marker up to 80 m.");
            ChestReach = Admin(cfg, "05 - Work, all jobs", "ChestReach", 5f,
                "A villager within this many metres of a chest, with nothing in between (no wall, floor or other piece), can use it: they stop walking and take or put things there.");
            FishMarkerRadius = Admin(cfg, "05 - Work, all jobs", "FishMarkerRadius", 15f,
                "How far from a fishing marker a fisher looks for a place on the shore to fish from. Markers count within FishRange of the stone.");
            // this PC's own choice (not sent by the server): each PC runs some of the villagers itself.
            PerformanceMode = cfg.Bind("01 - General", "PerformanceMode", Perf.Mode.High,
                "How much of this PC's time villagers may use. High (the default): followers decide four times a second, " +
                "fights are decided two to three times as often, villagers far from you still fight with their own combat when an enemy is near, " +
                "paths to a moving goal are planned every second, and workers go straight on to their next task. Low (weak PCs, busy servers): " +
                "about half as often as Balanced.");
            SimpleLooksBeyond = cfg.Bind("01 - General", "SimpleLooksBeyond", 50f,
                "Villagers further than this (m) from you look simpler on this PC: capes stop moving in the wind, and while " +
                "out of sight their bodies aren't posed. What they do is the same. 0 turns it off.");
            FarmerSeedFetch = Admin(cfg, "05 - Work, all jobs", "FarmerSeedTake", 200, "How many seeds a farmer (or woodcutter) takes from a chest at a time.");
            FarmerGrid = Admin(cfg, "05 - Work, all jobs", "FarmerGridMax", 7,
                "Farmers plant a square at each stop that grows with their level: levels 1 to 3 one at a time, 4 to 7 two by two, 8 to 11 three by three, and so on, up to this size (1 to 7).");

            ServerCanRun = Admin(cfg, "11 - Server", "ServerRunsVillagers", ServerRunMode.Auto,
                "Whether a dedicated server runs villagers near players itself when no willing PC is near. Auto: yes while Oris Networking's " +
                "(or Fire's Ghetto Networking's) Server-Side Simulation is on, since only then does the server build the world round its players. " +
                "On: yes, for a server with another mod that builds the world round players. Off: no, the game picks a nearby PC. " +
                "Either way the server only takes a villager it has built, and one that no player's game has loaded. Kept settlements (KeepLoadedServer) are run by the server regardless. A local world always can.");
            ClaimRange = Admin(cfg, "11 - Server", "ClaimRange", 40f,
                "A willing PC takes over a villager when its player comes this close (metres), if nobody nearer already runs it.");
            KeepRange = Admin(cfg, "11 - Server", "KeepRange", 64f,
                "A willing PC keeps running a villager until its player is this far away. Keep it larger than ClaimRange so villagers don't flip back and forth.");
            MinHoldSeconds = Admin(cfg, "11 - Server", "MinHoldSeconds", 10f,
                "After a villager changes hands, it stays put for at least this long.");
            RunOnThisPC = cfg.Bind("11 - Server", "RunVillagersOnThisPC", true,
                "Whether this PC is willing to run villagers near you (moving them, their fights and jobs). Turn off on a weaker PC: " +
                "the server, or a willing friend, runs them instead. Only this PC's setting counts for this PC.");

            VillagerNavMesh = Admin(cfg, "09 - Movement", "VillagerNavMesh", true,
                "Villagers find their way on their own walking map, built by the game like its own, which goes through doors (they open them) " +
                "and up steps up to NavMeshStep high. Off = the game's map, where closed doors are walls. Restart the game after changing it.");
            NavMeshStep = Admin(cfg, "09 - Movement", "NavMeshStep", 0.6f,
                "The highest step (metres) the villager walking map climbs (the game's own map: 0.3). Restart the game after changing it.");
            NavMeshHeight = Admin(cfg, "09 - Movement", "NavMeshHeight", 1.8f,
                "The headroom (metres) the villager walking map needs (the game's own map: 1.8). If villagers can't get into low upstairs rooms, " +
                "try 1.6. Restart the game after changing it.");
            StairLinks = Admin(cfg, "09 - Movement", "StairLinks", true,
                "Join stairs and ladders near villagers into the villager walking map, so paths go up and down them.");
            PassThroughTames = Admin(cfg, "09 - Movement", "PassThroughTames", true,
                "Villagers and tamed animals walk through each other instead of pushing and blocking.");
            PassThroughPeople = Admin(cfg, "09 - Movement", "PassThroughPeople", true,
                "Villagers walk through each other and through players (and players through them), so nobody pushes anyone about in doorways.");
            NoDigging = Admin(cfg, "09 - Movement", "NoDigging", true,
                "Villagers' swings (pickaxes, sledges, any weapon) never dig or raise the ground.");
            PathMsPerFrame = Admin(cfg, "09 - Movement", "PathMsPerFrame", 1f,
                "How much of each frame (milliseconds) all villagers' path searches together may take; at least one search a frame always runs. " +
                "PerformanceMode High doubles it, Low halves it.");
            FireMargin = Admin(cfg, "09 - Movement", "FireMargin", 0.8f,
                "How far (metres) villagers keep from the edge of campfires, hearths and other fires that hurt. Torches don't count.");
            TeleportMinPlayerDistance = Admin(cfg, "09 - Movement", "TeleportMinPlayerDistance", 40f,
                "A player this close (metres) to a stuck villager or its goal counts as watching (StuckTeleportSecondsWatched).");
            StuckTeleportSeconds = Admin(cfg, "09 - Movement", "StuckTeleportSeconds", 5f,
                "Seconds a villager gets no closer to where it's going (and reaches no corner of its way) before it's moved there.");
            StuckTeleportSecondsWatched = Admin(cfg, "09 - Movement", "StuckTeleportSecondsWatched", 10f,
                "The same while a player is within TeleportMinPlayerDistance. 999 or more: never while watched.");
            SameFloorHeight = Admin(cfg, "09 - Movement", "SameFloorHeight", 1.2f,
                "A villager counts as at its goal only when the height difference is under this (metres), or under 2.5 m with no floor in between. Stops them stopping under a chest one floor up.");
            SettlementMap = Admin(cfg, "09 - Movement", "SettlementMap", true,
                "Each settlement maps its own floors, stairs, ramps, doors and ladders on a grid (MapGridSize), and villagers use it when the game finds no way, or a way that ends on another floor.");
            // called MapCellSize (0.1) before 1.1.0. Under a new name, so existing config files get the new grid too.
            MapGridSize = Admin(cfg, "09 - Movement", "MapGridSize", 0.2f,
                "The settlement map's grid (metres, 0.1 to 1). Finer finds narrower gaps and stairs but takes longer to build and to search, and uses more memory: the work grows with the square, so 0.1 is about 4 times 0.2. Read when a world is loaded. Replaces MapCellSize, which is no longer read.");
            MapFirst = Admin(cfg, "09 - Movement", "MapFirst", false,
                "For trips inside the settlement, villagers follow the settlement map's way first once it's built, and the game's own walking map only when the settlement map has no way. Off: the settlement map is only asked when the game's finds no way (or, with paths, to keep to them).");
            MapMsPerFrame = Admin(cfg, "09 - Movement", "MapMsPerFrame", 1.5f,
                "How much of each frame (milliseconds) building settlement maps may take, when they check one thing at a time (normally their checks run in batches on Unity's worker threads and this isn't used). Lower it if building one stutters. " +
                "PerformanceMode High doubles it, Low halves it.");
            Ladders = Admin(cfg, "09 - Movement", "Ladders", true,
                "The settlement map joins the foot and top of each of the game's ladders, and villagers climb them up and down the way a player does.");
            LedgeCheck = Admin(cfg, "09 - Movement", "LedgeCheck", true,
                "Villagers look before they step: they stop at a ledge they don't mean to go down, and never sidestep or back off one when stuck.");
            SafeDrop = Admin(cfg, "09 - Movement", "SafeDrop", 3f,
                "The highest drop (metres) a villager will jump down on purpose, on the game's way or the settlement map's. The game hurts from about 4 m.");
            PreferPaths = Admin(cfg, "09 - Movement", "PreferPaths", true,
                "In a settlement with paved ground (or outdoor wood and stone floors), villagers walk its own map's way for trips inside it, keeping to the paths instead of cutting across.");
            PathCost = Admin(cfg, "09 - Movement", "PathCost", 0.5f,
                "What a metre on a path counts as against a metre off it, when choosing the way. 0.5 means a villager takes a path up to about twice as long as cutting across; 1 means paths don't matter.");
            PathSpeed = Admin(cfg, "09 - Movement", "PathSpeed", true,
                "With RustyMods' UsefulPaths installed, villagers get the same speed it gives players on paved ground, floors and the rest (its own settings, read every 30 s). UsefulPaths only boosts players itself.");
            DoorLineup = Admin(cfg, "09 - Movement", "DoorLineup", true,
                "A doorway is a 2 m corridor: a villager going through lines up 1 m in front of it, walks straight through to 1 m behind it, and only then turns, instead of catching the frame or the open door.");
            WayGraph = Admin(cfg, "09 - Movement", "WayGraph", true,
                "Villagers keep a graph of the places that matter for getting around buildings: both sides of every door, the foot and top of every stair and ladder, " +
                "settlement stones and building signs, with the ways between them found a little at a time. Long trips (WayGraphMinDistance) and trips to another floor are planned on it, " +
                "keeping off doors closed to villagers, locked or warded, and following its ways needs no searching. When it has no way, the walking map and the settlement map work as before. " +
                "Turning it back on mid-game: stairs and ladders already joined come back after a restart.");
            DungeonWays = Admin(cfg, "09 - Movement", "DungeonWays", true,
                "In dungeons (crypts, caves), villagers find their way along the ground you and they have walked there, kept while anyone is inside. " +
                "The game's own walking map often has no way through a dungeon, and a villager with no way walks into the wall.");
            WayGraphMinDistance = Admin(cfg, "09 - Movement", "WayGraphMinDistance", 20f,
                "Trips at least this long (metres, flat) are planned on the way graph first. Trips to another floor always are.");
            WayGraphLinkRange = Admin(cfg, "09 - Movement", "WayGraphLinkRange", 32f,
                "How far apart (metres, 8 to 64) two places on the way graph may be and still get a way of their own. Longer finds more ways, but each takes a walking-map search.");
            ShortRouteSeconds = Admin(cfg, "09 - Movement", "ShortRouteSeconds", 8f,
                "When the only way found ends on another floor than the goal, a villager waits this many seconds at its end before the last resort (a teleport when no player is near) instead of 20.");

            SearchesPerFrame = Admin(cfg, "05 - Work, all jobs", "SearchesPerFrame", 2,
                "How many area searches (for a tree, a rock, a bush, a dropped item) all villagers together may start in one frame. Others wait a frame.");
            GiveUpSeconds = Admin(cfg, "05 - Work, all jobs", "GiveUpSeconds", 40f,
                "A villager that makes no progress on a target for this long (no swing landed, nothing picked up or stored) drops it and leaves it alone for 2 minutes.");
            ClaimSeconds = Admin(cfg, "05 - Work, all jobs", "ClaimSeconds", 60f,
                "How long a villager's claim on a tree, rock, bush or station lasts without being renewed. Other villagers leave claimed targets alone.");
            StockTargets = Admin(cfg, "05 - Work, all jobs", "StockTargets",
                "Wood:100, Stone:50, Coal:50, CopperOre:20, TinOre:20, Copper:20, Tin:20, Bronze:20, Iron:25, Raspberry:20, Blueberries:20, Mushroom:20, CookedMeat:20, Carrot:20, Turnip:20, AnyMeat:20, AnyFish:15",
                "How much of each item a settlement wants, as Item:amount. The settlement's Stock tab shows what's short of it, and traders keep this much back. " +
                "AnyMeat and AnyFish count everything a hunter or fisher brings in. " +
                "A Storehouse sign can set its own list, which then replaces this one for its settlement.");
            JobProducts = Admin(cfg, "05 - Work, all jobs", "JobProducts",
                "Woodcutter: Wood FineWood RoundLog ElderBark; Miner: Stone CopperOre TinOre IronScrap SilverOre; " +
                "Gatherer: Raspberry Blueberries Cloudberry Mushroom MushroomYellow Thistle Dandelion; " +
                "Stoker: Coal Copper Tin Bronze Iron Silver BlackMetal; Farmer: Carrot Turnip Onion Barley Flax " + HomeMenu.Rye + "; " +
                "Cook: CookedMeat CookedDeerMeat CookedLoxMeat SerpentMeatCooked CookedWolfMeat CookedChickenMeat CookedHareMeat QueensJam CarrotSoup Sausages TurnipStew; " +
                HunterProducts + "; " + FisherProducts + "; " + KeeperProducts + "; " + BrewerProducts,
                "Which items each job makes. A trader's settlement counts them as its own. Job: items separated by spaces; jobs separated by semicolons.");
            JobHoldSeconds = Admin(cfg, "05 - Work, all jobs", "JobHoldSeconds", 30f,
                "A villager helping with another job keeps at it at least this long before going back to their own, unless there's nothing to help with.");

            Houses = Admin(cfg, "10 - Needs, routine and levels", "Houses", true,
                "Working villagers get a bed of their own in a House (guards prefer the Barracks) and the nearest free chest in that building. With no bed there, they take a free one in the Tavern until a House has room.");
            DailyRoutine = Admin(cfg, "10 - Needs, routine and levels", "DailyRoutine", true,
                "Workers do their day job from dawn, have the evening off or an evening job, and sleep at night; a guard on the night watch sleeps by day. Off = nobody sleeps or takes an evening off.");
            WakeAt = Admin(cfg, "10 - Needs, routine and levels", "WakeAt", 0.25f,
                "When villagers get up, as a part of the day (0 = midnight, 0.25 = dawn, 0.5 = noon).");
            DayShiftMinutes = Admin(cfg, "10 - Needs, routine and levels", "DayShiftMinutes", 16f,
                "How long the day shift lasts, in minutes from dawn, for the game's 30-minute day (a longer day stretches it). A Bard by trade stops an hour of the day earlier, to have the music on when the others come in.");
            EveningShiftMinutes = Admin(cfg, "10 - Needs, routine and levels", "EveningShiftMinutes", 7f,
                "How long the evening shift lasts, in minutes after the day shift. What's left until dawn is the night shift: 7 minutes with the usual 16 and 7. Each villager goes to bed a little later than its end.");
            ShiftRefusals = Admin(cfg, "10 - Needs, routine and levels", "ShiftRefusals", true,
                "Villagers refuse some evening jobs and the night watch by their traits: a loner won't play for a crowd, a nervous one won't stand guard. Off = anyone takes any shift.");
            EveningJobPenalty = Admin(cfg, "10 - Needs, routine and levels", "EveningJobPenalty", 5f,
                "How much happiness (0 to 100) an evening job costs a villager who isn't keen on it. Keen ones lose nothing. Below 50 happiness villagers take their evenings off until they're back at 60.");
            NoNightGuardPenalty = Admin(cfg, "10 - Needs, routine and levels", "NoNightGuardPenalty", 20f,
                "How much happiness (0 to 100) every worker loses in a settlement with nobody on the night watch. Counts from Homestead, where guards open, and from 3 workers. 0 = off.");
            SleepWithYou = Admin(cfg, "10 - Needs, routine and levels", "SleepWithYou", true,
                "When the players sleep through the night, villagers who sleep at night are in their beds at once, and wake rested to start the day. The night watch stays up.");
            ShelterFromRain = Admin(cfg, "10 - Needs, routine and levels", "ShelterFromRain", true,
                "Woodcutters, miners, gatherers and farmers go indoors in rain and thunderstorms (not light rain or mist).");
            RestedAfterSleep = Admin(cfg, "10 - Needs, routine and levels", "RestedAfterSleep", 30f,
                "Seconds a villager must spend in bed to wake up rested.");
            RestedMinutes = Admin(cfg, "10 - Needs, routine and levels", "RestedMinutes", 10f,
                "How long being rested lasts (minutes). Rested villagers get back stamina 50% faster and health 25% faster.");
            FoodCarried = Admin(cfg, "10 - Needs, routine and levels", "FoodCarried", 10,
                "How much food a villager carries. At bedtime it puts the rest in its own chest, or takes more from it.");
            Stamina = Admin(cfg, "10 - Needs, routine and levels", "Stamina", true,
                "Villagers have stamina like a player: running and tool swings use it, and food adds to it.");
            BaseStamina = Admin(cfg, "10 - Needs, routine and levels", "BaseStamina", 50f, "Stamina with no food.");
            StaminaRegen = Admin(cfg, "10 - Needs, routine and levels", "StaminaRegen", 6f, "Stamina back per second after a second of rest.");
            RunStaminaPerSecond = Admin(cfg, "10 - Needs, routine and levels", "RunStaminaPerSecond", 8f, "Stamina used per second of running.");
            SwingStamina = Admin(cfg, "10 - Needs, routine and levels", "SwingStamina", 6f, "Stamina used per swing of an axe, pickaxe or weapon at work.");
            FightMeads = Admin(cfg, "10 - Needs, routine and levels", "FightMeads", true,
                "Villagers drink a mead that raises their attack when they're in a fight.");

            CraftSeconds = Admin(cfg, "05 - Work, all jobs", "CraftSeconds", 3f, "Seconds a villager works at a station to make one thing.");
            CookUsesCauldron = Admin(cfg, "05 - Work, all jobs", "CookUsesCauldron", true,
                "Cooks make meals at the cauldron (in the Tavern if there is one) when the ingredients are in the chests.");
            AutoCraftDishes = Admin(cfg, "05 - Work, all jobs", "AutoCraftDishes",
                string.Join(", ", HomeMenu.Dishes.Select(d => d.Prefab + ":10")),
                "The only foods cooks make by themselves while Auto-craft is on for the settlement, as Item:amount: the home dishes. They make the ones their owner knows. A Tavern's menu (a tab of its sign's window) replaces this for its settlement. With it off and no menu, cooks make nothing they aren't asked for.");
            AutoCraftBeers = Admin(cfg, "05 - Work, all jobs", "AutoCraftBeers",
                string.Join(", ", HomeMenu.Beers.Select(b => b.Prefab + ":10")),
                "The only drinks brewers make by themselves while Auto-craft is on for the settlement, as Item:amount: the beers. They make the ones their owner knows, and more when there are too few for a day. A list on the Brewery's sign (or the Tavern's) replaces this for its settlement.");
            BlacksmithRepairs = Admin(cfg, "05 - Work, all jobs", "BlacksmithRepairs", true, "The Blacksmith (and the Tanner, at the workbench) repairs the settlement workers' gear once it's fully broken, not before.");
            ArmoryReserve = Admin(cfg, "05 - Work, all jobs", "ArmoryReserve", 10,
                "The Blacksmith makes armory gear (ticked in the Armory window) only while the chests keep at least this many of every material it takes. Requests from villagers don't wait for this.");
            ArmorySwaps = Admin(cfg, "05 - Work, all jobs", "ArmorySwaps", true,
                "Villagers ask for a stronger piece of armor when the Blacksmith's chests keep one on the armory list, and hand their old piece back to the smith. Never for a slot you locked in their pack.");
            ArmoryRecycle = Admin(cfg, "05 - Work, all jobs", "ArmoryRecycle", true,
                "With Azumatt's Recycle_N_Reclaim installed, the Blacksmith recycles handed-back pieces by its rules and settings (rate, at least one back, unknown recipes, items it leaves out). Without it, or with this off, they're stored in the Blacksmith's chests.");
            BlacksmithMakesGear = Admin(cfg, "05 - Work, all jobs", "BlacksmithMakesGear", true,
                "The Blacksmith makes better armor, or a missing axe or pickaxe, for workers who need it when the materials are in the chests. What nobody asked for waits until Auto-craft is on for the settlement.");
            GearCooldownSeconds = Admin(cfg, "05 - Work, all jobs", "GearCooldownSeconds", 300f,
                "After making something for a villager, the Blacksmith waits this long before making them something else.");
            BlacksmithUpgrades = Admin(cfg, "05 - Work, all jobs", "BlacksmithUpgrades", true,
                "The Blacksmith upgrades the gear workers wear, and their work tools, to the next quality with the game's own upgrade recipe, when a station of the needed level and the materials are here.");
            OnlyKnownRecipes = Admin(cfg, "05 - Work, all jobs", "OnlyKnownRecipes", true,
                "The Blacksmith only makes or upgrades gear for a villager when the villager's owner has learned that recipe. Sign orders aren't limited.");
            VillagerRequests = Admin(cfg, "05 - Work, all jobs", "VillagerRequests", true,
                "Working villagers ask the Blacksmith for tools, armor and upgrades, the Cook for food and the Brewer for meads; those workers serve the requests in the order set on the settlement's Requests tab.");

            const string c13 = "07 - Combat";
            SmartCombat = Admin(cfg, c13, "SmartCombat", true,
                "Villagers fight like players (roles, blocking, bursts of swings) instead of with the monster AI. Off = the game's monster AI.");
            CombatDecisionsPerFrame = Admin(cfg, c13, "CombatDecisionsPerFrame", 2, "The most combat decisions made in one frame, across all villagers.");
            FollowerEngageRange = Admin(cfg, c13, "FollowerEngageRange", 20f, "How far from themselves following and waiting villagers go after enemies.");
            AggressiveEngageRange = Admin(cfg, c13, "AggressiveEngageRange", 30f,
                "How far from themselves followers with the Aggressive stance go after enemies.");
            FollowerLeash = Admin(cfg, c13, "FollowerLeash", 40f,
                "Following villagers leave an enemy that gets further than this from you (a quarter more for Aggressive), unless it's right on them or you pointed at it. 0 = no limit.");
            CorneredRange = Admin(cfg, c13, "CorneredRange", 6f,
                "Workers don't fight unless an enemy that is after them gets this close; otherwise they run for shelter.");
            RangedDistance = Admin(cfg, c13, "RangedDistance", 12f, "How far archers and mages try to stay from their target.");
            BlockChance = Admin(cfg, c13, "BlockChance", 0.85f, "How often a villager reacts in time to block a swing at them (0 to 1).");
            DodgeChance = Admin(cfg, c13, "DodgeChance", 0.3f,
                "How often a villager rolls out of the way of a swing at them instead of blocking (0 to 1). Tanks never roll.");
            DodgeStamina = Admin(cfg, c13, "DodgeStamina", 15f, "Stamina a roll costs (when villagers use stamina).");
            // melee like a player (ideas from Offline Companions Reborn by Maddhattr, MIT; our own code).
            MeleeTactics = Admin(cfg, c13, "MeleeTactics", true,
                "Villagers fight in combos on an opening, step out of swings, keep their distance and keep stamina for blocking.");
            ComboHits = Admin(cfg, c13, "ComboHits", 3, "The most swings in one combo (the weapon's own combo is the limit too). 1 = no combos.");
            WeaponStamina = Admin(cfg, c13, "WeaponStamina", true,
                "In a fight, each swing or shot costs what the weapon costs you (a sledge more than a knife, less with skill). Off: every swing costs SwingStamina, half for a shot.");
            ParryChance = Admin(cfg, c13, "ParryChance", 0.25f, "How often a block is timed as a parry, at the lowest level (0 to 1).");
            ParryChanceMax = Admin(cfg, c13, "ParryChanceMax", 0.65f, "How often a block is timed as a parry at the highest level (0 to 1).");
            StepOutChance = Admin(cfg, c13, "StepOutChance", 0.35f,
                "How often a villager steps back or aside out of a swing instead of blocking, when there's room (0 to 1).");
            StaminaReserve = Admin(cfg, c13, "StaminaReserve", 0.25f,
                "The share of stamina kept for blocking. Below it a villager steps back to get its breath, unless it can finish the enemy off.");
            BlockReaction = Admin(cfg, c13, "BlockReaction", 0.2f, "About how long a villager takes to react to a swing, in seconds (varies a little each time).");
            CombatSpacing = Admin(cfg, c13, "CombatSpacing", true,
                "One on one, a villager waits just outside the enemy's reach and goes in when it can't swing back in time.");
            SpacingPatience = Admin(cfg, c13, "SpacingPatience", 2.5f,
                "With CombatSpacing, how many seconds a villager waits outside an enemy's reach for an opening before it goes in anyway. 0 = waits as long as it takes.");
            // weapon-aware fighting.
            WeaponAwareCombat = Admin(cfg, c13, "WeaponAwareCombat", true,
                "Villagers fight to their weapon: real reach for spears and atgeirs (up to 3.5 m) with spacing to match, wider swings for sweeping weapons, secondary attacks where they help (mace and sword openers, atgeir spins in a crowd, knife lunges, a power hit on a staggered enemy), and a weapon that suits their role. Off = every weapon fights the same.");
            SpearThrow = Admin(cfg, c13, "SpearThrow", true,
                "A villager with a spear throws it at an enemy it can't reach or that's 6 to 20 m off, only when it carries another melee weapon to fight with, and picks the spear up afterwards.");
            AutoRole = Admin(cfg, c13, "AutoRole", true,
                "A villager whose role you never set picks one from what it carries: a staff and eitr food = Mage, a support staff = Healer, a bow or crossbow with ammo = Archer, a tower shield = Tank, otherwise Melee. Off = Melee.");
            GroupClear = Admin(cfg, c13, "GroupClear", true,
                "With enemies on a villager from different sides, it moves until they're all on one side (a couple of seconds at most).");
            GroupSize = Admin(cfg, c13, "GroupSize", 2, "How many enemies on a villager count as a group to get clear of.");
            FightOnlyWhatTheySee = Admin(cfg, c13, "FightOnlyWhatTheySee", true,
                "Villagers only go after enemies they can see or that are right on them, let go of (or shoot) what they can't get to, open no doors in a fight, and keep off drops, deep water and fire while fighting.");
            BowDraw = Admin(cfg, c13, "BowDraw", true,
                "Archers draw a bow like a player (draw time, stamina, a partial draw only when an enemy rushes in or their stamina is low). False: the arrow goes off at once with no draw.");
            BowMinDraw = Admin(cfg, c13, "BowMinDraw", 0.5f, "The least draw (0.2 to 1) an archer lets go at, when an enemy is rushing in or it's low on stamina.");
            BowFullDrawRange = Admin(cfg, c13, "BowFullDrawRange", 15f, "At this distance or further, archers always draw fully. Nearer, they let go early when low on stamina.");
            ArcherArrows = Admin(cfg, c13, "ArcherArrows", 60, "Arrows (or bolts) a villager with a bow tries to carry. Below half, it asks the Tanner or Blacksmith for more, and at its settlement it fetches them from the chests.");
            BowShootRange = Admin(cfg, c13, "BowShootRange", 35f, "How far away archers start shooting. Within it, with a clear line, they stand and shoot instead of walking in to RangedDistance first.");
            BowLead = Admin(cfg, c13, "BowLead", true, "Archers aim ahead of a moving enemy and a little high for a long shot.");
            BowAimFix = Admin(cfg, c13, "BowAimFix", true,
                "Villagers' arrows and bolts go where the villager aimed, with the weapon's own spread. Off: the game sends them straight at the enemy's middle, with no lead and nothing for the drop.");
            ArrowsLikeBetterArchery = Admin(cfg, c13, "ArrowsLikeBetterArchery", true,
                "With the BetterArchery mod loaded, villagers' arrows fly with its arrow speed, gravity and accuracy, and come back as often as yours when its retrievable arrows are on (BetterArchery only changes players' arrows). Archers always aim from the arrow's real speed and drop either way.");
            EpicLootEffects = Admin(cfg, c13, "EpicLootEffects", true,
                "With Epic Loot installed, its fighting enchantments work on villagers' gear (Epic Loot itself only applies them to players): " +
                "added and modified weapon damage, resistances, block power and parry, life steal and life gain on hit, increased health, " +
                "health regen and movement speed, with Epic Loot's own numbers and resistance caps. Off: only armor %, durability and Indestructible count.");
            EpicLootStrength = Admin(cfg, c13, "EpicLootStrength", 1f,
                "Scales every Epic Loot effect on villagers: 1 = as on a player, 0.5 = half, 0 = none (0 to 3).");
            RetreatSeconds = Admin(cfg, c13, "RetreatSeconds", 8f,
                "How long a badly hurt villager backs off from a fight (to drink a healing mead if they have one) before going back in. They also back off early when one more hit like the worst they took lately would knock them out. 0 = never back off.");
            RetreatCooldown = Admin(cfg, c13, "RetreatCooldown", 60f,
                "A villager backs off at most once in this many seconds; between retreats they fight on, however hurt.");
            FollowerDisengageDistance = Admin(cfg, c13, "FollowerDisengageDistance", 15f,
                "When you run away from a fight and get this far from a follower (or twice this, however you're moving), it leaves the fight and follows you, unless it's about to finish off what it's fighting or you pointed at it. 0 = off.");
            BreakOffSeconds = Admin(cfg, c13, "BreakOffSeconds", 10f,
                "After Stop fighting, they leave the fight and come back to you for this long, unless something hits them up close.");
            IndoorFights = Admin(cfg, c13, "IndoorFights", true,
                "Under a roof, villagers only go after enemies that are already after someone. In a dungeon companions fight harder: they go for anything after you or yours, attack what's awake within DefendRange of you, and go straight in.");
            DefendRange = Admin(cfg, c13, "DefendRange", 10f, "In a dungeon, how far from you an enemy that hasn't noticed anyone yet may be for a companion to attack it first (awake, in sight, and you're not sneaking). 0 = they wait until it's after someone.");
            Flanking = Admin(cfg, c13, "Flanking", true,
                "When an enemy is busy with you or someone else, melee villagers work round to its back before attacking (4 seconds at most).");
            ArmorWorks = Admin(cfg, c13, "ArmorWorks", true,
                "Villagers' armor takes damage off hits the way a player's does, and worn armor loses durability when hit.");
            ArmorScale = Admin(cfg, c13, "ArmorScale", 1f,
                "How much of their armor counts for villagers. 1 is the player's rule; lower it if geared villagers feel too hard to kill.");
            PlayerDamageRules = Admin(cfg, c13, "PlayerDamageRules", true,
                "Villagers take hits like a player: no sneak-attack bonus against them, and no double damage while they're staggered.");
            EitrRegen = Admin(cfg, c13, "EitrRegen", 2f, "Eitr a villager gets back per second, when its food gives eitr.");
            HealerHelpsBelow = Admin(cfg, c13, "HealerHelpsBelow", 0.5f, "Healers give a healing mead to you or a villager below this much health (0 to 1).");
            HealerMeadSeconds = Admin(cfg, c13, "HealerMeadSeconds", 60f,
                "A healer pours a mead's healing straight into you or a villager, without the mead's effect, so your own mead cooldown is left alone. " +
                "It then waits this long before giving that same friend another.");
            SupportStaffSeconds = Admin(cfg, c13, "SupportStaffSeconds", 20f, "How often a healer casts a support staff (shield or summons) while friends fight.");
            FocusFire = Admin(cfg, c13, "FocusFire", true, "When you hit something, your companions nearby go for it first.");
            KnockOut = Admin(cfg, c13, "KnockOut", true, "Villagers, wanderers too, are knocked out instead of killed, and can be helped up.");
            DownSeconds = Admin(cfg, c13, "DownSeconds", 120f, "How long a knocked-out villager, or a player who is down, can lie there before they die.");
            DownBeacon = cfg.Bind(c13, "DownBeacon", true, "A beam of light stands over a knocked-out villager, or a player who is down, so you can find them and help them up. Only for what you see yourself.");
            PlayerKnockOut = Admin(cfg, c13, "PlayerKnockOut", true,
                "Players go down instead of dying, for DownSeconds, and another player (holding E) or a villager can help them up. Off: they die as in the plain game. Turn it off if another mod does the same.");
            PlayerDownAlone = Admin(cfg, c13, "PlayerDownAlone", false,
                "Players also go down when nobody could help them: no other player in the world, none of their followers on their feet and no friendly villager near. Off: they die at once then.");
            ReviveHealth = Admin(cfg, c13, "ReviveHealth", 0.25f, "The share of their health a villager or a player gets back when helped up.");
            SafeSeconds = Admin(cfg, c13, "SafeSeconds", 5f, "Nothing can hurt a villager for this many seconds after they're helped up or raised from the dead. 0: no such time.");
            HelpUpWaitSeconds = Admin(cfg, c13, "HelpUpWaitSeconds", 30f,
                "A villager just helped up waits this many seconds before it helps anyone else up, instead of going straight back to whatever knocked them all out. A player who is down is helped at once.");
            Formations = Admin(cfg, c13, "Formations", true, "Followers walk in a column on paths, a wedge in the open, and stand in a ring when you stop.");
            FollowDistance = Admin(cfg, c13, "FollowDistance", 4f,
                "How far from you the nearest of your followers keep, in metres (2.5 to 15); the others stand further back. They stay put when you walk up to them.");
            RaidAlarm = Admin(cfg, c13, "RaidAlarm", true, "A raid, or a crowd of enemies in the settlement, sends workers indoors and guards to the trouble.");
            RaidEnemyCount = Admin(cfg, c13, "RaidEnemyCount", 4, "With CrowdAlarm on: how many enemies inside the settlement sound the raid alarm.");
            CrowdAlarm = Admin(cfg, c13, "CrowdAlarm", false,
                "A crowd of enemies (RaidEnemyCount) inside a settlement also sounds the raid alarm. Off: only the game's raids, and the alarm you sound from the settlement's window, send workers indoors.");
            CallGuards = Admin(cfg, c13, "CallGuards", true,
                "A worker in danger calls the guards and runs to the nearest one, and the settlement's guards run to them. Off, or with no guard: the worker takes cover.");
            DangerRange = Admin(cfg, c13, "DangerRange", 8f, "An enemy this close (metres) puts a worker in danger, even before it goes for them (one after them counts within 15 m).");
            GuardCallSeconds = Admin(cfg, c13, "GuardCallSeconds", 15f, "How long guards answer a call after the worker last called.");

            const string c14 = "07 - Combat";
            GuardEngageRange = Admin(cfg, c14, "GuardEngageRange", 25f, "How far a guard leaves its route or post to go after an enemy.");
            MaxPatrolPoints = Admin(cfg, c14, "MaxPatrolPoints", 12, "The most lights in one patrol route.");
            PatrolPause = Admin(cfg, c14, "PatrolPause", 3f, "Seconds a guard stops at each patrol point.");
            GuardAutoPatrol = Admin(cfg, c14, "GuardAutoPatrol", true,
                "A guard with no route of lights set walks the settlement's outskirts once its map is built, crossing through the centre twice a lap (the crossings move round each lap), and stops to keep watch at every third point and in the centre.");
            PatrolLoopDistance = Admin(cfg, c14, "PatrolLoopDistance", 15f,
                "A route whose last point is this close to its first is walked as a loop; otherwise there and back.");
            const string c15 = "04 - Settlement";
            CatchUp = Admin(cfg, c15, "CatchUp", true,
                "When a settlement loads again after a long time with nobody near, its workers' work for that time is added to the chests.");
            CatchUpMinDays = Admin(cfg, c15, "CatchUpMinDays", 0.25f, "The least time away (in game days) that counts.");
            CatchUpMaxDays = Admin(cfg, c15, "CatchUpMaxDays", 3f, "The most game days of work added at once.");
            CatchUpOutput = Admin(cfg, c15, "CatchUpOutput",
                "Woodcutter=Wood:30; Miner=Stone:20; Gatherer=Raspberry:8; Farmer=auto:6; Cook=CookedMeat:4<RawMeat:4; Hunter=RawMeat:4; Fisher=auto:3",
                "What one worker adds per game day while away: Job=Item:amount, with <Input:amount for a job that uses something up. " +
                "Farmer=auto picks the crop your chests hold most of; Fisher=auto the fish whose bait your chests hold most of (one bait each). " +
                "Stokers and Blacksmiths refill fires and lights instead. Hunter and Fisher are added with these defaults if your line leaves them out.");
            AwayMealsPerDay = Admin(cfg, c15, "AwayMealsPerDay", 3f, "Food each worker eats from the chests per game day while you're away. A home dish counts for one and a half, so two of them do instead of three.");
            const string c20 = "06 - Work, single jobs";
            HuntTargets = Admin(cfg, c20, "HuntTargets", "Deer, Boar, Neck, Hare",
                "Which animals hunters go after (the game's creature names). Tamed animals are always left alone. Add Lox only for well-armed hunters.");
            HuntItems = Admin(cfg, c20, "HuntItems",
                "RawMeat, DeerMeat, NeckTail, HareMeat, LoxMeat, LeatherScraps, DeerHide, ScaleHide, LoxPelt, Feathers, HardAntler, TrophyDeer, TrophyBoar, TrophyNeck, TrophyHare, TrophyLox",
                "What hunters pick up from their kills and store.");
            HuntRange = Admin(cfg, c20, "HuntRange", 80f, "How far from the settlement stone (metres) hunters go after animals.");
            HuntBowRange = Admin(cfg, c20, "HuntBowRange", 20f, "With a bow and arrows, hunters shoot from about this far (metres). Otherwise they use a melee weapon up close.");
            FishRange = Admin(cfg, c20, "FishRange", 60f, "How far from the settlement stone (metres) fishers look for a spot on the shore.");
            FishSeconds = Admin(cfg, c20, "FishSeconds", 45f, "Seconds per cast. Each cast uses one bait and lands a fish with the chance below.");
            FishChance = Admin(cfg, c20, "FishChance", 0.6f, "The chance (0 to 1) that a cast lands a fish.");
            FishTable = Admin(cfg, c20, "FishTable",
                "Meadows=Fish1<FishingBait; BlackForest=Fish2<FishingBaitForest; Swamp=Fish5<FishingBaitSwamp; Mountain=Fish4_cave<FishingBaitCave; " +
                "Plains=Fish7<FishingBaitPlains; Ocean=Fish3<FishingBaitOcean; Mistlands=Fish9<FishingBaitMistlands; AshLands=Fish11<FishingBaitAshlands; DeepNorth=Fish10<FishingBaitDeepNorth",
                "Which fish the water of each biome gives and the bait it takes: Biome=Fish<Bait. A biome left out falls back to Meadows.");
            FishBaitFetch = Admin(cfg, c20, "FishBaitFetch", 10, "How much bait a fisher takes from the settlement's chests at a time.");
            const string c21 = "10 - Needs, routine and levels";
            Levels = Admin(cfg, c21, "Levels", true,
                "Villagers have levels 1 to 20, and each level counts as SkillPerLevel levels in every skill (weapons, blocking, tools), " +
                "rolling hits the way a player's skills do. Off: villagers hit with the game's creature rolls (close to full damage every hit).");
            LevelsInWork = Admin(cfg, c21, "LevelsInWork", true,
                "Levels also decide how hard tools hit in work (axes on trees, pickaxes on rocks). Off: work swings use the game's creature roll.");
            SkillPerLevel = Admin(cfg, c21, "SkillPerLevel", 5f, "Skill levels per villager level (5: level 1 = skill 5, level 20 = skill 100).");
            StartLevel = Admin(cfg, c21, "StartLevel", 1, "A villager with no level yet starts at a level between these two. Wanderers start at their biome's levels in villagers.hiring.yaml.");
            StartLevelMax = Admin(cfg, c21, "StartLevelMax", 3, "See StartLevel.");
            // a table instead of XpPerLevel × level, and every source 18 times what it was to match it
            XpTable = Admin(cfg, c21, "XpTable", Leveling.DefaultTable,
                "Experience to go from each level to the next: the first number is level 1 to 2, the 19th is 19 to 20 (167,200 in all by default).");
            XpPerHit = Admin(cfg, c21, "XpPerHit", 15f, "Experience for each hit a villager lands on a creature.");
            XpPerWork = Admin(cfg, c21, "XpPerWork", 15f,
                "Experience for each unit of work: a swing that damages a tree or rock, an item stored, a crop or sapling planted, something crafted (a fish counts 3).");
            LevelsSpeedWork = Admin(cfg, c21, "LevelsSpeedWork", true,
                "Higher levels fish faster (a cast takes half as long at level 20) and add more while you're away (x0.55 at level 1, x1 at level 10, x1.5 at level 20).");
            LevelSteadyGains = Admin(cfg, c21, "LevelSteadyGains", true,
                "Every level adds a little, the way a player's skills do. At level 20: swings cost a third less stamina and staffs a third less eitr, " +
                "crafting takes 40 % less time, and running is LevelRunSpeed faster. Off: levels only change how hard hits land.");
            LevelMilestones = Admin(cfg, c21, "LevelMilestones", true,
                "Perks at levels 5, 10, 15 and 20, for fighting and for each job (see the README, Levels and skills). Off: no perks.");
            LevelRunSpeed = Admin(cfg, c21, "LevelRunSpeed", 0.10f, "How much faster a level 20 villager runs, rising a little each level (0.10: 10 % at level 20). Needs LevelSteadyGains.");
            Specialisations = Admin(cfg, c21, "Specialisations", true,
                "Each combat role has four paths. A villager picks one at SpecFirstLevel and a second at SpecSecondLevel, " +
                "for good, in the Specialise window beside their role. Not on Auto. Needs Levels and SmartCombat. Off: picks are kept but do nothing.");
            SpecFirstLevel = Admin(cfg, c21, "SpecFirstLevel", 7, "The level a villager picks their first path for a combat role at.");
            SpecSecondLevel = Admin(cfg, c21, "SpecSecondLevel", 14, "The level a villager picks their second path for a combat role at.");
            KillXpPerHealth = Admin(cfg, c21, "KillXpPerHealth", 0.7f,
                "A creature killed by a villager gives them its base health times this, times its level (one more for each star). Fighting experience.");
            CompanionXpFactor = Admin(cfg, c21, "CompanionXpFactor", 2f, "Companions (villagers following a player) get this much fighting experience (hits and kills).");
            WorkerCapPerBoss = Admin(cfg, c21, "WorkerCapPerBoss", 3,
                "The soft cap for villagers at home: experience comes in full up to this times (bosses beaten + 1): 3 at first, 6 after Eikthyr, up to 20.");
            CompanionCapPerBoss = Admin(cfg, c21, "CompanionCapPerBoss", 5,
                "The same for companions: 5 at first, 10 after Eikthyr, 15 after the Elder, 20 after Bonemass. It also sets each boss's band (see BossRepeat).");
            AboveCapFactor = Admin(cfg, c21, "AboveCapFactor", 0.25f, "Experience past the soft cap comes at this much (bosses' experience doesn't).");
            BossXpOn = Admin(cfg, c21, "BossXp", true,
                "A boss gives each companion within BossXpRange a level's worth of experience at its level: Eikthyr what 3 to 4 takes, the Elder 6 to 7, Bonemass 9 to 10, and so on.");
            BossXpRange = Admin(cfg, c21, "BossXpRange", 40f, "How near a boss a companion must be when it dies (metres).");
            BossRepeat = Admin(cfg, c21, "BossRepeat", 0.28f,
                "Each kill of a boss after a companion's first gives this much of it (at 0.28, Bonemass ten times takes a companion from 19 to 20), and nothing once they're past the boss's band (Eikthyr 10, the Elder 15, the rest 20).");
            PrestigeOn = Admin(cfg, c21, "PrestigeOn", true,
                "A level 20 villager can prestige: back to PrestigeLevel, keeping one path for good or swapping a trait.");
            PrestigeTiers = Admin(cfg, c21, "PrestigeTiers", "4,5,6,7",
                "The settlement tier each prestige needs (4 Hamlet, 5 Settlement, 6 Village, 7 Town); as many prestiges as numbers. With PrestigeRaises on, a lower tier is enough (see there).");
            PrestigeLevel = Admin(cfg, c21, "PrestigeLevel", 5, "The level a prestige goes back to.");
            MaxKeptSpecs = Admin(cfg, c21, "MaxKeptSpecs", 2, "Paths a villager can keep for good through prestiges.");
            const string c22 = "03 - Panels";
            MapPins = cfg.Bind(c22, "MapPins", true,
                "Pins on your map for every villager you've hired, wherever they are (and fallen ones, with when they'll be back). " +
                "The pins aren't saved into your map; they're redrawn from the server's list. Off: only companions who were left behind.");
            PinIcon = cfg.Bind(c22, "PinIcon", 3, "Which of the map's five pin icons the villager pins use (0 to 4, as in the map's pin menu, left to right).");
            FollowerHud = cfg.Bind(c22, "FollowerHud", true,
                "While villagers follow you, a card for each at the left of the screen: combat role, stance, what they're doing in a fight, health and stamina.");
            FollowerHudX = cfg.Bind(c22, "FollowerHudX", 20f, "The followers' cards, distance from the left edge of the screen.");
            FollowerHudY = cfg.Bind(c22, "FollowerHudY", 265f, "The followers' cards, distance from the top of the screen.");
            PinJobIcons = cfg.Bind(c22, "PinJobIcons", true,
                "Villager pins on the map show what they do: a worker's job (an axe for a woodcutter...) or a follower's combat role (a sword, a shield...). Off: the PinIcon pin.");
            ZoneMapShaded = cfg.Bind(c22, "ZoneMapShaded", true,
                "The settlement's Map tab shows hills and water. Off: flat ground colours, if the shaded one looks wrong. Buildings, trees and paths show either way.");
            RosterSeconds = cfg.Bind(c22, "RosterSeconds", 10f, "How often your game asks the server for your villager list.");
            RosterKey = cfg.Bind("02 - Keys", "RosterKey", new KeyboardShortcut(KeyCode.O, KeyCode.LeftShift), "Opens or closes the list of every villager you've hired.");
            const string c23 = "06 - Work, single jobs";
            KeeperFoodFetch = Admin(cfg, c23, "KeeperFoodFetch", 10,
                "How many of an animal's food a herder takes from the chests at a time. They put one down for each hungry animal of that kind nearby.");
            KeeperCollect = Admin(cfg, c23, "KeeperCollect", "ChickenEgg",
                "What herders pick up from around the settlement and store (items separated by commas or spaces).");
            Compost = Admin(cfg, c23, "Compost", true, "Farmers fill a compost bin with what a Farm's Compost tab names, and spread the compost on fields that use it.");
            CompostItems = Admin(cfg, c23, "CompostItems",
                "Raspberry, Blueberries, Cloudberry, Vineberry, Lingonberry, Mushroom, MushroomYellow, MushroomBlue, MushroomJotunPuffs, MushroomMagecap, MushroomSmokePuff, " +
                "Dandelion, Thistle, Fiddleheadfern, Kale, Oat, BeechSeeds, BirchSeeds, PineCone, FirCone, Acorn, AncientSeed, Entrails, BoneFragments",
                "What may go in a compost bin besides crops and their seeds.");
            CompostPer = Admin(cfg, c23, "CompostPer", 5, "How many things make one compost.");
            CompostMinutes = Admin(cfg, c23, "CompostMinutes", 5f, "Minutes a bin takes for one compost, also while nobody is there.");
            CompostHolds = Admin(cfg, c23, "CompostHolds", 50, "How many things a bin holds.");
            CompostCovers = Admin(cfg, c23, "CompostCovers", 25, "How many picked crops one compost lasts on a field.");
            CompostTwoExtra = Admin(cfg, c23, "CompostTwoExtra", 10f, "The chance (%) that a composted crop gives two more when a farmer picks it.");
            CompostOneExtra = Admin(cfg, c23, "CompostOneExtra", 33f, "The chance (%) that a composted crop gives one more when a farmer picks it.");
            CompostKept = Admin(cfg, c23, "CompostKept", 50, "Farmers stop filling the bin while the settlement has this much compost.");
            HerderMin = Admin(cfg, c23, "HerderMin", 2, "Herders never butcher an animal kind below this many (counting young ones). A Farm's Animals tab can set it for one settlement.");
            HerderMax = Admin(cfg, c23, "HerderMax", 10,
                "Herders let animals breed up to this many of each kind, and butcher grown ones past it. Animals inside a settlement breed up to this many (the game's own limit is lower). A Farm's Animals tab can set fewer for one settlement, never more.");
            HerderMeatTarget = Admin(cfg, c23, "HerderMeatTarget", 20,
                "Between HerderMin and HerderMax, a herder butchers one animal every few minutes while the settlement's chests hold less meat than this. 0 = only past HerderMax.");
            HerderButcher = Admin(cfg, c23, "HerderButcher", "Boar, Lox, Hen, Chicken, Asksvin",
                "Animals herders may butcher (name parts, commas or spaces). Others, such as wolves, are only fed. Butchering needs a butcher knife in the herder's pack or the chests.");
            HerderDrops = Admin(cfg, c23, "HerderDrops", "RawMeat, LoxMeat, ChickenMeat, AsksvinMeat, LeatherScraps, LoxPelt, Feathers, AskHide, AsksvinCarrionNeck, TrophyBoar, TrophyLox, TrophyAsksvin",
                "What herders pick up and store after butchering. The meat in this list is what HerderMeatTarget counts.");
            KeeperHatch = Admin(cfg, c23, "KeeperHatch", "ChickenEgg=Hen Chicken:8",
                "Eggs left to hatch while there are fewer of that animal in the settlement than the number. Item=animal name parts:number, separated by semicolons.");
            const string c25 = "01 - General";
            GearWears = Admin(cfg, c25, "GearWears", true,
                "Villagers' weapons, tools and shields wear with use, and their armour when they're hit, as yours do. Broken gear is put away " +
                "and they use the next best; a smith villager or you can repair it. Off: their gear never wears.");
            FallDamage = Admin(cfg, c25, "FallDamage", true,
                "Villagers take fall damage the way you do (from 4 m, 100 damage at 20 m). Teleports, portals and water don't count.");
            IgnoreWorldModifiers = Admin(cfg, c25, "IgnoreWorldModifiers", true,
                "World modifiers that make enemies bigger or faster leave villagers at a player's size and speed (their heads no longer poke through helmets).");
            NoCameraShake = cfg.Bind(c25, "NoCameraShake", true,
                "Your camera doesn't shake from villagers' blocks, hits and being hit. Your own still do.");
            const string c26 = "03 - Panels";
            VillagerQuickSlots = cfg.Bind(c26, "VillagerQuickSlots", 0,
                "How many quick slots villagers have in the gear view (1 to 5). 0 = as many as Azumatt's Extended Player Inventory gives you, or 4 without it.");
            const string c16 = "03 - Panels";
            ShowSettlementPanel = cfg.Bind(c16, "SettlementPanel", true,
                "E on the settlement stone (or the settlement key inside one) opens the settlement's window. Off: E lists the workers.");
            UiLayer = cfg.Bind(c16, "WindowLayer", true,
                "(This game only) the villagers' windows and wheel draw on their own layer just above the game's HUD, so hover text and HUD pieces never cover them or catch their clicks. Off = Jötunn's canvas.");
            UiSortingOrder = cfg.Bind(c16, "WindowDrawingOrder", 0,
                "(This game only) the drawing order of that layer. 0 = just above the highest of the game's canvases (the menu and console stay above). Raise it if another mod's window covers ours.");
            UiBuildOnce = cfg.Bind(c16, "BuildWindowsOnce", true,
                "(This game only) the orders wheel is built once, then hidden and shown again. Off = built fresh each time.");
            ResetPanelPositions = cfg.Bind(c16, "ResetPanelPositions", false,
                "(This game only) turn on to put every dragged window back in its usual place (it turns itself off again). The console command vlg_panels_reset does the same.");
            ResetPanelPositions.SettingChanged += (_, __) => { if (ResetPanelPositions.Value) { ResetPanelPositions.Value = false; PanelMover.ResetAll(); } };
            if (ResetPanelPositions.Value) { ResetPanelPositions.Value = false; PanelMover.ResetAll(); }
            UiPrebuild = cfg.Bind(c16, "PrebuildWindows", true,
                "(This game only) with BuildWindowsOnce on, the wheel is built hidden a few seconds after you spawn, so its first use doesn't stutter.");
            TraderSellAllLimit = cfg.Bind("06 - Work, single jobs", "TraderSellAllLimit", 200,
                "(This game only) the most a trader's Sell all button sells in one go (the trader may want fewer).");
            AlarmMinutes = Admin(cfg, "07 - Combat", "AlarmMinutes", 2f, "How long the raid alarm you sound yourself lasts, in real minutes.");
            const string c18 = "09 - Movement";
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
            const string c19 = "08 - Followers, orders and travel";
            FollowThroughPortals = Admin(cfg, c19, "FollowThroughPortals", true,
                "Your followers come with you through portals and dungeon doors.");
            DungeonMainFloor = Admin(cfg, c19, "DungeonMainFloor", true,
                "In a dungeon, companions go straight to the first room behind the entrance and wait for you there, instead of landing in the entrance room. Calling them (SummonKey) still brings them to your side.");
            FollowThroughRange = Admin(cfg, c19, "FollowThroughRange", 25f,
                "Followers within this many metres of you when you step through come along.");
            FollowersObeyPortalRules = Admin(cfg, c19, "FollowersObeyPortalRules", true,
                "A follower carrying something a portal won't take (ore, metal, eggs...) stays behind and waits, as you would have to.");
            FollowerCatchUp = Admin(cfg, c19, "FollowerCatchUp", true,
                "A follower left behind (stuck, or you ran ahead) comes to you on its own, as the call key does. Not while you're on a ship, swimming or in the air.");
            CatchUpDistance = Admin(cfg, c19, "CatchUpDistance", 50f,
                "How far behind you a follower has to be, for a few seconds, before it comes to you on its own.");
            CatchUpMaxDistance = Admin(cfg, c19, "CatchUpMaxDistance", 300f,
                "Followers further than this don't come on their own (one left on the far side of a portal stays there); the call key still brings them.");
            CatchUpCheckSeconds = Admin(cfg, c19, "CatchUpCheckSeconds", 1f,
                "How often your game tells your followers where you are, so a follower left behind is noticed (0.3 to 5; it was every 3 s).");
            CatchUpFarSeconds = Admin(cfg, c19, "CatchUpFarSeconds", 2f,
                "How long a follower has to be more than CatchUpDistance behind before it comes to you (it was 4 s).");
            CatchUpStuckDistance = Admin(cfg, c19, "CatchUpStuckDistance", 20f,
                "A follower more than this far from you that isn't getting any closer (stuck, or you're running away from it) comes to you after CatchUpStuckSeconds. Not while it's fighting near you. 0 = off.");
            CatchUpStuckSeconds = Admin(cfg, c19, "CatchUpStuckSeconds", 5f,
                "How long a follower more than CatchUpStuckDistance away goes without getting 2 m closer before it comes to you.");
            CatchUpSprintSeconds = Admin(cfg, c19, "CatchUpSprintSeconds", 10f,
                "A follower that came to you on its own (or with the call key) runs faster for this long, so it keeps up. 0 = off.");
            CatchUpSprintSpeed = Admin(cfg, c19, "CatchUpSprintSpeed", 2f,
                "How much faster that is: 2 = twice as fast (1 to 3). Running costs them no stamina while it lasts.");
            FollowerSpeed = Admin(cfg, c19, "FollowerSpeed", 1.3f,
                "How fast your followers move against other villagers: 1.3 = 30% faster (1 to 2). The catch-up sprint goes on top only when it's faster.");
            FollowerFreeRunning = Admin(cfg, c19, "FollowerFreeRunning", true,
                "Your followers' running costs them no stamina (swings, blocks and dodges still do).");
            FollowersPickUp = Admin(cfg, c19, "FollowersPickUp", true,
                "Your followers pick up items lying near them when they aren't fighting and have room in their pack (not things you dropped yourself).");
            FollowerPickupRange = Admin(cfg, c19, "FollowerPickupRange", 10f,
                "How far from themselves (and from you, plus 5 m) followers go for items on the ground (3 to 25 m). They pick up everything within 4 m of them at once.");
            FollowOnShips = Admin(cfg, c19, "FollowOnShips", true,
                "Your followers get on your ship and ride in a seat or on the deck, and get off when you're back on land.");
            CompanionsSteer = Admin(cfg, c19, "CompanionsSteer", true,
                "Aboard your ship, the wheel has a Helm page: a companion takes the rudder and holds the course you give, sails and oars included. Needs FollowOnShips.");
            SailToPin = Admin(cfg, c19, "SailToPin", true,
                "The Helm page also has Sail to...: pick a pin or any spot on the map and the companion at the helm sails there, only through water you've explored. Sail where I look finds its way the same. Needs CompanionsSteer.");
            BringShips = Admin(cfg, c19, "BringShips", true,
                "The wheel's Group page has Ships: a villager living by your Dock brings a ship moored there to you, or takes her back, only through water you've explored.");
            CargoShips = Admin(cfg, c19, "CargoShips", true,
                "A Dock's Ships tab loads a ship there with goods, then a villager sails her to another settlement of yours. She can bring goods back. Only through water you've explored.");
            FishingBoats = Admin(cfg, c19, "FishingBoats", true,
                "Fishers take a ship from your Dock out to open water for a few days when you send them, from the Dock's Ships tab.");
            BoatFish = Admin(cfg, c19, "BoatFish", 20, "How many fish one fisher on a fishing boat catches a day, as long as there's bait and room in the hold.");
            TradeVoyages = Admin(cfg, c19, "TradeVoyages", true,
                "A villager sails goods to a trader you've found (Haldor, Hildir or the Bog Witch) and brings back the coins, from the Dock's Ships tab. Each trader pays what your own traders pay, with a demand of their own.");
            BoardRange = Admin(cfg, c19, "BoardRange", 12f,
                "A follower within this many metres of you gets on when you board a ship.");
            TownVisits = Admin(cfg, c19, "TownVisits", true,
                "In a settlement, once you've been there a few seconds, your companions stop following you round it: they mend their gear at its stations, " +
                "restock meads, food and arrows from its chests, then sit in the Tavern until you leave, when they come after you (through a portal too, from anywhere in it). " +
                "Follow me on the wheel, or the call key, keeps them with you until you leave.");
            BoardOnFoot = Admin(cfg, c19, "BoardOnFoot", true,
                "Followers run to your ship, jump aboard and walk to their seats, and when you go ashore they walk to the rail and jump down to you. When they can't (the ship is moving, they're stuck, no ground within a jump), or with this off, they're put in their seats, or ashore behind you, at once.");
            ShipCombat = Admin(cfg, c19, "ShipCombat", true,
                "Followers on your ship fight from it: archers and mages stand at the rail and shoot, a tank with a shield stands at the bow, the rest stay seated unless something is on the deck.");
            ShipShootRange = Admin(cfg, c19, "ShipShootRange", 40f, "How far from the ship followers shoot at sea creatures (10 to 60 m).");
            const string c17 = "03 - Panels";
            CompanionWheel = cfg.Bind(c17, "CompanionWheel", true, "Hold or tap the wheel key for a wheel of orders for the villagers with you.");
            GameWheel = cfg.Bind(c17, "GameWheel", true, "The wheel of orders is the game's own radial menu (the emote wheel's look, mouse and gamepad), with the game's emote pictures where they fit. Off: the wheel Villagers draws itself.");
            WheelReach = cfg.Bind("08 - Followers, orders and travel", "WheelReach", 40f, "Your villagers waiting within this many metres count as with you on the wheel (followers always do).");
            WheelAttackRange = Admin(cfg, "08 - Followers, orders and travel", "WheelAttackRange", 40f, "How far a villager goes after a creature you pointed at with Attack this.");
            PointOrders = cfg.Bind("08 - Followers, orders and travel", "PointOrders", true,
                "Look at something and press the point key: a creature (everyone with you attacks it), a seat (the nearest villager with you sits there), a chest (everyone with you puts in what they gathered) or the ground (everyone with you goes there and waits). Look at one of your villagers and press it first to order just them.");
            PointRange = cfg.Bind("08 - Followers, orders and travel", "PointRange", 40f, "How far you can point, in metres from you.");
            PointWorkers = Admin(cfg, "08 - Followers, orders and travel", "PointWorkers", 2, "How many of the villagers with you go when you point at a tree or rock (the nearest ones). A picked villager always goes alone.");
            PointWorkArea = Admin(cfg, "08 - Followers, orders and travel", "PointWorkArea", 8f, "After the tree or rock you pointed at is gone, villagers also clear its logs, stump and pieces within this many metres, and pick up what dropped there.");
            PointPickup = Admin(cfg, "08 - Followers, orders and travel", "PointPickup", true, "Villagers pick up the wood, stone and ore that dropped where you pointed them to work.");
            DoorKeepOut = Admin(cfg, "09 - Movement", "DoorsClosedToVillagers", true, "Point at a door (V) to close it to villagers or open it to them again. Workers and villagers you send somewhere don't use a closed door; followers with you still come through.");
            MimicOrders = Admin(cfg, "08 - Followers, orders and travel", "DoAsIDo", true, "the wheel's \"Copy\": followers copy your chopping, mining and picking nearby.");
            MimicRange = Admin(cfg, "08 - Followers, orders and travel", "DoAsIDoRange", 20f, "How far from you followers look for something like what you're working on.");
            PointGiveUpSeconds = Admin(cfg, "08 - Followers, orders and travel", "PointGiveUpSeconds", 60f, "A villager who hasn't reached the spot, seat or chest you pointed at by then gives up and waits where they are.");
            PointKey = cfg.Bind("02 - Keys", "PointKey", new KeyboardShortcut(KeyCode.V, KeyCode.LeftShift),
                "Look at a creature, seat, chest or spot and press this to send the villagers with you there. Look at one of your villagers first to pick just them.");
            // Y.
            WheelKey = cfg.Bind("02 - Keys", "CompanionMenuKey", new KeyboardShortcut(KeyCode.Y),
                "Hold for the orders wheel, point at an order, then let go. Or tap it, then click. Look at one of your villagers first for their own orders; Back goes to everyone's.");
            PanelKey = cfg.Bind("02 - Keys", "PanelKey", new KeyboardShortcut(KeyCode.Y, KeyCode.LeftShift), "Opens or closes the window of the settlement you're standing in.");
            GuardFuelTopUp = Admin(cfg, c14, "GuardFuelTopUp", true, "Guards top up a light on their route when it is below 30% fuel.");
            TrophyDamage = Admin(cfg, c14, "TrophyDamage", 0.10f,
                "How much harder a settlement's guards hit a creature whose trophy hangs on an item stand in their Barracks (0.10: 10 %). A second one of the same kind adds nothing. 0 = off.");
            TrainingYard = Admin(cfg, c14, "TrainingYard", true,
                "With a training dummy in the Barracks or within 15 m of it, the highest-level guard on the day shift stays there as Weaponmaster and trains one villager at a time. One guard always stays on patrol, so it takes two. From Hamlet on.");
            YardMinutes = Admin(cfg, c14, "YardMinutes", 4f, "How long one villager trains at the yard, in minutes.");
            YardXp = Admin(cfg, c14, "YardXp", 20f, "Experience every 10 seconds of it, for each of the Weaponmaster's levels (20: 100 from a level 5 guard).");
            YardPastCap = Admin(cfg, c14, "YardPastCap", 2, "The yard gives experience in full up to this many levels past the usual limit (WorkerCapPerBoss), but never past the Weaponmaster's own level.");
            BossTrophyDamage = Admin(cfg, c14, "BossTrophyDamage", 0.02f,
                "How much harder they hit everything for each boss whose trophy hangs there (0.02: 2 %, so 14 % with all seven). 0 = off.");

            const string c30 = "04 - Settlement";
            Newcomers = Admin(cfg, c30, "Newcomers", true,
                "A stranger may come to a settlement's stone (one a day at most) while it has room for one more villager and those who live there are happy. They come from the two biomes you're working through, as on the quest board. " +
                "While the Tavern has a free bed for them, a cook works there and food is ready, they offer to join for a third of the hiring price, to the nearest 50 coins. Otherwise they can be hired like any wanderer.");
            NewcomerChance = Admin(cfg, c30, "NewcomerChance", 0.5f,
                "The chance each day (0 to 1) that a stranger comes by while everything is right.");
            NewcomerMeals = Admin(cfg, c30, "NewcomerMeals", 3,
                "Food (any edible item, counted one by one) that must be ready on the Tavern's tables or in its chests before a stranger offers to join.");
            NewcomerHappiness = Admin(cfg, c30, "NewcomerHappiness", 70f,
                "The average happiness (0 to 100) of the settlement's villagers needed for a stranger to come by.");
            NewcomerMax = Admin(cfg, c30, "NewcomerMax", 12,
                "No strangers come to a settlement that already has this many villagers.");
            const string c31 = "04 - Settlement";
            Saga = Admin(cfg, c31, "Saga", true,
                "Each settlement keeps a saga (on its Overview): raids held off, villagers who fell, quests done, levels reached, newcomers, bynames and slain bosses.");
            SagaMax = Admin(cfg, c31, "SagaMax", 100, "The most entries a saga keeps; the oldest go first.");
            Bynames = Admin(cfg, c31, "Bynames", true,
                "villagers earn a byname: \"the Unbroken\" after BynameRaids raids, \"the Slayer\" after 100 kills, or their job's (\"the Woodsman\") after BynameHours at it.");
            BynameRaids = Admin(cfg, c31, "BynameRaids", 3, "Raids a villager must stand through at home to be called \"the Unbroken\".");
            BynameHours = Admin(cfg, c31, "BynameHours", 3f, "Hours (real time) at work in one job for its byname.");
            const string c32 = "04 - Settlement";
            Pastimes = Admin(cfg, c32, "Pastimes", true,
                "After work, villagers toast at the settlement's fire, spar (at a training dummy or with each other) or tell stories, by their traits. Off: the Tavern only.");
            PastimeCheer = Admin(cfg, c32, "PastimeCheer", 5f, "Happiness an evening's pastime gives (once an evening, after a minute of it).");
            const string c33 = "04 - Settlement";
            Chatter = Admin(cfg, c33, "Chatter", true, "Residents near each other talk, two or three at a time: about the last two days of their settlement's saga, the weather, their work and each other. They also say things to themselves.");
            ChatterSeconds = Admin(cfg, c33, "ChatterSeconds", 180f, "The least time (seconds) between two talks for one villager.");
            ChatterGapAway = Admin(cfg, c33, "ChatterGapAway", 30f, "Out adventuring, the least quiet (seconds) you get between one bit of villager chatter and the next, from the end of the last words. A whole conversation counts as one. Answers to your orders and emotes, calls for help and news that needs you come at once.");
            ChatterGapSettlement = Admin(cfg, c33, "ChatterGapSettlement", 10f, "The same while you're in a settlement.");
            Greetings = Admin(cfg, c33, "Greetings", true, "Villagers greet players who come near by name, with a wave, and sometimes call after one who leaves.");
            GreetMinutes = Admin(cfg, c33, "GreetMinutes", 10f, "The least time (minutes) before a villager greets the same player again.");
            Liveliness = Admin(cfg, c33, "Liveliness", 1f, "How much small talk there is, from 0.1 to 5: 2 is twice as many talks, remarks and gestures, 0.5 half as many. Never more often than ChatterGapAway and ChatterGapSettlement allow.");
            SocialPause = Admin(cfg, c33, "SocialPause", true, "Villagers with time on their hands stop and face each other to talk, and turn to you when they greet you. Fights, orders and hunger come first. Off: they talk without stopping.");
            StopSeconds = Admin(cfg, c33, "StopSeconds", 2f, "When you walk up to a villager in town, they stop this long (seconds) and turn to you, so you can talk to them. They stay up to 10 s while you look at them, and as long as their shop or window is open. Fights, danger, sleep and orders come first. 0: they don't stop.");
            StopRange = Admin(cfg, c33, "StopRange", 6f, "How near (metres) you walk up to a villager before they stop.");
            WandererStopSeconds = Admin(cfg, c33, "WandererStopSeconds", 5f, "Villagers who aren't hired yet stop this long (seconds) when you come within WandererStopRange, and again when you've walked up to them (StopRange). They stay up to a minute while you look at them from close by. 0: they don't stop.");
            WandererStopRange = Admin(cfg, c33, "WandererStopRange", 27.4f, "How near (metres) you come to a villager who isn't hired yet before they stop (27.4 m is 30 yards).");
            Reactions = Admin(cfg, c33, "Reactions", true, "Villagers react to what happens: a level reached, a friend down or helped up, a kill, a fight or a boss over, your orders, the weather turning, getting up and the end of the working day.");
            AnswerEmotes = Admin(cfg, c33, "AnswerEmotes", true, "Villagers near you answer the emotes you make at them (a wave, a toast, a dance, a challenge...), each in their own way.");
            CompanionBanter = Admin(cfg, c33, "CompanionBanter", true, "Villagers following you talk on the road and remark on a new biome, nightfall, a boss, or you being badly hurt.");
            Fidgets = Admin(cfg, c33, "Fidgets", true, "Villagers standing about flex, count, shrug, shiver and so on, by their traits, mood and the weather.");
            NeedTags = cfg.Bind(c33, "NeedTags", true, "\"Hungry\" and \"No bed\" float over residents who lack them, within 12 m of you (this PC only).");
            const string c34 = "06 - Work, single jobs";
            HealerRate = Admin(cfg, c34, "HealerRate", 0.02f, "The share of a patient's health a steward (healer) gives back each second (0.02 = 2%), +5% of that for each healer level.");
            HealerAbove = Admin(cfg, c34, "HealerAbove", 0.9f, "Residents with less health than this share (0.9 = 90%) are tended.");
            HealerOmens = Admin(cfg, c34, "HealerOmens", true, "At dusk a steward warns if the game's next raid roll comes before the next dusk.");
            const string c38 = "06 - Work, single jobs";
            PaidRaising = Admin(cfg, c38, "PaidRaising", true,
                "Fallen villagers wait at the settlement stone until someone raises them: for coins from the settlement's Villagers tab, or free at a Priest's dusk rite. Off: they come back after RespawnMinutes.");
            RaiseCost = Admin(cfg, c38, "RaiseCost", 250, "Coins to raise a fallen villager at a settlement stone, whatever biome they came from. The player who raises pays, from the coins they carry.");
            RaiseAtTombstone = Admin(cfg, c38, "RaiseAtTombstone", true,
                "With PaidRaising on, the fallen can also be raised where they fell, by any player: Shift+E on their tombstone, or E on the gravestone that marks the spot when there's no tombstone (they had nothing on them, or it's been emptied).");
            TombRaiseCost = Admin(cfg, c38, "TombRaiseCost", 375, "Coins to raise a fallen villager where they fell, whatever biome they came from.");
            BlessMinutes = Admin(cfg, c38, "BlessMinutes", 20f, "How long a Priest's blessing lasts. While blessed you lose no skills if you die. Once a game day for each player, from a Priest who has said that day's morning prayers (at the Religious site, or the settlement stone without one).");
            Gatherings = Admin(cfg, c38, "Gatherings", true, "Every GatherEvery days, for the first hour after waking, the settlement gathers at its Religious site when a Priest works there.");
            GatherEvery = Admin(cfg, c38, "GatherEvery", 3, "Days between gatherings (3 = days 3, 6, 9 and so on).");
            GatherCheer = Admin(cfg, c38, "GatherCheer", 10f, "Happiness each villager gets from a gathering. Players there are blessed for free.");
            SiteHealing = Admin(cfg, c38, "SiteHealing", 2f, "A steward heals residents this many times faster while they are inside a Religious site.");
            PriestVisits = Admin(cfg, c38, "PriestVisits", true, "Between looking after the Religious site, a Priest goes to see residents: the grieving, rivals near each other, then whoever is unhappiest (under 75).");
            VisitMinutes = Admin(cfg, c38, "VisitMinutes", 2f, "Minutes between a Priest's visits. The same resident is visited every other day at most.");
            VisitCheer = Admin(cfg, c38, "VisitCheer", 4f, "Happiness an unhappy resident gets from a Priest's visit, for two days. (The grieving have half their grief lifted instead.)");
            VisitMends = Admin(cfg, c38, "VisitMends", 8f, "How much better two rivals think of each other after a Priest's visit, on the scale from -100 to 100 where rivals start at -40. Every three days at most for the same two. 0 = never.");
            SiteGrades = Admin(cfg, c38, "SiteGrades", true, "A Religious site is Plain, Kept or Hallowed by what's built in it. A better one makes gatherings cheer more, with longer blessings. Off: every site counts as Plain.");
            SiteGradeCheer = Admin(cfg, c38, "SiteGradeCheer", 3f, "Happiness a gathering gives on top of GatherCheer for each grade (once at a Kept site, twice at a Hallowed one).");
            SiteGradeBless = Admin(cfg, c38, "SiteGradeBless", 5f, "Minutes a blessing lasts on top of BlessMinutes for each grade.");
            SiteTrophyShield = Admin(cfg, c38, "SiteTrophyShield", 0.10f, "How much less damage the creatures of a boss's biome do (0.10 = 10%) while that boss's trophy hangs in the Religious site and a Priest has dedicated it, one at a time. For villagers who live there, at a work camp too, and for players while blessed there. 0 = off.");
            BardTracks = Admin(cfg, c38, "BardTracks", "home,evening,morning,meadows",
                "The game's own music the Bard plays, by name, comma separated. The log lists every name the game has the first time a Bard plays.");
            BardComfort = Admin(cfg, c38, "BardComfort", 2, "Comfort added for anyone within 15 m of a Bard who is playing.");
            BardVolume = cfg.Bind(c38, "BardVolume", 0.8f, "(This PC) how loud the Bard's music is, 0 to 1. It also follows the game's music volume.");
            BardMusicDuck = cfg.Bind(c38, "BardMusicDuck", 0.25f, "(This PC) the game's own music drops to this share while you can hear a Bard (1 = leave it alone).");
            BardFullWithin = cfg.Bind(c38, "BardFullWithin", 40f, "(This PC) how far a Bard's music carries at full loudness, in metres. Beyond that it slowly fades, to nothing at the edge of the settlement.");
            const string c39 = "04 - Settlement";
            SettlementTiers = Admin(cfg, c39, "SettlementTiers", true,
                "Settlements grow from Camp to Outpost, Homestead, Hamlet, Settlement, Village and Town. Each tier opens jobs, buildings and more workers. Off: every job and building is open, with no worker limit.");
            TierWorkerCaps = Admin(cfg, c39, "TierWorkerCaps", "3,6,9,12,15,18,21", "Villagers at work in a Camp, Outpost, Homestead, Hamlet, Settlement, Village and Town. Hiring is never limited, only working at the stone.");
            TierRanges = Admin(cfg, c39, "TierRanges", "40,60,80,100,115,130,150", "The largest Range a stone's slider goes to at each tier, Camp to Town (never past SettlementRadiusMax).");
            TierBosses = Admin(cfg, c39, "TierBosses", "eikthyr, elder, bonemass, moder, yagluth, queen",
                "The boss that must be beaten to raise a settlement to Outpost, Homestead, Hamlet, Settlement, Village and Town. Names: eikthyr, elder, bonemass, moder, yagluth, queen, fader, none, or a game key such as defeated_gdking. Not used while SettlementReputation is on.");
            TierChecklist = Admin(cfg, c39, "TierChecklist", true,
                "Raising a tier also needs its checklist (beds, buildings, villagers at work, happiness). Off: the boss (with SettlementReputation, the reputation) alone is enough.");
            PrestigeRaises = Admin(cfg, c39, "PrestigeRaises", true,
                "A companion's prestige can raise a settlement instead of the checklist: Prestige I up to Hamlet, then II, III and IV for Settlement, Village and Town, each with that tier's boss beaten (with SettlementReputation, its reputation reached). They must follow you or work there. Each prestige then needs only the settlement tier the one before it reaches.");
            LateBossWorkers = Admin(cfg, c39, "LateBossWorkers", 2, "Extra workers a Town gets for each later boss beaten (Moder, Yagluth, the Queen, Fader).");
            SettlementReputation = Admin(cfg, c39, "SettlementReputation", false,
                "Each settlement earns a reputation, which raises its tiers in place of bosses (TierBosses isn't used). The rest of the checklist stays. Quests from its board, raids held off, feasts and each boss's first defeat add to it. " +
                "A settlement you already have starts with what its tier needs. Traders, quests and how far villagers level quickly still go by bosses. Off: bosses raise tiers, and what a settlement had earned is kept. Needs SettlementTiers.");
            ReputationMarks = Admin(cfg, c39, "ReputationMarks", "20,60,120,200,300,420", "The reputation needed to raise a settlement to Outpost, Homestead, Hamlet, Settlement, Village and Town.");
            ReputationQuest = Admin(cfg, c39, "ReputationQuest", 2, "Reputation for each quest handed in at the settlement's board.");
            ReputationRaid = Admin(cfg, c39, "ReputationRaid", 3, "Reputation for each of the game's raids held off at the settlement.");
            ReputationFeast = Admin(cfg, c39, "ReputationFeast", 2, "Reputation for each feast the cook lays in the Tavern.");
            ReputationNeighbour = Admin(cfg, c39, "ReputationNeighbour", 5, "Reputation for each delivery or errand for a village of another mod (NPC Villages 0.5.0). It goes to your settlement nearest that village.");
            ReputationBoss = Admin(cfg, c39, "ReputationBoss", 30, "Reputation for each boss, the first time it falls, for every settlement. ReputationSeasonMax doesn't limit it.");
            ReputationLeaver = Admin(cfg, c39, "ReputationLeaver", 10, "Reputation lost when a worker leaves because they're unhappy. 0: none.");
            ReputationSeasonMax = Admin(cfg, c39, "ReputationSeasonMax", 40, "The most that quests, raids, feasts and neighbour villages together give in a season of 10 days. A shorter or longer season gives as much less or more. 0: no limit.");
            ReputationSeasonDays = Admin(cfg, c39, "ReputationSeasonDays", 10, "Game days in a season, for ReputationSeasonMax. With the Seasons mod, set it to the days your seasons last, and both begin on the same day.");
            const string c40 = "12 - Families";
            Families = Admin(cfg, c40, "Families", false,
                "Villagers court, marry and have children, who grow up and take up work, and you can marry one yourself. Off: none of it happens or is shown, and children aren't seen; the families you had are kept for when it's on again. Villagers' own courting needs Friendships.");
            MarriageBlessing = Admin(cfg, c40, "MarriageBlessing", true, "Couples ask your blessing before they marry (the Villagers tab, Families). Off: they marry on their own.");
            PlayerMarriage = Admin(cfg, c40, "PlayerMarriage", true, "Players can court and marry a villager who works for them, from the Family line of that villager's window.");
            Couples = Admin(cfg, c40, "Couples", CouplesMode.ManAndWoman, "Who may court and marry: ManAndWoman or Any. Only a man and a woman are blessed with children.");
            FamilyNames = Admin(cfg, c40, "FamilyNames", true, "Villagers born in a settlement are called after their father (Torvaldsson, Torvaldsdottir) until they earn a byname.");
            CourtFriendship = Admin(cfg, c40, "CourtFriendship", 60, "The friendship two villagers need before one may court the other (friends are at 40, the most is 100).");
            CourtChance = Admin(cfg, c40, "CourtChance", 35, "The chance in percent, each day, that two such friends who care for each other begin to court.");
            CourtDays = Admin(cfg, c40, "CourtDays", 6, "Days of courting before two villagers ask to marry.");
            MarriedHappiness = Admin(cfg, c40, "MarriedHappiness", 8f, "Happiness of a married villager who shares a House with their husband or wife, or is married to a player.");
            ApartUnhappiness = Admin(cfg, c40, "ApartUnhappiness", 6f, "Happiness lost by a married villager whose husband or wife sleeps in another House or settlement.");
            MarriedLearning = Admin(cfg, c40, "MarriedLearning", 10, "How much faster happily married villagers learn from work, in percent.");
            SpouseDefence = Admin(cfg, c40, "SpouseDefence", 15, "More damage, in percent, to whatever just hurt a villager's husband or wife.");
            QuarrelChance = Admin(cfg, c40, "QuarrelChance", 5, "The chance in percent, each day, that a married couple quarrels. Traits that clash, unhappiness and living apart each add as much again. 0: never.");
            QuarrelUnhappiness = Admin(cfg, c40, "QuarrelUnhappiness", 8f, "Happiness lost over a quarrel, a refusal or a broken heart.");
            PartDays = Admin(cfg, c40, "PartDays", 4, "Days in a row with no friendship left (0 or less) before a couple parts. You're warned on the first. 0: they never part.");
            GriefUnhappiness = Admin(cfg, c40, "GriefUnhappiness", 20f, "Happiness lost when a husband, wife or child falls, for some days.");
            GriefDays = Admin(cfg, c40, "GriefDays", 20, "Days after which someone whose husband or wife fell, and wasn't raised, may court again.");
            PlayerCourtPoints = Admin(cfg, c40, "PlayerCourtPoints", 80, "How fond of you a villager must be to say yes. Gifts, talks, time together and errands add to it, as the next four settings say.");
            PlayerCourtDays = Admin(cfg, c40, "PlayerCourtDays", 5, "Days you must have courted a villager before they say yes.");
            CourtGiftPoints = Admin(cfg, c40, "CourtGiftPoints", 12, "What a gift adds to how fond of you they are, once a day, times its worth in CourtGifts.");
            CourtTalkPoints = Admin(cfg, c40, "CourtTalkPoints", 5, "What a talk adds, once a day.");
            CourtTimePoints = Admin(cfg, c40, "CourtTimePoints", 5, "What two minutes together add, once a day.");
            CourtErrandPoints = Admin(cfg, c40, "CourtErrandPoints", 20, "What an errand of theirs from the quest board adds.");
            RefusalDays = Admin(cfg, c40, "RefusalDays", 10, "Days before a villager who was turned down may ask the same person again.");
            AskAgainDays = Admin(cfg, c40, "AskAgainDays", 5, "Days after your \"Not yet\" before a couple asks for your blessing again.");
            WeddingTries = Admin(cfg, c40, "WeddingTries", 3, "Evenings on which a wedding couldn't be held before two villagers marry quietly. A player's own wedding waits.");
            CourtGifts = Admin(cfg, c40, "CourtGifts", "Dandelion:1, Thistle:1, Honey:1, Amber:1.25, AmberPearl:1.5, Ruby:2, SilverNecklace:2.5", "Gifts for the one you court or are married to, by item name, and what each is worth.");
            FamilyChildren = Admin(cfg, c40, "Children", true, "Married couples may be blessed with children. Off: no new ones; those there are grow up.");
            ChildBodies = Admin(cfg, c40, "ChildBodies", true, "Children are seen about the settlement: they play, eat, sleep and follow their parents. Off: they're only in the windows until they're grown. Turn it off if children look or behave wrong, or for performance.");
            OneParentStays = Admin(cfg, c40, "OneParentStays", true, "While a couple has children under age, the Dock doesn't send both parents on a trip at once. Off: it may.");
            ChildDays = Admin(cfg, c40, "ChildDays", 40, "Game days from birth to grown (a game day is 30 minutes). Only days with a meal count, and only while somebody runs the settlement.");
            ChildAfterDays = Admin(cfg, c40, "ChildAfterDays", 8, "Days married before a couple may have a child.");
            ChildChance = Admin(cfg, c40, "ChildChance", 35, "The chance in percent, each day, once they share a House with a free bed in it or another House, get on well and are content.");
            ChildGapDays = Admin(cfg, c40, "ChildGapDays", 15, "Days between two children of one couple.");
            ChildrenPerCouple = Admin(cfg, c40, "ChildrenPerCouple", 3, "The most children under age a couple has at once (0 to 20).");
            ChildrenPerSettlement = Admin(cfg, c40, "ChildrenPerSettlement", 4, "The most children under age in a settlement (0 to 20).");
            ChildrenPerWorld = Admin(cfg, c40, "ChildrenPerWorld", 12, "The most children under age in the world (0 to 100).");
            ChildLevelShare = Admin(cfg, c40, "ChildLevelShare", 50, "The level a grown child starts with, in percent of the parent's whose trade they learned. Never over what the bosses beaten allow at full speed.");
            const string c41 = "13 - The year";
            SettlementWinter = Admin(cfg, c41, "SettlementWinter", false,
                "Winter is hard. Each winter morning every house somebody sleeps in burns wood from the settlement's chests. A house without its wood, or without a fire inside, is cold. Villagers who go cold or hungry for days fall ill, then die, though they can be raised. " +
                "Children never do, and days with none of the settlement's players in the world don't count. Needs the Seasons mod, counting game days. Off: winter is as Seasons makes it.");
            WinterWood = Admin(cfg, c41, "WinterWood", 15, "Wood each house somebody sleeps in burns every winter morning, taken from the settlement's chests. 0: a fire inside is enough.");
            WinterColdUnhappiness = Admin(cfg, c41, "WinterColdUnhappiness", 15f, "Happiness lost by a villager with no warm house in winter. They don't wake rested either.");
            WinterSickDays = Admin(cfg, c41, "WinterSickDays", 2, "Winter days spent cold or hungry before a villager falls ill. A day of both counts twice, a good day takes one off (two with a Steward at work). The ill work until noon only, don't wake rested and heal half as fast.");
            WinterDeathDays = Admin(cfg, c41, "WinterDeathDays", 5, "Winter days spent cold or hungry, counted the same way, before a villager dies. At least two more than WinterSickDays, so you're always warned first.");
            WinterDeaths = Admin(cfg, c41, "WinterDeaths", true, "Villagers can die of cold and hunger in winter. They're raised like anyone who fell. Off: they stay very ill until things are better.");
            WinterDeathsADay = Admin(cfg, c41, "WinterDeathsADay", 1, "The most villagers one settlement loses to cold and hunger on one morning. 0: none.");
            WinterWarnDays = Admin(cfg, c41, "WinterWarnDays", 3, "In the last days of fall, this many, you're told each day what the settlement still lacks for winter. The Year page shows it all year. 0: no messages.");
            WinterGoodDay = Admin(cfg, c41, "WinterGoodDay", 3, "With SettlementReputation, the reputation for a winter day on which nobody was cold or hungry. ReputationSeasonMax doesn't limit it.");
            WinterBadDay = Admin(cfg, c41, "WinterBadDay", 3, "With SettlementReputation, the reputation lost on a winter day when a third of the villagers or more were cold or hungry.");
            WinterDeathReputation = Admin(cfg, c41, "WinterDeathReputation", 5, "With SettlementReputation, the reputation lost for each villager who dies of cold or hunger.");
            SpringTax = Admin(cfg, c41, "SpringTax", false,
                "Each settlement is taxed on the first morning of spring, for each worker and each building sign, and has all spring to pay on its Year page. With SettlementReputation, paying earns reputation and not paying costs some. What's owed when summer comes is added to the next spring's tax. " +
                "The first spring is free, and so is one that nobody played. Needs the Seasons mod, counting game days.");
            TaxRates = Admin(cfg, c41, "TaxRates", "10,15,20,25,30,35,40", "Coins for each worker and each building sign, in a Camp, Outpost, Homestead, Hamlet, Settlement, Village and Town. Fields, forests and pens are free.");
            TaxPaid = Admin(cfg, c41, "TaxPaid", 20, "With SettlementReputation, the reputation for a spring tax paid in full before summer, for a spring of 10 days. A shorter or longer one gives as much less or more. ReputationSeasonMax doesn't limit it.");
            TaxUnpaid = Admin(cfg, c41, "TaxUnpaid", 20, "With SettlementReputation, the reputation lost when summer comes and the tax isn't all paid, for a spring of 10 days.");
            TaxSteward = Admin(cfg, c41, "TaxSteward", true, "A Steward at work pays the tax on the last day of spring, if the settlement's chests hold all of it.");
            TaxCollector = Admin(cfg, c41, "TaxCollector", true, "A tax collector walks in when there's a bill, waits at the settlement stone and goes once it's paid or summer comes. Off: pay from the Year page all the same.");
            TaxWarnDays = Admin(cfg, c41, "TaxWarnDays", 3, "In the last days of spring, this many, you're reminded each day of tax still to pay. 0: no reminders.");
            const string c35 = "04 - Settlement";
            KeepLoadedServer = Admin(cfg, c35, "KeepLoadedServer", true,
                "A dedicated server keeps settlements running while no player is near: it loads the area round each settlement stone and runs it itself, until a player comes. While a worker is out of reach of the players there, it goes on running that part. Needs this mod on the server. With nobody online at all they rest, as the world's clock stands still then.");
            KeepLoadedHost = cfg.Bind(c35, "KeepLoadedHost", false,
                "The same on a world you host or play alone: your game also runs your settlements while you are elsewhere in the world (costs frame rate). Off: catch-up adds up their work when you come back.");
            KeepLoadedMax = Admin(cfg, c35, "KeepLoadedMax", 4, "At most this many settlements are kept running, those with the most villagers first.");
            KeepLoadedZones = Admin(cfg, c35, "KeepLoadedZones", 1,
                "How many zones (64 m each) round a settlement stone are kept loaded: 0 = only the stone's own zone, 1 = a 3 by 3 block (about 190 m across), at most 3. A settlement whose range reaches further gets as many as it needs.");
            KeepLoadedWorkers = Admin(cfg, c35, "KeepLoadedWorkers", true,
                "A worker out beyond those zones (at a far forest or mine marker) keeps the zones round it loaded too, so it isn't left frozen at the edge.");
            KeepLoadedViaFgn = Admin(cfg, c35, "KeepLoadedViaFgn", true,
                "With Oris Networking's (or Fire's Ghetto Networking's) Server-Side Simulation on, kept settlements are handed to its keep-alive instead of loaded by Villagers (it then decides how much round each is loaded; KeepLoadedZones is not used). A settlement whose area it refuses (its frame or memory guard) is loaded by Villagers itself instead.");
            KeepLoadedVcp = cfg.Bind(c35, "KeepLoadedVcp", true,
                "With Valheim Community Patch installed, the game that keeps settlements running turns off that mod's Zone Diff Removal for the session " +
                "the first time it loads a settlement itself: that fix picks what to unload round the game's own position, and could unload a kept settlement.");

            const string c36 = "06 - Work, single jobs";
            Expeditions = Admin(cfg, c36, "Expeditions", true, "Miners, woodcutters, gatherers, hunters and fishers go on trips to your work camps when you send them, from a Dock's Camps tab.");
            CampVoyages = Admin(cfg, c36, "CampVoyages", true, "A crew's ship really sails to the work camp and back, through water you've explored. Off: she's gone once she has left the dock, and back when the trip is over.");
            CampCarts = Admin(cfg, c36, "CampCarts", true, "A cart really goes to the work camp and back over land, so you can meet its crew on the road. Off, or where there's no way over land: it's gone once it has left the settlement, and back when the trip is over.");
            CampSupplies = Admin(cfg, c36, "CampSupplies", true, "A trip takes 3 foods a day for everyone along, travel included, from the settlement's chests. 1 mead a day each is optional: without it they bring 10% less.");
            CampTrouble = Admin(cfg, c36, "CampTrouble", true, "Something can go wrong on a trip: half a day late, a quarter of the load lost, or someone hurt. Nobody dies. Guards make it less likely.");
            CampGrowth = Admin(cfg, c36, "CampGrowth", true, "Work camps grow with the days worked there, from campsite to work camp to lodge: more to bring home, and less trouble.");
            CampShaft = Admin(cfg, c36, "CampShaft", 30, "The ore a day a work camp's shaft gives once its rocks run out, for good, however many miners dig. A campsite's gives a third of it, a lodge's twice as much. 0: no shafts.");
            CampReplant = Admin(cfg, c36, "CampReplant", true, "Woodcutters at a work camp plant a sapling where they fell a tree. Off: trees are used up, as ore is.");
            CartOre = Admin(cfg, c36, "CartOre", 41f, "Ore one level 1 miner brings back for each day worked, by cart, +5% for each level above 1 (about 80 at level 20), as long as the camp's deposits hold out.");
            ShipOre = Admin(cfg, c36, "ShipOre", 77f, "Ore one level 1 miner brings back for each day worked, by ship, +5% for each level above 1 (about 150 at level 20). A karve takes 2 workers, a longship 4.");
            CampScanRadius = Admin(cfg, c36, "CampScanRadius", 120f, "How far around a work camp it looks for ore, trees, plants, animals and fish. It looks once, when it's built. 120 m is the most: the game has no more land loaded.");
            CampWood = Admin(cfg, c36, "CampWood", true, "Work camps count their trees, and woodcutters go on trips for them.");
            CampGathering = Admin(cfg, c36, "CampGathering", true, "Work camps count what grows back around them (berries, mushrooms, thistle, tar...), and gatherers go on trips for it.");
            CampGame = Admin(cfg, c36, "CampGame", true, "Work camps count the animals seen around them, and hunters go on trips for meat and hides.");
            CampGameShare = Admin(cfg, c36, "CampGameShare", 3, "How many animals of each kind a camp's hunting ground gives a day.");
            CampFish = Admin(cfg, c36, "CampFish", true, "Work camps count the fish in the water around them (FishTable), and fishers go on trips for it with a rod and bait.");
            CampFishShare = Admin(cfg, c36, "CampFishShare", 15, "How many of each kind of fish a camp's water gives a day. Each takes bait: one for every cast, and FishChance of them land a fish.");
            ExpeditionCryptIron = Admin(cfg, c36, "ExpeditionCryptIron", 200f, "Scrap iron one miner brings back for each day worked at a camp by a sunken crypt.");
            CryptHolds = Admin(cfg, c36, "CryptHolds", 300, "The scrap iron a sunken crypt holds for work camps. After that miners there dig a shaft for it (CampShaft).");
            CampWorldRate = Admin(cfg, c36, "CampWorldRate", true, "Work camps follow the world's resource setting: with three times the resources, crews find and bring home three times as much. Fish stay the same.");
            ExpeditionCryptGuards = Admin(cfg, c36, "ExpeditionCryptGuards", 1, "Guards who must go along on any work camp trip to the Swamp (crypts too) or a later biome. They need a chest and legs from the trip's own biome or a later one. One more must stay on patrol at home, or they won't go.");

            const string c28 = "05 - Work, all jobs";
            RespectWards = Admin(cfg, c28, "RespectWards", true,
                "Villagers leave chests, stations and doors inside another player's active ward alone, unless that ward lists their owner (the settlement stone's builder for the settlement's chests), as a player must.");
            ToolsFromChests = Admin(cfg, c28, "ToolsFromChests", true,
                "A woodcutter, miner or fisher with no working tool in their pack takes one from a settlement chest, and puts it back after ToolReturnSeconds with nothing to do.");
            ToolReturnSeconds = Admin(cfg, c28, "ToolReturnSeconds", 60f, "How long a villager has nothing to do before a borrowed tool goes back to the chests.");
            StandSpotAfter = Admin(cfg, c28, "StandSpotAfter", 8f,
                "Seconds a villager walks toward a tree, rock, chest or station without getting closer before it looks for another place to stand around it.");
            StandSpotTries = Admin(cfg, c28, "StandSpotTries", 3,
                "Other places to stand a villager tries when something blocks its swing, before leaving that tree or rock for 2 minutes. 0 turns stand spots off.");
            DrySwings = Admin(cfg, c28, "DrySwings", 3, "Swings in a row that take no health off a tree, log, stump or rock before the villager moves to another spot.");
            LowChop = Admin(cfg, c28, "LowChop", true,
                "Woodcutters use the axe's downward chop (its second attack) on stumps and on logs lying below their feet, like a player.");
            LowChopBelow = Admin(cfg, c28, "LowChopBelow", 0.3f, "A log whose top is less than this many metres above the woodcutter's feet gets the downward chop.");
            CookStations = Admin(cfg, c28, "CookStations", "$piece_cauldron, $piece_preptable",
                "The crafting stations the cook makes food at, by the game's station name.");

            DropJunk = Admin(cfg, c28, "DropJunk", true,
                "When no chest has room, a worker drops the JunkItems from their pack and carries on, and leaves those on the ground for 10 minutes.");
            JunkItems = Admin(cfg, c28, "JunkItems", "Stone, Resin",
                "Items a worker may drop when every chest is full.");
            CookRawReserve = Admin(cfg, c28, "CookRawReserve", 10,
                "The cook leaves this many of each raw food in the chests uncooked, for recipes and for players.");
            FarmersRestInWinter = Admin(cfg, c28, "FarmersRestInWinter", true,
                "With the Seasons mod, in its winter farmers do the job they help with instead, and no farmer plants a crop that winter kills (Seasons' own list of crops that survive is used).");
            FarmerSeedReserve = Admin(cfg, c28, "FarmerSeedReserve", 5,
                "Farmers keep this many of each seed for replanting what they harvest, and only plant new field spots with the rest.");

            IdleLife = Admin(cfg, c28, "IdleLife", true,
                "A worker with nothing to do tidies, sits or wanders near where it stopped instead of standing still. Off = they wait near home.");
            IdleStartSeconds = Admin(cfg, c28, "IdleStartSeconds", 10f,
                "Seconds a worker waits with nothing to do before its idle life starts.");
            IdleTavern = Admin(cfg, c28, "IdleTavern", true,
                "A worker with nothing to do goes to the settlement's Tavern and sits there (a free chair, else by the sign). Without a Tavern, or off: its idle life near where it stopped.");
            IdleCheckSeconds = Admin(cfg, c28, "IdleCheckSeconds", 45f,
                "Once idle, a worker looks for work again only every this many seconds, give or take a third (45: every 30 to 60 s). Healers and traders keep looking all the time. 0: all the time."); 
            IdleRadius = Admin(cfg, c28, "IdleRadius", 10f,
                "How far (m) an idle worker sits or wanders from where its job left it.");
            IdleChores = Admin(cfg, c28, "IdleChores", true,
                "An idle worker first picks up loose items of its own trade nearby and puts them in the chests.");
            IdleChoreRadius = Admin(cfg, c28, "IdleChoreRadius", 15f,
                "How far (m) an idle worker looks for loose items to tidy.");
            IdleSit = Admin(cfg, c28, "IdleSit", true,
                "An idle worker sometimes sits on a free chair or bench nearby.");
            IdleWander = Admin(cfg, c28, "IdleWander", true,
                "An idle worker sometimes walks over to a chest, a station or a spot nearby.");
            IdleSpeech = Admin(cfg, c28, "IdleSpeech", true,
                "An idle worker says why it has nothing to do, in a speech bubble.");
            IdleSpeechSeconds = Admin(cfg, c28, "IdleSpeechSeconds", 300f,
                "Seconds between an idle worker repeating the same reason. A new reason is said after 60 seconds.");
            IdleSpeechRange = cfg.Bind(c28, "IdleSpeechRange", 20f,
                "(This game only) you see an idle worker's speech bubble within this many metres.");
            StuckWatchSeconds = cfg.Bind("05 - Work, all jobs", "StuckWatchSeconds", 12f,
                "A working villager trying to walk somewhere that hasn't moved 1 m or done any work for this long is noted as stuck (the settlement's Overview says so). 0 turns the watcher off.");

            RecallKey = cfg.Bind("02 - Keys", "SummonKey", new KeyboardShortcut(KeyCode.Quote, KeyCode.LeftShift), "Summons everyone following you to your side at once, wherever they are. One far off with something a portal won't take stays; press the key three times within 5 seconds and they drop it and come.");
            FormPartyKey = cfg.Bind("02 - Keys", "FormPartyKey", new KeyboardShortcut(KeyCode.P, KeyCode.LeftShift),
                "Forms your party: brings every villager you've marked as a companion to you, wherever they are. With all of them there, press it twice to send them home.");
            // the rest of our keys, so every one can be set here. E on a villager, and E and Shift+E on a sign or board, are the
            // game's own Use key (and Shift), set in the game's controls.
            WheelBackKey = cfg.Bind("02 - Keys", "CompanionMenuBackKey", new KeyboardShortcut(KeyCode.Backspace),
                "Goes back a page on the orders wheel (right-click does too).");
            CloseWindowsKey = cfg.Bind("02 - Keys", "CloseWindowsKey", new KeyboardShortcut(KeyCode.Escape),
                "Closes every Villagers window that's open, and stops setting a patrol route. With Esc, the game's menu doesn't open on the same press.");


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
        public static Dictionary<string, int> DefaultBeers = new Dictionary<string, int>();
        public static Dictionary<Villager.JobType, List<string>> Products = new Dictionary<Villager.JobType, List<string>>();
        public static HashSet<string> HuntSet = new HashSet<string>();
        public static HashSet<string> HuntTargetSet = new HashSet<string>();

        // parts of JobProducts' default
        private const string HunterProducts = "Hunter: RawMeat DeerMeat NeckTail HareMeat LoxMeat LeatherScraps DeerHide LoxPelt";
        private const string FisherProducts = "Fisher: Fish1 Fish2 Fish3 Fish4_cave Fish5 Fish6 Fish7 Fish8 Fish9 Fish10 Fish11 Fish12";
        private const string KeeperProducts = "Keeper: ChickenEgg";
        private const string BrewerProducts = "Brewer: MeadHealthMinor MeadStaminaMinor MeadTasty MeadPoisonResist MeadFrostResist MeadHealthMedium MeadStaminaMedium";
        public static ConfigEntry<bool> GearWears, FallDamage, IgnoreWorldModifiers, NoCameraShake;

        // animal keeper
        public static ConfigEntry<int> KeeperFoodFetch;
        public static ConfigEntry<string> KeeperCollect;
        public static ConfigEntry<string> KeeperHatch;
        public static HashSet<string> KeeperCollectSet = new HashSet<string>();
        public static Dictionary<string, KeyValuePair<string[], int>> KeeperHatchRules = new Dictionary<string, KeyValuePair<string[], int>>();

        private static Dictionary<string, KeyValuePair<string[], int>> ParseHatch(string s)
        {
            var d = new Dictionary<string, KeyValuePair<string[], int>>();
            foreach (string part in (s ?? "").Split(';'))
            {
                int eq = part.IndexOf('='), colon = part.LastIndexOf(':');
                if (eq <= 0 || colon <= eq) continue;
                string item = part.Substring(0, eq).Trim();
                string[] names = part.Substring(eq + 1, colon - eq - 1).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
                if (item.Length == 0 || names.Length == 0 || !int.TryParse(part.Substring(colon + 1).Trim(), out int n)) continue;
                d[item] = new KeyValuePair<string[], int>(names, n);
            }
            return d;
        }

        private static void SettingChanged()
        {
            WoodSet = ToSet(WoodItems.Value);
            MineSet = ToSet(MineItems.Value);
            GatherSet = ToSet(GatherItems.Value);
            MineTargetParts = Split(MineTargets.Value).Select(s => s.ToLowerInvariant()).ToList();
            GatherExcludeParts = Split(GatherExclude.Value).Select(s => s.ToLowerInvariant()).ToList();
            GatherExcludeParts.Add(HomeMenu.Plant);
            DefaultTargets = ParseTargets(StockTargets.Value);
            DefaultMeals = ParseTargets(AutoCraftDishes.Value);
            DefaultBeers = ParseTargets(AutoCraftBeers.Value);
            Products = ParseProducts(JobProducts.Value);
            HuntSet = ToSet(HuntItems.Value);
            HuntTargetSet = ToSet(HuntTargets.Value);
            if (KeeperCollect != null) KeeperCollectSet = ToSet(KeeperCollect.Value);
            if (HerderDrops != null) HerderDropSet = ToSet(HerderDrops.Value);
            if (KeeperHatch != null) KeeperHatchRules = ParseHatch(KeeperHatch.Value);
            if (CookStations != null) CookStationSet = ToSet(CookStations.Value);
            if (JunkItems != null) JunkSet = ToSet(JunkItems.Value);
            if (CompostItems != null) CompostSet = ToSet(CompostItems.Value);
        }

        public static IEnumerable<string> Split(string s)
        {
            return (s ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim()).Where(x => x.Length > 0);
        }

        private static HashSet<string> ToSet(string s) => new HashSet<string>(Split(s), StringComparer.OrdinalIgnoreCase);

        public struct StockLine
        {
            public string Prefab;
            public int Stack;    // sells: how many come per purchase. buys: demand.
            public int Price;
            public string GlobalKey;
            public string ItemKey;  // the line's own boss, before the biome's unlock is added
            public string FullKey;  // the boss that opens the whole of this line's biome under gate: discovered ("never": none does)
            public string Kind;     // sells: a kind (bulk, common...) or "made" for a price worked out live; null: Price as written
            public float Each;      // buys: what one is worth to the trader, in coins (may be a fraction); 0: Price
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

        /// <summary>What traders buy, from villagers.traders.yaml.</summary>
        public static List<StockLine> ParseBuys() => TraderConfig.Current.Buys;

        /// <summary>The boss each item's age opens with (prefab lower case to boss key), from villagers.traders.yaml.</summary>
        public static Dictionary<string, string> ParseAges() => TraderConfig.Current.Ages;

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

    }
}
