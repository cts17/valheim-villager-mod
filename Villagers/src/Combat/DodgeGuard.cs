using System;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// 0.17.0: a villager in the middle of a roll isn't hurt by a swing that can be dodged, as a player rolling isn't.
    /// The damage is handled on the game that runs the villager, which is also where the roll is, so the check is local.
    /// Hits that can't be dodged (most area damage, fire on the ground) still land.
    /// </summary>
    internal static class DodgeGuard
    {
        /// <summary>From DamagePath (0.27.0), first: false = the hit misses.</summary>
        internal static bool Lands(Villager v, HitData __1)
        {
            try
            {
                if (__1 == null || !__1.m_dodgeable) return true;
                if (v == null || !v.IsRunHere || v.m_combat == null || !v.m_combat.Dodging) return true;
                if (VLog.On) VLog.Job(v, "combat", "a swing missed: rolled out of the way", 1f);
                FightLog.RollMissed(v); // 0.124.3
                return false;
            }
            catch { return true; }
        }
    }
}
