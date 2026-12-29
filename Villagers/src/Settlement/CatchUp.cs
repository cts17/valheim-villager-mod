using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Catch-up while away. A settlement only runs while someone is near enough for the game to load it.
    /// The game that holds the banner notes the time every 10 s, from 10 s after it loads. When the banner loads again after at
    /// least CatchUpMinDays of game time, it waits for the settlement and its villagers to load (10 s to a minute), then turns the time away into a set amount
    /// of work per in-game day (CatchUpOutput, at most CatchUpMaxDays):
    ///   - each worker's job adds its daily output to the settlement chests, as far as they have room
    ///     (a job with an input, like the cook, uses that input from the chests and makes no more than it allows);
    ///   - stokers top the settlement's fires and smelters' fuel back up from the chests;
    ///   - every worker eats AwayMealsPerDay foods a day from the chests, home dishes first, and has their daily drink;
    ///   - workers found outside the settlement (stuck somewhere odd) are moved back to the banner.
    /// The settlement panel shows what happened. Only villagers run on the banner's game can be moved.
    /// </summary>
    internal static class CatchUp
    {
        internal static readonly int K_LastSeen = "vlg_lastseen".GetStableHashCode();
        internal static readonly int K_Summary = "vlg_catchup".GetStableHashCode();

        private class State { public float LoadedAt; public bool Checked; public float StampAt, LookAt; }
        private const float LoadWait = 60f; // the far side of a settlement may not load at all from where the player stands
        private static readonly Dictionary<int, State> s_states = new Dictionary<int, State>();

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_states.Clear();
        }


        private static long Now => ZNet.instance != null ? ZNet.instance.GetTime().Ticks : 0L;

        /// <summary>Called every frame by each banner.</summary>
        public static void Tick(SettlementBanner b, ZNetView nv)
        {
            if (nv == null || !nv.IsValid() || !nv.IsOwner() || ZNet.instance == null) return;
            int key = b.GetInstanceID();
            if (!s_states.TryGetValue(key, out State st))
            {
                st = new State { LoadedAt = Time.time };
                s_states[key] = st;
            }
            // Nothing is written before the check has run: on a visit shorter than that, the next one still finds the time
            // since the work was last done.
            if (!st.Checked)
            {
                float waited = Time.time - st.LoadedAt;
                if (waited < 10f || Time.time < st.LookAt) return;
                st.LookAt = Time.time + 1f;
                // In a large base the villagers and chests come in last: worked out before that, the days of those still on
                // their way were lost.
                if (waited < LoadWait && !Net.AreaLoaded(b.transform.position, b.Range)) return;
                st.Checked = true;
                long before = nv.GetZDO().GetLong(K_LastSeen, 0L); // read now: another game may have done the work meanwhile
                nv.GetZDO().Set(K_LastSeen, Now); // first, so an error below can't have the same days made up again and again
                st.StampAt = Time.time + 10f;
                if (VillagerConfig.CatchUp.Value && before > 0L) Run(b, nv, before);
                return;
            }
            if (Time.time >= st.StampAt)
            {
                st.StampAt = Time.time + 10f;
                nv.GetZDO().Set(K_LastSeen, Now);
            }
        }

        public static void Forget(SettlementBanner b) => s_states.Remove(b.GetInstanceID());

        private static float DayLength()
        {
            try { return EnvMan.instance != null && EnvMan.instance.m_dayLengthSec > 0 ? EnvMan.instance.m_dayLengthSec : 1800f; }
            catch { return 1800f; }
        }

        private static void Run(SettlementBanner b, ZNetView nv, long before)
        {
            double away = TimeSpan.FromTicks(Now - before).TotalSeconds;
            float days = (float)(away / DayLength());
            if (days < VillagerConfig.CatchUpMinDays.Value) return;
            days = Mathf.Min(days, VillagerConfig.CatchUpMaxDays.Value);

            Vector3 at = b.transform.position;
            float radius = b.Range;
            List<Villager> workers = Villager.Instances.Where(v => v != null && v.IsValid && v.CurrentMode == Villager.Mode.Work
                && v.HasHome && Vector3.Distance(v.HomePos, at) < 3f).ToList();
            if (workers.Count == 0) return;

            Settlement s = Settlement.For(at, radius);
            List<Container> chests = s.Chests();
            var made = new Dictionary<string, int>();
            var used = new Dictionary<string, int>();
            Dictionary<Villager.JobType, Output> outputs = ParseOutputs(VillagerConfig.CatchUpOutput.Value);

            float growing = Winter.Growing(days); // no field gives a crop for a winter's day

            int stokers = 0;
            // a day's work, and a third of a day's for an evening job that makes things
            var shifts = new List<KeyValuePair<Villager, KeyValuePair<Villager.JobType, float>>>();
            void Shift(Villager v, Villager.JobType job, float share) =>
                shifts.Add(new KeyValuePair<Villager, KeyValuePair<Villager.JobType, float>>(v, new KeyValuePair<Villager.JobType, float>(job, share)));
            foreach (Villager v in workers)
            {
                Shift(v, v.MainJob, 1f);
                int evening = v.Shifts.Evening;
                if (evening >= 0 && !v.EveningsOff) Shift(v, (Villager.JobType)evening, 1f / 3f);
            }
            foreach (KeyValuePair<Villager, KeyValuePair<Villager.JobType, float>> shift in shifts)
            {
                Villager v = shift.Key;
                Villager.JobType job = shift.Value.Key;
                if (job == Villager.JobType.Blacksmith) stokers++;
                if (!outputs.TryGetValue(job, out Output o)) continue;
                string item = o.Item;
                string input = o.Input;
                int inputPerDay = o.InputPerDay;
                if (item == "auto" && job == Villager.JobType.Fisher)
                {
                    // the fish whose bait the chests hold most of, one bait a fish.
                    FishSpots.Catch fc = FisherJob.BestFromChests(chests);
                    if (fc == null) continue;
                    item = fc.Fish;
                    input = fc.Bait;
                    inputPerDay = o.PerDay;
                }
                else if (item == "auto") item = BestCrop(chests);
                if (string.IsNullOrEmpty(item)) continue;
                StockItem kind = StockItems.Of(item);
                if (kind != null && kind.Crafted && !StockControl.MayMake(s, item)) continue; // not turned on
                int want = Mathf.RoundToInt(o.PerDay * days * shift.Value.Value * XpScale(v) * (job == Villager.JobType.Farmer ? growing : 1f));
                bool gathered = kind != null && !kind.Crafted;
                if (gathered && StockControl.Max(s, item) == 0) continue; // never
                if (!gathered && StockControl.Max(s, item) >= 0) { s.StockChanged(); want = Mathf.Min(want, StockControl.Room(s, item)); } // the Stock tab's maximum
                if (input != null)
                {
                    // only from chests this game may use now: from one someone has open, nothing could be taken for it
                    int have = 0;
                    foreach (Container c in chests)
                        if (CountOf(c, input) > 0 && ChestUtil.Claim(c, wait: false)) have += CountOf(c, input); // again: taking it over reads it again
                    have = Mathf.Min(have, StockControl.SpareOf(s, input));
                    want = Mathf.Min(want, have * o.PerDay / Mathf.Max(1, inputPerDay));
                }
                // gathered goes in the chests labelled for it alone, when there are any
                List<Container> labelled = gathered && ChestLabels.On ? chests.Where(c => ChestLabels.Labels(c).Contains(item)).ToList() : null;
                int put = Store(labelled != null && labelled.Count > 0 ? labelled : chests, item, want);
                if (put <= 0) continue;
                Add(made, item, put);
                if (input == null) continue;
                // what went into those that fitted, and no more
                int took = Remove(s, chests, i => ItemUtil.PrefabName(i) == input, Mathf.CeilToInt(put * inputPerDay / (float)Mathf.Max(1, o.PerDay)));
                if (took > 0) Add(used, input, took);
            }

            int fuelled = stokers > 0 ? RefuelAll(s, chests) : 0;

            int meals = 0;
            Func<ItemDrop.ItemData, bool> menu = TableMeals.MenuIfOn(s, at, radius); // meals from the menu only
            // with a dining table, food leaves the chests only by way of a cook
            bool served = !DiningTable.Any(s, at, radius) || workers.Any(v => v.Holds(Villager.JobType.Cook) || v.Shifts.Help == ShiftRules.Cook);
            if (served && VillagerConfig.WorkersNeedFood.Value && VillagerConfig.AwayMealsPerDay.Value > 0f)
            {
                bool Eats(ItemDrop.ItemData i) => ItemUtil.IsFood(i) && (menu == null || menu(i));
                bool Dish(ItemDrop.ItemData i) => Eats(i) && HomeFoods.IsDish(i);
                float perDay = VillagerConfig.AwayMealsPerDay.Value;
                EatRules.AwayMeals(workers.Count, days, perDay, int.MaxValue, out int dishes, out int _);
                int took = Remove(s, chests, Dish, dishes);
                EatRules.AwayMeals(workers.Count, days, perDay, took, out _, out int ordinary);
                meals = took + Remove(s, chests, i => Eats(i) && !HomeFoods.IsDish(i), ordinary);
            }
            int firewood = Winter.AwayWood(b, s, days);
            int drinks = AwayDrinks(s, chests, workers, days);

            int moved = 0;
            foreach (Villager v in workers)
            {
                if (!v.IsRunHere || Vector3.Distance(v.transform.position, at) <= radius) continue;
                Vector2 off = UnityEngine.Random.insideUnitCircle * 3f;
                Vector3 to = at + new Vector3(off.x, 0f, off.y);
                v.TeleportTo(Mover.LandingNear(at, to)); // on the stone's floor, not the roof over it
                moved++;
            }

            var parts = new List<string>();
            foreach (var kv in made) parts.Add($"{Display(kv.Key)} +{kv.Value}");
            foreach (var kv in used) parts.Add($"{Display(kv.Key)} -{kv.Value}");
            if (fuelled > 0) parts.Add($"Fuel {fuelled}");
            if (meals > 0) parts.Add($"Meals {meals}");
            if (firewood > 0) parts.Add($"Firewood {firewood}");
            if (drinks > 0) parts.Add($"Drinks {drinks}");
            if (moved > 0) parts.Add($"{moved} brought home");
            string summary = $"{days:0.0} days: " + (parts.Count > 0 ? string.Join(", ", parts) : "nothing to add");
            nv.GetZDO().Set(K_Summary, summary);
            Player local = Player.m_localPlayer;
            if (local != null && Vector3.Distance(local.transform.position, at) < radius + 80f)
                local.Message(MessageHud.MessageType.TopLeft, summary);
        }

        /// <summary>Everyone's daily drink for the whole days away, beer first, as far as the chests go. Returns how many were drunk.</summary>
        private static int AwayDrinks(Settlement s, List<Container> chests, List<Villager> workers, float days)
        {
            int whole = Mathf.FloorToInt(days + 0.01f);
            if (!Needs.On || whole <= 0) return 0;
            List<int> each = workers.Select(Needs.DrinksWanted).ToList();
            int want = each.Sum() * whole;
            int took = Remove(s, chests, i => HomeMenu.IsBeer(ItemUtil.PrefabName(i)), want);
            took += Remove(s, chests, i => Needs.IsDrink(i) && !HomeMenu.IsBeer(ItemUtil.PrefabName(i)), want - took);
            int served = EatRules.ServedLast(each, whole, took);
            for (int i = 0; i < served; i++) Needs.DrankYesterday(workers[i]);
            return took;
        }

        /// <summary>How much more a worker makes while away for their level (1 = the configured amount).</summary>
        private static float XpScale(Villager v) =>
            Leveling.On && VillagerConfig.LevelsSpeedWork.Value ? 0.5f + 0.05f * Leveling.Level(v) : 1f;

        // ---------- output table ----------

        private class Output { public string Item; public int PerDay; public string Input; public int InputPerDay; }

        /// <summary>"Woodcutter=Wood:30; Cook=CookedMeat:4&lt;RawMeat:4; Farmer=auto:6" (auto = the crop the chests hold most of).</summary>
        private static Dictionary<Villager.JobType, Output> ParseOutputs(string text)
        {
            var map = new Dictionary<Villager.JobType, Output>();
            if (string.IsNullOrEmpty(text)) return map;
            foreach (string entry in text.Split(';'))
            {
                string[] kv = entry.Split('=');
                if (kv.Length != 2) continue;
                Villager.JobType job;
                if (!Enum.TryParse(kv[0].Trim(), true, out job)) continue;
                string[] io = kv[1].Split('<');
                if (!ParseItem(io[0], out string item, out int n)) continue;
                var o = new Output { Item = item, PerDay = n };
                if (io.Length > 1 && ParseItem(io[1], out string input, out int m)) { o.Input = input; o.InputPerDay = m; }
                map[job] = o;
            }
            return map;
        }

        private static bool ParseItem(string s, out string item, out int n)
        {
            item = ""; n = 0;
            string[] f = s.Trim().Split(':');
            if (f.Length != 2 || !int.TryParse(f[1].Trim(), out n) || n <= 0) return false;
            item = f[0].Trim();
            return item.Length > 0;
        }

        private static readonly string[] Crops = { "Carrot", "Turnip", "Onion", "Barley", "Flax", HomeMenu.Rye };

        private static string BestCrop(List<Container> chests)
        {
            string best = "";
            int most = 0;
            foreach (string crop in Crops)
            {
                int n = chests.Sum(c => c.GetInventory().GetAllItems().Where(i => ItemUtil.PrefabName(i) == crop).Sum(i => i.m_stack));
                if (n > most) { most = n; best = crop; }
            }
            return best;
        }

        // ---------- chests ----------

        private static int CountOf(Container c, string prefab)
        {
            int n = 0;
            foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems()) if (ItemUtil.PrefabName(it) == prefab) n += it.m_stack;
            return n;
        }


        private static void Add(Dictionary<string, int> d, string k, int n) { d.TryGetValue(k, out int x); d[k] = x + n; }

        private static string Display(string prefab)
        {
            GameObject go = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
            return d != null ? Localization.instance.Localize(d.m_itemData.m_shared.m_name) : prefab;
        }

        /// <summary>Puts up to amount of an item into the chests, a stack at a time. Returns how many fitted.</summary>
        private static int Store(List<Container> chests, string prefab, int amount)
        {
            GameObject go = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
            if (d == null) { Plugin.Log.LogWarning($"CatchUpOutput: unknown item {prefab}"); return 0; }
            int stack = Mathf.Max(1, d.m_itemData.m_shared.m_maxStackSize);
            int left = amount;
            foreach (Container c in chests)
            {
                if (left <= 0) break;
                if (!ChestUtil.Claim(c, wait: false)) continue;
                Inventory inv = c.GetInventory();
                while (left > 0)
                {
                    int n = Mathf.Min(left, stack);
                    if (!inv.CanAddItem(go, n) || !ItemUtil.Add(inv, prefab, n)) break;
                    left -= n;
                }
            }
            return amount - left;
        }

        /// <summary>Takes up to max items matching pred out of the chests. Returns how many.</summary>
        private static int Remove(Settlement s, List<Container> chests, Func<ItemDrop.ItemData, bool> pred, int max)
        {
            int took = 0;
            foreach (Container c in chests)
            {
                if (took >= max) break;
                Inventory inv = c.GetInventory();
                if (!inv.GetAllItems().Any(pred) || !ChestUtil.Claim(c, wait: false)) continue;
                foreach (ItemDrop.ItemData it in inv.GetAllItems().Where(pred).ToList()) // looked up once it's ours: taking it over reads it again
                {
                    int n = Mathf.Min(it.m_stack, max - took);
                    if (n <= 0) break;
                    n = Mathf.Min(n, StockControl.Spare(s, it.m_shared.m_name)); // the Stock tab's minimum stays
                    if (n <= 0) continue;
                    inv.RemoveItem(it, n);
                    took += n;
                }
            }
            return took;
        }

        /// <summary>Fills the settlement's fires and lights back up from the chests (what a stoker would have done).</summary>
        private static int RefuelAll(Settlement s, List<Container> chests)
        {
            int added = 0;
            foreach (Fireplace f in s.PiecesWith<Fireplace>())
            {
                if (f == null || f.m_infiniteFuel || f.m_fuelItem == null || f.m_maxFuel <= 0f) continue;
                ZNetView nv = f.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid()) continue;
                float fuel = nv.GetZDO().GetFloat(ZDOVars.s_fuel, 0f);
                if (!Refuel.Dead(fuel)) continue; // as a stoker would: only fires that went out
                int need = Mathf.FloorToInt(f.m_maxFuel - fuel);
                string prefab = f.m_fuelItem.gameObject.name;
                for (int i = 0; i < need; i++)
                {
                    if (!ChestUtil.TakeOne(chests, prefab, wait: false)) break;
                    nv.InvokeRPC("RPC_AddFuel");
                    added++;
                }
            }
            return added;
        }

        public static string Summary(ZNetView nv) => nv != null && nv.IsValid() ? nv.GetZDO().GetString(K_Summary, "") : "";
    }
}
