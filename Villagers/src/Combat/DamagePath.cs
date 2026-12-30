using System;
using System.Reflection;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// One patch on Character.RPC_Damage in place of five (from a review of Offline Companions Reborn). It finds the
    /// villager that was hit once, then runs the old steps in a fixed order (a friend's hit is dropped before any of
    /// them, see FriendlyFire):
    ///   0. a villager helped up or raised a moment ago isn't hurt at all (KnockOut.Spares);
    ///   1. meads (DamageWatch), focus fire (FocusFire) and experience for a villager's hit (Leveling), which only note things;
    ///   2. the roll (DodgeGuard): a villager mid-roll is missed and the hit stops here;
    ///   3. armor and the player's damage rules (VillagerArmor), and no camera shake from the hit's effects (GameRules).
    /// The knock-out check stays on Character.ApplyDamage, which the game calls later inside the same hit, so it still
    /// comes after armor.
    /// </summary>
    internal static class DamagePath
    {
        public static void Patch(Harmony h)
        {
            try
            {
                MethodInfo rpc = AccessTools.Method(typeof(Character), "RPC_Damage");
                if (rpc == null) { Plugin.Log.LogWarning("Character.RPC_Damage not found; villagers' armor, rolls, focus fire, experience and friendly fire protection won't work"); return; }
                h.Patch(rpc,
                    prefix: new HarmonyMethod(typeof(DamagePath), nameof(Prefix)),
                    finalizer: new HarmonyMethod(typeof(DamagePath), nameof(Finalizer)));
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Could not set up the hit path: {e.Message}"); }
        }

        // Positional: __instance and the hit (second argument). __state for the finalizer: 1 a villager was hit, 2 and the hit went on.
        private static bool Prefix(Character __instance, HitData __1, out int __state)
        {
            __state = 0;
            if (__instance == null || __1 == null) return true;
            if (FriendlyFire.Stops(__instance, __1)) return false;
            if (__instance is Player down && !PlayerDown.Lands(down, __1)) return false; // on the ground: no fire, poison or push either
            return Steps(__instance, __1, ref __state);
        }

        private static bool Steps(Character __instance, HitData __1, ref int __state)
        {
            Villager hurt = __instance is Player ? null : __instance.GetComponent<Villager>();
            if (hurt != null && KnockOut.Spares(hurt, __1)) return false; // no fire, poison, stagger or push either

            if (hurt != null) DamageWatch.OnDamage(hurt, __1);
            if (hurt != null) Traits.NoteHit(hurt, __1.GetAttacker()); // protective villagers
            FocusFire.OnDamage(__instance, hurt, __1);
            bool raider = hurt == null && Raider.Is(__instance);
            if (Raider.All.Count > 0) BattleTest.NoteHit(__instance, __1); // before armor, whoever is hit
            if (!raider) Leveling.OnDamage(__instance, hurt, __1); // a raider from the battle test teaches nothing
            if (hurt == null)
            {
                if (__instance is Player p) { Specialisations.OnPlayerHit(p, __1); Faith.OnHit(null, p, __1); } // a Protector nearby; the Religious site's trophy, while blessed
                else { Ambush(__instance, __1); Specialisations.OnCreatureHit(__instance, __1); } // the attacker's paths
                if (raider) { VillagerArmor.BeforeRaider(__instance, __1); __state = 1; } // they wear armor as villagers do
                return true;
            }

            __state = 1;
            // what this attack can do, before blocks and armor (a roll that dodges it still learns it)
            Character by = __1.GetAttacker();
            if (by != null && !(by is Player) && !by.IsTamed() && by.GetComponent<Villager>() == null && !Raider.Is(by))
                SwingTimes.LearnHit(by, SwingTimes.CharacterDamage(__1));
            if (!DodgeGuard.Lands(hurt, __1)) return false;
            Specialisations.OnVillagerHit(hurt, __1); // Vanguard, Holdfast, a Protector nearby
            Faith.OnHit(hurt, null, __1); // the Religious site's trophy
            VillagerArmor.Before(__instance, hurt, __1);
            GameRules.QuietBegin();
            __state = 2;
            return true;
        }

        /// <summary>
        /// Level 10: a villager's sneak attack (the game's backstab, on a creature that hasn't noticed anyone, from
        /// behind) is 1.5 times bigger, 2 times at level 20. The game still decides whether it is one.
        /// </summary>
        private static void Ambush(Character target, HitData hit)
        {
            if (hit == null || target == null || target.IsPlayer() || hit.m_backstabBonus <= 1f) return;
            Character a = hit.GetAttacker();
            if (a == null || a.IsPlayer()) return;
            Villager v = a.GetComponent<Villager>();
            if (v != null) hit.m_backstabBonus *= LevelPerks.AmbushFactor(v);
        }

        private static Exception Finalizer(Exception __exception, int __state)
        {
            if (__state == 2) GameRules.QuietEnd();
            if (__state >= 1) VillagerArmor.After();
            return __exception;
        }
    }
}
