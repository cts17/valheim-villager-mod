using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// An item cell that is the game's own inventory slot (its frame, icon, stack count in the corner, quality
    /// number and durability bar), scaled to the size asked for, with the game's item tooltip. When the game's slot
    /// can't be found it draws the old cell of ours instead, with the same parts, so callers never need to know.
    /// Clicks come through OnClick; the slot's own input handler is left without callbacks.
    /// </summary>
    internal class GameSlot
    {
        public GameObject Go;
        public RectTransform Rt;
        /// <summary>The part that takes the mouse (hover and clicks).</summary>
        public Image Frame;
        public Image Icon;
        /// <summary>Our fallback hint when the game's tooltip isn't there.</summary>
        public HoverHint Hint;

        private Component m_amountTmp, m_qualityTmp, m_bar;
        private Text m_amountText, m_qualityText;
        private UiKit.Bar m_ourBar;
        private GameObject m_barGo, m_selected;
        private string m_amount, m_quality; // null at first, so the first SetItem clears the game slot's sample text
        private Text m_label;
        private bool m_ours, m_magic; // m_magic: an Epic Loot rarity shows behind the icon
        private Color m_frameColor = Color.white;
        private readonly float m_size;

        public float Size => m_size;

        private static readonly List<GameSlot> s_all = new List<GameSlot>();

        /// <summary>Every slot painted again once the game's real slot colour is known (GameUi.LiveSlot).</summary>
        internal static void RepaintAll()
        {
            s_all.RemoveAll(x => x.Frame == null);
            foreach (GameSlot s in s_all) s.Paint();
        }

        public static GameSlot Make(Transform parent, float x, float y, float size)
        {
            var s = new GameSlot(size);
            s_all.Add(s);
            GameObject prefab = GameUi.SlotPrefab;
            bool built = false;
            if (prefab != null)
            {
                try { built = s.FromGame(parent, prefab, x, y); }
                catch (Exception e) { VLog.Once("game-slot-build", "Couldn't use the game's item slot: " + e.Message); }
            }
            if (!built) s.Ours(parent, x, y);
            return s;
        }

        private GameSlot(float size) { m_size = size; }

        private bool FromGame(Transform parent, GameObject prefab, float x, float y)
        {
            Go = GameUi.Borrow(prefab, parent); // no game tooltip or clicks of its own
            Go.name = "VLG_slot";
            Rt = Go.GetComponent<RectTransform>();
            Vector2 native = Rt.rect.size.x > 1f ? Rt.rect.size : (Rt.sizeDelta.x > 1f ? Rt.sizeDelta : new Vector2(64f, 64f));
            Rt.anchorMin = Rt.anchorMax = new Vector2(0f, 1f);
            Rt.pivot = new Vector2(0f, 1f);
            Rt.sizeDelta = native;
            Rt.localScale = Vector3.one * (m_size / native.x);
            Rt.anchoredPosition = new Vector2(x, -y);

            Frame = Go.GetComponent<Image>();
            if (Frame == null) Frame = Go.AddComponent<Image>();
            Frame.raycastTarget = true;
            // the dark of the game's slot comes from its button's tint, which isn't always put on our copies,
            // leaving them as light as the game's slot under the mouse. Paint the dark on the picture itself and let our
            // own hover lighten it, so the cell always looks like an untouched inventory slot.
            Button gb = Go.GetComponent<Button>();
            if (gb != null && gb.transition == Selectable.Transition.ColorTint)
            {
                Color n = gb.colors.normalColor * gb.colors.colorMultiplier;
                Color f = Frame.color;
                Frame.color = new Color(f.r * n.r, f.g * n.g, f.b * n.b, Mathf.Clamp01(f.a * n.a));
                gb.transition = Selectable.Transition.None;
                Frame.canvasRenderer.SetColor(Color.white);
            }
            m_frameColor = Frame.color;
            Transform t = Go.transform;
            Icon = t.Find("icon")?.GetComponent<Image>();
            if (Icon == null) { UnityEngine.Object.Destroy(Go); Go = null; return false; }
            m_amountTmp = GameUi.Tmp(t.Find("amount"));
            m_qualityTmp = GameUi.Tmp(t.Find("quality"));
            // as the game does when it sets up a slot (InventoryElement.Initialize): its faint white
            // drop-focus layer is made clear. Left on, it lightened our copies.
            Image drop = t.Find("dropFocus")?.GetComponent<Image>();
            if (drop != null) drop.color = Color.clear;
            Transform dur = t.Find("durability");
            m_barGo = dur != null ? dur.gameObject : null;
            if (dur != null) foreach (Component c in dur.GetComponents<Component>()) if (c != null && c.GetType().Name == "GuiBar") { m_bar = c; break; }
            // chosen = the game's equipped look (the blue square behind an equipped item), not its gold
            // selection frame, which read as a hard white box round every chosen job, stance and switch.
            m_selected = GameUi.EquippedLayer(t);
            // Off: what only the player's own inventory uses.
            foreach (string n in new[] { "equiped", "queued", "noteleport", "foodicon", "selected", "binding" })
            {
                Transform ch = t.Find(n);
                if (ch != null) ch.gameObject.SetActive(false);
            }
            SetItem(null, "", "", -1f, Color.white);
            Paint();
            return true;
        }

        private void Ours(Transform parent, float x, float y)
        {
            m_ours = true;
            Frame = UiKit.Inset(parent, x, y, m_size, m_size, 0.5f);
            Frame.raycastTarget = true;
            m_frameColor = Frame.color; // the inventory slot's dark, as on the game's own (Paint)
            Paint();
            Go = Frame.gameObject;
            m_selected = GameUi.EquippedLayer(Frame.transform); // the game's equipped look when chosen
            Rt = Go.GetComponent<RectTransform>();
            float pad = Mathf.Round(m_size * 0.13f);
            Icon = UiKit.Icon(Frame.transform, null, pad, pad, m_size - 2f * pad);
            m_qualityText = UiKit.Label(Frame.transform, "", 3f, 1f, m_size - 6f, 16f, 12, TextAnchor.UpperRight);
            m_qualityText.color = UiKit.Orange;
            m_amountText = UiKit.Label(Frame.transform, "", 3f, m_size - 20f, m_size - 6f, 16f, 13, TextAnchor.LowerRight);
            m_ourBar = new UiKit.Bar(Frame.transform, 4f, m_size - 6f, m_size - 8f, 3f, UiKit.Green);
            m_ourBar.Show(false);
            SetItem(null, "", "", -1f, Color.white);
        }

        /// <summary>
        /// What the slot shows: the icon (null for empty), the stack count and quality in the corners ("" for none) and
        /// the durability bar (below 0 hides it).
        /// </summary>
        public void SetItem(Sprite icon, string amount, string quality, float durability, Color barColor)
        {
            if (m_magic) { m_magic = false; if (Icon != null) EpicLootShow.Background(Icon.gameObject, null); }
            if (Icon != null)
            {
                if (Icon.sprite != icon) Icon.sprite = icon;
                bool on = icon != null;
                if (Icon.gameObject.activeSelf != on) Icon.gameObject.SetActive(on);
            }
            SetAmount(amount);
            quality = quality ?? "";
            if (m_quality != quality)
            {
                m_quality = quality;
                if (m_qualityTmp != null) { GameUi.SetTmp(m_qualityTmp, quality); m_qualityTmp.gameObject.SetActive(quality.Length > 0); }
                if (m_qualityText != null) m_qualityText.text = quality;
            }
            bool bar = durability >= 0f;
            if (m_barGo != null)
            {
                if (m_barGo.activeSelf != bar) m_barGo.SetActive(bar);
                if (bar) { GameUi.Call(m_bar, "SetValue", Mathf.Clamp01(durability)); GameUi.Call(m_bar, "SetColor", barColor); }
            }
            if (m_ourBar != null) { m_ourBar.Show(bar); if (bar) m_ourBar.Set(durability, barColor); }
        }

        /// <summary>Shows an item as the game's inventory does: its icon, stack, quality and wear.</summary>
        public void SetItem(ItemDrop.ItemData it, int amountOverride = -1)
        {
            if (it == null) { SetItem(null, "", "", -1f, Color.white); return; }
            int n = amountOverride >= 0 ? amountOverride : it.m_stack;
            string amount = n > 1 || (amountOverride >= 0 && it.m_shared.m_maxStackSize > 1) ? n.ToString() : "";
            string q = it.m_shared.m_maxQuality > 1 ? it.m_quality.ToString() : "";
            float d = -1f;
            Color c = UiKit.Green;
            if (it.m_shared.m_useDurability && it.GetMaxDurability() > 0f)
            {
                d = it.m_durability / it.GetMaxDurability();
                c = d > 0.5f ? UiKit.Green : d > 0.2f ? UiKit.Yellow : UiKit.Red;
                if (d >= 0.999f) d = -1f; // the game only shows the bar once it's worn
            }
            SetItem(it.GetIcon(), amount, q, d, c);
            if (Icon == null || !EpicLoot.HasMagic(it)) return;
            EpicLootShow.Background(Icon.gameObject, it);
            m_magic = true;
        }

        public void SetAmount(string amount)
        {
            amount = amount ?? "";
            if (m_amount == amount) return;
            m_amount = amount;
            if (m_amountTmp != null) { GameUi.SetTmp(m_amountTmp, amount); m_amountTmp.gameObject.SetActive(amount.Length > 0); }
            if (m_amountText != null) m_amountText.text = amount;
        }

        public void SetAmountColor(Color c)
        {
            if (m_amountTmp != null) GameUi.SetTmpColor(m_amountTmp, c);
            if (m_amountText != null) m_amountText.color = c;
        }

        /// <summary>The icon dimmed (an item you don't have, a slot set but empty).</summary>
        public void Dim(bool dim)
        {
            if (Icon != null) Icon.color = dim ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
        }

        /// <summary>
        /// Picked (a chosen tab or setting): the frame drawn gold, and the game's selected-slot mark where the slot has one.
        /// </summary>
        public void Select(bool on)
        {
            if (m_selected == null && on && m_ours && Frame != null) m_selected = GameUi.EquippedLayer(Frame.transform); // made before the game's slot existed
            if (m_selected != null && m_selected.activeSelf != on) m_selected.SetActive(on);
            if (Frame == null) return;
            // the game's gold selection frame does the showing; the cell only warms a little (it was painted gold
            // all over, which read as a bright yellow box). Our own slot, with no frame, warms a little more.
            m_sel = on;
            Paint();
        }

        private bool m_hot, m_sel;

        /// <summary>A game slot's colour: dark as in the inventory, lifted under the mouse, warmed when chosen.</summary>
        private void Paint()
        {
            if (Frame == null) return;
            Color c = GameUi.LiveSlot ?? m_frameColor;
            if (m_hot) c = new Color(Mathf.Min(1f, c.r * 1.6f + 0.08f), Mathf.Min(1f, c.g * 1.55f + 0.07f), Mathf.Min(1f, c.b * 1.4f + 0.05f), Mathf.Min(1f, c.a + 0.1f));
            if (m_sel && m_selected == null) c = new Color(Mathf.Min(1f, c.r + 0.16f), Mathf.Min(1f, c.g + 0.09f), c.b, Mathf.Min(1f, c.a + 0.15f));
            Frame.color = c;
        }

        /// <summary>
        /// A small name in the slot's top-left corner, as the game's equipment slots are named ("Helmet",
        /// "Back"). Empty hides it.
        /// </summary>
        public void Label(string s)
        {
            s = s ?? "";
            if (m_label == null)
            {
                if (s.Length == 0) return;
                float scale = Rt.localScale.x > 0.01f ? Rt.localScale.x : 1f;
                float w = Rt.sizeDelta.x;
                m_label = UiKit.Label(Go.transform, "", 3f / scale, 1f / scale, w - 6f / scale, 18f / scale, Mathf.RoundToInt(12f / scale), TextAnchor.UpperLeft);
                m_label.color = new Color(0.86f, 0.90f, 0.98f, 0.9f);
                m_label.horizontalOverflow = HorizontalWrapMode.Overflow;
                m_label.raycastTarget = false;
            }
            if (m_label.text != s) m_label.text = s;
            if (m_label.gameObject.activeSelf != s.Length > 0) m_label.gameObject.SetActive(s.Length > 0);
        }

        /// <summary>The slot as a button: a click runs onClick, and the frame lights up under the mouse.</summary>
        public Button AsButton(Action onClick)
        {
            Button had = Go.GetComponent<Button>();
            Button b = had ?? Go.AddComponent<Button>();
            ColorBlock cb = b.colors;
            // the inventory slot's dark is painted on the picture (FromGame, Ours), for both kinds, so a slot
            // made before the game's inventory existed looks the same; under the mouse it lifts as the game's slot does.
            // (Before, the tint transitions left our slots as light as a slot under the mouse.)
            b.targetGraphic = Frame;
            b.transition = Selectable.Transition.None;
            UiKit.OnHover(Go, () => { m_hot = true; Paint(); }, () => { m_hot = false; Paint(); });
            b.colors = cb;
            Navigation nav = b.navigation;
            nav.mode = Navigation.Mode.None;
            b.navigation = nav;
            if (onClick != null)
                b.onClick.AddListener(() =>
                {
                    try { onClick(); }
                    catch (Exception e) { Plugin.Log.LogWarning("Villagers: a button failed: " + e); }
                });
            return b;
        }

        /// <summary>The hover text: the game's own tooltip box when it's there (topic over text), else ours.</summary>
        public void Tip(string topic, string text)
        {
            Hint = Frame.GetComponent<HoverHint>() ?? Frame.gameObject.AddComponent<HoverHint>();
            Frame.raycastTarget = true;
            Hint.Set(topic, text);
        }

        /// <summary>The item's own game tooltip: its name over the stats the inventory shows, then a line of ours.</summary>
        public void TipItem(ItemDrop.ItemData it, string extra)
        {
            if (it == null) { Tip("", extra ?? ""); return; }
            string stats = "";
            try { stats = it.GetTooltip(); } catch { }
            string text = string.IsNullOrEmpty(extra) ? stats : string.IsNullOrEmpty(stats) ? extra : stats + "\n\n" + extra;
            Tip(EpicLootShow.NameOf(it), text);
        }

        /// <summary>Runs click(button) when the slot is clicked, any mouse button.</summary>
        public void OnClick(Action<PointerEventData.InputButton> click) => UiKit.Click(Go, click);

        public void OnHover(Action enter, Action exit) => UiKit.OnHover(Go, enter, exit);

        /// <summary>A small icon in one corner (0 top left, 1 top right, 2 bottom left), like the game's teleport mark.</summary>
        public Image Corner(Sprite s, int corner, Color tint)
        {
            float k = m_size * 0.36f;
            Transform holder = Go.transform;
            float scale = Rt.localScale.x > 0.01f ? Rt.localScale.x : 1f;
            float size = k / scale, edge = 2f / scale;
            float w = Rt.sizeDelta.x;
            float x = corner == 1 ? w - size - edge : edge;
            float y = corner == 2 ? Rt.sizeDelta.y - size - edge : edge;
            Image img = UiKit.Icon(holder, s, x, y, size);
            img.color = tint;
            img.raycastTarget = false;
            return img;
        }
    }
}
