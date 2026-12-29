using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>Steering: the sums themselves, and a make-believe ship sailed with them.</summary>
    internal static class HelmRulesTests
    {
        /// <summary>A heavy thing on the water: it answers the rudder late, more at speed, and waves push the bow about.</summary>
        private sealed class ToyShip
        {
            public float Heading, Turning, Rudder;
            private readonly float m_bite, m_drag, m_sign, m_waves;
            private float m_t;
            public ToyShip(float heading, float bite, float drag, float waves, float sign = 1f)
            { Heading = heading; m_bite = bite; m_drag = drag; m_waves = waves; m_sign = sign; }

            public void Step(float rudder, float dt)
            {
                Rudder = rudder;
                m_t += dt;
                float wave = m_waves * (float)(Math.Sin(m_t * 0.9) + 0.6 * Math.Sin(m_t * 2.3 + 1.0));
                Turning += (m_bite * m_sign * rudder - m_drag * Turning + wave) * dt;
                Heading = HelmRules.Wrap(Heading + Turning * dt);
            }
        }

        private static CourseWatch Sail(ToyShip s, float course, float seconds)
        {
            const float dt = 0.02f;
            var w = new CourseWatch();
            float rudder = 0f;
            int n = 0;
            for (float t = 0f; t < seconds; t += dt)
            {
                rudder = HelmRules.Rudder(HelmRules.Off(s.Heading, course), s.Turning, rudder, dt);
                s.Step(rudder, dt);
                if (n++ % 5 == 0) w.Look(t, HelmRules.Off(s.Heading, course));
            }
            return w;
        }

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string name, Action a) => tests.Add(new KeyValuePair<string, Action>("helm: " + name, a));
            void Near(float want, float got, float by, string what) => T.True(Math.Abs(want - got) <= by, $"{what} (wanted {want}, got {got})");

            Add("the short way round, right is positive", () =>
            {
                Near(20f, HelmRules.Off(350f, 10f), 0.001f, "over north to the right");
                Near(-20f, HelmRules.Off(10f, 350f), 0.001f, "over north to the left");
                Near(180f, HelmRules.Off(0f, 180f), 0.001f, "straight behind");
                Near(-90f, HelmRules.Off(720f, -90f), 0.001f, "beyond a full turn");
                Near(350f, HelmRules.Wrap(-370f), 0.001f, "wrapped");
            });

            Add("rudder to the right for a course to the right, and eased while she turns", () =>
            {
                T.True(HelmRules.Rudder(20f, 0f, 0f, 1f) > 0f, "right");
                T.True(HelmRules.Rudder(-20f, 0f, 0f, 1f) < 0f, "left");
                T.True(HelmRules.Rudder(5f, 8f, 0f, 1f) < 0f, "nearly there and turning fast: the other way");
                Near(0.032f, HelmRules.Rudder(90f, 0f, 0f, 0.02f), 0.001f, "it moves over, it doesn't jump");
            });

            Add("quick, slow and wave-tossed ships all settle and stay on course", () =>
            {
                foreach (float bite in new[] { 6f, 12f, 25f })
                    foreach (float drag in new[] { 0.35f, 0.8f, 1.5f })
                        foreach (float start in new[] { 0f, 90f, 179f, 270f })
                        {
                            CourseWatch w = Sail(new ToyShip(start, bite, drag, 2f), 0f, 150f);
                            T.True(w.Settled && w.SettledAt < 75f, $"settles (bite {bite}, drag {drag}, from {start}: at {w.SettledAt})");
                            T.True(w.Held, $"holds (bite {bite}, drag {drag}, from {start}: {w.Share:P0} of the time, worst {w.Worst:0})");
                        }
            });

            Add("a ship that answers the rudder the wrong way round never settles: the test must notice", () =>
                T.False(Sail(new ToyShip(40f, 12f, 0.8f, 0f, -1f), 0f, 60f).Held, "held"));

            Add("no push into the wind, a good push across and before it", () =>
            {
                Near(0f, HelmRules.WindPush(0f, 180f), 0.001f, "bow north, wind from the north");
                Near(0f, HelmRules.WindPush(30f, 180f), 0.001f, "30 degrees off it");
                T.True(HelmRules.WindPush(60f, 180f) > 0.7f, "60 off");
                T.True(HelmRules.WindPush(90f, 180f) > 0.9f, "across");
                T.True(HelmRules.WindPush(180f, 180f) >= 0.7f, "before it");
            });

            Add("sails and oars don't flap", () =>
            {
                T.Eq(HelmRules.Row, HelmRules.SailOrRow(0f, HelmRules.Half), "no wind to use");
                T.Eq(HelmRules.Half, HelmRules.SailOrRow(0.9f, HelmRules.Row), "wind again");
                T.Eq(HelmRules.Half, HelmRules.SailOrRow(0.2f, HelmRules.Half), "between: sails stay");
                T.Eq(HelmRules.Row, HelmRules.SailOrRow(0.2f, HelmRules.Row), "between: oars stay");
                T.Eq(HelmRules.Row, HelmRules.SailOrRow(0.2f, HelmRules.Stop), "between, from a stop: oars");
            });

            Add("the way taken: what was asked for, else the nearest with room and wind", () =>
            {
                T.True(HelmRules.PickWay(0f, 0f, 0f, true, 500f, h => 900f, out float way, out _), "open sea");
                Near(0f, way, 0.001f, "north it is");
                T.True(HelmRules.PickWay(0f, 0f, 0f, true, 500f, h => Math.Abs(HelmRules.Off(0f, h)) < 40f ? 100f : 900f, out way, out _), "land to the north");
                Near(45f, Math.Abs(HelmRules.Off(0f, way)), 0.001f, "45 to one side");
                T.True(HelmRules.PickWay(0f, 90f, 180f, true, 500f, h => 900f, out way, out _), "wind from the north");
                T.True(HelmRules.WindPush(way, 180f) > 0.2f, "a way with wind");
                T.False(HelmRules.PickWay(0f, 0f, 0f, true, 500f, h => h == 90f ? 300f : 50f, out way, out float got), "a small lake");
                Near(90f, way, 0.001f, "the most room there is");
                Near(300f, got, 0.001f, "and how much");
                T.False(HelmRules.PickWay(0f, 0f, 180f, true, 500f, h => 900f, out _, out _), "the bow is in the wind: sails can't bring her round");
                T.True(HelmRules.PickWay(0f, 0f, 180f, false, 500f, h => 900f, out _, out _), "oars can");
                T.True(HelmRules.PickWay(0f, 0f, h => 1f, true, 500f, h => 900f, out way, out _), "a ship the wind pushes on every heading");
                Near(0f, way, 0.01f, "goes straight there");
            });

            Add("settled after 3 seconds within 10 degrees; a moment out is forgiven, a drift isn't", () =>
            {
                var w = new CourseWatch();
                float t = 0f;
                for (; t < 10f; t += 0.1f) w.Look(t, 40f);
                T.False(w.Settled, "not yet");
                for (; t < 20f; t += 0.1f) w.Look(t, 4f);
                T.True(w.Settled && w.SettledAt > 12.9f && w.SettledAt < 13.3f, "3 seconds in");
                for (; t < 100f; t += 0.1f) w.Look(t, -5f);
                for (int i = 0; i < 10; i++, t += 0.1f) w.Look(t, -13f);
                T.True(w.Held, "a wave");
                for (; t < 130f; t += 0.1f) w.Look(t, 14f);
                T.False(w.Held, "wandered off");
            });

            Add("back on course after a change of PC", () =>
            {
                var b = new BackOnCourse(100f);
                for (float t = 90f; t < 110f; t += 0.1f) b.Look(t, t < 101.95f ? 15f : 3f);
                Near(2f, b.Took, 0.11f, "two seconds off");
                b = new BackOnCourse(100f);
                for (float t = 90f; t < 110f; t += 0.1f) b.Look(t, 3f);
                Near(0f, b.Took, 0.11f, "never off");
                b = new BackOnCourse(100f);
                for (float t = 90f; t < 110f; t += 0.1f) b.Look(t, 30f);
                Near(-1f, b.Took, 0.001f, "never back");
            });

            Add("a hop is what her speed doesn't explain", () =>
            {
                var h = new HopWatch();
                float x = 1000f;
                for (int i = 0; i < 50; i++) { x += 0.7f; h.Look(x, 500f, 0.1f); }
                Near(0f, h.Biggest, 0.02f, "sailing along at 7 m/s");
                x += 0.7f + 3f;
                h.Look(x, 500f, 0.1f);
                Near(3f, h.Biggest, 0.05f, "put 3 m further");
            });
        }
    }
}
