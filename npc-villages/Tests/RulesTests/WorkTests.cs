using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NpcVillages.Tests
{
    /// <summary>The farmer, the cook and the fisherman.</summary>
    internal static class WorkTests
    {
        private const double Day = 1800;
        private static string Starter(string file) => File.ReadAllText(Path.Combine(T.Folder("NpcVillages/starters"), file));
        private static VillageDef Def() { VillageDef d = VillageDef.Read("meadows", Starter("meadows.village")); T.Eq("", string.Join("|", d.Problems), "problems"); return d; }
        private static VillageState At(int stage, int shore = 1) { var s = new VillageState { Id = "v", Stage = stage, Shore = shore }; foreach (string x in new[] { "elder", "cook", "farmer", "fisherman", "trader" }) s.Made.Add(x); return s; }
        private static VillageState Again(VillageState s) => VillageState.Read(s.Save()) ?? throw new Fail("can't be read: " + s.Save());
        private static string Say(IEnumerable<Goods> g) => string.Join(",", g.OrderBy(x => x.Prefab, StringComparer.Ordinal));
        private const string AllOf = "Carrot 2,DeerStew 1,FishRaw 3";

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string n, Action a) => tests.Add(new KeyValuePair<string, Action>("Work: " + n, a));

            Add("three of them, and what each makes", () =>
            {
                VillageDef d = Def();
                T.Eq("first,second,farmer,cook,fisherman", string.Join(",", d.Workers.Select(w => w.Slot)), "who"); T.Eq(2, d.Workers.Count(w => w.Kind == WorkKind.Build && w.Makes.Count == 0), "two who build");
                T.Eq(AllOf, Say(VillageRules.MakesOf(d, At(1), 0)), "at Fed"); T.Eq("DeerStew 1", Say(VillageRules.MakesOf(d, At(0), 0)), "only the cook lives there from the start");
                T.Eq("", Say(VillageRules.MakesOf(d, new VillageState { Id = "v", Stage = 3, Shore = 1 }, 0)), "a village without people makes nothing");
            });
            Add("it comes with the shares, by the clock, and never counts for the next stage", () =>
            {
                VillageDef d = Def(); VillageState s = At(1);
                VillageRules.Tick(d, s, 0, Day, 2, 3); VillageRules.Tick(d, s, 2 * Day, Day, 2, 3); s = Again(s);
                T.Eq(1, s.Shares, "a share"); T.Eq(AllOf, Say(s.Aside.Select(g => new Goods(g.Key, g.Value))), "with theirs"); T.Eq(0, s.Food, "no food for the village"); T.Eq(0, s.Got.Count, "nothing else either");
                VillageRules.Tick(d, s, 50 * Day, Day, 2, 3); T.Eq(3, s.Shares, "full"); T.Eq(3, s.Aside["DeerStew"], "and no more of theirs than shares");
                T.Eq("CookedMeat 9,Carrot 6,DeerStew 3,FishRaw 9,Honey 6", string.Join(",", VillageRules.Collect(d, s, "a", 50 * Day, Day, 2).OrderBy(x => x.Prefab == "CookedMeat" ? "" : x.Prefab, StringComparer.Ordinal)), "picked up together");
                T.Eq(5, VillageRules.Collect(d, s, "a", 50 * Day, Day, 2).Count, "asked twice: the same answer"); T.Eq(0, VillageRules.Waiting(d, s).Count, "and nothing left");
            });
            Add("who's dead, has joined a player or was sent off makes nothing, until someone's due back", () =>
            {
                VillageDef d = Def(); WorkerDef cook = d.Workers.Find(w => w.Slot == "cook");
                VillageState s = At(1); VillageRules.Left(s, "cook", 100, Day, 3);
                T.False(VillageRules.Works(d, s, cook, 100 + 2.9 * Day), "gone"); T.True(VillageRules.Works(d, s, cook, 100 + 3 * Day), "someone new");
                s = At(1); s.Away["cook"] = 5 * Day; s.Made.Remove("cook"); T.False(VillageRules.Works(d, s, cook, 4 * Day), "away"); T.True(VillageRules.Works(d, s, cook, 5 * Day), "back"); T.True(VillageRules.People(d, s).All(p => p.Slot != "cook"), "not there meanwhile");
                VillageRules.Tick(d, s, 0, Day, 2, 9); VillageRules.Tick(d, s, 8 * Day, Day, 2, 9); T.Eq(4, s.Shares, "four shares"); T.Eq(2, s.Aside["DeerStew"], "two with a stew");
            });
            Add("no water, no fisherman, and nothing else changes", () =>
            {
                VillageDef d = Def();
                foreach (int shore in new[] { 0, -1 })
                {
                    VillageState s = Again(At(1, shore)); T.Eq(shore, s.Shore, "saved");
                    T.False(VillageRules.People(d, s).Any(p => p.Slot == "fisherman"), "nobody"); T.Eq("Carrot 2,DeerStew 1", Say(VillageRules.MakesOf(d, s, 0)), "the others go on");
                    T.False(VillageRules.ShopList(d, s, _ => true).Contains("Fish"), "no fish for sale"); T.True(VillageRules.ShopList(d, s, _ => true).Contains("Honey"), "but a shop");
                }
                VillageState w = At(1); w.ShoreAt = new P3(40.5f, 0, -3); w.ShoreLook = new P3(46, 0, -3.25f); w = Again(w);
                T.Eq(1, w.Shore, "water"); T.Near(40.5f, w.ShoreAt.X, "where"); T.Near(-3.25f, w.ShoreLook.Z, "and which way"); T.True(VillageRules.ShopList(d, w, _ => true).Contains("FishRaw:3:"), "fish for sale");
                VillageRules.Left(w, "fisherman", 0, Day, 3); T.False(VillageRules.ShopList(d, w, _ => true).Contains("Fish"), "not without them");
            });
            Add("looking for a shore", () =>
            {
                bool Out(Func<float, float?> g, out float at, out bool unknown) => VillageRules.ShoreOut(6, 60, 30, g, out at, out _, out unknown);
                T.True(Out(r => r < 41 ? 32 : 27, out float a, out bool u), "a lake"); T.Near(40, a, "on the last dry ground");
                T.False(Out(r => 32, out _, out u), "dry"); T.False(u, "and that's certain"); T.False(Out(r => r < 80 ? 32 : 27, out _, out u), "too far"); T.False(Out(r => r < 59 ? 32f : (float?)null, out _, out u), "not loaded"); T.True(u, "so it can't be told");
                T.False(Out(r => r < 30 ? 32 : r < 50 ? 29.8f : 27, out _, out u), "past a long marsh"); T.False(Out(r => 27, out _, out u), "no land at all");
            });
            Add("the cook moves with the buildings", () =>
            {
                VillageDef d = Def(); WorkerDef cook = d.Workers.Find(w => w.Slot == "cook"); VillageState s = At(1);
                T.True(VillageRules.WorkPlace(d, s, cook) == null, "nothing stands yet"); s.Built.Add("fire"); T.Eq("fire", VillageRules.WorkPlace(d, s, cook).Id, "the fire"); s.Built.Add("longhouse"); VillageRules.Tick(d, s, 0, 1800, 0, 0); T.Eq("longhouse", VillageRules.WorkPlace(d, s, cook).Id, "the longhouse of an earlier version");
                s = At(0); s.Built.Add("fire"); VillageRules.SkipStage(d, s); T.True(VillageRules.WorkPlace(d, s, cook).Id == "fire", "one that isn't up yet doesn't count"); s.Built.Add("longhouse.south"); T.Eq("longhouse.south", VillageRules.WorkPlace(d, s, cook).Id, "one of the new kind");
            });
            Add("a field goes round: sown, grown, reaped, sown", () =>
            {
                var f = new FieldState(); FieldState Saved() { FieldState r = FieldState.Read(f.Save()); T.Eq(f.Save(), r.Save(), "saved"); return r; }
                T.Near(0f, f.Look(0, 0, 100), "bare"); f.One(3, 10, 100); T.Near(1f, f.Look(0, 10, 100), "one sown"); T.Near(0f, f.Look(1, 10, 100), "the next not"); f.One(3, 20, 100); f.One(3, 30, 100); f = Saved();
                T.Eq(FieldPhase.Grow, f.Phase, "growing"); T.Near(1.5f, f.Look(2, 80, 100), "half grown"); f.One(3, 40, 100); T.Eq(0, f.Done, "nothing to do to them"); T.False(f.Tick(129, 100), "not yet"); T.True(f.Tick(1e6, 100), "ripe, also after a long time away"); f = Saved();
                T.Near(3f, f.Look(0, 1e6, 100), "ripe"); f.One(3, 1e6, 100); T.Near(0f, f.Look(0, 1e6, 100), "reaped"); T.Near(3f, f.Look(1, 1e6, 100), "the next not"); f.One(3, 1e6, 100); f.One(3, 1e6, 100); T.Eq(FieldPhase.Sow, f.Phase, "from the start");
                f = new FieldState { Phase = FieldPhase.Grow, At = 1e9 }; f.Tick(50, 100); T.Near(150f, (float)f.At, "a clock that ran back");
                foreach (string bad in new[] { null, "", "x", "7:1:1", "1:-2:3", "1:2", "0:1:NaN" }) T.Eq("0:0:0", FieldState.Read(bad).Save(), "can't be read: " + bad);
            });
            Add("where things grow: by the file's own crops, or in rows inside the fence", () =>
            {
                List<FieldSpot> rows = VillageRules.FieldSpots(Blueprint.Read(Starter("field.blueprint")), _ => false);
                T.True(rows.Count >= 12 && rows.Count <= 30, "a field full: " + rows.Count); T.True(rows.All(p => Math.Abs(p.Pos.X) < 3.6 && Math.Abs(p.Pos.Z) < 3.6), "inside the fence"); T.Eq(rows.Count, rows.Select(p => p.Pos.ToString()).Distinct().Count(), "each its own place");
                for (int i = 1; i < rows.Count; i++) T.True((rows[i].Pos - rows[i - 1].Pos).Flat < 3.5f, "no long walks");
                string own = "#Pieces\nwood_fence;B;0;0;0;0;0;0;1;;1;1;1\n" + string.Concat(Enumerable.Range(0, 90).Select(i => $"sapling_turnip;B;{i % 10};0;{1 + i / 10};0;0;0;1;;1;1;1\n"));
                List<FieldSpot> his = VillageRules.FieldSpots(Blueprint.Read(own), p => p.StartsWith("sapling")); T.Eq(VillageRules.MostPlants, his.Count, "not more than a game can draw"); T.True(his.All(p => p.Crop == "sapling_turnip"), "his crop"); T.True(his.Max(p => p.Pos.Z) - his.Min(p => p.Pos.Z) >= 7, "from all over the field");
                T.Eq(0, VillageRules.FieldSpots(Blueprint.Read("#Pieces\nwood_fence;B;0;0;0;0;0;0;1;;1;1;1\nwood_fence;B;1;0;1;0;0;0;1;;1;1;1"), _ => false).Count, "no room");
            });
            Add("a worker that can't be is named and left out", () =>
            {
                VillageDef d = VillageDef.Read("x", "stage A\nperson e elder at 0 0\nperson v villager at 1 1\nbuild hut at 5 5\nworker e\nkind cook\nin hut\nworker nobody\nkind fish\nworker v\nkind field\nin barn\nworker v\nkind cook\nin hut");
                T.Eq(5, d.Problems.Count, string.Join(" | ", d.Problems)); T.Eq(0, d.Workers.Count, "none");
            });
            Add("how many live in a grown village", () =>
            {
                VillageDef d = Def(); T.Eq(11, VillageRules.People(d, At(3)).Count, "at Thriving, by the water"); T.Eq(10, VillageRules.People(d, At(3, -1)).Count, "away from it");
                foreach (StageDef p in d.Paths) { VillageState s = At(3); s.Path = p.Key; s.PathStands = true; T.Eq(13, VillageRules.People(d, s).Count, p.Key); }
                VillageState all = At(3); all.Path = "farming"; all.PathStands = true; all.Did["refugees"] = 0; all.Did["lost_scout"] = 0; all.Did["settler"] = 0; T.Eq(16, VillageRules.People(d, all).Count, "with everyone who can come");
            });
        }
    }
}
