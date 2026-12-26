using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Work camp trips for woodcutters, gatherers and hunters, the way miners go for ore (MinerJob keeps its own,
    /// with crypt runs). A worker goes when there's nothing left to do at home, or when they're one of two or more of
    /// their job in the settlement (the first stays home). They store what they carry, take an axe (woodcutters), walk to
    /// a karve or longship at the Dock or a cart, crew up, and go; back, they carry the load in. A hunter's ground of the
    /// Plains or later needs guards along, as a crypt run does.
    /// </summary>
    internal abstract partial class VillagerJob
    {
        private float m_tripCheck, m_homeIdleAt = -100f;
        private Expedition.Camp m_tripCamp;
        private Expedition.Ride m_tripRide;
        private Expedition.Launch m_tripLaunch;
        private int m_tripTier;
        private string m_tripNoRide = "";

        /// <summary>Why a camp waits but they can't go, for the idle line.</summary>
        protected string TripNote => m_tripNoRide;

        /// <summary>Call when there's nothing left to do at home: they may then go to a camp.</summary>
        protected void NothingAtHome() => m_homeIdleAt = Time.time;

        private int TripKind => Expedition.KindOfJob(Type);

        private int TripToolTier()
        {
            switch (TripKind)
            {
                case Expedition.KindWood: return BestToolTier(it => it.m_shared.m_damages.m_chop > 0f);
                case Expedition.KindGame: return HuntEscortReady() ? 7 : 3; // the Plains and later: with guards
                default: return 0;
            }
        }

        private bool HuntEscortReady() => Tiers.Of(V) >= Tiers.Homestead && Expedition.Escorts(V, Expedition.HuntArmor).Count >= Expedition.GuardsNeeded;

        /// <summary>One of two or more of this job in the settlement, and not the first of them (who keeps home going).</summary>
        private bool SpareHand()
        {
            ZDOID me = V.Zdo.m_uid;
            int same = 0;
            bool first = true;
            foreach (Villager o in Requests.Around(V.Center, V.Radius))
            {
                if (o == null || !o.IsValid || o.CurrentMode != Villager.Mode.Work || o.MainJob != V.MainJob || o.IsDown) continue;
                same++;
                if (o == V) continue;
                ZDOID u = o.Zdo.m_uid;
                if (u.UserID < me.UserID || (u.UserID == me.UserID && u.ID < me.ID)) first = false;
            }
            return same >= 2 && !first;
        }

        /// <summary>The trip, from the job's tick. True while busy with it (going, crewing, carrying in).</summary>
        protected bool CampTrip(float dt, Func<ItemDrop.ItemData, bool> stored)
        {
            if (!Expedition.On || !Expedition.KindOn(TripKind) || V.MainJob != Type) return false; // helping out isn't going off for days
            if (Expedition.State(V) == Expedition.Back) return TripCarryIn(dt, stored);
            if (Tiers.Of(V) < Tiers.Outpost) return false;
            if (Expedition.RidingOut(V)) { V.SetStatus("sailing out with the crew"); return true; }
            if (!Expedition.CrewShip(V).IsNone() && Expedition.FollowCrew(V, Mathf.Max(0, TripToolTier())))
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
                List<Villager> along = null;
                if (TripKind == Expedition.KindGame && m_tripTier > 3 && m_tripCamp.Amount(Expedition.KindGame, 3) <= 0)
                    along = Expedition.Escorts(V, Expedition.HuntArmor).Take(Expedition.GuardsNeeded).ToList();
                int trek = Expedition.TrekNow(V, done.Ride, m_tripCamp, out List<Villager> guards); // miners in the crew bring guards of their own
                if (!Expedition.Depart(V, m_tripCamp, Mathf.Max(0, m_tripTier), done.Ride, guards ?? along, trek, false, true)) { Expedition.CallOff(done); m_tripCheck = 0f; }
                m_tripCamp = null;
                m_tripRide = null;
                return true;
            }
            if (Time.time >= m_tripCheck)
            {
                m_tripCheck = Time.time + 10f;
                m_tripCamp = null;
                m_tripNoRide = "";
                bool may = Time.time - m_homeIdleAt < 30f || SpareHand();
                if (may && Expedition.AnyCampFor(V, TripKind))
                {
                    m_tripTier = TripToolTier();
                    if (TripKind != Expedition.KindWood || m_tripTier >= 0)
                        m_tripCamp = Expedition.CampFor(V, TripKind, Mathf.Max(0, m_tripTier));
                    if (m_tripCamp == null && TripKind == Expedition.KindGame && m_tripTier <= 3 && Expedition.CampFor(V, TripKind, 7) != null)
                        m_tripNoRide = $"the hunting at a work camp takes {Expedition.GuardsNeeded} guards in {CampRules.ArmorText(Expedition.HuntArmor)} who are free to go";
                }
                if (m_tripCamp != null && !Expedition.StillOk(m_tripRide)) m_tripRide = Expedition.FindRide(V, m_tripCamp, false);
                if (m_tripCamp != null && m_tripRide == null)
                {
                    m_tripNoRide = "a work camp is waiting, but there's no karve or longship at a Dock and no cart to get there";
                    m_tripCamp = null;
                }
            }
            if (m_tripCamp == null) { Expedition.LeaveCrew(V); return false; }
            if (!Expedition.StillOk(m_tripRide)) { m_tripRide = null; m_tripCheck = 0f; Expedition.LeaveCrew(V); return false; }
            if (HandleStore(dt, stored, true)) return true;
            if (TripKind == Expedition.KindWood)
            {
                ToolState axe = EnsureTool(dt, it => it.m_shared.m_damages.m_chop > 0f ? it.m_shared.m_damages.m_chop + 100f * it.m_shared.m_toolTier : 0f, "an axe");
                if (axe == ToolState.Fetching) return true;
                if (axe == ToolState.None) { m_tripCamp = null; m_tripCheck = Time.time + 60f; Expedition.LeaveCrew(V); return false; }
            }
            bool crew = m_tripRide.Sea;
            if (crew) Expedition.JoinCrew(V, m_tripRide.Vehicle, m_tripCamp, false);
            V.SetStatus($"off to the work camp by {m_tripRide.Name}");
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
            if (TripKind == Expedition.KindGame && m_tripCamp.Amount(Expedition.KindGame, 3) <= 0 && !HuntEscortReady())
            { m_tripCamp = null; m_tripCheck = Time.time + 30f; Expedition.LeaveCrew(V); return false; } // the ground needs guards, and they aren't free
            if (!Expedition.StillOk(m_tripRide)) { m_tripCheck = 0f; return true; }
            m_tripLaunch = Expedition.StartLaunch(V, m_tripRide, m_tripCamp.Pos);
            if (crewAboard != null) foreach (Villager c in crewAboard) if (c != V && c.IsRunHere) m_tripLaunch.Crew.Add(c);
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
