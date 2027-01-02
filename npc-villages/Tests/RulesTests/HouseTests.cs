using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace NpcVillages.Tests
{
    /// <summary>The houses the mod designs itself (HouseOne, HouseChecks, HouseRules).</summary>
    internal static class HouseTests
    {
        private static Dictionary<string, PieceShape> s_shapes;

        /// <summary>
        /// The sizes of the game's pieces, from a list made of one's own copy of the game: it isn't part of this project. Its place:
        /// NPCV_PIECES, or where the blueprint skill keeps it. Null when it isn't there.
        /// </summary>
        public static Dictionary<string, PieceShape> Shapes()
        {
            if (s_shapes != null) return s_shapes;
            string path = Environment.GetEnvironmentVariable("NPCV_PIECES") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude/skills/valheim-blueprint/data/pieces.json");
            if (!File.Exists(path)) return null;
            var all = new Dictionary<string, PieceShape>();
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            V3 V(JsonElement e) => new V3(e[0].GetDouble(), e[1].GetDouble(), e[2].GetDouble());
            bool B(JsonElement e) => e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.Number && e.GetDouble() != 0;
            foreach (JsonProperty p in doc.RootElement.EnumerateObject())
            {
                string n = p.Name;
                var s = new PieceShape
                {
                    Material = p.Value.GetProperty("mat").ValueKind == JsonValueKind.Number ? p.Value.GetProperty("mat").GetInt32() : 0, Supports = B(p.Value.GetProperty("sup")),
                    Door = n == "wood_gate" || n == "wood_door" || n == "darkwood_gate", Fire = n == "fire_pit" || n == "hearth", Bed = n == "bed", Warms = n == "hearth" ? 13 : n == "fire_pit" ? 8 : 0, Used = n == "bed" || n.StartsWith("piece_chest"),
                };
                foreach (JsonElement c in p.Value.GetProperty("cols").EnumerateArray())
                    s.Boxes.Add(new SolidBox { C = V(c.GetProperty("c")), H = V(c.GetProperty("h")), A0 = V(c.GetProperty("A")[0]), A1 = V(c.GetProperty("A")[1]), A2 = V(c.GetProperty("A")[2]), Solid = B(c.GetProperty("solid")), Leaky = B(c.GetProperty("leaky")), Mesh = B(c.GetProperty("mesh")) }.Ready());
                all[n] = s.Named(n);
            }
            return s_shapes = all;
        }

        public static PieceShape Shape(string n) => Shapes().TryGetValue(n, out PieceShape s) ? s : null;
        private static List<string> Wrong(HouseRecipe r, List<HousePart> parts, Func<double, double, double> ground = null) => new HouseChecks(parts, Shape, ground).Problems(r);
        private static readonly HouseRecipe Full = new HouseRecipe { Plains = true, Shingles = true, Porch = true, Wing = 1 };

        private static void Caught(string word, List<string> wrong) => T.True(wrong.Any(w => w.Contains(word)), $"\"{word}\" among: {(wrong.Count == 0 ? "nothing" : string.Join("; ", wrong))}");

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string n, Action a) => tests.Add(new KeyValuePair<string, Action>("House: " + n, a));

            Add("54 versions, each with its own name", () =>
            {
                List<HouseRecipe> all = HouseRecipe.All();
                T.Eq(54, all.Count, "versions"); T.Eq(54, all.Select(r => r.Name).Distinct().Count(), "names");
                foreach (HouseRecipe r in all) T.Eq(r.Name, HouseRecipe.Read(r.Name).Name, "read again");
                T.Eq(null, HouseRecipe.Read("house1_forest_8m_shingles"), "shingles need tar");
            });
            Add("the same recipe gives the same pieces", () => T.Eq(HouseOne.Build(Full).Count, HouseRules.Change(Full, Full).Stay, "all stay"));
            Add("nothing from the Plains in a Black Forest village", () =>
            {
                foreach (HouseRecipe r in HouseRecipe.All().Where(r => !r.Plains))
                    T.Eq(null, HouseOne.Build(r).Select(p => p.Prefab).FirstOrDefault(p => p.Contains("darkwood") || p.Contains("crystal") || p.Contains("iron")), r.Name);
            });
            Add("a house grows without being taken down", () =>
            {
                foreach (HouseRecipe a in HouseRecipe.All())
                    foreach (HouseRecipe b in HouseRecipe.All().Where(a.GrowsInto))
                    {
                        HouseChange c = HouseRules.Change(a, b);
                        int was = HouseOne.Build(a).Count;
                        T.Eq(was, c.Stay + c.Away.Count, "pieces of " + a.Name); T.Eq(HouseOne.Build(b).Count, c.Stay + c.New.Count, "pieces of " + b.Name);
                        T.True(c.Stay >= was * .6, $"{a.Name} to {b.Name}: {c.Stay} of {was} stay");
                        T.False(c.Away.Any(p => p.Prefab == "bed" || p.Prefab == "fire_pit" || p.Prefab == "wood_gate"), $"beds, fire and door stay from {a.Name} to {b.Name}");
                    }
            });
            Add("the drawings are the ones Villagers has", () =>
            {
                // Villagers draws the same houses for players, from a copy of HouseKit and HouseOne. Changed on purpose? Copy them
                // there once the checks here pass, then put the new number in both tests
                ulong h = 14695981039346656037UL;
                foreach (HouseRecipe r in HouseRecipe.All())
                    foreach (char c in r.Name + string.Concat(HouseOne.Build(r).Select(p => p.Key))) h = unchecked((h ^ c) * 1099511628211UL);
                T.Eq(666106503700376040UL, h, "the drawings");
            });
            Add("each line keeps its place while it grows", () =>
            {
                T.Eq(15, HouseLines.For(false).Count, "forest lines"); T.Eq(30, HouseLines.For(true).Count, "Plains lines");
                T.Eq(45, HouseLines.All.Select(l => l.Name).Distinct().Count(), "names");
                foreach (HouseLine l in HouseLines.All)
                {
                    T.True(l.Steps.Count >= 2 && l.Steps.Count <= VillageDef.MostLevel, l.Name + " has 2 or 3 steps");
                    T.Eq(l.Goal.Name, l.Steps.Last().Name, "ends as it's meant to");
                    for (int i = 1; i < l.Steps.Count; i++) T.True(l.Steps[i - 1].GrowsInto(l.Steps[i]), l.File(i + 1));
                    foreach (string f in l.Files) T.True(HouseLines.Read(f, out int n) == l && l.File(n) == f, f + " reads back");
                    Blueprint last = HouseLines.Draw(l.File(l.Steps.Count));
                    T.Near(HouseRules.Across(l.Goal), last.Reach * 2f, l.Name + " stands in the middle of its plot");
                    for (int i = 1; i < l.Steps.Count; i++)
                    {
                        Blueprint a = HouseLines.Draw(l.File(i)), b = HouseLines.Draw(l.File(i + 1));
                        HouseChange c = HouseRules.Change(l.Steps[i - 1], l.Steps[i]);
                        Dictionary<int, int> same = PartRules.Common(a, b);
                        T.Eq(c.Stay, same.Count, l.File(i) + ": pieces that stay");
                        T.Eq(same.Count, same.Values.Distinct().Count(), "each for one");
                        foreach (KeyValuePair<int, int> k in same) T.True(a.Parts[k.Key].Prefab == b.Parts[k.Value].Prefab && (a.Parts[k.Key].Pos - b.Parts[k.Value].Pos).Flat < .03f, "the same piece in the same place");
                        T.True(a.Hash != b.Hash, "told apart");
                    }
                }
                foreach (string no in new[] { "house1", "house1-8m-porch", "house1-8m-porch-3", "house1-8m-porch-0", "house1-9m-porch-1", "house_1", "", null }) T.False(HouseLines.Is(no), no + " is no drawn house");
            });
            const string village = "radius 30\nneed beds\nplot big at 0 15 size 18\nplot tight at 0 -15 turn 90 size 12\nplot tiny at 15 0 size 7\nstage One\nwant beds 8\nlevel 3\nbuilding house\ndesign house1\ngives beds 4\nbring Wood 1\n";
            VillageDef Read(string text) { VillageDef d = VillageDef.Read("x", text); T.Eq("", string.Join("|", d.Problems), "problems"); T.Eq("", string.Join("|", d.Measure(n => HouseLines.Draw(n)?.Reach)), "sizes"); return d; }
            Add("a village picks one that fits and grows it", () =>
            {
                VillageDef d = Read(village);
                var seen = new HashSet<string>();
                for (int k = 0; k < 20; k++)
                {
                    VillageState s = VillageRules.Found("v" + k);
                    T.True(VillageRules.Skip(d, s) && VillageRules.Skip(d, s), "two houses");
                    T.Eq("big,tight", string.Join(",", s.Added.Select(a => a.Plot).OrderBy(x => x)), "on the two plots with room");
                    string big = s.Added.Find(a => a.Plot == "big").File, tight = s.Added.Find(a => a.Plot == "tight").File;
                    seen.Add(big);
                    T.Eq("house1-6m-porch-1", tight, "only the smallest fits on 12 m");
                    T.Eq(3, HouseLines.Read(big, out _).Steps.Count, "room for all of it");
                    foreach (string id in s.Added.Select(a => a.Id)) s.Built.Add(id);
                    var was = new List<string>();
                    while (VillageRules.Skip(d, s)) foreach (BuildDef b in VillageRules.AllBuilds(d, s)) { s.Built.Add(b.Id); if (b.Id == "house.big") was.Add(b.File); }
                    T.Eq(3, VillageRules.AllBuilds(d, s).Find(b => b.Id == "house.big").Level, "all it can be");
                    T.Eq(2, VillageRules.AllBuilds(d, s).Find(b => b.Id == "house.tight").Level, "all there's room for");
                    T.True(was.All(f => HouseLines.Same(f, big)), "never another house");
                    VillageState again = VillageState.Read(s.Save());
                    T.Eq(string.Join(",", VillageRules.AllBuilds(d, s).Select(b => b.File)), string.Join(",", VillageRules.AllBuilds(d, again).Select(b => b.File)), "the same after loading");
                }
                T.True(seen.Count > 2, "not always the same house: " + seen.Count);
            });
            Add("the commands know it builds on", () =>
            {
                VillageDef d = Read(village);
                VillageState s = VillageRules.Found("v");
                VillageRules.Skip(d, s);
                string id = s.Added[0].Id, file = s.Added[0].File;
                s.Built.Add(id);
                T.Eq(null, VillageRules.Raise(d, s, id, 0, 10, 60), "begins");
                T.True(VillageRules.BuildsOn(d, s), "builds on"); T.True(HouseLines.Same(file, s.Site.File), "the same house");
                VillageRules.Skip(d, s); s.Built.Add(id);
                T.Eq(null, VillageRules.Raise(d, s, id, 1, 10, 60), "back again"); T.Eq(file, s.Site.File, "to what it was");
                VillageRules.Skip(d, s); s.Built.Add(id);
                T.True(VillageRules.LevelWords(d, s, new List<string>())[1].Contains("15 versions of house1"), "said in one go");
            });
            Add("a design beside files: each in turn", () =>
            {
                VillageDef d = Read("radius 30\nneed beds\nplot a at 0 20 size 18\nplot b at 0 -20 size 18\nstage One\nwant beds 8\nbuilding house\nfile mine\ndesign house1 plains\ngives beds 4\n");
                d.Measure(n => n == "mine" ? 4f : HouseLines.Draw(n)?.Reach);
                VillageState s = VillageRules.Found("v");
                VillageRules.Skip(d, s); VillageRules.Skip(d, s);
                T.Eq("mine", s.Added[0].File, "first"); T.True(HouseLines.Is(s.Added[1].File), "then a drawn one");
            });
            Add("no room for a design is said once", () =>
            {
                VillageDef d = VillageDef.Read("x", village.Replace("size 18", "size 8").Replace("size 12", "size 8"));
                T.Eq(1, d.Measure(n => HouseLines.Draw(n)?.Reach).Count, "lines");
            });
            if (Shapes() == null) { Console.WriteLine("(no list of the game's pieces here: the houses' own checks are left out)"); return; }

            foreach (HouseRecipe r in HouseRecipe.All()) Add("check " + r.Name, () => T.Eq("", string.Join("; ", Wrong(r, HouseOne.Build(r))), "wrong with it"));
            // the checks have to see what's wrong, or a pass says nothing
            Add("catches: no walls under the roof", () => Caught("would fall", Wrong(Full, HouseOne.Build(Full).Where(p => p.Stage == "roof" || p.Prefab == "bed" || p.Stage == "floorplan").ToList())));
            Add("catches: a flue that's shut", () =>
            {
                List<HousePart> h = HouseOne.Build(Full);
                foreach (double x in new[] { -1.0, 1 }) foreach (double z in new[] { -7.0, -9 }) h.Add(new HousePart { Prefab = "stone_floor_2x2", X = x, Y = 7.1, Z = z });
                Caught("smoke", Wrong(Full, h));
            });
            Add("catches: a wall behind the door", () =>
            {
                List<HousePart> h = HouseOne.Build(Full);
                for (int x = -2; x <= 2; x += 2) h.Add(new HousePart { Prefab = "stone_wall_2x1", X = x, Y = 1, Z = -1 });
                for (int x = -2; x <= 2; x += 2) h.Add(new HousePart { Prefab = "stone_wall_2x1", X = x, Y = 2, Z = -1 });
                Caught("can't get to the room", Wrong(Full, h));
            });
            Add("catches: no step at the door", () => Caught("jump", Wrong(Full, HouseOne.Build(Full).Where(p => !p.Prefab.EndsWith("_stair")).ToList())));
            Add("catches: a side room shut off", () =>
            {
                List<HousePart> h = HouseOne.Build(Full);
                foreach (double z in new[] { -3.0, -5 }) h.Add(new HousePart { Prefab = "woodwall", X = -3.2, Y = 1.5, Z = z, Yaw = 90 });
                Caught("can't get to the room", Wrong(Full, h));
            });
            Add("catches: ground that falls away", () => Caught("would fall", Wrong(Full, HouseOne.Build(Full), (x, z) => -3)));
            Add("catches: a window frame through the roof", () =>
            {
                List<HousePart> h = HouseOne.Build(Full);
                foreach (HousePart p in h.Where(p => p.Stage == "windows" && p.Prefab == "darkwood_beam" && Math.Abs(p.Y - 2.19) < .01)) p.Y += .14;
                Caught("through the roof", Wrong(Full, h));
            });
            Add("catches: a gable through the roof", () =>
            {
                List<HousePart> h = HouseOne.Build(Full);
                foreach (HousePart p in h.Where(p => p.Prefab == "wood_wall_roof_45")) p.Y += .13;
                Caught("through the roof", Wrong(Full, h));
            });
            Add("catches: a cold bed", () =>
            {
                List<HousePart> h = HouseOne.Build(Full);
                h.First(p => p.Prefab == "fire_pit").Z -= 3;
                Caught("no fire warms", Wrong(Full, h));
            });
            Add("catches: a bed too few", () => { List<HousePart> h = HouseOne.Build(Full); h.Remove(h.First(p => p.Prefab == "bed")); Caught("beds", Wrong(Full, h)); });
            Add("catches: a piece this game doesn't have", () => { List<HousePart> h = HouseOne.Build(Full); h[0].Prefab = "no_such_piece"; Caught("no piece", Wrong(Full, h)); });
        }
    }
}
