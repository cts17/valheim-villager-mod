using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The villager's brain (phase 2): a short list of layers checked in order. The first layer that wants control
    /// takes it, and the ones below wait. Each layer answers one question: do I want control now, and what do I do.
    ///
    /// The brain decides twice a second (once every 2 s when no player is within 60 m; 0.63.0: PerformanceMode changes both), with villagers spread over
    /// different frames. Between decisions the chosen layer keeps running every frame, which is only the cheap part:
    /// steering toward the next point, or letting the game's own AI run.
    /// </summary>
    internal class Brain
    {
        private readonly Villager V;
        private readonly List<BrainLayer> m_layers;
        private BrainLayer m_active;
        private float m_nextThink;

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
                m_nextThink = Time.time + (far && !(Perf.High && V.m_combat.Engaged) ? Perf.ThinkFar : Perf.ThinkNear(V));
                long t0 = PerfMeter.Begin();
                Think();
                PerfMeter.End(PerfMeter.Slot.Decisions, t0);
            }

            V.m_mover.Idle(dt);
            if (m_active == null) return true;
            return m_active.Tick(dt);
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

        /// <summary>Runs every frame while this layer has control. True = let the game's own AI run this frame.</summary>
        public abstract bool Tick(float dt);

        /// <summary>Something that can't wait for the next decision (checked every frame, keep it cheap).</summary>
        public virtual bool Urgent() => false;

        /// <summary>Called when another layer takes over.</summary>
        public virtual void Leave() { }
    }
}
