using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.126.0: traders and items from other mods, and items other mods change (Wacky's Database and the like).
    ///
    /// Retired: an item made only by recipes that are all switched off (a mead base whose recipe Wacky's Database
    /// disabled), or a fermenter's product whose every base is retired. Traders don't sell retired items.
    ///
    /// Modded: an item the game's own files don't have (not in the SoftRef manifest). Each one that's a material, food,
    /// mead or ammo (as the file's lists are; no gear) and can be traced back to the trader file's lists through its
    /// recipes or the fermenter gets a biome (the latest biome among what it's made from) and a price (what it's made from,
    /// by the file's prices or the game's values, plus a quarter), and is sold by that biome's traders like any other line.
    /// Traders also buy modded items at half that price.
    ///
    /// Worked out once per ObjectDB and trader file, and again when either changes.
    /// </summary>
    internal static class TraderModded
    {
        private static ObjectDB s_db;
        private static int s_fileVersion = -1, s_itemCount = -1;
        private static readonly HashSet<string> s_retired = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, List<VillagerConfig.StockLine>> s_auto = new Dictionary<string, List<VillagerConfig.StockLine>>();
        private static readonly Dictionary<string, float> s_price = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private static HashSet<string> s_vanilla;

        public static bool IsRetired(string prefab) { Refresh(); return s_retired.Contains(prefab ?? ""); }

        /// <summary>A modded item's price (0 when it isn't one, or none could be worked out).</summary>
        public static float ModdedPrice(string prefab)
        {
            Refresh();
            return IsModded(prefab) && s_price.TryGetValue(prefab ?? "", out float p) ? p : 0f;
        }

        /// <summary>The modded lines for one biome of the trader file.</summary>
        public static List<VillagerConfig.StockLine> AutoLines(string biomeId)
        {
            Refresh();
            return s_auto.TryGetValue(biomeId ?? "", out List<VillagerConfig.StockLine> l) ? l : new List<VillagerConfig.StockLine>();
        }

        public static bool IsModded(string prefab)
        {
            HashSet<string> v = Vanilla();
            return v != null && v.Count > 0 && !string.IsNullOrEmpty(prefab) && !v.Contains(prefab);
        }

        // ---------- the game's own items ----------

        private static HashSet<string> Vanilla()
        {
            if (s_vanilla != null) return s_vanilla;
            s_vanilla = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string path = Path.Combine(Application.streamingAssetsPath, "SoftRef", "manifest_extended");
                if (!File.Exists(path)) { VLog.Once("vanilla-list", "no SoftRef manifest: traders treat no items as modded"); return s_vanilla; }
                string text = File.ReadAllText(path);
                foreach (Match m in Regex.Matches(text, @"/([A-Za-z0-9_\-]+)\.prefab")) s_vanilla.Add(m.Groups[1].Value);
            }
            catch (Exception e) { VLog.Once("vanilla-list", "couldn't read the game's item list: " + e.Message); }
            return s_vanilla;
        }

        // ---------- working it out ----------

        private static void Refresh()
        {
            ObjectDB db = ObjectDB.instance;
            if (db == null || TraderConfig.Current == null) return;
            if (db == s_db && s_fileVersion == TraderConfig.Version && s_itemCount == db.m_items.Count) return;
            s_db = db; s_fileVersion = TraderConfig.Version; s_itemCount = db.m_items.Count;
            try { Build(db); }
            catch (Exception e) { VLog.Once("trader-modded", "couldn't work out modded items for traders: " + e.Message); }
        }

        private static void Build(ObjectDB db)
        {
            s_retired.Clear(); s_auto.Clear(); s_price.Clear();

            // recipes and fermenter conversions, by what they make
            var recipes = new Dictionary<string, List<Recipe>>(StringComparer.OrdinalIgnoreCase);
            foreach (Recipe r in db.m_recipes)
            {
                if (r == null || r.m_item == null) continue;
                string n = r.m_item.gameObject.name;
                if (!recipes.TryGetValue(n, out List<Recipe> l)) recipes[n] = l = new List<Recipe>();
                l.Add(r);
            }
            var bases = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            int perBatch = 6;
            GameObject fp = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("fermenter") : null;
            Fermenter fer = fp != null ? fp.GetComponent<Fermenter>() : null;
            if (fer != null)
            {
                foreach (Fermenter.ItemConversion c in fer.m_conversion)
                {
                    if (c?.m_from == null || c.m_to == null) continue;
                    string to = c.m_to.gameObject.name;
                    if (!bases.TryGetValue(to, out List<string> l)) bases[to] = l = new List<string>();
                    l.Add(c.m_from.gameObject.name);
                }
            }

            // retired: every recipe off; or every fermenter base retired
            foreach (var kv in recipes)
                if (kv.Value.All(r => !r.m_enabled)) s_retired.Add(kv.Key);
            foreach (var kv in bases)
                if (!recipes.ContainsKey(kv.Key) && kv.Value.All(b => s_retired.Contains(b))) s_retired.Add(kv.Key);

            // the file's own lines: biome tier and price per unit
            var tierOf = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var unit = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            string[] order = BiomeInfo.Ids;
            foreach (BiomeStock b in TraderConfig.Current.Biomes.Values)
            {
                int t = Array.IndexOf(order, b.Id);
                if (t < 0) t = b.Id == "ocean" ? 1 : 0;
                foreach (VillagerConfig.StockLine l in b.Sells)
                {
                    if (!tierOf.TryGetValue(l.Prefab, out int was) || t < was) tierOf[l.Prefab] = t;
                    if (!unit.ContainsKey(l.Prefab)) unit[l.Prefab] = l.Price / (float)Mathf.Max(1, l.Stack);
                }
            }

            // trace each item back: tier and price (memoised; -1 tier means unknown)
            var tierMemo = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var priceMemo = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            var busy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Trace(string name, out int tier, out float price)
            {
                if (tierMemo.TryGetValue(name, out tier)) { price = priceMemo[name]; return; }
                tier = -1; price = 0f;
                if (!busy.Add(name)) return; // a loop in the recipes
                if (tierOf.TryGetValue(name, out int t)) { tier = t; price = unit[name]; }
                else
                {
                    Recipe r = recipes.TryGetValue(name, out List<Recipe> rl) ? rl.FirstOrDefault(x => x.m_enabled) ?? rl[0] : null;
                    if (r != null && r.m_resources != null && r.m_resources.Length > 0)
                    {
                        float sum = 0f; int top = -1; bool any = false;
                        foreach (Piece.Requirement q in r.m_resources)
                        {
                            if (q?.m_resItem == null || q.m_amount <= 0) continue;
                            Trace(q.m_resItem.gameObject.name, out int qt, out float qp);
                            if (qt >= 0) { any = true; top = Mathf.Max(top, qt); }
                            sum += (qp > 0f ? qp : Mathf.Max(1f, q.m_resItem.m_itemData.m_shared.m_value)) * q.m_amount;
                        }
                        if (any) { tier = top; price = sum / Mathf.Max(1, r.m_amount) * 1.25f; }
                    }
                    else if (bases.TryGetValue(name, out List<string> from))
                    {
                        foreach (string b in from)
                        {
                            if (s_retired.Contains(b) && from.Count > 1) continue;
                            Trace(b, out int bt, out float bp);
                            if (bt < 0) continue;
                            tier = bt; price = bp / perBatch * 1.25f;
                            break;
                        }
                    }
                }
                if (price <= 0f && tier >= 0)
                {
                    GameObject go = db.GetItemPrefab(name);
                    ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
                    price = d != null ? Mathf.Max(1f, d.m_itemData.m_shared.m_value) : 1f;
                }
                busy.Remove(name);
                tierMemo[name] = tier;
                priceMemo[name] = price;
            }

            foreach (GameObject go in db.m_items)
            {
                ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
                if (d == null) continue;
                string name = go.name;
                if (!IsModded(name) || s_retired.Contains(name) || !Sellable(d.m_itemData.m_shared)) continue;
                Trace(name, out int tier, out float price);
                if (tier < 0 || price <= 0f) continue;
                s_price[name] = price;
                int stack = Mathf.Clamp(d.m_itemData.m_shared.m_maxStackSize >= 20 ? 10 : 1, 1, Mathf.Max(1, d.m_itemData.m_shared.m_maxStackSize));
                string id = order[Mathf.Clamp(tier, 0, order.Length - 1)];
                if (!s_auto.TryGetValue(id, out List<VillagerConfig.StockLine> list)) s_auto[id] = list = new List<VillagerConfig.StockLine>();
                list.Add(new VillagerConfig.StockLine { Prefab = name, Stack = stack, Price = Mathf.Max(1, Mathf.RoundToInt(price * stack)), GlobalKey = "" });
            }
            int count = s_auto.Values.Sum(l => l.Count);
            if (count > 0 || s_retired.Count > 0)
                Plugin.Log.LogInfo($"Villagers: traders: {count} modded items for sale, {s_retired.Count} items retired by switched-off recipes");
        }

        /// <summary>What traders deal in, as the file's lists do: materials, food, meads and ammo; no gear.</summary>
        private static bool Sellable(ItemDrop.ItemData.SharedData sh)
        {
            switch (sh.m_itemType)
            {
                case ItemDrop.ItemData.ItemType.Material:
                case ItemDrop.ItemData.ItemType.Consumable:
                case ItemDrop.ItemData.ItemType.Ammo:
                case ItemDrop.ItemData.ItemType.AmmoNonEquipable:
                    return sh.m_icons != null && sh.m_icons.Length > 0;
                default:
                    return false;
            }
        }
    }
}
