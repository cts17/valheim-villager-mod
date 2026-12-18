using System.Linq;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    internal class SpawnVillagerCommand : ConsoleCommand
    {
        public override string Name => "vlg_spawn";
        public override string Help => "Spawns wandering villagers in front of you (admin). Usage: vlg_spawn [count]";

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            if (!(ZNet.instance.IsServer() || SynchronizationManager.Instance.PlayerIsAdmin))
            {
                global::Console.instance.Print("Only admins can spawn villagers.");
                return;
            }
            int count = 1;
            if (args.Length > 0) int.TryParse(args[0], out count);
            GameObject prefab = ZNetScene.instance.GetPrefab(VillagerPrefab.PrefabName);
            for (int i = 0; i < Mathf.Clamp(count, 1, 10); i++)
            {
                Vector3 pos = p.transform.position + p.transform.forward * 3f + Random.insideUnitSphere * 1.5f;
                pos.y = p.transform.position.y + 0.5f;
                Object.Instantiate(prefab, pos, Quaternion.identity);
            }
        }
    }

    internal class DebugVillagersCommand : ConsoleCommand
    {
        public override string Name => "vlg_debug";
        public override string Help => "Prints what the villagers within 15 m are doing and why, to the console and the log.";

        private static string SettlementLine(Villager v)
        {
            if (v.CurrentMode != Villager.Mode.Work || !v.HasHome) return "not working at one";
            Settlement s = Settlement.For(v.Center, v.Radius);
            var roles = s.Signs.Where(x => x).GroupBy(x => x.CurrentRole).Select(g => $"{g.Count()} {g.Key}");
            return $"{s.Pieces.Count} pieces, {s.Chests().Count} usable chests of {s.AllChests.Count}, " +
                   $"signs: {(s.HasSigns ? string.Join(", ", roles) + (s.HasWorkSigns ? "" : " (homes only, so every other chest counts)") : "none (every chest counts)")}, listed {s.Refreshes} times (piece kinds worked out {PieceInfo.Made}, reused {PieceInfo.Reused}); map: {s.Map.Text}";
        }

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            var near = Villager.Instances.Where(v => v && v.IsValid && Vector3.Distance(v.transform.position, p.transform.position) < 15f).ToList();
            string self = $"This PC runs villagers: {(Ownership.WillingHere ? "yes" : "no")} (RunVillagersOnThisPC). Window layer: {UiKit.LayerText}. Windows: {UiKit.WindowText}.";
            SettlementBanner here = SettlementBanner.FindCovering(p.transform.position); // 0.69.0
            if (here != null)
                self += Newcomers.Ready(here.transform.position, out string why, out _) ? " Newcomers: this settlement would take a stranger today."
                    : $" Newcomers: not yet ({why}).";
            global::Console.instance.Print(self);
            Plugin.Log.LogInfo("[vlg_debug] " + self);
            if (near.Count == 0) { global::Console.instance.Print("No villagers within 15 m."); return; }
            foreach (Villager v in near)
            {
                Character target = v.m_ai.GetTargetCreature();
                SettlementBanner banner = v.HasHome ? SettlementBanner.FindAtHome(v.HomePos) : null;
                string line =
                    $"{v.VName}: {v.CurrentMode}, {Villager.JobName(v.ActiveJob)}, status '{v.Status}'. " +
                    $"{(Leveling.On ? $"{Leveling.Label(v, true)}, skill {Leveling.Skill(v):0} in everything. " : "Levels off. ")}" +
                    $"Run by: {v.RunnerLabel} because {v.RunnerWhy}; runner changed {v.m_ownerChanges} times since it loaded here. Home: {(v.HasHome ? v.HomePos.ToString() : "none")}, banner there: {banner != null}. " +
                    $"Fighting: {(target ? target.m_name : "no")}, alerted: {v.m_ai.IsAlerted()}. " +
                    $"Food: {v.m_food.Describe()}, hungry: {v.m_food.IsHungry}. " +
                    $"Pack: {v.PackLabel}. " +
                    $"Brain: {v.m_brain.ActiveName} ({v.m_brain.Thinks} decisions, {v.m_brain.LayerRuns} work runs, idle {v.m_brain.IdleSleeps} times{(v.m_brain.Far ? ", far from players: thinks every 2 s, game AI fights" : "")}). Mover: {v.m_mover.State}, stuck {v.m_mover.StuckEvents} times, " +
                    $"teleported {v.m_mover.Teleports} times, ways that stopped on another floor {v.m_mover.ShortRoutes}, settlement-map ways {v.m_mover.MapRoutes} ({v.m_mover.PathRoutes} keeping to paths), path speed x{v.PathSpeed:0.00}, ladders climbed {v.m_mover.LadderClimbs}, stopped at ledges {v.m_mover.LedgeStops}, safe drops {v.m_mover.SafeDrops}, doorways lined up {v.m_mover.DoorLineups}, doors held open {v.m_mover.OpenDoors}. " +
                    $"Village path searches: {PathBudget.Searches} made, {PathBudget.Hits} reused ({PathBudget.Remembered} known impossible), {PathBudget.Waits} waited a frame. " +
                    $"Shared scans: {Scan.SharedHits} reused, {Scan.SharedMisses} made; work lists: {Scan.ListsReused} reused, {Scan.ListsSorted} sorted; work boards: {Scan.BoardsUsed} reused, {Scan.BoardsBuilt} built. " +
                    $"Walking map: {NavLinks.Stairs} stairs and {NavLinks.Ladders} ladders joined, {NavLinks.TilesRefreshed} pieces of it rebuilt after building (stair shapes reused {NavLinks.ShapesUsed}, measured {NavLinks.ShapesMeasured}). " +
                    $"Links found again after a world load: {ZdoLinks.Relinked} (not found {ZdoLinks.Missed}; answered from memory {ZdoLinks.CacheHits}). Errors caught: {UpdateGuard.Caught}; deaths turned into knock-outs: {DeathNet.Caught}. " +
                    $"Walking map: {(VillagerNavMesh.Ready && VillagerConfig.VillagerNavMesh.Value ? $"villagers' own, {VillagerNavMesh.TilesBuilt} tiles built, {VillagerNavMesh.DoorsLeftOut} door parts left out" : "the game's")}. " +
                    $"Jobs: {v.m_scheduler.Describe()}. Idle: {(v.IdleSince < 0f ? "no" : $"{UnityEngine.Time.time - v.IdleSince:0} s")}. " +
                    $"Claim: {Claims.Describe(v)}. Area searches: {SearchBudget.Granted} made, {SearchBudget.Deferred} waited a frame; " +
                    $"shared scans reused {Scan.CacheHits} times, fresh {Scan.CacheMisses}; claims kept others off {Claims.Blocked} times. " +
                    $"Settlement: {SettlementLine(v)}. " +
                    $"Catch-up: {(banner != null ? (CatchUp.Summary(banner.GetComponent<ZNetView>()) is string cu && cu.Length > 0 ? cu : "none yet") : "-")}. " +
                    $"Kept running while nobody is near (0.74.0): {(banner != null && KeepLoaded.IsOff(banner) ? "off for this settlement" : KeepLoaded.Describe())}. " +
                    Expedition.Describe() + ". " +
                    $"Home: {Houses.HomeLine(v)}. Day: {Routine.DayFraction():0.00} ({Routine.PhaseOf(v)}), heavy rain: {Routine.HeavyRain()}. " +
                    $"Stamina: {v.m_food.DescribeStamina()}. " +
                    $"Combat (phase 6): {(VillagerConfig.SmartCombat.Value ? v.m_combat.Describe() : "game AI")}, enemies in the shared list {Threats.Count}, " +
                    $"down: {(v.IsDown ? $"yes, {KnockOut.SecondsLeft(v):0} s left" : "no")}, raid alarm: {RaidAlarm.Describe(v.Center, v.Radius)}, " +
                    $"formation: {(v.CurrentMode == Villager.Mode.Follow ? Formation.Name(Formation.Current(v.OwnerId)) : "-")} (wheel: {Formation.Choices[Orders.Form(v)]}), " +
                    $"routes (phase 10): {(banner != null ? RouteMemory.Describe(banner) : "-")}, this villager walked {v.m_mover.RememberedTrips} remembered routes, " +
                    $"all villagers: {RouteMemory.Hits} trips on remembered routes, {RouteMemory.Saved} routes learned, {RouteMemory.Dropped} dropped, {RouteMemory.RoadHits} trips on roads, {RouteMemory.Detours} detours round trouble spots; " +
                    $"orders (phases 8 and 9): stance {Stances.Name(Stances.Of(v))}, attack {(Orders.AttackTarget(v) is Character at ? at.m_name : "none")}, called {Orders.GatherActive(v, out _)}, " +
                    $"patrol: {(Patrol.HasRoute(v) ? Patrol.Points(v).Count + " points" : "none")}, shift: {Patrol.ShiftName(Patrol.ShiftOf(v))}; " +
                    $"hunting and fishing (0.19.0, all villagers on this PC): {HunterJob.Kills} kills, {FisherJob.Casts} casts, {FisherJob.Catches} fish; animal keepers put down {KeeperJob.Fed} food; brewers tapped {BrewerJob.Tapped} and filled {BrewerJob.Filled} fermenters";
                global::Console.instance.Print(line);
                Plugin.Log.LogInfo("[vlg_debug] " + line);
            }
        }
    }

    /// <summary>Phase 10: what the settlement you stand in remembers, or "vlg_routes clear" to forget it.</summary>
    internal class RoutesCommand : ConsoleCommand
    {
        public override string Name => "vlg_routes";
        public override string Help => "Shows the routes and trouble spots the settlement you stand in remembers. vlg_routes clear forgets them.";

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            SettlementBanner b = SettlementBanner.FindCovering(p.transform.position);
            if (b == null) { global::Console.instance.Print("Stand inside a settlement stone's area."); return; }
            if (args.Length > 0 && args[0] == "clear")
            {
                RouteMemory.Clear(b);
                global::Console.instance.Print("Forgot this settlement's routes and trouble spots.");
                return;
            }
            global::Console.instance.Print("Routes: " + RouteMemory.Describe(b));
            foreach (string t in RouteMemory.TroubleLines(b, 10)) global::Console.instance.Print("Trouble spot: " + t);
        }
    }

    /// <summary>0.20.0: sets the level of the nearest villager (admin), for testing.</summary>
    internal class LevelVillagerCommand : ConsoleCommand
    {
        public override string Name => "vlg_level";
        public override string Help => "Sets the level (1 to 20) of the villager you look at, else the nearest within 15 m (admin). Usage: vlg_level 13";

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            if (!(ZNet.instance.IsServer() || SynchronizationManager.Instance.PlayerIsAdmin))
            {
                global::Console.instance.Print("Only admins can set villagers' levels.");
                return;
            }
            if (args.Length < 1 || !int.TryParse(args[0], out int level)) { global::Console.instance.Print(Help); return; }
            // 0.126.0: the villager you look at, else the nearest within 15 m
            Villager v = Villager.FromHover(p) ?? Villager.Instances.Where(x => x && x.IsValid && Vector3.Distance(x.transform.position, p.transform.position) < 15f)
                .OrderBy(x => Vector3.Distance(x.transform.position, p.transform.position)).FirstOrDefault();
            if (v == null) { global::Console.instance.Print("No villager within 15 m."); return; }
            level = Mathf.Clamp(level, 1, Leveling.MaxLevel);
            v.m_nview.InvokeRPC("VLG_SetLevel", level);
            global::Console.instance.Print($"{v.VName} is now level {level} (skill {Mathf.Min(100f, level * VillagerConfig.SkillPerLevel.Value):0}).");
        }
    }

    /// <summary>0.126.0: experience per in-game day of the villagers this game runs, to tune the rates.</summary>
    internal class XpRateCommand : ConsoleCommand
    {
        public override string Name => "vlg_xprate";
        public override string Help => "Experience per in-game day of each villager your game runs, since it first saw them learn; vlg_xprate reset starts counting again.";

        public override void Run(string[] args)
        {
            if (args.Length > 0 && args[0] == "reset") { Leveling.ResetRates(); global::Console.instance.Print("Counting experience from now."); return; }
            int shown = 0;
            foreach (Villager v in Villager.Instances.Where(x => x && x.IsValid && x.IsRunHere).OrderBy(x => x.VName))
            {
                int l = Leveling.Level(v);
                string kind = Leveling.IsCompanion(v) ? "companion" : v.CurrentMode == Villager.Mode.Work ? Villager.JobName(v.Job) : "idle";
                string rate = Leveling.RateOf(v, out float perDay, out double days)
                    ? $"{perDay:0} a day over {days:0.0} days" + (l < Leveling.MaxLevel && perDay > 0f ? $", next level in {(Leveling.XpToNext(l) - Leveling.Xp(v)) / perDay:0.0} days" : "")
                    : "not enough yet";
                global::Console.instance.Print($"{v.VName} ({kind}), level {l}, cap {Leveling.SoftCap(v)}: {rate}");
                shown++;
            }
            if (shown == 0) global::Console.instance.Print("Your game runs no villagers right now.");
        }
    }

    /// <summary>0.124.0: shows or clears the nearest villager's paths (admin; clearing is for testing).</summary>
    internal class SpecVillagerCommand : ConsoleCommand
    {
        public override string Name => "vlg_spec";
        public override string Help => "Shows the paths of the villager nearest you, within 15 m. vlg_spec clear forgets the picks of their role (admin, testing).";

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            Villager v = Villager.Instances.Where(x => x && x.IsValid && Vector3.Distance(x.transform.position, p.transform.position) < 15f)
                .OrderBy(x => Vector3.Distance(x.transform.position, p.transform.position)).FirstOrDefault();
            if (v == null) { global::Console.instance.Print("No villager within 15 m."); return; }
            if (!Specialisations.ActiveRole(v, out CombatRole.Role r)) { global::Console.instance.Print($"{v.VName} has no paths (Auto role, or specialisations are off)."); return; }
            if (args.Length > 0 && args[0] == "clear")
            {
                if (!(ZNet.instance.IsServer() || SynchronizationManager.Instance.PlayerIsAdmin)) { global::Console.instance.Print("Only admins can clear paths."); return; }
                if (!v.IsRunHere) { global::Console.instance.Print($"Your game doesn't run {v.VName} right now, so it can't clear their paths."); return; }
                Specialisations.Clear(v, r);
                global::Console.instance.Print($"Forgot {v.VName}'s {CombatRole.Name(r)} paths.");
                return;
            }
            for (int s = 0; s < Specialisations.Slots; s++)
            {
                int path = Specialisations.Picked(v, r, s);
                global::Console.instance.Print($"{v.VName}, {CombatRole.Name(r)}, level {Specialisations.SlotLevel(s)} pick: " +
                    (path < 0 ? "none" : Specialisations.Name((Specialisations.Path)path)));
            }
        }
    }

    internal class ListVillagersCommand : ConsoleCommand
    {
        public override string Name => "vlg_list";
        public override string Help => "Lists the villagers loaded near you.";

        public override void Run(string[] args)
        {
            var list = Villager.Instances.Where(v => v && v.IsValid).ToList();
            if (list.Count == 0) { global::Console.instance.Print("No villagers loaded nearby."); return; }
            foreach (Villager v in list)
            {
                string owner = v.CurrentMode == Villager.Mode.Wild ? "wild" : v.OwnerName;
                global::Console.instance.Print(
                    $"{v.VName}: {v.CurrentMode}, {Villager.JobName(v.ActiveJob)}, {(Leveling.On ? Leveling.Label(v, false) + ", " : "")}{owner}, " +
                    $"{v.m_humanoid.GetHealth():0}/{v.m_humanoid.GetMaxHealth():0} hp, food {v.m_food.Describe()}, {v.Status}");
            }
        }
    }
}
