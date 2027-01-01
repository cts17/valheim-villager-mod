using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NpcVillages
{
    /// <summary>Where a building outside the wall stands, in the village's own measure, and how high (in the world).</summary>
    public struct OutSpot { public float X, Z, Turn, Y; }

    /// <summary>
    /// A piece of land a village laid out: a field or a pasture, a rectangle in the village's own measure (x to the right, z to the
    /// front). Its near side (its own z = -L/2) is the one its gate is in.
    /// </summary>
    public sealed class Area
    {
        public int No;
        public bool Pasture;
        public float X, Z, Turn, W, L;
        public float Gate;       // where on the near side the way in is, from its middle
        public string Of = "";   // the building it goes with
        public string File = ""; // and that building's file when it was last made to fit
        public string Crop = ""; // what grows there. Empty: the farmer's own
        public bool Laid;        // its ground is made ready and its fence stands
        public bool Used;        // fields: it's sown along with the others

        public float Size => W * L;
        public float Reach => (float)Math.Sqrt(W * W + L * L) / 2f;

        /// <summary>A spot of its own in the village's measure, and back.</summary>
        public P3 Out(float x, float z) => LandRules.Turned(x, z, Turn) + new P3(X, 0f, Z);
        public P3 In(P3 at) => LandRules.Turned(at.X - X, at.Z - Z, -Turn);

        public bool Holds(P3 at, float margin) { P3 p = In(at); return Math.Abs(p.X) <= W / 2f + margin && Math.Abs(p.Z) <= L / 2f + margin; }

        /// <summary>How far a point is from it; 0 inside.</summary>
        public float Off(P3 at)
        {
            P3 p = In(at);
            return new P3(Math.Max(0f, Math.Abs(p.X) - W / 2f), 0f, Math.Max(0f, Math.Abs(p.Z) - L / 2f)).Flat;
        }

        public bool Touches(Area b, float margin) => !Apart(this, b, margin) && !Apart(b, this, margin);
        private static bool Apart(Area a, Area b, float margin)
        {
            var all = new List<P3>();
            foreach (float x in new[] { -b.W / 2f, b.W / 2f }) foreach (float z in new[] { -b.L / 2f, b.L / 2f }) all.Add(a.In(b.Out(x, z)));
            float w = a.W / 2f + margin, l = a.L / 2f + margin;
            return all.All(p => p.X > w) || all.All(p => p.X < -w) || all.All(p => p.Z > l) || all.All(p => p.Z < -l);
        }

        public Area Copy() => (Area)MemberwiseClone();

        private static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        public string Save() => string.Join(":", No.ToString(CultureInfo.InvariantCulture), Pasture ? "p" : "f", N(X), N(Z), N(Turn), N(W), N(L), N(Gate), Of, File, Crop, Laid ? "1" : "0", Used ? "1" : "0");
        public static Area Read(string[] p)
        {
            float F(int i) => float.Parse(p[i], CultureInfo.InvariantCulture);
            return new Area { No = int.Parse(p[0], CultureInfo.InvariantCulture), Pasture = p[1] == "p", X = F(2), Z = F(3), Turn = F(4), W = F(5), L = F(6), Gate = F(7), Of = p[8], File = p[9], Crop = p[10], Laid = p[11] == "1", Used = p[12] == "1" };
        }
    }

    /// <summary>The land round a village as it is now: how high it lies, and what's in the way. In the village's own measure.</summary>
    public sealed class LandMap
    {
        public struct Block { public P3 At; public float R; }
        public const float Step = 2f;
        public readonly float Far;
        private readonly int m_n;
        private readonly float[] m_h;
        public float Water;
        public readonly List<Block> Blocks = new List<Block>(); // nothing may come within R of these
        public readonly List<P3> Trees = new List<P3>();        // these can be cut down, if there aren't too many

        public LandMap(float far)
        {
            Far = far;
            m_n = (int)Math.Ceiling(far / Step) * 2 + 1;
            m_h = Enumerable.Repeat(float.NaN, m_n * m_n).ToArray();
        }

        public int Count => m_h.Length;
        public P3 At(int i) => new P3((i % m_n - m_n / 2) * Step, 0f, (i / m_n - m_n / 2) * Step);
        public void Set(int i, float y) => m_h[i] = y;
        public void Stop(float x, float z, float r) => Blocks.Add(new Block { At = new P3(x, 0f, z), R = r });

        /// <summary>Not a number where that isn't known.</summary>
        public float Height(float x, float z)
        {
            float a = x / Step + m_n / 2, b = z / Step + m_n / 2;
            int i = (int)Math.Floor(a), j = (int)Math.Floor(b);
            if (i < 0 || j < 0 || i >= m_n - 1 || j >= m_n - 1) return float.NaN;
            a -= i; b -= j;
            int k = j * m_n + i;
            return (m_h[k] * (1f - a) + m_h[k + 1] * a) * (1f - b) + (m_h[k + m_n] * (1f - a) + m_h[k + m_n + 1] * a) * b;
        }
    }

    /// <summary>A fence gate in the outer edge of a farm: land begins there. In the building's own measure; Turn: the way out.</summary>
    public struct Gate { public P3 At; public float Turn; public string Crop; public bool Field => Crop.Length > 0; }

    /// <summary>What the land needs to know of a building file, looked up once.</summary>
    public sealed class FarmPlan
    {
        public readonly List<Gate> Gates = new List<Gate>();
        public readonly List<P3> Low = new List<P3>();   // what stands on or near the ground, its gates apart
        public readonly List<FieldSpot> Beds = new List<FieldSpot>(); // crops in it grow where they stand
        public readonly List<Area> Pens = new List<Area>();   // fenced yards of its own behind a gate, with nothing in them: for animals
        public float Edge = float.MaxValue; // where its piles begin, towards its front
        public readonly List<P3> Dry = new List<P3>(), Wet = new List<P3>(); // of a dock: what stands on land, and what on piles in the water
        private readonly Dictionary<string, List<Area>> m_options = new Dictionary<string, List<Area>>();

        private static readonly Dictionary<Blueprint, FarmPlan> s_all = new Dictionary<Blueprint, FarmPlan>();

        public static FarmPlan Of(Blueprint plan, Func<string, bool> crop)
        {
            if (s_all.TryGetValue(plan, out FarmPlan f)) return f;
            if (s_all.Count > 60) s_all.Clear();
            return s_all[plan] = new FarmPlan(plan, crop);
        }

        /// <summary>A fence's gate; a door or a big wooden gate isn't one.</summary>
        public static bool IsGate(string prefab) => prefab.IndexOf("fence", StringComparison.OrdinalIgnoreCase) >= 0 && prefab.IndexOf("gate", StringComparison.OrdinalIgnoreCase) >= 0;

        public const float Beside = 3f; // a crop this near a gate says it's a field's

        private FarmPlan(Blueprint plan, Func<string, bool> crop)
        {
            List<BlueprintPart> crops = plan.Parts.Where(p => crop(p.Prefab)).ToList(), gates = plan.Parts.Where(p => IsGate(p.Prefab) && p.Pos.Y < 2f).ToList();
            Low.AddRange(plan.Parts.Where(p => p.Pos.Y < 2f && !crops.Contains(p)).Select(p => p.Pos));
            foreach (BlueprintPart g in gates)
            {
                // out is where nothing of the building comes any more: through the gate first, and where that can't be told apart the side away from the middle
                float yaw = g.Rot.YawDegrees, best = float.MinValue, turn = 0f;
                for (int i = 0; i < 4; i++)
                {
                    float t = (yaw + (i < 2 ? i * 180f : i == 2 ? 90f : 270f)) % 360f;
                    P3 dir = LandRules.Turned(0f, 1f, t);
                    if (Low.Any(p => { P3 o = LandRules.Turned(p.X - g.Pos.X, p.Z - g.Pos.Z, -t); return o.Z > 0.6f && Math.Abs(o.X) < 1f; })) continue;
                    float score = (i < 2 ? 1000f : 0f) + dir.X * g.Pos.X + dir.Z * g.Pos.Z;
                    if (score > best) { best = score; turn = t; }
                }
                if (best == float.MinValue) continue; // inside
                BlueprintPart by = crops.Where(c => (c.Pos - g.Pos).Flat <= Beside).OrderBy(c => (c.Pos - g.Pos).Flat).FirstOrDefault();
                Gates.Add(new Gate { At = new P3(g.Pos.X, 0f, g.Pos.Z), Turn = turn, Crop = by?.Prefab ?? "" });
            }
            Low.RemoveAll(p => gates.Exists(g => (g.Pos - p).Flat < 0.01f && Math.Abs(g.Pos.Y - p.Y) < 0.01f));
            // the only gate to the outside of a yard of its own closes that yard: no land begins there
            List<List<Func<P3, bool>>> yards = gates.Select(g => new[] { 0f, 180f }.Select(way => Pen(plan, g, g.Rot.YawDegrees + way, crops)).Where(y => y != null).ToList()).ToList();
            bool Into(BlueprintPart g, Func<P3, bool> yard) => new[] { 0f, 180f }.Any(way => yard(g.Pos + LandRules.Turned(0f, 1f, g.Rot.YawDegrees + way)));
            for (int i = 0; i < gates.Count; i++)
                if (yards[i].Count == 2 || (yards[i].Count == 1 && Enumerable.Range(0, gates.Count).Count(o => yards[o].Count == 1 && Into(gates[o], yards[i][0])) == 1))
                    Gates.RemoveAll(x => Math.Abs(x.At.X - gates[i].Pos.X) + Math.Abs(x.At.Z - gates[i].Pos.Z) < 0.01f);
            Shore(plan);
            Beds.AddRange(crops.Take(VillageRules.MostPlants).Select(c => new FieldSpot { Pos = c.Pos, Crop = c.Prefab }));
        }

        /// <summary>A yard behind a gate: closed all round, big enough, no floor in it and nothing growing. The biggest rectangle in it is where animals graze. Says what lies in it; null when it isn't closed.</summary>
        private Func<P3, bool> Pen(Blueprint plan, BlueprintPart gate, float way, List<BlueprintPart> crops)
        {
            const float cell = 0.5f;
            var walls = new List<KeyValuePair<P3, P3>>();
            foreach (BlueprintPart p in plan.Parts)
            {
                float y = p.Pos.Y - plan.Sink;
                if (y < -0.4f || y > 1.3f || p.Prefab.IndexOf("floor", StringComparison.OrdinalIgnoreCase) >= 0 || crops.Contains(p)) continue;
                float half = p.Prefab.IndexOf("pole", StringComparison.OrdinalIgnoreCase) >= 0 ? 0.1f : p.Prefab.IndexOf("1x1", StringComparison.Ordinal) >= 0 ? 0.5f : 1f;
                P3 e = LandRules.Turned(half, 0f, p.Rot.YawDegrees);
                walls.Add(new KeyValuePair<P3, P3>(p.Pos - e, p.Pos + e));
            }
            float most = plan.Reach + 1f;
            int n = (int)Math.Ceiling(most / cell) * 2 + 1;
            P3 At(int i, int j) => new P3((i - n / 2) * cell, 0f, (j - n / 2) * cell);
            var known = new Dictionary<int, bool>();
            bool Free(int i, int j)
            {
                int k = j * n + i;
                if (!known.TryGetValue(k, out bool free)) known[k] = free = !walls.Exists(w => LandRules.Dist(At(i, j), w.Key.X, w.Key.Z, w.Value.X, w.Value.Z) < 0.36f);
                return free;
            }
            P3 from = gate.Pos + LandRules.Turned(0f, 1f, way);
            int a = (int)Math.Round(from.X / cell) + n / 2, b = (int)Math.Round(from.Z / cell) + n / 2;
            if (a < 1 || b < 1 || a >= n - 1 || b >= n - 1 || !Free(a, b)) return null;
            var yard = new HashSet<int> { b * n + a };
            var next = new Queue<int>(yard);
            while (next.Count > 0)
            {
                int k = next.Dequeue(), i = k % n, j = k / n;
                if (i < 1 || j < 1 || i >= n - 1 || j >= n - 1) return null; // open
                foreach (int m in new[] { k - 1, k + 1, k - n, k + n }) if (!yard.Contains(m) && Free(m % n, m / n)) { yard.Add(m); next.Enqueue(m); }
            }
            bool In(P3 p) => yard.Contains(((int)Math.Round(p.Z / cell) + n / 2) * n + (int)Math.Round(p.X / cell) + n / 2);
            if (yard.Count * cell * cell < 15f || crops.Exists(c => In(c.Pos))) return In;
            var inside = new HashSet<int>(yard); // (not on a floor: that's a house or a sty)
            // the biggest rectangle: how far up each column is free, row by row
            foreach (BlueprintPart p in plan.Parts.Where(p => p.Prefab.IndexOf("floor", StringComparison.OrdinalIgnoreCase) >= 0 && p.Pos.Y - plan.Sink < 1f))
                for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) inside.Remove(((int)Math.Round(p.Pos.Z / cell) + n / 2 + j) * n + (int)Math.Round(p.Pos.X / cell) + n / 2 + i);
            var up = new int[n];
            float best = 0f;
            Area found = null;
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++) up[i] = inside.Contains(j * n + i) ? up[i] + 1 : 0;
                for (int i = 0; i < n; i++)
                    for (int w = 1, h = up[i]; i + w <= n && (h = Math.Min(h, up[i + w - 1])) > 0; w++)
                        if (w * h > best) { best = w * h; P3 lo = At(i, j - h + 1), hi = At(i + w - 1, j); found = new Area { Pasture = true, X = (lo.X + hi.X) / 2f, Z = (lo.Z + hi.Z) / 2f, W = hi.X - lo.X + cell, L = hi.Z - lo.Z + cell }; }
            }
            if (found != null && Math.Min(found.W, found.L) >= 2.5f && Math.Max(found.W, found.L) >= 3.5f && !Pens.Exists(p => p.Touches(found, -0.5f))) Pens.Add(found);
            return In;
        }

        /// <summary>Of a building on piles: the piles go down well below its floor, and what's behind the first of them stands on land. Its front is to the water.</summary>
        private void Shore(Blueprint plan)
        {
            List<P3> piles = plan.Parts.Where(p => p.Pos.Y < plan.Sink - 1.5f).Select(p => p.Pos).ToList();
            if (piles.Count == 0) return;
            float edge = Edge = piles.Min(p => p.Z) - 0.5f;
            List<P3> Thin(IEnumerable<P3> all) => all.GroupBy(p => (int)Math.Floor(p.X / 2f) * 1000 + (int)Math.Floor(p.Z / 2f)).Select(g => g.First()).ToList();
            Dry.AddRange(Thin(plan.Parts.Where(p => p.Pos.Z < edge && Math.Abs(p.Pos.Y - plan.Sink) < 0.7f).Select(p => p.Pos)));
            Wet.AddRange(Thin(piles.Where(p => p.Z > edge + 3.5f)));
        }

        /// <summary>The rectangles there's room for at a gate without anything of the building in them, in the building's measure: as near this size as can be first.</summary>
        public List<Area> At(int gate, float size)
        {
            string key = gate + ":" + (int)Math.Round(size / 10f);
            if (m_options.TryGetValue(key, out List<Area> l)) return l;
            m_options[key] = l = new List<Area>();
            Gate g = Gates[gate];
            foreach (float part in new[] { 1f, 0.7f, 0.45f })
                foreach (float shape in new[] { 1.5f, 1f })
                {
                    LandRules.Sides(Math.Max(LandRules.Least, size * part), shape, out float w, out float len);
                    foreach (float to in new[] { 0f, 0.3f, -0.3f })
                    {
                        // room for a whole piece of fence between the gate and the corner
                        float shift = Math.Sign(to) * Math.Min(0.3f, Math.Max(0f, (w / 2f - 3.3f) / w));
                        P3 mid = g.At + LandRules.Turned(-shift * w, len / 2f, g.Turn);
                        var a = new Area { Pasture = !g.Field, X = mid.X, Z = mid.Z, Turn = g.Turn, W = w, L = len, Gate = shift * w, Crop = g.Crop };
                        if (!l.Exists(o => Math.Abs(o.X - a.X) + Math.Abs(o.Z - a.Z) < 0.1f) && !Low.Exists(p => LandRules.Inside(a, p))) l.Add(a);
                    }
                }
            return l;
        }
    }

    /// <summary>
    /// The land a farm works: fields and pastures the village lays out itself, outside the wall. Each begins at a gate of the farm
    /// where there's one, or else lies near it, on ground that's flat and dry and nobody's. Once laid out it stays where it is.
    /// </summary>
    public static class LandRules
    {
        public const float Least = 42f, Biggest = 170f, Most = 400f; // square metres: of one, and of all fields together
        public const int MostFields = 4, MostPastures = 3, MostAnimals = 8, MostPlants = 50;
        public const float Stall = 30f; // square metres for each animal
        public const float Far = 72f;   // how far out any of it may be
        private const float Steep = 0.42f;

        public static P3 Turned(float x, float z, float turn)
        {
            double a = turn * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a);
            return new P3((float)(x * c + z * s), 0f, (float)(-x * s + z * c));
        }

        private static float Between(float a, float b) { float d = Math.Abs(a - b) % 360f; return d > 180f ? 360f - d : d; }

        internal static void Sides(float size, float shape, out float w, out float l)
        {
            w = Math.Min(17f, (float)Math.Round(Math.Sqrt(size * shape) * 2.0) / 2f);
            l = Math.Min(14f, (float)Math.Round(size / w * 2.0) / 2f);
        }

        /// <summary>Well inside it: not just on its edge, where a building's own wall can be the fence.</summary>
        internal static bool Inside(Area a, P3 at) => a.Holds(at, -0.8f);

        // ---- how much ----

        public static bool Any(VillageDef d) => d.Buildings.Exists(b => b.HasLand);

        /// <summary>The buildings that stand (or are being made better) and have land.</summary>
        public static List<BuildDef> Farms(VillageDef d, VillageState s) => VillageRules.AllBuilds(d, s).Where(b => b.Of.Length > 0 && d.Building(b.Of).HasLand && (s.Built.Contains(b.Id) || (s.Raising && s.Site.Id == b.Id))).ToList();

        /// <summary>As it is from now on: while it's being made better, already the better one.</summary>
        public static BuildDef Now(VillageDef d, VillageState s, BuildDef b) => s.Raising && s.Building && s.Site.Id == b.Id ? VillageRules.SiteBuild(d, s) ?? b : b;

        /// <summary>Square metres of field: so many for each who lives there.</summary>
        public static float Fields(VillageDef d, VillageState s) => Math.Min(Most, Farms(d, s).Sum(b => d.Building(b.Of).LandOf(b.Level).Fields) * Math.Max(4, VillageRules.Heads(d, s)));
        public static int Animals(VillageDef d, VillageState s, out string kind)
        {
            LandDef l = Farms(d, s).Select(b => d.Building(b.Of).LandOf(b.Level)).Where(x => x.Animals > 0).OrderByDescending(x => x.Animals).FirstOrDefault();
            kind = l?.Animal ?? "Boar";
            return Math.Min(MostAnimals, l?.Animals ?? 0);
        }

        /// <summary>How many animals graze in each pasture that's laid out.</summary>
        public static Dictionary<int, int> Herd(VillageDef d, VillageState s, out string kind)
        {
            int left = Animals(d, s, out kind);
            List<Area> all = s.Land.Where(a => a.Pasture && a.Laid).ToList();
            if (left == 0) left = Math.Min(3, all.Count * 3); // at a gate the file has without the village's file saying how many
            var herd = new Dictionary<int, int>();
            foreach (Area a in all)
            {
                int n = Math.Min(left, Math.Max(1, (int)Math.Round(a.Size / Stall)));
                herd[a.No] = n;
                left -= n;
            }
            return herd;
        }

        /// <summary>The yards of a farm's own file, in the village's measure, with how many animals each. Their numbers are below zero.</summary>
        public static List<KeyValuePair<Area, int>> Pens(VillageDef d, VillageState s, Func<BuildDef, FarmPlan> plan)
        {
            var list = new List<KeyValuePair<Area, int>>();
            foreach (BuildDef b in Farms(d, s).Where(b => s.Built.Contains(b.Id)))
                foreach (Area o in plan(b)?.Pens ?? new List<Area>())
                {
                    Area a = Put(b, o);
                    a.No = -1 - list.Count;
                    a.Of = b.Id;
                    a.Crop = b.File;
                    if (list.Count < 6) list.Add(new KeyValuePair<Area, int>(a, Math.Max(1, Math.Min(3, (int)(a.Size / 16f)))));
                }
            return list;
        }

        // ---- the ground ----

        /// <summary>
        /// Whether this can be laid out here, and how good it is (less is better). Dry, known, no steep steps, nothing in the way that
        /// can't go, out of the village and off the way to its front.
        /// </summary>
        public static bool Good(VillageDef d, LandMap m, Area a, IEnumerable<Area> others, IEnumerable<KeyValuePair<P3, float>> buildings, out float score)
        {
            score = 0f;
            int nx = Math.Max(2, (int)Math.Ceiling(a.W / 2f)), nz = Math.Max(2, (int)Math.Ceiling(a.L / 2f));
            float low = float.MaxValue, high = float.MinValue, sum = 0f;
            var row = new float[nx + 1];
            for (int j = 0; j <= nz; j++)
            {
                float before = 0f;
                for (int i = 0; i <= nx; i++)
                {
                    P3 p = a.Out(a.W * ((float)i / nx - 0.5f), a.L * ((float)j / nz - 0.5f));
                    float far = p.Flat;
                    if (far < d.Radius + 2f || far > m.Far - 1f || (Math.Abs(p.X) < 4f && p.Z > 0f)) return false;
                    float h = m.Height(p.X, p.Z);
                    if (float.IsNaN(h) || h < m.Water + 1f) return false;
                    low = Math.Min(low, h); high = Math.Max(high, h);
                    if (high - low > 4.5f) return false;
                    float dx = i > 0 ? Math.Abs(h - before) / (a.W / nx) : 0f, dz = j > 0 ? Math.Abs(h - row[i]) / (a.L / nz) : 0f;
                    if (dx > Steep || dz > Steep) return false;
                    sum += dx + dz;
                    before = row[i] = h;
                }
            }
            if (m.Blocks.Any(b => a.Off(b.At) < b.R) || others.Any(o => a.Touches(o, 1.5f)) || buildings.Any(b => a.Off(b.Key) < b.Value)) return false;
            int trees = m.Trees.Count(t => a.Holds(t, 1f));
            if (trees > a.Size / 14f) return false;
            score = sum / ((nx + 1) * (nz + 1)) * 30f + trees * 0.3f;
            return true;
        }

        /// <summary>A look for something, a bit at a time: it goes on with each step, and then says what it found.</summary>
        public sealed class Look
        {
            public Area Area;    // new land
            public OutSpot Spot; // or a place for a building
            public bool Found;
            public float Score = float.MaxValue;
            internal IEnumerator<bool> Steps;
            /// <summary>False when it's done.</summary>
            public bool Step() => Steps.MoveNext();
        }

        private static bool Level(LandMap m, VillageDef d, float x, float z, float r, bool loose, out float y, out float score)
        {
            y = score = 0f;
            var all = new List<float>();
            for (float a = -r; a <= r + 0.01f; a += 2f)
                for (float b = -r; b <= r + 0.01f; b += 2f)
                {
                    var p = new P3(x + a, 0f, z + b);
                    if (new P3(a, 0f, b).Flat > r + 0.5f) continue;
                    float h = m.Height(p.X, p.Z);
                    if (float.IsNaN(h) || h < m.Water + 1f) return false;
                    all.Add(h);
                }
            all.Sort();
            if (all[all.Count - 1] - all[0] > (loose ? 7f : 3.2f)) return false;
            y = all[all.Count / 2];
            var at = new P3(x, 0f, z);
            if (m.Blocks.Any(b => (b.At - at).Flat < b.R + r)) return false;
            int trees = m.Trees.Count(t => (t - at).Flat < r + 1f);
            if (trees > r * r * 3.1f / (loose ? 5f : 14f)) return false;
            score = (all[all.Count - 1] - all[0]) * 2f + trees * 0.2f;
            return true;
        }

        /// <summary>
        /// Where a farm can stand outside the wall, turned so that there's good land at its gates; without gates with its front to the
        /// village. reach: how far its biggest level goes from its middle.
        /// </summary>
        public static Look Farm(VillageDef d, VillageState s, LandMap m, FarmPlan plan, float reach)
        {
            var l = new Look();
            l.Steps = FarmSteps(l, d, s, m, plan, Math.Max(3f, reach)).GetEnumerator();
            return l;
        }

        /// <summary>What's outside already, or has its place there: how far round each stays clear.</summary>
        private static List<KeyValuePair<P3, float>> Kept(VillageDef d, VillageState s, string but = "") =>
            s.Out.Where(o => o.Key != but).Select(o => new KeyValuePair<P3, float>(new P3(o.Value.X, 0f, o.Value.Z), (d.Plot(o.Key)?.Size ?? 10f) / 2f + 1f)).ToList();

        private static IEnumerable<bool> FarmSteps(Look l, VillageDef d, VillageState s, LandMap m, FarmPlan plan, float r)
        {
            List<KeyValuePair<P3, float>> kept = Kept(d, s);
            foreach (bool loose in new[] { false, true }) // rough ground before none at all: it's levelled under the building
            {
                if (l.Found) yield break;
            const int ways = 24;
            for (int way = 0; way < ways; way++)
            {
                for (float far = d.Radius + 3f + r; far + r < m.Far; far += 3f)
                {
                    P3 at = Turned(0f, far, way * 360f / ways);
                    if ((Math.Abs(at.X) < 4f + r && at.Z > 0f) || s.Land.Exists(a => a.Off(at) < r + 1f) || kept.Exists(k => (k.Key - at).Flat < k.Value + r) || !Level(m, d, at.X, at.Z, r, loose, out float y, out float ground)) continue;
                    float home = way * 360f / ways + 180f; // its front to the village
                    for (int t = 0; t < (plan.Gates.Count > 0 ? 12 : 1); t++)
                    {
                        float turn = (home + t * 30f) % 360f, score = ground + far * 0.08f + Math.Min(t, 12 - t) * 0.1f;
                        var b = new BuildDef { X = at.X, Z = at.Z, Turn = turn };
                        var had = new List<Area>(s.Land);
                        for (int g = 0; g < Math.Min(4, plan.Gates.Count); g++)
                        {
                            float best = 6f;
                            foreach (Area o in plan.At(g, 150f))
                            {
                                Area a = Put(b, o);
                                if (!Good(d, m, a, had, kept, out float how)) continue;
                                best = how - a.Size * 0.05f;
                                had.Add(a);
                                break;
                            }
                            score += best;
                        }
                        if (plan.Gates.Count == 0) score += Enumerable.Range(0, 8).Count(i => { P3 p = at + Turned(0f, r + 9f, i * 45f); float h = m.Height(p.X, p.Z); return float.IsNaN(h) || h < m.Water + 1f || Math.Abs(h - y) > 3f || p.Flat < d.Radius + 4f; }) * 0.8f;
                        if (score >= l.Score) continue;
                        l.Score = score;
                        l.Found = true;
                        l.Spot = new OutSpot { X = (float)Math.Round(at.X, 1), Z = (float)Math.Round(at.Z, 1), Turn = turn, Y = (float)Math.Round(y, 2) };
                    }
                }
                yield return true;
            }
            }
        }

        /// <summary>
        /// Where a dock can stand: its hut on dry land a little over the water, its piles in the water, deep enough for a boat at the
        /// far end and not too deep for the piles. The nearest to the village.
        /// </summary>
        public static Look Dock(VillageDef d, VillageState s, LandMap m, FarmPlan plan, float reach, float deep)
        {
            var l = new Look();
            l.Steps = DockSteps(l, d, s, m, plan, Math.Max(3f, reach), deep).GetEnumerator();
            return l;
        }

        private static IEnumerable<bool> DockSteps(Look l, VillageDef d, VillageState s, LandMap m, FarmPlan plan, float r, float deep)
        {
            if (plan.Dry.Count == 0 || plan.Wet.Count == 0) yield break;
            List<KeyValuePair<P3, float>> kept = Kept(d, s);
            float end = plan.Wet.Max(p => p.Z) - 4f;
            for (float z = -m.Far + r; z <= m.Far - r; z += 1f)
            {
                for (float x = -m.Far + r; x <= m.Far - r; x += 1f)
                {
                    var at = new P3(x, 0f, z);
                    float far = at.Flat, h0 = m.Height(x, z);
                    // its middle is about on the water's edge
                    if (far < d.Radius + 3f || far + r > m.Far || far * 0.1f >= l.Score || float.IsNaN(h0) || h0 > m.Water + 1.5f || h0 < m.Water - 3f) continue;
                    if (m.Blocks.Any(b => (b.At - at).Flat < b.R + r) || s.Land.Exists(a => a.Off(at) < r + 1f) || kept.Exists(k => (k.Key - at).Flat < k.Value + r)) continue;
                    for (int t = 0; t < 24; t++)
                    {
                        float turn = t * 15f, sum = 0f;
                        int n = 0;
                        bool ok = true;
                        foreach (P3 p in plan.Dry)
                        {
                            P3 q = Turned(p.X, p.Z, turn) + at;
                            float h = m.Height(q.X, q.Z);
                            if (float.IsNaN(h) || h < m.Water + 0.1f || h > m.Water + 3.2f || q.Flat < d.Radius + 1f) { ok = false; break; }
                            sum += h; n++;
                        }
                        if (!ok) continue;
                        float y = Math.Max(m.Water + 0.9f, Math.Min(m.Water + 2f, sum / n)), off = 0f;
                        foreach (P3 p in plan.Wet)
                        {
                            P3 q = Turned(p.X, p.Z, turn) + at;
                            float h = m.Height(q.X, q.Z);
                            if (float.IsNaN(h) || h > m.Water + (p.Z >= end ? -0.8f : 0.3f) || h < y - deep - 0.5f) { ok = false; break; }
                        }
                        if (!ok) continue;
                        foreach (P3 p in plan.Dry) { P3 q = Turned(p.X, p.Z, turn) + at; off = Math.Max(off, Math.Abs(m.Height(q.X, q.Z) - y)); }
                        float score = far * 0.1f + off * 2f;
                        if (off > 1.8f || score >= l.Score) continue;
                        l.Score = score;
                        l.Found = true;
                        l.Spot = new OutSpot { X = x, Z = z, Turn = turn, Y = (float)Math.Round(y, 2) };
                    }
                }
                yield return true;
            }
        }

        /// <summary>A rectangle in a building's measure, in the village's.</summary>
        private static Area Put(BuildDef b, Area o)
        {
            Area a = o.Copy();
            P3 p = Turned(o.X, o.Z, b.Turn);
            a.X = b.X + p.X; a.Z = b.Z + p.Z; a.Turn = (b.Turn + o.Turn) % 360f;
            return a;
        }

        private static P3 GateAt(BuildDef b, Gate g) => Turned(g.At.X, g.At.Z, b.Turn) + new P3(b.X, 0f, b.Z);

        /// <summary>There's land at this gate already.</summary>
        public static bool Joined(VillageState s, BuildDef b, Gate g) => s.Land.Exists(a => a.Pasture == !g.Field && a.Of == b.Id && Fits(a, b, g, 0.7f));
        private static bool Fits(Area a, BuildDef b, Gate g, float off)
        {
            P3 p = a.In(GateAt(b, g));
            return Between(a.Turn, b.Turn + g.Turn) <= 15f && Math.Abs(p.Z + a.L / 2f) <= off && Math.Abs(p.X) <= a.W / 2f - 1f;
        }

        /// <summary>The land it still wants: at which gate of which building (null: near it), how big and which kind. Null: nothing more.</summary>
        private static IEnumerable<KeyValuePair<Area, int>> Wanted(VillageDef d, VillageState s, Func<BuildDef, FarmPlan> plan)
        {
            List<BuildDef> farms = Farms(d, s);
            foreach (bool pasture in new[] { false, true })
            {
                float want = pasture ? Animals(d, s, out _) * Stall : Fields(d, s);
                List<Area> had = s.Land.Where(a => a.Pasture == pasture).ToList();
                float gap = want - had.Sum(a => a.Size);
                if (had.Count >= (pasture ? MostPastures : MostFields)) continue;
                float size = Math.Min(Biggest, Math.Max(Least, gap));
                foreach (BuildDef b in farms.Where(b => b.Out && s.Built.Contains(b.Id)))
                {
                    List<Gate> gates = plan(b)?.Gates ?? new List<Gate>();
                    for (int g = 0; g < Math.Min(4, gates.Count); g++)
                        if (gates[g].Field == !pasture && !Joined(s, b, gates[g])) yield return new KeyValuePair<Area, int>(new Area { Of = b.Id, File = b.File, Pasture = pasture, W = Math.Max(size, 80f) }, g);
                }
                BuildDef by = farms.LastOrDefault(b => s.Built.Contains(b.Id));
                if (by != null && gap >= Least * 0.9f) yield return new KeyValuePair<Area, int>(new Area { Of = by.Id, File = by.File, Pasture = pasture, W = size }, -1);
            }
        }

        public static bool More(VillageDef d, VillageState s, Func<BuildDef, FarmPlan> plan) => Wanted(d, s, plan).Any();

        /// <summary>Looks for the next piece of land: at a gate that has none yet, else the flattest near the farm. Smaller where there's no room for more.</summary>
        public static Look Next(VillageDef d, VillageState s, LandMap m, Func<BuildDef, FarmPlan> plan)
        {
            var l = new Look();
            l.Steps = NextSteps(l, d, s, m, plan).GetEnumerator();
            return l;
        }

        private static IEnumerable<bool> NextSteps(Look l, VillageDef d, VillageState s, LandMap m, Func<BuildDef, FarmPlan> plan)
        {
            List<BuildDef> farms = Farms(d, s);
            // what stands outside keeps its own ground clear, for its better levels too
            List<KeyValuePair<P3, float>> Keep(BuildDef but)
            {
                return Kept(d, s, but == null ? "" : s.Added.Find(a => a.Id == but.Id).Plot ?? "");
            }
            foreach (KeyValuePair<Area, int> w in Wanted(d, s, plan).ToList())
            {
                Area want = w.Key;
                BuildDef b = farms.Find(x => x.Id == want.Of);
                if (w.Value >= 0)
                {
                    foreach (Area o in plan(b).At(w.Value, want.W))
                        if (Good(d, m, Put(b, o), s.Land, Keep(b), out _)) { l.Area = Put(b, o); break; }
                }
                else
                {
                    // (the farm itself keeps only what its levels take, so its land can lie right beside it)
                    List<KeyValuePair<P3, float>> keep = Keep(b.Out ? b : null);
                    if (b.Out) keep.Add(new KeyValuePair<P3, float>(new P3(b.X, 0f, b.Z), Room(d, b) + 1f));
                    var from = new P3(b.X, 0f, b.Z);
                    foreach (float part in new[] { 1f, 0.7f, 0.45f })
                    {
                        float size = want.W * part, best = float.MaxValue;
                        if (size < Least * 0.95f && part < 1f) break;
                        Sides(size, 1.5f, out float wide, out float deep);
                        for (float z = -m.Far + 4f; z < m.Far - 4f; z += 3f)
                        {
                            for (float x = -m.Far + 4f; x < m.Far - 4f; x += 3f)
                            {
                                float out_ = new P3(x, 0f, z).Flat;
                                if (out_ < d.Radius + 4f || out_ > m.Far - 4f) continue;
                                // its near side to the farm, in line with it; or to the village
                                float turn = (float)(Math.Atan2(x - from.X, z - from.Z) * 180.0 / Math.PI);
                                if (b.Out) turn = b.Turn + (float)Math.Round((turn - b.Turn) / 90.0) * 90f;
                                else turn = (float)(Math.Atan2(x, z) * 180.0 / Math.PI);
                                var a = new Area { Pasture = want.Pasture, X = x, Z = z, Turn = (turn % 360f + 360f) % 360f, W = wide, L = deep };
                                float way = (new P3(x, 0f, z) - from).Flat * 0.12f;
                                if (way >= best || !Good(d, m, a, s.Land, keep, out float how) || how + way >= best) continue;
                                best = how + way;
                                l.Area = a;
                            }
                            if (((int)z & 3) == 0) yield return true;
                        }
                        if (l.Area != null) break;
                    }
                }
                if (l.Area != null)
                {
                    l.Found = true;
                    l.Area.Of = want.Of;
                    l.Area.File = want.File;
                    yield break;
                }
                yield return true;
            }
        }

        /// <summary>How far from its middle a building outside can come to go, with the levels there are.</summary>
        private static float Room(VillageDef d, BuildDef b) => Math.Max(3f, d.Building(b.Of)?.Files.Where(f => f.Reach >= 0f && f.Reach * 2f <= b.Size + 0.25f).Select(f => f.Reach).DefaultIfEmpty(3f).Max() ?? 3f);

        public static void Add(VillageState s, Area a)
        {
            a.No = ++s.LandNo;
            s.Land.Add(a);
        }

        // ---- when the farm gets better ----

        /// <summary>
        /// Another file stands there, or is about to: its land is made to join it. At a gate that looks the same way the near side
        /// moves to that gate; else it gives way to what's been built over it, and keeps a gate of its own. What has become too
        /// small is given up. True when something changed.
        /// </summary>
        public static bool Refit(VillageDef d, VillageState s, Func<BuildDef, FarmPlan> plan)
        {
            bool changed = false;
            foreach (BuildDef f in Farms(d, s))
            {
                BuildDef b = Now(d, s, f);
                if (!s.Land.Exists(a => a.Of == b.Id && a.File != b.File) || !(plan(b) is FarmPlan p)) continue;
                var used = new HashSet<int>();
                List<P3> low = Low(b, p);
                foreach (Area a in s.Land.Where(a => a.Of == b.Id).ToList())
                {
                    changed = true;
                    a.File = b.File;
                    if (!b.Out) continue;
                    int g = p.Gates.FindIndex(x => x.Field == !a.Pasture && !used.Contains(p.Gates.IndexOf(x)) && Fits(a, b, x, 6f));
                    if (g >= 0)
                    {
                        used.Add(g);
                        P3 at = a.In(GateAt(b, p.Gates[g]));
                        Near(a, at.Z + a.L / 2f);
                        a.Gate = at.X;
                    }
                    float over = low.Where(x => Inside(a, x)).Select(x => a.In(x).Z + a.L / 2f + 0.9f).DefaultIfEmpty(0f).Max();
                    if (over > 0f) Near(a, over);
                    if (a.L < 4f) s.Land.Remove(a);
                }
            }
            return changed;
        }

        /// <summary>Its near side goes this much further from the farm; the far side stays.</summary>
        private static void Near(Area a, float by)
        {
            P3 mid = a.Out(0f, by / 2f);
            a.X = mid.X; a.Z = mid.Z;
            a.L -= by;
        }

        private static List<P3> Low(BuildDef b, FarmPlan p) => p.Low.Select(x => Turned(x.X, x.Z, b.Turn) + new P3(b.X, 0f, b.Z)).ToList();

        // ---- the fence and what's in it ----

        /// <summary>One piece, in the area's own measure; Tilt: it lies along the slope of the ground.</summary>
        public struct Part { public string Prefab; public float X, Y, Z, Turn; public bool Tilt; }

        private const float Rail = 2f;

        /// <summary>
        /// The fence round it. Where the building stands on the line its wall does; where its gate is there's a gap for it. Without
        /// one: a field has an opening, a pasture a gate of its own. A pasture has a trough too.
        /// </summary>
        public static List<Part> Fence(Area a, BuildDef b, FarmPlan p)
        {
            var list = new List<Part>();
            List<P3> low = b != null && p != null ? Low(b, p).Where(x => a.Holds(x, 1.5f)).Select(a.In).ToList() : new List<P3>();
            bool theirs = b != null && b.Out && p != null && p.Gates.Exists(g => Fits(a, b, g, 0.7f));
            float w = a.W / 2f, l = a.L / 2f;
            bool Free(float x, float z, float turn) { P3 e = Turned(1f, 0f, turn); return !low.Exists(o => Dist(o, x - e.X, z - e.Z, x + e.X, z + e.Z) < 0.75f); }
            // the way in: at the gate, or as near it as the building leaves room, else on another side
            float way = float.NaN;
            int side = 0;
            if (theirs) way = a.Gate;
            else
            {
                foreach (float x in Enumerable.Range(0, 40).Select(i => a.Gate + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 0.5f).Where(x => Math.Abs(x) <= w - 1.2f)) if (Free(x, -l, 0f)) { way = x; break; }
                if (float.IsNaN(way)) { side = 2; way = 0f; }
            }
            for (int i = 0; i < 4; i++)
            {
                // near, left, far, right: each from its middle out, along its own x
                float half = i % 2 == 0 ? w : l, off = i % 2 == 0 ? l : w, turn = i * 90f;
                void Run(float from, float to)
                {
                    if (to - from < 1.4f) return; // (a piece there would reach across the gate)
                    int n = Math.Max(1, (int)Math.Ceiling((to - from) / Rail - 0.02f));
                    for (int k = 0; k < n; k++)
                    {
                        float x = n == 1 ? (from + to) / 2f : from + Rail / 2f + k * (to - from - Rail) / (n - 1);
                        P3 at = Turned(x, -off, turn);
                        if (Free(at.X, at.Z, turn)) list.Add(new Part { Prefab = "wood_fence", X = at.X, Z = at.Z, Turn = turn, Tilt = true });
                    }
                }
                if (i != side) { Run(-half, half); continue; }
                Run(-half, way - Rail / 2f);
                Run(way + Rail / 2f, half);
                if (!theirs && a.Pasture) { P3 at = Turned(way, -off, turn); list.Add(new Part { Prefab = "wood_fence_gate", X = at.X, Y = 1f, Z = at.Z, Turn = turn }); }
            }
            if (a.Pasture && a.W > 5f)
            {
                float x = w - 2f, z = l - 1f;
                foreach (float s in new[] { -0.3f, 0.3f }) list.Add(new Part { Prefab = "wood_beam", X = x, Y = 0.35f, Z = z + s });
                list.Add(new Part { Prefab = "wood_beam", X = x, Y = 0.1f, Z = z });
            }
            return list;
        }

        internal static float Dist(P3 p, float x0, float z0, float x1, float z1)
        {
            float dx = x1 - x0, dz = z1 - z0, t = Math.Max(0f, Math.Min(1f, ((p.X - x0) * dx + (p.Z - z0) * dz) / (dx * dx + dz * dz)));
            return new P3(p.X - x0 - t * dx, 0f, p.Z - z0 - t * dz).Flat;
        }

        /// <summary>Tells one fence from another. Never 0.</summary>
        public static int Version(Area a, List<Part> fence) => PartRules.Id(a.Save().Substring(0, a.Save().LastIndexOf(':') - 2) + string.Concat(fence.Select(p => $"{p.Prefab}{Math.Round(p.X * 10)},{Math.Round(p.Z * 10)};")));

        /// <summary>Spots to paint with a round brush so that all of it but the edge is covered.</summary>
        public static List<P3> Brush(Area a, float r)
        {
            var list = new List<P3>();
            float w = Math.Max(0f, a.W / 2f - r - 0.2f), l = Math.Max(0f, a.L / 2f - r - 0.2f), step = r * 1.3f;
            int nx = Math.Max(1, (int)Math.Ceiling(w * 2f / step)), nz = Math.Max(1, (int)Math.Ceiling(l * 2f / step));
            for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++) list.Add(new P3(-w + 2f * w * i / nx, 0f, -l + 2f * l * j / nz));
            return list;
        }

        /// <summary>Rows of plants along its width, up one and down the next, in its own measure.</summary>
        public static List<P3> Rows(Area a)
        {
            float w = a.W - 2.4f, l = a.L - 2.4f, apart = (float)Math.Max(1.2, Math.Sqrt(w * l / MostPlants / 1.15));
            int nx = Math.Max(1, (int)Math.Floor(w / apart)), nz = Math.Max(1, (int)Math.Floor(l / (apart * 1.15f)));
            while ((nx + 1) * (nz + 1) > MostPlants) { if (nx > nz) nx--; else nz--; }
            var list = new List<P3>();
            for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++) { int k = j % 2 == 0 ? i : nx - i; list.Add(new P3(-w / 2f + w * k / nx, 0f, -l / 2f + l * j / nz)); }
            return list;
        }

        /// <summary>
        /// Where an animal of a pasture is at a moment, in the pasture's own measure: it walks somewhere, grazes a while, and walks on.
        /// The same for every game that asks, so nothing has to be sent. speed: metres a second, 0 while it grazes.
        /// </summary>
        public static P3 Graze(Area a, int animal, double time, out float turn, out float speed)
        {
            const double each = 22.0;
            double t = time / each + animal * 0.37 + a.No * 0.13;
            long k = (long)Math.Floor(t);
            P3 Goal(long n)
            {
                uint h = unchecked((uint)PartRules.Id($"{a.No}:{animal}:{n}"));
                return new P3((h % 1000 / 999f - 0.5f) * Math.Max(0.5f, a.W - 3f), 0f, (h / 1000 % 1000 / 999f - 0.5f) * Math.Max(0.5f, a.L - 4f) - 0.5f);
            }
            P3 from = Goal(k - 1), to = Goal(k), way = to - from;
            float long_ = way.Flat, pace = Math.Max(0.9f, long_ / 16f), gone = (float)((t - k) * each) * pace;
            turn = (float)(Math.Atan2(way.X, way.Z) * 180.0 / Math.PI);
            speed = gone < long_ ? pace : 0f;
            float part = long_ < 0.01f ? 1f : Math.Min(1f, gone / long_);
            return new P3(from.X + way.X * part, 0f, from.Z + way.Z * part);
        }

        // ---- in words ----

        /// <summary>For npcv_land: what there is, and what's wanted.</summary>
        public static List<string> Words(VillageDef d, VillageState s, Func<BuildDef, FarmPlan> plan)
        {
            if (!Any(d)) return new List<string> { $"A {d.Kind} village has no farm with land of its own." };
            string N(float v) => v.ToString("0", CultureInfo.InvariantCulture);
            var l = new List<string>();
            foreach (BuildDef b in Farms(d, s))
            {
                FarmPlan p = plan(b);
                l.Add($"{b.Id} (level {b.Level}, {b.File}) stands {(b.Out ? "outside, " : "inside, ")}{Ways.Say(new P3(b.X, 0f, b.Z))} from the middle, as the village lies. Gates: " + (p == null || p.Gates.Count == 0 ? "none, so its land lies near it" : string.Join(", ", p.Gates.Select(g => (g.Field ? "field" : "pasture") + (Joined(s, b, g) ? "" : " (no land there)")))));
            }
            if (l.Count == 0) l.Add(s.Out.Count > 0 ? $"No farm yet. Its place is {Ways.Say(new P3(s.Out.Values.First().X, 0f, s.Out.Values.First().Z))} from the middle, as the village lies." : "No farm yet.");
            int animals = Animals(d, s, out string kind);
            l.Add($"Wanted: {N(Fields(d, s))} square metres of field, pasture for {animals} {kind}.");
            foreach (Area a in s.Land) l.Add($"  {(a.Pasture ? "pasture" : "field")} {a.No}: {a.W:0.#} by {a.L:0.#} m, {Ways.Say(new P3(a.X, 0f, a.Z))} from the middle{(a.Laid ? "" : ", being laid out")}");
            if (s.Land.Count == 0) l.Add("No land laid out yet.");
            return l;
        }
    }
}
