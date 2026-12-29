using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// The Map tab: the settlement from above, with its edge, its buildings, every work area at its real size, the
    /// villagers and you. Pick an area to choose what grows there, its size, where it stands and whether it's worked, or
    /// draw a building's outline when its sign didn't find the walls. Idea from Vikings for Hire's zones window; our own code.
    /// </summary>
    internal partial class SettlementPanel
    {
        internal const float MapSize = 480f;
        private static readonly string[] AreaIds = { "Field", "Forest", "Fishing", "Pen" };
        private static readonly string[] AreaTags = { "Fields", "Forests", "Fishing", "Pens" };
        private static readonly AreaMarker.Kind[] AreaKinds = { AreaMarker.Kind.Field, AreaMarker.Kind.Forest, AreaMarker.Kind.Fishing, AreaMarker.Kind.Pen };
        private static Sprite s_disc, s_ring;

        private bool m_moving;               // the picked area goes where you click next
        private RoleSign m_drawSign;         // the building being drawn: two clicks (corners across from each other) add a rectangle
        private bool m_drawHas, m_drawFresh;
        private Vector3 m_drawFirst;

        private List<AreaMarker> Areas() =>
            AreaMarker.All.Where(m => m && m.IsValid && Geo.FlatLen(m.transform.position - Center) <= AreaMarker.RangeFor(m.m_kind, Radius) + m.Radius)
                          .OrderBy(m => (int)m.m_kind).ThenBy(m => m.Id.ID).ToList();

        private static string AreaKey(AreaMarker m) => "area" + m.Id;

        private void StartDrawing(RoleSign s)
        {
            m_drawSign = s;
            m_drawHas = false;
            m_drawFresh = true;
            Pick = "sign" + SignKey(s);
        }

        private void MapTab(Page page, List<Villager> people)
        {
            List<AreaMarker> areas = Areas();
            List<RoleSign> signs = Place.Signs.Where(s => s && s.IsValid).ToList();
            Tag(page, "all", "All");
            page.Left.Line();
            for (int i = 0; i < AreaIds.Length; i++) Tag(page, AreaIds[i], AreaTags[i], N(areas.Count(m => m.m_kind == AreaKinds[i])));
            page.Left.Line();
            Tag(page, "buildings", "Buildings", N(signs.Count));
            Tag(page, "villagers", "Villagers", N(people.Count));
            page.Left.Line();
            Tag(page, "new", "+ Area\n+ New work area");
            Tag(page, "draw", "+ Building\n+ Draw a building");
            if (Group != "draw") { m_drawSign = null; m_drawHas = false; }

            AreaMarker area = Pick != null && Pick.StartsWith("area", StringComparison.Ordinal) ? areas.Find(m => AreaKey(m) == Pick) : null;
            RoleSign sign = Pick != null && Pick.StartsWith("sign", StringComparison.Ordinal) ? signs.Find(s => "sign" + SignKey(s) == Pick) : null;
            int kind = Array.IndexOf(AreaIds, Group);
            if (area == null && kind >= 0) area = areas.Find(m => m.m_kind == AreaKinds[kind]); // the first of its kind
            if (area != null) Pick = AreaKey(area);
            if (area == null || area.m_fenced) m_moving = false;

            MapView view = Look(areas, signs, people, area, sign);
            page.Mid.Own(view.Shape, MapSize, (t, w) => view.Build(t, (w - MapSize) / 2f));

            Parts b = page.Body, f = page.Foot;
            if (Group == "draw") DrawPane(b, f, signs);
            else if (Group == "new") NewPane(b);
            else if (area != null) AreaPane(b, f, area);
            else if (sign != null) BuildingPane(b, f, sign);
            else KeyPane(b, areas, kind);
        }

        // ---------- the panes ----------

        private static void KeyPane(Parts b, List<AreaMarker> areas, int kind)
        {
            b.Head(VillagerIcons.Find("piece:piece_cartographytable|piece:piece_banner01"), kind >= 0 ? AreaTags[kind] : "The settlement", kind >= 0 ? "None here yet" : "");
            if (kind >= 0) { b.Text("Add with + Area"); return; }
            b.Text(areas.Count == 0 ? "No work areas yet" : "Click anything on the map");
            b.Cap("Legend");
            for (int i = 0; i < AreaIds.Length; i++)
            {
                Cell c = b.Cell(null, "", false, null);
                c.Fill = KindColor(AreaKinds[i]);
                c.Px = 26f;
                b.Add(new Para { Text = AreaTags[i], Px = 110f });
            }
            b.More("Ring: range. Yellow: you");
        }

        private void AreaPane(Parts b, Parts f, AreaMarker m)
        {
            b.Head(AreaParts.Icon(m), AreaParts.Name(m), AreaParts.State(m));
            string bad = AreaParts.Trouble(m);
            if (bad.Length > 0) b.Text(UiKit.Col(KitLook.HexNeeds, bad));
            if (m.m_kind == AreaMarker.Kind.Pen)
            {
                string animals = KeeperJob.PenSummary(m);
                b.Text(animals.Length > 0 ? animals : "No animals");
                SettlementBanner home = AreaParts.Home(m);
                List<string> kinds = KeeperJob.InPen(m).Select(x => x.Key).ToList();
                foreach (string kind in kinds)
                {
                    HerdLimit keep = HerdLimits.Of(home, kind);
                    b.Fact(kinds.Count > 1 ? $"Keeps, {AreaWindow.Kind(kind).ToLowerInvariant()}" : "Keeps", $"{keep.Min} to {keep.Max}");
                }
            }
            if (m.Plants) AreaParts.Grows(b, m);
            AreaParts.Compost(b, m);
            if (!m.m_fenced) { b.Space(4f); AreaParts.Size(b, m); }
            AreaParts.Works(b, m);
            if (m.m_fenced) { b.More("Move the fence to resize it"); return; }
            if (m_moving) b.Text(UiKit.Col(KitLook.HexNeeds, "Click its new spot"));
            f.Small(m_moving ? "Cancel" : "Move", () => m_moving = !m_moving);
            f.Small("Remove", () => { if (m.TakeDown()) Pick = null; }, true, "Sure?");
        }

        private static void NewPane(Parts b)
        {
            b.Head(VillagerIcons.Find("Hammer"), "New area", "Hammer, Misc");
            void R(string prefab, string name, string about) => b.Row(VillagerIcons.Piece(prefab), name, "", "", false, null).About = about;
            R(AreaMarker.GatePrefab, "Field gate", "In a fence, for crops");
            R(AreaMarker.PenGatePrefab, "Pen gate", "In a fence, for animals");
            R(AreaMarker.ForestPrefab, "Forest marker", "Fells, replants trees");
            R(AreaMarker.FishingPrefab, "Fishing marker", "On a shore");
        }

        private void DrawPane(Parts b, Parts f, List<RoleSign> signs)
        {
            b.Head(VillagerIcons.Find("Hammer"), "Draw a building", m_drawSign ? NameOf(m_drawSign) : "");
            if (!m_drawSign)
            {
                b.Cap("Sign");
                foreach (RoleSign x in signs)
                {
                    RoleSign s = x;
                    b.Row(VillagerIcons.Building(s.CurrentRole), NameOf(s), "", s.Drawn ? "Drawn" : "", false, () => { if (PrivateArea.CheckAccess(s.transform.position)) StartDrawing(s); });
                }
                if (signs.Count == 0) b.Text("No building signs yet", true);
                return;
            }
            b.Text(m_drawHas ? UiKit.Col(KitLook.HexTitle, "First corner set.") + " Now the far corner" : "Click two opposite corners");
            b.More("Each 2 clicks add a rectangle");
            if (m_drawSign.Drawn) b.Done("Saved", true);
            RoleSign d = m_drawSign;
            f.Big("Done", () => { m_drawSign = null; m_drawHas = false; });
            f.Small("Start over", () => { m_drawFresh = true; m_drawHas = false; }).Across = 2;
            f.Small("Rescan\nFind its walls", () => { d.TraceAgain(Me); m_drawSign = null; }).Across = 2;
        }

        // ---------- the map itself ----------

        internal static Color KindColor(AreaMarker.Kind k)
        {
            switch (k)
            {
                case AreaMarker.Kind.Field: return new Color(0.95f, 0.85f, 0.35f);
                case AreaMarker.Kind.Forest: return new Color(0.35f, 0.80f, 0.35f);
                case AreaMarker.Kind.Fishing: return new Color(0.40f, 0.70f, 1f);
                default: return new Color(0.80f, 0.55f, 0.30f); // Pen
            }
        }

        private MapView Look(List<AreaMarker> areas, List<RoleSign> signs, List<Villager> people, AreaMarker picked, RoleSign pickedSign)
        {
            string g = Group;
            bool all = g == "all" || g == "new" || g == "draw";
            int kind = Array.IndexOf(AreaIds, g);
            float view = Radius * 1.12f;
            foreach (AreaMarker m in areas) view = Mathf.Max(view, Geo.FlatLen(m.transform.position - Center) + m.Radius + 3f);
            view = Mathf.Min(view, Radius * 4f);
            Vector3 center = Center;
            if (m_drawSign)
            {
                center = m_drawSign.transform.position;
                view = 18f;
                if (m_drawSign.OutlineBox(out Bounds box))
                {
                    center = new Vector3(box.center.x, center.y, box.center.z);
                    view = Mathf.Max(view, Mathf.Max(box.extents.x, box.extents.z) + 8f);
                }
            }
            var v = new MapView
            {
                Center = center, View = view, Stone = Center, Range = Radius,
                Areas = areas.Where(m => all || (kind >= 0 && m.m_kind == AreaKinds[kind])).ToList(),
                Signs = signs, SignIcons = all || g == "buildings", Picked = picked, PickedSign = m_drawSign ? m_drawSign : pickedSign,
                People = all || g == "villagers" ? people : new List<Villager>(),
                Corner = m_drawSign && m_drawHas ? (Vector3?)m_drawFirst : null,
                OnArea = m => { Pick = AreaKey(m); m_moving = false; },
                OnSign = s => { if (g == "draw") { if (PrivateArea.CheckAccess(s.transform.position)) StartDrawing(s); } else Pick = "sign" + SignKey(s); },
                OnGround = OnGround,
            };
            v.Write();
            return v;
        }

        private void OnGround(Vector3 at)
        {
            if (m_drawSign)
            {
                if (!m_drawHas) { m_drawFirst = at; m_drawHas = true; return; }
                m_drawSign.DrawRect(m_drawFirst, at, m_drawFresh);
                m_drawFresh = false;
                m_drawHas = false;
                return;
            }
            AreaMarker m = Areas().Find(x => AreaKey(x) == Pick);
            if (!m_moving || m == null) return;
            m_moving = false;
            if (!PrivateArea.CheckAccess(at, 0f, true, false) || !PrivateArea.CheckAccess(m.transform.position, 0f, true, false)) return;
            if (Geo.FlatLen(at - Center) > AreaMarker.RangeFor(m.m_kind, Radius)) { Say($"Too far from the stone for a {AreaParts.Name(m).ToLowerInvariant()} to count"); return; }
            m.MoveTo(at);
        }

        /// <summary>A round sprite made once: a filled disc, or a ring.</summary>
        internal static Sprite Round(bool ring)
        {
            if (ring ? s_ring : s_disc) return ring ? s_ring : s_disc;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float c = (n - 1) / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = ring ? Mathf.Clamp01(1f - Mathf.Abs(d - 0.96f) * 30f) : Mathf.Clamp01((1f - d) * 40f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            Sprite s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            if (ring) s_ring = s; else s_disc = s;
            return s;
        }
    }

    /// <summary>A map of a piece of the world for a window: the ground from above with what stands on it, and places to click.</summary>
    internal class MapView
    {
        public Vector3 Center, Stone;
        public float View, Range;
        public List<AreaMarker> Areas = new List<AreaMarker>();
        public List<RoleSign> Signs = new List<RoleSign>();
        public bool SignIcons;
        public List<Villager> People = new List<Villager>();
        public AreaMarker Picked;
        public RoleSign PickedSign;
        public Vector3? Corner;
        public Action<AreaMarker> OnArea;
        public Action<RoleSign> OnSign;
        public Action<Vector3> OnGround;
        /// <summary>Lights to click, for a patrol route: each with its number, 0 for one not on it.</summary>
        public List<Vector3> Lights = new List<Vector3>();
        public List<int> Walk = new List<int>();   // the lights in the order they're walked, by their place in Lights
        public Action<int> OnLight;

        /// <summary>What it's drawn from: another one is another map.</summary>
        public string Shape = "";

        private const float Size = SettlementPanel.MapSize;
        private float m_scale;

        public void Write()
        {
            m_scale = Size / 2f / Mathf.Max(5f, View);
            var sb = new StringBuilder("map");
            sb.Append(Mathf.RoundToInt(Center.x)).Append(',').Append(Mathf.RoundToInt(Center.z)).Append(',').Append(Mathf.RoundToInt(View)).Append(',').Append(Mathf.RoundToInt(Range)).Append(SignIcons ? 'i' : '-');
            foreach (AreaMarker m in Areas)
            {
                Vector3 p = m.transform.position;
                sb.Append(m.Id.ID).Append(':').Append(Mathf.RoundToInt(p.x)).Append(',').Append(Mathf.RoundToInt(p.z)).Append(':').Append(Mathf.RoundToInt(m.Radius * 2f)).Append(m.Paused ? 'p' : 'o').Append(m == Picked ? '*' : ';');
            }
            foreach (RoleSign s in Signs) sb.Append(s.GetInstanceID()).Append(':').Append((int)s.CurrentRole).Append(':').Append(s.OutlineVersion).Append(s == PickedSign ? '*' : ';');
            foreach (Villager v in People) sb.Append(v.GetInstanceID()).Append(';');
            if (Corner.HasValue) sb.Append(Corner.Value);
            sb.Append(Lights.Count).Append('|').Append(string.Join(",", Walk));
            Shape = sb.ToString();
        }

        /// <summary>A point on the map (from its middle, y up) for a place in the world.</summary>
        private Vector2 At(Vector3 world) => new Vector2((world.x - Center.x) * m_scale, (world.z - Center.z) * m_scale);

        public Action Build(Transform parent, float x)
        {
            GameObject go = UiKit.Box(parent, new Color(0.08f, 0.10f, 0.07f, 0.85f));
            go.name = "map";
            RectTransform rt = UiKit.Place(go, Mathf.Max(0f, x), 0f, Size, Size);
            go.GetComponent<Image>().raycastTarget = true;
            var trigger = go.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(data =>
            {
                if (!(data is PointerEventData e) || OnGround == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out Vector2 at)) return;
                // the map's pivot is its top-left corner: x right, y down
                OnGround(Center + new Vector3((at.x - Size / 2f) / m_scale, 0f, (at.y + Size / 2f) / m_scale));
                KitWindows.Changed();
            });
            trigger.triggers.Add(entry);
            go.AddComponent<RectMask2D>();
            Transform map = go.transform;
            Ground(map);

            Dot(map, SettlementPanel.Round(true), new Color(1f, 0.89f, 0f, 0.9f), At(Stone), Range * 2f * m_scale);
            foreach (RoleSign s in Signs) Outline(map, s);
            foreach (AreaMarker m in Areas) Area(map, m);
            if (SignIcons) foreach (RoleSign s in Signs) Sign(map, s);
            if (Corner.HasValue) Dot(map, SettlementPanel.Round(false), UiKit.Yellow, At(Corner.Value), 10f);
            Route(map);

            var dots = new List<KeyValuePair<Villager, Image>>();
            foreach (Villager v in People.Take(60))
            {
                Image i = Dot(map, SettlementPanel.Round(false), UiKit.Dim, Vector2.zero, 10f);
                i.preserveAspect = true;
                dots.Add(new KeyValuePair<Villager, Image>(v, i));
            }
            Image you = Dot(map, SettlementPanel.Round(false), KitLook.Needs, Vector2.zero, 12f);
            return () => Move(dots, you);
        }

        private void Move(List<KeyValuePair<Villager, Image>> dots, Image you)
        {
            foreach (KeyValuePair<Villager, Image> kv in dots)
            {
                Villager v = kv.Key;
                bool show = v && v.IsValid;
                KitLook.Show(kv.Value, show);
                if (!show) continue;
                kv.Value.rectTransform.anchoredPosition = At(v.transform.position);
                Sprite sp = VillagerIcons.For(v);
                if (sp == null) { kv.Value.color = v.CurrentMode == Villager.Mode.Work ? UiKit.Green : UiKit.Dim; continue; }
                kv.Value.sprite = sp;
                kv.Value.color = Color.white;
                kv.Value.rectTransform.sizeDelta = new Vector2(22f, 22f);
            }
            Player me = Player.m_localPlayer;
            bool near = me != null && Geo.FlatLen(me.transform.position - Center) < View;
            KitLook.Show(you, near);
            if (near) you.rectTransform.anchoredPosition = At(me.transform.position);
        }

        /// <summary>
        /// The place from above: our own picture, else the game's map cut to the area shown. That one covers the whole
        /// world: textureSize pixels of pixelSize metres, the world's centre in the middle.
        /// </summary>
        private void Ground(Transform map)
        {
            Minimap mm = Minimap.instance;
            if (mm == null || mm.m_mapTexture == null) return;
            try
            {
                var go = new GameObject("ground", typeof(RectTransform));
                go.transform.SetParent(map, false);
                UiKit.Fill(go);
                RawImage img = go.AddComponent<RawImage>();
                img.raycastTarget = false;
                Texture2D own = ZonePicture.For(mm, Center, View);
                if (own != null) { img.texture = own; img.color = Color.white; return; }
                img.texture = mm.m_mapTexture;
                Material mat = mm.m_mapImageLarge != null ? mm.m_mapImageLarge.material : null;
                if (mat != null && VillagerConfig.ZoneMapShaded.Value) img.material = mat; // shaded like the big map (hills, forests)
                float span = mm.m_textureSize * mm.m_pixelSize, h = View / span;
                img.uvRect = new Rect(Center.x / span + 0.5f - h, Center.z / span + 0.5f - h, 2f * h, 2f * h);
                img.color = new Color(1f, 1f, 1f, 0.9f);
            }
            catch (Exception e) { VLog.Once("map-ground", "Couldn't put the world map under the settlement's map: " + e.Message); }
        }

        private void Outline(Transform map, RoleSign s)
        {
            Texture2D pic = s.OutlinePicture(out Rect w);
            if (pic == null) return;
            bool on = s == PickedSign;
            Picture(map, pic, on ? new Color(1f, 0.75f, 0.35f, 0.45f) : s.Drawn ? new Color(0.95f, 0.70f, 0.40f, 0.30f) : new Color(0.75f, 0.55f, 0.35f, 0.28f), w);
        }

        private void Picture(Transform map, Texture2D pic, Color c, Rect w)
        {
            var go = new GameObject("outline", typeof(RectTransform));
            go.transform.SetParent(map, false);
            RawImage img = go.AddComponent<RawImage>();
            img.texture = pic;
            img.raycastTarget = false;
            img.color = c;
            Vector2 at = At(new Vector3(w.center.x, 0f, w.center.y));
            UiKit.PlaceCentered(go, at.x, at.y, w.width * m_scale, w.height * m_scale);
        }

        private void Sign(Transform map, RoleSign s) =>
            Button(map, VillagerIcons.Building(s.CurrentRole), At(s.transform.position), 26f, s == PickedSign, SettlementPanel.NameOf(s), () => OnSign?.Invoke(s));

        private void Area(Transform map, AreaMarker m)
        {
            Vector2 at = At(m.transform.position);
            Color col = SettlementPanel.KindColor(m.m_kind);
            bool on = m == Picked;
            float alpha = m.Paused ? 0.10f : on ? 0.45f : 0.28f, size = Mathf.Max(12f, m.Radius * 2f * m_scale);
            if (m.m_fenced)
            {
                Texture2D tex = m.m_field != null ? m.m_field.Picture(out Rect w) : null;
                if (tex != null) { m.m_field.Picture(out w); Picture(map, tex, new Color(col.r, col.g, col.b, alpha + (on ? 0.2f : 0.1f)), w); }
            }
            else
            {
                Dot(map, SettlementPanel.Round(false), new Color(col.r, col.g, col.b, alpha), at, size);
                if (on) Dot(map, SettlementPanel.Round(true), Color.white, at, size + 4f);
            }
            Button(map, AreaParts.Icon(m), at, 30f, on, AreaParts.Name(m) + (m.Paused ? ", off" : ""), () => OnArea?.Invoke(m));
        }

        /// <summary>The lights of a patrol and the way between those on it.</summary>
        private void Route(Transform map)
        {
            for (int i = 0; i < Walk.Count && Walk.Count > 1; i++)
            {
                Vector2 a = At(Lights[Walk[i]]), b = At(Lights[Walk[(i + 1) % Walk.Count]]), d = b - a;
                Image line = Dot(map, null, KitLook.Title, (a + b) / 2f, 3f);
                line.rectTransform.sizeDelta = new Vector2(d.magnitude, 3f);
                line.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
            for (int i = 0; i < Lights.Count; i++)
            {
                int k = i, nr = Walk.IndexOf(i);
                Image b = Button(map, nr < 0 ? VillagerIcons.Find("Torch") : null, At(Lights[i]), 28f, nr >= 0, nr < 0 ? "Add" : "Click to remove", () => OnLight?.Invoke(k));
                if (nr < 0) continue;
                Text t = KitLook.Words(b.transform, UiKit.SizeSmall, Color.white, TextAnchor.MiddleCenter);
                t.raycastTarget = false;
                UiKit.Fill(t.gameObject);
                t.text = (nr + 1).ToString();
            }
        }

        private static Image Button(Transform map, Sprite icon, Vector2 at, float size, bool on, string hover, Action click)
        {
            Image back = Dot(map, SettlementPanel.Round(false), on ? KitLook.Picked : new Color(0f, 0f, 0f, 0.55f), at, size);
            back.raycastTarget = true;
            if (icon != null)
            {
                Image i = UiKit.Icon(back.transform, icon, size * 0.14f, size * 0.14f, size * 0.72f);
                i.raycastTarget = false;
            }
            UiKit.Hint(back, hover);
            UiKit.Click(back.gameObject, b => { click(); KitWindows.Changed(); });
            return back;
        }

        private static Image Dot(Transform parent, Sprite s, Color c, Vector2 at, float size)
        {
            GameObject go = UiKit.Box(parent, c);
            Image img = go.GetComponent<Image>();
            img.sprite = s;
            img.raycastTarget = false;
            UiKit.PlaceCentered(go, at.x, at.y, size, size);
            return img;
        }
    }
}
