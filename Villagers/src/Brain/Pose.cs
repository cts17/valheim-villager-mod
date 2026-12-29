using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Lying in a bed and sitting on a chair, with the player's own animations ("attach_bed", "attach_chair").
    /// The villager's body is pinned to the bed's or chair's attach point, the piece's colliders stop pushing it away,
    /// and the animation flag is synced to everyone through the villager's ZDO, so other players see it too.
    ///
    /// Whoever wants the pose calls Hold every time it thinks (the routine for beds and tavern chairs, the trader for its
    /// seat). Once nobody has held it for a second, for whatever reason (a fight, morning, a new job, an order), the
    /// villager gets up by itself. Only the game that runs the villager does any of this.
    /// </summary>
    internal class Pose
    {
        private const string AnimBed = "attach_bed";
        private const string AnimChair = "attach_chair";
        private const float LetGoAfter = 6.5f; // longer than the slowest work run (Brain: HeldEvery while in a pose, plus a little)

        // Pieces in use on this game: one villager to a bed or chair.
        private static readonly Dictionary<int, Villager> s_inUse = new Dictionary<int, Villager>();

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_inUse.Clear();
            s_seatPoints.Clear();
        }


        private readonly Villager V;
        // In a pose, kept apart from m_on: when the bed or chair is destroyed under them, Unity makes m_on read as null, and the
        // pose has to be let go of all the same (it left them lying in the air, or working while lying down).
        private bool m_active;
        private int m_onId; // for s_inUse, when the piece is gone
        private Component m_on;
        private Transform m_point;
        private Vector3 m_lift;       // used when the piece has no attach point of its own
        private Vector3 m_detach;
        private string m_anim;
        private Collider[] m_ignored;
        private float m_heldAt;
        private bool m_furniture;     // a bed or chair on land: getting up looks for a free spot (see Release)
        private Vector3 m_sitFrom;    // where it stood before lying or sitting down

        public Pose(Villager v) { V = v; }

        public bool Active => m_active;
        public Component On => m_on;
        public bool LyingDown => Active && m_anim == AnimBed;

        private static readonly List<Nearby.Entry> s_near = new List<Nearby.Entry>();

        /// <summary>True when another villager on this game is already lying or sitting on this piece.</summary>
        public static bool Taken(Component piece, Villager by)
        {
            if (piece == null) return false;
            if (s_inUse.TryGetValue(piece.GetInstanceID(), out Villager v) && v != null && v != by && v.m_pose.On == piece) return true;
            if (piece is ShipControlls) return false; // a player at the rudder is asked about first; one only standing there gets nudged aside
            // s_inUse only knows villagers run on this game. A player sitting there, or a villager run on another PC,
            // shows as someone already at the seat's attach point.
            Vector3 seat = SeatPoint(piece);
            Nearby.Near(seat, 1f, s_near); // only the characters around the seat
            for (int i = 0; i < s_near.Count; i++)
            {
                Character c = s_near[i].C;
                if (!c || c.IsDead() || (by != null && c == by.m_humanoid)) continue;
                Vector3 d = c.transform.position - seat;
                if (Mathf.Abs(d.y) < 1.2f && new Vector2(d.x, d.z).magnitude < 0.45f) return true;
            }
            return false;
        }

        private static readonly Dictionary<int, Transform> s_seatPoints = new Dictionary<int, Transform>();

        private static Vector3 SeatPoint(Component piece)
        {
            if (piece == null || !piece) return Vector3.zero;
            int id = piece.GetInstanceID();
            if (!s_seatPoints.TryGetValue(id, out Transform t) || (t == null && s_seatPoints.Count > 0))
            {
                t = null;
                if (piece is Chair ch) t = ch.m_attachPoint;
                else if (piece is ShipControlls helm) t = helm.m_attachPoint;
                else if (piece is Bed bed) t = bed.m_spawnPoint; // directly
                if (s_seatPoints.Count > 512) s_seatPoints.Clear();
                s_seatPoints[id] = t;
            }
            return t != null ? t.position : piece.transform.position;
        }

        /// <summary>Lie in this bed (call every tick while sleeping).</summary>
        public bool HoldBed(Bed bed)
        {
            if (bed == null) return false;
            if (m_on != bed)
            {
                if (!FromHere(bed)) return false;
                Transform point = bed.m_spawnPoint;
                if (!Begin(bed, point, point == null ? new Vector3(0f, 0.5f, 0f) : Vector3.zero, AnimBed, new Vector3(0f, 0.5f, 0f)))
                    return false;
                Landed(bed);
            }
            m_heldAt = Time.time;
            return true;
        }

        /// <summary>Straight into this bed from anywhere, with nobody awake to see it (the night being slept through).</summary>
        public bool LieIn(Bed bed)
        {
            if (bed == null) return false;
            if (m_on != bed)
            {
                Transform point = bed.m_spawnPoint;
                if (!Begin(bed, point, point == null ? new Vector3(0f, 0.5f, 0f) : Vector3.zero, AnimBed, new Vector3(0f, 0.5f, 0f))) return false;
                Landed(bed);
            }
            m_heldAt = Time.time;
            return true;
        }

        /// <summary>Where someone in this bed lies.</summary>
        public static Vector3 PlaceIn(Bed bed) => SeatPoint(bed);

        /// <summary>
        /// A bed or chair is used only from its own side: close, on its floor and in sight, never through a wall or
        /// from the floor below. Pieces aboard a ship are left to the ship's own seating.
        /// </summary>
        private bool FromHere(Component piece) =>
            OnShip(piece) || Furniture.UsableFrom(V.transform.position, piece, SeatPoint(piece), 3.5f);

        private static bool OnShip(Component piece) => piece.GetComponentInParent<Ship>() != null;

        // a bed or chair on land: where it stood, so getting up can go back there if nowhere closer is free.
        private void Landed(Component piece)
        {
            m_furniture = !OnShip(piece);
            m_sitFrom = m_sitFromPending;
        }
        private Vector3 m_sitFromPending;

        /// <summary>Sit on this chair (call every tick while sitting).</summary>
        public bool HoldChair(Chair chair)
        {
            if (chair == null) return false;
            if (m_on != chair)
            {
                if (!FromHere(chair)) return false;
                Transform point = chair.m_attachPoint; // directly
                string anim = chair.m_attachAnimation;
                Vector3 detach = chair.m_detachOffset;
                if (detach == Vector3.zero) detach = new Vector3(0f, 0.5f, 0.8f);
                if (!Begin(chair, point, point == null ? new Vector3(0f, 0.5f, 0f) : Vector3.zero,
                        string.IsNullOrEmpty(anim) ? AnimChair : anim, detach))
                    return false;
                Landed(chair);
            }
            m_heldAt = Time.time;
            return true;
        }

        // lying on the ground, knocked out. A small marker object stands in for the bed.
        private GameObject m_groundPoint;

        /// <summary>Lie on the ground where the villager is (call every tick while knocked out).</summary>
        public bool HoldGround()
        {
            if (m_groundPoint != null && m_on == m_groundPoint.transform)
            {
                m_heldAt = Time.time;
                return true;
            }
            if (m_groundPoint == null) m_groundPoint = new GameObject("vlg_down_point");
            m_groundPoint.transform.position = V.transform.position;
            m_groundPoint.transform.rotation = Quaternion.Euler(0f, V.transform.eulerAngles.y, 0f);
            Ship ship = ShipUnder(V.transform.position); // knocked out aboard: lies on the deck as the ship sails
            m_groundPoint.transform.SetParent(ship != null ? ship.transform : null, true);
            if (!Begin(m_groundPoint.transform, m_groundPoint.transform, new Vector3(0f, 0.1f, 0f), AnimBed, new Vector3(0f, 0.3f, 0f), ship))
                return false;
            m_heldAt = Time.time;
            return true;
        }

        /// <summary>
        /// Sit or stand on a ship (call every tick while aboard). The ship's colliders stop pushing the villager,
        /// and the pin follows the seat as the ship moves. An empty anim means standing on the deck.
        /// </summary>
        public bool HoldSeat(Component on, Transform point, string anim, Vector3 detach, Component ship)
        {
            if (on == null || point == null) return false;
            if (m_on != on)
            {
                if (!Begin(on, point, Vector3.zero, anim ?? "", detach, ship)) return false;
            }
            m_heldAt = Time.time;
            return true;
        }

        private bool Begin(Component on, Transform point, Vector3 lift, string anim, Vector3 detach, Component ignoreFrom = null)
        {
            if (!V.IsRunHere || Taken(on, V)) return false;
            Release(true);
            m_sitFromPending = V.transform.position; // after standing up from anything before

            m_active = true;
            m_onId = on.GetInstanceID();
            m_on = on;
            m_point = point != null ? point : on.transform;
            m_lift = lift;
            m_anim = anim;
            m_detach = detach;
            m_heldAt = Time.time;
            s_inUse[m_onId] = V;

            V.StopMoving();
            Character c = V.m_humanoid;
            m_ignored = (ignoreFrom != null ? ignoreFrom : on).GetComponentsInChildren<Collider>();
            if (c.m_collider != null)
                foreach (Collider col in m_ignored)
                    if (col != null) Physics.IgnoreCollision(c.m_collider, col, true);
            if (c.m_body != null) c.m_body.useGravity = false;
            Pin();
            if (c.m_zanim != null && !string.IsNullOrEmpty(m_anim)) c.m_zanim.SetBool(m_anim, true);
            return true;
        }

        /// <summary>Stays as it is a while longer: whoever holds the pose is paused for a talk (Social).</summary>
        public void Keep() { if (Active) m_heldAt = Time.time; }

        /// <summary>Called every frame by the villager (LateUpdate) on the game that runs it.</summary>
        public void LateTick()
        {
            if (!Active) return;
            if (m_on == null || !m_on || m_point == null || !m_point || Time.time - m_heldAt > LetGoAfter
                || V.m_humanoid.IsDead() || !V.IsRunHere)
            {
                Release(true);
                return;
            }
            Pin();
        }

        /// <summary>The ship under this spot (its deck within 3 m below), or null.</summary>
        internal static Ship ShipUnder(Vector3 pos)
        {
            int n = Physics.RaycastNonAlloc(pos + Vector3.up * 0.5f, Vector3.down, s_down, 3.5f);
            for (int i = 0; i < n; i++)
            {
                Ship s = s_down[i].collider != null ? s_down[i].collider.GetComponentInParent<Ship>() : null;
                if (s != null) return s;
            }
            return null;
        }
        private static readonly RaycastHit[] s_down = new RaycastHit[8];

        // standing on a deck spot in a fight, turned to face the enemy (the spot itself keeps its heading).
        private Vector3 m_face;
        public void SetFace(Vector3 dir) { dir.y = 0f; m_face = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.zero; }

        private void Pin()
        {
            Character c = V.m_humanoid;
            Vector3 pos = m_point.position + m_point.rotation * m_lift;
            Quaternion rot = m_face != Vector3.zero ? Quaternion.LookRotation(m_face, Vector3.up) : m_point.rotation;
            V.transform.position = pos;
            V.transform.rotation = rot;
            if (c.m_body != null)
            {
                c.m_body.position = pos;
                c.m_body.rotation = rot;
                c.m_body.linearVelocity = Vector3.zero;
                c.m_body.angularVelocity = Vector3.zero;
            }
        }

        /// <summary>Gets up. standUp moves the villager off the piece, as a player gets out of bed.</summary>
        public void Release(bool standUp)
        {
            if (!Active) return;
            Character c = V.m_humanoid;
            if (c != null)
            {
                if (c.m_zanim != null && V.IsRunHere && !string.IsNullOrEmpty(m_anim)) c.m_zanim.SetBool(m_anim, false);
                if (c.m_collider != null && m_ignored != null)
                    foreach (Collider col in m_ignored)
                        if (col != null) Physics.IgnoreCollision(c.m_collider, col, false);
                if (c.m_body != null) c.m_body.useGravity = true;
                if (standUp && m_point != null && m_point && V.IsRunHere)
                {
                    Vector3 pos = m_point.position + m_point.rotation * m_detach;
                    if (m_furniture && m_on != null && m_on) pos = GetUpSpot(pos);
                    V.transform.position = pos;
                    if (c.m_body != null) c.m_body.position = pos;
                }
            }
            if (s_inUse.TryGetValue(m_onId, out Villager v) && v == V) s_inUse.Remove(m_onId);
            if (m_groundPoint != null && m_on == m_groundPoint.transform)
            {
                Object.Destroy(m_groundPoint);
                m_groundPoint = null;
            }
            m_active = false;
            m_on = null;
            m_point = null;
            m_furniture = false;
            m_ignored = null;
            m_anim = null;
            m_face = Vector3.zero;
        }

        /// <summary>
        /// Where to stand on getting up from a bed or chair: the piece's own getting-up spot when there is ground under
        /// it on the same floor, room for a body and no wall between it and the seat; else the free spot round the seat
        /// nearest to it; else back where the villager stood to sit down; else the piece's own spot as before.
        /// </summary>
        private Vector3 GetUpSpot(Vector3 want)
        {
            try
            {
                Vector3 at = m_point.position;
                Vector3? foot = Furniture.StandAt(m_on, at, want) ?? Furniture.SpotBy(m_on, at, want);
                if (foot.HasValue) return foot.Value + Vector3.up * 0.05f;
                if (Geo.FlatLen(m_sitFrom - at) < 4f && Mover.SameFloor(m_sitFrom, at)) return m_sitFrom;
            }
            catch (System.Exception e) { VLog.Once("pose-getup", "Couldn't find a spot to get up to: " + e.Message); }
            return want;
        }

        /// <summary>
        /// When this game starts running the villager: clear a bed or chair animation left in the saved ZDO
        /// (saved mid-sleep, or set by the game that ran it before). The routine lays it down again if it should be.
        /// </summary>
        public void ClearStale()
        {
            if (Active) return;
            StandLocally(V);
            if (V.IsValid && V.m_nview.IsOwner()) StandInSave(V.Zdo);
        }

        // the player body's poses that leave a villager on the ground or a seat: lying, sitting, and the sit-up a
        // player does on spawning ("wakeup"), which a freshly made villager copy would otherwise start in.
        private static readonly string[] s_downPoses = { AnimBed, AnimChair, "wakeup" };
        private const int AnimKey = 438569; // the game's ZDO key base for a synced animation flag (ZSyncAnimation)

        /// <summary>
        /// Standing, in the save data: what every game shows a villager copy it doesn't run, and what a copy made fresh
        /// (after a portal, or coming back into range) starts in. The game's own setter writes only when its body's flag
        /// changes, so a flag left on in the save data by a game that no longer runs the villager is never cleared by it.
        /// </summary>
        internal static void StandInSave(ZDO z)
        {
            if (z == null || !z.IsValid()) return;
            foreach (string pose in s_downPoses)
            {
                int key = AnimKey + Animator.StringToHash(pose);
                if (z.GetInt(key, -1) != 0) z.Set(key, 0); // a missing flag too: a copy that doesn't run it reads the body's default
            }
        }

        /// <summary>Standing on this game's copy of the body.</summary>
        internal static void StandLocally(Villager v)
        {
            Animator a = v != null && v.m_humanoid != null ? v.m_humanoid.m_animator : null;
            if (a == null || a.runtimeAnimatorController == null) return;
            foreach (string pose in s_downPoses)
                if (HasBool(a, pose) && a.GetBool(pose)) a.SetBool(pose, false);
        }

        private static HashSet<string> s_bools;
        private static bool HasBool(Animator a, string name)
        {
            if (s_bools == null)
            {
                s_bools = new HashSet<string>();
                foreach (AnimatorControllerParameter p in a.parameters)
                    if (p.type == AnimatorControllerParameterType.Bool) s_bools.Add(p.name);
            }
            return s_bools.Contains(name);
        }
    }
}
