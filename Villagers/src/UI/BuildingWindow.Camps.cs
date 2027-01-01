using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A Dock's Camps tab: your work camps, each with who's there, how far it has grown, and the trip you can send there: what
    /// for, how many days, who goes, and with what. Nobody goes to a camp unless they're sent from here. The settlement's
    /// Overview only shows how the trips are doing (SettlementPanel.Trips).
    /// </summary>
    internal partial class BuildingWindow
    {
        internal static readonly string[] s_tripNames = { "Ore", "Wood", "Wild", "Game", "Fish" };
        private static readonly string[] s_tripIcons = { "CopperOre", "Wood", "Raspberry", "RawMeat", "Fish1" };
        internal static readonly Villager.JobType[] s_tripJobs = { Villager.JobType.Miner, Villager.JobType.Woodcutter, Villager.JobType.Gatherer, Villager.JobType.Hunter, Villager.JobType.Fisher };
        private const float FarFromWater = 200f; // a ship may stop this far short of the camp; one further inland takes a cart

        // the trip being put together
        private int m_tripKind = -1, m_tripDays = 1, m_tripWorkers = 99, m_tripGuards = -1;
        private bool m_tripCrypt, m_tripMore;
        private ZDOID m_tripWith = ZDOID.None;

        internal static string CampId(Expedition.Camp c) => $"{c.Pos.x:0}:{c.Pos.z:0}";

        internal static List<Expedition.Camp> MyCamps() => Me == null ? new List<Expedition.Camp>() : Expedition.Camps.Where(c => c.Creator == Me.GetPlayerID()).ToList();

        /// <summary>Those told to go to this camp who haven't left, one entry for each trip.</summary>
        internal static List<List<Villager>> Leaving(Expedition.Camp c) => Villager.Instances
            .Where(v => v && v.IsValid && TripOrders.Of(v) is TripOrder o && (o.Camp - c.Pos).sqrMagnitude < 4f)
            .GroupBy(TripOrders.IdOf).Select(g => g.OrderBy(v => TripOrders.Of(v).Guard).ToList()).ToList();

        internal static List<Expedition.TripThere> Out(Expedition.Camp c) => c.Trips.Where(t => Me != null && t.Player == Me.GetPlayerID()).ToList();

        internal static string Phase(Expedition.TripThere t) => t.Phase == 0 ? "On the way there" : t.Phase == 1 ? "At work" : "On the way home";

        private void CampsTab(Page page, List<Villager> people)
        {
            Hugin.Tip(Hugin.Trips);
            List<Expedition.Camp> all = MyCamps().OrderBy(c => Geo.FlatDist(c.Pos, Center)).ToList();
            List<Expedition.Camp> busy = all.Where(c => Out(c).Count > 0 || Leaving(c).Count > 0).ToList();
            Tag(page, "all", "All", N(all.Count));
            Tag(page, "busy", "Trips\nCamps with a crew there or on the way", N(busy.Count));
            List<Expedition.Camp> shown = Group == "busy" ? busy : all;
            if (all.Count == 0) page.Mid.Text("No work camps yet. Build one far off, by ore, woods, game or water");
            else if (shown.Count == 0) page.Mid.Text("Nobody is out", true);
            string was = Pick;
            Expedition.Camp at = Picked(shown, CampId);
            if (Pick != was) FreshTrip();
            Sprite icon = VillagerIcons.Piece(Expedition.CampPrefab);
            foreach (Expedition.Camp x in shown)
            {
                Expedition.Camp c = x;
                List<Expedition.TripThere> trips = Out(c);
                string sub = !c.Open ? "Closed" : trips.Count > 0 ? $"{Phase(trips[0])}, back in {TripPlanRules.Time(trips[0].Minutes * 60f)}" : Leaving(c).Count > 0 ? "A crew is getting ready" : "Nobody there";
                Row r = page.Mid.Row(icon, $"{CampName(c)}, {CampSources.BiomeName(c.Pos)}", sub, SeaTrip.Far(Geo.FlatDist(c.Pos, Center)), c == at, () => { if (Pick != CampId(c)) FreshTrip(); Pick = CampId(c); });
                r.Grey = !c.Open;
            }
            if (at != null) CampPane(page.Body, page.Foot, at, people, icon);
        }

        /// <summary>One for each crew that's out, with who is in it.</summary>
        private static void CallHome(Parts f, string names, long trip, string what)
        {
            string[] n = names.Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries);
            string who = n.Length == 0 ? "them" : n.Length < 3 ? string.Join(", ", n) : n[0] + "'s crew";
            f.Small($"Call {who} home\n{what}", () => Expedition.Recall(Me, trip), true, $"Call {(n.Length == 0 ? "them" : names)} home early?");
        }

        internal static string CampName(Expedition.Camp c) => VillagerConfig.CampGrowth.Value ? c.Growth.Name : "Work camp";

        private void FreshTrip() { m_tripKind = -1; m_tripDays = 1; m_tripWorkers = 99; m_tripGuards = -1; m_tripCrypt = m_tripMore = false; m_tripWith = ZDOID.None; }

        private void CampPane(Parts b, Parts f, Expedition.Camp c, List<Villager> people, Sprite icon)
        {
            Vector3 d = c.Pos - Center;
            b.Head(icon, CampName(c), $"{CampSources.BiomeName(c.Pos)}, {SeaTrip.Far(Geo.FlatDist(c.Pos, Center))} {CompassWords.Point(d.x, d.z)}");
            if (VillagerConfig.CampGrowth.Value) GrowthLines(b, c.Growth);
            if (!Expedition.On) { b.Text(UiKit.Col(KitLook.HexBad, "Trips are off on this server")); return; }
            List<Expedition.TripThere> trips = Out(c);
            foreach (Expedition.TripThere t in trips)
            {
                b.Line();
                b.Fact(Phase(t), People(t.Workers, t.Guards));
                b.Fact("Crew", t.Names);
                b.Fact("Home in", TripPlanRules.Time(t.Minutes * 60f));
                Expedition.TripThere trip = t;
                if (t.Phase != 2) CallHome(f, trip.Names, trip.Id, t.Phase == 0 ? "They turn round now, with nothing to bring" : "They stop work now and bring what they have");
            }
            List<List<Villager>> leaving = Leaving(c);
            foreach (List<Villager> party in leaving)
            {
                b.Line();
                long id = TripOrders.IdOf(party[0]);
                TripOrder o = TripOrders.Of(party[0]);
                b.Fact("Getting ready", TripPlanRules.DaysText(o.Days));
                foreach (Villager v in party) b.Fact(v.VName, v.Status.Length > 0 ? StatusWords.Short(v.Status) : TripOrders.Of(v).Guard ? "Guard" : "At work");
                string waits = party.Select(Expedition.WaitsFor).FirstOrDefault(w => w.Length > 0) ?? "";
                if (waits.Length > 0) b.Text(UiKit.Col(KitLook.HexNeeds, VillagerPanel.Sure(waits) + "."));
                f.Small("Call off", () => { TripOrders.Cancel(id); Say("The trip is off"); });
            }
            if (!c.Open) { b.Text(UiKit.Col(KitLook.HexBad, "Closed. Open it at the camp itself")); return; }
            if (trips.Count + leaving.Count > 0 && !m_tripMore) { f.Small("Send more", () => m_tripMore = true); return; }
            b.Line();
            TripForm(b, f, c, people);
        }

        internal static void GrowthLines(Parts b, CampGrowth g)
        {
            float next = g.ToNext;
            if (next > 0f) b.Meter("Next: " + CampGrowth.StageAt(g.Stage + 1).ToLowerInvariant(), $"{next:0.#} days of work", g.Total / (g.Total + next), UiKit.Orange);
            else b.Fact("Days worked", $"{g.Total:0}");
            string gives = "";
            if (g.Stage > 0) gives = $"+{g.Stage * 10} % load, {(1f - g.Calm) * 100f:0} % less trouble";
            if (g.Known >= 0) gives += (gives.Length > 0 ? ", " : "") + $"+{CampGrowth.KnownFor * 100f:0} % {s_tripNames[g.Known].ToLowerInvariant()}";
            if (gives.Length > 0) b.Fact("Grown", gives);
            b.More($"A camp grows with every day a worker spends there: a {CampGrowth.StageAt(1).ToLowerInvariant()} at {CampGrowth.CampAt:0} days, a {CampGrowth.StageAt(2).ToLowerInvariant()} at {CampGrowth.LodgeAt:0}. Do {CampGrowth.KnownAt:0} days of one kind of work and it gets better at that");
        }

        /// <summary>What the camp's shaft gives.</summary>
        internal static void ShaftLine(Parts b, Expedition.Camp c)
        {
            b.Fact("Shaft", $"{c.Shaft:0.#} a day");
            b.More($"Miners go on digging here once the rocks run out, for good. The shaft gives the same however many dig, more as the camp grows. Without {SeamRules.PropsADay} wood a day for props it gives half");
        }

        /// <summary>The iron left in the crypt by the camp.</summary>
        internal static void CryptLine(Parts b, Expedition.Camp c)
        {
            b.Fact("Crypt iron left", c.CryptIron < 1 ? "None" : $"{c.CryptIron}, {SeamRules.Lasts(c.CryptIron, Expedition.CryptADay(c.Growth)).ToLowerInvariant()}");
            b.More(VillagerConfig.CampShaft.Value > 0 ? "Once the crypt is empty, miners dig a shaft here. That gives a little iron every day, for good" : "Once the crypt is empty, that's all of it");
        }

        internal static string People(int workers, int guards) =>
            (workers == 1 ? "1 worker" : $"{workers} workers") + (guards == 0 ? "" : guards == 1 ? ", 1 guard" : $", {guards} guards");

        // ---------- sending a trip ----------

        /// <summary>Those living here who do this and could leave now, the best first.</summary>
        internal static List<Villager> Ready(List<Villager> people, Villager.JobType job) => people
            .Where(v => v.IsMine(Me) && v.CurrentMode == Villager.Mode.Work && v.MainJob == job && Expedition.State(v) == Expedition.Home && !v.IsDown && !TripOrders.Resting(v) && !TripOrders.Has(v))
            .OrderByDescending(v => Leveling.Level(v)).ToList();

        private void TripForm(Parts b, Parts f, Expedition.Camp c, List<Villager> people)
        {
            if (!Tiers.Opens(m_banner, TreeRules.Camps, Tiers.Homestead)) { b.Text(UiKit.Col(KitLook.HexNeeds, Tree.On ? Tree.Says(TreeRules.Camps) : "Trips open at " + Tiers.Name(Tiers.Homestead))); return; }

            // what for
            bool wilds = Tree.Has(m_banner, "wilds"), shafts = Tree.Has(m_banner, "shafts");
            bool There(int k) => Expedition.KindOn(k) && c.Allows(k) && c.Amount(k, 7) > 0;
            bool Has(int k) => There(k) && Tree.Lets(m_banner, k) && (!Tree.On || (wilds ? c.Amount(k, 7) : c.Free(k, 7)) - (k == Expedition.KindOre && !shafts ? c.Shaft : 0f) >= 1f);
            bool crypt = c.Crypt && Expedition.KindOn(Expedition.KindOre) && c.Allows(Expedition.KindOre) && wilds && Tree.Lets(m_banner, Expedition.KindOre);
            if (Tree.On)
            {
                // what this camp has for a settlement that unlocked more
                var closed = new List<string>();
                if (!Tree.Lets(m_banner, Expedition.KindOre) && (There(Expedition.KindOre) || c.Crypt)) closed.Add("mines");
                if (!Tree.Lets(m_banner, Expedition.KindFish) && There(Expedition.KindFish)) closed.Add("boats");
                if (!wilds && (c.Crypt || Enumerable.Range(0, Expedition.KindCount).Any(k => There(k) && c.Free(k, 7) < c.Amount(k, 7)))) closed.Add("wilds");
                if (!shafts && c.Shaft > 0f) closed.Add("shafts");
                if (closed.Count > 0) b.Text("More on the Tree: " + string.Join(", ", closed.Select(x => TreeRules.Find(x).Name)), true);
            }
            if (m_tripKind < 0)
            {
                m_tripKind = Enumerable.Range(0, Expedition.KindCount).Where(Has).OrderByDescending(k => Ready(people, s_tripJobs[k]).Count > 0).ThenBy(k => k).DefaultIfEmpty(-1).First();
                if (m_tripKind < 0 && crypt) { m_tripKind = Expedition.KindOre; m_tripCrypt = true; }
            }
            if (m_tripKind < 0) { b.Text("Nothing here to fetch just now"); return; }
            if (m_tripCrypt && !crypt) m_tripCrypt = false;
            b.Cap("Fetch");
            for (int i = 0; i < Expedition.KindCount; i++)
            {
                int k = i;
                if (!Has(k)) continue;
                b.Choice(s_tripNames[k], 3, m_tripKind == k && !m_tripCrypt, () => { m_tripKind = k; m_tripCrypt = false; m_tripWorkers = 99; m_tripGuards = -1; });
            }
            if (crypt) b.Choice("Crypt iron", 3, m_tripCrypt, () => { m_tripKind = Expedition.KindOre; m_tripCrypt = true; m_tripGuards = -1; });

            // by what
            List<Expedition.Ride> rides = Expedition.RidesHere(Center, Radius);
            bool inland = !NearWater(c.Pos);
            if (inland) rides.RemoveAll(r => r.Sea);
            Expedition.Ride with = rides.Find(r => r.Vehicle.GetZDO().m_uid == m_tripWith) ?? rides.FirstOrDefault();
            b.Cap("Travel by");
            foreach (Expedition.Ride x in rides.Take(6))
            {
                ZDOID id = x.Vehicle.GetZDO().m_uid;
                b.Choice(VillagerPanel.Sure(x.Name), 3, x == with, () => { m_tripWith = id; m_tripWorkers = 99; });
            }
            if (inland) b.Text("Too far from the sea for a ship", true);
            if (with == null)
            {
                b.Text(UiKit.Col(KitLook.HexNeeds, inland ? "No free cart" : "No free ship at a Dock, no free cart"));
                b.More(inland ? "Leave a cart in the settlement" : "Leave a cart in the settlement, or moor a ship at a Dock");
                return;
            }

            // who, and for how long
            List<Villager> able = Ready(people, s_tripJobs[m_tripKind]), guardsHere = Ready(people, Villager.JobType.Guard);
            int most = Mathf.Min(able.Count, m_tripCrypt || !with.Sea ? 1 : Expedition.Seats(with.Vehicle));
            int needs = m_tripCrypt ? 2 : !wilds ? 0 : Enumerable.Range(1, 7).Reverse().FirstOrDefault(x => c.Held(m_tripKind, x, 7) > 0);
            bool must = m_tripCrypt || (needs > 0 && c.Free(m_tripKind, 7) <= 0);
            if (needs > 0) guardsHere = guardsHere.OrderByDescending(g => Expedition.InArmor(g, CampRules.Of(needs).ArmorTier)).ToList();
            if (m_tripGuards < 0) m_tripGuards = needs > 0 ? Expedition.GuardsNeeded : 0;
            int workers = Mathf.Clamp(m_tripWorkers, 1, Mathf.Max(1, most)), guards = Mathf.Clamp(m_tripGuards, 0, guardsHere.Count);
            b.Amount("Days of work", m_tripDays, 1f, TripPlanRules.MostDays, v => m_tripDays = Mathf.RoundToInt(v));
            string crew = Expedition.KindWorkers[m_tripKind];
            if (most > 1) b.Amount(crew, workers, 1f, most, v => m_tripWorkers = Mathf.RoundToInt(v));
            else b.Fact(crew, most == 0 ? "Nobody free" : "1", most == 0 ? KitLook.Bad : (Color?)null);
            if (guardsHere.Count > 0) b.Amount("Guards", guards, 0f, guardsHere.Count, v => m_tripGuards = Mathf.RoundToInt(v));
            else b.Fact("Guards", "None free", must && Expedition.GuardsNeeded > 0 ? KitLook.Bad : (Color?)null);
            List<Villager> going = able.Take(workers).ToList(), along = guardsHere.Take(guards).ToList();

            float load = going.Sum(v => Expedition.Load(c, v, with.Sea, m_tripKind));
            int props = 0;
            if (m_tripCrypt) CryptLine(b, c);
            else props = LeftHere(b, c, m_tripKind, load, going.Count);

            // what it comes to
            string stop = most == 0 ? $"None of your {crew.ToLowerInvariant()} here can go" : !Expedition.KeepsWatch(Center, along) ? "A guard on duty has to stay on patrol" : "";
            bool known = WayTo(c, with, out float metres, out byte[] way, out string no);
            if (no.Length > 0 && stop.Length == 0) stop = no;
            if (needs > 0)
            {
                CampNeed n = CampRules.Of(needs);
                string takes = CampRules.Takes(n, Expedition.GuardsNeeded, m_tripKind == Expedition.KindOre);
                bool set = along.Count(g => Expedition.InArmor(g, n.ArmorTier)) >= Expedition.GuardsNeeded && (!n.Drakkar || with.Drakkar);
                if (takes.Length > 0) b.Text(UiKit.Col(set ? KitLook.HexSoft : KitLook.HexNeeds, VillagerPanel.Sure(takes) + "."));
                if (must && !set && stop.Length == 0) stop = "The guards for it aren't ready";
            }
            if (known)
            {
                float day = TripOrders.DaySeconds, oneWay = TripPlanRules.Travel(metres, with.Sea) * (with.Sea && going.Count > 0 ? LevelPerks.SeaTrip(going[0]) : 1f), total = TripPlanRules.Total(m_tripDays, oneWay, day);
                int people2 = going.Count + along.Count;
                b.Fact("Way", $"{SeaTrip.Far(with.Sea ? metres : metres * TripPlanRules.CartDetour)}, {TripPlanRules.Time(oneWay)}");
                b.Fact("Home in", TripPlanRules.Time(total * day));
                if (VillagerConfig.CampSupplies.Value)
                {
                    Settlement home = Place;
                    int food = TripPlanRules.Foods(people2, total), has = TripSupplies.Foods(home), mead = TripPlanRules.Meads(people2, total), meads = TripSupplies.Meads(home);
                    b.Fact("Food", $"{food} of {has}", has < food ? KitLook.Bad : (Color?)null);
                    b.Fact("Mead", $"{mead} of {meads}", meads < mead ? KitLook.Needs : (Color?)null);
                    b.More("They take 3 foods a day each from the chests, travel included. Mead is optional: 1 a day each, or they bring 10 % less");
                    if (has < food && stop.Length == 0) stop = "There isn't enough food in the chests";
                    if (props > 0)
                    {
                        int wood = TripSupplies.Woods(home);
                        b.Fact("Wood", $"{props} of {wood}", wood < props ? KitLook.Needs : (Color?)null);
                        b.More("Props for the shaft. It gives half without them");
                    }
                }
                if (going.Count > 0) b.Fact("Hold full", FullAfter(c, with, going, m_tripCrypt));
                if (VillagerConfig.CampTrouble.Value)
                {
                    bool harsh = CampSources.BiomeTier(c.Pos) >= 2 || needs >= 2;
                    b.Fact("Trouble", $"{TripPlanRules.Chance(total, harsh, along.Count, VillagerConfig.CampGrowth.Value ? c.Growth.Calm : 1f) * 100f:0} %");
                    b.More("Trouble is half a day lost, a quarter of the load gone, or someone hurt. Each guard makes it a third less likely");
                }
            }
            else if (no.Length == 0) b.Text("Looking for a way there...", true);
            if (stop.Length > 0) b.Text(UiKit.Col(KitLook.HexBad, stop));
            f.Big("Send them", () => Send(c, with, going, along, metres, way), known && stop.Length == 0);
        }

        /// <summary>How long this crew has work there. Gives the wood the trip takes for the shaft.</summary>
        private int LeftHere(Parts b, Expedition.Camp c, int kind, float aDay, int going)
        {
            int all = c.Amount(kind, 7);
            bool shafts = Tree.Has(m_banner, "shafts");
            if (kind != Expedition.KindOre && kind != Expedition.KindWood)
            {
                b.Fact("Ready now", all.ToString());
                b.More("More grows back while they're there");
                return 0;
            }
            float open = kind == Expedition.KindOre ? Mathf.Max(0f, all - c.Shaft) : all;
            b.Fact(kind == Expedition.KindOre ? "Ore left" : "Wood left", going == 0 || open < 1f ? $"{open:0}" : $"{open:0}, {SeamRules.Lasts(open, aDay).ToLowerInvariant()}");
            if (kind == Expedition.KindWood)
            {
                if (VillagerConfig.CampReplant.Value) b.More("They plant a sapling where they fell a tree. It takes a few days to grow");
                return 0;
            }
            if (c.CryptDone) b.Fact("Crypt", "Empty");
            if (c.Shaft <= 0f || !shafts) return 0;
            ShaftLine(b, c);
            if (open < 1f && going > 1 && aDay / going >= c.Shaft) b.Text("Only the shaft is left. One miner is enough", true);
            return SeamRules.Props(open, aDay, m_tripDays, true);
        }

        private static string FullAfter(Expedition.Camp c, Expedition.Ride with, List<Villager> going, bool crypt)
        {
            Container hold = with.Vehicle.GetComponentInChildren<Container>(true);
            int slots = TripPlanRules.Share(hold != null ? hold.m_width * hold.m_height : 4, going.Count);
            int kind = Expedition.KindOfJob(going[0].MainJob);
            string item = crypt ? "IronScrap" : c.Gives[kind] != null && c.Gives[kind].Count > 0 ? c.Gives[kind][0] : s_tripIcons[kind];
            float aDay = crypt ? Expedition.CryptADay(c.Growth) : Expedition.Load(c, going[0], with.Sea, kind);
            float days = slots * Mathf.Max(1, UiKit.ItemData(item)?.m_shared.m_maxStackSize ?? 1) / Mathf.Max(1f, aDay);
            return days <= 1f ? "In a day" : days >= TripPlanRules.MostDays ? "Not in 5 days" : $"In {Mathf.CeilToInt(days)} days";
        }

        private void Send(Expedition.Camp c, Expedition.Ride with, List<Villager> workers, List<Villager> guards, float metres, byte[] way)
        {
            if (Me == null || workers.Count == 0) return;
            var o = new TripOrder
            {
                Id = DateTime.UtcNow.Ticks, Until = Orders.Now + TripOrders.Ticks(TripOrders.DaySeconds), Camp = c.Pos, Kind = m_tripKind, Days = m_tripDays, Workers = workers.Count, Guards = guards.Count,
                Sea = with.Sea, Crypt = m_tripCrypt, Metres = metres, Way = way, Player = Me.GetPlayerID(), With = with.Sea ? with.Vehicle.GetZDO().m_uid : ZDOID.None
            };
            TripOrders.Give(o, workers, guards);
            Say($"{People(workers.Count, guards.Count)} will go for {TripPlanRules.DaysText(o.Days)}");
            m_tripMore = false;
        }

        // ---------- the way there ----------

        private class WayThere { public float At; public bool Done; public SeaPlan Plan; }
        private static readonly Dictionary<string, WayThere> s_ways = new Dictionary<string, WayThere>();
        private static string s_wayAsked;

        internal static void ForgetWays() { s_ways.Clear(); s_nearWater.Clear(); s_wayAsked = null; s_lastCargo.Clear(); }

        private static readonly Dictionary<string, bool> s_nearWater = new Dictionary<string, bool>();

        /// <summary>
        /// Water a ship could lie in within FarFromWater of the camp, by the world's own heights, so it's known for a camp nobody
        /// is at. Whether she can get there from the Dock is for WayBy: this may be a lake.
        /// </summary>
        private static bool NearWater(Vector3 camp)
        {
            string id = $"{camp.x:0}:{camp.z:0}";
            if (s_nearWater.TryGetValue(id, out bool near)) return near;
            if (WorldGenerator.instance == null || ZoneSystem.instance == null) return true;
            float deep = ZoneSystem.instance.m_waterLevel - 1.5f;
            for (float r = 10f; r <= FarFromWater && !near; r += 10f)
            {
                int n = Mathf.CeilToInt(r * Mathf.PI * 2f / 15f);
                for (int i = 0; i < n && !near; i++)
                {
                    float a = i * Mathf.PI * 2f / n;
                    near = WorldGenerator.instance.GetHeight(camp.x + Mathf.Cos(a) * r, camp.z + Mathf.Sin(a) * r) < deep;
                }
            }
            return s_nearWater[id] = near;
        }

        /// <summary>How they'd get there. False: not known yet, or (with a reason) there's no way.</summary>
        private static bool WayTo(Expedition.Camp c, Expedition.Ride with, out float metres, out byte[] way, out string no)
        {
            way = new byte[0];
            no = "";
            metres = Geo.FlatDist(with.Vehicle.transform.position, c.Pos);
            if (!with.Sea) return !CartRoad.On || RoadTo(c, with, ref metres, out way);
            if (!ShipVoyage.On) { metres *= 1.3f; return true; }
            return WayBy(CampId(c), c.Pos, with, FarFromWater, "the camp", "end a cart", out metres, out way, out no);
        }

        /// <summary>The cart's way over land. Without one the cart still gets there, unseen. False: not known yet.</summary>
        private static bool RoadTo(Expedition.Camp c, Expedition.Ride with, ref float metres, out byte[] way)
        {
            way = new byte[0];
            if (!Asked($"{CampId(c)}|cart", c.Pos, with, true, out WayThere w, out bool none)) return none;
            way = CartRoad.Way(w.Plan, c.Pos, out float length);
            if (way.Length > 0) metres = length / TripPlanRules.CartDetour; // a cart's time counts a detour on top (TripPlanRules.Travel)
            return true;
        }

        /// <summary>The planner's answer for a way, asked for when there's none yet. False: not there yet, or (none) there's no map to read.</summary>
        private static bool Asked(string id, Vector3 to, Expedition.Ride with, bool land, out WayThere w, out bool none)
        {
            none = false;
            Vector3 from = with.Vehicle.transform.position;
            string key = $"{id}|{from.x / 15f:0}|{from.z / 15f:0}|{with.Drakkar}";
            if (!s_ways.TryGetValue(key, out w) || (w.Done && Time.time - w.At > 120f) || (!w.Done && s_wayAsked == key && !SeaChart.Busy))
            {
                if (SeaChart.Busy) return false; // one at a time; a companion at the helm may be asking
                s_ways[key] = w = new WayThere { At = Time.time };
                s_wayAsked = key;
                WayThere mine = w;
                if (!SeaChart.Plan(from, to, null, with.Drakkar, plan => { mine.Plan = plan; mine.Done = true; mine.At = Time.time; KitWindows.Changed(); }, land))
                {
                    s_ways.Remove(key);
                    none = true;
                }
                return false;
            }
            return w.Done;
        }

        /// <summary>The way by water to a place. near: she may stop this far short of it. or: what else would do ("" for nothing).</summary>
        private static bool WayBy(string id, Vector3 to, Expedition.Ride with, float near, string there, string or, out float metres, out byte[] way, out string no)
        {
            way = new byte[0];
            no = "";
            metres = Geo.FlatDist(with.Vehicle.transform.position, to);
            if (!Asked(id, to, with, false, out WayThere w, out bool none)) { if (none) no = "The map can't be read yet"; return false; }
            if (w.Plan == null || w.Plan.Answer != SeaAnswer.Route || w.Plan.Route == null || w.Plan.Route.Count < 2)
            {
                no = w.Plan == null ? "No way could be worked out" : w.Plan.Answer == SeaAnswer.Fog || w.Plan.Answer == SeaAnswer.Unexplored ? "Unexplored water is in the way. Sail there once yourself" + (or.Length > 0 ? ", or s" + or : "")
                    : w.Plan.Answer == SeaAnswer.Hot ? "This ship would burn on the way. Take a drakkar" : w.Plan.Answer == SeaAnswer.NoSea ? "There's no deep water by the ship" : "There's no way there by water" + (or.Length > 0 ? ". S" + or : "");
                return false;
            }
            if (w.Plan.Short > near) { no = $"The water ends {SeaTrip.Far(w.Plan.Short)} from {there}" + (or.Length > 0 ? ". S" + or : ""); return false; }
            metres = new SeaLine(w.Plan.Route).Length;
            way = ShipCourse.Pack(w.Plan.Route);
            return true;
        }
    }
}
