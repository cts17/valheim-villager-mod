using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Villagers stop for a player who walks up to them, once, and not for one who's just about.</summary>
    internal static class ApproachRulesTests
    {
        private static void WalkUp()
        {
            var m = new ApproachRules.Met();
            T.False(ApproachRules.WalksUp(m, 7f, 6f, true, true, 0f), "still too far off");
            T.False(ApproachRules.WalksUp(m, 5f, 6f, false, true, 1f), "standing near them");
            T.True(ApproachRules.WalksUp(m, 5f, 6f, true, true, 2f), "walking up");
            T.False(ApproachRules.WalksUp(m, 4f, 6f, true, true, 3f), "not again a moment later");
            T.False(ApproachRules.WalksUp(m, 7f, 6f, true, true, 4f), "a step back isn't going away");
            T.False(ApproachRules.WalksUp(m, 5f, 6f, true, true, 5f), "so it doesn't count again");
            T.False(ApproachRules.WalksUp(m, 9f, 6f, false, true, 6f), "gone off");
            T.True(ApproachRules.WalksUp(m, 5f, 6f, true, true, 7f), "and back");
            T.True(ApproachRules.WalksUp(m, 5f, 6f, true, true, 23f), "following them about: once in a while");
        }

        private static void Busy()
        {
            var m = new ApproachRules.Met();
            T.False(ApproachRules.WalksUp(m, 5f, 6f, true, false, 0f), "busy");
            T.True(ApproachRules.WalksUp(m, 5f, 6f, true, true, 1f), "it wasn't used up");
            var w = new ApproachRules.Met();
            T.False(ApproachRules.Arrives(w, 20f, 27.4f, false), "a wanderer in a fight");
            T.True(ApproachRules.Arrives(w, 20f, 27.4f, true), "stops when it's over");
        }

        private static void Wanderer()
        {
            var m = new ApproachRules.Met();
            T.False(ApproachRules.Arrives(m, 28f, 27.4f, true), "outside 30 yards");
            T.True(ApproachRules.Arrives(m, 27f, 27.4f, true), "inside");
            T.False(ApproachRules.Arrives(m, 15f, 27.4f, true), "once");
            T.False(ApproachRules.Arrives(m, 30f, 27.4f, true), "just past the edge");
            T.False(ApproachRules.Arrives(m, 27f, 27.4f, true), "and in again: the same visit");
            T.False(ApproachRules.Arrives(m, 38f, 27.4f, true), "well away");
            T.True(ApproachRules.Arrives(m, 27f, 27.4f, true), "a new visit");
        }

        private static void Several()
        {
            var a = new ApproachRules.Met();
            var b = new ApproachRules.Met();
            T.True(ApproachRules.WalksUp(a, 5f, 6f, true, true, 0f), "the first");
            T.True(ApproachRules.WalksUp(b, 5f, 6f, true, true, 8f), "someone else later on");
        }

        private static void Way()
        {
            T.True(ApproachRules.Comes(4f, 0.9f), "straight at them");
            T.False(ApproachRules.Comes(4f, 0.1f), "past them");
            T.False(ApproachRules.Comes(4f, -1f), "away");
            T.False(ApproachRules.Comes(0.1f, 1f), "standing");
        }

        private static void Looking()
        {
            T.Eq(5f, ApproachRules.Stay(2f, 0f, 10f, 4f, 1f), "a look keeps them");
            T.Eq(10f, ApproachRules.Stay(9.8f, 0f, 10f, 9.7f, 1f), "but not for ever");
            T.Eq(12f, ApproachRules.Stay(12f, 0f, 10f, 11f, 1f), "and never cuts a stop short");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("stopping: you walk up", WalkUp));
            to.Add(new KeyValuePair<string, Action>("stopping: busy just now", Busy));
            to.Add(new KeyValuePair<string, Action>("stopping: a wanderer from 30 yards", Wanderer));
            to.Add(new KeyValuePair<string, Action>("stopping: several players", Several));
            to.Add(new KeyValuePair<string, Action>("stopping: which way you're going", Way));
            to.Add(new KeyValuePair<string, Action>("stopping: a look keeps them", Looking));
        }
    }
}
