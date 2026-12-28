using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A villager's bow shot goes where the villager aimed: ahead of a moving enemy and high enough for the drop
    /// (CombatDriver.AimPoint). The game itself fires a creature's shot straight at the middle of its target, with no lead
    /// and nothing for the drop. So each arrow or bolt is aimed again as it's set off, from where it starts, at its real
    /// speed and at where the enemy is by then, with a spread of the same size as the game's (BowAimFix). A staff's shot
    /// keeps the game's direction unless that is further off than its spread allows: some are lobbed or fan out.
    /// </summary>
    internal static class ArrowAim
    {
        // the shot being fired now (between FireProjectileBurst's start and end)
        [ThreadStatic] private static Villager s_shooter;
        [ThreadStatic] private static float s_cone;
        [ThreadStatic] private static ItemDrop.ItemData s_ammo;
        [ThreadStatic] private static bool s_shootsAmmo;

        public static void Patch(Harmony h)
        {
            MethodInfo burst = AccessTools.Method(typeof(Attack), "FireProjectileBurst");
            MethodInfo setup = AccessTools.Method(typeof(Projectile), nameof(Projectile.Setup));
            if (burst == null || setup == null)
            {
                Plugin.Log.LogWarning("Attack.FireProjectileBurst or Projectile.Setup not found; villagers' arrows aren't checked against their aim");
                return;
            }
            // after ArrowFlight's prefix, so BetterArchery's accuracy (when it's matched) is what's read
            h.Patch(burst, prefix: new HarmonyMethod(typeof(ArrowAim), nameof(BurstPrefix)) { priority = Priority.Last },
                finalizer: new HarmonyMethod(typeof(ArrowAim), nameof(BurstFinalizer)));
            h.Patch(setup, prefix: new HarmonyMethod(typeof(ArrowAim), nameof(SetupPrefix)));
        }

        private static void BurstPrefix(Attack __instance, out bool __state)
        {
            __state = false;
            try
            {
                if (__instance == null || __instance.m_character == null || __instance.m_character.IsPlayer()) return;
                Villager v = __instance.m_character.GetComponent<Villager>();
                if (v == null || v.m_combat == null || !v.m_combat.HasShotAim) return;
                // bows, and now crossbows and staffs: only the shot it aimed (not a shield or summon cast just after)
                if (__instance.m_weapon == null || __instance.m_weapon != v.m_combat.ShotWeapon) return;
                // the weapon's and the ammo's spread together, as the game adds them (and as CombatBow's draw choice reads them)
                s_shootsAmmo = !string.IsNullOrEmpty(__instance.m_weapon.m_shared.m_ammoType);
                s_ammo = s_shootsAmmo ? __instance.m_ammoItem : null; // the one on the string: it has left the pack, maybe as the last
                Attack ammo = s_ammo?.m_shared?.m_attack;
                float acc = Mathf.Max(0f, __instance.m_projectileAccuracy + (ammo != null ? ammo.m_projectileAccuracy : 0f));
                float accMin = Mathf.Max(acc, __instance.m_projectileAccuracyMin + (ammo != null ? ammo.m_projectileAccuracyMin : 0f));
                if (__instance.m_bowDraw) s_cone = Mathf.Lerp(accMin, acc, Mathf.Pow(Mathf.Clamp01(v.m_combat.ShotDraw), 0.5f));
                else if (__instance.m_skillAccuracy) s_cone = Mathf.Lerp(accMin, acc, v.m_humanoid.GetSkillFactor(__instance.m_weapon.m_shared.m_skillType));
                else s_cone = acc;
                s_shooter = v;
                __state = true;
            }
            catch { }
        }

        private static Exception BurstFinalizer(bool __state, Exception __exception)
        {
            if (__state) { s_shooter = null; s_ammo = null; }
            return __exception;
        }

        // Positional: __0 the owner, __1 the velocity.
        private static void SetupPrefix(Projectile __instance, Character __0, ref Vector3 __1)
        {
            Villager v = s_shooter;
            if (v == null || __0 == null || __0 != v.m_humanoid || __instance == null) return;
            try
            {
                float speed = __1.magnitude;
                if (speed < 0.1f) return;
                Vector3 want = v.m_combat.AimNow(__instance.transform.position, speed, s_ammo) - __instance.transform.position;
                if (want.sqrMagnitude < 1f) return;
                want.Normalize();
                Vector3 got = __1 / speed;
                float off = Vector3.Angle(want, got);
                bool fix = VillagerConfig.BowAimFix.Value && (s_shootsAmmo || off > s_cone * 1.5f + 2f);
                FightLog.ArrowAimed(v, off, s_cone, fix);
                if (!fix) return;
                // the same kind of spread the game gives: up to the cone each way, up-down and left-right
                Vector3 side = Vector3.Cross(want, Vector3.up);
                if (side.sqrMagnitude < 0.001f) side = Vector3.right;
                side.Normalize();
                Vector3 dir = Quaternion.AngleAxis(UnityEngine.Random.Range(-s_cone, s_cone), side) * want;
                dir = Quaternion.AngleAxis(UnityEngine.Random.Range(-s_cone, s_cone), Vector3.up) * dir;
                __1 = dir.normalized * speed;
            }
            catch { }
        }
    }
}
