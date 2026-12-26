using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What a work camp finds besides ore. Trees for woodcutters (used up, like ore), plants that grow back for
    /// gatherers (each refills on its own respawn time), and animals for hunters (a share a day of each kind, up to the
    /// most seen at once). Each is one Expedition.Vein with its Kind; what a source already gave keeps from scan to scan.
    /// </summary>
    internal static class CampSources
    {
        private const int Most = 40;

        private static string Key(int prefab, Vector3 p) => $"{prefab}:{Mathf.RoundToInt(p.x)}:{Mathf.RoundToInt(p.z)}";

        /// <summary>Wood, gathering and game around the camp, the nearest 40 of each.</summary>
        public static List<Expedition.Vein> Scan(Vector3 c, float r, Dictionary<string, Expedition.Vein> old)
        {
            var all = new List<Expedition.Vein>();
            if (VillagerConfig.CampWood.Value) all.AddRange(Wood(c, r, old));
            if (VillagerConfig.CampGathering.Value) all.AddRange(Gathering(c, r, old));
            if (VillagerConfig.CampGame.Value) all.AddRange(Game(c, r, old));
            return all;
        }

        /// <summary>Every drop of a table, times as often as it drops (ore's counting, for any item).</summary>
        private static void AddAll(DropTable t, float times, Dictionary<string, float> into)
        {
            if (t == null || t.m_drops == null || t.m_drops.Count == 0 || times <= 0f) return;
            float rolls = (t.m_oneOfEach ? 1f : (t.m_dropMin + t.m_dropMax) / 2f) * Mathf.Clamp01(t.m_dropChance);
            float total = t.m_drops.Sum(d => Mathf.Max(0f, d.m_weight));
            foreach (DropTable.DropData d in t.m_drops)
            {
                if (d.m_item == null) continue;
                float share = t.m_oneOfEach ? 1f : total > 0f ? Mathf.Max(0f, d.m_weight) / total : 0f;
                float stack = (Mathf.Max(1, d.m_stackMin) + Mathf.Max(1, d.m_stackMax)) / 2f;
                into.TryGetValue(d.m_item.name, out float had);
                into[d.m_item.name] = had + times * rolls * share * stack;
            }
        }

        private static void Keep(Expedition.Vein v, Dictionary<string, Expedition.Vein> old)
        {
            if (!old.TryGetValue(Key(v.Prefab, v.Pos), out Expedition.Vein was) || was.Kind != v.Kind) return;
            if (v.Renews)
            {
                v.ReadyAt = was.ReadyAt;
                v.Ore = new Dictionary<string, float>(was.Ore);
                v.Count = Mathf.Max(v.Count, was.Count);
            }
            else foreach (string k in v.Ore.Keys.ToList())
                    if (was.Ore.TryGetValue(k, out float left)) v.Ore[k] = Mathf.Min(v.Ore[k], left);
        }

        // ---------- trees ----------

        private static List<Expedition.Vein> Wood(Vector3 c, float r, Dictionary<string, Expedition.Vein> old)
        {
            var list = new List<Expedition.Vein>();
            foreach (TreeBase t in Object.FindObjectsByType<TreeBase>(FindObjectsSortMode.None))
            {
                if (!t || Vector3.Distance(t.transform.position, c) > r) continue;
                ZNetView nv = t.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid()) continue;
                var d = new Dictionary<string, float>();
                AddAll(t.m_dropWhenDestroyed, 1f, d);
                // the log it falls into, and the pieces that log breaks into
                GameObject log = t.m_logPrefab;
                for (int depth = 0; log != null && depth < 3; depth++)
                {
                    TreeLog tl = log.GetComponent<TreeLog>();
                    if (tl == null) break;
                    float pieces = depth == 0 ? 1f : 2f;
                    AddAll(tl.m_dropWhenDestroyed, pieces, d);
                    log = tl.m_subLogPrefab;
                }
                if (d.Count == 0 || d.Values.Sum() < 1f) continue;
                var v = new Expedition.Vein { Kind = Expedition.KindWood, Prefab = nv.GetZDO().GetPrefab(), Pos = t.transform.position, Tier = t.m_minToolTier, Ore = d };
                Keep(v, old);
                list.Add(v);
            }
            return list.OrderBy(v => Vector3.Distance(v.Pos, c)).Take(Most).ToList();
        }

        // ---------- what grows back ----------

        private static List<Expedition.Vein> Gathering(Vector3 c, float r, Dictionary<string, Expedition.Vein> old)
        {
            var list = new List<Expedition.Vein>();
            var parts = VillagerConfig.GatherExcludeParts;
            foreach (Pickable p in Object.FindObjectsByType<Pickable>(FindObjectsSortMode.None))
            {
                if (!p || p.m_itemPrefab == null || p.m_respawnTimeMinutes <= 0f || p.m_amount <= 0) continue;
                if (Vector3.Distance(p.transform.position, c) > r || p.GetComponent<Piece>() != null) continue; // not a player's crops
                ZNetView nv = p.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid()) continue;
                string n = Utils.GetPrefabName(p.gameObject).ToLowerInvariant();
                bool skip = false;
                for (int i = 0; i < parts.Count; i++) if (n.Contains(parts[i])) { skip = true; break; }
                if (skip) continue;
                var full = new Dictionary<string, float> { [p.m_itemPrefab.name] = p.m_amount };
                AddAll(p.m_extraDrops, 1f, full);
                var v = new Expedition.Vein
                {
                    Kind = Expedition.KindGather, Prefab = nv.GetZDO().GetPrefab(), Pos = p.transform.position, Tier = 0,
                    Ore = new Dictionary<string, float>(full), Full = full, Renew = p.m_respawnTimeMinutes * 60f,
                };
                Keep(v, old);
                list.Add(v);
            }
            return list.OrderBy(v => Vector3.Distance(v.Pos, c)).Take(Most).ToList();
        }

        // ---------- game ----------

        /// <summary>A biome's place in the game's order (Meadows 0 to the Deep North 7), for the gear and guards it asks for.</summary>
        internal static int BiomeTier(Vector3 pos)
        {
            if (WorldGenerator.instance == null) return 0;
            switch (WorldGenerator.instance.GetBiome(pos))
            {
                case Heightmap.Biome.BlackForest: return 1;
                case Heightmap.Biome.Swamp: case Heightmap.Biome.Ocean: return 2;
                case Heightmap.Biome.Mountain: return 3;
                case Heightmap.Biome.Plains: return 4;
                case Heightmap.Biome.Mistlands: return 5;
                case Heightmap.Biome.AshLands: return 6;
                case Heightmap.Biome.DeepNorth: return 7;
                default: return 0;
            }
        }

        private static readonly string[] Biomes = { "Meadows", "Black Forest", "Swamp", "Mountains", "Plains", "Mistlands", "Ashlands", "Deep North" };

        /// <summary>For the camp's window: "Black Forest" (the Ocean counts with the Swamp's tier but keeps its name).</summary>
        internal static string BiomeName(Vector3 pos)
        {
            if (WorldGenerator.instance != null && WorldGenerator.instance.GetBiome(pos) == Heightmap.Biome.Ocean) return "Ocean";
            return Biomes[Mathf.Clamp(BiomeTier(pos), 0, 7)];
        }

        private static List<Expedition.Vein> Game(Vector3 c, float r, Dictionary<string, Expedition.Vein> old)
        {
            var seen = new Dictionary<int, int>();
            var sample = new Dictionary<int, Character>();
            foreach (Character ch in Character.GetAllCharacters())
            {
                if (ch == null || ch.IsDead() || ch.IsPlayer() || ch.IsBoss() || ch.IsTamed() || ch.GetComponent<Villager>() != null) continue;
                if (Vector3.Distance(ch.transform.position, c) > r) continue;
                CharacterDrop drop = ch.GetComponent<CharacterDrop>();
                ZNetView nv = ch.GetComponent<ZNetView>();
                if (drop == null || drop.m_drops == null || drop.m_drops.Count == 0 || nv == null || !nv.IsValid()) continue;
                int prefab = nv.GetZDO().GetPrefab();
                seen.TryGetValue(prefab, out int n);
                seen[prefab] = n + 1;
                sample[prefab] = ch;
            }
            var list = new List<Expedition.Vein>();
            int share = Mathf.Max(1, VillagerConfig.CampGameShare.Value);
            float day = EnvMan.instance != null && EnvMan.instance.m_dayLengthSec > 0 ? EnvMan.instance.m_dayLengthSec : 1800f;
            // animals counted before (not here now) stay on the list
            foreach (Expedition.Vein was in old.Values.Where(x => x.Kind == Expedition.KindGame))
                if (!seen.ContainsKey(was.Prefab)) { list.Add(was); }
            foreach (KeyValuePair<int, Character> kv in sample)
            {
                CharacterDrop drop = kv.Value.GetComponent<CharacterDrop>();
                var each = new Dictionary<string, float>();
                foreach (CharacterDrop.Drop d in drop.m_drops)
                {
                    if (d.m_prefab == null || d.m_chance <= 0f || CampRules.NeverHunted(d.m_prefab.name)) continue;
                    each.TryGetValue(d.m_prefab.name, out float had);
                    each[d.m_prefab.name] = had + Mathf.Clamp01(d.m_chance) * (Mathf.Max(0, d.m_amountMin) + Mathf.Max(0, d.m_amountMax)) / 2f;
                }
                if (each.Count == 0) continue;
                var v = new Expedition.Vein
                {
                    Kind = Expedition.KindGame, Prefab = kv.Key, Pos = c, Tier = BiomeTier(kv.Value.transform.position),
                    Renew = day, Count = seen[kv.Key],
                };
                Keep(v, old);
                int count = Mathf.Max(v.Count, seen[kv.Key]);
                v.Count = count;
                float animals = Mathf.Min(count, share);
                v.Full = each.ToDictionary(x => x.Key, x => x.Value * animals);
                if (!old.ContainsKey(Key(v.Prefab, v.Pos))) v.Ore = new Dictionary<string, float>(v.Full);
                list.Add(v);
            }
            return list.Take(Most).ToList();
        }
    }
}
