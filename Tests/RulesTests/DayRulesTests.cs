using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>When a Bard goes to the Tavern, and when a new Priest can first pray.</summary>
    internal static class DayRulesTests
    {
        private static bool Near(float a, float b) => Math.Abs(a - b) < 0.0001f;

        private static void BardIsEarly()
        {
            float others = DayRules.StopWork(0.70f, 0f, false);
            T.True(Near(others, 0.70f), "others stop at the usual time");
            T.True(Near(DayRules.StopWork(0.70f, 0f, true), others - DayRules.Hour), "a Bard an hour before");
            T.True(Near(DayRules.StopWork(0.70f, 0.04f, true), others - DayRules.Hour), "a night owl Bard no later");
            T.True(DayRules.StopWork(0.70f, 0f, true) < DayRules.StopWork(0.70f, -0.04f, false), "there before the early risers");
        }

        private static void NewPriestWaits()
        {
            T.True(DayRules.FirstPrayers(5, 0.10f, 0.25f) == 5, "made one at night: this morning");
            T.True(DayRules.FirstPrayers(5, 0.25f, 0.25f) == 6, "made one as the day starts: tomorrow");
            T.True(DayRules.FirstPrayers(5, 0.60f, 0.25f) == 6, "made one by day: tomorrow");
        }

        private static void NightBardPlaysOn()
        {
            float others = DayRules.Bed(0.76f, 0f, false);
            T.True(Near(DayRules.Bed(0.76f, 0f, true), others), "a Bard goes to bed with the rest");
            T.True(Near(DayRules.Bed(0.76f, -0.04f, true), 0.72f), "an early riser Bard goes early");
            T.True(Near(DayRules.Bed(0.76f, 0.04f, false), 0.80f), "a night owl in another job: an hour later");
            T.True(Near(DayRules.Bed(0.76f, 0.04f, true), 0.80f + 2f * DayRules.Hour), "a night owl Bard: two more");
        }

        private static void PrayersTakeTheFirstHour()
        {
            T.True(!DayRules.PrayersOver(0.10f, 0.25f), "not at night");
            T.True(!DayRules.PrayersOver(0.26f, 0.25f), "still at it");
            T.True(DayRules.PrayersOver(0.30f, 0.25f), "said, seen or not");
            T.True(DayRules.PrayersOver(0.72f, 0.25f), "at dusk too");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            to.Add(new KeyValuePair<string, Action>("day: a Bard is at the Tavern an hour before the rest", BardIsEarly));
            to.Add(new KeyValuePair<string, Action>("day: a new Priest first prays the next morning", NewPriestWaits));
            to.Add(new KeyValuePair<string, Action>("day: a night owl Bard plays on after bedtime", NightBardPlaysOn));
            to.Add(new KeyValuePair<string, Action>("day: the prayers are said by the end of the first hour", PrayersTakeTheFirstHour));
        }
    }
}
