using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Getting on and off the leader's ship on foot.
    ///
    /// On: a follower runs (or swims) to the ship's side, jumps aboard onto the deck spot nearest them, and walks along
    /// the deck to the seat they were given. Already on the deck (after a fight at the rail), they only walk.
    /// Off: once the leader is ashore, they get up, walk to the deck spot nearest the leader, and jump down onto the
    /// ground on that side, then follow as on land.
    ///
    /// Whenever that can't be done (the ship sails off, they get stuck, the deck walk takes too long, they fall in,
    /// there's no ground within a jump), the aboard layer seats them, or puts them ashore behind the leader, at once
    /// instead, as before. Only the game that runs the villager does any of this.
    /// </summary>
    internal class Boarding
    {
        internal enum Result { Going, There, GaveUp }
        private enum Step { None, Approach, Leap, Deck, ToRail, Done }

        private const float LeapReach = 4.5f;      // how far out from the landing spot it jumps aboard
        private const float LeapRise = 3.2f;       // the highest deck it jumps up to
        private const float ApproachTime = 12f;    // the longest run to the ship
        private const float StuckTime = 2.5f;      // no closer for this long: stuck, or the ship is leaving
        private const float DeckTime = 6f;         // the longest walk along the deck
        private const float SailingSpeed = 3f;     // a ship faster than this has left: no chasing it, no jumping off
        private const float DropMax = 4f;          // the furthest down it jumps off the ship
        private static readonly float[] s_offDists = { 2f, 3f, 4f, 5f, 6f }; // out from the rail, looking for ground

        private readonly Villager V;
        public Boarding(Villager v) { V = v; }

        private Step m_step;
        private Result m_result;
        private Ship m_ship;
        private bool m_off;               // getting off, not on
        private float m_stepAt, m_best, m_bestAt;
        private Transform m_land;         // getting on: the deck spot it jumps to (it sails on with the ship)
        private Vector3 m_ground;         // getting off: the ground it jumps to
        private Vector3 m_from;
        private float m_leapTime, m_leapHeight;
        private Collider[] m_ignored;

        public bool Busy => m_step == Step.Approach || m_step == Step.Leap || m_step == Step.Deck || m_step == Step.ToRail;
        public bool Leaping => m_step == Step.Leap;

        // ---------- getting on ----------

        /// <summary>Every frame while the villager is to get to this seat. There and GaveUp: the caller seats it now.</summary>
        public Result Tick(Ship ship, ShipSeats.Seat seat, float dt)
        {
            if (ship == null || seat == null || seat.Point == null) { Stop(); return Result.GaveUp; }
            if (ship != m_ship || m_off) { Stop(); m_ship = ship; }
            if (m_step == Step.Done) return m_result;
            if (m_step == Step.None && !Begin(ship, seat)) return Finish(Result.GaveUp);
            switch (m_step)
            {
                case Step.Approach: return Approach(ship);
                case Step.Leap: return Result.Going; // carried along in LateTick
                case Step.Deck: return Deck(seat);
            }
            return m_result;
        }

        private bool Begin(Ship ship, ShipSeats.Seat seat)
        {
            if (!VillagerConfig.BoardOnFoot.Value || !V.IsRunHere || V.m_pose.Active) return false;
            Vector3 me = V.transform.position;
            if (Pose.ShipUnder(me) == ship && !V.m_humanoid.InWater()) { Next(Step.Deck); return true; } // on the deck already
            if (ShipSpeed(ship) > SailingSpeed) return false;
            m_land = LandingSpot(ship, seat, me);
            if (m_land == null) return false;
            float d = Geo.FlatLen(m_land.position - me);
            if (d > VillagerConfig.BoardRange.Value + 8f) return false;
            Next(Step.Approach);
            return true;
        }

        private Result Approach(Ship ship)
        {
            if (m_land == null) return Finish(Result.GaveUp);
            Vector3 me = V.transform.position;
            Vector3 to = m_land.position - me;
            float d = Geo.FlatLen(to);
            float rise = to.y;
            if (d <= LeapReach && rise <= LeapRise && rise >= -4f) { StartLeap(ship, d, rise); V.SetStatus("jumping aboard"); return Result.Going; }
            if (d < m_best - 0.3f) { m_best = d; m_bestAt = Time.time; }
            if (Time.time - m_bestAt > StuckTime || Time.time - m_stepAt > ApproachTime || ShipSpeed(ship) > SailingSpeed)
                return Finish(Result.GaveUp);
            to.y = 0f;
            V.m_ai.MoveTowards(to.normalized, true);
            V.SetStatus("running to the ship");
            return Result.Going;
        }

        private Result Deck(ShipSeats.Seat seat)
        {
            Vector3 me = V.transform.position;
            Vector3 to = seat.Point.position - me;
            float d = Geo.FlatLen(to);
            // a chair's sitting point is over its bench: beside it is there
            if (d <= (string.IsNullOrEmpty(seat.Anim) ? 0.5f : 1.1f)) return Finish(Result.There);
            if (!DeckWalk(to, d)) return Finish(Result.GaveUp);
            V.SetStatus("going to a seat aboard");
            return Result.Going;
        }

        // ---------- getting off ----------

        /// <summary>
        /// Every frame while the villager is to get off this ship, to the leader ashore. There: on land (it follows as
        /// usual from here). GaveUp: the caller puts it ashore at once.
        /// </summary>
        public Result TickOff(Ship ship, Player leader, float dt)
        {
            if (ship == null || leader == null) { Stop(); return Result.GaveUp; }
            if (ship != m_ship || !m_off) { Stop(); m_ship = ship; m_off = true; }
            if (m_step == Step.Done) return m_result;
            if (m_step == Step.None)
            {
                Result r = BeginOff(ship, leader);
                if (r != Result.Going) return Finish(r);
            }
            switch (m_step)
            {
                case Step.ToRail: return ToRail(ship, leader);
                case Step.Leap: return Result.Going; // carried along in LateTick
            }
            return m_result;
        }

        private Result BeginOff(Ship ship, Player leader)
        {
            if (!VillagerConfig.BoardOnFoot.Value || !V.IsRunHere || ShipSpeed(ship) > SailingSpeed) return Result.GaveUp;
            if (V.m_pose.Active) V.m_pose.Release(true); // up off the seat, as a player gets up
            Vector3 me = V.transform.position;
            if (Pose.ShipUnder(me) != ship) return V.m_humanoid.InWater() ? Result.GaveUp : Result.There; // ashore already
            m_land = RailSpot(ship, leader.transform.position);
            if (m_land == null) return Result.GaveUp;
            Next(Step.ToRail);
            return Result.Going;
        }

        private Result ToRail(Ship ship, Player leader)
        {
            if (m_land == null || ShipSpeed(ship) > SailingSpeed) return Finish(Result.GaveUp);
            Vector3 me = V.transform.position;
            Vector3 to = m_land.position - me;
            float d = Geo.FlatLen(to);
            bool there = d <= 0.7f;
            if (!there && !DeckWalk(to, d))
            {
                // stuck short of the rail: jumps from where it is if the ground is still within reach
                if (!GroundOff(ship, me, leader.transform.position, out m_ground)) return Finish(Result.GaveUp);
                there = true;
            }
            if (!there)
            {
                V.SetStatus("getting off the ship");
                return Result.Going;
            }
            if (m_ground == Vector3.zero && !GroundOff(ship, me, leader.transform.position, out m_ground)) return Finish(Result.GaveUp);
            Vector3 jump = m_ground - me;
            m_land = null;
            StartLeap(ship, Geo.FlatLen(jump), jump.y);
            V.SetStatus("jumping ashore");
            return Result.Going;
        }

        /// <summary>The deck spot nearest the leader: where it gets off, on the leader's side.</summary>
        private static Transform RailSpot(Ship ship, Vector3 leader)
        {
            List<ShipSeats.Seat> all = ShipSeats.For(ship);
            Transform best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < all.Count; i++)
            {
                ShipSeats.Seat s = all[i];
                if (s.Point == null || !string.IsNullOrEmpty(s.Anim)) continue; // deck spots only
                float d = Geo.FlatLen(s.Point.position - leader);
                if (d < bestD) { bestD = d; best = s.Point; }
            }
            return best;
        }

        /// <summary>
        /// Ground to jump down to from here, on the leader's side: the first, out from the rail, that is dry land (or a
        /// dock), not the ship itself, flat enough, not far below, with room to stand.
        /// </summary>
        private static bool GroundOff(Ship ship, Vector3 from, Vector3 leader, out Vector3 ground)
        {
            ground = Vector3.zero;
            Vector3 dir = leader - from;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1f) // the leader right beside the rail: straight out over the side
            {
                dir = from - ship.transform.position;
                dir.y = 0f;
            }
            if (dir.sqrMagnitude < 0.01f) return false;
            dir.Normalize();
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
            foreach (float out_ in s_offDists)
            {
                Vector3 at = from + dir * out_;
                int n = Physics.RaycastNonAlloc(at + Vector3.up * 3f, Vector3.down, s_rays, 3f + DropMax + 1f, Mover.SolidMask, QueryTriggerInteraction.Ignore);
                float top = float.MinValue;
                RaycastHit hit = default(RaycastHit);
                for (int i = 0; i < n; i++)
                {
                    if (s_rays[i].collider == null || s_rays[i].collider.GetComponentInParent<Ship>() != null) continue;
                    if (s_rays[i].point.y > top) { top = s_rays[i].point.y; hit = s_rays[i]; }
                }
                if (top == float.MinValue) continue;
                if (hit.normal.y < 0.6f || hit.point.y < water + 0.1f) continue;   // too steep, or under water
                float drop = from.y - hit.point.y;
                if (drop > DropMax || drop < -1.5f) continue;                      // too far down, or up a bank
                Vector3 feet = hit.point;
                if (Physics.CheckCapsule(feet + Vector3.up * 0.6f, feet + Vector3.up * 1.6f, 0.35f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                ground = feet + Vector3.up * 0.1f;
                return true;
            }
            return false;
        }
        private static readonly RaycastHit[] s_rays = new RaycastHit[16];

        // ---------- the jump ----------

        private void StartLeap(Ship ship, float dist, float rise)
        {
            Character c = V.m_humanoid;
            m_from = V.transform.position;
            m_leapTime = Mathf.Clamp(0.45f + dist * 0.07f, 0.45f, 0.85f);
            m_leapHeight = 0.8f + Mathf.Max(0f, rise) * 0.6f;
            // through the hull's side and the rail on the way; the deck (or the ground) takes it again on landing
            m_ignored = ship.GetComponentsInChildren<Collider>();
            if (c.m_collider != null)
                foreach (Collider col in m_ignored)
                    if (col != null) Physics.IgnoreCollision(c.m_collider, col, true);
            if (c.m_body != null) c.m_body.useGravity = false;
            V.StopMoving();
            if (c.m_zanim != null) c.m_zanim.SetTrigger("jump");
            Next(Step.Leap);
        }

        /// <summary>Every frame (Villager.LateUpdate) during a jump: along an arc to where it lands.</summary>
        public void LateTick()
        {
            if (m_step != Step.Leap) return;
            bool aboard = !m_off;
            if ((aboard && (m_land == null || !m_land)) || V.m_humanoid.IsDead() || !V.IsRunHere) { Finish(Result.GaveUp); return; }
            float t = (Time.time - m_stepAt) / m_leapTime;
            Vector3 end = aboard ? m_land.position + Vector3.up * 0.05f : m_ground; // a deck spot sails on with the ship
            Quaternion face = Face(end - m_from);
            if (t >= 1f)
            {
                Place(end, face);
                EndLeap(aboard);
                if (aboard) Next(Step.Deck);
                else Finish(Result.There);
                return;
            }
            Place(Vector3.Lerp(m_from, end, t) + Vector3.up * (m_leapHeight * 4f * t * (1f - t)), face);
        }

        private void EndLeap(bool onDeck)
        {
            Character c = V.m_humanoid;
            if (c != null)
            {
                if (c.m_collider != null && m_ignored != null)
                    foreach (Collider col in m_ignored)
                        if (col != null) Physics.IgnoreCollision(c.m_collider, col, false);
                if (c.m_body != null)
                {
                    c.m_body.useGravity = true;
                    // landed on a ship under way: moving with it, not left behind on the first frame
                    if (onDeck && m_ship != null && m_ship.m_body != null)
                        c.m_body.linearVelocity = m_ship.m_body.GetPointVelocity(c.m_body.position);
                }
            }
            m_ignored = null;
        }

        // ---------- shared ----------

        /// <summary>Forget the trip (a new ship, seated, ashore, the layer let go). Lets go of a jump halfway.</summary>
        public void Stop()
        {
            if (m_step == Step.Leap) EndLeap(false);
            m_step = Step.None;
            m_ship = null;
            m_land = null;
            m_ground = Vector3.zero;
            m_off = false;
        }

        /// <summary>One step of a walk along the deck. False when it can't go on (fell in, no closer, too long).</summary>
        private bool DeckWalk(Vector3 to, float d)
        {
            if (d < m_best - 0.2f) { m_best = d; m_bestAt = Time.time; }
            // fell in, or no clear way along the deck (a mast, cargo, a rail)
            if (V.m_humanoid.InWater() || Time.time - m_stepAt > DeckTime || Time.time - m_bestAt > 1.5f) return false;
            to.y = 0f;
            V.m_ai.MoveTowards(to.normalized, d > 2f);
            return true;
        }

        private Result Finish(Result r)
        {
            if (m_step == Step.Leap) EndLeap(false);
            m_step = Step.Done;
            m_result = r;
            V.StopMoving();
            return r;
        }

        private void Next(Step s)
        {
            m_step = s;
            m_stepAt = Time.time;
            m_best = float.MaxValue;
            m_bestAt = Time.time;
        }

        private void Place(Vector3 pos, Quaternion rot)
        {
            Character c = V.m_humanoid;
            V.transform.position = pos;
            V.transform.rotation = rot;
            if (c.m_body == null) return;
            c.m_body.position = pos;
            c.m_body.rotation = rot;
            c.m_body.linearVelocity = Vector3.zero;
            c.m_body.angularVelocity = Vector3.zero;
        }

        private Quaternion Face(Vector3 dir)
        {
            dir.y = 0f;
            return dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : V.transform.rotation;
        }

        private static float ShipSpeed(Ship ship)
        {
            if (ship == null || ship.m_body == null) return 0f;
            Vector3 v = ship.m_body.linearVelocity;
            v.y = 0f;
            return v.magnitude;
        }

        /// <summary>
        /// Where it jumps aboard: the deck spot on its side of the ship (nearest it), so it doesn't jump across the deck;
        /// the seat itself on a ship with no deck spots.
        /// </summary>
        private static Transform LandingSpot(Ship ship, ShipSeats.Seat seat, Vector3 me)
        {
            List<ShipSeats.Seat> all = ShipSeats.For(ship);
            Transform best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < all.Count; i++)
            {
                ShipSeats.Seat s = all[i];
                if (s.Point == null || !string.IsNullOrEmpty(s.Anim)) continue; // deck spots only, not chairs
                float d = Geo.FlatLen(s.Point.position - me);
                if (d < bestD) { bestD = d; best = s.Point; }
            }
            return best != null ? best : seat.Point;
        }
    }
}
