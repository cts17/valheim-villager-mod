using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>A job's walks: which are a trip of their own, and when one is given up.</summary>
    internal static class TripRulesTests
    {
        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string name, Action a) => tests.Add(new KeyValuePair<string, Action>("walk: " + name, a));

            // walks for some seconds, asked twice a second, coming closer by 'speed' metres a second; when it was given up, or -1
            float Walk(ref TripClock t, int key, bool byPlace, float x, float dist, float speed, float from, float seconds)
            {
                for (float s = 0f; s <= seconds; s += 0.5f)
                {
                    float d = Math.Max(0f, dist - speed * s);
                    TripRules.Begin(ref t, key, byPlace, x, 0f, 0f, d, from + s);
                    TripRules.Closer(ref t, d, from + s);
                    if (TripRules.Overdue(t, from + s)) return s;
                }
                return -1f;
            }

            Add("a long one that's going well isn't cut off", () =>
            {
                TripClock t = default;
                T.Eq(-1f, Walk(ref t, 7, false, 0f, 150f, 2f, 10f, 75f), "150 m at 2 m/s");
                t = default;
                T.Eq(-1f, Walk(ref t, 7, false, 0f, 280f, 1.6f, 10f, 175f), "280 m at a slow walk");
            });

            Add("stuck: given up after 25 s", () =>
            {
                TripClock t = default;
                T.Eq(25.5f, Walk(ref t, 7, false, 0f, 12f, 0f, 10f, 60f), "never closer");
            });

            Add("stuck on the way: 25 s from where it last came closer", () =>
            {
                TripClock t = default;
                T.Eq(-1f, Walk(ref t, 7, false, 0f, 40f, 2f, 10f, 15f), "on the way");
                T.Eq(-1f, Walk(ref t, 7, false, 0f, 10f, 0f, 25.5f, 24f), "stopped for 24 s");
                T.True(TripRules.Overdue(t, 51f), "and one more");
            });

            Add("creeping closer for ever: the whole trip has an end", () =>
            {
                TripClock t = default;
                T.Eq(120.5f, Walk(ref t, 7, false, 0f, 50f, 0.1f, 10f, 400f), "0.1 m/s");
            });

            Add("after one spot of a field, the next has its own time", () =>
            {
                TripClock t = default;
                Walk(ref t, 0, true, 5f, 9f, 0f, 10f, 26f);
                T.True(TripRules.Overdue(t, 36f), "the first is given up");
                t.On = false;
                T.True(TripRules.Begin(ref t, 0, true, 6f, 0f, 0f, 9f, 36.5f), "new");
                T.False(TripRules.Overdue(t, 36.5f), "not given up at once");
                T.False(TripRules.Overdue(t, 60f), "nor within its 25 s");
            });

            Add("another spot without giving up is a new trip too, the same spot isn't", () =>
            {
                TripClock t = default;
                T.True(TripRules.Begin(ref t, 0, true, 5f, 0f, 0f, 9f, 10f), "first");
                T.False(TripRules.Begin(ref t, 0, true, 5f, 0f, 0f, 8f, 10.5f), "same spot");
                T.True(TripRules.Begin(ref t, 0, true, 6f, 0f, 0f, 9f, 11f), "a metre on");
            });

            Add("something that moves is still one trip", () =>
            {
                TripClock t = default;
                TripRules.Begin(ref t, 7, false, 0f, 0f, 0f, 9f, 10f);
                T.False(TripRules.Begin(ref t, 7, false, 3f, 0f, 0f, 9f, 10.5f), "a deer that ran off");
                T.True(TripRules.Begin(ref t, 8, false, 3f, 0f, 0f, 9f, 11f), "another deer");
            });

            Add("gone back to after a break: it starts over", () =>
            {
                TripClock t = default;
                TripRules.Begin(ref t, 7, false, 0f, 0f, 0f, 9f, 10f);
                TripRules.Arrived(ref t, 12f);
                T.True(TripRules.Begin(ref t, 7, false, 0f, 0f, 0f, 9f, 300f), "minutes later");
                T.False(TripRules.Overdue(t, 300f), "time for the walk");
            });

            Add("moved off the spot after standing there: time to walk back", () =>
            {
                TripClock t = default;
                TripRules.Begin(ref t, 7, false, 0f, 0f, 0f, 1f, 10f);
                for (float now = 10f; now < 200f; now += 1f) { TripRules.Begin(ref t, 7, false, 0f, 0f, 0f, 1f, now); TripRules.Arrived(ref t, now); }
                TripRules.Begin(ref t, 7, false, 0f, 0f, 0f, 6f, 200f);
                T.False(TripRules.Overdue(t, 220f), "20 s on");
            });
        }
    }
}
