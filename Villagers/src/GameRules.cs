using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Game rules the game only gives players, given to villagers too (ideas from a review of Offline
    /// Companions Reborn, MIT; this code is our own):
    ///   - their weapons, tools, shields and armour wear down like yours (GearWears)
    ///   - their blocks, hits and being hit don't shake your camera (NoCameraShake)
    ///   - they take fall damage like you (FallDamage), in Villager.TrackFall
    ///   - world modifiers that make enemies bigger and faster leave them alone: size in UndoWorldModifiers, speed in
    ///     Character_UpdateWalking_Speed
    /// </summary>
    internal static class GameRules
    {
        private static bool IsVillager(Character c) => c != null && c.GetComponent<Villager>() != null;

        // ---------- gear wear ----------
        // the game wears a player's weapon in Attack.DoMeleeAttack (only when the swing hit something) and in
        // Attack.ProjectileAttackTriggered (each shot), both times Game.m_durabilityRate (the world's durability setting),
        // behind a check that the attacker IsPlayer(). That one check is swapped for WearsGear, so villagers follow exactly
        // the player's rule.

        /// <summary>The game's "is this a player" check before weapon wear: players, and villagers while GearWears is on.</summary>
        private static bool WearsGear(Character c) =>
            c != null && (c.IsPlayer() || (VillagerConfig.GearWears.Value && IsVillager(c)));

        private static IEnumerable<CodeInstruction> SwapWearCheck(IEnumerable<CodeInstruction> instructions, string where)
        {
            var list = new List<CodeInstruction>(instructions);
            var isPlayer = AccessTools.Method(typeof(Character), nameof(Character.IsPlayer));
            var useDurability = AccessTools.Field(typeof(ItemDrop.ItemData.SharedData), nameof(ItemDrop.ItemData.SharedData.m_useDurability));
            var wearsGear = AccessTools.Method(typeof(GameRules), nameof(WearsGear));
            int swapped = 0;
            for (int i = 4; i < list.Count; i++)
            {
                // ldfld m_useDurability; brfalse; ldarg.0; ldfld m_character; callvirt IsPlayer
                if (!list[i].Calls(isPlayer) || !list[i - 4].LoadsField(useDurability)) continue;
                list[i].opcode = System.Reflection.Emit.OpCodes.Call;
                list[i].operand = wearsGear;
                swapped++;
            }
            if (swapped != 1) Plugin.Log.LogWarning($"Gear wear: expected one player check in {where}, found {swapped}; villagers' weapons may not wear there");
            return list;
        }

        /// <summary>A weapon that a swing or shot just broke is unequipped, and the villager takes the next best.</summary>
        private static void SwapIfBroken(Attack a, bool wasOk)
        {
            ItemDrop.ItemData w = a.m_weapon;
            if (!wasOk || w == null || w.m_durability > 0f || !(a.m_character is Humanoid h)) return;
            h.UnequipItem(w, false);
            Villager v = h.GetComponent<Villager>();
            if (v != null) v.EquipBest();
            VLog.Once("broke-" + h.GetInstanceID() + "-" + w.m_shared.m_name, $"a villager's {Localization.instance.Localize(w.m_shared.m_name)} broke");
        }

        private static bool WeaponOk(Attack a) =>
            a.m_weapon != null && a.m_weapon.m_shared.m_useDurability && a.m_weapon.m_durability > 0f
            && a.m_character != null && !a.m_character.IsPlayer() && IsVillager(a.m_character);

        [HarmonyPatch(typeof(Attack), nameof(Attack.DoMeleeAttack))]
        private static class Attack_DoMeleeAttack_Wear
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => SwapWearCheck(instructions, "Attack.DoMeleeAttack");
            private static void Prefix(Attack __instance, out bool __state) => __state = WeaponOk(__instance);
            private static void Postfix(Attack __instance, bool __state) => SwapIfBroken(__instance, __state);
        }

        [HarmonyPatch(typeof(Attack), nameof(Attack.ProjectileAttackTriggered))]
        private static class Attack_ProjectileAttackTriggered_Wear
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => SwapWearCheck(instructions, "Attack.ProjectileAttackTriggered");
            private static void Prefix(Attack __instance, out bool __state) => __state = WeaponOk(__instance);
            private static void Postfix(Attack __instance, bool __state) => SwapIfBroken(__instance, __state);
        }

        /// <summary>
        /// A block: the game already takes wear off the shield (or the weapon used to block) for any humanoid, so up to
        /// villagers' shields wore twice as fast. No extra wear here, only swapping a shield the block broke.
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

        /// <summary>From DamagePath: a hit on a villager starts and ends here.</summary>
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

        // the speed part. The game doesn't change a non-player's speed fields: every frame, Character.UpdateWalking
        // multiplies the speed it picked by Game.m_enemySpeedSize (outdoors only) and by
        // 1 + Game.m_worldLevel * m_worldLevelEnemyMoveSpeedMultiplier. For a villager the speed fields are divided by that
        // same factor for the length of the call and put back after, so they come out at their own speed.

        private static readonly HashSet<Character> s_villagers = new HashSet<Character>();
        internal static void Track(Character c, bool on) { if (c == null) return; if (on) s_villagers.Add(c); else s_villagers.Remove(c); }

        private struct Speeds { public float Walk, Run, Normal, Crouch; }

        [HarmonyPatch(typeof(Character), "UpdateWalking")]
        private static class Character_UpdateWalking_Speed
        {
            private static void Prefix(Character __instance, out Speeds __state)
            {
                __state = default;
                if (!s_villagers.Contains(__instance)) return;
                float f = 1f;
                bool worldLevel = Game.m_worldLevel > 0 && Game.instance != null;
                if ((Game.m_enemySpeedSize != 1f || worldLevel) && VillagerConfig.IgnoreWorldModifiers.Value)
                {
                    if (!__instance.InInterior()) f *= Game.m_enemySpeedSize;
                    if (worldLevel) f *= 1f + Game.m_worldLevel * Game.instance.m_worldLevelEnemyMoveSpeedMultiplier;
                }
                bool stroll = false; // a wanderer at ease walks (Approach)
                float run = 1f; // levels make running (only running) a little faster
                // UsefulPaths' speed for the ground underfoot (the fields are divided by f, so a boost divides it)
                if (__instance.TryGetComponent(out Villager v))
                {
                    if (v.PathSpeed > 0.01f) f /= v.PathSpeed;
                    // sprinting after catching up (1 when not); A follower is 30% faster anyway
                    f /= Mathf.Max(CatchUpSprint.Factor(v), FollowerPace(v));
                    f /= EpicLootEffects.SpeedFactor(v); // Epic Loot's Modify Movement Speed
                    run = LevelPerks.RunFactor(v);
                    stroll = Approach.Strolls(v);
                }
                if (f <= 0.01f || (Mathf.Abs(f - 1f) < 0.001f && Mathf.Abs(run - 1f) < 0.001f && !stroll)) return;
                __state = new Speeds { Walk = __instance.m_walkSpeed, Run = __instance.m_runSpeed, Normal = __instance.m_speed, Crouch = __instance.m_crouchSpeed };
                __instance.m_walkSpeed /= f;
                __instance.m_runSpeed = __instance.m_runSpeed / f * run;
                __instance.m_speed /= f;
                __instance.m_crouchSpeed /= f;
                if (stroll) __instance.m_speed = __instance.m_runSpeed = __instance.m_walkSpeed;
            }

            private static Exception Finalizer(Character __instance, Speeds __state, Exception __exception)
            {
                if (__state.Normal > 0f)
                {
                    __instance.m_walkSpeed = __state.Walk;
                    __instance.m_runSpeed = __state.Run;
                    __instance.m_speed = __state.Normal;
                    __instance.m_crouchSpeed = __state.Crouch;
                }
                return __exception;
            }
        }

        /// <summary>A follower's speed against other villagers' (FollowerSpeed, 1.3 normally).</summary>
        internal static float FollowerPace(Villager v) =>
            v.CurrentMode == Villager.Mode.Follow && !v.IsDown ? Mathf.Clamp(VillagerConfig.FollowerSpeed.Value, 1f, 2f) : 1f;

        internal static void ResetWorld() { s_prefab = null; s_quiet = 0; s_villagers.Clear(); }
    }
}
