using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.22.0: the animal keeper looks after your tamed animals inside the settlement inside the settlement.
    ///
    /// Feeding: every few seconds they look for hungry tamed animals. For each, they pick a food that animal eats (the
    /// game's own list for it) that the settlement's chests hold the most of, fetch some, walk over and put one down at
    /// its feet for each hungry animal nearby. The animal eats it the way it eats anything you drop, so being fed works
    /// exactly as when you feed it yourself, breeding included.
    /// Collecting: they pick up what the animals leave (KeeperCollect, eggs by default) and store it, but leave eggs
    /// to hatch while there are fewer of that animal than KeeperHatch allows.
    /// Food they put down is marked so gatherers on this game leave it alone for a minute.
    /// </summary>
    internal class KeeperJob : VillagerJob
    {
        public KeeperJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Keeper;

        public static int Fed;   // for villager_debug

        private Character m_animal;
        private ItemDrop m_food;        // the food prefab chosen for m_animal
        private float m_planAt;
        private bool m_noFoodLastLook;

        // Food put down by a keeper, by instance id, with when it stops being reserved.
        private static readonly Dictionary<int, float> s_feed = new Dictionary<int, float>();

        internal static bool IsFeed(ItemDrop d)
        {
            if (d == null) return false;
            if (!s_feed.TryGetValue(d.GetInstanceID(), out float until)) return false;
            if (Time.time < until) return true;
            s_feed.Remove(d.GetInstanceID());
            return false;
        }

        internal static void ResetWorld()
        {
            s_feed.Clear();
            Fed = 0;
        }

        private static bool IsProduct(string prefab) => VillagerConfig.KeeperCollectSet.Contains(prefab);
        private bool IsProduct(ItemDrop.ItemData it) => IsProduct(ItemUtil.PrefabName(it));

        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.Farm, RoleSign.Role.Storehouse };
        protected override bool Busy => m_animal != null;
        protected override string BusyWith => m_animal ? m_animal.m_name : "an animal";

        protected override void Abandon()
        {
            if (m_animal) Ignore(m_animal, 120f);
            m_animal = null;
            m_food = null;
            base.Abandon();
        }

        public override void Tick(float dt)
        {
            if (HandleStore(dt, IsProduct, false)) return;

            if (m_animal != null && (!m_animal || m_animal.IsDead() || !Hungry(m_animal))) { m_animal = null; m_food = null; Claims.Release(V); }
            if (m_animal == null && Time.time >= m_planAt)
            {
                m_planAt = Time.time + 4f;
                Plan();
            }
            if (m_animal != null && m_food != null)
            {
                Feed(dt);
                return;
            }

            if (HandlePickup(dt, n => IsProduct(n) && !LeaveToHatch(n))) return;
            if (HandleStore(dt, IsProduct, true)) return;
            Idle(Animals().Count == 0 ? "no tamed animals here"
                : m_noFoodLastLook ? "no food the animals eat in the chests" : "the animals are fed", dt);
        }

        // ---------- which animals ----------

        /// <summary>Tamed animals this keeper looks after: those inside the settlement.</summary>
        internal List<Character> Animals()
        {
            float r = V.Radius;
            var list = new List<Character>();
            foreach (Character c in Character.GetAllCharacters())
            {
                if (c == null || c.IsPlayer() || c.IsDead() || !c.IsTamed() || c.GetComponent<Villager>() != null) continue;
                if (c.GetComponent<Tameable>() == null) continue;
                if (Vector3.Distance(c.transform.position, V.Center) <= r) list.Add(c);
            }
            return list;
        }

        /// <summary>For choosing between jobs: the share of the settlement's tamed animals that are hungry (0 to 1).</summary>
        internal static float HungryShare(Vector3 center, float radius)
        {
            int all = 0, hungry = 0;
            foreach (Character c in Character.GetAllCharacters())
            {
                if (c == null || c.IsPlayer() || c.IsDead() || !c.IsTamed() || c.GetComponent<Villager>() != null) continue;
                if (Vector3.Distance(c.transform.position, center) > radius) continue;
                all++;
                if (Hungry(c)) hungry++;
            }
            return all == 0 ? 0f : hungry / (float)all;
        }

        private static bool Hungry(Character c)
        {
            Tameable t = c ? c.GetComponent<Tameable>() : null;
            return t != null && t.IsHungry();
        }

        private void Plan()
        {
            if (!TakeSearch()) return;
            m_noFoodLastLook = false;
            List<Character> hungry = Animals().Where(c => Hungry(c) && !IsIgnored(c) && !Claims.TakenByOther(V, c))
                .OrderBy(c => Vector3.Distance(c.transform.position, V.transform.position)).ToList();
            foreach (Character c in hungry)
            {
                ItemDrop food = FoodFor(c);
                if (food == null) { m_noFoodLastLook = true; continue; }
                m_animal = c;
                m_food = food;
                Claims.Claim(V, c);
                Progress();
                if (VLog.On) VLog.Job(V, "keeper", $"going to feed {c.m_name} with {food.name}");
                return;
            }
        }

        /// <summary>A food this animal eats that the keeper carries, else the one the chests hold most of.</summary>
        private ItemDrop FoodFor(Character c)
        {
            MonsterAI ai = c.GetComponent<MonsterAI>();
            if (ai == null || ai.m_consumeItems == null || ai.m_consumeItems.Count == 0) return null;
            ItemDrop carried = ai.m_consumeItems.FirstOrDefault(d => d != null && V.Pack.CountItems(d.m_itemData.m_shared.m_name) > 0);
            if (carried != null) return carried;
            Dictionary<string, int> stock = Settlement.For(V.Center, V.Radius).Stock();
            ItemDrop best = null;
            int most = 0;
            foreach (ItemDrop d in ai.m_consumeItems)
            {
                if (d == null) continue;
                stock.TryGetValue(d.gameObject.name, out int have);
                if (have > most) { most = have; best = d; }
            }
            return best;
        }

        // ---------- feeding ----------

        private void Feed(float dt)
        {
            string shared = m_food.m_itemData.m_shared.m_name;
            int carried = V.Pack.CountItems(shared);
            if (carried <= 0)
            {
                if (!FetchFromChests(dt, shared, Mathf.Max(1, VillagerConfig.KeeperFoodFetch.Value)))
                {
                    if (VLog.On) VLog.Job(V, "keeper", $"no {m_food.name} in the chests any more");
                    Ignore(m_animal, 30f);
                    m_animal = null;
                    m_food = null;
                    Claims.Release(V);
                }
                return;
            }

            V.SetStatus("feeding " + Localization.instance.Localize(m_animal.m_name));
            Go g = GoTo(m_animal, m_animal.transform.position, 2.2f, dt);
            if (g == Go.GaveUp) { m_animal = null; m_food = null; Claims.Release(V); return; }
            if (g != Go.Arrived) return;

            // One food for each hungry animal of the same kind standing close by.
            Vector3 at = m_animal.transform.position;
            string kind = Utils.GetPrefabName(m_animal.gameObject);
            int want = Animals().Count(c => Hungry(c) && Utils.GetPrefabName(c.gameObject) == kind && Vector3.Distance(c.transform.position, at) < 5f);
            int n = Mathf.Clamp(want, 1, carried);
            ItemDrop.ItemData it = V.Pack.GetAllItems().FirstOrDefault(x => x.m_shared.m_name == shared && !x.m_equipped);
            if (it == null) { m_animal = null; return; }
            Vector3 drop = at + (V.transform.position - at).normalized * 0.6f + Vector3.up * 0.3f;
            for (int i = 0; i < n; i++)
            {
                ItemDrop d = ItemDrop.DropItem(it, 1, drop + Random.insideUnitSphere * 0.3f, Quaternion.identity);
                if (d != null) s_feed[d.GetInstanceID()] = Time.time + 60f;
            }
            V.Pack.RemoveItem(it, n);
            Fed += n;
            Leveling.Work(V, n);
            if (VLog.On) VLog.Job(V, "keeper", $"put down {n} {m_food.name} for {want} hungry {kind}");
            Progress();
            Ignore(m_animal, 20f); // give it time to eat before looking at it again
            m_animal = null;
            m_food = null;
            Claims.Release(V);
        }

        // ---------- eggs ----------

        /// <summary>True for an egg whose animal is still under its KeeperHatch number here (leave it to hatch).</summary>
        private bool LeaveToHatch(string prefab)
        {
            if (!VillagerConfig.KeeperHatchRules.TryGetValue(prefab, out KeyValuePair<string[], int> rule)) return false;
            int count = Animals().Count(c => rule.Key.Any(part => Utils.GetPrefabName(c.gameObject).StartsWith(part)));
            return count < rule.Value;
        }
    }
}
