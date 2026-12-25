using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A chest never loses items because this game thinks a stack is too big.
    ///
    /// The game reads a chest's saved items one stack at a time, cuts each to the item's stack size and forgets the rest
    /// (Inventory.AddItem). Where a mod's bigger stacks aren't known, as on a server without them or before the mod has set
    /// them, a stack of 200 is read as 50. The next time a villager puts something in or takes something out, the chest is
    /// saved like that and 150 are gone.
    ///
    /// While a chest, a pack or a tombstone is read, a stack bigger than the item's size keeps all it has. Only that stack
    /// gets the bigger size; the item itself stays as it was.
    /// </summary>
    internal static class StackGuard
    {
        private static int s_loading;

        public static void Patch(Harmony h)
        {
            MethodInfo load = AccessTools.Method(typeof(Container), "Load");
            // the one that makes an item from its saved values: the item's number, the amount, then the rest
            MethodInfo add = AccessTools.GetDeclaredMethods(typeof(Inventory)).FirstOrDefault(m =>
            {
                if (m.Name != "AddItem") return false;
                ParameterInfo[] p = m.GetParameters();
                return p.Length >= 12 && p[0].ParameterType == typeof(int) && p[1].ParameterType == typeof(int);
            });
            if (load == null || add == null) throw new MissingMethodException("Container.Load or Inventory.AddItem isn't as expected; big stacks may be cut in chests villagers use");
            h.Patch(load, prefix: new HarmonyMethod(typeof(StackGuard), nameof(LoadPrefix)), finalizer: new HarmonyMethod(typeof(StackGuard), nameof(LoadFinalizer)));
            h.Patch(add, prefix: new HarmonyMethod(typeof(StackGuard), nameof(AddPrefix)), finalizer: new HarmonyMethod(typeof(StackGuard), nameof(AddFinalizer)));
        }

        private static void LoadPrefix(out bool __state) { __state = true; s_loading++; }

        private static void LoadFinalizer(bool __state) { if (__state) s_loading--; }

        private sealed class Raised { public ItemDrop.ItemData.SharedData Of; public int Was; }

        // the new item is a copy of the game's own one, so that has the bigger size for as long as the copying takes
        private static void AddPrefix(int __0, int __1, out Raised __state)
        {
            __state = null;
            if (s_loading <= 0 || __1 <= 1 || ObjectDB.instance == null) return;
            GameObject prefab = ObjectDB.instance.GetItemPrefab(__0);
            ItemDrop d = prefab ? prefab.GetComponent<ItemDrop>() : null;
            ItemDrop.ItemData.SharedData sh = d != null ? d.m_itemData.m_shared : null;
            if (sh == null || __1 <= sh.m_maxStackSize) return;
            __state = new Raised { Of = sh, Was = sh.m_maxStackSize };
            sh.m_maxStackSize = __1;
        }

        private static void AddFinalizer(Raised __state) { if (__state != null) __state.Of.m_maxStackSize = __state.Was; }
    }
}
