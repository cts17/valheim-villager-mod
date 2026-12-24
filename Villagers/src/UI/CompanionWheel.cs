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
    /// The companion wheel. Hold the wheel key (Y; CompanionMenuKey), point at a slice and let go. A slice ending in ">"
    /// opens a page of more slices, which stays open until you click one.
    /// "With you" means your followers, plus your villagers waiting within WheelReach (40 m). Workers aren't on it:
    /// the settlement panel is for them.
    /// It's drawn as a real wheel: round slices that light up under the mouse, item icons on the slices, the slice's
    /// name and tip in the middle, and a panel of each villager's health, stamina and eitr bars. The slice under the
    /// mouse is picked by the mouse's direction from the middle, so you don't have to land on the slice itself.
    /// It's built around fixed places, so a slice is always in the same spot and your hand learns it:
    /// - Every page has eight places, clockwise from the top. A page with fewer slices leaves the rest empty, and a
    ///   slice that can't be used now stays in its place, greyed. The main page:
    ///   top Follow me, top right Stance, right Attack my target, bottom right Formation, bottom Wait here,
    ///   bottom left Work here, left Break off, top left More (Gather around me, Call back, Do as I do).
    /// - Number keys 1 to 8 pick the slice in that place (the small numbers round the rim).
    /// - The middle circle: clicking it goes back a page; on the main page it opens the orders for the villager you
    ///   looked at when you opened the wheel (their name shows there), or closes the wheel. Right-click and Backspace
    ///   go back too.
    /// - A quick tap of the key opens the wheel and leaves it open for clicking; holding it works too.
    /// - The wheel sits in the middle of the screen, where the mouse appears, and the whole middle circle picks
    ///   nothing. It's smaller, the "with you" panel is beside it instead of below, and the lit slice is a darker
    ///   orange so its white name is easier to read.
    /// Each slice shows a game icon instead of its name (the name shows in the middle when you point at it),
    /// found at runtime from the game's own items, pieces and status effects, with text when none is found.
    /// The middle shows only the pointed slice's name; what it does is on a strip under the wheel.
    /// </summary>
    internal partial class CompanionWheel : UiWindow<CompanionWheel>
    {
        private class Slice
        {
            public string Label, Tip, Icon;
            public Action Run;
            public bool Sub, Current, Dim;
        }

        /// <summary>Places on every page, clockwise from the top.</summary>
        private const int Slots = 8;
        private const int N = 0, NE = 1, E = 2, SE = 3, S = 4, SW = 5, W = 6, NW = 7;

        // Sizes of the wheel, in the canvas's units.
        private const float OuterR = 250f, InnerR = 100f, CenterR = 90f, LabelR = 176f;
        private const float GapDeg = 1.6f;
        private const float LabelW = 124f, LabelH = 92f, IconSize = 58f;
        // the game icon each order shows, with fallbacks after '|' (see VillagerIcons.Find). Orders that are
        // easy to mix up get pictures that look nothing alike: Wait is a stool, Break off a dandelion, Do as I do an axe.
        private const string IcoFollow = VillagerIcons.Follow;
        private const string IcoWait = VillagerIcons.Wait;
        private const string IcoWork = VillagerIcons.WorkHere;
        private const string IcoAttack = "SpearBronze|SpearFlint";
        private const string IcoBreakOff = VillagerIcons.Stop; // a raised shield
        private const string IcoFormation = "piece:stake_wall|piece:piece_sharpstakes";
        private const string IcoMore = null;   // shows its name: no game picture says "more"
        private const string IcoGather = "piece:fire_pit|Torch";
        private const string IcoCallBack = "piece:portal_wood|piece:portal";
        private const string IcoMimic = "AxeStone|AxeFlint";
        private const string IcoPack = "piece:piece_chest_wood|piece:piece_chest";
        private const string IcoHelpUp = "se:Rested|piece:bed";
        private const string IcoHire = "Coins";
        private const string IcoErrand = "TrophyBoar";
        private const string IcoLeave = "piece:wood_door";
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

        private Villager m_aimed;
        private Character m_target;      // what you were looking at when the wheel opened
        private RectTransform m_wheel;
        private Image m_hubDisc, m_hubRim;
        private Text m_centerTitle;
        private Text m_centerTip;      // on the strip under the wheel, not in the middle
        private GameObject m_tipBox;
        private const float TipW = 560f, TipH = 54f;
        private string m_title = "";
        private Action m_back;           // the middle, right-click and Backspace on this page; null on the main page
        private Action m_hub;            // the middle on the main page: the looked-at villager's orders, if any
        private string m_hubTip = "";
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
            Villager wanderer = aimed != null && aimed.OnWandererPage ? aimed : null; // hire them, or send them away
            if (aimed != null && (!aimed.IsMine(p) || aimed.CurrentMode == Villager.Mode.Wild)) aimed = null;
            List<Villager> group = Companions(p);
            if (group.Count == 0 && aimed == null && wanderer == null && !Party.Any(p))
            {
                p.Message(MessageHud.MessageType.Center, "None of your companions are with you");
                return;
            }
            CompanionWheel w = Ready();
            if (w == null) return;
            w.m_aimed = aimed;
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
                if (wanderer != null) w.ShowWanderer(wanderer); else w.ShowMain();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: the companion wheel failed to show: " + e);
                w.Hide();
                return;
            }
            MarkShown(w);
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
            m_aimed = null;
            m_target = null;
            m_back = null;
            m_hub = null;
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
        /// right-click and Backspace go (null on the main page); hub is what the middle does on the main page.</summary>
        private void Show(string title, Slice[] page, Action back, Action hub, string hubTip)
        {
            m_title = title;
            m_back = back;
            m_hub = hub;
            m_hubTip = hubTip ?? "";
            for (int i = 0; i < Slots; i++)
            {
                Slice s = i < page.Length ? page[i] : null;
                m_page[i] = s;
                SliceView sv = m_views[i];
                bool on = s != null;
                if (sv.Label.activeSelf != on) sv.Label.SetActive(on);
                if (sv.Badge.activeSelf != on) sv.Badge.SetActive(on);
                if (!on) continue;
                // a slice with a game icon shows only the icon (its name shows in the middle when you point at
                // it); one whose icon isn't found shows its name, as before.
                Sprite icon = VillagerIcons.Find(s.Icon);
                sv.Icon.sprite = icon;
                sv.Icon.gameObject.SetActive(icon != null);
                string now = s.Current ? UiKit.Col(UiKit.HexOrange, $"<size={UiKit.SizeSmall - 2}>now</size>") : "";
                if (icon != null)
                {
                    UiKit.Place(sv.Text.gameObject, 0f, IconSize + 8f, LabelW, LabelH - IconSize - 8f);
                    sv.Text.text = s.Sub ? (now.Length > 0 ? now + "  " : "") + UiKit.Col(UiKit.HexDim, "more >") : now;
                    sv.Text.alignment = TextAnchor.UpperCenter;
                }
                else
                {
                    UiKit.Place(sv.Text.gameObject, 0f, 14f, LabelW, 64f);
                    sv.Text.text = s.Label + (now.Length > 0 ? "\n" + now : "");
                    sv.Text.alignment = TextAnchor.MiddleCenter;
                }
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
                sv.Text.color = hot ? Color.white : s.Dim ? UiKit.Dim : UiKit.Beige;
                sv.Icon.transform.localScale = hot ? new Vector3(1.15f, 1.15f, 1f) : Vector3.one;
                sv.Icon.color = s.Dim && !hot ? DimIcon : Color.white;
            }
            m_hubDisc.color = hub && (m_back != null || m_hub != null) ? HubHot : HubColor;
            m_hubRim.color = new Color(UiKit.Orange.r, UiKit.Orange.g, UiKit.Orange.b, hub ? 0.9f : 0.5f);
            if (i >= 0 && m_page[i] != null)
            {
                m_centerTitle.text = m_page[i].Label;
                m_centerTip.text = m_page[i].Tip;
            }
            else
            {
                m_centerTitle.text = m_title;
                m_centerTip.text = hub ? HubTip() : UiKit.Col(UiKit.HexDim, m_sticky ? "Click a slice or press its number" : "Point at a slice and let go");
            }
            bool tip = !string.IsNullOrEmpty(m_centerTip.text);
            if (m_tipBox.activeSelf != tip) m_tipBox.SetActive(tip);
        }

        /// <summary>What clicking the middle does now.</summary>
        private string HubTip()
        {
            if (m_back != null) return "Click here to go back";
            if (m_hub != null) return m_hubTip;
            return UiKit.Col(UiKit.HexDim, m_sticky ? "Click here to close" : "Let go here to close");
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
            if (m_hub != null)
            {
                Action open = m_hub;
                try { open(); } catch (Exception e) { Plugin.Log.LogWarning("Villagers: a wheel page failed: " + e); Close(); return; }
                m_sticky = true;
                Hot(-1, false);
                return;
            }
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
            try { s.Run(); }
            catch (Exception e) { Plugin.Log.LogWarning("Villagers: a wheel slice failed: " + e); }
            if (Shown != this) return;               // the slice closed the wheel itself (Open pack)
            if (s.Sub) { m_sticky = true; Hot(-1, false); }
            else Close();
        }

        private static Slice Do(string label, string tip, string icon, Action run) => new Slice { Label = label, Tip = tip, Icon = icon, Run = run };
        private static Slice Sub(string label, string tip, string icon, Action show) => new Slice { Label = label + " >", Tip = tip, Icon = icon, Run = show, Sub = true };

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
                if (v.IsDown) sb.Append("<color=").Append(UiKit.HexRed).Append(">knocked out, ").Append(Mathf.RoundToInt(KnockOut.SecondsLeft(v))).Append(" s</color>");
                Stances.Stance st = Stances.Of(v);
                if (st != Stances.Stance.Normal) { if (sb.Length > 0) sb.Append(", "); sb.Append(Stances.Name(st).ToLowerInvariant()); }
                Character tgt = Orders.AttackTarget(v);
                if (tgt != null)
                {
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append("<color=").Append(UiKit.HexOrange).Append(">after the ").Append(Localization.instance.Localize(tgt.m_name)).Append("</color>");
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
            if (group.Count == 0) m_statusMore.text = "None of your companions are with you.";
            else if (group.Count > m_rows.Length) m_statusMore.text = $"and {group.Count - m_rows.Length} more";
            else m_statusMore.text = "";
        }

        // ---------- pages ----------

        /// <summary>
        /// The main page, always in these places. Follow and Wait face each other top and bottom, Attack and
        /// Break off right and left, so the commonest orders sit straight up, down and across, where a flick lands best.
        /// </summary>
        private void ShowMain()
        {
            Player p = Player.m_localPlayer;
            List<Villager> group = Companions(p);
            var page = new Slice[Slots];

            page[N] = Do("Follow me", "Everyone with you follows you, the waiting ones too", IcoFollow, () =>
                Report(p, group, v => { v.RequestMode(p, Villager.Mode.Follow, true); return true; }, "follow you"));
            if (group.Count == 0) page[N] = Do("Form my party", FormTip, Party.Icon, () => Party.Form(p)); // nobody to order: call them here
            page[S] = Do("Wait here", "Everyone following you waits where they stand", IcoWait, () =>
                Report(p, group.Where(v => v.CurrentMode == Villager.Mode.Follow), v => { v.RequestMode(p, Villager.Mode.Wait, true); return true; }, "wait here"));
            bool inSettlement = SettlementBanner.FindCovering(p.transform.position) != null;
            Slice work = Do("Work here", inSettlement ? "Everyone with you starts work at the settlement you're in"
                                                       : "Stand inside a settlement stone's area first", IcoWork, () =>
            {
                if (SettlementBanner.FindCovering(p.transform.position) == null) { Say(p, "Stand inside a settlement stone's area first"); return; }
                Report(p, group, v => { v.RequestMode(p, Villager.Mode.Work, true); return true; }, "start work here");
            });
            page[SW] = inSettlement ? work : Do("Send home", HomeTip, IcoHome, () => SendHome.Ask(p, group)); // out adventuring

            string targetName = m_target != null ? Localization.instance.Localize(m_target.m_name) : "";
            Slice attack = Do("Attack my target", m_target != null ? $"Everyone with you goes after the {targetName} you're looking at" : "Look at a creature before you open the wheel (nothing in your sights now)", IcoAttack, () =>
            {
                ZNetView nv = m_target != null ? m_target.GetComponent<ZNetView>() : null;
                if (nv == null || !nv.IsValid()) { Say(p, "Nothing in your sights"); return; }
                ZDOID id = nv.GetZDO().m_uid;
                Report(p, group, v => Orders.Send(p, v, Orders.Cmd.Attack, Vector3.zero, id), $"attack the {targetName}");
            });
            attack.Dim = m_target == null;
            page[E] = attack;
            // drop the fight and come back to you for a while (unless something hits them up close).
            page[W] = Do("Break off", $"Everyone with you stops fighting and comes back to you for {VillagerConfig.BreakOffSeconds.Value:0} s, unless something hits them up close", IcoBreakOff, () =>
                Report(p, group, v => Orders.Send(p, v, Orders.Cmd.BreakOff, Vector3.zero, ZDOID.None), "break off"));
            // stances (Normal, Aggressive, Defensive, Passive).
            page[NE] = Sub("Stance", "Now: " + StanceSummary(group), StanceIcon(group), () => ShowStance(group, null));
            page[SE] = Sub("Formation", $"Now: {Formation.Choices[group.Count > 0 ? Orders.Form(group[0]) : 0]}", IcoFormation, () => ShowFormation());
            page[NW] = Sub("More", "Form my party, gather around me, summon, send home" + (VillagerConfig.MimicOrders.Value ? ", do as I do" : ""), IcoMore, () => ShowMore());

            Action hub = null;
            string hubTip = "";
            if (m_aimed != null)
            {
                Villager v = m_aimed;
                hub = () => ShowOne(v);
                hubTip = $"Click here for {v.VName}'s own orders";
            }
            string title = m_aimed != null ? m_aimed.VName : group.Count == 1 ? "1 companion with you" : $"{group.Count} companions with you";
            Show(title, page, null, hub, hubTip);
        }

        /// <summary>The orders used less often, which had made the main page shift about.</summary>
        private void ShowMore()
        {
            Player p = Player.m_localPlayer;
            List<Villager> group = Companions(p);
            var page = new Slice[Slots];
            page[N] = Do("Gather around me", "Everyone with you comes close for 20 s", IcoGather, () =>
            {
                int n = 0;
                foreach (Villager v in group)
                {
                    float a = n * 2.1f;
                    if (Orders.Send(p, v, Orders.Cmd.Gather, p.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.5f, ZDOID.None)) n++;
                }
                Say(p, n > 0 ? $"{n} gather around you" : "Nobody to gather");
            });
            page[NE] = Do("Form my party", FormTip, Party.Icon, () => Party.Form(p));
            page[S] = Do("Summon to me", $"Everyone following you is brought to your side at once, as {VillagerConfig.RecallKey.Value} does", IcoCallBack, () => Villager.RecallAll(p));
            page[SW] = Do("Send home", HomeTip, IcoHome, () => SendHome.Ask(p, group));
            // "Do as I do"
            if (VillagerConfig.MimicOrders.Value)
            {
                Slice mimic = Do(Mimic.On ? "Stop copying me" : "Do as I do",
                    Mimic.On ? "Your followers stop copying what you do" : "Chop, mine or pick something, and your followers do the same nearby",
                    IcoMimic, () => Mimic.Toggle(p));
                mimic.Current = Mimic.On;   // with the name off the slice, "now" shows it's on
                page[E] = mimic;
            }
            // get ready before setting out (in a settlement)
            bool inSettlement = SettlementBanner.FindCovering(p.transform.position) != null;
            Slice ready = Sub("Get ready", inSettlement ? "Mend gear, fill quivers, pack meads and food from the settlement" : "Stand inside a settlement stone's area first",
                IcoReady, () => ShowReady());
            ready.Dim = !inSettlement;
            page[W] = ready;
            Show("More orders", page, () => ShowMain(), null, null);
        }

        private static string FormTip => $"Brings every companion you've marked (the wolf's head on their panel) to you, wherever they are, as {VillagerConfig.FormPartyKey.Value} does";
        private const string IcoHome = "piece:bed|piece:piece_bed02";
        private const string HomeTip = "Everyone with you goes straight back to their settlement and works there, however far it is";
        private const string IcoReady = "piece:forge|piece:piece_workbench";
        private static readonly string[] s_readyIcons = { "piece:piece_workbench", "MeadPoisonResist", "MeadFrostResist", "BarleyWine|MeadFireResist" };

        /// <summary>Where you're headed, for the resistance meads.</summary>
        private void ShowReady()
        {
            Player p = Player.m_localPlayer;
            List<Villager> group = Companions(p);
            var page = new Slice[Slots];
            int[] at = { N, W, E, S };
            for (int i = 0; i < 4; i++)
            {
                int biome = i;
                string tip = i == 0 ? "Mend, arrows, healing meads, food" : $"Also resistance meads for {Villager.ReadyNames[i]}";
                page[at[i]] = Do(Villager.ReadyNames[i], tip, s_readyIcons[i], () =>
                {
                    if (SettlementBanner.FindCovering(p.transform.position) == null) { Say(p, "Stand inside a settlement stone's area first"); return; }
                    Report(p, group.Where(v => v.CurrentMode == Villager.Mode.Follow),
                        v => Orders.Send(p, v, Orders.Cmd.GetReady, new Vector3(biome, 0f, 0f), ZDOID.None), "get ready");
                    Hugin.Tip(Hugin.Ready);
                });
            }
            Show("Get ready for", page, () => ShowMore(), null, null);
        }

        private void ShowFormation()
        {
            Player p = Player.m_localPlayer;
            List<Villager> group = Companions(p);
            int cur = group.Count > 0 ? Orders.Form(group[0]) : 0;
            string[] tips =
            {
                "Picks for you: single file on paths and indoors, a wedge in the open, a ring when you stop",
                "Two lines behind you, spreading out", "Single file behind you", "A ring around you",
                "A wide line behind you, 3.5 m apart"
            };
            // Auto on top, the four shapes round it.
            int[] places = { N, NE, SE, SW, NW };
            var page = new Slice[Slots];
            for (int i = 0; i < Formation.Choices.Length && i < places.Length; i++)
            {
                int f = i;
                Slice s = Do(Formation.Choices[i], i < tips.Length ? tips[i] : "", null, () =>
                    Report(p, group.Where(v => v.CurrentMode == Villager.Mode.Follow), v => Orders.Set(p, v, Orders.K_Form, f), "keep the formation: " + Formation.Choices[f].ToLower()));
                s.Current = i == cur;
                page[places[i]] = s;
            }
            Show("Formation", page, () => ShowMain(), null, null);
        }

        private static string StanceSummary(List<Villager> group)
        {
            if (group.Count == 0) return Stances.Name(Stances.Stance.Normal);
            Stances.Stance first = Stances.Of(group[0]);
            return group.All(v => Stances.Of(v) == first) ? Stances.Name(first) : "mixed";
        }

        private static string StanceIcon(List<Villager> group) =>
            Stances.Icons[group.Count > 0 ? (int)Stances.Of(group[0]) : 0];

        /// <summary>The stance page, for everyone with you or (one set) for one villager. The four
        /// stances straight up, right, down and left.</summary>
        private void ShowStance(List<Villager> group, Villager one)
        {
            Player p = Player.m_localPlayer;
            List<Villager> who = one != null ? new List<Villager> { one } : group;
            int[] places = { N, E, S, W };
            var page = new Slice[Slots];
            for (int i = 0; i < Stances.Count && i < places.Length; i++)
            {
                Stances.Stance st = (Stances.Stance)i;
                Slice s = Do(Stances.Names[i], Stances.Tips[i], Stances.Icons[i], () =>
                {
                    if (one != null)
                    {
                        if (Orders.Set(p, one, Stances.K_Stance, (int)st)) Say(p, $"{one.VName}: {Stances.Name(st).ToLowerInvariant()}");
                    }
                    else Report(p, who, v => Orders.Set(p, v, Stances.K_Stance, (int)st), "take the " + Stances.Name(st).ToLowerInvariant() + " stance");
                });
                s.Current = who.Count > 0 && who.All(v => Stances.Of(v) == st);
                page[places[i]] = s;
            }
            if (one != null) Show($"{one.VName}'s stance", page, () => ShowOne(one), null, null);
            else Show("Stance", page, () => ShowMain(), null, null);
        }

        /// <summary>One villager's orders. In the same places as the main page's where they mean the same.</summary>
        private void ShowOne(Villager v)
        {
            Player p = Player.m_localPlayer;
            var page = new Slice[Slots];
            page[N] = Do("Follow", $"{v.VName} follows you", IcoFollow, () => { v.RequestMode(p, Villager.Mode.Follow); Say(p, $"{v.VName} follows you"); });
            page[S] = Do("Wait", $"{v.VName} waits here", IcoWait, () => { v.RequestMode(p, Villager.Mode.Wait); Say(p, $"{v.VName} waits here"); });
            page[SW] = SettlementBanner.FindCovering(v.transform.position) != null
                ? Do("Work here", $"{v.VName} works at the settlement they stand in", IcoWork, () => v.RequestMode(p, Villager.Mode.Work))
                : Do("Send home", $"{v.VName} goes straight back to their settlement and works there", IcoHome, () => SendHome.Ask(p, new[] { v }));
            page[NE] = Sub("Stance", $"Now: {Stances.Name(Stances.Of(v))}", Stances.Icons[(int)Stances.Of(v)], () => ShowStance(null, v));
            page[SE] = Sub("Role", $"Now: {CombatRole.Label(v)}", RoleIcon(CombatRole.Chosen(v)), () => ShowRoles(v));
            page[NW] = Do("Open pack", $"Look in {v.VName}'s pack", IcoPack, () => { Close(); v.OpenPackFor(p); });
            bool hunting = Orders.AttackTarget(v) != null;
            Slice stop = Do("Stop attacking", hunting ? "Forget the creature you pointed at" : $"{v.VName} isn't after anything now", IcoBreakOff, () =>
            {
                if (Orders.AttackTarget(v) == null) { Say(p, $"{v.VName} isn't after anything"); return; }
                Orders.Send(p, v, Orders.Cmd.ClearAttack, Vector3.zero, ZDOID.None);
            });
            stop.Dim = !hunting;
            page[E] = stop;
            // Knocked out: help them up. Otherwise the same place gives them a healing mead.
            if (v.IsDown) page[W] = Do("Help up", $"Helps {v.VName} back on their feet", IcoHelpUp, () => PlayerHelpUp.Begin(p, v));
            else page[W] = Do("Drink a healing mead", "Drinks one now if they carry one and aren't at full health", IcoMead, () =>
            {
                if (Orders.Send(p, v, Orders.Cmd.DrinkHeal, Vector3.zero, ZDOID.None)) Say(p, $"{v.VName} reaches for a healing mead");
            });
            Show(v.VName, page, () => ShowMain(), null, null);
        }

        private static string LeaveTip(Villager v) => v.IsLeaving ? $"{v.VName} is already leaving" : $"{v.VName} walks off and won't be back";

        private static string ErrandTip(Villager v) => $"{Errands.Describe(Errands.Of(v))}, for {HiringConfig.Current.QuestDiscount}% off their price";

        /// <summary>A wanderer you're looking at: hire them, take on their errand or tell them to leave.</summary>
        private void ShowWanderer(Villager v)
        {
            if (!v || !v.IsValid) { Close(); return; }
            Player p = Player.m_localPlayer;
            var page = new Slice[Slots];
            if (v.IsDown) page[N] = Do("Help up", $"Helps {v.VName} back on their feet", IcoHelpUp, () => PlayerHelpUp.Begin(p, v));
            else
            {
                page[N] = Do("Hire", $"{v.VName} joins you for {Errands.Cost(v, p)} coins", IcoHire, () => v.HireFromWheel(p));
                if (Errands.Of(v).Valid) page[E] = Do("Their errand", ErrandTip(v), IcoErrand, () => Errands.TakeOn(v, p));
                Slice leave = Do("Tell them to leave", LeaveTip(v), IcoLeave, () => v.AskToLeave(p));
                leave.Dim = v.IsLeaving;
                page[S] = leave;
            }
            if (Companions(p).Count > 0) page[W] = Sub("Your companions", "Orders for everyone with you", IcoFollow, () => ShowMain());
            Show($"{v.VName}, a wanderer", page, null, null, null);
        }

        private void ShowRoles(Villager v)
        {
            Player p = Player.m_localPlayer;
            CombatRole.Role cur = CombatRole.Chosen(v);
            bool auto = CombatRole.IsAuto(v);
            string[] tips =
            {
                "Up close with the best melee weapon", "Shield up, draws enemies off you and the others",
                "Keeps its distance with a bow or crossbow", "Casts with a staff, using eitr from food",
                "Stays back, hands out healing meads and heals with a staff"
            };
            int[] places = { N, NE, SE, SW, NW };
            var page = new Slice[Slots];
            for (int i = 0; i < CombatRole.Count && i < places.Length; i++)
            {
                CombatRole.Role r = (CombatRole.Role)i;
                Slice s = Do(CombatRole.Name(r), i < tips.Length ? tips[i] : "", RoleIcon(r), () => { v.RequestRole(p, r); Say(p, $"{v.VName}: {CombatRole.Name(r)}"); });
                s.Current = r == cur && !auto;
                page[places[i]] = s;
            }
            if (VillagerConfig.AutoRole.Value)
            {
                // Auto, the role their gear suits (now: the one shown).
                Slice a = Do("Auto", $"Picks the role from what they carry (now {CombatRole.Name(CombatRole.AutoPick(v))})",
                    RoleIcon(CombatRole.AutoPick(v)), () => { v.RequestAutoRole(p); Say(p, $"{v.VName}: Auto"); });
                a.Current = auto;
                page[S] = a;
            }
            Show($"{v.VName}'s role", page, () => ShowOne(v), null, null);
        }

        /// <summary>The game item that stands for each role on the wheel.</summary>
        private static string RoleIcon(CombatRole.Role r)
        {
            switch (r)
            {
                case CombatRole.Role.Tank: return "ShieldBanded";
                case CombatRole.Role.Archer: return "BowFineWood";
                case CombatRole.Role.Mage: return "StaffFireball";
                case CombatRole.Role.Healer: return "MeadHealthMedium";
                default: return "SwordIron";
            }
        }

        // ---------- helpers ----------

        private static void Say(Player p, string s) => p.Message(MessageHud.MessageType.Center, s);

        private static void Report(Player p, IEnumerable<Villager> who, Func<Villager, bool> act, string what)
        {
            int n = 0;
            foreach (Villager v in who.ToList())
                if (act(v)) n++;
            Say(p, n == 0 ? "Nobody with you to tell" : n == 1 ? $"1 companion will {what}" : $"{n} companions will {what}");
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
