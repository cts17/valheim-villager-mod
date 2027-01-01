using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NpcVillages.Tests
{
    /// <summary>
    /// The files that come with the mod. Put your own .village and .blueprint files in NpcVillages/starters and these tests look
    /// them over too: whether every line can be read, every building is there, and no two of them stand in each other.
    /// </summary>
    internal static class StarterTests
    {
        /// <summary>One building on each plot.</summary>
        private static IEnumerable<BuildDef> OnPlots(VillageDef d)
        {
            foreach (PlotDef p in d.Plots.Where(p => !p.Outside))
            {
                BuildingDef b = d.Buildings.Where(x => x.Most > 0 && VillageRules.MayStand(x, p) && x.Files.Exists(f => VillageRules.Fits(f, p))).OrderByDescending(x => x.Files.Max(f => f.Reach)).FirstOrDefault();
                T.True(b != null, "nothing fits on plot " + p.Name);
                yield return VillageRules.AsBuild(d, VillageRules.Found("a"), new Placed { Id = b.Name + "." + p.Name, Kind = b.Name, Plot = p.Name, File = b.Files.Where(f => VillageRules.Fits(f, p)).OrderByDescending(f => f.Reach).First().Name });
            }
        }

        /// <summary>However big the building is: a plot is clear of what's always there, and nobody lives on one. And every stage can be reached.</summary>
        private static void Plots(VillageDef d, Func<string, Blueprint> plan)
        {
            foreach (PlotDef p in d.Plots.Where(p => !p.Around && !p.Outside))
                foreach (BuildDef b in d.AllBuilds)
                    T.True(new P3(b.X - p.X, 0f, b.Z - p.Z).Flat > plan(b.File).Reach + p.Size / 2f, $"plot {p.Name} lies over the {b.Id}");
            if (!d.Grows) return;
            foreach (string path in d.Paths.Select(p => p.Key).DefaultIfEmpty(""))
            {
                VillageState s = VillageRules.Found("a");
                s.Shore = 1;
                foreach (PlotDef p in d.Plots.Where(p => p.Outside)) s.Out[p.Name] = new OutSpot { Z = 45f }; // (where they go is LandTests' and SteadingTests')
                foreach (RequestDef r in d.Requests) s.Did[r.Id] = 0; // everyone who can come to live there has
                foreach (ErrandDef e in d.Errands) s.Did[e.Id] = 0;
                for (int i = 0; i < 100 && VillageRules.Next(d, s) != null; i++) VillageRules.SkipStage(d, s);
                if (path.Length > 0) { T.True(VillageRules.Pick(d, s, path, 0, 1800), "picks " + path); VillageRules.SkipStage(d, s); }
                while (VillageRules.Skip(d, s)) { }
                T.Eq("", string.Join(", ", VillageRules.Lacks(d, s).Select(l => $"{l.Need.Name} {l.Have} of {l.Want}")), "still short of, at the end of " + path);
            }
        }

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            string dir = T.Folder("NpcVillages/starters");
            Blueprint Plan(string file)
            {
                string path = Path.Combine(dir, file + ".blueprint");
                T.True(File.Exists(path), "there's no " + file + ".blueprint");
                return Blueprint.Read(File.ReadAllText(path));
            }
            foreach (string f in Directory.GetFiles(dir, "*.blueprint"))
                tests.Add(new KeyValuePair<string, Action>("Starter file " + Path.GetFileName(f), () =>
                {
                    Blueprint b = Blueprint.Read(File.ReadAllText(f));
                    T.Eq("", string.Join("; ", b.Problems), "problems");
                    T.True(b.Parts.Count > 0, "has pieces");
                }));
            foreach (string f in Directory.GetFiles(dir, "*.village"))
                tests.Add(new KeyValuePair<string, Action>("Starter file " + Path.GetFileName(f), () =>
                {
                    VillageDef d = VillageDef.Read(Path.GetFileNameWithoutExtension(f), File.ReadAllText(f));
                    T.Eq("", string.Join("; ", d.Problems), "problems");
                    d.Find(Directory.GetFiles(dir, "*.blueprint").Select(Path.GetFileNameWithoutExtension));
                    T.Eq("", string.Join("; ", d.Measure(name => File.Exists(Path.Combine(dir, name + ".blueprint")) ? Plan(name).Reach : (float?)null)), "sizes");
                    foreach (string file in d.AllFiles.Where(x => d.Building(x) == null || !d.Building(x).Files.Exists(y => !y.Plain))) Plan(file); // (the plain one is only for a building without others)
                    Plots(d, Plan);
                    // only one path is ever built: each is looked at with everything else, not with the others
                    foreach (StageDef path in d.Paths.DefaultIfEmpty())
                    {
                    List<BuildDef> not = d.Paths.Where(p => p != path).SelectMany(p => p.Builds).ToList();
                    List<PersonDef> away = d.Paths.Where(p => p != path).SelectMany(p => p.People.Concat(p.Moves)).ToList();
                    var stood = new List<KeyValuePair<string, P3>>();
                    // (what may come on the plots: each kind on its plot, the first that fits where several may)
                    foreach (BuildDef b in d.AllBuilds.Except(not).Concat(OnPlots(d)))
                    {
                        List<P3> parts = Plan(b.File).Parts.Select(p => Turn.Yaw(b.Turn) * p.Pos + new P3(b.X, 0f, b.Z)).ToList();
                        foreach (P3 p in parts)
                        {
                            T.True(p.Flat <= d.Radius, $"{b.Id} reaches out of the village at {p}");
                            foreach (KeyValuePair<string, P3> o in stood) T.True((o.Value - p).Flat > 1.1f, $"{b.Id} stands in {o.Key} at {p}");
                        }
                        stood.AddRange(parts.Select(p => new KeyValuePair<string, P3>(b.Id, p)));
                    }
                    foreach (PersonDef p in d.AllPeople.Concat(d.AllStages.SelectMany(s => s.Moves)).Except(away))
                    {
                        T.True(new P3(p.X, 0f, p.Z).Flat <= d.Radius, p.Slot + " lives outside");
                        foreach (KeyValuePair<string, P3> o in stood.Where(o => o.Value.Y > 0.4f && o.Value.Y < 2.5f))
                            T.True((o.Value - new P3(p.X, 0f, p.Z)).Flat > 0.9f, $"{p.Slot} stands in a wall of {o.Key}");
                    }
                    T.True(new P3(d.PostX, 0f, d.PostZ).Flat <= d.Radius, "the post stands outside");
                    foreach (KeyValuePair<string, P3> o in stood) T.True((o.Value - new P3(d.PostX, 0f, d.PostZ)).Flat > 1f, "the post stands in " + o.Key);
                    }
                }));
        }
    }
}
