using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// How a villager's arrow really flies, and BetterArchery (by ishid4) for villagers.
    ///
    /// BetterArchery changes the player's arrows only: a faster arrow (its "Set Arrow Velocity", 70 by default, vanilla
    /// 60), more gravity (its "Set Arrow Gravity", 15, vanilla 5), a tighter spread at full draw ("Set Arrow Accuracy",
    /// 0) and a small upward nudge to match its crosshair. Each of its patches first checks that the shooter is a player,
    /// and a villager isn't one, so villagers kept vanilla arrows while yours flew differently.
    ///
    /// With ArrowsLikeBetterArchery on and BetterArchery loaded, a villager's bow arrow gets the same speed, gravity and
    /// accuracy as yours, read from BetterArchery's own settings (so a change there carries over). The crosshair nudge
    /// isn't copied: villagers don't aim with a crosshair. Either way, an archer aims from the arrow's real speed and
    /// drop (CombatBow's AimPoint), so it hits with vanilla arrows or BetterArchery's. Ideas only: no BetterArchery code.
    ///
    /// BetterArchery also gives a player part of their arrows back; ArrowReturns does so for villagers, by the same settings.
    /// </summary>
    internal static class ArrowFlight
    {
        private const string BetterArcheryGuid = "ishid4.mods.betterarchery";
        private const string Section = "Arrow Improvements";
        private const string Returns = "Retrievable Arrows";
        private const float VanillaGravity = 5f;

        private static bool s_looked;
        private static ConfigEntry<bool> s_on;
        private static ConfigEntry<float> s_vel, s_grav, s_acc;
        private static ConfigEntry<bool> s_back;
        private static ConfigEntry<string> s_backList;
        private static ConfigEntry<float> s_backOther;
        private static string s_backText;
        private static Dictionary<string, ShotRules.Return> s_backs;

        private static void Look()
        {
            if (s_looked) return;
            s_looked = true;
            try
            {
                if (!Chainloader.PluginInfos.TryGetValue(BetterArcheryGuid, out PluginInfo info) || info?.Instance == null) return;
                ConfigFile cfg = info.Instance.Config;
                cfg.TryGetEntry(Section, "Enable Arrow Improvements", out s_on);
                cfg.TryGetEntry(Section, "Set Arrow Velocity", out s_vel);
                cfg.TryGetEntry(Section, "Set Arrow Gravity", out s_grav);
                cfg.TryGetEntry(Section, "Set Arrow Accuracy", out s_acc);
                cfg.TryGetEntry(Returns, "Enable Retrievable Arrows", out s_back);
                cfg.TryGetEntry(Returns, "Arrow Retrieve List", out s_backList);
                cfg.TryGetEntry(Returns, "Unlisted Ammo Retrieve Chance", out s_backOther);
                Plugin.Log.LogInfo($"BetterArchery found: villagers' arrows {(VillagerConfig.ArrowsLikeBetterArchery.Value ? "match" : "don't match")} its arrow settings (ArrowsLikeBetterArchery).");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Couldn't read BetterArchery's settings: " + e.Message); }
        }

        /// <summary>BetterArchery is loaded with its arrow changes on.</summary>
        internal static bool BetterArcheryOn
        {
            get
            {
                Look();
                return (s_vel != null || s_grav != null) && (s_on == null || s_on.Value);
            }
        }

        /// <summary>Villagers' arrows take BetterArchery's speed, gravity and accuracy.</summary>
        internal static bool Matching => VillagerConfig.ArrowsLikeBetterArchery.Value && BetterArcheryOn;

        /// <summary>The item this arrow comes back as, by BetterArchery's own chance for it, or null when it's gone.</summary>
        internal static string ComesBackAs(ItemDrop.ItemData ammo)
        {
            Look();
            if (!VillagerConfig.ArrowsLikeBetterArchery.Value || s_back == null || !s_back.Value || s_backList == null) return null;
            string name = ammo != null && ammo.m_dropPrefab ? ammo.m_dropPrefab.name : null;
            if (string.IsNullOrEmpty(name)) return null;
            string text = s_backList.Value ?? "";
            if (s_backs == null || text != s_backText) { s_backs = ShotRules.ReadReturns(text); s_backText = text; }
            if (!s_backs.TryGetValue(name, out ShotRules.Return r))
            {
                if (s_backOther == null || ammo.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Ammo) return null;
                r = new ShotRules.Return { Chance = s_backOther.Value, Item = name };
            }
            return UnityEngine.Random.value < r.Chance ? r.Item : null;
        }

        private static bool IsBow(ItemDrop.ItemData w) => w?.m_shared != null && w.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Bow;

        /// <summary>The arrow's speed at this much draw (0 to 1), as the game will launch it: the bow's and the arrow's together.</summary>
        internal static float Speed(ItemDrop.ItemData w, ItemDrop.ItemData ammo, float drawPct)
        {
            Attack a = w.m_shared.m_attack;
            float max = a.m_projectileVel;
            if (Matching && IsBow(w) && s_vel != null) max = s_vel.Value;
            float min = a.m_projectileVelMin;
            AnimationCurve curve = a.m_drawVelocityCurve;
            Attack am = ammo?.m_shared?.m_attack;
            if (am != null && am.m_attackProjectile != null)
            {
                max += am.m_projectileVel;
                min += am.m_projectileVelMin;
                curve = am.m_drawVelocityCurve;
            }
            drawPct = Mathf.Clamp01(drawPct);
            return Mathf.Max(5f, Mathf.Lerp(min, max, curve != null ? curve.Evaluate(drawPct) : drawPct));
        }

        /// <summary>
        /// A shot with no draw (a crossbow bolt, a staff's fireball): the game launches it at the weapon's speed plus its
        /// ammo's, whatever the skill. 0 when it has no projectile to aim.
        /// </summary>
        internal static float ShotSpeed(ItemDrop.ItemData w, ItemDrop.ItemData ammo)
        {
            Attack a = w?.m_shared?.m_attack;
            if (a == null) return 0f;
            Attack am = ammo?.m_shared?.m_attack;
            bool projectile = a.m_attackProjectile != null || (am != null && am.m_attackProjectile != null);
            return projectile ? a.m_projectileVel + (am != null ? am.m_projectileVel : 0f) : 0f;
        }

        /// <summary>The arrow's gravity: its projectile's own, or BetterArchery's for a bow arrow.</summary>
        internal static float Gravity(ItemDrop.ItemData w, ItemDrop.ItemData ammo)
        {
            if (Matching && IsBow(w) && s_grav != null) return Mathf.Max(0f, s_grav.Value);
            GameObject prefab = ammo?.m_shared?.m_attack?.m_attackProjectile ?? w?.m_shared?.m_attack?.m_attackProjectile;
            Projectile p = prefab != null ? prefab.GetComponent<Projectile>() : null;
            return p != null ? Mathf.Max(0f, p.m_gravity) : VanillaGravity;
        }

        private static bool VillagerBow(Attack a, out ItemDrop.ItemData w)
        {
            w = null;
            if (a?.m_character == null || a.m_character.IsPlayer() || !a.m_character.TryGetComponent(out Villager _)) return false;
            w = a.m_character is Humanoid h ? h.GetCurrentWeapon() : null;
            return IsBow(w) && Matching;
        }

        private struct Saved { public bool On; public float Vel, Acc; }

        /// <summary>A villager's bow shot: BetterArchery's speed and accuracy for this shot (put back afterwards).</summary>
        [HarmonyPatch(typeof(Attack), "FireProjectileBurst")]
        private static class Attack_FireProjectileBurst_Villager
        {
            private static void Prefix(Attack __instance, out Saved __state)
            {
                __state = default;
                if (!VillagerBow(__instance, out _)) return;
                __state = new Saved { On = true, Vel = __instance.m_projectileVel, Acc = __instance.m_projectileAccuracy };
                if (s_vel != null) __instance.m_projectileVel = s_vel.Value;
                if (s_acc != null && s_acc.Value >= 0f) __instance.m_projectileAccuracy = s_acc.Value;
                s_firing++;
            }

            private static Exception Finalizer(Attack __instance, Saved __state, Exception __exception)
            {
                if (__state.On)
                {
                    __instance.m_projectileVel = __state.Vel;
                    __instance.m_projectileAccuracy = __state.Acc;
                    s_firing--;
                }
                return __exception;
            }
        }

        [ThreadStatic] private static int s_firing;

        /// <summary>...and BetterArchery's gravity on the arrow it lets go.</summary>
        [HarmonyPatch(typeof(Projectile), nameof(Projectile.Setup))]
        private static class Projectile_Setup_Gravity
        {
            private static void Postfix(Projectile __instance)
            {
                if (s_firing <= 0 || s_grav == null) return;
                if (!__instance.name.Contains("bow_projectile")) return; // arrows only, as BetterArchery does
                __instance.m_gravity = s_grav.Value;
            }
        }
    }
}
