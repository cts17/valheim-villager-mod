using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Recipes that need only one of what they list.</summary>
    internal static class OneOfRulesTests
    {
        private static void Picks()
        {
            T.Eq(1, OneOfRules.Pick(new[] { 1, 1, 1 }, new[] { 0, 3, 0 }), "the only fish there is");
            T.Eq(2, OneOfRules.Pick(new[] { 1, 1, 1 }, new[] { 2, 0, 9 }), "the one there's most of");
            T.Eq(0, OneOfRules.Pick(new[] { 2, 10 }, new[] { 5, 9 }), "too few doesn't count");
            T.Eq(-1, OneOfRules.Pick(new[] { 2, 2 }, new[] { 1, 1 }), "two halves aren't one");
            T.Eq(-1, OneOfRules.Pick(new[] { 0 }, new[] { 5 }), "not an ingredient at this quality");
        }

        private static void Makes()
        {
            T.Eq(1, OneOfRules.Made(1, 1, 1f, 0), "a small fish");
            T.Eq(5, OneOfRules.Made(1, 5, 1f, 0), "the biggest");
            T.Eq(4, OneOfRules.Made(2, 2, 0.5f, 1), "half as much again, plus the ingredient's own extra");
            T.Eq(1, OneOfRules.Made(1, 0, 1f, 0), "no quality set");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("any one ingredient: which", Picks));
            to.Add(new KeyValuePair<string, Action>("any one ingredient: how many come out", Makes));
        }
    }
}
