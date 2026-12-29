using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The villager's brain: a short list of layers checked in order. The first layer that wants control
    /// takes it, and the ones below wait. Each layer answers one question: do I want control now, and what do I do.
    ///
    /// The brain decides twice a second (once every 2 s when no player is within 60 m; PerformanceMode changes both), with
    /// villagers spread over different frames. Between decisions the chosen layer runs: the urgent ones (fights, being
    /// knocked out, orders, following) every frame; the everyday ones (work, needs, routine, idle) only every
    /// Perf.WorkNear / WorkFar seconds, with the mover walking on toward their last goal in between.
    /// </summary>
    internal class Brain
    {
        private readonly Villager V;
        private readonly List<BrainLayer> m_layers;
        private BrainLayer m_child; // the only one of a child's
        private BrainLayer m_active;
        private float m_nextThink;
        private int m_idleStreak; // empty looks in a row
        private const float HeldEvery = 5f; // at most this long between looks in a bed or chair (Pose lets go after 6.5 s)
        private float m_layerDue, m_layerDt; // the everyday layers' timer and the time gathered for their next run
        private bool m_lastVanilla;
        private bool m_sleeping;   // an idle worker waiting for new work
        private int m_idleBoards;  // Scan.BoardsGrew when they went idle
        private int m_idleFallen;  // and KnockOut.Fallen, for the steward, who tends the knocked-out

        public string ActiveName => m_active != null ? m_active.Name : "none";
        /// <summary>No player within 60 m: thinks every 2 s and lets the game's AI fight.</summary>
        public bool Far { get; private set; }

        public Brain(Villager v)
        {
            V = v;
            m_layers = new List<BrainLayer>
            {
                new DownLayer(v),     // knocked out
                new AboardLayer(v),   // sitting on the leader's ship
                new VoyageLayer(v),   // sailing to a work camp, or bringing a ship
                new SafetyLayer(v),
                new HelpLayer(v, true), // a Reviver helps a knocked-out friend up before fighting
                new CombatLayer(v),
                new HelpLayer(v),     // helping a knocked-out friend up
                new BoardLayer(v),    // running to the ship that waits for them
                new RoadLayer(v),     // with a cart on its way to a work camp or back
                new CampLayer(v),     // out at a work camp: nothing below this
                new TombLayer(v),     // getting their things back from their tombstone
                new DockLayer(v),     // goods from a ship's hold, into the chests
                new WeddingLayer(v),  // their own, or a guest at one
                new OrdersLayer(v),
                new NeedsLayer(v),
                new TrainingLayer(v), // their turn at the Barracks' training yard, rain or shine
                new RoutineLayer(v),
                new WorkLayer(v),
                new IdleLayer(v),
            };
            // Spread villagers over frames so they don't all think at once.
            m_nextThink = Time.time + Random.Range(0f, 0.5f);
            m_layerDue = Time.time + Random.Range(0f, 0.3f);
        }

        /// <summary>Called from the AI update patch on whoever runs the villager. True = let the game's AI run this frame.</summary>
        public bool Tick(float dt)
        {
            bool away = Expedition.IsAway(V);
            if (Time.time >= m_nextThink || m_active == null || m_active.Urgent()
                || (away ? !m_active.AtCamp : m_active is CampLayer || m_active is VoyageLayer) // just gone out to a camp, or back from one
                || (VillagerConfig.SmartCombat.Value && V.m_combat.WantsThinkNow) || V.IsDown != (m_active is DownLayer))
            {
                bool far = !Players.AnyWithin(V.transform.position, 60f);
                Far = far;
                // on High, a far villager in a fight decides at the near rate (it fights with its own combat there)
                // up to 10% either way, so villagers made to think at once (an alarm, an order) drift apart again.
                // a follower or guard in a fight decides at the near rate anywhere (they fight with our combat there)
                bool fastFar = V.m_combat.Engaged && (Perf.High || V.CurrentMode == Villager.Mode.Follow || V.Guarding);
                float thinkEvery = far && !fastFar ? Perf.ThinkFar : Perf.ThinkNear(V);
                if (!far && V.m_combat.Target != null) thinkEvery = Mathf.Min(thinkEvery, Perf.CombatEngagedMin * V.m_combat.Keen); // quicker in a fight; Companions twice as often
                m_nextThink = Time.time + thinkEvery * Random.Range(0.9f, 1.1f);
                Think();
            }

            V.m_mover.Idle(dt);
            if (m_active == null) return true;
            // stopped for someone (a talk, a greeting, you coming up to them): the everyday layers and orders that can wait stand still for it
            if (V.m_social.Pauses(m_active))
            {
                V.m_social.Tick();
                return false;
            }
            if (!m_active.Throttled) return m_active.Tick(dt);

            // the everyday layers run on a timer; in between, the villager walks on to the last goal they were given.
            m_layerDt += dt;
            if (m_sleeping && (Scan.BoardsGrew != m_idleBoards || (KnockOut.Fallen != m_idleFallen && V.ActiveJob == Villager.JobType.Steward))) { m_layerDue = 0f; m_sleeping = false; m_idleStreak = 0; } // new work turned up
            if (Time.time < m_layerDue)
            {
                V.m_mover.Continue(dt);
                return m_lastVanilla;
            }
            float step = m_layerDt;
            m_layerDt = 0f;
            V.m_mover.BeginTick();
            V.IdleRun = false;
            m_lastVanilla = m_active.Tick(step);
            // When next: working at something keeps the quick rate anywhere; a worker with nothing to do waits a few
            // seconds, or less once there's new work on a board; otherwise near or far.
            float every;
            if (Time.time < V.HurryUntil) every = Perf.WorkHurry;
            else if (V.IdleRun && !V.m_mover.Walking)
            {
                // each empty look in a row waits a little longer, up to three times as long; new work on a board
                // (above) or any work done starts it over.
                every = Perf.IdleRetry * Mathf.Min(1f + 0.5f * m_idleStreak, 3f);
                if (V.m_pose.Active) every = Mathf.Min(every, HeldEvery); // or the seat is let go of before the next look
                if (m_idleStreak < 4) m_idleStreak++;
                m_idleBoards = Scan.BoardsGrew;
                m_idleFallen = KnockOut.Fallen;
            }
            else every = (Far ? Perf.WorkFar : Perf.WorkNear) * Random.Range(0.9f, 1.1f);
            if (!V.IdleRun) m_idleStreak = 0;
            m_layerDue = Time.time + every;
            m_sleeping = V.IdleRun && every >= 2.5f;
            return m_lastVanilla;
        }

        private void Think()
        {
            BrainLayer chosen = null;
            bool away = Expedition.IsAway(V);
            if (V.IsChild) chosen = m_child ?? (m_child = new ChildLayer(V));
            else foreach (BrainLayer layer in m_layers)
            {
                if (away && !layer.AtCamp) continue;
                if (layer.Wants()) { chosen = layer; break; }
            }
            if (chosen != m_active)
            {
                if (m_active != null) m_active.Leave();
                m_layerDue = 0f; // a new layer runs at once
                m_idleStreak = 0;
                m_sleeping = false;
                m_layerDt = 0f;
                m_active = chosen;
            }
        }

        /// <summary>Forget what was going on, for example after a change of runner or mode.</summary>
        public void Reset()
        {
            if (m_active != null) m_active.Leave();
            m_active = null;
            m_nextThink = 0f;
            V.m_social.Release();
        }
    }

    /// <summary>One layer of the brain.</summary>
    internal abstract class BrainLayer
    {
        protected readonly Villager V;
        protected BrainLayer(Villager v) { V = v; }

        public abstract string Name { get; }

        /// <summary>Does this layer want control now? Called twice a second.</summary>
        public abstract bool Wants();

        /// <summary>Runs while this layer has control: every frame, or on the work timer when Throttled. True = let the game's own AI run.</summary>
        public abstract bool Tick(float dt);

        /// <summary>Runs on the brain's work timer rather than every frame (the everyday layers).</summary>
        public virtual bool Throttled => false;

        /// <summary>Also runs out at a work camp. The rest (orders, food, home and sleep, work) is for when they're back.</summary>
        public virtual bool AtCamp => false;

        /// <summary>Something that can't wait for the next decision (checked every frame, keep it cheap).</summary>
        public virtual bool Urgent() => false;

        /// <summary>Called when another layer takes over.</summary>
        public virtual void Leave() { }
    }
}
