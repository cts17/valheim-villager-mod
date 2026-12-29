using UnityEngine;

namespace Villagers
{
    // part of Villager: called into your party from anywhere (Party), on the game that runs them.
    public partial class Villager
    {
        /// <summary>When they came straight from work (server ticks): on the next errands in a settlement they first put away what a portal won't take.</summary>
        private static readonly int K_FromWorkAt = "vlg_fromwork_at".GetStableHashCode();
        private const float FromWorkSeconds = 600f;
        private const int StowTries = 4;

        private Container m_stowChest;
        private int m_stowTried;

        /// <summary>Joins your party (or comes back to you) and is at that spot at once, awake and out of whatever they were at.</summary>
        internal void JoinPartyHere(Vector3 to)
        {
            if (!m_nview.IsOwner() || IsDown || PackOpen || Expedition.IsAway(this)) return;
            bool joins = CurrentMode != Mode.Follow, worked = CurrentMode == Mode.Work;
            bool here = Vector3.Distance(transform.position, to) <= 1.5f;
            m_pose.Release(here); // up from a bed or chair on the spot, or standing where they land
            StopMoving();
            Zdo.Set(Orders.K_AttackAt, 0L); // no longer after what you pointed at over there
            if (joins)
            {
                m_combat?.Reset();
                RPC_SetMode(0L, (int)Mode.Follow, Vector3.zero);
                if (worked) Zdo.Set(K_FromWorkAt, Orders.Now);
            }
            // a moment at your side first; then, in a settlement, they see to their gear as on any town visit
            EndTown(false);
            m_townSeen = null;
            m_townOff = null;
            CalledAt = Time.time;
            if (!here) Land(to);
            m_combat?.Nudge();
            if (joins) Reactions.Order(this, Mode.Follow);
        }

        /// <summary>The same for one nobody has loaded.</summary>
        internal static void JoinPartyUnloaded(ZDO z, Vector3 to)
        {
            if (z == null || !z.IsValid() || z.GetLong(KnockOut.K_DownAt, 0L) != 0L) return;
            if (z.GetInt(Expedition.K_State, Expedition.Home) == Expedition.Away) return;
            if (z.GetInt(K_Mode, 0) == (int)Mode.Wild) return;
            MoveZdo(z, to);
            if (z.GetInt(K_Mode, 0) == (int)Mode.Work) z.Set(K_FromWorkAt, Orders.Now);
            z.Set(K_Mode, (int)Mode.Follow);
            z.Set(LeftBehind.K_Held, 0);
            z.Set(K_Status, ""); // what they were busy with at work
            Expedition.ClearCrew(z);
        }

        /// <summary>
        /// Put down somewhere this game may not have loaded, pack and all: it drops them in a moment then, so where they are
        /// goes into the save data now.
        /// </summary>
        private void Land(Vector3 to)
        {
            bool near = ZNetScene.instance != null && ZNetScene.instance.IsAreaReady(to);
            TeleportTo(to);
            if (!near) Zdo.SetPosition(to);
            // its pack goes too, also when another game ran it (TeleportTo only moves a pack run here)
            ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(Zdo, K_Pack));
            if (pack == null || (near && pack.IsOwner())) return;
            pack.SetOwner(Net.MyUid);
            pack.SetPosition(to + Vector3.up);
            if (m_packObj != null && m_packObj.IsValid) m_packObj.transform.position = to + Vector3.up;
        }

        /// <summary>
        /// Getting ready, straight from work: ore and the like into the settlement's chests, or they'd be left standing at
        /// the first portal. True while at it.
        /// </summary>
        private bool StowTick(Vector3 center, float radius, float dt)
        {
            if (Orders.SecondsSince(Zdo.GetLong(K_FromWorkAt, 0L)) > FromWorkSeconds) return false;
            bool Heavy(ItemDrop.ItemData it) => it?.m_shared != null && !it.m_shared.m_teleportable;
            if (m_stowChest == null)
            {
                bool rules = VillagerConfig.FollowersObeyPortalRules.Value && !Travel.PortalsTakeEverything();
                if (rules && m_stowTried++ < StowTries) m_stowChest = ChestUtil.FindChestWithRoom(center, radius, Pack, Heavy, transform.position);
                m_readySpot = null;
                m_readyLooked = false;
                if (m_stowChest == null) { Zdo.Set(K_FromWorkAt, 0L); return false; } // nothing (more) to put away, or no room for it
            }
            if (!ChestUtil.IsUsableChest(m_stowChest)) { m_stowChest = null; return true; }
            SetStatus("getting ready: putting away what a portal won't take");
            if (!ChestWalk.Reach(this, m_stowChest, ref m_readySpot, ref m_readyLooked, dt)) return true;
            StopMoving();
            ChestUtil.Deposit(m_stowChest, Pack, Heavy);
            m_stowChest = null;
            return true;
        }
    }
}
