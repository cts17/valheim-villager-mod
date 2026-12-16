using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.57.0: the settlement panel's Zones tab, a top-down map of the settlement. It shows the settlement's edge, its
    /// buildings (role signs), every work area marker (fields, forests, fishing, pens) at its real size,
    /// your villagers and you. Click a marker to pick it, then move it (click Move, then a spot on the map), make its
    /// area bigger or smaller, or pause it so workers leave it alone. Idea from Vikings for Hire's zones window; our own code.
    /// </summary>
    internal partial class SettlementPanel
    {
        private const int TabZones = 5;
        private const float ZoneMapSize = 540f;
        private ZDOID m_zoneSel = ZDOID.None;
        private bool m_zoneMoving;
        private RectTransform m_zoneMap;
        private float m_zoneScale = 1f;
        private static Sprite s_disc, s_ring;
        // 0.97.0: drawing a building's area: two clicks (opposite corners) add a rectangle; the map is centred on it
        private RoleSign m_drawSign;
        private bool m_drawHas, m_drawFresh;
        private Vector3 m_drawFirst;
        private Vector3 m_zoneCenter;

        /// <summary>
        /// 0.117.0: from a building sign's window: the settlement panel opens on the Zones map, ready to draw that
        /// building's area. False (with a message) when the sign isn't inside a settlement stone's area.
        /// </summary>
        public static bool OpenDrawing(RoleSign s)
        {
            Player p = Player.m_localPlayer;
            if (s == null || !s.IsValid) return false;
            SettlementBanner banner = SettlementBanner.FindCovering(s.transform.position);
            if (banner == null)
            {
                p?.Message(MessageHud.MessageType.Center, "This building isn't inside a settlement stone's area, so there's no map to draw it on");
                return false;
            }
            if (!Open(banner) || Shown == null) return false;
            Shown.StartDrawing(s);
            return true;
        }

        /// <summary>0.97.0: from the Buildings tab: draw this building's area on the Zones map.</summary>
        private void StartDrawing(RoleSign s)
        {
            if (s == null || !PrivateArea.CheckAccess(s.transform.position)) return;
            m_drawSign = s;
            m_drawHas = false;
            m_drawFresh = true;
            m_zoneSel = ZDOID.None;
            m_zoneMoving = false;
            m_tab = TabZones;
            Rebuild();
        }

        private static Color KindColor(AreaMarker.Kind k)
        {
            switch (k)
            {
                case AreaMarker.Kind.Field: return new Color(0.95f, 0.85f, 0.35f);
                case AreaMarker.Kind.Forest: return new Color(0.35f, 0.80f, 0.35f);
                case AreaMarker.Kind.Fishing: return new Color(0.40f, 0.70f, 1f);
                case AreaMarker.Kind.Hunting: return new Color(0.95f, 0.45f, 0.35f);
                case AreaMarker.Kind.Pen: return new Color(0.80f, 0.55f, 0.30f); // 0.62.0
                default: return new Color(0.75f, 0.75f, 0.80f);
            }
        }

        private static string KindName(AreaMarker.Kind k) =>
            k == AreaMarker.Kind.Field ? "Field" : k == AreaMarker.Kind.Forest ? "Forest" : k == AreaMarker.Kind.Fishing ? "Fishing"
            : k == AreaMarker.Kind.Hunting ? "Hunting" : k == AreaMarker.Kind.Pen ? "Pen" : "Mining";

        /// <summary>0.109.0: a work area marker's hover label on the zones map.</summary>
        private static string AreaHint(AreaMarker m)
        {
            string kind = m.m_fenced ? (m.m_kind == AreaMarker.Kind.Pen ? "Fenced pen" : "Fenced garden") : KindName(m.m_kind) + " area";
            return kind + (m.Paused ? ", paused" : "") + ". Click to pick it";
        }

        /// <summary>A round sprite made once: a filled disc, or a ring.</summary>
        private static Sprite Round(bool ring)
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

        private List<AreaMarker> ZoneMarkers() =>
            AreaMarker.All.Where(m => m && m.IsValid && !m.Retired && Geo.FlatLen(m.transform.position - Center) <= AreaMarker.RangeFor(m.m_kind, Radius) + m.Radius)
                          .OrderBy(m => (int)m.m_kind).ThenBy(m => m.Id.ID).ToList();

        private AreaMarker ZoneSelected() => m_zoneSel.IsNone() ? null : AreaMarker.All.FirstOrDefault(m => m && m.IsValid && m.Id == m_zoneSel);

        private float ZoneView(List<AreaMarker> markers)
        {
            float r = Radius * 1.12f;
            foreach (AreaMarker m in markers) r = Mathf.Max(r, Geo.FlatLen(m.transform.position - Center) + m.Radius + 3f);
            return Mathf.Min(r, Radius * 4f);
        }

        /// <summary>Map point (from the map's centre, y up) for a place in the world.</summary>
        private Vector2 ToMap(Vector3 world) => new Vector2((world.x - m_zoneCenter.x) * m_zoneScale, (world.z - m_zoneCenter.z) * m_zoneScale);

        private string ZoneShape()
        {
            var sb = new StringBuilder();
            sb.Append(m_zoneSel.ID).Append(m_zoneMoving ? 'm' : '-').Append('|');
            sb.Append(m_drawSign ? m_drawSign.GetInstanceID() : 0).Append(m_drawHas ? 'h' : '-').Append(m_drawFresh ? 'f' : '-').Append('|');
            foreach (AreaMarker m in ZoneMarkers())
            {
                Vector3 p = m.transform.position;
                sb.Append(m.Id.ID).Append(':').Append((int)m.m_kind).Append(':').Append(Mathf.RoundToInt(p.x)).Append(',').Append(Mathf.RoundToInt(p.z))
                  .Append(':').Append(Mathf.RoundToInt(m.Radius * 2f)).Append(m.Paused ? 'p' : 'o').Append(';');
            }
            foreach (RoleSign s in Place.Signs)
                if (s) sb.Append(s.GetInstanceID()).Append(':').Append((int)s.CurrentRole).Append(':').Append(s.OutlineVersion).Append(';');
            return sb.ToString();
        }

        private void BuildZones()
        {
            Transform b = m_body;
            List<AreaMarker> markers = ZoneMarkers();
            if (ZoneSelected() == null) { m_zoneSel = ZDOID.None; m_zoneMoving = false; }
            if (m_drawSign == null) { m_drawHas = false; }
            float view = ZoneView(markers);
            m_zoneCenter = Center;
            if (m_drawSign != null)
            {
                // 0.97.0: drawing: close in on the building
                m_zoneCenter = m_drawSign.transform.position;
                view = 18f;
                if (m_drawSign.OutlineBox(out Bounds ob))
                {
                    m_zoneCenter = new Vector3(ob.center.x, m_zoneCenter.y, ob.center.z);
                    view = Mathf.Max(view, Mathf.Max(ob.extents.x, ob.extents.z) + 8f);
                }
            }
            m_zoneScale = (ZoneMapSize / 2f) / Mathf.Max(5f, view);

            // The map: a dark square you can click (to move the picked marker, or to drop the pick).
            UiKit.Inset(b, 0f, 0f, ZoneMapSize + 8f, ZoneMapSize + 8f, 0.55f);
            GameObject mapGo = UiKit.Box(b, new Color(0.08f, 0.10f, 0.07f, 0.85f));
            mapGo.name = "zones map";
            m_zoneMap = UiKit.Place(mapGo, 4f, 4f, ZoneMapSize, ZoneMapSize);
            mapGo.GetComponent<Image>().raycastTarget = true;
            var trigger = mapGo.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(data => OnZoneMapClick(data as PointerEventData));
            trigger.triggers.Add(entry);
            mapGo.AddComponent<RectMask2D>();
            Transform map = mapGo.transform;
            WorldMapUnder(map, view); // 0.60.7: the game's own map of the ground, under everything else

            // The settlement's edge.
            Image edge = Dot(map, Round(true), new Color(1f, 0.63f, 0.24f, 0.9f), ToMap(Center), Radius * 2f * m_zoneScale);
            edge.raycastTarget = false;
            // 0.97.0: each building's outline (traced or drawn), the one being drawn brighter.
            foreach (RoleSign s in Place.Signs)
            {
                if (!s) continue;
                Texture2D pic = s.OutlinePicture(out Rect w);
                if (pic == null) continue;
                var go = new GameObject("building outline", typeof(RectTransform));
                go.transform.SetParent(map, false);
                RawImage img = go.AddComponent<RawImage>();
                img.texture = pic;
                img.raycastTarget = false;
                bool drawing = s == m_drawSign;
                img.color = drawing ? new Color(1f, 0.75f, 0.35f, 0.55f) : s.Drawn ? new Color(0.95f, 0.70f, 0.40f, 0.30f) : new Color(0.75f, 0.55f, 0.35f, 0.28f);
                Vector2 wc = ToMap(new Vector3(w.center.x, 0f, w.center.y));
                UiKit.PlaceCentered(go, wc.x, wc.y, w.width * m_zoneScale, w.height * m_zoneScale);
            }
            if (m_drawSign != null && m_drawHas)
                Dot(map, Round(false), UiKit.Yellow, ToMap(m_drawFirst), 10f).raycastTarget = false;
            // Buildings: their role sign, as a small square with the building type's icon.
            foreach (RoleSign s in Place.Signs)
            {
                if (!s) continue;
                Vector2 at = ToMap(s.transform.position);
                Sprite ic = VillagerIcons.Building(s.CurrentRole); // 0.94.0: the building type's icon, else its first letter
                if (ic != null)
                {
                    // 0.115.0: just the icon, no square behind it
                    Image bi = Dot(map, ic, Color.white, at, 24f);
                    bi.preserveAspect = true;
                    bi.raycastTarget = false;
                    continue;
                }
                GameObject sq = UiKit.Box(map, new Color(0.55f, 0.40f, 0.25f, 0.95f));
                UiKit.PlaceCentered(sq, at.x, at.y, 18f, 18f);
                {
                    Text t = UiKit.Label(sq.transform, s.CurrentRole.ToString().Substring(0, 1), 0f, 0f, 18f, 18f, UiKit.SizeSmall - 2, TextAnchor.MiddleCenter);
                    t.raycastTarget = false;
                }
            }
            // Work areas at their real size, each with a button to pick it.
            foreach (AreaMarker m in markers)
            {
                Vector2 at = ToMap(m.transform.position);
                Color col = KindColor(m.m_kind);
                bool sel = m.Id == m_zoneSel;
                float alpha = m.Paused ? 0.10f : sel ? 0.45f : 0.28f;
                if (m.m_fenced) FencedArea(map, m, new Color(col.r, col.g, col.b, sel ? alpha + 0.2f : alpha + 0.1f)); // 0.61.0: its real shape
                else
                {
                    Image area = Dot(map, Round(false), new Color(col.r, col.g, col.b, alpha), at, Mathf.Max(10f, m.Radius * 2f * m_zoneScale));
                    area.raycastTarget = false;
                    if (sel) Dot(map, Round(true), Color.white, at, Mathf.Max(12f, m.Radius * 2f * m_zoneScale) + 4f).raycastTarget = false;
                }
                AreaMarker mk = m;
                // 0.109.0: a small picture of the area's kind (the item of the job that works it) instead of a
                // two-letter code, greyed when paused, with a hover label naming it.
                string code = (m.m_fenced ? (m.m_kind == AreaMarker.Kind.Pen ? "PG" : "Ga") : KindName(m.m_kind).Substring(0, 2)) + (m.Paused ? " -" : "");
                var pick = new UiKit.IconButton(map, VillagerIcons.Find(VillagerIcons.AreaSpec(m.m_kind)), code, 0f, 0f, 30f, 30f, () =>
                {
                    m_zoneSel = m_zoneSel == mk.Id ? ZDOID.None : mk.Id;
                    m_zoneMoving = false;
                    Rebuild();
                }, AreaHint(m), UiKit.SizeSmall - 3);
                pick.Dim(m.Paused);
                UiKit.PlaceCentered(pick.B.gameObject, at.x, at.y, 30f, 30f);
            }
            // Villagers and you, moved every second.
            List<Villager> people = People();
            var dots = new List<KeyValuePair<Villager, Image>>();
            var icons = new Dictionary<Villager, Image>();
            foreach (Villager v in people.Take(60))
            {
                // 0.60.7: the job's (or the combat role's) icon. 0.115.0: just the icon, with no disc behind it; one
                // without an icon is a small dot in the mode's colour.
                Image icon = Dot(map, Round(false), UiKit.Dim, Vector2.zero, 10f);
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                dots.Add(new KeyValuePair<Villager, Image>(v, icon));
                icons[v] = icon;
            }
            Image you = Dot(map, Round(false), UiKit.Yellow, Vector2.zero, 12f);
            m_refreshers.Add(() =>
            {
                foreach (var kv in dots)
                {
                    Villager v = kv.Key;
                    bool show = v && v.IsValid;
                    if (kv.Value.gameObject.activeSelf != show) kv.Value.gameObject.SetActive(show);
                    if (!show) continue;
                    kv.Value.rectTransform.anchoredPosition = ToMap(v.transform.position);
                    Color mc = v.CurrentMode == Villager.Mode.Work ? UiKit.Green : UiKit.Dim;
                    Image icon = icons[v];
                    Sprite sp = VillagerIcons.For(v);
                    if (icon.sprite != sp)
                    {
                        icon.sprite = sp != null ? sp : Round(false);
                        icon.rectTransform.sizeDelta = sp != null ? new Vector2(24f, 24f) : new Vector2(10f, 10f);
                    }
                    icon.color = sp != null ? Color.white : mc;
                }
                Player me = Player.m_localPlayer;
                bool near = me != null && Geo.FlatLen(me.transform.position - Center) < view;
                you.gameObject.SetActive(near);
                if (near) you.rectTransform.anchoredPosition = ToMap(me.transform.position);
            });

            // The right side: the key, and what you can do with the picked marker.
            float rx = ZoneMapSize + 30f, rw = BodyW - rx;
            UiKit.Heading(b, "Work areas", rx, 0f, rw);
            var key = new StringBuilder();
            foreach (AreaMarker.Kind k in new[] { AreaMarker.Kind.Field, AreaMarker.Kind.Forest, AreaMarker.Kind.Fishing, AreaMarker.Kind.Pen }) // 0.115.0: no hunting or mining markers
            {
                Color c = KindColor(k);
                int n = markers.Count(m => m.m_kind == k);
                key.Append($"<color=#{ColorUtility.ToHtmlStringRGB(c)}>●</color> {KindName(k)}: {n}    ");
                if (k == AreaMarker.Kind.Forest) key.Append('\n');
            }
            key.Append($"\n{UiKit.Col(UiKit.HexOrange, "○")} settlement edge   {UiKit.Col(UiKit.HexGreen, "●")} at work   {UiKit.Col(UiKit.HexYellow, "●")} you");
            UiKit.Label(b, key.ToString(), rx, 38f, rw, 110f, UiKit.SizeSmall);

            UiKit.Inset(b, rx, 156f, rw, BodyH - 156f, 0.35f);
            if (m_drawSign != null)
            {
                RoleSign ds = m_drawSign;
                Text how = UiKit.Label(b, "", rx + 16f, 168f, rw - 32f, 130f);
                m_refreshers.Add(() =>
                {
                    if (!ds) { how.text = "That sign is gone."; return; }
                    string named = ds.BuildingName.Length > 0 ? $" \"{ds.BuildingName}\"" : "";
                    how.text = $"<b>Drawing the {RoleSign.RoleName(ds.CurrentRole)}{named}</b>\n" +
                               (m_drawHas ? UiKit.Col(UiKit.HexYellow, "Now click the opposite corner") : "Click one corner of the building, then the opposite corner.") +
                               "\nEach pair of clicks adds a rectangle, so an L-shaped or angled building takes a few." +
                               (ds.Drawn ? $"\n{UiKit.Col(UiKit.HexGreen, "Kept as drawn")}" : "");
                });
                float dy = 310f, dw = (rw - 32f - 8f) / 2f;
                UiKit.Btn(b, "Done", rx + 16f, dy, dw, 40f, () => { m_drawSign = null; Rebuild(); });
                UiKit.Btn(b, "Start over", rx + 24f + dw, dy, dw, 40f, () => { m_drawFresh = true; m_drawHas = false; Rebuild(); });
                UiKit.Btn(b, "Trace instead", rx + 16f, dy + 48f, rw - 32f, 40f, () =>
                {
                    if (ds) ds.TraceAgain(Player.m_localPlayer);
                    m_drawSign = null;
                    Rebuild();
                });
                return;
            }
            AreaMarker selm = ZoneSelected();
            if (selm == null)
            {
                UiKit.Label(b, markers.Count == 0
                    ? "No work areas yet. Build forest or fishing markers, or field or pen gates, with the hammer (Misc tab) to give workers an area."
                    : "Click a marker on the map to pick it. Then you can move it, make its area bigger or smaller, or pause it so workers leave it alone.",
                    rx + 16f, 172f, rw - 32f, 160f);
                return;
            }
            Text info = UiKit.Label(b, "", rx + 16f, 168f, rw - 32f, 120f);
            m_refreshers.Add(() =>
            {
                AreaMarker m = ZoneSelected();
                if (m == null) { info.text = "That marker is gone."; return; }
                float d = Geo.FlatLen(m.transform.position - Center);
                if (m.m_fenced) // 0.61.0
                {
                    FenceField f = m.m_field;
                    info.text = $"<b>{(m.m_kind == AreaMarker.Kind.Pen ? "Pen" : "Field")} gate</b>\n" +
                                (f == null || !f.Closed ? UiKit.Col(UiKit.HexRed, "No field: " + (f != null ? f.Why : "checking")) : $"{f.Area:0} m² fenced in") + "\n" +
                                $"{d:0} m from the stone\n" +
                                (m.Paused ? UiKit.Col(UiKit.HexRed, "Paused: workers leave it alone") : UiKit.Col(UiKit.HexGreen, "In use"));
                    return;
                }
                info.text = $"<b>{KindName(m.m_kind)} marker</b>\n" +
                            $"{m.Radius:0} m across {(m.HasOwnRadius ? "(set here)" : "(the config's size)")}\n" +
                            $"{d:0} m from the stone\n" +
                            (m.Paused ? UiKit.Col(UiKit.HexRed, "Paused: workers leave it alone") : UiKit.Col(UiKit.HexGreen, "In use")) +
                            (m_zoneMoving ? "\n" + UiKit.Col(UiKit.HexYellow, "Click the map where it should go") : "");
            });
            float y = 300f, bw = (rw - 32f - 8f) / 2f;
            if (selm.m_fenced) // 0.61.0: a gate's field is its fence: it can only be paused
            {
                UiKit.Btn(b, selm.Paused ? "Resume" : "Pause", rx + 16f, y, bw, 40f, () => ZoneChange(m => m.SetPaused(!m.Paused)));
                UiKit.Btn(b, "Drop pick", rx + 24f + bw, y, bw, 40f, () => { m_zoneSel = ZDOID.None; m_zoneMoving = false; Rebuild(); });
                Text note = UiKit.Label(b, "To change the field, move its fence: the gate finds the new field within a few seconds.", rx + 16f, y + 52f, rw - 32f, 80f, UiKit.SizeSmall);
                note.color = UiKit.Dim;
                return;
            }
            UiKit.Btn(b, m_zoneMoving ? "Cancel move" : "Move", rx + 16f, y, bw, 40f, () => { m_zoneMoving = !m_zoneMoving; Rebuild(); });
            UiKit.Btn(b, selm.Paused ? "Resume" : "Pause", rx + 24f + bw, y, bw, 40f, () => ZoneChange(m => m.SetPaused(!m.Paused)));
            UiKit.Btn(b, "Bigger", rx + 16f, y + 48f, bw, 40f, () => ZoneChange(m => m.SetRadius(m.Radius + 2f)));
            UiKit.Btn(b, "Smaller", rx + 24f + bw, y + 48f, bw, 40f, () => ZoneChange(m => m.SetRadius(m.Radius - 2f)));
            UiKit.Btn(b, "Config size", rx + 16f, y + 96f, bw, 40f, () => ZoneChange(m => m.SetRadius(0f)));
            UiKit.Btn(b, "Drop pick", rx + 24f + bw, y + 96f, bw, 40f, () => { m_zoneSel = ZDOID.None; m_zoneMoving = false; Rebuild(); });
        }

        /// <summary>
        /// 0.60.7: the game's map of the ground (as on the big map, M), cut to the area shown, under the zones map. The
        /// map's picture covers the whole world: textureSize pixels of pixelSize metres, the world's centre in the middle.
        /// </summary>
        private void WorldMapUnder(Transform map, float view)
        {
            Minimap mm = Minimap.instance;
            if (mm == null || mm.m_mapTexture == null) return;
            try
            {
                var go = new GameObject("world map", typeof(RectTransform));
                go.transform.SetParent(map, false);
                go.transform.SetAsFirstSibling();
                UiKit.Fill(go);
                RawImage img = go.AddComponent<RawImage>();
                img.raycastTarget = false;
                // 0.115.0: a picture of just this patch of ground, made here from the game's map data (its colours,
                // heights and forests), so it no longer depends on the big map's material, which left the map grey
                // when the big map hadn't set it up. Where that can't be read, the old way.
                Texture2D own = Patch(mm, m_zoneCenter, view);
                if (own != null)
                {
                    img.texture = own;
                    img.color = new Color(1f, 1f, 1f, 0.92f);
                    return;
                }
                img.texture = mm.m_mapTexture;
                Material mat = mm.m_mapImageLarge != null ? mm.m_mapImageLarge.material : null;
                if (mat != null && VillagerConfig.ZoneMapShaded.Value) img.material = mat; // shaded like the big map (hills, forests)
                float span = mm.m_textureSize * mm.m_pixelSize;
                Vector3 c = m_zoneCenter;
                float u = c.x / span + 0.5f, v = c.z / span + 0.5f, h = view / span;
                img.uvRect = new Rect(u - h, v - h, 2f * h, 2f * h);
                img.color = new Color(1f, 1f, 1f, 0.9f);
            }
            catch (System.Exception e) { VLog.Once("zones-worldmap", "Couldn't put the world map under the zones map: " + e.Message); }
        }

        // 0.115.0: the last patch made, kept while the zones map shows the same place
        private static Texture2D s_patch;
        private static Vector3 s_patchAt;
        private static float s_patchView, s_patchMade = -100f;
        private static bool s_patchShaded;
        private const int PatchSize = 192;

        /// <summary>
        /// 0.115.0: the ground round a point, view metres each way: the map's biome colours, water where the ground is
        /// below the sea, hills shaded from the north-west and forests darkened, as the big map draws them. Null when
        /// the game's map isn't made yet or can't be read.
        /// </summary>
        private static Texture2D Patch(Minimap mm, Vector3 center, float view)
        {
            bool shaded = VillagerConfig.ZoneMapShaded.Value;
            if (s_patch != null && Time.unscaledTime - s_patchMade < 60f && s_patchShaded == shaded
                && Mathf.Abs(s_patchView - view) < 0.5f && Geo.FlatLen(s_patchAt - center) < 0.5f) return s_patch;
            Texture2D colours = mm.m_mapTexture;
            if (colours == null || !colours.isReadable) { VLog.Once("zones-patch-unreadable", "The game's map can't be read; the zones map uses the big map's picture"); return null; }
            Texture2D heights = shaded && mm.m_heightTexture != null && mm.m_heightTexture.isReadable ? mm.m_heightTexture : null;
            Texture2D forest = shaded && mm.m_forestMaskTexture != null && mm.m_forestMaskTexture.isReadable ? mm.m_forestMaskTexture : null;
            float span = mm.m_textureSize * mm.m_pixelSize;
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
            float step = 2f * view / PatchSize;
            var px = new Color[PatchSize * PatchSize];
            float sum = 0f;
            for (int y = 0; y < PatchSize; y++)
                for (int x = 0; x < PatchSize; x++)
                {
                    float wx = center.x - view + (x + 0.5f) * step, wz = center.z - view + (y + 0.5f) * step;
                    float u = wx / span + 0.5f, v = wz / span + 0.5f;
                    Color c = colours.GetPixelBilinear(u, v);
                    if (heights != null)
                    {
                        float h = heights.GetPixelBilinear(u, v).r;
                        float d = step / span;
                        float hx = heights.GetPixelBilinear(u + d, v).r - heights.GetPixelBilinear(u - d, v).r;
                        float hz = heights.GetPixelBilinear(u, v + d).r - heights.GetPixelBilinear(u, v - d).r;
                        float light = Mathf.Clamp((hx - hz) / (2f * step) * 0.6f, -0.35f, 0.35f); // lit from the north-west
                        if (h < water)
                        {
                            float deep = Mathf.Clamp01((water - h) / 6f);
                            c = Color.Lerp(c, new Color(0.20f, 0.36f, 0.52f), 0.55f + 0.4f * deep);
                        }
                        else
                        {
                            c = new Color(c.r * (1f + light), c.g * (1f + light), c.b * (1f + light));
                            if (forest != null && forest.GetPixelBilinear(u, v).r > 0.5f) c = Color.Lerp(c, new Color(0.10f, 0.22f, 0.08f), 0.35f);
                        }
                    }
                    c.a = 1f;
                    px[y * PatchSize + x] = c;
                    sum += c.r + c.g + c.b;
                }
            if (sum <= 0.001f) { VLog.Once("zones-patch-black", "The game's map isn't drawn yet; the zones map uses the big map's picture"); return null; }
            if (s_patch == null) s_patch = new Texture2D(PatchSize, PatchSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            s_patch.SetPixels(px);
            s_patch.Apply();
            s_patchAt = center;
            s_patchView = view;
            s_patchShaded = shaded;
            s_patchMade = Time.unscaledTime;
            return s_patch;
        }

        /// <summary>0.61.0: a field gate's fenced field, drawn square by square.</summary>
        private void FencedArea(Transform map, AreaMarker m, Color c)
        {
            FenceField f = m.m_field;
            if (f == null) return;
            Texture2D tex = f.Picture(out Rect world);
            if (tex == null) return;
            var go = new GameObject("fenced field", typeof(RectTransform));
            go.transform.SetParent(map, false);
            RawImage img = go.AddComponent<RawImage>();
            img.texture = tex;
            img.color = c;
            img.raycastTarget = false;
            Vector2 at = ToMap(new Vector3(world.center.x, 0f, world.center.y));
            UiKit.PlaceCentered(go, at.x, at.y, world.width * m_zoneScale, world.height * m_zoneScale);
        }

        private static Image Dot(Transform parent, Sprite s, Color c, Vector2 at, float size)
        {
            GameObject go = UiKit.Box(parent, c);
            Image img = go.GetComponent<Image>();
            img.sprite = s;
            UiKit.PlaceCentered(go, at.x, at.y, size, size);
            return img;
        }

        private bool ZoneAllowed(AreaMarker m)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return false;
            if (!PrivateArea.CheckAccess(m.transform.position, 0f, true, false)) return false;
            return true;
        }

        private void ZoneChange(System.Action<AreaMarker> change)
        {
            AreaMarker m = ZoneSelected();
            if (m == null || !ZoneAllowed(m)) { Rebuild(); return; }
            change(m);
            Rebuild();
        }

        private void OnZoneMapClick(PointerEventData e)
        {
            if (e == null || m_zoneMap == null) return;
            if (m_drawSign != null)
            {
                // 0.97.0: a corner of the building's area
                if (!m_drawSign) { m_drawSign = null; Rebuild(); return; }
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(m_zoneMap, e.position, e.pressEventCamera, out Vector2 at)) return;
                Vector2 fc = new Vector2(at.x - ZoneMapSize / 2f, at.y + ZoneMapSize / 2f);
                Vector3 corner = m_zoneCenter + new Vector3(fc.x / m_zoneScale, 0f, fc.y / m_zoneScale);
                if (!m_drawHas) { m_drawFirst = corner; m_drawHas = true; Rebuild(); return; }
                m_drawSign.DrawRect(m_drawFirst, corner, m_drawFresh);
                m_drawFresh = false;
                m_drawHas = false;
                Rebuild();
                return;
            }
            AreaMarker m = ZoneSelected();
            if (!m_zoneMoving || m == null) { if (m_zoneSel.ID != 0) { m_zoneSel = ZDOID.None; Rebuild(); } return; }
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(m_zoneMap, e.position, e.pressEventCamera, out Vector2 local)) return;
            // The map's pivot is its top-left corner: x right, y down.
            Vector2 fromCentre = new Vector2(local.x - ZoneMapSize / 2f, local.y + ZoneMapSize / 2f);
            Vector3 world = m_zoneCenter + new Vector3(fromCentre.x / m_zoneScale, 0f, fromCentre.y / m_zoneScale);
            Player p = Player.m_localPlayer;
            if (!PrivateArea.CheckAccess(world, 0f, true, false) || !ZoneAllowed(m)) { m_zoneMoving = false; Rebuild(); return; }
            if (Geo.FlatLen(world - Center) > AreaMarker.RangeFor(m.m_kind, Radius))
            {
                p?.Message(MessageHud.MessageType.Center, $"Too far from the stone for a {KindName(m.m_kind).ToLower()} marker to count");
                return;
            }
            m.MoveTo(world);
            m_zoneMoving = false;
            Rebuild();
        }
    }
}
