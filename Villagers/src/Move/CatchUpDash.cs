using UnityEngine;

namespace Villagers
{
    public partial class Villager
    {
        // ---------- running on at once after a catch-up ----------
        // A follower brought to you used to stand still for a moment while its way to you was worked out, and by then
        // you'd gone on and it fell behind again. Now, for the first 3 s, it runs straight the way you're going (your
        // heading, measured from how you move, so it follows your turns), then the usual following takes over.
        // It stops early when you stop, when it gets close behind you, or when the ground ahead is blocked or drops away.

        private const float DashSeconds = 3f;
        private float m_dashUntil;
        private long m_dashLeader;
        private Vector3 m_dashLastPos, m_dashDir;
        private float m_dashSampleAt;

        /// <summary>From the catch-up teleports: run on the way its leader is going.</summary>
        internal void StartDash(long playerId)
        {
            Player p = LeaderById(playerId);
            if (p == null) return;
            m_dashLeader = playerId;
            m_dashUntil = Time.time + DashSeconds;
            m_dashLastPos = p.transform.position;
            m_dashSampleAt = Time.time;
            Vector3 v = p.GetVelocity(); v.y = 0f;
            m_dashDir = v.sqrMagnitude > 1f ? v.normalized : Vector3.zero; // measured over the next frames when unknown
        }

        /// <summary>True while it's dashing (the follow layer does nothing else meanwhile).</summary>
        internal bool DashTick()
        {
            if (Time.time >= m_dashUntil) return false;
            Player p = LeaderById(m_dashLeader);
            if (p == null || IsDown || CurrentMode != Mode.Follow) { m_dashUntil = 0f; return false; }

            // The leader's heading from how it moved (works for a leader another game runs too).
            Vector3 lp = p.transform.position;
            float span = Time.time - m_dashSampleAt;
            if (span >= 0.15f)
            {
                Vector3 moved = lp - m_dashLastPos; moved.y = 0f;
                float speed = moved.magnitude / span;
                if (speed < 1f) { if (span > 0.6f) { m_dashUntil = 0f; return false; } } // it stopped: walk up normally
                else
                {
                    m_dashDir = m_dashDir == Vector3.zero ? moved.normalized : Vector3.Slerp(m_dashDir, moved.normalized, 0.5f);
                    m_dashLastPos = lp;
                    m_dashSampleAt = Time.time;
                }
            }
            if (m_dashDir == Vector3.zero) { StopMoving(); return true; } // a moment to see which way

            Vector3 me = transform.position;
            Vector3 rel = me - lp; rel.y = 0f;
            if (Vector3.Dot(rel, m_dashDir) > -FollowRules.Closest) { m_dashUntil = 0f; return false; } // near enough: takes its place

            // Clear and solid ground 2 m ahead, and no lava or fire, or stop and find the way.
            Vector3 ahead = me + m_dashDir * 2f;
            if (!Mover.Clear(me, ahead) || Mover.Burns(me, ahead)
                || !Physics.Raycast(ahead + Vector3.up * 1.5f, Vector3.down, 3.5f, Mover.SolidMask, QueryTriggerInteraction.Ignore))
            {
                m_dashUntil = 0f;
                return false;
            }
            m_ai.MoveTowards(m_dashDir, true);
            SetStatus("catching up");
            return true;
        }

        private static Player LeaderById(long id)
        {
            foreach (Player p in Player.GetAllPlayers())
                if (p && p.GetPlayerID() == id) return p;
            return null;
        }
    }
}
