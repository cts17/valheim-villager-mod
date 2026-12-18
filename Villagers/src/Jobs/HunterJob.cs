using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.19.0: hunts wild animals (HuntTargets) within HuntRange of the banner, with a bow and arrows from about
    /// HuntBowRange or a melee weapon up close, then picks up what the kill drops (HuntItems) and stores it.
    /// Tamed animals are never hunted. An animal that gets away for 25 s is left alone for 2 minutes.
    /// </summary>
    internal class HunterJob : VillagerJob
    {
        protected override float StoreBonusChance(string prefab) => LevelPerks.StoreBonus(V); // 0.122.0: level 15

        public HunterJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Hunter;
        public override bool HoldsTool => true;

        private Character m_prey;
        private Vector3 m_preyPos;
        private float m_preyHealth;
        private float m_nextLook;
        private float m_nextSwing;
        private bool m_nothingLastLook; // true when the last look found nothing

        private Vector3 m_killPos;
        private float m_lootUntil = -1f;
        private float m_lootScan;
        private ItemDrop m_loot;
        private int m_lootTries;

        public static int Kills;

        private static bool IsHunted(ItemDrop.ItemData it) => VillagerConfig.HuntSet.Contains(ItemUtil.PrefabName(it));

        protected override bool Busy => m_prey != null;
        protected override string BusyWith => m_prey ? m_prey.m_name : "an animal";

        protected override void Abandon()
        {
            if (m_prey) Ignore(m_prey, 120f);
            m_prey = null;
            base.Abandon();
        }

        public override void Leave()
        {
            m_prey = null;
            m_loot = null;
            m_lootUntil = -1f;
            base.Leave();
        }

        // 0.25.0: hunting markers. With any, the hunter only hunts animals inside them.
        private List<AreaMarker> m_grounds = new List<AreaMarker>();
        private float m_groundCheck;

        private bool InGrounds(Vector3 pos) => m_grounds.Count == 0
            ? Vector3.Distance(pos, V.Center) <= VillagerConfig.HuntRange.Value
            : m_grounds.Any(m => m && m.Covers(pos));

        public override void Tick(float dt)
        {
            if (Time.time >= m_groundCheck)
            {
                m_groundCheck = Time.time + 10f;
                m_grounds = AreaMarker.For(AreaMarker.Kind.Hunting, V.Center, V.Radius);
            }
            if (CampTrip(dt, IsHunted)) return; // 0.125.0: work camp trips
            if (HandleStore(dt, IsHunted, false)) return;
            if (HandleLoot(dt)) return;

            // A prey that died or vanished: look for what it dropped where it was last seen.
            if (!ReferenceEquals(m_prey, null) && (!m_prey || m_prey.GetHealth() <= 0f))
            {
                // Gone from the world: a kill if we were close (an animal that ran out of the loaded area also vanishes).
                bool died = Vector3.Distance(V.transform.position, m_preyPos) < 40f;
                if (died)
                {
                    Kills++;
                    if (VLog.On) VLog.Job(V, "hunt", $"killed an animal at {m_preyPos:F0}; looking for what it dropped");
                    m_killPos = m_preyPos;
                    m_lootUntil = Time.time + 20f;
                    m_lootScan = 0f;
                }
                m_prey = null;
                Claims.Release(V);
                Progress();
                return;
            }

            if (!PreyOk(m_prey))
            {
                if (!ReferenceEquals(m_prey, null)) Claims.Release(V);
                m_prey = null;
                if (Time.time < m_nextLook)
                {
                    if (m_nothingLastLook) IdleOrStore(dt); // still nothing since the last look
                    return;
                }
                if (!TakeSearch()) return;
                m_nextLook = Time.time + Perf.Wait(3f); // 0.63.0
                m_limitSkipped = "";
                m_prey = FindPrey();
                m_nothingLastLook = m_prey == null;
                if (m_prey == null) { IdleOrStore(dt); return; }
                m_preyHealth = m_prey.GetHealth();
                Claims.Claim(V, m_prey);
                Progress();
                if (VLog.On) VLog.Job(V, "hunt", $"going after {m_prey.m_name} {Vector3.Distance(V.transform.position, m_prey.transform.position):0} m away");
            }

            m_preyPos = m_prey.transform.position;
            V.HurryUntil = Time.time + 1f; // 0.90.0: prey moves; the chase keeps the near rate
            bool bow = CombatRole.EquipRanged(V);
            if (!bow && !CombatRole.EquipMelee(V))
            {
                m_prey = null;
                Claims.Release(V);
                Idle("needs a bow and arrows or a weapon in their pack", dt);
                return;
            }

            // Health going down counts as progress for the give-up timer.
            float hp = m_prey.GetHealth();
            if (hp < m_preyHealth) { m_preyHealth = hp; Progress(); }

            float range = bow ? Mathf.Max(5f, VillagerConfig.HuntBowRange.Value * Traits.SightFactor(V)) : V.Reach() + m_prey.GetRadius(); // 0.60.4
            float dist = Vector3.Distance(V.transform.position, m_preyPos);
            V.SetStatus($"hunting {Loc.Of(m_prey.m_name)}");
            if (dist > range || (bow && !ClearShot(m_prey)))
            {
                Go g = GoTo(m_prey, m_preyPos, bow ? range * 0.8f : range * 0.9f, dt);
                if (g == Go.GaveUp)
                {
                    if (VLog.On) VLog.Job(V, "hunt", $"{m_prey.m_name} got away");
                    m_prey = null;
                    Claims.Release(V);
                }
                return;
            }

            V.StopMoving();
            V.m_ai.LookAt(m_prey.GetCenterPoint());
            Claims.Claim(V, m_prey);
            Vector3 dir = m_preyPos - V.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f && Vector3.Angle(V.transform.forward, dir) > 15f) return;
            if (V.m_humanoid.InAttack() || Time.time < m_nextSwing) return;
            float cost = bow ? VillagerConfig.SwingStamina.Value * 0.5f : VillagerConfig.SwingStamina.Value;
            if (VillagerConfig.Stamina.Value && V.m_food.Stamina < cost) { V.SetStatus("catching their breath"); return; }
            if (V.m_humanoid.StartAttack(m_prey, false))
            {
                if (VillagerConfig.Stamina.Value) V.m_food.UseStamina(cost);
                m_nextSwing = Time.time + (bow ? 1.2f : 0.6f);
            }
        }

        private void IdleOrStore(float dt)
        {
            if (HandleStore(dt, IsHunted, true)) return;
            NothingAtHome();
            Idle(NothingLeft(m_grounds.Count > 0 ? "no animals to hunt inside the hunting markers" : $"no animals to hunt within {VillagerConfig.HuntRange.Value:0} m"), dt); // 0.43.0
        }

        private bool PreyOk(Character c)
        {
            if (c == null || !c || c.GetHealth() <= 0f || IsIgnored(c) || c.IsTamed()) return false;
            // 0.25.0: a chased animal may run 20 m past the hunting ground before it's let go.
            Vector3 p = c.transform.position;
            if (m_grounds.Count > 0 ? !m_grounds.Any(m => m && Vector3.Distance(m.transform.position, p) <= m.Radius + 20f)
                                    : Vector3.Distance(p, V.Center) > VillagerConfig.HuntRange.Value + 20f) return false;
            return !Claims.TakenByOther(V, c);
        }

        private Character FindPrey()
        {
            // 0.104.2: one pass over this frame's characters (Nearby) instead of LINQ over all of them; the same tests in
            // the same order, and the nearest kept (the first of equals, as before).
            Vector3 me = V.transform.position;
            Character best = null;
            float bestD = float.MaxValue;
            List<Nearby.Entry> all = Nearby.All;
            for (int i = 0; i < all.Count; i++)
            {
                Nearby.Entry e = all[i];
                Character c = e.C;
                if (c == null || e.Player || c.GetHealth() <= 0f || c.IsTamed() || c.InWater()) continue;
                if (!VillagerConfig.HuntTargetSet.Contains(Utils.GetPrefabName(c.gameObject))) continue;
                if (!InGrounds(e.Pos) || IsIgnored(c) || Claims.TakenByOther(V, c) || e.Villager || PreyAtLimit(c)) continue; // 0.43.0
                float d = Vector3.Distance(e.Pos, me);
                if (d < bestD) { best = c; bestD = d; }
            }
            return best;
        }

        /// <summary>0.43.0: the chests already hold the stock limit of everything this animal drops.</summary>
        private bool PreyAtLimit(Character c)
        {
            CharacterDrop cd = c.GetComponent<CharacterDrop>();
            if (cd == null || cd.m_drops == null || cd.m_drops.Count == 0) return false;
            foreach (CharacterDrop.Drop d in cd.m_drops)
                if (d != null && d.m_prefab != null && !AtLimit(d.m_prefab.name)) return false;
            m_limitSkipped = Clean(c.name);
            return true;
        }

        private bool ClearShot(Character c)
        {
            Vector3 eye = V.m_humanoid.GetEyePoint();
            return !Physics.Linecast(eye, c.GetCenterPoint(), Mover.SolidMask);
        }

        /// <summary>For 20 s after a kill: walks to where it fell and picks up what it dropped. True while busy.</summary>
        private bool HandleLoot(float dt)
        {
            if (m_lootUntil < 0f) return false;
            if (Time.time > m_lootUntil || V.PackNearlyFull()) { m_lootUntil = -1f; m_loot = null; return false; }

            if (m_loot == null || !m_loot || !m_loot.m_nview || !m_loot.m_nview.IsValid())
            {
                m_loot = null;
                if (Time.time >= m_lootScan && TakeSearch())
                {
                    m_lootScan = Time.time + 2f;
                    m_loot = Scan.Nearest<ItemDrop>(m_killPos, 8f, V.transform.position,
                        d => d.m_nview && d.m_nview.IsValid() && !IsIgnored(d) && VillagerConfig.HuntSet.Contains(ItemUtil.PrefabName(d)), out _, false);
                    m_lootTries = 0;
                }
                if (m_loot == null)
                {
                    // Drops of some animals only appear when the body fades: wait by it.
                    V.SetStatus("waiting for the kill to drop");
                    if (Vector3.Distance(V.transform.position, m_killPos) > 3f) V.MoveTo(m_killPos, 2f, dt);
                    else V.StopMoving();
                    return true;
                }
            }

            V.SetStatus("picking up the kill");
            Go g = GoTo(m_loot, m_loot.transform.position, 1.3f, dt);
            if (g == Go.GaveUp) { m_loot = null; return true; }
            if (g == Go.Arrived)
            {
                if (V.TryPickup(m_loot)) { m_loot = null; Progress(); m_lootUntil = Mathf.Max(m_lootUntil, Time.time + 4f); }
                else if (++m_lootTries > 40) { Ignore(m_loot, 120f); m_loot = null; }
            }
            return true;
        }
    }
}
