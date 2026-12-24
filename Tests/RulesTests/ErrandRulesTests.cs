using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>A wanderer's keys: Shift+E hires, E is for their errand.</summary>
    internal static class ErrandRulesTests
    {
        private static void Keys()
        {
            T.True(ErrandRules.Hires(true), "Shift+E hires");
            T.False(ErrandRules.Hires(false), "E never does");
            T.True(ErrandRules.Welcomes(true), "Shift+E lets a stranger stay");
            T.False(ErrandRules.Welcomes(false), "E sends them away");
        }

        private static void Hunt()
        {
            T.Eq(ErrandRules.Step.None, ErrandRules.Next(false, true, 0, -1, 0, 0), "no errand");
            T.Eq(ErrandRules.Step.TakeOn, ErrandRules.Next(true, true, 5, -1, 0, 0), "not taken on");
            T.Eq(ErrandRules.Step.Hunting, ErrandRules.Next(true, true, 5, 0, 0, 0), "just taken on");
            T.Eq(ErrandRules.Step.Hunting, ErrandRules.Next(true, true, 5, 4, 0, 0), "one to go");
            T.Eq(ErrandRules.Step.Done, ErrandRules.Next(true, true, 5, 5, 0, 0), "done");
            T.Eq(ErrandRules.Step.Done, ErrandRules.Next(true, true, 5, 9, 0, 0), "more than enough");
        }

        private static void Fetch()
        {
            T.Eq(ErrandRules.Step.Bring, ErrandRules.Next(true, false, 2, -1, 0, 0), "nothing on you");
            T.Eq(ErrandRules.Step.HandOver, ErrandRules.Next(true, false, 2, -1, 0, 1), "one on you");
            T.Eq(ErrandRules.Step.Bring, ErrandRules.Next(true, false, 2, -1, 1, 0), "one to go, none on you");
            T.Eq(ErrandRules.Step.Done, ErrandRules.Next(true, false, 2, -1, 2, 3), "done: the rest stay yours");
            T.Eq(1, ErrandRules.Hand(2, 1, 5), "no more than they want");
            T.Eq(1, ErrandRules.Hand(3, 0, 1), "what you have");
            T.Eq(0, ErrandRules.Hand(2, 2, 5), "nothing once done");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("wanderers: Shift+E hires, E doesn't", Keys));
            to.Add(new KeyValuePair<string, Action>("wanderers: E on a hunt", Hunt));
            to.Add(new KeyValuePair<string, Action>("wanderers: E on something to bring", Fetch));
        }
    }
}
