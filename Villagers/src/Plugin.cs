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
    [BepInDependency("randyknapp.mods.epicloot", BepInDependency.DependencyFlags.SoftDependency)] // load after Epic Loot when it's there
    [BepInDependency("com.Bento.MissingPieces", BepInDependency.DependencyFlags.SoftDependency)] // its drawers take chest labels
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public class Plugin : BaseUnityPlugin
    {
        /// <summary>Our console commands by name, so the commands window can run them as buttons.</summary>
        internal static readonly System.Collections.Generic.Dictionary<string, Jotunn.Entities.ConsoleCommand> Commands =
            new System.Collections.Generic.Dictionary<string, Jotunn.Entities.ConsoleCommand>();

        private static void AddCommand(Jotunn.Entities.ConsoleCommand c)
        {
            Commands[c.Name] = c;
            CommandManager.Instance.AddConsoleCommand(c);
        }

        public const string PluginGUID = "villagers.valheim";
        public const string PluginName = "Villagers";
        public const string PluginVersion = "1.1.0";

        internal static Plugin Instance;
        internal static BepInEx.Logging.ManualLogSource Log;
        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            VillagerConfig.Bind(Config);

            PrefabManager.OnVanillaPrefabsAvailable += OnVanillaPrefabsAvailable;
            AddCommand(new SpawnVillagerCommand());
            AddCommand(new ResetPanelsCommand());
            AddCommand(new KeepLoadedCommand());
            AddCommand(new LevelVillagerCommand());
#if VILLAGERS_TEST
            AddCommand(new FightLogCommand()); // test builds only
#endif

            _harmony = new Harmony(PluginGUID);
            _harmony.PatchAll(typeof(Plugin).Assembly);
            // each patch on its own, so one that fails can't stop the rest of the start-up (the clock tasks below).
            Safe("piece watch", () => PieceWatch.Patch(_harmony));
            Safe("damage", () => DamagePath.Patch(_harmony));  // one patch on a hit for dodging, focus fire, meads, experience, armor
            Safe("combos", () => ChainPatch.Patch(_harmony));  // villagers carry combos on, like a player holding attack
            Safe("crossbows", () => CrossbowPatch.Patch(_harmony)); // villagers load and fire crossbows
            Safe("enemy targets", () => EnemyTargets.Patch(_harmony)); // taunts hold; monsters' targets shared between games
            Safe("focus nudge", () => FocusFire.Patch(_harmony)); // your hit: companions react at once, whoever runs the creature
            Safe("swing times", () => SwingWatch.Patch(_harmony)); // creatures' swing times learned from every swing near a villager
            Safe("arrow aim", () => ArrowAim.Patch(_harmony));     // villagers' arrows go where they aimed
            Safe("arrow watch", () => ProjectileWatch.Patch(_harmony)); // enemies' arrows fired on another game are seen here too
            Safe("epic loot", () => EpicLootEffects.Patch(_harmony)); // Epic Loot's fighting enchantments work on villagers
            Safe("missing pieces", () => MissingPieces.Patch(_harmony)); // MissingPieces' drawers take chest labels
            Safe("fight log", () => FightLog.Patch(_harmony));     // test builds only (VILLAGERS_TEST): counts per fight
            Safe("armor", () => VillagerArmor.Patch(_harmony)); // armor works on villagers
            Safe("leveling", () => Leveling.Patch(_harmony));   // levels drive villagers' skills
            Safe("knock-out", () => KnockOut.Patch(_harmony));
            Safe("gear slots", () => GearSlots.Patch(_harmony)); // worn gear in gear cells, not the pack grid
            Safe("recycle marks", () => Armory.Patch(_harmony)); // an old piece you take back is no longer recycled
            AddClockTasks();
            try { CatchUpSprint.RegisterEffect(); } // the "Catching up" status effect
            catch (Exception e) { Log.LogWarning($"Could not add the Catching up status effect (followers still sprint): {e.Message}"); }
            try { Faith.RegisterEffect(); } // the Priest's blessing
            catch (Exception e) { Log.LogWarning($"Could not add the Blessed status effect (blessings still work, without the icon): {e.Message}"); }
            Safe("bard music", () => BardMusic.Patch(_harmony)); // the game's music turned down near a Bard, and comfort
            Log.LogInfo($"{PluginName} {PluginVersion} loaded");
        }

        /// <summary>
        /// The settlement-wide work done every frame, in the village clock. The fixed ones run every frame in
        /// this order; the deferrable ones may wait a frame or a few when the frame's share is used up (see VillageClock).
        /// </summary>
        private static void Safe(string what, Action patch)
        {
            try { patch(); }
            catch (Exception e) { Log.LogError($"Villagers: the {what} patch failed and is left out: {e}"); }
        }

        private static void AddClockTasks()
        {
            VillageClock.Add("settlement pieces", Settlement.TickAll); // changed settlements list their pieces again here
            VillageClock.Add("settlement maps", MapTick);              // settlement maps are built a little each frame
            VillageClock.Add("stairs and ladders", LinksTick);         // stairs and ladders in the walking map
            VillageClock.Add("dungeon ways", DungeonWays.Tick);         // footsteps inside dungeons, to find the way there
            VillageClock.Add("dungeon floors", DungeonFloor.Tick);     // followers in a dungeon's entrance go on to its main floor
            VillageClock.Add("way graph", WayGraph.Tick, true);       // doors, stairs, ladders and the ways between them
            VillageClock.Add("keep-loaded areas", KeepLoadedTick);     // settlements keep running while nobody is near
            VillageClock.Add("expeditions", ExpeditionTick);           // miners' expeditions to work camps
            VillageClock.Add("tames", TamePass.Tick, true);            // villagers walk through tames
            VillageClock.Add("newcomers", Newcomers.Tick, true);       // strangers moving in
            VillageClock.Add("saga", Saga.Tick, true);                 // raids and bosses for the saga
            VillageClock.Add("emotes", Emotes.Tick, true);
            VillageClock.Add("chatter", Chatter.Tick, true);
            VillageClock.Add("omens", Omens.Tick, true);               // the server shares the raid timer
        }

        private static void MapTick()
        {
            SettlementMap.TickAll();
        }

        private static void LinksTick()
        {
            NavLinks.Tick();
        }

        private static void KeepLoadedTick()
        {
            KeepLoaded.Tick();
        }

        private static void ExpeditionTick()
        {
            Expedition.Tick();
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
            try { QuestBoard.RegisterPiece(); }
            catch (Exception e) { Log.LogError($"Could not create the quest board: {e}"); }
            try { DiningTable.RegisterPiece(); }
            catch (Exception e) { Log.LogError($"Could not create the dining table: {e}"); }
            try { Expedition.RegisterPieces(); }
            catch (Exception e) { Log.LogError($"Could not create the work camp: {e}"); }
            try { Respawner.RegisterSpiritPrefab(); }
            catch (Exception e) { Log.LogError($"Could not create the respawn marker: {e}"); }
        }

        /// <summary>Quitting the game: what villagers learned about swing times since the last save is kept.</summary>
        private void OnApplicationQuit()
        {
            try { SwingTimes.Save(); } catch { }
        }

        private void Update()
        {
            // The server (or the host of a local world) keeps the death records and brings villagers back.
            if (Net.IsServer)
            {
                Respawner.ServerTick();
                Ownership.ServerTick();
                TraderConfig.ServerTick(); // notices edits to the trader file and sends them out
                Looks.ServerTick();
                HiringConfig.ServerTick(); // the same for the hiring file
            }
            Ownership.ClientTick();
            VillageClock.Tick();     // the settlement-wide frame tasks (AddClockTasks)
            UiKit.LayerTick();
            WindowCache.Tick();
            KnownRecipes.Tick();

            Player p = Player.m_localPlayer;
            PlayerHelpUp.Tick(p);
            FightLog.Tick(); // test builds only
            if (p == null) return;
            Travel.Tick(p); // portals and dungeon doors
            Hugin.Tick(); // the raven's tips
            GameUi.Tick();   // the real slot colour, read off your inventory
            FollowerCatchUp.Tick(p); // followers left behind come to you
            HirePending.Tick(p); // hires paid here: noted once taken on, else paid back
            TraderConfig.Tick(); // asks the server for its trader file
            Looks.Tick();
            HiringConfig.Tick(); // and for its hiring file
            Patrol.DrawTick();
            Roster.Tick(p); // the villager list and its map pins
            VillagerFrame.Tick(); // the villager's own window, with the pack grid moved into it
            GearView.Tick(); // what a villager wears and their quick slots, beside their pack
            VillagerSide.Tick(p); // their settings, on the other side of the pack
            VillagerFrame.Layout(); // places the three parts in it
            FollowerHud.Tick(p); // the followers' cards
            BardMusic.Tick(p); // the Bards' music near you
            Faith.PlayerTick(p); // blessed at a gathering
            if (!ChatOrConsole() && !SettlementPanel.IsOpen && !VillagerPanel.IsOpen && !CompanionWheel.IsOpen && !TradeWindow.IsOpen && !QuestWindow.IsOpen && !Menu.IsVisible()
                && VillagerConfig.RosterKey.Value.IsDown()) RosterWindow.Toggle(p);
            // the settlement panel key works while the panel is open (to close it).
            if (!ChatOrConsole() && !CompanionWheel.IsOpen && !TradeWindow.IsOpen && !QuestWindow.IsOpen && !VillagerPanel.IsOpen && VillagerConfig.PanelKey.Value.IsDown())
            {
                // on a Blacksmith, Cook or Brewer, the panel opens on what others ask of them.
                Villager talk = SettlementPanel.IsOpen ? null : Villager.FromHover(p);
                if (talk == null || !SettlementPanel.OpenRequests(talk)) SettlementPanel.Toggle(p);
            }
            // the companion wheel (hold the key, let go over a slice).
            CompanionWheel.KeyTick(p, OtherWindowOpen());
            if (IsTyping()) return;
            Pointing.KeyTick(p, OtherWindowOpen() || CompanionWheel.IsOpen);
            Mimic.Tick(p);

            // the jobs, role, shift, route and bed keys moved into the villager's panel (E on them). Esc stops
            // setting a patrol route (that was the route key again).
            // Esc is now handled before the game's menu sees it (EscCloses).
            if (Pressed(VillagerConfig.RecallKey.Value))
                Villager.RecallAll(p);
            // the console commands as buttons (no key unless you set one).
            if (!ChatOrConsole() && !Menu.IsVisible() && VillagerConfig.ConsolePanelKey.Value.MainKey != KeyCode.None
                && VillagerConfig.ConsolePanelKey.Value.IsDown()) CommandsWindow.Toggle();
        }

        /// <summary>
        /// The key went down with its modifiers held, whatever else is held too. (KeyboardShortcut.IsDown says no while any
        /// other key is down, so a call for help did nothing while you were running.)
        /// </summary>
        private static bool Pressed(BepInEx.Configuration.KeyboardShortcut k)
        {
            if (k.MainKey == KeyCode.None || !UnityInput.Current.GetKeyDown(k.MainKey)) return false;
            foreach (KeyCode m in k.Modifiers) if (!UnityInput.Current.GetKey(m)) return false;
            return true;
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
