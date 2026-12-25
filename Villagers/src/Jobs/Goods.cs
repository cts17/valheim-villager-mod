using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What a job took out of the chests to use, make or bring somewhere. It's kept on the villager (vlg_goods: item@keep
    /// separated by ;) beside the tools they borrowed, so when the job is cut short (another game takes them over, a new job,
    /// the third ingredient is gone, every chest full) the next idle moment puts it back in a chest. Before 1.1.0 only the
    /// job itself knew, and the goods stayed in the pack for good.
    /// Keep is how many of that item they had of their own before: those stay theirs.
    /// </summary>
    internal abstract partial class VillagerJob
    {
        internal static readonly int K_Goods = "vlg_goods".GetStableHashCode();

        private Container m_goodsChest;
        private float m_goodsWait;

        private Dictionary<string, int> Goods()
        {
            var d = new Dictionary<string, int>();
            if (!V.IsValid) return d;
            foreach (string part in V.Zdo.GetString(K_Goods, "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int at = part.LastIndexOf('@');
                if (at > 0 && int.TryParse(part.Substring(at + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int keep))
                    d[part.Substring(0, at)] = Mathf.Max(0, keep);
            }
            return d;
        }

        private void SaveGoods(Dictionary<string, int> d)
        {
            if (!V.IsRunHere) return;
            string text = string.Join(";", d.Select(kv => kv.Key + "@" + kv.Value.ToString(CultureInfo.InvariantCulture)));
            if (V.Zdo.GetString(K_Goods, "") != text) V.Zdo.Set(K_Goods, text);
        }

        /// <summary>The job is carrying this item ($name) from now on; had = how many the pack held before.</summary>
        protected void NoteGoods(string shared, int had)
        {
            if (string.IsNullOrEmpty(shared) || shared.IndexOf(';') >= 0) return;
            Dictionary<string, int> d = Goods();
            if (d.TryGetValue(shared, out int keep) && keep <= had) return; // more of what they carry already
            d[shared] = had;
            SaveGoods(d);
        }

        /// <summary>ChestUtil.Take for something that isn't for the villager themself: noted, so it's never left in the pack.</summary>
        protected int TakeGoods(Container c, Func<ItemDrop.ItemData, bool> pred, int n, bool moving = false)
        {
            var had = new Dictionary<string, int>();
            foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                if (pred(it)) had[it.m_shared.m_name] = V.Pack.CountItems(it.m_shared.m_name);
            int took = ChestUtil.Take(c, V.Pack, pred, n, moving: moving);
            if (took > 0)
                foreach (KeyValuePair<string, int> kv in had)
                    if (V.Pack.CountItems(kv.Key) > kv.Value) NoteGoods(kv.Key, kv.Value);
            return took;
        }

        /// <summary>Used up or delivered: forgets what's no longer in the pack.</summary>
        protected void GoodsDone()
        {
            if (!V.IsRunHere || !V.PackReady || V.Zdo.GetString(K_Goods, "").Length == 0) return;
            Dictionary<string, int> d = Goods();
            foreach (string name in d.Keys.ToList()) if (V.Pack.CountItems(name) <= d[name]) d.Remove(name);
            SaveGoods(d);
        }

        /// <summary>
        /// Puts what a job left in the pack back in a chest. True while busy. Only called with nothing else in hand: when
        /// idle, and by the Bard before a new errand.
        /// </summary>
        protected bool StoreGoods(float dt)
        {
            if (Time.time < m_goodsWait || !V.IsRunHere || !V.PackReady) return false;
            GoodsDone();
            Dictionary<string, int> goods = Goods();
            if (goods.Count == 0) return false;

            // whole stacks, down to what was theirs already
            string me = Pickup.IdText(V);
            var loose = new HashSet<ItemDrop.ItemData>();
            foreach (KeyValuePair<string, int> kv in goods)
            {
                int left = V.Pack.CountItems(kv.Key);
                foreach (ItemDrop.ItemData it in V.Pack.GetAllItems())
                {
                    if (it.m_equipped || it.m_shared.m_name != kv.Key || Pickup.IsFor(it, me) || ServingRequest(it) || left - it.m_stack < kv.Value) continue;
                    loose.Add(it);
                    left -= it.m_stack;
                }
            }
            if (loose.Count == 0) { SaveGoods(new Dictionary<string, int>()); return false; } // worn, or in with their own

            bool Loose(ItemDrop.ItemData it) => loose.Contains(it);
            if (!ChestUtil.IsUsableChest(m_goodsChest))
                m_goodsChest = ChestUtil.FindChestWithRoom(V.Center, V.Radius, V.Pack, Loose, V.transform.position, skip: IsIgnored);
            if (m_goodsChest == null)
            {
                JobReport.Problem(V, $"no chest with room to put {Loc.Of(loose.First().m_shared.m_name)} back (tries again in 20 s)");
                m_goodsWait = Time.time + 20f;
                return false;
            }
            V.SetStatus($"putting {Loc.Of(loose.First().m_shared.m_name)} back in a chest");
            Go g = GoTo(m_goodsChest, m_goodsChest.transform.position, 2f, dt);
            if (g == Go.GaveUp) { m_goodsChest = null; m_goodsWait = Time.time + 30f; return false; }
            if (g != Go.Arrived) return true;
            V.StopMoving();
            foreach (ItemDrop.ItemData it in loose) Pickup.Unmark(it); // made for someone, but never got to them: anyone's again
            if (ChestUtil.Deposit(m_goodsChest, V.Pack, Loose) > 0) GoodsDone();
            else m_goodsWait = Time.time + 20f;
            m_goodsChest = null;
            return true;
        }

        /// <summary>
        /// A stack of its own for something just made and added: the game merges it into the same arrows already in the pack,
        /// and then it can't be marked or handed over. n is how many were added. False when the pack has no free slot.
        /// </summary>
        protected static bool OwnStack(Inventory pack, ItemDrop.ItemData made, int n)
        {
            if (pack.GetAllItems().Contains(made)) return true;
            if (GearSlots.EmptySlots(pack) <= 0) return false;
            Vector2i slot = pack.FindEmptySlot(true);
            if (slot.x < 0) return false;
            int left = n;
            foreach (ItemDrop.ItemData it in pack.GetAllItems()
                         .Where(x => x.m_shared.m_name == made.m_shared.m_name && x.m_quality == made.m_quality)
                         .OrderBy(x => x.m_equipped).ToList())
            {
                if (left <= 0) break;
                int k = Mathf.Min(left, it.m_stack);
                pack.RemoveItem(it, k);
                left -= k;
            }
            if (left >= n) return false;
            made.m_stack = n - left;
            made.m_gridPos = slot;
            pack.m_inventory.Add(made);
            pack.Changed();
            return true;
        }
    }
}
