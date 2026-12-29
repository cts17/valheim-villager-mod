using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Personality traits. Every villager has a few (TraitsPerVillager, 3 by default), picked once from their id so they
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
    ///   And 18 more (32 in all):
    ///   Hardworking  unhappy breaks half as long; work      Lazy         a 30 s idle spell every 3 to 5 minutes;
    ///                swings cost 10% less stamina.                       unhappy breaks half as long again.
    ///   Tough        15% more health.                       Frail        15% less health.
    ///   Thrifty      a quarter less in wages.               Greedy       a quarter more, and strikes a day sooner.
    ///   Early riser  wakes, stops work and goes to bed      Night owl    all of those about an hour later.
    ///                about an hour earlier.
    ///   Sharp-eyed   spots enemies and loose items 25%      Short-sighted  20% nearer.
    ///                further off; shoots game from further.
    ///   Light eater  food lasts 30% longer.                 Glutton      food lasts 30% less.
    ///   Teetotal     needs no daily mead.                   Heavy drinker  needs two a day; +10 happiness when they get them.
    ///   Light sleeper  wakes for any enemy near them at     Heavy sleeper  sleeps through the raid alarm (only an enemy
    ///                night, before the alarm sounds.                     after them wakes them); +10 happiness on waking.
    ///   Mentor       other villagers within 10 m learn 15% faster.
    ///   Protective   goes for whatever just hit a villager within 15 m, and hits it 15% harder.
    ///
    /// Happiness is the one from Needs, so the getting-along traits show up in how hard people work and learn.
    /// Idea from Vikings for Hire's traits; our own code and our own list (Cody's picks plus opposites).
    /// </summary>
    internal static class Traits
    {
        // New traits go at the end, so villagers keep the traits they have.
        public enum T
        {
            Curious, Intelligent, Patient, Impatient, Strong, Weak, Nimble, Clumsy, Confident, Nervous, Sociable, Loner, Cheerful, Grumpy,
            Hardworking, Lazy, Tough, Frail, Thrifty, Greedy, EarlyRiser, NightOwl, SharpEyed, ShortSighted,
            LightEater, Glutton, Teetotal, HeavyDrinker, LightSleeper, HeavySleeper, Mentor, Protective,
        }

        private const int OldCount = 14; // traits up to

        private static readonly T[][] Opposites =
        {
            new[] { T.Patient, T.Impatient }, new[] { T.Strong, T.Weak }, new[] { T.Nimble, T.Clumsy },
            new[] { T.Confident, T.Nervous }, new[] { T.Sociable, T.Loner }, new[] { T.Cheerful, T.Grumpy },
            new[] { T.Hardworking, T.Lazy }, new[] { T.Tough, T.Frail }, new[] { T.Thrifty, T.Greedy },
            new[] { T.EarlyRiser, T.NightOwl }, new[] { T.SharpEyed, T.ShortSighted }, new[] { T.LightEater, T.Glutton },
            new[] { T.Teetotal, T.HeavyDrinker }, new[] { T.LightSleeper, T.HeavySleeper },
        };

        /// <summary>
        /// The number traits are picked from, kept on the villager and carried through death (Carry.cs). Up to
        /// traits came from the object id, which is new after a respawn, so a villager came back with other traits. The
        /// seed is that same old id number, saved the first time, so nobody's traits change with this version.
        /// </summary>
        internal const string K_Seed = "vlg_traitseed";

        private static readonly Dictionary<int, T[]> s_cache = new Dictionary<int, T[]>();
        private static readonly Dictionary<int, Vector3> s_baseSpeed = new Dictionary<int, Vector3>();
        private static readonly Dictionary<int, KeyValuePair<float, float>> s_moodNear = new Dictionary<int, KeyValuePair<float, float>>();

        public static bool On => VillagerConfig.TraitsOn.Value;

        internal static void ResetWorld() { s_cache.Clear(); s_baseSpeed.Clear(); s_moodNear.Clear(); s_mentored.Clear(); s_hitVillager.Clear(); }

        /// <summary>This villager's traits, the same on every game: picked from their id.</summary>
        public static T[] Of(Villager v)
        {
            if (!On || v == null || !v.IsValid) return new T[0];
            if (v.IsRunHere && v.Zdo.GetInt(K_Seed, 0) == 0) v.Zdo.Set(K_Seed, Seed(v.Zdo));
            return Of(v.Zdo);
        }

        /// <summary>The same from the saved data alone, for one nobody has loaded.</summary>
        internal static T[] Of(ZDO z)
        {
            if (!On || z == null) return new T[0];
            int seed = Seed(z);
            string swaps = z.GetString(K_Swaps, ""); // traits changed by a prestige
            string given = z.GetString(K_Given, ""); // born with them (Families)
            int key = swaps.Length == 0 ? seed : seed ^ swaps.GetStableHashCode();
            if (given.Length > 0) key = key * 31 + given.GetStableHashCode();
            if (s_cache.TryGetValue(key, out T[] got)) return got;
            int count = Mathf.Clamp(VillagerConfig.TraitsPerVillager.Value, 0, 5);
            var rng = new System.Random(seed);
            // the first two come from the first 14 with the same rolls, so nobody's first two traits change; the rest come
            // from the whole list.
            var all = System.Enum.GetValues(typeof(T)).Cast<T>().ToList();
            var pool = all.Where(t => (int)t < OldCount).ToList();
            var picked = new List<T>();
            if (given.Length > 0)
            {
                foreach (int n in FamilyRules.SplitNumbers(given))
                    if (picked.Count < count && System.Enum.IsDefined(typeof(T), n) && !picked.Contains((T)n) && !picked.Any(p => OppositeOf(p, (T)n))) picked.Add((T)n);
                pool = all.Where(t => !picked.Contains(t) && !picked.Any(p => OppositeOf(p, t))).ToList(); // more, if the setting has gone up since
            }
            while (picked.Count < count && pool.Count > 0)
            {
                if (picked.Count == 2) pool = all.Where(t => !picked.Contains(t) && !picked.Any(p => OppositeOf(p, t))).ToList();
                T t = pool[rng.Next(pool.Count)];
                picked.Add(t);
                pool.Remove(t);
                foreach (T[] pair in Opposites) if (pair.Contains(t)) foreach (T o in pair) pool.Remove(o);
            }
            foreach (string sw in swaps.Split(';'))
            {
                string[] f = sw.Split('>');
                if (f.Length != 2 || !int.TryParse(f[0], out int from) || !int.TryParse(f[1], out int to)) continue;
                int at = picked.IndexOf((T)from);
                if (at >= 0 && System.Enum.IsDefined(typeof(T), to) && !picked.Contains((T)to)) picked[at] = (T)to;
            }
            T[] arr = picked.OrderBy(t => (int)t).ToArray();
            s_cache[key] = arr;
            return arr;
        }

        /// <summary>Traits swapped by a prestige ("from>to;..."), kept on the villager and carried through death.</summary>
        internal const string K_Swaps = "vlg_traitswaps";

        /// <summary>The traits somebody was born with ("1,5,20"), one from each parent, in place of the seed's. Carried through death.</summary>
        internal const string K_Given = "vlg_traitsgiven";

        internal static int Count => System.Enum.GetValues(typeof(T)).Length;
        internal static bool Opposed(int a, int b) => OppositeOf((T)a, (T)b);

        /// <summary>The traits that could replace this one of theirs: not theirs already, and no opposite of another of theirs.</summary>
        public static List<T> Replacements(Villager v, T drop)
        {
            T[] mine = Of(v);
            var others = mine.Where(t => t != drop).ToList();
            return System.Enum.GetValues(typeof(T)).Cast<T>()
                .Where(t => !mine.Contains(t) && !others.Any(o => OppositeOf(o, t))).ToList();
        }

        /// <summary>On the game that runs them: one trait for another (when allowed).</summary>
        internal static bool Swap(Villager v, T drop, T take)
        {
            if (v == null || !v.IsRunHere || !Has(v, drop) || !Replacements(v, drop).Contains(take)) return false;
            string s = v.Zdo.GetString(K_Swaps, "");
            s = (s.Length > 0 ? s + ";" : "") + (int)drop + ">" + (int)take;
            v.Zdo.Set(K_Swaps, s);
            return true;
        }

        private static int Seed(ZDO z)
        {
            int seed = z.GetInt(K_Seed, 0);
            if (seed != 0) return seed;
            ZDOID id = z.m_uid;
            seed = $"vlg-traits:{id.UserID}:{id.ID}".GetStableHashCode();
            return seed == 0 ? 1 : seed;
        }

        private static bool OppositeOf(T a, T b) => Opposites.Any(pair => pair.Contains(a) && pair.Contains(b));

        public static bool Has(Villager v, T t) => Of(v).Contains(t);

        public static string Name(T t)
        {
            switch (t)
            {
                case T.EarlyRiser: return "Early riser";
                case T.NightOwl: return "Night owl";
                case T.SharpEyed: return "Sharp-eyed";
                case T.ShortSighted: return "Short-sighted";
                case T.LightEater: return "Light eater";
                case T.HeavyDrinker: return "Heavy drinker";
                case T.LightSleeper: return "Light sleeper";
                case T.HeavySleeper: return "Heavy sleeper";
                default: return t.ToString();
            }
        }

        public static string Names(Villager v) => string.Join(", ", Of(v).Select(Name));

        // What each does, in short, in T order.
        private static readonly string[] s_about =
        {
            "learns faster from work", "learns faster",
            "slow to get unhappy", "quick to get unhappy",
            "hits harder", "weaker, tires faster",
            "quick on their feet", "slow, rarely dodges",
            "fights on when hurt", "backs off early",
            "happiest with company", "happiest alone",
            "cheers up those nearby", "brings down those nearby",
            "short breaks, tires less", "takes idle spells",
            "more health", "less health",
            "asks less in wages", "higher wages, strikes sooner",
            "up and to bed early", "up and to bed late",
            "spots things further off", "spots things late",
            "food lasts longer", "food runs out sooner",
            "needs no mead", "needs two meads a day",
            "wakes at any danger", "sleeps through alarms, happier",
            "others nearby learn faster", "defends other villagers",
        };

        public static string Describe(T t) => (int)t >= 0 && (int)t < s_about.Length ? s_about[(int)t] : "";

        // ---------- learning ----------

        /// <summary>Every kind of experience (Leveling.Add).</summary>
        public static float LearnFactor(Villager v) => Has(v, T.Intelligent) ? 1.4f : 1f;

        /// <summary>Experience from work only (Leveling.Work).</summary>
        public static float WorkLearnFactor(Villager v) => Has(v, T.Curious) ? 1.25f : 1f;

        // ---------- work and fighting ----------

        public static float DamageFactor(Villager v) => Has(v, T.Strong) ? 1.15f : Has(v, T.Weak) ? 0.85f : 1f;
        public static float StaminaFactor(Villager v) => (Has(v, T.Weak) ? 1.15f : 1f) * (Has(v, T.Hardworking) ? 0.9f : 1f);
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
            float f = (Has(v, T.Nimble) ? 1.12f : Has(v, T.Clumsy) ? 0.92f : 1f) * ChildLook.SpeedFactor(v);
            h.m_walkSpeed = b.x * f;
            h.m_speed = b.y * f;
            h.m_runSpeed = b.z * f;
        }

        // ---------- body, pay, day and senses ----------

        /// <summary>Max health from food (VillagerFood).</summary>
        public static float HealthFactor(Villager v) => Has(v, T.Tough) ? 1.15f : Has(v, T.Frail) ? 0.85f : 1f;

        /// <summary>How fast food wears off (VillagerFood.Tick).</summary>
        public static float FoodBurnFactor(Villager v) => Has(v, T.LightEater) ? 1f / 1.3f : Has(v, T.Glutton) ? 1.3f : 1f;

        /// <summary>Their daily wage against DailyWage (Wages).</summary>
        public static float WageFactor(Villager v) => Has(v, T.Thrifty) ? 0.75f : Has(v, T.Greedy) ? 1.25f : 1f;

        /// <summary>Days owed before they strike, against WageStrikeDays.</summary>
        public static int StrikeDays(Villager v, int days) => Has(v, T.Greedy) ? Mathf.Max(1, days - 1) : days;

        /// <summary>A night owl whose job is in the evening: plays on later, and is happier for it.</summary>
        public static bool IsNightBard(Villager v) => v.Holds(Villager.JobType.Bard) && v.Shifts.Evening == ShiftRules.Bard && Has(v, T.NightOwl);

        /// <summary>Added to the wake, stop-work and bed times (Routine), in fractions of a day: about an hour.</summary>
        public static float DayShift(Villager v) => DayShift(Of(v));
        internal static float DayShift(T[] traits) => traits.Contains(T.EarlyRiser) ? -0.04f : traits.Contains(T.NightOwl) ? 0.04f : 0f;

        /// <summary>How far they spot enemies and loose items, against the usual.</summary>
        public static float SightFactor(Villager v) => Has(v, T.SharpEyed) ? 1.25f : Has(v, T.ShortSighted) ? 0.8f : 1f;

        /// <summary>How long an unhappy break lasts, against the usual 30 s.</summary>
        public static float BreakLengthFactor(Villager v) => Has(v, T.Hardworking) ? 0.5f : Has(v, T.Lazy) ? 1.5f : 1f;

        // ---------- mentors ----------

        private static readonly Dictionary<int, KeyValuePair<float, bool>> s_mentored = new Dictionary<int, KeyValuePair<float, bool>>();

        /// <summary>Experience: 15% more with a Mentor (another villager) within 10 m. Checked at most every 5 s.</summary>
        public static float MentorFactor(Villager v)
        {
            if (!On || v == null) return 1f;
            int id = v.GetInstanceID();
            if (s_mentored.TryGetValue(id, out var c) && Time.time < c.Key) return c.Value ? 1.15f : 1f;
            Vector3 me = v.transform.position;
            bool near = Villager.Instances.Any(o => o != v && o != null && o.IsValid && Has(o, T.Mentor)
                                                    && (o.transform.position - me).sqrMagnitude <= 100f);
            s_mentored[id] = new KeyValuePair<float, bool>(Time.time + 5f, near);
            return near ? 1.15f : 1f;
        }

        // ---------- protective ----------

        private struct Hit { public Vector3 Where; public float At; public Villager Victim; }
        private static readonly Dictionary<Character, Hit> s_hitVillager = new Dictionary<Character, Hit>();

        /// <summary>From the hit patch: a creature hit a villager. Kept 8 s.</summary>
        public static void NoteHit(Villager victim, Character attacker)
        {
            if (victim == null || attacker == null || attacker is Player || attacker.GetComponent<Villager>() != null) return;
            if (s_hitVillager.Count > 200) s_hitVillager.Clear();
            s_hitVillager[attacker] = new Hit { Where = victim.transform.position, At = Time.time, Victim = victim }; // who
        }

        /// <summary>C hit one of v's friends in the last 8 s.</summary>
        public static bool HurtMyFriend(Villager v, Character c)
        {
            if (c == null || !s_hitVillager.TryGetValue(c, out Hit h) || Time.time - h.At > 8f) return false;
            return h.Victim != null && h.Victim != v && (Bonds.IsFriend(v, h.Victim) || Families.Love(v, h.Victim));
        }

        /// <summary>The villager c hit in the last 8 s.</summary>
        internal static bool Hurt(Character c, out Villager victim)
        {
            victim = c != null && s_hitVillager.TryGetValue(c, out Hit h) && Time.time - h.At <= 8f ? h.Victim : null;
            return victim != null;
        }

        /// <summary>True when c hit a villager within 15 m of the protective villager v in the last 8 s.</summary>
        public static bool HurtAFriend(Villager v, Character c)
        {
            if (c == null || !s_hitVillager.TryGetValue(c, out Hit h)) return false;
            if (Time.time - h.At > 8f) { s_hitVillager.Remove(c); return false; }
            return (h.Where - v.transform.position).sqrMagnitude <= 225f;
        }

        /// <summary>Damage against their current fight target: 15% more for a Protective villager defending a friend.</summary>
        public static float ProtectFactor(Villager v)
        {
            if (v.m_combat == null) return 1f;
            float love = Families.DefendFactor(v, v.m_combat.Target); // whatever hit their husband or wife
            if (!Has(v, T.Protective)) return love;
            return Mathf.Max(love, HurtAFriend(v, v.m_combat.Target) ? 1.15f : 1f);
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
            if (Has(v, T.HeavyDrinker) && Needs.Drank(v)) b += 10f;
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
