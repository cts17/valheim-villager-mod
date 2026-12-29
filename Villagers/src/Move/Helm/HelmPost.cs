using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The companion's part in steering, from the aboard layer: walks to the rudder, takes it in the game's own pose, and stays
    /// there for as long as the ship's course names them. In a fight they keep the helm; only something within 3 m makes them
    /// swing, from where they stand. The game that runs the ship does the steering (ShipSteering).
    /// </summary>
    internal class HelmPost
    {
        private readonly Villager V;
        public HelmPost(Villager v) { V = v; }

        private Ship m_ship;
        private bool m_there;
        private float m_notBefore;             // the helm couldn't be taken: not again before this
        private ShipSeats.Seat m_seat, m_spot; // the rudder in its pose; the same place, standing free to fight

        /// <summary>True while they're the helmsman (the aboard layer then keeps out of the way).</summary>
        public bool Tick(Ship ship, ShipFight fight, float dt)
        {
            ShipControlls helm = ship.m_shipControlls;
            if (helm == null || helm.m_attachPoint == null || Time.time < m_notBefore || !ShipCourse.Wants(ship, V)) { Stop(); return false; }
            if (m_ship != ship)
            {
                Stop();
                fight.Stop();
                V.m_boarding.Stop();
                m_ship = ship;
                m_seat = new ShipSeats.Seat { On = helm, Point = helm.m_attachPoint, Anim = helm.m_attachAnimation, Detach = helm.m_detachOffset };
                m_spot = new ShipSeats.Seat { On = helm.m_attachPoint, Point = helm.m_attachPoint, Anim = "", Detach = Vector3.zero };
            }
            if (!m_there)
            {
                if (VillagerConfig.BoardOnFoot.Value)
                {
                    if (V.m_pose.Active && V.m_pose.On != helm && !V.m_boarding.Busy) V.m_pose.Release(false); // up off their seat
                    if (V.m_boarding.Tick(ship, m_seat, dt) == Boarding.Result.Going) { V.SetStatus("going to the helm"); return true; }
                    V.m_boarding.Stop();
                }
                V.StopMoving();
            }
            if (m_there && fight.TickAt(ship, m_spot, dt)) return true;
            if (!V.m_pose.HoldSeat(m_seat.On, m_seat.Point, m_seat.Anim, m_seat.Detach, ship))
            {
                m_notBefore = Time.time + 3f;
                Stop();
                return false;
            }
            if (!m_there)
            {
                m_there = true;
                if (!ShipCourse.Flag(V)) Speech.Say(V, "I have the helm."); // not again when only the PC running them changed
            }
            ShipCourse.SetFlag(V, true);
            ZDO z = ShipCourse.ZdoOf(ship);
            if (ShipCourse.RouteAt(z) != 0L && ShipCourse.Most(z) != HelmRules.Stop) V.SetStatus("at the helm, sailing to " + ShipCourse.To(z));
            else V.SetStatus(ShipCourse.Most(z) == HelmRules.Stop ? "at the helm, waiting for a course" : "at the helm, holding " + CourseRules.Compass(ShipCourse.Head(z)));
            return true;
        }

        /// <summary>Off the helm; the aboard layer seats them again, or takes them ashore.</summary>
        public void Stop()
        {
            ShipCourse.SetFlag(V, false);
            if (m_ship == null) return;
            m_ship = null;
            m_there = false;
            m_seat = m_spot = null;
            V.m_boarding.Stop();
        }
    }
}
