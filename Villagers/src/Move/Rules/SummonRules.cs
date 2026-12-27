// Pure rules: no UnityEngine, no game types (the rules tests compile this file on its own).
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>The summon key pressed over and over: companions come whatever holds them back.</summary>
    internal class SummonPresses
    {
        public const int Insist = 3;
        public const float Within = 5f;
        private readonly Queue<float> m_at = new Queue<float>();

        /// <summary>A press now. True when it's the third (or later) within 5 seconds.</summary>
        public bool Press(float now)
        {
            while (m_at.Count > 0 && (now - m_at.Peek() > Within || m_at.Peek() > now)) m_at.Dequeue();
            m_at.Enqueue(now);
            return m_at.Count >= Insist;
        }
    }

    /// <summary>Who counts as left behind, looked at each time the server sends where everyone is.</summary>
    internal class LeftWatch<TId>
    {
        /// <summary>Behind this long before a word is said: they may still be on their way through the portal.</summary>
        public const float After = 6f;
        private readonly Dictionary<TId, float> m_since = new Dictionary<TId, float>();
        private readonly HashSet<TId> m_told = new HashSet<TId>();

        /// <summary>True once per time they're left, when they've been behind long enough to say so.</summary>
        public bool Look(TId id, bool behind, float now)
        {
            if (!behind) { Forget(id); return false; }
            if (!m_since.TryGetValue(id, out float since)) { m_since[id] = now; return false; }
            return now - since >= After && m_told.Add(id);
        }

        /// <summary>You've been told already (at the portal).</summary>
        public void Told(TId id) { m_told.Add(id); }
        public bool Knows(TId id) => m_told.Contains(id);
        public void Forget(TId id) { m_since.Remove(id); m_told.Remove(id); }
        public void Clear() { m_since.Clear(); m_told.Clear(); }
    }
}
