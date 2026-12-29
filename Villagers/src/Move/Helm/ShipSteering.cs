using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Steering a ship that has a course (ShipCourse), on the game that runs her: before each of the ship's own physics steps
    /// it sets the rudder and the sails, as a player at the rudder would. A ship that changes PCs is steered on by the new one,
    /// since the course is saved on her. The sums are in HelmRules and CourseRules.
    /// </summary>
    internal static class ShipSteering
    {
        private class Hands
        {
            public Ship Ship;
            public long Stamp;                       // the order these hands work on; 0: none
            public bool Engaged;                     // worked by a companion: the game is told somebody has the rudder
            public float GivenAt, ManAt, AboardAt;   // Time.time of the order, of somebody last at the helm, of the player last aboard
            public float CheckAt, LookAt;
            public bool Manned, Coming, Aboard, Ashore;
            public Villager Helmsman;
            public float Was = float.NaN, Turning, Rudder;
            public int Sail;
            // along a way to a pin
            public long RouteAt;
            public RouteFollower Follow;
            public float Best, BestAt;               // the least that was left, and when (a minute without getting on: she gives up)
            public Lookout Lookout = new Lookout();
            public float BarredAt;
        }

        private static readonly Dictionary<int, Hands> s_hands = new Dictionary<int, Hands>();
        private static readonly RaycastHit[] s_hits = new RaycastHit[128];

        internal static void ResetWorld() { s_hands.Clear(); }

        private static Hands HandsOf(Ship s)
        {
            int id = s.GetInstanceID();
            if (s_hands.TryGetValue(id, out Hands h) && h.Ship == s) return h;
            if (s_hands.Count > 50) s_hands.Clear();
            return s_hands[id] = new Hands { Ship = s };
        }

        [HarmonyPatch(typeof(Ship), nameof(Ship.CustomFixedUpdate))]
        private static class Ship_CustomFixedUpdate_Patch
        {
            private static void Prefix(Ship __instance)
            {
                ZDO z = ShipCourse.ZdoOf(__instance);
                if (z == null) return;
                if (!ShipCourse.Has(z) || Testing(z))
                {
                    if (s_hands.Count > 0) s_hands.Remove(__instance.GetInstanceID());
                    return;
                }
                Hands h = HandsOf(__instance);
                if (!z.IsOwner())
                {
                    // another game steers; here the rudder only has to move as it rows
                    h.Stamp = 0L;
                    h.Was = float.NaN;
                    h.Engaged = ShipCourse.On && ShipCourse.Most(z) != HelmRules.Stop;
                    return;
                }
                try { Steer(h, z, Time.fixedDeltaTime); }
                catch (Exception e)
                {
                    VLog.Once("helm-steer", "Villagers: steering a ship failed, so the course is dropped: " + e);
                    h.Engaged = false;
                    ShipCourse.Clear(z);
                }
            }
        }

        /// <summary>The game stops the oars when no player has the rudder. A companion at the helm counts as one.</summary>
        [HarmonyPatch(typeof(Ship), nameof(Ship.HaveControllingPlayer))]
        private static class Ship_HaveControllingPlayer_Patch
        {
            private static void Postfix(Ship __instance, ref bool __result)
            {
                if (__result || s_hands.Count == 0 || __instance.m_players.Count == 0) return;
                // the game's sail code asks for the player at this PC: there is none for a moment after dying, and never on a server
                if (Player.m_localPlayer == null && !(ZNet.instance != null && ZNet.instance.IsDedicated())) return;
                if (s_hands.TryGetValue(__instance.GetInstanceID(), out Hands h) && h.Ship == __instance && h.Engaged) __result = true;
            }
        }

#if VILLAGERS_TEST
        private static readonly int K_TestMode = "vlg_ht_mode".GetStableHashCode();
        private static bool Testing(ZDO z) => z.GetInt(K_TestMode, 0) != 0; // vlg_helmtest has her
#else
        private static bool Testing(ZDO z) => false;
#endif

        private static void Steer(Hands h, ZDO z, float dt)
        {
            Ship ship = h.Ship;
            long stamp = ShipCourse.Stamp(z);
            if (h.Stamp != stamp)
            {
                if (h.Stamp == 0L)
                {
                    // as she is: another PC may have been steering a moment ago
                    h.Sail = (int)ship.m_speed;
                    h.Rudder = ship.m_rudderValue;
                    h.Was = float.NaN;
                    h.Turning = 0f;
                    h.AboardAt = Time.time;
                }
                h.Stamp = stamp;
                h.GivenAt = h.ManAt = Time.time;
                h.CheckAt = h.LookAt = 0f;
            }
            if (Time.time >= h.CheckAt) Check(h, z);

            bool steered = ShipCourse.PlayerSteers(ship);
            HelmDo now = ShipCourse.On
                ? CourseRules.Decide(steered, Time.time - h.GivenAt, h.Aboard, Time.time - h.AboardAt, h.Ashore, h.Manned, Time.time - h.ManAt, h.Coming, out HelmEnd why)
                : EndNow(out why);
            if (now == HelmDo.End)
            {
                long player = ShipCourse.For(z);
                End(ship, z, why != HelmEnd.Taken);
                if (why == HelmEnd.Nobody) Net.Tell(player, "Nobody is at the helm, so the sails are down", true);
                return;
            }
            if (steered) { h.Engaged = false; return; } // still letting go of the rudder

            Vector3 fwd = ship.transform.forward, vel = ship.m_body.linearVelocity;
            fwd.y = 0f;
            fwd.Normalize();
            float speed = vel.x * fwd.x + vel.z * fwd.z;
            float bow = ShipCourse.Heading(fwd);
            Route(h, z);
            Vector3 here = ship.transform.position;
            float want = h.Follow != null ? h.Follow.Heading(here.x, here.z, Mathf.Max(0f, speed)) : ShipCourse.Head(z);
            float off = HelmRules.Off(bow, float.IsNaN(h.Lookout.Way) ? want : h.Lookout.Way);
            if (!float.IsNaN(h.Was) && dt > 0f) h.Turning = Mathf.Lerp(h.Turning, HelmRules.Off(h.Was, bow) / dt, 0.2f);
            h.Was = bow;
            int most = ShipCourse.Most(z);

            if (h.Follow != null && now != HelmDo.Halt && most != HelmRules.Stop)
            {
                most = Sailing(h, z, bow, want, speed, most);
                off = HelmRules.Off(bow, float.IsNaN(h.Lookout.Way) ? want : h.Lookout.Way);
            }
            else { h.BestAt = Time.time; h.Lookout.Way = float.NaN; }

            // shallows or rocks close ahead: sails down, and they call out. They keep the helm and wait for another order.
            if (h.Follow == null && now != HelmDo.Halt && most != HelmRules.Stop && Time.time >= h.LookAt)
            {
                h.LookAt = Time.time + 0.25f;
                string seen = Ahead(ship, fwd, CourseRules.LookAhead(speed, off));
                if (seen != null)
                {
                    ShipCourse.HoldUp(z);
                    most = HelmRules.Stop;
                    if (h.Manned) Speech.Say(h.Helmsman, seen + " ahead! Sails down!");
                    Net.Tell(ShipCourse.For(z), seen + " ahead. The sails are down", true);
                }
            }

            bool stopping = now == HelmDo.Halt || most == HelmRules.Stop;
            bool astern = h.Follow != null && now == HelmDo.Steer && ShipCourse.Most(z) != HelmRules.Stop && Time.time < h.Lookout.BackUntil; // no room to turn, or the way barred
            if (astern) h.Sail = CourseRules.Back;
            else if (stopping) h.Sail = h.Manned ? CourseRules.Brake(speed, h.Sail) : HelmRules.Stop;
            else if (now == HelmDo.Coast) h.Sail = CourseRules.Coast(h.Sail);
            else h.Sail = CourseRules.Sail(most, ship.GetWindAngleFactor(), h.Sail, off, speed);
            // astern she still turns away for as long as she has way on
            h.Rudder = (astern ? speed < 1f : stopping) || now == HelmDo.Coast
                ? HelmRules.Rudder(0f, 0f, h.Rudder, dt) // eased straight
                : HelmRules.Rudder(off, h.Turning, h.Rudder, dt);
            ship.m_speed = (Ship.Speed)h.Sail;
            ship.m_rudderValue = h.Rudder;
            h.Engaged = h.Manned;
            if (!h.Engaged) Publish(z, h.Sail, h.Rudder); // the game writes these only while somebody steers
        }

        /// <summary>Rudder and sail as every other game reads them, a server running the ship included.</summary>
        internal static void Publish(ZDO z, int sail, float rudder)
        {
            z.Set(ZDOVars.s_forward, sail);
            z.Set(ZDOVars.s_rudder, rudder);
        }

        /// <summary>The way on the ship, read once each time it changes.</summary>
        private static void Route(Hands h, ZDO z)
        {
            long at = ShipCourse.RouteAt(z);
            if (h.RouteAt == at) return;
            h.RouteAt = at;
            List<SeaPoint> way = ShipCourse.Route(z);
            h.Follow = way != null ? new RouteFollower(way) : null;
            h.Best = float.MaxValue;
            h.BestAt = Time.time;
            // backing off goes on while the new way comes in
            h.Lookout = new Lookout { BackUntil = h.Lookout.BackUntil };
            h.BarredAt = 0f;
            h.LookAt = 0f;
        }

        /// <summary>On the way to a pin: is she there, does she get on, and what lies ahead. Gives the most sail for now.</summary>
        private static int Sailing(Hands h, ZDO z, float bow, float want, float speed, int most)
        {
            Ship ship = h.Ship;
            RouteFollower f = h.Follow;
            long player = ShipCourse.For(z);
            string to = ShipCourse.To(z);
            if (f.Left <= RouteFollower.ThereWithin)
            {
                if (h.Manned) Speech.Say(h.Helmsman, "Here we are.");
                Net.Tell(player, to.Length > 0 ? $"You've reached {to}" : "You're there", true);
                ShipCourse.DropRoute(z, bow);
                ShipCourse.HoldUp(z);
                return HelmRules.Stop;
            }
            if (ShipCourse.Barred(z))
            {
                // the player's game is planning another way; if none comes, she stays here
                if (h.BarredAt <= 0f) h.BarredAt = Time.time;
                h.BestAt = Time.time;
                if (Time.time - h.BarredAt > 20f) GiveUp(h, z, player, "There's no way past what's in front of the ship");
                return HelmRules.Stop;
            }
            if (f.Left < h.Best - 10f) { h.Best = f.Left; h.BestAt = Time.time; }
            if (!h.Manned) h.BestAt = Time.time;
            if (Time.time - h.BestAt > 60f)
            {
                GiveUp(h, z, player, "The ship isn't getting any further");
                return HelmRules.Stop;
            }
            most = f.Most(most);
            if (Time.time >= h.LookAt)
            {
                h.LookAt = Time.time + 0.25f;
                if (!h.Lookout.Look(Time.time, want, bow, speed, f.Left, Time.time - h.BestAt, (d, far) => Room(ship, d, far, out _)))
                {
                    Room(ship, want, h.Lookout.BlockAhead, out string what);
                    ShipCourse.Bar(z, ship.transform.position + Dir(want) * h.Lookout.BlockAhead);
                    h.BarredAt = Time.time;
                    if (h.Manned) Speech.Say(h.Helmsman, (what ?? "Rocks") + " in the way! Going round.");
                    return HelmRules.Stop;
                }
            }
            return h.Lookout.Most(most, speed);
        }

        private static void GiveUp(Hands h, ZDO z, long player, string why)
        {
            if (h.Manned) Speech.Say(h.Helmsman, "We can't get any further.");
            Net.Tell(player, why + ". The sails are down", true);
            h.BestAt = Time.time;
            h.BarredAt = 0f;
            ShipCourse.DropRoute(z, ShipCourse.Heading(h.Ship.transform.forward));
            ShipCourse.HoldUp(z);
        }

        internal static Vector3 Dir(float heading) => Quaternion.Euler(0f, heading, 0f) * Vector3.forward;

        private static HelmDo EndNow(out HelmEnd why) { why = HelmEnd.Gone; return HelmDo.End; } // switched off meanwhile

        /// <summary>Four times a second: who is at the helm, who could take over, and whether the player is aboard.</summary>
        private static void Check(Hands h, ZDO z)
        {
            h.CheckAt = Time.time + 0.25f;
            Ship ship = h.Ship;
            long player = ShipCourse.For(z);
            Player who = Player.GetPlayer(player);
            h.Aboard = ship.IsPlayerInBoat(player) || (who != null && ShipSeats.LeaderShip(who) == ship);
            if (h.Aboard) h.AboardAt = Time.time;
            h.Ashore = !h.Aboard && Time.time - h.AboardAt > 2f // a jump on deck isn't leaving
                       && who != null && !who.IsDead() && !who.IsSwimming() && !who.InWater();
            Villager v = Bonds.Find(ShipCourse.By(z));
            bool can = v != null && ShipCourse.CanSteer(ship, v, player);
            if (!can && h.Aboard)
            {
                // down, sent off or gone: the next one walks over
                Villager next = ShipCourse.Pick(ship, player, true);
                if (next != null)
                {
                    ShipCourse.HandTo(z, next);
                    h.ManAt = Time.time;
                    v = next;
                    can = true;
                }
            }
            h.Helmsman = v;
            h.Coming = can;
            h.Manned = can && ShipCourse.AtHelm(ship, v);
            if (h.Manned) h.ManAt = Time.time;
        }

        /// <summary>The course is over. sailsDown: false when a player took the rudder, who has her as she was sailing. On the game that runs her.</summary>
        public static void End(Ship ship, ZDO z, bool sailsDown)
        {
            ShipCourse.Clear(z);
            s_hands.Remove(ship.GetInstanceID());
            if (!sailsDown) return;
            ship.m_speed = Ship.Speed.Stop;
            ship.m_rudderValue = 0f;
            Publish(z, HelmRules.Stop, 0f);
        }

        /// <summary>What lies this close ahead: shallows, rocks, a dock, another ship. Null when the way is clear.</summary>
        private static string Ahead(Ship ship, Vector3 fwd, float far)
        {
            Room(ship, ShipCourse.Heading(fwd), far, out string what);
            return what;
        }

        /// <summary>Clear metres from the ship's middle on this heading, up to far, and what ends them (null: nothing).</summary>
        internal static float Room(Ship ship, float heading, float far, out string what)
        {
            what = null;
            if (ZoneSystem.instance == null) return far;
            float water = ZoneSystem.instance.m_waterLevel, clear = far;
            Vector3 at = ship.transform.position, fwd = Dir(heading), side = new Vector3(fwd.z, 0f, -fwd.x) * 3f;
            for (float d = 12f; d <= far && what == null; d += 6f)
                for (int k = -1; k <= 1; k++)
                    if (ZoneSystem.instance.GetGroundHeight(at + fwd * d + side * k, out float ground) && water - ground < 1.5f) { what = "Shallows"; clear = d - 6f; break; }
            int n = Physics.SphereCastNonAlloc(new Vector3(at.x, water + 0.8f, at.z), 2.5f, fwd, s_hits, clear, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = s_hits[i].collider;
                float d = s_hits[i].distance;
                if (c == null || d <= 0f || d >= clear || c.GetComponentInParent<Character>() != null) continue;
                Ship other = c.GetComponentInParent<Ship>();
                if (other == ship) continue;
                clear = d;
                what = other != null ? "A ship" : c.GetComponentInParent<Piece>() != null ? "Something built" : "Rocks";
            }
            return clear;
        }
    }
}
