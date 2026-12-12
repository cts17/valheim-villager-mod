using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.17.2: villagers take hits the way a player does.
    ///
    /// The game only applies body armor to players: Character.RPC_Damage checks IsPlayer() before it calls
    /// GetBodyArmor() and ApplyArmor(). Villagers are Humanoids, not Players, so the armor they wore did nothing and a
    /// boss hit landed in full. The same method also treats anything that isn't a player as a monster: a hit on a
    /// "creature" that isn't alerted can count as a sneak attack (the attack's backstab bonus, several times the damage),
    /// and a staggered creature takes double damage. Villagers are driven by our own combat code, so their MonsterAI
    /// often isn't "alerted", and both bonuses could land on them.
    ///
    /// The fix, on the game that runs the villager only:
    ///  - before the hit is worked out, its backstab bonus is set to 1 (no sneak-attack bonus), and whether the villager
    ///    is staggered is noted;
    ///  - right after the game applies damage resistances (HitData.ApplyResistance, the spot where a player's armor is
    ///    applied, after blocking), the villager's armor is applied with the game's own HitData.ApplyArmor, the double
    ///    damage for being staggered is taken back off, and one worn armor piece loses durability, as a player's does.
    /// If ApplyResistance can't be found, armor is applied in the prefix instead (before blocking; a little stronger).
    /// </summary>
    internal static class VillagerArmor
    {
        private static MethodInfo s_resistance;
        private static Character s_target;   // the villager whose hit is being worked out right now
        private static HitData s_hit;
        private static Villager s_villager;
        private static bool s_done;
        private static bool s_wasStaggering;

        public static void Patch(Harmony h)
        {
            try
            {
                MethodInfo rpc = AccessTools.Method(typeof(Character), "RPC_Damage");
                if (rpc == null) { Plugin.Log.LogWarning("Character.RPC_Damage not found; villagers' armor won't work"); return; }

                foreach (MethodInfo m in AccessTools.GetDeclaredMethods(typeof(HitData)))
                    if (m.Name == "ApplyResistance") { s_resistance = m; break; }
                if (s_resistance == null)
                    Plugin.Log.LogWarning("HitData.ApplyResistance not found; villagers' armor is applied before blocking instead");
                else
                    h.Patch(s_resistance, postfix: new HarmonyMethod(typeof(VillagerArmor), nameof(ResistancePostfix)));

                h.Patch(rpc,
                    prefix: new HarmonyMethod(typeof(VillagerArmor), nameof(DamagePrefix)),
                    finalizer: new HarmonyMethod(typeof(VillagerArmor), nameof(DamageFinalizer)));
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Could not set up villagers' armor: {e.Message}"); }
        }

        /// <summary>The armor a villager wears, worked out as for a player's helmet, chest, legs and cape.</summary>
        public static float BodyArmor(Humanoid h)
        {
            if (h == null) return 0f;
            return Piece(h.m_helmetItem) + Piece(h.m_chestItem) + Piece(h.m_legItem) + Piece(h.m_shoulderItem);
        }

        private static float Piece(ItemDrop.ItemData it)
        {
            if (it == null) return 0f;
            return it.m_shared.m_armor + Mathf.Max(0, it.m_quality - 1) * it.m_shared.m_armorPerLevel;
        }

        // Positional: __instance and the hit (second argument), as in FocusFire.
        private static void DamagePrefix(Character __instance, HitData __1)
        {
            s_target = null;
            s_hit = null;
            s_villager = null;
            try
            {
                if (__instance == null || __1 == null || __instance is Player) return;
                if (!VillagerConfig.PlayerDamageRules.Value && !VillagerConfig.ArmorWorks.Value) return;
                Villager v = __instance.GetComponent<Villager>();
                if (v == null || !v.IsRunHere) return;

                if (VillagerConfig.PlayerDamageRules.Value) __1.m_backstabBonus = 1f;
                s_target = __instance;
                s_hit = __1;
                s_villager = v;
                s_done = false;
                s_wasStaggering = __instance.IsStaggering();

                if (s_resistance == null) Apply(__1);
            }
            catch (Exception e)
            {
                s_target = null;
                VLog.Info($"Villager armor check failed: {e.Message}");
            }
        }

        private static void ResistancePostfix(HitData __instance)
        {
            if (s_target == null || s_done || !ReferenceEquals(__instance, s_hit)) return;
            try { Apply(__instance); }
            catch (Exception e) { VLog.Info($"Villager armor failed: {e.Message}"); }
        }

        private static Exception DamageFinalizer(Exception __exception)
        {
            s_target = null;
            s_hit = null;
            s_villager = null;
            return __exception;
        }

        private static void Apply(HitData hit)
        {
            s_done = true;
            Villager v = s_villager;
            if (v == null) return;
            float before = hit.GetTotalDamage();

            if (VillagerConfig.PlayerDamageRules.Value && s_wasStaggering) hit.ApplyModifier(0.5f);

            float armor = 0f;
            if (VillagerConfig.ArmorWorks.Value)
            {
                armor = BodyArmor(v.m_humanoid);
                if (armor > 0f)
                {
                    hit.ApplyArmor(armor);
                    Wear(v.m_humanoid, hit);
                }
            }

            float after = hit.GetTotalDamage();
            if (before > 0f)
            {
                Character a = hit.GetAttacker();
                string by = a != null ? Localization.instance.Localize(a.m_name) : "something";
                VLog.Job(v, "combat", $"hit by {by}: {before:0} damage, {after:0} after armor {armor:0}" +
                    (s_wasStaggering ? " (staggered)" : ""), 1f);
            }
        }

        /// <summary>As for a player: one worn armor piece, picked at random, loses durability equal to the damage taken.</summary>
        private static void Wear(Humanoid h, HitData hit)
        {
            float dmg = hit.m_damage.GetTotalPhysicalDamage() + hit.m_damage.GetTotalElementalDamage();
            if (dmg <= 0f) return;
            var worn = new List<ItemDrop.ItemData>(4);
            foreach (ItemDrop.ItemData it in new[] { h.m_helmetItem, h.m_chestItem, h.m_legItem, h.m_shoulderItem })
                if (it != null && it.m_shared.m_useDurability) worn.Add(it);
            if (worn.Count == 0) return;
            ItemDrop.ItemData pick = worn[UnityEngine.Random.Range(0, worn.Count)];
            pick.m_durability = Mathf.Max(0f, pick.m_durability - dmg);
        }
    }
}
