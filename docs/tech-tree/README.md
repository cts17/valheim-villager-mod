# The settlement tech tree: what to build

Each settlement chooses what it can do. It earns points and spends them on buildings, jobs and features, in a web that runs from the House on the left to Town on the right.

- `tree.json` holds all 50 choices: name, text, tier, price, needs, which jobs and building roles each opens, a suggested icon, and where its circle stands. Use it as the source. Nothing in it has to be worked out again.
- `window-whole.jpg`, `window-picked.jpg` and `window-zoomed.jpg` show how it should look in the settlement's window. They're drawn over this repo's own screenshots, so they're a guide and not the game. The blurred icons and the font of the headings on the right come from that. Use the real ones.
- `DESKTOP-PROMPT.md` is the order to work in.

**State:** the design is finished and its numbers are checked by a program. None of the tree is code yet. The reputation it rests on (`docs/reputation.md`) is code, with its rules tested, but it hasn't been built against Valheim or played.

Paths and line-level facts below are from this branch (1.6.3 with reputation). Where your local version differs, your local version is right.

## The rules

**Prices.** A building costs 3, a job 2, a feature 1. Two exceptions: the House is free and every settlement has it from the start, and Work camps cost 2.

**A building brings its worker.** Farm opens the Farm sign and the Farmer. Blacksmith opens the Blacksmith's house, the Smelter, the Blacksmith and the Stoker. The Steward includes the Healer.

**When a choice is open.** All three must hold:
1. The settlement has reached the choice's tier.
2. Everything in `needsAll` is unlocked.
3. If `needsOneOf` isn't empty, at least one of those is unlocked.

A new settlement can only choose between Gatherer, Hunter and Woodcutter. Everything else grows out of those.

**Points.** `Reputation.MarkOf(tier)` is the usual reputation for a tier (20, 60, 120, 200, 300, 420), never the raised price for a boss that's still alive. `best` is the highest reputation the settlement ever had (`vlg_rep_best`), so losing reputation never takes a point back.

| Tier | On arrival, all in all | Along the way | At its end |
|---|---|---|---|
| Camp | 4 | +1 at 10, +1 at 20 reputation | 6 |
| Outpost | 11 | +1 at each fifth of the way to the next mark | 16 |
| Homestead | 21 | the same | 26 |
| Hamlet | 31 | the same | 36 |
| Settlement | 41 | the same | 46 |
| Village | 51 | the same | 56 |
| Town | 61 | +1 for every 20 reputation past 420 | no end |

```
points(tier, best):
  Camp:  4 + (best >= 10 ? 1 : 0) + (best >= 20 ? 1 : 0)      // halves of the way to Outpost's mark
  Town:  61 + (best - mark[6]) / 20
  else:  1 + 10 * tier + clamp((best - mark[tier]) * 5 / (mark[tier+1] - mark[tier]), 0, 5)
left = points(tier, best) - base - what its choices cost      // base: see "Settlements you already have"
```

A tier's points run out at its end. Saving up reputation for a boss that's still alive gives no more of them.

Without the six later choices the whole tree costs 73, so a settlement can own all of it about 240 reputation after reaching Town.

**Undo.** A choice can be taken back until the next morning, if nothing unlocked needs it, no sign of its building hangs and nobody has its job. After that it stays.

**Who may choose.** Whoever may raise the tier (`Tiers.CanRaise`). Friends share the settlement's points.

**Each settlement has its own tree.**

**Needs follow the tree.** People only miss what the settlement could give them: a drink once it has the Brewery, guards once it has the Barracks, music once it has the Bard, a priest once it has the Religious site. The unhappiness about no night watch starts with the Barracks. Food, clothes, a bed, a chest and pay stay as they are (`Needs.From`).

**What stays with the tier:** the worker limit, the range, and evenings (from Outpost).

### Settlements you already have

- A stone with no saved tree that was there before gets every choice whose `opensTodayAt` is its tier or lower, for free, and Builders if your version has blueprints. Nobody loses a job and nothing closes.
- `base` is then that tier's points at its end (6, 16, 26, 36, 46, 56, and for Town the points it has right then). Its own points start with the next tier, or in a Town with the next 20 reputation.
- A stone placed while the tree is on starts new: the House, 4 points, base 0. Tell the two apart when the stone is placed, not by whether villagers are around, because those may not be loaded yet.
- If the tree was off while the tier rose, treat that tier the same way the next time it's on. Reputation does this too (`ReputationRules.Settle`, `vlg_rep_tier`).

### The setting

`SettlementTree`, off by default, in the settlement group beside `SettlementReputation`, set by the server like it. Turning it on counts as reputation being on as well. Off, everything opens by tier as today, and what the stone saved is kept.

## Where things are gated today

Put one check in one place and have all of these ask it, for example `Tree.Has(SettlementBanner, string id)`, which answers by tier while the tree is off.

| Choice | Where the mod decides it today |
|---|---|
| all jobs | `Tiers.JobTier`, `JobOpen`, `Blocked`, `Villager.JobClosed`, `Villager.Shifts.cs`, `Newcomers.cs` (`Starters`), `Party.cs`, `NightWatch.cs`, `BardJob`, `StewardJob` |
| all buildings | `Tiers.RoleTier`, `RoleOpen`, `RoleSign.SetRole`, `BuildingWindow.KindBody`, `SettlementPanel.Buildings.cs` |
| jobs of someone who isn't at work in a settlement | `YourTiers`: the server answers with your best tier. With the tree on it has to answer with what your settlements unlocked together |
| `trader2` to `trader5` | `Tiers.TraderCap`, `Tiers.Blocked`, `Villager.NoTraderRoom`: 1 with the Market, 1 more for each |
| `quests` | `QuestBoard` (placing stays free, offering quests needs it) |
| `forestry` | planting in `AreaMarker.Kind.Forest` (`WoodcutterJob`) |
| `bees` | `Hives.HandleHives`, for Gatherers and Herders |
| `compost` | `Composting.cs` (`TendBin`, `SpreadCompost`), `CompostBin` |
| `newcomers` | `Newcomers.cs`, the Outpost check |
| `builders` | only if blueprints are in your version: villagers building a blueprint. What a player builds stays free |
| `camps` | the Homestead checks in `BuildingWindow.Camps.cs`, `Expedition.cs`, `CampTrips.cs`, `SettlementPanel.Trips.cs` |
| `mines` | `Expedition.KindOre`, the crypt's iron too, in `MinerJob` and the trip form |
| `boats` | `Expedition.KindFish` and `CargoRun.Lets(CargoRun.Fishing)` |
| `goods` | `CargoRun` with `Goods`, in `BuildingWindow.Ships.cs` |
| `voyages` | `CargoRun.Lets(CargoRun.Trade)`, `BuildingWindow.Voyages.cs` |
| `lodges` | `Expedition.Grow` and `Grown`: without it a camp doesn't grow. A camp that has grown stays so |
| `shafts` | the shaft in `Expedition.cs` (`VillagerConfig.CampShaft`) |
| `wilds` | `CampRules.Missing`: a trip that needs guards needs this |
| `armoury` | `Armory.cs` (better gear from stock, taking old pieces apart) |
| `patrols` | `RouteWindow.cs`, `Patrol.StartOrCancel`, the Route button in `BuildingWindow.cs`. Without it guards still patrol their own way |
| `trophies` | `Trophies.Tick` |
| `yard` | `TrainingYard.cs`, the Hamlet checks |
| `feasts` | `Feasts.Due` |
| `hallowed` | the grades and the dedicated trophy in `PriestJob.cs` |

Refusals say where to go, as short as today's "Opens at Village": **"On the Tree"** beside a greyed row, and clicking that row opens the Tree with the choice picked. In a message: "Brewery: unlock it on the Tree".

**Work camps without a Dock.** Today every trip is sent from a Dock's sign, by cart too. Here Work camps come from the Storehouse, so an inland settlement must be able to send a cart. Give the Storehouse's sign the same Camps tab. Ships still need the Dock.

## Saving

On the stone, like `vlg_tier` and `vlg_rep`, and written only by the game that owns the stone:

| Key | What |
|---|---|
| `vlg_tree` | the unlocked ids, separated by commas |
| `vlg_tree_base` | `base` from above |
| `vlg_tree_new` | what can still be undone, as `id:day` |
| `vlg_tree_tier` | the tier when the tree last looked |

Everyone else asks by RPC, registered in `SettlementBanner` beside `Tiers.RaiseRpc`. The owner checks everything again (tier, needs, points, who asks), so two players who press at once can't spend the same point. Ids a version doesn't know are kept as they are. Parse the text once for each value, because jobs ask often.

## The window

A seventh tab in the settlement's window, **Tree**, after Map, shown only while the setting is on. The points you can spend are the yellow number on it, as on Requests. It's an ordinary page of the kit: no left column, the web in the middle, the picked choice at the right.

### The middle

One `Own` part, as the Map tab uses, about 703 by 505. Make its height fit the column, so the column itself never gets a scroll bar.

- **Place.** `x` and `y` in `tree.json` are web units with the House at 0, 0. Multiply x by 1.14 so the web fills the width. Shown whole, one unit is about 0.46 pixel. Circles stay round.
- **Sizes**, in units: buildings 56, jobs and Work camps 41, features 15. Size shows the milestones. Keep that.
- **The strands.** Each tier is a band between `from` and `to`, bent by the formula in `tree.json`. Twelve threads run from the House to the far edge, at v from -1 to 1, and between two threads the band's edge sags a little toward the House, by h/16 and at most 20 units. Tiers you've reached are lit brown wood with an orange edge, the others dark.
- **Links** run from each need to its choice, straight in d and v, so they bend with the web. Draw a link for every need of a building, job or Work camps. A feature shows one link, `linkFrom`, until it's picked.
- **Tier names** in a thin dark strip on top that stays while you drag. Reached ones orange, others `KitLook.Off`.

Use one `MaskableGraphic` for bands, threads and links together, drawn in `OnPopulateMesh`. Separate Images, as the Map's route has them, would be several hundred. Give lines a soft edge of one pixel that fades out, or they look jagged. Rebuild the mesh only when something changes, not every frame.

**States**, in the kit's own colours:

| | Disc | Ring | Icon |
|---|---|---|---|
| Yours | `KitLook.Picked`, solid | pale orange | full |
| Can unlock | nearly black | bright, `KitLook.Ink` | full |
| Closed | nearly black | dim brown | dimmed, as `Cell.Dim` |
| Picked | as above | a second ring in `KitLook.Needs` | |

Discs and rings come from `UiKit.Ring`. A link between two of yours is `KitLook.Title`. For the picked choice, links to what it needs are `KitLook.Needs` and links to what it leads to `KitLook.Ink`.

**Names.** Buildings and jobs always show theirs, 12 to 13 points with the kit's outline, on the lower edge of the circle. Features show theirs once you're zoomed in past about 0.7, at `labelSide`. At any size the mouseover has the name, kind and price: "Brewery, building, 3 points".

**Moving.** The wheel zooms around the mouse, from the whole web to about 1.3. Dragging moves it, never past its edges. Opening the Tree from a refusal centres that choice. The view stays while the window is open.

Three traps:
- `PanelMover` moves the whole window when it's dragged. The web's own viewport has to take the drag (`IBeginDragHandler`, `IDragHandler`, `IEndDragHandler`) and the wheel (`IScrollHandler`).
- Use `UiKit.Click` and `UiKit.OnHover` on the circles. The `EventTrigger` the Map tab uses would swallow the wheel and the drag.
- Ignore a click that ends a drag.

### The right side, nothing picked

Head with the stone, "Tech tree" and "4 points to spend". Facts: Unlocked 14/44, Points spent, Next point at reputation 190/200, At Settlement +5. Then a legend like the Map's: Yours, Can unlock, Closed. Then "Click one to see what it does". The rest goes behind the ?: "Each settlement has its own tree. Points come with each tier, and along the way as its reputation grows. Anyone who may raise the tier can spend them."

### The right side, one picked

Head with its icon, its name, and "Building, 3 points". Its `text`. Then, with `Cap`s:
- **Needs**: a `Done` line for the tier, then one for each of `needsAll`.
- **One of**, or **And one of** under other needs: a tick for each you have, the others in `KitLook.Soft` with no cross, because you don't need them all.
- **Leads to**: the names, in `KitLook.Soft`. Clicking one picks it, if that's easy.

At the foot one Big button, **Unlock**, greyed unless it can be unlocked now, with a note under it: "1 of 4 points left after", "2 points short", "Opens at Village" or "Needs the Farm". After unlocking, the button reads **Undo** until morning. Later there's no button.

### Elsewhere

- The Tier page's pane for a tier says what it brings as "+5 points" in place of its jobs and buildings.
- When a point comes in, the same line at the top left that tells of reputation says "1 point for the Tree".
- Hugin, once, when a new settlement's stone is first opened: "Choose what your first people will do. Open the stone's *Tree*: a *Gatherer*, a *Hunter* or a *Woodcutter*. You have points for two." The new stone's own hint becomes "Hang a sign and choose House. Put a bed in it."

Short labels, sentence case, details in the mouseover, as everywhere in the window.

## Leave for later

The six choices marked `"build": "later"` don't exist in the mod yet: Taming, Supply routes, War horn, Great hall, Bailiff, Apprentices. Don't show them. Nothing that exists needs one of them.

## Decided, and open

Decided by the mod's author: the House free, the three first choices, the prices, Work camps at 2, the web from left to right, and that it matches the mod's own windows. Also decided: Cook from Gatherer or Hunter, Storehouse from Woodcutter, Farm from Gatherer, Tannery from Hunter, Brewery from Farm, Bard from Brewery, Blacksmith from Miner, Dock from Fisher, Market from Dock, Tannery or Blacksmith, Herder from Farm or Hunter.

Designer's picks, fine to question: every other need, the points, undo, a settlement can own everything in time, bosses give no points of their own.

**Open, ask before changing it:** a Homestead has work for 9 (`TierWorkerCaps`), but raising it to Hamlet asks for 10 (`ReputationRules.WorkersFor`, `Tiers.Checklist`). It's so in 1.6.2 too. The tenth has to stand idle. The suggestion is to ask for 9.

## Tests

Put the sums in a `Rules` folder with no Unity in them (`TreeRules.cs`), so `Tests/RulesTests` picks them up:

1. Every need is a known id, of the same tier or earlier. No choice needs itself through others.
2. With only the House, exactly Gatherer, Hunter and Woodcutter are open.
3. `points`: Camp at 0, 10, 20 reputation gives 4, 5, 6. Outpost at 20, 28, 60 gives 11, 12, 16. Hamlet at 190 gives 35. Town at 420, 440 gives 61, 62. Reputation far past the next mark gives no more than the tier's end.
4. `perTier` of the examples in `tree.json` can be bought in that order and never costs more than `pointsAtItsEnd`. The war and the trading settlement contain later choices, so run those two with all 50.
5. Choices bought at random in 2,000 runs, with and without the later ones: every one can still be reached in the end.
6. Unlocking is refused without the tier, a need or the points, and when it's owned already.
7. Undo: the same day yes, next morning no, not while something unlocked needs it.
8. Each old tier's settlement gets exactly what opened by then, with nothing left to spend, and its first 5 points at the next tier.
9. Saved and read back, unknown ids kept.

## What to try in the game

1. **Off.** Everything opens by tier as before, and there's no Tree tab.
2. **On, in your world.** An existing settlement still has every job and building it had. The Tree shows them as yours, with no points to spend.
3. **A new stone.** House is yours, 4 points, three bright circles.
4. **Spend.** Unlock the Woodcutter. The Storehouse turns bright. A villager can take the job at once.
5. **Refused.** Pick Brewery on a building sign. It says "On the Tree" and opens it there.
6. **Undo.** Take one back the same day. Try again the next morning.
7. **The web.** Zoom with the wheel, drag it, click circles at both sizes. The window itself must not move.
8. **Needs.** In a settlement without a Brewery nobody misses a drink.
9. **A cart without a Dock.** Unlock Work camps in an inland settlement and send a cart from the Storehouse's sign.
10. **Points.** `vlg_reputation 28` in an Outpost gives a point.
11. **Two players.** Both press Unlock with points for one. Only one goes through, and both see it.
12. **Restart.** Save, quit and come back. All of it is still there.
