# Villagers – a Valheim NPC mod

Hire wandering Vikings, take them adventuring with you, or settle them down to chop, mine, farm, cook, smith and
trade in a village of your own.

Version **0.113.0**, a test build. It works in single player and multiplayer, but much of it hasn't been played much
yet, so expect rough edges and please report them (see [Reporting problems](#reporting-problems)).

---

## Installing

You need **BepInExPack_Valheim** and **Jötunn**, installed the usual way. A mod manager such as Gale, r2modman or
Thunderstore does that for you.

1. Make a profile in your mod manager and add BepInExPack_Valheim and Jotunn.
2. Put `Villagers.dll` in that profile's `BepInEx/plugins/Villagers/` folder (make the folder).
3. Start the game from the profile.

**Multiplayer:** everyone who plays needs the same version of Villagers and Jötunn. A dedicated server needs them
too. Jötunn won't let a player join when versions don't match.

**Don't mix** it with other companion or villager mods (Vikings for Hire, Offline Companions and the like). They
change the same parts of the game.

---

## Quick start

1. **Find a wanderer.** Wanderers turn up now and then in every biome, one at a time, and they're rare. For a
   quick test, `villager_spawn 3` in the console (F5; the host or an admin only) puts three next to you. Hover over one to see their
   name, level, traits and price.
2. **Hire them.** Press **E** with enough coins: 500 in the Meadows, and 500 more for each biome further out. Every
   wanderer also has an **errand**, shown when you hover over them: kill some creatures ("kill 10 Greydwarfs",
   **Shift+E** to take it on), or bring a trophy (use it on them from your hotbar; it's used up). Do it first and they
   come for half the price.
3. **Kit them out.** Press **E** on your villager to open their pack. Give them a weapon, armor and **three good
   foods**. Like you, they get their health from food, and without it they go down fast. They equip the best gear
   they carry on their own.
4. **Take them with you.** A new hire follows you. **Shift+E** on them cycles Follow, Wait and Work.
5. **Build a settlement.** Put up a **Settlement stone** (Hammer → Misc, 10 stone, near a workbench). Its area is a 30 m circle. Add a few
   chests inside it.
6. **Put them to work.** Stand inside the circle, press **Shift+E** on a villager until they show *Work*, then press
   **Shift+J** to pick a job. Give them the right tool: an axe for a woodcutter, a pickaxe for a miner.

From there the settlement panel (**Shift+Y**) shows how everyone is doing.

---

## Controls

Every villager key is **Shift** plus a letter, so it doesn't clash with other mods. All keys can be changed in the config,
under `[5 - Keys]`; keys still on the old single-letter defaults move to the new ones by themselves.

| Key | Where | What it does |
|---|---|---|
| **E** | a wanderer | Hire them for coins |
| **Shift+E** | a wanderer | Take on their "kill" errand |
| **E** | your villager | Open their pack (a trader opens their shop; a steward repairs your gear) |
| **Shift+E** | your villager | Follow → Wait → Work |
| **Shift+N** | your villager | **Villager panel**: jobs, gear, orders, stance, food, pay and needs, work done |
| **Shift+J** / **Shift+H** / **Shift+I** | your villager | Change their main, second and third job |
| **Shift+U** | your villager | Change their fighting role |
| **Shift+K** | your villager | Give them a bed (then **E** on a bed in a House or where they work), or a trader a seat |
| **Shift+L** / **Shift+P** | your guard | Set a patrol route (then **E** on up to 12 lights) / change their shift |
| **Shift+G** | anywhere | Call your followers to you, and out of a fight |
| **Shift+T** (hold, or tap and click) | anywhere | **Companion wheel**: orders for everyone with you |
| **Shift+V** | look at something | **Point order** (see below) |
| **Shift+Y** | in a settlement | **Settlement panel** (or **E** on the settlement stone) |
| **E** | a quest board | Read the board: take, hand in and abandon quests |
| **Shift+O** | anywhere | List of all your villagers, wherever they are (**Open** shows the panel of one near you). They're also pinned on your map, each with an icon for their job (or, for followers, their combat role) |

---

## Your villagers

**Levels and skills.** Each villager has a level from 1 to 20, and every level is worth 5 points in every skill. A
level 1 villager fights and works like a beginner, a level 20 like a master. They gain experience by landing hits
and by working. Wanderers further from the Meadows start at a higher level and carry better gear.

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

**Gear and food.** Villagers wear the best armor in their pack and hold the weapon that suits their role. In the
villager panel (**Shift+N**) you can fix any slot to one particular item. They eat the foods in their pack and drink meads
when they need them: healing when hurt, resistance meads against the element hurting them. Their **quick slots**
(beside the pack) mark foods and meads to use first. Weapons, tools, shields and armor wear down as yours do, and
broken gear is swapped for the next best.

**Gear slots.** What a villager wears sits in its gear slot beside the pack, not in the pack grid: right and left
hand, helmet, chest, legs, back, utility and ammo, plus a **trinket**, a **ring** and a **belt** slot, all worn at once,
each with its effect as on you (Megingjord's carry weight, a trinket's effect when their adrenaline fills in a fight).
Which slot a utility item takes comes from the item: belts and rings by their name or what they do, trinkets by their
type. The utility slot takes a Wisplight in the Mistlands, at night or indoors, and anything else first otherwise. To
change what they wear, click an item (in their pack or yours), then a gear slot; click a worn item to pick it up, or
right-click it to put it back in the pack. Taking something off puts it back in the pack (with a full pack, at their
feet). Take all leaves worn gear on them. With Azumatt's Extended Player Inventory installed, its ring, belt and trinket
slots decide which items go where; without it, our own sorting does.

With **Epic Loot**, villagers count only the enchantments that do something for them. Almost all of Epic Loot's
enchantments (added damage, block power, resistances, life steal and the rest) only work for a player, so a villager
doesn't pick a sword for its "+8% fire": it would do no extra fire damage in their hands. Armor % does work: it counts
when they pick armor and when their armor stops a hit. Durability % and Indestructible tip the choice between two
otherwise equal pieces, and a villager never uses the second attack of a Throwable weapon on a job, so it isn't thrown
away.

**Death.** A villager whose health hits zero is **knocked out** at first. They lie down for up to 90 seconds, and you
or another villager can help them up with **E**. If nobody does, they die. They drop a tombstone, come back about
10 minutes later at their settlement stone (or next to you if they have none), then walk to their tombstone and take their
things back. They keep their level, jobs, traits, wages and work log.

---

## Followers

Up to three villagers can follow you at once.

**Party cards.** While villagers follow you, a card for each shows at the left of the screen: their combat role's
icon, name and level, role and stance, whether they're fighting, backing off or knocked out, and their health and
stamina. Turn it off or move it with `FollowerHud`, `FollowerHudX` and `FollowerHudY`.

**Fighting.** Followers fight like players. They combo, block, parry, roll out of the way, keep just out of reach,
flank enemies busy with you, and back off for a few seconds when badly hurt (to drink a healing mead if they carry
one), then go back in. They back off at most once a minute; in between they fight on, however hurt. Archers draw their bows like you do. Each villager has a
**role** (**Shift+U**):

- **Auto:** the default. They play the role their gear suits: a staff and eitr food make a Mage, a support staff a
  Healer, a bow or crossbow with ammo an Archer, a tower shield a Tank, anything else Melee. Panels show "Auto (Archer)".
- **Melee:** up close with the best melee weapon.
- **Tank:** needs a shield; holds enemies' attention.
- **Archer:** needs a bow or crossbow and ammo.
- **Mage:** needs a staff and food that gives eitr.
- **Healer:** needs healing meads or a support staff; heals you and the others, and helps the knocked-out up.

When you hit something, your followers go for it too.

**Weapons.** They fight to the weapon in hand. Spears and atgeirs keep their full reach (up to 3.5 m) and step back to
it when an enemy gets in close. Atgeirs and two-handers swing at a wider arc. Maces and swords sometimes open with their
heavy, staggering blow (more often on an enemy behind a shield), an atgeir spins when two or more enemies are on it,
axes and two-handers save their power hit for a staggered enemy, and knives lunge in from just outside reach. A
follower with a spear and another melee weapon throws the spear at an enemy it can't reach or that keeps 6 to 20 m off,
fights on with the other weapon, and picks the spear up afterwards. Their weapon pick weighs the kind as well as the
damage: a tank takes a one-handed weapon to go with its shield, and an archer's backup weapon is one-handed if it can
be. Weapons from other mods sort themselves by their item data, and ones with a mod's own skill fight as plain melee,
bows or staffs by how they attack. Turn it off with `WeaponAwareCombat`, `SpearThrow` and `AutoRole`.

**The companion wheel (Shift+T).** Hold it, point at a slice and let go, or tap it and click. Each slice shows a
picture from the game. The name of the slice you point at shows in the middle, and what it does on a strip under the wheel. Every slice has a fixed place,
so you can learn it by feel:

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
- **The middle** goes back a page, or closes the wheel. Look at one of your villagers as you open it and their name
  shows in the middle: click it for orders just for them (Follow, Wait, Work here, Stance, Role, Open pack, a
  healing mead or Help up, Stop attacking). **Right-click** and **Backspace** go back too.
- **More >** holds Gather around me, Call back and Do as I do (your followers copy your chopping, mining and
  picking on things nearby).
- **Stance:** Normal, Aggressive, Defensive or Passive. **Formation:** Auto, Wedge, Column, Ring or Spread out.
- A slice you can't use now (Attack my target with nothing in your sights, Work here outside a settlement) stays in
  its place, greyed.
- The pictures: Follow a banner, Wait a stool, Attack a bronze spear, Break off (and Stop attacking) a dandelion,
  Work here a hammer, Formation a stake wall, Stance the current stance's weapon, Gather a campfire, Call back a
  portal, Do as I do a stone axe, Open pack a chest, a healing mead, Help up the Rested sign. More and the formation
  shapes show their names. If the game doesn't have a picture, the slice shows its name instead.

**Pointing (Shift+V).** Look at something within 40 m and press Shift+V:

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

**Travel.** Followers come with you through portals (as long as they don't carry anything a portal refuses) and
dungeon doors, and take a seat on your ship. A follower who falls more than 50 m behind for 2 seconds, or is 20 m
behind and hasn't got any closer for 5 seconds (stuck, or you're outrunning it), comes to a free spot near you: behind
you if it can, out of water, fire and walls, away from enemies. It then runs twice as fast for 10 seconds (the
"Catching up" effect), without using stamina. When you run off from a fight, followers drop it and come after you,
unless they're about to finish off a nearly dead enemy or you pointed them at it. All of this is under "19 - Travel"
and "13 - Combat" in the config.

---

## Settlements

A **Settlement stone** marks out a village with a 30 m radius. It's built with the hammer (Misc) near a workbench,
for 10 stone: a marble post with a stone block on top and a torch that never goes out. Workers live, work and store
things inside it.

### Jobs

Each worker has a main job and can have a second and third (**Shift+J**, **Shift+H**, **Shift+I**, the villager panel, or the settlement panel's job picker). With
more than one, they work on whatever the settlement is shortest of, measured against its **stock targets**.

| Job | What they do |
|---|---|
| **Woodcutter** | Fells trees, splits logs and stumps, replants saplings (needs an axe) |
| **Miner** | Goes on expeditions to your work camps by ship or cart and comes back with ore; with no camp, mines rocks and ore around the settlement (needs a pickaxe of the right tier) |
| **Gatherer** | Picks berries, mushrooms, flax, stones and the like. Given a pickaxe of their own, also breaks plain rocks for stone (they never ask for one) |
| **Farmer** | Tills, plants, harvests and replants fields |
| **Hunter** | Hunts deer, boar and other wild animals, and brings back meat and hides |
| **Fisher** | Fishes with a rod and bait: off a Dock if the settlement has one, else from the shore |
| **Herder** | Feeds your tamed animals so they breed, butchers the extra ones (with a butcher knife) and collects eggs |
| **Cook** | Cooks on stations and ovens, makes cauldron meals and bakes |
| **Brewer** | Makes mead bases, fills fermenters and taps them |
| **Blacksmith** | Keeps smelters, kilns, furnaces, hearths and lights fed: only once one has run out, then as full as the chests allow in one go; repairs and upgrades workers' gear, makes tools and armor, keeps the armory stocked and recycles old pieces |
| **Trader** | Runs a shop for you and other players |
| **Guard** | Patrols, lights the way and fights off attackers. With no route of lights set, walks the settlement's outskirts once its map is built, crossing through the middle twice a lap |
| **Steward** | Looks after the settlement and its people, in this order: tends hurt residents and helps knocked-out ones up; pays wages from the treasury; repairs damaged buildings and worn gear (and yours when you press **E** on them); gathers stray coins; trains residents of a lower level. At dusk, warns if a raid may come before the next dusk |

Workers take tools, fuel, ingredients and materials from the settlement's chests, and put what they make back. When
a worker has nothing to do, their hover text says exactly why, for example: "needs a pickaxe of tier 2 or better" or
"no Coal in the chests for the Smelter". Idle workers tidy up, sit down or wander nearby rather than stand still.

### Building signs

A **building sign** (Hammer → Misc) turns the roofed building around it into one of these. Hang it on a wall, post
or floor of the building: the sign traces every piece connected to that one (walls, floors, roof, and the furniture
standing on them), however it's shaped, up to 12, 24 or 40 m from the sign (**Small**, **Medium**, **Large**), and
keeps that outline. It's traced again by itself only when something is built, taken down or moved next to the
building, or when you press **Trace again** on its card on the Settlement panel's **Buildings** tab. If the tracing
gets it wrong (a shed joined on by a fence, an open-sided smithy), press **Draw** on the card: the **Zones** map
closes in on the building, and each two clicks (opposite corners) add a rectangle to its area. A drawn area stays as
drawn until you trace it again. Every building's area shows on the Zones map. A sign not on anything covers a plain
circle of 6, 10 or 15 m instead.

| Sign | What it's for |
|---|---|
| **House** | Beds and chests for villagers to live in |
| **Guardhouse** | Beds for guards |
| **Tavern** | Where cooks work, and where everyone eats and gathers in the evening |
| **Blacksmith** | Where the blacksmith crafts. Gear made for a villager goes into its **pickup chest**, and they come and collect it |
| **Smelter** | Where the blacksmith feeds smelters, kilns and furnaces |
| **Brewery** | Where brewers work |
| **Dock** | A dock you build out over the water (no roof needed). Fishers fish off its edges; miners sail for the work camp from it in a karve or longship moored there |
| **Market** | Where the trader works; its chests are the treasury |
| **Farm** | Where farmers store their harvest |
| **Storehouse** | Main storage |

**E** on the sign changes its role. **Shift+E** on a Storehouse sign writes its stock targets, such as
`Wood:200, Stone:100`. On a Tavern or Blacksmith sign, **Shift+E** opens a window (also on the Settlement panel's
**Buildings** tab). Anyone the ward lets in can change them.

**The Tavern menu.** It lists every food you've discovered that a cook can make, grouped by where it's made. Tick a
food to keep 20 made, and use **−** and **+** to change the amount. Each line shows how many are kept now and what
stands in the way: a missing station, or what it's short of. Once anything is ticked, the cook prepares only what's on
the menu (and the prep those foods need). With nothing ticked, the cook makes its usual meals and a few of
everything else, as before.

**The Armory.** It lists every piece of gear you know how to make at the Blacksmith's stations: armor by set (**Tick
set** takes the whole set), then capes, shields, weapons and tools. Tick a piece to keep 3 of it in the Blacksmith's
chests. The smith makes them once villagers' requests are done, and only while the chests keep at least 10 of every
material it takes (**ArmoryReserve**), so the armory never eats your last iron. Villagers whose armor is weaker than a
piece the armory keeps ask for it and fetch it from the Blacksmith's chests themselves (never for a slot you locked in
the villager panel). They leave their old piece in that chest for the smith. With Azumatt's **Recycle_N_Reclaim** installed, the smith takes it to the station that
makes it and recycles it by that mod's settings: its recycling rate, rounded down; at least one material back for a
single item; nothing for items it leaves out or recipes nobody knows. Without it (or with **ArmoryRecycle** off), the
old piece is stored in the Blacksmith's chests. **ArmorySwaps** turns swapping off.

**Requests are collected, not delivered.** Workers only put what they make into chests. A villager who asked for
something (a tool or armor, a meal or a food for a quick slot, a mead) walks to a chest that has one, the
Blacksmith's, Tavern's or Brewery's chests first, and takes it. The Blacksmith makes gear asked for only when no chest
has one.

**The Blacksmith's pickup chest.** Gear the blacksmith makes for a villager (a tool or piece of armor they asked for)
goes into the pickup chest of the Blacksmith building, marked with that villager's name, and they walk over and collect
it. Hover over the chest to see what's waiting and for whom; nobody else takes it. The pickup chest is the chest nearest
the sign unless you choose one: on the Settlement panel's **Buildings** tab, press **Choose** on the Blacksmith's card,
then **E** on a chest in the building (**Nearest** goes back). When the pickup chest is full, the gear waits in the
Blacksmith's chests until there's room. Only a settlement with no Blacksmith chest at all has the gear carried to them. Upgrades are still fitted in person. Villagers never use the game's idols: those are only
for upgrades at the Refinement Forge, which is left to players.

Without any signs, villagers simply use every chest in the settlement.

**Beds where they work.** A bed in a work building is kept for the people who work there: a blacksmith sleeps in the
Blacksmith, a cook in the Tavern, a brewer in the Brewery, farmers and animal keepers in
the Farm, traders and stewards in the Market. Workers take a free bed there before one in a House, and move over
from a House when one frees up. Everyone else sleeps in a House.

### Work markers

Markers (Hammer → Misc) keep a job inside an area: **Forest**, **Fishing**, **Hunting**, **Mining** and **Pen**. Fields
are made with the **Field gate** (below).
Without a marker, the job works anywhere in range. The settlement panel's **Zones** tab shows them all on the world map,
with your villagers on it (each with their job's icon), where you can move, resize or pause each marker.

**Forest marker.** Covers 25 m around it (`ForestRadius`), and the Zones tab can make one as big as 80 m. A forest may
reach past the settlement's edge: woodcutters cut, clear and replant the whole of it, as long as the marker itself
stands inside the settlement.

**Field gate.** For a proper farm, fence in a patch of ground and put a **Field gate** (Hammer → Misc, 4 wood, near a
workbench) in the fence. Farmers plant and harvest the ground fenced in behind it, whatever its shape, keeping half a
metre clear of the fence. Anything you've built counts as fence: fences, stakes, walls, the side of a house. The gate
is the game's fence gate and opens like one. Use a seed on it to choose the crop, or **Shift+E** to let the farmer choose. Its hover text says
how big the field is, or why there isn't one (usually a gap in the fence). Change the fence and the gate finds the new
field within a few seconds. A field can reach up to `FieldGateMaxSize` (40 m) from its gate. The old round field
markers can't be built any more; ones already standing still work until you take them down.

Farmers plant a square at each stop, lined up at the crop's spacing, that grows with their level: levels 1–3 one at
a time, 4–7 **2 × 2**, 8–11 **3 × 3**, and so on up to `FarmerGridMax` (7 × 7). They take up to 200 seeds from the
chests at a time (`FarmerSeedTake`).

With the **Seasons** mod, farmers who have a second or third job switch to it for the winter, and no farmer plants a
crop that winter would kill; the crops Seasons lets survive (carrots, barley, flax by default) are still planted
(`FarmersRestInWinter`).

**Herders and pens.** A herder looks after your tamed animals: in the settlement's pens if it has any, otherwise
anywhere in the settlement. A **Pen marker** gives a round pen; a **Pen gate** works like the field gate, so a pen is
whatever you fence in behind it. For each kind of animal (young ones count with their parents), the herder:
- feeds them so they breed, up to **10** (`HerderMax`); inside a settlement animals breed past the game's usual limit, up
  to that number;
- butchers grown ones past 10, and one every few minutes while the chests hold less than 20 meat (`HerderMeatTarget`);
- never goes below **2** (`HerderMin`), and only butchers boar, lox, hens and asksvin (`HerderButcher`), never wolves.

Butchering needs a **butcher knife** in the herder's pack or a settlement chest. The herder picks up what the animal
leaves and stores it. A pen's hover text shows the animals in it.

### Expeditions and work camps

Metal is rarely near home, so miners go out for it.

1. **Build a Work camp** (Hammer → Misc, 10 wood and 4 stone) next to ore deposits anywhere: copper in the Black Forest,
   silver in the Mountains, and so on. It's a traders' tent with a fire in front. Stay a moment: whenever its area is loaded, the camp notes the deposits within
   40 m and about how much ore each holds. Its hover text shows them. **E** opens or closes it.
2. **Give them a way there.** Miners need a vehicle, and it goes with them:
   - **By sea:** a **karve or longship** moored at your settlement's **Dock**. A Dock is one you build yourself, floors
     out over deep water, with a building sign on it set to **Dock**. Fishers fish off its
     edges too.
   - **Overland:** a **cart** inside the settlement, if there's no ship at a dock.

   Without either, miners stay home and mine around the settlement (their status says why). Nobody may be aboard the
   ship or pulling the cart when they leave.
3. **Your miners go.** A miner at work whose owner has an open camp with ore their pickaxe can break stores what they
   carry, takes a pickaxe (from a chest if need be), walks to the ship or cart and leaves with it: a ship sails out about 30 m with them aboard before it's gone, and a
   cart is pulled about 30 m towards the camp. They're out at the
   camp for 30 minutes, even while nobody is near the settlement or the camp. If you go to the camp meanwhile, you'll
   find the vehicle parked there.
4. **They come back** with the vehicle, to where it stood, with about 40 ore each (+5% per level) taken from the
   camp's deposits. A deposit that's worked out is gone from the world, so a camp runs dry in the end: build a new one
   elsewhere. The ore is in the ship or cart; the miner carries it to the chests a packful at a time, and only goes
   again once it's all in.

**Crypts.** Iron lies inside sunken crypts, which a camp can't see into. A Work camp in front of a sunken crypt's
entrance (its hover text says so) works differently: each miner brings back 200 scrap iron a trip, and nothing in
the crypt is used up. A crypt run needs 2 of the settlement's guards at work, wearing a chest and legs of bronze or
better, to go along; they leave with the miner and come back with them (to the dock or cart they left from). Without them, the miner works the camp's
ordinary deposits if it has any.

If you visit a camp while miners are there, you'll find them at work; they come home once you've left. Miners
without an open camp mine around the settlement as before. Settings in `36 - Expeditions`.

### Daily life

Workers start at dawn, stop at dusk, gather at the Tavern in the evening and sleep in their own bed at night. They
also take shelter from heavy rain. Each worker has four **needs**:

- **Food:** from the chests.
- **A mead a day:** from the chests.
- **A bed:** of their own.
- **Wages:** if you turn wages on.

**Evenings.** After work each villager picks a pastime for the evening, by their traits. **Toasting** round the
settlement's fire (sociable, cheerful and hard-drinking villagers like it; teetotallers never), raising a drink now
and then, to the fallen if anyone fell lately. **Sparring** at a training dummy if you've built one (any building piece
with "dummy" in its name), otherwise in pairs near the fire, swinging but never hitting (strong, confident and nimble
villagers). **Stories** at the fire: the most experienced teller there tells tales, some from the settlement's
saga, and the rest listen and laugh (mentors, intelligent and curious villagers). A **quiet evening** at the Tavern
(loners and grumpy villagers). The fire is a burning one in the Tavern, or else the one nearest the settlement stone.
Without one, toasts and stories become a quiet evening. An evening's pastime cheers them a little.

**Chatter.** Villagers near each other talk in pairs about the last two days of their settlement's saga: who fell,
the raid, a slain boss, the newcomer, someone's new byname. One speaks and the other answers. Each talks at most every
3 minutes. They greet you by name with a wave when you come near (each at most every 10 minutes, and only one at a
time), with "Welcome home" for your own villagers at home. A resident who has nothing to eat or no bed shows
**Hungry** or **No bed** over their head while you're within 12 m. The settings are in `33 - Chatter`.

**Training.** When a Steward has nobody to heal or pay and nothing to repair, they train a working resident of a lower
level: they walk over, coach them for 10 s, and the resident gains 2 experience a second. Each resident is trained at
most once every 10 minutes. Settings `StewardTrainXp`, `StewardTrainSeconds` and `StewardTrainMinutes` in
`2 - Survival` (needs levels on).

**The steward as healer.** The Steward is also the settlement's healer. Healing comes first, then wages and the treasury. The Steward tends residents who are hurt (under 90% health) or knocked out, the knocked-out first, then
whoever is worst. They kneel by them and heal 2% of their health a second, more as they level up, and mend
themselves between patients. At dusk the Steward reads the omens. The game rolls for a raid now and then, and if its
next roll comes before the next dusk, the Steward warns the settlement: you get a message with the game's chance and
it goes in the saga. It's a warning, not a promise. Settings in `34 - Healer`.

Needs that are met keep them **happy**, and happy workers work harder and learn faster. Unhappy ones take breaks.
Wages are off by default. With `DailyWage` set, workers are paid from the settlement's chests, or by a Steward, and
strike when they're owed too long.

**Newcomers.** A settlement with a free bed in a House, at least 30 food in its chests and villagers who are 70% happy
or more on average draws strangers. Each day everything is right there's an even chance one walks in and waits by the
settlement stone, asking to join. You're told when one arrives. Hover over them: **E** lets them stay, free, and
**Shift+E** sends them away. With no answer in two days they move on. Once in, they're yours (or whoever owns most of
the settlement's villagers; anyone the ward lets in can answer) and take the job the settlement has fewest of. At most one a day, and none once it has 12 villagers. Stand in a settlement and type
`villager_debug` to see what it's still missing. The numbers are in the `30 - Newcomers` settings.

**Saga and bynames.** Each settlement keeps a **saga**, on the Saga tab of its panel: raids it held off, villagers
who fell (and to what), quests finished at its board, levels reached, newcomers, bynames earned, and word of each
boss slain, with the day each happened. Villagers earn a **byname** that's shown after their name from then on:
**the Unbroken** after standing through 3 raids at home, **the Slayer** after 100 kills, or their job's own after 3
hours at work in it: the Woodsman, the Delver (miner), the Forager, the Sower (farmer), the Smith, the Herdsman and
so on. The numbers are in the `31 - Saga` settings.

### The settlement panel (Y, or E on the settlement stone)

The tabs, and most buttons in the settlement and villager panels, are pictures: point at one and its name and what it does show in a small box beside the mouse. Rare or serious actions (the alarm, calling everyone, forgetting routes, abandoning a quest, buying and selling) keep their names.

| Tab | What's on it |
|---|---|
| **Overview** | Who's in bed, hurt, hungry or idle; problems that need a look; the raid alarm; coins; call everyone to the stone, or your followers to you |
| **Villagers** | Every resident with their jobs, health, food and status, and buttons to change them, all pictures: their jobs, fighting role, call to the stone, Work here (a hammer), guard shift and route, and bed. Point at any picture to see what it does. Click a villager's own picture to open their villager panel |
| **Stock** | Stock targets against what the chests hold |
| **Buildings** | Every sign, its residents, beds and contents. **Small**, **Medium** and **Large** set how far the building may spread from its sign; **Trace again** and **Draw** set its area |
| **Requests** | What workers want from the Blacksmith, Cook and Brewer. They fetch it from the chests themselves once one is there. For a tool or armor, **Make:** picks the version the Blacksmith makes (best in stock by default) |
| **Zones** | A map of the settlement's markers (each a small picture of its kind; point at one to see what it is) and buildings' areas; where you draw a building's area |
| **Saga** | What has happened there, newest first, and the bynames its villagers have earned |

**Raids.** When one of the game's raids comes, or you sound the alarm from the settlement panel, the **raid alarm**
sounds. Workers then run for cover and guards head for the trouble.

**Calling the guards.** A worker who meets danger (an enemy after them, or one within 8 m) shouts for the guards
and runs to the nearest one, and the settlement's guards run to them. Everyone else carries on working. A worker
with no guard to call takes cover instead. Set `CrowdAlarm = true` to have a crowd of enemies inside the
settlement sound the full raid alarm as well.

**While you're away.** On a dedicated server with Villagers installed, settlements keep running while nobody is
near: the server loads the area round each settlement stone and runs it itself, so villagers work, eat and sleep
around the clock. Workers out at a far forest or mine marker keep their own patch loaded too. When a player comes,
their game takes over as usual. The server keeps up to 4 settlements running, those with the most villagers first.
Raids only start near players, so nothing attacks an empty settlement. To leave one settlement out, stand in it
and type `villager_keeploaded off` in the console (`on` to put it back).

**With Fire's Ghetto Networking.** If the server runs Fire's Ghetto Networking with its server-side simulation on,
kept settlements are handed to its keep-alive, so only one mod decides what the server loads, and villagers are
left out of its server simulation so the two mods don't take turns running them. Leave its "Server ZDO Ownership"
off. Set `KeepLoadedViaFgn = false` to have Villagers load settlements itself anyway.

In single player, or on a world you host, a settlement only runs while you're nearby unless you turn on
`KeepLoadedHost` (it costs frame rate). Otherwise, when you come back, it catches up on up to 3 days of work, and
you get a message saying what was made and eaten. Catch-up also covers any time a server didn't keep a settlement running.

### The quest board

A **Quest board** (Hammer → Misc, 10 wood, near a workbench) is a wood wall between two posts under a little roof. It stands on its own. Inside a settlement, it
offers every player **their own quests**. Press **E** to read
it.

- **Hunts:** kill a number of a creature. Kills count from the moment you take the quest.
- **Trophies:** bring in a creature's trophies. **Hand over** gives what you carry, and they're used up.

**Quests follow your progress.** They come from the biome of the last boss *you* beat and from the next one. For
example, once you've killed the Elder you get Black Forest and Swamp quests. Before any boss, you get Meadows
quests only.

**Three new quests a day, up to twelve.** You get three the first time you look, and three more each game day. When
the board is full, the oldest quests you haven't taken make room. Each player has their own board, kept on their
character, so friends never take or spoil each other's quests.

The window lists **your quests** on the left, with their progress, and what's **posted** on the right.
- **Take:** start the quest. Take as many as you like.
- **Hand in / Hand over:** finish a hunt, or hand over trophies.
- **Abandon** (click twice): give up a taken quest. It costs half the reward: the workers lose half the cheer a quest
  gives, and half the coin reward if coin rewards are on. Quests you haven't taken cost nothing to leave.

**Reward:** finishing a quest cheers up the settlement's workers and teaches them a little. Coin rewards are off by
default (`QuestCoins`).

### Traders

A Trader works from the Market. Each trader sells goods from one biome; their owner can change which in the shop
window. Only goods you've found yourself are for sale, until that biome's boss is beaten. Traders also buy many
things, and their prices drop as you sell. Sell **1** or **5** at a time, as often as you like. A trader takes up to
200 of each item, the price falling to nothing by the 200th, and it recovers over 10 days (`sellLimit` and
`sellLimitDays` in the traders file). When an item is worth less than a coin, the change is kept and paid with your
next sale. What they sell, buy and charge is in `villagers.traders.yaml`.

---

## Multiplayer

- Your villagers take orders only from you. Anyone can look at them and use the settlement panel.
- Villagers are run by whichever nearby player's game is best placed, or by the server, and they move between them
  as you all move about. You don't need to do anything about it.
- A player who doesn't want their PC running villagers can set `RunVillagersOnThisPC = false` in their own config.
- On a dedicated server, the server's settings and its trader and hiring files are used for everyone.

---

## Settings

The config files are in `BepInEx/config/`. A config manager in game (F1 with Configuration Manager installed) also
works.

| File | What's in it |
|---|---|
| `villagers.valheim.cfg` | Almost everything: prices, health, jobs, combat, keys, needs, traits, quest board. Each setting is explained in the file. |
| `villagers.hiring.yaml` | Wanderers by biome: where they spawn, their level, gear, food, hire price and errands |
| `villagers.traders.yaml` | What traders sell and buy, by biome, and at what price |

The two `.yaml` files are written with their defaults the first time you start the game. Changes to them are picked
up within a few seconds. Delete one to get the defaults back.

A few settings players often look for:

| Setting | Default | Effect |
|---|---|---|
| `MaxFollowers` | 3 | Followers at once |
| `RespawnMinutes` | 10 | Time before a dead villager comes back |
| `SettlementRadius` | 30 | Size of a settlement, in metres |
| `SettlementStoneColour` | Red | The settlement stone's glow: Red or Grey |
| `DailyWage` | 0 | Wages per game day (0 = no wages) |
| `TraitsOn` / `NeedsOn` | on | Traits, and needs with happiness |
| `TraitsPerVillager` | 3 | Traits each villager has |
| `QuestCoins` | 0 | Coins paid for a finished quest |
| `QuestBoardMax` / `QuestsPerDay` | 12 / 3 | Quests a board offers each player, and new ones a day |
| `RetreatSeconds` / `RetreatCooldown` | 8 / 60 | How long a hurt villager backs off, and how often |
| `ArmorScale` | 1 | Lower it if geared villagers are too hard to kill |
| `KeepLoadedServer` / `KeepLoadedHost` | true / false | Settlements keep running with nobody near, on a dedicated server / on your own game |
| `KeepLoadedMax` | 4 | Most settlements kept running at once |
| `PerformanceMode` | Balanced | How much of your PC's time villagers use: Low, Balanced or High (see below) |
| `SimpleLooksBeyond` | 50 | Villagers further than this (m) from you look simpler on your PC: capes hang still, and out of sight their bodies aren't posed. 0 turns it off |

**Walking map.** Villagers find their way on their own walking map (`VillagerNavMesh`), built by the game the same way
as its own but with doors left out (villagers open them as they go) and steps up to 0.6 m (`NavMeshStep`; the game's
own map stops at 0.3 m). That gets them through closed doors and up most stairs, also when the game's own AI is
walking them. If they can't get into low upstairs rooms, try `NavMeshHeight` 1.6 (default 1.8). Turn the map off to
use the game's; restart the game after changing any of these.

**Settlement map.** Each settlement also keeps its own map of where a villager can stand: every floor, stair tread,
ramp, door and ladder, sampled on a 0.33 m grid (`MapCellSize`, 0.2 to 1; read when a world loads). Villagers use it
when the walking map above finds no way, or one that ends on the wrong floor, and for trips that keep to paths. With
`MapFirst` on, they follow it first for every trip inside the settlement. Its physics checks run in batches on Unity's
worker threads, so building it takes a few seconds and barely touches your frame rate; until it's ready the walking
map is used. When you build something, the map is mended around it the same way, over a few frames. Ways across it
are searched on a thread of their own, so they don't take from your frame rate either; a villager waits a frame or two
for the answer.

Stairs and ladders near villagers are joined into that map (`StairLinks`), so paths go up and down them; villagers
climb ladders both ways. Stairs are looked at a few at a time, within half a millisecond a frame, so a big staircase
or a new base doesn't cause a stutter. When you build or take something down, the map there is redone at once. Villagers walk
through tamed animals instead of pushing them about (`PassThroughTames`), through each other and through you, and you
through them, so nobody gets shoved about in a doorway (`PassThroughPeople`), and their swings never dig or raise the
ground (`NoDigging`). A villager who gets no closer to where they're going for 5 seconds (and reaches no corner of
their way) is moved there, or after 10 seconds when you're within 40 m (`StuckTeleportSeconds`,
`StuckTeleportSecondsWatched`, `TeleportMinPlayerDistance`).

**Out of the water.** A villager who ends up swimming (at work, or following you while you're on land) looks for the
nearest dry ground low enough to climb onto, such as a beach, a low bank or a dock's edge, and swims straight to it,
leaning toward where they were headed. At the edge they climb out, as you would with a jump. A bank they can't reach is
skipped for a while; after 45 seconds in the water they climb out at the best spot found. Followers stay with you when
you swim, and board your ship when you're on one.

**Paths.** In a settlement with paved ground (the hoe's paving) or outdoor wood and stone floors such as boardwalks,
villagers keep to the paths for trips inside it instead of cutting across yards and fields. They take a path even when
it's up to about twice as long as the straight way (`PathCost` 0.5; 1 makes paths not matter). House floors don't
count, and newly paved ground counts within a few seconds. Turn it off with `PreferPaths`. With RustyMods' **Useful
Paths** installed, villagers also get the speed it gives players on paved ground, floors, dirt and so on, from its own
settings (`PathSpeed`); Useful Paths on its own only speeds up players. Trips between settlements are unchanged.

**PerformanceMode** is set on each PC, for the villagers that PC runs. On **Balanced** (the default):
- followers decide twice a second and workers about one and a half times a second; villagers more than 60 m from
  everyone decide once a second;
- paths are planned again soon when where they're going moves on (you, an enemy) or they've been pushed off the way;
- a place they've twice failed to find a way to is left alone for a minute, or until something is built or taken
  down;
- path searches and settlement-map building get a share of each frame's time (`PathMsPerFrame` 1 ms,
  `MapMsPerFrame` 1.5 ms) instead of a fixed count, so a fast PC does more each frame and a slow one less;
- villagers don't run into sharp corners;
- a worker's job runs twice a second (every 2 s when nobody is within 60 m), not every frame; in between they keep
  walking where it sent them, steered ten times a second. While chopping, mining or chasing prey it runs about three
  times a second wherever they are, so work isn't slower. A worker with nothing to do looks again after about 4 s, or
  as soon as new work turns up on their settlement's work board;
- each settlement keeps a work board for each kind of work (trees to fell, rocks to mine, ripe crops, things to
  pick, logs and stumps): the job's rules (stock limits, forest markers, which rocks count) are checked once for the
  whole settlement every couple of seconds, and each worker just takes the nearest one nobody else has claimed.

**High** is for strong PCs:
- followers decide four times a second, and fights are decided two to three times as often;
- villagers far from you still fight with their own combat (roles, blocking, retreating) when an enemy is near;
- twice the time per frame for paths and maps;
- workers go straight on to the next crop, spot or item instead of pausing, and wait less after finding nothing;
- jobs run four times a second (every second far from everyone), and idle workers look again after about 3 s. On
  **Low**, jobs run every 0.75 s (2.5 s far away), and idle workers look again after about 5 s.

**Low** does about half as much as Balanced, for weak PCs and busy servers. To see what it costs, type
`villager_perf` in the console (F5): it measures for 30 seconds and writes a table to the log. The table also says how often the game
paused to clean up memory, which villager cost the most (and what it was doing), the longest single job run, and the
longest time spent reading a settlement's building pieces again (and whether a villager's job run paid for it).

---

## Reporting problems

When something goes wrong, the most useful things to send are:

1. **What happened:** what you did, what you expected, and what the villager did instead.
2. **Your log:** `BepInEx/LogOutput.log`, from the session where it happened.
3. **For a job problem:** first turn on `JobLog` under `[7 - Debug]` in the config. It writes one line each time a
   worker waits, gives up or gets stuck.

Useful console commands (F5):

| Command | What it shows |
|---|---|
| `villager_debug` | Everything about the villagers within 15 m |
| `villager_perf 30` | Measures how much time villagers take on your PC for 30 s, then writes a table to the log |
| `villager_jobs` | One line per working villager: their job, and what they're doing or waiting for |
| `villager_list` | All your villagers |
| `villager_path` / `villager_map` | Draws where villagers are walking / the settlement's walking map |
| `villager_goto` | Sends the villager you look at to the spot under your crosshair |
| `villager_spawn 3` | Spawns three wanderers next to you (host or admin) |
| `villager_level 10` | Sets the nearest villager's level (host or admin) |

---

## Building from source

Requires the .NET SDK (6 or newer).

1. Copy `Villagers/Environment.props.example` to `Villagers/Environment.props`.
2. Set `GamePath` to your Valheim folder and `BepInExPath` to a BepInEx folder that has Jötunn in its plugins (your
   mod manager profile's).
3. Optionally set `DeployDir` so each build is copied straight into your plugins folder.
4. Build:

   ```bash
   cd Villagers && dotnet build -c Release
   ```

   The mod is written to `Villagers/bin/Release/net462/Villagers.dll`.

The code is in `Villagers/src/`, one folder per area: `Jobs`, `Combat`, `Move`, `Settlement`, `Brain` and `UI`.

---

## Credits

An original mod. Some ideas came from other mods, but all the code here is our own:

- **Offline Companions Reborn** (MIT): pointing, idle life, the window layer, game rules for gear.
- **VillagePlebs** (MIT): requests and upgrades.
- **Innangard:** stances.
- **Vikings for Hire:** traits, needs, the quest board, doors, Do as I do.
- **Azumatt's Extended Player Inventory:** an optional link for extra quick slots, and its ring, belt and trinket
  categories for villagers' slots.
