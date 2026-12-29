using System;
using System.Collections.Generic;
using System.Globalization;

namespace Villagers
{
    /// <summary>One thing a resident trader sells: how many come in a purchase, for how much, and how often a day.</summary>
    internal struct ResidentGood
    {
        public string Prefab;
        public int Stack, Price, Daily; // Daily 0: as many as you like
    }

    /// <summary>
    /// The plain rules for residents: the list a village gives its trader, when the stall is open, who may take a resident
    /// on, how far from home one fights. No game in here, so the tests can run it.
    /// </summary>
    internal static class ResidentRules
    {
        /// <summary>
        /// "CookedMeat:1:8:10;Honey:1:12" : prefab, how many come in a purchase, the price, how many purchases a day (left out: no
        /// limit). A part that can't be read is left out; the first of two lines for one item counts.
        /// </summary>
        public static List<ResidentGood> Goods(string text)
        {
            var list = new List<ResidentGood>();
            foreach (string part in (text ?? "").Split(';'))
            {
                string[] f = part.Trim().Split(':');
                if (f.Length < 3 || f[0].Trim().Length == 0) continue;
                var g = new ResidentGood { Prefab = f[0].Trim() };
                if (!Whole(f[1], out g.Stack) || g.Stack < 1 || !Whole(f[2], out g.Price) || g.Price < 1) continue;
                if (f.Length > 3 && (!Whole(f[3], out g.Daily) || g.Daily < 0)) continue;
                if (list.Exists(x => string.Equals(x.Prefab, g.Prefab, StringComparison.OrdinalIgnoreCase))) continue;
                list.Add(g);
            }
            return list;
        }

        private static bool Whole(string s, out int n) => int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n);

        /// <summary>The stall is open from waking up until the night (shares of a day, 0 is midnight).</summary>
        public static bool Open(float day, float wake, float night) => day >= wake && day < night;

        /// <summary>The offer as it's saved: 0 none, else the price + 1 (so that free can be told from no offer).</summary>
        public static int SaveOffer(int cost) => cost < 0 ? 0 : cost + 1;
        public static int Cost(int saved) => saved > 0 ? saved - 1 : 0;

        /// <summary>A hire is only taken for a wanderer, or a resident whose village has offered them.</summary>
        public static bool MayHire(bool resident, int savedOffer) => !resident || savedOffer > 0;

        /// <summary>Something to do that was asked for until then still goes on (a clock that ran back can't make it last).</summary>
        public static bool Works(long until, long now) => until > now && until - now <= 610L;

        /// <summary>Asked for again, with this many seconds: what's saved lasts for more than half of that, so nothing has to be sent.</summary>
        public static bool StillGood(long until, long now, float seconds) => Works(until, now) && until - now > seconds * 0.5f && until - now <= seconds + 1f;

        /// <summary>The name of one swing: the game numbers those of a combo, and of a tool with more than one.</summary>
        public static string Swing(string animation, int chain, int random) =>
            string.IsNullOrEmpty(animation) ? "" : chain > 1 || random >= 2 ? animation + "0" : animation;

        /// <summary>How far from their home spot a resident goes after an enemy: past where they walk, but not off into the wild.</summary>
        public static float FightRange(float walks, bool guard) => Math.Max(5f, walks) + (guard ? 30f : 12f);
    }
}
