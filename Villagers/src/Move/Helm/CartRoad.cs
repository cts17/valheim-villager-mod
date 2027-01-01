using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A cart on its way to a work camp and back. It goes by the clock like a crew's ship (ShipVoyage), over a way planned across
    /// land. Near a player the crew walk it for real: the first of them pulls (CartHitch), the guards keep to it, and
    /// everyone fights what comes at them. Where the puller can't get on they're moved a little further along.
    /// </summary>
    internal static class CartRoad
    {
        public static bool On => VillagerConfig.CampCarts.Value;
        private const float MostShort = 150f;   // the planned part may end this far from the camp
        private const float BeforeCamp = 8f;    // the cart is left this far from the fire

        internal static void ResetWorld() { s_walks.Clear(); s_runs.Clear(); CartHitch.ResetWorld(); }

        internal static bool IsCart(ZDO z) => z != null && z.GetPrefab() == Expedition.CartPrefab;

        // ---------- the way ----------

        /// <summary>The planned way with its end at the camp; empty when there's none, and the cart goes unseen as before.</summary>
        public static byte[] Way(SeaPlan plan, Vector3 camp, out float metres)
        {
            metres = 0f;
            if (plan == null || plan.Answer != SeaAnswer.Route || plan.Route == null || plan.Route.Count < 1 || plan.Short > MostShort) return new byte[0];
            var way = new List<SeaPoint>(plan.Route);
            RoadRules.Finish(way, new SeaPoint(camp.x, camp.z), BeforeCamp);
            if (way.Count < 2) return new byte[0];
            metres = new SeaLine(way).Length;
            return ShipCourse.Pack(way);
        }

        /// <summary>Where the way goes from here: the spot this many metres along it, or 'otherwise' without one.</summary>
        internal static Vector3 Ahead(TripOrder o, float metres, Vector3 otherwise)
        {
            List<SeaPoint> p = On && o != null && !o.Sea && o.Way.Length > 0 ? ShipCourse.Unpack(o.Way) : null;
            if (p == null || p.Count < 2) return otherwise;
            new SeaLine(p).Spot(metres, out float x, out float z, out _);
            return new Vector3(x, otherwise.y, z);
        }

        /// <summary>The order has a way that starts where this cart stands.</summary>
        internal static bool Fits(TripOrder o, Vector3 cart) =>
            On && o != null && !o.Sea && o.Way.Length > 0 && ShipCourse.Unpack(o.Way) is List<SeaPoint> p && p.Count > 1 && p[0].To(new SeaPoint(cart.x, cart.z)) < 45f;

        /// <summary>The ground here: as it's built and dug where it's loaded, else as the world was made.</summary>
        internal static float Ground(float x, float z, float near)
        {
            var at = new Vector3(x, near, z);
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f, y;
            if (ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(at) && ZoneSystem.instance.GetGroundHeight(at, out float g)) y = g;
            else y = WorldGenerator.instance != null ? WorldGenerator.instance.GetHeight(x, z) : near;
            return Mathf.Max(y, water - RoadRules.Wade) + 0.05f;
        }

        // ---------- which cart ----------

        /// <summary>The cart of this trip, loaded here.</summary>
        internal static Vagon Loaded(long trip)
        {
            if (trip == 0L) return null;
            foreach (Vagon c in Expedition.Carts())
                if (c && ZdoOf(c) is ZDO z && TripStamp.IdOf(z) == trip) return c;
            return null;
        }

        internal static ZDO ZdoOf(Vagon c) => c && c.m_nview != null && c.m_nview.IsValid() ? c.m_nview.GetZDO() : null;

        /// <summary>For the brain: out on a trip, with its cart on the road and loaded here.</summary>
        public static bool With(Villager v, out Vagon cart)
        {
            cart = Expedition.IsAway(v) ? Loaded(TripStamp.IdOf(v.Zdo)) : null;
            return cart != null && ShipVoyage.Under(ZdoOf(cart));
        }

        private static Villager Puller(long trip)
        {
            foreach (Villager v in Villager.Instances)
                if (v && v.IsValid && TripStamp.IdOf(v.Zdo) == trip && Expedition.IsAway(v) && ShipVoyage.PlaceOf(v) == 0) return v;
            return null;
        }

        // ---------- the crew ----------

        private class Walk
        {
            public long Trip; public bool Rev, Going, Hitched;
            public float Along, To, Best = -1f, BestAt, GlideTo = -1f, SeekAt = -1f, FarAt = -1f;
            public Vector3 Goal;
        }
        private static readonly Dictionary<ZDOID, Walk> s_walks = new Dictionary<ZDOID, Walk>();

        /// <summary>From the brain, on the game that runs them: they pull the cart, or walk along with it.</summary>
        public static void RoadTick(Villager v, Vagon cart, float dt)
        {
            ZDO z = ZdoOf(cart);
            SeaLine line = ShipVoyage.LineOf(z);
            if (line == null) { v.StopMoving(); return; }
            long trip = TripStamp.IdOf(z);
            bool home = ShipVoyage.Purpose(z) == ShipVoyage.Home;
            Vector3 me = v.transform.position, there = cart.transform.position;
            if (!s_walks.TryGetValue(v.Zdo.m_uid, out Walk w) || w.Trip != trip || w.Rev != home)
            {
                bool turned = w != null && w.Trip == trip;
                if (s_walks.Count > 100) s_walks.Clear();
                s_walks[v.Zdo.m_uid] = w = new Walk { Trip = trip, Rev = home, Along = z.GetFloat(ShipVoyage.K_Along, 0f), BestAt = Time.time };
                w.Along = line.Along(there.x, there.z, w.Along, 100f, 1000f);
                // met on the road: they were walking with it all along
                if (!turned && Between(line, w.Along) && !v.InCombat && !v.IsDown) Expedition.PutAt(v, ShipVoyage.PlaceOf(v) == 0 ? Feet(cart) : Behind(v, cart));
            }
            string where = home ? "home from the work camp" : "to the work camp";
            if (ShipVoyage.PlaceOf(v) != 0)
            {
                v.SetStatus($"walking with the cart, {where}");
                Beside(v, cart, w, dt);
                return;
            }
            v.SetStatus($"pulling the cart {where}");
            float off = Geo.FlatDist(me, CartHitch.Shafts(cart));
            if (w.Hitched ? off > LetGo : off > Take) // from home, from their work at the camp, or after a fight: to the shafts first
            {
                if (w.Hitched || w.SeekAt < 0f) w.SeekAt = Time.time;
                w.Hitched = false;
                if (off < 6f && Time.time - w.SeekAt > 40f) { Expedition.PutAt(v, Feet(cart)); return; } // something is in the way
                Vector3 to = CartHitch.WayTo(cart, me);
                v.MoveTo(new Vector3(to.x, CartHitch.Floor(to.x, to.z, there.y), to.z), 0.6f, dt);
                w.BestAt = Time.time;
                return;
            }
            w.Hitched = true;
            w.SeekAt = -1f;
            w.Along = line.Along(me.x, me.z, w.Along);
            if (line.Length - w.Along < 3f)
            {
                if (!home || !Yard(z, line, out Vector3 yard)) { v.StopMoving(); return; } // the cart comes in behind
                v.SetStatus("bringing the cart to the Storage site");
                v.MoveTo(yard, 0.8f, dt);
                return;
            }
            if (w.Along > w.Best + 2f) { w.Best = w.Along; w.BestAt = Time.time; }
            if (w.Along < w.GlideTo || Time.time - w.BestAt > 12f)
            {
                if (w.Along >= w.GlideTo) w.GlideTo = Mathf.Min(line.Length, w.Along + 10f);
                Glide(v, line, w, dt);
                return;
            }
            w.To = RoadRules.Next(w.Along, w.To, line.Length);
            line.Spot(w.To, out float x, out float zz, out _);
            v.MoveTo(new Vector3(x, Ground(x, zz, me.y), zz), 2f, dt);
        }

        private const float Take = 1.1f, LetGo = 4f; // from the shafts: near enough to take them, and to have lost them

        // well on its way: neither just leaving nor nearly there
        private static bool Between(SeaLine line, float along) => along > 10f && line.Length - along > 10f;

        /// <summary>Where the puller stands, with the shafts in their hands.</summary>
        private static Vector3 Feet(Vagon cart)
        {
            Vector3 p = CartHitch.Shafts(cart);
            p.y = CartHitch.Floor(p.x, p.z, cart.transform.position.y);
            return p;
        }

        /// <summary>Where the puller stops so the cart behind them stands at its place at home.</summary>
        private static bool Yard(ZDO z, SeaLine line, out Vector3 at)
        {
            at = z.GetVec3(Expedition.K_VehHome, Vector3.zero);
            if (at == Vector3.zero) return false;
            line.Spot(line.Length, out float x, out float zz, out _);
            Vector3 way = at - new Vector3(x, at.y, zz);
            way.y = 0f;
            if (way.magnitude > 4f) at += way.normalized * CartHitch.Front;
            return true;
        }

        /// <summary>Along the way past what holds them.</summary>
        private static void Glide(Villager v, SeaLine line, Walk w, float dt)
        {
            v.StopMoving();
            line.Spot(w.Along + 1.5f, out float x, out float z, out _);
            Vector3 to = Vector3.MoveTowards(v.transform.position, new Vector3(x, v.transform.position.y, z), 2.5f * dt);
            to.y = Ground(to.x, to.z, to.y);
            v.transform.position = to;
            Rigidbody body = v.GetComponent<Rigidbody>();
            if (body) { body.position = to; body.linearVelocity = Vector3.zero; }
            w.Best = w.Along;
            w.BestAt = Time.time;
        }

        /// <summary>Behind the cart, one to each side.</summary>
        private static Vector3 Behind(Villager v, Vagon cart)
        {
            int at = Mathf.Max(1, ShipVoyage.PlaceOf(v));
            Transform t = cart.transform;
            Vector3 fwd = CartHitch.Shafts(cart) - t.position;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            Vector3 spot = t.position - fwd * (2.8f + (at - 1) / 2 * 1.8f) + Vector3.Cross(Vector3.up, fwd) * (at % 2 == 0 ? 1.4f : -1.4f);
            spot.y = CartHitch.Floor(spot.x, spot.z, spot.y);
            return spot;
        }

        private static void Beside(Villager v, Vagon cart, Walk w, float dt)
        {
            Vector3 spot = Behind(v, cart);
            float d = Geo.FlatDist(v.transform.position, spot);
            if (d < 45f) w.FarAt = -1f;
            else if (w.FarAt < 0f) w.FarAt = Time.time;
            else if (d > DockWork.Near + 40f || Time.time - w.FarAt > 40f) { w.FarAt = -1f; Expedition.PutAt(v, spot); return; } // they can't catch up
            if (!w.Going && d < 4f) { v.StopMoving(); return; }
            w.Going = true;
            if (Geo.FlatDist(w.Goal, spot) > 5f) w.Goal = spot;
            if (v.MoveTo(w.Goal, 1.5f, dt)) w.Going = false;
        }

        // ---------- the cart ----------

        private class Run
        {
            public long Way; public bool Rev, Hitched, Berthing;
            public float Along, AloneFor, NoteAt, EndAt = -1f, LookAt;
            public Villager Puller;
        }
        private static readonly Dictionary<ZDOID, Run> s_runs = new Dictionary<ZDOID, Run>();
        private static float s_phaseAt;

        /// <summary>Every frame, on every game: carts due home set off, and those in view that nobody runs go by the clock.</summary>
        public static void Tick()
        {
            bool phase = Time.time >= s_phaseAt;
            if (phase) s_phaseAt = Time.time + 1f;
            foreach (Vagon cart in Expedition.Carts())
            {
                ZDO z = ZdoOf(cart);
                if (z == null) continue;
                if (!ShipVoyage.Under(z)) { if (phase && z.IsOwner() && ShipVoyage.HasWay(z)) ShipVoyage.HomeWhenDue(z, null, true); continue; }
                if (z.HasOwner() || ShipVoyage.Boarding(z)) continue;
                try { ByClock(cart, z); }
                catch (Exception e) { VLog.Once("cart-clock", "Villagers: a cart in view couldn't be moved: " + e); }
            }
        }

        private static void ByClock(Vagon cart, ZDO z)
        {
            SeaLine line = ShipVoyage.LineOf(z);
            if (line == null) return;
            CartHitch.Hold(cart, true);
            Lead(cart, line, ShipVoyage.Clock(z, line), 0f, true);
            z.SetPosition(cart.transform.position);
            z.SetRotation(cart.transform.rotation);
            long trip = TripStamp.IdOf(z);
            foreach (Villager v in Villager.Instances)
            {
                if (!v || !v.IsValid || v.Zdo.HasOwner() || TripStamp.IdOf(v.Zdo) != trip || !Expedition.IsAway(v)) continue;
                v.Zdo.SetPosition(ShipVoyage.PlaceOf(v) == 0 ? Feet(cart) : Behind(v, cart));
                v.Zdo.SetRotation(Quaternion.Euler(0f, cart.transform.eulerAngles.y, 0f));
            }
        }

        /// <summary>The cart with its middle this far along the way, and nobody at the shafts.</summary>
        private static void Lead(Vagon cart, SeaLine line, float along, float dt, bool atOnce)
        {
            line.Spot(Mathf.Min(line.Length, along + CartHitch.Front), out float x, out float z, out _);
            CartHitch.Step(cart, new Vector3(x, CartHitch.Floor(x, z, cart.transform.position.y) + cart.m_attachOffset.y, z), dt, atOnce);
        }

        /// <summary>After the game's own step of a frame, so the shafts are where the hands are.</summary>
        [HarmonyPatch(typeof(Vagon), nameof(Vagon.LateUpdate))]
        private static class Vagon_LateUpdate_Road_Patch
        {
            private static readonly Dictionary<int, Vector3> s_last = new Dictionary<int, Vector3>();

            private static void Postfix(Vagon __instance)
            {
                ZDO z = ZdoOf(__instance);
                if (z == null || !z.GetBool(Expedition.K_VehAway, false) || !ShipVoyage.Under(z)) return;
                try
                {
                    if (z.IsOwner()) { Drive(__instance, z, Time.deltaTime); return; }
                    if (ShipVoyage.Boarding(z) || !z.HasOwner()) return;
                    CartHitch.Hold(__instance, true);
                    int id = __instance.GetInstanceID();
                    if (s_last.Count > 50) s_last.Clear();
                    if (!s_last.TryGetValue(id, out Vector3 last)) last = __instance.transform.position;
                    CartHitch.Watch(__instance, ref last);
                    s_last[id] = last;
                    Villager by = Puller(TripStamp.IdOf(z));
                    if (by != null && Geo.FlatDist(by.transform.position, CartHitch.Shafts(__instance)) < 1.6f) CartHitch.Straps(__instance, by);
                }
                catch (Exception e) { VLog.Once("cart-road", "Villagers: a cart on the road couldn't be moved: " + e); }
            }
        }

        private static void Drive(Vagon cart, ZDO z, float dt)
        {
            SeaLine line = ShipVoyage.LineOf(z);
            if (line == null) { Arrive(cart, z); return; }
            bool home = ShipVoyage.Purpose(z) == ShipVoyage.Home;
            long way = z.GetLong(ShipVoyage.K_WayId, 0L);
            Transform t = cart.transform;
            if (!s_runs.TryGetValue(z.m_uid, out Run r) || r.Way != way || r.Rev != home)
            {
                if (s_runs.Count > 50) s_runs.Clear();
                s_runs[z.m_uid] = r = new Run { Way = way, Rev = home };
                r.Along = line.Along(t.position.x, t.position.z, z.GetFloat(ShipVoyage.K_Along, 0f), 100f, 1000f);
            }
            if (!r.Puller || Time.time >= r.LookAt) { r.LookAt = Time.time + 1f; r.Puller = Puller(TripStamp.IdOf(z)); }
            Villager puller = r.Puller;
            Vector3 hands = puller ? puller.transform.position + cart.m_attachOffset : Vector3.zero;
            float off = puller ? Geo.FlatDist(hands, CartHitch.Shafts(cart)) : float.MaxValue;
            r.Hitched = puller && !puller.InCombat && !puller.IsDown && off < (r.Hitched ? LetGo : Take + 0.2f);
            if (ShipVoyage.Boarding(z)) // it stands there till they have the shafts
            {
                if (!r.Hitched && Orders.Now < z.GetLong(ShipVoyage.K_Board, 0L)) return;
                ShipVoyage.CastOff(z);
            }
            CartHitch.Hold(cart, true);
            CartHitch.Touch(cart, r.Hitched ? puller : null);
            r.Along = line.Along(t.position.x, t.position.z, r.Along);
            float left = line.Length - r.Along;
            if (Time.time >= r.NoteAt)
            {
                r.NoteAt = Time.time + 1f;
                float on = home ? Geo.FlatDist(t.position, z.GetVec3(Expedition.K_VehHome, t.position)) : 0f; // and on to the Storehouse
                ShipVoyage.NoteTime(z, r.Along, left < 5f ? Mathf.Max(on, 5f) : left + (home ? 40f : 0f), TripPlanRules.CartSpeed);
            }
            if (!puller)
            {
                r.AloneFor += dt;
                if (r.AloneFor < 6f) return; // only a moment behind it in loading
                if (left < 5f)
                {
                    if (!home || Berth(t, z, dt)) Arrive(cart, z);
                    return;
                }
                r.Along += TripPlanRules.CartSpeed * dt;
                Lead(cart, line, r.Along, dt, false);
                return;
            }
            r.AloneFor = 0f;
            if (r.Hitched)
            {
                CartHitch.Step(cart, hands, dt);
                CartHitch.Straps(cart, puller);
            }
            if (left >= 5f) { r.EndAt = -1f; return; }
            if (!home) { if (r.Hitched) Arrive(cart, z); return; }
            if (r.EndAt < 0f) r.EndAt = Time.time;
            bool there = r.Hitched && Yard(z, line, out Vector3 yard) && Geo.FlatDist(puller.transform.position, yard) < 1.2f;
            if (there || Time.time - r.EndAt > 90f) Arrive(cart, z); // a wall in the way: they unload it where it stands
        }

        /// <summary>With nobody at the shafts, the last steps to its place.</summary>
        private static bool Berth(Transform t, ZDO z, float dt)
        {
            Vector3 to = z.GetVec3(Expedition.K_VehHome, t.position);
            Quaternion rest = Quaternion.Euler(0f, z.GetVec3(Expedition.K_VehRot, Vector3.zero).y, 0f);
            t.position = Vector3.MoveTowards(t.position, to, 4f * dt);
            t.rotation = Quaternion.RotateTowards(t.rotation, rest, 60f * dt);
            return Vector3.Distance(t.position, to) < 0.1f && Quaternion.Angle(t.rotation, rest) < 4f;
        }

        /// <summary>It stays right where it came to a stand: held at the camp, let go at home.</summary>
        private static void Arrive(Vagon cart, ZDO z)
        {
            bool stays = ShipVoyage.Purpose(z) == ShipVoyage.Out;
            Transform t = cart.transform;
            Vector3 at = t.position;
            Quaternion rot = t.rotation;
            if (!stays)
            {
                z.Set(Expedition.K_VehHome, at);
                z.Set(Expedition.K_VehRot, rot.eulerAngles);
            }
            ShipVoyage.Arrive(z, null);
            s_runs.Remove(z.m_uid);
            z.SetPosition(at);
            z.SetRotation(rot);
            CartHitch.Touch(cart, null);
            CartHitch.Hold(cart, stays);
        }

        /// <summary>For a cart that isn't on the road: held at a camp, let go at home.</summary>
        internal static void Hold(Vagon cart, bool away) => CartHitch.Hold(cart, away);

        // ---------- where it's unloaded ----------

        private static readonly Collider[] s_near = new Collider[64];

        /// <summary>Open ground close to the Storehouse's chests, for the cart to come home to. False: it goes back where it stood.</summary>
        internal static bool UnloadAt(Vector3 center, float radius, ZNetView cart, out Vector3 at, out Vector3 turned)
        {
            at = turned = Vector3.zero;
            Vector3 from = cart.transform.position;
            Container chest = Settlement.For(center, radius).ChestsIn(RoleSign.Role.Storehouse).Where(c => c).OrderBy(c => (c.transform.position - from).sqrMagnitude).FirstOrDefault();
            if (chest == null) return false;
            Vector3 by = chest.transform.position;
            for (float r = 3f; r <= 18f; r += 1.5f)
            {
                float best = float.MaxValue;
                for (int i = 0; i < 20; i++)
                {
                    float a = i * 18f * Mathf.Deg2Rad;
                    Vector3 p = by + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    float d = (p - from).sqrMagnitude;
                    if (d >= best || !Open(ref p, by.y, cart)) continue;
                    best = d;
                    at = p + Vector3.up * CartHitch.Lift;
                }
                if (best == float.MaxValue) continue;
                Vector3 way = at - from;
                turned = new Vector3(0f, new Vector2(way.x, way.z).sqrMagnitude > 1f ? Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg : cart.transform.eulerAngles.y, 0f);
                return true;
            }
            return false;
        }

        /// <summary>Flat and dry, with nothing built or standing on it, under the open sky.</summary>
        private static bool Open(ref Vector3 p, float near, ZNetView cart)
        {
            p.y = CartHitch.Floor(p.x, p.z, near + 1f);
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
            if (p.y < water + 0.3f || Mathf.Abs(p.y - near) > 4f) return false;
            for (int i = 0; i < 4; i++)
                if (Mathf.Abs(CartHitch.Floor(p.x + (i == 0 ? 1.8f : i == 1 ? -1.8f : 0f), p.z + (i == 2 ? 1.8f : i == 3 ? -1.8f : 0f), p.y) - p.y) > 0.6f) return false;
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.up, 12f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) return false;
            int n = Physics.OverlapBoxNonAlloc(p + Vector3.up * 1.45f, new Vector3(2f, 0.75f, 2f), s_near, Quaternion.identity, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (s_near[i].GetComponentInParent<ZNetView>() != cart && s_near[i].GetComponentInParent<Character>() == null && s_near[i].GetComponentInParent<ItemDrop>() == null) return false;
            foreach (Vagon other in Expedition.Carts()) // a place another cart comes back to
                if (other && other.m_nview != cart && ZdoOf(other) is ZDO o && o.GetBool(Expedition.K_VehAway, false) && Geo.FlatDist(o.GetVec3(Expedition.K_VehHome, Vector3.zero), p) < 4f) return false;
            return true;
        }

        /// <summary>A crew's cart isn't yours to take along till they're back.</summary>
        [HarmonyPatch(typeof(Vagon), nameof(Vagon.Interact))]
        private static class Vagon_Interact_Road_Patch
        {
            private static bool Prefix(Vagon __instance, Humanoid __0, bool __1, ref bool __result)
            {
                ZDO z = ZdoOf(__instance);
                if (z == null || !z.GetBool(Expedition.K_VehAway, false)) return true;
                if (!__1 && __0 != null && __0 == Player.m_localPlayer) __0.Message(MessageHud.MessageType.Center, "Its crew needs this cart");
                __result = false;
                return false;
            }
        }
    }
}
