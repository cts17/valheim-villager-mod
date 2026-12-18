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
    [BepInDependency("randyknapp.mods.epicloot", BepInDependency.DependencyFlags.SoftDependency)] // 0.101.1: load after Epic Loot when it's there
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public class Plugin : BaseUnityPlugin
    {
        /// <summary>0.118.0: our console commands by name, so the commands window can run them as buttons.</summary>
        internal static readonly System.Collections.Generic.Dictionary<string, Jotunn.Entities.ConsoleCommand> Commands =
            new System.Collections.Generic.Dictionary<string, Jotunn.Entities.ConsoleCommand>();

        private static void AddCommand(Jotunn.Entities.ConsoleCommand c)
        {
            Commands[c.Name] = c;
            CommandManager.Instance.AddConsoleCommand(c);
        }

        public const string PluginGUID = "villagers.valheim";
        public const string PluginName = "Villagers";
        public const string PluginVersion = "0.124.4";

        internal static Plugin Instance;
        internal static BepInEx.Logging.ManualLogSource Log;
        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            VillagerConfig.Bind(Config);
            ConfigTidy.Run(Config);      // drop settings this version no longer has

            PrefabManager.OnVanillaPrefabsAvailable += OnVanillaPrefabsAvailable;
            AddCommand(new SpawnVillagerCommand());
            AddCommand(new ResetPanelsCommand()); // 0.117.0
            AddCommand(new ListVillagersCommand());
            AddCommand(new DebugVillagersCommand());
            AddCommand(new PerfCommand()); // 0.63.0
            AddCommand(new FightLogCommand()); // 0.124.3
            AddCommand(new RoutesCommand());   // phase 10
            AddCommand(new KeepLoadedCommand()); // 0.74.0
            AddCommand(new LevelVillagerCommand()); // 0.20.0
            AddCommand(new SpecVillagerCommand()); // 0.124.0
            AddCommand(new XpRateCommand()); // 0.126.0
            AddCommand(new JobsCommand());          // 0.41.0
            AddCommand(new GotoCommand());          // 0.49.0
            AddCommand(new PathCommand());          // 0.49.0
            AddCommand(new MapCommand());           // 0.49.0

            _harmony = new Harmony(PluginGUID);
            _harmony.PatchAll(typeof(Plugin).Assembly);
            // 0.121.1: each patch on its own, so one that fails can't stop the rest of the start-up (the clock tasks below).
            Safe("piece watch", () => PieceWatch.Patch(_harmony));
            Safe("damage", () => DamagePath.Patch(_harmony));  // 0.27.0: one patch on a hit for dodging, focus fire, meads, experience, armor
            Safe("combos", () => ChainPatch.Patch(_harmony));  // 0.34.0: villagers carry combos on, like a player holding attack
            Safe("armor", () => VillagerArmor.Patch(_harmony)); // 0.17.2: armor works on villagers
            Safe("leveling", () => Leveling.Patch(_harmony));   // 0.20.0: levels drive villagers' skills
            Safe("knock-out", () => KnockOut.Patch(_harmony));  // phase 6
            Safe("fight log", () => FightLog.Patch(_harmony));  // 0.124.3: counts for comparing fights
            Safe("gear slots", () => GearSlots.Patch(_harmony)); // 0.113.0: worn gear in gear cells, not the pack grid
            AddClockTasks();             // 0.104.0
            try { CatchUpSprint.RegisterEffect(); } // 0.111.0: the "Catching up" status effect
            catch (Exception e) { Log.LogWarning($"Could not add the Catching up status effect (followers still sprint): {e.Message}"); }
            try { Faith.RegisterEffect(); } // 0.119.0: the Priest's blessing
            catch (Exception e) { Log.LogWarning($"Could not add the Blessed status effect (blessings still work, without the icon): {e.Message}"); }
            Safe("bard music", () => BardMusic.Patch(_harmony)); // 0.119.0: the game's music turned down near a Bard, and comfort
            Log.LogInfo($"{PluginName} {PluginVersion} loaded");
        }

        /// <summary>
        /// 0.104.0: the settlement-wide work done every frame, in the village clock. The fixed ones run every frame in
        /// this order; the deferrable ones may wait a frame or a few when the frame's share is used up (see VillageClock).
        /// </summary>
        private static void Safe(string what, Action patch)
        {
            try { patch(); }
            catch (Exception e) { Log.LogError($"Villagers: the {what} patch failed and is left out: {e}"); }
        }

        private static void AddClockTasks()
        {
            VillageClock.Add("settlement pieces", Settlement.TickAll); // 0.102.2: changed settlements list their pieces again here
            VillageClock.Add("settlement maps", MapTick);              // 0.46.0: settlement maps are built a little each frame
            VillageClock.Add("stairs and ladders", LinksTick);         // 0.67.0: stairs and ladders in the walking map
            VillageClock.Add("keep-loaded areas", KeepLoadedTick);     // 0.74.0: settlements keep running while nobody is near
            VillageClock.Add("expeditions", ExpeditionTick);           // 0.85.0: miners' expeditions to work camps
            VillageClock.Add("tames", TamePass.Tick, true);            // 0.67.0: villagers walk through tames
            VillageClock.Add("newcomers", Newcomers.Tick, true);       // 0.69.0: strangers moving in
            VillageClock.Add("saga", Saga.Tick, true);                 // 0.70.0: raids and bosses for the saga
            VillageClock.Add("emotes", Emotes.Tick, true);             // 0.71.0
            VillageClock.Add("chatter", Chatter.Tick, true);           // 0.72.0
            VillageClock.Add("omens", Omens.Tick, true);               // 0.73.0: the server shares the raid timer
        }

        private static void MapTick()
        {
            long t0 = PerfMeter.Begin();
            SettlementMap.TickAll();
            PerfMeter.End(PerfMeter.Slot.MapBuild, t0);
        }

        private static void LinksTick()
        {
            long t0 = PerfMeter.Begin();
            NavLinks.Tick();
            PerfMeter.End(PerfMeter.Slot.NavLinks, t0);
        }

        private static void KeepLoadedTick()
        {
            long t0 = PerfMeter.Begin();
            KeepLoaded.Tick();
            PerfMeter.End(PerfMeter.Slot.KeepLoaded, t0);
        }

        private static void ExpeditionTick()
        {
            long t0 = PerfMeter.Begin();
            Expedition.Tick();
            PerfMeter.End(PerfMeter.Slot.Expeditions, t0);
        }

        private void OnVanillaPrefabsAvailable()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabsAvailable;
            try { VillagerPrefab.Register(); }
            catch (Exception e) { Log.LogError($"Could not create the villager prefab: {e}"); }
            try { SettlementBanner.RegisterPiece(); }
            catch (Exception e) { Log.LogError($"Could not create the settlement stone: {e}"); }
            try { AreaMarker.RegisterPieces(); }
            catch (Exception e) { Log.LogError($"Could not create the field and forest markers: {e}"); }
            try { VillagerPack.Register(); }
            catch (Exception e) { Log.LogError($"Could not create the villager pack: {e}"); }
            try { RoleSign.RegisterPiece(); }
            catch (Exception e) { Log.LogError($"Could not create the building sign: {e}"); }
            try { QuestBoard.RegisterPiece(); } // 0.60.0
            catch (Exception e) { Log.LogError($"Could not create the quest board: {e}"); }
            try { DiningTable.RegisterPiece(); } // 0.124.4
            catch (Exception e) { Log.LogError($"Could not create the dining table: {e}"); }
            try { Expedition.RegisterPieces(); } // 0.85.0
            catch (Exception e) { Log.LogError($"Could not create the work camp: {e}"); }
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
                TraderConfig.ServerTick(); // 0.18.0: notices edits to the trader file and sends them out
                Looks.ServerTick(); // 0.126.0
                HiringConfig.ServerTick(); // 0.23.0: the same for the hiring file
            }
            Ownership.ClientTick();
            PerfMeter.Tick(); // 0.63.0: vlg_perf
            long mapT = PerfMeter.Begin();
            VillageClock.Tick();     // 0.104.0: the settlement-wide frame tasks (AddClockTasks)
            PerfMeter.End(PerfMeter.Slot.Map, mapT);
            UiKit.LayerTick(); // 0.50.0
            WindowCache.Tick(); // 0.51.0
            KnownRecipes.Tick(); // 0.28.0

            Player p = Player.m_localPlayer;
            PlayerHelpUp.Tick(p); // 0.126.0
            if (p == null) return;
            Travel.Tick(p); // 0.15.0: portals and dungeon doors
            FightLog.Tick(); // 0.124.3
            Hugin.Tick(); // 0.125.0: the raven's tips
            GameUi.Tick();   // 0.124.4: the real slot colour, read off your inventory
            FollowerCatchUp.Tick(p); // 0.30.0: followers left behind come to you
            TraderConfig.Tick(); // 0.18.0: asks the server for its trader file
            Looks.Tick(); // 0.126.0
            HiringConfig.Tick(); // 0.23.0: and for its hiring file
            Patrol.DrawTick();
            MoveTests.Tick(p); // 0.49.0: vlg_path and vlg_map
            Roster.Tick(p); // 0.21.0: the villager list and its map pins
            VillagerFrame.Tick(); // 0.120.2: the villager's own window, with the pack grid moved into it
            GearView.Tick(p); // 0.31.0: what a villager wears and their quick slots, beside their pack
            VillagerSide.Tick(p); // 0.114.0: their settings, on the other side of the pack
            VillagerFrame.Layout(); // 0.120.2: places the three parts in it
            FollowerHud.Tick(p); // 0.60.9: the followers' cards
            BardMusic.Tick(p); // 0.119.0: the Bards' music near you
            Faith.PlayerTick(p); // 0.119.0: blessed at a gathering
            if (!ChatOrConsole() && !SettlementPanel.IsOpen && !VillagerPanel.IsOpen && !CompanionWheel.IsOpen && !TradeWindow.IsOpen && !QuestWindow.IsOpen && !Menu.IsVisible()
                && VillagerConfig.RosterKey.Value.IsDown()) RosterWindow.Toggle(p);
            // Phase 8: the settlement panel key works while the panel is open (to close it).
            if (!ChatOrConsole() && !CompanionWheel.IsOpen && !TradeWindow.IsOpen && !QuestWindow.IsOpen && !VillagerPanel.IsOpen && VillagerConfig.PanelKey.Value.IsDown())
            {
                // 0.29.0: on a Blacksmith, Cook or Brewer, the panel opens on what others ask of them.
                Villager talk = SettlementPanel.IsOpen ? null : Villager.FromHover(p);
                if (talk == null || !SettlementPanel.OpenRequests(p, talk)) SettlementPanel.Toggle(p);
            }
            // Phase 9: the companion wheel (hold the key, let go over a slice).
            CompanionWheel.KeyTick(p, OtherWindowOpen());
            if (IsTyping()) return;
            Pointing.KeyTick(p, OtherWindowOpen() || CompanionWheel.IsOpen); // 0.52.0
            Mimic.Tick(p); // 0.55.0

            // 0.114.0: the jobs, role, shift, route and bed keys moved into the villager's panel (E on them). Esc stops
            // setting a patrol route (that was the route key again).
            // 0.117.0: Esc is now handled before the game's menu sees it (EscCloses).
            if (VillagerConfig.RecallKey.Value.IsDown())
                Villager.RecallAll(p);
            // 0.118.0: the console commands as buttons (no key unless you set one).
            if (!ChatOrConsole() && !Menu.IsVisible() && VillagerConfig.ConsolePanelKey.Value.MainKey != KeyCode.None
                && VillagerConfig.ConsolePanelKey.Value.IsDown()) CommandsWindow.Toggle();
        }

        private static bool ChatOrConsole()
        {
            return global::Console.IsVisible() || (Chat.instance != null && Chat.instance.HasFocus()) || TextInput.IsVisible();
        }

        private static bool OtherWindowOpen()
        {
            return SettlementPanel.IsOpen || VillagerPanel.IsOpen || TradeWindow.IsOpen || QuestWindow.IsOpen || RosterWindow.IsOpen || BuildingWindow.IsOpen || KeepListWindow.IsOpen || ChatOrConsole() || Menu.IsVisible() || InventoryGui.IsVisible()
                || Minimap.IsOpen() || StoreGui.IsVisible() || InPlacement();
        }

        // Building with the hammer: the wheel key stays the game's (or other mods') while a piece is being placed.
        private static bool InPlacement()
        {
            Player p = Player.m_localPlayer;
            return p != null && p.InPlaceMode();
        }

        private static bool IsTyping()
        {
            return SettlementPanel.IsOpen || VillagerPanel.IsOpen || CompanionWheel.IsOpen || TradeWindow.IsOpen || QuestWindow.IsOpen || RosterWindow.IsOpen
                || BuildingWindow.IsOpen || KeepListWindow.IsOpen
                || global::Console.IsVisible()
                || (Chat.instance != null && Chat.instance.HasFocus())
                || TextInput.IsVisible()
                || Menu.IsVisible()
                || InventoryGui.IsVisible()
                || Minimap.IsOpen()
                || StoreGui.IsVisible();
        }
    }
}
