using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>
    /// A settlement's reputation: what it needs for each tier, what its buildings and a day of ordinary life there are worth,
    /// how much deeds add in a season, how much dearer a tier is before its boss is beaten, and what a settlement that was there before starts with. No game in here, and
    /// no player either: it takes numbers about a settlement and gives numbers back, so the tests can run it, and so could a
    /// settlement nobody owns or that isn't loaded. Tiers are 0 (Camp) to 6 (Town), as in Tiers. Days are the world's own,
    /// never a year or a season's number, so a saved day still means the same after a season's length is changed.
    ///
    /// Amounts are counted in hundredths of a point ("cents" here), so that a day's 1.85 isn't lost to rounding.
    /// </summary>
    internal static class ReputationRules
    {
        public const int Tiers = 7;
        /// <summary>The season length RepSeasonMax is written for: a shorter season gives that much less.</summary>
        public const int UsualDays = 10;
        public const int Most = 9999999;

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

        private static readonly int[] s_workers = { 0, 3, 6, 10, 12, 14, 16 };

        /// <summary>The villagers at work a tier needs, all it asks for beside the reputation. The same numbers as on the checklist in Tiers.</summary>
        public static int WorkersFor(int tier) => s_workers[Math.Min(Tiers - 1, Math.Max(0, tier))];

        // ---------- a tier past the bosses beaten ----------

        /// <summary>
        /// The reputation raising to a tier takes, with down[t] telling whether tier t's boss is beaten (or it has none). Each
        /// step whose boss still lives costs so many times as much, and again so many times for every other boss before it that
        /// lives too: with 10 and 5 the first step past the bosses costs 10 times its usual, the next 50 times. Once a boss is
        /// beaten its step is back to the usual, so what was saved up counts at once. No tier is out of reach, in so many words.
        /// </summary>
        public static int Need(int[] marks, bool[] down, int tier, int ahead, int further)
        {
            tier = Math.Min(Tiers - 1, Math.Max(0, tier));
            double sum = marks[0], times = Math.Max(1, ahead);
            for (int t = 1; t <= tier; t++)
            {
                double step = marks[t] - marks[t - 1];
                if (t < down.Length && !down[t]) { step *= times; times *= Math.Max(1, further); }
                sum += step;
            }
            return (int)Math.Min(Most, sum);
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
            /// <summary>The start of its next point, in hundredths.</summary>
            public int Part;
            /// <summary>The most its buildings in use were ever worth together (BuildingsWorth), which is what it has had for them; under 0 before they were first counted.</summary>
            public int Built;

            public static Kept None => new Kept { Points = -1, Built = -1 };
        }

        /// <summary>
        /// A settlement as reputation finds it. One that never had any, or that rose a tier by boss while reputation was off,
        /// has at least what its tier needs. Its buildings are counted into that, not on top of it (Build).
        /// </summary>
        public static Kept Settle(Kept k, int tier, int[] marks)
        {
            tier = Math.Min(Tiers - 1, Math.Max(0, tier));
            if (k.Points < 0) k = new Kept { Points = marks[tier], Built = -1 };
            else if (tier > k.Tier) { k.Points = Math.Max(k.Points, marks[tier]); k.Built = -1; }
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

        /// <summary>Adds what a quest, raid or feast gives, as far as the season has room for it. Returns the points added.</summary>
        public static int Earn(ref Kept k, int amount, int day, int days, int max)
        {
            int earned = EarnedNow(k, day, days);
            int add = Math.Min(Math.Max(0, amount), Math.Max(0, SeasonMax(max, days) - earned));
            k.Day = day;
            k.Earned = earned + add;
            return Give(ref k, add);
        }

        /// <summary>Adds this many points. Returns how many were added.</summary>
        public static int Give(ref Kept k, int amount)
        {
            int had = Math.Max(0, k.Points);
            Add(ref k, Math.Max(0, amount) * 100L);
            return k.Points - had;
        }

        /// <summary>Adds hundredths of a point. Returns how many were added.</summary>
        public static int Add(ref Kept k, long cents)
        {
            long had = Math.Max(0, k.Points) * 100L + Math.Min(99, Math.Max(0, k.Part)), now = Math.Min(Most * 100L, had + Math.Max(0L, cents));
            k.Points = (int)(now / 100L);
            k.Part = (int)(now % 100L);
            k.Best = Math.Max(k.Best, k.Points);
            return (int)Math.Min(int.MaxValue, Math.Max(0L, now - had));
        }

        /// <summary>Takes some away, never below 0. Returns what was taken.</summary>
        public static int Lose(ref Kept k, int amount)
        {
            int had = Math.Max(0, k.Points), take = Math.Min(had, Math.Max(0, amount));
            k.Points = had - take;
            return take;
        }

        // ---------- buildings ----------

        /// <summary>
        /// What the buildings in use at one moment are worth together, in points, from how many there are of each kind: the
        /// first of a kind, and less for a second. More of the same add nothing.
        /// </summary>
        public static int BuildingsWorth(IEnumerable<int> ofEachKind, int first, int second)
        {
            long sum = 0;
            foreach (int n in ofEachKind) sum += BuildingWorth(n, first, second);
            return (int)Math.Min(Most, sum);
        }

        /// <summary>What this many of one kind are worth.</summary>
        public static int BuildingWorth(int n, int first, int second) => (n > 0 ? Math.Max(0, first) : 0) + (n > 1 ? Math.Max(0, second) : 0);

        /// <summary>How many of a kind are in use: each needs somebody of its own at work.</summary>
        public static int InUse(int buildings, int workers) => Math.Max(0, Math.Min(buildings, workers));

        /// <summary>
        /// Adds what new buildings give: as much as they're worth together more than they ever were. So a building that's torn
        /// down and built again, a sign changed from one kind to the next, or a worker sent round from house to house gives
        /// nothing. The first time, what stands already counts towards what the settlement has, not on top of it. Returns the
        /// points added.
        /// </summary>
        public static int Build(ref Kept k, int worth)
        {
            int had = Math.Max(0, k.Points);
            worth = Math.Max(0, worth);
            if (k.Built < 0)
            {
                k.Points = Math.Max(had, worth);
                k.Best = Math.Max(k.Best, k.Points);
                k.Built = worth;
            }
            else if (worth > k.Built)
            {
                Give(ref k, worth - k.Built);
                k.Built = worth;
            }
            return k.Points - had;
        }

        // ---------- a day of ordinary life ----------

        /// <summary>How a settlement is doing at one moment. Nothing in it says whose it is, or whether anyone is there to see.</summary>
        public struct Life
        {
            /// <summary>Those who live and work there, and how many of them are fed, have a bed and are owed no wages.</summary>
            public int People, Fed, Housed, Paid;
            /// <summary>Their average happiness, 0 to 100.</summary>
            public float Happy;
            /// <summary>The kinds of building that are in use: a House somebody sleeps in, a Tavern with a cook...</summary>
            public int Buildings;
        }

        /// <summary>Happiness under this adds nothing, and from HappyAll on all it can.</summary>
        public const float HappyNone = 40f, HappyAll = 75f;

        /// <summary>0 to 1, how much of its happiness counts.</summary>
        public static double HappyShare(float happy) => Math.Min(1.0, Math.Max(0.0, (happy - HappyNone) / (HappyAll - HappyNone)));

        /// <summary>
        /// What a whole day like this is worth, in hundredths of a point. Life is what its people
        /// add when all of them are fed, housed, paid and happy, a quarter for each; each kind of building in use adds the
        /// same on top. Nothing when nobody lives there.
        /// </summary>
        public static int DayWorth(Life l, double life, double building)
        {
            if (l.People <= 0) return 0;
            double Share(int n) => Math.Min(1.0, Math.Max(0, n) / (double)l.People);
            double people = (Share(l.Fed) + Share(l.Housed) + Share(l.Paid) + HappyShare(l.Happy)) / 4.0;
            double points = Math.Max(0.0, life) * people + Math.Max(0.0, building) * Math.Max(0, l.Buildings);
            return (int)Math.Round(Math.Min(10000.0, points) * 100.0, MidpointRounding.AwayFromZero);
        }

        /// <summary>The day being judged, and what the last one came to.</summary>
        public struct DayBook
        {
            /// <summary>The world day being looked at; under 0 when none has been.</summary>
            public int Day;
            /// <summary>What the looks at it came to together, and how many there were.</summary>
            public int Sum, Looks;
            /// <summary>What the last day that could be judged was worth.</summary>
            public int Last;

            public static DayBook None => new DayBook { Day = -1 };
        }

        /// <summary>Fewer looks than this, and a day goes by the one before it: someone only passed by.</summary>
        public const int LooksLeast = 4;

        /// <summary>
        /// One look at a settlement. Worth is what a day like now is worth (DayWorth), or under 0 when it can't be seen well
        /// enough to say. Returns what the days that are over since the last look came to, in hundredths: each is judged by the
        /// average of its looks. Days nobody looked at go by the last one somebody did, at most this many of them.
        /// </summary>
        public static int LookAtDay(ref DayBook b, int day, int worth, int unseenMost)
        {
            int due = 0;
            if (b.Day < 0 || day < b.Day) b = new DayBook { Day = day, Last = b.Day < 0 ? 0 : b.Last };
            else if (day > b.Day)
            {
                long over = day - b.Day;
                unseenMost = Math.Max(0, unseenMost);
                if (b.Looks >= LooksLeast)
                {
                    b.Last = b.Sum / b.Looks;
                    due = (int)Math.Min(int.MaxValue, b.Last * (1L + Math.Min(over - 1, unseenMost)));
                }
                else due = (int)Math.Min(int.MaxValue, b.Last * Math.Min(over, unseenMost));
                b.Day = day;
                b.Sum = b.Looks = 0;
            }
            if (worth >= 0) { b.Sum += worth; b.Looks++; }
            return due;
        }

        /// <summary>1.85 of a point: "1.9".</summary>
        public static string Say(int cents) =>
            (Math.Round(cents / 10.0, MidpointRounding.AwayFromZero) / 10.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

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
