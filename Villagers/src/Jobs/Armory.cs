using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Blacksmith's armory, worn. A villager asks for a stronger piece when the Blacksmith's chests keep one on the
    /// armory list (never for a slot locked in the villager panel); once they wear it, they hand the old piece back to the
    /// smith, marked to be recycled. The smith recycles it at the station that makes it (see Recycler), or stores it in the
    /// Blacksmith's chests when it can't be recycled.
    /// </summary>
    internal static class Armory
    {
        public const string RecycleKey = "vlg_recycle";
        public const string BetterPrefix = "better:";
        internal const string Choice = "armoury"; // on the tech tree

        public static bool ToRecycle(ItemDrop.ItemData it) => it != null && it.m_customData != null && it.m_customData.ContainsKey(RecycleKey);

        public static void MarkRecycle(ItemDrop.ItemData it)
        {
            if (it == null) return;
            if (it.m_customData == null) it.m_customData = new Dictionary<string, string>();
            it.m_customData[RecycleKey] = "1";
        }

        public static void Unmark(ItemDrop.ItemData it)
        {
            if (it?.m_customData != null) it.m_customData.Remove(RecycleKey);
        }

        /// <summary>
        /// Something other than this mod's own marks is kept on the item: an enchantment (Epic Loot), a gem, a name. It's
        /// worth more than its armor says, so it's never recycled.
        /// </summary>
        public static bool Special(ItemDrop.ItemData it)
        {
            if (it?.m_customData == null) return false;
            foreach (KeyValuePair<string, string> kv in it.m_customData)
                if (!kv.Key.StartsWith("vlg_", StringComparison.Ordinal) && !string.IsNullOrEmpty(kv.Value) && kv.Value != "null") return true;
            return false;
        }

        /// <summary>
        /// A piece you take is yours to keep: the mark comes off as it reaches your inventory. Left on, the smith broke it
        /// down as soon as you stored it in any of the settlement's chests.
        /// </summary>
        public static void Patch(Harmony h)
        {
            try
            {
                MethodBase changed = AccessTools.Method(typeof(Inventory), "Changed");
                if (changed == null) throw new Exception("not found");
                h.Patch(changed, postfix: new HarmonyMethod(typeof(Armory), nameof(ChangedPostfix)));
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Villagers: old armor you take from the armory may still be recycled once you store it ({e.Message})"); }
        }

        private static void ChangedPostfix(Inventory __instance)
        {
            Player p = Player.m_localPlayer;
            if (p == null || p.GetInventory() != __instance) return;
            foreach (ItemDrop.ItemData it in __instance.GetAllItems()) if (ToRecycle(it)) Unmark(it);
        }

        private static readonly ItemDrop.ItemData.ItemType[] s_slots =
        {
            ItemDrop.ItemData.ItemType.Helmet, ItemDrop.ItemData.ItemType.Chest, ItemDrop.ItemData.ItemType.Legs, ItemDrop.ItemData.ItemType.Shoulder
        };

        private static GearLocks.Slot LockSlot(ItemDrop.ItemData.ItemType t) =>
            t == ItemDrop.ItemData.ItemType.Helmet ? GearLocks.Slot.Helmet : t == ItemDrop.ItemData.ItemType.Chest ? GearLocks.Slot.Chest
            : t == ItemDrop.ItemData.ItemType.Legs ? GearLocks.Slot.Legs : GearLocks.Slot.Cape;

        /// <summary>The armory list: the Blacksmith sign's list, by prefab (empty when nothing is kept).</summary>
        public static Dictionary<string, int> List(Settlement s)
        {
            // the Blacksmith's and the Tannery's lists together (the larger amount wins).
            Dictionary<string, int> d = KeepLists.SignList(s, RoleSign.Role.Blacksmith);
            foreach (var kv in KeepLists.SignList(s, RoleSign.Role.Tannery))
                if (!d.TryGetValue(kv.Key, out int n) || kv.Value > n) d[kv.Key] = kv.Value;
            return d;
        }

        public static string SlotLabel(ItemDrop.ItemData.ItemType t) =>
            t == ItemDrop.ItemData.ItemType.Shoulder ? "cape" : t == ItemDrop.ItemData.ItemType.Chest ? "chest piece"
            : t == ItemDrop.ItemData.ItemType.Legs ? "leg piece" : "helmet";

        // ---------- asking for a stronger piece ----------

        /// <summary>A request for a stronger piece the armory keeps ("better:Chest:14", 14 being the armor worn now), or null.</summary>
        public static string BetterWanted(Villager v, List<ItemDrop.ItemData> items)
        {
            if (!VillagerConfig.ArmorySwaps.Value || v == null || !v.HasHome || !Tree.Has(v, Choice)) return null;
            Settlement s = Settlement.For(v.Center, v.Radius);
            Dictionary<string, int> list = List(s);
            if (list.Count == 0) return null;
            List<Container> chests = KeepLists.ArmoryChests(s);
            if (chests.Count == 0) return null;
            foreach (ItemDrop.ItemData.ItemType slot in s_slots)
            {
                if (GearLocks.Of(v, LockSlot(slot)).Length > 0) continue; // you picked what they wear there
                float worn = 0f;
                foreach (ItemDrop.ItemData it in items)
                    if (it.m_equipped && it.m_shared.m_itemType == slot) worn = Mathf.Max(worn, GearUtil.ArmorScore(it));
                foreach (Container c in chests)
                    foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                        if (it.m_shared.m_itemType == slot && !ToRecycle(it) && list.ContainsKey(ItemUtil.PrefabName(it)) && GearUtil.ArmorScore(it) > worn + 0.5f)
                            return BetterPrefix + slot + ":" + worn.ToString("0.#", CultureInfo.InvariantCulture);
            }
            return null;
        }

        /// <summary>For a better: request: the slot, and the armor it has to beat.</summary>
        public static bool ParseBetter(string what, out ItemDrop.ItemData.ItemType slot, out float worn)
        {
            slot = ItemDrop.ItemData.ItemType.None;
            worn = 0f;
            if (what == null || !what.StartsWith(BetterPrefix)) return false;
            string[] f = what.Substring(BetterPrefix.Length).Split(':');
            return f.Length == 2 && Enum.TryParse(f[0], out slot)
                   && float.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out worn);
        }

        public static bool MatchesBetter(string what, ItemDrop.ItemData it) =>
            ParseBetter(what, out ItemDrop.ItemData.ItemType slot, out float worn)
            && it.m_shared.m_itemType == slot && !ToRecycle(it) && GearUtil.ArmorScore(it) > worn + 0.5f;

        // ---------- handing the old piece back ----------

        /// <summary>
        /// At the chest they took a stronger piece from: a piece worse than the one now worn in its slot is left in
        /// that chest, marked for the smith to recycle. Kept when the slot is locked in the villager panel.
        /// </summary>
        public static void LeaveSpares(Villager v, Container chest)
        {
            if (!VillagerConfig.ArmorySwaps.Value || v == null || !v.IsRunHere || !v.PackReady || chest == null || !Tree.Has(v, Choice)) return;
            List<ItemDrop.ItemData> items = v.Pack.GetAllItems();
            var spare = new List<ItemDrop.ItemData>();
            foreach (ItemDrop.ItemData.ItemType slot in s_slots)
            {
                if (GearLocks.Of(v, LockSlot(slot)).Length > 0) continue;
                ItemDrop.ItemData worn = null;
                foreach (ItemDrop.ItemData it in items) if (it.m_equipped && it.m_shared.m_itemType == slot) { worn = it; break; }
                if (worn == null) continue;
                foreach (ItemDrop.ItemData it in items)
                    if (!it.m_equipped && it.m_shared.m_itemType == slot && GearUtil.ArmorScore(it) < GearUtil.ArmorScore(worn) - 0.01f && !Special(it)) spare.Add(it);
            }
            if (spare.Count == 0) return;
            foreach (ItemDrop.ItemData it in spare) MarkRecycle(it);
            int put = ChestUtil.Deposit(chest, v.Pack, it => spare.Contains(it));
            foreach (ItemDrop.ItemData it in v.Pack.GetAllItems()) if (spare.Contains(it)) Unmark(it); // no room: kept
        }
    }

    /// <summary>
    /// Recycling an old piece the way Azumatt's Recycle_N_Reclaim does it, when that mod is installed. Its settings are
    /// read from its own config (RecyclingRate, at least one back for single items, no zero yields, unknown recipes), and its
    /// public rules (GroupUtils: per-item rates and the items it won't reclaim) are asked by reflection; nothing of its code.
    /// The yield is the recipe's materials for every quality level the item has, times the rate, rounded down.
    /// Without Recycle_N_Reclaim nothing is recycled: old pieces are stored in the Blacksmith's chests.
    /// </summary>
    internal static class Recycler
    {
        private const string Guid = "Azumatt.Recycle_N_Reclaim";
        private static bool s_read, s_present;
        private static ConfigEntryBase s_rate, s_atLeastOne, s_noZero, s_unknown;
        private static MethodInfo s_override, s_excluded;

        public class Yield { public string Prefab; public string Name; public int Amount; }

        public static bool Present { get { Read(); return s_present && VillagerConfig.ArmoryRecycle.Value; } }

        private static void Read()
        {
            if (s_read) return;
            s_read = true;
            try
            {
                if (!Chainloader.PluginInfos.TryGetValue(Guid, out var info) || info?.Instance == null) return;
                s_present = true;
                foreach (KeyValuePair<ConfigDefinition, ConfigEntryBase> kv in info.Instance.Config)
                {
                    if (kv.Key.Key == "RecyclingRate") s_rate = kv.Value;
                    else if (kv.Key.Key == "UnstackableItemsAlwaysReturnAtLeastOneResource") s_atLeastOne = kv.Value;
                    else if (kv.Key.Key == "PreventZeroResourceYields") s_noZero = kv.Value;
                    else if (kv.Key.Key == "AllowRecyclingUnknownRecipes") s_unknown = kv.Value;
                }
                Type g = info.Instance.GetType().Assembly.GetType("Recycle_N_Reclaim.YAMLStuff.GroupUtils");
                if (g != null)
                {
                    s_override = g.GetMethod("GetRecycleRateOverride", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                    s_excluded = g.GetMethod("IsPrefabExcludedInReclaiming", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                }
                Plugin.Log.LogInfo($"Villagers: Recycle_N_Reclaim found; the Blacksmith recycles old armory pieces by its rules (rate {Rate(""):0.##})");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't read Recycle_N_Reclaim's settings ({e.Message}); old pieces are stored instead"); s_present = false; }
        }

        private static bool On(ConfigEntryBase e, bool fallback)
        {
            if (e == null) return fallback;
            object v = e.BoxedValue;
            if (v is bool b) return b;
            string s = v?.ToString() ?? "";
            return s.Equals("On", StringComparison.OrdinalIgnoreCase) || s.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        private static float Rate(string prefab)
        {
            try
            {
                if (s_override != null && prefab.Length > 0 && s_override.Invoke(null, new object[] { prefab }) is float f) return Mathf.Clamp01(f);
            }
            catch (Exception e) { VLog.Once("rnr-rate", "Recycle_N_Reclaim's rate override failed: " + (e.InnerException ?? e).Message); }
            object v = s_rate?.BoxedValue;
            return v is float r ? Mathf.Clamp01(r) : 0.5f;
        }

        private static bool Excluded(string prefab)
        {
            try { return s_excluded != null && s_excluded.Invoke(null, new object[] { prefab }) is bool b && b; }
            catch (Exception e) { VLog.Once("rnr-excl", "Recycle_N_Reclaim's exclude list failed: " + (e.InnerException ?? e).Message); return false; }
        }

        /// <summary>What recycling this item gives back, or null (with why) when it can't be recycled.</summary>
        public static List<Yield> YieldOf(ItemDrop.ItemData it, long owner, out Recipe recipe, out string why)
        {
            recipe = null;
            why = "";
            if (!Present) { why = "Recycle_N_Reclaim isn't installed"; return null; }
            if (Armory.Special(it)) { why = "it's enchanted, or carries something else of its own"; return null; }
            string prefab = ItemUtil.PrefabName(it);
            recipe = CraftUtil.RecipeFor(prefab);
            if (recipe == null) { why = "no recipe makes it"; return null; }
            if (Excluded(prefab)) { why = "Recycle_N_Reclaim leaves it out"; return null; }
            if (!On(s_unknown, false) && !KnownRecipes.Knows(owner, recipe)) { why = "its owner doesn't know the recipe"; return null; }
            if (CraftUtil.OneOf(recipe)) { why = "it can be made from different things"; return null; } // which one went in isn't known
            float rate = Rate(prefab);
            int crafts = Mathf.Max(1, it.m_stack / Mathf.Max(1, recipe.m_amount));
            var list = new List<Yield>();
            int total = 0;
            Yield biggest = null;
            float biggestRaw = 0f;
            foreach (Piece.Requirement req in recipe.m_resources)
            {
                if (req == null || !req.m_resItem || req.m_upgraderResource) continue;
                int spent = 0;
                for (int q = 1; q <= Mathf.Max(1, it.m_quality); q++) spent += req.GetAmount(q);
                if (spent <= 0) continue;
                float raw = spent * crafts * rate;
                var y = new Yield { Prefab = req.m_resItem.gameObject.name, Name = Loc.Of(req.m_resItem.m_itemData.m_shared.m_name), Amount = Mathf.FloorToInt(raw) };
                list.Add(y);
                total += y.Amount;
                if (raw > biggestRaw) { biggestRaw = raw; biggest = y; }
            }
            if (total == 0 && biggest != null && it.m_shared.m_maxStackSize <= 1 && On(s_atLeastOne, true)) { biggest.Amount = 1; total = 1; }
            if (total == 0 && On(s_noZero, true)) { why = "it would give nothing back"; return null; }
            list.RemoveAll(y => y.Amount <= 0);
            return list;
        }
    }
}
