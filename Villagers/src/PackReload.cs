using System.Runtime.CompilerServices;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// 0.124.4: a villager's pack reads its items again only when the items changed.
    ///
    /// The game's container reads all its items again from the saved data whenever anything on its saved record changes
    /// (Container.Load compares the record's revision), and moving the object counts. A pack follows its villager, moved
    /// four times a second, so while they walked it made new copies of everything they carried several times a second.
    /// What they wore became old copies: they dressed again (274 times a minute in villager_perf), and an archer's bow was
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
        // 0.124.4 test: when each pack was last really read again (its items changed outside this game's own saves)
        private static readonly ConditionalWeakTable<Container, float[]> s_rereadAt = new ConditionalWeakTable<Container, float[]>();
        private static readonly int K_PackName = "vlg_name".GetStableHashCode();
        internal static int Rereads;

        /// <summary>0.124.4 test: seconds since this pack was last read again, or -1 if never since the game started.</summary>
        internal static float SinceReread(Container c)
        {
            if (c == null || !s_rereadAt.TryGetValue(c, out float[] at)) return -1f;
            return UnityEngine.Time.time - at[0];
        }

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
            byte[] now = Items(__instance);
            if (s_last.TryGetValue(__instance, out byte[] prev))
            {
                // 0.124.4 test: not the first read: something changed the items without this game's Container.Save
                Rereads++;
                s_rereadAt.Remove(__instance);
                s_rereadAt.Add(__instance, new[] { UnityEngine.Time.time });
                ZDO z = __instance.m_nview.GetZDO();
                string who = z.GetString(K_PackName, "?");
                VLog.Once("pack-reread-" + who + "-" + (int)(UnityEngine.Time.time / 60f),
                    $"{who}'s pack was read again: its items changed outside this game's saves ({prev.Length} to {(now != null ? now.Length : 0)} bytes, owner here: {__instance.m_nview.IsOwner()})");
            }
            Remember(__instance, now);
        }

        [HarmonyPatch(typeof(Container), "Save")]
        [HarmonyPostfix]
        private static void SavePostfix(Container __instance)
        {
            if (IsPack(__instance)) Remember(__instance, Items(__instance));
        }
    }
}
