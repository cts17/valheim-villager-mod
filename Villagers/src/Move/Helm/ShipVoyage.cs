using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A ship under way without a player: a crew sailing to a work camp and back, goods for another settlement (CargoRun), or a
    /// resident bringing you a ship. The way is
    /// saved on her, with when she should be there. Where nobody is near, the server moves her saved place along it by the clock.
    /// In view but too far off to be run, every game puts her where the clock says, each frame. Near a player that player's game
    /// sails her for real, wind, rocks and all; when she can't get on she glides past what holds her. Whoever is along rides on deck.
    /// </summary>
    internal static class ShipVoyage
    {
        public const int None = 0, Out = 1, Home = 2, Fetch = 3, Back = 4; // to a camp or another settlement, home from there, to a player, to her own dock
        public const int Cargo = 5; // only asked for: she sails Out and Home like a camp's ship

        private static readonly int K_Voy = "vlg_voy".GetStableHashCode();
        private static readonly int K_Way = "vlg_voy_way".GetStableHashCode();
        internal static readonly int K_WayId = "vlg_voy_id".GetStableHashCode();      // changes with every way
        private static readonly int K_Rev = "vlg_voy_rev".GetStableHashCode();       // the way is sailed from its end
        private static readonly int K_At = "vlg_voy_at".GetStableHashCode();         // ticks: when she was
        internal static readonly int K_Along = "vlg_voy_along".GetStableHashCode();   // this many metres along
        private static readonly int K_End = "vlg_voy_end".GetStableHashCode();       // ticks: when she's due
        internal static readonly int K_Board = "vlg_voy_board".GetStableHashCode();   // ticks: still at the dock, waiting for her crew till then (0: gone)
        private static readonly int K_For = "vlg_voy_for".GetStableHashCode();       // whose voyage
        internal static readonly int K_Lent = "vlg_voy_lent".GetStableHashCode();    // brought to this player; her dock is in K_VehHome

        public static bool On => VillagerConfig.CampVoyages.Value;
        public static int Purpose(ZDO z) => z != null ? z.GetInt(K_Voy, None) : None;
        public static bool Under(ZDO z) => Purpose(z) != None;
        public static long For(ZDO z) => z.GetLong(K_For, 0L);
        public static bool HasWay(ZDO z) => z.GetLong(K_WayId, 0L) != 0L;
        /// <summary>Still where she lay, her crew on the way to her.</summary>
        public static bool Boarding(ZDO z) => z.GetLong(K_Board, 0L) != 0L;
        /// <summary>Seconds till she's due.</summary>
        public static long Left(ZDO z) => Math.Max(0L, z.GetLong(K_End, 0L) - Orders.Now) / TimeSpan.TicksPerSecond;

        internal static void ResetWorld()
        {
            s_runs.Clear();
            s_lines.Clear();
            s_ships.Clear();
            s_at = s_phaseAt = s_pinsAt = s_lookAt = 0f;
            s_steered = null;
            s_lost.Clear();
            ClearPins();
        }

        // ---------- the way ----------

        private class Way { public long Id; public bool Rev; public SeaLine Line; }
        private static readonly Dictionary<ZDOID, Way> s_lines = new Dictionary<ZDOID, Way>();

        internal static SeaLine LineOf(ZDO z)
        {
            long id = z.GetLong(K_WayId, 0L);
            if (id == 0L) return null;
            bool rev = z.GetBool(K_Rev, false);
            if (s_lines.TryGetValue(z.m_uid, out Way w) && w.Id == id && w.Rev == rev) return w.Line;
            List<SeaPoint> p = ShipCourse.Unpack(z.GetByteArray(K_Way, null));
            if (p != null && rev) p = SeaLine.Reversed(p);
            if (s_lines.Count > 100) s_lines.Clear();
            s_lines[z.m_uid] = w = new Way { Id = id, Rev = rev, Line = p != null && p.Count > 1 ? new SeaLine(p) : null };
            return w.Line;
        }

        /// <summary>How far along the clock has her.</summary>
        internal static float Clock(ZDO z, SeaLine line)
        {
            long at = z.GetLong(K_At, 0L), end = z.GetLong(K_End, 0L), now = Orders.Now;
            float from = z.GetFloat(K_Along, 0f);
            if (Boarding(z)) return 0f;
            if (end <= at || now >= end) return line.Length;
            return Mathf.Lerp(from, line.Length, (float)((now - at) / (double)(end - at)));
        }

        /// <summary>Under way from now (or from 'at'), on the game that runs her.</summary>
        public static void Begin(ZDO z, int purpose, byte[] way, long player, long end)
        {
            z.Set(K_Way, way);
            z.Set(K_WayId, DateTime.UtcNow.Ticks);
            z.Set(K_Rev, false);
            z.Set(K_Board, Orders.Now + TripOrders.Ticks(DockWork.BoardFor));
            z.Set(K_For, player);
            ShipCourse.Clear(z); // no companion's course any more
            CargoRun.Clear(z);
            Start(z, purpose, Orders.Now, end);
        }

        private static void Start(ZDO z, int purpose, long at, long end)
        {
            z.Set(K_At, at);
            z.Set(K_Along, 0f);
            z.Set(K_End, end);
            z.Set(K_Voy, purpose);
            Notice(z);
        }

        /// <summary>Everyone is aboard: her time counts from now.</summary>
        internal static void CastOff(ZDO z)
        {
            if (!Boarding(z)) return;
            long now = Orders.Now, takes = Math.Max(0L, z.GetLong(K_End, 0L) - z.GetLong(K_At, 0L));
            z.Set(K_Board, 0L);
            z.Set(K_At, now);
            z.Set(K_Along, 0f);
            z.Set(K_End, now + takes);
        }

        /// <summary>Called home on the way there: about, and back the way she came.</summary>
        internal static void Turn(ZDO z)
        {
            SeaLine line = LineOf(z);
            if (Purpose(z) != Out || line == null) return;
            Vector3 at = z.GetPosition();
            float gone = Boarding(z) ? 0f : line.Along(at.x, at.z, Clock(z, line), 1000f, 1000f), length = line.Length;
            z.Set(K_Board, 0L);
            z.Set(K_Rev, true);
            Start(z, Home, Orders.Now, Orders.Now + TripOrders.Ticks(gone / (CartRoad.IsCart(z) ? TripPlanRules.CartSpeed : TripPlanRules.SeaSpeed)));
            z.Set(K_Along, length - gone);
        }

        /// <summary>No way by sea on her: her next trip isn't seen.</summary>
        public static void NoWay(ZDO z) { z.Set(K_Board, 0L); z.Set(K_WayId, 0L); z.Set(K_Voy, None); }

        // ---------- which ship ----------

        private static readonly List<ZDO> s_ships = new List<ZDO>(); // on the server: under way, or out at a camp

        /// <summary>On the server: every ship under way or out.</summary>
        internal static IEnumerable<ZDO> AtSea => s_ships;

        private const string NoticeRpc = "VLG_Voyage";

        private static void Notice(ZDO z)
        {
            if (Net.IsServer) { Add(z); return; }
            if (ZRoutedRpc.instance != null) ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.instance.GetServerPeerID(), NoticeRpc, z.m_uid);
        }

        private static void Add(ZDO z) { if (z != null && z.IsValid() && !s_ships.Contains(z)) s_ships.Add(z); }

        /// <summary>From the server's own look over every ship.</summary>
        internal static void Seen(ZDO z) { if (z != null && z.IsValid() && (Under(z) || (z.GetBool(Expedition.K_VehAway, false) && HasWay(z)))) Add(z); }

        /// <summary>The ship this trip goes with, as far as this game knows; null when there's none.</summary>
        public static ZDO ShipOf(ZDO villager)
        {
            long id = TripStamp.IdOf(villager);
            if (id == 0L) return null;
            for (int i = 0; i < s_ships.Count; i++) if (s_ships[i].IsValid() && TripStamp.IdOf(s_ships[i]) == id) return s_ships[i];
            Ship s = Loaded(id);
            return s != null ? ShipCourse.ZdoOf(s) : CartRoad.ZdoOf(CartRoad.Loaded(id));
        }

        /// <summary>Bringing a ship: long enough ago that every game knows she's under way (the id is the server's own clock).</summary>
        public static bool ErrandBegun(ZDO v) => DateTime.UtcNow.Ticks - TripStamp.IdOf(v) > 15L * TimeSpan.TicksPerSecond;

        /// <summary>This villager's ship has brought them home, or never left the dock with a way of her own.</summary>
        public static bool InDock(ZDO v, ZDO ship) => ship != null && TripStamp.IdOf(v) != 0L && TripStamp.IdOf(ship) == TripStamp.IdOf(v) && !Under(ship) && !ship.GetBool(Expedition.K_VehAway, false);

        private static Ship Loaded(long trip)
        {
            foreach (IMonoUpdater u in Ship.Instances)
                if (u is Ship ship && ship && TripStamp.IdOf(ShipCourse.ZdoOf(ship)) == trip) return ship;
            return null;
        }

        /// <summary>Run by a game that has her loaded, this one included: that game sails her, not the clock.</summary>
        private static bool Run(ZDO z) => Net.RunsThere(z) || (z.IsOwner() && Net.Find(z.m_uid) != null);

        // ---------- the server ----------

        private static float s_at;

        public static void ServerTick()
        {
            if (!Net.IsServer || ZDOMan.instance == null || Time.time < s_at) return;
            s_at = Time.time + 2f;
            for (int i = s_ships.Count - 1; i >= 0; i--)
            {
                ZDO z = s_ships[i];
                if (!z.IsValid() || (!Under(z) && !(z.GetBool(Expedition.K_VehAway, false) && HasWay(z)))) { s_ships.RemoveAt(i); continue; }
                if (Run(z)) continue;
                try { ByClock(z); }
                catch (Exception e) { VLog.Once("voyage-clock", "Villagers: a ship under way couldn't be moved: " + e); }
            }
            Crew();
            TellPins();
        }

        private static void ByClock(ZDO z)
        {
            z.SetOwner(Net.MyUid);
            if (!Under(z)) HomeWhenDue(z, null);
            if (Under(z))
            {
                CastOff(z); // nobody near to see them board
                SeaLine line = LineOf(z);
                if (line == null || Orders.Now >= z.GetLong(K_End, 0L))
                {
                    if (line != null) Put(z, line, line.Length);
                    if (Purpose(z) == Home || Purpose(z) == Back) ShipBerth.Settle(z, line);
                    Arrive(z, null);
                }
                else
                {
                    Put(z, line, Clock(z, line));
                    z.Set(ZDOVars.s_forward, HelmRules.Half);
                    z.Set(ZDOVars.s_rudder, 0f);
                }
            }
            z.SetOwner(0L);
        }

        private static void Put(ZDO z, SeaLine line, float along)
        {
            line.Spot(along, out float x, out float zz, out float heading);
            Vector3 at = new Vector3(x, CartRoad.IsCart(z) ? CartRoad.Ground(x, zz, z.GetPosition().y) + CartHitch.Lift : ShipFloat.Calm, zz);
            Quaternion rot = Quaternion.Euler(0f, heading, 0f);
            if (Net.Find<Ship>(z.m_uid) is Ship here && here) ShipFloat.Lie(here, x, zz, heading, out at, out rot);
            z.SetPosition(at);
            z.SetRotation(rot);
        }

        /// <summary>The work is done: she sets sail for home. Seen by a player she takes the time it takes; else the clock counts from when she should have left.</summary>
        internal static void HomeWhenDue(ZDO z, Ship ship, bool seen = false)
        {
            if (!z.GetBool(Expedition.K_VehAway, false) || !HasWay(z)) return;
            if (CargoRun.Carries(z)) // her hold first
            {
                if (!CargoRun.Settled(z, ship)) return;
                if (CargoRun.AtHome(z)) { Moored(z, ship); return; }
            }
            TripStamp t = TripStamp.Read(z);
            if (t != null && Orders.Now < t.To) return;
            long travel = TripOrders.Ticks(t != null ? t.OneWay : 60f), at = ship != null || seen || t == null ? Orders.Now : t.To;
            z.Set(K_Rev, true);
            Start(z, Home, at, Math.Max(t != null ? t.BackAt : 0L, at + travel));
        }

        /// <summary>There. On the game that runs her, or the server when nobody does.</summary>
        internal static void Arrive(ZDO z, Ship ship)
        {
            int what = Purpose(z);
            z.Set(K_Voy, None);
            ShipSteering.Publish(z, HelmRules.Stop, 0f);
            if (ship != null) { ship.m_speed = Ship.Speed.Stop; ship.m_rudderValue = 0f; }
            if (what == Home || what == Back)
            {
                Vector3 at = z.GetVec3(Expedition.K_VehHome, z.GetPosition());
                Quaternion rot = Quaternion.Euler(0f, z.GetVec3(Expedition.K_VehRot, Vector3.zero).y, 0f);
                if (ship != null) ShipFloat.Lie(ship, at.x, at.z, rot.eulerAngles.y, out at, out rot);
                else if (!CartRoad.IsCart(z)) at.y = ShipFloat.Calm;
                z.SetPosition(at);
                z.SetRotation(rot);
                if (ship != null) { ship.transform.position = at; ship.transform.rotation = rot; }
                if (CargoRun.Unloads(z)) // home, and out until her hold is empty
                {
                    if (ship != null) { s_runs.Remove(ship.GetInstanceID()); if (ship.m_body != null) Free(ship.m_body, true); }
                    return;
                }
                Moored(z, ship);
            }
            if (what == Out && CargoRun.Carries(z)) CargoRun.Arrived(z);
            if (what == Fetch)
            {
                z.Set(K_Lent, For(z));
                z.Set(K_WayId, 0L);
                Net.Tell(For(z), "Your ship is here", true);
            }
            if (what == Back) Net.Tell(For(z), "Your ship is back at her dock", false);
            if (ship != null) s_runs.Remove(ship.GetInstanceID());
            Rigidbody rb = ship != null ? ship.m_body : null;
            if (rb != null) Free(rb, what == Out);
        }

        /// <summary>At her own dock, free for the next trip.</summary>
        private static void Moored(ZDO z, Ship ship)
        {
            z.Set(Expedition.K_VehAway, false);
            z.Set(Expedition.K_VehBack, 0L);
            z.Set(Expedition.K_CrewCamp, Vector3.zero);
            z.Set(Expedition.K_CrewBack, 0L);
            z.Set(K_Lent, 0L);
            z.Set(K_WayId, 0L);
            if (CargoRun.Carries(z)) Net.Tell(For(z), CargoRun.What(z) == CargoRun.Fishing ? "Your fishing boat is back" : CargoRun.What(z) == CargoRun.Trade ? $"Your trade ship is back from {CargoRun.To(z)}" : "Your cargo ship is back at her dock", false);
            CargoRun.Clear(z);
            if (ship != null && ship.m_body != null) Free(ship.m_body, false);
        }

        internal static void Free(Rigidbody rb, bool hold)
        {
            if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            if (rb.isKinematic != hold) rb.isKinematic = hold;
            // where another game runs it, it follows as something held, too: else the game sets speeds on it at every step
            if (rb.GetComponent<ZSyncTransform>() is ZSyncTransform sync && sync) sync.m_isKinematicBody = hold;
        }

        /// <summary>A player takes her over on the way: she's theirs from here, and whoever sailed her goes home.</summary>
        private static void TakenOver(ZDO z, Ship ship)
        {
            z.Set(K_Voy, None);
            z.Set(K_WayId, 0L);
            z.Set(K_Lent, For(z));
            s_runs.Remove(ship.GetInstanceID());
            Free(ship.m_body, false);
        }

        // ---------- the people aboard ----------

        private static readonly List<ZDO> s_crew = new List<ZDO>();

        /// <summary>On the server: whoever is out and run by nobody is where they should be: aboard while she sails, else at the camp.</summary>
        private static void Crew()
        {
            List<ZDO> all = Ownership.AllVillagers;
            if (all == null) return;
            s_crew.Clear();
            foreach (ZDO v in all)
                if (v != null && v.IsValid() && v.GetInt(Expedition.K_State, Expedition.Home) == Expedition.Away && TripStamp.IdOf(v) != 0L && !Run(v)) s_crew.Add(v);
            foreach (ZDO v in s_crew)
            {
                ZDO ship = ShipOf(v);
                Vector3 to;
                bool aboard = ship != null && (Under(ship) || CargoRun.Lies(ship));
                if (aboard) to = ship.GetPosition() + Vector3.up;
                else if (v.GetBool(K_Errand, false) || InDock(v, ship)) continue; // the server brings them home next
                else to = v.GetVec3(Expedition.K_Camp, v.GetPosition());
                if (Geo.FlatDist(v.GetPosition(), to) > (aboard ? 3f : Expedition.CampReach)) Move(v, to);
            }
        }

        /// <summary>Someone nobody runs, and their pack, to another place.</summary>
        private static void Move(ZDO v, Vector3 to)
        {
            Vector2 r = UnityEngine.Random.insideUnitCircle * 2f;
            to += new Vector3(r.x, 0.2f, r.y);
            v.SetOwner(Net.MyUid);
            v.SetPosition(to);
            v.SetOwner(0L);
            Expedition.MovePack(v, to);
        }

        internal static readonly int K_Errand = "vlg_voy_errand".GetStableHashCode(); // on a villager away: only bringing a ship

        /// <summary>For the brain: out on a trip, with the ship under way (or fishing, or at a trader's) and loaded here.</summary>
        public static bool Aboard(Villager v, out Ship ship)
        {
            ship = null;
            long id = Expedition.IsAway(v) ? TripStamp.IdOf(v.Zdo) : 0L;
            if (id == 0L) return false;
            ship = Loaded(id);
            return ship != null && (Under(ShipCourse.ZdoOf(ship)) || CargoRun.Lies(ShipCourse.ZdoOf(ship)));
        }

        /// <summary>For the brain: she lies at the dock for them, and they aren't aboard yet.</summary>
        public static bool ToBoard(Villager v, out Ship ship) =>
            Aboard(v, out ship) && Boarding(ShipCourse.ZdoOf(ship)) && v.Zdo.GetLong(DockWork.K_Deck, 0L) != TripStamp.IdOf(v.Zdo);

        /// <summary>From the brain: on foot to the ship, then aboard.</summary>
        public static void BoardTick(Villager v, Ship ship, float dt)
        {
            if (DockWork.Board(v, ship, dt)) RideTick(v, ship);
        }

        /// <summary>Their place in the crew: the captain first, guards last.</summary>
        internal static int PlaceOf(Villager v)
        {
            long id = TripStamp.IdOf(v.Zdo);
            bool guard = v.Zdo.GetBool(Expedition.K_Escort, false) && !v.Zdo.GetBool(K_Errand, false);
            int n = 0;
            foreach (Villager o in Villager.Instances)
            {
                if (!o || o == v || !o.IsValid || TripStamp.IdOf(o.Zdo) != id || !Expedition.IsAway(o)) continue;
                bool g = o.Zdo.GetBool(Expedition.K_Escort, false) && !o.Zdo.GetBool(K_Errand, false);
                if (g != guard ? guard : o.Zdo.m_uid.CompareTo(v.Zdo.m_uid) < 0) n++;
            }
            return n;
        }

        /// <summary>From the brain, on the game that runs them: at the rudder, or in a seat or on the deck.</summary>
        public static void RideTick(Villager v, Ship ship)
        {
            int at = PlaceOf(v);
            v.StopMoving();
            long trip = TripStamp.IdOf(v.Zdo);
            if (v.Zdo.GetLong(DockWork.K_Deck, 0L) != trip) v.Zdo.Set(DockWork.K_Deck, trip);
            ShipControlls helm = ship.m_shipControlls;
            int what = Purpose(ShipCourse.ZdoOf(ship));
            bool cargo = CargoRun.Carries(ShipCourse.ZdoOf(ship));
            int on = CargoRun.What(ShipCourse.ZdoOf(ship));
            if (what == None) v.SetStatus(on == CargoRun.Fishing ? "fishing from the boat" : "trading ashore");
            string where = what == Out ? on == CargoRun.Fishing ? "sailing out to fish" : on == CargoRun.Trade ? "sailing to a trader" : cargo ? "sailing with goods" : "sailing to the work camp" : what == Home ? cargo ? "sailing home" : "sailing home from the work camp" : what == Fetch ? "bringing a ship" : "taking a ship back to her dock";
            if (what != None) v.SetStatus(at == 0 ? "at the helm, " + where : where);
            if (at == 0 && helm != null && helm.m_attachPoint != null && !ShipCourse.PlayerSteers(ship)
                && v.m_pose.HoldSeat(helm, helm.m_attachPoint, helm.m_attachAnimation, helm.m_detachOffset, ship)) return;
            List<ShipSeats.Seat> seats = ShipSeats.For(ship);
            if (seats.Count == 0) return;
            int first = Mathf.Max(0, at - 1);
            ShipSeats.Seat now = seats.FirstOrDefault(s => v.m_pose.Active && v.m_pose.On == s.On);
            if (now != null && v.m_pose.HoldSeat(now.On, now.Point, now.Anim, now.Detach, ship)) return;
            for (int i = 0; i < seats.Count; i++)
            {
                ShipSeats.Seat s = seats[(first + i) % seats.Count];
                if (v.m_pose.HoldSeat(s.On, s.Point, s.Anim, s.Detach, ship)) return;
            }
        }

        private static readonly Dictionary<ZDOID, float> s_lost = new Dictionary<ZDOID, float>();

        /// <summary>From the brain while they're out and not under way: true when they're nowhere near the camp yet and go there now.</summary>
        public static bool Landing(Villager v, float dt)
        {
            ZDO z = v.Zdo;
            if (TripStamp.IdOf(z) == 0L) return false;
            ZDO at = ShipOf(z);
            if (at != null && (Under(at) || CargoRun.Lies(at))) // she sails, and isn't loaded here (yet): they stay with her
            {
                v.StopMoving();
                if (!Boarding(at) && Geo.FlatDist(v.transform.position, at.GetPosition()) > 15f) Expedition.PutAt(v, at.GetPosition() + Vector3.up);
                return true;
            }
            if (z.GetBool(K_Errand, false) || InDock(z, at))
            {
                bool unloads = at != null && at.GetBool(Expedition.K_VehAway, false);
                if (unloads && CargoRun.AtHome(at) && Loaded(TripStamp.IdOf(z)) is Ship home && home) { DockWork.UnloadTick(v, home, dt); return true; }
                v.StopMoving();
                v.SetStatus(unloads ? "unloading the ship" : "home from the sea");
                return true;
            }
            Vector3 camp = z.GetVec3(Expedition.K_Camp, v.transform.position);
            if (Geo.FlatDist(v.transform.position, camp) <= Expedition.CampReach) { s_lost.Remove(z.m_uid); return false; }
            v.StopMoving();
            // the ship may only be a moment behind them in loading
            if (ShipOf(z) == null)
            {
                if (!s_lost.TryGetValue(z.m_uid, out float since)) s_lost[z.m_uid] = since = Time.time;
                if (Time.time - since < 8f) return true;
            }
            s_lost.Remove(z.m_uid);
            v.m_pose.Release(false);
            Expedition.PutAt(v, camp + new Vector3(UnityEngine.Random.Range(-3f, 3f), 0.3f, UnityEngine.Random.Range(-3f, 3f)));
            return true;
        }

        // ---------- sailing her for real ----------

        private class Sailing
        {
            public Ship Ship;
            public long Way;
            public bool Rev;
            public float Along, Speed;
            public float GlideTo = -1f, GlideFor = 60f; // gliding till this far along; the next time as far as this
            public bool Berthing;
            public RouteFollower Follow;
            public Lookout Lookout = new Lookout();
            public float Was = float.NaN, Turning, Rudder;
            public int Sail;
            public float LookAt, NoteAt, Best = float.MaxValue, BestAt, WaitFrom = -1f;
        }

        private static readonly Dictionary<int, Sailing> s_runs = new Dictionary<int, Sailing>();
        private static Ship s_steered; // the ship in its physics step now, to be taken as steered

        [HarmonyPatch(typeof(Ship), nameof(Ship.CustomFixedUpdate))]
        private static class Ship_CustomFixedUpdate_Voyage_Patch
        {
            private static float s_level;
            private static Ship s_held;

            private static void Prefix(Ship __instance, out bool __state)
            {
                __state = false;
                s_held = null;
                ZDO z = ShipCourse.ZdoOf(__instance);
                if (z == null || !z.IsOwner()) return;
                if (Under(z))
                    try { __state = Drive(__instance, z, Time.fixedDeltaTime); }
                    catch (Exception e) { VLog.Once("voyage-sail", "Villagers: sailing a ship under way failed: " + e); }
                else if (z.GetBool(Expedition.K_VehAway, false) && HasWay(z)) Rest(__instance);
                if (__instance.m_body == null || !__instance.m_body.isKinematic) return;
                // held: the water doesn't push her (so high above it, the game leaves a ship alone)
                s_held = __instance;
                s_level = __instance.m_disableLevel;
                __instance.m_disableLevel = float.MinValue;
            }

            private static void Finalizer(Ship __instance, bool __state)
            {
                s_steered = null;
                if (s_held != null) { s_held.m_disableLevel = s_level; s_held = null; }
                if (__state && __instance != null) __instance.m_players.Remove(Player.m_localPlayer);
            }
        }

        [HarmonyPatch(typeof(Ship), nameof(Ship.HaveControllingPlayer))]
        private static class Ship_HaveControllingPlayer_Voyage_Patch
        {
            private static void Postfix(Ship __instance, ref bool __result) { if (s_steered != null && __instance == s_steered) __result = true; }
        }

        /// <summary>One physics step on the game that runs her. True: a player was put on her list, for this step only.</summary>
        private static bool Drive(Ship ship, ZDO z, float dt)
        {
            SeaLine line = LineOf(z);
            if (line == null) { Arrive(z, ship); return false; }
            if (Boarding(z))
            {
                if (!DockWork.AllAboard(z)) return false; // moored till then, as any ship is
                CastOff(z);
            }
            int what = Purpose(z), id = ship.GetInstanceID();
            long way = z.GetLong(K_WayId, 0L);
            bool rev = z.GetBool(K_Rev, false);
            Vector3 here = ship.transform.position;
            if (!s_runs.TryGetValue(id, out Sailing r) || r.Ship != ship || r.Way != way || r.Rev != rev)
            {
                if (s_runs.Count > 50) s_runs.Clear();
                s_runs[id] = r = new Sailing { Ship = ship, Way = way, Rev = rev, BestAt = Time.time, Sail = HelmRules.Row };
                r.Along = line.Along(here.x, here.z, z.GetFloat(K_Along, 0f), 100f, 1000f);
                if (r.Along > 60f && line.Length - r.Along > 60f && !ship.m_body.isKinematic) // out of the clock's hands: already sailing
                    ship.m_body.linearVelocity = Flat(ship.transform.forward) * TripPlanRules.SeaSpeed;
                r.Speed = r.Along > 60f ? 4f : 0f;
                if (r.Along < 35f && what != Home) r.GlideTo = 35f; // clear of the dock first
                if (r.Along > 35f) // just taken over from the clock: on the water from the first step
                {
                    ShipFloat.Lie(ship, here.x, here.z, ship.transform.eulerAngles.y, out Vector3 lies, out _);
                    ship.transform.position = here = lies;
                }
            }
            if (ShipCourse.PlayerSteers(ship) && (what == Fetch || what == Back)) { TakenOver(z, ship); return false; }
            r.Along = line.Along(here.x, here.z, r.Along);
            float left = line.Length - r.Along;
            Note(r, z, left);

            bool berth = what == Home || what == Back;
            if (berth && !r.Berthing && left < 70f && (r.WaitFrom < 0f || Time.time - r.WaitFrom < 60f) && s_runs.Values.Any(o => o != r && o.Berthing && o.Ship && Geo.FlatDist(o.Ship.transform.position, here) < 70f))
            {
                if (r.WaitFrom < 0f) r.WaitFrom = Time.time;
                Wait(r, z, dt); // one at a time to the dock
                return Lend(ship, z);
            }
            if (berth && !r.Berthing && left < 45f) { r.Berthing = true; ShipBerth.Settle(z, line); }
            if (r.Berthing) { Berth(r, z, dt); return Lend(ship, z); }
            if (left < 20f) { Arrive(z, ship); return false; }
            if (Player.m_localPlayer == null || r.Along < r.GlideTo) { Glide(r, z, line, dt); return Lend(ship, z); }
            Helm(r, z, line, dt);
            return Lend(ship, z);
        }

        /// <summary>For this step she counts as steered, with someone aboard: the game stops a ship that isn't.</summary>
        private static bool Lend(Ship ship, ZDO z)
        {
            if (Player.m_localPlayer == null || !Under(z)) return false;
            s_steered = ship;
            if (ship.m_players.Count > 0) return false;
            ship.m_players.Add(Player.m_localPlayer);
            return true;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward; }

        /// <summary>Once a second, how far she is, for whoever has her next. Behind time, she's given the time it takes.</summary>
        private static void Note(Sailing r, ZDO z, float left)
        {
            if (Time.time < r.NoteAt) return;
            r.NoteAt = Time.time + 1f;
            NoteTime(z, r.Along, left, TripPlanRules.SeaSpeed);
        }

        internal static void NoteTime(ZDO z, float along, float left, float speed)
        {
            long now = Orders.Now, least = now + TripOrders.Ticks(left / (speed * 1.5f));
            z.Set(K_Along, along);
            z.Set(K_At, now);
            if (z.GetLong(K_End, 0L) < least) z.Set(K_End, now + TripOrders.Ticks(left / speed));
        }

        /// <summary>Along the way without the water's say: past what she can't sail round, and on a server, which has no wind for her.</summary>
        private static void Glide(Sailing r, ZDO z, SeaLine line, float dt)
        {
            Ship ship = r.Ship;
            if (!ship.m_body.isKinematic) Free(ship.m_body, true);
            r.Speed = Mathf.MoveTowards(r.Speed, 5f, 1.2f * dt);
            line.Spot(Mathf.Min(line.Length, r.Along + Mathf.Max(1f, r.Speed)), out float x, out float zz, out float heading);
            Transform t = ship.transform;
            Vector3 to = Vector3.MoveTowards(t.position, new Vector3(x, t.position.y, zz), (r.Speed + 0.5f) * dt);
            ShipFloat.Move(ship, to.x, to.z, Mathf.MoveTowardsAngle(t.eulerAngles.y, heading, 30f * dt), dt);
            r.Follow = null;
            r.Was = float.NaN;
            r.Best = float.MaxValue;
            r.BestAt = Time.time;
            r.Sail = HelmRules.Half;
            Show(ship, z, HelmRules.Half, 0f);
        }

        /// <summary>Held where she lies: she rides the waves there.</summary>
        private static void Rest(Ship ship)
        {
            if (ship.m_body == null || !ship.m_body.isKinematic) return;
            Transform t = ship.transform;
            ShipFloat.Move(ship, t.position.x, t.position.z, t.eulerAngles.y, Time.fixedDeltaTime);
        }

        /// <summary>Off the dock while another ship goes in.</summary>
        private static void Wait(Sailing r, ZDO z, float dt)
        {
            Ship ship = r.Ship;
            if (!ship.m_body.isKinematic) { r.Speed = Mathf.Clamp(ship.m_body.linearVelocity.magnitude, 0f, 5f); Free(ship.m_body, true); }
            r.Speed = Mathf.MoveTowards(r.Speed, 0f, 1.5f * dt);
            Vector3 to = ship.transform.position + Flat(ship.transform.forward) * r.Speed * dt;
            ShipFloat.Move(ship, to.x, to.z, ship.transform.eulerAngles.y, dt);
            r.Follow = null;
            r.BestAt = Time.time;
            Show(ship, z, HelmRules.Stop, 0f);
        }

        /// <summary>The last stretch, to the very spot she lay at, or the free one beside it.</summary>
        private static void Berth(Sailing r, ZDO z, float dt)
        {
            Ship ship = r.Ship;
            if (!ship.m_body.isKinematic) { r.Speed = Mathf.Clamp(ship.m_body.linearVelocity.magnitude, 0.5f, 4f); Free(ship.m_body, true); }
            Transform t = ship.transform;
            Vector3 to = z.GetVec3(Expedition.K_VehHome, t.position), way = to - t.position;
            float dist = new Vector2(way.x, way.z).magnitude;
            float rest = z.GetVec3(Expedition.K_VehRot, Vector3.zero).y;
            r.Speed = Mathf.MoveTowards(r.Speed, Mathf.Clamp(dist * 0.25f, 0.4f, 4f), 1.5f * dt);
            Vector3 next = Vector3.MoveTowards(t.position, new Vector3(to.x, t.position.y, to.z), r.Speed * dt);
            ShipFloat.Move(ship, next.x, next.z, Mathf.MoveTowardsAngle(t.eulerAngles.y, dist < 14f ? rest : ShipCourse.Heading(Flat(way)), 25f * dt), dt);
            Show(ship, z, HelmRules.Row, 0f);
            if (dist < 0.3f && Mathf.Abs(Mathf.DeltaAngle(t.eulerAngles.y, rest)) < 4f) Arrive(z, ship);
        }

        private static void Show(Ship ship, ZDO z, int sail, float rudder)
        {
            ship.m_speed = (Ship.Speed)sail;
            ship.m_rudderValue = rudder;
            ShipSteering.Publish(z, sail, rudder);
        }

        /// <summary>By sail and oar, as a companion at the helm does it (ShipSteering).</summary>
        private static void Helm(Sailing r, ZDO z, SeaLine line, float dt)
        {
            Ship ship = r.Ship;
            if (ship.m_body.isKinematic) { ship.m_body.isKinematic = false; ship.m_body.linearVelocity = Flat(ship.transform.forward) * r.Speed; }
            Vector3 here = ship.transform.position, fwd = Flat(ship.transform.forward), vel = ship.m_body.linearVelocity;
            if (r.Follow == null) r.Follow = new RouteFollower(Rest(line, r.Along, here));
            float speed = vel.x * fwd.x + vel.z * fwd.z, bow = ShipCourse.Heading(fwd);
            r.Speed = Mathf.Max(0f, speed);
            float want = r.Follow.Heading(here.x, here.z, r.Speed);
            if (!float.IsNaN(r.Was) && dt > 0f) r.Turning = Mathf.Lerp(r.Turning, HelmRules.Off(r.Was, bow) / dt, 0.2f);
            r.Was = bow;

            if (r.Follow.Left < r.Best - 10f) { r.Best = r.Follow.Left; r.BestAt = Time.time; }
            bool stuck = Time.time - r.BestAt > 45f;
            if (!stuck && Time.time >= r.LookAt)
            {
                r.LookAt = Time.time + 0.25f;
                stuck = !r.Lookout.Look(Time.time, want, bow, speed, r.Follow.Left, Time.time - r.BestAt, (d, far) => ShipSteering.Room(ship, d, far, out _));
            }
            if (stuck)
            {
                r.GlideTo = r.Along + r.GlideFor;
                r.GlideFor = Mathf.Min(400f, r.GlideFor * 2f);
                r.Lookout = new Lookout();
                r.Speed = Mathf.Min(r.Speed, 2f);
                return;
            }
            float off = HelmRules.Off(bow, float.IsNaN(r.Lookout.Way) ? want : r.Lookout.Way);
            int most = r.Lookout.Most(r.Follow.Most(HelmRules.Full), speed);
            bool astern = Time.time < r.Lookout.BackUntil;
            r.Sail = astern ? CourseRules.Back : CourseRules.Sail(most, ship.GetWindAngleFactor(), r.Sail, off, speed);
            r.Rudder = astern && speed < 1f ? HelmRules.Rudder(0f, 0f, r.Rudder, dt) : HelmRules.Rudder(off, r.Turning, r.Rudder, dt);
            Show(ship, z, r.Sail, r.Rudder);
        }

        /// <summary>What's left of the way, from where she is.</summary>
        private static List<SeaPoint> Rest(SeaLine line, float along, Vector3 here)
        {
            var p = new List<SeaPoint> { new SeaPoint(here.x, here.z) };
            float at = 0f;
            for (int i = 1; i < line.Points.Count; i++)
            {
                at += line.Points[i - 1].To(line.Points[i]);
                if (at > along + 8f || i == line.Points.Count - 1) p.Add(line.Points[i]);
            }
            return p;
        }

        // ---------- every game ----------

        private static float s_phaseAt;

        /// <summary>Every frame: ships in view that nobody runs, where the clock has them; and hands off the rudder of a crew's ship.</summary>
        public static void Tick()
        {
            bool phase = Time.time >= s_phaseAt;
            if (phase) s_phaseAt = Time.time + 1f;
            foreach (IMonoUpdater u in Ship.Instances)
            {
                if (!(u is Ship ship) || !ship) continue;
                ZDO z = ShipCourse.ZdoOf(ship);
                if (z == null) continue;
                if (!Under(z))
                {
                    if (phase && z.IsOwner() && HasWay(z)) HomeWhenDue(z, ship);
                    if (!z.HasOwner() && HasWay(z) && z.GetBool(Expedition.K_VehAway, false)) // lying out there in view, on the waves
                    {
                        Vector3 lies = z.GetPosition();
                        ShipFloat.Lie(ship, lies.x, lies.z, z.GetRotation().eulerAngles.y, out lies, out Quaternion tilt);
                        z.SetPosition(lies);
                        z.SetRotation(tilt);
                        Ride(ship, z);
                    }
                    continue;
                }
                if (z.HasOwner() || Boarding(z)) continue;
                SeaLine line = LineOf(z);
                if (line == null) continue;
                Put(z, line, Clock(z, line));
                Ride(ship, z);
            }
            Player p = Player.m_localPlayer;
            if (p != null && p.GetDoodadController() is ShipControlls c && c != null && c.m_ship != null)
            {
                int what = Purpose(ShipCourse.ZdoOf(c.m_ship));
                if (what == Out || what == Home) { p.StopDoodadControl(); p.Message(MessageHud.MessageType.Center, "Her crew has the helm"); }
            }
        }

        /// <summary>Whoever is aboard a ship in view that nobody runs, in their places.</summary>
        private static void Ride(Ship ship, ZDO z)
        {
            long trip = TripStamp.IdOf(z);
            foreach (Villager v in Villager.Instances)
            {
                if (!v || !v.IsValid || v.Zdo.HasOwner() || TripStamp.IdOf(v.Zdo) != trip || !Expedition.IsAway(v)) continue;
                v.Zdo.SetPosition(Spot(ship, v));
                v.Zdo.SetRotation(ship.transform.rotation);
            }
        }

        private static Vector3 Spot(Ship ship, Villager v)
        {
            int at = PlaceOf(v);
            if (at == 0 && ship.m_shipControlls != null && ship.m_shipControlls.m_attachPoint != null) return ship.m_shipControlls.m_attachPoint.position;
            List<ShipSeats.Seat> seats = ShipSeats.For(ship);
            return seats.Count > 0 ? seats[Mathf.Max(0, at - 1) % seats.Count].Point.position : ship.transform.position + Vector3.up;
        }

        internal static void Register()
        {
            ZRoutedRpc.instance.Register<ZDOID>(NoticeRpc, (s, id) => { if (Net.IsServer && ZDOMan.instance != null) Add(ZDOMan.instance.GetZDO(id)); });
            ZRoutedRpc.instance.Register<string>(PinsRpc, (s, text) => { if (FromServer(s)) RPC_Pins(text); });
            ZRoutedRpc.instance.Register<long>(ListRpc, RPC_List);
            ZRoutedRpc.instance.Register<string>(TheseRpc, (s, text) => { if (FromServer(s)) RPC_These(text); });
            ZRoutedRpc.instance.Register<ZPackage>(AskRpc, RPC_Ask);
            ZRoutedRpc.instance.Register<ZPackage>(GoRpc, (s, pkg) => { if (FromServer(s)) RPC_Go(pkg); });
            CargoRun.Register();
        }

        internal static bool FromServer(long sender) => sender == Net.ServerUid || (Net.IsServer && sender == Net.MyUid);

        // ---------- on the map ----------

        private const string PinsRpc = "VLG_VoyagePins";
        private static float s_pinsAt;
        private static bool s_told;

        /// <summary>From the server: whose ships are under way, and where.</summary>
        private static void TellPins()
        {
            if (Time.time < s_pinsAt || ZRoutedRpc.instance == null) return;
            s_pinsAt = Time.time + 4f;
            CultureInfo ci = CultureInfo.InvariantCulture;
            long now = Orders.Now;
            string text = string.Join(";", s_ships.Where(z => z.IsValid() && (Under(z) || CargoRun.Lies(z))).Select(z =>
            {
                Vector3 p = z.GetPosition();
                long left = Under(z) ? Math.Max(0L, z.GetLong(K_End, 0L) - now) / TimeSpan.TicksPerSecond : CargoRun.HomeIn(z);
                return $"{For(z).ToString(ci)}|{p.x.ToString("0", ci)}|{p.z.ToString("0", ci)}|{(CargoRun.Carries(z) ? Cargo * (1 + CargoRun.What(z)) : 0) + Purpose(z)}|{left.ToString(ci)}|{(CartRoad.IsCart(z) ? 1 : 0)}";
            }));
            if (text.Length == 0 && !s_told) return;
            s_told = text.Length > 0;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, PinsRpc, text);
        }

        private static readonly List<Minimap.PinData> s_pins = new List<Minimap.PinData>();

        private static void ClearPins()
        {
            if (Minimap.instance != null) foreach (Minimap.PinData pin in s_pins) { try { Minimap.instance.RemovePin(pin); } catch { } }
            s_pins.Clear();
        }

        private static void RPC_Pins(string text)
        {
            Player me = Player.m_localPlayer;
            ClearPins();
            if (me == null || Minimap.instance == null) return;
            CultureInfo ci = CultureInfo.InvariantCulture;
            foreach (string row in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = row.Split('|');
                if (f.Length < 5 || !long.TryParse(f[0], NumberStyles.Integer, ci, out long who) || who != me.GetPlayerID()) continue;
                if (!float.TryParse(f[1], NumberStyles.Float, ci, out float x) || !float.TryParse(f[2], NumberStyles.Float, ci, out float z) || !int.TryParse(f[3], out int what) || !long.TryParse(f[4], NumberStyles.Integer, ci, out long left)) continue;
                const int fish = Cargo * (1 + CargoRun.Fishing), trade = Cargo * (1 + CargoRun.Trade);
                string name = what == fish + Out ? "Fishing boat" : what == fish ? "Fishing, home" : what == fish + Home ? "Fishing boat, going home"
                    : what == trade + Out ? "Trade ship" : what == trade ? "Trading, home" : what == trade + Home ? "Trade ship, going home" : what == Cargo + Out ? "Cargo ship" : what == Cargo + Home ? "Cargo ship, going home" : what == Out ? "To the camp" : what == Home ? "Home from the camp" : what == Fetch ? "Coming to you" : "Back to her dock";
                try
                {
                    Minimap.PinData pin = Minimap.instance.AddPin(new Vector3(x, 0f, z), Minimap.PinType.Icon3, $"{name}, {TripPlanRules.Time(left)}", false, false);
                    Sprite look = VillagerIcons.Find(f.Length > 5 && f[5] == "1" ? "piece:Cart" : "piece:Karve|piece:VikingShip");
                    if (look != null && pin != null) pin.m_icon = look;
                    s_pins.Add(pin);
                }
                catch (Exception e) { VLog.Once("voyage-pin", "Villagers: couldn't put a ship on the map: " + e.Message); return; }
            }
        }

        // ---------- bring a ship to me, send her home ----------

        private const string ListRpc = "VLG_ShipsList", TheseRpc = "VLG_ShipsThese", AskRpc = "VLG_ShipAsk", GoRpc = "VLG_ShipGo";
        public const int AtDock = 0, Lent = 1, Busy = 2;

        /// <summary>One of your ships, as the server told it.</summary>
        internal class Fleet { public ZDOID Id; public int Prefab, State; public Vector3 At, Dock; public string Name => ZNetScene.instance?.GetPrefab(Prefab)?.GetComponent<Piece>() is Piece p ? Localization.instance.Localize(p.m_name) : "Ship"; }

        public static bool FetchOn => VillagerConfig.BringShips.Value;
        public static List<Fleet> Yours = new List<Fleet>();
        public static bool Asked;       // the list has been asked for and hasn't come
        private static float s_lookAt;

        /// <summary>Asks the server which ships are yours to call, at most every 5 s.</summary>
        public static void AskList(Player p)
        {
            if (!FetchOn || p == null || ZRoutedRpc.instance == null || Time.time < s_lookAt) return;
            s_lookAt = Time.time + 5f;
            Asked = true;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.instance.GetServerPeerID(), ListRpc, p.GetPlayerID());
        }

        private static readonly ZdoScan s_signs = new ZdoScan(RoleSign.PrefabName, 30f);
        private static readonly int K_Role = "vlg_role".GetStableHashCode();
        private const float DockReach = 50f, HomeReach = 130f;

        /// <summary>On the server, every frame: the Docks of the world, and its settlements.</summary>
        internal static void ScanDocks() { if (FetchOn || CargoRun.Any) s_signs.Step(); CargoRun.ScanStones(); }

        internal static List<ZDO> Signs => s_signs.Last;

        private static IEnumerable<ZDO> Residents(long player, Vector3 dock)
        {
            foreach (ZDO v in Ownership.AllVillagers ?? new List<ZDO>())
                if (v != null && v.IsValid() && v.GetLong(Villager.K_Owner, 0L) == player && v.GetBool(Villager.K_HasHome, false)
                    && Geo.FlatDist(v.GetVec3(Villager.K_Home, Vector3.zero), dock) < HomeReach) yield return v;
        }

        /// <summary>The Dock of this player's this spot belongs to: one with a villager of theirs living by it.</summary>
        private static bool DockAt(long player, Vector3 ship, out Vector3 dock)
        {
            dock = Vector3.zero;
            float best = DockReach;
            foreach (ZDO s in s_signs.Last)
            {
                if (s == null || !s.IsValid() || s.GetInt(K_Role, 0) != (int)RoleSign.Role.Dock) continue;
                float d = Geo.FlatDist(s.GetPosition(), ship);
                if (d >= best || !Residents(player, s.GetPosition()).Any()) continue;
                best = d;
                dock = s.GetPosition();
            }
            return best < DockReach;
        }

        private static void RPC_List(long sender, long player)
        {
            if (!Net.IsServer || !FetchOn || !Net.SentBy(sender, player)) return;
            CultureInfo ci = CultureInfo.InvariantCulture;
            string V3(Vector3 v) => $"{v.x.ToString("0.#", ci)},{v.y.ToString("0.#", ci)},{v.z.ToString("0.#", ci)}";
            var rows = new List<string>();
            foreach (ZDO z in Expedition.EveryShip())
            {
                Vector3 at = z.GetPosition(), dock;
                int state;
                if (Under(z) || z.GetBool(Expedition.K_VehAway, false)) { if (For(z) != player) continue; state = Busy; dock = z.GetVec3(Expedition.K_VehHome, at); }
                else if (DockAt(player, at, out dock)) state = AtDock;
                else if (z.GetLong(K_Lent, 0L) == player) { state = Lent; dock = z.GetVec3(Expedition.K_VehHome, at); }
                else continue;
                rows.Add($"{z.m_uid.UserID.ToString(ci)}|{((long)z.m_uid.ID).ToString(ci)}|{z.GetPrefab().ToString(ci)}|{state}|{V3(at)}|{V3(dock)}");
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, TheseRpc, string.Join(";", rows));
        }

        private static void RPC_These(string text)
        {
            CultureInfo ci = CultureInfo.InvariantCulture;
            Vector3 V3(string s) { string[] f = s.Split(','); return new Vector3(float.Parse(f[0], ci), float.Parse(f[1], ci), float.Parse(f[2], ci)); }
            var list = new List<Fleet>();
            foreach (string row in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = row.Split('|');
                if (f.Length < 6) continue;
                try { list.Add(new Fleet { Id = new ZDOID(long.Parse(f[0], ci), (uint)long.Parse(f[1], ci)), Prefab = int.Parse(f[2], ci), State = int.Parse(f[3], ci), At = V3(f[4]), Dock = V3(f[5]) }); }
                catch (FormatException) { }
            }
            Yours = list;
            Asked = false;
        }

        /// <summary>Plans the way on this game, which has the map, and asks the server for the crew.</summary>
        public static void Call(Player p, Fleet f, bool home)
        {
            if (p == null || f == null) return;
            if (SeaChart.Busy) { p.Message(MessageHud.MessageType.Center, "Still looking at the map. Try again in a moment"); return; }
            bool ashlands = ZNetScene.instance.GetPrefab(f.Prefab)?.GetComponent<Ship>() is Ship s && s.m_ashlandsReady;
            Vector3 to = home ? f.Dock : p.transform.position;
            p.Message(MessageHud.MessageType.Center, "Looking for a way there...");
            if (!SeaChart.Plan(f.At, to, null, ashlands, plan => Planned(p, f, home, plan))) p.Message(MessageHud.MessageType.Center, "The map can't be read yet. Try again in a moment");
        }

        private static void Planned(Player p, Fleet f, bool home, SeaPlan plan)
        {
            if (p == null || p != Player.m_localPlayer) return;
            void Say(string t) => p.Message(MessageHud.MessageType.Center, t);
            string there = home ? "her dock" : "you";
            if (plan == null || plan.Answer == SeaAnswer.NoSea || plan.Route == null) { Say($"There's no way by water to {there}"); return; }
            if (plan.Answer != SeaAnswer.Route)
            {
                Say(plan.Answer == SeaAnswer.Fog || plan.Answer == SeaAnswer.Unexplored ? $"Unexplored water is in the way to {there}" : plan.Answer == SeaAnswer.Hot ? $"She would burn on the way to {there}" : $"There's no way by water to {there}");
                return;
            }
            if (plan.Short > (home ? 150f : 400f)) { Say(home ? "She can't get near her dock" : $"You're too far from the water: she'd stop {SeaTrip.Far(plan.Short)} from you"); return; }
            float far = new SeaLine(plan.Route).Length;
            if (far < 60f) { Say(home ? "She's as near her dock as she gets" : "She's already here"); return; }
            var pkg = new ZPackage();
            pkg.Write(p.GetPlayerID());
            pkg.Write(f.Id);
            pkg.Write(home ? Back : Fetch);
            pkg.Write(ShipCourse.Pack(plan.Route));
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.instance.GetServerPeerID(), AskRpc, pkg);
        }

        /// <summary>On the server: may she go, and who sails her?</summary>
        private static void RPC_Ask(long sender, ZPackage pkg)
        {
            if (!Net.IsServer || ZDOMan.instance == null) return;
            long player;
            ZDOID id;
            int what;
            byte[] way;
            try { player = pkg.ReadLong(); id = pkg.ReadZDOID(); what = pkg.ReadInt(); way = pkg.ReadByteArray(); }
            catch { return; }
            List<SeaPoint> route = ShipCourse.Unpack(way);
            if (!Net.SentBy(sender, player) || route == null || route.Count < 2 || (what != Fetch && what != Back)) return;
            void Say(string t) => Net.Tell(player, t, true);
            if (!FetchOn) { Say("Ships can't be called on this server"); return; }
            ZDO z = ZDOMan.instance.GetZDO(id);
            if (z == null || !z.IsValid() || !Expedition.IsShip(z.GetPrefab())) { Say("That ship is gone"); return; }
            if (Under(z) || z.GetBool(Expedition.K_VehAway, false)) { Say("She's under way already"); return; }
            if (Net.Find<Ship>(id) is Ship here && here && !here.CanBeRemoved()) { Say("Somebody is aboard her"); return; }
            Vector3 at = z.GetPosition(), dock;
            if (what == Fetch) { if (!DockAt(player, at, out dock)) { Say("She isn't at one of your Docks"); return; } }
            else if (z.GetLong(K_Lent, 0L) != player) { Say("She has no dock to go back to"); return; }
            else dock = z.GetVec3(Expedition.K_VehHome, at);
            if (new SeaPoint(at.x, at.z).To(route[0]) > 60f) { Say("She has moved. Try again"); return; }
            // any resident, a fisher first, then whoever lives nearest
            ZDO who = Residents(player, dock).Where(Can)
                .OrderBy(v => v.GetInt(Villager.K_Job, 0) == (int)Villager.JobType.Fisher ? 0 : 1).ThenBy(v => Geo.FlatDist(v.GetVec3(Villager.K_Home, dock), dock)).FirstOrDefault();
            if (who == null) { Say("Nobody by that dock is free to sail her"); return; }
            SeaLine line = new SeaLine(route);
            long trip = DateTime.UtcNow.Ticks, end = Orders.Now + TripOrders.Ticks(line.Length / TripPlanRules.SeaSpeed);
            var stamp = new TripStamp { Id = trip, From = end, To = end, BackAt = end };
            SendGo(id, new List<ZDOID> { who.m_uid }, what, way, player, end, stamp, new ZPackage());
            Say($"{who.GetString(Villager.K_Name, "A villager")} {(what == Fetch ? "brings her to you" : "takes her home")}: {SeaTrip.Far(line.Length)}, about {TripPlanRules.Time(line.Length / TripPlanRules.SeaSpeed)}");
        }

        /// <summary>From the server: off she goes. cargo: what CargoRun wants to know of it, else empty.</summary>
        internal static void SendGo(ZDOID ship, List<ZDOID> crew, int what, byte[] way, long player, long end, TripStamp stamp, ZPackage cargo)
        {
            var go = new ZPackage();
            go.Write(ship);
            go.Write(crew.Count);
            foreach (ZDOID who in crew) go.Write(who);
            go.Write(what);
            go.Write(way);
            go.Write(player);
            go.Write(end);
            go.Write(stamp.Pack());
            go.Write(cargo);
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, GoRpc, go);
        }

        /// <summary>Free to take a ship out.</summary>
        internal static bool Can(ZDO v) =>
            v.GetInt(Villager.K_Mode, 0) == (int)Villager.Mode.Work && v.GetInt(Expedition.K_State, Expedition.Home) == Expedition.Home
            && v.GetLong(KnockOut.K_DownAt, 0L) == 0L && !TripOrders.Ordered(v) && v.GetLong(TripOrders.K_RestTill, 0L) < Orders.Now;

        /// <summary>Whoever runs the ship, or the villager, writes it down; the server when nobody does.</summary>
        internal static bool Mine(ZDO z, out bool lend)
        {
            lend = false;
            if (z == null || !z.IsValid()) return false;
            if (z.IsOwner()) return true;
            if (!Net.IsServer || Net.RunsThere(z)) return false;
            z.SetOwner(Net.MyUid);
            return lend = true;
        }

        private static void RPC_Go(ZPackage pkg)
        {
            if (ZDOMan.instance == null) return;
            ZDOID shipId;
            var crew = new List<ZDOID>();
            int what;
            byte[] way;
            long player, end;
            TripStamp stamp;
            ZPackage cargo;
            try { shipId = pkg.ReadZDOID(); for (int n = pkg.ReadInt(); n > 0; n--) crew.Add(pkg.ReadZDOID()); what = pkg.ReadInt(); way = pkg.ReadByteArray(); player = pkg.ReadLong(); end = pkg.ReadLong(); stamp = TripStamp.Read(pkg.ReadPackage()); cargo = pkg.ReadPackage(); }
            catch { return; }
            if (stamp == null) return;
            ZDO z = ZDOMan.instance.GetZDO(shipId);
            if (Mine(z, out bool lend))
            {
                if (what == Fetch || what == Cargo)
                {
                    z.Set(Expedition.K_VehHome, z.GetPosition());
                    z.Set(Expedition.K_VehRot, z.GetRotation().eulerAngles);
                }
                stamp.Write(z);
                if (what == Cargo)
                {
                    z.Set(Expedition.K_VehAway, true);
                    z.Set(Expedition.K_VehBack, stamp.BackAt);
                }
                Begin(z, what == Cargo ? Out : what, way, player, end);
                if (what == Cargo) CargoRun.Begin(z, cargo);
                if (lend) z.SetOwner(0L);
            }
            Vector3 at = z != null && z.IsValid() ? z.GetPosition() : Vector3.zero;
            if (at == Vector3.zero) return;
            string say = what == Cargo ? CargoRun.What(z) == CargoRun.Fishing ? "Lines and bait aboard. Off we go!" : "All loaded. Off we go!" : what == Fetch ? "I'll bring the ship round." : "I'll take her home.";
            foreach (ZDOID id in crew) SetOff(ZDOMan.instance.GetZDO(id), id, at, stamp, id == crew[0] ? say : "");
        }

        /// <summary>One of her crew goes aboard, on the game that runs them.</summary>
        private static void SetOff(ZDO v, ZDOID id, Vector3 at, TripStamp stamp, string say)
        {
            if (!Mine(v, out bool lend)) return;
            stamp.Write(v);
            v.Set(K_Errand, true);
            v.Set(Expedition.K_Escort, true);  // brings nothing home
            v.Set(Expedition.K_DockAt, Vector3.zero);
            v.Set(Expedition.K_Camp, at);
            v.Set(Expedition.K_BackAt, stamp.BackAt);
            v.Set(Expedition.K_State, Expedition.Away);
            Villager here = Net.Find<Villager>(id);
            bool walks = here != null && !lend && Geo.FlatDist(here.transform.position, at) < DockWork.Near;
            v.Set(DockWork.K_Deck, walks ? 0L : stamp.Id);
            if (walks) { if (say.Length > 0) Speech.Say(here, say); here.LayDownWork(); Expedition.PutAt(here, here.transform.position); }
            else if (here != null && !lend) { here.LayDownWork(); Expedition.PutAt(here, at + Vector3.up); }
            else { v.SetPosition(at + Vector3.up); Expedition.MovePack(v, at); if (lend) v.SetOwner(0L); }
        }

    }
}
