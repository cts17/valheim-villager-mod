using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>The console commands, for admins: setting a village down, moving it on, and working on its buildings.</summary>
    internal static class Commands
    {
        private sealed class Command : ConsoleCommand
        {
            private readonly string m_name, m_help;
            private readonly Func<Player, string[], string> m_run;
            private readonly Func<List<string>> m_options;

            public Command(string name, string help, Func<Player, string[], string> run, Func<List<string>> options = null) { m_name = name; m_help = help; m_run = run; m_options = options; }

            public override string Name => m_name;
            public override string Help => m_help;
            public override List<string> CommandOptionList() => m_options != null ? m_options() : null;

            public override void Run(string[] args)
            {
                Player p = Player.m_localPlayer;
                if (p == null || ZNet.instance == null) return;
                string answer;
                if (!World.IsServer && !SynchronizationManager.Instance.PlayerIsAdmin) answer = "Only admins can do that.";
                else
                {
                    try { answer = m_run(p, args); }
                    catch (Exception e) { answer = $"That went wrong: {e.Message} (more in the log)"; Plugin.Log.LogError(e); }
                }
                foreach (string line in answer.Split('\n')) global::Console.instance.Print(line);
            }
        }

        public static IEnumerable<ConsoleCommand> All()
        {
            List<string> Kinds() => VillageFiles.Kinds.Keys.ToList();
            yield return new Command("npcv_place", "Sets a village down where you stand, its front the way you look. Usage: npcv_place <kind> [clear]; clear takes away trees, bushes and rocks first", Place, Kinds);
            yield return new Command("npcv_status", "What the nearest village has, needs and is doing", (p, a) => On(p, Status));
            yield return new Command("npcv_fill", "The nearest village gets everything it asks for now; the time it takes still counts", (p, a) => OnMine(p, m => m.Command((d, s) => VillageRules.Fill(d, s, World.Now, World.Day)) ? "It has everything it asked for. npcv_skip also skips the wait." : "It asks for nothing."));
            yield return new Command("npcv_skip", "The nearest village is one step further now: its next building stands, or its next stage begins. Usage: npcv_skip, or npcv_skip stage for all the way to the next stage", (p, a) => OnMine(p, m => Skip(m, a.Length > 0 && a[0].Equals("stage", StringComparison.OrdinalIgnoreCase))), () => new List<string> { "stage" });
            yield return new Command("npcv_build", "The nearest village builds this now, needed or not, and is done in a minute. Usage: npcv_build <building> [plot]", (p, a) => OnMine(p, m => Build(m, a)), () => VillageFiles.Kinds.Values.SelectMany(k => k.Buildings.Where(b => b.Most > 0).Select(b => b.Name)).Distinct().ToList());
            yield return new Command("npcv_upgrade", "The nearest village makes one of its buildings better now, whatever its stage, and is done in a minute. Usage: npcv_upgrade <building> [level]; npcv_upgrade house 1 takes it back", (p, a) => OnMine(p, m => Upgrade(m, a)), () => VillageFiles.Kinds.Values.SelectMany(k => k.Buildings.Select(b => b.Name)).Distinct().ToList());
            yield return new Command("npcv_levels", "Which building files there are for each level in the nearest village's kind, how big they are, and where they don't fit", (p, a) => On(p, m => string.Join("\n", VillageRules.LevelWords(m.Def, m.State, VillageFiles.Measured(m.Def)))));
            yield return new Command("npcv_plot", "Marks a place for one building where you stand, its front the way you look, and writes it into the village's file. Usage: npcv_plot <name> [metres across] [for <building> ...], or npcv_plot remove <name>", Plot);
            yield return new Command("npcv_plots", "Shows the plots of the nearest village on the ground, or hides them again", (p, a) => On(p, Plots));
            yield return new Command("npcv_land", "The farm, fields and pastures of the nearest village: where they are and what's wanted. npcv_land again: they're given up and laid out anew", (p, a) => On(p, m => a.Length > 0 && a[0].Equals("again", StringComparison.OrdinalIgnoreCase) ? m.LandAgain() : m.LandWords()), () => new List<string> { "again" });
            yield return new Command("npcv_speed", "Measures for half a minute what the game's rain and support checks on village buildings cost here", (p, a) => On(p, m => m.Measure()));
            yield return new Command("npcv_now", "Something in the nearest village comes now instead of in some days. Usage: npcv_now raid, request, errand, feast, share, clear, later, work, or the name of one request or errand", (p, a) => On(p, m => m.Hurry(a.Length > 0 ? a[0].ToLowerInvariant() : "")), () => VillageMarker.Hurries.Concat(VillageFiles.Kinds.Values.SelectMany(k => k.Requests.Select(r => r.Id).Concat(k.Errands.Select(e => e.Id)))).Distinct().ToList());
            yield return new Command("npcv_rebuild", "Takes a building of the nearest village down and builds it again from its file. Usage: npcv_rebuild <building>, or npcv_rebuild all", Rebuild);
            yield return new Command("npcv_remove", "Takes the nearest village away: its buildings, its people and itself. Chests with things in them stay. Usage: npcv_remove yes", Remove);
            yield return new Command("npcv_reload", "Reads the village and building files again and sends them to everyone (on the server or in your own game)", (p, a) => VillageFiles.Reload() ? $"Read: {string.Join(", ", VillageFiles.Kinds.Values.Select(k => $"{k.Kind} ({k.Stages.Count} stages{(k.Problems.Count > 0 ? $", {k.Problems.Count} problems, see the log" : "")})"))}" : "Only the server can: type it in the game that hosts, or restart the server.");
            yield return new Command("npcv_save", "Saves the pieces round you as a building. Its front is the side facing north. Usage: npcv_save <name> <radius>", SaveBuilding);
            yield return new Command("npcv_spot", "Where you stand in the nearest village, as its file writes it", Spot);
        }

        private static string On(Player p, Func<VillageMarker, string> run)
        {
            VillageMarker m = VillageMarker.Nearest(p.transform.position, 100f);
            if (m == null) return "No village within 100 m.";
            if (m.Def == null || m.State == null) return "That village isn't ready yet (its files aren't here, or it was only just made). Try again in a few seconds.";
            return run(m);
        }

        /// <summary>For what changes the village: this game has to run it first.</summary>
        private static string OnMine(Player p, Func<VillageMarker, string> run) => On(p, m => m.TakeOver() ? run(m) : VillageMarker.NotYet);

        private static string Place(Player p, string[] a)
        {
            if (a.Length == 0 || VillageFiles.Kind(a[0]) == null) return $"Which kind? There's {string.Join(", ", VillageFiles.Kinds.Keys)}.";
            VillageDef d = VillageFiles.Kind(a[0]);
            Vector3 at = p.transform.position;
            if (!World.Ground(at, out float y) || y < World.Water) return "Not on the ground here.";
            VillageMarker near = VillageMarker.Nearest(at, d.Radius * 2f + 10f);
            if (near != null) return $"Too close to {near.GetHoverName()}.";
            int theirs = World.Around(at, d.Radius + 15f).Count(PlayerBuilt); // (levelling the ground reaches 9 m past the village)
            if (theirs > 0) return $"Too close to what players built: {theirs} pieces within {d.Radius + 15f:0} m. The ground there would be levelled. Try further off.";
            at.y = y;
            int cleared = a.Length > 1 && a[1].Equals("clear", StringComparison.OrdinalIgnoreCase) ? Clear(at, d.Radius + 2f) : -1;
            if (MarkerPrefab.Make(d.Kind, at, p.transform.eulerAngles.y) == null) return "The game doesn't know the village's marker. See the log.";
            return $"{d.Name} ({d.Kind}) comes here. The ground is levelled in a few seconds, then it's built: step aside if you stand where a house comes."
                + (cleared >= 0 ? $" {cleared} trees, bushes and rocks are gone." : " Trees or rocks in the way keep a building from going up: npcv_status says so.");
        }

        private static bool PlayerBuilt(ZDO z)
        {
            if (z.GetLong(ZDOVars.s_creator, 0L) == 0L) return false;
            GameObject prefab = ZNetScene.instance.GetPrefab(z.GetPrefab());
            return prefab == null || prefab.GetComponent<Piece>() != null; // (one of a mod that's gone is someone's too)
        }

        private static int Clear(Vector3 at, float radius)
        {
            int n = 0;
            foreach (ZDO z in World.Around(at, radius))
            {
                GameObject go = ZNetScene.instance.FindInstance(z.m_uid);
                if (go == null || !VillageMarker.Natural(go)) continue;
                World.Destroy(z);
                n++;
            }
            return n;
        }

        private static string Status(VillageMarker m)
        {
            VillageDef d = m.Def;
            VillageState s = m.State;
            StageDef next = VillageRules.Next(d, s);
            var l = new List<string>
            {
                $"{d.Name} (kind {d.Kind}, id {s.Id}), stage {s.Stage + 1} of {d.Stages.Count}{(s.Path.Length > 0 ? $", path {s.Path}{(s.PathStands ? "" : " (not there yet)")}" : "")}: {VillageRules.Now(d, s).Name}. Run by {(m.Mine ? "this game" : "another game")}.",
                s.Ground ? $"Ground level at {s.GroundY:0.0}" : "The ground isn't levelled yet",
            };
            if (next == null) l.Add("Needs nothing more");
            else if (s.ReadyAt > 0) l.Add($"Has everything; {next.Name} starts in {Math.Max(0, (s.ReadyAt - World.Now) / World.Day):0.00} days");
            else l.Add($"For {next.Name}: food {s.Food / 10f:0.#}/{next.Food}, {string.Join(", ", VillageRules.Needs(d, s).Select(n => $"{n.Prefab} {n.Have}/{n.Of}"))}{(next.Foes.Count > 0 ? $", errand {s.Job} ({s.Foes.Count} left {m.JobWay})" : "")}");
            if (d.Grows)
            {
                l.Add("Short of: " + (VillageRules.Lacks(d, s).Count == 0 ? "nothing" : string.Join(", ", VillageRules.Lacks(d, s).Select(x => $"{x.Need.Name} ({x.Have} of {x.Want})"))));
                if (s.HasSite) l.Add($"{(s.Raising ? $"Making better, to level {s.SiteLevel}: {s.Site.Id}" : $"Next building: {s.Site.Kind} on plot {s.Site.Plot}")}, from {s.Site.File}.blueprint: " + (s.Building ? $"{VillageRules.SitePart(s, World.Now) * 100:0}% done, {m.Pieces(PartRules.Id(s.Site.Id)).Count} pieces stand, {Math.Max(0, (s.SiteTo - World.Now) / World.Day):0.00} days left"
                    : string.Join(", ", VillageRules.SiteNeeds(d, s).Select(n => $"{n.Prefab} {n.Have}/{n.Of}"))));
                l.Add($"Its buildings can reach level {VillageRules.OpenLevel(d, s)} now");
                l.Add($"Free plots: {string.Join(", ", d.Plots.Where(p => VillageRules.Free(s, p)).Select(p => $"{p.Name}{(p.Outside ? s.Out.ContainsKey(p.Name) ? ", outside" : ", outside, no place yet" : "")} ({p.Size:0.#} m{(p.For.Count > 0 ? ", for " + string.Join(" or ", p.For) : "")})").DefaultIfEmpty("none"))}");
            }
            foreach (BuildDef b in VillageRules.Builds(d, s))
            {
                Blueprint plan = VillageFiles.Building(b.File);
                int stands = m.Pieces(PartRules.Id(b.Id)).Count;
                l.Add($"  {b.Id}{(b.Of.Length > 0 ? $" (level {b.Level}, {b.File})" : "")}: {(plan == null ? $"no {b.File}.blueprint" : s.Built.Contains(b.Id) ? $"stands ({stands} pieces)" : $"{stands} of {plan.Parts.Count} pieces")}");
            }
            if (m.News.Length > 0) l.Add(m.News);
            l.Add(VillagersLink.Present ? $"People: {string.Join(", ", VillageRules.People(d, s).Select(p => p.Slot + (s.Gone.ContainsKey(p.Slot) ? " (gone)" : s.Made.Contains(p.Slot) ? "" : " (not here yet)")))}" : "No people: that takes Villagers 1.7.0");
            if (d.Workers.Count > 0) l.Add("At work:\n" + string.Join("\n", m.WorkWords()));
            string When(double at) => at <= 0 ? "no date yet" : at <= World.Now ? "any time" : $"in {(at - World.Now) / World.Day:0.0} days";
            l.Add($"Goodwill {s.Goodwill}, your villagers helping {s.Helpers}. Request: {(s.Asks.Length > 0 ? s.Asks : When(s.AskAt))}. Errand: {(s.ErrandIs != ErrandState.None ? $"{s.Errand} ({s.ErrandIs}, {s.ErrandFoes.Count} creatures, {m.ErrandWay}{(s.ErrandPoints.Count > 0 ? $", {s.ErrandGot.Count} of {s.ErrandPoints.Count} places" : "")}{(s.ErrandEnds > 0 ? $", {s.ErrandEnds - World.Now:0} s, wave {s.ErrandWave}" : "")})" : When(s.ErrandAt))}. Raid: {(s.Raid != RaidState.None ? $"{s.Raid}, {s.Raiders.Count} left, they have {s.Looted} of {d.RaidLoot}" : When(s.RaidAt))}. Feast: {When(s.FeastAt)}.");
            if (s.Later.Count + s.Away.Count > 0) l.Add($"On its way: {string.Join(", ", s.Later.Select(x => $"{x.Key} {When(x.Value)}").Concat(s.Away.Select(x => $"{x.Key} back {When(x.Value)}")))}");
            l.Add($"Shares waiting: {s.Shares}. Someone {(s.OfferTaken ? "has joined a player" : "hasn't joined a player")}.");
            return string.Join("\n", l);
        }

        private static string Rebuild(Player p, string[] a) => On(p, m =>
        {
            if (!m.TakeOver()) return VillageMarker.NotYet;
            string ids = string.Join(", ", VillageRules.Builds(m.Def, m.State).Select(b => b.Id));
            if (a.Length == 0) return $"Which building? {ids}, or all.";
            if (a[0].Equals("all", StringComparison.OrdinalIgnoreCase)) return $"{m.TakeDown("")} pieces taken down. It goes up again in a few seconds.";
            // by its own name, or every one of that kind
            List<string> which = VillageRules.Builds(m.Def, m.State).Where(b => b.Id.Equals(a[0], StringComparison.OrdinalIgnoreCase) || b.Of.Equals(a[0], StringComparison.OrdinalIgnoreCase)).Select(b => b.Id).ToList();
            if (which.Count == 0) return $"There's no {a[0]}. There's {ids}.";
            return $"{which.Sum(m.TakeDown)} pieces taken down ({string.Join(", ", which)}). It goes up again in a few seconds.";
        });

        private static string Remove(Player p, string[] a) => On(p, m =>
        {
            if (a.Length == 0 || a[0] != "yes") return $"This takes {m.Def.Name} away for good. Type npcv_remove yes.";
            if (!m.TakeOver()) return VillageMarker.NotYet;
            int people = m.SendPeopleAway(), foes = m.SendFoesAway() + m.SendThingsAway(), pieces = m.TakeDown("");
            int left = m.Pieces(0).Count(z => VillageMarker.HoldsThings(z));
            World.Destroy(m.Zdo);
            return $"Gone: {pieces} pieces, {people} people, {foes} creatures." + (left > 0 ? $" {left} chests with things in them were left." : "") + " The ground stays level.";
        });

        private static string SaveBuilding(Player p, string[] a)
        {
            if (a.Length < 2 || !float.TryParse(a[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float radius)) return "Usage: npcv_save <name> <radius>";
            string name = a[0].EndsWith(".blueprint", StringComparison.OrdinalIgnoreCase) ? a[0].Substring(0, a[0].Length - 10) : a[0];
            if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return "That can't be a file's name.";
            radius = Mathf.Clamp(radius, 1f, 60f);
            Vector3 at = p.transform.position;
            if (!World.Ground(at, out float ground)) return "The ground isn't loaded here.";
            var parts = new List<BlueprintPart>();
            var pieces = new List<Piece>();
            Piece.GetAllPiecesInRadius(at, radius * 1.5f + 20f, pieces); // (that one measures in all directions; high roofs count too)
            foreach (Piece x in pieces)
            {
                ZNetView v = x != null ? x.GetComponent<ZNetView>() : null;
                if (v == null || !v.IsValid() || Utils.DistanceXZ(x.transform.position, at) > radius) continue;
                Vector3 off = x.transform.position - new Vector3(at.x, ground, at.z), size = x.transform.localScale;
                Quaternion r = x.transform.rotation;
                parts.Add(new BlueprintPart { Prefab = Utils.GetPrefabName(x.gameObject), Pos = new P3(off.x, off.y, off.z), Rot = new Turn(r.x, r.y, r.z, r.w), Scale = new P3(size.x, size.y, size.z) });
            }
            if (parts.Count == 0) return $"No pieces within {radius:0} m of you.";
            if (parts.Count > Blueprint.Most) return $"{parts.Count} pieces is too many: {Blueprint.Most} at most. Try a smaller radius.";
            Directory.CreateDirectory(VillageFiles.BuildingFolder);
            string path = Path.Combine(VillageFiles.BuildingFolder, name + ".blueprint");
            string kept = "";
            if (File.Exists(path))
            {
                // the one that was there is kept under another name, never written over
                string old = path + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".old";
                File.Move(path, old);
                kept = $" The one that was there is now {Path.GetFileName(old)}.";
            }
            // the lowest piece counts as height 0 in a village: the file says how far it really was above (or in) the ground
            float sink = -Blueprint.Foot(parts.Select(x => x.Pos)).Y;
            string text = Blueprint.Write(name, "", parts, sink);
            File.WriteAllText(path, text);
            Blueprint b = Blueprint.Read(text);
            string num(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            return $"Saved {parts.Count} pieces as {name}.blueprint, {num(Mathf.Ceil(b.Reach * 20f) / 10f)} m across: that's the size its plot needs.{kept}\nIn a .village file, under its \"building\" (not needed for a name like house_2): file {name}\nThen npcv_reload, and npcv_rebuild {name} where it stands already.";
        }

        private static string Skip(VillageMarker m, bool stage)
        {
            if (m.Seeking(m.Def)) return "It's still looking for good ground outside. Try again in a few seconds.";
            int mark = m.State.Mark;
            string before = m.State.Save();
            if (!m.Command(stage ? (Func<VillageDef, VillageState, bool>)VillageRules.SkipStage : VillageRules.Skip)) return VillageRules.MayPick(m.Def, m.State) ? "Nothing more to build. It waits for someone to pick what it becomes." : "It's at its last stage, and lacks nothing it could build for.";
            return m.State.Mark != mark ? $"It's now {VillageRules.Now(m.Def, m.State).Name}." : m.State.Better.Any(x => !before.Contains($"{x.Key}:{x.Value.Level}:")) ? "One of its buildings is a better one in a few seconds: npcv_status says which."
                : $"The {m.State.Added.Last().Kind} goes up in a few seconds, on plot {m.State.Added.Last().Plot}.";
        }

        private static string Build(VillageMarker m, string[] a)
        {
            if (!m.Def.Grows) return $"A {m.Def.Kind} village doesn't build one by one: its file has no plots.";
            if (a.Length == 0) return $"Which? There's {string.Join(", ", m.Def.Buildings.Where(b => b.Most > 0).Select(b => b.Name))}.";
            if (m.Seeking(m.Def)) return "It's still looking for good ground outside. Try again in a few seconds.";
            string wrong = null;
            m.Command((d, s) => (wrong = VillageRules.Begin(d, s, a[0], a.Length > 1 ? a[1] : "", World.Now, 60.0)) == null);
            return wrong ?? $"They start on it: {m.State.Site.File}.blueprint on plot {m.State.Site.Plot}, done in a minute.";
        }

        private static string Upgrade(VillageMarker m, string[] a)
        {
            if (a.Length == 0) return $"Which? There's {string.Join(", ", VillageRules.AllBuilds(m.Def, m.State).Where(b => b.Of.Length > 0).Select(b => $"{b.Id} (level {b.Level})"))}.";
            int level = 0;
            if (a.Length > 1 && (!int.TryParse(a[1], out level) || level < 1 || level > VillageDef.MostLevel)) return $"A level is 1 to {VillageDef.MostLevel}.";
            string wrong = null;
            m.Command((d, s) => (wrong = VillageRules.Raise(d, s, a[0], level, World.Now, 60.0)) == null);
            return wrong ?? $"They take down the {m.State.Site.Id} and put up {m.State.Site.File}.blueprint in its place, done in a minute. Chests with things in them stay.";
        }

        private static string Plot(Player p, string[] a) => On(p, m =>
        {
            const string usage = "Usage: npcv_plot <name> [metres across] [for <building> ...], or npcv_plot remove <name>";
            if (!World.IsServer) return "Only the game that hosts can: the plots are in its files. (npcv_spot gives you the numbers.)";
            VillageDef d = m.Def;
            if (d.Buildings.Count == 0) return $"{d.Kind}.village has no buildings to add one by one. The README says how to make it one that does.";
            string plots = string.Join(", ", d.Plots.Select(x => x.Name));
            if (a.Length == 0) return usage + $"\nThere's {plots}.";
            if (a[0].Equals("remove", StringComparison.OrdinalIgnoreCase))
            {
                if (a.Length < 2 || !(d.Plots.Find(x => x.Name.Equals(a[1], StringComparison.OrdinalIgnoreCase)) is PlotDef gone)) return $"Which? There's {plots}.";
                if (!VillageRules.Free(m.State, gone) && !m.State.Taken.Contains(gone.Name)) return $"There's a building of this village on {gone.Name}: the village would forget it, and it would stay there. Move or enlarge the plot instead, or take it out of {d.Kind}.village yourself.";
                return VillageFiles.SetPlot(d.Kind, gone.Name, null) ?? $"Plot {gone.Name} is gone from {d.Kind}.village.";
            }
            string name = a[0];
            if (!name.All(c => (c < 128 && char.IsLetterOrDigit(c)) || c == '_' || c == '-')) return "A plot's name can only have letters, digits, _ and -.";
            PlotDef was = d.Plots.Find(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (was != null && was.Around) return $"{was.Name} goes round the whole village: change that one in {d.Kind}.village itself.";
            Local(m, p, out float x0, out float z0, out float turn);
            var plot = new PlotDef { Name = was?.Name ?? name, X = Mathf.Round(x0 * 10f) / 10f, Z = Mathf.Round(z0 * 10f) / 10f, Turn = Mathf.Round(turn) % 360f };
            float room = PlotRules.Room(d, plot.X, plot.Z, plot.Name, f => VillageFiles.Building(f)?.Reach);
            int at = 1;
            if (a.Length > 1 && float.TryParse(a[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float size))
            {
                at = 2;
                if (size < 2f) return "That's too small for anything.";
                if (size > room) return $"There isn't that much room: {Num(room)} m across is the most here.";
                plot.Size = size;
            }
            else plot.Size = Mathf.Min(room, was?.Size ?? 12f);
            if (plot.Size < 2f) return "There's no room here: too close to another plot, a building that's always there, or the edge of the village. npcv_plots shows them.";
            if (a.Length > at)
            {
                if (!a[at].Equals("for", StringComparison.OrdinalIgnoreCase) || a.Length == at + 1) return usage;
                foreach (string f in a.Skip(at + 1))
                {
                    BuildingDef b = d.Buildings.Find(x => x.Name.Equals(f, StringComparison.OrdinalIgnoreCase));
                    if (b == null) return $"There's no building {f}. There's {string.Join(", ", d.Buildings.Select(x => x.Name))}.";
                    plot.For.Add(b.Name);
                }
            }
            else if (was != null) plot.For.AddRange(was.For);
            string wrong = VillageFiles.SetPlot(d.Kind, plot.Name, plot);
            if (wrong != null) return wrong;
            PlotMarks.Show(m);
            List<string> fits = m.Def.Buildings.Where(b => b.Most > 0 && VillageRules.MayStand(b, plot) && b.Files.Exists(f => VillageRules.Fits(f, plot))).Select(b => $"{b.Name} (level {string.Join(", ", b.Files.Where(f => VillageRules.Fits(f, plot)).Select(f => f.Level).Distinct().OrderBy(n => n))})").ToList();
            return $"In {d.Kind}.village: {PlotRules.Line(plot)}\nWhat fits: {(fits.Count > 0 ? string.Join(", ", fits) : "nothing yet, it's too small")}." + (was != null && m.State.Added.Find(x => x.Plot == plot.Name).Id is string stands ? $" The {VillageMarker.Words(stands)} that's there moves with npcv_rebuild {stands}." : "");
        });

        private static string Plots(VillageMarker m)
        {
            if (m.Def.Plots.Count == 0) return "This village has no plots.";
            if (!PlotMarks.Toggle(m)) return "Hidden.";
            return string.Join("\n", m.Def.Plots.Select(p => $"  {p.Name}: {Num(p.Size)} m across{(p.Around ? ", round the village (not shown)" : p.Outside ? ", outside the village (npcv_land says where)" : "")}{(p.For.Count > 0 ? ", for " + string.Join(" or ", p.For) : "")}, "
                + (m.State.Site.Plot == p.Name ? $"{m.State.Site.Kind} next" : m.State.Added.Find(x => x.Plot == p.Name).Kind ?? (m.State.Taken.Contains(p.Name) ? "a player has built on it" : "free")))) + "\nPoles mark each one's edge, the sign its front. npcv_plots again hides them.";
        }

        private static string Num(float v) => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Where someone stands and looks, in the village's own measure.</summary>
        private static void Local(VillageMarker m, Player p, out float x, out float z, out float turn)
        {
            Vector3 off = Quaternion.Inverse(Quaternion.Euler(0f, m.transform.eulerAngles.y, 0f)) * (p.transform.position - m.Centre);
            x = off.x;
            z = off.z;
            turn = Mathf.Repeat(p.transform.eulerAngles.y - m.transform.eulerAngles.y, 360f);
        }

        private static string Spot(Player p, string[] a) => On(p, m =>
        {
            Local(m, p, out float x, out float z, out float turn);
            string num(float v) => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            return $"at {num(x)} {num(z)} turn {turn:0} (a building's front the way you look)";
        });
    }
}
