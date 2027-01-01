using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Blacksmith works at the forge (in the Blacksmith building if there is one). In order:
    /// - keeps the smelters fuelled and empties them, like the Stoker (it is one, with more to do);
    /// - mends the gear of the villagers who work in the settlement once it is fully broken: it calls them to its station
    ///   (SmithyCall) and mends it when they're beside it;
    /// - makes the orders on the Blacksmith sign (Shift+E on it: Item:amount, made until the settlement has that many) and stores them;
    /// - makes better armor, or a missing axe or pickaxe, for workers who need it, when the materials are in the chests,
    ///   and carries it to them (they put it on themselves);
    /// - Upgrades the gear workers already have to the next quality, with the game's own upgrade recipe, at a station
    ///   of the level the upgrade needs, with materials from the chests; it works at the station, then calls the worker
    ///   over (SmithyCall) and fits the upgrade when they're beside it (the item never leaves their pack), which also mends it.
    /// New gear is made at quality 1. Only recipes the villager's owner has learned (OnlyKnownRecipes).
    /// </summary>
    internal class BlacksmithJob : StokerJob
    {
        public BlacksmithJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Blacksmith;

        // ---------- the Blacksmith and the Tanner split the work by station ----------

        /// <summary>A recipe made at a workbench (leather, troll and fur armor, capes, bows, clubs, wooden shields...).</summary>
        internal static bool AtBench(Recipe r) => r != null && r.m_craftingStation && r.m_craftingStation.m_name == "$piece_workbench";

        /// <summary>The other crafter: the Tanner for the Blacksmith, and the other way round.</summary>
        protected virtual Villager.JobType Partner => Villager.JobType.Tanner;

        private float m_partnerAt = -1f;
        private bool m_partnerHere;

        /// <summary>Whether another villager of this settlement works the other crafter's job (checked every 5 s).
        /// Without one, this crafter fills in at the other's stations, so a village with one crafter still gets everything.</summary>
        protected bool PartnerHere
        {
            get
            {
                if (Time.time < m_partnerAt) return m_partnerHere;
                m_partnerAt = Time.time + 5f;
                Villager.JobType other = Partner;
                m_partnerHere = Villager.Instances.Any(o => o && o != V && o.IsValid && o.CurrentMode == Villager.Mode.Work
                    && Vector3.Distance(o.Center, V.Center) < 1f && o.JobList.Contains(other));
                return m_partnerHere;
            }
        }

        /// <summary>Whether this crafter makes, upgrades and recycles what this recipe makes: the Blacksmith everything not
        /// made at a workbench, the Tanner what is; either of them everything when the settlement has no one in the other job.</summary>
        protected virtual bool Mine(Recipe r) => r == null || !AtBench(r) || !PartnerHere;

        private static readonly RoleSign.Role[] s_smithWhere = { RoleSign.Role.Blacksmith, RoleSign.Role.Tannery }; // the Tannery's benches when it fills in
        private static readonly RoleSign.Role[] s_tannerWhere = { RoleSign.Role.Tannery, RoleSign.Role.Blacksmith };
        /// <summary>The buildings whose stations this crafter uses: the Tanner's Tannery first.</summary>
        private RoleSign.Role[] s_where => Type == Villager.JobType.Tanner ? s_tannerWhere : s_smithWhere;

        protected override IEnumerable<CraftingStation> ShopStations()
        {
            RoleSign.Role[] where = s_where;
            bool built = where.Any(r => Here.HasRole(r));
            string kind = Type == Villager.JobType.Tanner ? "workbench" : "forge"; // the black forge too
            return Here.PiecesWith<CraftingStation>().Where(s =>
            {
                if (!s || !s.m_name.Contains(kind)) return false;
                RoleSign b = built ? Here.BuildingAt(s.transform.position) : null;
                return !built || (b != null && where.Contains(b.CurrentRole));
            });
        }

        private readonly HashSet<string> m_orders = new HashSet<string>();   // made for an order: store them
        private Villager m_deliverTo;
        private string m_deliverItem;
        private float m_deliverSince;
        private Villager m_visit;            // a worker with broken gear, called to the station
        private CraftingStation m_visitAt;
        private float m_visitSince;
        private float m_repairPlanAt;
        private const float CallSeconds = 180f; // how long a called worker is waited for
        private static readonly Dictionary<ZDOID, float> s_lastGift = new Dictionary<ZDOID, float>();
        // an upgrade worked at the station, waiting to be fitted at the villager
        private Villager m_fitTo;
        private string m_fitItem;
        private int m_fitQuality;
        private Recipe m_fitRecipe;
        private float m_fitSince;
        private CraftingStation m_fitAt;
        private float m_fitAsked = -1f; // when the game that runs them was asked to fit it, or -1
        private int m_fitHad;           // how many of the item at the old quality they had then
        private const float AnswerSeconds = 10f;
        private readonly HashSet<string> m_leftover = new HashSet<string>(); // materials of an upgrade that didn't happen: store them
        // gear made for a villager, on its way to the pickup chest
        private Container m_pickupChest;

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_lastGift.Clear();
        }


        private bool IsOrder(ItemDrop.ItemData it) =>
            // not what's on its way to someone
            !it.m_equipped && !Pickup.Reserved(it) && !ServingRequest(it) && (
                m_orders.Contains(ItemUtil.PrefabName(it)) || (m_fitTo == null && !Crafting && m_leftover.Contains(it.m_shared.m_name)));

        // armory gear and recycled materials go to the Blacksmith's chests first.
        private static readonly RoleSign.Role[] s_smithStore = { RoleSign.Role.Blacksmith, RoleSign.Role.Tannery, RoleSign.Role.Storehouse };
        private static readonly RoleSign.Role[] s_tannerStore = { RoleSign.Role.Tannery, RoleSign.Role.Blacksmith, RoleSign.Role.Storehouse };
        private RoleSign.Role[] s_armoryStore => Type == Villager.JobType.Tanner ? s_tannerStore : s_smithStore;
        private bool m_armoryStoring;
        protected override RoleSign.Role[] StoreIn => m_armoryStoring ? s_armoryStore : base.StoreIn;

        private bool StoreOrders(float dt)
        {
            m_armoryStoring = true;
            try { return HandleStore(dt, IsOrder, true); }
            finally { m_armoryStoring = false; }
        }

        public override void Tick(float dt)
        {
            if (StoreOrders(dt)) return;
            if (m_recycleAt != null) { RecycleTick(dt); return; }
            // stored, or no chest has room yet: only what's really gone from the pack is crossed off
            if (m_leftover.Count > 0 && m_fitTo == null && !Crafting && V.PackReady)
                m_leftover.RemoveWhere(n => !V.Pack.GetAllItems().Any(it => !it.m_equipped && it.m_shared.m_name == n));
            if (m_fitTo != null) { Fit(dt); return; }
            if (m_pickupChest != null) { ToPickup(dt); return; }
            if (m_deliverTo != null) { Deliver(dt); return; }
            if (Crafting) { CraftTick(dt, PlanSmith); return; }
            base.Tick(dt);
        }

        protected override void NothingToStoke(float dt)
        {
            if (Repairs(dt)) return;
            // gear already in a chest is collected by whoever asked for it (RequestErrand).
            Pickup.FreeMarks(Settlement.For(V.Center, V.Radius)); // set aside for someone who's gone: anyone's again
            if (Recycle(dt)) return; // old pieces handed back
            if (CraftTick(dt, PlanSmith)) return;
            string away = CantServe();
            Idle((Settlement.For(V.Center, V.Radius).PiecesWith<CraftingStation>().Count == 0
                ? "needs a forge or workbench here" : away.Length > 0 ? away : SmithWhy.Length > 0 ? SmithWhy : "no orders and nobody needs gear")
                + (StokeWhy != "everything is fed" && !StokeWhy.StartsWith("no smelter") ? "; smelters: " + StokeWhy : ""), dt);
        }

        protected override bool Busy => base.Busy || m_recycleAt != null || Crafting || m_pickupChest != null || m_deliverTo != null || m_visit != null || m_fitTo != null || OnRequest;
        protected override string BusyWith => m_fitTo != null ? "upgrading " + m_fitTo.VName + "'s gear" : m_visit != null ? "mending " + m_visit.VName + "'s broken gear"
            : m_deliverTo != null ? "carrying gear to " + m_deliverTo.VName : base.BusyWith;

        protected override void Abandon()
        {
            base.Abandon();
            DropCraft(60f);
            if (m_visit != null) { SmithyCall.Done(m_visit); Ignore(m_visit, 120f); }
            m_visit = null;
            m_deliverTo = null; // the item stays in the pack; it goes into a chest with the next store
            if (m_pickupChest != null) UnmarkPack();
            m_pickupChest = null;
            if (m_fitTo != null) KeepLeftovers();
            DropRequest();
            m_recycleAt = null;
            m_recycleChest = null;
        }

        // ---------- recycling ----------

        private CraftingStation m_recycleAt;
        private Container m_recycleChest;
        private float m_recyclePlanAt, m_recycleSince;

        private bool IsMarked(ItemDrop.ItemData it) => !it.m_equipped && Armory.ToRecycle(it) && Mine(CraftUtil.RecipeFor(ItemUtil.PrefabName(it)));

        /// <summary>
        /// An old piece handed back (in the pack, or left marked in a chest): carried to the station that makes it and
        /// recycled there by Recycle_N_Reclaim's rules, or stored in the Blacksmith's chests when it can't be.
        /// </summary>
        private bool Recycle(float dt)
        {
            if (!V.PackReady) return false;
            ItemDrop.ItemData it = V.Pack.GetAllItems().FirstOrDefault(IsMarked);
            if (it == null)
            {
                if (m_recycleChest == null && Time.time < m_recyclePlanAt) return false;
                m_recyclePlanAt = Time.time + 30f;
                Trip t = ChestTrip(dt, ref m_recycleChest, IsMarked, "fetching an old piece to recycle",
                    c => ChestUtil.Take(c, V.Pack, IsMarked, 1), 60f);
                return t == Trip.Walking || t == Trip.Took;
            }
            Settlement s = Settlement.For(V.Center, V.Radius);
            List<Recycler.Yield> back = Recycler.YieldOf(it, V.OwnerId, out Recipe r, out string why);
            CraftingStation st = back != null ? CraftUtil.StationFor(s, r, V.transform.position, s_where) : null;
            if (back == null || st == null)
            {
                if (back != null) why = "needs " + CraftUtil.StationText(r);
                Armory.Unmark(it);
                m_orders.Add(ItemUtil.PrefabName(it)); // stored with the armory
                return true;
            }
            m_recycleAt = st;
            m_recycleSince = Time.time;
            Progress();
            return true;
        }

        private void RecycleTick(float dt)
        {
            ItemDrop.ItemData it = V.PackReady ? V.Pack.GetAllItems().FirstOrDefault(IsMarked) : null;
            if (it == null || !m_recycleAt || Time.time - m_recycleSince > 90f) { m_recycleAt = null; return; }
            V.SetStatus($"recycling {Loc.Of(it.m_shared.m_name)}");
            Go g = GoTo(m_recycleAt, m_recycleAt.transform.position, 2.5f, dt);
            if (g == Go.GaveUp) { Ignore(m_recycleAt, 60f); m_recycleAt = null; Armory.Unmark(it); m_orders.Add(ItemUtil.PrefabName(it)); return; }
            if (g != Go.Arrived || !Worked(m_recycleAt, 3f)) return;
            m_recycleAt = null;
            List<Recycler.Yield> back = Recycler.YieldOf(it, V.OwnerId, out _, out string why);
            if (back == null) { Armory.Unmark(it); m_orders.Add(ItemUtil.PrefabName(it)); return; }
            string name = Loc.Of(it.m_shared.m_name);
            V.Pack.RemoveItem(it);
            var got = new List<string>();
            foreach (Recycler.Yield y in back)
            {
                GameObject yp = ObjectDB.instance.GetItemPrefab(y.Prefab);
                string yn = yp ? yp.GetComponent<ItemDrop>().m_itemData.m_shared.m_name : null;
                int had = yn != null ? V.Pack.CountItems(yn) : 0;
                ItemUtil.AddOrDrop(V.Pack, y.Prefab, y.Amount, V.transform.position); // what doesn't fit lands at their feet
                if (yn != null)
                {
                    if (V.Pack.CountItems(yn) > had) NoteGoods(yn, had);
                    m_leftover.Add(yn); // stored with the next store
                }
                got.Add($"{y.Amount} {y.Name}");
            }
            V.SetStatus($"recycled {name}: {string.Join(", ", got)}");
            WorkLog.Add(V, "#recycled", 1);
            Leveling.Work(V, 0.5f);
            Progress();
        }

        // ---------- repairs ----------

        /// <summary>
        /// Who waits for a mend or an approved upgrade that can't be done now, since another player's game runs them
        /// (see Net.WorksWith; one run by a dedicated server is served). "" for nobody. Looked at every 10 s.
        /// </summary>
        private string CantServe()
        {
            if (Time.time < m_cantServeAt) return m_cantServe;
            m_cantServeAt = Time.time + 10f;
            m_cantServe = "";
            var who = new List<string>();
            foreach (Villager o in Villager.Instances)
            {
                if (!o || o == V || !o.IsValid || Net.WorksWith(o.Zdo) || o.CurrentMode != Villager.Mode.Work) continue;
                if (Vector3.Distance(o.Center, V.Center) > 1f || Vector3.Distance(o.transform.position, V.Center) > V.Radius) continue;
                Inventory pack = VillagerConfig.BlacksmithRepairs.Value ? o.PackObject?.Inventory : null;
                if (pack != null && pack.GetAllItems().Any(RepairUtil.IsBroken)) who.Add(o.VName);
            }
            if (VillagerConfig.BlacksmithUpgrades.Value)
                foreach (VillagerRequest q in Requests.Ranked(V.Center, V.Radius, RequestKind.Gear))
                    if (q.From && q.From != V && q.From.IsValid && !Net.WorksWith(q.From.Zdo) && !who.Contains(q.From.VName)
                        && ApprovalRules.IsUpgrade(q.What) && Requests.MayMakeFor(Here, q)) who.Add(q.From.VName);
            if (who.Count == 0) return "";
            string names = who.Count <= 3 ? string.Join(", ", who) : $"{who[0]}, {who[1]} and {who.Count - 2} more";
            return m_cantServe = $"can't mend or upgrade for {names} while another player's game runs them (until that player is further off)";
        }
        private string m_cantServe = "";
        private float m_cantServeAt;

        /// <summary>What a worker carries, to see what this crafter can do for them: null while a player has the pack open, or
        /// when another player's game runs them. Only to read: the game that runs them changes it.</summary>
        private static Inventory PackOf(Villager o)
        {
            if (o.IsRunHere) return o.PackReady ? o.Pack : null;
            VillagerPack pack = Net.WorksWith(o.Zdo) ? o.PackObject : null;
            return pack != null && !pack.IsOpen ? pack.Inventory : null;
        }

        /// <summary>Someone who'd come when called now: at work, not in bed or off for the evening.</summary>
        private static bool Comes(Villager o) => o.CurrentMode == Villager.Mode.Work && o.Phase == Routine.Phase.Work;

        private bool Repairs(float dt)
        {
            if (!VillagerConfig.BlacksmithRepairs.Value) return false;
            if (m_visit == null)
            {
                if (Time.time < m_repairPlanAt) return false;
                m_repairPlanAt = Time.time + 15f;
                List<CraftingStation> stations = RepairUtil.StationsIn(V.Center, V.Radius);
                if (stations.Count == 0) return false;
                Settlement s = Here;
                foreach (Villager o in Villager.Instances)
                {
                    if (!o || o == V || !o.IsValid || !Comes(o) || IsIgnored(o)) continue;
                    if (Vector3.Distance(o.transform.position, V.Center) > V.Radius) continue;
                    Inventory pack = PackOf(o);
                    if (pack == null) continue;
                    foreach (ItemDrop.ItemData it in pack.GetAllItems())
                    {
                        if (!RepairUtil.IsBroken(it)) continue; // only fully broken gear
                        // a station of this crafter's that mends it, in its own building first
                        CraftingStation st = null;
                        foreach (CraftingStation c in stations)
                        {
                            if (!c || !RepairUtil.CanRepair(it, new List<CraftingStation> { c })) continue;
                            RoleSign b = s.BuildingAt(c.transform.position);
                            if (b != null && b.CurrentRole == s_where[0]) { st = c; break; }
                            if (st == null) st = c;
                        }
                        if (st != null) { m_visit = o; m_visitAt = st; break; }
                    }
                    if (m_visit != null) break;
                }
                if (m_visit == null) return false;
                m_visitSince = Time.time;
                Progress();
            }
            if (!m_visit || !m_visit.IsValid || !m_visitAt || Time.time - m_visitSince > CallSeconds)
            {
                if (m_visit) { SmithyCall.Done(m_visit); Ignore(m_visit, 120f); }
                m_visit = null;
                return false;
            }
            // to the station, then call them over and wait
            Go g = GoTo(m_visitAt, m_visitAt.transform.position, 2.2f, dt);
            if (g == Go.GaveUp) { SmithyCall.Done(m_visit); Ignore(m_visit, 120f); m_visit = null; return false; }
            if (g != Go.Arrived) { V.SetStatus($"going to the {Loc.Of(m_visitAt.m_name)} to mend {m_visit.VName}'s gear"); return true; }
            SmithyCall.Ask(m_visit, V, "broken gear to be mended");
            Progress(); // waiting for them is work
            if (!SmithyCall.Here(m_visit, V))
            {
                V.SetStatus($"waiting at the {Loc.Of(m_visitAt.m_name)} for {m_visit.VName} (broken gear)");
                V.m_ai.LookAt(m_visit.transform.position + Vector3.up * 1.4f);
                return true;
            }
            V.SetStatus($"mending {m_visit.VName}'s gear");
            if (!Worked(m_visitAt, 3f)) return true;
            // The other villager's pack belongs to whoever runs that villager, so ask them to do it.
            m_visit.RequestRepairBroken(V.Center, V.Radius);
            m_visitAt.m_repairItemDoneEffects.Create(m_visitAt.transform.position, Quaternion.identity);
            SmithyCall.Done(m_visit);
            Ignore(m_visit, 60f);
            m_visit = null;
            return true;
        }

        public override void Leave()
        {
            if (m_visit) SmithyCall.Done(m_visit);
            if (m_fitTo) SmithyCall.Done(m_fitTo);
            m_visit = null;
            KeepLeftovers();
            base.Leave();
        }

        // ---------- what to make ----------

        /// <summary>
        /// What a plan reads, in one number: the chests' contents, this pack, and the gear requests. While it
        /// stays the same, a plan that found nothing (say, a Bronze Helmet short of Deer Hide) isn't worked out again.
        /// </summary>
        protected override long PlanStamp()
        {
            if (!V.PackReady) return 0L;
            Settlement s = Settlement.For(V.Center, V.Radius);
            if (s == null) return 0L;
            unchecked
            {
                List<VillagerRequest> asked = Requests.Ranked(V.Center, V.Radius, RequestKind.Gear);
                long approved = 0L; // whose, and for what: one filled while another is approved isn't the same
                foreach (VillagerRequest q in asked) if (Requests.IsApproved(q)) approved += (q.Key + q.What + (ApprovalRules.IsUpgrade(q.What) ? q.Why : "")).GetHashCode();
                return (CraftUtil.ChestStampOf(s) * 31 + V.Pack.NrOfItems()) * 31 + approved * 17L
                    + asked.Count * 7 + (PartnerHere ? 3 : 1) + StockControl.StampOf(s) * 13L;
            }
        }

        private CraftPlan PlanSmith()
        {
            if (!V.PackReady) return null;
            Settlement s = Settlement.For(V.Center, V.Radius);
            Dictionary<string, int> have = AllInReach();
            SmithWhy = "";
            // villagers' requests first, then the armory list; gear and upgrades nobody asked for are the default crafts.
            CraftPlan p = PlanRequested(s, have) ?? PlanOrder(s, have) ?? PlanStock(s, have);
            if (p != null) return p;
            if (StockControl.Defaults(s)) return PlanGear(s, have) ?? PlanUpgrade(s, have);
            if (SmithWhy.Length == 0) SmithWhy = m_unapproved > 0 ? Requests.WaitingText(m_unapproved) : "no orders or requests, with Auto-craft off";
            return null;
        }

        /// <summary>Why the first unmet order can't be made, e.g. "order Bronze: Copper 4/2, Tin 0/1".</summary>
        private string SmithWhy = "";
        private int m_unapproved; // gear requests nobody has approved

        /// <summary>Making this leaves at least ArmoryReserve of every material in the chests.</summary>
        private static bool KeepsReserve(Settlement s, Recipe r, Dictionary<string, int> have, out string shortOf)
        {
            shortOf = "";
            int keep = Mathf.Max(0, VillagerConfig.ArmoryReserve.Value);
            if (keep == 0) return true;
            bool oneOf = CraftUtil.OneOf(r); // any one ingredient with enough left over will do
            // 'have' is without what the Stock tab keeps back: only the part of the reserve that doesn't cover is asked for
            foreach (Piece.Requirement req in r.m_resources)
            {
                if (!CraftUtil.Paid(req)) continue;
                int need = req.GetAmount(1);
                have.TryGetValue(req.m_resItem.m_itemData.m_shared.m_name, out int x);
                if (need > 0 && x - need < StockRules.ExtraReserve(keep, StockControl.MinOf(s, req.m_resItem.m_itemData.m_shared.m_name)))
                {
                    if (shortOf.Length == 0) shortOf = Loc.Of(req.m_resItem.m_itemData.m_shared.m_name);
                    if (!oneOf) return false;
                }
                else if (oneOf && need > 0) { shortOf = ""; return true; }
            }
            return !oneOf;
        }

        private CraftPlan PlanOrder(Settlement s, Dictionary<string, int> have)
        {
            if (!Tree.Has(V, Armory.Choice)) return null;
            Dictionary<string, int> stock = KeepLists.ArmoryStock(s); // what the Blacksmith's chests keep
            foreach (RoleSign sign in s.Signs.Where(x => x && RoleSign.IsArmory(x.CurrentRole) && x.TargetsText.Length > 0))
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
                    if (!Mine(r) || StockControl.AtMax(s, kv.Key)) continue; // the other crafter's station, or enough of it
                    if (!CraftUtil.Affordable(r, have))
                    {
                        if (SmithWhy.Length == 0) SmithWhy = $"armory {CraftUtil.Name(r)} ({n} of {kv.Value} kept) is short of {CraftUtil.ShortText(r, have, s: s)}";
                        continue;
                    }
                    if (!KeepsReserve(s, r, have, out string low))
                    {
                        if (SmithWhy.Length == 0) SmithWhy = $"armory {CraftUtil.Name(r)} ({n} of {kv.Value} kept) waits: {low} is below the reserve of {VillagerConfig.ArmoryReserve.Value}";
                        continue;
                    }
                    CraftingStation st = CraftUtil.StationFor(s, r, V.transform.position, s_where);
                    if (st == null || !Free(st))
                    {
                        if (SmithWhy.Length == 0) SmithWhy = st == null ? $"order {CraftUtil.Name(r)} needs {CraftUtil.StationText(r)}" : $"order {CraftUtil.Name(r)}: the station is in use";
                        continue;
                    }
                    return new CraftPlan
                    {
                        Recipe = r, Station = st, Why = $"armory: {n} of {kv.Value} {CraftUtil.Name(r)}",
                        Done = it =>
                        {
                            m_orders.Add(ItemUtil.PrefabName(it));
                            NoteGoods(it.m_shared.m_name, V.Pack.CountItems(it.m_shared.m_name) - it.m_stack);
                        }
                    };
                }
            }
            return null;
        }

        /// <summary>
        /// Materials and ammo with a maximum on the Stock tab (bronze, nails, arrows): made up to it, the one furthest below
        /// first. There's no other list to ask for them on. Food and mead bases are the cook's and the brewer's.
        /// </summary>
        private CraftPlan PlanStock(Settlement s, Dictionary<string, int> have)
        {
            Recipe best = null;
            CraftingStation at = null;
            float least = 1f;
            int bestNow = 0, bestMax = 0;
            bool counted = false;
            foreach (KeyValuePair<string, StockRule> kv in StockControl.Rules(s))
            {
                if (kv.Value.Max <= 0) continue;
                Recipe r = CraftUtil.RecipeFor(kv.Key);
                if (r == null || VillagerConfig.CookStationSet.Contains(r.m_craftingStation.m_name) || !CraftUtil.Makes(r) || !Mine(r)
                    || !KnownRecipes.Knows(V.OwnerId, r)) continue;
                if (!counted) { s.StockChanged(); counted = true; } // the last one made counts already
                s.Stock().TryGetValue(kv.Key, out int now);
                if (StockRules.Full(now, kv.Value.Max)) continue;
                if (!CraftUtil.Affordable(r, have))
                {
                    if (SmithWhy.Length == 0) SmithWhy = $"{CraftUtil.Name(r)} ({now} of {kv.Value.Max} in stock) is short of {CraftUtil.ShortText(r, have, s: s)}";
                    continue;
                }
                CraftingStation st = CraftUtil.StationFor(s, r, V.transform.position, s_where);
                if (st == null || !Free(st))
                {
                    if (SmithWhy.Length == 0) SmithWhy = st == null ? $"{CraftUtil.Name(r)} needs {CraftUtil.StationText(r)}" : $"{CraftUtil.Name(r)}: the station is in use";
                    continue;
                }
                float share = now / (float)kv.Value.Max;
                if (best != null && share >= least) continue;
                best = r; at = st; least = share; bestNow = now; bestMax = kv.Value.Max;
            }
            if (best == null) return null;
            return new CraftPlan
            {
                Recipe = best, Station = at, Why = $"stock: {bestNow} of {bestMax} {CraftUtil.Name(best)}",
                Done = it =>
                {
                    m_orders.Add(ItemUtil.PrefabName(it));
                    NoteGoods(it.m_shared.m_name, V.Pack.CountItems(it.m_shared.m_name) - it.m_stack);
                }
            };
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
            List<Recipe> recipes = CraftUtil.Makeable.Where(r => CraftUtil.Affordable(r, have)).ToList();
            if (recipes.Count == 0) return null;

            foreach (Villager o in Villager.Instances)
            {
                if (!o || !o.IsValid || o.CurrentMode != Villager.Mode.Work || !o.IsRunHere || !o.PackReady) continue;
                if (Vector3.Distance(o.transform.position, V.Center) > V.Radius) continue;
                ZDOID id = o.Zdo.m_uid;
                if (s_lastGift.TryGetValue(id, out float last) && Time.time - last < VillagerConfig.GearCooldownSeconds.Value) continue;
                if (Pickup.Waiting(o)) continue;

                List<Recipe> known = recipes.Where(r => KnownRecipes.Knows(o.OwnerId, r)).ToList();
                if (known.Count == 0) continue;
                CraftPlan p = PlanTool(s, o, known) ?? PlanArmor(s, o, known);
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
            Recipe r = BestTool(s, recipes, skill);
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
                CraftPlan g = Gift(s, o, r, $"better {slot} for {o.VName}");
                if (g != null) return g; // else the next slot (this one may be the other crafter's)
            }
            return null;
        }

        private CraftPlan Gift(Settlement s, Villager o, Recipe r, string why)
        {
            if (!Mine(r)) return null; // the best piece is the other crafter's to make
            CraftingStation st = CraftUtil.StationFor(s, r, V.transform.position, s_where);
            if (st == null || !Free(st)) return null;
            s_lastGift[o.Zdo.m_uid] = Time.time;
            return new CraftPlan
            {
                Recipe = r, Station = st, Why = why, ForSomeone = true,
                Done = it =>
                {
                    m_deliverTo = o; m_deliverItem = ItemUtil.PrefabName(it); m_deliverSince = Time.time;
                    if (o != V) NoteGoods(it.m_shared.m_name, V.Pack.CountItems(it.m_shared.m_name) - it.m_stack); // stored if they never get to hand it over
                    // into the building's pickup chest, marked for them, when it has one; else carried to them.
                    Container pick = Pickup.ChestFor(s, st.transform.position);
                    if (pick != null && it != null)
                    {
                        Pickup.Mark(it, o);
                        m_pickupChest = pick;
                    }
                }
            };
        }

        // ---------- requests ----------

        /// <summary>
        /// Gear for a request, taken from a chest: left in the Blacksmith's pickup chest, marked for them, and they
        /// come and collect it. Carried to them only when the settlement has no pickup chest.
        /// </summary>
        protected override bool HandOver(VillagerRequest r)
        {
            if (r == null || r.Kind != RequestKind.Gear || !r.From) return false;
            ItemDrop.ItemData it = V.Pack.GetAllItems().FirstOrDefault(r.Matches);
            if (it == null) return false;
            Container pick = Pickup.ChestFor(Settlement.For(V.Center, V.Radius), V.transform.position);
            if (pick == null) return false;
            Pickup.Mark(it, r.From);
            m_deliverTo = r.From;
            m_deliverItem = ItemUtil.PrefabName(it);
            m_deliverSince = Time.time;
            m_pickupChest = pick;
            return true;
        }

        /// <summary>
        /// The villagers' gear requests, in the order they're served: a tool or a piece of armor is made (with the best
        /// recipe their owner knows and the chests can pay for) and carried to them; an upgrade is done as below.
        /// Requests skip the gift wait (GearCooldownSeconds), since the villager asked.
        /// While the default crafts are off, only what a player approved is made: one piece for each approval.
        /// </summary>
        private CraftPlan PlanRequested(Settlement s, Dictionary<string, int> have)
        {
            m_unapproved = 0;
            List<VillagerRequest> list = Requests.Ranked(V.Center, V.Radius, RequestKind.Gear);
            if (list.Count == 0) return null;
            List<Recipe> recipes = null;
            foreach (VillagerRequest q in list)
            {
                Villager o = q.From;
                if (!o || !o.IsValid || o == V || IsIgnored(o)) continue;
                if (Pickup.Waiting(o)) continue; // it's in the pickup chest for them already
                string onIt = Requests.WhoIsOnIt(q); // the Blacksmith or the Tanner has it in hand already
                if (onIt != null && onIt != V.VName) continue;
                bool approved = Requests.MayMakeFor(s, q);
                if (q.What.StartsWith("upgrade:"))
                {
                    if (!approved) { m_unapproved++; continue; }
                    Inventory pack = VillagerConfig.BlacksmithUpgrades.Value ? PackOf(o) : null;
                    if (pack == null) continue;
                    string prefab = q.What.Substring(8);
                    ItemDrop.ItemData it = pack.GetAllItems().Where(x => ItemUtil.PrefabName(x) == prefab && x.m_quality < x.m_shared.m_maxQuality)
                        .OrderByDescending(x => x.m_equipped).ThenBy(x => x.m_quality).FirstOrDefault();
                    // done already, and not asked about again yet: the approval was for that step
                    if (it != null && Requests.NeedsApproval(s, q) && q.Why != ApprovalRules.UpgradeWhy(it.m_quality)) continue;
                    CraftPlan up = it != null ? UpgradeFor(s, have, o, it) : null;
                    if (up != null) { Requests.OnIt(q, V.VName); return up; }
                    continue;
                }
                if (q.What.StartsWith(Armory.BetterPrefix)) continue; // served from the armory's stock, never made
                // one is in a chest already: they come and take it themselves.
                if (ChestUtil.FindChestWith(V.Center, V.Radius, q.Matches, V.transform.position) != null) continue;
                if (!approved) { m_unapproved++; continue; }
                if (!VillagerConfig.BlacksmithMakesGear.Value) continue;
                if (recipes == null)
                    recipes = CraftUtil.Makeable.Where(r => CraftUtil.Affordable(r, have)).ToList();
                List<Recipe> known = recipes.Where(r => KnownRecipes.Knows(o.OwnerId, r)).ToList();
                Recipe pick = null;
                Recipe chosen = GearChoice.Chosen(o, q.What); // the version you chose on the Requests tab
                if (chosen != null)
                {
                    if (!Mine(chosen)) continue; // the other crafter's
                    if (CraftUtil.Affordable(chosen, have) && CraftUtil.StationFor(s, chosen, V.transform.position, s_where) != null) pick = chosen;
                    else if (SmithWhy.Length == 0)
                        SmithWhy = $"{o.VName}'s {CraftUtil.Name(chosen)} waits for " +
                                   (CraftUtil.Affordable(chosen, have) ? CraftUtil.StationText(chosen) : CraftUtil.ShortText(chosen, have, s: s));
                    if (pick == null) continue; // wait for that one rather than make another
                }
                else if (q.What.StartsWith("ammo:")) // the best arrows (or bolts) their owner knows and the chests pay for
                {
                    string type = q.What.Substring(5);
                    pick = known.Where(x => Villager.IsAmmoFor(x.m_item.m_itemData, type) && Mine(x) && !StockControl.AtMax(s, CraftUtil.Prefab(x.m_item)))
                        .OrderByDescending(x => x.m_item.m_itemData.m_shared.m_damages.GetTotalDamage())
                        .FirstOrDefault(x => CraftUtil.StationFor(s, x, V.transform.position, s_where) != null);
                }
                else if (q.What == "tool:axe") pick = BestTool(s, known, Skills.SkillType.Axes);
                else if (q.What == "tool:pickaxe") pick = BestTool(s, known, Skills.SkillType.Pickaxes);
                else if (q.What.StartsWith("armor:") && System.Enum.TryParse(q.What.Substring(6), out ItemDrop.ItemData.ItemType slot))
                    pick = known.Where(x => x.m_item.m_itemData.m_shared.m_itemType == slot)
                        .OrderByDescending(x => x.m_item.m_itemData.m_shared.m_armor)
                        .FirstOrDefault(x => CraftUtil.StationFor(s, x, V.transform.position, s_where) != null);
                if (pick == null) continue;
                CraftPlan p = Gift(s, o, pick, $"{o.VName} asked for {q.Label}");
                if (p == null) continue;
                // the approval is used up with the piece; arrows and bolts keep theirs until they have enough
                if (Requests.NeedsApproval(s, q) && !q.What.StartsWith("ammo:"))
                {
                    System.Action<ItemDrop.ItemData> done = p.Done;
                    p.Done = it => { done(it); Requests.Approve(q, false); };
                }
                Requests.OnIt(q, V.VName);
                return p;
            }
            return null;
        }

        private Recipe BestTool(Settlement s, List<Recipe> recipes, Skills.SkillType skill) =>
            recipes.Where(x => x.m_item.m_itemData.m_shared.m_skillType == skill)
                .OrderByDescending(x => x.m_item.m_itemData.m_shared.m_toolTier)
                .FirstOrDefault(x => CraftUtil.StationFor(s, x, V.transform.position, s_where) != null);

        // ---------- upgrades ----------

        private static bool IsTool(ItemDrop.ItemData it) =>
            it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Tool
            || it.m_shared.m_skillType == Skills.SkillType.Axes || it.m_shared.m_skillType == Skills.SkillType.Pickaxes;

        /// <summary>
        /// The best upgrade to do now: for a worker this game or the server runs, on an item they wear or hold (or a work tool in their pack),
        /// below its top quality, whose recipe their owner knows, with a station of the needed level and the materials in the
        /// chests. Worn items first, then the lowest quality, then the cheapest.
        /// </summary>
        private CraftPlan PlanUpgrade(Settlement s, Dictionary<string, int> have)
        {
            if (!VillagerConfig.BlacksmithUpgrades.Value) return null;
            Villager bestFor = null;
            ItemDrop.ItemData best = null;
            Recipe bestRecipe = null;
            CraftingStation bestStation = null;
            float bestScore = float.MaxValue;

            foreach (Villager o in Villager.Instances)
            {
                if (!o || !o.IsValid) continue;
                if (o != V && (!Comes(o) || IsIgnored(o))) continue; // a worker comes to the station for it
                if (Vector3.Distance(o.transform.position, V.Center) > V.Radius) continue;
                ZDOID id = o.Zdo.m_uid;
                if (s_lastGift.TryGetValue(id, out float last) && Time.time - last < VillagerConfig.GearCooldownSeconds.Value) continue;

                Inventory pack = PackOf(o);
                if (pack == null) continue;
                foreach (ItemDrop.ItemData it in pack.GetAllItems())
                {
                    if (!it.m_equipped && !IsTool(it)) continue;
                    if (it.m_quality >= it.m_shared.m_maxQuality) continue;
                    int next = it.m_quality + 1;
                    Recipe r = CraftUtil.RecipeFor(ItemUtil.PrefabName(it));
                    if (r == null || !Mine(r) || !KnownRecipes.Knows(o.OwnerId, r) || !CraftUtil.Affordable(r, have, 1, next)) continue;
                    float cost = r.m_resources.Where(CraftUtil.Paid).Sum(q => q.GetAmount(next));
                    float score = (it.m_equipped ? 0f : 1000f) + it.m_quality * 100f + cost;
                    if (score >= bestScore) continue;
                    CraftingStation st = CraftUtil.StationForQuality(s, r, next, V.transform.position, s_where);
                    if (st == null || !Free(st)) continue;
                    bestScore = score; bestFor = o; best = it; bestRecipe = r; bestStation = st;
                }
            }
            return best == null ? null : UpgradePlan(bestFor, best, bestRecipe, bestStation);
        }

        /// <summary>The upgrade of one item (a request names it), when it can be done now.</summary>
        private CraftPlan UpgradeFor(Settlement s, Dictionary<string, int> have, Villager o, ItemDrop.ItemData it)
        {
            if (o != V && !Comes(o)) return null; // done once they're at work (they come to the station)
            int next = it.m_quality + 1;
            Recipe r = CraftUtil.RecipeFor(ItemUtil.PrefabName(it));
            if (r == null || !Mine(r) || !KnownRecipes.Knows(o.OwnerId, r) || !CraftUtil.Affordable(r, have, 1, next)) return null;
            CraftingStation st = CraftUtil.StationForQuality(s, r, next, V.transform.position, s_where);
            if (st == null || !Free(st)) return null;
            return UpgradePlan(o, it, r, st);
        }

        private CraftPlan UpgradePlan(Villager owner, ItemDrop.ItemData item, Recipe recipe, CraftingStation station)
        {
            string prefab = ItemUtil.PrefabName(item);
            int from = item.m_quality;
            string what = $"{owner.VName}'s {Loc.Of(item.m_shared.m_name)} to quality {from + 1}";
            s_lastGift[owner.Zdo.m_uid] = Time.time;
            return new CraftPlan
            {
                Recipe = recipe, Station = station, Quality = from + 1, Why = "upgrading " + what,
                Worked = () =>
                {
                    m_fitTo = owner; m_fitItem = prefab; m_fitQuality = from; m_fitRecipe = recipe; m_fitSince = Time.time; m_fitAt = station; m_fitAsked = -1f;
                    foreach (Piece.Requirement q in recipe.m_resources)
                        if (q != null && q.m_resItem) m_leftover.Add(q.m_resItem.m_itemData.m_shared.m_name);
                }
            };
        }

        /// <summary>At the station: calls the worker over and fits the upgrade worked there once they're beside it.
        /// The materials are used up then, not before. When another game runs the worker, that game fits it.</summary>
        private void Fit(float dt)
        {
            Villager o = m_fitTo;
            if (m_fitAsked >= 0f) { AwaitFit(o); return; }
            int next = m_fitQuality + 1;
            Inventory pack = o && o.IsValid ? PackOf(o) : null;
            ItemDrop.ItemData item = pack?.GetAllItems().FirstOrDefault(it => ItemUtil.PrefabName(it) == m_fitItem && it.m_quality == m_fitQuality);
            bool late = Time.time - m_fitSince > CallSeconds;
            if (item == null || m_fitRecipe == null || late || CraftUtil.Missing(m_fitRecipe, V.Pack, out _, next) != null)
            {
                if (late && o && o != V) Ignore(o, 600f); // they didn't come: others first for a while
                KeepLeftovers();
                return;
            }
            string name = Loc.Of(item.m_shared.m_name);
            if (o != V)
            {
                // stay by the station the upgrade was worked at, and call them over
                if (m_fitAt && Vector3.Distance(V.transform.position, m_fitAt.transform.position) > 3f)
                {
                    Go g = GoTo(m_fitAt, m_fitAt.transform.position, 2.2f, dt);
                    if (g == Go.GaveUp) { KeepLeftovers(); return; }
                    if (g != Go.Arrived) { V.SetStatus($"back to the {Loc.Of(m_fitAt.m_name)} with {o.VName}'s upgrade"); return; }
                }
                SmithyCall.Ask(o, V, "an upgraded " + name);
                Progress(); // waiting for them is work
                if (!SmithyCall.Here(o, V))
                {
                    V.StopMoving();
                    V.SetStatus($"waiting for {o.VName} to come for their upgraded {name}");
                    V.m_ai.LookAt(o.transform.position + Vector3.up * 1.4f);
                    return;
                }
                if (!o.IsRunHere)
                {
                    m_fitAsked = Time.time;
                    m_fitHad = AtOldQuality(pack);
                    SmithyCall.AskFit(o, m_fitItem, m_fitQuality, V.VName);
                    return;
                }
                SmithyCall.Done(o);
            }

            if (SmithyCall.Fit(o, m_fitItem, m_fitQuality, V.VName)) FitDone();
            else KeepLeftovers();
        }

        private int AtOldQuality(Inventory pack) =>
            pack.GetAllItems().Count(it => ItemUtil.PrefabName(it) == m_fitItem && it.m_quality == m_fitQuality);

        /// <summary>Asked the game that runs them to fit it: waits for its answer before the materials are used up. When none
        /// comes, their pack tells whether it was done.</summary>
        private void AwaitFit(Villager o)
        {
            bool there = o && o.IsValid;
            bool? done = there ? SmithyCall.Fitted(o, m_fitItem, m_fitQuality) : false;
            if (done == null)
            {
                V.StopMoving();
                if (Time.time - m_fitAsked < AnswerSeconds) return;
                Inventory pack = o.PackObject?.Inventory;
                done = pack != null && AtOldQuality(pack) < m_fitHad;
            }
            if (done.Value) { SmithyCall.Done(o); FitDone(); return; }
            if (there) Ignore(o, 60f);
            KeepLeftovers();
        }

        /// <summary>It's fitted: the materials are used up.</summary>
        private void FitDone()
        {
            CraftUtil.Consume(m_fitRecipe, V.Pack, m_fitQuality + 1);
            m_fitAsked = -1f;
            m_fitTo = null;
            m_fitRecipe = null;
            m_leftover.Clear();
            Progress();
        }

        /// <summary>The upgrade won't happen: the materials go back into a chest with the next store.</summary>
        private void KeepLeftovers()
        {
            if (m_fitTo) SmithyCall.Done(m_fitTo);
            m_fitAsked = -1f;
            m_fitTo = null;
            m_fitRecipe = null;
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
            V.SetStatus($"taking {Loc.Of(item.m_shared.m_name)} to {o.VName}");
            Go g = GoTo(o, o.transform.position, 2.2f, dt);
            if (g == Go.GaveUp) { StoreInstead(item); return; }
            if (g != Go.Arrived) return;

            if (!o.IsRunHere)
            {
                // another game runs them; it puts the item in their pack.
                V.Pack.RemoveItem(item);
                o.RequestGive(item);
                m_deliverTo = null;
                Progress();
                return;
            }
            if (o.PackReady && o.Pack.CanAddItem(item) && o.Pack.AddItem(item)) // only once it's really in
            {
                V.Pack.RemoveItem(item);
                o.SetStatus($"got new gear from {V.VName}");
                m_deliverTo = null;
                Progress();
                return;
            }
            StoreInstead(item);
        }

        /// <summary>Carries the gear to the pickup chest and leaves it there, marked for whoever it's for.</summary>
        private void ToPickup(float dt)
        {
            ItemDrop.ItemData item = V.Pack.GetAllItems().FirstOrDefault(it => !it.m_equipped && Pickup.Reserved(it));
            if (item == null) { m_pickupChest = null; m_deliverTo = null; return; }
            string who = item.m_customData.TryGetValue(Pickup.K_ForName, out string n) ? n : "a villager";
            string what = Loc.Of(item.m_shared.m_name);
            if (!ChestUtil.IsUsableChest(m_pickupChest) || Time.time - m_deliverSince > 90f) { GiveByHand(item); return; }
            V.SetStatus($"leaving {what} for {who} in the pickup chest");
            Go g = GoTo(m_pickupChest, m_pickupChest.transform.position, 2f, dt);
            if (g == Go.GaveUp) { GiveByHand(item); return; }
            if (g != Go.Arrived) return;
            int put = ChestUtil.Deposit(m_pickupChest, V.Pack, it => it == item);
            if (put <= 0) { GiveByHand(item); return; }
            m_pickupChest = null;
            m_deliverTo = null;
            GoodsDone();
            Progress();
        }

        /// <summary>
        /// The pickup chest couldn't take it (full, gone or out of reach). Stored in the Blacksmith's chests rather
        /// than carried to them; their request stands, and it's set out for them again once there's room.
        /// </summary>
        private void GiveByHand(ItemDrop.ItemData item)
        {
            m_pickupChest = null;
            Pickup.Unmark(item);
            if (m_deliverTo != null) Ignore(m_deliverTo, 60f);
            StoreInstead(item);
        }

        private void UnmarkPack()
        {
            foreach (ItemDrop.ItemData it in V.Pack.GetAllItems()) Pickup.Unmark(it);
        }

        private void StoreInstead(ItemDrop.ItemData item)
        {
            if (item != null) m_orders.Add(ItemUtil.PrefabName(item));
            m_deliverTo = null;
        }
    }
}
