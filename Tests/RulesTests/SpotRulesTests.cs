using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>The spots a farmer still has to sow, saved on the farmer.</summary>
    internal static class SpotRulesTests
    {
        private static SpotRules.Spot S(string seed, float x, float y, float z, float turn) => new SpotRules.Spot { Seed = seed, X = x, Y = y, Z = z, Turn = turn };

        private static void RoundTrip()
        {
            var list = new List<SpotRules.Spot> { S("CarrotSeeds", -1034.25f, 31.5f, 7.13f, 90f), S("Barley", 1f, 2f, 3f, 0f), S("CarrotSeeds", -1033.25f, 31.5f, 7.13f, 270f) };
            string text = SpotRules.Text(list);
            List<SpotRules.Spot> back = SpotRules.Parse(text);
            T.Eq(3, back.Count, "all back");
            T.Eq("CarrotSeeds", back[0].Seed, "by crop");
            T.Eq(-1034.25f, back[0].X, "to the centimetre");
            T.Eq(7.13f, back[0].Z, "and here");
            T.Eq(270f, back[1].Turn, "turned as it was");
            T.Eq("Barley", back[2].Seed, "the other crop");
            T.Eq(text, SpotRules.Text(back), "the same text again");
        }

        private static void Odd()
        {
            T.Eq(0, SpotRules.Parse("").Count, "none saved (a world from 1.5)");
            T.Eq(0, SpotRules.Parse(null).Count, "nothing at all");
            T.Eq(1, SpotRules.Parse("Barley|1,2,3|a,b,c,d|1,2,3,4;;|1,2,3,4").Count, "what can't be read is left out");
            var many = new List<SpotRules.Spot>();
            for (int i = 0; i < SpotRules.Most + 50; i++) many.Add(S("Barley", i, 0f, 0f, 0f));
            T.Eq(SpotRules.Most, SpotRules.Parse(SpotRules.Text(many)).Count, "not without end");
        }

        internal static void Register(List<KeyValuePair<string, Action>> tests)
        {
            tests.Add(new KeyValuePair<string, Action>("replanting: spots saved and read again", RoundTrip));
            tests.Add(new KeyValuePair<string, Action>("replanting: none, broken, too many", Odd));
        }
    }
}
