# Changelog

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
