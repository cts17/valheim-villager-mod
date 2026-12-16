using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.109.0: a hover label. Put it on a button (UiKit.Hint) and pointing at the button shows a small dark box
    /// with its text beside the mouse; moving off, or the button going away, hides it. One box is shared by every
    /// hint and made once per canvas; it never catches the mouse, so it can't make the button lose the hover.
    /// Nothing runs per frame: the box is placed when the mouse comes onto the button.
    /// </summary>
    internal class HoverHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        /// <summary>What the label says. Change it any time; a shown label picks it up the next time it's pointed at.</summary>
        public string Text = "";

        private const float MaxW = 320f, PadX = 10f, PadY = 6f;
        private static readonly Color BoxColor = new Color(0.07f, 0.05f, 0.035f, 0.96f);
        private static readonly Color RimColor = new Color(1f, 0.63f, 0.24f, 0.55f);

        private static GameObject s_box;
        private static RectTransform s_boxRt, s_textRt;
        private static Text s_text;
        private static Canvas s_canvas;
        private static HoverHint s_owner;

        public void OnPointerEnter(PointerEventData e)
        {
            if (string.IsNullOrEmpty(Text)) return;
            Canvas c = GetComponentInParent<Canvas>();
            if (c == null) return;
            c = c.rootCanvas;
            if (!Ensure(c)) return;
            s_owner = this;
            s_text.text = Text;
            s_box.transform.SetAsLastSibling();

            // Size: one line up to MaxW wide, wrapped beyond that.
            s_textRt.sizeDelta = new Vector2(MaxW, 10f);
            float w = Mathf.Min(MaxW, s_text.preferredWidth + 2f);
            s_textRt.sizeDelta = new Vector2(w, 10f);
            float h = s_text.preferredHeight;
            s_textRt.sizeDelta = new Vector2(w, h);
            float bw = w + 2f * PadX, bh = h + 2f * PadY;
            s_boxRt.sizeDelta = new Vector2(bw, bh);

            // Place: below and right of the mouse, kept inside the screen.
            var canvasRt = (RectTransform)c.transform;
            Camera cam = c.renderMode == RenderMode.ScreenSpaceOverlay ? null : c.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, e.position, cam, out Vector2 at)) return;
            Rect r = canvasRt.rect;
            float x = at.x + 18f, y = at.y - 22f;                 // top-left corner of the box
            if (x + bw > r.xMax - 4f) x = at.x - bw - 10f;
            if (y - bh < r.yMin + 4f) y = at.y + bh + 10f;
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
            s_owner = null;
            if (s_box != null && s_box.activeSelf) s_box.SetActive(false);
        }

        private static bool Ensure(Canvas c)
        {
            if (s_box != null && s_canvas == c) return true;
            if (s_box != null) Object.Destroy(s_box);
            s_canvas = c;
            s_box = UiKit.Box(c.transform, BoxColor);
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

            // The box must never take the mouse, or the button under it would lose its hover and the box would flicker.
            foreach (Graphic g in s_box.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            CanvasGroup cg = s_box.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;
            s_box.SetActive(false);
            return true;
        }
    }
}
