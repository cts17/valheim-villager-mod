using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    public partial class Villager
    {
        // ---------- 0.124.4: followers repair their gear at a station you pass ----------

        /// <summary>How near a workbench or forge a follower has to be (and you to it) for it to repair its gear.</summary>
        private const float RepairNear = 10f;
        private float m_repairCheckAt;

        /// <summary>
        /// A follower out of a fight, within 10 m of a workbench, forge or other station that can repair, with you nearby:
        /// everything in its pack (worn gear included) that station can repair is mended, for free, as a player's would be.
        /// Checked every 3 s; it doesn't stop to walk there, it just mends what it can as you pass. Tells you what it did.
        /// </summary>
        internal void FollowerRepairTick()
        {
            if (Time.time < m_repairCheckAt) return;
            m_repairCheckAt = Time.time + Perf.Wait(3f);
            if (!IsRunHere || !PackReady || IsDown || (m_combat != null && m_combat.Target != null)) return;
            try
            {
                Inventory pack = Pack;
                bool worn = false;
                foreach (ItemDrop.ItemData it in pack.GetAllItems())
                    if (RepairUtil.NeedsRepair(it)) { worn = true; break; }
                if (!worn) return;

                Vector3 me = transform.position;
                List<CraftingStation> stations = RepairUtil.StationsIn(me, RepairNear);
                stations.RemoveAll(s => s == null || !s.m_canRepair);
                if (stations.Count == 0) return;
                Player owner = null;
                foreach (Player p in Player.GetAllPlayers())
                    if (p && p.GetPlayerID() == OwnerId) { owner = p; break; }
                if (owner == null || Vector3.Distance(owner.transform.position, me) > RepairNear + 5f) return;

                int n = 0;
                var used = new HashSet<CraftingStation>();
                foreach (ItemDrop.ItemData it in pack.GetAllItems())
                {
                    if (!RepairUtil.CanRepair(it, stations)) continue;
                    it.m_durability = it.GetMaxDurability();
                    n++;
                    foreach (CraftingStation s in stations)
                        if (RepairUtil.CanRepair(it, new List<CraftingStation> { s })) { used.Add(s); break; }
                }
                if (n == 0) return;
                pack.Changed();
                foreach (CraftingStation s in used)
                    s.m_repairItemDoneEffects.Create(s.transform.position, Quaternion.identity);
                string where = used.Count == 1 ? Loc.Of(First(used).m_name) : "the stations";
                if (VLog.On) VLog.Job(this, "gear", $"repaired {n} item(s) at {where}");
                Player local = Player.m_localPlayer;
                if (local != null && IsMine(local) && Vector3.Distance(local.transform.position, me) < 30f)
                    local.Message(MessageHud.MessageType.TopLeft, $"{VName} repaired {n} item{(n == 1 ? "" : "s")} at {where}");
            }
            catch (System.Exception e) { VLog.Once("follower-repair", "Villagers: a follower's repair failed: " + e.Message); }
        }

        private static CraftingStation First(HashSet<CraftingStation> set)
        {
            foreach (CraftingStation s in set) return s;
            return null;
        }
    }
}
