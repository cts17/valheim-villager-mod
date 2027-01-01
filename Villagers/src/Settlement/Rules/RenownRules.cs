using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>
    /// A settlement's renown: what each tier needs, what bosses, its buildings, the jobs done there and a day of ordinary life
    /// are worth, how much deeds add in so many days, and what a settlement that was there before starts with. No game in here,
    /// and no player either: numbers about a settlement go in and numbers come out, so the tests can run it. Tiers are 0 (Camp)
    /// to 6 (Town), as in Tiers. Days are the world's own.
    ///
    /// Made for about 50 days a tier with a boss in each, one or two buildings and one or two jobs beside it. Without bosses it
    /// takes three times as long. All of it fits in a Town of 17 buildings (one of each kind, six Houses in all) and 25 villagers.
    ///
    /// Amounts are counted in hundredths of a point ("cents" here), so that a day's 0.35 isn't lost to rounding.
    /// </summary>
    internal static class RenownRules
    {
        public const int Tiers = 7;
        public const int Most = 9999999;

        private static readonly int[] s_marks = { 0, 100, 200, 300, 400, 500, 600 };

        /// <summary>
        /// The renown each tier needs, Camp first, from six numbers for Outpost to Town. One that's missing or can't be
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

        private static readonly int[] s_workers = { 0, 3, 5, 7, 9, 11, 13 };

        /// <summary>The villagers at work a tier needs, all it asks for beside the renown.</summary>
        public static int WorkersFor(int tier) => s_workers[Math.Min(Tiers - 1, Math.Max(0, tier))];

        // ---------- what a settlement keeps ----------

        public struct Kept
        {
            /// <summary>Its renown; under 0 when it never had one.</summary>
            public int Points;
            /// <summary>The most it ever had.</summary>
            public int Best;
            /// <summary>The tier it had when renown last looked: one higher now was reached while renown was off.</summary>
            public int Tier;
            /// <summary>A day in the season Earned counts for.</summary>
            public int Day;
            /// <summary>What quests, raids and feasts gave in that season.</summary>
            public int Earned;
            /// <summary>The most the bosses beaten were ever worth, which is what it has had for them.</summary>
            public int Bossed;
            /// <summary>The start of its next point, in hundredths.</summary>
            public int Part;
            /// <summary>The most its buildings and jobs were ever worth together (TownWorth), which is what it has had for them; under 0 before they were first counted.</summary>
            public int Built;

            public static Kept None => new Kept { Points = -1, Built = -1 };
        }

        /// <summary>
        /// A settlement as renown finds it, with what the bosses beaten in this world are worth now. Those count in full, also
        /// the ones that fell before its stone was placed. One that never had any renown, or that rose a tier while renown was
        /// off, has at least what its tier needs. Its buildings are counted into that, not on top of it (Build).
        /// </summary>
        public static Kept Settle(Kept k, int tier, int[] marks, int bosses)
        {
            tier = Math.Min(Tiers - 1, Math.Max(0, tier));
            bosses = Math.Max(0, bosses);
            if (k.Points < 0) k = new Kept { Points = Math.Max(marks[tier], bosses), Bossed = bosses, Built = -1 };
            else
            {
                if (bosses > k.Bossed) { Give(ref k, bosses - k.Bossed); k.Bossed = bosses; }
                if (tier > k.Tier) { k.Points = Math.Max(k.Points, marks[tier]); k.Built = -1; }
            }
            k.Tier = tier;
            k.Best = Math.Max(k.Best, k.Points);
            return k;
        }

        // ---------- the season's limit ----------

        /// <summary>
        /// Which season a day falls in, counted from the start of the world: with 50 days in one, days 1 to 50 are the first.
        /// </summary>
        public static int SeasonOf(int day, int days) => day <= 1 ? 0 : (day - 1) / Math.Max(1, days);

        /// <summary>Days until the next season, 1 on a season's last day.</summary>
        public static int DaysLeft(int day, int days)
        {
            days = Math.Max(1, days);
            return days - (Math.Max(1, day) - 1) % days;
        }

        /// <summary>The most quests, raids and feasts give in one season; int.MaxValue for no limit.</summary>
        public static int SeasonMax(int max) => max <= 0 ? int.MaxValue : max;

        /// <summary>What it has earned in the season this day is in.</summary>
        public static int EarnedNow(Kept k, int day, int days) => SeasonOf(k.Day, days) == SeasonOf(day, days) ? Math.Max(0, k.Earned) : 0;

        // ---------- gaining and losing ----------

        /// <summary>Adds what a quest, raid or feast gives, as far as the season has room for it. Returns the points added.</summary>
        public static int Earn(ref Kept k, int amount, int day, int days, int max)
        {
            int earned = EarnedNow(k, day, days);
            int add = Math.Min(Math.Max(0, amount), Math.Max(0, SeasonMax(max) - earned));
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

        // ---------- buildings and jobs ----------

        /// <summary>How many Houses count at this tier: one, and one more with each tier, up to this many.</summary>
        public static int HousesAt(int tier, int most) => Math.Max(1, Math.Min(Math.Min(Tiers - 1, Math.Max(0, tier)) + 1, most));

        /// <summary>How many of these buildings count: one of each other kind in use, and as many Houses as the tier lets.</summary>
        public static int Counted(int otherKinds, int houses, int tier, int mostHouses) =>
            Math.Max(0, otherKinds) + Math.Min(Math.Max(0, houses), HousesAt(tier, mostHouses));

        /// <summary>How many jobs count: each needs somebody of its own, so one villager with a day and an evening job is one.</summary>
        public static int JobsCounted(int jobs, int people) => Math.Max(0, Math.Min(jobs, people));

        /// <summary>What the buildings and jobs at one moment are worth together, in points.</summary>
        public static int TownWorth(int buildings, int jobs, int perBuilding, int perJob) =>
            (int)Math.Min(Most, Math.Max(0, buildings) * (long)Math.Max(0, perBuilding) + Math.Max(0, jobs) * (long)Math.Max(0, perJob));

        /// <summary>
        /// The buildings somebody works in, by kind. Each worker counts for one building, whatever else they could work in, and
        /// they're shared out so as many buildings as can be are in use, one of each kind before a second of any.
        /// buildings: the kind of each (0 to 31); workers: for each, the kinds they work in, a bit for each.
        /// </summary>
        public static Dictionary<int, int> InUse(IEnumerable<int> buildings, IList<int> workers)
        {
            var use = new Dictionary<int, int>();
            var nth = new Dictionary<int, int>();
            var order = new List<int[]>(); // kind, which of its kind
            foreach (int kind in buildings)
            {
                nth.TryGetValue(kind, out int n);
                nth[kind] = n + 1;
                order.Add(new[] { kind, n });
            }
            order.Sort((a, b) => a[1] != b[1] ? a[1].CompareTo(b[1]) : a[0].CompareTo(b[0]));
            var worksAt = new int[workers.Count]; // each worker's building, by its place in the order
            for (int i = 0; i < worksAt.Length; i++) worksAt[i] = -1;
            for (int b = 0; b < order.Count; b++)
                if (Staff(order, workers, worksAt, b, new bool[workers.Count]))
                {
                    use.TryGetValue(order[b][0], out int n);
                    use[order[b][0]] = n + 1;
                }
            return use;
        }

        /// <summary>Finds somebody for this building, moving others on to another building they work in where that frees one.</summary>
        private static bool Staff(List<int[]> order, IList<int> workers, int[] worksAt, int b, bool[] asked)
        {
            for (int w = 0; w < workers.Count; w++)
            {
                if (asked[w] || (workers[w] & (1 << order[b][0])) == 0) continue;
                asked[w] = true;
                if (worksAt[w] >= 0 && !Staff(order, workers, worksAt, worksAt[w], asked)) continue;
                worksAt[w] = b;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Adds what new buildings and jobs give: as much as they're worth together more than they ever were. So a building
        /// that's torn down and built again, a sign changed from one kind to the next, or a worker sent round from job to job
        /// gives nothing. The first time, what stands already counts towards what the settlement has, beside its bosses, not
        /// on top of it. Returns the points added.
        /// </summary>
        public static int Build(ref Kept k, int worth)
        {
            int had = Math.Max(0, k.Points);
            worth = Math.Max(0, worth);
            if (k.Built < 0)
            {
                k.Points = (int)Math.Min(Most, Math.Max((long)had, (long)k.Bossed + worth));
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
        }

        /// <summary>Happiness under this adds nothing, and from HappyAll on all it can.</summary>
        public const float HappyNone = 40f, HappyAll = 75f;

        /// <summary>0 to 1, how much of its happiness counts.</summary>
        public static double HappyShare(float happy) => Math.Min(1.0, Math.Max(0.0, (happy - HappyNone) / (HappyAll - HappyNone)));

        /// <summary>A day this good counts as a whole one: most of its people are fed, housed, paid and happy, not every last one.</summary>
        public const double GoodDay = 0.85;

        /// <summary>
        /// What a whole day like this is worth, in hundredths of a point. Life is what a good day gives: fed, housed, paid and
        /// happy are a quarter each. Nothing when nobody lives there.
        /// </summary>
        public static int DayWorth(Life l, double life)
        {
            if (l.People <= 0) return 0;
            double Share(int n) => Math.Min(1.0, Math.Max(0, n) / (double)l.People);
            double people = (Share(l.Fed) + Share(l.Housed) + Share(l.Paid) + HappyShare(l.Happy)) / 4.0;
            double points = Math.Max(0.0, life) * Math.Min(1.0, people / GoodDay);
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

        /// <summary>35 hundredths of a point: "0.35".</summary>
        public static string Say(int cents) =>
            (cents / 100.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// What it needs before newcomers come again, or 0 when they aren't put off. They are once its renown has sunk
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
