using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// With BetterArchery's retrievable arrows on, part of a villager's arrows and bolts come back, as a player's do. It only
    /// does so for the player at that PC. Same chances, read from its settings (ArrowFlight.ComesBackAs), rolled when the
    /// shot hits something. The arrow goes straight back into the pack, so nobody has to walk through a fight for it;
    /// with no room there, or when its last arrow is shot in a fight, it's left where it hit.
    /// </summary>
    [HarmonyPatch(typeof(Projectile), "OnHit")]
    internal static class ArrowReturns
    {
        private static void Prefix(Projectile __instance, out bool __state) => __state = __instance != null && !__instance.m_didHit;

        // Positional: __1 where it hit. A hit the game passed over (a friend, a bounce) leaves m_didHit off.
        private static void Postfix(Projectile __instance, bool __state, Vector3 __1)
        {
            try
            {
                if (!__state || __instance == null || !__instance.m_didHit || __instance.m_ammo == null || __instance.m_owner == null) return;
                if (__instance.m_owner.IsPlayer() || !__instance.m_owner.TryGetComponent(out Villager v) || !v.IsRunHere || !v.PackReady) return;
                string item = ArrowFlight.ComesBackAs(__instance.m_ammo);
                if (item == null) return;
                // that was its last one: it has turned to melee by now, and one arrow back would have it swap to and fro
                bool last = v.m_combat != null && v.m_combat.Target != null && v.AmmoCount(__instance.m_ammo.m_shared.m_ammoType) == 0;
                ItemUtil.AddOrDrop(last ? null : v.Pack, item, 1, __1);
            }
            catch (System.Exception e) { VLog.Once("arrow-back-" + e.GetType().Name, $"Couldn't give a villager an arrow back: {e}"); }
        }
    }
}
