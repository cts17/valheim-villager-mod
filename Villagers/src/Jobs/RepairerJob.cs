using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Waits near the banner and repairs gear for anyone who presses E on them (see Villager.Interact).
    /// Between visitors, repairs worn gear in settlement chests and in the packs of the other workers,
    /// and fixes damaged building pieces inside the settlement.
    /// </summary>
    internal class RepairerJob : VillagerJob
    {
        public RepairerJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Repairer;

        private Component m_visit;   // a chest or another villager with worn gear
        private float m_planAt;

        public override void Tick(float dt)
        {
            if (Fix(dt)) return;
            Idle(RepairUtil.StationsIn(V.Center, V.Radius).Count == 0 ? "needs a workbench or forge here" : "ready to repair", dt);
        }

        internal bool HasWork => m_visit != null;

        /// <summary>0.83.0: one step of repairs (also the steward's). False when there's nothing to repair.</summary>
        internal bool Fix(float dt)
        {
            if (m_visit != null && !m_visit) m_visit = null;
            if (m_visit == null && Time.time >= m_planAt)
            {
                m_planAt = Time.time + 15f;
                m_visit = FindWorn();
            }
            if (m_visit == null) return false;

            V.SetStatus(m_visit is WearNTear ? "fixing a building" : "repairing");
            Go g = GoTo(m_visit, m_visit.transform.position, 2.2f, dt);
            if (g == Go.GaveUp) { m_visit = null; return true; }
            if (g != Go.Arrived) return true;

            if (m_visit is Container c)
            {
                // 0.17.1: through ChestUtil.Claim, so a chest open on another PC is left alone.
                if (ChestUtil.Claim(c)) WorkLog.Add(V, "#repair", RepairUtil.RepairInventory(c.GetInventory(), V.Center, V.Radius)); // 0.33.0
            }
            else if (m_visit is WearNTear piece)
            {
                if (piece.Repair()) WorkLog.Add(V, "#fixed", 1); // 0.33.0
                Ignore(piece, 30f);
            }
            else if (m_visit is Villager other && other.IsValid)
            {
                // The other villager's pack belongs to whoever runs that villager, so ask them to do it.
                other.RequestRepair(V.Center, V.Radius);
            }
            m_visit = null;
            Progress();
            Leveling.Work(V, 0.5f);
            return true;
        }

        public override void Leave()
        {
            m_visit = null;
            base.Leave();
        }

        private Component FindWorn()
        {
            List<CraftingStation> stations = RepairUtil.StationsIn(V.Center, V.Radius);
            if (stations.Count == 0) return null;

            foreach (Villager other in Villager.Instances)
            {
                if (other == V || !other.IsValid || other.CurrentMode != Villager.Mode.Work) continue;
                if (Vector3.Distance(other.transform.position, V.Center) > V.Radius || IsIgnored(other)) continue;
                if (other.Pack.GetAllItems().Any(it => RepairUtil.CanRepair(it, stations))) return other;
            }

            if (VillagerConfig.RepairerFixesChests.Value)
            {
                Container chest = ChestUtil.ChestsAround(V.Center, V.Radius)
                    .Where(c => !IsIgnored(c) && c.GetInventory().GetAllItems().Any(it => RepairUtil.CanRepair(it, stations)))
                    .OrderBy(c => Vector3.Distance(c.transform.position, V.transform.position))
                    .FirstOrDefault();
                if (chest != null) return chest;
            }

            return Scan.Nearest<WearNTear>(V.Center, V.Radius, V.transform.position,
                w => w.m_nview && w.m_nview.IsValid() && !IsIgnored(w) && w.GetHealthPercentage() < 0.9f, out _);
        }
    }
}
