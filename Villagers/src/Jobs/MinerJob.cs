using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>Breaks rocks and ore deposits inside the settlement and stores stone and ore.</summary>
    internal class MinerJob : VillagerJob
    {
        // level 10 (not ore brought back from a work camp, which already gets more with level)
        protected override float StoreBonusChance(string prefab) => Expedition.State(V) == Expedition.Back ? 0f : LevelPerks.StoreBonus(V);

        public MinerJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Miner;
        public override bool HoldsTool => true;

        private static bool IsMined(ItemDrop.ItemData it) => VillagerConfig.MineSet.Contains(ItemUtil.PrefabName(it));

        private static bool NameMatches(UnityEngine.Component c)
        {
            string n = Utils.GetPrefabName(c.gameObject).ToLowerInvariant();
            return VillagerConfig.MineTargetParts.Any(part => n.Contains(part));
        }

        // mining markers. With any, the miner only mines inside them (they may stand a little past the settlement's edge).

        public override void Tick(float dt)
        {
            if (Expedition.State(V) == Expedition.Back && CarryIn(dt)) return;
            if (ExpeditionTick(dt) || TripWaits(dt)) return;
            if (HandleStore(dt, IsMined, false)) return;
            if (NoRoomLeft(dt, IsMined)) return;
            if (HandlePickup(dt, n => VillagerConfig.MineSet.Contains(n) && !Full(n))) return;

            bool found = KeepOrFindTarget(StillThere, () =>
            {
                m_skipped = "";
                var r5 = NearestOnBoard<MineRock5>("mine", r => r.m_nview && r.m_nview.IsValid() && NameMatches(r) && MayGather(r, VillagerConfig.MineSet));
                if (r5 != null) return r5;
                var r = NearestOnBoard<MineRock>("mine", x => x.m_nview && x.m_nview.IsValid() && NameMatches(x) && MayGather(x, VillagerConfig.MineSet));
                if (r != null) return r;
                return NearestOnBoard<Destructible>("mine", d => d.m_nview && d.m_nview.IsValid()
                    && d.m_destructibleType != DestructibleType.Tree && d.GetComponent<Piece>() == null && NameMatches(d) && MayGather(d, VillagerConfig.MineSet));
            });
            if (!found)
            {
                if (Waiting) return;
                if (StoreWhenIdle(dt, IsMined)) return;
                string none = "nothing left to mine";
                Idle(NothingLeft(m_noRide.Length > 0 ? none + "; " + m_noRide : none), dt);
                return;
            }

            int tier = ToolTier(m_target);
            ToolState pick = EnsureTool(dt, it => it.m_shared.m_damages.m_pickaxe > 0f && it.m_shared.m_toolTier >= tier
                ? it.m_shared.m_damages.m_pickaxe + it.m_shared.m_toolTier : 0f, "a pickaxe"); // from a chest if need be
            if (pick == ToolState.Fetching) return;
            if (pick == ToolState.None)
            {
                Ignore(m_target, 60f);
                string what = Clean(m_target.name);
                m_target = null;
                int best = BestToolTier(it => it.m_shared.m_damages.m_pickaxe > 0f);
                Idle(best < 0 ? "needs a pickaxe in their pack or a settlement chest" : $"needs a pickaxe of tier {tier} or better for {what} (best in pack: tier {best}; none in the chests)", dt);
                return;
            }
            WorkOnTarget(dt, "mining");
        }

        // ---------- expeditions ----------

        private float m_campCheck;
        private Expedition.Camp m_camp;
        private int m_campTier;
        private int m_trek;    // the guarded biome this trip is for (0: ore that takes no guards)
        private bool m_crypt;  // a crypt run
        private string m_waits = "";          // what a camp is short of for its trip, and that camp
        private Expedition.Camp m_waitsAt;
        private float m_noBorrowUntil;        // the better pickaxe in a chest couldn't be had: make do with their own until then

        private static float PickScore(ItemDrop.ItemData it) =>
            it.m_shared.m_damages.m_pickaxe > 0f ? it.m_shared.m_damages.m_pickaxe + 100f * it.m_shared.m_toolTier : 0f;

        /// <summary>The way to the camp for this trip, kept while walking to it.</summary>
        private Expedition.Ride m_ride;
        /// <summary>Why a camp is waiting but they can't go (no vehicle), for the idle status.</summary>
        private string m_noRide = "";
        private Expedition.Launch m_launch;

        /// <summary>
        /// Sent to a work camp by their player, with a way there (a karve or longship at the Dock, or a cart): stores what
        /// they carry, takes a pickaxe, walks to the vehicle and goes. In the Swamp and from the Mountains on, a trip also takes
        /// guards in good armor and the biome's own item or ship (CampRules).
        /// </summary>
        private bool ExpeditionTick(float dt)
        {
            if (!Expedition.On || V.MainJob != Type) return false; // helping out isn't going off for days
            if (Tiers.Of(V) < Tiers.Homestead && !Tree.On || !Tree.Lets(Tiers.HomeOf(V), Expedition.KindOre)) return false; // sent from the Dock, which opens then
            // crewing someone else's ship: riding out on deck, then off to its camp once it has sailed.
            if (Expedition.RidingOut(V)) { V.SetStatus("sailing out with the crew"); return true; }
            if (Expedition.InCrew(V) && Expedition.FollowCrew(V, PickInPack()))
            {
                m_camp = null; m_ride = null; m_launch = null;
                return true;
            }
            // setting off: sailing out or pulling the cart away, then gone.
            if (m_launch != null && m_camp != null && m_ride != null)
            {
                if (m_launch.Watch())
                {
                    V.SetStatus(m_ride.Sea ? $"sailing out in the {m_ride.Name}" : "off with the cart");
                    if (!m_ride.Sea) V.MoveTo(m_launch.WalkTo, 1.5f, dt);
                    return true;
                }
                Expedition.Launch done = m_launch;
                m_launch = null;
                if (done.Aborted) { m_camp = null; m_ride = null; m_campCheck = 0f; return true; }
                int now = PickInPack();
                if (!SetFor(done.Ride, now, out int mark, out List<Villager> along)
                    || !Expedition.Depart(V, m_camp, now, done.Ride, along, mark, m_crypt && CampRules.Covers(mark, true, 2), true)) { Expedition.CallOff(done); m_campCheck = 0f; }
                m_camp = null; // kept through the launch (they were cleared at its start, so leaving waited for the next camp check)
                m_ride = null;
                return true;
            }
            if (!TripOrders.Has(V)) { m_camp = null; m_ride = null; m_noRide = m_waits = ""; m_waitsAt = null; m_campCheck = 0f; Expedition.LeaveCrew(V); return false; }
            if (Time.time >= m_campCheck)
            {
                m_campCheck = Time.time + 10f;
                m_camp = null;
                m_noRide = "";
                m_campTier = PickInReach();
                if (!Plan(m_campTier)) V.Zdo.Set(Expedition.K_NoPick, Orders.Now); // can't go now, so no ship waits for them
                if (m_camp != null && (!Expedition.StillOk(m_ride) || !Expedition.Fits(m_ride, m_trek)))
                    m_ride = Expedition.FindRide(V, m_camp, m_crypt, CampRules.Of(m_trek)?.Drakkar == true);
                if (m_camp != null && m_ride == null)
                {
                    m_noRide = Expedition.NoRide(V);
                    if (m_waits.Length == 0) { m_waits = m_noRide; m_waitsAt = m_camp; }
                    m_camp = null;
                }
                Expedition.NoteWaiting(V, m_waitsAt, m_waits); // the camp's window shows it
            }
            if (m_camp == null) { Expedition.LeaveCrew(V); TripOrders.NoteBoard(V, Vector3.zero); return false; }
            if (!Expedition.StillOk(m_ride)) { m_ride = null; m_campCheck = 0f; Expedition.LeaveCrew(V); return false; }
            if (HandleStore(dt, IsMined, true)) return true;
            int least = m_crypt ? 0 : m_camp.LeastTier(Expedition.KindOre, m_trek); // one that breaks what they go for: a chest may have a better one
            ToolState pick = EnsureTool(dt, it => it.m_shared.m_toolTier >= least ? PickScore(it) : 0f, "a pickaxe");
            if (pick == ToolState.Fetching) return true;
            // what the biome asks for: one for the whole ship's crew will do
            string bring = CampRules.Of(m_trek)?.Item ?? "";
            if (pick == ToolState.Have && bring.Length > 0 && !(m_ride.Sea && !m_crypt && Expedition.CrewHas(V, m_ride.Vehicle, m_camp, bring)))
            {
                pick = EnsureCarried(dt, bring);
                if (pick == ToolState.Fetching) return true;
            }
            if (pick == ToolState.None && least > PickInPack())
            {
                m_noBorrowUntil = Time.time + 300f;
                m_camp = null; m_campCheck = 0f; // another camp may do for the pickaxe they have
                Expedition.LeaveCrew(V);
                return false;
            }
            if (pick == ToolState.None)
            {
                m_camp = null; m_campCheck = Time.time + 60f;
                V.Zdo.Set(Expedition.K_NoPick, Orders.Now); // a ship doesn't wait for them
                Expedition.LeaveCrew(V);
                return false;
            }
            int tier = PickInPack();
            if (tier != m_campTier)
            {
                m_campTier = tier;
                if (!Plan(tier)) return false;
                if (!Expedition.Fits(m_ride, m_trek)) { m_ride = null; m_campCheck = 0f; return false; }
            }
            bool crew = m_ride.Sea && !m_crypt; // a ship takes a crew; crypt runs keep to one miner and their guards
            if (crew) Expedition.JoinCrew(V, m_ride.Vehicle, m_camp, false);
            V.SetStatus($"off to the work camp by {m_ride.Name}");
            TripOrders.NoteBoard(V, m_ride.Board);
            Go g = GoTo(m_ride.Key, m_ride.Board, 2.5f, dt);
            if (g == Go.GaveUp) { m_campCheck = Time.time + 30f; m_camp = null; m_ride = null; Expedition.LeaveCrew(V); return false; }
            if (g != Go.Arrived) return true;
            List<Villager> crewAboard = null;
            if (crew)
            {
                // wait at the Dock for everyone who can go, up to a full crew; the captain sails.
                Expedition.JoinCrew(V, m_ride.Vehicle, m_camp, true);
                if (!Expedition.CrewReady(V, m_ride.Vehicle, m_camp, out crewAboard, out int wanted))
                {
                    int there = crewAboard.Count;
                    V.SetStatus(there >= wanted ? $"aboard the {m_ride.Name}; {crewAboard[0].VName} will sail"
                        : $"waiting at the Dock for a full crew ({there} of {wanted}) for the {m_ride.Name}");
                    V.StopMoving();
                    return true;
                }
            }
            if (WaitsForGuards(m_ride.Board)) return true;
            if (!Expedition.StillOk(m_ride)) { m_campCheck = 0f; return true; }
            // the guards may be busy by now, or whoever had the wishbone gone
            if (!SetFor(m_ride, tier, out int covers, out List<Villager> escorts)) { m_camp = null; m_campCheck = Time.time + 30f; Expedition.LeaveCrew(V); return false; }
            if (Expedition.SeenAllTheWay(V, m_ride)) // she waits at the dock while they board, or the cart while they gather
            {
                if (!Expedition.Depart(V, m_camp, tier, m_ride, escorts, covers, m_crypt && CampRules.Covers(covers, true, 2))) return true; // tried again
                m_camp = null;
                m_ride = null;
                return true;
            }
            m_launch = Expedition.StartLaunch(V, m_ride, m_camp.Pos); // seen to go first
            m_launch.Guards = escorts;
            if (crewAboard != null) foreach (Villager c in crewAboard) if (c != V && c.IsRunHere) m_launch.Crew.Add(c);
            return true;
        }

        /// <summary>
        /// Back from the camp: the ore is in the vehicle. Walks to it, takes what fits in the pack, stores it, and again
        /// until it's all in; then the trip is done. True while busy with it.
        /// </summary>
        private bool CarryIn(float dt)
        {
            Dictionary<string, int> left = Expedition.LoadLeft(V);
            if (left.Values.Sum() <= 0) { Expedition.FinishTrip(V); return false; }
            GameObject veh = Expedition.VehicleOf(V);
            Vector3 at = veh ? veh.transform.position : V.Zdo.GetVec3(Expedition.K_DockAt, V.transform.position);
            bool room = left.Keys.Any(k => ObjectDB.instance.GetItemPrefab(k) is GameObject go && V.Pack.CanAddItem(go, 1));
            if (!room)
            {
                if (HandleStore(dt, IsMined, true)) { V.SetStatus($"carrying in the ore ({left.Values.Sum()} still in the {(veh ? "vehicle" : "load")})"); return true; }
                Idle($"the chests are full; {left.Values.Sum()} ore still waiting to be carried in", dt);
                return true;
            }
            UnityEngine.Object key = veh ? (UnityEngine.Object)veh : V;
            Go g = GoTo(key, at, 3.5f, dt);
            if (g == Go.Moving) { V.SetStatus("going to unload the ore"); return true; }
            // Arrived (or can't get closer): take what fits.
            foreach (string k in left.Keys.ToList())
            {
                int n = ItemUtil.AddCount(V.Pack, k, left[k]);
                left[k] -= n;
            }
            Expedition.SetLoadLeft(V, left);
            return true;
        }

        private int PickInPack() => Mathf.Max(0, BestToolTier(it => it.m_shared.m_damages.m_pickaxe > 0f));

        /// <summary>The tier of the best pickaxe in the pack or, when they may borrow, in the settlement's chests.</summary>
        private int PickInReach()
        {
            int best = PickInPack();
            if (!VillagerConfig.ToolsFromChests.Value || Time.time < m_noBorrowUntil) return best;
            foreach (Container c in Here.Chests())
            {
                if (IsIgnored(c)) continue;
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                    if (it.m_shared.m_damages.m_pickaxe > 0f && !Pickup.Reserved(it) && StockControl.MayUse(Here, it) && !(it.m_shared.m_useDurability && it.m_durability <= 0f))
                        best = Mathf.Max(best, it.m_shared.m_toolTier);
            }
            return best;
        }

        /// <summary>Picks the camp and what to go for with this pickaxe. False when there's nowhere to go; m_noRide then says what a camp waits for.</summary>
        private bool Plan(int tier)
        {
            Expedition.Trek t = Expedition.PlanTrek(V, Expedition.KindOre, tier, null, out m_waits, out m_waitsAt);
            m_camp = t?.Camp;
            m_trek = t?.Biome ?? 0;
            m_crypt = t != null && t.Crypt;
            Expedition.Means(V, m_trek);
            if (m_camp == null)
            {
                m_noRide = m_waits.Length > 0 ? m_waits : "a work camp's ore needs a better pickaxe than any here";
                return false;
            }
            return true;
        }

        /// <summary>Whether the trip can go as things stand: what it has guards for (mark) and those guards (null when it takes none).</summary>
        private bool SetFor(Expedition.Ride ride, int tier, out int mark, out List<Villager> guards)
        {
            mark = Expedition.TrekNow(V, ride, m_camp, out guards);
            return (m_crypt && CampRules.Covers(mark, true, 2)) || m_camp.On(Expedition.KindOre, tier, mark) > 0;
        }

        private static bool StillThere(UnityEngine.Component c)
        {
            switch (c)
            {
                case MineRock5 r5: return r5.m_nview && r5.m_nview.IsValid();
                case MineRock r: return r.m_nview && r.m_nview.IsValid();
                case Destructible d: return d.m_nview && d.m_nview.IsValid();
                default: return false;
            }
        }

        private static int ToolTier(UnityEngine.Component c)
        {
            switch (c)
            {
                case MineRock5 r5: return r5.m_minToolTier;
                case MineRock r: return r.m_minToolTier;
                case Destructible d: return d.m_minToolTier;
                default: return 0;
            }
        }
    }
}
