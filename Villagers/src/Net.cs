using System.Collections.Generic;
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

        public static bool IsServer => ZNet.instance != null && ZNet.instance.IsServer();

        /// <summary>The object with this id, when it is loaded in this game; otherwise null.</summary>
        public static GameObject Find(ZDOID id) => id.IsNone() || ZNetScene.instance == null ? null : ZNetScene.instance.FindInstance(id);

        /// <summary>The component on (or under) the object with this id, when it is loaded in this game; otherwise null.</summary>
        public static T Find<T>(ZDOID id) where T : Component
        {
            GameObject go = Find(id);
            return go ? go.GetComponentInChildren<T>() : null;
        }
        public static long MyUid => ZDOMan.GetSessionID();

        /// <summary>The server's id as this game sees it (its own id when this game is the server).</summary>
        public static long ServerUid => ZRoutedRpc.instance != null ? ZRoutedRpc.instance.GetServerPeerID() : 0L;

        /// <summary>
        /// True on the server when it can run villagers itself: always on a local world (the host plays there),
        /// and on a dedicated server when it builds the world round its players, which it does with Oris Networking's or
        /// Fire's Ghetto Networking's Server-Side Simulation on (config ServerRunsVillagers can force On or Off).
        /// Without that, a dedicated server builds nothing round players, so it can't run the villagers near them
        /// (it still runs kept settlements, which KeepLoaded loads for it). Ownership also checks, villager by villager,
        /// that the server has built it.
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
                    default: return Fgn.SimActive;
                }
            }
        }

        /// <summary>
        /// Server only: whether another game is really running this object: its owner is connected and has the place loaded.
        /// Owning it isn't enough. The game leaves an object's owner as it was when that player goes through a distant
        /// portal, so the owner can be connected and yet have nothing loaded there.
        /// </summary>
        public static bool RunsThere(ZDO z)
        {
            if (z == null || ZNet.instance == null || ZDOMan.instance == null) return false;
            long owner = z.GetOwner();
            return owner != 0L && owner != MyUid && ZNet.instance.GetPeer(owner) != null
                && ZDOMan.instance.IsInPeerActiveArea(z.GetPosition(), owner);
        }

        // ---------- is a place really all here? ----------

        private sealed class ZoneState
        {
            public float CheckedAt = -100f, Since;
            public int Count;
            public bool Loaded;
        }

        private static readonly Dictionary<Vector2s, ZoneState> s_zoneState = new Dictionary<Vector2s, ZoneState>();
        private static readonly List<ZDO> s_inZone = new List<ZDO>();
        private static readonly HashSet<ZoneSystem.SectorIndex> s_zoneVisited = new HashSet<ZoneSystem.SectorIndex>();

        /// <summary>
        /// Everything within this far of a place is loaded in this game: ask it before deciding that something is gone for
        /// good, or saving what's there. The game makes a place's objects over many frames, and on a player's PC the server
        /// has to send them first, so a sign, a roof or a tree can be missing for a few seconds. (The game's own
        /// IsAreaReady only looks at the objects it has been told about.) Ask again in a few seconds when it says no: a zone
        /// only counts once it has been whole for two seconds.
        /// </summary>
        public static bool AreaLoaded(Vector3 at, float radius)
        {
            if (ZoneSystem.instance == null || ZDOMan.instance == null || ZNetScene.instance == null) return false;
            Vector2s a = ZoneSystem.GetZone(at - new Vector3(radius, 0f, radius)), b = ZoneSystem.GetZone(at + new Vector3(radius, 0f, radius));
            bool all = true;
            for (int x = a.x; x <= b.x; x++)
                for (int y = a.y; y <= b.y; y++)
                    if (!ZoneWhole(new Vector2s(x, y))) all = false; // every zone is looked at, so they settle together
            return all;
        }

        private static bool ZoneWhole(Vector2s zone)
        {
            float now = Time.time;
            if (!s_zoneState.TryGetValue(zone, out ZoneState z))
            {
                if (s_zoneState.Count > 400) s_zoneState.Clear();
                s_zoneState[zone] = z = new ZoneState { Since = now };
            }
            if (now - z.CheckedAt < 1f) return z.Loaded;
            z.CheckedAt = now;
            if (!ZoneSystem.instance.IsZoneLoaded(zone)) return NotYet(z, now, 0);
            s_inZone.Clear();
            s_zoneVisited.Clear();
            ZDOMan.instance.FindObjects(zone, s_inZone, s_zoneVisited);
            int count = s_inZone.Count;
            bool made = count > 0; // each zone the game has made holds at least its own marker
            for (int i = 0; i < count && made; i++)
            {
                ZDO o = s_inZone[i];
                // what a removed mod left behind is never made
                if (o != null && o.IsValid() && !o.Created && ZNetScene.instance.GetPrefab(o.GetPrefab()) != null) made = false;
            }
            s_inZone.Clear();
            // more still coming in (a few new ones are only drops, or someone building)
            if (!made || count > z.Count + Mathf.Max(5, z.Count / 50)) return NotYet(z, now, count);
            z.Count = count;
            if (!z.Loaded && now - z.Since >= 2f) z.Loaded = true;
            return z.Loaded;
        }

        private static bool NotYet(ZoneState z, float now, int count)
        {
            z.Count = count;
            z.Since = now;
            return z.Loaded = false;
        }

        /// <summary>Leaving a world.</summary>
        internal static void ResetWorld() => s_zoneState.Clear();

        /// <summary>
        /// The player id (Player.GetPlayerID) of the game that sent a message, when this game can tell: the server
        /// always can; a PC can when the sender's character is loaded here. 0 when it can't tell.
        /// </summary>
        public static long PlayerIdOf(long sender)
        {
            if (sender == MyUid) return Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : 0L;
            if (ZNet.instance == null) return 0L;
            ZNetPeer peer = ZNet.instance.GetPeer(sender); // the server knows every game's player id
            if (peer != null && peer.m_playerID != 0L) return peer.m_playerID;
            ZDOID character = peer != null ? peer.m_characterID : ZDOID.None;
            if (character.IsNone())
                foreach (ZNet.PlayerInfo info in ZNet.instance.GetPlayerList())
                    if (info.m_characterID.UserID == sender) { character = info.m_characterID; break; }
            ZDO z = !character.IsNone() && ZDOMan.instance != null ? ZDOMan.instance.GetZDO(character) : null;
            return z != null ? z.GetLong("playerID", 0L) : 0L;
        }

        /// <summary>The server: whether the game that sent a message is the host's or an admin's.</summary>
        public static bool SenderIsAdmin(long sender)
        {
            if (!IsServer) return false;
            if (sender == MyUid) return true; // the host of a local world
            ZNetPeer peer = ZNet.instance.GetPeer(sender);
            return peer != null && peer.m_socket != null && ZNet.instance.IsAdmin(peer.m_socket.GetHostName());
        }

        /// <summary>A message about this player's villagers really comes from that player (or from this game, or the server); unknown counts as yes.</summary>
        public static bool SentBy(long sender, long playerId)
        {
            if (sender == MyUid || sender == ServerUid) return true;
            long who = PlayerIdOf(sender);
            return who == 0L || who == playerId;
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

        /// <summary>A player's own object, or null when this game doesn't have it.</summary>
        public static ZDO ZdoOf(long playerId)
        {
            foreach (Player p in Player.GetAllPlayers())
                if (p && p.GetPlayerID() == playerId && p.m_nview != null && p.m_nview.IsValid()) return p.m_nview.GetZDO();
            if (ZNet.instance == null || ZDOMan.instance == null) return null;
            foreach (ZNetPeer peer in ZNet.instance.GetPeers())
            {
                ZDO z = ZDOMan.instance.GetZDO(peer.m_characterID);
                if (z != null && z.GetLong("playerID", 0L) == playerId) return z;
            }
            return null;
        }

        /// <summary>Every player this game knows of and where they are, by player id.</summary>
        public static void Where(Dictionary<long, Vector3> into)
        {
            into.Clear();
            if (ZNet.instance != null && ZDOMan.instance != null)
                foreach (ZNetPeer peer in ZNet.instance.GetPeers())
                {
                    ZDO z = ZDOMan.instance.GetZDO(peer.m_characterID);
                    long id = z != null ? z.GetLong("playerID", 0L) : 0L;
                    if (id != 0L) into[id] = z.GetPosition();
                }
            foreach (Player p in Player.GetAllPlayers())
                if (p && p.GetPlayerID() != 0L) into[p.GetPlayerID()] = p.transform.position;
        }

        /// <summary>A plain loop (no iterator or lambda), since the brain asks this often.</summary>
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
    /// The game's chunked world saves give every object a new id each time the world loads, so an id kept in a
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
        private static readonly int K_Uid = TombReclaim.K_Uid;
        private static readonly int PackHash = VillagerPack.PrefabName.GetStableHashCode();
        private static readonly int VillagerHash = VillagerPrefab.PrefabName.GetStableHashCode();

        /// <summary>Links found again here when this game couldn't write them (it doesn't own the linking object).</summary>
        private static readonly Dictionary<ZDOID, Dictionary<string, ZDOID>> s_found = new Dictionary<ZDOID, Dictionary<string, ZDOID>>();
        private static readonly List<ZDO> s_temp = new List<ZDO>();
        private static readonly HashSet<ZoneSystem.SectorIndex> s_visited = new HashSet<ZoneSystem.SectorIndex>();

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

        private static ZDOID Raw(ZDO z, Keys k)
        {
            long user = z.GetLong(k.U, 0L);
            long id = z.GetLong(k.I, 0L);
            return user == 0L && id == 0L ? ZDOID.None : new ZDOID(user, (uint)id);
        }

        // the last answer per link, reused while neither the linking object's data nor the target changed.
        private struct LinkKey
        {
            public ZDOID Uid;
            public string Key;
        }

        private sealed class LinkKeyComparer : IEqualityComparer<LinkKey>
        {
            public bool Equals(LinkKey a, LinkKey b) => a.Uid == b.Uid && a.Key == b.Key;
            public int GetHashCode(LinkKey k) => k.Uid.GetHashCode() * 31 + (k.Key != null ? k.Key.GetHashCode() : 0);
        }

        private sealed class Cached
        {
            public uint Rev;        // the linking object's data revision when this was worked out
            public ZDOID Result;
            public ZDO Target;      // the target's ZDO object then (null for no link)
            public bool ByPlace;    // checked by prefab and place (not by lasting id)
            public Vector3 Was;     // the kept place, for ByPlace
        }

        // a target not found is looked for again after 3 s, 15 s, 1 min, then every 5 min.
        private sealed class Tried
        {
            public float Next;
            public int N;
        }

        private static readonly LinkKeyComparer s_cmp = new LinkKeyComparer();
        private static readonly Dictionary<LinkKey, Cached> s_cache = new Dictionary<LinkKey, Cached>(s_cmp);
        private static readonly Dictionary<LinkKey, Tried> s_tried = new Dictionary<LinkKey, Tried>(s_cmp);
        private static readonly float[] s_backoff = { 3f, 15f, 60f, 300f };

        public static ZDOID Get(ZDO z, string key)
        {
            if (z == null) return ZDOID.None;
            ZDOMan man = ZDOMan.instance;
            var lk = new LinkKey { Uid = z.m_uid, Key = key };
            if (man != null && s_cache.TryGetValue(lk, out Cached c) && c.Rev == z.DataRevision)
            {
                if (c.Target == null) { return c.Result; }
                ZDO t = man.GetZDO(c.Result);
                if (ReferenceEquals(t, c.Target) && t.m_uid == c.Result && (!c.ByPlace || (t.GetPosition() - c.Was).sqrMagnitude < 1f))
                {
                    return c.Result;
                }
            }

            Keys k = KeysOf(key);
            ZDOID raw = Raw(z, k);
            if (s_found.TryGetValue(z.m_uid, out var found) && found.TryGetValue(key, out ZDOID f))
            {
                if (Fits(z, key, k, f)) return Remember(lk, z, k, key, f);
                found.Remove(key);
            }
            if (raw.IsNone()) return Remember(lk, z, k, key, raw);
            if (man == null) return raw;
            if (Fits(z, key, k, raw)) return Remember(lk, z, k, key, raw);

            // The kept id doesn't fit (the world was loaded since, or the target is gone): look for the right object.
            float now = Time.time;
            if (s_tried.TryGetValue(lk, out Tried tried) && now < tried.Next) return raw;
            if (tried == null) s_tried[lk] = tried = new Tried();
            tried.Next = now + s_backoff[Mathf.Min(tried.N, s_backoff.Length - 1)];
            tried.N++;
            ZDOID again = Search(z, key, k);
            if (again.IsNone()) { return raw; }
            s_tried.Remove(lk);
            if (z.IsOwner()) Write(z, k, again);
            else
            {
                if (found == null) s_found[z.m_uid] = found = new Dictionary<string, ZDOID>();
                found[key] = again;
            }
            return Remember(lk, z, k, key, again);
        }

        /// <summary>Keeps an answer that fits, to be reused until the linking object's data or the target changes.</summary>
        private static ZDOID Remember(LinkKey lk, ZDO z, Keys k, string key, ZDOID result)
        {
            if (!s_cache.TryGetValue(lk, out Cached c)) s_cache[lk] = c = new Cached();
            c.Rev = z.DataRevision;
            c.Result = result;
            c.Target = result.IsNone() || ZDOMan.instance == null ? null : ZDOMan.instance.GetZDO(result);
            c.ByPlace = UidPrefab(key) == 0 && z.GetInt(k.Prefab, 0) != 0;
            c.Was = c.ByPlace ? z.GetVec3(k.Pos, Vector3.zero) : Vector3.zero;
            if (c.Target == null && !result.IsNone()) s_cache.Remove(lk); // nothing to check it by: don't keep it
            return result;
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
            if (prefab == 0) return true; // linked to something not saved with a prefab: nothing to check it by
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
            return uidPrefab != 0 ? Nearest(prefab, centre, uid, z) : FindAt(prefab, centre, z);
        }

        /// <summary>The object of this kind standing at this place (within a metre), or none known to this game.</summary>
        internal static ZDOID FindAt(int prefab, Vector3 at, ZDO not = null) => Nearest(prefab, at, 0L, not);

        /// <summary>With a lasting id, the one that carries it in the zones round centre; without, the one within a metre of it.</summary>
        private static ZDOID Nearest(int prefab, Vector3 centre, long uid, ZDO not)
        {
            if (ZDOMan.instance == null) return ZDOID.None;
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
                if (t == null || t == not || t.GetPrefab() != prefab) continue;
                if (uid != 0L && t.GetLong(K_Uid, 0L) != uid) continue;
                float d = (t.GetPosition() - centre).sqrMagnitude;
                if (uid == 0L && d >= 1f) continue;
                if (d < bestD) { bestD = d; best = t; }
            }
            return best != null ? best.m_uid : ZDOID.None;
        }

        /// <summary>Every object of one kind this game knows of within radius of a place, loaded or not.</summary>
        internal static List<ZDO> Around(int prefab, Vector3 centre, float radius)
        {
            var list = new List<ZDO>();
            if (ZDOMan.instance == null) return list;
            Vector2s a = ZoneSystem.GetZone(centre - new Vector3(radius, 0f, radius)), b = ZoneSystem.GetZone(centre + new Vector3(radius, 0f, radius));
            s_temp.Clear();
            s_visited.Clear();
            for (int x = a.x; x <= b.x; x++)
                for (int y = a.y; y <= b.y; y++)
                    ZDOMan.instance.FindObjects(new Vector2s(x, y), s_temp, s_visited);
            foreach (ZDO z in s_temp)
                if (z != null && z.IsValid() && z.GetPrefab() == prefab && Geo.FlatLen(z.GetPosition() - centre) <= radius) list.Add(z);
            s_temp.Clear();
            return list;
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
            Forget(z, key);
            ZDO t = ZDOMan.instance != null && !value.IsNone() ? ZDOMan.instance.GetZDO(value) : null;
            if (t != null)
            {
                z.Set(k.Prefab, t.GetPrefab());
                z.Set(k.Pos, t.GetPosition());
            }
        }

        /// <summary>The same, for something whose own data here may be out of date: what it is and where it stands are given.</summary>
        public static void Set(ZDO z, string key, ZDOID value, int prefab, Vector3 at)
        {
            Set(z, key, value);
            Keys k = KeysOf(key);
            z.Set(k.Prefab, prefab);
            z.Set(k.Pos, at);
        }

        /// <summary>Where the linked object stood when the link was made; false when that wasn't kept.</summary>
        public static bool PlaceOf(ZDO z, string key, out Vector3 at)
        {
            Keys k = KeysOf(key);
            at = z.GetVec3(k.Pos, Vector3.zero);
            return z.GetInt(k.Prefab, 0) != 0;
        }

        public static void Clear(ZDO z, string key)
        {
            Keys k = KeysOf(key);
            z.Set(k.U, 0L);
            z.Set(k.I, 0L);
            z.Set(k.Prefab, 0);
            if (s_found.TryGetValue(z.m_uid, out var found)) found.Remove(key);
            Forget(z, key);
        }

        private static void Forget(ZDO z, string key)
        {
            var lk = new LinkKey { Uid = z.m_uid, Key = key };
            s_cache.Remove(lk);
            s_tried.Remove(lk);
        }

        /// <summary>Leaving a world.</summary>
        internal static void ResetWorld()
        {
            s_found.Clear();
            s_cache.Clear();
            s_tried.Clear();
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

        private readonly float m_rest;
        private float m_restUntil;

        /// <param name="rest">
        /// Seconds to wait after a full pass before starting the next (0: straight on). In a big world a pass costs a little of
        /// every frame, so give one. Last is then that much older: check that an entry is still what it was before changing it.
        /// </param>
        public ZdoScan(string prefab, float rest = 0f) { m_prefab = prefab; m_rest = rest; }

        /// <summary>Start over (leaving a world).</summary>
        public void Reset()
        {
            m_work = new List<ZDO>();
            Last = new List<ZDO>();
            m_index = 0;
            m_restUntil = 0f;
            Ready = false;
        }

        public void Step()
        {
            if (ZDOMan.instance == null || Time.time < m_restUntil) return;
            if (ZDOMan.instance.GetAllZDOsWithPrefabIterative(m_prefab, m_work, ref m_index))
            {
                m_restUntil = Time.time + m_rest;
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
