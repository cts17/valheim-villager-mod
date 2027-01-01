using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NpcVillages.Tests
{
    /// <summary>Villages that build one by one (GrowRules).</summary>
    internal static class GrowTests
    {
        private const double Day = 1800;

        public const string Sample = @"
name Hamlet
radius 28
days 1
need beds each 1 say ""Not enough beds""
need food each 0.5
need safety
plot small at 10 0 size 7
plot big at -12 0 size 14
plot far at 0 20 size 7
plot kept at 0 -12 size 12 for field
plot ring at 0 0 size 54 around for wall
stage Camp
build hut as hut1 at 5 8
person elder elder at 0 2
person anna villager at 3 3
stage Fed
want food 3
food 2
person tom trader at 2 -4
person bert villager at 2 -6
stage Safe
want safety 2
bring DeerHide 4
building hut
gives beds 2
most 0
building house
file house_a
file house_b sink 0.4
gives beds 3
bring Wood 20
bring Stone 5
days 0.5
building field
gives food 4
bring Wood 10
most 1
ground cultivated
building wall
from Safe
gives safety 2
bring Stone 30
days 1
most 1
request guest
say ""Two more""
choice Yes
goodwill 1
wait 0.5
person guest1 villager at 1 1
person guest2 villager at 1 2
choice No
goodwill -1
";
        public static VillageDef Def(string text = Sample)
        {
            VillageDef d = VillageDef.Read("hamlet", text);
            T.Eq("", string.Join("|", d.Problems), "problems");
            T.Eq("", string.Join("|", d.Measure(n => n == "wall" ? 26f : n == "field" ? 5.5f : 3f)), "sizes");
            return d;
        }
        private static VillageState New(VillageDef d) { VillageState s = VillageRules.Found("a"); VillageRules.Tick(d, s, 1, Day, 0, 0); return s; }
        private static string Grow(VillageDef d, VillageState s, double now, Func<BuildDef, string> way = null) { VillageRules.Grow(d, s, now, Day, way ?? (_ => null), out string what, out _); return what; }
        private static List<Offered> Pack(params object[] p)
        {
            var l = new List<Offered>();
            for (int i = 0; i < p.Length; i += 3) l.Add(new Offered((string)p[i], (int)p[i + 1], (int)p[i + 2]));
            return l;
        }
        private static VillageState Again(VillageState s) { VillageState r = VillageState.Read(s.Save()) ?? throw new Fail("can't be read: " + s.Save()); T.Eq(s.Save(), r.Save(), "same text"); return r; }

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string n, Action a) => tests.Add(new KeyValuePair<string, Action>("Growing: " + n, a));

            Add("the lines for it are read", () =>
            {
                VillageDef d = Def();
                T.True(d.Grows, "grows"); T.Eq("Not enough beds", d.Needs[0].Say, "say"); T.Near(0.5f, d.Needs[1].Each, "each");
                T.Eq("field", string.Join(",", d.Plot("kept").For), "for"); T.True(d.Plot("ring").Around, "around"); T.Near(14f, d.Plot("big").Size, "size");
                BuildingDef h = d.Building("house");
                T.Eq(2, h.Files.Count, "files"); T.Near(0.4f, h.Files[1].Sink, "sink"); T.Eq(3, h.GivesOf("beds"), "gives"); T.Eq(2, h.Asks.Count, "asks");
                T.Eq("field", d.Building("field").Files[0].Name, "its own name for a file"); T.Eq("hut", d.Stages[0].Builds[0].Of, "a build line's kind");
                T.True(d.AllFiles.Contains("house_b") && d.AllFiles.Contains("hut") && d.AllFiles.Contains("wall"), "all files");
                T.False(VillageDefTests.Def().Grows, "a file without them doesn't");
            });
            Add("what can't be is named", () =>
            {
                VillageDef d = VillageDef.Read("x", "radius 20\nneed beds\nplot a at 0 0 size 10\nplot b at 5 0 size 10\nplot a at 9 9\nplot c at 15 0 size 14\nplot d at 0 -14 size 8 for barn\nwas x y z\nstage A\nstage B\nwant beds 2\nwant gold 1\nbuilding hut\ngives beds 1\ngives gold 1\nfrom Nowhere\nfrobnicate 1\n");
                string all = string.Join("|", d.Problems);
                foreach (string s in new[] { "plot a already", "plots a and b lie", "plot c reaches out", "plots b and c lie", "no building barn", "was x", "no need gold (want)", "no need gold (gives)", "no stage or path Nowhere", "no \"frobnicate\" for a building" }) T.True(all.Contains(s), s + " in " + all);
                T.Eq(10, d.Problems.Count, all);
                d = Def();
                List<string> wrong = d.Measure(n => n == "house_a" ? 8f : n == "field" ? (float?)null : 3f);
                T.Eq(1, wrong.Count, "too big"); T.True(wrong[0].StartsWith("house_a.blueprint is 16 m across"), wrong[0]);
                VillageState s2 = New(d);
                VillageRules.Choose(d, s2, out Placed p, out _); T.True(p.Kind == null, "a field without a file isn't picked: " + p.Kind);
            });
            Add("the worst shortage first, and only that building's goods", () =>
            {
                VillageDef d = Def(); VillageState s = New(d);
                List<Lack> l = VillageRules.Lacks(d, s); // 2 people, 2 beds; food 0 of 3
                T.Eq("food 0/3", string.Join(" ", l.Select(x => $"{x.Need.Name} {x.Have}/{x.Want}")), "short of");
                T.Eq("picked", Grow(d, s, 10), "picks"); T.Eq("field.kept", s.Site.Id, "a field, on the plot kept for it"); T.Eq(1, s.SiteNo, "number");
                T.Eq("Wood", string.Join(",", VillageRules.SiteNeeds(d, s).Select(n => n.Prefab)), "asks");
                T.Eq("", Grow(d, s, 11), "waits");
                Receipt r = VillageRules.Give(d, s, "1", Pack("Wood", 50, 0, "Stone", 50, 0, "Steak", 9, 10), 20, Day, out int done);
                T.Eq(10, r.Of("Wood"), "wood"); T.Eq(0, r.Of("Stone"), "no stone"); T.Eq(2, r.Of("Steak"), "the stage's food too"); T.Eq(2, done, "the building as one, and the food");
                T.Eq(0.0, s.ReadyAt, "the stage waits for the building");
                T.Eq("begun", Grow(d, s, 21), "begins"); T.Eq(0, s.Stock["Wood"], "used up"); T.Eq(0, VillageRules.SiteNeeds(d, s).Count, "asks for nothing");
                T.Eq(921.0, s.SiteTo, "half a day"); T.True(Math.Abs(VillageRules.SitePart(s, 471) - 0.5) < 1e-9, "half way");
                T.Eq(0, s.Stage, "same stage"); s = Again(s);
                T.Eq("", Grow(d, s, 920), "nearly"); T.Eq("done", Grow(d, s, 921), "done");
                T.Eq("hut1,field.kept", string.Join(",", VillageRules.Builds(d, s).Select(b => b.Id)), "stands"); T.Eq("cultivated", VillageRules.Builds(d, s)[1].Ground, "ground");
                T.Eq(4, VillageRules.Has(d, s, "food"), "food"); s = Again(s);
                VillageRules.Tick(d, s, 922, Day, 0, 0); VillageRules.Tick(d, s, 923, Day, 0, 0); T.Eq(1, s.Stage, "and the stage begins at once");
            });
            Add("a house when it's crowded, on the smallest plot that will do, each file in turn", () =>
            {
                VillageDef d = Def(); VillageState s = New(d);
                VillageRules.SkipStage(d, s); T.Eq(1, s.Stage, "stage"); // 4 people, 2 beds; safety 0 of 2
                T.Eq("safety,beds", string.Join(",", VillageRules.Lacks(d, s).Select(l => l.Need.Name)), "short of");
                VillageRules.Skip(d, s); T.Eq("wall.ring", s.Added.Last().Id, "the wall, round everything");
                Grow(d, s, 1); T.Eq("house.small", s.Site.Id, "house"); T.Eq("house_a", s.Site.File, "first look");
                VillageRules.Fill(d, s, 2, Day); T.Eq("begun", Grow(d, s, 3), "begins"); Grow(d, s, 5000);
                T.Eq(0, VillageRules.Lacks(d, s).Count, "5 beds for 4");
                s.Did["guest"] = 0; // two more come to live there
                T.Eq("picked", Grow(d, s, 5001), "crowded again"); T.Eq("house.far", s.Site.Id, "not the big one"); T.Eq("house_b", s.Site.File, "second look");
                VillageRules.Skip(d, s); T.Near(0.4f, VillageRules.Builds(d, s).Last().Sink, "its own sink");
            });
            Add("the last stage isn't the end of it; without room it stops asking", () =>
            {
                VillageDef d = Def(Sample.Replace("beds each 1", "beds each 4")); VillageState s = New(d);
                for (int i = 0; i < 100 && VillageRules.Skip(d, s); i++) { }
                T.Eq(2, s.Stage, "gets there all the same"); T.Eq(3, s.Added.Count(a => a.Kind == "house"), "houses on all plots");
                T.Eq("beds", string.Join(",", VillageRules.Stuck(d, s).Select(l => l.Need.Name)), "says what it's short of"); T.True(VillageRules.Grown(d, s), "doesn't hold it up");
                T.Eq("", Grow(d, s, 5), "nothing to pick");
                T.Eq(d.Plots.Count, s.Added.Select(a => a.Plot).Distinct().Count(), "no plot twice");
            });
            Add("a building for a later stage or another path isn't picked", () =>
            {
                VillageDef d = Def(Sample.Replace("from Safe\ngives safety 2", "from Safe\ngives safety 2\ngives food 9").Replace("\r", "")); VillageState s = New(d);
                Grow(d, s, 1); T.Eq("field", s.Site.Kind, "the wall would do more, but it isn't time for it");
                d = Def(Sample + "\nstage Last\npath war\nwant safety 5\npath peace\nbuilding fort\nfrom war\ngives safety 9\n"); s = New(d);
                while (VillageRules.Skip(d, s)) { }
                T.False(s.Added.Exists(a => a.Kind == "fort"), "no path yet"); T.True(VillageRules.Pick(d, s, "war", 1, Day), "picks");
                VillageRules.Skip(d, s); T.Eq("fort", s.Added.Last().Kind, "the path's own"); T.False(s.PathStands, "not yet"); VillageRules.Skip(d, s); T.True(s.PathStands, "now");
            });
            Add("a plot someone has built on: another, or it waits", () =>
            {
                VillageDef d = Def(); VillageState s = New(d); VillageRules.SkipStage(d, s); VillageRules.Skip(d, s);
                T.Eq("picked", Grow(d, s, 1, b => b.Id == "house.small" ? "a hut" : null), "picks"); T.Eq("house.far", s.Site.Id, "the next one"); T.True(s.Taken.Contains("small"), "remembers");
                VillageRules.Fill(d, s, 2, Day);
                T.Eq("picked", Grow(d, s, 3, b => b.Id == "house.big" ? null : "a hut"), "built over in the meantime"); T.Eq("house.big", s.Site.Id, "moves on"); T.Eq(20, s.Stock["Wood"], "what was brought is kept");
                T.Eq("begun", Grow(d, s, 4), "and is enough");
                VillageDef e = Def(); VillageState t = New(e); VillageRules.SkipStage(e, t); VillageRules.Skip(e, t);
                Grow(e, t, 1, _ => "a hut"); T.False(t.HasSite, "nowhere"); T.False(VillageRules.Grown(e, t), "it isn't done"); T.True(VillageRules.HeldUp(e, t), "and says why");
                t.Taken.Clear(); T.False(VillageRules.HeldUp(e, t), "the hut is gone"); T.Eq("picked", Grow(e, t, 2), "so it builds after all");
                VillageRules.Grow(e, t, 1, Day, null, out string w, out _); T.Eq("", w, "nothing's picked while it isn't all loaded");
            });
            Add("with every plot built over it never reaches its next stage for nothing", () =>
            {
                VillageDef d = Def(); VillageState s = New(d);
                VillageRules.Fill(d, s, 1, Day);
                for (int i = 1; i < 500; i++) { VillageRules.Tick(d, s, i, Day, 0, 0); if (i % 60 == 0) s.Taken.Clear(); Grow(d, s, i, _ => "a player's wall"); }
                T.Eq(0, s.Stage, "stage"); T.Eq(0, s.Added.Count, "buildings"); T.True(VillageRules.Lacks(d, Again(s)).Count > 0, "still short");
            });
            Add("fewer in the pack than was counted: put right until they begin", () =>
            {
                VillageDef d = Def(); VillageState s = New(d); Grow(d, s, 1);
                VillageRules.Give(d, s, "1", Pack("Wood", 10, 0), 2, Day); Receipt r = s.Receipts[0];
                T.False(VillageRules.Past(s, r), "open"); T.True(VillageRules.Really(d, s, "1", "Wood", 6), "changed"); T.Eq(6, s.Stock["Wood"], "wood"); T.False(VillageRules.Really(d, s, "1", "Wood", 6), "once");
                T.Eq(4, VillageRules.Give(d, Again(s), "2", Pack("Wood", 9, 0), 2, Day).Of("Wood"), "four more");
                VillageRules.Give(d, s, "2", Pack("Wood", 9, 0), 2, Day); Grow(d, s, 3);
                T.True(VillageRules.Past(s, r), "over"); T.False(VillageRules.Really(d, s, "1", "Wood", 0), "too late"); T.Eq(0, s.Stock["Wood"], "never below nothing");
                Receipt again = Again(s).Receipts[1]; T.Eq(1, again.Site, "number is saved");
                T.Eq(4, VillageRules.Give(d, s, "2", Pack("Wood", 9, 0), 9, Day).Of("Wood"), "the same delivery again: the same answer"); T.Eq(0, s.Stock["Wood"], "and counts nothing");
            });
            Add("helpers make it quicker, an answer or a raid slower, and a clock that ran back does no harm", () =>
            {
                VillageDef d = Def(); VillageState s = New(d); s.Helpers = 2; Grow(d, s, 1); VillageRules.Fill(d, s, 1, Day); Grow(d, s, 100);
                T.Eq(820.0, s.SiteTo, "two tenths less");
                VillageRules.Ask(d, s, "guest", true); VillageRules.Answer(d, s, "x", "guest", 0, new List<Offered>(), 100, Day, 3, out bool ok); T.True(ok, "answered");
                T.Eq(1720.0, s.SiteTo, "half a day more");
                s.SiteFrom = 1e6; s.SiteTo = 1e6 + 5; T.Eq("", Grow(d, s, 50), "not done"); T.Eq(950.0, s.SiteTo, "begins again from now");
            });
            Add("one that's picked stays picked; one the file doesn't have any more is dropped", () =>
            {
                VillageDef d = Def(); VillageState s = New(d); Grow(d, s, 1); VillageRules.Give(d, s, "1", Pack("Wood", 5, 0), 2, Day);
                s.Did["guest"] = 0; Grow(d, s, 3); T.Eq("field.kept", s.Site.Id, "still the field");
                VillageDef e = Def(Sample.Replace("plot kept at 0 -12 size 12 for field", "plot kept2 at 0 -12 size 12 for field"));
                T.Eq("picked", Grow(e, s, 4), "another one"); T.True(s.Site.Plot != "kept", "on another plot"); T.Eq(5, s.Stock["Wood"], "wood is kept");
                VillageState t = New(d); VillageRules.Skip(d, t); T.Eq(2, VillageRules.Builds(d, t).Count, "stands"); T.Eq(1, VillageRules.Builds(e, t).Count, "its plot is gone: left as it is");
            });
            Add("a village from 0.5.0 keeps what it has, at every stage", () =>
            {
                VillageDef old = VillageDef.Read("meadows", File.ReadAllText(Path.Combine(T.Folder("Tests/RulesTests"), "meadows-0.5.0.txt")));
                VillageDef d = VillageDef.Read("meadows", File.ReadAllText(Path.Combine(T.Folder("NpcVillages/starters"), "meadows.village")));
                foreach (string path in new[] { "", "farming", "crafting", "fighting" })
                    for (int stage = 0; stage <= 3; stage++)
                    {
                        VillageState s = VillageRules.Found("a"); s.Shore = 1;
                        for (int i = 0; i < stage; i++) VillageRules.Skip(old, s);
                        if (stage == 3 && path.Length > 0) { VillageRules.Pick(old, s, path, 0, Day); VillageRules.Skip(old, s); }
                        if (stage > 0) s.Did["refugees"] = 0;
                        foreach (BuildDef b in VillageRules.Builds(old, s)) s.Built.Add(b.Id);
                        VillageState was = Again(s);
                        s = VillageState.Read(s.Save());
                        VillageRules.Tick(d, s, 10, Day, 0, 0);
                        T.Eq(was.Stage, s.Stage, "stage"); T.Eq(was.PathStands, s.PathStands, "path");
                        Dictionary<string, BuildDef> now = VillageRules.Builds(d, s).ToDictionary(b => b.Id);
                        foreach (BuildDef b in VillageRules.Builds(old, was))
                        {
                            T.True(now.TryGetValue(b.Id, out BuildDef n), $"{b.Id} is still one of its buildings at stage {stage}");
                            T.Near(b.X, n.X, b.Id + " x"); T.Near(b.Z, n.Z, b.Id + " z"); if (b.Id != "refuge") T.Near(b.Turn, n.Turn, b.Id + " turn"); // (a house needs the other way round there; what stands stays as it is)
                        }
                        T.Eq(VillageRules.Builds(old, was).Count, now.Count, "and nothing was added");
                        T.Eq(string.Join(",", VillageRules.People(old, was).Select(p => p.Slot)), string.Join(",", VillageRules.People(d, s).Select(p => p.Slot)), "the same people");
                        if (stage > 0) T.Eq("field", VillageRules.WorkPlace(d, s, d.Workers.Find(w => w.Slot == "farmer")).Id, "the farmer's field");
                        T.Eq(s.Save(), Again(s).Save(), "saved"); VillageRules.Tick(d, s, 11, Day, 0, 0); T.Eq(now.Count, VillageRules.Builds(d, s).Count, "taken over once");
                    }
            });
            Add("what was brought before the update isn't lost", () =>
            {
                VillageDef old = VillageDef.Read("meadows", File.ReadAllText(Path.Combine(T.Folder("Tests/RulesTests"), "meadows-0.5.0.txt")));
                VillageDef d = VillageDef.Read("meadows", File.ReadAllText(Path.Combine(T.Folder("NpcVillages/starters"), "meadows.village")));
                d.Measure(_ => 1f);
                VillageState s = VillageRules.Found("a");
                VillageRules.Give(old, s, "1", Pack("Wood", 100, 0, "Steak", 30, 10), 0, Day); T.True(s.ReadyAt > 0, "all there, and waiting");
                s = Again(s);
                VillageRules.Tick(d, s, 5000, Day, 0, 0);
                T.Eq(0, s.Stage, "no stage without its buildings"); T.Eq(100, s.Stock["Wood"], "wood"); T.Eq(300, s.Food, "food");
                Grow(d, s, 5000); T.Eq("begun", Grow(d, s, 5001), "it begins with what it has"); T.Eq(60, s.Stock["Wood"], "the rest is for the next");
                VillageRules.Skip(old, s = VillageRules.Found("b")); VillageRules.Skip(old, s); VillageRules.Give(old, s, "1", Pack("Bronze", 20, 0, "RoundLog", 10, 0), 0, Day);
                VillageRules.Tick(d, s, 1, Day, 0, 0); T.Eq(20, s.Got["Bronze"], "still asked for by the stage"); T.Eq(10, s.Stock["RoundLog"], "for the hall");
                VillageState t = VillageRules.Found("c"); VillageRules.Give(old, t, "1", Pack("Wood", 100, 0, "Steak", 30, 10), 0, Day); VillageRules.Tick(old, t, 5000, Day, 0, 0); T.Eq(1, t.Stage, "with the old file it goes on as before");
            });
            Add("the whole meadows village, delivery by delivery", () =>
            {
                VillageDef d = VillageDef.Read("meadows", File.ReadAllText(Path.Combine(T.Folder("NpcVillages/starters"), "meadows.village")));
                d.Measure(n => Blueprint.Read(File.ReadAllText(Path.Combine(T.Folder("NpcVillages/starters"), n + ".blueprint"))).Reach);
                VillageState s = VillageRules.Found("a"); s.Shore = 1; double now = 1; var order = new List<string>();
                for (int i = 0; i < 400; i++, now += 60)
                {
                    VillageRules.Tick(d, s, now, Day, 0, 0);
                    if (VillageRules.MayPick(d, s)) VillageRules.Pick(d, s, "farming", now, Day);
                    if (Grow(d, s, now) == "picked") order.Add(s.Stage + ":" + s.Site.Kind);
                    if (s.Job == JobState.None) VillageRules.TakeJob(d, s);
                    foreach (int f in s.Foes.ToList()) VillageRules.FoeFell(d, s, s.Mark, f, now, Day);
                    // whatever it asks for, a little at a time
                    foreach (Need n in VillageRules.SiteNeeds(d, s).Concat(VillageRules.Needs(d, s)).Where(n => !n.Met).ToList()) VillageRules.Give(d, s, $"{i}{n.Prefab}", Pack(n.Prefab, 7, 0), now, Day);
                    if (VillageRules.Next(d, s) != null) VillageRules.Give(d, s, i + "f", Pack("Steak", 5, 10), now, Day);
                    if (i % 7 == 0) s = Again(s);
                }
                T.True(s.PathStands, "gets to the end: " + s.Save());
                T.Eq("0:farm,0:longhouse,1:palisade,1:watchtower,2:hall,2:house,3:barn,3:house", string.Join(",", order), "in this order");
            });
            Add("begun by hand", () =>
            {
                VillageDef d = Def(); VillageState s = New(d); Grow(d, s, 1);
                T.True(VillageRules.Begin(d, s, "castle", "", 1, 60).Contains("house"), "no such building"); T.True(VillageRules.Begin(d, s, "house", "nowhere", 1, 60) != null, "no such plot");
                T.True(VillageRules.Begin(d, s, "house", "kept", 1, 60) != null, "kept for a field"); T.Eq("field.kept", s.Site.Id, "still as it was");
                T.True(VillageRules.Begin(d, s, "House", "BIG", 1, 60) == null, "begins"); T.Eq("house.big", s.Site.Id, "there"); T.Eq(61.0, s.SiteTo, "a minute");
                T.True(VillageRules.Begin(d, s, "house", "", 1, 60) != null, "busy"); T.Eq("done", Grow(d, s, 61), "done");
            });
            Add("pieces go up from the ground, what's inside at the end", () =>
            {
                Blueprint b = Blueprint.Read("bed;;0;0.1;0;0;0;0;1\nroof;;0;3;0;0;0;0;1\nfloor;;0;0;0;0;0;0;1\nwall;;2;1;0;0;0;0;1\nwall;;-2;1;0;0;0;0;1");
                T.Eq("floor,wall,wall,roof,bed", string.Join(",", SiteRules.Order(b, p => p == "bed").Select(i => b.Parts[i].Prefab)), "order");
                T.Eq(0, SiteRules.Due(5, 0), "none"); T.Eq(2, SiteRules.Due(5, 0.5), "two"); T.Eq(5, SiteRules.Due(5, 1), "all"); T.Eq(5, SiteRules.Due(5, 7), "no more");
                List<SiteRules.Prop> props = SiteRules.Props(b, false);
                T.Eq(6, props.Count, "poles and piles"); T.Eq(0, SiteRules.Props(b, true).Count, "none round the village");
                P3 at = SiteRules.Stand(b, new P3(2, 1, 0), false); T.True(at.X > 2.9f && Math.Abs(at.Z) < 0.1f, "beside the wall: " + at);
                at = SiteRules.Stand(b, new P3(0, 3, -20), true); T.True(at.Z > -18.5f && at.Z < -18f, "inside the ring: " + at);
            });
            Add("poles and piles stay close by, for every building there is", () =>
            {
                foreach (string f in Directory.GetFiles(T.Folder("NpcVillages/starters"), "*.blueprint").Where(f => !f.Contains("palisade")))
                {
                    Blueprint b = Blueprint.Read(File.ReadAllText(f));
                    foreach (SiteRules.Prop p in SiteRules.Props(b, false)) T.True(p.Part.Pos.Flat < b.Reach * 1.2f + 1.4f, $"{Path.GetFileName(f)}: {p.Part.Prefab} at {p.Part.Pos}");
                }
            });
            Add("a plot written into a file", () =>
            {
                string file = "# mine\nname A   # a name\nneed beds\nplot a at 1 1\nplot b at 9 9 size 4 # old\n\n# the first\nstage One\nplot x at 3 3\n";
                var p = new PlotDef { Name = "c", X = -3.04f, Z = 12.36f, Turn = 90f, Size = 8f }; p.For.Add("hall"); p.For.Add("house");
                string now = PlotRules.Set(file, "c", p);
                T.Eq(file.Replace("# old\n", "# old\nplot c at -3 12.4 turn 90 size 8 for hall house\n"), now, "after the last one");
                p.X = 0; T.Eq(now.Replace("at -3 ", "at 0 "), PlotRules.Set(now, "C", p), "in its own place");
                T.Eq(file, PlotRules.Set(now, "c", null), "and out again"); T.Eq(file, PlotRules.Set(file, "zz", null), "nothing to take out");
                T.Eq("name A\nplot c at 0 12.4 turn 90 size 8 for hall house\n# the first\nstage One", PlotRules.Set("name A\n# the first\nstage One", "c", p), "the first plot, over the heading's comment");
                T.Eq("name A\r\nplot c at 0 12.4 turn 90 size 8 for hall house\r\nstage One", PlotRules.Set("name A\r\nstage One", "c", p), "Windows line ends");
                VillageDef d = VillageDef.Read("x", now); T.Near(12.4f, d.Plot("c").Z, "read back"); T.Eq("hall,house", string.Join(",", d.Plot("c").For), "for");
            });
            Add("how much room there is for a plot", () =>
            {
                VillageDef d = Def();
                float? R(string f) => 3f;
                T.Near(4.8f, PlotRules.Room(d, 0, -20.4f, "", R), "beside the kept one"); T.Near(10f, PlotRules.Room(d, 23, 0, "small", R), "up to the edge");
                T.Near(0f, PlotRules.Room(d, 0, -12, "", R), "on another"); T.True(PlotRules.Room(d, 0, -12, "kept", R) > 12f, "its own place doesn't count");
                T.Near(0f, PlotRules.Room(d, 40, 0, "", R), "outside");
            });
            Add("one limit for all villages in a frame", () =>
            {
                var b = new FrameBudget(); int n = 0;
                for (int village = 0; village < 3; village++) while (b.Take(7, 8)) n++;
                T.Eq(8, n, "together"); T.True(b.Take(8, 8), "the next frame"); T.Eq(8, b.Peak, "most"); b.Forget(); T.Eq(0, b.Peak, "looked at");
            });
        }
    }
}
