using System;

namespace Villagers
{
    /// <summary>
    /// The year as the Seasons mod keeps it: which season it is, which day of it, and how long each one lasts. No game in here,
    /// so the tests can run it. Anything kept in a world is a world day, never a year or a day of a season, so it still means
    /// the same after a season's length is changed.
    /// </summary>
    internal static class YearRules
    {
        public const int Spring = 0, Summer = 1, Fall = 2, Winter = 3;

        private static readonly string[] s_names = { "Spring", "Summer", "Fall", "Winter" };
        public static string Name(int season) => s_names[((season % 4) + 4) % 4];

        /// <summary>One day of the year.</summary>
        public struct Now
        {
            public int Season;
            /// <summary>The day in the season, 1 on its first.</summary>
            public int Day;
            /// <summary>The world's own day.</summary>
            public int World;
            /// <summary>The days of each season, spring first.</summary>
            public int[] Lengths;

            public int Length => LengthOf(Season);
            public int LengthOf(int season) => Lengths != null && season >= 0 && season < Lengths.Length ? Math.Max(1, Lengths[season]) : 10;
            /// <summary>Days of this season still to come, today included. A season that waits for you to sleep has 1 left.</summary>
            public int Left => Math.Max(1, Length - Math.Max(1, Day) + 1);
            /// <summary>The world day this season began.</summary>
            public int Began => World - Math.Max(1, Day) + 1;
        }

        /// <summary>Days until the first day of this season; 0 while it's on.</summary>
        public static int DaysUntil(Now n, int season)
        {
            if (n.Season == season) return 0;
            int days = n.Left;
            for (int s = (n.Season + 1) % 4; s != season; s = (s + 1) % 4) days += n.LengthOf(s);
            return days;
        }

        /// <summary>How many of the last so many days (up to now, in parts of a day too) were in this season.</summary>
        public static float DaysIn(Now n, int season, float back, float today)
        {
            float got = 0f, left = Math.Max(0f, back);
            float here = Math.Max(0, n.Day - 1) + Math.Min(1f, Math.Max(0f, today)); // of the season it is now
            int s = n.Season;
            for (int i = 0; i < 40 && left > 0f; i++)
            {
                float take = Math.Min(left, here);
                if (s == season) got += take;
                left -= take;
                s = (s + 3) % 4;
                here = n.LengthOf(s);
            }
            return got;
        }

        /// <summary>An amount written for a season of 10 days, for a season of this length.</summary>
        public static int Scaled(int amount, int days) =>
            amount == 0 ? 0 : Math.Sign(amount) * Math.Max(1, (int)Math.Round(Math.Abs(amount) * (double)Math.Max(1, days) / 10, MidpointRounding.AwayFromZero));
    }
}
