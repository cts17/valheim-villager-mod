using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>A settlement's reputation: the marks, buildings, ordinary days, the season's limit, worlds from before, bosses and raids.</summary>
    internal static class ReputationRulesTests
    {
        private const string Default = "20,60,120,200,300,420";
        private static readonly int[] M = ReputationRules.Marks(Default);

        private static void ReadsMarks()
        {
            T.Eq("0,20,60,120,200,300,420", string.Join(",", M), "the default");
            T.Eq("0,20,60,120,200,300,420", string.Join(",", ReputationRules.Marks("")), "nothing set");
            T.Eq("0,20,60,120,200,300,420", string.Join(",", ReputationRules.Marks(null)), "null");
            T.Eq("0,10,60,120,200,300,420", string.Join(",", ReputationRules.Marks(" 10 , x")), "one set, one unreadable, the rest missing");
            T.Eq("0,0,0,0,0,0,0", string.Join(",", ReputationRules.Marks("0,0,0,0,0,0")), "none needed");
            T.Eq("0,50,50,120,200,300,420", string.Join(",", ReputationRules.Marks("50,30")), "never lower than the tier before");
            T.Eq("0,0,60,120,200,300,420", string.Join(",", ReputationRules.Marks("-5")), "never under 0");
        }

        private static void StartsAtItsTier()
        {
            for (int t = 0; t < ReputationRules.Tiers; t++)
            {
                ReputationRules.Kept k = ReputationRules.Settle(ReputationRules.Kept.None, t, M);
                T.Eq(M[t], k.Points, "tier " + t + " starts at its mark");
                T.Eq(0, ReputationRules.NewcomersWant(k, t, M), "newcomers come at tier " + t);
                T.Eq(0, k.Earned, "nothing of the season's limit used");
            }
        }

        private static void SettlesOnce()
        {
            ReputationRules.Kept k = ReputationRules.Settle(ReputationRules.Kept.None, 2, M);
            ReputationRules.Lose(ref k, 10);
            k = ReputationRules.Settle(k, 2, M);
            T.Eq(50, k.Points, "a loss isn't made good by looking again");
            // off, raised by a boss, and on again
            k = ReputationRules.Settle(k, 3, M);
            T.Eq(120, k.Points, "raised while it was off: its new tier's mark");
            ReputationRules.Give(ref k, 100);
            k = ReputationRules.Settle(k, 4, M);
            T.Eq(220, k.Points, "never lowered");
        }

        private static void SeasonLimit()
        {
            ReputationRules.Kept k = ReputationRules.Settle(ReputationRules.Kept.None, 0, M);
            int got = 0;
            for (int i = 0; i < 30; i++) got += ReputationRules.Earn(ref k, 3, 4, 10, 40);
            T.Eq(40, got, "40 a season, the last one in part");
            T.Eq(40, k.Points, "and that's what it has");
            T.Eq(0, ReputationRules.Earn(ref k, 2, 10, 10, 40), "day 10 is still the first season");
            T.Eq(2, ReputationRules.Earn(ref k, 2, 11, 10, 40), "day 11 is the next");
            T.Eq(2, ReputationRules.EarnedNow(k, 20, 10), "counted from 0 again");
            T.Eq(0, ReputationRules.EarnedNow(k, 21, 10), "and in the one after");
            T.Eq(30, ReputationRules.Give(ref k, 30), "a new building is outside the limit");
            T.Eq(2, ReputationRules.EarnedNow(k, 12, 10), "and doesn't use any of it");
        }

        private static void SeasonLength()
        {
            T.Eq(40, ReputationRules.SeasonMax(40, 10), "10 days");
            T.Eq(12, ReputationRules.SeasonMax(40, 3), "3 days");
            T.Eq(80, ReputationRules.SeasonMax(40, 20), "20 days");
            T.Eq(1, ReputationRules.SeasonMax(1, 1), "at least 1");
            T.Eq(int.MaxValue, ReputationRules.SeasonMax(0, 10), "0 is no limit");
            T.Eq(10, ReputationRules.DaysLeft(1, 10), "all of it on the first day");
            T.Eq(1, ReputationRules.DaysLeft(10, 10), "the last day");
            T.Eq(10, ReputationRules.DaysLeft(11, 10), "the next one's first");
            T.Eq(10, ReputationRules.DaysLeft(0, 10), "before the first morning");
            T.Eq(0, ReputationRules.SeasonOf(0, 10), "day 0");
            T.Eq(1, ReputationRules.SeasonOf(5, 3), "3-day seasons: day 5 is in the second");
            // the same per day whatever the length
            foreach (int days in new[] { 5, 10, 20 })
            {
                ReputationRules.Kept k = ReputationRules.Settle(ReputationRules.Kept.None, 0, M);
                for (int d = 1; d <= 100; d++) for (int q = 0; q < 20; q++) ReputationRules.Earn(ref k, 2, d, days, 40);
                T.Eq(400, k.Points, $"100 days in seasons of {days}");
            }
        }

        private static void NoLimit()
        {
            ReputationRules.Kept k = ReputationRules.Settle(ReputationRules.Kept.None, 0, M);
            for (int i = 0; i < 100; i++) ReputationRules.Earn(ref k, 2, 1, 10, 0);
            T.Eq(200, k.Points, "no limit set");
            ReputationRules.Give(ref k, int.MaxValue);
            ReputationRules.Give(ref k, int.MaxValue);
            T.Eq(ReputationRules.Most, k.Points, "stops at the most there is");
            T.Eq(0, ReputationRules.Earn(ref k, -5, 1, 10, 0), "a negative amount set for a gain gives nothing");
        }

        private static void Sinks()
        {
            ReputationRules.Kept k = ReputationRules.Settle(ReputationRules.Kept.None, 1, M);
            T.Eq(10, ReputationRules.Lose(ref k, 10), "20 to 10");
            T.Eq(20, ReputationRules.NewcomersWant(k, 1, M), "an Outpost under 20 gets no newcomers");
            T.Eq(10, ReputationRules.Lose(ref k, 25), "only what there is");
            T.Eq(0, k.Points, "never under 0");
            ReputationRules.Give(ref k, 20);
            T.Eq(0, ReputationRules.NewcomersWant(k, 1, M), "back at 20 they come again");
            ReputationRules.Give(ref k, 30);
            ReputationRules.Lose(ref k, 10);
            T.Eq(0, ReputationRules.NewcomersWant(k, 1, M), "40 is still plenty for an Outpost");
        }

        private static void RaisedByPrestige()
        {
            // a Camp taken to Hamlet by a companion's prestige, with 8 earned: it never had the 120
            ReputationRules.Kept k = ReputationRules.Settle(ReputationRules.Kept.None, 0, M);
            ReputationRules.Earn(ref k, 8, 1, 10, 40);
            k.Tier = 3; // noted as it's raised
            k = ReputationRules.Settle(k, 3, M);
            T.Eq(8, k.Points, "no reputation as a present");
            T.Eq(0, ReputationRules.NewcomersWant(k, 3, M), "newcomers aren't put off");
            ReputationRules.Lose(ref k, 5);
            T.Eq(8, ReputationRules.NewcomersWant(k, 3, M), "only once it's lost some, until it's back");
        }

        private static void Raids()
        {
            long from = 0, to = 0, now = 1000;
            int held = 0;
            void Look(bool on, int after) { now += after; if (ReputationRules.RaidLook(ref from, ref to, on, now)) held++; }
            for (int i = 0; i < 20; i++) Look(true, 5);
            Look(false, 5);
            T.Eq(1, held, "held off");
            Look(false, 5);
            T.Eq(1, held, "once");
            Look(true, 5); Look(true, 5); Look(false, 5);
            T.Eq(1, held, "over within 20 s: no raid");
            for (int i = 0; i < 5; i++) Look(true, 5);
            Look(false, 600);
            T.Eq(1, held, "everyone ran off, and came back later");
            for (int i = 0; i < 3; i++) Look(true, 5);
            Look(true, 30); // another game takes it over halfway, from what the stone says
            Look(false, 5);
            T.Eq(2, held, "counted once across two games");
            for (int i = 0; i < 9; i++) Look(true, 5);
            Look(true, 600); Look(false, 5);
            T.Eq(2, held, "a new raid after a gap starts again");
            for (int i = 0; i < 9; i++) Look(true, 5);
            Look(false, -1);
            T.Eq(3, held, "the next game's clock is a second behind");
        }

        private static void PastTheBosses()
        {
            int Need(int tier, int bosses) { var down = new bool[7]; for (int t = 1; t <= bosses; t++) down[t] = true; return ReputationRules.Need(M, down, tier, 10, 5); }
            for (int t = 0; t <= 6; t++) T.Eq(M[t], Need(t, 6), "every boss beaten: the usual, tier " + t);
            T.Eq(200, Need(1, 0), "an Outpost without Eikthyr: 10 times its 20");
            T.Eq(20 + 400, Need(2, 1), "a Homestead without the Elder: its own step only");
            T.Eq(60 + 600, Need(3, 2), "a Hamlet without Bonemass");
            T.Eq(300 + 1200, Need(6, 5), "a Town without the Queen");
            T.Eq(200 + 40 * 50, Need(2, 0), "two past the bosses: 50 times for the second");
            T.Eq(200 + 40 * 50 + 60 * 250, Need(3, 0), "three: 250 times for the third");
            T.Eq(60, Need(2, 2), "the boss falls: back to the usual at once");
            T.Eq(20 * 10 + 40, ReputationRules.Need(M, new[] { true, false, true }, 2, 10, 5), "the Elder before Eikthyr: only Eikthyr's step is dear");
            T.Eq(420, ReputationRules.Need(M, new bool[7], 6, 1, 1), "1 and 1: bosses make no difference");
            T.Eq(420, ReputationRules.Need(M, new bool[7], 6, 0, -5), "nor do amounts that make no sense");
            T.Eq(ReputationRules.Most, ReputationRules.Need(M, new bool[7], 6, 1000, 1000), "never more than there can be");
        }

        private static void Parts()
        {
            ReputationRules.Kept k = ReputationRules.Settle(ReputationRules.Kept.None, 0, M);
            T.Eq(185, ReputationRules.Add(ref k, 185), "a day of 1.85");
            T.Eq(1, k.Points, "1 to see");
            T.Eq(85, k.Part, "and the start of the next");
            ReputationRules.Add(ref k, 185);
            T.Eq(3, k.Points, "two of them: 3.7");
            ReputationRules.Earn(ref k, 2, 1, 10, 40);
            T.Eq(70, k.Part, "a quest leaves the part as it was");
        }

        private static ReputationRules.Life Life(int people, int fed, int housed, int paid, float happy, int buildings) =>
            new ReputationRules.Life { People = people, Fed = fed, Housed = housed, Paid = paid, Happy = happy, Buildings = buildings };

        private static void ADay()
        {
            int Worth(ReputationRules.Life l) => ReputationRules.DayWorth(l, 1.2, 0.15);
            T.Eq(120, Worth(Life(6, 6, 6, 6, 80f, 0)), "all well: 1.2");
            T.Eq(195, Worth(Life(6, 6, 6, 6, 80f, 5)), "with five kinds of building in use");
            T.Eq(90, Worth(Life(6, 0, 6, 6, 80f, 0)), "nobody fed: a quarter less");
            T.Eq(105, Worth(Life(6, 3, 6, 6, 80f, 0)), "half of them: half of that");
            T.Eq(90, Worth(Life(6, 6, 6, 6, 40f, 0)), "unhappy");
            T.Eq(105, Worth(Life(6, 6, 6, 6, 57.5f, 0)), "half way");
            T.Eq(0, Worth(Life(6, 0, 0, 0, 0f, 0)), "never under 0");
            T.Eq(0, Worth(Life(0, 0, 0, 0, 100f, 5)), "nobody lives there");
            T.Eq(Worth(Life(3, 3, 3, 3, 80f, 2)), Worth(Life(21, 21, 21, 21, 80f, 2)), "by share, not by number");
            T.Eq(0, ReputationRules.DayWorth(Life(3, 3, 3, 3, 80f, 2), -1, -1), "a negative amount set gives nothing");
            T.Eq("1.9", ReputationRules.Say(185), "1.85 is shown as 1.9");
            T.Eq("2", ReputationRules.Say(200), "2");
        }

        private static void DaysPass()
        {
            ReputationRules.DayBook b = ReputationRules.DayBook.None;
            T.Eq(0, ReputationRules.LookAtDay(ref b, 7, 200, 3), "the first look");
            for (int i = 0; i < 9; i++) T.Eq(0, ReputationRules.LookAtDay(ref b, 7, i < 4 ? 200 : 100, 3), "nothing while the day lasts");
            T.Eq(150, ReputationRules.LookAtDay(ref b, 8, 300, 3), "the average of the day that's over");
            T.Eq(150, b.Last, "kept");
            T.Eq(150, ReputationRules.LookAtDay(ref b, 9, -1, 3), "only one look: it goes by the day before");
            T.Eq(450, ReputationRules.LookAtDay(ref b, 20, -1, 3), "11 days nobody saw: 3 of them");
            for (int i = 0; i < 4; i++) ReputationRules.LookAtDay(ref b, 20, 200, 3);
            T.Eq(600, ReputationRules.LookAtDay(ref b, 23, -1, 3), "the day itself, and the two after it");
            T.Eq(0, ReputationRules.LookAtDay(ref b, 24, -1, 0), "days away switched off");
            T.Eq(0, ReputationRules.LookAtDay(ref b, 5, -1, 3), "the clock set back: nothing");
            T.Eq(200, ReputationRules.LookAtDay(ref b, 6, -1, 3), "and on from there");
        }

        private static void Buildings()
        {
            int Worth(params int[] n) => ReputationRules.BuildingsWorth(n, 15, 5);
            T.Eq(0, Worth(), "none");
            T.Eq(15, Worth(1, 0), "the first of a kind, and one not in use");
            T.Eq(20, Worth(2), "a second gives less");
            T.Eq(20, Worth(9), "more of the same nothing");
            T.Eq(45, Worth(1, 1, 1), "three kinds");
            T.Eq(0, ReputationRules.BuildingsWorth(new[] { 2 }, -3, -1), "a negative amount set gives nothing");
            T.Eq(1, ReputationRules.InUse(3, 1), "one cook, three Taverns");
            T.Eq(2, ReputationRules.InUse(2, 5), "five cooks, two Taverns");

            ReputationRules.Kept k = ReputationRules.Settle(ReputationRules.Kept.None, 0, M);
            T.Eq(0, ReputationRules.Build(ref k, 0), "a bare camp");
            T.Eq(15, ReputationRules.Build(ref k, Worth(1)), "a House");
            T.Eq(0, ReputationRules.Build(ref k, Worth(1)), "once");
            T.Eq(0, ReputationRules.Build(ref k, Worth(0)), "torn down: nothing lost");
            T.Eq(0, ReputationRules.Build(ref k, Worth(1)), "built again: nothing");
            T.Eq(0, ReputationRules.Build(ref k, Worth(0, 1)), "or as another kind");
            T.Eq(15, ReputationRules.Build(ref k, Worth(1, 1)), "both at once: the second kind");
            T.Eq(5, ReputationRules.Build(ref k, Worth(2, 1)), "a second House");
            T.Eq(10, ReputationRules.Build(ref k, Worth(1, 1, 1)), "turned into a third kind: what that's worth more");
            T.Eq(45, k.Points, "three kinds in all");
            T.Eq(0, ReputationRules.EarnedNow(k, 1, 10), "outside the season's limit");
        }

        private static void BuildingsFromBefore()
        {
            ReputationRules.Kept k = ReputationRules.Settle(ReputationRules.Kept.None, 2, M);
            T.Eq(0, ReputationRules.Build(ref k, 45), "a Homestead with three kinds: counted in its 60");
            T.Eq(15, ReputationRules.Build(ref k, 60), "the next one adds");
            T.Eq(75, k.Points, "to that");
            k = ReputationRules.Settle(ReputationRules.Kept.None, 2, M);
            T.Eq(60, ReputationRules.Build(ref k, 120), "one with eight: what they're worth");
            T.Eq(120, k.Points, "in place of its 60, not on top");
            // off, more built, raised by a boss, and on again
            k = ReputationRules.Settle(k, 3, M);
            ReputationRules.Build(ref k, 165);
            T.Eq(165, k.Points, "counted afresh, not twice");
            k = ReputationRules.Settle(k, 3, M);
            T.Eq(15, ReputationRules.Build(ref k, 180), "and on from there");
        }

        private static void Villagers()
        {
            T.Eq("0,3,6,10,12,14,16", string.Join(",", Array.ConvertAll(new[] { 0, 1, 2, 3, 4, 5, 6 }, ReputationRules.WorkersFor)), "as on the checklist");
            T.Eq(16, ReputationRules.WorkersFor(9), "no tier past Town");
        }

        /// <summary>
        /// How long each tier takes, by arithmetic: the day of the world it's reached. The settlement does well (85% of what its
        /// people can add) and has the villagers in time. One more building comes into use every so many days, a new kind while
        /// its tier opens one and else a second, as many as its worker limit has hands for (House and Storehouse need none).
        /// The bosses fall on these days, in the order of the tiers. From is a settlement that's at a tier already, with all
        /// that tier has hands for in use.
        /// </summary>
        private static int[] Pace(int buildEvery, double deedsADay, int[] bossDays, int from = 0)
        {
            int[] opens = { 2, 7, 11, 12, 12, 12 }, limit = { 3, 6, 9, 12, 15, 18 };
            ReputationRules.Kept k = ReputationRules.Settle(ReputationRules.Kept.None, from, M);
            int kinds = 0, seconds = 0;
            void One(int tier)
            {
                if (kinds + seconds >= limit[tier] + 2) return;
                if (kinds < opens[tier]) kinds++;
                else if (seconds < kinds) seconds++;
            }
            if (from > 0) for (int i = 0; i < 30; i++) One(from);
            ReputationRules.Build(ref k, kinds * 15 + seconds * 5);
            var at = new List<int>();
            double deeds = 0;
            for (int day = 1; day < 5000 && from + at.Count < 6; day++)
            {
                int tier = from + at.Count;
                if (day % buildEvery == 0) One(tier);
                ReputationRules.Build(ref k, kinds * 15 + seconds * 5);
                int well = (int)Math.Round(ReputationRules.DayWorth(Life(1, 1, 1, 1, 100f, 0), 1.2, 0.15) * 0.85);
                ReputationRules.Add(ref k, well + ReputationRules.DayWorth(Life(1, 0, 0, 0, 0f, kinds), 1.2, 0.15));
                deeds += deedsADay;
                int whole = (int)deeds;
                deeds -= whole;
                ReputationRules.Earn(ref k, whole, day, 10, 40);
                var down = new bool[7];
                for (int t = 1; t <= 6; t++) down[t] = t <= from || (t - 1 < bossDays.Length && bossDays[t - 1] <= day);
                while (from + at.Count < 6 && k.Points >= ReputationRules.Need(M, down, from + at.Count + 1, 10, 5)) at.Add(day);
            }
            return at.ToArray();
        }

        private static void PaceOfTiers()
        {
            int[] first = { 1, 1, 1, 1, 1, 1 }, slow = { 10, 35, 60, 85, 110, 135 }, quick = { 10, 25, 40, 55, 70, 85 };
            void Is(string want, int build, double deeds, int[] bosses, string what) => T.Eq(want, string.Join(",", Pace(build, deeds, bosses)), what);
            Is("10,26,46,70,98,126", 10, 0, first, "bosses already beaten, a building every 10 days");
            Is("5,12,22,35,50,68", 5, 1.5, first, "bosses already beaten, a building every 5 days and a few deeds");
            Is("10,35,60,85,110,135", 10, 0, slow, "a boss every 25 days, a building every 10");
            Is("10,35,60,85,110,135", 5, 1.5, slow, "a boss every 25 days, a building every 5 and a few deeds");
            Is("10,25,40,55,70,85", 5, 1.5, quick, "a boss every 15 days, a building every 5 and a few deeds");
        }

        /// <summary>Days for one tier past the bosses, and for a second, from a full settlement that has just been raised as far as they go.</summary>
        private static void PaceWithoutBosses()
        {
            string Past(double deeds)
            {
                var l = new List<string>();
                for (int from = 0; from < 6; from++) { int[] at = Pace(5, deeds, new int[0], from); l.Add(at[0] + (at.Length > 1 ? "/" + at[1] : "")); }
                return string.Join(" ", l);
            }
            T.Eq("123/1136 150/1325 186/1596 259/2027 353/2476 426", Past(0), "ordinary days");
            T.Eq("58/627 87/823 119/1039 170/1324 231/1616 278", Past(1.5), "with a few deeds");
            T.Eq("31/360 52/505 75/658 108/838 146/1024 176", Past(4), "with every deed the season has room for");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            void Add(string name, Action run) => to.Add(new KeyValuePair<string, Action>("reputation: " + name, run));
            Add("reads the marks", ReadsMarks);
            Add("a settlement from before starts at its tier's mark", StartsAtItsTier);
            Add("raised while it was off", SettlesOnce);
            Add("the season's limit", SeasonLimit);
            Add("a season's length", SeasonLength);
            Add("no limit", NoLimit);
            Add("sinking, and newcomers", Sinks);
            Add("raised by prestige", RaisedByPrestige);
            Add("a tier past the bosses beaten", PastTheBosses);
            Add("raids held off", Raids);
            Add("parts of a point", Parts);
            Add("what a day is worth", ADay);
            Add("days pass, seen and unseen", DaysPass);
            Add("new buildings", Buildings);
            Add("buildings that stood before", BuildingsFromBefore);
            Add("the villagers a tier needs", Villagers);
            Add("how long each tier takes", PaceOfTiers);
            Add("how long a tier past the bosses takes", PaceWithoutBosses);
        }
    }
}
