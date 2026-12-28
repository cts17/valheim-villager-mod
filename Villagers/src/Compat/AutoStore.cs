using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// AzuAutoStore (Azumatt) as a soft dependency. No reference to its DLL.
    ///
    /// Its store key puts your things in the chests near you that already hold some. It only knows chests a player built, so
    /// a villager's pack isn't one of them. That's as well: it would also pull whatever lies on the ground into the pack.
    /// So once it has filled the chests, your companions take what's left that they already carry. Its favorites, its
    /// hotbar setting, its quick slots and its range count here too. With a villager's window open, where its own key does
    /// nothing, the same key works the Stack button.
    /// </summary>
    internal static class AutoStore
    {
        private const string Assembly = "AzuAutoStore";

        private static Func<ItemDrop.ItemData, List<ItemDrop.ItemData>, bool> s_skip;
        private static Func<List<ItemDrop.ItemData>> s_quick;
        private static ConfigEntryBase s_range;
        private static ConfigEntry<KeyboardShortcut> s_key;

        public static void Patch(Harmony h)
        {
            Assembly a = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetName().Name == Assembly);
            if (a == null) return;
            Type[] types = AccessTools.GetTypesFromAssembly(a);
            Type plugin = types.FirstOrDefault(t => t.Name == "AzuAutoStorePlugin");
            MethodInfo store = Find(types, "Functions", "TryStore", typeof(void));
            MethodInfo skip = Find(types, "VanillaContainers", "ShouldSkip", typeof(bool), typeof(ItemDrop.ItemData), typeof(List<ItemDrop.ItemData>));
            MethodInfo quick = Find(types, "VanillaContainers", "QuickSlots", typeof(List<ItemDrop.ItemData>));
            if (plugin == null || store == null || skip == null || quick == null)
            {
                // without its favorites we can't tell what you want to keep, so its key leaves companions alone
                Plugin.Log.LogWarning("Villagers: AzuAutoStore found, but not the parts it's known to have; its store key won't reach companions");
                return;
            }
            s_skip = (Func<ItemDrop.ItemData, List<ItemDrop.ItemData>, bool>)Delegate.CreateDelegate(typeof(Func<ItemDrop.ItemData, List<ItemDrop.ItemData>, bool>), skip);
            s_quick = (Func<List<ItemDrop.ItemData>>)Delegate.CreateDelegate(typeof(Func<List<ItemDrop.ItemData>>), quick);
            s_range = AccessTools.Field(plugin, "PlayerRange")?.GetValue(null) as ConfigEntryBase;
            s_key = AccessTools.Field(plugin, "_storeShortcut")?.GetValue(null) as ConfigEntry<KeyboardShortcut>;
            h.Patch(store, postfix: new HarmonyMethod(typeof(AutoStore), nameof(StoredPostfix)));
            Plugin.Log.LogInfo("Villagers: AzuAutoStore's store key also stacks into companions' packs");
        }

        private static MethodInfo Find(Type[] types, string type, string method, Type returns, params Type[] args) =>
            types.Where(t => t.Name == type).SelectMany(t => t.GetMethods(AccessTools.allDeclared)).FirstOrDefault(m =>
                m.IsStatic && m.Name == method && m.ReturnType == returns
                && m.GetParameters().Select(p => p.ParameterType).SequenceEqual(args));

        private static void StoredPostfix()
        {
            try { PackStacking.IntoCompanions(Player.m_localPlayer, s_range != null ? Convert.ToSingle(s_range.BoxedValue) : 14f); }
            catch (Exception e) { VLog.Once("autostore", "Villagers: stacking into companions' packs failed: " + e); }
        }

        /// <summary>The store key, for a villager's window. AzuAutoStore itself ignores it while your inventory is open.</summary>
        public static bool KeyDown => s_key != null && Plugin.Pressed(s_key.Value) && !Plugin.ChatOrConsole();

        /// <summary>You keep this: favorited, or in your hotbar or quick slots. Without AzuAutoStore, only the hotbar.</summary>
        public static bool Keeps(ItemDrop.ItemData it) => s_skip != null ? s_skip(it, s_quick() ?? new List<ItemDrop.ItemData>()) : it.m_gridPos.y == 0;
    }
}
