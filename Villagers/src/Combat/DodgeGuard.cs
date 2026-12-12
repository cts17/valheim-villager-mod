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
        public static void Patch(Harmony h)
        {
            try
            {
                var m = AccessTools.Method(typeof(Character), "RPC_Damage");
                if (m == null) { Plugin.Log.LogWarning("Character.RPC_Damage not found; villagers' rolls won't avoid hits"); return; }
                h.Patch(m, prefix: new HarmonyMethod(typeof(DodgeGuard), nameof(Prefix)));
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Could not set up dodging: {e.Message}"); }
        }

        // Positional, as in FocusFire: __instance and the hit (second argument). False = the hit misses.
        private static bool Prefix(Character __instance, HitData __1)
        {
            try
            {
                if (__instance == null || __1 == null || !__1.m_dodgeable) return true;
                Villager v = __instance.GetComponent<Villager>();
                if (v == null || !v.IsRunHere || v.m_combat == null || !v.m_combat.Dodging) return true;
                VLog.Job(v, "combat", "a swing missed: rolled out of the way", 1f);
                return false;
            }
            catch { return true; }
        }
    }
}
