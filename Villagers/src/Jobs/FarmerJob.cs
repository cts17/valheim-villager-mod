using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Harvests ripe crops inside the settlement and replants each spot with the right seed.
    /// Inside fenced fields (field gates) it also cultivates the ground and plants new crops on its own,
    /// using seeds from its pack or the settlement chests. Stores the harvest.
    /// </summary>
    internal class FarmerJob : VillagerJob
    {
        protected override float StoreBonusChance(string prefab) => LevelPerks.StoreBonus(V); // 0.122.0: level 10

        public FarmerJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Farmer;

        private static bool IsProduce(string prefab) => PlantTable.Produce.Contains(prefab);
        private static bool IsProduce(ItemDrop.ItemData it) => IsProduce(ItemUtil.PrefabName(it));

        private class Replant
        {
            public Vector3 Pos;
            public Quaternion Rot;
            public PlantInfo Info;
            public float NotBefore;
        }

        private readonly List<Replant> m_replant = new List<Replant>();
        private Pickable m_harvest;
        private float m_scanAt;

        public override void Tick(float dt)
        {
            if (!PlantTable.Ready)
            {
                Idle("doesn't know any crops", dt);
                return;
            }

            long t = PerfMeter.Begin(); // 0.124.4: each step timed for the longest-run line
            if (HandleStore(dt, IsProduce, false)) { PerfMeter.Step("storing", t); return; }
            PerfMeter.Step("storing", t); t = PerfMeter.Begin();
            if (HandlePickup(dt, IsProduce)) { PerfMeter.Step("picking up", t); return; }
            PerfMeter.Step("picking up", t); t = PerfMeter.Begin();
            if (DoReplant(dt)) { PerfMeter.Step("replanting", t); return; }
            PerfMeter.Step("replanting", t); t = PerfMeter.Begin();
            if (DoHarvest(dt)) { PerfMeter.Step("harvest search", t); return; }
            PerfMeter.Step("harvest search", t); t = PerfMeter.Begin();
            bool planted = PlantInAreas(dt, AreaMarker.Kind.Field);
            PerfMeter.Step("planting spot search", t);
            if (planted) return;
            if (HandleStore(dt, IsProduce, true)) return;

            if (Waiting) return;
            Idle(AreaMarker.In(AreaMarker.Kind.Field, V.Center, V.Radius).Count > 0
                ? "crops are growing" : "crops are growing (build a field gate in a fence for more)", dt);
        }

        // ---------- harvesting ----------

        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.Farm, RoleSign.Role.Storehouse };

        private bool Ripe(Pickable p) => p && !IsIgnored(p) && RipeShared(p);

        /// <summary>0.90.0: the part of Ripe that's the same for every farmer (for the work board).</summary>
        private static bool RipeShared(Pickable p)
        {
            if (!p || !p.m_nview || !p.m_nview.IsValid() || p.m_picked) return false;
            PlantInfo info = PlantTable.ByGrown(Utils.GetPrefabName(p.gameObject));
            return info != null && !info.IsTree;
        }

        private bool DoHarvest(float dt)
        {
            if (!Ripe(m_harvest))
            {
                m_harvest = null;
                if (Time.time < m_scanAt || !TakeSearch()) return false;
                m_scanAt = Time.time + Perf.Wait(3f); // 0.63.0
                m_harvest = Scan.NearestOnBoard<Pickable>(V.Center, V.Radius, V.transform.position, "ripe", RipeShared, p => Free(p), out _, false, null, out _);
                if (m_harvest == null) return false;
                Claims.Claim(V, m_harvest);
                Progress();
            }

            V.SetStatus("harvesting");
            Go g = GoTo(m_harvest, m_harvest.transform.position, 1.6f, dt);
            if (g == Go.GaveUp) { m_harvest = null; return false; }
            if (g == Go.Arrived)
            {
                PlantInfo info = PlantTable.ByGrown(Utils.GetPrefabName(m_harvest.gameObject));
                Vector3 pos = m_harvest.transform.position;
                Quaternion rot = m_harvest.transform.rotation;
                if (m_harvest.Interact(V.m_humanoid, false, false) && info != null)
                    m_replant.Add(new Replant { Pos = pos, Rot = rot, Info = info, NotBefore = Time.time + 2f });
                Ignore(m_harvest, 10f);
                m_harvest = null;
                Progress();
                if (Perf.NextTaskAtOnce) m_scanAt = 0f; // 0.63.0: High: straight on to the next ripe crop
            }
            return true;
        }

        // ---------- replanting harvested spots ----------

        private bool DoReplant(float dt)
        {
            Replant r = m_replant.FirstOrDefault(x => Time.time >= x.NotBefore);
            if (r == null) return false;
            if (Seasons.Kills(r.Info)) { m_replant.Remove(r); return false; } // 0.99.1: winter would kill it

            if (V.Pack.CountItems(r.Info.SeedShared) <= 0)
            {
                if (!FetchFromChests(dt, r.Info.SeedShared, VillagerConfig.FarmerSeedFetch.Value)) m_replant.Remove(r);
                return true;
            }

            V.SetStatus("replanting");
            Go g = GoTo(null, r.Pos, 1.6f, dt);
            if (g == Go.GaveUp) { m_replant.Remove(r); return false; }
            if (g != Go.Arrived) return true;

            Vector3 pos = r.Pos;
            if (PlantTable.HasRoom(pos, r.Info, Mathf.Max(0.3f, r.Info.Plant.m_growRadius * 0.9f)) && PlantTable.Ground(ref pos)
                && (!r.Info.Plant.m_needCultivatedGround || PlantTable.IsCultivated(pos)))
            {
                PlantTable.Place(r.Info, pos, r.Rot, V.OwnerId);
                Leveling.Work(V, 0.5f); // 0.20.0
                if (!LevelPerks.KeepSeed(V)) V.Pack.RemoveItem(r.Info.SeedShared, 1); // 0.122.0: level 15
                Progress();
            }
            m_replant.Remove(r);
            return true;
        }
    }
}
