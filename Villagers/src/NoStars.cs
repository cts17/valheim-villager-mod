using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// Villagers are never starred. The game gives creatures stars when they spawn (a chance to level up, or the
    /// spawn command's level), which here would only add the game's health and damage on top of the mod's own levels.
    /// Any star level asked for a villager is taken as 1, and one already starred loses its stars when it loads.
    /// A villager's level (1 to 20) is the mod's own: vlg_level.
    /// </summary>
    internal static class NoStars
    {
        // and the battle test's raiders
        private static bool Never(Character c) => c.GetComponent<Villager>() != null || c.GetComponent<Raider>() != null;

        [HarmonyPatch(typeof(Character), nameof(Character.SetLevel))]
        private static class SetLevelPatch
        {
            private static void Prefix(Character __instance, ref int __0)
            {
                if (__0 > 1 && __instance != null && Never(__instance)) __0 = 1;
            }
        }

        [HarmonyPatch(typeof(Character), "Awake")]
        private static class AwakePatch
        {
            private static void Postfix(Character __instance)
            {
                if (__instance == null || __instance.m_level <= 1 || !Never(__instance)) return;
                ZNetView nv = __instance.m_nview;
                if (nv != null && nv.IsValid() && nv.IsOwner()) __instance.SetLevel(1);
                else __instance.m_level = 1;
            }
        }
    }
}
