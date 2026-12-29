// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System;

namespace Villagers
{
    /// <summary>
    /// What a work camp gives over days: the shaft its miners dig, which gives a little of the ore found there for good, and
    /// what grows back while a crew is there. The shaft's limit is the camp's, however many work it.
    /// </summary>
    internal static class SeamRules
    {
        public const int PropsADay = 10;     // wood, for each day a crew needs the shaft
        public const float NoProps = 0.5f;   // what an unpropped shaft still gives

        /// <summary>What the shaft gives a day at this stage of the camp; perDay is a work camp's.</summary>
        public static float Rate(int perDay, int stage) => perDay <= 0 ? 0f : stage >= 2 ? perDay * 2f : stage == 1 ? perDay : Math.Max(1f, perDay / 3f);

        /// <summary>
        /// What of one ore is dug by the end of these days of work (all times in seconds). ore: dug and not carried off yet;
        /// last: up to when it was counted. A crew that comes later finds nothing lying there from before.
        /// </summary>
        public static float Dug(float ore, float aDay, double day, double last, double from, double end, float props)
        {
            if (last < from) { ore = 0f; last = from; }
            return day <= 0.0 || end <= last ? ore : ore + aDay * props * (float)((end - last) / day);
        }

        /// <summary>
        /// How often a source came back whole during a stay, on top of what stood there: renew is how long that takes, readyAt
        /// when it's due (0: it was there from the start), last up to when it was counted before.
        /// </summary>
        public static int Regrown(double renew, double readyAt, double last, double from, double end)
        {
            if (renew <= 0.0) return 0;
            double since = last >= from ? last : readyAt > from ? readyAt : from + renew;
            return Math.Max(0, (int)Math.Floor((end - since) / renew + 0.01));
        }

        /// <summary>The wood a trip takes for the shaft: none while the open rock has enough for all of them.</summary>
        public static int Props(float surface, float aDay, int days, bool shaft) => shaft && surface < aDay * days ? PropsADay * days : 0;

        /// <summary>The load's factor of the shaft for the wood that came along.</summary>
        public static float PropsFactor(int took, int need) => need <= 0 ? 1f : NoProps + (1f - NoProps) * Math.Min(1f, Math.Max(0, took) / (float)need);

        /// <summary>"Less than a day", "About 3 days": how long this crew has work.</summary>
        public static string Lasts(float left, float aDay)
        {
            if (left < 1f || aDay <= 0f) return "Used up";
            float d = left / aDay;
            return d < 0.95f ? "Less than a day" : Math.Round(d) <= 1 ? "About a day" : $"About {Math.Round(d):0} days";
        }
    }
}
