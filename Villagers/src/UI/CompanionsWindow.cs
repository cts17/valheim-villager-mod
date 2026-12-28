using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Your companions: orders for those with you, what's around you to send them to, everyone you've hired, the keys.
    /// Everything the wheel and the keys do, in one window (RosterKey).
    /// </summary>
    internal partial class CompanionsWindow : KitWindow<CompanionsWindow>
    {
        private const string Key = "VLG_Companions";
        private enum Tab { Me, Send, Everyone, Keys }
        private static readonly string[] TabNames = { "With me", "Send", "Everyone", "Keys" };

        private static Tab s_tab;
        private static readonly string[] s_group = { "orders", "all", "all", "all" };
        private static readonly string[] s_pick = new string[4];

        private static Player Me => Player.m_localPlayer;
        private static void Say(string s) => Me?.Message(MessageHud.MessageType.Center, s);

        // ---------- opening ----------

        public static bool Open(Player p)
        {
            if (p == null || Open(Key, "companions window", true, null) == null) return false;
            Roster.Ask(p);
            return true;
        }

        public static void Toggle(Player p)
        {
            if (IsOpen) { Close(); return; }
            Open(p);
        }

        /// <summary>On the orders for everyone with you.</summary>
        public static void OpenWithMe()
        {
            s_tab = Tab.Me;
            s_group[(int)Tab.Me] = "orders";
            s_pick[(int)Tab.Me] = null;
            Open(Me);
        }

        /// <summary>On what's around you, with only this one chosen to go.</summary>
        public static void OpenSend(Villager v)
        {
            s_tab = Tab.Send;
            s_group[(int)Tab.Send] = "all";
            if (!Open(Me) || Shown == null || v == null || !v.IsValid) return;
            Shown.m_only = v.Zdo.m_uid;
            Shown.Redraw();
        }

        /// <summary>On the list of everyone you've hired.</summary>
        public static void OpenEveryone()
        {
            s_tab = Tab.Everyone;
            s_group[(int)Tab.Everyone] = "all";
            Open(Me);
        }

        protected override bool Wide => true;

        // ---------- what it shows ----------

        private static string Group { get => s_group[(int)s_tab]; set => s_group[(int)s_tab] = value; }
        private static string Pick { get => s_pick[(int)s_tab]; set => s_pick[(int)s_tab] = value; }

        protected override void Describe(Page page)
        {
            if (Me == null) return;
            List<Villager> with = CompanionWheel.Companions(Me);
            page.Icon = VillagerIcons.Find(Party.Icon);
            page.Title = "Companions";
            page.Sub = $"{with.Count} with you";
            for (int i = 0; i < TabNames.Length; i++)
            {
                var t = (Tab)i;
                page.Tab(TabNames[i], s_tab == t, () => { if (s_tab != t) { ClearFind(); StopListening(); m_only = ZDOID.None; s_tab = t; } }, t == Tab.Everyone && Roster.List.Any(e => LeftBehind.Behind(e, Me)) ? "!" : "");
            }
            switch (s_tab)
            {
                case Tab.Send: SendTab(page, with); break;
                case Tab.Everyone: EveryoneTab(page); break;
                case Tab.Keys: KeysTab(page); break;
                default: WithMeTab(page, with); break;
            }
            page.Id = s_tab + Group;
            page.PickId = Pick ?? "";
        }

        protected override void Tick(Player p)
        {
            ListenTick();
            base.Tick(p);
        }

        protected override void OnHide()
        {
            StopListening();
            base.OnHide();
        }

        private static void Tag(Page page, string id, string name, string count = "", bool hot = false) =>
            page.Left.Tag(name, count, Group == id, () => { if (Group != id) { Group = id; Pick = null; } }, hot);

        private static string N(int n) => n > 0 ? n.ToString() : "";

        /// <summary>For what needs the world or another window: this one goes first.</summary>
        private static void Away(Action then) { Close(); then(); }

        // ---------- With me ----------

        private static void WithMeTab(Page page, List<Villager> with)
        {
            Tag(page, "orders", "Orders");
            Tag(page, "fight", "Fighting");
            Tag(page, "travel", "Travel");
            if (with.Count > 0) page.Left.Cap("Each");
            foreach (Villager v in with) Tag(page, "v" + v.Zdo.m_uid, v.VName, Leveling.On ? Leveling.Level(v).ToString() : "", v.IsDown);

            Villager one = Group.StartsWith("v", StringComparison.Ordinal) ? with.Find(v => "v" + v.Zdo.m_uid == Group) : null;
            if (one == null && Group != "fight" && Group != "travel") Group = "orders";
            if (one != null) { OneTab(page, one); return; }
            switch (Group)
            {
                case "fight": FightRows(page, with); break;
                case "travel": TravelRows(page, with); break;
                default: OrderRows(page, with); break;
            }
        }

        /// <summary>An order in the list. The first given is the one picked at first.</summary>
        private static void Order(Page page, string id, string icon, string name, string about, string right = "", string why = "", string now = "")
        {
            if (Pick == null) Pick = id;
            Row r = page.Mid.Row(VillagerIcons.Find(icon), name, why.Length > 0 ? why : now, right, Pick == id, () => Pick = id);
            r.Grey = why.Length > 0;
            r.About = about;
        }

        private static bool Mode(Villager v, Villager.Mode m) => v.CurrentMode == m;
        private static bool InSettlement => Me != null && SettlementBanner.FindCovering(Me.transform.position) != null;

        private static void OrderRows(Page page, List<Villager> with)
        {
            int follow = with.Count(v => Mode(v, Villager.Mode.Follow)), wait = with.Count - follow;
            string none = with.Count == 0 ? "Nobody with you" : "", home = none.Length > 0 ? none : InSettlement ? "" : "Not in a settlement";
            page.Mid.Cap("Now");
            Order(page, "follow", VillagerIcons.Follow, "Follow me", "Everyone near you\nParty: the marked. Call: your followers", "", none, wait > 0 ? $"{Say(follow, "follows", "follow")} you, {Say(wait, "waits", "wait")}" : $"{Say(follow, "follows", "follow")} you");
            Order(page, "wait", VillagerIcons.Wait, "Wait here", "Followers hold their spot", "", none);
            Order(page, "work", VillagerIcons.WorkHere, "Work", "Settles them here\nHome: back to their own settlement", "", home);
            page.Mid.Cap("Together");
            Order(page, "gather", "piece:fire_pit|Torch", "Gather", "Close by for 20 s", "", none);
            if (VillagerConfig.MimicOrders.Value) Order(page, "mimic", "AxeStone|AxeFlint", "Copy", "They do as you do\nNeeds the tool in their pack", Mimic.On ? "On" : "Off");
            Order(page, "stop", VillagerIcons.Stop, "Stop fighting", $"They break off for {VillagerConfig.BreakOffSeconds.Value:0} s", "", none);
            page.Mid.Line();
            AnywhereRows(page, with);
            OrderPane(page, with);
        }

        private static string Say(int n, string one, string more) => $"{n} {(n == 1 ? one : more)}";

        private static void AnywhereRows(Page page, List<Villager> with)
        {
            int mates = Roster.List.Count(e => e.Companion && !e.Fallen);
            Order(page, "form", Party.Icon, "Party", "Brings the marked ones\nMark them on the Everyone tab", mates == 0 ? "" : mates.ToString(), "", mates == 0 ? "None marked" : "");
            Order(page, "call", "piece:portal_wood|piece:portal", "Call", "Brings your followers");
            Order(page, "home", "piece:piece_bed02|piece:bed", "Home", "Back to their own settlement", "", with.Count == 0 ? "Nobody with you" : "");
        }

        private static void OrderPane(Page page, List<Villager> with)
        {
            Parts b = page.Body, f = page.Foot;
            Player p = Me;
            string names = string.Join(", ", with.Select(v => v.VName));
            bool any = with.Count > 0;
            switch (Pick)
            {
                case "wait":
                    b.Head(VillagerIcons.Find(VillagerIcons.Wait), "Wait here", names);
                    Who(b, with);
                    f.Big("Wait here", () => CompanionWheel.Report(p, with.Where(v => Mode(v, Villager.Mode.Follow)), v => { v.RequestMode(p, Villager.Mode.Wait, true); return true; }, "wait here"), with.Any(v => Mode(v, Villager.Mode.Follow)));
                    break;
                case "work":
                    b.Head(VillagerIcons.Find(VillagerIcons.WorkHere), "Go to work", names);
                    if (!InSettlement) b.Text(UiKit.Col(KitLook.HexBad, "Not in a settlement"));
                    Who(b, with);
                    f.Big("Work", () => CompanionWheel.Report(p, with, v => { v.RequestMode(p, Villager.Mode.Work, true); return true; }, "start work here"), any && InSettlement);
                    break;
                case "gather":
                    b.Head(VillagerIcons.Find("piece:fire_pit|Torch"), "Gather", names);
                    f.Big("Gather", () => GatherRound(p, with), any);
                    break;
                case "mimic":
                    b.Head(VillagerIcons.Find("AxeStone|AxeFlint"), "Copy", Mimic.On ? "On" : "Off");
                    f.Big(Mimic.On ? "Stop" : "Copy", () => Mimic.Toggle(p));
                    break;
                case "stop":
                    b.Head(VillagerIcons.Find(VillagerIcons.Stop), "Stop fighting", names);
                    f.Big("Stop fighting", () => CompanionWheel.Report(p, with, v => Orders.Send(p, v, Orders.Cmd.BreakOff, Vector3.zero, ZDOID.None), "break off"), any);
                    break;
                case "form": case "call": case "home": AnywherePane(b, f, with); break;
                default:
                    b.Head(VillagerIcons.Find(VillagerIcons.Follow), "Follow me", names);
                    if (!any) b.Text("Nobody with you");
                    Who(b, with);
                    f.Big("Follow me", () => CompanionWheel.Report(p, with, v => { v.RequestMode(p, Villager.Mode.Follow, true); return true; }, "follow you"), any);
                    break;
            }
        }

        private static void GatherRound(Player p, List<Villager> with)
        {
            int n = 0;
            foreach (Villager v in with)
            {
                float a = n * 2.1f;
                if (Orders.Send(p, v, Orders.Cmd.Gather, p.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.5f, ZDOID.None)) n++;
            }
            Say(n > 0 ? $"{n} gather round you" : "Nobody to gather");
        }

        private static void AnywherePane(Parts b, Parts f, List<Villager> with)
        {
            Player p = Me;
            if (Pick == "form")
            {
                List<Roster.Entry> mates = Roster.List.Where(e => e.Companion).ToList();
                b.Head(VillagerIcons.Find(Party.Icon), "Party");
                foreach (Roster.Entry e in mates) PersonLine(b, new SettlementPanel.Person { V = Near(e), E = e });
                if (mates.Count == 0) b.Text("None marked");
                f.Big("Party", () => Party.Form(p), mates.Any(e => !e.Fallen));
                return;
            }
            if (Pick == "home")
            {
                b.Head(VillagerIcons.Find("piece:piece_bed02|piece:bed"), "Home", string.Join(", ", with.Select(v => v.VName)));
                Blocked(b, with, "Blocked by");
                f.Big("Home", () => SendHome.Ask(p, with), with.Count > 0);
                return;
            }
            b.Head(VillagerIcons.Find("piece:portal_wood|piece:portal"), "Call");
            List<Villager> held = Villager.Instances.Where(v => v && v.IsValid && v.IsMine(p) && (Mode(v, Villager.Mode.Follow) || v.HeldBack) && LeftBehind.PortalRule(v.transform.position, p.transform.position) && Travel.BlockedItem(v) != null).ToList();
            List<Roster.Entry> far = Roster.List.Where(e => Near(e) == null && LeftBehind.Behind(e, p) && !string.IsNullOrEmpty(e.Why) && e.Why != LeftBehind.Down).ToList();
            Blocked(b, held, "Would drop");
            foreach (Roster.Entry e in far) b.Fact(e.Name, "carries " + Localization.instance.Localize(e.Why), KitLook.Bad);
            f.Big("Call", () => Villager.RecallAll(p, false));
            if (held.Count + far.Count > 0)
                f.Small("Bring anyway", () => Villager.RecallAll(p, true));
        }

        /// <summary>What each of them carries that a portal won't take.</summary>
        private static void Blocked(Parts b, List<Villager> who, string label)
        {
            if (!VillagerConfig.FollowersObeyPortalRules.Value || Travel.PortalsTakeEverything()) return;
            foreach (Villager v in who)
            {
                Inventory inv = v.PackToRead;
                if (inv == null) continue;
                var cost = new Cost { Label = $"{v.VName}: {label.ToLowerInvariant()}" };
                foreach (IGrouping<string, ItemDrop.ItemData> g in inv.GetAllItems().Where(i => !i.m_shared.m_teleportable).GroupBy(i => i.m_shared.m_name).Take(4))
                    cost.Needs.Add(new Need { Icon = g.First().GetIcon(), Name = Localization.instance.Localize(g.Key), Count = g.Sum(i => i.m_stack).ToString(), Short = true });
                if (cost.Needs.Count > 0) b.Add(cost);
            }
        }

        private static Villager Near(Roster.Entry e)
        {
            Villager v = Net.Find<Villager>(e.Id);
            return v != null && v.IsValid ? v : null;
        }

        private static void Who(Parts b, List<Villager> with)
        {
            b.Space(4f);
            foreach (Villager v in with) PersonLine(b, new SettlementPanel.Person { V = v });
        }

        private static void PersonLine(Parts b, SettlementPanel.Person p)
        {
            string now = SettlementPanel.Now(p, out Color? c);
            Row r = b.Row(p.Icon, p.Name, now, Leveling.On ? p.Level.ToString() : "", false, null);
            r.SubColor = c;
            r.Star = p.Companion;
        }

        // ---------- Fighting ----------

        private static void FightRows(Page page, List<Villager> with)
        {
            List<Villager> follow = with.Where(v => Mode(v, Villager.Mode.Follow)).ToList();
            bool same = with.Count > 0 && with.All(v => Stances.Of(v) == Stances.Of(with[0]));
            page.Mid.Cap("Stance");
            for (int i = 0; i < Stances.Count; i++)
            {
                int k = i;
                bool on = same && (int)Stances.Of(with[0]) == i;
                Row r = page.Mid.Row(VillagerIcons.Find(Stances.Icons[i]), Stances.Names[i], "", "", on, () =>
                    CompanionWheel.Report(Me, with, v => Orders.Set(Me, v, Stances.K_Stance, k), $"take the {Stances.Names[k].ToLowerInvariant()} stance"));
                r.Grey = with.Count == 0;
                r.Hover = Stances.Names[i] + "\n" + VillagerPanel.StanceSays[i];
            }
            bool form = follow.Count > 0 && follow.All(v => Orders.Form(v) == Orders.Form(follow[0]));
            page.Mid.Cap("Formation");
            for (int i = 0; i < Formation.Choices.Length; i++)
            {
                int k = i;
                Row r = page.Mid.Row(VillagerIcons.Find(VillagerPanel.FormationIcons[i]), Formation.Choices[i], "", "", form && Orders.Form(follow[0]) == i, () =>
                    CompanionWheel.Report(Me, follow, v => Orders.Set(Me, v, Orders.K_Form, k), $"keep the formation: {Formation.Choices[k].ToLowerInvariant()}"));
                r.Grey = follow.Count == 0;
                r.Hover = Formation.Choices[i] + "\n" + VillagerPanel.FormationSays[i];
            }
            Parts b = page.Body;
            b.Head(VillagerIcons.Find(Stances.Icons[same ? (int)Stances.Of(with[0]) : 0]), "Fighting", with.Count == 0 ? "Nobody with you" : same ? $"All {Stances.Names[(int)Stances.Of(with[0])].ToLowerInvariant()}" : "Mixed");
            b.More("Sets it for everyone\nClick a name for just one");
            foreach (Villager x in with)
            {
                Villager v = x;
                b.Row(VillagerIcons.Role(CombatRole.Chosen(v)), v.VName, CombatRole.Name(CombatRole.Chosen(v)), Stances.Name(Stances.Of(v)), false, () => { Group = "v" + v.Zdo.m_uid; Pick = "stance"; });
            }
        }

        // ---------- Travel ----------

        internal static readonly string[] ReadyIcons = { "piece:piece_workbench|piece:forge", "MeadPoisonResist|TrophyDraugr", "MeadFrostResist|TrophyWolf", "BarleyWine|MeadFireResist" };
        internal static readonly string[] ReadySays = { "Mend, restock", "+ poison resistance", "+ frost resistance", "+ fire resistance" };

        private static void TravelRows(Page page, List<Villager> with)
        {
            List<Villager> follow = with.Where(v => Mode(v, Villager.Mode.Follow)).ToList();
            string why = follow.Count == 0 ? "Nobody follows you" : InSettlement ? "" : "Not in a settlement";
            page.Mid.Cap("Get ready");
            for (int i = 0; i < 4; i++) Order(page, "r" + i, ReadyIcons[i], i == 0 ? "Anywhere" : Villager.ReadyNames[i], ReadySays[i], "", why);
            page.Mid.Line();
            AnywhereRows(page, with);
            Parts b = page.Body, f = page.Foot;
            if (Pick[0] != 'r') { AnywherePane(b, f, with); return; }
            int k = Pick[1] - '0';
            b.Head(VillagerIcons.Find(ReadyIcons[k]), k == 0 ? "Get ready" : Villager.ReadyNames[k], string.Join(", ", follow.Select(v => v.VName)));
            if (k > 0) b.More(ReadySays[0]);
            if (why.Length > 0) b.Text(UiKit.Col(KitLook.HexBad, why + "."));
            f.Big("Get ready", () =>
            {
                int n = follow.Count(v => Orders.Send(Me, v, Orders.Cmd.GetReady, new Vector3(k, 0f, 0f), ZDOID.None));
                Say(n > 0 ? $"{n} getting ready" : "Nobody with you");
                Hugin.Tip(Hugin.Ready);
            }, why.Length == 0);
        }

        // ---------- one of them ----------

        private static void OneTab(Page page, Villager v)
        {
            Player p = Me;
            string n = v.VName;
            void Act(string icon, string name, string about, bool on, Action click, bool ok = true)
            {
                Row r = page.Mid.Row(VillagerIcons.Find(icon), name, "", on ? "Now" : "", on, () => { if (ok) click(); });
                r.Grey = !ok;
                r.Hover = about;
            }
            page.Mid.Cap("Now");
            if (v.IsDown) Act("se:Rested|piece:bed", "Help up", "Stay close for 3 s", false, () => Away(() => PlayerHelpUp.Begin(p, v)));
            Act(VillagerIcons.Follow, "Follow me", "", Mode(v, Villager.Mode.Follow), () => v.RequestMode(p, Villager.Mode.Follow));
            Act(VillagerIcons.Wait, "Wait here", "", Mode(v, Villager.Mode.Wait), () => v.RequestMode(p, Villager.Mode.Wait));
            Act("piece:piece_bed02|piece:bed", "Home", "", false, () => SendHome.Ask(p, new[] { v }));
            Act(VillagerIcons.Stop, "Stop fighting", "", false, () => Orders.Send(p, v, Orders.Cmd.ClearAttack, Vector3.zero, ZDOID.None), Orders.AttackTarget(v) != null);
            Act("MeadHealthMinor|MeadHealthMedium", "Heal", "", false, () => { if (Orders.Send(p, v, Orders.Cmd.DrinkHeal, Vector3.zero, ZDOID.None)) Say($"{n} drinks a mead"); });
            page.Mid.Cap("Stance");
            for (int i = 0; i < Stances.Count; i++)
            {
                int k = i;
                Row r = page.Mid.Row(VillagerIcons.Find(Stances.Icons[i]), Stances.Names[i], "", "", (int)Stances.Of(v) == i, () => Orders.Set(p, v, Stances.K_Stance, k));
                r.Across = 2;
                r.Hover = VillagerPanel.StanceSays[i];
            }
            if (VillagerConfig.SmartCombat.Value)
            {
                CombatRole.Role now = CombatRole.Chosen(v);
                bool auto = CombatRole.IsAuto(v);
                page.Mid.Cap("Party role");
                if (VillagerConfig.AutoRole.Value) page.Mid.Row(VillagerIcons.Find("ArmorLeatherChest|ArmorRagsChest"), "Auto", "", "", auto, () => v.RequestAutoRole(p)).Across = 2;
                for (int i = 0; i < CombatRole.Count; i++)
                {
                    var role = (CombatRole.Role)i;
                    Row r = page.Mid.Row(VillagerIcons.Role(role), CombatRole.Name(role), "", "", !auto && now == role, () => v.RequestRole(p, role));
                    r.Across = 2;
                    r.Hover = VillagerPanel.RoleSays[i];
                }
            }
            Parts b = page.Body;
            var who = new SettlementPanel.Person { V = v };
            b.Head(who.Icon, v.FullName, Leveling.On ? $"{SettlementPanel.JobWord(who)} {who.Level}" : SettlementPanel.JobWord(who));
            b.Fact("Now", SettlementPanel.Now(who, out Color? c), c);
            b.Meter("Health", $"{v.m_humanoid.GetHealth():0}/{v.m_humanoid.GetMaxHealth():0}", v.m_humanoid.GetHealthPercentage(), UiKit.Red);
            if (v.PackReady) b.Fact("Healing meads", CombatRole.HealingMeads(v.Pack.GetAllItems()).Sum(x => x.m_stack).ToString());
            b.Fact("Party role", CombatRole.Name(CombatRole.Effective(v)));
            b.Check("Companion", "", Party.Marked(v), () => Party.Toggle(v)).About = Party.About;
            page.Foot.Big("Open pack", () => Away(() => v.OpenPackFor(p)));
            page.Foot.Small($"Open\nOpen {n}'s window", () => SettlementPanel.OpenVillager(v));
        }

        // ---------- Everyone ----------

        private static string HomeKey(Roster.Entry e) => $"h{Mathf.RoundToInt(e.Home.x / 4f)},{Mathf.RoundToInt(e.Home.z / 4f)}";

        private static string HomeName(Roster.Entry e)
        {
            SettlementBanner near = SettlementBanner.FindAtHome(e.Home);
            string name = near != null ? near.GivenName : e.HomeName;
            if (name.Length > 0) return name;
            var at = new Roster.Entry { Pos = e.Home };
            string where = Roster.Where(at, Me.transform.position);
            return near != null && near == SettlementBanner.FindCovering(Me.transform.position) ? "Here" : VillagerPanel.Sure(where);
        }

        private void EveryoneTab(Page page)
        {
            page.Find = "Find a villager";
            List<SettlementPanel.Person> all = Roster.List.OrderBy(e => e.Fallen).ThenBy(e => e.Name, StringComparer.CurrentCulture).Select(e => new SettlementPanel.Person { V = Near(e), E = e }).ToList();
            bool Behind(SettlementPanel.Person p) => LeftBehind.Behind(p.E, Me);
            List<SettlementPanel.Person> mates = all.Where(p => p.Companion).ToList(), behind = all.Where(Behind).ToList(), fallen = all.Where(p => p.E.Fallen).ToList();
            List<SettlementPanel.Person> with = all.Where(p => !p.Fallen && !Behind(p) && (p.Mode == (int)Villager.Mode.Follow || p.Mode == (int)Villager.Mode.Wait)).ToList();
            List<IGrouping<string, SettlementPanel.Person>> homes = all.Where(p => p.E.HasHome).GroupBy(p => HomeKey(p.E)).OrderByDescending(g => g.Count()).ToList();
            Tag(page, "all", "Everyone", N(all.Count));
            Tag(page, "mates", "Companions", N(mates.Count));
            Tag(page, "with", "With you", N(with.Count));
            Tag(page, "behind", "Left behind", N(behind.Count), behind.Count > 0);
            Tag(page, "fallen", "Fallen", N(fallen.Count), fallen.Count > 0);
            if (homes.Count > 0) page.Left.Cap("Settlements");
            foreach (IGrouping<string, SettlementPanel.Person> h in homes) Tag(page, h.Key, HomeName(h.First().E), N(h.Count()));

            List<SettlementPanel.Person> shown = Group == "mates" ? mates : Group == "with" ? with : Group == "behind" ? behind : Group == "fallen" ? fallen
                : homes.Find(h => h.Key == Group)?.ToList() ?? all;
            shown = shown.Where(p => Finds(p.Name) || Finds(SettlementPanel.JobWord(p))).ToList();
            if (all.Count == 0) page.Mid.Text(Roster.Age < 0f ? "Loading..." : "Nobody hired yet");
            else if (shown.Count == 0) page.Mid.Text(Find.Length > 0 ? "No match" : Group == "mates" ? "None marked" : "Nobody", true);
            SettlementPanel.Person at = shown.Find(p => p.Key == Pick) ?? shown.FirstOrDefault();
            Pick = at?.Key;
            foreach (SettlementPanel.Person p in shown) SettlementPanel.PersonRow(page.Mid, p, p == at, () => Pick = p.Key);
            if (at != null) EveryonePane(page.Body, page.Foot, at, Behind(at));
        }

        private static void EveryonePane(Parts b, Parts f, SettlementPanel.Person p, bool behind)
        {
            Roster.Entry e = p.E;
            if (p.Fallen) { SettlementPanel.FallenPane(b, f, e); return; }
            Villager v = p.V;
            string job = SettlementPanel.JobWord(p);
            b.Head(p.Icon, v != null ? v.FullName : e.Name, Leveling.On ? $"{job} {p.Level}" : job);
            b.Fact("Now", SettlementPanel.Now(p, out Color? c), c);
            b.Fact("Where", VillagerPanel.Sure(Roster.Where(new Roster.Entry { Pos = p.Pos }, Me.transform.position)));
            if (e.HasHome) b.Fact("Lives", HomeName(e));
            if (behind && !string.IsNullOrEmpty(e.Why)) b.Fact("Held up by", e.Why == LeftBehind.Down ? "Down" : Localization.instance.Localize(e.Why), KitLook.Bad);
            b.Check("Companion", "", p.Companion, () => { if (v != null) Party.Toggle(v); else Party.Toggle(e); }).About = Party.About;
            if (v == null) b.More("Too far for their pack");
            bool home = p.Mode != (int)Villager.Mode.Work;
            if (behind) f.Big("Call", () => Villager.RecallAll(Me, false));
            else if (v != null) f.Big($"Open\nOpen {p.Name}'s window", () => SettlementPanel.OpenVillager(v));
            if (behind || v != null) f.Small("Map", () => { Vector3 at = p.Pos; Away(() => Roster.ShowOnMap(at)); });
            else f.Big("Map", () => { Vector3 at = p.Pos; Away(() => Roster.ShowOnMap(at)); });
            if (home) f.Small("Home", () => { if (v != null) SendHome.Ask(Me, new[] { v }); else SendHome.AskFar(Me, e.Id); Roster.AskSoon(1.5f); });
        }
    }
}
