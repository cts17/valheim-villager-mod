using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Villagers tab: everyone who lives here, near or far, the fallen too. The picked one's shifts can be changed
    /// here at once; the rest of their settings are in their own window.
    /// </summary>
    internal partial class SettlementPanel
    {
        /// <summary>One line of a list of villagers: someone near you, or what the server knows of one who isn't.</summary>
        internal class Person
        {
            public Villager V;
            public Roster.Entry E;
            public string Name => V != null ? V.VName : E.Name;
            public ZDOID Id => V != null ? V.Zdo.m_uid : E.Id;
            public string Key => Id.ToString();
            public ShiftRules.Slots Shifts => V != null ? V.Shifts : E.Shifts;
            public bool Fallen => V == null && E.Fallen;
            public bool Companion => V != null ? Party.Marked(V) : E.Companion;
            public int Mode => V != null ? (int)V.CurrentMode : E.Mode;
            public int Level => V != null ? Leveling.Level(V) : E.Level;
            public Sprite Icon => V != null ? VillagerIcons.For(V) : E.Fallen ? VillagerIcons.Job(JobOf(E)) : VillagerIcons.For(E.Mode, E.Job, E.Role);
            public Vector3 Pos => V != null ? V.transform.position : E.Pos;
        }

        internal static Villager.JobType JobOf(Roster.Entry e) => (Villager.JobType)Mathf.Clamp(e.Job, 0, Villager.JobCount - 1);

        /// <summary>What they're doing now, in a few words. Red or yellow when that needs you.</summary>
        internal static string Now(Person p, out Color? color)
        {
            color = null;
            Villager v = p.V;
            if (v == null)
            {
                Roster.Entry e = p.E;
                if (e.Fallen) { color = KitLook.Bad; return e.Waiting ? "Fallen" : VillagerPanel.Sure(Roster.BackIn(e)); }
                if (e.Held) { color = KitLook.Needs; return "Left behind"; }
                string where = Me != null ? Roster.Where(e, Me.transform.position) : "";
                return StatusWords.Short(e.Mode == (int)Villager.Mode.Follow ? "following, " + where : e.Mode == (int)Villager.Mode.Wait ? "waiting, " + where : e.Status.Length > 0 ? e.Status : "at work, " + where);
            }
            if (v.IsDown) { color = KitLook.Bad; return "Down"; }
            if (v.m_food.IsHungry) { color = KitLook.Needs; return "Hungry"; }
            if (v.CurrentMode == Villager.Mode.Follow) return v.IsMine(Me) ? "Following" : "Following " + v.OwnerName;
            if (v.CurrentMode == Villager.Mode.Wait) return "Waiting";
            if (v.m_pose != null && v.m_pose.LyingDown) return "Asleep";
            return v.Status.Length > 0 ? StatusWords.Short(v.Status) : "At work";
        }

        internal static bool Needy(Person p) => p.V != null && (p.V.IsDown || p.V.m_food.IsHungry || (p.V.CurrentMode == Villager.Mode.Work && Houses.BedOf(p.V) == null)) || (p.V == null && (p.E.Fallen || p.E.Held));

        private void VillagersTab(Page page, List<Villager> people, List<Roster.Entry> far)
        {
            Hugin.Tip(Hugin.Shifts);
            page.Find = "Find a villager";
            List<Person> here = people.Select(v => new Person { V = v }).Concat(far.Select(e => new Person { E = e })).OrderBy(p => p.Name, StringComparer.CurrentCulture).ToList();
            List<Person> fallen = Fallen().Select(e => new Person { E = e }).ToList();
            bool Works(Person p, int job) => !p.Fallen && p.Shifts.Holds(job);
            var groups = new Dictionary<string, Func<IEnumerable<Person>>>
            {
                ["all"] = () => here.Concat(fallen),
                ["needs"] = () => here.Concat(fallen).Where(Needy),
                ["me"] = () => here.Where(p => p.Mode == (int)Villager.Mode.Follow || p.Mode == (int)Villager.Mode.Wait),
                ["mates"] = () => here.Concat(fallen).Where(p => p.Companion),
                ["day"] = () => here.Where(p => ShiftUi.JobIn(p.Shifts, Villager.Slot.Day) >= 0),
                ["evening"] = () => here.Where(p => ShiftUi.JobIn(p.Shifts, Villager.Slot.Evening) >= 0),
                ["night"] = () => here.Where(p => p.Shifts.NightWatch),
                ["guards"] = () => here.Where(p => Works(p, (int)Villager.JobType.Guard)),
                ["workers"] = () => here.Where(p => !Works(p, (int)Villager.JobType.Guard)),
                ["away"] = () => here.Where(p => p.V == null),
                ["fallen"] = () => fallen,
            };
            int C(string g) => groups[g]().Count();
            bool noWatch = NightWatch.Missing(Center, Radius);
            Tag(page, "all", "Everyone", N(C("all")));
            Tag(page, "needs", "Needs\nWho needs you", N(C("needs")), C("needs") > 0);
            Tag(page, "me", "Out\nWith a player", N(C("me")));
            Tag(page, "mates", "Companions", N(C("mates")));
            page.Left.Line();
            Tag(page, "day", "Day", N(C("day")));
            Tag(page, "evening", "Evening", N(C("evening")));
            Tag(page, "night", "Night", C("night").ToString(), noWatch);
            page.Left.Line();
            Tag(page, "workers", "Workers", N(C("workers")));
            Tag(page, "guards", "Guards", N(C("guards")));
            Tag(page, "away", "Away", N(C("away")));
            Tag(page, "fallen", "Fallen", N(C("fallen")), fallen.Count > 0);
            FamiliesTag(page);
            page.Left.Line();
            page.Left.Tag("Everywhere", N(Roster.List.Count), false, () => Away(() => CompanionsWindow.OpenEveryone()));

            if (Group == "families" && Families.Ready) { FamiliesPage(page); return; }
            List<Person> shown = (groups.TryGetValue(Group, out Func<IEnumerable<Person>> g0) ? g0() : here).Where(p => Finds(p.Name) || Finds(JobWord(p))).ToList();
            if (Group == "night" && noWatch) page.Mid.Text(UiKit.Col(KitLook.HexNeeds, $"No night watch: {-NightWatch.Penalty:0} happiness"));
            if (here.Count + fallen.Count == 0) page.Mid.Text("Nobody yet. Bring a companion, choose Work");
            else if (shown.Count == 0) page.Mid.Text(Find.Length > 0 ? "No match" : "Nobody", true);
            Person at = Picked(shown.Count > 0 || Find.Length > 0 || Group != "night" ? shown : here, p => p.Key);
            foreach (Person p in Group == "night" && shown.Count == 0 && Find.Length == 0 ? here : shown) PersonRow(page.Mid, p, p == at, () => { if (Pick != p.Key) m_slot = null; Pick = p.Key; });
            if (at != null) PersonPane(page.Body, page.Foot, at);
        }

        internal static string JobWord(Person p) => p.V != null ? Villager.JobName(p.V.DutyJob) : Villager.JobName(JobOf(p.E));

        /// <summary>One to a line, so all are as wide and stand close: face, name, what they're doing, level.</summary>
        internal static void PersonRow(Parts m, Person p, bool on, Action click)
        {
            string now = Now(p, out Color? color);
            Row r = m.Row(p.Icon, p.Name, now, Leveling.On ? p.Level.ToString() : "", on, click);
            r.SubColor = on ? (Color?)null : color;
            r.Star = p.Companion;
            r.Grey = p.Fallen;
        }

        // ---------- the picked one ----------

        private Villager.Slot? m_slot;   // the shift whose choices are open

        private void PersonPane(Parts b, Parts f, Person p)
        {
            if (p.Fallen) { FallenPane(b, f, p.E); return; }
            Villager v = p.V;
            string job = JobWord(p);
            b.Head(p.Icon, v != null ? v.FullName : p.Name, Leveling.On ? $"{job} {p.Level}" : job);
            b.Fact("Now", Now(p, out Color? c), c);
            if (v != null)
            {
                if (Needs.On) { float h = Needs.Happiness(v); b.Fact("Mood", $"{h:0} %", VillagerPanel.MoodColor(h)); }
                b.Fact("Health", $"{v.m_humanoid.GetHealth():0}/{v.m_humanoid.GetMaxHealth():0}");
                b.Fact("Bed", VillagerPanel.SleepsAt(v));
            }
            else
            {
                b.Fact("Where", Me != null ? VillagerPanel.Sure(Roster.Where(p.E, Me.transform.position)) : "");
                b.More("Too far to open. Orders still work");
            }
            if (v != null && !v.IsMine(Me))
            {
                b.Fact("Owner", v.OwnerName);
                if (v.OnDuty(Villager.JobType.Trader)) f.Big($"Trade\nBuy from {v.VName}", () => Away(() => TraderShop.Open(v, Me)));
                return;
            }
            Shifts(b, p);
            b.Check("Companion", "", p.Companion, () => { if (v != null) Party.Toggle(v); else Party.Toggle(p.E); }).About = Party.About;

            if (v != null)
            {
                f.Big($"Open\nOpen {v.VName}'s window", () => OpenVillager(v));
                if (v.CurrentMode == Villager.Mode.Work)
                    f.Small("Rally", () => { if (Orders.Send(Me, v, Orders.Cmd.Gather, AroundBanner(0), ZDOID.None)) Say($"{v.VName} is coming"); });
                else if (Villager.InTownArea(m_banner, v.transform.position, 5f)) f.Small("Work\nBack to work", () => v.RequestMode(Me, Villager.Mode.Work));
                else f.Small("Home", () => SendHome.Ask(Me, new[] { v }));
                return;
            }
            Roster.Entry e = p.E;
            f.Big("Map", () => Away(() => Roster.ShowOnMap(e.Pos)));
            if (e.Mode != (int)Villager.Mode.Work) f.Small("Home", () => { SendHome.AskFar(Me, e.Id); Roster.AskSoon(1.5f); });
        }

        /// <summary>Their day, evening and night. A click on one opens what it can be.</summary>
        private void Shifts(Parts b, Person p)
        {
            if (p.V == null && !p.E.HasShifts) return;
            b.Cap("Shifts");
            foreach (Villager.Slot x in ShiftUi.Three)
            {
                Villager.Slot s = x;
                int now = ShiftUi.JobIn(p.Shifts, s);
                bool open = m_slot == s;
                b.Row(ShiftUi.Mark(s) ?? ShiftUi.Picture(p.Shifts, s), ShiftUi.Name(s), "", ShiftUi.ChoiceName(s, now), open, () => m_slot = open ? (Villager.Slot?)null : s);
                if (!open) continue;
                foreach (int j in ShiftUi.Choices(s))
                {
                    int job = j;
                    string why = p.V != null ? ShiftUi.Why(p.V, s, job) : FarOrders.Why(p.E, m_banner, s, job);
                    Choice c = b.Choice(ShiftUi.ChoiceName(s, job), 2, job == now, () =>
                    {
                        if (why.Length > 0) { Say($"{p.Name}: {why}"); return; }
                        if (p.V != null) p.V.RequestSlot(Me, s, job);
                        else FarOrders.RequestSlot(Me, p.E, m_banner, s, job);
                        m_slot = null;
                    });
                    c.Grey = why.Length > 0;
                    c.Hover = why.Length > 0 ? VillagerPanel.Sure(why) : "";
                }
            }
        }

        internal static void FallenPane(Parts b, Parts f, Roster.Entry e)
        {
            Villager.JobType job = JobOf(e);
            b.Head(VillagerIcons.Job(job), e.Name, Leveling.On ? $"{Villager.JobName(job)} {e.Level}" : Villager.JobName(job));
            b.Fact("Raised", e.HasHome ? "At home" : "Beside you");
            if (!e.Waiting) { b.Fact("Back", VillagerPanel.Sure(Roster.BackIn(e))); return; }
            var cost = new Cost { Label = "Cost" };
            int have = Me != null ? Me.GetInventory().CountItems("$item_coins") : 0;
            cost.Needs.Add(new Need { Icon = UiKit.ItemIcon("Coins"), Name = "Coins", Count = $"{have} / {e.RaiseCost}", Short = have < e.RaiseCost });
            b.Add(cost);
            if (e.HasHome)
            {
                SettlementBanner home = SettlementBanner.FindAtHome(e.Home);
                if (home != null && Faith.SiteSign(e.Home, home.Range) != null && PriestJob.AnyWho(e.Home, home.Range, Faith.MayPray))
                    b.Text("Free at dusk", true);
            }
            f.Big($"Raise for {e.RaiseCost}", () =>
            {
                Respawner.AskRaise(Me, e.SpiritUser, e.SpiritId, e.RaiseCost, e.Name);
                Roster.Ask(Me);
            }, have >= e.RaiseCost);
            f.Small("Map", () => { Close(); CompanionsWindow.Close(); Roster.ShowOnMap(e.Pos); });
        }
    }
}
