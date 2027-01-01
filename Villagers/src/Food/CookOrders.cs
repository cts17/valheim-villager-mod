using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The food players ordered in a settlement (the Tavern menu, amounts on the Stock tab, approved requests for a named
    /// food, the default dishes while they're on), with everything that goes into it: flour, dough, raw pies, cooked meat.
    /// Ordering a dish is the go-ahead for all of that. The cook and the stoker both work from it.
    /// </summary>
    internal sealed class CookOrders
    {
        private Dictionary<string, int> m_need;
        private Dictionary<string, int> m_held;

        /// <summary>The item is ordered, or goes into something that is.</summary>
        public bool Has(string prefab) => m_need.ContainsKey(prefab);

        /// <summary>How many there should be (0: not part of any order).</summary>
        public int Total(string prefab) => m_need.TryGetValue(prefab, out int n) ? n : 0;

        /// <summary>How many of those are still missing.</summary>
        public int Short(string prefab) => Mathf.Max(0, Total(prefab) - Held(prefab));

        private int Held(string prefab) => m_held.TryGetValue(prefab, out int n) ? n : 0;

        public Dictionary<string, int>.KeyCollection Items => m_need.Keys;

        /// <summary>Worked out now, for this worker's settlement.</summary>
        public static CookOrders For(Settlement s, Villager v)
        {
            Refresh();
            var o = new CookOrders { m_held = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) };
            foreach (KeyValuePair<string, int> kv in s.Stock()) o.m_held[kv.Key] = o.Held(kv.Key) + kv.Value;
            // dough waits in the cook's pack for the oven
            foreach (Villager w in Requests.Around(v.Center, v.Radius))
            {
                if (!w.PackReady || w.CurrentMode != Villager.Mode.Work || (w != v && !w.Holds(Villager.JobType.Cook))) continue;
                foreach (ItemDrop.ItemData it in w.Pack.GetAllItems())
                {
                    if (it.m_equipped || QuickSlots.Keeps(w, it)) continue;
                    string p = ItemUtil.PrefabName(it);
                    o.m_held[p] = o.Held(p) + it.m_stack;
                }
            }

            var orders = new List<KeyValuePair<string, int>>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Order(string prefab, int n) { if (seen.Add(prefab)) orders.Add(new KeyValuePair<string, int>(prefab, n)); }

            RoleSign tavern = KeepLists.TavernMenu(s);
            bool menu = tavern != null;
            if (menu)
                foreach (KeyValuePair<string, int> kv in tavern.ListOrDefault()) Order(kv.Key, kv.Value);
            else if (StockControl.Defaults(s))
                foreach (KeyValuePair<string, int> kv in VillagerConfig.DefaultMeals)
                {
                    int max = StockControl.Max(s, kv.Key);
                    if (Known(v, kv.Key)) Order(kv.Key, max >= 0 ? max : kv.Value);
                }
            foreach (KeyValuePair<string, StockRule> kv in StockControl.Rules(s))
                if (kv.Value.Max > 0 && !kv.Key.StartsWith("Feast") && Dish(kv.Key) && Known(v, kv.Key)) Order(kv.Key, kv.Value.Max);
            if (!menu && !StockControl.Defaults(s))
                foreach (VillagerRequest q in Requests.Ranked(v.Center, v.Radius, RequestKind.Food))
                {
                    // "a meal" can be anything, so only what's asked for by name says what goes into it
                    if (!q.What.StartsWith("item:") || !Requests.MayMakeFor(s, q)) continue;
                    string prefab = q.What.Substring(5);
                    if (Known(v, prefab)) Order(prefab, 1);
                }

            o.m_need = OrderRules.Need(orders, o.Held, How, p => StockControl.Max(s, p));
            return o;
        }

        /// <summary>A food, or what a cooking station turns into one.</summary>
        private static bool Dish(string prefab)
        {
            if (How(prefab) == null) return false;
            if (s_raw.Contains(prefab)) return true;
            ItemDrop.ItemData it = UiKit.ItemData(prefab);
            return it != null && ItemUtil.IsFood(it);
        }

        /// <summary>The owner has learned the dish: its recipe, or for something baked, its dough's.</summary>
        private static bool Known(Villager v, string prefab)
        {
            Recipe r = RecipeOf(prefab);
            if (r == null && s_cooked.TryGetValue(prefab, out string raw)) r = RecipeOf(raw);
            return r == null || KnownRecipes.Knows(v.OwnerId, r);
        }

        // ---------- how things are made ----------

        private static readonly Dictionary<string, string> s_cooked = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // cooked or baked: from what
        private static readonly Dictionary<string, string> s_milled = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> s_raw = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static ZNetScene s_of;

        /// <summary>The recipe a cook makes it by, at a station or by hand, or null.</summary>
        public static Recipe RecipeOf(string prefab)
        {
            Recipe r = CraftUtil.RecipeFor(prefab);
            return r != null && VillagerConfig.CookStationSet.Contains(r.m_craftingStation.m_name) ? r : HomeFoods.HandRecipe(prefab);
        }

        private static Way How(string prefab)
        {
            Refresh();
            Recipe r = RecipeOf(prefab);
            if (r != null)
            {
                var needs = new List<Ingredient>();
                if (!CraftUtil.OneOf(r)) // any one of many (raw fish): none of them in particular
                    foreach (Piece.Requirement q in r.m_resources)
                        if (CraftUtil.Paid(q) && q.GetAmount(1) > 0) needs.Add(new Ingredient(CraftUtil.Prefab(q.m_resItem), q.GetAmount(1)));
                return new Way(r.m_amount, needs.ToArray());
            }
            if (s_cooked.TryGetValue(prefab, out string from) || s_milled.TryGetValue(prefab, out from)) return new Way(1, new Ingredient(from, 1));
            return null;
        }

        /// <summary>What cooking stations, ovens and mills turn into what, looked up once per world.</summary>
        private static void Refresh()
        {
            ZNetScene zs = ZNetScene.instance;
            if (zs == null || ReferenceEquals(zs, s_of)) return;
            s_of = zs;
            s_cooked.Clear();
            s_milled.Clear();
            s_raw.Clear();
            foreach (GameObject go in zs.m_prefabs)
            {
                if (!go) continue;
                CookingStation cs = go.GetComponent<CookingStation>();
                if (cs != null && cs.m_conversion != null)
                    foreach (CookingStation.ItemConversion c in cs.m_conversion)
                    {
                        if (c == null || !c.m_from || !c.m_to) continue;
                        s_raw.Add(c.m_from.gameObject.name);
                        if (!s_cooked.ContainsKey(c.m_to.gameObject.name)) s_cooked[c.m_to.gameObject.name] = c.m_from.gameObject.name;
                    }
                Smelter sm = go.GetComponent<Smelter>();
                if (sm != null && sm.m_conversion != null && (sm.m_fuelItem == null || sm.m_maxFuel <= 0)) // a mill burns nothing
                    foreach (Smelter.ItemConversion c in sm.m_conversion)
                        if (c != null && c.m_from && c.m_to && !s_milled.ContainsKey(c.m_to.gameObject.name)) s_milled[c.m_to.gameObject.name] = c.m_from.gameObject.name;
            }
        }
    }
}
