using System;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Phase 6: focus fire. When you hit something, it is marked as your target for 10 seconds, and your companions
    /// nearby go for it first. The mark lives on the creature's own saved data, set by the game that runs it (the one
    /// that handles the hit), so every game sees it.
    /// The same damage hook also tells a villager when it has been hit, so it reacts at once instead of at its next decision.
    /// </summary>
    internal static class FocusFire
    {
        private static readonly int K_By = "vlg_focus_pid".GetStableHashCode();
        private static readonly int K_At = "vlg_focus_at".GetStableHashCode();
        private static readonly long Window = TimeSpan.FromSeconds(10).Ticks;

        private static long Now => ZNet.instance != null ? ZNet.instance.GetTime().Ticks : 0L;

        /// <summary>From DamagePath (0.27.0): hurt is the villager hit, or null.</summary>
        internal static void OnDamage(Character __instance, Villager hurt, HitData __1)
        {
            try
            {
                if (__1 == null || __instance == null) return;
                Character attacker = __1.GetAttacker();
                if (attacker == null) return;
                // 0.124.4: who's been hurting you or a villager, for the party's picks
                if ((hurt != null || __instance is Player) && !(attacker is Player) && !attacker.IsTamed() && attacker.GetComponent<Villager>() == null)
                    DamageMemory.Record(attacker, __1.GetTotalDamage());

                if (hurt != null)
                {
                    if (hurt.IsRunHere) hurt.m_combat.OnHit(attacker);
                    return;
                }
                if (!(attacker is Player p) || __instance is Player) return;
                ZNetView nv = __instance.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid() || !nv.IsOwner()) return;
                nv.GetZDO().Set(K_By, p.GetPlayerID());
                nv.GetZDO().Set(K_At, Now);
            }
            catch { }
        }

        /// <summary>0.124.0: a Spotter marks its target as if its owner had hit it (on the game that runs the creature).</summary>
        internal static void Mark(Character c, long playerId)
        {
            if (c == null || playerId == 0L || c is Player) return;
            ZNetView nv = c.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid() || !nv.IsOwner()) return;
            nv.GetZDO().Set(K_By, playerId);
            nv.GetZDO().Set(K_At, Now);
        }

        /// <summary>True when this player hit this creature in the last 10 seconds.</summary>
        public static bool IsFocusOf(Character c, long playerId)
        {
            if (c == null || playerId == 0L) return false;
            ZNetView nv = c.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid()) return false;
            ZDO z = nv.GetZDO();
            if (z.GetLong(K_By, 0L) != playerId) return false;
            return Now - z.GetLong(K_At, 0L) < Window;
        }
    }
}
