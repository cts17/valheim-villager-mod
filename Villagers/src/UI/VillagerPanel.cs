using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A villager's own window, in five tabs: what you tell them now (Orders), their job and shifts (Work), how they fight
    /// (Fighting), what they wear (Gear) and how they're doing (Life). At the left the lines, at the right the picked one
    /// with everything it can be.
    ///
    /// E on a villager opens their pack in the game's inventory, and this window stands where the crafting window does
    /// (VillagerSide). From a list, or while their pack hasn't loaded, it opens on its own.
    /// </summary>
    internal partial class VillagerPanel : KitWindow<VillagerPanel>
    {
        private enum Tab { Orders, Work, Fighting, Gear, Life }
        private static readonly string[] TabNames = { "Orders", "Work", "Fighting", "Gear", "Life" };

        private const string Key = "VLG_VillagerPanel";
        private const float Reach = 40f;

        // where you left off, for the next villager too
        private static Tab s_tab;
        private static readonly string[] s_pick = new string[5];

        private Villager m_v;
        private RectTransform m_beside;   // the inventory's root, when it stands beside their pack
        private float m_askAt;

        private static Player Me => Player.m_localPlayer;

        // ---------- opening and closing ----------

        /// <summary>On its own, in the middle of the screen.</summary>
        public static bool Open(Villager v)
        {
            if (v == null || !v.IsValid) return false;
            s_tab = Tab.Orders;
            s_pick[0] = null;
            return Open(Key, "villager's window", false, w => w.m_v = v) != null;
        }

        /// <summary>Beside their open pack. VillagerSide places it and closes it with the inventory.</summary>
        internal static VillagerPanel OpenBeside(Villager v, RectTransform inventory)
        {
            s_tab = Tab.Orders;
            s_pick[0] = null;
            VillagerPanel w = Open(Key, "villager's window", false, x => { x.m_v = v; x.m_beside = inventory; });
            if (w == null) return null;
            w.transform.SetParent(inventory, false);
            PanelMover.Attach(w.gameObject, BesideKey, false);
            return w;
        }

        /// <summary>It stands beside a pack: the inventory has the keys then, and closes it.</summary>
        internal static bool IsBeside => Shown != null && Shown.m_beside != null;
        internal static bool IsAlone => Shown != null && Shown.m_beside == null;
        internal const string BesideKey = Key + "Beside";
        internal static RectTransform BesideRect => IsBeside ? (RectTransform)Shown.transform : null;
        internal static Villager Of => Shown != null ? Shown.m_v : null;

        protected override bool TakesKeys => m_beside == null;
        protected override bool ClosesWithInventory => m_beside == null;

        protected override bool StillWanted(Player p) =>
            m_v != null && m_v.IsValid && m_v.CurrentMode != Villager.Mode.Wild && Vector3.Distance(p.transform.position, m_v.transform.position) <= Reach;

        protected override void Tick(Player p)
        {
            Approach.WindowOpen(m_v, p); // they stay while you look
            base.Tick(p);
        }

        // ---------- what it shows ----------

        protected override void Describe(Page page)
        {
            Villager v = m_v;
            page.Id = s_tab.ToString();
            page.Icon = v.CurrentMode == Villager.Mode.Work ? VillagerIcons.For(v) : v.Shifts.Day >= 0 ? VillagerIcons.Job((Villager.JobType)v.Shifts.Day) : VillagerIcons.For(v);
            page.Title = v.FullName;
            page.Level = Leveling.On ? Leveling.Level(v).ToString() : "";
            page.Sub = Doing(v);
            for (int i = 0; i < TabNames.Length; i++)
            {
                var t = (Tab)i;
                page.Tab(TabNames[i], s_tab == t, () => s_tab = t, Waiting(t));
            }
            if (!v.IsMine(Me)) { page.Body.Text($"Owner: {v.OwnerName}"); }
            switch (s_tab)
            {
                case Tab.Orders: OrdersTab(page); break;
                case Tab.Work: WorkTab(page); break;
                case Tab.Fighting: FightingTab(page); break;
                case Tab.Gear: GearTab(page); break;
                default: LifeTab(page); break;
            }
            page.PickId = s_pick[(int)s_tab] ?? "";
        }

        /// <summary>One line on what they're doing now.</summary>
        private static string Doing(Villager v)
        {
            if (v.IsDown) return UiKit.Col(KitLook.HexBad, "Down");
            string job = TrainingYard.IsMaster(v) ? "Weaponmaster" : v.Shifts.Day >= 0 ? Villager.JobName((Villager.JobType)v.Shifts.Day) : "Watch";
            if (v.CurrentMode == Villager.Mode.Follow) return job + ", following";
            if (v.CurrentMode == Villager.Mode.Wait) return job + ", waiting";
            string status = v.Status;
            return status.Length > 0 ? $"{job}: {StatusWords.Short(status)}" : job + ", at work";
        }

        /// <summary>A mark on a tab with something for you to do.</summary>
        private string Waiting(Tab t)
        {
            if (t == Tab.Orders) return m_v.IsDown ? "!" : "";
            if (t == Tab.Fighting) return Specialisations.On && Specialisations.OpenSlot(m_v) >= 0 ? "!" : "";
            if (t == Tab.Life) return Wages.Owed(m_v) > 0 || Leaving.Warned(m_v) || CanPrestige ? "!" : "";
            return "";
        }

        /// <summary>A line of the list at the left. True when it's the picked one.</summary>
        private bool Line(Page page, string id, string icon, string name, string right, Color? color = null, string about = null) =>
            Line(page, id, VillagerIcons.Find(icon), name, right, color, about);

        private bool Line(Page page, string id, Sprite icon, string name, string right, Color? color = null, string about = null)
        {
            int at = (int)s_tab;
            bool on = s_pick[at] == id;
            Row r = page.Left.Row(icon, name, "", right, on, () => s_pick[at] = id);
            r.RightColor = color;
            r.About = about;
            return on;
        }

        /// <summary>Keeps the pick on a line that's there: the one picked, or else the first given.</summary>
        private static void Settle(params string[] there)
        {
            int at = (int)s_tab;
            if (s_pick[at] == null || Array.IndexOf(there, s_pick[at]) < 0) s_pick[at] = there[0];
        }

        /// <summary>One of a set of choices, taken at a click. The one in force is lit.</summary>
        private static Row Option(Parts p, Sprite icon, string name, string about, bool on, Action pick)
        {
            Row r = p.Row(icon, name, "", "", on, () => { if (!on) pick(); });
            r.About = about;
            return r;
        }

        internal static string Sure(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        // ---------- Orders ----------

        private void OrdersTab(Page page)
        {
            Villager v = m_v;
            bool party = v.CurrentMode != Villager.Mode.Work;
            string service = Service(v);
            var ids = new List<string>();
            if (v.IsDown) ids.Add("up");
            ids.Add(v.CurrentMode == Villager.Mode.Work ? "follow" : "work"); // what you most likely came for
            ids.AddRange(new[] { "follow", "wait", "work", "stop", "mead", "service", "companion" });
            if (service.Length == 0) ids.Remove("service");
            List<Villager.JobType> makes = Makes.Where(v.Holds).ToList();
            List<Link> jobs = JobLinks(), others = PartyLinks();
            ids.AddRange(makes.Select(j => "list" + (int)j));
            ids.AddRange(jobs.Concat(others).Select(x => x.Id));
            Settle(ids.Distinct().ToArray());

            string Now(Villager.Mode m) => v.CurrentMode == m ? "Now" : "";
            if (v.IsDown) Line(page, "up", "se:Rested|piece:bed", "Help up", "Down", KitLook.Bad, "Stay close for 3 s");
            Line(page, "follow", VillagerIcons.Follow, "Follow me", Now(Villager.Mode.Follow), KitLook.Good, "Joins your party\nCalls them to your side");
            Line(page, "wait", VillagerIcons.Wait, "Wait here", Now(Villager.Mode.Wait), KitLook.Good, "Holds this spot");
            Line(page, "work", VillagerIcons.WorkHere, "Work", Now(Villager.Mode.Work), KitLook.Good, "Back to their shifts");
            Line(page, "stop", VillagerIcons.Stop, "Stop fighting", "", null, "Drops their target\nFor no fights at all: Passive stance");
            Line(page, "mead", "MeadHealthMinor|MeadHealthMedium", "Heal", "", null, "Drinks a healing mead");
            if (service.Length > 0 || makes.Count + jobs.Count > 0) page.Left.Cap("Orders");
            foreach (Villager.JobType j in makes) Line(page, "list" + (int)j, VillagerIcons.Building(ListOf(j)), ListWords(j), "", null, ListAbout);
            foreach (Link x in jobs) Line(page, x.Id, x.Icon, x.Name, x.Right, KitLook.Needs, x.About);
            if (service.Length > 0) Line(page, "service", ServiceIcon(service), service, "", null, ServiceText(service));
            page.Left.Cap("Links");
            Line(page, "companion", Party.Icon, "Companion", Party.Marked(v) ? "Yes" : "No", null, "Come when you call Party");
            foreach (Link x in others) Line(page, x.Id, x.Icon, x.Name, x.Right, KitLook.Good, x.About);

            Parts b = page.Body;
            string n = v.VName;
            if (s_pick[0].StartsWith("list", StringComparison.Ordinal)) { ListBody(page, (Villager.JobType)int.Parse(s_pick[0].Substring(4))); return; }
            Link link = jobs.Concat(others).FirstOrDefault(x => x.Id == s_pick[0]);
            if (link != null) { link.Show(b, page.Foot); return; }
            switch (s_pick[0])
            {
                case "up":
                    b.Head(VillagerIcons.Find("se:Rested|piece:bed"), "Help them up", "Down");
                    page.Foot.Big("Help up", () => Away(() => PlayerHelpUp.Begin(Me, v)));
                    break;
                case "follow":
                    b.Head(VillagerIcons.Find(VillagerIcons.Follow), "Follow me", v.CurrentMode == Villager.Mode.Follow ? "Following" : "");
                    int following = Villager.Instances.Count(x => x && x.IsValid && x.OwnerId == v.OwnerId && x.CurrentMode == Villager.Mode.Follow);
                    b.Fact("Party", $"{following}/{VillagerConfig.MaxFollowers.Value}");
                    page.Foot.Big(v.CurrentMode == Villager.Mode.Follow ? "Come" : "Follow me", () => v.RequestMode(Me, Villager.Mode.Follow));
                    break;
                case "wait":
                    b.Head(VillagerIcons.Find(VillagerIcons.Wait), "Wait here", v.CurrentMode == Villager.Mode.Wait ? "Waiting" : "");
                    page.Foot.Big("Wait here", () => v.RequestMode(Me, Villager.Mode.Wait), v.CurrentMode != Villager.Mode.Wait);
                    break;
                case "work":
                    b.Head(VillagerIcons.Find(VillagerIcons.WorkHere), "Go to work", v.CurrentMode == Villager.Mode.Work ? "Working" : v.CurrentMode == Villager.Mode.Follow ? "Following" : "Waiting");
                    b.Fact("Day job", v.SlotText(Villager.Slot.Day));
                    b.Fact("Works at", WorksAt(v));
                    b.Fact("Bed", SleepsAt(v));
                    if (!AtSettlement(v))
                    {
                        b.Space(4f);
                        b.Text(UiKit.Col(KitLook.HexBad, "Not in a settlement"));
                        b.More("From afar: Home in the Companions window");
                    }
                    page.Foot.Big("Work", () => v.RequestMode(Me, Villager.Mode.Work), v.CurrentMode != Villager.Mode.Work && AtSettlement(v));
                    break;
                case "stop":
                    Character foe = Orders.AttackTarget(v);
                    b.Head(VillagerIcons.Find(VillagerIcons.Stop), "Stop fighting", foe != null ? "After " + Localization.instance.Localize(foe.m_name) : "No target");
                    page.Foot.Big("Stop fighting", () => Orders.Send(Me, v, Orders.Cmd.ClearAttack, Vector3.zero, ZDOID.None), foe != null);
                    break;
                case "mead":
                    int meads = v.PackReady ? CombatRole.HealingMeads(v.Pack.GetAllItems()).Sum(x => x.m_stack) : 0;
                    b.Head(VillagerIcons.Find("MeadHealthMinor|MeadHealthMedium"), "Heal");
                    b.Meter("Health", $"{v.m_humanoid.GetHealth():0}/{v.m_humanoid.GetMaxHealth():0}", v.m_humanoid.GetHealthPercentage(), UiKit.Red);
                    b.Fact("Healing meads", meads.ToString(), meads > 0 ? (Color?)null : KitLook.Bad);
                    b.Fact("Auto-drink", Orders.IsOff(v, Orders.K_NoMeads) ? "No" : "Yes");
                    page.Foot.Big("Heal", () =>
                    {
                        if (Orders.Send(Me, v, Orders.Cmd.DrinkHeal, Vector3.zero, ZDOID.None)) Me.Message(MessageHud.MessageType.Center, $"{v.VName} drinks a mead");
                    }, meads > 0 || !v.PackReady);
                    break;
                case "service":
                    b.Head(VillagerIcons.Find(ServiceIcon(service)), service);
                    page.Foot.Big(service, () => Serve(service));
                    break;
                default:
                    bool mark = Party.Marked(v);
                    b.Head(VillagerIcons.Find(Party.Icon), "Companion");
                    b.Check("Companion", "", mark, () => Party.Toggle(v));
                    break;
            }
        }

        private static bool AtSettlement(Villager v)
        {
            SettlementBanner s = v.HasHome ? SettlementBanner.FindAtHome(v.HomePos) : null;
            if (s != null && Vector3.Distance(s.transform.position, v.transform.position) <= s.Range + 5f) return true;
            return SettlementBanner.FindCovering(v.transform.position) != null;
        }

        // ---------- the list they work from ----------

        private static readonly Villager.JobType[] Makes = { Villager.JobType.Cook, Villager.JobType.Brewer, Villager.JobType.Blacksmith, Villager.JobType.Tanner, Villager.JobType.Trader, Villager.JobType.Apothecary };

        private static RoleSign.Role ListOf(Villager.JobType j) =>
            j == Villager.JobType.Cook ? RoleSign.Role.Tavern : j == Villager.JobType.Brewer || j == Villager.JobType.Apothecary ? RoleSign.Role.Apothecary : j == Villager.JobType.Blacksmith ? RoleSign.Role.Blacksmith
            : j == Villager.JobType.Tanner ? RoleSign.Role.Tannery : RoleSign.Role.Market;

        private static string ListWords(Villager.JobType j) =>
            j == Villager.JobType.Cook ? "Menu" : j == Villager.JobType.Brewer || j == Villager.JobType.Apothecary ? "Drinks" : j == Villager.JobType.Trader ? "Goods" : "Gear";

        private const string ListAbout = "Shared by everyone who works there";

        /// <summary>The building's list for one of their jobs, opened from here instead of from its sign.</summary>
        private void ListBody(Page page, Villager.JobType job)
        {
            Villager v = m_v;
            Parts b = page.Body;
            RoleSign.Role role = ListOf(job);
            string words = ListWords(job), kind = RoleSign.RoleName(role);
            SettlementBanner s = v.HasHome ? SettlementBanner.FindAtHome(v.HomePos) : null;
            Settlement place = s != null ? Settlement.For(s.transform.position, s.Range) : null;
            RoleSign sign = place?.SignOf(role);
            if (sign == null && role == RoleSign.Role.Apothecary) sign = place?.SignOf(RoleSign.Role.Tavern); // it holds the list until there's an Apothecary
            string at = sign == null ? "" : sign.BuildingName.Length > 0 ? sign.BuildingName : sign.KindName;
            b.Head(VillagerIcons.Building(role), words, sign != null ? at : $"No {kind} yet");
            if (sign != null)
            {
                page.Foot.Big(words, () => Away(() =>
                {
                    if (!PrivateArea.CheckAccess(sign.transform.position) || !BuildingWindow.OpenList(sign, role)) Me?.Message(MessageHud.MessageType.Center, "Warded");
                }));
            }
            else if (s == null) b.Text("No settlement near");
            else b.Text($"Hang a sign: {kind}");
            if (s != null && job != Villager.JobType.Trader) page.Foot.Small("Stock", () => Away(() => SettlementPanel.OpenStock(s)), Near(s));
        }

        // ---------- what their job does for you ----------

        internal const string Shop = "Shop", Songs = "Songs", Blessing = "Blessing", Asked = "Requests";

        /// <summary>The job they're at first, then what else they hold; "" when it's nothing for you.</summary>
        private static string Service(Villager v)
        {
            if (v.CurrentMode != Villager.Mode.Work) return "";
            if (v.OnDuty(Villager.JobType.Trader)) return Shop;
            if (v.OnDuty(Villager.JobType.Bard)) return Songs;
            if (v.Holds(Villager.JobType.Priest)) return Blessing;
            if (v.Holds(Villager.JobType.Trader)) return Shop;
            if (v.Holds(Villager.JobType.Bard)) return Songs;
            return VillagerConfig.VillagerRequests.Value && v.FillsRequests(out _) ? Asked : "";
        }

        private static string ServiceIcon(string s) =>
            s == Shop ? "name:Coin stack|piece:piece_coinpile|Coins" : s == Blessing ? "TrophyEikthyr|Thunderstone" : s == Songs ? "BellFragment|Feathers|Tankard" : "Tankard|Coins";

        private static string ServiceText(string s) =>
            s == Blessing ? "Once a day" : null;

        private void Serve(string s)
        {
            Villager v = m_v;
            Player p = Me;
            if (s == Blessing) { Faith.Bless(p, v); return; }
            Away(() =>
            {
                if (s == Songs) { Vector3 at = v.transform.position; SongWindow.Open(BardJob.BardAt(at) ?? v, at); }
                else if (s == Shop) TraderShop.Open(v, p);
                else if (!SettlementPanel.OpenRequests(v)) p.Message(MessageHud.MessageType.Center, "No requests");
            });
        }

        /// <summary>For what needs the world or another window: this one goes first, with the inventory when it's open.</summary>
        private void Away(Action then)
        {
            if (m_beside != null) { VillagerSide.AfterClosing(then); return; }
            Close();
            then();
        }

        // ---------- Work ----------

        private static readonly Villager.Slot[] Shifts = { Villager.Slot.Day, Villager.Slot.Evening, Villager.Slot.Night, Villager.Slot.Help };

        private void WorkTab(Page page)
        {
            Villager v = m_v;
            bool guard = v.Holds(Villager.JobType.Guard), maker = ShiftRules.IsMaker(v.Shifts.Day);
            SettlementBanner craft = StockControl.CraftsAt(v);
            var ids = new List<string> { "s1", "s2", "s3", "place", "bed", "now" };
            if (maker) ids.Add("s4");
            if (guard) ids.Add("route");
            if (craft != null) ids.Add("usual");
            Settle(ids.ToArray());

            page.Left.Cap("When");
            foreach (Villager.Slot s in Shifts)
            {
                if (s == Villager.Slot.Help && !maker) continue;
                int j = ShiftUi.JobIn(v, s);
                bool off = j >= 0 && s != Villager.Slot.Help && (s == Villager.Slot.Evening && v.EveningsOff || v.JobClosed((Villager.JobType)j).Length > 0);
                Line(page, "s" + (int)s, ShiftUi.Mark(s) != null && s != Villager.Slot.Help ? ShiftUi.Mark(s) : ShiftUi.Picture(v.Shifts, s), ShiftUi.Name(s), ShiftUi.JobIn(v, s) < 0 ? Idle(s) : ShiftUi.ChoiceName(s, j),
                    off ? KitLook.Bad : (Color?)null, ShiftAbout(s));
            }
            page.Left.Cap("Where");
            Line(page, "place", "piece:sign|Wood", "Works at", WorksAt(v), null, "The nearest building for their job");
            Line(page, "bed", VillagerIcons.Bed, "Bed", SleepsAt(v), !Houses.BedId(v).IsNone() ? (Color?)null : KitLook.Bad, "Finds a free bed alone");
            if (guard) Line(page, "route", "piece:guard_stone|SpearFlint", "Walks", Patrol.HasRoute(v) ? $"{Patrol.Points(v).Count} lights" : "Free roam", null, "Choose the lights, their order");
            page.Left.Cap("How");
            if (craft != null) Line(page, "usual", "Hammer", "Auto-craft", StockControl.Defaults(craft) ? "On" : "Off", null, UsualAbout);
            Line(page, "now", "Feathers", "Doing now", "");

            Parts b = page.Body;
            string pick = s_pick[1];
            if (pick.StartsWith("s", StringComparison.Ordinal)) { ShiftBody(b, (Villager.Slot)(pick[1] - '0')); return; }
            switch (pick)
            {
                case "place":
                    RoleSign.Role[] roles = v.Shifts.Day >= 0 ? Houses.WorkRoles((Villager.JobType)v.Shifts.Day) : new RoleSign.Role[0];
                    RoleSign works = WorkSignOf(v);
                    b.Head(roles.Length > 0 ? VillagerIcons.Building(works != null ? works.CurrentRole : roles[0]) : VillagerIcons.Find("piece:sign|Wood"), "Works at", WorksAt(v));
                    if (roles.Length > 0)
                    {
                        b.Fact("Day job", v.SlotText(Villager.Slot.Day));
                        b.Fact(roles.Length > 1 ? "Kinds" : "Kind", string.Join(", ", roles.Select(RoleSign.RoleName)));
                        page.Foot.Big($"Open\n{(works != null ? works.KindName : RoleSign.RoleName(roles[0]))}", () => Away(() => OpenSign(works)), works != null);
                    }
                    else b.Text("No building needed");
                    break;
                case "bed":
                    b.Head(VillagerIcons.Find(VillagerIcons.Bed), "Bed", SleepsAt(v));
                    page.Foot.Big("Bed", () => Away(() => PlacePicker.Bed(v)));
                    if (v.Holds(Villager.JobType.Trader)) page.Foot.Small("Seat\nChoose a seat", () => Away(() => PlacePicker.Seat(v)));
                    Bed bed = Houses.BedOf(v);
                    RoleSign house = bed != null ? RoleSign.Owning(bed.transform.position) : null;
                    if (house != null) page.Foot.Small($"Open\n{house.KindName}", () => Away(() => OpenSign(house)));
                    break;
                case "route":
                    int lights = Patrol.Points(v).Count;
                    b.Head(VillagerIcons.Find("piece:guard_stone|SpearFlint"), "Round", lights > 0 ? $"{lights} lights" : "Free roam");
                    page.Foot.Big("Route", () => Away(() => RouteWindow.Open(v)));
                    if (lights > 0) page.Foot.Small("Auto\nLet them choose", () => v.RequestPatrol(""));
                    break;
                case "usual":
                    bool on = StockControl.Defaults(craft);
                    b.Head(VillagerIcons.Find("Hammer"), "Auto-craft");
                    b.Check("Auto-craft", "", on, () => StockControl.ToggleDefaults(v));
                    break;
                default:
                    if (Time.time >= m_askAt) { m_askAt = Time.time + 2f; JobReport.Ask(v); }
                    b.Head(VillagerIcons.Find("Feathers"), "Doing now", v.Status.Length > 0 ? Sure(v.Status) : "");
                    b.Text(JobReport.LastAnswer(v) ?? "Asking...");
                    break;
            }
        }

        internal const string UsualAbout = "On: crafters make their usual things\nOff: only what you ask for";

        private static string ShiftAbout(Villager.Slot s) =>
            s == Villager.Slot.Day ? "Keeps their level"
            : s == Villager.Slot.Evening ? $"Costs {VillagerConfig.EveningJobPenalty.Value:0} happiness, half a wage. Star: a job they like"
            : s == Villager.Slot.Night ? "Night watch: guards till morning, sleeps by day"
            : "When their day job runs out";

        private static string Idle(Villager.Slot s) => s == Villager.Slot.Day || s == Villager.Slot.Night ? "Asleep" : s == Villager.Slot.Evening ? "Free" : "Nobody";

        private void ShiftBody(Parts b, Villager.Slot s)
        {
            Villager v = m_v;
            int now = ShiftUi.JobIn(v, s);
            Sprite pic = ShiftUi.Picture(v.Shifts, s) ?? ShiftUi.Mark(s);
            string head = s == Villager.Slot.Day ? "Day job" : s == Villager.Slot.Evening ? "Evening" : s == Villager.Slot.Night ? "Night" : "Helps with";
            string sub = now >= 0 ? s == Villager.Slot.Night ? "Watch" : ShiftUi.ChoiceName(s, now) : s == Villager.Slot.Day ? "Asleep" : s == Villager.Slot.Evening ? "Off" : s == Villager.Slot.Night ? "In bed" : "Nobody";
            b.Head(pic, head, sub);
            foreach (int job in ShiftUi.Choices(s))
            {
                int j = job;
                string why = ShiftUi.Why(v, s, j);
                string name = j >= 0 ? ShiftUi.ChoiceName(s, j) : s == Villager.Slot.Evening ? "Off" : s == Villager.Slot.Night ? "Sleep" : "Nobody";
                if (s == Villager.Slot.Night && j >= 0) name = "Watch";
                Sprite icon = j >= 0 ? VillagerIcons.Job((Villager.JobType)j) : VillagerIcons.Find(s == Villager.Slot.Evening ? "Tankard" : VillagerIcons.Bed);
                bool two = s != Villager.Slot.Night;
                Row r = b.Row(icon, name, two ? "" : why, "", j == now, () =>
                {
                    if (why == Tree.OnTheTree && Tiers.HomeOf(v) is SettlementBanner home && home) Away(() => SettlementPanel.OpenTree(home, Tree.Of((Villager.JobType)j)?.Id));
                    else if (why.Length > 0) Me?.Message(MessageHud.MessageType.Center, Sure(why));
                    else if (j != ShiftUi.JobIn(v, s)) v.RequestSlot(Me, s, j);
                });
                r.Grey = why.Length > 0;
                r.Across = two ? 2 : 1;
                r.Star = s == Villager.Slot.Evening && j >= 0 && v.WillEvening(j, out _) == ShiftRules.Will.Keen;
                r.About = (j >= 0 ? About(j) : "") + (two && why.Length > 0 ? (j >= 0 ? "\n" : "") + UiKit.Col(KitLook.HexBad, Sure(why)) : "");
            }
            b.Space(4f);
            string closed = Closed(s);
            if (s == Villager.Slot.Evening)
            {
                if (v.EveningsOff) b.Text(UiKit.Col(KitLook.HexBad, "Evenings need 60 happiness"));
                b.Fact("Costs", $"{VillagerConfig.EveningJobPenalty.Value:0} happiness, half a wage");
            }
            if (closed.Length > 0) b.Text(closed, true);
        }

        /// <summary>"Grey: Bard opens at Hamlet, Priest opens at Settlement": why some can't be picked, without pointing at each.</summary>
        private string Closed(Villager.Slot s)
        {
            var by = ShiftUi.Choices(s).Where(j => j >= 0).Select(j => new KeyValuePair<int, string>(j, ShiftUi.Why(m_v, s, j))).Where(k => k.Value.Length > 0 && k.Value != "their own job")
                .GroupBy(k => k.Value).Select(g => $"{Sure(g.Key)}: {string.Join(", ", g.Select(k => Villager.JobName((Villager.JobType)k.Key)).ToArray())}").ToArray();
            return string.Join("\n", by);
        }

        private static readonly string[] s_about =
        {
            "Watches the settlement, fights what comes", "Wood", "Stone, ore", "Picks berries, mushrooms, herbs", "Fires, smelting",
            "Shop, trade voyages", "Crops", "Meals, beer in the Tavern", "Hauling", "Smelts bars, forges gear, repairs",
            "Brings home meat, hides, trophies", "Fish", "Animals", "Brews meads, beers", "Pays wages, repairs buildings, trains",
            "Heals, brews meads, scouts, trains", "Leather gear", "Blessings, visits", "Errands, music",
        };

        private static string About(int job) => job >= 0 && job < s_about.Length ? s_about[job] : "";

        internal static string WorksAt(Villager v)
        {
            if (v.Shifts.Day < 0) return "Nowhere by day";
            RoleSign.Role[] roles = Houses.WorkRoles((Villager.JobType)v.Shifts.Day);
            if (roles.Length == 0) return "Outdoors";
            RoleSign sign = WorkSignOf(v);
            if (sign == null) return "No " + RoleSign.RoleName(roles[0]);
            return sign.BuildingName.Length > 0 ? sign.BuildingName : sign.KindName;
        }

        /// <summary>The building their day job is done in: the one they sleep in where that's one, or null when none stands.</summary>
        private static RoleSign WorkSignOf(Villager v)
        {
            if (v.Shifts.Day < 0) return null;
            var job = (Villager.JobType)v.Shifts.Day;
            Bed bed = Houses.BedOf(v);
            RoleSign home = bed != null ? RoleSign.Owning(bed.transform.position) : null;
            if (home != null && Houses.WorksIn(job, home.CurrentRole)) return home;
            SettlementBanner s = v.HasHome ? SettlementBanner.FindAtHome(v.HomePos) : null;
            return s != null ? Houses.WorkSign(Settlement.For(s.transform.position, s.Range), job) : null;
        }

        internal static string SleepsAt(Villager v)
        {
            Bed bed = Houses.BedOf(v);
            if (bed == null) return Houses.BedId(v).IsNone() ? "No bed" : "Far from here";
            RoleSign sign = Houses.BedBuildingAt(bed.transform.position);
            return sign == null ? "A bed" : sign.BuildingName.Length > 0 ? sign.BuildingName : sign.KindName;
        }
    }
}
