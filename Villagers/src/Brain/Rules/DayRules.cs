using System;

namespace Villagers
{
    /// <summary>The hours of a villager's day, as fractions of it. No game in here, so the tests can run it.</summary>
    internal static class DayRules
    {
        public const float Hour = 1f / 24f;

        /// <summary>A day's length in minutes, which the shift lengths are set against (a longer day stretches them with it).</summary>
        public const float Minutes = 30f;

        // The game's day isn't even: of a 30-minute day, daylight (0.25 to 0.75 of its clock) lasts 21 minutes and the
        // dark 9, 4.5 either side of midnight.
        private const float DawnRaw = 0.15f, DuskRaw = 0.85f;

        /// <summary>The game's clock (0.25 dawn, 0.75 sunset) for a share of the day's real time (0.15 dawn, 0.85 sunset).</summary>
        public static float Clock(float raw)
        {
            raw -= (float)Math.Floor(raw);
            if (raw < DawnRaw) return raw / DawnRaw * 0.25f;
            if (raw <= DuskRaw) return 0.25f + (raw - DawnRaw) / (DuskRaw - DawnRaw) * 0.5f;
            return 0.75f + (raw - DuskRaw) / (1f - DuskRaw) * 0.25f;
        }

        /// <summary>The game's clock this many minutes after dawn, in a 30-minute day.</summary>
        public static float After(float minutes) => Clock(DawnRaw + minutes / Minutes);

        /// <summary>When the evening begins, for a day shift this many minutes long.</summary>
        public static float EveningAt(float dayMinutes) => After(Fit(dayMinutes, 5f, 24f));

        /// <summary>When the night begins. At least two minutes of it are left before midnight, so it never runs into the next day.</summary>
        public static float NightAt(float dayMinutes, float eveningMinutes) => After(Fit(Fit(dayMinutes, 5f, 24f) + Math.Max(0f, eveningMinutes), 5f, LastNight));

        private const float LastNight = 25f; // midnight comes 25.5 minutes after dawn

        private static float Fit(float x, float lo, float hi) => x < lo ? lo : x > hi ? hi : x;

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
