using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>One trip to a work camp as a player ordered it.</summary>
    internal sealed class TripOrder
    {
        public long Id, Until;      // Until: ticks; not gone by then, it's off
        public Vector3 Camp;
        public int Kind, Days, Workers, Guards;
        public bool Guard;          // this one goes along as a guard
        public bool Sea, Crypt;
        public float Metres;        // along the way by sea, or straight to the camp
        public byte[] Way = new byte[0]; // the way by sea; empty: none was planned, and the trip isn't seen
        public long Player;
        public ZDOID With;          // the ship picked for it

        public ZPackage Pack()
        {
            var p = new ZPackage();
            p.Write(Id); p.Write(Until); p.Write(Camp); p.Write(Kind); p.Write(Days); p.Write(Workers); p.Write(Guards);
            p.Write(Guard); p.Write(Sea); p.Write(Crypt); p.Write(Metres); p.Write(Way); p.Write(Player); p.Write(With);
            return p;
        }

        public static TripOrder Read(ZPackage p)
        {
            try
            {
                var o = new TripOrder { Id = p.ReadLong(), Until = p.ReadLong(), Camp = p.ReadVector3(), Kind = p.ReadInt(), Days = TripPlanRules.Days(p.ReadInt()), Workers = p.ReadInt(), Guards = p.ReadInt() };
                o.Guard = p.ReadBool(); o.Sea = p.ReadBool(); o.Crypt = p.ReadBool(); o.Metres = p.ReadSingle(); o.Way = p.ReadByteArray(); o.Player = p.ReadLong(); o.With = p.ReadZDOID();
                return o.Id == 0L || o.Kind < 0 || o.Kind >= Expedition.KindCount || float.IsNaN(o.Metres) || o.Metres < 0f || o.Metres > 60000f ? null : o;
            }
            catch { return null; }
        }
    }

    /// <summary>
    /// Trips to work camps go only when a player says so, from a Dock's Camps tab. The order is kept on each
    /// villager who's to go; the jobs' own trip code (CampTrips, MinerJob) then takes them there, and nowhere without one.
    /// An order that can't be carried out runs out after a day, and the player hears why.
    /// </summary>
    internal static class TripOrders
    {
        internal const string GiveRpc = "VLG_TripOrder", DropRpc = "VLG_TripOff";
        private static readonly int K_Id = "vlg_ord_id".GetStableHashCode();
        private static readonly int K_All = "vlg_ord".GetStableHashCode();
        internal static readonly int K_Board = "vlg_ord_board".GetStableHashCode(); // on a worker: where they board, for the guards
        internal static readonly int K_RestTill = "vlg_trip_rest".GetStableHashCode(); // hurt on a trip: at rest till then (ticks)

        /// <summary>A day of the game's, in seconds.</summary>
        public static float DaySeconds => EnvMan.instance != null && EnvMan.instance.m_dayLengthSec > 60 ? EnvMan.instance.m_dayLengthSec : 1800f;
        public static long Ticks(float seconds) => (long)(seconds * TimeSpan.TicksPerSecond);

        public static long IdOf(Villager v) => v != null && v.IsValid ? v.Zdo.GetLong(K_Id, 0L) : 0L;
        public static bool Has(Villager v) => IdOf(v) != 0L;
        /// <summary>Told to go as a worker and not gone yet: everything else waits, but food, sleep and danger.</summary>
        public static bool Leaving(Villager v) => Has(v) && Of(v) is TripOrder o && !o.Guard && Expedition.On;
        public static bool Ordered(ZDO z) => z.GetLong(K_Id, 0L) != 0L;

        // the last order read of each villager: jobs ask many times a second
        private static readonly Dictionary<ZDOID, TripOrder> s_read = new Dictionary<ZDOID, TripOrder>();

        public static TripOrder Of(Villager v)
        {
            long id = IdOf(v);
            if (id == 0L) return null;
            if (s_read.TryGetValue(v.Zdo.m_uid, out TripOrder had) && had != null && had.Id == id) return had;
            byte[] raw = v.Zdo.GetByteArray(K_All, null);
            TripOrder o = raw != null ? TripOrder.Read(new ZPackage(raw)) : null;
            if (s_read.Count > 500) s_read.Clear();
            s_read[v.Zdo.m_uid] = o;
            return o;
        }

        internal static void ResetWorld() { s_read.Clear(); s_at = 0f; }

        /// <summary>Everyone here with this order, the workers first.</summary>
        public static List<Villager> Party(long id) =>
            Villager.Instances.Where(v => v && v.IsValid && IdOf(v) == id).OrderBy(v => Of(v)?.Guard == true).ThenBy(v => v.Zdo.m_uid.ID).ToList();

        // ---------- given and taken back ----------

        public static void Give(TripOrder o, List<Villager> workers, List<Villager> guards)
        {
            foreach (Villager v in workers.Concat(guards))
            {
                o.Guard = guards.Contains(v);
                v.m_nview.InvokeRPC(GiveRpc, o.Pack());
            }
        }

        public static void Cancel(long id)
        {
            foreach (Villager v in Party(id)) v.m_nview.InvokeRPC(DropRpc, id);
        }

        internal static void RPC_Give(Villager v, long sender, ZPackage pkg)
        {
            if (!v.IsRunHere) return;
            TripOrder o = TripOrder.Read(pkg);
            if (o == null || o.Player != v.OwnerId || !Net.SentBy(sender, v.OwnerId) || Expedition.State(v) != Expedition.Home || v.CurrentMode != Villager.Mode.Work) return;
            v.LayDownWork(); // whatever they were at: the trip comes first
            v.Zdo.Set(K_All, o.Pack().GetArray());
            v.Zdo.Set(K_Id, o.Id);
            v.Zdo.Set(K_Board, Vector3.zero);
            s_read.Remove(v.Zdo.m_uid);
            Speech.Say(v, o.Guard ? "I'll keep them safe." : o.Days == 1 ? "A day at the camp. On my way!" : $"{o.Days} days at the camp. On my way!");
        }

        internal static void RPC_Drop(Villager v, long sender, long id)
        {
            if (v.IsRunHere && IdOf(v) == id) Clear(v); // whoever sends it: an order called off only leaves them at home
        }

        /// <summary>On the game that runs them.</summary>
        public static void Clear(Villager v)
        {
            if (!v.IsRunHere || !Has(v)) return;
            v.Zdo.Set(K_Id, 0L);
            v.Zdo.Set(K_All, new byte[0]);
            v.Zdo.Set(K_Board, Vector3.zero);
            s_read.Remove(v.Zdo.m_uid);
            Expedition.LeaveCrew(v);
            Expedition.NoteWaiting(v, null, "");
        }

        /// <summary>The ship or cart left without them.</summary>
        public static void LeftBehind(long id, ICollection<Villager> gone)
        {
            foreach (Villager v in Party(id))
            {
                if (gone.Contains(v)) continue;
                Net.Tell(v.OwnerId, $"{v.VName} didn't make it in time and stays home", false);
                v.m_nview.InvokeRPC(DropRpc, id);
            }
        }

        private static float s_at;

        /// <summary>Every few seconds: orders that ran out, or that can't be carried out any more.</summary>
        public static void Tick()
        {
            if (Time.time < s_at) return;
            s_at = Time.time + 3f;
            foreach (Villager v in Villager.Instances)
            {
                if (!v || !v.IsValid || !v.IsRunHere || !Has(v)) continue;
                TripOrder o = Of(v);
                if (o == null || Expedition.State(v) != Expedition.Home || v.CurrentMode != Villager.Mode.Work) { Clear(v); continue; }
                Expedition.Camp c = Expedition.CampAt(o.Camp);
                string why = Orders.Now > o.Until ? Expedition.WaitsFor(v) : c != null && !c.Open ? "the camp is closed" : null;
                if (why == null || Expedition.RidingOut(v)) continue;
                if (!o.Guard && Party(o.Id).FirstOrDefault() == v)
                    Net.Tell(o.Player, $"The trip to the work camp is off: {(why.Length > 0 ? why : "they couldn't get away in time")}", true);
                Clear(v);
            }
        }

        // ---------- the guards' way to the ship ----------

        /// <summary>For a guard: where the workers of their trip board, once one of them is on the way there.</summary>
        public static bool BoardOf(Villager guard, out Vector3 at)
        {
            at = Vector3.zero;
            TripOrder o = Of(guard);
            if (o == null || !o.Guard) return false;
            foreach (Villager w in Party(o.Id))
            {
                at = w.Zdo.GetVec3(K_Board, Vector3.zero);
                if (at != Vector3.zero) return true;
            }
            return false;
        }

        public static void NoteBoard(Villager v, Vector3 at)
        {
            if (v.IsRunHere && Has(v) && (v.Zdo.GetVec3(K_Board, Vector3.zero) - at).sqrMagnitude > 1f) v.Zdo.Set(K_Board, at);
        }

        /// <summary>The guards of this trip who aren't at the ship yet.</summary>
        public static int GuardsComing(Villager worker, Vector3 board) => Has(worker)
            ? Party(IdOf(worker)).Count(g => Of(g)?.Guard == true && !g.IsDown && Expedition.State(g) == Expedition.Home && Geo.FlatDist(g.transform.position, board) > 9f) : 0;

        // ---------- hurt on a trip ----------

        public static bool Resting(Villager v) => v.Zdo.GetLong(K_RestTill, 0L) > Orders.Now && Expedition.State(v) == Expedition.Home;
    }

    /// <summary>What a trip under way is, on the vehicle and on everyone along.</summary>
    internal sealed class TripStamp
    {
        public long Id, From, To, BackAt;  // ticks: at the camp, off again, home
        public float Days, OneWay;         // days of work; seconds one way
        public float Mead = 1f, Props = 1f; // the load's factor for mead, and the shaft's for wood
        public int Crew = 1, Guards, Slots = 4;
        public Trouble Trouble;
        public long Hurt;                  // the lasting id of who gets hurt

        internal static readonly int K_Id = "vlg_trip_id".GetStableHashCode();
        private static readonly int K_All = "vlg_trip".GetStableHashCode();

        public static long IdOf(ZDO z) => z != null ? z.GetLong(K_Id, 0L) : 0L;

        public void Write(ZDO z)
        {
            z.Set(K_Id, Id);
            z.Set(K_All, Pack().GetArray());
        }

        public static void Clear(ZDO z) { z.Set(K_Id, 0L); z.Set(K_All, new byte[0]); }

        public ZPackage Pack()
        {
            var p = new ZPackage();
            p.Write(Id); p.Write(From); p.Write(To); p.Write(BackAt); p.Write(Days); p.Write(OneWay); p.Write(Mead); p.Write(Props);
            p.Write(Crew); p.Write(Guards); p.Write(Slots); p.Write((int)Trouble); p.Write(Hurt);
            return p;
        }

        public static TripStamp Read(ZDO z)
        {
            byte[] raw = IdOf(z) != 0L ? z.GetByteArray(K_All, null) : null;
            return raw == null || raw.Length == 0 ? null : Read(new ZPackage(raw));
        }

        public static TripStamp Read(ZPackage p)
        {
            try
            {
                return new TripStamp
                {
                    Id = p.ReadLong(), From = p.ReadLong(), To = p.ReadLong(), BackAt = p.ReadLong(), Days = p.ReadSingle(), OneWay = p.ReadSingle(), Mead = p.ReadSingle(), Props = p.ReadSingle(),
                    Crew = p.ReadInt(), Guards = p.ReadInt(), Slots = p.ReadInt(), Trouble = (Trouble)p.ReadInt(), Hurt = p.ReadLong()
                };
            }
            catch { return null; }
        }
    }

    /// <summary>
    /// Food, mead and wood for a trip, out of the settlement's chests as it leaves: home dishes first, then the plainest food.
    /// Never what's set aside, a feast, or below an amount kept in the Stock tab.
    /// </summary>
    internal static class TripSupplies
    {
        private static bool Food(ItemDrop.ItemData it) => ItemUtil.IsFood(it) && !Feasts.IsFeast(it) && !Needs.IsDrink(it) && !Pickup.Reserved(it);
        private static bool Mead(ItemDrop.ItemData it) => Needs.IsDrink(it) && !Pickup.Reserved(it);

        private static float Rank(ItemDrop.ItemData it) => (HomeFoods.IsDish(it) ? 0f : 1000f) + it.m_shared.m_food + it.m_shared.m_foodStamina + it.m_shared.m_foodEitr;

        /// <summary>By item, what may be taken; the first to go first.</summary>
        private static List<KeyValuePair<string, int>> Stock(Settlement s, Func<ItemDrop.ItemData, bool> which)
        {
            var n = new Dictionary<string, int>();
            var rank = new Dictionary<string, float>();
            foreach (Container c in s.Chests())
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                {
                    if (!which(it)) continue;
                    string k = it.m_shared.m_name;
                    n.TryGetValue(k, out int had);
                    n[k] = had + it.m_stack;
                    rank[k] = Rank(it);
                }
            return n.Select(kv => new KeyValuePair<string, int>(kv.Key, Mathf.Min(kv.Value, StockControl.Spare(s, kv.Key)))).Where(kv => kv.Value > 0).OrderBy(kv => rank[kv.Key]).ToList();
        }

        public static int Foods(Settlement s) => Stock(s, Food).Sum(kv => kv.Value);
        public static int Meads(Settlement s) => Stock(s, Mead).Sum(kv => kv.Value);

        private static bool Wood(ItemDrop.ItemData it) => ItemUtil.PrefabName(it) == "Wood" && !Pickup.Reserved(it);
        public static int Woods(Settlement s) => Stock(s, Wood).Sum(kv => kv.Value);

        /// <summary>Wood to prop the camp's shaft, as much as there is of it; the shaft's factor.</summary>
        public static float Props(Settlement s, int need) => need <= 0 ? 1f : SeamRules.PropsFactor(Take(s, Wood, need), need);

        /// <summary>Takes up to this many out of the chests; how many it got.</summary>
        private static int Take(Settlement s, Func<ItemDrop.ItemData, bool> which, int want)
        {
            int got = 0;
            foreach (KeyValuePair<string, int> kind in Stock(s, which))
                foreach (Container c in s.Chests().ToList())
                {
                    if (got >= want) return got;
                    int left = want - got;
                    if (!c || !c.GetInventory().GetAllItems().Any(it => it.m_shared.m_name == kind.Key && which(it))) continue;
                    got += ChestUtil.Take(c, new Inventory("trip", null, 8, 40), it => it.m_shared.m_name == kind.Key && which(it), left, false);
                }
            return got;
        }

        /// <summary>All the food, or none of it and false; and what mead there is, as the load's factor.</summary>
        public static bool Pack(Settlement s, int people, float total, out float mead)
        {
            mead = 1f;
            int foods = TripPlanRules.Foods(people, total), meads = TripPlanRules.Meads(people, total);
            if (Foods(s) < foods) return false;
            Take(s, Food, foods);
            mead = TripPlanRules.MeadFactor(Take(s, Mead, meads), meads);
            return true;
        }
    }
}
