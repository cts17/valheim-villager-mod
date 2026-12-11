using UnityEngine;

namespace Villagers
{
    // The brain's layers, in the order the brain checks them (phase 2).
    // Combat, following and waiting still use the game's own AI; phase 6 brings in player-like fighting.

    /// <summary>Safety: standing in fire, or swimming while at work. Gets out first, whatever else is going on.</summary>
    internal class SafetyLayer : BrainLayer
    {
        public SafetyLayer(Villager v) : base(v) { }
        public override string Name => "safety";

        private string m_what = "";

        public override bool Wants()
        {
            if (V.CurrentMode == Villager.Mode.Wild) return false;
            if (FireZones.Inside(V.transform.position, out _)) { m_what = "fire"; return true; }
            if (V.CurrentMode == Villager.Mode.Work && V.m_humanoid.IsSwimming()) { m_what = "water"; return true; }
            return false;
        }

        // Fire under its feet can't wait half a second.
        public override bool Urgent() => V.CurrentMode != Villager.Mode.Wild && FireZones.Inside(V.transform.position, out _, -0.3f);

        public override bool Tick(float dt)
        {
            Vector3 me = V.transform.position;
            if (m_what == "fire")
            {
                V.SetStatus("getting away from the fire");
                Vector3 safe = FireZones.SafeGoal(me, me);
                V.m_mover.MoveTo(safe, 0.3f, dt);
                return false;
            }
            V.SetStatus("getting out of the water");
            V.m_mover.MoveTo(V.Center, 4f, dt);
            return false;
        }
    }

    /// <summary>Combat: a threat to the villager, you or the settlement. The game's AI fights for now.</summary>
    internal class CombatLayer : BrainLayer
    {
        public CombatLayer(Villager v) : base(v) { }
        public override string Name => "combat";

        public override bool Wants()
        {
            if (V.m_humanoid.IsDead()) return false;
            if (V.InCombat) return true;
            // Workers look up from their work for enemies (the game's AI does this itself in other modes).
            if (V.CurrentMode == Villager.Mode.Work && V.Job != Villager.JobType.Guard)
            {
                Character enemy = V.m_ai.FindEnemy();
                if (enemy != null)
                {
                    V.m_ai.m_targetCreature = enemy;
                    V.m_ai.SetAlerted(true);
                    VLog.Job(V, "combat", $"spotted {enemy.m_name}; stopping work to fight", 10f);
                    return true;
                }
            }
            return false;
        }

        public override bool Tick(float dt) => true;
    }

    /// <summary>
    /// Orders: follow, wait, wander (not hired) and guard use the game's AI. Any hired villager whose pack is open
    /// or still loading stands still, so nothing is lost or moved away.
    /// </summary>
    internal class OrdersLayer : BrainLayer
    {
        public OrdersLayer(Villager v) : base(v) { }
        public override string Name => "orders";

        private bool PackWait => V.CurrentMode != Villager.Mode.Wild && !V.PackReady;

        public override bool Wants()
        {
            if (PackWait) return true;
            return V.CurrentMode != Villager.Mode.Work || V.Job == Villager.JobType.Guard;
        }

        public override bool Tick(float dt)
        {
            if (PackWait)
            {
                V.StopMoving();
                if (V.CurrentMode == Villager.Mode.Work) V.SetStatus(V.PackOpen ? "waiting while you look in my pack" : "waiting for my pack");
                return false;
            }
            return true;
        }
    }

    /// <summary>Needs: fetching food when it has none: its own chest first, then the Tavern, then any settlement chest.</summary>
    internal class NeedsLayer : BrainLayer
    {
        public NeedsLayer(Villager v) : base(v) { }
        public override string Name => "needs";

        public override bool Wants()
        {
            if (V.CurrentMode != Villager.Mode.Work || !VillagerConfig.WorkersNeedFood.Value) return false;
            // At night only a villager with nothing at all to eat gets up for food (phase 4).
            if (Routine.IsSleepTime(V) && !V.m_food.IsHungry) return false;
            return V.m_foodErrand.Needed();
        }

        public override bool Tick(float dt)
        {
            if (V.m_foodErrand.Tick(dt)) return false;
            if (V.m_food.IsHungry)
            {
                VLog.Job(V, "hungry", "not working: out of food and none in the settlement chests", 30f);
                V.SetStatus("hungry, no food in the chests");
                V.IdleNearHome(dt);
                return false;
            }
            // No chest has food right now, but it isn't hungry yet: keep working.
            V.WorkTick(dt);
            return false;
        }

        public override void Leave() => V.StopMoving();
    }

    /// <summary>Work: the job the scheduler picked for this villager.</summary>
    internal class WorkLayer : BrainLayer
    {
        public WorkLayer(Villager v) : base(v) { }
        public override string Name => "work";

        public override bool Wants() => V.CurrentMode == Villager.Mode.Work;

        public override bool Tick(float dt)
        {
            V.WorkTick(dt);
            return false;
        }

        public override void Leave() => V.StopMoving();
    }

    /// <summary>Idle: whatever is left. (The evening at the tavern and sleeping are in the routine layer, phase 4.)</summary>
    internal class IdleLayer : BrainLayer
    {
        public IdleLayer(Villager v) : base(v) { }
        public override string Name => "idle";
        public override bool Wants() => true;

        public override bool Tick(float dt)
        {
            if (V.CurrentMode != Villager.Mode.Work) return true;
            V.IdleNearHome(dt);
            return false;
        }
    }
}
