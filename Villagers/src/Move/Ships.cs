using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.15.0: the places on a ship where villagers can ride. The ship's own seats come first (if it has any), then
    /// spots on the deck, found once per ship by looking down at its deck from above. The deck spots are small empty
    /// objects parented to the ship, so they move with it, and they keep clear of the helm.
    /// </summary>
    internal static class ShipSeats
    {
        internal class Seat
        {
            public Component On;
            public Transform Point;
            public string Anim;
            public Vector3 Detach;
        }

        private static readonly Dictionary<int, List<Seat>> s_seats = new Dictionary<int, List<Seat>>();

        /// <summary>0.17.1: leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_seats.Clear();
        }


        // 0.27.0: reused buffers for the physics checks below (none of them nest).
        private static readonly Collider[] s_cols = new Collider[64];
        private static readonly RaycastHit[] s_rays = new RaycastHit[32];

        /// <summary>The ship this player is on, or null.</summary>
        public static Ship LeaderShip(Player leader)
        {
            if (leader == null) return null;
            Ship standing = leader.GetStandingOnShip();
            if (standing != null) return standing;
            int n = Physics.OverlapSphereNonAlloc(leader.transform.position, 4f, s_cols);
            for (int i = 0; i < n; i++)
            {
                Collider c = s_cols[i];
                Ship s = c != null ? c.GetComponentInParent<Ship>() : null;
                if (s != null && s.m_players.Contains(leader)) return s;
            }
            return null;
        }

        public static List<Seat> For(Ship ship)
        {
            int key = ship.GetInstanceID();
            if (s_seats.TryGetValue(key, out List<Seat> list) && list.All(x => x.Point != null)) return list;
            if (s_seats.Count > 20)
                foreach (int old in s_seats.Where(kv => kv.Value.Any(x => x.Point == null)).Select(kv => kv.Key).ToList())
                    s_seats.Remove(old);
            list = Build(ship);
            s_seats[key] = list;
            VLog.Info($"Found {list.Count} places to ride on {ship.name}");
            return list;
        }

        private static List<Seat> Build(Ship ship)
        {
            var list = new List<Seat>();
            Vector3 helm = new Vector3(float.MaxValue, 0f, 0f);
            ShipControlls controls = ship.GetComponentInChildren<ShipControlls>();
            if (controls != null)
            {
                Transform at = controls.m_attachPoint; // 0.102.4: directly (was Traverse)
                helm = at != null ? at.position : controls.transform.position;
            }

            // The ship's own seats.
            foreach (Chair chair in ship.GetComponentsInChildren<Chair>())
            {
                if (chair == null) continue;
                Transform point = chair.m_attachPoint; // 0.102.4: directly (was Traverse)
                if (point == null) continue;
                string anim = chair.m_attachAnimation;
                Vector3 detach = chair.m_detachOffset;
                list.Add(new Seat { On = chair, Point = point, Anim = string.IsNullOrEmpty(anim) ? "attach_chair" : anim, Detach = detach });
            }

            // Spots on the deck.
            BoxCollider box = ship.m_floatCollider;
            if (box == null) return list;
            Transform bt = box.transform;
            Vector3 center = box.center, size = box.size;
            float waterline = bt.TransformPoint(center).y;
            var spots = new List<Vector3>();
            const float step = 1.1f;
            for (float x = -size.x / 2f + 0.5f; x <= size.x / 2f - 0.5f + 0.01f; x += step)
            {
                for (float z = -size.z / 2f + 0.7f; z <= size.z / 2f - 0.7f + 0.01f; z += step)
                {
                    Vector3 top = bt.TransformPoint(new Vector3(center.x + x, center.y + size.y / 2f, center.z + z)) + Vector3.up * 4f;
                    if (!DeckBelow(ship, top, waterline, out Vector3 deck)) continue;
                    if (Vector3.Distance(deck, helm) < 1.6f) continue;
                    if (list.Any(s => Vector3.Distance(s.Point.position, deck) < 1f)) continue;
                    if (!Headroom(ship, deck)) continue;
                    spots.Add(deck);
                }
            }
            Vector3 middle = bt.TransformPoint(center);
            foreach (Vector3 deck in spots.OrderBy(d => Vector3.Distance(new Vector3(d.x, middle.y, d.z), middle)))
            {
                var go = new GameObject("vlg_deck_spot");
                go.transform.SetParent(ship.transform, false);
                go.transform.position = deck + Vector3.up * 0.05f;
                go.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(ship.transform.forward, Vector3.up).normalized, Vector3.up);
                list.Add(new Seat { On = go.transform, Point = go.transform, Anim = "", Detach = Vector3.zero });
            }
            return list;
        }

        /// <summary>The highest flat part of this ship straight below 'from'.</summary>
        private static bool DeckBelow(Ship ship, Vector3 from, float waterline, out Vector3 deck)
        {
            deck = Vector3.zero;
            float best = float.MinValue;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, s_rays, 9f);
            for (int i = 0; i < n; i++)
            {
                RaycastHit hit = s_rays[i];
                if (hit.collider == null || hit.collider.isTrigger || hit.normal.y < 0.7f) continue;
                if (hit.collider.GetComponentInParent<Ship>() != ship) continue;
                if (hit.point.y > waterline + 3f) continue; // the top of a mast or a sail, not the deck
                if (hit.point.y > best) { best = hit.point.y; deck = hit.point; }
            }
            return best > float.MinValue;
        }

        /// <summary>Room to stand: nothing of the ship's own (a mast, a crate, a rail) in the way at body height.</summary>
        private static bool Headroom(Ship ship, Vector3 deck)
        {
            int n = Physics.OverlapSphereNonAlloc(deck + Vector3.up * 1f, 0.35f, s_cols);
            for (int i = 0; i < n; i++)
            {
                Collider c = s_cols[i];
                if (c == null || c.isTrigger) continue;
                if (c.GetComponentInParent<Character>() != null) continue;
                if (c.GetComponentInParent<Ship>() == ship) return false;
            }
            return true;
        }
    }

    /// <summary>
    /// 0.15.0: riding the leader's ship. When the leader is on a ship and a follower is within BoardRange, the follower
    /// gets on and takes a place (a seat, or a spot on the deck), and is pinned there while the ship sails. Followers
    /// stay aboard while the leader swims or climbs back on, and get off next to the leader once the leader is on land.
    /// A villager told to wait while aboard stays on the ship.
    /// </summary>
    internal class AboardLayer : BrainLayer
    {
        public AboardLayer(Villager v) : base(v) { m_fight = new ShipFight(v); }
        private readonly ShipFight m_fight; // 0.125.0
        public override string Name => "aboard";

        private Ship m_ship;
        private ShipSeats.Seat m_seat;
        private int m_index;
        private float m_lastOnShip;

        public override bool Wants()
        {
            if (!VillagerConfig.FollowOnShips.Value || V.IsDown) return false;
            if (V.CurrentMode == Villager.Mode.Wait) return m_ship != null && m_ship;
            if (V.CurrentMode != Villager.Mode.Follow) return false;

            Player leader = V.FindOwnerPlayer();
            if (leader == null) return m_ship != null && m_ship; // the leader's game is out of reach for a moment
            Ship ship = ShipSeats.LeaderShip(leader);
            if (ship != null)
            {
                if (ship != m_ship)
                {
                    if (Vector3.Distance(V.transform.position, leader.transform.position) > VillagerConfig.BoardRange.Value) return false;
                    m_ship = ship;
                    m_seat = null;
                }
                m_lastOnShip = Time.time;
                m_index = Rank(leader.GetPlayerID());
                return ShipSeats.For(ship).Count > 0;
            }
            if (m_ship == null || !m_ship) return false;
            // Off the ship for now: swimming, climbing the ladder, a jump, a teleport.
            return leader.IsSwimming() || leader.InWater() || leader.IsTeleporting() || Time.time - m_lastOnShip < 2f;
        }

        public override bool Tick(float dt)
        {
            if (m_ship == null || !m_ship) return true;
            V.StopMoving();
            if (V.CurrentMode == Villager.Mode.Follow && m_fight.Tick(m_ship, dt)) return false; // 0.125.0: battle stations
            if (m_seat != null && m_seat.Point != null
                && V.m_pose.HoldSeat(m_seat.On, m_seat.Point, m_seat.Anim, m_seat.Detach, m_ship))
                return false;

            m_seat = null;
            List<ShipSeats.Seat> seats = ShipSeats.For(m_ship);
            for (int i = 0; i < seats.Count; i++)
            {
                ShipSeats.Seat s = seats[(m_index + i) % seats.Count];
                if (s.Point == null) continue;
                if (V.m_pose.HoldSeat(s.On, s.Point, s.Anim, s.Detach, m_ship))
                {
                    m_seat = s;
                    V.SetStatus("aboard");
                    return false;
                }
            }
            V.SetStatus("no room aboard");
            return true;
        }

        public override void Leave()
        {
            m_fight.Stop();
            m_ship = null;
            m_seat = null;
            if (!V.m_pose.Active) return;
            V.m_pose.Release(false);
            if (V.CurrentMode != Villager.Mode.Follow || V.IsDown) return;
            Player leader = V.FindOwnerPlayer();
            if (leader != null && ShipSeats.LeaderShip(leader) == null)
                V.TeleportTo(Villager.SpotBehind(leader.transform.position, leader.transform.forward));
        }

        /// <summary>This villager's place in line among the leader's followers, the same on every game (by ZDO id).</summary>
        private int Rank(long leaderId)
        {
            ZDOID mine = V.Zdo.m_uid;
            int rank = 0;
            foreach (Villager o in Villager.Instances)
            {
                if (o == null || o == V || !o.IsValid || o.OwnerId != leaderId || o.IsDown) continue;
                if (o.CurrentMode != Villager.Mode.Follow) continue;
                ZDOID other = o.Zdo.m_uid;
                if (other.UserID < mine.UserID || (other.UserID == mine.UserID && other.ID < mine.ID)) rank++;
            }
            return rank;
        }
    }
}
