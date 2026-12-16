using System;
using System.Reflection;
using BepInEx.Bootstrap;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.101.1: Epic Loot (randyknapp.mods.epicloot), as a soft dependency, for villagers' gear picks.
    ///
    /// Nearly all of Epic Loot's enchantments only work for a player: each effect checks for one in its own code, so a
    /// villager holding a "+8% fire" sword does no extra fire damage. Villagers therefore counts only what really works on
    /// a villager: armor % (already in ItemData.GetArmor, and now in villagers' own damage reduction too), and a small
    /// tie-breaker for durability % and Indestructible. It also gives the gear fingerprint the item's magic, so a
    /// re-enchanted item is noticed, and keeps a Throwable weapon from being thrown on a job swing.
    ///
    /// Epic Loot is read only through its public static class EpicLoot.API, found by reflection once and called through a
    /// typed delegate, so a call boxes and allocates nothing. Nothing of its code is copied. Without Epic Loot every
    /// helper returns its plain value.
    /// </summary>
    internal static class EpicLoot
    {
        private const string Guid = "randyknapp.mods.epicloot";

        /// <summary>Where Epic Loot keeps an item's magic in the game's m_customData (a JSON string). Only checked, never parsed.</summary>
        private const string MagicKey = Guid + "#EpicLoot.MagicItemComponent";

        private const string E_ModifyArmor = "ModifyArmor";
        private const string E_ModifyDurability = "ModifyDurability";
        private const string E_Indestructible = "Indestructible";
        private const string E_Throwable = "Throwable";

        /// <summary>The most the wear tie-breaker adds to a score: 3%.</summary>
        private const float WearBonusMax = 0.03f;
        /// <summary>A durability bonus this big (200%, Epic Loot's largest roll) earns the whole tie-breaker.</summary>
        private const float DurabilityForFullBonus = 2f;

        private delegate float TotalFn(Player player, ItemDrop.ItemData item, string effectType, float scale);
        private delegate bool ItemTestFn(ItemDrop.ItemData item);

        private static bool s_read;
        private static TotalFn s_total;           // API.GetTotalActiveMagicEffectValue(Player, ItemData, string, float)
        private static ItemTestFn s_unidentified; // API.IsUnidentified(ItemData), when there is one

        private static void Read()
        {
            if (s_read) return;
            s_read = true;
            try
            {
                if (!Chainloader.PluginInfos.TryGetValue(Guid, out var info) || info?.Instance == null) return;
                Type api = info.Instance.GetType().Assembly.GetType("EpicLoot.API");
                MethodInfo total = api?.GetMethod("GetTotalActiveMagicEffectValue", BindingFlags.Public | BindingFlags.Static, null,
                    new Type[] { typeof(Player), typeof(ItemDrop.ItemData), typeof(string), typeof(float) }, null);
                if (total == null || total.ReturnType != typeof(float))
                {
                    Plugin.Log.LogInfo("Villagers: Epic Loot found, but not the API call it needs (an older Epic Loot?); villagers pick gear without its enchantments");
                    return;
                }
                s_total = (TotalFn)Delegate.CreateDelegate(typeof(TotalFn), total, false);
                if (s_total == null) return;

                MethodInfo unid = api.GetMethod("IsUnidentified", BindingFlags.Public | BindingFlags.Static, null,
                    new Type[] { typeof(ItemDrop.ItemData) }, null);
                if (unid != null && unid.ReturnType == typeof(bool))
                    s_unidentified = (ItemTestFn)Delegate.CreateDelegate(typeof(ItemTestFn), unid, false);

                Plugin.Log.LogInfo($"Villagers: Epic Loot {info.Metadata.Version} found; villagers count the enchantments that work on them (armor, durability, indestructible)");
            }
            catch (Exception e)
            {
                s_total = null;
                Plugin.Log.LogWarning($"Villagers: couldn't link to Epic Loot ({e.Message}); villagers pick gear without its enchantments");
            }
        }

        /// <summary>The item's magic data, or null. One dictionary look-up; no Epic Loot code runs.</summary>
        private static string Raw(ItemDrop.ItemData it)
        {
            if (it == null || it.m_customData == null || it.m_customData.Count == 0) return null;
            string raw;
            if (!it.m_customData.TryGetValue(MagicKey, out raw) || string.IsNullOrEmpty(raw) || raw == "null") return null;
            return raw;
        }

        /// <summary>True when the item has Epic Loot magic and Epic Loot is linked.</summary>
        private static bool Linked(ItemDrop.ItemData it)
        {
            if (Raw(it) == null) return false;
            Read();
            return s_total != null;
        }

        /// <summary>The item's own total for one effect as a fraction (8% gives 0.08). 0 when it has none.</summary>
        private static float Frac(ItemDrop.ItemData it, string effect)
        {
            TotalFn fn = s_total;
            if (fn == null) return 0f;
            try { return fn(null, it, effect, 0.01f); }
            catch (Exception e)
            {
                s_total = null; // stop asking for the rest of the session
                Plugin.Log.LogWarning($"Villagers: reading Epic Loot's enchantments failed ({e.Message}); villagers stop counting them");
                return 0f;
            }
        }

        private static bool Unidentified(ItemDrop.ItemData it)
        {
            ItemTestFn fn = s_unidentified;
            if (fn == null) return false;
            try { return fn(it); }
            catch { s_unidentified = null; return false; }
        }

        /// <summary>A fingerprint of the item's magic for the gear fingerprint, 0 for none. Allocates nothing.</summary>
        public static int MagicSig(ItemDrop.ItemData it)
        {
            string raw = Raw(it);
            return raw == null ? 0 : raw.GetHashCode();
        }

        /// <summary>
        /// What the item's own armor enchantment multiplies its armor by (1 without one). Epic Loot adds the same
        /// to ItemData.GetArmor for anyone; villagers' damage reduction adds up the pieces itself, so it asks here.
        /// </summary>
        public static float ArmorFactor(ItemDrop.ItemData it)
        {
            if (!Linked(it)) return 1f;
            return Mathf.Max(0f, 1f + Frac(it, E_ModifyArmor));
        }

        /// <summary>
        /// Tie-breaker for gear that lasts: x1.03 for Indestructible, up to x1.03 for durability %, else 1. Both work
        /// on villagers (Epic Loot changes the item itself, whoever holds it).
        /// </summary>
        public static float WearFactor(ItemDrop.ItemData it)
        {
            if (!Linked(it) || Unidentified(it)) return 1f;
            if (Frac(it, E_Indestructible) > 0f) return 1f + WearBonusMax;
            float dur = Frac(it, E_ModifyDurability);
            if (dur <= 0f) return 1f;
            return 1f + WearBonusMax * Mathf.Clamp01(dur / DurabilityForFullBonus);
        }

        /// <summary>
        /// Epic Loot's Throwable turns any Humanoid's second attack into a throw, so a villager's power swing with such
        /// a weapon would throw it away.
        /// </summary>
        public static bool IsThrowable(ItemDrop.ItemData it) => Linked(it) && Frac(it, E_Throwable) > 0f;
    }
}
