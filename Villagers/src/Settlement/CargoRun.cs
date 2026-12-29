using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Goods by ship from one of your settlements to another. They lie in the ship's own hold, so nothing is lost when she sinks
    /// or a player boards her. She sails as a camp's crew does (ShipVoyage). At the other dock the load is written on that
    /// settlement's stone, whether or not anyone is near, and the game that runs the stone stores it in the chests; what finds no
    /// room waits there. Then she takes on what she was to bring back: from the chests by the game that runs the settlement, or by
    /// the server from the saved chests when nobody does. At home her load goes the same way as over there.
    /// Every handover waits for the other side's word (Land, Took; Fetch, Give, Got, Cleared) and is asked for again until it
    /// comes; the stone remembers each trip, so a load told of twice counts once.
    /// Fishing boats and trade ships go the same way, to open water or a trader's shore: nobody has to answer there, so when their
    /// time is up the catch or the coins are simply in the hold.
    /// </summary>
    internal static class CargoRun
    {
        public static bool On => VillagerConfig.CargoShips.Value;
        /// <summary>Any kind of voyage from the Ships tab.</summary>
        internal static bool Any => On || VillagerConfig.FishingBoats.Value || VillagerConfig.TradeVoyages.Value;

        // on the ship
        private static readonly int K_On = "vlg_cargo".GetStableHashCode();
        private static readonly int K_To = "vlg_cargo_to".GetStableHashCode();         // the other stone's place
        private static readonly int K_Home = "vlg_cargo_home".GetStableHashCode();     // her own stone's place
        private static readonly int K_From = "vlg_cargo_from".GetStableHashCode();     // her own settlement's name
        private static readonly int K_ToName = "vlg_cargo_toname".GetStableHashCode(); // the other one's
        private static readonly int K_Back = "vlg_cargo_back".GetStableHashCode();     // what to bring back
        private static readonly int K_Shut = "vlg_cargo_shut".GetStableHashCode();     // being unloaded or loaded: the hold stays shut
        private static readonly int K_Stage = "vlg_cargo_stage".GetStableHashCode();   // how far they are with that
        private static readonly int K_AtHome = "vlg_cargo_athome".GetStableHashCode();
        private static readonly int K_What = "vlg_cargo_what".GetStableHashCode();     // goods, fishing or trade
        private static readonly int K_Lie = "vlg_cargo_lie".GetStableHashCode();       // seconds she stays there
        private static readonly int K_Deal = "vlg_cargo_deal".GetStableHashCode();     // the fish and how many, or what the trader buys
        public const int Goods = 0, Fishing = 1, Trade = 2;
        private const int Landing = 0, Fetching = 1, Thanking = 2, Ready = 3;
        // on the stone
        private static readonly int K_Parcel = "vlg_cargo_in".GetStableHashCode();     // what's still to be stored
        private static readonly int K_ParcelAt = "vlg_cargo_in_at".GetStableHashCode();
        private static readonly int K_ParcelFrom = "vlg_cargo_in_from".GetStableHashCode();
        private static readonly int K_Ids = "vlg_cargo_ids".GetStableHashCode();
        private static readonly int K_Outs = "vlg_cargo_outs".GetStableHashCode();     // taken from the chests, till the ship says she has it
        private static readonly int K_OutIds = "vlg_cargo_outids".GetStableHashCode();
        private static readonly int K_Stock = "vlg_cargo_stock".GetStableHashCode();   // what it can spare, and where its chests stand

        private const string ListRpc = "VLG_Harbours", TheseRpc = "VLG_HarboursThese", SendRpc = "VLG_CargoSend", LandRpc = "VLG_CargoLand", TookRpc = "VLG_CargoTook",
            FetchRpc = "VLG_CargoFetch", GiveRpc = "VLG_CargoGive", GotRpc = "VLG_CargoGot", ClearedRpc = "VLG_CargoCleared", DealtRpc = "VLG_CargoDealt";

        internal static void Register()
        {
            ZRoutedRpc.instance.Register<long>(ListRpc, RPC_List);
            ZRoutedRpc.instance.Register<ZPackage>(TheseRpc, (s, pkg) => { if (ShipVoyage.FromServer(s)) RPC_These(pkg); });
            ZRoutedRpc.instance.Register<ZPackage>(SendRpc, RPC_Send);
            ZRoutedRpc.instance.Register<ZPackage>(LandRpc, (s, pkg) => RPC_Land(pkg));
            ZRoutedRpc.instance.Register<ZDOID, long, bool>(TookRpc, RPC_Took);
            ZRoutedRpc.instance.Register<ZPackage>(FetchRpc, (s, pkg) => RPC_Fetch(pkg));
            ZRoutedRpc.instance.Register<ZPackage>(GiveRpc, (s, pkg) => RPC_Give(pkg));
            ZRoutedRpc.instance.Register<ZDOID, long, Vector3>(GotRpc, RPC_Got);
            ZRoutedRpc.instance.Register<ZDOID, long>(ClearedRpc, RPC_Cleared);
            ZRoutedRpc.instance.Register<string, string>(DealtRpc, (s, trader, deal) => { if (ShipVoyage.FromServer(s)) TraderMarket.SoldFar(Player.m_localPlayer, trader, VoyageDealRules.Parse(deal)); });
        }

        internal static void ResetWorld()
        {
            s_stones.Reset();
            s_told.Clear();
            Harbours = new List<Harbour>();
            Boats = new List<Boat>();
            Asked = false;
            s_askAt = 0f;
        }

        // ---------- the hold ----------

        public static Container Hold(Component ship) => ship != null ? ship.GetComponentInChildren<Container>(true) : null;

        private const int Widest = 64;

        /// <summary>A saved inventory, whatever its size.</summary>
        private static Inventory Read(byte[] raw)
        {
            var inv = new Inventory("Cargo", null, Widest, 64);
            if (raw != null && raw.Length > 0) inv.Load(new ZPackage(raw));
            return inv;
        }

        private static byte[] Write(Inventory inv)
        {
            var p = new ZPackage();
            inv.Save(p);
            return p.GetArray();
        }

        /// <summary>By prefab name, how many.</summary>
        public static Dictionary<string, int> Count(Inventory inv)
        {
            var d = new Dictionary<string, int>();
            if (inv == null) return d;
            foreach (ItemDrop.ItemData it in inv.GetAllItems())
            {
                string k = ItemUtil.PrefabName(it);
                if (string.IsNullOrEmpty(k)) continue;
                d.TryGetValue(k, out int n);
                d[k] = n + it.m_stack;
            }
            return d;
        }

        public static string Words(Dictionary<string, int> load, int most = 4)
        {
            List<KeyValuePair<string, int>> l = load.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).ToList();
            string s = string.Join(", ", l.Take(most).Select(kv => $"{kv.Value} {UiKit.ItemName(kv.Key)}"));
            return l.Count > most ? $"{s}, {l.Count - most} more" : s;
        }

        /// <summary>What may leave a settlement's chests: nothing set aside, and never what's kept (the Stock tab).</summary>
        public static Dictionary<string, int> Spare(Settlement s) => Spare(s, s.Chests());

        private static Dictionary<string, int> Spare(Settlement s, IEnumerable<Container> chests)
        {
            var d = new Dictionary<string, int>();
            foreach (Container c in chests)
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                {
                    if (Pickup.Reserved(it)) continue;
                    string k = ItemUtil.PrefabName(it);
                    if (string.IsNullOrEmpty(k)) continue;
                    d.TryGetValue(k, out int n);
                    d[k] = n + it.m_stack;
                }
            foreach (string k in d.Keys.ToList()) d[k] = Mathf.Min(d[k], StockControl.SpareOf(s, k));
            return d;
        }

        /// <summary>Takes the hold over for a change, on the game that has her at the dock.</summary>
        private static bool Claim(Container hold)
        {
            if (hold == null || hold.m_nview == null || !hold.m_nview.IsValid() || hold.GetInventory() == null || ChestUtil.IsOpen(hold)) return false;
            if (!hold.m_nview.IsOwner()) hold.m_nview.ClaimOwnership();
            if (!hold.m_nview.IsOwner()) return false;
            hold.Load();
            return true;
        }

        /// <summary>From the chests into a hold; says what went in.</summary>
        private static Dictionary<string, int> Load(Settlement s, Inventory hold, Dictionary<string, int> want)
        {
            var got = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> kv in want)
            {
                int left = kv.Value;
                foreach (Container c in s.Chests().ToList())
                {
                    if (left <= 0) break;
                    left -= ChestUtil.Take(c, hold, it => ItemUtil.PrefabName(it) == kv.Key, left, false);
                }
                if (left < kv.Value) got[kv.Key] = kv.Value - left;
            }
            return got;
        }

        private static readonly RoleSign.Role[] s_anywhere = new RoleSign.Role[0]; // the Storehouse first

        /// <summary>Into the settlement's chests, by their labels. Says how many went in.</summary>
        private static int Store(Vector3 center, float radius, Inventory inv, bool wait)
        {
            int all = 0;
            foreach (string name in inv.GetAllItems().Select(i => i.m_shared.m_name).Distinct().ToList())
                for (int guard = 0; guard < 50; guard++)
                {
                    bool This(ItemDrop.ItemData i) => i.m_shared.m_name == name;
                    Container c = ChestUtil.FindChestWithRoom(center, radius, inv, This, center, s_anywhere);
                    int n = c != null ? ChestUtil.Deposit(c, inv, This, null, wait) : 0;
                    if (n == 0) break;
                    all += n;
                }
            return all;
        }

        /// <summary>Everything in a ship's hold at your dock goes into the chests.</summary>
        public static string EmptyHold(SettlementBanner b, Component ship)
        {
            Container hold = Hold(ship);
            if (!Claim(hold)) return "Somebody has her hold open";
            int n = Store(b.transform.position, b.Range, hold.GetInventory(), false), left = hold.GetInventory().GetAllItems().Sum(i => i.m_stack);
            return n == 0 ? "There's no room in the chests" : left > 0 ? $"{n} stored, no room for {left} more" : $"{n} stored";
        }

        // ---------- where to ----------

        /// <summary>One of your settlements, as the server told it.</summary>
        internal class Harbour
        {
            public Vector3 At, Dock;
            public string Name = "";
            public bool HasDock;
            public long Due = -1;      // seconds till your next ship is there; 0: she's there now; -1: none
            public long Home = -1;     // seconds till your next ship from there is home; -1: none
            public int Waiting;        // goods there that find no room
            public Dictionary<string, int> Stock; // what it can spare; null: not known yet
        }

        public static List<Harbour> Harbours = new List<Harbour>();

        /// <summary>One of your fishing boats or trade ships that's out. Phase: 0 on the way, 1 there, 2 coming home.</summary>
        internal class Boat { public long Id; public string Names = ""; public int What, Phase, Crew; public Vector3 Home; public string To = ""; public long Left; }
        public static List<Boat> Boats = new List<Boat>();
        public static bool Asked;
        private static float s_askAt;
        private static readonly ZdoScan s_stones = new ZdoScan(SettlementBanner.PrefabName, 30f);
        private static readonly int K_Role = "vlg_role".GetStableHashCode();

        /// <summary>On the server, every frame.</summary>
        internal static void ScanStones() { if (Any || !s_stones.Ready) s_stones.Step(); }

        public static void AskList(Player p)
        {
            if (!Any || p == null || ZRoutedRpc.instance == null || Time.time < s_askAt) return;
            s_askAt = Time.time + 5f;
            Asked = Harbours.Count == 0;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.instance.GetServerPeerID(), ListRpc, p.GetPlayerID());
        }

        private static float RangeOf(ZDO stone) { float r = stone.GetFloat(SettlementBanner.K_Range, 0f); return r > 0f ? r : SettlementBanner.DefaultRange; }

        /// <summary>The Dock of the settlement at this stone.</summary>
        private static bool DockOf(ZDO stone, out Vector3 dock)
        {
            dock = Vector3.zero;
            float best = RangeOf(stone) + 10f;
            bool found = false;
            foreach (ZDO s in ShipVoyage.Signs)
            {
                if (s == null || !s.IsValid() || s.GetInt(K_Role, 0) != (int)RoleSign.Role.Dock) continue;
                float d = Geo.FlatDist(s.GetPosition(), stone.GetPosition());
                if (d >= best) continue;
                best = d;
                dock = s.GetPosition();
                found = true;
            }
            return found;
        }

        private static void RPC_List(long sender, long player)
        {
            if (!Net.IsServer || !Any || !s_stones.Ready || !Net.SentBy(sender, player)) return;
            List<ZDO> mine = s_stones.Last.Where(s => IsStone(s) && SendHome.IsYours(s, player)).ToList();
            var pkg = new ZPackage();
            pkg.Write(mine.Count);
            foreach (ZDO s in mine)
            {
                bool has = DockOf(s, out Vector3 dock);
                long due = -1, home = -1;
                foreach (ZDO ship in ShipVoyage.AtSea)
                {
                    if (!ship.IsValid() || !Carries(ship) || What(ship) != Goods || ShipVoyage.For(ship) != player || !Same(ship.GetVec3(K_To, Vector3.zero), s.GetPosition()) || ship.GetBool(K_AtHome, false)) continue;
                    long left = ShipVoyage.Under(ship) ? Math.Max(1L, ShipVoyage.Left(ship)) : 0L;
                    if (ShipVoyage.Purpose(ship) == ShipVoyage.Home) { home = home < 0 ? left : Math.Min(home, left); continue; }
                    due = due < 0 ? left : Math.Min(due, left);
                }
                pkg.Write(s.GetPosition());
                pkg.Write(s.GetString(SettlementBanner.K_Name, ""));
                pkg.Write(has);
                pkg.Write(dock);
                pkg.Write(due);
                pkg.Write(home);
                pkg.Write(Waiting(s).Values.Sum());
                Stores there = StoresOf(s);
                pkg.Write(there != null);
                pkg.Write(there != null ? CargoRules.Pack(there.Spare) : "");
            }
            List<ZDO> boats = ShipVoyage.AtSea.Where(z => z.IsValid() && What(z) != Goods && ShipVoyage.For(z) == player && !z.GetBool(K_AtHome, false)).ToList();
            pkg.Write(boats.Count);
            foreach (ZDO z in boats)
            {
                pkg.Write(What(z));
                pkg.Write(Lies(z) ? 1 : ShipVoyage.Purpose(z) == ShipVoyage.Home ? 2 : 0);
                pkg.Write(TripStamp.Read(z)?.Crew ?? 1);
                pkg.Write(z.GetVec3(K_Home, Vector3.zero));
                pkg.Write(z.GetString(K_ToName, ""));
                pkg.Write(HomeIn(z));
                pkg.Write(TripStamp.IdOf(z));
                pkg.Write(Expedition.NamesOn(TripStamp.IdOf(z)));
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, TheseRpc, pkg);
        }

        private static void RPC_These(ZPackage pkg)
        {
            var l = new List<Harbour>();
            var boats = new List<Boat>();
            try
            {
                for (int n = pkg.ReadInt(); n > 0; n--)
                {
                    var h = new Harbour { At = pkg.ReadVector3(), Name = pkg.ReadString(), HasDock = pkg.ReadBool(), Dock = pkg.ReadVector3(), Due = pkg.ReadLong(), Home = pkg.ReadLong(), Waiting = pkg.ReadInt() };
                    bool known = pkg.ReadBool();
                    string stock = pkg.ReadString();
                    if (known) h.Stock = CargoRules.Parse(stock);
                    l.Add(h);
                }
                for (int n = pkg.ReadInt(); n > 0; n--)
                    boats.Add(new Boat { What = pkg.ReadInt(), Phase = pkg.ReadInt(), Crew = pkg.ReadInt(), Home = pkg.ReadVector3(), To = pkg.ReadString(), Left = pkg.ReadLong(), Id = pkg.ReadLong(), Names = pkg.ReadString() });
            }
            catch { return; }
            Harbours = l;
            Boats = boats;
            Asked = false;
            KitWindows.Changed();
        }

        /// <summary>Seconds till she's home, as things stand.</summary>
        internal static long HomeIn(ZDO ship)
        {
            if (ShipVoyage.Purpose(ship) == ShipVoyage.Home) return ShipVoyage.Left(ship);
            TripStamp t = TripStamp.Read(ship);
            return t == null ? 0L : Math.Max(0L, t.BackAt - Orders.Now) / TimeSpan.TicksPerSecond;
        }

        private static bool Same(Vector3 a, Vector3 b) => Geo.FlatDist(a, b) < 2f;

        // ---------- setting off ----------

        /// <summary>Loads her from the chests here, then asks the server to let her go. "" when that's done, else what's in the way.</summary>
        public static string Send(Player p, SettlementBanner b, Harbour to, Expedition.Ride with, Villager who, Dictionary<string, int> want, Dictionary<string, int> back, byte[] way, float oneWay)
        {
            string no = NotFree(with);
            if (no.Length > 0) return no;
            if (who == null || !who.IsValid) return "Nobody is there to sail her";
            return Send(p, b, with, new List<Villager> { who }, want, CargoRules.Pack(back), Goods, to.At, "", CargoRules.LieSeconds, "", way, oneWay);
        }

        /// <summary>Why this ship can't be loaded now ("" when she can).</summary>
        public static string NotFree(Expedition.Ride with)
        {
            if (with == null || !with.Vehicle || !with.Vehicle.IsValid() || !(with.Vehicle.GetComponent<Ship>() is Ship ship) || !ship.CanBeRemoved()) return "The ship isn't free any more";
            Container hold = Hold(ship);
            return hold == null ? "She has no hold" : !Claim(hold) ? "Somebody has her hold open" : "";
        }

        /// <summary>The same for a fishing boat or a trade ship. to: where she goes; lie: seconds she stays there; deal: what she's there for.</summary>
        public static string Send(Player p, SettlementBanner b, Expedition.Ride with, List<Villager> crew, Dictionary<string, int> want, string back, int what, Vector3 to, string toName, float lie, string deal, byte[] way, float oneWay)
        {
            string no = NotFree(with);
            if (no.Length > 0) return no;
            Ship ship = with.Vehicle.GetComponent<Ship>();
            Container hold = Hold(ship);
            Dictionary<string, int> got = Load(Settlement.For(b.transform.position, b.Range), hold.GetInventory(), want);
            if (hold.GetInventory().NrOfItems() == 0 && back.Length == 0) return "Nothing could be loaded. Try again";
            var pkg = new ZPackage();
            pkg.Write(p.GetPlayerID());
            pkg.Write(ship.m_nview.GetZDO().m_uid);
            pkg.Write(crew.Count);
            foreach (Villager v in crew) pkg.Write(v.Zdo.m_uid);
            pkg.Write(to);
            pkg.Write(b.transform.position);
            pkg.Write(b.GivenName);
            pkg.Write(back);
            pkg.Write(way);
            pkg.Write(oneWay);
            pkg.Write(what);
            pkg.Write(toName);
            pkg.Write(lie);
            pkg.Write(deal);
            ZDOMan.instance.ForceSendZDO(ship.m_nview.GetZDO().m_uid);
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.instance.GetServerPeerID(), SendRpc, pkg);
            s_askAt = Mathf.Min(s_askAt, Time.time + 1f);
            foreach (KeyValuePair<string, int> kv in want)
                if (!got.TryGetValue(kv.Key, out int n) || n < kv.Value) { p.Message(MessageHud.MessageType.TopLeft, $"Only {n} {UiKit.ItemName(kv.Key)} went aboard"); }
            return "";
        }

        private static void RPC_Send(long sender, ZPackage pkg)
        {
            if (!Net.IsServer || ZDOMan.instance == null) return;
            long player;
            ZDOID shipId;
            var crew = new List<ZDOID>();
            Vector3 to, home;
            string from, back, name, deal;
            byte[] way;
            float said, lie;
            int what;
            try
            {
                player = pkg.ReadLong();
                shipId = pkg.ReadZDOID();
                for (int n = pkg.ReadInt(); n > 0; n--) crew.Add(pkg.ReadZDOID());
                to = pkg.ReadVector3(); home = pkg.ReadVector3(); from = pkg.ReadString(); back = pkg.ReadString(); way = pkg.ReadByteArray(); said = pkg.ReadSingle();
                what = pkg.ReadInt(); name = pkg.ReadString(); lie = pkg.ReadSingle(); deal = pkg.ReadString();
            }
            catch { return; }
            if (!Net.SentBy(sender, player)) return;
            void No(string why) => Net.Tell(player, why + (Read(ZDOMan.instance.GetZDO(shipId)?.GetByteArray(ZDOVars.s_items, null)).NrOfItems() > 0 ? ". The goods are in her hold" : ""), true);
            List<SeaPoint> route = ShipCourse.Unpack(way);
            if (!Lets(what)) { No($"{(what == Fishing ? "Fishing boats" : what == Trade ? "Trade voyages" : "Cargo ships")} are off on this server"); return; }
            if (route == null || route.Count < 2) { No("There's no way there"); return; }
            ZDO z = ZDOMan.instance.GetZDO(shipId), stone = what == Goods ? StoneAt(to) : null;
            if (z == null || !z.IsValid() || !Expedition.IsShip(z.GetPrefab())) { Net.Tell(player, "That ship is gone", true); return; }
            if (what == Goods && (stone == null || !SendHome.IsYours(stone, player))) { No("That settlement is gone"); return; }
            if (ShipVoyage.Under(z) || z.GetBool(Expedition.K_VehAway, false)) { Net.Tell(player, "She's under way already", true); return; }
            Vector3 at = z.GetPosition();
            if (new SeaPoint(at.x, at.z).To(route[0]) > 60f) { No("She has moved. Try again"); return; }
            crew = crew.Distinct().Take(z.GetPrefab() == s_karve ? 2 : 4).ToList();
            List<ZDO> who = crew.Select(id => ZDOMan.instance.GetZDO(id)).ToList();
            if (who.Count == 0 || who.Any(v => v == null || !v.IsValid() || v.GetLong(Villager.K_Owner, 0L) != player || !ShipVoyage.Can(v))) { No(who.Count > 1 ? "One of them isn't free any more" : "Nobody is free to sail her"); return; }
            lie = what == Goods ? CargoRules.LieSeconds : Mathf.Clamp(float.IsNaN(lie) ? 0f : lie, CargoRules.LieSeconds, TripPlanRules.MostDays * TripOrders.DaySeconds);
            float metres = new SeaLine(route).Length, oneWay = CargoRules.Travel(metres, said);
            long travel = TripOrders.Ticks(oneWay), there = Orders.Now + travel;
            var stamp = new TripStamp { Id = DateTime.UtcNow.Ticks, From = there, To = there + TripOrders.Ticks(lie), OneWay = oneWay, Days = lie / TripOrders.DaySeconds, Crew = who.Count };
            stamp.BackAt = stamp.To + travel;
            if (stone != null) name = stone.GetString(SettlementBanner.K_Name, "");
            var cargo = new ZPackage();
            cargo.Write(to);
            cargo.Write(home);
            cargo.Write(from);
            cargo.Write(name);
            cargo.Write(back);
            cargo.Write(what);
            cargo.Write(lie);
            cargo.Write(deal);
            ShipVoyage.SendGo(shipId, crew, ShipVoyage.Cargo, way, player, there, stamp, cargo);
            if (what == Trade) ZRoutedRpc.instance.InvokeRoutedRPC(sender, DealtRpc, name, deal); // now it's sold: that uses up what the trader wants
            Net.Tell(player, $"{who[0].GetString(Villager.K_Name, "A villager")} sails to {(name.Length > 0 ? name : "your other settlement")}: {SeaTrip.Far(metres)}, about {TripPlanRules.Time(oneWay)}", true);
        }

        /// <summary>On the game that runs her, as she casts off.</summary>
        internal static void Begin(ZDO ship, ZPackage cargo)
        {
            ship.Set(K_On, true);
            ship.Set(K_To, cargo.ReadVector3());
            ship.Set(K_Home, cargo.ReadVector3());
            ship.Set(K_From, cargo.ReadString());
            ship.Set(K_ToName, cargo.ReadString());
            ship.Set(K_Back, cargo.ReadString());
            ship.Set(K_What, cargo.ReadInt());
            ship.Set(K_Lie, cargo.ReadSingle());
            ship.Set(K_Deal, cargo.ReadString());
            ship.Set(K_Shut, false);
            ship.Set(K_Stage, Landing);
            ship.Set(K_AtHome, false);
        }

        internal static void Clear(ZDO ship) { if (ship.GetBool(K_On, false)) ship.Set(K_On, false); }

        /// <summary>This ship is out with goods for another settlement, or on her way back from there.</summary>
        public static bool Carries(ZDO ship) => ship != null && ship.GetBool(K_On, false);

        private static readonly int s_karve = "Karve".GetStableHashCode();

        /// <summary>The server allows this kind of voyage.</summary>
        public static bool Lets(int what) => what == Fishing ? VillagerConfig.FishingBoats.Value : what == Trade ? VillagerConfig.TradeVoyages.Value : On;

        /// <summary>What she's out for.</summary>
        public static int What(ZDO ship) => Carries(ship) ? ship.GetInt(K_What, Goods) : Goods;

        public static string To(ZDO ship) => ship.GetString(K_ToName, "");

        /// <summary>Lying where her crew fishes or trades: they stay aboard.</summary>
        public static bool Lies(ZDO ship) => What(ship) != Goods && !ShipVoyage.Under(ship) && ship.GetBool(Expedition.K_VehAway, false) && !AtHome(ship);

        /// <summary>Called home while they fish: only the catch of the time they had.</summary>
        internal static void Cut(ZDO ship, float share)
        {
            string[] f = ship.GetString(K_Deal, "").Split(':');
            if (What(ship) == Fishing && f.Length == 3 && int.TryParse(f[2], out int ready)) ship.Set(K_Deal, $"{f[0]}:{f[1]}:{Mathf.FloorToInt(ready * Mathf.Clamp01(share))}");
        }

        /// <summary>At the other dock: from now she lies there a while.</summary>
        internal static void Arrived(ZDO ship)
        {
            TripStamp t = TripStamp.Read(ship);
            if (t == null) return;
            t.From = Orders.Now;
            t.To = t.From + TripOrders.Ticks(ship.GetFloat(K_Lie, CargoRules.LieSeconds));
            t.BackAt = t.To + TripOrders.Ticks(t.OneWay);
            t.Write(ship);
        }

        /// <summary>Home, with something in her hold: true when it's to be unloaded there first.</summary>
        internal static bool Unloads(ZDO ship)
        {
            if (!Carries(ship) || ship.GetBool(K_AtHome, false) || Read(ship.GetByteArray(ZDOVars.s_items, null)).NrOfItems() == 0) return false;
            ship.Set(K_AtHome, true);
            ship.Set(K_Shut, false);
            Next(ship, Landing);
            return true;
        }

        internal static bool AtHome(ZDO ship) => ship.GetBool(K_AtHome, false);

        // ---------- unloading and loading ----------

        private class Told { public int Stage; public float At; }
        private static readonly Dictionary<ZDOID, Told> s_told = new Dictionary<ZDOID, Told>();

        private static void Next(ZDO ship, int stage)
        {
            ship.Set(K_Stage, stage);
            if (stage == Ready) ship.Set(K_Shut, false);
            s_told.Remove(ship.m_uid);
        }

        private static Vector3 Where(ZDO ship) => ship.GetVec3(AtHome(ship) ? K_Home : K_To, Vector3.zero);

        /// <summary>From the game that runs her, while she lies at a dock: true once her hold is dealt with.</summary>
        internal static bool Settled(ZDO z, Ship ship)
        {
            int stage = z.GetInt(K_Stage, Landing);
            if (stage == Ready) return true;
            bool far = Lies(z);
            if (stage == Landing && ship != null && AtHome(z) && !z.GetBool(K_Shut, false) && DockWork.Unloading(z, ship)) return false; // her crew carries it in
            if (far && TripStamp.Read(z) is TripStamp stay && Orders.Now < stay.To) return false; // still at it
            Container hold = Hold(ship);
            if (hold != null && ChestUtil.IsOpen(hold)) return false;
            if (!z.GetBool(K_Shut, false))
            {
                z.Set(K_Shut, true);
                if (ship != null) return false; // every game shuts the hold first
            }
            if (far)
            {
                Done(z, hold);
                Next(z, Ready);
                return true;
            }
            if (s_told.TryGetValue(z.m_uid, out Told t) && t.Stage == stage && Time.time - t.At < 5f) return false;
            if (s_told.Count > 50) s_told.Clear();
            s_told[z.m_uid] = new Told { Stage = stage, At = Time.time };
            long trip = TripStamp.IdOf(z);
            if (stage == Thanking) { ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, GotRpc, z.m_uid, trip, Where(z)); return z.GetInt(K_Stage, Landing) == Ready; }
            byte[] raw = z.GetByteArray(ZDOVars.s_items, null);
            Inventory inside = Read(raw);
            var pkg = new ZPackage();
            pkg.Write(z.m_uid);
            pkg.Write(trip);
            pkg.Write(Where(z));
            if (stage == Landing)
            {
                if (inside.NrOfItems() == 0) { Next(z, Then(z)); return z.GetInt(K_Stage, Landing) == Ready; } // sent for goods only, or emptied on the way
                pkg.Write(z.GetString(AtHome(z) ? K_ToName : K_From, ""));
                pkg.Write(raw);
                ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, LandRpc, pkg);
            }
            else
            {
                Vector2i size = Size(z, hold);
                pkg.Write(Mathf.Clamp(size.x * size.y - inside.NrOfItems(), 0, Widest));
                pkg.Write(z.GetString(K_Back, ""));
                ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, FetchRpc, pkg);
            }
            return z.GetInt(K_Stage, Landing) == Ready; // the server may have dealt with it at once
        }

        /// <summary>Their time is up: the catch is in the hold, or the goods are sold. On the game that runs her.</summary>
        private static void Done(ZDO z, Container hold)
        {
            bool live = hold != null && hold.GetInventory() != null;
            Vector2i size = Size(z, hold);
            Inventory inv = live ? hold.GetInventory() : new Inventory("Cargo", null, size.x, size.y);
            byte[] had = live ? null : z.GetByteArray(ZDOVars.s_items, null);
            if (had != null && had.Length > 0) inv.Load(new ZPackage(had));
            Dictionary<string, int> aboard = Count(inv);
            int Has(string item) => aboard.TryGetValue(item, out int n) ? n : 0;
            string deal = z.GetString(K_Deal, "");
            if (What(z) == Fishing)
            {
                string[] f = deal.Split(':');
                if (f.Length == 3 && int.TryParse(f[2], out int ready))
                {
                    int fish = CampRules.Catch(ready, Has(f[1]), VillagerConfig.FishChance.Value, out int used);
                    TakeOut(inv, f[1], used);
                    if (fish > 0) ItemUtil.AddCount(inv, f[0], fish);
                }
            }
            else
            {
                var sold = new Dictionary<string, int>();
                int coins = VoyageDealRules.Pay(VoyageDealRules.Parse(deal), Has, sold);
                foreach (KeyValuePair<string, int> kv in sold) TakeOut(inv, kv.Key, kv.Value);
                if (coins > 0) ItemUtil.AddCount(inv, "Coins", coins);
                Net.Tell(ShipVoyage.For(z), coins > 0 ? $"{To(z)} paid {coins} coins for your goods. The ship brings them home" : $"{To(z)} bought nothing. There was nothing left to sell", false);
            }
            if (!live) z.Set(ZDOVars.s_items, Write(inv));
        }

        private static void TakeOut(Inventory inv, string item, int count)
        {
            foreach (ItemDrop.ItemData it in inv.GetAllItems().Where(i => ItemUtil.PrefabName(i) == item).ToList())
            {
                int n = Mathf.Min(count, it.m_stack);
                if (n <= 0) return;
                inv.RemoveItem(it, n);
                count -= n;
            }
        }

        /// <summary>What comes once she's empty: taking on what she's to bring back, or nothing more.</summary>
        private static int Then(ZDO ship) => !AtHome(ship) && ship.GetString(K_Back, "").Length > 0 ? Fetching : Ready;

        /// <summary>How big her hold is, loaded here or not.</summary>
        private static Vector2i Size(ZDO ship, Container hold)
        {
            if (hold != null && hold.GetInventory() != null) return new Vector2i(hold.GetInventory().GetWidth(), hold.GetInventory().GetHeight());
            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(ship.GetPrefab()) : null;
            Container c = prefab != null ? prefab.GetComponentInChildren<Container>(true) : null;
            return c != null ? new Vector2i(c.m_width, c.m_height) : new Vector2i(2, 2);
        }

        /// <summary>Still a stone: the game reuses the record of one taken down for the next new object.</summary>
        private static bool IsStone(ZDO z) => z != null && z.IsValid() && z.GetPrefab() == s_stoneHash;
        private static readonly int s_stoneHash = SettlementBanner.PrefabName.GetStableHashCode();

        /// <summary>The stone at this place, as far as this game knows (the server knows them all).</summary>
        private static ZDO StoneAt(Vector3 at)
        {
            foreach (SettlementBanner b in SettlementBanner.All)
                if (b && b.NView != null && b.NView.IsValid() && Same(b.transform.position, at)) return b.NView.GetZDO();
            return Net.IsServer ? s_stones.Last.FirstOrDefault(s => IsStone(s) && Same(s.GetPosition(), at)) : null;
        }

        /// <summary>On every game: whoever runs the stone (the server when nobody does) writes the load down.</summary>
        private static void RPC_Land(ZPackage pkg)
        {
            if (ZDOMan.instance == null) return;
            ZDOID ship;
            long trip;
            Vector3 to;
            string from;
            byte[] raw;
            try { ship = pkg.ReadZDOID(); trip = pkg.ReadLong(); to = pkg.ReadVector3(); from = pkg.ReadString(); raw = pkg.ReadByteArray(); }
            catch { return; }
            ZDO s = StoneAt(to);
            if (s == null)
            {
                if (Net.IsServer && s_stones.Ready) ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, TookRpc, ship, trip, false); // no settlement there any more
                return;
            }
            if (!ShipVoyage.Mine(s, out bool lend)) return;
            string ids = s.GetString(K_Ids, "");
            if (!CargoRules.Took(ids, trip))
            {
                Inventory all = Read(s.GetByteArray(K_Parcel, null));
                foreach (ItemDrop.ItemData it in Read(raw).GetAllItems().ToList()) all.AddItem(it);
                s.Set(K_Parcel, Write(all));
                s.Set(K_ParcelAt, Orders.Now);
                s.Set(K_ParcelFrom, from.Length > 0 ? from : "your other settlement");
                s.Set(K_Ids, CargoRules.Take(ids, trip));
            }
            if (lend) s.SetOwner(0L);
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, TookRpc, ship, trip, true);
        }

        /// <summary>This game's to write on: the ship of that trip, at this stage.</summary>
        private static bool IsAt(ZDOID id, long trip, int stage, out ZDO z, out bool lend)
        {
            lend = false;
            z = ZDOMan.instance?.GetZDO(id);
            return z != null && z.IsValid() && Carries(z) && z.GetBool(K_Shut, false) && z.GetInt(K_Stage, Landing) == stage && TripStamp.IdOf(z) == trip && ShipVoyage.Mine(z, out lend);
        }

        /// <summary>On every game: whoever runs the ship empties her hold. ok false: that settlement is gone, so it stays aboard.</summary>
        private static void RPC_Took(long sender, ZDOID id, long trip, bool ok)
        {
            if (!IsAt(id, trip, Landing, out ZDO z, out bool lend)) return;
            bool home = AtHome(z);
            if (ok)
            {
                Container hold = Hold(Net.Find<Ship>(id));
                if (hold != null && hold.GetInventory() != null && !lend) hold.GetInventory().RemoveAll();
                else z.Set(ZDOVars.s_items, Write(new Inventory("Cargo", null, 1, 1)));
            }
            Next(z, ok ? Then(z) : Ready);
            if (lend) z.SetOwner(0L);
            string to = z.GetString(K_ToName, "");
            if (home && ok) return; // told of once she's moored
            Net.Tell(ShipVoyage.For(z), ok ? $"Your cargo has reached {(to.Length > 0 ? to : "your other settlement")}" : home ? "Your cargo is still in the ship's hold: her settlement is gone" : "The settlement your cargo was for is gone. The ship brings it home", false);
        }

        // ---------- bringing goods back ----------

        /// <summary>What a settlement can spare, and where its chests stand, as last noted by the game that ran it.</summary>
        private class Stores { public List<Vector3> Chests = new List<Vector3>(); public Dictionary<string, int> Spare = new Dictionary<string, int>(); }

        private static Stores StoresOf(ZDO stone)
        {
            byte[] raw = stone != null && stone.IsValid() ? stone.GetByteArray(K_Stock, null) : null;
            if (raw == null || raw.Length == 0) return null;
            try
            {
                var p = new ZPackage(raw);
                var s = new Stores();
                for (int n = p.ReadInt(); n > 0; n--) s.Chests.Add(p.ReadVector3());
                s.Spare = CargoRules.Parse(p.ReadString());
                return s;
            }
            catch { return null; }
        }

        private static void Note(ZDO stone, Stores s)
        {
            var p = new ZPackage();
            p.Write(s.Chests.Count);
            foreach (Vector3 c in s.Chests) p.Write(c);
            p.Write(CargoRules.Pack(s.Spare.OrderBy(kv => kv.Key, StringComparer.Ordinal)));
            byte[] now = p.GetArray(), was = stone.GetByteArray(K_Stock, null);
            if (was == null || !was.SequenceEqual(now)) stone.Set(K_Stock, now);
        }

        /// <summary>By trip, what was taken from the chests for a ship that hasn't said yet that she has it.</summary>
        private static Dictionary<long, byte[]> OutsOf(ZDO stone)
        {
            var d = new Dictionary<long, byte[]>();
            byte[] raw = stone.GetByteArray(K_Outs, null);
            if (raw == null || raw.Length == 0) return d;
            var p = new ZPackage(raw);
            for (int n = p.ReadInt(); n > 0; n--) { long trip = p.ReadLong(); d[trip] = p.ReadByteArray(); }
            return d;
        }

        private static void Note(ZDO stone, Dictionary<long, byte[]> outs)
        {
            var p = new ZPackage();
            p.Write(outs.Count);
            foreach (KeyValuePair<long, byte[]> kv in outs) { p.Write(kv.Key); p.Write(kv.Value); }
            stone.Set(K_Outs, outs.Count > 0 ? p.GetArray() : new byte[0]);
        }

        private static SettlementBanner Loaded(Vector3 at) => SettlementBanner.All.FirstOrDefault(b => b && b.NView != null && b.NView.IsValid() && Same(b.transform.position, at));

        /// <summary>On every game: whoever runs the settlement (the server when nobody does) takes the goods from its chests.</summary>
        private static void RPC_Fetch(ZPackage pkg)
        {
            if (ZDOMan.instance == null) return;
            ZDOID ship;
            long trip;
            Vector3 at;
            int slots;
            string want;
            try { ship = pkg.ReadZDOID(); trip = pkg.ReadLong(); at = pkg.ReadVector3(); slots = pkg.ReadInt(); want = pkg.ReadString(); }
            catch { return; }
            ZDO s = StoneAt(at);
            if (s == null)
            {
                if (Net.IsServer && s_stones.Ready) Give(ship, trip, new byte[0]);
                return;
            }
            SettlementBanner b = Loaded(at);
            if ((b == null && !Net.IsServer) || !ShipVoyage.Mine(s, out bool lend)) return;
            Dictionary<long, byte[]> outs = OutsOf(s);
            bool answer = true;
            if (!outs.TryGetValue(trip, out byte[] goods))
            {
                goods = new byte[0];
                if (!CargoRules.Took(s.GetString(K_OutIds, ""), trip) && slots > 0)
                {
                    if (b != null && !Net.AreaLoaded(b.transform.position, b.Range)) answer = false; // she asks again in a moment
                    else
                    {
                        var box = new Inventory("Cargo", null, Mathf.Min(slots, Widest), 1);
                        if (b != null) { Load(Settlement.For(b.transform.position, b.Range), box, CargoRules.Parse(want)); b.m_stockAt = 0f; }
                        else FromSaved(s, CargoRules.Parse(want), box);
                        s.Set(K_OutIds, CargoRules.Take(s.GetString(K_OutIds, ""), trip));
                        if (box.NrOfItems() > 0)
                        {
                            outs[trip] = goods = Write(box);
                            Note(s, outs);
                        }
                    }
                }
            }
            if (lend) s.SetOwner(0L);
            if (answer) Give(ship, trip, goods);
        }

        private static void Give(ZDOID ship, long trip, byte[] goods)
        {
            var pkg = new ZPackage();
            pkg.Write(ship);
            pkg.Write(trip);
            pkg.Write(goods);
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, GiveRpc, pkg);
        }

        private static readonly List<ZDO> s_near = new List<ZDO>();
        private static readonly HashSet<ZoneSystem.SectorIndex> s_nearVisited = new HashSet<ZoneSystem.SectorIndex>();

        /// <summary>On the server, from a settlement no game runs: out of its chests as they were saved, never more than it could spare.</summary>
        private static void FromSaved(ZDO stone, Dictionary<string, int> want, Inventory box)
        {
            Stores stores = StoresOf(stone);
            if (stores == null || ZNetScene.instance == null) return;
            foreach (string k in want.Keys.ToList()) want[k] = Mathf.Min(want[k], stores.Spare.TryGetValue(k, out int n) ? n : 0);
            foreach (IGrouping<Vector2s, Vector3> zone in stores.Chests.GroupBy(c => ZoneSystem.GetZone(c)))
            {
                s_near.Clear();
                s_nearVisited.Clear();
                ZDOMan.instance.FindObjects(zone.Key, s_near, s_nearVisited);
                foreach (ZDO c in s_near)
                {
                    if (c == null || !c.IsValid() || !zone.Any(p => (p - c.GetPosition()).sqrMagnitude < 0.0025f)) continue;
                    byte[] raw = c.GetByteArray(ZDOVars.s_items, null);
                    if (raw == null || raw.Length == 0 || c.GetLong(ChestLabels.K_Mine, 0L) != 0L || Net.RunsThere(c) || Net.Find(c.m_uid) != null) continue; // a player keeps it, or is by it
                    GameObject prefab = ZNetScene.instance.GetPrefab(c.GetPrefab());
                    if (prefab == null || prefab.GetComponent<Container>() == null) continue;
                    Inventory inv = Read(raw);
                    bool took = false;
                    foreach (ItemDrop.ItemData it in inv.GetAllItems().ToList())
                    {
                        string k = ItemUtil.PrefabName(it);
                        if (Pickup.Reserved(it) || string.IsNullOrEmpty(k) || !want.TryGetValue(k, out int left) || left <= 0) continue;
                        ItemDrop.ItemData copy = it.Clone();
                        copy.m_stack = Mathf.Min(it.m_stack, left);
                        int n = copy.m_stack;
                        if (!box.CanAddItem(copy) || !box.AddItem(copy)) continue;
                        inv.RemoveItem(it, n);
                        want[k] = left - n;
                        stores.Spare[k] -= n;
                        took = true;
                    }
                    if (!took) continue;
                    c.SetOwner(Net.MyUid);
                    c.Set(ZDOVars.s_items, Write(inv));
                    c.SetOwner(0L);
                }
            }
            s_near.Clear();
            Note(stone, stores);
        }

        /// <summary>On every game: whoever runs the ship puts the goods in her hold.</summary>
        private static void RPC_Give(ZPackage pkg)
        {
            ZDOID id;
            long trip;
            byte[] goods;
            try { id = pkg.ReadZDOID(); trip = pkg.ReadLong(); goods = pkg.ReadByteArray(); }
            catch { return; }
            Container hold = Hold(Net.Find<Ship>(id));
            if (hold != null && ChestUtil.IsOpen(hold)) return; // asked for again
            if (!IsAt(id, trip, Fetching, out ZDO z, out bool lend)) return;
            List<ItemDrop.ItemData> items = Read(goods).GetAllItems().ToList();
            if (items.Count > 0)
            {
                bool live = hold != null && hold.GetInventory() != null && !lend;
                Vector2i size = Size(z, hold);
                Inventory into = live ? hold.GetInventory() : new Inventory("Cargo", null, size.x, size.y);
                byte[] had = live ? null : z.GetByteArray(ZDOVars.s_items, null);
                if (had != null && had.Length > 0) into.Load(new ZPackage(had));
                foreach (ItemDrop.ItemData it in items) ItemUtil.AddWholeOrDrop(into, it, z.GetPosition() + Vector3.up);
                if (!live) z.Set(ZDOVars.s_items, Write(into));
            }
            else Net.Tell(ShipVoyage.For(z), "There was nothing left over there to bring back", false);
            Next(z, items.Count > 0 ? Thanking : Ready);
            if (lend) z.SetOwner(0L);
        }

        /// <summary>On every game: the ship has it, so whoever runs the stone forgets it.</summary>
        private static void RPC_Got(long sender, ZDOID ship, long trip, Vector3 at)
        {
            if (ZDOMan.instance == null) return;
            ZDO s = StoneAt(at);
            if (s == null ? !Net.IsServer || !s_stones.Ready : (Loaded(at) == null && !Net.IsServer)) return;
            if (s != null)
            {
                if (!ShipVoyage.Mine(s, out bool lend)) return;
                Dictionary<long, byte[]> outs = OutsOf(s);
                if (outs.Remove(trip)) Note(s, outs);
                if (lend) s.SetOwner(0L);
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, ClearedRpc, ship, trip);
        }

        private static void RPC_Cleared(long sender, ZDOID id, long trip)
        {
            if (!IsAt(id, trip, Thanking, out ZDO z, out bool lend)) return;
            Next(z, Ready);
            if (lend) z.SetOwner(0L);
        }

        // ---------- at the stone ----------

        /// <summary>What lies at this stone, still to be stored.</summary>
        public static Dictionary<string, int> Waiting(ZDO stone)
        {
            byte[] raw = stone != null && stone.IsValid() ? stone.GetByteArray(K_Parcel, null) : null;
            return raw == null || raw.Length == 0 ? new Dictionary<string, int>() : Count(Read(raw));
        }

        /// <summary>Goods they've been trying to store for over a minute: the chests have no room for them.</summary>
        public static Dictionary<string, int> Stuck(SettlementBanner b)
        {
            ZDO z = b != null && b.NView != null && b.NView.IsValid() ? b.NView.GetZDO() : null;
            return z == null || z.GetString(K_ParcelFrom, "").Length > 0 || Orders.Now - z.GetLong(K_ParcelAt, 0L) < TimeSpan.TicksPerMinute ? new Dictionary<string, int>() : Waiting(z);
        }

        /// <summary>From the stone, every frame: its game stores what came in, and notes what there is to spare.</summary>
        internal static void StoneTick(SettlementBanner b, ZNetView nv)
        {
            if (Time.time < b.m_cargoAt) return;
            b.m_cargoAt = Time.time + 2f;
            if (nv == null || !nv.IsValid() || !nv.IsOwner()) return;
            ZDO z = nv.GetZDO();
            byte[] raw = z.GetByteArray(K_Parcel, null);
            bool came = raw != null && raw.Length > 0, note = Time.time >= b.m_stockAt && On;
            if ((!came && !note) || !Net.AreaLoaded(b.transform.position, b.Range)) return;
            if (note)
            {
                b.m_stockAt = Time.time + 15f;
                Settlement s = Settlement.For(b.transform.position, b.Range);
                List<Container> chests = s.Chests().Where(c => c && !MissingPieces.IsDrawer(c)).ToList(); // a drawer saves what it holds in its own way
                Note(z, new Stores { Chests = chests.Select(c => c.m_nview.GetZDO().GetPosition()).OrderBy(p => p.x).ThenBy(p => p.z).ThenBy(p => p.y).ToList(), Spare = Spare(s, chests) });
            }
            if (!came) return;
            Inventory inv = Read(raw);
            string from = z.GetString(K_ParcelFrom, "");
            if (from.Length > 0 && inv.NrOfItems() > 0)
            {
                string what = $"A ship from {from} brought {Words(Count(inv), 6)}";
                Saga.Note(b.transform.position, what);
                Supplies.Tell(b.transform.position, what);
                z.Set(K_ParcelFrom, "");
                z.Set(K_ParcelAt, Orders.Now); // being stored from now
            }
            if (Store(b.transform.position, b.Range, inv, true) == 0 && inv.NrOfItems() > 0) { b.m_cargoAt = Time.time + 4f; return; }
            z.Set(K_Parcel, inv.NrOfItems() > 0 ? Write(inv) : new byte[0]);
        }

        /// <summary>The stone is taken down: what still lay there drops beside it.</summary>
        internal static void StoneGone(SettlementBanner b, ZNetView nv)
        {
            if (nv == null || !nv.IsValid() || !nv.IsOwner()) return;
            ZDO z = nv.GetZDO();
            var all = new List<byte[]> { z.GetByteArray(K_Parcel, null) };
            all.AddRange(OutsOf(z).Values);
            z.Set(K_Parcel, new byte[0]);
            z.Set(K_Outs, new byte[0]);
            foreach (byte[] raw in all.Where(x => x != null && x.Length > 0))
                foreach (ItemDrop.ItemData it in Read(raw).GetAllItems())
                    ItemDrop.DropItem(it, it.m_stack, b.transform.position + new Vector3(UnityEngine.Random.Range(-1f, 1f), 1f, UnityEngine.Random.Range(-1f, 1f)), Quaternion.identity);
        }

        /// <summary>While the crew loads or unloads her, nobody opens the hold.</summary>
        [HarmonyPatch(typeof(Container), nameof(Container.Interact))]
        private static class Container_Interact_Cargo_Patch
        {
            private static bool Prefix(Container __instance, Humanoid __0, bool __1, ref bool __result)
            {
                ZDO z = __instance != null && __instance.m_nview != null && __instance.m_nview.IsValid() ? __instance.m_nview.GetZDO() : null;
                if (__1 || z == null || !Carries(z) || !z.GetBool(K_Shut, false)) return true;
                if (__0 is Player p) p.Message(MessageHud.MessageType.Center, "Her crew is busy with the cargo");
                __result = true;
                return false;
            }
        }
    }
}
