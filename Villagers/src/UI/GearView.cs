using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// Under a villager's open pack: what they wear, in the pack's own columns, then what they eat or drink first
    /// (QuickSlots). Worn gear lives in the pack's gear cells (GearSlots), shown here and not in the pack's grid. Click an
    /// item, then a gear slot, for them to wear it (it's also your choice for that place on the Gear tab). Click a worn
    /// item to pick it up; right-click it to put it back in the pack. The quick slots end the second row: a food or a mead
    /// dropped on one sits there, not in the pack, and they use it first.
    ///
    /// With Azumatt's Extended Player Inventory installed the number of those slots follows yours (see AzuEpi). Everything
    /// that reaches into the game's inventory window goes through reflection, so a game update that renames it turns this
    /// off with one line in the log instead of breaking the build.
    /// </summary>
    internal static class GearView
    {
        private static readonly FieldInfo f_container = AccessTools.Field(typeof(InventoryGui), "m_currentContainer");
        private static readonly FieldInfo f_dragItem = AccessTools.Field(typeof(InventoryGui), "m_dragItem");
        private static readonly MethodInfo m_setupDrag = AccessTools.Method(typeof(InventoryGui), "SetupDragItem");
        private static readonly FieldInfo f_dragAmount = AccessTools.Field(typeof(InventoryGui), "m_dragAmount");
        private static readonly FieldInfo f_dragInv = AccessTools.Field(typeof(InventoryGui), "m_dragInventory");

        private const int Gear = 11;
        private const int Helmet = 0, Chest = 1, Legs = 2, Back = 3, Utility = 4, Ammo = 5, Right = 6, Left = 7;
        private static readonly string[] GearNames = { "Helmet", "Chest", "Legs", "Back", "Utility", "Ammo", "Right hand", "Left hand", "Trinket", "Ring", "Belt" };
        // Each spot here, as a gear cell of the pack.
        private static readonly int[] CellOf =
        {
            GearSlots.Helmet, GearSlots.Chest, GearSlots.Legs, GearSlots.Back, GearSlots.Utility, GearSlots.Ammo,
            GearSlots.Right, GearSlots.Left, GearSlots.Trinket, GearSlots.Ring, GearSlots.Belt
        };
        // Written in the corner of each, as the game names its own equipment slots.
        private static readonly string[] SlotNames = { "Helmet", "Chest", "Legs", "Back", "Utility", "Ammo", "Right", "Left", "Trinket", "Ring", "Belt" };

        private const float CapH = 24f;

        private static GameObject s_panel;
        private static RectTransform s_rt;
        private static Transform s_parent;
        private static int s_builtQuick = -1;
        private static float s_builtW;
        private static readonly GameSlot[] s_gear = new GameSlot[Gear];
        private static readonly List<GameSlot> s_quick = new List<GameSlot>();

        private static VillagerPack s_pack;
        private static Villager s_villager;
        private static float s_next;
        private static readonly ItemDrop.ItemData[] s_worn = new ItemDrop.ItemData[Gear];
        private static string[] s_quickItems = new string[QuickSlots.Max];
        // What you just chose for a slot, until whoever runs the villager has saved it.
        private static readonly string[] s_asked = new string[QuickSlots.Max];
        private static readonly float[] s_askedUntil = new float[QuickSlots.Max];

        internal static RectTransform Rect => s_panel != null && s_panel.activeInHierarchy ? s_rt : null;

        /// <summary>From Plugin.Update on your own game, after VillagerFrame.Tick.</summary>
        public static void Tick()
        {
            try { TickInner(); }
            catch (Exception e)
            {
                VLog.Once("gear-view", "The villager gear view stopped: " + e.Message);
                Hide();
            }
        }

        private static void TickInner()
        {
            InventoryGui gui = InventoryGui.instance;
            Transform host = VillagerFrame.Root;
            VillagerPack pack = null;
            if (host != null && gui != null && f_container != null && f_container.GetValue(gui) is Container c && c != null) pack = c.GetComponent<VillagerPack>();
            if (pack == null || !pack.IsValid) { Hide(); return; }

            int quick = QuickSlots.Count;
            float w = VillagerFrame.GridW;
            if (s_panel == null || s_parent != host || s_builtQuick != quick || Mathf.Abs(w - s_builtW) > 1f) Build(host, quick, w);
            if (!s_panel.activeSelf) s_panel.SetActive(true);

            if (pack != s_pack) { s_pack = pack; s_villager = null; s_next = 0f; Array.Clear(s_asked, 0, s_asked.Length); }
            if (Time.unscaledTime < s_next) return;
            s_next = Time.unscaledTime + 0.25f;
            Refresh(pack);
        }

        private static void Hide()
        {
            if (s_panel != null && s_panel.activeSelf) s_panel.SetActive(false);
            s_pack = null;
            s_villager = null;
        }

        /// <summary>The cells are the pack's own size and spacing, in its columns; VillagerFrame places the whole of it.</summary>
        private static void Build(Transform parent, int quick, float gridW)
        {
            if (s_panel != null) UnityEngine.Object.Destroy(s_panel);
            s_quick.Clear();
            s_parent = parent;
            s_builtQuick = quick;
            s_builtW = gridW;
            float size = GameUi.SlotSize, step = GameUi.SlotStep;
            const int cols = GearSlots.Width, rows = GearSlots.GearRows;
            float h = CapH + rows * step - (step - size);

            s_panel = new GameObject("VLG_GearView", typeof(RectTransform));
            s_panel.transform.SetParent(parent, false);
            s_rt = UiKit.Place(s_panel, 0f, 0f, Mathf.Max(gridW, cols * step), h);
            Transform t = s_panel.transform;

            Text cap = KitLook.Words(t, UiKit.SizeSmall, KitLook.Title);
            UiKit.Place(cap.gameObject, 4f, 1f, 300f, 20f);
            cap.text = "Wearing";
            for (int i = 0; i < Gear; i++)
            {
                int idx = i;
                s_gear[i] = Cell(t, i % cols * step, CapH + i / cols * step, size, SlotNames[i], b => OnGearClick(idx, b));
            }

            // the quick slots end the last row, with their words in what's left between them and the gear
            float yQuick = CapH + (rows - 1) * step;
            int gearEnd = Gear - (rows - 1) * cols, from = cols - quick;
            if (from > gearEnd)
            {
                Text first = KitLook.Words(t, UiKit.SizeSmall, KitLook.Title, TextAnchor.MiddleRight);
                first.text = from - gearEnd > 1 ? "Uses first" : "Uses\nfirst";
                UiKit.Place(first.gameObject, gearEnd * step, yQuick, (from - gearEnd) * step - 12f, size);
            }
            for (int i = 0; i < quick; i++)
            {
                int idx = i;
                s_quick.Add(Cell(t, (from + i) * step, yQuick, size, (i + 1).ToString(), b => OnQuickClick(idx, b)));
            }
        }

        private static GameSlot Cell(Transform parent, float x, float y, float size, string label, Action<PointerEventData.InputButton> click)
        {
            // The slot takes the mouse, which also keeps a click here from dropping what's on the cursor.
            GameSlot c = GameSlot.Make(parent, x, y, size);
            c.Label(label);
            c.OnClick(click);
            return c;
        }

        // ---------- filling in ----------

        private static void Refresh(VillagerPack pack)
        {
            if (s_villager == null || !s_villager.IsValid) s_villager = Net.Find<Villager>(pack.VillagerId);
            Villager v = s_villager;
            Inventory inv = pack.Inventory;

            ZDO vz = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(pack.VillagerId) : null;
            s_quickItems = v != null ? QuickSlots.Of(v) : QuickSlots.OfZdo(vz);
            for (int i = 0; i < s_asked.Length; i++)
            {
                if (s_asked[i] == null) continue;
                if (s_asked[i] == s_quickItems[i] || Time.unscaledTime > s_askedUntil[i]) s_asked[i] = null;
                else s_quickItems[i] = s_asked[i];
            }

            // What they wear or hold: the pack's gear cells (tidied first when the pack is open here).
            for (int i = 0; i < Gear; i++) s_worn[i] = null;
            if (GearSlots.Is(inv))
            {
                if (pack.OwnedHere && pack.IsOpen)
                    GearSlots.Tidy(inv, f_dragItem != null ? f_dragItem.GetValue(InventoryGui.instance) as ItemDrop.ItemData : null, s_quickItems, s_quick.Count);
                for (int i = 0; i < Gear; i++) s_worn[i] = GearSlots.At(inv, CellOf[i]);
            }
            else
            {
                foreach (ItemDrop.ItemData it in inv.GetAllItems())
                {
                    if (!it.m_equipped) continue;
                    int slot = SlotOf(it);
                    if (slot == Left && s_worn[Left] != null && it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Torch) slot = Right;
                    if (slot >= 0 && s_worn[slot] == null) s_worn[slot] = it;
                }
            }
            float armor = 0f;
            for (int i = 0; i < Gear; i++)
            {
                ItemDrop.ItemData it = s_worn[i];
                if (it != null)
                {
                    s_gear[i].SetItem(it);
                    s_gear[i].Dim(false);
                    s_gear[i].TipItem(it, "Right-click: take off");
                    if (i <= Back) armor += it.m_shared.m_armor + Mathf.Max(0, it.m_quality - 1) * it.m_shared.m_armorPerLevel;
                }
                else
                {
                    s_gear[i].SetItem(null, "", "", -1f, Color.white);
                    s_gear[i].Tip(GearNames[i], "Drop gear here");
                }
            }
            VillagerFrame.SetJuts($"{armor:0}", $"{Mathf.CeilToInt(inv.GetTotalWeight())}/{Mathf.RoundToInt(GearSlots.CarryLimit(inv))}");

            // What they use first: the stack in the slot, or what's to go there with how many the pack holds.
            for (int i = 0; i < s_quick.Count; i++)
            {
                ItemDrop.ItemData held = GearSlots.Is(inv) ? GearSlots.InQuick(inv, i) : null;
                if (held != null)
                {
                    s_quick[i].SetItem(held, held.m_stack);
                    s_quick[i].Dim(false);
                    s_quick[i].SetAmountColor(Color.white);
                    s_quick[i].TipItem(held, "Used first\nRight-click: back in the pack");
                    continue;
                }
                string prefab = i < s_quickItems.Length ? s_quickItems[i] : "";
                if (prefab.Length == 0)
                {
                    s_quick[i].SetItem(null, "", "", -1f, Color.white);
                    s_quick[i].Tip("Uses first", "Drop food or mead");
                    continue;
                }
                int n = QuickSlots.CountIn(inv, prefab);
                s_quick[i].SetItem(UiKit.ItemIcon(prefab), n.ToString(), "", -1f, Color.white);
                s_quick[i].Dim(n <= 0);
                s_quick[i].SetAmountColor(n > 0 ? Color.white : UiKit.Red);
                s_quick[i].TipItem(UiKit.ItemData(prefab), $"{n}, used first\nRight-click to clear");
            }
        }

        /// <summary>Which gear slot an equipped item sits in, as on a player: bows, shields and left-hand weapons on the left.</summary>
        private static int SlotOf(ItemDrop.ItemData it)
        {
            switch (it.m_shared.m_itemType)
            {
                case ItemDrop.ItemData.ItemType.Helmet: return Helmet;
                case ItemDrop.ItemData.ItemType.Chest: return Chest;
                case ItemDrop.ItemData.ItemType.Legs: return Legs;
                case ItemDrop.ItemData.ItemType.Shoulder: return Back;
                case ItemDrop.ItemData.ItemType.Utility: return Utility;
                case ItemDrop.ItemData.ItemType.Ammo: return Ammo;
                case ItemDrop.ItemData.ItemType.Shield:
                case ItemDrop.ItemData.ItemType.Bow:
                case ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft:
                case ItemDrop.ItemData.ItemType.Torch: return Left;
                case ItemDrop.ItemData.ItemType.OneHandedWeapon:
                case ItemDrop.ItemData.ItemType.TwoHandedWeapon:
                case ItemDrop.ItemData.ItemType.Tool: return Right;
                default: return -1;
            }
        }

        // ---------- clicks ----------

        /// <summary>
        /// A gear slot. With an item on the cursor (from their pack or yours), they wear it there and it becomes
        /// your pick for that slot. With nothing on the cursor, the worn item comes up on the cursor; right-click puts it
        /// back in the pack. Either way that slot goes back to Auto, so they may pick it again once you close the pack.
        /// </summary>
        private static void OnGearClick(int idx, PointerEventData.InputButton button)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            Villager v = s_villager;
            VillagerPack pack = s_pack;
            if (pack == null || !pack.IsValid) return;
            Inventory inv = pack.Inventory;
            if (!GearSlots.Is(inv)) { p.Message(MessageHud.MessageType.Center, "View only"); return; }
            if (v == null || !v.IsValid) { p.Message(MessageHud.MessageType.Center, "Too far away"); return; }
            if (!v.IsMine(p)) { p.Message(MessageHud.MessageType.Center, $"Owner: {v.OwnerName}"); return; }
            if (!pack.OwnedHere) { p.Message(MessageHud.MessageType.Center, "Reopen the pack"); return; }

            int cell = CellOf[idx];
            ItemDrop.ItemData worn = GearSlots.At(inv, cell);
            ItemDrop.ItemData drag = f_dragItem != null ? f_dragItem.GetValue(InventoryGui.instance) as ItemDrop.ItemData : null;
            Inventory dragInv = f_dragInv != null ? f_dragInv.GetValue(InventoryGui.instance) as Inventory : null;

            if (button == PointerEventData.InputButton.Right)
            {
                if (worn == null || drag != null) return;
                Vector2i free = GearSlots.FreeInPack(inv);
                if (free.x < 0) { p.Message(MessageHud.MessageType.Center, "Pack full"); return; }
                worn.m_gridPos = free;
                worn.m_equipped = false;
                inv.Changed();
                ClearLock(p, v, cell, worn);
                s_next = 0f;
                return;
            }
            if (button != PointerEventData.InputButton.Left) return;

            if (drag == null)
            {
                if (worn == null) return;
                worn.m_equipped = false; // on the cursor it reads as a pack item; left where it was, it's put on again
                ClearLock(p, v, cell, worn);
                try { m_setupDrag?.Invoke(InventoryGui.instance, new object[] { worn, inv, worn.m_stack }); }
                catch (Exception e) { VLog.Once("gear-view-pickup", "Couldn't pick up the worn item: " + e.Message); }
                s_next = 0f;
                return;
            }

            int lockSlot = GearLocks.ForCell(cell, drag);
            if (!GearSlots.FitsCell(cell, drag) || (lockSlot >= 0 && !GearLocks.Fits((GearLocks.Slot)lockSlot, drag)))
            {
                p.Message(MessageHud.MessageType.Center, "Wrong slot");
                return;
            }
            Vector2i to = GearSlots.Pos(cell);
            if (dragInv == inv)
            {
                if (drag == worn) { CancelDrag(); return; }
                Vector2i from = drag.m_gridPos;
                if (worn != null)
                {
                    Vector2i back = from.y < GearSlots.PackRows ? from : GearSlots.FreeInPack(inv);
                    if (back.x < 0) { p.Message(MessageHud.MessageType.Center, "Pack full"); return; }
                    worn.m_gridPos = back;
                    worn.m_equipped = false;
                }
                drag.m_gridPos = to;
                drag.m_equipped = true;
                inv.Changed();
            }
            else if (dragInv != null && dragInv == p.GetInventory())
            {
                if (p.IsItemEquiped(drag)) { p.Message(MessageHud.MessageType.Center, "Take it off first"); return; }
                if (worn != null)
                {
                    Vector2i back = GearSlots.FreeInPack(inv);
                    if (back.x < 0) { p.Message(MessageHud.MessageType.Center, "Pack full"); return; }
                    worn.m_gridPos = back;
                    worn.m_equipped = false;
                }
                if (!inv.MoveItemToThis(dragInv, drag, drag.m_stack, to.x, to.y))
                {
                    p.Message(MessageHud.MessageType.Center, "That didn't fit");
                    CancelDrag();
                    return;
                }
                ItemDrop.ItemData placed = inv.GetItemAt(to.x, to.y);
                if (placed != null) placed.m_equipped = true;
                inv.Changed();
            }
            else { p.Message(MessageHud.MessageType.Center, $"Put it in {v.VName}'s pack first"); return; }

            if (lockSlot >= 0) GearLocks.Set(p, v, (GearLocks.Slot)lockSlot, ItemUtil.PrefabName(drag));
            p.Message(MessageHud.MessageType.TopLeft, $"{v.VName} wears {Localization.instance.Localize(drag.m_shared.m_name)}");
            CancelDrag();
            s_next = 0f;
        }

        /// <summary>Taking an item off a slot by hand sends that slot back to Auto, if you had chosen that item.</summary>
        private static void ClearLock(Player p, Villager v, int cell, ItemDrop.ItemData it)
        {
            int slot = GearLocks.ForCell(cell, it);
            if (slot < 0) return;
            if (GearLocks.Of(v, (GearLocks.Slot)slot) == ItemUtil.PrefabName(it)) GearLocks.Set(p, v, (GearLocks.Slot)slot, "");
        }

        /// <summary>
        /// A quick slot. A food or mead on the cursor (from their pack or yours) goes in, and what was there goes back in
        /// the pack. With nothing on the cursor its stack comes up on the cursor; right-click puts it back in the pack.
        /// Either way they no longer use it first.
        /// </summary>
        private static void OnQuickClick(int idx, PointerEventData.InputButton button)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            Villager v = s_villager;
            VillagerPack pack = s_pack;
            if (pack == null || !pack.IsValid) return;
            Inventory inv = pack.Inventory;
            if (!GearSlots.Is(inv)) { p.Message(MessageHud.MessageType.Center, "View only"); return; }
            if (v == null || !v.IsValid) { p.Message(MessageHud.MessageType.Center, "Too far away"); return; }
            if (!v.IsMine(p)) { p.Message(MessageHud.MessageType.Center, $"Owner: {v.OwnerName}"); return; }
            if (!pack.OwnedHere) { p.Message(MessageHud.MessageType.Center, "Reopen the pack"); return; }

            ItemDrop.ItemData held = GearSlots.InQuick(inv, idx);
            ItemDrop.ItemData drag = f_dragItem != null ? f_dragItem.GetValue(InventoryGui.instance) as ItemDrop.ItemData : null;
            Inventory dragInv = f_dragInv != null ? f_dragInv.GetValue(InventoryGui.instance) as Inventory : null;

            if (button == PointerEventData.InputButton.Right)
            {
                if (drag != null) { CancelDrag(); return; }
                if (held != null && !BackInPack(p, inv, held)) return;
                Choose(p, v, idx, "");
                return;
            }
            if (button != PointerEventData.InputButton.Left) return;

            if (drag == null)
            {
                if (held == null) { p.Message(MessageHud.MessageType.Center, "Drop a food or mead here"); return; }
                Choose(p, v, idx, ""); // left where it was, it goes back in the pack
                try { m_setupDrag?.Invoke(InventoryGui.instance, new object[] { held, inv, held.m_stack }); }
                catch (Exception e) { VLog.Once("gear-view-pickup-quick", "Couldn't pick up what's in the quick slot: " + e.Message); }
                return;
            }
            if (!QuickSlots.Fits(drag)) { p.Message(MessageHud.MessageType.Center, "Food or mead only"); return; }

            string prefab = ItemUtil.PrefabName(drag);
            bool same = held != null && ItemUtil.PrefabName(held) == prefab;
            Vector2i to = GearSlots.QuickPos(idx);
            if (dragInv == inv)
            {
                // the same food again: Tidy tops the slot up from the pack
                if (drag != held && !same)
                {
                    if (held != null) held.m_gridPos = drag.m_gridPos;
                    drag.m_gridPos = to;
                    inv.Changed();
                }
            }
            else if (dragInv != null && dragInv == p.GetInventory())
            {
                int n = f_dragAmount != null && f_dragAmount.GetValue(InventoryGui.instance) is int picked ? Mathf.Clamp(picked, 1, drag.m_stack) : drag.m_stack;
                if (same) n = Mathf.Min(n, held.m_shared.m_maxStackSize - held.m_stack);
                else if (held != null && !BackInPack(p, inv, held)) return;
                if (n > 0 && !inv.MoveItemToThis(dragInv, drag, n, to.x, to.y))
                {
                    p.Message(MessageHud.MessageType.Center, "That didn't fit");
                    CancelDrag();
                    s_next = 0f;
                    return;
                }
            }
            else { p.Message(MessageHud.MessageType.Center, $"Put it in {v.VName}'s pack first"); return; }

            Choose(p, v, idx, prefab);
            p.Message(MessageHud.MessageType.TopLeft, $"{v.VName} keeps {Localization.instance.Localize(drag.m_shared.m_name)} at hand");
            CancelDrag();
        }

        private static void Choose(Player p, Villager v, int slot, string prefab)
        {
            if (!QuickSlots.Set(p, v, slot, prefab)) return;
            s_asked[slot] = prefab;
            s_askedUntil[slot] = Time.unscaledTime + 3f;
            s_next = 0f;
        }

        private static bool BackInPack(Player p, Inventory inv, ItemDrop.ItemData it)
        {
            Vector2i free = GearSlots.FreeInPack(inv);
            if (free.x < 0) { p.Message(MessageHud.MessageType.Center, "Pack full"); return false; }
            it.m_gridPos = free;
            inv.Changed();
            return true;
        }

        private static void CancelDrag()
        {
            try { m_setupDrag?.Invoke(InventoryGui.instance, new object[] { null, null, 1 }); }
            catch (Exception e) { VLog.Once("gear-view-drag", "Couldn't let go of the dragged item: " + e.Message); }
        }
    }
}
