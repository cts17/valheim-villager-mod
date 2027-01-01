using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NpcVillages
{
    /// <summary>What was agreed on for a supply route: written on the crate at the player's end, which needs nothing else to run.</summary>
    public sealed class RouteTerms
    {
        public string Village = "", Name = "";
        public double Seconds = 3600; // one trip, there and back
        public List<Goods> Pay = new List<Goods>(), Get = new List<Goods>();

        public string Save() => string.Join("|", "1", Village, (Name ?? "").Replace("|", " "), Seconds.ToString("R", CultureInfo.InvariantCulture), Join(Pay), Join(Get));
        private static string Join(List<Goods> l) => string.Join(",", l.Select(g => g.Prefab + ":" + g.Count.ToString(CultureInfo.InvariantCulture)));

        /// <summary>Null when it can't be read.</summary>
        public static RouteTerms Read(string text)
        {
            string[] f = (text ?? "").Split('|');
            if (f.Length != 6 || f[0] != "1" || !double.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double s) || !(s > 0)) return null;
            var t = new RouteTerms { Village = f[1], Name = f[2], Seconds = s };
            foreach (KeyValuePair<List<Goods>, string> l in new[] { new KeyValuePair<List<Goods>, string>(t.Pay, f[4]), new KeyValuePair<List<Goods>, string>(t.Get, f[5]) })
                foreach (string g in l.Value.Split(','))
                {
                    string[] p = g.Split(':');
                    if (p.Length != 2 || p[0].Length == 0 || !int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n < 1) return null;
                    l.Key.Add(new Goods(p[0], n));
                }
            return t;
        }

        /// <summary>The road counts: a base time, and half a day more for each kilometre.</summary>
        public static double TripSeconds(float metres, float days, double day) => (Math.Max(0.1, days) + metres / 1000.0 * 0.5) * day;
    }

    /// <summary>
    /// A supply route by the clock. The crate itself is one end of it and holds everything: when its owner's game looks at it, the
    /// trips that would have been made since the last look are made then. A trip takes its pay out of the crate when it leaves and
    /// puts the goods in when it's back; both happen together with the clock that says so, on the same saved object.
    /// </summary>
    public static class RouteRules
    {
        /// <summary>
        /// Whether a player has a crate for this village already. crates: of every crate in the world, who built it and what was
        /// agreed on. One for each player and village; taking the crate down makes room for a new one.
        /// </summary>
        public static bool HasOne(IEnumerable<KeyValuePair<long, string>> crates, long player, string village) =>
            crates.Any(c => c.Key == player && RouteTerms.Read(c.Value)?.Village == village);

        public const int MostAtOnce = 5; // away for a year: no more than this waits

        /// <summary>
        /// back: when the trip that's under way is back, 0 when none is. leave() takes the pay and says whether it was all there;
        /// unload() puts the goods in and says whether there was room. Gives the new value for back.
        /// </summary>
        public static double Run(double back, double now, double trip, Func<bool> leave, Func<bool> unload)
        {
            if (back > now + trip) back = now + trip; // a clock that ran back
            for (int i = 0; i < MostAtOnce; i++)
            {
                if (back > now) return back;
                if (back > 0 && !unload()) return back; // the crate is full: the cart waits beside it
                double from = back > 0 && i < MostAtOnce - 1 ? back : now; // off again at once
                if (!leave()) return 0;
                back = Math.Max(1e-3, from + trip);
            }
            return Math.Max(back, now);
        }
    }
}
