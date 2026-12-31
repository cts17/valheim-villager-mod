namespace NpcVillages
{
    /// <summary>So much may be done in one frame, by everyone together.</summary>
    public sealed class FrameBudget
    {
        private int m_frame = -1, m_used;
        /// <summary>The most that was done in one frame since this was last looked at.</summary>
        public int Peak { get; private set; }

        /// <summary>One more in this frame? Counts it when there's room.</summary>
        public bool Take(int frame, int most)
        {
            if (frame != m_frame) { m_frame = frame; m_used = 0; }
            if (m_used >= most) return false;
            m_used++;
            if (m_used > Peak) Peak = m_used;
            return true;
        }

        public void Forget() { Peak = 0; }
    }
}
