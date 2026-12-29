using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers.Tests
{
    /// <summary>Families: courting, weddings, marriage, children and the book they're kept in.</summary>
    internal static class FamilyRulesTests
    {
        /// <summary>A settlement of made-up villagers, for running days of family life.</summary>
        private sealed class Town
        {
            public readonly FamilyBook Book = new FamilyBook();
            public readonly FamilyWorld W = new FamilyWorld { Day = 1 };
            public readonly FamilySettings S = new FamilySettings();
            public readonly Random Rng;
            public readonly HomeFact Home = new HomeFact { Lived = true, FreeBeds = 5, Places = 20 };
            public readonly List<string> Said = new List<string>();
            public bool Feed = true, Steady = true; // Steady: what they feel doesn't move their bonds
            private long m_id = 9000;

            public Town(int seed = 1)
            {
                Rng = new Random(seed);
                W.Homes["0,0"] = Home;
                W.NewId = () => ++m_id;
                W.NewName = (male, home) => (male ? "Boy" : "Girl") + (m_id + 1);
                W.Opposite = (a, b) => a / 2 == b / 2; // 0-1, 2-3 and so on cancel out
            }

            public FamilyFact Add(long id, bool male, string name = null, string home = "0,0")
            {
                var f = new FamilyFact { Id = id, Name = name ?? (male ? "M" : "F") + id, Male = male, Home = home, Owner = 1, Settled = true, House = 7, Traits = new[] { 0, 2, 4 }, Trade = 3, Level = 10,
                    Hair = "Hair" + id, Beard = male ? "Beard" + id : "", Skin = "0.5,0.5,0.5", HairColor = "1,1,1" };
                W.People[id] = f;
                return f;
            }

            public FamilyFact Player(long id, bool male)
            {
                FamilyFact f = Add(id, male, "Player" + id);
                f.Player = true; f.Home = ""; f.Settled = false; f.House = 0;
                return f;
            }

            public void Bond(long a, long b, float x) { W.People[a].Bonds[b] = x; W.People[b].Bonds[a] = x; }

            public FamilyNews Take(FamilyNews n)
            {
                foreach (FamilyNews.Note x in n.Notes) Said.Add(x.Text);
                if (!Steady)
                    foreach (FamilyNews.Bond b in n.Bonds)
                        if (W.Find(b.A) != null && W.Find(b.B) != null) Bond(b.A, b.B, Math.Max(-100f, Math.Min(100f, W.People[b.A].Bond(b.B) + b.Change)));
                return n;
            }

            public FamilyNews Look() { var n = new FamilyNews(); FamilyLife.Watch(Book, W, S, n); return Take(n); }

            public FamilyNews Day(int days = 1)
            {
                FamilyNews n = null;
                for (int i = 0; i < days; i++)
                {
                    W.Day++;
                    Home.Fed.Clear();
                    if (Feed) foreach (FamilyPerson p in Book.People.Values) if (p.UnderAge) Home.Fed.Add(p.Id);
                    Look();
                    n = new FamilyNews();
                    FamilyLife.Day(Book, W, S, Rng, n);
                    Take(n);
                }
                return n;
            }

            /// <summary>Two who love each other whichever way the days fall, already married.</summary>
            public FamilyCouple Marry(long a, long b)
            {
                var n = new FamilyNews();
                FamilyCouple c = FamilyLife.Court(Book, W.People[a], W.People[b], W.Day, S, n);
                FamilyLife.Wed(Book, c, W.Day, S, n, false);
                Take(n);
                return c;
            }

            public bool Heard(string part) => Said.Any(x => x.Contains(part));
        }

        /// <summary>Two ids who are fond of each other, or not, as asked, on day 1.</summary>
        private static void Pair(bool ab, bool ba, out long a, out long b)
        {
            for (a = 100; a < 200; a++)
                for (b = 200; b < 300; b++)
                    if (FamilyRules.Fond(a, b, 0, 0, 2) == ab && FamilyRules.Fond(b, a, 0, 0, 2) == ba) return;
            throw new Fail("no such pair");
        }

        // ---------- courting ----------

        private static void FromFriendsToMarried()
        {
            Pair(true, true, out long a, out long b);
            var t = new Town();
            t.S.CourtChance = 100;
            t.Add(a, true, "Leif"); t.Add(b, false, "Liv");
            t.Bond(a, b, 59);
            t.Day();
            T.Eq(0, t.Book.Couples.Count, "not fond enough yet");
            t.Bond(a, b, 70);
            t.Day();
            FamilyCouple c = t.Book.CoupleOf(a);
            T.Eq(FamilyCouple.Step.Courting, c.Stage, "courting");
            T.True(t.Heard("Leif and Liv are courting"), "told");
            t.Day(5);
            T.Eq(FamilyCouple.Step.Courting, c.Stage, "still courting on the fifth day");
            t.Day();
            T.Eq(FamilyCouple.Step.Asking, c.Stage, "asks after six");
            t.Day(20);
            T.Eq(FamilyCouple.Step.Asking, c.Stage, "waits for a blessing as long as it takes");

            var n = new FamilyNews();
            T.True(FamilyLife.Bless(t.Book, b, false, t.W.Day, t.S, n), "not yet");
            T.False(FamilyLife.Bless(t.Book, b, true, t.W.Day, t.S, n), "nothing to answer until they ask again");
            t.Day(5);
            T.True(t.Heard("ask again"), "they ask again");
            T.True(FamilyLife.Bless(t.Book, a, true, t.W.Day, t.S, n), "blessed");
            T.True(FamilyLife.WeddingDue(c, t.W.Day), "the wedding is this evening");
            FamilyLife.Wed(t.Book, c, t.W.Day, t.S, n, false);
            T.Eq(b, t.Book.SpouseOf(a), "married");
            T.Eq(a, t.Book.SpouseOf(b), "both ways");
        }

        private static void WithoutBlessing()
        {
            Pair(true, true, out long a, out long b);
            var t = new Town();
            t.S.CourtChance = 100; t.S.Blessing = false;
            t.Add(a, true); t.Add(b, false); t.Bond(a, b, 80);
            t.Day(7);
            T.Eq(FamilyCouple.Step.Betrothed, t.Book.CoupleOf(a).Stage, "they marry of their own accord");
        }

        private static void TurnedDown()
        {
            Pair(true, false, out long a, out long b);
            var t = new Town();
            t.S.CourtChance = 100;
            t.Add(a, true, "Leif"); t.Add(b, false, "Liv"); t.Bond(a, b, 80);
            FamilyNews n = t.Day();
            T.Eq(0, t.Book.Couples.Count, "no couple");
            T.True(t.Heard("Leif asked to court Liv, who wants to stay friends"), "said kindly");
            T.True(n.Feelings.Any(f => f.Who == a && f.Value < 0f), "it hurts the one who asked");
            T.False(n.Feelings.Any(f => f.Who == b), "and not the other");
            int said = t.Said.Count;
            t.Day(9);
            T.Eq(said, t.Said.Count, "doesn't ask again for ten days");
        }

        private static void TwoSuitors()
        {
            // two men fond of a woman who is fond of the first
            for (long a = 100; a < 160; a++)
                for (long x = 160; x < 200; x++)
                {
                    const long b = 300;
                    if (!FamilyRules.Fond(a, b, 0, 0, 2) || !FamilyRules.Fond(b, a, 0, 0, 2) || !FamilyRules.Fond(x, b, 0, 0, 2)) continue;
                    var t = new Town();
                    t.S.CourtChance = 100;
                    t.Add(a, true); t.Add(x, true); t.Add(b, false); t.Bond(a, b, 90); t.Bond(x, b, 70);
                    FamilyNews n = t.Day();
                    T.Eq(b, t.Book.CoupleOf(a).Other(a), "the closer one");
                    T.True(n.Feelings.Any(f => f.Who == x && f.Value < 0f), "the other takes it hard");
                    T.True(n.Bonds.Any(m => m.A == x && m.B == a && m.Change < 0f), "and holds it against the one who was chosen");
                    return;
                }
            throw new Fail("no such three");
        }

        private static void WhoMayNot()
        {
            Pair(true, true, out long a, out long b);
            void Never(string what, Action<Town> change)
            {
                var t = new Town();
                t.S.CourtChance = 100;
                t.Add(a, true); t.Add(b, false); t.Bond(a, b, 100);
                change(t);
                t.Day(3);
                T.Eq(0, t.Book.Couples.Count, what);
            }
            Never("two men, unless the setting allows it", t => t.W.People[b].Male = true);
            Never("one is travelling", t => t.W.People[b].Settled = false);
            Never("another settlement", t => { t.W.People[b].Home = "9,9"; t.W.Homes["9,9"] = new HomeFact { Lived = true }; });
            Never("nobody runs the settlement", t => t.Home.Lived = false);
            Never("brother and sister", t =>
            {
                t.Look();
                t.Book.People[1] = new FamilyPerson { Id = 1, Name = "Mum" };
                foreach (FamilyFact f in t.W.People.Values) FamilyLife.Note(t.Book, f, 1).Mother = 1;
            });
            var any = new Town();
            any.S.CourtChance = 100; any.S.AnyPair = true;
            any.Add(a, true); any.Add(b, true); any.Bond(a, b, 100);
            any.Day();
            T.Eq(1, any.Book.Couples.Count, "the setting allows it");
        }

        private static void Kin()
        {
            var book = new FamilyBook();
            void P(long id, long mum = 0, long dad = 0) => book.People[id] = new FamilyPerson { Id = id, Mother = mum, Father = dad };
            P(1); P(2); P(3, 1, 2); P(4, 1, 2); P(5); P(6, 3, 5); P(7, 4, 9); P(8); P(10, 7, 8); P(11, 6, 8);
            T.True(book.Kin(1, 3), "parent and child");
            T.True(book.Kin(3, 4), "siblings");
            T.True(book.Kin(1, 6), "grandparent");
            T.True(book.Kin(3, 7), "aunt and nephew");
            T.True(book.Kin(6, 7), "cousins");
            T.False(book.Kin(1, 2), "a couple");
            T.False(book.Kin(3, 5), "married in");
            T.True(book.Kin(10, 11), "half siblings");
            T.False(book.Kin(20, 21), "strangers");
        }

        // ---------- a player ----------

        private static void PlayerCourts()
        {
            var t = new Town();
            FamilyFact v = t.Add(100, false, "Liv"), me = t.Player(5, true), friend = t.Player(6, true);
            v.Mood = 70f;
            var n = new FamilyNews();
            int day = t.W.Day;
            T.Eq("", FamilyLife.StartCourting(t.Book, v, me, day, t.S, n), "begins");
            T.True(FamilyLife.StartCourting(t.Book, v, friend, day, t.S, n).StartsWith("Their heart is with"), "one at a time");
            T.Eq("Wants to know you better", FamilyLife.Propose(t.Book, 100, 5, true, 70f, day, t.S, n), "too soon");
            T.True(FamilyLife.Kind(t.Book, 100, 5, FamilyLife.Kindness.Gift, day, 1f, t.S, n), "a gift");
            T.False(FamilyLife.Kind(t.Book, 100, 5, FamilyLife.Kindness.Gift, day, 1f, t.S, n), "one a day");
            T.True(FamilyLife.Kind(t.Book, 100, 5, FamilyLife.Kindness.Errand, day, 1f, t.S, n), "an errand");
            T.True(FamilyLife.Kind(t.Book, 100, 5, FamilyLife.Kindness.Errand, day, 1f, t.S, n), "every errand counts");
            T.False(FamilyLife.Kind(t.Book, 100, 6, FamilyLife.Kindness.Gift, day, 1f, t.S, n), "not from someone who isn't courting");
            T.Eq(52, t.Book.CoupleOf(100).Points, "12 + 20 + 20");
            for (int i = 0; i < 2; i++)
            {
                day++;
                FamilyLife.Kind(t.Book, 100, 5, FamilyLife.Kindness.Gift, day, 1f, t.S, n);
                FamilyLife.Kind(t.Book, 100, 5, FamilyLife.Kindness.Talk, day, 1f, t.S, n);
            }
            T.Eq("Says it's too soon", FamilyLife.Propose(t.Book, 100, 5, true, 70f, day, t.S, n), "five days at least");
            day += 3;
            T.Eq("Too unhappy here to think of it", FamilyLife.Propose(t.Book, 100, 5, true, 20f, day, t.S, n), "unhappy");
            T.Eq("", FamilyLife.Propose(t.Book, 100, 5, true, 70f, day, t.S, n), "yes");
            T.Eq(FamilyCouple.Step.Betrothed, t.Book.CoupleOf(5).Stage, "no blessing needed for your own");
            for (int i = 0; i < 9; i++) T.False(FamilyLife.WeddingMissed(t.Book, t.Book.CoupleOf(5), ++day, t.S, n), "yours waits for you, always");
        }

        private static void SomeoneElsesVillager()
        {
            var t = new Town();
            FamilyFact v = t.Add(100, false, "Liv"), me = t.Player(5, true);
            var n = new FamilyNews();
            FamilyLife.StartCourting(t.Book, v, me, 1, t.S, n);
            t.Book.CoupleOf(5).Points = 100;
            T.Eq("", FamilyLife.Propose(t.Book, 100, 5, false, -1f, 9, t.S, n), "Liv says yes");
            T.Eq(FamilyCouple.Step.Asking, t.Book.CoupleOf(5).Stage, "but the one Liv works for is asked");
        }

        private static void NeverAChild()
        {
            var t = new Town();
            FamilyFact v = t.Add(100, false), me = t.Player(5, true);
            foreach (FamilyPerson.Life state in new[] { FamilyPerson.Life.Child, FamilyPerson.Life.Grown })
            {
                t.Book.People[100] = new FamilyPerson { Id = 100, State = state };
                T.Eq("Still a child", FamilyLife.StartCourting(t.Book, v, me, 1, t.S, new FamilyNews()), state.ToString());
            }
            t.Book.People[100].State = FamilyPerson.Life.Child;
            Pair(true, true, out long a, out long b);
            var u = new Town();
            u.S.CourtChance = 100;
            u.Add(a, true); u.Add(b, false); u.Bond(a, b, 100);
            u.Book.People[b] = new FamilyPerson { Id = b, State = FamilyPerson.Life.Child, Home = "0,0" };
            u.Day(3);
            T.Eq(0, u.Book.Couples.Count, "nor by a villager");
        }

        private static void CallsItOff()
        {
            var t = new Town();
            FamilyFact v = t.Add(100, false, "Liv"), me = t.Player(5, true);
            var n = new FamilyNews();
            FamilyLife.StartCourting(t.Book, v, me, 1, t.S, n);
            T.True(FamilyLife.CallOff(t.Book, 100, 5, 1, t.S, n), "off");
            T.Eq(0, t.Book.Couples.Count, "nothing left of a courtship");
            T.Eq("They need some time first", FamilyLife.StartCourting(t.Book, v, me, 5, t.S, n), "not again at once");
            t.Marry(100, 5);
            T.True(FamilyLife.CallOff(t.Book, 100, 5, 20, t.S, n), "a marriage too");
            T.Eq(0L, t.Book.SpouseOf(5), "free again");
        }

        // ---------- marriage ----------

        private static void QuietWedding()
        {
            var t = new Town();
            t.Add(100, true, "Leif"); t.Add(200, false, "Liv");
            var n = new FamilyNews();
            FamilyCouple c = FamilyLife.Court(t.Book, t.W.People[100], t.W.People[200], 1, t.S, n);
            c.Stage = FamilyCouple.Step.Betrothed;
            T.False(FamilyLife.WeddingMissed(t.Book, c, 1, t.S, n), "one evening");
            T.False(FamilyLife.WeddingDue(c, 1), "tomorrow");
            T.False(FamilyLife.WeddingMissed(t.Book, c, 2, t.S, n), "two");
            T.True(FamilyLife.WeddingMissed(t.Book, c, 3, t.S, n), "three: quietly");
            T.Eq(FamilyCouple.Step.Married, c.Stage, "married all the same");
        }

        private static void QuarrelsAndPartings()
        {
            var t = new Town { Steady = false };
            t.S.QuarrelChance = 0; t.S.Children = false;
            t.Add(100, true, "Leif"); t.Add(200, false, "Liv"); t.Bond(100, 200, 80);
            FamilyCouple c = t.Marry(100, 200);
            t.Day(30);
            T.Eq(100f, t.W.People[100].Bond(200), "good days bring them closer");
            FamilyLife.Quarrel(t.Book, c, t.W.Day, t.S, t.Take(new FamilyNews()));
            T.True(c.Quarrel >= 0, "quarrelled");
            t.Day(12);
            T.True(c.Quarrel < 0, "made up in the end");
            T.Eq(FamilyCouple.Step.Married, c.Stage, "and still married");

            t.Steady = true;
            t.Bond(100, 200, -5);
            t.Day();
            T.True(t.Heard("are unhappy together"), "you're warned");
            T.True(FamilyLife.Counsel(t.Book, c, t.W.Day, new FamilyNews()), "you can talk with them");
            T.False(FamilyLife.Counsel(t.Book, c, t.W.Day, new FamilyNews()), "once a day");
            t.Day(3);
            T.Eq(FamilyCouple.Step.Married, c.Stage, "four bad days");
            t.Day();
            T.Eq(FamilyCouple.Step.Parted, c.Stage, "parted on the fifth");
            T.Eq(0L, t.Book.SpouseOf(100), "free");
            T.True(t.Book.Refused(100, 200, t.W.Day), "not the same two again soon");
        }

        // ---------- trips ----------

        private static FamilyCouple Two(Town t, bool wed)
        {
            t.Add(100, true, "Leif"); t.Add(200, false, "Liv"); t.Bond(100, 200, 80);
            if (wed) return t.Marry(100, 200);
            FamilyCouple c = FamilyLife.Court(t.Book, t.W.People[100], t.W.People[200], t.W.Day, t.S, new FamilyNews());
            c.Stage = FamilyCouple.Step.Betrothed;
            c.Next = t.W.Day;
            return c;
        }

        private static void ApartOnATrip()
        {
            var t = new Town { Steady = false };
            t.S.QuarrelChance = 100; t.S.ChildChance = 100; t.S.ChildAfter = 0;
            FamilyCouple c = Two(t, true);
            t.W.People[100].Away = true;
            t.Day(12);
            T.Eq(-1, c.Quarrel, "no quarrel with someone who isn't there");
            T.Eq(FamilyCouple.Step.Married, c.Stage, "still married");
            T.Eq(95f, t.W.People[100].Bond(200), "as fond as on their wedding day");
            T.Eq(0, t.Book.ChildrenOf(100).Count, "no child meanwhile");
            T.Eq(FamilyLife.OnATrip, c.Why, "and their window says why");
            T.True(t.Book.Find(100).Out > 0, "the book has them out");
            T.False(FamilyLife.Counsel(t.Book, c, t.W.Day, new FamilyNews()), "nobody to talk with");

            // unhappy together, but a trip doesn't end it
            t.S.QuarrelChance = 0; t.S.Children = false;
            t.Bond(100, 200, -50);
            t.Day(20);
            T.Eq(FamilyCouple.Step.Married, c.Stage, "days apart don't count towards parting");
            T.Eq("none", c.Why, "no word of children where there are none");
        }

        private static void HomeFromATrip()
        {
            var t = new Town();
            t.S.QuarrelChance = 0; t.S.Children = false;
            FamilyCouple c = Two(t, true);
            t.Look();
            FamilyLife.Quarrel(t.Book, c, t.W.Day, t.S, new FamilyNews());
            t.W.People[100].Away = true;
            T.True(t.Look().Changed, "the games hear of it");
            T.False(t.Look().Changed, "once");
            t.Day(3);
            t.W.People[100].Away = false;
            FamilyNews n = t.Look();
            T.Eq(-1, t.Book.Find(100).Out, "home again");
            T.True(n.Feelings.Any(f => f.Who == 100 && f.Key == "homecoming" && f.Value > 0f), "glad to be home");
            T.True(n.Feelings.Any(f => f.Who == 200 && f.Key == "homecoming" && f.Label == "Leif is home"), "and so is the one who waited");
            T.Eq(-1, c.Quarrel, "the quarrel is forgotten");
            T.Eq(0, t.Look().Feelings.Count, "once");

            t.W.People[100].Away = true; t.Look();
            t.W.People[100].Away = false;
            T.Eq(0, t.Look().Feelings.Count, "an errand of an hour is nothing to miss anyone over");

            t.W.People[100].Away = t.W.People[200].Away = true; t.Day(3);
            t.W.People[100].Away = t.W.People[200].Away = false;
            T.Eq(0, t.Look().Feelings.Count, "they were out together");

            // one who falls isn't out any more
            t.W.People[100].Away = true; t.Look();
            t.W.People.Remove(100); t.W.Fallen.Add(100);
            t.Look();
            T.Eq(-1, t.Book.Find(100).Out, "fallen, not away");
        }

        private static void WeddingWaitsForATrip()
        {
            var t = new Town();
            FamilyCouple c = Two(t, false);
            t.W.People[200].Called = true;
            T.True(FamilyLife.WeddingWaits(t.W, c), "told to go");
            t.W.People[200].Called = false; t.W.People[200].Away = true;
            for (int i = 0; i < 10; i++)
            {
                t.W.Day++;
                T.True(FamilyLife.WeddingDue(c, t.W.Day - 1), "due yesterday");
                FamilyLife.WeddingPassed(t.Book, c, t.W, t.S, new FamilyNews());
            }
            T.Eq(0, c.Fails, "none of those evenings counts as missed");
            T.Eq(FamilyCouple.Step.Betrothed, c.Stage, "no quiet wedding without the bride");
            t.Look(); // the book has her out
            t.W.Day++;
            t.W.People[200].Away = false;
            t.Look();
            T.Eq(t.W.Day, c.Next, "the evening she's home");
            for (int i = 0; i < t.S.WeddingTries; i++) { t.W.Day++; FamilyLife.WeddingPassed(t.Book, c, t.W, t.S, new FamilyNews()); }
            T.Eq(FamilyCouple.Step.Married, c.Stage, "then as ever");
        }

        private static void CourtingAndTrips()
        {
            var t = new Town();
            FamilyFact a = t.Add(100, true, "Leif"), b = t.Add(200, false, "Liv"), me = t.Player(5, true);
            t.Bond(100, 200, 90);
            t.S.CourtChance = 100; t.S.SweetDays = 2;
            b.Away = true;
            t.Day(30);
            T.True(t.Book.CoupleOf(200) == null, "nobody begins to court someone at sea");
            T.Eq("Once they're home again", FamilyLife.StartCourting(t.Book, b, me, t.W.Day, t.S, new FamilyNews()), "nor can you");
            b.Away = false;
            t.Day(40);
            T.True(t.Book.CoupleOf(200) != null, "at home it goes its way");

            t = new Town();
            a = t.Add(100, true, "Leif"); b = t.Add(200, false, "Liv"); t.Bond(100, 200, 90);
            t.S.SweetDays = 2;
            FamilyCouple c = FamilyLife.Court(t.Book, a, b, t.W.Day, t.S, new FamilyNews());
            a.Away = true;
            t.Day(10);
            T.Eq(FamilyCouple.Step.Courting, c.Stage, "they ask your blessing together");
            a.Away = false;
            t.Day(2);
            T.True(c.Stage != FamilyCouple.Step.Courting, "once both are there");
        }

        private static void ThePriestHelps()
        {
            var t = new Town { Steady = false };
            t.S.QuarrelChance = 0; t.S.Children = false;
            FamilyCouple c = Two(t, true);
            t.Look();
            T.False(FamilyLife.Comfort(t.Book, c, new FamilyNews()), "nothing to put right");
            FamilyLife.Quarrel(t.Book, c, t.W.Day, t.S, new FamilyNews());
            T.True(FamilyLife.AtOdds(t.Book, c), "quarrelled");
            var n = new FamilyNews();
            T.True(FamilyLife.Comfort(t.Book, c, n), "talked round");
            T.Eq(-1, c.Quarrel, "made up");
            T.True(n.Bonds.Sum(x => x.Change) > 0f, "closer");
            T.True(c.Talk != t.W.Day, "your own talk is still yours to have");
            FamilyLife.Quarrel(t.Book, c, t.W.Day, t.S, new FamilyNews());
            t.W.People[200].Away = true; t.Look();
            T.False(FamilyLife.AtOdds(t.Book, c), "not while one of them is out");
        }

        private static void NewsThatWaits()
        {
            string s = FamilyRules.AddLater("", "child", "blessed with ~Orm|", 12f, 5f);
            s = FamilyRules.AddLater(s, "grief-kin", "grieving their child Orm", -20f, 6f);
            s = FamilyRules.AddLater(s, "grief-kin", "Orm is back", 8f, 2f);
            List<FamilyNews.Feeling> l = FamilyRules.Later(s);
            T.Eq(2, l.Count, "the later news of the same thing takes its place");
            T.Eq("Orm is back", l[1].Label, "the last word");
            T.Eq(8f, l[1].Value, "worth");
            T.Eq("blessed with  Orm ", l[0].Label, "signs that would break the list are taken out");
            for (int i = 0; i < 30; i++) s = FamilyRules.AddLater(s, "k" + i, "x", 1f, 1f);
            T.Eq(10, FamilyRules.Later(s).Count, "never without end");
            T.Eq(0, FamilyRules.Later("nonsense|a~b").Count, "and a broken one is no news");
        }

        private static void NothingWhileAway()
        {
            var t = new Town();
            t.Add(100, true); t.Add(200, false); t.Bond(100, 200, -50);
            FamilyCouple c = t.Marry(100, 200);
            FamilyPerson child = FamilyLife.Birth(t.Book, c, t.W.People[100], t.W.People[200], t.W, t.S, t.Rng, new FamilyNews());
            child.Age = 10;
            t.Home.Lived = false; t.Feed = false;
            t.Day(50);
            T.Eq(FamilyCouple.Step.Married, c.Stage, "no marriage ends");
            T.Eq(10f, child.Age, "no child grows");
            T.Eq(0, child.Hungry, "or goes hungry");
        }

        private static void DeathAndReturn()
        {
            var t = new Town();
            FamilyFact a = t.Add(100, true, "Leif"), b = t.Add(200, false, "Liv");
            t.Bond(100, 200, 80);
            FamilyCouple c = t.Marry(100, 200);
            t.W.People.Remove(100); t.W.Fallen.Add(100);
            FamilyNews n = t.Look();
            T.True(n.Feelings.Any(f => f.Who == 200 && f.Value <= -20f && f.Label == "grieving Leif"), "grief at once");
            T.Eq(0, t.Look().Feelings.Count, "once");
            t.Day(15);
            T.Eq(FamilyCouple.Step.Married, c.Stage, "still married while Leif may be raised");
            t.W.Fallen.Clear(); t.W.People[100] = a;
            n = t.Look();
            T.True(n.Feelings.Any(f => f.Who == 200 && f.Value > 0f), "joy");
            T.Eq(200L, t.Book.SpouseOf(100), "married as before");

            t.W.People.Remove(100); t.W.Fallen.Add(100);
            t.Day(21);
            T.Eq(FamilyCouple.Step.Widowed, c.Stage, "a widow after twenty days");
            T.True(t.Book.CoupleOf(200) == null, "free to love again");
            t.W.Fallen.Clear(); t.W.People[100] = a;
            t.Look();
            T.Eq(FamilyPerson.Life.Here, t.Book.Find(100).State, "raised late: alive");
            T.Eq(0L, t.Book.SpouseOf(100), "but no longer married");
        }

        private static void Leaves()
        {
            var t = new Town();
            t.Add(100, true, "Leif"); t.Add(200, false, "Liv"); t.Bond(100, 200, 80);
            FamilyCouple c = t.Marry(100, 200);
            FamilyPerson child = FamilyLife.Birth(t.Book, c, t.W.People[100], t.W.People[200], t.W, t.S, t.Rng, new FamilyNews());
            t.W.People.Remove(100);
            t.Day();
            T.Eq(FamilyCouple.Step.Married, c.Stage, "one missing morning proves nothing");
            t.Day();
            T.Eq(FamilyCouple.Step.Parted, c.Stage, "gone for good");
            T.Eq(FamilyPerson.Life.Child, child.State, "the child stays with Liv");
            t.W.People.Remove(200);
            t.Day(2);
            T.Eq(FamilyPerson.Life.Gone, child.State, "and goes with the last parent");
        }

        // ---------- children ----------

        private static void NeedsAHome()
        {
            var t = new Town();
            t.S.ChildChance = 100; t.S.QuarrelChance = 0;
            FamilyFact a = t.Add(100, true), b = t.Add(200, false);
            t.Bond(100, 200, 80);
            FamilyCouple c = t.Marry(100, 200);
            t.Day(7);
            T.Eq("Newly wed", c.Why, "a week in");
            t.Home.FreeBeds = 0;
            t.Day();
            T.Eq("Needs a free bed in a House", c.Why, "no bed");
            t.Home.FreeBeds = 1; b.House = 8;
            t.Day();
            T.Eq("Needs a House together", c.Why, "two houses");
            b.House = 0;
            t.Day();
            T.Eq("Needs a bed in a House", c.Why, "no house");
            b.House = 7; a.Mood = 20f;
            t.Day();
            T.Eq("They're unhappy", c.Why, "unhappy");
            a.Mood = 60f;
            t.Day();
            T.Eq(1, c.Children, "blessed with a child");
            T.True(t.Heard("are blessed with a child"), "told so");
            t.Day(14);
            T.Eq(1, c.Children, "no second one soon");
            t.Day();
            T.Eq(2, c.Children, "fifteen days later");
            t.S.PerHome = 2;
            t.Day(16);
            T.Eq("The settlement has enough children", c.Why, "the limit");
        }

        private static void GrowsUp()
        {
            var t = new Town();
            t.S.ChildChance = 0; t.S.QuarrelChance = 0;
            t.Add(100, true, "Leif").Traits = new[] { 0, 2, 4 };
            t.Add(200, false, "Liv").Traits = new[] { 6, 8, 10 };
            t.Bond(100, 200, 80);
            FamilyCouple c = t.Marry(100, 200);
            FamilyPerson p = FamilyLife.Birth(t.Book, c, t.W.People[100], t.W.People[200], t.W, t.S, t.Rng, new FamilyNews());
            T.Eq(100L, p.Father, "father"); T.Eq(200L, p.Mother, "mother");
            List<int> traits = FamilyRules.SplitNumbers(p.Traits);
            T.Eq(3, traits.Count, "three traits");
            T.True(traits.Any(x => x == 0 || x == 2 || x == 4), "one of the father's");
            T.True(traits.Any(x => x == 6 || x == 8 || x == 10), "one of the mother's");
            t.Day(5);
            T.Eq(FamilyRules.Stage.Baby, FamilyRules.StageOf(p.Age, 40), "a baby");
            t.Day();
            T.True(t.Heard("is running about now"), "a little child");
            t.Feed = false;
            t.Day(3);
            T.Eq(6f, p.Age, "no food, no growing");
            T.Eq(3, p.Hungry, "three hungry days");
            T.Eq(FamilyPerson.Life.Child, p.State, "and nothing worse");
            t.Feed = true;
            t.Day(14);
            T.True(t.Heard("old enough to learn a trade"), "a youth");
            t.Day(20);
            T.Eq(FamilyPerson.Life.Grown, p.State, "grown");
            var n = new FamilyNews();
            FamilyLife.Joined(t.Book, p, t.W.Day, n);
            T.Eq(FamilyPerson.Life.Here, p.State, "one of the workers");
            T.True(n.Notes.Any(x => x.Text.Contains("of Leif and Liv")), "whose child");
            T.True(t.Book.Kin(p.Id, 100), "and still kin");
        }

        private static void MovesWithParents()
        {
            var t = new Town();
            t.W.Homes["9,9"] = new HomeFact { Lived = true };
            t.Add(100, true); t.Add(200, false); t.Bond(100, 200, 80);
            FamilyPerson p = FamilyLife.Birth(t.Book, t.Marry(100, 200), t.W.People[100], t.W.People[200], t.W, t.S, t.Rng, new FamilyNews());
            t.W.People[200].Home = "9,9";
            t.Day();
            T.Eq("0,0", p.Home, "the father still lives there");
            t.W.People[100].Home = "9,9";
            t.Day();
            T.Eq("9,9", p.Home, "along with both");
        }

        private static void Inherits()
        {
            var rng = new Random(3);
            for (int i = 0; i < 200; i++)
            {
                List<int> got = FamilyRules.Traits(new[] { 0, 2 }, new[] { 1, 3 }, 3, 8, (a, b) => a / 2 == b / 2, rng);
                T.Eq(3, got.Count, "three");
                T.Eq(3, got.Select(x => x / 2).Distinct().Count(), "no two alike or opposite: " + string.Join(",", got));
                float[] mix = FamilyRules.Colour(FamilyRules.Mix("0,0,0", "1,0.5,0", rng));
                T.True(mix[0] >= 0.24f && mix[0] <= 0.76f && mix[2] == 0f, "a colour between");
            }
            T.Eq(0, FamilyRules.Traits(null, null, 0, 8, (a, b) => false, rng).Count, "none wanted");
            T.Eq(2, FamilyRules.Traits(null, null, 5, 2, (a, b) => false, rng).Count, "no more than there are");
            T.Eq("Torvaldsson", FamilyRules.Patronym("Torvald", true), "a son");
            T.Eq("Torvaldsdottir", FamilyRules.Patronym("Torvald the Bold", false), "a daughter, without the byname");
            T.Eq("Magnusson", FamilyRules.Patronym("Magnus", true), "one s is enough");
            T.Eq("", FamilyRules.Patronym("", true), "no father known");
            T.Eq(5, FamilyRules.StartLevel(10, 50, 9), "half the parent's");
            T.Eq(3, FamilyRules.StartLevel(20, 50, 3), "never over the cap");
            T.Eq(1, FamilyRules.StartLevel(1, 0, 9), "never under one");
            T.True(FamilyRules.Size(0, 40) == 0.5f && FamilyRules.Size(40, 40) < 1f && FamilyRules.Size(20, 40) > FamilyRules.Size(10, 40), "grows taller");
        }

        // ---------- the book ----------

        private static void BookAsText()
        {
            var t = new Town(5) { Steady = false };
            for (int i = 0; i < 6; i++) { t.Add(100 + i, true); t.Add(200 + i, false); }
            for (int i = 0; i < 6; i++) for (int j = 0; j < 6; j++) t.Bond(100 + i, 200 + j, 60 + 5 * ((i + j) % 6));
            t.S.Blessing = false;
            t.Day(20);
            t.Book.Ahead = 7; t.Book.Wedding = 100; t.Book.WeddingAt = 12345678901L; t.Book.WedX = 1.5f;
            long first = t.Book.People.Keys.Min(); t.Book.People[first].Name = "A|b\nc";
            string text = t.Book.Write();
            FamilyBook back = FamilyBook.Read(text);
            T.Eq(text, back.Write(), "the same again");
            T.Eq("A b c", back.Find(first).Name, "a name can't break it");
            T.Eq(t.Book.People.Count, back.People.Count, "everyone");
            T.True(back.Couples.Count > 0, "and there were couples");
            t.Book.Find(first).Out = 9;
            T.Eq(9, FamilyBook.Read(t.Book.Write()).Find(first).Out, "who's out on a trip");
            string old = string.Join("\n", text.Split('\n').Select(l => l.StartsWith("p|") ? l.Substring(0, l.LastIndexOf('|')) : l).ToArray());
            T.True(old != text && FamilyBook.Read(old).People.Count == t.Book.People.Count && FamilyBook.Read(old).People.Values.All(p => p.Out == -1), "a book that doesn't say has everyone at home");
            T.True(FamilyBook.Read("families2\nd|1") == null, "one from a newer version is left alone");
            T.True(FamilyBook.Read("") == null, "nothing is no book");
            FamilyBook bent = FamilyBook.Read(text + "\np|x|y\nc|1\nzzz\n");
            T.Eq(back.People.Count, bent.People.Count, "a line that can't be read is left out");
        }

        private static void StaysSmall()
        {
            var t = new Town();
            t.S.CourtChance = 0;
            for (int i = 0; i < 50; i++) t.Add(100 + i, i % 2 == 0);
            t.Day(3);
            T.Eq(0, t.Book.People.Count, "people without a family aren't in the book");
        }

        /// <summary>Two hundred days of a settlement of twenty, for the pace and the limits.</summary>
        private static void AGeneration()
        {
            int weddings = 0, born = 0, grown = 0, parted = 0;
            const int runs = 8;
            for (int seed = 1; seed <= runs; seed++)
            {
                var t = new Town(seed) { Steady = false };
                t.S.Blessing = false;
                for (int i = 0; i < 20; i++) { FamilyFact f = t.Add(1000 * seed + i, i % 2 == 0); f.Mood = 65f; }
                List<long> ids = t.W.People.Keys.ToList();
                for (int day = 0; day < 200; day++)
                {
                    // friendships as they come in a settlement: some points a day with a few of the others
                    foreach (long a in ids)
                        for (int k = 1; k <= 2; k++)
                        {
                            long b = ids[(ids.IndexOf(a) + k) % ids.Count];
                            t.Bond(a, b, Math.Min(100f, t.W.People[a].Bond(b) + 1f));
                        }
                    t.Day();
                    foreach (FamilyCouple c in t.Book.Couples.ToList())
                        if (FamilyLife.WeddingDue(c, t.W.Day)) { FamilyLife.Wed(t.Book, c, t.W.Day, t.S, t.Take(new FamilyNews()), false); weddings++; }
                    foreach (FamilyPerson p in t.Book.People.Values.ToList())
                        if (p.State == FamilyPerson.Life.Grown)
                        {
                            FamilyLife.Joined(t.Book, p, t.W.Day, new FamilyNews());
                            t.Add(p.Id, p.Male, p.Name).Mood = 65f;
                            grown++;
                        }
                    T.True(t.Book.YoungAt("0,0").Count <= t.S.PerHome, "never more children than the limit");
                    foreach (long id in t.W.People.Keys) T.True(t.Book.Couples.Count(c => c.Living && c.Has(id)) <= 1, "one love at a time");
                }
                born += t.Said.Count(x => x.Contains("blessed with a child"));
                parted += t.Said.Count(x => x.Contains("have parted"));
                T.Eq(t.Book.Write(), FamilyBook.Read(t.Book.Write()).Write(), "the book holds");
            }
            Console.WriteLine($"        200 days, 20 workers: {weddings / (float)runs:0.0} weddings, {born / (float)runs:0.0} children, {grown / (float)runs:0.0} grown, {parted / (float)runs:0.0} partings");
            T.True(weddings >= 2 * runs && born >= runs && grown >= runs, "families come of it");
        }

        internal static void Register(List<KeyValuePair<string, Action>> to)
        {
            void Add(string name, Action run) => to.Add(new KeyValuePair<string, Action>("family: " + name, run));
            Add("from friends to married", FromFriendsToMarried);
            Add("without a blessing", WithoutBlessing);
            Add("turned down", TurnedDown);
            Add("two suitors", TwoSuitors);
            Add("who may not", WhoMayNot);
            Add("kin", Kin);
            Add("a player courts", PlayerCourts);
            Add("someone else's villager", SomeoneElsesVillager);
            Add("never a child", NeverAChild);
            Add("called off", CallsItOff);
            Add("a quiet wedding", QuietWedding);
            Add("quarrels and partings", QuarrelsAndPartings);
            Add("nothing happens while nobody is there", NothingWhileAway);
            Add("apart on a trip", ApartOnATrip);
            Add("home from a trip", HomeFromATrip);
            Add("a wedding waits for a trip", WeddingWaitsForATrip);
            Add("courting and trips", CourtingAndTrips);
            Add("the Priest helps", ThePriestHelps);
            Add("news that waits", NewsThatWaits);
            Add("death and return", DeathAndReturn);
            Add("one leaves for good", Leaves);
            Add("a child needs a home", NeedsAHome);
            Add("growing up", GrowsUp);
            Add("a child moves with its parents", MovesWithParents);
            Add("what a child has from its parents", Inherits);
            Add("the book as text", BookAsText);
            Add("only families are in the book", StaysSmall);
            Add("a generation", AGeneration);
        }
    }
}
