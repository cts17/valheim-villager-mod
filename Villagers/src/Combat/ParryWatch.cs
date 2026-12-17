using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// 0.124.4: tells a villager the moment it parries (a blocked hit in the parry moment, with a shield or weapon that
    /// parries), so it counters at once (CombatDriver.NoteParried). Only on the game that runs the villager.
    /// </summary>
    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.BlockAttack))]
    internal static class ParryWatch
    {
        private static void Prefix(Humanoid __instance, out bool __state)
        {
            __state = false;
            try
            {
                if (__instance == null || __instance.IsPlayer() || !__instance.IsBlocking()) return;
                ItemDrop.ItemData blocker = __instance.GetCurrentBlocker();
                __state = blocker != null && blocker.m_shared.m_timedBlockBonus > 1f
                          && __instance.m_blockTimer != -1f && __instance.m_blockTimer < 0.25f;
            }
            catch { }
        }

        private static void Postfix(Humanoid __instance, bool __result, bool __state)
        {
            if (!__state || !__result) return;
            try
            {
                Villager v = __instance.GetComponent<Villager>();
                if (v != null && v.IsRunHere && v.m_combat != null) v.m_combat.NoteParried();
            }
            catch { }
        }
    }
}
