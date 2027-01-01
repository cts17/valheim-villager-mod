using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NpcVillages.Tests
{
    /// <summary>steading.village with the finished buildings: every look and level where it can come, and the ground and shore outside.</summary>
    internal static class SteadingTests
    {
        private const double Day = 1800;
        private static readonly string Dir = T.Folder("NpcVillages/starters");
        private static readonly Dictionary<string, Blueprint> Files = Directory.GetFiles(Dir, "*.blueprint").ToDictionary(Path.GetFileNameWithoutExtension, f => Blueprint.Read(File.ReadAllText(f)));
        private static bool Crop(string p) => p.StartsWith("sapling", StringComparison.Ordinal);
        private static FarmPlan Plan(BuildDef b) => FarmPlan.Of(Files[b.File], Crop);
        private static VillageDef Def()
        {
            VillageDef d = VillageDef.Read("steading", File.ReadAllText(Path.Combine(Dir, "steading.village"))); T.Eq("", string.Join("|", d.Problems), "problems");
            d.Find(Files.Keys); T.Eq("", string.Join("|", d.Measure(n => Files.TryGetValue(n, out Blueprint b) ? b.Reach : (float?)null, n => Files.TryGetValue(n, out Blueprint b) ? b.Sink : 0f)), "sizes"); return d;
        }
        private static LandMap Map(Func<float, float, float> ground) { var m = new LandMap(LandRules.Far) { Water = 30f }; for (int i = 0; i < m.Count; i++) { P3 p = m.At(i); m.Set(i, ground(p.X, p.Z)); } return m; }
        private static LandRules.Look Run(LandRules.Look l) { while (l.Step()) { } return l; }

        /// <summary>As the marker does it: for each plot outside, room for whatever may come there.</summary>
        private static List<string> Sites(VillageDef d, VillageState s, LandMap m)
        {
            var no = new List<string>();
            foreach (PlotDef p in d.Plots.Where(p => p.Outside && !s.Out.ContainsKey(p.Name)))
            {
                List<FileDef> fit = d.Buildings.Where(b => b.Most > 0 && VillageRules.MayStand(b, p)).SelectMany(b => VillageRules.Looks(d, s, b, p)).ToList(); T.True(fit.Count > 0, "something fits on " + p.Name);
                Blueprint big = fit.Select(f => Files[f.Name]).OrderBy(f => -f.Reach).First(); float reach = fit.Max(f => f.Reach);
                LandRules.Look l = Run(p.Shore ? LandRules.Dock(d, s, m, FarmPlan.Of(big, Crop), reach, fit.Min(f => Files[f.Name].Sink)) : LandRules.Farm(d, s, m, FarmPlan.Of(big, Crop), reach));
                if (l.Found) s.Out[p.Name] = l.Spot; else no.Add(p.Name);
            }
            return no;
        }

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string n, Action a) => tests.Add(new KeyValuePair<string, Action>("Steading: " + n, a));

            Add("every level of every look has a file, a sink and a plot", () =>
            {
                VillageDef d = Def();
                foreach (KeyValuePair<string, int> want in new Dictionary<string, int> { ["house"] = 4, ["smithy"] = 2, ["tavern"] = 2, ["dock"] = 2, ["church"] = 2, ["farm"] = 2, ["guardhouse"] = 2 })
                    foreach (int level in new[] { 1, 2 })
                    {
                        List<FileDef> there = d.Building(want.Key).Files.Where(f => f.Level == level).ToList(); T.Eq(want.Value, there.Count, want.Key + " level " + level);
                        foreach (FileDef f in there) { T.True(d.Plots.Exists(p => VillageRules.MayStand(d.Building(want.Key), p) && VillageRules.Fits(f, p)), f.Name + " fits"); T.Near(Files[f.Name].Sink, f.Sink, f.Name + " sink"); }
                    }
                T.Eq(0, VillageDef.Read("meadows", File.ReadAllText(Path.Combine(Dir, "meadows.village"))) is VillageDef old && Found(old) ? 0 : 1, "the old villages keep their own houses");
                bool Found(VillageDef x) { x.Find(Files.Keys); return x.Building("house").Files.Single().Name == "house" && x.Building("farm").Files.Single().Name == "farm"; }
            });
            Add("nobody stands in a wall, whichever house comes where", () =>
            {
                VillageDef d = Def();
                List<PersonDef> people = d.AllPeople.Concat(d.AllStages.SelectMany(s => s.Moves)).ToList();
                foreach (PlotDef p in d.Plots.Where(p => !p.Outside))
                    foreach (BuildingDef b in d.Buildings.Where(b => b.Most > 0 && VillageRules.MayStand(b, p)))
                        foreach (FileDef f in b.Files.Where(f => VillageRules.Fits(f, p)))
                            foreach (BlueprintPart part in Files[f.Name].Parts.Where(q => q.Pos.Y - f.Sink > -0.2f && q.Pos.Y - f.Sink < 2.5f))
                            {
                                P3 at = Turn.Yaw(p.Turn) * part.Pos + new P3(p.X, 0f, p.Z);
                                foreach (PersonDef x in people) T.True(new P3(x.X - at.X, 0f, x.Z - at.Z).Flat > 1f, $"{x.Slot} stands in {f.Name} on {p.Name}");
                                T.True(at.Flat < (p.Around ? d.Radius : 24.6f), $"{f.Name} on {p.Name} reaches the wall"); if (!p.Around) T.False(Math.Abs(at.X) < 2.2f && at.Z > 3f, $"{f.Name} on {p.Name} stands in the way in");
                            }
            });
            Add("the yards of the finished farms", () =>
            {
                foreach (string f in new[] { "farm_1_boars", "farm_2_boars", "farm_1_crops", "farm_2_crops" })
                {
                    FarmPlan p = FarmPlan.Of(Files[f], Crop); T.Eq(0, p.Gates.Count, f + ": its gates lead into its own yards");
                    Console.WriteLine($"  ({f}: {p.Pens.Count} yards for animals{string.Concat(p.Pens.Select(a => $", {a.W:0.#} by {a.L:0.#}"))}; {p.Beds.Count} crops)");
                    if (f.EndsWith("boars")) T.Eq(f[5] - '0', p.Pens.Count, f + ": its pens"); else T.True(p.Beds.Count > 10, f + " has crops");
                }
            });
            Add("a dock on a shore, its hut on land and its piles in the water", () =>
            {
                foreach (string id in new[] { "a", "b", "c", "d", "e", "f" })
                    foreach (float slope in new[] { 0.12f, 0.2f, 0.3f })
                    {
                        VillageDef d = Def(); VillageState s = VillageRules.Found(id); LandMap m = Map((x, z) => Math.Max(25.5f, Math.Min(33f, 30f + (48f - x - 0.2f * z) * slope)));
                        List<string> no = Sites(d, s, m); T.False(no.Contains("landing"), $"a dock for {id} on a slope of {slope}");
                        OutSpot o = s.Out["landing"]; T.True(VillageRules.Place(d, s, d.Building("dock"), out Placed p), "a place"); BuildDef b = VillageRules.AsBuild(d, s, p);
                        foreach (int level in new[] { 1, 2 })
                        {
                            BlueprintPart[] parts = Files[p.File.Replace("_1_", "_" + level + "_")].Parts.ToArray(); float sink = Files[p.File.Replace("_1_", "_" + level + "_")].Sink;
                            foreach (BlueprintPart q in parts) { P3 at = LandRules.Turned(q.Pos.X, q.Pos.Z, o.Turn) + new P3(o.X, 0f, o.Z); T.True(at.Flat > d.Radius, "outside"); if (q.Pos.Y < 0.1f) T.True(o.Y + q.Pos.Y - sink < m.Height(at.X, at.Z) + 0.6f, $"{q.Prefab} reaches the sea bed"); }
                        }
                        T.True(o.Y > 30.8f && o.Y < 32.1f, "a little over the water: " + o.Y);
                    }
            });
            Add("no shore, no dock: and nobody asks for it", () =>
            {
                VillageDef d = Def(); VillageState s = VillageRules.Found("a"); T.Eq("landing", string.Join(",", Sites(d, s, Map((x, z) => 35f))), "only that");
                s.Shore = 0; Whole(d, s, Map((x, z) => 35f)); T.False(s.Added.Exists(a => a.Kind == "dock"), "no dock"); T.False(VillageRules.Lacks(d, s).Exists(l => l.Need.Name == "landing"), "not missed");
            });
            Add("the whole village on hills by the sea, with everything outside clear of everything else", () =>
            {
                foreach (string path in new[] { "farming", "crafting", "fighting" })
                {
                    VillageDef d = Def(); VillageState s = VillageRules.Found(path); LandMap m = Map((x, z) => Math.Max(25f, 34f + 1.5f * (float)Math.Sin(x / 17f) * (float)Math.Cos(z / 21f) - Math.Max(0f, -z - 40f) * 0.25f));
                    var watch = System.Diagnostics.Stopwatch.StartNew(); List<string> no = Sites(d, s, m); long took = watch.ElapsedMilliseconds; T.Eq("", string.Join(",", no), "a place for all");
                    s.Shore = 1; Whole(d, s, m, path);
                    List<KeyValuePair<PlotDef, OutSpot>> o = s.Out.Select(x => new KeyValuePair<PlotDef, OutSpot>(d.Plot(x.Key), x.Value)).ToList();
                    for (int i = 0; i < o.Count; i++)
                    {
                        P3 at = new P3(o[i].Value.X, 0f, o[i].Value.Z); float r = Reach(o[i].Key);
                        for (int j = 0; j < i; j++) T.True((new P3(o[j].Value.X, 0f, o[j].Value.Z) - at).Flat > r + Reach(o[j].Key), $"{o[i].Key.Name} and {o[j].Key.Name}");
                        foreach (Area a in s.Land.Where(a => o[i].Key.Name != "farmland")) T.True(a.Off(at) > r - 0.01f, $"{o[i].Key.Name} and {a.Save()}");
                        if (o[i].Key.Name == "farmland") foreach (Area a in s.Land) foreach (P3 q in Plan(VillageRules.AllBuilds(d, s).Find(b => b.Of == "farm")).Low) T.False(a.Holds(LandRules.Turned(q.X, q.Z, o[i].Value.Turn) + at, -0.8f), "the farm stands in " + a.Save());
                    }
                    float Reach(PlotDef p) => s.Added.Where(a => a.Plot == p.Name).Select(a => Files[a.File].Reach).DefaultIfEmpty(1f).Max();
                    T.Eq("", string.Join(",", VillageRules.Lacks(d, s).Select(l => l.Need.Name)), "lacks nothing"); T.True(s.Land.Any(a => !a.Pasture) && s.Land.Any(a => a.Pasture), "fields and a pasture");
                    T.True(s.Added.Count(a => a.Kind == "house") >= 2, "houses: " + string.Join(",", s.Added.Select(a => a.Id)) + " for " + VillageRules.Heads(d, s)); T.True(s.Added.Where(a => a.Kind == "house").Select(a => a.File).Distinct().Count() == s.Added.Count(a => a.Kind == "house"), "each another look");
                    Console.WriteLine($"  ({path}: places found in {took} ms; {string.Join("; ", o.Select(x => $"{x.Key.Name} {new P3(x.Value.X, 0f, x.Value.Z).Flat:0} m"))}; {s.Land.Count} pieces of land)");
                }
            });
            Add("what stands gets its second level, the same look", () =>
            {
                VillageDef d = Def(); VillageState s = VillageRules.Found("x"); LandMap m = Map((x, z) => z < -44f ? 30f + (z + 46f) * 0.2f : 34f); Sites(d, s, m); s.Shore = 1; Whole(d, s, m, "crafting");
                for (int i = 0; i < 60; i++) { VillageRules.Skip(d, s); foreach (BuildDef b in VillageRules.Builds(d, s)) s.Built.Add(b.Id); }
                foreach (Placed a in s.Added.Where(a => a.File.Contains("_1_"))) { BuildDef now = VillageRules.AllBuilds(d, s).Find(b => b.Id == a.Id); T.Eq(a.File.Replace("_1_", "_2_"), now.File, a.Id); T.Near(Files[now.File].Sink, now.Sink, "its own sink: " + now.File); }
            });
            Add("builders at a dock stay on land, and so do the poles", () =>
            {
                foreach (string f in Files.Keys.Where(k => k.StartsWith("dock_")))
                {
                    float edge = FarmPlan.Of(Files[f], Crop).Edge; T.True(edge < 3f && edge > -5f, f + ": its edge at " + edge);
                    foreach (BlueprintPart p in Files[f].Parts) T.True(SiteRules.Stand(Files[f], p.Pos, false, edge).Z < edge, f);
                    foreach (SiteRules.Prop p in SiteRules.Props(Files[f], false, edge)) T.True(p.Part.Pos.Z < edge, f + " " + p.Part.Prefab);
                }
            });
        }

        private static void Whole(VillageDef d, VillageState s, LandMap m, string path = "farming")
        {
            void Settle()
            {
                foreach (BuildDef b in VillageRules.Builds(d, s)) s.Built.Add(b.Id);
                for (int n = 0; LandRules.More(d, s, Plan) && n < 20; n++) { LandRules.Look l = Run(LandRules.Next(d, s, m, Plan)); if (!l.Found) break; LandRules.Add(s, l.Area); s.Land.Last().Laid = true; }
            }
            foreach (RequestDef r in d.Requests) s.Did[r.Id] = 0;
            foreach (ErrandDef e in d.Errands) s.Did[e.Id] = 0;
            for (int i = 0; i < 100 && VillageRules.Next(d, s) != null; i++) { VillageRules.SkipStage(d, s); Settle(); }
            T.True(VillageRules.Pick(d, s, path, 0, Day), "picks " + path); VillageRules.SkipStage(d, s); Settle();
            for (int i = 0; i < 200 && VillageRules.Lacks(d, s).Count > 0 && VillageRules.Skip(d, s); i++) Settle();
        }
    }
}
