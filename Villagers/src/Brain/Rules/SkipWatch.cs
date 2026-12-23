namespace Villagers
{
    /// <summary>
    /// Notices the night being slept through: the world's clock running far ahead of real time. The game runs the clock
    /// forward over about 12 seconds; the other players' games hear of it in jumps every two. No game in here, so the
    /// tests can run it. Time is in seconds.
    /// </summary>
    internal sealed class SkipWatch
    {
        public enum News { None, Started, Ended }

        private const float Jump = 6f;    // this far ahead of real time within a look or two: a skip
        private const float Settled = 3f; // no more jumps for this long: over
        private const float Calm = 5f;    // the clock must have run normally this long first (joining a world jumps it too)

        private const double Behind = 30.0; // a paused world falls behind without end; only this much is remembered

        private double m_net;
        private double m_from;
        private float m_real;
        private float m_calmSince;
        private double m_ahead;
        private float m_lastJump;
        private bool m_known;

        /// <summary>A skip is going on.</summary>
        public bool Skipping { get; private set; }
        /// <summary>The world's time when the last skip began, and when it ended.</summary>
        public double From { get; private set; }
        public double To { get; private set; }

        public void Reset() { m_known = false; Skipping = false; m_ahead = 0; }

        /// <summary>A look at both clocks, a few times a second.</summary>
        public News Look(double net, float real)
        {
            if (!m_known || real < m_real || net < m_net - 1.0)
            {
                bool was = Skipping; // the clock went back, or this is the first look: start over
                m_known = true;
                m_net = net;
                m_real = real;
                m_calmSince = real;
                m_ahead = 0;
                Skipping = false;
                if (was) To = net;
                return was ? News.Ended : News.None;
            }
            double gained = net - m_net - (real - m_real);
            float step = real - m_real;
            double before = m_net;
            m_net = net;
            m_real = real;
            if (Skipping)
            {
                if (gained > 0.5) m_lastJump = real;
                if (real - m_lastJump < Settled) return News.None;
                Skipping = false;
                To = net;
                m_ahead = 0;
                m_calmSince = real;
                return News.Ended;
            }
            // small differences come and go; what counts is how far ahead it has run over the last couple of seconds.
            if (m_ahead <= 0) m_from = before;
            // A game that hung for a while hears the time it missed all at once: what it fell behind is set against that.
            m_ahead += gained;
            m_ahead = m_ahead > 0 ? System.Math.Max(0, m_ahead - step) : System.Math.Min(0, System.Math.Max(m_ahead, -Behind) + System.Math.Min(step, 0.5f)); // forgets a second for each second
            if (m_ahead < Jump) return News.None;
            m_ahead = 0;
            if (real - m_calmSince < Calm) { m_calmSince = real; return News.None; } // the world's time only just arrived
            From = m_from;
            Skipping = true;
            m_lastJump = real;
            return News.Started;
        }

        /// <summary>The first dawn after this time, for days of this length (the game's dawn is 0.15 of the way into its day).</summary>
        public static double DawnAfter(double time, double dayLength)
        {
            double day = System.Math.Floor(time / dayLength - 0.15);
            return (day + 1 + 0.15) * dayLength;
        }

        /// <summary>The skip from one time to another took them past a dawn (or right up to it).</summary>
        public static bool SleptTillDawn(double from, double to, double dayLength) => to >= DawnAfter(from, dayLength) - 5.0;
    }
}
