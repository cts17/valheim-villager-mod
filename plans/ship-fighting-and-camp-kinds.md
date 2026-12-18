# Fighting from a ship, and more kinds of work camp

Build plan, written 2026-12-17 against build 29 (5c48603) on `claude/project-thread-wtk1gt`.

Sources:
- "Villagers: next 10 features", **6. Fighting from a ship** (medium).
- "Villagers: 20 more ideas", **1. More kinds of work camp** (medium).

Design rules that apply to both:
- No unconditional flat stat boosts. Effects come from what villagers do.
- UI in Valheim's style: icons first, little text, tooltips on hover.
- Works without other mods.

---

## 6. Fighting from a ship

### How it works today
- `AboardLayer` (Move/Ships.cs) is second in the brain, after `DownLayer` and before `CombatLayer`.
- Once a follower is aboard, it holds a seat or deck spot through `Pose.HoldSeat`: pinned, no gravity, moving with the ship. The combat layer never runs.
- That is why followers sit idle while a serpent bites the player.

### What changes

**1. Battle stations.**
- `AboardLayer.Tick` looks for threats around the ship every 0.5 s: `Threats.Near(ship centre, ShipShootRange)`, default 40 m.
- When it finds one, each follower takes a job by role (`CombatRole`):

| Role | Aboard in a fight |
|---|---|
| Archer (bow or crossbow and ammo) | Stands at a deck spot on the threat's side with a clear line, and shoots |
| Mage (staff and eitr) | The same, with its staff |
| Healer | Stays seated; heals as it does on land, from the seat |
| Tank (shield) | Stands at the deck spot nearest the bow, faces the threat, blocks |
| Melee | Stays seated. Gets up only if an enemy is actually on the deck or within 2.5 m of the rail (a drake, a deathsquito); then swings from its spot without walking |

- A follower on Passive stance stays seated. On Defensive, it shoots only what has attacked the ship's crew in the last 10 s, using the existing hit record.
- Once the ship is clear for 5 s, everyone goes back to their seat.

**2. Standing spots.**
- The deck spots `ShipSeats` already finds are standing places: a `Seat` with `Anim == ""`.
- Battle stations reuse them. For each shooter, pick the free spot with:
  1. a clear line to the target, ignoring the shooter's own collider but **not** the ship's (arrows hit the hull and rails, and can damage the ship);
  2. the most height above the waterline;
  3. the least distance from where they are.
- The spot is held with `HoldSeat` as now, so the shooter moves with the ship and can't be knocked overboard by a hit.

**3. Fighting while pinned.**
- Add a `Pinned` mode to `CombatDriver`, set by the aboard layer. It turns off walking, spot picking, unblocking steps, strafing, backing off, and dodging (`CanDodge` already refuses while `m_pose.Active`).
- What stays on:
  - target picking
  - facing (rotate the villager on its spot, not the spot itself)
  - `CombatBow`'s draw, aim and release
  - staff casting
  - blocking
  - `CombatMelee`'s swing watch, so the tank blocks a serpent's bite.
- At build: check that a pinned humanoid can attack and block. `Pose` pins with the rigidbody kinematic and gravity off, and the attack animations must still play. Try it in a test before building the rest on it.

**4. Aiming from a rolling deck.**
- **Verified in the game's code:** an arrow does not take on its shooter's speed. `Attack.FireProjectileBurst` gives the projectile only the draw speed plus random spread. So the lead must use the target's **world** velocity, which `CombatBow.AimPoint` already does. The ship's own speed needs no correction.
- **The roll:** the eye point moves between aiming and letting go.
  - `AimPoint` is worked out again each frame while drawing (it is now).
  - A new release check holds the shot while the ship's rigidbody is turning faster than 12°/s around its long axis. It waits at most 1 s, then shoots anyway.
  - The angle allowed for letting go widens by 2° aboard.
- **Water:** a serpent sits half under water, so aim at its centre point plus 0.4 m. Arrows that hit the water are wasted, and the fight log shows if this is needed.

**5. Overboard.**
- Pinned followers aren't knocked off. But a follower can end up in the water when its pose is let go: knocked out, a wave, the leader jumping off.
- **New:** while the leader is on the ship and the follower is in the water within 30 m of it, the aboard layer swims it to the hull. Within 2 m of the hull it climbs back to a free spot, the way a player uses the ladder: release the swim, then `HoldSeat`.
- `WaterExit`, which heads for the nearest dry ground, is only used when the ship is more than 30 m off or gone.

**6. Knocked out aboard.**
- `DownLayer` runs before `AboardLayer`, so a knocked-out follower drops its pose and can slide off.
- **New:** a follower knocked out while aboard stays pinned at its spot, lying down (the down pose at the spot), until it gets up.
- A Reviver aboard helps from its own spot when they are within 3 m. Otherwise the follower gets up on its own timer, as on land.

### What to watch
- **Damaging your own ship:** the clear-line check must count the ship's colliders as blocking. Log any of our arrows that hit the ship (the projectile watch already knows the shooter).
- **Friendly fire on the player at the helm:** the line check already skips a line that passes through the player.
- **Performance:** threat checks only while the ship has followers aboard, at most every 0.5 s.

### UI
- Party card: a small bow icon in gold while a follower is "at battle stations". Its tooltip: "Shooting from the deck".
- No new keys or windows. Stance on the wheel decides as it does on land.
- Hugin: `vlg_shipfight` the first time followers shoot from your ship.

### Config
- `ShipCombat` (on).
- `ShipShootRange` (40 m).

### Files
- **New:** `Move/ShipFight.cs`: battle stations, spot picking, overboard climbing, knocked out aboard.
- **Changed:**
  - `Move/Ships.cs`: AboardLayer calls ShipFight; seats free up again after.
  - `Combat/CombatDriver.cs`: `Pinned`.
  - `Combat/CombatBow.cs`: the roll check, the water aim.
  - `Combat/KnockOut.cs`: down aboard.
  - `UI/CompanionWheel.cs`: the party card icon.

### Test
1. Sail past serpents with an archer, a mage, a tank and a melee follower aboard.
2. Check that:
   - the archer and mage stand and shoot, and the fight log shows hits;
   - the tank stands at the bow and blocks;
   - the melee follower stays seated;
   - nobody shoots the hull.
3. Knock a follower into the water and see it climb back aboard.
4. Then try drakes over the water in the Mountains coast and deathsquitos over Plains water.

---

## 1. More kinds of work camp

### How it works today
- **Placing a camp:** the work camp piece (`WorkCamp`, Expedition.cs) looks at the deposits within `ExpeditionCampRadius` (`Scan`): MineRock, MineRock5, and untouched Destructible deposits.
  - It keeps them as **veins** on its ZDO (`vlg_camp_veins`): prefab, position, tool tier, and ore amounts.
  - The server sends a camp list to every game every 10 s (`CampsText`).
- **Trips:** a miner with a good enough pickaxe (`MinerJob`, ~lines 120–180) finds the camp (`CampFor`), finds a ride (`FindRide`: a ship at a Dock or a cart), crews up, and leaves (`Depart`).
  - It is away for a while (`AwayTick`), then comes back (`Return`). The return takes ore off the veins and removes worked-out deposits from the world.
  - A crypt run brings guards along (`Escorts`, `K_Escort`).

### What changes: a camp holds four kinds of source
Generalise `Vein` into a **source** with a kind. A new field goes first in each row. Old rows have 6 fields and read as Ore, so existing camps load unchanged.

| Kind | Found by `Scan` | Who goes | Tool and tier | What comes back | Renews? |
|---|---|---|---|---|---|
| Ore (as now) | MineRock, MineRock5, deposits | Miner | Pickaxe tier ≥ deposit tier | Ore, as now | No: worked out, then removed |
| Wood | `TreeBase` within the radius (not stumps or logs; not player-planted saplings, via `Plant`) | Woodcutter | Axe tier ≥ `TreeBase.m_minToolTier` | The tree's drops: `m_dropWhenDestroyed` plus its log's drops, the same way ore counts its rock's next stage | No: a tree that has been used up is removed. Saplings planted inside the camp radius count when they grow, so a player can make a camp renew |
| Gathering | `Pickable`s that regrow (`m_respawnTimeMinutes > 0`, as the gatherer's own picker counts them): berries, mushrooms, thistle, cloudberries, Jotun puffs, magecaps, tar from a tar pit | Gatherer | None (same picker rules as at home) | Each pickable's item × amount | **Yes:** each pickable's share refills after its own respawn time, kept as a "ready at" per source |
| Game | Animals the camp sees: `Character` with a `CharacterDrop`, not tamed, not a boss, counted over each time the camp is loaded (most seen at once, per kind) | Hunter | A bow, or a weapon of the biome's tier | Each creature's `CharacterDrop` at its own chances (meat, hides, trophies) | **Yes:** a fixed share per game day per kind, up to the most seen. Plains, Mistlands and Ashlands hunting needs a guard escort, as crypt runs do now |

**Tar pits:**
- A tar pit is the `TarPit` location: Pickable tar plus Growths.
- At build: check the prefab names for picked tar (`Pickable_Tar*`) in the game's data.
- Only the Pickables count. Growths are fought, not gathered: they belong to Game, and only if the hunter can fight them (Plains tier), with an escort.

### Trips for three more jobs
- Move the trip part of `MinerJob` (find camp, find ride, store, tool check, crew, go to boarding, leave) into one helper on `VillagerJob`: `CampTrip(dt, kind, toolScore, toolTier)`.
  - `MinerJob` keeps calling it, with the same results as today.
  - `WoodcutterJob`, `GathererJob` and `HunterJob` call it at the same point in their tick, before their home work.
- `CampFor(v, kind, tier, guards)`: the nearest open camp of the owner with a source of that kind the worker can work.
- `Depart` stores the kind on the villager (`vlg_exp_kind`).
- `Return` takes from sources of that kind only:
  - **Ore:** as now.
  - **Wood:** like ore. The tree is removed from the world when used up (`RemoveDeposit` already removes by prefab and position).
  - **Gathering:** takes what is ready and sets each source's "ready at" one respawn time ahead. Nothing is removed from the world.
  - **Game:** takes up to the day's share. If the hunter's gear is weaker than the biome needs, it brings back half and comes home hurt (health set to 40% on return), and the saga notes it. This is the cost of hunting far from home, through what they carry.
- **Amounts:** the same per-trip base as ore (`ShipOre`/`CartOre`, +5% a level), counted in item units. Wood takes ×2, since logs stack high and weigh little.
- **One trip per kind:** crews and rides are shared. A karve takes whoever is waiting for the same camp, of any kind, so a miner and a woodcutter can sail together.

### Choosing what a camp is for
- Same gesture as chest labels: **use an item on the camp** to keep it to that kind:
  - an ore or metal → ore
  - wood → wood
  - a berry or mushroom → gathering
  - meat or a hide → game
- Use the same item again to clear it. A camp with no label serves every kind it has.
- Stored as `vlg_camp_kinds` (bitmask) on the camp's ZDO.

### UI
- The camp's hover turns into one icon row per kind found:
  - an icon of its main item (e.g. copper ore, fine wood, blueberries, deer hide), plus a count of how much is left, or "ready" / "in 2 d" for kinds that renew;
  - in grey if the camp is kept to other kinds.
  - Tooltip-length text only: "Miners, Woodcutters".
- The job window's work-camp line: "a camp waits (fine wood)" or "no axe good enough for the camp's trees", using the existing `K_NoPick` pattern per kind.
- Hugin: `vlg_campkinds` when a camp first finds a non-ore source.

### Config
- `CampWood`, `CampGathering`, `CampGame` (all on, admin).
- `CampGameShare`: animals per kind per day, default 3.

### Files
- **Changed:**
  - `Settlement/Expedition.cs`: Source in place of Vein, Scan, Return, CampsText, CampFor, Depart, the camp hover, labels.
  - `Jobs/VillagerJob.cs`: `CampTrip`.
  - `Jobs/MinerJob.cs`: the trip moves into `CampTrip`.
  - `Jobs/WoodcutterJob.cs`, `Jobs/GathererJob.cs`, `Jobs/HunterJob.cs`: call `CampTrip`.
  - `UI/JobWindow` (or wherever the job's camp line is): per-kind reasons.
- **New:** `Settlement/CampSources.cs`: the four kinds' scanning, amounts and renewing, so Expedition.cs doesn't grow further.

### What to watch
- **Old saves:** camps keep their veins as Ore (old 6-field rows). The first time a camp is loaded, its scan adds the new kinds.
- **The scan cost** grows with trees and pickables in range. Keep the 40 nearest per kind and time-box the scan (3 ms with a cursor, as `FindSpot` does).
- **Game counted while the camp is loaded:** a hunting camp placed while you're there sees what's there then. Counting the most seen over several visits keeps it fair.
- **Woodcutters clearing a forest the player wanted:** trees go only from inside the camp radius, and the camp's label can keep it to ore.

### Test
1. Place a camp in a Black Forest stand of birch/fine wood and a Plains tar pit. Check the hover icons.
2. Send a woodcutter by cart, and check the logs that come back and that used-up trees are gone.
3. Send a gatherer to the tar pit, and check that it comes back with tar and that the tar shows "in N d" afterwards.
4. Send a hunter to a Plains camp without an escort (it should refuse), then with a guard.
5. Label a mixed camp with copper ore and check that only miners go.
