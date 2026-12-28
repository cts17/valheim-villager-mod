using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What every item is worth to a trader, worked out live from the game's own item and recipe data, so other
    /// mods' items and other mods' changes to recipes (Wacky's Database and the like) count.
    ///
    /// Raw items get their value from the trader file: the biome they're listed under (values:) times their kind
    /// (kinds: bulk, common, uncommon, hide, ore, rare). A line with a price keeps that price. Everything made (at a workbench
    /// or forge, a smelter, kiln, windmill, spinning wheel or eitr refinery, a cooking station, or a fermenter) is worth
    /// what goes in times craftMarkup, divided by how many come out; with several ways to make it, the cheapest. A
    /// smelter's fuel counts as an input. A fermented item is worth at least its biome's value times meadFloor. Its biome
    /// is the latest biome among what goes in.
    ///
    /// Retired: an item whose recipes are all switched off, or a fermenter's product whose bases are all retired.
    /// Traders don't sell those.
    ///
    /// Modded: an item the game's own files don't have. Each modded material, food, mead or ammo whose value can be
    /// worked out is sold by its biome's traders like any other line.
    ///
    /// Worked out once per world, and again when the trader file, the items or the recipes change: a few thousand
    /// items, a few milliseconds.
    /// </summary>
    internal static class TraderValues
    {
        private class Info
        {
            public float Value = -1f;
            public int Tier = -1;
        }

        private static ObjectDB s_db;
        private static float s_nextCheck;
        private static int s_fileVersion = -1, s_itemCount = -1, s_recipeCount = -1, s_enabledCount = -1;
        private static readonly Dictionary<string, Info> s_info = new Dictionary<string, Info>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> s_retired = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, List<VillagerConfig.StockLine>> s_auto = new Dictionary<string, List<VillagerConfig.StockLine>>();
        private static HashSet<string> s_vanilla;

        // ---------- what other code asks ----------

        /// <summary>What one of an item is worth (0 when it can't be worked out).</summary>
        public static float Value(string prefab)
        {
            Refresh();
            return prefab != null && s_info.TryGetValue(prefab, out Info i) && i.Value > 0f ? i.Value : 0f;
        }

        /// <summary>The biome an item belongs to, as an index into BiomeInfo (-1: it can't be worked out).</summary>
        public static int TierOf(string prefab)
        {
            Refresh();
            return prefab != null && s_info.TryGetValue(prefab, out Info i) ? i.Tier : -1;
        }

        /// <summary>What a trader asks for 'stack' of an item: value x sellMarkup, rounded to 5 from 10 up (0: unknown).</summary>
        public static int SellPrice(string prefab, int stack)
        {
            float v = Value(prefab);
            if (v <= 0f) return 0;
            float p = v * Mathf.Max(0.01f, TraderConfig.Current.SellMarkup) * Mathf.Max(1, stack);
            return p >= 10f ? Mathf.Max(10, Mathf.RoundToInt(p / 5f) * 5) : Mathf.Max(1, Mathf.RoundToInt(p));
        }

        /// <summary>What a trader pays for one: value x buyShare (0: unknown).</summary>
        public static float BuyEach(string prefab)
        {
            float v = Value(prefab);
            return v > 0f ? v * Mathf.Max(0f, TraderConfig.Current.BuyShare) : 0f;
        }

        public static bool IsRetired(string prefab) { Refresh(); return s_retired.Contains(prefab ?? ""); }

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
                foreach (Match m in Regex.Matches(File.ReadAllText(path), @"/([A-Za-z0-9_\-]+)\.prefab")) s_vanilla.Add(m.Groups[1].Value);
            }
            catch (Exception e) { VLog.Once("vanilla-list", "couldn't read the game's item list: " + e.Message); }
            return s_vanilla;
        }

        // ---------- working it out ----------

        private static int Tier(string biomeId)
        {
            int t = Array.IndexOf(BiomeInfo.Ids, biomeId);
            return t < 0 ? 0 : t;
        }

        private static float BiomeValue(TraderConfig c, string biomeId)
        {
            if (c.Values.TryGetValue(biomeId ?? "", out float v)) return v;
            return c.Values.TryGetValue(BiomeInfo.Ids[Mathf.Clamp(Tier(biomeId), 0, BiomeInfo.Ids.Length - 1)], out v) ? v : 1f;
        }

        private static float BiomeValueOfTier(TraderConfig c, int tier) => BiomeValue(c, BiomeInfo.Ids[Mathf.Clamp(tier, 0, BiomeInfo.Ids.Length - 1)]);

        private static void Refresh()
        {
            ObjectDB db = ObjectDB.instance;
            TraderConfig c = TraderConfig.Current;
            if (db == null || c == null) return;
            // look for changes at most every 2 seconds; a new world or a new trader file at once
            bool same = db == s_db && s_fileVersion == TraderConfig.Version;
            if (same && Time.realtimeSinceStartup < s_nextCheck) return;
            s_nextCheck = Time.realtimeSinceStartup + 2f;
            int enabled = 0;
            foreach (Recipe r in db.m_recipes) if (r != null && r.m_enabled) enabled++;
            if (db == s_db && s_fileVersion == TraderConfig.Version && s_itemCount == db.m_items.Count
                && s_recipeCount == db.m_recipes.Count && s_enabledCount == enabled) return;
            s_db = db; s_fileVersion = TraderConfig.Version; s_itemCount = db.m_items.Count; s_recipeCount = db.m_recipes.Count; s_enabledCount = enabled;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try { Build(db, c); }
            catch (Exception e) { VLog.Once("trader-values", "couldn't work out item values for traders: " + e.Message); }
        }

        /// <summary>One way to make an item: what goes in (with amounts), and how many come out.</summary>
        private class Way
        {
            public readonly List<KeyValuePair<string, float>> In = new List<KeyValuePair<string, float>>();
            public string Fuel; public float FuelAmount;
            public float Out = 1f;
            public bool Fermented;
        }

        private static void Build(ObjectDB db, TraderConfig c)
        {
            s_info.Clear(); s_retired.Clear(); s_auto.Clear();

            // every way to make each item
            var ways = new Dictionary<string, List<Way>>(StringComparer.OrdinalIgnoreCase);
            var recipeCount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var enabledCount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            void AddWay(string to, Way w)
            {
                if (!ways.TryGetValue(to, out List<Way> l)) ways[to] = l = new List<Way>();
                l.Add(w);
            }
            foreach (Recipe r in db.m_recipes)
            {
                if (r == null || r.m_item == null) continue;
                string to = r.m_item.gameObject.name;
                recipeCount[to] = (recipeCount.TryGetValue(to, out int n) ? n : 0) + 1;
                if (!r.m_enabled || r.m_resources == null || r.m_resources.Length == 0) continue;
                enabledCount[to] = (enabledCount.TryGetValue(to, out int e) ? e : 0) + 1;
                if (CraftUtil.OneOf(r)) // any one ingredient: each is a way of its own
                {
                    foreach (Piece.Requirement q in r.m_resources)
                    {
                        if (q?.m_resItem == null || q.m_amount <= 0) continue;
                        var one = new Way { Out = Mathf.Max(1, r.m_amount + q.m_extraAmountOnlyOneIngredient) };
                        one.In.Add(new KeyValuePair<string, float>(q.m_resItem.gameObject.name, q.m_amount));
                        AddWay(to, one);
                    }
                    continue;
                }
                var w = new Way { Out = Mathf.Max(1, r.m_amount) };
                foreach (Piece.Requirement q in r.m_resources)
                    if (q?.m_resItem != null && q.m_amount > 0) w.In.Add(new KeyValuePair<string, float>(q.m_resItem.gameObject.name, q.m_amount));
                if (w.In.Count > 0) AddWay(to, w);
            }
            var fermentBases = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            if (ZNetScene.instance != null)
                foreach (GameObject go in ZNetScene.instance.m_prefabs)
                {
                    if (go == null) continue;
                    Smelter sm = go.GetComponent<Smelter>();
                    if (sm != null && sm.m_conversion != null)
                        foreach (Smelter.ItemConversion cv in sm.m_conversion)
                        {
                            if (cv?.m_from == null || cv.m_to == null) continue;
                            var w = new Way();
                            w.In.Add(new KeyValuePair<string, float>(cv.m_from.gameObject.name, 1f));
                            if (sm.m_fuelItem != null && sm.m_fuelPerProduct > 0) { w.Fuel = sm.m_fuelItem.gameObject.name; w.FuelAmount = sm.m_fuelPerProduct; }
                            AddWay(cv.m_to.gameObject.name, w);
                        }
                    CookingStation cs = go.GetComponent<CookingStation>();
                    if (cs != null && cs.m_conversion != null)
                        foreach (CookingStation.ItemConversion cv in cs.m_conversion)
                        {
                            if (cv?.m_from == null || cv.m_to == null) continue;
                            var w = new Way();
                            w.In.Add(new KeyValuePair<string, float>(cv.m_from.gameObject.name, 1f));
                            AddWay(cv.m_to.gameObject.name, w);
                        }
                    Fermenter fe = go.GetComponent<Fermenter>();
                    if (fe != null && fe.m_conversion != null)
                        foreach (Fermenter.ItemConversion cv in fe.m_conversion)
                        {
                            if (cv?.m_from == null || cv.m_to == null) continue;
                            string to = cv.m_to.gameObject.name, from = cv.m_from.gameObject.name;
                            var w = new Way { Out = Mathf.Max(1, cv.m_producedItems), Fermented = true };
                            w.In.Add(new KeyValuePair<string, float>(from, 1f));
                            AddWay(to, w);
                            if (!fermentBases.TryGetValue(to, out List<string> b)) fermentBases[to] = b = new List<string>();
                            b.Add(from);
                        }
                }

            // retired: every recipe off; or every fermenter base retired
            foreach (var kv in recipeCount)
                if (!enabledCount.ContainsKey(kv.Key)) s_retired.Add(kv.Key);
            foreach (var kv in fermentBases)
                if (!recipeCount.ContainsKey(kv.Key) && kv.Value.All(b => s_retired.Contains(b))) s_retired.Add(kv.Key);

            // the file's lines: raw values, fixed prices, and the items to work out from recipes
            var fromFile = new Dictionary<string, Info>(StringComparer.OrdinalIgnoreCase);
            foreach (BiomeStock b in c.Biomes.Values.OrderBy(b => Tier(b.Id)))
                foreach (VillagerConfig.StockLine l in b.Sells)
                {
                    if (fromFile.ContainsKey(l.Prefab)) continue;
                    var i = new Info { Tier = Tier(b.Id) };
                    if (string.IsNullOrEmpty(l.Kind)) i.Value = l.Price / (float)Mathf.Max(1, l.Stack) / Mathf.Max(0.01f, c.SellMarkup);
                    else if (l.Kind == TraderConfig.Made) i.Value = -2f; // from its recipes, below
                    else i.Value = BiomeValue(c, b.Id) * (c.Kinds.TryGetValue(l.Kind, out float k) ? k : 1f);
                    fromFile[l.Prefab] = i;
                }

            // rye and what's made of it, each with a biome. Traders of the Black Forest sell the rye as they do carrots, whatever
            // the age of the file; none stocks the rest.
            fromFile.TryGetValue("Carrot", out Info carrot);
            if (!fromFile.ContainsKey(HomeMenu.Rye))
                s_auto[BiomeInfo.Ids[HomeMenu.RyeBiome]] = new List<VillagerConfig.StockLine> { new VillagerConfig.StockLine { Prefab = HomeMenu.Rye, Stack = HomeMenu.RyeSold, Kind = "common", GlobalKey = "" } };
            void Ours(string name, int tier, float value)
            {
                if (!fromFile.ContainsKey(name)) fromFile[name] = new Info { Tier = tier, Value = value };
            }
            Ours(HomeMenu.Rye, HomeMenu.RyeBiome, carrot != null && carrot.Value > 0f ? carrot.Value : BiomeValueOfTier(c, HomeMenu.RyeBiome));
            Ours(HomeMenu.Flour, HomeMenu.FlourBiome, -2f);
            foreach (HomeDish d in HomeMenu.Dishes) Ours(d.Prefab, d.Biome, -2f);
            foreach (HomeBeer b in HomeMenu.Beers) Ours(b.Prefab, b.Biome, -2f);

            var busy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            float craft = Mathf.Max(0.01f, c.CraftMarkup);

            Info Get(string name)
            {
                if (s_info.TryGetValue(name, out Info done)) return done;
                var info = new Info();
                fromFile.TryGetValue(name, out Info listed);
                if (listed != null && listed.Value > 0f) { s_info[name] = listed; return listed; }
                if (!busy.Add(name)) return info; // a loop in the recipes: unknown this way round
                bool fermented = false;
                if (ways.TryGetValue(name, out List<Way> wl))
                    foreach (Way w in wl)
                    {
                        float sum = 0f; int top = -1; bool ok = true;
                        foreach (var kv in w.In)
                        {
                            Info q = Get(kv.Key);
                            if (q.Value <= 0f) { ok = false; break; }
                            sum += q.Value * kv.Value;
                            top = Mathf.Max(top, q.Tier);
                        }
                        if (!ok) continue;
                        if (w.Fuel != null) { Info f = Get(w.Fuel); if (f.Value > 0f) sum += f.Value * w.FuelAmount; }
                        float v = sum * craft / w.Out;
                        if (info.Value <= 0f || v < info.Value) { info.Value = v; info.Tier = top; fermented = w.Fermented; }
                    }
                if (listed != null && listed.Tier >= 0 && info.Value > 0f) info.Tier = Mathf.Max(info.Tier, listed.Tier);
                if (fermented && !HomeMenu.IsBeer(name) && info.Value > 0f && info.Tier >= 0)
                    info.Value = Mathf.Max(info.Value, BiomeValueOfTier(c, info.Tier) * c.MeadFloor);
                busy.Remove(name);
                s_info[name] = info;
                return info;
            }

            foreach (string name in fromFile.Keys.ToList()) Get(name);
            foreach (string name in ways.Keys.ToList()) Get(name);

            // modded items for sale
            foreach (GameObject go in db.m_items)
            {
                ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
                if (d == null) continue;
                string name = go.name;
                if (fromFile.ContainsKey(name) || !IsModded(name) || HomeMenu.IsOurs(name) || s_retired.Contains(name) || !Sellable(d.m_itemData.m_shared)) continue;
                if (!s_info.TryGetValue(name, out Info i) || i.Value <= 0f || i.Tier < 0) continue;
                int stack = d.m_itemData.m_shared.m_maxStackSize >= 20 ? 10 : 1;
                string id = BiomeInfo.Ids[Mathf.Clamp(i.Tier, 0, BiomeInfo.Ids.Length - 1)];
                if (!s_auto.TryGetValue(id, out List<VillagerConfig.StockLine> list)) s_auto[id] = list = new List<VillagerConfig.StockLine>();
                list.Add(new VillagerConfig.StockLine { Prefab = name, Stack = stack, Kind = TraderConfig.Made, GlobalKey = "" });
            }
        }

        /// <summary>What traders deal in, as the file's lists do: materials, food, meads and ammo; no gear.</summary>
        internal static bool Sellable(ItemDrop.ItemData.SharedData sh)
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
