using System;

namespace Villagers
{
    /// <summary>
    /// How far behind you companions keep, and when one that has stopped sets off again. No game in here, so the tests
    /// can run it.
    /// </summary>
    internal static class FollowRules
    {
        public const float Closest = 2.5f;   // no place in any formation is nearer to you than this
        public const float Slack = 2f;       // you get this much further off before one that stands follows

        // the shapes, by the number the wheel keeps on each follower (0 = auto)
        public const int Wedge = 1, Column = 2, Ring = 3, Spread = 4;

        /// <summary>
        /// A follower's place in a shape: metres behind you and to your right. 'keep' is the distance the nearest ones
        /// keep, 'idx' its place among your 'n' followers.
        /// </summary>
        public static void Place(int shape, int idx, int n, float keep, out float back, out float side)
        {
            keep = Math.Max(Closest, keep);
            switch (shape)
            {
                case Spread: // a line abreast, 3.5 m apart: room to swing and to shoot past each other
                    back = keep;
                    side = (idx - (n - 1) / 2f) * 3.5f;
                    break;
                case Column:
                    back = Along(idx, keep);
                    side = 0f;
                    break;
                case Ring:
                    double ang = idx / (double)Math.Max(1, n) * Math.PI * 2.0; // the first one behind you
                    back = (float)Math.Cos(ang) * keep;
                    side = (float)Math.Sin(ang) * keep;
                    break;
                default:
                    int row = idx / 2;
                    back = keep + 1.8f * row;
                    side = (idx % 2 == 0 ? -1f : 1f) * 1.8f * (row + 1);
                    break;
            }
        }

        /// <summary>How far back along your footsteps a follower in single file walks.</summary>
        public static float Along(int idx, float keep) => Math.Max(Closest, keep) + 1.8f * idx;

        /// <summary>
        /// Whether a follower stands where it is. It stops once it's in its place and you've stopped, or when you come
        /// towards it (so you can walk up to it, or past it, without it backing away). It sets off again when you're
        /// Slack metres further off than its place, or than where it stopped. 'held' is how far off you were when it
        /// stopped, negative while it's following.
        /// </summary>
        public static bool Stands(ref float held, float away, bool inPlace, bool youStopped, bool youCome, float keep)
        {
            keep = Math.Max(Closest, keep);
            if (held >= 0f)
            {
                if (away <= Math.Max(held, keep) + Slack) return true;
                held = -1f;
                return false;
            }
            if ((inPlace && youStopped) || (youCome && away <= keep + Slack)) { held = away; return true; }
            return false;
        }
    }
}
