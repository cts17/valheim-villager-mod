using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The crew at the dock, seen from start to end: they run to the ship from wherever they are, past the Storehouse when there
    /// are goods to take, and she waits for them. Home again they step ashore and run the hold's goods to the chests, a few
    /// stacks at a time. What they can't store goes to the stone as it does with nobody near (CargoRun).
    /// </summary>
    internal static class DockWork
    {
        internal static readonly int K_Deck = "vlg_voy_deck".GetStableHashCode(); // on a villager: aboard, on this trip
        private const string Tag = "vlg_cargo";  // on an item in their pack: from a ship's hold
        internal const float Near = 130f;        // from further off they don't run, they're put aboard
        internal const float BoardFor = 120f;    // she waits this long
        private const float HopAfter = 80f;      // on the way this long: something holds them

        private class Way
        {
            public long Trip; public float Since, Best = float.MaxValue, BestAt, EdgeAt, PauseTill;
            public bool Stored; public Vector3 Edge; public Container Store;
        }
        private static readonly Dictionary<ZDOID, Way> s_ways = new Dictionary<ZDOID, Way>();

        internal static void ResetWorld() { s_ways.Clear(); s_carry.Clear(); s_unload.Clear(); }

        /// <summary>How far they are from her side.</summary>
        internal static float FromHull(Ship ship, Vector3 at)
        {
            Vector3 p = ship.transform.InverseTransformPoint(at), half = (ship.m_floatCollider != null ? ship.m_floatCollider.size : new Vector3(3f, 1f, 8f)) / 2f;
            return new Vector2(Mathf.Max(0f, Mathf.Abs(p.x) - half.x), Mathf.Max(0f, Mathf.Abs(p.z) - half.z)).magnitude;
        }

        /// <summary>Where to step aboard or ashore: the edge of a Dock nearest her side. False with none within 25 m of her.</summary>
        internal static bool Edge(Ship ship, out Vector3 at)
        {
            at = ship.transform.position;
            float best = 25f;
            foreach (RoleSign sign in RoleSign.All)
            {
                if (!sign || !sign.IsValid || sign.CurrentRole != RoleSign.Role.Dock || Geo.FlatDist(sign.transform.position, ship.transform.position) > 90f) continue;
                foreach (FishSpots.Spot s in DockSigns.Spots(sign))
                {
                    float d = FromHull(ship, s.Stand);
                    if (d < best) { best = d; at = s.Stand; }
                }
            }
            return best < 25f;
        }

        /// <summary>From the brain, on the game that runs them: on the way to the ship. True once they may step aboard.</summary>
        internal static bool Board(Villager v, Ship ship, float dt)
        {
            ZDO z = ShipCourse.ZdoOf(ship);
            long trip = TripStamp.IdOf(z);
            Vector3 me = v.transform.position;
            if (!s_ways.TryGetValue(v.Zdo.m_uid, out Way w) || w.Trip != trip)
            {
                if (s_ways.Count > 100) s_ways.Clear();
                s_ways[v.Zdo.m_uid] = w = new Way { Trip = trip, Since = Time.time, BestAt = Time.time };
                w.Stored = !CargoRun.Carries(z);
                if (!w.Stored)
                    w.Store = Settlement.For(v.Center, v.Radius).ChestsIn(RoleSign.Role.Storehouse).Where(c => c).OrderBy(c => (c.transform.position - me).sqrMagnitude).FirstOrDefault();
                if (w.Store == null) w.Stored = true;
            }
            if (!w.Stored)
            {
                v.SetStatus("fetching goods for the ship");
                if (Time.time - w.Since > 35f) w.Stored = true; // she won't wait forever
                else if (w.PauseTill > 0f) { v.StopMoving(); v.m_ai.LookAt(w.Store ? w.Store.transform.position : me); w.Stored = Time.time > w.PauseTill; }
                else if (!w.Store) w.Stored = true;
                else if (ChestWalk.InReach(me, w.Store) || v.MoveTo(w.Store.transform.position, 2f, dt)) w.PauseTill = Time.time + 1.5f;
                w.BestAt = Time.time;
                return false;
            }
            v.SetStatus(CargoRun.Carries(z) ? "carrying goods to the ship" : "going aboard");
            if (Time.time >= w.EdgeAt)
            {
                w.EdgeAt = Time.time + 3f;
                if (!Edge(ship, out w.Edge)) { Vector3 dock = v.Zdo.GetVec3(Expedition.K_DockAt, Vector3.zero); if (dock != Vector3.zero) w.Edge = dock; }
            }
            float far = Geo.FlatDist(me, w.Edge), hull = FromHull(ship, me);
            if (far < w.Best - 1f) { w.Best = far; w.BestAt = Time.time; }
            if (hull < 1.5f || v.MoveTo(w.Edge, 1.2f, dt) || Time.time - w.Since > HopAfter || (Time.time - w.BestAt > 12f && hull < 20f)) { v.StopMoving(); return true; }
            return false;
        }

        /// <summary>Whether everyone on this trip is aboard, or she has waited long enough.</summary>
        internal static bool AllAboard(ZDO ship)
        {
            if (Orders.Now >= ship.GetLong(ShipVoyage.K_Board, 0L)) return true;
            TripStamp t = TripStamp.Read(ship);
            if (t == null) return true;
            int there = 0;
            foreach (Villager v in Villager.Instances)
                if (v && v.IsValid && TripStamp.IdOf(v.Zdo) == t.Id && v.Zdo.GetLong(K_Deck, 0L) == t.Id) there++;
            return there >= Mathf.Max(1, t.Crew + t.Guards);
        }

        // ---------- ashore ----------

        /// <summary>
        /// Someone home from a trip, on the game that runs them: from the deck onto the dock, or left where they stand when
        /// they're home already. otherwise: where the server would put them, when they're still far off.
        /// </summary>
        internal static Vector3 Ashore(Villager v, Vector3 otherwise)
        {
            Vector3 me = v.transform.position;
            foreach (IMonoUpdater u in Ship.Instances)
                if (u is Ship ship && ship && FromHull(ship, me) < 0.5f && Mathf.Abs(me.y - ship.transform.position.y) < 6f)
                    return Edge(ship, out Vector3 edge) && Geo.FlatDist(edge, v.HomePos) < Near + 60f ? edge + Vector3.up * 0.2f : otherwise;
            return Geo.FlatDist(me, v.HomePos) < Near && !v.m_humanoid.InWater() ? me : otherwise;
        }

        private class Carry { public Container Chest; public Vector3? Spot; public bool Looked; public float LookAt, Since; public bool Any; }
        private static readonly Dictionary<ZDOID, Carry> s_carry = new Dictionary<ZDOID, Carry>();

        private static Carry Of(Villager v)
        {
            if (s_carry.TryGetValue(v.Zdo.m_uid, out Carry c)) return c;
            if (s_carry.Count > 200) s_carry.Clear();
            return s_carry[v.Zdo.m_uid] = new Carry();
        }

        private static bool Tagged(ItemDrop.ItemData it) => it.m_customData != null && it.m_customData.ContainsKey(Tag);

        /// <summary>For the brain, at home: they still have goods from a ship to put away.</summary>
        internal static bool Carrying(Villager v)
        {
            if (v.CurrentMode != Villager.Mode.Work || Expedition.IsAway(v) || !v.HasHome) return false;
            Carry c = Of(v);
            if (Time.time < c.LookAt) return c.Any;
            c.LookAt = Time.time + 2f;
            return c.Any = v.PackReady && v.Pack.GetAllItems().Any(Tagged);
        }

        /// <summary>One step of putting them away. False when there's nothing (more) to put away.</summary>
        internal static bool PutAway(Villager v, float dt)
        {
            Carry c = Of(v);
            if (!v.PackReady) { v.StopMoving(); return true; }
            List<ItemDrop.ItemData> goods = v.Pack.GetAllItems().Where(Tagged).ToList();
            if (goods.Count == 0) { c.Any = false; c.Chest = null; return false; }
            c.Any = true;
            v.SetStatus("carrying in the goods");
            var mine = new HashSet<ItemDrop.ItemData>(goods);
            if (!c.Chest)
            {
                c.Chest = ChestUtil.FindChestWithRoom(v.Center, v.Radius, v.Pack, mine.Contains, v.transform.position, new[] { RoleSign.Role.Storehouse });
                c.Spot = null;
                c.Looked = false;
                c.Since = Time.time;
                if (!c.Chest) // no room anywhere: theirs to store like anything else once there is
                {
                    foreach (ItemDrop.ItemData it in goods) it.m_customData.Remove(Tag);
                    c.Any = false;
                    return false;
                }
            }
            if (!ChestWalk.Reach(v, c.Chest, ref c.Spot, ref c.Looked, dt) && Time.time - c.Since < 60f) return true;
            v.StopMoving();
            foreach (ItemDrop.ItemData it in goods) it.m_customData.Remove(Tag);
            ChestUtil.Deposit(c.Chest, v.Pack, mine.Contains);
            foreach (ItemDrop.ItemData it in v.Pack.GetAllItems()) if (mine.Contains(it)) it.m_customData[Tag] = "1";
            v.Pack.Changed();
            c.Chest = null; // the rest, by its label, may go to another
            return true;
        }

        // ---------- out of the hold ----------

        private class Unload1 { public long Trip; public float Began, MovedAt; }
        private static readonly Dictionary<ZDOID, Unload1> s_unload = new Dictionary<ZDOID, Unload1>();

        /// <summary>On the game that runs a ship home with goods: her crew is carrying them in. False: nobody is, or they're stuck.</summary>
        internal static bool Unloading(ZDO z, Ship ship)
        {
            Container hold = CargoRun.Hold(ship);
            if (hold == null || hold.GetInventory() == null || hold.GetInventory().NrOfItems() == 0) return false;
            long trip = TripStamp.IdOf(z);
            if (!Villager.Instances.Any(v => v && v.IsValid && v.IsRunHere && !v.IsDown && TripStamp.IdOf(v.Zdo) == trip && Expedition.IsAway(v))) return false;
            if (!s_unload.TryGetValue(z.m_uid, out Unload1 u) || u.Trip != trip)
            {
                if (s_unload.Count > 50) s_unload.Clear();
                s_unload[z.m_uid] = u = new Unload1 { Trip = trip, Began = Time.time, MovedAt = Time.time };
            }
            return Time.time - u.MovedAt < 60f && Time.time - u.Began < 480f;
        }

        /// <summary>One step for a crew member whose ship lies at home with goods aboard.</summary>
        internal static void UnloadTick(Villager v, Ship ship, float dt)
        {
            ZDO z = ShipCourse.ZdoOf(ship);
            if (PutAway(v, dt)) return;
            v.SetStatus("unloading the ship");
            Vector3 me = v.transform.position;
            if (!Edge(ship, out Vector3 edge)) { v.StopMoving(); return; }
            if (FromHull(ship, me) < 0.5f && Geo.FlatDist(me, edge) > 1.5f && !v.m_humanoid.InWater()) { Expedition.PutAt(v, edge + Vector3.up * 0.2f); return; } // over the side
            Container hold = CargoRun.Hold(ship);
            if (hold == null || hold.GetInventory() == null || hold.GetInventory().NrOfItems() == 0) { v.StopMoving(); return; }
            if (!v.MoveTo(edge, 1.5f, dt)) return;
            if (!z.IsOwner() || !v.PackReady || ChestUtil.IsOpen(hold) || !Unloading(z, ship)) return;
            Inventory from = hold.GetInventory(), pack = v.Pack;
            var room = new List<ItemDrop.ItemData>();
            int free = Mathf.Clamp(pack.GetEmptySlots() - 1, 0, 4);
            foreach (ItemDrop.ItemData it in from.GetAllItems().ToList())
            {
                if (room.Count >= free) break;
                ItemDrop.ItemData copy = it.Clone();
                if (ChestUtil.FindChestWithRoom(v.Center, v.Radius, from, x => x == it, me) == null) continue; // that waits at the stone
                Vector2i slot = pack.FindEmptySlot(false);
                if (slot.x < 0) break;
                from.RemoveItem(it);
                copy.m_equipped = false;
                copy.m_gridPos = slot;
                copy.m_customData[Tag] = "1";
                pack.m_inventory.Add(copy);
                room.Add(copy);
            }
            if (room.Count == 0) { if (free > 0 && s_unload.TryGetValue(z.m_uid, out Unload1 no)) no.MovedAt = -1000f; return; }
            pack.Changed();
            if (s_unload.TryGetValue(z.m_uid, out Unload1 u)) u.MovedAt = Time.time;
            Of(v).Any = true;
        }
    }
}
