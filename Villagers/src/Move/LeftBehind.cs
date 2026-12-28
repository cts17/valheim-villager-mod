using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Companions who were left behind: a yellow message says who and why, and a pin on the map stays where they were last
    /// seen until they're with you again. Your game goes by the server's list of your villagers (Roster), and by its own
    /// eyes for the ones it has loaded.
    ///
    /// Left behind is following you and far off, or stopped at a portal by something it won't take (K_Held). One told to
    /// wait or work isn't. Pressing the summon key three times within 5 seconds brings them whatever they carry: what a
    /// portal won't take is dropped where they stood.
    /// </summary>
    internal static class LeftBehind
    {
        /// <summary>1 on a villager stopped at a portal by what it carries, for as long as it waits there.</summary>
        internal static readonly int K_Held = "vlg_held_back".GetStableHashCode();
        internal const string HeldRpc = "VLG_HeldBack";
        internal const string Down = "down"; // why, for one knocked out (else the item's own word, or "")

        private static readonly LeftWatch<ZDOID> s_watch = new LeftWatch<ZDOID>();
        private static float s_next;

        internal static void ResetWorld() { s_watch.Clear(); s_next = 0f; }

        internal static bool IsHeld(ZDO z) => z != null && z.GetInt(K_Held, 0) == 1 && z.GetInt(Villager.K_Mode, 0) == (int)Villager.Mode.Wait;

        /// <summary>This far away on the map, they'd be skipping a portal: its rule about ore and the like counts.</summary>
        internal static bool PortalRule(Vector3 from, Vector3 to) =>
            Geo.FlatDist(from, to) > VillagerConfig.CatchUpMaxDistance.Value && VillagerConfig.FollowersObeyPortalRules.Value && !Travel.PortalsTakeEverything();

        private static float Near => Mathf.Max(60f, VillagerConfig.CatchUpDistance.Value + 10f);

        /// <summary>Following you (or held at a portal) and not with you.</summary>
        internal static bool Behind(Roster.Entry e, Player p)
        {
            if (e == null || p == null || e.Fallen) return false;
            Villager v = Net.Find<Villager>(e.Id);
            bool here = v != null && v.IsValid;
            bool with = here ? v.CurrentMode == Villager.Mode.Follow || IsHeld(v.Zdo) : e.Mode == (int)Villager.Mode.Follow || e.Held;
            if (!with) return false;
            Vector3 at = here ? v.transform.position : e.Pos, me = p.transform.position;
            if (Vector3.Distance(at, me) <= Near) return false;
            SettlementBanner town = VillagerConfig.TownVisits.Value ? SettlementBanner.FindCovering(me) : null; // about town: with you
            return !Villager.InTownArea(town, at, 15f);
        }

        /// <summary>Every frame on your own game: someone seems to be missing, so the list is asked for sooner.</summary>
        public static void Tick(Player p)
        {
            if (Time.time < s_next) return;
            s_next = Time.time + 1f;
            if (p == null || p.IsTeleporting()) return;
            foreach (Roster.Entry e in Roster.List)
                if (!s_watch.Knows(e.Id) && Behind(e, p)) { Roster.AskSoon(3f); return; }
        }

        /// <summary>The list has just come in.</summary>
        internal static void Listed()
        {
            Player p = Player.m_localPlayer;
            if (p == null || p.IsTeleporting()) return;
            var left = new List<Roster.Entry>();
            foreach (Roster.Entry e in Roster.List)
                if (s_watch.Look(e.Id, Behind(e, p), Time.time)) left.Add(e);
            if (left.Count > 0) Say(p, left.Select(e => e.Name).ToList(), left.Select(e => e.Why).ToList());
        }

        /// <summary>Stopped at a portal: said as you arrive, so it isn't lost behind the loading screen.</summary>
        internal static void AtPortal(Player p, List<ZDOID> ids, List<string> names, List<string> items)
        {
            foreach (ZDOID id in ids) s_watch.Told(id);
            Say(p, names, items);
            Roster.AskSoon(2f); // for the pin
        }

        private static void Say(Player p, List<string> names, List<string> why)
        {
            var parts = new List<string>();
            bool come = false, items = false;
            for (int i = 0; i < names.Count; i++)
            {
                string w = why[i] ?? "";
                parts.Add($"Left behind: {names[i]}" + (w == Down ? " (down)" : w.Length > 0 ? $" ({w})" : ""));
                come |= w != Down;
                items |= w.Length > 0 && w != Down;
            }
            string text = string.Join("\n", parts);
            if (come) text += $"\n3x {KeyName} brings them" + (items ? ". Drops their ore" : "");
            p.Message(MessageHud.MessageType.Center, Yellow(text));
            if (come) Hugin.Tip(Hugin.LeftBehind);
        }

        internal static string Yellow(string text) => "<color=yellow>" + text + "</color>";

        /// <summary>The summon key as it's written on the keyboard: "Shift+'".</summary>
        internal static string KeyName => KeyText(VillagerConfig.RecallKey.Value);

        /// <summary>A key as it's written on the keyboard, "" for none.</summary>
        internal static string KeyText(BepInEx.Configuration.KeyboardShortcut k) =>
            k.MainKey == KeyCode.None ? "" : string.Join("+", k.Modifiers.Concat(new[] { k.MainKey }).Select(One).ToArray());

        private static string One(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.LeftShift: case KeyCode.RightShift: return "Shift";
                case KeyCode.LeftControl: case KeyCode.RightControl: return "Ctrl";
                case KeyCode.LeftAlt: case KeyCode.RightAlt: return "Alt";
                case KeyCode.Quote: return "'";
                case KeyCode.Escape: return "Esc";
                case KeyCode.Return: return "Enter";
                case KeyCode.BackQuote: return "`";
                case KeyCode.Comma: return ",";
                case KeyCode.Period: return ".";
                case KeyCode.Slash: return "/";
                case KeyCode.Semicolon: return ";";
                case KeyCode.LeftBracket: return "[";
                case KeyCode.RightBracket: return "]";
                case KeyCode.Mouse2: return "Middle click";
                case KeyCode.Mouse3: return "Mouse 4";
                case KeyCode.Mouse4: return "Mouse 5";
                default:
                    string s = k.ToString();
                    return s.StartsWith("Alpha", System.StringComparison.Ordinal) ? s.Substring(5) : s;
            }
        }

        // ---------- dropping what a portal won't take ----------

        /// <summary>
        /// Drops everything a portal won't take where they stand, and returns what it was ("20 $item_copperore", in the game's
        /// words) or "" for nothing. Works on one this game runs, and on one nobody has loaded (v null).
        /// </summary>
        internal static string Drop(ZDO z, Villager v)
        {
            Vector3 at = v != null ? v.transform.position : z.GetPosition();
            var fell = new Dictionary<string, int>();
            if (v != null && v.PackReady)
            {
                DropFrom(v.Pack, v.m_humanoid, at, fell);
                if (v.m_humanoid != null && v.m_humanoid.GetInventory() != v.Pack) DropFrom(v.m_humanoid.GetInventory(), v.m_humanoid, at, fell);
            }
            else
            {
                ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(z, Villager.K_Pack));
                byte[] items = pack != null && !VillagerPack.HeldOpen(pack) ? pack.GetByteArray(ZDOVars.s_items, null) : null;
                if (items == null || items.Length == 0) return "";
                var inv = new Inventory("Pack", null, GearSlots.Width, GearSlots.Height);
                inv.Load(new ZPackage(items));
                // every item in it must be known here, or saving it again would lose the others (108: the game's count is short from then on)
                var head = new ZPackage(items);
                int saved = head.ReadInt() >= 108 ? head.ReadUShort() : head.ReadInt();
                if (inv.GetAllItems().Count != saved) return "";
                if (Travel.BlockedIn(inv) == null) return "";
                List<ItemDrop.ItemData> out_ = Blocked(inv);
                foreach (ItemDrop.ItemData it in out_) inv.RemoveItem(it);
                // out of the pack first, then onto the ground: an error in between can't make two of anything
                var pkg = new ZPackage();
                inv.Save(pkg);
                pack.SetOwner(Net.MyUid);
                pack.Set(ZDOVars.s_items, pkg.GetArray());
                foreach (ItemDrop.ItemData it in out_) Fall(it, at, fell);
            }
            return string.Join(", ", fell.Select(kv => $"{kv.Value} {kv.Key}").ToArray());
        }

        private static List<ItemDrop.ItemData> Blocked(Inventory inv) =>
            inv.GetAllItems().Where(it => it != null && it.m_shared != null && !it.m_shared.m_teleportable).ToList();

        private static void DropFrom(Inventory inv, Humanoid h, Vector3 at, Dictionary<string, int> fell)
        {
            if (inv == null) return;
            foreach (ItemDrop.ItemData it in Blocked(inv))
            {
                if (h != null && it.m_equipped) h.UnequipItem(it, false);
                if (inv.RemoveItem(it)) Fall(it, at, fell);
            }
        }

        private static void Fall(ItemDrop.ItemData it, Vector3 at, Dictionary<string, int> fell)
        {
            if (it.m_dropPrefab == null) return;
            ItemDrop.DropItem(it, it.m_stack, at + Random.insideUnitSphere * 0.4f + Vector3.up * 0.6f, Quaternion.identity);
            fell.TryGetValue(it.m_shared.m_name, out int n);
            fell[it.m_shared.m_name] = n + it.m_stack;
        }
    }
}
