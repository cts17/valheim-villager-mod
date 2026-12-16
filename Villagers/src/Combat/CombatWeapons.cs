using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.112.0: fighting to the weapon in hand (see WeaponKind for how a weapon is sorted).
    ///  - Spears and atgeirs: they fight from their long reach, step back to it when an enemy gets in close, and step
    ///    back to it after a combo.
    ///  - Secondary attacks: a mace or sword opens with its heavy, staggering blow now and then (more often against an
    ///    enemy behind its shield); an atgeir spins when two or more enemies are on it; an axe, greatsword, battleaxe or
    ///    sledge spends its power hit on a staggered enemy; a knife lunges in from just outside its reach.
    ///  - Spear throw: only with another melee weapon in the pack, at an enemy 6 to 20 m off with a clear line that it
    ///    can't get to, or that has kept out of reach for 2 s. One spear in the air at a time. It fights on with the
    ///    other weapon and picks the spear up once the fight's over (gives up after 40 s, or when you're 30 m from it).
    /// </summary>
    internal partial class CombatDriver
    {
        private static bool Aware => VillagerConfig.WeaponAwareCombat.Value;

        private float m_secondAt = -10f;     // last secondary, of any kind
        private float m_outOfReachSince = -1f;
        private float m_throwCheckAt;
        private Character m_throwAt;         // wants to throw at this one
        private float m_throwAimUntil;

        // the spear in the air or on the ground
        private string m_thrownName;
        private ItemDrop.ItemData m_thrownItem;
        private float m_thrownAt = -100f;
        private Vector3 m_thrownTo;
        private ItemDrop m_retrieveDrop;
        private float m_retrieveScanAt;

        /// <summary>A thrown spear to pick up, with no fight on.</summary>
        public bool Retrieving => m_thrownName != null && Target == null && Now != Stance.Flee && Now != Stance.Alarm;

        /// <summary>The spear just thrown, for a few seconds: not to be picked as the next weapon while it's still in the pack.</summary>
        private ItemDrop.ItemData ThrownSkip => Time.time - m_thrownAt < 3f ? m_thrownItem : null;

        private WeaponKind.Kind KindInHand(ItemDrop.ItemData w) => Aware ? WeaponKind.Of(w) : WeaponKind.Kind.Other;

        // ---------- spacing for long weapons ----------

        /// <summary>Spear or atgeir with the enemy right on it: step back to its own reach. True = stepping.</summary>
        private bool LongSpacing(ItemDrop.ItemData w, float d, float reach)
        {
            if (!Aware || Target == null || Role == CombatRole.Role.Tank || !WeaponKind.Long(WeaponKind.Of(w))) return false;
            if (d >= reach * 0.5f || Target.IsStaggering() || Cornered()) return false;
            if (!StartStep(Target, false, reach * 0.85f)) return false;
            if (VLog.On) VLog.Job(V, "combat", $"stepped back to {WeaponKind.Name(WeaponKind.Of(w))}'s length from {Name(Target)}", 2f);
            return true;
        }

        /// <summary>After a combo with a long weapon: back to its own reach.</summary>
        private bool LongAfterCombo()
        {
            ItemDrop.ItemData w = V.m_humanoid.GetCurrentWeapon();
            if (!Aware || Target == null || !WeaponKind.Long(WeaponKind.Of(w))) return false;
            return StartStep(Target, false, V.Reach() * 0.85f + Target.GetRadius());
        }

        // ---------- the secondary attack ----------

        /// <summary>Starting a new combo: whether its first (and only) swing is the weapon's secondary attack.</summary>
        private bool UseSecondary(ItemDrop.ItemData w, float stam)
        {
            if (!Aware || Target == null || Time.time - m_secondAt < 2f) return false;
            WeaponKind.Second use = WeaponKind.SecondaryUse(w);
            if (use == WeaponKind.Second.None || use == WeaponKind.Second.Throw || use == WeaponKind.Second.Lunge) return false;
            float cost = stam * WeaponKind.SecondaryCostFactor(w);
            float floor = Cornered() ? 0f : Reserve * 0.5f;
            if (VillagerConfig.Stamina.Value && StamNow - cost < floor) return false;
            switch (use)
            {
                case WeaponKind.Second.Opener:
                    if (Target.IsStaggering()) return false; // already open: the quick swings do more
                    bool shielded = Target is Humanoid h && h.IsBlocking();
                    return Random.value < (shielded ? 0.6f : 0.3f);
                case WeaponKind.Second.Punish:
                    return Target.IsStaggering();
                case WeaponKind.Second.Crowd:
                    return EnemiesInReach() >= 2;
            }
            return false;
        }

        private int EnemiesInReach()
        {
            int n = 0;
            float reach = V.Reach() + 0.5f;
            Vector3 me = V.transform.position;
            foreach (Character c in AttackersNear())
                if (Vector3.Distance(me, c.transform.position) <= reach + c.GetRadius()) n++;
            if (Target != null && !m_onMe.Contains(Target) && Vector3.Distance(me, Target.transform.position) <= reach + Target.GetRadius()) n++;
            return n;
        }

        /// <summary>A knife's lunge from just outside its reach. True = it lunged this frame.</summary>
        private bool TryLunge(ItemDrop.ItemData w, float d, float reach)
        {
            if (!Aware || Target == null || WeaponKind.SecondaryUse(w) != WeaponKind.Second.Lunge) return false;
            if (d <= reach || d > reach + 2.5f || Target.InAttack() || V.m_humanoid.InAttack() || m_burstLeft > 0) return false;
            if (Time.time < m_nextSwing || Time.time - m_secondAt < 3f || !Facing(Target, 15f)) return false;
            float cost = VillagerConfig.SwingStamina.Value * WeaponKind.SecondaryCostFactor(w);
            if (VillagerConfig.Stamina.Value && StamNow - cost < Reserve) return false;
            if (!Mover.Clear(V.transform.position, Target.transform.position)) return false;
            SetBlock(false);
            if (!V.m_humanoid.StartAttack(Target, true)) return false;
            m_secondAt = Time.time;
            m_lastOwnSwingAt = Time.time;
            if (VillagerConfig.Stamina.Value) V.m_food.UseStamina(cost);
            m_nextSwing = Time.time + 0.4f;
            if (VLog.On) VLog.Job(V, "combat", $"lunged at {Name(Target)}", 2f);
            return true;
        }

        // ---------- the spear throw ----------

        /// <summary>It can throw its spear at this enemy now (the rules in the class summary).</summary>
        private bool CanThrowAt(Character c, bool cantReach)
        {
            if (!Aware || !VillagerConfig.SpearThrow.Value || c == null || m_thrownName != null || !V.PackReady) return false;
            if (Orders.IsOff(V, Orders.K_NoThrow)) return false; // 0.114.0: switched off in their panel
            ItemDrop.ItemData w = V.m_humanoid.GetCurrentWeapon();
            if (WeaponKind.SecondaryUse(w) != WeaponKind.Second.Throw) return false;
            if (GearLocks.Of(V, GearLocks.Slot.Weapon).Length > 0) return false; // you chose this weapon: it stays in hand
            if (!CombatRole.HasOtherMelee(V.Pack.GetAllItems(), w)) return false;
            float d = Dist(c);
            if (d < 6f || d > 20f || !ClearShot(c)) return false;
            if (cantReach) return true;
            return m_outOfReachSince >= 0f && Time.time - m_outOfReachSince >= 2f;
        }

        /// <summary>
        /// Each melee frame: keeps the out-of-reach clock, and throws the spear when it should. True = this frame was the
        /// throw (or aiming for it).
        /// </summary>
        private bool ThrowTick(ItemDrop.ItemData w, float d, float reach)
        {
            if (d > reach + 1f) { if (m_outOfReachSince < 0f) m_outOfReachSince = Time.time; }
            else m_outOfReachSince = -1f;

            if (m_throwAt != Target) { m_throwAt = null; m_throwAimUntil = 0f; }
            if (m_throwAt == null && Time.time >= m_throwCheckAt)
            {
                m_throwCheckAt = Time.time + 1f;
                if (CanThrowAt(Target, false)) { m_throwAt = Target; m_throwAimUntil = Time.time + 1.2f; }
            }
            if (m_throwAt == null || Target == null) return false;
            if (Time.time > m_throwAimUntil) { m_throwAt = null; return false; } // couldn't line it up: fight on

            V.StopMoving();
            Face(Target);
            V.SetStatus($"throwing their spear at {Name(Target)}");
            if (V.m_humanoid.InAttack() || !Facing(Target, 8f)) return true;
            float cost = VillagerConfig.SwingStamina.Value * WeaponKind.SecondaryCostFactor(w);
            if (VillagerConfig.Stamina.Value && StamNow < cost) { m_throwAt = null; return false; }
            SetBlock(false);
            if (!V.m_humanoid.StartAttack(Target, true)) { m_throwAt = null; return false; }
            if (VillagerConfig.Stamina.Value) V.m_food.UseStamina(cost);
            m_thrownName = w.m_shared.m_name;
            m_thrownItem = w;
            m_thrownAt = Time.time;
            m_thrownTo = Target.transform.position;
            m_retrieveDrop = null;
            m_secondAt = Time.time;
            m_lastOwnSwingAt = Time.time;
            m_nextSwing = Time.time + 1f;
            m_reequipAt = Time.time + 1.2f; // the other weapon, once the spear has left the hand
            m_throwAt = null;
            if (VLog.On) VLog.Job(V, "combat", $"threw {Localization.instance.Localize(m_thrownName)} at {Name(Target)}");
            return true;
        }

        /// <summary>An enemy it can't reach: a spear throw instead of leaving it (see CantReach).</summary>
        private bool ThrowInstead(Character c)
        {
            if (!CanThrowAt(c, true)) return false;
            m_throwAt = c;
            m_throwAimUntil = Time.time + 1.2f;
            return true;
        }

        /// <summary>No fight on and a spear out there: go and pick it up. True = doing that this frame.</summary>
        private bool RetrieveTick(float dt)
        {
            if (m_thrownName == null) return false;
            float age = Time.time - m_thrownAt;
            Character owner = OwnerCharacter();
            bool tooFar = V.CurrentMode == Villager.Mode.Follow && owner != null && Vector3.Distance(owner.transform.position, m_thrownTo) > 30f;
            if (age > 40f || tooFar || !V.PackReady || V.PackNearlyFull())
            {
                if (VLog.On) VLog.Job(V, "combat", $"left {Localization.instance.Localize(m_thrownName)} where it fell");
                ClearThrown();
                return false;
            }

            if (m_retrieveDrop != null && (!m_retrieveDrop || !m_retrieveDrop.m_nview || !m_retrieveDrop.m_nview.IsValid())) m_retrieveDrop = null;
            if (m_retrieveDrop == null && Time.time >= m_retrieveScanAt)
            {
                m_retrieveScanAt = Time.time + 1f;
                string want = m_thrownName;
                m_retrieveDrop = Scan.Nearest<ItemDrop>(m_thrownTo, 15f, V.transform.position,
                    d => d.m_nview && d.m_nview.IsValid() && d.m_itemData != null && d.m_itemData.m_shared.m_name == want, out _, false);
            }
            if (m_retrieveDrop == null)
            {
                if (age < 3f) return false; // still in the air
                V.SetStatus("looking for their spear");
                if (Vector3.Distance(V.transform.position, m_thrownTo) > 3f) V.MoveTo(m_thrownTo, 2f, dt);
                else V.StopMoving();
                return true;
            }
            V.SetStatus("picking up their spear");
            if (V.MoveTo(m_retrieveDrop.transform.position, 1.3f, dt) && V.TryPickup(m_retrieveDrop))
            {
                if (VLog.On) VLog.Job(V, "combat", $"picked up {Localization.instance.Localize(m_thrownName)}");
                ClearThrown();
                EquipForRole(V);
            }
            return true;
        }

        private void ClearThrown()
        {
            m_thrownName = null;
            m_thrownItem = null;
            m_retrieveDrop = null;
        }
    }
}
