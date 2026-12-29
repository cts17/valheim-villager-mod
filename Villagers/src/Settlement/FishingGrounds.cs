using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Open water a boat can fish: for each biome the fish table knows, the nearest deep water you've explored round a Dock. Looked
    /// for a little each frame, on the game of whoever has the window open. The trip's way there is planned like any other.
    /// </summary>
    internal static class FishingGrounds
    {
        internal class Ground
        {
            public string Biome = "";                    // as the fish table has it
            public string Name = "";
            public FishSpots.Catch Catch;
            public readonly List<Vector3> Spots = new List<Vector3>(); // the nearest, and others if no ship gets there
            public int Try;
            public Vector3 At => Spots[Mathf.Clamp(Try, 0, Spots.Count - 1)];
        }

        private class Search { public Vector3 From; public readonly List<Ground> Found = new List<Ground>(); public int Ring = FirstRing, Step; public float DoneAt = -1f; }

        private const float Apart = 60f, Deep = 4f, Again = 600f;
        private const int FirstRing = 3, LastRing = 60, SpotsEach = 4, EachFrame = 60;
        private static Search s_now;

        internal static void ResetWorld() => s_now = null;

        /// <summary>What's been found round here so far. Starts looking when it hasn't, or not lately.</summary>
        public static List<Ground> Near(Vector3 dock, out bool looking)
        {
            if (s_now == null || Geo.FlatDist(s_now.From, dock) > 30f || (s_now.DoneAt >= 0f && Time.time - s_now.DoneAt > Again)) s_now = new Search { From = dock };
            looking = s_now.DoneAt < 0f;
            return s_now.Found;
        }

        internal static void Tick()
        {
            Search s = s_now;
            Minimap map = Minimap.instance;
            if (s == null || s.DoneAt >= 0f || map == null || WorldGenerator.instance == null || ZoneSystem.instance == null) return;
            float water = ZoneSystem.instance.m_waterLevel;
            for (int i = 0; i < EachFrame; i++)
            {
                int round = s.Ring * 6;
                float a = s.Step * Mathf.PI * 2f / round, d = s.Ring * Apart;
                Look(s, map, s.From + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), water);
                if (++s.Step < round) continue;
                s.Step = 0;
                if (++s.Ring <= LastRing) continue;
                s.DoneAt = Time.time;
                KitWindows.Changed();
                return;
            }
        }

        private static void Look(Search s, Minimap map, Vector3 at, float water)
        {
            if (at.x * at.x + at.z * at.z > 10000f * 10000f || !map.IsExplored(at)) return;
            string biome = TraderConfig.NormBiome(WorldGenerator.instance.GetBiome(at).ToString());
            Ground g = s.Found.Find(x => x.Biome == biome);
            if (g != null && (g.Spots.Count >= SpotsEach || g.Spots.Any(p => Geo.FlatDist(p, at) < 400f))) return;
            if (!FishSpots.Table.TryGetValue(biome, out FishSpots.Catch c) || c.BaitShared.Length == 0) return;
            // off the shore: deep here and all round
            for (int k = 0; k < 5; k++)
            {
                float x = at.x + (k == 1 ? 40f : k == 2 ? -40f : 0f), z = at.z + (k == 3 ? 40f : k == 4 ? -40f : 0f);
                if (water - WorldGenerator.instance.GetHeight(x, z) < Deep) return;
            }
            at.y = water;
            if (g == null)
            {
                s.Found.Add(g = new Ground { Biome = biome, Name = CampSources.BiomeName(at), Catch = c });
                KitWindows.Changed();
            }
            g.Spots.Add(at);
        }
    }

    /// <summary>The traders of the world you've found, as the map shows them.</summary>
    internal static class TraderPosts
    {
        internal class Post { public string Id = "", Name = ""; public Vector3 At; }

        private static readonly Dictionary<Vector3, string> s_icons = new Dictionary<Vector3, string>();

        private static string NameOf(string place) =>
            place == "Vendor_BlackForest" ? "Haldor" : place == "Hildir_camp" ? "Hildir" : place == "BogWitch_Camp" ? "The Bog Witch" : "";

        public static List<Post> Found()
        {
            var l = new List<Post>();
            if (ZoneSystem.instance == null) return l;
            s_icons.Clear();
            ZoneSystem.instance.GetLocationIcons(s_icons);
            foreach (KeyValuePair<Vector3, string> kv in s_icons)
            {
                string name = NameOf(kv.Value);
                if (name.Length > 0) l.Add(new Post { Id = $"trader:{kv.Key.x:0}:{kv.Key.z:0}", Name = name, At = kv.Key });
            }
            return l;
        }
    }
}
