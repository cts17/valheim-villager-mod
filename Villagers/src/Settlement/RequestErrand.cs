using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A villager collects what they asked for themselves. Workers only put what they make into chests; a villager
    /// with an open request (a tool or armor, a meal or a food for a quick slot, a mead) walks to a chest holding something
    /// that fills it (the Blacksmith's, Tavern's or Apothecary's chests first, then any settlement chest), takes it and puts it
    /// on. A stronger armory piece swapped in: the old one is left in that same chest, marked for the smith to recycle.
    /// Gear set aside for them in the pickup chest is collected by the PickupErrand, as before.
    /// </summary>
    internal class RequestErrand
    {
        private readonly Villager m_v;
        private Container m_chest;
        private VillagerRequest m_req;
        private float m_next, m_since;
        private Vector3? m_spot;
        private bool m_looked;

        public RequestErrand(Villager v) { m_v = v; }

        private static RoleSign.Role RoleFor(RequestKind k) =>
            k == RequestKind.Gear ? RoleSign.Role.Blacksmith : k == RequestKind.Food ? RoleSign.Role.Tavern : RoleSign.Role.Apothecary;

        private static int Take(RequestKind k) => k == RequestKind.Gear ? 1 : k == RequestKind.Food ? 3 : 2;

        /// <summary>True while busy with it.</summary>
        public bool Tick(float dt)
        {
            if (m_chest == null && Time.time < m_next) return false;
            if (!VillagerConfig.VillagerRequests.Value || !m_v.PackReady || !m_v.IsRunHere) return false;
            if (m_chest == null)
            {
                m_next = Time.time + 10f;
                if (!Find()) return false;
                m_since = Time.time;
            }
            if (!ChestUtil.IsUsableChest(m_chest) || Time.time - m_since > 60f || !Requests.StillWants(m_req))
            {
                m_chest = null;
                m_next = Time.time + 15f;
                return false;
            }

            m_v.SetStatus($"fetching {m_req.Label} from a chest");
            if (!ChestWalk.Reach(m_v, m_chest, ref m_spot, ref m_looked, dt)) return true;
            m_v.StopMoving();
            VillagerRequest req = m_req;
            int n = ChestUtil.Take(m_chest, m_v.Pack, req.Matches, req.What.StartsWith("ammo:")
                ? Mathf.Max(1, VillagerConfig.ArcherArrows.Value - m_v.AmmoCount(req.What.Substring(5))) : Take(req.Kind)); // a quiverful
            if (n > 0)
            {
                m_v.SetStatus($"got {req.Label}");
                if (req.Kind == RequestKind.Gear)
                {
                    m_v.EquipBest();
                    Armory.LeaveSpares(m_v, m_chest); // the piece it replaces stays here for the smith
                }
            }
            m_chest = null;
            m_next = Time.time + (n > 0 ? 2f : 20f);
            return n > 0;
        }

        /// <summary>The first of their requests that a chest can fill, and that chest.</summary>
        private bool Find()
        {
            List<VillagerRequest> mine = Requests.Of(m_v);
            if (mine.Count == 0) return false;
            Settlement s = Settlement.For(m_v.Center, m_v.Radius);
            foreach (VillagerRequest r in mine.OrderByDescending(x => x.Urgency))
            {
                if (r.What.StartsWith("upgrade:")) continue; // the Blacksmith fits those in person
                if (r.What == "food" && m_v.m_food.HasTable) continue; // the dining tables are for that (FoodErrand)
                Vector3 me = m_v.transform.position;
                Container best = null;
                float bd = float.MaxValue;
                foreach (Container c in s.ChestsIn(RoleFor(r.Kind)))
                {
                    if (!ChestUtil.IsUsableChest(c) || !c.GetInventory().GetAllItems().Any(it => !Pickup.Reserved(it) && r.Matches(it) && StockControl.MayUse(s, it))) continue;
                    float d = Vector3.Distance(c.transform.position, me);
                    if (d < bd) { bd = d; best = c; }
                }
                if (best == null) best = ChestUtil.FindChestWith(m_v.Center, m_v.Radius, r.Matches, me);
                if (best == null) continue;
                m_req = r;
                m_chest = best;
                m_spot = null;
                m_looked = false;
                return true;
            }
            return false;
        }
    }
}
