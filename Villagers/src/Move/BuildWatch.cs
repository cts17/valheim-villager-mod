using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// 0.65.0: counts building pieces appearing and going (placed, destroyed, or loaded and unloaded with the area), so
    /// what was learned about the ground around them (a trip found impossible) can be forgotten when it may have changed.
    /// </summary>
    internal static class BuildWatch
    {
        public static int Version;

        [HarmonyPatch(typeof(Piece), "Awake")]
        private static class Added { private static void Postfix() => Version++; }

        [HarmonyPatch(typeof(Piece), "OnDestroy")]
        private static class Removed { private static void Prefix() => Version++; }
    }
}
