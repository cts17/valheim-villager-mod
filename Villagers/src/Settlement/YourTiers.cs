using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The highest tier among your settlements (you placed the stone, or yours work there), wherever they are in the
    /// world. A villager who isn't at work in a settlement takes up a job only once one of yours has opened it. Only the
    /// server knows the stones nobody has loaded, so your game asks it: now and then, and sooner while jobs are on show.
    /// </summary>
    internal static class YourTiers
    {
        public const int None = -1; // no settlement at all
        private const string AskRpc = "VLG_TierAsk", TellRpc = "VLG_TierTell";
        private const float Every = 60f, Soonest = 5f;

        private static int s_told = None;
        private static float s_askedAt = float.NegativeInfinity;

        // the server's list of stones, read again at most every few seconds however many players ask
        private static List<ZDO> s_stones;
        private static float s_stonesUntil;

        public static void Register()
        {
            ZRoutedRpc.instance.Register<long>(AskRpc, RPC_Ask);
            ZRoutedRpc.instance.Register<int>(TellRpc, RPC_Tell);
        }

        internal static void ResetWorld()
        {
            s_told = None;
            s_askedAt = float.NegativeInfinity;
            s_stones = null;
            s_stonesUntil = 0f;
        }

        public static void Tick(Player p)
        {
            if (Tiers.On) Ask(p, Every);
        }

        private static void Ask(Player p, float gap)
        {
            if (p == null || ZRoutedRpc.instance == null || Time.time < s_askedAt + gap) return;
            s_askedAt = Time.time;
            ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, AskRpc, p.GetPlayerID());
        }

        /// <summary>Your highest tier, or None. A stone of yours that's loaded here counts at once, raised or just placed.</summary>
        public static int Best(Player p)
        {
            if (p == null) return None;
            Ask(p, Soonest);
            int best = s_told;
            foreach (SettlementBanner b in SettlementBanner.All)
            {
                if (!b || b.NView == null || !b.NView.IsValid()) continue; // a stone being placed isn't one yet
                if (b.NView.GetZDO().GetLong(ZDOVars.s_creator, 0L) == p.GetPlayerID()) best = Mathf.Max(best, Tiers.Stored(b));
            }
            return best;
        }

        private static void RPC_Ask(long sender, long playerId)
        {
            if (!Net.IsServer || ZDOMan.instance == null) return;
            if (s_stones == null || Time.time >= s_stonesUntil)
            {
                s_stones = ZdoScan.All(SettlementBanner.PrefabName);
                s_stonesUntil = Time.time + Soonest;
            }
            int best = None;
            foreach (ZDO s in s_stones)
            {
                if (s == null || !s.IsValid() || !SendHome.IsYours(s, playerId)) continue;
                best = Mathf.Max(best, Mathf.Clamp(s.GetInt(Tiers.K_Tier, Tiers.Camp), Tiers.Camp, Tiers.Top));
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, TellRpc, best);
        }

        private static void RPC_Tell(long sender, int best)
        {
            if (sender != Net.ServerUid && !Net.IsServer) return;
            s_told = Mathf.Clamp(best, None, Tiers.Top);
        }
    }
}
