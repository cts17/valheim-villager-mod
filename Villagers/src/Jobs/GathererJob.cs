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
        // 0.7.1: true only after a real search came back empty. Before, the gap between two searches (3 s, or a frame
        // without search budget) also counted as "nothing left", so a gatherer ran to a chest after every single pick.
        private bool m_foundNothing;

        private static bool IsGathered(ItemDrop.ItemData it) => VillagerConfig.GatherSet.Contains(ItemUtil.PrefabName(it));

        // 0.27.0: whether a kind of pickable is on the exclude list, worked out once per kind (by its prefab number) and
        // again only when the list changes.
        private static readonly System.Collections.Generic.Dictionary<int, bool> s_excluded = new System.Collections.Generic.Dictionary<int, bool>();
        private static System.Collections.Generic.List<string> s_excludedFor;

        private static bool Excluded(Pickable p)
        {
            var parts = VillagerConfig.GatherExcludeParts;
            if (!ReferenceEquals(parts, s_excludedFor)) { s_excluded.Clear(); s_excludedFor = parts; }
            int kind = p.m_nview.GetZDO().GetPrefab();
            if (s_excluded.TryGetValue(kind, out bool ex)) return ex;
            string n = Utils.GetPrefabName(p.gameObject).ToLowerInvariant();
            ex = false;
            for (int i = 0; i < parts.Count; i++) if (n.Contains(parts[i])) { ex = true; break; }
            s_excluded[kind] = ex;
            return ex;
        }

        private bool CanPick(Pickable p)
        {
            if (p == null || !p.m_nview || !p.m_nview.IsValid() || p.m_picked || IsIgnored(p)) return false;
            if (p.m_itemPrefab != null && AtLimit(p.m_itemPrefab.name)) { m_limitSkipped = Clean(p.name); return false; } // 0.43.0
            return !Excluded(p);
        }

        /// <summary>Detailed log only: what the last scan saw and why nothing was picked.</summary>
        private void LogWhyNothing()
        {
            int total = 0, picked = 0, excluded = 0, ignored = 0;
            var names = new System.Collections.Generic.HashSet<string>();
            var seen = new System.Collections.Generic.HashSet<int>();
            foreach (Collider col in Scan.Shared(V.Center, V.Radius)) // 0.65.0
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
            int loaded = UnityEngine.Object.FindObjectsByType<Pickable>(FindObjectsSortMode.None)
                .Count(p => Vector3.Distance(p.transform.position, V.Center) <= V.Radius);
            if (VLog.On) VLog.Job(V, "gather-none",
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
                    m_scan = Time.time + Perf.Wait(3f); // 0.63.0
                    m_limitSkipped = "";
                    m_pick = Scan.Nearest<Pickable>(V.Center, V.Radius, V.transform.position, p => CanPick(p) && Free(p), out m_pickCollider);
                    m_foundNothing = m_pick == null;
                    if (m_pick != null) { Claims.Claim(V, m_pick); Progress(); }
                    if (m_pick != null)
                        { if (VLog.On) VLog.Job(V, "gather", $"going to pick {m_pick.name} {Vector3.Distance(V.transform.position, m_pick.transform.position):0.0} m away"); }
                    else if (VLog.On) LogWhyNothing();
                }
            }
            if (m_pick == null)
            {
                if (Waiting || !m_foundNothing)
                {
                    // Between searches: keep what's in the pack and look again shortly. Storing waits until the pack
                    // is nearly full (top of Tick) or a search finds nothing left to pick.
                    V.SetStatus("gathering");
                    return;
                }
                if (HandleStore(dt, IsGathered, true)) return;
                Idle(NothingLeft("nothing left to gather"), dt);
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
                if (VLog.On) VLog.Job(V, "gather", $"picked {m_pick.name} (game answered {ok})");
                Ignore(m_pick, 10f); // give the drop a moment to appear before looking again
                m_pick = null;
                m_scan = Time.time + 0.5f; // look for the next one soon, after the drop is picked up
            }
        }
    }
}
