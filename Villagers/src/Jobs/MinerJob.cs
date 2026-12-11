using System.Linq;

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

        public override void Tick(float dt)
        {
            if (HandleStore(dt, IsMined, false)) return;
            if (HandlePickup(dt, n => VillagerConfig.MineSet.Contains(n))) return;

            bool found = KeepOrFindTarget(StillThere, () =>
            {
                var r5 = Nearest<MineRock5>(r => r.m_nview && r.m_nview.IsValid() && NameMatches(r));
                if (r5 != null) return r5;
                var r = Nearest<MineRock>(x => x.m_nview && x.m_nview.IsValid() && NameMatches(x));
                if (r != null) return r;
                return Nearest<Destructible>(d => d.m_nview && d.m_nview.IsValid()
                    && d.m_destructibleType != DestructibleType.Tree && d.GetComponent<Piece>() == null && NameMatches(d));
            });
            if (!found)
            {
                if (HandleStore(dt, IsMined, true)) return;
                V.SetStatus("nothing left to mine");
                V.IdleNearHome(dt);
                return;
            }

            int tier = ToolTier(m_target);
            bool hasPick = V.EquipTool(it => it.m_shared.m_damages.m_pickaxe > 0f && it.m_shared.m_toolTier >= tier
                ? it.m_shared.m_damages.m_pickaxe + it.m_shared.m_toolTier : 0f);
            if (!hasPick)
            {
                V.SetStatus(tier > 0 ? "needs a better pickaxe" : "needs a pickaxe in their pack");
                Ignore(m_target, 60f);
                m_target = null;
                V.IdleNearHome(dt);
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
