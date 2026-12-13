using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Decides which game runs each villager (0.3.2: dynamic instead of always the server).
    ///
    /// The server decides, once a second, for every villager that has a player near it:
    /// 1. A willing PC that already runs it keeps it while its player is within KeepRange (no flip-flopping at the edge).
    /// 2. Otherwise the nearest willing PC within ClaimRange gets it.
    /// 3. Otherwise the server runs it, if it can (local world, or a dedicated server with Serverbound).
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
        public const string WhyAskRpc = "VLG_WhyAsk";   // 0.17.1: a PC asks the server why it runs a villager
        public const string WhyIsRpc = "VLG_WhyIs";     // 0.17.1: the server's answer
        internal static readonly int K_Why = "vlg_why".GetStableHashCode();        // up to 0.17.0 the reason was written here; now only cleared

        private const string K_Pack = "vlg_pack";
        private static readonly int K_PackOpen = "vlg_open".GetStableHashCode();

        private static readonly Dictionary<long, bool> s_willing = new Dictionary<long, bool>();
        private static readonly Dictionary<ZDOID, float> s_lastHand = new Dictionary<ZDOID, float>();
        private static readonly Dictionary<ZDOID, List<float>> s_hands = new Dictionary<ZDOID, List<float>>();
        private static readonly Dictionary<ZDOID, float> s_pausedUntil = new Dictionary<ZDOID, float>();
        // 0.17.1: the server's reasons stay in its memory. Writing them into the villager's ZDO (which a PC usually owns)
        // sent an update every second for every villager near a player, and two games writing the same ZDO can lose
        // each other's changes. PCs ask for a reason when villager_debug wants it.
        private static readonly Dictionary<ZDOID, string> s_why = new Dictionary<ZDOID, string>();
        private static readonly Dictionary<ZDOID, KeyValuePair<float, string>> s_answers = new Dictionary<ZDOID, KeyValuePair<float, string>>();
        private static readonly Dictionary<ZDOID, float> s_asked = new Dictionary<ZDOID, float>();
        private static readonly ZdoScan s_scan = new ZdoScan(VillagerPrefab.PrefabName);
        private static float s_timer;

        /// <summary>0.21.0: every villager in the world, for the villager list (server; null until the first pass).</summary>
        internal static List<ZDO> AllVillagers => s_scan.Ready ? s_scan.Last : null;

        private static bool? s_sent;
        private static float s_sendTimer;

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
            ZRoutedRpc.instance.Register<long, long>(WhyAskRpc, RPC_WhyAsk);
            ZRoutedRpc.instance.Register<long, long, string>(WhyIsRpc, RPC_WhyIs);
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
            if (!s_willing.TryGetValue(sender, out bool old) || old != willing)
                Plugin.Log.LogInfo($"Villagers: {Net.PeerName(sender)} {(willing ? "will" : "won't")} run villagers");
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
            foreach (ZDO z in s_scan.Last)
            {
                if (z == null) continue;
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
                    // A PC that hasn't said anything yet (older version, still loading) counts as willing, like vanilla.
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
            // 0.76.0: on a hosted or single-player world, only where this game has the villager loaded (round its player, or
            // a settlement kept running). Elsewhere the game gives it straight back to nobody, and it went round and round.
            bool serverCan = Net.ServerCanRun && (ZNet.instance.IsDedicated()
                || ZNetScene.InActiveArea(pos, ZNet.instance.GetReferencePosition()) || KeepLoaded.Covers(pos));
            float now = Time.time;

            if (s_pausedUntil.TryGetValue(z.m_uid, out float until) && now < until)
            {
                SetWhy(z, $"changed hands too often; left with {Net.RunnerLabel(owner)} for a few minutes");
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
                    SetWhy(z, $"{current.Value.Name} is willing and {d:0} m away (kept until {keep:0} m)");
                    FollowPack(z);
                    return;
                }
            }

            // The dedicated server itself, while it's still the best choice, also keeps it for a moment after a hand-off.
            if (recentlyHanded && owner != 0L && (owner != server || serverCan))
            {
                SetWhy(z, $"handed to {Net.RunnerLabel(owner)} a moment ago");
                FollowPack(z);
                return;
            }

            // 2. The nearest willing PC.
            if (best.HasValue)
            {
                if (best.Value.Uid != owner) Hand(z, best.Value.Uid, $"{best.Value.Name} is willing and {bestDist:0} m away");
                else SetWhy(z, $"{best.Value.Name} is willing and {bestDist:0} m away");
                FollowPack(z);
                return;
            }

            // 3. The server.
            if (serverCan)
            {
                string why = $"no willing PC within {claim:0} m, so the server runs it";
                if (owner != server) Hand(z, server, why);
                else SetWhy(z, why);
                FollowPack(z);
                return;
            }

            // 4. The game's own rule.
            SetWhy(z, owner == 0L
                ? "nobody runs it yet; the game will pick a nearby PC"
                : $"no willing PC near and this server can't run villagers, so {Net.RunnerLabel(owner)} keeps it");
            FollowPack(z);
        }

        private static void Hand(ZDO z, long uid, string why)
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

            long before = z.GetOwner();
            z.SetOwner(uid);
            s_lastHand[z.m_uid] = now;
            SetWhy(z, why);
            if (VLog.On)
                Plugin.Log.LogInfo($"[runner] {z.GetString("vlg_name", "a villager")}: {Net.RunnerLabel(before)} -> {Net.RunnerLabel(uid)} ({why})");
        }

        /// <summary>The pack goes wherever the villager is run, unless someone has it open.</summary>
        private static void FollowPack(ZDO villager)
        {
            ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(villager, K_Pack));
            if (pack == null) return;
            long vOwner = villager.GetOwner();
            long pOwner = pack.GetOwner();

            if (pack.GetInt(K_PackOpen, 0) == 1)
            {
                // Open, but whoever opened it has left the game: it's free again.
                bool openerGone = pOwner == 0L || (pOwner != Net.MyUid && ZNet.instance.GetPeer(pOwner) == null);
                if (!openerGone) return;
                pack.Set(K_PackOpen, 0);
            }
            if (vOwner != 0L && pOwner != vOwner) pack.SetOwner(vOwner);
        }

        private static void SetWhy(ZDO z, string why)
        {
            s_why[z.m_uid] = why;
            // Clear the reason older versions wrote, once, when the server owns the ZDO and may write it.
            if (z.IsOwner() && z.GetString(K_Why, "") != "") z.Set(K_Why, "");
        }

        // ---------- 0.17.1: the reason, for villager_debug ----------

        /// <summary>
        /// The server's reason for who runs this villager. On the server it's read straight away; on a PC the first call
        /// asks the server, and the answer is printed to the console when it comes (and returned by the next call).
        /// </summary>
        public static string WhyFor(ZDOID id)
        {
            if (id == ZDOID.None) return "not decided yet";
            if (Net.IsServer) return s_why.TryGetValue(id, out string w) ? w : "not decided yet";
            if (s_answers.TryGetValue(id, out var a) && Time.time - a.Key < 10f) return a.Value;
            if (!s_asked.TryGetValue(id, out float at) || Time.time - at > 2f)
            {
                s_asked[id] = Time.time;
                ZRoutedRpc.instance?.InvokeRoutedRPC(Net.ServerUid, WhyAskRpc, id.UserID, (long)id.ID);
            }
            return a.Value != null ? a.Value + " (a moment ago; asked the server again)" : "asked the server (answer below)";
        }

        private static void RPC_WhyAsk(long sender, long user, long id)
        {
            if (!Net.IsServer) return;
            var zid = new ZDOID(user, (uint)id);
            string why = s_why.TryGetValue(zid, out string w) ? w : "not decided yet";
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, WhyIsRpc, user, id, why);
        }

        private static void RPC_WhyIs(long sender, long user, long id, string why)
        {
            var zid = new ZDOID(user, (uint)id);
            bool waited = s_asked.Remove(zid);
            s_answers[zid] = new KeyValuePair<float, string>(Time.time, why);
            if (!waited) return;
            ZDO z = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(zid) : null;
            string name = z != null ? z.GetString("vlg_name", "a villager") : "a villager";
            string line = $"{name} is run by {Net.RunnerLabel(z != null ? z.GetOwner() : 0L)} because {why}";
            global::Console.instance?.Print(line);
            Plugin.Log.LogInfo("[villager_debug] " + line);
        }

        /// <summary>0.17.1: leaving a world.</summary>
        internal static void ResetWorld()
        {
            s_willing.Clear();
            s_lastHand.Clear();
            s_hands.Clear();
            s_pausedUntil.Clear();
            s_why.Clear();
            s_answers.Clear();
            s_asked.Clear();
            s_scan.Reset();
            s_timer = 0f;
            s_sent = null;
            s_sendTimer = 0f;
        }
    }
}
