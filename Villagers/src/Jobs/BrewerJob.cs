using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The brewer keeps the settlement's fermenters going.
    ///   1. Taps fermenters whose mead is ready, picks up the mead and stores it (the building's own chests first, then the Storage site's).
    ///   2. Fills empty fermenters with a mead base from the chests: the base whose mead the settlement has least of.
    ///   3. With an empty fermenter and no base in the chests, makes a base at a mead ketill from what the chests hold.
    /// Only what's on the Apothecary's list of drinks, given an amount on the Stock tab or approved for a villager gets made, and the config's
    /// beers while the default crafts are on.
    /// Once the settlement has an Apothecary, they only use the fermenters and mead ketills inside it and the Tavern.
    /// A Cook and an Apothecary brew a little too, as part of their own work (Help): a Cook only beer and only in the Tavern,
    /// an Apothecary only meads and only in the Apothecary, and neither while a Brewer works there.
    /// The fermenter calls (RPC_Tap, RPC_AddItem) and its status are the game's own. RPC_AddItem takes the base's prefab
    /// hash and a flag (checked in the game's code at build time), not its name.
    /// </summary>
    internal class BrewerJob : VillagerJob
    {
        public BrewerJob(Villager v) : base(v) { }
        internal BrewerJob(Villager v, RoleSign.Role place) : base(v) { m_place = place; }
        public override Villager.JobType Type => Villager.JobType.Brewer;

        private readonly RoleSign.Role? m_place;
        private float m_brewerSeen = -1000f, m_helpedAt = -1000f, m_brewerLookAt;

        /// <summary>The one building they brew in, or null for a Brewer, who brews in both. A Cook or Apothecary helping out as a Brewer is still what they are.</summary>
        private RoleSign.Role? Place => m_place ?? (V.DutyJob == Villager.JobType.Cook ? RoleSign.Role.Tavern : V.DutyJob == Villager.JobType.Apothecary ? RoleSign.Role.Apothecary : (RoleSign.Role?)null);

        /// <summary>Whether they'd make this drink: only beer in a Cook's Tavern, only meads in an Apothecary's.</summary>
        private bool Makes(ItemDrop drink) => drink && (Place == null || HomeMenu.IsBeer(drink.gameObject.name) == (Place == RoleSign.Role.Tavern));

        /// <summary>A step of brewing for a Cook or an Apothecary with nothing else to do. False when there's nothing to brew.</summary>
        internal bool Help(float dt)
        {
            if (!V.PackReady || !Here.HasRole(Place.Value)) return false;
            if (Time.time - m_helpedAt > 2f) { Progress(); NewTrip(); } // their own work came between
            m_helpedAt = Time.time;
            GiveUpWhenStuck();
            return (Busy || !BrewerThere()) && Brew(dt);
        }

        internal bool AtWork => Busy;

        /// <summary>A Brewer at work in this building, or one who was there a moment ago.</summary>
        private bool BrewerThere()
        {
            if (Time.time < m_brewerLookAt) return Time.time - m_brewerSeen < 60f;
            m_brewerLookAt = Time.time + 3f;
            foreach (Villager v in Requests.Around(V.Center, V.Radius))
                if (v != V && v.ActiveJob == Villager.JobType.Brewer && v.Phase == Routine.Phase.Work && !v.IsDown
                    && Here.BuildingAt(v.transform.position) is RoleSign at && at.CurrentRole == Place.Value) { m_brewerSeen = Time.time; break; }
            return Time.time - m_brewerSeen < 60f;
        }

        private enum Kind { Tap, Fill }
        private Fermenter m_station;
        private Kind m_kind;
        private string m_basePrefab = "", m_baseShared = "";
        private float m_planAt;
        private bool m_hadFermenter;
        private string m_baseWhy = "";
        private readonly HashSet<string> m_outputs = new HashSet<string>();

        private bool IsMead(ItemDrop.ItemData it) => (m_outputs.Contains(ItemUtil.PrefabName(it)) || HomeMenu.IsBeer(ItemUtil.PrefabName(it)))
            && !QuickSlots.Keeps(V, it); // what's in their own quick slots stays there
        protected override RoleSign.Role[] StoreIn => Place == RoleSign.Role.Tavern ? s_tavernStore : s_store;
        private static readonly RoleSign.Role[] s_store = { RoleSign.Role.Apothecary, RoleSign.Role.Tavern, RoleSign.Role.Storehouse }, s_tavernStore = { RoleSign.Role.Tavern, RoleSign.Role.Storehouse };
        protected override bool Busy => m_station != null || Crafting;
        protected override string BusyWith => m_station ? m_station.m_name : "a fermenter";

        protected override void Abandon()
        {
            if (m_station) Ignore(m_station, 120f);
            m_station = null;
            DropCraft(60f);
            DropRequest();
            base.Abandon();
        }

        public override void Leave()
        {
            m_station = null;
            DropCraft(5f);
            base.Leave();
        }


        public override void Tick(float dt)
        {
            if (Brew(dt)) return;
            Idle(!m_hadFermenter ? "no fermenter here" : m_baseWhy.Length > 0 ? m_baseWhy : "the fermenters are busy", dt);
        }

        /// <summary>One step of it. False with nothing to do.</summary>
        private bool Brew(float dt)
        {
            if (HandleStore(dt, IsMead, false)) return true;
            if (HandlePickup(dt, n => m_outputs.Contains(n))) return true;

            if (m_station == null && !Crafting && Time.time >= m_planAt)
            {
                m_planAt = Time.time + Perf.Wait(4f);
                Plan();
            }
            if (m_station != null)
            {
                if (!m_station || !m_station.m_nview || !m_station.m_nview.IsValid()) { m_station = null; Claims.Release(V); return true; }
                if (m_kind == Kind.Tap) Tap(dt); else Fill(dt);
                return true;
            }
            return CraftTick(dt, PlanBase) || StoreWhenIdle(dt, IsMead);
        }

        // ---------- which fermenters ----------

        /// <summary>Every fermenter the settlement brews in, whoever does it: once there's an Apothecary, those in it and in the Tavern.</summary>
        private List<Fermenter> Fermenters()
        {
            List<Fermenter> list = Scan.Of<Fermenter>(V.Center, V.Radius); // the settlement's shared work list
            list.RemoveAll(f => !f.m_nview || !f.m_nview.IsValid());
            Settlement here = Settlement.For(V.Center, V.Radius);
            list.RemoveAll(f => here.IsWarded(f)); // another player's ward
            if (here.HasRole(RoleSign.Role.Apothecary))
                list.RemoveAll(f => { RoleSign b = here.BuildingAt(f.transform.position); return b == null || (b.CurrentRole != RoleSign.Role.Apothecary && b.CurrentRole != RoleSign.Role.Tavern); });
            foreach (Fermenter f in list)
                foreach (Fermenter.ItemConversion c in f.m_conversion)
                    if (c.m_to) m_outputs.Add(c.m_to.gameObject.name);
            return list;
        }

        /// <summary>The ones they use themselves.</summary>
        private List<Fermenter> Mine()
        {
            List<Fermenter> list = Fermenters();
            if (Place is RoleSign.Role place) list.RemoveAll(f => { RoleSign b = Here.BuildingAt(f.transform.position); return b == null || b.CurrentRole != place; });
            return list;
        }

        /// <summary>A station to make a base at, in the buildings they brew in.</summary>
        private CraftingStation StationFor(Settlement s, Recipe r) =>
            Place is RoleSign.Role place ? CraftUtil.StationFor(s, r, V.transform.position, place)
            : s.HasRole(RoleSign.Role.Apothecary) ? CraftUtil.StationFor(s, r, V.transform.position, RoleSign.Role.Apothecary, RoleSign.Role.Tavern)
            : CraftUtil.StationFor(s, r, V.transform.position);

        private void Plan()
        {
            if (!TakeSearch()) return;
            List<Fermenter> all = Mine();
            m_hadFermenter = all.Count > 0;
            var ordered = all.Where(f => Free(f)).OrderBy(f => Vector3.Distance(f.transform.position, V.transform.position)).ToList();

            Fermenter ready = ordered.FirstOrDefault(f => f.GetStatus() == Fermenter.Status.Ready);
            if (ready != null) { Take(ready, Kind.Tap); return; }

            Fermenter empty = ordered.FirstOrDefault(f => f.GetStatus() == Fermenter.Status.Empty);
            if (empty == null) return;
            Fermenter.ItemConversion conv = BestBase(empty, true);
            if (conv == null) return; // none in the chests: PlanBase may make one
            m_basePrefab = conv.m_from.gameObject.name;
            m_baseShared = conv.m_from.m_itemData.m_shared.m_name;
            Take(empty, Kind.Fill);
        }

        private void Take(Fermenter f, Kind k)
        {
            m_station = f;
            m_kind = k;
            Claims.Claim(V, f);
            Progress();
        }

        /// <summary>The mead requests that may be brewed for, and how many wait for a player's approval with none in the chests.</summary>
        private List<VillagerRequest> Asked(Settlement s, out int unapproved)
        {
            List<VillagerRequest> all = Requests.Ranked(V.Center, V.Radius, RequestKind.Mead);
            unapproved = 0;
            if (all.Count == 0 || StockControl.Defaults(s)) return all;
            // one that's in a chest or this pack only has to be fetched
            all = all.Where(q => !V.Pack.GetAllItems().Any(q.Matches) && ChestUtil.FindChestWith(V.Center, V.Radius, q.Matches, V.Center) == null).ToList();
            List<VillagerRequest> may = all.Where(q => Requests.MayMakeFor(s, q)).ToList();
            unapproved = all.Count - may.Count;
            return may;
        }

        /// <summary>The base for this fermenter whose mead the settlement has least of; with inStock, only bases the pack or chests hold.</summary>
        private Fermenter.ItemConversion BestBase(Fermenter f, bool inStock)
        {
            Settlement s = Settlement.For(V.Center, V.Radius);
            Dictionary<string, int> stock = s.Stock();
            Fermenter.ItemConversion best = null;
            int fewest = int.MaxValue;
            bool thirsty = Thirsty(stock);
            List<VillagerRequest> asked = Asked(s, out _); // asked-for meads first
            Dictionary<string, int> list = KeepLists.SignList(s, RoleSign.Role.Apothecary); // the drinks asked for
            foreach (Fermenter.ItemConversion c in f.m_conversion)
            {
                if (!Brews(s, c, list, stock, asked)) continue;
                stock.TryGetValue(c.m_from.gameObject.name, out int bases);
                bases += V.Pack.CountItems(c.m_from.m_itemData.m_shared.m_name);
                if (inStock && bases <= 0) continue;
                int meads = Count(c, stock) + 100000 * Order(c, asked, list, thirsty);
                if (meads < fewest) { fewest = meads; best = c; }
            }
            return best;
        }

        /// <summary>
        /// Whether this fermenter conversion may be brewed. A mead a villager asks for (approved, or with the default crafts
        /// on) or one given an amount on the Stock tab always may. With a list of drinks, the listed ones below their amount; without one, the config's
        /// DefaultBeers while the default crafts are on, and past those amounts while the daily drink is low.
        /// </summary>
        private bool Brews(Settlement s, Fermenter.ItemConversion c, Dictionary<string, int> list, Dictionary<string, int> stock, List<VillagerRequest> asked)
        {
            if (!c.m_from || !Makes(c.m_to)) return false;
            string mead = c.m_to.gameObject.name;
            int max = StockControl.Max(s, mead); // the Stock tab's maximum, with what's fermenting
            if (max >= 0)
            {
                stock.TryGetValue(mead, out int held);
                if (StockRules.Full(held + Fermenting(c), max)) return false;
            }
            // with the default crafts off an approval is for one batch, not for every empty fermenter
            if (asked.Any(q => Wants(q, c.m_to)) && (StockControl.Defaults(s) || !Brewing(asked, c))) return true;
            if (list.Count > 0)
            {
                if (!list.TryGetValue(c.m_to.gameObject.name, out int want)) return max > 0;
                stock.TryGetValue(c.m_to.gameObject.name, out int have);
                return have < want;
            }
            if (max > 0) return true;
            return StockControl.Defaults(s) && VillagerConfig.DefaultBeers.TryGetValue(mead, out int usual) && usual > 0 && (Count(c, stock) < usual || Daily(c) && Thirsty(stock));
        }

        private static int Order(Fermenter.ItemConversion c, List<VillagerRequest> asked, Dictionary<string, int> list, bool thirsty) =>
            EatRules.BrewOrder(asked.Any(q => Wants(q, c.m_to)), list.Count > 0, thirsty && Daily(c));

        /// <summary>How many of a drink there are, to even them out. A beer counts what's fermenting and set out too.</summary>
        private int Count(Fermenter.ItemConversion c, Dictionary<string, int> stock)
        {
            string drink = c.m_to.gameObject.name;
            if (HomeMenu.IsBeer(drink)) return Held(drink, stock) + Fermenting(c);
            stock.TryGetValue(drink, out int n);
            return n;
        }

        /// <summary>How many there are in the chests and on the dining tables.</summary>
        private int Held(string drink, Dictionary<string, int> stock)
        {
            stock.TryGetValue(drink, out int n);
            foreach (Container t in DiningTable.In(Settlement.For(V.Center, V.Radius), V.Center, V.Radius)) // what's set out isn't in the stock
                foreach (ItemDrop.ItemData it in t.GetInventory().GetAllItems()) if (ItemUtil.PrefabName(it) == drink) n += it.m_stack;
            return n;
        }

        /// <summary>A beer or a Tasty mead: what everyone has one of each day.</summary>
        private static bool Daily(Fermenter.ItemConversion c) => c.m_to && EatRules.DrinkRank(c.m_to.gameObject.name, "") >= 0;

        /// <summary>The daily drinks in the chests and the fermenters won't last long.</summary>
        private bool Thirsty(Dictionary<string, int> stock)
        {
            int people = 0;
            foreach (Villager v in Requests.Around(V.Center, V.Radius)) if (v.CurrentMode == Villager.Mode.Work) people += Needs.DrinksWanted(v);
            if (!Needs.On || people == 0) return false;
            int held = 0;
            foreach (KeyValuePair<string, int> kv in stock) if (EatRules.DrinkRank(kv.Key, "") >= 0) held += kv.Value;
            foreach (Container t in DiningTable.In(Settlement.For(V.Center, V.Radius), V.Center, V.Radius)) // what's set out isn't in the stock
                foreach (ItemDrop.ItemData it in t.GetInventory().GetAllItems()) if (Needs.IsDrink(it)) held += it.m_stack;
            foreach (Fermenter f in Fermenters())
            {
                if (f.GetStatus() == Fermenter.Status.Empty) continue;
                int hash = f.GetContent();
                foreach (Fermenter.ItemConversion c in f.m_conversion)
                    if (c.m_from && Daily(c) && c.m_from.gameObject.name.GetStableHashCode() == hash) held += c.m_producedItems;
            }
            return held < EatRules.DrinksWanted(people);
        }

        /// <summary>A fermenter here already holds a mead that fills the same requests as this one.</summary>
        private bool Brewing(List<VillagerRequest> asked, Fermenter.ItemConversion c)
        {
            List<VillagerRequest> forIt = asked.Where(q => Wants(q, c.m_to)).ToList();
            foreach (Fermenter f in Fermenters())
            {
                if (f.GetStatus() == Fermenter.Status.Empty) continue;
                int hash = f.GetContent();
                foreach (Fermenter.ItemConversion x in f.m_conversion)
                    if (x.m_from && x.m_from.gameObject.name.GetStableHashCode() == hash && forIt.All(q => Wants(q, x.m_to))) return true;
            }
            return false;
        }

        /// <summary>How many meads of this kind the fermenters here are making or hold ready.</summary>
        private int Fermenting(Fermenter.ItemConversion c)
        {
            int n = 0, hash = c.m_from.gameObject.name.GetStableHashCode();
            foreach (Fermenter f in Fermenters())
                if (f.GetStatus() != Fermenter.Status.Empty && f.GetContent() == hash) n += c.m_producedItems;
            return n;
        }

        /// <summary>True when the mead this makes fills the request (Matches skips equipped items, so a fresh copy).</summary>
        private static bool Wants(VillagerRequest q, ItemDrop mead)
        {
            if (!mead) return false;
            ItemDrop.ItemData it = mead.m_itemData.Clone();
            it.m_dropPrefab = mead.gameObject; // an item's own prefab doesn't name itself, and a quick slot asks by name
            return q.Matches(it);
        }

        // ---------- tapping and filling ----------

        private void Tap(float dt)
        {
            V.SetStatus("tapping a fermenter");
            Go g = GoTo(m_station, m_station.transform.position, 2f, dt);
            if (g == Go.GaveUp) { m_station = null; Claims.Release(V); return; }
            if (g != Go.Arrived) return;
            V.HandMove();
            if (m_station.GetStatus() == Fermenter.Status.Ready)
            {
                m_station.m_nview.InvokeRPC("RPC_Tap");
                Leveling.Work(V, 2f);
            }
            Progress();
            m_station = null;
            Claims.Release(V);
            m_planAt = Time.time + 2f; // the mead drops a moment later: pick it up next
        }

        private void Fill(float dt)
        {
            if (V.Pack.CountItems(m_baseShared) <= 0)
            {
                if (!FetchFromChests(dt, m_baseShared, 1)) { m_station = null; Claims.Release(V); }
                return;
            }
            V.SetStatus("filling a fermenter");
            Go g = GoTo(m_station, m_station.transform.position, 2f, dt);
            if (g == Go.GaveUp) { m_station = null; Claims.Release(V); return; }
            if (g != Go.Arrived) return;
            V.HandMove();
            if (m_station.GetStatus() == Fermenter.Status.Empty)
            {
                m_station.m_nview.InvokeRPC("RPC_AddItem", m_basePrefab.GetStableHashCode(), false); // the game takes the prefab hash and a flag, not the name
                V.Pack.RemoveItem(m_baseShared, 1);
                Leveling.Work(V, 1f);
            }
            Progress();
            m_station = null;
            Claims.Release(V);
        }

        // ---------- making a mead base ----------

        /// <summary>With an empty fermenter and no base in the chests: a base the chests have the ingredients for, at a mead ketill.</summary>
        private CraftPlan PlanBase()
        {
            if (!V.PackReady) return null;
            List<Fermenter> all = Mine();
            Fermenter empty = all.FirstOrDefault(f => Free(f) && f.GetStatus() == Fermenter.Status.Empty);
            m_baseWhy = "";
            Settlement s = Settlement.For(V.Center, V.Radius);
            if (empty == null) return PlanStockBase(s, all);
            Dictionary<string, int> have = AllInReach();
            Dictionary<string, int> stock = s.Stock();
            bool thirsty = Thirsty(stock);
            List<VillagerRequest> asked = Asked(s, out int unapproved);
            Dictionary<string, int> list = KeepLists.SignList(s, RoleSign.Role.Apothecary);
            List<Fermenter.ItemConversion> brews = empty.m_conversion.Where(x => Brews(s, x, list, stock, asked)).ToList();
            if (brews.Count == 0 && list.Count == 0 && StockControl.NothingOn(s)) m_baseWhy = StockControl.OffWhy;
            if (brews.Count == 0 && unapproved > 0) m_baseWhy = Requests.WaitingText(unapproved);
            foreach (Fermenter.ItemConversion c in brews
                .OrderBy(x => Order(x, asked, list, thirsty))
                .ThenBy(x => Count(x, stock)))
            {
                Recipe r = CraftUtil.RecipeFor(c.m_from.gameObject.name);
                if (r == null || StockControl.AtMax(s, c.m_from.gameObject.name)) continue;
                if (list.Count == 0 && HomeMenu.IsBeer(c.m_to.gameObject.name) && !KnownRecipes.Knows(V.OwnerId, r)) continue; // only what the owner has learned
                if (!CraftUtil.Affordable(r, have))
                {
                    if (m_baseWhy.Length == 0) m_baseWhy = $"an empty fermenter, no base in the chests, and {CraftUtil.Name(r)} is short of {CraftUtil.ShortText(r, have, s: s)}";
                    continue;
                }
                CraftingStation st = StationFor(s, r);
                if (st == null || !Free(st))
                {
                    if (m_baseWhy.Length == 0) m_baseWhy = st == null ? $"an empty fermenter, but {CraftUtil.Name(r)} needs {CraftUtil.StationText(r)}{(s.HasRole(RoleSign.Role.Apothecary) ? " in the Apothecary or Tavern" : "")}" : $"{CraftUtil.Name(r)}: the station is in use";
                    continue;
                }
                return new CraftPlan { Recipe = r, Station = st, Why = "an empty fermenter and no base in the chests" };
            }
            return PlanStockBase(s, all);
        }

        /// <summary>A mead base given an amount of its own on the Stock tab: made up to that, with the fermenters busy or not.</summary>
        private CraftPlan PlanStockBase(Settlement s, List<Fermenter> all)
        {
            Dictionary<string, int> have = null;
            var seen = new HashSet<string>();
            foreach (Fermenter f in all)
                foreach (Fermenter.ItemConversion c in f.m_conversion)
                {
                    if (!c.m_from || !Makes(c.m_to) || !seen.Add(c.m_from.gameObject.name)) continue;
                    string prefab = c.m_from.gameObject.name;
                    int max = StockControl.Max(s, prefab);
                    if (max <= 0) continue;
                    s.Stock().TryGetValue(prefab, out int held);
                    if (StockRules.Full(held + V.Pack.CountItems(c.m_from.m_itemData.m_shared.m_name), max)) continue;
                    Recipe r = CraftUtil.RecipeFor(prefab);
                    if (r == null || !KnownRecipes.Knows(V.OwnerId, r)) continue;
                    if (have == null) have = AllInReach();
                    if (!CraftUtil.Affordable(r, have)) continue;
                    CraftingStation st = StationFor(s, r);
                    if (st == null || !Free(st)) continue;
                    return new CraftPlan { Recipe = r, Station = st, Why = $"stock: {held} of {max} {CraftUtil.Name(r)}",
                        Done = it => m_outputs.Add(ItemUtil.PrefabName(it)) }; // into the chests
                }
            return null;
        }
    }
}
