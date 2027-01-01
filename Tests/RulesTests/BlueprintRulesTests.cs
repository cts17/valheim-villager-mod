using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Villagers.Tests
{
    /// <summary>Building files: reading, packing, which kind they are, the order they go up in, what a builder carries, the ground under them.</summary>
    internal static class BlueprintRulesTests
    {
        private static string N(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);

        /// <summary>A building of about this many pieces: rings of wall on floors, storey on storey, then furniture. As big as the player's own files.</summary>
        internal static string Big(int pieces)
        {
            var sb = new StringBuilder("#Name:Big hall\n#Creator:Test\n#Description:\"A tavern by the sea. With a dock.\"\n#Category:Blueprints\n#SnapPoints\n1;2;3\n#Pieces\n");
            int n = 0;
            void P(string name, double x, double y, double z, double yaw)
            {
                if (n >= pieces) return;
                n++;
                double h = yaw * Math.PI / 360.0;
                sb.Append(name).Append(";Building;").Append(N(x)).Append(';').Append(N(y)).Append(';').Append(N(z)).Append(";0;").Append(N(Math.Sin(h))).Append(";0;").Append(N(Math.Cos(h))).Append(";null;1;1;1\n");
            }
            for (int floor = 0; floor < 8 && n < pieces; floor++)
            {
                double y = floor * 2.0;
                for (int i = 0; i < 18; i++) for (int k = 0; k < 13; k++) P("wood_floor", i * 2 - 17, y, k * 2 - 12, 0);
                for (int i = 0; i < 18; i++) { P("woodwall", i * 2 - 17, y, -13, 0); P("woodwall", i * 2 - 17, y, 13, 180); }
                for (int k = 0; k < 13; k++) { P("woodwall", -18, y, k * 2 - 12, 90); P("woodwall", 18, y, k * 2 - 12, 270); }
                for (int i = 0; i < 12; i++) P("piece_table", i * 2 - 11, y + 0.1, 0, 45);
            }
            while (n < pieces) P("wood_pole2", (n % 37) - 18, 16 + n % 5, (n % 23) - 11, n % 360);
            return sb.ToString();
        }

        private static List<PlanSpot> Spots(BuildPlan b) => b.Parts.Select(p => new PlanSpot { X = p.X, Z = p.Z, Bottom = p.Y, Phase = p.Prefab == "piece_table" ? 2 : 0 }).ToList();

        private static PlanCost Cost(string item, int n) { var c = new PlanCost(); c.Needs.Add(new KeyValuePair<string, int>(item, n)); return c; }

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string name, Action run) => tests.Add(new KeyValuePair<string, Action>("blueprints: " + name, run));

            Add("a file is read", () =>
            {
                BuildPlan b = PlanText.Read(Big(200));
                T.Eq("Big hall", b.Name, "name"); T.Eq("Test", b.Creator, "creator"); T.Eq(200, b.Parts.Count, "pieces"); T.Eq(0, b.Bad, "bad lines");
                T.True(b.Description.StartsWith("A tavern"), "description");
            });
            Add("the middle along the ground, height 0 stays the ground", () =>
            {
                BuildPlan b = PlanText.Read("#Pieces\nstone;B;10;-1.5;20;0;0;0;1;;1;1;1\nwood;B;14;4;30;0;0;0;1;;2;1;1");
                T.Eq(-2f, b.Parts[0].X, "x"); T.Eq(-5f, b.Parts[0].Z, "z"); T.Eq(-1.5f, b.Parts[0].Y, "dug in"); T.Eq(4f, b.Parts[1].Y, "top");
                T.True(b.Parts[1].Scaled, "scaled"); T.False(b.Parts[0].Scaled, "not scaled");
            });
            Add("a file far off the ground is set down on its lowest piece", () =>
            {
                T.Eq(0f, PlanText.Read("a;B;0;35;0;0;0;0;1;\nb;B;0;40;0;0;0;0;1;").Parts[0].Y, "above");
                T.Eq(0f, PlanText.Read("a;B;0;-20;0;0;0;0;1;\nb;B;0;-2;0;0;0;0;1;").Parts[0].Y, "below");
            });
            Add("bad lines, commas, windows line ends, other headings", () =>
            {
                BuildPlan b = PlanText.Read("\uFEFF#Name:X\r\n#Coordinates:1,2,3\r\n#Center:piece\r\n#Pieces\r\nwood;B;1,5;0;0;0;0;0;1;null;1;1;1\r\nnonsense\r\nwood;B;x;0;0;0;0;0;1;\r\nwood;B;0;0;0;0;0;0;0;\r\n#Terrain\r\n1;2;3;4;5;6;7;8;9\r\n");
                T.Eq(2, b.Parts.Count, "pieces"); T.Eq(2, b.Bad, "bad"); T.Eq(1.5f, b.Parts[0].X - b.Parts[1].X, "comma"); T.Eq(1f, b.Parts[1].Qw, "a turn of nothing");
            });
            Add("the older .vbuild", () =>
            {
                BuildPlan b = PlanText.Read("wood_wall 0 0.7071068 0 0.7071068 2 0 4\nwood_wall 0 0 0 1 0 2 0", true);
                T.Eq(2, b.Parts.Count, "pieces"); T.Eq(1f, b.Parts[0].X, "x"); T.Eq(2f, b.Parts[1].Y, "y");
            });
            Add("too big says so", () =>
            {
                BuildPlan b = PlanText.Read(Big(PlanText.Most + 7));
                T.True(b.TooBig, "too big"); T.Eq(PlanText.Most + 7, b.Total, "counted"); T.Eq(PlanText.Most, b.Parts.Count, "kept");
            });
            Add("empty and broken files", () =>
            {
                T.Eq(0, PlanText.Read("").Parts.Count, "empty"); T.Eq(0, PlanText.Read(null).Parts.Count, "null"); T.Eq(0, PlanText.Read("#Name:\n#Pieces\n").Parts.Count, "no pieces");
                T.True(PlanPack.Unpack(new byte[] { 1, 2, 3 }) == null, "broken pack"); T.True(PlanPack.Unpack(null) == null, "no pack");
            });
            Add("packed and read again, 3,000 pieces", () =>
            {
                var r = new Random(4);
                var parts = PlanText.Read(Big(3000)).Parts;
                for (int i = 0; i < parts.Count; i += 3) // any turn at all, and some stretched
                {
                    PlanPart p = parts[i];
                    double a = r.NextDouble() - .5, b = r.NextDouble() - .5, c = r.NextDouble() - .5, d = r.NextDouble() - .5, n = Math.Sqrt(a * a + b * b + c * c + d * d);
                    p.Qx = (float)(a / n); p.Qy = (float)(b / n); p.Qz = (float)(c / n); p.Qw = (float)(d / n);
                    if (i % 30 == 0) p.Sy = 1.5f;
                    parts[i] = p;
                }
                byte[] data = PlanPack.Pack(parts);
                List<PlanPart> back = PlanPack.Unpack(data);
                T.Eq(3000, back.Count, "count");
                T.True(data.Length < 45000, $"small enough to send ({data.Length} bytes)");
                for (int i = 0; i < 3000; i++)
                {
                    PlanPart p = parts[i], q = back[i];
                    T.Eq(p.Prefab, q.Prefab, "kind");
                    T.True(Math.Abs(p.X - q.X) < 0.0015f && Math.Abs(p.Y - q.Y) < 0.0015f && Math.Abs(p.Z - q.Z) < 0.0015f, "place");
                    float dot = Math.Abs(p.Qx * q.Qx + p.Qy * q.Qy + p.Qz * q.Qz + p.Qw * q.Qw);
                    T.True(dot > 0.99999f, "turn"); T.Eq(p.Sy, q.Sy, "size");
                }
            });
            Add("a plain 3,000 piece building packs small", () => T.True(PlanPack.Pack(PlanText.Read(Big(3000)).Parts).Length < 15000, "bytes"));

            Add("kinds have the building signs' names", () =>
            {
                T.Eq(13, PlanTypes.Names.Length, "count"); T.Eq(9, PlanTypes.Parse("docks"), "docks"); T.Eq(10, PlanTypes.Parse("Religious site"), "site");
                T.Eq(8, PlanTypes.Parse("Breweries"), "breweries"); T.Eq(-1, PlanTypes.Parse("Blueprints"), "PlanBuild's own"); T.Eq(12, PlanTypes.Parse("other"), "other");
            });
            Add("the kind, from its name", () =>
            {
                void K(string name, int want) => T.Eq(want, PlanTypes.Guess(-1, "/x/Blueprints/" + name + ".blueprint", name, "Blueprints", "", new Dictionary<string, int>()), name);
                K("The_Stepped_Farm_furnished", 4); K("St_Andrews_Church", 10); K("MeadHall", 1); K("Viking Longhouse 2", 0); K("SmallFishingDock", 9); K("Blacksmith's House", 0);
                K("The_Ember_Ring", 12); K("watchtower", 6); K("StorageShed", 5); K("portal_hub", 12);
            });
            Add("the kind, in order: chosen, folder, category, name, pieces, description", () =>
            {
                var forge = new Dictionary<string, int> { { "forge", 1 }, { "bed", 1 } };
                T.Eq(3, PlanTypes.Guess(3, "/b/Farm/House.blueprint", "House", "Tavern", "", forge), "chosen");
                T.Eq(4, PlanTypes.Guess(-1, "C:\\b\\Farms\\House.blueprint", "House", "Tavern", "", forge), "folder");
                T.Eq(1, PlanTypes.Guess(-1, "/b/House.blueprint", "House", "Tavern", "", forge), "category");
                T.Eq(0, PlanTypes.Guess(-1, "/b/x.blueprint", "House", "Blueprints", "", forge), "name");
                T.Eq(2, PlanTypes.Guess(-1, "/b/x.blueprint", "The Twin Fires", "Blueprints", "A house", forge), "pieces");
                T.Eq(6, PlanTypes.Guess(-1, "/b/x.blueprint", "Ravens Rest", "", "A barracks for ten. No church.", new Dictionary<string, int>()), "description");
                T.Eq(6, PlanTypes.Guess(-1, "/b/The_Guardhouse.blueprint", "", "", "", new Dictionary<string, int>()), "no name: the file's");
            });
            Add("the kind, from what stands in it", () =>
            {
                int P(params string[] s) => PlanTypes.FromPieces(s.GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count()));
                T.Eq(8, P("fermenter", "fermenter", "fermenter"), "brewery"); T.Eq(7, P("smelter", "charcoal_kiln"), "smelter"); T.Eq(1, P("piece_cauldron", "piece_table", "piece_table_oak"), "tavern");
                T.Eq(0, P("bed", "piece_chest_wood"), "house"); T.Eq(-1, P("woodwall", "wood_floor"), "an empty shell");
                T.Eq(6, P("bed", "bed", "bed", "bed", "itemstand", "itemstand", "ArmorStand", "ArmorStand"), "barracks");
            });
            Add("versions of one building go together", () => { T.Eq(PlanTypes.Base("The_Three_Keels"), PlanTypes.Base("The_Three_Keels_furnished"), "furnished"); T.Eq("hut", PlanTypes.Base("Hut v2"), "v2"); });
            Add("choices are written and read", () =>
            {
                var d = new Dictionary<string, int> { { "Ravens_Rest.blueprint", 6 }, { "a = b.blueprint", 9 }, { "x.vbuild", 12 } };
                Dictionary<string, int> back = PlanTypes.ReadChoices(PlanTypes.WriteChoices(d) + "broken\nz = Nothing\n");
                T.Eq(3, back.Count, "count"); T.Eq(6, back["ravens_rest.blueprint"], "barracks"); T.Eq(9, back["a = b.blueprint"], "an = in the name"); T.Eq(12, back["x.vbuild"], "other");
            });

            Add("from the ground up, furniture last, every piece once", () =>
            {
                List<PlanSpot> s = Spots(PlanText.Read(Big(3000)));
                var t = Stopwatch.StartNew();
                List<int> o = PlanOrder.Make(s);
                T.True(t.ElapsedMilliseconds < 1500, $"quick enough ({t.ElapsedMilliseconds} ms)");
                T.Eq(3000, o.Distinct().Count(), "all of them");
                for (int i = 1; i < o.Count; i++)
                {
                    T.True(s[o[i]].Phase >= s[o[i - 1]].Phase, "phases in order");
                    if (s[o[i]].Phase == s[o[i - 1]].Phase) T.True(s[o[i]].Bottom > s[o[i - 1]].Bottom - PlanOrder.Layer, "never more than a layer down");
                }
            });
            Add("from piece to the next beside it", () =>
            {
                List<PlanSpot> s = Spots(PlanText.Read(Big(3000)));
                List<int> o = PlanOrder.Make(s);
                double walked = 0;
                for (int i = 1; i < o.Count; i++) walked += Math.Sqrt(Math.Pow(s[o[i]].X - s[o[i - 1]].X, 2) + Math.Pow(s[o[i]].Z - s[o[i - 1]].Z, 2));
                T.True(walked / o.Count < 2.6, $"steps are short ({walked / o.Count:0.00} m)");
                T.Eq(0, PlanOrder.Make(new List<PlanSpot>()).Count, "an empty one");
            });

            PlanView Small(int n, HashSet<int> stands, HashSet<int> taken, Func<int, PlanCost> cost, Func<int, PlanSpot> at = null) => new PlanView
            {
                Spots = Enumerable.Range(0, n).Select(at ?? (i => new PlanSpot { X = i, Bottom = i / 4 })).ToList(),
                Costs = Enumerable.Range(0, n).Select(cost).ToList(), Stands = stands.Contains, Taken = taken.Contains
            };
            Add("a load: what they can carry, in order", () =>
            {
                PlanView v = Small(40, new HashSet<int> { 0, 1 }, new HashSet<int> { 2 }, i => Cost("Wood", 2));
                List<int> l = PlanLoads.Next(v, new Dictionary<string, int> { { "Wood", 100 } }, x => 2f, 20f, 4, 30, out var lacks);
                T.Eq("3,4,5,6,7", string.Join(",", l), "five pieces of 4 weight"); T.False(lacks.HasValue, "nothing lacks");
                T.Eq(3, PlanLoads.Next(v, new Dictionary<string, int> { { "Wood", 7 } }, x => 2f, 200f, 4, 30, out lacks).Count, "as far as the wood goes");
                T.Eq(1, PlanLoads.Next(v, new Dictionary<string, int> { { "Wood", 100 } }, x => 999f, 10f, 4, 30, out lacks).Count, "one piece always");
                T.Eq(2, PlanLoads.Next(v, new Dictionary<string, int> { { "Wood", 100 } }, x => 2f, 200f, 4, 2, out lacks).Count, "as many as asked at most");
            });
            Add("a load: something's out", () =>
            {
                PlanView v = Small(40, new HashSet<int>(), new HashSet<int>(), i => i < 4 ? Cost("Stone", 5) : Cost("Wood", 2));
                List<int> l = PlanLoads.Next(v, new Dictionary<string, int> { { "Wood", 1000 } }, x => 0f, 20f, 4, 100, out var lacks);
                T.Eq("Stone", lacks.Value.Key, "what's out");
                T.True(l.Count > 0 && l.All(i => v.Spots[i].Bottom <= PlanLoads.Ahead), "they go on, but not far above the gap");
                l = PlanLoads.Next(v, new Dictionary<string, int>(), x => 0f, 20f, 4, 100, out lacks);
                T.Eq(0, l.Count, "nothing at all"); T.Eq(5, lacks.Value.Value, "how many");
            });
            Add("a load: what's left out doesn't hold up the rest", () =>
            {
                PlanView v = Small(40, new HashSet<int>(), new HashSet<int>(), i => i < 20 ? null : Cost("Wood", 2));
                List<int> l = PlanLoads.Next(v, new Dictionary<string, int> { { "Wood", 1000 } }, x => 0f, 20f, 4, 3, out var lacks);
                T.Eq("20,21,22", string.Join(",", l), "past them"); T.False(lacks.HasValue, "nothing lacks");
            });
            Add("a load: furniture waits for the walls, free pieces go along", () =>
            {
                PlanView v = Small(6, new HashSet<int>(), new HashSet<int> { 0 }, i => new PlanCost(), i => new PlanSpot { X = i, Phase = i < 2 ? 0 : 2 });
                T.Eq("1", string.Join(",", PlanLoads.Next(v, new Dictionary<string, int>(), x => 0f, 20f, 4, 9, out _)), "not while a wall is on its way");
            });
            Add("the whole of a big one, by three builders", () =>
            {
                BuildPlan b = PlanText.Read(Big(3000));
                List<PlanSpot> all = Spots(b);
                List<int> o = PlanOrder.Make(all);
                var stands = new bool[3000];
                var on = new HashSet<int>[3] { new HashSet<int>(), new HashSet<int>(), new HashSet<int>() };
                int me = 0;
                var v = new PlanView
                {
                    Spots = o.Select(i => all[i]).ToList(), Costs = o.Select(i => b.Parts[i].Prefab == "piece_table" ? Cost("FineWood", 10) : Cost("Wood", 2)).ToList(),
                    Stands = i => stands[i], Taken = i => Enumerable.Range(0, 3).Any(k => k != me && on[k].Contains(i))
                };
                var stock = new Dictionary<string, int> { { "Wood", 20000 }, { "FineWood", 2000 } };
                var t = Stopwatch.StartNew();
                int rounds = 0, built = 0;
                while (built < 3000 && rounds++ < 3000)
                {
                    me = rounds % 3;
                    foreach (int i in on[me]) { T.False(stands[i], "built twice"); stands[i] = true; built++; }
                    on[me] = new HashSet<int>(PlanLoads.Next(v, stock, x => 2f, 150f, 8, 20, out _));
                }
                T.Eq(3000, built, "finished"); T.True(rounds < 400, $"in full loads ({rounds})");
                T.True(t.ElapsedMilliseconds < 2000, $"quickly ({t.ElapsedMilliseconds} ms for {rounds} looks)");
            });
            Add("the bill", () =>
            {
                Dictionary<string, int> d = PlanLoads.Bill(new[] { 0, 1, 2 }, new List<PlanCost> { Cost("Wood", 2), null, Cost("Wood", 3) });
                T.Eq(5, d["Wood"], "added up");
            });
            Add("who's on what, saved and read", () =>
            {
                T.Eq("3-5,9", PlanLoads.Write(new[] { 5, 9, 3, 4 }), "written"); T.True(PlanLoads.Read("3-5,9").SetEquals(new[] { 3, 4, 5, 9 }), "read");
                T.Eq("", PlanLoads.Write(new int[0]), "none"); T.Eq(0, PlanLoads.Read("").Count, "none read"); T.Eq(0, PlanLoads.Read("x-y").Count, "nonsense");
            });
            Add("faster with their level", () =>
            {
                T.Eq(2f, PlanLoads.Seconds(2f, 1), "level 1"); T.Eq(1f, PlanLoads.Seconds(2f, 20), "level 20"); T.Eq(1f, PlanLoads.Seconds(2f, 99), "past 20"); T.Eq(0.1f, PlanLoads.Seconds(0f, 1), "never at once");
            });

            Add("the ground it covers", () =>
            {
                HashSet<long> c = PlanGround.Cells(new[] { new PlanBox { X = 2f, Z = 1f, HalfX = 2f, HalfZ = 1f } });
                T.Eq(8, c.Count, "4 by 2"); T.True(c.Contains(PlanGround.Key(3, 1)) && !c.Contains(PlanGround.Key(4, 1)), "its corners");
                c = PlanGround.Cells(new[] { new PlanBox { X = 0f, Z = 0f, HalfX = 2f, HalfZ = 1f, Yaw = 90f } });
                T.Eq(8, c.Count, "turned"); T.True(c.Contains(PlanGround.Key(0, 1)) && !c.Contains(PlanGround.Key(1, 0)), "lengthwise now");
                T.Eq(1, PlanGround.Cells(new[] { new PlanBox { X = -0.9f, Z = 0.1f, HalfX = 0.05f, HalfZ = 0.05f } }).Count, "a pole");
                float yaw = 45f; // the game's way round: x towards -z
                c = PlanGround.Cells(new[] { new PlanBox { HalfX = 5f, HalfZ = 0.6f, Yaw = yaw } });
                T.True(c.Contains(PlanGround.Key(3, -4)) && !c.Contains(PlanGround.Key(3, 3)), "turned the way the game turns");
            });
            Add("the rooms inside count", () =>
            {
                var ring = new List<PlanBox>();
                for (int i = 0; i < 10; i++) { ring.Add(B(i, 0)); ring.Add(B(i, 9)); ring.Add(B(0, i)); ring.Add(B(9, i)); }
                PlanBox B(int x, int z) => new PlanBox { X = x + 0.5f, Z = z + 0.5f, HalfX = 0.5f, HalfZ = 0.5f };
                HashSet<long> c = PlanGround.Cells(ring);
                T.Eq(36, c.Count, "the walls"); PlanGround.Fill(c); T.Eq(100, c.Count, "and inside");
                c.Remove(PlanGround.Key(0, 5)); T.Eq(99, c.Count, "a gap"); var open = PlanGround.Cells(ring.Where(b => !(b.X < 1f && b.Z > 4f && b.Z < 6f))); PlanGround.Fill(open); T.Eq(34, open.Count, "an open courtyard isn't inside");
                T.Eq(44, PlanGround.Around(new HashSet<long>(Enumerable.Range(0, 100).Select(i => PlanGround.Key(i % 10, i / 10))), 1).Count, "a step round it");
            });
            Add("a sign's outline", () =>
            {
                var c = new HashSet<long> { PlanGround.Key(-2, -1), PlanGround.Key(-1, -1), PlanGround.Key(1, -1), PlanGround.Key(0, 3) };
                T.Eq("d|1.5|8|0|-1:-2--1,1-1;3:0-0;", PlanGround.Outline(c, 1.5f, 8f), "as the sign reads it");
            });
            Add("levelling reaches every square", () =>
            {
                HashSet<long> c = PlanGround.Cells(new[] { new PlanBox { X = 3f, Z = -7f, HalfX = 18.5f, HalfZ = 13.5f, Yaw = 30f } });
                List<KeyValuePair<float, float>> at = PlanGround.Circles(c, 2.5f);
                foreach (long k in c)
                    T.True(at.Any(p => Math.Pow(p.Key - PlanGround.X(k) - 0.5, 2) + Math.Pow(p.Value - PlanGround.Z(k) - 0.5, 2) <= 2.5 * 2.5), "covered");
                T.True(at.Count < 260, $"not too many ({at.Count})");
            });

            Add("blueprints that come with the mod", () =>
            {
                const string dll = "C:\\G\\profiles\\Farm\\BepInEx\\plugins\\Cody-Villagers\\Villagers.dll";
                string mod = PlanFolders.Of(dll);
                T.Eq("C:/G/profiles/Farm/BepInEx/plugins/Cody-Villagers", mod, "the dll's folder");
                T.True(PlanFolders.LooseToo(mod, "C:\\G\\profiles\\Farm\\BepInEx\\plugins\\"), "a folder of its own: loose files are the mod's");
                T.True(!PlanFolders.LooseToo("C:/G/BepInEx/plugins", "c:\\G\\BepInEx\\plugins"), "among all other mods: they aren't");
                T.True(!PlanFolders.LooseToo("", "C:/x"), "no place known");

                string kept = PlanFolders.Within(mod + "/Blueprints", mod.Replace('/', '\\') + "\\Blueprints\\Tavern\\The_Sleeping_Lox.blueprint");
                T.Eq("Blueprints/Tavern/The_Sleeping_Lox.blueprint", kept, "from the folder on");
                var none = new Dictionary<string, int>();
                T.Eq(1, PlanTypes.Guess(-1, kept, "The Sleeping Lox", "", "", none), "its folder is its kind");
                T.Eq(PlanTypes.Other, PlanTypes.Guess(-1, PlanFolders.Within(mod, mod + "/The_Sleeping_Lox.blueprint"), "The Sleeping Lox", "", "", none), "the profile's name isn't");
                T.Eq(4, PlanTypes.Guess(-1, PlanFolders.Within("D:\\My\\Farms\\", "D:\\My\\Farms\\x.blueprint"), "", "", "", none), "the folder that's looked in counts");

                PlanFound F(string path, long n, bool shipped) => new PlanFound { Path = path, Name = path.Substring(path.LastIndexOf('/') + 1), Length = n, Shipped = shipped };
                List<PlanFound> s = PlanFolders.Shown(new List<PlanFound> { F("m/Lox.blueprint", 90, true), F("m/Keels.blueprint", 50, true), F("loose/keels.blueprint", 50, true),
                    F("a/lox.blueprint", 100, false), F("b/Lox.blueprint", 100, false), F("c/Lox.blueprint", 120, false) });
                T.Eq("a/lox.blueprint c/Lox.blueprint m/Keels.blueprint", string.Join(" ", s.Select(x => x.Path)), "the player's own goes first, each once");
            });

            // the player's own files: VLG_PLANS=folder dotnet run
            string folder = Environment.GetEnvironmentVariable("VLG_PLANS");
            if (!string.IsNullOrEmpty(folder))
                foreach (string file in Directory.GetFiles(folder, "*.blueprint", SearchOption.AllDirectories))
                    Add(Path.GetFileName(file), () =>
                    {
                        BuildPlan b = PlanText.Read(File.ReadAllText(file));
                        T.True(b.Parts.Count > 0, "pieces"); T.Eq(0, b.Bad, "bad lines");
                        List<int> o = PlanOrder.Make(Spots(b));
                        T.Eq(b.Parts.Count, PlanPack.Unpack(PlanPack.Pack(o.Select(i => b.Parts[i]).ToList())).Count, "packed");
                        Console.WriteLine($"        {b.Parts.Count} pieces, {b.Width:0.#} by {b.Depth:0.#} m, {PlanTypes.Names[PlanTypes.Guess(-1, file, b.Name, b.Category, b.Description, PlanText.Count(b.Parts))]}");
                    });
        }
    }
}
