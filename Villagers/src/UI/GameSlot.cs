using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.121.0: an item cell that is the game's own inventory slot (its frame, icon, stack count in the corner, quality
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
        private string m_amount, m_quality; // null at first, so the first SetItem clears the game slot's sample text (0.124.2)
        private Text m_label;
        private bool m_ours;
        private Color m_frameColor = Color.white;
        private readonly float m_size;

        public float Size => m_size;

        public static GameSlot Make(Transform parent, float x, float y, float size)
        {
            var s = new GameSlot(size);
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
            Go = GameUi.Borrow(prefab, parent); // 0.124.2: no game tooltip or clicks of its own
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
            // 0.124.4: the dark of the game's slot comes from its button's tint, which isn't always put on our copies,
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
            Transform dur = t.Find("durability");
            m_barGo = dur != null ? dur.gameObject : null;
            if (dur != null) foreach (Component c in dur.GetComponents<Component>()) if (c != null && c.GetType().Name == "GuiBar") { m_bar = c; break; }
            Transform sel = t.Find("selected");
            m_selected = sel != null ? sel.gameObject : null;
            // Off: what only the player's own inventory uses.
            foreach (string n in new[] { "equiped", "queued", "noteleport", "foodicon", "selected", "binding" })
            {
                Transform ch = t.Find(n);
                if (ch != null) ch.gameObject.SetActive(false);
            }
            SetItem(null, "", "", -1f, Color.white);
            return true;
        }

        private void Ours(Transform parent, float x, float y)
        {
            m_ours = true;
            Frame = UiKit.Inset(parent, x, y, m_size, m_size, 0.5f);
            Frame.raycastTarget = true;
            Go = Frame.gameObject;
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
            if (m_selected != null && m_selected.activeSelf != on) m_selected.SetActive(on);
            if (Frame == null) return;
            if (m_ours) Frame.color = on ? new Color(UiKit.Orange.r, UiKit.Orange.g * 0.7f, 0.1f, 0.55f) : new Color(0f, 0f, 0f, 0.65f);
            // 0.124.3: the game's gold selection frame does the showing; the cell only warms a little (it was painted gold
            // all over, which read as a bright yellow box).
            else { m_sel = on; Paint(); }
        }

        private bool m_hot, m_sel;

        /// <summary>0.124.4: a game slot's colour: dark as in the inventory, lifted under the mouse, warmed when chosen.</summary>
        private void Paint()
        {
            if (Frame == null || m_ours) return;
            Color c = m_frameColor;
            if (m_hot) c = new Color(Mathf.Min(1f, c.r * 1.6f + 0.08f), Mathf.Min(1f, c.g * 1.55f + 0.07f), Mathf.Min(1f, c.b * 1.4f + 0.05f), Mathf.Min(1f, c.a + 0.1f));
            if (m_sel) c = new Color(c.r, c.g * 0.9f, c.b * 0.7f, c.a);
            Frame.color = c;
        }

        /// <summary>
        /// 0.124.2: a small name in the slot's top-left corner, as the game's equipment slots are named ("Helmet",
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

        /// <summary>0.124.2: the slot as a button: a click runs onClick, and the frame lights up under the mouse.</summary>
        public Button AsButton(Action onClick)
        {
            Button had = Go.GetComponent<Button>();
            Button b = had ?? Go.AddComponent<Button>();
            ColorBlock cb = b.colors;
            if (!m_ours)
            {
                // 0.124.4: the dark is on the picture (FromGame); under the mouse it lifts as the game's slot does.
                b.transition = Selectable.Transition.None;
                if (b.targetGraphic == null) b.targetGraphic = Frame;
                UiKit.OnHover(Go, () => { m_hot = true; Paint(); }, () => { m_hot = false; Paint(); });
            }
            else if (had != null && had.transition != Selectable.Transition.ColorTint) { } // the game's own look, as it is
            else if (had != null)
            {
                // 0.124.3: the game's slot is a white picture its button tints dark: keep that tint (0.124.2 set it to
                // white, which drew these buttons as bright white boxes) and only lift it a little under the mouse.
                Color n = cb.normalColor;
                cb.highlightedColor = new Color(Mathf.Min(1f, n.r * 1.5f + 0.08f), Mathf.Min(1f, n.g * 1.45f + 0.07f), Mathf.Min(1f, n.b * 1.3f + 0.05f), n.a);
                cb.selectedColor = n;
                cb.pressedColor = new Color(n.r * 0.8f, n.g * 0.8f, n.b * 0.8f, n.a);
            }
            else
            {
                b.targetGraphic = Frame;
                b.transition = Selectable.Transition.ColorTint;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.3f, 1.2f, 1.05f, 1f);
                cb.selectedColor = Color.white;
                cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
                cb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.7f);
                cb.colorMultiplier = 1.2f;
            }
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
            Tip(Localization.instance.Localize(it.m_shared.m_name), text);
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
