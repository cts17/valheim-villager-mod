using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>Picks berries, mushrooms, flint, stone and the like inside the settlement. Leaves your crops alone.</summary>
    internal class GathererJob : VillagerJob
    {
        protected override float StoreBonusChance(string prefab) => LevelPerks.StoreBonus(V); // 0.122.0: level 10

        public GathererJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Gatherer;
        public override bool HoldsTool => m_mining; // 0.85.0: while breaking stone

        // ---------- 0.85.0: stone, with a pickaxe of their own ----------
        // A gatherer with a pickaxe in their pack breaks plain rocks (ones that only give stone) when there's nothing left
        // to pick. Without one they only pick: they never fetch or ask for a pickaxe.

        private bool m_mining;
        private static readonly System.Collections.Generic.Dictionary<int, bool> s_stoneOnly = new System.Collections.Generic.Dictionary<int, bool>();

        private static float PickScore(ItemDrop.ItemData it) =>
            it.m_shared.m_damages.m_pickaxe > 0f && !(it.m_shared.m_useDurability && it.m_durability <= 0f) ? it.m_shared.m_damages.m_pickaxe + 100f * it.m_shared.m_toolTier : 0f;

        private static DropTable DropsOf(Component c)
        {
            if (c is MineRock5 r5) return r5.m_dropItems;
            if (c is MineRock r) return r.m_dropItems;
            DropOnDestroyed d = c.GetComponent<DropOnDestroyed>();
            return d != null ? d.m_dropWhenDestroyed : null;
        }

        private static bool StoneOnly(Component c)
        {
            ZNetView nv = c.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid()) return false;
            int kind = nv.GetZDO().GetPrefab();
            if (s_stoneOnly.TryGetValue(kind, out bool yes)) return yes;
            DropTable t = DropsOf(c);
            bool stone = false, other = false;
            if (t != null && t.m_drops != null)
                foreach (DropTable.DropData d in t.m_drops)
                {
                    if (d.m_item == null) continue;
                    if (d.m_item.name == "Stone") stone = true;
                    else if (Expedition.IsOre(d.m_item.name)) other = true;
                }
            yes = stone && !other;
            s_stoneOnly[kind] = yes;
            return yes;
        }

        private static int TierOf(Component c) =>
            c is MineRock5 r5 ? r5.m_minToolTier : c is MineRock r ? r.m_minToolTier : c is Destructible d ? d.m_minToolTier : 99;

        private bool StoneOk(Component c, int tier) => StoneShared(c, tier) && !IsIgnored(c);

        /// <summary>0.90.0: the part of StoneOk that's the same for every gatherer (for the work board).</summary>
        private static bool StoneShared(Component c, int tier) =>
            c != null && c.GetComponent<ZNetView>() is ZNetView nv && nv.IsValid() && TierOf(c) <= tier && StoneOnly(c);

        /// <summary>True while breaking stone.</summary>
        private bool BreakStone(float dt)
        {
            m_mining = false;
            ItemDrop.ItemData best = V.Pack.GetAllItems().Where(it => PickScore(it) > 0f).OrderByDescending(PickScore).FirstOrDefault();
            if (best == null || AtLimit("Stone")) return false;
            int tier = best.m_shared.m_toolTier;
            bool found = KeepOrFindTarget(c => StoneOk(c, tier), () =>
            {
                string rule = "stone" + tier;
                Component r5 = NearestOnBoard<MineRock5>(rule, r => StoneShared(r, tier));
                if (r5 != null) return r5;
                Component r1 = NearestOnBoard<MineRock>(rule, r => StoneShared(r, tier));
                if (r1 != null) return r1;
                return NearestOnBoard<Destructible>(rule, d => d.m_destructibleType != DestructibleType.Tree && d.GetComponent<Piece>() == null && StoneShared(d, tier));
            });
            if (!found) return false;
            if (!V.EquipTool(PickScore)) return false;
            m_mining = true;
            WorkOnTarget(dt, "breaking stone");
            return true;
        }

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

        private bool CanPick(Pickable p) => p != null && !IsIgnored(p) && CanPickShared(p);

        /// <summary>0.90.0: the part of CanPick that's the same for every gatherer (for the work board).</summary>
        private bool CanPickShared(Pickable p)
        {
            if (p == null || !p.m_nview || !p.m_nview.IsValid() || p.m_picked) return false;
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
            if (CampTrip(dt, IsGathered)) return; // 0.125.0: work camp trips
            if (HandleStore(dt, IsGathered, false)) return;
            if (HandlePickup(dt, n => VillagerConfig.GatherSet.Contains(n))) return;

            if (m_pick == null || !CanPick(m_pick))
            {
                m_pick = null;
                if (Time.time >= m_scan && TakeSearch())
                {
                    m_scan = Time.time + Perf.Wait(3f); // 0.63.0
                    m_limitSkipped = "";
                    m_pick = Scan.NearestOnBoard<Pickable>(V.Center, V.Radius, V.transform.position, "pick", CanPickShared, p => Free(p), out m_pickCollider,
                                                           false, () => m_limitSkipped, out string note);
                    if (note.Length > 0) m_limitSkipped = note;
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
                if (BreakStone(dt)) return; // 0.85.0
                if (HandleStore(dt, IsGathered, true)) return;
                NothingAtHome();
                Idle(NothingLeft(TripNote.Length > 0 ? "nothing left to gather; " + TripNote : "nothing left to gather"), dt);
                return;
            }

            m_mining = false;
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
