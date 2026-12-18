using System;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.126.0: experience for kills and for bosses.
    ///
    /// A creature killed by a villager gives them its base health × KillXpPerHealth, times its level (one more for each
    /// star): fighting, so companions get CompanionXpFactor of it.
    ///
    /// A boss gives every companion within BossXpRange of it when it dies (knocked out or not, whoever landed the blows)
    /// one level's worth of experience at the boss's own level: Eikthyr what level 3 to 4 takes, the Elder 6 to 7,
    /// Bonemass 9 to 10, Moder 12 to 13, Yagluth 15 to 16, the Queen 18 to 19, Fader 19 to 20. The first kill pays it in
    /// full, every kill after BossRepeat of it (each companion counts their own), and nothing at or past the boss's band
    /// (the companion soft cap that boss opens: Eikthyr 10, the Elder 15, the rest 20). A prestige starts the counts again.
    /// Boss experience ignores the soft cap and the learning traits.
    /// </summary>
    internal static class BossXp
    {
        internal const string Rpc = "VLG_BossXp";
        private static readonly int[] s_levels = { 3, 6, 9, 12, 15, 18, 19 };
        internal static readonly string[] CountKeys =
            { "vlg_bk0", "vlg_bk1", "vlg_bk2", "vlg_bk3", "vlg_bk4", "vlg_bk5", "vlg_bk6" };

        public static bool On => Leveling.On && VillagerConfig.BossXpOn.Value;

        /// <summary>The level a boss lifts a companion from.</summary>
        public static int LevelOf(int boss) => s_levels[Mathf.Clamp(boss, 0, s_levels.Length - 1)];

        /// <summary>The top of a boss's band: the companion soft cap it opens (Eikthyr 10, the Elder 15, the rest 20).</summary>
        public static int BandTop(int boss) =>
            Mathf.Clamp(VillagerConfig.CompanionCapPerBoss.Value * (Mathf.Min(boss, 5) + 2), 1, Leveling.MaxLevel);

        public static int Kills(Villager v, int boss) =>
            v != null && v.IsValid && boss >= 0 && boss < CountKeys.Length ? v.Zdo.GetInt(CountKeys[boss], 0) : 0;

        /// <summary>What the next kill of this boss gives this companion (0 past the band).</summary>
        public static float Next(Villager v, int boss)
        {
            if (boss < 0 || boss >= s_levels.Length || Leveling.Level(v) >= BandTop(boss)) return 0f;
            float full = Leveling.XpToNext(LevelOf(boss));
            return Kills(v, boss) == 0 ? full : full * Mathf.Clamp01(VillagerConfig.BossRepeat.Value);
        }

        /// <summary>On the game that runs the companion: the boss's experience, and one more kill counted.</summary>
        internal static void Award(Villager v, int boss)
        {
            if (!On || v == null || !v.IsRunHere || boss < 0 || boss >= s_levels.Length) return;
            float xp = Next(v, boss);
            v.Zdo.Set(CountKeys[boss], Kills(v, boss) + 1);
            string bossName = BiomeInfo.BossNames[boss];
            Player local = Player.m_localPlayer;
            bool mine = local != null && v.OwnerId == local.GetPlayerID();
            if (xp <= 0f)
            {
                if (mine) local.Message(MessageHud.MessageType.TopLeft, $"{v.VName} learned nothing more from {bossName}");
                return;
            }
            Plugin.Log.LogInfo($"Villagers: {v.VName} gained {xp:0} experience from {bossName} (kill {Kills(v, boss)})");
            if (mine) local.Message(MessageHud.MessageType.TopLeft, $"{v.VName} gained {xp:0} experience from {bossName}");
            Leveling.Add(v, xp, Leveling.Source.Boss);
        }

        /// <summary>On the game that runs the dying creature: a kill's experience for the villager who landed the last blow; a boss's for companions near.</summary>
        [HarmonyPatch(typeof(Character), nameof(Character.OnDeath))]
        private static class Character_OnDeath_Xp
        {
            private static void Prefix(Character __instance)
            {
                try
                {
                    if (!Leveling.On || __instance == null || __instance.IsPlayer() || __instance.GetComponent<Villager>() != null) return;
                    if (__instance.IsBoss()) { Boss(__instance); return; }
                    if (__instance.IsTamed() || __instance.m_lastHit == null) return;
                    Character attacker = __instance.m_lastHit.GetAttacker();
                    Villager v = attacker ? attacker.GetComponent<Villager>() : null;
                    if (v == null || !v.IsValid) return;
                    float xp = Mathf.Max(0f, __instance.m_health) * Mathf.Max(0f, VillagerConfig.KillXpPerHealth.Value) * Mathf.Max(1, __instance.GetLevel());
                    Leveling.Give(v, xp, Leveling.Source.Combat);
                }
                catch (Exception e) { VLog.Once("xp-kill", "couldn't give kill experience: " + e.Message); }
            }

            private static void Boss(Character boss)
            {
                if (!On) return;
                int i = Array.IndexOf(BiomeInfo.BossKeys, boss.m_defeatSetGlobalKey ?? "");
                if (i < 0) return;
                float range = Mathf.Max(5f, VillagerConfig.BossXpRange.Value);
                Vector3 at = boss.transform.position;
                foreach (Villager v in Villager.Instances)
                {
                    if (!v || !v.IsValid || !Leveling.IsCompanion(v) || Vector3.Distance(v.transform.position, at) > range) continue;
                    if (v.IsRunHere) Award(v, i);
                    else v.m_nview.InvokeRPC(Rpc, i);
                }
            }
        }
    }
}
