using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.118.0: the console commands as buttons, for those who'd rather not type in the F5 console. Opened from the small
    /// tools button on the settlement panel (or ConsolePanelKey). Each button runs the command as typed and shows what it
    /// printed underneath.
    /// </summary>
    internal class CommandsWindow : UiWindow<CommandsWindow>
    {
        private const float W = 900f, H = 700f, Pad = 30f;

        // Name and arguments, what the button says, and the hover text.
        private static readonly string[][] s_rows =
        {
            new[] { "villager_list", "List villagers", "The villagers loaded near you." },
            new[] { "villager_jobs", "Workers' jobs", "One line per working villager near you: their job, what they're doing or waiting for." },
            new[] { "villager_jobs all", "Everyone's jobs", "The same, with followers and waiting villagers too." },
            new[] { "villager_debug", "Debug near me", "Everything about the villagers within 15 m, and what the settlement still needs for newcomers." },
            new[] { "villager_perf 30", "Measure speed (30 s)", "Measures how much time villagers take on this PC for 30 s, then writes a table to the log." },
            new[] { "villager_routes", "Remembered routes", "The routes and trouble spots the settlement you stand in remembers." },
            new[] { "villager_routes clear", "Forget routes", "Forgets the routes this settlement remembers." },
            new[] { "villager_path", "Draw walking ways", "Draws the way each villager within 40 m is walking. Press again to turn it off." },
            new[] { "villager_map", "Draw walking map", "Draws the settlement's walking map within 12 m of you. Press again to turn it off." },
            new[] { "villager_goto", "Send to crosshair", "The villager you look at walks to the spot under your crosshair (close this window first to aim)." },
            new[] { "villager_goto stop", "Stop sending", "Ends Send to crosshair." },
            new[] { "villager_keeploaded on", "Keep running: on", "The settlement you stand in keeps running while nobody is near (on a server with KeepLoadedServer on)." },
            new[] { "villager_keeploaded off", "Keep running: off", "The settlement you stand in stops when nobody is near." },
            new[] { "villager_panels_reset", "Reset panel places", "Puts every Villagers panel you've dragged back in its usual place." },
            new[] { "villager_spawn 1", "Spawn a wanderer", "Spawns a wandering villager in front of you (host or admin)." },
        };

        private Text m_out;
        private int m_from = -1;
        private float m_refreshAt;
        private int m_shownCount = -1;

        public static void Toggle()
        {
            if (IsOpen) { Close(); return; }
            Show("VLG_CommandsWindow", W, H, "commands window", null);
        }

        protected override bool ClosesWithInventory => false;

        protected override void Build()
        {
            Transform t = transform;
            Text title = UiKit.Label(t, "Console commands", Pad, 20f, 600f, 36f, UiKit.SizeTitle);
            title.color = UiKit.Orange;
            Text note = UiKit.Label(t, "The same as typing them in the F5 console. Hover over a button for what it does.", Pad, 56f, 700f, 24f, UiKit.SizeSmall);
            note.color = UiKit.Dim;
            UiKit.Btn(t, "Close", W - Pad - 110f, 22f, 110f, 40f, Close);
            UiKit.Divider(t, Pad, 88f, W - 2f * Pad);

            const int perRow = 3;
            const float bh = 40f, gap = 8f, top = 100f;
            float bw = (W - 2f * Pad - (perRow - 1) * gap) / perRow;
            for (int i = 0; i < s_rows.Length; i++)
            {
                string[] row = s_rows[i];
                float x = Pad + (i % perRow) * (bw + gap), y = top + (i / perRow) * (bh + gap);
                Button b = UiKit.Btn(t, row[1], x, y, bw, bh, () => Run(row[0]), UiKit.SizeSmall);
                UiKit.Hint(b, row[2] + "\n\n" + row[0]);
            }
            float outTop = top + ((s_rows.Length + perRow - 1) / perRow) * (bh + gap) + 6f;
            UiKit.Divider(t, Pad, outTop, W - 2f * Pad);
            Text head = UiKit.Label(t, "What it printed", Pad, outTop + 8f, 400f, 26f, UiKit.SizeHeading);
            head.color = UiKit.Orange;
            UiKit.Inset(t, Pad, outTop + 38f, W - 2f * Pad, H - outTop - 38f - Pad, 0.38f);
            m_out = UiKit.Label(t, "", Pad + 10f, outTop + 44f, W - 2f * Pad - 20f, H - outTop - 50f - Pad, UiKit.SizeSmall - 1);
            m_out.color = UiKit.Beige;
            m_out.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private void Run(string line)
        {
            global::Console con = global::Console.instance;
            m_from = con != null && con.m_chatBuffer != null ? con.m_chatBuffer.Count : -1;
            m_shownCount = -1;
            string[] parts = line.Split(' ');
            string[] args = new string[parts.Length - 1];
            Array.Copy(parts, 1, args, 0, args.Length);
            if (!Plugin.Commands.TryGetValue(parts[0], out Jotunn.Entities.ConsoleCommand cmd))
            {
                m_out.text = $"{line}: no such command.";
                return;
            }
            try
            {
                con?.Print("> " + line);
                cmd.Run(args);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Villagers: {line} failed: {e}");
                m_out.text = $"{line} failed: {e.Message}";
                return;
            }
            m_refreshAt = 0f;
            ShowOutput(line);
        }

        protected override void Tick(Player p)
        {
            // Some commands print later (Measure speed after 30 s), so what came after the press keeps showing.
            if (m_from < 0 || Time.time < m_refreshAt) return;
            m_refreshAt = Time.time + 0.5f;
            ShowOutput(null);
        }

        private void ShowOutput(string line)
        {
            global::Console con = global::Console.instance;
            List<string> buf = con != null ? con.m_chatBuffer : null;
            if (buf == null || m_from < 0)
            {
                if (line != null) m_out.text = $"Ran {line}. Its output is in the F5 console and the log.";
                return;
            }
            if (buf.Count == m_shownCount) return;
            m_shownCount = buf.Count;
            int from = Mathf.Clamp(m_from, 0, buf.Count); // the console drops old lines when it's full
            int start = Mathf.Max(from, buf.Count - 14);
            var lines = new List<string>();
            for (int i = start; i < buf.Count; i++) lines.Add(buf[i]);
            m_out.text = lines.Count == 0 ? "(nothing printed; some commands only write to the log)" : string.Join("\n", lines);
        }
    }
}
