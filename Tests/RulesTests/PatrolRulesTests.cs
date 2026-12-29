using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Where a guard's round may go: not through water, not over a ledge, not up a cliff.</summary>
    internal static class PatrolRulesTests
    {
        private const float Sea = 30f;
        private static bool Step(float from, float to, float flat = 0.2f, bool built = false, bool drop = false) => PatrolRules.Step(from, to, flat, built, drop, Sea);

        private static void Water()
        {
            T.True(Step(32f, 32f), "level ground");
            T.False(Step(30.3f, 30.1f), "down into the wash");
            T.False(Step(29.7f, 29.7f), "wading");
            T.False(Step(29.7f, 30.4f, 1f, true), "from the water onto a dock");
            T.True(Step(30.6f, 30.6f, 0.2f, true), "along a dock");
        }

        private static void Cliffs()
        {
            T.True(Step(40f, 40.1f), "a slope of 27 degrees");
            T.False(Step(40f, 40.2f), "a slope of 45 degrees");
            T.False(Step(40.2f, 40f), "nor down it");
            T.True(Step(40f, 40.2f, 0.283f), "the same rise corner to corner is less steep");
            T.True(Step(40f, 40.2f, 0.2f, true), "stairs may be as steep as they're built");
            T.False(Step(40f, 38f, 0.2f, false, true), "never off a ledge");
            T.False(Step(40f, 38f, 0.2f, true, true), "nor off a floor");
        }

        private static void Parts()
        {
            T.True(PatrolRules.KeepsToMiddle(5000f, 5000f), "one piece of land");
            T.True(PatrolRules.KeepsToMiddle(900f, 9000f), "the village's own bank, with a bigger one over the river");
            T.False(PatrolRules.KeepsToMiddle(30f, 9000f), "the stone on a rock: the land round it");
            T.True(PatrolRules.KeepsToMiddle(100f, 300f), "a small islet is all there is");
        }

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            tests.Add(new KeyValuePair<string, Action>("Patrol: dry ground only", Water));
            tests.Add(new KeyValuePair<string, Action>("Patrol: no cliffs or ledges", Cliffs));
            tests.Add(new KeyValuePair<string, Action>("Patrol: the part of the settlement they keep to", Parts));
        }
    }
}
