using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Settlements keep running while nobody is near.
    ///
    /// Each game loads and runs only the zones around one point: its player, or on a dedicated server the world's
    /// centre. Whoever has a zone loaded and owns its objects runs it. Here the game that is the server (a dedicated
    /// server, or a hosted or single-player world when KeepLoadedHost is on) also loads the zones round each settlement
    /// stone that no player is near, and the zones round that settlement's workers who are out working beyond them, and
    /// takes charge of everything there that no player is running. When a player comes near, the game's own rule hands
    /// those objects to the player's game as it always does between players, and this game lets the settlement go once
    /// no worker is out of the players' reach: a player's game runs only the zones round them, so with someone at the
    /// stone the workers on the far side of a large settlement stood frozen.
    ///
    /// The server lists stones and villagers from its saved objects (it has all of them), so nothing needs to be loaded first.
    /// A stone can be left out with vlg_keeploaded off (saved on the stone as K_Off).
    ///
    /// Nothing else is needed on the server: no networking mod. KeepLoaded loads a settlement itself: it keeps the zones'
    /// ground loaded, makes the objects there itself (a few each frame, as the game does round a player), and keeps them
    /// through the game's unloading. Making them itself, rather than adding them to the game's own pass, keeps it working
    /// when another mod replaces or skips that pass (Oris Networking's Server-Side Simulation, Valheim Community Patch).
    /// With Oris (or FGN) Server-Side Simulation on, each settlement is first offered to its keep-alive (see Fgn); one it
    /// refuses is loaded by KeepLoaded instead, so a settlement keeps running whether or not a networking mod takes it.
    /// </summary>
    internal static class KeepLoaded
    {
        internal static readonly int K_Off = "vlg_keepoff".GetStableHashCode();
        public const string Rpc = "VLG_KeepOff";

        private static readonly ZdoScan s_banners = new ZdoScan(SettlementBanner.PrefabName, 5f);
        // every kept zone (whoever loads it), and those KeepLoaded loads itself (all of them without a networking mod's keep-alive)
        private static readonly HashSet<Vector2s> s_zones = new HashSet<Vector2s>();
        private static readonly List<Vector2s> s_zoneList = new List<Vector2s>();
        private static readonly HashSet<Vector2s> s_own = new HashSet<Vector2s>();
        private static readonly List<Vector2s> s_ownList = new List<Vector2s>();
        /// <summary>Keep-alive areas the networking mod refused: our id -> when it last did. Loaded by KeepLoaded for a minute after.</summary>
        private static readonly Dictionary<string, float> s_refusedAt = new Dictionary<string, float>();
        private const float RefusedHold = 60f;
        private static readonly List<ZDO> s_temp = new List<ZDO>();
        private static readonly HashSet<ZoneSystem.SectorIndex> s_tempVisited = new HashSet<ZoneSystem.SectorIndex>();
        private static readonly Dictionary<ZDOID, float> s_playerSeen = new Dictionary<ZDOID, float>();
        private static float s_timer;
        private static bool s_inPoke;
        private static float s_onlineAt = -100f; // when this game last saw a player in the world
        private const float EmptyHold = 30f;
        /// <summary>Settlements with a player near and a worker beyond that player's reach: when that was last so.</summary>
        private static readonly Dictionary<ZDOID, float> s_farSeen = new Dictionary<ZDOID, float>();
        private const float FarHold = 120f; // kept this long after, so workers going back and forth don't load and unload it

        private static int Settlements; // kept running this pass, up to KeepLoadedMax

        /// <summary>Whether this point is in a zone this game keeps running.</summary>
        public static bool Covers(Vector3 pos) => s_zoneList.Count > 0 && s_zones.Contains(ZoneSystem.GetZone(pos));

        /// <summary>Whether this game keeps settlements running.</summary>
        public static bool On
        {
            get
            {
                if (!Net.IsServer || ZNet.instance == null) return false;
                return ZNet.instance.IsDedicated() ? VillagerConfig.KeepLoadedServer.Value : VillagerConfig.KeepLoadedHost.Value;
            }
        }

        /// <summary>FGN's keep-alive is offered the kept areas; our own loading covers only those it refuses (see Fgn).</summary>
        private static bool s_viaFgn;
        private static bool Active => s_ownList.Count > 0 && ZNet.instance != null && ZoneSystem.instance != null && ZDOMan.instance != null;

        /// <summary>For FGN's sliced server unloading: an instance in a zone KeepLoaded loads itself stays.</summary>
        private static bool KeepsInstance(ZDO z) => z != null && s_ownList.Count > 0 && s_own.Contains(z.GetSector());
        private static int OwnZoneCount() => s_ownList.Count;

        private static void ClearZones()
        {
            s_zones.Clear();
            s_zoneList.Clear();
            s_own.Clear();
            s_ownList.Clear();
            s_pending.Clear();
            s_next = 0;
        }

        internal static void ResetWorld()
        {
            s_banners.Reset();
            ClearZones();
            s_playerSeen.Clear();
            s_farSeen.Clear();
            s_refusedAt.Clear();
            s_bad.Clear();
            s_createAt = s_gatherAt = 0f;
            s_timer = 0f;
            s_viaFgn = false;
            Fgn.ResetWorld();
            Settlements = 0;
            s_onlineAt = -100f;
        }

        // ---------- every frame (Plugin.Update) ----------

        public static void Tick()
        {
            if (Net.IsServer && ZDOMan.instance != null && Fgn.Present)
            {
                Fgn.ExcludeVillagers();
                if (ZNet.instance.IsDedicated()) Fgn.RegisterRemovalKeep(OwnZoneCount, KeepsInstance);
            }
            if (!On)
            {
                if (s_zoneList.Count > 0) { ClearZones(); Settlements = 0; Fgn.BeginPlan(); Fgn.EndPlan(); }
                return;
            }
            if (ZDOMan.instance == null) return;
            try { CreateStep(); }
            catch (System.Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't load a kept settlement's objects: {e.Message}"); s_pending.Clear(); s_next = 0; }
            s_banners.Step();
            s_timer -= Time.deltaTime;
            if (s_timer > 0f || !s_banners.Ready) return;
            s_timer = 2f;
            s_viaFgn = VillagerConfig.KeepLoadedViaFgn.Value && Fgn.SimActive;
            try { Fgn.BeginPlan(); Plan(); Fgn.EndPlan(); if (s_ownList.Count > 0) Vcp.KeepLoadedStarts(); Claim(); }
            catch (System.Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't keep settlements running: {e.Message}"); }
        }

        /// <summary>The players' points: every other game's, and this game's own player if it has one.</summary>
        private static List<Vector3> PlayerPoints()
        {
            var list = new List<Vector3>();
            foreach (ZNetPeer peer in ZNet.instance.GetPeers())
                if (peer != null && peer.IsReady()) list.Add(peer.GetRefPos());
            if (Player.m_localPlayer != null) list.Add(ZNet.instance.GetReferencePosition());
            return list;
        }

        private static bool NearPlayer(Vector3 pos, List<Vector3> players)
        {
            foreach (Vector3 p in players)
                if (ZNetScene.InActiveArea(pos, p)) return true;
            return false;
        }

        /// <summary>
        /// Someone at work for this settlement stands where no player's game runs them. Beyond the stone's own zones it
        /// counts only with KeepLoadedWorkers on.
        /// </summary>
        private static bool WorkerOutOfReach(Vector2s stone, int reach, List<ZDO> residents, List<Vector3> players)
        {
            foreach (ZDO v in residents)
            {
                if (!OutWorking(v)) continue;
                Vector3 vp = v.GetPosition();
                if (NearPlayer(vp, players)) continue;
                if (VillagerConfig.KeepLoadedWorkers.Value) return true;
                Vector2s z = ZoneSystem.GetZone(vp);
                if (Mathf.Abs(z.x - stone.x) <= reach && Mathf.Abs(z.y - stone.y) <= reach) return true;
            }
            return false;
        }

        /// <summary>On working orders, and not out at a work camp.</summary>
        private static bool OutWorking(ZDO v) =>
            v.GetInt(Villager.K_Mode, 0) == (int)Villager.Mode.Work && v.GetInt(Expedition.K_State, Expedition.Home) != Expedition.Away;

        private static void AddZones(Vector2s centre, int r, bool own)
        {
            for (int y = centre.y - r; y <= centre.y + r; y++)
                for (int x = centre.x - r; x <= centre.x + r; x++)
                {
                    var z = new Vector2s(x, y);
                    if (s_zones.Add(z)) s_zoneList.Add(z);
                    if (own && s_own.Add(z)) s_ownList.Add(z);
                }
        }

        /// <summary>
        /// Offers an area to the networking mod's keep-alive (with its Server-Side Simulation on); true when KeepLoaded loads
        /// it itself: always without that mod, and for a minute after the mod refuses it (so it isn't let go and taken back
        /// every pass while the mod's guard goes back and forth).
        /// </summary>
        private static bool LoadOurselves(string id, ZDOID follow, Vector3 at)
        {
            if (!s_viaFgn) return true;
            Fgn.Want(id, follow);
            float now = Time.time;
            bool held = s_refusedAt.TryGetValue(id, out float at0) && now - at0 < RefusedHold;
            if (Fgn.Refused(id))
            {
                if (!held) Plugin.Log.LogInfo($"Villagers: the networking mod won't keep the area at {at.x:0}, {at.z:0} loaded now (its frame or memory guard); Villagers loads it itself");
                s_refusedAt[id] = now;
                return true;
            }
            // "covered": it counts a player two zones off as there and loads nothing, though the settlement's far side is
            // loaded by nobody. Plan has already left out the ones a player's game really runs.
            return held || Fgn.Covered(id);
        }

        private static void Plan()
        {
            s_zones.Clear();
            s_zoneList.Clear();
            Settlements = 0;
            List<Vector3> players = PlayerPoints();
            // The world's clock stands still while nobody is online. Workers would go on at a stopped noon, unpaid and with no
            // night, using up a settlement's stock, or sleep until someone joins. It goes on when a player joins.
            if (players.Count > 0) s_onlineAt = Time.time;
            else if (Time.time - s_onlineAt > EmptyHold) { s_own.Clear(); s_ownList.Clear(); return; }
            List<ZDO> villagers = Ownership.AllVillagers;
            int r = Mathf.Clamp(VillagerConfig.KeepLoadedZones.Value, 0, 3);

            // Stones with residents, most residents first, so the cap keeps the biggest settlements.
            var stones = new List<KeyValuePair<ZDO, List<ZDO>>>();
            foreach (ZDO b in s_banners.Last)
            {
                if (b == null || !b.IsValid() || b.GetBool(K_Off, false)) continue;
                Vector3 at = b.GetPosition();
                var residents = new List<ZDO>();
                if (villagers != null)
                    foreach (ZDO v in villagers)
                        if (v != null && v.IsValid() && v.GetBool(Villager.K_HasHome, false) && !v.GetBool(Families.K_Child, false)
                            && Vector3.Distance(v.GetVec3(Villager.K_Home, Vector3.zero), at) < 3f)
                            residents.Add(v);
                if (residents.Count == 0) continue;
                stones.Add(new KeyValuePair<ZDO, List<ZDO>>(b, residents));
            }
            stones.Sort((a, b) => b.Value.Count.CompareTo(a.Value.Count));
            s_own.Clear();
            s_ownList.Clear();

            int max = Mathf.Max(0, VillagerConfig.KeepLoadedMax.Value);
            foreach (var s in stones)
            {
                Vector3 at = s.Key.GetPosition();
                // as far as its range reaches, wherever in its zone the stone stands: chests and buildings past the edge weren't counted
                float range = s.Key.GetFloat(SettlementBanner.K_Range, 0f);
                if (range <= 0f) range = SettlementBanner.DefaultRange;
                int reach = Mathf.Clamp(Mathf.Max(r, Mathf.CeilToInt(range / 64f)), 0, 3);
                Vector2s centre = ZoneSystem.GetZone(at);
                // A player's game runs it, and for 30 s after they go, so walking along the edge doesn't load and unload it.
                bool near = NearPlayer(at, players);
                if (near) s_playerSeen[s.Key.m_uid] = Time.time;
                if (near || (s_playerSeen.TryGetValue(s.Key.m_uid, out float seen) && Time.time - seen < 30f))
                {
                    // ...as far as that game reaches. With a worker beyond it, this game keeps the whole settlement loaded as
                    // well (they need the stone and its chests) and runs what no player does (see Claim).
                    if (WorkerOutOfReach(centre, reach, s.Value, players)) s_farSeen[s.Key.m_uid] = Time.time;
                    if (!s_farSeen.TryGetValue(s.Key.m_uid, out float far) || Time.time - far >= FarHold) continue;
                }
                if (Settlements >= max) { continue; }
                Settlements++;
                AddZones(centre, reach, LoadOurselves("vlg_stone_" + s.Key.m_uid, s.Key.m_uid, at));
                if (!VillagerConfig.KeepLoadedWorkers.Value) continue;
                // Workers out beyond the stone's zones (a forest or mine marker far off) keep their own zones loaded,
                // so they aren't left frozen where the loaded area ends.
                foreach (ZDO v in s.Value)
                {
                    if (!OutWorking(v)) continue;
                    Vector3 vp = v.GetPosition();
                    Vector2s vz = ZoneSystem.GetZone(vp);
                    if (s_zones.Contains(vz) || NearPlayer(vp, players)) continue;
                    AddZones(vz, 1, LoadOurselves("vlg_worker_" + v.m_uid, v.m_uid, vp));
                }
            }
        }

        /// <summary>
        /// This game takes charge of everything saved in the kept zones that no player's game is running:
        /// nobody owns it, its owner has left, or its owner's player is too far away to run it.
        /// </summary>
        private static void Claim()
        {
            long me = ZDOMan.GetSessionID();
            List<Vector3> players = PlayerPoints();
            foreach (Vector2s z in s_zoneList)
            {
                // Only what this game has loaded: owning an object it doesn't run would leave it frozen.
                if (!ZoneSystem.instance.IsZoneLoaded(z)) continue;
                s_temp.Clear();
                s_tempVisited.Clear();
                ZDOMan.instance.FindObjects(z, s_temp, s_tempVisited);
                foreach (ZDO zdo in s_temp)
                {
                    if (zdo == null || !zdo.Persistent) continue;
                    long owner = zdo.GetOwner();
                    if (owner == me) continue;
                    if (owner != 0L ? ZDOMan.instance.IsInPeerActiveArea(zdo.GetPosition(), owner) : NearPlayer(zdo.GetPosition(), players)) continue;
                    if (ZNetScene.instance.FindInstance(zdo) == null) continue; // not made here (yet): owning it would freeze it
                    zdo.SetOwner(me);
                }
            }
        }

        // ---------- loading the kept zones ourselves ----------

        /// <summary>Keeps the kept zones' ground loaded (one new zone at a time, as the game does).</summary>
        [HarmonyPatch(typeof(ZoneSystem), nameof(ZoneSystem.CreateLocalZones))]
        private static class Zones_Patch
        {
            private static void Postfix(ZoneSystem __instance, ref bool __result)
            {
                if (__result || s_inPoke || !Active) return;
                s_inPoke = true;
                try
                {
                    foreach (Vector2s z in s_ownList)
                        if (__instance.PokeLocalZone(z)) { __result = true; break; }
                }
                finally { s_inPoke = false; }
            }
        }

        /// <summary>Objects not made yet in the zones we load (gathered every half second), in the game's order: ground and
        /// solid objects first, so nothing is made before what it stands on.</summary>
        private static readonly List<ZDO> s_pending = new List<ZDO>();
        private static readonly List<ZDO> s_gather = new List<ZDO>();
        private static readonly HashSet<ZDOID> s_bad = new HashSet<ZDOID>();
        private static readonly System.Comparison<ZDO> s_byType = (a, b) => b.Type.CompareTo(a.Type);
        private static int s_next;
        private static float s_createAt, s_gatherAt;
        private const int CreatePerStep = 10;          // the game's own number per pass round a player
        private const float CreateEvery = 1f / 30f;    // and its pass rate

        /// <summary>
        /// Makes the objects saved in the zones we load, up to CreatePerStep each 1/30 s, once their zone's ground is loaded
        /// (an object made before its ground would fall through the world). This is the game's own step for the objects round
        /// a player, done here for the kept zones, so it doesn't depend on the game's (or another mod's) pass for its own area.
        /// </summary>
        private static void CreateStep()
        {
            if (!Active || ZNetScene.instance == null)
            {
                if (s_pending.Count > 0) { s_pending.Clear(); s_next = 0; }
                return;
            }
            float now = Time.time;
            if (now < s_createAt) return;
            s_createAt = now + CreateEvery;
            if (now >= s_gatherAt)
            {
                s_gatherAt = now + 0.5f;
                s_pending.Clear();
                s_next = 0;
                s_gather.Clear();
                s_tempVisited.Clear();
                foreach (Vector2s z in s_ownList)
                    if (ZoneSystem.instance.IsZoneLoaded(z)) ZDOMan.instance.FindObjects(z, s_gather, s_tempVisited);
                foreach (ZDO o in s_gather)
                    if (o != null && !o.Created && !s_bad.Contains(o.m_uid)) s_pending.Add(o);
                s_gather.Clear();
                s_pending.Sort(s_byType);
            }
            int made = 0;
            while (s_next < s_pending.Count && made < CreatePerStep)
            {
                ZDO z = s_pending[s_next++];
                if (z == null || !z.IsValid() || z.Created) continue;
                Vector2s sector = z.GetSector();
                if (!s_own.Contains(sector) || !ZoneSystem.instance.IsZoneLoaded(sector) || !ZoneSystem.instance.IsZoneReadyForType(sector, z.Type)) continue;
                if (ZNetScene.instance.CreateObject(z) != null) { made++; continue; }
                // no prefab for it (a removed mod's object): left alone, as on a player's game that doesn't own it
                if (s_bad.Add(z.m_uid)) Plugin.Log.LogWarning($"Villagers: a kept settlement has an object with no prefab ({z.GetPrefab()}); it's left as it is");
            }
        }

        /// <summary>Everything saved in the zones we load (filled once per frame).</summary>
        private static readonly List<ZDO> s_kept = new List<ZDO>();
        private static int s_keptFrame = -1;

        private static List<ZDO> KeptObjects()
        {
            if (s_keptFrame == Time.frameCount) return s_kept;
            s_keptFrame = Time.frameCount;
            s_kept.Clear();
            s_tempVisited.Clear();
            foreach (Vector2s z in s_ownList) ZDOMan.instance.FindObjects(z, s_kept, s_tempVisited);
            return s_kept;
        }

        /// <summary>
        /// The game removes objects outside its zones; the kept zones' objects count as inside. First, so they are on the
        /// list before any other mod's prefix decides what to unload. (FGN's sliced server unloading asks KeepsInstance instead.)
        /// </summary>
        [HarmonyPatch(typeof(ZNetScene), nameof(ZNetScene.RemoveObjects))]
        private static class Remove_Patch
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(List<ZDO> currentNearObjects)
            {
                if (!Active || currentNearObjects == null) return;
                try { currentNearObjects.AddRange(KeptObjects()); }
                catch (System.Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't keep a settlement's objects: {e.Message}"); }
            }
        }

        // ---------- the switch on each stone ----------

        public static void RPC_SetOff(SettlementBanner b, long sender, bool off)
        {
            ZNetView nv = b.NView;
            if (nv == null || !nv.IsValid() || !nv.IsOwner()) return;
            // like the stone's other settings, anyone may switch it, but not past a ward that keeps them out
            if (Wards.Blocks(b.transform.position, Net.PlayerIdOf(sender)))
            {
                Plugin.Log.LogInfo($"Villagers: {Net.PeerName(sender)} can't switch a settlement inside a ward they aren't on");
                return;
            }
            nv.GetZDO().Set(K_Off, off);
        }

        public static bool IsOff(SettlementBanner b)
        {
            ZNetView nv = b.NView;
            return nv != null && nv.IsValid() && nv.GetZDO().GetBool(K_Off, false);
        }

    }

    /// <summary>Vlg_keeploaded [on|off] for the settlement you stand in.</summary>
    internal class KeepLoadedCommand : Jotunn.Entities.ConsoleCommand
    {
        public override string Name => "vlg_keeploaded";
        public override string Help => "Whether the settlement you stand in keeps running while nobody is near (on a server with KeepLoadedServer on). Usage: vlg_keeploaded [on|off]";

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            SettlementBanner b = SettlementBanner.FindCovering(p.transform.position);
            if (b == null || b.NView == null || !b.NView.IsValid()) { global::Console.instance.Print("Stand inside a settlement stone's area."); return; }
            if (args.Length > 0 && (args[0] == "on" || args[0] == "off"))
                b.NView.InvokeRPC(ZNetView.Everybody, KeepLoaded.Rpc, args[0] == "off");
            bool off = args.Length > 0 && (args[0] == "on" || args[0] == "off") ? args[0] == "off" : KeepLoaded.IsOff(b);
            global::Console.instance.Print(off
                ? "This settlement stops when nobody is near (catch-up still adds up its work when someone comes back)."
                : $"This settlement keeps running while nobody is near, on a dedicated server with KeepLoadedServer on (now {VillagerConfig.KeepLoadedServer.Value}), " +
                  $"or a hosted world with KeepLoadedHost on, up to {VillagerConfig.KeepLoadedMax.Value} settlements with the most villagers.");
        }
    }
}
