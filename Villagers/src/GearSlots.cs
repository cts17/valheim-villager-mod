using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Worn gear sits in its gear slot, not in the pack grid.
    ///
    /// A hired villager's pack is 8 by 6. The top four rows are the pack you see; the bottom two rows are gear
    /// cells, one per slot (right hand, left hand, helmet, chest, legs, back, utility, ammo, then trinket, ring and
    /// belt), then the quick slots: a food or mead chosen for one sits there, not in the pack. What they wear sits in its cell. Because it stays in the same container, saving, loading, multiplayer
    /// and death drops work as they did: only the window hides the gear rows, and the pack's free space counts only
    /// the rows you see. The gear view beside the pack shows the gear cells.
    ///
    /// Trinket, ring and belt are our own slots (the game gives a character one utility slot): we put on their
    /// equip effect ourselves (see Villager.Gear). Which slot a utility item takes comes from the item: rings and
    /// belts by their name or what they do (more carry weight means a belt), trinkets by their item type, and with
    /// Azumatt's Extended Player Inventory installed, its own slot categories first (see AzuEpi.Category).
    ///
    /// If any of the four game methods we lean on is missing (a game update), the gear rows just show in the pack
    /// window as two more rows, and everything else works the same.
    /// </summary>
    internal static class GearSlots
    {
        // 6 by 5: three rows of pack, two rows of gear cells. 8 by 6 (asked for): four rows of eight
        // in the pack, two rows of gear cells (16 cells for the 11 slots). Worn gear is filed into its new cell from what
        // the villager wears (Villager.FileGear), and what sat in the old gear rows goes back in the pack.
        public const int Width = 8, PackRows = 4, GearRows = 2, Height = PackRows + GearRows;

        // Cells 0-7 follow the game's own slots; 8-10 are ours.
        public const int Right = 0, Left = 1, Helmet = 2, Chest = 3, Legs = 4, Back = 5, Utility = 6, Ammo = 7, Trinket = 8, Ring = 9, Belt = 10;
        public const int Cells = 11, Natives = 8;

        /// <summary>Our own slots, in cell order after the game's: Trinket, Ring, Belt.</summary>
        public enum Extra { Trinket = 0, Ring = 1, Belt = 2 }
        public const int Extras = 3;

        public enum Kind { None, Utility, Ring, Belt, Trinket }

        public static Vector2i Pos(int cell) => new Vector2i(cell % Width, PackRows + cell / Width);

        /// <summary>The spare cells after the gear hold what's in the quick slots.</summary>
        public const int QuickCells = Width * GearRows - Cells;

        public static Vector2i QuickPos(int slot) => Pos(Cells + slot);

        /// <summary>The quick slot at a grid spot, or -1.</summary>
        public static int QuickAt(Vector2i p)
        {
            if (p.y < PackRows || p.y >= Height || p.x < 0 || p.x >= Width) return -1;
            return Mathf.Max(-1, (p.y - PackRows) * Width + p.x - Cells);
        }

        public static ItemDrop.ItemData InQuick(Inventory inv, int slot)
        {
            if (inv == null || slot < 0 || slot >= QuickCells) return null;
            Vector2i p = QuickPos(slot);
            return inv.GetItemAt(p.x, p.y);
        }

        /// <summary>The gear cell at a grid spot, or -1 in the pack rows or a spare cell.</summary>
        public static int CellAt(Vector2i p)
        {
            if (p.y < PackRows || p.x < 0 || p.x >= Width) return -1;
            int c = (p.y - PackRows) * Width + p.x;
            return c < Cells ? c : -1;
        }

        // ---------- which inventories have gear rows ----------

        private static readonly ConditionalWeakTable<Inventory, object> s_packs = new ConditionalWeakTable<Inventory, object>();
        private static readonly object s_mark = new object();

        public static void Register(Inventory inv)
        {
            if (inv == null || inv.GetWidth() != Width || inv.GetHeight() != Height) return;
            object o;
            if (!s_packs.TryGetValue(inv, out o)) s_packs.Add(inv, s_mark);
        }

        public static bool Is(Inventory inv)
        {
            if (inv == null || inv.GetHeight() != Height || inv.GetWidth() != Width) return false;
            object o;
            return s_packs.TryGetValue(inv, out o);
        }

        public static ItemDrop.ItemData At(Inventory inv, int cell)
        {
            if (inv == null || cell < 0 || cell >= Cells) return null;
            Vector2i p = Pos(cell);
            return inv.GetItemAt(p.x, p.y);
        }

        /// <summary>A free spot in the pack rows, or (-1,-1).</summary>
        public static Vector2i FreeInPack(Inventory inv)
        {
            int w = inv.GetWidth();
            for (int y = 0; y < PackRows; y++)
                for (int x = 0; x < w; x++)
                    if (inv.GetItemAt(x, y) == null) return new Vector2i(x, y);
            return new Vector2i(-1, -1);
        }

        /// <summary>Free spots a pack has for new things: only its pack rows count. Use this in our own code, since the
        /// game may copy its own short version into callers, past the patch.</summary>
        public static int EmptySlots(Inventory inv) => Is(inv) ? inv.GetWidth() * PackRows - InPackRows(inv) : inv.GetEmptySlots();

        private static int InPackRows(Inventory inv)
        {
            int n = 0;
            List<ItemDrop.ItemData> all = inv.GetAllItems();
            for (int i = 0; i < all.Count; i++) if (all[i].m_gridPos.y < PackRows) n++;
            return n;
        }

        // ---------- what goes where ----------

        /// <summary>Whether an item may sit in a gear cell.</summary>
        public static bool FitsCell(int cell, ItemDrop.ItemData it)
        {
            if (it == null) return false;
            var t = it.m_shared.m_itemType;
            switch (cell)
            {
                case Right:
                case Left:
                    return t == ItemDrop.ItemData.ItemType.OneHandedWeapon || t == ItemDrop.ItemData.ItemType.TwoHandedWeapon
                        || t == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft || t == ItemDrop.ItemData.ItemType.Bow
                        || t == ItemDrop.ItemData.ItemType.Shield || t == ItemDrop.ItemData.ItemType.Torch || t == ItemDrop.ItemData.ItemType.Tool;
                case Helmet: return t == ItemDrop.ItemData.ItemType.Helmet;
                case Chest: return t == ItemDrop.ItemData.ItemType.Chest;
                case Legs: return t == ItemDrop.ItemData.ItemType.Legs;
                case Back: return t == ItemDrop.ItemData.ItemType.Shoulder;
                case Utility: return t == ItemDrop.ItemData.ItemType.Utility;
                case Ammo: return t == ItemDrop.ItemData.ItemType.Ammo;
                case Trinket: return KindOf(it) == Kind.Trinket;
                case Ring: return KindOf(it) == Kind.Ring;
                case Belt: return KindOf(it) == Kind.Belt;
            }
            return false;
        }

        private static readonly int s_trinketType = TrinketType();
        private static int TrinketType()
        {
            try
            {
                string[] names = Enum.GetNames(typeof(ItemDrop.ItemData.ItemType));
                Array values = Enum.GetValues(typeof(ItemDrop.ItemData.ItemType));
                for (int i = 0; i < names.Length; i++) if (names[i] == "Trinket") return Convert.ToInt32(values.GetValue(i));
            }
            catch { }
            return -1; // a game without trinkets
        }

        public static bool IsTrinket(ItemDrop.ItemData it) => it != null && s_trinketType >= 0 && (int)it.m_shared.m_itemType == s_trinketType;

        private static readonly Dictionary<ItemDrop.ItemData.SharedData, Kind> s_kinds = new Dictionary<ItemDrop.ItemData.SharedData, Kind>();

        /// <summary>Which of the utility-type slots an item takes: trinket, ring, belt, plain utility, or none.</summary>
        public static Kind KindOf(ItemDrop.ItemData it)
        {
            if (it == null) return Kind.None;
            Kind k;
            if (s_kinds.TryGetValue(it.m_shared, out k)) return k;
            k = Work(it);
            s_kinds[it.m_shared] = k;
            return k;
        }

        private static Kind Work(ItemDrop.ItemData it)
        {
            if (IsTrinket(it)) return Kind.Trinket;
            if (it.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Utility) return Kind.None;
            Kind azu = AzuEpi.Category(it); // Azumatt's own categories, when it's installed and says
            if (azu != Kind.None) return azu;
            string prefab = it.m_dropPrefab ? it.m_dropPrefab.name : "";
            string shared = it.m_shared.m_name ?? "";
            if (HasWord(prefab, "Ring") || HasWord(shared, "ring")) return Kind.Ring;
            if (HasWord(prefab, "Belt") || HasWord(shared, "belt") || MoreCarry(it)) return Kind.Belt;
            return Kind.Utility;
        }

        private static bool MoreCarry(ItemDrop.ItemData it)
        {
            try { return it.m_shared.m_equipStatusEffect is SE_Stats st && st.m_addMaxCarryWeight > 0f; }
            catch { return false; }
        }

        private static readonly List<int> s_carrySeen = new List<int>();

        /// <summary>
        /// How heavy a villager's pack can get: the MaxCarryWeight setting plus what their worn gear adds (Megingjord).
        /// Read from the items, not the running effects, so it's right on every player's screen. The same effect on two
        /// items counts once, as in the game.
        /// </summary>
        public static float CarryLimit(Inventory inv)
        {
            float start = VillagerConfig.MaxCarryWeight.Value, limit = start;
            if (inv == null) return limit;
            s_carrySeen.Clear();
            List<ItemDrop.ItemData> all = inv.GetAllItems();
            for (int i = 0; i < all.Count; i++)
            {
                StatusEffect se = all[i].m_equipped ? all[i].m_shared.m_equipStatusEffect : null;
                if (se == null) continue;
                int hash = se.NameHash();
                if (s_carrySeen.Contains(hash)) continue;
                s_carrySeen.Add(hash);
                float before = limit;
                try { se.ModifyMaxCarryWeight(start, ref limit); }
                catch { limit = before; } // another mod's effect that only works on someone wearing it
            }
            return limit;
        }

        /// <summary>The word on its own: "JC_Ring_Red", "BeltStrength", "$item_beltstrength", but not "String" or "Earring".</summary>
        internal static bool HasWord(string s, string word)
        {
            if (string.IsNullOrEmpty(s)) return false;
            int from = 0;
            while (true)
            {
                int i = s.IndexOf(word, from, StringComparison.OrdinalIgnoreCase);
                if (i < 0) return false;
                int j = i + word.Length;
                bool start = i == 0 || !char.IsLetter(s[i - 1]) || (char.IsLower(s[i - 1]) && char.IsUpper(s[i]));
                bool end = j >= s.Length || !char.IsLetter(s[j]) || char.IsUpper(s[j]) || (i > 0 && s[i - 1] == '_');
                if (start && end) return true;
                from = i + 1;
            }
        }

        /// <summary>A light: the Wisplight (prefab Demister) or anything whose effect is the game's demister.</summary>
        public static bool IsLight(ItemDrop.ItemData it)
        {
            if (it == null) return false;
            string prefab = it.m_dropPrefab ? it.m_dropPrefab.name : "";
            if (prefab.IndexOf("Demister", StringComparison.OrdinalIgnoreCase) >= 0 || prefab.IndexOf("Wisp", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            StatusEffect se = it.m_shared.m_equipStatusEffect;
            return se != null && se.GetType().Name.IndexOf("Demister", StringComparison.Ordinal) >= 0;
        }

        // Trinkets: their effect comes when adrenaline is full. Read by name, so a game without them still builds.
        private static readonly FieldInfo f_fullSE = AccessTools.Field(typeof(ItemDrop.ItemData.SharedData), "m_fullAdrenalineSE");
        private static readonly FieldInfo f_maxAdrenaline = AccessTools.Field(typeof(ItemDrop.ItemData.SharedData), "m_maxAdrenaline");

        public static StatusEffect FullAdrenalineSE(ItemDrop.ItemData it)
        {
            if (it == null || f_fullSE == null) return null;
            try { return f_fullSE.GetValue(it.m_shared) as StatusEffect; } catch { return null; }
        }

        public static float MaxAdrenaline(ItemDrop.ItemData it)
        {
            if (it == null || f_maxAdrenaline == null) return 0f;
            try { return Convert.ToSingle(f_maxAdrenaline.GetValue(it.m_shared)); } catch { return 0f; }
        }

        // ---------- tidying ----------

        /// <summary>
        /// While a player has the pack open: anything in the gear rows that doesn't fit its cell goes back in the pack,
        /// and the equipped marks follow the rows (gear cells worn, pack rows not). Then the quick slots, of which the
        /// window shows the first few. Only on the game that holds the pack.
        /// </summary>
        public static void Tidy(Inventory inv, ItemDrop.ItemData onCursor, string[] quick, int shown)
        {
            if (!Is(inv)) return;
            bool changed = false;
            List<ItemDrop.ItemData> all = inv.GetAllItems();
            for (int i = 0; i < all.Count; i++)
            {
                ItemDrop.ItemData it = all[i];
                if (it == onCursor) continue; // picked up: it reads as a pack item until it lands
                if (it.m_gridPos.y < PackRows) { if (it.m_equipped) { it.m_equipped = false; changed = true; } continue; }
                if (QuickAt(it.m_gridPos) >= 0) continue; // FileQuick's
                int c = CellAt(it.m_gridPos);
                if (c >= 0 && FitsCell(c, it)) { if (!it.m_equipped) { it.m_equipped = true; changed = true; } continue; }
                Vector2i free = FreeInPack(inv);
                if (free.x < 0) continue; // a full pack: it waits, worn by nobody, until there's room
                it.m_gridPos = free;
                it.m_equipped = false;
                changed = true;
            }
            if (FileQuick(inv, quick, shown, onCursor)) changed = true;
            if (changed) inv.Changed();
        }

        /// <summary>
        /// Puts a stack of what's chosen for each quick slot in its cell, filled up from the pack, and what's no longer
        /// chosen back in the pack. With no room there it waits in its cell. True when anything moved; the caller saves.
        /// </summary>
        internal static bool FileQuick(Inventory inv, string[] quick, int slots, ItemDrop.ItemData onCursor)
        {
            bool changed = false;
            // first out, then in: one slot's leftover may be what another one asks for
            for (int i = 0; i < QuickCells; i++)
            {
                ItemDrop.ItemData it = InQuick(inv, i);
                if (it == null || it == onCursor) continue;
                if (it.m_equipped) { it.m_equipped = false; changed = true; }
                if (ItemUtil.PrefabName(it) == Wanted(quick, i, slots)) continue;
                Vector2i free = FreeInPack(inv);
                if (free.x < 0) continue;
                it.m_gridPos = free;
                changed = true;
            }
            for (int i = 0; i < QuickCells; i++)
            {
                string want = Wanted(quick, i, slots);
                if (want.Length == 0) continue;
                ItemDrop.ItemData held = InQuick(inv, i);
                if (held != null && (held == onCursor || ItemUtil.PrefabName(held) != want)) continue;
                List<ItemDrop.ItemData> all = inv.GetAllItems();
                if (held == null)
                {
                    foreach (ItemDrop.ItemData it in all)
                        if (it != onCursor && it.m_gridPos.y < PackRows && !it.m_equipped && ItemUtil.PrefabName(it) == want && (held == null || it.m_stack > held.m_stack)) held = it;
                    if (held == null) continue;
                    held.m_gridPos = QuickPos(i);
                    changed = true;
                }
                ItemUtil.CurrentStackSize(held);
                for (int k = all.Count - 1; k >= 0; k--)
                {
                    ItemDrop.ItemData it = all[k];
                    int n = Mathf.Min(held.m_shared.m_maxStackSize - held.m_stack, it.m_stack);
                    if (n <= 0 || it == held || it == onCursor || it.m_gridPos.y >= PackRows || ItemUtil.PrefabName(it) != want
                        || it.m_cheated != held.m_cheated || !held.IsSameType(it)) continue;
                    held.m_stack += n;
                    it.m_stack -= n;
                    if (it.m_stack <= 0) all.RemoveAt(k);
                    changed = true;
                }
            }
            return changed;
        }

        private static string Wanted(string[] quick, int slot, int slots) => quick != null && slot < slots && slot < quick.Length ? quick[slot] ?? "" : "";

        /// <summary>Before a tombstone: everything in the gear rows into the pack rows, and what won't fit on the ground.</summary>
        public static void Unfile(Inventory inv, Vector3 spill)
        {
            if (!Is(inv)) return;
            s_tmp.Clear();
            foreach (ItemDrop.ItemData it in inv.GetAllItems()) if (it.m_gridPos.y >= PackRows) s_tmp.Add(it);
            if (s_tmp.Count == 0) return;
            foreach (ItemDrop.ItemData it in s_tmp)
            {
                it.m_equipped = false;
                Vector2i free = FreeInPack(inv);
                if (free.x >= 0) { it.m_gridPos = free; continue; }
                ItemDrop.DropItem(it, it.m_stack, spill + UnityEngine.Random.insideUnitSphere * 0.5f + Vector3.up * 0.5f, Quaternion.identity);
                inv.RemoveItem(it);
            }
            s_tmp.Clear();
            inv.Changed();
        }

        private static readonly List<ItemDrop.ItemData> s_tmp = new List<ItemDrop.ItemData>();

        // ---------- patches ----------

        public static void Patch(Harmony h)
        {
            MethodBase find = AccessTools.Method(typeof(Inventory), "FindEmptySlot", new[] { typeof(bool) });
            MethodBase have = AccessTools.Method(typeof(Inventory), "HaveEmptySlot");
            MethodBase empty = AccessTools.Method(typeof(Inventory), "GetEmptySlots");
            MethodBase grid = AccessTools.Method(typeof(InventoryGrid), "UpdateGui");
            if (find == null || have == null || empty == null || grid == null)
            {
                Plugin.Log.LogWarning("Gear slots: a game method changed, so villagers' worn gear shows as two more rows in their pack.");
                return;
            }
            try
            {
                h.Patch(find, prefix: new HarmonyMethod(typeof(GearSlots), nameof(FindEmptySlotPrefix)));
                h.Patch(have, postfix: new HarmonyMethod(typeof(GearSlots), nameof(HaveEmptySlotPostfix)));
                h.Patch(empty, postfix: new HarmonyMethod(typeof(GearSlots), nameof(GetEmptySlotsPostfix)));
                h.Patch(grid, prefix: new HarmonyMethod(typeof(GearSlots), nameof(GridPrefix)),
                    finalizer: new HarmonyMethod(typeof(GearSlots), nameof(GridFinalizer)));
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Gear slots: couldn't hide the gear rows (" + e.Message + "); worn gear shows as two more rows in the pack.");
                try { h.Unpatch(find, HarmonyPatchType.All, h.Id); h.Unpatch(have, HarmonyPatchType.All, h.Id); h.Unpatch(empty, HarmonyPatchType.All, h.Id); h.Unpatch(grid, HarmonyPatchType.All, h.Id); }
                catch { }
                return;
            }

            // the game's own "is there room" counts every square of the grid, gear cells too: with the pack rows full it still
            // said yes, and only part of a stack went in while the rest was dropped or kept as well (copies).
            foreach (Type what in new[] { typeof(ItemDrop.ItemData), typeof(GameObject) })
            {
                MethodBase can = AccessTools.Method(typeof(Inventory), "CanAddItem", new[] { what, typeof(int) });
                try
                {
                    if (can == null) throw new Exception("not found");
                    h.Patch(can, postfix: new HarmonyMethod(typeof(GearSlots), what == typeof(GameObject) ? nameof(CanAddPrefabPostfix) : nameof(CanAddItemPostfix)));
                }
                catch (Exception e) { Plugin.Log.LogWarning($"Gear slots: a full pack may still say it has room for a {what.Name} ({e.Message})"); }
            }

            // a pack saved when it was 8 by 6 loads at that size, so nothing it held is left out; FileGear then
            // puts what's outside the grid back in the pack (or at their feet when it's full). The pack is 8 by 6
            // again, so this now only matters if the size changes once more.
            // Load has more than one overload now; asking by name alone threw and stopped the mod's start-up.
            MethodBase load = null;
            try { load = AccessTools.Method(typeof(Inventory), "Load", new[] { typeof(ZPackage) }); }
            catch (Exception e) { Plugin.Log.LogWarning("Gear slots: couldn't find Inventory.Load (" + e.Message + ")"); }
            if (load != null)
            {
                try { h.Patch(load, prefix: new HarmonyMethod(typeof(GearSlots), nameof(LoadPrefix)), finalizer: new HarmonyMethod(typeof(GearSlots), nameof(LoadFinalizer))); }
                catch (Exception e) { Plugin.Log.LogWarning("Gear slots: a pack saved 8 wide may lose what was in its last two columns (" + e.Message + ")"); }
            }

            // "Take all" leaves what they wear: it's out of sight now, so taking it would surprise you.
            MethodBase moveAll = AccessTools.Method(typeof(Inventory), "MoveAll", new[] { typeof(Inventory) });
            if (moveAll == null) return;
            try
            {
                h.Patch(moveAll, prefix: new HarmonyMethod(typeof(GearSlots), nameof(MoveAllPrefix)),
                    finalizer: new HarmonyMethod(typeof(GearSlots), nameof(MoveAllFinalizer)));
            }
            catch (Exception e) { Plugin.Log.LogWarning("Gear slots: Take all may also take villagers' worn gear (" + e.Message + ")"); }
        }

        private static void CanAddItemPostfix(Inventory __instance, ItemDrop.ItemData __0, int __1, ref bool __result)
        {
            if (__result && Is(__instance)) __result = HasRoom(__instance, __0, __1);
        }

        private static void CanAddPrefabPostfix(Inventory __instance, GameObject __0, int __1, ref bool __result)
        {
            if (!__result || !Is(__instance)) return;
            ItemDrop d = __0 != null ? __0.GetComponent<ItemDrop>() : null;
            if (d != null) __result = HasRoom(__instance, d.m_itemData, __1);
        }

        /// <summary>Room for the whole stack: in the free squares of the pack rows, and on top of stacks AddItem would top up.</summary>
        private static bool HasRoom(Inventory inv, ItemDrop.ItemData it, int stack) =>
            it != null && Room(inv, it) >= (stack <= 0 ? it.m_stack : stack);

        /// <summary>How many more of an item a pack has squares for.</summary>
        internal static int Room(Inventory inv, ItemDrop.ItemData it)
        {
            int max = Mathf.Max(1, it.m_shared.m_maxStackSize);
            int room = EmptySlots(inv) * max;
            if (max > 1)
                foreach (ItemDrop.ItemData o in inv.GetAllItems())
                    if (o.m_shared.m_name == it.m_shared.m_name && o.m_quality == it.m_quality && o.m_worldLevel == it.m_worldLevel && o.m_stack < max)
                        room += max - o.m_stack;
            return room;
        }

        private const int OldWidth = 8, OldHeight = 6;

        private static void LoadPrefix(Inventory __instance, out bool __state)
        {
            __state = Is(__instance);
            if (!__state) return;
            __instance.m_width = OldWidth;
            __instance.m_height = OldHeight;
        }

        private static Exception LoadFinalizer(Inventory __instance, bool __state, Exception __exception)
        {
            if (__state)
            {
                __instance.m_width = Width;
                __instance.m_height = Height;
            }
            return __exception;
        }

        private static readonly List<ItemDrop.ItemData> s_moveFull = new List<ItemDrop.ItemData>();
        private static Inventory s_moving;

        private static void MoveAllPrefix(Inventory __0)
        {
            if (s_moving != null || !Is(__0)) return;
            s_moveFull.Clear();
            foreach (ItemDrop.ItemData it in __0.m_inventory) if (s_inGearRows(it)) s_moveFull.Add(it); // the same ones RemoveAll takes out
            if (s_moveFull.Count == 0) return;
            __0.m_inventory.RemoveAll(s_inGearRows);
            s_moving = __0;
        }

        private static Exception MoveAllFinalizer(Exception __exception)
        {
            Inventory inv = s_moving;
            if (inv != null)
            {
                s_moving = null;
                inv.m_inventory.AddRange(s_moveFull);
                s_moveFull.Clear();
                inv.Changed();
            }
            return __exception;
        }

        // New items only go into the pack rows.
        private static bool FindEmptySlotPrefix(Inventory __instance, bool __0, ref Vector2i __result)
        {
            if (!Is(__instance)) return true;
            int w = __instance.GetWidth();
            if (__0)
            {
                for (int y = 0; y < PackRows; y++)
                    for (int x = 0; x < w; x++)
                        if (__instance.GetItemAt(x, y) == null) { __result = new Vector2i(x, y); return false; }
            }
            else
            {
                for (int y = PackRows - 1; y >= 0; y--)
                    for (int x = 0; x < w; x++)
                        if (__instance.GetItemAt(x, y) == null) { __result = new Vector2i(x, y); return false; }
            }
            __result = new Vector2i(-1, -1);
            return false;
        }

        private static void HaveEmptySlotPostfix(Inventory __instance, ref bool __result)
        {
            if (Is(__instance)) __result = InPackRows(__instance) < __instance.GetWidth() * PackRows;
        }

        private static void GetEmptySlotsPostfix(Inventory __instance, ref int __result)
        {
            if (Is(__instance)) __result = __instance.GetWidth() * PackRows - InPackRows(__instance);
        }

        // The window draws a pack as its pack rows: the gear rows step out of the item list while it draws.
        private static readonly List<ItemDrop.ItemData> s_full = new List<ItemDrop.ItemData>();
        // and anything outside the grid (a pack saved 8 wide), until FileGear puts it back in the pack.
        private static readonly Predicate<ItemDrop.ItemData> s_inGearRows = it => it.m_gridPos.y >= PackRows || it.m_gridPos.x >= Width || it.m_gridPos.x < 0 || it.m_gridPos.y < 0;
        private static Inventory s_drawing;

        private static void GridPrefix(InventoryGrid __instance)
        {
            Inventory inv = __instance.GetInventory();
            if (s_drawing != null || !Is(inv)) return;
            s_full.Clear();
            s_full.AddRange(inv.m_inventory);
            inv.m_inventory.RemoveAll(s_inGearRows);
            inv.m_height = PackRows;
            s_drawing = inv;
        }

        private static Exception GridFinalizer(Exception __exception)
        {
            Inventory inv = s_drawing;
            if (inv != null)
            {
                s_drawing = null;
                inv.m_height = Height;
                inv.m_inventory.Clear();
                inv.m_inventory.AddRange(s_full);
                s_full.Clear();
            }
            return __exception;
        }
    }
}
