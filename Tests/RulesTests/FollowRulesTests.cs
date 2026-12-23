using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>How far off companions keep, and when they set off again.</summary>
    internal static class FollowRulesTests
    {
        private static void NeverClose()
        {
            foreach (float keep in new[] { 1f, 2.5f, 4f, 10f })
                for (int shape = FollowRules.Wedge; shape <= FollowRules.Spread; shape++)
                    for (int n = 1; n <= 8; n++)
                        for (int i = 0; i < n; i++)
                        {
                            FollowRules.Place(shape, i, n, keep, out float back, out float side);
                            double d = Math.Sqrt(back * back + side * side);
                            T.True(d >= Math.Max(2.5f, keep) - 0.01, $"shape {shape}, {i + 1} of {n}, keeping {keep}: {d}");
                        }
        }

        private static void AFewMetres()
        {
            for (int shape = FollowRules.Wedge; shape <= FollowRules.Spread; shape++)
                for (int i = 0; i < 4; i++)
                {
                    FollowRules.Place(shape, i, 4, 4f, out float back, out float side);
                    double d = Math.Sqrt(back * back + side * side);
                    T.True(d >= 3.99 && d <= 9.5, $"shape {shape}, follower {i + 1}: {d}");
                }
        }

        private static void WalkUpToIt()
        {
            float held = -1f;
            T.False(FollowRules.Stands(ref held, 9f, false, false, false, 8f), "walking with you");
            for (float d = 9f; d >= 1f; d -= 0.5f) T.True(FollowRules.Stands(ref held, d, false, false, true, 8f), "stands as you come, at " + d);
            T.True(FollowRules.Stands(ref held, 1f, false, true, false, 8f), "stands while you're beside it");
            for (float d = 1f; d <= 10f; d += 0.5f) T.True(FollowRules.Stands(ref held, d, false, false, false, 8f), "lets you go ahead, at " + d);
            T.False(FollowRules.Stands(ref held, 11.1f, false, false, false, 8f), "then follows");
            T.False(FollowRules.Stands(ref held, 9f, false, false, false, 8f), "until it's in its place");
        }

        private static void LastInLine()
        {
            float held = -1f;
            T.True(FollowRules.Stands(ref held, 13.4f, true, true, false, 8f), "in its place");
            T.True(FollowRules.Stands(ref held, 15f, false, false, false, 8f), "a step or two of yours moves nobody");
            T.False(FollowRules.Stands(ref held, 15.5f, false, false, false, 8f), "further does");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("follow: no place is nearer than 2.5 m", NeverClose));
            to.Add(new KeyValuePair<string, Action>("follow: four companions keep 4 to 9.5 m off", AFewMetres));
            to.Add(new KeyValuePair<string, Action>("follow: you can walk up to one and past it", WalkUpToIt));
            to.Add(new KeyValuePair<string, Action>("follow: the last in line stands too", LastInLine));
        }
    }
}
