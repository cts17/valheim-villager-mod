using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Harvests ripe crops inside the settlement a whole field at a time, then replants each spot with the right seed,
    /// a square at a stop (GridSize).
    /// Inside fenced fields (field gates) it also cultivates the ground and plants new crops on its own,
    /// using seeds from its pack or the settlement chests. Stores the harvest. Compost: Composting.cs.
    /// </summary>
    internal partial class FarmerJob : VillagerJob
    {
        protected override float StoreBonusChance(string prefab) => CompostItem.Is(prefab) ? 0f : LevelPerks.StoreBonus(V); // level 10

        public FarmerJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Farmer;

        private static bool IsProduce(string prefab) => PlantTable.Produce.Contains(prefab);
        /// <summary>What goes to the chests: the harvest, compost, and what a trip to the bin was cut short with.</summary>
        private bool ToStore(ItemDrop.ItemData it) => IsProduce(ItemUtil.PrefabName(it)) || CompostItem.Is(it) || (m_rot.Length > 0 && it.m_shared.m_name == m_rot);

        /// <summary>A picked spot waiting for its new seed. The villager holds the list, so a spell at another job doesn't lose it.</summary>
        internal class Replant
        {
            public Vector3 Pos;
            public Quaternion Rot;
            public PlantInfo Info;
            public float NotBefore;
        }

        private List<Replant> Spots => V.ToReplant;
        private bool m_sowing;       // the field is picked: every waiting spot is sown before anything else is
        private Replant m_sowNext;   // the spot being walked to
        private Vector3 m_sowFrom;   // where the first of a square was sown
        private PlantInfo m_sowInfo;
        private int m_sowMore;       // how many more from there
        private float m_sowAt;
        private Pickable m_harvest;
        private float m_scanAt;

        public override void Tick(float dt)
        {
            if (!PlantTable.Ready)
            {
                Idle("doesn't know any crops", dt);
                return;
            }
            KeepSpots();

            if (HandleStore(dt, ToStore, false)) return;
            if (HandlePickup(dt, n => CompostItem.Is(n) || (IsProduce(n) && !Full(n)))) return;
            if (Spots.Count == 0) m_sowing = false;
            if (!m_sowing && DoHarvest(dt)) return;
            if (DoReplant(dt)) return;
            if (PlantInAreas(dt, AreaMarker.Kind.Field)) return;
            if (SpreadCompost(dt)) return;
            if (TendBin(dt)) return;
            if (StoreWhenIdle(dt, ToStore)) return;

            if (Waiting) return;
            Idle(m_skipped.Length > 0 ? m_skipped : AreaMarker.In(AreaMarker.Kind.Field, V.Center, V.Radius).Count > 0
                ? "crops are growing" : "crops are growing (build a field gate in a fence for more)", dt);
        }

        // ---------- harvesting ----------

        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.Farm, RoleSign.Role.Storehouse };

        private bool Ripe(Pickable p) => p && !IsIgnored(p) && RipeShared(p);

        /// <summary>The part of Ripe that's the same for every farmer (for the work board).</summary>
        private bool RipeShared(Pickable p)
        {
            if (!p || !p.m_nview || !p.m_nview.IsValid() || p.m_picked) return false;
            PlantInfo info = PlantTable.ByGrown(Utils.GetPrefabName(p.gameObject));
            if (info == null || info.IsTree) return false;
            if (!Full(info.Yield)) return true;
            m_skipped = WhyNot(info.Yield); // it keeps in the ground
            return false;
        }

        /// <summary>Picks what's ripe. Once a field is started, true until all of it is picked.</summary>
        private bool DoHarvest(float dt)
        {
            bool started = Spots.Count > 0;
            if (!Ripe(m_harvest))
            {
                m_harvest = null;
                if (Time.time < m_scanAt || !TakeSearch()) return started;
                m_scanAt = Time.time + Perf.Wait(3f);
                m_skipped = "";
                m_harvest = Scan.NearestOnBoard<Pickable>(V.Center, V.Radius, V.transform.position, "ripe", RipeShared,
                    p => (!started || InStartedField(p)) && Free(p), out _, false, () => m_skipped, out string note);
                if (note.Length > 0) m_skipped = note;
                if (m_harvest == null) { m_sowing = started; return false; }
                Claims.Claim(V, m_harvest);
                Progress();
            }

            V.SetStatus("harvesting");
            Go g = GoTo(m_harvest, m_harvest.transform.position, 1.6f, dt);
            if (g == Go.GaveUp) { m_harvest = null; return started; }
            if (g == Go.Arrived)
            {
                PlantInfo info = PlantTable.ByGrown(Utils.GetPrefabName(m_harvest.gameObject));
                Vector3 pos = m_harvest.transform.position;
                Quaternion rot = m_harvest.transform.rotation;
                if (WardIsLove.Pick(V, m_harvest, out bool stopped) && info != null)
                {
                    Composted(pos, info);
                    Spots.Add(new Replant { Pos = pos, Rot = rot, Info = info, NotBefore = Time.time + 2f });
                }
                Ignore(m_harvest, stopped ? 120f : 10f);
                m_harvest = null;
                Progress();
                m_scanAt = 0f; // straight on to the next ripe crop: a field is picked in one go
            }
            return true;
        }

        private bool InStartedField(Pickable p)
        {
            Vector3 at = p.transform.position;
            foreach (Replant r in Spots)
                if (SowRules.PickFirst(at.x - r.Pos.x, at.z - r.Pos.z)) return true;
            return false;
        }

        // ---------- replanting harvested spots ----------

        private static readonly int K_Spots = "vlg_replant".GetStableHashCode(); // the spots still to sow (SpotRules)

        /// <summary>
        /// Keeps the spots on the villager, so whoever runs the farmer next, or this game after the area was unloaded, sows
        /// the rest of the field. Written every few seconds while they change.
        /// </summary>
        private void KeepSpots()
        {
            string there = V.Zdo.GetString(K_Spots, "");
            if (there != V.m_spotsText) // another game ran them since, or this one has only just started
            {
                V.m_spotsText = there;
                Spots.Clear();
                foreach (SpotRules.Spot s in SpotRules.Parse(there))
                {
                    PlantInfo info = PlantTable.BySeed(s.Seed);
                    if (info != null) Spots.Add(new Replant { Pos = new Vector3(s.X, s.Y, s.Z), Rot = Quaternion.Euler(0f, s.Turn, 0f), Info = info });
                }
                m_sowNext = null;
                m_sowMore = 0;
                return;
            }
            if (Time.time < V.m_spotsAt || (Spots.Count == 0 && there.Length == 0)) return;
            V.m_spotsAt = Time.time + 3f;
            var list = new List<SpotRules.Spot>(Spots.Count);
            foreach (Replant r in Spots)
                list.Add(new SpotRules.Spot { Seed = r.Info.SeedPrefab, X = r.Pos.x, Y = r.Pos.y, Z = r.Pos.z, Turn = r.Rot.eulerAngles.y });
            string now = SpotRules.Text(list);
            if (now == there) return;
            V.m_spotsText = now;
            V.Zdo.Set(K_Spots, now);
        }

        private bool DoReplant(float dt)
        {
            if (SowSquare()) return true;
            if (m_sowNext == null || !Spots.Contains(m_sowNext)) m_sowNext = NextSpot();
            Replant r = m_sowNext;
            if (r == null) return Spots.Count > 0; // only just picked: a moment's wait

            if (V.Pack.CountItems(r.Info.SeedShared) <= 0)
            {
                if (FetchFromChests(dt, r.Info.SeedShared, VillagerConfig.FarmerSeedFetch.Value)) return true;
                if (InReach(r.Info.SeedShared) <= 0) Spots.RemoveAll(x => x.Info == r.Info); // no seeds left for any of them
                else Spots.Remove(r);
                return true;
            }

            V.SetStatus("replanting");
            Go g = GoTo(null, r.Pos, 1.6f, dt);
            if (g == Go.GaveUp) { Spots.Remove(r); return false; }
            if (g != Go.Arrived) return true;

            Sow(r);
            m_sowFrom = r.Pos;
            m_sowInfo = r.Info;
            m_sowMore = SowRules.More(GridSize(V));
            return true;
        }

        /// <summary>The field gates here with a crop chosen on them.</summary>
        private List<AreaMarker> ChosenFields() =>
            AreaMarker.In(AreaMarker.Kind.Field, V.Center, V.Radius).FindAll(m => PlantTable.BySeed(m.Seed) != null);

        /// <summary>The spot's field is set to another crop now. Such a spot isn't sown again: PlantInAreas plants the
        /// chosen crop there, with the room that crop needs.</summary>
        private static bool CropChanged(Replant r, List<AreaMarker> chosen)
        {
            List<string> seeds = null; // a field may have more than one gate
            foreach (AreaMarker m in chosen)
                if (m && m.Covers(r.Pos)) (seeds ?? (seeds = new List<string>())).Add(m.Seed);
            return SowRules.CropChanged(r.Info.SeedPrefab, seeds);
        }

        /// <summary>The nearest spot that can be sown. Drops those of a crop that isn't wanted now, or outside this settlement.</summary>
        private Replant NextSpot()
        {
            if (Spots.Count == 0) return null;
            Spots.RemoveAll(x => Utils.DistanceXZ(x.Pos, V.Center) > V.Radius + 5f); // they've moved since
            List<AreaMarker> chosen = ChosenFields();
            if (chosen.Count > 0) Spots.RemoveAll(x => CropChanged(x, chosen));
            while (true)
            {
                Replant r = Nearest(V.transform.position, x => true);
                if (r == null) return null;
                // winter would kill it, or the Stock tab's maximum is reached
                if (!Seasons.Kills(r.Info) && !EnoughGrown(r.Info)) return r;
                Spots.RemoveAll(x => x.Info == r.Info);
            }
        }

        private Replant Nearest(Vector3 from, System.Func<Replant, bool> ok)
        {
            Replant best = null;
            float bestD = float.MaxValue;
            foreach (Replant x in Spots)
            {
                if (Time.time < x.NotBefore || !ok(x)) continue;
                float d = Utils.DistanceXZ(x.Pos, from);
                if (d < bestD) { best = x; bestD = d; }
            }
            return best;
        }

        /// <summary>The rest of the square around the first spot, a moment apart and without walking. True while busy.</summary>
        private bool SowSquare()
        {
            if (m_sowMore <= 0) return false;
            int n = GridSize(V);
            Replant r = Utils.DistanceXZ(V.transform.position, m_sowFrom) > 2.5f || V.Pack.CountItems(m_sowInfo.SeedShared) <= 0 // called away, or out of seeds
                ? null
                : Nearest(m_sowFrom, x => x.Info == m_sowInfo
                    && SowRules.InSquare(x.Pos.x - m_sowFrom.x, x.Pos.z - m_sowFrom.z, n, m_sowInfo.Spacing));
            if (r == null) { m_sowMore = 0; return false; }
            if (Time.time < m_sowAt) return true;
            V.SetStatus("replanting");
            Vector3 look = r.Pos - V.transform.position; look.y = 0f;
            if (look.sqrMagnitude > 0.01f) V.Face(look);
            Sow(r);
            m_sowMore--;
            return true;
        }

        /// <summary>Puts a new seed in a picked spot, if it still has room, and takes it off the list.</summary>
        private void Sow(Replant r)
        {
            Spots.Remove(r);
            if (CropChanged(r, ChosenFields())) return; // changed on the way here, or halfway through a square
            Vector3 pos = r.Pos;
            if (!PlantTable.HasRoom(pos, r.Info, Mathf.Max(0.3f, r.Info.Plant.m_growRadius * 0.9f)) || !PlantTable.Ground(ref pos)
                || (r.Info.Plant.m_needCultivatedGround && !PlantTable.IsCultivated(pos))) return;
            PlantTable.Place(r.Info, pos, r.Rot, V.OwnerId);
            Leveling.Work(V, 0.5f);
            if (!LevelPerks.KeepSeed(V)) V.Pack.RemoveItem(r.Info.SeedShared, 1); // level 15
            m_sowAt = Time.time + 0.35f;
            Progress();
        }
    }
}
