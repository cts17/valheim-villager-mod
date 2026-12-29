using System;
using System.IO;
using BepInEx;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A settings file in BepInEx/config that the server's copy of counts in multiplayer (the hiring and trader files).
    /// Written with the defaults when it's missing, read again within 3 s of an edit (keeping the last good copy on
    /// errors); a player's game asks the server for its copy once per world, and the server sends it to everyone again
    /// when it changes.
    /// </summary>
    internal sealed class ServerFile<T> where T : class
    {
        private readonly string m_file, m_what, m_askRpc, m_textRpc;
        private readonly Func<string> m_defaults;
        private readonly Func<string, string, T> m_parse;
        private readonly Func<T, string> m_textOf, m_summary;
        private readonly Func<string, string> m_upgrade;

        private T m_current, m_fromServer;
        private DateTime m_fileTime = DateTime.MinValue;
        private float m_nextCheck;
        private string m_failed; // why the last read failed, or null
        private bool m_asked;

        /// <summary>Goes up each time a new copy is read, so caches can tell.</summary>
        public int Version { get; private set; }

        /// <param name="what">"hiring", "trader": for the log.</param>
        /// <param name="parse">Reads a copy from its text; the second argument says where it came from, for the log.</param>
        /// <param name="summary">One line about a copy just read, for the log.</param>
        /// <param name="upgrade">A file from an older version as it should be now, or null when it's fine as it is.</param>
        public ServerFile(string file, string what, string askRpc, string textRpc, Func<string> defaults,
            Func<string, string, T> parse, Func<T, string> textOf, Func<T, string> summary, Func<string, string> upgrade = null)
        {
            m_file = file; m_what = what; m_askRpc = askRpc; m_textRpc = textRpc;
            m_defaults = defaults; m_parse = parse; m_textOf = textOf; m_summary = summary; m_upgrade = upgrade;
        }

        public string FilePath => Path.Combine(Paths.ConfigPath, m_file);

        public T Current
        {
            get
            {
                if (m_fromServer != null && !Net.IsServer) return m_fromServer;
                if (m_current == null || Time.realtimeSinceStartup >= m_nextCheck) ReadFile();
                return m_current;
            }
        }

        private void ReadFile()
        {
            m_nextCheck = Time.realtimeSinceStartup + 3f;
            try
            {
                string path = FilePath;
                if (!File.Exists(path))
                {
                    File.WriteAllText(path, m_defaults());
                    Plugin.Log.LogInfo($"Villagers: wrote the default {m_what} file to {path}");
                }
                DateTime t = File.GetLastWriteTimeUtc(path);
                if (m_current != null && t == m_fileTime) return;
                string text = File.ReadAllText(path);
                string newer = m_upgrade?.Invoke(text);
                if (newer != null)
                {
                    SaveUpgrade(path, newer);
                    text = newer;
                    t = File.GetLastWriteTimeUtc(path);
                }
                T c = m_parse(text, $"the {m_what} file");
                bool changed = m_current != null;
                m_current = c;
                m_fileTime = t; // only once it's read: a file still held by the editor or an upload is tried again in 3 s
                m_failed = null;
                Version++;
                Plugin.Log.LogInfo($"Villagers: read {m_file}: {m_summary(c)}");
                if (changed && Net.IsServer) SendToAll();
            }
            catch (Exception e)
            {
                if (m_failed != e.Message) Plugin.Log.LogWarning($"Villagers: couldn't read {m_file}, trying again: {e.Message}"); // said once, not every 3 s
                m_failed = e.Message;
                if (m_current == null) { m_current = m_parse(m_defaults(), "the built-in defaults"); Version++; }
            }
        }

        /// <summary>The older file is kept beside it (once). When the folder can't be written to, the new text still counts in play.</summary>
        private void SaveUpgrade(string path, string text)
        {
            try
            {
                string old = Path.ChangeExtension(path, ".old" + Path.GetExtension(path));
                if (!File.Exists(old)) File.Copy(path, old);
                File.WriteAllText(path, text);
                Plugin.Log.LogInfo($"Villagers: brought {m_file} up to date. The one from before is {Path.GetFileName(old)}");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't save the newer {m_file}, using it for now: {e.Message}"); }
        }

        public void Register()
        {
            ZRoutedRpc.instance.Register(m_askRpc, RPC_Ask);
            ZRoutedRpc.instance.Register<string>(m_textRpc, RPC_Text);
        }

        /// <summary>From Plugin.Update on the server: reads the file again when it changes (and sends it to everyone).</summary>
        public void ServerTick()
        {
            if (m_current == null || Time.realtimeSinceStartup >= m_nextCheck) ReadFile();
        }

        /// <summary>From Plugin.Update: a player's game asks the server for its copy once per world.</summary>
        public void Tick()
        {
            if (m_asked || ZNet.instance == null || ZRoutedRpc.instance == null || Net.IsServer || Player.m_localPlayer == null) return;
            long server = Net.ServerUid;
            if (server == 0L) return;
            m_asked = true;
            ZRoutedRpc.instance.InvokeRoutedRPC(server, m_askRpc);
        }

        private void RPC_Ask(long sender)
        {
            if (!Net.IsServer) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, m_textRpc, m_textOf(Current));
        }

        private void SendToAll()
        {
            if (ZRoutedRpc.instance == null || m_current == null) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, m_textRpc, m_textOf(m_current));
        }

        private void RPC_Text(long sender, string text)
        {
            if (Net.IsServer || sender != Net.ServerUid || string.IsNullOrEmpty(text)) return;
            m_fromServer = m_parse(text, $"the server's {m_what} file");
            Version++;
            Plugin.Log.LogInfo($"Villagers: using the server's {m_what} file");
        }

        /// <summary>Leaving a world.</summary>
        public void ResetWorld()
        {
            m_fromServer = null;
            m_asked = false;
            Version++;
        }
    }

    /// <summary>
    /// The small part of YAML the settings files use: "key: value" lines, nested by indenting, # for comments. There's
    /// no YAML library in the game, so this is our own short reader; "- item" list lines and {braces} aren't understood
    /// (the log says which line it skipped).
    /// </summary>
    internal static class YamlLines
    {
        public delegate void Take(int indent, string key, string value, int line);

        /// <param name="tag">For the log's once-only keys ("hiring", "traders").</param>
        /// <param name="hint">Added to the note about a line that can't be read.</param>
        public static void Read(string text, string where, string tag, string hint, Take take)
        {
            string[] lines = (text ?? "").Replace("\r", "").Split('\n');
            for (int n = 0; n < lines.Length; n++)
            {
                string raw = lines[n].Replace("\t", "  ");
                int hash = YamlText.CommentAt(raw);
                if (hash >= 0) raw = raw.Substring(0, hash);
                if (raw.Trim().Length == 0) continue;
                int indent = raw.Length - raw.TrimStart(' ').Length;
                string body = raw.Trim();
                int colon = body.IndexOf(':');
                if (colon <= 0 || body.StartsWith("-") || body.StartsWith("{"))
                {
                    VLog.Once($"{tag}-line-{n}", $"{where}, line {n + 1}: can't read '{body}'{hint}");
                    continue;
                }
                try { take(indent, YamlText.Unquote(body.Substring(0, colon)), YamlText.Unquote(body.Substring(colon + 1)), n + 1); }
                catch (Exception e) { VLog.Once($"{tag}-line-{n}", $"{where}, line {n + 1}: {e.Message}"); }
            }
        }

        public static bool Bool(string v, bool fallback)
        {
            switch (v.ToLowerInvariant())
            {
                case "true": case "yes": case "on": case "1": return true;
                case "false": case "no": case "off": case "0": return false;
                default: return fallback;
            }
        }
    }
}
