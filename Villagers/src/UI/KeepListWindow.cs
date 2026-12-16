using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.100.0: the Tavern menu and the Blacksmith's armory. Every food the player has discovered (or every piece of gear they
    /// know how to make), grouped, each with a box to tick, the amount to keep and how many are kept now, and one line on
    /// what stands in the way. Ticking writes the building sign's list at once; the cook prepares only what's on the menu,
    /// and the smith keeps the armory stocked. Anyone the ward lets in can change it.
    /// 0.117.0: the Brewery's meads and the Market's goods use the same window.
    /// </summary>
    internal class KeepListWindow : UiWindow<KeepListWindow>
    {
        private const float W = 1080f, H = 740f;
        private const float Pad = 36f;
        private const float ListTop = 150f;
        private const float ListH = H - ListTop - 74f;
        private const float RowH = 60f, HeadH = 40f, Gap = 4f;

        private RoleSign m_sign;
        private RoleSign.Role m_role;
        private Text m_sub, m_status, m_count;
        private RectTransform m_list;
        private readonly List<Button> m_filters = new List<Button>();
        private int m_filter;
        private List<KeepEntry> m_entries = new List<KeepEntry>();
        private Dictionary<string, int> m_keep = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
        private float m_refreshAt, m_statusUntil;

        private static readonly string[] s_filters = { "All", "On the list", "Can make now" };

        public static bool Open(RoleSign sign)
        {
            Player p = Player.m_localPlayer;
            if (sign == null || p == null || !sign.IsValid) return false;
            RoleSign.Role role = sign.CurrentRole;
            if (!RoleSign.HasMenuWindow(role)) return false; // 0.117.0: the Brewery and the Market too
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
            Text title = UiKit.Label(t, RoleSign.ListAction(m_role), Pad, 22f, 600f, 36f, UiKit.SizeTitle);
            m_titleText = title;
            title.color = UiKit.Orange;
            m_sub = UiKit.Label(t, "", Pad, 58f, W - 2f * Pad - 140f, 24f, UiKit.SizeSmall);
            m_sub.color = UiKit.Dim;
            UiKit.Btn(t, "Close", W - Pad - 120f, 24f, 120f, 40f, Close);
            UiKit.Divider(t, Pad, 94f, W - 2f * Pad);

            for (int i = 0; i < s_filters.Length; i++)
            {
                int k = i;
                string label = i == 2 && m_role == RoleSign.Role.Market ? "In stock" : s_filters[i]; // 0.117.0
                Button b = UiKit.Tab(t, label, Pad + i * 156f, 104f, 150f, 36f, () => { m_filter = k; Rebuild(true); });
                m_filters.Add(b);
            }
            m_count = UiKit.Label(t, "", W - Pad - 420f, 108f, 420f, 30f, UiKit.SizeSmall, TextAnchor.MiddleRight);
            m_count.color = UiKit.Dim;

            m_list = UiKit.ScrollArea(t, Pad, ListTop, W - 2f * Pad, ListH, out _);

            UiKit.Divider(t, Pad, H - 66f, W - 2f * Pad);
            m_status = UiKit.Label(t, "", Pad, H - 58f, W - 2f * Pad, 46f, UiKit.SizeSmall, TextAnchor.MiddleCenter);
            Hint();

            Player p = Player.m_localPlayer;
            m_keep = VillagerConfig.ParseTargets(m_sign.TargetsText);
            LoadEntries(p);
            Rebuild(true);
        }

        protected override bool StillWanted(Player p) => m_sign != null && m_sign.IsValid && m_sign.CurrentRole == m_role;

        protected override void Tick(Player p)
        {
            if (m_statusUntil > 0f && Time.time > m_statusUntil) { m_statusUntil = 0f; Hint(); }
            if (Time.time < m_refreshAt || ZInput.GetMouseButton(0)) return;
            Rebuild(false); // stock and what's short change as the settlement works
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

        private Settlement Place() => Settlement.For(m_sign.transform.position, SettlementBanner.RangeAt(m_sign.transform.position));

        private Text m_titleText;

        /// <summary>0.120.1: how the list works, on the title's hover; the line at the bottom only says what just happened.</summary>
        private void Hint()
        {
            m_status.text = "";
            string how;
            switch (m_role)
            {
                case RoleSign.Role.Tavern:
                    how = "Tick a food to keep that many made. The cook prepares only what's on the menu.\nNothing ticked: the cook makes the config's meals and a few of everything else, as before.";
                    break;
                case RoleSign.Role.Brewery:
                    how = "Tick a mead to keep that many brewed. The brewer fills fermenters only for ticked meads that are short.\nNothing ticked: the brewer keeps every mead topped up, as before. Meads villagers ask for still come first.";
                    break;
                case RoleSign.Role.Market:
                    how = "Tick what the market sells to other players, and how many of each to keep back.\nNothing ticked: it sells what the Storehouse holds above the stock targets, as before.";
                    break;
                default:
                    how = "Tick gear to keep that many in the Blacksmith's chests. The Blacksmith (forge pieces) and the Tanner (workbench pieces) make them once villagers' requests are done.\nVillagers take a stronger piece from here when one is kept, and hand their old one back.";
                    break;
            }
            UiKit.Tip(m_titleText, how);
        }

        private void Say(string s, Color c)
        {
            m_status.color = c;
            m_status.text = s;
            m_statusUntil = Time.time + 4f;
        }

        // ---------- the list ----------

        private void Rebuild(bool resetScroll)
        {
            m_refreshAt = Time.time + 3f;
            Player p = Player.m_localPlayer;
            if (p == null || m_list == null) return;
            for (int i = 0; i < m_filters.Count; i++) UiKit.SetTabSelected(m_filters[i], i == m_filter);
            float y0 = m_list.anchoredPosition.y;
            for (int i = m_list.childCount - 1; i >= 0; i--) Destroy(m_list.GetChild(i).gameObject);

            Settlement s = Place();
            bool armory = RoleSign.IsArmory(m_role);
            if (m_role == RoleSign.Role.Market) LoadEntries(p); // what's in the chests changes
            Dictionary<string, int> all = s.Stock();
            Dictionary<string, int> stock = armory ? KeepLists.ArmoryStock(s) : all;
            Dictionary<string, int> have = CraftUtil.Available(s, p.GetInventory());
            Vector3 near = m_sign.transform.position;
            m_sub.text = (m_sign.BuildingName.Length > 0 ? m_sign.BuildingName + ": " : "") + SubLine();

            float w = W - 2f * Pad - 22f, y = 0f;
            string group = null;
            int shown = 0;
            foreach (KeepEntry e in m_entries)
            {
                bool on = m_keep.ContainsKey(e.Prefab);
                string status = KeepLists.Status(e, s, m_role, near, have, all, out Color col);
                if (m_filter == 1 && !on) continue;
                if (m_filter == 2 && col != UiKit.Green) continue;
                if (e.Group != group)
                {
                    group = e.Group;
                    Head(UiKit.Group(m_list, 0f, y, w, HeadH), e.Group, w);
                    y += HeadH + Gap;
                }
                stock.TryGetValue(e.Prefab, out int now);
                Row(UiKit.Group(m_list, 0f, y, w, RowH), e, w, on, now, status, col);
                y += RowH + Gap;
                shown++;
            }
            if (shown == 0)
            {
                Text t = UiKit.Label(m_list, m_entries.Count == 0 ? EmptyLine() : "Nothing here with this filter.", 8f, 10f, w - 16f, RowH, UiKit.SizeBody);
                t.color = UiKit.Dim;
            }
            UiKit.SetContentHeight(m_list, Mathf.Max(RowH, y));
            if (!resetScroll) m_list.anchoredPosition = new Vector2(m_list.anchoredPosition.x, y0);
            m_count.text = $"{m_keep.Count} on the list";
        }

        private string SubLine()
        {
            switch (m_role)
            {
                case RoleSign.Role.Tavern: return "every food you've discovered that a cook can make";
                case RoleSign.Role.Brewery: return "every mead you've discovered that a fermenter makes";
                case RoleSign.Role.Market: return "everything in the settlement's chests that has a price";
                default: return "every piece of gear you know how to make";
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
            Text t = UiKit.Label(r, name, 4f, 6f, w - 200f, 30f, UiKit.SizeHeading);
            t.color = UiKit.Orange;
            if (!RoleSign.IsArmory(m_role) || !name.EndsWith(" set")) return;
            // A whole armor set at once.
            bool all = true;
            foreach (KeepEntry e in m_entries) if (e.Group == name && !m_keep.ContainsKey(e.Prefab)) { all = false; break; }
            UiKit.Btn(r, all ? "Untick set" : "Tick set", w - 150f, 4f, 140f, 32f, () =>
            {
                foreach (KeepEntry e in m_entries)
                {
                    if (e.Group != name) continue;
                    if (all) m_keep.Remove(e.Prefab);
                    else if (!m_keep.ContainsKey(e.Prefab)) m_keep[e.Prefab] = KeepLists.DefaultAmount(m_role);
                }
                Save();
            }, UiKit.SizeSmall);
        }

        private void Row(Transform r, KeepEntry e, float w, bool on, int now, string status, Color col)
        {
            UiKit.Inset(r, 0f, 0f, w, RowH, on ? 0.55f : 0.35f);
            // The box to tick.
            string prefab = e.Prefab;
            UiKit.Btn(r, "", 10f, 12f, 36f, 36f, () => Toggle(prefab));
            if (on)
            {
                GameObject mark = UiKit.Box(r, UiKit.Green);
                UiKit.Place(mark, 19f, 21f, 18f, 18f);
            }
            UiKit.Inset(r, 56f, 6f, 48f, 48f, 0.5f);
            UiKit.Icon(r, UiKit.ItemIcon(e.Prefab), 60f, 10f, 40f);

            const float tx = 116f;
            float right = 330f;
            Text name = UiKit.Label(r, e.Name, tx, 4f, w - tx - right, 26f, UiKit.SizeBody);
            name.color = on ? UiKit.Orange : UiKit.Beige;
            Text sub = UiKit.Label(r, (e.Detail.Length > 0 ? e.Detail + "   " : "") + UiKit.Col(Hex(col), status),
                                   tx, 30f, w - tx - right, 24f, UiKit.SizeSmall - 1);
            sub.color = UiKit.Dim;
            sub.horizontalOverflow = HorizontalWrapMode.Overflow;

            // Kept now / amount, and the amount buttons.
            int amount = on ? m_keep[e.Prefab] : 0;
            bool market = m_role == RoleSign.Role.Market; // 0.117.0: the market's amount is how many to keep back
            Text kept = UiKit.Label(r, market ? (on ? $"keep {amount}" : $"{now} in stock") : on ? $"{now} / {amount}" : $"{now} kept",
                                    w - right + 10f, 16f, 110f, 28f, UiKit.SizeBody, TextAnchor.MiddleRight);
            kept.color = market ? (on ? UiKit.Beige : UiKit.Dim) : on ? (now >= amount ? UiKit.Green : UiKit.Yellow) : UiKit.Dim;
            if (!on) return;
            int step = KeepLists.Step(m_role);
            UiKit.Btn(r, "-", w - 200f, 12f, 40f, 36f, () => Change(prefab, -step));
            Text amt = UiKit.Label(r, amount.ToString(), w - 156f, 16f, 60f, 28f, UiKit.SizeBody, TextAnchor.MiddleCenter);
            amt.color = UiKit.Beige;
            UiKit.Btn(r, "+", w - 92f, 12f, 40f, 36f, () => Change(prefab, step));
        }

        private static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        // ---------- changes ----------

        private void Toggle(string prefab)
        {
            if (m_keep.ContainsKey(prefab)) m_keep.Remove(prefab);
            else m_keep[prefab] = KeepLists.DefaultAmount(m_role);
            Save();
        }

        private void Change(string prefab, int by)
        {
            if (!m_keep.TryGetValue(prefab, out int n)) return;
            n = Mathf.Clamp(n + by, KeepLists.MinAmount(m_role), 999);
            m_keep[prefab] = n;
            Save();
        }

        private void Save()
        {
            if (!m_sign.SetList(m_keep))
            {
                Say("You can't change that here (a ward keeps you out)", UiKit.Red);
                m_keep = VillagerConfig.ParseTargets(m_sign.TargetsText);
            }
            Rebuild(false);
        }
    }
}
