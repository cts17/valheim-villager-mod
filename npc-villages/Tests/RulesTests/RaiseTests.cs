using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NpcVillages.Tests
{
    /// <summary>Making buildings better (RaiseRules).</summary>
    internal static class RaiseTests
    {
        private const double Day = 1800;
        private const string Sample = @"
name Hamlet
radius 28
days 1
need beds each 1
need food
need safety
plot small at 12 0 size 7
plot big at -12 0 size 12
plot kept at 0 -14 size 12 for field
stage Camp
build hut as hut1 at 0 9 worn sink 0.1
person elder elder at 0 2
person anna villager at 3 3
stage Fed
want food 1
stage Safe
want safety 1
bring DeerHide 4
stage Thriving
food 9
building hut
gives beds 2
most 0
level 2
bring Wood 5
days 0.1
building house
gives beds 3
bring Wood 20
bring Stone 5
days 0.5
level 2
gives beds 4
building field
gives food 1
bring Wood 10
most 1
building tower
from Safe
gives safety 1
bring Wood 10
most 1
";
        private static readonly string[] Names = { "hut", "hut_2", "house", "house_1", "house_2", "house_3", "field", "tower" };
        private static VillageDef Def(string text = Sample, string[] files = null, Func<string, float> reach = null)
        {
            files = files ?? Names;
            VillageDef d = VillageDef.Read("hamlet", text);
            T.Eq("", string.Join("|", d.Problems), "problems");
            d.Find(files);
            d.Measure(n => files.Contains(n) ? reach != null ? reach(n) : n == "house_3" ? 5f : 3f : (float?)null);
            return d;
        }
        /// <summary>As the game does it: what should stand does.</summary>
        private static void Stand(VillageDef d, VillageState s) { foreach (BuildDef b in VillageRules.Builds(d, s)) s.Built.Add(b.Id); }
        private static VillageState At(VillageDef d, int stage) { VillageState s = VillageRules.Found("a"); VillageRules.Tick(d, s, 1, Day, 0, 0); while (s.Stage < stage) VillageRules.Skip(d, s); while (VillageRules.Choose(d, s, out _, out _)) VillageRules.Skip(d, s); Stand(d, s); return s; }
        private static string Grow(VillageDef d, VillageState s, double now, Func<BuildDef, string> way = null) { VillageRules.Grow(d, s, now, Day, way ?? (_ => null), out string what, out _); return what; }
        private static void Bring(VillageDef d, VillageState s, string id, string prefab, int n, double now) => VillageRules.Give(d, s, id, new List<Offered> { new Offered(prefab, n, 0) }, now, Day);
        private static VillageState Again(VillageState s) { VillageState r = VillageState.Read(s.Save()) ?? throw new Fail("can't be read: " + s.Save()); T.Eq(s.Save(), r.Save(), "same text"); return r; }
        private static string Levels(VillageDef d, VillageState s) => string.Join(" ", VillageRules.AllBuilds(d, s).Select(b => $"{b.Id}:{b.Level}:{b.File}"));

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string n, Action a) => tests.Add(new KeyValuePair<string, Action>("Levels: " + n, a));

            Add("files are found by their names", () =>
            {
                T.Eq(2, VillageDef.LevelIn("house", "house_2"), "level"); T.Eq(3, VillageDef.LevelIn("house", "House_3_stone"), "a look of its own");
                foreach (string no in new[] { "house", "house_", "house_4", "house_0", "house_22", "house2", "longhouse_2", "house_old" }) T.Eq(0, VillageDef.LevelIn("house", no), no);
                VillageDef d = Def(files: new[] { "house", "house_1_red", "house_1_blue", "house_3", "hut", "hut_1", "field", "tower", "other", "bad name_2" });
                T.Eq("house_1_blue 1,house_1_red 1,house_3 3", string.Join(",", d.Building("house").Files.Select(f => f.Name + " " + f.Level)), "the plain one is out");
                T.Eq("hut_1", d.Stages[0].Builds[0].File, "a build line takes it too"); T.Eq("hut", d.Stages[0].Builds[0].Of, "still a hut");
                T.Eq("field", d.Building("field").Files.Single().Name, "the plain one as long as there's nothing else"); T.True(d.AllFiles.Contains("house"), "which may still stand somewhere");
                d = Def(files: new[] { "house", "house_2", "hut", "field", "tower" }); T.Eq("house 1,house_2 2", string.Join(",", d.Building("house").Files.Select(f => f.Name + " " + f.Level)), "only a second level");
                d = Def(Sample.Replace("building house\n", "building house\nfile cabin\nfile villa level 2 sink 0.3\n"), new[] { "cabin", "villa", "house_2", "hut", "field", "tower" });
                T.Eq("cabin 1,villa 2,house_2 2", string.Join(",", d.Building("house").Files.Select(f => f.Name + " " + f.Level)), "named ones beside the found ones");
            });
            Add("what it takes and gives", () =>
            {
                BuildingDef h = Def().Building("house");
                T.Eq("Wood 40,Stone 10", string.Join(",", h.AsksOf(2)), "twice, when it doesn't say"); T.Eq("Wood 60,Stone 15", string.Join(",", h.AsksOf(3)), "three times");
                T.Eq(3, h.GivesOf("beds"), "1"); T.Eq(4, h.GivesOf("beds", 2), "2"); T.Eq(4, h.GivesOf("beds", 3), "3 as 2"); T.Near(0.5f, h.DaysOf(3), "days");
                BuildingDef hut = Def().Building("hut"); T.Eq("Wood 5", string.Join(",", hut.AsksOf(2)), "its own"); T.Near(0.1f, hut.DaysOf(2), "its own days");
                VillageDef e = VillageDef.Read("x", "need x\nplot p at 0 0\nstage A\nlevel 4\nbuilding b\nfile q level 0\ngives x 1\nlevel 1\nlevel 2\nlevel 2\ngives y 3"); T.Eq(5, e.Problems.Count, string.Join("|", e.Problems));
                VillageDef f = Def(); f.Scale(2f); T.Eq(10, f.Building("hut").AsksOf(2)[0].Count, "by the factor too");
            });
            Add("the stages open them", () =>
            {
                VillageDef d = Def(); VillageState s = VillageRules.Found("a");
                string Open(VillageDef x) => string.Join("", Enumerable.Range(0, x.Stages.Count).Select(i => { s.Stage = i; return VillageRules.OpenLevel(x, s); }));
                T.Eq("1123", Open(d), "the last stage the last level");
                T.Eq("1222", Open(Def(Sample.Replace("stage Fed\n", "stage Fed\nlevel 2\n"))), "as the file says");
                T.Eq("12", Open(VillageDef.Read("x", "stage A\nstage B")), "two stages"); T.Eq("1", Open(VillageDef.Read("x", "stage A")), "one");
            });
            Add("one that stands gets better once nothing is missing", () =>
            {
                VillageDef d = Def(); VillageState s = At(d, 1); T.Eq("", Grow(d, s, 5), "not before the stage for it");
                s = At(d, 2); int before = VillageRules.Builds(d, s).Count;
                T.Eq("picked", Grow(d, s, 10), "picks"); T.True(s.Raising, "a better one"); T.Eq("hut1", s.Site.Id, "the one that's stood longest"); T.Eq(2, s.SiteLevel, "level"); T.Eq("hut_2", s.Site.File, "file");
                T.True(VillageRules.Grown(d, s), "holds nothing up"); T.Eq("Wood", string.Join(",", VillageRules.SiteNeeds(d, s).Select(n => n.Prefab)), "asks");
                T.Eq(before, VillageRules.Builds(d, s).Count, "stands until they begin"); T.True(s.Built.Contains("hut1"), "and is used"); s = Again(s);
                int beds = VillageRules.Has(d, s, "beds");
                Bring(d, s, "1", "Wood", 9, 11); T.Eq(5, s.Receipts.Last().Of("Wood"), "five"); T.Eq("begun", Grow(d, s, 12), "begins"); T.Near(192f, (float)s.SiteTo, "its own days");
                T.Eq(before - 1, VillageRules.Builds(d, s).Count, "not one to put back while it's coming down"); T.False(s.Built.Contains("hut1"), "nobody works there"); T.Eq(beds, VillageRules.Has(d, s, "beds"), "they make do in the meantime");
                T.Eq("", Grow(d, s, 100), "no other meanwhile"); s = Again(s); T.Eq("done", Grow(d, s, 193), "done"); T.False(s.HasSite, "over");
                BuildDef b = VillageRules.Builds(d, s).Find(x => x.Id == "hut1"); T.Eq("hut_2", b.File, "from the better file"); T.Near(0f, b.X, "same place"); T.Near(9f, b.Z, "same place"); T.False(b.Worn, "not worn"); T.Near(0f, b.Sink, "its own sink");
                T.False(s.Built.Contains("hut1"), "to be set down"); T.Eq(Levels(d, s), Levels(d, Again(s)), "saved");
            });
            Add("a needed plot that's built over: it waits, may make another better, and says so once", () =>
            {
                VillageDef d = Def(); VillageState s = At(d, 2);
                s.Added.RemoveAll(a => a.Kind == "tower"); s.Built.RemoveWhere(x => x.StartsWith("tower"));
                Func<BuildDef, string> wall = b => b.Of == "tower" ? "a player's wall" : null;
                T.True(VillageRules.Choose(d, s, out Placed need, out _) && need.Kind == "tower", "short of a tower");
                T.Eq("picked", Grow(d, s, 1, wall), "picks"); T.True(s.Raising, "a better one meanwhile"); string id = s.Site.Id;
                T.True(VillageRules.HeldUp(d, s), "held up"); T.False(VillageRules.Grown(d, s), "its stage isn't done");
                Bring(d, s, "1", "Wood", 2, 2);
                for (int i = 1; i <= 5; i++) { s.Taken.Clear(); T.Eq("", Grow(d, s, 2 + i, wall), "no news"); T.Eq(id, s.Site.Id, "the same one"); T.True(s.Raising, "still"); T.Eq(2, VillageRules.SiteNeeds(d, s)[0].Have, "what was brought counts"); }
                VillageRules.Fill(d, s, 20, Day); s.Taken.Clear(); T.Eq("begun", Grow(d, s, 21, wall), "begins on it"); T.Eq("done", Grow(d, s, 9000, wall), "done"); Stand(d, s);
                T.False(VillageRules.Grown(d, s), "and still waits for the tower");
                s.Taken.Clear(); T.Eq("picked", Grow(d, s, 9001), "the wall is gone"); T.Eq("tower", s.Site.Kind, "the tower first"); T.False(s.Raising, "a new one"); T.False(VillageRules.HeldUp(d, s), "not held up");
            });
            Add("something needed comes first, and what was brought isn't lost", () =>
            {
                VillageDef d = Def(Sample + "\nrequest guest\nsay Hm\nchoice Yes\nneeds Wood 1\ngoodwill 1\nperson g1 villager at 1 1\nperson g2 villager at 1 2\nperson g3 villager at 1 3\nperson g4 villager at 1 4\nchoice No\ngoodwill -1\n");
                VillageState s = At(d, 2); Grow(d, s, 1); Bring(d, s, "1", "Wood", 3, 2);
                s.Did["guest"] = 0; T.Eq("picked", Grow(d, s, 3), "crowded"); T.False(s.Raising, "a new one"); T.Eq("house", s.Site.Kind, "a house"); T.Eq(3, VillageRules.SiteNeeds(d, s)[0].Have, "the wood counts for it");
                VillageRules.Fill(d, s, 4, Day); Grow(d, s, 5); Grow(d, s, 5000); Stand(d, s);
                while (VillageRules.Choose(d, s, out _, out _)) { Grow(d, s, 5001); VillageRules.Fill(d, s, 5001, Day); Grow(d, s, 5002); Grow(d, s, 9000); Stand(d, s); }
                Grow(d, s, 9001); T.Eq("hut1", s.Site.Id, "then back to the hut");
                VillageRules.Fill(d, s, 9002, Day); Grow(d, s, 9003); s.Did.Remove("guest"); s.Did["guest"] = 0; T.Eq("", Grow(d, s, 9004), "one that's begun is finished");
            });
            Add("a stage doesn't wait for it", () =>
            {
                VillageDef d = Def(); VillageState s = At(d, 2); Grow(d, s, 1); T.True(s.Raising, "asks for a better hut");
                VillageRules.Give(d, s, "1", new List<Offered> { new Offered("Steak", 9, 10) }, 2, Day); VillageRules.Tick(d, s, 3 + Day, Day, 0, 0); VillageRules.Tick(d, s, 4 + Day, Day, 0, 0); T.Eq(3, s.Stage, "the next stage"); T.True(s.Raising, "still asks");
                s = At(d, 2); Grow(d, s, 1); T.True(VillageRules.Skip(d, s), "skips"); T.Eq(3, s.Stage, "to the stage");
            });
            Add("all levels in turn, over the gaps, and no further than there's room", () =>
            {
                VillageDef d = Def(); VillageState s = At(d, 3); s.Did.Clear();
                s.Added.RemoveAll(a => a.Kind == "house"); s.Added.Add(new Placed { Id = "house.small", Kind = "house", Plot = "small", File = "house_1" }); s.Added.Add(new Placed { Id = "house.big", Kind = "house", Plot = "big", File = "house_1" });
                Stand(d, s); var order = new List<string>();
                for (int i = 0; i < 20; i++)
                {
                    if (Grow(d, s, i * 9000) != "picked") break;
                    order.Add(s.Site.Id + ">" + s.SiteLevel); VillageRules.Fill(d, s, i * 9000, Day); Grow(d, s, i * 9000 + 1); Grow(d, s, i * 9000 + 8000); Stand(d, s);
                }
                T.Eq("hut1>2,house.small>2,house.big>2,house.big>3", string.Join(",", order), "the lowest first; house_3 is too big for the small plot");
                d = Def(files: new[] { "hut", "house_1", "house_3", "field", "tower" }); s = At(d, 3); s.Added.Add(new Placed { Id = "house.big", Kind = "house", Plot = "big", File = "house_1" }); Stand(d, s);
                T.Eq("picked", Grow(d, s, 1), "picks"); T.Eq("house.big 3", s.Site.Id + " " + s.SiteLevel, "over the missing one"); s.Stage = 2; VillageRules.Skip(d, s);
                d = Def(files: new[] { "hut", "house", "field", "tower" }); s = At(d, 3); T.Eq("", Grow(d, s, 1), "no files, nothing to ask");
            });
            Add("the same look from level to level, else in turn", () =>
            {
                VillageDef d = Def(files: new[] { "hut", "house_1_red", "house_1_blue", "house_2_blue", "house_2_green", "house_2_red", "field", "tower" }); VillageState s = At(d, 3);
                s.Added.Add(new Placed { Id = "house.small", Kind = "house", Plot = "small", File = "house_1_red" }); s.Added.Add(new Placed { Id = "house.big", Kind = "house", Plot = "big", File = "house_1_blue" }); Stand(d, s);
                VillageRules.Skip(d, s); Stand(d, s); VillageRules.Skip(d, s); string all = Levels(d, s);
                T.True(all.Contains("house.small:2:house_2_red") && all.Contains("house.big:2:house_2_blue"), all);
            });
            Add("a new one goes where its best level has room, and begins at the lowest", () =>
            {
                VillageDef d = Def(); VillageState s = At(d, 0);
                T.True(VillageRules.Place(d, s, d.Building("house"), out Placed p), "place"); T.Eq("big", p.Plot, "room for house_3"); T.Eq("house_1", p.File, "the first level");
                s.Added.Add(p); VillageRules.Place(d, s, d.Building("house"), out p); T.Eq("small", p.Plot, "else where it fits now");
            });
            Add("room for a building that's always there", () =>
            {
                VillageDef d = Def(); T.Near(18f, d.Stages[0].Builds[0].Size, "up to the plots round it");
                d = Def(Sample.Replace("build hut as hut1 at 0 9 worn sink 0.1", "build hut as hut1 at 0 9 worn sink 0.1\nbuild hut as hut2 at 8 9")); T.Near(7.5f, d.Stages[0].Builds[0].Size, "two that can grow share it"); T.True(d.Stages[0].Builds[1].Size <= 7.51f, "both");
                d = Def(Sample.Replace("worn sink 0.1", "worn size 5")); T.Near(5f, d.Stages[0].Builds[0].Size, "as it says"); VillageState s = At(d, 2); T.Eq("", Grow(d, s, 1), "hut_2 is 6 m: it stays");
                T.True(d.Measure(n => 3f).Exists(w => w.Contains("hut1")), "and that's said");
            });
            Add("a player's things in the way: another one, and the plot isn't lost", () =>
            {
                VillageDef d = Def(); VillageState s = At(d, 3); s.Added.Add(new Placed { Id = "house.big", Kind = "house", Plot = "big", File = "house_1" }); Stand(d, s);
                T.Eq("picked", Grow(d, s, 1, b => b.Id == "hut1" ? "a fence" : null), "picks"); T.Eq("house.big", s.Site.Id, "another");
                s.Taken.Clear(); VillageRules.Fill(d, s, 1, Day); T.Eq("picked", Grow(d, s, 2, b => b.Id == "house.big" ? "a fence" : null), "built on in the meantime"); T.Eq("hut1", s.Site.Id, "the hut then"); T.True(s.Added.Exists(a => a.Id == "house.big"), "it stands as it was");
            });
            Add("by hand, up and back, and a file that's gone", () =>
            {
                VillageDef d = Def(); VillageState s = At(d, 0);
                T.True(VillageRules.Raise(d, s, "castle", 0, 1, 60).Contains("hut1"), "no such thing"); T.True(VillageRules.Raise(d, s, "hut", 3, 1, 60).Contains("hut_3.blueprint"), "no file for it");
                T.True(VillageRules.Raise(d, s, "HUT", 0, 1, 60) == null, "at any stage"); T.True(VillageRules.Raise(d, s, "hut", 0, 1, 60).Contains("busy"), "one at a time"); Grow(d, s, 61); Stand(d, s);
                T.True(Levels(d, s).StartsWith("hut1:2:hut_2"), "up"); T.True(VillageRules.Raise(d, s, "hut1", 1, 70, 60) == null, "and back"); Grow(d, s, 130); Stand(d, s); T.True(Levels(d, s).StartsWith("hut1:1:hut"), "down");
                VillageRules.Raise(d, s, "hut1", 2, 140, 60); VillageDef e = Def(files: new[] { "hut", "house", "field", "tower" });
                T.Eq("", Grow(e, s, 150), "its file is gone while they're at it"); T.False(s.HasSite, "dropped"); T.True(VillageRules.Builds(e, s).Exists(b => b.Id == "hut1" && b.File == "hut"), "the old one goes up again");
                T.True(VillageRules.Raise(d, s = At(d, 2), "field", 0, 1, 60).Contains("field_2"), "says what to call it");
                s.Built.Clear(); T.True(VillageRules.Raise(d, s, "hut", 0, 1, 60).Contains("isn't up"), "not up");
                VillageDef big = Def(reach: n => n == "hut_2" ? 11f : 3f); T.True(VillageRules.Raise(big, At(big, 0), "hut", 0, 1, 60).Contains("22 m"), "too big");
            });
            Add("a village from 2.0.0 goes on, and its stand-ins give way", () =>
            {
                VillageDef old = Def(files: new[] { "hut", "house", "field", "tower" }); VillageState s = At(old, 2);
                s.Added.Add(new Placed { Id = "house.big", Kind = "house", Plot = "big", File = "house" }); Stand(old, s); s = Again(s);
                VillageDef d = Def(); T.True(Levels(d, s).Contains("house.big:1:house"), "as it was: " + Levels(d, s));
                VillageRules.Renew(d, s, "house.big"); T.True(Levels(d, s).Contains("house.big:1:house_1"), "npcv_rebuild takes the real one"); VillageRules.Renew(d, s, "field.kept"); T.True(Levels(d, s).Contains("field.kept:1:field"), "the others stay");
                T.Eq("picked", Grow(d, s, 1), "picks"); T.True(s.Raising, "and makes them better");
            });
            Add("down from the roof, then up from the ground", () =>
            {
                T.Eq(100, RaiseRules.Left(100, 0), "all"); T.Eq(50, RaiseRules.Left(100, 0.1), "half"); T.Eq(0, RaiseRules.Left(100, 0.2), "none"); T.Eq(0, RaiseRules.Left(100, 0.9), "none later");
                T.Near(0f, (float)RaiseRules.Up(0.1), "not yet"); T.Near(0.5f, (float)RaiseRules.Up(0.6), "half"); T.Near(1f, (float)RaiseRules.Up(1), "all");
            });
            Add("the words for npcv_levels", () =>
            {
                VillageDef d = Def(reach: n => n == "house_2" ? 9f : 3f); string all = string.Join("\n", VillageRules.LevelWords(d, At(d, 0), d.Measure(n => Names.Contains(n) ? n == "house_2" ? 9f : 3f : (float?)null)));
                foreach (string w in new[] { "up to level 1 of 3", "house: 1: house_1 (6 m); 2: house_2 (18 m); 3: house_3 (6 m)", "hut: 1: hut (6 m); 2: hut_2 (6 m); 3: no hut_3.blueprint", "Too big: house_2.blueprint is 18 m across" }) T.True(all.Contains(w), w + " in " + all);
            });
            Add("the whole meadows village with two levels of houses and huts, delivery by delivery", () =>
            {
                VillageDef d = VillageDef.Read("meadows", File.ReadAllText(Path.Combine(T.Folder("NpcVillages/starters"), "meadows.village")).Replace("\nown ", "\n# "));
                string[] there = Directory.GetFiles(T.Folder("NpcVillages/starters"), "*.blueprint").Select(Path.GetFileNameWithoutExtension).Concat(new[] { "hut_1", "hut_2", "house_1", "house_2", "longhouse_3" }).ToArray();
                d.Find(there); d.Measure(n => n.StartsWith("longhouse") ? 6f : n == "palisade" ? 26f : 3f);
                VillageState s = VillageRules.Found("a"); s.Shore = 1; double now = 1; int stage = 0;
                for (int i = 0; i < 700; i++, now += 60)
                {
                    VillageRules.Tick(d, s, now, Day, 0, 0);
                    if (VillageRules.MayPick(d, s)) VillageRules.Pick(d, s, "fighting", now, Day);
                    Grow(d, s, now); Stand(d, s);
                    T.True(s.Mark >= stage, "never back"); stage = s.Mark;
                    T.Eq(s.Added.Count, s.Added.Select(a => a.Plot).Distinct().Count(), "no plot twice");
                    if (s.Job == JobState.None) VillageRules.TakeJob(d, s);
                    foreach (int f in s.Foes.ToList()) VillageRules.FoeFell(d, s, s.Mark, f, now, Day);
                    foreach (Need n in VillageRules.SiteNeeds(d, s).Concat(VillageRules.Needs(d, s)).Where(n => !n.Met).ToList()) Bring(d, s, $"{i}{n.Prefab}", n.Prefab, 20, now);
                    if (VillageRules.Next(d, s) != null) VillageRules.Give(d, s, i + "f", new List<Offered> { new Offered("Steak", 5, 10) }, now, Day);
                    if (i % 7 == 0) s = Again(s);
                }
                T.True(s.PathStands, "gets to the end: " + s.Save()); List<BuildDef> all = VillageRules.AllBuilds(d, s);
                T.True(all.Where(b => b.Of == "hut" || b.Of == "house").All(b => b.Level == 2), Levels(d, s)); T.Eq(3, all.Find(b => b.Of == "longhouse").Level, "past the missing one"); T.Eq(1, all.Find(b => b.Of == "hall").Level, "no file, stays"); T.False(s.HasSite, "and it's content");
            });
        }
    }
}
