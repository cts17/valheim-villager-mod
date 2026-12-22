using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A follower left behind comes to you on its own (idea from Innangard's "teleport back when left behind";
    /// written fresh here). It works like the call key, without the key.
    ///
    /// Keener, and it lands them somewhere sensible.
    ///  - Every CatchUpCheckSeconds (1 s), while you're on firm ground (not on a ship, swimming, in the air, teleporting
    ///    or dead), your game picks a free spot near you (10 m ahead of you and 45 degrees to one side first,
    ///    behind you only when there's no room there; on your floor, out of water, fire and lava, no wall between, the
    ///    fewest enemies close by) and tells everyone where you are and where that spot is.
    ///  - Whoever runs each of your followers looks at how far it is. It comes to that spot when it has been more than
    ///    CatchUpDistance behind for CatchUpFarSeconds (even mid-fight: you've gone), or more than CatchUpStuckDistance
    ///    away without getting 2 m closer for CatchUpStuckSeconds (stuck, or you're outrunning it; not while it's
    ///    fighting near you). The server does the same for followers in areas nobody has loaded.
    ///  - It stays put while it's finishing off a nearly dead enemy, or fighting what you pointed at.
    ///  - Followers further than CatchUpMaxDistance stay put, so one left on the far side of a portal (carrying ore,
    ///    say) doesn't skip the portal rules. Nor does one in a dungeon or house interior while you're outside, or the
    ///    other way round (the dungeon door brings them). The call key still brings everyone.
    ///  - Waiting villagers, knocked-out ones and ones whose pack someone has open never move.
    ///  - Once there, it leaves any fight it was in and sprints for a while (CatchUpSprint).
    ///  - Each follower has its own slot: the first ahead of you on the left, the second ahead on the right,
    ///    the third a little behind on the left, the fourth a little behind on the right. No message when they come.
    /// </summary>
    internal static class FollowerCatchUp
    {
        public const string Rpc = "VLG_CatchUp3"; // one landing spot for each slot
        private const int Slots = 4;

        /// <summary>The game puts dungeon and house interiors this high up (what Character.InInterior tests).</summary>
        internal const float InteriorHeight = 4000f;

        private const float NoSpotY = -100000f; // "your game found no free spot": land behind you as before
        private const float Progress = 2f;      // metres closer that count as getting somewhere

        private struct Track { public float FarSince, StillSince, Best, Seen; }

        private static float s_next;
        private static readonly Dictionary<ZDOID, Track> s_track = new Dictionary<ZDOID, Track>();
        private static readonly List<Villager> s_list = new List<Villager>();
        private static readonly List<string> s_names = new List<string>();

        internal static void ResetWorld()
        {
            s_next = 0f;
            s_track.Clear();
            s_list.Clear();
            s_names.Clear();
            s_hostiles.Clear();
        }

        public static void Register()
        {
            ZRoutedRpc.instance.Register<ZPackage>(Rpc, RPC_CatchUp);
        }

        private static float CheckEvery => Mathf.Clamp(VillagerConfig.CatchUpCheckSeconds.Value, 0.3f, 5f);

        /// <summary>Every frame on your own game (from Plugin.Update).</summary>
        public static void Tick(Player p)
        {
            if (!VillagerConfig.FollowerCatchUp.Value || ZRoutedRpc.instance == null) return;
            if (Time.time < s_next) return;
            if (!SafeToCome(p)) { s_next = Time.time + 0.25f; return; } // a jump: look again in a moment
            s_next = Time.time + CheckEvery;
            Vector3 pos = p.transform.position;
            Vector3 fwd = p.transform.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            Vector3 spot = PickSpot(p, pos, fwd, out Vector3 found) ? found : new Vector3(pos.x, NoSpotY, pos.z);
            // and a spot for each of the four slots (ahead left, ahead right, behind left, behind right)
            ZPackage pkg = new ZPackage();
            pkg.Write(p.GetPlayerID());
            pkg.Write(pos);
            pkg.Write(fwd);
            pkg.Write(spot);
            pkg.Write(Slots);
            for (int slot = 0; slot < Slots; slot++)
                pkg.Write(PickSlot(pos, fwd, slot, out Vector3 at) ? at : new Vector3(pos.x, NoSpotY, pos.z));
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, Rpc, pkg);
        }

        /// <summary>The slot's own spot: its first distance with room, then closer in. False when none has room.</summary>
        private static bool PickSlot(Vector3 pos, Vector3 fwd, int slot, out Vector3 spot)
        {
            spot = Vector3.zero;
            bool outdoors = pos.y < InteriorHeight;
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
            Villager.SlotDir(slot, out float angle, out _);
            float[] dists = Villager.SlotDistances(slot);
            for (int i = 0; i < dists.Length; i++)
            {
                Vector3 at = pos + Quaternion.Euler(0f, angle, 0f) * fwd * dists[i];
                if (!Free(pos, at, slot <= 1 ? 3f : 1.2f, outdoors, water, out Vector3 g)) continue;
                spot = g + Vector3.up * 0.2f;
                return true;
            }
            return false;
        }

        /// <summary>Only where a follower can stand behind you.</summary>
        private static bool SafeToCome(Player p)
        {
            if (p == null || p.IsDead() || p.IsTeleporting() || !p.IsOnGround() || p.IsSwimming() || p.InWater()) return false;
            if (p.GetStandingOnShip() != null || p.IsAttached()) return false;
            return true;
        }

        // ---------- the landing spot, picked on the leader's game (it has the ground there loaded) ----------

        private static readonly float[] s_rings = { 2.5f, 4f, 6f };
        private static readonly List<Vector3> s_hostiles = new List<Vector3>();
        private const float EnemyNear = 6f;

        /// <summary>
        /// A free spot near you: on your floor, not under water, not in fire or lava, no wall between, fewest enemies
        /// within 6 m. Behind you first, then to the sides, then in front. False when there's no room at all.
        /// </summary>
        private static bool PickSpot(Player p, Vector3 pos, Vector3 fwd, out Vector3 spot)
        {
            spot = Vector3.zero;
            GatherHostiles(p, pos);
            bool outdoors = pos.y < InteriorHeight;
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
            Vector3 back = -fwd;
            bool found = false;
            float best = float.MaxValue;
            // ahead of you and to one side first, 45 degrees off your forward: 10 m, then 8, then 6 (turn about,
            // so a second catch-up lands on the other side). Behind you only when none of those has room.
            s_side = !s_side;
            for (int ri = 0; ri < s_ahead.Length; ri++)
                for (int k = 0; k < 2; k++)
                {
                    float angle = ((k == 0) == s_side ? 45f : -45f);
                    Vector3 at = pos + Quaternion.Euler(0f, angle, 0f) * fwd * s_ahead[ri];
                    if (!Free(pos, at, 3f, outdoors, water, out Vector3 g)) continue;
                    int enemies = EnemiesNear(g);
                    float score = enemies * 20f + ri * 0.5f + k * 0.1f;
                    if (score < best) { best = score; spot = g + Vector3.up * 0.2f; found = true; }
                    if (enemies == 0) return true;
                }
            for (int ri = 0; ri < s_rings.Length; ri++)
            {
                float r = s_rings[ri];
                for (int i = 0; i < 8; i++)
                {
                    float angle = (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 45f; // 0, -45, 45, -90, 90, -135, 135, 180
                    Vector3 dir = Quaternion.Euler(0f, angle, 0f) * back;
                    Vector3 at = pos + dir * r;
                    if (!Free(pos, at, 1.2f, outdoors, water, out Vector3 g)) continue;
                    int enemies = EnemiesNear(g);
                    float score = enemies * 20f + r + i * 0.1f;
                    if (score < best) { best = score; spot = g + Vector3.up * 0.2f; found = true; }
                    if (enemies == 0) return true; // the first quiet spot in this order is the one
                }
            }
            return found;
        }

        private static readonly float[] s_ahead = { Villager.AheadDistance, 8f, 6f };
        private static bool s_side;

        /// <summary>
        /// Room to stand at this spot: ground within maxDy of your height, not steep, not under water, not in fire or
        /// lava, nothing in the way of a body, and no wall between it and you.
        /// </summary>
        private static bool Free(Vector3 pos, Vector3 at, float maxDy, bool outdoors, float water, out Vector3 g)
        {
            g = Vector3.zero;
            if (!Physics.Raycast(new Vector3(at.x, pos.y + maxDy + 0.4f, at.z), Vector3.down, out RaycastHit hit, maxDy * 2f + 0.8f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) return false;
            g = hit.point;
            if (Mathf.Abs(g.y - pos.y) > maxDy || hit.normal.y < 0.7f) return false;
            if (outdoors && g.y < water - 0.3f) return false; // they'd land in the water
            if (Physics.CheckCapsule(g + Vector3.up * 0.5f, g + Vector3.up * 1.7f, 0.35f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) return false;
            if (FireZones.Inside(g, out _) || Lava.At(g)) return false;
            Vector3 eye = g + Vector3.up;
            Vector3 toYou = pos + Vector3.up - eye;
            float len = toYou.magnitude - 0.5f;
            if (len > 0.05f && Physics.Raycast(eye, toYou.normalized, len, Mover.SolidMask, QueryTriggerInteraction.Ignore)) return false; // a wall between
            return true;
        }

        /// <summary>Hostile creatures within 20 m of you, from this frame's character list (one list, kept).</summary>
        private static void GatherHostiles(Player p, Vector3 pos)
        {
            s_hostiles.Clear();
            List<Nearby.Entry> all = Nearby.All;
            for (int i = 0; i < all.Count; i++)
            {
                Nearby.Entry e = all[i];
                if (e.C == null || e.Player || e.Villager || e.C.IsDead()) continue;
                if ((e.Pos - pos).sqrMagnitude > 400f) continue;
                bool enemy;
                try { enemy = BaseAI.IsEnemy(p, e.C); }
                catch { enemy = false; }
                if (enemy) s_hostiles.Add(e.Pos);
            }
        }

        private static int EnemiesNear(Vector3 at)
        {
            int n = 0;
            for (int i = 0; i < s_hostiles.Count; i++)
                if ((s_hostiles[i] - at).sqrMagnitude < EnemyNear * EnemyNear) n++;
            return n;
        }

        // ---------- the followers, on whichever game runs them ----------

        private static readonly Vector3[] s_spread =
        {
            Vector3.zero, new Vector3(0.9f, 0f, 0f), new Vector3(-0.9f, 0f, 0f), new Vector3(0f, 0f, 0.9f), new Vector3(0f, 0f, -0.9f),
        };

        /// <summary>The spot for the n-th follower landing this round: the spot itself, or a step beside it if that's free.</summary>
        private static Vector3 Spread(Vector3 spot, int n)
        {
            if (n <= 0) return spot;
            Vector3 at = spot + s_spread[1 + (n - 1) % 4] * (1 + (n - 1) / 4);
            if (Physics.CheckCapsule(at + Vector3.up * 0.3f, at + Vector3.up * 1.5f, 0.35f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) return spot;
            return at;
        }

        private static readonly Vector3[] s_slotSpots = new Vector3[Slots];

        /// <summary>Where this follower lands: its slot's spot, else beside the free spot your game found, else its slot here.</summary>
        private static Vector3 LandAt(ZDOID id, long playerId, Vector3 pos, Vector3 forward, Vector3 spot, bool hasSpot, int landed)
        {
            int slot = Villager.FollowerSlot(id, playerId);
            if (slot >= 0 && slot < Slots && s_slotSpots[slot].y > NoSpotY * 0.5f) return s_slotSpots[slot];
            if (slot >= Slots) return Villager.SlotSpot(pos, forward, slot);
            return hasSpot ? Spread(spot, landed) : Villager.SlotSpot(pos, forward, Mathf.Max(0, slot));
        }

        private static void RPC_CatchUp(long sender, ZPackage pkg)
        {
            if (!VillagerConfig.FollowerCatchUp.Value || pkg == null) return;
            long playerId;
            Vector3 pos, forward, spot;
            try
            {
                playerId = pkg.ReadLong();
                pos = pkg.ReadVector3();
                forward = pkg.ReadVector3();
                spot = pkg.ReadVector3();
                int n = pkg.ReadInt();
                for (int i = 0; i < Slots; i++) s_slotSpots[i] = new Vector3(0f, NoSpotY, 0f);
                for (int i = 0; i < n; i++)
                {
                    Vector3 at = pkg.ReadVector3();
                    if (i < Slots) s_slotSpots[i] = at;
                }
            }
            catch { return; } // a malformed message
            float near = Mathf.Max(15f, VillagerConfig.CatchUpDistance.Value);
            float far = Mathf.Max(near, VillagerConfig.CatchUpMaxDistance.Value);
            float now = Time.time;
            bool hasSpot = spot.y > NoSpotY * 0.5f;
            bool leaderInside = pos.y > InteriorHeight;
            // you're in a dungeon's entrance room: they wait for you on the main floor (DungeonFloor)
            bool atEntrance = leaderInside && DungeonFloor.InEntrance(pos);
            // you're in a settlement: your companions in it are on a town visit (or about to be), not left behind
            SettlementBanner town = VillagerConfig.TownVisits.Value && !leaderInside ? SettlementBanner.FindCovering(pos) : null;
            int landed = 0;
            s_names.Clear();

            s_list.Clear();
            s_list.AddRange(Villager.Instances); // a copy: teleporting can change who's loaded
            for (int i = 0; i < s_list.Count; i++)
            {
                Villager v = s_list[i];
                if (v == null || !v.IsValid || !v.IsRunHere || v.OwnerId != playerId) continue;
                ZDOID id = v.Zdo.m_uid;
                Vector3 vp = v.transform.position;
                float d = Vector3.Distance(vp, pos);
                if (v.CurrentMode != Villager.Mode.Follow || v.IsDown || d > far || !v.PackReady
                    || Orders.IsOff(v, Orders.K_NoCatchUp) // switched off in their panel
                    || (vp.y > InteriorHeight) != leaderInside
                    || atEntrance
                    || Villager.InTownArea(town, vp, 15f)
                    || (v.m_brain != null && v.m_brain.ActiveName == "tombstone")) // not while going to their tombstone
                { s_track.Remove(id); continue; }
                CombatDriver cd = v.m_combat;
                bool fighting = cd != null && cd.Target != null;
                if (!Due(id, d, near, now, fighting, out string why)) continue;
                if (cd != null && cd.KeepsFight) continue; // finishing it off, or you pointed at it: try again next round

                Vector3 to = LandAt(id, playerId, pos, forward, spot, hasSpot, landed);
                landed++;
                v.m_pose.Release(false);
                v.StopMoving();
                if (fighting && VillagerConfig.BreakOffSeconds.Value > 0f) v.BreakOffFight(); // you've gone, so have they
                v.TeleportTo(to);
                CatchUpSprint.Start(v);
                v.StartDash(playerId); // running on your way at once
                s_track.Remove(id);
                s_names.Add(v.VName);
            }

            // The server moves followers in areas nobody has loaded, in the save data.
            if (Net.IsServer && ZNetScene.instance != null)
            {
                List<ZDO> all = Ownership.AllVillagers;
                if (all != null)
                    for (int i = 0; i < all.Count; i++)
                    {
                        ZDO z = all[i];
                        if (z == null || ZNetScene.instance.FindInstance(z.m_uid) != null) continue;
                        if (z.GetLong(Villager.K_Owner, 0L) != playerId) continue;
                        Vector3 zp = z.GetPosition();
                        float d = Vector3.Distance(zp, pos);
                        bool down = z.GetLong(KnockOut.K_DownAt, 0L) != 0L;
                        if (z.GetInt(Villager.K_Mode, 0) != (int)Villager.Mode.Follow || down || d > far
                            || z.GetInt(Orders.K_NoCatchUp, 0) != 0
                            || atEntrance || (zp.y > InteriorHeight) != leaderInside
                            || Villager.InTownArea(town, zp, 15f)) { s_track.Remove(z.m_uid); continue; }
                        if (!Due(z.m_uid, d, near, now, false, out _)) continue;
                        Vector3 to = LandAt(z.m_uid, playerId, pos, forward, spot, hasSpot, landed);
                        if (!Villager.MoveUnloadedFollower(z.m_uid, playerId, to)) continue;
                        landed++;
                        CatchUpSprint.Mark(z);
                        s_track.Remove(z.m_uid);
                        s_names.Add(z.GetString(Villager.K_Name, "Villager"));
                    }
            }

            // no message; you see them arrive (the log still says who came, with VillagerLog on)
        }

        /// <summary>
        /// True when this follower should come now: far behind for long enough, or not getting any closer for long
        /// enough. Starts or carries on its clocks otherwise.
        /// </summary>
        private static bool Due(ZDOID id, float d, float near, float now, bool fighting, out string why)
        {
            why = "";
            float stuckAt = VillagerConfig.CatchUpStuckDistance.Value;
            bool stuckOn = stuckAt > 0f;
            if (stuckOn) stuckAt = Mathf.Clamp(stuckAt, 8f, near);
            if (d <= (stuckOn ? stuckAt : near)) { s_track.Remove(id); return false; }

            // A gap in the checks (you were on a ship or swimming, say) starts the clocks again.
            float gap = CheckEvery * 2.5f + 0.5f;
            if (!s_track.TryGetValue(id, out Track t) || now - t.Seen > gap)
            {
                s_track[id] = new Track { FarSince = d > near ? now : -1f, StillSince = now, Best = d, Seen = now };
                return false;
            }
            t.Seen = now;
            if (d > near) { if (t.FarSince < 0f) t.FarSince = now; }
            else t.FarSince = -1f;
            // Getting 2 m closer than ever, or fighting near you, isn't being stuck.
            if (fighting || d < t.Best - Progress) { t.Best = d; t.StillSince = now; }
            s_track[id] = t;

            if (t.FarSince >= 0f && now - t.FarSince >= Mathf.Max(0f, VillagerConfig.CatchUpFarSeconds.Value))
            {
                why = "far behind";
                return true;
            }
            if (stuckOn && !fighting && now - t.StillSince >= Mathf.Max(1f, VillagerConfig.CatchUpStuckSeconds.Value))
            {
                why = "not getting closer";
                return true;
            }
            return false;
        }
    }
}
