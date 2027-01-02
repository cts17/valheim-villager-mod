using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace NpcVillages
{
    /// <summary>One piece of a building.</summary>
    public sealed class BlueprintPart
    {
        public string Prefab = "";
        public P3 Pos;
        public Turn Rot = Turn.None;
        public P3 Scale = new P3(1f, 1f, 1f);
    }

    /// <summary>
    /// A building read from a .blueprint file, as PlanBuild and InfinityHammer write them (and npcv_save). Made ready to set down:
    /// turned round its middle on the ground (x and z), its lowest piece at height 0, the pieces in order from the ground up.
    /// That order is what a piece's number in the world goes by, so it only depends on the file.
    /// </summary>
    public sealed class Blueprint
    {
        public const int Most = 3000;

        public string Name = "";
        public readonly List<BlueprintPart> Parts = new List<BlueprintPart>();
        /// <summary>Lines that couldn't be read, for the log.</summary>
        public readonly List<string> Problems = new List<string>();
        /// <summary>Tells one version of the building from another. Never 0.</summary>
        public int Hash { get; private set; }

        /// <summary>The furthest a piece's middle is from the building's, along the ground.</summary>
        public float Reach { get { float r = 0f; foreach (BlueprintPart p in Parts) r = Math.Max(r, p.Pos.Flat); return r; } }

        private static bool F(string s, out float v) =>
            float.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !float.IsNaN(v) && !float.IsInfinity(v);

        /// <summary>The piece lines: name;category;x;y;z;qx;qy;qz;qw;info;sx;sy;sz. Other sections (snap points, terrain) are passed over.</summary>
        public static Blueprint Read(string text)
        {
            var b = new Blueprint();
            bool pieces = true; // a file without section headers holds pieces only
            int n = 0;
            foreach (string raw in (text ?? "").Split('\n'))
            {
                n++;
                string line = raw.Trim().TrimStart('\uFEFF');
                if (line.Length == 0) continue;
                if (line[0] == '#')
                {
                    if (line.StartsWith("#Name:", StringComparison.OrdinalIgnoreCase)) b.Name = line.Substring(6).Trim();
                    else if (line.Equals("#Pieces", StringComparison.OrdinalIgnoreCase)) pieces = true;
                    else if (line.Equals("#SnapPoints", StringComparison.OrdinalIgnoreCase) || line.Equals("#Terrain", StringComparison.OrdinalIgnoreCase)) pieces = false;
                    continue;
                }
                if (!pieces) continue;
                string[] f = line.Split(';');
                if (f.Length < 9 || f[0].Trim().Length == 0
                    || !F(f[2], out float x) || !F(f[3], out float y) || !F(f[4], out float z)
                    || !F(f[5], out float qx) || !F(f[6], out float qy) || !F(f[7], out float qz) || !F(f[8], out float qw))
                {
                    if (b.Problems.Count < 10) b.Problems.Add($"line {n} can't be read");
                    continue;
                }
                if (b.Parts.Count >= Most) { b.Problems.Add($"more than {Most} pieces: the rest is left out"); break; }
                var p = new BlueprintPart { Prefab = f[0].Trim(), Pos = new P3(x, y, z), Rot = new Turn(qx, qy, qz, qw).Normal() };
                if (f.Length >= 13 && F(f[10], out float sx) && F(f[11], out float sy) && F(f[12], out float sz) && sx > 0f && sy > 0f && sz > 0f) p.Scale = new P3(sx, sy, sz);
                b.Parts.Add(p);
            }
            b.Ready();
            return b;
        }

        /// <summary>The middle on the ground of a set of places, at the height of the lowest.</summary>
        public static P3 Foot(IEnumerable<P3> at)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue, y0 = float.MaxValue;
            foreach (P3 p in at)
            {
                x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X);
                z0 = Math.Min(z0, p.Z); z1 = Math.Max(z1, p.Z);
                y0 = Math.Min(y0, p.Y);
            }
            return x0 > x1 ? new P3() : new P3((x0 + x1) / 2f, y0, (z0 + z1) / 2f);
        }

        /// <summary>One that isn't read but drawn: its zero point and the ground are where the drawing has them, also when that isn't its own middle.</summary>
        public static Blueprint Made(string name, IEnumerable<BlueprintPart> parts)
        {
            var b = new Blueprint { Name = name };
            b.Parts.AddRange(parts);
            b.Number();
            return b;
        }

        private void Ready()
        {
            P3 foot = Foot(Parts.Select(p => p.Pos));
            foreach (BlueprintPart p in Parts) p.Pos -= foot;
            Number();
        }

        private void Number()
        {
            List<BlueprintPart> order = Parts.OrderBy(p => R(p.Pos.Y)).ThenBy(p => R(p.Pos.X)).ThenBy(p => R(p.Pos.Z)).ThenBy(p => p.Prefab, StringComparer.Ordinal).ToList();
            Parts.Clear();
            Parts.AddRange(order);
            unchecked
            {
                uint h = 2166136261;
                void Mix(string s) { foreach (char c in s) h = (h ^ c) * 16777619; }
                foreach (BlueprintPart p in Parts)
                {
                    Mix(p.Prefab);
                    foreach (float v in new[] { p.Pos.X, p.Pos.Y, p.Pos.Z, p.Rot.X, p.Rot.Y, p.Rot.Z, p.Rot.W, p.Scale.X, p.Scale.Y, p.Scale.Z })
                        Mix(((int)R(v)).ToString(CultureInfo.InvariantCulture) + ";");
                }
                Hash = h == 0 ? 1 : (int)h;
            }
        }

        private static double R(float v) => Math.Round(v * 100.0);

        /// <summary>The same format again (npcv_save).</summary>
        public static string Write(string name, string creator, IEnumerable<BlueprintPart> parts)
        {
            string N(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
            var sb = new StringBuilder();
            sb.Append("#Name:").Append(Clean(name)).Append("\n#Creator:").Append(Clean(creator)).Append("\n#Description:\"\"\n#Category:Blueprints\n#Pieces\n");
            foreach (BlueprintPart p in parts)
                sb.Append(p.Prefab).Append(";Building;").Append(N(p.Pos.X)).Append(';').Append(N(p.Pos.Y)).Append(';').Append(N(p.Pos.Z)).Append(';')
                    .Append(N(p.Rot.X)).Append(';').Append(N(p.Rot.Y)).Append(';').Append(N(p.Rot.Z)).Append(';').Append(N(p.Rot.W)).Append(";null;")
                    .Append(N(p.Scale.X)).Append(';').Append(N(p.Scale.Y)).Append(';').Append(N(p.Scale.Z)).Append('\n');
            return sb.ToString();
        }

        private static string Clean(string s) => (s ?? "").Replace("\n", " ").Replace("\r", " ");
    }

    /// <summary>Which pieces of a building still have to be set down, and which stand there twice.</summary>
    public static class PartRules
    {
        /// <summary>The numbers from 0 to total-1 nobody has seen, in order from the ground up.</summary>
        public static List<int> Missing(int total, ICollection<int> standing)
        {
            var list = new List<int>();
            for (int i = 0; i < total; i++) if (!standing.Contains(i)) list.Add(i);
            return list;
        }

        /// <summary>The pieces two buildings have in common, the same one in the same place: their numbers in the first, and in the second.</summary>
        public static Dictionary<int, int> Common(Blueprint from, Blueprint to)
        {
            string Key(BlueprintPart p)
            {
                // (a turn and its opposite are the same turn)
                float s = p.Rot.W < -0.001f || (Math.Abs(p.Rot.W) <= 0.001f && p.Rot.Y < 0f) ? -1f : 1f;
                int N(float v) => (int)Math.Round(v * 50.0);
                return $"{p.Prefab} {N(p.Pos.X)} {N(p.Pos.Y)} {N(p.Pos.Z)} {N(s * p.Rot.X)} {N(s * p.Rot.Y)} {N(s * p.Rot.Z)} {N(s * p.Rot.W)} {N(p.Scale.X)} {N(p.Scale.Y)} {N(p.Scale.Z)}";
            }
            var at = new Dictionary<string, Queue<int>>();
            for (int i = 0; i < to.Parts.Count; i++)
            {
                string k = Key(to.Parts[i]);
                if (!at.TryGetValue(k, out Queue<int> q)) at[k] = q = new Queue<int>();
                q.Enqueue(i);
            }
            var same = new Dictionary<int, int>();
            for (int i = 0; i < from.Parts.Count; i++) if (at.TryGetValue(Key(from.Parts[i]), out Queue<int> q) && q.Count > 0) same[i] = q.Dequeue();
            return same;
        }

        /// <summary>Where in the list the second and later ones of a number are.</summary>
        public static List<int> Doubles<T>(IList<T> keys)
        {
            var seen = new HashSet<T>();
            var list = new List<int>();
            for (int i = 0; i < keys.Count; i++) if (!seen.Add(keys[i])) list.Add(i);
            return list;
        }

        /// <summary>The village files earlier versions of the mod wrote, as numbers. One that's still exactly as it was may be replaced.</summary>
        private static readonly int[] OldStarters = { 1255860626, 1747525281, 1869008722, 1253175559, 84763739, 1723056004, 1889014592 }; // meadows.village of 0.1.0 to 2.0.0, growing.village of 2.0.0

        public static bool Untouched(string text) => Array.IndexOf(OldStarters, Id((text ?? "").Replace("\r", "").TrimStart('\uFEFF'))) >= 0;

        /// <summary>A name as a number that's the same in every game and every version. Never 0.</summary>
        public static int Id(string name)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in (name ?? "").ToLowerInvariant()) h = (h ^ c) * 16777619;
                return h == 0 ? 1 : (int)h;
            }
        }
    }

    /// <summary>
    /// Waits until a place is really all here: the game sends and makes things over many frames, so what isn't there yet may only
    /// be late. Whole and unchanged for a few seconds counts.
    /// </summary>
    public sealed class SettleWatch
    {
        private readonly double m_for;
        private double m_since = -1;
        private int m_count = -1;

        public SettleWatch(double seconds) { m_for = seconds; }

        public void Reset() { m_since = -1; m_count = -1; }

        public bool Look(bool whole, int count, double now)
        {
            if (!whole) { Reset(); return false; }
            if (count != m_count || m_since < 0 || now < m_since) { m_count = count; m_since = now; }
            return now - m_since >= m_for;
        }
    }
}
