using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers
{
    /// <summary>
    /// Forming the party from the villagers marked as companions: who comes, who can't and why, and what you're told.
    /// No game in here, so the tests can run it.
    /// </summary>
    internal static class PartyRules
    {
        /// <summary>What becomes of a companion when you form your party.</summary>
        public enum Fate { Comes, WithYou, Fallen, Down, Away, PackOpen, Carrying, Full }

        /// <summary>One marked companion, as the server sees them.</summary>
        public struct One
        {
            public string Name;
            public bool Following;    // in your party already
            public bool Near;         // and beside you, or in the settlement you're both in
            public bool Fallen, Down, Away, PackOpen;
            public string Carrying;   // what they carry that a portal won't take, when they'd have to come that far; else null
        }

        /// <summary>
        /// Who comes, in the order given. Those already following keep their place in the party whatever holds them up; the
        /// rest join while there's room. others = villagers following you who aren't marked.
        /// </summary>
        public static Fate[] Plan(IList<One> all, int max, int others)
        {
            var fates = new Fate[all.Count];
            int room = Math.Max(0, max) - Math.Max(0, others) - all.Count(o => o.Following && !o.Fallen);
            for (int i = 0; i < all.Count; i++)
            {
                One o = all[i];
                Fate f = o.Fallen ? Fate.Fallen
                    : o.Down ? Fate.Down
                    : o.Away ? Fate.Away
                    : o.Following && o.Near ? Fate.WithYou
                    : o.PackOpen ? Fate.PackOpen
                    : !string.IsNullOrEmpty(o.Carrying) ? Fate.Carrying
                    : Fate.Comes;
                if (f == Fate.Comes && !o.Following && --room < 0) f = Fate.Full;
                fates[i] = f;
            }
            return fates;
        }

        /// <summary>Nobody is left to bring and somebody is with you: the next press sends them home.</summary>
        public static bool AllHere(Fate[] fates) => fates.Contains(Fate.WithYou) && !fates.Contains(Fate.Comes);

        /// <summary>Whether one more villager may be marked.</summary>
        public static bool RoomToMark(int marked, int max) => marked < max;

        /// <summary>"Brynja", "Brynja and Leif", "Brynja, Leif and Sigrid".</summary>
        public static string Names(IEnumerable<string> names)
        {
            List<string> l = names.ToList();
            if (l.Count <= 1) return l.Count == 0 ? "" : l[0];
            return string.Join(", ", l.Take(l.Count - 1)) + " and " + l[l.Count - 1];
        }

        /// <summary>"Brynja and Leif join your party", or "" when nobody came.</summary>
        public static string Came(IList<One> all, Fate[] fates)
        {
            var joined = new List<string>();
            var back = new List<string>();
            for (int i = 0; i < all.Count; i++)
                if (fates[i] == Fate.Comes) (all[i].Following ? back : joined).Add(all[i].Name);
            string s = joined.Count > 0 ? Names(joined) + (joined.Count == 1 ? " joins your party" : " join your party") : "";
            if (back.Count == 0) return s;
            string b = Names(back) + (back.Count == 1 ? " comes to you" : " come to you");
            return s.Length > 0 ? s + ", " + b : b;
        }

        /// <summary>Why this one didn't come, or "" for one who did or was there.</summary>
        public static string Why(One o, Fate f, int max)
        {
            switch (f)
            {
                case Fate.Fallen: return $"{o.Name} has fallen, and has to be raised first";
                case Fate.Down: return $"{o.Name} is knocked out";
                case Fate.Away: return $"{o.Name} is out at a work camp";
                case Fate.PackOpen: return $"{o.Name}'s pack is open";
                case Fate.Carrying: return $"{o.Name} carries {o.Carrying}, which can't go through a portal";
                case Fate.Full: return $"no room for {o.Name}, you already lead {max}";
                default: return "";
            }
        }
    }
}
