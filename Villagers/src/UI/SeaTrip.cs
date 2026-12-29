using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// Sailing to a pin, on the player's side: "Sail to..." on the wheel's Helm page opens the big map, a click there picks a
    /// pin or any spot, "Sail where I look" takes the spot in sight that way, this game plans the way (SeaChart) and sends it to the ship (ShipCourse). The way shows as a line on the
    /// big map. When something that isn't on the map bars the way, another is planned round it from here.
    /// </summary>
    internal static class SeaTrip
    {
        private const int MostTries = 5; // ways round things in one trip

        private class Trip
        {
            public ZDOID Ship;
            public Vector3 To;
            public string Name;
            public bool Looked;              // a spot looked at, not picked on the map: as near as she gets will do
            public long Who;                 // the companion asked
            public int Most = HelmRules.Full;
            public List<float[]> Blocks = new List<float[]>();
            public int Seen, Tries;          // blocks dealt with; ways planned round them
            public List<SeaPoint> Offer;     // as near as she can get, when there's no way there
            public float OfferShort;
        }
        private static Trip s_trip;

        public static bool On => ShipCourse.On && VillagerConfig.SailToPin != null && VillagerConfig.SailToPin.Value;

        internal static void ResetWorld()
        {
            s_trip = null;
            s_pick = null;
            s_openAt = 0f;
            s_shown = null;
            s_shownAt = 0L;
            if (s_line != null) UnityEngine.Object.Destroy(s_line.transform.parent.gameObject);
            s_line = null;
            s_hint = null;
        }

        // ---------- picking on the map ----------

        private static Trip s_pick;          // the map is open for this one
        private static float s_openAt;       // the wheel closes first
        private static float s_pickedAt = -100f;
        private static string s_say = "";    // the line above the map, and until when
        private static float s_sayUntil;

        public static void Pick(Player p, Ship ship, Villager who, int most)
        {
            if (Game.m_noMap || Minimap.instance == null) { Say(p, "There's no map here to pick a place on"); return; }
            s_pick = new Trip { Ship = ShipCourse.ZdoOf(ship).m_uid, Who = who.Zdo.GetLong(TombReclaim.K_Uid, 0L), Most = most };
            s_openAt = Time.time + 0.15f;
        }

        /// <summary>To the spot the player looks at: a pin that isn't shown, with a way planned to it round rocks, shallows or land.</summary>
        public static void Look(Player p, Ship ship, Villager who, int most)
        {
            WorldGenerator world = WorldGenerator.instance;
            Minimap map = Minimap.instance;
            if (world == null || map == null || ZoneSystem.instance == null) { Say(p, "The map can't be read yet. Try again in a moment"); return; }
            Transform eyes = GameCamera.instance != null ? GameCamera.instance.transform : null;
            Vector3 at = ship.transform.position, dir = ShipSteering.Dir(ShipCourse.Heading(eyes != null ? eyes.forward : p.GetLookDir()));
            float water = ZoneSystem.instance.m_waterLevel, eye = Mathf.Max(3f, (eyes != null ? eyes.position.y : at.y + 3f) - water);
            float far = SightRules.Spot(eye, d => water - world.GetHeight(at.x + dir.x * d, at.z + dir.z * d), d => map.IsExplored(at + dir * d));
            s_pick = null;
            Begin(p, new Trip { Ship = ShipCourse.ZdoOf(ship).m_uid, Who = who.Zdo.GetLong(TombReclaim.K_Uid, 0L), Most = most, To = at + dir * far, Name = "the spot you saw", Looked = true }, "Looking for a way there...");
        }

        private static bool Picking => s_pick != null && s_openAt <= 0f;

        /// <summary>A click on the big map while picking. True: it was ours.</summary>
        private static bool Click(Minimap mm, Vector3 at)
        {
            if (!Picking) return Time.time - s_pickedAt < 0.6f; // the second half of a double click makes no pin
            Trip t = s_pick;
            s_pick = null;
            s_pickedAt = Time.time;
            t.To = at;
            t.Name = "";
            float best = mm.PinInteractRadius;
            foreach (Minimap.PinData pin in mm.m_pins)
            {
                if (pin.m_type == Minimap.PinType.Player || pin.m_type == Minimap.PinType.Ping || pin.m_type == Minimap.PinType.Shout) continue;
                if (pin.m_uiElement == null || !pin.m_uiElement.gameObject.activeInHierarchy) continue;
                float d = Utils.DistanceXZ(at, pin.m_pos);
                if (d >= best) continue;
                best = d;
                t.To = pin.m_pos;
                t.Name = string.IsNullOrEmpty(pin.m_name) ? "" : System.Text.RegularExpressions.Regex.Replace(Localization.instance.Localize(pin.m_name), "<[^>]*>|\\s+", " ").Trim();
            }
            Begin(Player.m_localPlayer, t, "Looking for a way there...");
            return true;
        }

        private static void Cancel(Player p)
        {
            s_pick = null;
            s_openAt = 0f;
            Say(p, "Never mind, no new course");
        }

        [HarmonyPatch(typeof(Minimap), nameof(Minimap.OnMapLeftClick))]
        private static class Minimap_OnMapLeftClick_Patch { private static bool Prefix(Minimap __instance) => !Click(__instance, __instance.ScreenToWorldPoint(ZInput.pointerPosition)); }

        /// <summary>A on a gamepad names a new pin in the middle of the map; while picking it picks that spot.</summary>
        [HarmonyPatch(typeof(Minimap), nameof(Minimap.ShowPinNameInput))]
        private static class Minimap_ShowPinNameInput_Patch { private static bool Prefix(Minimap __instance, Vector3 __0) => !Click(__instance, __0); }

        [HarmonyPatch(typeof(Minimap), nameof(Minimap.OnMapDblClick))]
        private static class Minimap_OnMapDblClick_Patch { private static bool Prefix() => !Picking && Time.time - s_pickedAt > 0.6f; }

        /// <summary>A right click takes a pin off the map; while picking it only cancels.</summary>
        [HarmonyPatch(typeof(Minimap), nameof(Minimap.RemovePinUnderPointer))]
        private static class Minimap_RemovePinUnderPointer_Patch
        {
            private static bool Prefix()
            {
                if (!Picking) return true;
                Cancel(Player.m_localPlayer);
                return false;
            }
        }

        // ---------- planning ----------

        /// <summary>The trip that can be carried on with on this ship, or null: its way was given up, or the sails are down.</summary>
        public static string CarryOnTo(Ship ship)
        {
            ZDO z = ShipCourse.ZdoOf(ship);
            Trip t = s_trip;
            if (z == null || t == null || t.Ship != z.m_uid || t.Offer != null) return null;
            bool sailing = ShipCourse.Has(z) && ShipCourse.RouteAt(z) != 0L && ShipCourse.Most(z) != HelmRules.Stop;
            if (sailing || Utils.DistanceXZ(ship.transform.position, t.To) < 60f) return null;
            return Place(t);
        }

        public static void CarryOn(Player p, Ship ship, Villager who)
        {
            Trip t = s_trip;
            if (t == null) return;
            t.Who = who.Zdo.GetLong(TombReclaim.K_Uid, 0L);
            t.Tries = 0;
            Begin(p, t, null);
        }

        /// <summary>How far short of the place she'd stop, when there was no way there; below 0: nothing to offer.</summary>
        public static float OfferShort(Ship ship)
        {
            ZDO z = ShipCourse.ZdoOf(ship);
            return z != null && s_trip != null && s_trip.Offer != null && s_trip.Ship == z.m_uid ? s_trip.OfferShort : -1f;
        }

        public static void TakeOffer(Player p, Ship ship, Villager who)
        {
            Trip t = s_trip;
            if (t == null || t.Offer == null) return;
            // from where she is now: the spot the offer ended at is water she can get to
            SeaPoint end = t.Offer[t.Offer.Count - 1];
            t.Offer = null;
            t.To = new Vector3(end.X, 0f, end.Z);
            t.Name = t.Name.Length > 0 && !t.Looked ? "near " + t.Name : "";
            t.Who = who.Zdo.GetLong(TombReclaim.K_Uid, 0L);
            Begin(p, t, null);
        }

        private static string Place(Trip t) => t.Name.Length > 0 ? t.Name : "the spot you picked";

        private static void Begin(Player p, Trip t, string say)
        {
            Ship ship = Net.Find<Ship>(t.Ship);
            if (p == null || ship == null) return;
            s_trip = t;
            t.Offer = null;
            t.Seen = ShipCourse.Blocks(ShipCourse.ZdoOf(ship));
            if (say != null) Say(p, say);
            if (!SeaChart.Plan(ship.transform.position, t.To, t.Blocks, ship.m_ashlandsReady, plan => Planned(t, plan)))
                Say(p, "The map can't be read yet. Try again in a moment");
        }

        private static void Planned(Trip t, SeaPlan plan)
        {
            Player p = Player.m_localPlayer;
            Ship ship = Net.Find<Ship>(t.Ship);
            if (p == null || ship == null || s_trip != t) return;
            if (plan == null) { Say(p, "No way could be worked out"); return; }
            if (ShipSeats.LeaderShip(p) != ship) return; // off the ship meanwhile
            string place = Place(t);
            if (plan.Answer == SeaAnswer.Route || (t.Looked && plan.Route != null))
            {
                Villager who = ShipCourse.Choose(ship, p.GetPlayerID(), Bonds.Find(t.Who));
                if (who == null) { Say(p, "None of your companions aboard can take the helm"); return; }
                float far = 0f;
                for (int i = 1; i < plan.Route.Count; i++) far += plan.Route[i - 1].To(plan.Route[i]);
                if (far < 25f) { Say(p, $"This is as near as the ship gets to {place}"); return; }
                ShipCourse.Sail(p, ship, who, plan.Route, place, t.Most);
                Say(p, $"{who.VName}: {place}, {Far(far)}" + (plan.Short > 60f ? $". She'll stop {Far(plan.Short)} short, in deep water" : ""));
                return;
            }
            t.Offer = plan.Route;
            t.OfferShort = plan.Short;
            // on the way there already: she can't get past, so she stops
            ZDO z = ShipCourse.ZdoOf(ship);
            if (ShipCourse.Barred(z)) ShipCourse.SetSail(p, ship, HelmRules.Stop);
            Say(p, Why(plan.Answer, place) + (plan.Route != null ? $". The Helm page can take you as near as {Far(plan.Short)}" : ""));
        }

        private static string Why(SeaAnswer a, string place)
        {
            switch (a)
            {
                case SeaAnswer.Unexplored: return $"You haven't explored {place}";
                case SeaAnswer.Fog: return $"Unexplored water is in the way to {place}";
                case SeaAnswer.Hot: return $"This ship would burn on the way to {place}";
                case SeaAnswer.NoSea: return "There's no deep water by the ship";
                default: return $"There's no way by water to {place}";
            }
        }

        public static string Far(float metres) => metres >= 950f ? $"{metres / 1000f:0.0} km" : $"{Mathf.Max(10f, Mathf.Round(metres / 10f) * 10f):0} m";

        private static void Say(Player p, string text)
        {
            s_say = text;
            s_sayUntil = Time.time + 8f;
            if (p != null) p.Message(MessageHud.MessageType.Center, text); // under the big map it can't be seen, hence the line above it
        }

        // ---------- every frame ----------

        public static void Tick(Player p)
        {
            SeaChart.Tick();
            Minimap mm = Minimap.instance;
            if (mm == null) return;
            if (s_pick != null)
            {
                if (s_openAt > 0f)
                {
                    if (Time.time < s_openAt) return;
                    s_openAt = 0f;
                    mm.SetMapMode(Minimap.MapMode.Large);
                }
                else if (mm.m_mode != Minimap.MapMode.Large) Cancel(p); // closed with Esc or M
            }
            Barred(p);
            Draw(p, mm);
        }

        /// <summary>Something not on the map bars the way: another way round it, from where she is.</summary>
        private static void Barred(Player p)
        {
            Trip t = s_trip;
            if (t == null || t.Offer != null || SeaChart.Busy) return;
            Ship ship = Net.Find<Ship>(t.Ship);
            ZDO z = ShipCourse.ZdoOf(ship);
            if (z == null || !ShipCourse.Barred(z) || ShipCourse.For(z) != p.GetPlayerID() || ShipCourse.Blocks(z) == t.Seen) return;
            Vector3 at = ShipCourse.BlockAt(z);
            Vector3 here = ship.transform.position;
            t.Blocks.Add(SeaRouteRules.Block(new SeaPoint(here.x, here.z), new SeaPoint(at.x, at.z), t.Tries));
            t.Most = Mathf.Max(HelmRules.Row, ShipCourse.Most(z));
            if (++t.Tries > MostTries)
            {
                t.Seen = ShipCourse.Blocks(z);
                ShipCourse.SetSail(p, ship, HelmRules.Stop);
                Say(p, $"There's too much in the way to {Place(t)}. The sails are down");
                return;
            }
            Begin(p, t, null);
        }

        // ---------- how far ----------

        private static ZDOID s_shownShip;
        private static long s_shownAt;
        private static RouteFollower s_shown;

        /// <summary>The way this ship is on, read once each time it changes; null when there's none.</summary>
        private static RouteFollower Way(Ship ship)
        {
            ZDO z = ShipCourse.ZdoOf(ship);
            long at = z != null && ShipCourse.Has(z) ? ShipCourse.RouteAt(z) : 0L;
            if (at == 0L) return null;
            if (at != s_shownAt || z.m_uid != s_shownShip)
            {
                List<SeaPoint> way = ShipCourse.Route(z);
                s_shown = way != null ? new RouteFollower(way) : null;
                s_shownAt = at;
                s_shownShip = z.m_uid;
            }
            if (s_shown != null) s_shown.Heading(ship.transform.position.x, ship.transform.position.z, 5f);
            return s_shown;
        }

        /// <summary>For the helmsman's card: the pin and what's left of the way.</summary>
        public static string Card(Villager v)
        {
            Ship ship = ShipCourse.SteeredBy(v);
            if (ship == null) return "";
            RouteFollower way = Way(ship);
            if (way == null) return ShipCourse.Most(ShipCourse.ZdoOf(ship)) == HelmRules.Stop ? "waiting" : CourseRules.Compass(ShipCourse.Head(ShipCourse.ZdoOf(ship)));
            string to = ShipCourse.To(ShipCourse.ZdoOf(ship));
            if (to.Length > 16) to = to.Substring(0, 15) + "...";
            return $"{to}, {Far(way.Left)}";
        }

        // ---------- the line on the map ----------

        private static RouteLine s_line;
        private static Text s_hint;

        private static void Draw(Player p, Minimap mm)
        {
            if (mm.m_mode != Minimap.MapMode.Large || mm.m_mapImageLarge == null) return;
            Ship ship = ShipSeats.LeaderShip(p);
            RouteFollower way = ship != null ? Way(ship) : null;
            string hint = Picking ? "Click a pin or any spot to sail there. Right-click to cancel" : Time.time < s_sayUntil ? s_say : "";
            if (s_line == null)
            {
                if (way == null && hint.Length == 0) return;
                var box = new GameObject("VLG_sea_way", typeof(RectTransform), typeof(RectMask2D));
                box.transform.SetParent(mm.m_mapImageLarge.transform, false);
                box.transform.SetAsFirstSibling(); // under the pins
                UiKit.Fill(box);
                var line = new GameObject("line", typeof(RectTransform), typeof(CanvasRenderer));
                line.transform.SetParent(box.transform, false);
                UiKit.Fill(line);
                s_line = line.AddComponent<RouteLine>();
                s_line.raycastTarget = false;
                s_line.color = UiKit.Orange;
                var text = new GameObject("hint", typeof(RectTransform));
                text.transform.SetParent(box.transform, false);
                var rt = (RectTransform)text.transform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.sizeDelta = new Vector2(-40f, 70f);
                rt.anchoredPosition = new Vector2(0f, -60f);
                s_hint = UiKit.Setup(text, "", UiKit.SizeHeading, TextAnchor.UpperCenter);
            }
            if (s_hint.text != hint) s_hint.text = hint;
            s_line.Show(mm, way != null ? way.Points : null, way != null ? way.Passed : 0, ship != null ? ship.transform.position : Vector3.zero);
        }

        /// <summary>The way as one thin line over the map's picture: from the ship along what's left of it.</summary>
        private class RouteLine : MaskableGraphic
        {
            private readonly List<Vector2> m_at = new List<Vector2>();

            public void Show(Minimap mm, List<SeaPoint> way, int passed, Vector3 ship)
            {
                if (way == null && m_at.Count == 0) return;
                m_at.Clear();
                if (way != null)
                {
                    Rect uv = mm.m_mapImageLarge.uvRect, r = rectTransform.rect;
                    m_at.Add(Spot(mm, uv, r, ship.x, ship.z));
                    for (int i = passed + 1; i < way.Count; i++) m_at.Add(Spot(mm, uv, r, way[i].X, way[i].Z));
                }
                SetVerticesDirty();
            }

            private static Vector2 Spot(Minimap mm, Rect uv, Rect r, float x, float z)
            {
                mm.WorldToMapPoint(new Vector3(x, 0f, z), out float mx, out float my);
                return new Vector2(r.xMin + (mx - uv.xMin) / uv.width * r.width, r.yMin + (my - uv.yMin) / uv.height * r.height);
            }

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                Strip(vh, 3.2f, new Color(0f, 0f, 0f, 0.6f)); // a dark edge, to show on light water
                Strip(vh, 1.7f, color);
            }

            private void Strip(VertexHelper vh, float half, Color c)
            {
                for (int i = 1; i < m_at.Count; i++)
                {
                    Vector2 a = m_at[i - 1], b = m_at[i], d = b - a;
                    if (d.sqrMagnitude < 0.01f) continue;
                    d = d.normalized * half;
                    var n = new Vector2(-d.y, d.x);
                    a -= d * 0.5f;
                    b += d * 0.5f;
                    int v = vh.currentVertCount;
                    vh.AddVert(a + n, c, Vector2.zero);
                    vh.AddVert(b + n, c, Vector2.zero);
                    vh.AddVert(b - n, c, Vector2.zero);
                    vh.AddVert(a - n, c, Vector2.zero);
                    vh.AddTriangle(v, v + 1, v + 2);
                    vh.AddTriangle(v, v + 2, v + 3);
                }
            }
        }
    }
}
