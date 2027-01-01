# Prompt for the desktop session

```
Build the settlement tech tree into my local Villagers version (1.7.0), so that it looks like the rest of the mod's windows.

Everything you need is on GitHub, in cts17/valheim-villager-mod, branch claude/project-thread-ll1aoy:
- docs/tech-tree/README.md: the rules, where the mod gates things today, how the window should look, tests and a play list
- docs/tech-tree/tree.json: all 50 choices with prices, needs, texts and positions
- docs/tech-tree/window-*.jpg: how it should look in the settlement's window
- the settlement reputation (docs/reputation.md, setting SettlementReputation): code the tree rests on, not built against Valheim or played yet

Work in this order:
1. Start from my local version, not from main. Commit what I have locally first, on its own branch, so nothing gets lost.
2. Bring in only what's new on that branch: fetch it, then cherry-pick d2ad379..origin/claude/project-thread-ll1aoy. That range is the reputation and the docs. Don't merge main, and don't bring in 1.6.4 to 1.12. Where something conflicts, keep my local work and fit the reputation around it. Pick the version number that follows mine.
3. Build it against the game and run Tests/RulesTests. Fix what the reputation breaks before you start on the tree.
4. Read docs/tech-tree/README.md and look at the three pictures. Then read my local Villagers/src/UI. Where my local windows differ from what the README says, my local ones win: same kit, same colours, same buttons, same short wording.
5. Write the rules first, with their tests. Then saving and the checks that unlock things. Then the Tree tab. Commit after each.
6. Leave out the six choices marked "later" in tree.json. Include Builders only if villagers can build blueprints in my version.
7. Keep SettlementTree off by default. With it off, nothing may change. My existing settlements must keep every job and building they have.
8. Build it, run the tests, and install it in my test profile only. Don't push to main, publish a release or touch the server.

Ask me one thing before you change it: a Homestead has work for 9, but Hamlet asks for 10 workers. The suggestion is to make Hamlet ask for 9.

When you're done, tell me in a few lines what you built, what you did differently from the README and why, and what you couldn't check. Then give me the play list from the README, adjusted to what you built.
```
