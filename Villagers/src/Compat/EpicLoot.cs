using System;
using System.Reflection;
using BepInEx.Bootstrap;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Epic Loot (randyknapp.mods.epicloot), as a soft dependency, for villagers' gear picks.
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
    ///
    /// EpicLootEffects makes the enchantments that matter in a fight work on villagers too (damage, resistances, block,
    /// life steal, health, regen, speed); this class only reads the numbers for it (Effect, Flat, ResistCap).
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
        private delegate string DefinitionFn(string effectType);

        private static bool s_read;
        private static TotalFn s_total;           // API.GetTotalActiveMagicEffectValue(Player, ItemData, string, float)
        private static ItemTestFn s_unidentified; // API.IsUnidentified(ItemData), when there is one
        private static DefinitionFn s_definition; // API.GetMagicItemEffectDefinition(string), an effect's settings as JSON
        private static readonly System.Collections.Generic.Dictionary<string, float> s_caps = new System.Collections.Generic.Dictionary<string, float>();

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

                MethodInfo def = api.GetMethod("GetMagicItemEffectDefinition", BindingFlags.Public | BindingFlags.Static, null,
                    new Type[] { typeof(string) }, null);
                if (def != null && def.ReturnType == typeof(string))
                    s_definition = (DefinitionFn)Delegate.CreateDelegate(typeof(DefinitionFn), def, false);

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
        private static float Frac(ItemDrop.ItemData it, string effect) => Total(it, effect, 0.01f);

        private static float Total(ItemDrop.ItemData it, string effect, float scale)
        {
            TotalFn fn = s_total;
            if (fn == null) return 0f;
            try { return fn(null, it, effect, scale); }
            catch (Exception e)
            {
                s_total = null; // stop asking for the rest of the session
                Plugin.Log.LogWarning($"Villagers: reading Epic Loot's enchantments failed ({e.Message}); villagers stop counting them");
                return 0f;
            }
        }

        /// <summary>Its assembly, or null without it.</summary>
        internal static Assembly Mod => Chainloader.PluginInfos.TryGetValue(Guid, out var info) && info?.Instance != null ? info.Instance.GetType().Assembly : null;

        /// <summary>True when Epic Loot is installed and linked (its API answers).</summary>
        public static bool Available { get { Read(); return s_total != null; } }

        /// <summary>True when the item carries Epic Loot magic that works (linked, and identified).</summary>
        public static bool HasMagic(ItemDrop.ItemData it) => Linked(it) && !Unidentified(it);

        /// <summary>A percentage effect on this item as a fraction (+8% gives 0.08); 0 without it.</summary>
        public static float Effect(ItemDrop.ItemData it, string effect) => HasMagic(it) ? Frac(it, effect) : 0f;

        /// <summary>A flat effect on this item (+20 health gives 20); 0 without it.</summary>
        public static float Flat(ItemDrop.ItemData it, string effect) => HasMagic(it) ? Total(it, effect, 1f) : 0f;

        /// <summary>
        /// The most a resistance effect may reach, as Epic Loot sets it: the effect's own MaxResistance (in its effect
        /// settings, 25% by default), else its group's (physical or elemental), else no cap. Read once per effect.
        /// </summary>
        public static float ResistCap(string effect, string group)
        {
            if (s_caps.TryGetValue(effect, out float cap)) return cap;
            cap = ReadCap(effect);
            if (cap < 0f && group != null) cap = ReadCap(group);
            if (cap < 0f) cap = 1f;
            s_caps[effect] = cap;
            return cap;
        }

        private static float ReadCap(string effect)
        {
            Read();
            DefinitionFn fn = s_definition;
            if (fn == null) return -1f;
            try
            {
                string json = fn(effect);
                if (string.IsNullOrEmpty(json)) return -1f;
                var m = System.Text.RegularExpressions.Regex.Match(json, "\"MaxResistance\"\\s*:\\s*\"?([0-9]+(?:\\.[0-9]+)?)");
                if (!m.Success) return -1f;
                return Mathf.Clamp01(float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) / 100f);
            }
            catch { return -1f; }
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
        /// Scaled by EpicLootStrength while EpicLootEffects is on.
        /// </summary>
        public static float ArmorFactor(ItemDrop.ItemData it)
        {
            if (!Linked(it)) return 1f;
            float s = EpicLootEffects.On ? EpicLootEffects.Strength : 1f;
            return Mathf.Max(0f, 1f + Frac(it, E_ModifyArmor) * s);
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
