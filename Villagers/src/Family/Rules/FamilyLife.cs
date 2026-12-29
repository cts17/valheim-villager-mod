using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers
{
    /// <summary>A villager, or a player who is in the world, as the server finds them today.</summary>
    internal sealed class FamilyFact
    {
        public long Id;
        public string Name = "";
        public bool Male, Player;
        public string Home = "";
        public long Owner;
        /// <summary>Lives and works at Home. One who travels with you, or a guest, courts nobody meanwhile.</summary>
        public bool Settled;
        /// <summary>Out on a trip, to a work camp or with a ship. Called: told to go on one, and not gone yet.</summary>
        public bool Away, Called;
        public int[] Traits = new int[0];
        public Dictionary<long, float> Bonds = new Dictionary<long, float>();
        /// <summary>Happiness, or under 0 when needs are off.</summary>
        public float Mood = -1f;
        /// <summary>The House their bed is in, as a number; 0 for none.</summary>
        public long House;
        public string Hair = "", Beard = "", Skin = "", HairColor = "";
        public int Trade = -1, Level = 1;

        public float Bond(long other) => Bonds.TryGetValue(other, out float s) ? s : 0f;
    }

    /// <summary>A settlement as its stone last told it.</summary>
    internal sealed class HomeFact
    {
        /// <summary>Someone's game was running it in the last day. Nothing happens to families where nobody is.</summary>
        public bool Lived;
        /// <summary>Beds free in its Houses, the ones its children will need taken off.</summary>
        public int FreeBeds;
        /// <summary>How many may work there, the places kept for companions taken off. Those out on a trip fill theirs.</summary>
        public int Places;
        /// <summary>The children who had a meal since the last look.</summary>
        public HashSet<long> Fed = new HashSet<long>();
    }

    /// <summary>Everything a day of family life goes by.</summary>
    internal sealed class FamilyWorld
    {
        public int Day;
        public Dictionary<long, FamilyFact> People = new Dictionary<long, FamilyFact>();
        public HashSet<long> Fallen = new HashSet<long>();
        public Dictionary<string, HomeFact> Homes = new Dictionary<string, HomeFact>();
        public Func<FamilyFact, FamilyFact, int> Clash = (a, b) => 0, Match = (a, b) => 0;
        public Func<bool, string, string> NewName = (male, home) => male ? "Leif" : "Liv";
        public Func<long> NewId = () => 0L;
        public Func<int, int, bool> Opposite = (a, b) => false;
        public int TraitCount = 3, AllTraits = 32;

        public FamilyFact Find(long id) => People.TryGetValue(id, out FamilyFact f) ? f : null;
        public bool Lived(string home) => !string.IsNullOrEmpty(home) && Homes.TryGetValue(home, out HomeFact h) && h.Lived;
    }

    /// <summary>What came of it, for the game to carry out: how people feel, how they get on, and what's told.</summary>
    internal sealed class FamilyNews
    {
        public struct Feeling { public long Who; public string Key, Label; public float Value, Days; }
        public struct Bond { public long A, B; public float Change; }
        /// <summary>Saga: written in the settlement's saga. Tell: the players it concerns get a line.</summary>
        public struct Note { public string Home, Text; public bool Saga, Tell; public long About; }

        public readonly List<Feeling> Feelings = new List<Feeling>();
        public readonly List<Bond> Bonds = new List<Bond>();
        public readonly List<Note> Notes = new List<Note>();
        /// <summary>Something in the book changed.</summary>
        public bool Changed;

        public void Feel(long who, string key, string label, float value, float days)
        {
            if (who != 0L && value != 0f) Feelings.Add(new Feeling { Who = who, Key = key, Label = label, Value = value, Days = days });
        }

        public void Move(long a, long b, float change) => Bonds.Add(new Bond { A = a, B = b, Change = change });

        public void Say(string home, long about, string text, bool saga = true, bool tell = true) =>
            Notes.Add(new Note { Home = home, About = about, Text = text, Saga = saga, Tell = tell });
    }

    /// <summary>
    /// How families go: a day at a time (Day), what happens the moment somebody falls or comes back (Watch), and what players do
    /// (courting, blessings, weddings). Works on the family book alone, so years of it can be run in the tests.
    /// </summary>
    internal static class FamilyLife
    {
        // ---------- people ----------

        /// <summary>Puts someone in the book, or brings what it says of them up to date.</summary>
        public static FamilyPerson Note(FamilyBook book, FamilyFact f, int day)
        {
            FamilyPerson p = book.Find(f.Id);
            if (p == null) book.People[f.Id] = p = new FamilyPerson { Id = f.Id, Born = day, Since = day, Out = f.Away ? day : -1 };
            p.Name = f.Name;
            p.Male = f.Male;
            p.Player = f.Player;
            p.Owner = f.Owner;
            if (!f.Player) p.Home = f.Home;
            return p;
        }

        /// <summary>
        /// Every few seconds: who is still there. Grief when someone falls, and joy when they're raised or come home from a trip,
        /// come at once. news.Changed says whether the book has to be sent again.
        /// </summary>
        public static void Watch(FamilyBook book, FamilyWorld w, FamilySettings s, FamilyNews news)
        {
            var wereOut = new HashSet<long>(book.People.Values.Where(p => p.Out >= 0).Select(p => p.Id));
            foreach (FamilyPerson p in book.People.Values.ToList())
            {
                if (p.Young) continue;
                FamilyFact f = w.Find(p.Id);
                if (f != null)
                {
                    if (f.Away && p.Out < 0) { p.Out = w.Day; news.Changed = true; }
                    else if (!f.Away && p.Out >= 0) CameHome(book, p, w, s, wereOut, news);
                    if (p.Name != f.Name || p.Owner != f.Owner || (!f.Player && p.Home != f.Home) || p.Missing != 0) news.Changed = true;
                    Note(book, f, w.Day);
                    p.Missing = 0;
                    if (p.State == FamilyPerson.Life.Here) continue;
                    bool back = p.State == FamilyPerson.Life.Fallen;
                    p.State = FamilyPerson.Life.Here;
                    p.Since = w.Day;
                    news.Changed = true;
                    if (back) Returned(book, p, s, news);
                    continue;
                }
                if (p.Player || p.State != FamilyPerson.Life.Here || !w.Fallen.Contains(p.Id)) continue;
                p.State = FamilyPerson.Life.Fallen;
                p.Since = w.Day;
                p.Missing = 0;
                p.Out = -1;
                news.Changed = true;
                Fell(book, p, s, news);
            }
        }

        /// <summary>
        /// Back from a trip of a day or more: the one who waited is glad, and a quarrel they parted on is forgotten. Two who
        /// were out together missed nobody.
        /// </summary>
        private static void CameHome(FamilyBook book, FamilyPerson p, FamilyWorld w, FamilySettings s, HashSet<long> wereOut, FamilyNews news)
        {
            int days = w.Day - p.Out;
            p.Out = -1;
            news.Changed = true;
            FamilyCouple c = book.CoupleOf(p.Id);
            if (c == null) return;
            if (c.Stage == FamilyCouple.Step.Betrothed && c.Next < w.Day) c.Next = w.Day; // the wedding waited for them
            FamilyPerson o = book.Find(c.Other(p.Id));
            if (days < 1 || o == null || o.State != FamilyPerson.Life.Here || wereOut.Contains(o.Id)) return;
            float glad = Math.Min(5f, s.Married);
            news.Feel(p.Id, "homecoming", $"home with {o.Name}", glad, 1.5f);
            if (o.Player) return;
            news.Feel(o.Id, "homecoming", $"{p.Name} is home", glad, 1.5f);
            if (c.Stage == FamilyCouple.Step.Married && c.Quarrel >= 0) MakeUp(book, c, news);
        }

        private static string Spouse(FamilyPerson p) => p.Male ? "husband" : "wife";

        private static void Fell(FamilyBook book, FamilyPerson p, FamilySettings s, FamilyNews news)
        {
            FamilyCouple c = book.CoupleOf(p.Id);
            if (c != null)
            {
                bool wed = c.Stage == FamilyCouple.Step.Married;
                news.Feel(c.Other(p.Id), "grief-love", $"grieving {p.Name}", -s.Grief * (wed ? 1f : 0.6f), wed ? 6f : 3f);
                if (wed) news.Say(p.Home, c.Other(p.Id), $"{book.NameOf(c.Other(p.Id))} mourns their {Spouse(p)}, {p.Name}", true, false);
            }
            foreach (FamilyPerson child in book.ChildrenOf(p.Id)) if (!child.Young) news.Feel(child.Id, "grief-kin", $"grieving their {(p.Male ? "father" : "mother")}", -s.Grief * 0.7f, 4f);
            if (p.Mother != 0L) news.Feel(p.Mother, "grief-kin", $"grieving their child {p.Name}", -s.Grief, 6f);
            if (p.Father != 0L) news.Feel(p.Father, "grief-kin", $"grieving their child {p.Name}", -s.Grief, 6f);
        }

        private static void Returned(FamilyBook book, FamilyPerson p, FamilySettings s, FamilyNews news)
        {
            FamilyCouple c = book.CoupleOf(p.Id);
            // the same key as the grief, so it takes the grief's place
            if (c != null)
            {
                news.Feel(c.Other(p.Id), "grief-love", $"{p.Name} is back", s.Married + 7f, 2f);
                news.Feel(p.Id, "grief-love", $"home with {book.NameOf(c.Other(p.Id))}", s.Married, 2f);
            }
            foreach (FamilyPerson child in book.ChildrenOf(p.Id)) if (!child.Young) news.Feel(child.Id, "grief-kin", $"{p.Name} is back", 6f, 2f);
            news.Feel(p.Mother, "grief-kin", $"{p.Name} is back", 8f, 2f);
            news.Feel(p.Father, "grief-kin", $"{p.Name} is back", 8f, 2f);
        }

        // ---------- a day ----------

        public static void Day(FamilyBook book, FamilyWorld w, FamilySettings s, Random rng, FamilyNews news)
        {
            book.Day = w.Day;
            news.Changed = true;
            Missing(book, w, news);
            foreach (FamilyCouple c in book.Couples.ToList())
            {
                if (!c.Living) continue;
                if (c.Stage == FamilyCouple.Step.Married) MarriedDay(book, c, w, s, rng, news);
                else PromisedDay(book, c, w, s, news);
            }
            Meet(book, w, s, rng, news);
            Children(book, w, s, news);
            book.Tidy(w.Day);
        }

        /// <summary>Nobody can find them two mornings running: they left for good. Children go with the last parent to leave.</summary>
        private static void Missing(FamilyBook book, FamilyWorld w, FamilyNews news)
        {
            foreach (FamilyPerson p in book.People.Values.ToList())
            {
                if (p.Player || p.Young || p.State == FamilyPerson.Life.Gone || w.Find(p.Id) != null) continue;
                if (w.Fallen.Contains(p.Id)) { p.Missing = 0; continue; }
                if (++p.Missing < 2) continue;
                p.State = FamilyPerson.Life.Gone;
                p.Since = w.Day;
                FamilyCouple c = book.CoupleOf(p.Id);
                if (c != null) End(book, c, w.Day, FamilyCouple.Step.Parted, news, $"{p.Name} left", -10f);
                foreach (FamilyPerson child in book.ChildrenOf(p.Id))
                {
                    if (!child.Young) continue;
                    FamilyPerson other = book.Find(child.Mother == p.Id ? child.Father : child.Mother);
                    if (other != null && other.State != FamilyPerson.Life.Gone) continue;
                    child.State = FamilyPerson.Life.Gone;
                    child.Since = w.Day;
                    news.Say(child.Home, child.Id, $"{child.Name} left with {p.Name}");
                }
            }
        }

        private static void End(FamilyBook book, FamilyCouple c, int day, FamilyCouple.Step how, FamilyNews news, string label, float mood)
        {
            foreach (long id in new[] { c.A, c.B })
            {
                FamilyPerson p = book.Find(id);
                if (p != null && p.State == FamilyPerson.Life.Here) news.Feel(id, "love", label, mood, 3f);
            }
            if (c.Stage == FamilyCouple.Step.Married)
            {
                c.Stage = how;
                c.Since = day;
                c.Quarrel = -1;
            }
            else book.Couples.Remove(c); // it never came to more
            if (book.Wedding == c.A) book.Wedding = 0L;
        }

        /// <summary>Courting, waiting for a blessing, or for the wedding.</summary>
        private static void PromisedDay(FamilyBook book, FamilyCouple c, FamilyWorld w, FamilySettings s, FamilyNews news)
        {
            FamilyPerson a = book.Find(c.A), b = book.Find(c.B);
            if (a == null || b == null) { book.Couples.Remove(c); return; }
            if (a.State == FamilyPerson.Life.Fallen || b.State == FamilyPerson.Life.Fallen)
            {
                // a promise waits for the one who may be raised, but not for ever
                int fell = Math.Max(a.State == FamilyPerson.Life.Fallen ? a.Since : 0, b.State == FamilyPerson.Life.Fallen ? b.Since : 0);
                if (w.Day - fell >= s.GriefDays) End(book, c, w.Day, FamilyCouple.Step.Widowed, news, "", 0f);
                return;
            }
            if (b.Player) return; // yours goes by what you do
            FamilyFact fa = w.Find(c.A), fb = w.Find(c.B);
            if (fa == null || fb == null || !w.Lived(a.Home)) return;
            if (a.Home != b.Home)
            {
                End(book, c, w.Day, FamilyCouple.Step.Parted, news, "too far apart", -s.Quarrelled);
                news.Say(a.Home, a.Id, $"{a.Name} and {b.Name} live too far apart, and it ended");
                return;
            }
            float bond = Math.Min(fa.Bond(fb.Id), fb.Bond(fa.Id));
            if (bond < s.CourtBond - 25)
            {
                End(book, c, w.Day, FamilyCouple.Step.Parted, news, "a heart broken", -s.Quarrelled);
                book.Refuse(a.Id, b.Id, w.Day + 2 * s.RefusalDays);
                news.Say(a.Home, a.Id, $"{a.Name} and {b.Name} aren't sweethearts any more");
                return;
            }
            bool apart = fa.Away || fb.Away; // one of them is out on a trip: it waits, and nothing is lost by it
            if (!apart) news.Move(a.Id, b.Id, 2f);
            if (c.Stage == FamilyCouple.Step.Courting)
            {
                if (apart) return;
                news.Feel(a.Id, "love", $"sweet on {b.Name}", s.Married, 1.5f);
                news.Feel(b.Id, "love", $"sweet on {a.Name}", s.Married, 1.5f);
                if (w.Day - c.Since < s.SweetDays || bond < s.CourtBond) return;
                if (!s.Blessing) { Betroth(book, c, w.Day, news); return; }
                c.Stage = FamilyCouple.Step.Asking;
                c.Since = c.Next = w.Day;
                news.Say(a.Home, a.Id, $"{a.Name} and {b.Name} ask for your blessing to marry", false);
            }
            else if (c.Stage == FamilyCouple.Step.Asking)
            {
                if (!s.Blessing) Betroth(book, c, w.Day, news);
                else if (c.Next == w.Day && c.Since < w.Day) news.Say(a.Home, a.Id, $"{a.Name} and {b.Name} ask again for your blessing", false);
            }
        }

        private static void Betroth(FamilyBook book, FamilyCouple c, int day, FamilyNews news)
        {
            c.Stage = FamilyCouple.Step.Betrothed;
            c.Since = day;
            c.Next = day;
            c.Fails = 0;
            string home = book.Find(c.A).Home;
            news.Say(home, c.A, $"{book.NameOf(c.A)} and {book.NameOf(c.B)} are to marry this evening");
            news.Changed = true;
        }

        private static void MarriedDay(FamilyBook book, FamilyCouple c, FamilyWorld w, FamilySettings s, Random rng, FamilyNews news)
        {
            FamilyPerson a = book.Find(c.A), b = book.Find(c.B);
            if (a == null || b == null) { book.Couples.Remove(c); return; }
            FamilyPerson lost = a.State == FamilyPerson.Life.Fallen ? a : b.State == FamilyPerson.Life.Fallen ? b : null;
            if (lost != null)
            {
                c.Why = "";
                if (w.Day - lost.Since < s.GriefDays) return;
                c.Stage = FamilyCouple.Step.Widowed;
                c.Since = w.Day;
                return;
            }
            FamilyFact fa = w.Find(c.A), fb = w.Find(c.B);
            if (fa == null || (fb == null && !b.Player) || !w.Lived(a.Home)) return;
            if (fa.Away || (fb != null && fb.Away)) // a day apart is neither a good one nor a bad one
            {
                c.Why = s.Children && a.Male != b.Male ? OnATrip : "none";
                return;
            }
            if (!b.Player) Marriage(book, c, fa, fb, w, s, rng, news);
            if (c.Stage == FamilyCouple.Step.Married) Blessed(book, c, fa, fb, w, s, rng, news);
        }

        public const string OnATrip = "One of them is on a trip";

        /// <summary>A day of two villagers' marriage: a warm one, a quarrel, making up, or the end of it.</summary>
        private static void Marriage(FamilyBook book, FamilyCouple c, FamilyFact a, FamilyFact b, FamilyWorld w, FamilySettings s, Random rng, FamilyNews news)
        {
            string home = book.Find(c.A).Home;
            float bond = Math.Min(a.Bond(b.Id), b.Bond(a.Id));
            c.Low = bond <= 0f ? c.Low + 1 : 0;
            if (s.PartDays > 0 && c.Low > s.PartDays)
            {
                End(book, c, w.Day, FamilyCouple.Step.Parted, news, "a marriage ended", -s.Quarrelled * 1.5f);
                book.Refuse(a.Id, b.Id, w.Day + 6 * s.RefusalDays);
                news.Say(home, a.Id, $"{a.Name} and {b.Name} have parted");
                return;
            }
            if (s.PartDays > 0 && c.Low == 1) news.Say(home, a.Id, $"{a.Name} and {b.Name} are unhappy together. Talk with them", false);

            bool apart = a.House == 0L || a.House != b.House;
            if (c.Quarrel >= 0)
            {
                // most quarrels are over by the next morning
                if (rng.Next(100) >= 80) { news.Move(a.Id, b.Id, -3f); return; }
                MakeUp(book, c, news);
                return;
            }
            if (rng.Next(100) < FamilyRules.QuarrelToday(w.Clash(a, b), a.Mood, b.Mood, apart, s)) { Quarrel(book, c, w.Day, s, news); return; }
            news.Move(a.Id, b.Id, a.Home == b.Home ? 3f : -2f);
        }

        public static void Quarrel(FamilyBook book, FamilyCouple c, int day, FamilySettings s, FamilyNews news)
        {
            c.Quarrel = day;
            news.Changed = true;
            news.Move(c.A, c.B, -12f);
            news.Feel(c.A, "quarrel", $"quarrelled with {book.NameOf(c.B)}", -s.Quarrelled, 1.2f);
            news.Feel(c.B, "quarrel", $"quarrelled with {book.NameOf(c.A)}", -s.Quarrelled, 1.2f);
        }

        /// <summary>By themselves, or because you talked with them.</summary>
        public static void MakeUp(FamilyBook book, FamilyCouple c, FamilyNews news)
        {
            c.Quarrel = -1;
            news.Changed = true;
            news.Move(c.A, c.B, 9f);
            news.Feel(c.A, "quarrel", $"made up with {book.NameOf(c.B)}", 5f, 1f);
            news.Feel(c.B, "quarrel", $"made up with {book.NameOf(c.A)}", 5f, 1f);
        }

        /// <summary>You sit down with a couple who don't get on: once a day. False when it was done today, or there's no need.</summary>
        public static bool Counsel(FamilyBook book, FamilyCouple c, int day, FamilyNews news)
        {
            if (c == null || c.Stage != FamilyCouple.Step.Married || book.Find(c.B) == null || book.Find(c.B).Player) return false;
            if (OneIsOut(book, c) || (c.Quarrel < 0 && c.Low == 0) || !FamilyRules.Once(ref c.Talk, day)) return false;
            Reconcile(book, c, news);
            return true;
        }

        private static void Reconcile(FamilyBook book, FamilyCouple c, FamilyNews news)
        {
            if (c.Quarrel >= 0) MakeUp(book, c, news);
            news.Move(c.A, c.B, 10f);
            news.Changed = true;
        }

        /// <summary>Two villagers whose marriage goes badly: they've quarrelled, or have no friendship left.</summary>
        public static bool AtOdds(FamilyBook book, FamilyCouple c) =>
            c != null && c.Stage == FamilyCouple.Step.Married && (c.Quarrel >= 0 || c.Low > 0) && book.Find(c.B)?.Player == false && !OneIsOut(book, c);

        /// <summary>The Priest talked them round, on a visit. It doesn't use up your own talk with them.</summary>
        public static bool Comfort(FamilyBook book, FamilyCouple c, FamilyNews news)
        {
            if (!AtOdds(book, c)) return false;
            Reconcile(book, c, news);
            return true;
        }

        /// <summary>One of the two is out on a trip.</summary>
        public static bool OneIsOut(FamilyBook book, FamilyCouple c) => book.Find(c.A)?.Out >= 0 || book.Find(c.B)?.Out >= 0;

        // ---------- courting ----------

        private static bool Free(FamilyBook book, FamilyWorld w, FamilyFact f)
        {
            if (f == null || f.Player || !f.Settled || f.Away || string.IsNullOrEmpty(f.Home) || !w.Lived(f.Home) || book.CoupleOf(f.Id) != null) return false;
            FamilyPerson p = book.Find(f.Id);
            return p == null || !p.Young;
        }

        /// <summary>
        /// Friends who come to look at each other differently: in each settlement one pair a day at most. When only one of them
        /// does, they ask and are turned down. When two like the same one, the fonder is chosen, and the other takes it hard.
        /// </summary>
        private static void Meet(FamilyBook book, FamilyWorld w, FamilySettings s, Random rng, FamilyNews news)
        {
            foreach (IGrouping<string, FamilyFact> home in w.People.Values.Where(f => Free(book, w, f)).OrderBy(f => f.Id).GroupBy(f => f.Home))
            {
                List<FamilyFact> all = home.ToList();
                var pairs = new List<KeyValuePair<FamilyFact, FamilyFact>>();
                foreach (FamilyFact x in all)
                    foreach (FamilyFact y in all)
                        if (x.Id < y.Id && FamilyRules.MayPair(x.Male, y.Male, s.AnyPair) && x.Bond(y.Id) >= s.CourtBond && y.Bond(x.Id) >= s.CourtBond
                            && !book.Kin(x.Id, y.Id) && !book.Refused(x.Id, y.Id, w.Day)) pairs.Add(new KeyValuePair<FamilyFact, FamilyFact>(x, y));
                foreach (KeyValuePair<FamilyFact, FamilyFact> p in pairs.OrderByDescending(p => p.Key.Bond(p.Value.Id) + p.Value.Bond(p.Key.Id)))
                {
                    FamilyFact x = p.Key, y = p.Value;
                    int clash = w.Clash(x, y), match = w.Match(x, y);
                    bool xy = FamilyRules.Fond(x.Id, y.Id, clash, match, w.Day), yx = FamilyRules.Fond(y.Id, x.Id, clash, match, w.Day);
                    if ((!xy && !yx) || rng.Next(100) >= s.CourtChance) continue;
                    if (xy && yx) { Court(book, x, y, w.Day, s, news); Rivals(book, x, y, pairs, w, s, news); }
                    else
                    {
                        FamilyFact asks = xy ? x : y, no = xy ? y : x;
                        Note(book, asks, w.Day);
                        Note(book, no, w.Day);
                        book.Refuse(asks.Id, no.Id, w.Day + s.RefusalDays);
                        news.Feel(asks.Id, "love", $"turned down by {no.Name}", -s.Quarrelled, 2f);
                        news.Move(asks.Id, no.Id, -6f);
                        news.Say(asks.Home, asks.Id, $"{asks.Name} asked to court {no.Name}, who wants to stay friends", true, false);
                    }
                    break;
                }
            }
        }

        public static FamilyCouple Court(FamilyBook book, FamilyFact a, FamilyFact b, int day, FamilySettings s, FamilyNews news)
        {
            Note(book, a, day);
            Note(book, b, day);
            var c = new FamilyCouple { A = a.Id, B = b.Id, Stage = FamilyCouple.Step.Courting, Since = day };
            book.Couples.Add(c);
            news.Changed = true;
            if (!b.Player) news.Feel(b.Id, "love", $"sweet on {a.Name}", s.Married, 1.5f);
            news.Feel(a.Id, "love", $"sweet on {b.Name}", b.Player ? 4f : s.Married, 1.5f);
            if (!b.Player) news.Say(a.Home, a.Id, $"{a.Name} and {b.Name} are courting");
            return c;
        }

        private static void Rivals(FamilyBook book, FamilyFact x, FamilyFact y, List<KeyValuePair<FamilyFact, FamilyFact>> pairs, FamilyWorld w, FamilySettings s, FamilyNews news)
        {
            foreach (KeyValuePair<FamilyFact, FamilyFact> p in pairs)
            {
                foreach (FamilyFact loved in new[] { x, y })
                {
                    FamilyFact other = p.Key == loved ? p.Value : p.Value == loved ? p.Key : null, chosen = loved == x ? y : x;
                    if (other == null || other == chosen || !FamilyRules.Fond(other.Id, loved.Id, w.Clash(other, loved), w.Match(other, loved), w.Day)) continue;
                    Note(book, other, w.Day);
                    news.Feel(other.Id, "love", $"{loved.Name} chose {chosen.Name}", -s.Quarrelled, 3f);
                    news.Move(other.Id, chosen.Id, -20f);
                    news.Say(other.Home, other.Id, $"{other.Name} had hoped for {loved.Name}, who chose {chosen.Name}", true, false);
                }
            }
        }

        // ---------- what players do ----------

        /// <summary>A player begins to court a villager. The answer when it can't be, or "".</summary>
        public static string StartCourting(FamilyBook book, FamilyFact v, FamilyFact player, int day, FamilySettings s, FamilyNews news)
        {
            if (v == null || player == null || !player.Player || v.Player) return "They aren't here";
            FamilyPerson p = book.Find(v.Id);
            if (p != null && p.Young) return "Still a child"; // never, whatever else holds
            if (!v.Settled || string.IsNullOrEmpty(v.Home)) return "Give them a home first";
            if (v.Away) return "Once they're home again";
            if (!FamilyRules.MayPair(v.Male, player.Male, s.AnyPair)) return "They'd rather be friends";
            FamilyCouple mine = book.CoupleOf(player.Id), theirs = book.CoupleOf(v.Id);
            if (mine != null) return mine.Has(v.Id) ? "" : mine.Stage == FamilyCouple.Step.Married ? "You're married" : $"You're courting {book.NameOf(mine.Other(player.Id))}";
            if (theirs != null) return $"Their heart is with {book.NameOf(theirs.Other(v.Id))}";
            if (book.Refused(v.Id, player.Id, day)) return "They need some time first";
            if (book.Kin(v.Id, player.Id)) return "You're family";
            Court(book, v, player, day, s, news);
            return "";
        }

        public enum Kindness { Gift, Talk, Near, Errand }

        /// <summary>Something kind a player did. True when it counted: gifts, talks and time together count once a day each.</summary>
        public static bool Kind(FamilyBook book, long villager, long player, Kindness what, int day, float factor, FamilySettings s, FamilyNews news)
        {
            FamilyCouple c = book.Between(villager, player);
            if (c == null || book.Find(player)?.Player != true) return false;
            int points;
            switch (what)
            {
                case Kindness.Gift: if (!FamilyRules.Once(ref c.Gift, day)) return false; points = s.GiftPoints; break;
                case Kindness.Talk: if (!FamilyRules.Once(ref c.Talk, day)) return false; points = s.TalkPoints; break;
                case Kindness.Near: if (!FamilyRules.Once(ref c.Near, day)) return false; points = s.NearPoints; break;
                default: points = s.ErrandPoints; break;
            }
            news.Changed = true;
            if (c.Stage == FamilyCouple.Step.Courting) c.Points = Math.Min(999, c.Points + (int)Math.Round(points * factor));
            string who = book.NameOf(player);
            if (what == Kindness.Gift) news.Feel(villager, "gift", $"a gift from {who}", 5f * factor, 1.5f);
            else if (what == Kindness.Near && c.Stage == FamilyCouple.Step.Married) news.Feel(villager, "gift-near", $"time with {who}", 5f, 1.5f);
            return true;
        }

        /// <summary>A player asks a villager to marry them. "" for yes, else the villager's answer; asking too soon costs nothing.</summary>
        public static string Propose(FamilyBook book, long villager, long player, bool own, float mood, int day, FamilySettings s, FamilyNews news)
        {
            FamilyCouple c = book.Between(villager, player);
            string no = FamilyRules.WhyNoYes(c, day, mood, s);
            if (no.Length > 0) return no;
            FamilyPerson v = book.Find(villager);
            if (v == null || v.State != FamilyPerson.Life.Here) return "They aren't here";
            if (v.Out >= 0) return "Once they're home again";
            if (own || !s.Blessing) { Betroth(book, c, day, news); return ""; }
            c.Stage = FamilyCouple.Step.Asking;
            c.Since = c.Next = day;
            news.Changed = true;
            news.Say(v.Home, v.Id, $"{book.NameOf(player)} and {v.Name} ask for your blessing to marry", false);
            return "";
        }

        /// <summary>The blessing given, or not yet.</summary>
        public static bool Bless(FamilyBook book, long id, bool yes, int day, FamilySettings s, FamilyNews news)
        {
            FamilyCouple c = book.CoupleOf(id);
            if (c == null || c.Stage != FamilyCouple.Step.Asking || c.Next > day) return false;
            if (yes) { Betroth(book, c, day, news); return true; }
            c.Next = day + Math.Max(1, s.AskAgain);
            news.Changed = true;
            news.Feel(c.A, "love", "waiting for a blessing", -3f, 1.5f);
            if (book.Find(c.B)?.Player != true) news.Feel(c.B, "love", "waiting for a blessing", -3f, 1.5f);
            return true;
        }

        /// <summary>A player calls their own courting or marriage off.</summary>
        public static bool CallOff(FamilyBook book, long villager, long player, int day, FamilySettings s, FamilyNews news)
        {
            FamilyCouple c = book.Between(villager, player);
            if (c == null || book.Find(player)?.Player != true) return false;
            bool wed = c.Stage == FamilyCouple.Step.Married;
            string home = book.Find(villager)?.Home ?? "";
            End(book, c, day, FamilyCouple.Step.Parted, news, wed ? "a marriage ended" : "a heart broken", -s.Quarrelled * (wed ? 2f : 1f));
            book.Refuse(villager, player, day + s.RefusalDays * (wed ? 3 : 1));
            if (wed) news.Say(home, villager, $"{book.NameOf(player)} and {book.NameOf(villager)} have parted");
            news.Changed = true;
            return true;
        }

        // ---------- weddings ----------

        /// <summary>Their wedding is due: this day or one before it.</summary>
        public static bool WeddingDue(FamilyCouple c, int day) => c != null && c.Stage == FamilyCouple.Step.Betrothed && c.Next <= day;

        /// <summary>One of the two is out on a trip, or was told to go on one: the wedding waits for them.</summary>
        public static bool WeddingWaits(FamilyWorld w, FamilyCouple c)
        {
            bool Going(FamilyFact f) => f != null && (f.Away || f.Called);
            return Going(w.Find(c.A)) || Going(w.Find(c.B));
        }

        /// <summary>The morning after an evening on which nobody gathered them: missed, unless a trip was in the way.</summary>
        public static void WeddingPassed(FamilyBook book, FamilyCouple c, FamilyWorld w, FamilySettings s, FamilyNews news)
        {
            if (!WeddingWaits(w, c)) { WeddingMissed(book, c, w.Day - 1, s, news); return; }
            c.Next = w.Day;
            if (c.Fails < 0) c.Fails = 0; // no longer "at once", if the test command asked for that
            news.Changed = true;
        }

        /// <summary>
        /// An evening went by without it. After a few of those two villagers marry quietly, with no guests; a player has to be
        /// there, so theirs waits. True when they're married now.
        /// </summary>
        public static bool WeddingMissed(FamilyBook book, FamilyCouple c, int day, FamilySettings s, FamilyNews news)
        {
            c.Fails++;
            c.Next = day + 1;
            news.Changed = true;
            if (book.Find(c.B)?.Player == true || c.Fails < Math.Max(1, s.WeddingTries)) return false;
            Wed(book, c, day, s, news, true);
            return true;
        }

        public static void Wed(FamilyBook book, FamilyCouple c, int day, FamilySettings s, FamilyNews news, bool quietly)
        {
            c.Stage = FamilyCouple.Step.Married;
            c.Since = day;
            c.Low = c.Fails = 0;
            c.Quarrel = c.LastChild = -1;
            news.Changed = true;
            FamilyPerson a = book.Find(c.A), b = book.Find(c.B);
            news.Feel(c.A, "love", $"married {b.Name}", s.Married + 7f, 4f);
            if (!b.Player) news.Feel(c.B, "love", $"married {a.Name}", s.Married + 7f, 4f);
            if (!b.Player) news.Move(c.A, c.B, 15f);
            news.Say(a.Home, a.Id, quietly ? $"{a.Name} and {b.Name} married quietly" : $"{a.Name} and {b.Name} are married");
        }

        // ---------- children ----------

        /// <summary>A married couple may be blessed with a child once everything a child needs is there. c.Why says what's missing.</summary>
        private static void Blessed(FamilyBook book, FamilyCouple c, FamilyFact fa, FamilyFact fb, FamilyWorld w, FamilySettings s, Random rng, FamilyNews news)
        {
            FamilyPerson a = book.Find(c.A), b = book.Find(c.B);
            c.Why = WhyNoChild(book, c, fa, fb, w, s);
            if (c.Why.Length > 0 || rng.Next(100) >= s.ChildChance) return;
            Birth(book, c, fa, fb, w, s, rng, news);
        }

        public static string WhyNoChild(FamilyBook book, FamilyCouple c, FamilyFact fa, FamilyFact fb, FamilyWorld w, FamilySettings s)
        {
            FamilyPerson a = book.Find(c.A), b = book.Find(c.B);
            if (!s.Children || a.Male == b.Male) return "none"; // no word of it in their window
            if (w.Day - c.Since < s.ChildAfter) return "Newly wed";
            if (c.LastChild >= 0 && w.Day - c.LastChild < s.ChildGap) return "Their youngest is small";
            if (book.ChildrenOf(c.A).Count(x => x.UnderAge && x.Home == a.Home) >= s.PerCouple) return "Their home is full";
            if (book.YoungAt(a.Home).Count >= s.PerHome) return "The settlement has enough children";
            if (book.People.Values.Count(x => x.UnderAge) >= s.PerWorld) return "The world has enough children";
            if (fa.House == 0L || (!b.Player && fb.House == 0L)) return "Needs a bed in a House";
            if (!b.Player && fa.House != fb.House) return "Needs a House together";
            if (!w.Homes.TryGetValue(a.Home, out HomeFact h) || h.FreeBeds <= 0) return "Needs a free bed in a House";
            if (!b.Player && Math.Min(fa.Bond(fb.Id), fb.Bond(fa.Id)) < 40f) return "Not close enough now";
            if (b.Player && w.Day - c.Near > 2) return "Spend time with them";
            if (c.Quarrel >= 0) return "They've quarrelled";
            if ((fa.Mood >= 0f && fa.Mood < 35f) || (fb != null && fb.Mood >= 0f && fb.Mood < 35f)) return "They're unhappy";
            return "";
        }

        /// <summary>Null when it can't be: they aren't a man and a woman, or the world has no id for the child.</summary>
        public static FamilyPerson Birth(FamilyBook book, FamilyCouple c, FamilyFact fa, FamilyFact fb, FamilyWorld w, FamilySettings s, Random rng, FamilyNews news)
        {
            FamilyPerson a = book.Find(c.A), b = book.Find(c.B);
            if (a == null || b == null || a.Male == b.Male || c.Stage != FamilyCouple.Step.Married) return null;
            fb = fb ?? new FamilyFact { Id = b.Id, Name = b.Name, Male = b.Male, Player = b.Player, Hair = b.Hair, Beard = b.Beard, Skin = b.Skin, HairColor = b.HairColor }; // a player who's away: as they last looked
            FamilyFact mum = a.Male ? fb : fa, dad = a.Male ? fa : fb;
            long id = w.NewId();
            if (id == 0L || book.Find(id) != null) return null;
            bool male = rng.Next(2) == 0;
            FamilyFact trade = c.B == b.Id && b.Player ? fa : rng.Next(2) == 0 ? mum : dad;
            var child = new FamilyPerson
            {
                Id = id, Male = male, Name = w.NewName(male, a.Home), State = FamilyPerson.Life.Child, Home = a.Home, Owner = a.Owner,
                Mother = mum.Id, Father = dad.Id, Born = w.Day, Since = w.Day,
                Skin = FamilyRules.Mix(mum.Skin, dad.Skin, rng), HairColor = FamilyRules.Mix(mum.HairColor, dad.HairColor, rng),
                Hair = rng.Next(2) == 0 ? mum.Hair : dad.Hair, Beard = male ? dad.Beard : "",
                Traits = FamilyRules.JoinNumbers(FamilyRules.Traits(mum.Traits, dad.Traits, w.TraitCount, w.AllTraits, w.Opposite, rng)),
                Trade = trade.Trade,
            };
            book.People[id] = child;
            c.LastChild = w.Day;
            c.Children++;
            c.Why = "";
            news.Changed = true;
            foreach (FamilyPerson parent in new[] { a, b })
                if (!parent.Player) news.Feel(parent.Id, "child", $"blessed with {child.Name}", 12f, 5f);
            news.Say(a.Home, id, $"{a.Name} and {b.Name} are blessed with a child, {child.Name}");
            return child;
        }

        /// <summary>A day of every child's life. Only a day with a meal counts toward growing up; babies are fed by their parents.</summary>
        private static void Children(FamilyBook book, FamilyWorld w, FamilySettings s, FamilyNews news)
        {
            foreach (FamilyPerson p in book.People.Values.Where(x => x.UnderAge).OrderBy(x => x.Id).ToList())
            {
                Follow(book, p);
                if (!w.Lived(p.Home)) continue; // nobody there today: nothing is lost
                FamilyRules.Stage was = FamilyRules.StageOf(p.Age, s.ChildDays);
                if (was != FamilyRules.Stage.Baby && !w.Homes[p.Home].Fed.Contains(p.Id))
                {
                    p.Hungry++;
                    foreach (long parent in new[] { p.Mother, p.Father })
                        if (book.Find(parent) is FamilyPerson at && !at.Player && at.Out < 0) news.Feel(parent, "child-hungry", $"no food for {p.Name}", -8f, 1.2f);
                    if (p.Hungry == 1) news.Say(p.Home, p.Id, $"{p.Name} had no meal today", false);
                    continue;
                }
                p.Hungry = 0;
                p.Age += 1f;
                FamilyRules.Stage now = FamilyRules.StageOf(p.Age, s.ChildDays);
                if (now == was) continue;
                if (now == FamilyRules.Stage.Little) news.Say(p.Home, p.Id, $"{p.Name} is running about now", false);
                else if (now == FamilyRules.Stage.Youth) news.Say(p.Home, p.Id, $"{p.Name} is old enough to learn a trade", false);
                else if (now == FamilyRules.Stage.Grown)
                {
                    p.State = FamilyPerson.Life.Grown;
                    p.Since = w.Day;
                }
            }
        }

        /// <summary>A child lives where their mother does, or their father. While both are elsewhere they go with one of them.</summary>
        private static void Follow(FamilyBook book, FamilyPerson child)
        {
            FamilyPerson mum = book.Find(child.Mother), dad = book.Find(child.Father);
            bool There(FamilyPerson p) => p != null && !p.Player && p.State == FamilyPerson.Life.Here && p.Home.Length > 0;
            if ((There(mum) && mum.Home == child.Home) || (There(dad) && dad.Home == child.Home)) return;
            FamilyPerson with = There(mum) ? mum : There(dad) ? dad : null;
            if (with == null) return;
            child.Home = with.Home;
            child.Owner = with.Owner;
        }

        /// <summary>A grown child took their place among the workers.</summary>
        public static void Joined(FamilyBook book, FamilyPerson p, int day, FamilyNews news)
        {
            p.State = FamilyPerson.Life.Here;
            p.Since = day;
            p.Missing = 0;
            news.Changed = true;
            foreach (long parent in new[] { p.Mother, p.Father })
                if (book.Find(parent)?.Player == false) news.Feel(parent, "child", $"proud of {p.Name}", 10f, 4f);
            news.Say(p.Home, p.Id, $"{p.Name}, {(p.Male ? "son" : "daughter")} of {book.NameOf(p.Father)} and {book.NameOf(p.Mother)}, is grown and takes up work");
        }
    }
}
