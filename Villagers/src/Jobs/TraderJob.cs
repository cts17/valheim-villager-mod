using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Sits at its seat in the Market or at the Dock, or stands at the sign there or the banner, and sells to anyone who presses E on them.
    /// Between customers they look after the shop (ShopLife).
    /// Coins other players pay end up in the villager's pack, and this job carries them to a chest.
    /// </summary>
    internal partial class TraderJob : VillagerJob
    {
        public TraderJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Trader;
        protected override bool ChecksSlowly => false; // keeps to its stall
        protected override bool Sorts => false;

        private static bool IsCoins(ItemDrop.ItemData it) => ItemUtil.PrefabName(it) == "Coins";

        // Coins go to the treasury: a Great Hall chest, then the Market's, then the Storage site's.
        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.GreatHall, RoleSign.Role.Market, RoleSign.Role.Storehouse };

        public override void Tick(float dt)
        {
            // Only bother when there's a real amount, so the trader doesn't walk off after every sale.
            if (V.Pack.CountItems("$item_coins") >= 50)
            {
                if (V.m_pose.Active) V.m_pose.Release(true); // get up from the seat first
                if (HandleStore(dt, IsCoins, true)) return;
            }

            // at its seat (a chair in its shop) if it has one; else in front of the shop's sign, else at the banner.
            // At night the daily routine sends it home to bed.
            Chair seat = Seats.SeatOf(V);
            Component spot = seat;
            if (spot == null) spot = TraderShop.ShopOf(V);
            if (spot == null) spot = SettlementBanner.FindAtHome(V.HomePos);
            Vector3 stand = seat != null ? seat.transform.position : spot ? spot.transform.position + spot.transform.forward * 2f : V.Center;
            if (ShopLife(stand, dt)) { NewTrip(); return; }
            bool seated = seat != null && V.m_pose.On == seat;
            if (!seated && GoTo(spot, stand, seat != null ? 1.3f : 1.5f, dt) == Go.Moving)
            {
                V.SetStatus("going to the stall");
                return;
            }
            // sit on its seat instead of standing next to it.
            if (seat != null && V.m_pose.HoldChair(seat))
            {
                V.SetStatus("open for trade (seated)");
                return;
            }
            V.SetStatus("open for trade");
            Player near = Player.GetClosestPlayer(V.transform.position, 6f);
            if (near != null) V.m_ai.LookAt(near.GetHeadPoint());
            else WaitAbout(spot ? spot.transform.forward : V.transform.forward);
        }
    }
}
