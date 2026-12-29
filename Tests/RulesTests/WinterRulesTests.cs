using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers.Tests
{
    /// <summary>The year's days, and what a winter does to a settlement: who falls ill, who dies, which days count.</summary>
    internal static class WinterRulesTests
    {
        private static YearRules.Now At(int season, int day, int world = 100, int len = 10) =>
            new YearRules.Now { Season = season, Day = day, World = world, Lengths = new[] { len, len, len, len } };

        private static readonly WinterRules.Amounts A = WinterRules.Amounts.Of(2, 5, true, 1, 1800);

        // ---------- the year ----------

        private static void Days()
        {
            T.Eq(0, YearRules.DaysUntil(At(3, 4), 3), "it's winter");
            T.Eq(1, YearRules.DaysUntil(At(2, 10), 3), "tomorrow");
            T.Eq(10, YearRules.DaysUntil(At(2, 1), 3), "all of fall");
            T.Eq(30, YearRules.DaysUntil(At(0, 1), 3), "from spring");
            T.Eq(1, YearRules.DaysUntil(At(3, 10), 0), "spring tomorrow");
            T.Eq(1, At(2, 11).Left, "a season that waits for you to sleep");
            T.Eq(97, At(3, 4).Began, "began");
            T.Eq(10, new YearRules.Now { Season = 1, Day = 1 }.Length, "no lengths known");
            T.Eq(20, YearRules.Scaled(20, 10), "as written");
            T.Eq(6, YearRules.Scaled(20, 3), "3 days");
            T.Eq(1, YearRules.Scaled(1, 1), "never to nothing");
            T.Eq(0, YearRules.Scaled(0, 30), "nothing stays nothing");
            T.Eq(-6, YearRules.Scaled(-20, 3), "a loss");
        }

        private static void Back()
        {
            void Near(float want, float got, string what) => T.True(Math.Abs(want - got) < 0.001f, $"{what}: {want} and {got}");
            Near(2.5f, YearRules.DaysIn(At(3, 6), 3, 2.5f, 0.5f), "all winter");
            Near(1.5f, YearRules.DaysIn(At(3, 2), 3, 3f, 0.5f), "came with the last of fall");
            Near(1.5f, YearRules.DaysIn(At(3, 2), 2, 3f, 0.5f), "the rest was fall");
            Near(2f, YearRules.DaysIn(At(0, 2), 3, 3f, 0f), "home on the second of spring");
            Near(0f, YearRules.DaysIn(At(1, 2), 3, 3f, 0f), "summer");
            Near(10f, YearRules.DaysIn(At(0, 1), 3, 40f, 0f), "a whole year has one winter");
            Near(0f, YearRules.DaysIn(At(3, 2), 3, 0f, 0.5f), "no time at all");
        }

        // ---------- hardship ----------

        /// <summary>One day: n looks at each of these, then the next morning.</summary>
        private static WinterRules.Verdict Day(WinterRules.Book k, IEnumerable<long> who, bool hungry, bool cold, WinterRules.Amounts a, bool care = false, int looks = 20, bool winter = true)
        {
            for (int i = 0; i < looks; i++)
            {
                k.Lived++;
                foreach (long id in who) k.See(id, hungry, cold);
            }
            return WinterRules.Turn(k, k.Day + 1, winter, care, a);
        }

        private static WinterRules.Book New()
        {
            var k = new WinterRules.Book();
            WinterRules.Turn(k, 100, true, false, A);
            return k;
        }

        private static void ColdKills()
        {
            WinterRules.Book k = New();
            var one = new long[] { 7 };
            WinterRules.Verdict v = Day(k, one, false, true, A);
            T.True(v.Counted, "counted");
            T.Eq(-1, v.Good, "a bad day");
            T.Eq(0, v.Fell.Count, "one cold day, nobody's ill");
            v = Day(k, one, false, true, A);
            T.Eq(1, v.Fell.Count, "ill on the second");
            T.Eq(3, WinterRules.DaysLeft(2, 1, A), "three days left");
            v = Day(k, one, false, true, A);
            T.Eq(1, v.Worse.Count, "worse");
            T.True(WinterRules.IsGrave(k.Of(7).Points, A), "near death");
            v = Day(k, one, false, true, A);
            T.Eq(1, WinterRules.DaysLeft(k.Of(7).Points, 1, A), "tomorrow");
            T.Eq(0, v.Dies.Count, "not yet");
            v = Day(k, one, false, true, A);
            T.Eq(1, v.Dies.Count, "dead on the fifth");
        }

        private static void BothKillSooner()
        {
            WinterRules.Book k = New();
            var one = new long[] { 7 };
            WinterRules.Verdict v = Day(k, one, true, true, A);
            T.Eq(1, v.Fell.Count, "ill after one");
            v = Day(k, one, true, true, A);
            T.Eq(1, v.Worse.Count, "warned again");
            T.Eq(1, WinterRules.DaysLeft(k.Of(7).Points, 2, A), "tomorrow");
            v = Day(k, one, true, true, A);
            T.Eq(1, v.Dies.Count, "dead on the third");
        }

        private static void Mends()
        {
            WinterRules.Book k = New();
            var one = new long[] { 7 };
            for (int i = 0; i < 4; i++) Day(k, one, false, true, A);
            WinterRules.Verdict v = Day(k, one, false, false, A);
            T.Eq(1, v.Good, "a good day, ill or not");
            T.Eq(3, k.Of(7).Points, "one good day takes one off");
            Day(k, one, false, false, A, true);
            T.Eq(1, k.Of(7).Points, "two with care");
            Day(k, one, false, false, A);
            T.Eq(true, k.Of(7) == null, "well, and forgotten");
            Day(k, one, false, true, A);
            T.Eq(1, k.Of(7).Points, "starts over");
        }

        private static void HalfADay()
        {
            WinterRules.Book k = New();
            for (int i = 0; i < 20; i++) { k.Lived++; k.See(1, i < 10, i < 11); }
            WinterRules.Verdict v = WinterRules.Turn(k, 101, true, false, A);
            T.False(k.Of(1).WasHungry, "hungry half the day isn't most of it");
            T.True(k.Of(1).WasCold, "cold most of it");
            T.Eq(1, v.Suffered, "one suffered");
        }

        private static void OnlyLivedDays()
        {
            WinterRules.Book k = New();
            var one = new long[] { 7 };
            WinterRules.Verdict v = Day(k, one, true, true, A, false, A.LeastLooks - 1);
            T.False(v.Counted, "too short a visit");
            T.Eq(0, v.Good, "no reputation either way");
            T.Eq(true, k.Of(7) == null, "and no hardship");
            // ill, then nobody plays for a week
            for (int i = 0; i < 4; i++) Day(k, one, false, true, A);
            v = WinterRules.Turn(k, k.Day + 7, true, false, A);
            T.False(v.Counted, "days nobody saw");
            T.Eq(4, k.Of(7).Points, "neither worse nor better");
            T.Eq(0, v.Dies.Count, "nobody dies of them");
            // the day you left counts as itself, not seven times
            Day(k, one, false, false, A);
            for (int i = 0; i < 20; i++) { k.Lived++; k.See(7, false, true); }
            int had = k.Of(7).Points;
            WinterRules.Turn(k, k.Day + 7, true, false, A);
            T.Eq(had + 1, k.Of(7).Points, "one day's worth");
            T.Eq(10, A.LeastLooks, "a third of a 30 minute day");
        }

        private static void AwayPeople()
        {
            WinterRules.Book k = New();
            for (int i = 0; i < 4; i++) Day(k, new long[] { 1, 2 }, false, true, A);
            // 1 is off on a trip, 2 stays and freezes on
            WinterRules.Verdict v = Day(k, new long[] { 2 }, false, true, A);
            T.Eq(1, v.People, "only who's home is counted");
            T.Eq(3, k.Of(1).Points, "a day on the road does no harm");
            T.Eq(2L, v.Dies.Single().Id, "2 dies");
        }

        private static void OneADay()
        {
            WinterRules.Book k = New();
            var many = new long[] { 1, 2, 3, 4 };
            WinterRules.Verdict v = null;
            for (int i = 0; i < 5; i++) v = Day(k, many, false, true, A);
            T.Eq(1, v.Dies.Count, "one a day");
            T.Eq(3, v.Worse.Count, "the others hear of it");
            v.Dies[0].Points = 0;
            v = Day(k, many.Where(x => x != v.Dies[0].Id), false, false, A);
            T.Eq(0, v.Dies.Count, "a warm day saves the rest");
            T.True(k.Bodies.All(b => b.Points == 4 || b.Points == 0), "and takes one off");
            // two a day
            WinterRules.Amounts two = WinterRules.Amounts.Of(2, 5, true, 2, 1800);
            k = New();
            for (int i = 0; i < 5; i++) v = Day(k, many, false, true, two);
            T.Eq(2, v.Dies.Count, "two a day");
        }

        private static void NobodyDies()
        {
            foreach (WinterRules.Amounts a in new[] { WinterRules.Amounts.Of(2, 5, false, 1, 1800), WinterRules.Amounts.Of(2, 5, true, 0, 1800) })
            {
                WinterRules.Book k = New();
                for (int i = 0; i < 30; i++) T.Eq(0, Day(k, new long[] { 1 }, true, true, a).Dies.Count, "never with deaths off");
                T.Eq(4, k.Of(1).Points, "very ill at worst");
                T.Eq(0, WinterRules.DaysLeft(4, 2, a), "no days to count");
            }
        }

        private static void AlwaysWarned()
        {
            // whatever the settings: ill, and said so, on a morning before the one they die on
            var r = new Random(5);
            for (int n = 0; n < 3000; n++)
            {
                WinterRules.Amounts a = WinterRules.Amounts.Of(r.Next(-3, 12), r.Next(-3, 20), true, r.Next(1, 4), r.Next(200, 4000));
                var k = new WinterRules.Book();
                WinterRules.Turn(k, 1, true, false, a);
                var warned = new HashSet<long>();
                for (int d = 0; d < 25; d++)
                {
                    int looks = r.Next(0, a.LeastLooks * 3);
                    var state = Enumerable.Range(1, 5).Select(x => (hungry: r.Next(2) == 0, cold: r.Next(2) == 0, here: r.Next(6) > 0)).ToArray();
                    for (int i = 0; i < looks; i++) { k.Lived++; for (int p = 0; p < 5; p++) if (state[p].here) k.See(p + 1, state[p].hungry, state[p].cold); }
                    if (r.Next(4) == 0) k = WinterRules.Book.Read(k.Write()); // saved, and another game takes over
                    WinterRules.Verdict v = WinterRules.Turn(k, k.Day + 1 + (r.Next(5) == 0 ? r.Next(9) : 0), r.Next(8) > 0, r.Next(2) == 0, a);
                    foreach (WinterRules.Body b in v.Dies)
                    {
                        T.True(warned.Remove(b.Id), "nobody dies without a warning before");
                        T.True(b.Gain > 0, "nor on a good day");
                        T.True(looks >= a.LeastLooks, "nor on a day that doesn't count");
                        b.Points = 0;
                    }
                    T.True(v.Dies.Count <= a.DeathsADay, "so many a day");
                    foreach (WinterRules.Body b in v.Fell.Concat(v.Worse)) warned.Add(b.Id);
                }
            }
        }

        private static void Judged()
        {
            WinterRules.Verdict V(int people, int suffered) => new WinterRules.Verdict { Counted = true, People = people, Suffered = suffered };
            T.Eq(1, V(5, 0).Good, "all well");
            T.Eq(0, V(7, 2).Good, "under a third");
            T.Eq(-1, V(6, 2).Good, "a third");
            T.Eq(-1, V(1, 1).Good, "alone");
            T.Eq(0, V(0, 0).Good, "nobody home");
        }

        private static void SpringMends()
        {
            WinterRules.Book k = New();
            for (int i = 0; i < 4; i++) Day(k, new long[] { 1 }, false, true, A);
            k.Winter = false; // spring
            WinterRules.Verdict v = WinterRules.Turn(k, k.Day + 1, false, false, A);
            T.False(v.Counted, "a spring day isn't judged");
            T.Eq(2, k.Of(1).Points, "and mends");
            WinterRules.Turn(k, k.Day + 1, false, false, A);
            T.Eq(0, k.Bodies.Count, "well by the third");
        }

        private static void FirstWinter()
        {
            T.True(WinterRules.Spared(-1, 100, 10), "never seen");
            T.True(WinterRules.Spared(100, 100, 10), "turned on the day it began");
            T.True(WinterRules.Spared(104, 100, 10), "or in the middle of it");
            T.True(WinterRules.Spared(96, 100, 10), "four days' notice");
            T.False(WinterRules.Spared(95, 100, 10), "five is enough");
            T.False(WinterRules.Spared(104, 140, 10), "the next one counts");
            T.False(WinterRules.Spared(99, 100, 3), "a short fall, for testing");
        }

        private static void Wood()
        {
            T.Eq(450, WinterRules.WoodFor(3, 15, 10), "three houses");
            T.Eq(15, WinterRules.ToBurn(15, 0, 40), "burns");
            T.Eq(0, WinterRules.ToBurn(15, 0, 14), "not a part of it");
            T.Eq(5, WinterRules.ToBurn(15, 10, 5), "the rest");
            T.Eq(0, WinterRules.ToBurn(15, 15, 99), "had it");
            WinterRules.Book k = New();
            k.Burnt["1_2_3"] = 15;
            WinterRules.Turn(k, k.Day, true, false, A);
            T.Eq(15, k.Burnt["1_2_3"], "the same day");
            WinterRules.Turn(k, k.Day + 1, true, false, A);
            T.Eq(0, k.Burnt.Count, "a new morning, new wood");
        }

        private static void Text()
        {
            WinterRules.Book k = New();
            k.First = 40; k.Told = 99; k.Burnt["-12_30_440"] = 15; k.Burnt["5_30_-7"] = 3;
            for (int i = 0; i < 12; i++) { k.Lived++; k.See(-5555555555L, true, false); k.See(9, false, i > 3); }
            k.Set(9, 3);
            string t = k.Write();
            T.Eq(t, WinterRules.Book.Read(t).Write(), "there and back");
            T.Eq(12, WinterRules.Book.Read(t).Of(-5555555555L).Hungry, "read");
            foreach (string bad in new[] { null, "", "x", "1;2", "1;a;b;c;d;e;f;g", "2;1;1;1;1;1;;", "1;1;1;1;-5;1;=,a=,b=x;1:2,::::::::,9:1:1:1:1:1:1:1" }) WinterRules.Book.Read(bad).Write();
            T.Eq(0, WinterRules.Book.Read("1;1;1;1;-5;1;;").Lived, "never under 0");
        }

        public static void Register(List<KeyValuePair<string, Action>> to)
        {
            void Add(string name, Action a) => to.Add(new KeyValuePair<string, Action>(name, a));
            Add("year: days until a season", Days);
            Add("year: which season the days away were in", Back);
            Add("winter: five cold days kill", ColdKills);
            Add("winter: hunger and cold kill in three", BothKillSooner);
            Add("winter: good days mend", Mends);
            Add("winter: most of the day decides", HalfADay);
            Add("winter: only days somebody lived there", OnlyLivedDays);
            Add("winter: a day on the road does no harm", AwayPeople);
            Add("winter: one death a day", OneADay);
            Add("winter: deaths off", NobodyDies);
            Add("winter: always warned first", AlwaysWarned);
            Add("winter: good and bad days", Judged);
            Add("winter: spring mends", SpringMends);
            Add("winter: the first one is spared", FirstWinter);
            Add("winter: firewood", Wood);
            Add("winter: kept as text", Text);
        }
    }
}
