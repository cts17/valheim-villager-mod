using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
#if VILLAGERS_TEST
    /// <summary>
    /// TEST BUILDS ONLY (the VILLAGERS_TEST symbol in Villagers.csproj; take it out before a release and these calls do
    /// nothing). The fight log, to measure how your villagers fight.
    ///
    /// A fight starts when one of your villagers run on this PC (following you, or within 40 m of you) takes on an enemy,
    /// hits or is hit, and ends 6 s after the last of them stops. For each villager it counts damage dealt and taken,
    /// attacks, hits and kills, blocks and parries, hits through a raised guard, rolls and the swings they made miss,
    /// backing off and being knocked out, how quickly it took on an enemy that went after someone (from the shared enemy
    /// list's first sight of that), how many combat decisions it made and how long they took, and how far the game sent
    /// its arrows from where it aimed. Each step of the guard and the bow is counted too (swings seen, what it chose, why a
    /// hit got through, whether the game's parry timer counts up for villagers, combo swings chained, meads drunk). At the
    /// end of the fight a block goes to the BepInEx log and one row per villager to BepInEx/VillagersFightLog.csv.
    /// vlg_fightlog prints the totals since the game started.
    /// </summary>
    internal static class FightLog
    {
        internal class Stat
        {
            public string Name = "", Role = "", Weapon = "";
            public int Level;
            public float Dealt, Taken, HpStart, HpEnd, HpMax, Engaged;
            public int Attacks, Hits, Kills, HitsTaken, Blocks, Parries, ThroughGuard, Rolls, RollMisses, BackedOff, KnockedOut, Fights;
            public int Decisions, Skips, Reactions, Arrows, ArrowsFixed;
            public long DecideTicks;
            public float ReactSum, ReactWorst, ArrowOffSum;
            public bool WasBack, WasDown;
            public float SampleAt;
            public readonly Dictionary<string, int> Bow = new Dictionary<string, int>();
            public readonly Dictionary<string, int> Guard = new Dictionary<string, int>();
            public readonly Dictionary<string, float> Doing = new Dictionary<string, float>();
            public readonly HashSet<Character> ReactedTo = new HashSet<Character>(); // a reaction is the first take-on of each enemy

            public void Add(Stat o)
            {
                Dealt += o.Dealt; Taken += o.Taken; Engaged += o.Engaged;
                Attacks += o.Attacks; Hits += o.Hits; Kills += o.Kills; HitsTaken += o.HitsTaken; Blocks += o.Blocks; Parries += o.Parries;
                ThroughGuard += o.ThroughGuard; Rolls += o.Rolls; RollMisses += o.RollMisses; BackedOff += o.BackedOff; KnockedOut += o.KnockedOut;
                Decisions += o.Decisions; Skips += o.Skips; DecideTicks += o.DecideTicks;
                Reactions += o.Reactions; ReactSum += o.ReactSum; ReactWorst = Mathf.Max(ReactWorst, o.ReactWorst);
                Arrows += o.Arrows; ArrowsFixed += o.ArrowsFixed; ArrowOffSum += o.ArrowOffSum;
                Fights++;
            }
        }

        private class Fight
        {
            public int No;
            public float Start, Last;
            public DateTime At;
            public string Biome = "";
            public readonly Dictionary<int, Stat> Villagers = new Dictionary<int, Stat>();
            public readonly Stat You = new Stat { Name = "You" };
            public readonly Dictionary<int, string> Enemies = new Dictionary<int, string>();
            public readonly HashSet<int> Killed = new HashSet<int>();
        }

        private static Fight s_now;
        private static int s_count;
        private static readonly Dictionary<string, Stat> s_totals = new Dictionary<string, Stat>();
        private static readonly Stat s_youTotal = new Stat { Name = "You" };
        private const float EndAfter = 6f, Near = 40f;

        // every decision this game made since it started, in or out of a fight, for the cost per second
        private static int s_allDecisions, s_allSkips;
        private static long s_allTicks;
        private static readonly float s_since = Time.realtimeSinceStartup;

        private static bool On => true;
        /// <summary>The fight log is counting (test builds).</summary>
        internal static bool Active => On;

        // ---------- hooks ----------

        public static void Patch(Harmony h)
        {
            MethodInfo apply = null;
            foreach (MethodInfo m in AccessTools.GetDeclaredMethods(typeof(Character)))
                if (m.Name == "ApplyDamage" && m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(HitData)) { apply = m; break; }
            if (apply != null)
                h.Patch(apply, prefix: new HarmonyMethod(typeof(FightLog), nameof(ApplyPrefix)) { priority = Priority.First },
                    postfix: new HarmonyMethod(typeof(FightLog), nameof(ApplyPostfix)) { priority = Priority.Last });
            else Plugin.Log.LogWarning("Fight log: Character.ApplyDamage not found; damage won't be counted");

            MethodInfo block = AccessTools.Method(typeof(Humanoid), nameof(Humanoid.BlockAttack));
            if (block != null)
                h.Patch(block, prefix: new HarmonyMethod(typeof(FightLog), nameof(BlockPrefix)), postfix: new HarmonyMethod(typeof(FightLog), nameof(BlockPostfix)));

            MethodInfo start = null;
            foreach (MethodInfo m in AccessTools.GetDeclaredMethods(typeof(Attack)))
                if (m.Name == "Start" && m.ReturnType == typeof(bool)) { start = m; break; }
            if (start != null) h.Patch(start, postfix: new HarmonyMethod(typeof(FightLog), nameof(AttackPostfix)));
            Plugin.Log.LogInfo($"Fight log (test build): counting damage {(apply != null ? "yes" : "NO")}, blocks {(block != null ? "yes" : "NO")}, attacks {(start != null ? "yes" : "NO")}");
        }

        private static void ApplyPrefix(Character __instance, out float __state)
        {
            __state = -1f;
            if (On && __instance != null) __state = __instance.GetHealth();
        }

        // Positional: __0 is the hit.
        private static void ApplyPostfix(Character __instance, HitData __0, float __state)
        {
            if (__state < 0f || __instance == null || __0 == null) return;
            try
            {
                float after = __instance.GetHealth();
                float d = Mathf.Max(0f, __state - Mathf.Max(0f, after));
                Character attacker = __0.GetAttacker();
                Villager hurt = __instance is Player ? null : __instance.GetComponent<Villager>();
                Villager by = attacker != null && !(attacker is Player) ? attacker.GetComponent<Villager>() : null;
                bool hurtOurs = hurt != null && Tracked(hurt);
                bool byOurs = by != null && Tracked(by);
                Player me = Player.m_localPlayer;
                bool hurtMe = me != null && __instance == me;
                bool byMe = me != null && attacker == me;
                if (!hurtOurs && !byOurs && !(s_now != null && (hurtMe || byMe))) return;
                if (s_now == null) Begin();

                if (byOurs)
                {
                    Stat s = Get(by);
                    s.Dealt += d;
                    s.Hits++;
                    if (__0.m_ranged) s.Bow["arrows that hit"] = (s.Bow.TryGetValue("arrows that hit", out int n) ? n : 0) + 1;
                    if (hurt == null && !(__instance is Player)) NoteEnemy(__instance);
                    if (__state > 0f && after <= 0f) { s.Kills++; s_now.Killed.Add(__instance.GetInstanceID()); }
                }
                if (byMe)
                {
                    s_now.You.Dealt += d;
                    s_now.You.Hits++;
                    if (hurt == null) NoteEnemy(__instance);
                    if (__state > 0f && after <= 0f) { s_now.You.Kills++; s_now.Killed.Add(__instance.GetInstanceID()); }
                }
                if (hurtOurs)
                {
                    Stat s = Get(hurt);
                    s.Taken += d;
                    if (attacker != null) { s.HitsTaken++; if (by == null && !(attacker is Player)) NoteEnemy(attacker); }
                    if (attacker != null && d > 0f && by == null && !(attacker is Player)) GuardStep(hurt, "hit: " + WhyHit(hurt, __0));
                }
                if (hurtMe)
                {
                    s_now.You.Taken += d;
                    if (attacker != null) s_now.You.HitsTaken++;
                }
                s_now.Last = Time.time;
            }
            catch (Exception e) { VLog.Once("fightlog-hit", "Fight log: a hit wasn't counted: " + e.Message); }
        }

        /// <summary>Why a hit got past: it couldn't be blocked, it came from range, the guard was up, or what it chose.</summary>
        private static string WhyHit(Villager v, HitData hit)
        {
            Humanoid h = v.m_humanoid;
            if (!hit.m_blockable) return "can't be blocked";
            if (hit.m_ranged) return "a ranged hit (arrow, spit, spell)" + (h.IsBlocking() ? ", guard up" : "");
            if (h.IsBlocking()) return "guard up, part of it got through";
            return "guard down (" + (v.m_combat != null ? v.m_combat.LastChoice : "no combat driver") + ")";
        }

        // 0 not ours, 1 guard up, 2 guard up in the parry moment, 3 guard down
        private static void BlockPrefix(Humanoid __instance, out int __state)
        {
            __state = 0;
            if (!On || __instance == null || __instance.IsPlayer() || s_now == null) return;
            Villager v = __instance.GetComponent<Villager>();
            if (v == null || !Tracked(v)) return;
            if (!__instance.IsBlocking()) { __state = 3; return; }
            ItemDrop.ItemData blocker = __instance.GetCurrentBlocker();
            float timer = __instance.m_blockTimer;
            bool parry = blocker != null && blocker.m_shared.m_timedBlockBonus > 1f && timer != -1f && timer < 0.25f;
            __state = parry ? 2 : 1;
            // A plain block is raised with the parry timer at 0.3 (CombatMelee). If the game counts it up for villagers, it
            // is past 0.3 by the time the hit lands; if it's still exactly 0.3, it doesn't, and a parry's timing can't matter.
            if (v.m_combat != null && Time.time - v.m_combat.GuardUpAt > 0.15f)
            {
                if (Mathf.Abs(timer - 0.3f) < 0.005f) GuardStep(v, "parry timer check: NOT counting up for villagers");
                else if (timer > 0.32f) GuardStep(v, "parry timer check: counting up");
            }
        }

        private static void BlockPostfix(Humanoid __instance, bool __result, int __state)
        {
            if (__state == 0 || __state == 3 || s_now == null) return;
            Villager v = __instance.GetComponent<Villager>();
            if (v == null) return;
            Stat s = Get(v);
            if (__result) { s.Blocks++; if (__state == 2) s.Parries++; }
            else s.ThroughGuard++;
            s_now.Last = Time.time;
        }

        private static void AttackPostfix(Attack __instance, bool __result)
        {
            if (!__result || !On || __instance == null) return;
            Humanoid h = __instance.m_character;
            if (h == null || h.IsPlayer()) return;
            Villager v = h.GetComponent<Villager>();
            if (v == null || !Tracked(v)) return;
            if (s_now == null)
            {
                if (v.m_combat == null || !v.m_combat.Engaged) return; // a swing at a tree isn't a fight
                Begin();
            }
            Get(v).Attacks++;
            s_now.Last = Time.time;
        }

        // ---------- calls from the combat code ----------

        /// <summary>One step of a villager's bow (shot, couldn't draw...), to see where it stops.</summary>
        public static void BowStep(Villager v, string what)
        {
            if (!On || s_now == null || v == null || !Tracked(v)) return;
            Stat s = Get(v);
            s.Bow[what] = (s.Bow.TryGetValue(what, out int n) ? n : 0) + 1;
        }

        /// <summary>One step of a villager's guard and fighting (a swing seen, what it chose, why a hit got past...).</summary>
        public static void GuardStep(Villager v, string what)
        {
            if (!On || s_now == null || v == null || !Tracked(v)) return;
            Stat s = Get(v);
            s.Guard[what] = (s.Guard.TryGetValue(what, out int n) ? n : 0) + 1;
        }

        public static void Rolled(Villager v)
        {
            if (!On || s_now == null || v == null || !Tracked(v)) return;
            Get(v).Rolls++;
        }

        /// <summary>From DodgeGuard: a swing that missed because this villager was rolling.</summary>
        public static void RollMissed(Villager v)
        {
            if (!On || s_now == null || v == null || !Tracked(v)) return;
            Get(v).RollMisses++;
        }

        /// <summary>A combat decision made, and how long it took (Stopwatch ticks).</summary>
        public static void Decided(Villager v, long ticks)
        {
            s_allDecisions++;
            s_allTicks += ticks;
            if (!On || s_now == null || v == null || !Tracked(v)) return;
            Stat s = Get(v);
            s.Decisions++;
            s.DecideTicks += ticks;
        }

        /// <summary>A timed decision skipped: no enemy anywhere near.</summary>
        public static void Skipped(Villager v)
        {
            s_allSkips++;
        }

        /// <summary>
        /// A villager took on an enemy it wasn't fighting: seconds since that enemy first went after anyone (as the shared
        /// enemy list saw it). alertAt below 0: not known (an enemy that never went after anyone), not counted.
        /// </summary>
        public static void Reaction(Villager v, Character enemy, float alertAt)
        {
            if (!On || v == null || alertAt < 0f || !Tracked(v)) return;
            float secs = Time.time - alertAt;
            if (secs > 10f) return; // it was after someone far away long before: not a reaction
            if (s_now == null) Begin();
            Stat s = Get(v);
            if (enemy != null && !s.ReactedTo.Add(enemy)) return; // took it on again after backing off: not a reaction
            s.Reactions++;
            s.ReactSum += secs;
            s.ReactWorst = Mathf.Max(s.ReactWorst, secs);
            NoteEnemy(enemy);
        }

        /// <summary>From ArrowAim: how far the game's arrow went from where the villager aimed, and whether it was turned back.</summary>
        public static void ArrowAimed(Villager v, float offDegrees, float coneDegrees, bool fixedIt)
        {
            if (!On || s_now == null || v == null || !Tracked(v)) return;
            Stat s = Get(v);
            s.Arrows++;
            s.ArrowOffSum += offDegrees;
            if (fixedIt) s.ArrowsFixed++;
        }

        // ---------- the fight ----------

        private static bool Tracked(Villager v)
        {
            Player me = Player.m_localPlayer;
            if (me == null || v == null || !v.IsValid || !v.IsRunHere || v.m_humanoid == null) return false;
            if (v.OwnerId != me.GetPlayerID()) return false;
            if (v.CurrentMode == Villager.Mode.Follow) return true;
            return Vector3.Distance(v.transform.position, me.transform.position) <= Near;
        }

        private static Stat Get(Villager v)
        {
            int id = v.GetInstanceID();
            if (s_now.Villagers.TryGetValue(id, out Stat s)) return s;
            s = new Stat
            {
                Name = v.VName,
                Level = Leveling.Level(v),
                HpStart = v.m_humanoid.GetHealth(),
                HpMax = v.m_humanoid.GetMaxHealth(),
            };
            s.HpEnd = s.HpStart;
            Kit(v, s);
            s_now.Villagers[id] = s;
            return s;
        }

        private static void Kit(Villager v, Stat s)
        {
            if (v.m_combat != null) s.Role = CombatRole.Name(v.m_combat.Role);
            ItemDrop.ItemData w = v.m_humanoid.GetCurrentWeapon();
            ItemDrop.ItemData left = v.m_humanoid.m_leftItem;
            string kit = w != null ? Localization.instance.Localize(w.m_shared.m_name) : "unarmed";
            if (left != null && left != w) kit += " + " + Localization.instance.Localize(left.m_shared.m_name);
            s.Weapon = kit;
        }

        private static void NoteEnemy(Character c)
        {
            if (c == null || s_now == null) return;
            int id = c.GetInstanceID();
            if (s_now.Enemies.ContainsKey(id)) return;
            string n = Localization.instance.Localize(c.m_name);
            int stars = c.GetLevel() - 1;
            if (stars > 0) n += $" {stars}*";
            s_now.Enemies[id] = n;
        }

        private static void Begin()
        {
            s_now = new Fight { No = ++s_count, Start = Time.time, Last = Time.time, At = DateTime.Now };
            Player me = Player.m_localPlayer;
            if (me != null)
            {
                s_now.You.HpStart = s_now.You.HpEnd = me.GetHealth();
                s_now.You.HpMax = me.GetMaxHealth();
                try { if (WorldGenerator.instance != null) s_now.Biome = WorldGenerator.instance.GetBiome(me.transform.position).ToString(); } catch { }
            }
        }

        /// <summary>Every frame, from the plugin: who is fighting, backing off or down; ends a fight once all is quiet.</summary>
        public static void Tick()
        {
            if (!On) { s_now = null; return; }
            if (Player.m_localPlayer == null) return;
            bool any = false;
            float dt = Time.deltaTime;
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || !Tracked(v) || v.m_combat == null) continue;
                bool fighting = v.m_combat.Target != null && v.m_combat.Engaged;
                if (fighting)
                {
                    any = true;
                    if (s_now == null) Begin();
                    NoteEnemy(v.m_combat.Target);
                }
                if (s_now == null) continue;
                bool known = s_now.Villagers.ContainsKey(v.GetInstanceID());
                if (!known && !fighting) continue; // only who took part
                Stat s = Get(v);
                if (fighting) s.Engaged += dt;
                if (Time.time >= s.SampleAt)
                {
                    s.SampleAt = Time.time + 0.5f;
                    string what = Plain(v.Status);
                    if (what.Length > 0) s.Doing[what] = (s.Doing.TryGetValue(what, out float had) ? had : 0f) + 0.5f;
                }
                bool back = v.m_combat.Now == CombatDriver.Stance.Retreat;
                if (back && !s.WasBack) s.BackedOff++;
                s.WasBack = back;
                bool down = v.IsDown;
                if (down && !s.WasDown) s.KnockedOut++;
                s.WasDown = down;
                s.HpEnd = v.m_humanoid.GetHealth();
                if (s.Role.Length == 0 || fighting) Kit(v, s);
            }
            if (s_now == null) return;
            if (any) s_now.Last = Time.time;
            else if (Time.time - s_now.Last > EndAfter) End();
        }

        private static double Ms(long ticks) => ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        private static void End()
        {
            Fight f = s_now;
            s_now = null;
            if (f == null || f.Villagers.Count == 0) return;
            Player me = Player.m_localPlayer;
            if (me != null && (me.GetHealth() > 0f || me.IsDead())) f.You.HpEnd = me.GetHealth();
            float secs = Mathf.Max(0.1f, f.Last - f.Start);
            var sb = new StringBuilder();
            sb.Append($"Fight log #{f.No}: {secs:0.0} s at {f.At:HH:mm:ss}{(f.Biome.Length > 0 ? " in " + f.Biome : "")} (Villagers {Plugin.PluginVersion} test build, PerformanceMode {Perf.Now}, SmartCombat {(VillagerConfig.SmartCombat.Value ? "on" : "off")})");
            sb.Append($"\n  enemies: {EnemyLine(f)}");
            float dealt = 0f, taken = 0f;
            foreach (Stat s in f.Villagers.Values)
            {
                dealt += s.Dealt; taken += s.Taken;
                sb.Append($"\n  {s.Name} (level {s.Level} {s.Role}, {s.Weapon}): dealt {s.Dealt:0} with {s.Hits} hits from {s.Attacks} attacks, {s.Kills} kills; "
                          + $"took {s.Taken:0} from {s.HitsTaken} hits; blocked {s.Blocks} ({s.Parries} parries), {s.ThroughGuard} through the guard; "
                          + $"rolled {s.Rolls} ({s.RollMisses} swings missed); backed off {s.BackedOff}; knocked out {s.KnockedOut}; "
                          + $"health {s.HpStart:0} to {s.HpEnd:0} of {s.HpMax:0}; in the fight {s.Engaged:0} s");
                sb.Append($"\n    reacting: {(s.Reactions > 0 ? $"took on an enemy {s.ReactSum / s.Reactions:0.00} s after it went after someone (worst {s.ReactWorst:0.00} s, {s.Reactions} times)" : "no reactions timed")}; "
                          + $"decisions {s.Decisions} ({Ms(s.DecideTicks):0.0} ms in all, {(s.Decisions > 0 ? Ms(s.DecideTicks) / s.Decisions : 0):0.000} ms each)");
                if (s.Arrows > 0)
                    sb.Append($"\n    arrow aim: {s.Arrows} arrows, the game's direction {s.ArrowOffSum / s.Arrows:0.0} degrees from the aim on average, {s.ArrowsFixed} turned back to the aim");
                if (s.Doing.Count > 0) sb.Append($"\n    busy with: {DoingLine(s)}");
                if (s.Bow.Count > 0) sb.Append("\n    bow: ").Append(Join(s.Bow));
                if (s.Guard.Count > 0) sb.Append("\n    guard: ").Append(Join(s.Guard));
                if (!s_totals.TryGetValue(s.Name, out Stat t)) { t = new Stat { Name = s.Name }; s_totals[s.Name] = t; }
                t.Level = s.Level; t.Role = s.Role; t.Weapon = s.Weapon;
                t.Add(s);
            }
            sb.Append($"\n  you: dealt {f.You.Dealt:0} with {f.You.Hits} hits, {f.You.Kills} kills; took {f.You.Taken:0} from {f.You.HitsTaken} hits; health {f.You.HpStart:0} to {f.You.HpEnd:0}");
            sb.Append($"\n  villagers together: dealt {dealt:0} ({dealt / secs:0.0} a second), took {taken:0} ({taken / secs:0.0} a second)");
            s_youTotal.Add(f.You);
            Plugin.Log.LogInfo(sb.ToString());
            SwingTimes.Save(); // what was learned in the fight
            WriteCsv(f, secs);
        }

        private static string Join(Dictionary<string, int> d)
        {
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> kv in d) parts.Add($"{kv.Key} {kv.Value}");
            return string.Join("; ", parts.ToArray());
        }

        /// <summary>The status without its numbers, so "back in 3 s" and "back in 2 s" count as one.</summary>
        private static string Plain(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) if (!char.IsDigit(c)) sb.Append(c);
            string t = sb.ToString().Replace(" .", "").Replace("  ", " ").Trim();
            return t.Length > 90 ? t.Substring(0, 90) : t;
        }

        private static string DoingLine(Stat s)
        {
            float all = 0f;
            foreach (float x in s.Doing.Values) all += x;
            var top = new List<KeyValuePair<string, float>>(s.Doing);
            top.Sort((a, b) => b.Value.CompareTo(a.Value));
            var parts = new List<string>();
            for (int i = 0; i < top.Count && i < 4; i++) parts.Add($"{top[i].Key} {100f * top[i].Value / Mathf.Max(0.5f, all):0}%");
            return string.Join("; ", parts.ToArray());
        }

        /// <summary>Leaving the world: a fight still going is written as it stands.</summary>
        public static void ResetWorld()
        {
            try { if (s_now != null) End(); } catch { }
            s_now = null;
        }

        private static string EnemyLine(Fight f)
        {
            if (f.Enemies.Count == 0) return "none seen";
            var count = new Dictionary<string, int>();
            var killed = new Dictionary<string, int>();
            foreach (KeyValuePair<int, string> e in f.Enemies)
            {
                count[e.Value] = (count.TryGetValue(e.Value, out int n) ? n : 0) + 1;
                if (f.Killed.Contains(e.Key)) killed[e.Value] = (killed.TryGetValue(e.Value, out int k) ? k : 0) + 1;
            }
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> c in count)
                parts.Add($"{c.Key} x{c.Value}" + (killed.TryGetValue(c.Key, out int k) ? $" ({k} killed)" : ""));
            return string.Join(", ", parts.ToArray());
        }

        private static string CsvPath => Path.Combine(BepInEx.Paths.BepInExRootPath, "VillagersFightLog.csv");
        private const string Header = "date,fight,seconds,biome,version,performance_mode,villager,level,role,kit,dealt,taken,attacks,hits,kills,hits_taken,"
            + "blocks,parries,through_guard,rolls,roll_misses,backed_off,knocked_out,hp_start,hp_end,hp_max,engaged,reactions,react_avg,react_worst,"
            + "decisions,decide_ms,arrows,arrow_off_avg,arrows_fixed,you_dealt,you_taken,enemies,busy_with";

        private static void WriteCsv(Fight f, float secs)
        {
            try
            {
                if (File.Exists(CsvPath))
                {
                    // a file with other columns (an older test build): kept aside, so each file's columns match its header
                    string first = "";
                    using (var r = new StreamReader(CsvPath)) first = r.ReadLine() ?? "";
                    if (first != Header)
                    {
                        string old = CsvPath + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".old";
                        File.Move(CsvPath, old);
                    }
                }
                var sb = new StringBuilder();
                if (!File.Exists(CsvPath)) sb.Append(Header).Append('\n');
                CultureInfo inv = CultureInfo.InvariantCulture;
                string enemies = Csv(EnemyLine(f));
                foreach (Stat s in f.Villagers.Values)
                {
                    sb.Append(string.Join(",", new[]
                    {
                        f.At.ToString("yyyy-MM-dd HH:mm:ss", inv), f.No.ToString(inv), secs.ToString("0.0", inv), Csv(f.Biome), Plugin.PluginVersion, Perf.Now.ToString(),
                        Csv(s.Name), s.Level.ToString(inv), Csv(s.Role), Csv(s.Weapon),
                        s.Dealt.ToString("0", inv), s.Taken.ToString("0", inv), s.Attacks.ToString(inv), s.Hits.ToString(inv), s.Kills.ToString(inv),
                        s.HitsTaken.ToString(inv), s.Blocks.ToString(inv), s.Parries.ToString(inv), s.ThroughGuard.ToString(inv), s.Rolls.ToString(inv),
                        s.RollMisses.ToString(inv), s.BackedOff.ToString(inv), s.KnockedOut.ToString(inv), s.HpStart.ToString("0", inv), s.HpEnd.ToString("0", inv),
                        s.HpMax.ToString("0", inv), s.Engaged.ToString("0.0", inv),
                        s.Reactions.ToString(inv), (s.Reactions > 0 ? s.ReactSum / s.Reactions : 0f).ToString("0.00", inv), s.ReactWorst.ToString("0.00", inv),
                        s.Decisions.ToString(inv), Ms(s.DecideTicks).ToString("0.00", inv),
                        s.Arrows.ToString(inv), (s.Arrows > 0 ? s.ArrowOffSum / s.Arrows : 0f).ToString("0.0", inv), s.ArrowsFixed.ToString(inv),
                        f.You.Dealt.ToString("0", inv), f.You.Taken.ToString("0", inv), enemies, Csv(DoingLine(s)),
                    }));
                    sb.Append('\n');
                }
                File.AppendAllText(CsvPath, sb.ToString());
            }
            catch (Exception e) { VLog.Once("fightlog-csv", "Fight log: couldn't write " + CsvPath + ": " + e.Message); }
        }

        private static string Csv(string s)
        {
            s = s ?? "";
            return s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }

        /// <summary>The totals since the game started, one line per villager, for vlg_fightlog.</summary>
        public static string Totals()
        {
            float mins = Mathf.Max(1f / 60f, (Time.realtimeSinceStartup - s_since) / 60f);
            string cost = $"\n  all villagers this game runs: {s_allDecisions} combat decisions ({s_allDecisions / (mins * 60f):0.0} a second, "
                          + $"{Ms(s_allTicks):0} ms in all, {(s_allDecisions > 0 ? Ms(s_allTicks) / s_allDecisions : 0):0.000} ms each), {s_allSkips} skipped with no enemy near";
            if (s_count == 0) return "Fight log: no fights yet this game." + cost;
            var sb = new StringBuilder($"Fight log: {s_count} fights this game (each one is in the log; rows in {CsvPath})");
            foreach (Stat t in s_totals.Values)
            {
                float hitRate = t.Attacks > 0 ? 100f * t.Hits / t.Attacks : 0f;
                float guardRate = t.Blocks + t.HitsTaken > 0 ? 100f * t.Blocks / (t.Blocks + t.HitsTaken) : 0f;
                sb.Append($"\n  {t.Name} (level {t.Level} {t.Role}), {t.Fights} fights: dealt {t.Dealt:0}, took {t.Taken:0}; {t.Hits}/{t.Attacks} attacks hit ({hitRate:0}%); "
                          + $"{t.Kills} kills; blocked {t.Blocks} ({t.Parries} parries) of the {t.Blocks + t.HitsTaken} swings that reached them ({guardRate:0}%); "
                          + $"{t.ThroughGuard} through the guard; rolled {t.Rolls} ({t.RollMisses} missed them); backed off {t.BackedOff}; knocked out {t.KnockedOut}; "
                          + $"reacted in {(t.Reactions > 0 ? t.ReactSum / t.Reactions : 0f):0.00} s on average (worst {t.ReactWorst:0.00} s)"
                          + (t.Arrows > 0 ? $"; arrows {t.ArrowOffSum / t.Arrows:0.0} degrees off the aim on average, {t.ArrowsFixed} of {t.Arrows} turned back" : ""));
            }
            sb.Append($"\n  you: dealt {s_youTotal.Dealt:0}, took {s_youTotal.Taken:0}, {s_youTotal.Kills} kills");
            sb.Append(cost);
            return sb.ToString();
        }

        public static void Clear()
        {
            s_totals.Clear();
            s_youTotal.Dealt = s_youTotal.Taken = 0f;
            s_youTotal.Kills = s_youTotal.Hits = s_youTotal.HitsTaken = s_youTotal.Fights = 0;
            s_count = 0;
            s_now = null;
            s_allDecisions = s_allSkips = 0;
            s_allTicks = 0;
        }
    }

    internal class FightLogCommand : Jotunn.Entities.ConsoleCommand
    {
        public override string Name => "vlg_fightlog";
        public override string Help => "Test build: fight log totals since the game started; 'clear' starts the totals again.";

        public override void Run(string[] args)
        {
            string a = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            if (a == "clear") { FightLog.Clear(); Console.instance?.Print("Fight log totals cleared."); return; }
            string text = FightLog.Totals();
            Plugin.Log.LogInfo(text);
            if (Console.instance != null) foreach (string line in text.Split('\n')) Console.instance.Print(line);
        }
    }
#else
    /// <summary>The fight log is in test builds only (VILLAGERS_TEST); in a release these do nothing.</summary>
    internal static class FightLog
    {
        public static void Patch(Harmony h) { }
        public static void Tick() { }
        public static void ResetWorld() { }
        public static void BowStep(Villager v, string what) { }
        public static void GuardStep(Villager v, string what) { }
        internal static bool Active => false;
        public static void Rolled(Villager v) { }
        public static void RollMissed(Villager v) { }
        public static void Decided(Villager v, long ticks) { }
        public static void Skipped(Villager v) { }
        public static void Reaction(Villager v, Character enemy, float alertAt) { }
        public static void ArrowAimed(Villager v, float offDegrees, float coneDegrees, bool fixedIt) { }
    }
#endif
}
