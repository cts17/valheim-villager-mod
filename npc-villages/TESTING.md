# Testing NPC Villages 2.2.0

## 0. New in 2.2.0: the house that grows

Use a new world or a copy. You need open, flat ground about 80 m across, and nothing else for it: nobody lives in this village.

1. Press F5 and type `npcv_housecheck`. After some seconds it says how many of the 54 houses pass. The list is in `BepInEx/config/NpcVillages/house-check.txt`.
2. `npcv_place houses clear`, and step back 40 m. A fire comes up in the middle.
3. `npcv_skip`, four times, each time once the last house stands. Three big plots and a small one get a cottage. Walk into each: the door opens, no jumping, the fire burns and the smoke gets out.
4. Put something in a chest that stands beside a bed. Then `npcv_upgrade house.north`, and watch for a minute from the front. It should build on to the house, never take it down: the beds, the fire and the door don't move.
5. `npcv_upgrade house.north` again: the side room. Look for a gap in the roof where the two meet, and walk in. The chest you used may be in the way of the side room: it stays until it's empty.
6. `npcv_upgrade plainshouse.west`, twice: first the porch and the side room, then darkwood, crystal and a new roof.
7. Leave the game while one is growing and come back: it goes on, with nothing twice. `npcv_status` counts the pieces.
8. Walk 300 m off while one is growing, come back after two minutes: it's finished.
9. `npcv_upgrade house.north 1` takes it back to the cottage, by the same way.

Send me `LogOutput.log` and `house-check.txt`, and a picture of anything that looks wrong.

Use a copy of a world, or a new one. Nothing here has run in the game yet. If you want to start with less, 0.1.0 has the same first test and little else. Use one version at a time.

## 1. Build both mods

Villagers 1.11.0, in your Villagers repository:

```
git fetch origin claude/villagers-year-1-11-jt7hf6
git switch claude/villagers-year-1-11-jt7hf6
cd Villagers
dotnet build -c Release
```

This mod, from the folder this file is in (your Villagers `Environment.props` has the right paths; without one, the defaults are used):

```
cp /path/to/valheim-villager-mod/Villagers/Environment.props NpcVillages/
cd NpcVillages
dotnet build -c Release
```

Put `NpcVillages/bin/Release/net462/NpcVillages.dll` in the profile's `BepInEx/plugins`. The log should say "NPC Villages 2.1.0 loaded" and "People come from Villagers 1.11.0". If it names an earlier Villagers, the wrong branch was built: that one gives no reputation and no winter requests.

## 2. The first small test (one camp, one delivery, one longhouse)

This one works with the Villagers you have now as well: nobody lives in the test camp.

1. On open, fairly flat ground, press F5 and type `npcv_place test clear`. Step back 15 m.
2. Within half a minute the ground is flat and a fire and a hut stand there, with a signpost near the middle.
3. Try to build inside with the hammer. It should be refused.
4. Take 20 wood and 10 cooked boar or deer meat. Press E on the signpost and give it part of the wood, then the rest and the meat. Check that exactly that much leaves your pack.
5. About a minute later the longhouse goes up.
6. Log out **while it's being built** (setting `PiecesPerFrame` to 1 makes that easier) and come back: it's finished, and `npcv_status` counts no more pieces than the building has.

If something doesn't happen, `npcv_status` usually says why. Otherwise send me `BepInEx/LogOutput.log`.

## 3. What's new in 2.0.0: one building at a time

Works with the Villagers you have now too, but then nobody is seen building.

1. `npcv_place growing clear` on flat ground, and step back 25 m. A fire and a hut come up, then a message says they want to build a house.
2. E on the post: it should say why ("There aren't enough beds") and ask for 10 wood only. Give 4, then 6.
3. Watch it for a minute and a half: poles at the corners, a pile of wood, then floor, walls, roof, and the bed last. The poles and the pile go. Does it look like a building site, or silly?
4. It asks for the next one: a second house (6 beds), then the field, then the longhouse. The stage's name on the post changes after the second house.
5. Walk off 300 m while one is half up, and come back after half a minute: it catches up to where it should be. Then leave the game and come back: it goes on from there, with nothing twice. `npcv_status` counts the pieces.
6. **Mark a plot:** `npcv_plots` shows them. Stand on a free spot, look where the front should go, and type `npcv_plot mine`. Then `npcv_build house mine`: does it stand where you stood, its front the way you looked? Look for the new line in `growing.village`.
7. **Your own house:** save one with `npcv_save house 8`, `npcv_reload`, `npcv_rebuild house`: both houses should change.
8. **Speed:** turn off VSync and any frame limit, look at a grown village and type `npcv_speed`. It prints the time for each frame with the game's checks and without. Send me that line. A bare village has few pieces: your own buildings will show it better. `npcv_place meadows clear` and three times `npcv_skip stage` gives a bigger one.
9. **One limit:** `npcv_speed` also says the most pieces that went up in one frame, all villages together. That may never be more than `PiecesPerFrame` (8), also with a second village 90 m off that builds at the same moment.
10. A tree on a plot is cut down when they start. (Place one without `clear` in a light wood.)
11. **An old village:** in a copy of a world with a 0.5.0 village, nothing should move, come down or be built twice. `npcv_status` lists its buildings by their old names.

## 4. New in 2.1.0: buildings that get better

First with the small test village, then with your own files.

1. `npcv_place growing clear`, then `npcv_skip` until two cabins, the field and the longhouse stand. `npcv_status` lists the level of each.
2. E on the post: "They'd like to make the house better", with what it takes. Give it (or `npcv_fill`).
3. Watch: the roof goes first, then the walls and the floor. Then the better cabin comes up in the same place, its door on the same side. It takes a minute and a half.
4. Put something in a chest inside one of them (place a chest in your own copy and save it with `npcv_save`), then `npcv_upgrade house`. The chest and your things stay. Empty it: it's gone after the next upgrade, or when you come back to the village.
5. Walk off 300 m while the old one is coming down, and come back later: the new one stands, with nothing of the old one in it. Once more, and leave the game halfway.
6. Let both get to level 3. Then it should ask for nothing more.
7. **Your own files:** put `house_1.blueprint` and `house_2.blueprint` in `BepInEx/config/NpcVillages/blueprints`, and type `npcv_reload`, then `npcv_levels`. It names the files with their sizes, and says which are too big for where. Send me that text if something doesn't fit.
8. `npcv_place meadows clear`, `npcv_skip stage`, then `npcv_upgrade house` beside a house. `npcv_upgrade house 1` takes it back. Does it look right, and does the game stutter with a building of 2,000 pieces?
9. **People:** while a house with people in it is down, do they stay around, and not stand inside the new walls?
10. **An old village:** in a copy of a world with a 2.0 village, nothing moves by itself. It may now ask for a better hut. `npcv_rebuild house` puts your `house_1` in place of the stand-in.

## 5. The whole village

1. `npcv_place meadows clear`, on another flat place at least 80 m away. An elder, a cook and two villagers should come once the huts stand.
2. E on the elder opens the village's window. `npcv_fill` and `npcv_skip` move it on without the goods.
3. Fed: buy something from the trader by day. (`npcv_skip stage` takes you there.) Watch the two villagers from the huts walk to the next building site with hammers.
4. Before Safe: take the errand and find the greylings where it says. The window counts them down.
5. Safe: the wall, the tower and two guards.
6. After two days in the game a share waits in the window.
7. Take the refugees in (`npcv_now refugees`). With more people than beds, they ask for a house next.

## 6. Raids, paths and ties

`npcv_now` brings each of these on at once. Do them in the village from part 5.

1. **Raid:** at Fed or later, `npcv_now raid`, and wait near the middle until the warning. Watch whether the raiders really walk in, whether the guards fight them, and whether the window counts what they take. Win one and see that a share is added. Then run off 100 m from the next one: it should end without costing anything.
2. **Request:** `npcv_now request`, then E on the elder. Try an answer you haven't got the goods for (no button), then one you have. Check your pack. Taking the refugees in should bring one more villager.
3. **Errands:** `npcv_now errand`, or one by its name.
   - `lost_scout`: drive off the greylings, press E on them, and see whether they walk home alone.
   - `settler`: press E and walk back. Do they keep up, also when you run ahead?
   - `stolen_seed`: press E on the chest after the thieves are dead and walk into the village. Try it once more and die on the way: it should be back where it was.
4. **Path:** at Thriving, pick one in the window. It asks for its own building first. When that stands and its delivery is in (or `npcv_skip stage`), its people and shop goods come. E on the one who offers to join lets you take them along, once.
5. **Supply route:** agree on one, build the crate at home, put in 10 cooked meat, and sleep a few nights. Point at the crate to see how it's doing. Then log out while the cart is away and come back: nothing lost, nothing twice.
6. **Loan:** tell a companion to wait inside the village. Within ten seconds the window says they're helping. Restart the game, and take them along again: same villager, same gear.
7. **Feast:** needs 5 cooked deer meat and 5 honey. The people come to the fire, and after three minutes you're rested.
8. Turn one setting off, `Raids` for example, and see that it's gone.

## 7. The requests and errands from 0.3.0

Bring any one on with `npcv_now` and its name, at any stage. An errand that's under way has to be finished first; a request takes the place of the one that's open. For the requests, `devcommands` and `spawn` give you the goods, and `npcv_now share` a share.

Requests:

1. `old_field`: let it rest (takes two shares). The window should say when it comes to something. `npcv_now later`: a message, and carrots in every share from then on.
2. `peddler`: give him 60 coins, then `npcv_now later`: 60 coins and 4 amber are set aside. Next time send him off: `npcv_status` should show a raid within a day and a half.
3. `new_trader`: let them go. Within ten seconds the trader is gone and nobody sells. `npcv_now later`: a new face at the stall, with amber and fire arrows.
4. `neighbours`: send the guards. Both leave, and a raid comes within a day. `npcv_now later`: two guards are back, with something set aside.

Errands:

5. `spilled_herbs`: the window says about where. Can you find five small chests in the grass, or is it a chore? The window and each chest count them.
6. `hot_stew`: take it in the window, then walk. Try running: a warning, and then it's spilled and waits in the village again. Is 60 seconds fair with two greylings on the way?
7. `old_graves`: E on the post out there. They should come three times in two minutes and head for you. Walk off for 20 seconds: it starts over.
8. `signal_fires` (after dark): the window lists three places. Do the flames show, does something come at each fire, and is 90 seconds enough to get all three to burn?
9. Restart the game in the middle of one of them, and look whether it goes on: what you found stays found.
10. Play on for a while without `npcv_now`. The same one shouldn't come twice in a row.

## 8. From 0.4.0: the farmer, the cook and the fisherman

Use a meadows village at Fed or later, set down within 60 m of a lake or the sea. `npcv_now work` makes them work for five minutes whatever the hour, and `npcv_status` says where each of them is.

If your config folder still has the longhouse from an earlier version, delete `blueprints/longhouse.blueprint` first: the new one has a fire and a cauldron.

1. **Farmer:** goes from plant to plant in the field and small plants come up behind them. Type `npcv_now work` again once all are sown: the crops are ripe and get brought in. Try to pick one yourself: you can't.
2. **Cook:** stands at the fire in the camp, and in the longhouse once that stands. Do they get round the table and beds?
3. **Fisherman:** walks out to the shore and stands there with a rod. If they stop at the wall or a cliff, tell me where; after two minutes they should try another spot.
4. **A share:** `npcv_now share`, then take it. It should hold 2 carrots, a deer stew and 3 raw fish on top of the rest, and the bar for the next stage shouldn't move.
5. **A raid** while they're out (`npcv_now raid`): all three stop and go home.
6. **An enemy** near the fisherman: they should see it and react, not go on fishing.
7. **A village without water:** nobody fishes, no fish in the shop, and the window looks as before.
8. Let one of them die: the window no longer counts them, and someone new comes after three days.

## 9. From 0.5.0: neighbours

Turn on `SettlementReputation` in Villagers first, and have a settlement stone of your own somewhere. The settlement's Tier page shows its reputation.

1. **A delivery:** give a village part of the wood for its next building. Nothing happens. Give the rest of what that takes: a line at the top left says your settlement got 5 reputation. Go home and check the number.
2. **An errand:** `npcv_now lost_scout`, find them: 5 more. The same for a request you pay for with goods.
3. **Two settlements:** the one nearest the village gets it, also when nobody is there.
4. **The limit:** go on until the season's 40 are reached. It says so and gives no more.
5. **Reputation off:** the same deliveries give nothing, and nothing is said about it.
6. **Winter:** with `SettlementWinter` and Seasons on, in winter, `npcv_now request` a few times. Every other one is about firewood or food. Leave one open until spring: it goes a minute after you're there.

## 10. With someone else

1. Both bring wood at the same moment. Together no more is taken than the village needs.
2. Both open the elder's request and give different answers at the same moment. One counts; the other keeps their goods.
3. Split up for `spilled_herbs` and `signal_fires`: what each of you finds or lights counts for both.
4. One takes the stew and logs out: it waits in the village again.
5. Both look at the field: the same crops in the same places.
6. One starts a delivery while the other, who was there first, logs out. Nothing is lost, and nothing is built twice.
7. Both watch a building go up: the same pieces at the same time. Then the one who was there first leaves: it goes on for the other.

## 11. A new world

Make one and look for a village: the map doesn't show them, so fly round with `debugmode`, or use Upgrade World's or another mod's location finder for `NPCV_meadows`.

## 2.0.1: the fixes

1. **Blocked plots:** set `NoBuildingInside` off. In a `growing` village put a wall on every plot a house could go on, then deliver what it asks. It should stay at its stage, with a line in the window that says something stands in the way. Take the walls down: within a minute it picks a plot. From Safe on it may ask to make another building better meanwhile: it should say so once, not every minute.
2. **One route:** build a supply crate, then agree on a route with the same village again. It should say you have one. Take the crate down and ask again: now it's agreed. Try it on the dedicated server too, with your crate far from the village.
3. **Errand creatures:** `npcv_now old_graves` and `npcv_now signal_fires`. Finish each with some creatures still alive: they should be gone at once.
4. **Hammer:** with `NoBuildingInside` off, try to take down a village's wall. It should refuse.
5. **Placing:** `npcv_place growing` beside your own house should refuse.
6. **Two players:** one stands in the village, the other walks up, the first leaves. Kill one of its people right after. Goods delivered just before must still be counted.

# What I took for granted about the game

- `Player.CheckCanRemovePiece`, `Piece.DropResources` and `DropOnDestroyed.OnDestroyed` are asked for every piece that's taken down or broken. All three exist in the current game; that they're used this way is not tested.

The code was checked against the game's public code from before 1.0 and against what Villagers 1.6.0 already uses. These parts are neither used by Villagers nor seen in 1.0:

- The hoe's own object (`TerrainOp`) can be made from code to level and paint the ground. If not, the village is built on the ground as it is and the log says so.
- The game still asks `IsInsideNoBuildLocation` before you build or take something down.
- `WearNTear.ApplyDamage` still handles all wear and damage to buildings.
- `Fireplace.Awake` is still there, to keep the village's fires burning.
- Jötunn's locations take a place that holds nothing but one saved object.
- Creatures told to stay round the village's middle walk there and fight whom they meet (raids). Villagers sends its own people home the same way.
- A chest's `GetHoverText`, for the words on the supply crate, and `WearNTear.m_onDestroyed`, for what it gives back when it's taken down.
- A villager who follows a player with the game's own way of following keeps up well enough for an escort.
- A player's `IsRunning` and `IsSwimming`, for the stew; the fire pit's flame can be shown on its own, for the signal fires (if not, the text on each fire still says whether it burns).
- A villager's hand shows what's saved there (`ZDOVars.s_rightItem`), and the tools' own swings play without hitting anything. If not, they stand at their work with empty hands.
- A young crop's looks (`Plant.m_healthy`) and the grown one's can be copied without what makes them grow or be picked.
- `WearNTear.UpdateWear` and `WearNTear.UpdateCover` are the game's rain and support checks. If one has another name now, the log names it, the checks go on and nothing else changes. No gain is measured yet: that's what `npcv_speed` is for.
- A piece's own sound when it's set down (`Piece.m_placeEffect`) can be played for a village's too.
- `wood_pole`, `wood_stack` and `stone_pile` for the building site. One that isn't there is left out.
- A piece knows whether it's furniture (`Piece.m_category`): those go in last.
- The meeting points of roofs and walls in the stand-ins; they may look off.

# Not in it

- Other biomes than the Meadows: you left those out. The files allow them.
- Sailing and crews on trips, until the sailing work is done. The supply route has no cart or carter you can see.
- One count of all far villages at once, as numbers. A village still only runs while someone is near.
- A limit on how many people are shown.
- Errands further off than about 100 m: the village has to stay loaded to keep count.
- Feeding a villager on loan. They eat what's in their own pack.
- Villages don't use Villagers' own houses, jobs or settlement. The farmer, the cook and the fisherman are seen at work, but fetch and carry nothing. The others stroll round their own spot, and guards fight.
- Digging inside a village isn't stopped.
- An icon, and a Thunderstore package.

# Still to choose (what it does now)

From 0.1.0:

1. **Stages:** three after the camp as you find it, then a path (the files can have any number).
2. **Shrinking:** a village never goes back a stage.
3. **Breaking its buildings:** can't be done (`BuildingsCanBreak`).
4. **Its people dying:** they can, and someone new comes after 3 days (`PeopleCanDie`, `ReplaceDays`).
5. **Shares:** one pot; whoever comes first takes it. Rewards for errands and answers go in the same pot.
6. **How many:** 3 in each new world (`VillagesPerWorld`).
7. **The last reward:** one villager offers to join a player, once (`SomeoneMayJoin`). With paths on, the path says who.

From 0.2.0:

8. **How often:** raids every 4 days, requests every 3, errands every 2, feasts every 6. The list is twice as long now, but they don't come more often. Is that too much for one village, or too little?
9. **Changing a path:** can't be done.
10. **Goodwill:** only moves prices, up to 30% either way.
11. **Supply route:** a plain trade for goods you leave in the crate, one route for each player with each village (from 2.0.1).
12. **The loan:** just a tenth quicker for each villager, without a wage or a gift for lending them.

From 0.3.0:

13. **What the new answers cost:** 2 shares or 20 bone fragments for the field, 60 coins for the peddler, 80 coins to keep the trader, two days without guards or one share for the neighbours. All first guesses.
14. **How hard the clocks are:** 60 seconds for the stew, two minutes at the graves, 90 seconds for each fire. They're the `seconds` lines in `meadows.village`.

From 0.4.0:

15. **What they make for each share:** 2 carrots, 1 deer stew, 3 raw fish. The shop has 5 times 3 raw fish for 15 and 5 cooked fish for 10 a day.
16. **How far the fisherman goes:** 60 m from the middle, 80 at most (`far`).

From 2.0.0:

17. **Stages:** kept. A stage begins when the buildings it wants stand and its own delivery is in, without another day's wait.
18. **Who picks the next building:** the village, always. You can't choose, and it doesn't change its mind once it has asked.
19. **What each building takes:** field 30 wood; house 40 wood, 10 stone; longhouse 70 wood, 10 resin; palisade 60 wood, 40 stone; watchtower 30 wood, 20 stone; hall 40 core wood, 30 stone; barn 20 core wood; workshop 20 core wood, 20 stone; barracks 20 core wood. Together a bit more than before.
20. **How long:** field and watchtower a third of a day, house 0.4, longhouse 0.6, palisade 0.8, hall a day. A day is half an hour.
21. **How many people to a house:** 3 beds. A full village of 16 needs 3 houses beside the longhouse and huts; there are 5 plots for them.
22. **Goods without you:** none. A village never gathers its own wood, so it only grows when someone helps.

From 2.1.0:

23. **When:** level 2 from Safe on, level 3 from Thriving on. Only when nothing else is missing, and a stage never waits for it.
24. **Which one:** the village picks: the lowest level first, then the one that has stood longest.
25. **What it takes:** level 2 mostly core wood and stone, level 3 fine wood, bronze nails and stone. First guesses, in `meadows.village`.
26. **What it gives:** more beds in houses, huts and the longhouse (a house 3, 4, 5), and more food from the field. The others only look better.
27. **The swap:** the whole old building comes down and the whole new one goes up, as your two files may have nothing in common. People stay and their beds count all the while.
28. **The fire in the middle** has no levels.
