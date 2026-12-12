using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.59.0: personality traits. Every villager has a few (TraitCount, 2 by default), picked once from their id so they
    /// stay the same on every game and after a reload, and never two that cancel out (strong and weak, sociable and
    /// loner and so on). Each one changes how they work, fight, learn or get along:
    ///
    ///   Curious      learns 25% faster from work.          Intelligent  learns 40% faster from everything.
    ///   Patient      unhappy breaks half as often, gets     Impatient    gets unhappy twice as fast.
    ///                unhappy half as fast.
    ///   Strong       hits 15% harder, weapons and tools.    Weak         hits 15% softer; swings cost 15% more stamina.
    ///   Nimble       moves 12% faster, dodges twice as      Clumsy       moves 8% slower, dodges half as often.
    ///                often.
    ///   Confident    fights on down to 12% health; +5       Nervous      backs off at 40% health; -5 happiness.
    ///                happiness.
    ///   Sociable     +10 happiness near another villager    Loner        +10 happiness with nobody within 8 m,
    ///                (10 m), -10 alone.                                  -10 with three or more.
    ///   Cheerful     +10 happiness, and +5 to villagers     Grumpy       -10 happiness, and -5 to villagers
    ///                within 8 m.                                         within 8 m.
    ///
    /// Happiness is the one from Needs (0.58.0), so the getting-along traits show up in how hard people work and learn.
    /// Idea from Vikings for Hire's traits; our own code and our own list (Cody's picks plus opposites).
    /// </summary>
    internal static class Traits
    {
        public enum T { Curious, Intelligent, Patient, Impatient, Strong, Weak, Nimble, Clumsy, Confident, Nervous, Sociable, Loner, Cheerful, Grumpy }

        private static readonly T[][] Opposites =
        {
            new[] { T.Patient, T.Impatient }, new[] { T.Strong, T.Weak }, new[] { T.Nimble, T.Clumsy },
            new[] { T.Confident, T.Nervous }, new[] { T.Sociable, T.Loner }, new[] { T.Cheerful, T.Grumpy },
        };

        /// <summary>
        /// 0.60.1: the number traits are picked from, kept on the villager and carried through death (Carry.cs). Up to 0.60.0
        /// traits came from the object id, which is new after a respawn, so a villager came back with other traits. The
        /// seed is that same old id number, saved the first time, so nobody's traits change with this version.
        /// </summary>
        internal const string K_Seed = "vlg_traitseed";

        private static readonly Dictionary<int, T[]> s_cache = new Dictionary<int, T[]>();
        private static readonly Dictionary<int, Vector3> s_baseSpeed = new Dictionary<int, Vector3>();
        private static readonly Dictionary<int, KeyValuePair<float, float>> s_moodNear = new Dictionary<int, KeyValuePair<float, float>>();

        public static bool On => VillagerConfig.TraitsOn.Value;

        internal static void ResetWorld() { s_cache.Clear(); s_baseSpeed.Clear(); s_moodNear.Clear(); }

        /// <summary>This villager's traits, the same on every game: picked from their id.</summary>
        public static T[] Of(Villager v)
        {
            if (!On || v == null || !v.IsValid) return new T[0];
            int seed = Seed(v);
            if (s_cache.TryGetValue(seed, out T[] got)) return got;
            int count = Mathf.Clamp(VillagerConfig.TraitCount.Value, 0, 4);
            var rng = new System.Random(seed);
            var pool = System.Enum.GetValues(typeof(T)).Cast<T>().ToList();
            var picked = new List<T>();
            while (picked.Count < count && pool.Count > 0)
            {
                T t = pool[rng.Next(pool.Count)];
                picked.Add(t);
                pool.Remove(t);
                foreach (T[] pair in Opposites) if (pair.Contains(t)) foreach (T o in pair) pool.Remove(o);
            }
            T[] arr = picked.OrderBy(t => (int)t).ToArray();
            s_cache[seed] = arr;
            return arr;
        }

        private static int Seed(Villager v)
        {
            int seed = v.Zdo.GetInt(K_Seed, 0);
            if (seed != 0) return seed;
            ZDOID id = v.Zdo.m_uid;
            seed = $"vlg-traits:{id.UserID}:{id.ID}".GetStableHashCode();
            if (seed == 0) seed = 1;
            if (v.IsRunHere) v.Zdo.Set(K_Seed, seed);
            return seed;
        }

        public static bool Has(Villager v, T t) => Of(v).Contains(t);

        public static string Names(Villager v) => string.Join(", ", Of(v).Select(t => t.ToString()));

        public static string Describe(T t)
        {
            switch (t)
            {
                case T.Curious: return "learns faster from work";
                case T.Intelligent: return "learns faster from everything";
                case T.Patient: return "slow to get unhappy";
                case T.Impatient: return "quick to get unhappy";
                case T.Strong: return "hits harder";
                case T.Weak: return "hits softer, tires faster";
                case T.Nimble: return "quick on their feet";
                case T.Clumsy: return "slow, rarely dodges";
                case T.Confident: return "fights on when hurt";
                case T.Nervous: return "backs off early";
                case T.Sociable: return "happiest with company";
                case T.Loner: return "happiest alone";
                case T.Cheerful: return "cheers up those nearby";
                default: return "brings down those nearby";
            }
        }

        // ---------- learning ----------

        /// <summary>Every kind of experience (Leveling.Add).</summary>
        public static float LearnFactor(Villager v) => Has(v, T.Intelligent) ? 1.4f : 1f;

        /// <summary>Experience from work only (Leveling.Work).</summary>
        public static float WorkLearnFactor(Villager v) => Has(v, T.Curious) ? 1.25f : 1f;

        // ---------- work and fighting ----------

        public static float DamageFactor(Villager v) => Has(v, T.Strong) ? 1.15f : Has(v, T.Weak) ? 0.85f : 1f;
        public static float StaminaFactor(Villager v) => Has(v, T.Weak) ? 1.15f : 1f;
        public static float DodgeFactor(Villager v) => Has(v, T.Nimble) ? 2f : Has(v, T.Clumsy) ? 0.5f : 1f;

        /// <summary>The share of health at which they back off from a fight (normally 25%).</summary>
        public static float RetreatAt(Villager v) => Has(v, T.Confident) ? 0.12f : Has(v, T.Nervous) ? 0.4f : 0.25f;

        /// <summary>From Start, after the speeds are reset: nimble and clumsy villagers.</summary>
        public static void ApplySpeed(Villager v)
        {
            if (v == null || v.m_humanoid == null) return;
            Humanoid h = v.m_humanoid;
            int key = v.GetInstanceID();
            if (!s_baseSpeed.TryGetValue(key, out Vector3 b)) s_baseSpeed[key] = b = new Vector3(h.m_walkSpeed, h.m_speed, h.m_runSpeed);
            float f = Has(v, T.Nimble) ? 1.12f : Has(v, T.Clumsy) ? 0.92f : 1f;
            h.m_walkSpeed = b.x * f;
            h.m_speed = b.y * f;
            h.m_runSpeed = b.z * f;
        }

        // ---------- happiness and getting along ----------

        /// <summary>How fast happiness falls (it rises at the usual rate).</summary>
        public static float FallFactor(Villager v) => Has(v, T.Patient) ? 0.5f : Has(v, T.Impatient) ? 2f : 1f;

        /// <summary>How long between unhappy breaks, against the usual.</summary>
        public static float BreakGapFactor(Villager v) => Has(v, T.Patient) ? 2f : 1f;

        /// <summary>Added to the happiness a worker heads for (Needs.Tick, every 10 s).</summary>
        public static float HappyBonus(Villager v)
        {
            if (!On) return 0f;
            float b = 0f;
            if (Has(v, T.Cheerful)) b += 10f;
            if (Has(v, T.Grumpy)) b -= 10f;
            if (Has(v, T.Confident)) b += 5f;
            if (Has(v, T.Nervous)) b -= 5f;
            bool social = Has(v, T.Sociable), loner = Has(v, T.Loner);
            Vector3 me = v.transform.position;
            int near8 = 0;
            bool near10 = false;
            float others = 0f;
            foreach (Villager o in Requests.Around(v.Center, v.Radius + 20f))
            {
                if (o == v || !o.IsValid) continue;
                float d = Vector3.Distance(me, o.transform.position);
                if (d <= 10f) near10 = true;
                if (d > 8f) continue;
                near8++;
                if (Has(o, T.Cheerful)) others += 5f;
                if (Has(o, T.Grumpy)) others -= 5f;
            }
            b += Mathf.Clamp(others, -10f, 10f);
            if (social) b += near10 ? 10f : -10f;
            if (loner) b += near8 == 0 ? 10f : near8 >= 3 ? -10f : 0f;
            return b;
        }
    }
}
