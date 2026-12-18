namespace Villagers
{
    /// <summary>
    /// 0.17.1: leaving a world (ZNet.OnDestroy). Shared lists and caches are kept in static fields, which outlive the
    /// world; without this, the next world could briefly see settlements, ownership timers, fire cells and so on from
    /// the last one (most were keyed by position or by Unity instance id, which repeat). Lists of live objects that
    /// remove themselves in OnDestroy (Villager.Instances, SettlementBanner.All, RoleSign.All, AreaMarker.All) and
    /// caches of game data that don't depend on the world (item and plant tables, config, UI sprites) are left alone.
    /// </summary>
    internal static class WorldReset
    {
        public static void Run()
        {
            Step("window input block", UiKit.ResetBlocks); // 0.126.0
            Step("chests", ChestUtil.ResetWorld);
            Step("projectiles", ProjectileWatch.ResetWorld); // 0.124.4
            Step("damage memory", DamageMemory.ResetWorld); // 0.124.4
            Step("work log", WorkLog.ResetWorld); // 0.33.0
            Step("steward training", StewardJob.ResetWorld); // 0.83.0
            Step("bard music", BardMusic.ResetWorld); // 0.119.0
            Step("bard audiences", BardJob.ResetWorld); // 0.119.0
            Step("blessings", Faith.ResetWorld); // 0.119.0
            Step("followers' cards", FollowerHud.Reset); // 0.60.9
            Step("job reports", JobReport.ResetWorld); // 0.41.0
            Step("settlement maps", SettlementMap.ResetWorld); // 0.46.0
            Step("paths", PathGround.ResetWorld); // 0.92.0
            Step("pickup chests", Pickup.ResetWorld); // 0.96.0
            Step("building outlines", RoleSign.ResetCaches); // 0.96.2
            Step("movement overlay", MoveTests.ResetWorld); // 0.49.0
            Step("window prebuild", WindowCache.Reset); // 0.51.0
            Step("pointing", Pointing.ResetWorld); // 0.52.0
            Step("doors", Doors.ResetWorld);       // 0.53.0
            Step("lava", Lava.ResetWorld);         // 0.53.0
            Step("mimic", Mimic.ResetWorld);       // 0.55.0
            Step("junk list", VillagerJob.ResetLimits); // 0.43.0
            Step("idle speech", VillagerJob.ResetIdle); // 0.44.0
            Step("scans", Scan.ResetWorld);
            Step("stations", CraftUtil.ResetStations); // 0.100.4
            Step("ownership", Ownership.ResetWorld);
            Step("respawner", Respawner.ResetWorld);
            Step("settlements", Settlement.ResetWorld);
            Step("catch-up", CatchUp.ResetWorld);
            Step("routes", RouteMemory.ResetWorld);
            Step("paths", PathBudget.ResetWorld);
            Step("stair links", NavLinks.ResetWorld); // 0.67.0
            Step("tames", TamePass.ResetWorld);       // 0.67.0
            Step("newcomers", Newcomers.ResetWorld);  // 0.69.0
            Step("saga", Saga.ResetWorld);            // 0.70.0
            Step("tiers", Tiers.ResetWorld);          // 0.120.0
            Step("emotes", Emotes.ResetWorld);        // 0.71.0
            Step("chatter", Chatter.ResetWorld);      // 0.72.0
            Step("omens", Omens.ResetWorld);          // 0.73.0
            Step("nearby", Nearby.ResetWorld);        // 0.104.2
            Step("fires", FireZones.ResetWorld);
            Step("fight log", FightLog.ResetWorld); // 0.124.4: a fight still going is written
            Step("ships", ShipSeats.ResetWorld);
            Step("travel", Travel.ResetWorld);
            Step("follower catch-up", FollowerCatchUp.ResetWorld); // 0.30.0
            Step("poses", Pose.ResetWorld);
            Step("threats", Threats.ResetWorld);
            Step("knock-outs", KnockOut.ResetWorld);
            Step("formation", Formation.ResetWorld);
            Step("raid alarm", RaidAlarm.ResetWorld);
            Step("combat", CombatDriver.ResetWorld);
            Step("patrol", Patrol.ResetWorld);
            Step("signs", RoleSign.ResetWorld);
            Step("houses", Houses.ResetWorld);
            Step("blacksmith", BlacksmithJob.ResetWorld);
            Step("known recipes", KnownRecipes.ResetWorld);
            Step("requests", Requests.ResetWorld);
            Step("errands", Errands.ResetWorld); // 0.60.3: creature and trophy lookups
            Step("trader shop", TraderShop.ResetWorld);
            Step("trader book", TraderBook.ResetWorld);
            Step("trader market", TraderMarket.ResetWorld);
            Step("trader file", TraderConfig.ResetWorld);
            Step("looks file", Looks.ResetWorld); // 0.126.0
            Step("hiring file", HiringConfig.ResetWorld);
            Step("translated names", Loc.ResetWorld);
            Step("fishing spots", FishSpots.ResetWorld);
            Step("levels", Leveling.ResetWorld);
            Step("paths", Specialisations.ResetWorld); // 0.124.0
            Step("villager list", Roster.ResetWorld);
            Step("animal keeper", KeeperJob.ResetWorld);
            Step("brewer", BrewerJob.ResetWorld);
            Step("needs", Needs.ResetWorld); // 0.58.0
            Step("bonds", Bonds.ResetWorld); // 0.125.0
            Step("supplies", Supplies.ResetWorld); // 0.125.0
            Step("traits", Traits.ResetWorld); // 0.59.0
            Step("quest boards", QuestBoard.ResetWorld); // 0.60.0
            Step("game rules", GameRules.ResetWorld);
            Step("keep running", KeepLoaded.ResetWorld); // 0.74.0
            Step("expeditions", Expedition.ResetWorld); // 0.85.0
            Step("docks", DockSigns.ResetWorld); // 0.88.0
            Step("piece grid", PieceGrid.ResetWorld); // 0.76.0
            Step("guard calls", GuardCall.ResetWorld); // 0.77.0
            Step("object links", ZdoLinks.ResetWorld); // 0.78.0
            Step("log", VLog.ResetWorld);
        }

        private static void Step(string what, System.Action reset)
        {
            try { reset(); }
            catch (System.Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't reset {what} on leaving the world: {e.Message}"); }
        }
    }
}
