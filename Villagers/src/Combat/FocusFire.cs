using System;
using System.Reflection;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// Focus fire. When you hit something, it is marked as your target for 10 seconds, and your companions
    /// nearby go for it first. The mark lives on the creature's own saved data, set by the game that runs it (the one
    /// that handles the hit), so every game sees it.
    /// The same damage hook also tells a villager when it has been hit, so it reacts at once instead of at its next decision.
    /// </summary>
    internal static class FocusFire
    {
        /// <summary>
        /// Your hit, on your own game: your companions go for it at once. The damage hook below only runs on the game
        /// that runs the creature, so when another game ran it they waited for their next decision.
        /// </summary>
        public static void Patch(Harmony h)
        {
            MethodInfo m = AccessTools.Method(typeof(Character), "Damage", new[] { typeof(HitData) });
            if (m == null) { Plugin.Log.LogWarning("Character.Damage not found; companions react to your hits a moment later, and paths' damage bonuses don't work"); return; }
            h.Patch(m, prefix: new HarmonyMethod(typeof(FocusFire), nameof(DamagePrefix)));
        }

        private static void DamagePrefix(Character __instance, HitData __0)
        {
            try
            {
                if (__instance == null || __0 == null || __instance is Player) return;
                Character by = __0.GetAttacker();
                if (by == null) return;
                if (!(by is Player p)) { Specialisations.OnVillagerStrike(__instance, __0, by); Trophies.OnVillagerStrike(__instance, __0, by); return; } // a villager's paths; a guard's trophy wall
                if (p != Player.m_localPlayer) return;
                CombatDriver.NudgeCompanions(p.GetPlayerID(), p.transform.position, __instance);
            }
            catch { }
        }

        private static readonly int K_By = "vlg_focus_pid".GetStableHashCode();
        private static readonly int K_At = "vlg_focus_at".GetStableHashCode();
        private static readonly long Window = TimeSpan.FromSeconds(10).Ticks;

        private static long Now => ZNet.instance != null ? ZNet.instance.GetTime().Ticks : 0L;

        /// <summary>From DamagePath: hurt is the villager hit, or null.</summary>
        internal static void OnDamage(Character __instance, Villager hurt, HitData __1)
        {
            try
            {
                if (__1 == null || __instance == null) return;
                Character attacker = __1.GetAttacker();
                if (attacker == null) return;
                // who's been hurting you or a villager, for the party's picks
                if ((hurt != null || __instance is Player) && !(attacker is Player) && !attacker.IsTamed() && attacker.GetComponent<Villager>() == null)
                    DamageMemory.Record(attacker, __1.GetTotalDamage());

                if (hurt != null)
                {
                    if (hurt.IsRunHere) hurt.m_combat.OnHit(attacker);
                    return;
                }
                // you were hit by a creature: your companions decide at once (it's after you)
                if (__instance is Player you && !(attacker is Player) && attacker.GetComponent<Villager>() == null)
                    CombatDriver.NudgeCompanions(you.GetPlayerID(), you.transform.position, attacker);
                if (!(attacker is Player p) || __instance is Player) return;
                CombatDriver.NudgeCompanions(p.GetPlayerID(), p.transform.position, __instance); // you hit it: they go for it at once
                ZNetView nv = __instance.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid() || !nv.IsOwner()) return;
                nv.GetZDO().Set(K_By, p.GetPlayerID());
                nv.GetZDO().Set(K_At, Now);
            }
            catch { }
        }

        /// <summary>A Spotter marks its target as if its owner had hit it (on the game that runs the creature).</summary>
        internal static void Mark(Character c, long playerId, long now)
        {
            if (c == null || playerId == 0L || c is Player) return;
            // your own hit stays on it as it is: renewed with every decision of a Spotter, it would pass for your newest
            if (IsFocusOf(c, playerId, out _, out bool spotted) && !spotted) return;
            ZNetView nv = c.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid() || !nv.IsOwner()) return;
            nv.GetZDO().Set(K_By, playerId);
            nv.GetZDO().Set(K_At, now);
        }

        /// <summary>
        /// True when this player hit this creature in the last 10 seconds, or a Spotter marked it for them. age: seconds
        /// since; spotted: it's a Spotter's mark (Specialisations sets its own mark with the very same time).
        /// </summary>
        public static bool IsFocusOf(Character c, long playerId, out float age, out bool spotted)
        {
            age = 0f;
            spotted = false;
            if (c == null || playerId == 0L) return false;
            ZNetView nv = c.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid()) return false;
            ZDO z = nv.GetZDO();
            if (z.GetLong(K_By, 0L) != playerId) return false;
            long at = z.GetLong(K_At, 0L);
            long since = Now - at;
            if (since >= Window) return false;
            age = Math.Max(0f, (float)TimeSpan.FromTicks(since).TotalSeconds);
            spotted = Specialisations.SpottedAt(z, playerId) == at;
            return true;
        }
    }
}
