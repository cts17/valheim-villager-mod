using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>On a Dock's Ships tab: a boat out fishing for a few days, and goods sold to a trader you've found.</summary>
    internal partial class BuildingWindow
    {
        internal const string FishGroup = "fishing";
        private const float FarFromTrader = 1000f; // the crew walks this far from the shore at most

        private readonly Dictionary<string, int> m_sale = new Dictionary<string, int>(); // what goes to the trader
        private string m_saleTo = "";
        private int m_boatDays = 2, m_boatCrew = 99;

        /// <summary>This settlement's boat that's out for this, or null.</summary>
        private CargoRun.Boat BoatTo(int what, string name) =>
            CargoRun.Boats.Where(x => x.What == what && Geo.FlatDist(x.Home, Center) < 3f && (name.Length == 0 || x.To == name)).OrderBy(x => x.Left).FirstOrDefault();

        /// <summary>False, with the reason said, when no ship can leave from here now.</summary>
        private bool CanSail(Parts b, string choice)
        {
            if (!Tiers.Opens(m_banner, choice, Tiers.Homestead)) { b.Text(UiKit.Col(KitLook.HexNeeds, Tree.On ? Tree.Says(choice) : "Ships sail from " + Tiers.Name(Tiers.Homestead))); return false; }
            if (Time.time - m_cargoSent < 4f) { b.Text("She's casting off...", true); return false; }
            return true;
        }

        private Vector3 DockHere()
        {
            Expedition.Ride r = Expedition.RidesHere(Center, Radius).FirstOrDefault(x => x.Sea);
            return r != null ? r.Vehicle.transform.position : Center;
        }

        // ---------- fishing ----------

        private void FishPage(Page page, List<Villager> people)
        {
            List<FishingGrounds.Ground> found = FishingGrounds.Near(DockHere(), out bool looking).OrderBy(x => Geo.FlatDist(x.At, Center)).ToList();
            page.Mid.Text("Waters you've explored", true);
            FishingGrounds.Ground g = Picked(found, x => x.Biome);
            foreach (FishingGrounds.Ground x in found)
            {
                string biome = x.Biome;
                Row r = page.Mid.Row(UiKit.ItemIcon(x.Catch.Fish), x.Name, $"{UiKit.ItemName(x.Catch.Fish)}. Bait: {UiKit.ItemName(x.Catch.Bait)}", SeaTrip.Far(Geo.FlatDist(x.At, Center)), x == g, () => Pick = biome);
            }
            if (looking) page.Mid.Text("Looking for deep water...", true);
            else if (found.Count == 0) page.Mid.Text("No deep water near here that you've explored. Sail out once yourself");
            FishPane(page.Body, page.Foot, g, people);
        }

        private void FishPane(Parts b, Parts f, FishingGrounds.Ground g, List<Villager> people)
        {
            b.Head(VillagerIcons.Find("piece:Karve|piece:VikingShip"), "Fishing boat", g != null ? g.Name : "Open water");
            b.More("Fishers take a ship from your Dock out to deep water. They fish from the boat for as long as you say, then sail home. The catch goes into the chests by itself");
            foreach (CargoRun.Boat x in CargoRun.Boats.Where(x => x.What == CargoRun.Fishing && Geo.FlatDist(x.Home, Center) < 3f).OrderBy(x => x.Left)) // each boat that's out
            {
                BoatOut(b, x);
                if (x.Phase != 2) CallHome(f, x.Names, x.Id, x.Phase == 0 ? "They turn round now, without a catch" : "They stop fishing now and bring their catch so far");
            }
            if (g == null || !CanSail(b, "boats")) return;
            Expedition.Ride with = PickShip(b);
            if (with == null) return;
            List<Villager> able = Ready(people, Villager.JobType.Fisher);
            int most = Mathf.Min(able.Count, Expedition.Seats(with.Vehicle)), crew = Mathf.Clamp(m_boatCrew, 1, Mathf.Max(1, most));
            b.Line();
            b.Amount("Days of fishing", m_boatDays, 1f, TripPlanRules.MostDays, v => m_boatDays = Mathf.RoundToInt(v));
            if (most > 1) b.Amount("Fishers", crew, 1f, most, v => m_boatCrew = Mathf.RoundToInt(v));
            else b.Fact("Fishers", most == 0 ? "Nobody free" : able[0].VName, most == 0 ? KitLook.Bad : (Color?)null);
            List<Villager> going = able.Take(crew).ToList();
            string stop = most == 0 ? "None of your fishers here can go" : "";

            bool known = WayBy($"fish{g.At.x:0}:{g.At.z:0}", g.At, with, 200f, "there", "", out float metres, out byte[] way, out string no);
            if (no.Length > 0 && g.Try + 1 < g.Spots.Count) { g.Try++; no = ""; } // the next nearest, then
            float oneWay = known ? TripPlanRules.Travel(metres, true) * (going.Count > 0 ? LevelPerks.SeaTrip(going[0]) : 1f) : 0f, total = TripPlanRules.Total(m_boatDays, oneWay, TripOrders.DaySeconds);

            // the hold, the bait and the catch
            int slots = HoldOf(b, f, with, out int full);
            Settlement home = Place;
            float mead = 1f;
            int foods = 0;
            if (known)
            {
                b.Fact("Way", $"{SeaTrip.Far(metres)}, {TripPlanRules.Time(oneWay)}");
                b.Fact("Home in", TripPlanRules.Time(total * TripOrders.DaySeconds));
                if (VillagerConfig.CampSupplies.Value)
                {
                    foods = TripPlanRules.Foods(crew, total);
                    int has = TripSupplies.Foods(home), meadNeed = TripPlanRules.Meads(crew, total), meads = TripSupplies.Meads(home);
                    mead = TripPlanRules.MeadFactor(Mathf.Min(meads, meadNeed), meadNeed);
                    b.Fact("Food", $"{foods} of {has}", has < foods ? KitLook.Bad : (Color?)null);
                    b.Fact("Mead", $"{meadNeed} of {meads}", meads < meadNeed ? KitLook.Needs : (Color?)null);
                    b.More("They take 3 foods a day each from the chests, travel included. Mead is optional: 1 a day each, or they bring 10 % less");
                    if (has < foods && stop.Length == 0) stop = "There isn't enough food in the chests";
                }
            }
            CargoRun.Spare(home).TryGetValue(g.Catch.Bait, out int baits);
            int could = VoyageDealRules.Fish(VillagerConfig.BoatFish.Value, m_boatDays, crew, mead);
            float chance = VillagerConfig.FishChance.Value;
            int stack = StackSize(g.Catch.Fish), baitStack = StackSize(g.Catch.Bait);
            int Room(int bait) => Mathf.Max(0, slots - full - (bait + baitStack - 1) / baitStack) * stack; // the bait takes slots of its own
            int fish = Mathf.Min(could, Room(CampRules.BaitFor(could, chance))), need = CampRules.BaitFor(fish, chance), takes = Mathf.Min(baits, need);
            int lands = CampRules.Catch(fish, takes, chance, out _);
            b.Fact(UiKit.ItemName(g.Catch.Bait), $"{need} of {baits}", baits < need ? baits < CampRules.LeastBait ? KitLook.Bad : KitLook.Needs : (Color?)null);
            b.Fact("Catch", $"{lands} {UiKit.ItemName(g.Catch.Fish)}", lands == 0 ? KitLook.Bad : (Color?)null);
            b.More($"Up to {VillagerConfig.BoatFish.Value} fish a day for each fisher. Bait they don't use comes home");
            if (stop.Length == 0) stop = fish == 0 ? "The hold is full" : baits < Mathf.Min(need, CampRules.LeastBait) ? $"They need {UiKit.ItemName(g.Catch.Bait)} from the chests" : "";

            if (!known && no.Length == 0) b.Text("Looking for a way there...", true);
            if (no.Length > 0) stop = no;
            if (stop.Length > 0) b.Text(UiKit.Col(KitLook.HexBad, stop));
            f.Big("Send them", () =>
            {
                if (Me == null || !Allowed()) return;
                if (foods > 0 && TripSupplies.Foods(home) < foods) { Say("There isn't enough food in the chests"); return; }
                var load = new Dictionary<string, int> { { g.Catch.Bait, takes } };
                string why = CargoRun.Send(Me, m_banner, with, going, load, "", CargoRun.Fishing, g.At, $"the {g.Name} waters", m_boatDays * TripOrders.DaySeconds, $"{g.Catch.Fish}:{g.Catch.Bait}:{fish}", way, oneWay);
                if (why.Length > 0) { Say(why); return; }
                if (foods > 0) TripSupplies.Pack(home, going.Count, total, out _);
                m_cargoSent = Time.time;
            }, known && stop.Length == 0);
        }

        internal static string Phase(CargoRun.Boat x) => x.Phase == 0 ? "On the way there" : x.Phase == 1 ? x.What == CargoRun.Fishing ? "Fishing" : "Trading" : "Coming home";

        private static void BoatOut(Parts b, CargoRun.Boat boat)
        {
            if (boat == null) return;
            b.Fact(Phase(boat), $"Here in {TripPlanRules.Time(boat.Left)}");
            b.Fact("Aboard", boat.Names);
        }

        // ---------- trade ----------

        private void TradePage(Page page, TraderPosts.Post post, List<Villager> people)
        {
            if (m_saleTo != post.Id) { m_saleTo = post.Id; m_sale.Clear(); }
            page.Find = "Find goods";
            Dictionary<string, int> spare = CargoRun.Spare(Place);
            List<TraderMarket.FarLine> buys = TraderMarket.FarLines(Me, post.Name, spare.Where(kv => kv.Value > 0).Select(kv => kv.Key)).Where(x => x.Room > 0 && spare[x.Prefab] >= x.Lot).ToList();
            Within(m_sale, buys.ToDictionary(x => x.Prefab, x => Mathf.Min(x.Room, spare[x.Prefab])));
            var goods = buys.Select(x => new { Line = x, Name = UiKit.ItemName(x.Prefab), Have = Mathf.Min(x.Room, spare[x.Prefab]) }).OrderByDescending(x => x.Line.One / x.Line.Lot).ThenBy(x => x.Name, StringComparer.CurrentCulture).ToList();
            var shown = goods.Where(x => Finds(x.Name)).ToList();
            if (goods.All(x => x.Line.Prefab != Pick)) Pick = shown.Count > 0 ? shown[0].Line.Prefab : null;
            page.Mid.Text("What they buy from your chests, the dearest first", true);
            foreach (var x in shown)
            {
                string item = x.Line.Prefab;
                m_sale.TryGetValue(item, out int n);
                Cell c = page.Mid.Cell(UiKit.ItemIcon(item), n > 0 ? $"{Few(n)}/{Few(x.Have)}" : Few(x.Have), item == Pick, () => Pick = item);
                c.Star = n > 0;
                c.Hover = x.Name;
            }
            if (shown.Count == 0) page.Mid.Text(Find.Length > 0 ? "No match" : "Nothing in the chests they'd buy now", true);
            TradePane(page.Body, page.Foot, post, people, goods.Where(x => x.Line.Prefab == Pick).Select(x => x.Line).FirstOrDefault(), spare);
        }

        private void TradePane(Parts b, Parts f, TraderPosts.Post post, List<Villager> people, TraderMarket.FarLine line, Dictionary<string, int> spare)
        {
            Vector3 d = post.At - Center;
            b.Head(UiKit.ItemIcon("Coins"), "To " + post.Name, $"{SeaTrip.Far(Geo.FlatDist(post.At, Center))} {CompassWords.Point(d.x, d.z)}");
            b.More("One of your own Traders sails your goods there, sells them, then brings the coins home. Without one, anybody free can go. The coins go into the chests by themselves");
            b.More("The price is agreed as she leaves. It falls when you sell a lot of one thing here, then recovers over the days");
            b.More("Goods you Keep, on the Stock tab, stay home");
            BoatOut(b, BoatTo(CargoRun.Trade, post.Name));
            if (!CanSail(b, "voyages")) return;
            Expedition.Ride with = PickShip(b);
            if (with == null) return;
            Villager who = PickSailor(b, people, Villager.JobType.Trader);
            b.Line();
            int slots = HoldOf(b, f, with, out int full), room = Mathf.Max(0, slots - full), used = CargoRules.Used(m_sale, StackSize);
            if (full > 0) b.More("What's in her hold already goes along, unsold");
            b.Fact("Hold", $"{full + used} of {slots} slots", used > room ? KitLook.Bad : (Color?)null);
            if (line != null)
            {
                string item = line.Prefab;
                m_sale.TryGetValue(item, out int now);
                int most = CargoRules.Most(m_sale, StackSize, item, room, Mathf.Min(line.Room, spare[item])) / line.Lot * line.Lot;
                b.Fact(UiKit.ItemName(item), line.Lot > 1 ? $"{line.One:0.#} coins for {line.Lot}" : $"{line.One:0.#} coins each");
                if (most <= 0) b.Text("The hold is full", true);
                else
                    b.Amount("Sell", Mathf.Min(now, most), 0f, most, v =>
                    {
                        int n = Mathf.RoundToInt(v / line.Lot) * line.Lot;
                        if (n > 0) m_sale[item] = n; else m_sale.Remove(item);
                    }, null, line.Lot);
            }
            List<DealLine> deal = TraderMarket.FarDeal(Me, post.Name, m_sale);
            if (deal.Count > 0)
            {
                b.Cap("She sells");
                foreach (DealLine x in deal.OrderByDescending(x => x.Coins)) b.Fact($"{x.Units} {UiKit.ItemName(x.Item)}", $"{x.Coins:0.#}");
                b.Fact("Coins", Mathf.FloorToInt(deal.Sum(x => x.Coins) + 0.001f).ToString());
            }

            bool known = WayBy(post.Id, post.At, with, FarFromTrader, post.Name, "", out float metres, out byte[] way, out string no);
            float oneWay = 0f, lie = CargoRules.LieSeconds;
            if (known)
            {
                oneWay = TripPlanRules.Travel(metres, true) * (who != null ? LevelPerks.SeaTrip(who) : 1f);
                List<SeaPoint> route = ShipCourse.Unpack(way);
                if (route != null && route.Count > 0) lie = VoyageDealRules.Lie(route[route.Count - 1].To(new SeaPoint(post.At.x, post.At.z)));
                b.Fact("Way", $"{SeaTrip.Far(metres)}, {TripPlanRules.Time(oneWay)}");
                b.Fact("Home in", TripPlanRules.Time(2f * oneWay + lie));
            }
            else if (no.Length == 0) b.Text("Looking for a way there...", true);
            string stop = who == null ? "Nobody here is free to sail" : used > room ? "That's more than she holds" : no;
            if (stop.Length > 0) b.Text(UiKit.Col(KitLook.HexBad, stop));
            else if (deal.Count == 0) b.Text("Pick goods, then slide how many", true);
            f.Big("Send her", () =>
            {
                if (Me == null || !Allowed()) return;
                string why = CargoRun.Send(Me, m_banner, with, new List<Villager> { who }, m_sale, "", CargoRun.Trade, post.At, post.Name, lie, VoyageDealRules.Pack(deal), way, oneWay);
                if (why.Length > 0) { Say(why); return; }
                m_sale.Clear();
                m_cargoSent = Time.time;
            }, known && stop.Length == 0 && deal.Count > 0);
            if (m_sale.Count > 0) f.Small("Clear", () => m_sale.Clear());
        }
    }
}
