using System;
using System.Collections.Generic;
using System.Reflection;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Villagers
{
    /// <summary>
    /// Builds the villager prefab from the game's own Player prefab: same body, hair and gear,
    /// but driven by a Humanoid + MonsterAI instead of a player controller.
    /// </summary>
    internal static class VillagerPrefab
    {
        public const string PrefabName = "VLG_Villager";

        public static void Register()
        {
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(PrefabName, "Player");
            if (go == null) throw new Exception("Player prefab not found");

            Player player = go.GetComponent<Player>();
            Humanoid hum = go.AddComponent<Humanoid>();
            CopyDeclaredFields(typeof(Character), player, hum);
            CopyDeclaredFields(typeof(Humanoid), player, hum);

            // Remove everything that only makes sense for a human-controlled player.
            DestroyIfPresent<PlayerController>(go);
            DestroyIfPresent<Talker>(go);
            Object.DestroyImmediate(player);
            DestroyIfPresent<Skills>(go);

            hum.m_name = "Villager";
            hum.m_group = "";
            hum.m_faction = Character.Faction.Players;
            hum.m_boss = false;
            hum.m_health = VillagerConfig.BaseHealth.Value;
            hum.m_defaultItems = new GameObject[0];
            hum.m_randomWeapon = new GameObject[0];
            hum.m_randomArmor = new GameObject[0];
            hum.m_randomShield = new GameObject[0];
            hum.m_randomSets = new Humanoid.ItemSet[0];
            hum.m_randomItems = new Humanoid.RandomItem[0];

            // Players aren't saved in the world; villagers must be.
            ZNetView nview = go.GetComponent<ZNetView>();
            nview.m_persistent = true;
            nview.m_distant = false;
            nview.m_type = ZDO.ObjectType.Default;

            // The player layer isn't hit by interaction rays or most attacks. Use the creature layer.
            int playerLayer = LayerMask.NameToLayer("player");
            int characterLayer = LayerMask.NameToLayer("character");
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                if (t.gameObject.layer == playerLayer) t.gameObject.layer = characterLayer;

            SetupAI(go.AddComponent<MonsterAI>());
            SetupPack(go, nview);
            go.AddComponent<Villager>();

            var config = new CreatureConfig { Name = "Villager", Faction = Character.Faction.Players };
            // always there, also when wanderers are off: SpawnTick switches it and keeps its numbers up to date
            config.AddSpawnConfig(new SpawnConfig
            {
                Name = "VLG_WandererSpawn",
                WorldSpawnEnabled = VillagerConfig.SpawnEnabled.Value,
                Biome = HiringConfig.SpawnMask(), // from the hiring file (every biome up to the Deep North by default)
                SpawnChance = VillagerConfig.SpawnChance.Value,
                SpawnInterval = VillagerConfig.SpawnInterval.Value,
                SpawnDistance = 50f,
                MaxSpawned = 1,
                SpawnAtDay = true,
                SpawnAtNight = false,
                MinAltitude = 1f,
                HuntPlayer = false
            });
            var creature = new CustomCreature(go, false, config);
            CreatureManager.Instance.AddCreature(creature);
            s_spawns = creature.Spawns; // the very entries the game's spawners read
        }

        private static List<SpawnSystem.SpawnData> s_spawns;
        private static float s_spawnAt;

        /// <summary>
        /// Every 5 s: the wanderers' spawn entry follows the settings and the hiring file. The game that runs a zone does the
        /// spawning, usually a player's PC, and the server's settings and file reach it only after it has joined: read once at
        /// start-up, each PC went by its own.
        /// </summary>
        internal static void SpawnTick()
        {
            if (s_spawns == null || Time.realtimeSinceStartup < s_spawnAt) return;
            s_spawnAt = Time.realtimeSinceStartup + 5f;
            Heightmap.Biome biomes = HiringConfig.SpawnMask();
            foreach (SpawnSystem.SpawnData s in s_spawns)
            {
                s.m_enabled = VillagerConfig.SpawnEnabled.Value && biomes != Heightmap.Biome.None;
                s.m_biome = biomes;
                s.m_spawnChance = VillagerConfig.SpawnChance.Value;
                s.m_spawnInterval = VillagerConfig.SpawnInterval.Value;
            }
        }

        private static void SetupAI(MonsterAI ai)
        {
            ai.m_viewRange = 30f;
            ai.m_viewAngle = 120f;
            ai.m_hearRange = 25f;
            ai.m_pathAgentType = Pathfinding.AgentType.Humanoid;
            ai.m_moveMinAngle = 10f;
            ai.m_smoothMovement = true;
            ai.m_randomMoveInterval = 12f;
            ai.m_randomMoveRange = 15f;
            ai.m_avoidFire = false;
            ai.m_afraidOfFire = false;
            ai.m_avoidWater = true;
            ai.m_aggravatable = false;
            ai.m_alertedEffects = new EffectList();
            ai.m_idleSound = new EffectList();
            ai.m_alertRange = 20f;
            ai.m_fleeIfHurtWhenTargetCantBeReached = true;
            ai.m_fleeIfNotAlerted = false;
            ai.m_fleeIfLowHealth = 0f;
            ai.m_circulateWhileCharging = false;
            ai.m_enableHuntPlayer = false;
            ai.m_attackPlayerObjects = false;
            ai.m_maxChaseDistance = 40f;
            ai.m_minAttackInterval = 0.5f;
            ai.m_sleeping = false;
            ai.m_wakeupEffects = new EffectList();
            ai.m_consumeItems = new List<ItemDrop>();
        }

        /// <summary>
        /// The pack is a Container on a child object that uses the villager's own ZNetView.
        /// It saves the items in the world and opens in the normal chest window.
        /// </summary>
        private static void SetupPack(GameObject go, ZNetView nview)
        {
            var packGO = new GameObject("VillagerPack");
            packGO.transform.SetParent(go.transform, false);
            Container pack = packGO.AddComponent<Container>();
            pack.m_name = "Pack";
            pack.m_width = 8;
            pack.m_height = 4;
            pack.m_privacy = Container.PrivacySetting.Public;
            pack.m_checkGuardStone = false;
            pack.m_autoDestroyEmpty = false;
            pack.m_defaultItems = new DropTable();
            pack.m_openEffects = new EffectList();
            pack.m_closeEffects = new EffectList();
            pack.m_rootObjectOverride = nview;

            GameObject chest = PrefabManager.Cache.GetPrefab<GameObject>("piece_chest_wood");
            Container chestContainer = chest ? chest.GetComponent<Container>() : null;
            if (chestContainer) pack.m_bkg = chestContainer.m_bkg;
        }

        private static void CopyDeclaredFields(Type type, object from, object to)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (FieldInfo f in type.GetFields(flags))
            {
                try { f.SetValue(to, f.GetValue(from)); }
                catch (Exception e) { Plugin.Log.LogDebug($"Skipped field {type.Name}.{f.Name}: {e.Message}"); }
            }
        }

        private static void DestroyIfPresent<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            if (c) Object.DestroyImmediate(c);
        }
    }
}
