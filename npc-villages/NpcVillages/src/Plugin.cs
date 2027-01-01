using System;
using BepInEx;
using HarmonyLib;
using Jotunn.Managers;
using Jotunn.Utils;

namespace NpcVillages
{
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [BepInDependency(VillagersLink.Guid)] // no version: without its residents (before 1.7.0) villages still grow, but stand empty
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGUID = "npcvillages.valheim";
        public const string PluginName = "NPC Villages";
        public const string PluginVersion = "2.1.0";

        internal static Plugin Instance;
        internal static BepInEx.Logging.ManualLogSource Log;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            ModConfig.Bind(Config);
            Step("villagers", VillagersLink.Bind);
            Step("files", VillageFiles.Start);
            _ = PrefabManager.Instance; _ = ZoneManager.Instance; // these events only come once their managers are there
            PrefabManager.OnVanillaPrefabsAvailable += MakePrefabs;
            ZoneManager.OnVanillaLocationsAvailable += MakeLocations;
            foreach (Jotunn.Entities.ConsoleCommand c in Commands.All()) CommandManager.Instance.AddConsoleCommand(c);

            var harmony = new Harmony(PluginGUID);
            // each patch class on its own, so one that no longer fits the game can't stop the others
            foreach (Type t in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
                Step("patch " + t.Name, () => harmony.CreateClassProcessor(t).Patch());
            Log.LogInfo($"{PluginName} {PluginVersion} loaded");
        }

        private static void MakePrefabs()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= MakePrefabs;
            Step("the village marker", MarkerPrefab.Register);
            Step("what errands leave out there", MarkerPrefab.RegisterThing);
            Step("the supply crate", SupplyCrate.Register);
        }

        private static void MakeLocations()
        {
            ZoneManager.OnVanillaLocationsAvailable -= MakeLocations;
            Step("villages in new worlds", MarkerPrefab.RegisterLocations);
        }

        private void Update()
        {
            Step("the village files", VillageFiles.Tick);
            Step("messages", Messages.Tick);
            Step("deliveries", Deliveries.Tick);
            Step("the village window", VillageWindow.Tick);
            Step("the marks of plots", PlotMarks.Tick);
            Step("on an errand", OnTheWay.Tick);
        }

        private static readonly System.Collections.Generic.HashSet<string> s_failed = new System.Collections.Generic.HashSet<string>();

        /// <summary>One step that throws is logged once and the rest goes on.</summary>
        internal static void Step(string what, Action run)
        {
            try { run(); }
            catch (Exception e) { if (s_failed.Add(what)) Log.LogError($"{PluginName}: {what} failed (logged once, the rest goes on): {e}"); }
        }

        private static readonly System.Collections.Generic.HashSet<string> s_said = new System.Collections.Generic.HashSet<string>();

        internal static void WarnOnce(string text) { if (s_said.Add(text)) Log.LogWarning(text); }
    }
}
