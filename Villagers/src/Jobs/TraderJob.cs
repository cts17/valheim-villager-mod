using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Stands at the settlement banner and sells the TraderStock list to anyone who presses E on them.
    /// Coins other players pay end up in the villager's pack, and this job carries them to a chest.
    /// </summary>
    internal class TraderJob : VillagerJob
    {
        public TraderJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Trader;

        private static bool IsCoins(ItemDrop.ItemData it) => ItemUtil.PrefabName(it) == "Coins";

        public override void Tick(float dt)
        {
            // Only bother when there's a real amount, so the trader doesn't walk off after every sale.
            if (V.Pack.CountItems("$item_coins") >= 50 && HandleStore(dt, IsCoins, true)) return;

            SettlementBanner banner = SettlementBanner.FindAtHome(V.HomePos);
            Vector3 stand = banner ? banner.transform.position + banner.transform.forward * 2f : V.Center;
            if (GoTo(banner, stand, 1.5f, dt) == Go.Moving)
            {
                V.SetStatus("going to the stall");
                return;
            }
            V.SetStatus("open for trade");
            Player near = Player.GetClosestPlayer(V.transform.position, 6f);
            if (near != null) V.m_ai.LookAt(near.GetHeadPoint());
        }
    }
}
