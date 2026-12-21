using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The way in to a dungeon, and the main floor behind it.
    ///
    /// Dungeons are put together from rooms, and the one you arrive in (often a stairwell) is where companions got stuck.
    /// So they don't use it: they land in the first room behind it, on the main floor, and wait there while you're still
    /// in the entrance. A companion that ends up in the entrance room is moved on to the main floor too. When you leave,
    /// they come along from there. Where the doorway is comes from the game's own rooms and how they join up; a dungeon
    /// without them (made in one piece) keeps the usual landing in front of you.
    /// </summary>
    internal static class DungeonFloor
    {
        private sealed class Info
        {
            public Room Entrance;
            public Vector3 Door, Dir; // the doorway out of the entrance room, and the way into the next one
        }

        private static readonly List<Info> s_dungeons = new List<Info>();
        private static float s_lookedAt = -100f;
        private static int s_emptyLooks; // searches in a row that found none (a dungeon this can't read stops the quick ones)
        private const int QuickLooks = 8; // 4 s of half-second searches, then every 3 s again

        /// <summary>A companion you called to you stays with you this long, also in the entrance room.</summary>
        private const float CalledSeconds = 60f;

        internal static void ResetWorld() { s_dungeons.Clear(); s_lookedAt = -100f; s_tickAt = 0f; s_emptyLooks = 0; }

        /// <summary>Someone just came through a dungeon door: search quickly again while its rooms load.</summary>
        internal static void LookSoon() { s_emptyLooks = 0; s_lookedAt = -100f; }

        private static bool On => VillagerConfig.DungeonMainFloor.Value;

        /// <summary>
        /// The dungeons loaded here, looked up at most every 3 s and only while someone's inside one. While none is
        /// found, every half second for a few seconds (just through the door, its rooms may still be loading), then every 3 s
        /// again, so a dungeon this can't read isn't searched twice a second for the whole visit.
        /// </summary>
        private static List<Info> All()
        {
            if (Time.time - s_lookedAt < (s_dungeons.Count > 0 || s_emptyLooks >= QuickLooks ? 3f : 0.5f)) return s_dungeons;
            s_lookedAt = Time.time;
            s_dungeons.Clear();
            try
            {
                foreach (DungeonGenerator g in Object.FindObjectsByType<DungeonGenerator>(FindObjectsSortMode.None))
                {
                    Info i = Look(g);
                    if (i != null) s_dungeons.Add(i);
                }
            }
            catch (System.Exception e) { VLog.Once("dungeon-floor", "Couldn't look at the dungeon's rooms: " + e.Message); }
            s_emptyLooks = s_dungeons.Count > 0 ? 0 : s_emptyLooks + 1;
            return s_dungeons;
        }

        private static Info Look(DungeonGenerator g)
        {
            Room[] rooms = g.GetComponentsInChildren<Room>();
            Room entrance = null;
            foreach (Room r in rooms)
                if (r.m_entrance && DungeonWays.Inside(r.transform.position)) { entrance = r; break; }
            if (entrance == null) return null; // not up in the sky (a camp), or its rooms aren't there yet
            Info best = null;
            foreach (RoomConnection c in entrance.GetConnections())
            {
                if (c == null || c.m_entrance) continue;
                Vector3 at = c.transform.position;
                foreach (Room r in rooms)
                {
                    if (r == entrance || r.m_endCap || r.m_divider || !Joins(r, at)) continue;
                    if (best != null && at.y >= best.Door.y - 0.5f) break; // the lowest doorway: down the stairs
                    Vector3 dir = r.transform.position - at;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.25f) { dir = at - entrance.transform.position; dir.y = 0f; }
                    if (dir.sqrMagnitude < 0.01f) break;
                    best = new Info { Entrance = entrance, Door = at, Dir = dir.normalized };
                    break;
                }
            }
            return best;
        }

        private static bool Joins(Room r, Vector3 at)
        {
            foreach (RoomConnection c in r.GetConnections())
                if (c != null && Vector3.Distance(c.transform.position, at) < 0.5f) return true;
            return false;
        }

        /// <summary>The dungeon whose entrance room holds this point, or null.</summary>
        private static Info EntranceAt(Vector3 p)
        {
            if (!On || !DungeonWays.Inside(p)) return null;
            List<Info> all = All();
            for (int i = 0; i < all.Count; i++)
            {
                Room r = all[i].Entrance;
                if (r == null) continue;
                Vector3 at = Quaternion.Inverse(r.transform.rotation) * (p - r.transform.position);
                if (Mathf.Abs(at.x) <= r.m_size.x * 0.5f + 0.3f && Mathf.Abs(at.y) <= r.m_size.y * 0.5f + 1f
                    && Mathf.Abs(at.z) <= r.m_size.z * 0.5f + 0.3f) return all[i];
            }
            return null;
        }

        internal static bool InEntrance(Vector3 p) => EntranceAt(p) != null;

        /// <summary>From someone in the entrance room: just inside the first room behind it, and the way on from there.</summary>
        internal static bool Landing(Vector3 from, out Vector3 at, out Vector3 dir)
        {
            at = dir = Vector3.zero;
            Info d = EntranceAt(from);
            if (d == null) return false;
            Vector3 p = d.Door + d.Dir * 0.6f; // past a door in the doorway
            if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 5f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) return false;
            at = hit.point;
            dir = d.Dir;
            return true;
        }

        private static Player Leader(Villager v)
        {
            foreach (Player p in Player.GetAllPlayers())
                if (p && p.GetPlayerID() == v.OwnerId) return p;
            return null;
        }

        /// <summary>You're still in the entrance room and it's on the main floor: it waits there for you.</summary>
        internal static bool Waits(Villager v)
        {
            Vector3 me = v.transform.position;
            if (!On || !DungeonWays.Inside(me) || Time.time - v.CalledAt < CalledSeconds) return false;
            Player p = Leader(v);
            return p != null && InEntrance(p.transform.position) && !InEntrance(me);
        }

        private static float s_tickAt;

        /// <summary>From the village clock, twice a second.</summary>
        internal static void Tick()
        {
            if (Time.time < s_tickAt) return;
            s_tickAt = Time.time + 0.5f;
            for (int i = 0; i < Villager.Instances.Count; i++)
            {
                Villager v = Villager.Instances[i];
                if (v != null && v.IsValid && v.IsRunHere && !v.IsDown && DungeonWays.Inside(v.transform.position)) MoveOn(v);
            }
        }

        /// <summary>A follower in the entrance room (it arrived there, or walked back in) goes to the main floor.</summary>
        private static void MoveOn(Villager v)
        {
            if (!On || v.CurrentMode != Villager.Mode.Follow || Time.time - v.CalledAt < CalledSeconds || Time.time - v.MovedOnAt < 5f) return;
            Vector3 me = v.transform.position;
            if (!DungeonWays.Inside(me) || !v.PackReady) return;
            Player p = Leader(v);
            if (p == null || p.IsTeleporting() || !DungeonWays.Inside(p.transform.position)) return;
            Character foe = v.m_combat?.Target;
            if (foe != null && Vector3.Distance(foe.transform.position, me) < 6f) return; // fighting right here
            if (!Landing(me, out Vector3 at, out Vector3 dir)) return;
            v.MovedOnAt = Time.time;
            v.m_pose.Release(false);
            v.StopMoving();
            v.TeleportTo(Villager.SpotInFront(at, dir, Villager.FollowerSlot(v.Zdo.m_uid, v.OwnerId)));
        }
    }
}
