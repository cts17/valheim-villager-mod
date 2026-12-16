using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.104.2: every loaded character once per frame, with where it stands and whether it is a player or a villager,
    /// and (when first asked for a place) sorted into 16 m squares. Code that looked through all characters and asked
    /// each for its transform and for a Villager component now reads this instead. Whether a character is a villager is
    /// kept by its id, since that never changes. Read it, never change it; a character in it can have gone since, so
    /// check it before use.
    /// </summary>
    internal static class Nearby
    {
        public struct Entry
        {
            public Character C;
            public Vector3 Pos;
            public bool Player;
            public bool Villager;
        }

        private const float Cell = 16f;
        private static readonly List<Entry> s_all = new List<Entry>();
        private static readonly Dictionary<long, List<int>> s_cells = new Dictionary<long, List<int>>();
        private static readonly Dictionary<int, bool> s_isVillager = new Dictionary<int, bool>();
        private static int s_frame = -1, s_gridFrame = -1;
        public static int Builds, Queries;

        /// <summary>All loaded characters this frame.</summary>
        public static List<Entry> All
        {
            get
            {
                Build();
                return s_all;
            }
        }

        private static void Build()
        {
            if (Time.frameCount == s_frame) return;
            s_frame = Time.frameCount;
            Builds++;
            s_all.Clear();
            if (s_isVillager.Count > 4096) s_isVillager.Clear();
            List<Character> chars = Character.GetAllCharacters();
            for (int i = 0; i < chars.Count; i++)
            {
                Character c = chars[i];
                if (c == null) continue;
                int id = c.GetInstanceID();
                if (!s_isVillager.TryGetValue(id, out bool villager))
                {
                    villager = c.GetComponent<Villager>() != null;
                    s_isVillager[id] = villager;
                }
                s_all.Add(new Entry { C = c, Pos = c.transform.position, Player = c.IsPlayer(), Villager = villager });
            }
        }

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        private static void BuildGrid()
        {
            Build();
            if (s_gridFrame == s_frame) return;
            s_gridFrame = s_frame;
            if (s_cells.Count > 1024) s_cells.Clear();
            foreach (List<int> l in s_cells.Values) l.Clear();
            for (int i = 0; i < s_all.Count; i++)
            {
                Vector3 p = s_all[i].Pos;
                long k = Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));
                if (!s_cells.TryGetValue(k, out List<int> l)) { l = new List<int>(4); s_cells[k] = l; }
                l.Add(i);
            }
        }

        /// <summary>The characters within r (flat distance, for picking the squares; check height yourself) of p, into 'into'.</summary>
        public static void Near(Vector3 p, float r, List<Entry> into)
        {
            into.Clear();
            BuildGrid();
            Queries++;
            int x0 = Mathf.FloorToInt((p.x - r) / Cell), x1 = Mathf.FloorToInt((p.x + r) / Cell);
            int z0 = Mathf.FloorToInt((p.z - r) / Cell), z1 = Mathf.FloorToInt((p.z + r) / Cell);
            float rr = r * r;
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    if (!s_cells.TryGetValue(Key(x, z), out List<int> l)) continue;
                    for (int i = 0; i < l.Count; i++)
                    {
                        Entry e = s_all[l[i]];
                        float dx = e.Pos.x - p.x, dz = e.Pos.z - p.z;
                        if (dx * dx + dz * dz <= rr) into.Add(e);
                    }
                }
        }

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_all.Clear();
            s_cells.Clear();
            s_isVillager.Clear();
            s_frame = s_gridFrame = -1;
        }
    }
}
