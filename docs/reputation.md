# Settlement reputation (1.8.0, test version)

Build your settlement your own way: a tier asks for reputation and villagers, not for set buildings. Getting a tier past the bosses you've beaten is possible, but incredibly hard.

Turn on `SettlementReputation` in `villagers.cfg`. It's off by default, and with it off nothing changes.

**Not checked yet:** the sums are tested. Buildings, days, prices, raids, restarts and two games at once are tested too, but only in a stand-in for the game. Nothing here has been built against Valheim or played.

## What a tier takes

| | Outpost | Homestead | Hamlet | Settlement | Village | Town |
|---|---|---|---|---|---|---|
| Villagers at work | 3 | 6 | 10 | 12 | 14 | 16 |
| Its boss | Eikthyr | the Elder | Bonemass | Moder | Yagluth | the Queen |
| Reputation, with the bosses up to it beaten | 20 | 60 | 120 | 200 | 300 | 420 |
| Reputation, one tier past the bosses beaten | 200 | 420 | 660 | 920 | 1200 | 1500 |
| Reputation, two tiers past | | 2200 | 3420 | 4660 | 5920 | 7200 |

The step to a tier costs 10 times the usual until its boss is beaten, and each step past that 5 times as much again. When the boss falls the price is back to the usual, so what you'd saved counts at once. The bosses are the ones in `TierBosses`.

## What gives reputation

| What | How much | Limit |
|---|---|---|
| The first building of a kind, once it's in use | 15 | once per kind |
| A second one of that kind | 5 | once per kind |
| A day with everyone fed, in a bed, paid and happy (75% or more) | up to 1.2, a quarter for each | none |
| Each kind of building in use that day | 0.15 | once per kind |
| A quest from the settlement's board | 2 | these three together: 40 in a season of 10 days |
| A raid held off | 3 | |
| A feast | 2 | |
| A worker leaves because they're unhappy | -10 | |

In use means a House somebody sleeps in, a Storehouse with a chest, and any other with somebody of its own who works there.

Buildings give only for more than you ever had in use at once. Building one again, changing its sign, or sending a worker from one to the next gives nothing.

Days the settlement isn't loaded go by the last one it was, 3 at most each time.

## How long each tier takes

Worked out, not played. A game day is 30 minutes at most, less if you sleep.

**As fast as the bosses allow.** The day of your world on which each tier can be raised:

| | Outpost | Homestead | Hamlet | Settlement | Village | Town |
|---|---|---|---|---|---|---|
| Every boss already beaten, a building every 10 days | 10 | 26 | 46 | 70 | 98 | 126 |
| Every boss already beaten, a building every 5 days, a few deeds | 5 | 12 | 22 | 35 | 50 | 68 |
| A boss every 25 days, from day 10 | 10 | 35 | 60 | 85 | 110 | 135 |
| A boss every 15 days, from day 10, a building every 5 days, a few deeds | 10 | 25 | 40 | 55 | 70 | 85 |

With bosses falling at that pace, each tier opens the day its boss does.

**One tier past the bosses.** The days it takes, from the day you reach the tier before it with every building you have hands for:

| | Outpost | Homestead | Hamlet | Settlement | Village | Town |
|---|---|---|---|---|---|---|
| Ordinary days | 123 | 150 | 186 | 259 | 353 | 426 |
| A few deeds | 58 | 87 | 119 | 170 | 231 | 278 |
| Every deed there's room for | 31 | 52 | 75 | 108 | 146 | 176 |

**A second tier past them** takes about 1,000 to 2,100 days more, or 330 to 880 with every deed there's room for.

It takes for granted:

- a settlement at 85% of a perfect day, with its villagers there in time
- a few deeds: about three quests every four days. Every deed there's room for: 40 a season
- you near often enough that no more than 3 days at a time go unseen

Too easy or too hard? `ReputationAhead` and `ReputationFurther` set how dear a tier past the bosses is. `ReputationMarks` is the usual price, and `ReputationNewBuilding` what a building gives.

## Things I chose

- **10 times and 5 times.** At 5 and 5 a full settlement with a few deeds got to Homestead without the Elder in 31 days, as its buildings had paid most of it.
- **A boss gives nothing by itself.** An earlier draft gave 40 and made the rest 20% faster. That only made the next tier past the bosses easier, so now the price is all a boss changes.
- **Prestige** stands in for the villagers a tier asks for, but not for the reputation. It would be a way round the bosses otherwise.
- **A settlement you already have** keeps its tier. It starts with what that tier usually takes, or with what its buildings are worth if that's more.
- **Bosses still decide** what traders sell, which quests you're offered and how far villagers level quickly.
- **No player is needed.** The rules ask only how the settlement is doing, not whose it is or who is near.

## Still tied to tiers

Buildings and jobs open at the tiers they always did, which leaves less choice early on:

- **Camp:** House, Storehouse
- **Outpost:** Tavern, Blacksmith, Smelter, Tannery, Farm
- **Homestead:** Brewery, Market, Dock, Barracks
- **Hamlet:** Religious site

## What to try

Back up the world first. `vlg_reputation` in the console shows where the settlement you're in stands. `vlg_reputation 60` sets it (admins only).

1. **Off.** Load your world with the setting off. The Tier page still asks for the boss and the set buildings.
2. **On, in your world.** Turn it on. Your settlement keeps its tier. The Tier page asks only for reputation and workers.
3. **The price.** Look at a tier whose boss you haven't beaten. The high price shows, and under it the usual one with the boss that brings it back.
4. **The mouseovers.** Rest the mouse on Buildings in use and on Each day. Each building is counted, and the ones nobody works in are named.
5. **A new building.** Build a kind you don't have and give somebody a job there. Within half a minute the reputation goes up by 15.
6. **No farming it.** Take its sign down and hang it again, or change it to another kind. Nothing is added.
7. **A second one.** A second Tavern gives 5, but only with a second cook.
8. **A day.** Sleep or wait until morning. The reputation goes up by about what Each day said. Small days may take two to show.
9. **A bad day.** Empty the Tavern's food. Each day drops once people are hungry.
10. **Away.** Note the number, stay far off for five days, and come home. Three days were added, not five.
11. **Deeds.** Hand in a quest, lay a feast, hold off a raid (`event army_eikthyr`). Each adds to it once.
12. **A boss.** Beat the next one. A line at the top left says the tier's new price. With enough saved, you can raise at once.
13. **Prestige.** A companion's prestige alone no longer raises a tier without the reputation.
14. **An unhappy worker leaves.** It costs 10. Under your tier's usual price newcomers stay away, and the Tier page says so.
15. **Restart.** Save, quit and come back. The number is the same.
16. **Two players.** Hand in a quest while the other one is nearest the stone. It counts once, and you both see it.
17. **Off again.** Bosses raise tiers again. Back on, what you'd earned is still there.

## Settings

All start with `Reputation`: `Marks`, `Ahead`, `Further`, `NewBuilding`, `SecondBuilding`, `Life`, `Building`, `AwayDays`, `Quest`, `Raid`, `Feast`, `Leaver`, `SeasonMax` and `SeasonDays`.
