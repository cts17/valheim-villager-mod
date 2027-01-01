# The settlement tech tree (1.8.0, test version)

Each settlement chooses what it can do. It earns points, then spends them on buildings, jobs and features, in a web that runs from the House on the left to Town on the right. Off by default: `SettlementTree`.

- `tree.json` holds all 44 choices. The game's copy is `Villagers/src/Settlement/Rules/TreeChoices.cs`.
- `window-whole.jpg`, `window-picked.jpg` and `window-zoomed.jpg` are the drawings it was built from. They show the older names: Storehouse, Brewery, Steward.

**State:** built against Valheim, its rules tested, not played yet.

| Part | Where |
|---|---|
| The sums | `Settlement/Rules/TreeRules.cs`, tested in `Tests/RulesTests/TreeRulesTests.cs` |
| Saving, choosing, what it opens | `Settlement/Tree.cs` |
| The tab | `UI/SettlementPanel.Tree.cs`, its web in `UI/TreeWeb.cs` |

## What changed from the first design

- **Renown in place of reputation.** A tier is 100 renown wide, so a Camp gets its points at 50 and 100. A Town gets one for every 5 renown past its own 600, since renown comes slowly there.
- **Storage site** is the Storehouse's new name.
- **Apothecary**, a building from Outpost on, stands where the Brewery did. It needs the Gatherer. **Brewer** is now a job from Homestead on: it needs the Farm, with the Apothecary or the Tavern.
- **Great Hall**, a building with its Bailiff, stands where the Steward did. It needs the Tavern or the Market.
- **Beekeeping** needs the Apothecary. **Bard** needs the Brewer. **Feasts** need the Herder or the Brewer.
- **Left out:** Builders, as villagers can't build blueprints in this version, and the six choices that were marked for later.

## The rules

**Prices.** A building costs 3, a job 2, a feature 1. Two exceptions: the House is free and every settlement has it from the start, and Work camps cost 2.

**A building brings its worker.** Farm opens the Farm sign and the Farmer. Blacksmith opens the building, the Blacksmith and the Stoker. A job with two kinds of building can use either.

**When a choice is open.** All three must hold:
1. The settlement has reached the choice's tier.
2. Everything in `needsAll` is unlocked.
3. If `needsOneOf` isn't empty, at least one of those is unlocked.

A new settlement can only choose between Gatherer, Hunter and Woodcutter. Everything else grows out of those.

**Points.** They go by the highest renown the settlement ever had, so losing renown never takes a point back. These are for the usual `RenownMarks`:

| Tier | On arrival, all in all | Along the way | At its end |
|---|---|---|---|
| Camp | 4 | +1 at 50, +1 at 100 renown | 6 |
| Outpost | 11 | +1 for each 20 renown | 16 |
| Homestead | 21 | the same | 26 |
| Hamlet | 31 | the same | 36 |
| Settlement | 41 | the same | 46 |
| Village | 51 | the same | 56 |
| Town | 61 | +1 for each 5 renown past 600 | no end |

A tier's points run out at its end. Saving up renown without raising the tier gives no more of them.

The whole tree costs 75, so a settlement can own all of it 70 renown after reaching Town.

**Undo.** A choice can be taken back until the next morning, if nothing unlocked needs it, no sign of its building hangs, and nobody has its job. After that it stays.

**Who may choose.** Whoever may raise the tier (`Tiers.CanRaise`). Friends share the settlement's points.

**Each settlement has its own tree.**

**Needs follow the tree.** People only miss what the settlement could give them: a drink once it has a Brewer, guards once it has the Barracks, music once it has the Bard, a priest once it has the Religious site. The unhappiness about no night watch starts with the Barracks. Food, clothes, a bed, a chest and pay stay as they are (`Needs.From`).

**What stays with the tier:** the worker limit, the range, and evenings (from Outpost).

### Settlements you already have

- A stone with no saved tree that was there before gets every choice whose `opensTodayAt` is its tier or lower, for free. Nobody loses a job and nothing closes.
- `base` is then that tier's points at its end (6, 16, 26, 36, 46, 56, and for Town the points it has right then). Its own points start with the next tier, or in a Town with the next 5 renown.
- A stone placed while the tree is on starts new: the House, 4 points, base 0. Tell the two apart when the stone is placed, not by whether villagers are around, because those may not be loaded yet.
- If the tree was off while the tier rose, treat that tier the same way the next time it's on. Renown does this too.

### The setting

`SettlementTree`, off by default, in the settlement group beside `SettlementRenown`, set by the server like it. Turning it on counts as renown being on as well. Off, everything opens by tier as today, and what the stone saved is kept.

## Where it's asked

`Tree.Has(settlement, id)` is true while the tree is off. `Tiers.JobOpen`, `RoleOpen` and `TraderCap` take the settlement and answer by its tree, or by its tier with the tree off. `Tiers.Opens(settlement, id, tier)` does the same for a feature that used to open with a tier.

Refusals say where to go, as short as today's "Opens at Village": **"On the Tree"** beside a greyed row, and clicking that row opens the Tree with the choice picked. In a message: "Great Hall: unlock it on the Tree".

**Work camps without a Dock.** Work camps come from the Storage site, so its sign gets the Camps tab and can send a cart. Ships still need the Dock.

## Saving

On the stone, like `vlg_tier` and `vlg_renown`, and written only by the game that owns the stone:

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

Discs and rings are drawn in the same mesh as the bands: a large ring picture shrunk to a small circle looks jagged. A link between two of yours is `KitLook.Title`. For the picked choice, links to what it needs are `KitLook.Needs` and links to what it leads to `KitLook.Ink`.

**Names.** Buildings and jobs always show theirs, 12 to 13 points with the kit's outline, on the lower edge of the circle. Features show theirs once you're zoomed in past about 0.7, at `labelSide`. At any size the mouseover has the name, kind and price: "Apothecary, building, 3 points".

**Moving.** The wheel zooms around the mouse, from the whole web to about 1.3. Dragging moves it, never past its edges. Opening the Tree from a refusal centres that choice. The view stays while the window is open.

Three traps:
- `PanelMover` moves the whole window when it's dragged. The web's own viewport has to take the drag (`IBeginDragHandler`, `IDragHandler`, `IEndDragHandler`) and the wheel (`IScrollHandler`).
- Use `UiKit.Click` and `UiKit.OnHover` on the circles. The `EventTrigger` the Map tab uses would swallow the wheel and the drag.
- Ignore a click that ends a drag.

### The right side, nothing picked

Head with the stone, "Tech tree" and "4 points to spend". Facts: Unlocked 14/44, Points spent, Next point at renown 380/400, At Settlement +5. Then a legend like the Map's: Yours, Can unlock, Closed. Then "Click one to see what it does". The rest goes behind the ?: "Each settlement has its own tree. Points come with each tier, and along the way as its renown grows. Anyone who may raise the tier can spend them."

### The right side, one picked

Head with its icon, its name, and "Building, 3 points". Its `text`. Then, with `Cap`s:
- **Needs**: a `Done` line for the tier, then one for each of `needsAll`.
- **One of**, or **And one of** under other needs: a tick for each you have, the others in `KitLook.Soft` with no cross, because you don't need them all.
- **Leads to**: the names, in `KitLook.Soft`. Clicking one picks it, if that's easy.

At the foot one Big button, **Unlock**, greyed unless it can be unlocked now, with a note under it: "1 of 4 points left after", "2 points short", "Opens at Village" or "Needs the Farm". After unlocking, the button reads **Undo** until morning. Later there's no button.

### Elsewhere

- The Tier page's pane for a tier says what it brings as "+5 points" in place of its jobs and buildings.
- When a point comes in, the same line at the top left that tells of renown says "1 point for the Tree".
- Hugin, once, when a new settlement's stone is first opened: "Choose what your first people will do. Open the stone's *Tree*: a *Gatherer*, a *Hunter* or a *Woodcutter*. You have points for two." The new stone's own hint becomes "Hang a sign and choose House. Put a bed in it."

Short labels, sentence case, details in the mouseover, as everywhere in the window.

## Open

With the tree or renown on, a Hamlet asks for 7 villagers at work. While bosses raise the tiers it still asks for 10, though a Homestead only has work for 9 (`Tiers.Checklist`).

## What to try in the game

The setting is `SettlementTree`, in the same part of the settings as the tiers.

1. **Off.** Everything opens by tier as before, with no Tree tab.
2. **On, in your world.** An existing settlement still has every job and building it had. The Tree shows them as yours, with no points to spend.
3. **A new stone.** House is yours, 4 points, three bright circles. Hugin tells you about it once.
4. **Spend.** Unlock the Woodcutter. The Storage site turns bright. A villager can take the job at once.
5. **Refused.** Pick Great Hall on a building sign. It says "On the Tree" and opens it there.
6. **Undo.** Take one back the same day. Try again the next morning.
7. **The web.** Zoom with the wheel, drag it, click circles at both sizes. The window itself must not move.
8. **Needs.** In a settlement without a Brewer nobody misses a drink.
9. **A cart without a Dock.** Unlock Work camps in an inland settlement, then send a cart from the Storage site's sign.
10. **Points.** `vlg_renown 120` in an Outpost gives a point, if the settlement was founded with the tree on.
11. **Two players.** Both press Unlock with points for one. Only one goes through, and both see it.
12. **Restart.** Save, quit, then come back. All of it is still there.
