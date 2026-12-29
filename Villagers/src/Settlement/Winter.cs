using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Winter's hardship (SettlementWinter, off by default; needs the Seasons mod). Every winter morning each house somebody
    /// sleeps in burns firewood from the settlement's chests, and is warm for the day if it has a fire inside. Those who go
    /// cold or hungry for days fall ill, then die. The arithmetic is in WinterRules.
    ///
    /// Kept in one book on the settlement stone (vlg_winter) and written only by the game that holds the stone, which has the
    /// settlement's people, houses and chests loaded. Every other game reads the book: that's how the one that runs a villager
    /// knows they're ill. Only days somebody lived there count, so nobody comes home to a winter they never played.
    ///
    /// Who it leaves alone: children (they only keep a house lived in), whoever is out on a trip or at sea, companions with
    /// you, strangers at the inn, and the people of another mod's villages.
    /// </summary>
    internal static class Winter
    {
        internal const string DieRpc = "VLG_WinterDeath";
        private static readonly int K_Book = "vlg_winter".GetStableHashCode();
        private const string Wood = "Wood";
        private const float Every = 10f;

        private static float s_at;

        private class Seen { public string Text; public WinterRules.Book Book; public double LookAt; }
        private static readonly Dictionary<SettlementBanner, Seen> s_books = new Dictionary<SettlementBanner, Seen>();
        private static readonly Dictionary<RoleSign, KeyValuePair<float, bool>> s_fires = new Dictionary<RoleSign, KeyValuePair<float, bool>>();

        internal static void ResetWorld() { s_at = 0f; s_books.Clear(); s_fires.Clear(); }

        public static bool Wanted => VillagerConfig.SettlementWinter != null && VillagerConfig.SettlementWinter.Value;

        /// <summary>The setting is on and Seasons says what day it is.</summary>
        public static bool On(out YearRules.Now now)
        {
            now = default(YearRules.Now);
            return Wanted && Seasons.Year(out now, out _);
        }

        internal static WinterRules.Amounts Amounts => WinterRules.Amounts.Of(VillagerConfig.WinterSickDays.Value, VillagerConfig.WinterDeathDays.Value,
            VillagerConfig.WinterDeaths.Value, VillagerConfig.WinterDeathsADay.Value, EnvMan.instance != null && EnvMan.instance.m_dayLengthSec > 0 ? EnvMan.instance.m_dayLengthSec : 1800.0);

        internal static int WoodEach => Mathf.Clamp(VillagerConfig.WinterWood.Value, 0, 500);
        private static double Clock => ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;

        // ---------- the book ----------

        private static Seen SeenOf(SettlementBanner b)
        {
            if (!s_books.TryGetValue(b, out Seen k)) s_books[b] = k = new Seen { LookAt = -1.0 };
            string text = b.NView != null && b.NView.IsValid() ? b.NView.GetZDO().GetString(K_Book, "") : "";
            if (k.Book == null || !string.Equals(k.Text, text, StringComparison.Ordinal)) { k.Text = text; k.Book = WinterRules.Book.Read(text); }
            return k;
        }

        /// <summary>As it stands on the stone. Read it, never change it: only the stone's game does.</summary>
        internal static WinterRules.Book BookOf(SettlementBanner b) => b != null ? SeenOf(b).Book : new WinterRules.Book();

        private static void Save(SettlementBanner b, Seen k)
        {
            string text = k.Book.Write();
            if (text == k.Text) return;
            k.Text = text;
            b.NView.GetZDO().Set(K_Book, text);
        }

        // ---------- houses ----------

        internal class House
        {
            public string Key;
            public RoleSign Sign;
            public readonly List<Villager> People = new List<Villager>();
            public bool Fire;
        }

        private static string KeyOf(RoleSign s)
        {
            Vector3 p = s.transform.position;
            return p.x.ToString("0", CultureInfo.InvariantCulture) + "_" + p.y.ToString("0", CultureInfo.InvariantCulture) + "_" + p.z.ToString("0", CultureInfo.InvariantCulture);
        }

        /// <summary>Not at home: on a trip, at sea, or on the way there. Nobody's cold bed is held against them.</summary>
        private static bool Out(Villager v) => Expedition.IsAway(v) || ShipVoyage.Aboard(v, out _);

        /// <summary>The settlement's workers who are at home, and its children who are seen about.</summary>
        private static List<Villager> AtHome(SettlementBanner b)
        {
            List<Villager> l = Tiers.Workers(b).Where(v => !v.IsChild && !v.IsResident && !Out(v)).ToList();
            foreach (Villager v in Villager.Instances) if (v && v.IsChild && v.HasHome && Vector3.Distance(v.HomePos, b.transform.position) < 3f) l.Add(v);
            return l;
        }

        /// <summary>The buildings somebody sleeps in tonight.</summary>
        internal static List<House> LivedIn(SettlementBanner b)
        {
            var l = new List<House>();
            foreach (Villager v in AtHome(b))
            {
                RoleSign s = SleepsIn(v);
                if (s == null) continue;
                House h = l.Find(x => x.Sign == s);
                if (h == null) l.Add(h = new House { Key = KeyOf(s), Sign = s, Fire = HasFire(s) });
                h.People.Add(v);
            }
            return l;
        }

        private static RoleSign SleepsIn(Villager v)
        {
            Bed bed = Houses.BedOf(v);
            return bed != null ? Houses.BedBuildingAt(bed.transform.position) : null;
        }

        /// <summary>A hearth, a campfire or whatever else warms a room, burning or not. Torches and lamps don't.</summary>
        internal static bool HasFire(RoleSign s)
        {
            if (s == null) return false;
            if (s_fires.TryGetValue(s, out KeyValuePair<float, bool> had) && Time.time < had.Key) return had.Value;
            bool fire = FireOf(s) != null;
            s_fires[s] = new KeyValuePair<float, bool>(Time.time + 10f, fire);
            return fire;
        }

        internal static Fireplace FireOf(RoleSign s)
        {
            if (s == null) return null;
            foreach (Piece p in s.PiecesInside())
            {
                Fireplace f = p ? p.GetComponent<Fireplace>() : null;
                if (f == null) continue;
                string n = p.gameObject.name.ToLowerInvariant();
                if (n.Contains("torch") || n.Contains("sconce") || n.Contains("candle") || n.Contains("lantern") || n.Contains("lamp")) continue;
                foreach (EffectArea a in f.GetComponentsInChildren<EffectArea>(true)) if ((a.m_type & EffectArea.Type.Heat) != 0) return f;
            }
            return null;
        }

        /// <summary>Beds are handed out at all: without that nobody has a house to be cold in.</summary>
        private static bool Housed => VillagerConfig.Houses.Value;

        private static bool IsWarm(WinterRules.Book k, RoleSign s) =>
            s != null && HasFire(s) && (k.Burnt.TryGetValue(KeyOf(s), out int wood) ? wood : 0) >= WoodEach;

        // ---------- how one villager is ----------

        private static bool Ask(Villager v, out YearRules.Now now, out SettlementBanner b)
        {
            b = null;
            if (!On(out now) || v == null || !v.IsValid || v.CurrentMode != Villager.Mode.Work || v.IsChild || v.IsResident) return false;
            b = Tiers.HomeOf(v);
            return b != null;
        }

        /// <summary>It's winter and there's no warm bed for them at home.</summary>
        public static bool IsCold(Villager v)
        {
            if (!Housed || !Ask(v, out YearRules.Now now, out SettlementBanner b) || now.Season != YearRules.Winter || Out(v)) return false;
            if (!Houses.BedId(v).IsNone() && Houses.BedOf(v) == null) return false; // their bed isn't loaded here: nobody can say
            return !IsWarm(BookOf(b), SleepsIn(v));
        }

        /// <summary>Their hardship, and what the last day added.</summary>
        internal static WinterRules.Body HardshipOf(Villager v) => Ask(v, out _, out SettlementBanner b) ? BookOf(b).Of(Bonds.Id(v)) : null;

        public static bool IsSick(Villager v)
        {
            WinterRules.Body k = HardshipOf(v);
            return k != null && WinterRules.IsSick(k.Points, Amounts);
        }

        private static bool IsGrave(Villager v)
        {
            WinterRules.Body k = HardshipOf(v);
            return k != null && WinterRules.IsGrave(k.Points, Amounts);
        }

        /// <summary>
        /// Too ill to work now: from noon on, or all day for those near death. A cook works mornings to the last, or nobody would
        /// have a meal to get better on.
        /// </summary>
        public static bool Rests(Villager v)
        {
            if (!Wanted || !IsSick(v)) return false;
            return Routine.DayFraction() >= 0.5f || (IsGrave(v) && !v.Holds(Villager.JobType.Cook));
        }

        /// <summary>Doesn't wake rested: the bed was cold, or they're ill.</summary>
        public static bool SleptBadly(Villager v) => Wanted && (IsCold(v) || IsSick(v));

        /// <summary>Wounds close half as fast while ill.</summary>
        public static float Heals(Villager v) => Wanted && IsSick(v) ? 0.5f : 1f;

        /// <summary>What winter takes from their happiness, as lines of its make-up.</summary>
        public static IEnumerable<KeyValuePair<string, float>> Unhappy(Villager v)
        {
            if (!Wanted) yield break;
            if (IsCold(v)) yield return new KeyValuePair<string, float>("cold house", -Mathf.Clamp(VillagerConfig.WinterColdUnhappiness.Value, 0f, 50f));
            if (IsSick(v)) yield return new KeyValuePair<string, float>("ill", -10f);
        }

        /// <summary>By the fire at home if there is one, else by their bed. Null: neither.</summary>
        internal static Vector3? Hearth(Villager v)
        {
            Fireplace f = FireOf(SleepsIn(v));
            if (f != null) return f.transform.position;
            Bed bed = Houses.BedOf(v);
            return bed != null ? bed.transform.position : (Vector3?)null;
        }

        // ---------- the stone's game ----------

        internal static void Tick()
        {
            if (Time.time < s_at) return;
            s_at = Time.time + Every;
            if (!On(out YearRules.Now now) || ZNet.instance == null) return;
            foreach (SettlementBanner gone in s_books.Keys.Where(x => !x).ToList()) s_books.Remove(gone);
            foreach (RoleSign gone in s_fires.Keys.Where(x => !x).ToList()) s_fires.Remove(gone);
            foreach (SettlementBanner b in SettlementBanner.All)
            {
                if (b == null || b.NView == null || !b.NView.IsValid() || !b.NView.IsOwner() || !Kept.Ready) continue;
                if (!Net.AreaLoaded(b.transform.position, Mathf.Min(b.Range, 64f))) continue; // its houses and chests aren't here yet (a player never has all of a big one)
                try { Look(b, now); }
                catch (Exception e) { VLog.Once("winter", "Couldn't look after a settlement's winter: " + e.Message); }
            }
        }

        private static void Look(SettlementBanner b, YearRules.Now now)
        {
            Seen seen = SeenOf(b);
            WinterRules.Book k = seen.Book;
            bool winter = now.Season == YearRules.Winter;
            if (k.First < 0) k.First = now.World;
            bool counts = winter && !Spared(k, now);
            if (k.Day != now.World || k.Winter != counts)
            {
                bool care = StewardJob.Present(b.transform.position, b.Range);
                Morning(b, k, WinterRules.Turn(k, now.World, counts, care, Amounts));
            }

            List<Villager> people = AtHome(b);
            bool lived = people.Count > 0 && Year.SomebodyIn(b);
            if (winter) Burn(b, k);
            if (Clock >= seen.LookAt + 60.0 || Clock < seen.LookAt) // one look a minute, however the clock jumps at night
            {
                seen.LookAt = Clock;
                if (counts && lived)
                {
                    k.Lived++;
                    foreach (Villager v in people)
                    {
                        long id = Bonds.Id(v);
                        if (v.IsChild || id == 0L) continue;
                        k.See(id, VillagerConfig.WorkersNeedFood.Value && v.m_food.IsHungry, IsCold(v));
                    }
                }
            }
            if (lived && !winter && k.Told != now.World && now.Season == YearRules.Fall && YearRules.DaysUntil(now, YearRules.Winter) <= VillagerConfig.WinterWarnDays.Value)
            {
                k.Told = now.World;
                Forewarn(b, now);
            }
            Save(b, seen);
        }

        /// <summary>The settlement's first winter came too soon to be ready for: it's cold, but nobody falls ill.</summary>
        internal static bool Spared(WinterRules.Book k, YearRules.Now now) =>
            WinterRules.Spared(k.First < 0 ? now.World : k.First, now.Season == YearRules.Winter ? now.Began : now.World + YearRules.DaysUntil(now, YearRules.Winter), now.LengthOf(YearRules.Fall));

        /// <summary>Firewood for the houses that haven't had today's, those with somebody ill in them first.</summary>
        private static void Burn(SettlementBanner b, WinterRules.Book k)
        {
            int each = WoodEach;
            if (each <= 0) return;
            int Had(House h) => k.Burnt.TryGetValue(h.Key, out int n) ? n : 0;
            List<House> cold = LivedIn(b).Where(h => h.Fire && Had(h) < each)
                .OrderByDescending(h => h.People.Max(v => k.Of(Bonds.Id(v))?.Points ?? 0)).ThenByDescending(h => h.People.Count).ToList();
            if (cold.Count == 0) return;
            Settlement s = Settlement.For(b.transform.position, b.Range);
            foreach (House h in cold)
            {
                int want = WinterRules.ToBurn(each, Had(h), Spare(s));
                if (want <= 0) break;
                int took = Take(s, want, true);
                if (took <= 0) break; // the chests change hands first: at the next look
                k.Burnt[h.Key] = Had(h) + took;
            }
        }

        /// <summary>The wood there is to burn: in chests nobody has open, over what the Stock tab keeps back.</summary>
        private static int Spare(Settlement s)
        {
            int n = 0;
            foreach (Container c in s.Chests()) n += Count(c);
            return Mathf.Min(n, StockControl.SpareOf(s, Wood));
        }

        private static int Count(Container c)
        {
            int n = 0;
            if (c == null || c.GetInventory() == null) return 0;
            foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems()) if (!Pickup.Reserved(it) && ItemUtil.PrefabName(it) == Wood) n += it.m_stack;
            return n;
        }

        private static int Take(Settlement s, int want, bool wait)
        {
            int got = 0;
            foreach (Container c in s.Chests().ToList())
            {
                if (got >= want) break;
                if (Count(c) <= 0 || !ChestUtil.Claim(c, wait)) continue;
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems().Where(i => !Pickup.Reserved(i) && ItemUtil.PrefabName(i) == Wood).ToList())
                {
                    int n = Mathf.Min(it.m_stack, want - got);
                    if (n <= 0) break;
                    c.GetInventory().RemoveItem(it, n);
                    got += n;
                }
            }
            if (got > 0) s.StockChanged();
            return got;
        }

        // ---------- mornings ----------

        private static void Morning(SettlementBanner b, WinterRules.Book k, WinterRules.Verdict v)
        {
            if (!v.Counted) return;
            if (v.Good != 0) Reputation.WinterDay(b, v.Good > 0);
            string place = b.NameOr("Settlement");
            var loud = new List<string>();
            foreach (WinterRules.Body x in v.Dies)
            {
                Villager w = Bonds.Find(x.Id);
                if (w == null || w.CurrentMode != Villager.Mode.Work) continue;
                string of = Why(x);
                x.Points = 0; // raised, they start afresh
                loud.Add($"{w.VName} died of {of}");
                Reputation.WinterDeath(b);
                w.m_nview.InvokeRPC(DieRpc, of);
            }
            WinterRules.Amounts a = Amounts;
            foreach (WinterRules.Body x in v.Worse.OrderByDescending(x => x.Points))
            {
                string name = NameOf(x);
                int left = WinterRules.DaysLeft(x.Points, x.Gain, a);
                if (name.Length > 0 && WinterRules.IsGrave(x.Points, a))
                    loud.Add(left == 1 ? $"{name} may die tomorrow: {Why(x)}" : left > 1 ? $"{name} may die in {left} days: {Why(x)}" : $"{name} is very ill: {Why(x)}");
            }
            foreach (WinterRules.Body x in v.Fell) if (NameOf(x) is string name && name.Length > 0) loud.Add($"{name} fell ill: {Why(x)}");
            if (loud.Count > 0) Year.Tell(b, string.Join("\n", loud.Take(4).ToArray()) + (loud.Count > 4 ? $"\n{loud.Count - 4} more: see the Year page" : ""), true);
            if (v.Suffered > 0) Year.Tell(b, $"{place}: {(v.Cold > 0 ? v.Cold + " cold" : "")}{(v.Cold > 0 && v.Hungry > 0 ? ", " : "")}{(v.Hungry > 0 ? v.Hungry + " hungry" : "")} yesterday", false);
        }

        private static string NameOf(WinterRules.Body x) => Bonds.Find(x.Id)?.VName ?? "";

        internal static string Why(WinterRules.Body x) => x.WasCold && x.WasHungry ? "cold and hunger" : x.WasHungry ? "hunger" : "cold";

        private static void Forewarn(SettlementBanner b, YearRules.Now now)
        {
            Store s = StoreOf(b, now);
            var lacks = new List<string>();
            if (s.Wood < s.WoodNeed) lacks.Add($"{s.WoodNeed - s.Wood} wood");
            if (s.Food < s.FoodNeed) lacks.Add($"{s.FoodNeed - s.Food} food");
            if (s.NoFire.Count > 0) lacks.Add($"a fire in {s.NoFire.Count} house{(s.NoFire.Count == 1 ? "" : "s")}");
            if (s.NoBed > 0) lacks.Add($"{s.NoBed} bed{(s.NoBed == 1 ? "" : "s")}");
            if (lacks.Count == 0) return;
            int days = YearRules.DaysUntil(now, YearRules.Winter);
            Year.Tell(b, $"{b.NameOr("Settlement")}: winter {(days == 1 ? "tomorrow" : $"in {days} days")}\nStill needs {string.Join(", ", lacks.ToArray())}", true);
        }

        /// <summary>On the game that runs them.</summary>
        internal static void RPC_Die(Villager v, string of)
        {
            if (!v.IsRunHere || !Wanted || !VillagerConfig.WinterDeaths.Value || v.IsChild || v.IsResident || v.CurrentMode != Villager.Mode.Work || Out(v)) return;
            v.DiedOf = of ?? "";
            KnockOut.Finish(v);
        }

        // ---------- the stores ----------

        internal class Store
        {
            /// <summary>Days of winter to get through: what's left of it, or all of the next one.</summary>
            public int Days;
            public int Houses, Wood, WoodNeed, WoodKept, Food, FoodNeed, NoBed;
            public readonly List<House> NoFire = new List<House>(), Lived = new List<House>();
        }

        /// <summary>What the settlement has and needs for winter, counted anew.</summary>
        internal static Store StoreOf(SettlementBanner b, YearRules.Now now)
        {
            bool winter = now.Season == YearRules.Winter;
            var r = new Store { Days = winter ? now.Left : now.LengthOf(YearRules.Winter) };
            Settlement s = Settlement.For(b.transform.position, b.Range);
            if (Housed) r.Lived.AddRange(LivedIn(b));
            r.NoFire.AddRange(r.Lived.Where(h => !h.Fire));
            r.Houses = r.Lived.Count;
            r.WoodNeed = WinterRules.WoodFor(r.Houses, WoodEach, r.Days);
            if (winter) { WinterRules.Book k = BookOf(b); r.WoodNeed -= r.Lived.Sum(h => Mathf.Min(WoodEach, k.Burnt.TryGetValue(h.Key, out int n) ? n : 0)); }

            foreach (Container c in s.Chests().Concat(s.OpenChests())) { r.Wood += Count(c); r.Food += Meals(c); }
            foreach (DiningTable t in DiningTable.All) if (t && t.Box != null && s.Contains(t.transform.position) && !s.IsWarded(t.Box)) r.Food += Meals(t.Box);
            int spare = StockControl.SpareOf(s, Wood);
            if (spare < r.Wood) { r.WoodKept = r.Wood - spare; r.Wood = spare; }

            // people, those out on a trip too: they're back for some of it, and their crew packs from the same chests
            List<Villager> workers = Tiers.Workers(b).Where(v => !v.IsChild && !v.IsResident).ToList();
            float each = 3f / Mathf.Max(0.1f, VillagerConfig.FoodDurationMultiplier.Value);
            r.FoodNeed = VillagerConfig.WorkersNeedFood.Value ? Mathf.CeilToInt(workers.Count * each * r.Days) : 0;
            if (Families.Ready) r.FoodNeed += Families.Book.YoungAt(Families.HomeKey(b.transform.position)).Count * r.Days;
            if (Housed) r.NoBed = workers.Count(v => !Out(v) && Houses.BedId(v).IsNone());
            return r;
        }

        private static int Meals(Container c)
        {
            int n = 0;
            if (c == null || c.GetInventory() == null) return 0;
            foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems()) if (ItemUtil.IsFood(it) && !Feasts.IsFeast(it)) n += it.m_stack;
            return n;
        }

        // ---------- days away ----------

        /// <summary>The share of these days away that weren't winter: what a farmer's field gives for them. 1 with winter off.</summary>
        internal static float Growing(float days)
        {
            if (days <= 0f || !On(out YearRules.Now now)) return 1f;
            return Mathf.Clamp01(1f - YearRules.DaysIn(now, YearRules.Winter, days, DayPart) / days);
        }

        /// <summary>How far today is, from morning to morning.</summary>
        private static float DayPart => Mathf.Repeat(Routine.DayFraction() - 0.15f, 1f);

        /// <summary>The firewood burned on whole winter days away. It's gone from the stores; nobody was cold, whatever there was.</summary>
        internal static int AwayWood(SettlementBanner b, Settlement s, float days)
        {
            if (!On(out YearRules.Now now) || WoodEach <= 0) return 0;
            int whole = Mathf.FloorToInt(YearRules.DaysIn(now, YearRules.Winter, days, DayPart) + 0.01f);
            int want = whole > 0 ? whole * WoodEach * LivedIn(b).Count(h => h.Fire) : 0;
            want = Mathf.Min(want, Spare(s));
            return want > 0 ? Take(s, want, false) : 0;
        }

        // ---------- vlg_year, for testing ----------

        internal static string Report(SettlementBanner b, YearRules.Now now)
        {
            WinterRules.Book k = BookOf(b);
            Store s = StoreOf(b, now);
            var l = new List<string>
            {
                $"Winter: {s.Houses} houses, wood {s.Wood}/{s.WoodNeed}, food {s.Food}/{s.FoodNeed}, no fire in {s.NoFire.Count}, no bed for {s.NoBed}. Known since day {k.First}{(Spared(k, now) ? ", so the next one harms nobody" : "")}.",
                $"Today: {k.Lived} of {Amounts.LeastLooks} minutes lived, houses warm: {k.Burnt.Count(x => x.Value >= WoodEach)}{(k.Winter ? "" : " (this day doesn't count)")}.",
            };
            foreach (WinterRules.Body x in k.Bodies)
                l.Add($"  {NameOf(x)}: hardship {x.Points} of {Amounts.Death}{(WinterRules.IsGrave(x.Points, Amounts) ? ", near death" : WinterRules.IsSick(x.Points, Amounts) ? ", ill" : "")}, today hungry {x.Hungry}, cold {x.Cold} of {x.Seen}");
            return string.Join("\n", l.ToArray());
        }

        /// <summary>On the stone's game, for an admin: sets somebody's hardship, or has the settlement know of winter for long enough.</summary>
        internal static void Test(SettlementBanner b, string what, long id, int number)
        {
            if (!On(out YearRules.Now now)) return;
            Seen seen = SeenOf(b);
            if (what == "ready") seen.Book.First = now.World - 100;
            else if (what == "hardship" && id != 0L) seen.Book.Set(id, Mathf.Clamp(number, 0, Amounts.Death - 1));
            Save(b, seen);
        }
    }
}
