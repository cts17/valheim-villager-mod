using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Villagers
{
    /// <summary>One person in the family book: a villager, a child, or a player who courts or has married one.</summary>
    internal sealed class FamilyPerson
    {
        /// <summary>Child: under age. Grown: of age, but their settlement has no place for them yet. Gone: left for good.</summary>
        public enum Life { Here, Fallen, Gone, Child, Grown }

        public long Id;
        public string Name = "";
        public bool Male, Player;
        public Life State;
        /// <summary>Their settlement: its stone's place as a word (FamilyRules.HomeKey). Empty for none.</summary>
        public string Home = "";
        public long Owner;
        public long Mother, Father;
        /// <summary>The family day they were born, or were first seen on.</summary>
        public int Born;
        /// <summary>The day their State last changed.</summary>
        public int Since;
        /// <summary>Days in a row nobody could find them.</summary>
        public int Missing;
        /// <summary>The day they left on a trip (a work camp, a ship), or -1 at home.</summary>
        public int Out = -1;

        // children
        public float Age;       // days they've grown; a hungry day adds none
        public int Hungry;      // hungry days in a row
        public string Hair = "", Beard = "", Skin = "", HairColor = "", Traits = "";
        public int Trade = -1;  // the job they're learning
        public bool Told;       // their settlement heard that there's no place for them

        public bool UnderAge => State == Life.Child;
        public bool Young => State == Life.Child || State == Life.Grown;
    }

    /// <summary>Two people: from courting to married, and what became of it.</summary>
    internal sealed class FamilyCouple
    {
        /// <summary>Asking: they'd like a blessing. Betrothed: the wedding is on the evening of day Next, or the first one after.</summary>
        public enum Step { Courting, Asking, Betrothed, Married, Parted, Widowed }

        public long A, B; // B is the player, when one of them is
        public Step Stage;
        public int Since;         // the day this stage began
        public int Next;          // Asking: when they ask (again). Betrothed: the wedding's day
        public int Low;           // days in a row their marriage went badly
        public int Quarrel = -1;  // the day of a quarrel they haven't made up yet
        public int Fails;         // weddings that nobody came to
        public int LastChild = -1;
        public int Children;
        // a player courting
        public int Points, Gift = -1, Talk = -1, Near = -1;
        /// <summary>Why they have no child on the way, in a few words, for their window.</summary>
        public string Why = "";

        public bool Living => Stage != Step.Parted && Stage != Step.Widowed;
        public bool Has(long id) => A == id || B == id;
        public long Other(long id) => A == id ? B : A;
    }

    /// <summary>Someone who was turned down, or fell out: they don't ask the same person again before that day.</summary>
    internal struct FamilyRefusal { public long A, B; public int Until; }

    /// <summary>
    /// Everybody's family: who is whose child, who courts or has married whom. One book for the whole world, kept and changed by
    /// the server only and sent to every game as text. No game in here, so the tests can run it.
    /// </summary>
    internal sealed class FamilyBook
    {
        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        public readonly Dictionary<long, FamilyPerson> People = new Dictionary<long, FamilyPerson>();
        public readonly List<FamilyCouple> Couples = new List<FamilyCouple>();
        public readonly List<FamilyRefusal> Refusals = new List<FamilyRefusal>();
        /// <summary>The last family day that was lived through.</summary>
        public int Day = -1;
        /// <summary>Days added to the world's own, by the test command.</summary>
        public int Ahead;
        /// <summary>The wedding going on now: whose (A of the couple), where, and the world second it began. 0 for none.</summary>
        public long Wedding, WeddingAt;
        public float WedX, WedY, WedZ;

        // ---------- reading ----------

        public FamilyPerson Find(long id) => id != 0L && People.TryGetValue(id, out FamilyPerson p) ? p : null;
        public string NameOf(long id) => Find(id)?.Name ?? "someone";

        /// <summary>The one they court, are promised to or are married to, or null.</summary>
        public FamilyCouple CoupleOf(long id)
        {
            if (id == 0L) return null;
            foreach (FamilyCouple c in Couples) if (c.Living && c.Has(id)) return c;
            return null;
        }

        public FamilyCouple Between(long a, long b)
        {
            foreach (FamilyCouple c in Couples) if (c.Living && c.Has(a) && c.Has(b)) return c;
            return null;
        }

        /// <summary>Their husband or wife, or 0.</summary>
        public long SpouseOf(long id)
        {
            FamilyCouple c = CoupleOf(id);
            return c != null && c.Stage == FamilyCouple.Step.Married ? c.Other(id) : 0L;
        }

        /// <summary>Oldest first.</summary>
        public List<FamilyPerson> ChildrenOf(long id) =>
            id == 0L ? new List<FamilyPerson>() : People.Values.Where(p => p.Mother == id || p.Father == id).OrderBy(p => p.Born).ThenBy(p => p.Id).ToList();

        public List<FamilyPerson> YoungAt(string home) => People.Values.Where(p => p.UnderAge && p.Home == home).OrderBy(p => p.Born).ThenBy(p => p.Id).ToList();

        public List<FamilyPerson> SiblingsOf(long id)
        {
            FamilyPerson me = Find(id);
            if (me == null) return new List<FamilyPerson>();
            return People.Values.Where(p => p != me && ((me.Mother != 0L && p.Mother == me.Mother) || (me.Father != 0L && p.Father == me.Father))).OrderBy(p => p.Born).ToList();
        }

        /// <summary>Too close to marry: parents and grandparents, and anyone with a parent or grandparent of theirs (cousins included).</summary>
        public bool Kin(long a, long b)
        {
            if (a == b) return true;
            HashSet<long> up = Line(a);
            up.IntersectWith(Line(b));
            return up.Count > 0;
        }

        private HashSet<long> Line(long id)
        {
            var set = new HashSet<long> { id };
            var last = new List<long> { id };
            for (int up = 0; up < 2; up++)
            {
                var next = new List<long>();
                foreach (long x in last)
                {
                    FamilyPerson p = Find(x);
                    if (p == null) continue;
                    if (p.Mother != 0L) next.Add(p.Mother);
                    if (p.Father != 0L) next.Add(p.Father);
                }
                foreach (long x in next) set.Add(x);
                last = next;
            }
            return set;
        }

        public bool Refused(long a, long b, int day)
        {
            foreach (FamilyRefusal r in Refusals) if (r.Until > day && ((r.A == a && r.B == b) || (r.A == b && r.B == a))) return true;
            return false;
        }

        public void Refuse(long a, long b, int until)
        {
            Refusals.RemoveAll(r => (r.A == a && r.B == b) || (r.A == b && r.B == a));
            Refusals.Add(new FamilyRefusal { A = a, B = b, Until = until });
        }

        /// <summary>
        /// Drops what nobody will ask about again: refusals that are over, and people who left for good or whom the book only
        /// noted down, with no partner, child or parent left in it.
        /// </summary>
        public void Tidy(int day)
        {
            Refusals.RemoveAll(r => r.Until <= day || Find(r.A) == null || Find(r.B) == null);
            Couples.RemoveAll(c => !c.Living && Away(c.A) && Away(c.B));
            var needed = new HashSet<long>();
            foreach (FamilyCouple c in Couples) { needed.Add(c.A); needed.Add(c.B); }
            foreach (FamilyRefusal r in Refusals) { needed.Add(r.A); needed.Add(r.B); }
            foreach (FamilyPerson p in People.Values)
            {
                if (p.State == FamilyPerson.Life.Gone) continue;
                foreach (long x in Line(p.Id)) if (x != p.Id) needed.Add(x);
            }
            foreach (long id in People.Values.Where(p => !needed.Contains(p.Id) && !p.Young && p.Mother == 0L && p.Father == 0L).Select(p => p.Id).ToList()) People.Remove(id);
            foreach (long id in People.Values.Where(p => !needed.Contains(p.Id) && p.State == FamilyPerson.Life.Gone).Select(p => p.Id).ToList()) People.Remove(id);
        }

        private bool Away(long id) { FamilyPerson p = Find(id); return p == null || p.State == FamilyPerson.Life.Gone; }

        // ---------- as text ----------

        /// <summary>The first word of the text. A book from a newer version than this isn't read.</summary>
        private const string Head = "families1";

        public string Write()
        {
            var sb = new StringBuilder(Head);
            void Line(params object[] f)
            {
                sb.Append('\n');
                for (int i = 0; i < f.Length; i++)
                {
                    if (i > 0) sb.Append('|');
                    object x = f[i];
                    sb.Append(x is bool b ? (b ? "1" : "0") : x is float n ? n.ToString("0.###", CI) : x is string s ? Clean(s) : Convert.ToString(x, CI));
                }
            }
            Line("d", Day, Ahead, Wedding, WeddingAt, WedX, WedY, WedZ);
            foreach (FamilyPerson p in People.Values.OrderBy(x => x.Id))
                Line("p", p.Id, p.Name, p.Male, p.Player, (int)p.State, p.Home, p.Owner, p.Mother, p.Father, p.Born, p.Since, p.Missing,
                    p.Age, p.Hungry, p.Hair, p.Beard, p.Skin, p.HairColor, p.Traits, p.Trade, p.Told, p.Out);
            foreach (FamilyCouple c in Couples)
                Line("c", c.A, c.B, (int)c.Stage, c.Since, c.Next, c.Low, c.Quarrel, c.Fails, c.LastChild, c.Children, c.Points, c.Gift, c.Talk, c.Near, c.Why);
            foreach (FamilyRefusal r in Refusals) Line("r", r.A, r.B, r.Until);
            return sb.ToString();
        }

        /// <summary>Null when it isn't a book this version can read. A line it can't make out is left out, never the whole book.</summary>
        public static FamilyBook Read(string text)
        {
            if (text == null) return null;
            string[] lines = text.Split('\n');
            if (lines[0].Trim() != Head) return null;
            var book = new FamilyBook();
            for (int i = 1; i < lines.Length; i++)
            {
                string[] f = lines[i].TrimEnd('\r').Split('|');
                try
                {
                    int at = 1;
                    string S() => at < f.Length ? f[at++] : "";
                    long L() => long.Parse(S(), CI);
                    int I() => int.Parse(S(), CI);
                    float F() => float.Parse(S(), NumberStyles.Float, CI);
                    bool B() => S() == "1";
                    if (f[0] == "d")
                    {
                        book.Day = I(); book.Ahead = I(); book.Wedding = L(); book.WeddingAt = L(); book.WedX = F(); book.WedY = F(); book.WedZ = F();
                    }
                    else if (f[0] == "p")
                    {
                        var p = new FamilyPerson
                        {
                            Id = L(), Name = S(), Male = B(), Player = B(), State = (FamilyPerson.Life)I(), Home = S(), Owner = L(), Mother = L(), Father = L(),
                            Born = I(), Since = I(), Missing = I(), Age = F(), Hungry = I(), Hair = S(), Beard = S(), Skin = S(), HairColor = S(), Traits = S(),
                            Trade = I(), Told = B(), Out = at < f.Length ? I() : -1, // books from before trips don't say
                        };
                        if (p.Id != 0L) book.People[p.Id] = p;
                    }
                    else if (f[0] == "c")
                    {
                        var c = new FamilyCouple
                        {
                            A = L(), B = L(), Stage = (FamilyCouple.Step)I(), Since = I(), Next = I(), Low = I(), Quarrel = I(), Fails = I(), LastChild = I(),
                            Children = I(), Points = I(), Gift = I(), Talk = I(), Near = I(), Why = S(),
                        };
                        if (c.A != 0L && c.B != 0L) book.Couples.Add(c);
                    }
                    else if (f[0] == "r") book.Refusals.Add(new FamilyRefusal { A = L(), B = L(), Until = I() });
                }
                catch (FormatException) { }
                catch (OverflowException) { }
            }
            return book;
        }

        private static string Clean(string s) => (s ?? "").Replace("|", " ").Replace("\n", " ").Replace("\r", " ");
    }
}
