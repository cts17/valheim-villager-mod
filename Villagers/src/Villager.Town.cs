using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A town visit (TownVisits). Once you've been inside a settlement stone's area for a few seconds, your companions
    /// stop following you round it: each does the "Get ready" errands on its own (mends its gear at the settlement's
    /// stations, packs healing meads, what's in its quick slots, food and arrows from its chests), then goes to the
    /// Tavern and sits down (by the settlement stone when there's no Tavern) until you're done.
    ///
    /// When you leave the settlement's area they come after you: a sprint, and the usual catch-up brings any that are
    /// far behind to your side. Through a portal they come wherever they are in the settlement (Travel). On your ship
    /// they board from anywhere in it (AboardLayer). Fights still come first. "Follow me" on the wheel or the call key
    /// has them follow you again until you leave.
    /// Only the game that runs the villager does any of this.
    /// </summary>
    public partial class Villager
    {
        public const string TownOffRpc = "VLG_TownOff";

        private const float TownSettleSeconds = 5f;   // you've stayed this long: not just passing through
        private const float TownLeaveMargin = 8f;     // past the stone's range by this much: you've left
        private const float TownReach = 15f;          // a companion this far outside the range still comes in

        private SettlementBanner m_town;      // the settlement it's waiting for you in
        private SettlementBanner m_townSeen;  // the settlement you're in, and since when
        private float m_townSeenAt;
        private SettlementBanner m_townOff;   // told to follow you round this one
        private Chair m_townChair;
        private Vector3? m_townSpot;
        private float m_townPickAt;

        /// <summary>On a town visit: not following you round the settlement.</summary>
        internal bool InTown => m_town != null;

        /// <summary>On a town visit in the settlement that takes in this spot (your ship at its dock, say).</summary>
        internal bool InTownWith(Vector3 pos) => m_town != null && InTownArea(m_town, pos, TownLeaveMargin);

        private static float s_townToldAt = -100f;

        /// <summary>The settlement whose area takes in this spot, with a margin (for a companion near its edge).</summary>
        internal static bool InTownArea(SettlementBanner b, Vector3 pos, float margin) =>
            b != null && b && Vector3.Distance(b.transform.position, pos) <= b.Range + margin;

        /// <summary>From the follow layer, before anything else a follower does. True while it's on a town visit.</summary>
        internal bool TownTick(float dt)
        {
            if (!VillagerConfig.TownVisits.Value || CurrentMode != Mode.Follow || !IsRunHere || IsDown)
            {
                EndTown(false);
                return false;
            }
            Player leader = FindOwnerPlayer();
            if (leader == null) return m_town != null && TownWait(dt); // your game is out of reach for a moment
            Vector3 lp = leader.transform.position;

            if (m_town != null)
            {
                // left: past the stone's range, or into a dungeon or house interior somewhere else
                if (!m_town || (!leader.IsTeleporting() && !InTownArea(m_town, lp, TownLeaveMargin)))
                {
                    EndTown(true);
                    return false;
                }
                if (m_readyUntil > 0f && ReadyTick(dt)) return true; // its errands
                return TownWait(dt);
            }

            // not on a visit: is there one to start?
            SettlementBanner here = leader.IsTeleporting() || ShipSeats.LeaderShip(leader) != null ? null : SettlementBanner.FindCovering(lp);
            if (here != m_townSeen) { m_townSeen = here; m_townSeenAt = Time.time; }
            if (m_townOff != null && (here != m_townOff)) m_townOff = null; // you left the one where you said follow me
            if (here == null || here == m_townOff || Time.time - m_townSeenAt < TownSettleSeconds) return false;
            if (!InTownArea(here, transform.position, TownReach)) return false;
            if (m_combat != null && m_combat.Target != null) return false;
            StartTown(here, leader);
            return true;
        }

        private void StartTown(SettlementBanner at, Player leader)
        {
            m_town = at;
            m_townChair = null;
            m_townSpot = null;
            m_townPickAt = 0f;
            StopMoving();
            StartReadyIn(at);
            Player local = Player.m_localPlayer;
            if (local != null && local == leader && Time.time - s_townToldAt > 60f)
            {
                s_townToldAt = Time.time;
                bool tavern = Routine.TavernSpot(this, Settlement.For(at.transform.position, at.Range), out _, out _) != null;
                local.Message(MessageHud.MessageType.TopLeft, tavern
                    ? "Your companions see to their gear, then wait for you in the Tavern"
                    : "Your companions see to their gear, then wait for you by the settlement stone");
            }
        }

        /// <summary>The visit is over. left: you've gone, so it comes after you (and stops any errand it was on).</summary>
        private void EndTown(bool left)
        {
            if (m_town == null) return;
            m_town = null;
            if (m_townChair != null && m_pose.On == m_townChair) m_pose.Release(true);
            m_townChair = null;
            m_townSpot = null;
            if (!left) return;
            if (m_readyQuiet) CancelReady();
            Player leader = FindOwnerPlayer();
            // far off at the Tavern: runs flat out; the catch-up brings it to your side if it's far behind
            if (leader != null && Vector3.Distance(leader.transform.position, transform.position) > 20f) CatchUpSprint.Start(this);
        }

        /// <summary>You said follow me (the wheel, or the call key) while in town: it follows you round this one.</summary>
        internal void TownOff()
        {
            if (!IsRunHere) return;
            Player leader = FindOwnerPlayer();
            m_townOff = leader != null ? SettlementBanner.FindCovering(leader.transform.position) : m_town;
            if (m_townOff == null) m_townOff = m_town;
            EndTown(false);
            if (m_readyQuiet) CancelReady();
        }

        /// <summary>Done with its errands: a seat in the Tavern, or by its sign, or by the settlement stone.</summary>
        private bool TownWait(float dt)
        {
            if (m_town == null || !m_town) return false;
            if (m_townChair != null && (!m_townChair || (m_pose.On != m_townChair && Pose.Taken(m_townChair, this))))
            {
                m_townChair = null;
                m_townSpot = null;
            }
            if ((!m_townSpot.HasValue && Time.time >= m_townPickAt) || (m_townChair == null && Time.time >= m_townPickAt))
            {
                m_townPickAt = Time.time + 10f; // looked again now and then: a chair may have come free
                Settlement s = Settlement.For(m_town.transform.position, m_town.Range);
                Vector3? spot = Routine.TavernSpot(this, s, out _, out Chair seat);
                m_townChair = seat;
                m_townSpot = spot ?? m_town.transform.position;
            }
            if (m_townChair != null)
            {
                if (m_pose.On != m_townChair)
                {
                    // up to the chair from its own side (Furniture); one it can't get to that way is left for a while
                    FurnitureWalk.Step step = m_furnWalk.Reach(this, m_townChair, 1.4f, dt);
                    if (step == FurnitureWalk.Step.Blocked)
                    {
                        Furniture.Skip(this, m_townChair);
                        m_townChair = null;
                        m_townSpot = null;
                        return true;
                    }
                    if (step == FurnitureWalk.Step.Walking)
                    {
                        SetStatus("in town: going to the Tavern");
                        return true;
                    }
                }
                StopMoving();
                if (m_pose.HoldChair(m_townChair))
                {
                    SetStatus("in town: resting in the Tavern while you're busy");
                    return true;
                }
                // someone sat down first, or it can't sit from here: another chair, after a moment
                Furniture.Skip(this, m_townChair);
                m_townChair = null;
                m_townSpot = null;
                m_townPickAt = Time.time + 2f;
                return true;
            }
            if (!m_townSpot.HasValue) { StopMoving(); return true; } // looking for another seat in a moment
            bool tavern = m_townSpot.Value != m_town.transform.position;
            if (Vector3.Distance(transform.position, m_townSpot.Value) > 3f)
            {
                SetStatus(tavern ? "in town: going to the Tavern" : "in town: going to the settlement stone");
                MoveTo(m_townSpot.Value, 2.5f, dt);
                return true;
            }
            StopMoving();
            SetStatus(tavern ? "in town: waiting in the Tavern while you're busy" : "in town: waiting by the settlement stone while you're busy");
            return true;
        }
    }
}
