using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace Villagers
{
    /// <summary>
    /// 0.64.0: the villagers' own walking map inside the game's pathfinding.
    ///
    /// The game keeps one navmesh per kind of walker (agent type), built tile by tile in the background by Unity's
    /// NavMeshBuilder, only for tiles a path search asks for, and rebuilt now and then while they're in use. Its humanoid
    /// map treats closed doors as walls and only steps up 0.3 m, so many stairs and every closed door break a route.
    ///
    /// So we add one more agent type, the humanoid's size, that leaves doors out of the map (the mover opens them on the
    /// way and closes them behind) and steps up NavMeshStep (0.6 m). We don't build tiles ourselves: the game's own
    /// BuildTile does it, and while it builds one of ours we take the doors out of the list it hands to Unity.
    /// Villagers ask for paths with this type; if it's off or couldn't be set up, they use the game's humanoid map.
    /// The idea comes from Offline Companions Reborn (MIT); this is our own code.
    /// </summary>
    internal static class VillagerNavMesh
    {
        /// <summary>An agent type number the game doesn't use (it uses 0 to about 12; Offline Companions uses 40).</summary>
        internal const Pathfinding.AgentType Agent = (Pathfinding.AgentType)57;

        internal static bool Ready;
        internal static int AgentId; // 0.67.0: Unity's number for our walking map (for stair and ladder links)
        public static int TilesBuilt, DoorsLeftOut;

        /// <summary>The agent type to ask the game for paths with, for a villager whose own type is 'own'.</summary>
        internal static Pathfinding.AgentType For(Pathfinding.AgentType own) =>
            Ready && VillagerConfig.VillagerNavMesh.Value && (own == Pathfinding.AgentType.Humanoid || own == Agent) ? Agent
            : own == Agent ? Pathfinding.AgentType.Humanoid : own; // 0.66.0: the game's AI may hold ours

        [HarmonyPatch(typeof(Pathfinding), nameof(Pathfinding.SetupAgents))]
        private static class SetupPatch
        {
            private static void Postfix(Pathfinding __instance)
            {
                Ready = false;
                if (VillagerConfig.VillagerNavMesh == null || !VillagerConfig.VillagerNavMesh.Value) return;
                try
                {
                    Pathfinding.AgentSettings human = __instance.GetSettings(Pathfinding.AgentType.Humanoid);
                    if (human == null) return;
                    Pathfinding.AgentSettings mine = __instance.AddAgent(Agent, human); // copies height, radius, climb and slope
                    mine.m_build.agentClimb = Mathf.Clamp(VillagerConfig.NavMeshStep.Value, 0.3f, 1f);
                    mine.m_build.agentHeight = Mathf.Clamp(VillagerConfig.NavMeshHeight.Value, 1.4f, 2f); // 0.66.0
                    mine.m_canWalk = human.m_canWalk;
                    mine.m_canSwim = human.m_canSwim;
                    mine.m_swimDepth = human.m_swimDepth;
                    mine.m_avoidWater = human.m_avoidWater;
                    AgentId = mine.m_build.agentTypeID;
                    Ready = true;
                    Plugin.Log.LogInfo($"Villagers: villager walking map ready (doors left out, steps up to {mine.m_build.agentClimb:0.0} m, {mine.m_build.agentHeight:0.0} m headroom)");
                }
                catch (System.Exception e)
                {
                    Plugin.Log.LogWarning("Villagers: couldn't set up the villager walking map, villagers use the game's: " + e.Message);
                }
            }
        }

        // While the game builds one of our tiles, the door colliders are taken out of what it sends to Unity.
        private static bool s_building;

        [HarmonyPatch(typeof(Pathfinding), "BuildTile")]
        private static class BuildTilePatch
        {
            private static void Prefix(Pathfinding.NavMeshTile tile)
            {
                s_building = Ready && tile != null && tile.m_tile.z == (int)Agent;
                if (s_building) TilesBuilt++;
            }

            private static System.Exception Finalizer(System.Exception __exception)
            {
                s_building = false;
                return __exception;
            }
        }

        [HarmonyPatch(typeof(NavMeshBuilder), nameof(NavMeshBuilder.UpdateNavMeshDataAsync),
            new[] { typeof(NavMeshData), typeof(NavMeshBuildSettings), typeof(List<NavMeshBuildSource>), typeof(Bounds) })]
        private static class UnityBuildPatch
        {
            private static void Prefix(List<NavMeshBuildSource> sources)
            {
                if (!s_building || sources == null) return;
                s_building = false;
                try { DoorsLeftOut += sources.RemoveAll(IsDoor); }
                catch (System.Exception e) { VLog.Once("navmesh-doors", "Couldn't leave doors out of the villager walking map: " + e.Message); }
            }

            private static bool IsDoor(NavMeshBuildSource s)
            {
                Component c = s.component;
                return c != null && c.GetComponentInParent<Door>() != null;
            }
        }
    }
}
