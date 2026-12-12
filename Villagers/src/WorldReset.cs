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
            Step("chests", ChestUtil.ResetWorld);
            Step("work log", WorkLog.ResetWorld); // 0.33.0
            Step("scans", Scan.ResetWorld);
            Step("ownership", Ownership.ResetWorld);
            Step("respawner", Respawner.ResetWorld);
            Step("settlements", Settlement.ResetWorld);
            Step("catch-up", CatchUp.ResetWorld);
            Step("routes", RouteMemory.ResetWorld);
            Step("paths", PathBudget.ResetWorld);
            Step("fires", FireZones.ResetWorld);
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
            Step("trader shop", TraderShop.ResetWorld);
            Step("trader book", TraderBook.ResetWorld);
            Step("trader market", TraderMarket.ResetWorld);
            Step("trader file", TraderConfig.ResetWorld);
            Step("hiring file", HiringConfig.ResetWorld);
            Step("fishing spots", FishSpots.ResetWorld);
            Step("levels", Leveling.ResetWorld);
            Step("villager list", Roster.ResetWorld);
            Step("animal keeper", KeeperJob.ResetWorld);
            Step("brewer", BrewerJob.ResetWorld);
            Step("game rules", GameRules.ResetWorld);
            Step("log", VLog.ResetWorld);
        }

        private static void Step(string what, System.Action reset)
        {
            try { reset(); }
            catch (System.Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't reset {what} on leaving the world: {e.Message}"); }
        }
    }
}
