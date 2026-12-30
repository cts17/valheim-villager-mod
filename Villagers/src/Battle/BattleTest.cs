using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Villagers
{
    /// <summary>
    /// vlg_battle: raiders against you, or against you and stand-ins for your side, up to 20 against 20, to see what a battle costs
    /// this PC. With the BattleTest setting off (as it is) the command only says how to turn it on, and nothing here runs.
    ///
    /// A run: a few seconds of calm to measure the frame rate without a battle, everyone is set down and dressed, then they go
    /// for each other. At the end the result goes to the console, the screen, the log and VillagersBattleTest.txt in the BepInEx
    /// folder, and everyone is taken away. The bodies are never saved, and your villagers, their gear and settlements
    /// have no part in it: it won't start near a settlement, or with your own people near unless you say "companions".
    /// </summary>
    internal static class BattleTest
    {
        private enum Phase { Calm, Spawn, Dress, Ready, Fight }

        private class Run
        {
            public BattleOrder Order;
            public BattleResult Result;
            public Phase Phase;
            public float At;               // when this phase began (Time.time)
            public float FirstHit = -1f, FightAt;
            public Vector3 Middle, Forward, Right;
            public readonly List<BattleKit> RaiderKits = new List<BattleKit>(), YourKits = new List<BattleKit>();
            public readonly List<Raider> Raiders = new List<Raider>();
            public readonly List<Villager> Yours = new List<Villager>();
            public readonly List<Vector3> RaiderSpots = new List<Vector3>(), YourSpots = new List<Vector3>();
            public int Level;
            public BiomeHire Gear;
            public float Health;
            public float LookAt;
            public Vector3 RaidersAt; public bool RaidersThere;
            public int RaidersUp, YoursUp;
            public double ProbeSum; public int ProbeFrames;
        }

        private const float SettleSeconds = 1.5f, CalmSeconds = 5f, DressSeconds = 1f, ReadySeconds = 2.5f;
        private const float FromSettlement = 80f, FromCompanions = 80f, TooFar = 110f;
        private const int PerFrame = 2; // bodies made in one frame

        private static Run s_run;
        private static int s_no;
        private static readonly List<BattleResult> s_results = new List<BattleResult>();
        private static float s_clearAt = -1f;

        // the frame before this one
        private static long s_frameAt;
        private static readonly double[] s_parts = new double[FrameLog.Parts];
        private static int s_collections;
        private static readonly FrameTiming[] s_timing = new FrameTiming[1];

        // the frame cap, as it was before the run
        private static bool s_uncapped;
        private static int s_vsync, s_target;

        /// <summary>For the stand-ins: the battle hasn't started yet.</summary>
        internal static bool Holding => s_run != null && s_run.Phase != Phase.Fight;

        /// <summary>Where the raiders are, for a stand-in with nobody in sight.</summary>
        internal static bool EnemyAt(out Vector3 at)
        {
            at = s_run != null ? s_run.RaidersAt : Vector3.zero;
            return s_run != null && s_run.Phase == Phase.Fight && s_run.RaidersThere;
        }

        /// <summary>The least share of a hit between Vikings that armor lets through, now.</summary>
        internal static float HitShare =>
            s_run != null && s_run.Order.OldArmor ? 0f : Mathf.Clamp01(VillagerConfig.VikingHitShare.Value / 100f);

        private static void Say(string line)
        {
            if (global::Console.instance != null) global::Console.instance.Print(line);
        }

        // ---------- the command ----------

        internal static void Command(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) { Say("Only in a world."); return; }
            if (!(ZNet.instance.IsServer() || SynchronizationManager.Instance.PlayerIsAdmin)) { Say("Only admins can start a battle test."); return; }
            string first = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            if (first == "clear" || first == "stop") // also with the setting off again
            {
                if (s_run != null) Finish("stopped");
                Say(RemoveAll() > 0 ? "Everyone from the battle test is gone." : "Nobody from a battle test is here.");
                HidePanel();
                return;
            }
            if (first == "results")
            {
                if (s_results.Count == 0) Say("No battles yet since the game started.");
                foreach (BattleResult r in s_results) Say(BattleReport.Short(r));
                return;
            }
            if (!VillagerConfig.BattleTest.Value)
            {
                Say("The battle test is off. Turn on BattleTest (07 - Combat) in the Villagers settings first, and back up your world.");
                return;
            }
            if (first.Length == 0) { Say(BattleRules.Usage); return; }
            if (s_run != null) { Say("A battle is going on. vlg_battle clear stops it."); return; }
            BattleOrder o = BattleRules.Parse(args, HiringConfig.Ids);
            if (o.Error != null) { Say(o.Error); Say(BattleRules.Usage); return; }
            string no = Prepare(p, o, out Run run);
            if (no != null) { Say(no); return; }

            RemoveAll();
            s_clearAt = -1f;
            BattleGear.Forget();
            BattleProbe.Start(run.Result.NotMeasured);
            Uncap(run.Result);
            s_frameAt = 0L;
            run.At = Time.time;
            s_run = run;
            Say($"Battle test {run.Result.No}: {o.Raiders} raiders against {(o.Yours > 0 ? $"{o.Yours} of yours ({o.Brains})" : "you alone")}. First {CalmSeconds:0} seconds of calm to measure. Close the console and stay near.");
        }

        /// <summary>Whether it can be done here, and the plan for it. Returns why not, or null.</summary>
        private static string Prepare(Player p, BattleOrder o, out Run run)
        {
            run = null;
            Vector3 me = p.transform.position;
            if (me.y > FollowerCatchUp.InteriorHeight) return "Not in here: go out into the open.";
            if (PlayerDown.Me || p.IsDead()) return "Not while you're down.";
            foreach (SettlementBanner b in SettlementBanner.All)
                if (b && Vector3.Distance(b.transform.position, me) < b.Range + FromSettlement)
                    return $"Too close to a settlement: go at least {b.Range + FromSettlement:0} m from its stone, so nobody there joins in.";
            int near = Villager.Instances.Count(v => v && v.IsValid && !v.IsTestFighter && v.CurrentMode != Villager.Mode.Wild
                                                     && Vector3.Distance(v.transform.position, me) < FromCompanions);
            if (near > 0 && !o.Companions)
                return $"{near} of your own people {(near == 1 ? "is" : "are")} near. They'd fight along, wear out their gear and could go down. Leave them at home, or add the word companions if you want them in it.";

            var r = new Run { Order = o };
            int tier = o.Gear.Length > 0 ? Array.IndexOf(HiringConfig.Ids, o.Gear) : HiringConfig.TierAt(me);
            r.Gear = HiringConfig.Current.Tier(tier);
            r.Level = Mathf.Clamp((r.Gear.LevelMin + r.Gear.LevelMax + 1) / 2, 1, Leveling.MaxLevel);
            r.Health = BattleGear.Health(r.Gear.Food);
            r.Forward = p.transform.forward;
            r.Forward.y = 0f;
            r.Forward = r.Forward.sqrMagnitude > 0.01f ? r.Forward.normalized : Vector3.forward;
            r.Right = Vector3.Cross(Vector3.up, r.Forward);

            Vector3 yours = me + r.Forward * 6f;                          // your side stands in front of you
            Vector3 theirs = (o.Yours > 0 ? yours : me) + r.Forward * o.Distance;
            r.Middle = (yours + theirs) * 0.5f;
            if (!Line(r.RaiderSpots, theirs, r.Forward, r.Right, o.Raiders, me.y) || !Line(r.YourSpots, yours, -r.Forward, r.Right, o.Yours, me.y))
                return "Not enough dry, level ground ahead of you. Face an open field, like a meadow, and try again.";
            for (int i = 0; i < o.Raiders; i++) r.RaiderKits.Add(Kit(r.Gear, i, BattleRules.IsArcher(i, o.Raiders, o.RaiderArchers)));
            for (int i = 0; i < o.Yours; i++) r.YourKits.Add(Kit(r.Gear, i, BattleRules.IsArcher(i, o.Yours, o.YourArchers)));

            r.Result = new BattleResult
            {
                No = ++s_no, Order = o, Version = Plugin.PluginVersion, Gear = HiringConfig.Names[tier], Mode = Perf.Now.ToString(),
                HitShare = o.OldArmor ? 0f : Mathf.Clamp01(VillagerConfig.VikingHitShare.Value / 100f)
            };
            run = r;
            return null;
        }

        private static BattleKit Kit(BiomeHire b, int i, bool archer) => BattleRules.Kit(i, archer, b.Weapons, b.Armor, b.Extras, b.Loadouts);

        /// <summary>Spots on the ground for a side, its rows going back along 'back'. False when over a quarter of them are in water or up a cliff.</summary>
        private static bool Line(List<Vector3> into, Vector3 front, Vector3 back, Vector3 right, int side, float level)
        {
            if (side <= 0) return true;
            var bad = new List<int>();
            for (int i = 0; i < side; i++)
            {
                BattleRules.Spot(i, side, out float across, out float behind);
                Vector3 at = front + right * across + back * behind;
                float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
                bool ok = ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(at, out at.y) && at.y > water + 0.2f && Mathf.Abs(at.y - level) < 12f;
                if (!ok) bad.Add(i);
                into.Add(at + Vector3.up * 0.3f);
            }
            if (bad.Count * 4 > side) return false;
            foreach (int i in bad) // beside someone with better ground
            {
                int good = Enumerable.Range(0, side).First(k => !bad.Contains(k));
                into[i] = into[good] + back * (1f + 0.5f * bad.IndexOf(i));
            }
            return true;
        }

        // ---------- the run ----------

        /// <summary>Every frame, from the plugin.</summary>
        internal static void Tick()
        {
            if (s_run == null)
            {
                if (s_clearAt > 0f && Time.time >= s_clearAt) { s_clearAt = -1f; RemoveAll(); }
                if (s_panel != null) PanelTick();
                return;
            }
            Run r = s_run;
            try
            {
                Measure(r);
                Step(r);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Battle test: stopped by an error: {e}");
                Finish("stopped by an error (in the log)");
            }
        }

        private static void Step(Run r)
        {
            float since = Time.time - r.At;
            Player p = Player.m_localPlayer;
            if (p == null) { Finish("you left"); return; }
            switch (r.Phase)
            {
                case Phase.Calm:
                    Panel($"Battle test {r.Result.No}", "Measuring the calm before it...", 5f);
                    if (since > SettleSeconds + CalmSeconds) Next(r, Phase.Spawn);
                    return;

                case Phase.Spawn:
                    for (int n = 0; n < PerFrame; n++)
                    {
                        if (r.Raiders.Count < r.Order.Raiders) SpawnRaider(r);
                        else if (r.Yours.Count < r.Order.Yours) SpawnFighter(r);
                        else { Next(r, Phase.Dress); return; }
                    }
                    return;

                case Phase.Dress: // their bodies have started by now
                    if (since < DressSeconds) return;
                    float hit = BattleRules.RaiderHit(Leveling.On ? r.Level * VillagerConfig.SkillPerLevel.Value / 100f : 0.5f);
                    for (int i = 0; i < r.Raiders.Count; i++) if (r.Raiders[i]) r.Raiders[i].Dress(r.RaiderKits[i], hit, r.Health);
                    Next(r, Phase.Ready);
                    return;

                case Phase.Ready: // yours are eating
                    Panel($"Battle test {r.Result.No}", "Everyone is getting ready...", 5f);
                    if (since < ReadySeconds) return;
                    foreach (Villager v in r.Yours) if (v && v.IsValid) v.m_humanoid.SetHealth(v.m_humanoid.GetMaxHealth());
                    foreach (Raider x in r.Raiders) if (x && x.Up) x.Go(r.Order.Yours > 0 ? r.YourSpots[0] : p.transform.position);
                    foreach (Villager v in r.Yours)
                        if (v && v.IsValid && !v.TestFullBrain) { v.m_ai.SetPatrolPoint(r.RaiderSpots[0]); v.m_ai.m_randomMoveRange = 6f; v.m_ai.m_randomMoveInterval = 2f; }
                    r.FightAt = Time.time;
                    Next(r, Phase.Fight);
                    Look(r);
                    return;

                case Phase.Fight:
                    if (Time.time >= r.LookAt) { r.LookAt = Time.time + 0.25f; Look(r); }
                    if (Vector3.Distance(p.transform.position, r.Middle) > TooFar) { Finish("you went too far away"); return; }
                    float hitFor = r.FirstHit < 0f ? -1f : Time.time - r.FirstHit;
                    string over = BattleRules.Over(r.RaidersUp, r.YoursUp, r.Order.Yours, PlayerDown.Me || p.IsDead(), Time.time - r.FightAt, hitFor);
                    if (over != null) Finish(over);
                    return;
            }
        }

        private static void Next(Run r, Phase phase) { r.Phase = phase; r.At = Time.time; }

        private static GameObject Make(string prefab, Vector3 at, Vector3 facing)
        {
            GameObject go = ZNetScene.instance.GetPrefab(prefab);
            if (go == null) throw new Exception($"the game has no {prefab}: see the log from when it started");
            return Object.Instantiate(go, at, Quaternion.LookRotation(facing));
        }

        private static void SpawnRaider(Run r)
        {
            GameObject go = Make(BattleBodies.RaiderName, r.RaiderSpots[r.Raiders.Count], -r.Forward);
            r.Raiders.Add(go.GetComponent<Raider>());
        }

        private static void SpawnFighter(Run r)
        {
            int i = r.Yours.Count;
            Villager v = Make(BattleBodies.FighterName, r.YourSpots[i], r.Forward).GetComponent<Villager>();
            v.Zdo.Set(BattleBodies.K_FullBrain, BattleRules.IsFull(i, r.Order.Yours, r.Order.Full) ? 1 : 0); // all of it before their first-time setup
            v.BattleKit = r.YourKits[i];
            v.BattleLevel = r.Level;
            v.BattleFood = r.Gear.Food;
            r.Yours.Add(v);
        }

        /// <summary>Four times a second: who stands, where the raiders are, and whether they fight or just crowd.</summary>
        private static void Look(Run r)
        {
            float now = Time.time;
            r.RaidersUp = r.YoursUp = 0;
            Vector3 sum = Vector3.zero;
            foreach (Raider x in r.Raiders)
            {
                if (!x || !x.Up) continue;
                r.RaidersUp++;
                sum += x.transform.position;
                Character foe = x.Ai.m_targetCreature;
                float d = foe != null ? Vector3.Distance(foe.transform.position, x.transform.position) : float.MaxValue;
                bool swings = x.H.InAttack();
                if (swings && !x.Swinging)
                {
                    x.LastSwing = now;
                    if (!x.Archer) r.Result.RaiderSwings++;
                    else if (foe != null) { r.Result.RaiderShots++; r.Result.ShotDistance += d; }
                }
                x.Swinging = swings;
                if (x.Archer) continue;
                if (d > 4f) { x.BesideSince = -1f; continue; }
                if (x.BesideSince < 0f) x.BesideSince = now;
                r.Result.IdleLooks++;
                if (now - Mathf.Max(x.BesideSince, x.LastSwing) > 4f) r.Result.IdleShare += 1.0;
            }
            r.RaidersThere = r.RaidersUp > 0;
            if (r.RaidersThere) r.RaidersAt = sum / r.RaidersUp;
            foreach (Villager v in r.Yours)
            {
                if (!v || !v.IsValid || v.m_humanoid.IsDead()) continue;
                r.YoursUp++;
                v.FitForGameAi();
            }
            FrameLog f = BattleReport.Measured(r.Result);
            Panel($"Battle test {r.Result.No}", $"Raiders {r.RaidersUp} of {r.Order.Raiders}" + (r.Order.Yours > 0 ? $"   Yours {r.YoursUp} of {r.Order.Yours}" : "")
                + (f.Frames > 30 ? $"\n{f.Fps:0} frames a second so far, {r.Result.Calm.Fps:0} before it" : ""), 5f);
        }

        // ---------- what the hits tell (from DamagePath and VillagerArmor, only with raiders about) ----------

        internal static void NoteHit(Character target, HitData hit)
        {
            Run r = s_run;
            if (r == null || r.Phase != Phase.Fight || hit.GetTotalDamage() <= 0f) return;
            Character by = hit.GetAttacker();
            if (by == null) return;
            bool theirs = Raider.Is(by), onThem = Raider.Is(target);
            if (theirs == onThem) return;
            if (r.FirstHit < 0f) r.FirstHit = Time.time;
            if (onThem) r.Result.YourHits++;
            else if (hit.m_ranged) r.Result.RaiderShotHits++;
            else r.Result.RaiderHits++;
        }

        internal static void NoteArmor(float before, float after, bool held)
        {
            Run r = s_run;
            if (r == null || r.Phase != Phase.Fight || before <= 0f) return;
            r.Result.ArmorHits++;
            r.Result.ArmorBefore += before;
            r.Result.ArmorAfter += after;
            if (held) r.Result.ArmorHeld++;
        }

        // ---------- measuring ----------

        private static void Measure(Run r)
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            long before = s_frameAt;
            s_frameAt = now;
            BattleProbe.Take(s_parts, out double own);
            int collections = GC.CollectionCount(0);
            int cleaned = collections - s_collections;
            s_collections = collections;
            double gpu = GpuMs();
            if (before == 0L || Time.timeScale <= 0f) return; // the first frame, or the game is paused
            float ms = (float)((now - before) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);

            if (r.Phase == Phase.Calm)
            {
                if (Time.time - r.At > SettleSeconds) Note(r.Result.Calm, ms, gpu, cleaned);
                return;
            }
            if (r.Phase != Phase.Fight || r.At == Time.time) return;
            r.ProbeSum += own;
            r.ProbeFrames++;
            Note(r.Result.All, ms, gpu, cleaned);
            if (BattleRules.FullFight(r.RaidersUp, r.Order.Raiders, r.YoursUp, r.Order.Yours, r.FirstHit < 0f ? -1f : Time.time - r.FirstHit))
                Note(r.Result.Full, ms, gpu, cleaned);
        }

        private static void Note(FrameLog log, float ms, double gpu, int cleaned)
        {
            log.Add(ms, s_parts);
            log.Collections += cleaned;
            if (gpu > 0.0) { log.GpuMs += gpu; log.GpuFrames++; }
        }

        /// <summary>The graphics card's time for a frame a few back, or 0 when the game doesn't keep it.</summary>
        private static double GpuMs()
        {
            try
            {
                FrameTimingManager.CaptureFrameTimings();
                return FrameTimingManager.GetLatestTimings(1, s_timing) > 0 ? s_timing[0].gpuFrameTime : 0.0;
            }
            catch { return 0.0; }
        }

        /// <summary>
        /// While it measures, no vertical sync and no frame limit: capped at 60, a battle that costs twice as much would look the same.
        /// Neither is saved to the game's settings, and both are put back at the end.
        /// </summary>
        private static void Uncap(BattleResult result)
        {
            if (!s_uncapped)
            {
                s_vsync = QualitySettings.vSyncCount;
                s_target = Application.targetFrameRate;
                s_uncapped = true;
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            if (QualitySettings.vSyncCount != 0) result.Cap = "vertical sync stayed on, so the frame rates are capped";
        }

        private static void Recap()
        {
            if (!s_uncapped) return;
            s_uncapped = false;
            QualitySettings.vSyncCount = s_vsync;
            Application.targetFrameRate = s_target;
        }

        // ---------- the end ----------

        private static void Finish(string how)
        {
            Run r = s_run;
            if (r == null) return;
            s_run = null; // first, so nothing below can end it twice
            if (r.Result.Cap.Length == 0 && (QualitySettings.vSyncCount != 0 || Application.targetFrameRate > 0))
                r.Result.Cap = "something put a frame limit back on during the battle, so the frame rates may be capped";
            BattleProbe.Stop();
            Recap();
            s_clearAt = Time.time + 6f; // whoever is left
            foreach (Raider x in r.Raiders) if (x && x.Up) x.Rest();
            r.Result.End = how;
            r.Result.Seconds = r.FightAt > 0f ? Time.time - r.FightAt : 0f;
            r.Result.RaidersUp = r.RaidersUp;
            r.Result.YoursUp = r.YoursUp;
            r.Result.ProbeMs = r.ProbeFrames > 0 ? r.ProbeSum / r.ProbeFrames : 0.0;
            if (r.Phase != Phase.Fight) { Say($"Battle test {r.Result.No}: {how} before it began."); HidePanel(); return; }
            s_results.Add(r.Result);
            List<string> lines = BattleReport.Lines(r.Result);
            foreach (string l in lines) Say(l);
            string text = string.Join("\n", lines);
            Plugin.Log.LogInfo("Battle test result\n" + text);
            try
            {
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm}\n{text}\n\n");
                Say("Also in " + FilePath);
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Battle test: couldn't write {FilePath}: {e.Message}"); }
            Panel($"Battle test {r.Result.No}: {how}", BattleReport.Short(r.Result) + "\nAll of it is in the console (F5).", 45f);
        }

        private static string FilePath => Path.Combine(BepInEx.Paths.BepInExRootPath, "VillagersBattleTest.txt");

        /// <summary>Takes away every raider and stand-in loaded here, from this run or another.</summary>
        private static int RemoveAll()
        {
            int n = 0;
            foreach (Raider x in Raider.All.ToArray()) if (x) { BattleBodies.Remove(x.gameObject); n++; }
            foreach (Villager v in Villager.Instances.ToArray()) if (v && v.IsTestFighter) { BattleBodies.Remove(v.gameObject); n++; }
            return n;
        }

        /// <summary>Leaving a world (see WorldReset). Nothing of it was saved, so there's nothing to clean up in the world.</summary>
        internal static void ResetWorld()
        {
            s_run = null;
            BattleProbe.Stop();
            Recap();
            BattleGear.Forget();
            s_clearAt = -1f;
            if (s_panel != null) Object.Destroy(s_panel);
            s_panel = null;
        }

        // ---------- on screen ----------

        private static GameObject s_panel;
        private static Text s_head, s_body;
        private static float s_panelUntil;

        private static void Panel(string head, string body, float seconds)
        {
            Transform root = UiKit.Root;
            if (root == null) return;
            if (s_panel == null)
            {
                s_panel = UiKit.Box(root, new Color(0.07f, 0.05f, 0.035f, 0.88f));
                s_panel.name = "VLG_BattleTest";
                RectTransform rt = UiKit.Place(s_panel, 0f, 0f, 560f, 110f);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -90f);
                s_head = UiKit.Heading(s_panel.transform, "", 16f, 8f, 528f);
                s_body = UiKit.Label(s_panel.transform, "", 16f, 40f, 528f, 66f, UiKit.SizeSmall);
            }
            if (!s_panel.activeSelf) s_panel.SetActive(true);
            if (s_head.text != head) s_head.text = head;
            if (s_body.text != body) s_body.text = body;
            s_panelUntil = Time.time + seconds;
        }

        private static void PanelTick()
        {
            if (s_panel.activeSelf && Time.time > s_panelUntil) s_panel.SetActive(false);
        }

        private static void HidePanel()
        {
            if (s_panel != null) s_panel.SetActive(false);
        }
    }

    /// <summary>The battle test (admin, and only with the BattleTest setting on).</summary>
    internal class BattleTestCommand : ConsoleCommand
    {
        public override string Name => "vlg_battle";
        public override string Help => "Raiders against you and stand-ins for your side, to measure a battle (admin, needs the BattleTest setting). " + BattleRules.Usage;
        public override void Run(string[] args) => BattleTest.Command(args);
        public override List<string> CommandOptionList() =>
            new List<string> { "clear", "results", "full", "simple", "mix", "mix6", "archers=", "gear=", "far=", "armor=old", "companions" };
    }
}
