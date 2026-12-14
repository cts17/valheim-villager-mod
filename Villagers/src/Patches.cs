using HarmonyLib;

namespace Villagers
{
    [HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
    internal static class MonsterAI_UpdateAI_Patch
    {
        private static bool Prefix(MonsterAI __instance, float dt)
        {
            if (!__instance.TryGetComponent(out Villager v)) return true;
            // 0.67.0: an error in our brain mustn't reach the game's loop (see UpdateGuard): the game's AI runs this tick.
            try { return v.LetVanillaAIRun(dt); }
            catch (System.Exception e) { UpdateGuard.Report("brain", e); return true; }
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
            if (__instance.TryGetComponent(out Villager v) && v.IsValid) __result = v.FullName; // 0.70.0: with their byname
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
            Travel.Register(); // 0.15.0: followers come through portals and dungeon doors
            FollowerCatchUp.Register(); // 0.30.0: a follower left behind comes to you
            TraderConfig.Register(); // 0.18.0: the server's trader file
            KnownRecipes.Register(); // 0.40.0: recipe lists by message, not on the player object
            HiringConfig.Register(); // 0.23.0: the server's hiring file
            Errands.Register();      // 0.24.0: kill counts for errands
            ZRoutedRpc.instance.Register<long, long, long, long>(CombatDriver.TauntRpc, CombatDriver.RPC_Taunt); // 0.17.0
            Ownership.RegisterRpcs();
            Roster.Register(); // 0.21.0: the villager list
            Omens.Register();
            Expedition.Register(); // 0.85.0  // 0.73.0: when the next raid roll is due
            GuardCall.Register(); // 0.77.0: workers in danger call the guards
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
            else ChestUtil.OnUseChanged(__instance, inUse); // 0.17.1: other PCs can see the chest is open
        }
    }

    /// <summary>0.17.1: the owner of a chest handed it to someone opening it.</summary>
    [HarmonyPatch(typeof(Container), nameof(Container.RPC_RequestOpen))]
    internal static class Container_RPC_RequestOpen_Patch
    {
        private static void Postfix(Container __instance, long uid)
        {
            ChestUtil.OnOpenRequested(__instance, uid);
        }
    }

    /// <summary>0.17.1: write what's worth keeping before the world is saved on the way out.</summary>
    [HarmonyPatch(typeof(ZNet), nameof(ZNet.Shutdown))]
    internal static class ZNet_Shutdown_Patch
    {
        private static void Prefix()
        {
            try { RouteMemory.SaveAll(); }
            catch (System.Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't save remembered routes: {e.Message}"); }
        }
    }

    /// <summary>0.17.1: leaving a world. Shared lists and caches start empty in the next one.</summary>
    [HarmonyPatch(typeof(ZNet), "OnDestroy")]
    internal static class ZNet_OnDestroy_Patch
    {
        private static void Postfix() => WorldReset.Run();
    }
}

namespace Villagers
{
    /// <summary>
    /// 0.66.0: the game's creature regen heals by the real time since it last ran. It only runs while the game's own AI
    /// drives a villager, so after an hour under our brain the first tick healed them to full at once (knocked out too).
    /// For villagers the gap counts as at most one regen tick, and as nothing while knocked out.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(BaseAI), "GetWorldTimeDelta")]
    internal static class BaseAI_RegenGap_Patch
    {
        private static void Postfix(BaseAI __instance, ref float __result)
        {
            if (__result <= 0f || !__instance.TryGetComponent(out Villager v)) return;
            __result = v.IsDown ? 0f : UnityEngine.Mathf.Min(__result, 2.5f);
        }
    }
}
