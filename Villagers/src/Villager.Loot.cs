using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Your followers pick up what's lying near them, the way you'd grab loot as you go: when they aren't
    /// fighting, you're close by, and their pack has room for it. They leave alone anything you dropped yourself (the
    /// game marks those as not for picking up), go no further than FollowerPickupRange from themselves (and that plus
    /// 5 m from you), and give up on an item they can't reach within 8 s, leaving it for a minute. They take everything
    /// within PickUpReach of them at once, also as they walk past, so a pile is one stop and not one for each item.
    /// </summary>
    public partial class Villager
    {
        private ItemDrop m_lootTarget;
        private float m_lootScan;
        private float m_lootSince;
        private readonly Dictionary<ZDOID, float> m_lootSkip = new Dictionary<ZDOID, float>();

        private const float LootGiveUpSeconds = 8f;
        internal const float PickUpReach = 4f;
        private static readonly Collider[] s_around = new Collider[128];
        private static readonly HashSet<ItemDrop> s_aroundSeen = new HashSet<ItemDrop>();
        private static int s_itemMask;
        private float m_aroundAt;

        /// <summary>
        /// Picks up everything lying within PickUpReach that passes and fits in the pack, but for what's behind a wall. An
        /// item another game runs is asked for, and taken the next time. A few times a second at most.
        /// </summary>
        internal void PickUpAround(System.Func<ItemDrop, bool> wanted)
        {
            if (Time.time < m_aroundAt || !PackReady || PackNearlyFull()) return;
            m_aroundAt = Time.time + 0.3f;
            if (s_itemMask == 0) s_itemMask = LayerMask.GetMask("item"); // what the player's own picking up looks at
            Vector3 me = transform.position;
            int n = Physics.OverlapSphereNonAlloc(me + Vector3.up, PickUpReach, s_around, s_itemMask, QueryTriggerInteraction.Collide);
            s_aroundSeen.Clear();
            for (int i = 0; i < n; i++)
            {
                ItemDrop d = s_around[i] ? s_around[i].GetComponentInParent<ItemDrop>() : null;
                if (!ItemUtil.Loose(d) || d.m_itemData == null || !s_aroundSeen.Add(d) || !wanted(d) || !Pack.CanAddItem(d.m_itemData, -1)) continue;
                if (Physics.Linecast(me + Vector3.up * 1.2f, d.transform.position + Vector3.up * 0.4f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                TryPickup(d);
                if (PackNearlyFull()) break;
            }
        }

        /// <summary>True while it's going for, or picking up, an item.</summary>
        private const float LootCalm = 5f;
        private float m_lootCalmAt, m_lootFightCheck;

        internal bool FollowerLootTick(float dt)
        {
            if (!VillagerConfig.FollowersPickUp.Value || IsDown || !PackReady) { m_lootTarget = null; return false; }
            if (m_combat != null && m_combat.Target != null) { m_lootTarget = null; m_lootCalmAt = Time.time + LootCalm; return false; }
            // not while a fight is still on: an enemy within 25 m after someone, another of your villagers fighting, or a
            // target in the last few seconds
            if (Time.time - m_lootFightCheck > 0.5f)
            {
                m_lootFightCheck = Time.time;
                foreach (Threats.Entry e in Threats.Near(transform.position, 25f))
                    if (e.Target != null) { m_lootCalmAt = Time.time + LootCalm; break; }
                foreach (Villager o in Instances)
                    if (o != null && o != this && o.OwnerId == OwnerId && o.IsRunHere && o.m_combat != null && o.m_combat.Target != null
                        && Vector3.Distance(o.transform.position, transform.position) <= 40f)
                    { m_lootCalmAt = Time.time + LootCalm; break; }
            }
            if (Time.time < m_lootCalmAt) { m_lootTarget = null; return false; }
            Player owner = null;
            foreach (Player p in Player.GetAllPlayers())
                if (p && p.GetPlayerID() == OwnerId) { owner = p; break; }
            if (owner == null || owner.IsDead() || owner.IsAttached() || owner.InWater()) { m_lootTarget = null; return false; }
            float range = Mathf.Clamp(VillagerConfig.FollowerPickupRange.Value, 3f, 25f);
            Vector3 op = owner.transform.position;
            if (Vector3.Distance(op, transform.position) > range + 10f) { m_lootTarget = null; return false; }

            PickUpAround(d => d.m_autoPickup); // not what you dropped yourself

            if (m_lootTarget != null && (!ItemUtil.Loose(m_lootTarget)
                || Vector3.Distance(op, m_lootTarget.transform.position) > range + 5f))
                m_lootTarget = null;

            if (m_lootTarget == null)
            {
                if (Time.time < m_lootScan || PackNearlyFull()) return false;
                m_lootScan = Time.time + Perf.Wait(1f);
                Inventory pack = Pack;
                float now = Time.time;
                m_lootTarget = Scan.Nearest<ItemDrop>(transform.position, range, transform.position, d =>
                    ItemUtil.Loose(d) && d.m_autoPickup && d.m_itemData != null
                    && !(m_lootSkip.TryGetValue(d.m_nview.GetZDO().m_uid, out float until) && now < until)
                    && Vector3.Distance(op, d.transform.position) <= range + 5f
                    && pack.CanAddItem(d.m_itemData, -1), out _);
                if (m_lootTarget == null) return false;
                m_lootSince = Time.time;
            }

            ItemDrop target = m_lootTarget;
            if (Time.time - m_lootSince > LootGiveUpSeconds)
            {
                Skip(target);
                return false;
            }
            SetStatus("picking up " + Localization.instance.Localize(target.m_itemData.m_shared.m_name));
            if (!MoveTo(target.transform.position, 1.3f, dt)) return true;
            StopMoving();
            if (TryPickup(target)) { m_lootTarget = null; m_lootScan = 0f; } // the next one at once
            return true;
        }

        private void Skip(ItemDrop d)
        {
            if (d != null && d.m_nview && d.m_nview.IsValid()) m_lootSkip[d.m_nview.GetZDO().m_uid] = Time.time + 60f;
            if (m_lootSkip.Count > 64) m_lootSkip.Clear();
            m_lootTarget = null;
        }
    }
}
