using System;
using System.IO;

namespace Villagers
{
    /// <summary>
    /// 0.124.4 test: the fight reports and the load tables, also written to BepInEx/VillagersReports.log, which the game
    /// doesn't wipe when it starts (LogOutput.log is). Each game start begins with a dated line; past 5 MB the file is
    /// renamed with the date and a new one begins.
    /// </summary>
    internal static class ReportFile
    {
        private static bool s_started;

        private static string FilePath => Path.Combine(BepInEx.Paths.BepInExRootPath, "VillagersReports.log");

        public static void Append(string text)
        {
            try
            {
                string path = FilePath;
                if (!s_started)
                {
                    s_started = true;
                    if (File.Exists(path) && new FileInfo(path).Length > 5L * 1024 * 1024)
                        File.Move(path, Path.Combine(BepInEx.Paths.BepInExRootPath, "VillagersReports-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log"));
                    File.AppendAllText(path, Environment.NewLine + "===== Game started " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                        + ", Villagers " + Plugin.PluginVersion + " =====" + Environment.NewLine);
                }
                File.AppendAllText(path, "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + text + Environment.NewLine);
            }
            catch (Exception e) { VLog.Once("reportfile", "Villagers: couldn't write VillagersReports.log: " + e.Message); }
        }
    }
}
