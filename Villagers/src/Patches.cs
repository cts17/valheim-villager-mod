using HarmonyLib;

namespace Villagers
{
    [HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
    internal static class MonsterAI_UpdateAI_Patch
    {
        private static bool Prefix(MonsterAI __instance, float dt)
        {
            if (!__instance.TryGetComponent(out Villager v)) return true;
            // an error in our brain mustn't reach the game's loop (see UpdateGuard): the game's AI runs this tick.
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
            else if (__instance is Player p && PlayerDown.IsDown(p)) __result = PlayerDown.HoverText(p);
        }
    }

    [HarmonyPatch(typeof(Character), nameof(Character.GetHoverName))]
    internal static class Character_GetHoverName_Patch
    {
        private static void Postfix(Character __instance, ref string __result)
        {
            if (__instance.TryGetComponent(out Villager v) && v.IsValid) __result = v.FullName; // with their byname
        }
    }

    [HarmonyPatch(typeof(Game), nameof(Game.Start))]
    internal static class Game_Start_Patch
    {
        private static void Postfix()
        {
            Net.RegisterRpcs();
            Respawner.RegisterRpc();
            ZRoutedRpc.instance.Register<long, UnityEngine.Vector3, UnityEngine.Vector3, bool>(Villager.RecallRpc, Villager.RPC_Recall);
            PlayerDown.RegisterRpcs(); // players go down, and are helped up
            Party.Register(); // your marked companions form your party
            SendHome.Register(); // companions sent home from the wheel
            FarOrders.Register(); // the shifts of a villager who isn't near you
            Travel.Register(); // followers come through portals and dungeon doors
            FollowerCatchUp.Register(); // a follower left behind comes to you
            TraderConfig.Register(); // the server's trader file
            Looks.Register(); // the server's looks file
            KnownRecipes.Register(); // recipe lists by message, not on the player object
            HiringConfig.Register(); // the server's hiring file
            Errands.Register();      // kill counts for errands
            ZRoutedRpc.instance.Register<long, long, long, long>(CombatDriver.TauntRpc, CombatDriver.RPC_Taunt);
            ZRoutedRpc.instance.Register<long, long, long, long>(Specialisations.SpotRpc, Specialisations.RPC_Spot);
            Ownership.RegisterRpcs();
            Roster.Register(); // the villager list
            YourTiers.Register(); // your highest settlement tier, for the jobs villagers will take
            Omens.Register();
            Expedition.Register();
            ShipCourse.Register(); // a companion takes the helm
#if VILLAGERS_TEST
            HelmTest.Register(); // orders to a ship under test
#endif
            Kept.Register(); // the beds and chests of those who are away
            GuardCall.Register(); // workers in danger call the guards
            LevelAsk.Register(); // vlg_level, checked by the server
            Reputation.Register(); // vlg_reputation, the same
            Year.Register(); // vlg_year, the same
            Families.Register(); // the family book, and what players ask of it
            Pickup.Register(); // gear set aside for a villager who's gone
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

    /// <summary>The owner of a chest handed it to someone opening it.</summary>
    [HarmonyPatch(typeof(Container), nameof(Container.RPC_RequestOpen))]
    internal static class Container_RPC_RequestOpen_Patch
    {
        private static void Postfix(Container __instance, long uid)
        {
            ChestUtil.OnOpenRequested(__instance, uid);
        }
    }

    /// <summary>Write what's worth keeping before the world is saved on the way out.</summary>
    [HarmonyPatch(typeof(ZNet), nameof(ZNet.Shutdown))]
    internal static class ZNet_Shutdown_Patch
    {
        private static void Prefix()
        {
            try { RouteMemory.SaveAll(); }
            catch (System.Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't save remembered routes: {e.Message}"); }
        }
    }

    /// <summary>Leaving a world. Shared lists and caches start empty in the next one.</summary>
    [HarmonyPatch(typeof(ZNet), "OnDestroy")]
    internal static class ZNet_OnDestroy_Patch
    {
        private static void Postfix() => WorldReset.Run();
    }
}

namespace Villagers
{
    /// <summary>
    /// The game's creature regen heals by the real time since it last ran. It only runs while the game's own AI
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
