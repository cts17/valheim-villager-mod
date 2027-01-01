using System;
using System.Collections.Generic;
using S = Villagers.ScoutRules;

namespace Villagers.Tests
{
    internal static class ScoutRulesTests
    {
        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            tests.Add(new KeyValuePair<string, Action>("scouting: what's worth a mark", Worth));
            tests.Add(new KeyValuePair<string, Action>("scouting: a mark is given once", Once));
            tests.Add(new KeyValuePair<string, Action>("scouting: another way each day", Ways));
        }

        private static void Worth()
        {
            var seen = new List<S.Find>();
            S.Add(seen, S.Plant, "raspberry", 0f, 0f, 0f);
            S.Add(seen, S.Plant, "raspberry", 10f, 0f, 0f);
            T.Eq(1, seen.Count, "bushes close together are one patch");
            T.Eq(0, S.Best(seen).Count, "two bushes aren't worth it");
            S.Add(seen, S.Plant, "raspberry", 0f, 0f, 20f);
            S.Add(seen, S.Plant, "raspberry", 60f, 0f, 0f);
            S.Add(seen, S.Ore, "copper", 5f, 0f, 5f);
            S.Add(seen, S.Danger, "wolf", 5f, 0f, 5f);
            for (int i = 0; i < 3; i++) S.Add(seen, S.Danger, "greydwarf", 80f, 0f, i);
            List<S.Find> best = S.Best(seen);
            T.Eq("greydwarf,copper,raspberry", string.Join(",", best.ConvertAll(f => f.Name).ToArray()), "dangers, ore, then plants; a lone wolf or bush is left out");
            T.Eq(3, best[2].Count, "three bushes in the patch");
        }

        private static void Once()
        {
            var copper = new S.Find { Name = "copper", X = -100.4f, Z = 50.6f };
            T.False(S.Shown(null, copper), "nothing shown yet");
            string book = S.Show(null, copper);
            T.True(S.Shown(book, copper), "shown");
            T.True(S.Shown(book, new S.Find { Name = "copper", X = -90f, Z = 55f }), "the same patch from another side");
            T.False(S.Shown(book, new S.Find { Name = "copper", X = -60f, Z = 50f }), "the next one over");
            T.False(S.Shown(book, new S.Find { Name = "tin", X = -100f, Z = 50f }), "something else there");
            for (int i = 0; i < 250; i++) book = S.Show(book, new S.Find { Name = "x", X = i * 100f });
            T.Eq(200, book.Split('|').Length, "the book stays short");
            T.False(S.Shown(book, copper), "the oldest drop out");
        }

        private static void Ways()
        {
            for (int day = 0; day < 500; day++)
            {
                float a = S.Heading(day, -77), b = S.Heading(day + 1, -77), d = Math.Abs(a - b);
                T.True(a >= 0f && a < 360f, "a compass heading");
                T.True(Math.Min(d, 360f - d) > 90f, "not where they went yesterday");
            }
        }
    }
}
