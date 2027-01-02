namespace Villagers
{
    /// <summary>
    /// Leaving a world (ZNet.OnDestroy). Shared lists and caches are kept in static fields, which outlive the
    /// world; without this, the next world could briefly see settlements, ownership timers, fire cells and so on from
    /// the last one (most were keyed by position or by Unity instance id, which repeat). Lists of live objects that
    /// remove themselves in OnDestroy (Villager.Instances, SettlementBanner.All, RoleSign.All, AreaMarker.All) and
    /// caches of game data that don't depend on the world (item and plant tables, config, UI sprites) are left alone.
    /// </summary>
    internal static class WorldReset
    {
        public static void Run()
        {
            Step("window input block", UiKit.ResetBlocks);
            Step("chests", ChestUtil.ResetWorld);
            Step("drop-off chests", DropOff.ResetWorld);
            Step("stock rules", StockControl.ResetWorld);
            Step("herd limits", HerdLimits.ResetWorld);
            Step("field counts", FieldCrops.ResetWorld);
            Step("building sites", BuildSite.ResetWorld);
            Step("their pieces", BuildMarks.ResetWorld);
            Step("placing a building", PlanPlacer.ResetWorld);
            Step("pictures of buildings", PlanPicture.ResetWorld);
            Step("building along", BuildHelp.ResetWorld);
            Step("what buildings take", PlanParts.ResetWorld);
            Step("compost bins", CompostBin.ResetWorld);
            Step("dining tables", DiningTable.ResetWorld);
            Step("smithy calls", SmithyCall.ResetWorld);
            Step("projectiles", ProjectileWatch.ResetWorld);
            Step("damage memory", DamageMemory.ResetWorld);
            Step("epic loot", EpicLootEffects.ResetWorld);
            Step("work log", WorkLog.ResetWorld);
            Step("wages paid", BailiffJob.ResetWorld);
            Step("training", Training.ResetWorld);
            Step("bard music", BardMusic.ResetWorld);
            Step("blessings", Faith.ResetWorld);
            Step("followers' cards", FollowerHud.Reset);
            Step("job reports", JobReport.ResetWorld);
            Step("settlement maps", SettlementMap.ResetWorld);
            Step("paths", PathGround.ResetWorld);
            Step("pickup chests", Pickup.ResetWorld);
            Step("building outlines", RoleSign.ResetCaches);
            Step("zones map", ZonePicture.ResetWorld);
            Step("window prebuild", WindowCache.Reset);
            Step("pointing", Pointing.ResetWorld);
            Step("doors", Doors.ResetWorld);
            Step("lava", Lava.ResetWorld);
            Step("dyed clothes", Tints.ResetWorld);
            Step("mimic", Mimic.ResetWorld);
            Step("junk list", VillagerJob.ResetLimits);
            Step("idle speech", VillagerJob.ResetIdle);
            Step("scans", Scan.ResetWorld);
            Step("stations", CraftUtil.ResetStations);
            Step("ownership", Ownership.ResetWorld);
            Step("respawner", Respawner.ResetWorld);
            Step("settlements", Settlement.ResetWorld);
            Step("catch-up", CatchUp.ResetWorld);
            Step("night watch", NightWatch.ResetWorld);
            Step("night sleep", NightSleep.ResetWorld);
            Step("routes", RouteMemory.ResetWorld);
            Step("paths", PathBudget.ResetWorld);
            Step("stair links", NavLinks.ResetWorld);
            Step("way graph", WayGraph.ResetWorld);
            Step("dungeon floors", DungeonFloor.ResetWorld);
            Step("dungeon ways", DungeonWays.ResetWorld);
            Step("tames", TamePass.ResetWorld);
            Step("newcomers", Newcomers.ResetWorld);
            Step("beds kept", Kept.ResetWorld);
            Step("saga", Saga.ResetWorld);
            Step("tiers", Tiers.ResetWorld);
            Step("renown", Renown.ResetWorld);
            Step("tech tree", Tree.ResetWorld);
            Step("emotes", Emotes.ResetWorld);
            Step("chatter", Chatter.ResetWorld);
            Step("approach", Approach.ResetWorld);
            Step("omens", Omens.ResetWorld);
            Step("pastimes", Pastimes.ResetWorld);
            Step("nearby", Nearby.ResetWorld);
            Step("enemy targets", EnemyTargets.ResetWorld);
            Step("fires", FireZones.ResetWorld);
            Step("ships", ShipSeats.ResetWorld);
            Step("ships' courses", ShipCourse.ResetWorld);
            Step("steering", ShipSteering.ResetWorld);
            Step("ships under way", ShipVoyage.ResetWorld);
            Step("ships on the water", ShipFloat.ResetWorld);
            Step("dock work", DockWork.ResetWorld);
            Step("carts on the road", CartRoad.ResetWorld);
            Step("cargo", CargoRun.ResetWorld);
            Step("fishing grounds", FishingGrounds.ResetWorld);
            Step("trip orders", TripOrders.ResetWorld);
            Step("ways to camps", BuildingWindow.ForgetWays);
            Step("sea charts", SeaChart.ResetWorld);
            Step("sailing to a pin", SeaTrip.ResetWorld);
            Step("travel", Travel.ResetWorld);
            Step("left behind", LeftBehind.ResetWorld);
            Step("your party", Party.ResetWorld);
            Step("follower catch-up", FollowerCatchUp.ResetWorld);
            Step("poses", Pose.ResetWorld);
            Step("shared rest", SharedRest.ResetWorld);
            Step("furniture", Furniture.ResetWorld);
            Step("threats", Threats.ResetWorld);
            Step("swing times", SwingTimes.Save); // what was learned since the last save
            Step("swing watch", SwingWatch.ResetWorld);
            Step("damage elements", DamageWatch.ResetWorld);
            Step("fight log", FightLog.ResetWorld);
#if VILLAGERS_TEST
            Step("helm test", HelmTest.ResetWorld);
#endif
            Step("knock-outs", KnockOut.ResetWorld);
            Step("beams over the fallen", DownBeacon.ResetWorld);
            Step("players down", PlayerDown.ResetWorld);
            Step("formation", Formation.ResetWorld);
            Step("raid alarm", RaidAlarm.ResetWorld);
            Step("combat", CombatDriver.ResetWorld);
            Step("patrol", Patrol.ResetWorld);
            Step("signs", RoleSign.ResetWorld);
            Step("houses", Houses.ResetWorld);
            Step("blacksmith", BlacksmithJob.ResetWorld);
            Step("known recipes", KnownRecipes.ResetWorld);
            Step("requests", Requests.ResetWorld);
            Step("errands", Errands.ResetWorld); // creature and trophy lookups
            Step("trader shop", TraderShop.ResetWorld);
            Step("trader book", TraderBook.ResetWorld);
            Step("trader market", TraderMarket.ResetWorld);
            Step("trader file", TraderConfig.ResetWorld);
            Step("looks file", Looks.ResetWorld);
            Step("hiring file", HiringConfig.ResetWorld);
            Step("translated names", Loc.ResetWorld);
            Step("fishing spots", FishSpots.ResetWorld);
            Step("levels", Leveling.ResetWorld);
            Step("paths", Specialisations.ResetWorld);
            Step("trophy wall", Trophies.ResetWorld);
            Step("training yard", TrainingYard.ResetWorld);
            Step("villager list", Roster.ResetWorld);
            Step("your settlements' tiers", YourTiers.ResetWorld);
            Step("animal keeper", KeeperJob.ResetWorld);
            Step("needs", Needs.ResetWorld);
            Step("bonds", Bonds.ResetWorld);
            Step("supplies", Supplies.ResetWorld);
            Step("traits", Traits.ResetWorld);
            Step("quest boards", QuestBoard.ResetWorld);
            Step("game rules", GameRules.ResetWorld);
            Step("keep running", KeepLoaded.ResetWorld);
            Step("expeditions", Expedition.ResetWorld);
            Step("docks", DockSigns.ResetWorld);
            Step("piece grid", PieceGrid.ResetWorld);
            Step("guard calls", GuardCall.ResetWorld);
            Step("object links", ZdoLinks.ResetWorld);
            Step("loaded places", Net.ResetWorld);
            Step("hires", HirePending.ResetWorld);
            Step("stacking into packs", PackStacking.ResetWorld);
            Step("log", VLog.ResetWorld);
        }

        private static void Step(string what, System.Action reset)
        {
            try { reset(); }
            catch (System.Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't reset {what} on leaving the world: {e.Message}"); }
        }
    }
}
