// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;

namespace Villagers
{
    /// <summary>
    /// Compost: what may go in the bin, how long it takes there, how much a field needs, what a composted crop gives.
    /// </summary>
    internal static class CompostRules
    {
        /// <summary>What a bin holds: things still rotting, compost that's done, and since when the present batch has been rotting.</summary>
        internal struct Bin
        {
            public int Waiting, Ready;
            public double Since;
        }

        /// <summary>The bin as it is now. It works by the world's clock, so also while nobody is near.</summary>
        public static Bin At(Bin b, double now, int per, double seconds)
        {
            per = Math.Max(1, per);
            if (b.Waiting < per) return b; // not enough for a batch: nothing rots yet
            if (now < b.Since) b.Since = now; // the world's clock was set back
            double batches = seconds <= 0 ? double.MaxValue : Math.Floor((now - b.Since) / seconds);
            int done = (int)Math.Min(batches, b.Waiting / per);
            b.Waiting -= done * per;
            b.Ready += done;
            b.Since += done * Math.Max(0, seconds);
            return b;
        }

        /// <summary>More put in. The clock starts when there's first enough for a batch.</summary>
        public static Bin Add(Bin b, int n, double now, int per, double seconds)
        {
            per = Math.Max(1, per);
            b = At(b, now, per, seconds);
            bool idle = b.Waiting < per;
            b.Waiting += Math.Max(0, n);
            if (idle) b.Since = now;
            return b;
        }

        /// <summary>Seconds until the next compost is done, or -1 when nothing is rotting. For a bin that is At(now).</summary>
        public static double Left(Bin b, double now, int per, double seconds) =>
            b.Waiting < Math.Max(1, per) ? -1 : Math.Max(0, b.Since + seconds - now);

        public static int Room(int waiting, int holds) => Math.Max(0, holds - waiting);

        /// <summary>How much of an item may be composted: what's over the amount to keep, or over the Stock tab's minimum when that's more.</summary>
        public static int Surplus(int held, int keep, int min) => Math.Max(0, held - Math.Max(Math.Max(0, keep), min));

        /// <summary>How many compost a field needs so that every crop planted there is covered.</summary>
        public static int Needs(int left, int planted, int covers)
        {
            covers = Math.Max(1, covers);
            return planted <= left ? 0 : (planted - Math.Max(0, left) + covers - 1) / covers;
        }

        /// <summary>What one composted crop gives on top. roll: 0 to 1. two and one are chances in percent, of two more and of one more.</summary>
        public static int Extra(double roll, float two, float one)
        {
            two = Math.Max(0f, two);
            double r = roll * 100.0;
            return r < two ? 2 : r < two + Math.Max(0f, one) ? 1 : 0;
        }

        /// <summary>Finished compost is worth a walk: a few at once, or the last of it.</summary>
        public static bool WorthFetching(Bin b, int per) => b.Ready >= 3 || (b.Ready > 0 && b.Waiting < Math.Max(1, per));
    }
}
