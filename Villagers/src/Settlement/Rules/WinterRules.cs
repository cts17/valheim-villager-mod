using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Villagers
{
    /// <summary>
    /// What a winter does to a settlement's people. Every winter morning each house somebody sleeps in burns firewood; a house
    /// with a fire and its wood is warm. A day spent mostly cold adds a point of hardship, a day spent mostly hungry another;
    /// a good day takes one away. At Sick points somebody falls ill, at Death points they die, at most so many a day.
    ///
    /// Only days that were lived count: the settlement ran for a good part of the day while one of the people whose villagers
    /// live there was in the world. No game in here, so the tests can run it.
    /// </summary>
    internal static class WinterRules
    {
        /// <summary>The points a day can add at most: hungry and cold.</summary>
        public const int Worst = 2;

        public struct Amounts
        {
            /// <summary>Points at which somebody falls ill, and at which they die.</summary>
            public int Sick, Death;
            public bool Deaths;
            /// <summary>The most who die in one settlement on one day.</summary>
            public int DeathsADay;
            /// <summary>Looks a day needs before it counts, one for each minute.</summary>
            public int LeastLooks;

            /// <summary>The settings as they can be used: nobody dies before a day of being ill and warned about it.</summary>
            public static Amounts Of(int sick, int death, bool deaths, int aDay, double daySeconds)
            {
                sick = Math.Max(1, Math.Min(20, sick));
                return new Amounts
                {
                    Sick = sick, Death = Math.Max(sick + Worst, Math.Min(60, death)), Deaths = deaths && aDay > 0, DeathsADay = Math.Max(0, aDay),
                    LeastLooks = Math.Max(1, (int)Math.Round(daySeconds / 60.0 / 3.0)),
                };
            }
        }

        // ---------- what a settlement keeps ----------

        /// <summary>One villager's winter.</summary>
        public sealed class Body
        {
            public long Id;
            /// <summary>Hardship so far, and what the last day that counted added.</summary>
            public int Points, Gain;
            /// <summary>Looks at them today, and at how many of those they were hungry or cold.</summary>
            public int Seen, Hungry, Cold;
            /// <summary>What it was on the last day that counted.</summary>
            public bool WasHungry, WasCold;
        }

        /// <summary>A settlement's book for the winter, kept on its stone.</summary>
        public sealed class Book
        {
            /// <summary>The world day the settlement first had a winter to look forward to.</summary>
            public int First = -1;
            /// <summary>The world day the counts below are for, and whether it was a winter's day that counts.</summary>
            public int Day = -1;
            public bool Winter;
            /// <summary>Looks today with the settlement running and one of its people in the world.</summary>
            public int Lived;
            /// <summary>The wood each house has burned today, by the house's place.</summary>
            public readonly Dictionary<string, int> Burnt = new Dictionary<string, int>();
            public readonly List<Body> Bodies = new List<Body>();
            /// <summary>The last day its people were told what the stores still lack.</summary>
            public int Told = -1;

            public Body Of(long id) { foreach (Body b in Bodies) if (b.Id == id) return b; return null; }

            private Body Make(long id)
            {
                Body b = Of(id);
                if (b == null) Bodies.Add(b = new Body { Id = id });
                return b;
            }

            /// <summary>One look at somebody at home, on a winter's day that counts.</summary>
            public void See(long id, bool hungry, bool cold)
            {
                Body b = Make(id);
                b.Seen++;
                if (hungry) b.Hungry++;
                if (cold) b.Cold++;
            }

            public void Set(long id, int points) => Make(id).Points = Math.Max(0, points);

            // ---------- as text ----------

            public string Write()
            {
                var sb = new StringBuilder("1;");
                void N(int n) => sb.Append(n.ToString(CultureInfo.InvariantCulture));
                N(First); sb.Append(';'); N(Day); sb.Append(';'); N(Winter ? 1 : 0); sb.Append(';'); N(Lived); sb.Append(';'); N(Told); sb.Append(';');
                sb.Append(string.Join(",", Burnt.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + "=" + k.Value.ToString(CultureInfo.InvariantCulture)).ToArray())).Append(';');
                sb.Append(string.Join(",", Bodies.Select(b => string.Join(":", new[] { b.Id, b.Points, b.Gain, b.Seen, b.Hungry, b.Cold, b.WasHungry ? 1 : 0, b.WasCold ? 1 : 0 }
                    .Select(x => x.ToString(CultureInfo.InvariantCulture)).ToArray())).ToArray()));
                return sb.ToString();
            }

            /// <summary>A book from its text. Anything that can't be read is left out: at worst somebody's hardship starts over.</summary>
            public static Book Read(string text)
            {
                var k = new Book();
                string[] f = (text ?? "").Split(';');
                if (f.Length < 8 || f[0] != "1") return k;
                int I(string s, int none) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : none;
                k.First = I(f[1], -1);
                k.Day = I(f[2], -1);
                k.Winter = f[3] == "1";
                k.Lived = Math.Max(0, I(f[4], 0));
                k.Told = I(f[5], -1);
                foreach (string p in f[6].Split(','))
                {
                    int eq = p.LastIndexOf('=');
                    if (eq > 0) k.Burnt[p.Substring(0, eq)] = Math.Max(0, I(p.Substring(eq + 1), 0));
                }
                foreach (string p in f[7].Split(','))
                {
                    string[] b = p.Split(':');
                    if (b.Length < 8 || !long.TryParse(b[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) || k.Of(id) != null) continue;
                    k.Bodies.Add(new Body
                    {
                        Id = id, Points = Math.Max(0, I(b[1], 0)), Gain = Math.Max(0, I(b[2], 0)), Seen = Math.Max(0, I(b[3], 0)),
                        Hungry = Math.Max(0, I(b[4], 0)), Cold = Math.Max(0, I(b[5], 0)), WasHungry = b[6] == "1", WasCold = b[7] == "1",
                    });
                }
                return k;
            }
        }

        // ---------- the first winter ----------

        /// <summary>
        /// The winter that began on this day harms nobody: the settlement, or the setting, wasn't there long enough before it to
        /// stock up. A short fall asks for less.
        /// </summary>
        public static bool Spared(int first, int began, int fall) => first < 0 || began - first < Notice(fall);

        public static int Notice(int fall) => Math.Max(1, Math.Min(5, fall / 2));

        // ---------- a morning ----------

        /// <summary>What the day that's over did.</summary>
        public sealed class Verdict
        {
            /// <summary>It was a winter's day somebody lived there for.</summary>
            public bool Counted;
            /// <summary>Who was there, how many of them suffered, were hungry, were cold.</summary>
            public int People, Suffered, Hungry, Cold;
            /// <summary>Who dies this morning.</summary>
            public readonly List<Body> Dies = new List<Body>();
            /// <summary>Who just fell ill, and who is worse off than ill.</summary>
            public readonly List<Body> Fell = new List<Body>(), Worse = new List<Body>();
            /// <summary>1 for a good day, -1 for a bad one: a third or more suffered.</summary>
            public int Good => !Counted || People == 0 ? 0 : Suffered == 0 ? 1 : Suffered * 3 >= People ? -1 : 0;
        }

        public static bool IsSick(int points, Amounts a) => points >= a.Sick;

        /// <summary>Too ill to work at all: two bad days, or fewer, from death.</summary>
        public static bool IsGrave(int points, Amounts a) => points >= a.Sick && points >= a.Death - Worst;

        /// <summary>Days like the last one they have left, 1 when the next one ends it. 0 when they aren't getting worse.</summary>
        public static int DaysLeft(int points, int gain, Amounts a) =>
            !a.Deaths || gain <= 0 || points < a.Sick ? 0 : Math.Max(1, (a.Death - points + gain - 1) / gain);

        /// <summary>
        /// Closes the day the book is on and opens this one. winter: today is a winter's day that counts. care: somebody at home
        /// looks after the sick, who then mend twice as fast.
        /// </summary>
        public static Verdict Turn(Book k, int today, bool winter, bool care, Amounts a)
        {
            var v = new Verdict();
            if (k.Day == today) { k.Winter = winter; return v; } // the setting or the season moved during the day
            bool onward = k.Day >= 0 && today > k.Day;
            if (onward && k.Winter && k.Lived >= a.LeastLooks)
            {
                v.Counted = true;
                var dying = new List<Body>();
                foreach (Body b in k.Bodies)
                {
                    int was = b.Points;
                    bool here = b.Seen > 0 && b.Seen * 4 >= k.Lived;
                    b.WasHungry = here && b.Hungry * 2 > b.Seen;
                    b.WasCold = here && b.Cold * 2 > b.Seen;
                    b.Gain = (b.WasHungry ? 1 : 0) + (b.WasCold ? 1 : 0);
                    if (here) v.People++;
                    if (b.WasHungry) v.Hungry++;
                    if (b.WasCold) v.Cold++;
                    if (b.Gain == 0) { b.Points = Math.Max(0, was - (care ? 2 : 1)); continue; }
                    v.Suffered++;
                    b.Points = Math.Min(a.Deaths ? a.Death : a.Death - 1, was + b.Gain);
                    if (a.Deaths && b.Points >= a.Death && IsGrave(was, a)) dying.Add(b);
                    else if (!IsSick(was, a) && IsSick(b.Points, a)) v.Fell.Add(b);
                    else if (IsSick(b.Points, a)) v.Worse.Add(b);
                }
                dying = dying.OrderByDescending(b => b.Gain).ThenBy(b => b.Id).ToList();
                for (int i = 0; i < dying.Count; i++) (i < a.DeathsADay ? v.Dies : v.Worse).Add(dying[i]);
            }
            else if (onward && !k.Winter)
            {
                foreach (Body b in k.Bodies) { b.Gain = 0; b.WasHungry = b.WasCold = false; b.Points = Math.Max(0, b.Points - 2); }
            }
            k.Day = today;
            k.Winter = winter;
            k.Lived = 0;
            k.Burnt.Clear();
            foreach (Body b in k.Bodies) b.Seen = b.Hungry = b.Cold = 0;
            k.Bodies.RemoveAll(b => b.Points <= 0);
            return v;
        }

        // ---------- the stores ----------

        /// <summary>Firewood until winter's end: today's too when it isn't burned yet.</summary>
        public static int WoodFor(int houses, int each, int days) => Math.Max(0, houses) * Math.Max(0, each) * Math.Max(0, days);

        /// <summary>
        /// The wood to take for a house now. All of what's still missing has to be there: a few logs would be gone and the house
        /// cold all the same.
        /// </summary>
        public static int ToBurn(int each, int burnt, int spare)
        {
            int need = each - burnt;
            return need > 0 && spare >= need ? need : 0;
        }
    }
}
