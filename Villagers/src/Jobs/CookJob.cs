using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Runs the cooking stations and ovens inside the settlement: takes cooked food off before it burns,
    /// puts raw food from the chests on free spots, keeps ovens fuelled, and stores what comes off.
    /// Phase 5: between stations it makes meals at the cauldron (in the Tavern if there is one) with the game's recipes,
    /// keeping the Tavern sign's "meals to keep" list (or the config's) stocked, and stores them in the Tavern.
    /// </summary>
    internal class CookJob : VillagerJob
    {
        public CookJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Cook;

        private enum Kind { TakeOff, AddRaw, AddFuel }

        private class Task
        {
            public CookingStation Station;
            public Kind Kind;
            public string Prefab;     // raw item prefab, for RPC_AddItem
            public string SharedName; // raw item or fuel $name, to match inventory items
            public int Amount;
        }

        private Task m_task;
        private float m_planAt;
        private Container m_fetchChest;
        private readonly HashSet<string> m_outputs = new HashSet<string>();

        private bool IsOutput(ItemDrop.ItemData it) => m_outputs.Contains(ItemUtil.PrefabName(it));

        public override void Tick(float dt)
        {
            if (HandleStore(dt, IsOutput, false)) return;
            if (HandlePickup(dt, n => m_outputs.Contains(n))) return;
            if (OnRequest && HandleRequests(dt, RequestKind.Food, 3)) return; // 0.29.0: carrying a meal to someone who asked
            if (Crafting && CraftTick(dt, PlanMeal)) return;

            if (m_task == null || !m_task.Station)
            {
                m_task = null;
                if (Time.time >= m_planAt)
                {
                    m_planAt = Time.time + 2f;
                    m_task = Plan();
                    if (m_task != null) { Claims.Claim(V, m_task.Station); Progress(); }
                }
            }
            if (m_task == null)
            {
                if (HandleRequests(dt, RequestKind.Food, 3)) return; // 0.29.0
                if (HandleStore(dt, IsOutput, true)) return;
                if (CraftTick(dt, PlanMeal)) return;
                Idle(m_hadStation ? "waiting for food to cook"
                    : m_tavernOnly ? "needs a cooking station in the Tavern" : "needs a cooking station here", dt);
                return;
            }

            if (m_task.Kind != Kind.TakeOff && V.Pack.CountItems(m_task.SharedName) <= 0)
            {
                Fetch(dt);
                return;
            }
            Work(dt);
        }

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

        private void Work(float dt)
        {
            CookingStation st = m_task.Station;
            V.SetStatus("cooking");
            Go g = GoTo(st, st.transform.position, 2f, dt);
            if (g == Go.GaveUp) { m_task = null; return; }
            if (g != Go.Arrived) return;

            switch (m_task.Kind)
            {
                case Kind.TakeOff:
                    // One RPC takes off one finished item; the station's owner drops it next to the station.
                    for (int i = 0; i < st.m_slots.Length; i++)
                        st.m_nview.InvokeRPC("RPC_RemoveDoneItem", V.transform.position);
                    break;
                case Kind.AddRaw:
                {
                    int n = Mathf.Min(m_task.Amount, V.Pack.CountItems(m_task.SharedName));
                    for (int i = 0; i < n; i++)
                    {
                        st.m_nview.InvokeRPC("RPC_AddItem", m_task.Prefab);
                        V.Pack.RemoveItem(m_task.SharedName, 1);
                    }
                    break;
                }
                case Kind.AddFuel:
                {
                    int n = Mathf.Min(m_task.Amount, V.Pack.CountItems(m_task.SharedName));
                    for (int i = 0; i < n; i++)
                    {
                        st.m_nview.InvokeRPC("RPC_AddFuel");
                        V.Pack.RemoveItem(m_task.SharedName, 1);
                    }
                    break;
                }
            }
            m_task = null;
            Progress();
            Claims.Release(V);
            m_planAt = Time.time + 1f; // let the station's owner apply the change before planning again
        }

        private bool m_hadStation;
        private bool m_tavernOnly;

        protected override bool Busy => m_task != null || Crafting || OnRequest;
        protected override string BusyWith => m_task != null && m_task.Station ? m_task.Station.name : "a cooking station";
        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.Tavern, RoleSign.Role.Storehouse };

        protected override void Abandon()
        {
            if (m_task != null && m_task.Station) Ignore(m_task.Station, 120f);
            m_task = null;
            m_fetchChest = null;
            DropCraft(60f);
            base.Abandon();
        }

        // ---------- cauldron meals (phase 5) ----------

        /// <summary>The meals to keep: the Tavern sign's list, else the config's.</summary>
        private static Dictionary<string, int> MealsToKeep(Settlement s)
        {
            RoleSign tavern = s.Signs.FirstOrDefault(x => x && x.CurrentRole == RoleSign.Role.Tavern && x.TargetsText.Length > 0);
            return tavern != null ? tavern.ListOrDefault() : VillagerConfig.DefaultMeals;
        }

        private CraftPlan PlanMeal()
        {
            if (!VillagerConfig.CookUsesCauldron.Value || !V.PackReady) return null;
            Settlement s = Settlement.For(V.Center, V.Radius);
            Dictionary<string, int> keep = MealsToKeep(s);
            if (keep.Count == 0) return null;
            Dictionary<string, int> stock = s.Stock();
            Dictionary<string, int> have = CraftUtil.Available(s, V.Pack);

            // The meal furthest below what to keep goes first.
            foreach (var kv in keep.OrderBy(x => { stock.TryGetValue(x.Key, out int have0); return (float)have0 / Mathf.Max(1, x.Value); }))
            {
                stock.TryGetValue(kv.Key, out int n);
                if (n >= kv.Value) continue;
                Recipe r = CraftUtil.RecipeFor(kv.Key);
                if (r == null || !CraftUtil.Affordable(r, have)) continue;
                CraftingStation st = CraftUtil.StationFor(s, r, V.transform.position, RoleSign.Role.Tavern);
                if (st == null || !Free(st)) continue;
                return new CraftPlan
                {
                    Recipe = r, Station = st, Why = $"{n} of {kv.Value} {kv.Key} kept",
                    Done = it => m_outputs.Add(ItemUtil.PrefabName(it))
                };
            }
            return null;
        }

        private Task Plan()
        {
            var stations = new List<CookingStation>();
            foreach (Collider col in Scan.Around(V.Center, V.Radius))
            {
                CookingStation s = col.GetComponentInParent<CookingStation>();
                if (s && !stations.Contains(s) && s.m_nview && s.m_nview.IsValid()) stations.Add(s);
            }
            // Phase 3: once the settlement has a Tavern sign, cooks only use stations inside the Tavern.
            Settlement here = Settlement.For(V.Center, V.Radius);
            m_tavernOnly = here.HasRole(RoleSign.Role.Tavern);
            if (m_tavernOnly)
                stations.RemoveAll(s => { RoleSign b = here.BuildingAt(s.transform.position); return b == null || b.CurrentRole != RoleSign.Role.Tavern; });
            m_hadStation = stations.Count > 0;
            stations.RemoveAll(s => !Free(s)); // skipped for now, or another cook has it

            foreach (CookingStation s in stations)
            {
                foreach (CookingStation.ItemConversion conv in s.m_conversion)
                    if (conv.m_to) m_outputs.Add(conv.m_to.gameObject.name);
                if (s.m_overCookedItem) m_outputs.Add(s.m_overCookedItem.gameObject.name);
            }

            List<Container> chests = ChestUtil.ChestsAround(V.Center, V.Radius);
            int Available(string sharedName) =>
                V.Pack.CountItems(sharedName) + chests.Sum(c => c.GetInventory().CountItems(sharedName));

            var ordered = stations.OrderBy(x => Vector3.Distance(V.transform.position, x.transform.position)).ToList();

            // Taking finished food off comes first, so nothing burns.
            foreach (CookingStation s in ordered)
                if (s.HaveDoneItem()) return new Task { Station = s, Kind = Kind.TakeOff };

            foreach (CookingStation s in ordered)
            {
                if (s.m_useFuel && s.m_fuelItem != null)
                {
                    float fuel = s.m_nview.GetZDO().GetFloat(ZDOVars.s_fuel, 0f);
                    int need = Mathf.FloorToInt(s.m_maxFuel - fuel);
                    string fuelName = s.m_fuelItem.m_itemData.m_shared.m_name;
                    if (fuel < s.m_maxFuel * 0.5f && need >= 1 && Available(fuelName) > 0)
                        return new Task { Station = s, Kind = Kind.AddFuel, SharedName = fuelName, Amount = need };
                    if (fuel <= 0f) continue; // an oven with no fuel can't take food
                }
                if (s.m_requireFire && !s.IsFireLit()) continue;

                int free = FreeSlots(s);
                if (free <= 0) continue;
                foreach (CookingStation.ItemConversion conv in s.m_conversion)
                {
                    if (!conv.m_from) continue;
                    string raw = conv.m_from.m_itemData.m_shared.m_name;
                    if (Available(raw) > 0)
                        return new Task { Station = s, Kind = Kind.AddRaw, Prefab = conv.m_from.gameObject.name, SharedName = raw, Amount = free };
                }
            }
            return null;
        }

        private static int FreeSlots(CookingStation s)
        {
            // GetFreeSlot only gives the first one, so count empty slots from the saved slot names.
            ZDO zdo = s.m_nview.GetZDO();
            int free = 0;
            for (int i = 0; i < s.m_slots.Length; i++)
                if (string.IsNullOrEmpty(zdo.GetString("slot" + i, ""))) free++;
            return free;
        }
    }
}
