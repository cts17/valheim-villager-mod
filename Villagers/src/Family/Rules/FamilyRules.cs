using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Villagers
{
    /// <summary>The settings of the family section, as plain numbers.</summary>
    internal sealed class FamilySettings
    {
        public bool Children = true, Blessing = true;
        /// <summary>Any two may marry. Off: a man and a woman. Only a man and a woman have children either way.</summary>
        public bool AnyPair;

        public int CourtBond = 60;      // how fond both must be
        public int CourtChance = 35;    // percent a day, for a pair who are
        public int SweetDays = 6;       // courting before they ask to marry
        public int AskAgain = 5;        // days after "not yet"
        public int RefusalDays = 10;    // before asking the same person again
        public int WeddingTries = 3;    // evenings nobody came, and then they marry quietly

        public int QuarrelChance = 5;   // percent a day; each clash of traits adds as much again
        public int PartDays = 4;        // bad days in a row before they part; 0 for never
        public int GriefDays = 20;      // before a widow or widower may court again

        public int CourtNeeds = 80, CourtDays = 5, GiftPoints = 12, TalkPoints = 5, NearPoints = 5, ErrandPoints = 20; // a player courting

        public int ChildAfter = 8;      // days married
        public int ChildChance = 35;    // percent a day, once all is ready
        public int ChildGap = 15;       // days between two children
        public int PerCouple = 3, PerHome = 4, PerWorld = 12; // under age
        public int ChildDays = 40;      // from birth to grown
        public int LevelShare = 50;     // percent of the parent's level a child starts with

        public float Married = 8f, Apart = -6f, Grief = 20f, Quarrelled = 8f; // happiness
    }

    /// <summary>The arithmetic of families. No game in here, so the tests can run it.</summary>
    internal static class FamilyRules
    {
        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        /// <summary>A settlement's stone as a word: its place, to the metre.</summary>
        public static string HomeKey(float x, float z) => ((int)Math.Round(x)).ToString(CI) + "," + ((int)Math.Round(z)).ToString(CI);

        // ---------- who with whom ----------

        /// <summary>A number from 0 to 99 that's always the same for these two, in this order, in this stretch of days.</summary>
        internal static int Roll(long me, long other, int part)
        {
            ulong h = 14695981039346656037UL;
            void Add(ulong x) { h = (h ^ x) * 1099511628211UL; h ^= h >> 29; }
            Add((ulong)me); Add((ulong)other); Add((ulong)(part + 7)); Add((ulong)me >> 32);
            return (int)(h % 100UL);
        }

        /// <summary>The days a heart stays as it is. After that a friend may come to look different.</summary>
        private const int HeartDays = 40;

        /// <summary>
        /// Whether one of two good friends would like to be more to the other. It isn't always returned. Traits that clash make
        /// it unlikely, ones that match make it likely.
        /// </summary>
        public static bool Fond(long me, long other, int clash, int match, int day) =>
            Roll(me, other, Math.Max(0, day) / HeartDays) < Math.Min(95, Math.Max(5, 60 + 12 * match - 22 * clash));

        public static bool MayPair(bool maleA, bool maleB, bool anyPair) => anyPair || maleA != maleB;

        // ---------- a player courting ----------

        /// <summary>Points for something done today, which counts once a day each.</summary>
        public static bool Once(ref int last, int day)
        {
            if (last == day) return false;
            last = day;
            return true;
        }

        /// <summary>What stands in the way of a yes, or "" for a yes. mood: under 0 when needs are off.</summary>
        public static string WhyNoYes(FamilyCouple c, int day, float mood, FamilySettings s)
        {
            if (c == null || c.Stage != FamilyCouple.Step.Courting) return "You aren't courting";
            if (c.Points < s.CourtNeeds) return "Wants to know you better";
            if (day - c.Since < s.CourtDays) return "Says it's too soon";
            if (mood >= 0f && mood < 35f) return "Too unhappy here to think of it";
            return "";
        }

        // ---------- marriage ----------

        /// <summary>Percent chance of a quarrel today.</summary>
        public static int QuarrelToday(int clash, float moodA, float moodB, bool apart, FamilySettings s)
        {
            if (s.QuarrelChance <= 0) return 0;
            int n = s.QuarrelChance * (1 + clash);
            if ((moodA >= 0f && moodA < 35f) || (moodB >= 0f && moodB < 35f)) n += s.QuarrelChance;
            if (apart) n += s.QuarrelChance;
            return Math.Min(60, n);
        }

        // ---------- children ----------

        public enum Stage { Baby, Little, Youth, Grown }

        /// <summary>A baby for the first 15% of the way, a youth from half of it.</summary>
        public static Stage StageOf(float age, int days)
        {
            float f = age / Math.Max(1, days);
            return f >= 1f ? Stage.Grown : f >= 0.5f ? Stage.Youth : f >= 0.15f ? Stage.Little : Stage.Baby;
        }

        /// <summary>How tall they are next to a grown villager.</summary>
        public static float Size(float age, int days)
        {
            float f = Math.Min(1f, Math.Max(0f, age / Math.Max(1, days)));
            return f <= 0.15f ? 0.5f : 0.5f + 0.45f * (f - 0.15f) / 0.85f;
        }

        /// <summary>How big their head is for that body: a child's is larger.</summary>
        public static float Head(float size) => 1f + (1f - Math.Min(1f, Math.Max(0.4f, size))) * 0.55f;

        /// <summary>The level a grown child starts with: a share of the parent's whose trade they learned, never over the cap.</summary>
        public static int StartLevel(int parent, int share, int cap) => Math.Max(1, Math.Min(Math.Max(1, cap), (int)Math.Round(parent * share / 100.0)));

        // ---------- what a child has from its parents ----------

        /// <summary>One trait of each parent and the rest their own. Never two alike, nor two opposites.</summary>
        public static List<int> Traits(IList<int> mother, IList<int> father, int count, int all, Func<int, int, bool> opposite, Random rng)
        {
            var got = new List<int>();
            bool Fits(int t) => t >= 0 && t < all && !got.Contains(t) && !got.Any(g => opposite(g, t));
            void From(IList<int> pool)
            {
                List<int> can = (pool ?? new List<int>()).Where(Fits).ToList();
                if (can.Count > 0 && got.Count < count) got.Add(can[rng.Next(can.Count)]);
            }
            bool her = rng.Next(2) == 0;
            From(her ? mother : father);
            From(her ? father : mother);
            var any = Enumerable.Range(0, Math.Max(0, all)).ToList();
            while (got.Count < count)
            {
                int had = got.Count;
                From(any);
                if (got.Count == had) break;
            }
            got.Sort();
            return got;
        }

        public static string JoinNumbers(IEnumerable<int> list) => string.Join(",", list.Select(t => t.ToString(CI)).ToArray());

        public static List<int> SplitNumbers(string s)
        {
            var list = new List<int>();
            foreach (string part in (s ?? "").Split(',')) if (int.TryParse(part, NumberStyles.Integer, CI, out int n)) list.Add(n);
            return list;
        }

        public static string Colour(float r, float g, float b) => r.ToString("0.###", CI) + "," + g.ToString("0.###", CI) + "," + b.ToString("0.###", CI);

        public static float[] Colour(string s)
        {
            string[] p = (s ?? "").Split(',');
            var c = new[] { 1f, 1f, 1f };
            for (int i = 0; i < 3 && i < p.Length; i++) if (float.TryParse(p[i], NumberStyles.Float, CI, out float n) && !float.IsNaN(n)) c[i] = Math.Min(2f, Math.Max(0f, n));
            return c;
        }

        /// <summary>A colour between two, a quarter to three quarters of the way.</summary>
        public static string Mix(string a, string b, Random rng)
        {
            if (string.IsNullOrEmpty(a)) return b ?? "";
            if (string.IsNullOrEmpty(b)) return a;
            float[] x = Colour(a), y = Colour(b);
            float t = 0.25f + 0.5f * (float)rng.NextDouble();
            return Colour(x[0] + (y[0] - x[0]) * t, x[1] + (y[1] - x[1]) * t, x[2] + (y[2] - x[2]) * t);
        }

        // ---------- news for someone who's away ----------

        /// <summary>
        /// One more feeling to wait for somebody, as "key~label~value~days|...". A later one of the same key takes the place of the
        /// earlier, as it does among their moods.
        /// </summary>
        public static string AddLater(string text, string key, string label, float value, float days)
        {
            List<FamilyNews.Feeling> all = Later(text);
            all.RemoveAll(f => f.Key == key);
            all.Add(new FamilyNews.Feeling { Key = key, Label = label, Value = value, Days = days });
            string Plain(string s) => (s ?? "").Replace("|", " ").Replace("~", " ");
            return string.Join("|", all.Skip(Math.Max(0, all.Count - 10)).Select(f => string.Join("~", Plain(f.Key), Plain(f.Label), f.Value.ToString("0.##", CI), f.Days.ToString("0.##", CI))).ToArray());
        }

        public static List<FamilyNews.Feeling> Later(string text)
        {
            var list = new List<FamilyNews.Feeling>();
            foreach (string part in (text ?? "").Split('|'))
            {
                string[] f = part.Split('~');
                if (f.Length == 4 && float.TryParse(f[2], NumberStyles.Float, CI, out float value) && float.TryParse(f[3], NumberStyles.Float, CI, out float days))
                    list.Add(new FamilyNews.Feeling { Key = f[0], Label = f[1], Value = value, Days = days });
            }
            return list;
        }

        // ---------- names ----------

        /// <summary>"Torvaldsson" or "Torvaldsdottir". Empty when there's no name to make it from.</summary>
        public static string Patronym(string father, bool male)
        {
            string n = (father ?? "").Trim();
            int space = n.IndexOf(' ');
            if (space > 0) n = n.Substring(0, space);
            if (n.Length == 0) return "";
            char last = char.ToLowerInvariant(n[n.Length - 1]);
            return n + (last == 's' || last == 'z' || last == 'x' ? "" : "s") + (male ? "son" : "dottir");
        }

        /// <summary>A number of days as people say it.</summary>
        public static string Days(int n) => n == 1 ? "1 day" : n.ToString(CI) + " days";
    }
}
