# Villagers

Hire wandering Vikings, take them adventuring with you, or settle them down to chop, mine, farm, cook, smith and
trade in a village of your own.

- **Hire wanderers** you meet in every biome, each with a level, three personality traits and an errand.
- **Take up to three followers** into a fight. They block, parry, dodge, fight to the weapon in their hand and play a
  role: melee, tank, archer, mage or healer.
- **Order them about** with a companion wheel, by pointing at things, and with party cards that show how each one is
  doing.
- **Build a settlement** where they work 16 jobs, from woodcutter and miner to cook, blacksmith, tanner, trader, guard, priest and bard,
  living by day and night in houses, taverns and smithies you mark out.
- **Watch it grow** from a Camp through Outpost, Homestead, Hamlet, Settlement and Village to a Town as you beat the bosses: each tier opens new jobs,
  buildings and room for more workers. Newcomers ask to join, villagers earn bynames, and the settlement keeps a saga
  of what happened there.

Works in single player and multiplayer.

---

## Installing

Villagers needs **BepInEx** and **Jötunn** (2.30 or later). With a mod manager (Gale, r2modman, Thunderstore), install
Villagers and they come with it. By hand, put `Villagers.dll` in `BepInEx/plugins/Villagers/`.

In multiplayer, everyone who joins, and a dedicated server, needs Villagers too, with the same first two version
numbers (0.124.1 and 0.124.2 play together, 0.123 and 0.124 don't). The game says so when you try to join.

---

## Getting started

1. **Find a wanderer.** Wanderers turn up now and then in every biome, one at a time, and they're rare. Hover over one
   to see their name, level, traits and price.
2. **Hire them.** Press **E** with enough coins: 500 in the Meadows, and 500 more for each biome further out. Every
   wanderer also has an **errand**, shown when you hover over them: kill some creatures ("kill 10 Greydwarfs",
   **Shift+E** to take it on), or bring a trophy (use it on them from your hotbar; it's used up). Do it first and
   they come for half the price.
3. **Kit them out.** Press **E** on your villager to open their window: their pack, with what they wear under it and
   their settings beside it. Give them a weapon, armor and **three good foods**. Like you, they get their health from food, and without it they go down fast. They equip the best gear
   they carry on their own.
4. **Take them with you.** A new hire joins your party and follows you. **Shift+E** on them lets them leave your party
   or brings them back into it.
5. **Build a settlement.** Put up a **Settlement stone** (Hammer → Misc, 10 stone, near a workbench). Its area is a
   circle 60 m out from the stone; move the **Range** slider in its panel to change it. Add a few chests inside it.
6. **Put them to work.** Bring them inside the circle and press **Shift+E**: they leave your party and start work.
   Press **E** on them and pick a job in their panel. Give them the right tool: an axe for a woodcutter, a pickaxe for
   a miner.

From there the settlement panel (**Shift+Y**) shows how everyone is doing.

---

## Controls

Your own villager needs just two keys: **E** opens their panel and **Shift+E** brings them into your party or lets
them go. Everything else you tell one villager is in that panel. The other keys are **Shift** plus a letter, so they
don't clash with other mods, and can be changed in the config under `[02 - Keys]`.

| Key | Where | What it does |
|---|---|---|
| **E** | a wanderer | Hire them for coins |
| **Shift+E** | a wanderer | Take on their "kill" errand |
| **E** | your villager | **Their panel** (see below) |
| **Shift+E** | your villager | Join your party (they follow you), or leave it (they work if they stand in a settlement's area, else wait) |
| **E** | a trader (yours too) / someone else's steward | Their shop (yours has **Their panel** in it) / have your gear repaired |
| **Shift+G** | anywhere | Call your followers to you, and out of a fight |
| **Y** (hold, or tap and click) | anywhere | **Companion wheel**: orders for everyone with you |
| **Shift+V** | look at something | **Point order** (see [Pointing](#pointing-shiftv)) |
| **Shift+Y** | in a settlement | **Settlement panel** (or **E** on the settlement stone) |
| **Shift+O** | anywhere | List of all your villagers, wherever they are (**Open** shows the panel of one near you) |
| **E** | a quest board | Read the board: take, hand in and abandon quests |

### A villager's panel (E)

**E** on one of your villagers (a working trader: **Their panel** in their shop) opens their own window, beside
your inventory where a chest's would be. Their name is at the top: point at it for their level, what they're doing,
their health, role and weapon. Their pack (four rows of eight) is in the middle, with what they wear and their quick slots under it (each
slot named in its corner, as your own equipment is), and their settings on the left. Move items between your
inventory and their pack as you would with a chest. To have them wear something, put it in a gear slot; right-click
a worn item to put it back in their pack. A food or mead in a quick slot is one they use first.

Their settings:

- **At the top:** Follow me, Wait here and Work here, and **More**, their full panel with gear choices, food, pay and
  needs, and the work they've done.
- **While they're in your party:** their stance, their fighting role, the formation of everyone following you, and
  three switches: **Drink meads on their own**, **Throw their spear** and **Catch up when left behind**. Then Drink a
  healing mead, Stop attacking and, when they're knocked out, Help up.
- **While they work:** **Job**, **2nd job** and **3rd job** (each shows the job's picture; click it to choose from
  every job), their fighting role, **Bed** (then
  **E** on a bed in a House or where they work, or a seat for a trader), and for a guard their **Shift** and patrol
  **Route** (then **E** on up to 12 lights in order, which they wait beside, within 3 m, and **E** on the guard or the Guardhouse sign; **Esc** cancels; the Guardhouse sign's window has **Map route** too). A trader has **Open
  shop**, a steward **Repair my gear**, a priest **Ask for a blessing**, a bard **Songs**, and a blacksmith, cook or
  brewer **Requests**.

Drag the window by its background to move it. With `OnePanel` off, their pack opens in the game's chest window
instead, with their gear and settings beside it (moved with `GearViewOffsetX/Y` and `SettingsColumnOffsetX/Y`).

Your villagers are also pinned on your map, each with an icon for their job (or, for followers, their combat role).

Most buttons in the villager and settlement panels are pictures, and the windows keep their explanations out of
sight: point at a button, a name or a heading and what it is and does shows in the game's own tooltip box.

---

## Your villagers

**Levels and skills.** Each villager has a level from 1 to 20, and every level is worth 5 points in every skill. A
level 1 villager fights and works like a beginner, a level 20 like a master. They gain experience by landing hits,
by kills (more for bigger and starred creatures) and by working. Wanderers further from the Meadows start at a higher
level and carry better gear.

**How fast they level.** Each level takes more than the last: 400 experience from level 1 to 2, 7,600 from 10 to
11 and 21,300 from 19 to 20 (167,200 in all; `XpTable`). How far they learn in full depends on the bosses your world
has beaten; past that they still learn, at a quarter of the pace. The level hover on their panel shows where they are.

| Bosses beaten | Villagers at home, in full to | Companions, in full to |
|---|---|---|
| none | 3 | 5 |
| Eikthyr | 6 | 10 |
| the Elder | 9 | 15 |
| Bonemass | 12 | 20 |
| Moder | 15 | 20 |
| Yagluth | 18 | 20 |
| the Queen | 20 | 20 |

**Companions** (villagers following you) get twice the experience from fighting. When a boss dies, every companion
within 40 m gets a level's worth at the boss's level: Eikthyr what 3 to 4 takes, the Elder 6 to 7, Bonemass 9 to
10, Moder 12 to 13, Yagluth 15 to 16, the Queen 18 to 19, Fader 19 to 20. The first kill pays in full, each one after
28% of it, and a boss gives nothing to a companion past its band (Eikthyr 10, the Elder 15, the others 20): about ten
Bonemass fights take a companion from 19 to 20, and farming Eikthyr stops paying at 10. `vlg_xprate` in the console
shows how much each villager your game runs learns per in-game day.

**Prestige.** A villager at level 20 shows a **Prestige** button on their panel. Prestige takes them back to level 5
with no experience, every boss pays them in full once more, and in return they either **keep one of their paths for
good** (it counts at any level; two at most) or **swap one trait** for another that doesn't clash with the rest. The
first prestige needs their settlement to be a Hamlet, the second a Settlement, the third a Village and the last a Town
(a companion with no home uses the settlement you're standing in). Their prestiges show after their name (I to IV)
and stay through death.

Every level also adds a little, the way a player's skills do: by level 20 swings cost a third less stamina and staffs
a third less eitr, crafting takes 40% less time and running is 10% faster. At levels 5, 10, 15 and 20 they pick up
perks (the message when they level up names them):

- **Level 5, Guard up:** a block gives back 3 stamina, a parry 6.
- **Level 10, Ambush:** sneak attacks on a creature that hasn't noticed anyone, from behind, are 1.5 times bigger
  (2 times at level 20). Falls hurt half as much, and Healers cast their support staff a quarter more often.
- **Level 15, Riposte:** the next hit within 2 seconds of a parry lands 25% harder.
- **Level 20, Seasoned:** swings and drawing a bow cost half the stamina.

Each job has its own:

- **Woodcutter:** from level 5, 10% more wood stored (25% at level 20); from 10, a heavy chop now and then.
- **Miner:** from level 5, a heavy swing now and then; from 10, 10% to 25% more ore stored, and work camp trips by sea
  take 15% less time.
- **Farmer:** from level 10, 10% to 25% more harvest stored; from 15, 15% of plantings keep the seed.
- **Gatherer:** from level 10, 10% to 25% more stored.
- **Cook, Blacksmith, Tanner and Brewer:** from level 10, 10% to 25% of crafts come out doubled, or for gear (which
  doesn't stack) use up no materials; from 15, 15% of crafts keep back about 30% of the materials, always at least one.
- **Fisher:** from level 10, 10% to 25% of catches bring a second fish.
- **Hunter:** from level 15, 15% more stored.
- **Animal keeper:** from level 5, 15% more meat and hides from butchering.

`LevelSteadyGains`, `LevelMilestones` and `LevelRunSpeed` (in "10 - Needs, routine and levels") turn these off or
change the run speed.

**Combat paths (specialisations).** A villager with a fighting role chosen by hand (not Auto) picks a path for that
role at level 7 and a second at level 14, in **Paths** (the helmet button in their window's settings,
lit while a pick is open). Picks are for good, and each role keeps its own. Each path changes how they fight and
gives a bonus tied to that play:

- **Melee:** Berserker (fights on to 10% health, hits harder as health falls), Duelist (stays on one enemy, parries
  more, the hit after a parry lands hard), Skirmisher (rolls twice as often, hits harder after a roll), Brawler
  (wide secondary attack among 2 or more enemies, harder hits and stagger there).
- **Tank:** Bulwark (blocks 95% of swings for half the stamina), Vanguard (meets enemies further out, takes 30% less
  above half health), Protector (blocks for friends within 6 m, who take 30% less), Holdfast (blocks more and takes
  half damage below 30% health, gets up by itself once a fight).
- **Archer:** Sharpshooter (50% further, harder hits beyond 15 m), Ranger (steps aside after shots, harder hits on
  enemies after someone else), Bowfighter (keeps the bow up close, harder hits within 8 m), Spotter (its target
  becomes the group's, which everyone hits 20% harder).
- **Mage:** Stormcaller (aims at packs, harder and cheaper casts there), Frostbinder (holds its ground, harder hits
  and knock-back near friends), Battlemage (fights from 6 m, harder and cheaper casts there), Spellguard (casts a
  protection staff on a hurt friend every 20 s).
- **Healer:** Medic (meads below 70% health from 30 m, every 30 s, 20 more healing), Warder (support staff twice as
  often), Reviver (goes to knocked-out friends first, up at 75% health), Apothecary (stamina and eitr meads too, half
  of them not used up).

`Specialisations`, `SpecFirstLevel` and `SpecSecondLevel` (in "10 - Needs, routine and levels") turn them off or move
the levels. Paths need Smart combat and levels on.

**Traits.** Each villager has three personality traits, shown on their hover text and in their panel. A villager
never has two that cancel out, and keeps their traits after dying.

| Trait | Opposite |
|---|---|
| **Strong:** hits 15% harder | **Weak:** hits 15% softer, tires faster |
| **Tough:** 15% more health | **Frail:** 15% less health |
| **Nimble:** moves faster, dodges more | **Clumsy:** slower, dodges less |
| **Confident:** fights on down to 12% health | **Nervous:** backs off at 40% |
| **Hardworking:** short breaks, tires less at work | **Lazy:** takes idle spells every few minutes |
| **Patient:** slow to get unhappy | **Impatient:** quick to get unhappy |
| **Sociable:** happiest with company | **Loner:** happiest alone |
| **Cheerful:** lifts the mood nearby | **Grumpy:** brings it down |
| **Thrifty:** asks a quarter less in wages | **Greedy:** a quarter more, and strikes sooner when unpaid |
| **Early riser:** works and sleeps an hour earlier | **Night owl:** an hour later |
| **Sharp-eyed:** spots enemies and loose items further off | **Short-sighted:** nearer |
| **Light eater:** food lasts 30% longer | **Glutton:** 30% shorter |
| **Teetotal:** needs no daily mead | **Heavy drinker:** needs two, and is happier for them |
| **Light sleeper:** wakes at the first sign of danger | **Heavy sleeper:** sleeps through raid alarms, wakes happier |

And four without an opposite:
- **Curious:** learns faster from work.
- **Intelligent:** learns faster from everything.
- **Mentor:** villagers nearby learn 15% faster.
- **Protective:** goes for whatever hits a villager nearby, and hits it harder.

**Food and meads.** Villagers eat the foods in their pack and drink meads when they need them: healing when hurt,
resistance meads against the element hurting them. Their **quick slots** (beside the pack) mark foods and meads to use
first.

**Gear.** Villagers wear the best armor in their pack and hold the weapon that suits their role. In their full panel
(**More** beside their pack) you can fix any slot to one particular item. Weapons, tools, shields and armor wear down as yours do, and
broken gear is swapped for the next best.

**Gear slots.** What a villager wears sits in its own slot beside the pack: right and left hand, helmet, chest, legs,
back, utility and ammo, plus a **trinket**, a **ring** and a **belt**, all worn at once and each working as it does on
you (Megingjord's carry weight, a trinket's effect when their adrenaline fills in a fight). Belts and rings are sorted
by their name or what they do, trinkets by their type. The utility slot takes a Wisplight in the Mistlands, at night
or indoors.

To change what they wear, click an item (in their pack or yours), then a gear slot. Click a worn item to pick it up, or
right-click it to put it back in the pack. Taking something off puts it back in the pack (with a full pack, at their
feet). **Take all** leaves worn gear on them.

**Knocked out and death.** A villager whose health hits zero is **knocked out** first. They lie down for up to 90
seconds, and you or another villager can help them up with **E**. If nobody does, they die and drop a tombstone.
A villager who has died **waits to be raised**: open the settlement panel at the stone (the **Villagers** tab lists the
fallen in red) and press **Raise**, which costs half of what hiring someone from their biome costs, paid from the coins
you carry. A Priest at work raises everyone waiting for free at the next dusk rite. A follower with no settlement can be
raised at any settlement stone and stands up beside you. Once raised, they come back at their stone (or next to you),
then walk to their tombstone and take their things back. They keep their level, jobs, traits, wages and work log.
With **PaidRaising** off (section 38 of the config) they come back on their own after about 10 minutes, as before.

---

## Followers

Up to three villagers can follow you at once.

**Party cards.** While villagers follow you, a card for each shows at the left of the screen: their combat role's
icon, name and level, role and stance, whether they're fighting, backing off or knocked out, and their health and
stamina. Turn it off or move it with `FollowerHud`, `FollowerHudX` and `FollowerHudY`.

### Fighting

Followers fight like players. They combo, block, parry, roll out of the way, keep just out of reach, flank enemies
busy with you, and back off for a few seconds when badly hurt (to drink a healing mead if they carry one), then go back
in. They back off at most once a minute; in between they fight on, however hurt. When you hit something, your
followers go for it too.

**Roles** (in their panel, or on the wheel):

- **Auto:** the default. They play the role their gear suits: a staff and eitr food make a Mage, a support staff a
  Healer, a bow or crossbow with ammo an Archer, a tower shield a Tank, anything else Melee. Panels show "Auto (Archer)".
- **Melee:** up close with the best melee weapon.
- **Tank:** needs a shield; holds enemies' attention.
- **Archer:** needs a bow or crossbow and ammo. Draws the bow like you do.
- **Mage:** needs a staff and food that gives eitr.
- **Healer:** needs healing meads or a support staff; heals you and the others, and helps the knocked-out up. When
  you or another villager within 20 m drops below half health, it walks over and pours one of its meads straight into
  you: you get the mead's healing at once, but not its effect, so your own mead isn't put on cooldown and you can still
  drink one. It then waits 60 s before giving that same person another (`HealerMeadSeconds`). It picks the smallest
  mead that heals all you've lost, or its biggest. Its meads come from its own pack, never yours.

**Stances:** Normal, Aggressive, Defensive or Passive, set from the wheel or their panel.

**Weapons.** They fight to the weapon in hand:
- Spears and atgeirs keep their full reach (up to 3.5 m) and step back to it when an enemy gets in close.
- Atgeirs and two-handers swing at a wider arc, and an atgeir spins when two or more enemies are on it.
- Maces and swords sometimes open with their heavy, staggering blow, more often on an enemy behind a shield.
- Axes and two-handers save their power hit for a staggered enemy.
- Knives lunge in from just outside reach.
- A follower with a spear and another melee weapon throws the spear at an enemy it can't reach, or one that keeps 6 to
  20 m off, fights on with the other weapon, and picks the spear up afterwards.

Their weapon pick weighs the kind as well as the damage: a tank takes a one-handed weapon to go with its shield, and an
archer's backup weapon is one-handed if it can be. Weapons from other mods sort themselves by their item data. Turn
these off with `WeaponAwareCombat`, `SpearThrow` and `AutoRole`.

**Picking things up.** Followers pick up what drops near you (within 10 m of them, `FollowerPickupRange`) while
nothing needs fighting and their pack has room. Things you dropped yourself stay where they are. Turn it off with
`FollowersPickUp`.

**Archers and Better Archery.** With ishid4's Better Archery installed, its faster, heavier arrows only apply to
players. Followers' arrows get the same speed, drop and accuracy (`ArrowsLikeBetterArchery`), and every archer aims
by working out the arrow's drop and where a moving target will be when it lands.

**Their pack window** can be dragged by its background like the other panels, and it stays where you put it. Chests
you open keep the game's own place.

### The companion wheel (Y)

Hold it, point at a slice and let go, or tap it and click. Each slice shows a picture from the game; the name of the
slice you point at shows in the middle, and what it does on a strip under the wheel. Every slice has a fixed place, so
you can learn it by feel:

```
              Follow me
   More >          1          Stance >
         8                 2
 Break off  7    (middle)    3  Attack my target
         6                 4
  Work here        5         Formation >
              Wait here
```

- **Number keys 1 to 8** pick the slice in that place (the numbers are on the rim).
- **The middle** goes back a page, or closes the wheel. **Right-click** and **Backspace** go back too.
- **Look at one of your villagers** as you open it and their name shows in the middle: click it for orders just for
  them (Follow, Wait, Work here, Stance, Role, Open pack, a healing mead or Help up, Stop attacking).
- **More >** holds Gather around me, Call back and Do as I do (your followers copy your chopping, mining and picking on
  things nearby).
- **Stance >** Normal, Aggressive, Defensive or Passive. **Formation >** Auto, Wedge, Column, Ring or Spread out.
- A slice you can't use right now (Attack my target with nothing in your sights, Work here outside a settlement) stays
  in its place, greyed.

### Pointing (Shift+V)

Look at something within 40 m and press **Shift+V**:

| You point at | What happens |
|---|---|
| a creature | everyone with you attacks it |
| a chair or bench | the nearest villager goes and sits there |
| a chest you may open | everyone puts what they gathered in it (they keep their gear, food and coins) |
| a tree, log, stump, rock or ore vein | the two nearest followers chop or break it and pick up what drops |
| a door | it's closed to villagers (Shift+V again to open it to them again) |
| the ground | everyone walks there and waits |
| one of your villagers | the next order goes to them alone |

**Shift+G** brings anyone you sent off back to following you.

### Travel

Followers come with you through portals (as long as they don't carry anything a portal refuses) and dungeon doors, and
take a seat on your ship. When you run off from a fight, they drop it and come after you, unless they're about to
finish off a nearly dead enemy or you pointed them at it.

**Catching up.** A follower who falls more than 50 m behind for 2 seconds, or is 20 m behind and hasn't got any closer
for 5 seconds (stuck, or you're outrunning them), comes to a free spot near you: behind you if it can, out of water,
fire and walls, and away from enemies. They then run twice as fast for 10 seconds ("Catching up") without using
stamina. The numbers are under `08 - Followers, orders and travel` in the config.

**Pace.** Followers run at 130% of other villagers' speed (`FollowerSpeed`) and use no stamina running
(`FollowerFreeRunning`). When they catch up, or come when you call them, each has a place of their own: the first
about 10 m ahead of you and to the left (45°), the second ahead and to the right, the third a few metres behind and
to the left, the fourth behind and to the right. No message pops up when they do. They also react faster in a fight and take it to the enemy sooner
than workers do, and a spear they throw stays in their pack.

---

## Settlements

A **Settlement stone** marks out a village 60 m out from the stone. The **Range** slider on its panel's Overview
changes that stone's reach, from 15 m to 150 m (`SettlementRadiusMax`); the ring shows while you move it. A bigger
area gives villagers more to look through, so keep it to what the village needs. It's built with the hammer (Misc) near a workbench, for
10 stone: a marble post with a stone block on top and a torch that never goes out. Workers live, work and store things
inside it.

### Tiers

A new settlement is a **Camp**. Beating a boss lets you raise it, one tier at a time, and each tier opens more jobs,
building roles, workers and reach. A tier never goes down. With `SettlementTiers` off, every settlement works as a Town
with no worker limit.

| Tier | Raise it after | Jobs that open | Buildings that open | Workers | Range up to | Also opens |
|---|---|---|---|---|---|---|
| **Camp** | (where you start) | Woodcutter, Gatherer, Hunter, Cook | House, Storehouse | 3 | 40 m | |
| **Outpost** | Eikthyr | Farmer, Fisher, Miner, Tanner, Blacksmith, Herder | Tavern, Blacksmith, Smelter, Tannery, Farm | 6 | 60 m | Newcomers, evenings at the Tavern, cart trips to work camps |
| **Homestead** | The Elder | Brewer, Trader, Steward, Guard | Brewery, Market, Dock, Guardhouse | 9 | 80 m | Ship trips and crypt runs, patrol routes, the first trader |
| **Hamlet** | Bonemass | Priest, Bard | Religious site | 12 | 100 m | A second trader |
| **Settlement** | Moder | | | 15 | 115 m | A third trader |
| **Village** | Yagluth | | | 18 | 130 m | A fourth trader |
| **Town** | The Queen | | | 21, +2 once Fader is beaten | 150 m | A fifth trader |

**Raising it.** The settlement panel's **Overview** shows a card with the tier, workers at work of the limit, and a
checklist for the next tier, each line green when done:

- **Outpost:** Eikthyr beaten, beds for 4 in Houses, 3 villagers at work.
- **Homestead:** the Elder beaten, a Tavern, a Blacksmith with a forge in it, 6 at work, the settlement 60% happy on average.
- **Hamlet:** Bonemass beaten, a Market with a trader at work, a Guardhouse with 2 guards at work, 10 at work.
- **Settlement:** Moder beaten, a Religious site with a Priest at work, a Bard at work, 12 at work, 65% happy.
- **Village:** Yagluth beaten, 3 traders and 3 guards at work, a Dock, 14 at work.
- **Town:** the Queen beaten, 4 guards at work, 16 at work, 75% happy.

When every line is green, the stone's hover text says so and **Raise to …** on the card does it (the stone's builder or
anyone with villagers there). Workers cheer, and the saga notes it.

**What's locked** is greyed out with "Opens at …" on its hover: jobs in the job picker and a villager's panel, roles on a
building sign. Hiring is never limited, but sending a villager to **Work** past the tier's limit is refused, and anyone
over the limit (after a config change, say) waits near home instead. Settlements made before 0.120.0 start as a Camp.
Settings are under `04 - Settlement`.

### Jobs

Each worker has a main job and can have a second and third (in their
panel, or on the settlement panel). With more than one, they work on whatever the settlement is shortest of, measured
against its **stock targets**.

| Job | What they do |
|---|---|
| **Woodcutter** | Fells trees, splits logs and stumps, replants saplings (needs an axe) |
| **Miner** | Goes on expeditions to your work camps by ship or cart and comes back with ore; with no camp, mines rocks and ore around the settlement (needs a pickaxe of the right tier) |
| **Gatherer** | Picks berries, mushrooms, flax, stones and the like. Given a pickaxe of their own, also breaks plain rocks for stone |
| **Farmer** | Tills, plants, harvests and replants fields |
| **Hunter** | Hunts deer, boar and other wild animals, and brings back meat and hides |
| **Fisher** | Fishes with a rod and bait: off a Dock if the settlement has one, else from the shore |
| **Herder** | Feeds your tamed animals so they breed, butchers the extra ones and collects eggs |
| **Cook** | Cooks on stations and ovens, makes cauldron meals and bakes |
| **Brewer** | Makes mead bases, fills fermenters and taps them |
| **Blacksmith** | Keeps smelters, kilns, furnaces, hearths and lights fed; repairs and upgrades workers' gear; at the forges makes metal tools, weapons and armor, keeps the armory stocked and recycles old pieces |
| **Tanner** | The same work at the workbench: leather, troll and fur armor, capes, bows, clubs and wooden shields. Shares the Blacksmith building and its armory. With no Blacksmith in the settlement the Tanner also works the forges and feeds the smelters; with no Tanner the Blacksmith also works the workbench |
| **Trader** | Runs a shop for you and other players |
| **Guard** | Patrols, lights the way and fights off attackers. With no route of lights set, walks the settlement's outskirts, crossing through the middle twice a lap |
| **Priest** | Keeps the Religious site and its fires lit; blesses you once a day (**E**, Ask for a blessing): while blessed you lose no skills if you die. Leads a gathering every third morning, holds a rite at dusk that raises the settlement's fallen for free, and warns of raids at dusk in the Steward's place. Called a Godi at a Nordic shrine and a Priest at a church |
| **Bard** | By day runs errands: takes meals, meads and gear that residents asked for from the chests to them, so crafters can stay at their work. In the evening plays the game's own music at the Tavern; residents gather to listen and anyone within 15 m gets extra comfort. **Songs** on the Bard, or on the Tavern sign's window, lets you pick any track of the game's soundtrack: click to play it now, right-click to queue it (up to 6) |
| **Steward** | Tends hurt residents and helps knocked-out ones up; pays wages from the treasury; repairs damaged buildings and worn gear (and yours: **Repair my gear** in their panel); gathers stray coins; trains residents of a lower level (10 experience a second for each of the Steward's levels, 200 at level 20); warns at dusk if a raid may come |

Workers take tools, fuel, ingredients and materials from the settlement's chests, and put what they make back. When a
worker has nothing to do, their hover text says exactly why, for example "needs a pickaxe of tier 2 or better" or "no
Coal in the chests for the Smelter". Idle workers tidy up, sit down or wander nearby rather than stand still.

**Requests are collected, unless a Bard brings them.** A villager who needs something (a tool or armor, a meal or a food for a
quick slot, a mead) walks to a chest that has one, the Blacksmith's, Tavern's or Brewery's chests first, and takes it.
A Bard at work fetches it and brings it to them instead.
The Blacksmith or Tanner makes gear asked for only when no chest has one, each at its own station.

### Building signs

A **building sign** (Hammer → Misc) turns the roofed building around it into one of these:

| Sign | What it's for |
|---|---|
| **House** | Beds and chests for villagers to live in |
| **Guardhouse** | Beds for guards |
| **Tavern** | Where cooks work, and where everyone eats and gathers in the evening. Its window has **Songs** for the Bard's music |
| **Blacksmith** | Where the blacksmith crafts at the forges, with a pickup chest for gear made for villagers |
| **Tannery** | Where the tanner crafts at the workbench, with its own armory chests and pickup chest |
| **Smelter** | Where the blacksmith feeds smelters, kilns and furnaces |
| **Brewery** | Where brewers work |
| **Dock** | A dock you build out over the water (no roof needed). Fishers fish off its edges; miners sail from it |
| **Market** | Where the trader works; its chests are the treasury |
| **Farm** | Where farmers store their harvest |
| **Storehouse** | Main storage |
| **Religious site** | Where the Priest works. No roof needed, so a shrine in the open works. In its window, choose **Nordic shrine** (the default) or **Church**: that sets what the Priest is called and what they say. An item stand, brazier, fire or table inside is where the Priest stands and the settlement gathers. Residents heal twice as fast inside it |

Hang the sign on a wall, post or floor. It traces every piece connected to that one (walls, floors, roof and the
furniture on them), up to 12, 24 or 40 m from the sign (**Small**, **Medium**, **Large**), and traces again when
something is built, taken down or moved next to the building. If the tracing gets it wrong (a shed joined on by a
fence, an open-sided smithy), press **Draw** in the sign's window and click opposite corners on the settlement
map to add rectangles to its area. A sign not on anything covers a plain circle of 6, 10 or
15 m instead. Without any signs, villagers simply use every chest in the settlement.

**E** on a sign opens its window: what the building is (pick its role from the row of icons), its name, size and
outline (**Trace again**, **Draw**), its pieces, chests and beds and who lives there, and its list where it has one.
On a Guardhouse it also lists the guards, each with **Map route** to set their patrol. **Shift+E** on a sign does
nothing. You can also change a building's role with the arrows on the settlement panel's **Buildings** tab.

**Beds where they work.** A bed in a work building is kept for the people who work there: blacksmiths and tanners sleep in the
Blacksmith, a cook in the Tavern, a brewer in the Brewery, farmers and herders in the Farm, traders and stewards in the
Market. Everyone else sleeps in a House.

**The Tavern menu** (from the Tavern sign's window, or its icon on the Stock or Buildings tab). It lists every food you've discovered that a
cook can make, grouped by where it's made. Tick a food to keep 20 made, and use **−** and **+** to change the amount.
Each line shows how many are kept and what stands in the way: a missing station, or what it's short of. With nothing
ticked, the cook makes its usual meals and a few of everything else.

**The Armory** (from the Blacksmith sign's window, or its icon on the Stock or Buildings tab). It lists every piece of gear you know how to
make at the Blacksmith's stations: armor by set (**Tick set** takes the whole set), then capes, shields, weapons and
tools. Tick a piece to keep 3 of it in the Blacksmith's chests. The Blacksmith makes the forge pieces and the Tanner the workbench pieces, once villagers' own requests are
done, and only while the chests keep at least 10 of every material it takes (`ArmoryReserve`), so the armory never eats
your last iron. Villagers whose armor is weaker than a piece the armory keeps fetch it themselves (never for a slot you
locked) and leave their old piece for the smith to recycle or store.

**Brewery meads.** Every mead you've discovered. Tick one to keep 10 brewed: the brewer then fills fermenters only for
ticked meads that are short (meads villagers ask for still come first). With nothing ticked, the brewer keeps every
mead topped up.

**Market goods.** Everything in the settlement's chests that has a price. Tick what the trader sells to other players,
and set how many of each to keep back. With nothing ticked, the market sells what the Storehouse holds above the stock
targets.

**The Storehouse's stock targets** (its window, or its icon on the Stock tab), such as `Wood:200, Stone:100`.

**The pickup chest.** Gear the blacksmith makes for one villager goes into the Blacksmith building's pickup chest,
marked with that villager's name, and they come and collect it. Hover over the chest to see what's waiting and for
whom. It's the chest nearest the sign unless you press **Choose** in the Blacksmith sign's window and then **E** on a chest.

### Work markers and fields

Markers (Hammer → Misc) keep a job inside an area: **Forest** and **Fishing** markers, and the **Field** and **Pen**
gates. Without one, the job works anywhere in range. (Hunting, mining and round pen markers were dropped in 0.115.0;
ones already built do nothing and can be taken down with the hammer.) The settlement panel's **Zones** tab shows them on the map, with
your villagers on it, and lets you move, resize or pause each one.

**Forest marker.** Covers 25 m around it, and the Zones tab can make one as big as 80 m. A forest may reach past the
settlement's edge: woodcutters cut, clear and replant all of it, as long as the marker itself stands inside the
settlement.

**Field gate.** Fence in a patch of ground and put a **Field gate** (Hammer → Misc, 4 wood, near a workbench) in the
fence. Farmers plant and harvest the ground fenced in behind it, whatever its shape. Anything you've built counts as
fence: fences, stakes, walls, the side of a house. Use a seed on the gate to choose the crop, or **Shift+E** to let the
farmer choose. Its hover text says how big the field is, or why there isn't one (usually a gap in the fence). A field
can reach up to 40 m from its gate (`FieldGateMaxSize`).

Farmers plant a square at each stop that grows with their level: one at a time at levels 1–3, **2 × 2** at 4–7,
**3 × 3** at 8–11, and so on up to 7 × 7 (`FarmerGridMax`).

**Herders and pens.** A herder looks after your tamed animals, in the settlement's pens if it has any, otherwise
anywhere in it. A **Pen gate** works like the field gate. For each kind of animal,
the herder:
- feeds them so they breed, up to **10** (`HerderMax`); inside a settlement animals breed past the game's usual limit,
  up to that number;
- butchers grown ones past 10, and one every few minutes while the chests hold less than 20 meat (`HerderMeatTarget`);
- never goes below **2** (`HerderMin`), and only butchers boar, lox, hens and asksvin (`HerderButcher`), never wolves.

Butchering needs a **butcher knife** in the herder's pack or a settlement chest.

### Expeditions and work camps

Metal is rarely near home, so miners go out for it.

1. **Build a Work camp** (Hammer → Misc, 10 wood and 4 stone) next to ore deposits anywhere: copper in the Black
   Forest, silver in the Mountains, and so on. It's a campfire with a log to sit on and a chopping block beside it. It notes the deposits within 40 m and about how much ore each holds;
   its hover text shows them. **E** opens or closes it.
2. **Give them a way there.** A **cart** inside the settlement (from Outpost), or a **karve or longship** moored at
   your settlement's **Dock** (from Homestead). Without either, miners stay home and mine around the settlement. Nobody
   may be aboard the ship or pulling the cart when they leave.
3. **Your miners go.** A miner whose owner has an open camp with ore their pickaxe can break takes a pickaxe and leaves
   with the ship or cart. A cart takes one miner. A ship sails with a crew: a karve takes 2 miners and a longship 4.
   The crew waits aboard at the Dock until every miner who can go is on board, then sails together. They're out for 30 minutes, even while nobody is near the settlement or the camp. If you
   visit the camp meanwhile, you'll find them at work there.
4. **They come back** with ore taken from the camp's deposits: about 41 by cart and 77 by ship for each miner, +5% per
   level (about 80 and 150 at level 20), and carry it to the
   chests. A worked-out deposit is gone from the world, so a camp runs dry in the end: build a new one elsewhere.

**Crypts.** A Work camp in front of a sunken crypt's entrance (its hover text says so) brings back 200 scrap iron per
miner a trip, and nothing in the crypt is used up. A crypt run needs 2 of the settlement's guards at work, wearing a
chest and legs of bronze or better, to go along.

Settings are under `36 - Expeditions`.

### Daily life

Workers start at dawn, stop at dusk, gather at the Tavern in the evening and sleep in their own bed at night. They
take shelter from heavy rain. Each worker has four **needs**: food from the chests, a mead a day, a bed of their own,
and wages if you turn wages on. Needs that are met keep them **happy**, and happy workers work harder and learn faster.
Unhappy ones take breaks.

Wages are off by default. With `DailyWage` set, workers are paid from the settlement's chests, or by a Steward, and
strike when they're owed too long.

**Evenings.** After work each villager picks a pastime by their traits:
- **Toasting** round the settlement's fire, now and then to the fallen.
- **Sparring** at a training dummy if you've built one, otherwise in pairs near the fire.
- **Stories** at the fire: the most experienced teller tells tales, some from the settlement's saga, and the rest
  listen and laugh.
- A **quiet evening** at the Tavern.

**Chatter.** Villagers near each other talk in pairs about the last two days of their settlement's saga: who fell, the
raid, a slain boss, the newcomer, someone's new byname. They greet you by name with a wave when you come near, with
"Welcome home" for your own villagers at home. A resident with nothing to eat or no bed shows **Hungry** or **No bed**
over their head while you're near.

**The Steward.** The settlement's healer comes first: they kneel by residents who are hurt or knocked out and heal
them, the knocked-out first. Then they pay wages, repair, and gather stray coins. With nothing else to do, they coach a
resident of a lower level for a while, which teaches them quickly. At dusk the Steward reads the omens: if the game's
next raid roll comes before the next dusk, you get a warning with the chance. It's a warning, not a promise.

**Newcomers.** A settlement with a free bed in a House, at least 30 food in its chests and villagers who are 70% happy
or more on average draws strangers. Each such day there's an even chance one walks in and waits by the settlement
stone. Hover over them: **E** lets them stay, free, and **Shift+E** sends them away. With no answer in two days they
move on. Newcomers take the job the settlement has fewest of. At most one a day, and none once a settlement has 12
villagers. Stand in a settlement and type `vlg_debug` to see what it's still missing.

**Saga and bynames.** Each settlement keeps a **saga** on the Saga tab of its panel: raids held off, villagers who fell
(and to what), quests finished, levels reached, newcomers, bynames earned and bosses slain, with the day each happened.
Villagers earn a **byname** shown after their name: **the Unbroken** after standing through 3 raids at home, **the
Slayer** after 100 kills, or their job's own after 3 hours at work in it (the Woodsman, the Delver, the Forager, the
Sower, the Smith, the Herdsman and so on).

### Moving panels and closing them

Every Villagers panel can be dragged by its background (the windows, a villager's window, the followers' cards and
the companion wheel's list), and it stays where you put it. Use this when
another mod (Extended Player Inventory, Quick Slots) pushes one aside. A panel that would end up off the screen is
pulled back onto it. To put them all back, type `vlg_panels_reset` in the console, or turn on
`ResetPanelPositions` in the config. The followers' cards can be dragged while your inventory is open, when the mouse
shows.

The windows have no Close buttons: **Esc** closes every Villagers window that's open, without opening the game's
menu on the same press.

### The settlement panel (Shift+Y, or E on the settlement stone)

| Tab | What's on it |
|---|---|
| **Overview** | Who's in bed, hurt, hungry or idle; problems that need a look; the raid alarm; the **Range** slider; **Keep running while nobody is near**; coins; call everyone to the stone, or your followers to you |
| **Villagers** | One line per resident: their picture (click it for their panel), name, job and level, a health bar, and a mark when something needs you (knocked out, hungry, idle, called). Point at the name for all their jobs, role, what they're doing and what they've eaten. Buttons for their job, **Call**, **Work here** or **Stop work**, **Bed**, and a guard's **Shift** and **Route**; their second and third jobs and fighting role are on their panel |
| **Stock** | Stock targets against what the chests hold, and an icon for each building's list (Storehouse, Tavern, Brewery, Market, Blacksmith) |
| **Buildings** | One row per building: its icon and name, distance, pieces, chests, beds and who lives there, arrows to change its role, and its list's icon |
| **Requests** | What workers want from the Blacksmith or Tanner, Cook and Brewer. For a tool or armor, **Make:** picks the version the Blacksmith makes |
| **Zones** | A map of the settlement's markers and buildings' areas, where you draw a building's area |
| **Saga** | What has happened there, newest first, and the bynames its villagers have earned |

### Raids and danger

When one of the game's raids comes, or you sound the alarm from the settlement panel, the **raid alarm** sounds:
workers run for cover and guards head for the trouble. A worker who meets an enemy outside a raid shouts for the
guards and runs to the nearest one, and the guards run to them; everyone else carries on working. Set
`CrowdAlarm = true` to have a crowd of enemies inside the settlement sound the full alarm.

### While you're away

On a dedicated server, settlements keep running while nobody is near: villagers work, eat and sleep around the clock.
The server keeps up to 4 settlements running (`KeepLoadedMax`), those with the most villagers first. Raids only start
near players, so nothing attacks an empty settlement. To leave one settlement out, turn off **Keep running
while nobody is near** on its panel's Overview.

In single player, or on a world you host, a settlement runs only while you're nearby, unless you turn on
`KeepLoadedHost` (it costs frame rate). When you come back, it catches up on up to 3 days of work, and you get a
message saying what was made and eaten.

---

## The quest board

A **Quest board** (Hammer → Misc, 10 wood, near a workbench) inside a settlement offers every player **their own
quests**. Press **E** to read it.

- **Hunts:** kill a number of a creature. Kills count from the moment you take the quest.
- **Trophies:** bring in a creature's trophies. **Hand over** gives what you carry, and they're used up.

Quests come from the biome of the last boss *you* beat and from the next one; before any boss, you get Meadows quests.
You get three new quests a day, up to twelve, and when the board is full the oldest ones you haven't taken make room.
Each player's board is kept on their character, so friends never take or spoil each other's quests.

- **Take:** start a quest. Take as many as you like.
- **Hand in / Hand over:** finish a hunt, or hand over trophies.
- **Abandon** (click twice): give up a taken quest.

The board's window has two tabs, and the side of the board you stand at opens one of them:

- **Official** (the front): the daily quests above. Each pays **coins** by its biome and size, from 10 for a
  Meadows hunt of 5 to 400 for the Deep North (`QuestCoinsByBiome`; bigger quests pay more), and cheers every
  worker in the settlement up a little.
- **Villagers** (the back): while a **Steward** works in the settlement, every worker above level 10 asks for one
  quest a day, from the biome you're working towards (the one after your last boss). Each shows who asked
  ("Halvard asks: …") and stays until you finish or abandon it. Finishing it cheers up **that worker** and teaches
  them by the quest's biome: 100 experience for the Meadows, 200 Black Forest, 300 Swamp, 500 Mountain, 800 Plains,
  1,200 Mistlands, 2,000 Ashlands and 4,000 the Deep North (`QuestXpByBiome`). It isn't cut by the soft cap, so it's
  how workers past it keep growing.

Hover a quest's icon to see its reward. Abandoning a taken quest costs half the cheer it would have given.

---

## Traders

A Trader works from the Market. **E** on a trader opens their shop, laid out like Haldor's: pick an item and press
**Buy**. Items you can't afford are greyed out, and the item of the week is in yellow. Point at an item for its
details and how many are left. Each trader sells goods from one biome. Beside the shop, their owner has **Biome**,
which changes it from the next day (once the trader has slept; for the rest of the day they sell what they had), and
**Their panel**. Only goods you've found yourself are for sale, until that biome's boss is beaten.

Traders also buy many things: the coin button beside the shop switches it to what you carry that they buy. Pick one,
set how many with **-** and **+** (**Shift+** for all they'll take, up to 200 at once, `TraderSellAllLimit`) and press
**Sell**. Their price drops with each one you sell, down to nothing by the 200th, and recovers over 10 days.
What they sell, buy and charge is in `villagers.traders.yaml`.

---

## Getting around

- Villagers open and close doors, climb stairs and ladders both ways, and find their way across multi-storey
  buildings.
- In a settlement with paved ground or outdoor wood and stone floors, they keep to the paths instead of cutting
  across yards and fields (`PreferPaths`).
- They walk through tamed animals, each other and you, and you through them, so nobody gets shoved about in a doorway.
  Their swings never dig or raise the ground.
- A villager who ends up swimming heads for the nearest dry ground they can climb onto and climbs out.
- A villager stuck for a few seconds is moved to where they were going.

---

## Works with other mods

- **Epic Loot:** villagers count only the enchantments that do something for them. Most Epic Loot enchantments only
  work for a player, so a villager won't pick a sword for its "+8% fire". Armor % counts, and Durability % and
  Indestructible tip the choice between two otherwise equal pieces.
- **Azumatt's Extended Player Inventory:** its ring, belt and trinket categories decide which villager gear slot an item
  goes in, and it adds extra quick slots.
- **Seasons:** farmers with a second or third job switch to it for the winter, and no farmer plants a crop winter would
  kill (`FarmersRestInWinter`).
- **Azumatt's Recycle_N_Reclaim:** the blacksmith recycles old armory pieces at that mod's rates (`ArmoryRecycle`).
- **RustyMods' Useful Paths:** villagers get the same speed on paths that it gives players (`PathSpeed`).
- **Fire's Ghetto Networking:** on a server running its server-side simulation, kept settlements are handed to its
  keep-alive so the two mods don't take turns running villagers (`KeepLoadedViaFgn`). Leave its "Server ZDO Ownership"
  off.
- **Configuration Manager:** change any setting in game (F1).

Don't mix Villagers with other companion or villager mods (Vikings for Hire, Offline Companions and the like). They
change the same parts of the game.

---

## Multiplayer

- Everyone who plays needs the same version of Villagers, and so does a dedicated server.
- Your villagers take orders only from you. Anyone can look at them and use the settlement panel.
- Villagers are run by whichever nearby player's game is best placed, or by the server, and move between them as you
  all move about. A player who'd rather their PC didn't run villagers can set `RunVillagersOnThisPC = false`.
- On a dedicated server, the server's settings and its trader and hiring files are used for everyone.

---

## Settings

The config files are in `BepInEx/config/`:

| File | What's in it |
|---|---|
| `villagers.valheim.cfg` | Almost everything: prices, health, jobs, combat, keys, needs, traits, quest board. Each setting is explained in the file |
| `villagers.hiring.yaml` | Wanderers by biome: where they spawn, their level, gear, food, hire price and errands |
| `villagers.traders.yaml` | What traders sell and buy, by biome, and at what price |

The two `.yaml` files are written with their defaults the first time you start the game, and changes to them are
picked up within a few seconds. Delete one to get the defaults back.

Settings players often look for:

| Setting | Default | Effect |
|---|---|---|
| `MaxFollowers` | 3 | Followers at once |
| `RespawnMinutes` | 10 | Time before a dead villager comes back (only with `PaidRaising` off) |
| `PaidRaising` / `RaiseCostShare` | on / 0.5 | The dead wait to be raised at the stone for this share of their hire price, or free at a Priest's dusk rite |
| `SettlementTiers` | on | Settlements grow from Camp to Town (see Tiers). Off: every settlement is a Town with no worker limit |
| `TierWorkerCaps` / `TierRanges` | 3,6,9,12,15,18,21 / 40,60,80,100,115,130,150 | Workers at work and the largest Range for each tier, Camp to Town |
| `TierBosses` / `LateBossWorkers` | eikthyr, elder, bonemass / 2 | The boss each raise needs, and extra workers a Town gets for each boss after those |
| `TierChecklist` | on | Raising also needs the checklist; off, the boss alone is enough |
| `CartOre` / `ShipOre` | 41 / 77 | Ore a level 1 miner brings home from a work camp by cart and by ship (+5% per level) |
| `BardTracks` | home,evening,morning,meadows | Which of the game's music tracks a Bard plays on their own in the evening (**Songs** offers the whole soundtrack). The log lists every track name when a Bard first plays |
| `BardVolume` / `BardMusicDuck` / `BardRange` | 0.8 / 0.25 / 30 | On your PC: how loud a Bard is, how far the game's own music drops while you hear one, and how far away you hear them |
| `DefaultSettlementRadius` | 60 | Size of a new settlement, in metres (each stone's **Range** slider changes its own) |
| `SettlementStoneColour` | Red | The settlement stone's glow: Red or Grey |
| `SettlementStoneSink` | 0.25 | How far (m) the settlement stone's base sits into the ground |
| `DailyWage` | 0 | Wages per game day (0 = no wages) |
| `TraitsOn` / `NeedsOn` | on | Traits, and needs with happiness |
| `QuestCoins` | 0 | Coins paid for a finished quest |
| `RetreatSeconds` / `RetreatCooldown` | 8 / 60 | How long a hurt villager backs off, and how often |
| `ArmorScale` | 1 | Lower it if geared villagers are too hard to kill |
| `KeepLoadedServer` / `KeepLoadedHost` | true / false | Settlements keep running with nobody near, on a dedicated server / on your own game |
| `PerformanceMode` | Balanced | How much of your PC's time villagers use: Low, Balanced or High |
| `SimpleLooksBeyond` | 50 | Villagers further than this (m) from you are drawn more simply. 0 turns it off |

**Keys.** Every Villagers key is under `02 - Keys` in the config: `CompanionMenuKey` (Y), `CompanionMenuBackKey`
(Backspace), `PanelKey` (Shift+Y), `PointKey` (Shift+V), `RecallKey` (Shift+G), `RosterKey` (Shift+O),
`CloseWindowsKey` (Esc) and `ConsoleCommandsKey` (none). **E** and **Shift+E** are the game's own Use key, set in the
game's controls.

**PerformanceMode** is set on each PC. **Balanced** suits most PCs. **High** makes followers react faster, lets
villagers far from you fight with their full combat, and has workers waste less time between tasks. **Low** does about
half as much as Balanced, for weak PCs and busy servers. To see what villagers cost your PC, type `vlg_perf` in
the console (F5): it measures for 30 seconds and writes a table to the log.

---

## Console commands

Open the console with F5, or use the small tools button at the top of the settlement panel: it opens a window with a
button for each command below and shows what it printed (`ConsoleCommandsKey` opens it too, once you set a key).

| Command | What it does |
|---|---|
| `vlg_list` | All your villagers |
| `vlg_debug` | Everything about the villagers within 15 m, and what a settlement still needs for newcomers |
| `vlg_jobs` | One line per working villager: their job, and what they're doing or waiting for |
| `vlg_perf 30` | Measures how much time villagers take on your PC, then writes a table to the log |
| `vlg_fightlog` | Totals from the fight log since the game started (`on`, `off`, `clear`). After each fight your villagers take part in, the log gets a block for it and `BepInEx/VillagersFightLog.csv` a row per villager: damage dealt and taken, hits, kills, blocks and parries, rolls, backing off and knock-outs (`FightLog` in the config) |
| `vlg_path` / `vlg_map` | Draws where villagers are walking / the settlement's walking map |
| `vlg_routes` | Shows the routes the settlement you stand in remembers (`vlg_routes clear` forgets them) |
| `vlg_goto` | Sends the villager you look at to the spot under your crosshair |
| `vlg_keeploaded on/off` | Keeps the settlement you stand in running while you're away, or not |
| `vlg_spawn 3` | Spawns three wanderers next to you (host or admin) |
| `vlg_level 10` | Sets the nearest villager's level (host or admin) |
| `vlg_spec` | Shows the nearest villager's paths; `vlg_spec clear` forgets them (host or admin, for testing) |

---

## Reporting problems

The most useful things to send are what you did, what you expected and what the villager did instead, along with
`BepInEx/LogOutput.log` from that session. For a job problem, first turn on `JobLog` under `[12 - Debug]`: it writes a
line each time a worker waits, gives up or gets stuck.

---

## Credits

An original mod. Some ideas came from other mods, but all the code here is its own:

- **Offline Companions Reborn** (MIT): pointing, idle life, the window layer, game rules for gear.
- **VillagePlebs** (MIT): requests and upgrades.
- **Innangard:** stances.
- **Vikings for Hire:** traits, needs, the quest board, doors, Do as I do.
- **Azumatt's Extended Player Inventory:** an optional link for extra quick slots and gear slot categories.
