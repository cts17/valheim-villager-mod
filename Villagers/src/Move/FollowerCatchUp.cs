using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.30.0: a follower left behind comes to you on its own (idea from Innangard's "teleport back when left behind";
    /// written fresh here). It works like the call key, without the key:
    ///  - Every 3 s, while you're on firm ground (not on a ship, swimming, in the air, teleporting or dead), your game
    ///    tells everyone where you are.
    ///  - Whoever runs each of your followers looks at how far it is. One that has been more than CatchUpDistance
    ///    behind for 4 s or more is moved to just behind you. The server does the same for followers in areas nobody
    ///    has loaded.
    ///  - Followers further than CatchUpMaxDistance stay put, so one left on the far side of a portal (carrying ore,
    ///    say) doesn't skip the portal rules. The call key still brings everyone.
    ///  - Waiting villagers and knocked-out ones never move.
    /// </summary>
    internal static class FollowerCatchUp
    {
        public const string Rpc = "VLG_CatchUp";
        private const float Every = 3f;
        private const float BehindFor = 4f;

        private static float s_next;
        private static readonly Dictionary<ZDOID, Vector2> s_behindSince = new Dictionary<ZDOID, Vector2>(); // x: since, y: last seen behind

        internal static void ResetWorld()
        {
            s_next = 0f;
            s_behindSince.Clear();
        }

        public static void Register()
        {
            ZRoutedRpc.instance.Register<long, Vector3, Vector3>(Rpc, RPC_CatchUp);
        }

        /// <summary>Every frame on your own game (from Plugin.Update).</summary>
        public static void Tick(Player p)
        {
            if (!VillagerConfig.FollowerCatchUp.Value || ZRoutedRpc.instance == null) return;
            if (Time.time < s_next) return;
            s_next = Time.time + Every;
            if (!SafeToCome(p)) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, Rpc, p.GetPlayerID(), p.transform.position, p.transform.forward);
        }

        /// <summary>Only where a follower can stand behind you.</summary>
        private static bool SafeToCome(Player p)
        {
            if (p == null || p.IsDead() || p.IsTeleporting() || !p.IsOnGround() || p.IsSwimming() || p.InWater()) return false;
            if (p.GetStandingOnShip() != null || p.IsAttached()) return false;
            return true;
        }

        private static void RPC_CatchUp(long sender, long playerId, Vector3 pos, Vector3 forward)
        {
            if (!VillagerConfig.FollowerCatchUp.Value) return;
            float near = Mathf.Max(15f, VillagerConfig.CatchUpDistance.Value);
            float far = Mathf.Max(near, VillagerConfig.CatchUpMaxDistance.Value);
            float now = Time.time;
            var names = new List<string>();

            foreach (Villager v in Villager.Instances.ToList())
            {
                if (v == null || !v.IsValid || !v.IsRunHere || v.OwnerId != playerId) continue;
                ZDOID id = v.Zdo.m_uid;
                float d = Vector3.Distance(v.transform.position, pos);
                if (v.CurrentMode != Villager.Mode.Follow || v.IsDown || d <= near || d > far
                    || (v.m_brain != null && v.m_brain.ActiveName == "tombstone")) // 0.32.0: not while going to their tombstone
                { s_behindSince.Remove(id); continue; }
                if (!Behind(id, now)) continue;
                v.m_pose.Release(false);
                v.StopMoving();
                v.TeleportTo(Villager.SpotBehind(pos, forward));
                s_behindSince.Remove(id);
                names.Add(v.VName);
                if (VLog.On) VLog.Job(v, "travel", $"was {d:0} m behind, came to its leader");
            }

            // The server moves followers in areas nobody has loaded, in the save data.
            if (Net.IsServer && ZNetScene.instance != null)
            {
                List<ZDO> all = Ownership.AllVillagers;
                if (all != null)
                    foreach (ZDO z in all)
                    {
                        if (z == null || ZNetScene.instance.FindInstance(z.m_uid) != null) continue;
                        if (z.GetLong(Villager.K_Owner, 0L) != playerId) continue;
                        float d = Vector3.Distance(z.GetPosition(), pos);
                        bool down = z.GetLong(KnockOut.K_DownAt, 0L) != 0L;
                        if (z.GetInt(Villager.K_Mode, 0) != (int)Villager.Mode.Follow || down || d <= near || d > far) { s_behindSince.Remove(z.m_uid); continue; }
                        if (!Behind(z.m_uid, now)) continue;
                        if (!Villager.MoveUnloadedFollower(z.m_uid, playerId, pos, forward)) continue;
                        s_behindSince.Remove(z.m_uid);
                        names.Add(z.GetString(Villager.K_Name, "Villager"));
                    }
            }

            if (names.Count == 1) Net.Tell(playerId, $"{names[0]} was left behind and came to you");
            else if (names.Count > 1) Net.Tell(playerId, $"{names.Count} villagers were left behind and came to you");
        }

        /// <summary>True once this follower has been too far behind for long enough; starts the clock otherwise.</summary>
        private static bool Behind(ZDOID id, float now)
        {
            // A gap in the checks (you were on a ship, say) starts the clock again.
            if (!s_behindSince.TryGetValue(id, out Vector2 t) || now - t.y > Every * 2.5f)
            {
                s_behindSince[id] = new Vector2(now, now);
                return false;
            }
            s_behindSince[id] = new Vector2(t.x, now);
            return now - t.x >= BehindFor;
        }
    }
}
