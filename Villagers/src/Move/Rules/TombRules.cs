using System;
using System.Collections.Generic;
using System.Globalization;

namespace Villagers
{
    /// <summary>
    /// The tombstones a villager still has to get back besides the one they're after: someone who fell again on the way back
    /// to the first has two. Kept as text, "x,y,z;x,y,z". No game is in here, so the tests can run it.
    /// </summary>
    internal static class TombRules
    {
        /// <summary>More than this many aren't kept: the oldest go.</summary>
        public const int Most = 4;

        internal struct Place
        {
            public float X, Y, Z;
            public Place(float x, float y, float z) { X = x; Y = y; Z = z; }
        }

        public static List<Place> Parse(string text)
        {
            var list = new List<Place>();
            foreach (string one in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = one.Split(',');
                if (f.Length == 3 && Num(f[0], out float x) && Num(f[1], out float y) && Num(f[2], out float z)) list.Add(new Place(x, y, z));
            }
            return list;
        }

        public static string Text(List<Place> list)
        {
            var parts = new List<string>();
            for (int i = 0; i < list.Count && i < Most; i++) parts.Add(Num(list[i].X) + "," + Num(list[i].Y) + "," + Num(list[i].Z));
            return string.Join(";", parts.ToArray());
        }

        private static bool Num(string s, out float v) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        private static string Num(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>
        /// They fell again. gear: they left a tombstone here just now. had: one was still waiting, there. Returns whether there's
        /// one to go for once they're back, and where; the rest go into 'older', the latest first.
        /// </summary>
        public static bool Fell(bool gear, Place here, bool had, Place there, List<Place> older, out Place next)
        {
            next = gear ? here : there;
            if (gear && had) older.Insert(0, there);
            return gear || had;
        }

        /// <summary>The place nearest to 'from' within 'range' of it (flat distance), or -1.</summary>
        public static int Nearest(List<Place> list, float x, float z, float range)
        {
            int best = -1;
            float bestD = range * range;
            for (int i = 0; i < list.Count; i++)
            {
                float dx = list[i].X - x, dz = list[i].Z - z, d = dx * dx + dz * dz;
                if (d <= bestD) { bestD = d; best = i; }
            }
            return best;
        }
    }
}
