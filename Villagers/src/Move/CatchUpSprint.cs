using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.111.0: after a follower comes to you on its own (or with the call key), it runs CatchUpSprintSpeed times as fast
    /// (twice, normally) for CatchUpSprintSeconds (10 s), and running costs it no stamina meanwhile.
    ///  - A real status effect, "Catching up", sits on the villager while it lasts. Another catch-up in that time starts
    ///    the 10 s again; it never adds up to more than one.
    ///  - The speed itself is applied in GameRules' walking patch (the one that already evens out world speed
    ///    modifiers), so it holds whatever the game does with status effects on characters that aren't players.
    ///  - The time it started is kept on the villager's saved data, so one the server moved while nobody had its area
    ///    loaded sprints for what's left when it loads, and the followers' cards can show it on any game.
    /// </summary>
    internal static class CatchUpSprint
    {
        public const string EffectName = "SE_VillagersCatchUp";
        public static readonly int K_SprintAt = "vlg_sprint_at".GetStableHashCode(); // ticks; 0 = none

        private static StatusEffect s_effect;

        private static float Seconds => Mathf.Max(0f, VillagerConfig.CatchUpSprintSeconds.Value);
        private static float Speed => Mathf.Clamp(VillagerConfig.CatchUpSprintSpeed.Value, 1f, 3f);

        /// <summary>From Plugin.Awake: the status effect, added to the game's list by Jötunn.</summary>
        public static void RegisterEffect()
        {
            s_effect = ScriptableObject.CreateInstance<StatusEffect>();
            s_effect.name = EffectName;
            s_effect.m_name = "Catching up";
            s_effect.m_tooltip = "Running faster to keep up with their leader, at no cost in stamina.";
            s_effect.m_ttl = 10f;
            Jotunn.Managers.ItemManager.Instance.AddStatusEffect(new Jotunn.Entities.CustomStatusEffect(s_effect, false));
        }

        /// <summary>On the game that runs the villager: it has just come to its leader.</summary>
        public static void Start(Villager v)
        {
            if (v == null || !v.IsRunHere || Seconds <= 0f) return;
            v.Zdo.Set(K_SprintAt, Orders.Now);
            Apply(v, Seconds);
        }

        /// <summary>Server only, a follower moved in the save data: it sprints when it loads.</summary>
        public static void Mark(ZDO z)
        {
            if (z == null || Seconds <= 0f) return;
            z.Set(K_SprintAt, Orders.Now);
        }

        /// <summary>Seconds of sprint left, from the saved data (any game).</summary>
        public static float Left(Villager v)
        {
            if (v == null || !v.IsValid || Seconds <= 0f) return 0f;
            long at = v.Zdo.GetLong(K_SprintAt, 0L);
            if (at == 0L) return 0f;
            return Mathf.Max(0f, Seconds - Orders.SecondsSince(at));
        }

        /// <summary>Once a second on the game that runs the villager: picks up a sprint that started elsewhere.</summary>
        public static void Upkeep(Villager v)
        {
            if (v == null || !v.IsRunHere || Time.time < v.SprintUntil || v.IsDown) return;
            float left = Left(v);
            if (left > 0.5f) Apply(v, left);
        }

        /// <summary>How much faster the villager moves right now (1 = normal). Read every frame; no allocation.</summary>
        public static float Factor(Villager v) =>
            v != null && Time.time < v.SprintUntil && !v.IsDown ? Speed : 1f;

        /// <summary>True while running costs nothing.</summary>
        public static bool On(Villager v) => v != null && Time.time < v.SprintUntil;

        private static void Apply(Villager v, float seconds)
        {
            v.SprintUntil = Time.time + seconds;
            if (s_effect == null) return;
            try
            {
                SEMan seman = v.m_humanoid != null ? v.m_humanoid.GetSEMan() : null;
                if (seman == null) return;
                if (s_effect.m_icon == null) s_effect.m_icon = VillagerIcons.Item("TrophyDeer");
                StatusEffect have = seman.GetStatusEffect(s_effect.NameHash());
                if (have != null)
                {
                    have.m_ttl = seconds; // the one they have starts again: never a second one
                    have.ResetTime();
                    return;
                }
                s_effect.m_ttl = seconds;
                seman.AddStatusEffect(s_effect, true);
            }
            catch (System.Exception e)
            {
                if (VLog.On) VLog.Info($"Catching up effect not shown on {v.VName}: {e.Message} (the sprint still works)");
            }
        }
    }
}
