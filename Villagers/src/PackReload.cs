using System.Runtime.CompilerServices;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// A villager's pack reads its items again only when the items changed.
    ///
    /// The game's container reads all its items again from the saved data whenever anything on its saved record changes
    /// (Container.Load compares the record's revision), and moving the object counts. A pack follows its villager, moved
    /// four times a second, so while they walked it made new copies of everything they carried several times a second.
    /// What they wore became old copies: they dressed again (hundreds of times a minute), and an archer's bow was
    /// taken off and put on again, which zeroes the game's draw timer (Humanoid.UnequipItem), so the draw never finished
    /// and the archer never shot.
    ///
    /// Now, when a pack's record changed but its items are byte for byte what was last read or saved, the pack takes
    /// the new revision as read and keeps its items. A real change (someone else put something in or took it out) is
    /// read as before.
    /// </summary>
    [HarmonyPatch]
    internal static class PackReload
    {
        private static readonly ConditionalWeakTable<Container, byte[]> s_last = new ConditionalWeakTable<Container, byte[]>();

        private static bool IsPack(Container c) => c != null && c.GetComponent<VillagerPack>() != null;

        private static byte[] Items(Container c)
        {
            ZDO z = c.m_nview != null ? c.m_nview.GetZDO() : null;
            return z?.GetByteArray(ZDOVars.s_items, null);
        }

        private static void Remember(Container c, byte[] items)
        {
            s_last.Remove(c);
            if (items != null) s_last.Add(c, (byte[])items.Clone());
        }

        private static bool Same(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        [HarmonyPatch(typeof(Container), "Load")]
        [HarmonyPrefix]
        private static bool LoadPrefix(Container __instance, ref bool __result)
        {
            if (!IsPack(__instance)) return true;
            ZDO z = __instance.m_nview != null ? __instance.m_nview.GetZDO() : null;
            if (z == null || z.DataRevision == __instance.m_lastRevision || __instance.m_inUse) return true;
            if (!s_last.TryGetValue(__instance, out byte[] prev) || !Same(prev, Items(__instance))) return true;
            __instance.m_lastRevision = z.DataRevision; // only moved: nothing to read again
            __result = false;
            return false;
        }

        [HarmonyPatch(typeof(Container), "Load")]
        [HarmonyPostfix]
        private static void LoadPostfix(Container __instance, bool __result)
        {
            if (!__result || !IsPack(__instance)) return;
            Remember(__instance, Items(__instance));
        }

        [HarmonyPatch(typeof(Container), "Save")]
        [HarmonyPostfix]
        private static void SavePostfix(Container __instance)
        {
            if (IsPack(__instance)) Remember(__instance, Items(__instance));
        }
    }
}
