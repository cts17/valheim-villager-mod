using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The treasury steward. With a steward at work in a settlement, workers no longer take their own wages from
    /// the chests: the steward takes the coins owed from the treasury (a Market chest first, then the Storehouse's, then
    /// any), walks to each worker who is owed, and pays them in person. Coins paid leave the world, as wages did before.
    /// With nobody owed, the steward brings stray coins from other chests into the treasury, and says how long it will
    /// last at the current wages. Idea from Vikings for Hire's treasury steward; our own code.
    /// </summary>
    internal class StewardJob : VillagerJob
    {
        public StewardJob(Villager v) : base(v) { m_care = new HealerJob(v); m_fix = new PieceMender(v); }

        // the steward keeps the buildings in repair (not gear: that's the smiths', once broken), and trains residents.
        private readonly PieceMender m_fix;
        private Villager m_pupil;
        private float m_trainLeft, m_trainTickAt, m_trainPlanAt;
        private bool m_trainSaid;
        private static readonly Dictionary<ZDOID, float> s_trainedAt = new Dictionary<ZDOID, float>();

        // the steward is the settlement's healer too: the hurt (the knocked-out first) come before wages.
        private readonly HealerJob m_care;
        public override Villager.JobType Type => Villager.JobType.Steward;

        protected override bool ChecksSlowly => false; // as for a healer: someone knocked out can't wait a minute

        private const string Coins = "$item_coins";
        private Villager m_payee;
        private Container m_strayFrom;

        protected override bool Busy => m_payee != null || m_care.HasPatient || m_fix.HasWork || m_pupil != null;
        protected override string BusyWith => m_care.HasPatient ? "tending " + m_care.PatientName : m_payee != null ? "paying " + m_payee.VName
            : m_fix.HasWork ? "fixing buildings" : m_pupil != null ? "training " + m_pupil.VName : "the treasury";
        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.Market };

        /// <summary>True when this settlement has a steward who may work there (workers then wait to be paid).</summary>
        public static bool Present(Vector3 center, float radius) =>
            Requests.Around(center, radius).Any(v => v.CurrentMode == Villager.Mode.Work && v.Holds(Villager.JobType.Steward)
                && Tiers.Blocked(v, Villager.JobType.Steward).Length == 0);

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
            if (V.Part == ShiftRules.Part.Evening && !PriestJob.Present(V.Center, V.Radius)) Omens.Evening(V);
            if (m_care.Tend(dt)) return;
            m_care.Mend();
            if (Wages.Wage <= 0) { if (!m_fix.Fix(dt)) Upkeep(dt, null); return; } // buildings after care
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

        /// <summary>Takes coins from the treasury: a Market chest first, then the Storehouse's, then any.</summary>
        private bool FetchTreasury(float dt, int amount)
        {
            if (m_treasury == null || !ChestUtil.IsUsableChest(m_treasury) || m_treasury.GetInventory().CountItems(Coins) <= 0)
            {
                Settlement s = Here;
                m_treasury = s.ChestsIn(RoleSign.Role.Market).Concat(s.ChestsIn(RoleSign.Role.Storehouse)).Concat(s.Chests()).Concat(s.OtherPayChests())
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
            List<Container> treasury = s.ChestsIn(RoleSign.Role.Market).Where(c => !ChestLabels.IsDropOff(c)).ToList();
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
            if (Train(dt)) return;
            Idle(why ?? (Wages.Wage <= 0 ? "everyone's well, everything's mended" : TreasuryText()), dt);
        }

        // ---------- training ----------

        /// <summary>
        /// With nothing else to do, the steward trains a resident of a lower level: walks over, coaches them for
        /// StewardTrainSeconds, and each second they gain StewardTrainXp for each of the Steward's levels. Each resident at most once in StewardTrainMinutes.
        /// </summary>
        private bool Train(float dt)
        {
            if (!Leveling.On || VillagerConfig.StewardTrainXp.Value <= 0f) return false;
            if (m_pupil != null && (!m_pupil || !m_pupil.IsValid || m_pupil.InCombat || m_pupil.IsDown)) m_pupil = null;
            if (m_pupil == null)
            {
                if (Time.time < m_trainPlanAt) return false;
                m_trainPlanAt = Time.time + 20f;
                int mine = Leveling.Level(V);
                float gap = Mathf.Max(0.5f, VillagerConfig.StewardTrainMinutes.Value) * 60f;
                m_pupil = Requests.Around(V.Center, V.Radius)
                    .Where(v => v != V && v.IsValid && v.CurrentMode == Villager.Mode.Work && !v.InCombat && !v.IsDown
                                && Leveling.Level(v) < mine && Leveling.Level(v) < Leveling.MaxLevel
                                && Vector3.Distance(v.transform.position, V.Center) < V.Radius
                                && (!s_trainedAt.TryGetValue(v.Zdo.m_uid, out float at) || Time.time - at > gap))
                    .OrderBy(Leveling.Level).ThenBy(v => Vector3.Distance(v.transform.position, V.transform.position))
                    .FirstOrDefault();
                if (m_pupil == null) return false;
                m_trainLeft = Mathf.Max(2f, VillagerConfig.StewardTrainSeconds.Value);
                m_trainSaid = false;
                Progress();
            }
            V.SetStatus($"going to train {m_pupil.VName}");
            Go g = GoTo(m_pupil, m_pupil.transform.position, 2f, dt, false);
            if (g == Go.GaveUp) { s_trainedAt[m_pupil.Zdo.m_uid] = Time.time; m_pupil = null; return true; }
            if (g != Go.Arrived) return true;
            V.Face(m_pupil.transform.position - V.transform.position);
            if (!m_trainSaid)
            {
                m_trainSaid = true;
                Emotes.Play(V, "point|comehere");
                Speech.Chat(V, Pick($"Watch your footing, {m_pupil.VName}.", "Like this. Again.", "Slower. Now faster.", "Keep your guard up while you work."));
            }
            V.SetStatus($"training {m_pupil.VName} ({Mathf.CeilToInt(m_trainLeft)} s)");
            if (Time.time >= m_trainTickAt)
            {
                m_trainTickAt = Time.time + 1f;
                m_trainLeft -= 1f;
                // StewardTrainXp a second for each of the Steward's levels (10: 200 at level 20), 200 at most
                Leveling.Give(m_pupil, TrainXp(V), Leveling.Source.Other);
                WorkLog.Add(V, "#trained", 1);
                Leveling.Work(V, 0.2f);
            }
            if (m_trainLeft <= 0f)
            {
                s_trainedAt[m_pupil.Zdo.m_uid] = Time.time;
                Saga.Note(V.HomePos, $"{V.FullName} trained {m_pupil.VName}");
                m_pupil = null;
                Progress();
            }
            return true;
        }

        internal static void ResetWorld() { s_trainedAt.Clear(); s_paidAt.Clear(); }

        /// <summary>Experience a second this Steward's training gives.</summary>
        internal static float TrainXp(Villager steward) =>
            Mathf.Clamp(Mathf.Max(0f, VillagerConfig.StewardTrainXp.Value) * Leveling.Level(steward), 0f, 200f);

        private static string Pick(params string[] s) => s[Random.Range(0, s.Length)];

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
            m_care.Leave();
            m_fix.Leave();
            m_pupil = null;
            m_payee = null;
            m_treasury = null;
            m_strayFrom = null;
            base.Leave();
        }
    }
}
