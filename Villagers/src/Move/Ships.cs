using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The places on a ship where villagers can ride. The ship's own seats come first (if it has any), then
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

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_seats.Clear();
        }


        // reused buffers for the physics checks below (none of them nest).
        private static readonly Collider[] s_cols = new Collider[64];
        private static readonly RaycastHit[] s_rays = new RaycastHit[32];

        /// <summary>The ship this player is on, or null.</summary>
        public static Ship LeaderShip(Player leader)
        {
            if (leader == null) return null;
            Ship standing = leader.GetStandingOnShip();
            if (standing != null) return standing;
            // Through the few ships there are: every follower asks each time it thinks, on dry land too, and in a crowded base the
            // ship could be left out of what a search round the leader holds. (Near it: a list may still have one who teleported off.)
            foreach (IMonoUpdater u in Ship.Instances)
                if (u is Ship s && s && s.m_players.Contains(leader) && (s.transform.position - leader.transform.position).sqrMagnitude < 25f * 25f) return s;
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
            return list;
        }

        private static List<Seat> Build(Ship ship)
        {
            var list = new List<Seat>();
            Vector3 helm = new Vector3(float.MaxValue, 0f, 0f);
            ShipControlls controls = ship.GetComponentInChildren<ShipControlls>();
            if (controls != null)
            {
                Transform at = controls.m_attachPoint; // directly
                helm = at != null ? at.position : controls.transform.position;
            }

            // The ship's own seats.
            foreach (Chair chair in ship.GetComponentsInChildren<Chair>())
            {
                if (chair == null) continue;
                Transform point = chair.m_attachPoint; // directly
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
    /// Riding the leader's ship. When the leader is on a ship and a follower is within BoardRange, the follower
    /// gets on and takes a place (a seat, or a spot on the deck), and is pinned there while the ship sails: it runs
    /// there, jumps aboard and walks to its place (Boarding). Followers stay aboard while the leader swims or climbs back
    /// on, and once the leader is on land they walk to the rail on the leader's side and jump ashore (put down behind the
    /// leader at once when they can't). A villager told to wait while aboard stays on the ship.
    /// </summary>
    internal class AboardLayer : BrainLayer
    {
        public AboardLayer(Villager v) : base(v) { m_fight = new ShipFight(v); m_helm = new HelmPost(v); }
        private readonly ShipFight m_fight;
        private readonly HelmPost m_helm; // steering her, when the player asked for it
        public override string Name => "aboard";

        private Ship m_ship;
        private ShipSeats.Seat m_seat;
        private int m_index;
        private float m_lastOnShip;
        private bool m_leaving; // the leader is ashore: getting off on foot
        private float m_helped; // helping someone aboard up, this long
        private HelpHits m_helpHits;

        public override bool Wants()
        {
            if (!VillagerConfig.FollowOnShips.Value || V.IsDown) return false;
            if (V.CurrentMode == Villager.Mode.Wait) return WaitsAboard();
            if (V.CurrentMode != Villager.Mode.Follow) return false;

            Player leader = V.FindOwnerPlayer();
            if (leader == null) return m_ship != null && m_ship; // the leader's game is out of reach for a moment
            Ship ship = ShipSeats.LeaderShip(leader);
            if (ship != null)
            {
                if (m_leaving) { m_leaving = false; V.m_boarding.Stop(); } // the leader is back aboard
                if (ship != m_ship)
                {
                    // one on a town visit gets on from anywhere in the settlement (seated at once if it's too far to run)
                    if (Vector3.Distance(V.transform.position, leader.transform.position) > VillagerConfig.BoardRange.Value && !V.InTownWith(leader.transform.position)) return false;
                    m_ship = ship;
                    m_seat = null;
                }
                m_lastOnShip = Time.time;
                m_index = Rank(leader.GetPlayerID());
                return ShipSeats.For(ship).Count > 0;
            }
            if (m_ship == null || !m_ship) return false;
            // Off the ship for now: swimming, climbing the ladder, a jump, a teleport.
            if (leader.IsSwimming() || leader.InWater() || leader.IsTeleporting() || Time.time - m_lastOnShip < 2f) return true;
            // ashore: it gets off on foot and comes after the leader (BoardOnFoot); otherwise the layer lets go and puts it ashore
            if (m_leaving) return true;
            if (!VillagerConfig.BoardOnFoot.Value || !(V.m_pose.Active || Pose.ShipUnder(V.transform.position) == m_ship)) return false;
            m_leaving = true;
            m_helm.Stop();
            m_fight.Stop();
            return true;
        }

        /// <summary>
        /// Told to wait on a ship: which one is only kept in memory, so after a reload, on another game, or up again after being
        /// knocked out, it's the one they stand on. Looked for once a second.
        /// </summary>
        private bool WaitsAboard()
        {
            if (m_ship != null && m_ship) return true;
            m_ship = null;
            if (Time.time < m_deckLook) return false;
            m_deckLook = Time.time + 1f;
            // sent somewhere, or called to you: they're to get off
            if (Pointing.Busy(V) || Orders.GatherActive(V, out _)) return false;
            Vector3 me = V.transform.position;
            Ship ship = StandsOn(me);
            if (ship == null) return false;
            List<ShipSeats.Seat> seats = ShipSeats.For(ship);
            if (seats.Count == 0) return false;
            m_ship = ship;
            m_seat = null;
            m_index = 0; // the place nearest to where they stand
            for (int i = 1; i < seats.Count; i++)
                if (seats[i].Point != null && (seats[m_index].Point == null
                    || (seats[i].Point.position - me).sqrMagnitude < (seats[m_index].Point.position - me).sqrMagnitude)) m_index = i;
            return true;
        }
        private float m_deckLook;

        /// <summary>The ship right under their feet: not one moored beneath the dock they're on.</summary>
        private static Ship StandsOn(Vector3 pos)
        {
            int n = Physics.RaycastNonAlloc(pos + Vector3.up * 0.5f, Vector3.down, s_down, 1.5f);
            Collider under = null;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                Collider c = s_down[i].collider;
                if (c == null || c.isTrigger || s_down[i].distance >= best || c.GetComponentInParent<Character>() != null) continue;
                best = s_down[i].distance;
                under = c;
            }
            return under != null ? under.GetComponentInParent<Ship>() : null;
        }
        private static readonly RaycastHit[] s_down = new RaycastHit[16];

        public override bool Tick(float dt)
        {
            if (m_ship == null || !m_ship) { m_leaving = false; V.m_boarding.Stop(); return true; }
            if (m_leaving && V.CurrentMode != Villager.Mode.Follow) { m_leaving = false; V.m_boarding.Stop(); } // told to wait: stays aboard
            if (m_leaving)
            {
                Player leader = V.FindOwnerPlayer();
                Boarding.Result off = V.m_boarding.TickOff(m_ship, leader, dt);
                if (off == Boarding.Result.Going) return false;
                // ashore on its own feet, or (no ground within a jump, the ship moving off, stuck) put ashore behind you
                m_leaving = false;
                V.m_boarding.Stop();
                if (off == Boarding.Result.GaveUp) PutAshore(true);
                m_ship = null;
                m_seat = null;
                return true;
            }
            if (V.m_pose.Active && HelpAboard(dt)) return false;
            if (V.CurrentMode == Villager.Mode.Follow && m_helm.Tick(m_ship, m_fight, dt)) return false; // stays at the helm in a fight too
            if (V.CurrentMode != Villager.Mode.Follow) m_helm.Stop();
            // battle stations, once aboard (one still on the shore gets on first)
            if (V.CurrentMode == Villager.Mode.Follow && !V.m_boarding.Busy && m_fight.Tick(m_ship, dt))
            {
                V.m_boarding.Stop();
                return false;
            }
            // seated already: kept there
            if (m_seat != null && m_seat.Point != null && V.m_pose.On == m_seat.On
                && V.m_pose.HoldSeat(m_seat.On, m_seat.Point, m_seat.Anim, m_seat.Detach, m_ship))
            {
                V.m_boarding.Stop();
                return false;
            }

            // on the way: runs and jumps aboard, then walks to its seat (off a battle station, only the walk)
            if (m_seat == null || m_seat.Point == null || Pose.Taken(m_seat.On, V)) m_seat = FreeSeat();
            if (m_seat != null && VillagerConfig.BoardOnFoot.Value)
            {
                if (V.m_pose.Active && V.m_pose.On != m_seat.On && !V.m_boarding.Busy) V.m_pose.Release(false); // standing at the rail
                if (V.m_boarding.Tick(m_ship, m_seat, dt) == Boarding.Result.Going) return false;
            }

            V.StopMoving();
            if (m_seat != null && m_seat.Point != null
                && V.m_pose.HoldSeat(m_seat.On, m_seat.Point, m_seat.Anim, m_seat.Detach, m_ship))
            {
                V.SetStatus("aboard");
                return false;
            }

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

        /// <summary>
        /// A player down on the deck. Nobody walks about aboard, so the companion nearest to them helps from its own place, for
        /// as long as it would take kneeling, on the same terms.
        /// </summary>
        private bool HelpAboard(float dt)
        {
            Player down = PlayerDown.ToHelpAboard(V, m_ship);
            if (down == null)
            {
                if (m_helped > 0f) { m_helped = 0f; PlayerDown.Unclaim(V.m_humanoid); }
                return false;
            }
            V.m_pose.Keep();
            PlayerDown.Claim(V.m_humanoid, down);
            if (m_helped <= 0f || m_helpHits.TooMuch(V.m_humanoid.GetHealth(), V.m_humanoid.GetMaxHealth()))
            {
                m_helped = 0f;
                m_helpHits.Start(V.m_humanoid.GetHealth());
            }
            m_helped += dt;
            V.SetStatus($"helping {down.GetPlayerName()} up");
            if (m_helped < KnockOut.HelpSeconds(V)) return true;
            m_helped = 0f;
            PlayerDown.Unclaim(V.m_humanoid);
            PlayerDown.AskRevive(down, V.VName, Specialisations.Has(V, Specialisations.Path.Reviver) ? 0.5f : -1f);
            return true;
        }

        /// <summary>The first free place in this villager's turn (the same order the seats are taken in).</summary>
        private ShipSeats.Seat FreeSeat()
        {
            List<ShipSeats.Seat> seats = ShipSeats.For(m_ship);
            for (int i = 0; i < seats.Count; i++)
            {
                ShipSeats.Seat s = seats[(m_index + i) % seats.Count];
                if (s.Point != null && !Pose.Taken(s.On, V)) return s;
            }
            return null;
        }

        public override void Leave()
        {
            m_helm.Stop();
            m_fight.Stop();
            V.m_boarding.Stop();
            if (m_helped > 0f) { m_helped = 0f; PlayerDown.Unclaim(V.m_humanoid); }
            m_leaving = false;
            m_ship = null;
            m_seat = null;
            PutAshore();
        }

        /// <summary>
        /// Off its seat and, once you're on land, put down behind you at once. stillAboard: it already got up to walk
        /// off and couldn't, so it goes even though it isn't seated any more.
        /// </summary>
        private void PutAshore(bool stillAboard = false)
        {
            if (!V.m_pose.Active && !stillAboard) return;
            if (V.m_pose.Active) V.m_pose.Release(false);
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
