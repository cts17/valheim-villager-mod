using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Emptying the settlement's beehives and birds' nests, for the herder and the gatherer. To the game a nest is a beehive
    /// that gives feathers. What comes out falls beside it, so they pick it up and store it like anything else.
    /// </summary>
    internal abstract partial class VillagerJob
    {
        private Beehive m_hive;
        private float m_hiveScan, m_hiveGoodsAt = -1f;
        private readonly HashSet<string> m_hiveGoods = new HashSet<string>();

        /// <summary>Something a hive or nest of this settlement gives.</summary>
        protected bool HiveGood(string prefab)
        {
            if (Time.time >= m_hiveGoodsAt)
            {
                m_hiveGoodsAt = Time.time + 10f;
                m_hiveGoods.Clear();
                foreach (Beehive h in Here.PiecesWith<Beehive>()) if (h && h.m_honeyItem) m_hiveGoods.Add(h.m_honeyItem.gameObject.name);
            }
            return m_hiveGoods.Contains(prefab);
        }

        private bool HiveReady(Beehive h) =>
            h && h.m_honeyItem && HiveRules.Ready(h.GetHoneyLevel(), h.m_maxHoney) && Free(h)
            && !Unwanted(h.m_honeyItem.gameObject.name) && WardIsLove.MayTake(V, h.transform.position);

        /// <summary>Goes to the nearest hive or nest that's worth it. False when there is none.</summary>
        protected bool HandleHives(float dt)
        {
            if (!Tree.Has(V, "bees")) return false;
            if (!HiveReady(m_hive))
            {
                m_hive = null;
                if (V.PackNearlyFull() || Time.time < m_hiveScan || !TakeSearch()) return false;
                m_hiveScan = Time.time + Perf.Wait(10f);
                float best = float.MaxValue;
                foreach (Beehive h in Here.PiecesWith<Beehive>())
                {
                    if (!HiveReady(h)) continue;
                    float d = (h.transform.position - V.transform.position).sqrMagnitude;
                    if (d < best) { best = d; m_hive = h; }
                }
                if (m_hive == null) return false;
                Claims.Claim(V, m_hive);
                Progress();
            }

            V.SetStatus("collecting from the " + Loc.Of(m_hive.m_name));
            // its near side: hives are solid, so the middle can't be reached
            Vector3 at = m_hive.m_collider ? m_hive.m_collider.ClosestPointOnBounds(V.transform.position) : m_hive.transform.position;
            Go g = GoTo(m_hive, at, 1.8f, dt);
            if (g == Go.Moving) return true;
            if (g == Go.Arrived)
            {
                m_hive.Extract();
                Ignore(m_hive, 30f); // until whoever runs it has emptied it
                m_pickScan = 0f;     // and pick up what fell
                Progress();
            }
            m_hive = null;
            Claims.Release(V);
            return true;
        }
    }
}
