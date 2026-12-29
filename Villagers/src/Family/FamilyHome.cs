using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What families need from the games that run a settlement, which have its beds, tables and people loaded.
    ///
    /// The game that holds the stone leaves on it, for the server: that somebody was there today, how many beds are free for a
    /// child, how many may work there, and which children had a meal. Children eat once a day, from the dining tables
    /// or their own parents' house chest: only what you set out for people or gave their parents, never the settlement's stores.
    ///
    /// The game that runs a villager looks after a couple's beds (the same House, side by side if it can be), and calls them to
    /// their wedding.
    /// </summary>
    internal static class FamilyHome
    {
        internal static readonly int K_House = "vlg_fam_house".GetStableHashCode(); // on a villager: the House their bed is in, by its place
        internal static readonly int K_Fresh = "vlg_fam_fresh".GetStableHashCode(); // on a villager: just grown up, with nothing yet
        private static readonly int K_Seen = "vlg_fam_seen".GetStableHashCode();    // on the stone, all of these: when somebody's game last ran it
        private static readonly int K_Beds = "vlg_fam_beds".GetStableHashCode();
        private static readonly int K_Places = "vlg_fam_places".GetStableHashCode();
        private static readonly int K_Fed = "vlg_fam_fed".GetStableHashCode();      // "day|id,id"
        private static readonly int K_Feast = "vlg_fam_feast".GetStableHashCode();  // the last wedding a feast was asked for

        private static float s_at;

        internal static void ResetWorld() { s_at = 0f; s_near = 0f; s_nearDay = -1; }

        private static double Now => ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;
        private static double DayLength => EnvMan.instance != null && EnvMan.instance.m_dayLengthSec > 0 ? EnvMan.instance.m_dayLengthSec : 1800.0;
        private static int WorldDay => EnvMan.instance != null ? EnvMan.instance.GetDay() : 0;

        /// <summary>The server's side: what the stone says.</summary>
        internal static HomeFact Read(ZDO stone, int worldDay)
        {
            var h = new HomeFact
            {
                Lived = Now - stone.GetLong(K_Seen, long.MinValue / 2) < DayLength * 0.9, FreeBeds = stone.GetInt(K_Beds, 0), Places = stone.GetInt(K_Places, 0),
            };
            string[] f = stone.GetString(K_Fed, "").Split('|');
            if (f.Length == 2 && int.TryParse(f[0], out int day) && day >= worldDay - 1)
                foreach (string id in f[1].Split(',')) if (long.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out long child)) h.Fed.Add(child);
            return h;
        }

        // ---------- the stone's game ----------

        internal static void Tick()
        {
            if (Time.time < s_at) return;
            s_at = Time.time + 10f;
            if (!Families.On || ZNet.instance == null || EnvMan.instance == null) return;
            foreach (SettlementBanner b in SettlementBanner.All)
            {
                if (b == null || b.NView == null || !b.NView.IsValid() || !b.NView.IsOwner() || !Kept.Ready) continue;
                if (!Net.AreaLoaded(b.transform.position, 20f)) continue; // still being made: its people may not be here yet
                try { Look(b); }
                catch (Exception e) { VLog.Once("familyhome", "Couldn't look after a settlement's families: " + e.Message); }
            }
        }

        private static void Look(SettlementBanner b)
        {
            ZDO z = b.NView.GetZDO();
            List<Villager> workers = Tiers.Workers(b);
            if (workers.Count == 0) return;
            long now = (long)Now;
            if (now - z.GetLong(K_Seen, long.MinValue / 2) >= 60L) z.Set(K_Seen, now);

            string home = Families.HomeKey(b.transform.position);
            Settlement s = Settlement.For(b.transform.position, b.Range);
            int beds = 0;
            foreach (Bed bed in s.PiecesWith<Bed>()) if (IsFree(bed) && HouseOf(bed) != null) beds++;
            if (Families.Ready) beds -= Families.Book.YoungAt(home).Count(p => !Villager.Instances.Any(v => v && v.IsChild && Bonds.Id(v) == p.Id && !Houses.BedId(v).IsNone()));
            Set(z, K_Beds, Mathf.Max(0, beds));
            Set(z, K_Places, Mathf.Max(0, Tiers.WorkerCap(Tiers.Of(b)) - Party.PlacesKept(b.transform.position))); // the server counts who fills them

            if (Families.Ready && Routine.DayFraction() >= 0.4f) Meals(b, z, s, home);
            WeddingFeast(b, z, home);
        }

        private static void Set(ZDO z, int key, int value) { if (z.GetInt(key, 0) != value) z.Set(key, value); }

        /// <summary>From late morning: each child who hasn't eaten today has something, if there is something for them.</summary>
        private static void Meals(SettlementBanner b, ZDO z, Settlement s, string home)
        {
            List<FamilyPerson> children = Families.Book.YoungAt(home);
            if (children.Count == 0) return;
            string[] f = z.GetString(K_Fed, "").Split('|');
            var fed = new HashSet<string>(f.Length == 2 && f[0] == WorldDay.ToString(CultureInfo.InvariantCulture) ? f[1].Split(',') : new string[0]);
            bool more = false;
            foreach (FamilyPerson p in children)
            {
                string id = p.Id.ToString(CultureInfo.InvariantCulture);
                if (fed.Contains(id) || FamilyRules.StageOf(p.Age, Families.ChildDays) == FamilyRules.Stage.Baby || !Meal(b, s, p)) continue;
                fed.Add(id);
                more = true;
            }
            if (more) z.Set(K_Fed, WorldDay.ToString(CultureInfo.InvariantCulture) + "|" + string.Join(",", fed.Where(x => x.Length > 0).ToArray()));
        }

        /// <summary>
        /// The plainest food there is, from a dining table, else from the chest of their mother or father, one who's out on a trip
        /// too. The rules for tables hold: what's set aside or kept back stays, and so does a feast.
        /// </summary>
        private static bool Meal(SettlementBanner b, Settlement s, FamilyPerson p)
        {
            var from = new List<Container>(DiningTable.In(s, b.transform.position, b.Range));
            foreach (long parent in new[] { p.Mother, p.Father })
            {
                Container own = Bonds.Find(parent) is Villager v ? Houses.ChestOf(v)
                    : Families.Book.Find(parent) is FamilyPerson out_ && !out_.Player && out_.Home == p.Home ? Net.Find<Container>(Kept.ChestOfOne(out_.Name, b.transform.position)) : null;
                if (own != null && ChestUtil.IsUsableChest(own) && !ChestUtil.IsOpen(own) && !from.Contains(own)) from.Add(own);
            }
            foreach (Container c in from)
            {
                if (c == null || c.GetInventory() == null) continue;
                Settlement limits = StockControl.Guarding(c);
                bool May(ItemDrop.ItemData it) => ItemUtil.IsFood(it) && !Feasts.IsFeast(it) && !Pickup.Reserved(it) && (limits == null || StockControl.MayUse(limits, it));
                ItemDrop.ItemData food = c.GetInventory().GetAllItems().Where(May).OrderBy(it => it.m_shared.m_food).FirstOrDefault();
                if (food == null || !ChestUtil.Claim(c)) continue;
                food = c.GetInventory().GetAllItems().Where(May).OrderBy(it => it.m_shared.m_food).FirstOrDefault(); // as it is now that it's ours
                if (food == null) continue;
                c.GetInventory().RemoveItem(food, 1);
                return true;
            }
            return false;
        }

        /// <summary>A wedding makes a feast due, as a boss's fall does.</summary>
        private static void WeddingFeast(SettlementBanner b, ZDO z, string home)
        {
            FamilyBook book = Families.Book;
            if (!Families.Ready || book.Wedding == 0L || !Feasts.On) return;
            FamilyCouple c = book.CoupleOf(book.Wedding);
            if (c == null || c.Stage != FamilyCouple.Step.Married || book.Find(c.A)?.Home != home || z.GetLong(K_Feast, 0L) == c.A + c.Since) return;
            z.Set(K_Feast, c.A + c.Since);
            z.Set(Feasts.K_Boss, true);
        }

        // ---------- beds ----------

        internal static RoleSign HouseOf(Bed bed)
        {
            RoleSign h = bed ? Houses.HomeBuildingAt(bed.transform.position) : null;
            return h != null && h.CurrentRole == RoleSign.Role.House ? h : null;
        }

        private static bool IsFree(Bed bed) => bed && !Houses.PlayerOwned(bed) && Houses.SleeperOf(Houses.IdOf(bed)) == null;

        /// <summary>The free bed nearest this spot, in this House or (null) any.</summary>
        internal static Bed FreeBedNear(Villager v, Vector3 at, RoleSign house, float within = float.MaxValue)
        {
            if (!Kept.Ready) return null;
            Bed best = null;
            float bestD = within;
            foreach (Bed bed in Settlement.For(v.Center, v.Radius).PiecesWith<Bed>())
            {
                if (!bed) continue;
                float d = Vector3.Distance(bed.transform.position, at);
                if (d >= bestD) continue;
                RoleSign h = HouseOf(bed);
                if (h == null || (house != null && h != house) || !IsFree(bed)) continue;
                best = bed;
                bestD = d;
            }
            return best;
        }

        /// <summary>Married to someone who lives here too: they'd rather sleep by them than where they work.</summary>
        internal static bool KeepsBed(Villager v) => Families.SpouseHere(v) is Villager s && HouseOf(Houses.BedOf(v)) is RoleSign h && HouseOf(Houses.BedOf(s)) == h;

        /// <summary>
        /// Brings a couple's beds together. One of the two moves at a time, the one with the higher id if it can be that one, so
        /// they never swap. A bed you gave somebody is theirs: the other comes to them, or they stay as you put them.
        /// </summary>
        private static void Together(Villager v)
        {
            Villager s = Families.SpouseHere(v);
            if (s == null || !Kept.Ready || !VillagerConfig.Houses.Value || v.InCombat) return;
            Bed mine = Houses.BedOf(v), theirs = Houses.BedOf(s);
            if (theirs == null || Houses.Placed(v)) return;
            RoleSign here = HouseOf(mine), there = HouseOf(theirs);
            bool first = Bonds.Id(v) > Bonds.Id(s) || Houses.Placed(s);
            if (here != null && here == there)
            {
                float apart = Vector3.Distance(mine.transform.position, theirs.transform.position);
                if (first && apart > 3f && FreeBedNear(v, theirs.transform.position, there, 2.6f) is Bed beside) Houses.SetHome(v, beside);
                return;
            }
            if (first)
            {
                if (there != null && FreeBedNear(v, theirs.transform.position, there) is Bed with) { Houses.SetHome(v, with); return; }
                if (here != null && FreeBedNear(s, mine.transform.position, here) != null && !Houses.Placed(s)) return; // they'll come to me
                // a House with room for both
                foreach (IGrouping<RoleSign, Bed> h in Settlement.For(v.Center, v.Radius).PiecesWith<Bed>().Where(IsFree).GroupBy(HouseOf))
                    if (h.Key != null && h.Count() >= 2 && !Houses.Placed(s)) { Houses.SetHome(v, h.First()); return; }
                return;
            }
            // the other can't come to me: I go to them, if there's a bed
            if (there != null && (here == null || FreeBedNear(s, mine.transform.position, here) == null) && FreeBedNear(v, theirs.transform.position, there) is Bed bed) Houses.SetHome(v, bed);
        }

        // ---------- a villager's own game ----------

        /// <summary>Every 10 s, for somebody hired.</summary>
        internal static void RunnerTick(Villager v)
        {
            if (!Families.On || !v.IsRunHere) return;
            if (v.Zdo.GetBool(K_Fresh, false) && v.HasPackLink && v.PackReady)
            {
                v.Zdo.Set(K_Fresh, false);
                v.GiveFirstThings();
            }
            if (!Expedition.IsAway(v)) Families.HearNews(v);
            if (v.CurrentMode != Villager.Mode.Work || !v.HasHome) return;
            ZDOID id = Houses.BedId(v);
            Bed bed = Houses.BedOf(v);
            if (id.IsNone() || bed != null)
            {
                RoleSign h = HouseOf(bed);
                int house = h != null ? Families.HomeKey(h.transform.position).GetStableHashCode() : 0;
                if (v.Zdo.GetInt(K_House, 0) != house) v.Zdo.Set(K_House, house);
            }
            if (!Families.Ready) return;
            Together(v);
            CallWedding(v);
            Fond(v);
        }

        private static float s_calledAt;

        /// <summary>Out on a trip, or told to go on one: the wedding waits.</summary>
        private static bool Going(Villager v) => Expedition.IsAway(v) || TripOrders.Has(v);

        /// <summary>It's the evening of their wedding: finds the place, and has the server call everyone.</summary>
        private static void CallWedding(Villager v)
        {
            FamilyBook book = Families.Book;
            FamilyCouple c = book.CoupleOf(Bonds.Id(v));
            if (c == null || c.A != Bonds.Id(v) || book.Wedding != 0L || !FamilyLife.WeddingDue(c, Families.Today) || !Families.HourFor(c) || Time.time < s_calledAt) return;
            if (v.InCombat || v.IsDown || RaidAlarm.On(v.Center, v.Radius) || Going(v)) return;
            if (book.Find(c.B)?.Player == true) { if (!Players.TryFind(c.B, out Vector3 you) || Vector3.Distance(you, v.Center) > v.Radius + 20f) return; }
            else if (!(Bonds.Find(c.B) is Villager other) || other.IsDown || other.CurrentMode != Villager.Mode.Work || Going(other)) return;
            s_calledAt = Time.time + 15f;
            Families.Ask(Families.Do.Gather, c.A, "", Weddings.Place(v));
        }

        private static readonly Dictionary<long, float> s_fondAt = new Dictionary<long, float>();

        /// <summary>Now and then of an evening, or in passing: a kiss blown, a word.</summary>
        private static void Fond(Villager v)
        {
            FamilyCouple c = Families.CoupleOf(v);
            if (c == null || c.Quarrel >= 0 || v.InCombat || v.m_pose.LyingDown || Social.Occupied(v)) return;
            Villager o = Bonds.Find(c.Other(Bonds.Id(v)));
            if (o == null || o.IsDown || Vector3.Distance(o.transform.position, v.transform.position) > 5f) return;
            long id = Bonds.Id(v);
            if (s_fondAt.TryGetValue(id, out float at) && Time.time < at) return;
            s_fondAt[id] = Time.time + UnityEngine.Random.Range(120f, 300f);
            if (!Social.Heard(v.transform.position)) return;
            if (Social.Standing(v)) { v.TurnTo(o.transform.position); Emotes.Play(v, UnityEngine.Random.value < 0.5f ? "blowkiss" : "loveyou|blowkiss"); }
            if (UnityEngine.Random.value < 0.5f) Speech.Chat(v, string.Format(FamilyLines.Pick(c.Stage == FamilyCouple.Step.Married ? FamilyLines.Married : FamilyLines.Sweet, UnityEngine.Random.Range(0, 1000)), o.VName));
        }

        // ---------- your own game ----------

        private static float s_near, s_nearAt, s_callAt;
        private static int s_nearDay = -1;

        /// <summary>Time spent near the one you court or are married to counts once a day. And you're told where your wedding is.</summary>
        internal static void PlayerTick()
        {
            Player p = Player.m_localPlayer;
            if (p == null || !Families.Ready || Time.time < s_nearAt) return;
            s_nearAt = Time.time + 2f;
            FamilyCouple c = Families.Book.CoupleOf(p.GetPlayerID());
            if (c == null) return;
            if (Families.Book.Wedding == c.A && c.Stage == FamilyCouple.Step.Betrothed && Time.time >= s_callAt)
            {
                s_callAt = Time.time + 12f;
                float away = Vector3.Distance(p.transform.position, Families.WeddingPlace);
                if (away > 6f) p.Message(MessageHud.MessageType.Center, $"{Families.Book.NameOf(c.A)} waits for you: {CompassWords.Way(Families.WeddingPlace.x - p.transform.position.x, Families.WeddingPlace.z - p.transform.position.z)}");
            }
            int today = Families.Today;
            if (c.Near == today || s_nearDay == today) return;
            Villager v = Bonds.Find(c.A);
            if (v == null || Vector3.Distance(v.transform.position, p.transform.position) > 8f) return;
            s_near += 2f;
            if (s_near < 120f) return;
            s_near = 0f;
            s_nearDay = today;
            Families.Ask(Families.Do.Near, c.A);
        }
    }
}
