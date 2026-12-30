using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;

namespace Villagers
{
    /// <summary>
    /// Times our own work and the game's creature AI for the battle test. The watching patches go on when a battle starts and come
    /// off when it ends, so the rest of the time this costs nothing at all.
    ///
    /// Parts run inside each other (a path search inside a decision inside the game's AI step), so each moment is counted once, for
    /// the innermost part. Whatever a listed method calls that isn't listed itself counts for that method's part. All of it runs on the
    /// game's main thread.
    /// </summary>
    internal static class BattleProbe
    {
        private static Harmony s_harmony;
        private static readonly long[] s_ticks = new long[FrameLog.Parts];
        private static readonly int[] s_stack = new int[64];
        private static int s_depth, s_calls;
        private static long s_last;
        private static double s_callMs;

        private struct Timed
        {
            public Type Type; public string Method; public BattlePart Part;
            public Timed(Type type, string method, BattlePart part) { Type = type; Method = method; Part = part; }
        }

        // by name, since most are private: one that a later version renames is named in the result as not measured
        private static readonly Timed[] s_methods =
        {
            new Timed(typeof(CombatDriver), "Decide", BattlePart.Choose),
            new Timed(typeof(CombatDriver), "ScoredMeleeSpot", BattlePart.Choose),
            new Timed(typeof(CombatDriver), "ScoredBowSpot", BattlePart.Choose),
            new Timed(typeof(CombatDriver), "ClearShotSpot", BattlePart.Choose),
            new Timed(typeof(Threats), "Rebuild", BattlePart.Choose),
            new Timed(typeof(CombatDriver), "FilterReachable", BattlePart.Sight),
            new Timed(typeof(CombatDriver), "ClearBowLine", BattlePart.Sight),
            new Timed(typeof(CombatDriver), "ClearShot", BattlePart.Sight),
            new Timed(typeof(CombatDriver), "WallInTheWay", BattlePart.Sight),
            new Timed(typeof(PathBudget), "Get", BattlePart.Paths),
            new Timed(typeof(Mover), "TryGraph", BattlePart.Paths),
            new Timed(typeof(Mover), "TryMap", BattlePart.Paths),
            new Timed(typeof(Villager), "LetVanillaAIRun", BattlePart.Act),
            new Timed(typeof(Villager), "Update", BattlePart.Upkeep),
            new Timed(typeof(Villager), "LateUpdate", BattlePart.Upkeep),
            new Timed(typeof(VillageClock), "Tick", BattlePart.Village),
            new Timed(typeof(MonsterAI), "UpdateAI", BattlePart.GameMind),
            new Timed(typeof(Character), "CustomFixedUpdate", BattlePart.GameBody),
            new Timed(typeof(Humanoid), "CustomFixedUpdate", BattlePart.GameBody),
        };

        internal static bool On => s_harmony != null;

        internal static void Start(List<string> notMeasured)
        {
            Stop();
            s_harmony = new Harmony(Plugin.PluginGUID + ".battletest");
            var after = new HarmonyMethod(typeof(BattleProbe), nameof(Out)) { priority = Priority.Last };
            foreach (Timed t in s_methods)
            {
                Type type = t.Type;
                string name = t.Method;
                bool any = false;
                foreach (MethodInfo m in AccessTools.GetDeclaredMethods(type))
                {
                    if (m.Name != name || m.IsAbstract || m.ContainsGenericParameters) continue;
                    try
                    {
                        s_harmony.Patch(m, prefix: new HarmonyMethod(typeof(BattleProbe), "In" + t.Part) { priority = Priority.First }, finalizer: after);
                        any = true;
                    }
                    catch (Exception e) { Plugin.Log.LogWarning($"Battle test: couldn't time {type.Name}.{name}: {e.Message}"); }
                }
                // Humanoid may leave this one to Character
                if (!any && type != typeof(Humanoid)) notMeasured.Add($"{type.Name}.{name}");
            }
            Calibrate();
            Clear();
        }

        internal static void Stop()
        {
            if (s_harmony == null) return;
            try { s_harmony.UnpatchSelf(); }
            catch (Exception e) { Plugin.Log.LogWarning($"Battle test: couldn't take the timing off again (restart the game to be rid of it): {e.Message}"); }
            s_harmony = null;
            Clear();
        }

        private static void Clear()
        {
            Array.Clear(s_ticks, 0, s_ticks.Length);
            s_depth = 0;
            s_calls = 0;
        }

        /// <summary>What one timed call costs by itself, roughly.</summary>
        private static void Calibrate()
        {
            const int n = 20000;
            Clear();
            long t0 = Stopwatch.GetTimestamp();
            for (int i = 0; i < n; i++) { In(0); Out(); }
            s_callMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency / n;
        }

        /// <summary>The parts since the last call, in milliseconds, and what timing them cost. Once a frame, from outside every part.</summary>
        internal static void Take(double[] ms, out double own)
        {
            for (int i = 0; i < s_ticks.Length; i++) ms[i] = s_ticks[i] * 1000.0 / Stopwatch.Frequency;
            own = s_calls * s_callMs;
            Clear();
        }

        private static void In(int part)
        {
            long now = Stopwatch.GetTimestamp();
            if (s_depth > 0) s_ticks[s_stack[Math.Min(s_depth, s_stack.Length) - 1]] += now - s_last;
            if (s_depth < s_stack.Length) s_stack[s_depth] = part;
            s_depth++;
            s_calls++;
            s_last = now;
        }

        private static void Out()
        {
            if (s_depth <= 0) return;
            long now = Stopwatch.GetTimestamp();
            s_depth--;
            s_ticks[s_stack[Math.Min(s_depth, s_stack.Length - 1)]] += now - s_last;
            s_last = now;
        }

        private static void InChoose() => In((int)BattlePart.Choose);
        private static void InSight() => In((int)BattlePart.Sight);
        private static void InPaths() => In((int)BattlePart.Paths);
        private static void InAct() => In((int)BattlePart.Act);
        private static void InUpkeep() => In((int)BattlePart.Upkeep);
        private static void InVillage() => In((int)BattlePart.Village);
        private static void InGameMind() => In((int)BattlePart.GameMind);
        private static void InGameBody() => In((int)BattlePart.GameBody);
    }
}
