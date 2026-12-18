using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.109.0: a hover label. Put it on a button (UiKit.Hint) and pointing at the button shows a box with its text
    /// beside the mouse; moving off, or the button going away, hides it. One box is shared by every hint; it never
    /// catches the mouse, so it can't make the button lose the hover.
    /// 0.110.0: the box lives on its own screen-wide canvas drawn above everything else, scaled like the canvas of the
    /// button pointed at, and kept on screen.
    /// </summary>
    /// <remarks>
    /// 0.124.2: the box is a copy of the game's own tooltip box (the one items show in the inventory), filled and placed
    /// by us: the first line is its heading and the rest the text under it, as the game shows an item's name over its
    /// description. 0.121.0 handed the text to the game's tooltip component instead, which never showed over our
    /// windows, so nothing showed at all. Our own dark box, laid out the same way, is only the fallback.
    /// </remarks>
    internal class HoverHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private string m_topic = "", m_body = "";
        private string m_rawTopic = "", m_rawBody = "";

        private static string Words(string s)
        {
            if (s.IndexOf('$') < 0 || Localization.instance == null) return s;
            try { return Localization.instance.Localize(s); } catch { return s; }
        }

        /// <summary>What the label says: a heading line, then the text. Change it any time; a shown label follows.</summary>
        public string Text
        {
            get => m_topic.Length == 0 ? m_body : m_body.Length == 0 ? m_topic : m_topic + "\n" + m_body;
            set
            {
                value = value ?? "";
                int nl = value.IndexOf('\n');
                Set(nl > 0 ? value.Substring(0, nl) : "", nl > 0 ? value.Substring(nl + 1) : value);
            }
        }

        /// <summary>A heading and the text under it (either may be empty).</summary>
        public void Set(string topic, string body)
        {
            topic = topic ?? "";
            body = body ?? "";
            if (topic == m_rawTopic && body == m_rawBody) return;
            m_rawTopic = topic;
            m_rawBody = body;
            // 0.124.3: the game's item text comes with $words for the language file ("$item_weight"): the game's own
            // tooltip turns them into words, so we do too.
            m_topic = Words(topic);
            m_body = Words(body);
            if (s_owner == this && s_box != null && s_box.activeSelf) Fill(); // shown now: follow the change
        }

        /// <summary>0.109.0's box sizes.</summary>
        private const float MaxW = 340f, PadX = 12f, PadY = 9f;
        private static readonly Color BoxColor = new Color(0.08f, 0.06f, 0.045f, 0.94f);

        private static GameObject s_box;
        private static RectTransform s_boxRt;
        private static Canvas s_canvas;
        private static CanvasScaler s_scaler;
        /// <summary>0.115.0: the labels' drawing order, the highest a canvas can have; the window layer stays under it.</summary>
        internal const int Order = 32767;
        private static HoverHint s_owner;
        private static Vector2 s_mouse;

        // The game's box: its heading and text parts (TextMeshPro, set by reflection).
        private static bool s_game, s_gameFailed;
        private static Component s_gTopic, s_gText;
        // Ours: a heading and a text.
        private static Text s_oTopic, s_oText;
        private static RectTransform s_oTopicRt, s_oTextRt;

        public void OnPointerEnter(PointerEventData e)
        {
            if (m_topic.Length == 0 && m_body.Length == 0) return;
            Canvas from = GetComponentInParent<Canvas>();
            if (from == null) return;
            from = from.rootCanvas;
            if (!Ensure()) return;
            // Scale like the canvas the button is on, so the box matches the game's GUI scale.
            float scale = from.scaleFactor > 0.01f ? from.scaleFactor : 1f;
            if (Mathf.Abs(s_scaler.scaleFactor - scale) > 0.001f) { s_scaler.scaleFactor = scale; s_canvas.scaleFactor = scale; }
            s_owner = this;
            s_mouse = e.position;
            Fill();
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

        /// <summary>Puts the owner's text in the box, sizes it and places it by the mouse.</summary>
        private static void Fill()
        {
            HoverHint h = s_owner;
            if (h == null || s_box == null) return;
            try
            {
                if (!s_box.activeSelf) s_box.SetActive(true);
                Vector2 size = s_game ? FillGame(h.m_topic, h.m_body) : FillOurs(h.m_topic, h.m_body);
                Place(size);
            }
            catch (Exception ex)
            {
                VLog.Once("hint-fill", "A hover label couldn't show: " + ex.Message);
                s_box.SetActive(false);
            }
        }

        private static Vector2 FillGame(string topic, string body)
        {
            if (s_gTopic != null)
            {
                GameUi.SetTmp(s_gTopic, topic);
                if (s_gTopic.gameObject.activeSelf != topic.Length > 0) s_gTopic.gameObject.SetActive(topic.Length > 0);
            }
            if (s_gText != null)
            {
                // With no heading, a single line shows as the text, as the game shows its short tooltips.
                string t = s_gTopic == null && topic.Length > 0 ? topic + "\n" + body : body;
                GameUi.SetTmp(s_gText, t);
                if (s_gText.gameObject.activeSelf != t.Length > 0) s_gText.gameObject.SetActive(t.Length > 0);
            }
            FitGameWidth(topic, s_gTopic == null && topic.Length > 0 ? topic + "\n" + body : body);
            LayoutRebuilder.ForceRebuildLayoutImmediate(s_boxRt);
            Vector2 size = s_boxRt.rect.size;
            if (size.x < 1f || size.y < 1f) size = s_boxRt.sizeDelta;
            return size;
        }

        // 0.126.0: the game's box is a fixed width (310); it now fits the text, up to that width.
        private static RectTransform s_gBkg, s_gTopicRt, s_gTextRt;
        private static LayoutElement s_gTopicLe;
        private static float s_gBkgW0, s_gTopicW0, s_gTextW0;

        private static void RememberWidths()
        {
            s_gTextRt = s_gText != null ? s_gText.GetComponent<RectTransform>() : null;
            s_gTopicRt = s_gTopic != null ? s_gTopic.GetComponent<RectTransform>() : null;
            s_gBkg = s_gTextRt != null ? s_gTextRt.parent as RectTransform : null;
            if (s_gBkg == s_boxRt) s_gBkg = null;
            s_gTopicLe = s_gTopic != null ? s_gTopic.GetComponent<LayoutElement>() : null;
            s_gBkgW0 = s_gBkg != null ? s_gBkg.sizeDelta.x : 0f;
            s_gTextW0 = s_gTextRt != null ? s_gTextRt.sizeDelta.x : 0f;
            s_gTopicW0 = s_gTopicRt != null ? s_gTopicRt.sizeDelta.x : 0f;
            if (s_gTopicLe != null && s_gTopicLe.preferredWidth > 0f) s_gTopicW0 = s_gTopicLe.preferredWidth;
            // a width the fitter sets would undo ours
            if (s_gBkg != null)
            {
                ContentSizeFitter f = s_gBkg.GetComponent<ContentSizeFitter>();
                if (f != null) f.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            }
            if (s_gTextRt != null)
            {
                ContentSizeFitter f = s_gTextRt.GetComponent<ContentSizeFitter>();
                if (f != null) f.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            }
        }

        /// <summary>The widest line a TextMeshPro text would draw, unwrapped (0 when it can't tell).</summary>
        private static float PreferredWidth(Component tmp, string s)
        {
            if (tmp == null || string.IsNullOrEmpty(s)) return 0f;
            try
            {
                System.Reflection.MethodInfo m = tmp.GetType().GetMethod("GetPreferredValues", new[] { typeof(string) });
                return m != null && m.Invoke(tmp, new object[] { s }) is Vector2 v ? v.x : 0f;
            }
            catch { return 0f; }
        }

        private static void FitGameWidth(string topic, string text)
        {
            if (s_gBkg == null || s_gTextRt == null || s_gBkgW0 < 20f || s_gTextW0 < 20f) return;
            float tw = PreferredWidth(s_gText, text);
            float hw = s_gTopic != null && topic.Length > 0 ? PreferredWidth(s_gTopic, topic) : 0f;
            if (tw <= 0f && hw <= 0f) return;
            float w = Mathf.Clamp(Mathf.Max(tw, hw) + 4f, 40f, s_gTextW0);
            float pad = s_gBkgW0 - s_gTextW0;
            s_gBkg.sizeDelta = new Vector2(w + pad, s_gBkg.sizeDelta.y);
            s_gTextRt.sizeDelta = new Vector2(w, s_gTextRt.sizeDelta.y);
            if (s_gTopicRt != null)
            {
                float th = Mathf.Min(s_gTopicW0 > 0f ? s_gTopicW0 : w, w);
                s_gTopicRt.sizeDelta = new Vector2(th, s_gTopicRt.sizeDelta.y);
                if (s_gTopicLe != null && s_gTopicLe.preferredWidth > 0f) s_gTopicLe.preferredWidth = th;
                if (s_gTopicLe != null && s_gTopicLe.minWidth > th) s_gTopicLe.minWidth = th;
            }
        }

        private static Vector2 FillOurs(string topic, string body)
        {
            bool head = topic.Length > 0;
            s_oTopic.gameObject.SetActive(head);
            s_oTopic.text = topic;
            s_oText.gameObject.SetActive(body.Length > 0);
            s_oText.text = body;

            // One line up to MaxW wide, wrapped beyond that; the heading centred over the text.
            float w = 0f;
            if (head) { s_oTopicRt.sizeDelta = new Vector2(MaxW, 10f); w = Mathf.Max(w, s_oTopic.preferredWidth + 2f); }
            if (body.Length > 0) { s_oTextRt.sizeDelta = new Vector2(MaxW, 10f); w = Mathf.Max(w, s_oText.preferredWidth + 2f); }
            w = Mathf.Clamp(w, 16f, MaxW);
            float y = PadY;
            if (head)
            {
                s_oTopicRt.sizeDelta = new Vector2(w, 10f);
                float th = s_oTopic.preferredHeight;
                s_oTopicRt.sizeDelta = new Vector2(w, th);
                s_oTopicRt.anchoredPosition = new Vector2(PadX, -y);
                y += th + (body.Length > 0 ? 4f : 0f);
            }
            if (body.Length > 0)
            {
                s_oTextRt.sizeDelta = new Vector2(w, 10f);
                float bh = s_oText.preferredHeight;
                s_oTextRt.sizeDelta = new Vector2(w, bh);
                s_oTextRt.anchoredPosition = new Vector2(PadX, -y);
                y += bh;
            }
            Vector2 size = new Vector2(w + 2f * PadX, y + PadY);
            s_boxRt.sizeDelta = size;
            return size;
        }

        /// <summary>Below and right of the mouse, flipped to the other side near an edge, kept on screen.</summary>
        private static void Place(Vector2 size)
        {
            float scale = s_scaler.scaleFactor > 0.01f ? s_scaler.scaleFactor : 1f;
            float sw = Screen.width / scale, sh = Screen.height / scale;
            float bw = size.x, bh = size.y;
            // The canvas is screen-sized with its middle at (0, 0); the box's pivot is its top-left corner.
            Vector2 at = new Vector2(s_mouse.x / scale - sw / 2f, s_mouse.y / scale - sh / 2f);
            float x = at.x + 20f, y = at.y - 20f;
            if (x + bw > sw / 2f - 4f) x = at.x - bw - 12f;
            if (y - bh < -sh / 2f + 4f) y = at.y + bh + 12f;
            x = Mathf.Clamp(x, -sw / 2f + 4f, Mathf.Max(-sw / 2f + 4f, sw / 2f - bw - 4f));
            y = Mathf.Clamp(y, Mathf.Min(sh / 2f - 4f, -sh / 2f + bh + 4f), sh / 2f - 4f);
            s_boxRt.pivot = new Vector2(0f, 1f);
            s_boxRt.anchoredPosition = new Vector2(x, y);
        }

        /// <summary>0.110.0: the label's own canvas, made once and kept between scenes, drawn above every other.</summary>
        private static bool Ensure()
        {
            if (s_box != null)
            {
                // The game's box was missing at first (no inventory yet): use it once it's there.
                if (s_game || s_gameFailed || GameUi.TooltipPrefab == null) return true;
                UnityEngine.Object.Destroy(s_box);
                s_box = null;
            }
            if (s_canvas == null)
            {
                var root = new GameObject("VLG_HintCanvas", typeof(RectTransform));
                UnityEngine.Object.DontDestroyOnLoad(root);
                s_canvas = root.AddComponent<Canvas>();
                s_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                s_canvas.overrideSorting = true;
                s_canvas.sortingOrder = Order;                  // above the game's menus and every mod window (0.115.0: the highest there is)
                s_scaler = root.AddComponent<CanvasScaler>();
                s_scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                s_scaler.scaleFactor = 1f;
                // No GraphicRaycaster: nothing on this canvas ever takes the mouse.
            }
            s_game = false;
            GameObject prefab = GameUi.TooltipPrefab;
            if (prefab != null)
            {
                try { s_game = BuildGame(prefab); }
                catch (Exception e) { VLog.Once("hint-game", "Couldn't copy the game's tooltip box, using our own: " + e.Message); s_game = false; }
            }
            if (!s_game) { s_gameFailed = prefab != null; BuildOurs(); }
            foreach (Graphic g in s_box.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            s_box.SetActive(false);
            return true;
        }

        private static bool BuildGame(GameObject prefab)
        {
            if (s_box != null) UnityEngine.Object.Destroy(s_box);
            s_box = UnityEngine.Object.Instantiate(prefab, s_canvas.transform, false);
            s_box.name = "VLG_hint";
            s_boxRt = s_box.GetComponent<RectTransform>();
            if (s_boxRt == null) { UnityEngine.Object.Destroy(s_box); s_box = null; return false; }
            s_boxRt.anchorMin = s_boxRt.anchorMax = new Vector2(0.5f, 0.5f);
            s_boxRt.localScale = Vector3.one;
            foreach (Canvas c in s_box.GetComponentsInChildren<Canvas>(true)) if (c.gameObject != s_box) c.overrideSorting = false;
            s_gTopic = GameUi.TmpNamed(s_box.transform, "Topic");
            s_gText = GameUi.TmpNamed(s_box.transform, "Text");
            if (s_gText == s_gTopic) s_gTopic = null;
            if (s_gText == null) { UnityEngine.Object.Destroy(s_box); s_box = null; return false; }
            RememberWidths();
            Plugin.Log.LogInfo($"Villagers: hover labels use the game's tooltip box ({s_box.transform.childCount} parts, heading {(s_gTopic != null ? "found" : "missing")})");
            return true;
        }

        private static void BuildOurs()
        {
            if (s_box != null) UnityEngine.Object.Destroy(s_box);
            s_box = UiKit.Box(s_canvas.transform, BoxColor);
            s_box.name = "VLG_hint";
            s_boxRt = s_box.GetComponent<RectTransform>();
            s_boxRt.anchorMin = s_boxRt.anchorMax = new Vector2(0.5f, 0.5f);
            s_boxRt.pivot = new Vector2(0f, 1f);
            Outline rim = s_box.AddComponent<Outline>();
            rim.effectColor = new Color(0f, 0f, 0f, 0.8f);
            rim.effectDistance = new Vector2(1f, -1f);

            s_oTopic = MakeText("topic", UiKit.SizeBody + 1, TextAnchor.UpperCenter, out s_oTopicRt);
            s_oTopic.fontStyle = FontStyle.Bold;
            s_oTopic.color = Color.white;
            s_oText = MakeText("text", UiKit.SizeSmall + 1, TextAnchor.UpperLeft, out s_oTextRt);
            s_oText.color = new Color(0.92f, 0.90f, 0.86f, 1f);
        }

        private static Text MakeText(string name, int size, TextAnchor anchor, out RectTransform rt)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(s_box.transform, false);
            Text t = UiKit.Setup(go, "", size, anchor);
            t.verticalOverflow = VerticalWrapMode.Overflow;
            rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            return t;
        }
    }
}
