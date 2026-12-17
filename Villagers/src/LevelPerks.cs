using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.122.0: levels that feel like a player's skills. Two parts, each with its own setting:
    ///
    /// Steady gains (LevelSteadyGains): a little more every level, the way a skill does at 1 to 100. At level 20 swings
    /// cost a third less stamina, staffs a third less eitr, crafting takes 40 % less time and running is LevelRunSpeed
    /// (10 %) faster. (Bows' draw already got quicker and cheaper with level before this.)
    ///
    /// Milestones (LevelMilestones), at the levels a player's skill reaches 25, 50, 75 and 100:
    ///   5  Guard up: a block gives back 3 stamina, a parry 6.
    ///   10 Ambush: hits on an unaware creature from behind get 1.5 times the sneak bonus (2 times at level 20);
    ///      falls hurt half as much; Healers cast their support staff a quarter more often.
    ///   15 Riposte: the next hit within 2 s of a parry lands 25 % harder.
    ///   20 Seasoned: swings and drawing a bow cost half the stamina.
    /// and for each job:
    ///   Woodcutter: from 5, 10 % (25 % at 20) more wood stored; from 10, a swing now and then hits three times as hard.
    ///   Miner: from 5, a swing now and then hits three times as hard; from 10, 10 % to 25 % more ore stored, and from
    ///          the ship crews' work camps, trips by sea 15 % shorter.
    ///   Farmer, Gatherer: from 10, 10 % to 25 % more stored. Farmer from 15: 15 % of plantings keep the seed.
    ///   Cook, Blacksmith, Tanner, Brewer: from 10, 10 % to 25 % of crafts come out doubled, or for gear (which doesn't
    ///          stack) use up no materials; from 15, 15 % of crafts keep back 30 % of the materials (at least one item).
    ///   Fisher: from 10, 10 % to 25 % of catches bring a second fish.
    ///   Hunter: from 15, 15 % more stored.  Keeper: from 5, 15 % more meat and hides from butchering.
    /// </summary>
    internal static class LevelPerks
    {
        private static bool Steady => Leveling.On && VillagerConfig.LevelSteadyGains.Value;
        private static bool Miles => Leveling.On && VillagerConfig.LevelMilestones.Value;

        /// <summary>True when milestones are on and the villager is at least this level.</summary>
        public static bool Has(Villager v, int level) => Miles && v != null && v.IsValid && Leveling.Level(v) >= level;

        /// <summary>A chance that starts at lo when the villager reaches level from and rises to hi at level 20 (0 below from).</summary>
        public static float Ramp(Villager v, int from, float lo, float hi)
        {
            if (!Has(v, from)) return 0f;
            if (from >= Leveling.MaxLevel) return hi;
            return Mathf.Lerp(lo, hi, (Leveling.Level(v) - from) / (float)(Leveling.MaxLevel - from));
        }

        private static float F(Villager v) => v != null && v.IsValid ? Leveling.Factor(v) : 0f;

        // ---------- steady gains ----------

        /// <summary>What a swing's stamina is multiplied by: 1 at level 0, 0.67 at level 20, 0.5 with Seasoned.</summary>
        public static float StaminaUse(Villager v)
        {
            float save = Steady ? 0.33f * F(v) : 0f;
            if (Has(v, 20)) save = Mathf.Max(save, 0.5f);
            return 1f - save;
        }

        /// <summary>What a staff's eitr is multiplied by: 0.67 at level 20.</summary>
        public static float EitrUse(Villager v) => Steady ? 1f - 0.33f * F(v) : 1f;

        /// <summary>Seconds a craft takes: CraftSeconds, 40 % less at level 20.</summary>
        public static float CraftSeconds(Villager v) => VillagerConfig.CraftSeconds.Value * (Steady ? 1f - 0.4f * F(v) : 1f);

        /// <summary>What run speed is multiplied by: 1 + LevelRunSpeed at level 20.</summary>
        public static float RunFactor(Villager v) => Steady ? 1f + Mathf.Max(0f, VillagerConfig.LevelRunSpeed.Value) * F(v) : 1f;

        // ---------- job milestones ----------

        /// <summary>The chance that each item a villager stores for their job is matched by one more (see the job list above).</summary>
        public static float StoreBonus(Villager v)
        {
            if (!Miles || v == null) return 0f;
            switch (v.ActiveJob)
            {
                case Villager.JobType.Woodcutter: return Ramp(v, 5, 0.10f, 0.25f);
                case Villager.JobType.Miner: return Ramp(v, 10, 0.10f, 0.25f);
                case Villager.JobType.Farmer:
                case Villager.JobType.Gatherer: return Ramp(v, 10, 0.10f, 0.25f);
                case Villager.JobType.Hunter: return Has(v, 15) ? 0.15f : 0f;
                default: return 0f;
            }
        }

        /// <summary>Keeper from level 5: the chance that each meat or hide from butchering is matched by one more.</summary>
        public static float ButcherBonus(Villager v) => v != null && v.ActiveJob == Villager.JobType.Keeper && Has(v, 5) ? 0.15f : 0f;

        /// <summary>How many extra of n items, each with this chance.</summary>
        public static int Extra(int n, float chance)
        {
            if (n <= 0 || chance <= 0f) return 0;
            int extra = 0;
            for (int i = 0; i < n; i++) if (Random.value < chance) extra++;
            return extra;
        }

        /// <summary>Woodcutter from 10, Miner from 5: the chance that a work swing hits three times as hard.</summary>
        public static float CritChance(Villager v)
        {
            if (!Miles || v == null || !v.HoldingJobTool || v.InCombat) return 0f;
            Villager.JobType j = v.ActiveJob;
            if (j == Villager.JobType.Woodcutter && Has(v, 10)) return 0.10f;
            if (j == Villager.JobType.Miner && Has(v, 5)) return 0.10f;
            return 0f;
        }

        private static bool Crafter(Villager v)
        {
            if (v == null) return false;
            Villager.JobType j = v.ActiveJob;
            return j == Villager.JobType.Cook || j == Villager.JobType.Blacksmith || j == Villager.JobType.Tanner || j == Villager.JobType.Brewer;
        }

        /// <summary>Crafting jobs from 10: the chance a craft comes out doubled (or, for gear, uses up no materials).</summary>
        public static float DoubleCraft(Villager v) => Crafter(v) ? Ramp(v, 10, 0.10f, 0.25f) : 0f;

        /// <summary>Crafting jobs from 15: the share of materials kept back this craft (0.3 on 15 % of crafts, else 0).</summary>
        public static float KeepMaterials(Villager v) => Crafter(v) && Has(v, 15) && Random.value < 0.15f ? 0.3f : 0f;

        /// <summary>Farmer from 15: true when this planting keeps its seed.</summary>
        public static bool KeepSeed(Villager v) => v != null && v.ActiveJob == Villager.JobType.Farmer && Has(v, 15) && Random.value < 0.15f;

        /// <summary>Fisher from 10: the chance that a catch brings a second fish.</summary>
        public static float SecondFish(Villager v) => v != null && v.ActiveJob == Villager.JobType.Fisher ? Ramp(v, 10, 0.10f, 0.25f) : 0f;

        /// <summary>Miner from 10: what a work camp trip by sea takes, times this.</summary>
        public static float SeaTrip(Villager v) => Has(v, 10) && v.ActiveJob == Villager.JobType.Miner ? 0.85f : 1f;

        // ---------- fighting milestones ----------

        /// <summary>Level 10, Ambush: the sneak attack bonus times this (1.5 at 10, 2 at 20).</summary>
        public static float AmbushFactor(Villager v) => Has(v, 10) ? Mathf.Lerp(1.5f, 2f, (Leveling.Level(v) - 10) / 10f) : 1f;

        /// <summary>Level 10: fall damage times this.</summary>
        public static float FallFactor(Villager v) => Has(v, 10) ? 0.5f : 1f;

        /// <summary>Level 10, Healer role: the support staff's wait times this.</summary>
        public static float SupportWait(Villager v) => Has(v, 10) ? 0.75f : 1f;

        private static readonly Dictionary<int, float> s_riposteUntil = new Dictionary<int, float>();

        /// <summary>Level 15, Riposte: 1.25 for the first hit within 2 s of a parry, which uses it up; else 1.</summary>
        public static float TakeRiposte(Villager v)
        {
            if (v == null) return 1f;
            int id = v.GetInstanceID();
            if (!s_riposteUntil.TryGetValue(id, out float until)) return 1f;
            s_riposteUntil.Remove(id);
            return Time.time <= until && Has(v, 15) ? 1.25f : 1f;
        }

        /// <summary>A block or parry that landed: stamina back from 5, and a riposte ready from 15.</summary>
        private static void OnBlocked(Villager v, bool parry)
        {
            if (!Has(v, 5)) return;
            v.m_food?.AddStamina((parry ? 6f : 3f) * Specialisations.GuardUp(v)); // 0.124.0: Bulwark twice as much
            if (parry && Has(v, 15)) s_riposteUntil[v.GetInstanceID()] = Time.time + 2f;
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.BlockAttack))]
        private static class Humanoid_BlockAttack_Perks
        {
            private static void Prefix(Humanoid __instance, out bool __state)
            {
                __state = false;
                if ((!Miles && !Specialisations.On) || __instance == null || __instance.IsPlayer()) return; // 0.124.0: Duelist too
                ItemDrop.ItemData blocker = __instance.GetCurrentBlocker();
                // the game's own test for a parry, read before the block resets the timer
                __state = blocker != null && blocker.m_shared.m_timedBlockBonus > 1f
                    && __instance.m_blockTimer != -1f && __instance.m_blockTimer < 0.25f;
            }

            private static void Postfix(Humanoid __instance, bool __result, bool __state)
            {
                if (!__result || (!Miles && !Specialisations.On) || __instance == null || __instance.IsPlayer()) return;
                Villager v = __instance.GetComponent<Villager>();
                if (v == null || !v.IsRunHere) return;
                if (Miles) OnBlocked(v, __state);
                Specialisations.OnBlocked(v, __state); // 0.124.0: Duelist's hit after a parry
            }
        }

        // ---------- the level-up message ----------

        /// <summary>The perks a villager gets at this level, for the level-up message ("" when none).</summary>
        public static string Unlocked(Villager v, int level)
        {
            if (!Miles || v == null) return "";
            List<string> p = new List<string>();
            switch (level)
            {
                case 5: p.Add("Guard up (blocks give back stamina)"); break;
                case 10:
                    p.Add("Ambush (bigger sneak attacks)"); p.Add("lighter falls");
                    if (CombatRole.Effective(v) == CombatRole.Role.Healer) p.Add("quicker support staff");
                    break;
                case 15: p.Add("Riposte (a parry sets up a harder hit)"); break;
                case 20: p.Add("Seasoned (half the stamina for swings and bows)"); break;
            }
            string job = JobPerk(v.ActiveJob, level);
            if (job.Length > 0) p.Add(job);
            return p.Count > 0 ? string.Join(", ", p) : "";
        }

        private static string JobPerk(Villager.JobType j, int level)
        {
            switch (j)
            {
                case Villager.JobType.Woodcutter:
                    return level == 5 ? "more wood stored" : level == 10 ? "heavy chops now and then" : "";
                case Villager.JobType.Miner:
                    return level == 5 ? "heavy swings now and then" : level == 10 ? "more ore stored, quicker sea trips" : "";
                case Villager.JobType.Farmer:
                    return level == 10 ? "bigger harvests stored" : level == 15 ? "sometimes keeps the seed" : "";
                case Villager.JobType.Gatherer:
                    return level == 10 ? "more gathered" : "";
                case Villager.JobType.Cook:
                case Villager.JobType.Blacksmith:
                case Villager.JobType.Tanner:
                case Villager.JobType.Brewer:
                    return level == 10 ? "sometimes makes double (gear: free)" : level == 15 ? "sometimes saves materials" : "";
                case Villager.JobType.Fisher:
                    return level == 10 ? "a second fish now and then" : "";
                case Villager.JobType.Hunter:
                    return level == 15 ? "more stored from the hunt" : "";
                case Villager.JobType.Keeper:
                    return level == 5 ? "more meat and hides from butchering" : "";
                default: return "";
            }
        }
    }
}
