using BepInEx.Configuration;

namespace NpcVillages
{
    /// <summary>The settings. All of them are the server's: everyone plays by the same ones.</summary>
    internal static class ModConfig
    {
        public static ConfigEntry<int> PerWorld;
        public static ConfigEntry<bool> NoBuilding, Breakable, PeopleDie, TopReward;
        public static ConfigEntry<float> ReplaceDays, ShareDays, AmountFactor, WaitFactor;
        public static ConfigEntry<bool> Raids, Requests, Paths, Errands, Routes, Loans, Feasts;
        public static ConfigEntry<float> RaidDays, RequestDays, ErrandDays, FeastDays, FeastMinutes;
        public static ConfigEntry<int> MostShares, PiecesPerFrame;

        public static void Bind(ConfigFile c)
        {
            ConfigEntry<T> Of<T>(string group, string key, T value, string text, AcceptableValueBase range = null) =>
                c.Bind(group, key, value, new ConfigDescription(text, range, new ConfigurationManagerAttributes { IsAdminOnly = true }));

            PerWorld = Of("World", "VillagesPerWorld", 3, "How many of each kind of village a new world gets. 0: none; use npcv_place. Only counts when the world is made.", new AcceptableValueRange<int>(0, 20));
            NoBuilding = Of("Village", "NoBuildingInside", true, "Players can't build inside a village. The village's own pieces can never be taken down with the hammer.");
            Breakable = Of("Village", "BuildingsCanBreak", false, "Raids, creatures and players can damage a village's buildings. Off: nothing wears them down either.");
            PeopleDie = Of("Village", "PeopleCanDie", true, "The people of a village can die. Someone new takes their place after ReplaceDays.");
            ReplaceDays = Of("Village", "ReplaceDays", 3f, "Days until someone new takes the place of a villager who died or joined a player.", new AcceptableValueRange<float>(0f, 100f));
            AmountFactor = Of("Growing", "AmountFactor", 1f, "Everything a village asks for, times this. 0.1 is handy for testing.", new AcceptableValueRange<float>(0.01f, 10f));
            WaitFactor = Of("Growing", "WaitFactor", 1f, "The days a building takes, and those between the last delivery and the next stage, times this. 0: at once.", new AcceptableValueRange<float>(0f, 10f));
            ShareDays = Of("Thanks", "ShareEveryDays", 2f, "Days between two shares a village sets aside for whoever comes by. 0: none.", new AcceptableValueRange<float>(0f, 100f));
            MostShares = Of("Thanks", "MostSharesWaiting", 3, "No more than this many shares wait at once.", new AcceptableValueRange<int>(1, 20));
            TopReward = Of("Thanks", "SomeoneMayJoin", true, "A village that thrives lets one of its people join a player, once.");
            var days = new AcceptableValueRange<float>(0.01f, 100f);
            Raids = Of("Raids", "Raids", true, "A village worth robbing is raided now and then, only while players are there. A lost raid costs it a share or half a day, never more.");
            RaidDays = Of("Raids", "RaidEveryDays", 4f, "Days between two raids.", days);
            Requests = Of("Requests", "Requests", true, "The elder brings problems where every answer costs something.");
            RequestDays = Of("Requests", "RequestEveryDays", 3f, "Days from one answer to the next request.", days);
            Paths = Of("Paths", "Paths", true, "At its last stage a player picks what a village becomes. Off: it stops there, and its last stage says who may join you.");
            Errands = Of("Errands", "Errands", true, "Villages ask to find someone, bring someone, or get something back. (The one that a stage asks for isn't part of this.)");
            ErrandDays = Of("Errands", "ErrandEveryDays", 2f, "Days from one errand to the next.", days);
            Routes = Of("Ties", "SupplyRoutes", true, "A village can send goods to a crate at your home, by the clock. Off: crates stop trading; what's in them stays.");
            Loans = Of("Ties", "Loans", true, "A villager of yours who waits inside a village helps it: everything there takes a tenth less for each of them, three at most.");
            Feasts = Of("Ties", "Feasts", true, "Players can hold a feast in a village.");
            FeastDays = Of("Ties", "FeastEveryDays", 6f, "Days between two feasts in one village.", days);
            FeastMinutes = Of("Ties", "FeastMinutes", 3f, "How long a feast lasts, in minutes.", new AcceptableValueRange<float>(0.5f, 30f));
            PiecesPerFrame = Of("Technical", "PiecesPerFrame", 8, "How many pieces go up each frame, in all villages here together.", new AcceptableValueRange<int>(1, 50));
            AmountFactor.SettingChanged += (a, b) => VillageFiles.Reload();
            WaitFactor.SettingChanged += (a, b) => VillageFiles.Reload();
        }
    }
}
