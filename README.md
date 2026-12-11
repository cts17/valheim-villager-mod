# Villagers (working name) – a Valheim NPC mod

Hire wandering Vikings, give them food, armor and a pack, and put them to work in your own settlement.
This is version 0.2.1, a separate copy of version 0.1.1 with four more jobs. **It has not been compiled or run yet** (0.1.0 built and loaded fine). It was written without the game's files,
so expect a handful of compile errors on the first build and some behaviour to tune in game.
See "If the build fails" below.

What v1 does (full list in FEATURE_PLAN.md):

- Villagers wander the Meadows and Black Forest. Hire one with 50 coins, or by using 5 of one food on them.
- Up to 3 followers. Villagers working in a settlement don't count toward that.
- E opens their 8x4 pack. They wear the best armor, weapon and shield in it, eat up to 3 foods like you do, and drink healing meads when hurt.
- Shift+E cycles Follow / Wait / Work. J (while looking at one of yours) changes their job. G calls followers to you.
- Settlement banner (Hammer > Misc): marks a 30 m area. Workers stay inside it, use the chests in it, and fetch food from them.
- Jobs: Guard, Woodcutter, Miner, Gatherer, Stoker (fills smelters, kilns and fires and empties their output into chests).
- When one dies, their gear drops in a tombstone and they come back 10 minutes later at their banner (or near you).

New in version 2:

- **Trader:** stands by the banner. Press E to buy; what's for sale grows as you beat bosses (silver only after Bonemass, for example). Use an item on them to sell it: they offer a price for all you carry, and you use it again to accept. Every one you sell lowers the price of the next, down to nothing, and prices come back slowly over a few in-game days. Coins other players pay go into your chests.
- **Farmer:** harvests ripe crops in the settlement, replants them, and stores the harvest. Build a **field marker** (Hammer > Misc) and they also cultivate and plant that area on their own, with seeds from their pack or the chests.
- **Cook:** takes food off cooking stations and ovens before it burns, puts raw food from the chests on, fuels ovens and stores the cooked food.
- **Repairer:** press E on them to repair your gear (the settlement needs the right workbench or forge). They also repair gear in chests and fix damaged buildings.

- **Woodcutter (changed):** build a **forest marker** and they only fell trees inside it, then plant saplings there from seeds they've gathered. Without one, they work as before.

Use a seed on a field or forest marker to choose what grows there; press E on it to let the worker pick whatever there are most seeds for.

A working trader or repairer uses E for their service, so change their job with J when you want to open their pack.

Version 1 is still in its own folder (valheim-villager-mod). If you'd rather get version 1 building first, start there; every fix to version 1 also goes into this copy.

## 1. Install the game-side pieces (once)

You need BepInEx and Jötunn in the game, the same way you'd install any Thunderstore mod.

- Easiest: in r2modman (or Gale), make a profile and install **BepInExPack_Valheim** and **Jotunn**.
  Start the game once from that profile so BepInEx creates its folders.
- Remove or disable **Vikings for Hire** and **Offline Companions** in that profile while testing, so they don't fight over the same things.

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
cd valheim-villager-mod-v2/Villagers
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

The code uses many Valheim internals, and a few names were written from memory of the game's code. The most likely spots:

- `ConfigurationManagerAttributes` in VillagerConfig.cs: if it isn't found, add `using Jotunn.Configs;` or `using Jotunn.Utils;`, or copy BepInEx's standard `ConfigurationManagerAttributes` class into the project.
- Jötunn's `CreatureConfig` / `SpawnConfig` field names in VillagerPrefab.cs.
- Method signatures that changed in Valheim 1.0, such as `BaseAI.MoveTo`, `BaseAI.SetPatrolPointAt`, `SEMan.HaveStatusEffect`, `Smelter.GetFuel` / `GetQueueSize`, and `Inventory` overloads.
- `Container.m_rootObjectOverride` and `Player.m_customData`.
- Version 2 only: `ZNet.GetWorldUID`, `Player.HaveUniqueKey`, `ItemDrop.DropItem`, `TerrainOp.m_settings.m_paintCultivate`, `Plant.m_biome` / `m_needCultivatedGround` / `m_growRadius`, `Heightmap.IsCultivated`, `ZoneSystem.m_waterLevel`, the `wood_pole2` piece name, `StoreGui.SellItem`, `Trader.OnBought` / `OnSold`, `ItemData.m_shared.m_canBeReparied` (the game spells it that way), `Recipe.m_repairStation`, `CraftingStation.m_allStations`, `WearNTear.Repair`, `CookingStation.HaveDoneItem` and the cooking station's RPC names (`RPC_AddItem`, `RPC_RemoveDoneItem`, `RPC_AddFuel`).

If you paste me the build errors, I'll fix them. Another route: clone **JotunnModStub** (Valheim-Modding on GitHub), which finds the game
for you, and drop the `src` folder into it.

## 4. Test in game

Use a test world, and make a backup of your character and world first. Turn on the console (launch option `-console`) and run `devcommands`.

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
spawn biomes and chance, settlement radius, which items each job collects, what the trader sells (and after which boss), what they buy and how fast prices recover, the size of field and forest areas, and the J and G keys. On a server, the server's settings win.

### When a job doesn't work: the detailed log

1. In the config, under `[7 - Debug]`, set `DetailedLog = true` (or turn it on in the in-game config manager). It only affects your own game.
2. Play until the problem shows. Each working villager then writes lines like
   `[Villagers] [Astrid, Gatherer] nothing to pick: scan saw 412 colliders and 0 pickables within 30 m (...); 6 pickables are loaded in that area`
   to `BepInEx/LogOutput.log`: what it scanned, what it chose, where it gave up walking, failed pickups, and when it stops for a fight or hunger.
3. Stand next to a villager, press F5 and type `villager_debug`. It prints each villager within 15 m: mode, job, status, home banner, whether it's fighting, its food and its pack.
4. Send the whole `LogOutput.log`.

## Files

- `FEATURE_PLAN.md`: what's in v1, v2 and later.
- `Villagers/Villagers.csproj`: the project.
- `Villagers/src/`: the code. `Villager.cs` is the villager itself, `VillagerFood.cs` food and meads, `GearUtil.cs` equipping,
  `SettlementBanner.cs` the banner, `Respawner.cs` death and return, `TraderShop.cs` the shop window, `TraderMarket.cs` selling and falling prices, `AreaMarker.cs` field and forest markers, `PlantTable.cs` what the cultivator can plant, `RepairUtil.cs` repairs,
  `Jobs/` one file per job.

This is an original mod. It takes ideas from Vikings for Hire and Offline Companions but no code or assets.
