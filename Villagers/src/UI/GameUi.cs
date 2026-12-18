using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.121.0: pieces borrowed from the game's own screens, so our windows look like them: the item tooltip box, the
    /// item slot and the panels' background art. Each is found the first time it's wanted and kept. When one can't be
    /// found (a game update renamed it, or a UI mod replaced it) the caller gets null and draws its own, as before; the
    /// log says so once.
    /// 0.124.2: the art now comes from the player's own inventory panel (dark and see-through, as the game draws it)
    /// and, for the trader, from Haldor's store panel; the store's list row and Buy button are borrowed too. Once a
    /// game, the parts found are written to the log (Dump), so a look that's off on someone's screen can be read there.
    /// The game's text pieces are TextMeshPro, which this mod doesn't reference, so they're set by reflection.
    /// </summary>
    internal static class GameUi
    {
        private static GameObject s_tooltip, s_slot;
        private static Image s_panel, s_store;
        private static bool s_triedTooltip, s_triedSlot, s_triedPanel, s_triedStore, s_dumped;

        private static InventoryGrid Grid()
        {
            InventoryGui gui = InventoryGui.instance;
            if (gui == null) return null;
            if (gui.m_playerGrid != null && gui.m_playerGrid.m_elementPrefab != null) return gui.m_playerGrid;
            return gui.m_containerGrid;
        }

        /// <summary>The game's tooltip box (the one items show in the inventory), or null.</summary>
        public static GameObject TooltipPrefab
        {
            get
            {
                if (s_tooltip != null) return s_tooltip;
                try
                {
                    InventoryGrid grid = Grid();
                    UITooltip t = grid != null && grid.m_elementPrefab != null ? grid.m_elementPrefab.GetComponent<UITooltip>() : null;
                    if (t != null) s_tooltip = t.m_tooltipPrefab;
                    if (s_tooltip == null && InventoryGui.instance != null)
                        foreach (UITooltip u in InventoryGui.instance.GetComponentsInChildren<UITooltip>(true))
                            if (u != null && u.m_tooltipPrefab != null) { s_tooltip = u.m_tooltipPrefab; break; }
                }
                catch (Exception e) { VLog.Once("game-tooltip", "Couldn't find the game's tooltip, using our own: " + e.Message); }
                if (s_tooltip == null && InventoryGui.instance != null && !s_triedTooltip)
                {
                    s_triedTooltip = true;
                    VLog.Once("game-tooltip-none", "The game's tooltip wasn't found; hover text uses our own box");
                }
                return s_tooltip;
            }
        }

        /// <summary>The game's inventory slot (frame, icon, amount, quality, durability bar), or null.</summary>
        public static GameObject SlotPrefab
        {
            get
            {
                if (s_slot != null) return s_slot;
                try { s_slot = Grid()?.m_elementPrefab; }
                catch (Exception e) { VLog.Once("game-slot", "Couldn't find the game's item slot, using our own: " + e.Message); }
                if (s_slot == null && InventoryGui.instance != null && !s_triedSlot)
                {
                    s_triedSlot = true;
                    VLog.Once("game-slot-none", "The game's item slot wasn't found; item cells use our own");
                }
                return s_slot;
            }
        }

        /// <summary>0.124.2: the step from one inventory slot to the next (the pack grid's), 70 when unknown.</summary>
        public static float SlotStep
        {
            get
            {
                InventoryGui gui = InventoryGui.instance;
                InventoryGrid g = gui != null ? (gui.m_containerGrid ?? gui.m_playerGrid) : null;
                return g != null && g.m_elementSpace > 1f ? g.m_elementSpace : 70f;
            }
        }

        /// <summary>0.124.2: an inventory slot's own size (a little under the step), 64 when unknown.</summary>
        public static float SlotSize
        {
            get
            {
                GameObject p = SlotPrefab;
                RectTransform rt = p != null ? p.GetComponent<RectTransform>() : null;
                float s = rt != null ? (rt.rect.width > 1f ? rt.rect.width : rt.sizeDelta.x) : 0f;
                float step = SlotStep;
                return s > 1f ? Mathf.Min(s, step - 2f) : step - 6f;
            }
        }

        /// <summary>The background of the player's own inventory panel: the art our windows are drawn with. Null when not found.</summary>
        /// <summary>0.124.4: the picture behind every inventory slot (item_background, sliced), for our boxes and tabs.</summary>
        public static Sprite SlotSprite
        {
            get
            {
                Image si = SlotPrefab != null ? SlotPrefab.GetComponent<Image>() : null;
                if (si != null && si.sprite != null) return si.sprite;
                return UiKit.GameSprite("item_background");
            }
        }

        /// <summary>0.124.4: the slot's dark tint (its button's normal colour), as the inventory draws its slots.</summary>
        public static Color SlotTint
        {
            get
            {
                Button b = SlotPrefab != null ? SlotPrefab.GetComponent<Button>() : null;
                if (b != null && b.transition == Selectable.Transition.ColorTint) return b.colors.normalColor;
                return new Color(0.132f, 0.132f, 0.132f, 0.502f);
            }
        }

        /// <summary>
        /// 0.124.4: an empty inventory slot's colour as the game really draws it (picture colour times what its button
        /// tint left on it), read off your own inventory while it's open; null until then. Our slots use it.
        /// </summary>
        public static Color? LiveSlot { get; private set; }

        /// <summary>
        /// 0.124.4: the game's "equipped" layer of an inventory slot (the square behind an equipped item), copied into
        /// a part, filling it, behind its other contents and hidden. Shown for a chosen job, stance, mode or switch.
        /// Null when the game's slot isn't there to copy from.
        /// </summary>
        public static GameObject EquippedLayer(Transform parent)
        {
            if (parent == null) return null;
            Image src = SlotPrefab != null ? SlotPrefab.transform.Find("equiped")?.GetComponent<Image>() : null;
            if (s_eqSprite == null && (src == null || src.sprite == null)) return null;
            var go = new GameObject("equipped", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.raycastTarget = false;
            if (s_eqSprite == null)
            {
                img.sprite = src.sprite;
                img.type = src.type;
                img.color = src.color;
                go.transform.SetAsFirstSibling();
                RectTransform rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            else StyleEq(img);
            s_eqLayers.Add(img);
            go.SetActive(false);
            return go;
        }

        /// <summary>0.124.4: a copy of one of the tabs that stick out of the side of the player's inventory (armor, weight).</summary>
        internal class Jut
        {
            public GameObject Go;
            public TMPro.TMP_Text Text;
            public Image Icon;
            public void Set(string s) { if (Text != null && Text.text != s) Text.text = s; }
        }

        /// <summary>
        /// 0.124.4: copies the player inventory's armor (or weight) tab into a window, sticking out of its right edge just
        /// as the game's sticks out of the player's inventory, the same distance from the top. Null when it isn't there.
        /// </summary>
        public static Jut MakeJut(RectTransform window, bool weight, float extraDown = 0f)
        {
            InventoryGui gui = InventoryGui.instance;
            if (window == null || gui == null || gui.m_player == null) return null;
            TMPro.TMP_Text src = weight ? gui.m_weight : gui.m_armor;
            if (src == null) return null;
            Transform root = src.transform;
            while (root.parent != null && root.parent != gui.m_player) root = root.parent;
            if (root.parent != gui.m_player) return null;
            string path = PathFrom(root, src.transform);

            RectTransform pr = gui.m_player, rr = (RectTransform)root;
            Vector3[] c = new Vector3[4];
            rr.GetWorldCorners(c);
            Vector3 bl = pr.InverseTransformPoint(c[0]), tr = pr.InverseTransformPoint(c[2]);
            var size = new Vector2(tr.x - bl.x, tr.y - bl.y);
            var at = new Vector2(bl.x - pr.rect.xMax, tr.y - pr.rect.yMax - extraDown);

            GameObject go = UnityEngine.Object.Instantiate(root.gameObject, window, false);
            go.name = weight ? "VLG_Weight" : "VLG_Armor";
            go.SetActive(true);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = size;
            rt.anchoredPosition = at;
            rt.localScale = Vector3.one;
            var j = new Jut { Go = go };
            Transform tt = path.Length > 0 ? go.transform.Find(path) : go.transform;
            j.Text = tt != null ? tt.GetComponent<TMPro.TMP_Text>() : null;
            foreach (Image i in go.GetComponentsInChildren<Image>(true))
                if (i.gameObject != go && (j.Text == null || i.gameObject != j.Text.gameObject)) { j.Icon = i; }
            return j;
        }

        /// <summary>
        /// 0.124.4: a button sticking out of a window's side in the style of the inventory's armor tab: its background,
        /// our icon in place of the shield and no number. Index 0 is level with the armor tab, 1 with the weight tab, and
        /// so on down. Null when the tab can't be copied.
        /// </summary>
        public static Jut MakeJutButton(RectTransform window, int index, Sprite icon, Action click)
        {
            float step = JutStep();
            Jut j = MakeJut(window, false, index * (step > 1f ? step : 64f));
            if (j == null) return null;
            j.Go.name = "VLG_JutButton" + index;
            if (j.Text != null) j.Text.gameObject.SetActive(false);
            foreach (Component c in j.Go.GetComponentsInChildren<Component>(true))
                if (c != null && (c.GetType().Name == "UITooltip")) UnityEngine.Object.Destroy(c);
            if (j.Icon != null && icon != null) { j.Icon.sprite = icon; j.Icon.preserveAspect = true; }
            if (j.Icon != null)
            {
                // 0.126.0: the icon fills most of the tab, centred (the armor tab keeps its shield small, beside the number)
                RectTransform it = (RectTransform)j.Icon.transform;
                RectTransform box = (RectTransform)j.Go.transform;
                if (it.parent != box) it.SetParent(box, false);
                float side = Mathf.Min(box.sizeDelta.x, box.sizeDelta.y) * 0.78f;
                it.anchorMin = it.anchorMax = it.pivot = new Vector2(0.5f, 0.5f);
                it.anchoredPosition = Vector2.zero;
                it.sizeDelta = new Vector2(side, side);
                it.localScale = Vector3.one;
                it.SetAsLastSibling();
            }
            Image back = j.Go.GetComponent<Image>();
            if (back == null) { back = j.Go.AddComponent<Image>(); back.color = new Color(0f, 0f, 0f, 0f); }
            back.raycastTarget = true;
            Button b = j.Go.GetComponent<Button>() ?? j.Go.AddComponent<Button>();
            b.targetGraphic = back;
            b.onClick.AddListener(() => click?.Invoke());
            return j;
        }

        /// <summary>0.124.4: the vertical spacing between the player inventory's armor and weight tabs (0 if not found).</summary>
        public static float JutStep()
        {
            InventoryGui gui = InventoryGui.instance;
            if (gui == null || gui.m_armor == null || gui.m_weight == null) return 0f;
            return Mathf.Abs(gui.m_armor.transform.position.y - gui.m_weight.transform.position.y) / Mathf.Max(0.0001f, gui.m_player.lossyScale.y);
        }

        private static string PathFrom(Transform root, Transform t)
        {
            string p = "";
            while (t != null && t != root) { p = p.Length == 0 ? t.name : t.name + "/" + p; t = t.parent; }
            return p;
        }

        // 0.124.4: the equipped mark as the player's inventory really draws it (another mod may draw its own, such as a
        // pale frame with four small points), read from a slot holding something you wear.
        private static Sprite s_eqSprite;
        private static Color s_eqColor;
        private static Image.Type s_eqType;
        private static Vector2 s_eqOffMin, s_eqOffMax;
        private static bool s_eqFront;
        private static readonly List<Image> s_eqLayers = new List<Image>();

        private static void StyleEq(Image img)
        {
            img.sprite = s_eqSprite;
            img.type = s_eqType;
            img.color = s_eqColor;
            RectTransform rt = (RectTransform)img.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = s_eqOffMin;
            rt.offsetMax = s_eqOffMax;
            if (s_eqFront) img.transform.SetAsLastSibling(); else img.transform.SetAsFirstSibling();
        }

        private static void ReadEquippedMark(InventoryGui gui)
        {
            Player p = Player.m_localPlayer;
            if (p == null || gui.m_playerGrid == null || gui.m_playerGrid.m_elements == null) return;
            Inventory inv = p.GetInventory();
            foreach (InventoryElement el in gui.m_playerGrid.m_elements)
            {
                if (el == null || !el.m_used) continue;
                ItemDrop.ItemData it = inv.GetItemAt(el.Position.x, el.Position.y);
                if (it == null || !it.m_equipped) continue;
                Image mark = null;
                var seen = new List<string>();
                foreach (Image i in el.GetComponentsInChildren<Image>(false))
                {
                    if (i == null || i.gameObject == el.gameObject) continue;
                    seen.Add($"{i.name} ({(i.sprite != null ? i.sprite.name : "no picture")}, {i.color})");
                    if (i.name == "Equipped" || i.name == "AugaEquipped") mark = i;
                }
                if (mark == null && el.m_equiped != null && el.m_equiped.isActiveAndEnabled) mark = el.m_equiped;
                Plugin.Log.LogInfo($"Villagers: a slot with something you wear ({it.m_shared.m_name}) shows: {string.Join("; ", seen.ToArray())}");
                if (mark == null || mark.sprite == null) { s_eqTried = true; return; }
                RectTransform pr = (RectTransform)el.transform, mr = mark.rectTransform;
                Vector3[] c = new Vector3[4];
                mr.GetWorldCorners(c);
                Vector3 bl = pr.InverseTransformPoint(c[0]), tr = pr.InverseTransformPoint(c[2]);
                s_eqOffMin = new Vector2(bl.x - pr.rect.xMin, bl.y - pr.rect.yMin);
                s_eqOffMax = new Vector2(tr.x - pr.rect.xMax, tr.y - pr.rect.yMax);
                s_eqSprite = mark.sprite;
                s_eqType = mark.type;
                s_eqColor = mark.color * mark.canvasRenderer.GetColor();
                s_eqFront = mark.transform.GetSiblingIndex() > (el.m_icon != null ? el.m_icon.transform.GetSiblingIndex() : 0);
                Plugin.Log.LogInfo($"Villagers: chosen things now use the equipped mark \"{mark.name}\" ({s_eqSprite.name}, {s_eqColor}, edges {s_eqOffMin} {s_eqOffMax})");
                s_eqLayers.RemoveAll(i => i == null);
                foreach (Image i in s_eqLayers) StyleEq(i);
                s_eqTried = true;
                return;
            }
        }

        private static bool s_eqTried;

        /// <summary>0.124.4: our text tabs drawn as slots (UiKit.SlotLook), painted again when LiveSlot is found.</summary>
        internal static readonly List<Image> SlotTabs = new List<Image>();
        private static float s_liveNext;

        public static void Tick()
        {
            if ((LiveSlot.HasValue && s_eqTried) || Time.unscaledTime < s_liveNext) return;
            s_liveNext = Time.unscaledTime + 0.5f;
            if (!s_eqTried && InventoryGui.instance != null && InventoryGui.IsVisible())
            {
                try { ReadEquippedMark(InventoryGui.instance); }
                catch (Exception e) { s_eqTried = true; VLog.Once("eq-mark", "Couldn't read the equipped mark: " + e.Message); }
            }
            if (LiveSlot.HasValue) return;
            try
            {
                InventoryGui gui = InventoryGui.instance;
                if (gui == null || !InventoryGui.IsVisible() || gui.m_playerGrid == null || gui.m_playerGrid.m_elements == null) return;
                var counts = new Dictionary<int, int>();
                var colours = new Dictionary<int, Color>();
                Color first = Color.white, firstRenderer = Color.white;
                foreach (InventoryElement el in gui.m_playerGrid.m_elements)
                {
                    if (el == null || el.m_used || el.m_button == null) continue;
                    Image img = el.m_button.targetGraphic as Image ?? el.m_button.GetComponent<Image>();
                    if (img == null || !img.isActiveAndEnabled) continue;
                    Color cr = img.canvasRenderer.GetColor();
                    Color c = img.color * cr;
                    int key = Mathf.RoundToInt(c.r * 50f) * 1000000 + Mathf.RoundToInt(c.g * 50f) * 10000 + Mathf.RoundToInt(c.b * 50f) * 100 + Mathf.RoundToInt(c.a * 50f);
                    counts[key] = (counts.TryGetValue(key, out int n) ? n : 0) + 1;
                    colours[key] = c;
                    if (counts.Count == 1 && counts[key] == 1) { first = img.color; firstRenderer = cr; }
                }
                if (counts.Count == 0) return;
                int best = -1, most = 0;
                foreach (KeyValuePair<int, int> kv in counts) if (kv.Value > most) { most = kv.Value; best = kv.Key; }
                LiveSlot = colours[best];
                Plugin.Log.LogInfo($"Villagers: an empty inventory slot is drawn {LiveSlot.Value} (picture {first} x tint {firstRenderer}, {most} of {counts.Values.Sum()} empty slots); our slots now use it");
                GameSlot.RepaintAll();
                SlotTabs.RemoveAll(i => i == null);
                foreach (Image i in SlotTabs) i.color = LiveSlot.Value;
            }
            catch (Exception e) { VLog.Once("live-slot", "Couldn't read the inventory slot colour: " + e.Message); }
        }

        public static Image PanelArt
        {
            get
            {
                if (s_panel != null) return s_panel;
                if (s_triedPanel) return null;
                InventoryGui gui = InventoryGui.instance;
                if (gui == null || gui.m_player == null) return null;
                s_triedPanel = true;
                // 0.124.3: the panel's own "Bkg" (the chest window's first: our windows sit where it does). 0.124.2 took the
                // biggest picture, which is the soft shadow ("Darken") drawn round the panel, so windows had no background.
                try
                {
                    s_panel = Named(gui.m_container, "Bkg") ?? Named(gui.m_player, "Bkg");
                    if (s_panel == null) s_panel = LargestArt(gui.m_player);
                }
                catch (Exception e) { VLog.Once("game-panel", "Couldn't read the inventory panel's art: " + e.Message); }
                if (s_panel == null) VLog.Once("game-panel-none", "The inventory panel's background wasn't found; windows keep Jötunn's wood panel");
                else Plugin.Log.LogInfo($"Villagers: windows use the inventory panel's art ({s_panel.name}: {SpriteName(s_panel)})");
                return s_panel;
            }
        }

        /// <summary>0.124.2: the background of the game's store (Haldor's) panel, for the trader. Null when not found.</summary>
        public static Image StoreArt
        {
            get
            {
                if (s_store != null) return s_store;
                if (s_triedStore) return null;
                StoreGui sg = StoreGui.instance;
                if (sg == null || sg.m_rootPanel == null) return null;
                s_triedStore = true;
                try { s_store = LargestArt(sg.m_rootPanel.transform); }
                catch (Exception e) { VLog.Once("game-store", "Couldn't read the store panel's art: " + e.Message); }
                if (s_store != null) Plugin.Log.LogInfo($"Villagers: the trader uses the store panel's art ({s_store.name}: {SpriteName(s_store)})");
                return s_store;
            }
        }

        /// <summary>0.124.2: the store's list row (icon, name, price), or null.</summary>
        public static GameObject StoreRow => StoreGui.instance != null ? StoreGui.instance.m_listElement : null;

        /// <summary>0.124.2: the store's Buy button, or null.</summary>
        public static Button StoreButton => StoreGui.instance != null ? StoreGui.instance.m_buyButton : null;

        /// <summary>The image drawn biggest in a panel (itself or a child up to two down) that has a sprite and shows.</summary>
        private static Image LargestArt(Transform root)
        {
            Image best = null;
            float area = 0f;
            var stack = new List<KeyValuePair<Transform, int>> { new KeyValuePair<Transform, int>(root, 0) };
            while (stack.Count > 0)
            {
                KeyValuePair<Transform, int> at = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                Image img = at.Key.GetComponent<Image>();
                if (Usable(img))
                {
                    Rect r = ((RectTransform)at.Key).rect;
                    float a = r.width * r.height;
                    if (a > area) { area = a; best = img; }
                }
                if (at.Value < 2)
                    foreach (Transform ch in at.Key) stack.Add(new KeyValuePair<Transform, int>(ch, at.Value + 1));
            }
            return best;
        }

        private static bool Usable(Image img) => img != null && img.sprite != null && img.color.a > 0.05f
                                                    && img.sprite.name.IndexOf("darken", StringComparison.OrdinalIgnoreCase) < 0
                                                    && img.gameObject.name.IndexOf("darken", StringComparison.OrdinalIgnoreCase) < 0;

        /// <summary>0.124.3: the picture on a child of this name (any depth), when it has art.</summary>
        private static Image Named(Component root, string name)
        {
            if (root == null) return null;
            foreach (Image img in root.GetComponentsInChildren<Image>(true))
                if (img != null && img.gameObject.name == name && Usable(img)) return img;
            return null;
        }

        private static string SpriteName(Image img) => img != null && img.sprite != null ? img.sprite.name : "none";

        /// <summary>Draws a window's background with the game's panel art (the store's for the trader), when that was found.</summary>
        public static void DressPanel(GameObject go, bool store = false)
        {
            if (!TryDress(go, store) && go != null)
            {
                // 0.124.4: built before the game's inventory screen existed (windows are made ahead of time), so the
                // game's art wasn't there yet and the panel kept Jötunn's light wood, the colour of a slot under the
                // mouse. Dressed as soon as the art is there, at the latest when the panel is next shown.
                LateDress late = go.GetComponent<LateDress>() ?? go.AddComponent<LateDress>();
                late.Store = store;
            }
        }

        /// <summary>0.124.4: puts the game's panel art on a panel that was made before the art could be found.</summary>
        internal class LateDress : MonoBehaviour
        {
            public bool Store;
            private float m_next;
            private void OnEnable() { if (TryDress(gameObject, Store)) Destroy(this); }
            private void Update()
            {
                if (Time.unscaledTime < m_next) return;
                m_next = Time.unscaledTime + 0.5f;
                if (TryDress(gameObject, Store)) Destroy(this);
            }
        }

        private static bool TryDress(GameObject go, bool store)
        {
            Image img = go != null ? go.GetComponent<Image>() : null;
            Image art = store ? (StoreArt ?? PanelArt) : PanelArt;
            if (img == null || art == null) return false;
            img.sprite = art.sprite;
            img.type = art.type;
            img.color = art.color;
            img.pixelsPerUnitMultiplier = art.pixelsPerUnitMultiplier;
            img.fillCenter = art.fillCenter;
            img.material = art.material;
            return true;
        }

        /// <summary>
        /// 0.124.2: hover text on a part that takes the mouse, in our copy of the game's tooltip box (HoverHint). The
        /// game's own tooltip component isn't used on our windows: it waits for the game's own screens and never showed
        /// over ours. A topic over the text; text alone shows as the body.
        /// </summary>
        public static bool SetTooltip(GameObject go, string topic, string text)
        {
            if (go == null) return false;
            foreach (UITooltip u in go.GetComponents<UITooltip>()) if (u != null) u.enabled = false;
            Graphic g = go.GetComponent<Graphic>();
            if (g != null) g.raycastTarget = true;
            HoverHint h = go.GetComponent<HoverHint>() ?? go.AddComponent<HoverHint>();
            topic = topic ?? "";
            text = text ?? "";
            h.Text = topic.Length == 0 ? text : text.Length == 0 ? topic : topic + "\n" + text;
            return true;
        }

        /// <summary>Hides the game's tooltip, whoever showed it (when one of our windows closes).</summary>
        public static void HideTooltip()
        {
            try
            {
                if (!s_hideLooked) { s_hideLooked = true; s_hide = typeof(UITooltip).GetMethod("HideTooltip", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static); }
                if (s_hide != null && s_hide.GetParameters().Length == 0) s_hide.Invoke(null, null);
            }
            catch { }
        }

        private static MethodInfo s_hide;
        private static bool s_hideLooked;

        // ---------- once a game: what was found, for the log ----------

        /// <summary>Writes the parts of the game's screens our windows borrow to the log, once a game.</summary>
        public static void Dump()
        {
            if (s_dumped || InventoryGui.instance == null) return;
            s_dumped = true;
            try
            {
                var sb = new StringBuilder("Villagers: the game's screens as found (for the look of our windows):");
                InventoryGui gui = InventoryGui.instance;
                Tree(sb, "inventory panel", gui.m_player, 2);
                Tree(sb, "chest panel", gui.m_container, 1);
                Tree(sb, "item slot", SlotPrefab != null ? SlotPrefab.transform : null, 2);
                Tree(sb, "tooltip", TooltipPrefab != null ? TooltipPrefab.transform : null, 3);
                StoreGui sg = StoreGui.instance;
                Tree(sb, "store panel", sg != null && sg.m_rootPanel != null ? sg.m_rootPanel.transform : null, 2);
                Tree(sb, "store row", StoreRow != null ? StoreRow.transform : null, 3);
                Tree(sb, "store Buy button", StoreButton != null ? StoreButton.transform : null, 2);
                sb.Append($"\n  slot step {SlotStep:0.#}, slot size {SlotSize:0.#}");
                Button sb0 = SlotPrefab != null ? SlotPrefab.GetComponent<Button>() : null; // 0.124.3: what darkens the slot
                Image si = SlotPrefab != null ? SlotPrefab.GetComponent<Image>() : null;
                if (sb0 != null) sb.Append($"\n  slot button: {sb0.transition}, normal {sb0.colors.normalColor}, x{sb0.colors.colorMultiplier}; slot picture colour {(si != null ? si.color.ToString() : "none")}");
                Plugin.Log.LogInfo(sb.ToString());
            }
            catch (Exception e) { VLog.Once("game-ui-dump", "Couldn't list the game's screens: " + e.Message); }
        }

        private static void Tree(StringBuilder sb, string what, Transform t, int depth)
        {
            sb.Append($"\n  {what}:");
            if (t == null) { sb.Append(" not found"); return; }
            Walk(sb, t, 0, depth);
        }

        private static void Walk(StringBuilder sb, Transform t, int level, int depth)
        {
            sb.Append("\n    ").Append(new string(' ', level * 2)).Append(t.name);
            RectTransform rt = t as RectTransform;
            if (rt != null) sb.Append($" [{rt.rect.width:0}x{rt.rect.height:0}]");
            if (!t.gameObject.activeSelf) sb.Append(" (off)");
            var parts = new List<string>();
            foreach (Component c in t.GetComponents<Component>())
            {
                if (c == null || c is Transform) continue;
                string n = c.GetType().Name;
                if (c is Image img) n += $"({SpriteName(img)}, {img.type}, a{img.color.a:0.##})";
                parts.Add(n);
            }
            if (parts.Count > 0) sb.Append(" ").Append(string.Join(" ", parts));
            if (level >= depth) return;
            foreach (Transform ch in t) Walk(sb, ch, level + 1, depth);
        }

        // ---------- TextMeshPro by reflection ----------

        /// <summary>The TextMeshPro text on a part, or null.</summary>
        public static Component Tmp(Transform t)
        {
            if (t == null) return null;
            foreach (Component c in t.GetComponents<Component>())
                if (c != null && c.GetType().Name.StartsWith("TextMeshPro", StringComparison.Ordinal)) return c;
            return null;
        }

        /// <summary>0.124.2: the TextMeshPro text on the first part below root whose name is (or, failing that, holds) name.</summary>
        public static Component TmpNamed(Transform root, string name)
        {
            if (root == null) return null;
            Component loose = null;
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null || !c.GetType().Name.StartsWith("TextMeshPro", StringComparison.Ordinal)) continue;
                string n = c.gameObject.name;
                if (string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) return c;
                if (loose == null && n.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) loose = c;
            }
            return loose;
        }

        public static void SetTmp(Component tmp, string s)
        {
            if (tmp == null) return;
            try
            {
                PropertyInfo p = tmp.GetType().GetProperty("text");
                if (p != null && !Equals(p.GetValue(tmp, null), s)) p.SetValue(tmp, s ?? "", null);
            }
            catch { }
        }

        public static void SetTmpColor(Component tmp, Color c)
        {
            if (tmp == null) return;
            try { tmp.GetType().GetProperty("color")?.SetValue(tmp, c, null); } catch { }
        }

        public static Color TmpColor(Component tmp, Color fallback)
        {
            if (tmp == null) return fallback;
            try { object o = tmp.GetType().GetProperty("color")?.GetValue(tmp, null); return o is Color c ? c : fallback; }
            catch { return fallback; }
        }

        /// <summary>Calls a method with one argument by name (the game's GuiBar has SetValue and SetColor).</summary>
        public static void Call(Component c, string method, object arg)
        {
            if (c == null) return;
            try { c.GetType().GetMethod(method, new[] { arg.GetType() })?.Invoke(c, new[] { arg }); } catch { }
        }

        /// <summary>
        /// 0.124.2: a copy of one of the game's parts that does nothing on its own: no click it was wired to, no
        /// tooltip, no gamepad hint. Our code gives it what it does.
        /// </summary>
        public static GameObject Borrow(GameObject prefab, Transform parent)
        {
            if (prefab == null) return null;
            GameObject go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.SetActive(true);
            foreach (Button b in go.GetComponentsInChildren<Button>(true))
            {
                b.onClick = new Button.ButtonClickedEvent(); // drops the clicks the original was wired to
                Navigation nav = b.navigation;
                nav.mode = Navigation.Mode.None;
                b.navigation = nav;
            }
            foreach (UITooltip u in go.GetComponentsInChildren<UITooltip>(true)) UnityEngine.Object.Destroy(u);
            foreach (Component c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                string n = c.GetType().Name;
                if (n == "UIInputHint" || n == "UIGamePad") UnityEngine.Object.Destroy(c);
            }
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (t != go.transform && (n.Contains("gamepad") || n.Contains("hint") || n.Contains("keyboard"))) t.gameObject.SetActive(false);
            }
            return go;
        }
    }
}
