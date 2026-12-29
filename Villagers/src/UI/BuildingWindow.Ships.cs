using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A Dock's Ships tab: your other settlements at the left, the goods in these chests or in theirs in the middle, and at the right
    /// the ship, who sails her, what goes over and what she brings back. Under them the traders you've found, and open water to
    /// fish (BuildingWindow.Voyages). A ship sails when you send her, never by herself.
    /// </summary>
    internal partial class BuildingWindow
    {
        private const float FarFromDock = 200f; // a ship may stop this far short of the other dock

        // the load being put together, for this settlement and that one
        private readonly Dictionary<string, int> m_cargo = new Dictionary<string, int>(), m_back = new Dictionary<string, int>();
        private string m_backFrom = "";
        private bool m_bringing; // the middle shows their goods
        private ZDOID m_cargoWith = ZDOID.None, m_cargoWho = ZDOID.None;
        private float m_cargoSent = -10f;
        private class LastCargo { public List<KeyValuePair<string, int>> Out, Back; }
        private static readonly Dictionary<string, LastCargo> s_lastCargo = new Dictionary<string, LastCargo>(); // by way: what was last sent and brought

        internal static string HarbourId(CargoRun.Harbour h) => $"{h.At.x:0}:{h.At.z:0}";
        internal static string HarbourName(CargoRun.Harbour h) => h.Name.Length > 0 ? h.Name : CampSources.BiomeName(h.At);
        private static int StackSize(string prefab) => Mathf.Max(1, UiKit.ItemData(prefab)?.m_shared.m_maxStackSize ?? 1);

        private void CargoTab(Page page, List<Villager> people)
        {
            Hugin.Tip(Hugin.Cargo);
            CargoRun.AskList(Me);
            List<TraderPosts.Post> posts = CargoRun.Lets(CargoRun.Trade) ? TraderPosts.Found().OrderBy(x => Geo.FlatDist(x.At, Center)).ToList() : new List<TraderPosts.Post>();
            List<CargoRun.Harbour> all = CargoRun.Harbours.Where(h => Geo.FlatDist(h.At, Center) > 3f).OrderBy(h => Geo.FlatDist(h.At, Center)).ToList();
            CargoRun.Harbour to = all.Find(h => HarbourId(h) == Group) ?? all.FirstOrDefault(h => h.HasDock) ?? all.FirstOrDefault();
            bool fishing = CargoRun.Lets(CargoRun.Fishing);
            TraderPosts.Post post = posts.Find(x => x.Id == Group);
            if (Group == FishGroup && fishing || post != null) to = null;
            else if (to != null) Group = HarbourId(to);
            else if (fishing) Group = FishGroup;
            else if (posts.Count > 0) { post = posts[0]; Group = post.Id; }
            foreach (CargoRun.Harbour h in all)
                Tag(page, HarbourId(h), $"{HarbourName(h)}\n{(h.HasDock ? "" : "No Dock there. ")}{SeaTrip.Far(Geo.FlatDist(h.At, Center))} away", h.Due > 0 ? TripPlanRules.Time(h.Due) : h.Due == 0 ? "Unloading" : "", h.Waiting > 0);
            foreach (TraderPosts.Post x in posts)
            {
                CargoRun.Boat out1 = BoatTo(CargoRun.Trade, x.Name);
                Tag(page, x.Id, $"{x.Name}\nTrader, {SeaTrip.Far(Geo.FlatDist(x.At, Center))} away", out1 != null ? TripPlanRules.Time(out1.Left) : "");
            }
            if (fishing)
            {
                CargoRun.Boat boat = BoatTo(CargoRun.Fishing, "");
                Tag(page, FishGroup, "Fishing boat\nOut to open water", boat != null ? TripPlanRules.Time(boat.Left) : "");
            }
            if (to == null && Group == FishGroup && fishing) { FishPage(page, people); return; }
            if (to == null && post != null) { TradePage(page, post, people); return; }
            if (to == null)
            {
                page.Mid.Text(!CargoRun.On ? "Cargo ships are off on this server" : CargoRun.Asked ? "Looking for your other settlements..." : "This is your only settlement. Found another by the water, with a Dock, to send goods there");
                return;
            }
            page.Find = "Find goods";
            Dictionary<string, int> spare = CargoRun.Spare(Place);
            if (m_backFrom != HarbourId(to)) { m_backFrom = HarbourId(to); m_back.Clear(); }
            Within(m_cargo, spare);
            if (to.Stock != null) Within(m_back, to.Stock);
            page.Mid.Choice($"Send{(m_cargo.Count > 0 ? $" ({m_cargo.Count})" : "")}", 2, !m_bringing, () => { m_bringing = false; Pick = null; });
            page.Mid.Choice($"Bring back{(m_back.Count > 0 ? $" ({m_back.Count})" : "")}", 2, m_bringing, () => { m_bringing = true; Pick = null; });
            Dictionary<string, int> load = m_bringing ? m_back : m_cargo, from = m_bringing ? to.Stock ?? new Dictionary<string, int>() : spare;
            var goods = from.Where(kv => kv.Value > 0).Select(kv => new { Item = kv.Key, Have = kv.Value, Name = UiKit.ItemName(kv.Key), Kind = StockItems.All.FirstOrDefault(i => i.Prefab == kv.Key) })
                .OrderBy(g => g.Kind != null ? (int)g.Kind.Kind : 99).ThenBy(g => g.Kind != null && g.Kind.Tier >= 0 ? g.Kind.Tier : 99).ThenBy(g => g.Name, StringComparer.CurrentCulture).ToList();
            var shown = goods.Where(g => Finds(g.Name)).ToList();
            if (goods.All(g => g.Item != Pick)) Pick = shown.Count > 0 ? shown[0].Item : null;
            foreach (var x in shown)
            {
                string item = x.Item;
                load.TryGetValue(item, out int n);
                Cell c = page.Mid.Cell(UiKit.ItemIcon(item), n > 0 ? $"{Few(n)}/{Few(x.Have)}" : Few(x.Have), item == Pick, () => Pick = item);
                c.Star = n > 0;
                c.Hover = x.Name;
            }
            if (shown.Count == 0) page.Mid.Text(Find.Length > 0 ? "No match" : !m_bringing ? "Nothing in the chests to send" : to.Stock == null ? $"Nobody knows what {HarbourName(to)} has. Visit it once" : "Nothing there to spare", true);
            CargoPane(page.Body, page.Foot, to, people, spare);
        }

        /// <summary>No more of anything than there still is.</summary>
        private static void Within(Dictionary<string, int> load, Dictionary<string, int> have)
        {
            foreach (string k in load.Keys.ToList())
            {
                have.TryGetValue(k, out int n);
                if (load[k] > n) load[k] = n;
                if (load[k] <= 0) load.Remove(k);
            }
        }

        private void CargoPane(Parts b, Parts f, CargoRun.Harbour to, List<Villager> people, Dictionary<string, int> spare)
        {
            Vector3 d = to.At - Center;
            string name = HarbourName(to);
            b.Head(VillagerIcons.Piece(SettlementBanner.PrefabName), "To " + name, $"{SeaTrip.Far(Geo.FlatDist(to.At, Center))} {CompassWords.Point(d.x, d.z)}");
            b.More("The goods go into her hold. She unloads even if nobody is there. They're in the chests once you visit. What finds no room waits at the stone");
            b.More("Bring back: she takes these from the chests over there, then unloads here by herself. If there's less by then, she brings what there is");
            b.More("Goods you Keep, on a settlement's Stock tab, stay there");
            if (to.Due >= 0) b.Fact("Ship on her way", to.Due == 0 ? "Unloading" : $"There in {TripPlanRules.Time(to.Due)}");
            if (to.Home >= 0) b.Fact("Ship coming home", $"Here in {TripPlanRules.Time(to.Home)}");
            if (to.Waiting > 0) b.Text(UiKit.Col(KitLook.HexNeeds, $"{to.Waiting} goods lie at the stone there, not in the chests yet"));
            if (!CargoRun.On) { b.Text(UiKit.Col(KitLook.HexBad, "Cargo ships are off on this server")); return; }
            if (Tiers.Of(m_banner) < Tiers.Homestead) { b.Text(UiKit.Col(KitLook.HexNeeds, "Ships sail from " + Tiers.Name(Tiers.Homestead))); return; }
            if (!to.HasDock) { b.Text(UiKit.Col(KitLook.HexNeeds, $"{name} has no Dock. Hang a sign there set to Dock")); return; }
            if (Time.time - m_cargoSent < 4f) { b.Text("She's casting off...", true); return; }

            Expedition.Ride with = PickShip(b);
            if (with == null) return;

            Villager who = PickSailor(b, people);

            // the load
            b.Line();
            int slots = HoldOf(b, f, with, out int full), room = Mathf.Max(0, slots - full);
            int used = CargoRules.Used(m_cargo, StackSize), usedBack = CargoRules.Used(m_back, StackSize);
            b.Fact("Hold, going", $"{full + used} of {slots} slots", used > room ? KitLook.Bad : (Color?)null);
            b.Fact("Hold, coming back", $"{usedBack} of {slots} slots", usedBack > slots ? KitLook.Bad : (Color?)null);
            if (full > 0) b.More("What's in her hold already goes along");
            string pick = Pick;
            Dictionary<string, int> load = m_bringing ? m_back : m_cargo, from = m_bringing ? to.Stock ?? new Dictionary<string, int>() : spare;
            if (pick != null && from.TryGetValue(pick, out int have))
            {
                load.TryGetValue(pick, out int now);
                int most = CargoRules.Most(load, StackSize, pick, m_bringing ? slots : room, have);
                if (most <= 0) b.Fact(UiKit.ItemName(pick), "The hold is full");
                else
                    b.Amount(UiKit.ItemName(pick), Mathf.Min(now, most), 0f, most, v =>
                    {
                        int n = Mathf.RoundToInt(v);
                        if (n > 0) load[pick] = n; else load.Remove(pick);
                    });
            }
            void List(string cap, Dictionary<string, int> l)
            {
                if (l.Count == 0) return;
                b.Cap(cap);
                foreach (KeyValuePair<string, int> kv in l.OrderByDescending(kv => kv.Value).ToList()) b.Fact(UiKit.ItemName(kv.Key), kv.Value.ToString());
            }
            List("Goes over", m_cargo);
            List("Comes back", m_back);

            // the way
            string stop = who == null ? "Nobody here is free to sail" : m_cargo.Count == 0 && m_back.Count == 0 && full == 0 ? "Pick goods, then slide how many" : used > room || usedBack > slots ? "That's more than she holds" : "";
            bool known = WayBy("dock" + HarbourId(to), to.Dock, with, FarFromDock, "their Dock", "", out float metres, out byte[] way, out string no);
            float oneWay = known ? TripPlanRules.Travel(metres, true) * (who != null ? LevelPerks.SeaTrip(who) : 1f) : 0f;
            if (known) b.Fact("Way", $"{SeaTrip.Far(metres)}, {TripPlanRules.Time(oneWay)}");
            else if (no.Length == 0) b.Text("Looking for a way there...", true);
            if (no.Length > 0) b.Text(UiKit.Col(KitLook.HexBad, no));
            else if (stop.Length > 0) b.Text(UiKit.Col(who == null || used > room || usedBack > slots ? KitLook.HexBad : KitLook.HexSoft, stop));

            string route = $"{Center.x:0}:{Center.z:0}>{HarbourId(to)}";
            f.Big("Send her", () => SendCargo(to, with, who, way, oneWay, route), known && stop.Length == 0);
            if (m_cargo.Count + m_back.Count > 0) f.Small("Clear", () => { m_cargo.Clear(); m_back.Clear(); });
            else if (s_lastCargo.TryGetValue(route, out LastCargo last))
            {
                string Told(string how, List<KeyValuePair<string, int>> l) => l.Count > 0 ? $"\n{how}: {CargoRun.Words(l.ToDictionary(kv => kv.Key, kv => kv.Value), 6)}" : "";
                f.Small("Same again" + Told("Send", last.Out) + Told("Bring back", last.Back), () =>
                {
                    foreach (KeyValuePair<string, int> kv in CargoRules.Again(last.Out, k => spare.TryGetValue(k, out int n) ? n : 0, StackSize, room)) m_cargo[kv.Key] = kv.Value;
                    foreach (KeyValuePair<string, int> kv in CargoRules.Again(last.Back, k => to.Stock != null && to.Stock.TryGetValue(k, out int n) ? n : 0, StackSize, slots)) m_back[kv.Key] = kv.Value;
                });
            }
        }

        /// <summary>The ship at your Dock that goes, or null after saying there's none.</summary>
        private Expedition.Ride PickShip(Parts b)
        {
            List<Expedition.Ride> ships = Expedition.RidesHere(Center, Radius).Where(r => r.Sea).ToList();
            Expedition.Ride with = ships.Find(r => r.Vehicle.GetZDO().m_uid == m_cargoWith) ?? ships.FirstOrDefault();
            if (with == null)
            {
                b.Text(UiKit.Col(KitLook.HexNeeds, "No free ship at a Dock here"));
                b.More("Moor a karve or a longship at your Dock");
                return null;
            }
            b.Cap("Ship");
            foreach (Expedition.Ride x in ships.Take(6))
            {
                ZDOID id = x.Vehicle.GetZDO().m_uid;
                b.Choice(VillagerPanel.Sure(x.Name), 3, x == with, () => m_cargoWith = id);
            }
            return with;
        }

        /// <summary>Who sails her, or null after saying nobody's free.</summary>
        private Villager PickSailor(Parts b, List<Villager> people)
        {
            List<Villager> free = people
                .Where(v => v.IsMine(Me) && v.CurrentMode == Villager.Mode.Work && Expedition.State(v) == Expedition.Home && !v.IsDown && !TripOrders.Resting(v) && !TripOrders.Has(v) && !Winter.IsSick(v) && Families.StaysHome(v).Length == 0)
                .OrderBy(v => v.MainJob == Villager.JobType.Fisher ? 0 : v.MainJob == Villager.JobType.Guard ? 2 : 1).ThenBy(v => v.VName).ToList();
            Villager who = free.Find(v => v.Zdo.m_uid == m_cargoWho) ?? free.FirstOrDefault();
            b.Cap("Who sails her");
            if (who == null) b.Text(UiKit.Col(KitLook.HexBad, "Nobody here is free"));
            foreach (Villager x in free.Take(6))
            {
                ZDOID id = x.Zdo.m_uid;
                b.Choice(x.VName, 3, x == who, () => m_cargoWho = id);
            }
            StayHome(b, people.Where(v => v.IsMine(Me)));
            return who;
        }

        /// <summary>What's in her hold already. Gives the slots she has, and how many are taken.</summary>
        private int HoldOf(Parts b, Parts f, Expedition.Ride with, out int full)
        {
            Container hold = CargoRun.Hold(with.Vehicle);
            Inventory inside = hold != null ? hold.GetInventory() : null;
            full = inside != null ? inside.NrOfItems() : 0;
            if (full > 0)
            {
                b.Fact("Aboard already", CargoRun.Words(CargoRun.Count(inside), 3));
                Ship ship = with.Vehicle.GetComponent<Ship>();
                f.Small("Empty hold\nPut what's in her hold into the chests here", () => { if (Allowed()) Say(CargoRun.EmptyHold(m_banner, ship)); });
            }
            return inside != null ? inside.GetWidth() * inside.GetHeight() : 0;
        }

        private void SendCargo(CargoRun.Harbour to, Expedition.Ride with, Villager who, byte[] way, float oneWay, string route)
        {
            if (Me == null || !Allowed()) return;
            string no = CargoRun.Send(Me, m_banner, to, with, who, m_cargo, m_back, way, oneWay);
            if (no.Length > 0) { Say(no); return; }
            if (m_cargo.Count + m_back.Count > 0) s_lastCargo[route] = new LastCargo { Out = m_cargo.ToList(), Back = m_back.ToList() };
            m_cargo.Clear();
            m_back.Clear();
            m_cargoSent = Time.time;
        }
    }
}
