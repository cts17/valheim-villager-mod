using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Player-like fighting, instead of the game's monster AI.
    ///
    /// Decisions (whom to fight, where to stand, whether to back off) are made every 0.5 to 1.5 s (0.3 to 0.6 s in a fight,
    /// half that for companions), and at once when: the villager is hit, its target dies or its health drops low; an enemy
    /// comes near that wasn't there before or goes after someone new (Threats' news); its own enemy turns on it or away;
    /// you hit something or are hit; a worker calls the guards; a friend nearby is knocked out. Out of a fight with no
    /// enemy anywhere near, the timed decision is skipped (a full one still comes every few seconds). At most a few
    /// decisions per frame across villagers other than companions.
    /// Reactions run every frame but only while an enemy that is after this villager is swinging within reach: the villager
    /// raises its shield after a short, varied reaction time, and now and then misses the moment.
    /// Attacks come in bursts of 1 to 3 swings with a pause after, so they don't swing like a machine.
    ///
    /// Past 60 m from every player the game's own AI fights, as before (see CombatLayer).
    /// </summary>
    internal partial class CombatDriver
    {
        public enum Stance { None, Fight, HoldBack, Retreat, Flee, Alarm, CallGuards } // CallGuards

        private readonly Villager V;
        public Character Target { get; private set; }
        public Stance Now { get; private set; }
        public CombatRole.Role Role { get; private set; }
        public string Why { get; private set; } = "";

        private float m_nextDecide;
        private bool m_hitFlag;
        private Character m_lastAttacker;
        private float m_lastHitAt = -100f;
        internal bool HitLately => Time.time - m_lastHitAt < 15f;

        private float m_helpedUpAt = -100f;
        internal const float RecoverSeconds = 15f;

        /// <summary>
        /// Called when it is helped up (or gets up by itself). A fresh start: a retreat it made before it went down no
        /// longer stops it backing off again (one at 26 health was kept fighting by the retreat it made at 70).
        /// </summary>
        internal void NoteHelpedUp()
        {
            m_helpedUpAt = m_fightSeenAt = Time.time;
            m_retreat = default(RetreatState);
        }

        /// <summary>
        /// While Recovering (just helped up, under half its health): keeps back by you, but out of the fight's reach.
        /// Following you was walking it back into what had just put it down (the Elder's stomp and vines, where you
        /// stand to swing). It stands on your side of the nearest enemy, further off than you, 12 m from it at least (16 m
        /// from a heavy hitter). False when it isn't recovering or nothing hostile is near (then it follows you as always).
        /// </summary>
        internal bool RecoverClearTick(float dt)
        {
            Character owner = OwnerCharacter();
            if (!Recovering(owner)) return false;
            Vector3 me = V.transform.position, op = owner.transform.position;
            Character foe = null;
            float best = float.MaxValue;
            foreach (Threats.Entry e in Threats.Near(op, 25f))
            {
                if (e.C == null || e.C.IsDead() || Harmless(e.C)) continue;
                float d = (e.C.transform.position - me).sqrMagnitude;
                if (d < best) { best = d; foe = e.C; }
            }
            if (foe == null) return false;
            Vector3 fp = foe.transform.position;
            Vector3 away = Flat(op - fp);
            if (away.sqrMagnitude < 0.25f) away = Flat(me - fp);
            if (away.sqrMagnitude < 0.25f) away = -Flat(owner.transform.forward);
            away.Normalize();
            float keep = Mathf.Max(Heavy(foe) ? 16f : 12f, Geo.FlatLen(op - fp) + 4f);
            Vector3 spot = fp + away * keep;
            spot.y = op.y;
            V.SetStatus($"getting its breath back, clear of {Name(foe)}");
            if (Geo.FlatLen(spot - me) <= 2f && Geo.FlatLen(me - fp) >= keep - 2f)
            {
                V.StopMoving();
                V.m_ai.LookAt(foe.GetCenterPoint());
                return true;
            }
            V.m_mover.Hurry = true;
            try { V.MoveTo(spot, 1.5f, dt); }
            finally { V.m_mover.Hurry = false; }
            return true;
        }

        /// <summary>Helped up in the last 15 s and still under half its health, with you to keep back by.</summary>
        internal bool Recovering(Character owner)
        {
            if (owner == null || Time.time - m_helpedUpAt > RecoverSeconds) return false;
            float max = V.m_humanoid.GetMaxHealth();
            if (max <= 0f || V.m_humanoid.GetHealth() / max >= 0.5f) { m_helpedUpAt = -100f; return false; }
            return true;
        }

        // stand position, refreshed at most twice a second (a fight path at most twice a second)
        private Vector3 m_goal;
        private bool m_hasGoal;
        private float m_goalAt;
        private Vector3 m_alarmGoal;
        private Villager m_guardTo; // the guard a worker in danger runs to

        // attack bursts
        private int m_burstLeft;
        private float m_nextSwing;

        // reactions
        private Character m_watching;
        private bool m_watchWasSwinging;
        private float m_reactAt = -1f;
        private bool m_willBlock;
        private bool m_blocking;
        private float m_blockUntil;

        // dodging
        private bool m_willDodge;
        private float m_dodgeUntil;
        private float m_dodgeSafeFrom;
        private float m_dodgeSafeUntil;
        private Vector3 m_dodgeDir;
        /// <summary>In the part of a roll where a swing that can be dodged misses (checked by the damage hook).</summary>
        public bool Dodging => Time.time >= m_dodgeSafeFrom && Time.time < m_dodgeSafeUntil;

        // who was given a mead lately (by ZDO), so a friend run on another game isn't given one twice
        private static readonly Dictionary<ZDOID, float> s_meadUntil = new Dictionary<ZDOID, float>();

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_meadUntil.Clear();
        }

        // role extras
        private float m_tauntAt;
        private float m_healAt;
        private float m_supportAt;
        private float m_reequipAt = -1f;
        private Character m_healTarget;

        public CombatDriver(Villager v) { V = v; }

        /// <summary>
        /// The driver wants control: an enemy to fight, somewhere to run, or (a healer) a friend to help with no enemy about.
        /// </summary>
        public bool Engaged => Target != null || Now == Stance.Flee || Now == Stance.Alarm || Now == Stance.CallGuards
                               || (Now == Stance.Fight && m_healTarget != null);

        /// <summary>
        /// A fight this follower shouldn't be pulled out of by the catch-up: one you pointed at, or one it's
        /// about to finish (see Leaving).
        /// </summary>
        public bool KeepsFight => Target != null && (m_finishingOff || m_orderedFight);
        private bool m_finishingOff, m_orderedFight;

        // how the leader is moving, from where they were at the last decision (works for any player's character)
        private Vector3 m_ownerLast;
        private float m_ownerLastAt = -100f;
        private Vector3 m_ownerVel;
        private float m_leavingSince = -1f;

        /// <summary>Something that can't wait for the next decision.</summary>
        public bool WantsThinkNow =>
            m_hitFlag
            || CheckNews()
            || (Target != null && (Target.IsDead() || !Target))
            || (Target != null && Now == Stance.Fight && TargetOnMe() != m_targetWasOnMe) // it turned on this villager, or away
            || (!m_retreat.On && Target != null && Time.time >= m_retreat.NextAt && VillagerConfig.RetreatSeconds.Value > 0f && V.m_humanoid.GetMaxHealth() > 0f
                && V.m_humanoid.GetHealth() / V.m_humanoid.GetMaxHealth() < RetreatLine);

        /// <summary>The share of health below which it backs off: normally 25 %; confident and nervous villagers differ, a
        /// Berserker 10 %. Read by WantsThinkNow and FightStance alike: when the two disagreed, a hurt Berserker made a full
        /// decision every frame.</summary>
        private float RetreatLine => Specialisations.RetreatAt(V, Traits.RetreatAt(V));

        /// <summary>An order came in (or you hit something, a guard was called...); decide again at once.</summary>
        public void Nudge() => m_hitFlag = true;

        /// <summary>
        /// You hit something, or something hit you: your companions this game runs within 40 m decide at once, unless
        /// they're already on it.
        /// </summary>
        internal static void NudgeCompanions(long playerId, Vector3 at, Character about)
        {
            if (playerId == 0L) return;
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || !v.IsRunHere || v.OwnerId != playerId || v.CurrentMode != Villager.Mode.Follow || v.m_combat == null) continue;
                if (v.m_combat.Target == about || (v.transform.position - at).sqrMagnitude > 40f * 40f) continue;
                v.m_combat.Nudge();
            }
        }

        /// <summary>Every villager this game runs within r of a point, that isn't down, decides at once.</summary>
        internal static void NudgeNear(Vector3 at, float r, Villager except)
        {
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || v == except || !v.IsRunHere || v.IsDown || v.CurrentMode == Villager.Mode.Wild || v.m_combat == null) continue;
                if ((v.transform.position - at).sqrMagnitude <= r * r) v.m_combat.Nudge();
            }
        }

        // ---------- news: deciding at once when something changes ----------

        private int m_newsGen = -1;
        private bool m_news;
        private bool m_targetWasOnMe;
        private HashSet<Character> m_inSight = new HashSet<Character>(), m_inSightNext = new HashSet<Character>();
        private float m_fullDecideAt;

        /// <summary>
        /// Out of a fight, once per rebuild of the shared enemy list: an enemy within its notice range that wasn't there at
        /// the last look, or that has just gone after someone, is news, and the villager decides at once instead of at its
        /// next timed decision. Cheap: it only looks when the list was rebuilt.
        /// </summary>
        private bool CheckNews()
        {
            if (m_news) return true;
            if (Engaged || !V.IsRunHere || (V.CurrentMode == Villager.Mode.Wild && !V.IsTestFighter) || V.IsDown) return false;
            if (V.CurrentMode != Villager.Mode.Follow && V.m_brain != null && V.m_brain.Far && !V.Guarding) return false; // the game's AI fights there
            List<Threats.Entry> all = Threats.All; // rebuilds it when due
            if (Threats.Gen == m_newsGen) return false;
            m_newsGen = Threats.Gen;
            float r = NoticeRange();
            Vector3 me = V.transform.position;
            m_inSightNext.Clear();
            bool news = false;
            for (int i = 0; i < all.Count; i++)
            {
                Threats.Entry e = all[i];
                if (e.C == null || e.C.IsDead() || (e.Pos - me).sqrMagnitude > r * r) continue;
                m_inSightNext.Add(e.C);
                if (e.News || !m_inSight.Contains(e.C)) news = true;
            }
            HashSet<Character> swap = m_inSight; m_inSight = m_inSightNext; m_inSightNext = swap;
            m_news = news;
            return news;
        }

        /// <summary>How far off an enemy is worth deciding about at once: what this villager would go after from here.</summary>
        private float NoticeRange()
        {
            Villager.Mode mode = V.CurrentMode;
            if (mode == Villager.Mode.Work && !V.Guarding) return Mathf.Max(15f, Mathf.Max(VillagerConfig.DangerRange.Value, VillagerConfig.CorneredRange.Value)); // one after them counts within 15 m
            float range = mode == Villager.Mode.Work ? VillagerConfig.GuardEngageRange.Value : VillagerConfig.FollowerEngageRange.Value * 1.5f;
            if (mode == Villager.Mode.Follow) range = Mathf.Max(range, VillagerConfig.WheelAttackRange.Value); // what's after you, from further
            return range;
        }

        /// <summary>
        /// Out of a fight, no enemy within 50 m (the shared list only holds those within 40 m of a villager), no attack
        /// order, no alarm or call for the guards, and not a healer: the timed decision would find nothing, so it's skipped.
        /// A full decision still comes every 3 s, so a change of gear or role is seen.
        /// </summary>
        private bool Quiet()
        {
            if (Target != null || Now != Stance.None || m_hitFlag || Time.time >= m_fullDecideAt) return false;
            if (Role == CombatRole.Role.Healer || Orders.AttackTarget(V) != null || Orders.BreakingOff(V)) return false;
            if (Threats.Near(V.transform.position, 50f).Count > 0) return false;
            if (HomeAlarm(out _)) return false;
            if (V.Guarding && GuardCall.For(V, out _, out _)) return false;
            return true;
        }

        /// <summary>Called from the damage watch when this villager is hit by someone.</summary>
        public void OnHit(Character attacker)
        {
            if (attacker == null || attacker == V.m_humanoid) return;
            if (attacker is Player) return; // a stray hit from a player is not a reason to fight them
            m_lastAttacker = attacker;
            m_lastHitAt = Time.time;
            NoteLanded(attacker);
            m_hitFlag = true;
            // a tank that takes a hit on its shield keeps that one on itself
            if (Role == CombatRole.Role.Tank && m_blocking && V.CurrentMode != Villager.Mode.Wild) TauntEnemy(attacker);
        }

        // ---------- deciding ----------

        /// <summary>
        /// Called by the combat layer whenever the brain thinks. A new decision (whom to fight, which stance, retreat)
        /// comes every CombatDecideMin to Max seconds, every CombatEngagedMin to Max while fighting, or at once
        /// when hit or the target dies. True = the driver wants control.
        /// </summary>
        public bool Think()
        {
            if (!m_hitFlag && Time.time < m_nextDecide && !WantsThinkNow) return Engaged;
            // your companions don't wait their turn behind the other villagers' decisions
            bool quiet = Quiet(); // nothing anywhere near: skip the decision (no budget used either)
            if (!quiet && !Companion && !CombatBudget.Take()) return Engaged; // keep the last decision until there is room this frame
            m_hitFlag = false;
            m_news = false;
            m_nextDecide = Time.time + Keen * (Target != null
                ? Random.Range(Perf.CombatEngagedMin, Perf.CombatEngagedMax)   // in a fight, more often
                : Random.Range(Perf.CombatDecideMin, Perf.CombatDecideMax));
            if (quiet) { FightLog.Skipped(V); return Engaged; }
            m_fullDecideAt = Time.time + 3f;
            Character before = Target;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            Decide();
            FightLog.Decided(V, System.Diagnostics.Stopwatch.GetTimestamp() - t0);
            m_targetWasOnMe = TargetOnMe();
            ShareTarget(); // for villagers run on other games
            if (before == null && Target != null) FightLog.Reaction(V, Target, Threats.AlertAt(Target)); // from when it went after anyone
            return Engaged;
        }

        /// <summary>Following you. Companions decide about twice as often and fight harder than other villagers.</summary>
        internal bool Companion => V.CurrentMode == Villager.Mode.Follow || V.IsTestFighter; // the battle test measures companions

        /// <summary>The share of the usual waits a companion waits (decisions, gaps between combos).</summary>
        internal float Keen => Companion ? 0.5f : 1f;

        /// <summary>
        /// Whom to fight, and how: reads the world (Gather), lets TargetRules pick (Rules/TargetRules.cs), carries out the
        /// pick (ApplyPick), then sets the stance for the fight, or for no fight.
        /// </summary>
        private void Decide()
        {
            Role = CombatRole.Effective(V);
            if (Target != null) V.NoteMeadsInFight();
            Character owner = OwnerCharacter();
            Gather(owner, out bool guard);
            TargetPick p = TargetRules.Decide(m_sit, this);
            ApplyPick(p, owner);
            if (Target != null) { Looks.FightStarts(V); FightStance(p.Index == m_sit.Ordered, TargetRules.LetsItCome(m_sit, p)); } // hands free no more
            else NoFight(guard);
            if (Specialisations.UsedGetUp(V)) WatchFight();
        }

        /// <summary>
        /// Holdfast gets up by itself once a fight. A moment without a target isn't the end of one: it's over once nothing near
        /// has been after anyone for FightOverSeconds.
        /// </summary>
        private void WatchFight()
        {
            bool on = Target != null;
            if (!on)
                foreach (Threats.Entry e in Threats.Near(V.transform.position, 40f))
                    if (!Harmless(e.C) && (e.Target != null || Dist(e.C) < 15f)) { on = true; break; }
            // looked at only now and then in quiet times: a fight after a while without any is a new one
            if (Time.time - m_fightSeenAt > FightOverSeconds) Specialisations.FightOver(V);
            if (on) m_fightSeenAt = Time.time;
        }
        private float m_fightSeenAt = -100f;
        private const float FightOverSeconds = 10f;

        /// <summary>In a fight: fight, hold back, or retreat for a while when badly hurt.</summary>
        private void FightStance(bool ordered, bool letsItCome)
        {
            // a retreat lasts RetreatSeconds (less if they heal up), and comes at most once every RetreatCooldown;
            // in between they fight on, however hurt (RetreatRules).
            float low = RetreatLine;
            // its own worst hit lately, or what an enemy close by is known to land through its armor
            float worst = Mathf.Max(WorstHitLately(), RetreatRules.KnownThreat(m_sit, m_cands.IndexOf(Target), VillagerArmor.BodyArmor(V.m_humanoid))
                                                      * KnockOut.DamageShare(V.transform.position)); // less with more players near
            RetreatChange change = RetreatRules.Update(ref m_retreat, Time.time, V.m_humanoid.GetHealth(), V.m_humanoid.GetMaxHealth(),
                low, worst, VillagerConfig.RetreatSeconds.Value, VillagerConfig.RetreatCooldown.Value);
            if (FightLog.Active)
            {
                if (change == RetreatChange.Started)
                    FightLog.GuardStep(V, m_retreat.Why == RetreatWhy.OneMoreHit
                        ? "backed off: one more hit like the worst it took or knows of would put it down" : "backed off: badly hurt");
                else if (change == RetreatChange.WantedTooSoon && !m_retreatWanted)
                    FightLog.GuardStep(V, "didn't back off: it did less than RetreatCooldown ago");
            }
            m_retreatWanted = change == RetreatChange.WantedTooSoon;

            m_keepOut = m_sit.Passive && !ordered; // Passive backs off from what comes at it
            if (m_keepOut) Now = Stance.Retreat;
            else if (RetreatRules.BacksOff(m_retreat, Role == CombatRole.Role.Tank, Heavy(Target))) Now = Stance.Retreat; // a tank: from a troll, or one hit from down
            else if (!Tactics && Role != CombatRole.Role.Archer && Role != CombatRole.Role.Mage && VillagerConfig.Stamina.Value
                     && V.m_food.Stamina < SwingCost() * 2f) Now = Stance.HoldBack; // MeleeTick handles it
            else if (letsItCome && Role != CombatRole.Role.Archer && Role != CombatRole.Role.Mage
                     && Dist(Target) > ComeClose(Target)) Now = Stance.HoldBack;   // let it come to them
            else Now = Stance.Fight;
            V.m_ai.m_targetCreature = Target;
            V.m_ai.SetAlerted(true);
            EquipForFight(Dist(Target));
            if (Role == CombatRole.Role.Healer) { HealSelf(); FindHealTarget(); }
            Specialisations.Spot(V, Target); // a Spotter's target is the group's
        }

        /// <summary>
        /// Defensive: an enemy this close (middle to middle) has come to it, and it fights: about in reach of its own weapon,
        /// or of the enemy's swing if that's longer. A flat 4 m left it standing in a troll's reach without hitting back.
        /// </summary>
        private float ComeClose(Character c) => Mathf.Max(V.Reach() + BodyRadius(c) + 1f, Danger(c) + 0.5f);

        /// <summary>No one to fight: a worker may flee or call the guards, a guard may answer an alarm, a healer tends.</summary>
        private void NoFight(bool guard)
        {
            bool worker = m_sit.Worker;
            List<EnemyFacts> es = m_sit.Enemies;
            V.m_ai.m_targetCreature = null;
            V.m_ai.SetAlerted(false);
            SetBlock(false);

            // asleep, a heavy sleeper sleeps through the alarm (only an enemy after them wakes them), and a light
            // sleeper wakes for any enemy within 30 m before the alarm sounds.
            bool asleep = worker && !Expedition.IsAway(V) && Routine.IsSleepTime(V);
            bool alarm = HomeAlarm(out _) && !(asleep && Traits.Has(V, Traits.T.HeavySleeper));
            bool noise = asleep && Traits.Has(V, Traits.T.LightSleeper) && TargetRules.Closest(es, 30f, TargetRules.Want.Any) >= 0;
            // only a raid (or the alarm sounded by hand) sends workers indoors. A worker in danger (an enemy after
            // them, or awake with one close by) calls the guards and runs to the nearest one; everyone else carries on.
            if (worker && alarm)
            {
                Now = Stance.Flee;
                Why = "raid alarm";
                return;
            }
            bool afterMe = TargetRules.Closest(es, 15f, TargetRules.Want.AfterMeOnly) >= 0;
            bool close = !asleep && TargetRules.Closest(es, Mathf.Max(0f, VillagerConfig.DangerRange.Value), TargetRules.Want.Any) >= 0;
            if (worker && (afterMe || close || noise))
            {
                Why = afterMe ? "an enemy is after me" : noise ? "woke at a noise" : "an enemy close by";
                Villager g = VillagerConfig.CallGuards.Value ? GuardCall.NearestGuard(V) : null;
                if (g != null)
                {
                    GuardCall.Raise(V);
                    m_guardTo = g;
                    Now = Stance.CallGuards;
                    return;
                }
                Now = Stance.Flee; // no guard to call: take cover as before
                return;
            }
            if (guard && GuardCall.For(V, out Vector3 caller, out string who))
            {
                Now = Stance.Alarm;
                m_alarmGoal = caller;
                Why = $"{who} called the guards";
                return;
            }
            if (guard && HomeAlarm(out Vector3 trouble))
            {
                Now = Stance.Alarm;
                Vector3? point = Patrol.NearestPoint(V, trouble);
                m_alarmGoal = point ?? trouble;
                Why = "raid alarm";
                return;
            }
            if (Role == CombatRole.Role.Healer) HealSelf();
            if (Role == CombatRole.Role.Healer && FindHealTarget())
            {
                Now = Stance.Fight; // tending the hurt counts as being in the fight
                return;
            }
            Now = Stance.None;
            if (m_wasEquippedForFight) { m_wasEquippedForFight = false; EquipForRole(V); }
        }

        /// <summary>The raid alarm at home. Out at a work camp it's not for them.</summary>
        private bool HomeAlarm(out Vector3 trouble)
        {
            trouble = Vector3.zero;
            return !Expedition.IsAway(V) && RaidAlarm.On(V.Center, V.Radius, out trouble);
        }

        private bool m_wasEquippedForFight;
        private bool m_keepOut;   // backing off because the stance is Passive, not because it's hurt
        private RetreatState m_retreat; // one short retreat a minute
        private bool m_retreatWanted;   // fight log: "didn't back off" once per stretch

        // the hits it took lately (after armor and blocks): one more like the worst, and it backs off
        private readonly float[] m_hitAt = new float[8], m_hitDamage = new float[8];
        private int m_hitNext;

        /// <summary>A creature's hit on this villager, as it lands (KnockOut, after armor and blocks).</summary>
        internal void NoteHitTaken(float damage)
        {
            if (damage <= 0f) return;
            m_hitAt[m_hitNext] = Time.time;
            m_hitDamage[m_hitNext] = damage;
            m_hitNext = (m_hitNext + 1) % m_hitAt.Length;
        }

        /// <summary>The biggest hit it took in the last RetreatRules.HitMemory seconds (0: none).</summary>
        private float WorstHitLately()
        {
            float worst = 0f;
            for (int i = 0; i < m_hitAt.Length; i++)
                if (m_hitDamage[i] > worst && Time.time - m_hitAt[i] <= RetreatRules.HitMemory) worst = m_hitDamage[i];
            return worst;
        }

        private readonly List<Threats.Entry> m_near = new List<Threats.Entry>();

        private float Dist(Character c) => c != null ? Vector3.Distance(c.transform.position, V.transform.position) : float.MaxValue;

        /// <summary>
        /// How far the enemy's body reaches from its middle toward this villager: its collider as it really stands
        /// (scaled, and off-centre), never less than the game's own radius. A big boss reaches further than its
        /// radius says, and measuring from its middle left melee villagers pressed against it, never "in reach".
        /// </summary>
        private float BodyRadius(Character c)
        {
            float r = c.GetRadius();
            Collider col = c.m_collider;
            if (col == null || !col.enabled) return r;
            try
            {
                Vector3 me = V.transform.position;
                Bounds b = col.bounds;
                Vector3 probe = new Vector3(me.x, Mathf.Clamp(me.y + 1f, b.min.y, b.max.y), me.z);
                Vector3 p = col.ClosestPoint(probe);
                float body = Geo.FlatLen(c.transform.position - me) - Geo.FlatLen(p - me);
                return Mathf.Clamp(body, r, Mathf.Max(r, 6f));
            }
            catch { return r; }
        }

        // test builds: why it took on no enemy (counted at most every half second).
        private float m_noTargetAt;
        private void NoTarget(string why)
        {
            if (Time.time - m_noTargetAt < 0.5f) return;
            m_noTargetAt = Time.time;
            FightLog.GuardStep(V, "no target: " + why);
        }

        // test builds: why a swing it wanted was held back (counted at most every half second).
        private float m_heldAt;
        private void Held(string why)
        {
            if (Time.time - m_heldAt < 0.5f) return;
            m_heldAt = Time.time;
            FightLog.GuardStep(V, "swing held: " + why);
        }

        /// <summary>
        /// The leader is leaving this follower behind: more than FollowerDisengageDistance away and moving away
        /// from it, or more than twice that and on the move at all. Standing still, they're fighting too: it stays.
        /// </summary>
        private bool Leaving(Character owner, Vector3 me)
        {
            float dis = VillagerConfig.FollowerDisengageDistance.Value;
            Vector3 op = owner.transform.position;
            float now = Time.time;
            float dt = now - m_ownerLastAt;
            if (dt > 3f) m_ownerVel = Vector3.zero; // too long ago to say
            else if (dt > 0.2f) { m_ownerVel = (op - m_ownerLast) / dt; m_ownerVel.y = 0f; }
            if (dt > 0.2f) { m_ownerLast = op; m_ownerLastAt = now; }
            if (dis <= 0f) return false;

            Vector3 away = op - me;
            away.y = 0f;
            float d = away.magnitude;
            if (d <= dis) return false;
            float speed = m_ownerVel.magnitude;
            if (d > dis * 2f) return speed > 1f;
            return speed > 2.5f && Vector3.Dot(m_ownerVel, away / d) > 2f;
        }

        private Character OwnerCharacter()
        {
            foreach (Player p in Player.GetAllPlayers())
                if (p && p.GetPlayerID() == V.OwnerId) return p;
            return null;
        }

        // ---------- heavy hitters, peeling, spreading out, danger zones ----------
        private bool m_escaping;
        private float m_dangerCheckAt;

        private float m_drawnBlindSince = -1f; // bow drawn, with no line since
        private float m_blindSince = -1f; // shooting from here, with no line since
        private const float NoShotSeconds = 8f; // longer than any bow's draw or crossbow's reload
        private Character m_hereFor;      // shooting at this one from where it stands
        private float m_hereSince, m_hereAt;
        private bool m_forYou;
        private Character m_ownerSwing;
        private float m_ownerSwingAt;

        /// <summary>
        /// The enemy you're swinging at: while you attack, the nearest one within 7 m of you and in front of you
        /// (70 degrees either side). Remembered 8 s, as long as it's alive.
        /// </summary>
        private Character OwnerSwingTarget(List<Threats.Entry> near, Player owner)
        {
            if (owner.InAttack())
            {
                Vector3 op = owner.transform.position;
                Vector3 fwd = Flat(owner.transform.forward);
                Character best = null;
                float bestD = 7f;
                foreach (Threats.Entry e in near)
                {
                    if (e.C == null || e.C.IsDead() || Harmless(e.C)) continue;
                    Vector3 to = e.C.transform.position - op;
                    float d = Geo.FlatLen(to);
                    if (d > bestD || Vector3.Angle(fwd, Flat(to)) > 70f) continue;
                    bestD = d;
                    best = e.C;
                }
                if (best != null) { m_ownerSwing = best; m_ownerSwingAt = Time.time; }
            }
            if (m_ownerSwing == null || !m_ownerSwing || m_ownerSwing.IsDead() || Time.time - m_ownerSwingAt > 8f) { m_ownerSwing = null; return null; }
            return near.Exists(e => e.C == m_ownerSwing) ? m_ownerSwing : null;
        }

        /// <summary>A deer, a hare: no attack of its own (not a humanoid), or an animal's brain.</summary>
        private static bool Harmless(Character c) => c != null && (!(c is Humanoid) || c.GetBaseAI() is AnimalAI);

        private static bool FighterNear(List<Threats.Entry> near)
        {
            foreach (Threats.Entry e in near) if (e.C != null && !e.C.IsDead() && !Harmless(e.C)) return true;
            return false;
        }

        /// <summary>A troll, a boss or anything that big: hits too hard to trade blows with.</summary>
        internal static bool Heavy(Character c) =>
            c != null && (c.IsBoss() || c.GetMaxHealth() >= 400f || c.GetRadius() >= 1f);

        /// <summary>
        /// Where round the enemy a non-tank melee villager stands: each villager on the same enemy takes its own angle (0,
        /// +55, -55, +110, -110 degrees), and against a heavy hitter that's after someone else it stays off its front.
        /// </summary>
        private Vector3 SpreadDir(Vector3 baseDir)
        {
            if (!Tactics || Target == null || baseDir.sqrMagnitude < 0.01f) return baseDir;
            int slot = 0;
            ZDOID enemy = IdOf(Target);
            foreach (Villager o in Villager.Instances) // also villagers another game runs (a friend's), from their saved data
            {
                if (o == null || o == V || !FightingIt(o, enemy, out CombatRole.Role r) || r == CombatRole.Role.Tank) continue;
                if (Before(o)) slot++;
            }
            bool boss = Target.IsBoss();
            float[] angles = boss ? s_bossAngles : s_angles; // wider round a boss, so one sweep or slam catches fewer
            Vector3 dir = Quaternion.Euler(0f, angles[slot % angles.Length], 0f) * baseDir.normalized;
            if (Heavy(Target) && (boss || !TargetOnMe())) // a boss: off its front even when it's after this one
            {
                Vector3 fwd = Flat(Target.transform.forward);
                if (fwd.sqrMagnitude > 0.01f && Vector3.Angle(fwd, dir) < 70f)
                {
                    Vector3 right = Vector3.Cross(Vector3.up, fwd);
                    dir = Vector3.Dot(dir, right) >= 0f ? Quaternion.Euler(0f, 30f, 0f) * right : Quaternion.Euler(0f, -30f, 0f) * -right;
                }
            }
            return dir.normalized;
        }

        /// <summary>Where an archer goes to shoot from: the best scored spot, or straight out at its distance.</summary>
        private Vector3 RangedStand(Vector3 t, float far, bool bow)
        {
            if (bow && Tactics && SightOn && Role == CombatRole.Role.Archer)
            {
                Vector3 s = ScoredBowSpot(t, far);
                if (s != Vector3.zero) return s;
            }
            return t + RangedSpread(Flat(V.transform.position - t)) * far;
        }

        private static readonly float[] s_angles = { 0f, 55f, -55f, 110f, -110f };
        private static readonly float[] s_bossAngles = { 0f, 70f, -70f, 140f, -140f };
        private static readonly float[] s_rangedAngles = { 0f, 35f, -35f, 70f, -70f };

        /// <summary>
        /// An archer or mage against a boss: each takes its own angle (0, +35, -35, +70, -70 degrees round it), so
        /// they don't stand in one line for a breath, a beam or a thrown rock.
        /// </summary>
        private Vector3 RangedSpread(Vector3 baseDir)
        {
            if (Target == null || !Target.IsBoss() || baseDir.sqrMagnitude < 0.01f) return baseDir;
            int slot = 0;
            ZDOID enemy = IdOf(Target);
            foreach (Villager o in Villager.Instances)
            {
                if (o == null || o == V || !FightingIt(o, enemy, out CombatRole.Role r)) continue;
                if (r != CombatRole.Role.Archer && r != CombatRole.Role.Mage) continue;
                if (Before(o)) slot++;
            }
            return (Quaternion.Euler(0f, s_rangedAngles[slot % s_rangedAngles.Length], 0f) * baseDir.normalized).normalized;
        }

        /// <summary>
        /// In a boss fight (there's no keeping out of a boss's poison), or while it resists poison, a melee fighter or tank
        /// goes into it after its enemy and stays while it fights (not while it backs off hurt). Otherwise it keeps out like
        /// anyone. Archers, mages and healers always keep out, but for a healer, on the same terms, with a friend about to fall.
        /// </summary>
        private bool ThroughPoison
        {
            get
            {
                bool wants = Role == CombatRole.Role.Melee || Role == CombatRole.Role.Tank ? Now == Stance.Fight
                    : Role == CombatRole.Role.Healer && Now != Stance.Retreat && Dying(m_healTarget);
                if (!wants) return false;
                if (Time.time >= m_poisonLookAt)
                {
                    m_poisonLookAt = Time.time + 0.5f;
                    m_poisonOk = BossNear(40f) || ResistsPoison();
                }
                return m_poisonOk;
            }
        }
        private float m_poisonLookAt;
        private bool m_poisonOk;

        private bool BossNear(float range)
        {
            Vector3 at = V.transform.position;
            List<Nearby.Entry> all = Nearby.All;
            for (int i = 0; i < all.Count; i++)
            {
                Character c = all[i].C;
                if (c != null && !all[i].Player && !all[i].Villager && (all[i].Pos - at).sqrMagnitude <= range * range && c.IsBoss() && !c.IsDead()) return true;
            }
            return false;
        }

        /// <summary>As the game reckons it for a hit: a resistance mead at work, or anything else that gives it.</summary>
        private bool ResistsPoison()
        {
            HitData.DamageModifier m = V.m_humanoid.GetDamageModifiers().GetModifier(HitData.DamageType.Poison);
            return m == HitData.DamageModifier.Resistant || m == HitData.DamageModifier.VeryResistant
                || m == HitData.DamageModifier.Immune || m == HitData.DamageModifier.Ignore;
        }

        /// <summary>Standing in poison, fire or lava: out to the nearest clear spot. True while it's getting out.</summary>
        private bool DangerTick(float dt)
        {
            if (!Tactics || !SightOn || V.m_humanoid.InAttack()) { m_escaping = false; return false; }
            if (!m_escaping && Time.time < m_dangerCheckAt) return false;
            m_dangerCheckAt = Time.time + 0.2f; // five times a second is enough to notice a cloud landing
            Vector3 me = V.transform.position;
            bool poisonToo = !ThroughPoison;
            string what = DangerZones.At(me, 0.3f, out Vector3 c, out float r, poisonToo);
            if (what == null) { m_escaping = false; return false; }
            Vector3 to = DangerZones.WayOut(me, c, poisonToo);
            if (to == Vector3.zero) { m_escaping = false; return false; } // nowhere clear: fight on
            if (!m_escaping) FightLog.GuardStep(V, "stepped out of " + what);
            m_escaping = true;
            SetBlock(false);
            V.SetStatus($"getting out of the {what}");
            Steer(to, 0.4f, dt);
            return true;
        }

        private bool IsAlly(Character c)
        {
            if (c == null) return false;
            Villager o = c.GetComponent<Villager>();
            return o != null && o != V && o.IsValid && o.OwnerId == V.OwnerId;
        }

        // ---------- gear ----------

        /// <summary>Outside a fight: the weapon that fits the role (bow for archers, staff for mages, melee for the rest).</summary>
        public static void EquipForRole(Villager v)
        {
            if (!v.PackReady) return;
            if (GearLocks.ApplyWeapon(v)) return; // the weapon you picked in the villager panel
            switch (CombatRole.Effective(v))
            {
                case CombatRole.Role.Archer:
                    if (CombatRole.EquipRanged(v)) return;
                    break;
                case CombatRole.Role.Mage:
                    if (CombatRole.EquipStaff(v, Skills.SkillType.ElementalMagic)) return;
                    break;
            }
            if (!CombatRole.EquipMelee(v)) GearUtil.EquipBestWeapon(v.m_humanoid, v.Pack.GetAllItems());
        }

        /// <summary>The fight's weapon and arrows, picked for the enemy in front of it (Matchups).</summary>
        private void EquipForFight(float dist)
        {
            if (!V.PackReady || V.m_humanoid.InAttack()) return; // not mid-swing
            ItemDrop.ItemData before = V.m_humanoid.GetCurrentWeapon();
            Matchups.Against = Target;
            try { EquipForFightInner(dist); }
            finally { Matchups.Against = null; }
            if (m_drawing && V.m_humanoid.GetCurrentWeapon() != before) BowCancel(); // another weapon in hand: the draw is off
        }

        private void EquipForFightInner(float dist)
        {
            m_wasEquippedForFight = true;
            // an archer with no arrows left fights melee, even with a bow picked in the villager panel
            if (CombatRole.Chosen(V) == CombatRole.Role.Archer && V.AmmoWeapon() != null && CombatRole.BestRanged(V.Pack.GetAllItems()) == null)
            {
                OutOfAmmo(V.m_humanoid.GetCurrentWeapon());
                if (!CombatRole.EquipMelee(V)) UnequipAmmoWeapon();
                return;
            }
            if (GearLocks.ApplyWeapon(V)) return; // the weapon you picked in the villager panel
            if (m_shootFrom != null && m_shootFrom == Target && CombatRole.EquipRanged(V)) return; // out of melee reach
            switch (Role)
            {
                case CombatRole.Role.Archer:
                    if (Time.time < m_crowdedUntil && CombatRole.EquipMelee(V)) return; // friends in every line
                    if (dist < 4f && !Specialisations.KeepsBow(V) && CombatRole.EquipMelee(V)) return; // not a Bowfighter
                    if (CombatRole.EquipRanged(V)) return;
                    break;
                case CombatRole.Role.Mage:
                    ItemDrop.ItemData staff = CombatRole.BestStaff(V.Pack.GetAllItems(), Skills.SkillType.ElementalMagic);
                    if (staff != null && (dist >= 3f || Specialisations.StaffUpClose(V)) // Frostbinder, Battlemage
                        && V.m_food.Eitr >= CombatRole.EitrCost(staff) * LevelPerks.EitrUse(V) * Specialisations.EitrFactor(V, Target)
                        && CombatRole.EquipStaff(V, Skills.SkillType.ElementalMagic)) return;
                    break; // out of eitr: fight with a melee weapon until it comes back
            }
            if (!CombatRole.EquipMelee(V)) GearUtil.EquipBestWeapon(V.m_humanoid, V.Pack.GetAllItems());
        }

        // ---------- every frame ----------

        /// <summary>Runs every frame while the combat layer has control. Always drives the villager itself (false).</summary>
        public bool Tick(float dt)
        {
            UpdateRecovering();
            BowMaintain(dt); // the bow string, every frame
            UpdateBlock();
            if (Pinned) return PinnedTick(); // on a ship's deck spot
            if (Time.time < m_dodgeUntil)
            {
                // mid-roll, nothing else this frame.
                V.m_ai.MoveTowards(m_dodgeDir, true);
                V.SetStatus("dodging");
                return false;
            }

            m_fightSteer = false;
            if (Tactics && StepTick()) return false; // a step out of a swing under way

            if (m_reequipAt > 0f && Time.time >= m_reequipAt)
            {
                m_reequipAt = -1f;
                EquipForFight(Dist(Target));
            }

            if (m_afterComboAt > 0f && Time.time >= m_afterComboAt && !V.m_humanoid.InAttack())
            {
                m_afterComboAt = -1f;
                if (Tactics && Now == Stance.Fight) AfterCombo(); // step back out of its reach
            }

            switch (Now)
            {
                case Stance.Flee: FleeTick(dt); return false;
                case Stance.Alarm: AlarmTick(dt); return false;
                case Stance.CallGuards: CallGuardsTick(dt); return false;
            }

            if (Target == null || !Target || Target.IsDead())
            {
                if (Role == CombatRole.Role.Healer && m_healTarget != null) { HealTick(dt); return false; }
                V.StopMoving();
                return false;
            }

            m_fightSteer = !DungeonWays.Inside(V.transform.position); // no new doors on the way, unless you said attack or in a dungeon
            if (DangerTick(dt)) return false; // out of poison, fire or lava first
            Vector3 me = V.transform.position;
            Vector3 t = Target.transform.position;
            float d = Vector3.Distance(me, t);
            float reach = V.Reach() + BodyRadius(Target);
            ItemDrop.ItemData weapon = V.m_humanoid.GetCurrentWeapon();
            if (V.PackReady && OutOfAmmo(weapon)) weapon = V.m_humanoid.GetCurrentWeapon(); // melee (or fists) instead
            bool ranged = CombatRole.IsRanged(weapon) || (CombatRole.IsStaff(weapon) && Role == CombatRole.Role.Mage);

            // a healer breaks off for a hurt friend unless its own enemy is after it and close, and anyway when the friend
            // is about to fall. Not while it backs off itself: a healer that's down helps nobody
            if (Role == CombatRole.Role.Healer && Now != Stance.Retreat && m_healTarget != null
                && (d - BodyRadius(Target) > 3f || EnemyTargets.TargetOf(Target) != V.m_humanoid || Dying(m_healTarget))) { HealTick(dt); return false; }
            if (Role == CombatRole.Role.Mage && Now == Stance.Fight && ShieldTick(dt)) return false; // Spellguard

            if (Now == Stance.Retreat)
            {
                V.SetStatus(m_keepOut ? $"keeping out of the fight with {Name(Target)} (passive)"
                    : $"backing off from {Name(Target)} ({(m_retreat.Why == RetreatWhy.OneMoreHit ? "one more hit would put it down" : "hurt")}, back in {Mathf.Max(0f, m_retreat.Until - Time.time):0} s)");
                Vector3 away = (me - t); away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = -V.transform.forward;
                Vector3 safe = SightOn ? SafeAway(t, 3f) : away.normalized; // not off a ledge or into the sea
                if (safe == Vector3.zero) { V.StopMoving(); Face(Target); return false; } // nowhere safe: stand and guard
                Vector3 goal = me + safe * 8f;
                Character owner = OwnerCharacter();
                // back toward you, but only when you're clear of the enemy and on its far side from it: a hurt companion
                // no longer walks back into the fight you're in
                if (owner != null && V.CurrentMode == Villager.Mode.Follow)
                {
                    Vector3 op = owner.transform.position;
                    if (Geo.FlatLen(op - t) > 6f && Vector3.Dot(Flat(op - t), safe) > 0.3f) goal = Vector3.Lerp(goal, op, 0.5f);
                }
                Steer(goal, 1f, dt);
                return false;
            }

            if (Now == Stance.HoldBack)
            {
                V.SetStatus(m_sit.HoldBack ? $"holding back as you said, watching {Name(Target)}" : $"catching their breath, watching {Name(Target)}");
                // Defensive stands its ground, facing it with the shield ready; only one getting its breath back gives way
                if (!m_sit.HoldBack && d < reach + 2f) Steer(t + (me - t).normalized * (reach + 3f), 0.8f, dt);
                else V.StopMoving();
                Face(Target);
                return false;
            }

            // Fight
            if (ranged && SightOn && m_shootFrom != Target && OutInDeepWater(Target)) m_shootFrom = Target; // shoot from the shore, don't wade out
            if (ranged && m_shootFrom == Target)
            {
                // no shot got off for a while (it's under water, behind the bank or too far out): leave it, unless you said attack
                if (m_hereFor != Target || Time.time - m_hereAt > 1f) { m_hereFor = Target; m_hereSince = Time.time; }
                m_hereAt = Time.time;
                if (Target != Orders.AttackTarget(V) && Time.time - Mathf.Max(m_hereSince, m_lastOwnSwingAt) > NoShotSeconds)
                {
                    FightLog.GuardStep(V, "let one go for a while: no shot at it from here");
                    BowCancel();
                    m_skipUntil[Target] = Time.time + 20f;
                    m_shootFrom = null;
                    m_hereFor = null;
                    Target = null;
                    m_hitFlag = true; // look for another at once
                    return false;
                }
                // no line from here for a second and a half: standing here is no use, go for it again
                if (OutInDeepWater(Target) || (BowOn && NeedsDraw(weapon) ? ClearBowLine(me, Target) : ClearShot(Target))) m_blindSince = -1f;
                else if (m_blindSince < 0f) m_blindSince = Time.time;
                else if (Time.time - m_blindSince > 1.5f)
                {
                    m_blindSince = -1f;
                    m_shootFrom = null;
                    m_chaseTarget = null;
                    BowCancel();
                    EquipForFight(d);
                    return false;
                }
                // out of melee reach (deep water, no way there): shoot from where they stand
                V.StopMoving();
                Face(Target);
                V.SetStatus($"shooting at {Name(Target)} from here (can't get to it)");
                if (BowOn && NeedsDraw(weapon)) { BowTick(weapon, d, d <= 40f); return false; }
                if (ReloadTick(weapon, dt)) return false; // a crossbow: loaded first
                if (d <= 40f && ClearShot(Target)) TrySwing(weapon, 10f);
                return false;
            }
            if (ranged)
            {
                // Sharpshooter shoots from further, Frostbinder holds its ground, Battlemage fights from 6 m.
                Specialisations.Spacing(V, VillagerConfig.RangedDistance.Value, out float far, out float backOff, out float slack);
                // a heavy hitter (a troll, a boss) coming for an archer: it keeps well clear
                if ((Role == CombatRole.Role.Archer || Role == CombatRole.Role.Mage) && Target.IsBoss() && far > 7f)
                {
                    backOff = Mathf.Max(backOff, 12f); // a boss: well back whoever it's after
                    far = Mathf.Max(far, 18f);
                }
                if (Role == CombatRole.Role.Archer && Heavy(Target) && TargetOnMe())
                {
                    backOff = Mathf.Max(backOff, 10f);
                    far = Mathf.Max(far, 16f);
                }
                bool bow = BowOn && NeedsDraw(weapon);
                bool xbow = NeedsReload(weapon); // a crossbow reaches as far as a bow
                bool clear = bow || xbow ? ClearBowLine(me, Target) : ClearShot(Target);
                // drawn with nothing to shoot at stops it walking: let the string go and move
                if (!bow || !m_drawing || clear) m_drawnBlindSince = -1f;
                else if (m_drawnBlindSince < 0f) m_drawnBlindSince = Time.time;
                else if (Time.time - m_drawnBlindSince > 0.7f) BowCancel();
                float shootRange = bow || xbow ? Mathf.Max(far + 8f, VillagerConfig.BowShootRange.Value) : far + 8f; // a bow reaches further than 20 m
                Vector3 spot = (bow || xbow) && !clear && d <= shootRange ? ClearShotSpot(backOff) : Vector3.zero; // step aside for a clear line; At any bow range
                if (Specialisations.Stepping(V, out Vector3 aside)) Steer(aside, 0.5f, dt); // a Ranger's step after a shot
                else if (d < backOff) Steer(t + RangedSpread(Flat(me - t)) * far, 1f, dt);
                else if (spot != Vector3.zero) Steer(spot, 0.6f, dt);
                else if ((bow || xbow) && clear && d <= shootRange) V.StopMoving(); // in reach with a clear line: stand and shoot
                else if (Bold && !clear) Steer(t, 2f, dt); // no line in a dungeon: toward it, until there is one
                else if (d > far + slack || !clear) Steer(RangedStand(t, far, bow), 2f, dt);
                else V.StopMoving();
                if (!bow || !m_drawing) Face(Target);
                V.SetStatus($"{(CombatRole.IsStaff(weapon) ? "casting at" : m_drawing ? "drawing on" : "shooting at")} {Name(Target)} ({Why})");
                if (bow) { BowTick(weapon, d, d <= shootRange && clear); return false; } // draws like a player; BowShootRange
                if (xbow && ReloadTick(weapon, dt)) return false; // loading the crossbow (it may walk meanwhile)
                if (d <= shootRange && clear)
                {
                    TrySwing(weapon, 10f);
                    if (m_lastOwnSwingAt == Time.time) Specialisations.NoteShot(V, Target); // Ranger
                }
                return false;
            }

            if (ThrowTick(weapon, d, reach)) return false; // a spear at one it can't get to
            if (TryLunge(weapon, d, reach)) return false;  // a knife's lunge
            if (MeleeCantReach(Target)) { CantReach(Target); if (Target == null) return false; }
            if (m_throwAt == Target) return false;          // lining up the throw
            if (Tactics && MeleeTick(weapon, d, reach)) return false; // stepping, spacing, getting its breath
            if (WallStep()) { V.SetStatus($"fighting {Name(Target)} ({Why})"); return false; } // on its way round a wall

            Vector3 from = me;
            if (Role == CombatRole.Role.Tank)
            {
                // Stand between the enemy and the one it would hurt.
                Character owner = OwnerCharacter();
                if (owner != null && Vector3.Distance(owner.transform.position, t) < 20f) from = owner.transform.position;
                else from = Expedition.Base(V);
                Taunt();
            }
            Vector3 side = Role == CombatRole.Role.Tank ? Flat(from - t) : SpreadDir(Flat(from - t)); // spread out, off a big swinger's front
            Vector3 stand = t + side * Mathf.Max(0.8f, reach * 0.8f);
            bool closing = d > reach + 1.5f && (Bold || Role != CombatRole.Role.Tank);
            if (closing) stand = t + Flat(me - t) * Mathf.Max(0.8f, reach * 0.8f); // closing in: straight for its nearest side
            else if (Tactics && SightOn && Role != CombatRole.Role.Tank) // in among it: the best of 12 spots round it
            {
                Vector3 scored = ScoredMeleeSpot(t, side, Mathf.Max(0.8f, reach * 0.8f));
                if (scored != Vector3.zero) stand = scored;
            }
            // a spot in or behind a wall (a crypt corridor, a doorway): its own side of the enemy instead
            if (SightOn && !Mover.Clear(t, stand)) stand = t + Flat(me - t) * Mathf.Max(0.8f, reach * 0.8f);
            if (d > reach * 0.95f) ChaseProgress(d); // no closer in 6 s = it can't get there
            else m_chaseTarget = null;
            if (Target == null) return false;
            if (d > reach * 0.95f && Tactics && SightOn && UnblockTick(dt)) { Face(Target); return false; } // something in the way
            if (d > reach * 0.95f) Steer(HeadOff(stand, d, reach), 0.4f, dt); // where it's going, not where it was
            else if (Role == CombatRole.Role.Tank && Vector3.Distance(me, stand) > 1.5f) Steer(stand, 0.4f, dt);
            else V.StopMoving();
            Face(Target, d <= reach);
            V.SetStatus($"fighting {Name(Target)} ({Why})");
            if (d <= reach) TrySwing(weapon, WeaponKind.SwingAngle(KindInHand(weapon))); // wide for sweeps, narrow for stabs
            else Held("out of reach");
            return false;
        }

        /// <summary>
        /// A bow or crossbow in hand with no ammo anywhere in the pack: tells you once, then a melee weapon from the
        /// pack goes in hand, or the bow is put away and it fights with its fists. True when it ran out.
        /// </summary>
        private bool OutOfAmmo(ItemDrop.ItemData weapon)
        {
            if (weapon == null || !CombatRole.IsRanged(weapon) || string.IsNullOrEmpty(weapon.m_shared.m_ammoType)) return false;
            if (CombatRole.AmmoFor(V.Pack.GetAllItems(), weapon) != null) { V.NoteHasAmmo(); return false; }
            V.NoteOutOfAmmo(weapon);
            BowCancel();
            if (!CombatRole.EquipMelee(V)) UnequipAmmoWeapon();
            return true;
        }

        private void UnequipAmmoWeapon()
        {
            ItemDrop.ItemData w = V.m_humanoid.GetCurrentWeapon();
            if (w != null && CombatRole.IsRanged(w) && !string.IsNullOrEmpty(w.m_shared.m_ammoType)) V.m_humanoid.UnequipItem(w, false);
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude < 0.001f ? Vector3.forward : v.normalized;
        }

        /// <summary>A friend for the status line and the fight log: a villager by their own name.</summary>
        private static string FriendName(Character c) => c != null && c.GetComponent<Villager>() is Villager o && o.IsValid ? o.VName : Name(c);

        private static string Name(Character c) => c != null ? Localization.instance.Localize(c.m_name) : "?";

        /// <summary>Moves toward a point, choosing a new path at most twice a second.</summary>
        private void Steer(Vector3 goal, float reach, float dt)
        {
            if (!m_hasGoal || Time.time - m_goalAt > 0.25f || Vector3.Distance(goal, m_goal) > 1.5f)
            {
                // not into poison, fire or lava to reach the enemy: wait at the edge instead
                if (!m_escaping && SightOn && DangerZones.At(goal, 0.6f, out _, out _, !ThroughPoison) != null
                    && DangerZones.At(V.transform.position, 0.3f, out _, out _, !ThroughPoison) == null)
                {
                    V.StopMoving();
                    return;
                }
                m_goal = goal;
                m_goalAt = Time.time;
                m_hasGoal = true;
            }
            V.m_mover.NoNewDoors = m_fightSteer && SightOn && Target != Orders.AttackTarget(V);
            V.m_mover.Hurry = true; // a fight is no place to walk
            if (!V.MoveTo(m_goal, reach, dt)) m_walkFrame = Time.frameCount;
            V.m_mover.NoNewDoors = false;
            V.m_mover.Hurry = false;
        }

        private int m_walkFrame = -1; // the last frame it walked somewhere (Steer)

        /// <summary>
        /// Turns to the enemy, but not in a frame it's walking somewhere: the game only walks a villager the way it faces
        /// (more than 10 degrees off, it stands still), so looking at an enemy round a corner stopped it dead. With its
        /// guard up it does face it, and anyway: in striking distance.
        /// </summary>
        private void Face(Character c, bool anyway = false)
        {
            if (!anyway && !m_blocking && Time.time >= m_faceUntil && m_walkFrame == Time.frameCount) return;
            if (Time.time < m_faceUntil) { V.m_ai.LookAt(m_faceAt); return; } // facing an arrow on its way
            V.m_ai.LookAt(c.GetCenterPoint());
        }

        private bool Facing(Character c, float maxAngle)
        {
            Vector3 dir = c.transform.position - V.transform.position;
            dir.y = 0f;
            return dir.sqrMagnitude < 0.01f || Vector3.Angle(V.transform.forward, dir) <= maxAngle;
        }

        private bool ClearShot(Character c)
        {
            Vector3 eye = V.m_humanoid.GetEyePoint();
            Vector3 aim = c.GetCenterPoint();
            return !Physics.Linecast(eye, aim, Mover.SolidMask) && !FriendInLine(eye, aim, c); // not through friends
        }

        // ---------- fighting from a ship's deck ----------

        /// <summary>Set by the aboard layer: held on a deck spot. No walking, steps, dodges or backing off; it turns, aims, shoots, blocks and swings.</summary>
        public bool Pinned;
        /// <summary>The ship's body while Pinned, for the roll.</summary>
        public Rigidbody Deck;
        private float m_rollSince = -1f;

        /// <summary>The deck turning fast about the ship's long axis (over 12 degrees a second).</summary>
        private bool Rolling()
        {
            if (Deck == null) return false;
            return Mathf.Abs(Vector3.Dot(Deck.angularVelocity, Deck.transform.forward)) * Mathf.Rad2Deg > 12f;
        }

        private bool PinnedTick()
        {
            if (Target == null || !Target || Target.IsDead()) return false;
            V.m_pose.SetFace(Target.transform.position - V.transform.position);
            Face(Target);
            float d = Vector3.Distance(V.transform.position, Target.transform.position);
            ItemDrop.ItemData weapon = V.m_humanoid.GetCurrentWeapon();
            if (V.PackReady && OutOfAmmo(weapon)) weapon = V.m_humanoid.GetCurrentWeapon();
            bool ranged = CombatRole.IsRanged(weapon) || (CombatRole.IsStaff(weapon) && Role == CombatRole.Role.Mage);
            float range = Mathf.Max(10f, VillagerConfig.ShipShootRange.Value);
            if (ranged)
            {
                V.SetStatus($"shooting at {Name(Target)} from the deck");
                if (BowOn && NeedsDraw(weapon)) { BowTick(weapon, d, d <= range); return false; }
                if (ReloadTick(weapon, Time.deltaTime)) return false;
                if (d <= range && ClearShot(Target)) TrySwing(weapon, 10f);
                return false;
            }
            float reach = V.Reach() + BodyRadius(Target);
            V.SetStatus(Role == CombatRole.Role.Tank ? $"holding the bow against {Name(Target)}" : $"fighting {Name(Target)} from the deck");
            if (d <= reach + 0.3f) TrySwing(weapon, 30f);
            return false;
        }

        private void TrySwing(ItemDrop.ItemData weapon, float angle)
        {
            bool melee = !CombatRole.IsRanged(weapon) && !CombatRole.IsStaff(weapon);
            bool tactics = Tactics && melee;
            if (Time.time - m_lastOwnSwingAt < 0.25f) return; // the swing just asked for hasn't shown up yet
            if (melee && TankHoldsForBlock()) return; // the tank's shield comes before its own swing
            if (melee && TankSavesStamina()) return; // and the stamina to hold it
            // mid-combo, the next swing goes at the chain point (ChainPatch); otherwise wait for the swing to end.
            bool chain = tactics && V.m_humanoid.InAttack() && WantsChain && CurrentAttackCanChain();
            if (V.m_humanoid.InAttack() && !chain) return;
            if (!chain && Time.time < m_nextSwing) return;
            if (!Facing(Target, angle)) { Held("not facing it"); return; }
            if (melee && !chain && WallInTheWay(weapon)) { Held("wall in the arc"); return; } // stepping to where the swing won't hit your walls

            float eitr = CombatRole.EitrCost(weapon) * LevelPerks.EitrUse(V) * Specialisations.EitrFactor(V, Target); // levels; Paths
            float stam = AttackStamina(weapon, melee) * LevelPerks.StaminaUse(V) // the weapon's own cost (WeaponStamina)
                         * Specialisations.SwingStamina(V); // Skirmisher after a roll
            if (VillagerConfig.Stamina.Value && V.m_food.Stamina < stam) { Held("stamina"); if (m_burstLeft > 0) EndCombo(); return; }
            if (eitr > 0f && V.m_food.Eitr < eitr) { EquipForFight(Dist(Target)); return; }

            bool second = false;
            if (tactics)
            {
                if (m_burstLeft <= 0)
                {
                    int size = ComboToStart(weapon);
                    if (size <= 0) { Held("waiting for an opening"); return; }
                    second = melee && (AfterParry ? HeavyAfterParry(weapon, stam) : UseSecondary(weapon, stam)); // a combo of one heavy blow; The counter
                    m_burstLeft = second ? 1 : size;
                }
                else if (!m_finishing && !Cornered() && VillagerConfig.Stamina.Value && V.m_food.Stamina - stam < Reserve * 0.5f)
                {
                    EndCombo(); // keep a block's worth
                    return;
                }
            }
            else if (m_burstLeft <= 0)
            {
                second = melee && (AfterParry ? HeavyAfterParry(weapon, stam) : UseSecondary(weapon, stam));
                m_burstLeft = second ? 1 : Random.Range(Companion ? 2 : 1, 4); // companions go for the longer combos
            }
            if (second) stam *= WeaponKind.SecondaryCostFactor(weapon);

            SetBlock(false);
            if (!melee && !NeedsDraw(weapon)) AimShot(weapon); // a bolt or a spell: ahead of it and up for the drop
            if (!V.m_humanoid.StartAttack(Target, second)) { Held("the game refused the swing"); if (chain) EndCombo(); return; }
            if (chain) FightLog.GuardStep(V, "chained a combo swing");
            m_lastOwnSwingAt = Time.time;
            if (second)
            {
                m_secondAt = Time.time;
            }
            if (VillagerConfig.Stamina.Value) V.m_food.UseStamina(stam);
            if (eitr > 0f) V.m_food.UseEitr(eitr);
            m_burstLeft--;
            // when the enemy is busy with someone else there's nothing to wait for between combos.
            bool free = !TargetOnMe();
            if (tactics)
            {
                if (m_burstLeft > 0) m_nextSwing = Time.time;
                else
                {
                    m_nextSwing = Time.time + Keen * (free ? Random.Range(0.15f, 0.4f) : Random.Range(0.5f, 1.1f));
                    m_afterComboAt = Time.time + Keen * (free ? 0.2f : 0.5f);
                }
            }
            else m_nextSwing = m_burstLeft > 0 ? Time.time + Keen * Random.Range(0.3f, 0.6f)
                                               : Time.time + Keen * (free ? Random.Range(0.3f, 0.7f) : Random.Range(0.8f, 1.6f));
        }

        private float m_afterComboAt = -1f;

        /// <summary>Whether the target is going for this villager (false when it's after someone else).</summary>
        private bool TargetOnMe()
        {
            if (Target == null) return false;
            try
            {
                BaseAI ai = Target.GetBaseAI();
                return ai == null || EnemyTargets.TargetOf(Target) == V.m_humanoid; // also when another game runs it
            }
            catch { return true; }
        }

        /// <summary>A combo cut short (stamina, the target gone).</summary>
        private void EndCombo()
        {
            if (m_burstLeft <= 0) return;
            m_burstLeft = 0;
            m_nextSwing = Time.time + Keen * Random.Range(0.5f, 1.1f);
            m_afterComboAt = Time.time + Keen * 0.3f;
        }

        // ---------- reactions: block and parry ----------

        /// <summary>
        /// Raises or lowers the guard. Starting a block resets the block timer, so a block raised just as the hit lands
        /// counts as a parry, the same as for a player.
        /// </summary>
        public void SetBlock(bool on)
        {
            if (m_blocking == on) return;
            m_blocking = on;
            if (on) GuardUpAt = Time.time;
            Humanoid h = V.m_humanoid;
            h.m_blocking = on; // fields set directly
            if (on) h.m_blockTimer = 0f;
            if (h.m_zanim != null) h.m_zanim.SetBool("blocking", on);
        }

        /// <summary>When the guard last went up (for the fight log's check of the game's parry timer).</summary>
        internal float GuardUpAt { get; private set; } = -10f;

        /// <summary>How it chose to meet the last swing at it (for the fight log's "why did that hit get through").</summary>
        internal string LastChoice { get; private set; } = "no swing seen";

        // ---------- dodging ----------

        /// <summary>Tanks stand their ground; anyone else can roll when on the ground with the stamina for it.</summary>
        private bool CanDodge()
        {
            if (VillagerConfig.DodgeChance.Value <= 0f || Role == CombatRole.Role.Tank || m_blocking) return false;
            if (!V.m_humanoid.IsOnGround() || V.m_pose.Active) return false;
            return !VillagerConfig.Stamina.Value || V.m_food.Stamina >= VillagerConfig.DodgeStamina.Value;
        }

        /// <summary>A roll to the side (whichever side is open), or back, with the player's own dodge animation.</summary>
        private void StartDodge(Character attacker)
        {
            Vector3 me = V.transform.position;
            Vector3 away = Flat(me - attacker.transform.position);
            Vector3 side = Vector3.Cross(Vector3.up, away);
            if (Random.value < 0.5f) side = -side;
            Vector3 dir = Vector3.zero;
            foreach (Vector3 d in new[] { side, -side, away })
            {
                Vector3 to = me + d * 3f;
                if (!Mover.Clear(me, to)) continue;
                if (!Physics.Raycast(to + Vector3.up * 1.5f, Vector3.down, 3.5f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue; // no drop-offs
                dir = d;
                break;
            }
            if (dir == Vector3.zero) { m_willBlock = Random.value < Specialisations.BlockChance(V, VillagerConfig.BlockChance.Value); return; } // nowhere to roll: block instead

            if (VillagerConfig.Stamina.Value && !V.m_food.UseStamina(VillagerConfig.DodgeStamina.Value)) return;
            SetBlock(false);
            V.StopMoving();
            m_dodgeDir = dir;
            m_dodgeUntil = Time.time + 0.6f;
            m_dodgeSafeFrom = Time.time + 0.05f;
            m_dodgeSafeUntil = Time.time + 0.45f;
            V.Face(dir); // and the look direction, or the game turns them back mid-roll
            if (V.m_humanoid.m_zanim != null) V.m_humanoid.m_zanim.SetTrigger("dodge");
            FightLog.Rolled(V);
            Specialisations.NoteDodge(V); // Skirmisher
        }

        // ---------- roles ----------

        /// <summary>How long a taunt keeps an enemy on the tank (the game would pick its nearest enemy again every 2 s).</summary>
        internal const float TauntHold = 5f;

        /// <summary>Tanks pull the attention of whatever they fight, every 4 s, and it holds 5 s (EnemyTargets).</summary>
        private void Taunt()
        {
            if (Time.time < m_tauntAt || Target == null) return;
            if (TauntEnemy(Target)) m_tauntAt = Time.time + 4f; // out of reach: tried again as soon as it's close
        }

        /// <summary>Turns this enemy on the tank, on whichever game runs it. False when it's too far.</summary>
        private bool TauntEnemy(Character enemy)
        {
            if (enemy == null || enemy.IsDead() || Dist(enemy) > 8f) return false;
            ZNetView nv = enemy.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid() || !(enemy.GetBaseAI() is MonsterAI mai)) return false;
            if (!nv.IsOwner())
            {
                // another game runs this enemy. Ask that game to turn it on this tank.
                if (ZRoutedRpc.instance == null) return false;
                ZDOID e = nv.GetZDO().m_uid;
                ZDOID me = V.Zdo.m_uid;
                ZRoutedRpc.instance.InvokeRoutedRPC(nv.GetZDO().GetOwner(), TauntRpc, e.UserID, (long)e.ID, me.UserID, (long)me.ID);
                return true;
            }
            EnemyTargets.Hold(mai, V.m_humanoid, TauntHold);
            return true;
        }

        public const string TauntRpc = "VLG_Taunt";

        /// <summary>On the game that runs the enemy, a tank on another game pulls its attention.</summary>
        internal static void RPC_Taunt(long sender, long enemyUser, long enemyId, long tankUser, long tankId)
        {
            if (ZNetScene.instance == null) return;
            GameObject eo = ZNetScene.instance.FindInstance(new ZDOID(enemyUser, (uint)enemyId));
            GameObject to = ZNetScene.instance.FindInstance(new ZDOID(tankUser, (uint)tankId));
            if (eo == null || to == null || to.GetComponent<Villager>() == null) return; // only ever a villager, never a player
            ZNetView nv = eo.GetComponent<ZNetView>();
            Character enemy = eo.GetComponent<Character>();
            Character tank = to.GetComponent<Character>();
            if (nv == null || !nv.IsValid() || !nv.IsOwner() || enemy == null || tank == null || enemy.IsDead() || enemy.IsTamed()) return;
            if (Vector3.Distance(enemy.transform.position, tank.transform.position) > 10f) return;
            if (enemy.GetBaseAI() is MonsterAI mai) EnemyTargets.Hold(mai, tank, TauntHold); // and it holds
        }

        /// <summary>A hurt friend nearby: you, or another of your villagers (also when another game runs you or them).</summary>
        private bool FindHealTarget()
        {
            m_healTarget = null;
            m_healKind = 0;
            if (CombatRole.HealingMeads(V.Pack.GetAllItems()).FirstOrDefault() == null)
            {
                if (Target != null) FightLog.GuardStep(V, "no healing mead in the pack (decisions)");
                return FindRestoreTarget(); // Apothecary
            }
            float threshold = Specialisations.HealBelow(V, VillagerConfig.HealerHelpsBelow.Value); // Medic 70%
            float reach = Specialisations.HealRange(V);                                              // 30 m, Medic 60 m
            Character best = null;
            float bestHp = threshold;
            Character owner = OwnerCharacter();
            if (owner != null && Dist(owner) < reach && !owner.IsDead() && !PlayerDown.IsDown(owner as Player) && !GivenLately(owner))
            {
                float hp = owner.GetHealth() / Mathf.Max(1f, owner.GetMaxHealth());
                if (hp < bestHp) { bestHp = hp; best = owner; }
            }
            foreach (Villager o in Villager.Instances)
            {
                if (o == null || o == V || !o.IsValid || o.OwnerId != V.OwnerId || o.IsDown || o.m_humanoid.IsDead()) continue;
                if (Dist(o.m_humanoid) > reach || GivenLately(o.m_humanoid)) continue;
                float hp = o.m_humanoid.GetHealth() / Mathf.Max(1f, o.m_humanoid.GetMaxHealth());
                if (hp < bestHp) { bestHp = hp; best = o.m_humanoid; }
            }
            // then friends: other players and the villagers they hired (counted 10 points healthier, so you and yours come first)
            foreach (Player p in Player.GetAllPlayers())
            {
                if (p == null || p == owner || !IsFriend(p) || PlayerDown.IsDown(p) || Dist(p) > reach || GivenLately(p)) continue;
                float hp = p.GetHealth() / Mathf.Max(1f, p.GetMaxHealth()) + 0.1f;
                if (hp < bestHp) { bestHp = hp; best = p; }
            }
            foreach (Villager o in Villager.Instances)
            {
                if (o == null || !o.IsValid || o.IsDown || o.m_humanoid.IsDead() || !IsFriend(o.m_humanoid)) continue;
                if (Dist(o.m_humanoid) > reach || GivenLately(o.m_humanoid)) continue;
                float hp = o.m_humanoid.GetHealth() / Mathf.Max(1f, o.m_humanoid.GetMaxHealth()) + 0.1f;
                if (hp < bestHp) { bestHp = hp; best = o.m_humanoid; }
            }
            m_healTarget = best;
            return best != null || FindRestoreTarget();
        }

        /// <summary>
        /// A hurt healer pours one of its meads into itself, on the same terms as for a friend (below the same share of
        /// health, once per HealerMeadSeconds). It takes no walking, so it does it while backing off too. Not with "Drink
        /// meads on their own" off.
        /// </summary>
        private void HealSelf()
        {
            Character me = V.m_humanoid;
            if (V.IsDown || !V.PackReady || Time.time < m_healAt || me.GetMaxHealth() <= 0f || Orders.IsOff(V, Orders.K_NoMeads) || GivenLately(me)) return;
            if (me.GetHealth() / me.GetMaxHealth() >= Specialisations.HealBelow(V, VillagerConfig.HealerHelpsBelow.Value)) return;
            ItemDrop.ItemData mead = PickMead(me);
            if (mead == null) return;
            m_healAt = Time.time + 2f;
            float hp = CombatRole.MeadHealing(mead) + Specialisations.MeadBonus(V); // Medic
            me.Heal(hp, true);
            Remember(me, VillagerConfig.HealerMeadSeconds.Value * Specialisations.MeadWait(V));
            FightLog.GuardStep(V, $"poured a healing mead into itself (+{hp:0})");
            if (!Specialisations.KeepsMead(V)) V.Pack.RemoveOneItem(mead); // Apothecary
            V.NoteMeadUsed();
        }

        /// <summary>Below a quarter of its health: the healer goes now, whatever it's fighting.</summary>
        private static bool Dying(Character c) => c != null && c.GetMaxHealth() > 0f && c.GetHealth() / c.GetMaxHealth() < 0.25f;

        private int m_healKind; // 0 health, 1 stamina, 2 eitr (an Apothecary's)
        private static readonly Dictionary<ZDOID, float> s_restoreUntil = new Dictionary<ZDOID, float>();

        /// <summary>
        /// Apothecary: a friend below 30 % stamina or eitr, with a mead for it. Only friends whose stamina this
        /// game knows: you, when this is your game, and villagers it runs.
        /// </summary>
        private bool FindRestoreTarget()
        {
            if (!Specialisations.Has(V, Specialisations.Path.Apothecary)) return false;
            List<ItemDrop.ItemData> items = V.Pack.GetAllItems();
            bool stamMead = CombatRole.RestoreMeads(items, false).Any(), eitrMead = CombatRole.RestoreMeads(items, true).Any();
            if (!stamMead && !eitrMead) return false;
            float reach = Specialisations.HealRange(V);
            Character best = null;
            int kind = 0;
            float bestShare = 0.3f;
            void Weigh(Character c, float stam, float stamMax, float eitr, float eitrMax)
            {
                if (c == null || c.IsDead() || Dist(c) > reach || RestoredLately(c)) return;
                if (stamMead && stamMax > 0f && stam / stamMax < bestShare) { bestShare = stam / stamMax; best = c; kind = 1; }
                if (eitrMead && eitrMax > 0f && eitr / eitrMax < bestShare) { bestShare = eitr / eitrMax; best = c; kind = 2; }
            }
            Player me = Player.m_localPlayer;
            if (me != null && me.GetPlayerID() == V.OwnerId && !PlayerDown.Me) Weigh(me, me.GetStamina(), me.GetMaxStamina(), me.GetEitr(), me.GetMaxEitr());
            foreach (Villager o in Villager.Instances)
            {
                if (o == null || o == V || !o.IsValid || !o.IsRunHere || o.OwnerId != V.OwnerId || o.IsDown || o.m_food == null) continue;
                Weigh(o.m_humanoid, VillagerConfig.Stamina.Value ? o.m_food.Stamina : 1f, VillagerConfig.Stamina.Value ? o.m_food.MaxStamina : 1f,
                      o.m_food.Eitr, o.m_food.MaxEitr);
            }
            m_healTarget = best;
            m_healKind = best != null ? kind : 0;
            return best != null;
        }

        private static bool RestoredLately(Character c)
        {
            ZDOID id = IdOf(c);
            return !id.IsNone() && s_restoreUntil.TryGetValue(id, out float until) && Time.time < until;
        }

        /// <summary>Apothecary: pours a stamina or eitr mead's worth into a friend.</summary>
        private void Restore(Character who)
        {
            bool eitr = m_healKind == 2;
            ItemDrop.ItemData mead = CombatRole.RestoreMeads(V.Pack.GetAllItems(), eitr).FirstOrDefault();
            if (mead == null) { m_healTarget = null; return; }
            EirStaffs.Raise(V, Dist(who));
            float amount = CombatRole.MeadRestore(mead, eitr);
            if (who is Player p) { if (eitr) p.AddEitr(amount); else p.AddStamina(amount); }
            else if (who.GetComponent<Villager>() is Villager o && o.IsRunHere && o.m_food != null) { if (eitr) o.m_food.AddEitr(amount); else o.m_food.AddStamina(amount); }
            ZDOID id = IdOf(who);
            if (!id.IsNone())
            {
                if (s_restoreUntil.Count > 200) s_restoreUntil.Clear();
                s_restoreUntil[id] = Time.time + Mathf.Max(5f, VillagerConfig.HealerMeadSeconds.Value * Specialisations.MeadWait(V));
            }
            if (!Specialisations.KeepsMead(V)) V.Pack.RemoveOneItem(mead);
            string what = Localization.instance.Localize(mead.m_shared.m_name);
            V.SetStatus($"gave {Name(who)} {what}");
            if (who == Player.m_localPlayer) Player.m_localPlayer.Message(MessageHud.MessageType.TopLeft, $"{V.VName} gave you {what} (+{amount:0} {(eitr ? "eitr" : "stamina")})");
            m_healTarget = null;
        }

        /// <summary>Near enough to pour a mead into them: right beside them, or further off (8 m, more with one of Eir's staffs) with nothing solid between.</summary>
        private bool CanPour(Character who)
        {
            float d = Dist(who);
            return d <= 3f || (d <= EirStaffs.Reach(V)
                && !Physics.Linecast(V.m_humanoid.GetEyePoint(), who.GetCenterPoint(), Mover.SolidMask, QueryTriggerInteraction.Ignore));
        }

        private void HealTick(float dt)
        {
            Character who = m_healTarget;
            if (who == null || !who || who.IsDead() || PlayerDown.IsDown(who as Player)) { m_healTarget = null; return; }
            if (!CanPour(who))
            {
                V.SetStatus($"going to help {FriendName(who)}");
                Steer(who.transform.position, 2.5f, dt);
                return;
            }
            V.StopMoving();
            Face(who);
            if (Time.time < m_healAt) return;
            m_healAt = Time.time + 2f;

            // the healer pours the mead's healing straight into them, without the mead's effect, so the
            // game's mead cooldown isn't touched and they can still drink their own. The healer has its own wait
            // for each friend instead (HealerMeadSeconds, 60 s).
            if (m_healKind != 0) { Restore(who); return; } // Apothecary
            ItemDrop.ItemData mead = PickMead(who);
            if (mead == null) { m_healTarget = null; return; }
            EirStaffs.Raise(V, Dist(who));
            float hp = CombatRole.MeadHealing(mead) + Specialisations.MeadBonus(V); // Medic
            if (who is Player) who.Heal(hp, true);   // the game passes it on to the game that runs them
            else if (who.GetComponent<Villager>() is Villager o && o.IsValid) o.m_nview.InvokeRPC(HealerJob.HealRpc, hp); // as the Steward heals
            else who.Heal(hp, true);
            FightLog.GuardStep(V, $"poured a healing mead into {FriendName(who)} (+{hp:0})");
            Remember(who, VillagerConfig.HealerMeadSeconds.Value * Specialisations.MeadWait(V)); // Medic 45 s
            if (!Specialisations.KeepsMead(V)) V.Pack.RemoveOneItem(mead);                         // Apothecary
            V.NoteMeadUsed();
            string what = Localization.instance.Localize(mead.m_shared.m_name);
            V.SetStatus($"gave {Name(who)} {what}");
            if (who is Player p)
            {
                string msg = $"{V.VName} gave you {what} (+{hp:0} health)";
                if (p == Player.m_localPlayer) p.Message(MessageHud.MessageType.TopLeft, msg);
                else Net.Tell(p.GetPlayerID(), msg);
            }
            m_healTarget = null;
        }

        /// <summary>
        /// The mead that fits what they've lost: the smallest that heals all of it, or else the biggest.
        /// </summary>
        private ItemDrop.ItemData PickMead(Character who)
        {
            float missing = who.GetMaxHealth() - who.GetHealth();
            ItemDrop.ItemData fits = null, biggest = null;
            float fitsHp = float.MaxValue, biggestHp = 0f;
            foreach (ItemDrop.ItemData mead in CombatRole.HealingMeads(V.Pack.GetAllItems()))
            {
                float hp = CombatRole.MeadHealing(mead);
                if (hp <= 0f) continue;
                if (hp >= missing && hp < fitsHp) { fits = mead; fitsHp = hp; }
                if (hp > biggestHp) { biggest = mead; biggestHp = hp; }
            }
            return fits ?? biggest;
        }

        private static ZDOID IdOf(Character c)
        {
            ZNetView nv = c != null ? c.GetComponent<ZNetView>() : null;
            return nv != null && nv.IsValid() ? nv.GetZDO().m_uid : ZDOID.None;
        }

        /// <summary>A mead given in the last HealerMeadSeconds (the healer's own wait for each friend).</summary>
        private static bool GivenLately(Character c)
        {
            ZDOID id = IdOf(c);
            return !id.IsNone() && s_meadUntil.TryGetValue(id, out float until) && Time.time < until;
        }

        private static void Remember(Character c, float seconds)
        {
            ZDOID id = IdOf(c);
            if (id.IsNone()) return;
            if (s_meadUntil.Count > 200)
                foreach (ZDOID old in s_meadUntil.Where(kv => kv.Value < Time.time).Select(kv => kv.Key).ToList()) s_meadUntil.Remove(old);
            s_meadUntil[id] = Time.time + Mathf.Max(5f, seconds);
        }

        /// <summary>Healers cast a support staff (shield, summons) now and then while friends fight.</summary>
        public void SupportTick()
        {
            if (Role != CombatRole.Role.Healer || Time.time < m_supportAt || V.m_humanoid.InAttack()) return;
            m_supportAt = Time.time + VillagerConfig.SupportStaffSeconds.Value * LevelPerks.SupportWait(V) * Specialisations.SupportWait(V); // level 10; Warder
            ItemDrop.ItemData staff = CombatRole.BestStaff(V.Pack.GetAllItems(), Skills.SkillType.BloodMagic);
            if (staff == null) return;
            if (Threats.CountNear(V.transform.position, 20f) == 0) return;
            float eitr = CombatRole.EitrCost(staff) * LevelPerks.EitrUse(V);
            if (V.m_food.Eitr < eitr) return;
            CombatRole.EquipStaff(V, Skills.SkillType.BloodMagic);
            if (V.m_humanoid.StartAttack(null, false))
            {
                V.m_food.UseEitr(eitr);
            }
            m_reequipAt = Time.time + 1.5f;
        }

        // ---------- Spellguard ----------

        private float m_shieldAt;
        private Character m_shieldFor;
        private float m_shieldGiveUp;

        /// <summary>
        /// Spellguard: every 20 s, a friend below half health within 25 m gets a protection staff cast beside them (the
        /// staff shields the caster and friends close by). True while it is going to them or casting.
        /// </summary>
        private bool ShieldTick(float dt)
        {
            if (m_shieldFor == null)
            {
                if (Time.time < m_shieldAt || !Specialisations.Has(V, Specialisations.Path.Spellguard) || V.m_humanoid.InAttack()) return false;
                m_shieldAt = Time.time + 2f; // look again soon if there's nothing to do
                ItemDrop.ItemData staff = Specialisations.ShieldStaff(V.Pack.GetAllItems());
                if (staff == null || V.m_food.Eitr < CombatRole.EitrCost(staff) * LevelPerks.EitrUse(V)) return false;
                Character pick = null;
                float worst = 0.5f;
                Character owner = OwnerCharacter();
                if (owner != null && !owner.IsDead() && Dist(owner) < 25f && owner.GetHealthPercentage() < worst) { worst = owner.GetHealthPercentage(); pick = owner; }
                foreach (Villager o in Villager.Instances)
                {
                    if (o == null || o == V || !o.IsValid || o.OwnerId != V.OwnerId || o.IsDown || Dist(o.m_humanoid) > 25f) continue;
                    float hp = o.m_humanoid.GetHealthPercentage();
                    if (hp < worst) { worst = hp; pick = o.m_humanoid; }
                }
                if (pick == null) return false;
                m_shieldFor = pick;
                m_shieldGiveUp = Time.time + 6f;
            }
            Character who = m_shieldFor;
            if (who == null || !who || who.IsDead() || Time.time > m_shieldGiveUp) { m_shieldFor = null; return false; }
            if (Dist(who) > 4f)
            {
                V.SetStatus($"going to shield {Name(who)}");
                Steer(who.transform.position, 3f, dt);
                return true;
            }
            V.StopMoving();
            Face(who);
            ItemDrop.ItemData shield = Specialisations.ShieldStaff(V.Pack.GetAllItems());
            float eitr = shield != null ? CombatRole.EitrCost(shield) * LevelPerks.EitrUse(V) : 0f;
            m_shieldFor = null;
            if (shield == null || V.m_food.Eitr < eitr) return false;
            if (!V.m_humanoid.IsItemEquiped(shield)) V.m_humanoid.EquipItem(shield, false);
            if (V.m_humanoid.StartAttack(null, false))
            {
                V.m_food.UseEitr(eitr);
                m_shieldAt = Time.time + 20f;
                V.SetStatus($"shielded {Name(who)}");
            }
            m_reequipAt = Time.time + 1.5f;
            return true;
        }

        // ---------- workers and guards when the alarm sounds ----------

        private void FleeTick(float dt)
        {
            bool away = Expedition.IsAway(V); // out at a camp: to its fire, there's no roof
            Vector3? shelter = away ? null : Routine.Shelter(V);
            Vector3 goal = shelter ?? Expedition.Base(V);
            if (Vector3.Distance(V.transform.position, goal) > 2.5f)
            {
                V.SetStatus($"{(away ? "running back to the camp" : "running for shelter")} ({Why})");
                Steer(goal, 2f, dt);
                return;
            }
            V.StopMoving();
            V.SetStatus($"{(away ? "keeping close to the camp" : "hiding indoors")} ({Why})");
        }

        private void AlarmTick(float dt)
        {
            if (Vector3.Distance(V.transform.position, m_alarmGoal) > 3f)
            {
                V.SetStatus($"{Why}: heading there");
                Steer(m_alarmGoal, 2.5f, dt);
                return;
            }
            V.StopMoving();
            V.SetStatus($"{Why}: on watch");
        }

        /// <summary>A worker in danger runs to the nearest guard and stays by them.</summary>
        private void CallGuardsTick(float dt)
        {
            if (m_guardTo == null || !m_guardTo || !m_guardTo.IsValid || m_guardTo.IsDown) { FleeTick(dt); return; }
            Vector3 g = m_guardTo.transform.position;
            if (Vector3.Distance(V.transform.position, g) > 3f)
            {
                V.SetStatus($"running to {m_guardTo.VName} ({Why})");
                Steer(g, 2f, dt);
                return;
            }
            V.StopMoving();
            V.SetStatus($"staying by {m_guardTo.VName} ({Why})");
        }

        /// <summary>When another layer takes over.</summary>
        public void Leave()
        {
            BowCancel();
            StopReload(); // a crossbow half loaded stays unloaded
            SetBlock(false);
            m_stepping = false;
            m_burstLeft = 0;
            m_hasGoal = false;
            m_throwAt = null;
            V.StopMoving();
        }

        /// <summary>Forget the fight (change of runner, knocked out).</summary>
        public void Reset()
        {
            BowCancel();
            StopReload();
            m_bowResting = false;
            SetBlock(false);
            m_stepping = false;
            m_burstLeft = 0;
            m_throwAt = null;
            m_recovering = false;
            m_hitFlag = false;
            m_news = false;
            m_retreat.Why = RetreatWhy.None; // a retreat starts only in a fight, and is timed
            Target = null;
            Reason = PickReason.None;
            Now = Stance.None;
            ShareTarget(); // no fight now, for the other games too
            m_hasGoal = false;
            m_healTarget = null;
            m_shieldFor = null;
        }

    }
}
