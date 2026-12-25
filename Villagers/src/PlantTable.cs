using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Everything the cultivator can plant, read from the game itself so new crops and trees are picked up:
    /// which seed each sapling costs, what it grows into, where it grows and how much room it needs.
    /// </summary>
    internal class PlantInfo
    {
        public GameObject Sapling;
        public Plant Plant;
        public string SeedPrefab;   // e.g. CarrotSeeds, Barley, PineCone
        public string SeedShared;   // the seed's $name, for counting in inventories
        public string Yield = "";   // what's picked from it, e.g. Carrot ("" for a tree)
        public bool IsTree;         // grows into a tree rather than a crop to pick
        public float Spacing;
        public string Label => Localization.instance.Localize(Sapling.GetComponent<Piece>()?.m_name ?? Sapling.name);
    }

    internal static class PlantTable
    {
        private static List<PlantInfo> s_all;
        private static Dictionary<string, PlantInfo> s_byGrown;
        private static Dictionary<string, PlantInfo> s_bySeed;
        private static GameObject s_cultivateOp;

        public static readonly HashSet<string> Produce = new HashSet<string>();

        public static bool Ready
        {
            get { Build(); return s_all != null && s_all.Count > 0; }
        }

        public static IEnumerable<PlantInfo> All { get { Build(); return s_all ?? Enumerable.Empty<PlantInfo>(); } }

        public static PlantInfo ByGrown(string prefab)
        {
            Build();
            return s_byGrown != null && s_byGrown.TryGetValue(prefab, out PlantInfo i) ? i : null;
        }

        public static PlantInfo BySeed(string prefab)
        {
            Build();
            return s_bySeed != null && s_bySeed.TryGetValue(prefab, out PlantInfo i) ? i : null;
        }

        private static void Build()
        {
            if (s_all != null || ObjectDB.instance == null) return;
            GameObject cultivator = ObjectDB.instance.GetItemPrefab("Cultivator");
            PieceTable table = cultivator ? cultivator.GetComponent<ItemDrop>().m_itemData.m_shared.m_buildPieces : null;
            if (table == null) return; // try again later

            s_all = new List<PlantInfo>();
            s_byGrown = new Dictionary<string, PlantInfo>();
            s_bySeed = new Dictionary<string, PlantInfo>();

            foreach (GameObject pieceGO in table.m_pieces)
            {
                if (!pieceGO) continue;

                TerrainOp op = pieceGO.GetComponent<TerrainOp>();
                if (op != null && op.m_settings.m_paintType == TerrainModifier.PaintType.Cultivate && s_cultivateOp == null) s_cultivateOp = pieceGO;

                Plant plant = pieceGO.GetComponent<Plant>();
                Piece piece = pieceGO.GetComponent<Piece>();
                if (plant == null || piece == null || plant.m_grownPrefabs == null || plant.m_grownPrefabs.Length == 0) continue;
                Piece.Requirement seed = piece.m_resources.FirstOrDefault(r => r.m_resItem != null);
                if (seed == null) continue;

                bool tree = plant.m_grownPrefabs.Any(g => g && g.GetComponent<TreeBase>());
                var info = new PlantInfo
                {
                    Sapling = pieceGO,
                    Plant = plant,
                    SeedPrefab = seed.m_resItem.gameObject.name,
                    SeedShared = seed.m_resItem.m_itemData.m_shared.m_name,
                    IsTree = tree,
                    Spacing = tree ? Mathf.Max(3f, plant.m_growRadius * 2f + 0.5f) : Mathf.Max(0.8f, plant.m_growRadius * 2f + 0.2f)
                };
                s_all.Add(info);
                s_bySeed[info.SeedPrefab] = info;
                if (!tree) Produce.Add(info.SeedPrefab);

                foreach (GameObject grown in plant.m_grownPrefabs)
                {
                    if (!grown) continue;
                    s_byGrown[grown.name] = info;
                    Pickable pick = grown.GetComponent<Pickable>();
                    if (pick && pick.m_itemPrefab) { Produce.Add(pick.m_itemPrefab.name); if (info.Yield.Length == 0) info.Yield = pick.m_itemPrefab.name; }
                    if (pick && pick.m_extraDrops != null)
                        foreach (DropTable.DropData d in pick.m_extraDrops.m_drops)
                            if (d.m_item) Produce.Add(d.m_item.name);
                }
            }
        }

        // ---------- ground and placing ----------

        public static bool GrowsIn(PlantInfo info, Vector3 pos)
        {
            return WorldGenerator.instance == null || (info.Plant.m_biome & WorldGenerator.instance.GetBiome(pos)) != 0;
        }

        public static bool IsCultivated(Vector3 pos)
        {
            Heightmap hm = Heightmap.FindHeightmap(pos);
            return hm != null && hm.IsCultivated(pos);
        }

        /// <summary>Turns the ground at pos into cultivated soil, as the cultivator does.</summary>
        public static bool Cultivate(Vector3 pos)
        {
            Build();
            if (s_cultivateOp == null) return false;
            Object.Instantiate(s_cultivateOp, pos, Quaternion.identity);
            return true;
        }

        /// <summary>Ground height at pos, or false over water or off the map.</summary>
        public static bool Ground(ref Vector3 pos)
        {
            if (!ZoneSystem.instance.GetGroundHeight(pos, out float y)) return false;
            if (y < ZoneSystem.instance.m_waterLevel + 0.3f) return false;
            pos.y = y;
            return true;
        }

        /// <summary>True when nothing that would stop a plant growing is within radius (default: half its spacing).</summary>
        public static bool HasRoom(Vector3 pos, PlantInfo info, float radius = -1f)
        {
            if (radius <= 0f) radius = info.Spacing * 0.5f;
            int solid = LayerMask.NameToLayer("static_solid");
            foreach (Collider col in Scan.Around(pos, radius))
            {
                if (col.gameObject.layer == solid) return false; // rocks, trees and other big things
                if (col.GetComponentInParent<Plant>() || col.GetComponentInParent<Pickable>()
                    || col.GetComponentInParent<TreeBase>() || col.GetComponentInParent<TreeLog>()) return false;
                Destructible d = col.GetComponentInParent<Destructible>();
                if (d && d.m_destructibleType == DestructibleType.Tree) return false; // stumps
                Piece piece = col.GetComponentInParent<Piece>();
                if (piece && !piece.GetComponent<AreaMarker>()) return false;
            }
            return true;
        }

        public static void Place(PlantInfo info, Vector3 pos, Quaternion rot, long creator)
        {
            GameObject go = Object.Instantiate(info.Sapling, pos, rot);
            Piece piece = go.GetComponent<Piece>();
            if (piece != null)
            {
                // The game also stores the creator's platform ID; a villager doesn't have the owner's, so leave it empty.
                piece.SetCreator(creator, Splatform.PlatformUserID.None);
                piece.m_placeEffect.Create(pos, rot, go.transform);
            }
        }
    }
}
