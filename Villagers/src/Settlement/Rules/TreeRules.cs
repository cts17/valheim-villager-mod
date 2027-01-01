using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Villagers
{
    /// <summary>
    /// A settlement's tech tree: what its points are, when a choice is open, what may be taken back, what a settlement that was
    /// there before gets, and where each circle stands. No game in here, so the tests can run it. Tiers are 0 (Camp) to 6
    /// (Town). The marks are renown's (RenownRules.Marks), and best is the most renown the settlement ever had, so losing some
    /// never takes a point back. The choices themselves are in TreeChoices.
    /// </summary>
    internal static class TreeRules
    {
        public const string House = "house", Camps = "camps";
        public const int Top = 6;
        /// <summary>In a Town, so much more renown gives a point.</summary>
        public const int TownStep = 5;
        private const int Parts = 5;

        private static readonly Dictionary<string, TreeChoice> s_byId = TreeChoices.All.ToDictionary(c => c.Id);

        /// <summary>The choice with this id, or null.</summary>
        public static TreeChoice Find(string id) => id != null && s_byId.TryGetValue(id, out TreeChoice c) ? c : null;

        // ---------- points ----------

        private static int Mark(int[] marks, int tier) => marks[Math.Min(Top, Math.Max(0, tier))];

        /// <summary>All the points a settlement of this tier has had.</summary>
        public static int Points(int tier, int best, int[] marks)
        {
            tier = Math.Min(Top, Math.Max(0, tier));
            int over = Math.Max(0, best - Mark(marks, tier));
            if (tier == Top) return 1 + 10 * Top + over / TownStep;
            int way = Mark(marks, tier + 1) - Mark(marks, tier);
            if (tier == 0) return 4 + Share(over, way, 2);
            return 1 + 10 * tier + Share(over, way, Parts);
        }

        /// <summary>How many of so many equal parts of the way are behind it.</summary>
        private static int Share(int over, int way, int parts) => way <= 0 ? parts : (int)Math.Min(parts, over * (long)parts / way);

        /// <summary>A tier's points once all of them are in. A Town has no end: what it has right now.</summary>
        public static int PointsAtEnd(int tier, int best, int[] marks) => tier >= Top ? Points(Top, best, marks) : 6 + 10 * Math.Max(0, tier);

        /// <summary>The renown that gives the next point at this tier, or 0 when only the next tier does.</summary>
        public static int NextPointAt(int tier, int best, int[] marks)
        {
            tier = Math.Min(Top, Math.Max(0, tier));
            int from = Mark(marks, tier), over = Math.Max(0, best - from);
            if (tier == Top) return from + (over / TownStep + 1) * TownStep;
            int way = Mark(marks, tier + 1) - from, parts = tier == 0 ? 2 : Parts, had = Share(over, way, parts);
            return had >= parts ? 0 : from + (int)(((had + 1) * (long)way + parts - 1) / parts);
        }

        /// <summary>What arriving at this tier brings, for one that had all of the tier before it.</summary>
        public static int OnArrival(int tier) => tier <= 0 ? 4 : 5;

        // ---------- what a settlement keeps ----------

        public sealed class Kept
        {
            /// <summary>The unlocked ids, in the order they came. Ids this version doesn't know stay in it.</summary>
            public List<string> Owned = new List<string>();
            /// <summary>Points that don't count: those of the tiers behind a settlement that was there before, less what it got for free.</summary>
            public int Base;
            /// <summary>What can still be taken back, with the day it was unlocked.</summary>
            public Dictionary<string, int> Fresh = new Dictionary<string, int>();
            /// <summary>The tier when the tree last looked. One higher now was reached while the tree was off.</summary>
            public int Tier;

            public bool Has(string id) => Owned.Contains(id);
            public Kept Copy() => new Kept { Owned = new List<string>(Owned), Base = Base, Fresh = new Dictionary<string, int>(Fresh), Tier = Tier };
        }

        public static string Write(IEnumerable<string> ids) => string.Join(",", ids.ToArray());

        public static List<string> Read(string text)
        {
            var l = new List<string>();
            foreach (string part in (text ?? "").Split(','))
            {
                string id = part.Trim();
                if (id.Length > 0 && !l.Contains(id)) l.Add(id);
            }
            return l;
        }

        public static string WriteFresh(Dictionary<string, int> fresh) =>
            string.Join(",", fresh.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + ":" + x.Value.ToString(CultureInfo.InvariantCulture)).ToArray());

        public static Dictionary<string, int> ReadFresh(string text)
        {
            var d = new Dictionary<string, int>();
            foreach (string part in (text ?? "").Split(','))
            {
                int at = part.IndexOf(':');
                if (at > 0 && int.TryParse(part.Substring(at + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int day)) d[part.Substring(0, at).Trim()] = day;
            }
            return d;
        }

        public static int Cost(IEnumerable<string> owned) => owned.Sum(id => Find(id)?.Price ?? 0);

        /// <summary>The points it can spend now.</summary>
        public static int Left(Kept k, int tier, int best, int[] marks) => Math.Max(0, Points(tier, best, marks) - k.Base - Cost(k.Owned));

        // ---------- settlements new and old ----------

        /// <summary>A stone that was just placed: the House and a Camp's points.</summary>
        public static Kept New(int tier = 0) => new Kept { Owned = { House }, Tier = tier };

        /// <summary>
        /// A settlement as the tree finds it. One with nothing saved (null) was there before: it gets all that its tier opened
        /// without a tree, and its own points start with the next tier. One that rose while the tree was off gets what those
        /// tiers opened too, and keeps the points it still had.
        /// </summary>
        public static Kept Settle(Kept k, int tier, int best, int[] marks)
        {
            tier = Math.Min(Top, Math.Max(0, tier));
            int spare = 0, count = PointsAtEnd(tier, best, marks);
            if (k == null) k = New();
            else if (tier <= k.Tier) return k;
            else
            {
                spare = Left(k, k.Tier, best, marks);
                count = Points(tier, best, marks); // not the tier's end: what it still had would be out of reach until then
                k = k.Copy();
            }
            foreach (TreeChoice c in TreeChoices.All) if (c.Before <= tier && !k.Has(c.Id)) k.Owned.Add(c.Id);
            k.Base = count - Cost(k.Owned) - spare;
            k.Tier = tier;
            return k;
        }

        // ---------- unlocking ----------

        public enum No { Nothing, Unknown, Owned, Tier, Needs, Points, Later, InUse }

        /// <summary>Everything it needs is unlocked.</summary>
        public static bool NeedsMet(TreeChoice c, ICollection<string> owned) =>
            c.All.All(owned.Contains) && (c.OneOf.Length == 0 || c.OneOf.Any(owned.Contains));

        /// <summary>It can be unlocked now, but for the points.</summary>
        public static bool Open(TreeChoice c, ICollection<string> owned, int tier) => c.Tier <= tier && !owned.Contains(c.Id) && NeedsMet(c, owned);

        /// <summary>What keeps it from being unlocked now.</summary>
        public static No WhyNot(Kept k, string id, int tier, int best, int[] marks)
        {
            TreeChoice c = Find(id);
            if (c == null) return No.Unknown;
            if (k.Has(id)) return No.Owned;
            if (c.Tier > tier) return No.Tier;
            if (!NeedsMet(c, k.Owned)) return No.Needs;
            return Left(k, tier, best, marks) < c.Price ? No.Points : No.Nothing;
        }

        /// <summary>Unlocks it, when it can be.</summary>
        public static No Unlock(Kept k, string id, int tier, int best, int[] marks, int day)
        {
            No why = WhyNot(k, id, tier, best, marks);
            if (why != No.Nothing) return why;
            k.Owned.Add(id);
            k.Fresh[id] = day;
            return No.Nothing;
        }

        /// <summary>The unlocked choice that couldn't do without it, or null. One that was missing a need already doesn't count.</summary>
        public static TreeChoice NeededBy(Kept k, string id)
        {
            var without = k.Owned.Where(x => x != id).ToList();
            foreach (string other in without)
            {
                TreeChoice c = Find(other);
                if (c != null && NeedsMet(c, k.Owned) && !NeedsMet(c, without)) return c;
            }
            return null;
        }

        /// <summary>What keeps it from being taken back: only until the morning after, and not while something unlocked needs it.</summary>
        public static No WhyNotBack(Kept k, string id, int day)
        {
            if (!k.Has(id)) return No.Unknown;
            if (!k.Fresh.TryGetValue(id, out int on) || on != day) return No.Later;
            return NeededBy(k, id) != null ? No.InUse : No.Nothing;
        }

        public static No Undo(Kept k, string id, int day)
        {
            No why = WhyNotBack(k, id, day);
            if (why != No.Nothing) return why;
            k.Owned.Remove(id);
            k.Fresh.Remove(id);
            return No.Nothing;
        }

        // ---------- the web ----------

        /// <summary>Half the web's height at its widest, its width, and how far it's stretched sideways to fill the window.</summary>
        public const float Half = 470f, Right = 1180f, Stretch = 1.14f;
        private static readonly float[] s_from = { 78f, 300f, 520f, 705f, 855f, 965f, 1105f, Right };

        /// <summary>Where a tier's band begins; the one after the last is the web's edge.</summary>
        public static float BandFrom(int tier) => s_from[Math.Min(Top + 1, Math.Max(0, tier))];

        public static float HalfAt(float d) => (float)(Half * (1.0 - Math.Exp(-(d + 25.0) / 150.0)));
        public static float X(float v, float d) => (d - v * v * HalfAt(d) * 0.2f) * Stretch;
        public static float Y(float v, float d) => v * HalfAt(d);
    }
}
