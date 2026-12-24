using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// The settlement control panel. E on the settlement banner, or the panel key (Y) inside the settlement.
    /// Five tabs: Overview (alarms and problems), Villagers (one row each, with buttons), Stock (targets against the
    /// chests), Buildings (each sign, its beds and residents), Requests (what villagers ask the Blacksmith,
    /// Cook and Brewer for, in the order they get served). Everything shown is read from what the villagers and
    /// buildings already keep; every button sends the same requests as the keys do, so the same rules apply
    /// (only the owner can change a villager).
    /// It has the game's look: wood panel, tab and button sprites, orange headings, count tiles, health and food bars,
    /// item icons and scrolling lists.
    /// </summary>
    internal partial class SettlementPanel : UiWindow<SettlementPanel> // partial, the Zones tab is in SettlementZones.cs
    {
        private const float W = 1100f, H = 720f;
        private const float Pad = 36f;
        private const float BodyTop = 142f;
        private const float BodyW = W - 2f * Pad, BodyH = H - BodyTop - 22f;
        private static readonly string[] Tabs = { "Overview", "Villagers", "Stock", "Buildings", "Requests", "Zones", "Saga" };
        private const int TabRequests = 4;

        private SettlementBanner m_banner;
        private Text m_title;
        private Transform m_bodyRoot;        // the body area; each tab keeps its own page in it
        private Transform m_body;            // the page being built
        private int m_tab;
        private float m_refreshAt;
        private float m_rebuildAt = -1f;
        private float m_shapeAt;
        private List<Action> m_refreshers = new List<Action>();   // the shown page's
        private readonly List<Button> m_tabButtons = new List<Button>();
        private Text m_tabName;                 // the open tab's name, beside the icon tabs
        private ScrollRect m_scroll;          // the tab's main list, so a rebuild keeps your place in it
        private bool m_scrollTop;             // the next page built starts at the top of its list
        private readonly Transform[] m_pages = new Transform[Tabs.Length];
        private readonly List<Action>[] m_pageRefresh = new List<Action>[Tabs.Length];
        private readonly ScrollRect[] m_pageScroll = new ScrollRect[Tabs.Length];
        private readonly string[] m_pageShape = new string[Tabs.Length];
        private int m_reqFilter = -1;   // Requests tab, -1 = every kind, else a RequestKind
        private Villager m_talker;      // the worker you opened it from, who answers at the top

        // ---------- opening and closing ----------

        public static bool Open(SettlementBanner banner)
        {
            if (banner == null || !VillagerConfig.ShowSettlementPanel.Value) return false;
            if (Shown != null && Shown.m_banner == banner) return true;
            Close();
            SettlementPanel sp = Ready();
            if (sp == null) return false;
            if (sp.m_banner != banner) sp.ForgetPages();
            sp.m_banner = banner;
            sp.m_tab = 0;
            sp.m_talker = null;
            sp.m_reqFilter = -1;
            sp.m_rebuildAt = -1f;
            sp.gameObject.SetActive(true);
            UiKit.Front(sp.gameObject);
            try { sp.ShowTab(); }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: the settlement panel failed to build: " + e);
                sp.ForgetPages();
                sp.Hide();
                return false;
            }
            MarkShown(sp);
            return true;
        }

        /// <summary>
        /// The panel's frame (title, tabs, Close). With BuildWindowsOnce on it is built once (or ahead of time,
        /// see WindowCache) and kept hidden between uses; built again only if the game rebuilt the canvas under it.
        /// </summary>
        private static SettlementPanel Ready()
        {
            if (UiKit.Root == null) return null;
            SettlementPanel kept = Reusable();
            if (kept != null) return kept;
            GameObject go;
            try { go = UiKit.Window("VLG_SettlementPanel", W, H); }
            catch (Exception e) { VLog.Once("panel-open", "Couldn't open the settlement panel: " + e.Message); return null; }
            if (go == null) return null;
            SettlementPanel sp = go.AddComponent<SettlementPanel>();
            try { sp.BuildFrame(); }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: the settlement panel failed to build: " + e);
                Destroy(go);
                return null;
            }
            go.SetActive(false);
            KeepBuilt(sp);
            return sp;
        }

        /// <summary>Builds the panel's frame ahead of time, hidden, so the first E on a banner doesn't hitch.</summary>
        public static void Prewarm()
        {
            if (WantsPrewarm) Ready();
        }

        protected override void Build() => BuildFrame();

        protected override void OnHide()
        {
            m_rebuildAt = -1f;
            if (m_rangeAt > 0f && m_banner != null) m_banner.RequestRange(m_rangeWanted); // a slider moved just before closing
            m_rangeAt = -1f;
            CloseJobPicker();
        }

        /// <summary>Another settlement: its pages are built when first shown.</summary>
        private void ForgetPages()
        {
            for (int i = 0; i < m_pages.Length; i++)
            {
                if (m_pages[i] != null) Destroy(m_pages[i].gameObject);
                m_pages[i] = null;
                m_pageRefresh[i] = null;
                m_pageScroll[i] = null;
                m_pageShape[i] = null;
            }
            m_refreshers = new List<Action>();
            m_scroll = null;
            m_scrollTop = true;
        }

        /// <summary>
        /// The panel key on a Blacksmith, Cook or Brewer: their settlement's Requests tab, showing what others ask of
        /// them. False when they don't fill requests or no banner covers them (the key then works as before).
        /// </summary>
        public static bool OpenRequests(Villager v)
        {
            if (v == null || !VillagerConfig.VillagerRequests.Value || !v.FillsRequests(out RequestKind kind)) return false;
            SettlementBanner b = (v.HasHome ? SettlementBanner.FindAtHome(v.HomePos) : null) ?? SettlementBanner.FindCovering(v.transform.position);
            if (b == null || !Open(b) || Shown == null) return false;
            SettlementPanel sp = Shown;
            sp.m_tab = TabRequests;
            sp.m_reqFilter = (int)kind;
            sp.m_talker = v;
            sp.m_scrollTop = true;
            sp.ShowTab();
            return true;
        }

        /// <summary>The panel key: closes the panel, or opens it for the settlement you're standing in.</summary>
        public static void Toggle(Player p)
        {
            if (IsOpen) { Close(); return; }
            SettlementBanner b = SettlementBanner.FindCovering(p.transform.position);
            if (b == null) { p.Message(MessageHud.MessageType.Center, "Stand inside a settlement stone's area to open its panel"); return; }
            if (!Open(b)) p.Message(MessageHud.MessageType.Center, "The settlement panel couldn't open (see the log)");
        }

        protected override bool ClosesWithInventory => false;

        /// <summary>The stone's ring shows while its panel is open, so it follows the Range slider.</summary>
        internal static bool ShowsRing(SettlementBanner b) => b != null && Shown != null && Shown.m_banner == b;

        protected override bool StillWanted(Player p) =>
            m_banner != null && Vector3.Distance(p.transform.position, m_banner.transform.position) <= m_banner.Range + 30f;

        protected override void Tick(Player p)
        {
            if (m_rangeAt > 0f && Time.time >= m_rangeAt && m_banner != null)
            {
                m_rangeAt = -1f;
                m_banner.RequestRange(m_rangeWanted);
                Soon();
            }
            if (m_rebuildAt > 0f && Time.time >= m_rebuildAt) { m_rebuildAt = -1f; Rebuild(); return; }
            // the shown page is built again only when what it lays out has changed.
            if (Time.time >= m_shapeAt)
            {
                m_shapeAt = Time.time + 2f;
                string shape;
                try { shape = Shape(m_tab); }
                catch (Exception e) { VLog.Once("panel-shape", "settlement panel shape: " + e.Message); shape = m_pageShape[m_tab]; }
                if (m_pages[m_tab] != null && shape != m_pageShape[m_tab]) { ShowTab(); return; }
            }
            if (Time.time < m_refreshAt) return;
            m_refreshAt = Time.time + 1f;
            foreach (Action a in m_refreshers)
            {
                try { a(); }
                catch (Exception e) { VLog.Once("panel-refresh", "settlement panel refresh: " + e.Message); }
            }
        }

        // ---------- frame ----------

        private void BuildFrame()
        {
            Transform t = transform;
            m_title = UiKit.Title(t, "Settlement", Pad, 22f, 700f);
            m_title.color = UiKit.Orange;
            // the console commands as buttons, for those who'd rather not type them.
            UiKit.IconBtn(t, "Hammer|Wishbone", "Tools", W - Pad - 48f, 24f, 48f, 44f, () => { Close(); CommandsWindow.Toggle(); },
                "Console commands as buttons: keep running, reset panel places, spawn a wanderer");
            for (int i = 0; i < Tabs.Length; i++)
            {
                int tab = i;
                // icons only, the name on hover. Bare icons, centred under the name, the open one lit with a
                // gold mark under it, as the character panel's top bar is drawn.
                // inventory slots, as the villager window's buttons are, the open one in the gold frame.
                const float gs = 54f, gg = 14f;
                float gx0 = (W - (Tabs.Length * gs + (Tabs.Length - 1) * gg)) / 2f;
                m_tabButtons.Add(UiKit.IconTab(t, TabIcon(i), Tabs[i], gx0 + i * (gs + gg), 72f, gs, gs, () => // seven tabs
                {
                    if (m_tab == tab) return;
                    CloseJobPicker();
                    m_tab = tab;
                    m_talker = null;
                    ShowTab();
                }));
            }
            m_tabName = null; // the lit tab says which is open; its name is on its hover
            UiKit.Divider(t, Pad, 134f, BodyW);
            m_bodyRoot = UiKit.Group(t, Pad, BodyTop, BodyW, BodyH);
            m_body = m_bodyRoot;
        }

        /// <summary>Builds the shown tab's page again now (after a button, or Refresh).</summary>
        private void Rebuild() => ShowTab(true);

        /// <summary>Each tab's icon (Overview, Villagers, Stock, Buildings, Requests, Zones, Saga).</summary>
        private static Sprite TabIcon(int tab)
        {
            switch (tab)
            {
                case 0: return VillagerIcons.Piece(SettlementBanner.PrefabName) ?? VillagerIcons.Piece("piece_banner01");
                case 1: return VillagerIcons.Find(VillagerIcons.TabVillagers);   // celebratory cap
                case 2: return VillagerIcons.Piece("piece_chest_wood");
                case 3: return VillagerIcons.Find(VillagerIcons.TabBuildings);   // darkwood gate
                case 4: return VillagerIcons.Find(VillagerIcons.TabRequests);    // stone throne
                case 5: return VillagerIcons.Piece("piece_cartographytable") ?? VillagerIcons.Piece("piece_banner01"); // a map table
                case 6: return VillagerIcons.Item("Feathers");
                default: return null;
            }
        }

        /// <summary>The overview's count tiles (Villagers, In bed, Knocked out, Hungry, Idle, No bed).</summary>
        private static Sprite TileIcon(int i)
        {
            switch (i)
            {
                case 0: return VillagerIcons.Find(VillagerIcons.TabVillagers);
                case 1: return VillagerIcons.Piece("bed");
                case 2: return VillagerIcons.Item("Club");
                case 3: return VillagerIcons.Item("CookedMeat");
                case 4: return VillagerIcons.Piece("piece_chair");
                case 5: return VillagerIcons.Piece("bed");
                default: return null;
            }
        }

        /// <summary>
        /// Shows the current tab. Its page is kept from the last time it was shown and only built again when
        /// what it lays out has changed (see Shape) or force is set; with BuildWindowsOnce off it is built every time.
        /// </summary>
        private void ShowTab(bool force = false)
        {
            for (int i = 0; i < m_tabButtons.Count; i++) UiKit.SetTabSelected(m_tabButtons[i], i == m_tab);
            if (m_tabName != null) m_tabName.text = Tabs[m_tab];
            string shape = Shape(m_tab);
            bool keep = VillagerConfig.UiBuildOnce.Value && !force && m_pages[m_tab] != null && m_pageShape[m_tab] == shape;
            if (!keep) BuildPage(m_tab, shape);
            for (int i = 0; i < m_pages.Length; i++)
                if (m_pages[i] != null && m_pages[i].gameObject.activeSelf != (i == m_tab)) m_pages[i].gameObject.SetActive(i == m_tab);
            m_refreshers = m_pageRefresh[m_tab] ?? new List<Action>();
            m_scroll = m_pageScroll[m_tab];
            if (m_scrollTop && m_scroll != null && m_scroll.content != null)
                m_scroll.content.anchoredPosition = new Vector2(m_scroll.content.anchoredPosition.x, 0f);
            m_scrollTop = false;
            m_refreshAt = 0f;
            m_shapeAt = Time.time + 2f;
        }

        private void BuildPage(int tab, string shape)
        {
            float scrollY = 0f;
            ScrollRect old = m_pageScroll[tab];
            if (!m_scrollTop && old != null && old.content != null) scrollY = old.content.anchoredPosition.y;
            if (m_pages[tab] != null) Destroy(m_pages[tab].gameObject);
            Transform page = UiKit.Group(m_bodyRoot, 0f, 0f, BodyW, BodyH);
            page.name = "page " + Tabs[tab];
            m_pages[tab] = page;
            m_body = page;
            m_refreshers = m_pageRefresh[tab] = new List<Action>();
            m_scroll = null;
            m_refreshers.Add(() => UiKit.Tip(m_title, m_title.text + "\n" + SubtitleText())); // the line under the title is its hover
            switch (tab)
            {
                case 1: BuildVillagers(); break;
                case 2: BuildStock(); break;
                case 3: BuildBuildings(); break;
                case TabRequests: BuildRequests(); break;
                case TabZones: BuildZones(); break;
                case TabSaga: BuildSaga(); break;
                default: BuildOverview(); break;
            }
            m_pageScroll[tab] = m_scroll;
            m_pageShape[tab] = shape;
            if (m_scroll != null && m_scroll.content != null)
                m_scroll.content.anchoredPosition = new Vector2(m_scroll.content.anchoredPosition.x, scrollY);
        }

        /// <summary>
        /// What a tab's page is laid out from: its rows and which buttons they have. The numbers and words in
        /// them are filled in each second without building anything. A change here builds that page again.
        /// </summary>
        private string Shape(int tab)
        {
            var sb = new StringBuilder();
            sb.Append(tab).Append('|');
            switch (tab)
            {
                case 1:
                    foreach (Villager v in People())
                        sb.Append(v.Zdo.m_uid.ID).Append(':').Append(v.VName).Append(':').Append((int)v.CurrentMode).Append(':').Append(v.Holds(Villager.JobType.Guard) ? 'g' : 'w').Append(';');
                    foreach (Roster.Entry e in Fallen())
                        sb.Append('F').Append(e.SpiritId).Append(':').Append(e.Name).Append(':').Append(e.Waiting ? 'w' : 't').Append(';');
                    break;
                case 2:
                {
                    Settlement place = Place;
                    Dictionary<string, int> targets = place.Targets(out _);
                    Dictionary<string, int> stock = place.Stock();
                    // Shortages first: an item moving between short, half way and full changes the order.
                    foreach (KeyValuePair<string, int> kv in targets.OrderBy(kv => kv.Key))
                    {
                        stock.TryGetValue(kv.Key, out int have);
                        float frac = kv.Value > 0 ? have / (float)kv.Value : 1f;
                        sb.Append(kv.Key).Append(frac >= 1f ? '+' : frac >= 0.5f ? '~' : '-').Append(';');
                    }
                    foreach (RoleSign.Role role in new[] { RoleSign.Role.Storehouse, RoleSign.Role.Tavern, RoleSign.Role.Blacksmith, RoleSign.Role.Tannery })
                    {
                        RoleSign s = place.Signs.FirstOrDefault(x => x && x.CurrentRole == role);
                        sb.Append(s != null ? s.GetInstanceID() : 0).Append(',');
                    }
                    break;
                }
                case 3:
                    foreach (RoleSign s in Place.Signs)
                        if (s) sb.Append(s.GetInstanceID()).Append(':').Append((int)s.CurrentRole).Append(';');
                    break;
                case TabZones: sb.Append(ZoneShape()); break;
                case TabRequests:
                {
                    sb.Append(VillagerConfig.VillagerRequests.Value).Append(m_reqFilter).Append(':').Append(m_talker ? m_talker.GetInstanceID() : 0).Append('|');
                    if (!VillagerConfig.VillagerRequests.Value) break;
                    foreach (Villager v in People())
                        if (v.CurrentMode == Villager.Mode.Work) sb.Append(v.VName).Append((int)v.DutyJob).Append(',');
                    foreach (RequestKind k in s_kinds)
                    {
                        if (m_reqFilter >= 0 && (int)k != m_reqFilter) continue;
                        sb.Append('#');
                        // The rows' words, waiting minutes included, are written when the page is built.
                        foreach (VillagerRequest q in Requests.Ranked(Center, Radius, k))
                            sb.Append(q.Key).Append(':').Append(q.Label).Append(':').Append(GearChoice.Of(q.From, q.What)).Append(':').Append((int)q.MinutesWaiting).Append(':')
                              .Append(Requests.IsPinned(m_banner, q) ? 'p' : 'o').Append(';');
                    }
                    break;
                }
            }
            return sb.ToString();
        }

        /// <summary>After a button: give the request a moment to reach the villager, then show the result.</summary>
        private void Soon() => m_rebuildAt = Time.time + 0.7f;

        // ---------- data ----------

        private Vector3 Center => m_banner.transform.position;
        private float Radius => m_banner.Range; // this stone's own range
        private Settlement Place => Settlement.For(Center, Radius);

        private List<Villager> People()
        {
            return Villager.Instances
                .Where(v => v && v.IsValid && v.CurrentMode != Villager.Mode.Wild && v.HasHome && Vector3.Distance(v.HomePos, Center) < 3f)
                .OrderBy(v => v.VName).ToList();
        }

        /// <summary>Your fallen who lived here, and your fallen with no settlement, or whose stone is gone (raised at any stone).</summary>
        private List<Roster.Entry> Fallen()
        {
            return Roster.List.Where(e => e.Fallen && (!e.HasHome || Vector3.Distance(e.Home, Center) < 3f)).ToList();
        }

        private string SubtitleText()
        {
            List<Villager> people = People();
            int working = people.Count(v => v.CurrentMode == Villager.Mode.Work);
            return $"{people.Count} villager{(people.Count == 1 ? "" : "s")} live here, {working} working";
        }

        private static string ModeName(Villager v)
        {
            switch (v.CurrentMode)
            {
                case Villager.Mode.Follow: return "following";
                case Villager.Mode.Wait: return "waiting";
                case Villager.Mode.Work: return "working";
                default: return "wandering";
            }
        }

        // ---------- Requests ----------

        private static readonly RequestKind[] s_kinds = { RequestKind.Gear, RequestKind.Food, RequestKind.Mead };

        private void BuildRequests()
        {
            Transform b = m_body;
            if (!VillagerConfig.VillagerRequests.Value)
            {
                UiKit.Inset(b, 0f, 0f, BodyW, 90f);
                UiKit.Label(b, "Villager requests are off (VillagerRequests in the config).", 20f, 18f, BodyW - 40f, 60f, UiKit.SizeBody);
                return;
            }

            // Which worker's list.
            string[] names = { "Everyone", "Blacksmith", "Cook", "Brewer" };
            for (int i = 0; i < names.Length; i++)
            {
                int f = i - 1;
                Button t = UiKit.Tab(b, names[i], i * 150f, 0f, 144f, 36f, () =>
                {
                    if (m_reqFilter == f) return;
                    m_reqFilter = f;
                    m_talker = null;
                    m_scrollTop = true;
                    Rebuild();
                });
                UiKit.SetTabSelected(t, m_reqFilter == f);
            }
            UiKit.Btn(b, "Refresh", BodyW - 120f, 0f, 120f, 36f, Rebuild, UiKit.SizeSmall);

            float top = 46f;
            if (m_talker && m_talker.FillsRequests(out RequestKind tk) && (int)tk == m_reqFilter)
            {
                Text say = UiKit.Label(b, TalkLine(m_talker, tk), 0f, top, BodyW, 30f, UiKit.SizeBody);
                say.color = UiKit.Orange;
                top += 36f;
            }

            const float rowH = 60f, gap = 6f, headH = 40f;
            float listH = BodyH - top - 34f;
            RectTransform content = UiKit.ScrollArea(b, 0f, top, BodyW, listH, out m_scroll);
            float rowW = BodyW - 18f;
            float y = 0f;
            List<Villager> people = People();
            foreach (RequestKind k in s_kinds)
            {
                if (m_reqFilter >= 0 && (int)k != m_reqFilter) continue;
                string worker = VillagerRequest.WorkerName(k);
                Villager.JobType job = k == RequestKind.Gear ? Villager.JobType.Blacksmith : k == RequestKind.Food ? Villager.JobType.Cook : Villager.JobType.Brewer;
                List<string> workers = people.Where(v => v.CurrentMode == Villager.Mode.Work
                    && (v.Holds(job) || (job == Villager.JobType.Blacksmith && v.Holds(Villager.JobType.Tanner)))).Select(v => v.VName).ToList();
                UiKit.Heading(content, $"For the {worker}", 0f, y, 360f);
                Text who = UiKit.Label(content, workers.Count > 0 ? string.Join(", ", workers) + (workers.Count == 1 ? " works as one" : " work as one")
                    : UiKit.Col(UiKit.HexYellow, $"Nobody here works as a {worker.ToLowerInvariant()}"), 360f, y + 4f, rowW - 360f, 26f, UiKit.SizeSmall, TextAnchor.UpperRight);
                who.color = UiKit.Dim;
                y += headH;

                List<VillagerRequest> list = Requests.Ranked(Center, Radius, k);
                if (list.Count == 0)
                {
                    Text none = UiKit.Label(content, "No requests.", 16f, y, rowW - 16f, 26f, UiKit.SizeSmall);
                    none.color = UiKit.Dim;
                    y += 34f;
                    continue;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    Transform r = UiKit.Group(content, 0f, y, rowW, rowH);
                    RequestRow(r, list, i, rowW, rowH);
                    y += rowH + gap;
                }
                y += 10f;
            }
            UiKit.SetContentHeight(content, y);
            // requests change on their own; Shape sees that and builds this page again.
        }

        private void RequestRow(Transform r, List<VillagerRequest> list, int i, float rowW, float rowH)
        {
            VillagerRequest q = list[i];
            bool pinned = Requests.IsPinned(m_banner, q);
            UiKit.Inset(r, 0f, 0f, rowW, rowH, pinned ? 0.5f : 0.35f);
            Text n = UiKit.Label(r, $"{i + 1}.", 0f, 8f, 26f, 28f, 19, TextAnchor.UpperRight);
            n.color = UiKit.Orange;
            UiKit.Icon(r, VillagerIcons.Request(q), 28f, 10f, 26f); // what they want
            bool choose = q.Kind == RequestKind.Gear && GearChoice.Choosable(q.What);
            float textW = rowW - (choose ? 636f : 400f);
            UiKit.Label(r, $"<b>{q.From.VName}</b> wants {q.Label}", 58f, 6f, textW, 28f, UiKit.SizeBody);
            Text sub = UiKit.Label(r, SubLine(q, pinned), 58f, 32f, textW, 24f, UiKit.SizeSmall - 1);
            sub.color = UiKit.Dim;

            const float bw = 76f, bh = 36f, g = 4f;
            float x = rowW - 4f * (bw + g) - 8f, y = (rowH - bh) / 2f;
            const int fs = UiKit.SizeSmall;
            if (choose)
            {
                Villager from = q.From;
                string what = q.What;
                UiKit.Btn(r, GearChoice.Label(from, what), x - 236f, y, 228f, bh, () =>
                {
                    Player p = Player.m_localPlayer;
                    if (!from || !from.IsValid) return;
                    if (!from.IsMine(p)) { p?.Message(MessageHud.MessageType.Center, $"{from.VName} works for {from.OwnerName}"); return; }
                    from.m_nview.InvokeRPC(GearChoice.Rpc, what, GearChoice.Next(from, what));
                    Soon();
                }, fs);
            }
            UiKit.Btn(r, "Top", x, y, bw, bh, () => { Requests.Top(m_banner, q); Soon(); }, fs);
            UiKit.Btn(r, "Up", x + (bw + g), y, bw, bh, () => { Requests.Move(m_banner, list, i, -1); Soon(); }, fs);
            UiKit.Btn(r, "Down", x + 2f * (bw + g), y, bw, bh, () => { Requests.Move(m_banner, list, i, 1); Soon(); }, fs);
            if (pinned) UiKit.Btn(r, "Unpin", x + 3f * (bw + g), y, bw, bh, () => { Requests.Unpin(m_banner, q); Soon(); }, fs);
        }

        private string SubLine(VillagerRequest q, bool pinned)
        {
            var parts = new List<string> { q.Why };
            float min = q.MinutesWaiting;
            parts.Add(min < 1f ? "asked just now" : $"waiting {min:0} min");
            if (pinned) parts.Add(UiKit.Col(UiKit.HexOrange, "order set by you"));
            string on = Requests.WhoIsOnIt(q);
            if (on != null) parts.Add(UiKit.Col(UiKit.HexGreen, $"{on} is on it"));
            else if (q.What.StartsWith("upgrade:")) parts.Add("done at the forge, then fitted on them");
            else if (ChestUtil.FindChestWith(Center, Radius, q.Matches, Center) != null) parts.Add("one is in the chests");
            else parts.Add(q.Kind == RequestKind.Gear ? "none in the chests, so it gets made"
                : q.Kind == RequestKind.Food ? "none in the chests yet" : "none in the chests, so it gets brewed first");
            return string.Join("  ·  ", parts);
        }

        /// <summary>What the worker you opened this from says about their list.</summary>
        private string TalkLine(Villager w, RequestKind k)
        {
            List<VillagerRequest> list = Requests.Ranked(Center, Radius, k);
            string me = $"{w.VName} ({(k == RequestKind.Gear ? Villager.JobName(w.DutyJob) : VillagerRequest.WorkerName(k)).ToLowerInvariant()}): ";
            if (list.Count == 0) return me + "\"Nobody has asked me for anything.\"";
            VillagerRequest first = list[0];
            string more = list.Count == 1 ? "That's the only one." : $"{list.Count - 1} more after that.";
            return me + $"\"Next up is {first.From.VName}, who wants {first.Label}. {more}\"";
        }

        // ---------- Overview ----------

        private class Overview
        {
            public int People, Asleep, Down, Hungry, Idle, Homeless, Coins;
            public bool Alarm;
            public string AlarmLine = "", AlarmSub = "";
            public readonly List<string> Problems = new List<string>();
        }

        private void BuildOverview()
        {
            Transform b = m_body;
            const float leftW = 640f, rightX = 664f, rightW = BodyW - 664f;

            // Raid alarm.
            UiKit.Inset(b, 0f, 0f, leftW, 72f);
            Image warn = UiKit.Icon(b, UiKit.GameSprite("exclamation_mark"), 16f, 14f, 44f);
            Text alarm = UiKit.Label(b, "", 72f, 21f, leftW - 86f, 30f, UiKit.SizeHeading);
            Text alarm2 = alarm; // the line that was under it is on its hover

            // Count tiles.
            string[] captions = { "Villagers", "In bed", "Knocked out", "Hungry", "Idle", "No bed" };
            var numbers = new Text[captions.Length];
            const float tileW = 100f, tileGap = 8f, tileY = 86f;
            for (int i = 0; i < captions.Length; i++)
            {
                float x = i * (tileW + tileGap);
                // the icon and the number; what it counts is on the tile's hover.
                Image tile = UiKit.Inset(b, x, tileY, tileW, 80f);
                UiKit.Hint(tile, captions[i]);
                Image ti = UiKit.Icon(b, TileIcon(i), x + (tileW - 34f) / 2f, tileY + 6f, 34f);
                ti.raycastTarget = false;
                if (i == 5) ti.color = new Color(1f, 0.55f, 0.5f, 0.9f); // no bed: the bed, reddened
                numbers[i] = UiKit.Label(b, "0", x, tileY + 40f, tileW, 38f, 30, TextAnchor.MiddleCenter);
                numbers[i].raycastTarget = false;
            }

            // the settlement's tier, what raising it needs, and the Raise button.
            BuildTierCard(b, 0f, 176f, leftW, 150f);

            // Problems.
            UiKit.Tip(UiKit.Heading(b, "Needs a look", 0f, 334f, 300f), "Only villagers loaded near you show here");
            UiKit.Inset(b, 0f, 366f, leftW, BodyH - 366f, 0.3f);
            Text problems = UiKit.ScrollText(b, 8f, 372f, leftW - 12f, BodyH - 378f);
            m_scroll = problems.GetComponentInParent<ScrollRect>();

            m_refreshers.Add(() =>
            {
                Overview o = ComputeOverview();
                warn.gameObject.SetActive(o.Alarm && warn.sprite != null);
                alarm.text = o.AlarmLine;
                alarm.color = o.Alarm ? UiKit.Red : UiKit.Green;
                UiKit.Tip(alarm2, o.AlarmLine + (o.AlarmSub.Length > 0 ? "\n" + o.AlarmSub : ""));
                int[] vals = { o.People, o.Asleep, o.Down, o.Hungry, o.Idle, o.Homeless };
                for (int i = 0; i < vals.Length; i++)
                {
                    numbers[i].text = vals[i].ToString();
                    bool bad = i >= 2 && vals[i] > 0;
                    numbers[i].color = !bad ? (i == 0 ? UiKit.Orange : UiKit.Beige) : i == 2 ? UiKit.Red : UiKit.Yellow;
                }
                var sb = new StringBuilder();
                if (o.Problems.Count == 0) sb.Append(UiKit.Col(UiKit.HexGreen, "Nothing needs you right now."));
                foreach (string pr in o.Problems) sb.AppendLine("•  " + pr);
                UiKit.SetScrollText(problems, sb.ToString().TrimEnd());
            });

            // Actions: one row of icons, each named on its hover.
            const float ag = 6f;
            float aw = (rightW - 5f * ag) / 6f;
            UiKit.IconButton alarmBtn = null;
            alarmBtn = new UiKit.IconButton(b, VillagerIcons.Find(VillagerIcons.Alarm), "Alarm", rightX, 8f, aw, 52f, () =>
            {
                m_banner.SetAlarm(!m_banner.ManualAlarm);
                Soon();
            }, "Sound the alarm", UiKit.SizeSmall);
            m_refreshers.Add(() =>
            {
                bool on = m_banner.ManualAlarm;
                UiKit.SetTabSelected(alarmBtn.B, on);
                alarmBtn.Hint.Text = on ? "Clear the alarm" : "Sound the alarm\nEveryone takes cover or takes up arms";
            });
            UiKit.IconBtn(b, VillagerIcons.Follow, "Followers", rightX + (aw + ag), 8f, aw, 52f, () => { Villager.RecallAll(Player.m_localPlayer); Soon(); }, "Call my followers to me");
            UiKit.IconBtn(b, "piece:" + SettlementBanner.PrefabName + "|piece:fire_pit", "Gather", rightX + 2f * (aw + ag), 8f, aw, 52f, () =>
            {
                Player p = Player.m_localPlayer;
                int n = 0;
                foreach (Villager v in People()) if (Orders.Send(p, v, Orders.Cmd.Gather, AroundBanner(n), ZDOID.None)) n++;
                p.Message(MessageHud.MessageType.Center, n > 0 ? $"Called {n} villager{(n == 1 ? "" : "s")} to the stone" : "None of the villagers here are yours");
                Soon();
            }, "Call all to the stone");
            UiKit.IconBtn(b, VillagerIcons.TabVillagers, "All", rightX + 3f * (aw + ag), 8f, aw, 52f, () =>   // the villager list
            {
                Close();
                RosterWindow.Toggle(Player.m_localPlayer);
            }, "All my villagers");
            UiKit.IconBtn(b, "piece:piece_cartographytable|Wishbone", "Routes", rightX + 4f * (aw + ag), 8f, aw, 52f, () =>
            {
                RouteMemory.Clear(m_banner);
                Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "The villagers here will find their ways again");
                Soon();
            }, "Forget routes\nThe villagers here work out their ways again");

            // this stone's range (the radius of its area), and whether it keeps running while nobody is near
            // (that was only vlg_keeploaded, which still works).
            Text rCap = UiKit.Label(b, "Range", rightX, 140f, 70f, 26f, UiKit.SizeSmall);
            rCap.color = UiKit.Dim;
            Text rVal = UiKit.Label(b, "", rightX + rightW - 64f, 140f, 64f, 26f, UiKit.SizeSmall, TextAnchor.UpperRight);
            int steps = Mathf.RoundToInt((SettlementBanner.MaxRange - SettlementBanner.MinRange) / SettlementBanner.RangeStep);
            Slider range = UiKit.MakeSlider(b, rightX + 72f, 138f, rightW - 72f - 72f, 28f, 0f, steps, RangeStepOf(m_banner.Range), true, v =>
            {
                float r = SettlementBanner.MinRange + v * SettlementBanner.RangeStep;
                rVal.text = $"{r:0} m";
                m_rangeWanted = r;
                m_rangeAt = Time.time + 0.4f; // sent once the handle rests, not at every step of a drag
            });
            UiKit.Hint(range, "How far the settlement reaches from the stone: the ring you see now. Villagers work, fetch and look for chests inside it. Bigger means more to look through.");
            m_refreshers.Add(() =>
            {
                // the slider ends at this stone's tier's range.
                int top = Mathf.Max(1, Mathf.RoundToInt((m_banner.MaxRangeHere - SettlementBanner.MinRange) / SettlementBanner.RangeStep));
                if (!Mathf.Approximately(range.maxValue, top)) range.maxValue = top;
                if (m_rangeAt > 0f) return; // you're moving it
                float r = m_banner.Range;
                range.SetValueWithoutNotify(RangeStepOf(r));
                rVal.text = $"{r:0} m";
            });
            Button keep = UiKit.Switch(b, "Keep running while nobody is near", rightX, 176f, rightW, () =>
            {
                bool off = KeepLoaded.IsOff(m_banner);
                m_banner.NView.InvokeRPC(ZNetView.Everybody, KeepLoaded.Rpc, !off);
                Soon();
            }, "Needs KeepLoadedServer on a dedicated server, or KeepLoadedHost on a hosted world. Off: the settlement stops when nobody is near, and catches up its work when someone comes back.");
            m_refreshers.Add(() => UiKit.SetSwitch(keep, !KeepLoaded.IsOff(m_banner)));

            // Coins.
            Sprite coin = UiKit.GameSprite("coins") ?? UiKit.ItemIcon("Coins");
            UiKit.Icon(b, coin, rightX, 214f, 30f);
            Text coins = UiKit.Label(b, "", rightX + (coin != null ? 40f : 0f), 216f, rightW - 40f, 28f, UiKit.SizeSmall + 1);
            m_refreshers.Add(() =>
            {
                Place.Stock().TryGetValue("Coins", out int c);
                coins.text = $"{UiKit.Col(UiKit.HexOrange, c.ToString())} coins in the settlement chests";
            });

            UiKit.Divider(b, rightX, 252f, rightW);

            // While you were away, and routes.
            UiKit.Inset(b, rightX, 262f, rightW, BodyH - 262f, 0.3f);
            Text away = UiKit.ScrollText(b, rightX + 8f, 268f, rightW - 12f, BodyH - 262f - 12f, UiKit.SizeSmall);
            m_refreshers.Add(() => UiKit.SetScrollText(away, CatchUpText()));

        }

        /// <summary>
        /// The tier card on the Overview: the settlement's tier, its worker limit and range, the checklist for the
        /// next tier (done in green, still needed in red) and the Raise button, which only shows when it's ready.
        /// </summary>
        private void BuildTierCard(Transform b, float x, float y, float w, float h)
        {
            UiKit.Inset(b, x, y, w, h);
            Text title = UiKit.Label(b, "", x + 12f, y + 8f, w - 240f, 32f, UiKit.SizeHeading);
            title.color = UiKit.Orange;
            Text sub = UiKit.Label(b, "", x + 12f, y + 40f, w - 24f, 24f, UiKit.SizeSmall);
            sub.color = UiKit.Dim;
            float colW = (w - 24f) / 2f;
            Text left = UiKit.Label(b, "", x + 12f, y + 68f, colW, h - 74f, UiKit.SizeSmall);
            Text right = UiKit.Label(b, "", x + 12f + colW, y + 68f, colW, h - 74f, UiKit.SizeSmall);
            Button raise = UiKit.Btn(b, "Raise", x + w - 212f, y + 8f, 200f, 42f, () =>
            {
                Tiers.RequestRaise(Player.m_localPlayer, m_banner);
                Soon();
            });
            Text raiseLabel = raise.GetComponentInChildren<Text>();

            m_refreshers.Add(() =>
            {
                if (!Tiers.On)
                {
                    title.text = "Settlement tiers are off";
                    sub.text = "Every job open, no worker limit";
                    left.text = right.text = "";
                    raise.gameObject.SetActive(false);
                    return;
                }
                int t = Tiers.Stored(m_banner);
                int working = Tiers.Workers(m_banner).Count;
                title.text = $"{Tiers.Name(t)}, tier {t + 1} of {Tiers.Top + 1}";
                if (Needs.On) // what workers expect here, and at the next tier
                {
                    string Of(System.Func<int, bool> at) => string.Join(", ", Needs.All.Where(n => at(Needs.TierOf(n))).Select(Needs.NameOf).ToArray());
                    string tip = $"Workers here expect\n{Of(x => x <= t)}";
                    if (t < Tiers.Top) tip += $"\n\nAs a {Tiers.Name(t + 1)} they also expect\n{Of(x => x == t + 1)}";
                    UiKit.Tip(title, tip);
                }
                sub.text = $"{working} of {Tiers.WorkerCap(t)} at work, range up to {Tiers.RangeCap(t):0} m"
                    + (t < Tiers.Top ? $". To become a {Tiers.Name(t + 1)}:" : ". The highest tier; each later boss adds workers.");
                if (t >= Tiers.Top) { left.text = right.text = ""; raise.gameObject.SetActive(false); return; }

                List<Tiers.Item> items = Tiers.Checklist(m_banner, t + 1);
                var l = new StringBuilder();
                var r = new StringBuilder();
                bool ready = true;
                for (int i = 0; i < items.Count; i++)
                {
                    ready &= items[i].Done;
                    string line = (items[i].Done ? UiKit.Col(UiKit.HexGreen, "done") : UiKit.Col(UiKit.HexRed, "needed")) + "  " + items[i].Text;
                    (i < 3 ? l : r).AppendLine(line);
                }
                if (Tiers.ByPrestigeOn) // instead of all of the above
                {
                    Tiers.Item other = Tiers.PrestigeItem(Player.m_localPlayer, m_banner, t + 1);
                    ready |= other.Done;
                    r.AppendLine(UiKit.Col(other.Done ? UiKit.HexGreen : UiKit.HexOrange, other.Done ? "or, done" : "or instead") + "  " + other.Text);
                }
                left.text = l.ToString().TrimEnd();
                right.text = r.ToString().TrimEnd();
                bool may = Tiers.CanRaise(Player.m_localPlayer, m_banner);
                raise.gameObject.SetActive(true);
                raise.interactable = ready && may;
                if (raiseLabel != null) raiseLabel.text = $"Raise to {Tiers.Name(t + 1)}";
                UiKit.Hint(raise, ready && !may ? "Only the stone's builder or someone with villagers working here can raise it."
                    : ready ? "Raise the settlement. A tier never goes down." : Tiers.ByPrestigeOn ? "Finish the checklist, or bring a companion with the prestige it names (following you or at work here)." : "Finish the checklist first.");
            });
        }

        private static float RangeStepOf(float r) => Mathf.Round((r - SettlementBanner.MinRange) / SettlementBanner.RangeStep);

        // the Range slider's value, sent when the handle has rested for a moment.
        private float m_rangeWanted, m_rangeAt = -1f;

        private Vector3 AroundBanner(int i)
        {
            float a = i * 2.4f;
            return Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (2.5f + 0.4f * i);
        }

        private Overview ComputeOverview()
        {
            var o = new Overview();
            List<Villager> people = People();
            o.People = people.Count;
            o.Alarm = RaidAlarm.On(Center, Radius, out Vector3 trouble);
            if (o.Alarm)
            {
                o.AlarmLine = "Raid alarm is on";
                o.AlarmSub = m_banner.ManualAlarm ? "Sounded from this panel" : $"Trouble {Vector3.Distance(trouble, Center):0} m from the stone";
            }
            else
            {
                o.AlarmLine = "No raid alarm";
                o.AlarmSub = "Guards keep to their shifts and workers keep working";
            }

            List<string> problems = o.Problems;
            foreach (Villager v in people)
            {
                if (v.IsDown) { o.Down++; problems.Add(UiKit.Col(UiKit.HexRed, $"{v.VName} is knocked out, {KnockOut.SecondsLeft(v):0} s left to help them up")); }
                if (v.m_food.IsHungry) { o.Hungry++; problems.Add(UiKit.Col(UiKit.HexYellow, $"{v.VName} has nothing to eat")); }
                if (v.IdleSince >= 0f && v.CurrentMode == Villager.Mode.Work)
                {
                    o.Idle++;
                    float s = Time.time - v.IdleSince;
                    if (s > 60f) problems.Add($"{v.VName} has had nothing to do for {s / 60f:0} min{(v.Status.Length > 0 ? ": " + v.Status : "")}");
                }
                if (v.m_pose != null && v.m_pose.LyingDown) o.Asleep++;
                if (v.CurrentMode == Villager.Mode.Work && Houses.BedOf(v) == null) o.Homeless++;
                if (v.CurrentMode == Villager.Mode.Work && v.EveningsOff && v.Shifts.Evening >= 0) problems.Add(UiKit.Col(UiKit.HexYellow, $"{v.VName} is too unhappy to work evenings"));
                if (v.Holds(Villager.JobType.Guard) && Patrol.HasRoute(v))
                {
                    Patrol.Resolve(Patrol.Points(v), out int missing);
                    if (missing > 0) problems.Add($"{v.VName}'s patrol route has {missing} missing point{(missing == 1 ? "" : "s")}");
                }
            }

            if (NightWatch.Missing(Center, Radius))
                problems.Add(UiKit.Col(UiKit.HexRed, $"Nobody is on the night watch: everyone here is unhappier for it ({-NightWatch.Penalty:0}). Click the moon beside a villager on the Villagers tab"));

            Settlement place = Place;
            if (!place.HasRole(RoleSign.Role.Storehouse)) problems.Add("No Storehouse sign: workers store in any chest and use the config's stock targets");
            if (!place.HasRole(RoleSign.Role.Tavern)) problems.Add("No Tavern sign: cooks keep the config's meals");
            else // the Tavern wants a dining table
            {
                bool table = false;
                foreach (RoleSign sign in place.Signs) if (sign && sign.CurrentRole == RoleSign.Role.Tavern && sign.TableCount > 0) { table = true; break; }
                if (!table) problems.Add("The Tavern wants a dining table: until there's one, hungry workers look through every chest for food");
            }
            if (o.Homeless > 0) problems.Add($"{o.Homeless} worker{(o.Homeless == 1 ? " has" : "s have")} no bed (put beds in a House or the Tavern)");
            int full = place.Chests().Count(c => c && c.GetInventory() != null && c.GetInventory().GetEmptySlots() == 0);
            if (full > 0) problems.Add($"{full} chest{(full == 1 ? " is" : "s are")} full");

            // where villagers keep getting stuck.
            foreach (string t in RouteMemory.TroubleLines(m_banner, 3)) problems.Add("Villagers keep getting stuck " + t);

            place.Stock().TryGetValue("Coins", out o.Coins);
            return o;
        }

        private string CatchUpText()
        {
            string s = CatchUp.Summary(m_banner.NView);
            return UiKit.Col(UiKit.HexOrange, "<b>While you were away</b>") + "\n" +
                   (s.Length > 0 ? s : UiKit.Col(UiKit.HexDim, "Nothing yet. This fills in after you come back from a trip of a quarter day or more.")) +
                   "\n\n" + UiKit.Col(UiKit.HexOrange, "<b>Routes</b>") + "\n" +
                   (VillagerConfig.RouteMemory.Value ? RouteMemory.Describe(m_banner) : UiKit.Col(UiKit.HexDim, "Route memory is off"));
        }

        // ---------- Villagers ----------

        private void BuildVillagers()
        {
            List<Villager> people = People();
            List<Roster.Entry> fallen = Fallen();
            if (people.Count == 0 && fallen.Count == 0)
            {
                UiKit.Inset(m_body, 0f, 0f, BodyW, 90f);
                UiKit.Tip(UiKit.Label(m_body, "Nobody lives here yet", 20f, 18f, BodyW - 40f, 60f, UiKit.SizeBody),
                    "Bring a companion inside the stone's area, then choose Work here in their panel (E) or on the companion wheel");
                return;
            }
            const float rowH = 76f, gap = 4f;   // one roomy line per villager, details on hover
            const float headH = 36f;
            const float listH = BodyH - 10f - headH;
            BuildShiftCounts(m_body);
            Hugin.Tip(Hugin.Shifts);
            RectTransform content = UiKit.ScrollArea(m_body, 0f, headH, BodyW, listH, out m_scroll);
            float rowW = BodyW - 18f;
            int row = 0;
            foreach (Villager v in people)
            {
                Transform r = UiKit.Group(content, 0f, row * (rowH + gap), rowW, rowH);
                BuildRow(r, v, rowW, rowH);
                row++;
            }
            // the fallen, with the Raise button while they wait.
            float y = row * (rowH + gap);
            const float fallenH = 64f;
            foreach (Roster.Entry e in fallen)
            {
                Transform r = UiKit.Group(content, 0f, y, rowW, fallenH);
                BuildFallenRow(r, e, rowW, fallenH);
                y += fallenH + gap;
            }
            UiKit.SetContentHeight(content, y);
        }

        /// <summary>Over the list: how many work by day, in the evening and at night, with who does what on hover.</summary>
        private void BuildShiftCounts(Transform t)
        {
            float x = 6f;
            foreach (Villager.Slot s in ShiftUi.Three)
            {
                Villager.Slot slot = s;
                Image mark = UiKit.Icon(t, ShiftUi.Mark(slot), x, 3f, 26f);
                mark.raycastTarget = false;
                Text n = UiKit.Label(t, "", x + 32f, 5f, 230f, 26f, UiKit.SizeSmall + 1);
                HoverHint tip = UiKit.Tip(n, "");
                m_refreshers.Add(() =>
                {
                    List<Villager> people = People();
                    int count = ShiftUi.Count(people, slot);
                    bool wanted = slot == Villager.Slot.Night && count == 0 && NightWatch.Missing(Center, Radius);
                    string words = slot == Villager.Slot.Day ? "by day" : slot == Villager.Slot.Evening ? "in the evening" : "on the night watch";
                    string line = wanted ? UiKit.Col(UiKit.HexRed, $"Nobody {words}") : $"{count} {words}";
                    if (n.text != line) n.text = line;
                    tip.Set(ShiftUi.Name(slot), ShiftUi.Who(people, slot) + (wanted ? $"\nEveryone here is unhappier without a night guard ({-NightWatch.Penalty:0})\nClick the moon beside a villager" : ""));
                });
                x += 270f;
            }
        }

        /// <summary>One of the fallen: who, what they did, and Raise (paid by you, from your coins) or when they're back.</summary>
        private void BuildFallenRow(Transform r, Roster.Entry e, float rowW, float rowH)
        {
            UiKit.Inset(r, 0f, 0f, rowW, rowH, 0.3f);
            Text name = UiKit.Label(r, $"<b>{e.Name}</b> (fallen)", 14f, 6f, 420f, 28f, 19);
            name.color = UiKit.Red;
            string job = Villager.JobName((Villager.JobType)Mathf.Clamp(e.Job, 0, Villager.JobCount - 1));
            string what = e.HasHome ? job : "follower, stands up beside you";
            Text line = UiKit.Label(r, $"{what}, {Roster.BackIn(e)}", 14f, 34f, 520f, 24f, UiKit.SizeSmall);
            line.color = UiKit.Dim;
            if (!e.Waiting) return;
            if (e.HasHome && Faith.SiteSign(Center, Radius) != null && PriestJob.AnyWho(Center, Radius, Faith.MayPray))
                UiKit.Label(r, $"or free at the {Faith.Titles(Faith.StyleIn(Center, Radius)).Job}'s dusk rite", rowW - 470f, 34f, 260f, 24f, UiKit.SizeSmall - 1).color = UiKit.Dim;
            long su = e.SpiritUser, si = e.SpiritId;
            int cost = e.RaiseCost;
            string who = e.Name;
            UiKit.Btn(r, $"Raise ({cost} coins)", rowW - 200f, 12f, 188f, 40f, () =>
            {
                Respawner.AskRaise(Player.m_localPlayer, su, si, cost, who);
                Roster.Ask(Player.m_localPlayer);
                Soon();
            }, UiKit.SizeSmall);
        }

        /// <summary>The villager panel of one of your villagers, from a button instead of the panel key.</summary>
        internal static void OpenVillager(Villager v)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            if (v == null || !v.IsValid) { p.Message(MessageHud.MessageType.Center, "That villager isn't near you"); return; }
            if (!v.IsMine(p)) { p.Message(MessageHud.MessageType.Center, $"{v.VName} works for {v.OwnerName}"); return; }
            Close();
            RosterWindow.Close();
            if (!VillagerPanel.Open(v)) p.Message(MessageHud.MessageType.Center, "The villager panel couldn't open (see the log)");
        }

        /// <summary>
        /// A villager's row, kept to what reads at a glance: their portrait (click: their panel), the name in
        /// orange, job and level under it, a thin health bar and one mark for what needs you (knocked out, hungry, idle,
        /// called). Everything else (all their jobs, their role, what they're doing, their food) is on the name's hover;
        /// the rest of their settings are on their panel. On the right: Day, Evening, Night, Call, Work here or Stop work,
        /// Bed, and a guard's Route, as slots.
        /// </summary>
        private void BuildRow(Transform r, Villager v, float rowW, float rowH)
        {
            // the row on a dark slot, as Haldor's store draws each of its rows.
            UiKit.Inset(r, 0f, 0f, rowW, rowH, 0.3f);

            const float face = 60f;
            var faceBtn = new UiKit.IconButton(r, null, "Open", 4f, (rowH - face) / 2f, face, face, () => OpenVillager(v), $"Open {v.VName}'s villager panel", UiKit.SizeSmall);
            const float tx = face + 18f;
            Text name = UiKit.Label(r, "", tx, 8f, 380f, 28f, 20);
            name.color = UiKit.Orange;
            HoverHint nameTip = UiKit.Tip(name, "");
            Text job = UiKit.Label(r, "", tx, 36f, 490f, 22f, UiKit.SizeSmall);
            var hp = new UiKit.Bar(r, tx, 60f, 180f, 5f, UiKit.HealthColor(1f));
            Image mark = UiKit.Icon(r, null, tx + 196f, 50f, 22f);
            mark.raycastTarget = true;
            HoverHint markTip = UiKit.Hint(mark, "");

            m_refreshers.Add(() =>
            {
                if (!v)
                {
                    name.text = "(gone)";
                    job.text = "";
                    mark.gameObject.SetActive(false);
                    return;
                }
                if (name.text != v.FullName) name.text = v.FullName;
                faceBtn.Set(VillagerIcons.For(v), "Open");
                string level = Leveling.On ? Leveling.Label(v, false) : "";
                job.text = v.ShiftText(false) + (level.Length > 0 ? "   " + UiKit.Col(UiKit.HexDim, level) : "")
                           + (v.CurrentMode != Villager.Mode.Work ? "   " + UiKit.Col(UiKit.HexDim, ModeName(v)) : "");
                float max = v.m_humanoid.GetMaxHealth();
                float frac = max > 0f ? v.m_humanoid.GetHealth() / max : 0f;
                hp.Set(frac, UiKit.HealthColor(frac));

                var foods = v.m_food.Current();
                string eats = string.Join(", ", foods.Select(f => UiKit.ItemName(f.Item) + $" ({f.Frac * 100f:0}%)"));
                string status = v.Status;
                nameTip.Set(v.FullName, StripTags(JobText(v)) + (status.Length > 0 ? "\n" + status : "")
                    + $"\nHealth {v.m_humanoid.GetHealth():0}/{max:0}" + (eats.Length > 0 ? "\nEating: " + eats : "\nNothing eaten"));

                string flags = StripTags(FlagText(v));
                Sprite icon = MarkIcon(v);
                bool on = icon != null;
                if (mark.gameObject.activeSelf != on) mark.gameObject.SetActive(on);
                if (on) { if (mark.sprite != icon) mark.sprite = icon; markTip.Set(flags.Length > 0 ? char.ToUpper(flags[0]) + flags.Substring(1) : "", ""); }
            });

            ButtonsFor(r, v, rowW, (rowH - 48f) / 2f);
        }

        /// <summary>The one mark on a villager's row: the most pressing thing about them, or none.</summary>
        private static Sprite MarkIcon(Villager v)
        {
            if (v.IsDown) return VillagerIcons.Item("Club");
            if (v.m_food.IsHungry) return VillagerIcons.Item("CookedMeat");
            if (Orders.GatherActive(v, out _)) return VillagerIcons.Piece(SettlementBanner.PrefabName) ?? VillagerIcons.Piece("piece_banner01");
            if (v.IdleSince >= 0f && v.CurrentMode == Villager.Mode.Work && Time.time - v.IdleSince > 30f) return VillagerIcons.Piece("piece_chair");
            return null;
        }

        private static string StripTags(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "<[^>]+>", "");

        /// <summary>
        /// The row's buttons, right-aligned slots: Day and Evening (the picker), Night (a switch), Call, Work here or Stop
        /// work, Bed, and a guard's Route. Whom they help and the fighting role are on the villager's panel.
        /// </summary>
        private void ButtonsFor(Transform parent, Villager v, float rowW, float y)
        {
            // you, asked for at each click: the page outlives the player it was built for (after you die you're a new one)
            Player Me() => Player.m_localPlayer;
            void Tell(string what) => Me()?.Message(MessageHud.MessageType.Center, what);
            const float S = 48f, step = 54f;
            bool guard = v.Holds(Villager.JobType.Guard);
            int n = guard ? 8 : 7;
            float x0 = rowW - n * step + 6f - 6f;
            int k = 0;
            float X() => x0 + (k++) * step;

            PartyUi.Make(parent, () => v, X(), y, S, Soon, out Action mark); // your companion, or not
            mark();
            m_refreshers.Add(mark);
            foreach (Villager.Slot s in ShiftUi.Three)
            {
                Villager.Slot slot = s;
                ShiftUi.Make(parent, () => v, slot, X(), y, S, b => OpenJobPicker(v, slot), Soon, out Action refresh);
                refresh();
                m_refreshers.Add(refresh);
            }
            UiKit.IconBtn(parent, "piece:" + SettlementBanner.PrefabName + "|piece:piece_banner01", "Call", X(), y, S, S, () =>
            {
                if (Orders.Send(Me(), v, Orders.Cmd.Gather, AroundBanner(0), ZDOID.None)) Tell($"{v.VName} is coming to the stone");
                else Tell($"{v.VName} works for {v.OwnerName}");
                Soon();
            }, $"Call {v.VName}\nTo the settlement stone for 20 s");
            bool working = v.CurrentMode == Villager.Mode.Work;
            UiKit.IconBtn(parent, working ? VillagerIcons.Wait : VillagerIcons.WorkHere, working ? "Stop work" : "Work here", X(), y, S, S, () =>
            {
                v.RequestMode(Me(), v.CurrentMode == Villager.Mode.Work ? Villager.Mode.Wait : Villager.Mode.Work);
                Soon();
            }, working ? $"Stop work\n{v.VName} waits where they stand" : $"Work here\n{v.VName} starts their jobs at this settlement");
            UiKit.IconBtn(parent, VillagerIcons.Bed, "Bed", X(), y, S, S, () =>
            {
                Close();
                Houses.StartMove(Me(), v);
            }, $"Bed\nPick one for {v.VName} (the panel closes and you point at a bed)");
            if (guard)
            {
                UiKit.IconBtn(parent, "piece:guard_stone|SpearFlint", "Route", X(), y, S, S, () =>
                {
                    if (!v.IsMine(Me())) { Tell($"{v.VName} works for {v.OwnerName}"); return; }
                    Close();
                    Patrol.StartOrCancel(Me(), v);
                }, Patrol.HasRoute(v) ? "Patrol route\nWalk a new one, or cancel the one being made" : "Patrol route\nWalk one for them to follow");
            }
        }

        private static string JobText(Villager v)
        {
            string jobText = v.ShiftText();
            if (v.CurrentMode != Villager.Mode.Work) jobText += ", " + ModeName(v);
            else jobText += v.Phase == Routine.Phase.Sleep ? ", in bed now" : v.Phase == Routine.Phase.Evening && !v.OnDuty(Villager.JobType.Bard) ? ", off for the evening" : ", now " + Villager.JobName(v.ActiveJob);

            string extra = CombatRole.Label(v);
            if (Leveling.On) extra = Leveling.Label(v, false) + ", " + extra;
            if (v.Holds(Villager.JobType.Guard))
                extra += (Patrol.HasRoute(v) ? $", route of {Patrol.Points(v).Count}" : ", no route");
            return jobText + "   " + UiKit.Col(UiKit.HexDim, extra);
        }

        private static string FlagText(Villager v)
        {
            var flags = new List<string>();
            if (v.IsDown) flags.Add(UiKit.Col(UiKit.HexRed, $"knocked out, {KnockOut.SecondsLeft(v):0} s"));
            if (v.m_pose != null && v.m_pose.LyingDown) flags.Add("in bed");
            if (v.m_food.IsHungry) flags.Add(UiKit.Col(UiKit.HexYellow, "hungry"));
            if (v.IdleSince >= 0f && v.CurrentMode == Villager.Mode.Work) flags.Add($"idle {Time.time - v.IdleSince:0} s");
            if (v.m_brain != null && v.m_brain.Far) flags.Add("far from players");
            if (Orders.GatherActive(v, out _)) flags.Add(UiKit.Col(UiKit.HexOrange, "called"));
            Player me = Player.m_localPlayer;
            if (me != null && !v.IsMine(me)) flags.Add($"works for {v.OwnerName}");
            return string.Join(", ", flags);
        }

        // ---------- Stock ----------

        private void BuildStock()
        {
            Transform b = m_body;
            const float leftW = 620f, rightX = 644f, rightW = BodyW - 644f;
            Settlement place = Place;

            // Targets, shortages first, each with its icon and a bar.
            Dictionary<string, int> targets = place.Targets(out string from);
            Text head = UiKit.Heading(b, "", 0f, 0f, leftW);
            m_refreshers.Add(() =>
            {
                place.Targets(out string f);
                head.text = "Stock targets  " + UiKit.Col(UiKit.HexDim, $"<size={UiKit.SizeSmall}>from {f}</size>");
            });
            if (targets.Count == 0)
            {
                UiKit.Inset(b, 0f, 36f, leftW, 70f);
                UiKit.Tip(UiKit.Label(b, "None set", 16f, 50f, leftW - 32f, 50f), "Put up a Storehouse sign and edit its stock targets, or set them in the config");
            }
            else
            {
                Dictionary<string, int> stock0 = place.Stock();
                List<string> order = targets.Keys.OrderBy(k =>
                {
                    stock0.TryGetValue(k, out int have);
                    return targets[k] > 0 ? have / (float)targets[k] : 1f;
                }).ToList();
                RectTransform content = UiKit.ScrollArea(b, 0f, 36f, leftW, BodyH - 36f, out m_scroll);
                float cellW = (leftW - 18f - 8f) / 2f;
                const float cellH = 60f, cg = 8f;
                for (int i = 0; i < order.Count; i++)
                {
                    string key = order[i];
                    Transform c = UiKit.Group(content, (i % 2) * (cellW + cg), (i / 2) * (cellH + cg), cellW, cellH);
                    UiKit.Inset(c, 0f, 0f, cellW, cellH, 0.38f);
                    Sprite icon = UiKit.ItemIcon(key);
                    UiKit.Icon(c, icon, 8f, 8f, 44f);
                    float tx = icon != null ? 60f : 12f;
                    UiKit.Label(c, UiKit.ItemName(key), tx, 6f, cellW - tx - 8f, 24f, UiKit.SizeSmall + 1);
                    Text count = UiKit.Label(c, "", tx, 32f, 90f, 22f, UiKit.SizeSmall - 1);
                    var bar = new UiKit.Bar(c, tx + 92f, 38f, cellW - tx - 104f, 11f, UiKit.Green);
                    m_refreshers.Add(() =>
                    {
                        Dictionary<string, int> stock = place.Stock();
                        stock.TryGetValue(key, out int have);
                        targets.TryGetValue(key, out int want);
                        float frac = want > 0 ? have / (float)want : 1f;
                        Color col = frac >= 1f ? UiKit.Green : frac >= 0.5f ? UiKit.Yellow : UiKit.Red;
                        count.text = $"{have} / {want}";
                        count.color = col;
                        bar.Set(frac, col);
                    });
                }
                UiKit.SetContentHeight(content, ((order.Count + 1) / 2) * (cellH + cg));
            }

            // What the chests hold most of.
            UiKit.Heading(b, "Most in the chests", rightX, 0f, rightW);
            const int slots = 8;
            const float slotH = 30f;
            var slotIcons = new Image[slots];
            var slotNames = new Text[slots];
            var slotCounts = new Text[slots];
            UiKit.Inset(b, rightX, 34f, rightW, slots * slotH + 12f, 0.3f);
            for (int i = 0; i < slots; i++)
            {
                float y = 40f + i * slotH;
                slotIcons[i] = UiKit.Icon(b, null, rightX + 8f, y, 26f);
                slotNames[i] = UiKit.Label(b, "", rightX + 42f, y + 3f, rightW - 140f, 24f, UiKit.SizeSmall + 1);
                slotCounts[i] = UiKit.Label(b, "", rightX + rightW - 100f, y + 3f, 90f, 24f, UiKit.SizeSmall + 1, TextAnchor.UpperRight);
                slotCounts[i].color = UiKit.Orange;
            }
            m_refreshers.Add(() =>
            {
                Dictionary<string, int> stock = place.Stock();
                Dictionary<string, int> tg = place.Targets(out _);
                List<KeyValuePair<string, int>> top = stock.Where(kv => !tg.ContainsKey(kv.Key)).OrderByDescending(kv => kv.Value).Take(slots).ToList();
                for (int i = 0; i < slots; i++)
                {
                    bool on = i < top.Count;
                    Sprite s = on ? UiKit.ItemIcon(top[i].Key) : null;
                    slotIcons[i].sprite = s;
                    slotIcons[i].gameObject.SetActive(s != null);
                    slotNames[i].text = on ? UiKit.ItemName(top[i].Key) : (i == 0 ? UiKit.Col(UiKit.HexDim, "The chests are empty") : "");
                    slotCounts[i].text = on ? top[i].Value.ToString() : "";
                }
            });

            // Made while away.
            float ay = 34f + slots * slotH + 22f;
            UiKit.Heading(b, "Made per day while you're away", rightX, ay, rightW, UiKit.SizeBody + 1);
            Text made = UiKit.Label(b, "", rightX, ay + 30f, rightW, 64f, UiKit.SizeSmall - 1);
            made.color = UiKit.Dim;
            m_refreshers.Add(() => made.text = VillagerConfig.CatchUp.Value ? VillagerConfig.CatchUpOutput.Value : "Catch-up is off");

            // the buildings' lists, one icon each; greyed when no such building has a sign yet.
            RoleSign.Role[] roles = { RoleSign.Role.Storehouse, RoleSign.Role.Tavern, RoleSign.Role.Brewery, RoleSign.Role.Market, RoleSign.Role.Blacksmith, RoleSign.Role.Tannery };
            const float bw = 64f, bh = 54f;
            float gap = (rightW - roles.Length * bw) / (roles.Length - 1);
            float y0 = BodyH - bh - 24f;
            UiKit.Heading(b, "Building lists", rightX, y0 - 34f, rightW, UiKit.SizeBody + 1);
            for (int i = 0; i < roles.Length; i++)
            {
                RoleSign.Role role = roles[i];
                RoleSign sign = place.Signs.FirstOrDefault(x => x && x.CurrentRole == role);
                float x0 = rightX + i * (bw + gap);
                string what = RoleSign.ListAction(role);
                string hint = sign != null ? "Open the " + what.ToLowerInvariant() : $"{what}: put up a {RoleSign.RoleName(role)} sign first";
                var ib = new UiKit.IconButton(b, VillagerIcons.Find(BuildingWindow.MenuIcon(role)), RoleSign.RoleName(role), x0, y0, bw, bh, () =>
                {
                    RoleSign sg = Place.Signs.FirstOrDefault(x => x && x.CurrentRole == role);
                    if (sg == null)
                    {
                        Player.m_localPlayer?.Message(MessageHud.MessageType.Center, $"Put up a {RoleSign.RoleName(role)} sign first");
                        return;
                    }
                    Close();
                    if (!sg.EditList()) Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "You can't change that sign here (a ward keeps you out)");
                }, hint, UiKit.SizeSmall - 2);
                ib.Dim(sign == null);
                Text cap = UiKit.Label(b, RoleSign.RoleName(role), x0 - 8f, y0 + bh + 2f, bw + 16f, 20f, UiKit.SizeSmall - 3, TextAnchor.UpperCenter);
                cap.color = sign != null ? UiKit.Beige : UiKit.Dim;
            }
        }

        // ---------- Buildings ----------

        private void BuildBuildings()
        {
            Settlement place = Place;
            List<RoleSign> signs = place.Signs.Where(s => s).OrderBy(s => (int)s.CurrentRole).ThenBy(s => Vector3.Distance(s.transform.position, Center)).ToList();
            if (signs.Count == 0)
            {
                UiKit.Inset(m_body, 0f, 0f, BodyW, 90f);
                UiKit.Tip(UiKit.Label(m_body, "No building signs yet", 20f, 18f, BodyW - 40f, 60f),
                    "Put a building sign inside each building and press E on it to pick what it is");
                return;
            }

            // one short row per building: icon, name, distance, connected pieces, chests, beds, who lives here.
            // The role steps with the arrows; everything else (size, outline, pickup, patrol) is on the sign's own window.
            float rowW = BodyW - 18f;
            const float rowH = 46f, rg = 6f, headH = 26f;
            const float xName = 50f, xDist = 290f, xPieces = 360f, xChests = 440f, xBeds = 510f, xLives = 570f;
            float xRole = rowW - 142f, xMenu = rowW - 58f;
            string[] heads = { "Building", "Distance", "Pieces", "Chests", "Beds", "Lives here", "Role" };
            float[] hx = { xName, xDist, xPieces, xChests, xBeds, xLives, xRole };
            for (int k = 0; k < heads.Length; k++)
                UiKit.Label(m_body, heads[k], hx[k], 2f, 120f, 22f, UiKit.SizeSmall - 1).color = UiKit.Dim;

            RectTransform content = UiKit.ScrollArea(m_body, 0f, headH, BodyW, BodyH - headH, out m_scroll);
            int shown = Mathf.Min(signs.Count, 60);
            for (int i = 0; i < shown; i++)
            {
                RoleSign s = signs[i];
                Transform c = UiKit.Group(content, 0f, i * (rowH + rg), rowW, rowH);
                UiKit.Inset(c, 0f, 0f, rowW, rowH, 0.38f);
                Image icon = UiKit.Icon(c, VillagerIcons.Building(s.CurrentRole), 6f, 5f, 36f);
                Text name = UiKit.Label(c, "", xName, 12f, xDist - xName - 8f, 26f, UiKit.SizeBody);
                name.color = UiKit.Orange;
                Text dist = UiKit.Label(c, "", xDist, 12f, 66f, 26f, UiKit.SizeSmall);
                Text pieces = UiKit.Label(c, "", xPieces, 12f, 76f, 26f, UiKit.SizeSmall);
                Text chests = UiKit.Label(c, "", xChests, 12f, 66f, 26f, UiKit.SizeSmall);
                Text beds = UiKit.Label(c, "", xBeds, 12f, 56f, 26f, UiKit.SizeSmall);
                Text lives = UiKit.Label(c, "", xLives, 12f, xRole - xLives - 8f, 26f, UiKit.SizeSmall);
                Button prev = UiKit.Btn(c, "<", xRole, 7f, 34f, 32f, () => Step(s, -1), UiKit.SizeSmall);
                Button next = UiKit.Btn(c, ">", xRole + 40f, 7f, 34f, 32f, () => Step(s, 1), UiKit.SizeSmall);
                UiKit.Hint(prev, "Change what this building is (back)");
                UiKit.Hint(next, "Change what this building is (on)");
                Button menu = null;
                if (RoleSign.HasList(s.CurrentRole))
                {
                    RoleSign.Role r0 = s.CurrentRole;
                    menu = UiKit.IconBtn(c, BuildingWindow.MenuIcon(r0), RoleSign.ListAction(r0), xMenu, 3f, 52f, 40f, () =>
                    {
                        if (!s) return;
                        Close();
                        if (!s.EditList()) Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "You can't change that sign here (a ward keeps you out)");
                    }, "Open the " + RoleSign.ListAction(r0).ToLowerInvariant());
                }
                RoleSign.Role built = s.CurrentRole;
                m_refreshers.Add(() =>
                {
                    if (!s) { name.text = "(gone)"; dist.text = pieces.text = chests.text = beds.text = lives.text = ""; return; }
                    if (s.CurrentRole != built) { Soon(); built = s.CurrentRole; }
                    Sprite sp = VillagerIcons.Building(s.CurrentRole);
                    if (icon.sprite != sp) { icon.sprite = sp; icon.gameObject.SetActive(sp != null); }
                    string named = s.BuildingName.Length > 0 ? $" \"{s.BuildingName}\"" : "";
                    name.text = $"<b>{RoleSign.RoleName(s.CurrentRole)}</b>{named}";
                    dist.text = $"{Vector3.Distance(s.transform.position, Center):0} m";
                    try
                    {
                        pieces.text = s.PieceCount.ToString();
                        chests.text = s.ChestCount.ToString();
                        beds.text = s.BedCount.ToString();
                        List<string> who = Houses.ResidentNames(s);
                        lives.text = who.Count == 0 ? (s.BedCount > 0 ? UiKit.Col(UiKit.HexDim, "nobody yet") : "")
                            : who.Count <= 3 ? string.Join(", ", who) : string.Join(", ", who.Take(3)) + $" and {who.Count - 3} more";
                    }
                    catch (Exception e) { lives.text = "(couldn't read: " + e.Message + ")"; }
                    if (menu != null) menu.gameObject.SetActive(RoleSign.HasList(s.CurrentRole));
                });
            }
            float h = shown * (rowH + rg);
            if (signs.Count > shown)
            {
                Text more = UiKit.Label(content, $"and {signs.Count - shown} more", 0f, h, 300f, 26f, UiKit.SizeSmall);
                more.color = UiKit.Dim;
                h += 30f;
            }
            UiKit.SetContentHeight(content, h);
        }

        private void Step(RoleSign s, int by)
        {
            if (!s) return;
            s.StepRole(Player.m_localPlayer, by); // says so itself when a ward keeps you out
            Soon();
        }

    }
}
