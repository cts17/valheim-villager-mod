using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Insisting on a summon, and companions left behind.</summary>
    internal static class SummonRulesTests
    {
        private static void Presses()
        {
            var p = new SummonPresses();
            T.False(p.Press(10f), "once");
            T.False(p.Press(11f), "twice");
            T.True(p.Press(14.9f), "the third within 5 s");
            T.True(p.Press(15.5f), "and a fourth, right after");
            T.False(p.Press(30f), "much later it starts over");
            T.False(p.Press(33f), "two");
            T.False(p.Press(35.5f), "the first of the three is over 5 s ago");
        }

        private static void Left()
        {
            var w = new LeftWatch<int>();
            T.False(w.Look(1, true, 0f), "just gone: they may be on their way");
            T.False(w.Look(1, true, 3f), "still early");
            T.True(w.Look(1, true, 7f), "left behind");
            T.False(w.Look(1, true, 20f), "said once");
            T.False(w.Look(1, false, 30f), "back with you");
            T.False(w.Look(1, true, 40f), "gone again: the clock starts over");
            T.True(w.Look(1, true, 50f), "and it's said again");
            w.Told(2);
            w.Look(2, true, 0f);
            T.False(w.Look(2, true, 10f), "told at the portal already");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("summon: insisting takes three presses in 5 s", Presses));
            to.Add(new KeyValuePair<string, Action>("summon: who was left behind is said once", Left));
        }
    }
}
