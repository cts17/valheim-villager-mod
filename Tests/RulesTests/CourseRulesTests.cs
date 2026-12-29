using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Holding a course with a companion at the helm: when it holds, coasts and ends, and a make-believe ship sailed by it.</summary>
    internal static class CourseRulesTests
    {
        private static HelmDo Decide(out HelmEnd why, bool player = false, float given = 10f, bool aboard = true, float gone = 0f,
            bool ashore = false, bool manned = true, float unmanned = 0f, bool coming = true) =>
            CourseRules.Decide(player, given, aboard, gone, ashore, manned, unmanned, coming, out why);

        /// <summary>A ship with a sail: pushed by wind or oars, slowed by the water, turned by a rudder that bites with speed.</summary>
        private sealed class Boat
        {
            public float Heading, Turning, Rudder, Speed;
            public int Sail = HelmRules.Stop;
            public readonly List<int> Sails = new List<int>();

            public void Step(float course, int most, float windTo, float dt)
            {
                float off = HelmRules.Off(Heading, course);
                float push = Push(Math.Abs(HelmRules.Off(Heading, windTo)));
                int sail = most == HelmRules.Stop ? CourseRules.Brake(Speed, Sail) : CourseRules.Sail(most, push, Sail, off, Speed);
                if (sail != Sail) { Sail = sail; Sails.Add(sail); }
                Rudder = most == HelmRules.Stop ? HelmRules.Rudder(0f, 0f, Rudder, dt) : HelmRules.Rudder(off, Turning, Rudder, dt);
                bool oars = Sail == HelmRules.Row || Sail == CourseRules.Back;
                float drive = Sail == HelmRules.Full ? push * 1.2f : Sail == HelmRules.Half ? push * 0.6f
                    : Sail == HelmRules.Row ? 0.5f : Sail == CourseRules.Back ? -0.5f : 0f;
                Speed += (drive - 0.12f * Speed) * dt;
                Turning += ((oars ? 8f : 0f) * Rudder + 3f * Speed * Rudder - 0.8f * Turning) * dt;
                Heading = HelmRules.Wrap(Heading + Turning * dt);
            }

            /// <summary>No push within 37 degrees of a head wind, all of it from 60.</summary>
            private static float Push(float fromBehind)
            {
                float ahead = 180f - fromBehind;
                return ahead < 37f ? 0f : Math.Min(1f, (ahead - 37f) / 23f);
            }

            public void Run(float seconds, float course, int most, float windTo)
            {
                for (float t = 0f; t < seconds; t += 0.02f) Step(course, most, windTo, 0.02f);
            }
        }

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string name, Action a) => tests.Add(new KeyValuePair<string, Action>("course: " + name, a));

            Add("steered while somebody is at the helm and the player is aboard", () =>
                T.True(Decide(out HelmEnd w) == HelmDo.Steer && w == HelmEnd.None, "steer"));

            Add("a player at the rudder ends it, but not one just letting go of it", () =>
            {
                T.True(Decide(out HelmEnd w, player: true) == HelmDo.End && w == HelmEnd.Taken, "taken");
                T.True(Decide(out _, player: true, given: 0.5f) != HelmDo.End, "still letting go");
            });

            Add("overboard: sails down, on again if back within a minute", () =>
            {
                T.True(Decide(out _, aboard: false, gone: 5f) == HelmDo.Halt, "halt");
                T.True(Decide(out _, aboard: false, gone: 59f) == HelmDo.Halt, "still waiting");
                T.True(Decide(out HelmEnd w, aboard: false, gone: 61f) == HelmDo.End && w == HelmEnd.Gone, "over");
                T.True(Decide(out _, aboard: true, gone: 0f) == HelmDo.Steer, "back");
            });

            Add("ashore: over at once", () =>
                T.True(Decide(out HelmEnd w, aboard: false, gone: 3f, ashore: true) == HelmDo.End && w == HelmEnd.Gone, "over"));

            Add("nobody at the helm: she coasts while one walks over, then it's over", () =>
            {
                T.True(Decide(out _, manned: false, unmanned: 10f, coming: true) == HelmDo.Coast, "one is coming");
                T.True(Decide(out HelmEnd a, manned: false, unmanned: 21f, coming: true) == HelmDo.End && a == HelmEnd.Nobody, "never got there");
                T.True(Decide(out _, manned: false, unmanned: 2f, coming: false) == HelmDo.Coast, "a moment");
                T.True(Decide(out HelmEnd b, manned: false, unmanned: 4f, coming: false) == HelmDo.End && b == HelmEnd.Nobody, "nobody");
                T.True(CourseRules.Coast(HelmRules.Full) == HelmRules.Half && CourseRules.Coast(HelmRules.Row) == HelmRules.Stop, "half sail at most, no oars");
            });

            Add("no more sail than the player allows", () =>
            {
                T.True(CourseRules.Sail(HelmRules.Row, 1f, HelmRules.Row, 0f, 3f) == HelmRules.Row, "oars");
                T.True(CourseRules.Sail(HelmRules.Half, 1f, HelmRules.Half, 0f, 3f) == HelmRules.Half, "half");
                T.True(CourseRules.Sail(HelmRules.Full, 1f, HelmRules.Half, 0f, 3f) == HelmRules.Full, "full");
                T.True(CourseRules.Sail(HelmRules.Full, 0f, HelmRules.Full, 0f, 3f) == HelmRules.Row, "wind ahead: oars");
            });

            Add("faster and slower go through every sail and stop at the ends", () =>
            {
                T.True(CourseRules.Step(HelmRules.Stop, true) == HelmRules.Row && CourseRules.Step(HelmRules.Row, true) == HelmRules.Half
                    && CourseRules.Step(HelmRules.Half, true) == HelmRules.Full && CourseRules.Step(HelmRules.Full, true) == HelmRules.Full, "up");
                T.True(CourseRules.Step(HelmRules.Full, false) == HelmRules.Half && CourseRules.Step(HelmRules.Half, false) == HelmRules.Row
                    && CourseRules.Step(HelmRules.Row, false) == HelmRules.Stop && CourseRules.Step(HelmRules.Stop, false) == HelmRules.Stop, "down");
            });

            Add("compass names", () =>
                T.True(CourseRules.Compass(0f) == "north" && CourseRules.Compass(350f) == "north" && CourseRules.Compass(90f) == "east"
                    && CourseRules.Compass(200f) == "south" && CourseRules.Compass(-45f) == "north-west", "names"));

            Add("a boat turns right round from a standstill and holds within 5 degrees", () =>
            {
                var b = new Boat { Heading = 0f };
                b.Run(90f, 180f, HelmRules.Full, 180f);
                float worst = 0f;
                for (int i = 0; i < 60; i++) { b.Run(1f, 180f, HelmRules.Full, 180f); worst = Math.Max(worst, Math.Abs(HelmRules.Off(b.Heading, 180f))); }
                T.True(worst <= 5f, $"worst {worst}");
                T.True(b.Sail == HelmRules.Full && b.Speed > 3f, $"sail {b.Sail}, speed {b.Speed}");
            });

            Add("the wind turns against her and back: she rows, then sails, without fiddling", () =>
            {
                var b = new Boat { Heading = 90f };
                b.Run(60f, 90f, HelmRules.Full, 90f);
                T.True(b.Sail == HelmRules.Full, "sailing");
                b.Sails.Clear();
                b.Run(60f, 90f, HelmRules.Full, 270f);
                T.True(b.Sail == HelmRules.Row && b.Speed > 1f, $"rowing, speed {b.Speed}");
                b.Run(60f, 90f, HelmRules.Full, 90f);
                T.True(b.Sail == HelmRules.Full, "sailing again");
                T.True(b.Sails.Count <= 4, $"{b.Sails.Count} changes of sail");
                T.True(Math.Abs(HelmRules.Off(b.Heading, 90f)) < 5f, "on course all along");
            });

            Add("stop: the oars back until she lies still, and don't row her astern", () =>
            {
                var b = new Boat { Heading = 0f };
                b.Run(60f, 0f, HelmRules.Full, 0f);
                float fast = b.Speed;
                b.Run(20f, 0f, HelmRules.Stop, 0f);
                T.True(fast > 3f && Math.Abs(b.Speed) < 0.8f && b.Sail == HelmRules.Stop, $"from {fast} to {b.Speed}, sail {b.Sail}");
            });
        }
    }
}
