using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>Picks berries, mushrooms, flint, stone and the like inside the settlement. Leaves your crops alone.</summary>
    internal class GathererJob : VillagerJob
    {
        protected override float StoreBonusChance(string prefab) => LevelPerks.StoreBonus(V); // level 10

        public GathererJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Gatherer;
        public override bool HoldsTool => m_mining; // while breaking stone

        // ---------- stone, with a pickaxe of their own ----------
        // A gatherer with a pickaxe in their pack breaks plain rocks (ones that only give stone) when there's nothing left
        // to pick. Without one they only pick: they never fetch or ask for a pickaxe.

        private bool m_mining;
        private static readonly System.Collections.Generic.Dictionary<int, bool> s_stoneOnly = new System.Collections.Generic.Dictionary<int, bool>();

        private static float PickScore(ItemDrop.ItemData it) =>
            it.m_shared.m_damages.m_pickaxe > 0f && !(it.m_shared.m_useDurability && it.m_durability <= 0f) ? it.m_shared.m_damages.m_pickaxe + 100f * it.m_shared.m_toolTier : 0f;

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

        /// <summary>The part of StoneOk that's the same for every gatherer (for the work board).</summary>
        private static bool StoneShared(Component c, int tier) =>
            c != null && c.GetComponent<ZNetView>() is ZNetView nv && nv.IsValid() && TierOf(c) <= tier && StoneOnly(c);

        /// <summary>True while breaking stone.</summary>
        private bool BreakStone(float dt)
        {
            m_mining = false;
            ItemDrop.ItemData best = V.Pack.GetAllItems().Where(it => PickScore(it) > 0f).OrderByDescending(PickScore).FirstOrDefault();
            if (best == null || Unwanted("Stone")) return false;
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
        // true only after a real search came back empty. Before, the gap between two searches (3 s, or a frame
        // without search budget) also counted as "nothing left", so a gatherer ran to a chest after every single pick.
        private bool m_foundNothing;

        private static bool IsGathered(ItemDrop.ItemData it) => VillagerConfig.GatherSet.Contains(ItemUtil.PrefabName(it));

        /// <summary>At home: what's gathered, and what the settlement's hives and nests give.</summary>
        private bool Stores(ItemDrop.ItemData it) => IsGathered(it) || HiveGood(ItemUtil.PrefabName(it));

        // whether a kind of pickable is on the exclude list, worked out once per kind (by its prefab number) and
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

        /// <summary>The part of CanPick that's the same for every gatherer (for the work board).</summary>
        private bool CanPickShared(Pickable p)
        {
            if (p == null || !p.m_nview || !p.m_nview.IsValid() || p.m_picked) return false;
            if (p.m_itemPrefab != null && Unwanted(p.m_itemPrefab.name)) { m_skipped = WhyNot(p.m_itemPrefab.name); return false; }
            return !Excluded(p);
        }

        public override void Tick(float dt)
        {
            if (CampTrip(dt, IsGathered)) return; // work camp trips
            if (HandleStore(dt, Stores, false)) return;
            if (NoRoomLeft(dt, Stores)) return;
            if (HandlePickup(dt, n => (VillagerConfig.GatherSet.Contains(n) && !Full(n)) || (HiveGood(n) && !Unwanted(n)))) return;
            if (m_pick == null && HandleHives(dt)) return; // beehives and birds' nests

            if (m_pick == null || !CanPick(m_pick))
            {
                m_pick = null;
                if (Time.time >= m_scan && TakeSearch())
                {
                    m_scan = Time.time + Perf.Wait(3f);
                    m_skipped = "";
                    m_pick = Scan.NearestOnBoard<Pickable>(V.Center, V.Radius, V.transform.position, "pick", CanPickShared, p => Free(p), out m_pickCollider,
                                                           false, () => m_skipped, out string note);
                    if (note.Length > 0) m_skipped = note;
                    m_foundNothing = m_pick == null;
                    if (m_pick != null) { Claims.Claim(V, m_pick); Progress(); }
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
                if (BreakStone(dt)) return;
                if (StoreWhenIdle(dt, Stores)) return;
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
                WardIsLove.Pick(V, m_pick, out bool stopped);
                Ignore(m_pick, stopped ? 120f : 10f); // give the drop a moment to appear before looking again
                m_pick = null;
                m_scan = Time.time + 0.5f; // look for the next one soon, after the drop is picked up
            }
        }
    }
}
