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
        protected override float StoreBonusChance(string prefab) => LevelPerks.StoreBonus(V); // level 5

        public WoodcutterJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Woodcutter;
        public override bool HoldsTool => true;

        private static bool IsWood(ItemDrop.ItemData it) => VillagerConfig.WoodSet.Contains(ItemUtil.PrefabName(it));

        public override void Tick(float dt)
        {
            if (CampTrip(dt, IsWood) || TripWaits(dt)) return; // work camp trips
            if (HandleStore(dt, IsWood, false)) return;
            if (NoRoomLeft(dt, IsWood)) return;
            if (HandlePickup(dt, n => VillagerConfig.WoodSet.Contains(n) && !Full(n))) return;

            if (!FindTree())
            {
                if (Waiting) return;
                if (Tree.Has(V, "forestry") && PlantInAreas(dt, AreaMarker.Kind.Forest)) return;
                if (StoreWhenIdle(dt, IsWood)) return;
                Idle(NothingLeft(TripNote.Length > 0 ? "nothing left to chop; " + TripNote : "nothing left to chop"), dt);
                return;
            }

            int tier = ToolTier(m_target);
            ToolState axe = EnsureTool(dt, it => it.m_shared.m_damages.m_chop > 0f && it.m_shared.m_toolTier >= tier
                ? it.m_shared.m_damages.m_chop + it.m_shared.m_toolTier : 0f, "an axe"); // from a chest if need be
            if (axe == ToolState.Fetching) return;
            if (axe == ToolState.None)
            {
                Ignore(m_target, 60f);
                string what = Clean(m_target.name);
                m_target = null;
                int best = BestToolTier(it => it.m_shared.m_damages.m_chop > 0f);
                Idle(best < 0 ? "needs an axe in their pack or a settlement chest" : $"needs an axe of tier {tier} or better for {what} (best in pack: tier {best}; none in the chests)", dt);
                return;
            }
            WorkOnTarget(dt, "chopping");
        }

        /// <summary>
        /// The downward chop (the axe's second attack) where a player would use it: on stumps, and on logs lying
        /// below the villager's feet (their top under LowChopBelow), which the level swing passes over.
        /// </summary>
        protected override bool PowerSwing(Vector3 point)
        {
            if (!VillagerConfig.LowChop.Value || m_target == null) return false;
            if (m_target is Destructible d) return d.m_destructibleType == DestructibleType.Tree; // a stump
            if (!(m_target is TreeLog)) return false;
            float top = float.MinValue;
            foreach (Collider c in m_target.GetComponentsInChildren<Collider>())
                if (c != null && c.enabled && !c.isTrigger) top = Mathf.Max(top, c.bounds.max.y);
            return top > float.MinValue && top < V.transform.position.y + VillagerConfig.LowChopBelow.Value;
        }

        private List<AreaMarker> m_forests = new List<AreaMarker>();
        protected override List<AreaMarker> ExtraAreas() => m_forests; // big forests reach past the edge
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
                var log = NearestOnBoard<TreeLog>("log", l => l.m_nview && l.m_nview.IsValid(), false);
                if (log != null) return log;
                var stump = NearestOnBoard<Destructible>("stump", d => d.m_nview && d.m_nview.IsValid() && d.m_destructibleType == DestructibleType.Tree, false);
                if (stump != null) return stump;
                m_skipped = "";
                return NearestOnBoard<TreeBase>("tree", t => t.m_nview && t.m_nview.IsValid() && MayFell(t) && MayGather(t, VillagerConfig.WoodSet)); // full labelled chests, or never (logs and stumps are cleared anyway)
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
