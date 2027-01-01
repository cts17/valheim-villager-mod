using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NpcVillages.Tests
{
    /// <summary>The farm outside the wall, and its fields and pastures (LandRules).</summary>
    internal static class LandTests
    {
        private const double Day = 1800;
        private const string Sample = @"
name Hamlet
radius 28
days 1
need beds each 1
need food
plot farmland outside size 25 for farm
plot meadow at -12 0 size 12 for farm field
plot east at 12 0 size 9
stage Camp
build hut as hut1 at 0 9
person elder elder at 0 2
person anna villager at 3 3
person bob villager at 3 4
worker bob
kind field
in field
in farm
stage Fed
want food 1
stage Safe
bring DeerHide 4
building hut
gives beds 9
most 0
building farm
gives food 1
bring Wood 20
most 1
days 0.5
fields 20
pasture 3 Boar
level 2
fields 50
level 3
fields 70
pasture 6 Deer
building field
gives food 1
most 0
";
        /// <summary>A house of 6 by 4 with a gate on its left (x) and one on its right. left, right: whether a crop stands there. reach: of its walls.</summary>
        private static string House(bool left, bool right, float x = 4.2f, bool gates = true, float deep = 2f)
        {
            string P(string n, float px, float y, float pz, float yaw = 0f) => FormattableString.Invariant($"{n};B;{px};{y};{pz};0;{Math.Sin(yaw * Math.PI / 360)};0;{Math.Cos(yaw * Math.PI / 360)};;1;1;1\n");
            string s = "#Pieces\n";
            for (float a = -x + 1.2f; a <= x - 1.1f; a += 1f) s += P("woodwall", a, 1, -deep) + P("woodwall", a, 1, deep) + P("wood_floor", a, 0, 0);
            if (gates) s += P("wood_fence_gate", -x, 0, 0, 90) + P("wood_fence_gate", x, 0, 0, 90);
            if (left) s += P("sapling_turnip", -x + 0.5f, 0, 1.5f);
            if (right) s += P("sapling_carrot", x - 0.5f, 0, 1.5f);
            return s;
        }
        private static bool Crop(string p) => p.StartsWith("sapling", StringComparison.Ordinal);
        private sealed class World0
        {
            public VillageDef D; public VillageState S; public Dictionary<string, Blueprint> Files; public Func<float, float, float> Ground = (x, z) => 35f; public Action<LandMap> More = m => { };
            public FarmPlan Plan(BuildDef b) => Files.TryGetValue(b.File, out Blueprint p) ? FarmPlan.Of(p, Crop) : null;
            public LandMap Map() { var m = new LandMap(LandRules.Far) { Water = 30f }; for (int i = 0; i < m.Count; i++) { P3 p = m.At(i); m.Set(i, Ground(p.X, p.Z)); } More(m); return m; }
            public static LandRules.Look Run(LandRules.Look l) { while (l.Step()) { } return l; }
            public bool Site() { LandRules.Look l = Run(LandRules.Farm(D, S, Map(), FarmPlan.Of(Files.OrderBy(f => f.Key).First(f => f.Key.StartsWith("farm")).Value, Crop), Files.Where(f => f.Key.StartsWith("farm")).Max(f => f.Value.Reach))); if (l.Found) S.Out["farmland"] = l.Spot; return l.Found; }
            public bool Next() { LandRules.Look l = Run(LandRules.Next(D, S, Map(), Plan)); if (!l.Found) return false; LandRules.Add(S, l.Area); S.Land.Last().Laid = true; return true; }
            public int All() { int n = 0; while (LandRules.More(D, S, Plan) && Next()) T.True(++n < 20, "no end to it"); return n; }
            public void Stand() { foreach (BuildDef b in VillageRules.Builds(D, S)) S.Built.Add(b.Id); }
            public void Farm(int level = 1) { S.Added.RemoveAll(a => a.Kind == "farm"); T.True(VillageRules.Place(D, S, D.Building("farm"), out Placed p), "a place"); S.Added.Add(p); if (level > 1) S.Better[p.Id] = new Raised { Level = level, File = "farm_" + level }; Stand(); }
            public BuildDef TheFarm => VillageRules.AllBuilds(D, S).Find(b => b.Of == "farm");
            public void Fine()
            {
                foreach (Area a in S.Land)
                {
                    T.True(LandRules.Good(D, Map(), a, S.Land.Where(b => b != a), new KeyValuePair<P3, float>[0], out _), "good ground: " + a.Save());
                    FarmPlan p = Plan(TheFarm); BuildDef f = TheFarm;
                    if (f.Out) foreach (P3 q in p.Low) { P3 at = LandRules.Turned(q.X, q.Z, f.Turn) + new P3(f.X, 0, f.Z); T.False(a.Holds(at, -0.85f), "the farm stands in it: " + a.Save()); }
                }
            }
        }
        private static World0 Make(string text = Sample, params KeyValuePair<string, string>[] files)
        {
            var w = new World0 { Files = (files.Length > 0 ? files : new[] { F("farm_1", House(true, false)) }).ToDictionary(f => f.Key, f => Blueprint.Read(f.Value)) };
            w.Files["hut"] = Blueprint.Read("#Pieces\nbed;B;0;0;0;0;0;0;1;;1;1;1\nbed;B;2;0;2;0;0;0;1;;1;1;1"); w.Files["field"] = w.Files["hut"];
            w.D = VillageDef.Read("hamlet", text); T.Eq("", string.Join("|", w.D.Problems), "problems"); w.D.Find(w.Files.Keys); T.Eq("", string.Join("|", w.D.Measure(n => w.Files.TryGetValue(n, out Blueprint b) ? b.Reach : (float?)null)), "sizes");
            w.S = VillageRules.Found("a"); VillageRules.Tick(w.D, w.S, 1, Day, 0, 0); w.Stand(); return w;
        }
        private static KeyValuePair<string, string> F(string name, string text) => new KeyValuePair<string, string>(name, text);

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string n, Action a) => tests.Add(new KeyValuePair<string, Action>("Land: " + n, a));

            Add("the words for it", () =>
            {
                VillageDef d = Make().D; BuildingDef f = d.Building("farm"); T.True(d.Plot("farmland").Outside, "outside"); T.True(f.HasLand, "land"); T.False(d.Building("hut").HasLand, "none");
                T.Near(20f, f.LandOf(1).Fields, "1"); T.Near(50f, f.LandOf(2).Fields, "2"); T.Eq(3, f.LandOf(2).Animals, "as before"); T.Eq("6 Deer", f.LandOf(3).Animals + " " + f.LandOf(3).Animal, "3"); T.Near(70f, f.LandOf(3).Fields, "3");
                T.Eq("plot farmland outside size 25 for farm", PlotRules.Line(d.Plot("farmland")), "as a line");
                T.Eq(1, VillageDef.Read("x", "need a\nplot p outside size 20\nplot q at 0 0\nstage A\nbuilding b\ngives a 1").Problems.Count(p => p.Contains("outside")), "for what?");
            });
            Add("gates in the outer edge, and what they're for", () =>
            {
                FarmPlan p = FarmPlan.Of(Blueprint.Read(House(true, false)), Crop); T.Eq(2, p.Gates.Count, "two");
                Gate l = p.Gates.Find(g => g.At.X < 0), r = p.Gates.Find(g => g.At.X > 0); T.True(l.Field, "a crop beside it"); T.Eq("sapling_turnip", l.Crop, "and that's what grows"); T.Near(270f, l.Turn, "to the left"); T.False(r.Field, "a pasture"); T.Near(90f, r.Turn, "to the right"); T.Eq(1, p.Beds.Count, "crops in it grow");
                T.Eq(0, FarmPlan.Of(Blueprint.Read(House(true, false, 4.2f, false)), Crop).Gates.Count, "none");
                string inside = "#Pieces\nwood_fence_gate;B;0;0;0;0;0;0;1;;1;1;1\nwood_gate;B;0;0;5;0;0;0;1;;1;1;1\n" + string.Concat(new[] { "0;1;4", "0;1;-4", "4;1;0", "-4;1;0" }.Select(x => $"woodwall;B;{x};0;0;0;1;;1;1;1\n")); T.Eq(0, FarmPlan.Of(Blueprint.Read(inside), Crop).Gates.Count, "one between walls isn't, nor a big wooden gate");
                string edge = "#Pieces\n" + string.Concat(Enumerable.Range(-3, 7).Where(i => i != 1).Select(i => $"wood_fence;B;{i * 2};0;3;0;0;0;1;;1;1;1\n")) + "wood_fence_gate;B;2;0;3;0;0;0;1;;1;1;1\nwoodwall;B;0;1;-4;0;0;0;1;;1;1;1\nwoodwall;B;2;1;-4;0;0;0;1;;1;1;1"; T.Near(0f, FarmPlan.Of(Blueprint.Read(edge), Crop).Gates.Single().Turn % 360f, "out of the yard, not into it");
                foreach (string file in new[] { "farm" }) { FarmPlan s = FarmPlan.Of(Blueprint.Read(File.ReadAllText(Path.Combine(T.Folder("NpcVillages/starters"), file + ".blueprint"))), Crop); T.Eq("field,pasture", string.Join(",", s.Gates.Select(g => g.Field ? "field" : "pasture").OrderBy(x => x)), "the stand-in"); }
            });
            Add("the farm goes outside, and its land begins at its gates", () =>
            {
                World0 w = Make(); T.True(VillageRules.Place(w.D, w.S, w.D.Building("farm"), out Placed p), "before that's known"); T.Eq("meadow", p.Plot, "inside"); T.False(VillageRules.Place(w.D, w.S, w.D.Building("farm"), out _, "farmland"), "no place yet");
                T.True(w.Site(), "a place"); w.Farm(); BuildDef f = w.TheFarm; T.True(f.Out, "outside"); T.Near(35f, f.Y, "on its ground"); T.True(new P3(f.X, 0, f.Z).Flat > 28f + 4f, "clear of the village");
                T.Eq(2, w.All(), "a field and a pasture"); w.Fine(); T.True(LandRules.Joined(w.S, f, w.Plan(f).Gates[0]) && LandRules.Joined(w.S, f, w.Plan(f).Gates[1]), "both at their gates"); T.Eq("sapling_turnip", w.S.Land.Find(a => !a.Pasture).Crop, "the gate's crop");
                T.Near(80f, LandRules.Fields(w.D, w.S), "for four at least"); T.True(w.S.Land.Where(a => !a.Pasture).Sum(a => a.Size) >= 60f, "enough"); T.Eq("3", string.Join(",", LandRules.Herd(w.D, w.S, out string kind).Values), "animals"); T.Eq("Boar", kind, "boars");
                VillageState again = VillageState.Read(w.S.Save()); T.Eq(w.S.Save(), again.Save(), "saved"); T.Eq(string.Join("|", w.S.Land.Select(a => a.Save())), string.Join("|", again.Land.Select(a => a.Save())), "the same land"); T.Near(f.Turn, VillageRules.AllBuilds(w.D, again).Find(b => b.Of == "farm").Turn, "the same place");
                T.True(VillageRules.FieldPlaces(w.D, w.S, w.D.Workers[0]).Exists(b => b.Of == "farm"), "where the farmer works");
            });
            Add("more people and a better farm: more land, and what's there stays", () =>
            {
                World0 w = Make(Sample, F("farm_1", House(true, false)), F("farm_2", House(true, false)), F("farm_3", House(true, false))); w.Site(); w.Farm(); w.All(); List<string> before = w.S.Land.Select(a => a.Save()).ToList(); T.Eq(0, w.All(), "content");
                w.Farm(2); T.True(w.All() > 0, "more"); T.True(before.All(b => w.S.Land.Select(a => a.Save()).Contains(b)), "what was there is as it was"); w.Farm(3); w.All(); w.Fine();
                T.True(w.S.Land.Count(a => !a.Pasture) <= LandRules.MostFields && w.S.Land.Count(a => a.Pasture) <= LandRules.MostPastures, "within limits"); T.True(w.S.Land.Where(a => !a.Pasture).Sum(a => a.Size) >= 220f, "a lot: " + w.S.Land.Where(a => !a.Pasture).Sum(a => a.Size)); T.Eq(6, LandRules.Herd(w.D, w.S, out string kind).Values.Sum(), "six"); T.Eq("Deer", kind, "deer");
                T.True(w.S.Land.Sum(a => LandRules.Fence(a, w.TheFarm, w.Plan(w.TheFarm)).Count) < 220, "not too many pieces");
            });
            Add("no gates: it lies near the farm", () =>
            {
                World0 w = Make(Sample, F("farm", House(false, false, 4.2f, false))); T.True(w.Site(), "a place"); w.Farm(); T.Eq(2, w.All(), "two"); w.Fine();
                T.True(w.S.Land.All(a => a.Off(new P3(w.TheFarm.X, 0, w.TheFarm.Z)) < 12f), "near"); foreach (Area a in w.S.Land) { List<LandRules.Part> f = LandRules.Fence(a, w.TheFarm, w.Plan(w.TheFarm)); T.Eq(a.Pasture ? 1 : 0, f.Count(x => x.Prefab == "wood_fence_gate"), "a gate of its own for the animals"); }
            });
            Add("land to avoid", () =>
            {
                World0 w = Make(); w.Ground = (x, z) => x < 10f ? 25f : 35f; w.More = m => m.Stop(50, -30, 20); T.True(w.Site(), "a place"); w.Farm(); w.All(); w.Fine(); T.True(w.TheFarm.X > 10f, "dry"); T.True(w.S.Land.All(a => a.Off(new P3(50, 0, -30)) >= 20f), "not where a player lives");
                w = Make(); w.Ground = (x, z) => 40f + 8f * (float)Math.Sin(x / 5) * (float)Math.Cos(z / 5) + (z < -30 && x > -30 && x < 30 ? -8f * (float)Math.Sin(x / 5) * (float)Math.Cos(z / 5) : 0f); T.True(w.Site(), "the one flat meadow"); T.True(w.S.Out["farmland"].Z < -30f, "there");
                w = Make(); w.More = m => { for (float x = -70; x < 70; x += 2.5f) for (float z = -70; z < 40; z += 2.5f) m.Trees.Add(new P3(x, 0, z)); }; if (w.Site()) T.True(w.S.Out["farmland"].Z > 30f, "not in the wood");
                w = Make(); w.Ground = (x, z) => x > 20 ? float.NaN : 35f; w.Site(); w.Farm(); w.All(); T.True(w.S.Land.All(a => a.X + a.Reach < 24f), "only where the ground is known");
                w = Make(); w.Site(); w.Farm(); w.All(); foreach (Area a in w.S.Land) for (float z = 29; z < 70; z += 1) T.False(a.Holds(new P3(0, 0, z), 2f), "the way to the front stays open");
            });
            Add("nowhere at all: the farm goes inside, and the village isn't held up", () =>
            {
                World0 w = Make(); w.Ground = (x, z) => new P3(x, 0, z).Flat > 29 ? 20f : 35f; T.False(w.Site(), "an island"); w.Farm(); T.False(w.TheFarm.Out, "inside"); T.Eq(0, w.All(), "no land"); T.True(LandRules.More(w.D, w.S, w.Plan), "it would like some"); T.Eq(0, VillageRules.Lacks(w.D, w.S).Count, "but it has food"); T.True(VillageRules.Grown(w.D, w.S), "and grows on");
            });
            Add("smaller where there's less room", () =>
            {
                World0 w = Make(Sample, F("farm", House(false, false, 4.2f, false))); w.S.Out["farmland"] = new OutSpot { X = 0, Z = -45, Turn = 180, Y = 35 }; w.Farm(); w.Ground = (x, z) => (x > 7 && x < 17 && z < -30 && z > -46) || new P3(x, 0, z + 45).Flat < 8 ? 35f : 20f; w.S.Did.Clear(); T.True(w.Next(), "a small one"); T.True(w.S.Land[0].Size >= 39f && w.S.Land[0].Size < 80f, "small: " + w.S.Land[0].Size);
            });
            Add("a better farm with its gates elsewhere: the land joins it, or keeps a way in", () =>
            {
                World0 w = Make(Sample, F("farm_1", House(true, false)), F("farm_2", House(true, false, 7f))); w.Site(); w.Farm(); w.All(); T.False(LandRules.Refit(w.D, w.S, w.Plan), "nothing to do"); float had = w.S.Land.Sum(a => a.Size);
                w.Farm(2); T.True(LandRules.Refit(w.D, w.S, w.Plan), "moves up"); foreach (Gate g in w.Plan(w.TheFarm).Gates) T.True(LandRules.Joined(w.S, w.TheFarm, g), "joined at the new gate"); T.True(w.S.Land.Sum(a => a.Size) < had, "a strip less"); T.False(LandRules.Refit(w.D, w.S, w.Plan), "once"); w.S.Land.ForEach(a => T.True(a.L >= 4f, "still a field"));
                foreach (Area a in w.S.Land) foreach (LandRules.Part x in LandRules.Fence(a, w.TheFarm, w.Plan(w.TheFarm)).Where(x => x.Prefab == "wood_fence")) foreach (Gate g in w.Plan(w.TheFarm).Gates) { P3 at = a.In(LandRules.Turned(g.At.X, g.At.Z, w.TheFarm.Turn) + new P3(w.TheFarm.X, 0, w.TheFarm.Z)); T.True((new P3(x.X, 0, x.Z) - at).Flat > 1.05f, "no fence before the gate"); }
                // kinds swapped: neither joins, but each keeps a way in and the new gates get land if there's any left to give
                w = Make(Sample, F("farm_1", House(true, false)), F("farm_2", House(false, false, 4.2f, false))); w.Site(); w.Farm(); w.All(); w.Farm(2); LandRules.Refit(w.D, w.S, w.Plan); Area p = w.S.Land.Find(a => a.Pasture); T.True(LandRules.Fence(p, w.TheFarm, w.Plan(w.TheFarm)).Exists(x => x.Prefab == "wood_fence_gate"), "a gate of its own");
                // built right over it
                w = Make(Sample, F("farm_1", House(true, false)), F("farm_2", House(false, false, 12f, false))); w.Site(); w.Farm(); w.All(); w.Farm(2); LandRules.Refit(w.D, w.S, w.Plan); w.Fine();
            });
            Add("the fence closes, apart from the way in", () =>
            {
                World0 w = Make(); w.Site(); w.Farm(); w.All();
                foreach (Area a in w.S.Land)
                {
                    List<LandRules.Part> f = LandRules.Fence(a, w.TheFarm, w.Plan(w.TheFarm)); T.Eq(f.Count, LandRules.Fence(a, w.TheFarm, w.Plan(w.TheFarm)).Count, "always the same"); T.Eq(0, f.Count(x => x.Prefab == "wood_fence_gate"), "the farm's gate is its gate");
                    float open = 0f; for (float t = 0; t < 4f; t += 0.005f) { float k = t % 1f - 0.5f; P3 at = t < 1 ? new P3(k * a.W, 0, -a.L / 2) : t < 2 ? new P3(-a.W / 2, 0, k * a.L) : t < 3 ? new P3(k * a.W, 0, a.L / 2) : new P3(a.W / 2, 0, k * a.L); if (!f.Exists(x => x.Prefab == "wood_fence" && Math.Abs(LandRules.Turned(at.X - x.X, at.Z - x.Z, -x.Turn).X) <= 1.15f && Math.Abs(LandRules.Turned(at.X - x.X, at.Z - x.Z, -x.Turn).Z) < 0.1f)) open += 0.005f * (((int)t % 2) == 0 ? a.W : a.L); }
                    T.True(open > 1.8f && open < 2.8f, "one gap of a gate's width: " + open); T.True(f.All(x => a.Holds(new P3(0, 0, 0) + a.Out(x.X, x.Z), 0.1f)), "on its edge");
                    if (a.Pasture) { T.Eq(3, f.Count(x => x.Prefab == "wood_beam"), "a trough"); for (int i = 0; i < 3; i++) for (double t = 0; t < 400; t += 0.5) { P3 p = LandRules.Graze(a, i, 1e6 + t, out _, out float speed), q = LandRules.Graze(a, i, 1e6 + t + 0.1, out _, out _); T.True(a.Holds(a.Out(p.X, p.Z), -0.9f), "inside"); T.True((p - q).Flat <= 0.16f, "no jumps: " + (p - q).Flat); T.True(speed < 1.6f, "no running"); } continue; }
                    List<P3> rows = LandRules.Rows(a); T.True(rows.Count > 20 && rows.Count <= LandRules.MostPlants, "plants: " + rows.Count); T.True(rows.All(x => a.Holds(a.Out(x.X, x.Z), -1f)), "inside the fence"); for (int i = 1; i < rows.Count; i++) T.True((rows[i] - rows[i - 1]).Flat < 3.2f, "no long walks");
                    T.True(LandRules.Brush(a, 1.6f).All(x => Math.Abs(x.X) <= a.W / 2 - 1.5f && Math.Abs(x.Z) <= a.L / 2 - 1.5f), "painted inside the fence"); T.True(rows.All(r => LandRules.Brush(a, 1.6f).Exists(b => (b - r).Flat < 1.6f)), "every plant in hoed ground");
                }
            });
            Add("on a slope, and turned", () =>
            {
                World0 w = Make(); w.Ground = (x, z) => 40f + x * 0.1f; T.True(w.Site(), "a gentle slope will do"); w.Farm(); w.All(); w.Fine(); T.Eq(2, w.S.Land.Count, "two");
                var a = new Area { X = 10, Z = 5, Turn = 30, W = 8, L = 6 }; P3 p = a.In(a.Out(2, 1)); T.Near(2f, p.X, "there and back"); T.Near(1f, p.Z, "there and back"); T.True(a.Out(0, 1).X > a.Out(0, 0).X, "turned like the game turns"); T.False(a.Touches(new Area { X = 22, Z = 5, W = 8, L = 6 }, 0f), "apart"); T.True(a.Touches(new Area { X = 16, Z = 5, W = 8, L = 6 }, 0f), "over each other");
            });
            Add("a village with a field inside keeps it", () =>
            {
                World0 w = Make(); w.S.Added.Add(new Placed { Id = "field.meadow", Kind = "field", Plot = "meadow", File = "field" }); w.Stand(); T.Eq(0, VillageRules.Lacks(w.D, w.S).Count, "it has food"); T.Eq("field.meadow", VillageRules.FieldPlaces(w.D, w.S, w.D.Workers[0]).Single().Id, "the farmer stays there"); T.False(LandRules.More(w.D, w.S, w.Plan), "and no land is laid out");
                w.Site(); T.True(VillageRules.Begin(w.D, w.S, "farm", "", 1, 60) == null, "npcv_build adds a farm"); T.Eq("farmland", w.S.Site.Plot, "outside"); T.True(VillageRules.SiteBuild(w.D, w.S).Out, "on its own height");
            });
            Add("the whole meadows village with the farm outside", () =>
            {
                string dir = T.Folder("NpcVillages/starters"); VillageDef d = VillageDef.Read("meadows", File.ReadAllText(Path.Combine(dir, "meadows.village"))); var w = new World0 { D = d, S = VillageRules.Found("a"), Files = Directory.GetFiles(dir, "*.blueprint").ToDictionary(Path.GetFileNameWithoutExtension, f => Blueprint.Read(File.ReadAllText(f))) };
                d.Find(w.Files.Keys); d.Measure(n => w.Files.TryGetValue(n, out Blueprint b) ? b.Reach : (float?)null); w.S.Shore = 1; var watch = System.Diagnostics.Stopwatch.StartNew(); T.True(w.Site(), "a place"); long took = watch.ElapsedMilliseconds;
                while (VillageRules.Next(d, w.S) != null) { VillageRules.SkipStage(d, w.S); w.Stand(); w.All(); w.Fine(); } T.True(w.TheFarm.Out, "outside"); T.Eq("farmland", w.S.Added.Single(a => a.Kind == "farm").Plot, "one farm"); T.False(w.S.Added.Exists(a => a.Kind == "field"), "no field inside"); T.True(w.S.Land.Count >= 3, "it grew with the village: " + w.S.Land.Count);
                Console.WriteLine($"  (farm found in {took} ms; {string.Join(", ", LandRules.Words(d, w.S, w.Plan))})");
            });
        }
    }
}
