using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.28.0: which recipes a villager's owner has learned, so the Blacksmith only makes or upgrades what that player could.
    /// The game keeps a player's known recipes (item names) on their own game only, so each game writes its player's list to
    /// its own player object every 30 s when it changed; any game can then read it while that player is in the world.
    /// A player who isn't in the world is remembered from the last list seen; a player never seen knows nothing.
    /// </summary>
    internal static class KnownRecipes
    {
        private static readonly int K_Known = "vlg_known".GetStableHashCode();
        private static float s_nextPublish;
        private static int s_publishedCount = -1;
        private static readonly Dictionary<long, HashSet<string>> s_byOwner = new Dictionary<long, HashSet<string>>();
        private static readonly Dictionary<long, int> s_seenHash = new Dictionary<long, int>();
        private static float s_nextScan;

        internal static void ResetWorld()
        {
            s_nextPublish = 0f;
            s_publishedCount = -1;
            s_byOwner.Clear();
            s_seenHash.Clear();
            s_nextScan = 0f;
        }

        /// <summary>Called every frame: write the local player's list when it changed.</summary>
        internal static void Tick()
        {
            if (Time.time < s_nextPublish) return;
            s_nextPublish = Time.time + 30f;
            Player p = Player.m_localPlayer;
            if (p == null || p.m_nview == null || !p.m_nview.IsValid() || !p.m_nview.IsOwner()) return;
            HashSet<string> known = p.m_knownRecipes;
            if (known == null || known.Count == s_publishedCount) return;
            s_publishedCount = known.Count;
            p.m_nview.GetZDO().Set(K_Known, string.Join("|", known));
        }

        /// <summary>True when the player with this id has learned the recipe that makes this item.</summary>
        internal static bool Knows(long ownerId, Recipe r)
        {
            if (!VillagerConfig.OnlyKnownRecipes.Value || r == null || !r.m_item) return true;
            string name = r.m_item.m_itemData.m_shared.m_name;
            Player local = Player.m_localPlayer;
            if (local != null && local.GetPlayerID() == ownerId) return local.m_knownRecipes != null && local.m_knownRecipes.Contains(name);
            Refresh();
            return s_byOwner.TryGetValue(ownerId, out HashSet<string> set) && set.Contains(name);
        }

        /// <summary>Reads the lists of the players in the world, at most every 10 s.</summary>
        private static void Refresh()
        {
            if (Time.time < s_nextScan) return;
            s_nextScan = Time.time + 10f;
            foreach (Player p in Player.GetAllPlayers())
            {
                if (p == null || p.m_nview == null || !p.m_nview.IsValid()) continue;
                Read(p.GetPlayerID(), p.m_nview.GetZDO());
            }
            // On a dedicated server the players aren't loaded as objects, but their character data is.
            if (ZNet.instance != null && ZDOMan.instance != null)
            {
                foreach (ZNetPeer peer in ZNet.instance.GetPeers())
                {
                    if (peer == null || peer.m_characterID.IsNone()) continue;
                    ZDO z = ZDOMan.instance.GetZDO(peer.m_characterID);
                    if (z != null) Read(z.GetLong(ZDOVars.s_playerID, 0L), z);
                }
            }
        }

        private static void Read(long id, ZDO z)
        {
            if (id == 0L || z == null) return;
            string s = z.GetString(K_Known, "");
            if (s.Length == 0) return;
            int h = s.GetHashCode();
            if (s_seenHash.TryGetValue(id, out int old) && old == h) return;
            s_seenHash[id] = h;
            s_byOwner[id] = new HashSet<string>(s.Split('|'));
        }
    }
}
