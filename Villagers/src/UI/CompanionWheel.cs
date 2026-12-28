using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// The orders wheel, as we draw it ourselves when the game's own can't be used (GameWheel.cs). Hold the wheel key
    /// (CompanionMenuKey), point at a slice and let go. What's on it is in WheelOrders.cs.
    /// "With you" means your followers, plus your villagers waiting within WheelReach (40 m). Looking at one of them when
    /// it opens shows their own orders first; the middle goes back to everyone's.
    /// The slice under the mouse is picked by the mouse's direction from the middle, so you don't have to land on it.
    /// Number keys 1 to 8 pick the slice in that place. Clicking the middle, right-click and Backspace go back a page, or
    /// close the wheel on the first. A quick tap of the key leaves the wheel open for clicking.
    /// </summary>
    internal partial class CompanionWheel : UiWindow<CompanionWheel>
    {
        private class Slice
        {
            public string Label, Tip;
            public Sprite Pic;
            public Action Run;
            public bool Sub, Current, Dim;
        }

        /// <summary>Places on every page, clockwise from the top.</summary>
        private const int Slots = 8;
        private const int N = 0, NE = 1, E = 2, SE = 3, S = 4, SW = 5, W = 6, NW = 7;

        // Sizes of the wheel, in the canvas's units.
        private const float OuterR = 250f, InnerR = 100f, CenterR = 90f, LabelR = 176f;
        private const float GapDeg = 1.6f;
        private const float LabelW = 124f, LabelH = 92f, IconSize = 54f;
        // the game icon each order shows, with fallbacks after '|' (see VillagerIcons.Find). Orders that are
        // easy to mix up get pictures that look nothing alike: Wait is a stool, Break off a dandelion, Do as I do an axe.
        private const string IcoFollow = VillagerIcons.Follow;
        private const string IcoWait = VillagerIcons.Wait;
        private const string IcoWork = VillagerIcons.WorkHere;
        private const string IcoAttack = "SpearBronze|SpearFlint";
        private const string IcoBreakOff = VillagerIcons.Stop; // a raised shield
        private const string IcoFormation = "piece:stake_wall|piece:piece_sharpstakes";
        private const string IcoGather = "piece:fire_pit|Torch";
        private const string IcoCallBack = "piece:portal_wood|piece:portal";
        private const string IcoMimic = "AxeStone|AxeFlint";
        private const string IcoPack = "piece:piece_chest_wood|piece:piece_chest";
        private const string IcoHelpUp = "se:Rested|piece:bed";
        private const string IcoMead = "MeadHealthMinor|MeadHealthMedium";

        /// <summary>A press shorter than this opens the wheel and leaves it open.</summary>
        private const float TapSeconds = 0.3f;

        private static readonly Color SliceColor = new Color(0.20f, 0.14f, 0.09f, 0.90f);
        private static readonly Color SliceCurrent = new Color(0.38f, 0.26f, 0.13f, 0.94f);
        // darker than the old (0.93, 0.58, 0.20), so the white name on it reads about 5:1 instead of 2.4:1.
        private static readonly Color SliceHot = new Color(0.66f, 0.35f, 0.08f, 0.97f);
        private static readonly Color SliceEmpty = new Color(0.10f, 0.075f, 0.05f, 0.55f);
        private static readonly Color HubColor = new Color(0.09f, 0.065f, 0.045f, 0.94f);
        private static readonly Color HubHot = new Color(0.20f, 0.13f, 0.06f, 0.96f);
        private static readonly Color DimIcon = new Color(1f, 1f, 1f, 0.45f);

        // The "with you" panel beside the wheel.
        private const float StatusW = 340f, StatusRowH = 58f, StatusTop = 46f;
        private const int StatusRows = 6;
        private const float StatusX = OuterR + 40f + StatusW / 2f;

        /// <summary>One place's pieces, made once and reused for every page.</summary>
        private class SliceView
        {
            public Image Fill;
            public GameObject Label;
            public Image Icon;
            public Text Text;
            public GameObject Badge;
        }
        private readonly SliceView[] m_views = new SliceView[Slots];
        private readonly Slice[] m_page = new Slice[Slots];
        private Transform m_fillsRoot, m_labelsRoot;
        private RectTransform m_statusPanel, m_statusMoreRt;
        private int m_statusShown = -1;

        private Character m_target;      // what you were looking at when the wheel opened
        private RectTransform m_wheel;
        private Image m_hubDisc, m_hubRim;
        private Text m_centerTitle;
        private Text m_centerTip;      // on the strip under the wheel, not in the middle
        private GameObject m_tipBox;
        private const float TipW = 560f, TipH = 54f;
        private string m_title = "";
        private Action m_back;           // the middle, right-click and Backspace on this page; null on the main page
        private int m_hot = -1;
        private bool m_hubHot;
        private bool m_sticky;
        private float m_openedAt;
        private float m_refreshAt;
        private StatusRow[] m_rows;
        private Text m_statusMore;
        private readonly List<Villager> m_group = new List<Villager>();
        private readonly StringBuilder m_sb = new StringBuilder(96);

        // ---------- keys ----------

        /// <summary>Every frame from the plugin. blocked = another window or the chat is open.</summary>
        public static void KeyTick(Player p, bool blocked)
        {
            KeyboardShortcut key = VillagerConfig.WheelKey.Value;
            CompanionWheel open = Shown;
            if (open == null)
            {
                // the game's own radial menu with our orders, when it can be used (see GameWheel)
                if (GameWheelShown) { if (key.IsDown()) CloseGameWheel(); return; }
                if (!blocked && VillagerConfig.CompanionWheel.Value && key.IsDown() && !TryOpenGameWheel(p)) Open(p);
                return;
            }
            open.PageKeys();
            if (Shown != open) return;                      // a number key ran a slice and closed it
            if (open.m_sticky) { if (key.IsDown()) Close(); return; }
            if (key.IsUp() || BepInEx.UnityInput.Current.GetKeyUp(key.MainKey)) open.Release(); // letting go of the letter is enough
        }

        /// <summary>1 to 8 (top row or keypad) pick the slice in that place; Backspace goes back a page.</summary>
        private void PageKeys()
        {
            var input = BepInEx.UnityInput.Current;
            for (int i = 0; i < Slots; i++)
            {
                if (input.GetKeyDown(KeyCode.Alpha1 + i) || input.GetKeyDown(KeyCode.Keypad1 + i))
                {
                    if (m_page[i] != null) { Hot(i, false); Run(i); }
                    return;
                }
            }
            if (VillagerConfig.WheelBackKey.Value.MainKey != KeyCode.None && VillagerConfig.WheelBackKey.Value.IsDown()) GoBack();
        }

        private static void Open(Player p)
        {
            Villager aimed = Villager.FromHover(p);
            if (aimed != null && (!aimed.IsMine(p) || aimed.CurrentMode == Villager.Mode.Wild)) aimed = null;
            List<Villager> group = Companions(p);
            if (group.Count == 0 && aimed == null && !Party.Any(p))
            {
                p.Message(MessageHud.MessageType.Center, "Nobody with you");
                return;
            }
            CompanionWheel w = Ready();
            if (w == null) return;
            w.m_sticky = false;
            w.m_hot = -1;
            w.m_hubHot = false;
            w.m_refreshAt = 0f;
            w.m_openedAt = Time.time;
            w.gameObject.SetActive(true);
            UiKit.Front(w.gameObject);
            try
            {
                w.m_target = FindTarget();
                w.ShowPage(aimed != null ? OneOrders(aimed, w.m_target) : MainOrders(w.m_target));
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: the companion wheel failed to show: " + e);
                w.Hide();
                return;
            }
            MarkShown(w);
            if (group.Count > 0) Hugin.Tip(Hugin.Wheel);
        }

        /// <summary>
        /// The wheel itself. With BuildWindowsOnce on it is built once (or ahead of time, see WindowCache) and
        /// kept hidden between uses; opening it only fills in the slices and the companions. Built again only if the
        /// game rebuilt the canvas it sits on. Off: built fresh each time, as before.
        /// </summary>
        private static CompanionWheel Ready()
        {
            Transform root = UiKit.Root;
            if (root == null) return null;
            CompanionWheel kept = Reusable();
            if (kept != null) return kept;

            // The whole screen, so the mouse is tracked wherever it goes; see WheelPointer.
            GameObject go = new GameObject("VLG_CompanionWheel", typeof(RectTransform));
            go.transform.SetParent(root, false);
            UiKit.Fill(go);
            Image catcher = go.AddComponent<Image>();
            catcher.color = new Color(0f, 0f, 0f, 0.18f);     // dims the world a touch, as the game's own menus do
            catcher.raycastTarget = true;

            CompanionWheel w = go.AddComponent<CompanionWheel>();
            try
            {
                w.Build();
                WheelPointer ptr = go.AddComponent<WheelPointer>();
                ptr.Wheel = w;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: the companion wheel failed to build: " + e);
                Destroy(go);
                return null;
            }
            go.SetActive(false);
            KeepBuilt(w);
            return w;
        }

        /// <summary>Builds the wheel ahead of time, hidden, so the first press doesn't hitch.</summary>
        public static void Prewarm()
        {
            if (WantsPrewarm) Ready();
        }

        protected override void OnHide()
        {
            m_target = null;
            m_back = null;
            for (int i = 0; i < Slots; i++) m_page[i] = null;
            m_group.Clear();
        }

        protected override void Tick(Player p)
        {
            if (Time.time < m_refreshAt) return;
            m_refreshAt = Time.time + 0.5f;
            try { RefreshStatus(p); } catch (Exception e) { VLog.Once("wheel-status", "companion wheel status: " + e.Message); }
        }

        // ---------- who ----------

        internal static List<Villager> Companions(Player p)
        {
            var list = new List<Villager>();
            CompanionsInto(p, list);
            return list;
        }

        /// <summary>The same villagers as Companions, into a list you keep, without LINQ.</summary>
        internal static void CompanionsInto(Player p, List<Villager> into)
        {
            into.Clear();
            float reach = VillagerConfig.WheelReach.Value;
            Vector3 me = p.transform.position;
            foreach (Villager v in Villager.Instances)
            {
                if (!v || !v.IsValid || !v.IsMine(p)) continue;
                if (v.CurrentMode == Villager.Mode.Follow
                    || (v.CurrentMode == Villager.Mode.Wait && Vector3.Distance(v.transform.position, me) <= reach))
                    into.Add(v);
            }
            into.Sort(ByZdo);
        }

        private static readonly Comparison<Villager> ByZdo = (a, b) => a.Zdo.m_uid.ID.CompareTo(b.Zdo.m_uid.ID);

        /// <summary>The creature nearest the middle of your view, within reach and in plain sight.</summary>
        private static Character FindTarget()
        {
            Transform cam = GameCamera.instance != null ? GameCamera.instance.transform : null;
            if (cam == null) return null;
            float reach = VillagerConfig.WheelAttackRange.Value + 10f;
            Character best = null;
            float bestAngle = 8f;
            foreach (Character c in Character.GetAllCharacters())
            {
                if (c == null || c.IsDead() || c is Player || c.IsTamed() || c.GetComponent<Villager>() != null) continue;
                Vector3 to = c.GetCenterPoint() - cam.position;
                if (to.magnitude > reach) continue;
                float angle = Vector3.Angle(cam.forward, to);
                if (angle >= bestAngle) continue;
                if (Physics.Raycast(cam.position, to.normalized, to.magnitude - c.GetRadius() - 0.3f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                best = c;
                bestAngle = angle;
            }
            return best;
        }

        // ---------- layout ----------

        protected override void Build()
        {
            var wheelGo = new GameObject("wheel", typeof(RectTransform));
            wheelGo.transform.SetParent(transform, false);
            m_wheel = UiKit.PlaceCentered(wheelGo, 0f, 0f, OuterR * 2f, OuterR * 2f);
            Transform wt = wheelGo.transform;

            // A soft shadow, an orange rim, then the slices on top.
            Disc(wt, UiKit.Ring(0.36f), OuterR + 16f, new Color(0f, 0f, 0f, 0.45f));
            Disc(wt, UiKit.Ring(0.97f), OuterR + 6f, new Color(UiKit.Orange.r, UiKit.Orange.g, UiKit.Orange.b, 0.55f));
            var slicesRoot = new GameObject("slices", typeof(RectTransform)).transform;
            slicesRoot.SetParent(wt, false);
            UiKit.Fill(slicesRoot.gameObject);
            // the fills, then every slice's icon and name above them, so a slice never covers a label.
            m_fillsRoot = new GameObject("fills", typeof(RectTransform)).transform;
            m_fillsRoot.SetParent(slicesRoot, false);
            UiKit.Fill(m_fillsRoot.gameObject);
            m_labelsRoot = new GameObject("labels", typeof(RectTransform)).transform;
            m_labelsRoot.SetParent(slicesRoot, false);
            UiKit.Fill(m_labelsRoot.gameObject);
            for (int i = 0; i < Slots; i++) m_views[i] = NewView(i);

            // The middle: a dark disc with its own thin rim, and the slice's name and tip.
            m_hubRim = Disc(wt, UiKit.Ring(0.93f), CenterR + 5f, new Color(UiKit.Orange.r, UiKit.Orange.g, UiKit.Orange.b, 0.5f));
            m_hubDisc = Disc(wt, UiKit.Ring(0f), CenterR, HubColor);
            // one label in the middle circle, the name only (the name and the tip used to share the middle and
            // ran into each other). What it does shows on a strip under the wheel.
            var titleGo = new GameObject("title", typeof(RectTransform));
            titleGo.transform.SetParent(wt, false);
            UiKit.PlaceCentered(titleGo, 0f, 0f, CenterR * 1.7f, CenterR * 1.5f);
            m_centerTitle = UiKit.Setup(titleGo, "", UiKit.SizeBody + 1, TextAnchor.MiddleCenter);
            m_centerTitle.color = UiKit.Orange;
            m_centerTitle.verticalOverflow = VerticalWrapMode.Overflow;
            m_tipBox = UiKit.Box(wt, new Color(0.07f, 0.05f, 0.035f, 0.88f));
            m_tipBox.name = "tip strip";
            UiKit.PlaceCentered(m_tipBox, 0f, -(OuterR + 50f), TipW, TipH);
            var tipGo = new GameObject("tip", typeof(RectTransform));
            tipGo.transform.SetParent(m_tipBox.transform, false);
            UiKit.Place(tipGo, 12f, 4f, TipW - 24f, TipH - 8f);
            m_centerTip = UiKit.Setup(tipGo, "", UiKit.SizeSmall, TextAnchor.MiddleCenter);

            BuildStatus(StatusRows);
        }

        private static Image Disc(Transform parent, Sprite s, float radius, Color c)
        {
            GameObject go = UiKit.Box(parent, c);
            go.name = "disc";
            Image img = go.GetComponent<Image>();
            img.sprite = s;
            UiKit.PlaceCentered(go, 0f, 0f, radius * 2f, radius * 2f);
            return img;
        }

        /// <summary>The pieces of place i, made once: its share of the ring, its icon and name, its number.</summary>
        private SliceView NewView(int i)
        {
            const float step = 360f / Slots;
            var sv = new SliceView();

            // The slice: a ring filled clockwise from the top for its share, turned to its place.
            Image img = Disc(m_fillsRoot, UiKit.Ring(InnerR / OuterR), OuterR, SliceColor);
            img.gameObject.name = "slice";
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = true;
            img.fillAmount = (step - GapDeg) / 360f;
            float start = i * step - step / 2f + GapDeg / 2f;
            img.rectTransform.localEulerAngles = new Vector3(0f, 0f, -start);
            sv.Fill = img;

            // Its icon and name, upright, in the middle of the slice.
            float a = i * step * Mathf.Deg2Rad;          // clockwise from the top
            var lab = new GameObject("label", typeof(RectTransform));
            lab.transform.SetParent(m_labelsRoot, false);
            UiKit.PlaceCentered(lab, Mathf.Sin(a) * LabelR, Mathf.Cos(a) * LabelR, LabelW, LabelH);
            sv.Label = lab;
            sv.Icon = UiKit.Icon(lab.transform, null, (LabelW - IconSize) / 2f, 6f, IconSize);
            var tgo = new GameObject("text", typeof(RectTransform));
            tgo.transform.SetParent(lab.transform, false);
            UiKit.Place(tgo, 0f, 14f, LabelW, 64f);
            sv.Text = UiKit.Setup(tgo, "", UiKit.SizeSmall, TextAnchor.MiddleCenter);
            sv.Text.verticalOverflow = VerticalWrapMode.Overflow;

            // Its number, on the rim: the key that picks it.
            GameObject badge = UiKit.Box(m_labelsRoot, new Color(0.09f, 0.065f, 0.045f, 0.95f));
            badge.name = "key";
            badge.GetComponent<Image>().sprite = UiKit.Ring(0f);
            UiKit.PlaceCentered(badge, Mathf.Sin(a) * (OuterR + 4f), Mathf.Cos(a) * (OuterR + 4f), 26f, 26f);
            var ngo = new GameObject("n", typeof(RectTransform));
            ngo.transform.SetParent(badge.transform, false);
            UiKit.Fill(ngo);
            Text num = UiKit.Setup(ngo, (i + 1).ToString(), UiKit.SizeSmall - 1, TextAnchor.MiddleCenter);
            num.color = UiKit.Beige;
            sv.Badge = badge;
            return sv;
        }

        /// <summary>Shows a page. page has one entry per place (null = empty); back is where the middle,
        /// right-click and Backspace go (null on the first page).</summary>
        private void Show(string title, Slice[] page, Action back)
        {
            m_title = title;
            m_back = back;
            for (int i = 0; i < Slots; i++)
            {
                Slice s = i < page.Length ? page[i] : null;
                m_page[i] = s;
                SliceView sv = m_views[i];
                bool on = s != null;
                if (sv.Label.activeSelf != on) sv.Label.SetActive(on);
                if (sv.Badge.activeSelf != on) sv.Badge.SetActive(on);
                if (!on) continue;
                // its picture, its name under it
                sv.Icon.sprite = s.Pic;
                sv.Icon.gameObject.SetActive(s.Pic != null);
                sv.Text.text = s.Label;
                UiKit.Place(sv.Text.gameObject, 0f, s.Pic != null ? IconSize + 6f : 14f, LabelW, s.Pic != null ? LabelH - IconSize - 6f : 64f);
                sv.Text.alignment = s.Pic != null ? TextAnchor.UpperCenter : TextAnchor.MiddleCenter;
            }
            Hot(-1, false);
            Player p = Player.m_localPlayer;
            if (p != null) { try { RefreshStatus(p); } catch { } }
        }

        private void Hot(int i, bool hub)
        {
            m_hot = i;
            m_hubHot = hub;
            for (int k = 0; k < Slots; k++)
            {
                Slice s = m_page[k];
                SliceView sv = m_views[k];
                if (s == null) { sv.Fill.color = SliceEmpty; continue; }
                bool hot = k == i;
                sv.Fill.color = hot ? SliceHot : s.Current ? SliceCurrent : SliceColor;
                sv.Text.color = hot ? KitLook.Needs : s.Dim ? KitLook.Off : s.Current ? KitLook.Title : Color.white;
                sv.Icon.transform.localScale = hot ? new Vector3(1.15f, 1.15f, 1f) : Vector3.one;
                sv.Icon.color = s.Dim && !hot ? DimIcon : Color.white;
            }
            m_hubDisc.color = hub && m_back != null ? HubHot : HubColor;
            m_hubRim.color = new Color(UiKit.Orange.r, UiKit.Orange.g, UiKit.Orange.b, hub ? 0.9f : 0.5f);
            if (i >= 0 && m_page[i] != null)
            {
                m_centerTitle.text = m_page[i].Label;
                m_centerTip.text = (m_page[i].Current ? UiKit.Col(KitLook.HexGood, "Now. ") : "") + m_page[i].Tip;
            }
            else
            {
                m_centerTitle.text = m_title;
                m_centerTip.text = hub ? HubTip() : UiKit.Col(UiKit.HexDim, m_sticky ? "Click or press its number" : "Point, let go");
            }
            bool tip = !string.IsNullOrEmpty(m_centerTip.text);
            if (m_tipBox.activeSelf != tip) m_tipBox.SetActive(tip);
        }

        /// <summary>What clicking the middle does now.</summary>
        private string HubTip()
        {
            if (m_back != null) return "Back";
            return UiKit.Col(UiKit.HexDim, m_sticky ? "Close" : "Close");
        }

        /// <summary>The slice the mouse points to, by its direction from the middle; none inside the middle circle.</summary>
        internal void PointerAt(Vector2 screen, Camera cam)
        {
            if (m_wheel == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(m_wheel, screen, cam, out Vector2 local)) return;
            int idx = -1;
            bool hub = local.magnitude < CenterR;
            if (!hub)
            {
                const float step = 360f / Slots;
                float deg = Mathf.Atan2(local.x, local.y) * Mathf.Rad2Deg;   // clockwise from the top
                if (deg < 0f) deg += 360f;
                idx = Mathf.FloorToInt((deg + step / 2f) / step) % Slots;
                if (m_page[idx] == null) idx = -1;
            }
            if (idx != m_hot || hub != m_hubHot) Hot(idx, hub);
        }

        internal void PointerClick(Vector2 screen, Camera cam, PointerEventData.InputButton button)
        {
            if (button == PointerEventData.InputButton.Right) { GoBack(); return; }
            if (button != PointerEventData.InputButton.Left) return;
            PointerAt(screen, cam);
            if (m_hot >= 0) Run(m_hot);
            else if (m_hubHot) ClickHub();
        }

        private void ClickHub()
        {
            if (m_back != null) { GoBack(); return; }
            Close();
        }

        /// <summary>Back a page, or closes the wheel on the main page.</summary>
        private void GoBack()
        {
            if (m_back == null) { Close(); return; }
            Action back = m_back;
            try { back(); } catch (Exception e) { Plugin.Log.LogWarning("Villagers: a wheel page failed: " + e); Close(); return; }
            m_sticky = true;
            Hot(-1, false);
        }

        private void Release()
        {
            if (m_hot >= 0) { Run(m_hot); return; }
            if (m_sticky) return;
            // a quick tap leaves the wheel open for clicking; letting go after a hold with nothing lit closes it.
            if (Time.time - m_openedAt < TapSeconds) { m_sticky = true; Hot(-1, m_hubHot); }
            else Close();
        }

        private void Run(int i)
        {
            if (i < 0 || i >= Slots || m_page[i] == null) return;
            Slice s = m_page[i];
            if (s.Dim && s.Sub) return; // its tip says why not
            try { s.Run(); }
            catch (Exception e) { Plugin.Log.LogWarning("Villagers: a wheel slice failed: " + e); }
            if (Shown != this) return;               // the slice closed the wheel itself (Open pack)
            if (s.Sub) { m_sticky = true; Hot(-1, false); }
            else Close();
        }

        // ---------- the companions panel ----------

        private class StatusRow
        {
            public GameObject Root;
            public Text Name, Flags;
            public UiKit.Bar Health, Stamina, Eitr;
        }

        /// <summary>A narrow panel to the right of the wheel, two lines a villager, instead of a wide one below.</summary>
        private void BuildStatus(int rows)
        {
            const float w = StatusW, rowH = StatusRowH, top = StatusTop;
            float h = top + rows * rowH + 30f;
            GameObject panel = UiKit.WoodPanel(transform, "companions", StatusX, 0f, w, h, false);
            GameUi.DressPanel(panel);
            m_statusPanel = panel.GetComponent<RectTransform>();
            PanelMover.Attach(panel, "VLG_CompanionStatus", false);
            m_statusShown = rows;
            Transform t = panel.transform;

            UiKit.Heading(t, "With you", 22f, 12f, w - 44f, UiKit.SizeBody + 1);

            m_rows = new StatusRow[rows];
            for (int i = 0; i < rows; i++)
            {
                float ry = top + i * rowH;
                var r = new StatusRow();
                r.Root = UiKit.Group(t, 0f, ry, w, rowH).gameObject;
                r.Name = UiKit.Label(r.Root.transform, "", 22f, 0f, w - 44f, 22f, UiKit.SizeSmall);
                r.Name.horizontalOverflow = HorizontalWrapMode.Overflow;
                r.Health = new UiKit.Bar(r.Root.transform, 22f, 25f, 128f, 11f, UiKit.HealthColor(1f));
                r.Stamina = new UiKit.Bar(r.Root.transform, 158f, 25f, 72f, 11f, UiKit.StaminaColor);
                r.Eitr = new UiKit.Bar(r.Root.transform, 238f, 25f, 72f, 11f, UiKit.EitrColor);
                r.Flags = UiKit.Label(r.Root.transform, "", 22f, 37f, w - 44f, 20f, UiKit.SizeSmall - 2);
                r.Flags.horizontalOverflow = HorizontalWrapMode.Overflow;
                m_rows[i] = r;
            }
            m_statusMore = UiKit.Label(t, "", 22f, top + rows * rowH, w - 44f, 22f, UiKit.SizeSmall - 2);
            m_statusMore.color = UiKit.Dim;
            m_statusMoreRt = m_statusMore.GetComponent<RectTransform>();
        }

        /// <summary>The kept panel has room for every row; it is sized to the rows in use.</summary>
        private void SizeStatus(int rows)
        {
            m_statusShown = rows;
            if (m_statusPanel == null) return;
            float h = StatusTop + rows * StatusRowH + 30f;
            m_statusPanel.sizeDelta = new Vector2(StatusW, h);
            m_statusPanel.anchoredPosition = new Vector2(StatusX, 0f) + PanelMover.Offset("VLG_CompanionStatus");
            if (m_statusMoreRt != null) m_statusMoreRt.anchoredPosition = new Vector2(22f, -(StatusTop + rows * StatusRowH));
        }

        /// <summary>Twice a second while the wheel is open. Reuses its list and string builder.</summary>
        private void RefreshStatus(Player p)
        {
            if (m_rows == null) return;
            List<Villager> group = m_group;
            CompanionsInto(p, group);
            int shown = Mathf.Clamp(group.Count, 1, m_rows.Length);
            if (shown != m_statusShown) SizeStatus(shown);
            StringBuilder sb = m_sb;
            for (int i = 0; i < m_rows.Length; i++)
            {
                StatusRow r = m_rows[i];
                bool on = i < group.Count;
                if (r.Root.activeSelf != on) r.Root.SetActive(on);
                if (!on) continue;
                Villager v = group[i];

                sb.Length = 0;
                sb.Append("<b>").Append(v.VName).Append("</b>  <color=").Append(UiKit.HexDim).Append('>');
                if (Leveling.On) sb.Append("lv ").Append(Leveling.Level(v)).Append(", ");
                sb.Append(CombatRole.Name(CombatRole.Chosen(v))).Append(", ")
                  .Append(v.CurrentMode == Villager.Mode.Follow ? "following" : "waiting").Append("</color>");
                r.Name.text = sb.ToString();

                float max = v.m_humanoid.GetMaxHealth();
                float hp = max > 0f ? v.m_humanoid.GetHealth() / max : 0f;
                r.Health.Set(hp, UiKit.HealthColor(hp));
                bool stam = VillagerConfig.Stamina.Value && v.m_food.MaxStamina > 0f;
                r.Stamina.Show(stam);
                if (stam) r.Stamina.Set(v.m_food.Stamina / v.m_food.MaxStamina, UiKit.StaminaColor);
                bool eitr = v.m_food.MaxEitr > 0f;
                r.Eitr.Show(eitr);
                if (eitr) r.Eitr.Set(v.m_food.Eitr / v.m_food.MaxEitr, UiKit.EitrColor);

                sb.Length = 0;
                if (v.IsDown) sb.Append("<color=").Append(UiKit.HexRed).Append(">down, ").Append(Mathf.RoundToInt(KnockOut.SecondsLeft(v))).Append(" s</color>");
                Stances.Stance st = Stances.Of(v);
                if (st != Stances.Default) { if (sb.Length > 0) sb.Append(", "); sb.Append(Stances.Name(st).ToLowerInvariant()); }
                Character tgt = Orders.AttackTarget(v);
                if (tgt != null)
                {
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append("<color=").Append(UiKit.HexOrange).Append(">after ").Append(Localization.instance.Localize(tgt.m_name)).Append("</color>");
                }
                if (v.IsValid && v.Zdo.GetBool(ShipFight.K_Stations, false)) // at battle stations on the ship
                {
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append("<color=").Append(UiKit.HexYellow).Append(">at the rail</color>");
                }
                string ready = v.ReadyState; // getting ready
                if (ready.Length > 0)
                {
                    if (sb.Length > 0) sb.Append(", ");
                    if (ready == "busy") sb.Append("<color=").Append(UiKit.HexYellow).Append(">getting ready</color>");
                    else if (ready == "ok") sb.Append("<color=").Append(UiKit.HexGreen).Append(">ready</color>");
                    else sb.Append("<color=").Append(UiKit.HexOrange).Append(">short of ").Append(ready).Append("</color>");
                }
                r.Flags.text = sb.Length > 0 ? sb.ToString() : "";
            }
            if (group.Count == 0) m_statusMore.text = "Nobody with you";
            else if (group.Count > m_rows.Length) m_statusMore.text = $"{group.Count - m_rows.Length} more";
            else m_statusMore.text = "";
        }

        // ---------- pages ----------

        /// <summary>Shows a page of orders (WheelOrders).</summary>
        private void ShowPage(OrderPage o)
        {
            var page = new Slice[Slots];
            for (int i = 0; i < Slots; i++)
            {
                Order x = o.At[i];
                if (x == null) continue;
                page[i] = new Slice { Label = x.Name, Tip = x.Tip, Pic = x.Pic, Sub = x.Opens != null, Current = x.Now, Dim = x.Dim, Run = x.Opens != null ? () => ShowPage(x.Opens()) : x.Run };
            }
            Show(o.Title, page, o.Back != null ? () => ShowPage(o.Back()) : (Action)null);
        }

        // ---------- helpers ----------

        private static void Say(Player p, string s) => p.Message(MessageHud.MessageType.Center, s);

        internal static void Report(Player p, IEnumerable<Villager> who, Func<Villager, bool> act, string what)
        {
            int n = 0;
            foreach (Villager v in who.ToList())
                if (act(v)) n++;
            Say(p, n == 0 ? "Nobody with you" : n == 1 ? $"1 will {what}" : $"{n} will {what}");
        }
    }

    /// <summary>
    /// Follows the mouse over the whole screen while the wheel is open and tells the wheel where it points,
    /// so the slice is picked by direction. Uses the UI's own pointer events, which work whatever input the game reads.
    /// Right-click goes back a page.
    /// </summary>
    internal class WheelPointer : MonoBehaviour, IPointerMoveHandler, IPointerClickHandler
    {
        public CompanionWheel Wheel;

        public void OnPointerMove(PointerEventData e)
        {
            if (Wheel != null) Wheel.PointerAt(e.position, e.enterEventCamera);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (Wheel != null) Wheel.PointerClick(e.position, e.enterEventCamera, e.button);
        }
    }
}
