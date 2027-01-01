# Blueprints: how it works, and what to test

Version 1.12.0, built on 1.6.3. The rules (reading files, kinds, building order, loads, outlines) have tests. The rest hasn't been compiled against the game or played.

## How it works

1. Hang a building sign, set its kind, and open its **Blueprint** tab. Or build a **Building site** (hammer, Misc, 4 wood) and press E.
2. Pick a blueprint. The window shows its size, what it takes against what the chests hold, and what's left out.
3. **Place**, then look where it should go. The front of the building faces you.
   - Wheel: turn 15 degrees. Ctrl and wheel: 1 degree. Shift and wheel: up or down 10 cm. The arrow keys do the same as the wheel.
   - Left click: place. Right click or Esc: stop.
4. Villagers fetch material and build. The sign or board shows how far they are. Its window has Progress, Material and Crew.

## What was chosen

| What | How it is | Setting |
|---|---|---|
| Where files are read | The profile's `Blueprints`, the game's `Blueprints`, PlanBuild's search and save folders, `BepInEx/config/Villagers/Blueprints`, and the `Blueprints` folder that comes with the mod | `BlueprintFolders` adds more (this PC) |
| The kind of a file | Your choice in the window, else its folder, its `#Category`, its name, what stands in it, its description. The furnished and the bare version of a building go together | Choices are in `BepInEx/config/Villagers/blueprint-kinds.txt` |
| Height | Height 0 in the file is the ground. Pieces below it stand in the ground, and no cellar is dug out | |
| Who builds | Residents with nothing to do for 10 seconds, a load at a time. A crew you pick, instead of their own work. Companions you send. Guards, traders and healers don't lend a hand by themselves. Guards can't be picked | "Free hands help" in the window |
| Material | The full cost, from the settlement's chests, down to the Stock tab's minimums. A Building site outside a settlement also uses chests within 20 m of its board | `BlueprintsCost` |
| Not found yet | A piece waits until whoever placed it has found everything it's made of. The crafting station doesn't count. Others who open the window add what they know | `BlueprintUnlocks`: `Materials`, `Hammer`, `Off` |
| Left out | Pieces this game doesn't have or no tool builds, crops, wards, ships and carts, groundwork, Villagers' own signs | |
| Ground | Levelled at the height you place it, with a slope round it, never in or by water. Off by default for a Dock. Trees, bushes and small stones go, and give nothing. Big rocks and ore stop you from placing it | A tick in the window, `BlueprintsLevelGround` |
| In the way | Pieces already there stop you from placing it, unless they're the blueprint's own, such as the bare version of a furnished building. Those count as built | |
| Order | The building from the ground up in layers of a metre, then doors, then furniture and fires. Out of one material, they go on up to 3 m above the lowest gap | |
| Speed | 2 seconds a piece at level 1, 1 second at level 20, plus the walking | `BlueprintSeconds` |
| Support | Nothing falls while it's being built. Once finished every piece is checked, and what wouldn't hold by the game's rules is kept up | `BlueprintsCanFall` |
| Stopping | Pause. Stop: what stands, stays. Take down: the material goes back in the chests, or on the ground by the sign when they're full | |
| Multiplayer | Everyone needs this version. Only who places it needs the file, since the plan is saved on the sign or board. Settings follow the server | |
| Size | 5,000 pieces at most, 50 m from the sign or board to the building's middle, on top of its own size | |

## Shipping blueprints with the mod

Put them in `Thunderstore/plugins/Blueprints`, in a folder named after their kind:

```
Thunderstore/plugins/Blueprints/Tavern/The_Sleeping_Lox.blueprint
Thunderstore/plugins/Blueprints/Dock/The_Three_Keels.blueprint
```

The folders are `House`, `Tavern`, `Blacksmith`, `Market`, `Farm`, `Storehouse`, `Barracks`, `Smelter`, `Brewery`, `Dock`, `ReligiousSite` and `Tannery`.

- **In the zip** it has to be `plugins/Blueprints/...`, with `Villagers.dll` where it always was or in `plugins`. A mod manager copies what's under `plugins` with its folders, to `BepInEx/plugins/<Team>-Villagers/Blueprints`. It empties any other folder, so a `Blueprints` folder at the top of the zip would lose its kinds ([Thunderstore's packaging page](https://wiki.thunderstore.io/mods/packaging-your-mods)). The mod still finds files that end up loose beside `Villagers.dll`, and goes by their name and pieces for the kind.
- **For your own tests** a build with `DeployDir` set copies them along with `Villagers.dll`. It doesn't take away ones you've since removed.
- **Updates.** A mod manager replaces the mod's folder, so players keep their own files in `BepInEx/config/Villagers/Blueprints`. A player's file with the same name as a shipped one is used in its place. Kinds chosen in the window are kept by file name in `BepInEx/config/Villagers/blueprint-kinds.txt`, so don't rename a shipped file without need. A building that's already going up isn't touched: its plan is saved on its sign or board.
- **Servers** don't need the files, only who places one.
- Only ship blueprints you made, or may share.

## Not in it

- Nobody builds while no player is near, unless the settlement is kept running (`KeepLoaded`).
- What's on item stands or written on signs in a file isn't set up.
- Placing needs a mouse. There's no gamepad control yet.
- A piece someone breaks after the building is finished isn't rebuilt.

## Test list

Use a copy of your world, and a profile with its own copy of your blueprints. `BlueprintSeconds` at 0.2 saves time.

**First three**

1. **A sign.** In a settlement with two or three residents and a few hundred wood and stone, hang a sign on a post, make it a Farm, open Blueprint and place a small farm a few metres away. They should fetch, build from the ground and finish with a message. The sign should then count the building as its own.
2. **A big one.** Place The Three Keels or The Sleeping Lox, bare. Watch the frame rate while it's drawn in light, while you place it and while they build. Nothing should fall. The log says how many pieces wouldn't hold by themselves.
3. **Anywhere.** Put a Building site out in the wild with a chest beside it. Send your companions from its Crew page. They should build, wait when the chest is empty, go on once you fill it, and follow you again at the end.

**Files and kinds**

4. All your files show, each once, under the right kind. Change one with Kind, restart, and it's still there.
5. A kind without files says so, and so does a sign of that kind.
6. With all 350 or so files in the game's folder, opening the window doesn't freeze the game.
7. A file with pieces from a mod you don't have says how many are left out.

**Blueprints that come with the mod**

8. Install the zip with your mod manager in an empty profile. The shipped ones show under their own kind, without any other file. The log says how many came with the mod.
9. Copy a shipped file to `BepInEx/config/Villagers/Blueprints`, change it, and press Look again: only yours shows. Change the kind of another one, install the next version over it, and both are as you left them.

**Placing**

10. The front faces you. Height 0 sits on the ground. A foundation reaches into the ground.
11. Red, with the reason, over a house, an ore vein, a ward that isn't yours, a boss stone, or too far away.
12. On a slope: level ground under it, no cliff at its edge, and the sign still hangs. Nothing of a neighbouring house lost its ground.
13. The Three Keels at a shore: the quay stands in the water and the sea bed is left alone.
14. While placing, a click doesn't swing your weapon and the wheel doesn't zoom. Esc stops without opening the menu.

**Building**

15. Two or more builders don't work on the same piece. Nothing is built twice, also with a second player near.
16. An item with a minimum on the Stock tab stays in the chests. The window says what's missing.
17. On a new character: pieces of things not found yet wait, and go up once found.
18. At night, at mealtimes and in a raid they stop, and go on after.
19. Stand where a wall should come: it waits for you.
20. Leave halfway, come back, and restart the game: it goes on, with no piece missing or double.
21. Someone taken off the crew puts back what they still carry.

**After**

22. Pause, go on, stop: what stands stays up, also after a restart.
23. Take down: every piece gone, the material back. A chest with things in it stays.
24. Furnish a bare building: place the furnished file exactly on it (the arrow keys help). Only the furniture is added.
25. A dedicated server with two players: both see the progress, and the second can pause it without having the file.
