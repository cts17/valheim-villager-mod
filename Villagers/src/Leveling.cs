using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.20.0: villager levels 1 to 20. Each level counts as SkillPerLevel (5) levels in every skill, so a level 1
    /// villager has 5 in spears, axes, bows, blocking and the rest, and a level 20 villager has 100.
    ///
    /// The game gives skills only to players: for anything else Character.GetSkillFactor is 0 and
    /// Character.GetRandomSkillFactor rolls like a creature (close to full damage every hit). For villagers both now
    /// answer from their level the way a player's skills do: a hit rolls between about 25% and 55% of the weapon's
    /// damage at skill 5, rising to 85% to 100% at skill 100, and blocking uses the same skill. Tools in work use it too
    /// (LevelsInWork), so a low-level woodcutter or miner takes more swings than before.
    ///
    /// Experience: XpPerHit for each hit landed on a creature, and XpPerWork for each unit of work (a swing that
    /// damages a tree or rock, an item stored, a crop or sapling planted, something crafted; a fish counts 3).
    /// Going from level L to L+1 takes the L-th number of XpTable (0.126.0; it was XpPerLevel × L). Kept on the villager (vlg_level, vlg_xp), written by the game that
    /// runs them, and carried through death and respawn.
    /// </summary>
    internal static class Leveling
    {
        public static readonly int K_Level = "vlg_level".GetStableHashCode();
        public static readonly int K_Xp = "vlg_xp".GetStableHashCode();
        public const int MaxLevel = 20;
        internal const string XpRpc = "VLG_Xp"; // 0.60.0: internal, for the quest board
        internal const string XpFromRpc = "VLG_XpFrom"; // 0.126.0: with where it came from

        /// <summary>0.126.0: experience for a villager, here or sent to the game that runs them.</summary>
        public static void Give(Villager v, float xp, Source from)
        {
            if (v == null || !v.IsValid || xp <= 0f) return;
            if (v.IsRunHere) Add(v, xp, from);
            else v.m_nview.InvokeRPC(XpFromRpc, xp, (int)from);
        }

        // ---------- 0.126.0: experience per in-game day (vlg_xprate) ----------

        private class RateLog { public double Since; public float Gained; }
        private static readonly Dictionary<int, RateLog> s_rate = new Dictionary<int, RateLog>();

        private static double Day()
        {
            EnvMan e = EnvMan.instance;
            double len = e != null && e.m_dayLengthSec > 0 ? e.m_dayLengthSec : 1800.0;
            return ZNet.instance != null ? ZNet.instance.GetTimeSeconds() / len : Time.time / len;
        }

        private static void Rate(Villager v, float xp)
        {
            int id = v.GetInstanceID();
            if (!s_rate.TryGetValue(id, out RateLog r)) s_rate[id] = r = new RateLog { Since = Day() };
            r.Gained += xp;
        }

        /// <summary>Experience a villager run here has gained per in-game day since it was first seen gaining any (false when too soon).</summary>
        public static bool RateOf(Villager v, out float perDay, out double days)
        {
            perDay = 0f; days = 0;
            if (v == null || !s_rate.TryGetValue(v.GetInstanceID(), out RateLog r)) return false;
            days = Day() - r.Since;
            if (days < 0.05) return false;
            perDay = (float)(r.Gained / days);
            return true;
        }

        internal static void ResetRates() => s_rate.Clear();

        private static readonly Dictionary<int, float> s_pending = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> s_flushAt = new Dictionary<int, float>();
        public static int LevelUps;

        public static bool On => VillagerConfig.Levels.Value;

        public static int Level(Villager v)
        {
            if (v == null || !v.IsValid) return 1;
            int l = v.Zdo.GetInt(K_Level, 0);
            if (l <= 0) l = VillagerConfig.StartLevel.Value;
            return Mathf.Clamp(l, 1, MaxLevel);
        }

        public static float Skill(Villager v) => Mathf.Clamp(Level(v) * VillagerConfig.SkillPerLevel.Value, 0f, 100f);
        public static float Factor(Villager v) => Skill(v) / 100f;
        // 0.126.0: experience for each level from a table (XpTable): from level L to L+1 takes the L-th number.
        private static string s_tableText;
        private static float[] s_table;
        public const string DefaultTable = "400,900,1400,2100,2800,3600,4500,5400,6500,7600,8800,10100,11400,12900,14400,16000,17700,19400,21300,23200";
        public static float XpToNext(int level)
        {
            string t = VillagerConfig.XpTable.Value;
            if (s_table == null || t != s_tableText)
            {
                s_tableText = t;
                var l = new List<float>();
                foreach (string part in (t ?? "").Split(','))
                    if (float.TryParse(part.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float n) && n > 0f) l.Add(n);
                if (l.Count == 0) foreach (string part in DefaultTable.Split(',')) l.Add(float.Parse(part, System.Globalization.CultureInfo.InvariantCulture));
                s_table = l.ToArray();
            }
            int i = Mathf.Clamp(level - 1, 0, s_table.Length - 1);
            return Mathf.Max(1f, s_table[i]);
        }

        /// <summary>0.126.0: where experience came from: work, fighting, a boss, or anything else (quests, training).</summary>
        public enum Source { Other, Work, Combat, Boss, Quest } // Quest: finished quests, which skip the soft cap

        /// <summary>0.126.0: someone following a player: a companion, who levels faster from fighting.</summary>
        public static bool IsCompanion(Villager v) => v != null && v.IsValid && v.CurrentMode == Villager.Mode.Follow;

        /// <summary>
        /// 0.126.0: the soft cap: the level up to which experience comes in full. It rises with each boss of the world
        /// beaten (Eikthyr to the Queen): for workers WorkerCapPerBoss a boss from 3, for companions CompanionCapPerBoss from 5.
        /// </summary>
        public static int SoftCap(Villager v)
        {
            int beaten = 0;
            for (int i = 0; i < 6 && i < BiomeInfo.BossKeys.Length; i++) if (Progression.Has(BiomeInfo.BossKeys[i])) beaten++;
            int per = IsCompanion(v) ? VillagerConfig.CompanionCapPerBoss.Value : VillagerConfig.WorkerCapPerBoss.Value;
            return Mathf.Clamp(per * (beaten + 1), 1, MaxLevel);
        }
        public static float Xp(Villager v) => v != null && v.IsValid ? v.Zdo.GetFloat(K_Xp, 0f) + Pending(v) : 0f;
        private static float Pending(Villager v) => s_pending.TryGetValue(v.GetInstanceID(), out float p) ? p : 0f;

        /// <summary>"Level 4" or "Level 4 (120/200)".</summary>
        public static string Label(Villager v, bool withXp)
        {
            if (!On) return "";
            int l = Level(v);
            if (!withXp || l >= MaxLevel) return $"Level {l}";
            return $"Level {l} ({Xp(v):0}/{XpToNext(l):0})";
        }

        /// <summary>For a new villager: a level between StartLevel and StartLevelMax.</summary>
        public static void Init(Villager v) => Init(v, VillagerConfig.StartLevel.Value, VillagerConfig.StartLevelMax.Value);

        /// <summary>0.23.0: a new wanderer's level, between the levels of the biome they spawned in.</summary>
        public static void Init(Villager v, int low, int high)
        {
            int lo = Mathf.Clamp(low, 1, MaxLevel);
            int hi = Mathf.Clamp(high, lo, MaxLevel);
            v.Zdo.Set(K_Level, UnityEngine.Random.Range(lo, hi + 1));
            v.Zdo.Set(K_Xp, 0f);
        }

        /// <summary>Experience from work, on the game that runs the villager (scaled by XpPerWork).</summary>
        public static void Work(Villager v, float units) => Add(v, units * VillagerConfig.XpPerWork.Value * Needs.SkillFactor(v) * Traits.WorkLearnFactor(v), Source.Work); // 0.58.0: needs; 0.59.0: curious

        public static void Add(Villager v, float xp) => Add(v, xp, Source.Other);

        /// <summary>Adds experience on the game that runs the villager; writes it at most every 5 s, or at once on a level-up.</summary>
        public static void Add(Villager v, float xp, Source from)
        {
            if (!On || v == null || !v.IsRunHere || xp <= 0f) return;
            int level = Level(v);
            if (level >= MaxLevel) return;
            if (from != Source.Boss)
            {
                xp *= Traits.LearnFactor(v) * Traits.MentorFactor(v); // 0.59.0: intelligent; 0.60.4: a mentor nearby
                if (from == Source.Combat && IsCompanion(v)) xp *= Mathf.Max(0f, VillagerConfig.CompanionXpFactor.Value); // 0.126.0
                if (from != Source.Quest && level >= SoftCap(v)) xp *= Mathf.Clamp01(VillagerConfig.AboveCapFactor.Value); // 0.126.0: past the soft cap
            }
            if (xp <= 0f) return;
            Rate(v, xp);
            int id = v.GetInstanceID();
            s_pending.TryGetValue(id, out float p);
            p += xp;
            s_pending[id] = p;
            float stored = v.Zdo.GetFloat(K_Xp, 0f);
            bool up = stored + p >= XpToNext(level);
            if (!up && s_flushAt.TryGetValue(id, out float at) && Time.time < at) return;
            Flush(v);
        }

        private static void Flush(Villager v)
        {
            int id = v.GetInstanceID();
            s_flushAt[id] = Time.time + 5f;
            if (!s_pending.TryGetValue(id, out float p) || p <= 0f) return;
            s_pending[id] = 0f;
            int level = Level(v);
            float x = v.Zdo.GetFloat(K_Xp, 0f) + p;
            int before = level;
            while (level < MaxLevel && x >= XpToNext(level)) { x -= XpToNext(level); level++; }
            if (level >= MaxLevel) x = 0f;
            v.Zdo.Set(K_Xp, x);
            if (level != before || v.Zdo.GetInt(K_Level, 0) <= 0) v.Zdo.Set(K_Level, level);
            if (level > before)
            {
                LevelUps++;
                Plugin.Log.LogInfo($"Villagers: {v.VName} reached level {level}");
                if (v.HasHome && v.CurrentMode == Villager.Mode.Work) Saga.Note(v.HomePos, $"{v.FullName} reached level {level}"); // 0.70.0
                Mood.Add(v, Mood.Level, $"reached level {level}", 6f, 1f); // 0.125.0
                Announce(v, before, level);
            }
        }

        /// <summary>The level-up message to the owner, with the perks each level passed unlocks (0.122.0).</summary>
        private static void Announce(Villager v, int before, int level)
        {
            List<string> perks = new List<string>();
            for (int l = before + 1; l <= level; l++)
            {
                string u = LevelPerks.Unlocked(v, l); if (u.Length > 0) perks.Add(u);
                string s = Specialisations.Unlocked(v, l); if (s.Length > 0) perks.Add(s); // 0.124.0
            }
            string news = perks.Count > 0 ? $"{v.VName} reached level {level}: {string.Join(", ", perks)}" : $"{v.VName} reached level {level}";
            if (perks.Count > 0) Plugin.Log.LogInfo($"Villagers: {news}");
            Player local = Player.m_localPlayer;
            if (local != null && v.OwnerId == local.GetPlayerID())
                local.Message(MessageHud.MessageType.TopLeft, news);
        }

        /// <summary>From the villager's update: writes experience that has waited 5 s.</summary>
        public static void Tick(Villager v)
        {
            if (!On || v == null || !v.IsRunHere) return;
            int id = v.GetInstanceID();
            if (Pending(v) > 0f && (!s_flushAt.TryGetValue(id, out float at) || Time.time >= at)) Flush(v);
        }

        /// <summary>Sets a level outright (vlg_level; on the game that runs the villager).</summary>
        public static void Set(Villager v, int level)
        {
            if (v == null || !v.IsRunHere) return;
            s_pending.Remove(v.GetInstanceID());
            int before = Level(v);
            v.Zdo.Set(K_Level, Mathf.Clamp(level, 1, MaxLevel));
            v.Zdo.Set(K_Xp, 0f);
            if (Level(v) > before) Announce(v, before, Level(v)); // 0.122.0: so the perks show when testing
        }

        // ---------- the game's skill questions ----------

        private static readonly Dictionary<int, Villager> s_cache = new Dictionary<int, Villager>();

        private static Villager Of(Character c)
        {
            if (c == null) return null;
            int id = c.GetInstanceID();
            if (s_cache.TryGetValue(id, out Villager v)) return v; // null for creatures that aren't villagers
            v = c.GetComponent<Villager>();
            if (s_cache.Count > 500) s_cache.Clear();
            s_cache[id] = v;
            return v;
        }

        /// <summary>True when levels should answer this question (off for tools in work when LevelsInWork is off).</summary>
        private static bool Applies(Villager v)
        {
            if (!On || v == null || !v.IsValid) return false;
            if (!VillagerConfig.LevelsInWork.Value && v.HoldingJobTool && !v.InCombat) return false;
            return true;
        }

        public static void Patch(Harmony h)
        {
            Hook(h, "GetSkillFactor", nameof(SkillFactorPostfix), "villagers' blocking won't use their level");
            Hook(h, "GetRandomSkillFactor", nameof(RandomFactorPostfix), "villagers' hits won't use their level");
            Hook(h, "GetSkillLevel", nameof(SkillLevelPostfix), null);
        }

        private static void Hook(Harmony h, string name, string postfix, string missing)
        {
            try
            {
                MethodInfo m = AccessTools.Method(typeof(Character), name, new[] { typeof(Skills.SkillType) });
                if (m == null) { if (missing != null) Plugin.Log.LogWarning($"Character.{name} not found; {missing}"); return; }
                h.Patch(m, postfix: new HarmonyMethod(typeof(Leveling), postfix));
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Could not hook Character.{name}: {e.Message}"); }
        }

        private static void SkillFactorPostfix(Character __instance, ref float __result)
        {
            Villager v = Of(__instance);
            if (Applies(v)) __result = Factor(v);
        }

        private static void SkillLevelPostfix(Character __instance, ref float __result)
        {
            Villager v = Of(__instance);
            if (Applies(v)) __result = Skill(v);
        }

        /// <summary>The player's roll: centred on 40% of full damage at skill 0 rising to 100% at skill 100, give or take 15%.</summary>
        private static void RandomFactorPostfix(Character __instance, ref float __result)
        {
            Villager v = Of(__instance);
            if (v == null) return;
            if (Applies(v))
            {
                float mid = Mathf.Lerp(0.4f, 1f, Factor(v));
                float lo = Mathf.Clamp01(mid - 0.15f);
                float hi = Mathf.Clamp01(mid + 0.15f);
                __result = Mathf.Lerp(lo, hi, UnityEngine.Random.value) * Traits.DamageFactor(v) * Traits.ProtectFactor(v); // 0.59.0: strong and weak; 0.60.4: protective
                __result *= LevelPerks.TakeRiposte(v); // 0.122.0: level 15, the hit after a parry
                __result *= Specialisations.DealtFactor(v); // 0.124.0: Berserker, Duelist, Skirmisher
            }
            if (UnityEngine.Random.value < LevelPerks.CritChance(v)) __result *= 3f; // 0.122.0: woodcutter 10, miner 5
        }

        /// <summary>A hit from a villager on a creature: experience for that villager, sent to the game that runs them if that's another.</summary>
        internal static void OnDamage(Character __instance, Villager hurt, HitData __1)
        {
            try
            {
                if (!On || __1 == null || __instance == null || hurt != null || __instance.IsPlayer()) return;
                if (__1.GetTotalDamage() <= 0f) return;
                Character attacker = __1.GetAttacker();
                Villager v = Of(attacker);
                if (v == null || !v.IsValid) return;
                float xp = VillagerConfig.XpPerHit.Value;
                Give(v, xp, Source.Combat);
            }
            catch { /* experience is never worth breaking a hit */ }
        }

        /// <summary>Registered by each villager: experience sent from the game where its hit landed.</summary>
        public static void Register(Villager v)
        {
            v.m_nview.Register<float>(XpRpc, (sender, xp) => { if (v.IsRunHere) Add(v, Mathf.Clamp(xp, 0f, 2000f)); });
            v.m_nview.Register<float, int>(XpFromRpc, (sender, xp, from) => { if (v.IsRunHere) Add(v, Mathf.Clamp(xp, 0f, 50000f), (Source)Mathf.Clamp(from, 0, 4)); });
            v.m_nview.Register<int>(BossXp.Rpc, (sender, boss) => { if (v.IsRunHere) BossXp.Award(v, boss); });
        }

        /// <summary>Death record: the level packed into the job number (older records have none).</summary>
        public static int Pack(Villager v) => Level(v) * 4096;
        public static int Unpack(int job) => (job / 4096) % 32;

        internal static void ResetWorld()
        {
            s_pending.Clear();
            s_flushAt.Clear();
            s_cache.Clear();
            s_rate.Clear(); // 0.126.0
        }
    }
}
