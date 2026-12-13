using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// Phase 9: the companion wheel. Hold the wheel key (T), point at a slice and let go. A slice ending in ">" opens
    /// more slices; the wheel then stays open until you click one (or press the key again). Look at one of your
    /// villagers before you open it to get slices for that villager alone.
    /// "With you" means your followers, plus your villagers waiting within WheelReach (40 m). Workers aren't on it:
    /// the settlement panel is for them.
    /// 0.13.0 drew it as a real wheel: round slices that light up orange under the mouse, item icons on the slices,
    /// the slice's name and tip in the middle, and a wood panel below with each villager's health, stamina and eitr
    /// bars. The slice under the mouse is picked by the mouse's direction from the middle, so you don't have to land
    /// on the slice itself; the small circle in the middle picks nothing. What each slice does is unchanged.
    /// </summary>
    internal class CompanionWheel : MonoBehaviour
    {
        private class Slice
        {
            public string Label, Tip, Icon;
            public Action Run;
            public bool Sub, Current, Dim;
        }

        // Sizes of the wheel, in the canvas's units.
        private const float OuterR = 280f, InnerR = 112f, CenterR = 100f, LabelR = 197f;
        private const float GapDeg = 1.6f;
        private const float WheelY = 70f;
        private const int StatusRows = 6;

        private static readonly Color SliceColor = new Color(0.20f, 0.14f, 0.09f, 0.90f);
        private static readonly Color SliceCurrent = new Color(0.38f, 0.26f, 0.13f, 0.94f);
        private static readonly Color SliceHot = new Color(0.93f, 0.58f, 0.20f, 0.96f);

        private static CompanionWheel s_open;
        public static bool IsOpen => s_open != null;
        private static CompanionWheel s_built;   // 0.51.0: the one wheel, kept hidden between uses
        public static bool IsBuilt => s_built != null;

        private const float StatusW = 820f, StatusRowH = 30f, StatusTop = 46f;

        /// <summary>0.51.0: one slice's pieces, kept and reused when the wheel shows other slices.</summary>
        private class SliceView
        {
            public Image Fill;
            public GameObject Label;
            public Image Icon;
            public Text Text;
        }
        private readonly List<SliceView> m_views = new List<SliceView>();
        private Transform m_fillsRoot, m_labelsRoot;
        private RectTransform m_statusPanel, m_statusMoreRt;
        private int m_statusShown = -1;

        private Villager m_aimed;
        private Character m_target;      // what you were looking at when the wheel opened
        private List<Slice> m_slices = new List<Slice>();
        private readonly List<Image> m_sliceImages = new List<Image>();
        private readonly List<Text> m_sliceTexts = new List<Text>();
        private readonly List<Image> m_sliceIcons = new List<Image>();
        private RectTransform m_wheel;
        private Transform m_slicesRoot;
        private Text m_centerTitle;
        private Text m_centerTip;
        private string m_title = "";
        private int m_hot = -1;
        private bool m_sticky;
        private float m_refreshAt;
        private StatusRow[] m_rows;
        private Text m_statusMore;

        // ---------- key ----------

        /// <summary>Every frame from the plugin. blocked = another window or the chat is open.</summary>
        public static void KeyTick(Player p, bool blocked)
        {
            KeyboardShortcut key = VillagerConfig.WheelKey.Value;
            if (s_open == null)
            {
                if (!blocked && VillagerConfig.CompanionWheel.Value && key.IsDown()) Open(p);
                return;
            }
            if (s_open.m_sticky) { if (key.IsDown()) Close(); return; }
            if (key.IsUp() || BepInEx.UnityInput.Current.GetKeyUp(key.MainKey)) s_open.Release(); // 0.80.0: letting go of the letter is enough
        }

        private static void Open(Player p)
        {
            Villager aimed = Villager.FromHover(p);
            if (aimed != null && (!aimed.IsMine(p) || aimed.CurrentMode == Villager.Mode.Wild)) aimed = null;
            List<Villager> group = Companions(p);
            if (group.Count == 0 && aimed == null)
            {
                p.Message(MessageHud.MessageType.Center, "None of your villagers are with you");
                return;
            }
            CompanionWheel w = Ready();
            if (w == null) return;
            w.m_aimed = aimed;
            w.m_sticky = false;
            w.m_hot = -1;
            w.m_refreshAt = 0f;
            w.gameObject.SetActive(true);
            UiKit.Front(w.gameObject);
            try
            {
                w.m_target = FindTarget(p);
                w.ShowMain();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: the companion wheel failed to show: " + e);
                w.Drop();
                return;
            }
            s_open = w;
            UiKit.Block(true);
        }

        /// <summary>
        /// 0.51.0: the wheel itself. With BuildWindowsOnce on it is built once (or ahead of time, see WindowCache) and
        /// kept hidden between uses; opening it only fills in the slices and the companions. Built again only if the
        /// game rebuilt the canvas it sits on. Off: built fresh each time, as before.
        /// </summary>
        private static CompanionWheel Ready()
        {
            Transform root = UiKit.Root;
            if (root == null) return null;
            bool keep = VillagerConfig.UiBuildOnce.Value;
            if (s_built != null && keep && s_built.transform.parent == root) return s_built;
            if (s_built != null) { Destroy(s_built.gameObject); s_built = null; }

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
            UiKit.WheelBuilds++;
            if (keep) s_built = w;
            return w;
        }

        /// <summary>0.51.0: builds the wheel ahead of time, hidden, so the first press doesn't hitch.</summary>
        public static void Prewarm()
        {
            if (s_open == null && s_built == null && VillagerConfig.UiBuildOnce.Value) Ready();
        }

        public static void Close()
        {
            if (s_open == null) return;
            CompanionWheel w = s_open;
            s_open = null;
            UiKit.Block(false);
            if (w) w.Drop();
        }

        /// <summary>Hides the kept wheel, or throws away one built just for this use.</summary>
        private void Drop()
        {
            if (VillagerConfig.UiBuildOnce.Value && s_built == this)
            {
                m_aimed = null;
                m_target = null;
                gameObject.SetActive(false);
                return;
            }
            if (s_built == this) s_built = null;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (s_built == this) s_built = null;
            if (s_open == this) { s_open = null; UiKit.Block(false); }
        }

        private void Update()
        {
            Player p = Player.m_localPlayer;
            if (p == null || p.IsDead() || Menu.IsVisible() || InventoryGui.IsVisible()) { Close(); return; }
            if (Time.time < m_refreshAt) return;
            m_refreshAt = Time.time + 0.5f;
            try { RefreshStatus(p); } catch (Exception e) { VLog.Once("wheel-status", "companion wheel status: " + e.Message); }
        }

        // ---------- who ----------

        internal static List<Villager> Companions(Player p)
        {
            float reach = VillagerConfig.WheelReach.Value;
            Vector3 me = p.transform.position;
            return Villager.Instances.Where(v => v && v.IsValid && v.IsMine(p)
                    && (v.CurrentMode == Villager.Mode.Follow
                        || (v.CurrentMode == Villager.Mode.Wait && Vector3.Distance(v.transform.position, me) <= reach)))
                .OrderBy(v => v.Zdo.m_uid.ID).ToList();
        }

        /// <summary>The creature nearest the middle of your view, within reach and in plain sight.</summary>
        private static Character FindTarget(Player p)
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

        private void Build()
        {
            var wheelGo = new GameObject("wheel", typeof(RectTransform));
            wheelGo.transform.SetParent(transform, false);
            m_wheel = UiKit.PlaceCentered(wheelGo, 0f, WheelY, OuterR * 2f, OuterR * 2f);
            Transform wt = wheelGo.transform;

            // A soft shadow, an orange rim, then the slices on top.
            Disc(wt, UiKit.Ring(0.36f), OuterR + 16f, new Color(0f, 0f, 0f, 0.45f));
            Disc(wt, UiKit.Ring(0.97f), OuterR + 6f, new Color(UiKit.Orange.r, UiKit.Orange.g, UiKit.Orange.b, 0.55f));
            m_slicesRoot = new GameObject("slices", typeof(RectTransform)).transform;
            m_slicesRoot.SetParent(wt, false);
            UiKit.Fill(m_slicesRoot.gameObject);
            // 0.51.0: the fills, then every slice's icon and name above them, so a reused slice never covers a label.
            m_fillsRoot = new GameObject("fills", typeof(RectTransform)).transform;
            m_fillsRoot.SetParent(m_slicesRoot, false);
            UiKit.Fill(m_fillsRoot.gameObject);
            m_labelsRoot = new GameObject("labels", typeof(RectTransform)).transform;
            m_labelsRoot.SetParent(m_slicesRoot, false);
            UiKit.Fill(m_labelsRoot.gameObject);

            // The middle: a dark disc with its own thin rim, and the slice's name and tip.
            Disc(wt, UiKit.Ring(0.93f), CenterR + 5f, new Color(UiKit.Orange.r, UiKit.Orange.g, UiKit.Orange.b, 0.5f));
            Disc(wt, UiKit.Ring(0f), CenterR, new Color(0.09f, 0.065f, 0.045f, 0.94f));
            var titleGo = new GameObject("title", typeof(RectTransform));
            titleGo.transform.SetParent(wt, false);
            UiKit.PlaceCentered(titleGo, 0f, 34f, CenterR * 1.7f, 50f);
            m_centerTitle = UiKit.Setup(titleGo, "", UiKit.SizeBody + 1, TextAnchor.LowerCenter);
            m_centerTitle.color = UiKit.Orange;
            var tipGo = new GameObject("tip", typeof(RectTransform));
            tipGo.transform.SetParent(wt, false);
            UiKit.PlaceCentered(tipGo, 0f, -26f, CenterR * 1.75f, 112f);
            m_centerTip = UiKit.Setup(tipGo, "", UiKit.SizeSmall - 1, TextAnchor.UpperCenter);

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

        private void Show(string title, List<Slice> slices)
        {
            m_title = title;
            m_slices = slices;
            m_hot = -1;
            m_sliceImages.Clear();
            m_sliceTexts.Clear();
            m_sliceIcons.Clear();

            // 0.51.0: the slices' pieces are kept and filled in again; only a page with more slices than ever before
            // makes new ones, and spare ones are hidden.
            int n = Mathf.Max(1, slices.Count);
            float step = 360f / n;
            for (int i = 0; i < slices.Count; i++)
            {
                Slice s = slices[i];
                SliceView sv = i < m_views.Count ? m_views[i] : NewView();

                // The slice: a ring filled clockwise from the top for its share, turned to its place.
                Image img = sv.Fill;
                if (!img.gameObject.activeSelf) img.gameObject.SetActive(true);
                img.fillAmount = Mathf.Clamp01((step - GapDeg) / 360f);
                float start = i * step - step / 2f + GapDeg / 2f;
                img.rectTransform.localEulerAngles = new Vector3(0f, 0f, -start);
                m_sliceImages.Add(img);

                // Its icon and name, upright, in the middle of the slice.
                float a = i * step * Mathf.Deg2Rad;          // clockwise from the top
                if (!sv.Label.activeSelf) sv.Label.SetActive(true);
                UiKit.PlaceCentered(sv.Label, Mathf.Sin(a) * LabelR, Mathf.Cos(a) * LabelR, 132f, 96f);
                Sprite icon = UiKit.ItemIcon(s.Icon);
                sv.Icon.sprite = icon;
                sv.Icon.gameObject.SetActive(icon != null);
                m_sliceIcons.Add(sv.Icon);
                if (icon != null) UiKit.Place(sv.Text.gameObject, 0f, 46f, 132f, 48f);
                else UiKit.Place(sv.Text.gameObject, 0f, 14f, 132f, 68f);
                sv.Text.text = s.Label + (s.Current ? "\n" + UiKit.Col(UiKit.HexOrange, $"<size={UiKit.SizeSmall - 3}>now</size>") : "");
                sv.Text.alignment = icon != null ? TextAnchor.UpperCenter : TextAnchor.MiddleCenter;
                m_sliceTexts.Add(sv.Text);
            }
            for (int i = slices.Count; i < m_views.Count; i++)
            {
                if (m_views[i].Fill.gameObject.activeSelf) m_views[i].Fill.gameObject.SetActive(false);
                if (m_views[i].Label.activeSelf) m_views[i].Label.SetActive(false);
            }
            Hot(-1);
            Player p = Player.m_localPlayer;
            if (p != null) { try { RefreshStatus(p); } catch { } }
        }

        /// <summary>0.51.0: one more slice's pieces, made once and kept.</summary>
        private SliceView NewView()
        {
            var sv = new SliceView();
            Image img = Disc(m_fillsRoot, UiKit.Ring(InnerR / OuterR), OuterR, SliceColor);
            img.gameObject.name = "slice";
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = true;
            sv.Fill = img;
            var lab = new GameObject("label", typeof(RectTransform));
            lab.transform.SetParent(m_labelsRoot, false);
            UiKit.PlaceCentered(lab, 0f, 0f, 132f, 96f);
            sv.Label = lab;
            sv.Icon = UiKit.Icon(lab.transform, null, 66f - 21f, 2f, 42f);
            var tgo = new GameObject("text", typeof(RectTransform));
            tgo.transform.SetParent(lab.transform, false);
            UiKit.Place(tgo, 0f, 14f, 132f, 68f);
            sv.Text = UiKit.Setup(tgo, "", UiKit.SizeSmall, TextAnchor.MiddleCenter);
            sv.Text.verticalOverflow = VerticalWrapMode.Overflow;
            m_views.Add(sv);
            return sv;
        }

        private void Hot(int i)
        {
            m_hot = i;
            for (int k = 0; k < m_sliceImages.Count; k++)
            {
                bool hot = k == i;
                Slice s = m_slices[k];
                m_sliceImages[k].color = hot ? SliceHot : s.Current ? SliceCurrent : SliceColor;
                m_sliceTexts[k].color = hot ? Color.white : s.Dim ? UiKit.Dim : UiKit.Beige;
                Image ic = m_sliceIcons[k];
                ic.transform.localScale = hot ? new Vector3(1.15f, 1.15f, 1f) : Vector3.one;
                ic.color = s.Dim && !hot ? new Color(1f, 1f, 1f, 0.5f) : Color.white;
            }
            if (i >= 0 && i < m_slices.Count)
            {
                m_centerTitle.text = m_slices[i].Label;
                m_centerTip.text = m_slices[i].Tip;
            }
            else
            {
                m_centerTitle.text = m_title;
                m_centerTip.text = UiKit.Col(UiKit.HexDim, m_sticky ? "Click a slice" : "Point at a slice and let go");
            }
        }

        /// <summary>The slice the mouse points to, by its direction from the middle; none inside the middle circle.</summary>
        internal void PointerAt(Vector2 screen, Camera cam)
        {
            if (m_wheel == null || m_slices.Count == 0) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(m_wheel, screen, cam, out Vector2 local)) return;
            int idx = -1;
            if (local.magnitude >= CenterR * 0.8f)
            {
                float step = 360f / m_slices.Count;
                float deg = Mathf.Atan2(local.x, local.y) * Mathf.Rad2Deg;   // clockwise from the top
                if (deg < 0f) deg += 360f;
                idx = Mathf.FloorToInt((deg + step / 2f) / step) % m_slices.Count;
            }
            if (idx != m_hot) Hot(idx);
        }

        internal void PointerClick(Vector2 screen, Camera cam, PointerEventData.InputButton button)
        {
            if (button != PointerEventData.InputButton.Left) return;
            PointerAt(screen, cam);
            if (m_hot >= 0) Run(m_hot);
        }

        private void Release()
        {
            if (m_hot >= 0) Run(m_hot);
            else if (!m_sticky) Close();
        }

        private void Run(int i)
        {
            if (i < 0 || i >= m_slices.Count) return;
            Slice s = m_slices[i];
            try { s.Run(); }
            catch (Exception e) { Plugin.Log.LogWarning("Villagers: a wheel slice failed: " + e); }
            if (s.Sub) { m_sticky = true; Hot(-1); }
            else Close();
        }

        private static Slice Do(string label, string tip, string icon, Action run) => new Slice { Label = label, Tip = tip, Icon = icon, Run = run };
        private static Slice Sub(string label, string tip, string icon, Action show) => new Slice { Label = label + " >", Tip = tip, Icon = icon, Run = show, Sub = true };
        private static Slice Back(string tip, Action show) => new Slice { Label = "< Back", Tip = tip, Run = show, Sub = true };

        // ---------- the companions panel ----------

        private class StatusRow
        {
            public GameObject Root;
            public Text Name, Flags;
            public UiKit.Bar Health, Stamina, Eitr;
        }

        private void BuildStatus(int rows)
        {
            const float w = StatusW, rowH = StatusRowH, top = StatusTop;
            float h = top + rows * rowH + 34f;
            float y = WheelY - OuterR - 30f - h / 2f;
            GameObject panel = UiKit.WoodPanel(transform, "companions", 0f, y, w, h, false);
            m_statusPanel = panel.GetComponent<RectTransform>();
            m_statusShown = rows;
            Transform t = panel.transform;

            UiKit.Heading(t, "With you", 24f, 12f, 200f, UiKit.SizeBody + 1);
            string[] caps = { "Health", "Stamina", "Eitr" };
            float[] capX = { 250f, 400f, 520f };
            for (int i = 0; i < caps.Length; i++)
            {
                Text c = UiKit.Label(t, caps[i], capX[i], 18f, 110f, 22f, UiKit.SizeSmall - 2);
                c.color = UiKit.Dim;
            }

            m_rows = new StatusRow[rows];
            for (int i = 0; i < rows; i++)
            {
                float ry = top + i * rowH;
                var r = new StatusRow();
                r.Root = UiKit.Group(t, 0f, ry, w, rowH).gameObject;
                r.Name = UiKit.Label(r.Root.transform, "", 24f, 4f, 220f, 24f, UiKit.SizeSmall);
                r.Health = new UiKit.Bar(r.Root.transform, 250f, 9f, 136f, 12f, UiKit.HealthColor(1f));
                r.Stamina = new UiKit.Bar(r.Root.transform, 400f, 9f, 106f, 12f, UiKit.StaminaColor);
                r.Eitr = new UiKit.Bar(r.Root.transform, 520f, 9f, 106f, 12f, UiKit.EitrColor);
                r.Flags = UiKit.Label(r.Root.transform, "", 640f, 5f, w - 660f, 24f, UiKit.SizeSmall - 2);
                m_rows[i] = r;
            }
            m_statusMore = UiKit.Label(t, "", 24f, top + rows * rowH + 4f, w - 48f, 24f, UiKit.SizeSmall - 2);
            m_statusMore.color = UiKit.Dim;
            m_statusMoreRt = m_statusMore.GetComponent<RectTransform>();
        }

        /// <summary>0.51.0: the kept panel has room for every row; it is sized to the rows in use, as a fresh one was.</summary>
        private void SizeStatus(int rows)
        {
            m_statusShown = rows;
            if (m_statusPanel == null) return;
            float h = StatusTop + rows * StatusRowH + 34f;
            m_statusPanel.sizeDelta = new Vector2(StatusW, h);
            m_statusPanel.anchoredPosition = new Vector2(0f, WheelY - OuterR - 30f - h / 2f);
            if (m_statusMoreRt != null) m_statusMoreRt.anchoredPosition = new Vector2(24f, -(StatusTop + rows * StatusRowH + 4f));
        }

        private void RefreshStatus(Player p)
        {
            if (m_rows == null) return;
            List<Villager> group = Companions(p);
            int shown = Mathf.Clamp(group.Count, 1, m_rows.Length);
            if (shown != m_statusShown) SizeStatus(shown);
            for (int i = 0; i < m_rows.Length; i++)
            {
                StatusRow r = m_rows[i];
                bool on = i < group.Count;
                if (r.Root.activeSelf != on) r.Root.SetActive(on);
                if (!on) continue;
                Villager v = group[i];
                string mode = v.CurrentMode == Villager.Mode.Follow ? "following" : "waiting";
                string lvl = Leveling.On ? $"lv {Leveling.Level(v)}, " : ""; // 0.20.0
                r.Name.text = $"<b>{v.VName}</b> " + UiKit.Col(UiKit.HexDim, $"{lvl}{CombatRole.Name(CombatRole.Chosen(v))}, {mode}");

                float max = v.m_humanoid.GetMaxHealth();
                float hp = max > 0f ? v.m_humanoid.GetHealth() / max : 0f;
                r.Health.Set(hp, UiKit.HealthColor(hp));
                bool stam = VillagerConfig.Stamina.Value && v.m_food.MaxStamina > 0f;
                r.Stamina.Show(stam);
                if (stam) r.Stamina.Set(v.m_food.Stamina / v.m_food.MaxStamina, UiKit.StaminaColor);
                bool eitr = v.m_food.MaxEitr > 0f;
                r.Eitr.Show(eitr);
                if (eitr) r.Eitr.Set(v.m_food.Eitr / v.m_food.MaxEitr, UiKit.EitrColor);

                var flags = new List<string>();
                if (v.IsDown) flags.Add(UiKit.Col(UiKit.HexRed, $"knocked out, {KnockOut.SecondsLeft(v):0} s"));
                Stances.Stance st = Stances.Of(v); // 0.30.0
                if (st != Stances.Stance.Normal) flags.Add(Stances.Name(st).ToLowerInvariant());
                Character tgt = Orders.AttackTarget(v);
                if (tgt != null) flags.Add(UiKit.Col(UiKit.HexOrange, $"after the {Localization.instance.Localize(tgt.m_name)}"));
                r.Flags.text = string.Join(", ", flags);
            }
            if (group.Count == 0) m_statusMore.text = "None of your villagers are with you.";
            else if (group.Count > m_rows.Length) m_statusMore.text = $"and {group.Count - m_rows.Length} more";
            else m_statusMore.text = "";
        }

        // ---------- pages ----------

        private void ShowMain()
        {
            Player p = Player.m_localPlayer;
            var list = new List<Slice>();
            List<Villager> group = Companions(p);

            list.Add(Do("Follow me", "Everyone with you follows you, the waiting ones too", null, () =>
                Report(p, group, v => { v.RequestMode(p, Villager.Mode.Follow, true); return true; }, "follow you")));
            list.Add(Do("Wait here", "Everyone following you waits where they stand", null, () =>
                Report(p, group.Where(v => v.CurrentMode == Villager.Mode.Follow), v => { v.RequestMode(p, Villager.Mode.Wait, true); return true; }, "wait here")));
            list.Add(Do("Work here", "Everyone with you starts work at the settlement you're in", "Hammer", () =>
            {
                if (SettlementBanner.FindCovering(p.transform.position) == null) { p.Message(MessageHud.MessageType.Center, "Stand inside a settlement stone's area first"); return; }
                Report(p, group, v => { v.RequestMode(p, Villager.Mode.Work, true); return true; }, "start work here");
            }));
            list.Add(Do("Gather around me", "Everyone with you comes close for 20 s", "Torch", () =>
            {
                int n = 0;
                foreach (Villager v in group)
                {
                    float a = n * 2.1f;
                    if (Orders.Send(p, v, Orders.Cmd.Gather, p.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.5f, ZDOID.None)) n++;
                }
                p.Message(MessageHud.MessageType.Center, n > 0 ? $"{n} gather around you" : "Nobody to gather");
            }));
            string targetName = m_target != null ? Localization.instance.Localize(m_target.m_name) : "";
            Slice attack = Do("Attack my target", m_target != null ? $"Everyone with you goes after the {targetName} you're looking at" : "Look at a creature first (nothing in your sights now)", "SwordIron", () =>
            {
                ZNetView nv = m_target != null ? m_target.GetComponent<ZNetView>() : null;
                if (nv == null || !nv.IsValid()) { p.Message(MessageHud.MessageType.Center, "Nothing in your sights"); return; }
                ZDOID id = nv.GetZDO().m_uid;
                Report(p, group, v => Orders.Send(p, v, Orders.Cmd.Attack, Vector3.zero, id), $"attack the {targetName}");
            });
            attack.Dim = m_target == null;
            list.Add(attack);
            // 0.30.0: stances (Normal, Aggressive, Defensive, Passive). Defensive is the old "hold back".
            list.Add(Sub("Stance", "Now: " + StanceSummary(group), StanceIcon(group), () => ShowStance(group, null)));
            list.Add(Do("Call back", "Everyone following you comes to you (as G does)", null, () => Villager.RecallAll(p)));
            // 0.55.0: "Do as I do"
            if (VillagerConfig.MimicOrders.Value)
                list.Add(Do(Mimic.On ? "Stop copying me" : "Do as I do",
                    Mimic.On ? "Your followers stop copying what you do" : "Chop, mine or pick something, and your followers do the same nearby",
                    "AxeStone", () => Mimic.Toggle(p)));
            // 0.38.0: drop the fight and come back to you for a while (unless something hits them up close).
            list.Add(Do("Break off", $"Everyone with you stops fighting and comes back to you for {VillagerConfig.BreakOffSeconds.Value:0} s, unless something hits them up close", "ShieldWood", () =>
                Report(p, group, v => Orders.Send(p, v, Orders.Cmd.BreakOff, Vector3.zero, ZDOID.None), "break off")));
            list.Add(Sub("Formation", $"Now: {Formation.Choices[group.Count > 0 ? Orders.Form(group[0]) : 0]}", "SpearFlint", ShowFormation));
            if (m_aimed != null)
            {
                Villager v = m_aimed;
                list.Add(Sub(v.VName, $"Orders for {v.VName} alone", null, () => ShowOne(v)));
            }
            Show(group.Count == 1 ? "1 villager with you" : $"{group.Count} villagers with you", list);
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
                "A wide line just behind you, 3.5 m apart"
            };
            var list = new List<Slice>();
            for (int i = 0; i < Formation.Choices.Length; i++)
            {
                int f = i;
                Slice s = Do(Formation.Choices[i], i < tips.Length ? tips[i] : "", null, () =>
                    Report(p, group.Where(v => v.CurrentMode == Villager.Mode.Follow), v => Orders.Set(p, v, Orders.K_Form, f), "keep the formation: " + Formation.Choices[f].ToLower()));
                s.Current = i == cur;
                list.Add(s);
            }
            list.Add(Back("Back to the main slices", ShowMain));
            Show("Formation", list);
        }

        private static string StanceSummary(List<Villager> group)
        {
            if (group.Count == 0) return Stances.Name(Stances.Stance.Normal);
            Stances.Stance first = Stances.Of(group[0]);
            return group.All(v => Stances.Of(v) == first) ? Stances.Name(first) : "mixed";
        }

        private static string StanceIcon(List<Villager> group) =>
            Stances.Icons[group.Count > 0 ? (int)Stances.Of(group[0]) : 0];

        /// <summary>0.30.0: the stance page, for everyone with you or (one set) for one villager.</summary>
        private void ShowStance(List<Villager> group, Villager one)
        {
            Player p = Player.m_localPlayer;
            List<Villager> who = one != null ? new List<Villager> { one } : group;
            var list = new List<Slice>();
            for (int i = 0; i < Stances.Count; i++)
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
                list.Add(s);
            }
            if (one != null) list.Add(Back($"Back to {one.VName}'s slices", () => ShowOne(one)));
            else list.Add(Back("Back to the main slices", ShowMain));
            Show(one != null ? $"{one.VName}'s stance" : "Stance", list);
        }

        private void ShowOne(Villager v)
        {
            Player p = Player.m_localPlayer;
            var list = new List<Slice>
            {
                Do("Follow", $"{v.VName} follows you", null, () => { v.RequestMode(p, Villager.Mode.Follow); Say(p, $"{v.VName} follows you"); }),
                Do("Wait", $"{v.VName} waits here", null, () => { v.RequestMode(p, Villager.Mode.Wait); Say(p, $"{v.VName} waits here"); }),
                Do("Work here", $"{v.VName} works at the settlement they stand in", "Hammer", () => v.RequestMode(p, Villager.Mode.Work)),
                Sub("Role", $"Now: {CombatRole.Name(CombatRole.Chosen(v))}", RoleIcon(CombatRole.Chosen(v)), () => ShowRoles(v)),
                Sub("Stance", $"Now: {Stances.Name(Stances.Of(v))}", Stances.Icons[(int)Stances.Of(v)], () => ShowStance(null, v)), // 0.30.0
                Do("Open pack", $"Look in {v.VName}'s pack", null, () => { Close(); v.OpenPackFor(p); }),
                Do("Drink a healing mead", "Drinks one now if they carry one and aren't at full health", "MeadHealthMinor", () =>
                {
                    if (Orders.Send(p, v, Orders.Cmd.DrinkHeal, Vector3.zero, ZDOID.None)) Say(p, $"{v.VName} reaches for a healing mead");
                }),
            };
            if (v.IsDown) list.Add(Do("Help up", $"Helps {v.VName} back on their feet", null, () => v.RequestRevive(p.GetPlayerName())));
            if (Orders.AttackTarget(v) != null) list.Add(Do("Stop attacking", "Forget the creature you pointed at", null, () => Orders.Send(p, v, Orders.Cmd.ClearAttack, Vector3.zero, ZDOID.None)));
            list.Add(Back("Back to the main slices", ShowMain));
            Show(v.VName, list);
        }

        private void ShowRoles(Villager v)
        {
            Player p = Player.m_localPlayer;
            CombatRole.Role cur = CombatRole.Chosen(v);
            string[] tips =
            {
                "Up close with the best melee weapon", "Shield up, draws enemies off you and the others",
                "Keeps its distance with a bow or crossbow", "Casts with a staff, using eitr from food",
                "Stays back, hands out healing meads and heals with a staff"
            };
            var list = new List<Slice>();
            for (int i = 0; i < CombatRole.Count; i++)
            {
                CombatRole.Role r = (CombatRole.Role)i;
                Slice s = Do(CombatRole.Name(r), i < tips.Length ? tips[i] : "", RoleIcon(r), () => { v.RequestRole(p, r); Say(p, $"{v.VName}: {CombatRole.Name(r)}"); });
                s.Current = r == cur;
                list.Add(s);
            }
            list.Add(Back($"Back to {v.VName}'s slices", () => ShowOne(v)));
            Show($"{v.VName}'s role", list);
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
            Say(p, n == 0 ? "Nobody with you to tell" : n == 1 ? $"1 villager will {what}" : $"{n} villagers will {what}");
        }
    }

    /// <summary>
    /// 0.13.0: follows the mouse over the whole screen while the wheel is open and tells the wheel where it points,
    /// so the slice is picked by direction. Uses the UI's own pointer events, which work whatever input the game reads.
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
