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
        public const string PluginVersion = "0.7.0";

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
            PieceWatch.Patch(_harmony);
            DamageWatch.Patch(_harmony);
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
            try { VillagerPack.Register(); }
            catch (Exception e) { Log.LogError($"Could not create the villager pack: {e}"); }
            try { RoleSign.RegisterPiece(); }
            catch (Exception e) { Log.LogError($"Could not create the building sign: {e}"); }
            try { Respawner.RegisterSpiritPrefab(); }
            catch (Exception e) { Log.LogError($"Could not create the respawn marker: {e}"); }
        }

        private void Update()
        {
            // The server (or the host of a local world) keeps the death records and brings villagers back.
            if (Net.IsServer)
            {
                Respawner.ServerTick();
                Ownership.ServerTick();
            }
            Ownership.ClientTick();

            Player p = Player.m_localPlayer;
            if (p == null) return;
            Respawner.MigrateLegacy(p);
            if (IsTyping()) return;

            if (VillagerConfig.RecallKey.Value.IsDown())
                Villager.RecallAll(p);

            if (VillagerConfig.JobKey.Value.IsDown())
            {
                GameObject hover = p.GetHoverObject();
                RoleSign sign = hover ? hover.GetComponentInParent<RoleSign>() : null;
                if (sign != null) sign.CycleReach(p);
                else
                {
                    Villager v = Villager.FromHover(p);
                    if (v != null) v.RequestNextJob(p);
                }
            }

            if (VillagerConfig.MoveKey.Value.IsDown())
            {
                Villager v = Villager.FromHover(p);
                if (v != null) Houses.StartMove(p, v);
            }

            // Third job first: Shift+H also counts as H on some setups.
            if (VillagerConfig.Job3Key.Value.IsDown())
            {
                Villager v = Villager.FromHover(p);
                if (v != null) v.RequestExtraJob(p, 3);
            }
            else if (VillagerConfig.Job2Key.Value.IsDown() && !ZInput.GetKey(KeyCode.LeftShift) && !ZInput.GetKey(KeyCode.RightShift))
            {
                Villager v = Villager.FromHover(p);
                if (v != null) v.RequestExtraJob(p, 2);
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
