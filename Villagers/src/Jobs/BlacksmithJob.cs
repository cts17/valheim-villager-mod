using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Phase 5: the Blacksmith works at the forge (in the Blacksmith building if there is one). In order:
    /// - keeps the smelters fuelled and empties them, like the Stoker (it is one, with more to do);
    /// - repairs the worn gear of the villagers who work in the settlement;
    /// - makes the orders on the Blacksmith sign (Shift+E on it: Item:amount, made until the settlement has that many) and stores them;
    /// - makes better armor, or a missing axe or pickaxe, for workers who need it, when the materials are in the chests,
    ///   and carries it to them (they put it on themselves).
    /// Everything is made with the game's own recipes at the game's own stations, at quality 1.
    /// </summary>
    internal class BlacksmithJob : StokerJob
    {
        public BlacksmithJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Blacksmith;

        private static readonly RoleSign.Role[] s_where = { RoleSign.Role.Blacksmith };
        private readonly HashSet<string> m_orders = new HashSet<string>();   // made for an order: store them
        private Villager m_deliverTo;
        private string m_deliverItem;
        private float m_deliverSince;
        private Villager m_visit;
        private float m_repairPlanAt;
        private static readonly Dictionary<ZDOID, float> s_lastGift = new Dictionary<ZDOID, float>();

        /// <summary>0.17.1: leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_lastGift.Clear();
        }


        private bool IsOrder(ItemDrop.ItemData it) => !it.m_equipped && m_orders.Contains(ItemUtil.PrefabName(it));

        public override void Tick(float dt)
        {
            if (HandleStore(dt, IsOrder, true)) return;
            if (m_deliverTo != null) { Deliver(dt); return; }
            if (Crafting) { CraftTick(dt, PlanSmith); return; }
            base.Tick(dt);
        }

        protected override void NothingToStoke(float dt)
        {
            if (Repairs(dt)) return;
            if (CraftTick(dt, PlanSmith)) return;
            Idle(Settlement.For(V.Center, V.Radius).PiecesWith<CraftingStation>().Count == 0
                ? "needs a forge or workbench here" : "no orders and nobody needs gear", dt);
        }

        protected override bool Busy => base.Busy || Crafting || m_deliverTo != null || m_visit != null;
        protected override string BusyWith => m_deliverTo != null ? "carrying gear to " + m_deliverTo.VName : base.BusyWith;

        protected override void Abandon()
        {
            base.Abandon();
            DropCraft(60f);
            if (m_visit != null) Ignore(m_visit, 120f);
            m_visit = null;
            m_deliverTo = null; // the item stays in the pack; it goes into a chest with the next store
        }

        // ---------- repairs ----------

        private bool Repairs(float dt)
        {
            if (!VillagerConfig.BlacksmithRepairs.Value) return false;
            if (m_visit == null)
            {
                if (Time.time < m_repairPlanAt) return false;
                m_repairPlanAt = Time.time + 15f;
                List<CraftingStation> stations = RepairUtil.StationsIn(V.Center, V.Radius);
                if (stations.Count == 0) return false;
                m_visit = Villager.Instances.FirstOrDefault(o => o && o != V && o.IsValid && o.CurrentMode == Villager.Mode.Work
                    && Vector3.Distance(o.transform.position, V.Center) <= V.Radius && !IsIgnored(o)
                    && o.Pack.GetAllItems().Any(it => it.m_equipped && RepairUtil.CanRepair(it, stations)));
                if (m_visit == null) return false;
                Progress();
            }
            if (!m_visit || !m_visit.IsValid) { m_visit = null; return false; }
            V.SetStatus($"repairing {m_visit.VName}'s gear");
            Go g = GoTo(m_visit, m_visit.transform.position, 2.2f, dt);
            if (g == Go.GaveUp) { m_visit = null; return false; }
            if (g != Go.Arrived) return true;
            // The other villager's pack belongs to whoever runs that villager, so ask them to do it.
            m_visit.RequestRepair(V.Center, V.Radius);
            Ignore(m_visit, 60f);
            m_visit = null;
            Progress();
            return true;
        }

        // ---------- what to make ----------

        private CraftPlan PlanSmith()
        {
            if (!V.PackReady) return null;
            Settlement s = Settlement.For(V.Center, V.Radius);
            Dictionary<string, int> have = CraftUtil.Available(s, V.Pack);
            return PlanOrder(s, have) ?? PlanGear(s, have);
        }

        private CraftPlan PlanOrder(Settlement s, Dictionary<string, int> have)
        {
            Dictionary<string, int> stock = s.Stock();
            foreach (RoleSign sign in s.Signs.Where(x => x && x.CurrentRole == RoleSign.Role.Blacksmith && x.TargetsText.Length > 0))
            {
                foreach (var kv in sign.ListOrDefault())
                {
                    stock.TryGetValue(kv.Key, out int n);
                    if (n >= kv.Value) continue;
                    Recipe r = CraftUtil.RecipeFor(kv.Key);
                    if (r == null)
                    {
                        VLog.Once("order-" + kv.Key, $"Blacksmith order '{kv.Key}': the game has no recipe that makes it at a station");
                        continue;
                    }
                    if (!CraftUtil.Affordable(r, have)) continue;
                    CraftingStation st = CraftUtil.StationFor(s, r, V.transform.position, s_where);
                    if (st == null || !Free(st)) continue;
                    return new CraftPlan
                    {
                        Recipe = r, Station = st, Why = $"order: {n} of {kv.Value} {kv.Key}",
                        Done = it => m_orders.Add(ItemUtil.PrefabName(it))
                    };
                }
            }
            return null;
        }

        private static readonly ItemDrop.ItemData.ItemType[] s_armor =
        {
            ItemDrop.ItemData.ItemType.Helmet, ItemDrop.ItemData.ItemType.Chest,
            ItemDrop.ItemData.ItemType.Legs, ItemDrop.ItemData.ItemType.Shoulder
        };

        /// <summary>Better armor or a missing work tool for a worker this game runs (so it can hand the item over).</summary>
        private CraftPlan PlanGear(Settlement s, Dictionary<string, int> have)
        {
            if (!VillagerConfig.BlacksmithMakesGear.Value) return null;
            List<Recipe> recipes = ObjectDB.instance.m_recipes
                .Where(r => r && r.m_enabled && r.m_item && r.m_craftingStation && CraftUtil.Affordable(r, have)).ToList();
            if (recipes.Count == 0) return null;

            foreach (Villager o in Villager.Instances)
            {
                if (!o || !o.IsValid || o.CurrentMode != Villager.Mode.Work || !o.IsRunHere || !o.PackReady) continue;
                if (Vector3.Distance(o.transform.position, V.Center) > V.Radius) continue;
                ZDOID id = o.Zdo.m_uid;
                if (s_lastGift.TryGetValue(id, out float last) && Time.time - last < VillagerConfig.GearCooldownSeconds.Value) continue;

                CraftPlan p = PlanTool(s, o, recipes) ?? PlanArmor(s, o, recipes);
                if (p != null) return p;
            }
            return null;
        }

        private CraftPlan PlanTool(Settlement s, Villager o, List<Recipe> recipes)
        {
            return ToolFor(s, o, recipes, Villager.JobType.Woodcutter, Skills.SkillType.Axes, "axe")
                ?? ToolFor(s, o, recipes, Villager.JobType.Miner, Skills.SkillType.Pickaxes, "pickaxe");
        }

        private CraftPlan ToolFor(Settlement s, Villager o, List<Recipe> recipes, Villager.JobType job, Skills.SkillType skill, string what)
        {
            if (!o.JobList.Contains(job)) return null;
            if (o.Pack.GetAllItems().Any(it => it.m_shared.m_skillType == skill)) return null;
            Recipe r = recipes.Where(x => x.m_item.m_itemData.m_shared.m_skillType == skill)
                .OrderByDescending(x => x.m_item.m_itemData.m_shared.m_toolTier)
                .FirstOrDefault(x => CraftUtil.StationFor(s, x, V.transform.position, s_where) != null);
            return r != null ? Gift(s, o, r, $"{o.VName} has no {what}") : null;
        }

        private static float Armor(ItemDrop.ItemData it) => it.m_shared.m_armor + Mathf.Max(0, it.m_quality - 1) * it.m_shared.m_armorPerLevel;

        private CraftPlan PlanArmor(Settlement s, Villager o, List<Recipe> recipes)
        {
            foreach (ItemDrop.ItemData.ItemType slot in s_armor)
            {
                float current = o.Pack.GetAllItems().Where(it => it.m_shared.m_itemType == slot).Select(Armor).DefaultIfEmpty(0f).Max();
                Recipe r = recipes.Where(x => x.m_item.m_itemData.m_shared.m_itemType == slot
                                              && x.m_item.m_itemData.m_shared.m_armor > current + 0.5f)
                    .OrderByDescending(x => x.m_item.m_itemData.m_shared.m_armor)
                    .FirstOrDefault(x => CraftUtil.StationFor(s, x, V.transform.position, s_where) != null);
                if (r == null) continue;
                return Gift(s, o, r, $"better {slot} for {o.VName}");
            }
            return null;
        }

        private CraftPlan Gift(Settlement s, Villager o, Recipe r, string why)
        {
            CraftingStation st = CraftUtil.StationFor(s, r, V.transform.position, s_where);
            if (st == null || !Free(st)) return null;
            s_lastGift[o.Zdo.m_uid] = Time.time;
            return new CraftPlan
            {
                Recipe = r, Station = st, Why = why,
                Done = it => { m_deliverTo = o; m_deliverItem = ItemUtil.PrefabName(it); m_deliverSince = Time.time; }
            };
        }

        // ---------- handing it over ----------

        private void Deliver(float dt)
        {
            Villager o = m_deliverTo;
            ItemDrop.ItemData item = V.Pack.GetAllItems().FirstOrDefault(it => !it.m_equipped && ItemUtil.PrefabName(it) == m_deliverItem);
            if (item == null || !o || !o.IsValid || Time.time - m_deliverSince > 90f)
            {
                StoreInstead(item);
                return;
            }
            V.SetStatus($"taking {Localization.instance.Localize(item.m_shared.m_name)} to {o.VName}");
            Go g = GoTo(o, o.transform.position, 2.2f, dt);
            if (g == Go.GaveUp) { StoreInstead(item); return; }
            if (g != Go.Arrived) return;

            if (o.IsRunHere && o.PackReady && o.Pack.CanAddItem(item))
            {
                V.Pack.RemoveItem(item);
                o.Pack.AddItem(item);
                if (VLog.On) VLog.Job(V, "gift", $"gave {item.m_shared.m_name} to {o.VName}");
                o.SetStatus($"got new gear from {V.VName}");
                m_deliverTo = null;
                Progress();
                return;
            }
            StoreInstead(item);
        }

        private void StoreInstead(ItemDrop.ItemData item)
        {
            if (item != null) m_orders.Add(ItemUtil.PrefabName(item));
            m_deliverTo = null;
        }
    }
}
