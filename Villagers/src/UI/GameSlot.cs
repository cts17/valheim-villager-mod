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
        private string m_amount = "", m_quality = "";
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
            Go = UnityEngine.Object.Instantiate(prefab, parent, false);
            Go.name = "VLG_slot";
            Go.SetActive(true);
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

        /// <summary>The game's selected-slot highlight (ours: an orange tint on the frame).</summary>
        public void Select(bool on)
        {
            if (m_selected != null) { if (m_selected.activeSelf != on) m_selected.SetActive(on); return; }
            if (m_ourBar != null && Frame != null) Frame.color = on ? new Color(UiKit.Orange.r, UiKit.Orange.g * 0.7f, 0.1f, 0.55f) : new Color(0f, 0f, 0f, 0.65f);
        }

        /// <summary>The hover text: the game's own tooltip box when it's there (topic over text), else ours.</summary>
        public void Tip(string topic, string text)
        {
            if (GameUi.SetTooltip(Go, topic, text)) return;
            string all = string.IsNullOrEmpty(topic) ? text : string.IsNullOrEmpty(text) ? topic : topic + "\n" + text;
            Hint = UiKit.Hint(Frame, all);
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
        public void OnClick(Action<PointerEventData.InputButton> click)
        {
            EventTrigger trig = Go.GetComponent<EventTrigger>() ?? Go.AddComponent<EventTrigger>();
            var e = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            e.callback.AddListener(data =>
            {
                try { if (click != null && data is PointerEventData pd) click(pd.button); }
                catch (Exception ex) { VLog.Once("game-slot-click", "A slot click failed: " + ex.Message); }
            });
            trig.triggers.Add(e);
        }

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
