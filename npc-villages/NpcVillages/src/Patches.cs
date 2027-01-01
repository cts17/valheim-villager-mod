using HarmonyLib;
using UnityEngine;

namespace NpcVillages
{
    // Each of these is put on by itself (Plugin.Awake), by name: one the game no longer has is named in the log and left out.
    // The arguments are taken by place (__0), so a renamed one does no harm.

    /// <summary>No building, and no taking down, inside a village: to the game it's a place like the ruins and stones.</summary>
    [HarmonyPatch(typeof(Location), "IsInsideNoBuildLocation")]
    internal static class NoBuildingPatch
    {
        private static void Postfix(Vector3 __0, ref bool __result)
        {
            if (!__result && ModConfig.NoBuilding.Value && VillageMarker.Covers(__0)) __result = true;
        }
    }

    /// <summary>A village's buildings don't break, and don't fall for want of support either, unless the setting says so.</summary>
    [HarmonyPatch(typeof(WearNTear), "ApplyDamage")]
    internal static class BuildingDamagePatch
    {
        private static bool Prefix(WearNTear __instance) => ModConfig.Breakable.Value || !VillageMarker.Ours(__instance.m_nview);
    }

    /// <summary>A village's pieces can't be taken down with the hammer, also where NoBuildingInside is off: it would put them back, and the wood would be free.</summary>
    [HarmonyPatch(typeof(Player), "CheckCanRemovePiece")]
    internal static class TakeDownPatch
    {
        private static bool Prefix(Player __instance, Piece __0, ref bool __result)
        {
            VillageMarker m = __0 != null ? VillageMarker.OwnerOf(__0.GetComponent<ZNetView>()) : null;
            if (m == null) return true;
            __instance.Message(MessageHud.MessageType.Center, $"This belongs to {m.Def?.Name ?? "the village"}");
            __result = false;
            return false;
        }
    }

    /// <summary>And one that breaks (BuildingsCanBreak) leaves nothing to pick up.</summary>
    [HarmonyPatch(typeof(Piece), "DropResources")]
    internal static class NoMaterialsPatch
    {
        private static bool Prefix(Piece __instance) => VillageMarker.OwnerOf(__instance.GetComponent<ZNetView>()) == null;
    }

    /// <summary>The same for pieces that drop something in a way of their own.</summary>
    [HarmonyPatch(typeof(DropOnDestroyed), "OnDestroyed")]
    internal static class NoDropsPatch
    {
        private static bool Prefix(DropOnDestroyed __instance) => VillageMarker.OwnerOf(__instance.GetComponent<ZNetView>()) == null;
    }

    /// <summary>
    /// The game goes past every building piece time and again to see whether it stands in the rain and what holds it up. A
    /// village's pieces can't come to harm from either, so for them that's left out. Not for one that's half worn: there the same
    /// round also shows how worn it is. And not with BuildingsCanBreak: then they wear and fall like anyone's.
    /// </summary>
    [HarmonyPatch(typeof(WearNTear), "UpdateWear")]
    internal static class WearCheckPatch
    {
        /// <summary>For npcv_speed: the game does all of it after all.</summary>
        internal static bool Everything;
        internal static int Left; // out, since it was last looked at

        internal static bool Needed(WearNTear w)
        {
            if (Everything || ModConfig.Breakable.Value || !VillageMarker.Ours(w.m_nview)) return true;
            if (w.m_nview.GetZDO().GetFloat(ZDOVars.s_health, w.m_health) < w.m_health) return true;
            Left++;
            return false;
        }

        private static bool Prefix(WearNTear __instance) => Needed(__instance);
    }

    /// <summary>The same for its look upwards for a roof, in games where that's a round of its own.</summary>
    [HarmonyPatch(typeof(WearNTear), "UpdateCover")]
    internal static class CoverCheckPatch
    {
        private static bool Prepare() => AccessTools.Method(typeof(WearNTear), "UpdateCover") != null;
        private static bool Prefix(WearNTear __instance) => WearCheckPatch.Needed(__instance);
    }

    /// <summary>With PeopleCanDie off, nothing hurts the people of a village.</summary>
    [HarmonyPatch(typeof(Character), "Damage")]
    internal static class PeopleDamagePatch
    {
        private static bool Prefix(Character __instance) =>
            ModConfig.PeopleDie.Value || !VillagersLink.IsResident(__instance.gameObject, out string village) || VillageMarker.Find(village) == null;
    }

    /// <summary>One of the creatures of a village's errand died. Runs on the one game that ran it.</summary>
    [HarmonyPatch(typeof(Character), "OnDeath")]
    internal static class FoeDeathPatch
    {
        private static void Prefix(Character __instance)
        {
            ZNetView v = __instance.m_nview;
            if (v == null || !v.IsValid() || !v.IsOwner()) return;
            ZDO z = v.GetZDO();
            string village = z.GetString(VillageMarker.K_Foe, "");
            if (village.Length > 0) Messages.Event(village, "foe", "", z.GetInt(VillageMarker.K_FoeStage, -1), z.GetInt(VillageMarker.K_FoeNumber, 0) - 1);
        }
    }

    /// <summary>The village's fires and torches burn on their own, also after they're loaded again.</summary>
    [HarmonyPatch(typeof(Fireplace), "Awake")]
    internal static class FirePatch
    {
        private static void Postfix(Fireplace __instance) => VillageMarker.Burn(__instance);
    }

    /// <summary>A supply crate says how its route is doing.</summary>
    [HarmonyPatch(typeof(Container), "GetHoverText")]
    internal static class CrateTextPatch
    {
        private static void Postfix(Container __instance, ref string __result)
        {
            SupplyCrate c = __instance.GetComponent<SupplyCrate>();
            if (c != null) __result += "\n" + c.Words();
        }
    }

    /// <summary>Esc closes the village's window, without the game's menu opening on the same press.</summary>
    [HarmonyPatch(typeof(Menu), "Update")]
    internal static class EscPatch
    {
        private static int s_frame = -1;

        private static bool Prefix()
        {
            if (s_frame == Time.frameCount) return false;
            if (!VillageWindow.IsOpen || !ZInput.GetKeyDown(KeyCode.Escape)) return true;
            VillageWindow.Close();
            s_frame = Time.frameCount;
            return false;
        }
    }
}
