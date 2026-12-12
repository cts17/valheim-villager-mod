# Villagers (working name) – a Valheim NPC mod

Hire wandering Vikings, give them food, armor and a pack, and put them to work in your own settlement.

This is **version 0.60.0**: a fresh copy of 0.2.1 carrying **all 10 phases of the new design** (server groundwork, brain and mover, jobs v3, houses and daily routine, crafting and trade, combat and guards, catch-up while away, the settlement panel, the companion wheel, route memory),
with the panel and the wheel redrawn in Valheim's own look in 0.13.0, a trade window like Haldor's in 0.14.0,
followers who come through portals and dungeon doors and ride your ship in 0.15.0,
roads between settlements and detours round trouble spots in 0.16.0, and rolls, healing and tank pulls across games in 0.17.0.
Versions 0.1.1 and 0.2.1 are untouched in their own folders.

0.3.1 adds the seven build fixes from the 0.2.1 build that compiled and loaded on Valheim l-1.0.32 with Jötunn 2.30.3
(the copy in the GitHub repo cts17/valheim-villager-mod). So everything that came over from 0.2.1 should now build.
0.3.2 makes who runs each villager dynamic, so your PC can share the load with the server (see the first point below).
0.4.0 adds phase 2, 0.5.0 phase 3, 0.6.0 phase 4 and 0.7.0 phase 5, all written before phase 1 was tested.
0.7.1 has the fixes from the first play of 0.7.0 (see "What 0.7.1 fixes"). If something breaks, the snapshots
`valheim-villager-mod-v3-0.3.2.zip`, `-0.4.0.zip`, `-0.5.0.zip`, `-0.6.0.zip` and `-0.7.0.zip` sit next to this one, so you can tell which phase it came from.
0.7.0 compiled after one fix (the Shift check in `Plugin.cs` now uses the game's `ZInput`, which 0.7.1 includes).
0.8.0 adds phase 6 and 0.9.0 phase 7, both on top of 0.7.1. To go back, `valheim-villager-mod-v3-0.7.1.zip` is the 0.7.1 copy and
`valheim-villager-mod-v3-0.8.0.zip` is phase 6 alone.
0.10.0 adds phase 8 (the settlement panel), 0.11.0 phase 9 (the companion wheel) and 0.12.0 phase 10 (route memory), on top of 0.9.0.
`valheim-villager-mod-v3-0.9.0.zip` is the copy to go back to; `-0.10.0.zip` and `-0.11.0.zip` stop after phases 8 and 9.
0.12.0 built and ran; the panel and wheel worked but looked rough. 0.13.0 changes only how they look (see below);
`valheim-villager-mod-v3-0.12.0.zip` is the copy to go back to.
0.14.0 adds a trade window like Haldor's, with buying and selling, and keeps the trader's stock inside the ages you've reached.
`valheim-villager-mod-v3-0.13.0.zip` is the copy to go back to.
0.15.0 brings your followers through portals and dungeon doors and onto your ship. `valheim-villager-mod-v3-0.14.0.zip` is the copy to go back to.
0.16.0 adds roads between settlements and steers villagers round trouble spots. `valheim-villager-mod-v3-0.15.0.zip` is the copy to go back to.
0.17.0 finishes phase 6's later list (rolling out of the way, healing and tank pulls that reach other players' games).
`valheim-villager-mod-v3-0.16.0.zip` is the copy to go back to.
**0.13.0 to 0.17.0 are not compiled or run yet.** The new names they use are listed under "If the build fails".
0.17.1 compiles against Valheim and Jötunn (three build fixes) and fixes two multiplayer problems; it has not been run in game yet.
0.17.2 makes armor work on villagers (after the first play of 0.17.1, where villagers in bronze were one-shot by Eikthyr).
`valheim-villager-mod-v3-0.17.1.zip` (your GitHub build) is the copy to go back to.
0.18.0 gives each trader one biome and moves what traders sell and buy into their own file, `villagers.traders.yaml`.
`valheim-villager-mod-v3-0.17.2.zip` is the copy to go back to.
0.19.0 adds hunters and fishers. `valheim-villager-mod-v3-0.18.0.zip` is the copy to go back to.
0.20.0 adds villager levels 1 to 20 that drive their skills. `valheim-villager-mod-v3-0.19.0.zip` is the copy to go back to.
0.21.0 adds a list of every villager you've hired, with pins on your map. `valheim-villager-mod-v3-0.20.0.zip` is the copy to go back to.
0.22.0 adds the animal keeper job. `valheim-villager-mod-v3-0.21.0.zip` is the copy to go back to.
0.23.0 has wanderers spawn in every biome up to the Deep North, stronger and better equipped the further out they are. `valheim-villager-mod-v3-0.22.0.zip` is the copy to go back to.
0.24.0 makes hiring cost far more coins by biome, with an errand from each wanderer that halves it. `valheim-villager-mod-v3-0.23.0.zip` is the copy to go back to.
0.25.0 adds fishing, hunting and mining markers, Smelter and Brewery building signs, and a brewer job. `valheim-villager-mod-v3-0.24.0.zip` is the copy to go back to.
0.26.0 gives villagers the game's player rules for gear wear and falling, keeps world modifiers from growing them, stops their fights shaking your camera, and reads the game's own chest-open mark. `valheim-villager-mod-v3-0.25.0.zip` is the copy to go back to.
0.27.0 makes villagers cheaper to run and adds local build paths and a tidier config file; villagers behave as in 0.26.0. `valheim-villager-mod-v3-0.26.0.zip` is the copy to go back to.
0.28.0 has the Blacksmith upgrade the gear villagers already have, and only make what their owner has learned. `valheim-villager-mod-v3-0.27.0.zip` is the copy to go back to.
0.29.0 lets villagers ask the Blacksmith, Cook and Brewer for what they need, with a Requests tab to see and order those requests. `valheim-villager-mod-v3-0.28.0.zip` is the copy to go back to.
0.30.0 gives followers a stance (Normal, Aggressive, Defensive or Passive), keeps them from chasing far from you, and brings a follower that's left behind back to you on its own. `valheim-villager-mod-v3-0.29.0.zip` is the copy to go back to.
0.31.0 shows what a villager wears and holds beside their pack, in the layout of Azumatt's Extended Player Inventory, and gives villagers quick slots for the foods and meads they should keep at hand. `valheim-villager-mod-v3-0.30.0.zip` is the copy to go back to.
0.32.0 makes sure villagers' armor and weapons always show on their bodies, for everyone, and has a villager who comes back after dying walk to their tombstone and take their things back. `valheim-villager-mod-v3-0.31.0.zip` is the copy to go back to.
0.33.0 adds a villager panel: look at one of your villagers and press N to set their jobs, gear, orders and stance, and to see their food, pay and the work they've done. `valheim-villager-mod-v3-0.32.0.zip` is the copy to go back to.
0.34.0 makes villagers fight in melee more like a player: real combos, swings on an opening, steps out of a swing, keeping just out of reach, parries that improve with level, and finishing blows. `valheim-villager-mod-v3-0.33.0.zip` is the copy to go back to.
0.35.0 has villagers get clear when enemies surround them, and work round to the back of an enemy that's busy fighting you. `valheim-villager-mod-v3-0.34.0.zip` is the copy to go back to.
0.36.0 has villagers fight only what they can see or reach, keep doors shut in a fight, and keep off drops, deep water and fire when they move in a fight. `valheim-villager-mod-v3-0.35.0.zip` is the copy to go back to.
0.37.0 has archers draw their bow like a player: a real draw time and stamina cost, partial draws up close, aiming ahead of moving enemies and stepping aside for a clear shot. `valheim-villager-mod-v3-0.36.0.zip` is the copy to go back to.
0.38.0 adds a Break off order on the wheel (G does it too), and calmer fights indoors and in dungeons. `valheim-villager-mod-v3-0.37.0.zip` is the copy to go back to.
0.39.0 has traders sell only the goods from their biome that you've found yourself, until the boss of the next biome opens their whole list. `valheim-villager-mod-v3-0.38.0.zip` is the copy to go back to.
0.40.0 fixes the Brewer, double shield wear and the recipe-list lag found in the 0.39.0 build, and has each boss open its own biome's trader list. `valheim-villager-mod-v3-0.39.0.zip` is the copy to go back to.
0.41.0 has every job say exactly why it's waiting, and adds a job log, a stuck watcher, a Job now view in the villager panel and the villager_jobs console command. `valheim-villager-mod-v3-0.40.0.zip` is the copy to go back to.
0.42.0 has villagers not fail where a player wouldn't: they take tools from chests, find a better place to stand, use the downward chop on stumps and low logs, respect other players' wards, and the cook uses every kind of station. `valheim-villager-mod-v3-0.41.0.zip` is the copy to go back to.
0.43.0 has villagers know when to stop: stock limits for gathering jobs, raw-food and seed reserves, a cooked-food limit, and dropping junk when every chest is full. `valheim-villager-mod-v3-0.42.0.zip` is the copy to go back to.
0.44.0 gives idle workers a life: they tidy up loose items of their trade, sit on a free chair, wander about near where they stopped, and say why they have nothing to do. `valheim-villager-mod-v3-0.43.0.zip` is the copy to go back to.
0.45.0 fixes second floors: villagers no longer stop under a chest one floor up, follow stairs that turn back on themselves, notice when the only way found ends on the wrong floor, and land a last-resort teleport on the goal's floor instead of the roof. `valheim-villager-mod-v3-0.44.0.zip` is the copy to go back to.
0.46.0 gives each settlement its own map of floors, stairs, ramps, doors and ladders, which villagers follow when the game's walking map finds no way or one that ends on the wrong floor. `valheim-villager-mod-v3-0.45.0.zip` is the copy to go back to.
0.47.0 lets villagers climb the game's ladders, up and down, when the settlement map's way uses one. `valheim-villager-mod-v3-0.46.0.zip` is the copy to go back to.
0.48.0 makes villagers look before they step: no walking or sidestepping off ledges, safe drops of up to 3 m on purpose, and lining up straight before a doorway. `valheim-villager-mod-v3-0.47.0.zip` is the copy to go back to.
0.49.0 adds movement test tools: villager_goto sends a villager to the spot you look at, villager_path draws the way each villager is walking, and villager_map draws the settlement map around you. `valheim-villager-mod-v3-0.48.0.zip` is the copy to go back to.
0.50.0 puts the villagers' windows and wheel on their own layer just above the game's HUD, so hover text and HUD pieces never cover them or catch their clicks. `valheim-villager-mod-v3-0.49.0.zip` is the copy to go back to.
0.51.0 builds the companion wheel and the settlement panel once and keeps them, so opening them, paging the wheel and switching panel tabs no longer rebuild everything. `valheim-villager-mod-v3-0.50.0.zip` is the copy to go back to.
0.52.0 adds orders by pointing: look at a creature, seat, chest or spot and press V to send the villagers with you there. `valheim-villager-mod-v3-0.51.0.zip` is the copy to go back to.
0.53.0 fixes the bugs found by checking the Vikings for Hire lessons: kilns get plain wood only, doors, seats, dungeon entry and lava. `valheim-villager-mod-v3-0.52.0.zip` is the copy to go back to.
0.54.0 adds chopping and breaking by pointing: look at a tree or rock and press V. `valheim-villager-mod-v3-0.53.0.zip` is the copy to go back to.
0.55.0 adds "Do as I do" on the companion wheel: your followers copy your chopping, mining and picking nearby. `valheim-villager-mod-v3-0.54.0.zip` is the copy to go back to.
0.56.0 adds doors closed to villagers: point at a door and press V to keep villagers out. `valheim-villager-mod-v3-0.55.0.zip` is the copy to go back to.
0.57.0 adds a Zones tab to the settlement panel: a top-down map to see, move, resize and pause work areas. `valheim-villager-mod-v3-0.56.0.zip` is the copy to go back to.
0.58.0 adds villager needs (food, a daily mead, a bed, wages), happiness that drives productivity and skill gain, and a treasury steward who pays wages in person. `valheim-villager-mod-v3-0.57.0.zip` is the copy to go back to.
0.59.0 gives every villager personality traits (curious, intelligent, patient, strong, nimble, confident, sociable, loner, nervous and more) that change how they work, fight, learn and get along. `valheim-villager-mod-v3-0.58.0.zip` is the copy to go back to.
0.60.0 adds a quest board that posts supply and hunting jobs for players, and cheers up and teaches the settlement's workers when one is done. `valheim-villager-mod-v3-0.59.0.zip` is the copy to go back to.
**0.18.0 to 0.60.0 are not compiled or run yet.** Their new game names are under "If the build fails".

## What 0.60.0 adds: the quest board

The last of your picks (idea from Vikings for Hire's quest board; our own code). Build a Quest board (Hammer, Misc,
4 wood) inside a settlement. It posts up to three jobs for players, lists them on its face, and gets a new one a few
minutes after one is finished.

- **Supplies:** "Bring 50 Wood", picked from what the settlement is shortest of against its stock targets (the
  Storehouse sign's list, or the config's). E hands over what you carry; it goes into a settlement chest (the
  Storehouse's first), and anyone's deliveries count. With nothing short, a fetch line from the hiring file is used.
- **Hunts:** "Kill 10 Greydwarfs", from the hiring file's slay lines for the board's biome. E takes it on, and only your
  own kills after that count. E again hands it in once you have enough.
- **Picking:** Shift+E moves to the next quest; hovering shows each one's progress and the reward.
- **Reward:** every worker in the settlement cheers up (+10 happiness) and learns a little. Coins for the player are off
  by default (QuestCoins), since in your own game they'd come out of your own chests; turn them on for a server.

Overlap: wanderers' errands (0.24.0) already ask for the same kind of fetch and slay jobs, one per wanderer, for a hire
discount. The board uses the same lines from the hiring file and the same kill count, so both stay in step. Villagers'
own requests for gear, food and mead (0.29.0) stay in the settlement panel, because your workers fill those.

## What 0.59.0 adds: personality traits

The sixth of your picks (idea from Vikings for Hire's traits; our own code and list). Every villager has two traits
(TraitCount), picked once from their id so they're the same on every game and after a reload. A villager never gets
two that cancel out. They show when you hover over a villager (wanderers too, so you can choose who to hire), in the
villager panel's title, and with what each does at the top of the panel's Work box.

- **Curious:** learns 25% faster from work. **Intelligent:** learns 40% faster from everything, fighting included.
- **Patient:** gets unhappy half as fast and takes unhappy breaks half as often. **Impatient:** gets unhappy twice as fast.
- **Strong:** hits 15% harder, with weapons and with axes and pickaxes. **Weak:** hits 15% softer, and swings cost 15%
  more stamina.
- **Nimble:** moves 12% faster and dodges twice as often. **Clumsy:** moves 8% slower and dodges half as often.
- **Confident:** keeps fighting down to 12% health (others back off at 25%), and is a little happier.
  **Nervous:** backs off at 40% health, and is a little less happy.
- **Sociable:** happier with another villager within 10 m, less happy alone. **Loner:** happier with nobody within 8 m,
  less happy with three or more.
- **Cheerful:** happier, and lifts the happiness of villagers within 8 m. **Grumpy:** less happy, and brings down
  villagers within 8 m.

The happiness is the one from 0.58.0, so getting along shows in how hard people work and how fast they learn.
Overlap: none; the needs, happiness and skill-gain parts you asked for went into 0.58.0.

## What 0.58.0 adds: needs, happiness and a treasury steward

The fifth of your picks (ideas from Vikings for Hire's needs and treasury steward; our own code). It builds on the
wages from 0.33.0 rather than replacing them.

- **Four needs:** each worker needs food (as before), a drink, a bed of their own, and their wages paid (always met
  while DailyWage is 0). The villager panel's Pay box, now "Pay and needs", shows how many are met and which are missing.
- **Drink:** a mead. Each worker drinks one a day, a Tasty mead first, from their pack or else from a settlement chest
  (the Tavern's chests first). It also gives them that mead's effect.
- **Happiness (0 to 100):** drifts toward 20 plus 20 for each need met, so it follows how well they're looked after
  over a few minutes. At 75 or more a worker uses a fifth less stamina per swing. Under 35 they stop for 30 seconds
  now and then, more often the unhappier they are, and their status says what's missing.
- **Skill gain:** work teaches them 25% of the usual with no needs met, up to 125% with all four.
- **Steward (a new job):** with a steward at work, workers stop taking their own wages from the chests. The steward
  takes what's owed from the treasury (a Market chest first, then the Storehouse's, then any), walks to each worker
  who is owed and pays them in person. With nobody owed, the steward brings stray coins from other chests into a
  Market chest and says how many days of wages the treasury holds.

Overlap: wages (0.33.0), food (WorkersNeedFood) and houses with beds (phase 4) already existed. This version counts
them as needs and adds the drink, happiness and the steward; the strike after unpaid days stays as it was.

## What 0.57.0 adds: the Zones tab

The fourth of your picks (idea from Vikings for Hire's zones window; our own code). The settlement panel has a sixth
tab, Zones: a map of the settlement seen from above, north up.

- **What it shows:** the settlement's edge, each building's role sign (a small square with its first letter), every
  field, forest, fishing, hunting and mining marker drawn at its real size in its own colour, your villagers (green at
  work) and you.
- **Pick a marker:** click its button on the map. The right side says what it is, how big, how far from the banner, and
  whether it's in use.
- **Move:** click Move, then the spot on the map where it should go. The post moves there on the ground, for everyone.
  A spot too far from the banner for that kind of marker is refused.
- **Bigger, Smaller, Config size:** change this one marker's area by 2 m at a time (2 to 40 m), or go back to the size the
  config sets for its kind.
- **Pause, Resume:** a paused area is left alone by workers until you resume it.

You need to be able to use the ward a marker stands in to change it.

## What 0.56.0 adds: doors closed to villagers

The third of your picks (idea from Vikings for Hire; our own code).

- Look at a door and press the point key (V): the door is closed to villagers. Its hover text says "Closed to
  villagers". Press V on it again to let them use it.
- Workers and villagers you sent somewhere by pointing won't open that door or walk through it, even if it's left open.
  A trip that needs it is given up, and the job report says a door closed to villagers was in the way.
- Followers with you still come through, since you're the one letting them in.
- You need to be able to use the ward the door is in. The mark is kept on the door, so it holds for everyone on a server
  and after a restart.

## What 0.55.0 adds: "Do as I do"

The second of your picks (idea from Vikings for Hire; our own code). Turn it on with the companion wheel's
"Do as I do" slice, and off again with "Stop copying me".

- **Chopping:** swing an axe at a tree, and each free follower goes to chop another tree within 20 m, the same kind
  first (birch for birch). Chop a log or stump and they take other logs and stumps.
- **Mining:** swing a pickaxe at a rock or ore vein and they break others like it nearby.
- **Picking:** pick a berry bush, mushroom, flax or anything else pickable, and they pick others of the same kind.

Each follower takes one thing at a time, using the right tool from their pack (as with pointing in 0.54.0), picks up
what dropped, and comes back to follow you. Nobody is sent to the thing you're working on, two followers are never sent
to the same thing, and things inside a ward you can't use are left alone. Waiting villagers and workers don't copy.

## What 0.54.0 adds: chop or break what you point at

The first of your picks from the Vikings for Hire ideas (ideas only; our own code). It builds on 0.52.0's pointing.

Look at a tree, a felled log, a stump, a rock or an ore vein and press the point key (V):

- The two villagers with you who are nearest go (PointWorkers). A villager you picked first goes alone.
- Each takes the right tool from their pack: an axe for wood, a pickaxe for stone and ore, of the tier the thing needs.
  Without one they say so and stay where they are.
- They swing until it's gone, then clear what it left within 8 m (a tree's logs and stump, a rock's pieces), then pick
  up the wood, stone and ore that dropped there, and wait. Their weapon goes back in their hand.
- Things you built, and things inside a ward you can't use, are refused.

G makes them followers again, as with the other pointing orders.

## What 0.53.0 fixes: lessons from Vikings for Hire

A review of Vikings for Hire listed bugs that mod ran into. Each was checked against our code; these were real here too
and are fixed. Ideas only; nothing from Vikings for Hire (closed source) is used.

- **Kilns get plain wood only.** Stokers fed a charcoal kiln whatever wood it accepts, so fine wood and core wood went to
  coal. Now a kiln only gets the wood named in StokerKilnWood (Wood by default). Smelters and furnaces are fed as before.
- **Fetched coal isn't stored straight back.** A stoker carrying coal to a smelter could put it back in a chest first,
  because coal is also a kiln's output.
- **Doors don't slam.** Two villagers reaching a door at once could open it and shut it again in each other's faces.
  A door one villager just used is left alone for a moment.
- **Seats with someone on them are taken.** Villagers only knew about other villagers run on your own PC. A player sitting
  there, or a villager run on another PC, now counts too, for chairs and beds.
- **No vanishing in dungeons.** A follower taken through a dungeon door could land before the dungeon's floor loaded and
  fall. After any teleport a villager now waits in the air until there is ground under it (8 s at most).
- **Lava.** Villagers kept away from hearths and campfires but not Ashlands lava. Routes and goals now stay off lava,
  and a villager standing on it walks off.
- **Armor scale.** Not a bug (villagers have player health and player armor), but there's now an ArmorScale setting if
  geared villagers feel too hard to kill.

Checked and fine as they are: blocking and dodging are worked out once per swing from a shared list, so many villagers
don't slow the game, and there is no sorter job that could move items between chests.

## What 0.52.0 adds: orders by pointing

The last of the three window versions you picked. Idea from Offline Companions Reborn's point-to-command (MIT); our own code.

Look at something within 40 m and press the point key (V):

- **A creature:** everyone with you goes after it, as the wheel's "Attack my target" does.
- **A chair, bench or throne:** the nearest villager with you walks over and sits there until you call them. If a
  fight gets them up, they walk back and sit down again.
- **A chest you may open:** everyone with you walks over and puts in what they gathered (materials, trophies, fish and
  odds and ends). They keep their gear, food, meads, ammo and coins. A private chest, an open one or one behind a ward
  you can't open is refused.
- **The ground or a floor:** everyone with you walks there, spread out a little, and waits.
- **One villager:** look at one of yours and press V first; the next order (within 15 s) goes to them alone. Press V
  on them again to drop the pick.

"With you" is the same as on the wheel: followers, and your villagers waiting within WheelReach. Workers aren't
ordered this way; the settlement panel is for them. A follower you send somewhere waits there, and G makes them a
follower again. A villager who can't reach the spot within 60 s waits where they are and says so.

## What 0.51.0 adds: windows built once

The second of the three window versions you picked. Idea from Offline Companions Reborn's kept windows (MIT); our own code.

- **Companion wheel.** Built once and kept hidden between uses. Opening it fills in the slices and the companions list;
  going into Stance, Formation or a villager's slices reuses the same slice pieces, and only a page with more slices
  than ever before makes new ones. The companions panel under it is sized to the villagers with you, as before.
- **Settlement panel.** The frame (title, tabs, Close) is built once. Each tab keeps its page, so switching tabs and
  opening the panel again at the same banner show the page as it was, with its numbers kept up to date each second.
  A page is built again only when what it lists changes: a villager comes or goes, changes job or starts or stops work,
  a stock item gets short, half way or full, a sign goes up or changes, or a request comes in, moves or waits another
  minute. That also means new villagers and requests now show up while the panel is open. Buttons still show their
  result straight away, and your place in each list is kept.
- **Built ahead.** A few seconds after you spawn, the wheel and then the panel's frame are built hidden, so the first
  press doesn't stutter.
- BuildWindowsOnce off goes back to building them fresh each time; PrebuildWindows off skips the early build.
- villager_debug shows how often each was built.

## What 0.50.0 adds: window layering

The first of three window versions you picked. Idea from Offline Companions Reborn's window layers (MIT); our own code.

- **Own layer.** The settlement panel, villager panel, trade window and companion wheel now sit on a layer of their own
  inside Jötunn's canvas, with a drawing order set just above the highest of the game's own canvases. So the HUD's hover
  text no longer draws over the wheel's centre, and no HUD strip catches clicks meant for a window.
- **Menu and console stay on top.** A canvas of the game's own for the menu or the console is left above ours, and the
  layer hides while the game's menu is open.
- **Other mods.** The order is checked again every 5 seconds, so a canvas another mod adds later is taken into account.
  WindowDrawingOrder sets it by hand; WindowLayer off goes back to Jötunn's canvas.
- A window that opens is drawn over the other villager windows. The gear view stays beside the game's own chest panel.
- villager_debug shows the layer's drawing order.

## What 0.49.0 adds: movement test tools

The last of five movement versions. All three work on the game that runs the villagers (in single player and on the host,
that's yours).

- **villager_goto.** The villager you look at (or your nearest within 15 m) walks to the spot under your crosshair with the
  normal mover, for up to 60 seconds, then says on screen whether it got there, how long it took, and its last state.
  Fights and safety still come first. `villager_goto stop` ends it.
- **villager_path.** Draws the way each villager within 40 m is walking: yellow on the game's walking map, cyan on a
  remembered route, green on the settlement map, magenta across a ladder, and a white post at the goal. Again to turn off.
- **villager_map.** Draws the settlement map within 12 m of you: green on a level, yellow up stairs and ramps, magenta
  ladders, red safe drops, and prints the map's counts. Again to turn off.

## What 0.48.0 adds: ledges, drops and doorways

The fourth of five movement versions.

- **Ledges.** Five times a second, a walking villager checks the ground a step ahead. If it falls more than about a metre
  and the way doesn't lead down there, it stops, steps back and asks for another way (LedgeCheck). The stuck fixes never
  sidestep or back off a ledge either; with walls ahead and to the sides and a ledge behind, it waits for a new way.
- **Safe drops.** A way that leads down a drop of up to 3 m (SafeDrop) is taken on purpose. The settlement map now adds
  these as one-way links: off a floor edge or a platform, down to the spot below, when nothing is in the way. Higher drops
  are refused. The game's fall damage starts at about 4 m.
- **Doorways.** A villager about to go through a doorway at an angle first walks to a point straight in front of it, then
  straight through to a point behind it, instead of catching the frame (DoorLineup).
- villager_debug counts ledge stops, safe drops and doorway line-ups, and the map's safe drops.

## What 0.47.0 adds: ladders

The third of five movement versions.

- **Ladders on the map.** The settlement map joins the free spot at the foot of each of the game's ladders to the spot at
  its top, both ways. Ladders with no room to stand at either end are left out.
- **Climbing.** When the map's way reaches a ladder, the villager climbs it the way a player does: straight to the other
  end. They climb down the same way. Stairs are preferred when both go.
- **Ladder gone.** If the ladder was taken down, the villager drops that way, goes back to the game's own for 15 seconds,
  and the map is built again.
- villager_debug counts ladders found, usable and climbed. Ladders off turns it off.

## What 0.46.0 adds: the settlement map

The second of five movement versions.

- **Its own map.** The game's walking map often misses second floors. So each settlement now samples its area on a 1 m
  grid: every surface a villager could stand on with room for their head (ground, floors, stair treads, ramps), and links
  between neighbouring spots they can step between. Stairs and ramps link when the surface halfway between is about
  halfway up; a ledge doesn't. Walls block, and closed doors don't (villagers open them). It also notes the ladders.
- **Used as a fallback.** When the game finds no way, or a way that ends on another floor than the goal, the villager asks
  the map and follows its way (corners on one level joined into straight lines) until it gets there. If it gets stuck on
  the map's way, it goes back to the game's own for 15 seconds.
- **Cheap.** A map is built only when a villager first needs it, a little each frame (MapWorkPerFrame), and built again in
  the background when pieces are added or removed. The old one is used meanwhile. Nothing is saved or sent.
- villager_debug shows the map for the villager's settlement (spots, floors, stair steps, doors, ladders, ways found) and
  how many map ways each villager used. SettlementMap off turns it off.

## What 0.45.0 fixes: second floors

The first of five movement versions.

- **Same floor to arrive.** Before, a villager counted as at a chest or station when it was within 2.5 m of its height, so
  standing on the floor below counted. Now the heights must be within 1.2 m (SameFloorHeight), or under 2.5 m with no floor
  or ceiling between. Jobs, idle chairs and idle wandering use the same rule.
- **No walking straight at another floor.** The short cut that walks straight at a close goal now only works on the same
  floor, so they no longer walk under the goal through an open stairwell.
- **Stairs.** A path corner counts as reached only on its own floor, and skipping ahead to a corner in sight only happens on
  the same floor. A corner straight above (stairs that turn back) still counts after 3 seconds, so nobody stands still.
- **Ways that stop short.** When the only way found ends on another floor than the goal, the villager notices. At the end
  of that way it waits 8 seconds (ShortRouteSeconds) instead of 20 before the last resort. When it gives up, the reason says
  the way ends so many metres below the goal, so no stairs or ramp they can use reach its floor.
- **Teleport landing.** The last-resort teleport (only when no player is within 40 m) now lands on a free spot on the goal's
  own floor, on the side the villager came from, with no wall between. Before, it used the ground height, which is the roof
  of a house.
- villager_debug also counts the ways that stopped on another floor.

## What 0.44.0 adds: idle life

The last of four job versions. Idea from Offline Companions Reborn's idle controller (Maddhattr, MIT); our own code.

- **No more standing still.** After 10 seconds with nothing to do (IdleStartSeconds), a worker stays within 10 m of
  where its job left it (IdleRadius), so it is right there when work comes back, and goes home only if that spot is
  outside the settlement.
- **Chores first.** It picks up loose wood, stone, ore, berries and meat lying within 15 m (IdleChoreRadius) and puts
  them in a chest. Junk it dropped because the chests were full is left alone.
- **Sitting.** Now and then it sits on a free chair or bench nearby, never someone's own seat or one on a ship.
- **Wandering.** Otherwise it walks to a spot nearby, or over to a chest or station and looks at it for a moment.
- **Saying why.** When it starts idling it says why over its head, for example "Nothing to do: needs an axe in their pack or a
  settlement chest". It repeats the same reason at most every 5 minutes (IdleSpeechSeconds), and a new reason after a
  minute. You see it within 20 m (IdleSpeechRange, your own setting).
- All of it stops the moment the job has work again. IdleLife off brings back the old wait near home.

## What 0.43.0 adds: know when to stop

The third of four job versions. Ideas from Offline Companions Reborn (Maddhattr, MIT); our own code.

- **Stock limits.** Gatherers, woodcutters, miners, hunters and fishers leave a bush, tree, rock, animal or fishing spot
  alone once the settlement's chests hold 500 of everything it gives (StockLimit). StockLimits sets amounts for single
  items (for example `Wood:1000, Stone:200`). Woodcutters still clear fallen logs and stumps. The reason says so: "the
  chests hold the stock limit of everything Beech and the like give".
- **Cook reserves.** The cook leaves the last 10 of each raw food in the chests (CookRawReserve), for recipes and for you,
  and stops cooking a raw food once 100 of what it cooks into are kept (CookCookedLimit). Dough and pies the cook made
  itself have no reserve. The reason names which.
- **Farmer seed reserve.** Farmers keep 5 of each seed for replanting what they harvest (FarmerSeedReserve) and only plant
  new field spots with the rest. Forest saplings have no reserve.
- **Full chests.** When no chest has room, a worker drops the junk in their pack (JunkItems: Stone and Resin by default,
  plus anything already at its stock limit), keeps the rest, and carries on. Nobody picks those up again for 10 minutes.
  Job now lists what was dropped.

## What 0.42.0 adds: don't fail where a player wouldn't

The second of four job versions (0.41.0 to 0.44.0). Ideas from Offline Companions Reborn (Maddhattr, MIT); our own code.

- **Tools from the chests.** A Woodcutter, Miner or Fisher with no working tool in their pack (none, too low a tier, or
  broken) walks to a settlement chest that has one, takes the best, and works with it. Once they've had nothing to do for
  60 seconds they put it back, in the chest it came from if there's room, else any settlement chest. What they borrowed
  is kept on the villager, so it survives a restart, and shows in the panel's Job now view.
- **Places to stand.** When the walk to a tree, rock, chest or station stops getting closer for 8 seconds, the villager
  looks around it for a spot within reach, on about the same height, with room to stand and nothing in between, and goes
  there instead.
- **Blocked swings.** Before each swing the villager checks that nothing but the target is in the way (another rock, a
  wall, a fence). Swings only count when the target loses health: after 3 in a row that don't, or with something in the
  way, it moves to another spot. After 3 spots it leaves that tree or rock for 2 minutes and says why in Job now.
- **Downward chop.** Woodcutters use the axe's second attack, the downward chop, on stumps and on logs lying below their
  feet, like a player. Everything else gets the normal swing.
- **Wards.** Villagers leave chests, stations, smelters, fermenters and doors inside another player's active ward alone,
  unless that ward lists their owner (for the settlement's chests, the banner's builder). Trees and rocks inside a ward
  are worked as before, as for a player. Job now says how many pieces were left alone.
- **The Cook uses every kind of station.**
  - Cooking station, iron cooking station and stone oven (and any other station that cooks): fuel, raw food on, cooked
    food off before it burns, as before.
  - Cauldron: the meals-to-keep list, as before.
  - **New:** the food preparation table and cauldron make what the oven and other stations here bake (bread dough and the
    uncooked pies), until 10 of the finished food are kept (or the amount on the meals list). These stay in the cook's
    pack and go straight into the oven.
  - **New:** every other food the owner knows how to make at the cauldron or prep table, 5 of each. Feasts and mead
    bases are left out.

## What 0.41.0 adds: jobs that say why

The first of four job versions (0.41.0 to 0.44.0). The aim here is to see exactly where a job fails before changing how
it works. Ideas from Offline Companions Reborn (Maddhattr, MIT); our own code.

- **Exact reasons, with names and numbers.** A villager with nothing to do says why on its hover text and in the panel:
  - Stoker: "no Copper ore or Tin ore in the chests for the Smelter", "no Coal in the chests for the Smelter (2 of 10 in
    it)", "no Wood in the chests for the Hearth", or "everything is fed".
  - Cook: "food is cooking", "no lit fire under the Cooking station", "no Wood in the chests for the Stone oven",
    "nothing raw for the Cooking station in the chests (Raw meat, Neck tail...)", plus the first cauldron meal that can't
    be made and why ("Carrot soup (2 of 10 kept) is short of Mushroom 0/1").
  - Brewer: which mead base can't be made and what it's short of, or which station it needs.
  - Blacksmith: the first sign order it can't make and why, and the smelters' reason if they're short.
  - Woodcutter and Miner: "needs a pickaxe of tier 2 or better for MineRock_Copper (best in pack: tier 1)".
- **Problems are kept.** Each give-up ("gave up on Beech: no work done for 40 s"), each place it couldn't walk to
  ("still 6.2 m away and 3.1 m up after 25 s"), each "no chest with room for Wood", and each ingredient that vanished from
  a chest is kept, the last eight per villager.
- **Stuck watcher.** A working villager trying to walk somewhere that hasn't moved 1 m or done any work for 12 seconds is
  noted once (where it is, where it's going, what the mover was doing), until it moves again. The spot also counts as a
  trouble spot for route memory.
- **Job now view.** In the villager panel (N), the right-hand column has two buttons: **Work done** (as before) and
  **Job now**: job, what they're doing, why they're waiting and for how long, what they're on and how far away, when they
  last did any work, how often they gave up or got stuck, their job order, and the last problems with how long ago. It's
  asked from the game that runs the villager every 2 seconds, so it works in multiplayer.
- **villager_jobs** console command: one line per working villager loaded near you with the same facts.
  `villager_jobs all` includes followers and waiting villagers.
- **JobLog** setting: one log line each time a villager starts waiting (with the reason), works again, gives up or gets
  stuck. Much shorter than DetailedLog, so it's the one to turn on first and send.

## What 0.40.0 fixes

From the build and code check of 0.39.0:

- **Brewer:** it sent the fermenter the mead base's name, which the game doesn't take, so each fill used up a base and
  left the fermenter empty. It now sends what the game expects (the base's prefab hash and a flag).
- **Shields:** the game already wears a shield on every block for anyone, and the mod took the same wear again, so
  villagers' shields wore twice as fast. The mod now only swaps a shield that a block broke.
- **Recipe lists in multiplayer:** each player's known recipes were stored on their character, which the game resends to
  everyone whenever the character moves. A long list could fill the network budget and cause lag. Now each game sends its
  list once, by message, when it changes; a game that needs a list it hasn't had asks for it. The old stored list is
  cleared from your character the first time you play 0.40.0.
- **Traders, corrected:** under `gate: discovered`, each boss now opens the whole list of the biome it belongs to, the one
  you just overcame: Eikthyr the Meadows, the Elder the Black Forest, Bonemass the Swamp, Moder the Mountain, Yagluth the
  Plains, the Queen the Mistlands, Fader the Ashlands, and the Elder the Ocean. Found items still sell before that.
  0.39.0 had it one biome later.
- **Build warning:** TombReclaim.cs uses the newer `FindObjectsByType`.

**Not fixed yet:** world modifiers still speed villagers up. Resetting their speed fields after the game sets them up
doesn't help, so the game must apply the speed somewhere else while they move; I need to know where before I can undo it.

**If you made a villagers.traders.yaml with 0.39.0** (by deleting the old one), it has 0.39.0's `full:` lines. Delete it
again, or change each biome's `full:` to its own boss as above. A file without `full:` lines uses the new defaults.

## What 0.39.0 adds: traders sell what you've found

A new trader gate, `gate: discovered` in villagers.traders.yaml, and the default in a new file:

- **What you've found:** a trader sells an item from its biome once you've had it yourself (picked it up or made it, the
  same list the game uses to show recipes). Mine copper and pick up tin, and the Black Forest trader sells copper and tin.
- **The whole list:** each biome has a new `full:` boss. Once it's beaten, the trader sells everything on that biome's list,
  found or not (an item's own boss and age still count). By default that's the boss of the next biome: the Elder opens all
  of the Meadows, Bonemass all of the Black Forest, Moder the Swamp, Yagluth the Mountain, the Queen the Plains, Fader the
  Mistlands, and Bonemass the Ocean. The Ashlands and Deep North never open fully (`full: never`): found items only.
- **Eikthyr** opens nothing fully under this gate; Meadows goods you haven't found wait for the Elder.
- The trade window says so: "Sells what you've found. Everything once The Elder is beaten."
- The other gates (`bosses`, `known`, `either`, `off`) work as before.

**Your existing villagers.traders.yaml keeps `gate: bosses`.** Change that line to `gate: discovered` (or delete the file
to get the new defaults). Without `full:` lines, the built-in defaults above are used.

## What 0.38.0 adds: break off, and indoor fights

Ideas from Offline Companions Reborn by Maddhattr (MIT), written fresh for this mod.

- **Break off:** a new **Break off** slice on the companion wheel makes everyone with you leave the fight and come back to
  you for 10 seconds (`BreakOffSeconds`). Only an enemy hitting them right now, up close, is still fought. Calling
  followers back with G does the same for those in a fight. A new Attack my target order ends the break-off at once.
- **Indoors:** inside a dungeon or under a roof, villagers only go after enemies that are already after someone (you, a
  villager, another player), so a sleeping draugr in the next room stays asleep (`IndoorFights`). What you told them to
  attack, and whatever hits them, still count.
- **Dungeons:** a following villager only goes after enemies within 10 m of you (`DefendRange`), so it doesn't run off down
  a corridor into the next room. Enemies already on the villager itself still count.

## What 0.37.0 adds: archers draw like players

Ideas from Offline Companions Reborn by Maddhattr (MIT), written fresh for this mod.

- **A real draw:** before, a villager's arrow went off at once with no draw, which the game shoots as a weak, wide arrow.
  Now it draws like you holding the button, with the draw pose, and the game sets the arrow's spread, speed and damage from
  how far it drew. With `Levels` on, its skill shortens the draw.
- **How far it draws:** fully at range (`BowFullDrawRange`); up close just enough that the arrow still lands; the least
  draw (`BowMinDraw`) when an enemy is rushing in or it's low on stamina and the enemy is close.
- **Stamina:** drawing costs stamina, like yours. A villager that can't afford the draw waits for half its stamina back.
  Running dry mid-draw lets the arrow go if it's drawn enough, otherwise it drops the draw.
- **Aim:** it only lets go facing the enemy with nothing solid between its eyes or bow hand and the enemy, aims ahead of
  a moving enemy and a little high for a long shot (`BowLead`).
- **A clear shot:** a tree or rock in the way makes it step up to 6 m to the side, over safe ground, to find a clear line.

## What 0.36.0 adds: smarter targets and safe moves

Ideas from Offline Companions Reborn by Maddhattr (MIT), written fresh for this mod.

- **Only what they can see:** a villager only picks an enemy it has seen in the last few seconds (nothing solid between
  its eyes and the enemy) or one that's right on it. A greydwarf heard through a wall no longer pulls it out of the house.
  What you told it to attack, and whatever just hit it, still count.
- **Can't get there:** in melee, an enemy out in deep water, or one it chased for 6 seconds without getting closer (up on a
  roof, over a gap), is shot from where the villager stands if it carries a bow and arrows. Without one it lets that enemy go
  for 15 seconds, unless it's the one you told it to attack.
- **Doors:** a fight no longer opens doors on the way, unless you told the villager to attack that enemy. Running from
  danger and answering the raid alarm still open them.
- **Safe moves:** every step, roll, dodge and group move in a fight checks for a wall, a drop, deep water and fire first.
  Backing off when hurt picks the safest way that still leads away, and if there's none it stands and guards.

## What 0.35.0 adds: groups and flanking

Ideas from Offline Companions Reborn by Maddhattr (MIT), written fresh for this mod.

- **Getting clear:** with two or more enemies (`GroupSize`) on a villager from different sides, it moves, still facing them,
  until they're all on one side, then fights. It tries for a couple of seconds at most; if it can't, it fights where it stands
  for a while before trying again (`GroupClear`).
- **Flanking:** when the enemy a melee villager is fighting is busy with you or another villager, it works round to the
  enemy's back (by the side it's already on) and attacks from there, where the enemy isn't swinging. It only goes over safe
  ground, and gives up after 4 seconds and attacks from where it is (`Flanking`). Tanks don't flank.
- **Going in:** one on one, a villager that decides to go in for a combo now keeps going until it swings, instead of changing
  its mind halfway.

## What 0.34.0 adds: smoother melee

Ideas from Offline Companions Reborn by Maddhattr (MIT), written fresh for this mod. `MeleeTactics` off brings back the 0.33.0 way.

- **Real combos:** before, villagers only ever did a weapon's first swing, because the game only carries a combo on when the
  next swing starts at the right moment. Now they swing through the weapon's combo (up to `ComboHits`, 3), the last swing
  being the big one, and now and then stop a swing short.
- **Openings:** a combo starts when nothing is swinging at them, the enemy is staggered, or the swing at them has already
  landed. Once started they finish it. They no longer drop their shield to swing into a hit.
- **Reacting to a swing:** one choice per enemy swing, after a short, varied reaction time (`BlockReaction`): roll away
  (`DodgeChance`), step back or aside out of its reach (`StepOutChance`), or block (`BlockChance`). Some blocks are timed as
  parries: `ParryChance` at the lowest level up to `ParryChanceMax` at the highest. A torch isn't blocked with.
- **Spacing:** one on one with an enemy after them, they wait just outside its reach and go in for a combo when it can't swing
  back in time, then step back out (`CombatSpacing`). A villager with the longer weapon just hits from outside its reach.
- **Stamina:** they keep `StaminaReserve` (a quarter) for blocking. Below it they step out of reach to get their breath back,
  but still hit a staggered enemy, and spend the rest to finish off an enemy that's nearly dead when nothing else is on them.
- Tanks still stand their ground: no stepping out for them.

## What 0.33.0 adds: the villager panel

Look at one of your villagers and press **N** (`VillagerPanelKey`). Press N again, or walk more than 40 m away, to close it.

- **Job:** pick their main job, and a second and third job (jobs that make things), with buttons.
- **Orders:** follow, wait or work here, their stance (0.30.0) and their fighting role.
- **Equipment:** for each slot (weapon, shield, helmet, chest, legs, cape, utility) choose **Auto** (they wear the best they carry,
  as before) or one item from their pack with the < > buttons. A chosen item stays chosen; if it leaves their pack they go back to
  the best they have. A two-handed weapon still wins over a chosen shield. Workers still hold their job's tool while working.
  An Open their pack button, their armor total and their quick slots are there too.
- **Food:** what they've eaten, how long each lasts, and their stamina.
- **Pay:** what you paid to hire them, and their wages if you turn wages on.
- **Work done:** time at work, kills, items and buildings repaired, coins taken in trading, and what they stored, made and ate.
  Counting starts with 0.33.0, and the log comes back with them if they die.
- **Wages (optional, off by default):** set `DailyWage` above 0 and each worker at a settlement takes that many coins from its
  chests every game day (a Market chest first). What they can't find is owed; once they're owed `WageStrikeDays` days of wages
  (2 by default) they stop working until the chests have the coins. Followers and waiting villagers earn nothing.
- Hovering over one of your villagers now shows "[N] Villager panel".

## What 0.32.0 adds: gear that shows, and tombstones they reclaim

- **Worn gear shows:** villagers already wore what they equipped, but in multiplayer a villager handed from one PC to another
  could show old or missing armor. Now whoever runs a villager checks every 5 seconds that the gear everyone sees matches what
  they have equipped, and fixes it when it doesn't (and always right after taking the villager over).
- **Tombstone reclaim:** when a villager dies their things go into a tombstone, as before, now marked as theirs. Once they're
  back:
  - **Followers:** they walk to it when it's within 60 m of you (`ReclaimFollowRange`).
  - **Workers:** they walk to it when it's within 200 m of their settlement (`ReclaimHomeRange`), but not at night.
  - **Taking it back:** they take everything that fits in their pack and put their armor and weapon back on. You get a message;
    anything that doesn't fit stays in the tombstone. You can still loot it yourself first.
  - **Too far:** hovering over them says how far away it is and where to take them. If they can't reach it within 2 minutes,
    they try again 5 minutes later.
  - Tombstones from before 0.32.0 are matched by the villager's name and owner.

## What 0.31.0 adds: the gear view and quick slots

- **Gear view:** open a villager's pack and a panel sits beside it (right side by default):
  - **Worn and held:** Helmet, Chest, Legs, Back, Utility, Ammo, Right hand and Left hand, each with the item's icon, quality and a
    durability bar, plus their armor total. Hover a slot for the item's name, quality and how worn it is.
  - **Below:** their health, fighting role, stance and their weapon's damage.
  The villager still dresses itself from its pack (best armor, the weapon for their role), so the gear slots only show.
- **Quick slots:** foods and meads you want a villager to keep at hand.
  - **Setting one:** click a food or mead in their pack (it sticks to the cursor, as when you move it), then click a quick slot.
    The item stays in the pack; the slot shows how many they carry (red 0 when they're out). Right-click a slot to clear it.
  - **What they do:** they eat and drink quick-slot items before others of the same use (a quick-slot healing mead before
    another healing mead, a quick-slot food before other food).
  - **At work:** once they run out of a quick-slot food or mead, they ask the Cook or Brewer for that very item (0.29.0 requests).
- **Azumatt's Extended Player Inventory (AzuEPI):** optional. Its API only covers your own inventory, so it can't show a
  villager's slots; the gear view is our own, laid out like AzuEPI's equipment row. With AzuEPI installed, villagers get as many
  quick slots as you have. AzuEPI states no license, so this mod only calls its public API, by reflection; nothing of its code
  is used and you don't need it to build.

## What 0.30.0 adds: follower stances and catching up

Ideas from Innangard, written fresh for this mod.

- **Stances:** each villager following you or waiting has a stance. Set it on the companion wheel: the main page has a
  Stance slice for everyone with you, and a villager's own page has one for just them.
  - **Normal:** as before. Fights what's after you, your villagers or itself, then the nearest enemy within 20 m.
  - **Aggressive:** goes after every enemy within 30 m, and chases a little further from you.
  - **Defensive:** the old "Hold back" order. Blocks, lets enemies come to it, and only fights what's after you, the others or itself.
    Villagers you had set to hold back are Defensive now.
  - **Passive:** starts no fights. When something comes at it, it backs off toward you and blocks.
  A creature you point at with "Attack my target" is fought in every stance. At work, guards and workers fight as before.
- **No chasing far:** a following villager leaves an enemy that gets more than 40 m from you (50 m for Aggressive), unless it's
  right on them or you pointed at it.
- **Catching up:** a follower more than 50 m behind you for a few seconds (stuck, or you ran ahead) comes to you on its own,
  as the call key does. Not while you're on a ship, swimming, in water, in the air or teleporting. Followers more than 300 m
  away stay put (so one left on the far side of a portal doesn't skip the portal rules); the call key still brings them.
  Knocked-out and waiting villagers never move.
- **Where it shows:** the villager's hover has a Stance line, and the wheel's status rows show any stance other than Normal.

## What 0.29.0 adds: villager requests

Idea from VillagePlebs (MIT), written fresh for this mod.

- **What villagers ask for:** every working villager looks at what they need every 20 s and posts at most one request per worker:
  - **Blacksmith:** a missing axe (woodcutters) or pickaxe (miners), then a missing helmet, chest or leg armor, then an upgrade
    for the lowest-quality item they wear (only recipes their owner knows).
  - **Cook:** a meal, when they've eaten fewer than two meals and carry no food.
  - **Brewer:** a healing mead for guards and hunters who carry none, or a mead against fire, frost, poison or lightning for
    anyone hurt by it in the last 10 minutes.
  A request goes away by itself once they have what they asked for.
- **How they're served:** the worker takes the request at the top of their list. Anything already in a settlement chest (food,
  meads, an axe, a helmet) is fetched and carried to the villager. The Blacksmith makes a requested tool or armor with the best
  recipe the owner knows and the chests can pay for, or does the upgrade as in 0.28.0. The Brewer brews the requested meads
  before others. Requests skip the Blacksmith's gift wait, since the villager asked.
- **Order:** the order you set comes first. The rest are sorted by how pressing they are, then by how long they've waited:
  - no tool to work with, or hungry with no meals: most pressing
  - a guard with no healing mead
  - a guard missing armor
  - hunters' meads, hurt by an element, other armor
  - upgrades: least pressing
- **Requests tab:** a fifth tab in the settlement panel, so E on the settlement banner (or Y in the settlement) reaches it.
  - **Lists:** it lists the requests for the Blacksmith, Cook and Brewer in the order they'll be served, with who works as each.
    Each request shows why it was made, how long it has waited, and whether one is in the chests or someone is on it.
  - **Order buttons:** Up, Down and Top set the order, and it stays (kept on the banner, so every player sees it). Unpin hands
    a request back to the automatic order.
- **Talking to a worker:** look at a Blacksmith, Cook or Brewer and press Y ("Talk about requests" on their hover). The panel opens
  on their list, and they tell you who's next.
- **Hover:** any working villager's hover shows what they want and from whom.
- **Across games:** items for a villager that another game runs are handed over through that game, so they still arrive.

## What 0.28.0 adds: gear upgrades

Idea from VillagePlebs (MIT), written fresh for this mod.

- **Upgrades:** when the Blacksmith has nothing more urgent (stoking, repairs, sign orders, a missing tool), it upgrades a worker's
  gear to the next quality with the game's own upgrade recipe. That means the same materials and the same station level a player
  needs: a level 1 recipe goes to quality 2 at a level 2 forge or workbench, quality 3 at level 3, and so on, up to the item's
  top quality.
- **What it picks:** items the villager wears or holds first, then a work tool in their pack (axe, pickaxe). Among those, the
  lowest quality first, then the cheapest upgrade. One upgrade or new item per villager per `GearCooldownSeconds`.
- **How it works:** the Blacksmith fetches the materials from the settlement chests, works at the station for `CraftSeconds`,
  then walks to the villager and fits the upgrade there. The item never leaves the villager's pack, so nobody is left without
  their weapon. The materials are used up only when it's fitted, and the item comes back fully mended. If the villager has gone,
  or the item changed in the meantime, the materials go back into a chest.
- **Only known recipes:** with `OnlyKnownRecipes` on, the Blacksmith only makes or upgrades gear whose recipe the villager's owner
  has learned, for gifts and upgrades alike. Orders you write on the Blacksmith sign aren't limited. Each game shares its
  player's known recipes every 30 s, so another player's villagers follow that player's recipes while they're in the world.
- **Same game only:** like the gear gifts, the Blacksmith upgrades villagers that the same game runs. In multiplayer that's
  usually the case when the villagers are near the same player.

## What 0.27.0 changes (speed and tooling, no change in behaviour)

From the same review. Nothing a villager does should change; if something does, it's a bug in this version.

- **Saved-data keys** are turned into the game's numbers once at start-up instead of on every read and write (52 keys, and the
  links such as a villager's bed, chest and pack). The numbers are the same ones the game used before, so saves are unchanged.
- **One patch on a hit** in place of five: dodging, focus fire, meads, experience, armor and camera shake now run in one fixed order
  (roll first, then armor). The knock-out check stays where the game applies the damage, after armor.
- **Fewer allocations:** the formation's path check and the "any player near" check are direct and plain; the gatherer works out
  its exclude list once per kind of plant; combat picks targets without LINQ and keeps one list per villager; door, ship and route
  checks reuse their physics buffers; detailed-log lines aren't built at all while DetailedLog is off.
- **Newer Unity calls:** `linearVelocity` and `FindObjectsByType`.
- **Config tidy:** settings no longer used (`HireCoinCost`, `SpawnBiomes`, the three `Starter...` lines and the 18 trader settings that
  moved in 0.18.0) are removed from `villagers.valheim.cfg` the first time the game starts. Their old values are written to the
  log first ("Config: removed the old setting..."), in case you want to copy one into the trader or hiring file. Renamed settings
  can be carried over the same way in later versions.
- **Your own build paths:** copy `Villagers/Environment.props.example` to `Villagers/Environment.props` and set `GamePath`,
  `BepInExPath` and, if you like, `DeployDir`. With `DeployDir` set, every build copies `Villagers.dll` straight into that folder,
  for example your Gale profile's `BepInEx/plugins/Villagers`. Git ignores `Environment.props`.

Left for later: a small timing report under DetailedLog, and removing LINQ from the rarer paths (chests, crafting, the panel).

## What 0.26.0 fixes (rules the game only gives players)

Ideas from a review of Offline Companions Reborn (MIT); the code here is our own. Each has a switch under `[25 - Game rules]`.

- **Gear wears.** A villager's weapon or tool loses durability on each swing or shot, and their shield on each block, as yours do.
  Their armour already wore when hit (since 0.17.2). Broken gear is unequipped and they take the next best; a repairer or blacksmith
  villager, or you, can repair it. `GearWears` (on).
- **Fall damage.** From the top of a fall, every metre past 4 hurts, up to 100 damage at 20 m, as for you. A jump of over 30 m in one
  frame (a portal, a teleport, a carry) starts the count again, and so do water, being knocked out and lying or sitting. `FallDamage` (on).
- **World modifiers.** Modifiers that make enemies bigger and faster also caught villagers, since the game treats every non-player as
  an enemy; their heads poked through helmets. Every game now sets them back to a player's size and the speeds they were made with.
  `IgnoreWorldModifiers` (on).
- **No camera shake.** Effects made while a villager is hit, blocks, swings or their arrow lands have their camera shake switched off
  before it starts. Your own hits still shake. `NoCameraShake` (on, your own setting).
- **Chests in use.** The game shares whether a chest is open itself, so a villager now leaves alone any chest that anyone has open,
  not only one opened by a player with this mod. The 5-second gap after a chest is handed to an opener stays, and so does ignoring
  the mark of a player who left without closing it.

## What 0.25.0 adds (work markers, building signs and the brewer)

**Markers you build with the hammer (Misc tab, 2 wood each).** Hover one to see its area. With no marker of a kind, that job works as
before; with one or more, the job keeps inside them.

| Job | Marker | Area | Where it can stand | What it limits |
|---|---|---|---|---|
| Farmer | Field marker (as before) | 6 m (`FieldRadius`) | inside the settlement | plants and harvests only inside fields |
| Woodcutter | Forest marker (as before) | 10 m (`ForestRadius`) | inside the settlement | fells and replants only inside forests |
| Fisher | **Fishing marker** (new) | 15 m (`FishMarkerRadius`) | within `FishRange` (60 m) of the banner | fishes only from the shore around the markers |
| Hunter | **Hunting marker** (new) | 40 m (`HuntMarkerRadius`) | within `HuntRange` of the banner | hunts only animals inside the markers (a chased animal can run 20 m past before it's let go) |
| Miner | **Mining marker** (new) | 20 m (`MineMarkerRadius`) | inside the settlement or up to 60 m past its edge (`MineMarkerReach`) | mines only rocks and ore inside the markers, and picks up what falls there |

**Building signs.** The role key on a building sign now also cycles to **Smelter** and **Brewery**. The sign's hover says who works
there.

| Work | Building | What changes |
|---|---|---|
| Cooking | Tavern (as before) | cooks use only the Tavern's stations and cauldrons once there is one |
| Smithing | Blacksmith (as before) | blacksmiths craft only at its forges and workbenches |
| Trading | Market (as before) | traders stand and sell there |
| Storing | Storehouse (as before) | everyone stores in their own building first, then the Storehouse |
| **Smelting** | **Smelter** (new) | once the settlement has one, stokers feed only the smelters, kilns and furnaces inside a Smelter, and store bars there first |
| **Brewing** | **Brewery** (new) | once the settlement has one, brewers use only the fermenters and cauldrons inside a Brewery, and store mead there first |

**New job: Brewer.** Taps ready fermenters and stores the mead; fills empty fermenters with the mead base whose mead you have
least of; and when there's an empty fermenter and no base in the chests, makes a base at a cauldron from what the chests hold.
`BrewBases` under `[24 - Brewer]` limits which bases (empty: any). It can be a second or third job like the others. The fermenter
calls (`RPC_Tap`, `RPC_AddItem` and its ready/empty status) are written from memory of the game, so test GO and GP first.

## What 0.24.0 adds (hire costs and errands)

- **Hiring costs 500 coins in the Meadows and 500 more for each biome after it:** Black Forest 1000, Swamp 1500, Mountain 2000,
  Plains 2500, Mistlands 3000, Ashlands 3500, Deep North 4000. The hover shows the price. It's `cost` in each biome of
  `villagers.hiring.yaml`.
- **No more hiring with food** by default (`hire_with_food: false` under `settings:`). Set it to true to allow it again, with
  `HireFoodAmount` as before. Using food on a wanderer now says they want coins.
- **Errands:** every wanderer has one errand from their biome's list. Do it and they come for **half** the coins
  (`quest_discount: 50`). The hover shows the errand and how far along it is.
  - **Fetch** ("bring 20 Resin"): use the item on them from your hotbar to hand it over. Anyone's deliveries count, and once they have
    everything, everyone gets the lower price.
  - **Slay** ("kill 10 Greydwarfs"): Shift+E on them to take it on, then kill that many. Only your own kills after you took it on
    count. Kills are counted on your character (saved with it), and it works when someone else's game runs the creature.
  - Default errands, one picked at random per wanderer:

    | Biome | Errands |
    |---|---|
    | Meadows | 5 deer hides, kill 4 necks, a boar trophy |
    | Black Forest | 20 resin, kill 10 greydwarfs, a greydwarf brute trophy |
    | Swamp | 10 guck, kill 8 draugr, 10 entrails |
    | Mountain | 5 wolf pelts, kill 6 wolves, 20 obsidian |
    | Plains | 20 barley, kill 6 fulings, a lox trophy |
    | Mistlands | 10 sap, kill 5 seekers, 5 wisps |
    | Ashlands and Deep North | 10 charred bones, kill 6 charred, 3 asksvin hides |

  Add your own with `quest: fetch Item:amount` or `quest: slay Creature:count` lines in a biome (the first `quest` line replaces that
  biome's built-in list). "slay Greydwarf" counts every creature whose game name starts with Greydwarf (shamans and brutes too).
- **If you already have the 0.23.0 hiring file:** it has no `cost` or `quest` lines, so the defaults above apply. Delete the file to
  get the new one with everything written out.
- `HireCoinCost` under `[1 - Hiring]` is no longer used.

## What 0.23.0 adds (wanderers in every biome)

- **Wanderers spawn in all eight biomes:** Meadows, Black Forest, Swamp, Mountain, Plains, Mistlands, Ashlands and the Deep North.
- **Each biome's wanderers start 3 levels higher than the last**, and carry that biome's gear and food:

  | Biome | Starting level | Weapon (one of) | Armour | Food |
  |---|---|---|---|---|
  | Meadows | 1-3 | club, stone axe, flint knife or spear | rags and leather, 35% each piece | raspberries, cooked meat |
  | Black Forest | 4-6 | bronze sword, axe, mace, spear or atgeir | bronze set and deer cape, 60% each, bronze buckler | queens jam, deer stew, cooked meat |
  | Swamp | 7-9 | iron sword, axe, mace, atgeir or ancient bark spear | full iron set, troll cape, banded shield | sausages, turnip stew, black soup |
  | Mountain | 10-12 | silver sword or mace, fang spear | drake helmet, wolf armour and cape, silver shield | onion soup, wolf skewer, eyescream |
  | Plains | 13-15 | black metal sword, axe or atgeir, porcupine | padded set, linen cape, black metal shield | lox pie, blood pudding, fish wraps |
  | Mistlands | 16-18 | Mistwalker, Jotun bane, carapace spear, Himminafl | carapace set, feather cape, carapace shield | meat platter, misthare supreme, salad |
  | Ashlands | 19-20 | Ashlands swords, axes, maces and spears | flametal set, ash cape, flametal shield | piquant pie, scorching medley, berry broth |
  | Deep North | 20 | as the Ashlands (the game has no Deep North gear yet) | as the Ashlands | as the Ashlands |

  Levels stop at 20, so the Ashlands start at 19-20 and the Deep North at 20.
- **The hiring file:** all of this is in a new file, `BepInEx/config/villagers.hiring.yaml`, written with these defaults the first time
  you start the game. Each biome has `spawn`, `levels`, `weapons`, `armor`, `armor_chance`, `extras` (shields) and `food`. Edits are read
  within 3 s, and on a server the server's copy is sent to everyone. Turning a biome's `spawn` on or off needs a restart, because the
  game sets its spawn list once at start.
- Some Mistlands and Ashlands item names are from memory; a wrong one is skipped with "Unknown item in config" in the log, and the
  rest of the gear still comes.
- A wanderer's hover now says where they're from and their level: "Wandering villager from the Swamp, Level 8".
- `SpawnBiomes`, `StarterWeapons`, `StarterArmor` and `StarterFood` under `[3 - Spawning]` are no longer used. `SpawnEnabled`,
  `SpawnChance` and `SpawnInterval` still are.

## What 0.22.0 adds (the animal keeper)

- **New job: Animal keeper** (cycle the job with the role key, or pick it on the settlement panel). They look after your tamed
  animals inside the settlement: chickens, boars, wolves, lox, and any other tamed animal that eats.
- **Feeding:** every few seconds they look for hungry tamed animals. For each, they pick a food that animal eats (the game's own
  list for it) that the chests hold the most of, fetch up to 10 (`KeeperFoodFetch`), walk over and put one down at its feet for every
  hungry animal of that kind close by. The animal eats it the way it eats anything you drop, so being fed and breeding work exactly as
  when you feed them yourself. Gatherers and other villagers leave that food alone for a minute.
- **Eggs:** they pick up eggs (`KeeperCollect`) and store them in the Farm or Storehouse, but leave eggs to hatch while there are fewer
  than 8 hens and chickens in the settlement (`KeeperHatch = ChickenEgg=Hen Chicken:8`).
- **As a second or third job:** a villager with Keeper on their list switches to it when some of the settlement's animals are hungry
  (the share that are hungry counts as how short the job is).
- They work outdoors, so they take shelter in heavy rain like the other outdoor jobs.
- **Not done:** no catch-up while you're away (animals only get hungry while someone is near anyway), and no pasture markers.
- Settings are under `[23 - Animal keeper]`.

## What 0.21.0 adds (the villager list and map pins)

- **Press O** (`RosterKey`), or **All my villagers** on the settlement panel's Overview, for a list of every villager you've hired,
  wherever they are in the world: name, level, job (or following, waiting), what they're doing, and how far and which way they are
  from you. **Map** opens the big map on them.
- **Fallen villagers** are on the list too, in red, with when they'll be back ("back in about 6 min").
- **Map pins:** every one of your villagers has a pin on your map, named "Ylva (Woodcutter)" or "Ylva (fallen, back in about 6 min)".
  The pins are drawn by the mod, aren't saved into your map, and move every 10 s (`RosterSeconds`). `MapPins = false` turns them off;
  `PinIcon` picks which of the map's five pin icons they use (3 by default, the fourth from the left).
- **How it knows:** only the server has every villager, so your game asks it for your list every 10 s while pins are on or the list is
  open. The server answers from the list it already keeps to decide who runs each villager, so it costs it almost nothing. A villager
  far from every player shows where they were last saved.
- These settings are your own (not the server's), under `[22 - Villager list]`.

## What 0.20.0 adds (levels 1 to 20)

- **Every villager has a level from 1 to 20, and each level is 5 skill levels in every skill.** A level 1 villager has 5 in spears,
  swords, bows, blocking, axes, pickaxes and the rest; level 10 has 50; level 20 has 100.
- **Skills now work for villagers the way they do for you.** The game gives skills only to players and rolls every other creature's
  hits at close to full damage. Villagers now roll like a player with their skill: about 25% to 55% of the weapon's damage at
  skill 5, about 55% to 85% at skill 50, and 85% to 100% at skill 100. Blocking uses their level the same way.
  **This means low-level villagers hit weaker than in 0.19.0**, where every villager rolled near full damage: a level 1 villager
  does a bit under half the damage per hit, a level 10 villager about 70%. Set `Levels = false` to go back to the old rolls.
- **Work uses it too.** Axes on trees and pickaxes on rocks roll with the same skill, so a level 1 woodcutter or miner takes roughly
  twice as many swings as before (`LevelsInWork = false` keeps the old rolls for work only). Higher levels also fish faster
  (a cast takes half as long at level 20) and add more while you're away (x0.55 at level 1, x1 at level 10, x1.5 at level 20;
  `LevelsSpeedWork`).
- **How they gain levels (the default, all in `[21 - Levels]`):** 1 experience for each hit they land on a creature (`XpPerHit`), and
  1 for each unit of work (`XpPerWork`): a swing that damages a tree or rock, 4 items stored, 2 crops or saplings planted, half a
  craft, a third of a fish. Level L to L+1 takes 50 × L (`XpPerLevel`): 50 for level 2, 500 for level 11, 9,500 to reach 20.
  By my estimate a villager swinging at work all day earns a few hundred, so the first levels come in a day and level 20 takes
  a few weeks of play; `XpPerLevel` changes the pace.
  The owner gets a message when one levels up.
- **Starting level:** new villagers roll between level 1 and 3 (`StartLevel`, `StartLevelMax`). Villagers you already have start
  at level 1. The level comes back with a villager after death and respawn.
- **Where it shows:** the hover text (your own villagers also show experience, like "Level 4 (120/200)"), the panel's worker rows,
  the wheel's list, `villager_debug` and `villager_list`.
- **`villager_level 10`** (admin) sets the level of the villager nearest you, for testing.

## What 0.19.0 adds (hunters and fishers)

- **Two new jobs, Hunter and Fisher.** They come after Blacksmith on the J cycle, can be a second or third job (H, Shift+H),
  show in the panel, hover text and `villager_debug` like any other job, shelter from heavy rain, and go to bed at night.
- **Hunter:** goes after wild animals (`HuntTargets`: deer, boar, necks and hares by default) up to 80 m from the banner (`HuntRange`).
  With a bow and arrows in their pack they shoot from about 20 m (`HuntBowRange`); otherwise they use their best melee weapon up close.
  After a kill they wait by the body for up to 20 seconds and pick up what it drops (`HuntItems`: meat, hides, leather scraps,
  feathers, antlers, trophies), then go back to hunting and store the haul in the settlement's chests when their pack is full
  or nothing is left to hunt. Tamed animals are never hunted. An animal that keeps away from them for 25 seconds is left alone
  for 2 minutes.
- **Fisher:** finds a spot on the shore within 60 m of the banner (`FishRange`), takes bait from the settlement's chests and fishes
  with a fishing rod from their pack. The water's biome decides the fish and the bait (`FishTable`: perch with plain bait in the
  Meadows, pike with Black Forest bait, trollfish with swamp bait, tuna with ocean bait and so on). Each cast takes 45 seconds
  (`FishSeconds`), uses one bait and lands a fish 60% of the time (`FishChance`). A villager can't play the game's reeling, so the
  catch is rolled; the rod and the bait still have to be there.
- **Choosing between jobs:** the stock targets gain `AnyMeat:20` and `AnyFish:15`, which count everything a hunter or fisher brings in,
  so a villager with Farmer and Hunter goes hunting when meat runs low. These are added for you if your `StockTargets` line has neither.
- **While away:** each hunter adds 4 raw meat a day, and each fisher 3 fish a day of the kind whose bait your chests hold most of,
  using one bait a fish. Added to your `CatchUpOutput` line if it has no Hunter or Fisher.
- New config section `[20 - Hunting and fishing]`. Ideas for both jobs come from Vikings for Hire and Viking Companions; the code is new.

## What 0.18.0 adds (biome traders and the trader file)

- **Each trader sells one biome.** Like Vikings for Hire, a trader is a Meadows trader, a Black Forest trader, a Swamp trader and so on,
  and sells everything on that biome's list. There's also Ocean (serpent and sea goods) and Mixed (every list together).
- **Setting it:** a new trader sells the biome they stand in. The trader's owner opens the trade window and presses **Change biome**,
  which steps through Meadows, Black Forest, Swamp, Mountain, Plains, Mistlands, Ashlands, Deep North, Ocean, Mixed and back to
  "where they stand". The choice is saved on the trader, so it's the same for every player.
- **When a biome opens:** a biome's goods are for sale once its boss is beaten, the same rule as before: Meadows from the start,
  Black Forest after Eikthyr, Swamp after The Elder, Mountain after Bonemass, Plains after Moder, Mistlands after Yagluth,
  Ashlands after The Queen, Deep North after Fader. Each item can also wait for its own boss, and the old item ages still apply
  on top, so silver ore is sold after Bonemass and black metal isn't until Moder.
  A trader set to a biome that isn't open yet shows an empty buy side with a line like "Astrid sells Swamp goods once The Elder is beaten."
  Selling to them still works.
- **The trader file:** `BepInEx/config/villagers.traders.yaml`, written with the full defaults the first time the game starts.
  It has the trader settings, one list per biome (`Item: amount, price` and an optional boss), what traders buy (`buys`) and the item ages (`ages`).
  Every line is explained at the top of the file. Edit it while the game runs: changes are read within about 3 seconds, and an open
  trade window redraws. On a dedicated server, edit the server's copy: players' games get it when they join and again whenever it
  changes, and their own copy is ignored while they're on that server. Delete the file to get the defaults back. A line the reader
  doesn't understand is skipped and named once in the log; if the whole file can't be read, the last good copy stays in use.
- **`gate` setting:** `bosses` (the default, above), `known` (an item is for sale once you've had it yourself, like a recipe unlocking),
  `either` (one or the other) or `off` (everything, always).
- **What moved out of `villagers.valheim.cfg`:** `TraderStock` is gone (replaced by the biome lists), `TraderBuys` is now `buys`,
  `TraderItemAges` is now `ages`, and these moved into `settings:` in the trader file: `TraderWindow`, `TraderPaysOwner`,
  `TraderSkipsOwnGoods`, `TraderDailyStock`, `TraderItemOfTheWeek`, `TraderWeeklyStock`, `TraderWeeklyPrice`, `TraderRisePerBuy`,
  `TraderMaxRise`, `TraderSellsStorehouse`, `StorehouseMarkup`, `TraderBuysValuables`, `TrophyPrice`, `MarketDefaultDemand` and
  `MarketRecoveryDays`. Their old lines stay in the .cfg but aren't read any more; you can delete them. If you had changed any of them,
  copy your values into the trader file.
- Prices players have sold down, the daily stock and the sales book carry over unchanged.

## What 0.17.2 fixes (armor did nothing)

- **Armor works.** The game only takes armor off a hit when the one hit is a player (`Character.RPC_Damage` checks `IsPlayer()`
  before `GetBodyArmor()`). Villagers aren't players, so their helmet, chest, legs and cape gave nothing, and Eikthyr's hits landed in full.
  Now the villager's armor is applied with the game's own `HitData.ApplyArmor`, at the same point as a player's (after blocking and
  resistances), and one worn piece loses durability per hit as a player's does (so the repairer has work after fights).
  With the full bronze set (24 armor), a 20-damage hit comes down to about 4.
- **No monster penalties.** The same method treats anything that isn't a player as a monster: a hit on one that isn't "alerted" can count
  as a sneak attack (several times the damage), and a staggered one takes double damage. Villagers' own AI often isn't "alerted", since
  our combat code drives them. Villagers now get neither.
- `villager_debug` shows each villager's armor, and with `DetailedLog` on, each hit is logged: damage before, damage after armor, and
  whether they were staggered.
- New config under `[13 - Combat]`: `ArmorWorks` and `PlayerDamageRules`, both on. Turn one off to compare.
- **Health still comes from food.** A villager with nothing to eat has 25 health, like a player with no food, and armor can't save that
  against a boss. Give fighters three good foods in their pack (`villager_debug` shows their health and food).

## What 0.17.1 fixes

- **Build fixes:** `RouteMemory.Book` is internal (it was private but used by the internal `Handle`);
  `ZNetScene.FindInstance(ZDO)` now returns a `ZNetView` (`Patrol.cs`); the trade window reads the mouse through `ZInput`.
- **Chests open on another player's PC.** The game's `Container.IsInUse()` only knows about the PC it runs on, so a villager
  run by one PC could take over a chest another player had open, and that player's moves stopped being saved (items doubled
  or lost). The opener's game now marks the chest open (`vlg_inuse`), villagers on other PCs leave it alone, and the PC that
  hands a chest to an opener keeps off it for 5 seconds until that mark arrives. A mark left by a player who quit is ignored.
  This covers every job that uses chests, the repairer and catch-up included.
- **Who-runs-it reason.** The server used to write its reason into each villager every second (it includes distances), which
  meant constant network updates and two games writing the same villager. It now stays in the server's memory;
  `villager_debug` on a PC asks the server and prints the answer when it comes.
- **Leaving a world** clears the mod's shared lists and caches, so the next world starts clean, and remembered routes are
  written before the world is saved on the way out.

## What 0.17.0 adds (combat: rolls, healing and tank pulls across games)

The rest of phase 6's "left for later" list, in `src/Combat/CombatDriver.cs` and the new `src/Combat/DodgeGuard.cs`.

- **Rolling out of the way:** when an enemy swings at a villager, they now sometimes roll instead of blocking (`DodgeChance = 0.3`, then
  `BlockChance` as before for the rest). The roll goes to whichever side is open (or back), never off a drop, uses the player's own dodge
  animation and costs 15 stamina (`DodgeStamina`). A swing that lands during the roll misses, as it does for a player; area damage and
  fire on the ground still hurt. Tanks never roll (they hold the enemy's attention). With nowhere to roll, they block instead.
- **Healers help friends run on other games:** a Healer gave meads only to you when your game ran them, and only to villagers run on the
  same game. Now they help you and any of your villagers nearby, whichever game runs them; the mead reaches the right game, and a friend
  given one isn't given another until it wears off. You get "... gave you Minor healing mead" either way.
- **Tanks pull enemies run on other games:** in multiplayer the enemy a Tank fights is often run by another player's game. The Tank now
  asks that game to turn the enemy on them (every 6 s, within 8 m), so pulls work in a group as they do alone.
- **The roles and formations menu** on that list is already done: the companion wheel (0.11.0) has a Formation slice and, for the
  villager you look at, a Role slice. Nothing else was needed there.
- **New settings** in `[13 - Combat]`: `DodgeChance`, `DodgeStamina`. `villager_debug` counts each villager's rolls.

## What 0.16.0 adds (roads and trouble spots)

The two things phase 10 left for later, in `src/Move/RouteMemory.cs` and `src/Move/Mover.cs`.

- **Roads between settlements:** a good walk from one settlement to another (both banners loaded, 12 m or longer, stuck at most once)
  is kept as a road in the settlement it started from, with up to 64 corners. A later walk between the same two settlements uses it
  either way round: the villager joins it at the nearest corner within 25 m that they can see, walks it with no path search, and from
  its last corner searches the short last stretch to where they're going. A road is checked for a clear line first and dropped if
  something now blocks it or a villager gets stuck on it, like a route. Up to 20 per settlement (`MaxRoads`).
  Villagers walk between settlements only now and then today (called over with "Gather around me", or going back home after it), so
  roads help those walks and any later feature that sends villagers to another settlement.
- **Steering round trouble spots:** when a fresh path runs through a trouble spot (a 4 m square where villagers got stuck 5 times or
  more), the mover adds a corner 4 m to one side of it (6 m if 4 doesn't work), where there's ground, no fire, and a clear line both ways.
  Where there's no clear way round, such as a doorway or a narrow bridge, the path stays as it was. At most 3 detours a path.
- `villager_routes` and the panel now say "N routes and M roads to other settlements"; `villager_debug` counts trips on roads and
  detours, and the mover reads "following a remembered road".
- **New settings** in `[18 - Route memory]`: `Roads`, `MaxRoads`, `SteerAroundTrouble`.
- **Left unfinished:** a walk to a place outside any settlement (a far mine, a dungeon) still isn't remembered. Roads need both
  settlements loaded at once, so settlements more than about 150 m apart don't get one unless two players are near them.

## What 0.15.0 adds (portals, dungeon doors and ships)

- **Through portals** (`src/Move/Travel.cs`): step through a portal and your followers within 25 m (`FollowThroughRange`) come out
  behind you. Your game notes who was with you when the teleport starts and, once you arrive, whoever runs each follower moves it;
  the server moves the ones nobody has loaded any more, pack and all, the same way the call key (G) does.
- **Portal rules kept:** a follower carrying ore, metal or anything else a portal won't take stays where they are, switches to Wait,
  and you get a message naming the item ("Astrid waits here: they carry Copper ore..."). Worlds with the "teleport everything"
  setting let them through. `FollowersObeyPortalRules = false` lets followers through whatever they carry.
- **Dungeon doors:** going into a crypt, a cave or any other dungeon is a teleport too, so the same code brings your followers in
  and out. There are no item rules for doors.
- **Ships** (`src/Move/Ships.cs`): board a ship and your followers within 12 m (`BoardRange`) get on and take a place: one of the
  ship's own seats if it has any, otherwise a spot on the deck, kept clear of the helm and the mast. They're held in place while
  the ship sails, so they don't slide off or swim after it. They stay aboard while you swim or climb back on, and get off next to you
  once you're on land. Tell one to wait while aboard and they stay on the ship.
- **New settings,** `[19 - Travel]`: `FollowThroughPortals`, `FollowThroughRange`, `FollowersObeyPortalRules`, `FollowOnShips`, `BoardRange`.
- **Left unfinished:** followers on a ship don't fight (they sit tight until you land). A follower knocked out aboard lies where they
  fell and the ship can leave them behind. A ship with more followers than places leaves the rest swimming after you, as before.

## What 0.14.0 adds (the trade window)

- **The stall** (`src/UI/TradeWindow.cs`): E on a working trader opens a wood panel in the same look as the settlement panel.
  Buying is on the left: each item with its icon, how many come in one purchase, how many are left today, its price in coins
  (red when you can't afford it) and a Buy button. Selling is on the right: everything you carry that the trader buys, how many
  you have, what the next one fetches and what all of them fetch, with Sell 1 and Sell all buttons. Your coins are at the top.
  A line at the bottom says what happened ("Bought 5 Silver ore for 250 coins"). Esc, opening your inventory or walking away closes it.
- **Selling folded in:** using an item on the trader now opens the stall with that item first under Sell, in orange. Prices still
  drop as you sell and recover over `MarketRecoveryDays`, exactly as before; only the two-step "use it again within 6 seconds" is gone.
- **Nothing from an age you haven't reached:** every item has an age, set by the new `TraderItemAges` list, and the trader only sells
  it once that age's boss is beaten, whatever its `TraderStock` line says. Beating Bonemass opens the Mountain (silver) age, so the
  trader sells silver ore and silver; black metal waits for Moder (the Plains age). The Storehouse surplus a friend buys from your
  trader follows the same rule, for the friend.
- **Stock ages fixed** in the default `TraderStock`: carrot seeds and bronze move to Eikthyr (Black Forest), turnip seeds to the Elder
  (Swamp), onion seeds to Bonemass (Mountain), and **silver ore** is new at Bonemass. Iron stays with the Elder, black metal, barley and
  flax with Moder, eitr and carapace with Yagluth. **A config file you already have keeps its old line**, so delete the `TraderStock`
  line (or the whole `Villagers` config file) to get the new one. The age list catches anything sold too early either way.
- **Item of the week, changed:** up to 0.13.0 it came from the *next* age, at double price, on purpose as a taste of what's ahead.
  That broke the "nothing from the next age" rule, so it now comes from the **newest age you've reached** (the last boss you beat),
  at a quarter off (`TraderWeeklyPrice = 0.75`), with its own `TraderWeeklyStock` on top of the daily stock. It's shown in yellow at
  the top of the Buy side.
- **The old way is still there:** `[12 - Crafting and trade] TraderWindow = false` brings back the game's shop window for buying and
  "use an item twice" for selling. If the stall fails to build, the game's shop opens instead and the log says why.
- **Left unfinished:** no quantity box (buy one stack at a time, as with Haldor). Prices the trader pays don't show for items you
  don't carry.


## What 0.13.0 changes (the new look)

Only how the settlement panel and the companion wheel look. Every button, slice, key and rule works as in 0.12.0.

- **Both screens** (`src/UI/UiKit.cs`): the game's own wood panel, button sprites (with their highlight and pressed looks), tab sprites,
  dark inset boxes, the braided divider line, the Averia Serif font with a thin dark edge, orange headings and beige text, and the
  game's scrollbar style through Jötunn. Text is bigger: 26 for titles, 20 for headings, 17 for body text, 15 for small print.
  Every sprite is looked up by name; if the game renames one, that piece falls back to a plain box and the log says which.
- **Settlement panel** (1100 by 720): real tabs, with the open one drawn selected and its name orange.
  - **Overview:** the raid alarm in its own box (red with a warning mark when on), six count tiles (villagers, in bed, knocked out,
    hungry, idle, no bed), a scrolling "Needs a look" list, the action buttons, the coins with the coin icon, and a scrolling box
    for "While you were away" and the routes.
  - **Villagers:** one scrolling list instead of pages. Each row has the name in orange, the jobs and role, what they're doing,
    a health bar, three food bars and the flags, with the same buttons on the right. The list keeps its place after a button.
  - **Stock:** each target as a tile with the item's own icon, its game name, "have / target" and a bar (green, yellow, red).
    The right side lists what the chests hold most of, with icons, then the catch-up output and the edit buttons.
  - **Buildings:** a card for each sign with an icon for its kind (bed, shield, meat, hammer, coins, cultivator, wood).
- **Companion wheel:** a round wheel drawn in game colours, with an orange rim. The slice the mouse points to lights up orange;
  it's picked by the mouse's direction from the middle, so you don't have to land on the slice. The small circle in the middle
  picks nothing, so letting go there closes the wheel as before. Item icons on the slices (hammer, torch, sword, shield, spear,
  meads, and each role's weapon), the current formation, role and hold back marked "now", and the slice's name and tip in the
  middle. Below it, a wood panel lists who's with you with health, stamina and eitr bars, and the same flags as before.
  The screen dims a little while the wheel is open.
- **Left unfinished:** the panel's size is fixed, so on a very small window it may reach the edges. The Buildings tab shows up to 40
  signs. Icons come from game items, so modded items without icons show their name only.

## What phase 10 adds (0.12.0)

- **Route memory** (`src/Move/RouteMemory.cs`): each settlement remembers the routes its villagers walked well (inside the settlement,
  12 m or longer, `MinRouteLength`, stuck at most once on the way), kept as their corners only. A later trip that starts on or near a
  remembered route (within 4 m of one of its corners) and ends where it ends walks it at once, with no path search and no new search
  every 2 s. Routes work both ways round. Up to 40 per settlement (`MaxRoutes`); the least used go first.
- Before each use, the route is checked for a clear line between its corners (doors don't count, villagers open them). If something now
  stands in the way, or a villager gets stuck on it, the route is forgotten and the trip searches as before.
- **Trouble spots:** where the stuck check fires 5 times or more (`TroubleCount`) in the same 4 m square. The panel's Overview lists the worst
  three ("Villagers keep getting stuck 12 m north-east of the banner (stuck 7 times)"), so you can see where to clear a path or add steps.
- The routes and trouble spots are kept on the banner (written at most once a minute, by the game that runs the banner), so they last between
  sessions. The panel has **Forget remembered routes**; the console has `villager_routes` (list) and `villager_routes clear`.
- `villager_debug` shows the settlement's routes, how many trips each villager made on remembered routes, and the totals; the mover's state
  reads "following a remembered route" when it's using one.

Left unfinished in phase 10 (0.16.0 adds roads between settlements and steering round trouble spots):
- Only trips inside a settlement are remembered, not the walk between settlements or to a far mine.
- A route isn't shortened as villagers find better ways; it's replaced only when a trip between the same two places is 2 m shorter.
- Trouble spots aren't avoided yet, only listed (avoiding them needs a path search that can be told to steer around a place).

## What phase 9 adds (0.11.0)

- **Companion wheel** (`src/UI/CompanionWheel.cs`): hold T (`WheelKey`), point at a slice and let go. Slices ending in ">" open more
  slices, and the wheel then stays open until you click one (or press T again). "With you" means your followers plus your villagers
  waiting within 40 m (`WheelReach`). Under the wheel: each one's health, stamina, eitr, knocked out, holding back and what they're attacking.
  - **Follow me**, **Wait here**, **Work here** (at the settlement you stand in), **Gather around me** (they come close for 20 s),
    **Call back** (as G).
  - **Attack my target:** the creature nearest the middle of your view when you opened the wheel (within 50 m, in plain sight). Everyone
    goes for it first, up to 40 m away (`WheelAttackRange`), for 30 s or until it dies, even a creature that isn't fighting.
  - **Hold back** on or off: followers only fight what's within 6 m and coming at you or them; melee fighters wait for enemies to close
    instead of chasing (archers and mages still shoot). Since 0.30.0 this is the Defensive choice on the Stance slice.
  - **Formation >**: Auto (as in phase 6), Wedge, Column, Ring or Spread out (a wide line 3.5 m apart). The pick holds until you choose Auto.
  - **(Name) >**, when you were looking at one of your villagers as you opened it: Follow, Wait, Work here, **Role >** (pick one of the five
    outright), Open pack, Drink a healing mead (now, if they carry one and are hurt), Help up (when knocked out), Stop attacking.
- The wheel doesn't open while you place a building piece, or with a window or the chat open.

Left unfinished in phase 9:
- The wheel is a ring of buttons, not drawn pie slices; it picks by where the mouse is, not by direction alone.
- Orders go to villagers loaded near you; a follower left far behind doesn't hear them until it's near again (Call back still works).
- T may clash with another mod or a key you've set in the game; change `WheelKey` if it does.

## What phase 8 adds (0.10.0)

- **Settlement panel** (`src/UI/SettlementPanel.cs`): press E on the settlement banner, or Y anywhere inside the settlement (`PanelKey`).
  The mouse shows and you stop moving while it's open; Y or the Close button shuts it. It has four tabs:
  - **Overview:** the raid alarm, how many villagers are in bed, knocked out, hungry, idle or without a bed, coins in the chests, and a list of
    what needs a look (someone knocked out with the seconds left, nothing to eat, idle over a minute and why, missing patrol points, no Storehouse
    or Tavern sign, full chests). Buttons: **Sound the alarm** (everyone takes cover for 2 minutes, `AlarmMinutes`), **Clear the alarm**, and
    **Call everyone to the banner**. The last catch-up summary is on the right.
  - **Villagers:** one row each (7 a page): name, jobs, which job they're on now, fighting role, a guard's shift and route, health, food,
    flags (knocked out, in bed, hungry, idle, far from players, called) and their status line. Buttons per row: **Job**, **2nd job**,
    **3rd job**, **Role** (each steps on to the next, like J, H, Shift+H and U), **Call** (comes to the banner for 20 s), **Work here** or
    **Stop work**, **Bed** (then press E on a bed, like K), and for guards **Shift** and **Route** (then E on lights, like L).
  - **Stock:** the stock targets against what the settlement holds, shortages first and coloured, the items the chests hold most of, and what
    each job adds per day while you're away. Buttons open the Storehouse targets, the Tavern's meals and the Blacksmith's orders for editing
    (the same text box as Shift+E on the sign).
  - **Buildings:** every building sign with its role, name, distance, and its residents and beds or what it holds.
  - **Requests** (added in 0.29.0): what villagers ask the Blacksmith, Cook and Brewer for. See "What 0.29.0 adds".
- Only your own villagers take orders from the panel (others show "works for ..."). Anyone can look.

Left unfinished in phase 8:
- Villagers who live here but aren't loaded near you don't show (the panel says so).
- The tables don't scroll; long lists are paged or cut at 14 to 20 lines.
- The panel is plain boxes and text on the game's wood panel; no icons yet.

## What phase 7 adds (0.9.0)

- **Catch-up while away** (`src/Settlement/CatchUp.cs`): a settlement only runs while someone is near enough for the game to load it.
  The banner now notes the time every 10 s. When it loads again after at least a quarter of a game day (`CatchUpMinDays`), it waits 10 s for
  the villagers to load and then adds the work of the time away, up to 3 game days (`CatchUpMaxDays`):
  - each worker adds a set amount per game day to the settlement chests, as far as there's room (`CatchUpOutput`: woodcutter 30 wood,
    miner 20 stone, gatherer 8 raspberries, farmer 6 of the crop your chests hold most of, cook 4 cooked meat from 4 raw meat in the chests);
  - stokers and blacksmiths fill the settlement's fires and lights back up with fuel from the chests;
  - every worker eats 2 food a day from the chests (`CatchUpMealsPerDay`);
  - workers found outside the settlement are brought back to the banner.
  You get a message ("While you were away (1.4 days): Wood +84, Stone +56, meals eaten 12"), and the banner's hover and `villager_debug` keep it.
- **Distance slowdown** was already in since phase 2 (villagers with no player within 60 m think every 2 s instead of twice a second).
  Phase 6 adds the fighting side (far villagers fight with the game's AI), and `villager_debug` now says when a villager is in that mode.
- **Idle reasons** were already in since phase 3 (`villager_debug` and the status say why a worker isn't working).

Left unfinished in phase 7:
- Only the game that holds the banner catches up, and it can only bring home the villagers it runs itself.
- Farms don't grow or get replanted while away (the farmer's amount is a flat number), traders don't sell, and the Blacksmith makes nothing.
- The time away counts from the last time the banner was loaded, so time spent near the settlement with it loaded never counts twice.

## What phase 6 adds (0.8.0)

Villagers now fight like players instead of with the monster AI (`SmartCombat`, on by default; off gives the old fighting back).
Past 60 m from every player, the game's AI still fights for them, to save work.

- **One shared enemy list** (`src/Combat/Threats.cs`): twice a second each game lists the hostile creatures near its villagers and whom
  each one is after. Villagers read that list instead of each searching. At most 2 combat decisions are made per frame (`CombatDecisionsPerFrame`).
- **Decisions and reactions** (`src/Combat/CombatDriver.cs`): whom to fight and where to stand is decided every 0.5 to 1.5 s, or at once when
  hit, when the target dies or when health drops below a quarter. Target order: what you hit last (focus fire), whoever is after them,
  whoever is after you, whoever is after another of your villagers, then the nearest. They swing in bursts of 1 to 3 with a pause after.
  When an enemy that is after them swings within reach, they raise their shield after 0.1 to 0.35 s, and miss the moment about one time in
  seven (`BlockChance`). A block raised right as the hit lands is a parry, as for you. Low on stamina they hold back and block;
  under a quarter of their health they back off (not tanks).
- **Roles** (`src/Combat/CombatRole.cs`): look at your villager and press **U** to cycle Melee, Tank, Archer, Mage and Healer.
  The gear decides whether they can play it, and the hover says why not:
  - Melee (default): best melee weapon, plus a shield when a hand is free.
  - Tank: needs a shield. Stands between the enemy and you (or the settlement), and pulls the enemy's attention every 6 s.
  - Archer: needs a bow or crossbow and its ammo. Keeps about 12 m away (`RangedDistance`), shoots only with a clear line, and switches to melee
    when something gets within 4 m.
  - Mage: needs an elemental staff and food that gives eitr. Eitr fills from food like yours (`EitrRegen`); out of eitr they fight with melee.
  - Healer: needs healing meads or a support staff. Gives a healing mead to you or a villager under half health (`HealerHelpsBelow`), casts a
    support staff (shield, summons) every 20 s while friends fight, and helps knocked-out friends up.
- **Focus fire** (`src/Combat/FocusFire.cs`): when you hit a creature, your companions nearby go for it first for the next 10 s.
- **Knocked out instead of killed** (`src/Combat/KnockOut.cs`): a hit that would kill a hired villager leaves them lying on the ground at 1 health.
  Monsters lose interest in them. Another of your villagers within 20 m runs over and helps them up after 3 s, or anyone can press **E** on them.
  They get up with a quarter of their health (`ReviveHealth`). After 90 s down (`DownSeconds`), or a creature hitting them again once the
  first 3 s are over, they die as before (tombstone, back at the banner later). Burning, poison and your own stray swings don't finish them.
- **Formations** (`src/Combat/Formation.cs`): followers walk single file on a cleared path or under a roof, in a wedge behind you in the open,
  and stand in a ring around you when you stop. Over 30 m away, or in a fight, the usual following and fighting take over.
- **Raid alarm** (`src/Combat/RaidAlarm.cs`): sounds when one of the game's raids is on near the settlement, or when 4 or more enemies
  (`RaidEnemyCount`) are inside it, and stays on 30 s after the last sign of trouble. You get a message when it starts. Workers run for
  their house or the tavern and fight only when an enemy after them gets within 6 m (`CorneredRange`). Guards head for the trouble.
- **Guard patrol routes** (`src/Settlement/Patrol.cs`): look at your guard, press **L**, press E on up to 12 lights in order (standing torches,
  braziers, sconces, fires; a number shows over each), then E on the guard. L again cancels; finishing with no lights clears the route.
  - The guard walks a smooth curve through the points, pauses 3 s at each (`PatrolPause`) looking around, and loops when the last point is
    within 15 m of the first (`PatrolLoopDistance`), otherwise walks there and back. Two guards on one route start apart.
  - A light's hover says "Patrol point 3: Bjorn". The guard's hover shows the route, the next point and the shift, and warns when a light is gone
    (missing points are skipped).
  - Guards top up a light below 30 % fuel from their pack, the Storehouse or any settlement chest (`GuardFuelTopUp`).
  - They leave the route for enemies within 25 m (`GuardEngageRange`) and come back to the nearest part of it afterwards. When the raid alarm
    sounds they go to the route point nearest the trouble.
  - With the hammer out you see your guards' routes drawn on the ground.
- **Shifts:** **Shift+L** on a guard cycles all day (as before: always on duty), day (evening and bed with the others) and night (sleeps
  through the working day, in their own bed, so give them one in the Guardhouse, and walks the route from evening to dawn).
- `villager_debug` adds the role, the fight, eitr, the shared list size, knocked out, raid alarm, formation, patrol and shift.

Left unfinished in phase 6:
- Dodging, and blocking stamina beyond a flat cost per block.
- Healers give meads only to you (on your own game) and to villagers run on the same game as the healer.
- Tank taunts and the raid alarm read only what the healer's or tank's game can see; a tank can't pull an enemy that another game runs.
- Archers shoot with whatever draw the game gives a non-player (they may shoot weaker or shorter than you); check this in the test.
- No formation or role menu yet (that's the radial menu, see the plan below).

## What 0.7.1 fixes (after the first play of 0.7.0)

- **Gatherers fill their pack first.** They went to a chest after every single pick, because the short gap between two searches
  counted as "nothing left to gather". Now they keep picking until the pack is nearly full, or until a search really finds nothing left.
- **Lying in bed and sitting on chairs** (`src/Brain/Pose.cs`): at night villagers lie down in their bed with the player's sleeping animation,
  in the evening they sit on the Tavern chairs, and a trader sits on its Market seat. They get up by themselves for a fight, in the morning,
  or when something else needs them. Two villagers never share a bed or chair. Other players see it too.
- **A House sign no longer turns off every other chest.** In the log, after the House sign went up the settlement had "0 usable chests of 29".
  Chests only have to be inside a signed building once there's a sign for a work or storage building (Storehouse, Tavern, Blacksmith,
  Market, Farm). Chests in a House still never count, since those are the villagers' own.
- **Stamina:** a villager that runs out now walks until it's back to 75 % (was 30 %), so it stops running dry again and again.
- The Shift check for the second-job key uses the game's `ZInput`, as in your build.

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

Left for phase 4 to come back to (lying down and sitting came in 0.7.1): eitr meads aren't used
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

From 0.27.0 you can save your paths once instead: copy `Environment.props.example` to `Environment.props` (in the `Villagers`
folder), set `GamePath` and `BepInExPath`, and then `dotnet build -c Release` is enough. Set `DeployDir` there too and every build
copies the DLL into that folder for you (for example `<your Gale profile>/BepInEx/plugins/Villagers`).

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
  New in 0.7.1: `Character.m_collider` / `m_body` / `m_zanim` with `ZSyncAnimation.SetBool`, the animation names `attach_bed` and
  `attach_chair`, and `ZInput.GetKey(KeyCode)`. `Bed.m_spawnPoint` and the chair's `m_attachPoint` / `m_attachAnimation` / `m_detachOffset`
  are read by name (if one is missing, the villager lies or sits at the piece's own position instead).
  New in 0.8.0 (phase 6): `Character.GetAllCharacters` / `GetBaseAI` / `InAttack` / `GetEyePoint` / `GetCenterPoint` / `GetRadius` / `GetVelocity` /
  `SetHealth` / `IsAttached` / `InWater`, `BaseAI.IsEnemy` (patched by hand) / `GetTargetCreature` / `LookAt`, `HitData.GetAttacker` /
  `GetTotalDamage`, `Character.ApplyDamage` (patched by hand: if it's missing, the log says so and villagers die instead of being knocked out),
  `SharedData.m_attack.m_attackEitr` / `m_foodEitr` / `m_blockPower` / `m_buildPieces`, `Skills.SkillType.ElementalMagic` / `BloodMagic` / `Crossbows`,
  `Fireplace.Interact` / `GetHoverText` / `m_fuelItem` / `m_maxFuel` / `m_infiniteFuel`, `Heightmap.FindHeightmap`, `Humanoid.GetRightItem`,
  `LineRenderer` and `Shader.Find("Sprites/Default")` (the project may need a reference to `UnityEngine.CoreModule` only, which it has).
  Read by name, so they can't stop the build: `m_blocking` / `m_blockTimer` (blocking), `m_targetCreature` (tank pull), `RandEventSystem.m_randomEvent`
  with `m_pos` (raids), `Chat.SetNpcText` (numbers over patrol points) and `Heightmap.IsCleared` (paths for formations).
  New in 0.9.0 (phase 7): `EnvMan.m_dayLengthSec`, `Inventory.CanAddItem(GameObject, int)`, `SharedData.m_food` and `ZoneSystem.GetSolidHeight(pos, out height)`.
  New in 0.10.0 (phase 8): the project now references `UnityEngine.UI.dll`, `UnityEngine.UIModule.dll` and `UnityEngine.TextRenderingModule.dll`
  from `valheim_Data/Managed` (if one is missing there, delete its line in the `.csproj`). From Jötunn: `GUIManager.CustomGUIFront`,
  `GUIManager.Instance.CreateWoodpanel(parent, anchorMin, anchorMax, position, width, height, draggable)`, `GUIManager.Instance.AveriaSerifBold`
  and `GUIManager.BlockInput(bool)`. From Unity UI: `Text`, `Image`, `Button`, `EventTrigger`. Also `Inventory.GetEmptySlots`,
  `ZNetView.ClaimOwnership` and a four-argument `ZNetView.Register<int, long, long, Vector3>`.
  New in 0.11.0 (phase 9): `GameCamera.instance`, `Character.IsTamed` / `m_name`, `ZNetScene.FindInstance(ZDOID)`, `Player.InPlaceMode`,
  `KeyboardShortcut.IsUp` (BepInEx) and `ZNetView.Register<string, int>`.
  New in 0.12.0 (phase 10): `Physics.RaycastAll`, `Collider.GetComponentInParent<Door>()` and `ConsoleCommand` for `villager_routes`.
  Nothing new from the game itself. One thing to watch: the config now has fields named `CatchUp`, `CompanionWheel` and `RouteMemory`, the same
  as three classes; C# allows that, but if the compiler complains about one, rename the config field (for example `RouteMemoryOn`).
  New in 0.13.0 (the new look): from Jötunn, `GUIManager.Instance.GetSprite(string)` and `GUIManager.Instance.ApplyScrollRectStyle(ScrollRect)`.
  From Unity UI: `ScrollRect`, `Scrollbar`, `RectMask2D`, `Outline`, `SpriteState`, `Navigation`, filled images (`Image.Type.Filled`,
  `Image.FillMethod.Radial360`, `Image.Origin360.Top`) and `IPointerMoveHandler` / `IPointerClickHandler` for the wheel (Unity 2021.2 or later;
  if `IPointerMoveHandler` isn't found, tell me and I'll switch the wheel to reading the mouse each frame). Also `ItemDrop.ItemData.GetIcon()`,
  `Texture2D.SetPixels32` and `Sprite.Create` (the wheel's ring is drawn once in code, since the game has no ring sprite).
  Sprite names used, by name only, so a wrong one can't stop the build: `button`, `button_highlight`, `button_pressed`, `button_disabled`,
  `button_tab`, `button_tab_hover`, `button_tab_selected`, `text_field`, `BraidLineHorisontalMedium`, `bar_gradient`, `exclamation_mark`,
  `coins` and `bed`.
  New in 0.14.0 (the trade window): `Inventory.CanAddItem(GameObject, int)`, `Inventory.CountItems(string)`, `Inventory.RemoveItem(string, int)`,
  `ItemDrop.ItemData.m_gridPos` and `Input.GetMouseButton`. The sprite name `coin` (with `coins` and the Coins item's icon as fallbacks).
  New in 0.15.0 (travel): `Player.IsTeleporting()`, `Player.m_distantTeleport`, `ZoneSystem.GetGlobalKey(GlobalKeys)` with `GlobalKeys.TeleportAll`,
  `Inventory.GetAllItems()`, `ItemDrop.ItemData.SharedData.m_teleportable`, `Character.GetStandingOnShip()`, `Character.InWater()`, `Character.IsSwimming()`,
  `Ship.m_players`, `Ship.m_floatCollider` (a `BoxCollider`), the `ShipControlls` and `Chair` components (their fields are read by name),
  and a routed RPC with four arguments (`long, string, Vector3, Vector3`).
  New in 0.16.0 (roads): nothing new from the game; `FireZones.Inside(Vector3, out Fire)` with a discard (`out _`) needs C# 7.
  New in 0.17.0 (combat): `HitData.m_dodgeable`, `ZSyncAnimation.SetTrigger(string)` with the animation trigger `dodge`,
  `SEMan.AddStatusEffect(int, bool)` (the overload that takes a name hash), `StatusEffect.m_ttl`, `ZDO.GetOwner()`, `Character.IsTamed()`,
  `ZNetScene.FindInstance(ZDOID)`, and a routed RPC with four `long` arguments. If the Character.RPC_Damage hook isn't found, the log says
  "villagers' rolls won't avoid hits" and rolls still happen, without the miss.
  New in 0.17.2 (armor): `HitData.ApplyArmor(float)`, `HitData.ApplyModifier(float)`, `HitData.m_backstabBonus`,
  `DamageTypes.GetTotalPhysicalDamage()` / `GetTotalElementalDamage()`, `Character.IsStaggering()`, `ItemData.m_durability`,
  `SharedData.m_armorPerLevel`, and a Harmony finalizer. If `HitData.ApplyResistance` isn't found, the log says "villagers' armor is applied
  before blocking instead" and armor still works.
  New in 0.18.0 (biome traders): `WorldGenerator.instance.GetBiome(Vector3)` with `Heightmap.Biome`, `Player.IsKnownMaterial(string)`,
  BepInEx's `Paths.ConfigPath`, and `ZRoutedRpc.Register(string, Action<long>)` / `Register<string>` with `ZRoutedRpc.Everybody`.
  New in 0.19.0 (hunters and fishers): `Character.GetAllCharacters()`, `Character.IsTamed()` / `InWater()` / `GetHealth()` / `GetRadius()`,
  `Humanoid.StartAttack(Character, bool)`, `ZoneSystem.GetGroundHeight(Vector3, out float)` with `m_waterLevel`, `WorldGenerator.GetBiome`,
  `Inventory.RemoveItem(string, int)` and the item names `FishingRod`, `FishingBait...` and `Fish1` to `Fish12` (wrong names only give a log line).
  New in 0.20.0 (levels): `Character.GetSkillFactor`, `GetRandomSkillFactor` and `GetSkillLevel` (each taking a `Skills.SkillType`; patched by
  name, so a missing one gives a log line, not a build error), `HitData.GetAttacker()`, `ZNetView.Register<float>`, `Player.GetPlayerID()`.

  New in 0.21.0 (villager list): `Minimap.instance.AddPin(Vector3, Minimap.PinType, string, bool, bool)` and `RemovePin(PinData)`,
  `Minimap.PinType.Icon4`, `Minimap.SetMapMode(Minimap.MapMode.Large)` and `ShowPointOnMap` (looked up by name, so a missing one only
  opens the map), `ZDO.GetVec3` / `GetBool`.
  New in 0.22.0 (animal keeper): `Tameable.IsHungry()`, `MonsterAI.m_consumeItems` (List<ItemDrop>),
  `ItemDrop.DropItem(ItemDrop.ItemData, int, Vector3, Quaternion)`, `Character.IsTamed()`, `Character.IsDead()`.
  New in 0.23.0 (biome wanderers): `Heightmap.Biome.AshLands`, `Heightmap.Biome.DeepNorth`, `Heightmap.Biome.Mistlands`,
  `WorldGenerator.instance.GetBiome(Vector3)`.
  New in 0.24.0 (errands): `Character.OnDeath` (patched, prefix), `Character.m_lastHit`, `HitData.GetAttacker()`,
  `Player.m_customData`, `ZDO.m_uid.ID`, `ZNetView.Register<long, int>`.
  New in 0.25.0 (markers and brewer): `Fermenter.GetStatus()`, `Fermenter.Status.Ready` / `.Empty`, `Fermenter.m_conversion`
  (`ItemConversion.m_from` / `m_to`), `Fermenter.m_name`, `Fermenter.m_nview`, and the fermenter calls `"RPC_Tap"` and
  `"RPC_AddItem"` (strings, so a wrong name builds fine but does nothing: the log says "tapped a fermenter" with nothing happening).
  New in 0.26.0 (game rules): `ZDOVars.s_inUse`, `CamShaker`, `EffectList.Create` returning `GameObject[]`, `Attack.Start`,
  `Attack.DoMeleeAttack`, `Attack.m_character` / `m_weapon`, `Humanoid.BlockAttack`, `Humanoid.GetCurrentBlocker()`, `Projectile.OnHit`,
  `Projectile.m_owner`, `Character.IsOnGround()`, `Character.InWater()`, `HitData.HitType.Fall`, and the speed fields `m_walkSpeed`,
  `m_speed`, `m_runSpeed`, `m_swimSpeed`, `m_crouchSpeed`, `m_turnSpeed`, `m_runTurnSpeed`.
  New in 0.27.0 (speed-ups): the `ZDO` methods taking an `int` key (`GetInt(int, int)`, `GetLong`, `GetFloat`, `GetString`,
  `GetBool`, `GetVec3`, `Set(int, ...)` including `Set(int, bool)`), `string.GetStableHashCode()`, `Heightmap.IsCleared(Vector3)`,
  `Rigidbody.linearVelocity` (Unity 6; on an older Unity write `velocity`), `Object.FindObjectsByType<T>(FindObjectsSortMode)`,
  `Physics.OverlapSphereNonAlloc` / `RaycastNonAlloc`, `ZDO.GetPrefab()`, and `ConfigFile.ContainsKey` / the indexer
  (`OrphanedEntries` is read by name, so a missing one only skips the tidy).
  New in 0.28.0 (upgrades): `Recipe.m_minStationLevel`, `Piece.Requirement.GetAmount(int quality)` with a quality above 1,
  `ItemDrop.ItemData.SharedData.m_maxQuality`, `Player.m_knownRecipes` (a set of item names), `Player.GetAllPlayers()`,
  `ZNet.GetPeers()` with `ZNetPeer.m_characterID`, `ZDOVars.s_playerID`, and `Inventory.Changed()`.
  New in 0.29.0 (requests): `ZNetView.Register<ZPackage>` and `ZPackage.Write/ReadString/ReadInt/ReadSingle/ReadLong`,
  `ItemDrop.ItemData.m_variant` and `m_crafterID`, `ObjectDB.GetItemPrefab(string)`, `Inventory.RemoveItem(ItemData, int)`,
  `Fermenter.ItemConversion.m_to`.
  New in 0.30.0 (stances): `Character.GetStandingOnShip()`, `Character.IsAttached()`, `Character.IsSwimming()`,
  `Character.InWater()`, `Character.IsOnGround()`, `Player.IsTeleporting()`.
  New in 0.31.0 (gear view): `InventoryGui.m_container`, `InventoryGui.m_currentContainer`, `InventoryGui.m_dragItem` and
  `InventoryGui.SetupDragItem(ItemData, Inventory, int)` (the last three by reflection: if a game update renames them the
  panel turns itself off and logs one line), `ItemDrop.ItemData.GetMaxDurability()`, `ItemDrop.ItemData.GetIcon()`.
  New in 0.32.0: `Humanoid.SetupVisEquipment(VisEquipment, bool)` and `VisEquipment`'s item name fields (both by reflection;
  if a game update renames them, the gear check turns itself off and logs one line), `ZDOVars.s_owner`, `ZDOVars.s_ownerName`,
  `TombStone`, `Inventory.AddItem(ItemData)`, `Inventory.RemoveItem(ItemData)`.
  New in 0.33.0: `Character.OnDeath` (Harmony prefix, to count kills), `EnvMan.m_dayLengthSec` and `ZNet.GetTimeSeconds` (the
  game day for wages), `Inventory.CountItems` and `Inventory.RemoveItem(string, int)` with `$item_coins`, `WearNTear.Repair`.
  New in 0.34.0: `Humanoid.HaveQueuedChain` (Harmony postfix, found by name; if missing, villagers just don't chain),
  `Humanoid.m_currentAttack` and `Attack.CanStartChainAttack`, `Attack.m_attackChainLevels`, `ItemData.m_lastAttackTime`,
  `Character.GetTimeSinceLastAttack`, `MonsterAI.m_minAttackInterval`, `Humanoid.GetCurrentBlocker`, `Character.SetMoveDir`,
  `Character.SetRun`.
  New in 0.35.0: nothing new from the game.
  New in 0.36.0: `Character.IsSwimming` and `ZoneSystem.m_waterLevel`, both used elsewhere in the mod already.
  New in 0.37.0: `Humanoid.m_attackDrawTime` (read by name, so a rename only turns the draw off), `Attack.StartDraw`,
  `Attack.m_bowDraw`, `m_drawDurationMin`, `m_drawStaminaDrain`, `m_drawAnimationState`, `m_projectileAccuracy(Min)`,
  `m_projectileVel(Min)`, `ItemData.m_shared.m_holdStartEffect`, `Humanoid.GetAttackDrawPercentage`, `Humanoid.GetAmmoItem`.
  New in 0.38.0: `Character.InInterior` and `Cover.GetCoverForPoint` (both in try blocks: if either is missing, indoor
  checks just don't apply).
  New in 0.39.0: nothing new from the game (`Player.IsKnownMaterial` was already used by `gate: known`).
  New in 0.40.0: `Fermenter.RPC_AddItem(int, bool)` and `Object.FindObjectsByType`, both from the 0.39.0 build check.
  New in 0.41.0: `ZNetView.Register(string, Action<long>)` and `ZNetView.InvokeRPC(long, string, ...)` for the Job now answers.
  New in 0.42.0 (unchecked without the game): `PrivateArea.m_allAreas`, `IsEnabled()`, `IsInside(Vector3, float)`, `m_piece` and the private `IsPermitted(long)`; `ItemDrop.ItemData.HaveSecondaryAttack()`; `Humanoid.StartAttack(null, true)` for the downward chop.
  New in 0.43.0 (unchecked without the game): `TreeBase.m_dropWhenDestroyed`, `TreeLog.m_dropWhenDestroyed`, `MineRock5.m_dropItems`, `MineRock.m_dropItems`, `DropOnDestroyed.m_dropWhenDestroyed`, `Pickable.m_itemPrefab`, `CharacterDrop.m_drops` and `Drop.m_prefab`.
  New in 0.44.0 (unchecked without the game): `Chat.SetNpcText` with 7 parameters (found by reflection; if it differs, the
  log says so and villagers stay quiet), and a `ZNetView.Register<string>` RPC `VLG_Say`.
  Nothing new from the game in 0.45.0: only physics raycasts and capsule checks.
  New in 0.46.0 (unchecked without the game): the game's `Ladder` class and its `m_targetPos` field, both found by
  name; if they aren't there, the map lists no ladders and nothing else changes.
  Nothing new from the game in 0.47.0 beyond 0.46.0's `Ladder` and `m_targetPos`, found by name.
  Nothing new from the game in 0.48.0: physics raycasts, `Character.IsOnGround`, and the door piece's own position and
  facing (the bottom middle of the frame is assumed; if doorways are missed, the log line "lining up with a doorway" helps).
  Nothing new from the game in 0.49.0 beyond `GameCamera` and a line mesh with the Sprites/Default shader (as the patrol
  routes use).
  Nothing new from the game in 0.50.0 beyond `Menu.instance`, `Hud.instance` and `Console.instance`, which the mod already
  uses elsewhere.
  Nothing new from the game in 0.51.0.
  New from the game in 0.52.0: `Chair`, `Container.CheckAccess(long)`, `PrivateArea.CheckAccess(Vector3, float, bool, bool)`,
  `Character.IsTamed()` and `ItemDrop.ItemData.ItemType.Fish`.
  New from the game in 0.53.0: `Chair.m_attachPoint`, `Rigidbody.useGravity`, and a lava test found by reflection
  (`ZoneSystem.IsLava`); if the game has no such method, lava avoidance quietly does nothing.
  New from the game in 0.54.0: `TreeBase`, `TreeLog`, `MineRock`, `MineRock5` and `Destructible` (their `m_minToolTier`,
  and `Destructible.m_damages` for telling wood from stone).
  New from the game in 0.55.0: a Harmony postfix on `Pickable.Interact` (it reads the arguments as `__args`, so it
  doesn't depend on their names), and `Humanoid.InAttack()` on the player.
  New from the game in 0.56.0: a Harmony postfix on `Door.GetHoverText`, and `ZNetView.ClaimOwnership()` to set the mark.
  New from the game in 0.57.0: `ZDO.SetPosition`, `ZoneSystem.GetGroundHeight`, and Unity's `EventTrigger` and
  `RectTransformUtility` for clicks on the map. SettlementPanel is now a partial class; the tab is in UI/SettlementZones.cs.
  New from the game in 0.58.0: `StatusEffect.NameHash` and `SEMan.AddStatusEffect` for the daily mead (as the mead
  drinking from 0.25.0 already used), and an RPC VLG_Paid on the villager.
  New from the game in 0.59.0: `ZDOID.UserID` and `ZDOID.ID` (to pick traits from the villager's id), and
  `Humanoid.m_walkSpeed`, `m_speed` and `m_runSpeed` (already reset by 0.26.0).
  New from the game in 0.60.0: nothing new; the board is the game's sign with our component, like the building sign,
  and its hover and E go through the same three Sign patches.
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

### 0.7.1 fixes

AX. **Gatherer:** set a gatherer to work with plenty of berries and mushrooms in the ring. They pick one after another and only go to a chest
    when the pack is nearly full or there's nothing left to pick.
AY. **Bed:** with a House sign and beds, `skiptime` to night. Each villager lies down in their own bed (the hover says "asleep in bed").
    Attack something near them or `skiptime` to morning: they get up and walk off the bed.
AZ. **Chairs:** with chairs in the Tavern, `skiptime` to just after 0.70. Villagers sit, one to a chair; the rest stand. A trader with a Market
    seat sits on it during the day and still opens the shop with E.
BA. **Chests with a House sign:** with only a House sign in the settlement, `villager_debug` shows the other chests as usable
    ("signs: House (homes only, so every other chest counts)") and workers still store in them.
BB. **Reload at night:** save while they're in bed and load again. Nobody is stuck lying on the ground; they go back to bed.

### Phase 6: combat, guards and the raid alarm (0.8.0)

BC. **Roles:** give a follower a sword and shield, a bow with arrows, and an elemental staff with eitr food (`spawn` them). Press U on them:
    the message and hover go Melee, Tank, Archer, Mage, Healer. Take the bow out while they're an Archer: the hover says "no bow or crossbow
    with ammo: fights as Melee".
BD. **Melee and blocking:** fight a greyling or a boar next to a Melee follower. They swing a few times, pause, swing again, and raise the shield
    when it attacks them (most times, not every time). With `DetailedLog` on, the log shows their status ("fighting Boar (after me)").
BE. **Archer:** an Archer backs off to about 12 m, faces the enemy and shoots; walk the enemy up to them and they switch to melee. Note whether the
    arrows fly properly; that's the part I couldn't check.
BF. **Mage:** a Mage with eitr food casts until eitr runs out (watch the hover's "eitr 0/40"), fights with melee, and casts again once it's back.
BG. **Tank:** with a Tank and another follower, a troll or a few greylings go for the Tank more than for you.
BH. **Healer:** put two minor healing meads in a Healer's pack and let yourself get hurt below half: they walk over and you get "... gave you
    Minor healing mead".
BI. **Focus fire:** with two followers next to two boars, hit one boar: both followers go for that one first.
BJ. **Knocked out:** let a follower get beaten (`god` on yourself helps). They fall down with "is down! Help them up" and the hover counts down.
    The monster leaves them alone. Another follower runs over and helps them up in about 3 s; or press E. Leave one down for 90 s: they die
    and a tombstone appears as before.
BK. **Formations:** with three followers, walk on open ground (wedge behind you), along a path you've cleared with the hoe or inside a building
    (single file), then stand still for two seconds (a ring). `villager_debug` names the formation.
BL. **Raid alarm:** spawn 4 greydwarves inside the settlement (or start a raid with `event army_eikthyr` near it). "Raid alarm!" shows,
    workers stop and run indoors ("hiding indoors (raid alarm)"), guards head for the trouble. 30 s after the last enemy is gone, work resumes.
BM. **Patrol route:** build four standing torches around the banner. Look at a Guard, press L, press E on each torch (1 to 4 float over them),
    then E on the guard. They walk a smooth loop, pause at each torch, and the torches' hover says "Patrol point N: name". With the hammer out
    the route shows on the ground. Remove one torch: the guard skips it and its hover says one point is missing.
BN. **Two guards, one route:** set the same route on a second guard: they start on different parts of it.
BO. **Fuel:** let a torch burn low (below 30 %) with resin in the guard's pack or a chest: the guard tops it up at that point.
BP. **Shifts:** Shift+L on a guard: "day shift" (they go to the tavern and bed with the others), "night shift" (they sleep in the daytime and
    patrol at night), "all day shift" (never sleeps, as before).
BQ. **Old fighting:** set `SmartCombat = false`: villagers fight with the game's AI as in 0.7.1 (no roles, blocking, focus fire or hiding from
    raids); knock-outs, formations and patrols still work.

### Phase 7: catch-up while away (0.9.0)

BR. **First load:** load the world with 0.9.0 next to a settlement. Nothing is added (there's no time noted yet). Wait 15 s.
BS. **Away and back:** note what's in the chests, then walk (or `tp`) well away, more than 300 m, so the settlement unloads. `skiptime` a game day
    (or wait), come back. About 10 s after it loads: "While you were away (1.0 days): Wood +30, ..." at the top left, the wood and stone are in
    the chests, food is gone from them, and the banner's hover says the same.
BT. **Full chests:** fill the chests, go away and come back: the log says "chests full: stored ... of ...", and nothing is lost elsewhere.
BU. **Stuck villager:** push a worker out of the settlement area (or leave one outside), go away and come back: they're at the banner.
BV. **Short trips:** walk away for a minute and back: nothing is added (under a quarter of a day).
BW. **Turn it off:** `CatchUp = false`: nothing is added after a long trip.

### Phase 8: the settlement panel (0.10.0)

BX. **Open and close:** E on the banner: the panel opens, the mouse shows and you can't walk. Y closes it. Inside the settlement, Y opens it;
    outside, Y says to stand inside a banner's area. Walking far away or opening the game menu closes it.
BY. **Overview:** knock a worker out (`KnockOut` on): they show in red with the seconds counting down. Empty the food chests: "has nothing
    to eat". Remove the Tavern sign: "No Tavern sign".
BZ. **Alarm:** Sound the alarm: workers go indoors, guards go to the banner, the top line says it was sounded from the panel. Clear the
    alarm: they go back to work. Left alone, it ends after 2 minutes.
CA. **Call:** Call everyone: they walk to the banner and stand around it, then go back to work after about 20 s. Call on one row does the same for one.
CB. **Rows:** Job, 2nd job, 3rd job and Role change the row within a second. Work here / Stop work switch between working and waiting.
    Shift and Route show only for guards; Route closes the panel and starts setting a route (E on lights, E on the guard to finish).
CC. **Stock:** the targets show with shortages first in orange or red. "Edit the stock targets" closes the panel and opens the text box;
    after saving, Y shows the new targets.
CD. **Buildings:** each sign shows with its residents and beds.
CE. **Someone else's villagers:** a second player opens the panel at your settlement: they can see it all, but the buttons say "works for ...".
CF. **Turn it off:** `[16 - Settlement panel] SettlementPanel = false`: E on the banner lists the workers as before.

### Phase 9: the companion wheel (0.11.0)

CG. **Open:** with two followers, hold T: the wheel shows with 8 slices and both villagers' health under it. Let go away from the slices: it closes.
CH. **Follow, wait, gather:** let go over Wait here: both wait. Walk 20 m, hold T, Follow me: both follow again. Gather around me: they come close.
CI. **Attack:** look at a deer or a greydwarf, hold T, let go over Attack my target: both go for it, and their line under the wheel says
    "after the ...". Hit something else yourself: they stay on the ordered one until it dies or 30 s pass.
CJ. **Hold back (Defensive stance since 0.30.0):** turn it on, walk into greydwarfs: the followers stand and block instead of running at them, and fight what reaches them.
    Turn it off: they charge again.
CK. **Formation:** let go over Formation >, click Spread out: they form a wide line behind you. Ring: a ring even while you walk. Auto: back
    to the phase 6 shapes.
CL. **One villager:** look at one follower, hold T: a slice with their name >. Role > Archer: they switch to a bow. Open pack: their pack opens.
    Hurt them, then Drink a healing mead (with one in their pack): they drink it.
CM. **Knocked out:** look at a knocked-out follower, hold T, their name > Help up: they get up.
CN. **Blocked:** with the hammer placing a piece, or the inventory open, T does nothing.

### Phase 10: route memory (0.12.0)

CO. **Learn:** set a woodcutter to work with the Storehouse 20 m or more from the trees. After a few trips, `villager_routes` says "1 routes
    remembered" or more, and `villager_debug` on them shows "walked N remembered routes" going up and the mover "following a remembered route".
CP. **Blocked:** build a wall across a remembered route. The next trip on it drops it (the log says "a remembered route is blocked now"),
    and the villager finds a way round as before.
CQ. **Doors:** with the Storehouse behind a door, trips through the door are still remembered and reused (the door opens as before).
CR. **Trouble spot:** put a log or a low fence where workers pass so they keep getting stuck: after 5 times, the panel's Overview lists
    "Villagers keep getting stuck ... of the banner".
CS. **Saved:** wait a minute, log out and back in: `villager_routes` still lists the routes. **Forget remembered routes** in the panel (or
    `villager_routes clear`) empties it.
CT. **Turn it off:** `[18 - Route memory] RouteMemory = false`: no routes are learned or used.

### 0.13.0: the new look

CU. **Panel look:** E on the banner: the panel has the wood background, game-style buttons and tabs, orange headings and larger text.
    The open tab is drawn selected. The log has no "wasn't found; using a plain box" lines (if it has, send me the names).
CV. **Overview:** sound the alarm: the alarm box turns red with the warning mark. Knock a worker out: the "Knocked out" tile turns red
    and the "Needs a look" list shows them. With many problems, the list scrolls with the mouse wheel.
CW. **Villagers:** with more than five villagers, the list scrolls. Each row shows a health bar and three food bars that change as they
    eat or get hurt. Press Job on a row further down: the list stays where it was.
CX. **Stock and buildings:** the targets show item icons and game names, with bars in green, yellow or red. "Most in the chests" shows
    icons. The Buildings tab shows a card per sign with an icon.
CY. **Wheel look:** with followers, hold T: a round wheel with icons, the hovered slice orange, its name and tip in the middle, and the
    panel below with health and stamina bars (eitr for mages).
CZ. **Pointing:** while holding T, move the mouse a little in any direction: the slice that way lights up, even short of the slice itself.
    Let go: that slice runs. Move back to the middle circle and let go: the wheel closes, nothing runs.
DA. **Sub-slices:** Formation >: the current formation is marked "now"; click another: it runs. Look at one follower, hold T, their name >,
    Role >: the current role is marked "now".
DB. **Same behaviour:** steps BX to CN still pass as written (CG's "let go away from the slices" now means the middle circle).

### 0.14.0: the trade window

Set a worker to Trader (J) in the Market, as in Phase 5. Carry some coins and things to sell (amber, a trophy, wood).

DC. **Opens:** E on the trader: the stall opens, Buy on the left, Sell on the right, your coins at the top in yellow. The log has no
    "trade window failed to build" line.
DD. **Buy:** press Buy on an item: the coins go down by its price, the item is in your inventory, the line says "Bought ...", and the
    item's "left today" goes down by one and its price goes up. With too few coins the price is red and Buy is greyed out.
    With a full inventory, Buy says "Your inventory is full" and takes nothing.
DE. **Sell:** under Sell, press Sell 1 on wood: one goes, the coins go up, and "next one" drops a little. Sell all: all of it goes for the
    "all for" amount. Sell more until it says the trader wants no more for now: the buttons grey out.
DF. **Use an item:** close the stall, hold an amber on the hotbar and use it on the trader: the stall opens with amber first under Sell, in orange.
DG. **Ages, before Bonemass:** in a world where the Elder is beaten but not Bonemass: iron is there, silver ore, silver and black metal are not.
DH. **Ages, after Bonemass:** `setkey defeated_bonemass` (with devcommands on), then reopen: silver ore and silver are there, black metal,
    barley and flax still aren't. `setkey defeated_dragon`: black metal, barley and flax appear. (`removekey` takes a key back off.)
DI. **Item of the week:** after Bonemass, the yellow "Item of the week" line at the top names an item from the Bonemass age
    (silver ore, silver, wolf pelt or onion seeds) at a quarter off, never black metal. `skiptime` a week: it changes to another one.
DJ. **Old config:** with a config file from before 0.14.0, black metal still doesn't show before Moder (the age list stops it). Delete the
    `TraderStock` line to get silver ore and the moved seeds.
DK. **Old way:** `TraderWindow = false`: E opens the game's shop again, and using an item twice sells it as before.
DL. **Steps AR to AU** still pass, with the stall in place of the shop (AT: using a ruby opens the stall with it first under Sell).

### 0.17.0: rolls, healing and tank pulls across games

Use the Phase 6 setup (BC): a Melee follower with a sword and shield, a Tank, a Healer with healing meads. Turn on `DetailedLog`.

ED. **Rolls:** fight a greyling or a boar next to the Melee follower. Now and then (about one swing in three) they roll to the side with the
    dodge animation instead of raising the shield, and the log says "rolled away from ...'s swing" and, when the swing would have hit,
    "a swing missed". Their stamina drops by 15 a roll (hover). `villager_debug` shows "dodged N swings".
EE. **No roll near a drop:** fight on a narrow ledge or a dock: they don't roll off it (they block instead).
EF. **Tanks hold:** the Tank never rolls; it blocks as before.
EG. **Healing on a friend's game:** with a friend on the server, stand where the friend's game runs your villagers (the friend arrives first,
    or `villager_debug` names the friend as runner). Get hurt below half: your Healer gives you a mead and you get the message. Hurt another
    of your villagers run on the friend's game: the Healer gives them one, once, not again until it wears off.
EH. **Pulls on a friend's game:** with the friend nearby, fight a troll that the friend's game runs (one that went for the friend first).
    The Tank pulls it within a few seconds; the log says "asked the game running Troll to turn it on me".
EI. **Off:** `DodgeChance = 0`: no rolls, blocking as in 0.16.0. Steps BC to BQ still pass.

### 0.30.0: follower stances and catching up

HS. **Wheel:** with two followers, hold T. The main page has "Stance >" (Now: Normal). Pick Aggressive: "2 villagers will take
    the aggressive stance". Look at one villager, open their page, Stance > Passive. The main page now says "Now: mixed", and
    their hover says "Stance: Passive".
HT. **Aggressive:** an Aggressive follower runs at a Greyling 25 m away that isn't after anyone; a Normal one doesn't.
HU. **Defensive:** a Defensive follower blocks and waits for an enemy to come close, as Hold back did. A save from 0.29.0 with
    Hold back on loads as Defensive.
HV. **Passive:** let a Neck attack a Passive follower. They back off toward you and block, with status "keeping out of the
    fight". Point at the Neck and pick "Attack my target": now they fight it.
HW. **Leash:** let a Normal follower chase a Greydwarf and keep walking the other way. Once the Greydwarf is more than 40 m from you, the follower gives up and comes back.
HX. **Catching up:** stand a follower behind a closed door (or let them get stuck) and run 60 m away on land. Within about
    6 s: "(name) was left behind and came to you", and they're behind you. On a ship, swimming or mid-jump nobody moves.
HY. **Far away:** go through a portal while a follower carrying ore waits on the other side. They stay there. G (the call
    key) still brings them.
HZ. **Off:** with `FollowerCatchUp = false`, nobody comes on their own; G still works.

### 0.31.0: the gear view and quick slots

IA. **Gear view:** open a villager's pack. A panel beside it shows "(name)'s gear" with their helmet, chest, legs, cape, weapon,
    shield and arrows in the right slots, the armor total, and health, role and stance below. Hover the chest slot: its name,
    quality and durability.
IB. **Swapping:** put a better helmet in their pack and close it. Open it again a few seconds later: the gear view shows the
    new helmet (they dressed themselves).
IC. **Quick slot:** put three minor healing meads in their pack. Click one, then click Quick 1. Message "(name) keeps Minor
    healing mead at hand"; the slot shows the mead and 3. The meads are still in the pack. Right-click Quick 1: it's empty again.
ID. **Used first:** give them minor and medium healing meads, with the minor one in a quick slot. Let them get hurt: they drink
    the minor one first (the log shows "drank ... (hurt)" with VLog on).
IE. **Request:** set a food in a working villager's quick slot, then take all of that food out of their pack. Within 20 s their
    hover says "Wants (food) for a quick slot from the cook", and the Cook brings it if a chest has some.
IF. **AzuEPI:** with Azumatt's Extended Player Inventory installed, the log says it was found and villagers have as many quick
    slots as you. Without it they have 4. `VillagerQuickSlots = 2` gives 2 either way.
IG. **Layout:** `GearViewSide = Left` puts the panel on the other side; `GearViewOffsetX` and `GearViewOffsetY` move it (for
    another mod's panel). `GearView = false` hides it.
IH. **Not yours:** open another player's villager's pack (if their settings allow). Clicking a quick slot says only their owner
    sets it.

### 0.32.0: gear that shows, and tombstone reclaim

II. **Gear shows:** give a follower bronze armor and a shield. Within 10 s they wear them. A second player sees the same.
IJ. **Handover (multiplayer):** player A and B stand by a villager. A walks away so B runs it, then B gives them a new helmet;
    B walks away so A runs it again. Both see the new helmet (before 0.32.0 A could show the old one).
IK. **Follower reclaim:** let enemies kill a follower who wears armor. The message says they'll go and get their
    gear. Stay within 60 m of the spot until they're back: they walk to the tombstone, take everything, put their armor back on,
    and you get "(name) got their things back from their tombstone". The tombstone disappears.
IL. **Worker reclaim:** let a worker die within 200 m of their banner. Once back at the banner (by day) they walk to the
    tombstone and get their things. At night they wait until morning.
IM. **Too far:** let a follower die, then go more than 60 m away before they're back. Their hover says how far the tombstone
    is. Walk back toward it with them: they go once it's within 60 m of you.
IN. **Emptied:** loot a fallen villager's tombstone yourself before they get there. They walk to the spot, then you get
    "(name) found their tombstone already emptied".
IO. **Full pack:** fill a respawned villager's pack before they reach the tombstone. They take what fits and the message says
    how many stacks are left in it.
IP. **Off:** `ReclaimTombstone = false`: they don't go; you loot the tombstone as before.

### 0.33.0: the villager panel

IQ. **Open and close:** look at one of your villagers and press N. Their panel opens with their name and level. Press N again: it
    closes. Open it and walk 40 m away: it closes. Look at a wild villager or someone else's and press N: a message, no panel.
IR. **Jobs:** open a worker's panel, press Miner. Within a few seconds the Miner button lights up and they go mining. Set a
    second job with the < > buttons; the hover text lists both jobs.
IS. **Orders and stance:** press Follow me: they follow you. Press Defensive: the stance buttons and their hover text change.
IT. **Gear choice:** give a follower two swords. In Weapon pick the weaker one: within a few seconds they hold it, the row shows it in
    orange, and they keep it in a fight. Take it out of their pack: the row turns red ("not in pack") and they use their best.
    Set it back to Auto.
IU. **Food and pay:** feed them; the Food rows show each food with its time left. Pay shows the coins or food you hired them for
    (villagers hired before 0.33.0 show no price).
IV. **Work log:** leave a woodcutter working for a while. Work done shows time at work and wood stored. A fighter's kills count.
IW. **Wages:** set `DailyWage` 5. Put 20 coins in a settlement chest. Next game day each worker there takes 5 coins (the chest
    loses them, Pay shows "paid"). Empty the chest and wait two days: Pay shows coins owed in red and they stop working; put coins
    back and they pay themselves and go back to work.
IX. **Death:** let a worker with a work log die. When they come back the log, their gear choices and their hire price are still there.

### 0.34.0: smoother melee

IY. **Combos:** give a follower a sword and fight a greydwarf. They swing two or three times in a row with the combo's
    animations (the third swing is the big one), not the first swing again and again.
IZ. **Openings:** fight a troll or brute with a follower who has a shield. They block or step away from its swing, then hit it
    while it finishes the swing. They don't start a swing while its club is coming down.
JA. **Steps:** watch a few swings at a follower: some they block, some they step back or aside from, some they roll away from.
JB. **Spacing:** one follower, one boar or greydwarf after them, nobody else near. They keep just outside its reach, go in for a
    combo, and step back out. (Only with an enemy your game runs; in multiplayer another player's enemies are fought as before.)
JC. **Stamina:** with `Stamina` on, let a follower fight a long fight. When low they step back and wait, then go back in. A nearly
    dead enemy still gets finished off.
JD. **Parries:** with `Levels` on, a high level villager parries (the enemy staggers) more often than a level 1 one.
    `MeleeTactics` false: they fight as in 0.33.0.

### 0.35.0: groups and flanking

JE. **Getting clear:** let three greydwarfs surround a follower. Within a second or two the follower moves so they're all in
    front of it, then fights. If it's boxed in, it fights where it stands.
JF. **Flanking:** fight a troll yourself with a sword follower nearby. The follower works round behind the troll and hits it
    from there. Behind a wall or at a cliff edge it attacks from where it is instead.
JG. **Tank:** set a follower's role to Tank. It doesn't flank: it stays between you and the troll.
JH. **Off:** `GroupClear` and `Flanking` false: followers fight as in 0.34.0.

### 0.36.0: smarter targets and safe moves

JI. **Sight:** stand inside a closed house with a follower while a greydwarf wanders outside. The follower stays put. Open
    the door so it can see the greydwarf: it goes out to fight.
JJ. **Out of reach, bow:** give a follower a bow and arrows, then fight a neck that's swimming. The follower stops at the
    shore and shoots it. Without a bow it lets the neck go and comes back to you.
JK. **Chase stall:** stand a follower under a cliff while an enemy is on top of it. After about 6 seconds
    the follower gives up (or shoots it with a bow).
JL. **Doors:** a skeleton is behind a closed door in a crypt. The follower doesn't open the door to reach it. Use the wheel
    to tell it to attack the skeleton: now it opens the door.
JM. **Safe moves:** fight at a cliff edge, next to the sea and beside a campfire. The follower's steps and back-offs never
    take it over the edge, into deep water or into the fire.
JN. **Off:** `FightOnlyWhatTheySee` false: followers pick targets and open doors as in 0.35.0.

### 0.37.0: archers draw like players

JO. **Draw:** give a follower a bow and arrows and fight a boar at 20 m. You see the draw pose for a second or two before
    each arrow, and the arrows fly straight and hit hard.
JP. **Close and rushing:** let a greydwarf charge the archer. It shoots sooner, with a shorter draw, before the greydwarf
    reaches it.
JQ. **Stamina:** with `Stamina` on, watch the follower's stamina in the villager panel while it shoots. It drops while
    drawing; near empty, the follower waits ("getting its breath") before drawing again.
JR. **Leading:** shoot at a deer running across. Arrows land ahead of where it was, not behind it.
JS. **Clear shot:** stand the archer behind a tree from the enemy. It steps to the side before shooting, not into the tree.
JT. **Off:** `BowDraw` false: arrows go off at once as in 0.36.0.

### 0.38.0: break off, and indoor fights

JU. **Break off:** start a fight with a troll, open the wheel and pick **Break off**. Everyone stops and comes back to you;
    after 10 seconds they rejoin if the troll is still after you.
JV. **Hit up close:** break off while a greydwarf is hitting a follower. That follower keeps fighting the greydwarf.
JW. **G:** in a fight, press G. Followers come back and don't turn round for 10 seconds.
JX. **Attack after break off:** break off, then **Attack my target** on the troll. They go straight back in.
JY. **Dungeon:** enter a burial chamber with followers. Draugr asleep in the next room are left alone until they wake and
    come at you; followers don't chase down corridors more than about 10 m from you.
JZ. **Under a roof:** in your house, a greyling that wandered in but isn't after anyone is left alone; one that attacks is
    fought.
KA. **Off:** `IndoorFights` false and `BreakOffSeconds` 0: fights indoors and G work as in 0.37.0 (the wheel slice then
    does nothing).

### 0.39.0: traders sell what you've found

KB. **Found items:** set `gate: discovered`, new world, before any boss. A Meadows trader sells only what you've picked
    up (wood, stone, a raspberry...). Pick up flint: flint appears in the list within a few seconds of reopening the window.
KC. **Copper and tin:** set a trader to Black Forest. Nothing at first; after mining copper and picking up tin, both are for
    sale, but bronze isn't until you've made or picked up some.
KD. **Eikthyr:** beat Eikthyr. The Meadows list doesn't change (still only what you've found).
KE. **The Elder:** beat the Elder. The Meadows trader sells the whole Meadows list; the Black Forest trader still only what
    you've found. The window note on the Black Forest trader says "Everything once Bonemass is beaten".
KF. **File:** set `full: eikthyr` under Meadows: after Eikthyr the whole Meadows list opens. `full: never`: found items only.
KG. **Off:** `gate: bosses`: traders sell as in 0.38.0.

### 0.40.0: fixes

KH. **Brewer:** put a mead base in the settlement chest with an empty fermenter and a Brewer at work. The fermenter fills
    and the base is used once.
KI. **Shields:** note a villager's shield durability, let it block ten hits, and compare with yours blocking the same ten
    hits with the same shield. They lose about the same.
KJ. **Broken shield:** let a villager's shield break on a block. It equips another shield, or none.
KK. **Recipes, multiplayer:** with two players, the second player's Blacksmith villager makes only what that player has
    learned. Learn a new recipe: within about 30 seconds the Blacksmith can make it. No lag when walking about.
KL. **Traders:** `gate: discovered`, beat Eikthyr: the Meadows trader sells the whole Meadows list. The Black Forest
    trader sells only what you've found until the Elder is beaten.

### 0.41.0: reasons and test tools

KM. **Stoker reason:** a Stoker with a smelter and no ore in the chests says "no Copper ore or Tin ore in the chests for
    the Smelter" (hover text and Job now). Put ore in: they carry it.
KN. **Cook reason:** a Cook with a cooking station, a lit fire and no raw meat says "nothing raw for the Cooking station in
    the chests". Put the fire out: "no lit fire under the Cooking station".
KO. **Tool tier:** a Miner with only an antler pickaxe at a copper deposit says it needs a better tier and names the best
    in their pack.
KP. **Job now:** open a worker's panel (N), press Job now. It fills within a couple of seconds and updates while open.
    In multiplayer, try it on a villager another player's game runs.
KQ. **Problems:** block a Woodcutter's way to a tree with a wall. Within about a minute Job now lists "couldn't get to" or
    "gave up on" the tree.
KR. **Stuck watcher:** trap a working villager in a small walled pit while it's walking to a target. After 12 seconds Job
    now shows "stuck" once, with where it is.
KS. **villager_jobs:** in the console (F5), `villager_jobs` prints one line per working villager near you.
KT. **JobLog:** turn on JobLog, leave the Stoker without ore: one "waiting:" line in LogOutput.log, and one "working
    again" line when ore arrives, not a line every second.

### 0.42.0: don't fail where a player wouldn't

KU. **Tool from a chest:** take the axe out of a Woodcutter's pack and put it in a settlement chest. They walk to the
    chest, take it and start chopping; Job now lists it under "Borrowed from the chests". When nothing is left to chop,
    after about a minute they put it back.
KV. **Broken tool:** let a Miner's pickaxe break (or set its durability to 0) with a spare in a chest: they fetch the spare.
KW. **Blocked swing:** put a stone wall piece between a rock and the Miner's side of it. They move round to a clear side
    within a few swings; Job now says "something is in the way of the swing" and "moving to another spot".
KX. **Downward chop:** fell a tree and watch the Woodcutter on the stump and on a log lying in a dip: the axe comes down
    overhead. On a standing tree it swings across as before.
KY. **Wards:** have a second player place an active ward over one settlement chest. Villagers stop using it; Job now says
    "Left alone: 1 ...". Have that player add the banner's builder to the ward: the chest is used again within 30 s.
KZ. **Cook stations:** with a stone oven, a food preparation table, a cauldron with a fire, barley flour in a chest and the
    bread recipe known: the Cook makes bread dough at the prep table and bakes it in the oven, then stores the bread in the
    Tavern. With a known food not on the meals list (for example Queen's jam left off it), they make 5 of it.
LA. **Unknown recipe:** with OnlyKnownRecipes on, a food the owner hasn't learned is never made (except ones on the meals
    list).

### 0.43.0: know when to stop

LB. **Stock limit:** set StockLimits to `Stone:20` and put 20 stone in a chest. A Miner on plain rocks stops and says the
    chests hold the stock limit; copper deposits (which also drop copper ore) are still mined.
LC. **Woodcutter limit:** set StockLimits to `Wood:30` with 30 wood stored and only beeches around: standing beeches are
    left, fallen logs and stumps are still cleared.
LD. **Gatherer and hunter:** set `Raspberry:10` with 10 stored: raspberry bushes are left, blueberries still picked.
    `RawMeat:5, LeatherScraps:5, DeerHide:5` with those stored: deer are left alone.
LE. **Cook reserve:** put 12 raw meat in a chest: the cook cooks 2 and says "only the reserve of 10 raw Raw meat is left".
LF. **Cooked limit:** set CookCookedLimit to 5 with 5 cooked meat stored: raw meat isn't cooked, with that reason.
LG. **Seed reserve:** with 7 carrot seeds and an empty field marker, the farmer plants 2.
LH. **Full chests:** fill every settlement chest, give a Miner stone and copper ore in their pack: they drop the stone,
    keep the ore, and don't pick the stone back up.

### 0.44.0: idle life

LI. **Says why:** give a Woodcutter no axe and none in the chests: after about 10 seconds a bubble over their head says
    "Nothing to do: ..." with the reason. It doesn't repeat for 5 minutes.
LJ. **Tidying:** drop 10 wood on the ground near an idle Woodcutter: they pick it up and put it in a chest.
LK. **Sitting:** put a free chair within 10 m of an idle worker: before long they sit on it, and stand up when work
    comes back. A villager's own seat in their house isn't used.
LL. **Wandering:** with no chair or loose items, an idle worker walks short distances near where they stopped and
    sometimes stands by a chest or workbench.
LM. **Back to work:** while one is sitting or wandering, give them an axe: they go straight back to chopping.
LN. **Off:** set IdleLife off: idle workers wait near home as before. Set IdleSpeech off: no bubbles.

### 0.45.0: second floors

LO. **Upstairs chest:** build a two-floor house with stairs and a chest upstairs. A worker storing items walks up the stairs
    and stores them, instead of stopping under the chest.
LP. **U-shaped stairs:** with stairs that turn back on themselves, workers walk up without stopping under the top landing.
LQ. **No way up:** put a chest on a second floor with no stairs (build up, then remove them). With DetailedLog on, the log
    says the way ends on another floor; after 25 s Job shows the reason with the height.
LR. **Teleport landing:** same house, set TeleportMinPlayerDistance to 5 and walk 10 m away: the worker teleports and lands
    next to the chest on the second floor, not on the roof.
LS. **Ground floor still works:** chests and stations on the ground and on a 1 m platform are reached as before.

### 0.46.0: the settlement map

LT. **Map built:** with DetailedLog on, send a villager to work in a settlement with a two-floor house. The log shows
    "settlement map at ..." with spots, floors and stair steps; villager_debug shows the same on the settlement line.
LU. **Narrow stairs:** build a second floor reached only by one-wide stairs and put a chest there. A worker storing items
    either takes the game's way or, when that ends below, says "following the settlement map" in villager_debug and walks
    up the stairs.
LV. **Through a door:** put that chest in a room with a closed door: the map's way goes through the door and the villager
    opens it.
LW. **Rebuilt:** remove the stairs: after a while villager_debug shows the map rebuilt with fewer stair steps, and the
    worker gives up with the "no stairs or ramp" reason from 0.45.0.
LX. **No stutter:** watch the frame rate when a large settlement's map is first built. If it stutters, lower
    MapWorkPerFrame.

### 0.47.0: ladders

LY. **Up a ladder:** build a loft reached only by a ladder and put a chest there. villager_debug's settlement line shows
    1 usable ladder; a worker storing items climbs up, stores them and climbs back down.
LZ. **Stairs first:** add stairs to the same loft: workers use the stairs.
MA. **Ladder removed:** take the ladder down while a worker is on the way: the log says the ladder is gone, and the worker
    gives up with the "no stairs or ramp" reason.

### 0.48.0: ledges, drops and doorways

MB. **Ledge stop:** build a 4 m platform with stairs, a chest on the ground beside it, and stand a worker on the platform.
    They walk down the stairs, not off the edge. villager_debug shows no ledge stops, or a stop and a new way.
MC. **Safe drop:** the same with a 2 m platform and no stairs: they jump down.
MD. **Stuck near an edge:** block a worker against a wall on a narrow walkway: they don't sidestep off it.
ME. **Doorway:** send a worker through a door at a 45-degree angle: they line up and walk straight through without
    snagging. DetailedLog shows "lining up with a doorway".
MF. **Off:** set LedgeCheck and DoorLineup off: movement is as in 0.47.0.

### 0.49.0: movement test tools

MG. **Goto:** look at the floor upstairs in a two-floor house and type villager_goto: the nearest villager walks there and
    "got there in N s" shows on screen.
MH. **Path:** type villager_path and watch: the line follows the villager's way, changes colour when it switches to the
    settlement map, and the white post marks the goal.
MI. **Map:** type villager_map in a settlement: lines on floors and stairs show; a gap shows where villagers can't step
    (a missing stair, a wall, a ledge).
MJ. **Ladder and drop colours:** with a ladder loft and a 2 m platform from 0.47.0 and 0.48.0, villager_map shows a magenta
    ladder line and red drop lines.
MK. **Stop:** villager_goto stop ends a test walk; typing villager_path and villager_map again hides them.

### 0.50.0: window layering

ML. **Wheel over hover text:** look at a chest so its hover text shows, then open the companion wheel: the wheel's centre
    is clean and its slices take clicks everywhere.
MM. **Panel clicks:** open the settlement panel and click buttons near the top and bottom edges of the screen: every click
    lands, none goes to the HUD.
MN. **Menu:** with a villager window open, press Esc: the game's menu shows on top, and the window comes back when you
    close the menu.
MO. **Console:** open the console (F5) over a villager window: the console is on top.
MP. **Off:** set WindowLayer off: windows behave as in 0.49.0. villager_debug shows the layer's drawing order when on.

### 0.51.0: windows built once

MQ. **Wheel reuse:** open and close the companion wheel ten times, going into Stance and Formation and back: it opens
    straight away each time, the slices and their icons are right on every page, and villager_debug shows the wheel
    built 1x.
MR. **Wheel sizes:** with one villager following, then four, open the wheel: the companions panel under it fits the rows
    each time with no empty rows.
MS. **Panel tabs:** open the settlement panel, scroll the Villagers list, switch to Stock and back: the list is where you
    left it. villager_debug's panel pages count only goes up when something on the page changed.
MT. **Live changes:** with the Villagers tab open, bring a new villager into the settlement and set them to work, or press
    Job on a row: the list updates within a couple of seconds. On the Requests tab, a new request shows up on its own.
MU. **Another banner and off:** open the panel at a second settlement: it shows that settlement's pages, not the first's.
    Set BuildWindowsOnce off: the wheel and panel behave as in 0.50.0.

### 0.52.0: orders by pointing

MV. **Spot:** with three followers, look at the ground 20 m away and press V: they walk there, spread out, and wait. Press
    G: they follow you again.
MW. **Seat:** look at a bench and press V: the nearest follower sits on it and stays. Look at a second seat: the next
    nearest sits there. Hit a deer near them so they fight: afterwards they walk back and sit down again.
MX. **Chest:** give a follower wood and stone, then point at a chest you built: they walk over and put the wood and stone
    in, keeping their weapon, food and meads. Point at a private chest or one inside a ward you can't use: you're told
    they can't use it.
MY. **Enemy and one villager:** look at a creature and press V: everyone with you attacks it. Look at one follower, press V,
    then point at a spot: only that one goes.
MZ. **Not reachable and off:** point at a spot on a cliff they can't reach: after a minute they wait where they are and their
    status says why. Set PointOrders off: V does nothing.

### 0.53.0: Vikings for Hire lessons

NA. **Kiln:** put wood, fine wood and core wood in a settlement chest near a charcoal kiln with a stoker: only the plain
    wood goes in. Set StokerKilnWood to "Wood, FineWood": fine wood goes in too.
NB. **Coal:** a smelter with no coal, coal in a chest, and the stoker's pack nearly full: the stoker carries the coal to
    the smelter instead of storing it back.
NC. **Door:** two workers whose routes cross one door: it opens once and closes once after both are through.
ND. **Seat:** sit on a tavern chair, then let night fall: no villager tries to sit on you. On a server with two players,
    villagers run by each player don't share a chair.
NE. **Dungeon:** take three followers into a crypt: all three arrive, none falls through the floor.
NF. **Lava:** walk in the Ashlands near lava with followers: they go round it. Order one onto lava by pointing: they stop
    at the edge.
NG. **Armor:** set ArmorScale to 0.5: a geared villager takes more damage from the same hit.

### 0.54.0: chop or break by pointing

NH. **Tree:** with three followers, one carrying an axe, look at a birch and press V: the nearest two go; the one without
    an axe says it needs one. The one with the axe fells it, chops the logs and the stump, picks up the wood and waits.
NI. **Rock:** give a follower a pickaxe and point at a copper vein: they break it piece by piece and pick up the ore.
NJ. **Tier:** point at an old tree with only a flint axe: they say they need a better axe.
NK. **Picked:** pick one villager (V on them), then point at a rock: only they go.
NL. **Refused:** point at a wooden wall you built: they don't touch it.

### 0.55.0: "Do as I do"

NM. **On:** open the wheel, choose "Do as I do": the message says they copy you; the slice now reads "Stop copying me".
NN. **Chop:** with two followers carrying axes, start chopping a birch in a birch wood: each goes to a different birch near
    you, fells it, clears its logs and stump, picks up the wood and comes back to follow you.
NO. **Mine:** in a copper area, mine a copper vein with followers carrying antler or better pickaxes: they each break
    another copper vein.
NP. **Pick:** pick a raspberry bush: each follower picks a different raspberry bush near you and keeps the berries.
NQ. **Off:** choose "Stop copying me" and chop: nobody moves.

### 0.56.0: doors closed to villagers

NR. **Mark:** look at your house's door and press V: the message says it's closed to villagers and the hover text shows it.
    Press V again: villagers may use it again.
NS. **Workers:** put a chest a worker uses inside a house whose only door is closed to villagers: the worker stops at the
    door, gives up on that chest, and the job report says a door closed to villagers was in the way.
NT. **Open door:** leave that door open: workers still don't walk through it.
NU. **Followers:** walk through the closed door with followers: they come in with you.
NV. **Ward:** another player's warded door can't be marked.

### 0.57.0: the Zones tab

NW. **Map:** with a banner, two role signs, a field and a forest marker, open the settlement panel's Zones tab: the edge,
    both buildings and both areas show where they stand, and villagers' dots move each second.
NX. **Move:** pick the field marker, click Move, then a spot near the edge: the post moves there and the farmer plants
    the new area. A second player sees the post in its new place.
NY. **Size:** click Bigger three times: the area grows by 6 m on the map and in its hover ring. Config size puts it back.
NZ. **Pause:** pause the forest marker: the woodcutter stops cutting in it (and cuts elsewhere or idles). Resume: they go back.
OA. **Too far:** try to move a field marker outside the settlement: you're told it's too far from the banner.

### 0.58.0: needs, happiness and the steward

OB. **Needs line:** open a worker's panel: "Needs met N of 4" names what's missing, and happiness shows in colour.
OC. **Mead:** put two Tasty meads in a Tavern chest: within a minute a worker drinks one (the log says which), its
    effect shows, and the chest has one left. The next game day they drink again.
OD. **Happiness:** with food, a mead, a bed and DailyWage 0, happiness climbs toward 100 over a few minutes; take the
    bed away and it settles near 80.
OE. **Breaks:** a worker with no food, drink or bed falls under 35 and every minute or two says "taking a break,
    unhappy (no ...)" for 30 seconds, then goes back to work.
OF. **Skill gain:** time a level-up for a happy and an unhappy woodcutter: the happy one levels about five times faster.
OG. **Steward:** set DailyWage 5, put coins in a Market chest, make one villager a Steward. After the next game day
    the steward fetches coins, walks to each worker and pays them; their "Owed" goes to 0 and "Paid" rises. No worker
    takes coins from the chests themselves while the steward works.
OH. **Treasury:** with everyone paid, coins in a Storehouse chest move to the Market chest, and the steward's status
    says how many days of wages the treasury holds.

### 0.59.0: personality traits

OI. **Shown:** hover over a wanderer and a hired villager: each shows two traits, never a pair like Strong and Weak.
    Reload the world, and on a second player's game: the same traits.
OJ. **Panel:** open a villager's panel: the traits are in the title, and the Work box starts with what each does.
OK. **Strong and weak:** time how many swings a Strong and a Weak woodcutter of the same level need for the same tree:
    the strong one needs fewer.
OL. **Nimble:** tell a Nimble and a Clumsy villager to follow you while you walk: the nimble one keeps up, the clumsy
    one falls behind a little.
OM. **Nervous and confident:** in a fight, a Nervous villager backs off at about 40% health, a Confident one stays in
    down to about 12%.
ON. **Getting along:** put a Grumpy worker beside others: their happiness in the panel settles about 5 lower than with
    the grumpy one moved away. A Sociable worker alone settles 10 lower than with company.

### 0.60.0: the quest board

OO. **Posting:** build a Quest board near a banner with stock targets set: within a few seconds its face says "Quests"
    with up to three lines, at least one a supply the settlement is short of. Away from any banner it says to move it.
OP. **Supplies:** carry some of the wanted item, press E: the board takes up to what's still wanted, a Storehouse chest
    gets them, and the hover shows "N of M brought". A second player's deliveries add to the same count.
OQ. **Hunts:** Shift+E to a hunt, E to take it on, kill the creatures: hover shows "you: N of M". Kills before taking it
    on don't count. E with enough hands it in.
OR. **Reward:** after a quest is done, every worker's happiness in the panel jumps by about 10, and the board gets a new
    quest in that place after QuestRefreshMinutes.
OS. **Coins:** with QuestCoins 20 and coins in a Market chest, finishing a quest moves 20 coins into your inventory.

### 0.29.0: villager requests

HK. **Food request:** leave a guard without food in their pack until they've eaten fewer than two meals. Their hover shows
    "Wants a meal from the cook", and the Requests tab lists it. With food in a Tavern chest, the Cook fetches some and brings it
    ("bringing ... a meal"). The request then goes away.
HL. **Tool request:** take a woodcutter's axe away. "Wants an axe from the blacksmith". With an axe in a chest the Blacksmith
    carries it over; with none, but the materials and a station, the Blacksmith makes one and brings it.
HM. **Mead request:** a guard with no healing mead asks the Brewer. With healing meads in the Brewery chest, the Brewer brings
    two. With none, the Brewer fills the next empty fermenter with a healing mead base first.
HN. **Upgrade request:** a villager wearing a quality 1 item with a known recipe asks for an upgrade. The Blacksmith does it as
    in test HE.
HO. **Order:** with two or more requests for the same worker, press Up on the second. It becomes first and shows "order set
    by you"; the worker serves it first. Unpin puts it back where the automatic order wants it. Relog: the order you set is kept.
HP. **Talk:** look at the Cook and press Y. The panel opens on the Requests tab, filtered to the Cook, with the Cook saying who's
    next. Y anywhere else in the settlement still opens the panel as before.
HQ. **Another player's villagers (multiplayer):** a request from a villager another game runs is still filled: the item ends up
    in their pack (or at their feet if it's full).
HR. **Off:** with `VillagerRequests = false`, nobody posts requests, the hover lines go and the tab says requests are off.

### 0.28.0: gear upgrades

HE. **First upgrade:** put a level 2 forge in the Blacksmith's building and the materials for a Bronze axe upgrade in a chest.
    Give a woodcutter a quality 1 Bronze axe. The Blacksmith fetches the materials, works at the forge ("working on upgrading
    ..."), walks to the woodcutter and fits it. The axe is now quality 2 and fully mended, and the materials are gone from the chest.
HF. **Station level:** with only a level 1 forge, the same upgrade doesn't happen. Add a forge upgrade (anvils or the like) and
    it does.
HG. **Worn first:** give a guard a worn quality 1 sword and a quality 1 spare in their pack. The worn one is upgraded first.
HH. **Known recipes:** on a character that hasn't learned, say, Iron armor, a villager wearing Iron armor isn't upgraded and the
    Blacksmith doesn't make new Iron gear for them. Learn the recipe (pick up the material) and within about a minute it starts.
    With `OnlyKnownRecipes = false` it doesn't wait.
HI. **Villager walks off:** while the Blacksmith works on an upgrade, send that villager away with G. The Blacksmith gives up
    after a short while and puts the materials back into a chest.
HJ. **Top quality:** an item at its top quality is never picked. A villager whose gear is all at top quality gets nothing.

### 0.27.0: speed and tooling

GY. **Same as before:** a quick run of the earlier combat tests (a roll that misses, armor, a knock-out, a follower defending you)
    and a work day (gather, chop, store). Nothing should behave differently from 0.26.0.
GZ. **Old saves:** load a world saved with 0.26.0. Villagers keep their names, jobs, homes, beds, levels and packs.
HA. **Config tidy:** the first start writes "Config: removed the old setting" lines to the log and those lines are gone from
    `villagers.valheim.cfg`; the second start writes none.
HB. **Deploy:** with `DeployDir` set in `Environment.props`, `dotnet build` ends with "Villagers: copied Villagers.dll to ..."
    and the game loads that copy.
HC. **Closed doors (from the review, never tested):** close every door of a house and send a villager to its bed. The game's own
    route planner treats a closed door as a wall, so watch whether they walk round looking for a way in. If they do, tell me and
    I'll open doors ahead of the planner.
HD. **Loading the pack (from the review, never tested):** hire a villager with a tool in their pack, leave the area and come
    back (or relog). The pack loads one item at a time, which marks it changed each time; check they still hold their weapon and
    their job tool afterwards, not bare hands.

### 0.26.0: game rules

GS. **Weapon wear:** give a villager a bronze axe and watch the durability bar drop as they chop (hover the axe in their pack).
GT. **Shield wear:** a villager blocking greydwarves loses shield durability; when it breaks they swap to another shield or none.
GU. **Fall damage:** walk a following villager off a 10 m cliff: about 37 damage. Through a portal: none.
GV. **World modifiers:** start a world with enemies set to bigger and faster. Villagers are your size, their helmets fit, and they
    walk and run at your pace.
GW. **Camera:** stand next to a villager fighting a troll. Their blocks and hits don't shake your camera; yours do.
GX. **Chest in use:** on a server with two players, open a chest on one game while a villager run by the other game wants it; the
    villager waits until it's closed, and nothing is doubled or lost.

### 0.25.0: markers, signs and the brewer

GJ. **Mining marker:** put a mining marker by copper deposits 30 m outside the settlement's edge. A miner mines only those and
    brings the ore back; rocks inside the settlement are left. Remove the marker: they mine inside the settlement again.
GK. **Hunting marker:** put a hunting marker in a meadow with deer 80 m away. The hunter hunts only deer inside its ring (hover the
    marker to see it) and lets one go once it runs well past it.
GL. **Fishing marker:** put a fishing marker on a lake shore; the fisher fishes from that shore, not the nearest water.
GM. **Too far:** a hunting marker 300 m away says "Too far from any settlement" on its hover and the hunter ignores it.
GN. **Smelter sign:** with two smelters, one under a Smelter sign and one not, the stoker feeds only the one in the Smelter.
GO. **Brewer, filling:** with a fermenter under a roof and 2 minor healing mead bases in a chest, a brewer fills the fermenter.
GP. **Brewer, tapping:** when the mead is ready the brewer taps it, picks up the 6 meads and stores them in the Brewery (or
    Storehouse).
GQ. **Brewer, making bases:** empty the bases, put honey, blueberries, raspberries and dandelions in a chest and have a cauldron
    on a fire: the brewer makes a minor healing base at the cauldron, then fills the fermenter with it.
GR. **Brewery sign:** with a Brewery sign on one building, a fermenter outside it is left alone.

### 0.24.0: hire costs and errands

GD. **Cost:** a Meadows wanderer's hover says "Hire for 500 coins"; a Black Forest one 1000. With 400 coins, E says they want 500.
GE. **Food:** use cooked meat on a wanderer: "wants coins, not food". Set `hire_with_food: true`: 5 cooked meat hires them again.
GF. **Fetch errand:** find a wanderer whose hover says "bring 20 Resin (0/20)". Use resin on them from the hotbar with 12: "12;
    8 to go". Bring 8 more: the hover turns green, and E costs half (500 for Black Forest).
GG. **Slay errand:** on one that says "kill 10 Greydwarfs", Shift+E: "(0/10)". Kill greydwarfs: the count goes up; at 10 the price
    halves. Greydwarfs you killed before Shift+E don't count.
GH. **Server:** on the dedicated server, a second player's kills don't count toward your errand, and fetch deliveries from either
    player count for both.
GI. **Old file:** with the 0.23.0 hiring file still in place, costs are 500 to 4000 and errands show.

### 0.23.0: wanderers in every biome

FX. **File:** start the game: `BepInEx/config/villagers.hiring.yaml` exists with eight biome sections, and the log says
    "read villagers.hiring.yaml: wanderers spawn in Meadows, Black Forest, ... Deep North".
FY. **Swamp wanderer:** go to the Swamp (or `spawn VLG_Villager` there with devcommands): the hover says "from the Swamp, Level 7" to 9;
    their pack holds one iron weapon, the iron set and a banded shield, and the swamp food, and they wear the armour.
FZ. **Plains and Mistlands:** the same in the Plains (13-15, black metal) and Mistlands (16-18, carapace). Check the log for any
    "Unknown item in config" line and tell me the name.
GA. **Edit:** change `meadows: levels: 1-3` to `5-5` and save; within 3 s a new Meadows wanderer is level 5.
GB. **Spawn off:** set `deepnorth: spawn: false`, restart: the log no longer lists the Deep North.
GC. **Server:** on the dedicated server, change a biome's food in the server's file: a wanderer that spawns near a player gets the
    server's food.

### 0.22.0: the animal keeper

FS. **Feeding:** tame two boars inside a settlement, put 20 raspberries in a chest, set a villager to Animal keeper. When the boars
    are hungry the keeper fetches raspberries, walks over and puts two down; the boars eat them and show the hearts of being fed.
FT. **No food:** empty the chest: the keeper shows "no food the animals eat in the chests".
FU. **Eggs:** with 3 hens and 2 eggs lying around, the keeper leaves the eggs (fewer than 8 chickens). Set `KeeperHatch` to
    `ChickenEgg=Hen Chicken:2`: they pick the eggs up and store them.
FV. **Others leave the feed:** with a gatherer working nearby, the food the keeper put down stays for the animals.
FW. **Second job:** give a villager Farmer then Keeper. When the animals are hungry they switch to Keeper; the settlement panel's
    job line shows Keeper's share as how short it is.

### 0.21.0: the villager list and map pins

FM. **List:** hire two villagers, settle one at a banner and leave one following. Press O: both are listed with level, job or
    "following", and how far away. Walk 300 m off: the settled one shows about 300 m and the right direction.
FN. **Map:** press Map on the settled one: the big map opens there. Close it: the pins "(name) (Woodcutter)" and "(name) (following)"
    are on the map.
FO. **Far away:** with the settled one out of anyone's loaded area, the pin and the list still show them at the settlement.
FP. **Fallen:** let one die: within 10 s the list shows them in red with "back in about 10 min" and the pin moves to where they fell.
FQ. **Server:** on the dedicated server, a second player sees only their own villagers in their list and on their map.
FR. **Off:** `MapPins = false`: the pins go; O still opens the list.

### 0.20.0: levels

FF. **Shows:** hover over one of your villagers: "Level 1 (0/50)" (or 2 or 3 for a new wanderer). The panel row and the wheel show "Level 1" / "lv 1".
FG. **Weaker at level 1:** with `DetailedLog` on, have a level 1 villager with a bronze sword fight a greyling: hits are visibly
    smaller than yours with the same sword. `villager_level 20` on them: hits are now about what yours would be at sword skill 100.
FH. **Off:** `Levels = false`: hits are back to the 0.19.0 rolls and the hover has no level line.
FI. **Experience:** a woodcutter at work for a few minutes: `villager_debug` shows their experience going up; after 50 they reach
    level 2 and you get "(name) reached level 2" at the top left.
FJ. **Fishing speed:** `villager_level 20` on a fisher: casts take about 23 s instead of 45.
FK. **Respawn:** let a level 5 villager die; when they come back they're still level 5.
FL. **Another PC:** on the dedicated server, with the villager run by another player's PC, hit a creature next to them: the level
    and experience still go up (the hit is sent to the game that runs them).

### 0.19.0: hunters and fishers

Turn on `DetailedLog` on the game that runs the villagers.

EW. **Hunter with a bow:** give a villager a bow and arrows, set them to Hunter (J) at a Meadows settlement with deer nearby.
    They walk out, shoot from range, wait by the body and bring back deer meat and hides. The log shows "going after", "killed an animal".
EX. **Hunter without a bow:** with only a spear or club, they close in and hit. A boar that fights back is fought as usual.
EY. **Tamed animals:** tame a boar inside the hunting range. Hunters leave it alone.
EZ. **Nothing to hunt:** with no animals within 80 m the hover says "no animals to hunt within 80 m" and they store what they carry.
FA. **Fisher:** settlement by a lake or the sea. Put a fishing rod in the fisher's pack and plain bait in a chest. Their hover goes
    "looking for water", then "fishing for Perch" at the water's edge; after a few minutes perch arrive in a chest.
    `villager_debug` ends with the count of casts and fish.
FB. **Wrong bait:** at Black Forest water with only plain fishing bait, the hover says they need mossy bait (the Black Forest kind).
FC. **No water:** a settlement with no water within 60 m says "no water within 60 m of the banner".
FD. **Two jobs:** give a villager Farmer and Hunter (H for the second). Empty the chests of meat: within a minute or two they switch
    to hunting ("Hunter things are shortest").
FE. **While away:** leave for two in-game days with a hunter and a fisher (and bait in a chest). On return the banner's summary
    lists raw meat and fish added and bait used.

### 0.18.0: biome traders and the trader file

EO. **File written:** start the game once. `BepInEx/config/villagers.traders.yaml` exists, and the log says
    "read villagers.traders.yaml: 10 biomes, ... items for sale, 22 bought".
EP. **Starts where they stand:** hire a trader at a Meadows settlement. Their trade window says "Sells Meadows (where they stand) goods"
    and lists wood, stone, flint, berries and the rest of the Meadows list.
EQ. **Change biome:** as the owner, press Change biome until it says Black Forest. With Eikthyr beaten, copper, tin, bronze and the
    Black Forest list show. A second player sees the same biome on that trader, and has no Change biome button.
ER. **Locked biome:** set it to Swamp before The Elder is beaten: the buy side is empty with "(name) sells Swamp goods once The Elder is beaten."
    Selling to them still works. Beat The Elder (or `setkey defeated_gdking`) and the Swamp list appears.
ES. **Item ages:** set it to Mountain with Bonemass beaten: silver ore is there; black metal (Plains) isn't, even on Mixed, until Moder.
ET. **Edit while playing:** with the window open, change `Wood: 20, 20` to `Wood: 20, 5` in the Meadows list and save. Within a few
    seconds the price shows 5. Add a line `Nonsense: 1, 1`: the log names it once and nothing else breaks.
EU. **Server copy:** on the dedicated server, change a price in the server's file. A joined player's window shows the new price
    within a few seconds, and editing the player's own file changes nothing while on that server.
EV. **Gate:** set `gate: known` and reload: a fresh character sees only items they've picked up before. Set it back to `bosses`.

### 0.17.2: armor

Turn on `DetailedLog` on the game that runs the villagers. Give each test villager the full bronze set and three foods.

EJ. **Armor shows:** `villager_debug` on a villager in bronze reads "armor 24" (more with upgraded pieces), and their health is 25 plus their foods.
EK. **Hits shrink:** let a greyling or a boar hit them: the log line "hit by ...: X damage, Y after armor 24" shows Y well below X.
EL. **Eikthyr:** bring three villagers in bronze with food. Each hit takes a slice of their health, not all of it, and none goes down
    to one hit. Afterwards their armor has lost some durability; a repairer at the settlement fixes it.
EM. **No food:** a villager with an empty food list has 25 health. Eikthyr can still drop them in a couple of hits; that's expected.
EN. **Compare:** `ArmorWorks = false` gives the old full-damage hits ("after armor 0"); turn it back on afterwards.

### 0.16.0: roads and trouble spots

Put two settlement banners so their areas are close (their edges 20 to 30 m apart), with something in between that needs a path
(a fence with a gap, a slope, trees). Turn on `DetailedLog` for the mover lines.

DX. **Learn a road:** set a villager to Wait near the edge of settlement A. Stand inside settlement B within 40 m of them, hold T,
    "Gather around me": they walk over. In A, `villager_routes` says "1 road to other settlements".
DY. **Use it:** set them to Follow, walk them back to the same spot in A, Wait, go back to B, Gather again: `villager_debug` on them
    reads "following a remembered road" on the way. Do it the other way (waiting in B, you in A): they use the same road.
DZ. **Blocked road:** build a wall across the road and Gather again: the log says "a remembered road between settlements is blocked now",
    and they find a way round.
EA. **Detour:** make a trouble spot inside a settlement (CR: a log where workers keep getting stuck, until the panel lists it). Keep the
    log there: new trips that ran through that square now bend round it (the log says "steering round 1 trouble spot") and stop
    getting stuck there. `villager_debug` counts the detours.
EB. **No way round:** make the trouble spot a doorway (stuck 5 times in a doorway): trips still go through the door, no detour.
EC. **Off:** `Roads = false`: no new roads. `SteerAroundTrouble = false`: no detours. Steps CO to CT still pass.

### 0.15.0: portals, dungeon doors and ships

Hire three villagers and set them to Follow (E with the alternate key, or the wheel). Have two portals with matching tags far apart.

DM. **Portal:** walk through a portal with all three within a few metres: after the loading screen they appear behind you within
    a few seconds. Their packs come too (open one).
DN. **Portal rules:** give one of them a copper ore (put it in their pack), go through: that one stays and waits by the portal, the
    message names the copper ore, the other two come. Take the ore out, set them to Follow, go through again: now they come.
DO. **Left behind on purpose:** leave one follower 40 m away and go through: that one stays (they were out of range); G later still calls them.
DP. **Dungeon:** walk into a Black Forest burial chamber or a crypt: your followers come in behind you. Walk out: they come out too.
DQ. **Ship, boarding:** stand on a raft or a karve near your followers: they get on within a second or two, one place each, standing
    on the deck or in a seat, and none at the helm. On a longship all three fit.
DR. **Ship, sailing:** sail for a minute, turn hard, go through waves: they stay in place and don't fall in or swim.
DS. **Ship, swimming:** jump off in deep water and swim around: they stay aboard. Climb back on: nothing changes.
DT. **Ship, landing:** steer to a shore, get off onto land: they get off and stand behind you, then follow as usual.
DU. **Wait aboard:** on the ship, tell one to wait (the wheel, or the alternate key + E), get off: that one stays on the ship; the others come with you.
    Set them to Follow again: they come to you on land.
DV. **Friend's game:** with a friend on the server, do DM and DQ while the friend stands nearby. The followers come through and board
    the same way, and the friend sees them seated on the ship.
DW. **Off:** `FollowThroughPortals = false`: they stay behind at the portal (G still calls them). `FollowOnShips = false`: they swim after you as before.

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
spawn biomes and chance, settlement radius, which items each job collects, the size of field and forest areas, the J, H, Shift+H and G keys,
who runs villagers (`[8 - Server]`), movement (`[9 - Movement]`: path searches per frame, fire margin, teleport distance) and jobs v3
(`[10 - Jobs v3]`: searches per frame, give-up time, claim time, stock targets, which items each job makes, shortage margin, job hold time) and homes and routine
(`[11 - Homes and routine]`: houses on or off, the routine on or off, wake, stop-work and bed times, rain shelter, time in bed to be rested and how long it lasts,
food carried, stamina on or off, base stamina, regen, running and swing costs, attack meads in fights) and crafting and trade
(`[12 - Crafting and trade]`: craft time, cauldron meals, Blacksmith repairs and gifts with the gift wait; the trader settings moved to the trader file in 0.18.0) and, new in 0.8.0, combat (`[13 - Combat]`: smart combat on or off,
decisions per frame, engage and cornered ranges, ranged distance, block chance, eitr regen, healer threshold and support staff time, focus fire,
knock-outs with time down and health on revival, formations, raid alarm and its enemy count) and guards (`[14 - Guards and patrols]`: engage range,
most patrol points, pause at each point, loop distance, fuel top-up) and, new in 0.9.0, catch-up (`[15 - While away]`: on or off, least and
most days, what each job adds per day, meals per day) and, new in 0.10.0, the panel (`[16 - Settlement panel]`: on or off, how long the
hand-sounded alarm lasts; the panel key, Y, is under `[5 - Keys]`) and, new in 0.11.0, the wheel (`[17 - Companion wheel]`: on or off,
how far waiting villagers count as with you, how far they go after your target; the wheel key, T, is under `[5 - Keys]`) and, new in 0.12.0,
route memory (`[18 - Route memory]`: on or off, most routes, shortest route, stuck count for a trouble spot). The role key (U), patrol key (L) and shift key (Shift+L) are under `[5 - Keys]`. The move-to key (K, beds and the trader's chair) is under `[5 - Keys]`. Hunting and fishing are under `[20 - Hunting and fishing]` (0.19.0) and levels under `[21 - Levels]` (0.20.0). The villager list is under `[22 - Villager list]` (0.21.0). The animal keeper is under `[23 - Animal keeper]` (0.22.0). Wanderers by biome are in `villagers.hiring.yaml` (0.23.0). Hire costs and errands too (0.24.0). Markers are under `[6 - Jobs v2]` and the brewer under `[24 - Brewer]` (0.25.0). Game rules are under `[25 - Game rules]` (0.26.0). Upgrades are `BlacksmithUpgrades` and `OnlyKnownRecipes` under `[12 - Crafting and trade]` (0.28.0). Requests are `VillagerRequests` under `[12 - Crafting and trade]` (0.29.0). Stances use `AggressiveEngageRange` and `FollowerLeash` under `[13 - Combat]`; catching up is `FollowerCatchUp`, `CatchUpDistance` and `CatchUpMaxDistance` under `[19 - Travel]` (0.30.0). The gear view is `GearView`, `VillagerQuickSlots`, `GearViewSide`, `GearViewOffsetX` and `GearViewOffsetY` under `[26 - Gear view]` (0.31.0). Tombstone reclaim is `ReclaimTombstone`, `ReclaimFollowRange` and `ReclaimHomeRange` under `[2 - Survival]` (0.32.0). The villager panel is `VillagerPanelKey` under `[5 - Keys]` (N) and `VillagerPanel` under `[27 - Villager panel]`; wages are Melee tactics are `MeleeTactics`, `ComboHits`, `ParryChance`, `ParryChanceMax`, `StepOutChance`, `StaminaReserve`, Groups and flanking are `GroupClear`, `GroupSize` and `Flanking` under `[13 - Combat]` (0.35.0). Seeing, reaching, doors and safe moves in a fight are `FightOnlyWhatTheySee` under `[13 - Combat]` (0.36.0). Bow drawing is `BowDraw`, `BowMinDraw`, `BowFullDrawRange` and `BowLead` under `[13 - Combat]` (0.37.0). Breaking off and indoor fights are `BreakOffSeconds`, `IndoorFights` and `DefendRange` under `[13 - Combat]` (0.38.0). Trader gates are `gate:` and each biome's `full:` in villagers.traders.yaml (0.39.0). No new settings in 0.40.0.- `7 - Debug`: **JobLog** (off): one log line per job reason change, give-up and stuck villager.- `28 - Job quality` (new, admin): **RespectWards** (on), **ToolsFromChests** (on), **ToolReturnSeconds** (60),- `28 - Job quality`, added in 0.43.0: **StockLimit** (500; 0 = none), **StockLimits** (per item, `Item:amount`),- `28 - Job quality`, added in 0.44.0: **IdleLife** (on), **IdleStartSeconds** (10), **IdleRadius** (10 m),- `9 - Movement`, added in 0.45.0: **SameFloorHeight** (1.2 m), **ShortRouteSeconds** (8).- `9 - Movement`, added in 0.46.0: **SettlementMap** (on), **MapWorkPerFrame** (200).- `9 - Movement`, added in 0.47.0: **Ladders** (on).- `9 - Movement`, added in 0.48.0: **LedgeCheck** (on), **SafeDrop** (3 m), **DoorLineup** (on).- No new settings in 0.49.0.- `16 - Settlement panel`, added in 0.50.0 (this game only): **WindowLayer** (on), **WindowDrawingOrder** (0 = automatic).- `16 - Settlement panel`, added in 0.51.0 (this game only): **BuildWindowsOnce** (on), **PrebuildWindows** (on).- `17 - Companion wheel`, added in 0.52.0: **PointOrders** (on), **PointRange** (40 m), **PointGiveUpSeconds** (60 s, admin).  4 - Settlement: StokerKilnWood (Wood), LandingHold (true), LandingHoldSeconds (8), AvoidLava (true).  17 - Companion wheel: PointWorkers (2), PointWorkArea (8), PointPickup (true).  17 - Companion wheel: DoAsIDo (true), DoAsIDoRange (20).  17 - Companion wheel: DoorsClosedToVillagers (true).  No new settings. Marker sizes in the config are still the defaults for each kind.  New in "2 - Survival": NeedsOn (true), NeedsSkillGain (true), UnhappyBreaks (true), StewardGathersCoins (true).  New in "2 - Survival": TraitsOn (true), TraitCount (2, 0 to 4).  New in "4 - Settlement": QuestBoardOn (true), QuestBoardSlots (3), QuestRefreshMinutes (10), QuestHappiness (10),
  QuestXp (5), QuestCoins (0).
  13 - Combat: ArmorScale (1).
- `5 - Keys`, added in 0.52.0: **PointKey** (V).
  **IdleChores** (on), **IdleChoreRadius** (15 m), **IdleSit** (on), **IdleWander** (on), **IdleSpeech** (on),
  **IdleSpeechSeconds** (300), and **IdleSpeechRange** (20 m, your own game's setting).
  **DropJunk** (on), **JunkItems** (`Stone, Resin`), **CookRawReserve** (10), **CookCookedLimit** (100; 0 = none),
  **FarmerSeedReserve** (5).
  **StandSpotAfter** (8 s), **StandSpotTries** (3; 0 turns stand spots and the blocked-swing check off), **DrySwings** (3),
  **LowChop** (on), **LowChopBelow** (0.3 m), **CookPrepTarget** (10; 0 off), **CookOtherFoods** (5; 0 = meals list
  only), **CookStations** (`$piece_cauldron, $piece_preptable`).
  **StuckWatchSeconds** (12): how long a walking villager can stand still with no work done before it's noted as stuck;
  0 turns the watcher off.
 `BlockReaction` and `CombatSpacing` under `[13 - Combat]` (0.34.0).
 `DailyWage` (0 = off) and `WageStrikeDays` under `[2 - Survival]` (0.33.0).
On a server, the server's settings win.

What traders sell and buy, and their prices, are in `BepInEx/config/villagers.traders.yaml` (0.18.0, see "What 0.18.0 adds").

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
  `SettlementBanner.cs` the banner, `Respawner.cs` death and return (on the server), `Net.cs` server helpers (who runs what, messages, finding players), `VillagerPack.cs` the separate pack, `TraderShop.cs` what the trader sells and the age rules (`ItemAge`, 0.14.0), `TraderMarket.cs` selling and falling prices, `AreaMarker.cs` field and forest markers, `PlantTable.cs` what the cultivator can plant, `RepairUtil.cs` repairs,
  `Jobs/` one file per job, `Brain/` the brain and its layers (phase 2), `Move/` the mover, path budget and fire avoidance (phase 2),
  `Settlement/` the registry, claims, building signs and job scheduler (phase 3) and houses (phase 4), `Brain/Routine.cs` the daily routine (phase 4),
  `Brain/Pose.cs` lying in bed and sitting (0.7.1), `Jobs/Crafting.cs` crafting for any worker and `Jobs/BlacksmithJob.cs` the Blacksmith (phase 5), `TraderBook.cs` the trader's sales book (phase 5),
  `Combat/` the shared enemy list, combat driver, roles, focus fire, knock-outs, formations and raid alarm (phase 6), `Settlement/Patrol.cs` guard routes and shifts (phase 6),
  `Settlement/CatchUp.cs` catch-up while away (phase 7),
  `UI/UiKit.cs` the shared screen pieces in the game's look (0.13.0) and `UI/SettlementPanel.cs` the settlement panel (phase 8), `UI/CompanionWheel.cs` the companion wheel (phase 9), `UI/TradeWindow.cs` the trade window (0.14.0),
  `Brain/Orders.cs` orders from the panel and the wheel, `Move/RouteMemory.cs` route memory (phase 10),
  `Move/Travel.cs` following through portals and dungeon doors and `Move/Ships.cs` riding ships (0.15.0);
  roads and detours are in `Move/RouteMemory.cs` (0.16.0); `Combat/DodgeGuard.cs` makes a swing miss during a roll (0.17.0); `Combat/VillagerArmor.cs` armor on villagers (0.17.2);
  `TraderConfig.cs` the trader file and the biome choice (0.18.0);
  `Jobs/HunterJob.cs` and `Jobs/FisherJob.cs` (with the shore search) hunters and fishers (0.19.0);
  `Leveling.cs` levels, experience and skills (0.20.0);
  `Roster.cs` the villager list and map pins (0.21.0).
  `Jobs/KeeperJob.cs` the animal keeper (0.22.0).
  `HiringConfig.cs` the hiring file: wanderers by biome (0.23.0).
  `Errands.cs` wanderers' errands and kill counts (0.24.0).
  `Jobs/BrewerJob.cs` the brewer (0.25.0).
  `GameRules.cs` gear wear, camera shake and world modifiers for villagers (0.26.0).
  `Combat/DamagePath.cs` the one patch on a hit, `ConfigTidy.cs` the config clean-up, `Environment.props.example` local paths (0.27.0).
  `KnownRecipes.cs` shares each player's learned recipes; upgrades are in `Jobs/BlacksmithJob.cs` (0.28.0).
  `Requests.cs` villager requests and the workers' delivery, the Requests tab in `UI/SettlementPanel.cs` (0.29.0).
  `Combat/Stances.cs` follower stances, `Move/FollowerCatchUp.cs` followers left behind come to you (0.30.0).
  `UI/GearView.cs` the gear view beside a villager's pack, `QuickSlots.cs` villagers' quick slots, `Compat/AzuEpi.cs` the
  optional link to Azumatt's Extended Player Inventory (0.31.0).

  `GearLooks.cs` keeps villagers' worn gear in step for everyone, `Move/TombReclaim.cs` walking back to their tombstone
  (0.32.0).

  `UI/VillagerPanel.cs` the villager panel, `WorkLog.cs` the work a villager has done, `Wages.cs` hire price and wages,
  `GearLocks.cs` gear chosen per slot, `Carry.cs` what a villager keeps through death (0.33.0).
  `Combat/CombatMelee.cs` combos, reactions, spacing and stamina in melee, and the combo patch (0.34.0).
  `Combat/CombatGroups.cs` getting clear of a group and flanking (0.35.0).
  `Combat/CombatReach.cs` only fighting what they can see or reach, safe fight moves (0.36.0).
  `Combat/CombatBow.cs` drawing a bow like a player (0.37.0).
  `Combat/CombatIndoors.cs` breaking off a fight, and fights indoors and in dungeons (0.38.0).
  `TraderConfig.cs` the discovered gate and each biome's full boss (0.39.0).
  `KnownRecipes.cs` recipe lists by message (0.40.0).
  `Jobs/JobReport.cs` job reasons, problems, stuck watcher, Job now answers, villager_jobs (0.41.0).
  `Wards.cs` other players' wards (0.42.0).
  `Jobs/StandSpots.cs` places to stand and blocked swings (0.42.0).
  `Jobs/Tools.cs` tools borrowed from the settlement's chests (0.42.0).
  `Jobs/Limits.cs` stock limits and dropping junk (0.43.0).
  `Jobs/IdleLife.cs` tidying, sitting, wandering and saying why (0.44.0); `UI/Speech.cs` the speech bubble RPC (0.44.0).
  `Move/Mover.cs` same-floor checks, short ways and teleport landing (0.45.0).
  `Settlement/SettlementMap.cs` the settlement's own map of floors, stairs, doors and ladders, and its way finding (0.46.0).
  `Settlement/SettlementMap.cs` and `Move/Mover.cs` ladder links and climbing (0.47.0).
  `Move/Mover.cs` ledge checks, safe drops and doorway line-up; `Settlement/SettlementMap.cs` one-way drop links (0.48.0).
  `Move/MoveTests.cs` villager_goto, villager_path and villager_map (0.49.0).
  `UI/UiKit.cs` the villagers' window layer (0.50.0).
  `UI/WindowCache.cs` builds the wheel and the panel's frame ahead of time (0.51.0).
  `UI/Pointing.cs` orders by pointing, on your side and on the villager's (0.52.0).
  New: Move/Lava.cs. Changed: Jobs/StokerJob.cs, Move/Mover.cs (doors, lava), Brain/Pose.cs, Villager.cs (landing hold),
  Brain/Layers.cs (safety), Combat/VillagerArmor.cs, VillagerConfig.cs, WorldReset.cs, Plugin.cs.

  Changed: UI/Pointing.cs, Brain/Orders.cs, Villager.cs, VillagerConfig.cs, Plugin.cs.

  New: UI/Mimic.cs. Changed: UI/Pointing.cs (Pick, follow again after copying), UI/CompanionWheel.cs, Brain/Orders.cs,
  Villager.cs, VillagerConfig.cs, WorldReset.cs, Plugin.cs.

  New: Move/KeepOut.cs. Changed: Move/Mover.cs (doors), Jobs/VillagerJob.cs (GoTo), UI/Pointing.cs, VillagerConfig.cs, Plugin.cs.

  New: UI/SettlementZones.cs. Changed: UI/SettlementPanel.cs, AreaMarker.cs (own size, paused, move, follows a move
  made on another PC), Plugin.cs.

  New: Needs.cs, Jobs/StewardJob.cs. Changed: Villager.cs (Steward job, VLG_Paid, needs tick, breaks, stamina),
  Jobs/VillagerJob.cs, Wages.cs, Leveling.cs, UI/VillagerPanel.cs (job buttons a little shorter to fit 15 jobs; Pay
  and needs), VillagerConfig.cs, WorldReset.cs, Plugin.cs.

  New: Traits.cs. Changed: Needs.cs (traits in happiness and breaks), Leveling.cs (learning, hit strength),
  Villager.cs (speed, stamina, hover text), Combat/CombatMelee.cs (dodging), Combat/CombatDriver.cs (when they back
  off), UI/VillagerPanel.cs, VillagerConfig.cs, WorldReset.cs, Plugin.cs.

  New: Settlement/QuestBoard.cs. Changed: Settlement/RoleSign.cs (the Sign patches hand the board its hover and E),
  Needs.cs (a quest cheers workers up), Leveling.cs, Villager.cs, VillagerConfig.cs, WorldReset.cs, Plugin.cs.

This is an original mod. It takes ideas from Vikings for Hire and Offline Companions but no code or assets.
