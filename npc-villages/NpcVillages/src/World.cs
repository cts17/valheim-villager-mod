using System.Collections.Generic;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>What's saved round a place, and whether it's all here.</summary>
    internal static class World
    {
        public static double Now => ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;
        public static double Day => EnvMan.instance != null && EnvMan.instance.m_dayLengthSec > 0 ? EnvMan.instance.m_dayLengthSec : 1800.0;
        /// <summary>Dark out: from dusk to dawn. (Midnight is 0, noon 0.5.)</summary>
        public static bool Night => EnvMan.instance != null && (EnvMan.instance.GetDayFraction() < 0.25f || EnvMan.instance.GetDayFraction() > 0.75f);
        /// <summary>Thunder overhead.</summary>
        public static bool Storm
        {
            get
            {
                EnvSetup env = EnvMan.instance != null ? EnvMan.instance.GetCurrentEnvironment() : null;
                return env != null && env.m_name != null && env.m_name.IndexOf("Thunder", System.StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
        public static bool IsServer => ZNet.instance != null && ZNet.instance.IsServer();

        private sealed class Zone { public float CheckedAt = -100f, Since; public int Count; public bool Whole; }
        private static readonly Dictionary<Vector2s, Zone> s_zones = new Dictionary<Vector2s, Zone>();
        private static readonly List<ZDO> s_found = new List<ZDO>();
        private static readonly HashSet<ZoneSystem.SectorIndex> s_visited = new HashSet<ZoneSystem.SectorIndex>();

        public static void Reset() => s_zones.Clear();

        /// <summary>
        /// Everything within this far of a place is loaded in this game, and has been for two seconds. The server sends a place
        /// piece by piece and the game makes it over many frames: before this says yes, something that isn't there may only be late.
        /// </summary>
        public static bool Whole(Vector3 at, float radius)
        {
            if (ZoneSystem.instance == null || ZDOMan.instance == null || ZNetScene.instance == null) return false;
            Vector2s a = ZoneSystem.GetZone(at - new Vector3(radius, 0f, radius)), b = ZoneSystem.GetZone(at + new Vector3(radius, 0f, radius));
            bool all = true;
            for (int x = a.x; x <= b.x; x++)
                for (int y = a.y; y <= b.y; y++)
                    if (!ZoneWhole(new Vector2s(x, y))) all = false; // all of them are looked at, so they settle together
            return all;
        }

        private static bool ZoneWhole(Vector2s zone)
        {
            float now = Time.time;
            if (!s_zones.TryGetValue(zone, out Zone z))
            {
                if (s_zones.Count > 400) s_zones.Clear();
                s_zones[zone] = z = new Zone { Since = now };
            }
            if (now - z.CheckedAt < 1f) return z.Whole;
            z.CheckedAt = now;
            s_found.Clear();
            s_visited.Clear();
            bool made = ZoneSystem.instance.IsZoneLoaded(zone);
            if (made) ZDOMan.instance.FindObjects(zone, s_found, s_visited);
            int count = s_found.Count;
            if (count == 0) made = false; // each zone the game has made holds at least its own marker
            for (int i = 0; i < count && made; i++)
            {
                ZDO o = s_found[i];
                if (o != null && o.IsValid() && !o.Created && ZNetScene.instance.GetPrefab(o.GetPrefab()) != null) made = false; // (what a removed mod left is never made)
            }
            s_found.Clear();
            if (!made || count > z.Count + Mathf.Max(5, z.Count / 50)) { z.Count = count; z.Since = now; z.Whole = false; return false; }
            z.Count = count;
            if (now - z.Since >= 2f) z.Whole = true;
            return z.Whole;
        }

        /// <summary>Everything saved within this far (along the ground), loaded or only known.</summary>
        public static List<ZDO> Around(Vector3 at, float radius)
        {
            var list = new List<ZDO>();
            if (ZDOMan.instance == null) return list;
            Vector2s a = ZoneSystem.GetZone(at - new Vector3(radius, 0f, radius)), b = ZoneSystem.GetZone(at + new Vector3(radius, 0f, radius));
            s_found.Clear();
            s_visited.Clear();
            for (int x = a.x; x <= b.x; x++)
                for (int y = a.y; y <= b.y; y++)
                    ZDOMan.instance.FindObjects(new Vector2s(x, y), s_found, s_visited);
            foreach (ZDO z in s_found)
                if (z != null && z.IsValid() && Utils.DistanceXZ(z.GetPosition(), at) <= radius) list.Add(z);
            s_found.Clear();
            return list;
        }

        /// <summary>Takes something out of the world, without drops or effects.</summary>
        public static void Destroy(ZDO z)
        {
            if (z == null || !z.IsValid()) return;
            ZNetView v = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(z) : null;
            if (v != null) { v.ClaimOwnership(); v.Destroy(); return; }
            z.SetOwner(ZDOMan.GetSessionID());
            ZDOMan.instance.DestroyZDO(z);
        }

        /// <summary>The height of the ground itself; false when it isn't loaded.</summary>
        public static bool Ground(Vector3 at, out float y)
        {
            y = 0f;
            Heightmap h = Heightmap.FindHeightmap(at);
            return h != null && h.GetWorldHeight(at, out y);
        }

        public static float Water => ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
    }
}
