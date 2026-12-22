using System;

namespace Villagers
{
    /// <summary>The hours of a villager's day, as fractions of it. No game in here, so the tests can run it.</summary>
    internal static class DayRules
    {
        public const float Hour = 1f / 24f;

        /// <summary>When the working day ends. A Bard stops an hour before the rest, so the music is on when they come in; one who's up late by nature doesn't start late.</summary>
        public static float StopWork(float usual, float shift, bool bard) => bard ? usual + Math.Min(shift, 0f) - Hour : usual + shift;

        /// <summary>When they go to bed (before their own small spread). A night owl with the Bard's job plays on for two hours more.</summary>
        public static float Bed(float usual, float shift, bool bard) => usual + shift + (bard && shift > 0f ? 2f * Hour : 0f);

        /// <summary>The hour for the morning prayers, the first after waking, has gone by.</summary>
        public static bool PrayersOver(float now, float wake) => now >= wake + Hour;

        /// <summary>The first day a new Priest can say morning prayers: today when it isn't morning yet, else tomorrow.</summary>
        public static int FirstPrayers(int today, float now, float wake) => now < wake ? today : today + 1;
    }
}
