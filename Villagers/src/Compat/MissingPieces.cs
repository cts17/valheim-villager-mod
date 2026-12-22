using System;
using System.Reflection;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// MissingPieces (BentoG) as a soft dependency: its Wooden Drawer (piece_chest_wooden_drawer). No reference to its DLL.
    ///
    /// The drawer is a game chest (Container) with a sign on its front, and a CustomInteract of MissingPieces' own that takes
    /// the clicks: E opens the chest, Shift+E edits the sign, and its hover text is the chest's (so a chest label shows on
    /// it, and workers use it like any chest). But CustomInteract turns down every item used on it, so a label couldn't be
    /// set: an item used on a drawer goes to the chest-label toggle here. Shift+E stays the sign's, so "Keep for me" isn't
    /// offered on a drawer.
    /// </summary>
    internal static class MissingPieces
    {
        private const string Assembly = "MissingPieces";
        private const string InteractType = "CustomInteract";

        private static Type s_interact;
        private static FieldInfo s_container;

        private static Type Interact()
        {
            if (s_interact != null) return s_interact;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                if (a.GetName().Name == Assembly) { s_interact = a.GetType(InteractType, false); break; }
            return s_interact;
        }

        /// <summary>A MissingPieces drawer (or any of its chests whose clicks its CustomInteract takes).</summary>
        public static bool IsDrawer(Container c)
        {
            Type t = s_interact;
            return t != null && c != null && c.GetComponent(t) != null;
        }

        public static void Patch(Harmony h)
        {
            Type t = Interact();
            if (t == null) return;
            s_container = AccessTools.Field(t, "Container");
            MethodInfo use = AccessTools.Method(t, "UseItem", new[] { typeof(Humanoid), typeof(ItemDrop.ItemData) });
            if (s_container == null || s_container.FieldType != typeof(Container) || use == null || use.ReturnType != typeof(bool))
            {
                s_interact = null;
                Plugin.Log.LogInfo("Villagers: MissingPieces found, but not the drawer it's known to have; its drawers can't be labelled with an item");
                return;
            }
            h.Patch(use, prefix: new HarmonyMethod(typeof(MissingPieces), nameof(UseItemPrefix)));
            Plugin.Log.LogInfo("Villagers: MissingPieces' drawers take chest labels");
        }

        private static bool UseItemPrefix(object __instance, Humanoid __0, ItemDrop.ItemData __1, ref bool __result)
        {
            try
            {
                if (!(__0 is Player p) || p != Player.m_localPlayer || __1 == null) return true;
                if (!(s_container.GetValue(__instance) is Container c) || !ChestLabels.Toggle(c, p, __1)) return true;
                __result = true;
                return false;
            }
            catch (Exception e) { VLog.Once("mp-drawer", "Villagers: labelling a MissingPieces drawer failed: " + e.Message); return true; }
        }
    }
}
