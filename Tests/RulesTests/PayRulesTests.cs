using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Who takes a worker's wages out of the chests.</summary>
    internal static class PayRulesTests
    {
        private static void WhoTakes()
        {
            T.Eq(true, PayRules.TakesOwn(false, false, false), "no Steward: their own");
            T.Eq(false, PayRules.TakesOwn(false, true, false), "a Steward: they wait to be paid");
            T.Eq(true, PayRules.TakesOwn(false, true, true), "on strike: they no longer wait for the Steward");
            T.Eq(true, PayRules.TakesOwn(true, true, false), "the Steward takes their own");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("wages: who takes them from the chests", WhoTakes));
        }
    }
}
