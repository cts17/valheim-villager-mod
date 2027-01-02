using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers
{
    /// <summary>A building the mod draws itself, for a player to choose: what it's called, how big it is, its pieces.</summary>
    internal sealed class Design
    {
        public string Id = "", Name = "", Look = "";
        /// <summary>The building signs' kind, by number (RoleSign.Role).</summary>
        public int Kind;
        /// <summary>0 small, 1 medium, 2 large.</summary>
        public int Size;
        public int Beds;
        /// <summary>What sets it apart from others of its size, for showing different ones together.</summary>
        public string Shape = "";
        public float Width, Depth, Height;
        public List<PlanPart> Parts = new List<PlanPart>(); // its front to -Z
        public Dictionary<string, int> Pieces = new Dictionary<string, int>();
    }

    /// <summary>
    /// Every building that can be chosen at a sign. Only houses so far: a kind gets its own here once there's a design for it that
    /// passes the checks.
    /// </summary>
    internal static class Designs
    {
        private const int House = 0;
        public const int Shown = 6;
        public static readonly string[] Sizes = { "Small", "Medium", "Large" };
        private static readonly Dictionary<int, List<Design>> s_all = new Dictionary<int, List<Design>>();

        public static bool Any(int kind) => kind == House;

        public static List<Design> Of(int kind)
        {
            lock (s_all)
            {
                if (s_all.TryGetValue(kind, out List<Design> l)) return l;
                return s_all[kind] = kind == House ? HouseRecipe.All().Select(Draw).ToList() : new List<Design>();
            }
        }

        /// <summary>Draws them on a thread of their own as the game starts, so the first look at a sign doesn't have to wait.</summary>
        public static void Warm() => System.Threading.ThreadPool.QueueUserWorkItem(_ => { try { Of(House); } catch (Exception) { } }); // (it fails again, and says so, where they're asked for)

        public static Design Find(int kind, string id) => Of(kind).Find(d => d.Id == id);

        private static Design Draw(HouseRecipe r)
        {
            int size = r.Length == HouseRecipe.ShortHouse ? 0 : r.Length == HouseRecipe.MiddleHouse ? 1 : 2;
            var has = new List<string>();
            if (r.Porch) has.Add("porch");
            if (r.Wing != 0) has.Add("side room");
            has.Add(r.Shingles ? "shingles" : "thatch");
            if (r.Plains) has.Add("crystal windows");
            string look = string.Join(", ", has);
            var d = new Design
            {
                Id = r.Name, Kind = House, Size = size, Beds = r.Beds, Name = Sizes[size] + " house", Look = char.ToUpperInvariant(look[0]) + look.Substring(1),
                Shape = (r.Porch ? "p" : "") + r.Wing,
            };
            List<HousePart> parts = HouseOne.Build(r);
            double x = (parts.Min(p => p.X) + parts.Max(p => p.X)) / 2, z = (parts.Min(p => p.Z) + parts.Max(p => p.Z)) / 2;
            foreach (HousePart p in parts)
            {
                double half = (p.Yaw + 180.0) * Math.PI / 360.0; // drawn with its front to +Z
                d.Parts.Add(new PlanPart { Prefab = p.Prefab, X = (float)(x - p.X), Y = (float)p.Y, Z = (float)(z - p.Z), Qy = (float)Math.Sin(half), Qw = (float)Math.Cos(half), Sx = 1f, Sy = 1f, Sz = 1f });
                d.Pieces.TryGetValue(p.Prefab, out int n);
                d.Pieces[p.Prefab] = n + 1;
            }
            d.Width = (float)(parts.Max(p => p.X) - parts.Min(p => p.X));
            d.Depth = (float)(parts.Max(p => p.Z) - parts.Min(p => p.Z));
            d.Height = (float)parts.Max(p => p.Y);
            return d;
        }

        /// <summary>
        /// A handful to choose from. seed shuffles them, hand 0, 1, 2... goes on through the shuffled ones: each comes by once before
        /// any comes back. Those in one hand differ in shape and size as far as there's choice.
        /// </summary>
        public static List<Design> Hand(IEnumerable<Design> from, int seed, int hand)
        {
            var left = from.OrderBy(d => Mix(seed, d.Id)).ThenBy(d => d.Id, StringComparer.Ordinal).ToList();
            if (left.Count == 0) return left;
            int hands = (left.Count + Shown - 1) / Shown;
            hand = ((hand % hands) + hands) % hands;
            var pick = new List<Design>();
            for (int h = 0; h <= hand; h++)
            {
                pick = new List<Design>();
                while (pick.Count < Shown && left.Count > 0)
                {
                    Design best = null;
                    int bestLike = int.MaxValue;
                    foreach (Design d in left)
                    {
                        int like = pick.Sum(p => (p.Shape == d.Shape ? 2 : 0) + (p.Size == d.Size ? 1 : 0) + (p.Look == d.Look ? 1 : 0));
                        if (like < bestLike) { bestLike = like; best = d; }
                    }
                    pick.Add(best);
                    left.Remove(best);
                }
            }
            return pick;
        }

        /// <summary>The same on every PC and in every run.</summary>
        private static uint Mix(int seed, string id)
        {
            unchecked
            {
                uint h = 2166136261u ^ (uint)seed * 16777619u;
                foreach (char c in id) h = (h ^ c) * 16777619u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                return h;
            }
        }
    }
}
