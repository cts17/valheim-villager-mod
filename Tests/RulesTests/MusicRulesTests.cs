using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>How far a Bard's music carries.</summary>
    internal static class MusicRulesTests
    {
        private static void CarriesThenFades()
        {
            // a Bard in the middle of a settlement of 100 m, the listener walking straight out
            float before = 1f;
            for (float d = 0f; d <= 130f; d += 1f)
            {
                float now = MusicRules.Loudness(d, 40f, 100f - d);
                if (d <= 40f) T.True(now == 1f, "in full at " + d);
                T.True(now <= before && before - now < 0.06f, "fades slowly at " + d);
                before = now;
            }
            T.True(MusicRules.Loudness(70f, 40f, 30f) > 0.45f, "about half, half way to the edge");
            T.True(MusicRules.Loudness(100f, 40f, 0f) == 0f, "nothing at the edge");
        }

        private static void SmallSettlement()
        {
            T.True(MusicRules.Loudness(40f, 40f, -10f) == 1f, "40 m even past the edge");
            T.True(MusicRules.Loudness(50f, 40f, -20f) == 0.5f, "then dies away");
            T.True(MusicRules.Loudness(60f, 40f, -30f) == 0f, "gone 20 m on");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("music: carries in full, then fades to the settlement's edge", CarriesThenFades));
            to.Add(new KeyValuePair<string, Action>("music: a small settlement still hears it properly", SmallSettlement));
        }
    }
}
