using System;
using System.Collections.Generic;

namespace Villagers
{
    /// <summary>What an Apothecary's walk round the settlement is worth telling. No game is in here, so the tests can run it.</summary>
    internal static class ScoutRules
    {
        public const int Danger = 0, Ore = 1, Plant = 2;
        /// <summary>Things of one kind this close together (m) get one mark on the map.</summary>
        public const float Patch = 25f;
        private const int Memory = 200;

        public struct Find
        {
            public int Kind, Count;
            public string Name;
            public float X, Y, Z;
        }

        private static bool Near(in Find a, float x, float z, float within)
        {
            float dx = a.X - x, dz = a.Z - z;
            return dx * dx + dz * dz <= within * within;
        }

        /// <summary>Adds something seen: to the patch of its kind it grows or lies in, or as a new one.</summary>
        public static void Add(List<Find> seen, int kind, string name, float x, float y, float z)
        {
            for (int i = 0; i < seen.Count; i++)
            {
                Find f = seen[i];
                if (f.Kind != kind || f.Name != name || !Near(f, x, z, Patch)) continue;
                f.Count++;
                seen[i] = f;
                return;
            }
            seen.Add(new Find { Kind = kind, Name = name, Count = 1, X = x, Y = y, Z = z });
        }

        /// <summary>A single bush isn't worth a mark, a lone wolf isn't a den.</summary>
        public static bool Worth(in Find f) => f.Kind == Ore || f.Count >= 3;

        /// <summary>Everything worth a mark, dangers first, then ore, then the biggest patches.</summary>
        public static List<Find> Best(List<Find> seen)
        {
            var l = seen.FindAll(f => Worth(f));
            l.Sort((a, b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : a.Count != b.Count ? b.Count.CompareTo(a.Count) : string.CompareOrdinal(a.Name, b.Name));
            return l;
        }

        /// <summary>Which way to walk on this day, in degrees: each day well away from the days before, and not the same everywhere.</summary>
        public static float Heading(int day, int place) => (float)((Math.Abs((double)day) * 137.508 + Math.Abs((double)place % 360)) % 360.0);

        // ---------- what a player has been shown already ----------

        /// <summary>A mark the player has had before, even one they've taken off the map since.</summary>
        public static bool Shown(string book, in Find f)
        {
            foreach (string part in (book ?? "").Split('|'))
            {
                string[] p = part.Split(';');
                if (p.Length == 3 && p[0] == f.Name && int.TryParse(p[1], out int x) && int.TryParse(p[2], out int z) && Near(f, x, z, Patch)) return true;
            }
            return false;
        }

        /// <summary>The book with this one written in. The oldest drop off the front.</summary>
        public static string Show(string book, in Find f)
        {
            var l = new List<string>((book ?? "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)) { $"{f.Name};{(int)Math.Round(f.X)};{(int)Math.Round(f.Z)}" };
            if (l.Count > Memory) l.RemoveRange(0, l.Count - Memory);
            return string.Join("|", l.ToArray());
        }
    }
}
