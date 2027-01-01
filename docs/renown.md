# Settlement renown (1.8.0, test version)

Off by default: `SettlementRenown`, in the same part of the settings as the tiers. While it's off, bosses raise tiers as before.

## What a tier takes

| Tier | Renown | Villagers at work | Work for at most |
|---|---|---|---|
| Camp | | | 3 |
| Outpost | 100 | 3 | 6 |
| Homestead | 200 | 5 | 9 |
| Hamlet | 300 | 7 | 12 |
| Settlement | 400 | 9 | 16 |
| Village | 500 | 11 | 20 |
| Town | 600 | 13 | 25 |

Nothing else is asked for: no boss, no building by name. A companion's prestige stands in for the villagers, not for the renown.

## What gives renown

| What | Renown | At most |
|---|---|---|
| A boss beaten, before or after the settlement was founded | 60 | 360, for six |
| A building in use | 10 | 170: one of each of 12 kinds, 5 more Houses |
| The first worker in a job | 5 | 85, for 17 jobs |
| A good day | 0.35 | no end |
| A quest 1, a raid held off 2, a feast 1 | | 10 together in 50 days |

- **In use** means a House somebody sleeps in, a Storage site with a chest, or any other with somebody who works there. Each worker counts for one building, even where their job has two.
- **Houses:** one counts in a Camp, one more with each tier, six in all.
- **Jobs:** each needs a worker of its own. One villager with two jobs counts for one.
- **A good day:** fed, housed, paid and happy are a quarter each. With 85% of it all, the day counts in full.
- **Days away:** up to 10 days you weren't there count like the last day you were.
- **Loss:** an unhappy worker who leaves costs 5. A tier never goes down.

## How long each tier takes

The day each tier is reached when every day is a good one. The rules tests work these out, without deeds.

| | Outpost | Homestead | Hamlet | Settlement | Village | Town |
|---|---|---|---|---|---|---|
| A boss every 50 days, one or two buildings and jobs with each | 50 | 100 | 150 | 200 | 250 | 300 |
| No boss at all | 186 | 312 | 437 | 572 | 743 | 1000 |
| A boss every 5 days, everything built the same day | 10 | 10 | 15 | 20 | 25 | 30 |
| A new settlement, all bosses beaten already | 1 | 1 | 1 | 43 | 175 | 300 |

A new settlement with all bosses beaten still needs 3, 5, then 7 villagers at work for its first three tiers, so in the game those take as long as finding them does.

## What to try

1. Turn `SettlementRenown` on. Your settlement should keep its tier.
2. Open the Tier page of the stone. Rest the mouse on Renown, Bosses, Buildings, Jobs, Each day, Deeds.
3. Build something new, with somebody to work in it. Within half a minute a line at the top left should say `+10`, or `+15` with a new job.
4. Tear it down to build it again: no renown.
5. Beat a boss away from home. The `+60` should be told when you're back.
6. Type `vlg_renown 200` to try a tier without the wait.
7. Place a second stone in a world with bosses beaten. It should start with 60 for each.
8. Turn the setting off: the old checklist is back.

## Still by bosses

What traders sell, which quests are offered, how far villagers level quickly.
