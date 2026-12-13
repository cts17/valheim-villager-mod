using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// 0.65.0: counts building pieces appearing and going (placed, destroyed, or loaded and unloaded with the area), so
    /// what was learned about the ground around them (a trip found impossible) can be forgotten when it may have changed.
    /// </summary>
    internal static class BuildWatch
    {
        public static int Version;

        [HarmonyPatch(typeof(Piece), "Awake")]
        private static class Added { private static void Postfix() => Version++; }

        [HarmonyPatch(typeof(Piece), "OnDestroy")]
        private static class Removed { private static void Prefix() => Version++; }
    }
}

namespace Villagers
{
    /// <summary>
    /// 0.76.0: where the loaded building pieces stand, in 8 m squares, so "is there a building near here?" looks at a
    /// few squares instead of every piece in the loaded world (the game's GetAllPiecesInRadius walks them all, which a
    /// woodcutter did for every tree it considered: slower and slower as a village grew).
    /// Built again when pieces have come or gone (BuildWatch.Version, at most once a second) and every 30 s (carts move).
    /// </summary>
    internal static class PieceGrid
    {
        private const float Cell = 8f;
        private static readonly System.Collections.Generic.Dictionary<long, System.Collections.Generic.List<UnityEngine.Vector3>> s_cells =
            new System.Collections.Generic.Dictionary<long, System.Collections.Generic.List<UnityEngine.Vector3>>();
        private static int s_version = -1;
        private static float s_builtAt = -999f;
        public static int Builds;

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        private static void Ensure()
        {
            float now = UnityEngine.Time.time;
            bool changed = s_version != BuildWatch.Version;
            if (!(changed && now - s_builtAt >= 1f) && now - s_builtAt < 30f) return;
            s_version = BuildWatch.Version;
            s_builtAt = now;
            Builds++;
            foreach (var list in s_cells.Values) list.Clear();
            int ghost = Piece.s_ghostLayer;
            foreach (Piece p in Piece.s_allPieces)
            {
                if (!p || p.gameObject.layer == ghost) continue;
                UnityEngine.Vector3 v = p.transform.position;
                long k = Key(UnityEngine.Mathf.FloorToInt(v.x / Cell), UnityEngine.Mathf.FloorToInt(v.z / Cell));
                if (!s_cells.TryGetValue(k, out var l)) s_cells[k] = l = new System.Collections.Generic.List<UnityEngine.Vector3>();
                l.Add(v);
            }
        }

        /// <summary>True if a building piece stands closer than r to pos (the same test as GetAllPiecesInRadius).</summary>
        public static bool AnyWithin(UnityEngine.Vector3 pos, float r)
        {
            if (r <= 0f) return false;
            Ensure();
            int x0 = UnityEngine.Mathf.FloorToInt((pos.x - r) / Cell), x1 = UnityEngine.Mathf.FloorToInt((pos.x + r) / Cell);
            int z0 = UnityEngine.Mathf.FloorToInt((pos.z - r) / Cell), z1 = UnityEngine.Mathf.FloorToInt((pos.z + r) / Cell);
            float r2 = r * r;
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    if (!s_cells.TryGetValue(Key(x, z), out var l)) continue;
                    foreach (UnityEngine.Vector3 v in l)
                        if ((v - pos).sqrMagnitude < r2) return true;
                }
            return false;
        }

        internal static void ResetWorld()
        {
            s_cells.Clear();
            s_version = -1;
            s_builtAt = -999f;
        }
    }
}
