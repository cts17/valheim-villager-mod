using System;
using BepInEx;
using HarmonyLib;
using Jotunn.Managers;
using Jotunn.Utils;
using UnityEngine;

namespace Villagers
{
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGUID = "villagers.valheim";
        public const string PluginName = "Villagers";
        public const string PluginVersion = "0.2.1";

        internal static Plugin Instance;
        internal static BepInEx.Logging.ManualLogSource Log;
        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            VillagerConfig.Bind(Config);

            PrefabManager.OnVanillaPrefabsAvailable += OnVanillaPrefabsAvailable;
            CommandManager.Instance.AddConsoleCommand(new SpawnVillagerCommand());
            CommandManager.Instance.AddConsoleCommand(new ListVillagersCommand());
            CommandManager.Instance.AddConsoleCommand(new DebugVillagersCommand());

            _harmony = new Harmony(PluginGUID);
            _harmony.PatchAll(typeof(Plugin).Assembly);
            Log.LogInfo($"{PluginName} {PluginVersion} loaded");
        }

        private void OnVanillaPrefabsAvailable()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            try { VillagerPrefab.Register(); }
            catch (Exception e) { Log.LogError($"Could not create the villager prefab: {e}"); }
            try { SettlementBanner.RegisterPiece(); }
            catch (Exception e) { Log.LogError($"Could not create the settlement banner: {e}"); }
            try { AreaMarker.RegisterPieces(); }
            catch (Exception e) { Log.LogError($"Could not create the field and forest markers: {e}"); }
        }

        private void Update()
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            Respawner.Tick(p);
            if (IsTyping()) return;

            if (VillagerConfig.RecallKey.Value.IsDown())
                Villager.RecallAll(p);

            if (VillagerConfig.JobKey.Value.IsDown())
            {
                Villager v = Villager.FromHover(p);
                if (v != null) v.RequestNextJob(p);
            }
        }

        private static bool IsTyping()
        {
            return global::Console.IsVisible()
                || (Chat.instance != null && Chat.instance.HasFocus())
                || TextInput.IsVisible()
                || Menu.IsVisible()
                || InventoryGui.IsVisible()
                || Minimap.IsOpen()
                || StoreGui.IsVisible();
        }
    }
}
