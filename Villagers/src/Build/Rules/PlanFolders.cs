using System;
using System.Collections.Generic;
using System.Linq;

namespace Villagers
{
    /// <summary>A building file as it's found, before it's read.</summary>
    internal struct PlanFound
    {
        public string Path, Name;
        /// <summary>The path from the folder that was looked in, that one's own name included: what its folders say of it.</summary>
        public string Within;
        public long Length;
        /// <summary>It came with the mod.</summary>
        public bool Shipped;
    }

    /// <summary>
    /// Where the blueprints that come with the mod are, and which of all files found to show.
    /// A mod manager puts the zip's "plugins" folder into BepInEx/plugins/Team-Villagers as it is, so Blueprints with its folders
    /// stands beside Villagers.dll. Any other folder of a zip it empties: then the files lie loose beside the dll. Both are read.
    /// </summary>
    internal static class PlanFolders
    {
        public const string Blueprints = "Blueprints";

        private static string Flat(string p) => (p ?? "").Replace('\\', '/').TrimEnd('/');

        /// <summary>The folder of a file, or "".</summary>
        public static string Of(string file) { string f = Flat(file); int at = f.LastIndexOf('/'); return at > 0 ? f.Substring(0, at) : ""; }

        /// <summary>Loose files beside the dll are the mod's own only when it has a folder to itself, not when it lies among every other mod's.</summary>
        public static bool LooseToo(string dllFolder, string pluginsFolder) =>
            Flat(dllFolder).Length > 0 && !string.Equals(Flat(dllFolder), Flat(pluginsFolder), StringComparison.OrdinalIgnoreCase);

        /// <summary>What lies above the folder that was looked in says nothing of a file: a profile may well be called Farm.</summary>
        public static string Within(string root, string file)
        {
            string above = Of(root), f = Flat(file);
            return above.Length > 0 && f.StartsWith(above + "/", StringComparison.OrdinalIgnoreCase) ? f.Substring(above.Length + 1) : f;
        }

        /// <summary>
        /// The same file in two folders is shown once. One that came with the mod gives way to any of the player's with its
        /// name, so a copy they changed stays theirs whatever an update brings.
        /// </summary>
        public static List<PlanFound> Shown(IList<PlanFound> found)
        {
            var list = new List<PlanFound>();
            var same = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (PlanFound f in found.Where(x => !x.Shipped))
                if (same.Add(f.Name + "|" + f.Length)) { list.Add(f); names.Add(f.Name); }
            foreach (PlanFound f in found.Where(x => x.Shipped))
                if (names.Add(f.Name)) list.Add(f);
            return list;
        }
    }
}
