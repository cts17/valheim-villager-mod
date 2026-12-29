// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>The water a moored ship takes up: its middle, which way the bow points (degrees), how wide and long.</summary>
    internal struct Berth
    {
        public float X, Z, Heading, Wide, Long;
        public Berth(float x, float z, float heading, float wide, float length) { X = x; Z = z; Heading = heading; Wide = wide; Long = length; }
        public Berth At(float x, float z) => new Berth(x, z, Heading, Wide, Long);
    }

    /// <summary>Where a ship coming home lies, when another took her place while she was out.</summary>
    internal static class BerthRules
    {
        public const float Gap = 0.8f; // metres of water between two ships

        /// <summary>Whether two ships lie in each other's way.</summary>
        public static bool Overlap(Berth a, Berth b, float gap = Gap) => !Apart(a, b, gap) && !Apart(b, a, gap);

        // some side of a has all of b beyond it
        private static bool Apart(Berth a, Berth b, float gap)
        {
            double ha = a.Heading * Math.PI / 180, hb = b.Heading * Math.PI / 180;
            double fx = Math.Sin(ha), fz = Math.Cos(ha), dx = b.X - a.X, dz = b.Z - a.Z;
            double ahead = Math.Abs(dx * fx + dz * fz), aside = Math.Abs(dx * fz - dz * fx);
            double c = Math.Abs(Math.Cos(ha - hb)), s = Math.Abs(Math.Sin(ha - hb));
            return ahead > (a.Long + b.Long * c + b.Wide * s) / 2 + gap || aside > (a.Wide + b.Wide * c + b.Long * s) / 2 + gap;
        }

        /// <summary>Places round her own to try, the nearest first: beside it, before it, behind it, or both.</summary>
        public static List<Berth> Around(Berth own, int rings = 4)
        {
            double h = own.Heading * Math.PI / 180;
            float fx = (float)Math.Sin(h), fz = (float)Math.Cos(h), side = own.Wide + Gap * 2f, along = own.Long + Gap * 2f;
            var l = new List<Berth>();
            for (int i = -rings; i <= rings; i++)
                for (int k = -2; k <= 2; k++)
                    if (i != 0 || k != 0) l.Add(own.At(own.X + fz * side * i + fx * along * k, own.Z - fx * side * i + fz * along * k));
            l.Sort((a, b) => Far(own, a).CompareTo(Far(own, b)));
            return l;
        }

        private static float Far(Berth a, Berth b) => (a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z);

        /// <summary>Her own place when it's free, else the first of these that is. False: all are taken.</summary>
        public static bool Pick(Berth own, List<Berth> taken, IEnumerable<Berth> others, Func<Berth, bool> water, out Berth at)
        {
            at = own;
            if (!taken.Exists(t => Overlap(own, t))) return true;
            foreach (Berth o in others)
                if (!taken.Exists(t => Overlap(o, t)) && water(o)) { at = o; return true; }
            return false;
        }
    }
}
