using HarmonyLib;

namespace Villagers
{
    [HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
    internal static class MonsterAI_UpdateAI_Patch
    {
        private static bool Prefix(MonsterAI __instance, float dt)
        {
            if (!__instance.TryGetComponent(out Villager v)) return true;
            return v.LetVanillaAIRun(dt);
        }
    }

    [HarmonyPatch(typeof(Character), nameof(Character.GetHoverText))]
    internal static class Character_GetHoverText_Patch
    {
        private static void Postfix(Character __instance, ref string __result)
        {
            if (__instance.TryGetComponent(out Villager v) && v.IsValid) __result = v.GetHoverText();
        }
    }

    [HarmonyPatch(typeof(Character), nameof(Character.GetHoverName))]
    internal static class Character_GetHoverName_Patch
    {
        private static void Postfix(Character __instance, ref string __result)
        {
            if (__instance.TryGetComponent(out Villager v) && v.IsValid) __result = v.VName;
        }
    }

    [HarmonyPatch(typeof(Game), nameof(Game.Start))]
    internal static class Game_Start_Patch
    {
        private static void Postfix()
        {
            Net.RegisterRpcs();
            Respawner.RegisterRpc();
            ZRoutedRpc.instance.Register<long, UnityEngine.Vector3, UnityEngine.Vector3>(Villager.RecallRpc, Villager.RPC_Recall);
            Ownership.RegisterRpcs();
            Plugin.Log.LogInfo($"Villagers: server = {Net.IsServer}, Serverbound = {Net.ServerboundLoaded}, " +
                               $"server can run villagers = {Net.ServerCanRun}, this PC is willing = {Ownership.WillingHere}");
        }
    }

    /// <summary>Tells a villager pack when you open or close it, so the server can hand it back afterwards.</summary>
    [HarmonyPatch(typeof(Container), nameof(Container.SetInUse))]
    internal static class Container_SetInUse_Patch
    {
        private static void Postfix(Container __instance, bool inUse)
        {
            VillagerPack pack = __instance.GetComponent<VillagerPack>();
            if (pack != null) pack.OnUseChanged(inUse);
        }
    }
}
