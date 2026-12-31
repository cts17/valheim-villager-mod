using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcVillages.Tests
{
    internal static class BlueprintTests
    {
        private const string Two = "#Name:Hut\n#Creator:x\n#Description:\"\"\n#Category:Blueprints\n#SnapPoints\n1;2;3\n#Terrain\ncircle;1;1;1;2\n#Pieces\nwood_pole2;Building;10;6;10;0;0;0;1;;1;1;1\nwood_floor;Building;12;5;14;0;0.7071068;0;0.7071068;null;1;1;1\n";

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string n, Action a) => tests.Add(new KeyValuePair<string, Action>("Blueprint: " + n, a));

            Add("middle on the ground, lowest piece at 0, from the ground up", () =>
            {
                Blueprint b = Blueprint.Read(Two);
                T.Eq("Hut", b.Name, "name");
                T.Eq(2, b.Parts.Count, "pieces");
                T.Eq("wood_floor", b.Parts[0].Prefab, "lowest first");
                T.Near(1f, b.Parts[0].Pos.X, "x"); T.Near(0f, b.Parts[0].Pos.Y, "y"); T.Near(2f, b.Parts[0].Pos.Z, "z");
                T.Near(1f, b.Parts[1].Pos.Y, "pole y");
                T.Near(90f, b.Parts[0].Rot.YawDegrees, "yaw");
                T.Eq(0, b.Problems.Count, "problems");
            });
            Add("line order and commas make no difference to the numbers", () =>
            {
                string[] l = Two.Trim().Split('\n');
                string swapped = string.Join("\r\n", l.Take(l.Length - 2).Concat(new[] { l[l.Length - 1], l[l.Length - 2] }));
                Blueprint a = Blueprint.Read(Two), b = Blueprint.Read(swapped), c = Blueprint.Read(Two.Replace("0.7071068", "0,7071068"));
                T.Eq(a.Hash, b.Hash, "hash");
                T.Eq(a.Hash, c.Hash, "hash with commas");
                T.Eq(a.Parts[0].Prefab, b.Parts[0].Prefab, "first");
            });
            Add("another building has another hash", () => T.True(Blueprint.Read(Two).Hash != Blueprint.Read(Two.Replace("10;6;10", "10;6.5;10")).Hash, "different"));
            Add("bad lines are left out and named", () =>
            {
                Blueprint b = Blueprint.Read(Two + "wood_beam;Building;x;1;1;0;0;0;1\nnothing\n;a;1;1;1;0;0;0;1\nwood_beam;a;NaN;1;1;0;0;0;1\n");
                T.Eq(2, b.Parts.Count, "pieces");
                T.Eq(4, b.Problems.Count, "problems");
            });
            Add("empty and too big", () =>
            {
                T.Eq(0, Blueprint.Read("").Parts.Count, "empty");
                T.Eq(0, Blueprint.Read(null).Parts.Count, "null");
                Blueprint b = Blueprint.Read(string.Concat(Enumerable.Range(0, Blueprint.Most + 5).Select(i => $"wood_floor;;{i};0;0;0;0;0;1;\n")));
                T.Eq(Blueprint.Most, b.Parts.Count, "no more than the most");
            });
            Add("written and read again is the same building", () =>
            {
                Blueprint a = Blueprint.Read(Two);
                Blueprint b = Blueprint.Read(Blueprint.Write("Hut", "me", a.Parts));
                T.Eq(a.Hash, b.Hash, "hash");
            });
            Add("turns go the way the game's do", () =>
            {
                P3 p = Turn.Yaw(90f) * new P3(0f, 0f, 1f);
                T.Near(1f, p.X, "x"); T.Near(0f, p.Z, "z");
                P3 q = (Turn.Yaw(30f) * Turn.Yaw(60f)) * new P3(1f, 0f, 0f);
                T.Near(0f, q.X, "x"); T.Near(-1f, q.Z, "z");
                T.Near(350f, Turn.Yaw(-10f).YawDegrees, "yaw");
            });
            Add("missing and doubles", () =>
            {
                T.Eq("1,3", string.Join(",", PartRules.Missing(4, new HashSet<int> { 0, 2 })), "missing");
                T.Eq(0, PartRules.Missing(2, new HashSet<int> { 0, 1, 7 }).Count, "none missing");
                T.Eq("2,4", string.Join(",", PartRules.Doubles(new[] { 5, 6, 5, 7, 6 })), "doubles");
            });
            Add("names keep their number", () => { T.Eq(PartRules.Id("Hut1"), PartRules.Id("hut1"), "case"); T.True(PartRules.Id("") != 0, "never 0"); T.Eq(-2128831035, PartRules.Id(""), "the same for good"); });
            Add("directions", () =>
            {
                T.Eq("80 m N", Ways.Say(new P3(0f, 5f, 80f)), "north");
                T.Eq("10 m NW", Ways.Say(new P3(-7f, 0f, 7f)), "north-west");
                T.Eq("3 m W", Ways.Say(new P3(-3f, 0f, 0f)), "west");
            });
            Add("waiting until everything is there", () =>
            {
                var w = new SettleWatch(3);
                T.False(w.Look(true, 5, 100), "just seen");
                T.False(w.Look(true, 5, 102), "too soon");
                T.False(w.Look(true, 6, 103), "one more came in");
                T.False(w.Look(true, 6, 105), "counting again");
                T.True(w.Look(true, 6, 106), "settled");
                T.False(w.Look(false, 6, 107), "part of it is gone");
                T.False(w.Look(true, 6, 108), "starts over");
                T.False(w.Look(true, 6, 50), "clock ran back");
                T.True(w.Look(true, 6, 53), "and goes on");
            });
        }
    }
}
