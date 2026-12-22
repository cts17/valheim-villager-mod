using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Decides which game runs each villager.
    ///
    /// The server decides, once a second, for every villager that has a player near it:
    /// 1. A willing PC that already runs it keeps it while its player is within KeepRange (no flip-flopping at the edge).
    /// 2. Otherwise the nearest willing PC within ClaimRange gets it.
    /// 3. Otherwise the server runs it, if it can (local world, or a dedicated server that has built it: see Net.ServerCanRun).
    /// 4. Otherwise the game's own rule applies (some nearby PC, willing or not).
    /// A villager isn't handed on again within MinHoldSeconds of its last hand-off, and one that changes hands
    /// 6 times in a minute is left where it is for 5 minutes (with a warning in the log), so we never fight
    /// another mod over it. Its pack goes along with it, unless someone has the pack open.
    ///
    /// Each PC tells the server whether it's willing (config RunVillagersOnThisPC).
    /// </summary>
    internal static class Ownership
    {
        public const string WillingRpc = "VLG_Willing";

        private const string K_Pack = "vlg_pack";
        private static readonly int K_PackOpen = "vlg_open".GetStableHashCode();

        private static readonly Dictionary<long, bool> s_willing = new Dictionary<long, bool>();
        private static readonly Dictionary<ZDOID, float> s_lastHand = new Dictionary<ZDOID, float>();
        private static readonly Dictionary<ZDOID, List<float>> s_hands = new Dictionary<ZDOID, List<float>>();
        private static readonly Dictionary<ZDOID, float> s_pausedUntil = new Dictionary<ZDOID, float>();
        private static readonly Dictionary<ZDOID, PackHeld> s_packHeld = new Dictionary<ZDOID, PackHeld>();
        private static readonly ZdoScan s_scan = new ZdoScan(VillagerPrefab.PrefabName, 2f); // a pause between passes over the world
        private static float s_timer;

        /// <summary>Every villager in the world, for the villager list (server; null until the first pass).</summary>
        internal static List<ZDO> AllVillagers => s_scan.Ready ? s_scan.Last : null;

        private static bool? s_sent;
        private static float s_sendTimer;

        /// <summary>How long a pack may sit with a player who doesn't run its villager, before the server takes it back.</summary>
        private const float PackGrace = 3f;

        private struct PackHeld
        {
            public long Owner;
            public float Since;
        }

        private struct Runner
        {
            public long Uid;
            public Vector3 Pos;
            public string Name;
            public bool Willing;
        }

        public static void RegisterRpcs()
        {
            ZRoutedRpc.instance.Register<bool>(WillingRpc, RPC_Willing);
            s_sent = null;
        }

        // ---------- every game: tell the server whether this PC is willing ----------

        public static bool WillingHere => VillagerConfig.RunOnThisPC == null || VillagerConfig.RunOnThisPC.Value;

        public static void ClientTick()
        {
            if (ZNet.instance == null || ZRoutedRpc.instance == null || Player.m_localPlayer == null) return;
            bool willing = WillingHere;
            if (Net.IsServer)
            {
                s_willing[Net.MyUid] = willing;
                return;
            }
            s_sendTimer -= Time.deltaTime;
            if (s_sent == willing && s_sendTimer > 0f) return;
            // Sent on change, and every 20 seconds so a restarted server learns it again.
            s_sendTimer = 20f;
            s_sent = willing;
            ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, WillingRpc, willing);
        }

        private static void RPC_Willing(long sender, bool willing)
        {
            if (!Net.IsServer) return;
            s_willing[sender] = willing;
        }

        // ---------- server: decide ----------

        public static void ServerTick()
        {
            if (ZDOMan.instance == null || ZNet.instance == null) return;
            s_scan.Step();
            s_timer -= Time.deltaTime;
            if (s_timer > 0f || !s_scan.Ready) return;
            s_timer = 1f;

            List<Runner> runners = Runners();
            if (runners.Count == 0) return;
            int villager = VillagerPrefab.PrefabName.GetStableHashCode();
            foreach (ZDO z in s_scan.Last)
            {
                // the game reuses a destroyed object's record for the next new one, so an entry can be something else by now
                if (z == null || !z.IsValid() || z.GetPrefab() != villager) continue;
                try { Decide(z, runners); }
                catch (System.Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't decide who runs a villager: {e.Message}"); }
            }
        }

        private static List<Runner> Runners()
        {
            var list = new List<Runner>();
            foreach (ZNetPeer peer in ZNet.instance.GetPeers())
            {
                if (peer == null || !peer.IsReady()) continue;
                list.Add(new Runner
                {
                    Uid = peer.m_uid,
                    Pos = peer.m_refPos,
                    Name = peer.m_playerName,
                    // A PC that hasn't said anything yet (still loading) counts as willing, like vanilla.
                    Willing = !s_willing.TryGetValue(peer.m_uid, out bool w) || w,
                });
            }
            Player me = Player.m_localPlayer;
            if (me != null)
                list.Add(new Runner { Uid = Net.MyUid, Pos = me.transform.position, Name = me.GetPlayerName(), Willing = true });
            return list;
        }

        private static void Decide(ZDO z, List<Runner> runners)
        {
            Vector3 pos = z.GetPosition();
            float keep = Mathf.Max(5f, VillagerConfig.KeepRange.Value);
            float claim = Mathf.Clamp(VillagerConfig.ClaimRange.Value, 5f, keep);

            // Far from every player: nothing runs it anyway. Leave it alone.
            bool anyoneNear = false;
            foreach (Runner r in runners)
                if (Vector3.Distance(r.Pos, pos) <= keep * 2f) { anyoneNear = true; break; }
            if (!anyoneNear) { FollowPack(z); return; }

            long owner = z.GetOwner();
            long server = Net.MyUid;
            // on a hosted or single-player world, only where this game has the villager loaded (round its player, or
            // a settlement kept running). Elsewhere the game gives it straight back to nobody, and it went round and round.
            // A dedicated server only once it has built the villager: owning one it hasn't would leave it frozen, and a
            // networking mod's own safety net (Oris / FGN hand a server-owned creature with no instance to the nearby player)
            // would hand it straight back.
            bool serverCan = Net.ServerCanRun && (ZNet.instance.IsDedicated()
                ? ZNetScene.instance != null && ZNetScene.instance.FindInstance(z) != null
                : ZNetScene.InActiveArea(pos, ZNet.instance.GetReferencePosition()) || KeepLoaded.Covers(pos));
            float now = Time.time;

            if (s_pausedUntil.TryGetValue(z.m_uid, out float until) && now < until)
            {
                FollowPack(z);
                return;
            }

            Runner? current = null;
            foreach (Runner r in runners) if (r.Uid == owner) { current = r; break; }

            Runner? best = null;
            float bestDist = float.MaxValue;
            foreach (Runner r in runners)
            {
                if (!r.Willing || (r.Uid == server && ZNet.instance.IsDedicated())) continue;
                float d = Vector3.Distance(r.Pos, pos);
                if (d <= claim && d < bestDist) { best = r; bestDist = d; }
            }

            bool recentlyHanded = s_lastHand.TryGetValue(z.m_uid, out float last) && now - last < VillagerConfig.MinHoldSeconds.Value;

            // 1. A willing runner nearby keeps it.
            if (current.HasValue && current.Value.Willing && !(current.Value.Uid == server && ZNet.instance.IsDedicated()))
            {
                float d = Vector3.Distance(current.Value.Pos, pos);
                if (d <= keep || recentlyHanded)
                {
                    FollowPack(z);
                    return;
                }
            }

            // The dedicated server itself, while it's still the best choice, also keeps it for a moment after a hand-off.
            if (recentlyHanded && owner != 0L && (owner != server || serverCan))
            {
                FollowPack(z);
                return;
            }

            // 2. The nearest willing PC.
            if (best.HasValue)
            {
                if (best.Value.Uid != owner) Hand(z, best.Value.Uid);
                FollowPack(z);
                return;
            }

            // 3. The server: a dedicated one only where no player's game has the place loaded. With a networking mod's
            // Server-Side Simulation on, villagers are left out of it, so it gives them straight back to a player who
            // covers them: the two traded them every ten seconds, and each trade made the worker start over.
            if (serverCan && !(ZNet.instance.IsDedicated() && PlayerCovers(pos, runners)))
            {
                if (owner != server) Hand(z, server);
                FollowPack(z);
                return;
            }

            // 4. The game's own rule.
            FollowPack(z);
        }

        /// <summary>Whether any player's game has this place loaded, near or not, willing or not.</summary>
        private static bool PlayerCovers(Vector3 pos, List<Runner> runners)
        {
            foreach (Runner r in runners)
                if (r.Uid != Net.MyUid && ZDOMan.instance.IsInPeerActiveArea(pos, r.Uid)) return true;
            return false;
        }

        private static void Hand(ZDO z, long uid)
        {
            float now = Time.time;
            if (!s_hands.TryGetValue(z.m_uid, out List<float> times)) s_hands[z.m_uid] = times = new List<float>();
            times.RemoveAll(t => now - t > 60f);
            times.Add(now);
            if (times.Count >= 6)
            {
                s_pausedUntil[z.m_uid] = now + 300f;
                times.Clear();
                Plugin.Log.LogWarning($"Villagers: {z.GetString("vlg_name", "a villager")} keeps changing hands (another mod may be moving it). " +
                                      $"Leaving it with {Net.RunnerLabel(z.GetOwner())} for 5 minutes.");
                return;
            }

            z.SetOwner(uid);
            s_lastHand[z.m_uid] = now;
        }

        /// <summary>
        /// The pack goes wherever the villager is run, unless someone has it open. A player who opens it owns it a moment
        /// before their game's word that it's open arrives here, so a pack in a player's hands gets a few seconds first:
        /// taken back in between, what they moved in the open window was doubled or lost.
        /// </summary>
        private static void FollowPack(ZDO villager)
        {
            ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(villager, K_Pack));
            if (pack == null) return;
            long vOwner = villager.GetOwner();
            long pOwner = pack.GetOwner();

            if (pack.GetInt(K_PackOpen, 0) == 1)
            {
                if (VillagerPack.HeldOpen(pack)) { s_packHeld.Remove(pack.m_uid); return; }
                pack.Set(K_PackOpen, 0); // whoever opened it has left the game: it's free again
            }
            if (vOwner == 0L || pOwner == vOwner) { s_packHeld.Remove(pack.m_uid); return; }

            bool withPlayer = pOwner != 0L && (pOwner == Net.MyUid ? !ZNet.instance.IsDedicated() : ZNet.instance.GetPeer(pOwner) != null);
            if (withPlayer)
            {
                float now = Time.time;
                if (!s_packHeld.TryGetValue(pack.m_uid, out PackHeld held) || held.Owner != pOwner)
                {
                    s_packHeld[pack.m_uid] = new PackHeld { Owner = pOwner, Since = now };
                    return;
                }
                if (now - held.Since < PackGrace) return;
            }
            s_packHeld.Remove(pack.m_uid);
            pack.SetOwner(vOwner);
        }

        /// <summary>Leaving a world.</summary>
        internal static void ResetWorld()
        {
            s_willing.Clear();
            s_lastHand.Clear();
            s_hands.Clear();
            s_pausedUntil.Clear();
            s_packHeld.Clear();
            s_scan.Reset();
            s_timer = 0f;
            s_sent = null;
            s_sendTimer = 0f;
        }
    }
}
