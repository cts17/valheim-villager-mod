using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Melee like a player. Ideas from Offline Companions Reborn by Maddhattr (MIT), written fresh for this mod.
    ///
    /// - Combos: a non-player's next swing used to wait for the whole swing to end, and the game only carries a combo on
    ///   when the next swing starts at the swing's chain point, so villagers only ever did swing one. ChainPatch lets a
    ///   villager mid-combo start the next swing at that point, the way a player holding attack does.
    /// - Openings: a combo starts when nothing is swinging at them, the target is staggered, or the swing at them has
    ///   already landed (blocked or hit). Once started it's carried through.
    /// - Reactions: one roll per enemy swing, after a varied reaction time: roll away, step back or aside out of its reach,
    ///   or block. A block is timed as a parry some of the time, more often at higher levels. A torch isn't blocked with.
    /// - Spacing: one on one with an enemy this game runs, they wait just outside its reach and go in when it can't swing
    ///   again before they get there, then step back out after the combo.
    /// - Stamina: a share is kept for blocking; below it they step back to get their breath, but they still punish a
    ///   stagger and spend the rest to finish off an enemy that's nearly dead.
    /// </summary>
    internal partial class CombatDriver
    {
        private static readonly FieldInfo s_curAttack = AccessTools.Field(typeof(Humanoid), "m_currentAttack");
        private static readonly FieldInfo s_lastAttackTime = AccessTools.Field(typeof(ItemDrop.ItemData), "m_lastAttackTime");

        private static bool Tactics => VillagerConfig.MeleeTactics.Value;

        private float m_lastOwnSwingAt = -10f;
        private const float ComboGap = 1f; // longer than this since its last swing: no longer in the middle of a combo
        private float m_swingSeenAt = -10f;
        private float m_swingLandedAt = -100f;
        private bool m_parryRoll;
        private bool m_willStep;
        private bool m_blockCharged;

        // stepping out of reach, facing the enemy
        private bool m_stepping;
        private float m_stepUntil;
        private Vector3 m_stepDir;
        private bool m_stepRun;
        private Character m_stepFrom;
        private float m_stepKeep;   // stepping to this distance (a long weapon's own reach); 0 = out of its reach

        // spacing: going in for a combo
        private bool m_dipping;
        private float m_dipUntil;
        private float m_holdSince = -1f; // waiting outside its reach since (no opening yet)

        // stamina and finishing
        private bool m_recovering;
        private bool m_finishing;
        private float m_punishedAt = -10f;
        private Character m_dmgTarget;
        private float m_dmgLastHp;
        private float m_perHit;

        /// <summary>For ChainPatch: a combo is under way and the next swing should follow at the chain point.</summary>
        internal bool WantsChain => Tactics && m_burstLeft > 0 && Target != null && Now != Stance.Retreat;

        internal bool CurrentAttackCanChain()
        {
            try { return (s_curAttack?.GetValue(V.m_humanoid) as Attack)?.CanStartChainAttack() ?? false; }
            catch { return false; }
        }

        private float StamMax => Mathf.Max(1f, V.m_food.MaxStamina);
        private float StamNow => VillagerConfig.Stamina.Value ? V.m_food.Stamina : 999f;
        private float Reserve => VillagerConfig.Stamina.Value ? Mathf.Clamp01(VillagerConfig.StaminaReserve.Value) * StamMax : 0f;

        private float SkillFactor => Leveling.On ? Leveling.Factor(V) : 0.5f;

        private float ParryChanceNow()
        {
            float lo = Mathf.Clamp01(VillagerConfig.ParryChance.Value);
            float hi = Mathf.Max(lo, Mathf.Clamp01(VillagerConfig.ParryChanceMax.Value));
            return Mathf.Clamp01(Mathf.Lerp(lo, hi, SkillFactor) + Specialisations.ParryBonus(V)); // Duelist
        }

        // ---------- reach ----------

        /// <summary>How far a creature's swing really reaches: its AI range, but no more than the attack's own range + 0.5 m.</summary>
        internal static float SwingReach(Character c)
        {
            ItemDrop.ItemData w = (c as Humanoid)?.GetCurrentWeapon();
            if (w == null || w.m_shared == null) return 2f;
            float r = w.m_shared.m_aiAttackRange > 0f ? w.m_shared.m_aiAttackRange : 2f;
            float a = w.m_shared.m_attack != null ? w.m_shared.m_attack.m_attackRange : 0f;
            if (a > 0f) r = Mathf.Min(r, a + 0.5f);
            return Mathf.Clamp(r, 1f, 6f);
        }

        /// <summary>Centre to centre, how close is within this creature's swing.</summary>
        private float Danger(Character c) => SwingReach(c) + c.GetRadius() + V.m_humanoid.GetRadius();

        /// <summary>Seconds until this creature can start another swing (0 = now). Only known on the game that runs it.</summary>
        private static float EnemyReadyIn(Character c)
        {
            float t = 0f;
            try
            {
                ItemDrop.ItemData w = (c as Humanoid)?.GetCurrentWeapon();
                if (w != null && w.m_shared != null && s_lastAttackTime != null)
                    t = (float)s_lastAttackTime.GetValue(w) + w.m_shared.m_aiAttackInterval - Time.time;
                if (c.GetBaseAI() is MonsterAI m) t = Mathf.Max(t, m.m_minAttackInterval - c.GetTimeSinceLastAttack());
            }
            catch { }
            return Mathf.Max(0f, t);
        }

        private static bool RunHere(Character c)
        {
            ZNetView nv = c != null ? c.GetComponent<ZNetView>() : null;
            return nv != null && nv.IsValid() && nv.IsOwner();
        }

        // ---------- who is swinging at me ----------

        private readonly List<Character> m_onMe = new List<Character>();

        /// <summary>Enemies close enough to hit this villager that are after it (its target counts too).</summary>
        private List<Character> AttackersNear()
        {
            m_onMe.Clear();
            Vector3 me = V.transform.position;
            foreach (Threats.Entry e in Threats.Near(me, 14f))
            {
                if (e.C == null || e.C.IsDead()) continue;
                if (e.C != Target && e.Target != V.m_humanoid) continue;
                if (Vector3.Distance(me, e.C.transform.position) > Danger(e.C) + 1.5f) continue;
                m_onMe.Add(e.C);
            }
            return m_onMe;
        }

        /// <summary>An enemy mid-swing whose swing can reach this villager: it's after it, or facing it from within reach.</summary>
        private Character SwingAtMe()
        {
            Character best = null;
            float bestD = float.MaxValue;
            Vector3 me = V.transform.position;
            foreach (Threats.Entry e in Threats.Near(me, 14f))
            {
                Character c = e.C;
                if (c == null || c.IsDead() || !c.InAttack()) continue;
                float d = Vector3.Distance(me, c.transform.position);
                if (d > Danger(c) + 1f) continue;
                if (e.Target != V.m_humanoid)
                {
                    Vector3 to = me - c.transform.position; to.y = 0f;
                    if (to.sqrMagnitude > 0.01f && Vector3.Angle(c.transform.forward, to) > 50f) continue;
                }
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        /// <summary>
        /// Protector: an enemy mid-swing within r of this villager that is after a friend (you, or one of your
        /// villagers), so it raises its shield beside them.
        /// </summary>
        private Character SwingAtFriend(float r)
        {
            Character owner = OwnerCharacter();
            Vector3 me = V.transform.position;
            foreach (Threats.Entry e in Threats.Near(me, r))
            {
                Character c = e.C;
                if (c == null || c.IsDead() || !c.InAttack() || e.Target == null || e.Target == V.m_humanoid) continue;
                if (e.Target != owner && !IsAlly(e.Target)) continue;
                if (Vector3.Distance(me, e.Target.transform.position) > r) continue;
                return c;
            }
            return null;
        }

        // ---------- reacting to a swing ----------


        private float m_heldForSwing = -1f;

        /// <summary>What one block costs this villager (the game's block stamina drain).</summary>
        private float BlockCost => Mathf.Max(5f, V.m_humanoid.m_blockStaminaDrain);

        /// <summary>
        /// A tank facing a heavy hitter doesn't swing if the swing would leave it short of two blocks' stamina; a
        /// broken guard against a troll is how tanks got knocked out.
        /// </summary>
        private bool TankSavesStamina()
        {
            if (!VillagerConfig.Stamina.Value || Role != CombatRole.Role.Tank || !Heavy(Target)) return false;
            if (StamNow - SwingCost() >= BlockCost * 2f) return false;
            EndCombo();
            return true;
        }

        // ---------- arrows, spit and spells on their way ----------
        private Projectile m_projSeen;
        private float m_projReactAt;
        private bool m_projBlock, m_projRoll;
        private float m_faceUntil;
        private Vector3 m_faceAt;

        /// <summary>
        /// An enemy projectile heading at this villager (ProjectileWatch): once it has reacted (the same reaction time as a
        /// swing, and the same 60-95 % chance to notice it), a shield goes up facing it, or it rolls aside (no shield, or it
        /// can't be blocked). An archer mid-draw doesn't raise a guard. True while it's raising a guard for one.
        /// </summary>
        private bool WatchProjectiles()
        {
            if (!Tactics) return false;
            Projectile p = ProjectileWatch.Incoming(V.m_humanoid, 0.8f, out float eta);
            if (p == null) return false;
            Character shooter = ProjectileWatch.ShooterOf(p, out bool blockable, out bool dodgeable);
            if (p != m_projSeen)
            {
                m_projSeen = p;
                bool noticed = Random.value < ReadChance;
                float react = Mathf.Max(0.05f, VillagerConfig.BlockReaction.Value) * Random.Range(0.75f, 1.5f) * (Companion ? 0.7f : 1f);
                m_projReactAt = Time.time + react;
                ItemDrop.ItemData blocker = V.m_humanoid.GetCurrentBlocker();
                bool shield = blocker != null && blocker.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield;
                m_projBlock = noticed && blockable && shield && !m_drawing;
                m_projRoll = noticed && !m_projBlock && dodgeable && shooter != null && CanDodge() && eta > react + 0.1f;
            }
            if (Time.time < m_projReactAt || V.m_humanoid.InAttack()) return false;
            if (m_projRoll && Time.time >= m_dodgeUntil && shooter != null)
            {
                m_projRoll = false;
                StartDodge(shooter);
                return false;
            }
            if (!m_projBlock) return false;
            m_faceAt = p.transform.position;
            m_faceUntil = Time.time + 0.4f;
            V.m_ai.LookAt(m_faceAt);
            SetBlock(true);
            m_blockUntil = Time.time + 0.4f;
            return true;
        }

        // ---------- parries timed from learned swings ----------
        private string m_watchKey;
        private Attack m_watchAttack;
        private bool m_timedRaised; // the guard was brought up (or afresh) for this swing: once per swing

        /// <summary>The melee attack a creature is making now (not a projectile), or null.</summary>
        private static Attack MeleeAttackOf(Character c)
        {
            if (!(c is Humanoid h)) return null;
            Attack a;
            try { a = h.m_currentAttack; } catch { return null; }
            if (a == null || a.m_attackType == Attack.AttackType.Projectile || a.m_attackType == Attack.AttackType.TriggerProjectile) return null;
            if (a.m_attackProjectile != null) return null; // a spray or spit fired from a swing isn't a swing to time
            return a;
        }

        /// <summary>
        /// A swing it chose to block, from a creature whose timing it has learned (SwingTimes), with a shield or weapon that
        /// can parry: it always tries to parry, raising the guard about 0.12 s before the swing should land. Its skill sets
        /// how far off that can be (up to 0.18 s unskilled, 0.04 s at top skill): too early is a plain block, too late a hit.
        /// </summary>
        private void TimedParry()
        {
            if (!Tactics || !m_willBlock || m_watchKey == null) return;
            ItemDrop.ItemData blocker = V.m_humanoid.GetCurrentBlocker();
            if (blocker == null || blocker.m_shared.m_timedBlockBonus <= 1f) return; // a tower shield doesn't parry
            if (!SwingTimes.Known(m_watchKey, out float secs)) return;
            FightLog.GuardStep(V, "timing a parry from what it learned");
            float j = Mathf.Lerp(0.18f, 0.04f, SkillFactor);
            m_parryRoll = true;
            m_timedRaised = false;
            // timed from the swing's own start when this game saw it (SwingWatch learns from there), else from when it was seen
            float from = SwingWatch.StartedAt(m_watchAttack, out float started) ? started : m_swingSeenAt;
            m_reactAt = Mathf.Max(Time.time, from + secs - 0.12f + Random.Range(-j, j * 0.4f));
        }

        // ---------- reading the swing ----------

        /// <summary>How often a villager reads a swing for what it is (the rest go by the dice): 60 % unskilled, 95 % at top skill.</summary>
        private float ReadChance => Mathf.Lerp(0.6f, 0.95f, SkillFactor);

        /// <summary>
        /// The enemy's actual attack picks the answer, instead of one dice roll for every swing.
        /// - It can't be blocked, or it's an area slam: roll out of it (or step out of reach when it can't roll).
        /// - It hits harder than its guard can take and it has no shield: roll, if it can.
        /// - Otherwise: block (the parry chance stays as rolled: a good villager times it).
        /// Arrows, spit and spells are left to the dice. A villager misses the read 5-40 % of the time, by skill.
        /// </summary>
        private void ReadSwing(Character attacker)
        {
            if (!Tactics || !(attacker is Humanoid hum)) return;
            Attack a;
            try { a = hum.m_currentAttack; } catch { a = null; }
            ItemDrop.ItemData w = a?.m_weapon;
            if (a == null || w?.m_shared == null) return;
            if (a.m_attackType == Attack.AttackType.Projectile || a.m_attackType == Attack.AttackType.TriggerProjectile) return;
            if (Random.value > ReadChance) {  return; }

            bool blockable = w.m_shared.m_blockable, dodgeable = w.m_shared.m_dodgeable;
            bool area = a.m_attackType == Attack.AttackType.Area;
            float dmg = w.m_shared.m_damages.GetTotalDamage() * Mathf.Max(0.1f, a.m_damageMultiplier) * (1f + 0.5f * Mathf.Max(0, attacker.GetLevel() - 1));
            ItemDrop.ItemData blocker = V.m_humanoid.GetCurrentBlocker();
            float guard = 0f;
            try { guard = blocker != null ? blocker.GetBlockPower(V.m_humanoid.GetSkillFactor(Skills.SkillType.Blocking)) : 0f; } catch { }
            bool shield = blocker != null && blocker.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield;
            bool canRoll = dodgeable && CanDodge();
            string what;
            if (!blockable || area)
            {
                m_willBlock = false;
                if (canRoll) { m_willDodge = true; m_willStep = false; what = area ? "an area slam: roll" : "can't be blocked: roll"; }
                else { m_willDodge = false; m_willStep = true; what = area ? "an area slam: step out" : "can't be blocked: step out"; }
            }
            else if (!shield && canRoll && dmg > guard * 1.5f)
            {
                m_willDodge = true; m_willStep = false; m_willBlock = false;
                what = "too heavy for its guard: roll";
            }
            else
            {
                m_willDodge = false; m_willStep = false; m_willBlock = true;
                what = dmg > guard ? "a heavy hit: block" : "block";
            }
        }

        // ---------- walls in the swing ----------
        // An idea seen in Offline Companions Reborn (MIT), written fresh: before a swing, look for building pieces inside
        // the weapon's arc and reach; if there are any, step round the enemy to a spot whose arc is clear, so the swing
        // lands on the enemy and not on your walls. Nowhere clear (a narrow corridor): it swings anyway.

        private static int s_pieceMask;
        private Vector3 m_wallSpot;
        private float m_wallUntil, m_wallCheckAt; // m_wallUntil: 0 = no step under way
        private Character m_wallFor;

        /// <summary>
        /// Goes on with a step round a wall once it's begun. Before the enemy is faced again: the way there leads past it, and
        /// turned back each tick they neither got there nor swung. True while on the way.
        /// </summary>
        private bool WallStep()
        {
            if (m_wallUntil <= 0f) return false;
            bool there = Vector3.Distance(V.transform.position, m_wallSpot) <= 0.6f;
            if (!there && Target == m_wallFor && Time.time < m_wallUntil) { Steer(m_wallSpot, 0.4f, Time.deltaTime); return true; }
            m_wallUntil = 0f;
            if (!there && Target == m_wallFor) m_wallCheckAt = Time.time + 2f; // it couldn't get there: swing anyway for a while
            return false;
        }

        /// <summary>True when it begins a step to a clear spot instead of swinging (WallStep goes on with it).</summary>
        private bool WallInTheWay(ItemDrop.ItemData weapon)
        {
            if (Pinned || !SightOn || Target == null || weapon?.m_shared?.m_attack == null) return false;
            Vector3 me = V.transform.position;
            if (Time.time < m_wallCheckAt) return false; // checked a moment ago and it was clear, or nowhere better
            m_wallCheckAt = Time.time + 0.5f;
            Vector3 t = Target.transform.position;
            if (!ArcBlocked(me, Flat(t - me), weapon)) return false;
            // Round the enemy, nearest first, at the distance it stands now.
            float d = Mathf.Max(0.8f, Geo.FlatLen(me - t));
            Vector3 from = Flat(me - t);
            float[] turns = { 40f, -40f, 80f, -80f, 120f, -120f };
            foreach (float a in turns)
            {
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * from;
                Vector3 spot = t + dir * d;
                if (!SafeGround(spot) || !Mover.Clear(me, spot)) continue;
                if (ArcBlocked(spot, -dir, weapon)) continue;
                m_wallSpot = spot;
                m_wallFor = Target;
                m_wallUntil = Time.time + 1.5f;
                Steer(spot, 0.4f, Time.deltaTime);
                return true;
            }
            m_wallCheckAt = Time.time + 2f; // nowhere clear: swing anyway for a while
            return false;
        }

        /// <summary>A building piece inside the weapon's arc and reach, swinging from there toward facing.</summary>
        private bool ArcBlocked(Vector3 standAt, Vector3 facing, ItemDrop.ItemData weapon)
        {
            if (s_pieceMask == 0) s_pieceMask = LayerMask.GetMask("piece", "piece_nonsolid");
            Attack a = weapon.m_shared.m_attack;
            float range = Mathf.Clamp(a.m_attackRange, 1f, 4f);
            float arc = Mathf.Clamp(a.m_attackAngle, 10f, 180f);
            Vector3 o = standAt + Vector3.up * Mathf.Clamp(a.m_attackHeight, 0.6f, 1.6f);
            for (int i = -2; i <= 2; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, arc * 0.5f * i / 2f, 0f) * facing;
                if (Physics.Raycast(o, dir, out RaycastHit hit, range, s_pieceMask, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<Piece>() != null) return true;
            }
            return false;
        }

        /// <summary>
        /// A tank that chose to block the swing coming at it doesn't start (or chain) a swing of its own until that
        /// swing has landed, so the guard is up when it hits. It hits back once the swing lands, as before.
        /// </summary>
        private bool TankHoldsForBlock()
        {
            if (Role != CombatRole.Role.Tank || !m_willBlock || m_watching == null || !m_watchWasSwinging) return false;
            if (m_watching.IsDead() || !m_watching.InAttack() || m_watching.IsStaggering()) return false;
            if (m_swingLandedAt >= m_swingSeenAt) return false;
            if (m_heldForSwing != m_swingSeenAt) { m_heldForSwing = m_swingSeenAt;  }
            if (m_burstLeft > 0) EndCombo();
            return true;
        }


        private void UpdateBlock()
        {
            if (!VillagerConfig.SmartCombat.Value) return;
            // something latched on (a tick): no guard and no rolls, just pull it off
            if (Reason == PickReason.LatchedOnMe && Target != null && !Target.IsDead())
            {
                if (m_blocking) SetBlock(false);
                return;
            }
            if (WatchProjectiles()) return; // an arrow or spell on its way comes first
            Character attacker = SwingAtMe();
            if (attacker == null && Specialisations.Has(V, Specialisations.Path.Protector)) attacker = SwingAtFriend(6f);
            // mid-swing, or between two swings of a combo. A combo whose last swing was a while ago (the enemy was pushed or
            // walked out of reach) doesn't count: it ran after it with its shield down.
            bool committed = V.m_humanoid.InAttack() || (Tactics && m_burstLeft > 0 && Time.time - m_lastOwnSwingAt < ComboGap);

            if (attacker != null)
            {
                if (attacker != m_watching || !m_watchWasSwinging)
                {
                    // A new swing: one roll for how (and whether) this villager reacts to it.
                    m_watching = attacker;
                    m_swingSeenAt = Time.time;
                    m_watchKey = SwingTimes.KeyOf(attacker); // to learn how long it takes to land
                    m_watchAttack = MeleeAttackOf(attacker);
                    if (m_watchAttack == null) m_watchKey = null; // thrown, spat or cast: not timed
                    m_timedRaised = false;
                    float react = Tactics ? Mathf.Max(0.05f, VillagerConfig.BlockReaction.Value) * Random.Range(0.75f, 1.5f) : Random.Range(0.1f, 0.35f);
                    m_reactAt = Time.time + react * (Companion ? 0.7f : 1f); // companions get their shield up sooner
                    m_willDodge = CanDodge() && Random.value < VillagerConfig.DodgeChance.Value * Traits.DodgeFactor(V)
                                  * Specialisations.DodgeFactor(V, attacker); // nimble and clumsy; Skirmisher, Bowfighter
                    m_willStep = !m_willDodge && Tactics && Random.value < StepChance(attacker);
                    m_willBlock = !m_willDodge && !m_willStep && Random.value < Specialisations.BlockChance(V, VillagerConfig.BlockChance.Value); // Bulwark, Holdfast
                    m_parryRoll = Random.value < ParryChanceNow();
                    m_blockCharged = false;
                    ReadSwing(attacker); // the swing itself decides, when they read it
                    TimedParry();        // a swing it knows: the shield goes up just before it lands
                    LastChoice = m_willDodge ? "chose to roll" : m_willStep ? "chose to step aside" : m_willBlock ? "chose to block" : "chose nothing (the dice)";
                    FightLog.GuardStep(V, "swings seen");
                    FightLog.GuardStep(V, LastChoice);
                    if (!RunHere(attacker)) FightLog.GuardStep(V, "swing from an enemy another game runs (no read, no timing)");
                }
                m_watchWasSwinging = true;

                // Its swing has landed (blocked or hit): guard down, hit back while it finishes the swing.
                bool landed = m_swingLandedAt >= m_swingSeenAt;
                if (Tactics && landed && attacker == m_watching && !attacker.IsStaggering())
                {
                    if (m_blocking) SetBlock(false);
                    return;
                }

                if (!committed && Time.time >= m_reactAt && !m_stepping)
                {
                    if (m_willDodge && !V.m_humanoid.InAttack() && Time.time >= m_dodgeUntil)
                    {
                        m_willDodge = false;
                        StartDodge(attacker);
                    }
                    else if (m_willStep)
                    {
                        m_willStep = false;
                        if (!StartStep(attacker, false)) m_willBlock = Random.value < Specialisations.BlockChance(V, VillagerConfig.BlockChance.Value);
                    }
                    if (m_willBlock && !m_blocking && Time.time >= m_dodgeUntil && !m_stepping)
                    {
                        if (Tactics && BlocksWithTorch())
                        {
                            // A torch stops next to nothing: get out of the way instead, or take the hit.
                            m_willBlock = false;
                            StartStep(attacker, true);
                        }
                        else
                        {
                            SetBlock(true); // the game's parry window (0.25 s) starts now
                            m_timedRaised = true;
                            if (Tactics && !m_parryRoll) SetBlockTimer(0.3f); // the shield was "up" already: a plain block
                            if (!m_blockCharged && VillagerConfig.Stamina.Value) V.m_food.UseStamina(VillagerConfig.SwingStamina.Value * 0.5f * Specialisations.BlockStamina(V)); // Bulwark
                            m_blockCharged = true;
                        }
                    }
                    else if (m_blocking && Tactics && m_parryRoll && !m_timedRaised)
                    {
                        // the guard was already up when this swing came: the shield is brought up afresh once, at the
                        // moment it reacts (or the moment it timed from a learned swing). It parries only when the swing
                        // lands within the game's window from then, as for a player; it used to be reset every frame,
                        // so every hit on a raised guard was a parry.
                        SetBlockTimer(0f);
                        m_timedRaised = true;
                    }
                }
                if (m_blocking) m_blockUntil = Time.time + 0.25f;
            }
            else
            {
                m_watchWasSwinging = false;
            }

            if (m_blocking && Time.time > m_blockUntil) SetBlock(false);
        }

        private void SetBlockTimer(float t)
        {
            V.m_humanoid.m_blockTimer = t; // the game's field directly (the game assembly is publicized
        }

        private bool BlocksWithTorch()
        {
            try
            {
                ItemDrop.ItemData b = V.m_humanoid.GetCurrentBlocker();
                return b != null && b.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Torch;
            }
            catch { return false; }
        }

        /// <summary>More likely at the edge of its reach (a short step makes it miss), never for a tank.</summary>
        private float StepChance(Character attacker)
        {
            if (Role == CombatRole.Role.Tank) return 0f;
            float chance = Mathf.Clamp01(VillagerConfig.StepOutChance.Value);
            float need = Danger(attacker) - Vector3.Distance(V.transform.position, attacker.transform.position);
            if (need < 0.8f) chance = Mathf.Min(1f, chance * 1.6f);
            if (VillagerConfig.Stamina.Value && StamNow < Reserve) chance = Mathf.Min(1f, chance * 2f); // a block costs stamina it hasn't got
            return chance;
        }

        // ---------- stepping out of reach ----------

        /// <summary>A step out of this enemy's reach: back, back and aside, or aside, over safe ground. False = no room.</summary>
        private bool StartStep(Character from, bool always, float keepAt = 0f)
        {
            if (from == null) return false;
            Vector3 me = V.transform.position;
            float d = Vector3.Distance(me, from.transform.position);
            float need = (keepAt > 0f ? keepAt : Danger(from) + 0.4f) - d; // or back to a long weapon's reach
            if (need <= 0f) return true;               // already out of reach
            if (!always && need > 2.5f) return false;  // too deep in to get out in time: block

            Vector3 away = Flat(me - from.transform.position);
            Vector3 side = Vector3.Cross(Vector3.up, away);
            if (SideTowardOthers(side, from)) side = -side;
            else if (Random.value < 0.3f) side = -side;
            var tries = new List<Vector3>(4);
            float r = Random.value;
            Vector3 backAside = (away + side).normalized;
            if (r < 0.25f) { tries.Add(away); tries.Add(backAside); tries.Add(side); }
            else if (r < 0.6f) { tries.Add(backAside); tries.Add(side); tries.Add(away); }
            else { tries.Add(side); tries.Add(backAside); tries.Add(away); }
            tries.Add((away - side).normalized);

            float len = Mathf.Max(need + 0.3f, 1.2f);
            foreach (Vector3 dir in tries)
            {
                if (!SafeStep(me, dir, len)) continue;
                m_stepping = true;
                m_stepDir = dir;
                m_stepFrom = from;
                m_stepKeep = keepAt;
                m_stepRun = need > 1.2f;
                m_stepUntil = Time.time + len / (m_stepRun ? 5f : 3f) + 0.3f;
                SetBlock(false);
                return true;
            }
            return false;
        }

        /// <summary>The side has another attacker on it.</summary>
        private bool SideTowardOthers(Vector3 side, Character except)
        {
            Vector3 me = V.transform.position;
            foreach (Character c in AttackersNear())
            {
                if (c == except) continue;
                if (Vector3.Dot(Flat(c.transform.position - me), side) > 0.3f) return true;
            }
            return false;
        }

        /// <summary>No wall along the way, and safe ground halfway and at the end (no deep water or fire either).</summary>
        private bool SafeStep(Vector3 from, Vector3 dir, float len)
        {
            Vector3 to = from + dir * len;
            if (!Mover.Clear(from, to)) return false;
            return SafeGround(from + dir * (len * 0.5f)) && SafeGround(to);
        }

        /// <summary>Each frame while stepping: move that way while facing the enemy. False = the step is over.</summary>
        private bool StepTick()
        {
            if (!m_stepping) return false;
            Character from = m_stepFrom;
            bool clear = from == null || from.IsDead()
                         || Vector3.Distance(V.transform.position, from.transform.position) > (m_stepKeep > 0f ? m_stepKeep - 0.1f : Danger(from) + 0.3f);
            if (Time.time > m_stepUntil || clear)
            {
                m_stepping = false;
                V.StopMoving();
                return false;
            }
            MoveFacing(m_stepDir, m_stepRun, from);
            V.SetStatus(m_stepKeep > 0f ? $"stepping back from {Name(from)}" : $"stepping out of {Name(from)}'s reach");
            return true;
        }

        /// <summary>Walks that way while looking at the enemy (the game's walk only ever goes forward).</summary>
        private void MoveFacing(Vector3 dir, bool run, Character face)
        {
            dir.y = 0f;
            V.m_humanoid.SetMoveDir(dir.normalized);
            V.m_humanoid.SetRun(run);
            if (face != null) V.m_ai.LookAt(face.GetCenterPoint());
        }

        // ---------- openings, stamina, finishing ----------

        /// <summary>Nothing swinging at it, the target is staggered, or the swing at it has already landed.</summary>
        private bool Opening()
        {
            if (Target != null && Target.IsStaggering()) return true;
            Character sw = SwingAtMe();
            if (sw == null) return true;
            return sw == m_watching && m_swingLandedAt >= m_swingSeenAt;
        }

        private float SwingCost()
        {
            if (!VillagerConfig.Stamina.Value) return 0f;
            ItemDrop.ItemData w = V.m_humanoid.GetCurrentWeapon();
            return AttackStamina(w, !CombatRole.IsRanged(w) && !CombatRole.IsStaff(w));
        }

        /// <summary>
        /// What one swing or shot of this weapon costs: the weapon's own cost, as for a player (a third less at top
        /// skill), with WeaponStamina on; else SwingStamina (half for a shot). Before levels and paths.
        /// </summary>
        internal float AttackStamina(ItemDrop.ItemData w, bool melee)
        {
            float flat = melee ? VillagerConfig.SwingStamina.Value : VillagerConfig.SwingStamina.Value * 0.5f;
            if (!VillagerConfig.WeaponStamina.Value) return flat;
            float own = w?.m_shared?.m_attack != null ? w.m_shared.m_attack.m_attackStamina : 0f;
            if (own <= 0f) return w == null || w.m_shared?.m_attack == null ? flat : 0f; // fists: as before; a free weapon: free
            float skill = 0f;
            try { skill = V.m_humanoid.GetSkillFactor(w.m_shared.m_skillType); } catch { }
            return own * (1f - 0.33f * Mathf.Clamp01(skill));
        }

        /// <summary>Each frame: how much one of its hits takes off this target (resistances and all).</summary>
        private void TrackDamage()
        {
            Character t = Target;
            if (t != m_dmgTarget)
            {
                m_dmgTarget = t;
                m_perHit = 0f;
                m_dmgLastHp = t != null ? t.GetHealth() : 0f;
                m_finishing = false;
                return;
            }
            if (t == null) return;
            float hp = t.GetHealth();
            if (hp < m_dmgLastHp - 0.1f && Time.time - m_lastOwnSwingAt < 1.2f)
            {
                float drop = m_dmgLastHp - hp;
                m_perHit = t.IsStaggering() ? drop * 0.5f : drop; // the game doubles damage to a staggered creature
            }
            m_dmgLastHp = hp;
        }

        private int HitsToKill()
        {
            if (Target == null || m_perHit <= 0f) return 99;
            float per = m_perHit * 0.9f * (Target.IsStaggering() ? 2f : 1f);
            return Mathf.Max(1, Mathf.CeilToInt(Target.GetHealth() / per));
        }

        /// <summary>Nearly dead, it can afford the swings, and nothing else will be on it while it gets its breath back.</summary>
        private bool CanFinish()
        {
            int hits = HitsToKill();
            if (hits > Mathf.Max(1, VillagerConfig.ComboHits.Value)) return false;
            float cost = SwingCost();
            if (cost > 0f && StamNow < hits * cost) return false;
            foreach (Character c in AttackersNear()) if (c != Target) return false;
            return true;
        }

        private bool CanPunish()
            => Target != null && Target.IsStaggering() && Time.time - m_punishedAt > 1.5f && StamNow >= SwingCost();

        /// <summary>Whether a new combo may start now, and if so how many swings.</summary>
        private int ComboToStart(ItemDrop.ItemData w)
        {
            bool punish = CanPunish();
            m_finishing = CanFinish();
            if (!punish && !m_finishing)
            {
                if (!Opening()) return 0;
                if (m_recovering && AttackersNear().Count > 0 && !Cornered()) return 0;
            }
            if (punish) m_punishedAt = Time.time;

            int max = Mathf.Max(1, VillagerConfig.ComboHits.Value);
            Attack a = w.m_shared.m_attack;
            int size = a != null && a.m_attackChainLevels > 1 ? a.m_attackChainLevels : 2;
            size = Mathf.Clamp(size, 1, max);
            if (size > 1 && !punish && !m_finishing && Random.value < 0.2f) size--; // now and then one short, not a machine
            if (m_finishing) size = Mathf.Clamp(Mathf.Max(size, HitsToKill()), 1, max);

            float cost = SwingCost();
            float floor = m_finishing || Cornered() ? 0f : Reserve * 0.5f;
            while (size > 1 && StamNow - size * cost < floor) size--;
            if (StamNow - cost < floor && !punish) return 0;
            return size;
        }

        /// <summary>Nowhere to step to: enemies on it from more than one side.</summary>
        private bool Cornered()
        {
            List<Character> on = AttackersNear();
            if (on.Count < 2) return false;
            Vector3 me = V.transform.position;
            Vector3 first = Flat(on[0].transform.position - me);
            for (int i = 1; i < on.Count; i++)
                if (Vector3.Angle(first, Flat(on[i].transform.position - me)) > 120f) return true;
            return false;
        }

        /// <summary>Stamina below the reserve: get its breath back until it's back to the reserve and a quarter more.</summary>
        private void UpdateRecovering()
        {
            if (!VillagerConfig.Stamina.Value || !Tactics) { m_recovering = false; return; }
            float frac = StamNow / StamMax;
            float reserve = Mathf.Clamp01(VillagerConfig.StaminaReserve.Value);
            // a tank facing a heavy hitter also steps back when it can't afford a block
            bool tankShort = Role == CombatRole.Role.Tank && Heavy(Target) && StamNow < BlockCost * 1.2f;
            if (frac < reserve || tankShort)
            {
                if (tankShort && !m_recovering) FightLog.GuardStep(V, "stepped back: not enough stamina to block");
                m_recovering = true;
            }
            else if (frac >= Mathf.Min(1f, reserve + 0.25f) && StamNow >= BlockCost * 2f) m_recovering = false;
        }

        /// <summary>After a combo: step back out of its reach when spacing, tired, in a group, or now and then.</summary>
        private void AfterCombo()
        {
            if (Target == null || Role == CombatRole.Role.Tank) return;
            bool spacing = SpacingTarget();
            bool tired = VillagerConfig.Stamina.Value && StamNow < Reserve * 1.5f;
            if (Bold && !tired) return; // stays on it
            bool group = AttackersNear().Count > 1;
            if (spacing || tired || (group && Random.value < 0.5f) || Random.value < 0.25f)
            {
                if (!tired && LongAfterCombo()) return; // a spear or atgeir steps back to its own reach
                StartStep(Target, false);
            }
        }

        // ---------- spacing ----------

        /// <summary>One on one with an enemy this game runs (its swing timing is only known here) that's after this villager.</summary>
        private bool SpacingTarget()
        {
            if (!Tactics || !VillagerConfig.CombatSpacing.Value || Target == null || Role == CombatRole.Role.Tank) return false;
            if (!RunHere(Target)) return false;
            BaseAI ai = Target.GetBaseAI();
            if (ai == null || ai.GetTargetCreature() != V.m_humanoid) return false;
            List<Character> on = AttackersNear();
            return on.Count == 0 || (on.Count == 1 && on[0] == Target);
        }

        /// <summary>
        /// Melee each frame with tactics on. True = it handled this frame (waiting outside reach, stepping); false = carry on
        /// with the usual approach and swing.
        /// </summary>
        private bool MeleeTick(ItemDrop.ItemData weapon, float d, float reach)
        {
            TrackDamage();
            if (StepTick()) return true;
            // the enemy got out of reach in the middle of a combo: that combo is over (a new one starts when it's back in reach)
            if (m_burstLeft > 0 && d > reach && !V.m_humanoid.InAttack() && Time.time - m_lastOwnSwingAt >= ComboGap) m_burstLeft = 0;
            if (m_burstLeft > 0 || V.m_humanoid.InAttack()) { m_holdSince = -1f; return false; } // committed to the combo
            if (CanPunish() || CanFinish()) return false;   // go in
            if (LongSpacing(weapon, d, reach)) return true;             // too close for a spear or atgeir

            Vector3 me = V.transform.position;
            Vector3 t = Target.transform.position;

            // Getting its breath back: just outside the enemy's reach, walking, ready to go back in.
            if (m_recovering && !Cornered())
            {
                float keep = Danger(Target) + 0.6f;
                if (d < keep - 0.2f) { if (!StartStep(Target, false)) return false; } // no room to step: fight on
                else if (d > keep + 1.5f) Steer(t + Flat(me - t) * keep, 0.6f, Time.deltaTime);
                else V.StopMoving();
                Face(Target);
                V.SetStatus($"getting their breath back, watching {Name(Target)}");
                return true;
            }

            // groups and flanking
            if (Bold) { m_dipping = false; m_holdSince = -1f; return false; } // a dungeon companion goes straight in
            if (GroupTick()) return true;
            if (FlankTick(reach)) return true;

            if (!SpacingTarget()) { m_dipping = false; m_holdSince = -1f; return false; }
            float danger = Danger(Target);
            if (reach >= danger + 0.2f) { m_holdSince = -1f; return false; } // it outreaches the enemy: hit from outside its reach

            // once it goes in, it keeps going until it swings, the enemy swings, or the moment has passed.
            if (m_dipping && (Time.time > m_dipUntil || Target.InAttack())) m_dipping = false;
            if (m_dipping) return false;
            float readyIn = EnemyReadyIn(Target);
            float getThere = Mathf.Max(0f, d - reach * 0.9f) / 3.5f + 0.35f;
            bool canGo = !VillagerConfig.Stamina.Value || StamNow - SwingCost() >= Reserve;
            // no opening for SpacingPatience seconds: go in anyway (waiting forever outside its reach is how this kind of
            // spacing turned too timid in Offline Companions Reborn's own play tests)
            if (m_holdSince < 0f) m_holdSince = Time.time;
            bool waitedEnough = VillagerConfig.SpacingPatience.Value > 0f && Time.time - m_holdSince > VillagerConfig.SpacingPatience.Value;
            // with the stamina for it, it goes in at once; it only holds off while the enemy is mid-swing (its guard and
            // dodges deal with that swing), and at most SpacingPatience seconds even then
            if (canGo && (!Target.InAttack() || readyIn > getThere || waitedEnough))
            {
                if (Target.InAttack() && readyIn <= getThere) FightLog.GuardStep(V, "went in after waiting for an opening");
                m_dipping = true; // it can't swing back in time (or it has waited long enough): go in for a combo
                m_dipUntil = Time.time + getThere + 0.6f;
                m_holdSince = -1f;
                return false;
            }

            // Hold just outside its reach, facing it.
            float hold = danger + 0.4f;
            if (d < danger + 0.1f) { if (!StartStep(Target, false)) return false; }
            else if (d > hold + 1.5f) Steer(t + Flat(me - t) * hold, 0.5f, Time.deltaTime);
            else V.StopMoving();
            Face(Target);
            V.SetStatus($"keeping out of {Name(Target)}'s reach, waiting for an opening");
            return true;
        }

        /// <summary>From OnHit: the swing this villager was watching has landed.</summary>
        private void NoteLanded(Character attacker)
        {
            if (attacker == null || attacker != m_watching) return;
            // learned only from the very swing it watched start (not a later one, not a rock thrown meanwhile); swings of
            // creatures this game runs are learned by SwingWatch from their own hit moment, seen or not
            if (m_watchKey != null && m_swingLandedAt < m_swingSeenAt && m_watchAttack != null && MeleeAttackOf(attacker) == m_watchAttack
                && !(SwingWatch.On && RunHere(attacker)))
                SwingTimes.Learn(m_watchKey, Time.time - m_swingSeenAt);
            m_swingLandedAt = Time.time;
        }
    }

    /// <summary>
    /// A villager mid-combo starts its next swing at the swing's chain point, like a player holding attack.
    /// Player overrides HaveQueuedChain and doesn't call this one, so this only reaches non-players.
    /// </summary>
    internal static class ChainPatch
    {
        public static void Patch(Harmony h)
        {
            try
            {
                MethodInfo m = AccessTools.Method(typeof(Humanoid), "HaveQueuedChain");
                if (m == null) { Plugin.Log.LogWarning("Humanoid.HaveQueuedChain not found; villagers won't chain combos"); return; }
                h.Patch(m, postfix: new HarmonyMethod(typeof(ChainPatch), nameof(Postfix)));
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Could not set up villager combos: " + e.Message); }
        }

        private static void Postfix(Humanoid __instance, ref bool __result)
        {
            if (__result || __instance == null || __instance is Player) return;
            try
            {
                Villager v = __instance.GetComponent<Villager>();
                if (v != null && v.m_combat != null && v.m_combat.WantsChain) __result = v.m_combat.CurrentAttackCanChain();
            }
            catch { }
        }
    }
}
