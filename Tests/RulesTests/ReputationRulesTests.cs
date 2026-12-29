using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>A settlement's reputation: the marks, the season's limit, worlds from before, bosses and raids.</summary>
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
            T.Eq(30, ReputationRules.Give(ref k, 30), "a boss is outside the limit");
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

        private static void Bosses()
        {
            string had = ReputationRules.WithBosses(null, new[] { "a", "b" }); // beaten before
            T.Eq("a,b", had, "noted");
            T.Eq(0, ReputationRules.NewBosses(had, new[] { "a", "b" }).Count, "and they don't pay");
            List<string> fresh = ReputationRules.NewBosses(had, new[] { "a", "b", "c" });
            T.Eq("c", string.Join(",", fresh), "the next one does");
            had = ReputationRules.WithBosses(had, fresh);
            T.Eq(0, ReputationRules.NewBosses(had, new[] { "a", "b", "c" }).Count, "once");
            had = ReputationRules.WithBosses(had, ReputationRules.NewBosses(had, new string[0]));
            T.Eq(0, ReputationRules.NewBosses(had, new[] { "b" }).Count, "not again after the world's keys were reset");
            T.Eq("a", string.Join(",", ReputationRules.NewBosses("", new[] { "a" })), "none beaten before: the first pays");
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

        /// <summary>How long a Town takes with what this version gives, by arithmetic: in days of the world.</summary>
        private static int DaysToTown(int aSeason, int[] bossDays)
        {
            ReputationRules.Kept k = ReputationRules.Settle(ReputationRules.Kept.None, 0, M);
            for (int day = 1; day < 1000; day++)
            {
                foreach (int b in bossDays) if (b == day) ReputationRules.Give(ref k, 30);
                // the season's share, a tenth of it a day
                int by = (day - 1) % 10 + 1;
                ReputationRules.Earn(ref k, aSeason * by / 10 - aSeason * (by - 1) / 10, day, 10, 40);
                if (k.Points >= M[6]) return day;
            }
            return -1;
        }

        private static void Pace()
        {
            var none = new int[0];
            int[] six = { 20, 40, 60, 80, 100, 120 };
            T.Eq(105, DaysToTown(40, none), "the limit reached every season, no boss");
            T.Eq(210, DaysToTown(20, none), "20 a season, no boss");
            T.Eq(120, DaysToTown(20, six), "20 a season and a boss every other season");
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
            Add("each boss once", Bosses);
            Add("raids held off", Raids);
            Add("the pace to Town", Pace);
        }
    }
}
