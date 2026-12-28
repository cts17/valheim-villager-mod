using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace Villagers
{
    /// <summary>The Keys tab: every key Villagers has, to see, change or take away.</summary>
    internal partial class CompanionsWindow
    {
        private class KeyLine
        {
            public string Id, Icon, Name, Text, Instead;
            public bool Window;
            public ConfigEntry<KeyboardShortcut> Entry;
        }

        private static List<KeyLine> s_lines;
        private static KeyLine s_listen;

        private static List<KeyLine> Lines => s_lines ?? (s_lines = new List<KeyLine>
        {
            new KeyLine { Id = "wheel", Icon = VillagerIcons.Follow, Name = "Orders wheel", Entry = VillagerConfig.WheelKey,
                Text = "Hold, point, let go. Tap: stays open", Instead = "" },
            new KeyLine { Id = "point", Icon = "SpearFlint|SpearBronze", Name = "Send", Entry = VillagerConfig.PointKey,
                Text = "Look at something, press it\nOn a companion: picks one. On a door: bars villagers", Instead = "" },
            new KeyLine { Id = "call", Icon = "piece:portal_wood|piece:portal", Name = "Call", Entry = VillagerConfig.RecallKey,
                Text = "Followers to you. 3x: even those carrying iron", Instead = "" },
            new KeyLine { Id = "party", Icon = Party.Icon, Name = "Party", Entry = VillagerConfig.FormPartyKey,
                Text = "Marked ones to you. 2x more: home", Instead = "" },
            new KeyLine { Id = "back", Icon = "ui:x_no|Dandelion", Name = "Back", Entry = VillagerConfig.WheelBackKey,
                Text = "Back on the wheel", Instead = "Or right-click" },
            new KeyLine { Id = "mates", Icon = Party.Icon, Name = "Companions", Entry = VillagerConfig.RosterKey, Window = true,
                Text = "This window", Instead = "Or the wolf's head on your pack" },
            new KeyLine { Id = "town", Icon = "piece:" + SettlementBanner.PrefabName + "|piece:piece_banner01", Name = "Settlement", Entry = VillagerConfig.PanelKey, Window = true,
                Text = "Settlement window", Instead = "Or E on the stone" },
            new KeyLine { Id = "close", Icon = "ui:x_no|Dandelion", Name = "Close", Entry = VillagerConfig.CloseWindowsKey, Window = true,
                Text = "Closes our windows, stops a patrol route", Instead = "Or Tab" },
        });

        private static void KeysTab(Page page)
        {
            Tag(page, "all", "All", N(Lines.Count));
            Tag(page, "orders", "Orders", N(Lines.Count(l => !l.Window)));
            Tag(page, "windows", "Windows", N(Lines.Count(l => l.Window)));
            List<KeyLine> shown = Lines.Where(l => Group == "all" || l.Window == (Group == "windows")).ToList();
            KeyLine at = shown.Find(l => l.Id == Pick) ?? shown[0];
            Pick = at.Id;
            bool? last = null;
            foreach (KeyLine x in shown)
            {
                KeyLine l = x;
                if (last != l.Window) page.Mid.Cap(l.Window ? "Windows" : "Orders");
                last = l.Window;
                string key = LeftBehind.KeyText(l.Entry.Value);
                Row r = page.Mid.Row(VillagerIcons.Find(l.Icon), l.Name, "", key.Length > 0 ? key : "None", l == at, () => { StopListening(); Pick = l.Id; });
                r.About = l.Text + (l.Instead.Length > 0 ? "\n" + l.Instead : "");
                if (Clash(l) != null) r.RightColor = KitLook.Bad;
            }
            Parts b = page.Body, f = page.Foot;
            string now = LeftBehind.KeyText(at.Entry.Value);
            bool listening = s_listen == at && KitWindows.Listening;
            b.Head(VillagerIcons.Find(at.Icon), at.Name, now.Length > 0 ? now : "No key");
            KeyLine clash = Clash(at);
            if (clash != null) b.Text(UiKit.Col(KitLook.HexBad, $"Clashes with {clash.Name}"));
            if (listening) b.Text(UiKit.Col(KitLook.HexNeeds, "Press a key. Esc cancels"));
            if (listening) b.More("Shift, Ctrl, Alt work too");
            KeyboardShortcut usual = (KeyboardShortcut)at.Entry.DefaultValue;
            f.Big(listening ? "Press a key" : "Change", () => { if (listening) StopListening(); else { s_listen = at; KitWindows.Listen(true); } });
            if (at.Id != "close") f.Small("None\nNo key", () => at.Entry.Value = new KeyboardShortcut(KeyCode.None), now.Length > 0).Across = 2;
            f.Small($"Back to {LeftBehind.KeyText(usual)}", () => at.Entry.Value = usual, now != LeftBehind.KeyText(usual)).Across = at.Id != "close" ? 2 : 1;
            page.LeftFoot.Small("Reset windows", () => { PanelMover.ResetAll(); Say("Windows reset"); }).Hover = "For windows you dragged";
        }

        private static KeyLine Clash(KeyLine l)
        {
            string k = LeftBehind.KeyText(l.Entry.Value);
            return k.Length == 0 ? null : Lines.Find(x => x != l && LeftBehind.KeyText(x.Entry.Value) == k);
        }

        private static void StopListening()
        {
            s_listen = null;
            if (KitWindows.Listening) KitWindows.Listen(false);
        }

        private static readonly KeyCode[] Held = { KeyCode.LeftShift, KeyCode.RightShift, KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftAlt, KeyCode.RightAlt };
        private static readonly KeyCode[] Never = { KeyCode.None, KeyCode.Mouse0, KeyCode.Mouse1, KeyCode.LeftCommand, KeyCode.RightCommand, KeyCode.LeftWindows, KeyCode.RightWindows, KeyCode.AltGr, KeyCode.CapsLock, KeyCode.Numlock };
        private static KeyCode[] s_codes;

        /// <summary>While waiting for a key: the first one pressed becomes the setting, with the modifiers held.</summary>
        private static void ListenTick()
        {
            if (s_listen == null) return;
            if (!KitWindows.Listening) { s_listen = null; return; } // Esc
            IInputSystem input = UnityInput.Current;
            if (input.GetKeyDown(KeyCode.Escape)) { StopListening(); KitWindows.Changed(); return; }
            if (!input.anyKeyDown) return;
            if (s_codes == null)
                s_codes = ((KeyCode[])Enum.GetValues(typeof(KeyCode))).Distinct().Where(k => k < KeyCode.JoystickButton0 && Array.IndexOf(Held, k) < 0 && Array.IndexOf(Never, k) < 0).ToArray();
            foreach (KeyCode k in s_codes)
            {
                if (!input.GetKeyDown(k)) continue;
                s_listen.Entry.Value = new KeyboardShortcut(k, Held.Where(input.GetKey).ToArray());
                StopListening();
                KitWindows.Changed();
                return;
            }
        }
    }
}
