# Valheim villager mod: feature plan (revised 2026-12-10 after Cody's answer)

Working name: **Villagers** (rename any time; "Hearthfolk" and "Hird" are taken on Thunderstore).

Built fresh with BepInEx + Jötunn for Valheim 1.0. Nothing is copied from Vikings for Hire or Offline Companions Reborn; they are only a list of ideas. Villagers reuse Valheim's own player body, hair, beards and gear, so there's no new art.

## What Cody asked for

- From **Offline Companions Reborn**: food, armor and inventory.
- From **Vikings for Hire**: jobs, traders, and your own settlements.
- **Not wanted:** blueprints/schematics, and villages the world generates.

Also left out on purpose: trust meter, debts, bounty hunters, radial menu.

## Core loop

1. Meet a wandering villager out in the world (Meadows and Black Forest by default).
2. Hire them with coins, or by using a stack of food on them.
3. They follow you, fight with the gear in their pack, and eat from it.
4. Place a **Settlement banner** with the hammer. Take a villager there and set them to **Work**.
5. Give them a job. They gather, deposit into the chests inside the banner's radius, and eat food from those chests.
6. If one dies, their gear goes in a tombstone and they come back later at their banner (or next to you).

## Version 1 (this build)

- **Wanderers:** spawn now and then in chosen biomes, with random looks, names and simple starter gear. Friendly.
- **Hiring:** E to hire for coins, or use food on them (default 5 of one food). Up to 3 followers by default; settled workers don't count.
- **Inventory:** E on your villager opens their pack (8x4) beside yours, like a chest.
- **Armor and weapons:** they wear the best helmet, chest, legs, cape and belt in the pack, and wield the best weapon and shield. Bows only with arrows.
- **Food:** three food slots like a player. Each food adds max health and healing while it lasts. They eat from their pack first; workers also fetch food from settlement chests. With no food they drop to a low base health and don't heal.
- **Meads:** they drink a healing mead from the pack when badly hurt.
- **Commands:** Shift+E cycles Follow, Wait and Work. J (while looking at them) changes job. G calls your followers to you.
- **Settlement banner:** a hammer piece with a radius (30 m default) shown when you look at it. E on it lists who works there.
- **Jobs (v1):** Guard (patrol and fight), Woodcutter (needs an axe), Miner (needs a pickaxe), Gatherer (berries, mushrooms, stone, flint and so on, not your crops), Stoker (keeps fires, kilns and smelters fed from chests, and stores the bars and coal).
- **Death:** tombstone with their gear; they return after a delay (10 min default).
- **Saving and multiplayer:** saved in the world; works when everyone has the mod. Tested solo first.

## Version 2 (this copy, written 2026-12-11 before v1 was tested)

- **Trader:** a job. They stand by the banner and anyone can press E for the game's shop window. What's for sale is gated by bosses beaten (TraderStock, e.g. silver after Bonemass). They also buy (TraderBuys): use an item on them for an offer on all you carry, use it again to accept. Each item has a price and a demand; every unit sold lowers the next unit's price, reaching 0 after 'demand' units, and the used demand recovers evenly over MarketRecoveryDays (3 in-game days). The record is per player and per world. Coins other players pay go into your settlement chests.
- **Farmer:** harvests ripe crops anywhere in the settlement and replants them. Inside **field markers** they cultivate and plant on their own, in rows, with the marker's chosen seed or whatever there's most of in the pack and chests. Stores the harvest.
- **Woodcutter (changed):** with **forest markers** in the settlement they only fell trees inside them and plant saplings there when there's nothing left to cut.
- **Cook:** runs cooking stations and ovens: takes food off before it burns, puts on raw food from the chests, keeps ovens fuelled, stores the cooked food. The fire under a cooking station still needs fuel (a stoker does that).
- **Repairer:** press E on them to repair your gear, if the settlement has the right workbench or forge at a high enough level. Between visitors they repair worn gear in chests and in other workers' packs, and fix damaged building pieces.

Moved to later: beds at night, gear wearing down for villagers, the cauldron for the cook.

## Later ideas

- Workers sleep in beds at night and need a fire nearby.
- Villagers' gear wears down like a player's.
- Cook uses the cauldron and fermenter too.

- Following through portals, onto ships and into dungeons.
- Better combat: blocking, picking weapons by enemy weakness, backing off when hurt.
- Squad size tied to bosses beaten (as an option).
- Respecting wards and private chests more carefully.

## Settled choices

1. Hiring: coins or food. 2. Squad: 3 followers, config. 3. Death: tombstone and respawn. 4. Multiplayer: everyone needs the mod, solo tested first. 5. Jobs and settlements are in v1; traders lead v2. 6. Test with Vikings for Hire and Offline Companions Reborn removed.

## Known limits of v1

- Settlements only work while you're near them (the game freezes unloaded areas).
- Untested: written without the game's DLLs, so expect a few compile fixes on first build.
