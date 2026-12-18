using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>Breaks rocks and ore deposits inside the settlement and stores stone and ore.</summary>
    internal class MinerJob : VillagerJob
    {
        // 0.122.0: level 10 (not ore brought back from a work camp, which already gets more with level)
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

        // 0.25.0: mining markers. With any, the miner only mines inside them (they may stand a little past the settlement's edge).
        private List<AreaMarker> m_mines = new List<AreaMarker>();
        private float m_mineCheck;
        protected override List<AreaMarker> ExtraAreas() => m_mines;

        public override void Tick(float dt)
        {
            if (Time.time >= m_mineCheck)
            {
                m_mineCheck = Time.time + 10f;
                m_mines = AreaMarker.For(AreaMarker.Kind.Mining, V.Center, V.Radius);
            }
            if (Expedition.State(V) == Expedition.Back && CarryIn(dt)) return;
            if (ExpeditionTick(dt)) return;
            if (HandleStore(dt, IsMined, false)) return;
            if (HandlePickup(dt, n => VillagerConfig.MineSet.Contains(n))) return;

            bool found = KeepOrFindTarget(StillThere, () =>
            {
                m_limitSkipped = "";
                if (m_mines.Count > 0)
                {
                    var m5 = NearestOnBoardInMarkers<MineRock5>(m_mines, "mine", r => r.m_nview && r.m_nview.IsValid() && NameMatches(r) && UnderLimit(r));
                    if (m5 != null) return m5;
                    var m1 = NearestOnBoardInMarkers<MineRock>(m_mines, "mine", x => x.m_nview && x.m_nview.IsValid() && NameMatches(x) && UnderLimit(x));
                    if (m1 != null) return m1;
                    return NearestOnBoardInMarkers<Destructible>(m_mines, "mine", d => d.m_nview && d.m_nview.IsValid()
                        && d.m_destructibleType != DestructibleType.Tree && d.GetComponent<Piece>() == null && NameMatches(d) && UnderLimit(d));
                }
                var r5 = NearestOnBoard<MineRock5>("mine", r => r.m_nview && r.m_nview.IsValid() && NameMatches(r) && UnderLimit(r));
                if (r5 != null) return r5;
                var r = NearestOnBoard<MineRock>("mine", x => x.m_nview && x.m_nview.IsValid() && NameMatches(x) && UnderLimit(x));
                if (r != null) return r;
                return NearestOnBoard<Destructible>("mine", d => d.m_nview && d.m_nview.IsValid()
                    && d.m_destructibleType != DestructibleType.Tree && d.GetComponent<Piece>() == null && NameMatches(d) && UnderLimit(d));
            });
            if (!found)
            {
                if (Waiting) return;
                if (HandleStore(dt, IsMined, true)) return;
                string none = m_mines.Count > 0 ? "nothing left to mine inside the mining markers" : "nothing left to mine";
                Idle(NothingLeft(m_noRide.Length > 0 ? none + "; " + m_noRide : none), dt);
                return;
            }

            int tier = ToolTier(m_target);
            ToolState pick = EnsureTool(dt, it => it.m_shared.m_damages.m_pickaxe > 0f && it.m_shared.m_toolTier >= tier
                ? it.m_shared.m_damages.m_pickaxe + it.m_shared.m_toolTier : 0f, "a pickaxe"); // 0.42.0: from a chest if need be
            if (pick == ToolState.Fetching) return;
            if (pick == ToolState.None)
            {
                Ignore(m_target, 60f);
                string what = Clean(m_target.name);
                m_target = null;
                int best = BestToolTier(it => it.m_shared.m_damages.m_pickaxe > 0f);
                Idle(best < 0 ? "needs a pickaxe in their pack or a settlement chest" : $"needs a pickaxe of tier {tier} or better for {what} (best in pack: tier {best}; none in the chests)", dt); // 0.41.0
                return;
            }
            WorkOnTarget(dt, "mining");
        }

        // ---------- 0.85.0: expeditions ----------

        private float m_campCheck;
        private Expedition.Camp m_camp;
        private int m_campTier;

        private static float PickScore(ItemDrop.ItemData it) =>
            it.m_shared.m_damages.m_pickaxe > 0f ? it.m_shared.m_damages.m_pickaxe + 100f * it.m_shared.m_toolTier : 0f;

        /// <summary>The way to the camp for this trip, kept while walking to it.</summary>
        private Expedition.Ride m_ride;
        /// <summary>Why a camp is waiting but they can't go (no vehicle), for the idle status.</summary>
        private string m_noRide = "";
        private Expedition.Launch m_launch; // 0.95.0

        /// <summary>
        /// With an open work camp of their owner's and a way there (a karve or longship at the Dock, or a cart): stores what
        /// they carry, takes a pickaxe, walks to the vehicle and goes.
        /// </summary>
        private bool ExpeditionTick(float dt)
        {
            if (!Expedition.On) return false;
            if (Tiers.Of(V) < Tiers.Outpost) return false; // 0.120.0: work camps open at Hamlet
            // 0.120.0: crewing someone else's ship: riding out on deck, then off to its camp once it has sailed.
            if (Expedition.RidingOut(V)) { V.SetStatus("sailing out with the crew"); return true; }
            if (!Expedition.CrewShip(V).IsNone() && Expedition.FollowCrew(V, Mathf.Max(0, BestToolTier(it => it.m_shared.m_damages.m_pickaxe > 0f))))
            {
                m_camp = null; m_ride = null; m_launch = null;
                return true;
            }
            // 0.95.0: setting off: sailing out or pulling the cart away, then gone.
            if (m_launch != null && m_camp != null && m_ride != null)
            {
                if (!m_launch.Done)
                {
                    V.SetStatus(m_ride.Sea ? $"sailing out in the {m_ride.Name}" : "off with the cart");
                    if (!m_ride.Sea) V.MoveTo(m_launch.WalkTo, 1.5f, dt);
                    return true;
                }
                Expedition.Launch done = m_launch;
                m_launch = null;
                List<Villager> along = null;
                if (m_camp.Crypt)
                {
                    List<Villager> guards = Expedition.Escorts(V);
                    if (guards.Count >= Expedition.GuardsNeeded) along = guards.Take(Expedition.GuardsNeeded).ToList();
                }
                if (!Expedition.Depart(V, m_camp, Mathf.Max(0, BestToolTier(it => it.m_shared.m_damages.m_pickaxe > 0f)), done.Ride, along, true)) m_campCheck = 0f;
                m_camp = null; // 0.120.0: kept through the launch (they were cleared at its start, so leaving waited for the next camp check)
                m_ride = null;
                return true;
            }
            if (Time.time >= m_campCheck)
            {
                m_campCheck = Time.time + 10f;
                m_camp = null;
                m_noRide = "";
                if (Expedition.AnyCampFor(V))
                {
                    m_campTier = BestToolTier(it => it.m_shared.m_damages.m_pickaxe > 0f);
                    m_camp = Expedition.CampFor(V, Mathf.Max(0, m_campTier), GuardsReady());
                    if (m_camp == null) V.Zdo.Set(Expedition.K_NoPick, Orders.Now); // 0.120.0: can't go now, so no ship waits for them
                }
                if (m_camp != null && !Expedition.StillOk(m_ride)) m_ride = Expedition.FindRide(V);
                if (m_camp != null && m_ride == null)
                {
                    m_noRide = "a work camp is waiting, but there's no karve or longship at a Dock and no cart to get there";
                    m_camp = null;
                }
            }
            if (m_camp == null) { Expedition.LeaveCrew(V); return false; }
            if (!Expedition.StillOk(m_ride)) { m_ride = null; m_campCheck = 0f; Expedition.LeaveCrew(V); return false; }
            if (HandleStore(dt, IsMined, true)) return true;
            ToolState pick = EnsureTool(dt, PickScore, "a pickaxe");
            if (pick == ToolState.Fetching) return true;
            if (pick == ToolState.None)
            {
                m_camp = null; m_campCheck = Time.time + 60f;
                V.Zdo.Set(Expedition.K_NoPick, Orders.Now); // 0.120.0: a ship doesn't wait for them
                Expedition.LeaveCrew(V);
                return false;
            }
            int tier = BestToolTier(it => it.m_shared.m_damages.m_pickaxe > 0f);
            if (tier != m_campTier) { m_campTier = tier; m_camp = Expedition.CampFor(V, Mathf.Max(0, tier), GuardsReady()); if (m_camp == null) return false; }
            bool crew = m_ride.Sea && !m_camp.Crypt; // 0.120.0: a ship takes a crew; crypt runs keep to one miner and their guards
            if (crew) Expedition.JoinCrew(V, m_ride.Vehicle, false);
            V.SetStatus($"off to the work camp by {m_ride.Name}");
            Go g = GoTo(m_ride.Key, m_ride.Board, 2.5f, dt);
            if (g == Go.GaveUp) { m_campCheck = Time.time + 30f; m_camp = null; m_ride = null; Expedition.LeaveCrew(V); return false; }
            if (g != Go.Arrived) return true;
            List<Villager> crewAboard = null;
            if (crew)
            {
                // 0.120.0: wait at the Dock for everyone who can go, up to a full crew; the captain sails.
                Expedition.JoinCrew(V, m_ride.Vehicle, true);
                if (!Expedition.CrewReady(V, m_ride.Vehicle, out crewAboard, out int wanted))
                {
                    int there = crewAboard.Count(c => c.Zdo.GetLong(Expedition.K_AboardAt, 0L) > 0L);
                    V.SetStatus(there >= wanted ? $"aboard the {m_ride.Name}; {crewAboard[0].VName} will sail"
                        : $"waiting at the Dock for a full crew ({there} of {wanted}) for the {m_ride.Name}");
                    V.StopMoving();
                    return true;
                }
            }
            List<Villager> escorts = null;
            if (m_camp.Crypt) // a crypt run takes its guards; without enough, the deposits there if any
            {
                List<Villager> guards = Expedition.Escorts(V);
                if (guards.Count >= Expedition.GuardsNeeded) escorts = guards.Take(Expedition.GuardsNeeded).ToList();
                else if (m_camp.OreFor(Mathf.Max(0, tier)) <= 0) { m_camp = null; m_campCheck = Time.time + 30f; return false; }
            }
            if (!Expedition.StillOk(m_ride)) { m_campCheck = 0f; return true; }
            m_launch = Expedition.StartLaunch(V, m_ride, m_camp.Pos); // 0.95.0: seen to go first
            if (crewAboard != null) foreach (Villager c in crewAboard) if (c != V && c.IsRunHere) m_launch.Crew.Add(c); // 0.120.0
            if (VLog.On) VLog.Job(V, "expedition", m_ride.Sea ? $"aboard; sailing out{(crewAboard != null && crewAboard.Count > 1 ? $" with a crew of {crewAboard.Count}" : "")}" : "pulling the cart away");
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

        // 0.120.0: crypt runs (with their guards) open at Village.
        private bool GuardsReady() => Tiers.Of(V) >= Tiers.Homestead && Expedition.Escorts(V).Count >= Expedition.GuardsNeeded;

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
