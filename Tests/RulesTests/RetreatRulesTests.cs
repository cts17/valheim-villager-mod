using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>When a hurt villager backs off. Numbers from the Elder fight (Ingrid 184 health, Geir 284).</summary>
    internal static class RetreatRulesTests
    {
        private const float Seconds = 8f, Cooldown = 60f, Low = 0.25f;

        private static RetreatChange Step(ref RetreatState st, float now, float hp, float max, float worst) =>
            RetreatRules.Update(ref st, now, hp, max, Low, worst, Seconds, Cooldown);

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string name, Action a) => tests.Add(new KeyValuePair<string, Action>(name, a));

            Add("healthy, small hits: fights on", () =>
            {
                RetreatState st = default;
                T.Eq(RetreatChange.Same, Step(ref st, 10f, 150f, 184f, 30f), "change");
                T.False(st.On, "on");
            });

            Add("below its line: backs off, hurt", () =>
            {
                RetreatState st = default;
                T.Eq(RetreatChange.Started, Step(ref st, 10f, 40f, 184f, 10f), "change");
                T.Eq(RetreatWhy.Hurt, st.Why, "why");
                T.Eq(18f, st.Until, "until");
                T.Eq(70f, st.NextAt, "next");
            });

            Add("one more hit like the last would put it down: backs off above its line", () =>
            {
                RetreatState st = default;
                // Ingrid at 80 of 184 (43 %) after a 75 hit: 75 x 1.15 = 86 >= 80
                T.Eq(RetreatChange.Started, Step(ref st, 10f, 80f, 184f, 75f), "change");
                T.Eq(RetreatWhy.OneMoreHit, st.Why, "why");
            });

            Add("a hit with room to spare: fights on", () =>
            {
                RetreatState st = default;
                T.Eq(RetreatChange.Same, Step(ref st, 10f, 109f, 184f, 75f), "109 > 86");
                T.True(RetreatRules.OneHitFromDown(86f, 75f), "86 <= 86.25");
                T.False(RetreatRules.OneHitFromDown(87f, 75f), "87");
                T.False(RetreatRules.OneHitFromDown(5f, 0f), "no hits: nothing to read");
            });

            Add("once a minute, however hurt", () =>
            {
                RetreatState st = default;
                Step(ref st, 10f, 40f, 184f, 10f);
                T.Eq(RetreatChange.Ended, Step(ref st, 18f, 40f, 184f, 10f), "time up");
                T.Eq(RetreatChange.WantedTooSoon, Step(ref st, 30f, 40f, 184f, 10f), "too soon");
                T.False(st.On, "on");
                T.Eq(RetreatChange.Started, Step(ref st, 70f, 40f, 184f, 10f), "a minute on");
            });

            Add("a hurt retreat ends early once healed, unless one hit would still put it down", () =>
            {
                RetreatState st = default;
                Step(ref st, 10f, 40f, 184f, 10f);
                T.Eq(RetreatChange.Ended, Step(ref st, 12f, 80f, 184f, 10f), "healed to 43 %");
                st = default;
                Step(ref st, 10f, 40f, 184f, 75f);
                T.Eq(RetreatChange.Same, Step(ref st, 12f, 80f, 184f, 75f), "43 %, but 75 still puts it down");
                T.True(st.On, "on");
            });

            Add("off when RetreatSeconds is 0", () =>
            {
                RetreatState st = default;
                T.Eq(RetreatChange.Same, RetreatRules.Update(ref st, 10f, 10f, 184f, Low, 75f, 0f, Cooldown), "change");
                T.False(st.On, "on");
            });

            Add("stars: the game's damage factor", () =>
            {
                T.Eq(1f, RetreatRules.LevelFactor(1), "no star");
                T.Eq(1.5f, RetreatRules.LevelFactor(2), "one star");
                T.Eq(2f, RetreatRules.LevelFactor(3), "two stars");
                T.Eq(1f, RetreatRules.LevelFactor(0), "never below 1");
                T.Eq(100f, RetreatRules.BaseHit(150f, 2), "a one-star 150 is a no-star 100");
            });

            Add("armor: the game's formula", () =>
            {
                T.Eq(80f, RetreatRules.ArmorCut(100f, 20f), "armor under half the hit: minus the armor");
                T.Eq(12.5f, RetreatRules.ArmorCut(50f, 50f), "armor over half: 50 x 50/200");
                T.Eq(100f, RetreatRules.ArmorCut(100f, 0f), "no armor");
                T.Eq(0f, RetreatRules.ArmorCut(0f, 30f), "no hit");
            });

            Add("a known big hit close by counts, through its own armor", () =>
            {
                TargetSituation s = new TargetSituation();
                s.Enemies.Add(new EnemyFacts { InNear = true, Dist = 4f, KnownHit = 150f });               // the Elder, its pick
                s.Enemies.Add(new EnemyFacts { InNear = true, Dist = 3f, KnownHit = 300f });               // idle, not after it
                s.Enemies.Add(new EnemyFacts { InNear = true, Dist = 15f, KnownHit = 400f, After = Victim.Me }); // too far
                T.Eq(130f, RetreatRules.KnownThreat(s, 0, 20f), "its pick, 150 - 20 armor");
                T.Eq(0f, RetreatRules.KnownThreat(s, -1, 20f), "no pick, nothing after it close");
                EnemyFacts after = s.Enemies[1];
                after.After = Victim.Me;
                s.Enemies[1] = after;
                T.Eq(280f, RetreatRules.KnownThreat(s, 0, 20f), "the one after it hits harder");
            });

            Add("knowing the stomp: backs off before taking one", () =>
            {
                // Ingrid, 184 health at 100, has taken nothing yet; the Elder's stomp is known as 130 through her armor
                RetreatState st = default;
                T.Eq(RetreatChange.Started, Step(ref st, 10f, 100f, 184f, 130f), "change");
                T.Eq(RetreatWhy.OneMoreHit, st.Why, "why");
            });

            Add("a tank holds when hurt, but not one hit from down", () =>
            {
                RetreatState hurt = new RetreatState { Why = RetreatWhy.Hurt, Until = 20f };
                T.False(RetreatRules.BacksOff(hurt, true, false), "tank, root");
                T.True(RetreatRules.BacksOff(hurt, true, true), "tank, the Elder");
                T.True(RetreatRules.BacksOff(hurt, false, false), "melee, root");
                RetreatState oneHit = new RetreatState { Why = RetreatWhy.OneMoreHit, Until = 20f };
                T.True(RetreatRules.BacksOff(oneHit, true, false), "tank, one hit from down");
                T.False(RetreatRules.BacksOff(default, false, true), "no retreat");
            });
        }
    }
}
