using System;
using System.Collections.Generic;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// Phases 8 and 9, restyled in 0.13.0: the pieces the settlement panel and the companion wheel are built from,
    /// dressed in Valheim's own look. The wood panel, the font, the button, tab, field and bar sprites, the item icons
    /// and the scrollbar style all come from the game through Jötunn. Every sprite is looked up by name and cached;
    /// when one isn't found the piece falls back to a plain coloured box, so a renamed sprite costs looks, not a crash.
    /// </summary>
    internal static class UiKit
    {
        // Valheim's own text colours (0.121.0: the values Jötunn reads from the game: ValheimOrange, ValheimBeige, ValheimYellow).
        public static readonly Color Orange = new Color(1f, 0.631f, 0.235f, 1f);
        public static readonly Color Beige = new Color(0.8529f, 0.725f, 0.5331f, 1f);
        public static readonly Color Dim = new Color(0.72f, 0.67f, 0.58f, 1f);
        public static readonly Color Red = new Color(1f, 0.38f, 0.32f, 1f);
        public static readonly Color Green = new Color(0.55f, 0.86f, 0.45f, 1f);
        public static readonly Color Yellow = new Color(1f, 0.889f, 0f, 1f);

        // The same colours for rich text.
        public const string HexOrange = "#ffa13c", HexDim = "#b8ab94", HexRed = "#ff6152", HexGreen = "#8cdb73", HexYellow = "#ffe300", HexBeige = "#d9b988";

        // Plain-box fallbacks, used only when a sprite can't be found.
        public static readonly Color ButtonColor = new Color(0.30f, 0.22f, 0.14f, 0.95f);
        public static readonly Color ButtonHot = new Color(0.62f, 0.42f, 0.16f, 0.98f);

        // Text sizes, kept the same across both screens.
        public const int SizeTitle = 26, SizeHeading = 20, SizeBody = 17, SizeSmall = 15, SizeButton = 16;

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

        private static Font s_titleFont;

        /// <summary>0.121.0: the game's Norse capitals, as its window and item names use; the body font when missing.</summary>
        public static Font TitleFont
        {
            get
            {
                if (s_titleFont != null) return s_titleFont;
                try { s_titleFont = GUIManager.Instance.NorseBold; } catch { }
                return s_titleFont != null ? s_titleFont : Font;
            }
        }

        /// <summary>
        /// Where our windows go. 0.50.0: our own layer inside the screen-space canvas Jötunn keeps in front of the game's
        /// windows, with its own drawing order set just above the game's HUD (UiSortingOrder, 0 = that). So the HUD's
        /// hover text never draws over the wheel and no HUD strip catches clicks meant for a window. It hides while the
        /// game's menu is open. UiLayer off puts windows straight on Jötunn's canvas, as before.
        /// </summary>
        public static Transform Root
        {
            get
            {
                Transform front;
                try { front = GUIManager.CustomGUIFront != null ? GUIManager.CustomGUIFront.transform : null; }
                catch { front = null; }
                if (front == null || !VillagerConfig.UiLayer.Value) return front;
                try { if (s_layer == null || s_layer.transform.parent != front) BuildLayer(front); }
                catch (Exception e) { VLog.Once("ui-layer", "Couldn't make the villagers' window layer, using Jötunn's: " + e.Message); s_layer = null; }
                return s_layer != null ? s_layer.transform : front;
            }
        }

        private static GameObject s_layer;
        private static Canvas s_layerCanvas;
        private static float s_orderCheck;
        private static int s_order;

        private static void BuildLayer(Transform front)
        {
            if (s_layer != null) UnityEngine.Object.Destroy(s_layer);
            s_layer = new GameObject("VLG_WindowLayer", typeof(RectTransform));
            s_layer.transform.SetParent(front, false);
            Fill(s_layer);
            s_layerCanvas = s_layer.AddComponent<Canvas>();
            Canvas parent = front.GetComponentInParent<Canvas>();
            if (parent != null) s_layerCanvas.additionalShaderChannels = parent.additionalShaderChannels;
            s_layerCanvas.overrideSorting = true;
            s_order = Order();
            s_layerCanvas.sortingOrder = s_order;
            s_layer.AddComponent<GraphicRaycaster>();
            s_layer.transform.SetAsLastSibling();
            s_orderCheck = Time.unscaledTime + 5f;
            if (VLog.On) Plugin.Log.LogInfo($"[Villagers] window layer made, drawing order {s_order}");
        }

        /// <summary>Just above the highest canvas the game draws its HUD on, leaving the menu and the console above us.</summary>
        private static int Order()
        {
            int set = VillagerConfig.UiSortingOrder.Value;
            if (set != 0) return Mathf.Min(set, HoverHint.Order - 1); // 0.115.0: never over the hover labels
            int max = 0;
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
            {
                if (c == null || c == s_layerCanvas || !c.isActiveAndEnabled) continue;
                if (c.renderMode == RenderMode.WorldSpace) continue;
                // 0.115.0: not our own hover-label canvas (or any other of ours): counting it put the windows above it
                // once a label had been shown, so labels drew under the panels.
                if (c.gameObject.name.StartsWith("VLG_", StringComparison.Ordinal) && c.gameObject.name != "VLG_WindowLayer") continue;
                if (!c.isRootCanvas && !c.overrideSorting) continue;
                // A canvas of its own for the menu or the console stays above us; the HUD's canvas never counts as one.
                if ((Holds(c, Menu.instance) || Holds(c, global::Console.instance)) && !Holds(c, Hud.instance)) continue;
                max = Mathf.Max(max, c.sortingOrder);
            }
            return Mathf.Min(max + 1, HoverHint.Order - 1); // 0.115.0: always under the hover labels
        }

        private static bool Holds(Canvas c, Component thing) => thing != null && thing.transform.IsChildOf(c.transform);

        /// <summary>Every frame from the plugin: hide under the game's menu, and follow canvases other mods add.</summary>
        public static void LayerTick()
        {
            if (s_layer == null || s_layerCanvas == null) return;
            bool show = !Menu.IsVisible();
            if (s_layerCanvas.enabled != show) s_layerCanvas.enabled = show;
            if (Time.unscaledTime < s_orderCheck) return;
            s_orderCheck = Time.unscaledTime + 5f;
            int order = Order();
            if (order != s_order) { s_order = order; s_layerCanvas.sortingOrder = order; }
        }

        /// <summary>0.51.0: how often the wheel, the settlement panel's frame and its pages were built.</summary>
        public static int WheelBuilds, PanelBuilds, PageBuilds;

        public static string WindowText =>
            $"built once: {(VillagerConfig.UiBuildOnce.Value ? "on" : "off")}, wheel built {WheelBuilds}x, panel frame {PanelBuilds}x, panel pages {PageBuilds}x";

        public static string LayerText => !VillagerConfig.UiLayer.Value ? "off (Jötunn's canvas)" : s_layer == null ? "not made yet" : $"drawing order {s_order}";

        /// <summary>0.50.0: a window that opens or comes back is drawn over the other villager windows.</summary>
        public static void Front(GameObject go)
        {
            if (go != null) go.transform.SetAsLastSibling();
        }

        // ---------- the game's sprites ----------

        private static readonly Dictionary<string, Sprite> s_sprites = new Dictionary<string, Sprite>();

        /// <summary>One of the game's UI sprites by name (button, button_tab_selected, text_field, bar_gradient...), or null.</summary>
        public static Sprite GameSprite(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (s_sprites.TryGetValue(name, out Sprite s)) return s;
            s = null;
            try { s = GUIManager.Instance.GetSprite(name); }
            catch (Exception e) { VLog.Once("ui-sprite-" + name, $"No game sprite \"{name}\": {e.Message}"); }
            if (s == null) VLog.Once("ui-sprite-null-" + name, $"The game sprite \"{name}\" wasn't found; using a plain box instead");
            s_sprites[name] = s;
            return s;
        }

        private static readonly Dictionary<string, Sprite> s_icons = new Dictionary<string, Sprite>();

        /// <summary>An item's own icon from the game, by prefab name (SwordIron, MeadHealthMinor...), or null.</summary>
        public static Sprite ItemIcon(string prefab)
        {
            if (string.IsNullOrEmpty(prefab)) return null;
            if (s_icons.TryGetValue(prefab, out Sprite s) && s != null) return s;
            s = null;
            try
            {
                GameObject go = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefab) : null;
                ItemDrop drop = go != null ? go.GetComponent<ItemDrop>() : null;
                if (drop != null) s = drop.m_itemData.GetIcon();
            }
            catch { s = null; }
            if (s != null) s_icons[prefab] = s;
            return s;
        }

        /// <summary>0.121.0: an item's own data from the game (for its tooltip and description), by prefab name, or null.</summary>
        public static ItemDrop.ItemData ItemData(string prefab)
        {
            try
            {
                GameObject go = ObjectDB.instance != null && !string.IsNullOrEmpty(prefab) ? ObjectDB.instance.GetItemPrefab(prefab) : null;
                ItemDrop drop = go != null ? go.GetComponent<ItemDrop>() : null;
                return drop != null ? drop.m_itemData : null;
            }
            catch { return null; }
        }

        /// <summary>0.121.0: the first sentence of an item's description, as the game words it.</summary>
        public static string ItemBlurb(ItemDrop.ItemData it)
        {
            if (it == null) return "";
            string d = "";
            try { d = Localization.instance.Localize(it.m_shared.m_description) ?? ""; } catch { }
            int dot = d.IndexOf(". ", StringComparison.Ordinal);
            return dot > 0 ? d.Substring(0, dot + 1) : d;
        }

        /// <summary>0.121.0: Shift is held (for "all" on a plus button). Read through the game's ZInput.GetKey, found by
        /// reflection so a change to its signature costs the shortcut, not the build.</summary>
        public static bool Shift => Key(KeyCode.LeftShift) || Key(KeyCode.RightShift);

        private static System.Reflection.MethodInfo s_getKey;
        private static bool s_getKeyLooked;

        private static bool Key(KeyCode k)
        {
            try
            {
                if (!s_getKeyLooked)
                {
                    s_getKeyLooked = true;
                    foreach (System.Reflection.MethodInfo m in typeof(ZInput).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                    {
                        System.Reflection.ParameterInfo[] ps = m.GetParameters();
                        if (m.Name == "GetKey" && ps.Length >= 1 && ps[0].ParameterType == typeof(KeyCode) && m.ReturnType == typeof(bool)) { s_getKey = m; break; }
                    }
                }
                if (s_getKey == null) return false;
                System.Reflection.ParameterInfo[] p = s_getKey.GetParameters();
                object[] args = new object[p.Length];
                args[0] = k;
                for (int i = 1; i < p.Length; i++) args[i] = p[i].HasDefaultValue ? p[i].DefaultValue : (p[i].ParameterType.IsValueType ? Activator.CreateInstance(p[i].ParameterType) : null);
                return (bool)s_getKey.Invoke(null, args);
            }
            catch { return false; }
        }

        /// <summary>An item's name as the game shows it, by prefab name.</summary>
        public static string ItemName(string prefab)
        {
            try
            {
                GameObject go = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefab) : null;
                ItemDrop drop = go != null ? go.GetComponent<ItemDrop>() : null;
                if (drop != null) return Localization.instance.Localize(drop.m_itemData.m_shared.m_name);
            }
            catch { }
            return prefab;
        }

        // ---------- windows and boxes ----------

        /// <summary>A window in the middle of the screen: the game's wood panel, or a dark box if that isn't there.</summary>
        public static GameObject Window(string name, float w, float h)
        {
            Transform root = Root;
            if (root == null) return null;
            GameObject go = WoodPanel(root, name, 0f, 0f, w, h, false); // 0.117.0: dragged by our own mover, which keeps the place
            GameUi.DressPanel(go); // 0.121.0: drawn like the game's chest and crafting windows
            Front(go);
            PanelMover.Attach(go, name, true);
            return go;
        }

        /// <summary>A wood panel with its centre at x, y from the parent's centre.</summary>
        public static GameObject WoodPanel(Transform parent, string name, float x, float y, float w, float h, bool draggable)
        {
            GameObject go = null;
            try
            {
                go = GUIManager.Instance.CreateWoodpanel(parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), w, h, draggable);
            }
            catch (Exception e) { VLog.Once("ui-wood", "No wood panel from Jötunn, using a plain box: " + e.Message); }
            if (go == null)
            {
                go = Box(parent, new Color(0.12f, 0.09f, 0.07f, 0.96f));
                PlaceCentered(go, x, y, w, h);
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
            img.raycastTarget = false;
            return go;
        }

        /// <summary>A box drawn with one of the game's sprites (sliced), tinted; a plain box when the sprite is missing.</summary>
        public static Image SpriteBox(Transform parent, string sprite, Color tint, Color fallback)
        {
            GameObject go = Box(parent, fallback);
            Image img = go.GetComponent<Image>();
            Sprite s = GameSprite(sprite);
            if (s != null)
            {
                img.sprite = s;
                img.type = s.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                img.color = tint;
            }
            return img;
        }

        /// <summary>A darker inset, like the boxes inside the game's crafting and chest windows.</summary>
        public static Image Inset(Transform parent, float x, float y, float w, float h, float alpha = 0.45f)
        {
            // 0.124.4: the inventory slot's own picture and dark tint, as the store's list and coin boxes are drawn.
            Image img = Box(parent, new Color(0f, 0f, 0f, alpha)).GetComponent<Image>();
            Sprite s = GameUi.SlotSprite;
            if (s != null)
            {
                Color c = GameUi.SlotTint;
                img.sprite = s;
                img.type = s.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                img.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(Mathf.Max(c.a, alpha + 0.1f)));
            }
            else
            {
                Sprite tf = GameSprite("text_field");
                if (tf != null) { img.sprite = tf; img.type = Image.Type.Sliced; img.color = new Color(0f, 0f, 0f, alpha + 0.15f); }
            }
            img.gameObject.name = "inset";
            Place(img.gameObject, x, y, w, h);
            return img;
        }

        /// <summary>The game's braided divider line, or a thin orange line.</summary>
        public static void Divider(Transform parent, float x, float y, float w)
        {
            Sprite s = GameSprite("BraidLineHorisontalMedium");
            GameObject go = Box(parent, new Color(Orange.r, Orange.g, Orange.b, 0.35f));
            go.name = "divider";
            if (s != null)
            {
                Image img = go.GetComponent<Image>();
                img.sprite = s;
                img.type = Image.Type.Simple;
                img.color = Color.white;
                Place(go, x, y - 5f, w, 12f);
            }
            else Place(go, x, y, w, 2f);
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

        /// <summary>Makes a piece fill its parent, less a margin.</summary>
        public static RectTransform Fill(GameObject go, float margin = 0f)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(margin, margin);
            rt.offsetMax = new Vector2(-margin, -margin);
            return rt;
        }

        // ---------- text ----------

        public static Text Label(Transform parent, string s, float x, float y, float w, float h, int size = SizeBody,
            TextAnchor anchor = TextAnchor.UpperLeft)
        {
            var go = new GameObject("label", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place(go, x, y, w, h);
            return Setup(go, s, size, anchor);
        }

        /// <summary>
        /// 0.121.0: a window's name, as the game writes its window names: orange, in its Norse capitals.
        /// 0.124.2: centred across the window, larger, as the game's STORE and character panels have it (center false
        /// keeps it at x, w, for a window with something beside its name).
        /// </summary>
        public static Text Title(Transform parent, string s, float x, float y, float w, bool center = true)
        {
            float pw = 0f;
            RectTransform prt = parent as RectTransform;
            if (center && prt != null) pw = prt.sizeDelta.x > 1f ? prt.sizeDelta.x : prt.rect.width;
            Text t = pw > 1f ? Label(parent, s, 0f, y, pw, 42f, SizeTitle + 6, TextAnchor.MiddleCenter)
                             : Label(parent, s, x, y, w, 42f, SizeTitle + 6, TextAnchor.MiddleLeft);
            t.font = TitleFont;
            t.color = Orange;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        /// <summary>An orange heading, as the game's windows use.</summary>
        public static Text Heading(Transform parent, string s, float x, float y, float w, int size = SizeHeading)
        {
            Text t = Label(parent, s, x, y, w, size + 10f, size);
            t.color = Orange;
            return t;
        }

        public static Text Setup(GameObject go, string s, int size, TextAnchor anchor)
        {
            Text t = go.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = Beige;
            t.supportRichText = true;
            t.lineSpacing = 1.05f;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            t.text = s ?? "";
            // A thin dark edge, as the game's own text has, so it reads on the wood.
            Outline o = go.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            o.effectDistance = new Vector2(1f, -1f);
            return t;
        }

        // ---------- buttons ----------

        public static Button Btn(Transform parent, string s, float x, float y, float w, float h, Action onClick, int size = SizeButton)
        {
            GameObject go = Box(parent, ButtonColor);
            go.name = "button";
            Place(go, x, y, w, h);
            return MakeButton(go, s, size, onClick);
        }

        /// <summary>Turns a box into a button in the game's style: the button sprite, with its highlight and pressed looks.</summary>
        public static Button MakeButton(GameObject go, string s, int size, Action onClick)
        {
            Image img = go.GetComponent<Image>();
            img.raycastTarget = true;
            Button b = go.AddComponent<Button>();
            b.targetGraphic = img;
            Sprite normal = GameSprite("button");
            if (GameButtonLook(b, img)) { }  // 0.124.2: the game's own Buy button, as Haldor's store draws it
            else if (normal != null)
            {
                img.sprite = normal;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
                b.transition = Selectable.Transition.SpriteSwap;
                SpriteState st = b.spriteState;
                st.highlightedSprite = GameSprite("button_highlight") ?? normal;
                st.selectedSprite = normal;
                st.pressedSprite = GameSprite("button_pressed") ?? normal;
                st.disabledSprite = GameSprite("button_disabled") ?? normal;
                b.spriteState = st;
            }
            else
            {
                ColorBlock cb = b.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.35f, 1.25f, 1.1f, 1f);
                cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
                b.colors = cb;
            }
            Navigation nav = b.navigation;
            nav.mode = Navigation.Mode.None;    // so the arrow keys and gamepad don't wander over the panel
            b.navigation = nav;
            if (onClick != null)
                b.onClick.AddListener(() =>
                {
                    try { onClick(); }
                    catch (Exception e) { Plugin.Log.LogWarning("Villagers: a button failed: " + e); }
                });
            var tgo = new GameObject("text", typeof(RectTransform));
            tgo.transform.SetParent(go.transform, false);
            Fill(tgo, 4f);
            Text t = Setup(tgo, s, size, TextAnchor.MiddleCenter);
            t.color = s_buttonText ?? ButtonTextColor;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Max(10, size - 4);
            t.resizeTextMaxSize = size;
            return b;
        }

        public static readonly Color ButtonTextColor = new Color(1f, 0.93f, 0.80f, 1f);
        private static Color? s_buttonText;

        /// <summary>0.124.2: draws a button as the game's store draws its Buy button (sprite, states and text colour).</summary>
        private static bool GameButtonLook(Button b, Image img)
        {
            Button game = GameUi.StoreButton;
            Image gi = game != null ? game.targetGraphic as Image ?? game.GetComponent<Image>() : null;
            if (gi == null || gi.sprite == null) return false;
            img.sprite = gi.sprite;
            img.type = gi.type;
            img.color = gi.color;
            img.pixelsPerUnitMultiplier = gi.pixelsPerUnitMultiplier;
            b.transition = game.transition;
            b.spriteState = game.spriteState;
            b.colors = game.colors;
            if (s_buttonText == null)
            {
                Component tmp = GameUi.TmpNamed(game.transform, "Text") ?? GameUi.TmpNamed(game.transform, "");
                s_buttonText = GameUi.TmpColor(tmp, ButtonTextColor);
            }
            return true;
        }

        /// <summary>The text on a button made here.</summary>
        public static Text ButtonText(Button b) => b != null ? b.GetComponentInChildren<Text>() : null;

        /// <summary>A tab in the game's style: the tab sprites, with the open tab drawn selected and its text orange.</summary>
        public static Button Tab(Transform parent, string s, float x, float y, float w, float h, Action onClick)
        {
            Button b = Btn(parent, s, x, y, w, h, onClick, SizeButton + 1);
            if (SlotLook(b)) return b; // 0.124.4: drawn like the inventory's slots
            Sprite tab = GameSprite("button_tab");
            if (tab != null)
            {
                Image img = b.GetComponent<Image>();
                img.sprite = tab;
                img.type = tab.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                SpriteState st = b.spriteState;
                st.highlightedSprite = GameSprite("button_tab_hover") ?? tab;
                st.selectedSprite = tab;
                st.pressedSprite = GameSprite("button_tab_selected") ?? tab;
                st.disabledSprite = tab;
                b.spriteState = st;
                b.transition = Selectable.Transition.SpriteSwap;
            }
            return b;
        }

        /// <summary>0.124.4: marks a text tab drawn as a dark inventory slot; the open one gets the slot's gold frame.</summary>
        internal class SlotTabTag : MonoBehaviour { public Image Frame; }

        /// <summary>0.124.4: a tab drawn as the inventory draws its slots: the slot picture with its dark tint, lighter
        /// under the mouse, and the gold selection frame round the open one.</summary>
        private static bool SlotLook(Button b)
        {
            Sprite s = GameUi.SlotSprite;
            if (s == null) return false;
            Image img = b.GetComponent<Image>();
            img.sprite = s;
            img.type = s.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 1f;
            Color n = GameUi.SlotTint;
            // the dark painted on, as on our slots (GameSlot), and lifted under the mouse; the game's real slot colour
            // once it's known (GameUi.LiveSlot)
            img.color = GameUi.LiveSlot ?? n;
            b.transition = Selectable.Transition.None;
            OnHover(b.gameObject, () => img.color = Lift(GameUi.LiveSlot ?? n), () => img.color = GameUi.LiveSlot ?? n);
            GameUi.SlotTabs.Add(img);
            var tag = b.gameObject.AddComponent<SlotTabTag>();
            // 0.124.4: the open one shows the game's equipped look, not the gold selection frame (a hard white box)
            GameObject eq = GameUi.EquippedLayer(b.transform);
            if (eq != null) tag.Frame = eq.GetComponent<Image>();
            Text t = ButtonText(b);
            if (t != null) t.color = ButtonTextColor;
            return true;
        }

        private static Color Lift(Color c) => new Color(Mathf.Min(1f, c.r * 1.6f + 0.08f), Mathf.Min(1f, c.g * 1.55f + 0.07f), Mathf.Min(1f, c.b * 1.4f + 0.05f), Mathf.Min(1f, c.a + 0.1f));

        /// <summary>0.94.0: a small icon at the left of a button or tab, its label moved over to make room.</summary>
        public static Image ButtonIcon(Button b, Sprite s, float size = 24f)
        {
            if (b == null || s == null) return null;
            RectTransform br = b.GetComponent<RectTransform>();
            float h = br.rect.height > 1f ? br.rect.height : br.sizeDelta.y;
            Image img = Icon(b.transform, s, 8f, Mathf.Max(0f, (h - size) / 2f), size);
            img.raycastTarget = false;
            Text t = b.GetComponentInChildren<Text>(true);
            if (t != null)
            {
                RectTransform tr = t.GetComponent<RectTransform>();
                tr.offsetMin = new Vector2(tr.offsetMin.x + size + 6f, tr.offsetMin.y);
            }
            return img;
        }

        /// <summary>0.120.0: greys a button (still clickable, so it can say why) for something the settlement's tier hasn't opened.</summary>
        public static void Greyed(Component c, bool grey)
        {
            if (c == null) return;
            CanvasGroup g = c.GetComponent<CanvasGroup>();
            if (g == null) { if (!grey) return; g = c.gameObject.AddComponent<CanvasGroup>(); }
            g.alpha = grey ? 0.4f : 1f;
        }

        /// <summary>0.109.0: a hover label on a button or any other part that takes the mouse; returns it so its text
        /// can be changed later. A second call on the same part changes the text.</summary>
        public static HoverHint Hint(Component c, string text)
        {
            if (c == null) return null;
            HoverHint h = c.GetComponent<HoverHint>();
            if (h == null) h = c.gameObject.AddComponent<HoverHint>();
            h.Text = text ?? "";
            return h;
        }

        /// <summary>0.120.1: a hover label on a piece of text (a heading or a short note), which then takes the mouse.</summary>
        public static HoverHint Tip(Text t, string text)
        {
            if (t == null) return null;
            t.raycastTarget = true;
            return Hint(t, text);
        }

        /// <summary>
        /// 0.110.0: a tab that shows only a game icon, its name on hover; the name shows on the tab itself when the icon
        /// is missing. 0.124.2: drawn as one of the game's item slots (as its equipment slots are), the chosen one gold.
        /// </summary>
        public static Button IconTab(Transform parent, Sprite icon, string name, float x, float y, float w, float h, Action onClick, string hint = null)
        {
            var ib = new IconButton(parent, icon, name, x, y, w, h, onClick, hint ?? name, SizeSmall);
            return ib.B;
        }

        /// <summary>0.110.0: a plain button that shows only a game icon, with its name on hover (or as text when the
        /// icon is missing).</summary>
        public static Button IconBtn(Transform parent, string iconSpec, string name, float x, float y, float w, float h, Action onClick, string hint = null, int size = SizeSmall)
        {
            var ib = new IconButton(parent, VillagerIcons.Find(iconSpec), name, x, y, w, h, onClick, hint ?? name, size);
            return ib.B;
        }

        /// <summary>
        /// 0.109.0: a button that shows a game icon, or its short name when the icon is missing, with a hover label
        /// saying what it does. Set changes the icon and name later without making anything.
        /// 0.124.2: a game item slot, square, centred in the w by h it's given (no raised tab any more).
        /// </summary>
        public class IconButton
        {
            public Button B;
            public Image Icon;
            public Text Text;
            public HoverHint Hint;
            public GameSlot Slot;
            private string m_fallback;

            public IconButton(Transform parent, Sprite icon, string fallback, float x, float y, float w, float h, Action onClick, string hint, int size)
            {
                float s = Mathf.Min(w, h);
                Slot = GameSlot.Make(parent, x + (w - s) / 2f, y + (h - s) / 2f, s);
                B = Slot.AsButton(onClick);
                Slot.Go.AddComponent<SlotTag>().Slot = Slot;
                Icon = Slot.Icon;
                if (Icon != null) Icon.raycastTarget = false;
                // The name, when there's no icon: across the slot, in its own units (the slot may be scaled).
                float scale = Slot.Rt.localScale.x > 0.01f ? Slot.Rt.localScale.x : 1f;
                var tgo = new GameObject("text", typeof(RectTransform));
                tgo.transform.SetParent(Slot.Go.transform, false);
                Fill(tgo, 3f / scale);
                Text = Setup(tgo, "", Mathf.RoundToInt(size / scale), TextAnchor.MiddleCenter);
                Text.color = s_buttonText ?? ButtonTextColor;
                Text.resizeTextForBestFit = true;
                Text.resizeTextMinSize = Mathf.RoundToInt(9f / scale);
                Text.resizeTextMaxSize = Mathf.RoundToInt(size / scale);
                Hint = UiKit.Hint(Slot.Frame, hint);
                Set(icon, fallback);
            }

            public void Set(Sprite icon, string fallback)
            {
                if (Icon != null)
                {
                    if (Icon.sprite != icon) Icon.sprite = icon;
                    bool on = icon != null;
                    if (Icon.gameObject.activeSelf != on) Icon.gameObject.SetActive(on);
                }
                string t = icon != null ? "" : fallback ?? "";
                if (m_fallback != t) { m_fallback = t; if (Text != null) Text.text = t; }
            }

            /// <summary>Greys the icon (for an empty job slot and the like); the button still works.</summary>
            public void Dim(bool dim) { if (Icon != null) Icon.color = dim ? new Color(1f, 1f, 1f, 0.45f) : Color.white; }
        }

        /// <summary>0.124.2: marks a button that is a game slot, so SetTabSelected lights it the slot's way.</summary>
        internal class SlotTag : MonoBehaviour { public GameSlot Slot; }

        /// <summary>0.124.2: marks a tab that is a bare icon (GlyphTab).</summary>
        internal class GlyphTag : MonoBehaviour { public Image Icon; public Image Mark; }

        /// <summary>
        /// 0.124.2: a tab that is a bare game icon, no box, as the character panel's top bar is drawn: the open tab in
        /// full colour with a gold mark under it, the others dimmed. Its name on hover.
        /// </summary>
        public static Button GlyphTab(Transform parent, Sprite icon, string name, float x, float y, float size, Action onClick, string hint = null)
        {
            GameObject go = Box(parent, new Color(0f, 0f, 0f, 0f));
            go.name = "glyph tab";
            Place(go, x, y, size, size);
            Image catcher = go.GetComponent<Image>();
            catcher.raycastTarget = true;
            Button b = go.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            Navigation nav = b.navigation;
            nav.mode = Navigation.Mode.None;
            b.navigation = nav;
            if (onClick != null)
                b.onClick.AddListener(() =>
                {
                    try { onClick(); }
                    catch (Exception e) { Plugin.Log.LogWarning("Villagers: a tab failed: " + e); }
                });
            var tag = go.AddComponent<GlyphTag>();
            tag.Icon = Icon(go.transform, icon, 4f, 2f, size - 8f);
            tag.Icon.raycastTarget = false;
            if (icon == null)
            {
                Text t = Label(go.transform, name, 0f, 0f, size, size, SizeSmall, TextAnchor.MiddleCenter);
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = 9;
                t.resizeTextMaxSize = SizeSmall;
            }
            GameObject mark = Box(go.transform, Orange);
            mark.name = "mark";
            Place(mark, size * 0.2f, size + 2f, size * 0.6f, 3f);
            tag.Mark = mark.GetComponent<Image>();
            Sprite line = GameSprite("BraidLineHorisontalMedium");
            if (line != null) { tag.Mark.sprite = line; tag.Mark.color = Color.white; Place(mark, 0f, size - 2f, size, 10f); }
            mark.SetActive(false);
            OnHover(go, () => { if (!mark.activeSelf && tag.Icon != null) tag.Icon.color = new Color(1f, 1f, 1f, 0.85f); },
                        () => { if (!mark.activeSelf && tag.Icon != null) tag.Icon.color = GlyphOff; });
            if (tag.Icon != null) tag.Icon.color = GlyphOff;
            Hint(catcher, hint ?? name);
            return b;
        }

        private static readonly Color GlyphOff = new Color(0.72f, 0.68f, 0.62f, 0.8f); // 0.124.3: brighter (was hard to see)

        public static void SetTabSelected(Button b, bool on)
        {
            if (b == null) return;
            SlotTag st = b.GetComponent<SlotTag>();
            if (st != null && st.Slot != null) { st.Slot.Select(on); return; }
            SlotTabTag stt = b.GetComponent<SlotTabTag>();
            if (stt != null)
            {
                if (stt.Frame == null && on) { GameObject eq = GameUi.EquippedLayer(b.transform); if (eq != null) stt.Frame = eq.GetComponent<Image>(); }
                if (stt.Frame != null && stt.Frame.gameObject.activeSelf != on) stt.Frame.gameObject.SetActive(on);
                Text tt = ButtonText(b);
                if (tt != null) tt.color = on ? Orange : ButtonTextColor;
                return;
            }
            GlyphTag gt = b.GetComponent<GlyphTag>();
            if (gt != null)
            {
                if (gt.Icon != null) gt.Icon.color = on ? Color.white : GlyphOff;
                if (gt.Mark != null && gt.Mark.gameObject.activeSelf != on) gt.Mark.gameObject.SetActive(on);
                return;
            }
            Image img = b.GetComponent<Image>();
            Sprite sel = GameSprite("button_tab_selected");
            Sprite tab = GameSprite("button_tab");
            if (sel != null && tab != null) img.sprite = on ? sel : tab;
            else img.color = on ? ButtonHot : ButtonColor;
            Text t = ButtonText(b);
            if (t != null) t.color = on ? Orange : ButtonTextColor;
        }

        /// <summary>
        /// 0.114.0: an on/off switch: a small tab that reads On (drawn selected) or Off, with its label beside it. Click
        /// calls onClick; the caller sets the look with SetSwitch once the change is made.
        /// </summary>
        public static Button Switch(Transform parent, string label, float x, float y, float w, Action onClick, string hint = null)
        {
            Button b = Tab(parent, "On", x, y, 54f, 28f, onClick);
            Label(parent, label, x + 62f, y + 4f, w - 62f, 24f, SizeSmall);
            if (hint != null) Hint(b, hint);
            return b;
        }

        public static void SetSwitch(Button b, bool on)
        {
            if (b == null) return;
            SetTabSelected(b, on);
            Text t = ButtonText(b);
            if (t != null && t.text != (on ? "On" : "Off")) t.text = on ? "On" : "Off";
        }

        /// <summary>
        /// 0.114.0: a slider in the game's colours: a dark trough, an orange fill and a handle. Placed like the rest (x, y
        /// from the parent's top left). onChange gets each new value while it's dragged; set the value from code with
        /// SetValueWithoutNotify so that doesn't call it.
        /// </summary>
        public static Slider MakeSlider(Transform parent, float x, float y, float w, float h, float min, float max, float value,
            bool whole, Action<float> onChange)
        {
            var go = new GameObject("slider", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place(go, x, y, w, h);

            Image track = Inset(go.transform, 0f, h / 2f - 4f, w, 8f, 0.6f);
            track.raycastTarget = true; // a click on the trough moves the handle there

            var area = new GameObject("fill area", typeof(RectTransform));
            area.transform.SetParent(go.transform, false);
            RectTransform ar = area.GetComponent<RectTransform>();
            ar.anchorMin = new Vector2(0f, 0.5f);
            ar.anchorMax = new Vector2(1f, 0.5f);
            ar.offsetMin = new Vector2(0f, -3f);
            ar.offsetMax = new Vector2(0f, 3f);
            GameObject fill = Box(area.transform, new Color(Orange.r, Orange.g, Orange.b, 0.75f));
            fill.name = "fill";
            RectTransform fr = fill.GetComponent<RectTransform>();
            fr.anchorMin = Vector2.zero;
            fr.anchorMax = new Vector2(0f, 1f);
            fr.offsetMin = fr.offsetMax = Vector2.zero;

            var handleArea = new GameObject("handle area", typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            RectTransform hr = handleArea.GetComponent<RectTransform>();
            hr.anchorMin = Vector2.zero;
            hr.anchorMax = Vector2.one;
            hr.offsetMin = new Vector2(h * 0.3f, 0f);
            hr.offsetMax = new Vector2(-h * 0.3f, 0f);
            GameObject handle = Box(handleArea.transform, Beige);
            handle.name = "handle";
            Image hi = handle.GetComponent<Image>();
            Sprite knob = GameSprite("button");
            if (knob != null) { hi.sprite = knob; hi.type = Image.Type.Sliced; hi.color = Color.white; }
            hi.raycastTarget = true;
            RectTransform hrt = handle.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 0f);
            hrt.anchorMax = new Vector2(0f, 1f);
            hrt.sizeDelta = new Vector2(h * 0.6f, 0f);

            Slider sl = go.AddComponent<Slider>();
            sl.fillRect = fr;
            sl.handleRect = hrt;
            sl.targetGraphic = hi;
            sl.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            sl.minValue = min;
            sl.maxValue = max;
            sl.wholeNumbers = whole;
            sl.value = Mathf.Clamp(value, min, max);
            Navigation nav = sl.navigation;
            nav.mode = Navigation.Mode.None;
            sl.navigation = nav;
            if (onChange != null)
                sl.onValueChanged.AddListener(v =>
                {
                    try { onChange(v); }
                    catch (Exception e) { Plugin.Log.LogWarning("Villagers: a slider failed: " + e); }
                });
            return sl;
        }

        // ---------- icons and bars ----------

        public static Image Icon(Transform parent, Sprite s, float x, float y, float size)
        {
            GameObject go = Box(parent, Color.white);
            go.name = "icon";
            Image img = go.GetComponent<Image>();
            img.sprite = s;
            img.preserveAspect = true;
            Place(go, x, y, size, size);
            go.SetActive(s != null);
            return img;
        }

        /// <summary>A bar like the game's health and stamina bars: a dark trough and a coloured fill.</summary>
        public class Bar
        {
            public GameObject Root;
            private readonly RectTransform m_fill;
            private readonly Image m_fillImage;

            public Bar(Transform parent, float x, float y, float w, float h, Color c)
            {
                Root = Box(parent, new Color(0f, 0f, 0f, 0.6f));
                Root.name = "bar";
                Place(Root, x, y, w, h);
                GameObject fill = Box(Root.transform, c);
                fill.name = "fill";
                m_fillImage = fill.GetComponent<Image>();
                Sprite grad = GameSprite("bar_gradient");
                if (grad != null) { m_fillImage.sprite = grad; m_fillImage.type = Image.Type.Simple; }
                m_fill = (RectTransform)fill.transform;
                m_fill.anchorMin = new Vector2(0f, 0f);
                m_fill.anchorMax = new Vector2(1f, 1f);
                m_fill.pivot = new Vector2(0f, 0.5f);
                m_fill.offsetMin = new Vector2(1f, 1f);
                m_fill.offsetMax = new Vector2(-1f, -1f);
                Set(1f, c);
            }

            public void Set(float frac, Color c)
            {
                frac = Mathf.Clamp01(float.IsNaN(frac) ? 0f : frac);
                m_fill.anchorMax = new Vector2(frac, 1f);
                m_fill.offsetMax = new Vector2(frac > 0f ? -1f : 0f, -1f);
                m_fillImage.color = c;
            }

            public void Show(bool on) { if (Root.activeSelf != on) Root.SetActive(on); }
        }

        /// <summary>The game's health red, brighter as it gets low.</summary>
        public static Color HealthColor(float frac) => frac > 0.6f ? new Color(0.78f, 0.16f, 0.12f) : frac > 0.3f ? new Color(0.88f, 0.40f, 0.10f) : new Color(1f, 0.15f, 0.10f);

        public static readonly Color StaminaColor = new Color(0.95f, 0.78f, 0.18f);
        public static readonly Color EitrColor = new Color(0.55f, 0.35f, 0.95f);

        // ---------- scrolling lists ----------

        /// <summary>A scrolling area at x, y (top left, y down), w by h, with the game's scrollbar. Returns the content to fill.</summary>
        public static RectTransform ScrollArea(Transform parent, float x, float y, float w, float h, out ScrollRect scroll)
        {
            var go = new GameObject("scroll", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Place(go, x, y, w, h);
            scroll = go.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 35f;
            scroll.inertia = false;

            const float barW = 12f;
            var vp = new GameObject("viewport", typeof(RectTransform));
            vp.transform.SetParent(go.transform, false);
            RectTransform vprt = (RectTransform)vp.transform;
            vprt.anchorMin = Vector2.zero;
            vprt.anchorMax = Vector2.one;
            vprt.pivot = new Vector2(0f, 1f);
            vprt.offsetMin = Vector2.zero;
            vprt.offsetMax = new Vector2(-(barW + 6f), 0f);
            vp.AddComponent<RectMask2D>();
            Image catcher = vp.AddComponent<Image>();      // lets the mouse wheel scroll over gaps between rows
            catcher.color = new Color(0f, 0f, 0f, 0f);
            catcher.raycastTarget = true;

            var content = new GameObject("content", typeof(RectTransform));
            content.transform.SetParent(vp.transform, false);
            RectTransform crt = (RectTransform)content.transform;
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0f, 1f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = new Vector2(0f, h);

            GameObject sbGo = Box(go.transform, new Color(0f, 0f, 0f, 0.4f));
            sbGo.name = "scrollbar";
            RectTransform sbrt = (RectTransform)sbGo.transform;
            sbrt.anchorMin = new Vector2(1f, 0f);
            sbrt.anchorMax = new Vector2(1f, 1f);
            sbrt.pivot = new Vector2(1f, 0.5f);
            sbrt.sizeDelta = new Vector2(barW, 0f);
            sbrt.anchoredPosition = Vector2.zero;
            sbGo.GetComponent<Image>().raycastTarget = true;
            Scrollbar sb = sbGo.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            var area = new GameObject("sliding area", typeof(RectTransform));
            area.transform.SetParent(sbGo.transform, false);
            Fill(area, 1f);
            GameObject handle = Box(area.transform, new Color(Orange.r * 0.8f, Orange.g * 0.8f, Orange.b * 0.8f, 0.9f));
            handle.name = "handle";
            handle.GetComponent<Image>().raycastTarget = true;
            Fill(handle);
            sb.handleRect = (RectTransform)handle.transform;
            sb.targetGraphic = handle.GetComponent<Image>();
            Navigation nav = sb.navigation;
            nav.mode = Navigation.Mode.None;
            sb.navigation = nav;

            scroll.viewport = vprt;
            scroll.content = crt;
            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            try { GUIManager.Instance.ApplyScrollRectStyle(scroll); }
            catch (Exception e) { VLog.Once("ui-scroll", "No game scrollbar style from Jötunn, using a plain one: " + e.Message); }
            return crt;
        }

        public static void SetContentHeight(RectTransform content, float h)
        {
            if (content != null) content.sizeDelta = new Vector2(content.sizeDelta.x, Mathf.Max(1f, h));
        }

        /// <summary>A block of text that scrolls when it runs long. Set it with SetScrollText so the scroll length follows.</summary>
        public static Text ScrollText(Transform parent, float x, float y, float w, float h, int size = SizeBody)
        {
            RectTransform content = ScrollArea(parent, x, y, w, h, out _);
            var go = new GameObject("text", typeof(RectTransform));
            go.transform.SetParent(content, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(4f, -2f);
            rt.sizeDelta = new Vector2(-8f, h);
            Text t = Setup(go, "", size, TextAnchor.UpperLeft);
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static void SetScrollText(Text t, string s)
        {
            if (t == null) return;
            s = s ?? "";
            if (t.text != s) t.text = s;
            float hgt = t.preferredHeight + 8f;
            RectTransform rt = t.rectTransform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, hgt);
            SetContentHeight(rt.parent as RectTransform, hgt + 4f);
        }

        // ---------- input ----------

        /// <summary>
        /// Runs enter and exit when the mouse goes over and off a piece. 0.124.2: through a small relay of our own, not
        /// an EventTrigger, which also took the mouse wheel and stopped lists scrolling under the mouse.
        /// </summary>
        public static void OnHover(GameObject go, Action enter, Action exit)
        {
            PointerRelay r = go.GetComponent<PointerRelay>() ?? go.AddComponent<PointerRelay>();
            r.Enter += enter;
            r.Exit += exit;
        }

        /// <summary>0.124.2: runs click(button) when the piece is clicked, any mouse button (the wheel still scrolls the list under it).</summary>
        public static void Click(GameObject go, Action<PointerEventData.InputButton> click)
        {
            PointerRelay r = go.GetComponent<PointerRelay>() ?? go.AddComponent<PointerRelay>();
            r.Clicked += click;
            Graphic g = go.GetComponent<Graphic>();
            if (g != null) g.raycastTarget = true;
        }

        internal class PointerRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
        {
            public event Action Enter, Exit;
            public event Action<PointerEventData.InputButton> Clicked;

            public void OnPointerEnter(PointerEventData e) { try { Enter?.Invoke(); } catch { } }
            public void OnPointerExit(PointerEventData e) { try { Exit?.Invoke(); } catch { } }

            public void OnPointerClick(PointerEventData e)
            {
                try { Clicked?.Invoke(e.button); }
                catch (Exception ex) { VLog.Once("ui-click", "A click failed: " + ex.Message); }
            }
        }

        private static int s_blocks;

        /// <summary>Shows the mouse and stops the player and camera from moving while a screen is open. Counted, so two screens can share it.</summary>
        // 0.126.0: Jötunn counts block requests (each true adds one, each false takes one away), so we hold exactly
        // one request while any window of ours is open. Before, a second window (the Looks window over a villager's
        // panel) sent true again on closing the first, and the count never got back to 0: the game kept ignoring input.
        private static bool s_held;

        /// <summary>On leaving or loading a world: nothing of ours holds a block any more (Jötunn starts its count again too).</summary>
        internal static void ResetBlocks() { s_blocks = 0; s_held = false; }

        public static void Block(bool on)
        {
            s_blocks = Mathf.Max(0, s_blocks + (on ? 1 : -1));
            bool want = s_blocks > 0;
            if (want == s_held) return;
            try { GUIManager.BlockInput(want); s_held = want; }
            catch (Exception e) { VLog.Once("ui-block", "Couldn't block game input for a screen: " + e.Message); }
        }

        public static string Col(string hex, string s) => $"<color={hex}>{s}</color>";

        // ---------- the wheel's ring ----------

        private static readonly Dictionary<int, Sprite> s_rings = new Dictionary<int, Sprite>();

        /// <summary>
        /// A white ring made once here (the game has no ring sprite): outer edge at the sprite's edge, inner edge at
        /// inner (0 to 1 of the radius; 0 makes a disc). Soft edges, so it reads cleanly at any size. Tint it with Image.color.
        /// </summary>
        public static Sprite Ring(float inner)
        {
            int key = Mathf.RoundToInt(inner * 1000f);
            if (s_rings.TryGetValue(key, out Sprite s) && s != null) return s;
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            float r = size / 2f, rIn = inner * r, edge = 1.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - r, dy = y + 0.5f - r;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((r - 1f - d) / edge);
                    if (rIn > 0f) a *= Mathf.Clamp01((d - rIn) / edge);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            s.name = "vlg_ring_" + key;
            s_rings[key] = s;
            return s;
        }
    }
}
