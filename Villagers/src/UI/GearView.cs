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
    /// 0.31.0: the villager gear view. While a villager's pack is open, a panel beside the pack window shows what they
    /// wear and hold, laid out the way Azumatt's Extended Player Inventory (AzuEPI) lays out your own equipment row:
    /// Helmet, Chest, Legs, Back, Utility, Ammo, Right hand, Left hand, with an armor total, then their quick slots
    /// (see QuickSlots), then a few lines on health, role, stance and weapon.
    ///
    /// AzuEPI's API only covers the player's own inventory, so this panel is ours, written fresh; with AzuEPI installed
    /// the number of quick slots follows yours (see AzuEpi). Quick slots take a food or mead: click one in the pack (it
    /// sticks to the cursor, as when you move it), then click a quick slot. The item stays in the pack. Right-click a
    /// quick slot to clear it.
    ///
    /// 0.113.0: worn gear lives in the pack's gear cells (see GearSlots), shown here and not in the pack grid, with
    /// three more slots: Trinket, Ring and Belt. Click an item, then a gear slot, and they wear it (it's also chosen
    /// for that slot in the villager panel). Click a worn item to pick it up; right-click it to put it back in the pack.
    ///
    /// Everything that reaches into the game's inventory window (the open container, the item on the cursor) goes
    /// through reflection, so a game update that renames them turns the panel off with one line in the log instead of
    /// breaking the build.
    /// </summary>
    internal static class GearView
    {
        private static readonly FieldInfo f_container = AccessTools.Field(typeof(InventoryGui), "m_currentContainer");
        private static readonly FieldInfo f_dragItem = AccessTools.Field(typeof(InventoryGui), "m_dragItem");
        private static readonly MethodInfo m_setupDrag = AccessTools.Method(typeof(InventoryGui), "SetupDragItem");
        private static readonly FieldInfo f_dragInv = AccessTools.Field(typeof(InventoryGui), "m_dragInventory");

        private const int Gear = 11;
        private const int Helmet = 0, Chest = 1, Legs = 2, Back = 3, Utility = 4, Ammo = 5, Right = 6, Left = 7, Trinket = 8, Ring = 9, Belt = 10;
        private static readonly string[] GearNames = { "Helmet", "Chest", "Legs", "Back", "Utility", "Ammo", "Right hand", "Left hand", "Trinket", "Ring", "Belt" };
        // Each spot here, as a gear cell of the pack.
        private static readonly int[] CellOf =
        {
            GearSlots.Helmet, GearSlots.Chest, GearSlots.Legs, GearSlots.Back, GearSlots.Utility, GearSlots.Ammo,
            GearSlots.Right, GearSlots.Left, GearSlots.Trinket, GearSlots.Ring, GearSlots.Belt
        };

        private const float CellSize = 54f, Gap = 8f, Pad = 14f, RowH = CellSize + 18f, Cols = 3;
        private const float NarrowW = Cols * CellSize + (Cols - 1) * Gap + Pad * 2f;
        private static float W = NarrowW;              // 0.120.1: wide under the pack in the one-panel layout
        private static bool s_builtOne;                // 0.120.1: built for the one-panel layout
        private static float s_builtPackW;
        internal static RectTransform Rect => s_panel != null && s_panel.activeInHierarchy ? s_rt : null;

        private class Cell
        {
            public Image Frame, Icon;
            public Text Amount, Quality, Label;
            public UiKit.Bar Durability;
            public HoverHint Hint; // 0.120.1: the one-panel layout's hover text
        }

        private static GameObject s_panel;
        private static RectTransform s_rt;
        private static Transform s_parent;
        private static int s_builtQuick = -1;
        private static string s_side = "";
        private static readonly Cell[] s_gear = new Cell[Gear];
        private static readonly List<Cell> s_quick = new List<Cell>();
        private static Text s_title, s_armor, s_stats, s_hint;

        private static VillagerPack s_pack;
        private static Villager s_villager;
        private static float s_next;
        private static readonly ItemDrop.ItemData[] s_worn = new ItemDrop.ItemData[Gear];
        private static string[] s_quickItems = new string[QuickSlots.Max];
        private static int s_hoverGear = -1, s_hoverQuick = -1;

        // ---------- every frame ----------

        /// <summary>From Plugin.Update on your own game.</summary>
        public static void Tick(Player p)
        {
            try { TickInner(p); }
            catch (Exception e)
            {
                VLog.Once("gear-view", "The villager gear view stopped: " + e.Message);
                Hide();
            }
        }

        private static void TickInner(Player p)
        {
            InventoryGui gui = InventoryGui.instance;
            VillagerPack pack = null;
            if (VillagerConfig.GearView.Value && gui != null && f_container != null && InventoryGui.IsVisible())
            {
                Container c = f_container.GetValue(gui) as Container;
                if (c != null) pack = c.GetComponent<VillagerPack>();
            }
            if (pack == null || !pack.IsValid || gui.m_container == null) { Hide(); return; }

            int quick = QuickSlots.Count;
            string side = VillagerConfig.GearViewSide.Value == "Left" ? "Left" : "Right";
            bool one = VillagerFrame.On;
            float packW = one && VillagerFrame.Content(out Vector2 glo, out Vector2 ghi) ? ghi.x - glo.x : gui.m_container.rect.width;
            if (s_panel == null || s_parent != gui.m_container || s_builtQuick != quick || s_side != side || s_builtOne != one
                || (one && Mathf.Abs(packW - s_builtPackW) > 1f))
                Build(gui.m_container, quick, side, one, packW);
            if (s_panel == null) return;
            if (!s_panel.activeSelf) s_panel.SetActive(true);
            PlacePanel();

            if (pack != s_pack) { s_pack = pack; s_villager = null; s_next = 0f; }
            if (Time.unscaledTime < s_next) return;
            s_next = Time.unscaledTime + 0.25f;
            Refresh(pack);
        }

        private static void Hide()
        {
            if (s_panel != null && s_panel.activeSelf) s_panel.SetActive(false);
            s_pack = null;
            s_villager = null;
            s_hoverGear = s_hoverQuick = -1;
        }

        // ---------- building ----------

        private static void Build(Transform parent, int quick, string side, bool one, float packW)
        {
            if (s_panel != null) UnityEngine.Object.Destroy(s_panel);
            s_quick.Clear();
            s_parent = parent;
            s_builtQuick = quick;
            s_side = side;
            s_builtOne = one;
            s_builtPackW = packW;
            if (one) { BuildWide(parent, quick, packW); return; }
            W = NarrowW;

            int quickRows = Mathf.CeilToInt(quick / Cols);
            float yGear = 44f;
            float yQuickHead = yGear + 4f * RowH + 2f;
            float yQuick = yQuickHead + 28f;
            float yStats = yQuick + quickRows * RowH + 2f;
            float yHint = yStats + 60f;
            float h = yHint + 40f + Pad;

            s_panel = UiKit.WoodPanel(parent, "VLG_GearView", 0f, 0f, W, h, false);
            s_rt = s_panel.GetComponent<RectTransform>();
            PanelMover.Attach(s_panel, "VLG_GearView", false); // 0.117.0
            bool left = side == "Left";
            s_rt.anchorMin = s_rt.anchorMax = new Vector2(left ? 0f : 1f, 1f);
            s_rt.pivot = new Vector2(left ? 1f : 0f, 1f);
            s_rt.sizeDelta = new Vector2(W, h);
            Transform t = s_panel.transform;

            s_title = UiKit.Heading(t, "Gear", Pad, 10f, W - Pad * 2f);

            for (int i = 0; i < Gear; i++)
            {
                int idx = i;
                // Three rows as before (the armor total in the ninth spot), then Trinket, Ring and Belt.
                int col = i < 8 ? i % 3 : i - 8, row = i < 8 ? i / 3 : 3;
                float x = Pad + col * (CellSize + Gap);
                float y = yGear + row * RowH;
                s_gear[i] = MakeCell(t, x, y, GearNames[i], () => { s_hoverGear = idx; ShowHint(); }, () => { if (s_hoverGear == idx) s_hoverGear = -1; ShowHint(); },
                    b => OnGearClick(idx, b));
            }

            // The ninth spot: the armor total, as AzuEPI shows your own.
            float ax = Pad + 2f * (CellSize + Gap), ay = yGear + 2f * RowH;
            Image armorBox = UiKit.Inset(t, ax, ay, CellSize, CellSize, 0.3f);
            Image shield = UiKit.Icon(armorBox.transform, UiKit.ItemIcon("ShieldWood"), 9f, 9f, CellSize - 18f);
            shield.color = new Color(1f, 1f, 1f, 0.25f);
            s_armor = UiKit.Label(armorBox.transform, "0", 0f, 0f, CellSize, CellSize, UiKit.SizeHeading, TextAnchor.MiddleCenter);
            Text armorLabel = UiKit.Label(t, "Armor", ax - 4f, ay + CellSize + 1f, CellSize + 8f, 16f, 12, TextAnchor.UpperCenter);
            armorLabel.color = UiKit.Dim;

            Text qh = UiKit.Heading(t, "Quick slots", Pad, yQuickHead, W - Pad * 2f, UiKit.SizeSmall + 1);
            qh.color = UiKit.Orange;
            for (int i = 0; i < quick; i++)
            {
                int idx = i;
                float x = Pad + (i % 3) * (CellSize + Gap);
                float y = yQuick + (i / 3) * RowH;
                s_quick.Add(MakeCell(t, x, y, $"Quick {i + 1}",
                    () => { s_hoverQuick = idx; ShowHint(); },
                    () => { if (s_hoverQuick == idx) s_hoverQuick = -1; ShowHint(); },
                    b => OnQuickClick(idx, b)));
            }

            s_stats = UiKit.Label(t, "", Pad, yStats, W - Pad * 2f, 58f, 13);
            s_hint = UiKit.Label(t, "", Pad, yHint, W - Pad * 2f, 40f, 12);
            s_hint.color = UiKit.Dim;
            PlacePanel();
            ShowHint();
        }

        /// <summary>
        /// 0.120.1: the one-panel layout: under the pack, about as wide as it. The gear in two rows of six (the armor total
        /// last), the quick slots in a row under them, then a line of stats. No captions or help text: each cell says
        /// what it is and what clicking does when the mouse is on it.
        /// </summary>
        private static void BuildWide(Transform parent, int quick, float packW)
        {
            const float rowW = 6f * CellSize + 5f * Gap;
            const float cellStep = CellSize + Gap;
            W = Mathf.Max(packW, rowW);
            float x0 = (W - rowW) / 2f;
            int quickRows = Mathf.CeilToInt(quick / 6f);
            float yGear = 4f;
            float yQuick = yGear + 2f * cellStep + 6f;
            float yStats = yQuick + quickRows * cellStep + (quickRows > 0 ? 2f : 0f);
            float h = yStats + 20f;

            s_panel = UiKit.WoodPanel(parent, "VLG_GearView", 0f, 0f, W, h, false);
            s_rt = s_panel.GetComponent<RectTransform>();
            VillagerFrame.Clear(s_panel); // the frame round it all draws the wood
            s_rt.anchorMin = s_rt.anchorMax = new Vector2(0f, 0f);
            s_rt.pivot = new Vector2(0f, 1f);
            s_rt.sizeDelta = new Vector2(W, h);
            Transform t = s_panel.transform;
            s_title = null;
            s_hint = null;

            for (int i = 0; i < Gear; i++)
            {
                int idx = i;
                int col = i < 6 ? i : i - 6, row = i < 6 ? 0 : 1;
                s_gear[i] = MakeCell(t, x0 + col * cellStep, yGear + row * cellStep, "", () => { s_hoverGear = idx; }, () => { if (s_hoverGear == idx) s_hoverGear = -1; },
                    b => OnGearClick(idx, b));
                s_gear[i].Hint = UiKit.Hint(s_gear[i].Frame, GearNames[i]);
            }
            float ax = x0 + 5f * cellStep, ay = yGear + cellStep;
            Image armorBox = UiKit.Inset(t, ax, ay, CellSize, CellSize, 0.3f);
            armorBox.raycastTarget = true;
            Image shield = UiKit.Icon(armorBox.transform, UiKit.ItemIcon("ShieldWood"), 9f, 9f, CellSize - 18f);
            shield.color = new Color(1f, 1f, 1f, 0.25f);
            s_armor = UiKit.Label(armorBox.transform, "0", 0f, 0f, CellSize, CellSize, UiKit.SizeHeading, TextAnchor.MiddleCenter);
            UiKit.Hint(armorBox, "Armor");

            for (int i = 0; i < quick; i++)
            {
                int idx = i;
                s_quick.Add(MakeCell(t, x0 + (i % 6) * cellStep, yQuick + (i / 6) * cellStep, "",
                    () => { s_hoverQuick = idx; }, () => { if (s_hoverQuick == idx) s_hoverQuick = -1; },
                    b => OnQuickClick(idx, b)));
                s_quick[i].Hint = UiKit.Hint(s_quick[i].Frame, $"Quick slot {i + 1}");
            }

            s_stats = UiKit.Label(t, "", x0, yStats, rowW, 18f, 13, TextAnchor.MiddleCenter);
            PlacePanel();
        }

        private static void PlacePanel()
        {
            if (s_rt == null) return;
            if (s_builtOne) // 0.120.1: right under the pack's grid
            {
                s_rt.anchoredPosition = VillagerFrame.Content(out Vector2 lo, out _) ? new Vector2(lo.x, lo.y - VillagerFrame.Gap) : new Vector2(0f, -VillagerFrame.Gap);
                return;
            }
            bool left = s_side == "Left";
            s_rt.anchoredPosition = new Vector2((left ? -8f : 8f) + VillagerConfig.GearViewOffsetX.Value, VillagerConfig.GearViewOffsetY.Value)
                                    + PanelMover.Offset("VLG_GearView"); // 0.117.0: where you dragged it
        }

        private static Cell MakeCell(Transform parent, float x, float y, string label, Action enter, Action exit,
            Action<PointerEventData.InputButton> click)
        {
            var c = new Cell();
            c.Frame = UiKit.Inset(parent, x, y, CellSize, CellSize, 0.5f);
            c.Frame.raycastTarget = true; // for hover and clicks; it also keeps a click here from dropping what's on the cursor
            c.Icon = UiKit.Icon(c.Frame.transform, null, 7f, 7f, CellSize - 14f);
            c.Quality = UiKit.Label(c.Frame.transform, "", 3f, 1f, CellSize - 6f, 16f, 12, TextAnchor.UpperRight);
            c.Quality.color = UiKit.Orange;
            c.Amount = UiKit.Label(c.Frame.transform, "", 3f, CellSize - 20f, CellSize - 6f, 16f, 13, TextAnchor.LowerRight);
            c.Durability = new UiKit.Bar(c.Frame.transform, 4f, CellSize - 6f, CellSize - 8f, 3f, UiKit.Green);
            c.Durability.Show(false);
            if (label.Length > 0)
            {
                c.Label = UiKit.Label(parent, label, x - 4f, y + CellSize + 1f, CellSize + 8f, 16f, 12, TextAnchor.UpperCenter);
                c.Label.color = UiKit.Dim;
            }
            UiKit.OnHover(c.Frame.gameObject, enter, exit);

            EventTrigger trig = c.Frame.gameObject.GetComponent<EventTrigger>() ?? c.Frame.gameObject.AddComponent<EventTrigger>();
            var e = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            e.callback.AddListener(data =>
            {
                try { if (click != null && data is PointerEventData pd) click(pd.button); }
                catch (Exception ex) { VLog.Once("gear-view-click", "Gear view click failed: " + ex.Message); }
            });
            trig.triggers.Add(e);
            return c;
        }

        // ---------- filling in ----------

        private static void Refresh(VillagerPack pack)
        {
            if (s_villager == null || !s_villager.IsValid)
            {
                s_villager = Net.Find<Villager>(pack.VillagerId);
            }
            Villager v = s_villager;
            Inventory inv = pack.Inventory;

            string name = v != null ? v.VName : (pack.Container != null ? pack.Container.m_name : "Villager");
            if (s_title != null) s_title.text = $"{name}'s gear";

            // What they wear and hold: 0.113.0 the pack's gear cells (tidied first when the pack is open here).
            for (int i = 0; i < Gear; i++) s_worn[i] = null;
            if (GearSlots.Is(inv))
            {
                if (pack.OwnedHere && pack.IsOpen)
                    GearSlots.Tidy(inv, f_dragItem != null ? f_dragItem.GetValue(InventoryGui.instance) as ItemDrop.ItemData : null);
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
                ShowItem(s_gear[i], it, it != null ? it.GetIcon() : null, it != null && i == Ammo ? it.m_stack : 0, false);
                if (it != null && i <= Back) armor += it.m_shared.m_armor + Mathf.Max(0, it.m_quality - 1) * it.m_shared.m_armorPerLevel;
            }
            s_armor.text = $"{armor:0}";

            // Quick slots: the item set in each, with how many the pack holds.
            ZDO vz = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(pack.VillagerId) : null;
            s_quickItems = v != null ? QuickSlots.Of(v) : QuickSlots.OfZdo(vz);
            for (int i = 0; i < s_quick.Count; i++)
            {
                string prefab = s_quickItems[i];
                if (prefab.Length == 0) { ShowItem(s_quick[i], null, null, 0, false); continue; }
                int n = QuickSlots.CountIn(inv, prefab);
                ShowItem(s_quick[i], null, UiKit.ItemIcon(prefab), n, true);
                s_quick[i].Icon.color = n > 0 ? Color.white : new Color(1f, 1f, 1f, 0.35f);
                s_quick[i].Amount.text = n.ToString();
                s_quick[i].Amount.color = n > 0 ? UiKit.Beige : UiKit.Red;
            }

            // A few lines on how they stand.
            var lines = new List<string>();
            if (v != null && v.m_humanoid != null)
                lines.Add($"Health {v.m_humanoid.GetHealth():0}/{v.m_humanoid.GetMaxHealth():0}");
            if (v != null)
            {
                string role = CombatRole.Label(v);
                lines.Add(Stances.Applies(v) ? $"{role}, {Stances.Name(Stances.Of(v)).ToLowerInvariant()}" : role);
            }
            ItemDrop.ItemData weapon = s_worn[Right] ?? s_worn[Left];
            if (weapon != null && weapon.IsWeapon())
                lines.Add($"{Localization.instance.Localize(weapon.m_shared.m_name)}: {weapon.GetDamage().GetTotalDamage():0} damage");
            s_stats.text = string.Join(s_builtOne ? "   " : "\n", lines);
            ShowHint();
            if (s_builtOne) UpdateHints();
        }

        /// <summary>0.120.1: each cell's hover text in the one-panel layout: the slot, what's in it and what a click does.</summary>
        private static void UpdateHints()
        {
            for (int i = 0; i < Gear; i++)
            {
                if (s_gear[i] == null || s_gear[i].Hint == null) continue;
                ItemDrop.ItemData it = s_worn[i];
                if (it == null) { s_gear[i].Hint.Text = $"{GearNames[i]}: empty\nClick an item, then here, to have them wear it"; continue; }
                string q = it.m_shared.m_maxQuality > 1 ? $", quality {it.m_quality}" : "";
                string d = it.m_shared.m_useDurability && it.GetMaxDurability() > 0f ? $", {100f * it.m_durability / it.GetMaxDurability():0}%" : "";
                s_gear[i].Hint.Text = $"{GearNames[i]}: {Localization.instance.Localize(it.m_shared.m_name)}{q}{d}\nClick to pick it up, right-click to put it in the pack";
            }
            for (int i = 0; i < s_quick.Count; i++)
            {
                if (s_quick[i].Hint == null) continue;
                string prefab = i < s_quickItems.Length ? s_quickItems[i] : "";
                s_quick[i].Hint.Text = prefab.Length == 0
                    ? $"Quick slot {i + 1}: empty\nClick a food or mead in the pack, then here"
                    : $"{UiKit.ItemName(prefab)}: {QuickSlots.CountIn(s_pack != null ? s_pack.Inventory : null, prefab)} in the pack\nUsed first. Right-click to clear";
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

        private static void ShowItem(Cell c, ItemDrop.ItemData it, Sprite icon, int amount, bool quick)
        {
            c.Icon.sprite = icon;
            c.Icon.color = Color.white;
            if (c.Icon.gameObject.activeSelf != (icon != null)) c.Icon.gameObject.SetActive(icon != null);
            c.Amount.text = amount > 1 || quick ? amount.ToString() : "";
            c.Amount.color = UiKit.Beige;
            c.Quality.text = it != null && it.m_shared.m_maxQuality > 1 ? it.m_quality.ToString() : "";
            bool wears = it != null && it.m_shared.m_useDurability && it.GetMaxDurability() > 0f;
            c.Durability.Show(wears);
            if (wears)
            {
                float f = it.m_durability / it.GetMaxDurability();
                c.Durability.Set(f, f > 0.5f ? UiKit.Green : f > 0.2f ? UiKit.Yellow : UiKit.Red);
            }
        }

        private static void ShowHint()
        {
            if (s_hint == null) return;
            if (s_hoverGear >= 0)
            {
                ItemDrop.ItemData it = s_worn[s_hoverGear];
                if (it == null) { s_hint.text = $"Nothing in the {GearNames[s_hoverGear].ToLowerInvariant()} slot. Click an item, then here, and they wear it."; return; }
                string q = it.m_shared.m_maxQuality > 1 ? $", quality {it.m_quality}" : "";
                string d = it.m_shared.m_useDurability && it.GetMaxDurability() > 0f ? $", {100f * it.m_durability / it.GetMaxDurability():0}% durable" : "";
                s_hint.text = Localization.instance.Localize(it.m_shared.m_name) + q + d + ". Click to pick it up, right-click to put it in the pack.";
                return;
            }
            if (s_hoverQuick >= 0 && s_hoverQuick < s_quickItems.Length)
            {
                string prefab = s_quickItems[s_hoverQuick];
                s_hint.text = prefab.Length == 0
                    ? "Click a food or mead in the pack, then click here, to keep it at hand."
                    : $"{UiKit.ItemName(prefab)}: {QuickSlots.CountIn(s_pack != null ? s_pack.Inventory : null, prefab)} in the pack. Used first. Right-click to clear.";
                return;
            }
            s_hint.text = "Quick slots: foods and meads they use first, and ask for when they run out.";
        }

        // ---------- clicks ----------

        /// <summary>
        /// 0.113.0: a gear slot. With an item on the cursor (from their pack or yours), they wear it there and it becomes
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
            if (!GearSlots.Is(inv)) { p.Message(MessageHud.MessageType.Center, "These slots only show what they wear"); return; }
            if (v == null || !v.IsValid) { p.Message(MessageHud.MessageType.Center, "Stand closer: the villager isn't loaded here"); return; }
            if (!v.IsMine(p)) { p.Message(MessageHud.MessageType.Center, $"Only {v.OwnerName} changes {v.VName}'s gear"); return; }
            if (!pack.OwnedHere) { p.Message(MessageHud.MessageType.Center, "Close and open the pack again, then try that"); return; }

            int cell = CellOf[idx];
            ItemDrop.ItemData worn = GearSlots.At(inv, cell);
            ItemDrop.ItemData drag = f_dragItem != null ? f_dragItem.GetValue(InventoryGui.instance) as ItemDrop.ItemData : null;
            Inventory dragInv = f_dragInv != null ? f_dragInv.GetValue(InventoryGui.instance) as Inventory : null;

            if (button == PointerEventData.InputButton.Right)
            {
                if (worn == null || drag != null) return;
                Vector2i free = GearSlots.FreeInPack(inv);
                if (free.x < 0) { p.Message(MessageHud.MessageType.Center, $"{v.VName}'s pack is full"); return; }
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
                p.Message(MessageHud.MessageType.Center, $"That doesn't go in the {GearNames[idx].ToLowerInvariant()} slot");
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
                    if (back.x < 0) { p.Message(MessageHud.MessageType.Center, $"{v.VName}'s pack is full"); return; }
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
                    if (back.x < 0) { p.Message(MessageHud.MessageType.Center, $"{v.VName}'s pack is full"); return; }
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

        private static void OnQuickClick(int idx, PointerEventData.InputButton button)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            Villager v = s_villager;
            if (v == null || !v.IsValid) { p.Message(MessageHud.MessageType.Center, "Stand closer: the villager isn't loaded here"); return; }
            if (!v.IsMine(p)) { p.Message(MessageHud.MessageType.Center, $"Only {v.OwnerName} sets {v.VName}'s quick slots"); return; }

            if (button == PointerEventData.InputButton.Right)
            {
                CancelDrag();
                if (QuickSlots.Set(p, v, idx, "")) s_next = 0f;
                return;
            }
            if (button != PointerEventData.InputButton.Left) return;

            ItemDrop.ItemData drag = f_dragItem != null ? f_dragItem.GetValue(InventoryGui.instance) as ItemDrop.ItemData : null;
            if (drag == null) { p.Message(MessageHud.MessageType.Center, "Click a food or mead in the pack first, then this slot"); return; }
            if (!QuickSlots.Fits(drag)) { p.Message(MessageHud.MessageType.Center, "Only foods and meads go in a quick slot"); return; }
            if (QuickSlots.Set(p, v, idx, ItemUtil.PrefabName(drag)))
            {
                p.Message(MessageHud.MessageType.TopLeft, $"{v.VName} keeps {Localization.instance.Localize(drag.m_shared.m_name)} at hand");
                s_next = 0f;
            }
            CancelDrag(); // the item stays where it was in the pack
        }

        private static void CancelDrag()
        {
            try { m_setupDrag?.Invoke(InventoryGui.instance, new object[] { null, null, 1 }); }
            catch (Exception e) { VLog.Once("gear-view-drag", "Couldn't let go of the dragged item: " + e.Message); }
        }
    }
}
