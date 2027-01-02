using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace Villagers.Tests
{
    /// <summary>Buildings made for a player: the designs to choose from, packing, the order they go up in, what a builder carries, the ground under them.</summary>
    internal static class BuildRulesTests
    {
        /// <summary>A building of about this many pieces: rings of wall on floors, storey on storey, then furniture.</summary>
        internal static List<PlanPart> Big(int pieces)
        {
            var l = new List<PlanPart>();
            void P(string name, double x, double y, double z, double yaw)
            {
                double h = yaw * Math.PI / 360.0;
                if (l.Count < pieces) l.Add(new PlanPart { Prefab = name, X = (float)x, Y = (float)y, Z = (float)z, Qy = (float)Math.Sin(h), Qw = (float)Math.Cos(h), Sx = 1f, Sy = 1f, Sz = 1f });
            }
            for (int floor = 0; floor < 8 && l.Count < pieces; floor++)
            {
                double y = floor * 2.0;
                for (int i = 0; i < 18; i++) for (int k = 0; k < 13; k++) P("wood_floor", i * 2 - 17, y, k * 2 - 12, 0);
                for (int i = 0; i < 18; i++) { P("woodwall", i * 2 - 17, y, -13, 0); P("woodwall", i * 2 - 17, y, 13, 180); }
                for (int k = 0; k < 13; k++) { P("woodwall", -18, y, k * 2 - 12, 90); P("woodwall", 18, y, k * 2 - 12, 270); }
                for (int i = 0; i < 12; i++) P("piece_table", i * 2 - 11, y + 0.1, 0, 45);
            }
            for (int n = l.Count; n < pieces; n++) P("wood_pole2", (n % 37) - 18, 16 + n % 5, (n % 23) - 11, n % 360);
            return l;
        }

        private static List<PlanSpot> Spots(List<PlanPart> b) => b.Select(p => new PlanSpot { X = p.X, Z = p.Z, Bottom = p.Y, Phase = p.Prefab == "piece_table" ? 2 : 0 }).ToList();

        /// <summary>One number for every piece of every house.</summary>
        internal static ulong Drawn()
        {
            ulong h = 14695981039346656037UL;
            foreach (HouseRecipe r in HouseRecipe.All())
                foreach (char c in r.Name + string.Concat(HouseOne.Build(r).Select(p => p.Key))) h = unchecked((h ^ c) * 1099511628211UL);
            return h;
        }

        private static PlanCost Cost(string item, int n) { var c = new PlanCost(); c.Needs.Add(new KeyValuePair<string, int>(item, n)); return c; }

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string name, Action run) => tests.Add(new KeyValuePair<string, Action>("building: " + name, run));

            Add("broken packs", () => { T.True(PlanPack.Unpack(new byte[] { 1, 2, 3 }) == null, "broken"); T.True(PlanPack.Unpack(null) == null, "none"); });
            Add("packed and read again, 3,000 pieces", () =>
            {
                var r = new Random(4);
                var parts = Big(3000);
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
            Add("a plain 3,000 piece building packs small", () => T.True(PlanPack.Pack(Big(3000)).Length < 15000, "bytes"));

            Add("from the ground up, furniture last, every piece once", () =>
            {
                List<PlanSpot> s = Spots(Big(3000));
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
                List<PlanSpot> s = Spots(Big(3000));
                List<int> o = PlanOrder.Make(s);
                double walked = 0;
                for (int i = 1; i < o.Count; i++) walked += Math.Sqrt(Math.Pow(s[o[i]].X - s[o[i - 1]].X, 2) + Math.Pow(s[o[i]].Z - s[o[i - 1]].Z, 2));
                T.True(walked / o.Count < 2.6, $"steps are short ({walked / o.Count:0.00} m)");
                T.Eq(0, PlanOrder.Make(new List<PlanSpot>()).Count, "an empty one");
            });

            // as the game measures them, near enough: a log wall is half a metre high, its middle in the middle
            List<PlanSpot> Real(Design d)
            {
                var l = d.Parts.Select(p =>
                {
                    bool floor = p.Prefab.Contains("floor");
                    float half = p.Prefab.StartsWith("stone") ? .5f : floor ? .05f : p.Prefab.Contains("log") ? .25f : .1f;
                    return new PlanSpot { X = p.X, Z = p.Z, Bottom = p.Y - half, Top = p.Y + half, Floor = floor, Phase = p.Prefab.Contains("bed") || p.Prefab.Contains("chest") ? 2 : 0 };
                }).ToList();
                PlanOrder.Ground(l);
                return l;
            }
            Add("the whole ground floor before anything else, in every house", () =>
            {
                foreach (Design d in Designs.Of(0))
                {
                    List<PlanSpot> s = Real(d);
                    int ground = s.Count(x => x.Ground);
                    T.True(ground > 10 && ground < s.Count / 3, $"{d.Id}: {ground} of {s.Count} are the ground floor");
                    T.True(s.Where(x => x.Floor && x.Top < 1f).All(x => x.Ground), d.Id + ": every floor down there");
                    T.True(s.Where(x => x.Ground).All(x => x.Top < .7f), d.Id + ": nothing that stands in the way");
                    List<int> o = PlanOrder.Make(s);
                    T.Eq(s.Count, o.Distinct().Count(), "every piece once");
                    T.True(o.Take(ground).All(i => s[i].Ground), d.Id + ": first of all");

                    // three builders, also with an older building's order, where floors and walls are mixed
                    foreach (List<int> order in new[] { o, Enumerable.Range(0, s.Count).OrderBy(i => s[i].Phase).ThenBy(i => s[i].Bottom).ToList() })
                    {
                        var stands = new bool[s.Count];
                        var on = new List<int>[3] { new List<int>(), new List<int>(), new List<int>() };
                        var v = new PlanView { Spots = order.Select(i => s[i]).ToList(), Costs = order.Select(i => Cost("Wood", 2)).ToList(), Stands = i => stands[i], Taken = i => on.Any(x => x.Contains(i)) };
                        var stock = new Dictionary<string, int> { { "Wood", 20000 } };
                        int built = 0, rounds = 0;
                        while (built < s.Count && rounds++ < 2000)
                        {
                            List<int> mine = on[rounds % 3];
                            foreach (int i in mine)
                            {
                                if (!v.Spots[i].Ground) T.True(Enumerable.Range(0, s.Count).All(k => !v.Spots[k].Ground || stands[k]), d.Id + ": a wall went up before the floor was there");
                                stands[i] = true; built++;
                            }
                            mine.Clear();
                            mine.AddRange(PlanLoads.Next(v, stock, x => 0f, 100f, 8, 30, out _));
                            if (mine.Any(i => v.Spots[i].Ground)) T.True(mine.Count <= PlanLoads.GroundLoad, "the floor is shared out");
                        }
                        T.Eq(s.Count, built, d.Id + " gets finished");
                    }
                }
            });
            Add("the ground floor of other buildings", () =>
            {
                PlanSpot F(float top) => new PlanSpot { Bottom = top - .1f, Top = top, Floor = true };
                PlanSpot P(float low, float top) => new PlanSpot { Bottom = low, Top = top };
                string Of(params PlanSpot[] l) { PlanOrder.Ground(l); return string.Concat(l.Select(x => x.Ground ? "1" : "0")); }
                T.Eq("1110", Of(P(0, 2), F(2), F(2.5f), P(2, 4)), "on posts: the posts too, a step up inside");
                T.Eq("100", Of(F(.1f), P(0, 2), F(2.1f)), "not the floor upstairs");
                T.Eq("00", Of(P(0, 1), P(1, 2)), "no floor: as it was");
                T.Eq("10", Of(F(.1f), new PlanSpot { Bottom = 0, Top = .1f, Phase = 2 }), "a rug isn't a floor");
            });
            Add("the stone for the floor is out: nothing goes on above it", () =>
            {
                PlanView v = Small(6, new HashSet<int>(), new HashSet<int>(), i => i < 2 ? Cost("Stone", 2) : Cost("Wood", 2), i => new PlanSpot { X = i, Ground = i < 2 });
                T.Eq(0, PlanLoads.Next(v, new Dictionary<string, int> { { "Wood", 99 } }, x => 0f, 20f, 4, 9, out var lacks).Count, "nothing"); T.Eq("Stone", lacks.Value.Key, "says why");
                v.Costs[0] = v.Costs[1] = null; // not known yet: that can take for ever
                T.Eq(4, PlanLoads.Next(v, new Dictionary<string, int> { { "Wood", 99 } }, x => 0f, 20f, 4, 9, out lacks).Count, "what can't be built doesn't hold it up");
            });
            Add("in line with what stands near", () =>
            {
                KeyValuePair<float, float> A(float yaw, float far = 5f) => new KeyValuePair<float, float>(yaw, far);
                List<KeyValuePair<float, float>> L(params float[] yaws) => yaws.Select(y => A(y)).ToList();
                float s = PlanTurn.GameStep;
                T.Eq(0f, PlanTurn.Offset(L(), s), "nothing there"); T.Eq(0f, PlanTurn.Offset(L(10, 10, 10), s), "too few to go by");
                T.Eq(0f, PlanTurn.Offset(L(157.5f, 247.5f, 337.5f, 67.5f, 359.99f), s), "the hammer's steps");
                T.Eq(-.5f, PlanTurn.Offset(L(157, 247, 337, 67, 157.02f), s), "half a degree short, from before 1.0.30");
                T.Eq(7.5f, PlanTurn.Offset(L(165, 255, 345, 75), s), "turned some other way"); T.Eq(-5f, PlanTurn.Offset(L(40, 130, 220, 310, 0), s), "most of them decide");
                T.Eq(3f, PlanTurn.Offset(Enumerable.Repeat(A(3, 2), 4).Concat(Enumerable.Repeat(A(9, 29), 9)), s), "the near ones more");
                T.Eq(0f, PlanTurn.Offset(L(11, 22, 47, 50, 90), 1f), "single degree steps fit everything");
                for (float look = 0; look < 360; look += 1.7f)
                {
                    float y = PlanTurn.Yaw(PlanTurn.Nearest(look, s), s, 0, 0);
                    T.True(y >= 0 && y < 360 && Math.Abs(y / 22.5f - Math.Round(y / 22.5f)) < .001, "a step of the hammer's"); T.Eq(y, (float)Math.Round(y * 2) / 2, "survives a save");
                }
                T.Eq(157f, PlanTurn.Yaw(7, s, -.5f, 0), "beside an older house"); T.Eq(337.5f, PlanTurn.Yaw(-1, s, 0, 0), "back past zero"); T.Eq(158.5f, PlanTurn.Yaw(7, s, 0, 1), "a degree by hand");
            });
            Add("which piece a player looks at", () =>
            {
                float[] A(float x, float y, float z) => new[] { x, y, z };
                T.True(Math.Abs(PlanAim.Hit(A(0, 0, 0), A(0, 0, 1), A(0, 0, 5), A(1, 1, .1f)) - 4.9f) < .001f, "straight at a wall");
                T.Eq(-1f, PlanAim.Hit(A(0, 0, 0), A(0, 0, 1), A(3, 0, 5), A(1, 1, .1f)), "past it");
                T.Eq(-1f, PlanAim.Hit(A(0, 0, 0), A(0, 0, -1), A(0, 0, 5), A(1, 1, .1f)), "behind you");
                T.Eq(-1f, PlanAim.Hit(A(0, 0, 5), A(0, 0, 1), A(0, 0, 5), A(1, 1, 1)), "from inside");
                float r = (float)Math.Sqrt(.5);
                T.True(Math.Abs(PlanAim.Hit(A(0, 2, 0), A(0, -r, r), A(0, 0, 2), A(1, 0, 1)) - 1.95f / r) < .01f, "down at a thin floor");
            });
            Add("turned another way and still the same piece", () =>
            {
                T.Eq(4, PlanAim.Turns("wood_floor").Length, "a floor"); T.Eq(4, PlanAim.Turns("wood_pole2").Length, "a pole"); T.Eq(2, PlanAim.Turns("woodwall").Length, "a wall"); T.Eq(2, PlanAim.Turns("wood_wall_log_4x0.5").Length, "logs");
                foreach (string one in new[] { "wood_roof_45", "wood_wall_roof_45", "wood_beam_26", "wood_stair", "bed", "wood_roof_icorner_45" }) T.Eq(1, PlanAim.Turns(one).Length, one);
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
                List<PlanPart> b = Big(3000);
                List<PlanSpot> all = Spots(b);
                List<int> o = PlanOrder.Make(all);
                var stands = new bool[3000];
                var on = new HashSet<int>[3] { new HashSet<int>(), new HashSet<int>(), new HashSet<int>() };
                int me = 0;
                var v = new PlanView
                {
                    Spots = o.Select(i => all[i]).ToList(), Costs = o.Select(i => b[i].Prefab == "piece_table" ? Cost("FineWood", 10) : Cost("Wood", 2)).ToList(),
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

            Add("the houses are the ones that were checked", () =>
            {
                List<Design> all = Designs.Of(0);
                T.Eq(54, all.Count, "houses"); T.Eq(54, all.Select(d => d.Id).Distinct().Count(), "names");
                // NPC Villages checks every house: holding up, smoke, walking, warm beds, nothing through the roof. Another number here
                // means the drawing changed: run its HouseTests first, then put the new number in both
                T.Eq(666106503700376040UL, Drawn(), "the drawings");
                foreach (Design d in all)
                {
                    T.True(d.Parts.Count > 200 && d.Parts.Count < 800, d.Id + " pieces"); T.Eq(d.Parts.Count, d.Pieces.Values.Sum(), "counted");
                    T.True(Math.Abs(d.Parts.Min(p => p.X) + d.Parts.Max(p => p.X)) < .01f && Math.Abs(d.Parts.Min(p => p.Z) + d.Parts.Max(p => p.Z)) < .01f, d.Id + " turns round its middle");
                    PlanPart door = d.Parts.First(p => p.Prefab == "wood_gate");
                    T.True(door.Z < -1f, d.Id + " has its front to the one who places it");
                    List<int> o = PlanOrder.Make(Spots(d.Parts));
                    T.Eq(d.Parts.Count, PlanPack.Unpack(PlanPack.Pack(o.Select(i => d.Parts[i]).ToList())).Count, "packs");
                }
                T.False(Designs.Any(2), "no smithy yet"); T.Eq(0, Designs.Of(2).Count, "none of those");
            });
            Add("some to choose from, every one once before any comes back", () =>
            {
                List<Design> all = Designs.Of(0);
                var firsts = new HashSet<string>();
                for (int seed = -5; seed < 15; seed++)
                {
                    var seen = new List<string>();
                    for (int h = 0; h < 9; h++) seen.AddRange(Designs.Hand(all, seed, h).Select(d => d.Id));
                    T.Eq(54, seen.Count, "nine hands of six"); T.Eq(54, seen.Distinct().Count(), "each once");
                    List<Design> first = Designs.Hand(all, seed, 0);
                    T.Eq(6, first.Select(d => d.Shape).Distinct().Count(), "six shapes"); T.Eq(3, first.Select(d => d.Size).Distinct().Count(), "three sizes");
                    T.Eq(string.Join(",", first.Select(d => d.Id)), string.Join(",", Designs.Hand(all, seed, 9).Select(d => d.Id)), "round again");
                    firsts.Add(first[0].Id);
                }
                T.True(firsts.Count > 8, "another player sees others");
                T.Eq(2, Designs.Hand(all.Take(2), 3, 7).Count, "only two"); T.Eq(0, Designs.Hand(new List<Design>(), 3, 1).Count, "none");
            });
        }
    }
}
