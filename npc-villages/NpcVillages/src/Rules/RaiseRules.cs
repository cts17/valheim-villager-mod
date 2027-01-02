using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcVillages
{
    /// <summary>
    /// Making what stands better. Each stage of a village opens the next level; once it lacks nothing it could build for, it picks
    /// the building that's furthest behind and asks for what its next level takes. The old one comes down and the better one goes
    /// up in its place, as a building site like any other (GrowRules). A level there's no file for, or that there's no room for, is
    /// passed over.
    /// </summary>
    public static partial class VillageRules
    {
        /// <summary>
        /// The best level its buildings can have now. Where the village's file doesn't say ("level" in a stage): the last stage opens
        /// the last level, the one before it the one before that, and the village as it's found never more than the first.
        /// </summary>
        public static int OpenLevel(VillageDef d, VillageState s)
        {
            if (d.AllStages.Any(x => x.Level > 0)) return Math.Max(1, Stood(d, s).Max(x => x.Level));
            int stage = Clamp(s.Stage, d);
            return Math.Max(1, Math.Min(stage + 1, VillageDef.MostLevel - (d.Stages.Count - 1 - stage)));
        }

        private static BuildDef AsRaised(VillageDef d, VillageState s, BuildDef b) =>
            s.Better.TryGetValue(b.Id, out Raised r) ? b.As(r.File, r.Level, FileOf(d, b.Of, r.File)?.Sink ?? 0f) : b;

        private static FileDef FileOf(VillageDef d, string building, string file) => d.Building(building)?.Files.Find(f => f.Name == file);

        /// <summary>How a building that couldn't get better because of a player's things is kept in VillageState.Taken, beside the plots.</summary>
        private static string Spot(string id) => "^" + id;

        /// <summary>The next better file for one that stands, up to this level: the same look (house_1_stone, house_2_stone), else each in turn. Null when there's none it has room for.</summary>
        private static FileDef Better(VillageDef d, VillageState s, BuildDef b, int upto)
        {
            List<FileDef> all = d.Building(b.Of)?.Files.Where(f => f.Level > b.Level && f.Level <= upto && f.Reach >= 0f && f.Reach * 2f <= b.Size + 0.25f).ToList();
            if (all != null) all = Ways(b, all);
            if (all == null || all.Count == 0) return null;
            return Pick(d, s, b, all, all.Min(f => f.Level));
        }

        /// <summary>A house the mod drew only ever grows into what it was meant to become; anything else doesn't turn into one of those halfway, unless there's nothing else.</summary>
        private static List<FileDef> Ways(BuildDef b, List<FileDef> all)
        {
            if (HouseLines.Is(b.File)) return all.Where(f => HouseLines.Same(f.Name, b.File)).ToList();
            List<FileDef> files = all.Where(f => !HouseLines.Is(f.Name)).ToList();
            return files.Count > 0 ? files : all;
        }

        /// <summary>What it's making better now isn't taken down for it, but built on to.</summary>
        public static bool BuildsOn(VillageDef d, VillageState s) => s.Raising && AllBuilds(d, s).Find(x => x.Id == s.Site.Id) is BuildDef b && HouseLines.Same(b.File, s.Site.File);

        private static FileDef Pick(VillageDef d, VillageState s, BuildDef b, List<FileDef> all, int level)
        {
            List<FileDef> fit = all.Where(f => f.Level == level).ToList();
            string look = Look(b.Of, b.File);
            return fit.Find(f => look.Length > 0 && Look(b.Of, f.Name) == look) ?? fit[AllBuilds(d, s).Count(x => x.Of == b.Of && x.Id != b.Id && x.Level == level) % fit.Count];
        }

        private static string Look(string building, string file) => VillageDef.LevelIn(building, file) > 0 ? file.Substring(building.Length + 2).ToLowerInvariant() : "";

        /// <summary>Which building it would make better next: the lowest level first, then the one that has stood longest. Only one that's really up.</summary>
        public static bool ChooseBetter(VillageDef d, VillageState s, out Placed next, out int level)
        {
            next = new Placed();
            level = 0;
            if (!d.Grows) return false;
            int open = OpenLevel(d, s);
            foreach (BuildDef b in AllBuilds(d, s).Where(b => b.Of.Length > 0 && b.Level < open && s.Built.Contains(b.Id) && !s.Taken.Contains(Spot(b.Id))).OrderBy(b => b.Level))
            {
                FileDef f = Better(d, s, b, open);
                if (f == null) continue;
                next = ToRaise(s, b, f);
                level = f.Level;
                return true;
            }
            return false;
        }

        private static Placed ToRaise(VillageState s, BuildDef b, FileDef f) => new Placed { Id = b.Id, Kind = b.Of, Plot = s.Added.Find(a => a.Id == b.Id).Plot ?? "", File = f.Name };

        /// <summary>What's being built next, as a "build" line would say it. Null when the village's file doesn't have it any more.</summary>
        public static BuildDef SiteBuild(VillageDef d, VillageState s)
        {
            if (!s.HasSite) return null;
            if (!s.Raising) return AsBuild(d, s.Site);
            BuildDef b = AllBuilds(d, s).Find(x => x.Id == s.Site.Id);
            FileDef f = b == null ? null : FileOf(d, b.Of, s.Site.File);
            return f == null ? null : b.As(f.Name, s.SiteLevel, f.Sink);
        }

        /// <summary>For npcv_upgrade: begins on it now, for nothing, done in so many seconds. which: an id, a kind or a plot; level 0: the next there is. What's wrong, or null.</summary>
        public static string Raise(VillageDef d, VillageState s, string which, int level, double now, double seconds)
        {
            if (!d.Grows) return $"A {d.Kind} village doesn't build one by one, so it makes nothing better either.";
            if (s.Building) return $"They're busy with the {s.Site.Kind}. npcv_skip finishes that.";
            bool Is(string x) => x != null && x.Equals(which, StringComparison.OrdinalIgnoreCase);
            List<BuildDef> all = AllBuilds(d, s).Where(b => b.Of.Length > 0).ToList();
            List<BuildDef> named = all.Where(b => Is(b.Id) || Is(b.Of) || Is(s.Added.Find(a => a.Id == b.Id).Plot)).ToList();
            if (named.Count == 0) return $"There's no {which} here that can get better. There's {string.Join(", ", all.Select(b => b.Id))}.";
            named = named.Where(b => s.Built.Contains(b.Id)).OrderBy(b => b.Level).ToList();
            if (named.Count == 0) return $"The {which} isn't up yet.";
            foreach (BuildDef b in named)
            {
                FileDef f = level == 0 ? Better(d, s, b, VillageDef.MostLevel) : null;
                if (level > 0 && level != b.Level)
                {
                    List<FileDef> fit = d.Building(b.Of).Files.Where(x => x.Level == level && x.Reach >= 0f && x.Reach * 2f <= b.Size + 0.25f).ToList();
                    fit = Ways(b, fit);
                    if (fit.Count > 0) f = Pick(d, s, b, fit, level);
                }
                if (f == null) continue;
                Aim(s, ToRaise(s, b, f), f.Level);
                s.SiteFrom = Math.Max(now, 1e-3);
                s.SiteTo = s.SiteFrom + seconds;
                s.Built.Remove(b.Id);
                return null;
            }
            BuildDef one = named[0];
            List<FileDef> files = d.Building(one.Of).Files.Where(f => f.Reach >= 0f && (level > 0 ? f.Level == level : f.Level > one.Level)).ToList();
            files = Ways(one, files);
            if (files.Count == 0 && HouseLines.Is(one.File)) return $"The {one.Id} ({one.File}) is at level {one.Level}, and {(level > 0 ? $"has no level {level}" : "that's all it will become")}.";
            return files.Count == 0 ? $"There's no file for that: it would be {one.Of}_{(level > 0 ? level : Math.Min(one.Level + 1, VillageDef.MostLevel))}.blueprint. The {one.Id} is at level {one.Level}."
                : $"{files[0].Name} is {(files[0].Reach * 2f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} m across, and where the {one.Id} stands there's room for {one.Size.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)}.";
        }

        private static IEnumerable<string> Drawn(BuildingDef b, int level)
        {
            List<FileDef> all = b.Files.Where(f => f.Level == level && f.Reach >= 0f && HouseLines.Is(f.Name)).ToList();
            string M(float reach) => (reach * 2f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            if (all.Count > 0) yield return $"{all.Count} versions of {HouseLines.Design} ({M(all.Min(f => f.Reach))} to {M(all.Max(f => f.Reach))} m)";
        }

        /// <summary>For npcv_levels: a line for each building, then what doesn't fit.</summary>
        public static List<string> LevelWords(VillageDef d, VillageState s, List<string> wrong)
        {
            if (!d.Grows) return new List<string> { $"A {d.Kind} village doesn't build one by one, so its buildings have no levels." };
            var l = new List<string> { $"Open now: up to level {OpenLevel(d, s)} of {VillageDef.MostLevel}. A level without a file is passed over." };
            foreach (BuildingDef b in d.Buildings)
                l.Add($"  {b.Name}: " + string.Join("; ", Enumerable.Range(1, VillageDef.MostLevel).Select(n => $"{n}: " + string.Join(", ", b.Files.Where(f => f.Level == n && !HouseLines.Is(f.Name)).Select(f => f.Reach < 0f ? $"no {f.Name}.blueprint" : $"{f.Name} ({(f.Reach * 2f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} m)").Concat(Drawn(b, n)).DefaultIfEmpty($"no {b.Name}_{n}.blueprint")))));
            l.AddRange(wrong.Select(w => "Too big: " + w));
            return l;
        }

        /// <summary>For npcv_rebuild: a building whose file isn't used any more (the stand-in, once there's a real one) takes a file of the same level that is.</summary>
        public static void Renew(VillageDef d, VillageState s, string id)
        {
            BuildDef b = AllBuilds(d, s).Find(x => x.Id == id);
            if (b == null || b.Of.Length == 0 || FileOf(d, b.Of, b.File) is FileDef had && had.Reach >= 0f) return;
            List<FileDef> fit = d.Building(b.Of).Files.Where(f => f.Level == b.Level && f.Reach >= 0f && f.Reach * 2f <= b.Size + 0.25f).ToList();
            if (fit.Count == 0) return;
            string file = Pick(d, s, b, fit, b.Level).Name;
            int i = s.Added.FindIndex(a => a.Id == id);
            if (s.Better.TryGetValue(id, out Raised r)) s.Better[id] = new Raised { Level = r.Level, File = file };
            else if (i >= 0) s.Added[i] = new Placed { Id = id, Kind = b.Of, Plot = s.Added[i].Plot, File = file };
        }
    }

    public static class RaiseRules
    {
        /// <summary>This much of the time the old building is coming down; in the rest the better one goes up.</summary>
        public const double Down = 0.2;

        /// <summary>How many pieces of the old one still stand, counted from the ground up: the roof goes first.</summary>
        public static int Left(int pieces, double part) => part >= Down ? 0 : Math.Max(0, Math.Min(pieces, (int)Math.Ceiling(pieces * (1.0 - part / Down) - 1e-6)));

        /// <summary>How far the better one is.</summary>
        public static double Up(double part) => Math.Max(0.0, Math.Min(1.0, (part - Down) / (1.0 - Down)));
    }
}
