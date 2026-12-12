# Feature plan

## Version 3 (0.39.0): all 10 phases of the new design, with the new look, a trade window, travel, roads and the rest of the combat list

0.3.1: took the seven build fixes from the 0.2.1 build that compiled (repo cts17/valheim-villager-mod).

- 0.3.2: dynamic runner. The server picks: willing PC within ClaimRange (40 m) takes over, keeps it to KeepRange (64 m), MinHoldSeconds 10,
  else the server if it can (ServerRunsVillagers Auto/On/Off), else the game's rule. Per-PC RunVillagersOnThisPC. Pause 5 min after 6 hand-offs a minute.
  Pack goes with the villager unless open; freed if its opener leaves.
- Requests from the PC: hire, mode, job, trade, and call followers (routed message; the server also moves unloaded followers).
- Messages from the server back to the owner (fallen, back, came to you).
- Pack as its own object (VLG_VillagerPack), linked both ways, follows the villager, handed to the opener only while open, taken back on close.
  Wanderers keep the built-in pack until hired; 0.2.1 villagers move their things over on first load.
- Death record and respawn on the server (spirit marker object), with 0.2.1 character-file records moved over.
- villager_debug: this PC willing, runner and why, runner changes, pack state.

- 0.4.0 (phase 2, written before phase 1 was tested): brain with layers (safety, combat, orders, needs, work, idle), thinks 2/s or every 2 s far
  from players; one mover with path budget (2 searches a frame, 3 s reuse), fire avoidance (torches excluded), stuck check (jump, sidestep, step back),
  doors opened and closed behind, teleport after 20 s only with no player within 40 m. Fire's Companions source wasn't reachable, so own code from its idea.
- 0.5.0 (phase 3): settlement registry, claims (60 s, saved per villager, work across PCs), search budget (2 a frame), shared 10 s tree and rock scan,
  40 s give-up, idle reasons, building signs (7 roles, reach 6/10/15 m, roof check, nearest-sign rule), chests and stations follow signs,
  up to three jobs with shortage-first choice against stock targets (config or Storehouse sign).
  Left for later: settlement pushing a job to the front, a reach ring on signs, Guardhouse beds, a Blacksmith job.

- 0.6.0 (phase 4): own bed and chest per worker in a House (guards prefer the Guardhouse), player-claimed beds skipped, Move to (K then E on a bed),
  bed, chest and sign hovers, own chest left out of settlement storage, tidy-up at bedtime; routine layer (dusk 0.70 to the Tavern chairs,
  bed 0.76 plus up to 0.02 each, wake 0.25, only real hunger gets them up at night, outdoor jobs shelter in heavy rain);
  stamina (base 50 plus food, run 8/s, swing 6, regen 6/s), rested 10 min after 30 s in bed, meads by need read from each mead.
  Left for later: lying in bed and sitting on chairs, eitr meads, the raid alarm (phase 6).

- 0.7.0 (phase 5): crafting for any worker at a station in its building (fetch ingredients, 3 s, quality 1), cook keeps cauldron meals stocked
  (Tavern sign list or CauldronMeals), Blacksmith job (stoker work, repairs other villagers' gear, sign orders, better tools and armor as gifts),
  trader sales book (no own goods, daily limit, item of the week, +10 % a purchase up to +50 %), valuables and trophies bought, Storehouse
  surplus sold to other players with coins to the treasury, trader seat on a Market chair.
  Left for later: gifts across PCs, Blacksmith respecting Storehouse targets.

- 0.7.1 (fixes after the first play of 0.7.0): gatherers fill their pack before storing, villagers lie in bed and sit on Tavern chairs
  and the trader's seat, a House sign alone no longer switches off every other chest, winded until 75 % stamina, ZInput for the Shift check.

- 0.8.0 (phase 6): own combat code past the game's AI within 60 m of a player: shared enemy list (2/s, whom each is after), at most 2 decisions
  a frame, decisions every 0.5 to 1.5 s or at once on a hit, target death or low health, swing bursts of 1 to 3, block after 0.1 to 0.35 s with
  about 15 % misses (parry when timed), hold back on low stamina, back off under 25 % health. Roles by gear (U): Melee, Tank (shield, pulls
  attention), Archer (bow or crossbow and ammo, 12 m), Mage (elemental staff, eitr from food), Healer (healing meads given out, support staff).
  Focus fire (10 s), knocked out instead of killed (90 s, helped up by a friend or E, monsters ignore them), formations (column, wedge, ring),
  raid alarm (game raid nearby or 4+ enemies, 30 s; workers hide, guards go to the trouble), guard patrol routes through up to 12 lights
  (L, E on lights, E on guard; curve, pause, loop or there and back, guards spread out, missing points skipped, fuel top-up, drawn with the hammer),
  day and night shifts (Shift+L).
  Left for later (done: the menu in 0.11.0 as the wheel, the rest in 0.17.0): dodging, healing villagers run on other games, tank pulls on enemies run elsewhere, a menu for roles and formations.

- 0.9.0 (phase 7): catch-up while away (banner notes the time every 10 s; on loading after 0.25 day or more, up to 3 days of set output per
  worker per day into the chests with room, inputs used for jobs that need them, fires refuelled by stokers, 2 meals a day eaten, strays brought
  home, summary message and hover). Distance slowdown and idle reasons were already in (phases 2 and 3); far villagers also fight with the game's AI.
  Left for later: catch-up on games that don't hold the banner, crops growing while away, trade while away.

- 0.10.0 (phase 8): the settlement panel (E on the banner or Y inside): Overview with alarms, problems, sound or clear the alarm and call
  everyone; Villagers with a row and buttons each (jobs, role, call, work or stop, bed, shift and route for guards); Stock against targets with
  editing of the Storehouse, Tavern and Blacksmith lists; Buildings. Left for later: unloaded villagers, scrolling, icons.

- 0.11.0 (phase 9): the companion wheel (hold T): follow, wait, work here, gather, attack my target (30 s, 40 m), hold back, call back,
  formation (auto, wedge, column, ring, spread out), and for the villager you look at: mode, role, pack, healing mead, help up, stop attacking;
  health, stamina and eitr under it. Left for later: drawn pie slices, orders to followers left far behind.

- 0.12.0 (phase 10, the design's route memory): each settlement remembers routes walked well (12 m+, inside it, both ways round, up to 40),
  reuses them with no path search, checks them for a clear line first (doors excepted) and drops them when blocked or stuck on; trouble spots
  (stuck 5+ times in a 4 m square) listed in the panel; kept on the banner; villager_routes. Left for later (done in 0.16.0): routes between settlements,
  steering around trouble spots.

All 10 phases are written. 0.12.0 built and ran; the panel and wheel worked but looked rough.
- 0.13.0 (the new look, Cody approved the plan): the settlement panel and companion wheel redrawn in Valheim's own style (game sprites,
  tabs, colours, larger text, count tiles, scrolling lists with health and food bars, item icons, a round wheel that lights the pointed
  slice). Behaviour unchanged. Not compiled yet; 0.12.0 is the copy to go back to.
- 0.14.0 (Cody asked for a trade window like Haldor's, 2026-12-11): `UI/TradeWindow.cs` with Buy and Sell side by side in the 0.13.0 look;
  using an item on the trader opens it with that item first under Sell. Nothing sold from an age not reached: `TraderItemAges` gives each item its boss,
  checked with the TraderStock line's own boss and on the Storehouse surplus. Default stock ages fixed (seeds, bronze) and silver ore added at Bonemass.
  Item of the week now from the newest age reached, at a quarter off (was: the next age, double price). `TraderWindow = false` keeps the old way.
- 0.15.0 (Cody asked to start with portals, 2026-12-11): followers within 25 m come through portals and dungeon doors (your game notes them as the
  teleport starts and asks whoever runs each one to move it when you arrive; the server moves unloaded ones). Portal item rules kept: a follower
  carrying ore waits behind and you're told which item. Followers board your ship within 12 m and ride in its seats or on deck spots, pinned while
  it sails, off again beside you on land; a villager told to wait aboard stays on the ship. `[19 - Travel]`. Left for later: fighting from a ship.
- 0.16.0 (Cody asked for routes next, 2026-12-11): phase 10's two later items. Roads: a good walk from one settlement to another is kept as a
  road (up to 64 corners, 20 per settlement), used both ways, joined within 25 m, with a path search for the last stretch. Steering: a fresh
  path through a trouble spot gets a corner 4 to 6 m beside it when there's a clear way round. Left for later: walks to places outside settlements.
- 0.17.0 (Cody asked for the combat later list, 2026-12-11): rolls (DodgeChance 0.3, 15 stamina, to an open side, swings that can be dodged miss
  mid-roll; tanks never roll); healers help you and your villagers whichever game runs them (mead by name, no second mead until it wears off);
  tanks pull enemies run on other games through a routed request to that game. The roles and formations menu was already the wheel (0.11.0).
- 0.17.1 (Cody's build, from GitHub): three build fixes, chests open on another PC, the who-runs-it reason kept on the server, a clean slate on leaving a world.
- 0.17.2 (Cody's first play of 0.17.1, 2026-12-12: three villagers in bronze one-shot by Eikthyr): the game only applies armor to players,
  so villagers' armor did nothing. Their armor now applies as a player's does and wears down, and the monster-only sneak-attack and
  staggered double damage no longer land on them. `[13 - Combat]` ArmorWorks, PlayerDamageRules.
- 0.18.0 (Cody asked for traders like Vikings for Hire, 2026-12-12): each trader sells one biome's list (set by the owner with
  Change biome in the trade window; starts on the biome they stand in; Ocean and Mixed too). Biomes open with their boss; item ages
  still apply. Stock, buys, ages and the trader settings moved to `BepInEx/config/villagers.traders.yaml` (own small reader, no
  library), re-read every 3 s, the server's copy sent to players. TraderStock, TraderBuys, TraderItemAges and 15 trader settings left the .cfg.
- 0.19.0 (Cody asked for hunting and fishing, 2026-12-12): Hunter (bow from 20 m or melee, HuntTargets within 80 m, loot by the body,
  tamed animals skipped) and Fisher (shore spot within 60 m found 16 directions at a time, rod plus biome bait from FishTable,
  45 s casts at 60%, rolled because a villager can't reel). Both on J/H/Shift+H, AnyMeat/AnyFish targets, catch-up 4 meat and 3 fish a day.
- 0.20.0 (Cody asked for levels 1 to 20, each worth 5 skill levels, 2026-12-12): Character.GetSkillFactor / GetRandomSkillFactor /
  GetSkillLevel answer from the level for villagers (player-style rolls, so low levels hit weaker than the old creature rolls; Levels
  and LevelsInWork switch it off). Experience: 1 a hit landed (sent to the runner if the hit lands elsewhere) and 1 a unit of work;
  50 x L per level. Shown in hover, panel, wheel, villager_debug; kept through respawn; villager_level for admins.

- 0.21.0 (Cody picked these from the list, 2026-12-12): the villager list (O, or the panel) and map pins for every hired villager
  and every fallen one, from the server's own villager and spirit scans (VLG_RosterAsk / VLG_RosterList every 10 s); pins not saved.

- **0.22.0 (animal keeper):** new job Keeper (JobType 12). Feeds hungry tamed animals in the settlement with a food from their own
  consume list that the chests hold most of, by putting it down at their feet (the game then handles eating, taming and breeding);
  collects eggs (KeeperCollect) but leaves them to hatch below KeeperHatch's herd size; stores in Farm/Storehouse. Food it puts down is
  skipped by other villagers' pickups for 60 s. As an extra job, its shortage is the share of hungry animals. No catch-up.

- **0.23.0 (wanderers in every biome):** new villagers.hiring.yaml (HiringConfig, same pattern as the trader file: defaults written,
  re-read every 3 s, server copy sent to players). Per biome: spawn, levels, weapons (one), armor (armor_chance each), extras, food.
  The Jötunn spawn mask comes from the file at start; a new wanderer stores its biome tier (vlg_biome) and starts at that biome's
  levels (1-3, +3 per biome, capped at 20) with its gear. The old SpawnBiomes and Starter* settings are unused.

- **0.24.0 (hire costs and errands):** cost per biome in the hiring file (500 x (tier+1)); food hiring off by default
  (settings: hire_with_food). Each wanderer stores one errand (vlg_quest) from its biome's quest lines: fetch (use the item on
  them; deliveries on the ZDO, anyone's count) or slay (Shift+E records the player's kill count; kills counted in the player's
  m_customData via a Character.OnDeath prefix that routes VLG_Kill to the killer's game). Done = quest_discount off (50%).
  Errand ideas from Vikings for Hire's errands (no code taken).

- **0.25.0 (markers, signs, brewer):** AreaMarker kinds Fishing, Hunting, Mining (radius 15/40/20; may stand within FishRange,
  HuntRange, or settlement radius + MineMarkerReach). With any marker of its kind a job keeps inside: miner searches inside the
  markers (and picks up drops there), hunter's prey must be inside, fisher looks for shore spots around each marker. RoleSign roles
  Smelter (7) and Brewery (8); stoker feeds only Smelter-building smelters once one exists. New BrewerJob (JobType 13): tap ready
  fermenters, fill empty ones with the base whose mead is lowest, craft a base at a cauldron when none in the chests.

- **0.26.0 (game rules, from the Offline Companions Reborn review):** GameRules.cs: Attack.Start postfix drains a villager's weapon
  by m_useDurabilityDrain, Humanoid.BlockAttack postfix drains the blocker (armour wear was already in VillagerArmor, now behind
  GearWears too); a scope counter around RPC_Damage/BlockAttack/DoMeleeAttack/Projectile.OnHit for villagers disables CamShaker in
  EffectList.Create results; UndoWorldModifiers resets scale (every frame, all games) and speeds (Start) from the prefab. Villager.
  TrackFall: player fall rule over 4 m on the owner, reset on a >30 m frame jump, water, knock-out or pose. ChestUtil.OpenElsewhere
  reads ZDOVars.s_inUse as well as vlg_inuse (still written for older versions).

- **0.27.0 (speed and tooling, no behaviour change):** 52 ZDO key consts became `static readonly int` hashes (keys used
  only as ZDO Get/Set arguments; ZdoLinks caches its _u/_i hashes per name). DamagePath replaces the RPC_Damage prefixes of
  DamageWatch, FocusFire, DodgeGuard, VillagerArmor, Leveling and GameRules (order: notes, dodge, armor + quiet; finalizer ends both).
  Formation calls Heightmap.IsCleared directly; Players.AnyWithin is a loop; GathererJob caches exclusion per prefab hash;
  CombatDriver.Closest replaces the LINQ picks; NonAlloc buffers in Scan.Around, Ships, RouteMemory.ClearPast, Doors; all 67
  VLog.Job calls guarded by VLog.On; linearVelocity, FindObjectsByType. ConfigTidy drops dead orphaned settings (logged) and has a
  Moves table for renames. Environment.props import and DeployToProfile target in the csproj. KnockOut.Finish keeps reflection for
  ApplyDamage (once per death). Open: perf timer, LINQ in rarer paths, test HC (doors) and HD (pack load).

- **0.28.0 (Blacksmith upgrades):** CraftUtil takes a quality (StationLevel = max(1, minStationLevel) + q - 1, GetAmount(q),
  StationForQuality); CraftPlan has Quality and Worked (work at the station without consuming or making). BlacksmithJob.PlanUpgrade
  (after orders and gifts): equipped items and tools of workers this game runs, below m_maxQuality, known recipe, affordable, a
  station of the level; worn first, lowest quality, cheapest. Fit: walks to the villager, consumes, quality+1, full durability,
  Pack.Changed(); on failure the materials are stored (m_leftover). KnownRecipes publishes m_knownRecipes to the player ZDO
  ("vlg_known", every 30 s when the count changes) and reads players / peers' character ZDOs; gifts use it too. Config
  BlacksmithUpgrades, OnlyKnownRecipes. Idea from VillagePlebs (MIT). Open: upgrading villagers another game runs (needs an RPC).

- **0.29.0 (villager requests):** Requests.cs: requests on the requester ZDO ("vlg_req", lines kind|what|why|since|urgency),
  posted by the owner game every 20 s from SlowTick (Gear: tool:axe/pickaxe, armor:slot, upgrade:prefab; Food; Mead: heal or an
  element from LastElement). Ranked = pins on the banner ZDO ("vlg_req_pins", keys user:id/kind) first, then urgency + minutes
  waited (cap 60). VillagerJob.HandleRequests carries a matching item from pack or chest (Blacksmith 1, Cook 3, Brewer 2);
  Requests.Give hands over directly or via the new VLG_Give RPC (ZPackage) for villagers another game runs; Blacksmith gifts use
  it too. BlacksmithJob.PlanRequested (after sign orders, skips the gift wait) makes tools/armor or upgrades; BrewerJob biases
  BestBase and PlanBase to requested meads. SettlementPanel tab 5 "Requests": filter, rows with Top/Up/Down/Unpin, worker talk
  line; OpenRequests from the panel key on a Blacksmith/Cook/Brewer. Hover shows "Wants ..." and the talk key. Config
  VillagerRequests. Idea from VillagePlebs (MIT). Open: the cook doesn't cook for a specific request; "on it" is per game.

- **0.30.0 (follower stances and catching up):** Combat/Stances.cs: stance on the villager ZDO ("vlg_stance", 0 Normal,
  1 Aggressive, 2 Defensive, 3 Passive), set through Orders.Set/VLG_SetOrder (Orders.Settable); the old "vlg_holdback" = 1 reads
  as Defensive and is cleared when a stance is set; Orders.HoldBack now means Defensive. Applies in Follow and Wait.
  CombatDriver.Decide: Aggressive uses max(range, AggressiveEngageRange); Defensive as hold back; Passive skips focus fire and
  the "after you / a friend / nearest" picks and turns "after me" into Retreat (m_keepOut, own status line). Leash in Follow
  mode: a pick further than FollowerLeash from the owner (x1.25 Aggressive) is dropped unless ordered or within CorneredRange.
  Wheel: Stance > page (group and one villager) replaces the Hold back slice; status rows show the stance; hover "Stance:".
  Move/FollowerCatchUp.cs: the leader's game sends VLG_CatchUp every 3 s when on firm ground (not ship, water, air,
  teleporting); runners move Follow-mode villagers that are CatchUpDistance..CatchUpMaxDistance away for 4 s+ (gaps reset
  the clock); the server does unloaded ones through MoveUnloadedFollower. Ideas from Innangard (no license; ideas only).

- **0.31.0 (gear view and quick slots):** UI/GearView.cs: while InventoryGui's current container (reflection,
  m_currentContainer) is a VillagerPack, a wood panel is parented to InventoryGui.m_container (right or left edge, offsets in
  config). 8 gear cells from the pack's m_equipped items by item type (Helmet, Chest, Legs, Back=Shoulder, Utility, Ammo,
  Right, Left; bow, shield, left-hand weapon and torch on the left), armor total (as VillagerArmor), health, role, stance,
  weapon damage; hover hint. QuickSlots.cs: villager ZDO "vlg_quick" (prefabs split by ';', up to 8), set by VLG_SetQuick
  on the runner; a quick cell takes InventoryGui.m_dragItem on left click (then SetupDragItem(null, null, 1)), right click
  clears. VillagerFood prefers quick-slot foods and (as a tie-break, score*2+1) meads. Requests: "item:Prefab" for a
  quick-slot food (Cook) or mead (Brewer) the pack has none of; it replaces the general food/mead request.
  Compat/AzuEpi.cs: AzuEPI.API by reflection only (no license; nothing copied): IsLoaded, GetQuickSlots().SlotNames.Count
  sets the quick slot count when VillagerQuickSlots = 0. Open: gear cells are view-only (no manual equip or lock).

- **0.32.0 (gear that shows, tombstone reclaim):** GearLooks.cs: every 5 s on the runner (pack ready, not dirty) compare
  VisEquipment's item name fields with the ZDO's LeftItem..RightBackItem hashes; on a mismatch or right after taking the
  villager over, set the fields to a sentinel and call Humanoid.SetupVisEquipment so every slot is written again (VisEquipment
  only writes names it believes changed). Move/TombReclaim.cs: villager id vlg_uid (kept through death in the DeathRecord,
  copied to the pack), tombstones tagged vlg_tombuid; the record carries HasTomb and TombPos, ApplyRecord sets vlg_tomb and
  vlg_tombpos. TombLayer (after HelpLayer): follower when the tomb is within ReclaimFollowRange of the owner, worker when
  within ReclaimHomeRange of home and not sleep time; finds the TombStone by tag (or owner + name for old ones), claims it,
  moves what fits into the pack, re-equips, tells the owner. No tomb after 5 s at the spot: emptied. 120 s trip: retry in 5 min.
  FollowerCatchUp skips villagers on the tombstone layer.

- **0.33.0 (villager panel):** UI/VillagerPanel.cs, opened with VillagerPanelKey (N) on one of your villagers (Villager.FromHover),
  closes on the key, at 40 m, on death or the game menu; refreshes every 1 s. Three columns: jobs (RequestJob,
  RequestExtraJobTo through JobScheduler.Extras), orders (RequestMode, Orders.Set stance, RequestNextRole); gear rows per
  GearLocks slot (vlg_lock0..6, VLG_SetLock; EquipBest ends with GearLocks.Apply, CombatDriver's EquipForRole/EquipForFight
  use GearLocks.ApplyWeapon first, job tools win while working, no shield with a two-hander); food (VillagerFood.Current),
  pay (Wages: hire price/what/day noted by VLG_Hired after TryHireWithCoins/TryHireWithFood; DailyWage each game day for
  workers with a home, taken from settlement chests Market first, owed capped at 5 days per gap, strike at WageStrikeDays),
  work done (WorkLog: vlg_worklog "key=count;" with s:/c:/e: items and #kill #repair #fixed #coins #worksec, flushed every 10 s,
  60 keys max; kills from a Character.OnDeath prefix). Carry.cs packs the log, locks, quick slots, stance and pay into
  DeathRecord field 15 so they survive death (pay day left out so wages don't run while dead).

- **0.34.0 (smoother melee, ideas from Offline Companions Reborn, MIT):** CombatDriver is partial; Combat/CombatMelee.cs.
  ChainPatch: postfix on Humanoid.HaveQueuedChain returns Attack.CanStartChainAttack for a villager mid-combo (WantsChain),
  so TrySwing can StartAttack at the chain point. Combos start on Opening() (no swing at it, target staggered, or the watched
  swing landed: OnHit -> NoteLanded), size = weapon chain levels capped by ComboHits, one short 1 in 5, trimmed to keep half
  the stamina reserve. UpdateBlock: one roll per enemy swing (dodge / step / block, parry roll from ParryChance..Max by level;
  a plain block sets m_blockTimer 0.3, a parry keeps it 0); no guard mid-combo; guard down once the swing landed; torch =
  step instead. StartStep: back/back-aside/aside over SafeStep, facing the enemy via SetMoveDir. Spacing one on one with an
  enemy run here (EnemyReadyIn from m_lastAttackTime + m_aiAttackInterval and m_minAttackInterval). Recovering below
  StaminaReserve; punish staggers; finish when HitsToKill (measured per-hit damage) fits. AfterCombo steps back out.

- **0.35.0 (groups and flanking, ideas from Offline Companions Reborn, MIT):** Combat/CombatGroups.cs. GroupTick: GroupSize+
  attackers within reach + 1.5 m from sides > 100 deg apart -> MoveFacing the best of 8 SafeStep directions (furthest from the
  nearest attacker, attackers' directions adding up, a little toward the owner), re-picked every 0.3 s, 2.5 s max then 6 s
  off (4 s off after success). FlankTick: target busy with someone else, nothing else on us, not a tank: Steer round by its
  side (< 70 deg) then to its back at reach - 0.3, until > 110 deg behind; 4 s max, no safe way = 6 s off. Spacing keeps
  m_dipping until dipUntil or the enemy swings.

- **0.36.0 (smarter targets and safe moves, ideas from Offline Companions Reborn, MIT):** Combat/CombatReach.cs.
  Decide filters `near` with Engageable: not skipped, and within 3 m or seen (Linecast eye -> centre vs Mover.SolidMask,
  cached 0.4 s, seen counts 4 s); the last attacker (5 s) and the ordered target always pass. Melee: target swimming while
  we aren't, or no 0.75 m closer in 6 s -> CantReach: bow in pack = m_shootFrom (EquipRanged, stand, shoot if ClearShot and
  < 40 m); else skip 15 s (ordered target never skipped). Mover.NoNewDoors set by Steer for a fight on a target that wasn't
  ordered. SafeStep checks ground halfway and at the end: no drop, not 1 m under sea level, not FireZones. Retreat uses
  SafeAway (best of 8 directions leading away), else stands and guards. Config FightOnlyWhatTheySee.

- **0.37.0 (archers draw like players, ideas from Offline Companions Reborn, MIT):** Combat/CombatBow.cs. BowTick:
  Attack.StartDraw, then BowMaintain every frame adds dt (x bow time / skill-shortened time) to Humanoid.m_attackDrawTime
  (FieldRef by name), sets the draw anim bool and drawpercent, drains m_drawStaminaDrain from villager stamina (half at full
  draw). Release at ReleaseAt (full at >= BowFullDrawRange; close: draw for spread to fit the target's radius; rushing or low
  stamina: BowMinDraw) when facing within 15 deg and ClearBowLine (eye and bow hand) -> StartAttack, then reset the timer.
  TooTiredToDraw waits for 50 % stamina. AimPoint leads by target velocity x flight time plus a small drop. ClearShotSpot:
  2.5/4.5/6 m to either side over SafeStep with a clear line, kept 2 s. Config BowDraw, BowMinDraw, BowFullDrawRange, BowLead.

- **0.38.0 (break off and indoor fights, ideas from Offline Companions Reborn, MIT):** Orders.Cmd.BreakOff and K_BreakAt;
  Villager.BreakOffFight (owner side) sets it and clears the attack order; RPC_Recall (G) calls it for followers in a fight;
  a new Attack order clears it. Decide: while BreakingOff (BreakOffSeconds), pick only BreakOffKeeps (last attacker, hit in
  3 s, within 3 m). Combat/CombatIndoors.cs FilterIndoors: in a dungeon (Character.InInterior, villager or owner) or under a
  roof (Cover.GetCoverForPoint, every 2 s), drop entries whose Target is null (not after anyone), and in a dungeon with a
  following villager drop those > DefendRange from the owner unless after this villager. Wheel slice "Break off".

- **0.39.0 (traders sell what you've found):** TraderConfig gate `discovered` (also discovery/found): a line opens when
  Player.IsKnownMaterial, or when the biome's full boss (BiomeStock.Full, `full:` in the file; null = DefaultFull: the next
  biome's boss, never for Ashlands/Deep North) is beaten and ItemAge.Reached(prefab, the line's own boss). StockLine gains
  ItemKey and FullKey, set in TraderBiomes.Lines. LockedNote and the trade window's note say what's needed. Default file
  now says gate: discovered with full: lines; old files keep their gate.

Ideas from other mods not done yet (from Vikings for Hire, Offline Companions and Viking Companions, read 2026-12-12):
loyalty and traits, errands to earn a cheaper hire, revive a downed companion with E (we have knock-outs), a roster of every
villager across the world with map pins, wages and a treasury chest, a medic job, an animal keeper, farm and work zones with
priority lists, saved building blueprints, raids that call everyone in, a quest board, feasts, and companions on horseback.

## Next: two control screens (asked for on 2026-12-11) (built as phases 8 and 9)

Both use what phases 1 to 7 already keep on each villager and building, so they need no new simulation, only screens and the requests
behind their buttons (most requests exist already: job, mode, role, shift, bed, recall). I suggest building them next, before route memory,
since they don't depend on it and route memory is mostly a speed-up. Both screens are Unity UI made with Jötunn's GUI helpers.

### Settlement control panel (phase 8, built in 0.10.0)

Opened by pressing E on the settlement banner (today that lists the workers as a message) or a key while inside the settlement.
- **Shows:**
  - every villager there: name, jobs, what they're doing now (the status line), health and food, role and shift, whether they're asleep,
    knocked out, far, idle and why;
  - stock against targets: each Storehouse target with what the chests hold, shortages first, and what the jobs make per day;
  - buildings: each sign's building, beds taken and free, chests, stations, and what's missing (no Tavern, no free bed, a station without fire);
  - alarms: raid alarm on, knocked-out villagers with time left, hungry workers, a missing patrol point, full chests;
  - the treasury (Market coins), the trader's sales today and the last catch-up summary.
- **Controls:** change a villager's first, second and third job, role and shift; call one villager to the banner; sound or clear the raid alarm
  (send everyone indoors); edit stock targets and the Tavern and Blacksmith lists in place instead of on the signs; start setting a guard's patrol route.

### Companion radial menu (phase 9, built in 0.11.0)

A wheel you hold a key for (the key to be picked so it doesn't clash with the game's own; a mouse button works well), for the villagers
following you. Release over a slice to pick it.
- **For everyone following:** follow, wait here, go back to work, gather around me, attack what I'm looking at (focus fire on demand),
  hold back (block and don't chase), call back (as G does), and the formation (auto, wedge, column, ring, spread out).
- **Aimed at one companion:** their mode, role (Melee, Tank, Archer, Mage, Healer), open their pack, drink a healing mead now, help up
  (when knocked out).
- **Shows** around the wheel each companion's health, stamina and eitr, and who is knocked out.

Route memory (the design's phase 8) became phase 10, built in 0.12.0.

# Valheim villager mod: feature plan (revised 2026-12-10 after Cody's answer)

Working name: **Villagers** (rename any time; "Hearthfolk" and "Hird" are taken on Thunderstore).

Built fresh with BepInEx + Jötunn for Valheim 1.0. Nothing is copied from Vikings for Hire or Offline Companions Reborn; they are only a list of ideas. Villagers reuse Valheim's own player body, hair, beards and gear, so there's no new art.

## What Cody asked for

- From **Offline Companions Reborn**: food, armor and inventory.
- From **Vikings for Hire**: jobs, traders, and your own settlements.
- **Not wanted:** blueprints/schematics, and villages the world generates.

Also left out on purpose: trust meter, debts, bounty hunters, radial menu.

## Core loop

1. Meet a wandering villager out in the world (Meadows and Black Forest by default).
2. Hire them with coins, or by using a stack of food on them.
3. They follow you, fight with the gear in their pack, and eat from it.
4. Place a **Settlement banner** with the hammer. Take a villager there and set them to **Work**.
5. Give them a job. They gather, deposit into the chests inside the banner's radius, and eat food from those chests.
6. If one dies, their gear goes in a tombstone and they come back later at their banner (or next to you).

## Version 1 (this build)

- **Wanderers:** spawn now and then in chosen biomes, with random looks, names and simple starter gear. Friendly.
- **Hiring:** E to hire for coins, or use food on them (default 5 of one food). Up to 3 followers by default; settled workers don't count.
- **Inventory:** E on your villager opens their pack (8x4) beside yours, like a chest.
- **Armor and weapons:** they wear the best helmet, chest, legs, cape and belt in the pack, and wield the best weapon and shield. Bows only with arrows.
- **Food:** three food slots like a player. Each food adds max health and healing while it lasts. They eat from their pack first; workers also fetch food from settlement chests. With no food they drop to a low base health and don't heal.
- **Meads:** they drink a healing mead from the pack when badly hurt.
- **Commands:** Shift+E cycles Follow, Wait and Work. J (while looking at them) changes job. G calls your followers to you.
- **Settlement banner:** a hammer piece with a radius (30 m default) shown when you look at it. E on it lists who works there.
- **Jobs (v1):** Guard (patrol and fight), Woodcutter (needs an axe), Miner (needs a pickaxe), Gatherer (berries, mushrooms, stone, flint and so on, not your crops), Stoker (keeps fires, kilns and smelters fed from chests, and stores the bars and coal).
- **Death:** tombstone with their gear; they return after a delay (10 min default).
- **Saving and multiplayer:** saved in the world; works when everyone has the mod. Tested solo first.

## Version 2 (this copy, written 2026-12-11 before v1 was tested)

- **Trader:** a job. They stand by the banner and anyone can press E for the game's shop window. What's for sale is gated by bosses beaten (TraderStock, e.g. silver after Bonemass). They also buy (TraderBuys): use an item on them for an offer on all you carry, use it again to accept. Each item has a price and a demand; every unit sold lowers the next unit's price, reaching 0 after 'demand' units, and the used demand recovers evenly over MarketRecoveryDays (3 in-game days). The record is per player and per world. Coins other players pay go into your settlement chests.
- **Farmer:** harvests ripe crops anywhere in the settlement and replants them. Inside **field markers** they cultivate and plant on their own, in rows, with the marker's chosen seed or whatever there's most of in the pack and chests. Stores the harvest.
- **Woodcutter (changed):** with **forest markers** in the settlement they only fell trees inside them and plant saplings there when there's nothing left to cut.
- **Cook:** runs cooking stations and ovens: takes food off before it burns, puts on raw food from the chests, keeps ovens fuelled, stores the cooked food. The fire under a cooking station still needs fuel (a stoker does that).
- **Repairer:** press E on them to repair your gear, if the settlement has the right workbench or forge at a high enough level. Between visitors they repair worn gear in chests and in other workers' packs, and fix damaged building pieces.

Moved to later: beds at night, gear wearing down for villagers, the cauldron for the cook.

## Later ideas

- Workers sleep in beds at night and need a fire nearby.
- Villagers' gear wears down like a player's.
- Cook uses the cauldron and fermenter too.

- Following through portals, onto ships and into dungeons. (Done in 0.15.0.)
- Better combat: blocking, picking weapons by enemy weakness, backing off when hurt.
- Squad size tied to bosses beaten (as an option).
- Respecting wards and private chests more carefully.

## Settled choices

1. Hiring: coins or food. 2. Squad: 3 followers, config. 3. Death: tombstone and respawn. 4. Multiplayer: everyone needs the mod, solo tested first. 5. Jobs and settlements are in v1; traders lead v2. 6. Test with Vikings for Hire and Offline Companions Reborn removed.

## Known limits of v1

- Settlements only work while you're near them (the game freezes unloaded areas).
- Untested: written without the game's DLLs, so expect a few compile fixes on first build.
