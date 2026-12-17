using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The villager's brain (phase 2): a short list of layers checked in order. The first layer that wants control
    /// takes it, and the ones below wait. Each layer answers one question: do I want control now, and what do I do.
    ///
    /// The brain decides twice a second (once every 2 s when no player is within 60 m; PerformanceMode changes both), with
    /// villagers spread over different frames. Between decisions the chosen layer runs: the urgent ones (fights, being
    /// knocked out, orders, following) every frame; the everyday ones (work, needs, routine, idle) 0.90.0: only every
    /// Perf.WorkNear / WorkFar seconds, with the mover walking on toward their last goal in between.
    /// </summary>
    internal class Brain
    {
        private readonly Villager V;
        private readonly List<BrainLayer> m_layers;
        private BrainLayer m_active;
        private float m_nextThink;
        private int m_idleStreak; // 0.98.3: empty looks in a row
        private float m_layerDue, m_layerDt; // 0.90.0: the everyday layers' timer and the time gathered for their next run
        private bool m_lastVanilla;
        private bool m_sleeping;   // 0.91.0: an idle worker waiting for new work
        private int m_idleBoards;  // Scan.BoardsGrew when they went idle
        public int IdleSleeps { get; private set; }
        public int LayerRuns { get; private set; }

        public string ActiveName => m_active != null ? m_active.Name : "none";
        public int Thinks { get; private set; }
        /// <summary>No player within 60 m: thinks every 2 s and lets the game's AI fight (phases 2, 6 and 7).</summary>
        public bool Far { get; private set; }

        public Brain(Villager v)
        {
            V = v;
            m_layers = new List<BrainLayer>
            {
                new DownLayer(v),     // phase 6: knocked out
                new AboardLayer(v),   // 0.15.0: sitting on the leader's ship
                new SafetyLayer(v),
                new HelpLayer(v, true), // 0.124.0: a Reviver helps a knocked-out friend up before fighting
                new CombatLayer(v),
                new HelpLayer(v),     // phase 6: helping a knocked-out friend up
                new TombLayer(v),     // 0.32.0: getting their things back from their tombstone
                new TestWalkLayer(v), // 0.49.0: villager_goto
                new OrdersLayer(v),
                new NeedsLayer(v),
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
            if (Time.time >= m_nextThink || m_active == null || m_active.Urgent()
                || (VillagerConfig.SmartCombat.Value && V.m_combat.WantsThinkNow) || V.IsDown != (m_active is DownLayer))
            {
                bool far = !Players.AnyWithin(V.transform.position, 60f);
                Far = far;
                // 0.63.0: on High, a far villager in a fight decides at the near rate (it fights with its own combat there)
                // 0.98.1: up to 10% either way, so villagers made to think at once (an alarm, an order) drift apart again.
                // 0.124.4: a follower or guard in a fight decides at the near rate anywhere (they fight with our combat there)
                bool fastFar = V.m_combat.Engaged && (Perf.High || V.CurrentMode == Villager.Mode.Follow || V.Job == Villager.JobType.Guard);
                float thinkEvery = far && !fastFar ? Perf.ThinkFar : Perf.ThinkNear(V);
                if (!far && V.m_combat.Target != null) thinkEvery = Mathf.Min(thinkEvery, Perf.CombatEngagedMin * V.m_combat.Keen); // 0.115.0: quicker in a fight; 0.117.0: companions twice as often
                m_nextThink = Time.time + thinkEvery * Random.Range(0.9f, 1.1f);
                long t0 = PerfMeter.Begin();
                Think();
                PerfMeter.End(PerfMeter.Slot.Decisions, t0);
            }

            V.m_mover.Idle(dt);
            if (m_active == null) return true;
            if (!m_active.Throttled) return m_active.Tick(dt);

            // 0.90.0: the everyday layers run on a timer; in between, the villager walks on to the last goal they were given.
            m_layerDt += dt;
            if (m_sleeping && Scan.BoardsGrew != m_idleBoards) { m_layerDue = 0f; m_sleeping = false; m_idleStreak = 0; } // new work turned up
            if (Time.time < m_layerDue)
            {
                long ts = PerfMeter.Begin();
                V.m_mover.Continue(dt);
                PerfMeter.End(PerfMeter.Slot.Steer, ts);
                return m_lastVanilla;
            }
            float step = m_layerDt;
            m_layerDt = 0f;
            LayerRuns++;
            V.m_mover.BeginTick();
            V.IdleRun = false;
            long tj = PerfMeter.Begin();
            int gc0 = PerfMeter.GcNow();
            PerfMeter.RunStart(); // 0.124.4
            PerfMeter.InJobRun = true; // 0.102.0: so a settlement refresh inside a job run is named as such
            try { m_lastVanilla = m_active.Tick(step); }
            finally { PerfMeter.InJobRun = false; }
            PerfMeter.JobRun(V, tj, gc0, m_active.Name); // 0.100.4: before End, so it's this run alone
            PerfMeter.End(PerfMeter.Slot.Jobs, tj);
            // When next: working at something keeps the quick rate anywhere; a worker with nothing to do waits a few
            // seconds (0.91.0), or less once there's new work on a board; otherwise near or far.
            float every;
            if (Time.time < V.HurryUntil) every = Perf.WorkHurry;
            else if (V.IdleRun && !V.m_mover.Walking)
            {
                // 0.98.3: each empty look in a row waits a little longer, up to three times as long; new work on a board
                // (above) or any work done starts it over.
                every = Perf.IdleRetry * Mathf.Min(1f + 0.5f * m_idleStreak, 3f);
                if (m_idleStreak < 4) m_idleStreak++;
                m_idleBoards = Scan.BoardsGrew;
                IdleSleeps++;
            }
            else every = (Far ? Perf.WorkFar : Perf.WorkNear) * Random.Range(0.9f, 1.1f);
            if (!V.IdleRun) m_idleStreak = 0;
            m_layerDue = Time.time + every;
            m_sleeping = V.IdleRun && every >= 2.5f;
            return m_lastVanilla;
        }

        private void Think()
        {
            Thinks++;
            BrainLayer chosen = null;
            foreach (BrainLayer layer in m_layers)
            {
                if (layer.Wants()) { chosen = layer; break; }
            }
            if (chosen != m_active)
            {
                if (m_active != null) m_active.Leave();
                m_layerDue = 0f; // a new layer runs at once
                m_idleStreak = 0;
                m_sleeping = false;
                m_layerDt = 0f;
                if (VLog.On) VLog.Job(V, "brain", $"{(m_active != null ? m_active.Name : "nothing")} -> {(chosen != null ? chosen.Name : "nothing")}");
                m_active = chosen;
            }
        }

        /// <summary>Forget what was going on, for example after a change of runner or mode.</summary>
        public void Reset()
        {
            if (m_active != null) m_active.Leave();
            m_active = null;
            m_nextThink = 0f;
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

        /// <summary>0.90.0: runs on the brain's work timer rather than every frame (the everyday layers).</summary>
        public virtual bool Throttled => false;

        /// <summary>Something that can't wait for the next decision (checked every frame, keep it cheap).</summary>
        public virtual bool Urgent() => false;

        /// <summary>Called when another layer takes over.</summary>
        public virtual void Leave() { }
    }
}
