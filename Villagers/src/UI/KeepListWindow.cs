using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// The Tavern menu and the Blacksmith's armory. Every food the player has discovered (or every piece of gear they
    /// know how to make), grouped, each with a box to tick, the amount to keep and how many are kept now, and one line on
    /// what stands in the way. Ticking writes the building sign's list at once; the cook prepares only what's on the menu,
    /// and the smith keeps the armory stocked. Anyone the ward lets in can change it.
    /// The Brewery's meads and the Market's goods use the same window.
    /// </summary>
    /// <remarks>
    /// Laid out like the game's crafting window. The list is a grid of item slots under their group's name:
    /// a ticked one is drawn selected with how many are kept now and the amount wanted in its corner, and a coloured dot
    /// says whether it can be made now (green), is short of something (yellow) or needs a station (red). The slot's
    /// tooltip says the rest. Click one to show it in the pane on the right, with Keep or Remove and the amount; right-click
    /// ticks or unticks it straight away. The three filters are icon tabs. Esc closes it.
    /// </remarks>
    internal class KeepListWindow : UiWindow<KeepListWindow>
    {
        private const float W = 1000f, H = 680f;
        private const float Pad = 28f;
        private const float ListTop = 118f;
        private const float ListH = H - ListTop - 28f;
        private const float ListW = 620f;
        private const float PaneX = Pad + ListW + 20f;
        private const float PaneW = W - Pad - PaneX;
        private const float Cell = 60f, CellGap = 8f, HeadH = 34f;

        private RoleSign m_sign;
        private RoleSign.Role m_role;
        private RectTransform m_list;
        private Transform m_pane;
        private readonly List<Button> m_filters = new List<Button>();
        private int m_filter;
        private string m_pick;
        private List<KeepEntry> m_entries = new List<KeepEntry>();
        private Dictionary<string, int> m_keep = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
        private float m_refreshAt;

        private static readonly string[] s_filters = { "All", "On the list", "Can make now" };
        private static readonly string[] s_filterIcons = { "piece:piece_chest_wood|piece:piece_chest", "Feathers|Raspberry", "Hammer" };

        /// <param name="role">Which list: the sign's own, or the Brewery's on a Tavern.</param>
        public static bool Open(RoleSign sign, RoleSign.Role role)
        {
            Player p = Player.m_localPlayer;
            if (sign == null || p == null || !sign.IsValid) return false;
            if (!RoleSign.HasMenuWindow(role)) return false; // the Brewery and the Market too
            if (!sign.CanEdit)
            {
                p.Message(MessageHud.MessageType.Center, "You can't change that here (a ward keeps you out)");
                return true;
            }
            return Show("VLG_KeepListWindow", W, H, RoleSign.ListAction(role),
                       w => { w.m_sign = sign; w.m_role = role; }) != null;
        }

        protected override void Build()
        {
            Transform t = transform;
            m_titleText = UiKit.Title(t, m_sign.BuildingName.Length > 0 && !OnTavern ? m_sign.BuildingName : OnTavern ? "Meads to brew" : RoleSign.ListAction(m_role), Pad, 18f, W - 2f * Pad);

            for (int i = 0; i < s_filters.Length; i++)
            {
                int k = i;
                string label = i == 2 && m_role == RoleSign.Role.Market ? "In stock" : s_filters[i];
                string icon = i == 2 && m_role == RoleSign.Role.Market ? "Coins" : s_filterIcons[i];
                Button b = UiKit.IconTab(t, VillagerIcons.Find(icon), label, Pad + i * 70f, 66f, 64f, 44f, () => { m_filter = k; Rebuild(true); });
                m_filters.Add(b);
            }

            m_list = UiKit.ScrollArea(t, Pad, ListTop, ListW, ListH, out _);
            Hint();

            Player p = Player.m_localPlayer;
            ReadList();
            LoadEntries(p);
            Rebuild(true);
        }

        /// <summary>The sign's list as it is now: another player may have changed it since the window opened.</summary>
        private void ReadList() => m_keep = VillagerConfig.ParseTargets(m_sign.ListText(m_role));

        /// <summary>The brewer's list, on a Tavern's sign.</summary>
        private bool OnTavern => m_role == RoleSign.Role.Brewery && m_sign.CurrentRole == RoleSign.Role.Tavern;

        protected override bool StillWanted(Player p) => m_sign != null && m_sign.IsValid && (m_sign.CurrentRole == m_role || (OnTavern && m_sign.HoldsMeads));

        protected override void OnHide() => HoverHint.Hide();

        protected override void Tick(Player p)
        {
            if (Time.time < m_refreshAt || ZInput.GetMouseButton(0)) return;
            // stock, what's short and the list itself change as the settlement works; drawn again only when something shown did
            int before = m_sig;
            ReadList();
            Look(p);
            if (m_sig != before) Draw(false);
        }

        private void LoadEntries(Player p)
        {
            switch (m_role)
            {
                case RoleSign.Role.Tavern: m_entries = KeepLists.Menu(p); break;
                case RoleSign.Role.Brewery: m_entries = KeepLists.Meads(p); break;
                case RoleSign.Role.Market: m_entries = KeepLists.MarketGoods(Place(), m_keep.Keys); break;
                default: m_entries = KeepLists.Armory(p, m_role == RoleSign.Role.Tannery); break;
            }
        }

        /// <summary>The settlement the sign stands in, as its workers see it (round the stone, not round the sign).</summary>
        private Settlement Place() => TableMeals.PlaceOf(m_sign);

        private Text m_titleText;

        /// <summary>How the list works, on the title's hover; the line at the bottom only says what just happened.</summary>
        private void Hint()
        {
            string how;
            switch (m_role)
            {
                case RoleSign.Role.Tavern:
                    how = "Tick a food to keep that many made. The cook prepares only what's on the menu.\nNothing ticked: the cook makes the config's meals and a few of everything else.";
                    break;
                case RoleSign.Role.Brewery:
                    how = "Tick a mead to keep that many brewed. The brewer fills fermenters only for ticked meads that are short.\nNothing ticked: the brewer keeps every mead topped up. Meads villagers ask for still come first."
                        + (OnTavern ? "\nThis list counts while the settlement has no Brewery. A Brewery keeps a list of its own." : "");
                    break;
                case RoleSign.Role.Market:
                    how = "Tick what the market sells to other players, and how many of each to keep back.\nNothing ticked: it sells what the Storehouse holds above the stock targets.";
                    break;
                default:
                    how = "Tick gear to keep that many in the Blacksmith's chests. The Blacksmith (forge pieces) and the Tanner (workbench pieces) make them once villagers' requests are done.\nVillagers take a stronger piece from here when one is kept, and hand their old one back.";
                    break;
            }
            UiKit.Tip(m_titleText, RoleSign.ListAction(m_role) + "\n" + SubLine() + ".\n" + how);
        }

        private static void Say(string s)
        {
            Player p = Player.m_localPlayer;
            if (p != null) p.Message(MessageHud.MessageType.Center, s);
        }

        // ---------- the list ----------

        /// <summary>One item as the list shows it now.</summary>
        private struct Row { public KeepEntry E; public bool On; public int Now; public string Status; public Color Col; }
        private readonly List<Row> m_rows = new List<Row>();
        private int m_sig; // changes with anything the rows show

        private void Rebuild(bool resetScroll)
        {
            Player p = Player.m_localPlayer;
            if (p == null || m_list == null) return;
            Look(p);
            Draw(resetScroll);
        }

        /// <summary>What the list shows now: the rows that pass the filter, with their amounts and what stands in the way.</summary>
        private void Look(Player p)
        {
            m_refreshAt = Time.time + 3f;
            m_rows.Clear();
            m_sig = m_keep.Count;
            Settlement s = Place();
            bool armory = RoleSign.IsArmory(m_role);
            if (m_role == RoleSign.Role.Market) LoadEntries(p); // what's in the chests changes
            Dictionary<string, int> all = s.Stock();
            Dictionary<string, int> stock = armory ? KeepLists.ArmoryStock(s) : all;
            Dictionary<string, int> have = CraftUtil.Available(s, p.GetInventory());
            Vector3 near = m_sign.transform.position;
            foreach (KeepEntry e in m_entries)
            {
                bool on = m_keep.TryGetValue(e.Prefab, out int amount);
                string status = KeepLists.Status(e, s, m_role, near, have, all, out Color col);
                if (m_filter == 1 && !on) continue;
                if (m_filter == 2 && col != UiKit.Green) continue;
                stock.TryGetValue(e.Prefab, out int now);
                m_rows.Add(new Row { E = e, On = on, Now = now, Status = status, Col = col });
                unchecked
                {
                    m_sig = m_sig * 31 + e.Prefab.GetHashCode();
                    m_sig = m_sig * 31 + (on ? amount + 1 : 0);
                    m_sig = m_sig * 31 + now;
                    m_sig = m_sig * 31 + (status ?? "").GetHashCode();
                }
            }
        }

        private void Draw(bool resetScroll)
        {
            for (int i = 0; i < m_filters.Count; i++) UiKit.SetTabSelected(m_filters[i], i == m_filter);
            float y0 = m_list.anchoredPosition.y;
            for (int i = m_list.childCount - 1; i >= 0; i--) Destroy(m_list.GetChild(i).gameObject);

            float w = ListW - 22f, y = 0f;
            int cols = Mathf.Max(1, Mathf.FloorToInt((w + CellGap) / (Cell + CellGap)));
            string group = null;
            int shown = 0, col0 = 0;
            KeepEntry picked = null;
            Color pickedCol = UiKit.Dim;
            string pickedStatus = "";
            int pickedNow = 0;
            foreach (Row row in m_rows)
            {
                KeepEntry e = row.E;
                if (e.Group != group)
                {
                    if (group != null && col0 > 0) y += Cell + CellGap;
                    group = e.Group;
                    Head(UiKit.Group(m_list, 0f, y, w, HeadH), e.Group, w);
                    y += HeadH;
                    col0 = 0;
                }
                if (m_pick == null) m_pick = e.Prefab;
                Slot(m_list, col0 * (Cell + CellGap) + 2f, y + 2f, e, row.On, row.Now, row.Status, row.Col);
                if (e.Prefab == m_pick) { picked = e; pickedCol = row.Col; pickedStatus = row.Status; pickedNow = row.Now; }
                if (++col0 >= cols) { col0 = 0; y += Cell + CellGap; }
                shown++;
            }
            if (col0 > 0) y += Cell + CellGap;
            if (shown == 0)
            {
                Text t = UiKit.Label(m_list, m_entries.Count == 0 ? EmptyLine() : "Nothing here with this filter", 8f, 10f, w - 16f, 60f, UiKit.SizeBody);
                t.color = UiKit.Dim;
            }
            UiKit.SetContentHeight(m_list, Mathf.Max(Cell, y));
            if (!resetScroll) m_list.anchoredPosition = new Vector2(m_list.anchoredPosition.x, y0);
            if (m_filters.Count > 1) UiKit.Hint(m_filters[1], $"On the list\n{m_keep.Count} ticked");
            Pane(picked, pickedNow, pickedStatus, pickedCol);
        }

        private string SubLine()
        {
            switch (m_role)
            {
                case RoleSign.Role.Tavern: return "Every food you've discovered that a cook can make";
                case RoleSign.Role.Brewery: return "Every mead you've discovered that a fermenter makes";
                case RoleSign.Role.Market: return "Everything in the settlement's chests that has a price";
                default: return "Every piece of gear you know how to make";
            }
        }

        private string EmptyLine()
        {
            switch (m_role)
            {
                case RoleSign.Role.Tavern: return "You haven't discovered any food a cook can make yet.";
                case RoleSign.Role.Brewery: return "You haven't discovered any mead yet.";
                case RoleSign.Role.Market: return "The settlement's chests hold nothing with a price.";
                default: return "You don't know how to make any gear yet.";
            }
        }

        private void Head(Transform r, string name, float w)
        {
            Text t = UiKit.Label(r, name, 2f, 2f, w - 60f, 30f, UiKit.SizeHeading);
            t.color = UiKit.Orange;
            if (!RoleSign.IsArmory(m_role) || !name.EndsWith(" set")) return;
            // A whole armor set at once: an icon of the set's first piece.
            bool all = true;
            string first = null;
            foreach (KeepEntry e in m_entries)
            {
                if (e.Group != name) continue;
                if (first == null) first = e.Prefab;
                if (!m_keep.ContainsKey(e.Prefab)) all = false;
            }
            Button b = UiKit.IconBtn(r, first ?? "ArmorLeatherChest", all ? "-" : "+", w - 44f, 0f, 40f, 32f, () =>
            {
                ReadList();
                foreach (KeepEntry e in m_entries)
                {
                    if (e.Group != name) continue;
                    if (all) m_keep.Remove(e.Prefab);
                    else if (!m_keep.ContainsKey(e.Prefab)) m_keep[e.Prefab] = KeepLists.DefaultAmount(m_role);
                }
                Save();
            }, all ? "Remove the whole set" : "Keep the whole set");
            if (all) UiKit.SetTabSelected(b, true);
        }

        /// <summary>One item: its slot, drawn selected when it's on the list, with kept/wanted in the corner and a dot for whether it can be made.</summary>
        private void Slot(Transform parent, float x, float y, KeepEntry e, bool on, int now, string status, Color col)
        {
            GameSlot slot = GameSlot.Make(parent, x, y, Cell);
            int amount = on ? m_keep[e.Prefab] : 0;
            bool market = m_role == RoleSign.Role.Market; // the market's amount is how many to keep back
            string corner = on ? (market ? amount.ToString() : $"{now}/{amount}") : now > 0 ? now.ToString() : "";
            slot.SetItem(UiKit.ItemIcon(e.Prefab), corner, "", -1f, Color.white);
            slot.SetAmountColor(!on || market ? Color.white : now >= amount ? UiKit.Green : UiKit.Yellow);
            slot.Select(on || e.Prefab == m_pick);
            slot.Dim(!on && col == UiKit.Red);
            slot.Corner(UiKit.Ring(0f), 0, col);
            string kept = market ? (on ? $"Keep {amount} back" : $"{now} in stock") : on ? $"{now} kept of {amount}" : $"{now} kept";
            slot.Tip(e.Name, (e.Detail.Length > 0 ? e.Detail + "\n" : "") + Cap(status) + "\n" + kept + (on ? "\nRight-click: take it off the list" : "\nRight-click: put it on the list"));
            string prefab = e.Prefab;
            slot.OnClick(b =>
            {
                if (b == UnityEngine.EventSystems.PointerEventData.InputButton.Right) { Keep(prefab, !on); return; }
                if (b == UnityEngine.EventSystems.PointerEventData.InputButton.Left) { m_pick = prefab; Rebuild(false); }
            });
        }

        private static string Cap(string s) => string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>The pane on the right: the picked item large, what stands in the way, and Keep or Remove with the amount.</summary>
        private void Pane(KeepEntry e, int now, string status, Color col)
        {
            if (m_pane != null) Destroy(m_pane.gameObject);
            Image box = UiKit.Inset(transform, PaneX, ListTop, PaneW, ListH, 0.35f);
            box.name = "pane";
            m_pane = box.transform;
            if (e == null) return;
            Transform t = m_pane;
            const float big = 84f;
            bool on = m_keep.ContainsKey(e.Prefab);
            bool market = m_role == RoleSign.Role.Market;
            ItemDrop.ItemData data = UiKit.ItemData(e.Prefab);
            GameSlot slot = GameSlot.Make(t, (PaneW - big) / 2f, 18f, big);
            slot.SetItem(UiKit.ItemIcon(e.Prefab), "", "", -1f, Color.white);
            slot.TipItem(data, "");
            Text name = UiKit.Label(t, e.Name, 12f, 112f, PaneW - 24f, 30f, UiKit.SizeHeading, TextAnchor.MiddleCenter);
            name.color = UiKit.Orange;
            Text st = UiKit.Label(t, Cap(status), 14f, 146f, PaneW - 28f, 48f, UiKit.SizeSmall, TextAnchor.UpperCenter);
            st.color = col;
            Text kept = UiKit.Label(t, market ? $"{now} in stock" : $"{now} kept", 14f, 194f, PaneW - 28f, 26f, UiKit.SizeBody, TextAnchor.MiddleCenter);
            kept.color = UiKit.Beige;

            string prefab = e.Prefab;
            if (on)
            {
                int amount = m_keep[e.Prefab];
                int step = KeepLists.Step(m_role);
                float y = 236f, bw = 42f, aw = 70f;
                float x0 = (PaneW - (2f * bw + aw + 16f)) / 2f;
                Button minus = UiKit.Btn(t, "-", x0, y, bw, 40f, () => Change(prefab, UiKit.Shift ? -5 * step : -step), UiKit.SizeHeading);
                UiKit.Hint(minus, market ? $"Keep fewer back\nShift: {5 * step} at a time" : $"Keep fewer\nShift: {5 * step} at a time");
                Text amt = UiKit.Label(t, amount.ToString(), x0 + bw + 8f, y, aw, 40f, UiKit.SizeHeading, TextAnchor.MiddleCenter);
                amt.color = market ? UiKit.Beige : now >= amount ? UiKit.Green : UiKit.Yellow;
                Button plus = UiKit.Btn(t, "+", x0 + bw + aw + 16f, y, bw, 40f, () => Change(prefab, UiKit.Shift ? 5 * step : step), UiKit.SizeHeading);
                UiKit.Hint(plus, market ? $"Keep more back\nShift: {5 * step} at a time" : $"Keep more\nShift: {5 * step} at a time");
            }
            UiKit.Btn(t, on ? "Remove" : "Keep", (PaneW - 160f) / 2f, ListH - 66f, 160f, 46f, () => Keep(prefab, !on), UiKit.SizeHeading);
        }

        // ---------- changes ----------

        // Each click makes its one change to the list as the sign has it now, so two players at the same list don't undo each other.

        private void Keep(string prefab, bool keep)
        {
            ReadList();
            if (!keep) m_keep.Remove(prefab);
            else if (!m_keep.ContainsKey(prefab)) m_keep[prefab] = KeepLists.DefaultAmount(m_role);
            Save();
        }

        private void Change(string prefab, int by)
        {
            ReadList();
            if (!m_keep.TryGetValue(prefab, out int n)) { Rebuild(false); return; } // someone took it off the list
            n = Mathf.Clamp(n + by, KeepLists.MinAmount(m_role), 999);
            m_keep[prefab] = n;
            Save();
        }

        private void Save()
        {
            if (!m_sign.SetList(m_keep, m_role))
            {
                Say("You can't change that here (a ward keeps you out)");
                ReadList();
            }
            Rebuild(false);
        }
    }
}
