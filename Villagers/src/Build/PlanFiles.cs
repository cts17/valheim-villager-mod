using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using BepInEx;
using UnityEngine;

namespace Villagers
{
    /// <summary>A building file on this PC, as the list shows it. Its pieces' places are only read when it's picked.</summary>
    internal sealed class PlanFile
    {
        public string Path, Within, File, Name = "", Creator = "", Description = "", Category = "";
        public long Stamp;
        public int Total;
        public float Width, Depth, Height;
        public Dictionary<string, int> Pieces = new Dictionary<string, int>();
        /// <summary>A building sign's kind by number, or PlanTypes.Other.</summary>
        public int Type = PlanTypes.Other;
        /// <summary>It came with the mod.</summary>
        public bool Shipped;
        public string Id => Path;
    }

    /// <summary>
    /// The building files on this PC, from Villagers' own folder, the profile's Blueprints folder, the folders PlanBuild is set to
    /// and the game's own, and those that come with the mod (PlanFolders). They're read on a thread of their own, so a few hundred of them don't hold up the game; files that
    /// haven't changed aren't read again. Only who places a building needs its file: the others get it with the sign or board.
    /// </summary>
    internal static class PlanFiles
    {
        private static readonly object s_lock = new object();
        private static List<PlanFile> s_files = new List<PlanFile>(), s_fresh;
        private static Dictionary<string, int> s_choices;
        private static volatile bool s_busy;
        private static int s_read, s_toRead;
        private static float s_lookedAt = -1000f;
        private static string s_problem = "";

        public static string OwnFolder => System.IO.Path.Combine(Paths.ConfigPath, "Villagers", "Blueprints");
        private static string ChoicesPath => System.IO.Path.Combine(Paths.ConfigPath, "Villagers", "blueprint-kinds.txt");

        /// <summary>"Reading 120 of 355", or "".</summary>
        public static string Busy => s_busy ? s_toRead > 0 ? $"Reading {s_read} of {s_toRead}" : "Looking for files" : "";

        /// <summary>What's found so far, by name. Looks again by itself when the last look was a while ago.</summary>
        public static List<PlanFile> All
        {
            get
            {
                List<PlanFile> fresh = null;
                lock (s_lock) { if (s_fresh != null) { fresh = s_fresh; s_fresh = null; } }
                if (fresh != null)
                {
                    bool more = fresh.Count != s_files.Count;
                    s_files = fresh;
                    Sort();
                    if (s_problem.Length > 0) Plugin.Log.LogWarning("Villagers: blueprints: " + s_problem);
                    if (more) Plugin.Log.LogInfo($"Villagers: {s_files.Count} blueprints found, {s_files.Count(f => f.Shipped)} of them come with the mod");
                }
                if (!s_busy && Time.realtimeSinceStartup - s_lookedAt > 60f) Look();
                return s_files;
            }
        }

        // ---------- where they are ----------

        private static IEnumerable<string> Folders()
        {
            yield return OwnFolder;
            string profile = null;
            try { profile = Directory.GetParent(Paths.BepInExRootPath)?.FullName; } catch { }
            if (profile != null) yield return System.IO.Path.Combine(profile, "Blueprints");
            yield return System.IO.Path.Combine(Paths.GameRootPath, "Blueprints");
            yield return System.IO.Path.Combine(Paths.ConfigPath, "PlanBuild", "blueprints");
            foreach (string f in PlanBuild()) yield return f;
            foreach (string f in (VillagerConfig.BlueprintFolders.Value ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) yield return Full(f.Trim());
        }

        /// <summary>The folder Villagers.dll is in, or "".</summary>
        private static string ModFolder()
        {
            try { return PlanFolders.Of(Plugin.Instance.Info.Location); }
            catch { return ""; }
        }

        private static string Full(string f)
        {
            try { return System.IO.Path.IsPathRooted(f) ? f : System.IO.Path.GetFullPath(System.IO.Path.Combine(Paths.GameRootPath, f)); }
            catch { return ""; }
        }

        /// <summary>The folders PlanBuild looks in and saves to, from its own settings.</summary>
        private static IEnumerable<string> PlanBuild()
        {
            var found = new List<string>();
            try
            {
                string cfg = System.IO.Path.Combine(Paths.ConfigPath, "marcopogo.PlanBuild.cfg");
                if (File.Exists(cfg))
                    foreach (string line in File.ReadAllLines(cfg))
                    {
                        int eq = line.IndexOf('=');
                        if (eq <= 0 || line[0] == '#') continue;
                        string key = line.Substring(0, eq).Trim();
                        if (key.Equals("Search directory", StringComparison.OrdinalIgnoreCase) || key.Equals("Save directory", StringComparison.OrdinalIgnoreCase)) found.Add(Full(line.Substring(eq + 1).Trim()));
                    }
            }
            catch (Exception e) { VLog.Once("planbuild-cfg", "Villagers: couldn't read PlanBuild's settings: " + e.Message); }
            return found;
        }

        // the game's own folders, when someone has the whole game folder searched
        private static readonly string[] s_skip = { "valheim_Data", "valheim_server_Data", "MonoBleedingEdge", "BepInEx", "doorstop_libs", "unstripped_corlib", "dotnet", "plugins", "cache", ".git" };

        private static void Gather(string folder, int deep, string root, bool shipped, Dictionary<string, PlanFound> into)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder) || into.Count > 5000) return;
            try
            {
                foreach (string f in Directory.GetFiles(folder))
                {
                    string ext = System.IO.Path.GetExtension(f).ToLowerInvariant();
                    if (ext == ".blueprint" || ext == ".vbuild") {
                        string path = System.IO.Path.GetFullPath(f);
                        if (!into.ContainsKey(path) || shipped) into[path] = new PlanFound { Path = path, Name = System.IO.Path.GetFileName(f), Within = PlanFolders.Within(root, f), Length = new FileInfo(f).Length, Shipped = shipped };
                    }
                }
                if (deep <= 0) return;
                foreach (string d in Directory.GetDirectories(folder))
                    if (!s_skip.Contains(System.IO.Path.GetFileName(d), StringComparer.OrdinalIgnoreCase)) Gather(d, deep - 1, root, shipped, into);
            }
            catch (Exception e) { s_problem = $"couldn't look in {folder}: {e.Message}"; }
        }

        // ---------- reading ----------

        public static void Look()
        {
            if (s_busy) return;
            s_busy = true;
            s_lookedAt = Time.realtimeSinceStartup;
            s_read = s_toRead = 0;
            s_problem = "";
            try { Directory.CreateDirectory(OwnFolder); } catch { }
            string mod = ModFolder(), plugins = Paths.PluginPath;
            List<string> folders = Folders().Where(f => !string.IsNullOrEmpty(f)).Distinct().ToList();
            Dictionary<string, PlanFile> known = s_files.ToDictionary(f => f.Path, f => f);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var found = new Dictionary<string, PlanFound>();
                    foreach (string f in folders) Gather(f, 5, f, false, found);
                    if (mod.Length > 0)
                    {
                        string own = mod + "/" + PlanFolders.Blueprints;
                        Gather(own, 5, own, true, found);
                        if (PlanFolders.LooseToo(mod, plugins)) Gather(mod, 0, mod, true, found);
                    }
                    List<PlanFound> shown = PlanFolders.Shown(found.Values.ToList());
                    s_toRead = shown.Count;
                    var list = new List<PlanFile>();
                    foreach (PlanFound f in shown)
                    {
                        s_read++;
                        try
                        {
                            long stamp = File.GetLastWriteTimeUtc(f.Path).Ticks ^ f.Length;
                            if (!known.TryGetValue(f.Path, out PlanFile p) || p.Stamp != stamp || p.Within != f.Within || p.Shipped != f.Shipped) p = Head(f, stamp);
                            if (p.Total > 0) list.Add(p);
                        }
                        catch (Exception e) { s_problem = $"couldn't read {f.Path}: {e.Message}"; }
                    }
                    lock (s_lock) s_fresh = list;
                }
                catch (Exception e) { s_problem = e.Message; }
                finally { s_busy = false; }
            });
        }

        private static PlanFile Head(PlanFound f, long stamp)
        {
            string path = f.Path;
            BuildPlan b = PlanText.Read(File.ReadAllText(path), path.EndsWith(".vbuild", StringComparison.OrdinalIgnoreCase));
            string file = System.IO.Path.GetFileName(path);
            return new PlanFile
            {
                Path = path, Within = f.Within, Shipped = f.Shipped, File = file, Stamp = stamp, Total = b.Total, Creator = b.Creator, Description = b.Description, Category = b.Category,
                Name = (b.Name.Length > 0 ? b.Name : System.IO.Path.GetFileNameWithoutExtension(path)).Replace('_', ' ').Trim(),
                Width = b.Width, Depth = b.Depth, Height = b.Height, Pieces = PlanText.Count(b.Parts),
            };
        }

        /// <summary>The whole building, read now. Null with a line in the log when that fails.</summary>
        public static BuildPlan Load(PlanFile f)
        {
            try
            {
                BuildPlan b = PlanText.Read(File.ReadAllText(f.Path), f.Path.EndsWith(".vbuild", StringComparison.OrdinalIgnoreCase));
                return b.Parts.Count > 0 ? b : null;
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't read {f.Path}: {e.Message}"); return null; }
        }

        // ---------- which kind each is ----------

        private static Dictionary<string, int> Choices
        {
            get
            {
                if (s_choices != null) return s_choices;
                try { s_choices = PlanTypes.ReadChoices(File.Exists(ChoicesPath) ? File.ReadAllText(ChoicesPath) : ""); }
                catch (Exception e) { Plugin.Log.LogWarning("Villagers: couldn't read blueprint-kinds.txt: " + e.Message); s_choices = PlanTypes.ReadChoices(""); }
                return s_choices;
            }
        }

        private static void Sort()
        {
            foreach (PlanFile f in s_files)
                f.Type = PlanTypes.Guess(Choices.TryGetValue(f.File, out int c) ? c : -1, f.Within, f.Name, f.Category, f.Description, f.Pieces);
            // a building's other versions (furnished, or the shell) are of its kind too
            foreach (IGrouping<string, PlanFile> g in s_files.GroupBy(f => PlanTypes.Base(f.Name)))
            {
                PlanFile sure = g.FirstOrDefault(f => f.Type != PlanTypes.Other);
                if (sure != null) foreach (PlanFile f in g) if (f.Type == PlanTypes.Other && !Choices.ContainsKey(f.File)) f.Type = sure.Type;
            }
            s_files = s_files.OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static void Choose(PlanFile f, int type)
        {
            Choices[f.File] = type;
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ChoicesPath));
                File.WriteAllText(ChoicesPath, PlanTypes.WriteChoices(Choices));
            }
            catch (Exception e) { Plugin.Log.LogWarning("Villagers: couldn't save blueprint-kinds.txt: " + e.Message); }
            Sort();
        }

        public static string KindName(int type) => type >= 0 && type < RoleSign.RoleTotal ? RoleSign.RoleName((RoleSign.Role)type) : "Other";
        public static Sprite KindIcon(int type) => type >= 0 && type < RoleSign.RoleTotal ? VillagerIcons.Building((RoleSign.Role)type) : VillagerIcons.Find("piece:wood_wall_roof|piece:woodwall|Wood");
    }
}
