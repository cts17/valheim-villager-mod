using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// Showing gear a villager isn't wearing: a villager can show another helmet, chest, legs or cape than the one
    /// equipped (vlg_show_*, the item's hash, on the villager; set from the Looks window). Whoever runs them puts that
    /// name where the game saves what's worn, so every player sees it; armour still comes from what's really equipped.
    /// </summary>
    internal static class ShownGear
    {
        internal static readonly int[] K_Show =
        {
            "vlg_show_helmet".GetStableHashCode(), "vlg_show_chest".GetStableHashCode(),
            "vlg_show_legs".GetStableHashCode(), "vlg_show_cape".GetStableHashCode(),
        };

        private static int Shown(VisEquipment vis, int slot)
        {
            if (vis == null) return 0;
            return Looks.Shown(vis, slot); // your pick, else the job's look, else the real piece
        }

        // hands free (Looks.HandsFree): nothing in either hand
        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.SetRightItem))]
        private static class RightPatch { private static void Prefix(VisEquipment __instance, ref int __0) { if (Looks.HandsFree(__instance)) __0 = 0; } }

        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.SetLeftItem))]
        private static class LeftPatch { private static void Prefix(VisEquipment __instance, ref int __0) { if (Looks.HandsFree(__instance)) __0 = 0; } }

        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.SetHelmetItem))]
        private static class HelmetPatch { private static void Prefix(VisEquipment __instance, ref int __0) { int s = Shown(__instance, 0); if (s != 0) __0 = s == Looks.NoneHash ? 0 : s; } }

        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.SetChestItem))]
        private static class ChestPatch { private static void Prefix(VisEquipment __instance, ref int __0) { int s = Shown(__instance, 1); if (s != 0) __0 = s == Looks.NoneHash ? 0 : s; } }

        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.SetLegItem))]
        private static class LegPatch { private static void Prefix(VisEquipment __instance, ref int __0) { int s = Shown(__instance, 2); if (s != 0) __0 = s == Looks.NoneHash ? 0 : s; } }

        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.SetShoulderItem))]
        private static class CapePatch
        {
            private static void Prefix(VisEquipment __instance, ref int __0, ref int __1)
            {
                int s = Shown(__instance, 3);
                if (s == Looks.NoneHash) { __0 = 0; __1 = 0; } // no cape shows
                else if (s != 0) { __0 = s; __1 = Looks.CapeVariant(__instance); } // with its style
            }
        }
    }
}
