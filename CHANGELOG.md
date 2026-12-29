# Changelog

## 1.11.0

Everyone needs this version, including a dedicated server.

Nothing changes until you turn on `SpringTax` or `SettlementReputation`.

- **A tax collector.** Once there's a bill, a stranger walks in from the edge by day and waits by the settlement stone. Talk to them to open the Year page, where you pay. They go once it's paid, or when summer comes. If they're killed or can't get there, nothing changes about the bill, and you can still pay from the Year page. Turn them off with `TaxCollector`.
- **Neighbours.** With NPC Villages 0.5.0 and `SettlementReputation` on, helping a village gives your settlement 5 reputation: for each thing it asked for once all of it is there, for each errand, and for each request you pay for with goods. It goes to your settlement nearest that village, also when nobody is home. It counts towards the season's limit of 40, along with quests, raids and feasts. The amount is `ReputationNeighbour`.
- **Neighbours in winter.** With `SettlementWinter` on, those villages ask for firewood and food in winter.
- **For mod makers:** `Villagers.Residents` has two new calls, `Helped` and `WinterLeft`. `Api` is still 1, and mods made for 1.7.0 work as they did.

## 1.10.0

Everyone needs this version, including a dedicated server.

Nothing changes until you turn `SpringTax` on. It needs the Seasons mod. It works with or without `SettlementWinter`.

- **A tax each spring.** On the first morning of spring each settlement gets its bill: a set amount for each worker and each building sign. It's 10 coins at a Camp and 5 more with every tier, up to 40 at a Town. Fields, forests and pens are free. Children don't count.
- **All spring to pay.** Press Pay on the Year page. The coins come from the settlement's chests, the Market's first, then from your own pack. If you can't pay it all, pay part of it now and the rest later.
- **The Steward sees to it.** With one at work, they pay it on the last day of spring if the chests hold all of it. In the last three days you're reminded.
- **Not paying.** What's still owed when summer comes is added to the next spring's tax, with no interest.
- **Reputation.** With `SettlementReputation` on, paying in full gives 20 and not paying costs 20. Both go by how long your springs are, and the season's limit of 40 doesn't count them.
- **Who may pay.** Whoever may raise the settlement: whoever built its stone or has a villager at work there.
- **The first spring is free**, for a new settlement and for one where you've just turned this on.
- **Springs you don't play** bring no tax. Come home after two years and there's one bill, not three.
- **Every amount is a setting**, under `13 - The year`.
- **For testing.** Server admins can type `vlg_year tax` in spring to get the bill at once.

## 1.9.0

Everyone needs this version, including a dedicated server.

Nothing changes until you turn `SettlementWinter` on. It needs the Seasons mod, on the server and on every PC.

- **Winter can kill.** Villagers who go cold or hungry for days fall ill, then die. You raise them like anyone who fell. You always hear of it at least a day before.
- **Firewood.** Every winter morning, each house somebody sleeps in burns 15 wood from the settlement's chests. With that wood and a hearth or a campfire inside, it's warm for the day. If there isn't enough for every house, those with somebody ill in them come first. If you add the wood later that day, they burn it then.
- **A cold house.** Its people lose 15 happiness and don't wake rested. The same goes for anyone without a bed.
- **Food.** They eat as they always did, but your fields stand still until spring. A day counts as hungry when a villager spent most of it with an empty belly.
- **Two bad days: ill.** The ill work until noon, then stay by the fire at home. They heal half as fast. They can't be sent on a trip.
- **Five bad days: dead.** A day both cold and hungry counts twice, so it can take only three. One villager a day at most, the worst off first. The last two days they can't work at all, but a cook still cooks in the mornings.
- **Getting better.** Each good day takes a bad one off. With a Steward at work it takes off two. Spring heals everyone.
- **The Year page.** A new page in the stone's window shows the season, how much firewood and food you have against what winter takes, which houses have no fire, and who is ill with how long they have. It's there all year. In the last three days of fall you're also told what's still missing.
- **Who's safe.** Children never fall ill or die. Nor does anyone away on a trip, at sea or with you as a companion.
- **Days you don't play.** A winter day only counts when the settlement was running with one of its players in the world, for ten minutes or more. Days away use up firewood and food, three days at most, but hurt nobody.
- **The first winter.** If winter comes less than five days after you turned this on, or placed the stone, it's cold but nobody falls ill in it.
- **Reputation.** With `SettlementReputation` on, a winter day with everyone warm and fed gives 3. A day with a third or more cold or hungry costs 3, and each death 5. The season's limit of 40 doesn't count these.
- **Fixed, with this on:** days you were away in winter no longer bring in crops.
- **Every amount is a setting**, under `13 - The year`. `WinterDeaths` off means they get very ill but never die. Setting Seasons to follow the real calendar isn't supported: winter then stays harmless.
- **For testing.** Type `vlg_year` in the console to see how a settlement stands. Server admins can type `vlg_year ready` to skip the harmless first winter, or `vlg_year hardship Leif 3` to make Leif ill.

## 1.8.5

Everyone needs this version, including a dedicated server.

Nothing changes until you turn `Families` on. It works without the Seasons mod and in a world you already have.

- **Courting.** Two villagers of one settlement who have become close friends may begin to court. Not everyone is taken with everyone: some are turned down, and two can have an eye on the same person.
- **Your blessing.** After six days they ask you if they may marry. Say Bless or Not yet on the Villagers page, under Families.
- **The wedding.** That evening the settlement gathers at the Religious site, or the Tavern, or the stone. A Priest speaks if you have one. Vows, a dance, and a feast to follow. If nobody could come three evenings running, they marry quietly.
- **Married life.** They move into one House, side by side. They're happier for it, learn a little faster and hit harder at whatever hurts the other. They quarrel now and then, too. Talk with them if it goes wrong for days, or they'll part.
- **Loss.** A villager grieves for a husband, wife or child who falls. Raise the fallen and they are together again.
- **Courting one yourself.** In a villager's window, the Family line lets you court them. Bring gifts, talk, spend time near them, do their errands from the board, then ask. Married to you, they work for you without a wage.
- **Children.** A man and a woman who are married, content and share a House with a free bed may be blessed with a child. It's a baby in the house first, then a small one who plays about, then a youth who follows a parent to work. Each child needs a bed in a House and one meal a day from a dining table or a parent's chest. On a day without one, they don't grow.
- **Safe.** Nothing can hurt a child and no enemy sees one. In a raid they run indoors. Nobody can court, hire or order them.
- **Growing up.** After 40 days of meals they're grown and take up work, if the settlement has room for one more worker. They have a trait from each parent, a mix of their looks, and half the level of the parent whose trade they learned.
- **The family line.** Each villager's window shows who they're married to, their parents and their children. Those born to a settlement are called after their father, until they earn a byname. Weddings and births go into the saga.
- **Trips and family.** A husband or wife away on a trip isn't missed for long: days apart bring no quarrels and end no marriage. After a day or more away, both are happier for having the other home, and a quarrel they parted on is forgotten. Nobody courts someone who's at sea.
- **A wedding waits.** If one of the two is out on a trip, or about to leave on one, the wedding is held once both are home. It doesn't count as an evening missed. The Dock doesn't offer someone who marries that evening, and says so.
- **One parent stays home.** While a couple has children under age, the Dock doesn't send both parents out at once. Turn `OneParentStays` off if you'd rather it did. A child still eats from the chest of a parent who's away.
- **Bad news finds them.** Whoever is at sea when a child is born or someone of theirs falls hears of it once they're home.
- **Priests look after families too.** On their visits they go to a couple who've quarrelled or are unhappy together, and make peace between them. They lift grief for a husband, wife or child as they do for a friend. Leading a wedding teaches a Priest as much as leading a gathering.
- **A finer wedding.** At a Kept or Hallowed site the guests are happier for having been there, and so are the two who marry. The sign's Grade line shows by how much.
- **A place for the grown child.** Workers out on a trip still fill their places, so a child who comes of age waits until there's truly work for one more.
- **Limits.** Three children under age to a couple, four to a settlement, twelve to a world. Every amount is a setting, under `12 - Families`.
- **If children look wrong.** Turn `ChildBodies` off. They then live only in the windows until they're grown.
- **Going back to 1.8.0.** Turn `Families` off and let the world save first. Children walking about would look like strangers for hire to an older version.
- **For testing.** Server admins can type `vlg_family` in the console to see everyone, or skip the waiting with `vlg_family wed`, `child`, `grow` or `days`.

## 1.8.0

Everyone needs this version, including a dedicated server.

Nothing changes until you turn `SettlementReputation` on. Bosses raise your tiers as before.

- **Reputation in place of bosses.** With the setting on, each settlement earns a name for itself. That name is what the next tier asks for, where it asked for a boss. The rest of the checklist stays, and you still press Raise yourself.
- **How it grows.** A quest from the settlement's board gives 2, a raid held off 3, a feast 2. Those three give 40 a season at most, a season being 10 days. The first time each boss falls gives 30 more, to every settlement you have.
- **How it shrinks.** A worker who leaves because they're unhappy costs 10. If a settlement sinks under what its own tier asks for, newcomers stay away until it's back. A tier never goes down.
- **Where to see it.** The Tier page of the stone shows it, with what this season has given so far. Rest the mouse on either to see where it comes from. A line at the top left tells you when it changes.
- **Your world as it is.** A settlement you already have starts with what its tier asks for. Bosses you've already beaten don't count again. Turn it off and bosses raise tiers again, while what you'd earned is kept.
- **What bosses still do.** What traders sell, which quests you're offered, how far villagers level quickly: all of that still goes by bosses.
- **What each tier opens.** The same as before: the Dock with all its trips at Homestead, the training yard at Hamlet. With reputation you may get there before the Elder or Bonemass has fallen. Work camps don't get easier for it: a trip still asks for guards in that biome's armor, the biome's own item, and ore you've found yourself.
- **Prestige.** A companion's prestige still stands in for the checklist. From Settlement up it needs the reputation too, where it needed the boss.
- **Every amount is a setting.** They all start with `Reputation`. Server admins can type `vlg_reputation` in the console to see how a settlement stands, or `vlg_reputation 60` to set it.

## 1.7.0

Everyone needs this version, including a dedicated server.

Nothing changes in your own settlements. This version lets another mod have villages of its own, with villagers living in them.

- **Residents.** A mod that adds villages to the world can ask for people to live in them. They're villagers like any other, but they belong to their village: they stay round their own house, you can't hire them or send them away, and they aren't counted anywhere among yours.
- **They do their part.** A village's trader sells by day from the village's own list. Its guards fight as well as yours do, but don't chase anyone far from home. Knocked out, anyone can help them up.
- **Some may come with you.** When their village offers one, press E on them to take them along. From then on they're yours, like anyone you've hired.
- **Out of the village and back.** Such a mod can have a resident walk with a player for a while. It can also see how many of your own villagers wait in one of its villages, and let them remember a feast there. Nothing about yours changes: they stay yours, with all they carry.
- **They work, for all to see.** Such a mod can have a resident go somewhere and do something there: hoe a field, stir a pot, stand at the water with a rod. It's for show. Enemies come first.
- **For mod makers:** the public class is `Villagers.Residents`. It takes and gives plain values, so a mod can bind to it by name and do without it when it isn't there.

## 1.6.2

Everyone needs this version, including a dedicated server.

**The Barracks**

- **The Guardhouse is now the Barracks.** It's the same building under a new name. Your guards keep their beds, plus their patrol routes. Signs already hanging in your world change by themselves.
- **A trophy wall.** Hang trophies on item stands inside the Barracks. The settlement's guards then hit those creatures 10% harder. Each boss's trophy adds 2% against everything. It works at home or on a work camp trip, but not for companions following you. Two of a kind count once.
- **Something to tell.** Guards who tell stories in the evening have a few about what hangs on their wall.
- **A training yard.** From Hamlet on, build a training dummy in the Barracks or within 15 m of it. Your highest-level guard on the day shift stays there as Weaponmaster instead of patrolling. They train one villager at a time, for 4 minutes each.
- **Whose turn it is.** The lowest level goes first. Nobody goes twice before everyone has had a turn. Click someone in the Barracks window to put them first.
- **How far it takes them.** Training counts in full up to 2 levels past the usual limit, but never past the Weaponmaster's own level.
- **Someone always patrols.** A guard alone on duty never teaches. Guards also turn down a work camp trip that would leave nobody on patrol, so a trip to the Swamp or beyond needs two on duty: one goes, one stays. The Dock's Camps tab says when that's what's missing.
- **The dummy is no enemy.** Villagers don't call the guards on a training dummy, fight it, or run from it. It leaves them alone too. You can still hit it yourself.
- **Guards keep their feet dry.** Patrols stay on dry ground, floors or stairs. They go round water, cliffs or ledges, however long that takes, over a bridge if there is one. A light nobody can walk to is passed over.
- The Barracks window shows the Weaponmaster, who's next, and the trophies that count. The numbers are in the settings: `TrophyDamage`, `BossTrophyDamage`, `TrainingYard`, `YardMinutes`, `YardXp`, `YardPastCap`.

**Priests**

- **They visit people.** Between looking after the fires, a Priest goes to see whoever needs it. The grieving come first, then rivals who are near each other, then whoever is unhappiest. Half the grief is lifted. Rivals think better of each other. Anyone else is happier for two days. The same person gets a visit every other day at most.
- **Finer Religious sites.** A site is now Plain, Kept or Hallowed, by its centerpiece, lights, seats and decoration. The sign's window has a new Grade line with what the next one needs. The Priest has to see it before it counts.
- **Better gatherings.** A gathering gives 13 happiness at a Kept site, 16 at a Hallowed one, instead of 10. Blessings last 25 or 30 minutes instead of 20. A Plain site gives what it always did.
- **A boss trophy at the shrine.** Put one on an item stand, then everyone gathers round it. A Hallowed shrine needs one. A Hallowed church needs a table or item stand under a roof.
- **Dedicate a boss trophy.** Hang one on an item stand in the Religious site, then pick it in the sign's window. Your Priest walks up to it, kneels, then it's done. From then on, everyone who lives there takes 10% less damage from the creatures of that boss's biome, at home or at a work camp. So do you, while blessed there. It lasts for as long as the trophy hangs.
- **One at a time.** Hang as many as you like, but only the one you picked counts. Pick another whenever you want. A shrine takes the boss as its patron, a church gives thanks for its fall. They protect you just the same. The setting is `SiteTrophyShield`.
- **They learn from their work.** Priests gained no experience at all before. Now they do from prayers, visits, rites, gatherings, or relighting a fire.
- **Moods with the right name.** The lift from a gathering was listed as "a quest finished". It replaced the one from a real quest. So was a good night's sleep for a heavy sleeper. Each has its own line now.

**Work camps**

- **The Dock runs your trips.** Its sign now opens on two new tabs, Camps for your crews, Ships for everything else by sea. Docks open at Homestead, so all trips start there now, by cart too. Away from the water a Dock will do for carts.
- **Trips at a glance.** The settlement's Overview has a new Trips page. It shows who's out, what they're doing, when they're home. One click takes you to the Dock.
- **You send the crews now.** Nobody leaves for a work camp by themselves any more. Press E on a Dock's sign, open its new Camps tab, pick a camp, then say what to fetch. Choose the days of work, from one to five. Then the workers, the guards, the ship or cart. Before you send them you see how long they'll be gone, what they'll eat, when the hold is full.
- **A trip comes first.** Once you send someone, they drop their work at once. No training, evening off, visits or smith's errands until they leave. They still eat, sleep, or defend themselves. If the trip has to wait for something, they wait near home. Their status says what for.
- **No ships inland.** A camp more than 200 m from water a ship can reach only takes a cart. The Camps tab says so.
- **One good look round.** A new camp looks for ore, trees, plants, animals or fish once, up to 120 m away instead of 40. It lists up to 80 sources of a kind instead of 40. Stay near while it looks. Only animals there at that moment count, so press Rescan for another look. Camps you already have look once more on your next visit. The setting is `CampScanRadius`. It replaces `ExpeditionCampRadius`.
- **They pack food.** Everyone along eats 3 foods a day from your chests, travel included. Cheap home dishes go first. Without enough food they stay home. Mead is optional: 1 a day each, or they bring 10% less.
- **Longer trips bring more.** Each day of work is worth what a whole trip brought before, until the ship or cart is full. The way there earns nothing.
- **Camps grow.** The more days worked at one, the better it gets: a campsite turns into a work camp, then a lodge. Each step brings home 10% more, with less trouble. Beds, torches or tables appear round the fire. After ten days of one kind of work it's known for that, as a Mining camp or a Hunting lodge, for another 10% of it.
- **Mines don't run dry.** Camp miners dig a shaft. Once the rocks are gone it still gives 10 ore a day at a campsite, 30 at a work camp, 60 at a lodge. That's for the whole camp, however many dig. It gives whatever metal was found there. The shaft takes 10 wood a day for props, or gives half.
- **Crypts run out.** A Swamp crypt holds 300 scrap iron for your crews. The camp's page says how much is left. Once it's empty, miners dig a shaft there for iron instead.
- **Your world's resource setting counts.** On a world with 3x resources, crews bring home 3x as much. Crypts or shafts give 3x as well. Fish stay the same.
- **Forests grow back.** Woodcutters plant a sapling where they fell a tree at a camp.
- **A longer stay finds more.** Game, fish or plants that come back while a crew is there count too.
- **Know before you go.** The Camps tab says how much ore or wood is left, with how many days it lasts your crew.
- **Told when to go.** When you're below a Keep amount, or approved gear waits for metal, the Overview names a camp that has it. One click fills in the trip at the Dock. Nobody leaves until you send them.
- **Things go wrong out there.** A crew can lose half a day to the weather, or a quarter of the load. Someone can come home hurt, then rests for a day. Nobody dies. The Swamp or later is three times as risky as the Meadows. Each guard you send makes it a third less likely.
- **One guard is enough.** A trip to the Swamp or a later biome now takes one guard along, not two. Crypt runs too. Another has to stay on patrol at home. Send more if you like: each one makes trouble less likely. A server that already has a settings file keeps its old number until you set `ExpeditionCryptGuards` to 1.
- **Call them home early.** They bring what they have so far. Each button names the crew it calls. Still on their way there? They turn round. Fishing boats can be called home too.
- **They really sail there.** A crew's ship leaves the dock, crosses the sea, waits off the camp, then sails home. Meet her on the way and she's there, under sail with her crew aboard. She shows on your map. She only sails through water you've explored.
- **They run to the ship.** Nobody jumps aboard any more. The crew runs to the dock while she waits for them, up to two minutes. Home again they step ashore, then carry their load in.
- **Meet a cart on the road.** Crews with a cart walk to the camp for real now. One pulls it by the shafts, the guards walk beside it. Home again they bring it to the Storehouse to unload, if there's open ground near its chests. Come by while something attacks them and you can help. The cart shows on your map. They take the way round water or cliffs. Where there's no such way, they travel unseen as before.

**The Farm**

- **See every field at once.** A Farm's sign has a new Fields tab. It shows what grows in each field, how much is ripe, or what's wrong, like an open fence. Change the crop right there.
- **A field grows what you chose.** Choose another crop for a field and farmers plant it as they pick the old one. Before, they put the old crop back in each spot.
- **Your own herd sizes.** The new Animals tab sets how many of each kind to keep, for this settlement alone. The server's `HerderMax` is still the most.
- **Compost.** Build a compost bin inside a Farm, then choose on the Compost tab what may rot, with how much of it to keep. Nothing rots until you choose it. Five things make one compost in five minutes, also while you're away.
- **Bigger harvests.** Turn on "Use compost" for a field and farmers spread it there. You can also use compost on the gate yourself. One lasts for 25 picked crops. Each of those has a 33% chance of one more, or a 10% chance of two more. Crops you pick by hand get no extra, so they use none up.

**Ships from the Dock**

- **Goods from one settlement to another.** Open the Ships tab at your Dock. Pick another settlement of yours, then slide how much of each thing goes. Choose the ship, then who sails her. Both places need a Dock. Ore goes by ship too, where no portal takes it.
- **She really sails there.** The goods lie in her hold. She shows on your map. If she sinks, the load floats like any other.
- **Goods carried by hand.** Her crew stops by the Storehouse on the way to the ship. When she's back they run her load from the dock to the chests. What they can't store waits at the stone.
- **A place for each ship.** Ships come in one at a time. If another took her spot, she lies beside it.
- **She brings goods back.** Choose "Bring back" to see what the other settlement can spare, from wherever you are. She takes it from the chests there, then unloads at home by herself. You can send her out empty just to fetch. If there's less by the time she arrives, she brings what there is.
- **Nobody has to be there.** The goods are in the chests, by their labels, once you visit. What finds no room waits at the stone, where the Overview tells you.
- **What you Keep stays.** Goods below a Keep amount never leave, here or there.
- **Same again.** One click repeats your last trip there, both ways.
- **Empty hold.** Came home with a full ship yourself? One click puts it all into the chests.
- **Fishing boats.** Choose Fishing boat on the Ships tab, then a stretch of water. Your fishers take a ship from the Dock out to deep water, one to five days, two on a karve or four on a longship. Each catches up to 20 fish a day, of the kind that lives there. They need bait from your chests, plus food for the trip. The catch goes into the chests by itself.
- **Trade voyages.** Haldor, Hildir or the Bog Witch shows on the Ships tab once found. Pick what to sell, then send someone. They come home with the coins. You see the price before she leaves. It's what your own traders pay, falling as you sell more of one thing. Each trader has a demand of their own. If she sinks on the way, the goods float like any other load.

**Sailing**

- **Call a ship.** On the wheel, choose Group, then Ships. Someone who lives by your Dock brings a ship moored there to you. The same page sends her home.
- **Companions take the helm.** Aboard your ship, the wheel (Y) has a Helm page. Tell a companion to hold the course the ship is on, to sail where you're looking, or to sail to a pin. They walk to the rudder, set the sails, row when the wind is against you. Faster and slower are on the same page, as are stop and leave the helm.
- **Your hands are free.** The course holds while you fight, cook or sit down. The helmsman keeps steering in a fight, swinging only at what comes within 3 m. If they're knocked out, the ship slows to half sail while another companion walks over.
- **Take over any time.** Press E on the rudder, or on whoever steers, for the helm. Fall overboard and the sails come down; climb back within a minute and she sails on. With shallows, rocks or a dock close ahead they drop the sails, then call out to you.
- **Sail to a pin.** Pick "Sail to..." on the Helm page, then click a pin or any spot on the map. Your companion plans the way there, shown as a line on the map. Their card says how far is left. A pin on land takes you to the nearest deep water.
- **Only where you've been.** The way never crosses water you haven't explored, on your own map or a shared one. If that leaves no way, they say so, with an offer to sail as near as they can. A ship that burns in Ashlands water isn't taken into it.
- **A lookout for rocks.** They steer round rocks, docks or ships that aren't on the map. When the way is barred they back off to try another. Shorter sail comes near the end, in narrows or before a sharp bend.
- **Carry on.** Took the helm yourself, or stopped? "Carry on" goes back to the same pin.
- **Into the wind.** They row straight on.
- **No more bruises aboard.** A moving ship or cart no longer hurts villagers who bump into it, as for players.
- **Sail where you look.** Look at a spot, then pick "Sail where I look" on the Helm page. Your companion finds a way there, round rocks, shallows or land in between. That's up to 2 km off, or to the shore you're looking at. No pin shows, only the way on the map.

**Settings**

- Each part has its own switch. `CompanionsSteer` is for companions at the helm, `SailToPin` for sailing to a pin or to where you look, `BringShips` for calling a ship, `CargoShips` for goods between settlements, `FishingBoats` for fishers at sea, `TradeVoyages` for selling to far traders. `CampVoyages` is for ships that sail to camps, `CampSupplies` for food, `CampTrouble` for bad luck, `CampGrowth` for camps that grow. `CampShaft` sets the ore a shaft gives, `CampReplant` is for saplings at camps. `CryptHolds` sets the iron in a crypt. `CampWorldRate` is for the world's resource setting, `CampCarts` for carts you can meet. `BoatFish` sets the fish a day on a boat.
- `Compost` turns compost off. `CompostItems`, `CompostPer`, `CompostMinutes`, `CompostHolds`, `CompostCovers`, `CompostOneExtra`, `CompostTwoExtra` or `CompostKept` change how it works.
- `ExpeditionMinutes` is gone: a trip takes the days you choose, plus the way. `ShipOre`, `CartOre` or `ExpeditionCryptIron` now count for each day of work.

**Fixes**

- **Falling twice.** A villager who dies again on the way back to their tombstone still goes for it. If they left a second one, they fetch the newer first, or whichever is close by. They keep up to four in mind.
- **The whole crew sails.** With more players about, some of a ship's crew could be left standing at the Dock once it had sailed. Now each of them is told.
- **Away, not gone.** A marked companion's bed is kept while they're with you, whoever's game runs the settlement. A worker's on a camp trip is too. Their chest stays theirs as well, even that of a companion you haven't marked. Beds and chests show the name of whoever is away.
- **A field gets finished.** If a farmer had picked a field and you left, or called them to you before it was sown, it stayed bare. They remember it now, and sow the rest when they're back at work.
- **Paths they've learned.** Villagers keep the paths they learn, also on a server that runs the settlement itself, where they started from nothing after each restart. Clearing them clears them for everyone.
- **Guards on duty get their gear.** They never collected what the smith made for them, or came when the smith called, so a guard on watch kept old or broken gear for good. Now they do both, as long as there's nothing to fight.
- **Only the Cook eats from the chests.** In a settlement with a dining table, workers eat what's set out on its tables, or food you put in their pack, and never go to the chests for it. When the tables are empty they stop and say so, until there's food on them again. The Cook may eat from the chests when that happens, so there's always someone to fill the tables. That's anyone with the Cook's job, whoever has the cook's shift that evening, or a helper when nobody else cooks. With meals from the menu only, the Cook keeps to the menu too. A settlement without a dining table works as it did.
- **A full pack is no reason to starve.** A hungry worker with no room for food eats at the chest.
- **The Cook knows when to stop.** Dishes in the Cook's own pack count towards your Max now. Cooks and Brewers also keep what's in their own quick slots instead of putting it in the chests.
- **Full chests stop the work.** With no chest to put it in, workers no longer chop, mine, hunt, gather or fish for things left on the ground. They say "no chest with room".
- **Nothing gets lost on the way.** Recycled materials that don't fit drop at the smith's feet. A gift or coins for a villager who's just changing hands between two players' games land at their feet, once. Refunds work with a full pack too.
- **Old packs turn up.** After some deaths a villager got a new pack while the old one followed them unseen. Those now turn into a tombstone, so you may find one with old gear in it.
- **Tombstones and full stomachs.** Taking things back from a tombstone no longer goes by an old copy of what's in it. Food and stamina stay right when another player's game takes a villager over.
- **Ships sail without the one who left.** A worker who got a new job or order kept their place in the crew, and the ship waited. Now they give it up. A camp you've taken down can't come back as an empty one either.
- **While you're away.** The work of those days is added up once the whole settlement has loaded, not before. Ingredients are used only for what fits in the chests.
- **The far side keeps going.** On a dedicated server, workers at the far end of a big settlement stood still while you were at the stone. The server runs them now.
- **The trader keeps the good stuff.** Upgraded or enchanted gear is no longer sold as a plain one.
- **Your choice of bed stands.** A bed you gave a worker stays theirs, even with one free where they work.
- **Better in a fight.** Villagers let go of an enemy they can't reach, even with a bow in the pack. They finish a step round a wall instead of twitching beside it. An archer who changes to a sword no longer keeps the pose of drawing a bow. With more players near, a villager isn't knocked out by a hit they'd survive. Holdfast gets up by itself once a fight, as it says.
- **Lava and fire.** Villagers catching up with you, or stepping aside when stuck, look for both first. With lava all round ahead they stop.
- **Aboard.** Someone you told to wait on a ship keeps their place after you log out.
- **Smoother in a big settlement.** Sowing a field no longer redraws the walking map. A part that wasn't loaded is filled in when it is. Several searches that ran all the time now run once in a while. Followers keep to their way on paved ground while you walk on.
- **The Steward carries on.** With no coins to pay wages, they still mend buildings and train people.
- **A house counts its own beds.** Two joined houses, or two signs in one longhouse, no longer count each other's furniture. A feast in a crowded Tavern is found.
- **Keys.** Typing the name of a map pin no longer opens a window. The keys for Companions and the settlement close what they opened.
- **Your settings stay.** `QuestHappiness`, `StewardTrainXp` and `MineItems` went back to their defaults at each start if you'd picked certain values. If you had, set them once more.
- **Winter and raids.** With the Seasons mod, farmers see winter without any extra setting. Warnings of a raid follow your world's raid setting, and there are none with raids off.
- **The smith says who has to wait.** They can't mend or upgrade for someone another player's game runs. Now they say who.
- **Names with emoji.** A long one could be cut in the middle of an emoji, which could break saving.

## 1.5.0

Everyone needs this version, including a dedicated server.

- **Every screen is new.** They were hard to read, with too much to hunt for. All of them now work like the build menu you already know: things on the left, the one you picked on the right, one button that says what it does.
- **Less to read.** The screens show names, amounts, what's wrong. How something works is a mouseover away: rest the mouse on a line, or on the small ? beside the name of what you picked. Most buttons are now a single word, with the longer wording on the mouseover.
- **A settlement that tells you what it needs.** Its Overview starts with the things that need you, each with a button to deal with it. Villagers, Buildings, Stock, Requests, then the Map have a tab each. Type a few letters to find anything.
- **Short and to the point.** Nearly every line got shorter, from buttons to messages. Lists say "On patrol", "Relaxing" or "Fighting Greyling". Places read as 6 m NW. A villager's own window still has the whole story under "Doing now".
- **Know where they fell.** When a villager dies, the message gives the way to their tombstone, with the price to raise them: "Torvald has fallen. Tombstone 389 m NW. 250 coins to raise at a stone."
- **Hugin has more to say.** Every tip is rewritten to match the new screens. There are 15 new ones, such as what to do when a companion is struck down, how to set what crafters make, when to choose a path. Tips name your own keys, even if you've changed them. He still tells you each thing once. To hear them again, reset the tutorials in the game's settings.
- **Tiers in gold.** The next tier's page shows a gold star for each tier you've reached. Rest the mouse on Workers, Range or Needs to see what the next one brings.
- **One window for a villager.** It opens beside their pack, with Orders, Work, Fighting, Gear, Life as tabs.
- **Quick slots beside the gear.** They share its second row now, five at most. A food or mead you put in one sits there, no longer in the pack as well. It fills up from the pack by itself.
- **Order from the one who makes it.** A cook, brewer, smith, tanner or trader has their building's list in their own window. Press E on them, then choose the meals, meads, gear or goods. No need to walk to the sign.
- **From a villager to what they work with.** Farmers open the fields, woodcutters the forests, fishers their shore, herders the pens. Stewards open the Storehouse's list, Priests the Religious site, guards the night watch or the alarm. Gatherers, miners, hunters, smiths open their goods on the Stock tab. Everyone has a way to their workplace, the house they sleep in, the settlement, your other companions. Send one companion to something, or have just that one get ready.
- **From a building to who works there.** Its sign lists its workers, with what they're doing. Click one, then open their window. The settlement's Buildings tab lists them too.
- **Name your settlements.** Press E on the settlement stone, then choose "Name, range" on the Overview. The name shows on the stone, in its window, in your list of villagers. Change it whenever you like.
- **Naming boxes in front.** The box for a name or a number opens over the other windows now, no longer behind them.
- **Amounts are sliders.** "Keep at least" is now "Keep", "Make up to" is now "Max", Default crafts is now "Auto-craft".
- **No key to remember.** Everything a key does can now be clicked too. The wolf's head on the side of your own pack opens Companions: orders for all or one of them, what to attack or pick up, everyone you've hired, every key to see or change. It sits between your armor and weight, with a count of who's with you, such as 2/4. The tab above your armor opens the settlement you stand in, with its name on it.
- **Chests.** Open one in a settlement. Beside it you choose who it's for, then what goes in. The Crafting button brings the crafting window back.
- **Doors, gates, graves.** Shift+E on a door says who may use it. Shift+E on a field or pen gate says what grows or lives there. Forest or fishing markers open with E. A grave shows what raising someone costs before you pay.
- **Down but not stuck.** While you're knocked out, two buttons let you call your followers or give up. Hold the right mouse button to look round.
- **A tidier wheel.** Eight orders, always in the same places, each with its name under it. Look at one villager first to see theirs.
- **Buy several at once.** A trader's window lets you pick how many. The price goes up a little with each.
- **Rye.** A new grain. Every new wanderer carries one or two in their pack, which you can open once you've hired them. A trader dealing in Black Forest goods sells it at the price of carrots, once you've found some or beaten the Elder. Plant it with a cultivator wherever carrots grow, the Meadows included. It ripens like barley, giving two for each one you plant. Your farmers plant and harvest it too.
- **Porridge or pottage, ten at a time.** These replace the home dishes from 1.4.0, apart from the Meadows' skewers, which stay as they were. Either is four rye with two each of one or two other things, cooked at the cauldron. Each biome from the Black Forest on has both. Porridge runs from blueberry to lingonberry, pottage from carrot with mushroom to kale. They're still cheap food for home: 45 minutes, with little health or stamina.
- **Rye bread.** From the Plains on, grind rye in a windmill. Five flour make ten doughs at the cauldron, which go in the oven. The Plains have a plain loaf. The Mistlands add magecap to it, the Ashlands fiddlehead, the Deep North oats. Stokers keep a little flour ready by themselves with Auto-craft on. They leave at least 20 rye for porridge, pottage, beer or sowing, unless you set your own Max for flour.
- **Rye beer.** One for each biome from the Black Forest on, in place of the old eight. Five rye, five honey, two of something from that biome make a base at the mead ketill. A fermenter turns it into twenty.
- **Food that looks like what it is.** Bowls, crusts and tankards have natural colours now. On top lie the things that went in: blueberries, puffs, kale leaves, oats. Beer has a proper head of foam. Rye stands taller than barley, in paler straw.
- **A better cauldron as you go.** Black Forest dishes take a plain cauldron. Each biome after that needs one more upgrade, up to level 7 for the Deep North. A cook leaves out any dish the cauldron isn't ready for.
- **Before you update:** eat or drink up your old home dishes, beers or beer bases. Most of them no longer exist, so they vanish from packs or chests. Skewers are safe. Tick the new ones on your Tavern menu or Brewery list. The settings for Auto-craft are now `AutoCraftDishes` and `AutoCraftBeers`, in place of `CookDefaults` and `BrewDefaults`.

## 1.4.0

Everyone needs this version, including a dedicated server.

- **Home dishes.** Sixteen cheap dishes, two for each biome, to feed a settlement. One mushroom makes three Mushroom Skewers. A carrot with a piece of boar meat makes four bowls of Forest Soup. They last 45 minutes, but give far less health or stamina than a proper meal, so pack something better for an adventure. Skewers are cut by hand, then roasted over a fire. The rest come from the cauldron.
- **Beer.** One for every biome, all made with honey. Stir six Dandelion Beers at a workbench. The other seven go through the fermenter, which gives 18 at a time. For you, a beer brings stamina back a little faster for 30 seconds.
- **Three meals a day.** An ordinary food now lasts a worker the whole day. They eat home dishes first, of which two a day will do. Guards still take the best food there is, as do companions.
- **Proper meals cheer people up.** Three cooked meals add up to 6 to a worker's happiness, three home dishes add 3. Raw berries or mushrooms add nothing. This comes on top of the bonus for eating different foods.
- **A drink a day.** Workers have a beer first, else a Tasty mead. They leave healing, stamina, eitr or resistance meads for when they're needed. A different beer from the last one cheers them up for a day.
- **Life goes on while you're away.** Workers eat three foods a day from the chests then, instead of two. They have their daily drink too, if there's any. The setting is now called `AwayMealsPerDay`.
- **See what's for dinner.** The food in a dining table now shows on top of it, laid out as if a few people are in the middle of a meal. Plates, knives, spoons, a tankard by each hand. It changes as the cook adds food or workers eat. It's only for show, so nothing can be knocked off. Press E on the table to open it. While a feast is on the table, the rest is cleared away. Switch it off with `TablesLookSet`.
- **Four finer dining tables.** Round (12 things), long (16), black marble (12), runed (16). Each costs the same as the game's own table of that kind, with the same materials to unlock it. The plain one still holds 8.
- **Drinks on the table.** A quarter of a table's room is for beer or mead. The cook sets out beer or Tasty mead there. Workers take their daily drink from it before they look in the chests.
- **Cooks and brewers wait to be asked.** They make only what's on your Tavern menu or Brewery list, what you've given an amount on the Stock tab, or what you approve on the Requests tab. A hungry villager's request for food now needs your approval too, unless you've made a Tavern menu. Feasts are made only once you give one an amount on the Stock tab.
- **Default crafts means home food only.** With that switch on, cooks make home dishes, brewers make beers. Ten of each one you know, none of the game's own meals or meads. A mead a villager asks for still gets brewed. Your own menu or list replaces this. The settings are called `CookDefaults` and `BrewDefaults`. The old `CauldronMeals`, `CookPrepTarget`, `CookOtherFoods`, `CookCookedLimit` and `BrewBases` are gone.
- **Epic Loot enchantments show on villagers.** What they wear has its rarity's colour in their gear slots, with the item's name in that colour too. In the world, enchanted weapons glow in their hands. Legendary looks or auras show as they do on you. In multiplayer, the glow shows only on the game that runs the villager.
- **Stack your loot onto companions.** A villager's window has a Stack button. It puts what you carry on top of what they already have, as far as they have room for it. With AzuAutoStore, its store key does this for every companion near you at once, after it has filled the chests. The same key works the button while a villager's window is open. Your gear stays with you, as does your hotbar. So do your AzuAutoStore favorites.
- **Your party still lives at home.** A villager in your party stays on their settlement's Villagers tab, however far away they are. So does one out at a work camp. Before, they dropped off the list once they weren't near you.
- **Orders from the list.** Change a far villager's shifts there, mark them as a companion, find them on the map or send them home.
- **Work here means here.** Clicking it for someone in your party sends them back to that settlement from wherever they are. Before, they had to be standing in it. One who carries something a portal won't take stays put, as with Send home.
- **Small hits don't stop a rescue.** Helping someone up now carries on until you've lost 20% of your full health during it. Before, any hit made you start over. The same goes for villagers who help.
- **Meals from the menu only.** A new switch on the Tavern's sign, off by default. With it on, the cook sets the dining table only with food ticked on the Tavern menu. Workers at home eat only from that table, not from the chests or their own packs. Food you put in their quick slots still counts. Companions eat what they carry, as do workers at a camp. The switch needs a dining table to work.
- **Brew without a Brewery.** While a settlement has no Brewery, the Tavern's sign holds the list of meads to brew. The Stock tab opens it too. Once you put up a Brewery, its own list counts instead.
- **Experience at a glance.** Each companion's card has a thin white bar below the stamina. It fills as they near their next level.
- **"Make up to" is for crafting.** An amount there no longer stops anyone gathering, chopping, mining, hunting, fishing or farming. Items nobody can craft don't have that amount any more. The X still means never.
- **Gathering stops when the labelled chests are full.** Workers used to stop at 500 of an item. Now they go on until every chest labelled for that item is full, even if other chests have room. Crops stay in the ground, trees stay standing. Loose items stay where they lie. An item without a labelled chest is gathered until no chest has room. Work camp trips follow the same rule. The `StockLimit` setting is gone, as is `StockLimits`.
- **Rename your villagers.** Click the feather at the top of a villager's panel, or in their Looks window, to give them another name. Only whoever hired them can.
- **Summon is Shift+' now.** Shift+G also opened the game's own G wheel. The setting is called `SummonKey`. If you had picked your own key for `RecallKey`, set it again there.
- **Left behind? You'll know.** When a companion can't keep up or gets stopped at a portal, a yellow message says who it is. It names what they carry if a portal won't take it. A pin marks where they were last seen until they're back with you, even with map pins turned off.
- **Summon three times and they come.** From more than 300 m away, a companion with ore now stays behind when you summon, as at a portal. Press Shift+' three times within 5 seconds to insist. They drop what a portal won't take where they stand, then come to you. This works for one who waits at a portal too. Pick up what they dropped within an hour: like anything left on the ground away from a base, it disappears after that. Only someone knocked out still can't come, or someone whose pack is open.
- **Panels stay where you put them.** Places are now kept with the game's own settings on your computer, not in the config file, which a mod manager can overwrite. The party cards no longer jump back up when you drag them low on the screen. Drag your panels into place once more after this update.
- **Hives get emptied.** Nobody collected from beehives or birds' nests. Now Herders do, as do Gatherers, once one is half full. They stop when every chest labelled for honey or feathers is full.
- **Priests sleep at their site.** A Priest could never take a bed in a Religious site. Now one moves in by themselves when a bed there is free, even if they already have a bed elsewhere.
- **Wanderers of every kind.** Six in ten now carry a full set of their own. You'll meet archers in every biome, shieldbearers in all but the Mistlands, axemen from the Swamp to the Plains. From the Mistlands on there are crossbows, mages and healers. Those with a bow or staff shoot from a distance, even before you hire them. Add your own in `villagers.hiring.yaml` with `loadout` lines. `loadout_chance: 0` turns them off for a biome. Wanderers already in your world keep what they carry.
- **Fully dressed past the Meadows.** Every new wanderer from the Black Forest on wears a whole set of armor. Before, some there had pieces missing. `armor_chance` in `villagers.hiring.yaml` now counts for the Meadows only.
- **No spare shields.** A wanderer whose only weapon takes both hands, like an atgeir or a battleaxe, no longer carries a shield.
- **See what a trader still wants.** Each item on the Sell side shows how many more they'll take, such as 350/500. Hover over it to see how many more they'll take each day.
- **Off the roof.** Villagers no longer end up on roofs. When they can't reach a place, they get moved to the floor there, not to the roof over it. Stewards fix roofs from the ground. Guards patrol round a house, not over it.
- **Archers waste fewer arrows.** Their skill sped up the draw twice over, so they shot up to 2.5 times as fast as a player with the same skill. Now they draw at a player's speed. They draw fully too, unless an enemy rushes them or they're low on stamina.
- **Archers hit more.** Most arrows flew straight at the enemy, with nothing for its movement or the arrow's drop. Now every arrow or bolt goes where the archer aimed.
- **Arrows come back.** With BetterArchery's retrievable arrows on, villagers get theirs back as often as you do, by the same settings. They go straight into the pack. One who runs out mid-fight finds the last ones on the ground.

## 1.3.5

Everyone needs this version, including a dedicated server.

- **You approve requests.** When a villager asks for gear, an upgrade or a mead, nothing gets made until you click Approve on the Requests tab. Before, crafters made it without asking you.
- **One approval, one thing.** It covers one piece of gear, one step of an upgrade or one batch of mead. Arrows stay approved until the villager has enough.
- **What doesn't wait.** Food needs no approval, so nobody goes hungry over it. Villagers still collect what's already in the chests by themselves.
- **Or approve everything at once.** With Default crafts on, every request is approved for you.
- **Crafters tell you.** A smith, tanner or brewer with nothing else to do says how many requests wait for you.

## 1.3.4

Everyone needs this version, including a dedicated server.

- **Guards for everyone.** Every work camp trip to the Swamp or a later biome now takes two guards along, as crypt runs do. That goes for miners, woodcutters, gatherers, hunters and fishers. One pair is enough for a whole ship's crew. The Meadows and the Black Forest need no guards.
- **Find it yourself first.** Miners fetch an ore only once whoever built the camp has picked some up, or its bar. That goes for copper and tin too, and for a crypt's iron. Black marble, grausten and obsidian don't need it. The camp's window says which ore is waiting for you. A camp from before this version works as it did until its builder has joined the world once.
- **Armor to match the biome.** The guards need a chest and legs from the trip's own biome, or a later one. Light sets count as well as heavy ones: root or iron for the Swamp, fenris or wolf for the Mountains, padded or lox for the Plains, carapace or eitr-weave for the Mistlands, ask or flametal for the Ashlands. Armor from other mods counts by its recipe or its strength.
- **Bring the right tool.** A miner's trip to the Swamp takes a swamp key, the Mountains a wishbone, and the Mistlands a wisplight. Put one in a settlement chest. A miner takes it along and puts it back when there's nothing left to do. One is enough for a whole ship's crew. Crypt runs need the key now too.
- **The drakkar for the Ashlands.** Workers go there in a drakkar at your Dock, and no other ship or cart.
- **Fishers go on trips.** A camp near water now counts its fish, 15 of each kind a day. A fisher with nothing to catch at home, or with another fisher there, takes a rod and bait from your chests and goes. Fish cost the same bait as at home, and unused bait comes back. Settings: `CampFish`, `CampFishShare`. A camp you keep to certain kinds of work stays that way: click fish in its window to add it.
- **Soft tissue and flametal.** Miners bring both home. If you've changed `MineItems`, add `Softtissue` and `FlametalOreNew` to it yourself. Visit an old camp, or press Look again there, so it counts them and its fish.
- **Metal first.** Miners load ore, scrap and soft tissue first, then fill up with black marble, grausten or obsidian. What you've told a camp to leave still stays.
- **No black metal from hunters.** Hunters at a camp in the Plains no longer bring it home. That fight is yours.
- **Deposits shrink as miners work them.** A half-used rock near a camp now looks half mined, and gives only what's left if you mine it yourself. Before, it kept all its ore until the last trip took the whole rock. The highest pieces go first, and nothing drops from them. What you mine by hand comes off the camp's count too. Trees and small deposits like tin and obsidian stay whole until they're used up.
- **Camps defend themselves.** Everyone at a work camp stood still when something attacked. Now guards fight what comes near, and workers fight what comes after them. They stay close to the camp and go back to work afterwards. One who's knocked out there can be helped up as at home. Nothing attacks a camp while no player is near.
- **They say what's missing.** The camp's window lists what its trips take. It also shows what your workers are waiting for, such as armor for a guard, a wishbone or a ship. Idle workers say it as well.
- **A better pickaxe from the chests.** A miner whose own pickaxe is too weak for a camp's ore takes a better one from a settlement chest.
- **Belts count.** A villager wearing Megingjord, or other gear that raises carry weight, now carries that much more before storing it. The weight beside their pack shows their real limit. Before, it was always the `MaxCarryWeight` setting, 300 by default.
- **Harvest first, then plant.** Farmers pick a whole field before they replant it. Before, they went back after every plant or two. They also replant several spots at each stop, more as they level up, just as they do when planting a new field.
- **Fishers make their own bait.** When the chests have none, a fisher makes a batch at the cauldron from what's stored there, if you know the recipe. They stock up before a work camp trip too. They only do so once that bait is turned on, on the Stock tab or with the default crafts.
- **Any one will do.** Villagers can now make things from a recipe that takes any one of its ingredients. Cooks turn whichever fish you have most of into Raw Fish, more from a bigger fish. Before, they waited until they had every kind.
- **See their experience.** A bar under a villager's name shows how far they are to the next level. Hover over it for what's left.
- **Crafters wait for you.** Cooks, brewers, smiths, tanners and fishers no longer make things by themselves, nor does ore get smelted, until you say so. Give an item an amount on the Stock tab, or put it on a building's list. They still make what a villager asks for.
- **Default crafts, in one click.** With Default crafts on, everyone works on their usual things, as they did before this version. The switch is on the Stock tab. Anyone who crafts has it in their window too. It counts for the whole settlement.
- **Your settlements start with it off too.** Click it once in each to carry on as you were. Your building lists keep working without it. So do amounts you've set.
- **Meads for quick slots.** A brewer now brews the mead a villager's empty quick slot asks for.
- **Off on the Stock tab.** Crafted items read "off" until you turn them on. Click + to do so. What's gathered, hunted or farmed goes on as it did.
- **Make up to, for food and meads.** Give a food or mead an amount on the Stock tab, then a cook or brewer makes it up to that, even when it isn't on their building's list.

## 1.3.3

Everyone needs this version, including a dedicated server.

- **Big stacks are safe in chests.** With a mod that raises stack sizes, a stack of 200 could shrink to 50 when a villager used the chest, and the other 150 were gone. It happened where the game running the villager, often the dedicated server, didn't know the bigger size. Stacks now stay whole there. Items already lost can't be brought back, except from a backup of your world.
- **Never make this.** Click the X beside an item on the Stock tab and villagers won't make or gather any, such as Queen's Jam. Foods you know how to make are listed before the first one is cooked.
- **A new Stock tab.** The settlement panel lists everything you've discovered or know how to make, sorted by biome like the traders, or by type: ores, building materials, animal drops, pickables, crops, food, meads, arrows. The hammer shows only the items you've set.
- **Keep at least.** Set how many of an item villagers leave in the chests. They won't craft with those, burn them, eat them or sell them. They can still move them from one chest to another.
- **Make up to.** Set how many of an item villagers make or gather before they stop. Smiths now make materials like bronze, nails or arrows up to that amount by themselves. Cooks still follow the Tavern's list if it has one, as brewers do the Brewery's.
- **Quick to change.** Click + or - beside an item to change it by 1. Hold Shift for 10, Ctrl for 100.
- **Gathering inside WardIsLove wards.** On a dedicated server, gatherers and farmers got stuck on the first plant inside one of its wards. They now pick there if the ward lets their owner. A plant they can't pick no longer holds them up.
- **Stacks as big as yours.** On a dedicated server, villagers stack items to the sizes set in Creature Level and Loot Control's `ItemConfig` files. Before, the server never got those sizes, so its villagers stopped at the game's own 50. Smaller stacks in a chest are put together the next time a villager uses it.
- **Crafted goods too.** What a cook or a smith makes now follows the same stack sizes as what you make yourself, even when another mod adds the recipe. This helps in single player as well.
- **New hires are Gatherers.** They start as a Gatherer instead of a Guard, so they're useful in your first camp. Villagers you already have keep their jobs.
- **Defensive from the start.** New hires now begin with the Defensive stance, as do villagers whose stance you never changed. They leave alone what isn't bothering anyone.
- **They attack your target.** Defensive companions now go after whatever you hit or swing at, up to 40 m away. Before, they waited for it to come to them. Anything else they still meet with their shield up.

## 1.3.2

Update everyone, including a dedicated server, to get all of it.

- **A light over the fallen.** A beam of golden light stands over anyone who's down, villager or player, so you can find them in time to help them up. It rises above the trees. Wanderers get one too. Setting: `DownBeacon`.
- **Two minutes to help.** Villagers and players stay down for 2 minutes before they die, up from 90 seconds. If you've played before, set `DownSeconds` to 120 yourself: your settings file keeps the old 90.
- **Villagers heal out of combat.** They get back a tenth of their health for every 10 seconds of peace, on top of what food, rest and Epic Loot gear give. Setting: `CalmRegen`.
- **A moment to recover.** Nothing can hurt a villager for 5 seconds after they've been helped up or raised from the dead. Setting: `SafeSeconds`.
- **Back on their feet with their things.** A villager raised at their tombstone stands up with everything that was in it, puts on their gear and eats their food at once. Before, they had to go and fetch it first.
- **The first hundred sell at full price.** A trader's price for an item only starts to fall once you've sold 100 of it. They still take 500 before they've had enough, with room for 50 more each day. Setting: `sellGrace` in `villagers.traders.yaml`.

## 1.3.1

Everyone needs this version, including a dedicated server.

- **Wages come from any chest.** Workers find their pay in a House's chests too, or in one outside your signed buildings. Before, they went on strike beside it. A chest you keep for yourself with Shift+E is still left alone.
- **No waiting for the Steward.** Workers who have stopped over their wages take the coins themselves when the Steward hasn't come round to pay them.
- **They say what's wrong.** A villager on strike tells you if there are no coins in the settlement's chests, or why they can't use the ones there.
- **Quests pay by the creature.** Coins go by its health, its strongest hit and how rare it is, so a troll is worth far more than a greydwarf. Changes from other mods count. Quests pay better overall. Villagers' requests teach by the same measure. The board shows each quest's reward. One quest pays 1,000 coins at most. Settings: `QuestCoinMultiplier`, `QuestCoinCap`, `QuestRarity`. `QuestCoinsByBiome` is gone.
- **Elite quests.** One quest in three is for a dangerous creature, such as a troll, a bear or a creature with two stars. It pays half as much again. Setting: `QuestEliteBonus`.
- **New trader prices.** Goods from the early biomes are worth more, while those from the Ashlands are worth a little less. Hides fetch as much as their biome's ore. Traders set to the Deep North sell moose and seal hides. If you've played before, delete `villagers.traders.yaml` to get the new prices.
- **Trophies are priced by their creature.** Traders pay more for a mighty creature's trophy, or one that seldom drops. A trophy quest pays that price plus the coins for a kill, so it always beats selling. You can set your own price for any trophy in `villagers.traders.yaml`. Setting: `TrophyDropBoost`.
- **Longer hunts.** Hunts for ordinary creatures ask for twice the kills, for half as much pay again.
- **Star hunts.** Every biome has hunts for creatures with two stars or more. Any number above that counts too, for the same pay. With Creature Level and Loot Control, the pay goes by how strong that mod makes them.
- **The Deep North has its own quests.** Hunt elakings, moose, jotuns and frost trolls there.
- **More to hunt.** The board now asks for bears, brutes, shamans, berserkers, cultists, seeker soldiers and others.

## 1.3.0

Everyone needs this version, including a dedicated server.

### When you fall

- **Players go down before they die.** A killing blow leaves you on the ground for 90 seconds. Another player can hold E beside you for 3 seconds to help you up, and a companion can help you too. You get up with a quarter of your health. If nobody comes, you die as usual, with your tombstone and everything else as the game does it.
- **Companions come for you.** The nearest one who isn't under attack breaks off from the fight, and the others keep going. In the last 35 seconds somebody comes no matter what. Aboard a ship, they help from their seat.
- **As often as it takes.** There's no limit on how often, or how soon, you can be helped up again. A creature that hits you on the ground finishes you, though.
- **Hold to help.** Helping a villager up works the same way now: hold E for 3 seconds. Letting go stops it.
- **Alone, nothing changes.** With no other player in the world and no villager who could reach you, you die at once. So do you while swimming, in lava, or off the edge of the world. Hold E for 1 second to die without waiting. Logging out doesn't get you out of it.
- Settings: `PlayerKnockOut` (off for the old way), `PlayerDownAlone`, and `DownSeconds` and `ReviveHealth`, which villagers share.

### Raising the dead

- **Raise a villager where they fell.** Press Shift+E on their tombstone to pay and have them stand up beside you. It costs 375 coins, more than at a settlement stone. Any player can pay. Settings: `RaiseAtTombstone`, `TombRaiseCost`.
- **One price for everyone.** Raising a villager at a settlement stone costs 250 coins, whichever biome they came from. `RaiseCost` replaces `RaiseCostShare`, which no longer does anything.
- **A grave for everyone.** Villagers who died with nothing on them, or whose tombstone has been emptied, leave a gravestone you can pay at.
- **Any stone will do.** A villager whose settlement stone is gone can now be raised at any other.

### Wanderers

- **One key, one panel.** Press E on a wanderer to see everything you can do: hire them, accept their quest or send them away. Shift+E, the companion wheel and items from your hotbar no longer do anything to them.
- **Quests in the panel.** Accept a hunt there. If they want a trophy you're carrying, the same button hands it over.
- **Visitors from where you're headed.** Strangers who come to your settlement stone are from the two biomes you're working through, as on the quest board. Before your first boss, that's the Meadows.
- **Offers to join.** A visitor offers to join for a third of their hiring price, to the nearest 50 coins, as long as your Tavern has a free bed for them, with food from your cook ready there. Joining used to be free. Without the bed or the food, you can still hire them at the full price. Their panel says what's missing.
- **They come more easily.** Strangers visit without a free bed or a full larder now. Your villagers still have to be happy, with room for one more. Visitors who get no answer in two days leave.
- **They wait for you.** Villagers you haven't hired stop for 5 seconds when you come within 30 yards, and again when you've walked up to them. They also stroll now, where they used to keep pace with your jog.
- Settings: `WandererStopSeconds`, `WandererStopRange`, `NewcomerMeals`. `NewcomerFood` is gone.

### In the settlement

- **Villagers stop when you walk up.** They wait 2 seconds and turn to you, and stay while you look at them (up to 10 seconds) or have their shop or panel open. A fight, danger, sleep or an order you've just given comes first. Settings: `StopSeconds`, `StopRange`.
- **Bear meat and bear hide.** Black Forest traders sell both, and any trader buys them from you.

### Your companions

- **Mark your favourites.** Click the wolf's head on a villager's panel to make them your companion. Shift+P brings all of them to you, wherever they are. With everyone there, press it again to send them home. Change the key with `FormPartyKey`.

### Day, evening and night

- **Three shifts.** Each villager has a day job, an evening and a night. Give the willing ones an evening job. These slots replace the second and third jobs, and old saves are carried over.
- **The night watch.** Guards can stand watch at night and sleep by day. From Homestead on, a settlement with three or more workers and nobody on watch is unhappier.
- **They sleep when you do.** Sleep through the night and your villagers wake rested with you.
- Settings: `DayShiftMinutes`, `EveningShiftMinutes`, `ShiftRefusals`, `EveningJobPenalty`, `NoNightGuardPenalty`, `SleepWithYou`. `StopWorkAt`, `BedAt` and `ShortageMargin` are gone.

### Updating from an older version

Your trader list in `BepInEx/config/villagers.traders.yaml` isn't replaced. To get the bear goods, add these two lines under `TrollHide` in the Black Forest's list, or delete the file to have a fresh one written. On a server, do this on the server.

```
      BjornHide: 5, uncommon
      BjornMeat: 5, common
```

## 1.2.1

Everyone needs this version, including a dedicated server.

### Settlements

- **Another way to grow.** A companion's prestige can now raise a settlement instead of the usual checklist. Prestige I is enough to reach Hamlet with no boss needed. Prestige II, III, and IV open Settlement, Village, and Town once that level's boss is beaten. The settlement panel shows both routes. Turn it off with `PrestigeRaises`.
- **Prestige comes sooner.** With the new route on, Prestige I can be taken in any settlement, even a Camp. II, III, and IV need a Hamlet, a Settlement, and a Village.
- **The Tavern is an inn.** Villagers without a bed elsewhere take a free one in the Tavern, then move out once a House, a Guardhouse, or their workplace has room. Cooks or Bards without a bed get first pick.
- **Guest chests.** Press Shift+E twice on a Tavern chest to set it aside for a villager who sleeps there.
- **Jobs need a settlement.** Companions only take up a job once one of your settlements has opened it.
- **Pay wages yourself.** With wages on, a Pay button in the villager panel settles what they're owed from your own coins.
- **A sharper zone map.** The Zones map now shows buildings, paths, and trees clearly enough to draw on.

### Companions

- **More breathing room.** Companions keep about 4 m away, stand still when you walk up to them, and follow in your footsteps through doors or around corners. Change the distance with `FollowDistance`.
- **Faster looting.** They pick up everything within 4 m at once instead of one item at a time.
- **No more friendly fire.** Players, villagers, and tamed animals no longer hurt each other when a villager is involved. That includes burning trails from Epic Loot.
- **Shift+E no longer gives orders.** Joining or leaving your party is now on the companion wheel, as well as in their panel.

### Wanderers

- **Knocked out, not killed.** A wanderer who falls in a fight can be helped up by anyone before time runs out.
- **Send them away.** The companion wheel now has an option to tell a wanderer to leave. Strangers you turn away from your settlement leave too.

### Traders and food

- **The Ocean tab is gone.** Chitin is now sold with the Black Forest's goods, while serpent meat or scales are with the Swamp's. Black Forest traders also sell raw fish.
- **Decorations are safe.** Villagers leave food alone when you've set it out with a serving tray. They eat only from chests or the dining table.

### Updating from an older version

Your trader list in `BepInEx/config/villagers.traders.yaml` isn't replaced. To get the new goods, delete that file to have a fresh one written, or edit it yourself if you've customized it. On a server, do this on the server.
