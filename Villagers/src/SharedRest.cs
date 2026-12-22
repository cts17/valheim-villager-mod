using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Your companions set out as rested as you are. When you leave a settlement, each companion following you gets
    /// your own Rested bonus: its strength as the game (or a mod) has it now, for the time you have left. The same when
    /// yours is renewed out in the wild, by a campfire say. If you aren't rested, they keep what they had. Runs on your
    /// game, which alone knows your status effects, and is sent to the game that runs each companion.
    /// Settled workers keep their own rest, from a night in bed (VillagerFood.MakeRested).
    /// </summary>
    internal static class SharedRest
    {
        internal const string Rpc = "VLG_SharedRest";
        private const float LeaveMargin = 8f;   // as a town visit ends (Villager.Town)
        private const float ShareSeconds = 30f; // through a portal they arrive a little after you

        private static float s_at;
        private static SettlementBanner s_town;
        private static float s_left = -1f; // your rest at the last look (-1: not looked yet)
        private static float s_shareUntil;
        private static readonly HashSet<ZDOID> s_done = new HashSet<ZDOID>();

        internal static void ResetWorld()
        {
            s_town = null;
            s_left = -1f;
            s_shareUntil = 0f;
            s_done.Clear();
        }

        internal static void Tick()
        {
            if (Time.time < s_at) return;
            s_at = Time.time + 1f;
            Player me = Player.m_localPlayer;
            if (me == null || me.IsDead() || me.IsTeleporting()) return;

            SE_Stats rest = me.GetSEMan().GetStatusEffect(SEMan.s_statusEffectRested) as SE_Stats;
            float left = rest != null ? Mathf.Max(0f, rest.GetRemaningTime()) : 0f;
            Vector3 at = me.transform.position;
            bool leaving = !ReferenceEquals(s_town, null) && !Villager.InTownArea(s_town, at, LeaveMargin);
            SettlementBanner here = SettlementBanner.FindCovering(at);
            if (here != null) s_town = here;
            else if (leaving) s_town = null;
            bool renewed = s_left >= 0f && left > s_left + 5f && ReferenceEquals(s_town, null);
            s_left = left;
            if (leaving || renewed)
            {
                s_shareUntil = Time.time + ShareSeconds;
                s_done.Clear();
            }

            if (Time.time > s_shareUntil || left < 1f) return;
            long id = me.GetPlayerID();
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || !v.IsValid || v.OwnerId != id || v.CurrentMode != Villager.Mode.Follow) continue;
                if (!s_done.Add(v.Zdo.m_uid)) continue;
                var pkg = new ZPackage();
                pkg.Write(left);
                pkg.Write(rest.m_staminaRegenMultiplier);
                pkg.Write(rest.m_healthRegenMultiplier);
                pkg.Write(rest.m_eitrRegenMultiplier);
                pkg.Write(rest.m_raiseSkill == Skills.SkillType.None ? 1f : 1f + rest.m_raiseSkillModifier);
                v.m_nview.InvokeRPC(Rpc, pkg);
            }
        }

        /// <summary>On the game that runs the companion.</summary>
        internal static void RPC_Share(Villager v, long sender, ZPackage pkg)
        {
            if (v == null || !v.IsRunHere || !Net.SentBy(sender, v.OwnerId)) return;
            float seconds = Mathf.Clamp(pkg.ReadSingle(), 0f, 24f * 3600f);
            float stamina = pkg.ReadSingle(), health = pkg.ReadSingle(), eitr = pkg.ReadSingle(), learn = pkg.ReadSingle();
            v.m_food.ShareRest(seconds, stamina, health, eitr, learn);
        }
    }
}
