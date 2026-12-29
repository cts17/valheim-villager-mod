using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Compost, and how many animals a settlement keeps.</summary>
    internal static class FarmRulesTests
    {
        private const int Per = 5;
        private const double Time = 300;

        private static CompostRules.Bin Bin(int waiting, int ready, double since) => new CompostRules.Bin { Waiting = waiting, Ready = ready, Since = since };

        private static void Is(int waiting, int ready, CompostRules.Bin b, string what)
        {
            T.Eq(waiting, b.Waiting, what + ": waiting");
            T.Eq(ready, b.Ready, what + ": ready");
        }

        private static void Rots()
        {
            Is(50, 0, CompostRules.At(Bin(50, 0, 1000), 1299, Per, Time), "just before the first is done");
            Is(45, 1, CompostRules.At(Bin(50, 0, 1000), 1300, Per, Time), "five minutes in");
            Is(0, 10, CompostRules.At(Bin(50, 0, 1000), 999999, Per, Time), "after days away it's done, once");
            Is(4, 1, CompostRules.At(Bin(9, 0, 1000), 999999, Per, Time), "too few left for another batch");
            Is(4, 0, CompostRules.At(Bin(4, 0, 0), 999999, Per, Time), "too few to begin with");
            Is(10, 2, CompostRules.At(Bin(10, 2, 5000), 100, Per, Time), "a clock set back loses nothing");
            CompostRules.Bin once = CompostRules.At(Bin(20, 0, 0), 450, Per, Time), twice = CompostRules.At(once, 600, Per, Time);
            Is(10, 2, twice, "looking in between doesn't slow it");
        }

        private static void Fills()
        {
            CompostRules.Bin b = CompostRules.Add(Bin(0, 0, 0), 3, 1000, Per, Time);
            b = CompostRules.Add(b, 2, 5000, Per, Time);
            Is(5, 0, CompostRules.At(b, 5299, Per, Time), "the clock starts with the fifth thing, not the first");
            Is(0, 1, CompostRules.At(b, 5300, Per, Time), "done five minutes after");
            b = CompostRules.Add(Bin(5, 0, 1000), 10, 1200, Per, Time);
            Is(10, 1, CompostRules.At(b, 1300, Per, Time), "adding more doesn't start a batch over");
            b = CompostRules.Add(Bin(5, 0, 1000), 5, 9000, Per, Time);
            Is(5, 1, b, "what was done stays done");
            Is(5, 1, CompostRules.At(b, 9299, Per, Time), "the new batch takes its own time");
            T.Eq(50, CompostRules.Room(0, 50), "empty");
            T.Eq(0, CompostRules.Room(55, 50), "two loads at once may overfill it, nothing more goes in");
            T.True(CompostRules.Left(Bin(4, 0, 0), 10, Per, Time) < 0, "nothing rotting");
            T.True(CompostRules.Left(Bin(5, 0, 1000), 1100, Per, Time) == 200, "time left");
        }

        private static void Surplus()
        {
            T.Eq(50, CompostRules.Surplus(250, 200, 0), "over what to keep");
            T.Eq(0, CompostRules.Surplus(150, 200, 0), "not over it");
            T.Eq(20, CompostRules.Surplus(250, 200, 230), "the Stock tab's minimum wins when it's higher");
            T.Eq(30, CompostRules.Surplus(30, 0, 0), "keep none");
        }

        private static void Field()
        {
            T.Eq(4, CompostRules.Needs(0, 100, 25), "a hundred crops");
            T.Eq(1, CompostRules.Needs(99, 100, 25), "one short");
            T.Eq(0, CompostRules.Needs(100, 100, 25), "all covered");
            T.Eq(0, CompostRules.Needs(0, 0, 25), "nothing planted");
            T.Eq(1, CompostRules.Needs(0, 3, 25), "a tiny field");
        }

        private static void Extra()
        {
            T.Eq(2, CompostRules.Extra(0.0, 10, 33), "two more");
            T.Eq(2, CompostRules.Extra(0.099, 10, 33), "two more, just");
            T.Eq(1, CompostRules.Extra(0.10, 10, 33), "one more");
            T.Eq(1, CompostRules.Extra(0.4299, 10, 33), "one more, just");
            T.Eq(0, CompostRules.Extra(0.43, 10, 33), "nothing more");
            int two = 0, one = 0;
            for (int i = 0; i < 1000; i++) { int n = CompostRules.Extra(i / 1000.0, 10, 33); if (n == 2) two++; else if (n == 1) one++; }
            T.True(Math.Abs(two - 100) <= 1 && Math.Abs(one - 330) <= 1, "10% and 33% of all crops");
            T.Eq(0, CompostRules.Extra(0.0, 0, 0), "turned off");
        }

        private static void Herd()
        {
            HerdLimit l = HerdRules.Use(HerdLimit.None, 2, 10);
            T.Eq(2, l.Min, "nothing set: the server's least");
            T.Eq(10, l.Max, "nothing set: the server's most");
            T.Eq(10, HerdRules.Use(new HerdLimit { Min = -1, Max = 40 }, 2, 10).Max, "never past the server's most");
            l = HerdRules.Use(new HerdLimit { Min = -1, Max = 1 }, 2, 10);
            T.Eq(1, l.Min, "a small herd lowers the least too");
            l = HerdRules.Set(new HerdLimit { Min = 5, Max = 8 }, true, 3, 2, 10);
            T.True(l.Min == 3 && l.Max == 3, "the most pushes the least down");
            l = HerdRules.Set(new HerdLimit { Min = 2, Max = 4 }, false, 6, 2, 10);
            T.True(l.Min == 6 && l.Max == 6, "the least pushes the most up");
            T.Eq(10, HerdRules.Set(HerdLimit.None, true, 99, 2, 10).Max, "typed too high");
        }

        private static void HerdText()
        {
            Dictionary<string, HerdLimit> d = HerdRules.Parse("Boar:2:6;Lox:-1:4;junk;Hen:x:3;Wolf:-1:-1");
            T.Eq(2, d.Count, "only whole lines that say something");
            T.Eq(-1, d["Lox"].Min, "only the most is set");
            T.Eq("Boar:2:6;Lox:-1:4", HerdRules.Text(d), "there and back");
            T.Eq(0, HerdRules.Parse(null).Count, "nothing saved");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("compost: rots by the clock", Rots));
            to.Add(new KeyValuePair<string, Action>("compost: filling the bin", Fills));
            to.Add(new KeyValuePair<string, Action>("compost: only what's over", Surplus));
            to.Add(new KeyValuePair<string, Action>("compost: what a field needs", Field));
            to.Add(new KeyValuePair<string, Action>("compost: extra crops", Extra));
            to.Add(new KeyValuePair<string, Action>("herd: a settlement's own limits", Herd));
            to.Add(new KeyValuePair<string, Action>("herd: saved and read back", HerdText));
        }
    }
}
