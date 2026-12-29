using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Fighting from your ship. While something hostile is within ShipShootRange of the ship, archers and mages
    /// stand at a deck spot on its side with a clear line and shoot; a tank with a shield stands at the deck spot nearest
    /// the bow and blocks; healers and melee fighters stay seated, unless an enemy comes within 3 m (a drake, a mosquito
    /// over the deck), when they stand where they are and swing. Held on their spot all the while (no walking, dodging or
    /// backing off, and no being knocked overboard), turned to face the enemy. Five quiet seconds and they sit again.
    /// Passive followers stay seated.
    /// </summary>
    internal class ShipFight
    {
        private readonly Villager V;
        public ShipFight(Villager v) { V = v; }

        private ShipSeats.Seat m_station;
        private float m_lookAt, m_lastThreat = -100f;

        /// <summary>From the aboard layer. True while at battle stations (the layer then keeps out of the way).</summary>
        public bool Tick(Ship ship, float dt)
        {
            if (!VillagerConfig.ShipCombat.Value || ship == null || V.IsDown || Stances.Active(V) == Stances.Stance.Passive) return Stop();
            float range = Mathf.Clamp(VillagerConfig.ShipShootRange.Value, 10f, 60f);
            if (Time.time >= m_lookAt)
            {
                m_lookAt = Time.time + 0.5f;
                if (Threats.Near(ship.transform.position, range).Count > 0) m_lastThreat = Time.time;
            }
            if (Time.time - m_lastThreat > 5f) return Stop();

            CombatRole.Role role = CombatRole.Effective(V);
            bool shooter = role == CombatRole.Role.Archer || role == CombatRole.Role.Mage;
            bool tank = role == CombatRole.Role.Tank;
            bool close = !shooter && !tank && Threats.Near(V.transform.position, 3f).Count > 0;
            if (!shooter && !tank && !close) return Stop();

            if (m_station == null || m_station.Point == null)
            {
                m_station = close ? NearestSpot(ship) : PickSpot(ship, tank, range);
                if (m_station == null) return Stop();
                if (tank || shooter) Hugin.Tip(Hugin.ShipFight);
            }
            if (!V.m_pose.HoldSeat(m_station.On, m_station.Point, "", Vector3.zero, ship)) { m_station = null; return Stop(); }
            V.m_combat.Pinned = true;
            V.m_combat.Deck = ship.m_body;
            V.Zdo.Set(K_Stations, true);
            V.m_combat.Think();
            if (V.m_combat.Target != null) V.m_combat.Tick(dt);
            else V.SetStatus("on watch at the rail");
            return true;
        }

        /// <summary>
        /// For the companion at the helm: they hold their place, and swing or shoot only at what comes within 3 m. True while
        /// something is that close, and for a moment after.
        /// </summary>
        public bool TickAt(Ship ship, ShipSeats.Seat spot, float dt)
        {
            if (!VillagerConfig.ShipCombat.Value || V.IsDown || Stances.Active(V) == Stances.Stance.Passive) return Stop();
            if (Time.time >= m_lookAt)
            {
                m_lookAt = Time.time + 0.25f;
                if (Threats.Near(V.transform.position, 3f).Count > 0) m_lastThreat = Time.time;
                else if (m_station != spot) m_lastThreat = -100f; // something further off, from before they took the helm
            }
            if (Time.time - m_lastThreat > 2f) return Stop();
            if (!V.m_pose.HoldSeat(spot.On, spot.Point, "", Vector3.zero, ship)) return Stop();
            m_station = spot;
            V.m_combat.Pinned = true;
            V.m_combat.Deck = ship.m_body;
            V.m_combat.Think();
            if (V.m_combat.Target != null) V.m_combat.Tick(dt);
            else V.SetStatus("at the helm");
            return true;
        }

        internal static readonly int K_Stations = "vlg_stations".GetStableHashCode();

        /// <summary>Back to its seat (the aboard layer seats it again).</summary>
        public bool Stop()
        {
            if (m_station == null && !V.m_combat.Pinned) return false;
            m_station = null;
            V.m_combat.Pinned = false;
            V.m_combat.Deck = null;
            V.m_combat.Leave();
            if (V.IsValid && V.Zdo.GetBool(K_Stations, false)) V.Zdo.Set(K_Stations, false);
            return false;
        }

        private IEnumerable<ShipSeats.Seat> FreeDeckSpots(Ship ship) =>
            ShipSeats.For(ship).Where(s => s.Point != null && string.IsNullOrEmpty(s.Anim) && !Pose.Taken(s.On, V));

        private ShipSeats.Seat NearestSpot(Ship ship) =>
            FreeDeckSpots(ship).OrderBy(s => (s.Point.position - V.transform.position).sqrMagnitude).FirstOrDefault();

        /// <summary>The tank: the free spot furthest toward the bow. A shooter: a free spot with a clear line to the nearest threat, high and on its side.</summary>
        private ShipSeats.Seat PickSpot(Ship ship, bool tank, float range)
        {
            List<ShipSeats.Seat> free = FreeDeckSpots(ship).ToList();
            if (free.Count == 0) return null;
            Vector3 c = ship.transform.position;
            if (tank) return free.OrderByDescending(s => Vector3.Dot(s.Point.position - c, ship.transform.forward)).First();
            Character threat = Threats.Near(c, range).Select(e => e.C).Where(x => x != null)
                .OrderBy(x => (x.transform.position - c).sqrMagnitude).FirstOrDefault();
            if (threat == null) return NearestSpot(ship);
            Vector3 at = threat.GetCenterPoint();
            ShipSeats.Seat best = null;
            float bestScore = float.MaxValue;
            foreach (ShipSeats.Seat s in free)
            {
                Vector3 eye = s.Point.position + Vector3.up * 1.6f;
                bool clear = !Physics.Linecast(eye, at, Mover.SolidMask, QueryTriggerInteraction.Ignore); // the ship's own hull and rails count
                float score = (clear ? 0f : 1000f) + Vector3.Distance(s.Point.position, at) - s.Point.position.y * 2f
                              + Vector3.Distance(s.Point.position, V.transform.position) * 0.3f;
                if (score < bestScore) { bestScore = score; best = s; }
            }
            return best;
        }
    }
}
