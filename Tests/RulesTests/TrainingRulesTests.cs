using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>The training yard: who teaches, whose turn it is, and one guard always on patrol.</summary>
    internal static class TrainingRulesTests
    {
        private static TrainingRules.Guard G(long id, int level, bool day = true, bool teaching = false) =>
            new TrainingRules.Guard { Id = id, Level = level, Day = day, Teaching = teaching };
        private static TrainingRules.Pupil P(long id, int level, bool ready = true, bool guard = false) =>
            new TrainingRules.Pupil { Id = id, Level = level, Ready = ready, Guard = guard };
        private static int Master(params TrainingRules.Guard[] g) => TrainingRules.Master(g);

        private static void Masters()
        {
            T.Eq(-1, Master(), "no guards");
            T.Eq(-1, Master(G(1, 9)), "one guard patrols, whatever their level");
            T.Eq(1, Master(G(1, 4), G(2, 6)), "the higher level of two");
            T.Eq(1, Master(G(7, 5), G(3, 5), G(9, 2)), "the same level: always the same one");
            T.Eq(0, Master(G(1, 4), G(2, 6, false)), "one on the evening shift doesn't teach, but does patrol");
            T.Eq(-1, Master(G(1, 4, false), G(2, 6, false)), "nobody teaches at night");
            T.Eq(0, Master(G(1, 4, true, true), G(2, 6)), "a session is finished first");
            T.Eq(1, Master(G(1, 4, false, true), G(2, 6)), "but not after their shift");
        }

        private static int Next(long[] had, long first, int master, int guards, out bool round, params TrainingRules.Pupil[] p) =>
            TrainingRules.Next(p, new HashSet<long>(had), first, master, guards, out round);

        private static void Turns()
        {
            long[] none = new long[0];
            T.Eq(1, Next(none, 0, 6, 2, out bool r, P(1, 3), P(2, 1), P(3, 2)), "the lowest level first");
            T.Eq(2, Next(new[] { 2L }, 0, 6, 2, out r, P(1, 3), P(2, 1), P(3, 2)), "nobody twice before everyone has had a turn");
            T.False(r, "same round");
            T.Eq(1, Next(new[] { 1L, 2L, 3L }, 0, 6, 2, out r, P(1, 3), P(2, 1), P(3, 2)), "then from the start");
            T.True(r, "a new round");
            T.Eq(0, Next(new[] { 1L }, 1, 6, 2, out r, P(1, 3), P(2, 1)), "the one you put first, even after a turn");
            T.Eq(1, Next(none, 1, 6, 2, out r, P(1, 3, false), P(2, 1)), "unless they can't come now");
            T.Eq(-1, Next(new[] { 2L }, 0, 6, 2, out r, P(1, 3, false), P(2, 1)), "someone only busy still has their turn coming");
            T.False(r, "so no new round");
            T.Eq(-1, Next(none, 0, 3, 2, out r, P(1, 3), P(2, 5)), "nobody of the Weaponmaster's level or above");
            T.Eq(-1, Next(none, 1, 3, 2, out r, P(1, 3)), "put first or not");
            T.Eq(-1, Next(none, 0, 6, 2, out r), "nobody lives there");
        }

        private static void GuardsLearnToo()
        {
            long[] none = new long[0];
            T.Eq(-1, Next(none, 0, 6, 2, out bool r, P(1, 1, true, true)), "two guards: the other one patrols");
            T.Eq(-1, Next(none, 1, 6, 2, out r, P(1, 1, true, true)), "put first or not");
            T.Eq(0, Next(none, 0, 6, 3, out r, P(1, 1, true, true)), "three: one patrols, one teaches, one learns");
        }

        private static void Experience()
        {
            T.Eq(100f, TrainingRules.Xp(5, 20f), "level 5, every 10 s");
            T.Eq(2400f, TrainingRules.Xp(5, 20f) * (240f / TrainingRules.Every), "over 4 minutes");
            T.Eq(0f, TrainingRules.Xp(5, -1f), "never less than nothing");
            T.Eq(5, TrainingRules.Cap(3, 2, 20), "two levels past the usual");
            T.Eq(20, TrainingRules.Cap(19, 2, 20), "not past the top");
        }

        private static void Saved()
        {
            T.Eq(2, TrainingRules.Read(TrainingRules.Save(new[] { 5L, -9L })).Count, "there and back");
            T.True(TrainingRules.Read("5,-9").Contains(-9L), "ids can be negative");
            T.Eq(0, TrainingRules.Read(null).Count, "nothing saved");
            T.Eq(1, TrainingRules.Read("5,x,").Count, "junk is left out");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("training: who's the Weaponmaster", Masters));
            to.Add(new KeyValuePair<string, Action>("training: whose turn it is", Turns));
            to.Add(new KeyValuePair<string, Action>("training: a guard learns only while another patrols", GuardsLearnToo));
            to.Add(new KeyValuePair<string, Action>("training: experience", Experience));
            to.Add(new KeyValuePair<string, Action>("training: turns saved and read", Saved));
        }
    }
}
