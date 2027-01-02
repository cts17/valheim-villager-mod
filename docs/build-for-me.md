# Build one for me: how it works, what to test

Version 1.9.0. The rules have tests. Choosing, placing, building by villagers were played on 2027-01-01. Still to try: a slope, lining up with your own build.

## How it's put together

- `Build/Rules/HouseKit.cs` and `HouseOne.cs` draw the houses. They're copies from NPC Villages, whose tests check every house. A test in each mod fails when the two differ.
- `Build/Rules/Designs.cs` lists what can be chosen for each kind of sign. A new kind of building is added there.
- `Build/BuildSite.cs` keeps the plan on the sign. The pieces themselves say which of them stand (`BuildMarks.cs`).
- `Build/BuildWork.cs` is the villagers' part. `UI/BuildPages.cs` is the tab. `UI/PlanPicture.cs` makes the pictures.
- `Build/BuildHelp.cs` is a player building along with the hammer. `Build/Rules/PlanAim.cs` says which piece they look at.
- It began as the blueprint work on `claude/villagers-blueprints-p5b8am`. Reading blueprint files was left out.

## Test list

Use a copy of your world. `BuildForMeSeconds` at 0.2 saves time. With `BuildForMeUnlocks` on `Off` you see all 54 houses on a new character.

**Choosing**

1. Hang a building sign on a post in a settlement and make it a House. Open Build. Six houses show, their pictures come in one by one.
2. Are the pictures clear, by night too? A click on the big one shows another side.
3. Show others, then a size. Does the game stutter?
4. A Blacksmith's sign says there are no designs yet.

**Placing**

5. Place. The front faces you. Turn it, lift it, then stop with a right-click. A click never swings your weapon.
5a. Beside your own house the walls run exactly parallel. Beside an older house too.
6. It's red over another house, a big rock, or too far from the sign, with the reason.
7. On a slope the ground gets level, without a cliff at the edge. On flat land too, no grass comes through the floor.

**Building**

8. With wood and stone in the chests, two or three villagers build it from the ground up. Nothing falls, nothing stands double.
8a. The whole ground floor lies there before the first wall goes up.
8b. Take out your hammer there. Lit pieces can be built: look at one, press E, then hold E. Try it with the material in your pack, then only in the chests, then nowhere.
8c. Place a wall yourself right where a missing one is lit. Nobody builds it a second time.
9. Take the stone out halfway: the sign says it waits for stone. Put it back and they go on.
10. Leave halfway and come back. Then restart the game halfway.
11. Once finished: walk in, light the fire, sleep in a bed. The log says how many pieces wouldn't hold by themselves. It should be none.
12. Give a villager one of its beds.
13. Set `BuildForMeBuilders` to `Nobody`. The next house goes up by itself out of the chests.

**After**

14. Break a wall, build a shelf: it's yours like any house.
15. Take down: everything goes, the material comes back. A chest with things in it stays.
16. Build another: the first house stays.
