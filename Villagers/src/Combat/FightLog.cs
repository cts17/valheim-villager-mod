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
    /// <summary>
    /// 0.124.3: the fight log, to measure how well your villagers fight before and after a change to their combat.
    ///
    /// A fight starts when one of your villagers run on this PC (following you, or within 40 m of you) takes on an enemy,
    /// hits or is hit, and ends 6 s after the last of them stops. For each villager it counts damage dealt and taken,
    /// attacks and hits, kills, hits taken, blocks and parries, hits that came through a raised guard, rolls and the
    /// swings they made miss, backing off and being knocked out, and health at the start and end; for you, the damage
    /// you dealt and took, for comparison. At the end of the fight a block goes to the BepInEx log and one row per
    /// villager to BepInEx/VillagersFightLog.csv, with the settings that matter (version, PerformanceMode, SmartCombat).
    /// villager_fightlog prints the totals since the game started. Costs a few counters per hit; nothing between fights.
    /// </summary>
    internal static class FightLog
    {
        internal class Stat
        {
            public string Name = "", Role = "", Weapon = "";
            public int Level;
            public float Dealt, Taken, HpStart, HpEnd, HpMax, Engaged;
            public int Attacks, Hits, Kills, HitsTaken, Blocks, Parries, ThroughGuard, Rolls, RollMisses, BackedOff, KnockedOut, Fights;
            public int DodgesAtStart;
            public bool WasBack, WasDown;
            public float SampleAt;
            public readonly Dictionary<string, int> Bow = new Dictionary<string, int>(); // 0.124.4: each step of the bow
            public readonly Dictionary<string, int> Guard = new Dictionary<string, int>(); // 0.124.4 test: swings seen, choices, why a hit got past the guard
            public readonly Dictionary<string, float> Doing = new Dictionary<string, float>(); // what they were busy with, seconds

            public void Add(Stat o)
            {
                Dealt += o.Dealt; Taken += o.Taken; Engaged += o.Engaged;
                Attacks += o.Attacks; Hits += o.Hits; Kills += o.Kills; HitsTaken += o.HitsTaken; Blocks += o.Blocks; Parries += o.Parries;
                ThroughGuard += o.ThroughGuard; Rolls += o.Rolls; RollMisses += o.RollMisses; BackedOff += o.BackedOff; KnockedOut += o.KnockedOut;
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

        public static bool On => VillagerConfig.FightLog != null && VillagerConfig.FightLog.Value;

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
            Plugin.Log.LogInfo($"Fight log: counting damage {(apply != null ? "yes" : "NO")}, blocks {(block != null ? "yes" : "NO")}, attacks {(start != null ? "yes" : "NO")}");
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
                    if (attacker != null && d > 0f && by == null && !(attacker is Player)) // 0.124.4 test: why the guard didn't take it
                    {
                        string why;
                        try { why = hurt.m_combat != null ? hurt.m_combat.GuardDownWhy(attacker, __0) : "no combat driver"; }
                        catch (Exception e) { why = "couldn't tell (" + e.GetType().Name + ")"; }
                        GuardStep(hurt, "hit: " + why);
                    }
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

        // 0 not ours, 1 guard up, 2 guard up in the parry moment, 3 guard down
        private static void BlockPrefix(Humanoid __instance, out int __state)
        {
            __state = 0;
            if (!On || __instance == null || __instance.IsPlayer() || s_now == null) return;
            Villager v = __instance.GetComponent<Villager>();
            if (v == null || !Tracked(v)) return;
            if (!__instance.IsBlocking()) { __state = 3; return; }
            ItemDrop.ItemData blocker = __instance.GetCurrentBlocker();
            bool parry = blocker != null && blocker.m_shared.m_timedBlockBonus > 1f && __instance.m_blockTimer != -1f && __instance.m_blockTimer < 0.25f;
            __state = parry ? 2 : 1;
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

        /// <summary>From DodgeGuard: a swing that missed because this villager was rolling.</summary>
        /// <summary>0.124.4: one step of a villager's bow (draw started, couldn't draw and why, shot, held), to see where it stops.</summary>
        public static void BowStep(Villager v, string what)
        {
            if (!On || s_now == null || v == null || !Tracked(v)) return;
            Stat s = Get(v);
            s.Bow[what] = (s.Bow.TryGetValue(what, out int n) ? n : 0) + 1;
        }

        /// <summary>0.124.4 test: one step of a villager's guard (a swing seen, what it chose, why a hit got past), to see why it rarely blocks.</summary>
        public static void GuardStep(Villager v, string what)
        {
            if (!On || s_now == null || v == null || !Tracked(v)) return;
            Stat s = Get(v);
            s.Guard[what] = (s.Guard.TryGetValue(what, out int n) ? n : 0) + 1;
        }

        public static void RollMissed(Villager v)
        {
            if (!On || s_now == null || v == null || !Tracked(v)) return;
            Get(v).RollMisses++;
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
                DodgesAtStart = v.m_combat != null ? v.m_combat.Dodges : 0,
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
                // what they were busy with, twice a second ("fighting the Boar", "getting its breath before drawing at Eikthyr")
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
                s.Rolls = Mathf.Max(0, v.m_combat.Dodges - s.DodgesAtStart);
                if (s.Role.Length == 0 || fighting) Kit(v, s);
            }
            if (s_now == null) return;
            if (any) s_now.Last = Time.time;
            else if (Time.time - s_now.Last > EndAfter) End();
        }

        private static void End()
        {
            Fight f = s_now;
            s_now = null;
            if (f == null || f.Villagers.Count == 0) return;
            Player me = Player.m_localPlayer;
            if (me != null && (me.GetHealth() > 0f || me.IsDead())) f.You.HpEnd = me.GetHealth(); // 0.124.4: leaving the game read 0
            float secs = Mathf.Max(0.1f, f.Last - f.Start);

            var sb = new StringBuilder();
            sb.Append($"Fight log #{f.No}: {secs:0.0} s at {f.At:HH:mm:ss}{(f.Biome.Length > 0 ? " in " + f.Biome : "")} (Villagers {Plugin.PluginVersion}, PerformanceMode {Perf.Now}, SmartCombat {(VillagerConfig.SmartCombat.Value ? "on" : "off")})");
            sb.Append($"\n  enemies: {EnemyLine(f)}");
            float dealt = 0f, taken = 0f;
            foreach (Stat s in f.Villagers.Values)
            {
                dealt += s.Dealt; taken += s.Taken;
                sb.Append($"\n  {s.Name} (level {s.Level} {s.Role}, {s.Weapon}): dealt {s.Dealt:0} with {s.Hits} hits from {s.Attacks} attacks, {s.Kills} kills; "
                          + $"took {s.Taken:0} from {s.HitsTaken} hits; blocked {s.Blocks} ({s.Parries} parries), {s.ThroughGuard} through the guard; "
                          + $"rolled {s.Rolls} ({s.RollMisses} swings missed); backed off {s.BackedOff}; knocked out {s.KnockedOut}; "
                          + $"health {s.HpStart:0} to {s.HpEnd:0} of {s.HpMax:0}; in the fight {s.Engaged:0} s");
                if (s.Doing.Count > 0) sb.Append($"\n    busy with: {DoingLine(s)}");
                if (s.Bow.Count > 0)
                {
                    var parts = new List<string>();
                    foreach (KeyValuePair<string, int> kv in s.Bow) parts.Add($"{kv.Key} {kv.Value}");
                    sb.Append("\n    bow: ").Append(string.Join("; ", parts.ToArray()));
                }
                if (s.Guard.Count > 0)
                {
                    var parts = new List<string>();
                    foreach (KeyValuePair<string, int> kv in s.Guard) parts.Add($"{kv.Key} {kv.Value}");
                    sb.Append("\n    guard: ").Append(string.Join("; ", parts.ToArray()));
                }
                if (!s_totals.TryGetValue(s.Name, out Stat t)) { t = new Stat { Name = s.Name }; s_totals[s.Name] = t; }
                t.Level = s.Level; t.Role = s.Role; t.Weapon = s.Weapon;
                t.Add(s);
            }
            sb.Append($"\n  you: dealt {f.You.Dealt:0} with {f.You.Hits} hits, {f.You.Kills} kills; took {f.You.Taken:0} from {f.You.HitsTaken} hits; health {f.You.HpStart:0} to {f.You.HpEnd:0}");
            sb.Append($"\n  villagers together: dealt {dealt:0} ({dealt / secs:0.0} a second), took {taken:0} ({taken / secs:0.0} a second)");
            s_youTotal.Add(f.You);
            Plugin.Log.LogInfo(sb.ToString());
            ReportFile.Append(sb.ToString()); // 0.124.4 test: kept across game starts
            SwingTimes.Save(); // 0.124.4: what was learned in the fight
            WriteCsv(f, secs);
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

        private static void WriteCsv(Fight f, float secs)
        {
            try
            {
                if (File.Exists(CsvPath))
                {
                    // a file from before a column was added: kept aside, so each file's columns match its header
                    string first = "";
                    using (var r = new StreamReader(CsvPath)) first = r.ReadLine() ?? "";
                    if (!first.EndsWith(",busy_with"))
                    {
                        string old = Path.Combine(BepInEx.Paths.BepInExRootPath, "VillagersFightLog-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");
                        File.Move(CsvPath, old);
                    }
                }
                bool fresh = !File.Exists(CsvPath);
                var sb = new StringBuilder();
                if (fresh)
                    sb.Append("date,fight,seconds,biome,version,performance_mode,smart_combat,villager,level,role,kit,dealt,taken,attacks,hits,kills,hits_taken,blocks,parries,through_guard,rolls,roll_misses,backed_off,knocked_out,hp_start,hp_end,hp_max,seconds_fighting,you_dealt,you_taken,enemies,busy_with\n");
                CultureInfo inv = CultureInfo.InvariantCulture;
                string enemies = Csv(EnemyLine(f));
                foreach (Stat s in f.Villagers.Values)
                {
                    sb.Append(string.Join(",", new[]
                    {
                        f.At.ToString("yyyy-MM-dd HH:mm:ss", inv), f.No.ToString(inv), secs.ToString("0.0", inv), Csv(f.Biome), Plugin.PluginVersion, Perf.Now.ToString(),
                        VillagerConfig.SmartCombat.Value ? "on" : "off", Csv(s.Name), s.Level.ToString(inv), Csv(s.Role), Csv(s.Weapon),
                        s.Dealt.ToString("0", inv), s.Taken.ToString("0", inv), s.Attacks.ToString(inv), s.Hits.ToString(inv), s.Kills.ToString(inv),
                        s.HitsTaken.ToString(inv), s.Blocks.ToString(inv), s.Parries.ToString(inv), s.ThroughGuard.ToString(inv), s.Rolls.ToString(inv),
                        s.RollMisses.ToString(inv), s.BackedOff.ToString(inv), s.KnockedOut.ToString(inv), s.HpStart.ToString("0", inv), s.HpEnd.ToString("0", inv),
                        s.HpMax.ToString("0", inv), s.Engaged.ToString("0.0", inv), f.You.Dealt.ToString("0", inv), f.You.Taken.ToString("0", inv), enemies, Csv(DoingLine(s)),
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

        /// <summary>The totals since the game started, one line per villager, for villager_fightlog.</summary>
        public static string Totals()
        {
            if (s_count == 0) return "Fight log: no fights yet this game" + (On ? "." : " (it's off: villager_fightlog on).");
            var sb = new StringBuilder($"Fight log: {s_count} fights this game (each one is in the log; rows in {CsvPath})");
            foreach (Stat t in s_totals.Values)
            {
                float hitRate = t.Attacks > 0 ? 100f * t.Hits / t.Attacks : 0f;
                float guardRate = t.Blocks + t.ThroughGuard + t.HitsTaken > 0 ? 100f * t.Blocks / (t.Blocks + t.HitsTaken) : 0f;
                sb.Append($"\n  {t.Name} (level {t.Level} {t.Role}), {t.Fights} fights: dealt {t.Dealt:0}, took {t.Taken:0}; {t.Hits}/{t.Attacks} attacks hit ({hitRate:0}%); "
                          + $"{t.Kills} kills; blocked {t.Blocks} ({t.Parries} parries) of the {t.Blocks + t.HitsTaken} swings that reached them ({guardRate:0}%); "
                          + $"{t.ThroughGuard} through the guard; rolled {t.Rolls} ({t.RollMisses} missed them); backed off {t.BackedOff}; knocked out {t.KnockedOut}");
            }
            sb.Append($"\n  you: dealt {s_youTotal.Dealt:0}, took {s_youTotal.Taken:0}, {s_youTotal.Kills} kills");
            return sb.ToString();
        }

        public static void Clear()
        {
            s_totals.Clear();
            s_youTotal.Dealt = s_youTotal.Taken = 0f;
            s_youTotal.Kills = s_youTotal.Hits = s_youTotal.HitsTaken = s_youTotal.Fights = 0;
            s_count = 0;
            s_now = null;
        }
    }

    internal class FightLogCommand : Jotunn.Entities.ConsoleCommand
    {
        public override string Name => "villager_fightlog";
        public override string Help => "Fight log totals since the game started; 'on' or 'off' turns the log on or off, 'clear' starts the totals again.";

        public override void Run(string[] args)
        {
            string a = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            if (a == "on" || a == "off")
            {
                VillagerConfig.FightLog.Value = a == "on";
                Console.instance?.Print($"Fight log {a}.");
                return;
            }
            if (a == "clear") { FightLog.Clear(); Console.instance?.Print("Fight log totals cleared."); return; }
            string text = FightLog.Totals();
            Plugin.Log.LogInfo(text);
            if (Console.instance != null) foreach (string line in text.Split('\n')) Console.instance.Print(line);
        }
    }
}
