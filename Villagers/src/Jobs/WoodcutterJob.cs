using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Chops trees, logs and stumps and stores the wood. With forest markers in the settlement, it only fells
    /// standing trees inside them and plants saplings there where there's room; without, it works the whole
    /// settlement but leaves trees near buildings.
    /// </summary>
    internal class WoodcutterJob : VillagerJob
    {
        public WoodcutterJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Woodcutter;
        public override bool HoldsTool => true;

        private static bool IsWood(ItemDrop.ItemData it) => VillagerConfig.WoodSet.Contains(ItemUtil.PrefabName(it));

        public override void Tick(float dt)
        {
            if (HandleStore(dt, IsWood, false)) return;
            if (HandlePickup(dt, n => VillagerConfig.WoodSet.Contains(n))) return;

            if (!FindTree())
            {
                if (Waiting) return;
                if (PlantInAreas(dt, AreaMarker.Kind.Forest)) return;
                if (HandleStore(dt, IsWood, true)) return;
                Idle("nothing left to chop", dt);
                return;
            }

            int tier = ToolTier(m_target);
            bool hasAxe = V.EquipTool(it => it.m_shared.m_damages.m_chop > 0f && it.m_shared.m_toolTier >= tier
                ? it.m_shared.m_damages.m_chop + it.m_shared.m_toolTier : 0f);
            if (!hasAxe)
            {
                Ignore(m_target, 60f);
                m_target = null;
                Idle(tier > 0 ? "needs a better axe" : "needs an axe in their pack", dt);
                return;
            }
            WorkOnTarget(dt, "chopping");
        }

        private List<AreaMarker> m_forests = new List<AreaMarker>();
        private float m_forestCheck;

        /// <summary>Where standing trees may be felled: inside forest markers if there are any.</summary>
        private bool MayFell(TreeBase t)
        {
            if (m_forests.Count > 0) return m_forests.Any(f => f && f.Covers(t.transform.position));
            return !NearBuilding(t.transform.position, VillagerConfig.AvoidBuildingsDistance.Value);
        }

        private bool FindTree()
        {
            if (Time.time >= m_forestCheck)
            {
                m_forestCheck = Time.time + 10f;
                m_forests = AreaMarker.In(AreaMarker.Kind.Forest, V.Center, V.Radius);
            }
            return KeepOrFindTarget(StillThere, () =>
            {
                // Felled logs and stumps first: they're already down and in the way.
                // Logs and stumps appear when a tree falls, so look for them fresh; standing trees come from the shared scan.
                var log = Nearest<TreeLog>(l => l.m_nview && l.m_nview.IsValid(), false);
                if (log != null) return log;
                var stump = Nearest<Destructible>(d => d.m_nview && d.m_nview.IsValid() && d.m_destructibleType == DestructibleType.Tree, false);
                if (stump != null) return stump;
                return Nearest<TreeBase>(t => t.m_nview && t.m_nview.IsValid() && MayFell(t));
            });
        }

        private static bool StillThere(Component c)
        {
            switch (c)
            {
                case TreeLog l: return l.m_nview && l.m_nview.IsValid();
                case Destructible d: return d.m_nview && d.m_nview.IsValid();
                case TreeBase t: return t.m_nview && t.m_nview.IsValid();
                default: return false;
            }
        }

        private static int ToolTier(Component c)
        {
            switch (c)
            {
                case TreeBase t: return t.m_minToolTier;
                case TreeLog l: return l.m_minToolTier;
                case Destructible d: return d.m_minToolTier;
                default: return 0;
            }
        }
    }
}
