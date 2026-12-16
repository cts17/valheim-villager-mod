using System;
using System.Reflection;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// 0.117.0: a villager's thrown spear never leaves their pack. The throw still flies and hits as before, but the game
    /// doesn't take the spear out of their inventory, and the spear doesn't land as an item to pick up (which would make
    /// a second one). This also ends the gear checks and "item is not in this container" warnings that came from a spear
    /// leaving the pack and coming back mid-fight.
    /// </summary>
    internal static class KeepThrownSpear
    {
        [ThreadStatic] private static int s_keeping;

        private static readonly FieldInfo SpawnItem = AccessTools.Field(typeof(Projectile), "m_spawnItem");
        private static readonly FieldInfo RespawnOnHit = AccessTools.Field(typeof(Projectile), "m_respawnItemOnHit");

        [HarmonyPatch(typeof(Attack), "OnAttackTrigger")]
        private static class Attack_OnAttackTrigger_Keep
        {
            private static void Prefix(Attack __instance, out bool __state)
            {
                __state = false;
                if (!__instance.m_consumeItem || __instance.m_attackType != Attack.AttackType.Projectile) return;
                if (__instance.m_character == null || __instance.m_character.IsPlayer() || !__instance.m_character.TryGetComponent(out Villager _)) return;
                __instance.m_consumeItem = false; // put back in the finalizer: the attack belongs to the weapon's shared data
                s_keeping++;
                __state = true;
            }

            private static Exception Finalizer(Attack __instance, bool __state, Exception __exception)
            {
                if (__state)
                {
                    __instance.m_consumeItem = true;
                    s_keeping--;
                }
                return __exception;
            }
        }

        [HarmonyPatch(typeof(Projectile), nameof(Projectile.Setup))]
        private static class Projectile_Setup_Keep
        {
            private static void Postfix(Projectile __instance)
            {
                if (s_keeping <= 0) return;
                SpawnItem?.SetValue(__instance, null);
                if (RespawnOnHit != null && RespawnOnHit.FieldType == typeof(bool)) RespawnOnHit.SetValue(__instance, false);
            }
        }
    }
}
