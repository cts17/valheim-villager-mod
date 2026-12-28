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

        private static void Setting()
        {
            T.Eq(0, StockRules.SetMin(-5), "no less than none left for you");
            T.Eq(StockRules.Top, StockRules.SetMin(99999), "nor past the top");
            T.Eq(60, StockRules.SetMax(60), "a maximum as typed");
            T.Eq(StockRule.NoMax, StockRules.SetMax(0), "none is no maximum, never has its own switch");
            T.Eq(StockRules.Top, StockRules.SetMax(99999), "a maximum stops at the top too");
        }

        private static void Slider()
        {
            T.Eq(20, StockRules.SliderTop(1, 0), "gear goes to 20");
            T.Eq(100, StockRules.SliderTop(10, 0), "small stacks to 100");
            T.Eq(1000, StockRules.SliderTop(50, 0), "big stacks to 1000");
            T.Eq(1000, StockRules.SliderTop(10, 450), "further once the number is there");
            T.Eq(StockRules.Top, StockRules.SliderTop(50, 5000), "never past the top");
        }

        private static void RunningLow()
        {
            T.True(StockRules.Low(9, 0, 20, 0), "less than half of what's made up to");
            T.False(StockRules.Low(10, 0, 20, 0), "half is enough");
            T.True(StockRules.Low(4, 0, StockRule.NoMax, 10), "no maximum: the stock wanted counts");
            T.True(StockRules.Low(50, 50, StockRule.NoMax, 0), "down to what's left for you");
            T.False(StockRules.Low(0, 50, 0, 50), "what's never made isn't short");
            T.False(StockRules.Low(0, 0, StockRule.NoMax, 0), "nothing asked: nothing short");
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
            T.True(StockRules.MayMake(StockRules.SetMax(1), true, false, false), "any amount turns a crafted item on");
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
            to.Add(new KeyValuePair<string, Action>("stock: setting what's left for you, what's made", Setting));
            to.Add(new KeyValuePair<string, Action>("stock: how far a slider goes", Slider));
            to.Add(new KeyValuePair<string, Action>("stock: running low", RunningLow));
            to.Add(new KeyValuePair<string, Action>("stock: what may be used or made", Meaning));
            to.Add(new KeyValuePair<string, Action>("stock: a maximum is for crafting, not gathering", Gathering));
            to.Add(new KeyValuePair<string, Action>("stock: crafted items are off until turned on", Defaults));
            to.Add(new KeyValuePair<string, Action>("stock: items by type", Kinds));
        }
    }
}
