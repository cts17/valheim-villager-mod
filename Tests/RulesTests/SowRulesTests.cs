using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Farmers pick a whole field, then sow it a square at a time.</summary>
    internal static class SowRulesTests
    {
        private static void Field()
        {
            T.True(SowRules.PickFirst(1f, 1f), "the next plant");
            T.True(SowRules.PickFirst(0f, 12f), "across the field");
            T.False(SowRules.PickFirst(9f, 9f), "another field waits its turn");
        }

        private static void Square()
        {
            T.Eq(0, SowRules.More(1), "a beginner sows one at a time");
            T.False(SowRules.InSquare(0f, 0.5f, 1, 1f), "with none beside it");
            T.Eq(3, SowRules.More(2), "two by two");
            T.Eq(48, SowRules.More(7), "seven by seven");
            T.True(SowRules.InSquare(-1f, 1f, 3, 1f), "a corner of three by three");
            T.False(SowRules.InSquare(2f, 0f, 3, 1f), "past its edge");
            T.True(SowRules.InSquare(3.6f, -3.6f, 7, 1.2f), "a corner of seven by seven");
        }

        private static void Changed()
        {
            T.False(SowRules.CropChanged("CarrotSeeds", null), "outside any field the same crop goes back");
            T.False(SowRules.CropChanged("CarrotSeeds", new List<string>()), "a field on Auto too");
            T.False(SowRules.CropChanged("CarrotSeeds", new List<string> { "CarrotSeeds" }), "the field still wants carrots");
            T.True(SowRules.CropChanged("CarrotSeeds", new List<string> { "TurnipSeeds" }), "the field was set to turnips");
            T.True(SowRules.CropChanged("Carrot", new List<string> { "CarrotSeeds" }), "carrots grown for seed aren't carrots");
            T.False(SowRules.CropChanged("CarrotSeeds", new List<string> { "TurnipSeeds", "CarrotSeeds" }), "one of its two gates wants carrots");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("sowing: pick the field first", Field));
            to.Add(new KeyValuePair<string, Action>("sowing: a square at a time", Square));
            to.Add(new KeyValuePair<string, Action>("sowing: a field set to another crop", Changed));
        }
    }
}
