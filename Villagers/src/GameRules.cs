using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.26.0: game rules the game only gives players, given to villagers too (ideas from a review of Offline
    /// Companions Reborn, MIT; this code is our own):
    ///   - their weapons, tools, shields and armour wear down like yours (GearWears)
    ///   - their blocks, hits and being hit don't shake your camera (NoCameraShake)
    ///   - they take fall damage like you (FallDamage), in Villager.TrackFall
    ///   - world modifiers that make enemies bigger and faster leave them alone, in Villager.UndoWorldModifiers
    /// </summary>
    internal static class GameRules
    {
        private static bool IsVillager(Character c) => c != null && c.GetComponent<Villager>() != null;

        // ---------- gear wear ----------

        /// <summary>Takes wear off an item the way the game does for players; a broken weapon or shield is swapped for another.</summary>
        private static void Wear(Humanoid h, ItemDrop.ItemData it, float amount)
        {
            if (it == null || !it.m_shared.m_useDurability || amount <= 0f || !VillagerConfig.GearWears.Value) return;
            bool wasOk = it.m_durability > 0f;
            it.m_durability = Mathf.Max(0f, it.m_durability - amount);
            if (wasOk && it.m_durability <= 0f)
            {
                h.UnequipItem(it, false);
                Villager v = h.GetComponent<Villager>();
                if (v != null) v.EquipBest();
                VLog.Once("broke-" + h.GetInstanceID() + "-" + it.m_shared.m_name, $"a villager's {Localization.instance.Localize(it.m_shared.m_name)} broke");
            }
        }

        /// <summary>A swing or shot: the game takes wear off the player's weapon here.</summary>
        [HarmonyPatch(typeof(Attack), nameof(Attack.Start))]
        private static class Attack_Start_Patch
        {
            private static void Postfix(Attack __instance, bool __result)
            {
                if (!__result || __instance.m_character == null || __instance.m_character.IsPlayer() || __instance.m_weapon == null) return;
                if (!IsVillager(__instance.m_character)) return;
                Wear(__instance.m_character, __instance.m_weapon, __instance.m_weapon.m_shared.m_useDurabilityDrain);
            }
        }

        /// <summary>
        /// A block: the game already takes wear off the shield (or the weapon used to block) for any humanoid, so up to 0.39.0
        /// villagers' shields wore twice as fast. 0.40.0: no extra wear here, only swapping a shield the block broke.
        /// </summary>
        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.BlockAttack))]
        private static class Humanoid_BlockAttack_Patch
        {
            private static void Prefix(Humanoid __instance, out ItemDrop.ItemData __state)
            {
                __state = null;
                if (__instance.IsPlayer() || !IsVillager(__instance)) return;
                ItemDrop.ItemData blocker = __instance.GetCurrentBlocker();
                if (blocker != null && blocker.m_shared.m_useDurability && blocker.m_durability > 0f) __state = blocker;
            }

            private static void Postfix(Humanoid __instance, ItemDrop.ItemData __state)
            {
                if (__state == null || __state.m_durability > 0f || !VillagerConfig.GearWears.Value) return;
                __instance.UnequipItem(__state, false);
                Villager v = __instance.GetComponent<Villager>();
                if (v != null) v.EquipBest();
                VLog.Once("broke-" + __instance.GetInstanceID() + "-" + __state.m_shared.m_name, $"a villager's {Localization.instance.Localize(__state.m_shared.m_name)} broke");
            }
        }

        // ---------- camera shake ----------
        // Effects made while a villager is hit, blocks, swings or their arrow lands have their camera shakers switched off
        // before they start.

        private static int s_quiet;

        /// <summary>From DamagePath (0.27.0): a hit on a villager starts and ends here.</summary>
        internal static void QuietBegin() => s_quiet++;
        internal static void QuietEnd() { if (s_quiet > 0) s_quiet--; }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.BlockAttack))]
        private static class Humanoid_BlockAttack_Quiet
        {
            private static void Prefix(Humanoid __instance, out bool __state) { __state = IsVillager(__instance); if (__state) s_quiet++; }
            private static Exception Finalizer(Exception __exception, bool __state) { if (__state) s_quiet--; return __exception; }
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.DoMeleeAttack))]
        private static class Attack_DoMeleeAttack_Quiet
        {
            private static void Prefix(Attack __instance, out bool __state) { __state = IsVillager(__instance.m_character); if (__state) s_quiet++; }
            private static Exception Finalizer(Exception __exception, bool __state) { if (__state) s_quiet--; return __exception; }
        }

        [HarmonyPatch(typeof(Projectile), nameof(Projectile.OnHit))]
        private static class Projectile_OnHit_Quiet
        {
            private static void Prefix(Projectile __instance, out bool __state) { __state = __instance.m_owner != null && IsVillager(__instance.m_owner); if (__state) s_quiet++; }
            private static Exception Finalizer(Exception __exception, bool __state) { if (__state) s_quiet--; return __exception; }
        }

        [HarmonyPatch(typeof(EffectList), nameof(EffectList.Create))]
        private static class EffectList_Create_Quiet
        {
            private static void Postfix(GameObject[] __result)
            {
                if (s_quiet <= 0 || __result == null || !VillagerConfig.NoCameraShake.Value) return;
                foreach (GameObject go in __result)
                {
                    if (go == null) continue;
                    foreach (CamShaker s in go.GetComponentsInChildren<CamShaker>(true)) s.enabled = false;
                }
            }
        }

        // ---------- world modifiers ----------

        private static Humanoid s_prefab;

        /// <summary>The villager prefab's own size and speeds, which world modifiers change on every non-player.</summary>
        internal static void UndoWorldModifiers(Villager v, bool speeds)
        {
            if (!VillagerConfig.IgnoreWorldModifiers.Value) return;
            if (s_prefab == null)
            {
                GameObject go = ZNetScene.instance ? ZNetScene.instance.GetPrefab(VillagerPrefab.PrefabName) : null;
                s_prefab = go ? go.GetComponent<Humanoid>() : null;
                if (s_prefab == null) return;
            }
            Transform t = v.transform;
            Vector3 scale = s_prefab.transform.localScale;
            if (t.localScale != scale) t.localScale = scale;
            if (!speeds) return;
            Humanoid h = v.m_humanoid;
            h.m_walkSpeed = s_prefab.m_walkSpeed;
            h.m_speed = s_prefab.m_speed;
            h.m_runSpeed = s_prefab.m_runSpeed;
            h.m_swimSpeed = s_prefab.m_swimSpeed;
            h.m_crouchSpeed = s_prefab.m_crouchSpeed;
            h.m_turnSpeed = s_prefab.m_turnSpeed;
            h.m_runTurnSpeed = s_prefab.m_runTurnSpeed;
        }

        internal static void ResetWorld() { s_prefab = null; s_quiet = 0; }
    }
}
