using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    internal static class TripPlanRulesTests
    {
        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string name, Action a) => tests.Add(new KeyValuePair<string, Action>(name, a));
            void Near(float want, float got) => T.True(Math.Abs(want - got) < 0.02f, $"{want} expected, got {got}");

            Add("trips: five days of work for six take 90 foods, 30 meads", () =>
            {
                float total = TripPlanRules.Total(5, 0f, 1800f);
                T.Eq(90, TripPlanRules.Foods(6, total), "value");
                T.Eq(30, TripPlanRules.Meads(6, total), "value");
            });
            Add("trips: 2 km by sea makes that 102 foods, 36 meads", () =>
            {
                float total = TripPlanRules.Total(5, TripPlanRules.Travel(2000f, true), 1800f);
                T.Eq(102, TripPlanRules.Foods(6, total), "value");
                T.Eq(36, TripPlanRules.Meads(6, total), "value");
            });
            Add("trips: going without mead costs a tenth, half of it half that", () =>
            {
                Near(0.9f, TripPlanRules.MeadFactor(0, 6));
                Near(0.95f, TripPlanRules.MeadFactor(3, 6));
                Near(1f, TripPlanRules.MeadFactor(9, 6));
            });
            Add("trips: two guards bring a Swamp day from 12% to about 5%", () =>
            {
                Near(0.12f, TripPlanRules.Chance(1f, true, 0, 1f));
                Near(0.0533f, TripPlanRules.Chance(1f, true, 2, 1f));
                Near(0.04f, TripPlanRules.Chance(1f, false, 0, 1f));
                T.True(TripPlanRules.Chance(5f, true, 0, 1f) < 0.6f, "holds");
            });
            Add("trips: trouble is one of three things", () =>
            {
                T.Eq(Trouble.None, TripPlanRules.Roll(0.1f, 0.1f, 0f), "value");
                T.Eq(Trouble.Late, TripPlanRules.Roll(0.1f, 0.05f, 0.1f), "value");
                T.Eq(Trouble.Lost, TripPlanRules.Roll(0.1f, 0.05f, 0.5f), "value");
                T.Eq(Trouble.Wounded, TripPlanRules.Roll(0.1f, 0.05f, 0.9f), "value");
            });
            Add("trips: the load stops when the slots are full", () =>
            {
                Func<string, int> stack = s => s == "Stone" ? 50 : 30;
                var load = new Dictionary<string, int> { { "CopperOre", 45 } };
                T.Eq(15, TripPlanRules.Room(load, stack, "CopperOre", 2), "value");
                T.Eq(0, TripPlanRules.Room(load, stack, "Stone", 2), "value");
                T.Eq(50, TripPlanRules.Room(load, stack, "Stone", 3), "value");
                T.Eq(4, TripPlanRules.Share(18, 4), "value");
                T.Eq(1, TripPlanRules.Share(2, 4), "value");
            });
            Add("shaft: a third, all, then twice as much as the camp grows", () =>
            {
                Near(10f, SeamRules.Rate(30, 0));
                Near(30f, SeamRules.Rate(30, 1));
                Near(60f, SeamRules.Rate(30, 2));
                Near(0f, SeamRules.Rate(0, 2));
            });
            Add("shaft: a crew's days are dug once, however many come home", () =>
            {
                double day = 1800, from = 10000, end = from + 5 * day;
                float first = SeamRules.Dug(20f, 30f, day, 5000, from, end, 1f);
                Near(150f, first);                                                           // what lay there from before is gone
                Near(70f, SeamRules.Dug(first - 80f, 30f, day, end, from, end, 1f));         // the next of them
                Near(75f, SeamRules.Dug(0f, 30f, day, 0, from, end, SeamRules.NoProps));     // without wood
                Near(30f, SeamRules.Dug(0f, 30f, day, end, from + day, end + day, 1f));      // another crew, a day longer
            });
            Add("camps: a longer stay finds more of what grows back", () =>
            {
                double day = 1800, from = 10000;
                T.Eq(0, SeamRules.Regrown(day, 0, 0, from, from + day), "one day: what stood there");
                T.Eq(4, SeamRules.Regrown(day, 0, 0, from, from + 5 * day), "five days");
                T.Eq(3, SeamRules.Regrown(day, from + day, 0, from, from + 4 * day), "taken before: full again after a day");
                T.Eq(0, SeamRules.Regrown(day, 0, from + 5 * day, from, from + 5 * day), "counted for the first one home");
                T.Eq(0, SeamRules.Regrown(9 * day, 0, 0, from, from + 5 * day), "slow to grow");
                T.Eq(0, SeamRules.Regrown(0, 0, 0, from, from + 5 * day), "never grows back");
            });
            Add("shaft: wood only once the open rock falls short", () =>
            {
                T.Eq(0, SeamRules.Props(400f, 77f, 5, true), "enough rock");
                T.Eq(50, SeamRules.Props(100f, 77f, 5, true), "too little rock");
                T.Eq(0, SeamRules.Props(0f, 77f, 5, false), "no shaft");
                Near(0.75f, SeamRules.PropsFactor(25, 50));
                Near(1f, SeamRules.PropsFactor(0, 0));
            });
            Add("camps: how long the rock lasts reads plainly", () =>
            {
                T.Eq("Used up", SeamRules.Lasts(0f, 77f), "none");
                T.Eq("Less than a day", SeamRules.Lasts(40f, 77f), "half");
                T.Eq("About a day", SeamRules.Lasts(80f, 77f), "one");
                T.Eq("About 7 days", SeamRules.Lasts(520f, 77f), "seven");
            });
            Add("trips: times read plainly", () =>
            {
                T.Eq("40 min", TripPlanRules.Time(2400f), "value");
                T.Eq("1 h", TripPlanRules.Time(3600f), "value");
                T.Eq("2 h 41 min", TripPlanRules.Time(9660f), "value");
            });
            Add("camps: grow from campsite to work camp to lodge", () =>
            {
                var g = new CampGrowth();
                T.Eq("Campsite", g.Name, "value");
                g.Add(0, 8f);
                T.Eq("Work camp", g.Name, "value");
                g.Add(0, 4f);
                T.Eq("Mining camp", g.Name, "value");
                g.Add(1, 13f);
                T.Eq("Lumber lodge", g.Name, "value");
                Near(1.3f, g.LoadFactor(1));
                Near(1.2f, g.LoadFactor(0));
                Near(0.5f, g.Calm);
            });
            Add("camps: what they've grown to survives being saved", () =>
            {
                var g = new CampGrowth();
                g.Add(2, 3.5f);
                g.Add(4, 12f);
                CampGrowth back = CampGrowth.Parse(g.ToString());
                Near(3.5f, back.Days[2]);
                T.Eq(4, back.Known, "value");
                Near(0f, CampGrowth.Parse("rubbish").Total);
            });
            Add("voyage: a ship is where the clock says along her route", () =>
            {
                var line = new SeaLine(new List<SeaPoint> { new SeaPoint(0f, 0f), new SeaPoint(0f, 300f), new SeaPoint(400f, 300f) });
                Near(700f, line.Length);
                line.Spot(150f, out float x, out float z, out float h);
                Near(0f, x); Near(150f, z); Near(0f, h);
                line.Spot(500f, out x, out z, out h);
                Near(200f, x); Near(300f, z); Near(90f, h);
                line.Spot(300f, out x, out z, out h);
                Near(45f, h); // halfway round the bend
                Near(500f, line.Along(200f, 320f, 480f));
            });
            Add("voyage: the way back is the way out, turned round", () =>
            {
                var way = new List<SeaPoint> { new SeaPoint(0f, 0f, 1), new SeaPoint(0f, 300f, 3), new SeaPoint(400f, 300f, 3) };
                List<SeaPoint> back = SeaLine.Reversed(way);
                Near(400f, back[0].X);
                T.Eq(3, (int)back[0].Room, "value");
                T.Eq(1, (int)back[1].Room, "value"); // the narrow leg
            });
        }
    }
}
