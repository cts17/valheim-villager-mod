using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Overview: what needs you, who's out on a trip, the next tier, what happened while you were away, orders for everyone at once, the
    /// settlement's range, its saga and the server's tools.
    /// </summary>
    internal partial class SettlementPanel
    {
        /// <summary>One line of "Needs", with what its pane says.</summary>
        private class Issue
        {
            public string Id = "", Name = "", Sub = "", Right = "", About = "";
            public Sprite Icon;
            public Color? Color;
            public Action<Parts, Parts> Show;   // the pane, then its buttons
        }

        private void OverviewTab(Page page, List<Villager> people)
        {
            List<Issue> needs = Needing(people);
            Tag(page, "needs", "Needs\nWhat needs you", N(needs.Count), needs.Count > 0);
            List<Issue> trips = UnderWay();
            Tag(page, "trips", "Trips\nWho's out, when they're home", N(trips.Count));
            if (Tiers.On) Tag(page, "tier", "Tier\nThe next tier", TierCount());
            Tag(page, "away", "Away\nWhile you were away");
            Tag(page, "all", "Orders");
            page.Left.Line();
            Tag(page, "place", "Name, range\nThe settlement's name, how far it reaches", $"{Radius:0} m");
            Tag(page, "saga", "Saga");
            Tag(page, "tools", "Tools");
            switch (Group)
            {
                case "trips": TripsPage(page, trips); break;
                case "tier": TierPage(page); break;
                case "away": AwayPage(page); break;
                case "all": EveryonePage(page, people); break;
                case "place": PlacePage(page); break;
                case "saga": SagaPage(page); break;
                case "tools": ToolsPage(page); break;
                default: NeedsPage(page, needs); break;
            }
        }

        // ---------- needs you ----------

        private void NeedsPage(Page page, List<Issue> needs)
        {
            var calm = new List<Issue>();
            foreach (Idea i in Ideas(People())) calm.Add(Suggest(i, People()));
            bool alarm = RaidAlarm.On(Center, Radius, out Vector3 trouble);
            Place.Stock().TryGetValue("Coins", out int coins);
            calm.Add(new Issue
            {
                Id = "coins", Icon = UiKit.ItemIcon("Coins"), Name = $"{coins} coins", About = Wages.Wage > 0 ? "Paid from any chest each morning" : "",
                Show = (b, f) =>
                {
                    b.Head(UiKit.ItemIcon("Coins"), $"{coins} coins");
                    int pay = People().Sum(v => Wages.WageOf(v));
                    if (pay > 0) { b.Fact("Daily pay", $"{pay} coins"); b.Fact("Lasts", $"{coins / pay} days", coins < pay * 3 ? KitLook.Needs : (Color?)null); }
                }
            });
            if (!alarm)
                calm.Add(new Issue
                {
                    Id = "calm", Icon = VillagerIcons.Find(VillagerIcons.Alarm), Name = "No raid alarm", About = "Sounds when enemies come near",
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.Find(VillagerIcons.Alarm), "No raid alarm");
                        f.Small("Alarm", () => m_banner.SetAlarm(true));
                    }
                });
            var all = new List<Issue>(needs);
            all.AddRange(calm);
            Issue at = Picked(all, x => x.Id);
            if (needs.Count == 0) { page.Mid.Cap("No needs"); }
            foreach (Issue i in needs) IssueRow(page, i, i == at);
            if (needs.Count > 0) page.Mid.Cap("Other");
            foreach (Issue i in calm) IssueRow(page, i, i == at);
            at?.Show(page.Body, page.Foot);
        }

        private void IssueRow(Page page, Issue i, bool on)
        {
            Row r = page.Mid.Row(i.Icon, i.Name, i.Sub, i.Right, on, () => Pick = i.Id);
            r.RightColor = i.Color ?? KitLook.Needs;
            r.About = i.About;
        }

        private static SettlementPanel s_look; // never shown: it counts for the stone's hover
        private static SettlementBanner s_lookedAt;
        private static float s_nextLook;
        private static int s_needs;

        /// <summary>How many things need you in this settlement, as its Overview counts them. Looked up again every 3 seconds.</summary>
        internal static int NeedCount(SettlementBanner b)
        {
            if (b == s_lookedAt && Time.time < s_nextLook && Time.time > s_nextLook - 3.5f) return s_needs;
            s_lookedAt = b;
            s_nextLook = Time.time + 3f;
            s_needs = 0;
            try
            {
                if (s_look == null)
                {
                    var go = new GameObject("VLG_SettlementLook");
                    go.SetActive(false);
                    DontDestroyOnLoad(go);
                    s_look = go.AddComponent<SettlementPanel>();
                }
                s_look.m_banner = b;
                s_needs = s_look.Needing(s_look.People()).Count;
            }
            catch (System.Exception e) { VLog.Once("need-count", "Couldn't count what needs you: " + e.Message); }
            return s_needs;
        }

        private List<Issue> Needing(List<Villager> people)
        {
            var l = new List<Issue>();
            Player me = Me;
            Settlement place = Place;
            if (RaidAlarm.On(Center, Radius, out Vector3 trouble))
            {
                bool mine = m_banner.ManualAlarm;
                string far = Off(trouble);
                far = "Trouble " + char.ToLowerInvariant(far[0]) + far.Substring(1);
                l.Add(new Issue
                {
                    Id = "alarm", Icon = VillagerIcons.Find(VillagerIcons.Alarm), Name = "Raid alarm", Sub = mine ? "By hand" : far, Right = "Now", Color = KitLook.Bad, About = "Workers hide, guards fight. Ends once it's safe",
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.Find(VillagerIcons.Alarm), "Raid alarm", mine ? "By hand" : far);
                        if (mine) f.Big("Stop\nCall it off", () => m_banner.SetAlarm(false));
                        else f.Big("Map", () => Away(() => Roster.ShowOnMap(trouble)));
                    }
                });
            }
            foreach (Villager x in people)
            {
                Villager v = x;
                if (!v.IsDown) continue;
                float left = KnockOut.SecondsLeft(v);
                l.Add(new Issue
                {
                    Id = "down" + v.Zdo.m_uid, Icon = VillagerIcons.Find("ui:mapicon_death|Club"), Name = $"{v.VName} is down", Sub = Off(v.transform.position), Right = $"{left:0} s", Color = KitLook.Bad,
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.For(v), $"{v.VName} is down", Villager.JobName(v.DutyJob));
                        b.Text("Hold E for 3 s");
                        b.Fact("Where", Off(v.transform.position));
                        Villager near = Villager.Instances.Where(o => o && o.IsValid && o != v && !o.IsDown && o.CurrentMode != Villager.Mode.Wild)
                            .OrderBy(o => Vector3.Distance(o.transform.position, v.transform.position)).FirstOrDefault();
                        if (near != null) b.Fact("Nearest", $"{near.VName}, {Vector3.Distance(near.transform.position, v.transform.position):0} m");
                        f.Big("Map", () => Away(() => Roster.ShowOnMap(v.transform.position)));
                    }
                });
            }
            foreach (Villager x in people) // a crew you sent that can't leave: one line for each trip
            {
                TripOrder o = TripOrders.Of(x);
                if (o == null || o.Guard || TripOrders.Party(o.Id).FirstOrDefault() != x) continue;
                string waits = TripOrders.Party(o.Id).Select(Expedition.WaitsFor).FirstOrDefault(w => w.Length > 0) ?? "";
                if (waits.Length == 0) continue;
                l.Add(new Issue
                {
                    Id = "trip" + o.Id, Icon = VillagerIcons.Piece(Expedition.CampPrefab), Name = "A crew can't leave", Sub = "For the work camp", About = VillagerPanel.Sure(waits),
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.Piece(Expedition.CampPrefab), "A crew can't leave", "For the work camp");
                        b.Text(VillagerPanel.Sure(waits) + ".");
                        ToDock(b, f, BuildingWindow.Camps, $"{o.Camp.x:0}:{o.Camp.z:0}");
                    }
                });
            }
            CargoNeeds(l);
            List<Roster.Entry> fallen = Fallen().Where(e => e.Waiting).ToList();
            if (fallen.Count > 0)
                l.Add(new Issue
                {
                    Id = "fallen", Icon = VillagerIcons.Find("ui:mapicon_death|TrophySkeleton"), Name = fallen.Count == 1 ? $"{fallen[0].Name} has fallen" : $"{fallen.Count} fallen", About = "Raised, they keep their level, name, friends.",
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.Find("ui:mapicon_death|TrophySkeleton"), "The fallen");
                        foreach (Roster.Entry e in fallen) b.Fact(e.Name, $"{e.RaiseCost} coins");
                        f.Big("Fallen", () => GoTo(Tab.Villagers, "fallen"));
                    }
                });
            int asks = Waiting().Count;
            if (asks > 0)
                l.Add(new Issue
                {
                    Id = "asks", Icon = VillagerIcons.Find("Hammer"), Name = $"{asks} request{(asks == 1 ? "" : "s")}", About = "Only approved or listed things get made\nOr turn on Auto-craft (Stock tab)",
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.Find("Hammer"), "Requests", $"{asks} to approve");
                        f.Big("Requests", () => GoTo(Tab.Requests, "wait"));
                    }
                });
            foreach (Villager x in people)
            {
                Villager v = x;
                if (!v.m_food.IsHungry) continue;
                RoleSign menu = place.SignOf(RoleSign.Role.Tavern);
                bool table = v.m_food.HasTable; // they eat from the tables, not the chests
                string why = table ? "Nothing on the table for them" : "No food";
                l.Add(new Issue
                {
                    Id = "hungry" + v.Zdo.m_uid, Icon = VillagerIcons.Find("CookedMeat"), Name = $"{v.VName} is hungry", Sub = why,
                    About = "Hungry villagers are weaker, slower" + (table ? "\nThey eat only what's set out on the dining tables" + (v.m_food.TableOnly ? ", from the menu" : "") : ""),
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.For(v), $"{v.VName} is hungry", Villager.JobName(v.DutyJob));
                        b.Text(table ? "Give the Cook what the menu needs, or put food on a table" : "Add food to a chest");
                        if (table) b.More("With a dining table, only the Cook eats from the chests");
                        f.Big($"Open\nOpen {v.VName}'s window", () => OpenVillager(v), v.IsMine(Me));
                        if (menu != null) f.Small("Menu", () => Away(() => menu.EditList()));
                    }
                });
            }
            List<Villager> bedless = people.Where(v => v.CurrentMode == Villager.Mode.Work && Houses.BedOf(v) == null).ToList();
            if (bedless.Count > 0)
                l.Add(new Issue
                {
                    Id = "beds", Icon = VillagerIcons.Find("piece:bed"), Name = bedless.Count == 1 ? $"{bedless[0].VName} has no bed" : $"{bedless.Count} need a bed", Sub = bedless.Count == 1 ? "" : string.Join(", ", bedless.Take(4).Select(v => v.VName)),
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.Find("piece:bed"), "No bed", $"{bedless.Count} worker{(bedless.Count == 1 ? "" : "s")}");
                        b.Text("Add beds in a House or Tavern");
                        b.More("Click a name to choose a bed");
                        foreach (Villager x in bedless)
                        {
                            Villager v = x;
                            b.Row(VillagerIcons.For(v), v.VName, "", "Choose", false, () => Away(() => PlacePicker.Bed(v)));
                        }
                    }
                });
            if (NightWatch.Missing(Center, Radius))
                l.Add(new Issue
                {
                    Id = "watch", Icon = VillagerIcons.Find("Torch"), Name = "No night watch", Sub = $"{-NightWatch.Penalty:0} happiness", About = "Guards by night, sleeps by day",
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.Find("Torch"), "The night watch");
                        b.Cap("Choose one");
                        foreach (Villager x in people.Where(o => o.IsMine(Me) && o.CurrentMode == Villager.Mode.Work).OrderByDescending(o => o.Holds(Villager.JobType.Guard)))
                        {
                            Villager v = x;
                            string no = ShiftUi.Why(v, Villager.Slot.Night, ShiftRules.Guard);
                            Row r = b.Row(VillagerIcons.For(v), v.VName, no, Villager.JobName(v.DutyJob), false, () => v.RequestSlot(Me, Villager.Slot.Night, ShiftRules.Guard));
                            r.Grey = no.Length > 0;
                        }
                    }
                });
            foreach (Villager x in people)
            {
                Villager v = x;
                if (v.CurrentMode != Villager.Mode.Work || !v.EveningsOff || v.Shifts.Evening < 0) continue;
                l.Add(new Issue
                {
                    Id = "evening" + v.Zdo.m_uid, Icon = VillagerIcons.For(v), Name = $"{v.VName}: no evenings", Sub = "Unhappy",
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.For(v), $"{v.VName}: no evenings", "Unhappy");
                        b.Text("See their Life tab");
                        b.More("Back on evenings once happier");
                        f.Big($"Open\nOpen {v.VName}'s window", () => OpenVillager(v), v.IsMine(Me));
                    }
                });
            }
            foreach (Villager x in people)
            {
                Villager v = x;
                if (!v.Holds(Villager.JobType.Guard) || !Patrol.HasRoute(v)) continue;
                Patrol.Resolve(Patrol.Points(v), out int missing);
                if (missing == 0) continue;
                l.Add(new Issue
                {
                    Id = "route" + v.Zdo.m_uid, Icon = VillagerIcons.Find("piece:piece_groundtorch_wood|Torch"), Name = $"{v.VName}'s patrol", Sub = $"{missing} light{(missing == 1 ? "" : "s")} gone",
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.For(v), $"{v.VName}'s patrol", $"{missing} light{(missing == 1 ? "" : "s")} gone");
                        b.Text("Redraw it or replace the light");
                        f.Big("Route", () => Away(() => RouteWindow.Open(v)), v.IsMine(Me));
                    }
                });
            }
            foreach (Villager x in people)
            {
                Villager v = x;
                if (v.IdleSince < 0f || v.CurrentMode != Villager.Mode.Work) continue;
                float s = Time.time - v.IdleSince;
                if (s <= 60f) continue;
                l.Add(new Issue
                {
                    Id = "idle" + v.Zdo.m_uid, Icon = VillagerIcons.For(v), Name = $"{v.VName} is idle", Sub = StatusWords.Short(v.Status), Right = $"{s / 60f:0} min", Color = KitLook.Soft,
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.For(v), $"{v.VName} is idle", $"{Villager.JobName(v.ActiveJob)}, for {s / 60f:0} min");
                        b.Text(v.Status.Length > 0 ? StatusWords.Short(v.Status) + "." : "No work found");
                        f.Big($"Open\nOpen {v.VName}'s window", () => OpenVillager(v), v.IsMine(Me));
                    }
                });
            }
            Signs(l, place);
            List<string> stuck = RouteMemory.TroubleLines(m_banner, 3);
            if (stuck.Count > 0)
                l.Add(new Issue
                {
                    Id = "stuck", Icon = VillagerIcons.Find("piece:piece_cartographytable|Wishbone"), Name = "Stuck spots", Sub = stuck[0],
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.Find("piece:piece_cartographytable|Wishbone"), "Stuck spots");
                        foreach (string t in stuck) b.Text(VillagerPanel.Sure(t));
                        b.More("Look for narrow gaps, high steps, closed doors");
                        f.Small("Reset", ForgetRoutes);
                    }
                });
            return l;
        }

        /// <summary>Buildings the settlement is missing, or that miss something.</summary>
        private void Signs(List<Issue> l, Settlement place)
        {
            if (Tree.On && !place.HasRole(RoleSign.Role.House))
                l.Add(Plain("house", VillagerIcons.Bed, "No House", "", "Hang a sign and choose House. Put a bed in it", ""));
            if (!place.HasRole(RoleSign.Role.Storehouse) && (!Tree.On || Tiers.RoleOpen(RoleSign.Role.Storehouse, m_banner)))
                l.Add(Plain("store", "piece:piece_chest_wood", "No Storage site", "", "Hang a sign by your chests: Storage site", ""));
            RoleSign tavern = place.SignOf(RoleSign.Role.Tavern);
            if (tavern == null && Tree.On && !Tiers.RoleOpen(RoleSign.Role.Tavern, m_banner)) { }
            else if (tavern == null)
                l.Add(Plain("tavern", "Tankard", "No Tavern", "No menu", "Hang a sign by your cauldron: Tavern", "Adds a menu, dining table, evenings"));
            else if (!place.Signs.Any(s => s && s.CurrentRole == RoleSign.Role.Tavern && s.TableCount > 0))
                l.Add(new Issue
                {
                    Id = "table", Icon = VillagerIcons.Find("piece:piece_table_oak|piece:piece_table"), Name = "No dining table",
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.Find("piece:piece_table_oak|piece:piece_table"), "No dining table", "In the Tavern");
                        b.Text("Build one in the Tavern");
                        b.More("Food is set out on it. Until there is one, hungry workers look through every chest.");
                        f.Small("Tavern", () => Away(() => BuildingWindow.Open(tavern)));
                    }
                });
            List<Container> full = place.Chests().Where(c => c && c.GetInventory() != null && c.GetInventory().GetEmptySlots() == 0 && !ChestLabels.IsDropOff(c)).ToList();
            if (full.Count > 0)
                l.Add(new Issue
                {
                    Id = "full", Icon = VillagerIcons.Find("piece:piece_chest_wood"), Name = $"{full.Count} full chest{(full.Count == 1 ? "" : "s")}", Sub = Off(full[0].transform.position), About = "Full chests stop the gathering",
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.Find("piece:piece_chest_wood"), "Full chests", $"{full.Count}/{place.Chests().Count}");
                        foreach (Container c in full.Take(8))
                        {
                            RoleSign s = place.BuildingOfChest(c);
                            b.Fact(s != null ? NameOf(s) : "Chest", Off(c.transform.position));
                        }
                    }
                });
        }

        private static Issue Plain(string id, string icon, string name, string sub, string text, string about) => new Issue
        {
            Id = id, Icon = VillagerIcons.Find(icon), Name = name, Sub = sub, About = about,
            Show = (b, f) => { b.Head(VillagerIcons.Find(icon), name, sub); b.Text(text); }
        };

        /// <summary>"64 m N".</summary>
        private string Off(Vector3 at) => FromStone(at - Center);

        /// <summary>The same for a building's own window, from how far it is off its stone.</summary>
        internal static string FromStone(Vector3 d)
        {
            d.y = 0f;
            if (d.magnitude < 4f) return "At the stone";
            return $"{d.magnitude:0} m {CompassWords.Point(d.x, d.z)}";
        }

        // ---------- the next tier ----------

        private string TierCount()
        {
            int t = Tiers.Stored(m_banner);
            if (t >= Tiers.Top) return "";
            List<Tiers.Item> items = Tiers.Checklist(m_banner, t + 1);
            return $"{items.Count(i => i.Done)}/{items.Count}";
        }

        private void TierPage(Page page)
        {
            Parts m = page.Mid, b = page.Body;
            int t = Tiers.Stored(m_banner);
            bool top = t >= Tiers.Top;
            Sprite star = KitLook.Star;
            if (!top)
            {
                m.Cap($"For {Tiers.Name(t + 1)}");
                List<Tiers.Item> items = Tiers.Checklist(m_banner, t + 1);
                foreach (Tiers.Item i in items) m.Done(i.Text, i.Done);
                bool ready = items.All(i => i.Done);
                int left = items.Count(i => !i.Done);
                if (Tiers.ByPrestigeOn)
                {
                    Tiers.Item other = Tiers.PrestigeItem(Me, m_banner, t + 1);
                    m.Space();
                    m.Cap("Or");
                    m.Done(other.Text, other.Done);
                    ready |= other.Done;
                }
                bool may = Tiers.CanRaise(Me, m_banner);
                page.Foot.Big($"Raise\nRaise to {Tiers.Name(t + 1)}", () => Tiers.RequestRaise(Me, m_banner), ready && may);
                if (!ready || !may) page.Foot.Note(!ready ? $"{left} left" : "Builder or employers only");
            }
            else m.Text("Highest tier");
            m.Space();
            m.Cap("Tiers");
            for (int i = 0; i <= Tiers.Top; i++)
            {
                Cell c = m.Cell(star, "", false, null);
                c.Name = Tiers.Name(i);
                c.Dim = i > t;
                if (i <= t) c.Tint = KitLook.LevelStarColor;
            }
            int n = t + 1; // the next one: what it adds is on the mouseovers
            string next = top ? "" : $"As a {Tiers.Name(n)}: ";
            b.Head(VillagerIcons.Piece(SettlementBanner.PrefabName), Tiers.Name(t), $"Tier {t + 1}/{Tiers.Top + 1}");
            if (top && !Renown.On) b.More("Each boss adds workers");
            Fact workers = b.Fact("Workers", Tiers.WorkerCap(t).ToString()), range = b.Fact("Range", $"{Tiers.RangeCap(t):0} m");
            if (!top)
            {
                workers.About = next + Tiers.WorkerCap(n);
                range.About = next + $"{Tiers.RangeCap(n):0} m";
            }
            if (Renown.On)
            {
                int low = Renown.NewcomersWant(m_banner);
                Fact rep = b.Fact("Renown", Renown.Of(m_banner).ToString(), low > 0 ? KitLook.Bad : (Color?)null);
                rep.About = (low > 0 ? $"No newcomers under {low}\n" : "") + Renown.Earns();
                b.Fact("Bosses", Renown.BossesBeaten(out string beaten)).About = beaten;
                b.Fact("Buildings", Renown.Buildings(m_banner, out string built)).About = built;
                b.Fact("Jobs", Renown.Jobs(m_banner, out string jobsHeld)).About = jobsHeld;
                b.Fact("Each day", Renown.EachDay(m_banner, out string life)).About = life;
                b.Fact("Deeds", Renown.Season(m_banner)).About = Renown.SeasonAbout();
            }
            if (Needs.On)
            {
                string now = string.Join(", ", (Tree.On ? Needs.Expected(m_banner) : Needs.All.Where(x => Needs.TierOf(x) <= t)).Select(Needs.NameOf).ToArray());
                string[] more = top ? new string[0] : Needs.All.Where(x => Needs.TierOf(x) == n && !Needs.ByTree(x)).Select(Needs.NameOf).ToArray();
                Fact needs = b.Fact("Needs", now.Length > 0 ? now : "None");
                if (more.Length > 0) needs.About = $"New Need{(more.Length == 1 ? "" : "s")}: {string.Join(", ", more)}";
            }
            if (top) return;
            if (Tree.On)
            {
                b.Cap($"As a {Tiers.Name(n)}");
                b.Fact("Tree", $"+{TreeRules.OnArrival(n)} points").About = "To spend on the Tree tab";
                return;
            }
            var jobs = new List<string>();
            for (int j = 0; j < Villager.JobCount; j++) if (Villager.Offered(j) && Tiers.JobTier((Villager.JobType)j) == n) jobs.Add(Villager.JobName((Villager.JobType)j));
            var roles = new List<string>();
            for (int r = 0; r < RoleSign.RoleTotal; r++) if (RoleSign.Offered((RoleSign.Role)r) && Tiers.RoleTier((RoleSign.Role)r) == n) roles.Add(RoleSign.RoleName((RoleSign.Role)r));
            if (jobs.Count + roles.Count > 0) b.Cap($"As a {Tiers.Name(n)}");
            if (jobs.Count > 0) b.Fact("Jobs", string.Join(", ", jobs));
            if (roles.Count > 0) b.Fact("Buildings", string.Join(", ", roles));
        }

        // ---------- while you were away ----------

        private void AwayPage(Page page)
        {
            string s = CatchUp.Summary(m_banner.NView);
            int at = s.IndexOf(": ", StringComparison.Ordinal);
            string head = at > 0 ? s.Substring(0, at) : "While you were away";
            page.Mid.Cap(head);
            if (s.Length == 0) page.Mid.Text("Nothing yet.", true);
            else foreach (string part in s.Substring(at + 2).Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries)) page.Mid.Row(null, VillagerPanel.Sure(part), "", "", false, null);
            Parts b = page.Body;
            b.Head(VillagerIcons.Find("ui:mapicon_house|piece:bed"), "While you were away");
            b.More("After trips of 1/4 day or more");
            if (KeepLoaded.IsOff(m_banner)) b.More("Work is caught up when you return");
            if (VillagerConfig.RouteMemory.Value)
            {
                b.Cap("Pathing");
                foreach (string line in RouteMemory.Describe(m_banner).Split('\n'))
                {
                    int c = line.IndexOf(": ", StringComparison.Ordinal);
                    if (c > 0) b.Fact(line.Substring(0, c), line.Substring(c + 2));
                }
            }
        }

        // ---------- everyone at once ----------

        private void EveryonePage(Page page, List<Villager> people)
        {
            string[] ids = { "alarm", "followers", "stone", "routes" };
            if (Array.IndexOf(ids, Pick) < 0) Pick = ids[0];
            bool on = m_banner.ManualAlarm;
            Sprite alarm = VillagerIcons.Find(VillagerIcons.Alarm), follow = VillagerIcons.Find(VillagerIcons.Follow),
                stone = VillagerIcons.Piece(SettlementBanner.PrefabName), way = VillagerIcons.Find("piece:piece_cartographytable|Wishbone");
            void R(string id, Sprite icon, string name, string about, string right = "")
            {
                Row r = page.Mid.Row(icon, name, "", right, Pick == id, () => Pick = id);
                r.RightColor = KitLook.Bad;
                r.About = about;
            }
            R("alarm", alarm, "Alarm", "Workers hide, guards fight. Ends once it's safe", on ? "On" : "");
            R("followers", follow, "Followers", "Brings your followers\nPortal-blocked ones stay behind");
            R("stone", stone, "Rally", "They come for 20 s");
            R("routes", way, "Routes", "For after you've moved walls");
            Parts b = page.Body, f = page.Foot;
            switch (Pick)
            {
                case "followers":
                    b.Head(follow, "Followers");
                    f.Big("Call", () => Villager.RecallAll(Me));
                    break;
                case "stone":
                    b.Head(stone, "Rally", $"{people.Count(v => v.IsMine(Me))} near");
                    f.Big("Call", () =>
                    {
                        int n = 0;
                        foreach (Villager v in People()) if (Orders.Send(Me, v, Orders.Cmd.Gather, AroundBanner(n), ZDOID.None)) n++;
                        Say(n > 0 ? $"Called {n} villager{(n == 1 ? "" : "s")} to the stone" : "None here are yours");
                    });
                    break;
                case "routes":
                    b.Head(way, "Reset routes");
                    foreach (string t in RouteMemory.TroubleLines(m_banner, 3)) b.Text(VillagerPanel.Sure(t), true);
                    f.Big("Reset", ForgetRoutes);
                    break;
                default:
                    b.Head(alarm, on ? "Alarm on" : "Alarm", on ? "By hand" : RaidAlarm.On(Center, Radius) ? "On" : "Off");
                    f.Big(on ? "Stop\nCall it off" : "Alarm", () => m_banner.SetAlarm(!m_banner.ManualAlarm));
                    break;
            }
        }

        private void ForgetRoutes()
        {
            RouteMemory.Clear(m_banner);
            Say("Routes reset");
        }

        // ---------- its name and range ----------

        private void PlacePage(Page page)
        {
            Parts m = page.Mid, b = page.Body;
            string name = m_banner.GivenName;
            bool named = name.Length > 0;
            void Rename() { if (Allowed()) SettlementNameBox.Ask(m_banner); }
            m.Cap("Name");
            m.Row(VillagerIcons.Find("Feathers"), named ? name : "No name yet", "", named ? "Rename" : "Name it", false, Rename).About =
                $"Everyone sees it\nUp to {NameRules.MaxLength} letters";
            m.Space();
            m.Amount("Range", Radius, SettlementBanner.MinRange, m_banner.MaxRangeHere, v => m_banner.RequestRange(v), v => $"{v:0} m", SettlementBanner.RangeStep);
            m.Space();
            m.Check("Keep running", "", !KeepLoaded.IsOff(m_banner), () =>
                m_banner.NView.InvokeRPC(ZNetView.Everybody, KeepLoaded.Rpc, !KeepLoaded.IsOff(m_banner)))
                .About = "Off: caught up when you return\nNeeds KeepLoadedServer or KeepLoadedHost";
            Settlement place = Place;
            b.Head(VillagerIcons.Piece(SettlementBanner.PrefabName), named ? name : "No name yet", $"{Radius:0}/{m_banner.MaxRangeHere:0} m");
            b.More("They work inside it. Smaller is quicker");
            b.Fact("Buildings", place.Signs.Count(s => s).ToString());
            b.Fact("Work areas", Areas().Count.ToString());
            b.Fact("Chests", place.Chests().Count.ToString());
            page.Foot.Big(named ? "Rename" : "Name\nName it", Rename);
            if (named) page.Foot.Small("Remove\nRemove name", () => { if (Allowed()) { m_banner.GiveName(""); Roster.AskSoon(1.5f); } }, true, "Sure?");
        }

        // ---------- the saga ----------

        private void SagaPage(Page page)
        {
            List<Saga.Entry> all = Saga.Entries(m_banner);
            if (all.Count == 0) page.Mid.Text("Nothing worth telling yet.", true);
            for (int i = all.Count - 1; i >= 0; i--)
            {
                page.Mid.Cap($"Day {all[i].Day}");
                page.Mid.Text(all[i].Text);
            }
            Parts b = page.Body;
            Villager bard = BardJob.BardAt(Center);
            b.Head(VillagerIcons.Job(Villager.JobType.Bard), "The saga");
            b.More("Raids, deaths, quests, new levels, newcomers and slain bosses are written here.");
            List<string> named = People().Where(v => !string.IsNullOrEmpty(v.Byname)).Select(v => v.FullName).ToList();
            if (named.Count > 0) { b.Cap("Known as"); foreach (string n in named) b.Text(n); }
            b.Cap("Songs");
            b.Text(SongWindow.Now(bard));
            page.Foot.Small("Songs", () => { SettlementBanner stone = m_banner; Away(() => SongWindow.OpenAtStone(stone)); }, bard != null);
        }

        // ---------- server tools ----------

        private static readonly string[] Tools = { "panels", "wanderer", "level" };
        private float m_level = 1f;
        private ZDOID m_levelOf;

        private static bool Admin => ZNet.instance != null && (ZNet.instance.IsServer() || Jotunn.Managers.SynchronizationManager.Instance.PlayerIsAdmin);

        private void ToolsPage(Page page)
        {
            if (Array.IndexOf(Tools, Pick) < 0) Pick = Tools[0];
            Sprite back = VillagerIcons.Find("ui:refresh_icon|Hammer"), wave = VillagerIcons.Find(VillagerIcons.TabVillagers), star = KitLook.Star;
            bool admin = Admin;
            void R(string id, Sprite icon, string name, string about, bool ok)
            {
                Row r = page.Mid.Row(icon, name, ok ? "" : "Admin only", "", Pick == id, () => Pick = id);
                r.Grey = !ok;
                r.About = about;
            }
            R("panels", back, "Windows", "For windows dragged out of reach\nvlg_panels_reset", true);
            R("wanderer", wave, "Wanderer", "Appears in front of you\nvlg_spawn", admin);
            R("level", star, "Level", "", admin);
            Parts b = page.Body, f = page.Foot;
            switch (Pick)
            {
                case "wanderer":
                    b.Head(wave, "Spawn wanderer", "Admin only");
                    f.Big("Bring\nBring one", () => Run("vlg_spawn", "1"), admin);
                    break;
                case "level":
                    List<Villager> near = Villager.Instances.Where(v => v && v.IsValid && v.CurrentMode != Villager.Mode.Wild).OrderBy(v => v.VName).ToList();
                    Villager at = near.Find(v => v.Zdo.m_uid == m_levelOf);
                    b.Head(star, "Set level", at != null ? $"{at.VName} {Leveling.Level(at)}" : "Choose who");
                    b.Amount("Level", m_level, 1f, Leveling.MaxLevel, v => m_level = v);
                    b.Cap("Whose");
                    foreach (Villager x in near)
                    {
                        Villager v = x;
                        b.Row(VillagerIcons.For(v), v.VName, "", $"Level {Leveling.Level(v)}", v == at, () => { m_levelOf = v.Zdo.m_uid; m_level = Leveling.Level(v); });
                    }
                    f.Big($"Set to {m_level:0}", () => LevelAsk.Send(at, Mathf.RoundToInt(m_level)), admin && at != null);
                    break;
                default:
                    b.Head(back, "Reset windows");
                    f.Big("Reset", () => PanelMover.ResetAll());
                    break;
            }
        }

        private static void Run(string name, params string[] args)
        {
            if (Plugin.Commands.TryGetValue(name, out Jotunn.Entities.ConsoleCommand cmd)) cmd.Run(args);
        }
    }
}
