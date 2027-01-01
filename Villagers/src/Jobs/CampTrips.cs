using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Work camp trips for woodcutters, gatherers, hunters and fishers, the way miners go for ore (MinerJob keeps its own,
    /// with crypt runs). A worker goes only when their player sends them (TripOrders). They store what they carry, take an axe (woodcutters) or a rod
    /// and bait (fishers), walk to a karve or longship at the Dock or a cart, crew up, and go; back, they carry the load in.
    /// Work in the Swamp or a later biome takes guards along, and the Ashlands a drakkar, as a miner's trip does.
    /// </summary>
    internal abstract partial class VillagerJob
    {
        private float m_tripCheck;
        private float m_guardsBy = -1f; // waiting for the guards: until then
        private Expedition.Camp m_tripCamp;
        private Expedition.Ride m_tripRide;
        private Expedition.Launch m_tripLaunch;
        private int m_tripTier;
        private int m_tripTrek; // the biome this trip takes guards for (0: none)
        private float m_baitBy = -1f; // fetching bait: until then
        private string m_tripNoRide = "";

        /// <summary>Why a camp waits but they can't go, for the idle line.</summary>
        protected string TripNote => m_tripNoRide;

        /// <summary>At the ship or cart: the guards told to come along are still on the way (two minutes at most).</summary>
        protected bool WaitsForGuards(Vector3 board)
        {
            int coming = TripOrders.GuardsComing(V, board);
            if (coming == 0) { m_guardsBy = -1f; return false; }
            if (m_guardsBy < 0f) m_guardsBy = Time.time + 120f;
            if (Time.time >= m_guardsBy) return false;
            V.SetStatus(coming == 1 ? "waiting for a guard" : $"waiting for {coming} guards");
            V.StopMoving();
            return true;
        }

        private int TripKind => Expedition.KindOfJob(Type);

        private int TripToolTier()
        {
            switch (TripKind)
            {
                case Expedition.KindWood: return BestToolTier(it => it.m_shared.m_damages.m_chop > 0f);
                case Expedition.KindGame: return 7; // any ground, with the guards it takes
                default: return 0;
            }
        }

        /// <summary>Whether there's anything to do at the camp as things stand: what the trip has guards for (mark), and those guards.</summary>
        private bool TripSet(Expedition.Ride ride, out int mark, out List<Villager> guards)
        {
            mark = Expedition.TrekNow(V, ride, m_tripCamp, out guards);
            return m_tripCamp.On(TripKind, Mathf.Max(0, m_tripTier), mark) > 0;
        }

        private static float IsRod(ItemDrop.ItemData it) => ItemUtil.PrefabName(it) == "FishingRod" ? 1f : 0f;

        /// <summary>What a fisher is short of for this camp ("" for nothing): a rod, or bait for its water.</summary>
        private string FishingNeeds(Expedition.Camp c, int biome)
        {
            bool Rod(ItemDrop.ItemData it) => IsRod(it) > 0f && !(it.m_shared.m_useDurability && it.m_durability <= 0f);
            const string waits = "the fishing at a work camp is waiting for ";
            if (!V.Pack.GetAllItems().Any(Rod) && (!VillagerConfig.ToolsFromChests.Value
                || ChestUtil.FindChestWith(V.Center, V.Radius, Rod, V.transform.position, IsIgnored) == null)) return waits + "a fishing rod in a settlement chest";
            List<Expedition.BaitNeed> plan = Expedition.BaitPlan(c, CampRules.Mark(biome, true), TripOrders.Of(V)?.Days ?? 1);
            if (plan.Count == 0) return "the fish table has no bait for a work camp's water";
            int have = plan.Sum(b => Mathf.Min(b.N, InReach(b.Shared))), least = Mathf.Min(CampRules.LeastBait, plan.Sum(b => b.N));
            if (plan.Any(b => InReach(b.Shared) < b.N) && MakesCampBait(plan)) return waits + "the bait the fisher is making";
            return have >= least ? "" : $"{waits}{string.Join(" or ", plan.Select(b => Loc.Of(b.Shared)).Distinct())} in a settlement chest ({least} at least)";
        }

        /// <summary>A fisher short of bait for a camp makes it before the trip: true while they are.</summary>
        protected virtual bool MakesCampBait(List<Expedition.BaitNeed> plan) => false;

        /// <summary>The bait for the camp, from the chests into the pack. Have once there's enough to go with and no more to be had.</summary>
        private ToolState EnsureBait(float dt)
        {
            List<Expedition.BaitNeed> plan = Expedition.BaitPlan(m_tripCamp, CampRules.Mark(m_tripTrek, true), TripOrders.Of(V)?.Days ?? 1);
            if (m_baitBy < 0f) m_baitBy = Time.time + 120f;
            if (Time.time < m_baitBy)
                foreach (Expedition.BaitNeed b in plan)
                {
                    int has = V.Pack.CountItems(b.Shared);
                    if (has < b.N && InReach(b.Shared) > has && FetchFromChests(dt, b.Shared, b.N - has)) return ToolState.Fetching;
                }
            int have = plan.Sum(b => Mathf.Min(b.N, V.Pack.CountItems(b.Shared)));
            return have > 0 && have >= Mathf.Min(CampRules.LeastBait, plan.Sum(b => b.N)) ? ToolState.Have : ToolState.None;
        }

        /// <summary>The trip, from the job's tick. True while busy with it (going, crewing, carrying in).</summary>
        protected bool CampTrip(float dt, Func<ItemDrop.ItemData, bool> stored)
        {
            if (!Expedition.On || !Expedition.KindOn(TripKind) || V.MainJob != Type) return false; // helping out isn't going off for days
            if (Expedition.State(V) == Expedition.Back) return TripCarryIn(dt, stored);
            if (Tiers.Of(V) < Tiers.Homestead && !Tree.On || !Tree.Lets(Tiers.HomeOf(V), TripKind)) return false; // sent from the Dock, which opens then
            if (Expedition.RidingOut(V)) { V.SetStatus("sailing out with the crew"); return true; }
            if (Expedition.InCrew(V) && Expedition.FollowCrew(V, Mathf.Max(0, TripToolTier())))
            {
                m_tripCamp = null; m_tripRide = null; m_tripLaunch = null;
                return true;
            }
            if (m_tripLaunch != null && m_tripCamp != null && m_tripRide != null)
            {
                if (m_tripLaunch.Watch())
                {
                    V.SetStatus(m_tripRide.Sea ? $"sailing out in the {m_tripRide.Name}" : "off with the cart");
                    if (!m_tripRide.Sea) V.MoveTo(m_tripLaunch.WalkTo, 1.5f, dt);
                    return true;
                }
                Expedition.Launch done = m_tripLaunch;
                m_tripLaunch = null;
                if (done.Aborted) { m_tripCamp = null; m_tripRide = null; m_tripCheck = 0f; return true; }
                m_baitBy = -1f;
                if (!TripSet(done.Ride, out int mark, out List<Villager> guards)
                    || !Expedition.Depart(V, m_tripCamp, Mathf.Max(0, m_tripTier), done.Ride, guards, mark, false, true)) { Expedition.CallOff(done); m_tripCheck = 0f; }
                m_tripCamp = null;
                m_tripRide = null;
                return true;
            }
            if (!TripOrders.Has(V)) { m_tripCamp = null; m_tripRide = null; m_tripNoRide = ""; m_baitBy = m_guardsBy = -1f; m_tripCheck = 0f; Expedition.LeaveCrew(V); return false; }
            if (Time.time >= m_tripCheck)
            {
                m_tripCheck = Time.time + 10f;
                m_tripCamp = null;
                m_tripNoRide = "";
                string waits = "";
                Expedition.Camp waitsAt = null;
                m_tripTier = TripToolTier();
                Expedition.Trek t = Expedition.PlanTrek(V, TripKind, Mathf.Max(0, m_tripTier),
                    TripKind == Expedition.KindFish ? FishingNeeds : (Func<Expedition.Camp, int, string>)null, out waits, out waitsAt);
                m_tripCamp = t?.Camp;
                m_tripTrek = t?.Biome ?? 0;
                Expedition.Means(V, m_tripTrek);
                m_tripNoRide = m_tripCamp == null ? waits : "";
                if (m_tripCamp == null) m_baitBy = -1f;
                if (m_tripCamp != null && (!Expedition.StillOk(m_tripRide) || !Expedition.Fits(m_tripRide, m_tripTrek)))
                    m_tripRide = Expedition.FindRide(V, m_tripCamp, false, CampRules.Of(m_tripTrek)?.Drakkar == true);
                if (m_tripCamp != null && m_tripRide == null)
                {
                    m_tripNoRide = Expedition.NoRide(V);
                    if (waits.Length == 0) { waits = m_tripNoRide; waitsAt = m_tripCamp; }
                    m_tripCamp = null;
                }
                Expedition.NoteWaiting(V, waitsAt, waits); // the camp's window shows it
            }
            if (m_tripCamp == null) { Expedition.LeaveCrew(V); TripOrders.NoteBoard(V, Vector3.zero); return false; }
            if (!Expedition.StillOk(m_tripRide)) { m_tripRide = null; m_tripCheck = 0f; Expedition.LeaveCrew(V); return false; }
            if (HandleStore(dt, stored, true)) return true;
            if (TripKind == Expedition.KindWood)
            {
                ToolState axe = EnsureTool(dt, it => it.m_shared.m_damages.m_chop > 0f ? it.m_shared.m_damages.m_chop + 100f * it.m_shared.m_toolTier : 0f, "an axe");
                if (axe == ToolState.Fetching) return true;
                if (axe == ToolState.None) { m_tripCamp = null; m_tripCheck = Time.time + 60f; Expedition.LeaveCrew(V); return false; }
            }
            if (TripKind == Expedition.KindFish)
            {
                ToolState gear = EnsureTool(dt, IsRod, "a fishing rod");
                if (gear == ToolState.Have) gear = EnsureBait(dt);
                if (gear == ToolState.Fetching) return true;
                if (gear == ToolState.None) { m_tripCamp = null; m_tripCheck = Time.time + 60f; m_baitBy = -1f; Expedition.LeaveCrew(V); return false; }
            }
            bool crew = m_tripRide.Sea;
            if (crew) Expedition.JoinCrew(V, m_tripRide.Vehicle, m_tripCamp, false);
            V.SetStatus($"off to the work camp by {m_tripRide.Name}");
            TripOrders.NoteBoard(V, m_tripRide.Board);
            Go g = GoTo(m_tripRide.Key, m_tripRide.Board, 2.5f, dt);
            if (g == Go.GaveUp) { m_tripCheck = Time.time + 30f; m_tripCamp = null; m_tripRide = null; Expedition.LeaveCrew(V); return false; }
            if (g != Go.Arrived) return true;
            List<Villager> crewAboard = null;
            if (crew)
            {
                Expedition.JoinCrew(V, m_tripRide.Vehicle, m_tripCamp, true);
                if (!Expedition.CrewReady(V, m_tripRide.Vehicle, m_tripCamp, out crewAboard, out int wanted))
                {
                    int there = crewAboard.Count;
                    V.SetStatus(there >= wanted ? $"aboard the {m_tripRide.Name}; {crewAboard[0].VName} will sail"
                        : $"waiting at the Dock for a full crew ({there} of {wanted}) for the {m_tripRide.Name}");
                    V.StopMoving();
                    return true;
                }
            }
            if (WaitsForGuards(m_tripRide.Board)) return true;
            if (!Expedition.StillOk(m_tripRide)) { m_tripCheck = 0f; return true; }
            if (!TripSet(m_tripRide, out int covers, out List<Villager> promised))
            { m_tripCamp = null; m_tripCheck = Time.time + 30f; Expedition.LeaveCrew(V); return false; } // the ground needs guards, and they aren't free
            if (Expedition.SeenAllTheWay(V, m_tripRide)) // she waits at the dock while they board, or the cart while they gather
            {
                m_baitBy = -1f;
                if (!Expedition.Depart(V, m_tripCamp, Mathf.Max(0, m_tripTier), m_tripRide, promised, covers, false)) return true; // tried again
                m_tripCamp = null;
                m_tripRide = null;
                return true;
            }
            m_tripLaunch = Expedition.StartLaunch(V, m_tripRide, m_tripCamp.Pos);
            m_tripLaunch.Guards = promised;
            if (crewAboard != null) foreach (Villager c in crewAboard) if (c != V && c.IsRunHere) m_tripLaunch.Crew.Add(c);
            return true;
        }

        /// <summary>
        /// Told to go on a trip that can't leave yet (no pickaxe, no food, the ship's out): they put away what they carry and
        /// wait near home, instead of starting on other work. The status says what for.
        /// </summary>
        protected bool TripWaits(float dt)
        {
            if (!TripOrders.Leaving(V) || V.MainJob != Type || TripOrders.Of(V).Kind != TripKind || !Expedition.KindOn(TripKind) || Expedition.State(V) != Expedition.Home) return false;
            m_lastProgress = Time.time;
            string why = Expedition.WaitsFor(V);
            V.SetStatus(why.Length > 0 ? "getting ready for the trip: " + why : "getting ready for the trip");
            if (!StoreGoods(dt)) V.IdleNearHome(dt);
            return true;
        }

        /// <summary>Back: walks to the vehicle, takes what fits, stores it, and again until it's all in.</summary>
        private bool TripCarryIn(float dt, Func<ItemDrop.ItemData, bool> stored)
        {
            Dictionary<string, int> left = Expedition.LoadLeft(V);
            if (left.Values.Sum() <= 0) { Expedition.FinishTrip(V); return false; }
            var load = new HashSet<string>(left.Keys);
            bool Carried(ItemDrop.ItemData it) => stored(it) || load.Contains(ItemUtil.PrefabName(it));
            GameObject veh = Expedition.VehicleOf(V);
            Vector3 at = veh ? veh.transform.position : V.Zdo.GetVec3(Expedition.K_DockAt, V.transform.position);
            bool room = left.Keys.Any(k => ObjectDB.instance.GetItemPrefab(k) is GameObject go && V.Pack.CanAddItem(go, 1));
            if (!room)
            {
                if (HandleStore(dt, Carried, true)) { V.SetStatus($"carrying in the load ({left.Values.Sum()} still in the {(veh ? "vehicle" : "load")})"); return true; }
                Idle($"the chests are full; {left.Values.Sum()} still waiting to be carried in", dt);
                return true;
            }
            UnityEngine.Object key = veh ? (UnityEngine.Object)veh : V;
            Go g = GoTo(key, at, 3.5f, dt);
            if (g == Go.Moving) { V.SetStatus("going to unload"); return true; }
            foreach (string k in left.Keys.ToList())
            {
                int n = ItemUtil.AddCount(V.Pack, k, left[k]);
                left[k] -= n;
            }
            Expedition.SetLoadLeft(V, left);
            return true;
        }
    }
}
