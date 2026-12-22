# Villagers

Villagers adds people to Valheim. You meet wandering Vikings out in the world and hire them. Take up to four into a
fight beside you, or settle them in a village of your own where they chop, mine, farm, cook, smith, brew and trade
while you're away exploring.

- **Companions who fight like players.** They block, parry, roll, flank, pick up where you hit, and play a role:
  melee, tank, archer, mage or healer.
- **A village that runs itself.** Sixteen jobs, from woodcutter and miner to cook, blacksmith, trader, guard, priest
  and bard. Workers live by day and night in the houses, taverns and smithies you mark out.
- **A village that grows with you.** Beat the bosses to raise it from a Camp to a Town. Each step opens new jobs,
  buildings and room for more workers.
- **People with lives.** Each villager has a level, three personality traits, a mood, friends and rivals. Villagers
  earn bynames, and the settlement keeps a saga of what happened there.

Works in single player and multiplayer.

---

## Contents

1. [Installing](#installing)
2. [Your first hour](#your-first-hour)
3. [Controls](#controls)
4. [Your villagers](#your-villagers)
5. [Companions](#companions)
6. [Settlements](#settlements)
7. [Levels, paths and traits](#levels-paths-and-traits)
8. [Traders](#traders)
9. [The quest board](#the-quest-board)
10. [Looks and outfits](#looks-and-outfits)
11. [Multiplayer](#multiplayer)
12. [Works with other mods](#works-with-other-mods)
13. [Settings](#settings)
14. [Console commands](#console-commands)
15. [Reporting problems](#reporting-problems)
16. [Credits](#credits)

---

## Installing

Villagers needs **BepInEx** and **Jötunn** (2.30 or later). With a mod manager (Gale, r2modman, Thunderstore), install
Villagers and both come with it. To install by hand, put `Villagers.dll` in `BepInEx/plugins/Villagers/`.

In multiplayer, everyone who joins needs Villagers too, and so does a dedicated server. The first two numbers of the
version must match: 1.0.0 and 1.0.2 play together, 1.0 and 1.1 don't. The game tells you when you try to join.

**Updating from 1.0 to 1.1.** Your worlds and villagers load as they are. Update everyone and the server together, and
call everyone home from the work camps first. A few things were saved in a way that didn't survive a restart. They do
now, but they have to be set once more:

- **Quest boards:** quests you had taken start afresh.
- **Guards' patrol routes:** set them again (until then a guard walks the outskirts, as with no route).
- **Requests you moved to the top:** move them again.
- **MapCellSize:** if you had changed this setting, it's now `MapGridSize`, 0.2 by default.

Go back to 1.0 only with a copy of the world from before.

Don't use Villagers alongside other companion or villager mods (Vikings for Hire, Offline Companions and the like).
They change the same parts of the game.

---

## Your first hour

1. **Find a wanderer.** Wanderers turn up now and then in every biome, one at a time, and they're rare. Point at one
   to see their name, level, traits and price. The game's raven explains each part of Villagers the first time you
   meet it.
2. **Hire them.** Press **E** with enough coins: 500 in the Meadows, and 500 more for each biome further out. Every
   wanderer also has an **errand** on their hover text: kill some creatures (**Shift+E** to take it on), or bring a
   trophy (use it on them from your hotbar). Do the errand first and they come for half the price.
3. **Kit them out.** Press **E** on your villager to open their window. Give them a weapon, armor and **three good
   foods**. Like you, they get their health from food, and without it they go down fast. They put on the best gear
   they carry by themselves.
4. **Take them with you.** A new hire joins your party and follows you. **Shift+E** on them lets them leave your
   party, or brings them back into it.
5. **Build a settlement.** Put up a **Settlement stone** (Hammer → Misc, 10 stone, near a workbench). Its area is a
   circle around the stone. Put a few chests inside it.
6. **Put them to work.** Bring a villager inside the circle and press **Shift+E**: they leave your party and start
   work. Press **E** on them and pick a job. Give them the right tool: an axe for a woodcutter, a pickaxe for a miner.

From there, the settlement panel (**Shift+Y**) shows how everyone is doing and what the village needs next.

---

## Controls

Your own villager needs two keys: **E** opens their window, and **Shift+E** brings them into your party or lets them
go. Everything else for one villager is in their window. The other keys are **Shift** plus a letter, so they don't
clash with other mods. You can change them in the config under `02 - Keys`.

| Key | Where | What it does |
|---|---|---|
| **E** | a wanderer | Hire them |
| **Shift+E** | a wanderer | Take on their "kill" errand |
| **E** | your villager | Their window |
| **Shift+E** | your villager | Join your party, or leave it (they work if they stand in a settlement, otherwise they wait) |
| **E** | a knocked-out villager | Help them up (stay beside them for 3 seconds without being hit) |
| **E** | a trader | Their shop (your own trader, when the shop is shut: their window) |
| **Y** (hold, or tap and click) | anywhere | The **companion wheel**: orders for everyone with you |
| **Shift+V** | look at something | **Point**: attack it, sit there, store in it, chop it… |
| **Shift+G** | anywhere | **Summon** your companions to your side at once, wherever they are |
| **Shift+Y** | in a settlement | The **settlement panel** (or **E** on the settlement stone) |
| **Shift+O** | anywhere | A list of all your villagers, wherever they are |
| **E** | a quest board | Read the board |
| **Esc** | any Villagers window | Close every Villagers window that's open |

Every button in the Villagers windows explains itself when you point at it. Every window can be dragged by its
background and stays where you put it. Type `vlg_panels_reset` in the console to put them all back.

---

## Your villagers

### Their window

**E** on one of your villagers opens their window beside your inventory, where a chest's would be.

- **In the middle:** their pack (four rows of eight). Move items between your inventory and their pack as you would
  with a chest.
- **Under the pack:** what they wear, and their quick slots. Put an item in a gear slot to have them wear it.
  Right-click a worn item to put it back in their pack. A food or mead in a quick slot is one they use first.
- **At the top:** their name. Point at it for their level, what they're doing, their health, role and weapon.
- **On the left:** their settings.
  - Always: **Follow me**, **Wait here**, **Work here**, and **More** (their full window: gear choices, food, pay,
    needs, the work they've done, and **Looks**).
  - In your party: their stance, fighting role, the formation, and three switches (**Drink meads on their own**,
    **Throw their spear**, **Catch up when left behind**). Then Drink a healing mead and Stop attacking.
  - At work: their **Job**, **2nd job** and **3rd job**, fighting role and **Bed**. A guard also has their **Shift**
    and patrol **Route**. A trader has **Open shop**, a priest **Ask for a blessing**,
    a bard **Songs**, and a blacksmith, cook or brewer **Requests**.

Your villagers are pinned on your map with an icon for their job, or for a companion their combat role.

### Gear and food

**Gear.** Villagers wear the best armor they carry and hold the weapon that suits their role. In their full window you
can fix a slot to one particular item. Weapons, tools, shields and armor wear down as yours do, and broken gear is
swapped for the next best. Workers whose job needs no weapon or tool work empty-handed.

**Gear slots.** Right and left hand, helmet, chest, legs, back, utility and ammo, plus a **trinket**, a **ring** and a
**belt**, all worn at once and each working as on you (Megingjord's carry weight, a trinket's effect when their
adrenaline fills). The utility slot takes a Wisplight in the Mistlands, at night or indoors.

**Gear kits.** Each fighting role has a small icon in a villager's window. Click it to save their current gear picks
as that role's kit. Switching them to a role with a kit puts the old role's pieces in the settlement's chests and
fetches the new ones. Anything no chest holds shows as missing.

**Food and meads.** Villagers eat the foods in their pack and drink meads when they need them: healing when hurt,
resistance meads against whatever element is hurting them (or that the creature they're fighting hurt them with
before), stamina meads when they run short, and eitr meads for mages in a fight.

### Knocked out, death and raising

A villager whose health reaches zero is **knocked out** first. They lie down for up to 90 seconds (`DownSeconds`).
Sleeping, or leaving the area, doesn't use up their time.
While they're down, enemies lose interest in them, but a second hit from a creature after the first few seconds
finishes them.

**Helping them up** takes you 3 seconds kneeling beside them: press **E** within 2.5 m and a ring round the crosshair
fills. Stepping away or being hit stops it, and you start again. Other villagers take 3 seconds too, a healer 2
seconds, and a Reviver 1 second. They get up with a quarter of their health. For the next 15 seconds, or until they're
back over half health, they stay on your side of the fight, well out of the nearest enemy's reach (12 m, 16 m from
a troll or a boss), rather than rush into it again or stand beside you while you swing. Getting up is a fresh start:
they may back off from the fight again at once, whenever they last did. For 30 seconds
(`HelpUpWaitSeconds`) they don't help anyone else up, so they don't run straight back to what knocked them out.

If nobody helps them up, they die and drop a tombstone. A villager who has died **waits to be raised**. Open the
settlement panel at the stone (the **Villagers** tab lists the fallen in red) and press **Raise**. It costs half of
what hiring someone from their biome costs, paid from the coins you carry. A Priest raises everyone waiting for free
at the next dusk rite. A companion with no settlement can be raised at any settlement stone.

Once raised, they come back at their stone (or next to you), then walk to their tombstone and take their things
back. Emptying a villager's tombstone, whoever does it, doesn't give you Corpse Run. They keep their level and
experience, jobs, fighting role, patrol, order switches, byname, traits, paths, wages, looks, work log, friends and
rivals. With **PaidRaising** off they come back
by themselves after about 10 minutes.

---

## Companions

Up to four villagers can follow you at once (`MaxFollowers`).

**Party cards.** While villagers follow you, a card for each shows at the left of the screen: their role's icon, name
and level, role and stance, whether they're fighting, backing off or knocked out, and their health and stamina.

### How they fight

Companions fight like players. They combo, block, parry, roll out of the way, keep just out of reach, flank enemies
that are busy with you, and step out of fire, poison and other harmful ground. When you hit something, they go for
it too. A badly hurt companion backs off for a few seconds to drink a healing mead if it carries one, then goes back
in. It also backs off early when one more hit would knock it out: one like the worst it just took, or one the enemy in
front of it is known to land (villagers remember each monster's biggest hits, so after a few stomps they know the
Elder's before it lands on them). That happens at most
once a minute; in between they fight on, however hurt. They leave deer, hares and other animals that never fight back
alone unless you hit one or point at it.

They also:
- notice an enemy the moment it comes near or turns on you or them, and go for what you hit straight away;
- read a swing coming and choose to block, parry, roll or step aside, and learn how long each creature's swings take
  from every swing they see;
- raise a shield against arrows and spells, or roll out of their way;
- jump on an enemy that is staggering, and pull off anything latched onto you or a friend;
- take up the weapon a creature is weak to, if they carry one;
- spread out round a boss instead of standing in front of it, and keep clear of trolls and other heavy hitters;
- go after enemy archers first in a dungeon, so the skeleton archers behind the swords don't shoot them down.

**Roles.** Set in their window or on the wheel.

- **Auto** (the default): the role their gear suits. A staff and eitr food make a Mage, a support staff a Healer, a
  bow with arrows an Archer, a tower shield a Tank, anything else Melee.
- **Melee:** up close with their best melee weapon.
- **Tank:** needs a shield. Holds enemies' attention, stands between them and you, and pulls an enemy off the most
  hurt friend.
- **Archer:** needs a bow or crossbow and ammo. Draws like you do, aims ahead of a moving target, and moves for a clear
  shot. If friends block every shot in a narrow corridor, it fights with a melee weapon for a while, so give archers
  one.
- **Mage:** needs a staff and food that gives eitr.
- **Healer:** needs healing meads or a support staff. When you or another villager within 20 m drops below half
  health, it walks over and pours one of its meads into you. You get the healing at once, without the mead's cooldown,
  so you can still drink your own. It gives the same person another after 60 seconds. It helps the knocked-out up in 2
  seconds. It breaks off its own fight to help, unless the enemy is after it and close, and heals itself the same way.
  Badly hurt, it backs off first.

**Rested.** When you leave a settlement, the companions following you get your own Rested bonus, for as long as you have
left (their window shows the minutes). When yours is renewed on the road, by a campfire, so is theirs.

**Stances:** Normal, Aggressive, Defensive or Passive. A Defensive companion stands its ground with its shield ready
and fights what comes within reach.

**Weapons.** They fight to the weapon in their hand:
- Spears and atgeirs keep their full reach and step back to it when an enemy gets too close.
- Atgeirs and two-handers swing wide, and an atgeir spins when two or more enemies are on it.
- Maces and swords sometimes open with their heavy, staggering blow, more often against a shield.
- Axes and two-handers save their power hit for a staggered enemy.
- Knives lunge in from just outside reach.
- A companion with a spear and another weapon throws the spear at an enemy it can't reach, then fights on with the
  other weapon and picks the spear up afterwards.

**In dungeons**, companions fight harder. They go for anything that's after you or one of yours, open doors to get to
it, and go straight in instead of waiting for an opening. They also attack enemies that haven't noticed you yet, within
10 m of you (`DefendRange`). They leave sleeping ones alone, and start nothing while you sneak. Doors they open in a
dungeon stay open.

### The companion wheel (Y)

Hold **Y**, point at a slice and let go, or tap **Y** and click. Every slice has a fixed place, so you can learn it by
feel. The number keys **1** to **8** pick the slice in that place.

```
              Follow me
   More >          1          Stance >
         8                 2
 Break off  7    (middle)    3  Attack my target
         6                 4
  Work here        5         Formation >
  (Send home)  Wait here
```

- **The middle** goes back a page or closes the wheel. Right-click and Backspace go back too.
- **Look at one of your villagers** as you open it, and their name shows in the middle: click it for orders just
  for them.
- **Send home** takes the place of Work here when you're out adventuring. Everyone with you goes straight back to the
  settlement they last worked at and works there, however far it is. Anyone who never had a home goes to your nearest
  settlement. One carrying something a portal refuses stays with you, and you're told why. It's also on the page for a
  single villager, and under More >.
- **More >** holds Gather around me, **Summon to me**, **Send home**, **Get ready** and **Do as I do**.
  - **Get ready:** in a settlement, companions mend their gear at its stations, fill their quivers, and pack healing
    meads, the resistance mead for the biome you name, and food from the chests. Then they come back to you. Their
    card shows "ready", or what they're short of. If a fight or a knock-out stops them, you're told so.
  - **Do as I do:** your companions copy your chopping, mining and picking on things nearby.
- **Break off:** everyone stops fighting and comes back to you for 10 seconds, unless something hits them up close.
- **Stance >** Normal, Aggressive, Defensive or Passive. **Formation >** Auto, Wedge, Column, Ring or Spread out.

### Pointing (Shift+V)

Look at something within 40 m and press **Shift+V**:

| You point at | What happens |
|---|---|
| a creature | everyone with you attacks it |
| a chair or bench | the nearest villager sits there |
| a chest you may open | everyone puts what they gathered in it (they keep their gear, food and coins) |
| a tree, log, stump, rock or ore vein | the two nearest companions chop or break it and pick up what drops |
| a door | it's closed to villagers (point again to open it to them) |
| the ground | everyone walks there and waits |
| one of your villagers | the next order goes to them alone |

**Shift+G** summons everyone following you, and everyone you sent off by pointing: they appear at your side at once,
however far or stuck they are, also while you're running. If there's a fight, they carry on with it from there. To get
them out of one, use **Break off** on the wheel.

### Travelling together

- **Portals and dungeon doors:** companions come through with you and land in front of you, in sight and with room
  to stand. They can't carry anything a portal refuses.
- **In a settlement:** after you've been inside a settlement stone's area for a few seconds, companions stop following
  you round it (`TownVisits`). Each mends its gear at the settlement's stations and packs healing meads, what's in its
  quick slots, food and arrows from its chests (the same errands as **Get ready**), then sits in the Tavern, or waits by
  the stone when there's no Tavern. You're only told if someone couldn't find something. When you walk out of the
  area they come after you at a sprint, and any still far behind are brought to your side. Through a portal, or onto
  your ship at its dock, they come from anywhere in the settlement. A fight still comes first. **Follow me** on the
  wheel, or **Shift+G**, keeps them with you until you leave.
- **Into a dungeon:** they skip the entrance and go straight to the main floor, where they wait for you to come down.
  When you leave, they come along from there.
- **Ships:** companions run to your ship, jump aboard and walk to a seat (`BoardOnFoot`). When you go ashore, they
  get up, walk to the rail on your side and jump down to you. When they can't (the ship is moving, they're stuck, or
  there's no ground within a jump), they're put in their seat, or ashore behind you, at once. When enemies come within 40 m, they go to battle stations: archers and mages
  take a clear spot on deck and shoot, waiting for the deck to steady; the tank takes the bow. They sit again after
  five quiet seconds.
- **Keeping up:** companions run a third faster than other villagers and use no stamina running. One who falls far
  behind or gets stuck comes to a free spot near you and runs to catch up.
- **Leaving a fight:** when you run off, they drop the fight and follow, unless they're finishing off a nearly dead
  enemy or you pointed them at it.
- **Picking up:** they pick up what drops near you while nothing needs fighting and none of your villagers is in a
  fight. Things you dropped yourself stay where they are.
- **Repairs:** near a workbench or forge that can mend their gear, with you close by, they repair it themselves.

---

## Settlements

A **Settlement stone** (Hammer → Misc, 10 stone, near a workbench) marks out a village: a circle around the stone,
60 m out to start. The **Range** slider on its panel changes it, up to what the settlement's tier allows. Workers
live, work and store things inside it.

### Tiers

A new settlement is a **Camp**. After you beat a boss you can raise it one tier, and each tier opens more jobs,
building roles, workers and range. A tier never goes down.

| Tier | Raise it after | Jobs that open | Buildings that open | Workers | Range up to |
|---|---|---|---|---|---|
| **Camp** | (where you start) | Woodcutter, Gatherer, Hunter, Cook | House, Storehouse | 3 | 40 m |
| **Outpost** | Eikthyr | Farmer, Fisher, Miner, Tanner, Blacksmith, Herder | Tavern, Blacksmith, Smelter, Tannery, Farm | 6 | 60 m |
| **Homestead** | the Elder | Brewer, Trader, Steward, Guard | Brewery, Market, Dock, Guardhouse | 9 | 80 m |
| **Hamlet** | Bonemass | Priest, Bard | Religious site | 12 | 100 m |
| **Settlement** | Moder | | | 15 | 115 m |
| **Village** | Yagluth | | | 18 | 130 m |
| **Town** | the Queen | | | 21 (+2 after Fader) | 150 m |

An Outpost also brings newcomers, evenings at the Tavern and cart trips to work camps. A Homestead brings ship trips,
crypt runs, guard patrols and the first trader, and each tier after it one more trader, up to five.

**Raising it.** The settlement panel's **Overview** shows the tier and a checklist for the next one, each line green
when done:

- **Outpost:** Eikthyr beaten, beds for 4 in Houses, 3 villagers at work.
- **Homestead:** the Elder beaten, a Tavern, a Blacksmith with a forge, 6 at work, the settlement 60% happy.
- **Hamlet:** Bonemass beaten, a Market with a trader at work, a Guardhouse with 2 guards, 10 at work.
- **Settlement:** Moder beaten, a Religious site with a Priest, a Bard at work, 12 at work, 65% happy.
- **Village:** Yagluth beaten, 3 traders and 3 guards at work, a Dock, 14 at work.
- **Town:** the Queen beaten, 4 guards at work, 16 at work, 75% happy.

When every line is green, press **Raise to …** on the card. Whatever is still locked is greyed out with "Opens at …".
Hiring is never limited, but sending a villager to work past the tier's limit is refused. With `SettlementTiers` off,
every settlement works as a Town with no worker limit.

### Jobs

Each worker has a main job and can have a second and a third. With more than one, they work on whatever the
settlement is shortest of. When a worker has nothing to do, their hover text says exactly why, for example "needs a
pickaxe of tier 2 or better" or "no Coal in the chests for the Smelter".

| Job | What they do |
|---|---|
| **Woodcutter** | Fells trees, splits logs and stumps, replants saplings (needs an axe) |
| **Miner** | Goes on trips to your work camps by ship or cart and brings back ore; with no camp, mines around the settlement (needs a pickaxe that can break the ore) |
| **Gatherer** | Picks berries, mushrooms, flax, stones and the like; with a pickaxe, breaks plain rocks for stone |
| **Farmer** | Tills, plants, harvests and replants fields |
| **Hunter** | Hunts wild animals, picks up everything they drop, and brings back meat and hides |
| **Fisher** | Fishes with a rod and bait, off a Dock or from the shore |
| **Herder** | Feeds your tamed animals so they breed, butchers the extra ones and collects eggs |
| **Cook** | Cooks on stations and ovens, makes cauldron meals and bakes, and lays out feasts |
| **Brewer** | Makes mead bases, fills fermenters and taps them |
| **Blacksmith** | Keeps smelters, kilns, furnaces and lights fed; at the forges makes metal tools, weapons and armor, mends workers' gear once it's broken and upgrades it (the worker comes to the forge for both), keeps the armory stocked and recycles old pieces |
| **Tanner** | The same at the workbench: leather, troll and fur armor, capes, bows, clubs and wooden shields. Covers the Blacksmith's work when there's no Blacksmith, and the other way round |
| **Trader** | Runs a shop for you and other players (see [Traders](#traders)) |
| **Guard** | Patrols, keeps the lights lit and fights off attackers. With no route set, walks the settlement's outskirts |
| **Steward** | Heals hurt residents and helps the knocked-out up; pays wages; repairs buildings; gathers stray coins; trains residents of a lower level; warns at dusk if a raid may come |
| **Priest** | Keeps the Religious site lit; blesses you once a day (while blessed you lose no skills when you die); leads a gathering every third morning; raises the settlement's fallen for free at the dusk rite |
| **Bard** | By day brings residents what they asked for, and brings crafters the materials they keep running out of; in the evening plays the game's music at the Tavern, which gives everyone within 15 m extra comfort. **Songs** picks any track of the soundtrack |

Workers take tools, fuel and materials from the settlement's chests and put what they make back. A villager who needs
something (a tool, armor, a meal, a mead) fetches it from a chest, or a Bard brings it. The Blacksmith or Tanner makes
gear someone asked for only when no chest has one.

### Buildings

A **building sign** (Hammer → Misc) turns the roofed building around it into one of these:

| Sign | What it's for |
|---|---|
| **House** | Beds and chests for villagers to live in |
| **Tavern** | Where cooks work, and where everyone eats and gathers in the evening |
| **Storehouse** | Main storage, with the settlement's stock targets |
| **Blacksmith** | Where the blacksmith works the forges, with the armory and a pickup chest for gear made for villagers |
| **Tannery** | Where the tanner works the workbench |
| **Smelter** | Where smelters, kilns and furnaces are fed |
| **Brewery** | Where brewers work |
| **Farm** | Where farmers store their harvest |
| **Market** | Where the trader works; its chests are the treasury |
| **Guardhouse** | Beds for guards; set their patrol routes here |
| **Dock** | A dock out over the water (no roof needed): fishers fish off it, miners sail from it |
| **Religious site** | Where the Priest works (no roof needed). Choose **Nordic shrine** or **Church**. Residents heal twice as fast inside it |

Hang the sign on a wall, post or floor. It traces every piece connected to that one, up to 12, 24 or 40 m from the
sign (**Small**, **Medium**, **Large**). If the tracing gets it wrong, press **Draw** in the sign's window and click
corners on the map to add to its area. Without any signs, villagers simply use every chest in the settlement.

**E** on a sign opens its window: the building's role, name, size and outline, its chests and beds and who lives there,
and its list:

- **Tavern menu:** every food a cook can make. Tick one to keep 20 made.
- **Armory** (Blacksmith): every piece of gear you know how to make. Tick one to keep 3 in the Blacksmith's chests.
  The smiths only make it while the chests keep at least 10 of every material it takes, so the armory never uses your
  last iron. Villagers whose armor is weaker than an armory piece fetch it themselves.
- **Brewery meads:** tick a mead to keep 10 brewed. With nothing ticked, the brewer keeps every mead topped up.
- **Market goods:** tick what the trader may sell to other players from the settlement's chests, and how many to
  keep back.
- **Storehouse stock targets**, such as `Wood:200, Stone:100`. Workers with more than one job work towards these.

**Beds where they work.** A bed in a work building is kept for the people who work there: smiths in the Blacksmith,
a cook in the Tavern, farmers and herders in the Farm, traders and stewards in the Market. Everyone else sleeps in a
House.

**Chest labels.** Use an item on a settlement chest to label it for that item (up to four labels; the same item again
takes the label off). Workers store that item there first and put nothing else in it. **Shift+E** on a chest keeps it
for you: workers neither take from it nor store in it, and only you can share it again. Behind another player's ward you
can change neither.

### Fields, pens and forests

Markers (Hammer → Misc) keep a job inside an area. The settlement panel's **Zones** tab shows them on a map and lets
you move, resize or pause each one.

- **Field gate** (4 wood): fence in a patch of ground and put the gate in the fence. Farmers plant and harvest
  everything fenced in behind it, whatever its shape. Fences, stakes, walls and the side of a house all count as fence.
  Use a seed on the gate to choose the crop, or **Shift+E** to let the farmer choose. The gate's hover text says how
  big the field is, or why there isn't one (usually a gap in the fence). Farmers plant more at a time as they level.
- **Pen gate:** works the same way for a herder's animals. A herder keeps each kind of animal between 2 and 10, feeds
  them so they breed, and butchers the extra ones (boar, lox, hens and asksvin, never wolves). Butchering needs a
  butcher knife in a chest.
- **Forest marker:** woodcutters cut, clear and replant inside it, even past the settlement's edge.
- **Fishing marker:** where fishers fish.

### Work camps and trips

Metal is rarely near home, so workers go out for it.

1. **Build a Work camp** (Hammer → Misc, 10 wood and 4 stone) anywhere near what you want: ore deposits, trees, plants
   that grow back, or animals. Its window (**E**) shows what it found and how much is ready, which kinds of work it
   serves, and lets you leave any item out.
2. **Give them a way there:** a **cart** inside the settlement (from Outpost), or a **karve or longship** moored at your
   **Dock** (from Homestead). A cart takes one worker; a karve two, a longship four.
3. **They go.** Miners go whenever a camp has ore their pickaxe can break. Woodcutters, gatherers and hunters go when
   there's nothing to do at home. A ship waits up to 3 minutes for the rest of its crew. Trips take 30 minutes, even
   while nobody is near, and until they're back a worker can't be called or given another order. Visit the camp
   meanwhile and you'll find them at work on it.
4. **They come back** with about 41 ore by cart or 77 by ship per miner (more at higher levels) and carry it to the
   chests. Ore deposits and trees are used up, so a camp runs dry in the end. Plants and animals come back over time.

Hunting on the Plains and later needs guards along, and a poorly armoured hunter brings back less and comes home hurt.

**Crypts.** A work camp in front of a sunken crypt brings back 200 scrap iron per miner a trip, and the crypt never
runs out. A crypt run needs 2 guards at work, wearing bronze or better, to go along.

### Daily life and happiness

Workers start at dawn, stop at dusk, gather at the Tavern in the evening and sleep in their own bed at night. They
take shelter from heavy rain, and greet you by name when you come near (more below). A worker with nothing to do rests in the
Tavern and looks for work again every 30 to 60 seconds. They carry what they've gathered to the chests when their pack
is full, when they run out of work, or twice a day.

**Needs.** Food from the chests, clothes and a bed from the start; a chest of their own from Outpost; a daily mead
and pay from Homestead; guards and music from Hamlet; a priest from Settlement. Needs that are met keep workers
**happy**, and happy workers work harder. Unhappy ones take breaks. Workers learn from their work at 125% of the usual
rate with every need met that their settlement's tier asks for, and at 25% with none. Wages are off unless you set
`DailyWage`.

**Moods.** Workers remember things for a while, and each lifts or lowers their happiness until it fades: a feast,
news the Bard brought, a quest done, a friend who fell, a raid, a level reached, being knocked out, the settlement
growing.

**Feasts.** Every 7 days, and after a boss falls, the cook makes one of the game's feasts and lays it on a table in
the Tavern. That evening everyone eats from it and stays cheered for three days.

**Friends and rivals.** Working side by side, sparring, evenings at the same fire and fights together make friends,
shaped by their traits. Friends sit and take breaks together, help each other in a fight and grieve when one falls.
Rivals argue in the Tavern and sleep in other Houses.

**Moving on.** A worker who stays very unhappy for 2 days tells you they're thinking of leaving, and why. If nothing is
better a day later, they put everything they carry in the settlement's chests and leave for good (`UnhappyLeave`).

**Evenings.** Each villager picks a pastime by their traits: toasting round the fire (the others drink to it), sparring
at a training dummy or with each other, stories told a line at a time (some from the settlement's saga) while the
circle laughs and heckles, dancing to the Bard, or a quiet evening at the Tavern.

**Talk.** Villagers near each other talk, two or three at a time, about the latest news of the settlement, the weather,
their work and each other. What they say depends on their traits, jobs, mood and friendships; rivals only snipe. With
time on their hands they stop and face each other; at work they talk over it; passing by they swap a word. They also
mutter to themselves, and stretch, flex, count or shiver while they stand about. Only one voice at a time within
earshot, and only when you're near enough to hear.

**Reactions.** They turn to you when they greet you, and some call after you when you leave. They remark on a level reached, a
friend knocked out or helped up, a kill, the end of a fight, a fallen boss, your orders, the weather turning, morning
and the end of the day. Make an emote at them and they answer it in their own way: wave, toast, dance, or challenge them.
Companions talk on the road, and speak up at a new biome, nightfall, a boss, or when you're badly hurt.

All of it is under **04 - Settlement** in the settings: `Liveliness` (how much small talk), `ChatterSeconds`, `Chatter`,
`Greetings`, `Reactions`, `AnswerEmotes`, `CompanionBanter`, `Fidgets` and `SocialPause` (whether they stop to talk).

**Newcomers.** A settlement with a free bed in a House, at least 30 food in its chests and villagers who are 70% happy
on average draws strangers, at most one a day. One waits by the stone: **E** lets them stay, for free, **Shift+E**
sends them away.

**Saga and bynames.** The panel's **Saga** tab keeps what happened: raids, the fallen, quests, levels, newcomers and
bosses. Villagers earn a **byname**: **the Unbroken** after standing through 3 raids, **the Slayer** after 100 kills,
or their job's own after 3 hours at it (the Woodsman, the Delver, the Smith…).

### The settlement panel (Shift+Y)

| Tab | What's on it |
|---|---|
| **Overview** | The tier and its checklist; who's in bed, hurt, hungry or idle; problems that need a look; the raid alarm; the Range slider; coins |
| **Villagers** | One line per resident: health, job and level, and what needs you; buttons for their job, bed and patrols; **Raise** for the fallen |
| **Stock** | Stock targets against what the chests hold, and each building's list |
| **Buildings** | Every building with its role, pieces, chests, beds and who lives there |
| **Requests** | What workers want from the smiths, the cook and the brewer |
| **Zones** | A map of markers and building areas |
| **Saga** | What has happened there, and the bynames earned |

### Raids and danger

When a raid comes, or you sound the alarm from the panel, workers run for cover and guards head for the trouble. A
worker who meets an enemy outside a raid shouts for the guards and runs to the nearest one.

### While you're away

On a dedicated server, settlements keep running while nobody is near: villagers work, eat and sleep around the clock
(up to 4 settlements, `KeepLoadedMax`). Raids only start near players, so nothing attacks an empty settlement. With
nobody online at all they rest, because the world's clock stands still then. The server needs only Villagers for this,
no networking mod.

In single player, or on a world you host, a settlement runs only while you're nearby, unless you turn on
`KeepLoadedHost` (it costs frame rate). When you come back, it catches up on up to 3 days of work and tells you what
was made and eaten.

---

## Levels, paths and traits

### Levels

Each villager has a level from 1 to 20, and every level is worth 5 points in every skill. A level 1 villager fights
and works like a beginner, a level 20 like a master. They learn by landing hits, by kills (more for bigger and starred
creatures), by working, from the quest board, and from a Steward's training. Wanderers further from the Meadows start
at a higher level with better gear.

Each level takes more than the last: 400 experience from level 1 to 2, and 21,300 from 19 to 20. How far they learn at
full pace depends on the bosses your world has beaten. Past that they still learn, at a quarter of the pace.

| Bosses beaten | Workers learn in full to | Companions learn in full to |
|---|---|---|
| none | 3 | 5 |
| Eikthyr | 6 | 10 |
| the Elder | 9 | 15 |
| Bonemass | 12 | 20 |
| Moder | 15 | 20 |
| Yagluth | 18 | 20 |
| the Queen | 20 | 20 |

**Companions** learn twice as fast from fighting. When a boss dies, every companion within 40 m gains about a level
at the boss's level. The first kill pays in full and each one after a little over a quarter, so farming one boss
soon stops paying.

**As they level**, swings and spells cost less, crafting is faster and they run a little faster. At levels 5, 10, 15
and 20 they pick up perks:

- **Level 5, Guard up:** a block gives back stamina.
- **Level 10, Ambush:** sneak attacks from behind hit harder.
- **Level 15, Riposte:** the next hit within 2 seconds of a parry lands 25% harder.
- **Level 20, Seasoned:** swings and drawing a bow cost half the stamina.

Each job has its own: woodcutters, miners, farmers, gatherers and hunters bring home more; cooks, smiths, tanners and
brewers sometimes make two or save materials; fishers sometimes land a second fish; herders get more from butchering.

**Prestige.** At level 20, a **Prestige** button appears on their window. It takes them back to level 5, every boss
pays them in full once more, and in return they either keep one of their paths for good or swap one trait. Each
prestige needs a bigger settlement: a Hamlet, then a Settlement, a Village and a Town. Their prestiges show after
their name (I to IV).

### Combat paths

A villager whose fighting role you chose by hand (not Auto) picks a path for that role at level 7 and a second at
level 14, in **Paths** (the helmet button in their window, lit while a pick is open). Picks are for good.

| Role | Paths |
|---|---|
| **Melee** | **Berserker** fights on to 10% health and hits harder as health falls. **Duelist** stays on one enemy and parries more. **Skirmisher** rolls twice as often and hits harder after a roll. **Brawler** sweeps wide among two or more enemies |
| **Tank** | **Bulwark** blocks almost everything for 25% less stamina. **Vanguard** meets enemies further out and takes less above half health. **Protector** blocks for friends within 6 m. **Holdfast** takes 25% less damage when low and gets up by itself once a fight |
| **Archer** | **Sharpshooter** shoots from further and harder at range. **Ranger** steps aside after shots. **Bowfighter** keeps the bow up close. **Spotter** marks its target, which everyone hits 10% harder |
| **Mage** | **Stormcaller** aims at packs. **Frostbinder** holds its ground. **Battlemage** fights from 6 m. **Spellguard** shields a hurt friend every 20 seconds |
| **Healer** | **Medic** heals from 30 m. **Warder** casts its support staff more often. **Reviver** goes to knocked-out friends first and helps them up in 1 second, at 50% health. **Apothecary** gives stamina and eitr meads too, a quarter of them not used up |

### Traits

Each villager has three personality traits, shown on their hover text and in their window. A villager never has two
that cancel out, and keeps them through death.

| Trait | Opposite |
|---|---|
| **Strong:** hits 15% harder | **Weak:** hits 15% softer, tires faster |
| **Tough:** 15% more health | **Frail:** 15% less health |
| **Nimble:** moves faster, dodges more | **Clumsy:** slower, dodges less |
| **Confident:** fights on down to 12% health | **Nervous:** backs off at 40% |
| **Hardworking:** short breaks, tires less at work | **Lazy:** idle spells every few minutes |
| **Patient:** slow to get unhappy | **Impatient:** quick to get unhappy |
| **Sociable:** happiest with company | **Loner:** happiest alone |
| **Cheerful:** lifts the mood nearby | **Grumpy:** brings it down |
| **Thrifty:** asks a quarter less in wages | **Greedy:** a quarter more, and strikes sooner when unpaid |
| **Early riser:** works and sleeps an hour earlier | **Night owl:** an hour later |
| **Sharp-eyed:** spots enemies and loose items further off | **Short-sighted:** nearer |
| **Light eater:** food lasts 30% longer | **Glutton:** 30% shorter |
| **Teetotal:** needs no daily mead | **Heavy drinker:** needs two, and is happier for them |
| **Light sleeper:** wakes at the first sign of danger | **Heavy sleeper:** sleeps through alarms, wakes happier |

Four have no opposite: **Curious** (learns faster from work), **Intelligent** (learns faster from everything),
**Mentor** (villagers nearby learn 15% faster) and **Protective** (goes for whatever hits a villager nearby, and hits
it harder).

---

## Traders

A Trader works at the settlement's Market during the day. **E** opens the trade window, for you and for any other
player. Each trader sells goods from one biome; their owner can change it with the **Biome** button (from the next
day). Only goods you've found yourself are for sale, until that biome's boss is beaten. Coins you pay are gone, as
with Haldor and Hildir. In the evening and at night the shop is shut, and **E** on your own trader opens their window
instead.

**Buying.** Pick an item and press **Buy**. Items you can't afford are greyed out, and the item of the week is in
yellow.

**Selling.** The coin button switches to what you carry that they buy. Pick an item, set how many with **−** and
**+** (**Shift** for all they'll take) and press **Sell**.
- Traders pay **30%** of an item's value. Part of a coin is kept towards your next sale.
- Anything worth less than one coin is bought **ten at a time**.
- Each one you sell lowers that item's price, to nothing after 500. The price comes back over 10 days, about 50
  sales' worth a day.
- **Trophies** pay by biome and rarity: a troll's is worth far more than a greydwarf's.
- **Valuables** (amber, rubies, necklaces) pay their full game value.

**How prices are worked out.** Every price comes from the game itself, so it stays right when other mods change it:
- A raw material is worth its biome's value (Meadows 1, Black Forest 2, Swamp and Ocean 4, Mountain 7, Plains 10,
  Mistlands 14, Ashlands 20, Deep North 25) times its kind: bulk ×0.5, common ×1, uncommon ×3, ore ×4, rare ×15.
- Anything made is worth what goes into it ×1.33, divided by how many come out, the cheapest way to make it. That
  counts recipes, smelters (with their fuel), cooking stations and fermenters, as the game has them now. If a mod such
  as Wacky's Database makes a recipe give two bronze instead of one, bronze costs half as much.
- Meads are never cheaper than their biome's value ×8. Boss trophies and a few rare items have fixed prices.
- Items from other mods are priced the same way and sold in the biome of what they're made from. Items whose recipes
  are all switched off aren't sold.

A Homestead has one trader, and each tier after it one more, up to five at a Town. Everything above (biome values,
kinds, trophy rarities, what each biome sells and the shares) is in `villagers.traders.yaml`.

---

## The quest board

A **Quest board** (Hammer → Misc, 10 wood, near a workbench) inside a settlement gives every player **their own
quests**. Press **E** to read it. The side of the board you stand at opens one of its two tabs.

- **Official** (the front): three new quests a day, up to twelve, from the biome of the last boss you beat and the next
  one. **Hunts** ask you to kill a number of a creature (kills count from when you take it); **Trophies** ask you to
  hand some in. Each pays coins by its biome and size, from 10 for a small Meadows hunt to 400 in the Deep North, and
  cheers every worker in the settlement a little.
- **Villagers** (the back): while a Steward works in the settlement, each worker above level 10 asks for one quest a
  day. Finishing it cheers up that worker and teaches them a lot, from 100 experience for a Meadows quest to 4,000
  for the Deep North. It isn't slowed by the boss limit, so it's how workers keep growing.

**Take** starts a quest, **Hand in** or **Hand over** finishes it, and **Abandon** (click twice) gives it up for half
the cheer it would have given. Each player's quests are kept on their character, so friends never spoil each other's.

---

## Looks and outfits

Each job has its own look over the villager's real gear, so you can tell the smith from the farmer at a glance.
Guards and companions show their real gear, and so does anyone in a fight.

**Looks** (at the top of a villager's full window, **More**) changes how one villager looks:
- **Helmet, chest, legs and cape:** arrows step through their job's look, their real gear, and every piece you've
  found or bought, including Hildir's clothes. A small preview shows the villager as you change them.
- **Colour:** cloth and leather pieces take a colour from a palette of 12 dyes in 5 shades.
- **Hair, beard, hair and skin colour**, the cape's style and their shield's style.

Looks are saved on the villager, seen by every player and kept through death. Armor always protects according to what
they actually wear. Job looks are set in `villagers.looks.yaml`.

---

## Multiplayer

- Everyone needs the same version of Villagers, and so does a dedicated server.
- Your villagers take orders only from you. Anyone can look at them and use the settlement panel.
- Villagers are run by whichever nearby player's game is best placed, or by the server, and move between them as you
  all move about. A player who'd rather their PC didn't run villagers can set `RunVillagersOnThisPC = false`.
- A dedicated server runs the settlements nobody is near (`KeepLoadedServer`). Villagers near a player are run by the
  players' games.
- Companions stand up for other players too, after you and your own villagers: they go after what's attacking another
  player or a villager another player hired, healers give them meads, tanks pull enemies off them, and anything latched
  onto them is pulled off. Companions of different players see whom the others are fighting, so they spread out round
  an enemy together.
- On a dedicated server, the server's settings and its trader, hiring and looks files are used for everyone.

---

## Works with other mods

- **Wacky's Database** and other mods that change recipes: trader prices follow the recipes as they are in the game.
- **Epic Loot:** its fighting enchantments work on villagers' gear, with Epic Loot's own numbers (Epic Loot itself only
  applies them to players): added and modified weapon damage, resistances (with Epic Loot's caps), block power and
  parry, life steal and life gain on hit, increased health, health regen and movement speed, besides armor %,
  durability and Indestructible. Villagers pick weapons and shields counting them. Player-only enchantments (eitr,
  adrenaline, stamina costs, carry weight, the legendary powers) do nothing on a villager. `EpicLootEffects` turns
  this off and `EpicLootStrength` scales it.
- **Azumatt's Extended Player Inventory:** decides which villager slot a ring, belt or trinket goes in, and adds
  quick slots.
- **Better Archery:** companions' arrows get the same speed, drop and accuracy as yours.
- **Seasons:** farmers switch to their second job for the winter, and no farmer plants a crop winter would kill.
- **Azumatt's Recycle_N_Reclaim:** the blacksmith recycles old armory pieces at that mod's rates.
- **RustyMods' Useful Paths:** villagers get the same speed on paths that it gives players.
- **Oris Networking** (or **Fire's Ghetto Networking**, which it forks): villagers stay out of its server ownership and
  creature balancing, so only Villagers decides which game runs them. With its Server-Side Simulation on, kept
  settlements go through its keep-alive. If its frame or memory guard refuses a settlement, or it leaves one to a player
  who isn't close enough to load all of it, Villagers loads that one itself.
  With Server-Side Simulation off, it's networking only and Villagers loads kept settlements itself.
- **Valheim Community Patch:** the server turns off its Zone Diff Removal for the session once it keeps a settlement
  loaded itself, since that fix could unload it (`KeepLoadedVcp`).
- **Configuration Manager:** change any setting in the game (F1).

Weapons, armor and food from other mods are used like the game's own: villagers sort them by their item data.

---

## Settings

The config files are in `BepInEx/config/`:

| File | What's in it |
|---|---|
| `villagers.valheim.cfg` | Almost everything: prices, health, jobs, combat, keys, needs, traits, the quest board. Each setting is explained in the file |
| `villagers.hiring.yaml` | Wanderers by biome: where they spawn, their level, gear, food, price and errands |
| `villagers.traders.yaml` | What traders sell and buy, by biome, and how prices are worked out |
| `villagers.looks.yaml` | Each job's look |

The `.yaml` files are written with their defaults the first time you start the game, and changes to them are picked
up within a few seconds. Delete one to get the defaults back.

Settings players often look for:

| Setting | Default | Effect |
|---|---|---|
| `MaxFollowers` | 4 | Companions at once |
| `SettlementTiers` | on | Settlements grow from Camp to Town. Off: every settlement is a Town with no worker limit |
| `TierWorkerCaps` / `TierRanges` | 3…21 / 40…150 | Workers and the largest range for each tier, Camp to Town |
| `PaidRaising` / `RaiseCostShare` | on / 0.5 | The dead wait to be raised at the stone for this share of their hire price |
| `DownSeconds` / `ReviveHealth` | 90 / 0.25 | How long a knocked-out villager can lie there, and the health they get up with |
| `DailyWage` | 0 | Wages per game day (0: no wages) |
| `TraitsOn` / `NeedsOn` | on | Traits, and needs with happiness |
| `UnhappyLeave` / `Friendships` | on / on | Unhappy workers can leave; friendships and rivalries |
| `FeastEveryDays` | 7 | Days between feasts |
| `RetreatSeconds` / `RetreatCooldown` | 8 / 60 | How long a hurt companion backs off, and how often |
| `ArmorScale` | 1 | Lower it if geared villagers are too hard to kill |
| `KeepLoadedServer` / `KeepLoadedHost` | on / off | Settlements keep running with nobody near, on a dedicated server / on your own game |
| `PerformanceMode` | High | How much of your PC's time villagers use: Low, Balanced or High |
| `WayGraph` | on | Long trips and trips to another floor are planned on a graph of doors, stairs, ladders and settlement stones and signs, keeping off doors closed to villagers |
| `DungeonWays` | on | In crypts and caves, villagers can find their way along the ground you and they have walked there, where their walking map has no way |
| `DungeonMainFloor` | on | In a dungeon, companions go straight past the entrance to the main floor |
| `HuginTips` | on | The raven's first-time explanations |

**Keys** are under `02 - Keys`: `CompanionMenuKey` (Y), `PanelKey` (Shift+Y), `PointKey` (Shift+V), `RecallKey`
(Shift+G), `RosterKey` (Shift+O) and `CloseWindowsKey` (Esc). **E** and **Shift+E** are the game's own Use key.

**PerformanceMode** is set on each PC. **High**, the default, makes companions react fastest and workers
waste the least time between tasks. **Balanced** asks less of your PC. **Low** does about half as much as Balanced, for
weak PCs and busy servers.

---

## Console commands

Open the console with F5, or use the tools button at the top of the settlement panel.

| Command | What it does |
|---|---|
| `vlg_keeploaded on/off` | Keeps the settlement you stand in running while you're away |
| `vlg_panels_reset` | Puts every Villagers window back where it started |
| `vlg_spawn 3` | Spawns three wanderers next to you (host or admin) |
| `vlg_level 10` | Sets the level of the villager you look at (host or admin) |

---

## Reporting problems

Send what you did, what you expected and what the villager did instead, with `BepInEx/LogOutput.log` from that
session. For a job problem, the **Job now** tab in the villager's panel says what they're doing, what they're waiting
for and what went wrong lately.

---

## Credits

An original mod. Some ideas came from other mods, but all the code here is its own:

- **Offline Companions Reborn** (MIT): pointing, idle life, the window layer, game rules for gear, and several
  fighting ideas.
- **VillagePlebs** (MIT): requests and upgrades.
- **Innangard:** stances.
- **Vikings for Hire:** traits, needs, the quest board, doors, Do as I do.
- **Azumatt's Extended Player Inventory:** an optional link for extra quick slots and gear slot categories.
