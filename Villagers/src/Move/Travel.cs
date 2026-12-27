using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Followers come with you through portals and dungeon doors.
    ///
    /// Your game watches you. When a teleport starts (a portal, a dungeon door, anything that teleports you), it notes
    /// your followers within FollowThroughRange. When you arrive, it tells every game which followers those were:
    /// whoever runs each one moves it behind you, and the server moves the ones nobody has loaded any more, pack and all,
    /// the same way the call key already does.
    ///
    /// Portals keep their rule: a follower carrying something that can't go through a portal (ore, metal, eggs...)
    /// stays where they are and waits, and you get a message naming the item (LeftBehind). Dungeon doors have no such rule.
    /// </summary>
    internal static class Travel
    {
        public const string ThroughRpc = "VLG_Through";

        private static bool s_wasTeleporting;
        private static string s_pending = "";
        private static long s_pendingPlayer;

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_wasTeleporting = false;
            s_pending = "";
            s_pendingPlayer = 0L;
            ForgetHeld();
        }


        public static void Register()
        {
            ZRoutedRpc.instance.Register<long, string, Vector3, Vector3>(ThroughRpc, RPC_Through);
        }

        /// <summary>Every frame on your own game (from Plugin.Update).</summary>
        public static void Tick(Player p)
        {
            bool now = p.IsTeleporting(), was = s_wasTeleporting;
            s_wasTeleporting = now; // first, so an error below isn't met again every frame
            if (now && !was) Started(p);
            else if (!now && was) Arrived(p);
        }

        private static void Started(Player p)
        {
            s_pending = "";
            ForgetHeld();
            if (!VillagerConfig.FollowThroughPortals.Value) return;
            bool portal = p.m_distantTeleport;
            bool rules = portal && VillagerConfig.FollowersObeyPortalRules.Value && !PortalsTakeEverything();
            long me = p.GetPlayerID();
            float range = VillagerConfig.FollowThroughRange.Value;
            if (DungeonWays.Inside(p.transform.position)) range = Mathf.Max(range, 60f); // out of a dungeon: they wait on its main floor
            // through a portal out of a settlement: your companions come from anywhere in it (the Tavern, a chest, a forge)
            SettlementBanner town = portal && VillagerConfig.TownVisits.Value ? SettlementBanner.FindCovering(p.transform.position) : null;
            var ids = new StringBuilder();
            foreach (Villager v in Villager.Instances.ToList())
            {
                if (v == null || !v.IsValid || v.OwnerId != me || v.CurrentMode != Villager.Mode.Follow || v.IsDown) continue;
                if (Vector3.Distance(v.transform.position, p.transform.position) > range
                    && !Villager.InTownArea(town, v.transform.position, 15f)) continue;
                if (rules)
                {
                    string blocked = BlockedItem(v);
                    if (blocked != null)
                    {
                        v.m_nview.InvokeRPC(LeftBehind.HeldRpc);
                        s_heldIds.Add(v.Zdo.m_uid); s_heldNames.Add(v.VName); s_heldItems.Add(blocked);
                        continue;
                    }
                }
                ZDOID id = v.Zdo.m_uid;
                if (ids.Length > 0) ids.Append(';');
                ids.Append(id.UserID).Append(',').Append(id.ID);
            }
            s_pending = ids.ToString();
            s_pendingPlayer = me;
        }

        // stopped by what they carry, told once you've arrived
        private static readonly List<ZDOID> s_heldIds = new List<ZDOID>();
        private static readonly List<string> s_heldNames = new List<string>(), s_heldItems = new List<string>();

        private static void ForgetHeld() { s_heldIds.Clear(); s_heldNames.Clear(); s_heldItems.Clear(); }

        private static void Arrived(Player p)
        {
            if (s_heldIds.Count > 0) { LeftBehind.AtPortal(p, s_heldIds, s_heldNames, s_heldItems); ForgetHeld(); }
            if (s_pending.Length == 0 || ZRoutedRpc.instance == null) return;
            string ids = s_pending;
            s_pending = "";
            Vector3 pos = p.transform.position, forward = p.transform.forward;
            // into a dungeon: straight to its main floor, past the entrance room
            if (DungeonWays.Inside(pos)) DungeonFloor.LookSoon(); // its rooms may still be loading
            if (DungeonFloor.Landing(pos, out Vector3 floor, out Vector3 on)) { pos = floor; forward = on; }
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, ThroughRpc, s_pendingPlayer, ids, pos, forward);
        }

        private static void RPC_Through(long sender, long playerId, string ids, Vector3 pos, Vector3 forward)
        {
            if (!Net.SentBy(sender, playerId)) return; // only your own game moves your followers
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
                v.TeleportTo(Villager.SpotInFront(pos, forward, Villager.FollowerSlot(v.Zdo.m_uid, playerId))); // in front, not behind in the doorway
                n++;
            }
            if (Net.IsServer)
                foreach (ZDOID id in set)
                    if (Villager.MoveUnloadedFollower(id, playerId, pos, forward)) n++;
        }

        /// <summary>The first thing in the villager's pack or hands that a portal won't take, or null.</summary>
        internal static string BlockedItem(Villager v)
        {
            // the pack's real things (v.Pack is an empty stand-in while another game runs the pack or it's open)
            Inventory pack = v.PackToRead;
            if (pack == null) return "a pack that isn't here yet"; // can't see what's in it: it waits, to be safe
            foreach (Inventory inv in new[] { pack, v.m_humanoid != null ? v.m_humanoid.GetInventory() : null })
            {
                string blocked = BlockedIn(inv);
                if (blocked != null) return Localization.instance.Localize(blocked);
            }
            return null;
        }

        /// <summary>The first thing in it that a portal won't take, by the game's own word for it ("$item_copperore"), or null.</summary>
        internal static string BlockedIn(Inventory inv)
        {
            if (inv == null) return null;
            foreach (ItemDrop.ItemData item in inv.GetAllItems())
                if (item != null && item.m_shared != null && !item.m_shared.m_teleportable) return item.m_shared.m_name;
            return null;
        }

        /// <summary>The world setting that lets everything through portals.</summary>
        internal static bool PortalsTakeEverything()
        {
            return ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(GlobalKeys.TeleportAll);
        }

        internal static HashSet<ZDOID> Parse(string ids)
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
