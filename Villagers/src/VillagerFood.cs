using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Three food slots like a player's. Each slot adds max health and healing until it runs out.
    /// Runs only on the client that simulates the villager; saved to the villager's ZDO.
    /// </summary>
    internal class VillagerFood
    {
        private class Slot
        {
            public string Item;     // prefab name
            public string Display;  // localized name
            public float Time, Burn, Health, Regen;
        }

        private const string K_Food = "vlg_food";
        private const int MaxSlots = 3;

        private readonly Villager m_v;
        private List<Slot> m_slots;
        private float m_regenTimer;
        private float m_meadTimer;
        private float m_saveTimer;

        public VillagerFood(Villager v) { m_v = v; }

        public void ForgetCache() { m_slots = null; }

        public bool IsHungry => Load().Count == 0;
        public int SlotCount => Load().Count;
        public bool HasSlotFor(string prefab) => Load().Any(s => s.Item == prefab);

        public void Tick(float dt)
        {
            List<Slot> slots = Load();
            bool changed = false;
            float burnScale = Mathf.Max(0.01f, VillagerConfig.FoodDurationMultiplier.Value);

            for (int i = slots.Count - 1; i >= 0; i--)
            {
                slots[i].Time -= dt / burnScale;
                if (slots[i].Time <= 0f) { slots.RemoveAt(i); changed = true; }
            }

            changed |= TryEat(slots);

            Humanoid h = m_v.m_humanoid;
            float max = VillagerConfig.BaseHealth.Value + slots.Sum(s => s.Health) * VillagerConfig.FoodHealthMultiplier.Value;
            if (Mathf.Abs(h.GetMaxHealth() - max) > 0.5f) h.SetMaxHealth(max);

            m_regenTimer += dt;
            if (m_regenTimer >= 10f)
            {
                m_regenTimer = 0f;
                float regen = slots.Sum(s => s.Regen) * VillagerConfig.RegenMultiplier.Value;
                if (regen > 0f && h.GetHealth() < max) h.Heal(regen, true);
            }

            m_meadTimer += dt;
            if (m_meadTimer >= 2f)
            {
                m_meadTimer = 0f;
                TryDrinkHealingMead();
            }

            m_saveTimer += dt;
            if (changed || m_saveTimer >= 10f)
            {
                m_saveTimer = 0f;
                Save(slots);
            }
        }

        private bool TryEat(List<Slot> slots)
        {
            Inventory inv = m_v.Pack;
            bool ate = false;

            // Top up a slot that is nearly gone with the same food, like a player can.
            foreach (Slot s in slots)
            {
                if (s.Time > s.Burn * 0.25f) continue;
                ItemDrop.ItemData same = inv.GetAllItems().FirstOrDefault(it => ItemUtil.PrefabName(it) == s.Item);
                if (same == null) continue;
                inv.RemoveOneItem(same);
                s.Time = s.Burn;
                ate = true;
            }

            while (slots.Count < MaxSlots)
            {
                ItemDrop.ItemData best = inv.GetAllItems()
                    .Where(it => ItemUtil.IsFood(it) && slots.All(s => s.Item != ItemUtil.PrefabName(it)))
                    .OrderByDescending(it => it.m_shared.m_food)
                    .FirstOrDefault();
                if (best == null) break;

                slots.Add(new Slot
                {
                    Item = ItemUtil.PrefabName(best),
                    Display = Localization.instance.Localize(best.m_shared.m_name),
                    Burn = best.m_shared.m_foodBurnTime,
                    Time = best.m_shared.m_foodBurnTime,
                    Health = best.m_shared.m_food,
                    Regen = best.m_shared.m_foodRegen
                });
                inv.RemoveOneItem(best);
                ate = true;
            }
            return ate;
        }

        private void TryDrinkHealingMead()
        {
            Humanoid h = m_v.m_humanoid;
            if (h.GetMaxHealth() <= 0f || h.GetHealth() / h.GetMaxHealth() > VillagerConfig.MeadHealthThreshold.Value) return;

            SEMan seman = h.GetSEMan();
            foreach (ItemDrop.ItemData it in m_v.Pack.GetAllItems())
            {
                if (!(it.m_shared.m_consumeStatusEffect is SE_Stats se)) continue;
                if (se.m_healthOverTime <= 0f && se.m_healthUpFront <= 0f) continue;
                if (seman.HaveStatusEffect(se.NameHash())) continue;
                if (!string.IsNullOrEmpty(se.m_category) && seman.HaveStatusEffectCategory(se.m_category)) continue;

                seman.AddStatusEffect(se, true);
                m_v.Pack.RemoveOneItem(it);
                return;
            }
        }

        public string Describe()
        {
            List<Slot> slots = ReadZdo();
            if (slots.Count == 0) return "<color=#ff8080>hungry</color>";
            return string.Join(", ", slots.Select(s => s.Display));
        }

        // ---------- storage ----------

        private List<Slot> Load()
        {
            if (m_slots == null) m_slots = ReadZdo();
            return m_slots;
        }

        private List<Slot> ReadZdo()
        {
            var list = new List<Slot>();
            if (!m_v.IsValid) return list;
            string data = m_v.Zdo.GetString(K_Food, "");
            foreach (string line in data.Split('\n'))
            {
                string[] f = line.Split('\t');
                if (f.Length < 6) continue;
                list.Add(new Slot
                {
                    Item = f[0],
                    Display = f[1],
                    Time = ParseF(f[2]),
                    Burn = ParseF(f[3]),
                    Health = ParseF(f[4]),
                    Regen = ParseF(f[5])
                });
            }
            return list;
        }

        private void Save(List<Slot> slots)
        {
            string data = string.Join("\n", slots.Select(s => string.Join("\t",
                s.Item, s.Display, F(s.Time), F(s.Burn), F(s.Health), F(s.Regen))));
            m_v.Zdo.Set(K_Food, data);
        }

        private static string F(float x) => x.ToString("0.###", CultureInfo.InvariantCulture);
        private static float ParseF(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
    }

    /// <summary>A worker with an empty food slot and no food in the pack walks to a settlement chest for some.</summary>
    internal class FoodErrand
    {
        private readonly Villager m_v;
        private Container m_chest;
        private float m_retry;
        private float m_since;

        public FoodErrand(Villager v) { m_v = v; }

        private bool Wanted(ItemDrop.ItemData it) => ItemUtil.IsFood(it) && !m_v.m_food.HasSlotFor(ItemUtil.PrefabName(it));

        public bool Needed()
        {
            if (m_v.m_food.SlotCount >= 3) return false;
            return !m_v.Pack.GetAllItems().Any(Wanted);
        }

        /// <summary>Returns true while busy with the errand.</summary>
        public bool Tick(float dt)
        {
            if (m_chest == null)
            {
                if (Time.time < m_retry) return false;
                m_chest = ChestUtil.FindChestWith(m_v.Center, m_v.Radius, Wanted, m_v.transform.position);
                m_since = Time.time;
                if (m_chest == null) { m_retry = Time.time + 20f; return false; }
            }
            if (!ChestUtil.IsUsableChest(m_chest) || Time.time - m_since > 30f)
            {
                m_chest = null;
                m_retry = Time.time + 10f;
                return false;
            }

            m_v.SetStatus("fetching food");
            if (Vector3.Distance(m_v.transform.position, m_chest.transform.position) > 2.2f)
            {
                m_v.MoveTo(m_chest.transform.position, 1.8f, dt);
                return true;
            }

            m_v.StopMoving();
            // Up to three kinds of food, a few of each.
            var kinds = new HashSet<string>();
            ChestUtil.Take(m_chest, m_v.Pack, it =>
            {
                if (!Wanted(it)) return false;
                string n = ItemUtil.PrefabName(it);
                if (kinds.Count >= 3 && !kinds.Contains(n)) return false;
                kinds.Add(n);
                return true;
            }, 9);
            m_chest = null;
            return true;
        }
    }
}
