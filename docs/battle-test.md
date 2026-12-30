# The battle test

An admin command, `vlg_battle`, that sets down raiders and stand-ins for your side, up to 20 against 20, and measures what the battle costs your PC. It's off until you turn it on.

## What to type

Open the console with F5.

| Type | What you get |
| --- | --- |
| `vlg_battle 20` | 20 raiders against you alone |
| `vlg_battle 20 20 full` | 20 against 20, yours think as your companions do |
| `vlg_battle 20 20 simple` | yours on the game's simple AI |
| `vlg_battle 20 20 mix` | 8 of yours think for themselves, 12 are simple (`mix6` for 6) |
| `vlg_battle results` | one line for each battle since the game started |
| `vlg_battle clear` | stops the battle, everyone is gone |

You can add these in any order:

- `archers=4`: how many archers on each side. Without it, a fifth of them.
- `gear=plains`: the gear of a biome (`meadows`, `blackforest`, `swamp`, `mountain`, `plains` and so on). Without it, the biome you stand in. A wrong name lists the right ones.
- `far=30`: metres between the two sides, 15 to 45.
- `armor=old`: this battle without the rule that a quarter of each hit gets through.
- `companions`: lets your own companions stay near. They then fight for real, with their own gear.

## Test list, in this order

1. **Back up first.** Copy your world and your character somewhere safe. A copy of the world to test in is better still.
2. **Turn it on.** Set `BattleTest = true` under `07 - Combat` in the Villagers settings. Everyone in the game needs this version. Test alone first.
3. **Find a field.** Go to an open, level meadow, well away from any settlement (80 m past its edge or more). Leave your companions at home. Wear armor, because the raiders can kill you, and your own gear wears as usual.
4. **`vlg_battle 1`.** Is it a Viking in red? Does it stand still at first, then come for you? Can it hurt you, and you it?
5. **`vlg_battle 5`, then `10`, then `20`.** Do they keep swinging, or stand crowded behind each other? Do the archers shoot from a distance, with an arrow you can see?
6. **`vlg_battle 20 20 full`.** Stand back, don't join in, and look at the fight. Do yours go for them, and do both sides win some?
7. **Compare the brains.** From the same spot, looking the same way: `vlg_battle 20 20 full`, `vlg_battle 20 20 simple`, `vlg_battle 20 20 mix`. Do each twice, because one battle can differ from the next.
8. **Compare the armor.** `vlg_battle 10 10 gear=plains`, then `vlg_battle 10 10 gear=plains armor=old`. The old rule should drag on.
9. **See what's left.** Save, leave the world and come back. Nobody from the test should be there, and your villagers and settlement should be as they were.
10. **Turn it off.** Set `BattleTest` back to false.

The numbers are in `VillagersBattleTest.txt` in the BepInEx folder. If something went wrong, `LogOutput.log` in the same folder says what.

## Reading the result

- **Our planning** is everything the villagers' own brain does: whom to fight and where to stand, sight checks, path searches, then walking, blocking and swinging. This is the part we can make lighter.
- **The game's simple AI** runs the raiders and your simple fighters, along with any creature about.
- **The game moving bodies** is the same for every fighter, whatever thinks for it.
- **Everything else** can't be split from inside the mod: drawing, animation, physics, sound, hit effects, other mods, and waiting for the graphics card.

The frame limit and vertical sync are off while it measures, then go back to what they were.

If 20 full comes out much slower than 20 simple, planning is the problem and `mix` is the way. If they're about the same, it's the number of bodies, and planning on more cores wouldn't help much.

## Good to know

- A stand-in dies when beaten. A real companion would lie knocked out.
- Your own weapon skills go up from hitting raiders, as with any enemy.
- When a battle ends, everyone is taken away after 6 seconds.
