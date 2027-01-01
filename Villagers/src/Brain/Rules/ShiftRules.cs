using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>
    /// Day, evening and night shifts. A villager has a job for the day, and may have one for the evening; the night is for
    /// bed, except for a guard on the night watch, who has the day for bed instead. So everyone has one shift in bed.
    /// Jobs are their numbers here (Villager.JobType), and no game is in here, so the tests can run it.
    /// </summary>
    internal static class ShiftRules
    {
        /// <summary>No job in that slot: the evening off, a shift in bed, nobody to help.</summary>
        public const int None = -1;
        /// <summary>Nothing saved for that slot: a villager from before there were shifts.</summary>
        public const int Unset = -9;

        public const int Guard = 0, Woodcutter = 1, Miner = 2, Gatherer = 3, Trader = 5, Farmer = 6, Cook = 7, Blacksmith = 9, Hunter = 10,
            Fisher = 11, Keeper = 12, Brewer = 13, Bailiff = 14, Apothecary = 15, Tanner = 16, Priest = 17, Bard = 18;

        public enum Part { Day, Evening, Night }

        /// <summary>A villager's three shifts, and the job they help with when their day job has nothing to do.</summary>
        public struct Slots : IEquatable<Slots>
        {
            public int Day, Evening, Night, Help;

            public int At(Part p) => p == Part.Day ? Day : p == Part.Evening ? Evening : Night;
            public bool Holds(int job) => job >= 0 && (Day == job || Evening == job || Night == job);
            public bool NightWatch => Night == Guard;

            public bool Equals(Slots o) => Day == o.Day && Evening == o.Evening && Night == o.Night && Help == o.Help;
            public override bool Equals(object o) => o is Slots s && Equals(s);
            public override int GetHashCode() => ((Day * 31 + Evening) * 31 + Night) * 31 + Help;
            public override string ToString() => $"{Day}/{Evening}/{Night}, helps {Help}";
        }

        // ---------- which jobs go where ----------

        /// <summary>The jobs that can be done in the evening, in the order they're offered.</summary>
        public static readonly int[] EveningJobs = { Bard, Bailiff, Apothecary, Guard, Priest, Cook, Trader, Brewer, Keeper };

        public static bool InEvening(int job) => Array.IndexOf(EveningJobs, job) >= 0;

        /// <summary>The jobs that make things: they can have a job to help with, and be one.</summary>
        public static readonly int[] Makers = { Woodcutter, Miner, Gatherer, Blacksmith, Farmer, Cook, Hunter, Fisher, Keeper, Brewer, Tanner };

        /// <summary>Whom a Bailiff trains, and whom an Apothecary does: between them every other job, each once.</summary>
        public static readonly int[] BailiffTrains = { Blacksmith, Bard, Guard, Tanner, Woodcutter, Miner, Trader };
        public static readonly int[] ApothecaryTrains = { Gatherer, Fisher, Farmer, Keeper, Priest, Hunter, Brewer, Cook };

        public static bool IsMaker(int job) => Array.IndexOf(Makers, job) >= 0;

        /// <summary>Whom each job helps when nothing else was chosen, or None.</summary>
        public static int UsualHelp(int job)
        {
            switch (job)
            {
                case Woodcutter: case Miner: case Fisher: return Gatherer;
                case Farmer: case Gatherer: return Keeper;
                case Keeper: return Farmer;
                case Hunter: return Woodcutter;
                case Cook: return Brewer;
                case Brewer: return Cook;
                case Blacksmith: return Tanner;
                case Tanner: return Blacksmith;
                default: return None;
            }
        }

        // ---------- what's saved, read as shifts ----------

        /// <summary>A guard's shift before there were slots (vlg_shift): never set, all day, day, night.</summary>
        public const int OldNever = -1, OldAllDay = 0, OldDay = 1, OldNight = 2;

        /// <summary>
        /// A villager's shifts from what's saved: the main job, the evening, the night and the help. Where a slot was never
        /// saved, the villager is from before there were shifts, and it's read from their second and third job and guard shift.
        /// </summary>
        /// <param name="thirdWilling">Whether they'd take their old third job in the evening.</param>
        public static Slots Read(int job, int evening, int night, int help, int second, int third, int oldShift, bool thirdWilling)
        {
            bool old = evening == Unset;
            bool watch = night == Unset ? old && job == Guard && oldShift == OldNight : night == Guard;
            var s = new Slots { Day = watch ? None : job, Night = watch ? Guard : None };
            if (!old) s.Evening = InEvening(evening) ? evening : None;
            else if (job == Bard) s.Evening = Bard;
            else if (job == Guard) s.Evening = oldShift == OldDay ? None : Guard; // all day: the day and the evening, until the watch is shared out
            else s.Evening = thirdWilling && third != job && InEvening(third) ? third : None;
            if (watch || !IsMaker(job)) s.Help = None;
            else if (help == Unset) s.Help = IsMaker(second) && second != job ? second : UsualHelp(job);
            else s.Help = IsMaker(help) && help != job ? help : None;
            return s;
        }

        /// <summary>A guard from before there were shifts who was on duty all day and night (every guard, unless set otherwise).</summary>
        public static bool OnAllDay(int job, int evening, int oldShift) => evening == Unset && job == Guard && oldShift != OldDay && oldShift != OldNight;

        /// <summary>
        /// Shares the night watch out between a settlement's guards who used to be on duty all day: one of them takes the
        /// night, two where there are three guards or more, and the rest the day and evening. Those who refuse nights are
        /// passed over, so nobody may be left for it.
        /// </summary>
        /// <param name="refuses">For each of those guards, in order: whether they refuse the night watch.</param>
        /// <param name="onNights">Guards there who have the night watch already.</param>
        public static bool[] ShareWatch(bool[] refuses, int onNights)
        {
            var night = new bool[refuses.Length];
            int wanted = (refuses.Length + onNights >= 3 ? 2 : 1) - onNights;
            for (int i = 0; i < night.Length && wanted > 0; i++)
                if (!refuses[i]) { night[i] = true; wanted--; }
            return night;
        }

        // ---------- changing one ----------

        /// <summary>A new day job. It puts a night guard back to bed at night, and a Bard plays in the evening too when it was free.</summary>
        public static Slots SetDay(Slots s, int job)
        {
            if (job == s.Day) return s;
            int was = s.Day;
            s.Day = job;
            s.Night = None;
            if (s.Evening == None && job == Bard) s.Evening = Bard;
            else if (s.Evening != None && s.Evening == was && was != job) s.Evening = job == Bard ? Bard : None; // the evening was more of the old job
            s.Help = UsualHelp(job);
            return s;
        }

        /// <summary>A new evening job, or None for the evening off. A job that can't be done then changes nothing.</summary>
        public static Slots SetEvening(Slots s, int job)
        {
            if (job == None || InEvening(job)) s.Evening = job;
            return s;
        }

        /// <summary>The night watch, or bed. On the watch the day is for bed; off it, the day goes back to the job from before.</summary>
        public static Slots SetNight(Slots s, bool watch, int dayBefore)
        {
            if (watch == s.NightWatch) return s;
            s.Night = watch ? Guard : None;
            s.Day = watch ? None : dayBefore >= 0 ? dayBefore : Guard;
            s.Help = watch ? None : UsualHelp(s.Day);
            return s;
        }

        /// <summary>A new job to help with, or None.</summary>
        public static Slots SetHelp(Slots s, int job)
        {
            if (job == None || (IsMaker(job) && job != s.Day && IsMaker(s.Day))) s.Help = job;
            return s;
        }

        /// <summary>One shift in bed, only guards up at night, and evening jobs in the evening.</summary>
        public static bool Legal(Slots s) =>
            (s.Day == None) != (s.Night == None) && (s.Night == None || s.Night == Guard) && (s.Evening == None || InEvening(s.Evening))
            && (s.Help == None || (IsMaker(s.Help) && IsMaker(s.Day) && s.Help != s.Day));

        // ---------- who's on ----------

        /// <summary>Which shift it is by a villager's own hours.</summary>
        public static Part PartAt(float now, float wake, float evening, float night) =>
            now < wake || now >= night ? Part.Night : now >= evening ? Part.Evening : Part.Day;

        /// <summary>The day (or night) shift they're in bed for.</summary>
        public static bool InBed(Slots s, Part p) => p != Part.Evening && s.At(p) == None;

        // ---------- who's willing ----------

        public enum Will { Fine, Keen, Refuses }

        private static readonly KeyValuePair<int, string>[] s_keen =
        {
            K(Bard, "Sociable"), K(Bard, "Cheerful"), K(Bailiff, "Mentor"), K(Bailiff, "Intelligent"),
            K(Apothecary, "Mentor"), K(Apothecary, "Patient"), K(Apothecary, "Intelligent"),
            K(Guard, "Protective"), K(Guard, "Confident"), K(Guard, "Tough"), K(Priest, "Patient"), K(Cook, "Glutton"),
            K(Trader, "Thrifty"), K(Trader, "Greedy"), K(Brewer, "HeavyDrinker"), K(Keeper, "Curious"),
        };

        private static readonly KeyValuePair<int, string>[] s_refuse =
        {
            K(Bard, "Loner"), K(Bard, "Grumpy"), K(Bailiff, "Impatient"), K(Apothecary, "Impatient"), K(Guard, "Nervous"), K(Guard, "Frail"),
            K(Trader, "Loner"), K(Brewer, "Teetotal"),
        };

        private static readonly string[] s_keenEvenings = { "Hardworking", "NightOwl" };
        private static readonly string[] s_noEvenings = { "Lazy", "EarlyRiser" };
        private static readonly string[] s_noNights = { "LightSleeper", "EarlyRiser", "Nervous", "Frail" };

        private static KeyValuePair<int, string> K(int job, string trait) => new KeyValuePair<int, string>(job, trait);

        /// <summary>
        /// What a villager with these traits thinks of an evening job, and the trait that decides it. A refusal comes before
        /// anything they like about it. Nobody refuses more of their own day job.
        /// </summary>
        public static Will Evening(int job, int dayJob, Func<string, bool> has, out string trait)
        {
            trait = "";
            if (job < 0) return Will.Fine;
            if (job != dayJob)
            {
                foreach (string t in s_noEvenings) if (has(t)) { trait = t; return Will.Refuses; }
                foreach (KeyValuePair<int, string> k in s_refuse) if (k.Key == job && has(k.Value)) { trait = k.Value; return Will.Refuses; }
            }
            foreach (KeyValuePair<int, string> k in s_keen) if (k.Key == job && has(k.Value)) { trait = k.Value; return Will.Keen; }
            foreach (string t in s_keenEvenings) if (has(t)) { trait = t; return Will.Keen; }
            return Will.Fine;
        }

        /// <summary>What they think of the night watch.</summary>
        public static Will Night(Func<string, bool> has, out string trait)
        {
            trait = "";
            foreach (string t in s_noNights) if (has(t)) { trait = t; return Will.Refuses; }
            if (has("NightOwl")) { trait = "NightOwl"; return Will.Keen; }
            foreach (KeyValuePair<int, string> k in s_keen) if (k.Key == Guard && has(k.Value)) { trait = k.Value; return Will.Keen; }
            return Will.Fine;
        }

        /// <summary>An unhappy villager stops working evenings below 50, and takes them up again at 60.</summary>
        public static bool TakesEveningsOff(bool off, float happiness) => off ? happiness < 60f : happiness < 50f;
    }
}
