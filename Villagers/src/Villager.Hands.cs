using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What their hands do at work, for show: the game's own animation for the station they're at (hammering at a forge,
    /// stirring a cauldron), or one reach of the hand.
    /// </summary>
    public partial class Villager
    {
        private const string CraftAnim = "crafting"; // the game's name for it; which one is the station's m_useAnimation
        private const float AtStationFor = 1.2f;     // the work timer may be a second apart
        private float m_atStationUntil;

        /// <summary>Works at the station. Called again for as long as it lasts: it ends by itself soon after the last call.</summary>
        internal void WorkAt(CraftingStation st)
        {
            if (!st || m_humanoid.m_zanim == null || m_pose.Active) return;
            m_atStationUntil = Time.time + AtStationFor;
            m_humanoid.m_zanim.SetInt(CraftAnim, st.m_useAnimation);
        }

        /// <summary>One reach of the hand: putting something down, or taking it.</summary>
        internal void HandMove()
        {
            HandsOff();
            if (m_humanoid.m_zanim != null && !m_pose.Active) m_humanoid.m_zanim.SetTrigger("interact");
        }

        internal void HandsOff()
        {
            if (m_atStationUntil <= 0f) return;
            m_atStationUntil = 0f;
            if (m_humanoid.m_zanim != null) m_humanoid.m_zanim.SetInt(CraftAnim, 0);
        }

        /// <summary>Every frame, on the game that runs them: stops when the work did, or when they walk off.</summary>
        private void HandsTick()
        {
            if (m_atStationUntil > 0f && (Time.time > m_atStationUntil || m_mover.Walking || InCombat)) HandsOff();
        }

        /// <summary>This game runs them now: whoever did before may have left them hammering.</summary>
        private void HandsTaken()
        {
            m_atStationUntil = 0f;
            if (m_humanoid.m_zanim != null) m_humanoid.m_zanim.SetInt(CraftAnim, 0);
        }
    }
}
