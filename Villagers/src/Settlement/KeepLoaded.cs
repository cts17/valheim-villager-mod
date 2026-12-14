using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.74.0: settlements keep running while nobody is near.
    ///
    /// Each game loads and runs only the zones around one point: its player, or on a dedicated server the world's
    /// centre. Whoever has a zone loaded and owns its objects runs it. Here the game that is the server (a dedicated
    /// server, or a hosted or single-player world when KeepLoadedHost is on) also loads the zones round each settlement
    /// stone that no player is near, and the zones round that settlement's workers who are out working beyond them, and
    /// takes charge of everything there that no player is running. When a player comes near, the game's own rule hands
    /// those objects to the player's game as it always does between players, and this game lets the settlement go.
    ///
    /// The server lists stones and villagers from its saved objects (it has all of them), so nothing needs to be loaded first.
    /// A stone can be left out with villager_keeploaded off (saved on the stone as K_Off).
    /// </summary>
    internal static class KeepLoaded
    {
        internal static readonly int K_Off = "vlg_keepoff".GetStableHashCode();
        public const string Rpc = "VLG_KeepOff";

        private static readonly ZdoScan s_banners = new ZdoScan(SettlementBanner.PrefabName);
        private static readonly HashSet<Vector2s> s_zones = new HashSet<Vector2s>();
        private static readonly List<Vector2s> s_zoneList = new List<Vector2s>();
        private static readonly List<ZDO> s_temp = new List<ZDO>();
        private static readonly HashSet<ZoneSystem.SectorIndex> s_tempVisited = new HashSet<ZoneSystem.SectorIndex>();
        private static readonly Dictionary<ZDOID, float> s_playerSeen = new Dictionary<ZDOID, float>();
        private static float s_timer;
        private static bool s_inPoke;

        /// <summary>For villager_debug and the command (server only).</summary>
        public static int Settlements, Workers, Claimed, Skipped;
        public static int Zones => s_zoneList.Count;

        /// <summary>0.76.0: whether this point is in a zone this game keeps running.</summary>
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

        /// <summary>0.75.0: FGN's keep-alive loads the kept areas, so our own loading stands down (see Fgn).</summary>
        private static bool s_viaFgn;
        public static bool ViaFgn => s_viaFgn;

        private static bool Active => !s_viaFgn && s_zoneList.Count > 0 && ZNet.instance != null && ZoneSystem.instance != null && ZDOMan.instance != null;

        internal static void ResetWorld()
        {
            s_banners.Reset();
            s_zones.Clear();
            s_zoneList.Clear();
            s_playerSeen.Clear();
            s_timer = 0f;
            s_viaFgn = false;
            Fgn.ResetWorld();
            Settlements = Workers = Claimed = Skipped = 0;
        }

        // ---------- every frame (Plugin.Update) ----------

        public static void Tick()
        {
            if (Net.IsServer && ZDOMan.instance != null && Fgn.Present) Fgn.ExcludeVillagers(); // 0.75.0
            if (!On)
            {
                if (s_zoneList.Count > 0) { s_zones.Clear(); s_zoneList.Clear(); Settlements = Workers = 0; Fgn.BeginPlan(); Fgn.EndPlan(); }
                return;
            }
            if (ZDOMan.instance == null) return;
            s_banners.Step();
            s_timer -= Time.deltaTime;
            if (s_timer > 0f || !s_banners.Ready) return;
            s_timer = 2f;
            s_viaFgn = VillagerConfig.KeepLoadedViaFgn.Value && Fgn.SimActive;
            try { Fgn.BeginPlan(); Plan(); Fgn.EndPlan(); Claim(); }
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

        private static void AddZones(Vector2s centre, int r)
        {
            for (int y = centre.y - r; y <= centre.y + r; y++)
                for (int x = centre.x - r; x <= centre.x + r; x++)
                {
                    var z = new Vector2s(x, y);
                    if (s_zones.Add(z)) s_zoneList.Add(z);
                }
        }

        private static void Plan()
        {
            s_zones.Clear();
            s_zoneList.Clear();
            Settlements = Workers = Skipped = 0;
            List<Vector3> players = PlayerPoints();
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
                        if (v != null && v.IsValid() && v.GetBool(Villager.K_HasHome, false)
                            && Vector3.Distance(v.GetVec3(Villager.K_Home, Vector3.zero), at) < 3f)
                            residents.Add(v);
                if (residents.Count == 0) continue;
                stones.Add(new KeyValuePair<ZDO, List<ZDO>>(b, residents));
            }
            stones.Sort((a, b) => b.Value.Count.CompareTo(a.Value.Count));

            int max = Mathf.Max(0, VillagerConfig.KeepLoadedMax.Value);
            foreach (var s in stones)
            {
                Vector3 at = s.Key.GetPosition();
                // A player's game runs it, and for 30 s after they go, so walking along the edge doesn't load and unload it.
                if (NearPlayer(at, players)) { s_playerSeen[s.Key.m_uid] = Time.time; continue; }
                if (s_playerSeen.TryGetValue(s.Key.m_uid, out float seen) && Time.time - seen < 30f) continue;
                if (Settlements >= max) { Skipped++; continue; }
                Settlements++;
                AddZones(ZoneSystem.GetZone(at), r);
                if (s_viaFgn) Fgn.Want("vlg_stone_" + s.Key.m_uid, s.Key.m_uid);
                if (!VillagerConfig.KeepLoadedWorkers.Value) continue;
                // Workers out beyond the stone's zones (a forest or mine marker far off) keep their own zones loaded,
                // so they aren't left frozen where the loaded area ends.
                foreach (ZDO v in s.Value)
                {
                    if (v.GetInt(Villager.K_Mode, 0) != (int)Villager.Mode.Work) continue;
                    if (v.GetInt(Expedition.K_State, Expedition.Home) == Expedition.Away) continue; // 0.85.0: out at a work camp
                    Vector3 vp = v.GetPosition();
                    Vector2s vz = ZoneSystem.GetZone(vp);
                    if (s_zones.Contains(vz) || NearPlayer(vp, players)) continue;
                    Workers++;
                    AddZones(vz, 1);
                    if (s_viaFgn) Fgn.Want("vlg_worker_" + v.m_uid, v.m_uid);
                }
            }
        }

        /// <summary>
        /// This game takes charge of everything saved in the kept zones that no player's game is running:
        /// nobody owns it, its owner has left, or its owner's player is too far away to run it.
        /// </summary>
        private static void Claim()
        {
            Claimed = 0;
            long me = ZDOMan.GetSessionID();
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
                    if (owner != 0L && ZDOMan.instance.IsInPeerActiveArea(zdo.GetPosition(), owner)) continue;
                    if (ZNetScene.instance.FindInstance(zdo) == null) continue; // not made here (yet): owning it would freeze it
                    zdo.SetOwner(me);
                    Claimed++;
                }
            }
        }

        // ---------- the game's loading, widened to the kept zones ----------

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
                    foreach (Vector2s z in s_zoneList)
                        if (__instance.PokeLocalZone(z)) { __result = true; break; }
                }
                finally { s_inPoke = false; }
            }
        }

        /// <summary>Everything saved in the kept zones, and in those whose ground is loaded (each filled once per frame).</summary>
        private static readonly List<ZDO> s_kept = new List<ZDO>();
        private static readonly List<ZDO> s_keptReady = new List<ZDO>();
        private static int s_keptFrame = -1, s_readyFrame = -1;

        private static List<ZDO> KeptObjects(bool groundLoaded)
        {
            List<ZDO> list = groundLoaded ? s_keptReady : s_kept;
            if ((groundLoaded ? s_readyFrame : s_keptFrame) == Time.frameCount) return list;
            if (groundLoaded) s_readyFrame = Time.frameCount; else s_keptFrame = Time.frameCount;
            list.Clear();
            s_tempVisited.Clear();
            foreach (Vector2s z in s_zoneList)
                // An object made before its zone's ground would fall through the world.
                if (!groundLoaded || ZoneSystem.instance.IsZoneLoaded(z)) ZDOMan.instance.FindObjects(z, list, s_tempVisited);
            return list;
        }

        /// <summary>
        /// The game makes objects for the zones round its own point. Kept zones' objects not made yet are added to
        /// its list (once each: a mark on the ZDOs already in it keeps them from being added twice).
        /// This adds to the list rather than replacing the game's routine, so it works alongside other mods that load areas.
        /// </summary>
        [HarmonyPatch(typeof(ZNetScene), nameof(ZNetScene.CreateObjects))]
        private static class Create_Patch
        {
            private static void Prefix(List<ZDO> currentNearObjects, List<ZDO> currentDistantObjects)
            {
                if (!Active || currentNearObjects == null) return;
                try
                {
                    // Not this frame's mark, which RemoveObjects sets afterwards on everything kept.
                    byte stamp = (byte)((Time.frameCount + 128) & 0xFF);
                    foreach (ZDO o in currentNearObjects) if (!o.Created) o.TempRemoveEarmark = stamp;
                    if (currentDistantObjects != null) foreach (ZDO o in currentDistantObjects) if (!o.Created) o.TempRemoveEarmark = stamp;
                    foreach (ZDO o in KeptObjects(true))
                    {
                        if (o == null || o.Created || o.TempRemoveEarmark == stamp) continue;
                        o.TempRemoveEarmark = stamp;
                        currentNearObjects.Add(o);
                    }
                }
                catch (System.Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't add a kept settlement's objects: {e.Message}"); }
            }
        }

        /// <summary>The game removes objects outside its zones; the kept zones' objects count as inside.</summary>
        [HarmonyPatch(typeof(ZNetScene), nameof(ZNetScene.RemoveObjects))]
        private static class Remove_Patch
        {
            private static void Prefix(List<ZDO> currentNearObjects)
            {
                if (!Active || currentNearObjects == null) return;
                try { currentNearObjects.AddRange(KeptObjects(false)); }
                catch (System.Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't keep a settlement's objects: {e.Message}"); }
            }
        }

        // ---------- the switch on each stone ----------

        public static void RPC_SetOff(SettlementBanner b, bool off)
        {
            ZNetView nv = b.NView;
            if (nv == null || !nv.IsValid() || !nv.IsOwner()) return;
            nv.GetZDO().Set(K_Off, off);
        }

        public static bool IsOff(SettlementBanner b)
        {
            ZNetView nv = b.NView;
            return nv != null && nv.IsValid() && nv.GetZDO().GetBool(K_Off, false);
        }

        /// <summary>For villager_debug.</summary>
        public static string Describe()
        {
            if (!Net.IsServer) return "decided by the server";
            if (!On) return ZNet.instance != null && ZNet.instance.IsDedicated() ? "off (KeepLoadedServer)" : "off on this game (KeepLoadedHost)";
            return $"{Settlements} settlement{(Settlements == 1 ? "" : "s")} kept running " +
                   $"{(s_viaFgn ? $"through FGN's keep-alive ({Fgn.Areas} areas; {Fgn.SampleState()})" : $"in {Zones} zones")}, {Workers} workers out beyond them" +
                   $"{(Skipped > 0 ? $", {Skipped} more over KeepLoadedMax" : "")}; took charge of {Claimed} objects last pass";
        }
    }

    /// <summary>0.74.0: villager_keeploaded [on|off] for the settlement you stand in.</summary>
    internal class KeepLoadedCommand : Jotunn.Entities.ConsoleCommand
    {
        public override string Name => "villager_keeploaded";
        public override string Help => "Whether the settlement you stand in keeps running while nobody is near (on a server with KeepLoadedServer on). Usage: villager_keeploaded [on|off]";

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
