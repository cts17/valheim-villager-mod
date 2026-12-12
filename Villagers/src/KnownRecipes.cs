using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.28.0: which recipes a villager's owner has learned, so the Blacksmith only makes or upgrades what that player could.
    /// The game keeps a player's known recipes (item names) on their own game only.
    ///
    /// 0.40.0: up to 0.39.0 each game wrote its player's whole list onto the player object. The game resends everything on a
    /// player object to everyone whenever the player moves, so a long list (10 KB or more late in the game) took up the
    /// network budget and could cause lag in multiplayer. Now:
    /// - each game sends its player's list to every game once, by message, when it changes (checked every 30 s);
    /// - a game that needs a list it doesn't have (a player who joined later) asks for it, at most every 30 s per player,
    ///   and that player's game answers just that game;
    /// - the old saved list on the player object is cleared once, so it stops being sent.
    /// A player who isn't in the world is remembered from the last list received; a player never heard from knows nothing.
    /// </summary>
    internal static class KnownRecipes
    {
        private const string ListRpc = "VLG_KnownList";
        private const string AskRpc = "VLG_KnownAsk";
        private static readonly int K_Known = "vlg_known".GetStableHashCode(); // 0.28.0 to 0.39.0: cleared once, no longer written
        private static float s_nextPublish;
        private static int s_publishedCount = -1;
        private static bool s_clearedOld;
        private static readonly Dictionary<long, HashSet<string>> s_byOwner = new Dictionary<long, HashSet<string>>();
        private static readonly Dictionary<long, float> s_askedAt = new Dictionary<long, float>();

        internal static void Register()
        {
            ZRoutedRpc.instance.Register<long, string>(ListRpc, RPC_List);
            ZRoutedRpc.instance.Register<long>(AskRpc, RPC_Ask);
        }

        internal static void ResetWorld()
        {
            s_nextPublish = 0f;
            s_publishedCount = -1;
            s_clearedOld = false;
            s_byOwner.Clear();
            s_askedAt.Clear();
        }

        private static Player Local()
        {
            Player p = Player.m_localPlayer;
            return p != null && p.m_nview != null && p.m_nview.IsValid() && p.m_nview.IsOwner() ? p : null;
        }

        /// <summary>Called every frame: sends the local player's list to everyone when it changed.</summary>
        internal static void Tick()
        {
            if (Time.time < s_nextPublish) return;
            s_nextPublish = Time.time + 30f;
            Player p = Local();
            if (p == null || ZRoutedRpc.instance == null) return;
            if (!s_clearedOld)
            {
                s_clearedOld = true;
                ZDO z = p.m_nview.GetZDO();
                if (z.GetString(K_Known, "").Length > 0) z.Set(K_Known, ""); // stop resending the old list
            }
            HashSet<string> known = p.m_knownRecipes;
            if (known == null || known.Count == s_publishedCount) return;
            s_publishedCount = known.Count;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, ListRpc, p.GetPlayerID(), string.Join("|", known));
        }

        private static void RPC_List(long sender, long playerId, string list)
        {
            if (playerId == 0L || list == null) return;
            Player local = Player.m_localPlayer;
            if (local != null && local.GetPlayerID() == playerId) return; // our own: read straight from the game
            s_byOwner[playerId] = new HashSet<string>(list.Split('|'));
        }

        /// <summary>Someone needs this player's list: the game that plays them answers the asker.</summary>
        private static void RPC_Ask(long sender, long playerId)
        {
            Player p = Local();
            if (p == null || p.GetPlayerID() != playerId || p.m_knownRecipes == null) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, ListRpc, playerId, string.Join("|", p.m_knownRecipes));
        }

        /// <summary>True when the player with this id has learned the recipe that makes this item.</summary>
        internal static bool Knows(long ownerId, Recipe r)
        {
            if (!VillagerConfig.OnlyKnownRecipes.Value || r == null || !r.m_item) return true;
            string name = r.m_item.m_itemData.m_shared.m_name;
            Player local = Player.m_localPlayer;
            if (local != null && local.GetPlayerID() == ownerId) return local.m_knownRecipes != null && local.m_knownRecipes.Contains(name);
            if (s_byOwner.TryGetValue(ownerId, out HashSet<string> set)) return set.Contains(name);
            Ask(ownerId);
            return false;
        }

        private static void Ask(long ownerId)
        {
            if (ownerId == 0L || ZRoutedRpc.instance == null) return;
            if (s_askedAt.TryGetValue(ownerId, out float at) && Time.time - at < 30f) return;
            s_askedAt[ownerId] = Time.time;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, AskRpc, ownerId);
        }
    }
}
