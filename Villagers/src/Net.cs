using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Who runs what, and the small messages between your PC and the server.
    /// "Run" means owning the object's ZDO: the owner's game moves it and saves it.
    /// </summary>
    internal static class Net
    {
        public const string NewsRpc = "VLG_News";

        private static bool? s_serverbound;

        public static bool IsServer => ZNet.instance != null && ZNet.instance.IsServer();
        public static long MyUid => ZDOMan.GetSessionID();

        /// <summary>The server's id as this game sees it (its own id when this game is the server).</summary>
        public static long ServerUid => ZRoutedRpc.instance != null ? ZRoutedRpc.instance.GetServerPeerID() : 0L;

        /// <summary>True when Serverbound (or a mod with that name) is loaded in this game.</summary>
        public static bool ServerboundLoaded
        {
            get
            {
                if (s_serverbound == null)
                {
                    s_serverbound = Chainloader.PluginInfos.Values.Any(i =>
                        i?.Metadata != null &&
                        ((i.Metadata.GUID ?? "").ToLowerInvariant().Contains("serverbound") ||
                         (i.Metadata.Name ?? "").ToLowerInvariant().Contains("serverbound")));
                    Plugin.Log.LogInfo(s_serverbound.Value ? "Serverbound found" : "Serverbound not found");
                }
                return s_serverbound.Value;
            }
        }

        /// <summary>
        /// True on the server when it can run villagers itself: always on a local world (the host plays there),
        /// and on a dedicated server when Serverbound is there (config ServerRunsVillagers can force On or Off).
        /// A dedicated server without such a mod doesn't run creatures at all.
        /// </summary>
        public static bool ServerCanRun
        {
            get
            {
                if (!IsServer) return false;
                if (!ZNet.instance.IsDedicated()) return true;
                switch (VillagerConfig.ServerCanRun.Value)
                {
                    case VillagerConfig.ServerRunMode.On: return true;
                    case VillagerConfig.ServerRunMode.Off: return false;
                    default: return ServerboundLoaded;
                }
            }
        }

        /// <summary>The player name of a game id (session id), from the player list every game has.</summary>
        public static string PeerName(long uid)
        {
            if (ZNet.instance != null)
            {
                foreach (ZNet.PlayerInfo info in ZNet.instance.GetPlayerList())
                    if (info.m_characterID.UserID == uid) return info.m_name;
                ZNetPeer peer = ZNet.instance.GetPeer(uid);
                if (peer != null && !string.IsNullOrEmpty(peer.m_playerName)) return peer.m_playerName;
            }
            return "a player";
        }

        /// <summary>Plain words for who runs an object, for the debug command and the log.</summary>
        public static string RunnerLabel(long owner)
        {
            if (owner == 0L) return "nobody (not loaded)";
            if (owner == MyUid) return IsServer ? (ZNet.instance.IsDedicated() ? "the server" : "this game (the host)") : "this PC";
            if (owner == ServerUid) return "the server";
            return PeerName(owner) + "'s PC";
        }

        // ---------- messages back to a player ----------

        /// <summary>Shows a message to one player, wherever this code runs (server or a PC).</summary>
        public static void Tell(long playerId, string text, bool center = false)
        {
            if (ZRoutedRpc.instance == null || playerId == 0L) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, NewsRpc, playerId, text, center ? 1 : 0);
        }

        public static void RegisterRpcs()
        {
            ZRoutedRpc.instance.Register<long, string, int>(NewsRpc, RPC_News);
        }

        private static void RPC_News(long sender, long playerId, string text, int center)
        {
            Player p = Player.m_localPlayer;
            if (p == null || p.GetPlayerID() != playerId) return;
            p.Message(center == 1 ? MessageHud.MessageType.Center : MessageHud.MessageType.TopLeft, text);
        }
    }

    /// <summary>Finds players by id without a screen: works on the server and on a PC.</summary>
    internal static class Players
    {
        public static bool TryFind(long playerId, out Vector3 pos)
        {
            foreach (Player p in Player.GetAllPlayers())
                if (p && p.GetPlayerID() == playerId) { pos = p.transform.position; return true; }

            if (ZNet.instance != null && ZDOMan.instance != null)
                foreach (ZNetPeer peer in ZNet.instance.GetPeers())
                {
                    ZDO z = ZDOMan.instance.GetZDO(peer.m_characterID);
                    if (z != null && z.GetLong("playerID", 0L) == playerId) { pos = z.GetPosition(); return true; }
                }
            pos = Vector3.zero;
            return false;
        }

        public static IEnumerable<Vector3> Positions()
        {
            foreach (Player p in Player.GetAllPlayers())
                if (p) yield return p.transform.position;
            if (ZNet.instance == null || ZDOMan.instance == null) yield break;
            foreach (ZNetPeer peer in ZNet.instance.GetPeers())
            {
                ZDO z = ZDOMan.instance.GetZDO(peer.m_characterID);
                if (z != null) yield return z.GetPosition();
            }
        }

        /// <summary>0.27.0: a plain loop (no iterator or lambda), since the brain asks this often.</summary>
        public static bool AnyWithin(Vector3 point, float range)
        {
            float r2 = range * range;
            foreach (Player p in Player.GetAllPlayers())
                if (p && (p.transform.position - point).sqrMagnitude <= r2) return true;
            if (ZNet.instance == null || ZDOMan.instance == null) return false;
            foreach (ZNetPeer peer in ZNet.instance.GetPeers())
            {
                ZDO z = ZDOMan.instance.GetZDO(peer.m_characterID);
                if (z != null && (z.GetPosition() - point).sqrMagnitude <= r2) return true;
            }
            return false;
        }
    }

    /// <summary>Stores a link to another object in a ZDO as two numbers.</summary>
    internal static class ZdoLinks
    {
        // 0.27.0: the two keys' numbers are worked out once per link name, not on every read.
        private static readonly Dictionary<string, KeyValuePair<int, int>> s_keys = new Dictionary<string, KeyValuePair<int, int>>();

        private static KeyValuePair<int, int> Keys(string key)
        {
            if (!s_keys.TryGetValue(key, out KeyValuePair<int, int> k))
            {
                k = new KeyValuePair<int, int>((key + "_u").GetStableHashCode(), (key + "_i").GetStableHashCode());
                s_keys[key] = k;
            }
            return k;
        }

        public static ZDOID Get(ZDO z, string key)
        {
            KeyValuePair<int, int> k = Keys(key);
            long user = z.GetLong(k.Key, 0L);
            long id = z.GetLong(k.Value, 0L);
            return user == 0L && id == 0L ? ZDOID.None : new ZDOID(user, (uint)id);
        }

        public static void Set(ZDO z, string key, ZDOID value)
        {
            KeyValuePair<int, int> k = Keys(key);
            z.Set(k.Key, value.UserID);
            z.Set(k.Value, (long)value.ID);
        }

        public static void Clear(ZDO z, string key)
        {
            KeyValuePair<int, int> k = Keys(key);
            z.Set(k.Key, 0L);
            z.Set(k.Value, 0L);
        }
    }

    /// <summary>
    /// Lists every saved object of one prefab, a little each frame, without needing them loaded.
    /// Only the server has every object, so only the server uses this.
    /// </summary>
    internal class ZdoScan
    {
        private readonly string m_prefab;
        private List<ZDO> m_work = new List<ZDO>();
        private int m_index;

        public List<ZDO> Last { get; private set; } = new List<ZDO>();
        public bool Ready { get; private set; }

        public ZdoScan(string prefab) { m_prefab = prefab; }

        /// <summary>0.17.1: start over (leaving a world).</summary>
        public void Reset()
        {
            m_work = new List<ZDO>();
            Last = new List<ZDO>();
            m_index = 0;
            Ready = false;
        }

        public void Step()
        {
            if (ZDOMan.instance == null) return;
            if (ZDOMan.instance.GetAllZDOsWithPrefabIterative(m_prefab, m_work, ref m_index))
            {
                Last = m_work;
                m_work = new List<ZDO>();
                m_index = 0;
                Ready = true;
            }
        }

        /// <summary>Reads the whole list at once. For rare events like calling followers.</summary>
        public static List<ZDO> All(string prefab)
        {
            var list = new List<ZDO>();
            if (ZDOMan.instance == null) return list;
            int index = 0;
            int guard = 0;
            while (!ZDOMan.instance.GetAllZDOsWithPrefabIterative(prefab, list, ref index) && ++guard < 1000000) { }
            return list;
        }
    }
}
