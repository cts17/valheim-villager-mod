using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Villagers take hits the way a player does.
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
        private static Humanoid s_raider;    // or the raider (battle test)
        private static bool s_vikings;       // the attacker is a Viking too: VikingHitShare
        private static bool s_done;
        private static bool s_wasStaggering;

        public static void Patch(Harmony h)
        {
            try
            {
                foreach (MethodInfo m in AccessTools.GetDeclaredMethods(typeof(HitData)))
                    if (m.Name == "ApplyResistance") { s_resistance = m; break; }
                if (s_resistance == null)
                    Plugin.Log.LogWarning("HitData.ApplyResistance not found; villagers' armor is applied before blocking instead");
                else
                    h.Patch(s_resistance, postfix: new HarmonyMethod(typeof(VillagerArmor), nameof(ResistancePostfix)));

                // the hit itself goes through DamagePath, which calls Before and After.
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
            // times the item's own Epic Loot armor %, which works for anyone (the game's world-level bonus stays out, as before)
            return (it.m_shared.m_armor + Mathf.Max(0, it.m_quality - 1) * it.m_shared.m_armorPerLevel) * EpicLoot.ArmorFactor(it);
        }

        /// <summary>From DamagePath, after the dodge check.</summary>
        internal static void Before(Character __instance, Villager v, HitData __1)
        {
            s_target = null;
            s_hit = null;
            s_villager = null;
            s_raider = null;
            s_vikings = false;
            try
            {
                if (__instance == null || __1 == null || __instance is Player) return;
                if (!VillagerConfig.PlayerDamageRules.Value && !VillagerConfig.ArmorWorks.Value && !EpicLootEffects.On) return;
                if (v == null || !v.IsRunHere) return;

                if (VillagerConfig.PlayerDamageRules.Value) __1.m_backstabBonus = 1f;
                s_target = __instance;
                s_hit = __1;
                s_villager = v;
                s_vikings = Raider.All.Count > 0 && Raider.Is(__1.GetAttacker());
                s_done = false;
                s_wasStaggering = __instance.IsStaggering();

                if (s_resistance == null) Apply(__1);
            }
            catch (Exception)
            {
                s_target = null;
            }
        }

        /// <summary>
        /// The same for a raider (battle test): the game gives a creature no armor for what it wears. From you or a villager it
        /// lets at least VikingHitShare of a hit through, as theirs does on a villager.
        /// </summary>
        internal static void BeforeRaider(Character raider, HitData hit)
        {
            After();
            try
            {
                if (hit == null || !(raider is Humanoid h) || h.m_nview == null || !h.m_nview.IsOwner()) return;
                if (VillagerConfig.PlayerDamageRules.Value) hit.m_backstabBonus = 1f;
                Character by = hit.GetAttacker();
                s_raider = h;
                s_vikings = by != null && (by is Player || by.GetComponent<Villager>() != null);
                s_target = raider;
                s_hit = hit;
                s_done = false;
                s_wasStaggering = raider.IsStaggering();
                if (s_resistance == null) Apply(hit);
            }
            catch (Exception) { After(); }
        }

        /// <summary>The player's armor rule, and between Vikings at least VikingHitShare of the hit.</summary>
        private static void Cut(HitData hit, float armor)
        {
            float before = hit.GetTotalDamage();
            hit.ApplyArmor(armor);
            if (!s_vikings) return;
            float after = hit.GetTotalDamage();
            float factor = BattleRules.ShareFactor(before, after, BattleTest.HitShare);
            if (factor > 1f) hit.ApplyModifier(factor);
            BattleTest.NoteArmor(before, after * factor, factor > 1f);
        }

        private static void ResistancePostfix(HitData __instance)
        {
            if (s_target == null || s_done || !ReferenceEquals(__instance, s_hit)) return;
            try { Apply(__instance); }
            catch (Exception) { } // a hit still lands without our armor
        }

        /// <summary>From DamagePath's finalizer: the hit is over.</summary>
        internal static void After()
        {
            s_target = null;
            s_hit = null;
            s_villager = null;
            s_raider = null;
            s_vikings = false;
        }

        private static void Apply(HitData hit)
        {
            s_done = true;
            if (s_raider != null)
            {
                if (VillagerConfig.PlayerDamageRules.Value && s_wasStaggering) hit.ApplyModifier(0.5f);
                float worn = VillagerConfig.ArmorWorks.Value ? BodyArmor(s_raider) * Mathf.Max(0f, VillagerConfig.ArmorScale.Value) : 0f;
                if (worn > 0f) Cut(hit, worn);
                return;
            }
            Villager v = s_villager;
            if (v == null) return;
            float before = hit.GetTotalDamage();

            if (VillagerConfig.PlayerDamageRules.Value && s_wasStaggering) hit.ApplyModifier(0.5f);

            EpicLootEffects.Resist(v, hit); // Epic Loot's resistances, before armor as for a player

            float armor = 0f;
            if (VillagerConfig.ArmorWorks.Value)
            {
                armor = BodyArmor(v.m_humanoid) * Mathf.Max(0f, VillagerConfig.ArmorScale.Value);
                if (armor > 0f)
                {
                    Cut(hit, armor);
                    Wear(v.m_humanoid, hit);
                }
            }

            float after = hit.GetTotalDamage();
            if (before > 0f)
            {
                Character a = hit.GetAttacker();
                string by = a != null ? Localization.instance.Localize(a.m_name) : "something";
            }
        }

        /// <summary>As for a player: one worn armor piece, picked at random, loses durability equal to the damage taken.</summary>
        private static void Wear(Humanoid h, HitData hit)
        {
            float dmg = hit.m_damage.GetTotalPhysicalDamage() + hit.m_damage.GetTotalElementalDamage();
            if (dmg <= 0f || !VillagerConfig.GearWears.Value) return;
            var worn = new List<ItemDrop.ItemData>(4);
            foreach (ItemDrop.ItemData it in new[] { h.m_helmetItem, h.m_chestItem, h.m_legItem, h.m_shoulderItem })
                if (it != null && it.m_shared.m_useDurability) worn.Add(it);
            if (worn.Count == 0) return;
            ItemDrop.ItemData pick = worn[UnityEngine.Random.Range(0, worn.Count)];
            pick.m_durability = Mathf.Max(0f, pick.m_durability - dmg);
        }
    }
}
