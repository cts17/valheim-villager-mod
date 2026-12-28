using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>The draw, the aim, and which arrows come back.</summary>
    internal static class ShotRulesTests
    {
        private static void Near(double want, double got, double off, string what) => T.True(Math.Abs(want - got) <= off, $"{what}: wanted {want}, got {got}");

        private static void DrawsLikeAPlayer()
        {
            Near(2.5, ShotRules.DrawSeconds(2.5f, 0f), 0.001, "no skill");
            Near(1.5, ShotRules.DrawSeconds(2.5f, 0.5f), 0.001, "skill 50");
            Near(0.5, ShotRules.DrawSeconds(2.5f, 1f), 0.001, "skill 100");
        }

        private static void FullDraws()
        {
            foreach (float d in new[] { 3f, 7f, 12f, 30f }) T.Eq(1f, ShotRules.ReleaseAt(d, 15f, 0f, 1.5f, false, 0.5f), "standing at " + d);
            T.Eq(1f, ShotRules.ReleaseAt(12f, 15f, 6f, 1.5f, false, 0.5f), "coming, still far");
            T.Eq(0.5f, ShotRules.ReleaseAt(6f, 15f, 6f, 1.5f, false, 0.5f), "nearly here");
            T.Eq(1f, ShotRules.ReleaseAt(7f, 15f, 2f, 0.3f, false, 0.5f), "time to finish");
            T.Eq(0.5f, ShotRules.ReleaseAt(12f, 15f, 0f, 1.5f, true, 0.5f), "low breath, near");
            T.Eq(1f, ShotRules.ReleaseAt(20f, 15f, 0f, 1.5f, true, 0.5f), "low breath, far");
        }

        private static void ArrowsLand()
        {
            foreach (float v in new[] { 40f, 60f, 70f })
                foreach (float g in new[] { 5f, 15f })
                    foreach (float x in new[] { 3f, 10f, 20f, 35f })
                        foreach (float y in new[] { -5f, 0f, 4f })
                        {
                            float rise = ShotRules.AimRise(x, y, v, g, out float t);
                            double len = Math.Sqrt(x * x + rise * rise);
                            Near(x, v * x / len * t, 0.01, $"how far, {v} m/s {g} {x} {y}");
                            Near(y, v * rise / len * t - 0.5 * g * t * t, 0.01, $"how high, {v} m/s {g} {x} {y}");
                        }
            Near(100, ShotRules.AimRise(100f, 0f, 10f, 15f, out _), 0.01, "out of reach: 45 degrees");
        }

        private static void ReadsReturns()
        {
            Dictionary<string, ShotRules.Return> r = ShotRules.ReadReturns("ArrowWood=0.2; ArrowPoison = 0.7>ArrowObsidian ;bad;ArrowFire=0;X=y;ArrowIron=7;");
            T.Eq(4, r.Count, "entries");
            Near(0.2, r["ArrowWood"].Chance, 0.001, "wood");
            T.Eq("ArrowWood", r["ArrowWood"].Item, "wood comes back as wood");
            T.Eq("ArrowObsidian", r["ArrowPoison"].Item, "poison comes back as obsidian");
            T.Eq(0f, r["ArrowFire"].Chance, "fire never");
            T.Eq(1f, r["ArrowIron"].Chance, "no more than always");
            T.Eq(0, ShotRules.ReadReturns(null).Count, "nothing set");
        }

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            tests.Add(new KeyValuePair<string, Action>("shot: draws as fast as a player", DrawsLikeAPlayer));
            tests.Add(new KeyValuePair<string, Action>("shot: draws in full unless rushed", FullDraws));
            tests.Add(new KeyValuePair<string, Action>("shot: arrows land where aimed", ArrowsLand));
            tests.Add(new KeyValuePair<string, Action>("shot: reads which arrows come back", ReadsReturns));
        }
    }
}
