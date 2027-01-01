# NPC Villages (working name)

A Valheim mod that adds small villages you help grow. You find a struggling camp. It works out what it lacks most, asks you for what that one building takes, and builds it before your eyes. Later it makes those buildings better, two times over. There are four stages: Struggling, Fed, Safe, Thriving. In return it sells to you, sets shares aside, and in the end one of its people may join you. Along the way it's raided, asks you hard questions, sends you out on errands, trades with your home, and becomes a farming village, a village of smiths or a stronghold: you pick which.

It needs [Villagers](https://github.com/cts17/valheim-villager-mod) and Jötunn. The people in a village come from Villagers 1.7.0, and what you do for a village counts for your settlement's reputation from 1.11.0; with an older Villagers the villages still grow, but nobody lives in them.

NPC Villages is numbered 2.x and Villagers 1.x, so the two can't be mixed up. Both are on this branch: this mod in `npc-villages/`, Villagers 1.11.0 beside it.

**State of things:** 2.1.0 was built against the real game files, 2.2.0 not yet, and neither has been played. The `steading` village has finished buildings; its huts, storehouse, barn, watchtower and palisade are bare stand-ins. Names, amounts and prices are a first guess.

## Build it

Copy `NpcVillages/Environment.props.example` to `NpcVillages/Environment.props` and put your paths in it, or copy the `Environment.props` you use for Villagers. Then:

```
cd NpcVillages
dotnet build -c Release
```

`NpcVillages.dll` ends up in `bin/Release/net462`. It goes in `BepInEx/plugins`, on the server and on every player's PC. The rule tests need no game: `cd Tests/RulesTests` and `dotnet run`.

## Put your own buildings in

Everything a village is made of lies in `BepInEx/config/NpcVillages` after the first start:

- `steading.village`: the village for the finished buildings, and the kind new worlds get. Every line is explained in it.
- `meadows.village`: the kind from before 2.2.0, with small plots and bare boxes. Villages of it that stand already stay as they are; new worlds don't get it.
- `growing.village`: a small one to see a village build one by one, and lay out a field and a pasture. `test.village`: the smallest.
- `blueprints/`: the buildings.

**To add a level or a look, put your file in `blueprints/` under the right name.** The number is the level, what comes after it the look. For a steading:

| Files | There now | Where | Biggest, corner to corner |
|---|---|---|---|
| `house_1_...` | 4 looks, levels 1 and 2 | four plots inside | 16.5 m |
| `tavern_1_...` | 2 looks, levels 1 and 2 | inside, at the back | 18.5 m |
| `farm_1_...` | boars and crops, levels 1 and 2 | outside | 25 m |
| `church_1_...` | 2 looks, levels 1 and 2 | outside, on the way to Thriving | 24.5 m |
| `dock_1_...` | 2 looks, levels 1 and 2 | on the shore, on the way to Thriving | 28 m |
| `smithy_1_...` | 2 looks, levels 1 and 2 | outside, crafting path | 26.5 m |
| `guardhouse_1_...` | 2 looks, levels 1 and 2 | outside, fighting path | 26.5 m |
| `barn_1` | a stand-in | outside, farming path | 26.5 m |
| `palisade_1`, `watchtower_1`, `hut_1`, `storehouse_1` | stand-ins | inside | 55, 6, 5 and 8.5 m |

So `house_3_gable.blueprint` gives the gable house its third level. `tools/take_blueprints.py` is what brought the finished files in: it gives them these names and writes in each how deep it goes into the ground.

And for a `meadows` village, where only the files with exactly these names count for houses and the farm:

| File | Used for | Built | Biggest, corner to corner |
|---|---|---|---|
| `fire.blueprint` | the fire in the middle | there from the start | small |
| `hut.blueprint` | both huts | there from the start | 5 m (6 m for one of the two) |
| `storehouse.blueprint` | the storehouse | there from the start | 8.5 m |
| `farm.blueprint` | the farm building, outside the wall | on the way to Fed | 25 m |
| `field.blueprint` | the fenced field of villages from before 2.2.0 | no longer built | 14 m |
| `longhouse.blueprint` | where they cook and eat, with some beds | on the way to Fed | 13 m |
| `house.blueprint` | beds: as many houses as it takes | whenever it's crowded | 9 m to fit on 3 plots, 7 m for all 5 |
| `palisade.blueprint` | the wall round everything, with its gate | on the way to Safe | 55 m, a ring 25 m from the middle |
| `watchtower.blueprint` | the watchtower | on the way to Safe | 6 m |
| `hall.blueprint` | the big hall | on the way to Thriving | 17 m |
| `barn.blueprint` | the farming path's building | after that path is picked | 9 m |
| `workshop.blueprint` | the crafting path's building | after that path is picked | 9 m |
| `barracks.blueprint` | the fighting path's building | after that path is picked | 9 m |

Each is made once and can stand on several plots. The sizes are those of the plots in `meadows.village`: mark bigger ones and they go up. `npcv_save` says how big yours is. A building 8 m long and 4 m deep is 9 m from corner to corner. (`refuge.blueprint` is only used by village files from before 0.6.0.)

**Three levels of a building:** name them `house_1.blueprint`, `house_2.blueprint` and `house_3.blueprint`. That's all: they're found by their names, and nothing has to be written anywhere. The same goes for every building in the list but the fire.

- **Gaps are fine.** With only `house_1` and `house_2`, houses stop at level 2 until there's a `house_3`. With only `house_1` and `house_3`, they skip a level. A building without any such files stays as it is.
- **The stand-in goes away by itself:** the plain `house.blueprint` is only used as long as there's no `house_1`. Houses that stand already change with `npcv_rebuild house`, or when they get their next level.
- **More looks:** `house_1_stone`, `house_2_stone`, `house_1_turf` and so on. New houses take turns; one that gets better keeps its look if there's a file for it, else the next level's files take turns.
- **Size:** make the plot big enough for the biggest level from the start. A new building prefers a plot all its levels fit on. Where the next level doesn't fit, the building stays as it is. `npcv_levels` lists every file with its size, and which of them don't fit where.
- **Front:** save every level with its front facing north, or the house turns round when it gets better.
- **Beds and crops:** how many people a level has room for is the `gives beds` line in `steading.village`, not the beds in your file.

**Other names for a building's files:** `file cabin` and `file villa level 2` under `building house`.

**The file** is the `.blueprint` text format that PlanBuild and Infinity Hammer save. (`.vbuild` isn't read.)

**Easiest way to make one:** build it in the game, its front facing north, stand in the middle and type `npcv_save longhouse 10`. That saves every piece within 10 m as `longhouse.blueprint` (one that's there already is kept under another name) and says how big a plot it needs.

**Where it stands:**

- *Middle:* the middle of all its pieces, seen from above, comes on the middle of the plot (or the spot in a `build` line). Whatever origin the file has makes no difference.
- *Height:* its lowest piece comes to stand at ground level (to be exact: that piece's own middle point). A line `#Sink:0.3` at the top of the file puts it 30 cm deeper; `npcv_save` writes it for you. `sink 0.3` after `file longhouse`, or in a `build` line, does the same and goes before it.
- *Front:* the side that faced north when you saved it with `npcv_save` (the file's +z) looks the way the plot does. `turn 90` is a quarter clockwise from the village's front.

**Limits:**

- 3000 pieces for each building.
- Everything but the plots outside has to fit in the village: 28 m from the middle, 30 m at most (`radius`). What's outside lies within 72 m.
- Only pieces from a build menu. Pieces from other mods work if everyone has those mods. What's in chests, on signs and on stands isn't saved with it.

**For the people who work there:**

- *Farm:* young crops in it (carrots, turnips and so on, 50 at most) grow right where you planted them, beside what grows in the fields. Grown crops aren't saved by `npcv_save`, so save it while they're young.
- *Tavern or longhouse:* the cook goes to its cauldron, else a cooking station, else a fire, anywhere in it, as long as there's room to stand beside it. With none of those the cook stays at the fire in the middle.

**To see your change:** `npcv_reload`, then `npcv_rebuild longhouse` (or `house` for every house, or `all`) near the village. A building that already stands isn't touched otherwise. `npcv_spot` tells you the numbers for a `build` or `person` line at the place you're standing.

To send your files along with the mod itself, put them in `NpcVillages/starters` before you build it, and run the rule tests: they check that every building is there, fits in the village and doesn't stand in another.

## Fields and pastures

Make only the farm building. The village finds the ground, lays out the land and fences it.

**Where the farm stands:** outside the wall, on the nearest flat ground. It stays 1 m above the water, and at least 5 m from anything players built; it also keeps clear of wards, ruins, other villages and thick woods, and of the way to the village's front. When it finds no flat ground it takes rough ground and levels it under the building. With no ground at all there's no farm outside, and the village goes on without it.

**How much land:** so many square metres of field for everyone who lives there, and 30 for each animal. In a steading that's 12, 16 and 20 for levels 1, 2 and 3, with 3, 4 and 6 boars. One piece is 42 to 170 square metres, all fields together 400 at most, in at most 4 fields and 3 pastures. More is laid out as people come and the farm gets better. What's there stays where it is. The `fields` and `pasture` lines under `building farm` change all this.

**Gates in your farm file:**

- **A fence gate in the outer edge** is where land begins, its fence joined to your building. The farm is turned so that its gates face good ground.
- **A young crop within 3 m of that gate** makes it a field, and that's what grows there. Without one it's a pasture.
- **A yard with one gate of its own** stays your own yard: no land begins at it. Animals graze in it, or the crops you planted in it grow.
- **No such gates:** the land lies close by, with an opening or a gate of its own. The four finished farms are like this.
- **Levels:** keep the gates in the same place in every level. Where one moves, the fence is made to fit again.

**What it's like:** the ground isn't levelled. Fences and crops follow the slope. Crops and animals are only to look at: nobody can pick, tame or kill them, and the harvest comes with the shares. The farmer works all the fields by day. Nobody can build on the land.

`npcv_land` says where everything lies and how big it is. `npcv_land again` has it look for new ground. A village that had a field inside its wall before 2.2.0 keeps it.

**In village files:** `plot farmland outside size 25 for farm` is a place outside; any building can have one. `plot landing shore size 28 for dock` is one on the water's edge: the front of the file to the water, its piles in it. A village without a shore within 72 m never asks for a dock.

## How a village grows

1. **It counts what it lacks.** Each building gives something: a house 4 beds, the farm food, the palisade safety. Everyone who lives there needs a bed and half a helping of food, and each stage wants something more, such as a kitchen or a hall.
2. **It picks the worst of it,** then the building that does most about that, and the smallest free plot it fits on. Once picked it stays picked, so you never carry wood home for nothing.
3. **It asks for that building only,** 40 wood for the farm, say. The window says what they want to build, why, and what's still missing.
4. **They build it** in a third of a day to a day. Poles mark the corners, wood and stone lie ready, and it goes up piece by piece from the ground, with its beds and tables at the end. Two villagers hammer at it by day. It goes on by the clock while you're away, and is brought up to date when you're back.
5. **The next stage begins** when nothing it wants is missing any more and you've brought what the stage itself asks for (food, hides, the creatures cleared). People, shop, shares, raids and paths go by the stages, as before.

It goes on after the last stage: take in refugees and there aren't enough beds, so they ask for one more house. When all plots are full it stops asking.

They cut down trees and bushes on a plot themselves before they start. Where a player has built on it, they take another plot.

**Plots.** Stand where the middle of the building should be, look the way its front should, and type `npcv_plot <name>`. That writes a line in the village's file, for every village of that kind. Without a size it takes what room there is, 12 m at most; `npcv_plot north 9` makes it 9 m across, and `npcv_plot north 9 for house` keeps it for houses. The same name again moves it. `npcv_plots` shows them all on the ground. A building that stands already moves along only with `npcv_rebuild`.

**Needs, buildings and plots are lines in the village file,** all explained in `steading.village`; `growing.village` is the shortest example. Names of needs are yours to make up. A `build` line in a stage still works as it always did: that building is simply there when the stage begins, all at once, at its own spot.

## How a building gets better

1. **A stage opens the next level.** Every building starts at its lowest level. From Safe on they can get to level 2, from Thriving on to level 3. (`level 2` in a stage changes that.)
2. **Only when nothing else is missing** does the village ask for a better building, and the next stage never waits for it. When it does come to lack something, a new building goes first. What you brought is kept and counts for that one too, where it's the same thing.
3. **The lowest goes first,** then the one that has stood longest, one at a time. The window says which, and asks for its goods as for a new one.
4. **They take the old one down,** roof first, in the first fifth of the time. Then the better one goes up in the same place, from the ground. It takes as long as building a new one.

While it's down: its people stay and its beds still count, so nobody leaves and no extra house is asked for. The cook goes to the fire in the middle, the farmer works the land. A chest with things in it stays where it stands, and is cleared away once it's empty and the work is done. Nothing of the old building is kept for the new one.

What a level takes and gives is in the village file. In a steading a level 2 house takes 15 core wood and 30 stone, a level 3 house takes 25 fine wood and 10 bronze nails and sleeps 5 in place of 4. Where a file says nothing, level 2 takes twice what the building itself does, and level 3 three times.

Something a player built too close to it: the village leaves that building be and takes the next one.

## What happens in a village

All of it is written in `steading.village`, texts and amounts too, and explained there line by line. Each has its own setting. The small test village has none of it.

- **Work:** by day the farmer tends the field, the cook cooks and, near water, a fisherman fishes. It's for show: what they make (carrots, a stew, fish) comes with each share by the clock, and never counts for the village's next stage. They stop for raids, feasts and the night; the farmer and the fisherman for thunder too. The crops can't be picked. Seeing them at it takes the newest build of Villagers 1.7.0; without it they just live there and their goods still come.
- **Raids** (`Raids`): from Fed on, every 4 days or so, but only after a player has been there for a minute and a half. There's a warning first. Raiders who reach the middle of the village start to take things; its guards, your companions and you can stop them. Win, and a share is put aside for you. Lose, and it costs the village one share that waits, or half a day. It's never lost and never falls back. If everyone leaves, the raid is over and costs nothing.
- **Requests** (`Requests`): the elder asks you something, and every answer costs something. It waits for your answer as long as it takes. There are eight. Some come to something only days later: shares or the shop change for good, or people leave for a while and the shop is closed or the gate unguarded.
- **Winter:** with Villagers 1.11.0, its `SettlementWinter` and the Seasons mod, two more requests come in winter, for firewood and for food.
- **Paths** (`Paths`): at Thriving you pick farming, crafting or fighting, for good. The path asks for a last delivery and then brings its own building, two people, goods in the shop, shares, supply route and who may join you.
- **Errands** (`Errands`): eight, with the creatures to clear before Safe: find someone who's missing, walk someone to the village, bring back what was stolen, search for lost herbs, carry something you can't run with, hold a place while creatures keep coming, or light fires at night that have to burn together. All within about 100 m, so that the village stays loaded. If the one you're after dies, no harm is done and it may come up again.
- **Goodwill:** answers, errands, feasts and raids you win move it, between -10 and 10. Each point makes prices 3% lower or higher.
- **Reputation:** with Villagers 1.11.0 and its `SettlementReputation`, a finished delivery, an errand or a request paid for with goods gives your settlement nearest the village 5 reputation. The amount and the season's limit are settings of Villagers.
- **Supply route** (`SupplyRoutes`), from Safe on: agree on one in the village, then build a supply crate at home (hammer, Misc, 10 wood). Put in what a trip takes; the cart brings the goods to the crate. It goes by the clock and nobody is seen on the road, so it needs no ship, no road and nobody at either end. Two days a trip and half a day more for each kilometre; at most five trips are caught up on when you come home. Each player can have one route with each village. Taking the crate down gives back what the last trip was paid with, then you can agree on a new one.
- **Villagers on loan** (`Loans`): have a companion wait inside the village. That's all it is: they stay yours, with all they carry, and the village only counts them. Each of them makes building and shares go a tenth quicker, three at most, and they fight in raids. Take them along again whenever you like. They eat from their own pack.
- **Feasts** (`Feasts`), from Fed on: bring what it takes and everyone comes to the fire. Whoever stays the three minutes sets out rested, and your own villagers who are there are happier for days.

Requests and errands take turns: a new one, then one that was there before, and never the same twice in a row.

**Coming from an earlier version:** a `meadows.village` you never changed is brought up to date by itself. One you changed stays as it is: rename it, start the game once, and copy over what you want from the new one. Villages that stand already keep everything they have: each building of 0.5.0 counts as one of the new ones, on the plot where it stands, and goods you had brought go to the next building. An old village at its last stage may ask for a house or two, if there are more people than beds.

A `meadows.village` you did change still works, and grows a whole stage at a time as before. Buildings you saved with `npcv_save` work as they are.

## Commands

Press F5; you have to be an admin or the host.

| Command | What it does |
|---|---|
| `npcv_place steading` / `growing` / `meadows` / `test` | sets a village down where you stand; add `clear` to take trees, bushes and rocks away first. Not within 15 m of anything players built |
| `npcv_status` | what the nearest village has, needs and is doing |
| `npcv_fill` | it gets everything it asks for |
| `npcv_skip` | one step on: the next building stands, or the next stage begins. `npcv_skip stage` goes all the way to the next stage |
| `npcv_build <building> [plot]` | they build that now, needed or not, for nothing, and are done in a minute |
| `npcv_upgrade <building> [level]` | they make that one better now, for nothing and at any stage, and are done in a minute. `npcv_upgrade house 1` takes it back |
| `npcv_levels` | which files there are for each level, how big they are, and where one doesn't fit |
| `npcv_plot <name> [metres] [for <building> ...]` | marks a plot where you stand, in the village's file; `npcv_plot remove <name>` takes one out (host or single player) |
| `npcv_land` | where the farm, its fields and its pastures lie and how big they are. `npcv_land again` gives up what's laid out and looks for new ground |
| `npcv_plots` | shows the plots on the ground, or hides them |
| `npcv_speed` | measures for half a minute what the game's checks on village buildings cost, and how many pieces went up in one frame |
| `npcv_now raid` / `request` / `errand` / `feast` / `share` | that comes now instead of in some days |
| `npcv_now <name>` | that request or errand, whatever the stage: `refugees`, `caught_raider`, `empty_stores`, `sick_trader`, `old_field`, `peddler`, `new_trader`, `neighbours`, `cold_hearth`, `thin_soup`; `lost_scout`, `settler`, `stolen_seed`, `spilled_herbs`, `hot_stew`, `old_graves`, `signal_fires`, and `clear` for the creatures before Safe |
| `npcv_now work` | the workers work for five minutes, whatever the hour and the weather; what grows is ripe, and water is looked for again |
| `npcv_now later` | what an earlier answer set going comes to something now, and who's away comes back |
| `npcv_rebuild <building>` (`house.east`, or `house` for all of them) / `all` | takes a building down and builds it again from its file |
| `npcv_reload` | reads the files again and sends them to everyone (host or single player; on a dedicated server, restart it) |
| `npcv_save <name> <radius>` | saves what you built as a building file |
| `npcv_spot` | where you stand, as a village file writes it |
| `npcv_remove yes` | takes the nearest village away; chests with things in them stay |

## Villages in the world

A new world gets 3 steadings, at least 300 m from the start and 600 m from each other (`VillagesPerWorld`). A world that exists already gets none by itself: use `npcv_place`, or the Upgrade World mod to add the location `NPCV_steading`.

## Good to know

- In a game with others, the server's files and settings count for everyone.
- The settings are in `BepInEx/config/npcvillages.valheim.cfg`. `AmountFactor` 0.1 and `WaitFactor` 0 make testing quick.
- Players can't build inside a village (`NoBuildingInside`). A village's own pieces can never be taken down. Digging with a pickaxe isn't stopped.
- **Speed:** the game's rain and support checks are left out for a village's buildings (they can't come to harm anyway), unless `BuildingsCanBreak` is on. `PiecesPerFrame` counts for all villages in a game together. A village never has more buildings than plots.
- A village only does things while someone is near. Its waiting time goes on without you.
- **Taking the mod out:** the buildings stay as ordinary pieces, but the villages themselves are lost for good as soon as the game loads their place without the mod: what they had, what they needed, and the no-building rule. Keep a copy of the world first. Its people stay where they are as long as Villagers is there. Supply crates are lost with what's in them: empty them first.

## How it's put together

`NpcVillages/src/Rules` holds everything that counts and decides, without the game, and `Tests/RulesTests` tests it. Around it: `VillageMarker` (one object in the middle of each village holds all it remembers; the game that owns it runs the village; `.Build`, `.Grow`, `.People`, `.Job`, `.Life` and `.Work` are its parts), `SupplyCrate`, `Deliveries` (a player's side of handing something over), `VillagersLink` (everything that touches Villagers), `VillageFiles`, `Ground`, `MarkerPrefab`, `VillageWindow`, `Commands`, `Patches`.
