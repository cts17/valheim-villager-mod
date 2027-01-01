using System;
using System.Collections.Generic;

namespace Villagers.Tests
{
    /// <summary>A settlement's renown: the marks, buildings, ordinary days, the season's limit, worlds from before, bosses and raids.</summary>
    internal static class RenownRulesTests
    {
        private const string Default = "100,200,300,400,500,600";
        private static readonly int[] M = RenownRules.Marks(Default);

        private static void ReadsMarks()
        {
            string Read(string t) => string.Join(",", RenownRules.Marks(t));
            T.Eq("0,100,200,300,400,500,600", Read(Default), "the default");
            T.Eq("0,100,200,300,400,500,600", Read(""), "nothing set");
            T.Eq("0,100,200,300,400,500,600", Read(null), "null");
            T.Eq("0,10,200,300,400,500,600", Read(" 10 , x"), "one set, one unreadable, the rest missing");
            T.Eq("0,0,0,0,0,0,0", Read("0,0,0,0,0,0"), "none needed");
            T.Eq("0,150,150,300,400,500,600", Read("150,30"), "never lower than the tier before");
            T.Eq("0,0,200,300,400,500,600", Read("-5"), "never under 0");
        }

        private static void StartsAtItsTier()
        {
            for (int t = 0; t < RenownRules.Tiers; t++)
            {
                RenownRules.Kept k = RenownRules.Settle(RenownRules.Kept.None, t, M, 0);
                T.Eq(M[t], k.Points, "tier " + t + " starts at its mark");
                T.Eq(0, RenownRules.NewcomersWant(k, t, M), "newcomers come at tier " + t);
                T.Eq(0, k.Earned, "nothing of the season's limit used");
            }
        }

        private static void SettlesOnce()
        {
            RenownRules.Kept k = RenownRules.Settle(RenownRules.Kept.None, 2, M, 0);
            RenownRules.Lose(ref k, 10);
            k = RenownRules.Settle(k, 2, M, 0);
            T.Eq(190, k.Points, "what was lost stays lost");
            k = RenownRules.Settle(k, 3, M, 0);
            T.Eq(300, k.Points, "raised while it was off: what that tier needs");
            RenownRules.Give(ref k, 150);
            k = RenownRules.Settle(k, 4, M, 0);
            T.Eq(450, k.Points, "never lowered");
        }

        private static void Bosses()
        {
            RenownRules.Kept k = RenownRules.Settle(RenownRules.Kept.None, 0, M, 360);
            T.Eq(360, k.Points, "a new stone where all six are beaten: in full");
            T.Eq(10, RenownRules.Build(ref k, 10), "its first House comes on top");
            k = RenownRules.Settle(k, 0, M, 360);
            T.Eq(370, k.Points, "counted once");
            k = RenownRules.Settle(RenownRules.Kept.None, 0, M, 0);
            RenownRules.Build(ref k, 20);
            k = RenownRules.Settle(k, 0, M, 60);
            T.Eq(80, k.Points, "one falls: 60 more");
            k = RenownRules.Settle(k, 0, M, 180);
            T.Eq(200, k.Points, "two while it was away or off");
            k = RenownRules.Settle(k, 0, M, 0);
            T.Eq(200, k.Points, "the world forgets them: nothing lost");
            k = RenownRules.Settle(k, 0, M, 180);
            T.Eq(200, k.Points, "nor given again");
        }

        private static void SeasonLimit()
        {
            RenownRules.Kept k = RenownRules.Settle(RenownRules.Kept.None, 0, M, 0);
            int got = 0;
            for (int i = 0; i < 30; i++) got += RenownRules.Earn(ref k, 3, 4, 50, 10);
            T.Eq(10, got, "10 in 50 days, the last one in part");
            T.Eq(10, k.Points, "and that's what it has");
            T.Eq(0, RenownRules.Earn(ref k, 2, 50, 50, 10), "day 50 is still the first stretch");
            T.Eq(2, RenownRules.Earn(ref k, 2, 51, 50, 10), "day 51 is the next");
            T.Eq(2, RenownRules.EarnedNow(k, 100, 50), "counted from 0 again");
            T.Eq(0, RenownRules.EarnedNow(k, 101, 50), "and in the one after");
            T.Eq(30, RenownRules.Give(ref k, 30), "anything else is outside the limit");
            T.Eq(2, RenownRules.EarnedNow(k, 60, 50), "and doesn't use any of it");
            T.Eq(int.MaxValue, RenownRules.SeasonMax(0), "0 is no limit");
            T.Eq(50, RenownRules.DaysLeft(1, 50), "all of it on the first day");
            T.Eq(1, RenownRules.DaysLeft(50, 50), "the last day");
            T.Eq(50, RenownRules.DaysLeft(51, 50), "the next one's first");
            T.Eq(50, RenownRules.DaysLeft(0, 50), "before the first morning");
            T.Eq(0, RenownRules.SeasonOf(0, 50), "day 0");
        }

        private static void NoLimit()
        {
            RenownRules.Kept k = RenownRules.Settle(RenownRules.Kept.None, 0, M, 0);
            for (int i = 0; i < 100; i++) RenownRules.Earn(ref k, 2, 1, 10, 0);
            T.Eq(200, k.Points, "no limit set");
            RenownRules.Give(ref k, int.MaxValue);
            RenownRules.Give(ref k, int.MaxValue);
            T.Eq(RenownRules.Most, k.Points, "stops at the most there is");
            T.Eq(0, RenownRules.Earn(ref k, -5, 1, 10, 0), "a negative amount set for a gain gives nothing");
        }

        private static void Sinks()
        {
            RenownRules.Kept k = RenownRules.Settle(RenownRules.Kept.None, 1, M, 0);
            T.Eq(5, RenownRules.Lose(ref k, 5), "100 to 95");
            T.Eq(100, RenownRules.NewcomersWant(k, 1, M), "an Outpost under 100 gets no newcomers");
            T.Eq(95, RenownRules.Lose(ref k, 250), "only what there is");
            T.Eq(0, k.Points, "never under 0");
            RenownRules.Give(ref k, 100);
            T.Eq(0, RenownRules.NewcomersWant(k, 1, M), "back at 100 they come again");
            RenownRules.Give(ref k, 30);
            RenownRules.Lose(ref k, 10);
            T.Eq(0, RenownRules.NewcomersWant(k, 1, M), "120 is still plenty for an Outpost");
        }

        private static void RaisedByPrestige()
        {
            // a Camp taken to Hamlet by a companion's prestige, with 8 earned: it never had the 300
            RenownRules.Kept k = RenownRules.Settle(RenownRules.Kept.None, 0, M, 0);
            RenownRules.Earn(ref k, 8, 1, 10, 40);
            k.Tier = 3; // noted as it's raised
            k = RenownRules.Settle(k, 3, M, 0);
            T.Eq(8, k.Points, "no renown as a present");
            T.Eq(0, RenownRules.NewcomersWant(k, 3, M), "newcomers aren't put off");
            RenownRules.Lose(ref k, 5);
            T.Eq(8, RenownRules.NewcomersWant(k, 3, M), "only once it's lost some, until it's back");
        }

        private static void Raids()
        {
            long from = 0, to = 0, now = 1000;
            int held = 0;
            void Look(bool on, int after) { now += after; if (RenownRules.RaidLook(ref from, ref to, on, now)) held++; }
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

        private static void Parts()
        {
            RenownRules.Kept k = RenownRules.Settle(RenownRules.Kept.None, 0, M, 0);
            T.Eq(185, RenownRules.Add(ref k, 185), "a day of 1.85");
            T.Eq(1, k.Points, "1 to see");
            T.Eq(85, k.Part, "and the start of the next");
            RenownRules.Add(ref k, 185);
            T.Eq(3, k.Points, "two of them: 3.7");
            RenownRules.Earn(ref k, 2, 1, 10, 40);
            T.Eq(70, k.Part, "a quest leaves the part as it was");
        }

        private static RenownRules.Life Life(int people, int fed, int housed, int paid, float happy) =>
            new RenownRules.Life { People = people, Fed = fed, Housed = housed, Paid = paid, Happy = happy };

        private static void ADay()
        {
            int Worth(RenownRules.Life l) => RenownRules.DayWorth(l, 0.35);
            T.Eq(35, Worth(Life(10, 10, 10, 10, 80f)), "all well: 0.35");
            T.Eq(35, Worth(Life(10, 9, 9, 9, 70f)), "most of them will do");
            T.Eq(31, Worth(Life(10, 0, 10, 10, 80f)), "nobody fed: less");
            T.Eq(21, Worth(Life(10, 5, 5, 5, 57.5f)), "half of it all");
            T.Eq(0, Worth(Life(10, 0, 0, 0, 0f)), "never under 0");
            T.Eq(0, Worth(Life(0, 0, 0, 0, 100f)), "nobody lives there");
            T.Eq(Worth(Life(3, 2, 3, 3, 40f)), Worth(Life(21, 14, 21, 21, 40f)), "by share, not by number");
            T.Eq(0, RenownRules.DayWorth(Life(3, 3, 3, 3, 80f), -1), "a negative amount set gives nothing");
            T.Eq("0.35", RenownRules.Say(35), "as shown");
            T.Eq("0.3", RenownRules.Say(30), "no zero at the end");
        }

        private static void DaysPass()
        {
            RenownRules.DayBook b = RenownRules.DayBook.None;
            T.Eq(0, RenownRules.LookAtDay(ref b, 7, 200, 3), "the first look");
            for (int i = 0; i < 9; i++) T.Eq(0, RenownRules.LookAtDay(ref b, 7, i < 4 ? 200 : 100, 3), "nothing while the day lasts");
            T.Eq(150, RenownRules.LookAtDay(ref b, 8, 300, 3), "the average of the day that's over");
            T.Eq(150, b.Last, "kept");
            T.Eq(150, RenownRules.LookAtDay(ref b, 9, -1, 3), "only one look: it goes by the day before");
            T.Eq(450, RenownRules.LookAtDay(ref b, 20, -1, 3), "11 days nobody saw: 3 of them");
            for (int i = 0; i < 4; i++) RenownRules.LookAtDay(ref b, 20, 200, 3);
            T.Eq(600, RenownRules.LookAtDay(ref b, 23, -1, 3), "the day itself, and the two after it");
            T.Eq(0, RenownRules.LookAtDay(ref b, 24, -1, 0), "days away switched off");
            T.Eq(0, RenownRules.LookAtDay(ref b, 5, -1, 3), "the clock set back: nothing");
            T.Eq(200, RenownRules.LookAtDay(ref b, 6, -1, 3), "and on from there");
        }

        private static void Buildings()
        {
            T.Eq(1, RenownRules.HousesAt(0, 6), "one House in a Camp");
            T.Eq(4, RenownRules.HousesAt(3, 6), "four in a Hamlet");
            T.Eq(6, RenownRules.HousesAt(6, 6), "six in a Town");
            T.Eq(2, RenownRules.Counted(1, 5, 0, 6), "a Camp's Storehouse, and one of its five Houses");
            T.Eq(17, RenownRules.Counted(11, 9, 6, 6), "17 at most, however many Houses");
            T.Eq(3, RenownRules.JobsCounted(5, 3), "three people with five jobs");
            T.Eq(255, RenownRules.TownWorth(17, 17, 10, 5), "a full Town");
            T.Eq(0, RenownRules.TownWorth(3, 3, -3, -1), "a negative amount set gives nothing");
            const int tavern = 1, smith = 2, apothecary = 8;
            string Use(int[] buildings, params int[] workers)
            {
                var use = RenownRules.InUse(buildings, workers);
                int At(int kind) => use.TryGetValue(kind, out int n) ? n : 0;
                return $"{At(tavern)},{At(smith)},{At(apothecary)}";
            }
            int cook = 1 << tavern, brewer = 1 << tavern | 1 << apothecary, miner = 1 << smith;
            T.Eq("1,0,0", Use(new[] { tavern, tavern, tavern }, cook), "one cook, three Taverns");
            T.Eq("2,0,0", Use(new[] { tavern, tavern }, cook, cook, cook, cook, cook), "five cooks, two Taverns");
            T.Eq("1,0,0", Use(new[] { tavern, apothecary }, brewer), "one brewer doesn't keep two buildings going");
            T.Eq("1,0,1", Use(new[] { tavern, apothecary }, brewer, cook), "with a cook the brewer counts for the other");
            T.Eq("1,0,1", Use(new[] { tavern, tavern, apothecary }, brewer, brewer), "one of each kind before a second Tavern");
            T.Eq("0,1,0", Use(new[] { smith }, 0, miner), "somebody with no building of their own changes nothing");
            T.Eq("0,0,0", Use(new[] { tavern, smith }), "nobody at all");

            RenownRules.Kept k = RenownRules.Settle(RenownRules.Kept.None, 0, M, 0);
            T.Eq(0, RenownRules.Build(ref k, 0), "a bare camp");
            T.Eq(15, RenownRules.Build(ref k, 15), "a House and a job");
            T.Eq(0, RenownRules.Build(ref k, 15), "once");
            T.Eq(0, RenownRules.Build(ref k, 5), "torn down: nothing lost");
            T.Eq(0, RenownRules.Build(ref k, 15), "built again, or as another kind: nothing");
            T.Eq(10, RenownRules.Build(ref k, 25), "one more than it ever had");
            T.Eq(0, RenownRules.EarnedNow(k, 1, 50), "outside the limit for deeds");
        }

        private static void BuildingsFromBefore()
        {
            RenownRules.Kept k = RenownRules.Settle(RenownRules.Kept.None, 3, M, 180);
            T.Eq(300, k.Points, "a Hamlet with three bosses beaten: what its tier needs");
            T.Eq(0, RenownRules.Build(ref k, 100), "180 and 100 is less than that");
            T.Eq(10, RenownRules.Build(ref k, 110), "the next one adds");
            k = RenownRules.Settle(RenownRules.Kept.None, 3, M, 180);
            RenownRules.Build(ref k, 170);
            T.Eq(350, k.Points, "one with more: what bosses and town are worth");
            k = RenownRules.Settle(k, 4, M, 240);
            T.Eq(410, k.Points, "off, raised by the next boss, and on again");
            RenownRules.Build(ref k, 200);
            T.Eq(440, k.Points, "counted afresh, not twice");
        }

        private static void Villagers()
        {
            T.Eq("0,3,5,7,9,11,13", string.Join(",", Array.ConvertAll(new[] { 0, 1, 2, 3, 4, 5, 6 }, RenownRules.WorkersFor)), "the villagers each tier asks for");
            T.Eq(13, RenownRules.WorkersFor(9), "no tier past Town");
            int[] places = { 3, 6, 9, 12, 16, 20, 25 };
            for (int t = 0; t < 6; t++) T.True(RenownRules.WorkersFor(t + 1) <= places[t], "a tier has work for as many as the next one asks, tier " + t);
        }

        /// <summary>
        /// The day of the world each tier is reached, by the rules themselves. A boss falls every so many days (0: never), up to
        /// six. Every 50 days brings two buildings and a new job, or one and two, as far as the tier opens them; at once: all
        /// the tier opens, each day a boss falls. Every day is a good one.
        /// </summary>
        private static string Pace(int bossEvery, bool atOnce = false, int beaten = 0, int deedsADay = 0)
        {
            int[] kindsAt = { 1, 6, 10, 11, 11, 11, 11 }, jobsAt = { 4, 10, 14, 16, 16, 16, 16 }, places = { 3, 6, 9, 12, 16, 20, 25 };
            int bosses = beaten, kinds = 0, houses = 0, jobs = 0, wantBuild = 0, wantJob = 0, tier = 0;
            RenownRules.Kept k = RenownRules.Settle(RenownRules.Kept.None, 0, M, bosses * 60);
            RenownRules.Build(ref k, 0);
            var at = new List<int>();
            for (int day = 1; day < 3000 && tier < 6; day++)
            {
                RenownRules.Add(ref k, RenownRules.DayWorth(Life(1, 1, 1, 1, 100f), 0.35));
                if (deedsADay > 0) RenownRules.Earn(ref k, deedsADay, day, 50, 10);
                bool falls = bossEvery > 0 && day % bossEvery == 0;
                if (falls && bosses < 6) bosses++;
                int i = Array.IndexOf(new[] { 12, 25, 37 }, (day - 1) % 50 + 1);
                if (!atOnce && i >= 0) { if (((day - 1) / 50 % 2 == 0) == (i != 1)) wantBuild++; else wantJob++; }
                while (true)
                {
                    if (atOnce && falls) { kinds = kindsAt[tier]; houses = 6; jobs = Math.Min(jobsAt[tier], places[tier]); }
                    while (wantBuild > 0)
                    {
                        bool house = houses < RenownRules.HousesAt(tier, 6), kind = kinds < kindsAt[tier];
                        if (house && (houses <= kinds / 2 || !kind)) houses++;
                        else if (kind) kinds++;
                        else break;
                        wantBuild--;
                    }
                    while (wantJob > 0 && jobs < Math.Min(jobsAt[tier], places[tier])) { jobs++; wantJob--; }
                    k = RenownRules.Settle(k, tier, M, bosses * 60);
                    RenownRules.Build(ref k, RenownRules.TownWorth(RenownRules.Counted(kinds, houses, tier, 6), jobs, 10, 5));
                    if (tier >= 6 || k.Points < M[tier + 1]) break;
                    at.Add(day);
                    k.Tier = ++tier;
                }
                wantBuild = Math.Min(1, wantBuild);
                wantJob = Math.Min(1, wantJob);
            }
            return string.Join(",", at);
        }

        private static void PaceOfTiers()
        {
            T.Eq("50,100,150,200,250,300", Pace(50), "a boss every 50 days, one or two buildings and jobs with each");
            T.Eq("10,10,15,20,25,30", Pace(5, true), "a boss every 5 days, everything built at once");
            T.Eq("1,1,1,43,175,300", Pace(0, false, 6), "a new settlement where every boss is beaten");
            string none = Pace(0);
            T.Eq("186,312,437,572,743,1000", none, "no boss at all");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            void Add(string name, Action run) => to.Add(new KeyValuePair<string, Action>("renown: " + name, run));
            Add("reads the marks", ReadsMarks);
            Add("a settlement from before starts at its tier's mark", StartsAtItsTier);
            Add("raised while it was off", SettlesOnce);
            Add("the season's limit", SeasonLimit);
            Add("no limit", NoLimit);
            Add("sinking, and newcomers", Sinks);
            Add("raised by prestige", RaisedByPrestige);
            Add("raids held off", Raids);
            Add("parts of a point", Parts);
            Add("what a day is worth", ADay);
            Add("days pass, seen and unseen", DaysPass);
            Add("bosses", Bosses);
            Add("new buildings and jobs", Buildings);
            Add("buildings that stood before", BuildingsFromBefore);
            Add("the villagers a tier needs", Villagers);
            Add("how long each tier takes", PaceOfTiers);
        }
    }
}
