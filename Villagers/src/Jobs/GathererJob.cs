using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>Picks berries, mushrooms, flint, stone and the like inside the settlement. Leaves your crops alone.</summary>
    internal class GathererJob : VillagerJob
    {
        public GathererJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Gatherer;

        private Pickable m_pick;
        private Collider m_pickCollider;
        private float m_scan;

        private static bool IsGathered(ItemDrop.ItemData it) => VillagerConfig.GatherSet.Contains(ItemUtil.PrefabName(it));

        private bool CanPick(Pickable p)
        {
            if (p == null || !p.m_nview || !p.m_nview.IsValid() || p.m_picked || IsIgnored(p)) return false;
            string n = Utils.GetPrefabName(p.gameObject).ToLowerInvariant();
            return !VillagerConfig.GatherExcludeParts.Any(part => n.Contains(part));
        }

        /// <summary>Detailed log only: what the last scan saw and why nothing was picked.</summary>
        private void LogWhyNothing()
        {
            int total = 0, picked = 0, excluded = 0, ignored = 0;
            var names = new System.Collections.Generic.HashSet<string>();
            var seen = new System.Collections.Generic.HashSet<int>();
            foreach (Collider col in Scan.Around(V.Center, V.Radius))
            {
                Pickable p = col.GetComponentInParent<Pickable>();
                if (p == null || !seen.Add(p.GetInstanceID())) continue;
                total++;
                string n = Utils.GetPrefabName(p.gameObject);
                if (p.m_picked) picked++;
                else if (IsIgnored(p)) ignored++;
                else if (VillagerConfig.GatherExcludeParts.Any(part => n.ToLowerInvariant().Contains(part))) excluded++;
                if (names.Count < 8) names.Add($"{n} (layer {LayerMask.LayerToName(col.gameObject.layer)})");
            }
            int loaded = UnityEngine.Object.FindObjectsOfType<Pickable>()
                .Count(p => Vector3.Distance(p.transform.position, V.Center) <= V.Radius);
            VLog.Job(V, "gather-none",
                $"nothing to pick: scan saw {Scan.LastCount} colliders and {total} pickables within {V.Radius:0} m " +
                $"({picked} already picked, {ignored} skipped for now, {excluded} on the exclude list); " +
                $"{loaded} pickables are loaded in that area. Seen: {string.Join(", ", names)}", 20f);
        }

        public override void Tick(float dt)
        {
            if (HandleStore(dt, IsGathered, false)) return;
            if (HandlePickup(dt, n => VillagerConfig.GatherSet.Contains(n))) return;

            if (m_pick == null || !CanPick(m_pick))
            {
                m_pick = null;
                if (Time.time >= m_scan && TakeSearch())
                {
                    m_scan = Time.time + 3f;
                    m_pick = Scan.Nearest<Pickable>(V.Center, V.Radius, V.transform.position, p => CanPick(p) && Free(p), out m_pickCollider);
                    if (m_pick != null) { Claims.Claim(V, m_pick); Progress(); }
                    if (m_pick != null)
                        VLog.Job(V, "gather", $"going to pick {m_pick.name} {Vector3.Distance(V.transform.position, m_pick.transform.position):0.0} m away");
                    else if (VLog.On) LogWhyNothing();
                }
            }
            if (m_pick == null)
            {
                if (Waiting) return;
                if (HandleStore(dt, IsGathered, true)) return;
                Idle("nothing left to gather", dt);
                return;
            }

            V.SetStatus("gathering");
            // Walk to the near edge of the bush, not its middle: bushes are solid, so the middle can't be reached.
            Vector3 spot = m_pickCollider ? m_pickCollider.ClosestPointOnBounds(V.transform.position) : m_pick.transform.position;
            Go g = GoTo(m_pick, spot, 1.8f, dt);
            if (g == Go.GaveUp) { m_pick = null; return; }
            if (g == Go.Arrived)
            {
                bool ok = m_pick.Interact(V.m_humanoid, false, false);
                VLog.Job(V, "gather", $"picked {m_pick.name} (game answered {ok})");
                Ignore(m_pick, 10f); // give the drop a moment to appear before looking again
                m_pick = null;
            }
        }
    }
}
