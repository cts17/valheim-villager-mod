using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>One item the Stock tab can list.</summary>
    internal class StockItem
    {
        public string Prefab = "";
        public string Shared = "";  // its $name
        public int Tier = -1;       // its biome, as the traders count it (-1: they don't know it)
        public StockKind Kind;
        public bool Made;           // made or farmed, so the config's StockLimit doesn't count for it
        public bool Crafted;        // made by a crafter: off until it's turned on (StockControl.MayMake)
    }

    /// <summary>
    /// Every item a settlement deals in (materials, food, meads and ammo, as traders do), with its biome from the trader
    /// file and its type. Worked out once, and again when the items or the trader file change. Coins aren't in it: they're
    /// wages, which villagers have their own rules for.
    /// </summary>
    internal static class StockItems
    {
        private static ObjectDB s_db;
        private static ZNetScene s_scene;
        private static int s_count = -1, s_file = -1;
        private static readonly List<StockItem> s_all = new List<StockItem>();
        private static readonly Dictionary<string, StockItem> s_by = new Dictionary<string, StockItem>(StringComparer.OrdinalIgnoreCase);

        public static List<StockItem> All { get { Refresh(); return s_all; } }

        public static StockItem Of(string prefab)
        {
            Refresh();
            return prefab != null && s_by.TryGetValue(prefab, out StockItem i) ? i : null;
        }

        /// <summary>The limit that counts while no maximum is set: the config's, for what's gathered (0: none).</summary>
        public static int NormalMax(string prefab)
        {
            StockItem i = Of(prefab);
            return i == null || i.Made ? 0 : VillagerJob.ConfigLimit(prefab);
        }

        private static void Refresh()
        {
            ObjectDB db = ObjectDB.instance;
            ZNetScene scene = ZNetScene.instance;
            if (db == null || scene == null) return;
            if (ReferenceEquals(db, s_db) && ReferenceEquals(scene, s_scene) && s_count == db.m_items.Count && s_file == TraderConfig.Version) return;
            s_db = db; s_scene = scene; s_count = db.m_items.Count; s_file = TraderConfig.Version;
            s_all.Clear();
            s_by.Clear();

            var traits = new Dictionary<string, StockTrait>(StringComparer.OrdinalIgnoreCase);
            var made = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Mark(ItemDrop d, StockTrait t) { if (d) MarkGo(d.gameObject, t); }
            void MarkGo(GameObject go, StockTrait t)
            {
                if (!go) return;
                traits.TryGetValue(go.name, out StockTrait had);
                traits[go.name] = had | t;
            }
            foreach (GameObject go in scene.m_prefabs)
            {
                if (!go) continue;
                Smelter sm = go.GetComponent<Smelter>();
                if (sm != null && sm.m_conversion != null)
                    foreach (Smelter.ItemConversion c in sm.m_conversion)
                    {
                        // a smelter burns fuel; a kiln, windmill or spinning wheel doesn't
                        if (c == null) continue;
                        if (sm.m_fuelItem != null && sm.m_maxFuel > 0) { Mark(c.m_from, StockTrait.Smelted); Mark(c.m_to, StockTrait.Smelted); }
                        if (c.m_to) made.Add(c.m_to.gameObject.name);
                    }
                CookingStation cs = go.GetComponent<CookingStation>();
                if (cs != null && cs.m_conversion != null)
                    foreach (CookingStation.ItemConversion c in cs.m_conversion)
                    {
                        if (c == null) continue;
                        Mark(c.m_from, StockTrait.Cooked);
                        Mark(c.m_to, StockTrait.Cooked);
                        if (c.m_to) made.Add(c.m_to.gameObject.name);
                    }
                Fermenter f = go.GetComponent<Fermenter>();
                if (f != null && f.m_conversion != null)
                    foreach (Fermenter.ItemConversion c in f.m_conversion)
                    {
                        if (c == null) continue;
                        Mark(c.m_from, StockTrait.Brewed);
                        Mark(c.m_to, StockTrait.Brewed);
                        if (c.m_to) made.Add(c.m_to.gameObject.name);
                    }
                CharacterDrop cd = go.GetComponent<CharacterDrop>();
                if (cd != null && cd.m_drops != null)
                    foreach (CharacterDrop.Drop d in cd.m_drops) if (d != null) MarkGo(d.m_prefab, StockTrait.Dropped);
                Pickable p = go.GetComponent<Pickable>();
                if (p != null) MarkGo(p.m_itemPrefab, StockTrait.Picked);
            }
            var crafted = new HashSet<string>(made, StringComparer.OrdinalIgnoreCase);
            if (PlantTable.Ready)
                foreach (string name in PlantTable.Produce)
                {
                    traits.TryGetValue(name, out StockTrait had);
                    traits[name] = had | StockTrait.Grown;
                    made.Add(name);
                }

            foreach (GameObject go in db.m_items)
            {
                ItemDrop d = go ? go.GetComponent<ItemDrop>() : null;
                if (d == null || go.name == "Coins" || s_by.ContainsKey(go.name)) continue;
                ItemDrop.ItemData.SharedData sh = d.m_itemData.m_shared;
                if (!TraderValues.Sellable(sh)) continue;
                traits.TryGetValue(go.name, out StockTrait t);
                if (sh.m_itemType == ItemDrop.ItemData.ItemType.Ammo || sh.m_itemType == ItemDrop.ItemData.ItemType.AmmoNonEquipable) t |= StockTrait.Ammo;
                if (sh.m_food > 0f || sh.m_foodStamina > 0f || sh.m_foodEitr > 0f) t |= StockTrait.Eaten;
                else if (go.name.StartsWith("Mead", StringComparison.OrdinalIgnoreCase)) t |= StockTrait.Brewed;
                bool recipe = CraftUtil.RecipeFor(go.name) != null;
                bool gathered = VillagerConfig.WoodSet.Contains(go.name) || VillagerConfig.MineSet.Contains(go.name) || VillagerConfig.GatherSet.Contains(go.name);
                var i = new StockItem
                {
                    Prefab = go.name, Shared = sh.m_name, Tier = TraderValues.TierOf(go.name),
                    Kind = StockRules.KindOf(go.name, t),
                    Made = made.Contains(go.name) || recipe,
                    Crafted = crafted.Contains(go.name) || (recipe && !gathered) // a recipe for something they also gather doesn't stop that
                };
                s_all.Add(i);
                s_by[go.name] = i;
            }
        }
    }
}
