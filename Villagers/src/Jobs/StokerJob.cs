using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Keeps smelters, kilns, furnaces (and, if enabled, fires and torches) fed from settlement chests,
    /// and stores what they produce.
    /// </summary>
    internal class StokerJob : VillagerJob
    {
        public StokerJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Stoker;

        private class Task
        {
            public Component Station;
            public string Prefab;      // item prefab name, for the smelter RPC
            public string SharedName;  // item's $name, to match inventory items
            public int Amount;
            public bool IsOre;
        }

        private Task m_task;
        private float m_planAt;
        private Container m_fetchChest;
        private readonly HashSet<string> m_outputs = new HashSet<string>();

        private bool IsOutput(ItemDrop.ItemData it) => m_outputs.Contains(ItemUtil.PrefabName(it));

        // 0.53.0: what we're carrying to a station isn't stored back first (coal fetched for a smelter is also a kiln's output).
        private bool IsOutputToStore(ItemDrop.ItemData it) =>
            IsOutput(it) && (m_task == null || it.m_shared.m_name != m_task.SharedName);

        /// <summary>
        /// 0.53.0: a kiln (every conversion makes Coal) is only fed the wood named in StokerKilnWood, so fine wood and
        /// core wood stay in the chests for building. Smelters and furnaces take everything they accept, as before.
        /// </summary>
        private static bool Allowed(Smelter s, Smelter.ItemConversion conv)
        {
            if (!IsKiln(s)) return true;
            string list = VillagerConfig.StokerKilnWood.Value ?? "";
            string name = conv.m_from.gameObject.name;
            foreach (string part in list.Split(','))
                if (part.Trim().Length > 0 && string.Equals(part.Trim(), name, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static bool IsKiln(Smelter s)
        {
            bool any = false;
            foreach (Smelter.ItemConversion conv in s.m_conversion)
            {
                if (!conv.m_to || !conv.m_from) continue;
                if (conv.m_to.gameObject.name != "Coal") return false;
                any = true;
            }
            return any;
        }

        public override void Tick(float dt)
        {
            if (HandleStore(dt, IsOutputToStore, false)) return;
            if (HandlePickup(dt, n => m_outputs.Contains(n))) return;

            if (m_task == null || !m_task.Station)
            {
                m_task = null;
                if (Time.time >= m_planAt)
                {
                    m_planAt = Time.time + Perf.Wait(4f); // 0.63.0
                    m_task = Plan();
                    if (m_task != null) { Claims.Claim(V, m_task.Station); Progress(); }
                }
            }
            if (m_task == null)
            {
                if (HandleStore(dt, IsOutput, true)) return;
                NothingToStoke(dt);
                return;
            }

            int carried = V.Pack.CountItems(m_task.SharedName);
            if (carried <= 0) { Fetch(dt); return; }
            Deliver(dt, carried);
        }

        /// <summary>Every smelter is fed. The Blacksmith (phase 5) does its smithing here.</summary>
        protected virtual void NothingToStoke(float dt) => Idle(StokeWhy, dt);

        /// <summary>
        /// 0.41.0: why the last plan found nothing to carry, with names: "no Copper ore or Tin ore in the chests for the smelter",
        /// "no Coal in the chests for the smelter", or "everything is fed". One reason at a time, the nearest station's first.
        /// </summary>
        protected string StokeWhy { get; private set; } = "everything is fed";

        private static string L(string shared) => Localization.instance.Localize(shared);

        private void Fetch(float dt)
        {
            if (m_fetchChest == null || !ChestUtil.IsUsableChest(m_fetchChest))
            {
                m_fetchChest = ChestUtil.FindChestWith(V.Center, V.Radius, it => it.m_shared.m_name == m_task.SharedName, V.transform.position);
                if (m_fetchChest == null) { m_task = null; return; }
            }
            V.SetStatus("fetching " + Localization.instance.Localize(m_task.SharedName));
            Go g = GoTo(m_fetchChest, m_fetchChest.transform.position, 2f, dt);
            if (g == Go.GaveUp) { m_fetchChest = null; m_task = null; return; }
            if (g == Go.Arrived)
            {
                if (ChestUtil.Take(m_fetchChest, V.Pack, it => it.m_shared.m_name == m_task.SharedName, m_task.Amount) > 0) Progress();
                m_fetchChest = null;
                if (V.Pack.CountItems(m_task.SharedName) <= 0) m_task = null;
            }
        }

        private void Deliver(float dt, int carried)
        {
            V.SetStatus("feeding " + Localization.instance.Localize(StationName(m_task.Station)));
            Go g = GoTo(m_task.Station, m_task.Station.transform.position, 2.2f, dt);
            if (g == Go.GaveUp) { m_task = null; return; }
            if (g != Go.Arrived) return;

            int n = Mathf.Min(carried, m_task.Amount);
            ZNetView nview = m_task.Station.GetComponent<ZNetView>();
            for (int i = 0; i < n; i++)
            {
                if (m_task.IsOre) nview.InvokeRPC("RPC_AddOre", m_task.Prefab);
                else nview.InvokeRPC("RPC_AddFuel");
                V.Pack.RemoveItem(m_task.SharedName, 1);
            }
            if (m_task.Station is Smelter s && s.m_emptyOreSwitch != null) nview.InvokeRPC("RPC_EmptyProcessed");
            m_task = null;
            Progress();
            Claims.Release(V);
        }

        protected override bool Busy => m_task != null;
        protected override string BusyWith => m_task != null && m_task.Station ? m_task.Station.name : "a station";
        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.Smelter, RoleSign.Role.Blacksmith, RoleSign.Role.Storehouse }; // 0.25.0: Smelter first

        protected override void Abandon()
        {
            if (m_task != null && m_task.Station) Ignore(m_task.Station, 120f);
            m_task = null;
            m_fetchChest = null;
            base.Abandon();
        }

        private static string StationName(Component c)
        {
            if (c is Smelter s) return s.m_name;
            if (c is Fireplace f) return f.m_name;
            return "fire";
        }

        private Task Plan()
        {
            List<Container> chests = ChestUtil.ChestsAround(V.Center, V.Radius);
            int Available(string sharedName) =>
                V.Pack.CountItems(sharedName) + chests.Sum(c => c.GetInventory().CountItems(sharedName));

            var smelters = new List<Smelter>();
            var fires = new List<Fireplace>();
            foreach (Collider col in Scan.Shared(V.Center, V.Radius)) // 0.65.0
            {
                Smelter s = col.GetComponentInParent<Smelter>();
                if (s && !smelters.Contains(s) && s.m_nview && s.m_nview.IsValid()) smelters.Add(s);
                Fireplace f = col.GetComponentInParent<Fireplace>();
                if (f && !fires.Contains(f) && f.m_nview && f.m_nview.IsValid() && !f.m_infiniteFuel) fires.Add(f);
            }

            // 0.25.0: once the settlement has a Smelter sign, only the smelters inside a Smelter building.
            Settlement here = Settlement.For(V.Center, V.Radius);
            smelters.RemoveAll(s => here.IsWarded(s)); // 0.42.0: another player's ward
            fires.RemoveAll(f => Wards.Blocks(f.transform.position, here.Owner));
            if (here.HasRole(RoleSign.Role.Smelter))
                smelters.RemoveAll(s => { RoleSign b = here.BuildingAt(s.transform.position); return b == null || b.CurrentRole != RoleSign.Role.Smelter; });

            foreach (Smelter s in smelters)
                foreach (Smelter.ItemConversion conv in s.m_conversion)
                    if (conv.m_to) m_outputs.Add(conv.m_to.gameObject.name);

            var why = new List<string>(); // 0.41.0
            if (smelters.Count == 0) why.Add(here.HasRole(RoleSign.Role.Smelter) ? "no smelter or kiln inside a Smelter building" : "no smelter or kiln here");

            foreach (Smelter s in smelters.OrderBy(x => Vector3.Distance(V.transform.position, x.transform.position)))
            {
                if (!Free(s)) continue;
                if (s.m_fuelItem != null && s.m_maxFuel > 0)
                {
                    int need = Mathf.FloorToInt(s.m_maxFuel - s.GetFuel());
                    string name = s.m_fuelItem.m_itemData.m_shared.m_name;
                    if (need >= Mathf.Max(1, s.m_maxFuel / 2))
                    {
                        if (Available(name) > 0)
                            return new Task { Station = s, Prefab = s.m_fuelItem.gameObject.name, SharedName = name, Amount = need };
                        why.Add($"no {L(name)} in the chests for the {L(s.m_name)} ({s.GetFuel():0} of {s.m_maxFuel} in it)");
                    }
                }
                int oreRoom = s.m_maxOre - s.GetQueueSize();
                if (oreRoom >= Mathf.Max(1, s.m_maxOre / 2))
                {
                    var inputs = new List<string>();
                    foreach (Smelter.ItemConversion conv in s.m_conversion)
                    {
                        if (!conv.m_from || !Allowed(s, conv)) continue; // 0.53.0
                        string name = conv.m_from.m_itemData.m_shared.m_name;
                        if (Available(name) > 0)
                            return new Task { Station = s, Prefab = conv.m_from.gameObject.name, SharedName = name, Amount = oreRoom, IsOre = true };
                        if (inputs.Count < 4) inputs.Add(L(name));
                    }
                    if (inputs.Count > 0) why.Add($"no {string.Join(" or ", inputs)} in the chests for the {L(s.m_name)}");
                }
            }

            if (VillagerConfig.StokerFillFires.Value)
            {
                foreach (Fireplace f in fires.OrderBy(x => Vector3.Distance(V.transform.position, x.transform.position)))
                {
                    if (f.m_fuelItem == null || !Free(f)) continue;
                    float fuel = f.m_nview.GetZDO().GetFloat(ZDOVars.s_fuel, 0f);
                    int need = Mathf.FloorToInt(f.m_maxFuel - fuel);
                    string name = f.m_fuelItem.m_itemData.m_shared.m_name;
                    if (fuel < f.m_maxFuel * 0.5f && need >= 1)
                    {
                        if (Available(name) > 0)
                            return new Task { Station = f, Prefab = f.m_fuelItem.gameObject.name, SharedName = name, Amount = need };
                        why.Add($"no {L(name)} in the chests for the {L(f.m_name)}");
                    }
                }
            }
            StokeWhy = why.Count > 0 ? why[0] + (why.Count > 1 ? $" (and {why.Count - 1} more)" : "") : "everything is fed";
            return null;
        }
    }
}
