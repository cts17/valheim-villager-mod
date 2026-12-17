using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.109.0: a hover label. Put it on a button (UiKit.Hint) and pointing at the button shows a small dark box
    /// with its text beside the mouse; moving off, or the button going away, hides it. One box is shared by every
    /// hint; it never catches the mouse, so it can't make the button lose the hover.
    /// Nothing runs per frame: the box is placed when the mouse comes onto the button.
    /// 0.110.0: the box lives on its own screen-wide canvas drawn above everything else (it was on the panel's
    /// canvas, and showed underneath the panels), scaled like the canvas of the button pointed at, and kept on screen.
    /// </summary>
    /// <remarks>
    /// 0.121.0: shown in the game's own tooltip box (the one items show in the inventory) whenever that box can be
    /// found: the first line is the heading and the rest the text under it; a single line shows on its own. Our dark
    /// box below is only the fallback.
    /// </remarks>
    internal class HoverHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private string m_text = "";
        private bool m_game;

        /// <summary>What the label says. Change it any time; a shown label picks it up the next time it's pointed at.</summary>
        public string Text
        {
            get => m_text;
            set
            {
                value = value ?? "";
                if (value == m_text && (m_game || value.Length == 0)) return;
                m_text = value;
                int nl = value.IndexOf('\n');
                string topic = nl > 0 ? value.Substring(0, nl) : "";
                string body = nl > 0 ? value.Substring(nl + 1) : value;
                m_game = GameUi.SetTooltip(gameObject, topic, body);
            }
        }

        private const float MaxW = 320f, PadX = 10f, PadY = 6f;
        private static readonly Color BoxColor = new Color(0.07f, 0.05f, 0.035f, 0.96f);
        private static readonly Color RimColor = new Color(1f, 0.63f, 0.24f, 0.55f);

        private static GameObject s_box;
        private static RectTransform s_boxRt, s_textRt;
        private static Text s_text;
        private static Canvas s_canvas;
        /// <summary>0.115.0: the labels' drawing order, the highest a canvas can have; the window layer stays under it.</summary>
        internal const int Order = 32767;
        private static CanvasScaler s_scaler;
        private static HoverHint s_owner;

        public void OnPointerEnter(PointerEventData e)
        {
            if (string.IsNullOrEmpty(m_text)) return;
            if (!m_game) Text = m_text; // the game's box may have turned up since
            if (m_game) return;
            Canvas from = GetComponentInParent<Canvas>();
            if (from == null) return;
            from = from.rootCanvas;
            if (!Ensure()) return;
            // Scale like the canvas the button is on, so the label matches the game's GUI scale.
            float scale = from.scaleFactor > 0.01f ? from.scaleFactor : 1f;
            if (Mathf.Abs(s_scaler.scaleFactor - scale) > 0.001f) { s_scaler.scaleFactor = scale; s_canvas.scaleFactor = scale; }
            s_owner = this;
            s_text.text = Text;

            // Size: one line up to MaxW wide, wrapped beyond that.
            s_textRt.sizeDelta = new Vector2(MaxW, 10f);
            float w = Mathf.Min(MaxW, s_text.preferredWidth + 2f);
            s_textRt.sizeDelta = new Vector2(w, 10f);
            float h = s_text.preferredHeight;
            s_textRt.sizeDelta = new Vector2(w, h);
            float bw = w + 2f * PadX, bh = h + 2f * PadY;
            s_boxRt.sizeDelta = new Vector2(bw, bh);

            // Place: below and right of the mouse, flipped to the other side near an edge, kept on screen.
            // The canvas is screen-sized with its middle at (0, 0), in units of the scale above.
            float sw = Screen.width / scale, sh = Screen.height / scale;
            Vector2 at = new Vector2(e.position.x / scale - sw / 2f, e.position.y / scale - sh / 2f);
            float x = at.x + 18f, y = at.y - 22f;                 // top-left corner of the box
            if (x + bw > sw / 2f - 4f) x = at.x - bw - 10f;
            if (y - bh < -sh / 2f + 4f) y = at.y + bh + 10f;
            x = Mathf.Clamp(x, -sw / 2f + 4f, Mathf.Max(-sw / 2f + 4f, sw / 2f - bw - 4f));
            y = Mathf.Clamp(y, Mathf.Min(sh / 2f - 4f, -sh / 2f + bh + 4f), sh / 2f - 4f);
            s_boxRt.anchoredPosition = new Vector2(x, y);
            if (!s_box.activeSelf) s_box.SetActive(true);
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (s_owner == this) Hide();
        }

        private void OnDisable()
        {
            if (s_owner == this) Hide();
        }

        /// <summary>Hides the label, whoever showed it (when a window closes).</summary>
        public static void Hide()
        {
            GameUi.HideTooltip();
            s_owner = null;
            if (s_box != null && s_box.activeSelf) s_box.SetActive(false);
        }

        /// <summary>0.110.0: the label's own canvas, made once and kept between scenes, drawn above every other.</summary>
        private static bool Ensure()
        {
            if (s_box != null) return true;
            var root = new GameObject("VLG_HintCanvas", typeof(RectTransform));
            Object.DontDestroyOnLoad(root);
            s_canvas = root.AddComponent<Canvas>();
            s_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            s_canvas.overrideSorting = true;
            s_canvas.sortingOrder = Order;                  // above the game's menus and every mod window (0.115.0: the highest there is)
            s_scaler = root.AddComponent<CanvasScaler>();
            s_scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            s_scaler.scaleFactor = 1f;
            // No GraphicRaycaster: nothing on this canvas ever takes the mouse.

            s_box = UiKit.Box(root.transform, BoxColor);
            s_box.name = "VLG_hint";
            s_boxRt = s_box.GetComponent<RectTransform>();
            s_boxRt.anchorMin = s_boxRt.anchorMax = new Vector2(0.5f, 0.5f);
            s_boxRt.pivot = new Vector2(0f, 1f);
            Outline rim = s_box.AddComponent<Outline>();
            rim.effectColor = RimColor;
            rim.effectDistance = new Vector2(1f, -1f);

            var tgo = new GameObject("text", typeof(RectTransform));
            tgo.transform.SetParent(s_box.transform, false);
            s_text = UiKit.Setup(tgo, "", UiKit.SizeSmall, TextAnchor.UpperLeft);
            s_text.verticalOverflow = VerticalWrapMode.Overflow;
            s_textRt = tgo.GetComponent<RectTransform>();
            s_textRt.anchorMin = s_textRt.anchorMax = new Vector2(0f, 1f);
            s_textRt.pivot = new Vector2(0f, 1f);
            s_textRt.anchoredPosition = new Vector2(PadX, -PadY);

            foreach (Graphic g in s_box.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            s_box.SetActive(false);
            return true;
        }
    }
}
