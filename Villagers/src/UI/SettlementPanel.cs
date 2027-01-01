using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The settlement's window: E on its stone, the settlement tab beside your pack, or the panel key inside it.
    /// Six tabs, each with its groups at the left, the things in the middle and the picked one at the right: Overview,
    /// Villagers, Buildings, Stock, Requests and Map, with the Tree as a seventh while the tech tree is on. What it shows is read from what villagers and buildings already
    /// keep; what it sets goes the same way as anywhere else, so the same rules apply.
    /// </summary>
    internal partial class SettlementPanel : KitWindow<SettlementPanel>
    {
        private enum Tab { Overview, Villagers, Buildings, Stock, Requests, Map, Tree }
        private static readonly string[] TabNames = { "Overview", "Villagers", "Buildings", "Stock", "Requests", "Map", "Tree" };

        private SettlementBanner m_banner;
        private Tab m_tab;
        private readonly string[] m_group = { "needs", "all", "all", "all", "wait", "all", "all" };
        private readonly string[] m_pick = new string[7];
        private Villager m_talker;   // the worker you opened it from, who answers at the top of the requests

        private static Player Me => Player.m_localPlayer;
        private static void Say(string s) => Me?.Message(MessageHud.MessageType.Center, s);

        // ---------- opening and closing ----------

        public static bool Open(SettlementBanner banner)
        {
            if (banner == null || !VillagerConfig.ShowSettlementPanel.Value) return false;
            if (Shown != null && Shown.m_banner == banner) return true;
            Roster.Ask(Me);
            if (Open("VLG_SettlementPanel", "settlement's window", true, w => w.m_banner = banner) == null) return false;
            if (Tree.On && Tree.Kept(banner).Owned.Count == 1 && Tree.Left(banner) > 0) Hugin.Tip(Hugin.Tree); // a new one, with only the House
            return true;
        }

        /// <summary>
        /// What others ask of a Blacksmith, Cook or Brewer: their settlement's Requests tab. False when they don't fill
        /// requests or no stone covers them.
        /// </summary>
        public static bool OpenRequests(Villager v)
        {
            if (v == null || !VillagerConfig.VillagerRequests.Value || !v.FillsRequests(out RequestKind kind)) return false;
            SettlementBanner b = (v.HasHome ? SettlementBanner.FindAtHome(v.HomePos) : null) ?? SettlementBanner.FindCovering(v.transform.position);
            if (b == null || !Open(b) || Shown == null) return false;
            Shown.m_talker = v;
            Shown.GoTo(Tab.Requests, KindIds[(int)kind]);
            return true;
        }

        /// <summary>On its Stock tab, where anything can be given an amount to make.</summary>
        public static void OpenStock(SettlementBanner b, string group = "all") => OpenAt(b, Tab.Stock, group);

        /// <summary>On its map, at the work areas of one kind; where to learn about making one when there are none.</summary>
        public static void OpenAreas(SettlementBanner b, AreaMarker.Kind kind) => OpenAt(b, Tab.Map, AreasOf(b, kind) > 0 ? AreaIds[Array.IndexOf(AreaKinds, kind)] : "new");

        /// <summary>On who stands the night watch.</summary>
        public static void OpenNight(SettlementBanner b) => OpenAt(b, Tab.Villagers, "night");

        /// <summary>On its list of villagers, with this one picked.</summary>
        public static void OpenOn(SettlementBanner b, Villager v) => OpenAt(b, Tab.Villagers, "all", v != null && v.IsValid ? v.Zdo.m_uid.ToString() : null);

        private static void OpenAt(SettlementBanner b, Tab t, string group, string pick = null)
        {
            if (Open(b) && Shown != null) Shown.GoTo(t, group, pick);
        }

        internal static int AreasOf(SettlementBanner b, AreaMarker.Kind kind) => b == null ? 0 : AreaMarker.All.Count(m =>
            m && m.IsValid && m.m_kind == kind && Geo.FlatLen(m.transform.position - b.transform.position) <= AreaMarker.RangeFor(kind, b.Range) + m.Radius);

        /// <summary>
        /// From a building's sign: the map, ready to draw that building's outline. False (with a message) when the sign
        /// isn't inside a settlement.
        /// </summary>
        public static bool OpenDrawing(RoleSign s)
        {
            if (s == null || !s.IsValid || !PrivateArea.CheckAccess(s.transform.position)) return false;
            SettlementBanner banner = SettlementBanner.FindCovering(s.transform.position);
            if (banner == null) { Say("Not in a settlement"); return false; }
            if (!Open(banner) || Shown == null) return false;
            Shown.GoTo(Tab.Map, "draw");
            Shown.StartDrawing(s);
            return true;
        }

        /// <summary>The panel key: closes the window, or opens it for the settlement you're standing in.</summary>
        public static void Toggle(Player p)
        {
            if (IsOpen) { Close(); return; }
            SettlementBanner b = SettlementBanner.FindCovering(p.transform.position);
            if (b == null) { p.Message(MessageHud.MessageType.Center, "Not in a settlement"); return; }
            if (!Open(b)) p.Message(MessageHud.MessageType.Center, "The settlement's window couldn't open (see the log)");
        }

        /// <summary>One of your villagers' own window, from a list.</summary>
        internal static void OpenVillager(Villager v)
        {
            if (Me == null) return;
            if (v == null || !v.IsValid) { Say("That villager isn't near you"); return; }
            if (!v.IsMine(Me)) { Say($"{v.VName} works for {v.OwnerName}"); return; }
            Close();
            CompanionsWindow.Close();
            if (!VillagerPanel.Open(v)) Say("Window failed (see the log)");
        }

        /// <summary>The stone's ring shows while its range is on screen, so it follows the slider.</summary>
        internal static bool ShowsRing(SettlementBanner b) => b != null && Shown != null && Shown.m_banner == b;

        protected override bool Wide => true;
        protected override float Every => 1f;
        protected override bool ClosesWithInventory => false;

        protected override bool StillWanted(Player p) =>
            m_banner != null && Vector3.Distance(p.transform.position, m_banner.transform.position) <= m_banner.Range + 30f;

        private void GoTo(Tab t, string group, string pick = null)
        {
            if (t != m_tab) ClearFind();
            m_tab = t;
            m_group[(int)t] = group;
            m_pick[(int)t] = pick;
            KitWindows.Changed();
        }

        // ---------- what it shows ----------

        private string Group => m_group[(int)m_tab];
        private string Pick { get => m_pick[(int)m_tab]; set => m_pick[(int)m_tab] = value; }

        protected override void Describe(Page page)
        {
            int tier = Tiers.Stored(m_banner);
            List<Villager> people = People();
            List<Roster.Entry> far = Far();
            int all = people.Count + far.Count;
            int working = people.Count(v => v.CurrentMode == Villager.Mode.Work) + far.Count(e => e.Mode == (int)Villager.Mode.Work);
            page.Id = m_tab + Group;
            page.Icon = VillagerIcons.Piece(SettlementBanner.PrefabName) ?? VillagerIcons.Piece("piece_banner01");
            string kind = Tiers.On ? Tiers.Name(tier) : "Settlement", name = m_banner.GivenName;
            page.Title = name.Length > 0 ? name : kind;
            page.Sub = (name.Length > 0 ? kind + ", " : "") + $"{working}/{all} working";
            page.Level = Tiers.On ? (tier + 1).ToString() : "";
            int waiting = Waiting().Count, points = Tree.On ? Tree.Left(m_banner) : 0;
            if (m_tab == Tab.Tree && !Tree.On) m_tab = Tab.Overview;
            for (int i = 0; i < TabNames.Length; i++)
            {
                var t = (Tab)i;
                if (t == Tab.Tree && !Tree.On) continue;
                page.Tab(TabNames[i], m_tab == t, () => { if (m_tab != t) { m_talker = null; ClearFind(); m_tab = t; } }, t == Tab.Requests && waiting > 0 ? waiting.ToString() : t == Tab.Tree ? N(points) : "");
            }
            switch (m_tab)
            {
                case Tab.Villagers: VillagersTab(page, people, far); break;
                case Tab.Buildings: BuildingsTab(page); break;
                case Tab.Stock: StockTab(page); break;
                case Tab.Requests: RequestsTab(page); break;
                case Tab.Map: MapTab(page, people); break;
                case Tab.Tree: TreeTab(page); break;
                default: OverviewTab(page, people); break;
            }
            page.PickId = Pick ?? "";
        }

        /// <summary>A group at the left.</summary>
        private void Tag(Page page, string id, string name, string count = "", bool hot = false) =>
            page.Left.Tag(name, count, Group == id, () => { if (Group != id) { m_group[(int)m_tab] = id; Pick = null; } }, hot);

        private static string N(int n) => n > 0 ? n.ToString() : "";

        /// <summary>Keeps the pick on something that's there: the one picked, or else the first.</summary>
        private T Picked<T>(List<T> there, Func<T, string> id) where T : class
        {
            T at = there.Find(x => id(x) == Pick);
            if (at == null && there.Count > 0) at = there[0];
            Pick = at != null ? id(at) : null;
            return at;
        }

        // ---------- data ----------

        private Vector3 Center => m_banner.transform.position;
        private float Radius => m_banner.Range; // this stone's own range
        private Settlement Place => Settlement.For(Center, Radius);

        private List<Villager> People() => Villager.Instances
            .Where(v => v && v.IsValid && v.CurrentMode != Villager.Mode.Wild && v.HasHome && Vector3.Distance(v.HomePos, Center) < 3f)
            .OrderBy(v => v.VName).ToList();

        /// <summary>Your villagers who live here and aren't loaded on your game.</summary>
        private List<Roster.Entry> Far()
        {
            var here = new HashSet<ZDOID>();
            foreach (Villager v in Villager.Instances) if (v && v.IsValid) here.Add(v.Zdo.m_uid);
            return Roster.List.Where(e => !e.Fallen && e.HasHome && Vector3.Distance(e.Home, Center) < 3f && !here.Contains(e.Id)).ToList();
        }

        /// <summary>Your fallen who lived here, and your fallen with no settlement, or whose stone is gone (raised at any stone).</summary>
        private List<Roster.Entry> Fallen() => Roster.List.Where(e => e.Fallen && (!e.HasHome || Vector3.Distance(e.Home, Center) < 3f)).ToList();

        private Vector3 AroundBanner(int i)
        {
            float a = i * 2.4f;
            return Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (2.5f + 0.4f * i);
        }

        /// <summary>May you change what belongs to the stone? Says why not.</summary>
        private bool Allowed()
        {
            if (m_banner == null) return false;
            if (PrivateArea.CheckAccess(m_banner.transform.position, 0f, true, false)) return true;
            Say("Warded");
            return false;
        }

        /// <summary>For what needs the world: this window goes first.</summary>
        private static void Away(Action then) { Close(); then(); }
    }
}
