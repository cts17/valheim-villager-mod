using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Someone who falls again before they have their things back.</summary>
    internal static class TombRulesTests
    {
        private static TombRules.Place P(float x, float z) => new TombRules.Place(x, 30f, z);

        private static void TwoTombs()
        {
            var older = new List<TombRules.Place>();
            T.True(TombRules.Fell(true, P(100, 0), false, P(0, 0), older, out TombRules.Place next), "the first time");
            T.Eq(100f, next.X, "goes for it");
            T.Eq(0, older.Count, "nothing before it");
            // on the way back with nothing on them
            T.True(TombRules.Fell(false, P(80, 0), true, P(100, 0), older, out next), "still has one");
            T.Eq(100f, next.X, "the first one");
            T.Eq(0, older.Count, "and only that");
            // and with something on them
            T.True(TombRules.Fell(true, P(80, 0), true, P(100, 0), older, out next), "two now");
            T.Eq(80f, next.X, "the latest first");
            T.Eq(1, older.Count, "then the first");
            T.Eq(100f, older[0].X, "where it was");
            older.Clear();
            T.False(TombRules.Fell(false, P(80, 0), false, P(0, 0), older, out _), "no gear, no tombstone");
        }

        private static void Text()
        {
            var list = new List<TombRules.Place> { P(-12.5f, 1034.25f), P(3, 4) };
            List<TombRules.Place> back = TombRules.Parse(TombRules.Text(list));
            T.Eq(2, back.Count, "both back");
            T.Eq(-12.5f, back[0].X, "x");
            T.Eq(1034.25f, back[0].Z, "z");
            T.Eq(0, TombRules.Parse("").Count, "none saved (a world from 1.5)");
            T.Eq(0, TombRules.Parse(null).Count, "nothing at all");
            T.Eq(1, TombRules.Parse("1,2;x,y,z;1,2,3").Count, "what can't be read is left out");
            var many = new List<TombRules.Place>();
            for (int i = 0; i < 9; i++) many.Add(P(i, i));
            T.Eq(TombRules.Most, TombRules.Parse(TombRules.Text(many)).Count, "not without end");
        }

        private static void Near()
        {
            var list = new List<TombRules.Place> { P(100, 0), P(10, 0), P(12, 0) };
            T.Eq(1, TombRules.Nearest(list, 9, 0, 25), "the nearest");
            T.Eq(-1, TombRules.Nearest(list, 50, 0, 25), "none in range");
        }

        internal static void Register(List<KeyValuePair<string, Action>> tests)
        {
            tests.Add(new KeyValuePair<string, Action>("tombs: a second fall keeps the first in mind", TwoTombs));
            tests.Add(new KeyValuePair<string, Action>("tombs: saved and read again", Text));
            tests.Add(new KeyValuePair<string, Action>("tombs: the nearest", Near));
        }
    }
}
