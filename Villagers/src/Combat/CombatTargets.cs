using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The game side of picking whom to fight: reads the world into a TargetSituation (CombatDriver.Gather), lets
    /// TargetRules decide, and carries out what they decided (ApplyPick). The rules themselves are in Rules/TargetRules.cs.
    /// </summary>
    internal partial class CombatDriver : ITargetProbe
    {
        /// <summary>Why it fights its target (None without one). Check this, not Why, which is the words.</summary>
        public PickReason Reason { get; private set; }

        private readonly TargetSituation m_sit = new TargetSituation();
        // the creatures behind m_sit.Enemies, index for index, and whom each is after
        private readonly List<Character> m_cands = new List<Character>();
        private readonly List<Character> m_candVictims = new List<Character>();
        private string m_whose = ""; // "pulling it off <whose>"

        /// <summary>
        /// Everything the target rules need, read from the game: who this villager is and what it's doing, how far it
        /// looks, and the facts on each enemy it can see or get at (plus the one your order names).
        /// </summary>
        private void Gather(Character owner, out bool guard)
        {
            TargetSituation s = m_sit;
            s.Clear();
            m_cands.Clear();
            m_candVictims.Clear();

            Vector3 me = V.transform.position;
            Villager.Mode mode = V.CurrentMode;
            guard = V.Guarding; // on watch, or woken by the alarm
            bool worker = mode == Villager.Mode.Work && !guard;
            bool follow = mode == Villager.Mode.Follow;

            float range = guard ? VillagerConfig.GuardEngageRange.Value : VillagerConfig.FollowerEngageRange.Value;
            // the follower's stance (following or waiting only).
            Stances.Stance stance = Stances.Active(V);
            if (stance == Stances.Stance.Aggressive) range = Mathf.Max(range, VillagerConfig.AggressiveEngageRange.Value);
            bool holdBack = stance == Stances.Stance.Defensive;   // block and don't chase, except what you attack
            bool passive = stance == Stances.Stance.Passive;
            // "Start fights themselves" off: nothing that isn't after anyone yet, until you strike (your target counts)
            bool waitForYou = !worker && Stances.Applies(V) && Orders.IsOff(V, Orders.K_WaitForYou);
            if (follow && !holdBack) range *= 1.5f; // companions go further for a fight (30 m normally)
            range *= Traits.SightFactor(V); // sharp-eyed, short-sighted
            range = range * Specialisations.SightFactor(V) + Specialisations.EngageBonus(V); // Sharpshooter, Vanguard
            if (holdBack) range = Mathf.Min(range, VillagerConfig.CorneredRange.Value);
            if (Pinned) range = Mathf.Max(range, VillagerConfig.ShipShootRange.Value); // shooting from a ship
            // what you're fighting (you hit it, you're swinging at it, or it's after you) is gone after further:
            // as far as "Attack my target" (WheelAttackRange, 40 m), not just their own engage range
            float yourRange = !worker && !passive ? Mathf.Max(range, VillagerConfig.WheelAttackRange.Value) : range;

            List<Threats.Entry> near = m_near; // one list kept per villager, not a new one each decision
            near.Clear();
            near.AddRange(Threats.Near(me, Mathf.Max(Mathf.Max(range, 15f), yourRange)));
            bool away = Expedition.IsAway(V);
            if (away) near.RemoveAll(e => e.C == null || Expedition.PastCamp(V, e.C.transform.position)); // no chasing off from a work camp
            if (V.IsResident) near.RemoveAll(e => e.C == null || V.PastVillage(e.C.transform.position)); // nor from their own village
            m_unseenBusy = false;
            FilterReachable(near, owner); // only what they (or you) can see, or get at
            FilterIndoors(near, owner, mode); // indoors, only what's already after someone
            bool breakOff = !guard && Orders.BreakingOff(V); // you said break off
            // just helped up: it keeps back with you until it's over half its health or 15 s have passed
            bool recovering = !guard && !breakOff && Recovering(owner);
            breakOff |= recovering;

            s.Worker = worker;
            s.FollowingYou = follow;
            s.OwnerHere = owner != null;
            s.Passive = passive;
            s.HoldBack = holdBack;
            s.WaitForYou = waitForYou;
            s.BreakOff = breakOff;
            s.Recovering = recovering;
            s.Tactics = Tactics;
            s.FocusFire = VillagerConfig.FocusFire.Value;
            s.Tank = Role == CombatRole.Role.Tank;
            s.JumpsOnStagger = Role != CombatRole.Role.Archer && Role != CombatRole.Role.Mage && Role != CombatRole.Role.Healer;
            s.ChecksBowLine = Role == CombatRole.Role.Archer && BowOn;
            s.Protective = Traits.Has(V, Traits.T.Protective);
            s.Duelist = Specialisations.Has(V, Specialisations.Path.Duelist);
            s.Stormcaller = Specialisations.Has(V, Specialisations.Path.Stormcaller);
            s.Bold = Bold;

            s.Range = range;
            s.YourRange = yourRange;
            s.OrderRange = Mathf.Max(range, VillagerConfig.WheelAttackRange.Value);
            // out at a work camp there's no home to run to: a worker takes on whatever comes after them
            s.CorneredRange = worker && away ? Mathf.Max(15f, VillagerConfig.CorneredRange.Value) : VillagerConfig.CorneredRange.Value;
            // a companion's leash, a bit further than the option says (and further again when Aggressive)
            s.Leash = follow && owner != null && VillagerConfig.FollowerLeash.Value > 0f
                ? VillagerConfig.FollowerLeash.Value * (stance == Stances.Stance.Aggressive ? 1.25f : 1f) * 1.25f
                : 0f;

            // you're running off (a companion only)
            bool leaving = follow && owner != null && Leaving(owner, me);
            if (!leaving) m_leavingSince = -1f;
            else if (m_leavingSince < 0f) m_leavingSince = Time.time;
            s.LeavingFor = leaving ? Time.time - m_leavingSince : -1f;
            s.MyHp = V.m_humanoid.GetHealthPercentage();
            s.MyOwnerDist = owner != null ? Vector3.Distance(me, owner.transform.position) : float.MaxValue;

            // the facts each rule may read; the costlier ones only for whoever reads them
            bool friendFacts = !worker && !passive && !breakOff;
            Character swing = friendFacts && owner is Player op ? OwnerSwingTarget(near, op) : null;
            for (int i = 0; i < near.Count; i++)
                AddEnemy(near[i].C, near[i].Target, true, owner, swing, friendFacts, near);

            Character ordered = worker ? null : Orders.AttackTarget(V);
            if (ordered != null)
            {
                int oi = m_cands.IndexOf(ordered);
                if (oi < 0) { AddEnemy(ordered, null, false, owner, swing, false, near); oi = m_cands.Count - 1; }
                s.Ordered = oi;
            }
            if (Target != null && Target)
            {
                s.Current = m_cands.IndexOf(Target);
                s.CurrentReason = Reason;
            }
        }

        private void AddEnemy(Character c, Character victim, bool inNear, Character owner, Character swing, bool friendFacts, List<Threats.Entry> near)
        {
            float d = Dist(c);
            EnemyFacts f = new EnemyFacts { InNear = inNear, Dist = d, Weighted = d };
            f.Dead = c.IsDead();
            f.Harmless = Harmless(c);
            f.Staggering = c.IsStaggering();
            // the party planner: crowding, who's been hurting whom, an archer's own picks
            if (inNear && m_sit.Tactics) f.Weighted = d * PickWeight(c, out float add) + add;
            f.OwnerDist = owner != null ? Vector3.Distance(c.transform.position, owner.transform.position) : float.MaxValue;
            f.Hp = c.GetHealthPercentage();
            f.After = VictimOf(victim, owner);
            f.VictimHp = victim != null && victim.GetMaxHealth() > 0f ? victim.GetHealth() / victim.GetMaxHealth() : -1f;
            f.VictimDead = victim != null && victim.IsDead();
            bool hitMe = m_lastAttacker != null && c == m_lastAttacker;
            f.HitMeLately = hitMe && Time.time - m_lastHitAt < 8f;
            f.HitMeJustNow = hitMe && !f.Dead && Time.time - m_lastHitAt <= 3f && d <= 3f;
            if (friendFacts)
            {
                f.HurtMyFriend = Traits.HurtMyFriend(V, c);
                if (m_sit.Protective) f.HurtAFriend = Traits.HurtAFriend(V, c);
            }
            if (m_sit.FocusFire && !m_sit.Worker && !m_sit.Passive) f.YourFocus = FocusFire.IsFocusOf(c, V.OwnerId, out f.FocusAge, out f.Spotted);
            f.YouSwingAtIt = swing != null && c == swing;
            Latched(c, owner, out f.LatchedOnMe, out f.LatchedOnUs);
            if (inNear && !f.Dead && d <= RetreatRules.ThreatReach) f.KnownHit = SwingTimes.BiggestHit(c);
            if (m_sit.Stormcaller && inNear && !f.Dead && !f.Harmless) f.Crowd = CrowdAround(c, near);
            m_sit.Enemies.Add(f);
            m_cands.Add(c);
            m_candVictims.Add(victim);
        }

        private Victim VictimOf(Character v, Character owner)
        {
            if (v == null) return Victim.None;
            if (v == V.m_humanoid) return Victim.Me;
            if (owner != null && v == owner) return Victim.You;
            if (IsAlly(v)) return Victim.YourVillager;
            if (IsFriend(v)) return Victim.Friend;
            return Victim.Other;
        }

        /// <summary>Latched onto this villager, or onto you, a player, one of your villagers or a friend (a tick).</summary>
        private void Latched(Character c, Character owner, out bool onMe, out bool onUs)
        {
            onMe = onUs = false;
            if (!(c is Humanoid h) || h.IsDead()) return;
            Transform on;
            try { on = h.IsAttached() ? h.m_currentAttack?.m_attachTarget : null; } catch { on = null; }
            if (on == null) return;
            Character victim = on.GetComponent<Character>();
            if (victim == null) return;
            if (victim == V.m_humanoid) onMe = true;
            else onUs = (owner != null && victim == owner) || victim is Player || IsAlly(victim) || IsFriend(victim);
        }

        /// <summary>Fighters (not a herd of deer) within 6 m of this one, itself included: a Stormcaller's crowd.</summary>
        private static int CrowdAround(Character c, List<Threats.Entry> near)
        {
            int n = 0;
            Vector3 at = c.transform.position;
            for (int j = 0; j < near.Count; j++)
            {
                Character o = near[j].C;
                if (o != null && !o.IsDead() && !Harmless(o) && (o.transform.position - at).sqrMagnitude <= 36f) n++;
            }
            return n;
        }

        /// <summary>Carries out the rules' pick: side effects, the fight log, and the new target and reason.</summary>
        private void ApplyPick(TargetPick p, Character owner)
        {
            Character pick = p.Index >= 0 ? m_cands[p.Index] : null;
            if (p.FreshPeel) m_tauntAt = 0f; // a new enemy to pull off: taunt it at once
            if (p.JumpedOnStagger) FightLog.GuardStep(V, "jumped on a staggered enemy");
            // latched onto this villager: the shield comes down (blocking doesn't shake it off)
            if (p.Reason == PickReason.LatchedOnMe) SetBlock(false);
            m_forYou = p.ForYou;
            m_finishingOff = p.FinishingOff;
            m_orderedFight = p.OrderedFight;

            string whose = p.Kept ? m_whose : "";
            if (!p.Kept && p.Reason == PickReason.PullingOff)
            {
                Character v = m_candVictims[p.Index];
                whose = v == null ? "" : v == owner ? V.OwnerName : v.GetHoverName();
            }

            if (pick == null && FightLog.Active)
            {
                string dropped = p.Dropped;
                if (dropped == null && m_unseenBusy) dropped = "can't see one that's after someone";
                if (dropped != null) NoTarget(dropped);
            }
            if (pick != Target) { m_burstLeft = 0; m_hasGoal = false; if (pick != m_shootFrom) m_shootFrom = null; }
            Target = pick;
            Reason = pick != null ? p.Reason : PickReason.None;
            m_whose = pick != null ? whose : "";
            Why = pick != null ? PickReasons.Text(Reason, V.OwnerName, m_whose) : "";
        }

        /// <summary>The rules ask: an archer that can't see its pick, one it can (ArcherLine casts the rays).</summary>
        int ITargetProbe.BowLine(int pick, ref PickReason reason)
        {
            Character c = ArcherLine(m_cands[pick], m_near, ref reason);
            int i = c != null ? m_cands.IndexOf(c) : -1;
            return i >= 0 ? i : pick;
        }
    }
}
