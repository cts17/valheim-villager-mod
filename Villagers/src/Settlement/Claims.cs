using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Phase 3: claims, so two villagers don't walk to the same tree, rock, bush or station.
    /// Each villager writes its one claim (the target's id and when the claim runs out) into its own saved data.
    /// That data reaches every game, so the check works whichever PC or the server runs each villager.
    /// A claim runs out after ClaimSeconds unless renewed; a villager renews it while working on the target.
    /// </summary>
    internal static class Claims
    {
        private const string K_Target = "vlg_claim";
        private static readonly int K_Until = "vlg_claimt".GetStableHashCode();

        public static int Blocked;

        private static double Now => ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : Time.time;

        private static ZDOID IdOf(Component target)
        {
            if (target == null) return ZDOID.None;
            ZNetView nv = target.GetComponentInParent<ZNetView>();
            return nv != null && nv.IsValid() ? nv.GetZDO().m_uid : ZDOID.None;
        }

        /// <summary>True when another villager holds a live claim on this target.</summary>
        public static bool TakenByOther(Villager me, Component target)
        {
            ZDOID id = IdOf(target);
            if (id.IsNone()) return false;
            double now = Now;
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || v == me || !v.IsValid) continue;
                ZDO z = v.Zdo;
                if (z.GetFloat(K_Until, 0f) < now) continue;
                if (ZdoLinks.Get(z, K_Target) == id) { Blocked++; return true; }
            }
            return false;
        }

        /// <summary>When two villagers claim the same target, the one with the lower id keeps it.</summary>
        public static bool OtherWins(Villager me, Component target)
        {
            ZDOID id = IdOf(target);
            ZDOID mine = me.Zdo.m_uid;
            double now = Now;
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || v == me || !v.IsValid) continue;
                ZDO z = v.Zdo;
                if (z.GetFloat(K_Until, 0f) < now || ZdoLinks.Get(z, K_Target) != id) continue;
                ZDOID other = z.m_uid;
                if (other.UserID < mine.UserID || (other.UserID == mine.UserID && other.ID < mine.ID)) return true;
            }
            return false;
        }

        /// <summary>Claims (or renews the claim on) a target. Only the villager's runner writes it.</summary>
        public static void Claim(Villager me, Component target)
        {
            if (me == null || !me.IsValid || !me.IsRunHere) return;
            ZDOID id = IdOf(target);
            if (id.IsNone()) { Release(me); return; }
            ZDO z = me.Zdo;
            double now = Now;
            bool same = ZdoLinks.Get(z, K_Target) == id;
            // Renew only when half the time has passed, so the saved data doesn't change every frame.
            if (same && z.GetFloat(K_Until, 0f) - now > VillagerConfig.ClaimSeconds.Value * 0.5f) return;
            ZdoLinks.Set(z, K_Target, id);
            z.Set(K_Until, (float)(now + VillagerConfig.ClaimSeconds.Value));
        }

        public static void Release(Villager me)
        {
            if (me == null || !me.IsValid || !me.IsRunHere) return;
            ZDO z = me.Zdo;
            if (z.GetFloat(K_Until, 0f) <= 0f) return;
            ZdoLinks.Clear(z, K_Target);
            z.Set(K_Until, 0f);
        }

        public static string Describe(Villager v)
        {
            if (v == null || !v.IsValid) return "none";
            ZDO z = v.Zdo;
            double left = z.GetFloat(K_Until, 0f) - Now;
            if (left <= 0) return "none";
            ZDOID id = ZdoLinks.Get(z, K_Target);
            GameObject go = ZNetScene.instance ? ZNetScene.instance.FindInstance(id) : null;
            return $"{(go ? Utils.GetPrefabName(go) : id.ToString())} for {left:0} s more";
        }
    }
}
