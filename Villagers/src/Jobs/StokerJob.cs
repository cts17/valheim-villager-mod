using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Keeps smelters, kilns, furnaces (and, if enabled, fires and torches) fed from settlement chests,
    /// and stores what they produce.
    /// A station is fed only once it has run out (a fire gone out, a smelter out of fuel or ore), and then
    /// filled as full as the chests allow in one visit; it burns through that before anyone comes back.
    /// </summary>
    internal static class Refuel
    {
        /// <summary>A fire, torch or oven that has gone out.</summary>
        public static bool Dead(float fuel) => fuel < 0.05f;
    }

    internal class StokerJob : VillagerJob
    {
        public StokerJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Stoker;

        /// <summary>One thing to put in a station (a station's whole load is fetched, then put in at once).</summary>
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

        // what we're carrying to a station isn't stored back first (coal fetched for a smelter is also a kiln's output).
        private bool IsOutputToStore(ItemDrop.ItemData it) =>
            IsOutput(it) && (m_task == null || !m_task.Carries(it.m_shared.m_name));

        /// <summary>
        /// A kiln (every conversion makes Coal) is only fed the wood named in StokerKilnWood, so fine wood and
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
                if (Stokes && Time.time >= m_planAt)
                {
                    m_planAt = Time.time + Perf.Wait(4f);
                    m_task = Plan();
                    if (m_task != null) { Claims.Claim(V, m_task.Station); Progress(); }
                }
            }
            if (m_task == null)
            {
                if (StoreWhenIdle(dt, IsOutput)) return;
                NothingToStoke(dt);
                return;
            }

            // gather the whole load (fuel and every kind of ore that fits, from as many chests as it takes),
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

        /// <summary>Every smelter is fed. The Blacksmith does its smithing here.</summary>
        protected virtual void NothingToStoke(float dt) => Idle(StokeWhy, dt);

        /// <summary>Whether this job feeds the smelters (the Tanner does only when the settlement has no Blacksmith).</summary>
        protected virtual bool Stokes => true;

        /// <summary>
        /// Why the last plan found nothing to carry, with names: "no Copper ore or Tin ore in the chests for the smelter",
        /// "no Coal in the chests for the smelter", or "everything is fed". One reason at a time, the nearest station's first.
        /// </summary>
        protected string StokeWhy { get; private set; } = "everything is fed";

        private static string L(string shared) => Loc.Of(shared);

        /// <summary>Still gathering: true while there's more of the load to fetch from a chest that has it.</summary>
        private bool Fetch(float dt)
        {
            bool Wanted(ItemDrop.ItemData it)
            {
                foreach (Load l in m_task.Loads) if (l.SharedName == it.m_shared.m_name && Short(l) > 0) return true;
                return false;
            }
            int TakeLoads(Container c)
            {
                int took = 0;
                foreach (Load l in m_task.Loads)
                {
                    int want = Short(l);
                    if (want > 0) took += ChestUtil.Take(c, V.Pack, it => it.m_shared.m_name == l.SharedName, want);
                }
                return took;
            }
            string status = "fetching " + Loc.Of(m_task.SharedName) + (m_task.Loads.Count > 1 ? $" and {m_task.Loads.Count - 1} more" : "");
            Trip t = ChestTrip(dt, ref m_fetchChest, Wanted, status, TakeLoads, 60f);
            if (t == Trip.Walking) return true;
            if (t == Trip.NoChest || t == Trip.Unreachable) return false; // nothing more to be had, or can't reach it: load what we have
            foreach (Load l in m_task.Loads) if (Short(l) > 0) return true; // another chest may have the rest
            return false;
        }

        private void Deliver(float dt)
        {
            V.SetStatus("feeding " + Loc.Of(StationName(m_task.Station)));
            Go g = GoTo(m_task.Station, m_task.Station.transform.position, 2.2f, dt);
            if (g == Go.GaveUp) { Ignore(m_task.Station, 60f); m_task = null; Claims.Release(V); return; } // not straight back to it
            if (g != Go.Arrived) return;

            V.HandMove();
            ZNetView nview = m_task.Station.GetComponent<ZNetView>();
            foreach (Load l in m_task.Loads)
            {
                int n = Mathf.Min(V.Pack.CountItems(l.SharedName), l.Amount);
                for (int i = 0; i < n; i++)
                {
                    if (l.IsOre) nview.InvokeRPC("RPC_AddOre", l.Prefab, false); // the game now also takes "cheated"
                    else nview.InvokeRPC("RPC_AddFuel");
                }
                if (n > 0) V.Pack.RemoveItem(l.SharedName, n);
            }
            if (m_task.Station is Smelter s && s.m_emptyOreSwitch != null) nview.InvokeRPC("RPC_EmptyProcessed");
            Here.StockChanged(); // what's smelting counts towards the maximum
            m_task = null;
            Progress();
            Claims.Release(V);
        }

        protected override bool Busy => m_task != null;
        protected override string BusyWith => m_task != null && m_task.Station ? m_task.Station.name : "a station";
        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.Smelter, RoleSign.Role.Blacksmith, RoleSign.Role.Storehouse }; // Smelter first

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
            int Available(string sharedName) => InReach(sharedName);

            // from the settlement's shared work lists
            List<Smelter> smelters = Scan.Of<Smelter>(V.Center, V.Radius);
            smelters.RemoveAll(s => !s.m_nview || !s.m_nview.IsValid());
            List<Fireplace> fires = Scan.Of<Fireplace>(V.Center, V.Radius);
            fires.RemoveAll(f => !f.m_nview || !f.m_nview.IsValid() || f.m_infiniteFuel);

            // once the settlement has a Smelter sign, only the smelters inside a Smelter building.
            Settlement here = Settlement.For(V.Center, V.Radius);
            smelters.RemoveAll(s => here.IsWarded(s)); // another player's ward
            fires.RemoveAll(f => Wards.Blocks(f.transform.position, here.Owner));
            if (here.HasRole(RoleSign.Role.Smelter))
                smelters.RemoveAll(s => { RoleSign b = here.BuildingAt(s.transform.position); return b == null || b.CurrentRole != RoleSign.Role.Smelter; });

            foreach (Smelter s in smelters)
                foreach (Smelter.ItemConversion conv in s.m_conversion)
                    if (conv.m_to) m_outputs.Add(conv.m_to.gameObject.name);

            CookOrders orders = null; // flour for bread and pies players ordered, worked out if a mill wants grain
            var why = new List<string>();
            if (smelters.Count == 0) why.Add(here.HasRole(RoleSign.Role.Smelter) ? "no smelter or kiln inside a Smelter building" : "no smelter or kiln here");

            foreach (Smelter s in smelters.OrderBy(x => Vector3.Distance(V.transform.position, x.transform.position)))
            {
                if (!Free(s)) continue;
                // a station that wants feeding gets its whole load in one visit: fuel topped up to full, and as
                // much ore of every kind it takes as fits. Only once it has run out of fuel or of ore.
                int fuelNeed = s.m_fuelItem != null && s.m_maxFuel > 0 ? Mathf.FloorToInt(s.m_maxFuel - s.GetFuel()) : 0;
                int oreRoom = s.m_maxOre - s.GetQueueSize();
                bool fuelLow = s.m_fuelItem != null && s.m_maxFuel > 0 && s.GetFuel() < 1f;
                bool oreLow = s.m_maxOre > 0 && s.GetQueueSize() == 0;
                if (!fuelLow && !oreLow) continue;
                var task = new Task { Station = s };
                if (fuelNeed > 0)
                {
                    string name = s.m_fuelItem.m_itemData.m_shared.m_name;
                    int have = Available(name);
                    if (have > 0) task.Loads.Add(new Load { Prefab = s.m_fuelItem.gameObject.name, SharedName = name, Amount = Mathf.Min(fuelNeed, have) });
                    else if (fuelLow) why.Add($"{NoneOf(name)} for the {L(s.m_name)} ({s.GetFuel():0} of {s.m_maxFuel} in it)");
                }
                if (oreRoom > 0)
                {
                    var inputs = new List<string>();
                    int room = oreRoom;
                    string enough = "", off = "";
                    var coming = new Dictionary<string, int>(); // what this load makes, towards the Stock tab's maximums
                    foreach (Smelter.ItemConversion conv in s.m_conversion)
                    {
                        if (room <= 0) break;
                        if (!conv.m_from || !Allowed(s, conv)) continue;
                        string name = conv.m_from.m_itemData.m_shared.m_name;
                        if (task.Carries(name)) continue;
                        string makes = conv.m_to ? conv.m_to.gameObject.name : "";
                        bool usual = !conv.m_to || StockControl.MayMake(here, makes);
                        if (conv.m_to && s.m_fuelItem == null && orders == null) orders = CookOrders.For(here, V);
                        int ordered = orders != null ? orders.Total(makes) : 0;
                        if (!usual && ordered <= 0) { off = L(conv.m_to.m_itemData.m_shared.m_name); continue; }
                        coming.TryGetValue(makes, out int onWay);
                        int more = usual ? StockControl.Room(here, makes) : orders.Short(makes); // no more than the dishes take
                        if (more <= onWay) { enough = conv.m_to ? L(conv.m_to.m_itemData.m_shared.m_name) : ""; continue; }
                        int have = Available(name);
                        if (conv.m_from.gameObject.name == HomeMenu.Rye && StockControl.Max(here, makes) < 0)
                        {
                            here.Stock().TryGetValue(makes, out int flour);
                            have = Mathf.Min(have, HomeMenu.ToMill(have, flour + onWay, ordered));
                            if (have <= 0) continue; // the rest is for porridge, beer or sowing
                        }
                        if (have > 0)
                        {
                            int take = Mathf.Min(Mathf.Min(room, have), more - onWay);
                            coming[makes] = onWay + take;
                            task.Loads.Add(new Load { Prefab = conv.m_from.gameObject.name, SharedName = name, Amount = take, IsOre = true });
                            room -= take;
                        }
                        else if (inputs.Count < 4) inputs.Add(L(name));
                    }
                    if (oreLow && room == oreRoom && inputs.Count == 0 && enough.Length > 0) why.Add($"there's enough {enough}");
                    if (oreLow && room == oreRoom && inputs.Count == 0 && enough.Length == 0 && off.Length > 0) why.Add($"{off} is off on the Stock tab");
                    if (oreLow && room == oreRoom && inputs.Count > 0) why.Add($"no {string.Join(" or ", inputs)} in the chests for the {L(s.m_name)}");
                }
                // Worth a trip only if it fills what ran out (fuel alone for a station out of ore isn't: with nothing to
                // smelt, the fuel would only wait there).
                bool fillsLow = false, bringsOre = false;
                foreach (Load l in task.Loads) { if (l.IsOre) bringsOre = true; if (l.IsOre ? oreLow : fuelLow) fillsLow = true; }
                if (fillsLow && !bringsOre && s.GetQueueSize() == 0) fillsLow = false;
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
                    if (Refuel.Dead(fuel) && need >= 1) // only a fire that has gone out
                    {
                        if (Available(name) > 0)
                        {
                            var task = new Task { Station = f };
                            task.Loads.Add(new Load { Prefab = f.m_fuelItem.gameObject.name, SharedName = name, Amount = Mathf.Min(need, Available(name)) });
                            return Begin(task);
                        }
                        why.Add($"{NoneOf(name)} for the {L(f.m_name)}");
                    }
                }
            }
            StokeWhy = why.Count > 0 ? why[0] + (why.Count > 1 ? $" (and {why.Count - 1} more)" : "") : "everything is fed";
            return null;
        }
    }
}
