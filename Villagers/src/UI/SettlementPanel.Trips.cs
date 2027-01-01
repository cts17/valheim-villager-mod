using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Overview's Trips: who's out, on what, when they're home, with a way to the Dock, where trips are sent and called
    /// off (BuildingWindow.Dock). And what the Overview tells of them: camps that have what's short, goods with no room.
    /// </summary>
    internal partial class SettlementPanel
    {
        private const string ShipIcon = "piece:Karve|piece:VikingShip";

        private static Issue Trip(string id, Sprite icon, string name, string sub, string right, string tab, string pick, Action<Parts> facts) => new Issue
        {
            Id = id, Icon = icon, Name = name, Sub = sub, Right = right, Color = KitLook.Soft,
            Show = (b, f) =>
            {
                b.Head(icon, name, sub);
                facts?.Invoke(b);
                Shown?.ToDock(b, f, tab, pick);
            }
        };

        /// <summary>The way to where trips are run from.</summary>
        private void ToDock(Parts b, Parts f, string tab, string pick)
        {
            RoleSign dock = BuildingWindow.DockOf(m_banner, tab == BuildingWindow.Ships);
            if (dock == null) { NoDock(b); return; }
            f.Big($"Open {RoleSign.RoleName(dock.CurrentRole)}\nSend trips, or call them off, there", () => Away(() => { if (!BuildingWindow.OpenTrips(dock, tab, pick)) Say("Warded"); }));
        }

        private void NoDock(Parts b)
        {
            if (Tree.On && !(Tiers.RoleOpen(RoleSign.Role.Dock, m_banner) && Tree.Has(m_banner, TreeRules.Camps)))
            {
                b.Text(UiKit.Col(KitLook.HexNeeds, Tree.Has(m_banner, TreeRules.Camps) ? "Carts leave from a Storage site, ships from a Dock. Hang its sign" : "Carts need Work camps, ships need a Dock. Both are on the Tree"));
                return;
            }
            int opens = Tiers.RoleTier(RoleSign.Role.Dock);
            b.Text(UiKit.Col(KitLook.HexNeeds, !Tree.On && Tiers.Of(m_banner) < opens ? $"Trips are sent from a Dock. That {char.ToLowerInvariant(Tiers.OpensAt(opens)[0]) + Tiers.OpensAt(opens).Substring(1)}" : "No Dock near you here. Hang a building sign, then set it to Dock"));
            b.More("A Dock without water will do for carts");
        }

        /// <summary>Everything of yours that's out or about to leave, the next home first.</summary>
        private List<Issue> UnderWay()
        {
            var l = new List<KeyValuePair<float, Issue>>();
            void Add(float left, Issue i) => l.Add(new KeyValuePair<float, Issue>(left, i));
            Sprite camp = VillagerIcons.Piece(Expedition.CampPrefab), ship = VillagerIcons.Find(ShipIcon);
            foreach (Expedition.Camp x in BuildingWindow.MyCamps())
            {
                Expedition.Camp c = x;
                string name = $"{BuildingWindow.CampName(c)}, {CampSources.BiomeName(c.Pos)}", id = BuildingWindow.CampId(c);
                foreach (Expedition.TripThere x2 in BuildingWindow.Out(c))
                {
                    Expedition.TripThere t = x2;
                    string left = TripPlanRules.Time(t.Minutes * 60f);
                    Add(t.Minutes * 60f, Trip("out" + t.Id, camp, name, BuildingWindow.Phase(t), left, BuildingWindow.Camps, id, b =>
                    {
                        b.Fact("Crew", t.Names);
                        b.Fact("Home in", left);
                    }));
                }
                foreach (List<Villager> x3 in BuildingWindow.Leaving(c))
                {
                    List<Villager> party = x3;
                    string waits = party.Select(Expedition.WaitsFor).FirstOrDefault(w => w.Length > 0) ?? "";
                    Add(0f, Trip("off" + TripOrders.IdOf(party[0]), camp, name, "Getting ready", "Soon", BuildingWindow.Camps, id, b =>
                    {
                        b.Fact("Crew", string.Join(", ", party.Select(v => v.VName)));
                        b.Fact("Work", TripPlanRules.DaysText(TripOrders.Of(party[0])?.Days ?? 1));
                        if (waits.Length > 0) b.Text(UiKit.Col(KitLook.HexNeeds, VillagerPanel.Sure(waits) + "."));
                    }));
                }
            }
            if (CargoRun.Any)
            {
                CargoRun.AskList(Me);
                foreach (CargoRun.Boat x in CargoRun.Boats.Where(x => Geo.FlatDist(x.Home, Center) < 3f))
                {
                    bool fish = x.What == CargoRun.Fishing;
                    string left = TripPlanRules.Time(x.Left), phase = BuildingWindow.Phase(x);
                    string names = x.Names;
                    string to = fish ? BuildingWindow.FishGroup : TraderPosts.Found().Find(p => p.Name == x.To)?.Id;
                    Add(x.Left, Trip($"boat{x.What}{x.To}{l.Count}", ship, fish ? "Fishing boat" : $"Trade with {x.To}", phase, left, BuildingWindow.Ships, to, b =>
                    {
                        b.Fact("Aboard", names);
                        b.Fact("Home in", left);
                    }));
                }
                foreach (CargoRun.Harbour h in CargoRun.Harbours.Where(h => Geo.FlatDist(h.At, Center) > 3f))
                {
                    string name = BuildingWindow.HarbourName(h), id = BuildingWindow.HarbourId(h);
                    if (h.Due >= 0) Add(h.Due, Trip("to" + id, ship, "Goods to " + name, h.Due == 0 ? "Unloading" : "On her way", h.Due == 0 ? "Now" : TripPlanRules.Time(h.Due), BuildingWindow.Ships, id, null));
                    if (h.Home >= 0) Add(h.Home, Trip("from" + id, ship, "Ship from " + name, "Coming home", TripPlanRules.Time(h.Home), BuildingWindow.Ships, id, null));
                }
            }
            return l.OrderBy(x => x.Key).Select(x => x.Value).ToList();
        }

        private void TripsPage(Page page, List<Issue> out1)
        {
            List<Expedition.Camp> camps = Expedition.On ? BuildingWindow.MyCamps().OrderBy(c => Geo.FlatDist(c.Pos, Center)).ToList() : new List<Expedition.Camp>();
            Sprite icon = VillagerIcons.Piece(Expedition.CampPrefab);
            List<Issue> idle = camps.Where(c => BuildingWindow.Out(c).Count + BuildingWindow.Leaving(c).Count == 0).Select(c =>
                Trip("camp" + BuildingWindow.CampId(c), icon, $"{BuildingWindow.CampName(c)}, {CampSources.BiomeName(c.Pos)}", c.Open ? "Nobody there" : "Closed", SeaTrip.Far(Geo.FlatDist(c.Pos, Center)), BuildingWindow.Camps, BuildingWindow.CampId(c), b =>
                {
                    for (int k = 0; k < Expedition.KindCount; k++)
                        if (Expedition.KindOn(k) && c.Allows(k) && c.Amount(k, 7) > 0) b.Fact(BuildingWindow.s_tripNames[k], c.Amount(k, 7).ToString());
                })).ToList();
            List<Issue> all = out1.Concat(idle).ToList();
            Issue at = Picked(all, x => x.Id);
            page.Mid.Cap("Under way");
            foreach (Issue i in out1) IssueRow(page, i, i == at);
            if (out1.Count == 0) page.Mid.Text("Nobody is out", true);
            if (idle.Count > 0) page.Mid.Cap("Camps with nobody there");
            foreach (Issue i in idle) IssueRow(page, i, i == at);
            if (at != null) { at.Show(page.Body, page.Foot); return; }
            page.Body.Head(VillagerIcons.Building(RoleSign.Role.Dock), "Trips");
            page.Body.More("Crews to your work camps, goods, fishing boats, trade");
            ToDock(page.Body, page.Foot, camps.Count > 0 || !CargoRun.Any ? BuildingWindow.Camps : BuildingWindow.Ships, null);
        }

        // ---------- trips worth sending ----------

        /// <summary>Something the settlement is short of that one of your camps has.</summary>
        private class Idea { public string Item, Why; public int Short, Kind; public bool Crypt; public Expedition.Camp Camp; }

        /// <summary>
        /// What's below its Keep in the Stock tab, and what approved gear waits for, where a camp of yours with nobody there has
        /// it and someone living here could fetch it. Only told: you send them.
        /// </summary>
        private List<Idea> Ideas(List<Villager> people)
        {
            var l = new List<Idea>();
            if (!Expedition.On || Me == null || !Tiers.Opens(m_banner, TreeRules.Camps, Tiers.Homestead)) return l;
            List<Expedition.Camp> camps = BuildingWindow.MyCamps().Where(c => c.Open && BuildingWindow.Out(c).Count == 0 && BuildingWindow.Leaving(c).Count == 0).OrderBy(c => Geo.FlatDist(c.Pos, Center)).ToList();
            if (camps.Count == 0) return l;
            Settlement place = Place;
            Dictionary<string, int> stock = place.Stock();
            int Have(string prefab) => stock.TryGetValue(prefab, out int n) ? n : 0;
            var lacks = new Dictionary<string, int>();
            var why = new Dictionary<string, string>();
            void Lack(string item, int n, string reason)
            {
                if (n <= 0) return;
                lacks.TryGetValue(item, out int had);
                lacks[item] = Mathf.Max(had, n);
                if (!why.ContainsKey(item)) why[item] = reason;
            }
            foreach (KeyValuePair<string, StockRule> r in StockControl.Rules(place))
                if (r.Value.Min > 0) Lack(r.Key, r.Value.Min - Have(r.Key), $"You keep {r.Value.Min}, there {(Have(r.Key) == 1 ? "is" : "are")} {Have(r.Key)}");
            if (VillagerConfig.VillagerRequests.Value)
                foreach (VillagerRequest q in Asked(RequestKind.Gear))
                {
                    if (WaitsForYou(place, q) || Requests.WhoIsOnIt(q) != null || ChestUtil.FindChestWith(Center, Radius, q.Matches, Center) != null) continue;
                    string made = GearChoice.Choosable(q.What) ? GearChoice.Of(q.From, q.What) : q.What.StartsWith("item:", StringComparison.Ordinal) ? q.What.Substring(5) : "";
                    Recipe recipe = made.Length > 0 ? CraftUtil.RecipeFor(made) : null;
                    if (recipe == null) continue;
                    foreach (Piece.Requirement need in recipe.m_resources)
                    {
                        if (need.m_resItem == null || need.m_amount <= 0) continue;
                        string item = need.m_resItem.gameObject.name, reason = $"{q.From.VName} waits for it: {VillagerPanel.Sure(q.Label)}";
                        int n = need.m_amount - Have(item);
                        if (item != "Bronze") { Lack(item, n, reason); continue; }
                        Lack("Copper", n * 2 - Have("Copper"), reason); // what bronze is made of
                        Lack("Tin", n - Have("Tin"), reason);
                    }
                }
            foreach (KeyValuePair<string, int> x in lacks.OrderByDescending(x => x.Value))
                foreach (Expedition.Camp c in camps)
                {
                    int n = x.Value;
                    bool crypt = c.Crypt && c.Allows(Expedition.KindOre) && (x.Key == "IronScrap" || x.Key == "Iron");
                    int kind = crypt ? Expedition.KindOre : -1;
                    if (crypt && x.Key == "Iron") n -= Have("IronScrap");
                    for (int k = 0; k < Expedition.KindCount && kind < 0; k++)
                    {
                        string from = c.Allows(k) && Expedition.KindOn(k) && c.Gives[k] != null && c.Amount(k, 7) > 0 ? c.Gives[k].Find(p => p == x.Key || CampRules.BarOf(p) == x.Key) : null;
                        if (from == null) continue;
                        kind = k;
                        if (from != x.Key) n -= Have(from); // that will be smelted
                    }
                    if (kind < 0 || !people.Any(v => v.IsMine(Me) && v.MainJob == BuildingWindow.s_tripJobs[kind])) continue;
                    if (n > 0) l.Add(new Idea { Item = x.Key, Why = why[x.Key], Short = n, Kind = kind, Crypt = crypt, Camp = c });
                    break;
                }
            return l.Take(3).ToList();
        }

        private Issue Suggest(Idea i, List<Villager> people)
        {
            string name = UiKit.ItemName(i.Item), camp = $"{BuildingWindow.CampName(i.Camp)}, {CampSources.BiomeName(i.Camp.Pos)}";
            return new Issue
            {
                Id = "low" + i.Item, Icon = UiKit.ItemIcon(i.Item), Name = $"{name} is low", Sub = $"The {char.ToLowerInvariant(camp[0]) + camp.Substring(1)} has some", Right = $"{i.Short} short", Color = KitLook.Soft, About = i.Why,
                Show = (b, f) =>
                {
                    b.Head(UiKit.ItemIcon(i.Item), $"{name} is low", $"{i.Short} short");
                    b.Text(i.Why + ".");
                    b.Fact("Camp", camp);
                    b.Fact("Way", SeaTrip.Far(Geo.FlatDist(i.Camp.Pos, Center)));
                    int free = BuildingWindow.Ready(people, BuildingWindow.s_tripJobs[i.Kind]).Count;
                    b.Fact(Expedition.KindWorkers[i.Kind], free == 0 ? "None free" : $"{free} free", free == 0 ? KitLook.Needs : (Color?)null);
                    RoleSign dock = BuildingWindow.DockOf(m_banner);
                    if (dock == null) { NoDock(b); return; }
                    float aDay = i.Crypt ? Expedition.CryptADay(i.Camp.Growth) : BuildingWindow.Ready(people, BuildingWindow.s_tripJobs[i.Kind]).Take(1).Sum(v => Expedition.Load(i.Camp, v, false, i.Kind));
                    int days = aDay > 0f ? TripPlanRules.Days(Mathf.CeilToInt(i.Short / aDay)) : 1;
                    f.Big($"Plan trip\nAt the {RoleSign.RoleName(dock.CurrentRole)}. Nobody leaves until you send them", () => Away(() => { if (!BuildingWindow.OpenPlan(dock, BuildingWindow.CampId(i.Camp), i.Kind, i.Crypt, days)) Say("Warded"); }));
                }
            };
        }

        /// <summary>Goods that came by ship and find no room, for the Overview.</summary>
        private void CargoNeeds(List<Issue> l)
        {
            Dictionary<string, int> stuck = CargoRun.Stuck(m_banner);
            if (stuck.Count == 0) return;
            l.Add(new Issue
            {
                Id = "cargo", Icon = VillagerIcons.Find("piece:Karve|piece:VikingShip"), Name = "No room for cargo", Sub = CargoRun.Words(stuck, 2), Right = stuck.Values.Sum().ToString(), About = "It came by ship and waits at the stone",
                Show = (b, f) =>
                {
                    b.Head(VillagerIcons.Find("piece:Karve|piece:VikingShip"), "No room for cargo", "It waits at the stone");
                    b.Text("Build another chest, or make room in one. It's stored by itself then.");
                    foreach (KeyValuePair<string, int> kv in stuck.OrderByDescending(kv => kv.Value)) b.Fact(UiKit.ItemName(kv.Key), kv.Value.ToString());
                }
            });
        }
    }
}
