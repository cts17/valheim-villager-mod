# Changelog

## 2.2.0

Not played yet, and not yet built against the real game. It holds 2.0.1 and 2.1.0. Everyone in a game needs this version, the server too.

- **Fields and pastures the village lays out itself,** outside the wall: on the flattest open ground near by, never on or close to what players built. They grow with the people and with the farm's level. Fences and crops follow the slope. The boars are only to look at.
- **Gates in the farm file:** a fence gate in its outer edge is where a field or a pasture begins. A young crop beside it makes it a field.
- **A new kind of village, `steading`,** laid out for the finished buildings: four houses, tavern, farm, church, dock, smithy and guardhouse, each with two levels and two or more looks. New worlds get this one. `meadows` stays for the villages there are.
- **Places outside the wall:** the farm, the church, the smithy, the guardhouse and the barn each find their own flat ground, and the dock finds a shore. No shore near: no dock, and nobody asks for it.
- **How deep a building sits is in its file** (`#Sink:`); `npcv_save` writes it.
- New: `npcv_land`, and `npcv_land again` to look for new ground. For village files: `outside` and `shore` plots, `fields`, `pasture` and `own`.
- Changed: big buildings no longer get one wide ring of dirt; the ground is made bare only where they stand.

## 2.1.0

Not played yet either. It has the fixes of 2.0.1 too. Everyone in a game needs this version, the server too.

- **Three levels for every building.** A village that lacks nothing makes its buildings better, one at a time: to level 2 from Safe on, to level 3 from Thriving on. They take the old one down and put the better one up in the same place. It never holds up a stage or a building the village needs. While a plot for a needed building is blocked, they may make another one better.
- **Just name the files** `house_1`, `house_2`, `house_3`. Missing levels are skipped. `house_2_stone` is another look for level 2.
- Huts and the storehouse get better too, in old villages as well. Every building that stands already counts as level 1.
- New commands: `npcv_upgrade <building> [level]` and `npcv_levels`. `npcv_status` shows each building's level. `npcv_skip` does upgrades too, once the village is at its last stage.
- `npcv_rebuild` puts your own file in place of a stand-in that isn't used any more.
- A chest with things in it, in a building that's taken down, stays and is cleared away once it's empty.
- Taking down a big building is spread out: 300 pieces at a time.
- `growing`, the small test village, has three plain cabins to see it with.
- For village files: `level` in a stage and in a building, `file ... level 2`, and `size` in a `build` line.

## 2.0.1

Fixes from a review. Not played yet either. Everyone in a game needs this version, the server too.

- Fixed: it didn't compile against the current game (`Hoverable.GetHoverOffset`).
- Fixed: a village went on to its next stage without a building when players had built on every plot for it. Now it waits. The village's window says why.
- Fixed: news of a death or of someone joining, just after another game took the village over, could undo deliveries made moments before. That news now waits three seconds. Admin commands say to try again.
- Fixed: creatures of an errand that was over stayed around the village.
- **One supply route for each player with each village.** Take the crate down to agree on a new one.
- A village's own pieces can't be taken down with the hammer, whatever `NoBuildingInside` says. One that breaks leaves no materials.
- `npcv_place` refuses a place where it would level the ground under something players built.

## 2.0.0

NPC Villages is numbered 2.x from here on, to keep it apart from Villagers 1.x. This is the version first handed out as 0.6.0; nothing else changed. Not played yet either.

- **Villages build one by one.** A village looks for what it lacks most (beds, food, a kitchen, safety), asks for the goods of the one building that helps, and puts it on a free plot. Each building is earned by itself. The next stage begins once nothing it wants is missing.
- **Each building is made once** and can stand on any plot it fits. More files for one building take turns.
- **A house whenever it's crowded,** also after the last stage. The refugees no longer bring a house of their own: they need beds, so the village asks for one.
- **Building sites:** a building goes up from the ground in a third of a day to a day, with corner poles and a pile of wood and stone. Two villagers work at it by day.
- **Plots you mark in the game:** `npcv_plot`, and `npcv_plots` to see them. Also new: `npcv_build`, and `npcv_skip stage`. `npcv_skip` now goes one building at a time.
- **Less work for the game:** its rain and support checks are skipped for village buildings (not with `BuildingsCanBreak` on). `npcv_speed` shows the difference.
- **One building limit for all villages:** `PiecesPerFrame` (8) was for each village; now they share it.
- **Reputation:** the goods for a building count as one thing, so it's 5 for a building, not 5 for its wood and 5 for its stone.
- Villages from 0.5.0 keep what they have. A `meadows.village` you never changed is brought up to date by itself; one you changed works as before.
- For village files: `need`, `plot`, `was`, `building` (with `file`, `gives`, `bring`, `days`, `most`, `from`, `ground`), `want` in a stage, and `kind build` for a worker.

## 0.5.0

Not played yet either. It goes with Villagers 1.11.0, and works with earlier ones as 0.4.0 did.

- **Your settlement is known for it.** With `SettlementReputation` on in Villagers, helping a village gives your settlement nearest it 5 reputation: for each thing the village asked for once all of it is there, for each errand (the creatures before Safe too), and for each request you pay for with goods. Villagers' limit of 40 a season holds for these too. Goodwill stays what it was: what this one village thinks of you.
- **Hard winters.** With `SettlementWinter` on in Villagers, two new requests come in winter: firewood and food. Every other question the elder asks then is one of them. One that's still open when spring comes goes away, and nobody minds.
- For village files: `winter yes` in a request.
- A `meadows.village` you never changed gets the new requests by itself. To one you changed, copy `cold_hearth` and `thin_soup` over from a fresh one.

## 0.4.0

Not played yet either.

- **A farmer who farms:** sows the village's field plant by plant, hoes while it grows, and brings it in a day and a half later. The crops are pictures only, so nobody can take the harvest.
- **A cook**, there from the start: works at the fire, then in the longhouse, wherever your building has its cauldron, cooking station or fire.
- **A fisherman**, from Fed on, in villages with a shore within 60 m. Elsewhere there's no such person and no fish.
- What they make comes with each share: 2 carrots, a deer stew, 3 raw fish. The fisherman's catch is also in the shop. None of it counts for the next stage. Who's dead, away or has joined a player makes nothing.
- They work by day. They stop for raids and feasts, and the farmer and the fisherman for a thunderstorm.
- `npcv_now work`: they work for five minutes whatever the hour, and what grows is ripe.
- For village files: `worker`, with `kind field`, `cook` or `fish`.
- The stand-in longhouse has a fire and a cauldron. One that's in your folder already isn't changed.
- Fixed: the buildings of paths, requests and errands weren't sent to players who join a game. If such a player's game ran the village, those buildings didn't go up there. This was also in 0.2.0 and 0.3.0.

## 0.3.0

Not played yet either.

- **Eight requests** instead of four. New: an old field to rest or to feed, a peddler who may pay you back, a trader who wants to go home, and neighbours who ask for the village's guards. What you answer can now come to something days later, change every share or the shop for good, or send people away for a while.
- **Eight errands** instead of four, counting the creatures to clear for Safe. New: search the grass for lost herbs, carry a pot of stew without running, hold the old graves while something keeps coming, and light three signal fires at night so that they burn together.
- New ones and ones you had before take turns, never the same twice in a row, so a village doesn't use everything up in its first weeks.
- `npcv_now` takes the name of any request or errand, plus `clear` and `later`.
- An answer that brings raiders never puts off a raid that would have come sooner.
- For village files: `takes`, `later`, `share`, `sell` and `away` in an answer, `about` in a request, and the errand kinds `search`, `deliver`, `guard` and `beacons`.

## 0.2.0

Not played yet either.

- **Raids:** from its second stage on a village is raided now and then, only while players are there. Winning brings a share; losing costs one, or half a day. Never more.
- **Requests:** the elder brings problems where every answer costs something. What you answer can bring people and buildings.
- **Paths:** at its last stage you pick what a village becomes: farming, crafting or fighting. That sets its last building, its shop, its shares and who may join you.
- **More errands:** find someone who's missing, walk someone to the village, bring back what was stolen.
- **Ties:** a supply crate at your home that trades with a village by the clock, villagers of yours who lend a hand, and feasts.
- **Goodwill:** what you do for a village moves its prices.
- Each of these has its own setting, and all of it is in the village files. A `meadows.village` that you never changed is brought up to date by itself. One that you changed stays as it is.
- Command `npcv_now`.

## 0.1.0

First version, not played yet: villages that grow in four stages, deliveries, one errand, a trader, shares, someone who may join you, and your own buildings from files.
