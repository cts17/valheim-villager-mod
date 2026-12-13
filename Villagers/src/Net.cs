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

    /// <summary>
    /// Stores a link to another object in a ZDO.
    ///
    /// 0.78.0: the game's chunked world saves give every object a new id each time the world loads, so an id kept in a
    /// ZDO points at nothing (or at something else) after a reload. That is how villagers lost their packs (each pack,
    /// finding no villager, turned into a tombstone) and their beds, chests and seats. A link now also keeps the
    /// target's prefab and where it stood, and is checked on every read:
    ///  - a villager's pack and a pack's villager are matched by the villager's own lasting id (vlg_uid, which both carry);
    ///  - a bed, chest or seat must be the same kind of piece within 1 m of where it stood.
    /// When the kept id no longer fits, the objects round the link (the linking object, or where the target stood) are
    /// searched for the right one, at most every 3 s per link, and the id is brought up to date.
    /// </summary>
    internal static class ZdoLinks
    {
        private class Keys { public int U, I, Prefab, Pos; }
        private static readonly Dictionary<string, Keys> s_keys = new Dictionary<string, Keys>();
        private static readonly int K_Uid = TombReclaim.K_Uid.GetStableHashCode();
        private static readonly int PackHash = VillagerPack.PrefabName.GetStableHashCode();
        private static readonly int VillagerHash = VillagerPrefab.PrefabName.GetStableHashCode();

        /// <summary>Links found again here when this game couldn't write them (it doesn't own the linking object).</summary>
        private static readonly Dictionary<ZDOID, Dictionary<string, ZDOID>> s_found = new Dictionary<ZDOID, Dictionary<string, ZDOID>>();
        private static readonly Dictionary<ZDOID, Dictionary<string, float>> s_triedAt = new Dictionary<ZDOID, Dictionary<string, float>>();
        private static readonly List<ZDO> s_temp = new List<ZDO>();
        private static readonly HashSet<ZoneSystem.SectorIndex> s_visited = new HashSet<ZoneSystem.SectorIndex>();
        public static int Relinked, Missed; // for villager_debug

        private static Keys KeysOf(string key)
        {
            if (!s_keys.TryGetValue(key, out Keys k))
            {
                k = new Keys
                {
                    U = (key + "_u").GetStableHashCode(),
                    I = (key + "_i").GetStableHashCode(),
                    Prefab = (key + "_pf").GetStableHashCode(),
                    Pos = (key + "_at").GetStableHashCode(),
                };
                s_keys[key] = k;
            }
            return k;
        }

        /// <summary>The pack and villager links: matched by the villager's lasting id rather than by place.</summary>
        private static int UidPrefab(string key) => key == "vlg_pack" ? PackHash : key == "vlg_villager" ? VillagerHash : 0;

        /// <summary>For links kept before 0.78.0: a bed link must lead to a bed, a chest link to a container, a seat to a chair.</summary>
        private static bool RightKind(string key, int prefabHash)
        {
            System.Type need = key == "vlg_bed" ? typeof(Bed) : key == "vlg_hchest" ? typeof(Container) : key == "vlg_seat" ? typeof(Chair) : null;
            if (need == null) return true;
            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefabHash) : null;
            return prefab != null && prefab.GetComponentInChildren(need, true) != null;
        }

        private static ZDOID Raw(ZDO z, Keys k)
        {
            long user = z.GetLong(k.U, 0L);
            long id = z.GetLong(k.I, 0L);
            return user == 0L && id == 0L ? ZDOID.None : new ZDOID(user, (uint)id);
        }

        public static ZDOID Get(ZDO z, string key)
        {
            if (z == null) return ZDOID.None;
            Keys k = KeysOf(key);
            ZDOID raw = Raw(z, k);
            if (s_found.TryGetValue(z.m_uid, out var found) && found.TryGetValue(key, out ZDOID f))
            {
                if (Fits(z, key, k, f)) return f;
                found.Remove(key);
            }
            if (raw.IsNone()) return raw;
            if (ZDOMan.instance == null) return raw;
            if (z.GetInt(k.Prefab, 0) == 0 && UidPrefab(key) == 0)
            {
                // Kept before 0.78.0, with nothing to check it by. Keep it only if it is still the right kind of piece,
                // and note what it is from now on.
                ZDO t = ZDOMan.instance.GetZDO(raw);
                if (t == null || !RightKind(key, t.GetPrefab())) return ZDOID.None;
                if (z.IsOwner()) { z.Set(k.Prefab, t.GetPrefab()); z.Set(k.Pos, t.GetPosition()); }
                return raw;
            }
            if (Fits(z, key, k, raw)) return raw;

            // The kept id doesn't fit (the world was loaded since, or the target is gone): look for the right object.
            if (!s_triedAt.TryGetValue(z.m_uid, out var tried)) s_triedAt[z.m_uid] = tried = new Dictionary<string, float>();
            if (tried.TryGetValue(key, out float at) && Time.time - at < 3f) return raw;
            tried[key] = Time.time;
            ZDOID again = Search(z, key, k);
            if (again.IsNone()) { Missed++; return raw; }
            Relinked++;
            if (z.IsOwner()) Write(z, k, again);
            else
            {
                if (found == null) s_found[z.m_uid] = found = new Dictionary<string, ZDOID>();
                found[key] = again;
            }
            return again;
        }

        /// <summary>Whether this id is still the linked object.</summary>
        private static bool Fits(ZDO z, string key, Keys k, ZDOID id)
        {
            ZDO t = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(id) : null;
            if (t == null) return false;
            int uidPrefab = UidPrefab(key);
            if (uidPrefab != 0)
            {
                if (t.GetPrefab() != uidPrefab) return false;
                long mine = z.GetLong(K_Uid, 0L), theirs = t.GetLong(K_Uid, 0L);
                return mine == 0L || theirs == 0L || mine == theirs;
            }
            int prefab = z.GetInt(k.Prefab, 0);
            if (prefab == 0) return true; // a link kept before 0.78.0: nothing to check it by
            if (t.GetPrefab() != prefab) return false;
            Vector3 was = z.GetVec3(k.Pos, Vector3.zero);
            return (t.GetPosition() - was).sqrMagnitude < 1f;
        }

        private static ZDOID Search(ZDO z, string key, Keys k)
        {
            int uidPrefab = UidPrefab(key);
            long uid = z.GetLong(K_Uid, 0L);
            int prefab = uidPrefab != 0 ? uidPrefab : z.GetInt(k.Prefab, 0);
            if (prefab == 0 || (uidPrefab != 0 && uid == 0L)) return ZDOID.None;
            Vector3 centre = uidPrefab != 0 ? z.GetPosition() : z.GetVec3(k.Pos, z.GetPosition());
            Vector2s sector = ZoneSystem.GetZone(centre);
            s_temp.Clear();
            s_visited.Clear();
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    ZDOMan.instance.FindObjects(new Vector2s(sector.x + dx, sector.y + dy), s_temp, s_visited);
            ZDO best = null;
            float bestD = float.MaxValue;
            foreach (ZDO t in s_temp)
            {
                if (t == null || t == z || t.GetPrefab() != prefab) continue;
                if (uidPrefab != 0 && t.GetLong(K_Uid, 0L) != uid) continue;
                float d = (t.GetPosition() - centre).sqrMagnitude;
                if (uidPrefab == 0 && d >= 1f) continue;
                if (d < bestD) { bestD = d; best = t; }
            }
            return best != null ? best.m_uid : ZDOID.None;
        }

        private static void Write(ZDO z, Keys k, ZDOID value)
        {
            z.Set(k.U, value.UserID);
            z.Set(k.I, (long)value.ID);
        }

        public static void Set(ZDO z, string key, ZDOID value)
        {
            Keys k = KeysOf(key);
            Write(z, k, value);
            if (s_found.TryGetValue(z.m_uid, out var found)) found.Remove(key);
            ZDO t = ZDOMan.instance != null && !value.IsNone() ? ZDOMan.instance.GetZDO(value) : null;
            if (t != null)
            {
                z.Set(k.Prefab, t.GetPrefab());
                z.Set(k.Pos, t.GetPosition());
            }
        }

        public static void Clear(ZDO z, string key)
        {
            Keys k = KeysOf(key);
            z.Set(k.U, 0L);
            z.Set(k.I, 0L);
            z.Set(k.Prefab, 0);
            if (s_found.TryGetValue(z.m_uid, out var found)) found.Remove(key);
        }

        /// <summary>Leaving a world.</summary>
        internal static void ResetWorld()
        {
            s_found.Clear();
            s_triedAt.Clear();
            Relinked = Missed = 0;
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
