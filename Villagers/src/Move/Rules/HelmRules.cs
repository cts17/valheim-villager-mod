using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>
    /// Steering a ship, as plain sums: how far off course it is, where the rudder goes, how much sail, which way has room and
    /// wind. No game code here, so the tests can sail a make-believe ship with it. Headings are degrees clockwise from north.
    /// </summary>
    internal static class HelmRules
    {
        public const float FullRudderAt = 35f;  // this far off course, the rudder is hard over
        private const float Ease = 0.055f;      // taken off the rudder for each degree a second she already turns
        private const float RudderRate = 1.6f;  // how fast the rudder moves, in full throws a second

        public const int Stop = 0, Row = 2, Half = 3, Full = 4; // the game's own order: stop, back, slow, half, full

        /// <summary>From one heading to another the short way round: right is positive, -180 to 180.</summary>
        public static float Off(float from, float to)
        {
            float d = (to - from) % 360f;
            if (d > 180f) d -= 360f;
            if (d <= -180f) d += 360f;
            return d;
        }

        public static float Wrap(float deg)
        {
            deg %= 360f;
            return deg < 0f ? deg + 360f : deg;
        }

        /// <summary>
        /// Where the rudder goes now. off: degrees to turn, right positive. turning: degrees a second she turns already, right
        /// positive. A ship goes on turning after the rudder is straight, so it's taken off before she points the right way.
        /// </summary>
        public static float Rudder(float off, float turning, float was, float dt)
        {
            float want = Clamp(off / FullRudderAt - turning * Ease, -1f, 1f);
            float step = RudderRate * dt;
            return Clamp(want, was - step, was + step);
        }

        /// <summary>
        /// How hard the wind pushes with the bow on this heading and the wind blowing toward 'windTo': 0 in the wedge into the
        /// wind, 1 at best. Only for choosing a way to test: the ship's own answer is asked for once she sails.
        /// </summary>
        public static float WindPush(float heading, float windTo)
        {
            double into = -Math.Cos(Off(heading, windTo) * Math.PI / 180.0); // 1: straight into it
            float side = 0.7f + 0.3f * (1f - (float)Math.Abs(into));
            float lost = Clamp(((float)into - 0.75f) / 0.05f, 0f, 1f);
            return side * (1f - lost);
        }

        /// <summary>Sails while the wind pushes, oars while it doesn't. Between the two marks it stays as it was, so it doesn't flap.</summary>
        public static int SailOrRow(float push, int was) =>
            push < 0.1f ? Row : push > 0.3f ? Half : was == Half ? Half : Row;

        /// <summary>
        /// The heading nearest 'want' with this much room and, when sails must do it, wind all the way round from the bow to it.
        /// room gives the metres of deep water on a heading. False: no such way; the one with the most room is given.
        /// </summary>
        public static bool PickWay(float want, float bow, float windTo, bool sails, float need, Func<float, float> room, out float way, out float got) =>
            PickWay(want, bow, h => WindPush(h, windTo), sails, need, room, out way, out got);

        /// <summary>The same, with the wind's push on each heading as the ship herself has it (skills and other mods can change it).</summary>
        public static bool PickWay(float want, float bow, Func<float, float> push, bool sails, float need, Func<float, float> room, out float way, out float got)
        {
            way = want;
            got = -1f;
            float most = -1f, mostWay = want;
            for (int i = 0; i < 24; i++)
            {
                float h = Wrap(want + ((i + 1) / 2) * 15f * (i % 2 == 0 ? 1f : -1f)); // want, then 15 to each side, 30...
                if (sails && !WindAllTheWay(bow, h, push)) continue;
                float r = room(h);
                if (r > most) { most = r; mostWay = h; }
                if (r < need) continue;
                way = h;
                got = r;
                return true;
            }
            way = mostWay;
            got = most;
            return false;
        }

        /// <summary>No dead wedge between the bow and that heading, turning the short way.</summary>
        public static bool WindAllTheWay(float bow, float to, Func<float, float> push)
        {
            float turn = Off(bow, to);
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(turn) / 10f));
            for (int i = 0; i <= steps; i++)
                if (push(Wrap(bow + turn * i / steps)) < 0.2f) return false;
            return true;
        }

        public static float Clamp(float x, float lo, float hi) => x < lo ? lo : x > hi ? hi : x;
    }

    /// <summary>
    /// How well a course was held: when she first settled on it (within 10 degrees for 3 seconds), and how she did after that.
    /// </summary>
    internal sealed class CourseWatch
    {
        public const float Good = 10f, SettleFor = 3f;

        private float m_goodSince = -1f;
        private int m_all, m_in;

        public float SettledAt { get; private set; } = -1f;
        public bool Settled => SettledAt >= 0f;
        public float Worst { get; private set; }
        /// <summary>The share of the time since then she was within 10 degrees, 0 to 1.</summary>
        public float Share => m_all == 0 ? 0f : (float)m_in / m_all;

        /// <summary>One look, the same time apart each time. t in seconds.</summary>
        public void Look(float t, float off)
        {
            off = Math.Abs(off);
            if (!Settled)
            {
                if (off > Good) { m_goodSince = -1f; return; }
                if (m_goodSince < 0f) m_goodSince = t;
                if (t - m_goodSince >= SettleFor) SettledAt = t;
                return;
            }
            m_all++;
            if (off <= Good) m_in++;
            if (off > Worst) Worst = off;
        }

        /// <summary>A wave may push her a little further for a moment, but no more than that.</summary>
        public bool Held => Settled && m_all > 0 && Share >= 0.97f && Worst <= 20f;
    }

    /// <summary>How long after a moment (the ship changing PCs) she was off course: until 2 seconds on end within 10 degrees.</summary>
    internal sealed class BackOnCourse
    {
        private readonly float m_from;
        private float m_goodSince = -1f;
        public BackOnCourse(float from) { m_from = from; }

        /// <summary>Seconds it took, or -1 while it isn't known.</summary>
        public float Took { get; private set; } = -1f;

        public void Look(float t, float off)
        {
            if (Took >= 0f || t < m_from) return;
            if (Math.Abs(off) > CourseWatch.Good) { m_goodSince = -1f; return; }
            if (m_goodSince < 0f) m_goodSince = t;
            if (t - m_goodSince >= 2f) Took = m_goodSince - m_from;
        }
    }

    /// <summary>
    /// Hops: how far each new place is from where her speed would have put her. A ship sailing along gives next to nothing; one
    /// put somewhere else (by a change of PC, say) gives the distance she jumped.
    /// </summary>
    internal sealed class HopWatch
    {
        private float m_x, m_z, m_vx, m_vz;
        private int m_n;
        public float Biggest { get; private set; }
        public float Last { get; private set; }

        public void Look(float x, float z, float dt)
        {
            if (dt <= 0f) return;
            float vx = (x - m_x) / dt, vz = (z - m_z) / dt;
            if (m_n >= 2)
            {
                float ex = x - (m_x + m_vx * dt), ez = z - (m_z + m_vz * dt);
                Last = (float)Math.Sqrt(ex * ex + ez * ez);
                if (Last > Biggest) Biggest = Last;
            }
            m_vx = vx; m_vz = vz; m_x = x; m_z = z;
            m_n++;
        }

        /// <summary>Forgets the biggest so far (a new part of the test starts).</summary>
        public void Clear() { Biggest = 0f; }
    }

    /// <summary>A mean and how many it was made of.</summary>
    internal struct Mean
    {
        public double Sum;
        public int N;
        public void Add(double x) { Sum += x; N++; }
        public double Value => N == 0 ? 0.0 : Sum / N;
    }
}
