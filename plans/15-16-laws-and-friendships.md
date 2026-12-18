# Ideas 15 and 16: settlement laws, friendships and rivalries

Build plan, written 2026-12-17 against build 29 (5c48603) on `claude/project-thread-wtk1gt`.

Design rules that apply here:
- No unconditional flat stat boosts. Every effect comes from what villagers do: when they work, where they sit, who they go for, what they eat.
- UI in Valheim's style: icons first, little text, tooltips on hover.
- Works without other mods.

---

## 15. Settlement laws (medium)

### The building
- **New role.** `RoleSign.Role.GreatHall = 12`, opening at Town (`Tiers.RoleTier` → `Town`).
  - Sign description: "The settlement's laws are set from its high seat".
  - It is not a home, a store or a work building, so nobody sleeps or stores things there.
  - It is not added to `Houses.IsHomeRole` or to any job's `WorkRole`.
- **The high seat.** Any chair inside the Great hall works.
  - Its hover adds `[Shift+E] Laws`, using the same prefix patch on `Chair.Interact` / `Chair.GetHoverText` as chest labels use on `Container`.
  - At build: check in the IL that `Chair.Interact` ignores its alt flag, as `Container.Interact` does.
  - Sitting still works as normal; only Shift+E opens the laws.
- **Who may change laws:** the same rule as raising a tier (`Tiers.CanRaise`): the stone's builder, or someone with workers there.
- **Laws only hold while the Great hall stands.** `Laws.Active(stone)` checks `Settlement.SignOf(GreatHall)`.
  - Lose the hall and the laws lapse; the saga notes it once.
  - Rebuild the hall and the same laws come back.

### Storage and sync
- On the settlement stone's ZDO:
  - `vlg_laws`: a bitmask (1 Long days, 2 Rations, 4 Curfew).
  - `vlg_laws_day`: the day each law last changed, packed as text, `"day,day,day"`.
- Changes go through a new stone RPC, `VLG_SetLaws(int mask)`, registered beside `Tiers.RaiseRpc`. The stone's owner writes.
- **Each law can change once per game day.** This stops someone flipping Curfew on at dusk and off at dawn to get the safety for free.
- Saga notes, e.g. "Astrid proclaimed Curfew" and "Long days were lifted".

### The laws window
- A small Valheim-style panel. The three laws are item-slot icons, gold when in force:
  - **Long days:** the `Torch` icon.
  - **Rations:** `Bread`.
  - **Curfew:** `piece_door` or `Lantern`.
- The tooltip gives the trade-off in two lines (gain / cost), plus "Changed today: again tomorrow" when locked.
- Clicking toggles the law; there is no other text on the panel.
- The stone's hover line gets the in-force law icons as `<sprite>` text if UiKit supports it. If not, short names in gold.
- The settlement window's tier tab tooltip adds "Laws: Curfew, Rations".

### Long days
| | |
|---|---|
| Gain | Work ends later: `StopWorkAt + 0.05` for this settlement's workers in `Routine.PhaseOf`. Defaults: dusk 0.70 → 0.75, bed 0.76. The extra output is real hours at work, not a rate change. |
| Cost | (1) The evening nearly disappears, so pastime and Tavern moods rarely happen. (2) Happiness falls 50% faster while it is falling (`Needs.Tick`: `step *= 1.5f` when `target < h`). (3) Each worker who actually worked past the normal dusk gets the mood "long hours", −4 for 1 day, refreshed each day they do. |
| Traits | Hardworking: no "long hours" mood. Lazy: −7 instead of −4. EarlyRiser / NightOwl shift as they already do. |
| Hooks | `Routine.PhaseOf` (needs the settlement's laws, cached per settlement for 30 s the way `Needs.Around` is), `Needs.Tick`, `Mood`. |

### Rations
| | |
|---|---|
| Gain | Stores last longer, because workers eat less: at most 2 food slots instead of 3 (`VillagerFood.MaxSlots`), they eat only when a slot runs out, and the food errand and the cook's table setting take half as much. |
| Cost | (1) Ongoing mood "on rations", −6 while the law is in force, for every worker. (2) The food-variety bonus can't go above +3, since 2 kinds is the most anyone has. (3) Glutton: −10 instead of −6. LightEater: −2. |
| Feasts | Still happen, and lift spirits as usual. A feast under rations is a good trade, which is intended. |
| Hooks | `VillagerFood.TryEat` / `MaxSlots`, `FoodErrand` take counts, `CookJob.FoodToSet`, `Mood`. |

### Curfew
| | |
|---|---|
| Gain | After dusk everyone goes indoors: each worker walks into the House or Guardhouse building that holds their bed, and stays there till bedtime and through the night. A night raid finds nobody outside; workers don't run out to fight. Guards and anyone in your party are exempt: guards keep their shifts. |
| Cost | (1) No Tavern evenings: no pastimes, no Bard performance, no toasts, and no "a good evening" mood. (2) Drink comes only from their own chest. If it's empty they go without, so the drink need may go unmet. (3) The Priest's dusk rite is skipped. (4) Sociable: "cooped up", −4 each curfew evening. Loner: "a quiet night in", +2 (tied to actually staying in). |
| Feasts | Laid in the evening, so they can't happen under curfew. The cook waits until the curfew is lifted. |
| Hooks | `Routine.Evening` (first check: curfew → `Indoors(dt)`, then return), `BardJob.Perform`, `Omens.Evening`, `Feasts.Due`, `Needs.TryDrink` (own chest first; check where it takes meads from now), the night-threat response in the combat layer (non-guards stay in under curfew). |

### Other parts
- **Hugin tips:** `vlg_greathall` when you first come near a Great hall sign; `vlg_laws` the first time you open the laws window.
- **Config:** `Laws` (admin, on).
- **New files:** `Settlement/Laws.cs` (state, RPC, checks, trade-off numbers), `UI/LawsWindow.cs`.

---

## 16. Friendships and rivalries (large)

### Data
- On each villager's ZDO: `vlg_bonds` = `uid~score|uid~score…`.
  - `uid` is the villager's lasting id: the one death records and tombstones carry, so a bond survives death and coming back.
  - Score runs from −100 to 100. At 40 or more they are **friends**; at −40 or less, **rivals**.
  - At most 8 bonds are kept; the one nearest 0 is dropped first.
- Each villager's runner writes its own bonds. A pair event sends `VLG_Bond(uid, delta)` to each of the two, so both sides stay in step on any game.
- `Bonds.cs` (static, like `Mood`) holds: `Of(v)`, `Score(a, b)`, `IsFriend`, `IsRival`, `Friends(v)`, `Rivals(v)`, `Add(a, b, delta, why)`.

### How bonds grow
Each event moves the pair's score. The pair's **fit** (below) decides whether it moves up or down.

| Event | Δ | Limit |
|---|---|---|
| Working side by side: both at work within 10 m for 2 minutes (sampled on the 10 s needs tick) | +1 | 3 a day per pair |
| Sparring together (Pastimes) | +4 | per evening |
| Toasting or telling stories at the same fire | +2 | per evening |
| A talk (Chatter, an exchange about saga news) | +1 | per talk |
| Eating at the same feast | +2 | per feast |
| Fighting side by side: both in combat within 15 m, and both still up when it ends | +3 | per fight |
| Sharing a House | +1 | per day |
| A day with no contact | 1 toward 0 | daily |

**Fit** is a number per pair from their traits:
- Clashing pairs:
  - Grumpy with Grumpy, or Grumpy with Cheerful
  - Lazy with Hardworking
  - Greedy with Thrifty
  - Loner with Sociable
  - Confident with Confident
  - HeavyDrinker with Teetotal
  - NightOwl with EarlyRiser
- Matching pairs: Sociable with Sociable, Cheerful with Cheerful, Mentor with Curious, Patient with anyone.
- Plus a small fixed share from a hash of both ids, so about 1 pair in 10 clashes with no trait reason.
- **How fit is used:** when a pair's fit is negative, each event has a chance (|fit| × 15%) to count as a negative event instead. Clashing pairs drift into rivalry slowly and unevenly, not on a fixed timer.

**How traits scale gains:**
- Sociable: ×1.5.
- Loner: ×0.5, and never more than one friend.
- Grumpy: negative events ×1.5.
- Cheerful: negative events ×0.5.

### What friends do (behaviour only)
- **Shifts.**
  - A newly hired guard starts on the shift of their closest guard friend, instead of All day.
  - A shift you set is never changed.
  - Breaks (`Needs.OnBreak`): when a friend within 20 m starts a break, a worker due for one in the next 60 s takes it now, and they stand together.
- **Seats.**
  - `Routine.TavernSpot`: a free chair nearest a friend's chair comes first.
  - Pastimes: spar partners pair up as friends first; toasts go to a friend's fire.
- **Fights.**
  - A new pick step in `CombatDriver`, just before the Protective step: whatever hit a friend in the last 8 s, within range, is the target ("helping a friend").
  - This needs the hit record in `Traits` (`s_hitVillager`) to also keep *who* was hit (their uid). The record is extended; Protective keeps working as it does now.
  - No damage change. Protective's existing 15% stays as it is, and stays behaviour-tied.
- **Mood.** "An evening with a friend", +3 for 1 day, when the worker spent the evening at the same fire, Tavern or spar as a friend.
- **Loss.**
  - A friend falls: the saga notes "Halvard fell; Sigrid lost a friend", and Sigrid gets "grieving", −12 for 2 days (on top of the −10 everyone gets).
  - When they come back: "reunited", +6.
  - A friend leaves the settlement (`Leaving`): −8 for 2 days.
- **Holding on.** An unhappy worker with a friend in the settlement waits one extra day before leaving after the warning. That is a reason to stay, tied to the friendship.

### What rivals do
- **The Tavern.**
  - Rivals sit as far apart as the chairs allow.
  - If both are at the Tavern on the same evening, there's a 30% chance they argue: both stand, face each other, and swap lines via `Speech` (a new list in `Chatter`; topics come from their clashing traits). They play the `point` / `nonono` emotes.
  - Both get "an argument", −3 for 1 day.
  - The first argument goes in the saga ("Bjorn and Ulf had words at the Tavern"); later ones don't.
- **Beds.**
  - `Houses` bed picking skips a bed in a House building where a rival already sleeps.
  - If two become rivals while already sharing a House, the less happy one moves to a free bed elsewhere at the next bedtime, if there is one.
  - The saga notes the move.
- **Spar.** They won't be paired to spar.
- **Fights.** Rivals still fight side by side. Their bond can improve from fighting together, so a rivalry can end.

### UI
- **Villager panel.**
  - A small row of up to 4 portrait-less chips: a game icon plus the name.
  - Friends get a gold `Emote toast` icon; rivals a red crossed-axes icon from `VillagerIcons`.
  - Each tooltip says why, e.g. "Friends: worked and sparred together" or "Rivals: Grumpy and Cheerful".
- **Villager hover:** nothing new; it stays short.
- **Settlement window, People tab:** each name gets a small friend/rival marker; hovering lists the bonds.
- **Saga:** firsts only: "Sigrid and Halvard became friends", "Bjorn and Ulf fell out".
- **Hugin:** `vlg_friends` the first time any two of your workers become friends.

### Config
- `Friendships` (admin, on).
- `RivalArguments` (admin, on).

### New and changed files
- **New:** `Bonds.cs` (data, events, fit, scaling); `Brain/Quarrel.cs` (the Tavern argument).
- **Changed:**
  - `UI/Chatter.cs`: talk events, argument lines.
  - `Brain/Pastimes.cs`: pairing, fires, events.
  - `Brain/Routine.cs`: seats.
  - `Settlement/Houses.cs`: rival beds.
  - `Traits.cs`: the hit record keeps the victim.
  - `Combat/CombatDriver.cs`: "helping a friend".
  - `Needs.cs`: breaks together, the work-side-by-side sample.
  - `Villager.cs`: fell → grieving; the RPC.
  - `Villager.Leave.cs`: the extra day.
  - `Settlement/Feasts.cs`: feast event.
  - `UI/VillagerPanel.cs`, `UI/SettlementPanel.cs`: the chips and markers.

### Performance
- Pair sampling runs on the existing 10 s needs tick, against workers of the same settlement only (fewer than 30).
- Bonds are parsed once and cached per villager until its ZDO data revision changes.

---

## Order of work
1. Laws: role, seat, window, storage (`Laws.cs`, `LawsWindow.cs`), then Long days, Rations, Curfew.
2. Bonds: data and RPC, events, fit.
3. Friend behaviour: seats, spar pairing, breaks, fights.
4. Rivals: Tavern argument, beds.
5. Loss: grieving, reunited, leaving.
6. UI chips, saga lines, Hugin.
7. Build, ValueTuple check, back up, install, commit.

## What to check in game
- **Laws:**
  - A Great hall sign opens only at Town.
  - Shift+E on a chair inside it opens the laws.
  - A law can't be changed twice in a day.
  - Under Long days, workers stay at work past the old dusk.
  - Under Rations, they keep two food slots.
  - Under Curfew, workers walk home at dusk and guards keep patrolling.
- **Bonds:**
  - With logging on (`VLog`), bond changes show with their reason.
  - Two Sociable sparrers become friends within a few evenings.
  - A Grumpy and Cheerful pair drifts negative.
- **Fights:** a friend switches to whatever hit their friend (in the fight log as "helping a friend").
- **Rivals:** they argue at the Tavern and don't end up in the same House.

## Open choices (defaults chosen, easy to change)
- **Long days length:** +0.05 of a day (about 90 s of a 30-minute day).
- **Rations:** 2 food slots.
- **Curfew exemptions:** guards and your party.
- **Friend/rival thresholds:** ±40.
- **Arguments stay words only:** rivals never come to blows.
