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
            if (m_visit == null && m_scan != null)
            {
                if (!StepScan()) return false; // 0.120.1: still looking over the buildings
                m_visit = m_scanBest;
                m_scanBest = null;
            }
            else if (m_visit == null && Time.time >= m_planAt)
            {
                m_planAt = Time.time + 15f;
                m_visit = FindWorn();
                if (m_visit == null && m_scan != null)
                {
                    if (!StepScan()) return false;
                    m_visit = m_scanBest;
                    m_scanBest = null;
                }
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
            m_scan = null; m_scanBest = null;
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

            // 0.120.1: the damaged pieces are looked for a slice at a time (StepScan): in one go, over some 10,000 pieces,
            // it took the steward 70 to 100 ms in one frame.
            m_scan = Settlement.For(V.Center, V.Radius).PiecesWith<WearNTear>();
            m_scanI = 0;
            m_scanBest = null;
            m_scanBestD = float.MaxValue;
            return null;
        }

        private List<WearNTear> m_scan;
        private int m_scanI;
        private WearNTear m_scanBest;
        private float m_scanBestD;
        private const double ScanMsPerRun = 0.75;

        /// <summary>Some more of the look for a damaged piece, nearest first. True when done (m_scanBest is the answer).</summary>
        private bool StepScan()
        {
            List<WearNTear> list = m_scan;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            Vector3 from = V.transform.position, center = V.Center;
            float r2 = V.Radius * V.Radius;
            int n = 0;
            while (m_scanI < list.Count)
            {
                WearNTear w = list[m_scanI++];
                if (w != null && w.m_nview && w.m_nview.IsValid() && (w.transform.position - center).sqrMagnitude <= r2)
                {
                    float d = (w.transform.position - from).sqrMagnitude;
                    if (d < m_scanBestD && !IsIgnored(w) && w.GetHealthPercentage() < 0.9f) { m_scanBest = w; m_scanBestD = d; }
                }
                if (++n >= 64)
                {
                    n = 0;
                    if ((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency >= ScanMsPerRun) return false;
                }
            }
            m_scan = null;
            return true;
        }
    }
}
