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
    [BepInDependency("Azumatt.WardIsLove", BepInDependency.DependencyFlags.SoftDependency)] // its wards ask about a villager's owner
    [BepInDependency("Azumatt.AzuAutoStore", BepInDependency.DependencyFlags.SoftDependency)] // its store key reaches companions' packs
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Patch)]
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
        public const string PluginVersion = "1.11.0";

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
            AddCommand(new ReputationCommand());
            AddCommand(new FamilyCommand());
            AddCommand(new YearCommand());
#if VILLAGERS_TEST
            AddCommand(new FightLogCommand()); // test builds only
            AddCommand(new HelmTestCommand()); // steering a ship with nobody at the rudder
#endif

            _harmony = new Harmony(PluginGUID);
            // each patch class on its own, so one that no longer fits the game can't stop the rest of the start-up (messages,
            // the world reset, damage, and the clock tasks below)
            foreach (Type t in AccessTools.GetTypesFromAssembly(typeof(Plugin).Assembly))
                Safe(t.Name, () => _harmony.CreateClassProcessor(t).Patch());
            Safe("piece watch", () => PieceWatch.Patch(_harmony));
            Safe("whole stacks", () => StackGuard.Patch(_harmony)); // a chest read here keeps stacks bigger than this game knows
            Safe("camp rocks", () => CampRocks.Patch(_harmony)); // half-used deposits at work camps shrink as they load
            Safe("damage", () => DamagePath.Patch(_harmony));  // one patch on a hit for dodging, focus fire, meads, experience, armor
            Safe("combos", () => ChainPatch.Patch(_harmony));  // villagers carry combos on, like a player holding attack
            Safe("crossbows", () => CrossbowPatch.Patch(_harmony)); // villagers load and fire crossbows
            Safe("enemy targets", () => EnemyTargets.Patch(_harmony)); // taunts hold; monsters' targets shared between games
            Safe("focus nudge", () => FocusFire.Patch(_harmony)); // your hit: companions react at once, whoever runs the creature
            Safe("swing times", () => SwingWatch.Patch(_harmony)); // creatures' swing times learned from every swing near a villager
            Safe("arrow aim", () => ArrowAim.Patch(_harmony));     // villagers' arrows go where they aimed
            Safe("arrow watch", () => ProjectileWatch.Patch(_harmony)); // enemies' arrows fired on another game are seen here too
            Safe("epic loot", () => EpicLootEffects.Patch(_harmony)); // Epic Loot's fighting enchantments work on villagers
            Safe("epic loot looks", () => EpicLootShow.Patch(_harmony)); // and they show on villagers
            Safe("missing pieces", () => MissingPieces.Patch(_harmony)); // MissingPieces' drawers take chest labels
            Safe("auto store", () => AutoStore.Patch(_harmony)); // AzuAutoStore's store key reaches companions' packs
            Safe("wards", () => WardIsLove.Patch(_harmony)); // WardIsLove asks about a villager's owner, not the player at this PC
            Safe("fight log", () => FightLog.Patch(_harmony));     // test builds only (VILLAGERS_TEST): counts per fight
#if VILLAGERS_TEST
            Safe("helm test", () => HelmTest.Patch(_harmony));
#endif
            Safe("armor", () => VillagerArmor.Patch(_harmony)); // armor works on villagers
            Safe("leveling", () => Leveling.Patch(_harmony));   // levels drive villagers' skills
            Safe("knock-out", () => KnockOut.Patch(_harmony));
            Safe("players down", () => PlayerDown.Patch(_harmony)); // lying there you can't walk, fight or open your pack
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
            VillageClock.Add("item stack sizes", CllcItems.Tick);      // a dedicated server gets CLLC's stack sizes too
            VillageClock.Add("settlement pieces", Settlement.TickAll); // changed settlements list their pieces again here
            VillageClock.Add("settlement maps", MapTick);              // settlement maps are built a little each frame
            VillageClock.Add("stairs and ladders", LinksTick);         // stairs and ladders in the walking map
            VillageClock.Add("dungeon ways", DungeonWays.Tick);         // footsteps inside dungeons, to find the way there
            VillageClock.Add("dungeon floors", DungeonFloor.Tick);     // followers in a dungeon's entrance go on to its main floor
            VillageClock.Add("way graph", WayGraph.Tick, true);       // doors, stairs, ladders and the ways between them
            VillageClock.Add("keep-loaded areas", KeepLoadedTick);     // settlements keep running while nobody is near
            VillageClock.Add("nights slept through", NightSleep.Tick); // the players sleep: so do the villagers
            VillageClock.Add("expeditions", ExpeditionTick);           // miners' expeditions to work camps
            VillageClock.Add("tames", TamePass.Tick, true);            // villagers walk through tames
            VillageClock.Add("beds kept", Kept.Tick);                  // whose beds and chests are whose, also of those away
            VillageClock.Add("newcomers", Newcomers.Tick, true);       // strangers moving in
            VillageClock.Add("saga", Saga.Tick, true);                 // raids and bosses for the saga
            VillageClock.Add("reputation", Reputation.Tick, true);     // and for the settlements' reputation, with that on
            VillageClock.Add("families", Families.Tick, true);         // the server's family book; asking for it elsewhere
            VillageClock.Add("family homes", FamilyHome.Tick, true);   // beds and meals for children, on each stone's game
            VillageClock.Add("winter", Winter.Tick, true);             // firewood, warm houses, who falls ill, with that on
            VillageClock.Add("spring tax", Tax.Tick, true);            // the bill, the Steward, what's still owed
            VillageClock.Add("tax collectors", Collector.Tick, true);  // they wait by the stone, and go once it's paid
            VillageClock.Add("emotes", Emotes.Tick, true);
            VillageClock.Add("shared rest", SharedRest.Tick, true);   // companions leave a settlement as rested as you
            VillageClock.Add("approach", Approach.Tick);               // they stop for a player who walks up to them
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
            try { DiningTable.RegisterPieces(); }
            catch (Exception e) { Log.LogError($"Could not create the dining tables: {e}"); }
            try { CompostItem.Register(); }
            catch (Exception e) { Log.LogError($"Could not create the compost: {e}"); }
            try { CompostBin.RegisterPiece(); }
            catch (Exception e) { Log.LogError($"Could not create the compost bin: {e}"); }
            try { Expedition.RegisterPieces(); }
            catch (Exception e) { Log.LogError($"Could not create the work camp: {e}"); }
            try { EirStaffs.Register(); }
            catch (Exception e) { Log.LogError($"Could not create the healing staffs: {e}"); }
            try { HomeFoods.Register(); }
            catch (Exception e) { Log.LogError($"Could not create the home dishes and beers: {e}"); }
            try { Respawner.RegisterSpiritPrefab(); }
            catch (Exception e) { Log.LogError($"Could not create the respawn marker: {e}"); }
            try { Families.RegisterPrefab(); }
            catch (Exception e) { Log.LogError($"Could not create the family book: {e}"); }
        }

        /// <summary>Quitting the game: what villagers learned about swing times since the last save is kept.</summary>
        private void OnApplicationQuit()
        {
            try { SwingTimes.Save(); } catch { }
        }

        /// <summary>
        /// One of the steps below. One that throws is logged once and left out for that frame; the rest go on. (An error in one
        /// used to stop every step after it, every frame: on a server, the settlements too.) The steps are lambdas that keep
        /// nothing, so they cost no memory each frame.
        /// </summary>
        private static void Step(string what, Action run)
        {
            try { run(); }
            catch (Exception e) { StepFailed(what, e); }
        }

        private static void Step(string what, Player p, Action<Player> run)
        {
            try { run(p); }
            catch (Exception e) { StepFailed(what, e); }
        }

        private static void StepFailed(string what, Exception e) =>
            VLog.Once("step-" + what, $"Villagers: {what} failed this frame (logged once, the rest goes on): {e}");

        private void Update()
        {
            // The server (or the host of a local world) keeps the death records and brings villagers back.
            if (Net.IsServer)
            {
                Step("bringing back the fallen", () => Respawner.ServerTick());
                Step("deciding who runs whom", () => Ownership.ServerTick());
                Step("the trader file", () => TraderConfig.ServerTick()); // notices edits to the trader file and sends them out
                Step("the looks file", () => Looks.ServerTick());
                Step("the hiring file", () => HiringConfig.ServerTick()); // the same for the hiring file
            }
            Step("telling the server this PC is willing", () => Ownership.ClientTick());
            Step("the wanderers' spawns", () => VillagerPrefab.SpawnTick()); // the server's settings, once they're here
            Step("the village clock", () => VillageClock.Tick());     // the settlement-wide frame tasks (AddClockTasks)
            Step("window layers", () => UiKit.LayerTick());
            Step("window prebuild", () => WindowCache.Tick());
            Step("known recipes", () => KnownRecipes.Tick());

            Player p = Player.m_localPlayer;
            Step("help up", p, q => PlayerHelpUp.Tick(q));
            Step("players down", p, q => PlayerDown.Tick(q)); // on a server too: it runs creatures, who leave them alone
            Step("the fight log", () => FightLog.Tick()); // test builds only
#if VILLAGERS_TEST
            Step("the helm test", () => HelmTest.Tick());
#endif
            if (p == null) return;
            Step("orders to the helm", p, q => ShipCourse.Tick(q));
            Step("sailing to a pin", p, q => SeaTrip.Tick(q));
            Step("portals and dungeon doors", p, q => Travel.Tick(q));
            Step("the raven's tips", () => Hugin.Tick());
            Step("slot colours", () => GameUi.Tick());   // the real slot colour, read off your inventory
            Step("follower catch-up", p, q => FollowerCatchUp.Tick(q)); // followers left behind come to you
            Step("companions left behind", p, q => LeftBehind.Tick(q)); // a message and a pin
            Step("hires", p, q => HirePending.Tick(q)); // hires paid here: noted once taken on, else paid back
            Step("asking for the trader file", () => TraderConfig.Tick()); // asks the server for its trader file
            Step("asking for the looks file", () => Looks.Tick());
            Step("asking for the hiring file", () => HiringConfig.Tick()); // and for its hiring file
            Step("beams over the fallen", () => DownBeacon.Tick());
            Step("patrol lines", () => Patrol.DrawTick());
            Step("the villager list", p, q => Roster.Tick(q)); // the villager list and its map pins
            Step("your settlements' tiers", p, q => YourTiers.Tick(q)); // which jobs villagers will take
            Step("the villager's window", () => VillagerFrame.Tick()); // the villager's own window, with the pack grid moved into it
            Step("worn gear", () => GearView.Tick()); // what they wear, what they use first, under it
            Step("the villager's settings", p, q => VillagerSide.Tick(q)); // their own window, beside it
            Step("the tabs on your pack", p, q => PackTabs.Tick(q)); // your companions, the settlement
            Step("the villager's window's layout", () => VillagerFrame.Layout()); // places the parts in it
            Step("stacking into packs", p, q => PackStacking.Tick(q)); // packs another game had to hand over first
            Step("the followers' cards", p, q => FollowerHud.Tick(q));
            Step("the Bards' music", p, q => BardMusic.Tick(q)); // the Bards' music near you
            Step("blessings", p, q => Faith.PlayerTick(q)); // blessed at a gathering
            Step("courting", p, q => FamilyHome.PlayerTick()); // time spent near the one you love
            if (PlayerDown.Me)
            {
                // on the ground: you can only call your followers to you
                if (!ChatOrConsole() && !Menu.IsVisible()) Step("the call key", p, q => { if (Pressed(VillagerConfig.RecallKey.Value)) Villager.RecallAll(q); });
                return;
            }
            Step("the window keys", p, q => WindowKeys(q));
            // the companion wheel (hold the key, let go over a slice).
            Step("the companion wheel", p, q => CompanionWheel.KeyTick(q, OtherWindowOpen()));
            if (IsTyping()) return;
            Step("pointing", p, q => Pointing.KeyTick(q, OtherWindowOpen() || CompanionWheel.IsOpen));
            Step("mimic", p, q => Mimic.Tick(q));

            // the jobs, role, shift, route and bed keys moved into the villager's panel (E on them). Esc stops
            // setting a patrol route (that was the route key again).
            // Esc is now handled before the game's menu sees it (EscCloses).
            Step("the call key", p, q => { if (Pressed(VillagerConfig.RecallKey.Value)) Villager.RecallAll(q); });
            Step("the party key", p, q => { if (Pressed(VillagerConfig.FormPartyKey.Value)) Party.Key(q); });
        }

        /// <summary>The keys of the companions window and the settlement's.</summary>
        private static void WindowKeys(Player p)
        {
            if (ChatOrConsole() || CompanionWheel.IsOpen) return;
            // each key closes its own window again
            if (!OpenWindows.AnyBut<CompanionsWindow>() && (CompanionsWindow.IsOpen || !Menu.IsVisible()) && VillagerConfig.RosterKey.Value.IsDown()) CompanionsWindow.Toggle(p);
            if (!OpenWindows.AnyBut<SettlementPanel>() && (SettlementPanel.IsOpen || !Menu.IsVisible()) && VillagerConfig.PanelKey.Value.IsDown())
            {
                // on a Blacksmith, Cook or Brewer, the panel opens on what others ask of them.
                Villager talk = SettlementPanel.IsOpen ? null : Villager.FromHover(p);
                if (talk == null || !SettlementPanel.OpenRequests(talk)) SettlementPanel.Toggle(p);
            }
        }

        /// <summary>
        /// The key went down with its modifiers held, whatever else is held too. (KeyboardShortcut.IsDown says no while any
        /// other key is down, so a call for help did nothing while you were running.)
        /// </summary>
        internal static bool Pressed(BepInEx.Configuration.KeyboardShortcut k)
        {
            if (k.MainKey == KeyCode.None || !UnityInput.Current.GetKeyDown(k.MainKey)) return false;
            foreach (KeyCode m in k.Modifiers) if (!UnityInput.Current.GetKey(m)) return false;
            return true;
        }

        /// <summary>The console or the chat has the keys. (Not the game's text box: Jötunn says that's open while a window of ours is.)</summary>
        internal static bool ChatOpen() => global::Console.IsVisible() || (Chat.instance != null && Chat.instance.HasFocus());

        /// <summary>
        /// Someone is typing: in the console, the chat, the name of a map pin, a text box or a field of ours. (Not
        /// TextInput.IsVisible, which says yes while a window of ours is open: its own key never closed it again.)
        /// </summary>
        internal static bool ChatOrConsole()
        {
            return KitWindows.IsTyping || ChatOpen() || Minimap.InTextInput() || EscCloses.TextBoxUp();
        }

        private static bool OtherWindowOpen()
        {
            return OpenWindows.AnyBut<CompanionWheel>() || ChatOrConsole() || Menu.IsVisible() || InventoryGui.IsVisible()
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
            return OpenWindows.Any || CompanionWheel.IsOpen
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
