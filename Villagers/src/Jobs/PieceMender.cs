using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The steward's upkeep of the settlement's buildings: finds damaged building pieces (a slice of them a run) and
    /// fixes them, nearest first. Gear is the Blacksmith's and the Tanner's (only once it's broken).
    /// </summary>
    internal class PieceMender : VillagerJob
    {
        public PieceMender(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Steward;

        private WearNTear m_visit;
        private WearNTear m_mendFor;
        private Vector3 m_mendAt; // where to stand to fix it: a roof or an upper wall is fixed from the floor below
        private float m_planAt;

        public override void Tick(float dt)
        {
            if (!Fix(dt)) Idle("no damaged buildings", dt);
        }

        internal bool HasWork => m_visit != null;

        /// <summary>One step of fixing buildings. False when there's nothing to fix.</summary>
        internal bool Fix(float dt)
        {
            if (m_visit != null && !m_visit) m_visit = null;
            if (m_visit == null && m_scan != null)
            {
                if (!StepScan()) return false; // still looking over the buildings
                m_visit = m_scanBest;
                m_scanBest = null;
            }
            else if (m_visit == null && Time.time >= m_planAt)
            {
                m_planAt = Time.time + 15f;
                StartScan();
                if (m_scan != null)
                {
                    if (!StepScan()) return false;
                    m_visit = m_scanBest;
                    m_scanBest = null;
                }
            }
            if (m_visit == null) return false;

            V.SetStatus("fixing a building");
            if (m_mendFor != m_visit)
            {
                m_mendFor = m_visit;
                m_mendAt = Floors.Under(m_visit.transform.position, V.transform.position.y);
            }
            Go g = GoTo(m_visit, m_mendAt, 2.2f, dt);
            if (g == Go.GaveUp) { m_visit = null; return true; }
            if (g != Go.Arrived) return true;

            if (m_visit.Repair()) WorkLog.Add(V, "#fixed", 1);
            Ignore(m_visit, 30f);
            m_visit = null;
            Progress();
            Leveling.Work(V, 0.5f);
            return true;
        }

        public override void Leave()
        {
            m_visit = null;
            m_mendFor = null;
            m_scan = null; m_scanBest = null;
            base.Leave();
        }

        private void StartScan()
        {
            // the damaged pieces are looked for a slice at a time (StepScan): in one go, over some 10,000 pieces,
            // it took the steward 70 to 100 ms in one frame.
            m_scan = Settlement.For(V.Center, V.Radius).PiecesWith<WearNTear>();
            m_scanI = 0;
            m_scanBest = null;
            m_scanBestD = float.MaxValue;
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
