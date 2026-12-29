using System;
using System.Collections.Generic;
using System.IO;

namespace Villagers.Tests
{
    /// <summary>Planning a way by sea on made-up maps, and a make-believe ship sailed along it.</summary>
    internal static class SeaRouteRulesTests
    {
        /// <summary>A map drawn in text: '~' deep, '.' shallow, '#' land, '?' deep but unexplored, '!' Ashlands water. Each letter is 5 by 5 squares.</summary>
        private static SeaMap Map(params string[] rows)
        {
            const int k = 5;
            int n = rows.Length * k;
            var m = new SeaMap { Size = n, Cell = 12f, Depth = new byte[n * n], Seen = new bool[n * n] };
            var hot = new bool[n * n];
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    char c = rows[rows.Length - 1 - z / k][x / k]; // north on top
                    int i = z * n + x;
                    m.Depth[i] = (byte)(c == '#' ? 0 : c == '.' ? 4 : 40);
                    m.Seen[i] = c != '?';
                    hot[i] = c == '!';
                }
            m.Hot = (x, z) => hot[m.At(x, z)];
            return m;
        }

        /// <summary>The middle of a letter, row 0 on top.</summary>
        private static SeaPoint Spot(SeaMap m, int col, int row) =>
            new SeaPoint((col * 5 + 2.5f - m.Size / 2) * 12f, ((m.Size / 5 - 1 - row) * 5 + 2.5f - m.Size / 2) * 12f);

        private static readonly string[] Island =
        {
            "~~~~~~~~~~~~",
            "~~~~~~~~~~~~",
            "~~~~~###~~~~",
            "~~~~~###~~~~",
            "~~~~~###~~~~",
            "~~~~~###~~~~",
            "~~~~~###~~~~",
            "~~~~~###~~~~",
            "~~~~~###~~~~",
            "~~~~~###~~~~",
            "~~~~~~~~~~~~",
            "~~~~~~~~~~~~"
        };

        /// <summary>True when every metre of the route is in deep, explored water.</summary>
        private static bool Dry(SeaMap m, List<SeaPoint> r, out string where)
        {
            where = "";
            int run = 0; // brushing the very corner of a square is nothing
            for (int i = 1; i < r.Count; i++)
            {
                int steps = Math.Max(1, (int)(r[i - 1].To(r[i]) / 2f));
                for (int k = 0; k <= steps; k++)
                {
                    float t = (float)k / steps, x = r[i - 1].X + (r[i].X - r[i - 1].X) * t, z = r[i - 1].Z + (r[i].Z - r[i - 1].Z) * t;
                    int c = m.At(x, z);
                    if (r[0].To(new SeaPoint(x, z)) < 110f) continue; // next to the ship any water will do
                    if (m.Depth[c] < 12 || !m.Seen[c]) { if (++run >= 3) { where = $"leg {i} at {x:0},{z:0}"; return true; } }
                    else run = 0;
                }
            }
            return false;
        }

        /// <summary>A ship under way: turns late, slides a little, pushed about by waves.</summary>
        private static bool SailIt(SeaMap m, List<SeaPoint> route, float heading, out string what)
        {
            var f = new RouteFollower(route);
            float x = route[0].X, z = route[0].Z, turning = 0f, rudder = 0f, speed = 0f;
            const float dt = 0.05f;
            float limit = f.Left / 1.5f + 200f;
            for (float t = 0f; t < limit; t += dt)
            {
                float want = f.Heading(x, z, speed), off = HelmRules.Off(heading, want);
                if (f.Left < RouteFollower.ThereWithin) { what = $"there in {t:0} s"; return true; }
                int sail = CourseRules.Sail(f.Most(HelmRules.Full), 0.9f, HelmRules.Half, off, speed);
                float top = sail == HelmRules.Full ? 8f : sail == HelmRules.Half ? 5f : 2.5f;
                speed += (top - speed) * 0.25f * dt;
                rudder = HelmRules.Rudder(off, turning, rudder, dt);
                turning += ((3f + 2.2f * speed) * rudder - 0.8f * turning + (float)Math.Sin(t * 0.9f) * 0.6f) * dt;
                heading = HelmRules.Wrap(heading + turning * dt);
                double a = heading * Math.PI / 180.0;
                x += (float)Math.Sin(a) * speed * dt;
                z += (float)Math.Cos(a) * speed * dt;
                if (m.Depth[m.At(x, z)] < 6) { what = $"aground at {x:0},{z:0} after {t:0} s, {f.Left:0} m left, room {f.Room}, turn {f.Turn:0}, speed {speed:0.0}, {off:0} off, sail {sail}"; return false; }
            }
            what = $"never got there, {f.Left:0} m left";
            return false;
        }

        /// <summary>A trip over 1.4 km of open sea strewn with rocks, steered as ShipSteering does it: the way, the lookout, astern, another way.</summary>
        private static bool Rocky(int seed, int perKm, out string how, ref int plans)
        {
            var rows = new string[30];
            for (int i = 0; i < rows.Length; i++) rows[i] = new string('~', 30);
            SeaMap m = Map(rows);
            m.Hot = null;
            var rnd = new Random(seed);
            var from = new SeaPoint(-700f, 0f);
            var to = new SeaPoint(700f, 0f);
            var rocks = new List<float[]>();
            for (int i = 0; i < perKm * 1.6f * 0.8f; i++)
            {
                var r = new[] { (float)rnd.NextDouble() * 1600f - 800f, (float)rnd.NextDouble() * 800f - 400f, 3f + (float)rnd.NextDouble() * 9f };
                var at = new SeaPoint(r[0], r[1]);
                if (at.To(from) > 45f + r[2] && at.To(to) > 45f + r[2]) rocks.Add(r);
            }
            return Through(m, from, to, rocks, rnd.Next(360), out how, ref plans);
        }

        /// <summary>A hull 20 m long, 5 wide.</summary>
        private static bool Touches(List<float[]> rocks, float x, float z, float heading)
        {
            double q = heading * Math.PI / 180.0;
            foreach (float[] r in rocks)
                for (float k = -9f; k <= 9f; k += 4.5f)
                {
                    float ex = x + (float)Math.Sin(q) * k - r[0], ez = z + (float)Math.Cos(q) * k - r[1];
                    if (ex * ex + ez * ez < (r[2] + 2f) * (r[2] + 2f)) return true;
                }
            return false;
        }

        /// <summary>One trip among rocks {x, z, radius} that aren't on the map.</summary>
        private static bool Through(SeaMap m, SeaPoint from, SeaPoint to, List<float[]> rocks, float heading, out string how, ref int plans)
        {
            float x = from.X, z = from.Z, turning = 0f, rudder = 0f, speed = 0f, best = 1e9f, bestAt = 0f, lookAt = 0f;
            int tries = 0, sail = 0;
            var eyes = new Lookout();
            var blocks = new List<float[]>();
            var f = new RouteFollower(SeaRouteRules.Plan(m, from, to, blocks).Route);

            float Room(float h, float far)
            {
                double a = h * Math.PI / 180.0;
                float fx = (float)Math.Sin(a), fz = (float)Math.Cos(a), clear = far;
                foreach (float[] r in rocks)
                {
                    float dx = r[0] - x, dz = r[1] - z, along = dx * fx + dz * fz, off = Math.Abs(dx * fz - dz * fx), wide = r[2] + 2.5f;
                    if (along <= 0f || off >= wide) continue;
                    clear = Math.Min(clear, Math.Max(0f, along - (float)Math.Sqrt(wide * wide - off * off)));
                }
                return clear;
            }

            const float dt = 0.05f;
            for (float t = 0f; t < 1500f; t += dt)
            {
                float want = f.Heading(x, z, Math.Max(0f, speed));
                if (f.Left <= RouteFollower.ThereWithin) { how = "there"; return true; }
                if (f.Left < best - 10f) { best = f.Left; bestAt = t; }
                if (t - bestAt > 60f) { how = $"no further, {f.Left:0} m left"; return false; }
                if (t >= lookAt)
                {
                    lookAt = t + 0.25f;
                    if (!eyes.Look(t, want, heading, speed, f.Left, t - bestAt, Room))
                    {
                        if (tries >= 5) { how = "too much in the way"; return false; }
                        double a = want * Math.PI / 180.0;
                        blocks.Add(SeaRouteRules.Block(new SeaPoint(x, z), new SeaPoint(x + (float)Math.Sin(a) * eyes.BlockAhead, z + (float)Math.Cos(a) * eyes.BlockAhead), tries++));
                        SeaPlan p = SeaRouteRules.Plan(m, new SeaPoint(x, z), to, blocks);
                        plans++;
                        if (p.Answer != SeaAnswer.Route) { how = "no other way: " + p.Answer; return false; }
                        f = new RouteFollower(p.Route);
                        best = 1e9f; bestAt = t;
                        eyes = new Lookout { BackUntil = eyes.BackUntil };
                        continue;
                    }
                }
                float off = HelmRules.Off(heading, float.IsNaN(eyes.Way) ? want : eyes.Way);
                int most = f.Most(HelmRules.Full);
                most = eyes.Most(most, speed);
                bool astern = t < eyes.BackUntil;
                sail = astern ? CourseRules.Back : CourseRules.Sail(most, 0.9f, sail, off, speed);
                float top = sail == HelmRules.Full ? 8f : sail == HelmRules.Half ? 5f : sail == HelmRules.Row ? 2.5f : -2.5f;
                speed += (top - speed) * 0.25f * dt;
                rudder = HelmRules.Rudder(astern && speed < 1f ? 0f : off, astern && speed < 1f ? 0f : turning, rudder, dt);
                turning += ((3f + 2.2f * Math.Max(0f, speed)) * rudder - 0.8f * turning + (float)Math.Sin(t * 0.9f) * 0.6f) * dt;
                heading = HelmRules.Wrap(heading + turning * dt);
                double q = heading * Math.PI / 180.0;
                float dx = (float)Math.Sin(q), dz = (float)Math.Cos(q);
                float wasX = x, wasZ = z;
                x += dx * speed * dt;
                z += dz * speed * dt;
                if (!Touches(rocks, x, z, heading)) continue;
                if (Math.Abs(speed) >= 1f) { how = $"hit a rock after {t:0} s at {speed:0.0} m/s, sail {sail}"; return false; }
                // a nudge: she slides along it without turning, or lies still
                heading = HelmRules.Wrap(heading - turning * dt);
                turning = 0f;
                if (Touches(rocks, x, z, heading)) { x = wasX; z = wasZ; speed = 0f; }
            }
            how = "too slow";
            return false;
        }

        public static void Register(List<KeyValuePair<string, Action>> tests)
        {
            void Add(string name, Action a) => tests.Add(new KeyValuePair<string, Action>("sea route: " + name, a));

            Add("open sea is one straight leg", () =>
            {
                SeaMap m = Map(Island);
                SeaPlan p = SeaRouteRules.Plan(m, Spot(m, 1, 0), Spot(m, 10, 0));
                T.True(p.Answer == SeaAnswer.Route && p.Route.Count == 2 && p.Short < 1f, $"{p.Answer}, {p.Route?.Count} points, {p.Short} short");
            });

            Add("round an island, never over it, in a few legs", () =>
            {
                SeaMap m = Map(Island);
                SeaPlan p = SeaRouteRules.Plan(m, Spot(m, 1, 5), Spot(m, 10, 5));
                T.True(p.Answer == SeaAnswer.Route && p.Route.Count <= 12, $"{p.Answer}, {p.Route?.Count} points");
                T.True(!Dry(m, p.Route, out string w), w);
                T.True(SailIt(m, p.Route, 180f, out string s), s);
            });

            Add("a spot on land: the deep water nearest to it", () =>
            {
                SeaMap m = Map(Island);
                SeaPlan p = SeaRouteRules.Plan(m, Spot(m, 1, 5), Spot(m, 6, 5));
                T.True(p.Answer == SeaAnswer.Route && p.Short > 80f && p.Short < 170f, $"{p.Answer}, {p.Short} short");
            });

            string[] fog =
            {
                "~~~~##~~~~", "~~~~##~~~~", "~~~~??~~~~", "~~~~??~~~~", "~~~~##~~~~",
                "~~~~##~~~~", "~~~~##~~~~", "~~~~##~~~~", "~~~~##~~~~", "~~~~##~~~~"
            };
            Add("unexplored water is never crossed, and she says so", () =>
            {
                SeaMap m = Map(fog);
                SeaPlan p = SeaRouteRules.Plan(m, Spot(m, 1, 7), Spot(m, 8, 7));
                T.True(p.Answer == SeaAnswer.Fog, p.Answer.ToString());
                if (p.Route != null) T.True(!Dry(m, p.Route, out string w), w);
            });

            Add("a spot in unexplored water is refused, with the nearest explored water offered", () =>
            {
                SeaMap m = Map(fog);
                SeaPlan p = SeaRouteRules.Plan(m, Spot(m, 1, 8), Spot(m, 5, 2));
                T.True(p.Answer == SeaAnswer.Unexplored && p.Route != null && p.Short > 50f, $"{p.Answer}, {p.Route?.Count}");
                T.True(!Dry(m, p.Route, out string w), w);
            });

            Add("a lake the sea doesn't reach: no way", () =>
            {
                string[] lake = (string[])fog.Clone();
                lake[2] = "~~~~##~~~~"; lake[3] = "~~~~..~~~~";
                SeaMap m = Map(lake);
                T.True(SeaRouteRules.Plan(m, Spot(m, 1, 7), Spot(m, 8, 7)).Answer == SeaAnswer.NoWay, "no way");
            });

            Add("Ashlands water only for a ship that can take it", () =>
            {
                string[] south = (string[])fog.Clone();
                south[2] = "~~~~!!~~~~"; south[3] = "~~~~!!~~~~";
                SeaMap m = Map(south);
                T.True(SeaRouteRules.Plan(m, Spot(m, 1, 7), Spot(m, 8, 7)).Answer == SeaAnswer.Hot, "refused");
                T.True(SeaRouteRules.Plan(m, Spot(m, 1, 7), Spot(m, 4, 2)).Answer == SeaAnswer.Hot, "a spot in it refused");
                m.Hot = null;
                T.True(SeaRouteRules.Plan(m, Spot(m, 1, 7), Spot(m, 8, 7)).Answer == SeaAnswer.Route, "sails");
            });

            Add("out of a shallow harbour", () =>
            {
                string[] bay = (string[])Island.Clone();
                bay[5] = "~~~~.###~~~~"; bay[6] = "~~~~.###~~~~";
                SeaMap m = Map(bay);
                SeaPlan p = SeaRouteRules.Plan(m, Spot(m, 4, 5), Spot(m, 1, 1));
                T.True(p.Answer == SeaAnswer.Route, p.Answer.ToString());
            });

            Add("round something in the way that isn't on the map", () =>
            {
                SeaMap m = Map(Island);
                SeaPoint a = Spot(m, 1, 0), b = Spot(m, 10, 0), mid = new SeaPoint((a.X + b.X) / 2f, a.Z);
                SeaPlan p = SeaRouteRules.Plan(m, a, b, new List<float[]> { new[] { mid.X, mid.Z, 40f } });
                T.True(p.Answer == SeaAnswer.Route && p.Route.Count > 2, $"{p.Route?.Count} points");
                for (int i = 1; i < p.Route.Count; i++)
                    for (float t = 0f; t <= 1f; t += 0.02f)
                        T.True(mid.To(new SeaPoint(p.Route[i - 1].X + (p.Route[i].X - p.Route[i - 1].X) * t, p.Route[i - 1].Z + (p.Route[i].Z - p.Route[i - 1].Z) * t)) > 30f, "clear of it");
            });

            Add("another PC picks the route up halfway", () =>
            {
                var r = new List<SeaPoint> { new SeaPoint(0, 0), new SeaPoint(0, 500), new SeaPoint(500, 500) };
                var f = new RouteFollower(r);
                float h = f.Heading(250f, 510f, 5f);
                T.True(Math.Abs(HelmRules.Off(h, 90f)) < 25f && Math.Abs(f.Left - 250f) < 2f, $"heading {h}, {f.Left} left");
            });

            Add("less sail near the end and before a sharp bend", () =>
            {
                var f = new RouteFollower(new List<SeaPoint> { new SeaPoint(0, 0), new SeaPoint(0, 1000), new SeaPoint(1000, 1000) });
                f.Heading(0f, 500f, 5f); T.True(f.Most(HelmRules.Full) == HelmRules.Full, "open");
                f.Heading(0f, 960f, 5f); T.True(f.Most(HelmRules.Full) == HelmRules.Half, "bend");
                f.Heading(880f, 1000f, 5f); T.True(f.Most(HelmRules.Full) == HelmRules.Half, "150 m left");
                f.Heading(950f, 1000f, 5f); T.True(f.Most(HelmRules.Full) == HelmRules.Row && f.Most(HelmRules.Stop) == HelmRules.Stop, "60 m left");
            });

            Add("the lookout goes round on the clear side, and keeps to it", () =>
            {
                float Rock(float h) => Math.Abs(HelmRules.Off(h, 5f)) < 20f ? 40f : 100f; // a rock a little to the right
                T.True(LookoutRules.WayPast(0f, 0f, 80f, 30f, 0, Rock, out float way, out int side) && side == -1 && Rock(way) >= 80f, $"way {way}");
                T.True(LookoutRules.WayPast(0f, 0f, 80f, 30f, 1, h => Math.Abs(HelmRules.Off(h, 0f)) < 20f ? 40f : 100f, out _, out int again) && again == 1, "same side");
                // a rock close on the right: she doesn't turn across it for a clear heading behind it
                float Beside(float h) => Math.Abs(HelmRules.Off(h, 60f)) < 25f ? 18f : 100f;
                T.True(LookoutRules.WayPast(110f, 10f, 60f, 30f, -1, Beside, out float past, out _) && Math.Abs(HelmRules.Off(10f, past)) < 30f, $"past the rock first, {past}");
                T.True(!LookoutRules.WayPast(0f, 0f, 80f, 30f, 0, h => 30f, out _, out _), "a wall");
                T.True(LookoutRules.WayPast(0f, 0f, 80f, 30f, 1, h => 100f, out float on, out int none) && on == 0f && none == 0, "clear");
            });

            Add("away from a dock, whichever way she lies", () =>
            {
                var rows = new string[30];
                for (int i = 0; i < 30; i++) rows[i] = i > 15 ? new string('#', 30) : new string('~', 30); // land in the south
                SeaMap m = Map(rows);
                m.Hot = null;
                var bad = new List<string>();
                for (int heading = 0; heading < 360; heading += 30)
                {
                    var rocks = new List<float[]>();
                    for (float x = -80f; x <= 80f; x += 4f) rocks.Add(new[] { x, -26f, 3f });  // the shore
                    double a = heading * Math.PI / 180.0;
                    for (float k = -12f; k <= 12f; k += 3f)                                    // a dock along her left side
                        rocks.Add(new[] { (float)(Math.Sin(a) * k - Math.Cos(a) * 6.5), (float)(Math.Cos(a) * k + Math.Sin(a) * 6.5), 1.5f });
                    int plans = 0;
                    if (!Through(m, new SeaPoint(0f, 0f), new SeaPoint(300f, 500f), rocks, heading, out string how, ref plans)) bad.Add($"{heading}: {how}");
                }
                Console.WriteLine($"   dock: {12 - bad.Count} of 12 away. {string.Join("; ", bad)}");
                T.True(bad.Count == 0, string.Join("; ", bad));
            });

            Add("a channel barred by something built: round by the other", () =>
            {
                SeaMap m = Map(Island);
                SeaPoint a = Spot(m, 1, 5), b = Spot(m, 10, 5);
                SeaPlan first = SeaRouteRules.Plan(m, a, b);
                bool north = first.Route[1].Z > a.Z;
                var rocks = new List<float[]>();
                float edge = Spot(m, 6, north ? 2 : 9).Z + (north ? 30f : -30f); // from the island to the map's edge
                for (float d = 0f; d < 170f; d += 4f) rocks.Add(new[] { Spot(m, 6, 5).X, edge + (north ? d : -d), 3f });
                int plans = 0;
                bool there = Through(m, a, b, rocks, 90f, out string how, ref plans);
                Console.WriteLine($"   channel: {how}, {plans} new ways");
                T.True(there && plans > 0, how);
            });

            foreach (int rocks in new[] { 15, 40, 80 })
                Add($"trips through {rocks} rocks to the square km that aren't on the map", () =>
                {
                    int hit = 0, there = 0, plans = 0, trips = int.Parse(Environment.GetEnvironmentVariable("SEA_TRIPS") ?? "30");
                    string first = "";
                    for (int n = 0; n < trips; n++)
                    {
                        if (Rocky(n * 100 + rocks, rocks, out string how, ref plans)) there++;
                        else { if (how.StartsWith("hit")) hit++; if (first.Length == 0) first = $"trip {n}: {how}"; }
                    }
                    Console.WriteLine($"   {rocks} rocks: {there} there, {hit} hit, {trips - there - hit} gave up, {plans} new ways planned. {first}");
                    T.True(hit == 0 && there >= trips * (rocks > 60 ? 80 : 95) / 100, first);
                });

            Add("sight: open sea goes as far as she looks", () =>
                T.True(SightRules.Spot(6f, d => 20f, d => true) >= SightRules.Far - SightRules.Step, "short"));
            Add("sight: a shore ends it at the last deep water before it", () =>
            {
                float at = SightRules.Spot(6f, d => (300f - d) * 0.1f, d => true); // 3.5 m deep at 265 m, dry from 300 m
                T.True(at >= 250f && at <= 270f, "at " + at);
            });
            Add("sight: over shallows, rocks or a low spit to the water behind", () =>
            {
                T.True(SightRules.Spot(6f, d => d < 80f ? 1f : 15f, d => true) > 1500f, "stopped by shallows");
                T.True(SightRules.Spot(6f, d => d > 100f && d < 140f ? -2f : 15f, d => true) > 1500f, "stopped by a spit");
                float hill = SightRules.Spot(6f, d => d > 100f && d < 140f ? -9f : 15f, d => true);
                T.True(hill <= 100f, "looked through a hill: " + hill);
                float low = SightRules.Spot(6f, d => d > 100f && d < 400f ? -2f : 15f, d => true);
                T.True(low <= 100f, "looked across wide land: " + low);
            });
            Add("sight: never past what's explored", () =>
            {
                float at = SightRules.Spot(6f, d => 20f, d => d < 500f);
                T.True(at > 400f && at < 470f, "at " + at);
            });
            Add("sight: only shore before her, so the shore itself", () =>
                T.True(SightRules.Spot(6f, d => 2f - d * 0.1f, d => true) <= 90f, "too far"));

            // Real worlds: SEA_MAPS names a folder of .depth files (a game's cached map heights, as quarter metres of water).
            string dir = Environment.GetEnvironmentVariable("SEA_MAPS");
            if (string.IsNullOrEmpty(dir)) return;
            foreach (string file in Directory.GetFiles(dir, "*.depth"))
                Add("sailing a real world: " + Path.GetFileName(file), () =>
                {
                    var m = new SeaMap { Size = 2048, Cell = 12f, Depth = File.ReadAllBytes(file), Seen = new bool[2048 * 2048] };
                    for (int i = 0; i < m.Seen.Length; i++) m.Seen[i] = true;
                    var rnd = new Random(int.Parse(Environment.GetEnvironmentVariable("SEA_SEED") ?? "7"));
                    var first = new List<SeaPoint>();
                    while (first.Count < 1)
                    {
                        var s = new SeaPoint(rnd.Next(-3000, 3000), rnd.Next(-3000, 3000));
                        if (m.Depth[m.At(s.X, s.Z)] > 40) first.Add(s);
                    }
                    int ok = 0, bad = 0, refused = 0, most = 0;
                    double slow = 0, all = 0;
                    for (int n = 0; n < 60; n++)
                    {
                        var to = new SeaPoint(rnd.Next(-6000, 6000), rnd.Next(-6000, 6000));
                        var clock = System.Diagnostics.Stopwatch.StartNew();
                        SeaPlan p = SeaRouteRules.Plan(m, first[0], to);
                        double ms = clock.Elapsed.TotalMilliseconds;
                        slow = Math.Max(slow, ms); all += ms;
                        if (p.Answer != SeaAnswer.Route) { refused++; continue; }
                        most = Math.Max(most, p.Route.Count);
                        if (Dry(m, p.Route, out string w)) { bad++; Console.WriteLine($"   crosses land: {w}"); continue; }
                        if (SailIt(m, p.Route, rnd.Next(360), out string s)) ok++; else { bad++; Console.WriteLine($"   to {to.X},{to.Z}: {s}"); }
                    }
                    Console.WriteLine($"   {Path.GetFileName(file)}: {ok} sailed, {bad} bad, {refused} no way; {all / 60:0} ms on average, {slow:0} at most; {most} points at most");
                    T.True(bad == 0, $"{bad} bad");
                });
        }
    }
}
