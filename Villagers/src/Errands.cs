using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A wanderer's errand. Each wanderer has one, picked from their biome's list in the hiring file when they
    /// spawn. Doing it takes quest_discount percent (half by default) off their coin cost.
    ///   fetch Trophy:amount  handed over from their panel with it in your pack; anyone's deliveries count.
    ///                      Handed-over trophies are used up. Only trophies: a fetch line for anything else
    ///                      is ignored (errands are kills and trophies only), and a biome left with no usable line uses
    ///                      the built-in list.
    ///   slay Creature:count  taken on in their panel, then kill that many; only your own kills after you took it on count.
    /// Kills are counted on your character (saved with it): whoever runs the creature tells the killer's game.
    /// </summary>
    internal static class Errands
    {
        internal static readonly int K_Quest = "vlg_quest".GetStableHashCode();        // "fetch|Resin|20" or "slay|Greydwarf|10"
        internal static readonly int K_Have = "vlg_qhave".GetStableHashCode();         // fetch: how many were handed over
        internal const string K_StartPrefix = "vlg_qs_";    // slay: + player id: that player's kill count when they took it on, plus 1
        private const string KillRpc = "VLG_Kill";
        private const string CountPrefix = "vlg_kills_";    // on the player's own custom data, + creature prefab name

        public struct Errand
        {
            public bool Slay;
            public string Target;
            public int Amount;
            public bool Valid => !string.IsNullOrEmpty(Target) && Amount > 0;
        }

        // ---------- which errand ----------

        /// <summary>Parses "fetch Resin:20" or "slay Greydwarf:10".</summary>
        public static Errand ParseLine(string line)
        {
            var e = new Errand();
            string s = (line ?? "").Trim();
            int sp = s.IndexOf(' ');
            if (sp <= 0) return e;
            string kind = s.Substring(0, sp).Trim().ToLowerInvariant();
            string rest = s.Substring(sp + 1).Trim();
            int colon = rest.LastIndexOf(':');
            int amount = 1;
            if (colon > 0) { int.TryParse(rest.Substring(colon + 1).Trim(), out amount); rest = rest.Substring(0, colon).Trim(); }
            e.Slay = kind == "slay" || kind == "kill";
            if (!e.Slay && kind != "fetch" && kind != "bring") return e;
            e.Target = rest;
            e.Amount = Mathf.Max(1, amount);
            return e;
        }

        /// <summary>Errands are kills and trophies only: a slay line, or a fetch line for a trophy.</summary>
        public static bool Usable(Errand e) => e.Valid && (e.Slay ? Creatures(e.Target).Count > 0 : IsTrophy(e.Target));

        /// <summary>The usable errands of a biome tier: the hiring file's, or the built-in ones if it has none left.</summary>
        public static List<Errand> Lines(int tier)
        {
            BiomeHire b = HiringConfig.Current.Tier(tier);
            List<Errand> list = (b != null ? b.Quests : new List<string>()).Select(ParseLine).Where(Usable).ToList();
            if (list.Count == 0) list = HiringConfig.BuiltInQuests(tier).Select(ParseLine).Where(Usable).ToList();
            return list;
        }

        /// <summary>Picks one of the biome's errands for a new wanderer (on the game that runs them).</summary>
        public static void Pick(Villager v)
        {
            List<Errand> list = Lines(v.BiomeTier);
            if (list.Count == 0) return;
            Errand e = list[UnityEngine.Random.Range(0, list.Count)];
            v.Zdo.Set(K_Quest, $"{(e.Slay ? "slay" : "fetch")}|{e.Target}|{e.Amount}");
        }

        /// <summary>
        /// This wanderer's errand. A wanderer without one, or whose errand can no longer be used (the hiring file changed),
        /// gets one from their biome's list by their id, so it doesn't change from one look to the next.
        /// </summary>
        public static Errand Of(Villager v)
        {
            if (v == null || !v.IsValid) return new Errand();
            string s = v.Zdo.GetString(K_Quest, "");
            if (s.Length > 0)
            {
                string[] p = s.Split('|');
                if (p.Length == 3 && int.TryParse(p[2], out int n))
                {
                    var e = new Errand { Slay = p[0] == "slay", Target = p[1], Amount = n };
                    if (Usable(e)) return e;
                }
            }
            List<Errand> list = Lines(v.BiomeTier);
            if (list.Count == 0) return new Errand();
            return list[(int)((uint)v.Zdo.m_uid.ID % (uint)list.Count)];
        }

        // ---------- creatures and trophies (shared with the quest board) ----------

        private static readonly Dictionary<string, List<GameObject>> s_creatures = new Dictionary<string, List<GameObject>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> s_trophy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        internal static void ResetWorld() { s_creatures.Clear(); s_trophy.Clear(); s_dropper.Clear(); }

        /// <summary>The game's creatures whose name starts with prefix (the way kills are counted).</summary>
        public static List<GameObject> Creatures(string prefix)
        {
            prefix = QuestRules.Bare(prefix); // "Boar*": boars, of which only starred ones count
            if (string.IsNullOrEmpty(prefix)) return new List<GameObject>();
            if (s_creatures.TryGetValue(prefix, out List<GameObject> got)) return got;
            var list = new List<GameObject>();
            if (ZNetScene.instance == null) return list;
            foreach (GameObject go in ZNetScene.instance.m_prefabs)
                if (go != null && go.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && go.GetComponent<Character>() != null)
                    list.Add(go);
            s_creatures[prefix] = list;
            return list;
        }

        /// <summary>The trophy a creature drops (the creature named exactly first), or null.</summary>
        public static string TrophyOf(string prefix)
        {
            prefix = QuestRules.Bare(prefix);
            if (string.IsNullOrEmpty(prefix)) return null;
            if (s_trophy.TryGetValue(prefix, out string got)) return got;
            if (ZNetScene.instance == null || ObjectDB.instance == null) return null;
            string found = null;
            foreach (GameObject go in Creatures(prefix).OrderBy(g => g.name.Equals(prefix, StringComparison.OrdinalIgnoreCase) ? 0 : 1))
            {
                CharacterDrop cd = go.GetComponent<CharacterDrop>();
                if (cd == null) continue;
                foreach (CharacterDrop.Drop d in cd.m_drops)
                    if (d.m_prefab != null && IsTrophy(d.m_prefab.name)) { found = d.m_prefab.name; break; }
                if (found != null) break;
            }
            s_trophy[prefix] = found;
            return found;
        }

        private static readonly Dictionary<string, KeyValuePair<string, float>> s_dropper = new Dictionary<string, KeyValuePair<string, float>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The creature a trophy comes from (the shortest name of those that drop it) and how often it drops, or null.</summary>
        public static string DropperOf(string trophy, out float chance)
        {
            chance = 0f;
            if (string.IsNullOrEmpty(trophy) || ZNetScene.instance == null) return null;
            if (!s_dropper.TryGetValue(trophy, out KeyValuePair<string, float> got))
            {
                got = new KeyValuePair<string, float>(null, 0f);
                foreach (GameObject go in ZNetScene.instance.m_prefabs)
                {
                    if (go == null || got.Key != null && go.name.Length >= got.Key.Length || go.GetComponent<Character>() == null) continue;
                    CharacterDrop cd = go.GetComponent<CharacterDrop>();
                    if (cd == null) continue;
                    foreach (CharacterDrop.Drop d in cd.m_drops)
                        if (d.m_prefab != null && d.m_prefab.name.Equals(trophy, StringComparison.OrdinalIgnoreCase))
                        { got = new KeyValuePair<string, float>(go.name, d.m_chance); break; }
                }
                s_dropper[trophy] = got;
            }
            chance = got.Value;
            return got.Key;
        }

        /// <summary>
        /// A creature's health and strongest hit in this game, other mods' changes included; 0 when there's no such creature. A name
        /// that only starts others' (Charred) goes by the middle one of them by health.
        /// </summary>
        public static void Strength(string prefix, out float health, out float hit)
        {
            health = hit = 0f;
            string name = QuestRules.Bare(prefix);
            List<GameObject> all = Creatures(name);
            if (all.Count == 0) return;
            GameObject go = all.FirstOrDefault(g => g.name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (go == null) go = all.OrderBy(g => g.GetComponent<Character>().m_health).ElementAt(all.Count / 2);
            health = go.GetComponent<Character>().m_health;
            Humanoid h = go.GetComponent<Humanoid>();
            if (h == null) return;
            foreach (GameObject item in Attacks(h)) hit = Mathf.Max(hit, HitOf(item));
        }

        public static bool IsBoss(string prefab)
        {
            GameObject go = ZNetScene.instance ? ZNetScene.instance.GetPrefab(prefab) : null;
            Character c = go ? go.GetComponent<Character>() : null;
            return c && c.m_boss;
        }

        private static IEnumerable<GameObject> Attacks(Humanoid h)
        {
            var list = new List<GameObject>();
            if (h.m_defaultItems != null) list.AddRange(h.m_defaultItems);
            if (h.m_randomWeapon != null) list.AddRange(h.m_randomWeapon);
            if (h.m_randomSets != null)
                foreach (Humanoid.ItemSet s in h.m_randomSets) if (s?.m_items != null) list.AddRange(s.m_items);
            if (h.m_randomItems != null)
                foreach (Humanoid.RandomItem r in h.m_randomItems) if (r != null) list.Add(r.m_prefab);
            return list;
        }

        /// <summary>One attack's damage to a player, with the cloud or blast it makes. Heals and the like count as 0.</summary>
        private static float HitOf(GameObject item)
        {
            ItemDrop d = item != null ? item.GetComponent<ItemDrop>() : null;
            if (d == null) return 0f;
            ItemDrop.ItemData.SharedData s = d.m_itemData.m_shared;
            if (s.m_aiTargetType != ItemDrop.ItemData.AiTarget.Enemy || s.m_attack == null) return 0f;
            float sum = Hurts(s.m_damages) * Mathf.Max(0.1f, s.m_attack.m_damageMultiplier);
            GameObject shot = s.m_attack.m_attackProjectile;
            if (shot == null) return sum;
            Projectile pr = shot.GetComponent<Projectile>();
            return sum + BlastOf(shot) + (pr != null ? BlastOf(pr.m_spawnOnHit) : 0f);
        }

        private static float BlastOf(GameObject go)
        {
            Aoe a = go != null ? go.GetComponentInChildren<Aoe>(true) : null;
            return a != null && a.m_hitCharacters ? Hurts(a.m_damage) : 0f;
        }

        /// <summary>Chopping and mining only hurt trees and rocks; spirit only the undead.</summary>
        private static float Hurts(HitData.DamageTypes d) =>
            d.m_damage + d.m_blunt + d.m_slash + d.m_pierce + d.m_fire + d.m_frost + d.m_lightning + d.m_poison;

        public static ItemDrop.ItemData.SharedData ItemShared(string prefab)
        {
            GameObject go = ObjectDB.instance && !string.IsNullOrEmpty(prefab) ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            ItemDrop d = go ? go.GetComponent<ItemDrop>() : null;
            return d ? d.m_itemData.m_shared : null;
        }

        public static bool IsTrophy(string prefab)
        {
            ItemDrop.ItemData.SharedData s = ItemShared(prefab);
            return s != null && s.m_itemType == ItemDrop.ItemData.ItemType.Trophy;
        }

        // ---------- progress ----------

        public static int Delivered(Villager v) => v.Zdo.GetInt(K_Have, 0);

        /// <summary>Slay: this player's kills of the target since they took the errand on, or -1 if they haven't.</summary>
        public static int MyKills(Villager v, Player p, Errand e)
        {
            int start = v.Zdo.GetInt(K_StartPrefix + p.GetPlayerID(), 0) - 1;
            if (start < 0) return -1;
            return Mathf.Max(0, KillCount(p, e.Target) - start);
        }

        /// <summary>True when this player gets the errand's discount on this wanderer.</summary>
        public static bool Done(Villager v, Player p)
        {
            Errand e = Of(v);
            if (!e.Valid) return false;
            return e.Slay ? MyKills(v, p, e) >= e.Amount : Delivered(v) >= e.Amount;
        }

        public static int Cost(Villager v, Player p)
        {
            HiringConfig c = HiringConfig.Current;
            int full = c.Tier(v.BiomeTier).Cost;
            return Done(v, p) ? Mathf.RoundToInt(full * (100 - c.QuestDiscount) / 100f) : full;
        }

        public static string Describe(Errand e)
        {
            if (e.Slay) return $"kill {e.Amount} {CreatureName(e.Target, e.Amount)}";
            return $"bring {e.Amount} {ItemName(e.Target)}";
        }

        /// <summary>Their errand as a button in their panel: what it says, a note below it, and whether there's something to do.</summary>
        public static void ForPanel(Villager v, Player p, out string label, out string note, out bool can)
        {
            label = note = "";
            can = false;
            Errand e = Of(v);
            if (!e.Valid || p == null) return;
            int carried = Carried(p, e), given = Delivered(v);
            string off = $"{HiringConfig.Current.QuestDiscount}% off";
            label = "Quest: " + Describe(e);
            switch (Next(v, p, e, carried))
            {
                case ErrandRules.Step.Done: label = "Quest done"; note = $"{off} their price"; break;
                case ErrandRules.Step.TakeOn: label = "Accept quest: " + Describe(e); note = $"For {off} their price"; can = true; break;
                case ErrandRules.Step.Hunting: note = $"{MyKills(v, p, e)} of {e.Amount} so far, for {off}"; break;
                case ErrandRules.Step.HandOver: label = $"Quest: hand over {ErrandRules.Hand(e.Amount, given, carried)} {ItemName(e.Target)}"; note = $"For {off} their price"; can = true; break;
                default: note = $"{given} of {e.Amount} so far, for {off}. You have none on you"; break;
            }
        }

        // ---------- taking it on, handing over ----------

        private static ErrandRules.Step Next(Villager v, Player p, Errand e, int carried) =>
            ErrandRules.Next(e.Valid, e.Slay, e.Amount, e.Valid && e.Slay ? MyKills(v, p, e) : -1, Delivered(v), carried);

        /// <summary>One of what a fetch errand wants from this player's pack, or null.</summary>
        private static ItemDrop.ItemData Wanted(Player p, Errand e)
        {
            Inventory inv = p.GetInventory();
            if (inv == null || !e.Valid || e.Slay) return null;
            foreach (ItemDrop.ItemData it in inv.GetAllItems())
                if (!it.m_equipped && string.Equals(ItemUtil.PrefabName(it), e.Target, StringComparison.OrdinalIgnoreCase)) return it;
            return null;
        }

        private static int Carried(Player p, Errand e)
        {
            ItemDrop.ItemData one = Wanted(p, e);
            int n = 0;
            if (one != null) foreach (ItemDrop.ItemData it in ItemUtil.SameLoose(p.GetInventory(), one)) n += it.m_stack;
            return n;
        }

        /// <summary>
        /// Their errand in their panel: takes on a hunt (records the kill count now), hands over what they
        /// asked for if you have it, else says how it stands. Never hires.
        /// </summary>
        public static void TakeOn(Villager v, Player p)
        {
            Errand e = Of(v);
            if (!e.Valid) { p.Message(MessageHud.MessageType.Center, $"{v.VName} has no errand for you"); return; }
            if (HirePending.Has(v.Zdo.m_uid)) { p.Message(MessageHud.MessageType.Center, $"{v.VName} is just joining you"); return; }
            switch (Next(v, p, e, Carried(p, e)))
            {
                case ErrandRules.Step.Done:
                    p.Message(MessageHud.MessageType.Center, $"Errand done: {v.VName} will join you for {Cost(v, p)} coins");
                    return;
                case ErrandRules.Step.Hunting:
                    p.Message(MessageHud.MessageType.Center, $"You're on it: {Describe(e)} ({MyKills(v, p, e)}/{e.Amount})");
                    return;
                case ErrandRules.Step.HandOver:
                    TryGive(v, p, Wanted(p, e));
                    return;
                case ErrandRules.Step.Bring:
                    p.Message(MessageHud.MessageType.Center, $"{v.VName} wants you to {Describe(e)} ({Delivered(v)}/{e.Amount})");
                    return;
            }
            v.m_nview.InvokeRPC("VLG_QuestStart", p.GetPlayerID(), KillCount(p, e.Target));
            p.Message(MessageHud.MessageType.Center, $"{v.VName}: \"{Describe(e)}, and I'll come for {HiringConfig.Current.QuestDiscount}% less.\"");
        }

        public static void RPC_Start(Villager v, long playerId, int count)
        {
            if (!v.m_nview.IsOwner()) return;
            v.Zdo.Set(K_StartPrefix + playerId, count + 1);
        }

        private static float s_gave = -10f; // when this player last handed something over

        /// <summary>Hands it over if it's what their fetch errand wants. True if it was.</summary>
        private static bool TryGive(Villager v, Player p, ItemDrop.ItemData item)
        {
            Errand e = Of(v);
            if (!e.Valid || e.Slay || !string.Equals(ItemUtil.PrefabName(item), e.Target, StringComparison.OrdinalIgnoreCase)) return false;
            if (Time.time - s_gave < 1f) return true; // pressed twice: the first may not have been counted yet
            int left = e.Amount - Delivered(v);
            if (left <= 0) { p.Message(MessageHud.MessageType.Center, $"{v.VName} has all they asked for"); return true; }
            Inventory inv = p.GetInventory();
            var stacks = ItemUtil.SameLoose(inv, item); // loose ones of this quality: never worn or better ones
            int have = 0;
            foreach (ItemDrop.ItemData it in stacks) have += it.m_stack;
            int n = ErrandRules.Hand(e.Amount, Delivered(v), have);
            if (n <= 0) return true;
            s_gave = Time.time;
            n = ItemUtil.RemoveFrom(inv, stacks, n);
            v.m_nview.InvokeRPC("VLG_QuestGive", n);
            p.Message(MessageHud.MessageType.Center, n >= left
                ? $"{v.VName} has everything: {HiringConfig.Current.QuestDiscount}% off hiring them"
                : $"You hand over {n}; {left - n} to go");
            return true;
        }

        public static void RPC_Give(Villager v, int n)
        {
            if (!v.m_nview.IsOwner()) return;
            v.Zdo.Set(K_Have, v.Zdo.GetInt(K_Have, 0) + n);
        }

        // ---------- kill counts ----------

        public static void Register()
        {
            ZRoutedRpc.instance.Register<string>(KillRpc, RPC_Kill);
        }

        /// <summary>The local player's kills of creatures whose name starts with prefix.</summary>
        public static int KillCount(Player p, string prefix)
        {
            int n = 0;
            if (p == null || p.m_customData == null) return 0;
            foreach (var kv in p.m_customData)
                if (kv.Key.StartsWith(CountPrefix, StringComparison.Ordinal)
                    && QuestRules.Counts(prefix, kv.Key.Substring(CountPrefix.Length))
                    && int.TryParse(kv.Value, out int c)) n += c;
            return n;
        }

        private static void RPC_Kill(long sender, string prefab)
        {
            Player p = Player.m_localPlayer;
            if (p == null || string.IsNullOrEmpty(prefab)) return;
            string key = CountPrefix + prefab;
            p.m_customData.TryGetValue(key, out string old);
            int.TryParse(old, out int c);
            p.m_customData[key] = (c + 1).ToString();
        }

        /// <summary>On the game that runs a creature that dies: tells its killer's game, if a player killed it.</summary>
        [HarmonyPatch(typeof(Character), nameof(Character.OnDeath))]
        private static class Character_OnDeath_Patch
        {
            private static void Prefix(Character __instance)
            {
                try
                {
                    if (__instance == null || __instance.IsPlayer() || __instance.m_lastHit == null || ZRoutedRpc.instance == null) return;
                    if (!(__instance.m_lastHit.GetAttacker() is Player killer)) return;
                    ZNetView nv = killer.GetComponent<ZNetView>();
                    if (nv == null || !nv.IsValid()) return;
                    ZRoutedRpc.instance.InvokeRoutedRPC(nv.GetZDO().GetOwner(), KillRpc,
                        Utils.GetPrefabName(__instance.gameObject) + new string(QuestRules.Star, Mathf.Clamp(__instance.GetLevel() - 1, 0, 9))); // two stars: "Boar**" (QuestRules.Counts)
                }
                catch (Exception ex) { VLog.Once("errand-kill", "couldn't count a kill: " + ex.Message); }
            }
        }

        // ---------- names ----------

        internal static string ItemName(string prefab)
        {
            GameObject go = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            ItemDrop d = go ? go.GetComponent<ItemDrop>() : null;
            return d ? Localization.instance.Localize(d.m_itemData.m_shared.m_name) : prefab;
        }

        internal static string CreatureName(string prefix, int count)
        {
            int stars = QuestRules.Stars(prefix);
            string star = stars == 1 ? "starred " : "", least = stars > 1 ? $" with {stars} or more stars" : "";
            prefix = QuestRules.Bare(prefix);
            GameObject go = ZNetScene.instance ? ZNetScene.instance.GetPrefab(prefix) : null;
            Character c = go ? go.GetComponent<Character>() : null;
            string name = c ? Localization.instance.Localize(c.m_name) : prefix;
            return star + (count == 1 || name.EndsWith("s") ? name : name + "s") + least;
        }
    }
}
