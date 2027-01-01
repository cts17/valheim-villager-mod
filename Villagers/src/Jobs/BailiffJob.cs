using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Bailiff. With one at work in a settlement, workers no longer take their own wages from
    /// the chests: the Bailiff takes the coins owed from the treasury (a Great Hall chest first, then the Market's, then the
    /// Storage site's, then any), walks to each worker who is owed, and pays them in person. Coins paid leave the world, as wages did before.
    /// With nobody owed, the Bailiff keeps the buildings in repair, brings stray coins from other chests into the treasury, trains workers (Training), and says
    /// how long the treasury will last at the current wages. Idea from Vikings for Hire's treasury steward; our own code.
    /// </summary>
    internal class BailiffJob : VillagerJob
    {
        public BailiffJob(Villager v) : base(v) { m_fix = new PieceMender(v); m_teach = new Training(v, ShiftRules.BailiffTrains); }

        // the buildings are kept in repair (not gear: that's the smiths', once broken)
        private readonly PieceMender m_fix;
        private readonly Training m_teach;
        public override Villager.JobType Type => Villager.JobType.Bailiff;

        private const string Coins = "$item_coins";
        private Villager m_payee;
        private Container m_strayFrom;

        protected override bool Busy => m_payee != null || m_fix.HasWork || m_teach.Pupil != null;
        protected override string BusyWith => m_payee != null ? "paying " + m_payee.VName
            : m_fix.HasWork ? "fixing buildings" : m_teach.Pupil != null ? "training " + m_teach.Pupil.VName : "the treasury";
        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.GreatHall, RoleSign.Role.Market };

        /// <summary>True when this settlement has a Bailiff who may work there (workers then wait to be paid).</summary>
        public static bool Present(Vector3 center, float radius) =>
            Requests.Around(center, radius).Any(v => v.CurrentMode == Villager.Mode.Work && v.Holds(Villager.JobType.Bailiff)
                && Tiers.Blocked(v, Villager.JobType.Bailiff).Length == 0);

        // Paid a moment ago: with the worker run by another game, what they're owed only goes down once that game has taken the
        // coins and said so. Until then they aren't paid again (the second payment was simply gone).
        private const float PaidSettle = 5f;
        private static readonly Dictionary<ZDOID, float> s_paidAt = new Dictionary<ZDOID, float>();
        private static bool JustPaid(Villager v) => s_paidAt.TryGetValue(v.Zdo.m_uid, out float at) && Time.time - at < PaidSettle;

        private List<Villager> Owed() =>
            Requests.Around(V.Center, V.Radius).Where(v => v != V && v.CurrentMode == Villager.Mode.Work && Wages.Owed(v) > 0 && !JustPaid(v))
                    .OrderByDescending(Wages.Owed).ToList();

        public override void Tick(float dt)
        {
            if (Wages.Wage <= 0) { if (!m_fix.Fix(dt)) Upkeep(dt, null); return; }
            List<Villager> owed = Owed();
            if (m_payee != null && (!m_payee || !m_payee.IsValid || Wages.Owed(m_payee) <= 0)) m_payee = null;
            if (m_payee == null) m_payee = owed.FirstOrDefault(v => Vector3.Distance(v.transform.position, V.Center) < V.Radius * 1.2f);
            if (m_payee == null) { if (!m_fix.Fix(dt)) Upkeep(dt, null); return; }

            int want = Wages.Owed(m_payee);
            int have = V.Pack.CountItems(Coins);
            if (have < want)
            {
                int need = Mathf.Max(want, owed.Sum(Wages.Owed)) - have;
                if (FetchTreasury(dt, need)) return;
                if (have <= 0)
                {
                    // nothing to pay with: the buildings and the training still can be seen to
                    string why = $"can't pay {m_payee.VName}: the treasury has no coins ({owed.Sum(Wages.Owed)} owed in all)";
                    m_payee = null;
                    if (!m_fix.Fix(dt)) Upkeep(dt, why);
                    return;
                }
            }
            V.SetStatus($"paying {m_payee.VName}");
            Go g = GoTo(m_payee, m_payee.transform.position, 2.2f, dt, false);
            if (g == Go.GaveUp) { m_payee = null; return; }
            if (g != Go.Arrived) return;
            int pay = Mathf.Min(want, V.Pack.CountItems(Coins));
            if (pay <= 0) return;
            V.Pack.RemoveItem(Coins, pay);
            s_paidAt[m_payee.Zdo.m_uid] = Time.time;
            m_payee.GetComponent<ZNetView>().InvokeRPC(Wages.PaidRpc, pay);
            WorkLog.Add(V, "#paid", pay);
            Leveling.Work(V, 1f);
            Progress();
            m_payee = null;
        }

        private Container m_treasury;

        /// <summary>Takes coins from the treasury: a Great Hall chest first, then the Market's, then the Storage site's, then any.</summary>
        private bool FetchTreasury(float dt, int amount)
        {
            if (m_treasury == null || !ChestUtil.IsUsableChest(m_treasury) || m_treasury.GetInventory().CountItems(Coins) <= 0)
            {
                Settlement s = Here;
                m_treasury = s.ChestsIn(RoleSign.Role.GreatHall).Concat(s.ChestsIn(RoleSign.Role.Market)).Concat(s.ChestsIn(RoleSign.Role.Storehouse)).Concat(s.Chests()).Concat(s.OtherPayChests())
                              .FirstOrDefault(c => !IsIgnored(c) && c.GetInventory().CountItems(Coins) > 0);
                if (m_treasury == null) return false;
            }
            V.SetStatus("taking wages from the treasury");
            Go g = GoTo(m_treasury, m_treasury.transform.position, 2f, dt);
            if (g == Go.GaveUp) { Ignore(m_treasury, 120f); m_treasury = null; return false; }
            if (g == Go.Arrived)
            {
                if (ChestUtil.Take(m_treasury, V.Pack, it => it.m_shared.m_name == Coins, amount) > 0) Progress();
                m_treasury = null;
            }
            return true;
        }

        /// <summary>Nobody owed: coins in the pack go back to the treasury, stray coins in other chests are brought in.</summary>
        private void Upkeep(float dt, string why)
        {
            bool IsCoin(ItemDrop.ItemData it) => it.m_shared.m_name == Coins;
            if (V.Pack.CountItems(Coins) > 0) { if (HandleStore(dt, IsCoin, true)) return; }
            Settlement s = Here;
            List<Container> treasury = s.ChestsIn(RoleSign.Role.GreatHall).Where(c => !ChestLabels.IsDropOff(c)).ToList();
            if (treasury.Count == 0) treasury = s.ChestsIn(RoleSign.Role.Market).Where(c => !ChestLabels.IsDropOff(c)).ToList();
            bool room = treasury.Any(c => c.GetInventory().HaveEmptySlot()
                || c.GetInventory().GetAllItems().Any(i => i.m_shared.m_name == Coins && i.m_stack < i.m_shared.m_maxStackSize));
            if (room && VillagerConfig.StewardGathersCoins.Value)
            {
                if (m_strayFrom == null || !ChestUtil.IsUsableChest(m_strayFrom) || m_strayFrom.GetInventory().CountItems(Coins) <= 0)
                    m_strayFrom = s.Chests().FirstOrDefault(c => !treasury.Contains(c) && !IsIgnored(c) && c.GetInventory().CountItems(Coins) > 0);
                if (m_strayFrom != null)
                {
                    V.SetStatus("bringing coins to the treasury");
                    Go g = GoTo(m_strayFrom, m_strayFrom.transform.position, 2f, dt);
                    if (g == Go.GaveUp) { Ignore(m_strayFrom, 120f); m_strayFrom = null; return; }
                    if (g == Go.Arrived)
                    {
                        if (ChestUtil.Take(m_strayFrom, V.Pack, IsCoin, 999) > 0) Progress();
                        m_strayFrom = null;
                    }
                    return;
                }
            }
            if (m_teach.Teach(dt)) return;
            Idle(why ?? (Wages.Wage <= 0 ? "everything's mended" : TreasuryText()), dt);
        }

        internal static void ResetWorld() => s_paidAt.Clear();

        private string TreasuryText()
        {
            Settlement s = Here;
            int coins = s.Chests().Sum(c => c.GetInventory().CountItems(Coins));
            int perDay = Requests.Around(V.Center, V.Radius).Where(v => v.CurrentMode == Villager.Mode.Work).Sum(Wages.WageOf);
            return perDay > 0 ? $"everyone is paid; the treasury has {coins} coins, enough for {coins / perDay} days of wages ({perDay} a day)"
                              : $"everyone is paid; the treasury has {coins} coins";
        }

        public override void Leave()
        {
            m_fix.Leave();
            m_teach.Leave();
            m_payee = null;
            m_treasury = null;
            m_strayFrom = null;
            base.Leave();
        }
    }
}
