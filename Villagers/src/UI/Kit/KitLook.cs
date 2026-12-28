using System;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// The colours, sizes and art every window shares, taken from the game's hammer window (its groups, its picked
    /// cell, its tabs) and its crafting window (its rows, its costs, its one big button).
    /// </summary>
    internal static class KitLook
    {
        public const float WideW = 1085f, SmallW = 570f, TallH = 650f;
        public const float Edge = 16f, HeadH = 58f, TabH = 34f, RowH = 32f, TagH = 30f, CellSize = 64f, CellGap = 2f;

        public static readonly Color Ink = new Color(0.95f, 0.93f, 0.89f, 1f);
        public static readonly Color Soft = new Color(0.80f, 0.75f, 0.67f, 1f);
        public static readonly Color Title = new Color(1f, 0.72f, 0.36f, 1f);
        public static readonly Color Bad = new Color(1f, 0.54f, 0.48f, 1f);
        public static readonly Color Good = new Color(0.61f, 0.89f, 0.51f, 1f);
        public static readonly Color Needs = new Color(1f, 0.89f, 0f, 1f);
        public static readonly Color Off = new Color(0.62f, 0.60f, 0.56f, 1f);

        public static readonly Color Dark = new Color(0f, 0f, 0f, 0.56f);
        public static readonly Color RowBack = new Color(0.70f, 0.70f, 0.70f, 0.10f);
        public static readonly Color Picked = new Color(0.76f, 0.50f, 0.18f, 0.88f);
        public static readonly Color GroupOn = new Color(0.38f, 0.66f, 0.90f, 0.59f);
        public static readonly Color CellBack = new Color(0f, 0f, 0f, 0.50f);
        public static readonly Color Handle = new Color(0.94f, 0.59f, 0.03f, 1f);

        public const string HexBad = "#ff8a7a", HexGood = "#9be383", HexNeeds = "#ffe300", HexSoft = "#cbbfab", HexTitle = "#ffb75c";

        public static string Bold(string s) => UiKit.Col(HexTitle, s);

        /// <summary>A small picture by name: a tick, a cross, the star. Null when the game hasn't got it.</summary>
        public static Sprite Tick => UiKit.GameSprite("check_yes");
        public static Sprite Cross => UiKit.GameSprite("x_no");
        public static Sprite Star => UiKit.GameSprite("craft_icon_32");

        /// <summary>The star the crafting window writes a station's level on. The picture itself is silver: the window colours it.</summary>
        public static Sprite LevelStar { get { Image i = StationStar; return i != null ? i.sprite : UiKit.GameSprite("craft_icon_64"); } }

        /// <summary>The colour the crafting window gives that star, or gold when it can't be read.</summary>
        public static Color LevelStarColor
        {
            get
            {
                Image i = StationStar;
                if (i != null)
                {
                    Color.RGBToHSV(i.color, out float _, out float strong, out float _);
                    if (strong > 0.3f) return new Color(i.color.r, i.color.g, i.color.b, 1f);
                }
                return new Color(1f, 0.78f, 0.12f, 1f);
            }
        }

        private static Image s_stationStar;
        private static Image StationStar
        {
            get
            {
                if (s_stationStar) return s_stationStar;
                Transform root = InventoryGui.instance != null ? InventoryGui.instance.m_craftingStationLevelRoot : null;
                if (root == null) return null;
                foreach (Image i in root.GetComponentsInChildren<Image>(true))
                    if (i.sprite != null && i.sprite.name.StartsWith("craft_icon", StringComparison.OrdinalIgnoreCase)) return s_stationStar = i;
                return null;
            }
        }

        /// <summary>A flat box that takes the mouse or not.</summary>
        public static Image Box(Transform parent, string name, Color c, bool mouse = false)
        {
            GameObject go = UiKit.Box(parent, c);
            go.name = name;
            Image i = go.GetComponent<Image>();
            i.raycastTarget = mouse;
            return i;
        }

        public static Text Words(Transform parent, int size, Color c, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            Text t = UiKit.Label(parent, "", 0f, 0f, 10f, 10f, size, anchor);
            t.color = c;
            return t;
        }

        /// <summary>One line that shrinks a little rather than losing its end.</summary>
        public static Text Line(Transform parent, int size, Color c, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            Text t = Words(parent, size, c, anchor);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Max(10, size - 5);
            t.resizeTextMaxSize = size;
            return t;
        }

        public static void Say(Text t, string s)
        {
            s = s ?? "";
            if (t.text != s) t.text = s;
        }

        public static void Show(Component c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
        }

        public static void SetIcon(Image i, Sprite s, bool dim = false)
        {
            if (i.sprite != s) i.sprite = s;
            Show(i, s != null);
            i.color = dim ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
        }

        /// <summary>How tall a text gets in this width.</summary>
        public static float Tall(Text t, float w)
        {
            t.rectTransform.sizeDelta = new Vector2(w, t.rectTransform.sizeDelta.y);
            return Mathf.Ceil(t.preferredHeight) + 2f;
        }

        /// <summary>The braided line under the game's tabs.</summary>
        public static Image Line(Transform parent)
        {
            Image i = UiKit.SpriteBox(parent, "panel_separator", Color.white, new Color(Title.r, Title.g, Title.b, 0.45f));
            i.gameObject.name = "line";
            i.type = Image.Type.Simple;
            return i;
        }

        /// <summary>Draws a window as the hammer's: its own wood, read off the game's hammer window.</summary>
        public static void Wood(GameObject go)
        {
            Image img = go != null ? go.GetComponent<Image>() : null;
            if (img == null) return;
            Image src = null;
            try
            {
                GameObject from = Hud.instance != null ? Hud.instance.m_pieceSelectionWindow : null;
                if (from != null)
                    foreach (Image i in from.GetComponentsInChildren<Image>(true))
                        if (i.sprite != null && i.sprite.name.StartsWith("woodpanel", StringComparison.OrdinalIgnoreCase)) { src = i; break; }
            }
            catch (Exception e) { VLog.Once("kit-wood", "Couldn't read the hammer window's wood: " + e.Message); }
            if (src == null) return; // keeps the inventory's art, which UiKit.Window dressed it in
            img.sprite = src.sprite;
            img.type = src.type;
            img.color = src.color;
            img.material = src.material;
            img.pixelsPerUnitMultiplier = src.pixelsPerUnitMultiplier;
            img.fillCenter = true;
        }

        public static void ButtonLook(Image img, Button b, bool enabled)
        {
            Sprite n = UiKit.GameSprite(enabled ? "button" : "button_disabled");
            if (n == null) { img.color = enabled ? UiKit.ButtonColor : new Color(0.2f, 0.19f, 0.18f, 0.9f); return; }
            img.sprite = n;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            b.transition = Selectable.Transition.SpriteSwap;
            SpriteState st = b.spriteState;
            st.highlightedSprite = enabled ? UiKit.GameSprite("button_highlight") ?? n : n;
            st.pressedSprite = enabled ? UiKit.GameSprite("button_pressed") ?? n : n;
            st.selectedSprite = n;
            st.disabledSprite = n;
            b.spriteState = st;
        }

        public static void TabLook(Image img, Button b, bool on)
        {
            Sprite n = UiKit.GameSprite(on ? "button_tab_selected" : "button_tab");
            if (n == null) { img.color = on ? UiKit.ButtonHot : UiKit.ButtonColor; return; }
            img.sprite = n;
            img.type = n.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            img.color = Color.white;
            b.transition = Selectable.Transition.SpriteSwap;
            SpriteState st = b.spriteState;
            st.highlightedSprite = on ? n : UiKit.GameSprite("button_tab_hover") ?? n;
            st.pressedSprite = UiKit.GameSprite("button_tab_selected") ?? n;
            st.selectedSprite = n;
            st.disabledSprite = n;
            b.spriteState = st;
        }
    }
}
