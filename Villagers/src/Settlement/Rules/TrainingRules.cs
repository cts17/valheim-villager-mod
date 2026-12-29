using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>
    /// The Barracks' training yard: which guard teaches (the Weaponmaster), whose turn it is, and what a session gives. One
    /// guard always stays on patrol, so a guard alone never teaches. No game in here, so the tests can run it.
    /// </summary>
    internal static class TrainingRules
    {
        /// <summary>Seconds between two helpings of experience.</summary>
        public const float Every = 10f;

        /// <summary>A guard on duty at home and on their feet.</summary>
        public struct Guard
        {
            public long Id;
            public int Level;
            public bool Day;      // on the day shift: nobody teaches in the evening or at night
            public bool Teaching; // in the middle of a session
        }

        /// <summary>
        /// Which of them is the Weaponmaster, or -1. The highest level by day, but one in the middle of a session finishes it
        /// first, so a level gained somewhere else doesn't cut it short. Every game comes to the same answer.
        /// </summary>
        public static int Master(IList<Guard> guards)
        {
            if (guards.Count < 2) return -1; // the only guard patrols
            int best = -1;
            for (int i = 0; i < guards.Count; i++)
                if (guards[i].Day && (best < 0 || Before(guards[i], guards[best]))) best = i;
            return best;
        }

        private static bool Before(Guard a, Guard b) =>
            a.Teaching != b.Teaching ? a.Teaching : a.Level != b.Level ? a.Level > b.Level : a.Id < b.Id;

        /// <summary>Whether a guard may be taught: someone besides them and the Weaponmaster is on patrol.</summary>
        public static bool GuardMayLearn(int guardsOnDuty) => guardsOnDuty >= 3;

        /// <summary>Someone who lives and works there by day.</summary>
        public struct Pupil
        {
            public long Id;
            public int Level;
            public bool Guard;
            public bool Ready; // could come now (not down, in a fight or at a gathering)
        }

        /// <summary>
        /// Who's taught next, or -1 for nobody now. The one you put first goes first. Then the lowest level of those who
        /// haven't had their turn. Once all have, a new round starts, but not while someone still to come is only busy.
        /// </summary>
        /// <param name="had">Who has had a turn this round.</param>
        /// <param name="first">The one put first, or 0.</param>
        /// <param name="newRound">Everyone has had a turn: had starts over.</param>
        public static int Next(IList<Pupil> all, ICollection<long> had, long first, int masterLevel, int guardsOnDuty, out bool newRound)
        {
            newRound = false;
            int next = -1, again = -1;
            bool waiting = false;
            for (int i = 0; i < all.Count; i++)
            {
                Pupil p = all[i];
                if (p.Level >= masterLevel || (p.Guard && !GuardMayLearn(guardsOnDuty))) continue;
                if (p.Id == first && first != 0L && p.Ready) return i;
                bool turn = !had.Contains(p.Id);
                if (turn) waiting = true;
                if (!p.Ready) continue;
                if (turn) { if (next < 0 || Sooner(p, all[next])) next = i; }
                else if (again < 0 || Sooner(p, all[again])) again = i;
            }
            if (next >= 0 || waiting || again < 0) return next;
            newRound = true;
            return again;
        }

        private static bool Sooner(Pupil a, Pupil b) => a.Level != b.Level ? a.Level < b.Level : a.Id < b.Id;

        /// <summary>Experience for each helping.</summary>
        public static float Xp(int masterLevel, float perLevel) => Math.Max(0f, perLevel) * masterLevel;

        /// <summary>The level up to which the yard gives it in full: a little past the usual one.</summary>
        public static int Cap(int usual, int past, int top) => Math.Min(top, usual + Math.Max(0, past));

        /// <summary>The ids of those who've had their turn, as saved on the sign.</summary>
        public static HashSet<long> Read(string saved)
        {
            var ids = new HashSet<long>();
            foreach (string s in (saved ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                if (long.TryParse(s, out long id)) ids.Add(id);
            return ids;
        }

        public static string Save(IEnumerable<long> ids) => string.Join(",", ids);
    }
}
