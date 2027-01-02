using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Jotunn.Entities;
using Jotunn.Managers;

namespace NpcVillages
{
    /// <summary>
    /// The files villages are made from, in BepInEx/config/NpcVillages: a .village file for each kind, and the buildings in
    /// blueprints/. The mod writes its own there when they're missing and never over one that's there. In a game with others only
    /// the server's files count: it sends them to everyone who joins, so every game builds the same thing.
    /// </summary>
    internal static class VillageFiles
    {
        private const string Starters = "NpcVillages.starters.";

        public static readonly Dictionary<string, VillageDef> Kinds = new Dictionary<string, VillageDef>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Blueprint> s_buildings = new Dictionary<string, Blueprint>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> s_texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // "x.village" or "x.blueprint"
        private static CustomRPC s_rpc;
        private static bool s_world;

        /// <summary>This world's files are here: the server's own, or what it sent.</summary>
        public static bool Ready { get; private set; }
        /// <summary>Goes up when they're read again.</summary>
        public static int Version { get; private set; }

        public static string Folder => Path.Combine(BepInEx.Paths.ConfigPath, "NpcVillages");
        public static string BuildingFolder => Path.Combine(Folder, "blueprints");

        public static void Start()
        {
            s_rpc = NetworkManager.Instance.AddRPC("NPCV_Files", Nothing, Receive);
            SynchronizationManager.Instance.AddInitialSynchronization(s_rpc, Pack);
            WriteStarters();
            ReadFolder(); // for the places in new worlds; read again when a world starts
        }

        /// <summary>Starting and leaving a world.</summary>
        public static void Tick()
        {
            bool world = ZNet.instance != null;
            if (world == s_world) return;
            s_world = world;
            Ready = false;
            World.Reset();
            Deliveries.Reset();
            if (!world) { VillageWindow.Close(); return; }
            if (World.IsServer) Reload();
        }

        /// <summary>Reads the files again; on a server everyone gets them. False on a game that isn't the server.</summary>
        public static bool Reload()
        {
            if (!World.IsServer) return false;
            WriteStarters();
            ReadFolder();
            Ready = true;
            if (ZNet.instance.GetPeers().Count > 0) s_rpc.SendPackage(ZNet.instance.GetPeers(), Pack());
            return true;
        }

        public static VillageDef Kind(string kind) => Kinds.TryGetValue(kind ?? "", out VillageDef d) ? d : null;

        /// <summary>A building by its file's name, without .blueprint. Null when there's no such file, or nothing in it.</summary>
        public static Blueprint Building(string name)
        {
            if (s_buildings.TryGetValue(name, out Blueprint b)) return b;
            if (HouseLines.Is(name)) return s_buildings[name] = HouseLines.Draw(name); // no file: every game draws the same one
            if (s_texts.TryGetValue(name + ".blueprint", out string text))
            {
                b = Blueprint.Read(text);
                foreach (string p in b.Problems) Plugin.Log.LogWarning($"{name}.blueprint: {p}");
                if (b.Parts.Count == 0) { Plugin.Log.LogWarning($"{name}.blueprint: no pieces in it"); b = null; }
            }
            else Plugin.Log.LogWarning($"There's no {name}.blueprint: that building is left out until there is");
            return s_buildings[name] = b;
        }

        private static void WriteStarters()
        {
            Directory.CreateDirectory(BuildingFolder);
            var asm = typeof(VillageFiles).Assembly;
            foreach (string res in asm.GetManifestResourceNames().Where(r => r.StartsWith(Starters, StringComparison.Ordinal)))
            {
                string file = res.Substring(Starters.Length);
                string path = Path.Combine(file.EndsWith(".blueprint", StringComparison.Ordinal) ? BuildingFolder : Folder, file);
                // one that somebody changed is never touched; one that's still just as an earlier version wrote it is brought up to date
                if (File.Exists(path) && !(file.EndsWith(".village", StringComparison.Ordinal) && PartRules.Untouched(File.ReadAllText(path)))) continue;
                using (Stream from = asm.GetManifestResourceStream(res))
                using (FileStream to = File.Create(path)) from.CopyTo(to);
            }
        }

        private static void ReadFolder()
        {
            var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string f in Directory.GetFiles(Folder, "*.village").Concat(Directory.GetFiles(BuildingFolder, "*.blueprint")))
            {
                try { texts[Path.GetFileName(f)] = File.ReadAllText(f); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Plugin.Log.LogWarning($"Can't read {f}: {e.Message}"); }
            }
            Take(texts, ModConfig.AmountFactor.Value, ModConfig.WaitFactor.Value);
        }

        private static float s_amounts = 1f, s_wait = 1f;

        private static void Take(Dictionary<string, string> texts, float amounts, float wait)
        {
            s_amounts = amounts;
            s_wait = wait;
            s_texts.Clear();
            s_buildings.Clear();
            Kinds.Clear();
            foreach (KeyValuePair<string, string> t in texts) s_texts[t.Key] = t.Value;
            foreach (KeyValuePair<string, string> t in texts.Where(t => t.Key.EndsWith(".village", StringComparison.OrdinalIgnoreCase)))
            {
                string kind = Path.GetFileNameWithoutExtension(t.Key);
                VillageDef d = VillageDef.Read(kind, t.Value);
                foreach (string p in d.Problems) Plugin.Log.LogWarning($"{t.Key}: {p}");
                if (!d.Valid) continue;
                d.Find(texts.Keys.Where(x => x.EndsWith(".blueprint", StringComparison.OrdinalIgnoreCase)).Select(x => x.Substring(0, x.Length - 10)));
                d.Scale(amounts);
                d.Days *= wait;
                foreach (BuildingDef b in d.Buildings) b.Days *= wait;
                foreach (string p in d.Measure(name => Building(name)?.Reach)) Plugin.Log.LogWarning($"{t.Key}: {p}");
                Kinds[kind] = d;
            }
            Version++;
        }

        /// <summary>Writes a plot into a kind's file (null: takes it out) and reads everything again. What went wrong, or null.</summary>
        public static string SetPlot(string kind, string name, PlotDef plot)
        {
            string path = Path.Combine(Folder, kind + ".village");
            if (!File.Exists(path)) return $"There's no {kind}.village in {Folder}.";
            try
            {
                string text = File.ReadAllText(path), now = PlotRules.Set(text, name, plot);
                // never a file that's half written: first beside it, then in its place
                File.WriteAllText(path + ".new", now);
                File.Copy(path + ".new", path, true);
                File.Delete(path + ".new");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return $"Can't write {path}: {e.Message}"; }
            Reload();
            return null;
        }

        /// <summary>What's wrong with the sizes of a kind's building files, in words.</summary>
        public static List<string> Measured(VillageDef d) => d.Measure(name => Building(name)?.Reach);

        // ---- to those who join ----

        private static ZPackage Pack()
        {
            var pkg = new ZPackage();
            // only the buildings a village asks for: the folder may hold more
            var used = new HashSet<string>(Kinds.Values.SelectMany(k => k.AllFiles).Select(f => f + ".blueprint"), StringComparer.OrdinalIgnoreCase);
            List<KeyValuePair<string, string>> send = s_texts.Where(t => t.Key.EndsWith(".village", StringComparison.OrdinalIgnoreCase) || used.Contains(t.Key)).ToList();
            pkg.Write(s_amounts);
            pkg.Write(s_wait);
            pkg.Write(send.Count);
            foreach (KeyValuePair<string, string> t in send) { pkg.Write(t.Key); pkg.Write(t.Value); }
            return pkg;
        }

        private static IEnumerator Receive(long sender, ZPackage pkg)
        {
            if (World.IsServer) yield break;
            Tick(); // it could be the first thing to come in from this world
            var texts = new Dictionary<string, string>();
            float amounts = pkg.ReadSingle(), wait = pkg.ReadSingle();
            for (int i = pkg.ReadInt(); i > 0; i--) { string name = pkg.ReadString(); texts[name] = pkg.ReadString(); }
            Take(texts, amounts, wait);
            Ready = true;
        }

        private static IEnumerator Nothing(long sender, ZPackage pkg) { yield break; }
    }
}
