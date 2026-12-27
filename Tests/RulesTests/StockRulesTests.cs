using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>The Stock tab's minimum and maximum.</summary>
    internal static class StockRulesTests
    {
        private static void Text()
        {
            var d = StockRules.Parse("Wood:50:500,Coal:20:-,Bronze:0:0,Stone:0:-, junk, Tin:x:3");
            T.Eq(3, d.Count, "empty and broken entries are left out");
            T.Eq(50, d["wood"].Min, "minimum, any case");
            T.Eq(500, d["Wood"].Max, "maximum");
            T.Eq(StockRule.NoMax, d["Coal"].Max, "no maximum");
            T.Eq(0, d["Bronze"].Max, "a maximum of none at all is kept");
            T.Eq("Wood:50:500,Coal:20:-,Bronze:0:0", StockRules.ToText(d), "and back");
            T.Eq(0, StockRules.Parse(null).Count, "nothing set");
        }

        private static void Steps()
        {
            T.Eq(1, StockRules.Step(false, false), "a click");
            T.Eq(10, StockRules.Step(true, false), "Shift");
            T.Eq(100, StockRules.Step(false, true), "Ctrl");
            T.Eq(0, StockRules.StepMin(5, -10), "no less than none");
            T.Eq(StockRules.Top, StockRules.StepMin(9950, 100), "nor past the top");
        }

        private static void StepsMax()
        {
            T.Eq(10, StockRules.StepMax(StockRule.NoMax, 10), "first click up");
            T.Eq(StockRule.NoMax, StockRules.StepMax(StockRule.NoMax, -10), "down from no maximum: still none");
            T.Eq(60, StockRules.StepMax(50, 10), "up");
            T.Eq(0, StockRules.StepMax(50, -100), "stops at none first");
            T.Eq(StockRule.NoMax, StockRules.StepMax(0, -1), "then it's off");
        }

        private static void Meaning()
        {
            T.Eq(0, StockRules.Spare(40, 50), "under the minimum: nothing to use");
            T.Eq(10, StockRules.Spare(60, 50), "only what's above it");
            T.True(StockRules.Full(0, 0), "a maximum of 0 is always reached");
            T.False(StockRules.Full(9000, StockRule.NoMax), "no maximum never is");
            T.Eq(3, StockRules.Room(47, 50), "room for three more");
            T.Eq(0, StockRules.Room(60, 50), "over it");
            T.Eq(20, StockRules.Goal(20, 50), "a list asking for less");
            T.Eq(50, StockRules.Goal(80, 50), "a list asking for more");
            T.Eq(0, StockRules.ExtraReserve(10, 50), "the minimum covers the reserve");
            T.Eq(10, StockRules.ExtraReserve(10, 0), "no minimum: the reserve as it was");
        }

        private static void Gathering()
        {
            T.False(StockRules.Never(50), "an amount to make up to doesn't stop gathering");
            T.False(StockRules.Never(StockRule.NoMax), "nothing set: they go on");
            T.True(StockRules.Never(0), "never is never");
        }

        private static void Defaults()
        {
            T.False(StockRules.MayMake(StockRule.NoMax, true, false, false), "a crafted item starts off");
            T.True(StockRules.MayMake(StockRule.NoMax, true, false, true), "the default crafts turn it on");
            T.True(StockRules.MayMake(5, true, false, false), "so does an amount of its own");
            T.True(StockRules.MayMake(StockRule.NoMax, true, true, false), "so does a building's list");
            T.False(StockRules.MayMake(0, true, true, true), "never is never");
            T.True(StockRules.MayMake(StockRule.NoMax, false, false, false), "gathering goes on by itself");
            T.False(StockRules.MayMake(0, false, false, false), "unless it's set to never");
            T.Eq(1, StockRules.StepMax(StockRule.NoMax, 1), "one click on + turns a crafted item on");
        }

        private static void Kinds()
        {
            T.Eq(StockKind.Metal, StockRules.KindOf("Bronze", StockTrait.None), "bars");
            T.Eq(StockKind.Building, StockRules.KindOf("Stone", StockTrait.Dropped | StockTrait.Picked), "stone, though golems drop it");
            T.Eq(StockKind.Animal, StockRules.KindOf("RawMeat", StockTrait.Dropped | StockTrait.Cooked), "raw meat");
            T.Eq(StockKind.Pickable, StockRules.KindOf("Raspberry", StockTrait.Eaten), "berries, though they're food");
            T.Eq(StockKind.Food, StockRules.KindOf("CookedMeat", StockTrait.Cooked | StockTrait.Eaten), "cooked food");
            T.Eq(StockKind.Metal, StockRules.KindOf("ModdedOre", StockTrait.Smelted | StockTrait.Picked), "another mod's ore");
            T.Eq(StockKind.Ammo, StockRules.KindOf("ArrowWood", StockTrait.Ammo), "arrows");
            T.Eq(StockKind.Other, StockRules.KindOf("Wisp", StockTrait.None), "anything else");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("stock: rules as text and back", Text));
            to.Add(new KeyValuePair<string, Action>("stock: a click is 1, Shift 10, Ctrl 100", Steps));
            to.Add(new KeyValuePair<string, Action>("stock: setting a maximum and taking it off", StepsMax));
            to.Add(new KeyValuePair<string, Action>("stock: what may be used or made", Meaning));
            to.Add(new KeyValuePair<string, Action>("stock: a maximum is for crafting, not gathering", Gathering));
            to.Add(new KeyValuePair<string, Action>("stock: crafted items are off until turned on", Defaults));
            to.Add(new KeyValuePair<string, Action>("stock: items by type", Kinds));
        }
    }
}
