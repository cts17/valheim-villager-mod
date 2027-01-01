using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Runs the cooking stations and ovens inside the settlement: takes cooked food off before it burns,
    /// puts raw food from the chests on free spots, keeps ovens fuelled, and stores what comes off.
    /// Between stations it makes meals at the cauldron (in the Tavern if there is one) with the game's recipes,
    /// keeping the Tavern sign's "meals to keep" list (or the config's) stocked, and stores them in the Tavern.
    /// Every kind of station: the cooking station, iron cooking station, stone oven and any other station that
    /// cooks (fuel, raw food, taking food off), and the cauldron and food preparation table for every food the owner knows,
    /// including the dough and uncooked pies the oven bakes.
    /// With the meals seen to, it brews beer in the Tavern.
    /// </summary>
    internal class CookJob : VillagerJob
    {
        public CookJob(Villager v) : base(v) { m_brew = new BrewerJob(v, RoleSign.Role.Tavern); }

        private readonly BrewerJob m_brew; // beer, in the Tavern, once the meals are seen to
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
        private readonly HashSet<string> m_outputs = new HashSet<string>();

        private bool IsOutput(ItemDrop.ItemData it) => m_outputs.Contains(ItemUtil.PrefabName(it)) && !QuickSlots.Keeps(V, it); // their own quick slots stay as they are

        /// <summary>How many of this dish the cook carries for the settlement. The stock counts only what's in the chests and on the fire.</summary>
        private int Carried(string prefab)
        {
            int n = 0;
            foreach (ItemDrop.ItemData it in V.Pack.GetAllItems())
                if (!it.m_equipped && ItemUtil.PrefabName(it) == prefab && !QuickSlots.Keeps(V, it)) n += it.m_stack;
            return n;
        }

        // ---------- food on the fire ----------

        private readonly Dictionary<CookingStation, float> m_on = new Dictionary<CookingStation, float>(); // what this cook put on, and until when they'd stay by it
        private float m_fireLookAt, m_lastOnesUntil, m_tidyUntil;
        private CookingStation m_done;  // food on here is done
        private bool m_seesOut;         // their shift is over, but not for what they put on

        /// <summary>This villager is the cook, with food of theirs on the fire.</summary>
        protected override bool Sorts => FoodOn() == null; // no errands with food on the fire
        internal static bool HasFoodOn(Villager v) => v.AtTheFire != null && v.AtTheFire.FoodOn() != null;

        /// <summary>Another job is next: nothing more goes on, and they wait by what's there.</summary>
        internal void LastOnes() => m_lastOnesUntil = Time.time + 8f; // said again every 5 s

        /// <summary>A station with something this cook put on that would burn without them.</summary>
        private CookingStation FoodOn()
        {
            if (m_on.Count == 0) return null;
            CookingStation found = null;
            foreach (KeyValuePair<CookingStation, float> kv in m_on.ToList())
            {
                CookingStation s = kv.Key;
                if (!s || !s.m_nview || !s.m_nview.IsValid() || Time.time > kv.Value) { m_on.Remove(s); continue; }
                bool justPut = kv.Value - Time.time > FireRules.StaysFor(LongestCook(s)) - 2f; // the station's owner may not have it yet
                if (!justPut && FreeSlots(s) >= s.m_slots.Length) { m_on.Remove(s); continue; }
                if (!s.m_canOvercookItems || IsIgnored(s)) continue;
                bool lit = (!s.m_requireFire || s.IsFireLit()) && (!s.m_useFuel || s.m_nview.GetZDO().GetFloat(ZDOVars.s_fuel, 0f) > 0f);
                if (lit || s.HaveDoneItem()) found = s;
            }
            return found;
        }

        private static float LongestCook(CookingStation s)
        {
            float most = 0f;
            foreach (CookingStation.ItemConversion c in s.m_conversion) most = Mathf.Max(most, c.m_cookTime);
            return most;
        }

        /// <summary>The stations this cook may use: with a Tavern sign, only those inside the Tavern.</summary>
        private List<CookingStation> Stations(Settlement here, bool cached = false)
        {
            List<CookingStation> stations = Scan.Of<CookingStation>(V.Center, V.Radius, cached); // the settlement's shared work list
            stations.RemoveAll(s => !s || !s.m_nview || !s.m_nview.IsValid() || here.IsWarded(s) || !InCookArea(here, s)); // another player's ward
            return stations;
        }

        /// <summary>For the brain: something is done and has to come off, or their shift is over with food still on.</summary>
        internal bool FireWants()
        {
            if (Time.time < m_fireLookAt) return m_done || m_seesOut;
            m_fireLookAt = Time.time + 1f;
            bool onDuty = V.Phase == Routine.Phase.Work && (V.OnDuty(Villager.JobType.Cook) || V.HelpNow == (int)Villager.JobType.Cook);
            m_seesOut = !onDuty && (FoodOn() != null || Time.time < m_tidyUntil);
            m_done = null;
            if (!V.PackReady || (!onDuty && !m_seesOut)) return false;
            float near = float.MaxValue;
            foreach (CookingStation s in Stations(Here, true))
            {
                if (!s.HaveDoneItem() || !Free(s)) continue;
                float d = (s.transform.position - V.transform.position).sqrMagnitude;
                if (d < near) { near = d; m_done = s; }
            }
            return m_done || m_seesOut;
        }

        /// <summary>To what's done, and off with it. With nothing done yet: waits by the fire.</summary>
        internal void FireTick(float dt)
        {
            WakeUp();
            if (m_done)
            {
                V.m_social.Release(); // a talk can wait
                Claims.Claim(V, m_done);
                V.SetStatus("taking food off the fire");
                Go g = GoTo(m_done, m_done.transform.position, 2f, dt);
                if (g == Go.Moving) return;
                if (g == Go.Arrived)
                {
                    V.HandMove();
                    TakeOff(m_done);
                    Progress();
                    m_pickScan = Time.time + 1f; // it lies beside the station by then
                    m_tidyUntil = Time.time + 8f;
                }
                if (m_task != null && m_task.Station) Claims.Claim(V, m_task.Station); // what they were at before
                else Claims.Release(V);
                m_done = null;
                m_fireLookAt = Time.time + 1f; // the station's owner takes it off
                return;
            }
            if (HandlePickup(dt, n => m_outputs.Contains(n))) return;
            CookingStation on = FoodOn();
            V.SetStatus("watching the food cook");
            if (on == null) { V.StopMoving(); return; }
            if (GoTo(on, on.transform.position, 2.5f, dt) == Go.Arrived) V.m_ai.LookAt(on.transform.position);
        }

        /// <summary>One message takes off one finished item; the station's owner drops it next to the station.</summary>
        private void TakeOff(CookingStation st)
        {
            NoteOutputs(st);
            for (int i = 0; i < st.m_slots.Length; i++)
                st.m_nview.InvokeRPC("RPC_RemoveDoneItem", V.transform.position, 1); // the game now also takes how many
        }

        private void NoteOutputs(CookingStation s)
        {
            foreach (CookingStation.ItemConversion conv in s.m_conversion)
                if (conv.m_to) m_outputs.Add(conv.m_to.gameObject.name);
            if (s.m_overCookedItem) m_outputs.Add(s.m_overCookedItem.gameObject.name);
        }

        public override void Tick(float dt)
        {
            if (Time.time < m_lastOnesUntil)
            {
                if (m_task != null) { m_task = null; Claims.Release(V); }
                if (Crafting) DropCraft(10f);
                FireTick(dt);
                return;
            }
            if (HandleStore(dt, IsOutput, false)) return;
            if (HandlePickup(dt, n => m_outputs.Contains(n))) return;
            if (!Crafting && m_task == null && LayFeast(dt)) return;
            if (!Crafting && m_task == null && SetTables(dt)) return;
            if (Crafting && CraftTick(dt, PlanMeal)) return;

            if (m_task == null || !m_task.Station)
            {
                m_task = null;
                if (Time.time >= m_planAt)
                {
                    m_planAt = Time.time + Perf.Wait(2f);
                    m_task = Plan();
                    if (m_task != null) { Claims.Claim(V, m_task.Station); Progress(); }
                }
            }
            if (m_task == null)
            {
                if (StoreWhenIdle(dt, IsOutput)) return;
                if (CraftTick(dt, PlanMeal)) return;
                if (FoodOn() == null && m_brew.Help(dt)) return;
                Idle(!m_hadStation ? (m_tavernOnly ? "needs a cooking station in the Tavern" : "needs a cooking station here")
                    : m_why.Length > 0 ? m_why + (m_mealWhy.Length > 0 ? "; " + m_mealWhy : "") : "waiting for food to cook", dt);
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
            if (!FetchFromChests(dt, m_task.SharedName, m_task.Amount)) m_task = null;
        }

        private void Work(float dt)
        {
            CookingStation st = m_task.Station;
            V.SetStatus("cooking");
            Go g = GoTo(st, st.transform.position, 2f, dt);
            if (g == Go.GaveUp) { m_task = null; return; }
            if (g != Go.Arrived) return;

            V.HandMove();
            switch (m_task.Kind)
            {
                case Kind.TakeOff:
                    TakeOff(st);
                    break;
                case Kind.AddRaw:
                {
                    // the slots free now: someone may have filled some on the way, and the station ignores what it has no slot for
                    int n = Mathf.Min(Mathf.Min(m_task.Amount, V.Pack.CountItems(m_task.SharedName)), FreeSlots(st));
                    for (int i = 0; i < n; i++)
                    {
                        st.m_nview.InvokeRPC("RPC_AddItem", m_task.Prefab, false); // the game now also takes "cheated"
                        V.Pack.RemoveItem(m_task.SharedName, 1);
                    }
                    if (n > 0)
                    {
                        st.m_nview.InvokeRPC(CookPut.Rpc);
                        m_on[st] = Time.time + FireRules.StaysFor(LongestCook(st));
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

        // ---------- setting the dining tables ----------
        private Container m_table;
        private string m_tableFood;
        private float m_tableCheckAt;

        private static bool TableFood(ItemDrop.ItemData it) => !it.m_equipped && ItemUtil.IsFood(it) && !Feasts.IsFeast(it);

        private Func<ItemDrop.ItemData, bool> m_menu; // meals from the menu only: what may go on the tables (null: any food)

        private bool Settable(ItemDrop.ItemData it) => TableFood(it) && (m_menu == null || m_menu(it));

        /// <summary>The daily drink goes on the tables too.</summary>
        private static bool TableDrink(ItemDrop.ItemData it) => !it.m_equipped && Needs.IsDrink(it);

        /// <summary>Food or drink this table has room for: a quarter of its places are for drinks.</summary>
        private bool Suits(Container table, ItemDrop.ItemData it) =>
            TableDrink(it) ? DiningTable.RoomFor(table, true) : Settable(it) && DiningTable.RoomFor(table, false);

        private static bool HasRoom(Container table) => DiningTable.RoomFor(table, false) || DiningTable.RoomFor(table, true);

        /// <summary>Food on the table that isn't on the menu, while meals are from the menu only and there's room to take it along.</summary>
        private bool ToClear(Container table) =>
            m_menu != null && V.Pack.GetEmptySlots() > 0 && table.GetInventory().GetAllItems().Any(OffMenu);

        private bool OffMenu(ItemDrop.ItemData it) => TableFood(it) && m_menu != null && !m_menu(it);

        // ---------- feasts ----------
        private Container m_feastTable;
        private float m_feastCheckAt;

        private SettlementBanner Stone => SettlementBanner.FindCovering(V.Center);

        /// <summary>A feast is due and none is laid: the cook's craft plans make one first.</summary>
        private bool FeastWanted()
        {
            if (!Feasts.On) return false;
            SettlementBanner b = Stone;
            return b != null && Feasts.Due(b) && Feasts.Laid(Here) == null && Feasts.TavernTable(Here, V.transform.position) != null;
        }

        /// <summary>Carrying a feast while one is due: to the Tavern's table with it. Or one waiting in a chest: fetch it. True while busy.</summary>
        private bool LayFeast(float dt)
        {
            if (!Feasts.On) return false;
            ItemDrop.ItemData item = V.Pack.GetAllItems().FirstOrDefault(Feasts.IsFeast);
            if (m_feastTable == null)
            {
                if (Time.time < m_feastCheckAt) return false;
                m_feastCheckAt = Time.time + Perf.Wait(15f);
                if (!FeastWanted()) return false;
                if (item == null)
                {
                    // a feast already made, waiting in a chest
                    foreach (Container c in Here.Chests())
                        foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                            if (Feasts.IsFeast(it) && !Pickup.Reserved(it)) { m_feastFetch = it.m_shared.m_name; break; }
                    if (m_feastFetch == null) return false;
                }
                m_feastTable = Feasts.TavernTable(Here, V.transform.position);
                if (m_feastTable == null) return false;
            }
            if (item == null)
            {
                if (m_feastFetch == null || !FetchFromChests(dt, m_feastFetch, 1)) { m_feastTable = null; m_feastFetch = null; return false; }
                return true;
            }
            m_feastFetch = null;
            V.SetStatus("laying a feast in the Tavern");
            Go g = GoTo(m_feastTable, m_feastTable.transform.position, 2f, dt);
            if (g == Go.GaveUp) { Ignore(m_feastTable, 120f); m_feastTable = null; return false; }
            if (g != Go.Arrived) return true;
            V.StopMoving();
            V.HandMove();
            Feasts.Lay(V, item, m_feastTable);
            Progress();
            m_feastTable = null;
            return true;
        }

        private string m_feastFetch;

        /// <summary>The best feast the owner knows and the settlement can pay for, made at a station the cook may use.</summary>
        private CraftPlan PlanFeast(Settlement s, Dictionary<string, int> have)
        {
            Recipe best = null;
            CraftingStation bestSt = null;
            float bestFood = -1f;
            foreach (string prefab in Feasts.Items)
            {
                Recipe r = CraftUtil.RecipeFor(prefab);
                if (r == null || !KnownRecipes.Knows(V.OwnerId, r) || !CraftUtil.Affordable(r, have) || !StockControl.MayMake(s, prefab) || StockControl.AtMax(s, prefab)) continue;
                CraftingStation st = CraftUtil.StationFor(s, r, V.transform.position, RoleSign.Role.Tavern);
                if (st == null || !Free(st)) continue;
                float food = r.m_item.m_itemData.m_shared.m_food;
                if (food > bestFood) { best = r; bestSt = st; bestFood = food; }
            }
            if (best == null) return null;
            return new CraftPlan { Recipe = best, Station = bestSt, Why = "a feast for the Tavern", Done = it => { m_feastCheckAt = 0f; } };
        }

        /// <summary>
        /// A dining table in the settlement with a free place gets food or drink: what the cook carries, else what there's most
        /// of in the settlement's chests (a kind the table doesn't have yet first), up to 20 at a time. True while busy.
        /// </summary>
        private bool SetTables(float dt)
        {
            if (m_table == null)
            {
                if (Time.time < m_tableCheckAt) return false;
                m_tableCheckAt = Time.time + Perf.Wait(10f);
                m_menu = TableMeals.MenuIfOn(Here, V.Center, V.Radius);
                Container best = null;
                float bestD = float.MaxValue;
                foreach (Container t in DiningTable.In(Here, V.Center, V.Radius))
                {
                    if ((!HasRoom(t) && !ToClear(t)) || IsIgnored(t) || (!ToClear(t) && !V.HasItems(it => Suits(t, it) && !QuickSlots.Keeps(V, it)) && FoodToSet(t) == null)) continue;
                    float d = (t.transform.position - V.transform.position).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = t; }
                }
                if (best == null) return false;
                m_table = best;
                m_tableFood = null;
            }
            bool clear = ChestUtil.IsUsableChest(m_table) && ToClear(m_table);
            if (!ChestUtil.IsUsableChest(m_table) || (!clear && !HasRoom(m_table))) { m_table = null; return false; }

            if (!clear && !V.HasItems(it => Suits(m_table, it) && !QuickSlots.Keeps(V, it)))
            {
                if (m_tableFood == null) m_tableFood = FoodToSet(m_table);
                if (m_tableFood == null || !FetchFromChests(dt, m_tableFood, m_tableDrink ? 10 : 20)) { m_table = null; m_tableFood = null; return false; }
                return true;
            }

            V.SetStatus("setting the dining table");
            Go g = GoTo(m_table, m_table.transform.position, 2f, dt);
            if (g == Go.GaveUp) { Ignore(m_table, 120f); m_table = null; return false; }
            if (g != Go.Arrived) return true;
            V.StopMoving();
            V.HandMove();
            if (clear)
            {
                foreach (ItemDrop.ItemData it in m_table.GetInventory().GetAllItems()) if (OffMenu(it)) m_outputs.Add(ItemUtil.PrefabName(it)); // back into the chests
                ChestUtil.Take(m_table, V.Pack, OffMenu, int.MaxValue);
            }
            foreach (ItemDrop.ItemData it in V.Pack.GetAllItems().ToList()) // a stack at a time: there may be room for one and not the next
            {
                if (!Suits(m_table, it) || QuickSlots.Keeps(V, it)) continue;
                if (TableDrink(it)) m_outputs.Add(ItemUtil.PrefabName(it)); // what doesn't fit goes back into the chests
                ChestUtil.Deposit(m_table, V.Pack, x => x == it);
            }
            Progress();
            m_table = null;
            m_tableFood = null;
            m_tableCheckAt = Time.time + 2f; // more places free: the next kind soon
            return true;
        }

        private bool m_tableDrink; // what's being fetched for the table is a drink

        /// <summary>The food or drink there's most of in the settlement's chests that this table has room for, a kind not on it yet first.
        /// Without a Tavern menu that's home dishes and beers before others, but two places are left for other foods: guards eat those.</summary>
        private string FoodToSet(Container table)
        {
            var count = new Dictionary<string, int>();
            HashSet<string> drinks = new HashSet<string>(), ours = new HashSet<string>();
            MealsToKeep(Here, out bool menu);
            bool food = DiningTable.RoomFor(table, false), drink = DiningTable.RoomFor(table, true);
            foreach (Container c in Here.Chests())
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                {
                    bool isDrink = TableDrink(it);
                    if (!(isDrink ? drink : food && Settable(it)) || Pickup.Reserved(it) || !StockControl.MayUse(Here, it)) continue;
                    if (isDrink) drinks.Add(it.m_shared.m_name);
                    if (HomeMenu.IsOurs(ItemUtil.PrefabName(it))) ours.Add(it.m_shared.m_name);
                    count[it.m_shared.m_name] = (count.TryGetValue(it.m_shared.m_name, out int n) ? n : 0) + it.m_stack;
                }
            var onTable = new HashSet<string>();
            int dishes = 0, beers = 0;
            foreach (ItemDrop.ItemData it in table.GetInventory().GetAllItems())
            {
                if (!onTable.Add(it.m_shared.m_name)) continue;
                if (HomeFoods.IsDish(it)) dishes++;
                else if (HomeMenu.IsBeer(ItemUtil.PrefabName(it))) beers++;
            }
            int slots = table.GetInventory().GetWidth() * table.GetInventory().GetHeight(), forDrinks = TableSetting.DrinkSlots(slots);
            string best = null;
            int bestScore = 0;
            foreach (KeyValuePair<string, int> kv in count)
            {
                bool isDrink = drinks.Contains(kv.Key);
                int score = EatRules.TableScore(menu, ours.Contains(kv.Key), onTable.Contains(kv.Key), isDrink ? beers : dishes, isDrink ? forDrinks : slots - forDrinks - 2, kv.Value);
                if (score > bestScore) { bestScore = score; best = kv.Key; }
            }
            m_tableDrink = best != null && drinks.Contains(best);
            return best;
        }

        private bool m_hadStation;
        private bool m_tavernOnly;
        private string m_why = "", m_mealWhy = ""; // why the last plans found nothing

        protected override bool Busy => m_task != null || Crafting;
        protected override string BusyWith => m_task != null && m_task.Station ? m_task.Station.name : "a cooking station";
        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.Tavern, RoleSign.Role.Storehouse };

        public override void Leave()
        {
            m_brew.Leave();
            base.Leave();
        }

        protected override void Abandon()
        {
            if (m_task != null && m_task.Station) Ignore(m_task.Station, 120f);
            m_task = null;
            DropCraft(60f);
            base.Abandon();
        }

        // ---------- cauldron meals ----------

        private static readonly Dictionary<string, int> s_noMeals = new Dictionary<string, int>();
        private static readonly List<VillagerRequest> s_noneAsked = new List<VillagerRequest>();

        /// <summary>
        /// The approved requests for food nothing in the chests or the pack fills, while the default crafts are off and there's
        /// no menu: the cook makes one of what's asked for. Also how many still wait for a player's approval.
        /// </summary>
        private List<VillagerRequest> Unfilled(Settlement s, bool menu, out int unapproved)
        {
            unapproved = 0;
            if (menu || StockControl.Defaults(s)) return s_noneAsked;
            List<VillagerRequest> asked = Requests.Ranked(V.Center, V.Radius, RequestKind.Food);
            if (asked.Count == 0) return asked;
            asked = asked.Where(q => !V.Pack.GetAllItems().Any(it => m_outputs.Contains(ItemUtil.PrefabName(it)) && q.Matches(it))
                && ChestUtil.FindChestWith(V.Center, V.Radius, q.Matches, V.Center) == null).ToList();
            List<VillagerRequest> may = asked.Where(q => Requests.MayMakeFor(s, q)).ToList();
            unapproved = asked.Count - may.Count;
            return may;
        }

        private static bool AsksFor(List<VillagerRequest> asked, ItemDrop food)
        {
            if (asked.Count == 0 || !food) return false;
            ItemDrop.ItemData it = food.m_itemData.Clone();
            it.m_dropPrefab = food.gameObject; // an item's own prefab doesn't name itself
            return asked.Any(q => q.Matches(it));
        }

        /// <summary>
        /// Menu is true when a Tavern menu is set: then the cook prepares what's on it, with anything given an amount on the
        /// Stock tab. Without one it's the config's home dishes while the default crafts are on, else nothing.
        /// </summary>
        private static Dictionary<string, int> MealsToKeep(Settlement s, out bool menu)
        {
            RoleSign tavern = KeepLists.TavernMenu(s);
            menu = tavern != null;
            return tavern != null ? tavern.ListOrDefault() : StockControl.Defaults(s) ? VillagerConfig.DefaultMeals : s_noMeals;
        }

        private const string AskedFor = "asked for";

        /// <summary>The recipe for a food at a station, or for raw skewers, which are cut by hand.</summary>
        private static Recipe RecipeOf(string prefab) => CraftUtil.RecipeFor(prefab) ?? HomeFoods.HandRecipe(prefab);

        private class Want { public string Prefab; public int Target; public int Now; public bool Prep; public string For; }

        /// <summary>
        /// What to make at the cook's crafting stations (the cauldron and the food preparation table), most needed first:
        /// 1. the meals to keep (the Tavern sign's list, else the config's DefaultMeals while the default crafts are on);
        /// 2. What the ovens and other cooking stations here turn into food (bread dough, uncooked pies, skewers cut by
        ///    hand...), kept to the cooked food's amount on that list or the Stock tab; these stay in the pack and go
        ///    into the oven;
        /// 3. Any other food given an amount on the Stock tab, or one of what a player approved for a villager;
        /// 4. Whatever else goes into those (CookOrders): dough for another dish, for one.
        /// Nothing else is ever made.
        /// </summary>
        private CraftPlan PlanMeal()
        {
            if (!V.PackReady) return null;
            // a feast first when one is due (none carried or waiting in a chest)
            if (FeastWanted() && !V.Pack.GetAllItems().Any(Feasts.IsFeast) && !Here.Chests().Any(c => c.GetInventory().GetAllItems().Any(Feasts.IsFeast)))
            {
                CraftPlan feast = PlanFeast(Here, AllInReach());
                if (feast != null) return feast;
            }
            if (!VillagerConfig.CookUsesCauldron.Value) return null;
            Settlement s = Here;
            Dictionary<string, int> keep = MealsToKeep(s, out bool menu);
            m_mealWhy = "";
            Dictionary<string, int> stock = s.Stock();
            Dictionary<string, int> have = AllInReach();
            int Stock(string prefab) { stock.TryGetValue(prefab, out int x); return x + Carried(prefab); } // with what's still in the pack, or a batch is made again before it's stored
            string L(string n) => Loc.Of(n);
            var wants = new List<Want>();
            var seen = new HashSet<string>();
            List<VillagerRequest> asked = Unfilled(s, menu, out _);

            foreach (var kv in keep)
            {
                if (!seen.Add(kv.Key)) continue;
                int max = StockControl.Max(s, kv.Key);
                // your own amount on the Stock tab replaces the config's; a menu's amount still counts below it
                wants.Add(new Want { Prefab = kv.Key, Target = !menu && max >= 0 ? max : StockRules.Goal(kv.Value, max), Now = Stock(kv.Key), For = "kept" });
            }

            {
                foreach (CookingStation cs in s.PiecesWith<CookingStation>())
                {
                    if (!cs || !InCookArea(s, cs)) continue;
                    foreach (CookingStation.ItemConversion conv in cs.m_conversion)
                    {
                        if (!conv.m_from || !conv.m_to) continue;
                        string from = conv.m_from.gameObject.name, to = conv.m_to.gameObject.name;
                        if (seen.Contains(from)) continue;
                        Recipe r = RecipeOf(from);
                        if (r == null) continue; // raw meat and fish come from hunters and fishers
                        int max = StockControl.Max(s, to);
                        bool onList = keep.TryGetValue(to, out int k);
                        int target;
                        if (max == 0) target = 0;
                        else if (onList) target = !menu && max > 0 ? max : StockRules.Goal(k, max);
                        else if (max > 0) target = max;
                        else target = AsksFor(asked, conv.m_to) ? 1 : 0;
                        int ownMax = StockControl.Max(s, from);
                        if (target <= 0 && ownMax > 0) // the dough or raw pie itself, given an amount on the Stock tab: for the chests
                        {
                            seen.Add(from);
                            wants.Add(new Want { Prefab = from, Target = ownMax, Now = Stock(from), For = "stock" });
                            continue;
                        }
                        if (StockControl.AtMax(s, from)) target = 0;
                        if (target <= 0) { if (max == 0) seen.Add(from); continue; }
                        int now = Stock(to) + Stock(from);
                        seen.Add(from);
                        wants.Add(new Want { Prefab = from, Target = target, Now = now, Prep = true, For = $"for the {L(cs.m_name)}" });
                    }
                }
            }

            {
                foreach (string station in VillagerConfig.CookStationSet)
                    foreach (Recipe r in CraftUtil.RecipesAtStation(station))
                    {
                        string prefab = CraftUtil.Prefab(r.m_item);
                        if (seen.Contains(prefab) || prefab.StartsWith("Feast")) continue;
                        ItemDrop.ItemData.SharedData sh = r.m_item.m_itemData.m_shared;
                        if (sh.m_food <= 0f && sh.m_foodStamina <= 0f && sh.m_foodEitr <= 0f) continue; // mead bases and the like
                        seen.Add(prefab);
                        int max = StockControl.Max(s, prefab); // set on the Stock tab: made up to that instead
                        int target = max >= 0 ? max : AsksFor(asked, r.m_item) ? Stock(prefab) + 1 : 0;
                        if (target <= 0) continue;
                        wants.Add(new Want { Prefab = prefab, Target = target, Now = Stock(prefab), For = max > 0 ? "stock" : AskedFor });
                    }
            }

            // what goes into all that, and more of what's wanted anyway when another dish takes some
            CookOrders orders = CookOrders.For(s, V);
            foreach (string prefab in orders.Items)
            {
                int missing = orders.Short(prefab);
                if (missing <= 0 || CookOrders.RecipeOf(prefab) == null) continue;
                Want w = wants.Find(x => string.Equals(x.Prefab, prefab, StringComparison.OrdinalIgnoreCase));
                if (w == null) wants.Add(new Want { Prefab = prefab, Target = orders.Total(prefab), Now = orders.Total(prefab) - missing, Prep = true, For = "for another dish" });
                else if (missing > w.Target - w.Now) w.Target = w.Now + missing;
            }

            // The one furthest below its amount goes first. When any food will do for whoever asked, that's a home dish.
            foreach (Want w in wants.Where(x => x.Now < x.Target).OrderBy(x => (float)x.Now / Mathf.Max(1, x.Target)).ThenBy(x => HomeMenu.IsDish(x.Prefab) || x.Prep && HomeMenu.IsOurs(x.Prefab) ? 0 : 1))
            {
                Recipe r = RecipeOf(w.Prefab);
                if (r == null) continue;
                // only what the owner has learned; an ordered dish is the go-ahead for what goes into it
                if (!(menu && w.For == "kept") && !orders.Has(w.Prefab) && !KnownRecipes.Knows(V.OwnerId, r))
                {
                    if (m_mealWhy.Length == 0 && w.For != AskedFor && !StockControl.Defaults(s)) m_mealWhy = $"the recipe for {CraftUtil.Name(r)} isn't known yet";
                    continue;
                }
                if (!CraftUtil.Affordable(r, have))
                {
                    if (m_mealWhy.Length == 0 && w.For != AskedFor) m_mealWhy = $"{CraftUtil.Name(r)} ({w.Now} of {w.Target}) is short of {CraftUtil.ShortText(r, have, s: s)}";
                    continue;
                }
                bool byHand = !r.m_craftingStation;
                CraftingStation st = byHand ? null : CraftUtil.StationFor(s, r, V.transform.position, RoleSign.Role.Tavern);
                if (!byHand && (st == null || !Free(st)))
                {
                    if (m_mealWhy.Length == 0) m_mealWhy = st == null ? $"{CraftUtil.Name(r)} needs {CraftUtil.StationText(r)}" : $"{CraftUtil.Name(r)}: the station is in use";
                    continue;
                }
                bool prep = w.Prep;
                return new CraftPlan
                {
                    Recipe = r, Station = st, ByHand = byHand, Why = $"{w.Now} of {w.Target} {w.Prefab} ({w.For})",
                    // Oven and station inputs stay in the pack for the station; finished food goes to the Tavern.
                    Done = it => { if (!prep) m_outputs.Add(ItemUtil.PrefabName(it)); }
                };
            }
            return null;
        }

        /// <summary>Out of work, they give the cauldron a stir.</summary>
        protected override IEnumerable<CraftingStation> ShopStations()
        {
            Settlement here = Here;
            return here.PiecesWith<CraftingStation>().Where(s => s && s.m_name.Contains("cauldron") && CraftUtil.HasFire(s) && InCookArea(here, s));
        }

        /// <summary>With a Tavern sign, the cook only uses stations inside the Tavern.</summary>
        private static bool InCookArea(Settlement s, Component c)
        {
            if (!s.HasRole(RoleSign.Role.Tavern)) return true;
            RoleSign b = s.BuildingAt(c.transform.position);
            return b != null && b.CurrentRole == RoleSign.Role.Tavern;
        }

        private Task Plan()
        {
            Settlement here = Settlement.For(V.Center, V.Radius);
            List<CookingStation> stations = Stations(here);
            m_tavernOnly = here.HasRole(RoleSign.Role.Tavern);
            m_hadStation = stations.Count > 0;
            stations.RemoveAll(s => !Free(s)); // skipped for now, or another cook has it

            foreach (CookingStation s in stations) NoteOutputs(s);

            List<Container> chests = ChestUtil.ChestsAround(V.Center, V.Radius);
            int Available(string sharedName) => InReach(sharedName);

            var ordered = stations.OrderBy(x => Vector3.Distance(V.transform.position, x.transform.position)).ToList();

            var why = new List<string>();
            var limited = new List<string>();
            var reserved = new List<string>();
            bool cooking = false;
            string L(string n) => Loc.Of(n);
            Dictionary<string, int> keepNow = MealsToKeep(here, out bool menu);
            bool anyOff = false;
            List<VillagerRequest> asked = Unfilled(here, menu, out int unapproved);
            if (asked.Count > 0 && stations.Any(s => FreeSlots(s) < s.m_slots.Length)) asked = s_noneAsked; // something's cooking: see if that will do
            CookOrders orders = CookOrders.For(here, V);
            // on the menu, given an amount on the Stock tab, one of the config's while the default crafts are on, asked for,
            // or missing for a dish that is (cooked meat for a stew)
            bool Wanted(CookingStation.ItemConversion conv)
            {
                if (!conv.m_to) return false;
                string made = conv.m_to.gameObject.name;
                int max = StockControl.Max(here, made);
                return max != 0 && (max > 0 || keepNow.ContainsKey(made) || orders.Short(made) > 0 || AsksFor(asked, conv.m_to));
            }

            // Taking finished food off comes first, so nothing burns.
            foreach (CookingStation s in ordered)
                if (s.HaveDoneItem()) return new Task { Station = s, Kind = Kind.TakeOff };

            foreach (CookingStation s in ordered)
            {
                // nothing to cook here and nothing in it: no fuel for it either
                if (!s.m_conversion.Any(Wanted) && FreeSlots(s) >= s.m_slots.Length) { anyOff = true; continue; }
                if (s.m_useFuel && s.m_fuelItem != null)
                {
                    float fuel = s.m_nview.GetZDO().GetFloat(ZDOVars.s_fuel, 0f);
                    int need = Mathf.FloorToInt(s.m_maxFuel - fuel);
                    string fuelName = s.m_fuelItem.m_itemData.m_shared.m_name;
                    if (Refuel.Dead(fuel) && need >= 1 && Available(fuelName) > 0) // only once it's out
                        return new Task { Station = s, Kind = Kind.AddFuel, SharedName = fuelName, Amount = Mathf.Min(need, Available(fuelName)) };
                    if (fuel <= 0f) { why.Add($"{NoneOf(fuelName)} for the {L(s.m_name)}"); continue; } // an oven with no fuel can't take food
                }
                if (s.m_requireFire && !s.IsFireLit()) { why.Add($"no lit fire under the {L(s.m_name)}"); continue; }

                int free = FreeSlots(s);
                if (free <= 0) { cooking = true; continue; }
                var raws = new List<string>();
                foreach (CookingStation.ItemConversion conv in s.m_conversion)
                {
                    if (!conv.m_from) continue;
                    if (!Wanted(conv)) { anyOff = true; continue; }
                    string raw = conv.m_from.m_itemData.m_shared.m_name;
                    // enough of the cooked food kept, or only the reserve of raw left (bread dough, raw pies and the
                    // like have no reserve: they're made to be baked)
                    string made = conv.m_to.gameObject.name;
                    int cooked = Stocked(made) + Carried(made), max = StockControl.Max(here, made);
                    // your own amount on the Stock tab replaces the config's; a menu's amount still counts below it
                    bool listed = keepNow.TryGetValue(made, out int limit) && (menu || max < 0);
                    int inAll = orders.Total(made);
                    bool forDish = inAll > (listed ? limit : 0); // another dish takes some too
                    if (forDish) { listed = true; limit = inAll; }
                    bool justOne = !listed && max < 0; // a villager asked for it
                    if (StockRules.Full(cooked, max) || listed && cooked >= limit) { limited.Add(L(conv.m_to.m_itemData.m_shared.m_name)); continue; }
                    int inPack = V.Pack.CountItems(raw);
                    int reserve = RecipeOf(conv.m_from.gameObject.name) != null ? 0 : VillagerConfig.CookRawReserve.Value;
                    int spare = inPack + Mathf.Max(0, Available(raw) - inPack - StockRules.ExtraReserve(reserve, StockControl.MinOf(here, raw)));
                    if (spare > 0)
                        return new Task { Station = s, Kind = Kind.AddRaw, Prefab = conv.m_from.gameObject.name, SharedName = raw, Amount = Mathf.Min(Mathf.Min(free, spare), justOne ? 1 : forDish ? limit - cooked : StockRules.Room(cooked, max)) };
                    if (Available(raw) > 0) { reserved.Add(L(raw)); continue; }
                    if (raws.Count < 3) raws.Add(L(raw));
                }
                if (raws.Count > 0) why.Add($"nothing raw for the {L(s.m_name)} in the chests ({string.Join(", ", raws)}{(s.m_conversion.Count > 3 ? "..." : "")})");
            }
            if (limited.Count > 0) why.Insert(0, $"the chests hold enough {string.Join(", ", limited.Distinct().Take(3))} (cooked food limit)");
            if (reserved.Count > 0) why.Insert(0, $"only the reserve of {VillagerConfig.CookRawReserve.Value} raw {string.Join(", ", reserved.Distinct().Take(3))} is left");
            if (why.Count == 0 && anyOff && !menu && StockControl.NothingOn(here)) why.Add(unapproved > 0 ? Requests.WaitingText(unapproved) : "nothing to cook has been asked for (set a Tavern menu, or see the Stock tab)");
            m_why = cooking ? "food is cooking" : why.Count > 0 ? why[0] + (why.Count > 1 ? $" (and {why.Count - 1} more)" : "") : "";
            return null;
        }

        private static int FreeSlots(CookingStation s)
        {
            // GetFreeSlot only gives the first one, so count empty slots from the saved slot names.
            ZDO zdo = s.m_nview.GetZDO();
            int free = 0;
            for (int i = 0; i < s.m_slots.Length; i++)
                if (string.IsNullOrEmpty(zdo.GetString(ZKeys.Numbered("slot", i), ""))) free++;
            return free;
        }
    }
}
