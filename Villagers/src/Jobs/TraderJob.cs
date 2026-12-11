using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Sits at its seat in the Market (phase 5), or stands at the Market sign or banner, and sells to anyone who presses E on them.
    /// Coins other players pay end up in the villager's pack, and this job carries them to a chest.
    /// </summary>
    internal class TraderJob : VillagerJob
    {
        public TraderJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Trader;

        private static bool IsCoins(ItemDrop.ItemData it) => ItemUtil.PrefabName(it) == "Coins";

        // Coins go to the treasury: a Market chest, then the Storehouse (phase 5).
        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.Market, RoleSign.Role.Storehouse };

        public override void Tick(float dt)
        {
            // Only bother when there's a real amount, so the trader doesn't walk off after every sale.
            if (V.Pack.CountItems("$item_coins") >= 50)
            {
                if (V.m_pose.Active) V.m_pose.Release(true); // get up from the seat first
                if (HandleStore(dt, IsCoins, true)) return;
            }

            // Phase 5: at its seat (a chair in the Market) if it has one; phase 3: else in front of the Market sign, else at the banner.
            // At night the daily routine sends it home to bed.
            Chair seat = Seats.SeatOf(V);
            Component spot = seat;
            if (spot == null) spot = Settlement.For(V.Center, V.Radius).Signs.FirstOrDefault(s => s && s.CurrentRole == RoleSign.Role.Market);
            if (spot == null) spot = SettlementBanner.FindAtHome(V.HomePos);
            Vector3 stand = seat != null ? seat.transform.position : spot ? spot.transform.position + spot.transform.forward * 2f : V.Center;
            bool seated = seat != null && V.m_pose.On == seat;
            if (!seated && GoTo(spot, stand, seat != null ? 1.3f : 1.5f, dt) == Go.Moving)
            {
                V.SetStatus("going to the stall");
                return;
            }
            // 0.7.1: sit on its seat instead of standing next to it.
            if (seat != null && V.m_pose.HoldChair(seat))
            {
                V.SetStatus("open for trade (seated)");
                return;
            }
            V.SetStatus("open for trade");
            Player near = Player.GetClosestPlayer(V.transform.position, 6f);
            if (near != null) V.m_ai.LookAt(near.GetHeadPoint());
        }
    }
}
