using System;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// 0.124.4 test: the workers' "old copy" warnings. The stray copy is brand new (full durability, in no inventory, never
    /// placed). This notes, a few times per game, what put such an __0 on a villager, with the calls that led there.
    /// </summary>
    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.EquipItem))]
    internal static class EquipTrace
    {
        private static int s_told;

        private static void Prefix(Humanoid __instance, ItemDrop.ItemData __0)
        {
            try
            {
                if (s_told >= 4 || __0 == null) return;
                Villager v = __instance.GetComponent<Villager>();
                if (v == null || (v.PackReady && v.Pack.ContainsItem(__0))) return; // before its pack is ready: noted too
                if (__instance.GetInventory() != null && __instance.GetInventory().ContainsItem(__0)) return;
                s_told++;
                string trace = Environment.StackTrace;
                Plugin.Log.LogWarning($"[equip trace] {v.VName} is putting on {__0.m_shared.m_name} from outside its pack:\n{trace}");
            }
            catch { }
        }
    }
}
