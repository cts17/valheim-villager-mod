using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The trophy wall: trophies on item stands inside a settlement's Barracks make its guards hit harder (TrophyRules).
    ///
    /// Each guard keeps what hangs there on its own saved data, looked at every 10 s at home by the game that runs it. So
    /// the bonus goes along to a work camp, where the Barracks aren't loaded, and any game that works out the hit has it.
    /// </summary>
    internal static class Trophies
    {
        internal static readonly int K_Wall = "vlg_trophies".GetStableHashCode();

        internal static bool On => VillagerConfig.TrophyDamage.Value > 0f || VillagerConfig.BossTrophyDamage.Value > 0f;

        private static readonly Dictionary<string, string[]> s_read = new Dictionary<string, string[]>();     // by the saved text
        private static readonly Dictionary<string, HashSet<string>> s_drops = new Dictionary<string, HashSet<string>>(); // by creature

        internal static void ResetWorld()
        {
            s_read.Clear();
            s_drops.Clear();
        }

        // ---------- the wall ----------

        private static bool IsTrophy(GameObject go)
        {
            ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
            return d != null && d.m_itemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Trophy;
        }

        /// <summary>The trophies on item stands in this building, as many times as they hang there.</summary>
        private static IEnumerable<string> Hanging(RoleSign sign)
        {
            if (ObjectDB.instance == null) yield break;
            foreach (Piece p in sign.PiecesInside())
            {
                ItemStand stand = p ? p.GetComponent<ItemStand>() : null;
                if (stand == null || stand.m_nview == null || !stand.m_nview.IsValid()) continue;
                int item = stand.GetAttachedItem(); // an item stand keeps its item as its name's number
                GameObject go = item != 0 ? ObjectDB.instance.GetItemPrefab(item) : null;
                if (IsTrophy(go)) yield return go.name;
            }
        }

        /// <summary>Each kind of trophy in this building once, the bosses' first.</summary>
        public static List<string> In(RoleSign sign) =>
            TrophyRules.Read(TrophyRules.Save(Hanging(sign))).OrderBy(t => IsBoss(t) ? 0 : 1).ToList();

        public static bool IsBoss(string trophy) => TrophyRules.IsBoss(trophy, BiomeInfo.BossTrophies);

        /// <summary>The trophy's own name, as the game has it.</summary>
        public static string NameOf(string trophy)
        {
            GameObject go = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(trophy) : null;
            ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
            return d != null ? Loc.Of(d.m_itemData.m_shared.m_name) : trophy;
        }

        // ---------- what a guard knows of it ----------

        private static string[] Of(Villager v)
        {
            string saved = v.Zdo.GetString(K_Wall, "");
            if (saved.Length == 0) return System.Array.Empty<string>();
            if (s_read.TryGetValue(saved, out string[] wall)) return wall;
            if (s_read.Count > 100) s_read.Clear();
            return s_read[saved] = TrophyRules.Read(saved);
        }

        private static bool Counts(Villager v) =>
            On && v != null && v.IsValid && v.CurrentMode == Villager.Mode.Work && v.Holds(Villager.JobType.Guard);

        /// <summary>Every 10 s, on the game that runs the villager: a guard at home looks at the walls of its Barracks.</summary>
        public static void Tick(Villager v)
        {
            if (!Counts(v) || !v.IsRunHere || !v.HasHome || Expedition.IsAway(v)) return;
            Settlement home = Settlement.For(v.Center, v.Radius);
            if (home == null) return;
            var all = new List<string>();
            if (Tree.Has(v, "trophies"))
                foreach (RoleSign s in home.Signs)
                    if (s && s.IsValid && s.CurrentRole == RoleSign.Role.Barracks) all.AddRange(Hanging(s));
            string now = TrophyRules.Save(all);
            if (now == v.Zdo.GetString(K_Wall, "")) return;
            if (!Net.AreaLoaded(v.Center, v.Radius)) return; // the Barracks may only be loading in: next time
            v.Zdo.Set(K_Wall, now);
        }

        // ---------- the hit ----------

        private static HashSet<string> DropsOf(Character c)
        {
            string kind = Utils.GetPrefabName(c.gameObject);
            if (s_drops.TryGetValue(kind, out HashSet<string> drops)) return drops;
            drops = new HashSet<string>();
            CharacterDrop cd = c.GetComponent<CharacterDrop>();
            if (cd != null)
                foreach (CharacterDrop.Drop d in cd.m_drops)
                    if (d != null && IsTrophy(d.m_prefab)) drops.Add(d.m_prefab.name);
            return s_drops[kind] = drops;
        }

        /// <summary>A villager's hit on a creature, on the game where it's made (FocusFire's patch on Character.Damage).</summary>
        internal static void OnVillagerStrike(Character target, HitData hit, Character by)
        {
            if (target == null || hit == null || by == null || target.IsPlayer() || hit.GetTotalDamage() <= 0f) return;
            Villager v = by.GetComponent<Villager>();
            if (!Counts(v) || target.GetComponent<Villager>() != null) return;
            string[] wall = Of(v);
            if (wall.Length == 0) return;
            float f = TrophyRules.Factor(wall, DropsOf(target), BiomeInfo.BossTrophies, VillagerConfig.TrophyDamage.Value, VillagerConfig.BossTrophyDamage.Value);
            if (f > 1f) hit.ApplyModifier(f);
        }

        // ---------- by the fire ----------

        /// <summary>A guard's tale about one of the trophies on the wall, or null.</summary>
        public static string Tale(Villager v)
        {
            if (!Counts(v)) return null;
            string[] wall = Of(v);
            if (wall.Length == 0) return null;
            string n = NameOf(wall[Random.Range(0, wall.Length)]);
            switch (Random.Range(0, 4))
            {
                case 0: return $"{n}, on our wall. It looked a good deal bigger with the rest of it attached.";
                case 1: return $"{n}. I say goodnight to it every evening. It has never once answered.";
                case 2: return $"You know the {n} in the Barracks? I dusted it today. I still don't trust it.";
                default: return $"{n}, right above my bed. Keeps you humble. Keeps you awake, too.";
            }
        }
    }
}
