using System.Linq;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Rye: barley's grain, sapling and ripe plant copied in rye's colours. Wanderers carry a little of the grain. It's its own seed, grows
    /// wherever carrots or barley do, and a windmill grinds it to flour.
    /// </summary>
    internal static class RyeCrop
    {
        public static void Register()
        {
            GameObject grain = HomeFoods.Copy(HomeMenu.Rye, FoodLooks.Rye.Model, FoodLooks.Rye);
            if (grain == null) return;
            HomeFoods.Add(grain, "Rye", "Wanderers carry a little, some traders sell it. Plant it with a cultivator wherever carrots grow.", 1, 100, 0.2f, FoodLooks.Rye, null, null);

            GameObject flour = HomeFoods.Copy(HomeMenu.Flour, FoodLooks.Flour.Model, FoodLooks.Flour);
            if (flour != null)
            {
                HomeFoods.Add(flour, "Rye flour", "Ground in a windmill, for bread.", 1, 50, 0.2f, FoodLooks.Flour, null, null);
                ItemManager.Instance.AddItemConversion(new CustomItemConversion(new SmelterConversionConfig { Station = "windmill", FromItem = HomeMenu.Rye, ToItem = HomeMenu.Flour }));
            }
            AddCrop(grain.GetComponent<ItemDrop>());
        }

        private static void AddCrop(ItemDrop grain)
        {
            GameObject ripe = HomeFoods.Copy(HomeMenu.Plant, "Pickable_Barley", FoodLooks.Ripe), sapling = HomeFoods.Copy(HomeMenu.Sapling, "sapling_barley", FoodLooks.Young);
            if (ripe == null || sapling == null) return;

            foreach (MeshRenderer r in ripe.GetComponentsInChildren<MeshRenderer>(true)) // the stalks only: the game sizes the whole plant itself
                r.transform.localScale = Vector3.Scale(r.transform.localScale, new Vector3(1f, FoodLooks.Taller, 1f));

            // both when it's picked and when it's trampled
            ripe.GetComponent<Pickable>().m_itemPrefab = grain.gameObject;
            DropOnDestroyed broken = ripe.GetComponent<DropOnDestroyed>();
            if (broken != null)
                for (int i = 0; i < broken.m_dropWhenDestroyed.m_drops.Count; i++)
                {
                    DropTable.DropData d = broken.m_dropWhenDestroyed.m_drops[i];
                    d.m_item = grain.gameObject;
                    broken.m_dropWhenDestroyed.m_drops[i] = d;
                }
            PrefabManager.Instance.AddPrefab(ripe);

            Plant plant = sapling.GetComponent<Plant>();
            plant.m_name = "Rye";
            plant.m_grownPrefabs = new[] { ripe };
            GameObject carrot = PrefabManager.Instance.GetPrefab("sapling_carrot");
            if (carrot != null) plant.m_biome |= carrot.GetComponent<Plant>().m_biome;

            Piece piece = sapling.GetComponent<Piece>();
            piece.m_name = "Rye";
            piece.m_description = "Plant rye for porridge, bread or beer.";
            Sprite[] icons = grain.m_itemData.m_shared.m_icons;
            if (icons != null && icons.Length > 0) piece.m_icon = icons[0];
            piece.m_resources = new[] { new Piece.Requirement { m_resItem = grain, m_amount = 1, m_recover = piece.m_resources.Any(r => r.m_recover) } };
            PieceManager.Instance.AddPiece(new CustomPiece(sapling, PieceTables.Cultivator, false));
        }
    }
}
