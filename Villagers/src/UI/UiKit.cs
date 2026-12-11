using System;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// Phases 8 and 9: the small set of Unity UI pieces the settlement panel and the companion wheel are built from.
    /// Only the wood panel, the font, the screen to draw on and the input block come from Jötunn; buttons and text are
    /// plain Unity UI, so a change in the game's own button style can't break them.
    /// </summary>
    internal static class UiKit
    {
        public static readonly Color ButtonColor = new Color(0.30f, 0.22f, 0.14f, 0.95f);
        public static readonly Color ButtonHot = new Color(0.62f, 0.42f, 0.16f, 0.98f);
        public static readonly Color Orange = new Color(1f, 0.63f, 0.24f, 1f);

        private static Font s_font;

        public static Font Font
        {
            get
            {
                if (s_font != null) return s_font;
                try { s_font = GUIManager.Instance.AveriaSerifBold; } catch { }
                if (s_font == null) { try { s_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { } }
                if (s_font == null) { try { s_font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
                return s_font;
            }
        }

        /// <summary>The screen-space canvas Jötunn keeps in front of the game's own windows.</summary>
        public static Transform Root
        {
            get
            {
                try { return GUIManager.CustomGUIFront != null ? GUIManager.CustomGUIFront.transform : null; }
                catch { return null; }
            }
        }

        /// <summary>A window in the middle of the screen: the game's wood panel, or a dark box if that isn't there.</summary>
        public static GameObject Window(string name, float w, float h)
        {
            Transform root = Root;
            if (root == null) return null;
            GameObject go = null;
            try
            {
                go = GUIManager.Instance.CreateWoodpanel(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, w, h, true);
            }
            catch (Exception e) { VLog.Once("ui-wood", "No wood panel from Jötunn, using a plain box: " + e.Message); }
            if (go == null)
            {
                go = Box(root, new Color(0.12f, 0.09f, 0.07f, 0.96f));
                RectTransform rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(w, h);
            }
            go.name = name;
            return go;
        }

        public static GameObject Box(Transform parent, Color c)
        {
            var go = new GameObject("box", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = c;
            return go;
        }

        /// <summary>An empty child to hold a group of pieces, placed like everything else (top left, y down).</summary>
        public static Transform Group(Transform parent, float x, float y, float w, float h)
        {
            var go = new GameObject("group", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place(go, x, y, w, h);
            return go.transform;
        }

        /// <summary>Puts a piece at x, y from the parent's top left corner (y down), w by h.</summary>
        public static RectTransform Place(GameObject go, float x, float y, float w, float h)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>Puts a piece with its centre at x, y from the parent's centre (y up), w by h.</summary>
        public static RectTransform PlaceCentered(GameObject go, float x, float y, float w, float h)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static Text Label(Transform parent, string s, float x, float y, float w, float h, int size = 15,
            TextAnchor anchor = TextAnchor.UpperLeft)
        {
            var go = new GameObject("label", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place(go, x, y, w, h);
            return Setup(go, s, size, anchor);
        }

        public static Text Setup(GameObject go, string s, int size, TextAnchor anchor)
        {
            Text t = go.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = Color.white;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            t.text = s ?? "";
            return t;
        }

        public static Button Btn(Transform parent, string s, float x, float y, float w, float h, Action onClick, int size = 14)
        {
            GameObject go = Box(parent, ButtonColor);
            go.name = "button";
            Place(go, x, y, w, h);
            return MakeButton(go, s, size, onClick);
        }

        public static Button MakeButton(GameObject go, string s, int size, Action onClick)
        {
            Button b = go.AddComponent<Button>();
            b.targetGraphic = go.GetComponent<Image>();
            ColorBlock cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.35f, 1.25f, 1.1f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            b.colors = cb;
            if (onClick != null)
                b.onClick.AddListener(() =>
                {
                    try { onClick(); }
                    catch (Exception e) { Plugin.Log.LogWarning("Villagers: a button failed: " + e); }
                });
            var tgo = new GameObject("text", typeof(RectTransform));
            tgo.transform.SetParent(go.transform, false);
            RectTransform rt = (RectTransform)tgo.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(3f, 1f);
            rt.offsetMax = new Vector2(-3f, -1f);
            Setup(tgo, s, size, TextAnchor.MiddleCenter);
            return b;
        }

        /// <summary>Runs enter and exit when the mouse goes over and off a piece.</summary>
        public static void OnHover(GameObject go, Action enter, Action exit)
        {
            EventTrigger t = go.GetComponent<EventTrigger>() ?? go.AddComponent<EventTrigger>();
            var e1 = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            e1.callback.AddListener(_ => { try { enter?.Invoke(); } catch { } });
            t.triggers.Add(e1);
            var e2 = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            e2.callback.AddListener(_ => { try { exit?.Invoke(); } catch { } });
            t.triggers.Add(e2);
        }

        private static int s_blocks;

        /// <summary>Shows the mouse and stops the player and camera from moving while a screen is open. Counted, so two screens can share it.</summary>
        public static void Block(bool on)
        {
            s_blocks = Mathf.Max(0, s_blocks + (on ? 1 : -1));
            try { GUIManager.BlockInput(s_blocks > 0); }
            catch (Exception e) { VLog.Once("ui-block", "Couldn't block game input for a screen: " + e.Message); }
        }

        public static string Pct(float a, float b) => b > 0f ? $"{100f * a / b:0}%" : "-";
    }
}
