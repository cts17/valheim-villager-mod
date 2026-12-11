# Villagers (working name) – a Valheim NPC mod

Hire wandering Vikings, give them food, armor and a pack, and put them to work in your own settlement.

This is **version 0.7.0**: a fresh copy of 0.2.1 carrying **phases 1 to 5 of the new design** (server groundwork, brain and mover, jobs v3, houses and daily routine, crafting and trade).
Versions 0.1.1 and 0.2.1 are untouched in their own folders.

0.3.1 adds the seven build fixes from the 0.2.1 build that compiled and loaded on Valheim l-1.0.32 with Jötunn 2.30.3
(the copy in the GitHub repo cts17/valheim-villager-mod). So everything that came over from 0.2.1 should now build.
0.3.2 makes who runs each villager dynamic, so your PC can share the load with the server (see the first point below).
0.4.0 adds phase 2, 0.5.0 phase 3, 0.6.0 phase 4 and 0.7.0 phase 5, all written before phase 1 was tested. If something breaks, the snapshots
`valheim-villager-mod-v3-0.3.2.zip`, `-0.4.0.zip`, `-0.5.0.zip`, `-0.6.0.zip` and `-0.7.0.zip` sit next to this one, so you can tell which phase it came from.
**The code from phases 1 to 5 is still not compiled or run**, because it was written without the game's files, so the first build may still
stop on a few of the new names listed under "If the build fails".

## What phase 1 changes

All the jobs, food, armor and trading from 0.2.1 are still here. Phase 1 changes who runs the villagers and where their things live:

- **Who runs a villager changes as you move (0.3.2).** The server decides once a second, the way a normal multiplayer game would but with a choice per PC:
  - a PC that's willing (`[8 - Server] RunVillagersOnThisPC = true`, set on each PC) takes over a villager when its player comes within `ClaimRange` (40 m);
  - it keeps that villager until its player is more than `KeepRange` (64 m) away, so a villager doesn't flip back and forth at the edge,
    and nothing changes hands again within `MinHoldSeconds` (10 s);
  - when no willing PC is near, the server runs it (a local world always can; a dedicated server can when Serverbound is there,
    or force it with `ServerRunsVillagers = On / Off`);
  - a weaker PC set to `RunVillagersOnThisPC = false` is skipped: the server or a willing friend runs villagers near it.
  If a villager changes hands 6 times in a minute (another mod moving it), it's left where it is for 5 minutes with a warning in the log.
  The range settings are the server's; `RunVillagersOnThisPC` is each PC's own.
- **Requests go to whoever runs the villager.** Hiring, mode and job changes, trading and calling followers (G) are messages to that game,
  whether it's the server, your PC or a friend's. The server also moves followers that are in an area nobody has loaded.
- **The pack is its own object.** A hired villager gets a separate pack that follows them around. Opening it hands only the pack to your PC,
  not the villager. While you have it open the villager stands still and waits ("waiting while you look in my pack"), trade coins
  are held for later, and when you close it the pack goes straight back to whoever runs the villager. The pack always goes along when the villager changes hands. Villagers you hired in 0.2.1 move their things into a new pack the first time they load.
  Wanderers you haven't hired keep their starter things in the old built-in pack until you hire them.
- **Death and return run on the server.** When a villager dies, their pack becomes a tombstone and the server keeps the record
  (not your character file). After the respawn time they come back at their banner once a player is within 80 m, or next to you if they have no banner.
  Records 0.2.1 saved in your character are sent to the server the first time you log in.
- **Messages come back to you.** "Has fallen", "is back" and "came to you" messages reach the villager's owner from the server.
- **Better debugging.** `villager_debug` now says whether this PC is willing, who runs each villager (the server, this PC or a named player's PC)
  and why, how often its runner changed, and where its pack is and who has it open.

## What phase 2 adds (0.4.0)

Written before the phase 1 tests, assuming they pass. If 0.4.0 misbehaves, try 0.3.2 (valheim-villager-mod-v3-0.3.2.zip) to see whether it's new.

- **A brain with layers.** Each villager checks, in order: safety (standing in fire, swimming at work), combat, orders
  (follow, wait, guard, and standing still while you have its pack open), needs (fetching food), work, idle. The first that wants control
  takes it. It decides twice a second, spread over frames, and only every 2 s when no player is within 60 m. Fighting, following and
  waiting still use the game's own AI (player-like fighting is phase 6).
- **One mover for every trip** (`src/Move/`):
  - walks straight when the goal is close and nothing is in the way, otherwise follows a path, asked for again at most every 2 s;
  - **path budget:** all villagers together start at most `PathSearchesPerFrame` (2) new searches a frame; the same trip from about the same spot
    reuses an answer from the last 3 s; a villager over the limit waits a frame instead of giving up;
  - **keeps clear of fire:** campfires, hearths and bonfires that are burning are kept `FireMargin` (0.8 m) away from every route, a goal inside
    the flames moves to the edge, and a villager standing in fire walks out first. Torches, sconces and braziers don't count;
  - **stuck check:** if it moved less than 30 cm in a second, it jumps over something low, sidesteps to the open side, or steps back;
  - **doors:** opens doors on the way (not locked ones) and closes the ones it opened once nobody is in the doorway;
  - **last resort:** after 20 s without getting closer it teleports near the goal, only when no player is within `TeleportMinPlayerDistance` (40 m)
    of it or the goal.
- The design planned to bring in Fire's Companions' path budget and fire code and Offline Companions' door code. Fire's Companions' source
  wasn't reachable from here, so the path budget and fire avoidance are our own code written from its idea (the files say so), and the door
  handler is our own smaller one that works on the server.
- `villager_debug` adds the brain layer, what the mover is doing, how often it got stuck or teleported, and the village's path search counts.

## What phase 3 adds (0.5.0)

- **Settlement registry** (`src/Settlement/Registry.cs`): each settlement lists its building pieces once and again only when a piece is built
  or removed nearby (at most every 2 s, and every 30 s anyway). Chests come from that list instead of a physics scan per villager.
  Standing trees and rocks come from one area scan the settlement's villagers share for 10 s (logs and stumps, which appear when a tree falls,
  and dropped items are still looked for fresh).
- **Claims:** a villager claims the tree, rock, bush, crop, smelter or cooking station it's working on, and the others pick something else.
  The claim lasts `ClaimSeconds` (60 s) and is renewed while working. It's kept in the villager's saved data, so it works across PCs and the server.
- **Search budget:** all villagers together start at most `SearchesPerFrame` (2) area searches a frame; the rest wait a frame, without counting
  it as "nothing to do".
- **Give-up timer:** no progress for `GiveUpSeconds` (40 s) on one target (no hit landed, nothing picked up, stored, fetched or delivered) and the
  villager drops it for 2 minutes. Walking still gives up after 25 s as before.
- **Idle reasons:** every job says on the hover text why it's idle ("nothing left to chop", "needs a pickaxe in their pack", "everything is fed"...).
- **Building signs** (hammer, Misc, 2 wood): a copy of the wooden sign. E cycles House, Tavern, Blacksmith, Market, Farm, Storehouse, Guardhouse;
  Shift+E names it (on a Storehouse: sets stock targets); J while looking at it cycles reach small 6 m, medium 10 m, large 15 m.
  The building is every piece within reach that's under a roof (Farm and Market skip the roof check) and closer to this sign than to any other.
  The hover text lists what it found (pieces, chests, beds, stations, fires). The role and name show on the sign's face.
- **What signs change** (only once the settlement has at least one sign; with none, everything works as in 0.4.0):
  - villagers only use chests in signed buildings, and never a House's chests;
  - farmers store in the Farm first, cooks in the Tavern, stokers in the Blacksmith, then everyone in the Storehouse, then any usable chest;
  - with a Tavern, cooks only use cooking stations inside it;
  - the trader stands in front of the Market sign instead of the banner.
- **Up to three jobs per villager:** J is the main job as before, H sets the second job and Shift+H the third (each cycles Woodcutter, Miner,
  Gatherer, Stoker, Farmer, Cook, then none). Every 5 s the villager does the job whose products are furthest below the settlement's
  **stock targets** (`StockTargets` in the config, or the list on the Storehouse sign, which replaces it for that settlement).
  It counts what's in the chests plus what's on its way (ore in smelters as bars, raw food on cooking stations as cooked food).
  Earlier jobs on the list win ties unless a later one is `ShortageMargin` (15 %) shorter; a job is kept at least `JobHoldSeconds` (30 s);
  a job with nothing to do for 10 s is skipped for a minute. Which items each job makes is `JobProducts` in the config.
  Guard, Trader and Repairer as a main job ignore the second and third jobs. The jobs survive death and respawn.
- `villager_debug` adds the job list with how short each is, the claim, idle time, area search and shared scan counts, and the settlement's
  pieces, usable chests and signs.

Left for later: the settlement pushing a job to the front of everyone's list, the ring showing a sign's reach, Guardhouse beds for guards and a
Blacksmith job (they come with houses and routines in phase 4 and combat roles in phase 6).

## What phase 4 adds (0.6.0)

- **A bed and chest of their own** (`src/Settlement/Houses.cs`): every working villager gets a free bed in a House (guards prefer a
  Guardhouse) and the nearest free chest in the same building. Beds a player has claimed are never given out. The bed and chest are saved on the
  villager and stay theirs; if the bed is broken, claimed by a player or the sign stops being a House, they look for another.
  Two villagers never keep one bed: the one moved there last keeps it.
- **Move to:** look at your villager and press **K**, then press E on a bed in a House. That bed is theirs (whoever had it finds another).
- **Hovers:** a bed in a House says whose it is or "Free villager bed"; a villager's chest says whose it is; a House or Guardhouse sign lists
  who lives there and how many beds are free; the villager says where their bed is.
- **Own chest:** villagers' own chests are no longer settlement storage. At bedtime a villager puts spare armor and shields (not worn) and food
  beyond `FoodCarried` (10) in it, or tops its food back up from it. Its tools and weapons stay in the pack.
- **Daily routine** (`src/Brain/Routine.cs`, a new brain layer between needs and work): at dusk (`StopWorkAt`, 0.70 of the day) workers stop,
  go to the Tavern (to a chair there if it has any, one chair each, else the sign) and stay until bedtime (`BedAt`, 0.76, each villager a little
  later). Then they go to their bed and sleep until dawn (`WakeAt`, 0.25). No bed: they rest by the banner. At night they only get up for food
  if they have none at all. Woodcutters, miners, gatherers and farmers go home (or to the Tavern, or any roofed building) in rain and thunderstorms.
  Guards keep their post. Traders and other workers follow the routine.
- **Meals:** a villager with an empty food slot and nothing to eat goes to its own chest first, then a Tavern chest, then any settlement chest.
- **Stamina:** like a player: `BaseStamina` (50) plus each food's stamina. Running uses 8 a second, each swing of an axe, pickaxe or
  weapon at work 6, and it comes back at 6 a second after a second's rest. Out of stamina they walk, and stop swinging until it's back
  ("catching their breath"). Fighting is still the game's own AI and costs nothing yet (phase 6).
- **Rested:** 30 s or more in bed and they wake up rested for 10 minutes: stamina back 50 % faster, health 25 % faster.
- **Meads by need:** every 2 s a villager reads what each mead in its pack does and drinks the one that fits: healing when hurt, a resistance
  mead against the element it was just hurt by (fire, frost, poison, lightning, spirit), an attack mead in a fight, a stamina mead when
  nearly out at work. Never two of one kind at once.
- **Saved on the villager:** bed, chest, stamina, rested time and what the routine is doing; food slots now also keep each food's stamina
  (older saves load with 0 there until they eat again).
- `villager_debug` adds the home, the part of the day, the routine phase, heavy rain yes/no and stamina.

Left for phase 4 to come back to: villagers don't lie down in bed or sit on chairs (they stand by them), and eitr meads aren't used
because villagers don't cast. The raid alarm is phase 6.

Not in phases 1 to 4: see phase 5 below.

## What phase 5 adds (0.7.0)

- **Crafting for workers** (`src/Jobs/Crafting.cs`): a worker can make anything the game has a recipe for at a station in its building.
  It fetches each ingredient from settlement chests (or uses its pack), walks to the station, works for `CraftSeconds` (3) and makes the item
  at quality 1 with its name as the crafter. The station needs the recipe's level and, where the game asks for it, a fire.
- **Cauldron meals:** the cook now also makes meals at a cauldron in the Tavern, keeping each meal stocked to a target. The targets are the
  Tavern sign's list (look at the sign, **Shift+E**, type `CarrotSoup:10, QueensJam:10`), or `CauldronMeals` in the config. It picks the meal the
  settlement is shortest of that it has the ingredients for. Cooking meat on the fire goes on as before.
- **Blacksmith job** (`src/Jobs/BlacksmithJob.cs`, J cycles to it): looks after the smelters and kilns like a stoker, and when those are fed:
  1. walks over to any villager whose worn gear is damaged and repairs it;
  2. makes what the Blacksmith sign's orders ask for (Shift+E on the sign, `ArmorBronzeChest:2, AxeBronze:1`) and stores it;
  3. makes a better axe for a woodcutter, a better pickaxe for a miner, and better armor for anyone, from settlement materials, then carries it
     over and puts it in their pack (they put it on themselves). One gift per villager every `GearCooldownSeconds` (300).
  Its stations (forge, workbench) must be in the Blacksmith building.
- **The trader's shop** (`src/TraderBook.cs` keeps a sales book on the trader):
  - It doesn't sell what the settlement already holds or makes (anything a worker there produces).
  - Each item has a daily limit (`TraderDailyStock`, 5) that comes back at dawn.
  - **Item of the week:** one thing from the next boss's stock, at twice the price, 2 a week.
  - Each purchase raises that item's price by 10 %, up to +50 %, and the rise goes away day by day.
  - **Storehouse sales:** other players (not the owner) can also buy the Storehouse's surplus above its stock targets, at twice its value.
    The item comes out of a Storehouse chest and the coins go to the treasury: a Market chest, else a Storehouse chest with coins in it.
- **The trader buys more:** besides the TraderBuys list, it now pays each item's own value for valuables, and `TrophyPrice` (10) for trophies.
- **Trader seat:** look at your trader, press **K**, then E on a chair in the Market. They trade from that seat from morning to dusk
  (they stand by it), and the chair's hover says whose it is.
- Sign lists: the Storehouse sign's list is stock targets as before; the Tavern's is meals and the Blacksmith's is orders.

Left for phase 5 to come back to: the Blacksmith gives gear only to villagers run on the same game as itself, and may use materials the
Storehouse targets would rather keep. Storehouse sales are only offered to players who don't own the settlement. The item of the week comes
from TraderStock lines for the next boss, so with none it skips.

Not in phases 1 to 5 (later phases of the design): combat roles (6), far-away slowdown (7) and route memory (8).

## 1. Install the game-side pieces (once)

You need BepInEx and Jötunn in the game, the same way you'd install any Thunderstore mod.

- Easiest: in r2modman (or Gale), make a profile and install **BepInExPack_Valheim** and **Jotunn**.
  Start the game once from that profile so BepInEx creates its folders.
- Remove or disable **Vikings for Hire** and **Offline Companions** in that profile while testing, so they don't fight over the same things.
- **Dedicated server:** put the same `Villagers.dll` and Jötunn on the server and on every PC (same versions), plus Serverbound on the server
  as you have it now. Jötunn refuses to connect a PC whose version doesn't match.

Note whether you run Valheim as the **native Linux build** or through **Proton**. The DLL is the same either way, but with Proton
BepInEx needs the `winhttp` override (`WINEDLLOVERRIDES="winhttp=n,b" %command%` in Steam's launch options), which r2modman usually sets for you.

## 2. Install the build tools on CachyOS (once)

```
sudo pacman -S dotnet-sdk
```

Any .NET SDK from 6 up works. The project targets .NET Framework 4.6.2 like other Valheim mods; NuGet supplies the reference assemblies,
so you don't need Mono.

## 3. Build

The project needs two folders: the game folder (for `valheim_Data/Managed`) and the BepInEx folder that has Jötunn in its plugins.
With r2modman the BepInEx folder is in the profile, not the game folder.

```
cd valheim-villager-mod-v3/Villagers
dotnet build -c Release \
  -p:GamePath="$HOME/.local/share/Steam/steamapps/common/Valheim" \
  -p:BepInExPath="$HOME/.config/r2modmanPlus-local/Valheim/profiles/Default/BepInEx"
```

Change the two paths to match your machine (the profile name is often not `Default`). If BepInEx is installed straight into the game
folder, you can leave out `-p:BepInExPath`.

The first build downloads two NuGet packages (the .NET 4.6.2 reference assemblies and the assembly publicizer).

The mod ends up at `bin/Release/net462/Villagers.dll`. Copy it to `<BepInEx>/plugins/Villagers/Villagers.dll`
(make the `Villagers` folder). In r2modman you can also use Settings > Browse profile folder.

### If the build fails

The code that came from 0.2.1 has already compiled, with these fixes, which 0.3.1 includes:
hover text needs `GetHoverOffset` (banner and markers), `VisEquipment.SetHairItem` / `SetBeardItem` take name hashes,
`BaseAI.SetPatrolPoint(Vector3)` replaced `SetPatrolPointAt`, `Humanoid.m_inventory` is read-only so it's set through reflection,
the cultivate check uses `m_paintType == Cultivate`, `Piece.SetCreator` takes a platform ID, and the project references
`UnityEngine.AssetBundleModule` and `Splatform`.

What's left untested is the phase 1 code. These names were written from memory of the game's code, so they're the likely spots:
`PrefabManager.CreateEmptyPrefab`, `new ZDOID(long, uint)` with `.UserID` / `.ID` / `IsNone()`,
`ZDOMan.GetAllZDOsWithPrefabIterative`, `ZDOMan.GetSessionID`, `ZRoutedRpc.GetServerPeerID`, `ZRoutedRpc.Register` with three arguments,
`Container.SetInUse`, `ZSyncTransform.m_syncPosition` / `m_syncRotation`, `ZDO.SetOwner` / `SetPosition`, `ZDOMan.DestroyZDO`,
`Inventory.MoveAll`, `Inventory.MoveInventoryToGrave`, `TombStone.Setup` (it may want a platform ID now, like `Piece.SetCreator`),
`ZNetPeer.m_characterID` and `ZNetScene.FindInstance(ZDOID)`.
  New in 0.3.2: `ZNet.GetPeers`, `ZNetPeer.m_refPos` / `m_playerName` / `IsReady`, and `ZNet.GetPlayerList` with `PlayerInfo.m_name` / `m_characterID`.
  New in 0.4.0 (phase 2): `Pathfinding.instance.GetPath(from, to, path, agentType, false, true, false)`, `BaseAI.MoveTowards` / `m_pathAgentType` /
  `FindEnemy` / `m_targetCreature` / `SetAlerted`, `Character.Jump` / `IsOnGround` / `IsSwimming`, `Door.m_keyItem` with the `UseDoor` RPC and the
  `state` value, `Fireplace.IsBurning`, `Aoe`, `ZoneSystem.GetSolidHeight`.
  New in 0.5.0 (phase 3): `Cover.GetCoverForPoint(pos, out cover, out underRoof)`, `TextInput.RequestText` with `TextReceiver`, `Sign.SetText` /
  `GetHoverText` / `GetHoverName` / `Interact`, `PrivateArea.CheckAccess`, `Piece.Awake` / `OnDestroy` (patched by hand: if they're missing the log
  says so and settlements just refresh every 30 s), and the saved values `queued` / `item0...` on smelters and `slot0...` on cooking stations.
  New in 0.6.0 (phase 4): `Bed.Interact` / `GetHoverText` / `GetOwner`, `Container.GetHoverText`, `ZDO.m_uid`, `ZNet.GetTime()`,
  `EnvMan.GetDayFraction` / `GetCurrentEnvironment` with `EnvSetup.m_isWet` / `m_name`, `Chair`, `ItemData.m_shared.m_foodStamina`,
  `SE_Stats.m_mods` with `HitData.DamageModPair` / `DamageModifier`, `HitData.m_damage.m_fire` (and frost, poison, lightning, spirit),
  `Humanoid.StartAttack` returning bool, and `Character.RPC_Damage` (patched by hand: if it's missing the log says so and villagers just
  don't pick resistance meads). Other mead fields (`m_staminaOverTime`, `m_damageModifier`...) are read by name, so they can't stop the build.
  New in 0.7.0 (phase 5): `ObjectDB.m_recipes` with `Recipe.m_item` / `m_craftingStation` / `m_minStationLevel` / `m_resources` / `m_amount` / `m_enabled`,
  `Piece.Requirement.GetAmount` / `m_resItem`, `CraftingStation.GetLevel` / `m_craftRequireFire` / `m_name` (`m_haveFire` is read by name),
  `ItemDrop.DropItem`, `ItemData.m_crafterName` / `m_quality`, `SharedData.m_toolTier` / `m_skillType` / `m_armorPerLevel` / `m_value`,
  `Chair.Interact` / `GetHoverText`, `Trader.TradeItem` with `m_stack` / `m_price`, and `ZNet.GetWorldUID`.

If you paste me the build errors, I'll fix them. Another route: clone **JotunnModStub** (Valheim-Modding on GitHub), which finds the game
for you, and drop the `src` folder into it.

## 4. Test in game

Use a test world, and make a backup of your character and world first. Turn on the console (launch option `-console`) and run `devcommands`.
Turn on `DetailedLog` (see below) on the server and your PC for these tests, and keep both logs.

### Phase 1 on the dedicated server

A. **Loads:** both logs show "Villagers 0.3.2 loaded", then "Villager prefab registered", "Villager pack registered" and
   "Settlement banner registered", and no red errors. After you join, the server log has
   `server = True, Serverbound = True, server can run villagers = True` and your PC's log has `this PC is willing = True`.
B. **Your PC takes over:** walk up to a villager and run `villager_debug`. Within a second or two of coming within 40 m it should say
   `Run by: this PC because Cody is willing and N m away`. Walk slowly away: it stays yours until about 64 m, then the server log
   (with DetailedLog on) shows `[runner] ... -> the server`. Walk back: it comes back to your PC at about 40 m. Standing around 50 m
   should never flip it back and forth.
C. **The weaker PC:** set `RunVillagersOnThisPC = false` on that PC (or on yours for a test) and restart it. `villager_debug` should say
   `This PC runs villagers: no`, and the villager should say `Run by: the server because no willing PC within 40 m`.
   Watch that it still moves and fights smoothly enough near you.
D. **Hire and the new pack:** hire one. Within a few seconds `villager_debug` shows `Pack: closed, run by ...` with the same runner as the villager.
E. **Open the pack:** press E. While it's open they stand still and the pack is run by your PC. Put armor and a weapon in, close it.
   Within a second the pack is back with whoever runs the villager and they put the gear on. Nothing should vanish or double.
   Also try walking out of range with the pack open, then closing it.
F. **Change hands while working:** set one to Work at a banner, walk in and out of range a few times. They should carry on (they may pause
   a moment to pick their next target), their food and gear stay, and no items vanish or double.
G. **Follow and call:** walk away; they follow, and stay run by your PC. Run far ahead and press G: they appear behind you and you get "1 villager came to you".
   Then leave one following, go a few hundred metres away so its area unloads, and press G again: it should still arrive.
H. **Two players** (if a friend can join): both willing, both near one villager. It should stay with whoever got it first until they walk 64 m away.
I. **Work and chests:** check workers still store and fetch, and that a chest doesn't stay stuck "in use".
J. **Leave and come back:** log out with a villager run by your PC. The server takes it over. Restart the server: villagers, packs, items, modes and jobs are still there.
K. **Death:** kill one (`killall` near it), once while your PC runs it and once while the server does. Their pack turns into a tombstone with their gear,
   you get "has fallen", and after `RespawnMinutes` they come back at the banner (or next to you) with "is back".
L. **Old saves:** if you have villagers from 0.2.1, check their things move into the new pack, and that a villager who died in 0.2.1 still comes back.

### Phase 2: brain and mover (0.4.0)

M. **Brain:** `villager_debug` on a worker says `Brain: work`; set one to Follow and it says `orders`; open its pack and it stays `orders` and stands still.
N. **Fire:** build a campfire between a worker and its chest (or put a chest right next to a lit hearth). The worker walks around the fire, never through it,
   and stores from the near side. Light the fire under a standing villager (or push one in): it walks out within a moment. A standing torch in a doorway
   doesn't stop them.
O. **Doors:** put a chest inside a closed hut with a door. A worker opens the door, stores, walks out, and the door closes behind them a moment later.
   A locked door (with a key item) stays shut.
P. **Stuck:** box a worker in with a low wall (one log high) on one side; they should jump it. Put a post in their way; they sidestep.
   With DetailedLog on, the log shows `[mover] stuck: ...` lines.
Q. **Teleport:** wall a worker in completely, walk more than 40 m away and wait 20 s: they appear near where they were going. Stay close and they don't.
R. **Load:** with several workers, `villager_debug` shows far more path searches "reused" or "waited a frame" than you'd expect from everyone searching every second,
   and the server's frame time stays steady.

### Phase 3: jobs v3 (0.5.0)

S. **Claims:** put two woodcutters in a settlement with a few trees. They chop different trees, never the same one. `villager_debug` shows
   each one's claim, and "claims kept others off" goes up.
T. **Idle reason:** give a miner no pickaxe; the hover says "needs a pickaxe in their pack". Take every tree away from a woodcutter; it says "nothing left to chop".
U. **Give-up:** put a woodcutter next to a tree they can't hurt but can reach (or wall a bush in so the gatherer stands at it but can't pick it).
   Within about 40 s they drop it and pick another; with DetailedLog on, the log says `no progress for 40 s on ...`.
V. **Building signs:** build a small hut with a roof, a chest and a cooking station, and hang a building sign inside. Press E until it says Tavern.
   The hover lists 1 chest and 1 cooking station. Press J on it to change the reach, Shift+E to name it ("Mead hall" shows on the sign).
   A sign outside under the sky finds nothing unless it's a Farm or Market.
W. **Chests follow signs:** with one Storehouse (a roofed hut with a chest and a sign) and one House (another hut with a chest and a sign set to House),
   a woodcutter stores only in the Storehouse chest and never touches the House chest. Chests in unsigned buildings are left alone too.
   Remove both signs and every chest counts again.
X. **Tavern cook:** with a Tavern sign, a cooking station outside the Tavern is ignored by the cook; the one inside is used.
Y. **Market:** set a sign to Market (roof not needed). The trader walks to stand in front of it.
Z. **Three jobs and shortage:** give a worker J = Woodcutter, H = Miner. With plenty of wood in the chests and no stone, within a minute they switch
   to mining (hover shows "Miner" and "Jobs: Woodcutter, Miner"). Set targets on a Storehouse sign with Shift+E, for example `Wood:500, Stone:10`,
   and they switch back to chopping. `villager_debug` prints how short each job is and why it last switched.
AA. **Respawn:** kill a worker with two jobs; when they come back they still have both.
AB. **Load:** with five or more workers, `villager_debug` shows many area searches "waited a frame" or shared scans "reused", and frame time stays steady.

### Phase 4: houses and daily routine (0.6.0)

Tip: `skiptime 600` moves the clock on about a third of a day; `villager_debug` shows the part of the day (0.25 dawn, 0.5 noon, 0.75 dusk).

AC. **Bed hand-out:** build a hut with a roof, two beds and two chests, and hang a building sign set to House. Within 10 s two workers each get a bed:
    hovering a bed shows "Astrid's bed", the other "Bjorn's bed", the chests show whose they are, and the sign says "Lives here: Astrid, Bjorn" and "0 free beds".
AD. **Player beds:** claim one of the beds yourself. That villager loses it and takes a free one (or shows "No bed" on the hover).
AE. **Guardhouse:** with a House and a Guardhouse with a free bed each, a guard ends up in the Guardhouse and a woodcutter in the House.
AF. **Move to:** look at your villager, press K, then E on another free bed. It says "now sleeps here" and the hovers change. Try a bed outside any House: it refuses.
AG. **Evening and night:** stand in the settlement and `skiptime` to just after 0.70. Workers stop and walk to the Tavern (to the chairs if it has some),
    then a little after 0.76 they go to their beds. At bedtime they put spare armor and extra food in their own chest. After dawn they're back at work.
    With `DailyRoutine = false` they keep working.
AH. **Rested:** after a full night in bed the hover says "rested" next to stamina.
AI. **Rain:** wait for rain (or `env Rain`) with a woodcutter at work: they go indoors and come back when it stops. A cook or a stoker keeps working.
AJ. **Stamina:** watch a woodcutter's stamina on the hover drop as they chop and come back while they carry wood. Give them no food: with 50 stamina
    they stop to "catch their breath" every few swings. Follow mode: they walk instead of run once they're out.
AK. **Meads:** put a fire resistance mead and a healing mead in a follower's pack and walk them into a fire: they drink the fire resistance mead first
    (the detailed log says "drank ... (taking Fire damage)"); hurt them below half health and they drink the healing one.
AL. **Meals:** put food in a worker's own chest and none elsewhere, and empty their pack of food: they fetch it from their own chest.
AM. **Save and reload:** quit and reload. Beds, chests, stamina and rested are still there.

### Phase 5: crafting and trade (0.7.0)

AN. **Cauldron:** in the Tavern, build a cauldron over a lit fire, and put raspberries and blueberries in a chest. The cook fetches them, says
    "making Queens jam" and a jar or so later the jam is in a chest. Set the Tavern sign's list (Shift+E) to `CarrotSoup:5`, with carrots and mushrooms
    in a chest: they make carrot soup up to 5 and then stop.
AO. **Blacksmith repairs:** set a worker to Blacksmith (J). Damage another villager's armor (let them fight a while) and wait: the Blacksmith walks
    over, says "repairing ...'s gear", and the armor's durability is back to full.
AP. **Blacksmith orders:** hang a sign set to Blacksmith over a forge with a workbench, put copper, tin, wood and leather in chests, and set the sign's
    list to `AxeBronze:1`. They make bronze from the smelter as a stoker would, then a bronze axe, and store it.
AQ. **Gear gifts:** with a woodcutter holding a flint axe and enough bronze and wood in chests, the Blacksmith makes a bronze axe and carries it to
    the woodcutter ("got new gear from ..."), who switches to it. A second gift to the same villager waits 5 minutes.
AR. **Trader stock:** with a woodcutter at work, the trader's shop has no wood in it. Buy the same item five times: the price climbs each time and the
    fifth says it's the last until tomorrow. `skiptime` past dawn: it's back and the price has eased.
AS. **Item of the week:** pressing E on the trader shows "item of the week" at the top left, and it's in the shop at a higher price.
AT. **Valuables:** use a ruby or an amber on the trader: they make an offer. Use a trophy: about 10 coins.
AU. **Storehouse sales** (needs a friend): set Storehouse stock targets below what's in its chests. The friend opens your trader and sees the surplus;
    when they buy, the item leaves the Storehouse chest and the coins turn up in the Market chest. You yourself don't see those items.
AV. **Trader seat:** look at the trader, press K, then E on a chair in the Market. They go and stand by it during the day, and the chair says it's theirs.
AW. **Save and reload:** the sales book (limits and prices) and the seat are still there after a reload.

### Everything else (same as 0.2.1)

1. **Loads:** the BepInEx log (`BepInEx/LogOutput.log`) shows "Villagers" loading with no red errors.
2. **Spawn:** `villager_spawn 3` puts three villagers near you. Each has a name, different looks, a starter weapon and some food.
3. **Hire:** look at one. The hover text shows the price. Hire one with 50 coins and one by using 5 of one food on them.
4. **Pack:** press E on your villager. Put in better armor and a weapon. Within about 10 seconds they wear and hold them.
5. **Food:** put 3 kinds of food in the pack. Their health bar grows as they eat. Hurt them (or let a greyling do it) with a healing mead in the pack; they drink it.
6. **Follow and fight:** walk away; they follow. Get attacked; they fight. Press G when they're far away; they come to you.
7. **Wait:** Shift+E to Wait. They stay put. Shift+E again to Follow.
8. **Banner:** build a Settlement banner (Hammer > Misc). Hovering shows the 30 m ring. Put a chest near it with some food.
9. **Work:** stand inside the ring and press Shift+E until they show Work. Press J to cycle jobs. Try each:
   - Woodcutter with an axe in their pack: chops trees inside the ring, picks up wood and puts it in a chest.
   - Miner with a pickaxe: mines rocks and copper/tin inside the ring.
   - Gatherer: picks berries, mushrooms and stones, and stores them.
   - Stoker: build a smelter with coal and ore in a chest; they fill it and empty the bars into a chest.
   - Guard: stays near the banner and fights anything that comes in.
10. **Food errand:** let a worker run out of food. They walk to the chest, take food and go back to work.
11. **Death:** kill a villager with `killall` or let them die. A tombstone with their gear appears. They come back about 10 minutes later at the banner.
12. **Save and reload:** quit to menu and load again. Villagers, their packs, modes and jobs are still there.
13. **Multiplayer** (if you play with friends): everyone needs the mod. Check that a friend can see your villagers working and can't change their jobs.

Version 2 jobs (set a worker to Work at the banner, then press J until they show the job):

14. **Trader:** press E on them. The shop shows only the unlocked part of TraderStock (with no bosses beaten: resin, scraps, feathers and the like). Run `setkey defeated_bonemass` and press E again: silver shows up. Buy something and check the coins leave your inventory.
15. **Selling:** put 20 carrot seeds on your hotbar, hover over the trader and press that number. They make an offer (about 13 coins); press it again to sell. Spawn 20 more (`spawn CarrotSeeds 20`) and offer them: they take only about 10 more and pay a coin or two. After that they don't want any. Use `skiptime 3000` a few times and the price climbs back. If a friend buys from your trader, the coins turn up in a settlement chest.
16. **Farmer:** build a field marker inside the settlement and put seeds in a chest (or use a seed on the marker). The farmer cultivates the ground and plants it in rows. Wait until the crops are ripe, or use `skiptime 3000` a few times. The farmer harvests, replants the same spots and stores the harvest.
17. **Woodcutter with a forest:** build a forest marker over some trees and give the woodcutter an axe. They cut only the trees inside the ring, then plant saplings (beech seeds, pine cones and the like from their pack or a chest).
18. **Cook:** build a cooking station over a lit fire, and put raw meat in a chest. The cook puts meat on, takes it off when it's done and stores it. Try an oven with wood in a chest too.
19. **Repairer:** build a workbench, wear a damaged tool, and press E on the repairer. Then damage a wall a little and watch them fix it.

Write down what goes wrong, with the step number, and send me the log. That's enough for the next round.

## Config

`BepInEx/config/villagers.valheim.cfg` (created on first start) has the prices, squad size, food and health tuning, respawn time,
spawn biomes and chance, settlement radius, which items each job collects, what the trader sells (and after which boss), what they buy and how fast prices recover, the size of field and forest areas, the J, H, Shift+H and G keys,
who runs villagers (`[8 - Server]`), movement (`[9 - Movement]`: path searches per frame, fire margin, teleport distance) and jobs v3
(`[10 - Jobs v3]`: searches per frame, give-up time, claim time, stock targets, which items each job makes, shortage margin, job hold time) and homes and routine
(`[11 - Homes and routine]`: houses on or off, the routine on or off, wake, stop-work and bed times, rain shelter, time in bed to be rested and how long it lasts,
food carried, stamina on or off, base stamina, regen, running and swing costs, attack meads in fights) and crafting and trade
(`[12 - Crafting and trade]`: craft time, cauldron meals, Blacksmith repairs and gifts with the gift wait, daily stock, item of the week, price rise,
Storehouse sales and markup, valuables and trophy price). The move-to key (K, beds and the trader's chair) is under `[5 - Keys]`. On a server, the server's settings win.

### When a job doesn't work: the detailed log

1. In the config, under `[7 - Debug]`, set `DetailedLog = true` (or turn it on in the in-game config manager). It only affects your own game.
2. Play until the problem shows. Each working villager then writes lines like
   `[Villagers] [Astrid, Gatherer] nothing to pick: scan saw 412 colliders and 0 pickables within 30 m (...); 6 pickables are loaded in that area`
   to `BepInEx/LogOutput.log`: what it scanned, what it chose, where it gave up walking, failed pickups, and when it stops for a fight or hunger.
3. Stand next to a villager, press F5 and type `villager_debug`. It prints each villager within 15 m: mode, job, status, who runs it, home banner, whether it's fighting, its food and its pack.
   On a server, the lines that start with `[server]` and `pack` say when the server took a villager or pack back and why.
4. Send the whole `LogOutput.log`.

## Files

- `FEATURE_PLAN.md`: what's in v1, v2 and later.
- `Villagers/Villagers.csproj`: the project.
- `Villagers/src/`: the code. `Villager.cs` is the villager itself, `VillagerFood.cs` food and meads, `GearUtil.cs` equipping,
  `SettlementBanner.cs` the banner, `Respawner.cs` death and return (on the server), `Net.cs` server helpers (who runs what, messages, finding players), `VillagerPack.cs` the separate pack, `TraderShop.cs` the shop window, `TraderMarket.cs` selling and falling prices, `AreaMarker.cs` field and forest markers, `PlantTable.cs` what the cultivator can plant, `RepairUtil.cs` repairs,
  `Jobs/` one file per job, `Brain/` the brain and its layers (phase 2), `Move/` the mover, path budget and fire avoidance (phase 2),
  `Settlement/` the registry, claims, building signs and job scheduler (phase 3) and houses (phase 4), `Brain/Routine.cs` the daily routine (phase 4),
  `Jobs/Crafting.cs` crafting for any worker and `Jobs/BlacksmithJob.cs` the Blacksmith (phase 5), `TraderBook.cs` the trader's sales book (phase 5).

This is an original mod. It takes ideas from Vikings for Hire and Offline Companions but no code or assets.
