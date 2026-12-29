using UnityEngine;

namespace Villagers
{
    // The brain's layers, in the order the brain checks them.
    // fighting, formations and patrols are the villager's own; wandering and waiting still use the game's AI.

    /// <summary>Safety: standing in fire, or swimming while at work. Gets out first, whatever else is going on.</summary>
    internal class SafetyLayer : BrainLayer
    {
        public SafetyLayer(Villager v) : base(v) { m_water = new WaterExit(v); }
        public override string Name => "safety";
        public override bool AtCamp => true;

        private readonly WaterExit m_water;

        private string m_what = "";

        public override bool Wants()
        {
            if (V.CurrentMode == Villager.Mode.Wild && !V.IsResident) return false;
            // only in the flames themselves: standing by a hearth to cook or reach a chest is fine (routes still keep clear)
            if (FireZones.InFlames(V.transform.position, 0.2f)) { m_what = "fire"; return true; }
            if (Lava.At(V.transform.position)) { m_what = "lava"; return true; }
            if (V.m_humanoid.IsSwimming() && WantsOut()) { m_what = "water"; return true; }
            m_water.Reset();
            return false;
        }

        /// <summary>
        /// Every hired villager gets out of the water (it was only workers), except one following you while
        /// you're in the water too, or one standing guard or waiting where you put them.
        /// </summary>
        private bool WantsOut()
        {
            switch (V.CurrentMode)
            {
                case Villager.Mode.Work: return true;
                case Villager.Mode.Follow:
                    Player leader = V.FindOwnerPlayer();
                    if (leader != null && ShipSeats.LeaderShip(leader) != null) return false; // they board your ship
                    GameObject t = V.m_ai.GetFollowTarget();
                    Character c = t ? t.GetComponent<Character>() : null;
                    return c == null || !(c.IsSwimming() || c.InWater() || c.IsAttached());
                default: return V.CurrentMode != Villager.Mode.Wait;
            }
        }

        // Fire under its feet can't wait half a second.
        public override bool Urgent() => V.CurrentMode != Villager.Mode.Wild
                                          && (FireZones.InFlames(V.transform.position) || Lava.At(V.transform.position));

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
            if (m_what == "lava")
            {
                V.SetStatus("getting off the lava");
                V.m_mover.MoveTo(Lava.SafeGoal(me, me), 0.3f, dt);
                return false;
            }
            Vector3 toward = V.CurrentMode == Villager.Mode.Follow && V.m_ai.GetFollowTarget() ? V.m_ai.GetFollowTarget().transform.position
                : V.IsResident ? V.ResidentHome : Expedition.Base(V);
            m_water.Tick(dt, toward);
            return false;
        }
    }

    /// <summary>
    /// Combat: a threat to the villager, you or the settlement. The villager's own combat driver fights
    /// (roles, blocking, focus fire, the raid alarm). Past 60 m from every player, or with SmartCombat off,
    /// the game's own AI fights as before.
    /// </summary>
    internal class CombatLayer : BrainLayer
    {
        public CombatLayer(Villager v) : base(v) { }
        public override string Name => "combat";
        public override bool AtCamp => true;

        private bool m_vanilla;

        // a wanderer with a bow or staff fights with it: the game's AI would only shoot from arm's length. So does a guard of
        // another mod's village (Residents).
        // followers always fight with it, however far from a player (a follower sent off or left behind fought
        // with the game's simple AI before); guards do too while an enemy is near, in any PerformanceMode.
        private bool UseDriver => VillagerConfig.SmartCombat.Value && (V.CurrentMode != Villager.Mode.Wild || V.FightsFully)
                                  && (V.CurrentMode == Villager.Mode.Follow || V.FightsFully || Expedition.IsAway(V)
                                      || Players.AnyWithin(V.transform.position, 60f)
                                      || ((Perf.High || V.Guarding) && Threats.Near(V.transform.position, Perf.FarFightRange).Count > 0));

        public override bool Wants()
        {
            if (V.m_humanoid.IsDead() || V.IsDown) return false;
            if (UseDriver)
            {
                m_vanilla = false;
                return V.m_combat.Think();
            }
            m_vanilla = true;
            V.m_combat.Reset();
            if (Expedition.PastCamp(V, V.transform.position)) // the game's AI would chase it all the way
            {
                V.m_ai.m_targetCreature = null;
                V.m_ai.SetAlerted(false);
                return false;
            }
            if (V.InCombat) return true;
            // Workers look up from their work for enemies (the game's AI does this itself in other modes, but not while a resident is at work).
            if ((V.CurrentMode == Villager.Mode.Work && !V.Guarding) || V.ResidentWorks)
            {
                Character enemy = V.m_ai.FindEnemy();
                if (enemy != null)
                {
                    V.m_ai.m_targetCreature = enemy;
                    V.m_ai.SetAlerted(true);
                    return true;
                }
            }
            return false;
        }

        public override bool Urgent() => !m_vanilla && V.m_combat.WantsThinkNow;

        public override bool Tick(float dt)
        {
            if (m_vanilla) return true;
            V.m_combat.SupportTick();
            return V.m_combat.Tick(dt);
        }

        public override void Leave()
        {
            V.m_combat.Leave();
            if (V.m_combat.Target == null)
            {
                V.m_ai.m_targetCreature = null;
                V.m_ai.SetAlerted(false);
            }
        }
    }

    /// <summary>Aboard a ship that sails without a player (ShipVoyage): at her helm, or along for the ride.</summary>
    internal class VoyageLayer : BrainLayer
    {
        public VoyageLayer(Villager v) : base(v) { }
        public override string Name => "sailing";
        public override bool AtCamp => true;
        public override bool Wants() => ShipVoyage.Aboard(V, out _) && !ShipVoyage.ToBoard(V, out _);

        public override bool Tick(float dt)
        {
            if (ShipVoyage.Aboard(V, out Ship ship)) ShipVoyage.RideTick(V, ship);
            return false;
        }

        public override void Leave() => V.m_pose.Release(false);
    }

    /// <summary>Their ship lies at the dock for them: they run to her.</summary>
    internal class BoardLayer : BrainLayer
    {
        public BoardLayer(Villager v) : base(v) { }
        public override string Name => "to the ship";
        public override bool AtCamp => true;
        public override bool Wants() => ShipVoyage.ToBoard(V, out _);

        public override bool Tick(float dt)
        {
            if (ShipVoyage.ToBoard(V, out Ship ship)) ShipVoyage.BoardTick(V, ship, dt);
            return false;
        }

        public override void Leave() => V.StopMoving();
    }

    /// <summary>Back from a ship with goods from her hold in their pack: into the chests with them.</summary>
    internal class DockLayer : BrainLayer
    {
        public DockLayer(Villager v) : base(v) { }
        public override string Name => "carrying goods in";
        public override bool Wants() => DockWork.Carrying(V);

        public override bool Tick(float dt)
        {
            DockWork.PutAway(V, dt);
            return false;
        }

        public override void Leave() => V.StopMoving();
    }

    /// <summary>With a cart on its way to a work camp or back (CartRoad): pulling it, or walking along.</summary>
    internal class RoadLayer : BrainLayer
    {
        public RoadLayer(Villager v) : base(v) { }
        public override string Name => "on the road";
        public override bool AtCamp => true;
        public override bool Wants() => CartRoad.With(V, out _);

        public override bool Tick(float dt)
        {
            if (CartRoad.With(V, out Vagon cart)) CartRoad.RoadTick(V, cart, dt);
            return false;
        }

        public override void Leave() => V.StopMoving();
    }

    /// <summary>Out at a work camp, with a player's game running them there: they work the camp (CampWork), or keep watch.</summary>
    internal class CampLayer : BrainLayer
    {
        public CampLayer(Villager v) : base(v) { }
        public override string Name => "work camp";
        public override bool AtCamp => true;
        public override bool Wants() => Expedition.IsAway(V);

        public override bool Tick(float dt)
        {
            if (Expedition.IsAway(V)) Expedition.AwayTick(V, dt);
            return false;
        }

        public override void Leave() => V.StopMoving();
    }

    /// <summary>
    /// Orders: follow, wait, wander (not hired) and guard. Followers keep a formation near you and guards with a
    /// patrol route walk it; the rest uses the game's AI. Any hired villager whose pack is open or still loading stands
    /// still, so nothing is lost or moved away.
    /// </summary>
    internal class OrdersLayer : BrainLayer
    {
        public OrdersLayer(Villager v) : base(v) { }
        public override string Name => "orders";

        private bool PackWait => V.CurrentMode != Villager.Mode.Wild && !V.PackReady;

        public override bool Wants()
        {
            if (PackWait && !(BardJob.Playing(V) && BardJob.OnStage(V))) return true; // a Bard plays on while you look: likely for the next song
            if (V.CurrentMode != Villager.Mode.Wild && Orders.GatherActive(V, out _)) return true; // called over
            if (V.KitBusy) return true; // fetching a role's gear kit
            if (V.CurrentMode == Villager.Mode.Work && TripOrders.BoardOf(V, out _)) return true; // told to go along on a trip
            return V.CurrentMode != Villager.Mode.Work || (V.OnDuty(Villager.JobType.Guard) && !TripOrders.Leaving(V)); // off duty, a guard has evenings and nights like the rest
        }

        public override bool Tick(float dt)
        {
            if (PackWait)
            {
                V.StopMoving();
                if (V.CurrentMode == Villager.Mode.Follow) Formation.Stay(V); // and it stays by you when you close it
                if (V.CurrentMode == Villager.Mode.Work) V.SetStatus(V.PackOpen ? "waiting while you look in my pack" : "waiting for my pack");
                return false;
            }
            if (V.LeaveTick(dt)) return false; // a wanderer told to leave
            if (V.ResidentWorkTick(dt)) return false; // something their village has them do (Residents.Work)
            // an order by pointing (go there, sit there, empty your pack into that chest).
            if (V.CurrentMode == Villager.Mode.Wait && Pointing.Tick(V, dt)) return false;
            // "come here" from the panel or the wheel, for 20 s.
            if (V.CurrentMode != Villager.Mode.Wild && Orders.GatherActive(V, out Vector3 called))
            {
                if (V.MoveTo(called, 2.5f, dt))
                {
                    V.StopMoving();
                    if (V.CurrentMode == Villager.Mode.Work) V.SetStatus("came when called");
                }
                else if (V.CurrentMode == Villager.Mode.Work) V.SetStatus("coming, I was called");
                return false;
            }
            if (V.CurrentMode == Villager.Mode.Follow && DungeonFloor.Waits(V))
            {
                V.StopMoving();
                V.SetStatus("waiting for you on the main floor");
                return false;
            }
            if (V.CurrentMode == Villager.Mode.Follow && V.DashTick()) return false; // just caught up: running on your way
            if (V.KitTick(dt)) return false; // a new role's gear kit, from the chests
            if (V.CurrentMode == Villager.Mode.Follow && V.TownTick(dt)) return false; // in a settlement with you: errands, then the Tavern
            if (V.CurrentMode == Villager.Mode.Follow && V.ReadyTick(dt)) return false; // getting ready (the wheel)
            if (V.CurrentMode == Villager.Mode.Follow) V.FollowerRepairTick(); // mends its gear as you pass a station
            if (V.CurrentMode == Villager.Mode.Follow && V.FollowerArrowTick(dt)) return false; // arrows from the settlement
            if (V.CurrentMode == Villager.Mode.Follow && V.FollowerLootTick(dt)) return false;
            if (V.CurrentMode == Villager.Mode.Follow && V.m_combat.RecoverClearTick(dt)) return false; // just helped up: clear of the fight
            if (V.CurrentMode == Villager.Mode.Follow && Formation.Tick(V, dt)) return false;
            if (V.CurrentMode == Villager.Mode.Work && TripOrders.BoardOf(V, out Vector3 board)) // to the ship with the crew
            {
                V.LayDownWork();
                if (V.MoveTo(board, 5f, dt)) V.StopMoving();
                V.SetStatus("going along to the work camp");
                return false;
            }
            bool watch = V.CurrentMode == Villager.Mode.Work && V.OnDuty(Villager.JobType.Guard);
            if (watch) V.LayDownWork(); // one who guards only some of the day: their other job waits
            if (watch && V.ServiceTick(dt)) return false; // called by the smith, or something made for them is ready
            if (watch && !TripOrders.Has(V) && V.m_teach.Tick(dt)) return false; // the Weaponmaster, or a guard learning from them
            if (watch && Patrol.HasRoute(V) && V.m_patrol.Tick(dt)) return false;
            // no route, or none of its lights are there any more (the panel says so)
            if (watch && V.m_patrol.TickAuto(dt)) return false;
            if (watch)
                V.SetStatus(Patrol.HasRoute(V) ? "guarding (every patrol point is missing)" : "guarding the settlement");
            return true;
        }

        public override void Leave() => V.StopMoving();
    }

    /// <summary>
    /// Needs: fetching food when it has none: its own chest first, then the Tavern, then any settlement chest. With a dining
    /// table, only what's set out on the tables (FoodErrand); a worker who finds nothing there stops until there is.
    /// </summary>
    internal class NeedsLayer : BrainLayer
    {
        public NeedsLayer(Villager v) : base(v) { }
        public override string Name => "needs";
        public override bool Throttled => true;

        public override bool Wants()
        {
            if (V.CurrentMode != Villager.Mode.Work || !VillagerConfig.WorkersNeedFood.Value) return false;
            // At night only a villager with nothing at all to eat gets up for food.
            if (Routine.IsSleepTime(V) && (!V.m_food.IsHungry || NightSleep.On)) return false;
            if (BardJob.OnStage(V)) return false; // the music first; they eat after it
            // between looks for food, a villager who isn't hungry gets on with their day (work, or the evening). So does a
            // hungry cook where there's a dining table: it's the cook who sets it.
            return V.m_foodErrand.Needed() && (!V.m_foodErrand.Waiting || (V.m_food.IsHungry && !V.m_foodErrand.WorksHungry));
        }

        public override bool Tick(float dt)
        {
            if (V.m_foodErrand.Tick(dt)) return false;
            if (V.m_food.IsHungry)
            {
                string why = MealRules.HungryWhy(V.m_food.HasTable, V.m_food.TableOnly);
                V.SetStatus(why);
                JobReport.Blocked(V, why);
                V.IdleNearHome(dt);
                return false;
            }
            return false; // no chest has anything new right now, and it isn't hungry: the layers below take over
        }

        public override void Leave() => V.StopMoving();
    }

    /// <summary>Work: the job the scheduler picked for this villager.</summary>
    internal class WorkLayer : BrainLayer
    {
        public WorkLayer(Villager v) : base(v) { }
        public override string Name => "work";
        public override bool Throttled => true;

        public override bool Wants() => V.CurrentMode == Villager.Mode.Work;

        public override bool Tick(float dt)
        {
            V.WorkTick(dt);
            return false;
        }

        public override void Leave() => V.StopMoving();
    }

    /// <summary>Idle: whatever is left. (The evening at the tavern and sleeping are in the routine layer.)</summary>
    internal class IdleLayer : BrainLayer
    {
        public IdleLayer(Villager v) : base(v) { }
        public override string Name => "idle";
        public override bool Throttled => true;
        public override bool Wants() => true;

        public override bool Tick(float dt)
        {
            if (V.CurrentMode != Villager.Mode.Work) return true;
            V.IdleNearHome(dt);
            return false;
        }
    }
}
