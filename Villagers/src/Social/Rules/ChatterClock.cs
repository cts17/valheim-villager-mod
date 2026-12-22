using System.Collections.Generic;

namespace Villagers
{
    /// <summary>
    /// When each player last heard a villager speak, so chatter keeps its distance. The gap runs from the end of the
    /// last words, and a talk of several lines is held as one from its first word to its last.
    /// </summary>
    internal class ChatterClock
    {
        private readonly Dictionary<long, float> m_until = new Dictionary<long, float>();

        /// <summary>This player hears someone until then. A shorter line inside a longer talk changes nothing.</summary>
        public void Hears(long player, float until)
        {
            if (!m_until.TryGetValue(player, out float had) || until > had) m_until[player] = until;
        }

        /// <summary>Something new may be said to this player: the last words ended at least this long ago.</summary>
        public bool May(long player, float now, float gap) => !m_until.TryGetValue(player, out float until) || now >= until + gap;

        public void Clear() => m_until.Clear();
    }
}
