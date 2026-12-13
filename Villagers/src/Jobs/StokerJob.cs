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

        /// <summary>0.79.0: one thing to put in a station (a station's whole load is fetched, then put in at once).</summary>
        private class Load
        {
            public string Prefab;      // item prefab name, for the smelter RPC
            public string SharedName;  // item's $name, to match inventory items
            public int Amount;
            public bool IsOre;
        }

        private class Task
        {
            public Component Station;
            public readonly List<Load> Loads = new List<Load>();
            public string SharedName => Loads.Count > 0 ? Loads[0].SharedName : "";
            public bool Carries(string shared) { foreach (Load l in Loads) if (l.SharedName == shared) return true; return false; }
        }

        private Task m_task;
        private float m_planAt;
        private Container m_fetchChest;
        private readonly HashSet<string> m_outputs = new HashSet<string>();

        private bool IsOutput(ItemDrop.ItemData it) => m_outputs.Contains(ItemUtil.PrefabName(it));

        // 0.53.0: what we're carrying to a station isn't stored back first (coal fetched for a smelter is also a kiln's output).
        private bool IsOutputToStore(ItemDrop.ItemData it) =>
            IsOutput(it) && (m_task == null || !m_task.Carries(it.m_shared.m_name));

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

            // 0.79.0: gather the whole load (fuel and every kind of ore that fits, from as many chests as it takes),
            // then put it all in at one visit.
            if (!m_loaded && Fetch(dt)) return;
            m_loaded = true;
            bool any = false;
            foreach (Load l in m_task.Loads) if (V.Pack.CountItems(l.SharedName) > 0) { any = true; break; }
            if (!any) { m_task = null; return; }
            Deliver(dt);
        }

        private bool m_loaded;

        private int Short(Load l) => Mathf.Max(0, l.Amount - V.Pack.CountItems(l.SharedName));

        /// <summary>Every smelter is fed. The Blacksmith (phase 5) does its smithing here.</summary>
        protected virtual void NothingToStoke(float dt) => Idle(StokeWhy, dt);

        /// <summary>
        /// 0.41.0: why the last plan found nothing to carry, with names: "no Copper ore or Tin ore in the chests for the smelter",
        /// "no Coal in the chests for the smelter", or "everything is fed". One reason at a time, the nearest station's first.
        /// </summary>
        protected string StokeWhy { get; private set; } = "everything is fed";

        private static string L(string shared) => Localization.instance.Localize(shared);

        /// <summary>Still gathering: true while there's more of the load to fetch from a chest that has it.</summary>
        private bool Fetch(float dt)
        {
            bool Wanted(ItemDrop.ItemData it)
            {
                foreach (Load l in m_task.Loads) if (l.SharedName == it.m_shared.m_name && Short(l) > 0) return true;
                return false;
            }
            if (m_fetchChest == null || !ChestUtil.IsUsableChest(m_fetchChest))
            {
                m_fetchChest = ChestUtil.FindChestWith(V.Center, V.Radius, Wanted, V.transform.position);
                if (m_fetchChest == null) return false; // nothing more to be had: take what we have
            }
            V.SetStatus("fetching " + Localization.instance.Localize(m_task.SharedName) + (m_task.Loads.Count > 1 ? $" and {m_task.Loads.Count - 1} more" : ""));
            Go g = GoTo(m_fetchChest, m_fetchChest.transform.position, 2f, dt);
            if (g == Go.GaveUp) { Ignore(m_fetchChest, 60f); m_fetchChest = null; return false; } // can't reach it: load what we have
            if (g != Go.Arrived) return true;
            int took = 0;
            foreach (Load l in m_task.Loads)
            {
                int want = Short(l);
                if (want > 0) took += ChestUtil.Take(m_fetchChest, V.Pack, it => it.m_shared.m_name == l.SharedName, want);
            }
            if (took > 0) Progress();
            m_fetchChest = null;
            foreach (Load l in m_task.Loads) if (Short(l) > 0) return true; // another chest may have the rest
            return false;
        }

        private void Deliver(float dt)
        {
            V.SetStatus("feeding " + Localization.instance.Localize(StationName(m_task.Station)));
            Go g = GoTo(m_task.Station, m_task.Station.transform.position, 2.2f, dt);
            if (g == Go.GaveUp) { m_task = null; return; }
            if (g != Go.Arrived) return;

            ZNetView nview = m_task.Station.GetComponent<ZNetView>();
            foreach (Load l in m_task.Loads)
            {
                int n = Mathf.Min(V.Pack.CountItems(l.SharedName), l.Amount);
                for (int i = 0; i < n; i++)
                {
                    if (l.IsOre) nview.InvokeRPC("RPC_AddOre", l.Prefab, false); // 0.78.0: the game now also takes "cheated"
                    else nview.InvokeRPC("RPC_AddFuel");
                }
                if (n > 0) V.Pack.RemoveItem(l.SharedName, n);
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

        private Task Begin(Task t)
        {
            m_loaded = false;
            m_fetchChest = null;
            return t;
        }

        private Task Plan()
        {
            List<Container> chests = ChestUtil.ChestsAround(V.Center, V.Radius);
            int Available(string sharedName) =>
                V.Pack.CountItems(sharedName) + chests.Sum(c => c.GetInventory().CountItems(sharedName));

            // 0.68.0: from the settlement's shared work lists
            List<Smelter> smelters = Scan.Of<Smelter>(V.Center, V.Radius);
            smelters.RemoveAll(s => !s.m_nview || !s.m_nview.IsValid());
            List<Fireplace> fires = Scan.Of<Fireplace>(V.Center, V.Radius);
            fires.RemoveAll(f => !f.m_nview || !f.m_nview.IsValid() || f.m_infiniteFuel);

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
                // 0.79.0: a station that wants feeding (fuel or ore down to half) gets its whole load in one visit:
                // fuel topped up to full, and as much ore of every kind it takes as fits.
                int fuelNeed = s.m_fuelItem != null && s.m_maxFuel > 0 ? Mathf.FloorToInt(s.m_maxFuel - s.GetFuel()) : 0;
                int oreRoom = s.m_maxOre - s.GetQueueSize();
                bool fuelLow = fuelNeed >= Mathf.Max(1, s.m_maxFuel / 2);
                bool oreLow = oreRoom >= Mathf.Max(1, s.m_maxOre / 2);
                if (!fuelLow && !oreLow) continue;
                var task = new Task { Station = s };
                if (fuelNeed > 0)
                {
                    string name = s.m_fuelItem.m_itemData.m_shared.m_name;
                    int have = Available(name);
                    if (have > 0) task.Loads.Add(new Load { Prefab = s.m_fuelItem.gameObject.name, SharedName = name, Amount = Mathf.Min(fuelNeed, have) });
                    else if (fuelLow) why.Add($"no {L(name)} in the chests for the {L(s.m_name)} ({s.GetFuel():0} of {s.m_maxFuel} in it)");
                }
                if (oreRoom > 0)
                {
                    var inputs = new List<string>();
                    int room = oreRoom;
                    foreach (Smelter.ItemConversion conv in s.m_conversion)
                    {
                        if (room <= 0) break;
                        if (!conv.m_from || !Allowed(s, conv)) continue; // 0.53.0
                        string name = conv.m_from.m_itemData.m_shared.m_name;
                        if (task.Carries(name)) continue;
                        int have = Available(name);
                        if (have > 0)
                        {
                            int take = Mathf.Min(room, have);
                            task.Loads.Add(new Load { Prefab = conv.m_from.gameObject.name, SharedName = name, Amount = take, IsOre = true });
                            room -= take;
                        }
                        else if (inputs.Count < 4) inputs.Add(L(name));
                    }
                    if (oreLow && room == oreRoom && inputs.Count > 0) why.Add($"no {string.Join(" or ", inputs)} in the chests for the {L(s.m_name)}");
                }
                // Worth a trip only if it fills what was low (fuel alone for a station low on ore isn't).
                bool fillsLow = false;
                foreach (Load l in task.Loads) if (l.IsOre ? oreLow : fuelLow) { fillsLow = true; break; }
                if (fillsLow) return Begin(task);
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
                        {
                            var task = new Task { Station = f };
                            task.Loads.Add(new Load { Prefab = f.m_fuelItem.gameObject.name, SharedName = name, Amount = Mathf.Min(need, Available(name)) });
                            return Begin(task);
                        }
                        why.Add($"no {L(name)} in the chests for the {L(f.m_name)}");
                    }
                }
            }
            StokeWhy = why.Count > 0 ? why[0] + (why.Count > 1 ? $" (and {why.Count - 1} more)" : "") : "everything is fed";
            return null;
        }
    }
}
