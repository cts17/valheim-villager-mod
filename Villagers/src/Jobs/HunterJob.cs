using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Hunts wild animals (HuntTargets) within HuntRange of the banner, with a bow and arrows from about
    /// HuntBowRange or a melee weapon up close, then picks up what the kill drops (HuntItems) and stores it.
    /// Tamed animals are never hunted. An animal that gets away for 25 s is left alone for 2 minutes.
    /// </summary>
    internal class HunterJob : VillagerJob
    {
        protected override float StoreBonusChance(string prefab) => LevelPerks.StoreBonus(V); // level 15

        public HunterJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Hunter;
        public override bool HoldsTool => true;

        private Character m_prey;
        private Vector3 m_preyPos;
        private float m_preyHealth;
        private float m_nextLook;
        private float m_nextSwing;
        private bool m_nothingLastLook; // true when the last look found nothing

        // where its kills fell (and when), visited until what they dropped is picked up (3 minutes at most)
        private readonly List<KeyValuePair<Vector3, float>> m_kills = new List<KeyValuePair<Vector3, float>>();
        private const float KillKeep = 180f, DropWait = 12f, LootRadius = 8f, StrayRadius = 25f;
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
            m_kills.Clear();
            base.Leave();
        }

        private bool InGrounds(Vector3 pos) => Vector3.Distance(pos, V.Center) <= VillagerConfig.HuntRange.Value;

        public override void Tick(float dt)
        {
            if (CampTrip(dt, IsHunted)) return; // work camp trips
            if (HandleStore(dt, IsHunted, false)) return;
            if (NoRoomLeft(dt, IsHunted)) return;
            if (HandleLoot(dt)) return;

            // A prey that died or vanished: look for what it dropped where it was last seen.
            if (!ReferenceEquals(m_prey, null) && (!m_prey || m_prey.GetHealth() <= 0f))
            {
                // Gone from the world: a kill if we were close (an animal that ran out of the loaded area also vanishes).
                bool died = Vector3.Distance(V.transform.position, m_preyPos) < 40f;
                if (died)
                {
                    Kills++;
                    m_kills.Add(new KeyValuePair<Vector3, float>(m_preyPos, Time.time));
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
                m_nextLook = Time.time + Perf.Wait(3f);
                // first, what's lying about nearby: kills made while fighting, or left when the pack was full
                if (FindStrayLoot()) return;
                m_skipped = "";
                m_prey = FindPrey();
                m_nothingLastLook = m_prey == null;
                if (m_prey == null) { IdleOrStore(dt); return; }
                m_preyHealth = m_prey.GetHealth();
                Claims.Claim(V, m_prey);
                Progress();
            }

            m_preyPos = m_prey.transform.position;
            V.HurryUntil = Time.time + 1f; // prey moves; the chase keeps the near rate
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

            float range = bow ? Mathf.Max(5f, VillagerConfig.HuntBowRange.Value * Traits.SightFactor(V)) : V.Reach() + m_prey.GetRadius();
            float dist = Vector3.Distance(V.transform.position, m_preyPos);
            V.SetStatus($"hunting {Loc.Of(m_prey.m_name)}");
            if (dist > range || (bow && !ClearShot(m_prey)))
            {
                Go g = GoTo(m_prey, m_preyPos, bow ? range * 0.8f : range * 0.9f, dt);
                if (g == Go.GaveUp)
                {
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
            if (StoreWhenIdle(dt, IsHunted)) return;
            NothingAtHome();
            Idle(NothingLeft($"no animals to hunt within {VillagerConfig.HuntRange.Value:0} m" + (TripNote.Length > 0 ? "; " + TripNote : "")), dt);
        }

        private bool PreyOk(Character c)
        {
            if (c == null || !c || c.GetHealth() <= 0f || IsIgnored(c) || c.IsTamed()) return false;
            // a chased animal may run 20 m past the hunting ground before it's let go.
            Vector3 p = c.transform.position;
            if (Vector3.Distance(p, V.Center) > VillagerConfig.HuntRange.Value + 20f) return false;
            return !Claims.TakenByOther(V, c);
        }

        private Character FindPrey()
        {
            // one pass over this frame's characters (Nearby) instead of LINQ over all of them; the same tests in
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
                if (!InGrounds(e.Pos) || IsIgnored(c) || Claims.TakenByOther(V, c) || e.Villager || PreyUnwanted(c)) continue;
                float d = Vector3.Distance(e.Pos, me);
                if (d < bestD) { best = c; bestD = d; }
            }
            return best;
        }

        /// <summary>Nothing this animal is hunted for is wanted now. A trophy is a stroke of luck, so it doesn't count.</summary>
        private bool PreyUnwanted(Character c)
        {
            CharacterDrop cd = c.GetComponent<CharacterDrop>();
            if (cd == null || cd.m_drops == null) return false;
            return !MayGather(cd.m_drops.Where(d => d != null && d.m_prefab != null && !IsTrophy(d.m_prefab)).Select(d => d.m_prefab.name), VillagerConfig.HuntSet);
        }

        private static bool IsTrophy(GameObject go) =>
            go.GetComponent<ItemDrop>() is ItemDrop d && d.m_itemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Trophy;

        private bool ClearShot(Character c)
        {
            Vector3 eye = V.m_humanoid.GetEyePoint();
            return !Physics.Linecast(eye, c.GetCenterPoint(), Mover.SolidMask);
        }

        private bool IsLoot(ItemDrop d) =>
            ItemUtil.Loose(d) && !IsIgnored(d) && !Junked(ItemUtil.PrefabName(d)) && VillagerConfig.HuntSet.Contains(ItemUtil.PrefabName(d))
            && !Full(ItemUtil.PrefabName(d));

        /// <summary>Hunted things lying within StrayRadius of the hunter, in its hunting grounds. True when one was found.</summary>
        private bool FindStrayLoot()
        {
            if (V.PackNearlyFull()) return false;
            m_loot = Scan.Nearest<ItemDrop>(V.transform.position, StrayRadius, V.transform.position,
                d => IsLoot(d) && InGrounds(d.transform.position), out _, false);
            m_lootTries = 0;
            return m_loot != null;
        }

        /// <summary>
        /// Walks to where its kills fell and picks up what they dropped (some drop only when the body fades, so it waits
        /// by a fresh one for a few seconds). With a full pack it stores first (top of Tick) and comes back for the rest.
        /// True while busy.
        /// </summary>
        private bool HandleLoot(float dt)
        {
            if (m_kills.Count == 0 && m_loot == null) return false;
            if (V.PackNearlyFull()) return false;
            m_kills.RemoveAll(k => Time.time - k.Value > KillKeep);

            if (m_loot == null || !m_loot || !m_loot.m_nview || !m_loot.m_nview.IsValid())
            {
                m_loot = null;
                if (m_kills.Count == 0) return false;
                if (Time.time >= m_lootScan && TakeSearch())
                {
                    m_lootScan = Time.time + 1.5f;
                    m_lootTries = 0;
                    for (int i = m_kills.Count - 1; i >= 0 && m_loot == null; i--)
                    {
                        m_loot = Scan.Nearest<ItemDrop>(m_kills[i].Key, LootRadius, V.transform.position, IsLoot, out _, false);
                        if (m_loot == null && Time.time - m_kills[i].Value > DropWait) m_kills.RemoveAt(i); // nothing (left) there
                    }
                }
                if (m_loot == null)
                {
                    if (m_kills.Count == 0) return false;
                    // Drops of some animals only appear when the body fades: wait by the latest kill.
                    Vector3 at = m_kills[m_kills.Count - 1].Key;
                    V.SetStatus("waiting for the kill to drop");
                    if (Vector3.Distance(V.transform.position, at) > 3f) V.MoveTo(at, 2f, dt);
                    else V.StopMoving();
                    return true;
                }
            }

            V.SetStatus("picking up the kill");
            Go g = GoTo(m_loot, m_loot.transform.position, 1.3f, dt);
            if (g == Go.GaveUp) { Ignore(m_loot, 120f); m_loot = null; return true; }
            if (g == Go.Arrived)
            {
                if (V.TryPickup(m_loot)) { m_loot = null; Progress(); m_lootScan = 0f; }
                else if (++m_lootTries > 40) { Ignore(m_loot, 120f); m_loot = null; }
            }
            return true;
        }
    }
}
