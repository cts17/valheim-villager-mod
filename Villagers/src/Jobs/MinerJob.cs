using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>Breaks rocks and ore deposits inside the settlement and stores stone and ore.</summary>
    internal class MinerJob : VillagerJob
    {
        public MinerJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Miner;
        public override bool HoldsTool => true;

        private static bool IsMined(ItemDrop.ItemData it) => VillagerConfig.MineSet.Contains(ItemUtil.PrefabName(it));

        private static bool NameMatches(UnityEngine.Component c)
        {
            string n = Utils.GetPrefabName(c.gameObject).ToLowerInvariant();
            return VillagerConfig.MineTargetParts.Any(part => n.Contains(part));
        }

        // 0.25.0: mining markers. With any, the miner only mines inside them (they may stand a little past the settlement's edge).
        private List<AreaMarker> m_mines = new List<AreaMarker>();
        private float m_mineCheck;
        protected override List<AreaMarker> ExtraAreas() => m_mines;

        public override void Tick(float dt)
        {
            if (Time.time >= m_mineCheck)
            {
                m_mineCheck = Time.time + 10f;
                m_mines = AreaMarker.For(AreaMarker.Kind.Mining, V.Center, V.Radius);
            }
            if (HandleStore(dt, IsMined, false)) return;
            if (HandlePickup(dt, n => VillagerConfig.MineSet.Contains(n))) return;

            bool found = KeepOrFindTarget(StillThere, () =>
            {
                m_limitSkipped = "";
                if (m_mines.Count > 0)
                {
                    var m5 = NearestInMarkers<MineRock5>(m_mines, r => r.m_nview && r.m_nview.IsValid() && NameMatches(r) && UnderLimit(r));
                    if (m5 != null) return m5;
                    var m1 = NearestInMarkers<MineRock>(m_mines, x => x.m_nview && x.m_nview.IsValid() && NameMatches(x) && UnderLimit(x));
                    if (m1 != null) return m1;
                    return NearestInMarkers<Destructible>(m_mines, d => d.m_nview && d.m_nview.IsValid()
                        && d.m_destructibleType != DestructibleType.Tree && d.GetComponent<Piece>() == null && NameMatches(d) && UnderLimit(d));
                }
                var r5 = Nearest<MineRock5>(r => r.m_nview && r.m_nview.IsValid() && NameMatches(r) && UnderLimit(r));
                if (r5 != null) return r5;
                var r = Nearest<MineRock>(x => x.m_nview && x.m_nview.IsValid() && NameMatches(x) && UnderLimit(x));
                if (r != null) return r;
                return Nearest<Destructible>(d => d.m_nview && d.m_nview.IsValid()
                    && d.m_destructibleType != DestructibleType.Tree && d.GetComponent<Piece>() == null && NameMatches(d) && UnderLimit(d));
            });
            if (!found)
            {
                if (Waiting) return;
                if (HandleStore(dt, IsMined, true)) return;
                Idle(NothingLeft(m_mines.Count > 0 ? "nothing left to mine inside the mining markers" : "nothing left to mine"), dt); // 0.43.0
                return;
            }

            int tier = ToolTier(m_target);
            ToolState pick = EnsureTool(dt, it => it.m_shared.m_damages.m_pickaxe > 0f && it.m_shared.m_toolTier >= tier
                ? it.m_shared.m_damages.m_pickaxe + it.m_shared.m_toolTier : 0f, "a pickaxe"); // 0.42.0: from a chest if need be
            if (pick == ToolState.Fetching) return;
            if (pick == ToolState.None)
            {
                Ignore(m_target, 60f);
                string what = Clean(m_target.name);
                m_target = null;
                int best = BestToolTier(it => it.m_shared.m_damages.m_pickaxe > 0f);
                Idle(best < 0 ? "needs a pickaxe in their pack or a settlement chest" : $"needs a pickaxe of tier {tier} or better for {what} (best in pack: tier {best}; none in the chests)", dt); // 0.41.0
                return;
            }
            WorkOnTarget(dt, "mining");
        }

        private static bool StillThere(UnityEngine.Component c)
        {
            switch (c)
            {
                case MineRock5 r5: return r5.m_nview && r5.m_nview.IsValid();
                case MineRock r: return r.m_nview && r.m_nview.IsValid();
                case Destructible d: return d.m_nview && d.m_nview.IsValid();
                default: return false;
            }
        }

        private static int ToolTier(UnityEngine.Component c)
        {
            switch (c)
            {
                case MineRock5 r5: return r5.m_minToolTier;
                case MineRock r: return r.m_minToolTier;
                case Destructible d: return d.m_minToolTier;
                default: return 0;
            }
        }
    }
}
