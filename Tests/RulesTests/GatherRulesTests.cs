using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Gathering until the chests labelled for an item are full.</summary>
    internal static class GatherRulesTests
    {
        private static void Full()
        {
            T.False(GatherRules.Full(0, 0), "no chest labelled for it: never full");
            T.False(GatherRules.Full(3, 1), "one of three has room");
            T.True(GatherRules.Full(3, 0), "all three are full");
        }

        private static bool Leave(string[] gives, params string[] full) =>
            GatherRules.LeaveIt(GatherRules.WorkedFor(gives, x => x != "WitheredBone", GatherRules.Filler), x => Array.IndexOf(full, x) >= 0);

        private static void Sources()
        {
            var copper = new[] { "Stone", "CopperOre" };
            T.True(Leave(copper, "CopperOre"), "copper is full: its stone is no reason to dig on");
            T.False(Leave(copper, "Stone"), "stone is full, copper isn't");
            T.True(Leave(new[] { "Stone" }, "Stone"), "a plain rock with stone full");
            T.False(Leave(new[] { "Stone" }, "CopperOre"), "a plain rock with room for stone");
            T.False(Leave(new[] { "Wood", "FineWood" }, "Wood"), "a birch still gives fine wood");
            T.True(Leave(new[] { "Wood", "FineWood" }, "Wood", "FineWood"), "both full");
            T.True(Leave(new[] { "IronScrap", "WitheredBone" }, "IronScrap"), "what the job doesn't store doesn't count");
            T.False(Leave(new string[0], "Wood"), "one that gives nothing known is worked");
        }

        private static void Forest()
        {
            List<string> l = GatherRules.Plenty(new Dictionary<string, float> { { "Wood", 400f }, { "FineWood", 100f }, { "BeechSeeds", 8f } });
            T.Eq(2, l.Count, "the seeds are no reason for a trip");
            T.True(l.Contains("FineWood"), "a quarter as much is");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("gather: until every labelled chest is full", Full));
            to.Add(new KeyValuePair<string, Action>("gather: which trees and rocks are left", Sources));
            to.Add(new KeyValuePair<string, Action>("gather: what a forest is worth a trip for", Forest));
        }
    }
}
