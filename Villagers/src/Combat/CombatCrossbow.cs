using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Crossbows. The game only fires a weapon that needs reloading when its wielder says it's loaded, and for anything
    /// that isn't a player it always says no: a villager with an arbalest had every shot refused. Now a villager loads
    /// it like a player: the reload takes the weapon's own time (shorter with skill, as for you), uses its stamina while
    /// it lasts, and plays the reload; the shot empties it again (the game's own call when the bolt leaves).
    /// </summary>
    internal partial class CombatDriver
    {
        private ItemDrop.ItemData m_loaded;      // the crossbow loaded now, or null
        private ItemDrop.ItemData m_reloading;   // the crossbow being loaded
        private float m_reloadDone;
        private string m_reloadAnim;

        internal static bool NeedsReload(ItemDrop.ItemData w) => w?.m_shared?.m_attack != null && w.m_shared.m_attack.m_requiresReload;

        /// <summary>For the game's own check (CrossbowPatch).</summary>
        internal bool WeaponLoaded => m_loaded != null && m_loaded == V.m_humanoid.GetCurrentWeapon();

        /// <summary>The game emptied it (a shot, or it was put away).</summary>
        internal void Unload()
        {
            m_loaded = null;
            StopReload();
        }

        private void StopReload()
        {
            if (m_reloading == null) return;
            m_reloading = null;
            if (!string.IsNullOrEmpty(m_reloadAnim)) V.m_humanoid.m_zanim?.SetBool(m_reloadAnim, false);
            m_reloadAnim = null;
        }

        /// <summary>
        /// Each frame with a crossbow in hand that isn't loaded: loads it. True while it's loading (no shot yet); it may
        /// still walk while it loads, as you can.
        /// </summary>
        private bool ReloadTick(ItemDrop.ItemData w, float dt)
        {
            if (!NeedsReload(w)) { StopReload(); return false; }
            if (WeaponLoaded) return false;
            Humanoid h = V.m_humanoid;
            Attack a = w.m_shared.m_attack;
            if (m_reloading != w)
            {
                StopReload();
                if (h.InAttack()) return true;
                if (CombatRole.AmmoFor(V.Pack.GetAllItems(), w) == null) return false; // no bolts: OutOfAmmo deals with it
                float skill = h.GetSkillFactor(w.m_shared.m_skillType);
                m_reloading = w;
                m_reloadDone = Time.time + Mathf.Max(0.3f, Mathf.Lerp(a.m_reloadTime, a.m_reloadTime * 0.5f, skill));
                m_reloadAnim = a.m_reloadAnimation;
                if (!string.IsNullOrEmpty(m_reloadAnim)) h.m_zanim?.SetBool(m_reloadAnim, true);
                SetBlock(false);
            }
            if (VillagerConfig.Stamina.Value && a.m_reloadStaminaDrain > 0f)
            {
                float use = a.m_reloadStaminaDrain * dt;
                if (V.m_food.Stamina < use) { V.SetStatus("getting its breath to load the crossbow"); return true; } // paused, not lost
                V.m_food.UseStamina(use);
            }
            if (a.m_reloadEitrDrain > 0f) V.m_food.UseEitr(Mathf.Min(V.m_food.Eitr, a.m_reloadEitrDrain * dt));
            if (Time.time < m_reloadDone) { V.SetStatus($"loading the {Localization.instance.Localize(w.m_shared.m_name)}"); return true; }
            string anim = m_reloadAnim;
            StopReload();
            if (!string.IsNullOrEmpty(anim)) h.m_zanim?.SetTrigger(anim + "_done");
            m_loaded = w;
            return false;
        }
    }

    /// <summary>The game's "is it loaded" and "empty it" for villagers (players keep their own).</summary>
    internal static class CrossbowPatch
    {
        public static void Patch(Harmony h)
        {
            MethodInfo loaded = AccessTools.Method(typeof(Humanoid), "IsWeaponLoaded");
            MethodInfo reset = AccessTools.Method(typeof(Humanoid), "ResetLoadedWeapon");
            if (loaded == null || reset == null) { Plugin.Log.LogWarning("Humanoid.IsWeaponLoaded not found; villagers can't shoot crossbows"); return; }
            h.Patch(loaded, postfix: new HarmonyMethod(typeof(CrossbowPatch), nameof(LoadedPostfix)));
            h.Patch(reset, postfix: new HarmonyMethod(typeof(CrossbowPatch), nameof(ResetPostfix)));
        }

        private static void LoadedPostfix(Humanoid __instance, ref bool __result)
        {
            if (__result || __instance == null || __instance is Player) return;
            Villager v = __instance.GetComponent<Villager>();
            if (v != null && v.m_combat != null) __result = v.m_combat.WeaponLoaded;
        }

        private static void ResetPostfix(Humanoid __instance)
        {
            if (__instance == null || __instance is Player) return;
            Villager v = __instance.GetComponent<Villager>();
            v?.m_combat?.Unload();
        }
    }
}
