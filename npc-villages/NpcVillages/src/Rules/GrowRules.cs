using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcVillages
{
    /// <summary>One thing a village is short of.</summary>
    public struct Lack { public NeedDef Need; public int Have, Want; public double Part => (Want - Have) / (double)Want; }

    /// <summary>
    /// A village that builds one by one. It counts what it has of each need (beds, food, safety, whatever its file names) against
    /// what its people and its stages want, takes the worst of them, and picks the building that does most about it and a free plot
    /// it fits on. It asks for that one building's goods only. When it lacks nothing more, the next stage can begin.
    /// </summary>
    public static partial class VillageRules
    {
        public const int ForSite = -2; // Counted.Each

        // ---- What it lacks ----

        /// <summary>Everything that stands or is finished, whoever or whatever brought it, of one kind.</summary>
        private static IEnumerable<BuildingDef> Standing(VillageDef d, VillageState s) =>
            AllBuilds(d, s).Where(b => b.Of.Length > 0).Select(b => d.Building(b.Of)).Where(b => b != null);

        public static int Has(VillageDef d, VillageState s, string need) => AllBuilds(d, s).Where(b => b.Of.Length > 0).Sum(b => d.Building(b.Of)?.GivesOf(need, b.Level) ?? 0);

        /// <summary>How many live there, those who are away for a while too.</summary>
        public static int Heads(VillageDef d, VillageState s) => Everyone(d, s).Count(p => !NoPlace(d, s, p.Slot));

        /// <summary>For its people, and for the stage it's on its way to. (A stage's own number counts from then on, until a later one names another.)</summary>
        public static int Wants(VillageDef d, VillageState s, NeedDef need)
        {
            int stage = 0;
            if (!Reachable(d, s, need)) return 0;
            foreach (StageDef st in Stood(d, s).Concat(Next(d, s) is StageDef n ? new[] { n } : new StageDef[0]))
                foreach (Goods w in st.Wants) if (w.Prefab == need.Name) stage = w.Count;
            int people = need.Each <= 0f ? 0 : (int)Math.Ceiling(Heads(d, s) * (double)need.Each - 1e-4);
            return Math.Max(stage, people);
        }

        /// <summary>A village without water near doesn't feel the want of a landing: what only comes on a shore counts once there's one.</summary>
        private static bool Reachable(VillageDef d, VillageState s, NeedDef need)
        {
            List<BuildingDef> give = d.Buildings.Where(b => b.Most > 0 && b.GivesOf(need.Name) > 0).ToList();
            if (give.Count == 0) return true;
            return d.Plots.Any(p => (!p.Shore || s.Out.ContainsKey(p.Name)) && give.Exists(b => MayStand(b, p))) || !d.Plots.Any(p => p.Shore && give.Exists(b => MayStand(b, p)));
        }

        /// <summary>What it's short of, the worst first; the same way short: in the order of the file.</summary>
        public static List<Lack> Lacks(VillageDef d, VillageState s) => !d.Grows ? new List<Lack>()
            : d.Needs.Select(n => new Lack { Need = n, Have = Has(d, s, n.Name), Want = Wants(d, s, n) }).Where(l => l.Have < l.Want).OrderByDescending(l => l.Part).ToList();

        // ---- What it picks ----

        public static bool MayStand(BuildingDef b, PlotDef p) => p.For.Count > 0 ? p.For.Contains(b.Name) : !p.Around;
        public static bool Fits(FileDef f, PlotDef p) => f.Reach >= 0f && f.Reach * 2f <= p.Size + 0.25f;

        /// <summary>Its stage has come, or is the one it's on its way to; a path's own buildings once that path is picked.</summary>
        private static bool Open(VillageDef d, VillageState s, BuildingDef b)
        {
            if (b.From.Length == 0) return true;
            int from = d.StageOf(b.From);
            return from >= 0 ? s.Stage + 1 >= from : s.Path == b.From;
        }

        public static bool Free(VillageState s, PlotDef p, bool evenTaken = false) => s.Site.Plot != p.Name && (evenTaken || !s.Taken.Contains(p.Name)) && !s.Added.Exists(a => a.Plot == p.Name);

        /// <summary>
        /// Where one more of these would go, and with which of its files: those of its lowest level, in turn. Plots kept for it go
        /// first, then those its best level fits on too, then the smallest it fits on (so a hut doesn't take the hall's place), then
        /// the one nearest the middle. False when there's none.
        /// </summary>
        public static bool Place(VillageDef d, VillageState s, BuildingDef b, out Placed at, string plot = "", bool evenTaken = false)
        {
            at = new Placed();
            int had = Standing(d, s).Count(x => x == b);
            return Place(d, s, b, b.Files.Where(f => f.Reach >= 0f).ToList(), had, out at, plot, evenTaken) || (b.Spare != null && b.Spare.Reach >= 0f && Place(d, s, b, new List<FileDef> { b.Spare }, had, out at, plot, evenTaken));
        }

        private static bool Place(VillageDef d, VillageState s, BuildingDef b, List<FileDef> there, int had, out Placed at, string plot, bool evenTaken)
        {
            at = new Placed();
            if (there.Count == 0) return false;
            // a building there's only one of: which look it has goes by the village
            if (b.Most == 1) had = (int)((uint)PartRules.Id(s.Id + b.Name) % 1000);
            int low = there.Min(f => f.Level);
            float most = there.GroupBy(f => f.Level).Max(g => g.Min(f => f.Reach)) * 2f;
            foreach (PlotDef p in d.Plots.Where(p => (plot.Length == 0 || p.Name == plot) && (!p.Outside || s.Out.ContainsKey(p.Name)) && Free(s, p, evenTaken) && MayStand(b, p)).OrderBy(p => p.Outside ? 0 : 1).ThenBy(p => p.For.Count > 0 ? 0 : 1).ThenBy(p => p.Size + 0.25f >= most ? 0 : 1).ThenBy(p => p.Size).ThenBy(p => new P3(p.X, 0f, p.Z).Flat))
            {
                List<FileDef> fit = there.Where(f => f.Level == low && Fits(f, p)).ToList();
                if (fit.Count == 0) continue;
                at = new Placed { Id = b.Name + "." + p.Name, Kind = b.Name, Plot = p.Name, File = fit[had % fit.Count].Name };
                return true;
            }
            return false;
        }

        /// <summary>The files of the building that would come on this plot, all levels of the look it would have, the lowest first.</summary>
        public static List<FileDef> Looks(VillageDef d, VillageState s, BuildingDef b, PlotDef p)
        {
            List<FileDef> fit = b.Files.Where(f => Fits(f, p)).OrderBy(f => f.Level).ToList();
            bool had = s.Out.TryGetValue(p.Name, out OutSpot o);
            if (p.Outside && !had) s.Out[p.Name] = new OutSpot();
            bool comes = Place(d, s, b, out Placed at, p.Name, true);
            if (p.Outside && !had) s.Out.Remove(p.Name);
            if (!comes) return new List<FileDef>();
            string look = Look(b.Name, at.File);
            List<FileDef> same = fit.Where(f => f.Name == at.File || (look.Length > 0 && Look(b.Name, f.Name) == look)).ToList();
            // a level without that look takes any: make room for the biggest of those
            same.AddRange(fit.Where(f => !same.Contains(f) && !same.Exists(x => x.Level == f.Level)));
            return same.OrderBy(f => f.Level).ToList();
        }

        /// <summary>What it would build next. False when it lacks nothing it could do something about. evenTaken: plots a player built on count too.</summary>
        public static bool Choose(VillageDef d, VillageState s, out Placed next, out Lack why, bool evenTaken = false)
        {
            foreach (Lack l in Lacks(d, s))
            {
                List<BuildingDef> all = Standing(d, s).ToList();
                foreach (BuildingDef b in d.Buildings.Where(b => b.GivesOf(l.Need.Name) > 0 && Open(d, s, b) && all.Count(x => x == b) < b.Most)
                    .OrderByDescending(b => Math.Min(b.GivesOf(l.Need.Name), l.Want - l.Have)))
                    if (Place(d, s, b, out next, "", evenTaken)) { why = l; return true; }
            }
            next = new Placed();
            why = new Lack();
            return false;
        }

        /// <summary>
        /// It lacks nothing more that it could build for, and nothing is on its way. A plot a player built on only holds it up: it
        /// waits there, short of what it lacks, instead of going on to its next stage without the building. (Making one better holds nothing up.)
        /// </summary>
        public static bool Grown(VillageDef d, VillageState s) => !d.Grows || ((!s.HasSite || s.Raising) && !Choose(d, s, out _, out _, true));

        /// <summary>It would build, if a player hadn't built on every plot that would do.</summary>
        public static bool HeldUp(VillageDef d, VillageState s) => d.Grows && (!s.HasSite || s.Raising) && s.Taken.Any(t => !t.StartsWith("^")) && !Choose(d, s, out _, out _) && Choose(d, s, out _, out _, true);

        /// <summary>What it's short of and can't build for: no building, or no plot left for one.</summary>
        public static List<Lack> Stuck(VillageDef d, VillageState s) => (s.HasSite && !s.Raising) || Choose(d, s, out _, out _) ? new List<Lack>() : Lacks(d, s);

        // ---- The building that's next ----

        private static BuildingDef SiteOf(VillageDef d, VillageState s) => s.HasSite ? d.Building(s.Site.Kind) : null;

        /// <summary>The shortage its next building is for, the worst one it does something about. False when that's gone by now, or there's no building.</summary>
        public static bool WhySite(VillageDef d, VillageState s, out Lack why)
        {
            BuildingDef b = SiteOf(d, s);
            why = b == null || s.Raising ? new Lack() : Lacks(d, s).Find(l => b.GivesOf(l.Need.Name) > 0);
            return why.Need != null;
        }

        /// <summary>What the next building still takes. Empty when there's none, or work on it has begun.</summary>
        public static List<Need> SiteNeeds(VillageDef d, VillageState s) => s.Building || !(SiteOf(d, s) is BuildingDef b) ? new List<Need>()
            : b.AsksOf(s.SiteLevel).Select(a => new Need { Prefab = a.Prefab, Of = a.Count, Have = s.Stock.TryGetValue(a.Prefab, out int n) ? Math.Min(n, a.Count) : 0 }).ToList();

        /// <summary>All of it is there. (Also from when work begins.)</summary>
        public static bool SiteMet(VillageDef d, VillageState s) => s.HasSite && SiteNeeds(d, s).All(n => n.Met);

        /// <summary>How far it is, from 0 to 1.</summary>
        public static double SitePart(VillageState s, double now) => !s.Building ? 0.0 : s.SiteTo <= s.SiteFrom ? 1.0 : Math.Max(0.0, Math.Min(1.0, (now - s.SiteFrom) / (s.SiteTo - s.SiteFrom)));

        /// <summary>One of its own buildings, as a "build" line would say it. Null when its kind or its plot isn't in the file any more: it's left as it is then.</summary>
        public static BuildDef AsBuild(VillageDef d, VillageState s, Placed a)
        {
            BuildingDef b = d.Building(a.Kind ?? "");
            PlotDef p = d.Plot(a.Plot ?? "");
            if (b == null || p == null) return null;
            OutSpot o = new OutSpot();
            if (p.Outside && !s.Out.TryGetValue(p.Name, out o)) return null;
            if (p.Outside) return new BuildDef { Id = a.Id, File = a.File, Of = b.Name, X = o.X, Z = o.Z, Turn = o.Turn, Y = o.Y, Size = p.Size, Sink = b.Files.Find(f => f.Name == a.File)?.Sink ?? 0f, Level = b.Files.Find(f => f.Name == a.File)?.Level ?? 1, Ground = b.Ground };
            return new BuildDef { Id = a.Id, File = a.File, Of = b.Name, X = p.X, Z = p.Z, Turn = p.Turn, Size = p.Size, Sink = b.Files.Find(f => f.Name == a.File)?.Sink ?? 0f, Level = b.Files.Find(f => f.Name == a.File)?.Level ?? 1, Ground = b.Ground, Around = p.Around };
        }

        private static IEnumerable<BuildDef> AddedBuilds(VillageDef d, VillageState s) => s.Added.Select(a => AsBuild(d, s, a)).Where(b => b != null);

        private static void Finish(VillageState s)
        {
            Placed done = s.Site;
            if (s.Raising)
            {
                s.Better[done.Id] = new Raised { Level = s.SiteLevel, File = done.File };
                s.Built.Remove(done.Id); // whatever isn't as it should be yet is put right when someone's there
            }
            else
            {
                s.Added.RemoveAll(a => a.Id == done.Id);
                s.Added.Add(done);
            }
            Drop(s);
        }

        /// <summary>No building is next any more.</summary>
        private static void Drop(VillageState s)
        {
            s.Site = new Placed();
            s.SiteLevel = 0;
            s.SiteFrom = s.SiteTo = 0;
        }

        private static void Aim(VillageState s, Placed at, int level = 0)
        {
            s.Site = at;
            s.SiteLevel = level;
            s.SiteFrom = s.SiteTo = 0;
            s.SiteNo++;
        }

        /// <summary>
        /// Moves its building on to this moment: picks one, begins on it once everything's there, and finishes it by the clock.
        /// inTheWay says what a player has on that spot (null: nothing); without it (the place isn't all loaded) nothing's picked or
        /// begun. What it says: "" nothing to tell, "picked", "begun" or "done". True when something has to be saved.
        /// </summary>
        public static bool Grow(VillageDef d, VillageState s, double now, double day, Func<BuildDef, string> inTheWay, out string what, out Placed which)
        {
            what = "";
            which = s.Site;
            if (!d.Grows) return false;
            bool changed = TakeOver(d, s);
            BuildingDef b = SiteOf(d, s);
            if (s.HasSite && SiteBuild(d, s) == null) { Drop(s); changed = true; } // not in the file any more; what was brought stays
            if (s.Building)
            {
                double most = b.DaysOf(s.SiteLevel) * day;
                if (s.SiteTo > now + most + MostDelay * day) { s.SiteFrom = now; s.SiteTo = now + most; changed = true; } // a clock that ran back
                if (now < s.SiteTo) return changed;
                Finish(s);
                what = "done";
                return true;
            }
            if (inTheWay == null) return changed;
            Placed was = s.Raising ? s.Site : new Placed(); // what it would already like to make better
            for (int i = 0; i <= d.Plots.Count; i++)
            {
                // something it needs comes before something it would like; what was brought stays theirs
                if (s.Raising && Choose(d, s, out _, out _)) { Drop(s); changed = true; }
                bool had = s.HasSite;
                if (!had)
                {
                    int level = 0;
                    if (!Choose(d, s, out Placed next, out _) && !ChooseBetter(d, s, out next, out level)) return changed;
                    Aim(s, next, level);
                }
                else if (!SiteMet(d, s)) return changed;
                changed = true;
                which = s.Site;
                if (inTheWay(SiteBuild(d, s)) != null)
                {
                    // someone else's things stand there: another plot, and what was brought stays theirs
                    s.Taken.Add(s.Raising ? Spot(s.Site.Id) : s.Site.Plot);
                    Drop(s);
                    continue;
                }
                // (when the plot it needs is still built over it's back to the same one: no news)
                if (!had && !(s.Raising && s.Site.Id == was.Id && s.Site.File == was.File)) { what = "picked"; return true; }
                if (!SiteMet(d, s)) return true;
                b = SiteOf(d, s);
                foreach (Goods g in b.AsksOf(s.SiteLevel)) s.Stock[g.Prefab] = Math.Max(0, (s.Stock.TryGetValue(g.Prefab, out int n) ? n : 0) - g.Count);
                s.SiteFrom = Math.Max(now, 1e-3);
                s.SiteTo = Math.Max(1e-3, now + b.DaysOf(s.SiteLevel) * day * Quicker(s));
                if (s.Raising) s.Built.Remove(s.Site.Id); // nobody works in it until it's up again
                what = "begun";
                return true;
            }
            return changed;
        }

        // ---- For the commands ----

        private static bool SkipSite(VillageDef d, VillageState s)
        {
            if (!d.Grows) return false;
            TakeOver(d, s);
            if (!s.Building && (!s.HasSite || s.Raising))
            {
                if (Choose(d, s, out Placed next, out _)) Aim(s, next);
                else if (Next(d, s) != null) return false; // its next stage comes before making anything better
                else if (!s.HasSite)
                {
                    if (!ChooseBetter(d, s, out next, out int level)) return false;
                    Aim(s, next, level);
                }
            }
            Finish(s);
            return true;
        }

        /// <summary>As many steps as it takes to its next stage.</summary>
        public static bool SkipStage(VillageDef d, VillageState s)
        {
            int mark = s.Mark;
            for (int i = 0; i < 200 && s.Mark == mark; i++) if (!Skip(d, s)) return i > 0;
            return s.Mark != mark;
        }

        /// <summary>Begins on this building now, needed or not, for nothing, done in so many seconds. What's wrong, or null.</summary>
        public static string Begin(VillageDef d, VillageState s, string kind, string plot, double now, double seconds)
        {
            BuildingDef b = d.Buildings.Find(x => x.Name.Equals(kind, StringComparison.OrdinalIgnoreCase));
            if (b == null) return $"There's no building {kind}. There's {string.Join(", ", d.Buildings.Select(x => x.Name))}.";
            if (s.Building) return $"They're busy with the {s.Site.Kind}. npcv_skip finishes that.";
            PlotDef p = plot.Length > 0 ? d.Plots.Find(x => x.Name.Equals(plot, StringComparison.OrdinalIgnoreCase)) : null;
            if (plot.Length > 0 && p == null) return $"There's no plot {plot}. There's {string.Join(", ", d.Plots.Select(x => x.Name))}.";
            TakeOver(d, s);
            Placed was = s.Site;
            int level = s.SiteLevel;
            Drop(s);
            if (!Place(d, s, b, out Placed at, p?.Name ?? "")) { s.Site = was; s.SiteLevel = level; return p == null ? $"No free plot is big enough for a {b.Name}, or kept for one." : $"Plot {p.Name} is taken, too small for a {b.Name}, or kept for something else."; }
            Aim(s, at);
            s.SiteFrom = Math.Max(now, 1e-3);
            s.SiteTo = s.SiteFrom + seconds;
            return null;
        }

        // ---- A village from before 0.6.0, or one whose file had no plots until now ----

        /// <summary>
        /// Once: what stands of its earlier buildings keeps its place and counts as the kinds the file says ("was" lines), and goods
        /// that were brought for a stage and aren't asked for by it any more go to its buildings.
        /// </summary>
        private static bool TakeOver(VillageDef d, VillageState s)
        {
            if (s.Grows || !d.Grows) return false;
            s.Grows = true;
            foreach (WasDef w in d.Was)
            {
                if ((!s.Built.Contains(w.Id) && !s.Begun.ContainsKey(w.Id)) || d.AllBuilds.Any(b => b.Id == w.Id) || !Free(s, d.Plot(w.Plot))) continue;
                s.Added.Add(new Placed { Id = w.Id, Kind = w.Kind, Plot = w.Plot, File = d.Building(w.Kind).Files[0].Name });
            }
            StageDef next = Next(d, s);
            foreach (string prefab in s.Got.Keys.ToList())
            {
                int keep = Math.Min(s.Got[prefab], next?.Asks.Where(a => a.Prefab == prefab).Sum(a => a.Count) ?? 0), over = s.Got[prefab] - keep;
                if (over <= 0) continue;
                s.Got[prefab] = keep;
                s.Stock[prefab] = (s.Stock.TryGetValue(prefab, out int had) ? had : 0) + over;
            }
            if (s.ReadyAt > 0 && next != null && next.Wants.Count > 0) s.ReadyAt = 0;
            return true;
        }
    }

    /// <summary>What a building site looks like while a building goes up, and where its builders stand. In the building's own measure.</summary>
    public static class SiteRules
    {
        /// <summary>The order the pieces go up in: from the ground up, and what goes inside (beds, tables, a hearth) when the house is there.</summary>
        public static List<int> Order(Blueprint plan, Func<string, bool> inside)
        {
            var kinds = new Dictionary<string, bool>();
            bool In(string p) { if (!kinds.TryGetValue(p, out bool b)) kinds[p] = b = inside(p); return b; }
            return Enumerable.Range(0, plan.Parts.Count).OrderBy(i => In(plan.Parts[i].Prefab) ? 1 : 0).ToList(); // (keeps the order within each)
        }

        /// <summary>How many of them should stand by now.</summary>
        public static int Due(int pieces, double part) => Math.Max(0, Math.Min(pieces, (int)Math.Floor(pieces * part + 1e-6)));

        /// <summary>A thing that's only there while they build. Until: it's gone from when this much of the building is up.</summary>
        public struct Prop { public BlueprintPart Part; public double Until; }

        /// <summary>edge: of a dock, where the water begins. Marking poles at its corners, and wood and stone in front, which get used up. Nothing for what goes round the whole village.</summary>
        public static List<Prop> Props(Blueprint plan, bool around, float edge = float.MaxValue)
        {
            var list = new List<Prop>();
            if (around || plan.Parts.Count == 0) return list;
            Box(plan, out float x, out float z);
            void Put(string prefab, float px, float py, float pz, double until) => list.Add(new Prop { Part = new BlueprintPart { Prefab = prefab, Pos = new P3(px, py, pz) }, Until = until });
            foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f }) Put("wood_pole", sx * (x + 0.4f), 0.5f, sz > 0f ? Math.Min(z + 0.4f, edge - 0.5f) : -z - 0.4f, 1.0);
            // beside the way in (the middle of the front), and never outside the poles
            float off = Math.Max(0.2f, x - 0.8f), front = edge < z ? -z - 0.7f : z + 0.7f; // (a dock's front is in the water)
            Put("wood_stack", -off, 0f, front, 0.85);
            Put("stone_pile", off, 0f, front, 0.5);
            return list;
        }

        private static void Box(Blueprint plan, out float x, out float z)
        {
            x = plan.Parts.Max(p => Math.Abs(p.Pos.X));
            z = plan.Parts.Max(p => Math.Abs(p.Pos.Z));
        }

        /// <summary>Where someone stands to work on a piece: just outside the building, on that piece's side. Inside a wall that goes round the village; on land at a dock.</summary>
        public static P3 Stand(Blueprint plan, P3 piece, bool around, float edge = float.MaxValue)
        {
            float far = piece.Flat;
            if (around) return far < 3f ? new P3(piece.X, 0f, piece.Z) : new P3(piece.X * (far - 1.6f) / far, 0f, piece.Z * (far - 1.6f) / far);
            Box(plan, out float x, out float z);
            x += 1.1f; z += 1.1f;
            if (edge < z) return new P3(piece.X < 0f ? -x : x, 0f, Math.Min(piece.Z, edge - 1f));
            // to the nearest of its four sides
            float dx = x - Math.Abs(piece.X), dz = z - Math.Abs(piece.Z);
            return dx < dz ? new P3(piece.X < 0f ? -x : x, 0f, piece.Z) : new P3(piece.X, 0f, piece.Z < 0f ? -z : z);
        }
    }

    /// <summary>Plots as lines in a .village file: npcv_plot writes them there, and touches nothing else in it.</summary>
    public static class PlotRules
    {
        private static string N(float v) => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        public static string Line(PlotDef p) => (p.Outside ? $"plot {p.Name} {(p.Shore ? "shore" : "outside")} size {N(p.Size)}" : $"plot {p.Name} at {N(p.X)} {N(p.Z)} turn {N(p.Turn)} size {N(p.Size)}") + (p.Around ? " around" : "") + (p.For.Count > 0 ? " for " + string.Join(" ", p.For) : "");

        /// <summary>How many metres across a plot here can be without lying over another, over a building that's always there, or out of the village.</summary>
        public static float Room(VillageDef d, float x, float z, string but, Func<string, float?> reach)
        {
            float room = d.Radius - new P3(x, 0f, z).Flat;
            foreach (PlotDef p in d.Plots.Where(p => !p.Around && !p.Outside && p.Name != but)) room = Math.Min(room, new P3(p.X - x, 0f, p.Z - z).Flat - p.Size / 2f);
            foreach (BuildDef b in d.AllBuilds)
            {
                float r = reach(b.File) ?? 0f;
                if (r < 12f) room = Math.Min(room, new P3(b.X - x, 0f, b.Z - z).Flat - r - 0.5f); // (a wall round everything isn't in the way)
            }
            return (float)Math.Max(0.0, Math.Floor(room * 20.0 + 1e-3) / 10.0);
        }

        /// <summary>The file with this plot in it: in the place of the one with that name, else after the last one, else before the first heading. plot null: without it.</summary>
        public static string Set(string text, string name, PlotDef plot)
        {
            string end = (text ?? "").Contains("\r\n") ? "\r\n" : "\n";
            List<string> lines = (text ?? "").Replace("\r\n", "\n").Split('\n').ToList();
            string Word(string line, int i) => VillageDef.Words(line.TrimStart('\uFEFF')) is List<string> w && i < w.Count ? w[i] : "";
            int at = lines.FindIndex(l => Word(l, 0).Equals("plot", StringComparison.OrdinalIgnoreCase) && Word(l, 1).Equals(name, StringComparison.OrdinalIgnoreCase));
            if (plot == null) { if (at >= 0) lines.RemoveAt(at); }
            else if (at >= 0) lines[at] = Line(plot);
            else
            {
                int head = lines.FindIndex(l => Array.IndexOf(Heads, Word(l, 0).ToLowerInvariant()) >= 0);
                if (head < 0) head = lines.Count;
                int last = lines.FindLastIndex(Math.Max(0, head - 1), l => Word(l, 0).Equals("plot", StringComparison.OrdinalIgnoreCase));
                if (last >= 0) lines.Insert(last + 1, Line(plot));
                else
                {
                    // not between a heading and the comment over it
                    while (head > 0 && lines[head - 1].TrimStart().StartsWith("#", StringComparison.Ordinal)) head--;
                    lines.Insert(head, Line(plot));
                }
            }
            return string.Join(end, lines);
        }

        private static readonly string[] Heads = { "stage", "path", "request", "errand", "worker", "building" };
    }
}
