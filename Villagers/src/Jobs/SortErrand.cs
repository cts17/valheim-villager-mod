using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Emptying the drop-off chests (Settlement/DropOff), for anyone with nothing to do: a few stacks at a time to the chests
    /// they belong in. Work that turns up waits until what's in their pack is put away; no more is fetched then.
    /// </summary>
    internal abstract partial class VillagerJob
    {
        private Container m_sortFrom, m_sortTo;
        private float m_sortLook, m_sortWait;

        /// <summary>False for someone who can't leave where they are.</summary>
        protected virtual bool Sorts => true;

        /// <summary>One trip after another while there's something to put away. True while busy.</summary>
        private bool SortTick(float dt)
        {
            if (!V.IsRunHere || !V.PackReady || TripOrders.Leaving(V)) return false;
            if (PutAway(dt)) return true;
            if (!Sorts || !ChestLabels.On) { DropSort(); return false; }
            if (m_sortFrom != null && (!ChestUtil.IsUsableChest(m_sortFrom) || !ChestLabels.IsDropOff(m_sortFrom))) DropSort();
            if (m_sortFrom == null)
            {
                if (Time.time < m_sortLook || Time.time < m_sortWait || V.PackNearlyFull()) return false;
                m_sortLook = Time.time + 5f;
                m_sortFrom = DropOff.Next(Here, V.transform.position, c => Free(c));
                if (m_sortFrom == null) return false;
                StopIdleLife();
            }
            Claims.Claim(V, m_sortFrom); // one at a time
            V.SetStatus("emptying the drop-off chest");
            Go g = GoTo(m_sortFrom, m_sortFrom.transform.position, 2f, dt);
            if (g == Go.GaveUp) { DropSort(); return false; }
            if (g != Go.Arrived) return true;
            V.StopMoving();
            DropOff.Plan plan = DropOff.PlanOf(m_sortFrom, Here);
            Container from = m_sortFrom;
            int took = DropOff.Collect(from, V, it => plan.Goes.Contains(it.m_shared.m_name)
                && DropOff.HomeFor(Here, it, from.transform.position, IsIgnored) != null); // one this villager can get to
            plan.Until = 0f; // looked at anew for the next trip
            DropSort();
            if (took == 0) { m_sortLook = Time.time + 20f; return false; }
            Progress();
            Here.StockChanged();
            return true;
        }

        private void DropSort()
        {
            if (m_sortFrom != null) Claims.Release(V);
            m_sortFrom = null;
        }

        /// <summary>What's in the pack from a drop-off chest goes to its place. True while busy.</summary>
        private bool PutAway(float dt)
        {
            if (Time.time < m_sortWait || !V.IsRunHere || !V.PackReady) return false;
            ItemDrop.ItemData first = null;
            foreach (ItemDrop.ItemData it in V.Pack.GetAllItems()) if (DropOff.Carried(it)) { first = it; break; }
            if (first == null) { m_sortTo = null; return false; }
            string id = Pickup.IdText(V);
            if (!DropOff.CarriedBy(first, id)) { DropOff.Unmark(first); return false; } // got it from someone else since: theirs
            Vector3 me = V.transform.position;
            if (!ChestUtil.IsUsableChest(m_sortTo) || (!ChestLabels.IsDropOff(m_sortTo) && !m_sortTo.GetInventory().CanAddItem(first)))
            {
                m_sortTo = DropOff.HomeFor(Here, first, me, IsIgnored)
                    // filled up meanwhile: back where it came from
                    ?? Here.Chests().FirstOrDefault(c => ChestLabels.IsDropOff(c) && !IsIgnored(c) && ChestUtil.IsUsableChest(c) && c.GetInventory().CanAddItem(first));
                if (m_sortTo == null)
                {
                    JobReport.Problem(V, $"no chest with room for {Loc.Of(first.m_shared.m_name)} from the drop-off chest (tries again in 20 s)");
                    m_sortWait = Time.time + 20f;
                    return false;
                }
                StopIdleLife();
            }
            Container to = m_sortTo;
            V.SetStatus($"putting away {Loc.Of(first.m_shared.m_name)}");
            Go g = GoTo(to, to.transform.position, 2f, dt);
            if (g == Go.GaveUp) { m_sortTo = null; return true; } // left alone from now on: another
            if (g != Go.Arrived) return true;
            V.StopMoving();
            // the rest of what they carry too, as far as it belongs here
            var here = V.Pack.GetAllItems().Where(it => DropOff.CarriedBy(it, id)
                && (it.m_shared.m_name == first.m_shared.m_name || DropOff.HomeFor(Here, it, me, IsIgnored) == to)).ToList();
            foreach (ItemDrop.ItemData it in here) if (it.m_equipped) V.m_humanoid.UnequipItem(it, false); // drawn in a fight
            int put = ChestUtil.Deposit(to, V.Pack, it => here.Contains(it));
            m_sortTo = null;
            bool back = ChestLabels.IsDropOff(to);
            if (put <= 0) { m_sortWait = Time.time + 5f; return false; }
            m_sortLook = back ? Time.time + 60f : 0f; // the next trip at once, unless this one came to nothing
            Here.StockChanged();
            Progress();
            if (!V.Pack.GetAllItems().Any(DropOff.Carried)) WorkLog.Add(V, "#errand", 1);
            return true;
        }
    }
}
