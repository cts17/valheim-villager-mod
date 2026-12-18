using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.15.0: followers come with you through portals and dungeon doors.
    ///
    /// Your game watches you. When a teleport starts (a portal, a dungeon door, anything that teleports you), it notes
    /// your followers within FollowThroughRange. When you arrive, it tells every game which followers those were:
    /// whoever runs each one moves it behind you, and the server moves the ones nobody has loaded any more, pack and all,
    /// the same way the call key (G) already does.
    ///
    /// Portals keep their rule: a follower carrying something that can't go through a portal (ore, metal, eggs...)
    /// stays where they are and waits, and you get a message naming the item. Dungeon doors have no such rule.
    /// </summary>
    internal static class Travel
    {
        public const string ThroughRpc = "VLG_Through";

        private static bool s_wasTeleporting;
        private static string s_pending = "";
        private static long s_pendingPlayer;

        /// <summary>0.17.1: leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_wasTeleporting = false;
            s_pending = "";
            s_pendingPlayer = 0L;
        }


        public static void Register()
        {
            ZRoutedRpc.instance.Register<long, string, Vector3, Vector3>(ThroughRpc, RPC_Through);
        }

        /// <summary>Every frame on your own game (from Plugin.Update).</summary>
        public static void Tick(Player p)
        {
            bool now = p.IsTeleporting();
            if (now && !s_wasTeleporting) Started(p);
            else if (!now && s_wasTeleporting) Arrived(p);
            s_wasTeleporting = now;
        }

        private static void Started(Player p)
        {
            s_pending = "";
            if (!VillagerConfig.FollowThroughPortals.Value) return;
            bool portal = p.m_distantTeleport;
            bool rules = portal && VillagerConfig.FollowersObeyPortalRules.Value && !PortalsTakeEverything();
            long me = p.GetPlayerID();
            float range = VillagerConfig.FollowThroughRange.Value;
            var ids = new StringBuilder();
            foreach (Villager v in Villager.Instances.ToList())
            {
                if (v == null || !v.IsValid || v.OwnerId != me || v.CurrentMode != Villager.Mode.Follow || v.IsDown) continue;
                if (Vector3.Distance(v.transform.position, p.transform.position) > range) continue;
                if (rules)
                {
                    string blocked = BlockedItem(v);
                    if (blocked != null)
                    {
                        v.RequestMode(p, Villager.Mode.Wait, true);
                        p.Message(MessageHud.MessageType.TopLeft, $"{v.VName} waits here: they carry {blocked}, which can't go through a portal");
                        continue;
                    }
                }
                ZDOID id = v.Zdo.m_uid;
                if (ids.Length > 0) ids.Append(';');
                ids.Append(id.UserID).Append(',').Append(id.ID);
            }
            s_pending = ids.ToString();
            s_pendingPlayer = me;
            if (s_pending.Length > 0) VLog.Info($"Teleport started ({(portal ? "portal" : "door")}): bringing {s_pending.Split(';').Length} follower(s)");
        }

        private static void Arrived(Player p)
        {
            if (s_pending.Length == 0 || ZRoutedRpc.instance == null) return;
            string ids = s_pending;
            s_pending = "";
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, ThroughRpc, s_pendingPlayer, ids,
                p.transform.position, p.transform.forward);
        }

        private static void RPC_Through(long sender, long playerId, string ids, Vector3 pos, Vector3 forward)
        {
            HashSet<ZDOID> set = Parse(ids);
            if (set.Count == 0) return;
            int n = 0;
            foreach (Villager v in Villager.Instances.ToList())
            {
                if (v == null || !v.IsValid || !v.IsRunHere) continue;
                if (!set.Remove(v.Zdo.m_uid)) continue;
                if (v.OwnerId != playerId || v.CurrentMode != Villager.Mode.Follow) continue;
                if (Vector3.Distance(v.transform.position, pos) < 6f) continue;
                v.m_pose.Release(false);
                v.StopMoving();
                v.TeleportTo(Villager.SpotInFront(pos, forward, Villager.FollowerSlot(v.Zdo.m_uid, playerId))); // 0.126.0: in front, not behind in the doorway
                n++;
            }
            if (Net.IsServer)
                foreach (ZDOID id in set)
                    if (Villager.MoveUnloadedFollower(id, playerId, pos, forward)) n++;
            if (n > 0) VLog.Info($"Moved {n} follower(s) through with their leader");
        }

        /// <summary>The first thing in the villager's pack or hands that a portal won't take, or null.</summary>
        private static string BlockedItem(Villager v)
        {
            foreach (Inventory inv in new[] { v.Pack, v.m_humanoid != null ? v.m_humanoid.GetInventory() : null })
            {
                if (inv == null) continue;
                foreach (ItemDrop.ItemData item in inv.GetAllItems())
                    if (item != null && item.m_shared != null && !item.m_shared.m_teleportable)
                        return Localization.instance.Localize(item.m_shared.m_name);
            }
            return null;
        }

        /// <summary>The world setting that lets everything through portals.</summary>
        private static bool PortalsTakeEverything()
        {
            return ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(GlobalKeys.TeleportAll);
        }

        private static HashSet<ZDOID> Parse(string ids)
        {
            var set = new HashSet<ZDOID>();
            if (string.IsNullOrEmpty(ids)) return set;
            foreach (string part in ids.Split(';'))
            {
                string[] two = part.Split(',');
                if (two.Length != 2) continue;
                if (long.TryParse(two[0], out long user) && uint.TryParse(two[1], out uint id)) set.Add(new ZDOID(user, id));
            }
            return set;
        }
    }
}
