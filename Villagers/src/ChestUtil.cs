using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>Finding, taking from and filling player-built chests inside a settlement.</summary>
    internal static class ChestUtil
    {
        /// <summary>A chest villagers may use, and free to use now.</summary>
        public static bool IsUsableChest(Container c) => IsChest(c) && !IsOpen(c);

        /// <summary>Someone is looking in it, here or on another player's PC: nothing is taken or stored until they close it.</summary>
        public static bool IsOpen(Container c) => c.IsInUse() || OpenElsewhere(c);

        /// <summary>A chest villagers may use, open just now or not.</summary>
        public static bool IsChest(Container c)
        {
            if (c == null || c.m_nview == null || !c.m_nview.IsValid() || c.GetInventory() == null) return false;
            if (c.m_privacy == Container.PrivacySetting.Private) return false;
            if (c.GetComponent<Piece>() == null) return false;                // only things players built
            if (c.GetComponent<TombStone>() != null) return false;
            if (c.GetComponentInParent<Villager>() != null) return false;
            if (c.GetComponentInParent<Ship>() != null || c.GetComponentInParent<Vagon>() != null) return false;
            return true;
        }

        /// <summary>
        /// Usable chests of the settlement around center. Comes from the settlement registry (no physics scan),
        /// and once the settlement has building signs, only chests in signed buildings other than Houses count.
        /// </summary>
        public static List<Container> ChestsAround(Vector3 center, float radius)
        {
            return Settlement.For(center, radius).Chests();
        }

        /// <param name="skip">Chests to leave out: ones this villager couldn't get to a moment ago.</param>
        public static Container FindChestWith(Vector3 center, float radius, Func<ItemDrop.ItemData, bool> pred, Vector3 from,
            Func<Container, bool> skip = null)
        {
            // plain loops (no LINQ garbage): the nearest chest holding a free one.
            Container best = null;
            float bestD = float.MaxValue;
            Settlement s = Settlement.For(center, radius);
            bool limits = StockControl.Minimums(s).Count > 0; // the Stock tab's minimums: what's kept back isn't there to find
            foreach (Container c in s.Chests())
            {
                float d = (c.transform.position - from).sqrMagnitude;
                if (d >= bestD || (skip != null && skip(c))) continue;
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                    if (!Pickup.Reserved(it) && pred(it) && (!limits || StockControl.MayUse(s, it))) { best = c; bestD = d; break; }
            }
            return best;
        }

        public static Container FindChestWithRoom(Vector3 center, float radius, Inventory from, Func<ItemDrop.ItemData, bool> pred, Vector3 near,
            RoleSign.Role[] prefer = null, Func<Container, bool> skip = null)
        {
            List<ItemDrop.ItemData> toStore = s_toStore;
            toStore.Clear();
            foreach (ItemDrop.ItemData it in from.GetAllItems()) if (!it.m_equipped && pred(it)) toStore.Add(it);
            if (toStore.Count == 0) return null;
            Settlement s = Settlement.For(center, radius);
            List<Container> chests = s.Chests();
            // buildings named for this job first (for example the Farm for a farmer), then the Storehouse.
            int Rank(Container c)
            {
                if (prefer == null || !s.HasSigns) return 0;
                RoleSign b = s.BuildingOfChest(c);
                int i = b == null ? -1 : Array.IndexOf(prefer, b.CurrentRole);
                if (i >= 0) return i;
                return b != null && b.CurrentRole == RoleSign.Role.Storehouse ? prefer.Length : prefer.Length + 1;
            }
            // Prefer a chest that already holds the same kind of item, then the nearest with room.
            // one plain pass (same order as before: rank, then same kind held, then distance; the first of equals).
            // a chest labelled (or holding only) what's carried before any other; one labelled for other things
            // never; one holding only something else last of all.
            Container labelled = null;
            float labelledD = float.MaxValue;
            Container last = null;
            float lastD = float.MaxValue;
            Container best = null;
            int bestRank = int.MaxValue;
            bool bestSame = false;
            float bestD = float.MaxValue;
            foreach (Container c in chests)
            {
                if (ChestLabels.IsDropOff(c) || (skip != null && skip(c))) continue; // that's to be emptied, not filled
                Inventory inv = c.GetInventory();
                bool room = false;
                int fit = ChestLabels.Fit(c, toStore);
                if (fit < 0) continue;
                foreach (ItemDrop.ItemData it in toStore)
                    if ((fit != 0 || ChestLabels.IsFor(c, it)) && inv.CanAddItem(it)) { room = true; break; }
                if (!room) continue;
                float dl = Vector3.Distance(near, c.transform.position);
                if (fit == 0) { if (dl < labelledD) { labelled = c; labelledD = dl; } continue; }
                if (fit == 2) { if (dl < lastD) { last = c; lastD = dl; } continue; }
                int rank = Rank(c);
                if (rank > bestRank) continue;
                bool same = false;
                foreach (ItemDrop.ItemData it in toStore)
                {
                    if (inv.HaveItem(it.m_shared.m_name)) { same = true; break; }
                }
                float d = Vector3.Distance(near, c.transform.position);
                bool better = rank < bestRank || (same && !bestSame) || (same == bestSame && d < bestD);
                if (!better) continue;
                best = c; bestRank = rank; bestSame = same; bestD = d;
            }
            return labelled ?? best ?? last;
        }

        private static readonly List<ItemDrop.ItemData> s_toStore = new List<ItemDrop.ItemData>();

        // ---------- taking a chest over ----------
        //
        // A game may only change a chest's inventory while it owns the chest. Taking one over (ClaimOwnership) is
        // instant here, but another game running villagers could take it over in the same moment; both then changed
        // it, the chest kept one version, and what the other took was doubled. Now a game that has just taken a chest
        // over waits ClaimSettle seconds before changing it; if another game took it meanwhile, it gives way for a
        // moment (YieldSeconds, a little random so two don't keep swapping it). Villagers walking to a chest take it
        // over a few metres out (Prepare), so the wait is over by the time they arrive.

        private const float ClaimSettle = 1f, YieldSeconds = 2f;
        private static readonly Dictionary<ZDOID, float> s_claimedAt = new Dictionary<ZDOID, float>();
        private static readonly Dictionary<ZDOID, float> s_yieldUntil = new Dictionary<ZDOID, float>();

        /// <summary>
        /// True when this game may change the chest now. wait false: take it over and use it at once (one-off moves
        /// from your own game: the catch-up, someone leaving). Taking a chest over reads its contents again, so look for
        /// an item in it after this, not before.
        /// </summary>
        internal static bool Claim(Container c, bool wait = true)
        {
            if (!IsUsableChest(c)) return false;
            ZDOID id = c.m_nview.GetZDO().m_uid;
            if (c.m_nview.IsOwner())
            {
                if (!s_claimedAt.TryGetValue(id, out float at)) return true;
                if (wait && Time.time - at < ClaimSettle) return false; // just taken over: not yet
                if (wait) s_claimedAt.Remove(id);
                c.Load(); // what the other game last put in or took out
                return true;
            }
            if (!TakeOver(c, id)) return false;
            if (wait) return false;
            // the game reads a chest's saved contents about once a second. Changed before that, the old list was saved
            // over whatever the other game had just put in or taken out.
            c.Load();
            return true;
        }

        /// <summary>
        /// For a villager standing at the chest: false for the second after this game took it over, when it may not be
        /// changed yet. True as well when it can't be used, or when another game wants it: the caller finds that out itself.
        /// </summary>
        internal static bool Settled(Container c)
        {
            if (!IsUsableChest(c)) return true;
            if (!c.m_nview.IsOwner()) Prepare(c);
            return !c.m_nview.IsOwner() || !s_claimedAt.TryGetValue(c.m_nview.GetZDO().m_uid, out float at) || Time.time - at >= ClaimSettle;
        }

        /// <summary>A villager on its way to this chest: take it over now, so it's settled on arrival.</summary>
        internal static void Prepare(Container c)
        {
            if (c == null || c.m_nview == null || !c.m_nview.IsValid() || c.m_nview.IsOwner() || !IsUsableChest(c)) return;
            TakeOver(c, c.m_nview.GetZDO().m_uid);
        }

        private static bool TakeOver(Container c, ZDOID id)
        {
            float now = Time.time;
            if (s_yieldUntil.TryGetValue(id, out float until))
            {
                if (now < until) return false;
                s_yieldUntil.Remove(id);
            }
            if (s_claimedAt.Remove(id))
            {
                // taken over by us a moment ago and lost again: another game wants it too. Let it go first.
                s_yieldUntil[id] = now + YieldSeconds + UnityEngine.Random.Range(0f, 1f);
                return false;
            }
            c.m_nview.ClaimOwnership();
            if (!c.m_nview.IsOwner()) return false;
            s_claimedAt[id] = now;
            if (s_claimedAt.Count > 512) // the odd one never used again
            {
                var old = new List<ZDOID>();
                foreach (var kv in s_claimedAt) if (now - kv.Value > 60f) old.Add(kv.Key);
                foreach (ZDOID k in old) s_claimedAt.Remove(k);
            }
            return true;
        }

        // ---------- chests open on another PC ----------
        //
        // The game's Container.IsInUse() only knows about this PC. Whoever opens a chest becomes its owner, so a villager
        // run on another PC used to see it as free, take it over, and the player's moves in the open window stopped being
        // saved (items doubled or lost). Now the opener's game marks the chest open in its ZDO (it owns the chest then, so
        // that write is its own), and the PC that handed a chest to an opener leaves it alone for a few seconds, until that
        // mark arrives.

        private const float HandOverGrace = 5f;
        private static readonly Dictionary<ZDOID, float> s_handedAt = new Dictionary<ZDOID, float>();

        /// <summary>True when another PC has this chest open, or was just handed it to open.</summary>
        internal static bool OpenElsewhere(Container c)
        {
            ZDO z = c.m_nview.GetZDO();
            if (z == null) return false;
            if (s_handedAt.TryGetValue(z.m_uid, out float at))
            {
                if (Time.time - at < HandOverGrace) return true;
                s_handedAt.Remove(z.m_uid);
            }
            // The game shares "in use" itself (ZDOVars.s_inUse, written by Container.UpdateUseVisual), so a chest
            // opened by anyone, with or without this mod, counts.
            if (z.GetInt(ZDOVars.s_inUse, 0) != 1) return false;
            long owner = z.GetOwner();
            if (owner == 0L || owner == ZDOMan.GetSessionID()) return false; // ours: IsInUse() covers it
            return InGame(owner); // the opener left without closing it: the mark is stale
        }

        internal static bool InGame(long uid)
        {
            if (ZNet.instance == null) return false;
            if (ZNet.instance.IsServer() && ZNet.instance.GetPeer(uid) != null) return true;
            foreach (ZNet.PlayerInfo info in ZNet.instance.GetPlayerList())
                if (info.m_characterID.UserID == uid) return true;
            return false;
        }

        /// <summary>From Container.RPC_RequestOpen on the owner: if it handed the chest to the opener, keep off it a moment.</summary>
        internal static void OnOpenRequested(Container c, long uid)
        {
            if (c == null || c.m_nview == null || !c.m_nview.IsValid()) return;
            ZDO z = c.m_nview.GetZDO();
            if (uid != ZDOMan.GetSessionID() && z.GetOwner() == uid) s_handedAt[z.m_uid] = Time.time;
        }

        /// <summary>Leaving a world.</summary>
        internal static void ResetWorld()
        {
            s_handedAt.Clear();
            s_claimedAt.Clear();
            s_yieldUntil.Clear();
        }

        /// <summary>
        /// Part-full stacks of the same thing in a chest are put together, up to the item's stack size as the game
        /// has it now (another mod may have raised it: stacks stored before that stay at the old size until merged). The
        /// game's own rule for what stacks together: same item, quality and world level; items with extra data are left.
        /// </summary>
        public static void MergeStacks(Container c)
        {
            Inventory inv = c != null ? c.GetInventory() : null;
            if (inv == null) return;
            List<ItemDrop.ItemData> items = inv.GetAllItems();
            foreach (ItemDrop.ItemData it in items) ItemUtil.CurrentStackSize(it);
            bool changed = false;
            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData a = items[i];
                int max = a.m_shared.m_maxStackSize;
                if (max <= 1 || a.m_stack >= max || (a.m_customData != null && a.m_customData.Count > 0)) continue;
                for (int j = i + 1; j < items.Count && a.m_stack < max; j++)
                {
                    ItemDrop.ItemData b = items[j];
                    if (b.m_shared.m_name != a.m_shared.m_name || b.m_quality != a.m_quality || b.m_worldLevel != a.m_worldLevel) continue;
                    if (b.m_customData != null && b.m_customData.Count > 0) continue;
                    int move = Mathf.Min(max - a.m_stack, b.m_stack);
                    a.m_stack += move;
                    b.m_stack -= move;
                    changed = true;
                    if (b.m_stack <= 0) { items.RemoveAt(j); j--; }
                }
            }
            if (changed) inv.Changed();
        }

        /// <summary>
        /// Moves up to max items that match pred from the chest into the inventory, never more than the Stock tab's
        /// minimum leaves to use. moving: they only go to another of the settlement's chests, so the minimum doesn't count.
        /// </summary>
        public static int Take(Container c, Inventory into, Func<ItemDrop.ItemData, bool> pred, int max, bool wait = true, bool moving = false)
        {
            if (!Claim(c, wait)) return 0;
            MergeStacks(c);
            Settlement limits = moving ? null : StockControl.Guarding(c);
            Inventory chest = c.GetInventory();
            int moved = 0;
            foreach (ItemDrop.ItemData it in chest.GetAllItems().ToList())
            {
                if (moved >= max) break;
                if (Pickup.Reserved(it) || !pred(it)) continue; // set aside for someone
                int amount = Mathf.Min(it.m_stack, max - moved);
                if (limits != null) amount = Mathf.Min(amount, StockControl.Spare(limits, it.m_shared.m_name));
                if (amount <= 0) continue;
                ItemDrop.ItemData copy = it.Clone();
                copy.m_stack = amount;
                if (!into.CanAddItem(copy)) continue;
                if (!into.AddItem(copy)) continue;
                chest.RemoveItem(it, amount);
                moved += amount;
            }
            return moved;
        }

        /// <summary>Takes what's set aside for this villager (by lasting id) and clears the mark. Names go in got.</summary>
        public static int TakeReserved(Container c, Inventory into, string id, List<string> got)
        {
            if (!Claim(c)) return 0;
            Inventory chest = c.GetInventory();
            int moved = 0;
            foreach (ItemDrop.ItemData it in chest.GetAllItems().ToList())
            {
                if (!Pickup.IsFor(it, id)) continue;
                ItemDrop.ItemData copy = it.Clone();
                Pickup.Unmark(copy);
                if (!into.CanAddItem(copy) || !into.AddItem(copy)) continue;
                chest.RemoveItem(it);
                moved += copy.m_stack;
                got?.Add(Localization.instance.Localize(copy.m_shared.m_name));
            }
            return moved;
        }

        /// <summary>Takes one of an item (by prefab name) out of the first of these chests that has one.</summary>
        /// <param name="only">Not any of that name, but one like this.</param>
        public static bool TakeOne(IEnumerable<Container> chests, string prefab, bool wait = true, Func<ItemDrop.ItemData, bool> only = null)
        {
            foreach (Container c in chests)
            {
                ItemDrop.ItemData First() => c.GetInventory().GetAllItems().FirstOrDefault(i => !Pickup.Reserved(i) && ItemUtil.PrefabName(i) == prefab && (only == null || only(i)));
                if (First() == null || !Claim(c, wait)) continue;
                ItemDrop.ItemData it = First();
                if (it == null) continue; // another game had just taken it
                Settlement limits = StockControl.Guarding(c);
                if (limits != null && !StockControl.MayUse(limits, it)) return false; // all kept back, whichever chest it's in
                c.GetInventory().RemoveItem(it, 1);
                return true;
            }
            return false;
        }

        /// <summary>Puts up to amount new items into a chest, a stack at a time; returns how many went in.</summary>
        public static int Put(Container c, string prefab, int amount, bool wait = true)
        {
            if (amount <= 0 || !Claim(c, wait)) return 0;
            return ItemUtil.AddCount(c.GetInventory(), prefab, amount);
        }

        /// <summary>Moves every unequipped item that matches pred into the chest, as far as it fits.</summary>
        public static int Deposit(Container c, Inventory from, Func<ItemDrop.ItemData, bool> pred, Action<string, int> stored = null, bool wait = true)
        {
            if (!Claim(c, wait)) return 0;
            MergeStacks(c); // first, so a chest of old-size stacks has room
            Inventory chest = c.GetInventory();
            int moved = 0;
            List<ItemDrop.ItemData> carrying = from.GetAllItems().Where(x => !x.m_equipped && pred(x)).ToList();
            Func<ItemDrop.ItemData, bool> allows = ChestLabels.Allows(c, carrying); // labels
            foreach (ItemDrop.ItemData it in carrying)
            {
                if (allows != null && !allows(it)) continue;
                DropOff.Unmark(it); // in a chest it's anyone's
                ItemUtil.CurrentStackSize(it);
                if (!chest.CanAddItem(it)) continue;
                int stack = it.m_stack;
                int before = chest.CountItems(it.m_shared.m_name, it.m_quality);
                from.RemoveItem(it);
                if (chest.AddItem(it)) { moved += stack; stored?.Invoke(ItemUtil.PrefabName(it), stack); } // the work log
                else
                {
                    // the chest refused after all, maybe with part of the stack already in: only the rest goes back
                    int went = Mathf.Clamp(chest.CountItems(it.m_shared.m_name, it.m_quality) - before, 0, stack);
                    if (went > 0) { moved += went; stored?.Invoke(ItemUtil.PrefabName(it), went); }
                    it.m_stack = stack - went;
                    ItemUtil.AddWholeOrDrop(from, it, c.transform.position + Vector3.up);
                }
            }
            return moved;
        }
    }

    internal static class Scan
    {
        private static int s_mask;

        // Every layer except ones that never hold a work target (berry bushes and mushrooms sit on layers a short
        // list by name would miss).
        private static int Mask
        {
            get
            {
                if (s_mask == 0)
                    s_mask = ~LayerMask.GetMask("UI", "terrain", "skybox", "Water", "WaterVolume", "effect", "ghost",
                                                "character", "character_net", "character_ghost", "character_trigger",
                                                "character_noenv", "hitbox", "weapon", "smoke", "pathblocker", "viewblock", "blocker");
                return s_mask;
            }
        }


        /// <summary>Colliders around a point. Returns a fresh list, so callers may nest scans.</summary>
        public static List<Collider> Around(Vector3 center, float radius)
        {
            // into one reused buffer, grown when it fills, then copied out.
            int n;
            while ((n = Physics.OverlapSphereNonAlloc(center, radius, s_buf, Mask, QueryTriggerInteraction.Collide)) >= s_buf.Length)
                s_buf = new Collider[s_buf.Length * 2];
            var list = new List<Collider>(n);
            for (int i = 0; i < n; i++) list.Add(s_buf[i]);
            return list;
        }

        private static Collider[] s_buf = new Collider[1024];

        private struct CachedScan { public float Until; public List<Collider> Hits; public int Stamp; }
        private static int s_stamp; // each fresh scan gets a new number, so work lists know when to sort again
        private static readonly Dictionary<Vector3Int, CachedScan> s_cache = new Dictionary<Vector3Int, CachedScan>();

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld() { s_cache.Clear(); s_shared.Clear(); s_lists.Clear(); s_boards.Clear(); s_parentOf.Clear(); }

        private static CachedScan CachedEntry(Vector3 center, float radius)
        {
            var key = new Vector3Int(Mathf.RoundToInt(center.x), Mathf.RoundToInt(center.z), Mathf.RoundToInt(radius));
            if (s_cache.TryGetValue(key, out CachedScan c) && Time.time < c.Until) { return c; }
            if (s_cache.Count > 64) s_cache.Clear();
            c = new CachedScan { Until = Time.time + 10f, Hits = Around(center, radius), Stamp = ++s_stamp };
            s_cache[key] = c;
            return c;
        }

        // one scan of a spot shared by every villager looking there for a moment (ScanShareSeconds).
        private static readonly Dictionary<Vector4, CachedScan> s_shared = new Dictionary<Vector4, CachedScan>();

        /// <summary>
        /// Like Around, but the same spot and size scanned in the last moment (1 to 4 s by PerformanceMode) is reused.
        /// Fine for finding work; not for checking a spot that was just changed (planting room). Callers skip destroyed entries.
        /// </summary>
        public static List<Collider> Shared(Vector3 center, float radius) => SharedEntry(center, radius).Hits;

        private static Vector4 SharedKey(Vector3 center, float radius) =>
            new Vector4(Mathf.Round(center.x), Mathf.Round(center.y * 0.5f), Mathf.Round(center.z), Mathf.Round(radius * 2f));

        private static CachedScan SharedEntry(Vector3 center, float radius)
        {
            Vector4 key = SharedKey(center, radius);
            if (s_shared.TryGetValue(key, out CachedScan c) && Time.time < c.Until) { return c; }
            if (s_shared.Count > 128) s_shared.Clear();
            c = new CachedScan { Until = Time.time + Perf.ScanShareSeconds, Hits = Around(center, radius), Stamp = ++s_stamp };
            s_shared[key] = c;
            return c;
        }

        // ---------- work lists ----------
        //
        // Before, every villager's search went through every collider of the settlement scan (often thousands: walls,
        // floors, trees, rocks) asking each "are you a T?" (GetComponentInParent). Now each scan is sorted by kind once,
        // the first time anyone asks for that kind, and every villager and job of the settlement uses that list until
        // the scan itself is renewed (2 s, or 10 s for standing trees and rocks). The game's objects can be destroyed
        // meanwhile, so users skip dead entries as before.

        private sealed class WorkList
        {
            public int Stamp;
            public readonly List<Component> PerCollider = new List<Component>(); // with Cols: one entry per collider
            public readonly List<Collider> Cols = new List<Collider>();
            public readonly List<Component> Each = new List<Component>();        // each thing once
        }

        private struct ListKey : IEquatable<ListKey>
        {
            public Vector4 Area; public bool Cached; public Type Kind;
            public bool Equals(ListKey o) => Area == o.Area && Cached == o.Cached && Kind == o.Kind;
            public override bool Equals(object o) => o is ListKey k && Equals(k);
            public override int GetHashCode() => (Area.GetHashCode() * 397 ^ Kind.GetHashCode()) * 2 + (Cached ? 1 : 0);
        }

        private static readonly Dictionary<ListKey, WorkList> s_lists = new Dictionary<ListKey, WorkList>();
        private static readonly Dictionary<Type, Dictionary<int, Component>> s_parentOf = new Dictionary<Type, Dictionary<int, Component>>();

        private static WorkList ListOf<T>(Vector3 center, float radius, bool cached) where T : Component
        {
            CachedScan scan = cached ? CachedEntry(center, radius) : SharedEntry(center, radius);
            var key = new ListKey
            {
                Area = cached ? new Vector4(Mathf.Round(center.x), 0f, Mathf.Round(center.z), Mathf.Round(radius)) : SharedKey(center, radius),
                Cached = cached,
                Kind = typeof(T),
            };
            if (s_lists.TryGetValue(key, out WorkList wl) && wl.Stamp == scan.Stamp) { return wl; }
            if (wl == null)
            {
                if (s_lists.Count > 256) s_lists.Clear();
                wl = new WorkList();
                s_lists[key] = wl;
            }
            wl.Stamp = scan.Stamp;
            wl.PerCollider.Clear(); wl.Cols.Clear(); wl.Each.Clear();
            var seen = new HashSet<int>();
            // what each collider belongs to is remembered between scans (buildings, trees and rocks don't move to
            // another parent), so a renewed scan costs a dictionary look per collider instead of a walk up its parents.
            if (!s_parentOf.TryGetValue(typeof(T), out Dictionary<int, Component> known))
                s_parentOf[typeof(T)] = known = new Dictionary<int, Component>();
            if (known.Count > 200000) known.Clear();
            foreach (Collider col in scan.Hits)
            {
                if (col == null) continue;
                int cid = col.GetInstanceID();
                T comp;
                if (known.TryGetValue(cid, out Component kc)) comp = kc as T;
                else { comp = col.GetComponentInParent<T>(); known[cid] = comp; }
                if (comp == null) continue;
                wl.PerCollider.Add(comp);
                wl.Cols.Add(col);
                if (seen.Add(comp.GetInstanceID())) wl.Each.Add(comp);
            }
            return wl;
        }

        /// <summary>Every T in the area (each once, still alive), from the shared work list. A fresh list each call.</summary>
        public static List<T> Of<T>(Vector3 center, float radius, bool cached = false) where T : Component
        {
            WorkList wl = ListOf<T>(center, radius, cached);
            var list = new List<T>(wl.Each.Count);
            foreach (Component c in wl.Each) if (c != null) list.Add((T)c);
            return list;
        }

        /// <summary>Nearest component of type T (found on a collider or its parents) that passes the filter.</summary>
        // ---------- the work board ----------
        // One settlement's list of work of one kind (the trees that may be felled, the rocks to mine, the ripe crops): the
        // job's rules are checked once for the whole settlement and kept for ScanShareSeconds, or until the area is
        // scanned again. Each worker then only skips what's claimed or what they gave up on, and takes the nearest.

        private sealed class Board
        {
            public int Stamp;
            public float Until;
            public readonly List<Component> Comps = new List<Component>();
            public readonly List<List<Collider>> Cols = new List<List<Collider>>();
            public string Note = "";
        }

        // boards found by a key made of plain fields, not a string built on every call.
        private struct BoardKey
        {
            public Type Of;
            public string Rule;
            public bool Cached;
            public int X, Z, R;
        }

        private sealed class BoardKeyComparer : IEqualityComparer<BoardKey>
        {
            public bool Equals(BoardKey a, BoardKey b) =>
                a.Of == b.Of && a.Cached == b.Cached && a.X == b.X && a.Z == b.Z && a.R == b.R && string.Equals(a.Rule, b.Rule);

            public int GetHashCode(BoardKey k)
            {
                unchecked
                {
                    int h = k.Of != null ? k.Of.GetHashCode() : 0;
                    h = h * 31 + (k.Rule != null ? k.Rule.GetHashCode() : 0);
                    h = h * 31 + (k.Cached ? 1 : 0);
                    h = h * 31 + k.X;
                    h = h * 31 + k.Z;
                    return h * 31 + k.R;
                }
            }
        }

        private static readonly Dictionary<BoardKey, Board> s_boards = new Dictionary<BoardKey, Board>(new BoardKeyComparer());
        private static readonly Dictionary<int, int> s_boardIndex = new Dictionary<int, int>();
        /// <summary>Goes up whenever a rebuilt board holds more work than before: idle workers look again.</summary>
        public static int BoardsGrew;

        /// <summary>
        /// The nearest T on the board for this area and rule. 'rule' names the shared test (and anything it depends on,
        /// such as a tool tier); 'shared' must give the same answer for every worker, 'mine' is this worker's own test.
        /// 'note' is read after a rebuild (the job's why it passed some over text) and handed to every worker as boardNote.
        /// </summary>
        public static T NearestOnBoard<T>(Vector3 center, float radius, Vector3 from, string rule, Func<T, bool> shared, Func<T, bool> mine,
                                          out Collider hit, bool cached, Func<string> note, out string boardNote) where T : Component
        {
            hit = null;
            WorkList wl = ListOf<T>(center, radius, cached);
            BoardKey key = new BoardKey
            {
                Of = typeof(T), Rule = rule, Cached = cached,
                X = Mathf.RoundToInt(center.x), Z = Mathf.RoundToInt(center.z), R = Mathf.RoundToInt(radius)
            };
            if (!s_boards.TryGetValue(key, out Board b))
            {
                if (s_boards.Count > 256) s_boards.Clear();
                b = new Board();
                s_boards[key] = b;
                b.Stamp = -1;
            }
            if (b.Stamp != wl.Stamp || Time.time >= b.Until)
            {
                int had = b.Comps.Count;
                b.Stamp = wl.Stamp;
                b.Until = Time.time + Perf.ScanShareSeconds;
                b.Comps.Clear();
                b.Cols.Clear();
                s_boardIndex.Clear();
                for (int i = 0; i < wl.Cols.Count; i++)
                {
                    Collider col = wl.Cols[i];
                    T comp = wl.PerCollider[i] as T;
                    if (col == null || comp == null) continue;
                    int id = comp.GetInstanceID();
                    if (!s_boardIndex.TryGetValue(id, out int at))
                    {
                        at = shared(comp) ? b.Comps.Count : -1;
                        s_boardIndex[id] = at;
                        if (at >= 0) { b.Comps.Add(comp); b.Cols.Add(new List<Collider>(1)); }
                    }
                    if (at >= 0) b.Cols[at].Add(col);
                }
                b.Note = note != null ? note() ?? "" : "";
                if (b.Comps.Count > had) BoardsGrew++;
            }
            boardNote = b.Note;

            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < b.Comps.Count; i++)
            {
                T comp = b.Comps[i] as T;
                if (comp == null || !comp) continue; // gone since
                float d = (comp.transform.position - from).sqrMagnitude;
                if (d >= bestD || !mine(comp)) continue;
                bestD = d;
                best = i;
            }
            T found = null;
            if (best >= 0)
            {
                found = (T)b.Comps[best];
                float cd = float.MaxValue;
                foreach (Collider col in b.Cols[best])
                {
                    if (col == null) continue;
                    float d = Vector3.Distance(from, col.ClosestPointOnBounds(from));
                    if (d < cd) { cd = d; hit = col; }
                }
            }
            return found;
        }

        public static T Nearest<T>(Vector3 center, float radius, Vector3 from, Func<T, bool> ok, out Collider hitCollider, bool cached = false) where T : Component
        {
            T found = NearestInner(center, radius, from, ok, out hitCollider, cached);
            return found;
        }

        private static T NearestInner<T>(Vector3 center, float radius, Vector3 from, Func<T, bool> ok, out Collider hitCollider, bool cached) where T : Component
        {
            T best = null;
            hitCollider = null;
            float bestDist = float.MaxValue;
            // a verdict table borrowed from a small pool (the test may itself ask for a nearest thing).
            Dictionary<int, bool> verdict = s_verdicts.Count > 0 ? s_verdicts.Pop() : new Dictionary<int, bool>();
            try
            {
                WorkList wl = ListOf<T>(center, radius, cached); // only the T's, sorted once for everyone
                for (int i = 0; i < wl.Cols.Count; i++)
                {
                    Collider col = wl.Cols[i];
                    T comp = (T)wl.PerCollider[i];
                    if (col == null || comp == null) continue; // destroyed since the scan
                    int id = comp.GetInstanceID();
                    if (!verdict.TryGetValue(id, out bool good)) verdict[id] = good = ok(comp);
                    if (!good) continue;
                    float d = Vector3.Distance(from, col.ClosestPointOnBounds(from));
                    if (d < bestDist) { bestDist = d; best = comp; hitCollider = col; }
                }
                return best;
            }
            finally
            {
                verdict.Clear();
                s_verdicts.Push(verdict);
            }
        }

        private static readonly Stack<Dictionary<int, bool>> s_verdicts = new Stack<Dictionary<int, bool>>();
    }
}

namespace Villagers
{
    /// <summary>
    /// Walking up to a chest. A chest against a wall or tucked between other pieces can't be walked into, so the
    /// villager heads for a clear spot just beside it (looked for once per trip: floor under it, head room, same floor) and
    /// is there when within reach of the chest or on that spot.
    /// </summary>
    internal static class ChestWalk
    {
        /// <summary>Close enough to use the chest (ChestReach, 5 m by default) and in sight of it: no wall, floor or
        /// other piece between the villager's eyes and the chest. People and things lying about don't count.</summary>
        public static bool InReach(Vector3 me, Container c)
        {
            if (c == null || Vector3.Distance(me, c.transform.position) > Mathf.Max(1f, VillagerConfig.ChestReach.Value)) return false;
            Collider box = c.GetComponentInChildren<Collider>();
            Vector3 to = box != null ? box.bounds.center : c.transform.position + Vector3.up * 0.4f;
            Vector3 from = me + Vector3.up * 1.5f;
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.3f) return true;
            int n = Physics.RaycastNonAlloc(from, d / len, s_sight, len, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider col = s_sight[i].collider;
                if (col == null || col.GetComponentInParent<Container>() == c) continue;
                if (col.GetComponentInParent<Character>() != null || col.GetComponentInParent<ItemDrop>() != null) continue;
                return false;
            }
            return true;
        }

        private static readonly RaycastHit[] s_sight = new RaycastHit[16];

        public static Vector3? SpotBy(Container c, Vector3 from)
        {
            if (c == null) return null;
            Vector3 point = c.transform.position;
            Vector3? best = null;
            float bd = float.MaxValue;
            foreach (float r in new[] { 1.1f, 1.5f })
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 30f * Mathf.Deg2Rad;
                    Vector3 p = point + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    if (!Physics.Raycast(p + Vector3.up * 1.8f, Vector3.down, out RaycastHit g, 3.5f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                    if (g.collider != null && g.collider.GetComponentInParent<Container>() == c) continue; // on the chest itself
                    Vector3 foot = g.point;
                    if (Mathf.Abs(foot.y - point.y) > 1.2f || Vector3.Angle(g.normal, Vector3.up) > 40f) continue;
                    if (Physics.CheckCapsule(foot + Vector3.up * 0.55f, foot + Vector3.up * 1.6f, 0.3f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                    float d = (foot - from).sqrMagnitude;
                    if (d < bd) { bd = d; best = foot; }
                }
                if (best.HasValue) break;
            }
            return best;
        }

        /// <summary>One step toward the chest; true once there. spot: kept by the caller for the trip (null: not looked yet).</summary>
        public static bool Reach(Villager v, Container c, ref Vector3? spot, ref bool looked, float dt)
        {
            Vector3 me = v.transform.position;
            Vector3 d = c.transform.position - me;
            float flat = new Vector2(d.x, d.z).magnitude;
            if (flat < 8f) ChestUtil.Prepare(c); // taken over on the way, so it's settled on arrival
            if (InReach(me, c)) { v.StopMoving(); return ChestUtil.Settled(c); }
            if (!looked && flat < 15f) { looked = true; spot = SpotBy(c, me); }
            if (spot.HasValue)
            {
                Vector3 ds = spot.Value - me;
                if (new Vector2(ds.x, ds.z).magnitude <= 0.6f && flat <= 2.8f) return ChestUtil.Settled(c);
                v.MoveTo(spot.Value, 0.4f, dt);
            }
            else v.MoveTo(c.transform.position, 1.8f, dt);
            return false;
        }
    }
}
