using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Shows Epic Loot's enchantments on what villagers wear and hold, as on a player.
    ///   In windows: the rarity's colour behind the item, and the item's name in that colour (Background, NameOf).
    ///   In the world: the glow of an enchanted weapon, the look of a legendary piece, an aura round whoever wears it.
    /// Epic Loot draws those only on a Player. Its own methods do the drawing here too, found by reflection once; none of its
    /// code is copied. One that's missing turns off only what it draws. Like a player's, a villager's glow is seen on the
    /// game that runs them.
    /// </summary>
    internal static class EpicLootShow
    {
        private const string BackName = "magicItemIconBG"; // what Epic Loot calls the picture it adds
        private const int OnWearer = 1;                    // its FxAttachMode.Player

        private delegate bool BackFn(GameObject icon, ItemDrop.ItemData item);
        private delegate string NameFn(ItemDrop.ItemData item, string color);

        private static bool s_read;
        private static BackFn s_back;
        private static NameFn s_name;
        private static MethodInfo s_itemFx, s_textures, s_fxName, s_attach, s_load;

        private static void Read()
        {
            if (s_read || !EpicLoot.Available) return;
            s_read = true;
            Assembly mod = EpicLoot.Mod;
            if (mod == null) return;
            Type[] types = AccessTools.GetTypesFromAssembly(mod);
            MethodInfo Find(string type, string method, params Type[] args) =>
                types.Where(t => t.Name == type).Select(t => t.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, args, null)).FirstOrDefault(m => m != null);

            MethodInfo back = Find("API", "ApplyMagicItemBackgroundToIcon", typeof(GameObject), typeof(ItemDrop.ItemData));
            if (back != null) s_back = Delegate.CreateDelegate(typeof(BackFn), back, false) as BackFn;
            MethodInfo name = Find("ItemDataExtensions", "GetDecoratedName", typeof(ItemDrop.ItemData), typeof(string));
            if (name != null) s_name = Delegate.CreateDelegate(typeof(NameFn), name, false) as NameFn;

            s_itemFx = Find("VisEquipment_Patch", "SetItemFx", typeof(GameObject), typeof(ItemDrop.ItemData));
            s_textures = Find("VisEquipment_Patch", "SetTextureOverrides", typeof(VisEquipment), typeof(List<GameObject>), typeof(string), typeof(ItemDrop.ItemData));
            s_attach = Find("VisEquipment_Patch", "AttachFx", typeof(Transform), typeof(string), typeof(GameObject));
            s_fxName = types.Where(t => t.Name == "VisEquipment_Patch").SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                .FirstOrDefault(m => m.Name == "GetEquipFxName" && m.ReturnType == typeof(string) && m.GetParameters().Length == 2);
            s_load = types.Where(t => t.Name == "EpicLoot").SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                .FirstOrDefault(m => m.Name == "LoadAsset" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)?.MakeGenericMethod(typeof(GameObject));
            if (s_back == null || s_name == null || s_itemFx == null || s_textures == null || s_attach == null || s_fxName == null || s_load == null)
                Plugin.Log.LogInfo("Villagers: this Epic Loot draws some of its enchantments in another way; those don't show on villagers");
        }

        // ---------- in windows ----------

        /// <summary>The rarity's colour behind an item's picture. A null item takes it away. The picture needs a parent of its own.</summary>
        public static void Background(GameObject icon, ItemDrop.ItemData it)
        {
            if (icon == null) return;
            Read();
            if (s_back == null) return;
            try
            {
                if (!s_back(icon, it) || it == null) return;
                // over the whole cell, as in the inventory, not only behind the picture
                RectTransform rt = icon.transform.parent.Find(BackName) as RectTransform;
                if (rt == null) return;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            catch (Exception e)
            {
                s_back = null;
                Plugin.Log.LogWarning("Villagers: couldn't show an item's Epic Loot rarity: " + e.Message);
            }
        }

        /// <summary>The item's name, in its rarity's colour when it's enchanted. In the player's language.</summary>
        public static string NameOf(ItemDrop.ItemData it)
        {
            string name = it.m_shared.m_name;
            Read();
            if (s_name != null && EpicLoot.HasMagic(it))
                try { name = s_name(it, null) ?? name; }
                catch { s_name = null; }
            return Localization.instance.Localize(name);
        }

        // ---------- in the world ----------

        public static void Patch(Harmony harmony)
        {
            if (!EpicLoot.Available) return;
            void After(string method, string postfix) =>
                harmony.Patch(AccessTools.Method(typeof(VisEquipment), method), postfix: new HarmonyMethod(typeof(EpicLootShow), postfix));
            After("SetRightHandEquipped", nameof(RightDrawn));
            After("SetLeftHandEquipped", nameof(LeftDrawn));
            After("SetHelmetEquipped", nameof(HelmetDrawn));
            After("SetChestEquipped", nameof(ChestDrawn));
            After("SetLegEquipped", nameof(LegsDrawn));
            After("SetShoulderEquipped", nameof(CapeDrawn));
        }

        private static void RightDrawn(VisEquipment __instance, bool __result, int __0) { if (__result) Held(__instance, __0, __instance.m_rightItemInstance, h => h.m_rightItem); }
        private static void LeftDrawn(VisEquipment __instance, bool __result, int __0) { if (__result) Held(__instance, __0, __instance.m_leftItemInstance, h => h.m_leftItem); }
        private static void HelmetDrawn(VisEquipment __instance, bool __result, int __0) { if (__result) Held(__instance, __0, __instance.m_helmetItemInstance, h => h.m_helmetItem); }
        private static void ChestDrawn(VisEquipment __instance, bool __result, int __0) { if (__result) Draw(__instance, __0, __instance.m_chestItemInstances, h => h.m_chestItem, false); }
        private static void LegsDrawn(VisEquipment __instance, bool __result, int __0) { if (__result) Draw(__instance, __0, __instance.m_legItemInstances, h => h.m_legItem, false); }
        private static void CapeDrawn(VisEquipment __instance, bool __result, int __0) { if (__result) Draw(__instance, __0, __instance.m_shoulderItemInstances, h => h.m_shoulderItem, false); }

        private static void Held(VisEquipment vis, int hash, GameObject drawn, Func<Humanoid, ItemDrop.ItemData> worn)
        {
            if (drawn != null) Draw(vis, hash, new List<GameObject> { drawn }, worn, true);
        }

        private static void Draw(VisEquipment vis, int hash, List<GameObject> drawn, Func<Humanoid, ItemDrop.ItemData> worn, bool glow)
        {
            if (hash == 0 || drawn == null || drawn.Count == 0 || Unseen) return;
            Villager v = vis.GetComponent<Villager>();
            if (v == null || v.m_humanoid == null) return;
            ItemDrop.ItemData it = worn(v.m_humanoid);
            if (!EpicLoot.HasMagic(it)) return;
            string prefab = ItemUtil.PrefabName(it);
            if (prefab.GetStableHashCode() != hash) return; // they show something else over it
            Read();
            try
            {
                s_textures?.Invoke(null, new object[] { vis, drawn, prefab, it });
                if (glow) s_itemFx?.Invoke(null, new object[] { drawn[0], it });
            }
            catch (Exception e) { VLog.Once("epic-show", "Villagers: couldn't draw an Epic Loot enchantment: " + (e.InnerException ?? e).Message); }
        }

        private static bool Unseen => ZNet.instance != null && ZNet.instance.IsDedicated(); // nobody looks at a dedicated server

        // ---------- round whoever wears it ----------

        private sealed class Auras
        {
            public int Sig;
            public readonly Dictionary<string, GameObject> On = new Dictionary<string, GameObject>();
        }

        private static readonly ConditionalWeakTable<Villager, Auras> s_auras = new ConditionalWeakTable<Villager, Auras>();
        private static readonly HashSet<string> s_want = new HashSet<string>();
        private static readonly List<string> s_drop = new List<string>();

        /// <summary>Every second on the game that runs the villager: the effects of what they have on, put on or taken off as it changes.</summary>
        public static void Tick(Villager v)
        {
            if (v.m_humanoid == null || Unseen || !EpicLoot.Available) return;
            int sig = 17;
            for (int i = 0; i < v.EquippedSlots; i++) unchecked { sig = sig * 31 + EpicLoot.MagicSig(v.EquippedAt(i)); }
            Auras a = s_auras.GetOrCreateValue(v);
            if (sig == a.Sig) return;
            a.Sig = sig;
            Read();
            if (s_fxName == null || s_load == null || s_attach == null) return;
            try
            {
                s_want.Clear();
                for (int i = 0; i < v.EquippedSlots; i++)
                {
                    ItemDrop.ItemData it = v.EquippedAt(i);
                    if (!EpicLoot.HasMagic(it)) continue;
                    var args = new object[] { it, null };
                    string fx = s_fxName.Invoke(null, args) as string;
                    if (!string.IsNullOrEmpty(fx) && args[1] != null && Convert.ToInt32(args[1]) == OnWearer) s_want.Add(fx);
                }
                Clear(a, s_want);
                foreach (string fx in s_want)
                {
                    if (a.On.ContainsKey(fx)) continue;
                    GameObject prefab = s_load.Invoke(null, new object[] { fx }) as GameObject;
                    GameObject made = prefab != null ? s_attach.Invoke(null, new object[] { v.transform, fx, prefab }) as GameObject : null;
                    if (made != null) a.On[fx] = made;
                }
            }
            catch (Exception e) { VLog.Once("epic-aura", "Villagers: couldn't show an Epic Loot effect: " + (e.InnerException ?? e).Message); }
        }

        /// <summary>Another game runs this villager now: that one shows them.</summary>
        public static void Drop(Villager v)
        {
            if (!s_auras.TryGetValue(v, out Auras a)) return;
            Clear(a, null);
            a.Sig = 0;
        }

        private static void Clear(Auras a, HashSet<string> keep)
        {
            s_drop.Clear();
            foreach (KeyValuePair<string, GameObject> kv in a.On)
                if (kv.Value == null || keep == null || !keep.Contains(kv.Key)) s_drop.Add(kv.Key);
            foreach (string fx in s_drop)
            {
                if (a.On[fx] != null) UnityEngine.Object.Destroy(a.On[fx]);
                a.On.Remove(fx);
            }
        }
    }
}
