using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>
    /// A settlement's reputation: what it needs for each tier, how much it can earn in a season, and what a settlement
    /// that was there before starts with. No game in here, so the tests can run it. Tiers are 0 (Camp) to 6 (Town), as in
    /// Tiers. Days are the world's own, never a year or a season's number, so a saved day still means the same after a
    /// season's length is changed.
    /// </summary>
    internal static class ReputationRules
    {
        public const int Tiers = 7;
        /// <summary>The season length RepSeasonMax is written for: a shorter season gives that much less.</summary>
        public const int UsualDays = 10;
        public const int Most = 99999;

        private static readonly int[] s_marks = { 0, 20, 60, 120, 200, 300, 420 };

        /// <summary>
        /// The reputation each tier needs, Camp first, from six numbers for Outpost to Town. One that's missing or can't be
        /// read keeps its default, and none is lower than the tier before it.
        /// </summary>
        public static int[] Marks(string text)
        {
            var marks = (int[])s_marks.Clone();
            string[] parts = (text ?? "").Split(',');
            for (int t = 1; t < Tiers; t++)
            {
                if (t - 1 < parts.Length && int.TryParse(parts[t - 1].Trim(), out int n)) marks[t] = Math.Min(Most, Math.Max(0, n));
                marks[t] = Math.Max(marks[t], marks[t - 1]);
            }
            return marks;
        }

        // ---------- what a settlement keeps ----------

        public struct Kept
        {
            /// <summary>Its reputation; under 0 when it never had one.</summary>
            public int Points;
            /// <summary>The most it ever had.</summary>
            public int Best;
            /// <summary>The tier it had when reputation last looked: one higher now was reached while reputation was off.</summary>
            public int Tier;
            /// <summary>A day in the season Earned counts for.</summary>
            public int Day;
            /// <summary>What quests, raids and feasts gave in that season.</summary>
            public int Earned;

            public static Kept None => new Kept { Points = -1 };
        }

        /// <summary>
        /// A settlement as reputation finds it. One that never had any, or that rose a tier by boss while reputation was off,
        /// has at least what its tier needs.
        /// </summary>
        public static Kept Settle(Kept k, int tier, int[] marks)
        {
            tier = Math.Min(Tiers - 1, Math.Max(0, tier));
            if (k.Points < 0) k = new Kept { Points = marks[tier] };
            else if (tier > k.Tier) k.Points = Math.Max(k.Points, marks[tier]);
            k.Tier = tier;
            k.Best = Math.Max(k.Best, k.Points);
            return k;
        }

        // ---------- the season's limit ----------

        /// <summary>
        /// Which season a day falls in, counted from the start of the world: days 1 to 10 are the first, as in the Seasons mod.
        /// </summary>
        public static int SeasonOf(int day, int days) => day <= 1 ? 0 : (day - 1) / Math.Max(1, days);

        /// <summary>Days until the next season, 1 on a season's last day.</summary>
        public static int DaysLeft(int day, int days)
        {
            days = Math.Max(1, days);
            return days - (Math.Max(1, day) - 1) % days;
        }

        /// <summary>The most quests, raids and feasts give in one season of this length; int.MaxValue for no limit.</summary>
        public static int SeasonMax(int max, int days) =>
            max <= 0 ? int.MaxValue : Math.Max(1, (int)Math.Round(max * (double)Math.Max(1, days) / UsualDays, MidpointRounding.AwayFromZero));

        /// <summary>What it has earned in the season this day is in.</summary>
        public static int EarnedNow(Kept k, int day, int days) => SeasonOf(k.Day, days) == SeasonOf(day, days) ? Math.Max(0, k.Earned) : 0;

        // ---------- gaining and losing ----------

        /// <summary>Adds what a quest, raid or feast gives, as far as the season has room for it. Returns what was added.</summary>
        public static int Earn(ref Kept k, int amount, int day, int days, int max)
        {
            int earned = EarnedNow(k, day, days);
            int add = Math.Min(Math.Max(0, amount), Math.Max(0, SeasonMax(max, days) - earned));
            k.Day = day;
            k.Earned = earned + add;
            return Give(ref k, add);
        }

        /// <summary>Adds what doesn't count towards the season's limit: a boss.</summary>
        public static int Give(ref Kept k, int amount)
        {
            int add = Math.Min(Math.Max(0, amount), Most - Math.Min(Most, Math.Max(0, k.Points)));
            k.Points = Math.Max(0, k.Points) + add;
            k.Best = Math.Max(k.Best, k.Points);
            return add;
        }

        /// <summary>Takes some away, never below 0. Returns what was taken.</summary>
        public static int Lose(ref Kept k, int amount)
        {
            int had = Math.Max(0, k.Points), take = Math.Min(had, Math.Max(0, amount));
            k.Points = had - take;
            return take;
        }

        /// <summary>
        /// What it needs before newcomers come again, or 0 when they aren't put off. They are once its reputation has sunk
        /// under what its tier needs. A settlement raised early by a companion's prestige never had that much: it's put off
        /// only while it has less than it once had.
        /// </summary>
        public static int NewcomersWant(Kept k, int tier, int[] marks)
        {
            int want = Math.Min(marks[Math.Min(Tiers - 1, Math.Max(0, tier))], k.Best);
            return k.Points >= 0 && k.Points < want ? want : 0;
        }

        // ---------- bosses ----------

        /// <summary>The bosses beaten that this settlement hasn't had its reputation for ("a,b" of what it had, or null).</summary>
        public static List<string> NewBosses(string had, IEnumerable<string> beaten)
        {
            var before = new HashSet<string>((had ?? "").Split(','));
            var fresh = new List<string>();
            foreach (string b in beaten) if (!string.IsNullOrEmpty(b) && before.Add(b)) fresh.Add(b);
            return fresh;
        }

        /// <summary>What it had with these added. A boss is never taken off, so each pays once, whatever happens to the world's keys.</summary>
        public static string WithBosses(string had, IEnumerable<string> fresh)
        {
            var all = new List<string>();
            foreach (string b in (had ?? "").Split(',')) if (b.Length > 0 && !all.Contains(b)) all.Add(b);
            foreach (string b in fresh) if (!string.IsNullOrEmpty(b) && !all.Contains(b)) all.Add(b);
            return string.Join(",", all.ToArray());
        }

        // ---------- raids ----------

        /// <summary>Shorter than this (seconds) wasn't a raid held off, as in the saga.</summary>
        public const long RaidLeast = 20;
        /// <summary>Not looked at for longer than this (seconds), and nobody was here to hold it off.</summary>
        public const long RaidGap = 60;

        /// <summary>
        /// One look at a settlement: whether a raid is on, at this time (in game seconds). From and To are when the raid began
        /// and when it was last seen, 0 for none; they're kept on the stone, so a raid counts once when another game takes the
        /// settlement over halfway. True when a raid has just been held off.
        /// </summary>
        public static bool RaidLook(ref long from, ref long to, bool on, long now)
        {
            if (on)
            {
                if (from <= 0 || Math.Abs(now - to) > RaidGap) from = now;
                to = now;
                return false;
            }
            if (from <= 0) return false;
            bool held = to - from >= RaidLeast && Math.Abs(now - to) <= RaidGap; // two games' clocks may be a second apart
            from = to = 0;
            return held;
        }
    }
}
