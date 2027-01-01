using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A farmer's compost work: spreading it on the fields that use it, filling the Farm's bin with what its Compost tab
    /// names, and emptying it. Spreading comes after the picking and planting, the bin last of all.
    /// </summary>
    internal partial class FarmerJob
    {
        private static string s_compost = "";
        /// <summary>The compost's name in packs and chests, "" when there's no such item.</summary>
        private static string CompostShared => s_compost.Length > 0 ? s_compost : s_compost = UiKit.ItemData(CompostItem.Prefab)?.m_shared.m_name ?? "";

        // ---------- on the field ----------

        private AreaMarker m_spread;
        private Container m_spreadFrom;
        private float m_spreadScan;

        private static int Short(AreaMarker m) => CompostRules.Needs(m.FieldCompost, FieldCrops.Of(m).Planted, CompostBin.Covers);

        /// <summary>Compost for a field where what's left is less than what's planted. True while busy.</summary>
        private bool SpreadCompost(float dt)
        {
            if (!CompostBin.On || !Tree.Has(V, "compost") || CompostShared.Length == 0) return false;
            if (!m_spread || !m_spread.IsValid || !m_spread.FieldUsesCompost || !Free(m_spread))
            {
                m_spread = null;
                if (Time.time < m_spreadScan || !TakeSearch()) return false;
                m_spreadScan = Time.time + Perf.Wait(10f);
                if (InReach(CompostShared) <= 0) return false;
                foreach (AreaMarker m in AreaMarker.In(AreaMarker.Kind.Field, V.Center, V.Radius))
                    if (m.FieldUsesCompost && Free(m) && m.FieldGates()[0] == m && Short(m) > 0) { m_spread = m; break; }
                if (m_spread == null) return false;
                m_spreadFrom = null;
                Claims.Claim(V, m_spread);
                Progress();
            }

            Claims.Claim(V, m_spread); // renewed on a long walk
            if (V.Pack.CountItems(CompostShared) <= 0)
            {
                Trip t = Fetch(dt, ref m_spreadFrom, CompostShared, Mathf.Max(1, Short(m_spread)));
                if (t == Trip.Walking) return true;
                if (t != Trip.Took) { DropSpread(20f); return false; }
            }

            V.SetStatus("spreading compost");
            Go g = GoTo(m_spread, m_spread.m_field.Middle(), 1.6f, dt);
            if (g == Go.Moving) return true;
            if (g == Go.Arrived)
            {
                int n = Mathf.Min(Short(m_spread), V.Pack.CountItems(CompostShared));
                if (n > 0)
                {
                    V.Pack.RemoveItem(CompostShared, n);
                    GoodsDone();
                    m_spread.RequestCompost(n * CompostBin.Covers);
                    if (V.m_humanoid.m_zanim != null) V.m_humanoid.m_zanim.SetTrigger("interact");
                    Leveling.Work(V, n);
                    Progress();
                }
                Ignore(m_spread, 15f); // until the gate's owner has counted it
            }
            DropSpread(g == Go.Arrived ? 0f : 20f);
            return true;
        }

        private void DropSpread(float wait)
        {
            m_spread = null;
            m_spreadFrom = null;
            m_spreadScan = Time.time + wait;
            Claims.Release(V);
        }

        /// <summary>A crop was picked here: where there's compost it uses one, and may give more.</summary>
        private static void Composted(Vector3 pos, PlantInfo info)
        {
            if (!CompostBin.On || string.IsNullOrEmpty(info.Yield)) return;
            foreach (AreaMarker m in AreaMarker.All)
            {
                if (!m || m.CompostLeft <= 0 || !m.Covers(pos)) continue;
                m.RequestCompost(-1);
                int extra = CompostRules.Extra(Random.value, VillagerConfig.CompostTwoExtra.Value, VillagerConfig.CompostOneExtra.Value);
                if (extra > 0) ItemUtil.AddOrDrop(null, info.Yield, extra, pos);
                return;
            }
        }

        // ---------- the bin ----------

        private CompostBin m_bin;
        private string m_rot = "";  // what's being carried to it ($name), "" when it's only to be emptied
        private int m_rotWant;
        private Container m_rotFrom;
        private float m_binScan;

        /// <summary>One trip to the bin: with something to rot, or for the compost that's done. True while busy.</summary>
        private bool TendBin(float dt)
        {
            if (!CompostBin.On || !Tree.Has(V, "compost") || CompostShared.Length == 0) return false;
            if (!m_bin || !m_bin.IsValid || !Free(m_bin) || m_bin.Trouble.Length > 0)
            {
                m_bin = null;
                if (V.PackNearlyFull() || Time.time < m_binScan || !TakeSearch()) return false;
                m_binScan = Time.time + Perf.Wait(15f);
                foreach (RoleSign farm in Here.Signs)
                    if (farm && farm.CurrentRole == RoleSign.Role.Farm && NeedsTending(farm)) break;
                if (m_bin == null) return false;
                m_rotFrom = null;
                Claims.Claim(V, m_bin);
                Progress();
            }

            Claims.Claim(V, m_bin); // renewed on a long walk
            if (m_rot.Length > 0 && V.Pack.CountItems(m_rot) <= 0)
            {
                Trip t = Fetch(dt, ref m_rotFrom, m_rot, m_rotWant);
                if (t == Trip.Walking) return true;
                if (t != Trip.Took) { DropBin(30f); return false; }
            }

            V.SetStatus(m_rot.Length > 0 ? "filling the compost bin" : "emptying the compost bin");
            Collider c = m_bin.GetComponentInChildren<Collider>();
            Go g = GoTo(m_bin, c ? c.ClosestPointOnBounds(V.transform.position) : m_bin.transform.position, 1.8f, dt);
            if (g == Go.Moving) return true;
            if (g == Go.Arrived)
            {
                CompostRules.Bin has = m_bin.Now;
                int n = m_rot.Length > 0 ? Mathf.Min(m_rotWant, V.Pack.CountItems(m_rot), CompostRules.Room(has.Waiting, CompostBin.Holds)) : 0;
                if (n > 0)
                {
                    V.Pack.RemoveItem(m_rot, n);
                    GoodsDone();
                    Here.StockChanged();
                    m_bin.RequestAdd(n);
                    Leveling.Work(V, n * 0.25f);
                }
                if (has.Ready > 0) { m_bin.RequestTake(); m_pickScan = 0f; } // and pick up what fell
                if (V.m_humanoid.m_zanim != null) V.m_humanoid.m_zanim.SetTrigger("interact");
                Ignore(m_bin, 5f); // until whoever runs it has done so
                Progress();
            }
            DropBin(g == Go.Arrived ? 0f : 30f);
            return true;
        }

        private void DropBin(float wait)
        {
            m_bin = null;
            m_rot = "";
            m_rotFrom = null;
            if (wait > 0f) m_binScan = Time.time + wait;
            Claims.Release(V);
        }

        /// <summary>Chooses this Farm's bin and what to bring, if there's a reason to go.</summary>
        private bool NeedsTending(RoleSign farm)
        {
            CompostBin bin = CompostBin.Of(farm);
            if (bin == null || !Free(bin)) return false;
            CompostRules.Bin has = bin.Now;
            m_rot = "";
            m_rotWant = 0;
            Dictionary<string, int> list = farm.ListOrDefault();
            int room = CompostRules.Room(has.Waiting, CompostBin.Holds);
            if (list.Count > 0 && room > 0 && CraftUtil.InChests(Here, CompostShared) + has.Ready < VillagerConfig.CompostKept.Value)
                foreach (KeyValuePair<string, int> kv in list)
                {
                    ItemDrop.ItemData it = CompostItem.MayRot(kv.Key) ? UiKit.ItemData(kv.Key) : null;
                    if (it == null) continue;
                    string shared = it.m_shared.m_name;
                    int n = Mathf.Min(room, it.m_shared.m_maxStackSize, CompostRules.Surplus(CraftUtil.InChests(Here, shared), kv.Value, StockControl.MinOf(Here, shared)));
                    // enough to finish a batch, or it isn't worth the walk
                    if (n > m_rotWant && has.Waiting % CompostBin.Per + n >= CompostBin.Per) { m_rot = shared; m_rotWant = n; }
                }
            if (m_rot.Length == 0 && !CompostRules.WorthFetching(has, CompostBin.Per)) return false;
            m_bin = bin;
            return true;
        }

        /// <summary>From the nearest chest that has it. Its own chest, so it doesn't mix with a trip for seeds.
        /// Noted as goods: what a trip cut short leaves in the pack goes back to a chest (Goods.cs).</summary>
        private Trip Fetch(float dt, ref Container from, string shared, int n)
        {
            bool Same(ItemDrop.ItemData it) => it.m_shared.m_name == shared;
            return ChestTrip(dt, ref from, Same, "fetching " + Loc.Of(shared), c => TakeGoods(c, Same, n), 60f);
        }

        public override void Leave()
        {
            base.Leave();
            m_spread = null;
            m_spreadFrom = null;
            DropBin(0f);
        }
    }
}
