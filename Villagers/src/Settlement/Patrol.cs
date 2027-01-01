using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Guard patrol routes.
    ///
    /// A route is up to 12 light sources (standing torches, braziers, sconces, fires: anything with the game's Fireplace).
    /// Press Route in your guard's panel, press E on each light in order (numbers float above them
    /// as you go), then press E on the guard (or the Barracks sign) to finish. Pressing E on a light that's already in the route does nothing;
    /// Esc cancels. Finishing with no lights clears the route.
    ///
    /// The guard walks a smooth curve through the points, pauses a few seconds at each, and loops when the last point is
    /// near the first, or walks back and forth when the ends are far apart. Two guards on one route start apart.
    /// A light that's been removed is skipped (the guard's hover says so). Guards top up a light's fuel when it's low,
    /// from their pack or the settlement's chests (Storehouse first). The route is drawn on the ground for you while
    /// you hold the hammer.
    ///
    /// A guard walks it on their own shifts: by day, in the evening or at night (see ShiftRules).
    /// </summary>
    internal static class Patrol
    {
        internal const string K_RouteName = "vlg_patrol", K_ShiftName = "vlg_shift"; // by name, for Carry
        internal static readonly int K_Route = K_RouteName.GetStableHashCode();
        /// <summary>A guard's shift from before there were day, evening and night slots; only read now (ShiftRules.Read).</summary>
        internal static readonly int K_Shift = K_ShiftName.GetStableHashCode();
        internal static readonly int K_Next = "vlg_patrol_next".GetStableHashCode();

        // ---------- the saved route ----------

        // "user:id:prefab:x:y:z" for each light, with ; between. The game gives every object a new id each time the world
        // is loaded, so the id alone only finds a light until then: after that the light is found by what it is and where
        // it stands. Before 1.1.0 only "user:id" was saved; those routes can't be read any more once the world has been
        // loaded again, and have to be set once more.

        /// <summary>One light of a route, as saved.</summary>
        internal struct Light
        {
            public ZDOID Id;
            public int Prefab;  // 0: saved before 1.1.0, only the id
            public Vector3 Pos;

            public bool Is(ZDO z) => z != null && (Prefab == 0 ? z.m_uid == Id : z.GetPrefab() == Prefab && (z.GetPosition() - Pos).sqrMagnitude < 1f);
        }

        private class Placed
        {
            public ZDOID Id;
            public float Next;
        }

        private static readonly Dictionary<string, List<Light>> s_parsed = new Dictionary<string, List<Light>>();
        private static readonly Dictionary<Light, Placed> s_placed = new Dictionary<Light, Placed>();

        public static string RouteText(Villager v) => v.IsValid ? v.Zdo.GetString(K_Route, "") : "";

        public static List<Light> Points(Villager v) => Parse(RouteText(v));

        public static List<Light> Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return new List<Light>();
            if (s_parsed.TryGetValue(s, out List<Light> cached)) return cached;
            var list = new List<Light>();
            foreach (string part in s.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = part.Split(':');
                if (f.Length < 2 || !long.TryParse(f[0], out long user) || !uint.TryParse(f[1], out uint id)) continue;
                var l = new Light { Id = new ZDOID(user, id) };
                if (f.Length >= 6 && int.TryParse(f[2], out int prefab) && Num(f[3], out float x) && Num(f[4], out float y) && Num(f[5], out float z))
                {
                    l.Prefab = prefab;
                    l.Pos = new Vector3(x, y, z);
                }
                list.Add(l);
            }
            if (s_parsed.Count > 200) s_parsed.Clear();
            s_parsed[s] = list;
            return list;
        }

        private static bool Num(string s, out float f) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f);

        public static string Format(List<ZDOID> ids)
        {
            var parts = new List<string>();
            foreach (ZDOID id in ids)
            {
                ZDO z = ZDOMan.instance != null ? ZDOMan.instance.GetZDO(id) : null;
                if (z == null) continue; // removed while you were setting the route
                Vector3 at = z.GetPosition();
                parts.Add(string.Format(CultureInfo.InvariantCulture, "{0}:{1}:{2}:{3:0.##}:{4:0.##}:{5:0.##}", id.UserID, id.ID, z.GetPrefab(), at.x, at.y, at.z));
            }
            return string.Join(";", parts);
        }

        /// <summary>The light itself, or null when it's gone (or this game hasn't been told of it).</summary>
        internal static ZDO Find(Light l)
        {
            if (ZDOMan.instance == null) return null;
            ZDO z = ZDOMan.instance.GetZDO(l.Id);
            if (l.Is(z)) return z;
            if (l.Prefab == 0) return null;
            if (s_placed.TryGetValue(l, out Placed was))
            {
                z = ZDOMan.instance.GetZDO(was.Id);
                if (l.Is(z)) return z;
                if (Time.time < was.Next) return null;
            }
            else
            {
                if (s_placed.Count > 500) s_placed.Clear();
                s_placed[l] = was = new Placed();
            }
            was.Next = Time.time + 10f; // not there: look again in a while
            was.Id = ZdoLinks.FindAt(l.Prefab, l.Pos);
            return was.Id.IsNone() ? null : ZDOMan.instance.GetZDO(was.Id);
        }

        public static bool HasRoute(Villager v) => RouteText(v).Length > 0;

        /// <summary>Where the route's points are now. Missing points (the light was removed) are skipped and counted.</summary>
        public static List<Vector3> Resolve(List<Light> lights, out int missing)
        {
            missing = 0;
            var pts = new List<Vector3>();
            if (ZDOMan.instance == null) return pts;
            foreach (Light l in lights)
            {
                ZDO z = Find(l);
                if (z == null) { missing++; continue; }
                pts.Add(z.GetPosition());
            }
            return pts;
        }

        /// <summary>The route point nearest a place (for the raid alarm), or null with no route.</summary>
        public static Vector3? NearestPoint(Villager v, Vector3 pos)
        {
            List<Vector3> pts = Resolve(Points(v), out _);
            if (pts.Count == 0) return null;
            return pts.OrderBy(p => Vector3.Distance(p, pos)).First();
        }

        // ---------- the smooth curve ----------

        /// <summary>
        /// A Catmull-Rom curve through the points, 8 steps a segment. stops[i] is the curve index of point i.
        /// loop is true when the last point is near enough to the first to close the ring.
        /// </summary>
        public static List<Vector3> Curve(List<Vector3> pts, out List<int> stops, out bool loop)
        {
            stops = new List<int>();
            var curve = new List<Vector3>();
            int n = pts.Count;
            loop = n >= 3 && Vector3.Distance(pts[0], pts[n - 1]) <= VillagerConfig.PatrolLoopDistance.Value;
            if (n == 0) return curve;
            if (n == 1) { curve.Add(pts[0]); stops.Add(0); return curve; }

            const int steps = 8;
            int segs = loop ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                Vector3 p0 = pts[loop ? (i - 1 + n) % n : Mathf.Max(0, i - 1)];
                Vector3 p1 = pts[i];
                Vector3 p2 = pts[(i + 1) % n];
                Vector3 p3 = pts[loop ? (i + 2) % n : Mathf.Min(n - 1, i + 2)];
                stops.Add(curve.Count);
                for (int k = 0; k < steps; k++)
                {
                    float t = k / (float)steps;
                    curve.Add(CatmullRom(p0, p1, p2, p3, t));
                }
            }
            if (!loop) { stops.Add(curve.Count); curve.Add(pts[n - 1]); }
            return curve;
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        // ---------- setting a route ----------

        private static Villager s_editing;
        private static readonly List<ZDOID> s_new = new List<ZDOID>();

        public static bool IsEditing(Villager v) => v != null && s_editing == v;

        /// <summary>A route is being set (Esc cancels it).</summary>
        public static bool Editing => s_editing != null;

        /// <summary>Route in your guard's panel: start setting their route; pressed again: cancel.</summary>
        public static void StartOrCancel(Player p, Villager v)
        {
            if (s_editing != null)
            {
                p.Message(MessageHud.MessageType.Center, "Patrol route cancelled");
                s_editing = null;
                s_new.Clear();
                return;
            }
            if (v == null) return;
            if (!v.IsMine(p)) { p.Message(MessageHud.MessageType.Center, $"Owner: {v.OwnerName}"); return; }
            if (!v.Holds(Villager.JobType.Guard))
            {
                p.Message(MessageHud.MessageType.Center, $"{v.VName} isn't a Guard");
                return;
            }
            if (!Tiers.Opens(Tiers.HomeOf(v), "patrols", Tiers.Homestead)) { p.Message(MessageHud.MessageType.Center, Closed); return; }
            s_editing = v;
            s_new.Clear();
            p.Message(MessageHud.MessageType.Center,
                $"E on lights in order, then on {v.VName}. Esc cancels");
        }

        /// <summary>Why routes can't be set here yet.</summary>
        internal static string Closed => Tree.On ? Tree.Says("patrols") : "Routes open at " + Tiers.Name(Tiers.Homestead);

        internal static int MaxPoints => Mathf.Clamp(VillagerConfig.MaxPatrolPoints.Value, 1, 30);

        /// <summary>E on a light while setting a route. True = handled (the light isn't fuelled or lit).</summary>
        public static bool OnLight(Fireplace f, Humanoid user, bool hold)
        {
            if (s_editing == null || hold || f == null || user != Player.m_localPlayer) return false;
            Player p = (Player)user;
            if (!s_editing || !s_editing.IsValid) { s_editing = null; return false; }
            ZNetView nv = f.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid()) return true;
            ZDOID id = nv.GetZDO().m_uid;
            int at = s_new.IndexOf(id);
            if (at >= 0) { p.Message(MessageHud.MessageType.Center, $"Already point {at + 1}"); return true; }
            if (s_new.Count >= MaxPoints) { p.Message(MessageHud.MessageType.Center, $"{MaxPoints} at most. E on {s_editing.VName} finishes"); return true; }
            if (s_new.Count > 0 && Vector3.Distance(f.transform.position, s_editing.Center) > s_editing.Radius + 40f)
            {
                p.Message(MessageHud.MessageType.Center, "Too far");
                return true;
            }
            s_new.Add(id);
            Label(f.gameObject, (s_new.Count).ToString());
            p.Message(MessageHud.MessageType.TopLeft, $"Patrol point {s_new.Count} for {s_editing.VName}");
            return true;
        }

        /// <summary>E on the guard while setting their route: save it.</summary>
        public static void Finish(Player p)
        {
            Villager v = s_editing;
            s_editing = null;
            if (v == null || !v.IsValid) return;
            string route = Format(s_new);
            v.RequestPatrol(route);
            if (s_new.Count == 0) p.Message(MessageHud.MessageType.Center, "Patrol cleared");
            else
            {
                List<Vector3> pts = Resolve(Parse(route), out _);
                Curve(pts, out _, out bool loop);
                p.Message(MessageHud.MessageType.Center, $"Round saved: {s_new.Count} point{(s_new.Count == 1 ? "" : "s")}{(loop ? ", loop" : "")}");
            }
            s_new.Clear();
        }

        // Numbers above the lights while setting a route: the game's own floating NPC text, found by name.
        private static MethodInfo s_npcText;
        private static bool s_npcTextLooked;

        private static void Label(GameObject go, string text)
        {
            try
            {
                if (!s_npcTextLooked)
                {
                    s_npcTextLooked = true;
                    s_npcText = AccessTools.Method(typeof(Chat), "SetNpcText");
                    if (s_npcText == null) Plugin.Log.LogWarning("Chat.SetNpcText not found; no numbers over patrol points");
                }
                if (s_npcText == null || Chat.instance == null) return;
                ParameterInfo[] ps = s_npcText.GetParameters();
                if (ps.Length != 7) return;
                s_npcText.Invoke(Chat.instance, new object[] { go, Vector3.up * 1.5f, 30f, 120f, "", text, true });
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Could not label a patrol point: {e.Message}"); }
        }

        // ---------- hover text ----------

        public static string LightHover(Fireplace f)
        {
            ZNetView nv = f.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid()) return "";
            ZDOID id = nv.GetZDO().m_uid;
            var lines = new List<string>();
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || !v.IsValid || !HasRoute(v)) continue;
                int i = Points(v).FindIndex(l => l.Is(nv.GetZDO()));
                if (i >= 0) lines.Add($"Patrol point {i + 1}: {v.VName}");
            }
            if (s_editing != null)
            {
                int at = s_new.IndexOf(id);
                lines.Add(at >= 0 ? $"<color=yellow>Point {at + 1}</color>"
                                  : $"[<color=yellow><b>$KEY_Use</b></color>] Add point {s_new.Count + 1}");
            }
            return lines.Count == 0 ? "" : "\n" + string.Join("\n", lines);
        }

        // ---------- drawing the route while the hammer is out ----------

        private class Drawn { public LineRenderer Line; public string From = ""; }
        private static readonly Dictionary<ZDOID, Drawn> s_drawn = new Dictionary<ZDOID, Drawn>();
        private static Material s_mat;
        private static bool s_noShader;
        private static float s_drawCheck;

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            foreach (Drawn d in s_drawn.Values) if (d.Line != null) UnityEngine.Object.Destroy(d.Line.gameObject);
            s_drawn.Clear();
            s_parsed.Clear();
            s_placed.Clear();
            s_editing = null;
            s_new.Clear();
            s_drawCheck = 0f;
        }

        public static void DrawTick()
        {
            if (s_noShader || Time.time < s_drawCheck) return;
            s_drawCheck = Time.time + 0.25f;
            Player p = Player.m_localPlayer;
            ItemDrop.ItemData held = p != null ? p.GetRightItem() : null;
            bool hammer = held != null && held.m_shared.m_buildPieces != null;

            var seen = new HashSet<ZDOID>();
            if (hammer)
            {
                foreach (Villager v in Villager.Instances)
                {
                    if (v == null || !v.IsValid || !v.IsMine(p) || !HasRoute(v)) continue;
                    if (Vector3.Distance(v.Center, p.transform.position) > v.Radius + 80f) continue;
                    ZDOID key = v.Zdo.m_uid;
                    seen.Add(key);
                    if (!s_drawn.TryGetValue(key, out Drawn d) || d.Line == null)
                    {
                        d = new Drawn { Line = MakeLine() };
                        if (d.Line == null) return;
                        s_drawn[key] = d;
                    }
                    d.Line.gameObject.SetActive(true);
                    string from = RouteText(v);
                    if (d.From != from) { d.From = from; Fill(d.Line, from); }
                }
            }
            foreach (KeyValuePair<ZDOID, Drawn> kv in s_drawn)
                if (!seen.Contains(kv.Key) && kv.Value.Line != null && kv.Value.Line.gameObject.activeSelf) kv.Value.Line.gameObject.SetActive(false);
        }

        private static LineRenderer MakeLine()
        {
            if (s_mat == null)
            {
                Shader sh = Shader.Find("Sprites/Default");
                if (sh == null) { s_noShader = true; Plugin.Log.LogWarning("No line shader; patrol routes won't be drawn"); return null; }
                s_mat = new Material(sh) { color = new Color(1f, 0.85f, 0.3f, 0.8f) };
            }
            var go = new GameObject("vlg_patrol_line");
            UnityEngine.Object.DontDestroyOnLoad(go);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.material = s_mat;
            lr.widthMultiplier = 0.12f;
            lr.useWorldSpace = true;
            lr.startColor = lr.endColor = new Color(1f, 0.85f, 0.3f, 0.8f);
            return lr;
        }

        private static void Fill(LineRenderer lr, string route)
        {
            List<Vector3> pts = Resolve(Parse(route), out _);
            List<Vector3> curve = Curve(pts, out _, out bool loop);
            for (int i = 0; i < curve.Count; i++) curve[i] = Ground(curve[i]) + Vector3.up * 0.25f;
            lr.loop = loop;
            lr.positionCount = curve.Count;
            lr.SetPositions(curve.ToArray());
        }

        private static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 10f, Mover.SolidMask)) return hit.point;
            return p;
        }

    }

    /// <summary>One guard walking its route (on the game that runs it).</summary>
    internal class PatrolWalker
    {
        private readonly Villager V;

        // ---------- the automatic patrol, for a guard with no route of lights ----------
        // Twelve points round the settlement's outskirts (at 80% of its radius, moved onto the settlement map's nearest
        // open ground) and its centre. All of them lie where a guard can walk dry from one to the next (SettlementMap.RoundPart),
        // so none is across water or at the foot of a cliff; the way between them is planned the same way (Mover.OnRound). A lap goes half way round, straight through the centre back to where it began,
        // round the other half, and through the centre again; each lap starts two points further on, so the crossings
        // change. Guards pause at every third point and in the centre. Several guards start spread over the route.

        private readonly List<Vector3> m_auto = new List<Vector3>();
        private readonly List<bool> m_autoStop = new List<bool>();
        private int m_autoMap = -1, m_autoI = -1, m_autoLap;
        private float m_autoPause = -1f, m_autoLast = -100f;
        private int m_autoPausedAt = -1;
        private const int Ring = 12;

        private void BuildAuto(SettlementMap map)
        {
            m_auto.Clear();
            m_autoStop.Clear();
            m_autoMap = map.Version;
            var ring = new List<Vector3>(Ring);
            int part = map.RoundPart();
            float r = V.Radius * 0.8f;
            for (int i = 0; i < Ring; i++)
            {
                float a = i * Mathf.PI * 2f / Ring;
                Vector3 want = V.Center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                // Water or a cliff out there: come inward until there's ground.
                Vector3 at = want;
                bool ok = false;
                for (float k = 1f; k >= 0.2f && !ok; k -= 0.1f)
                    ok = map.RoundNear(V.Center + (want - V.Center) * k, 4f, 60f, part, out at);
                if (ok && ring.Exists(o => o != Vector3.zero && Geo.FlatLen(o - at) < 3f)) ok = false; // two brought in to the same place
                ring.Add(ok ? at : Vector3.zero);
            }
            bool centreOk = map.RoundNear(V.Center, 10f, 60f, part, out Vector3 centre);
            int start = (m_autoLap * 2) % Ring;
            void Add(Vector3 p, bool stop) { if (p != Vector3.zero) { m_auto.Add(p); m_autoStop.Add(stop); } }
            for (int k = 0; k <= Ring / 2; k++) { int i = (start + k) % Ring; Add(ring[i], i % 3 == 0); }
            if (centreOk) Add(centre, true);
            for (int k = 0; k <= Ring / 2; k++) { int i = ((start - k) % Ring + Ring) % Ring; Add(ring[i], i % 3 == 0); }
            if (centreOk) Add(centre, true);
        }

        /// <summary>Walks the automatic route. False when there's no settlement map yet (the game's guard AI runs instead).</summary>
        public bool TickAuto(float dt)
        {
            if (!VillagerConfig.GuardAutoPatrol.Value || !V.HasHome) return false;
            SettlementMap map = SettlementMap.For(V.Center, V.Radius);
            if (map == null || !map.Ready) return false;
            if (m_auto.Count == 0 || m_autoMap != map.Version)
            {
                BuildAuto(map);
                m_autoI = -1;
            }
            if (m_auto.Count < 3) return false;
            if (m_autoI < 0 || m_autoI >= m_auto.Count || Time.time - m_autoLast > 5f)
            {
                // Back after a fight or a break, or just starting: the nearest point (several guards: spread out by rank).
                List<Villager> guards = Villager.Instances.Where(o => o != null && o.IsValid && o.CurrentMode == Villager.Mode.Work
                    && o.OnDuty(Villager.JobType.Guard) && !Patrol.HasRoute(o) && Vector3.Distance(o.Center, V.Center) < 1f)
                    .OrderBy(o => o.Zdo.m_uid.ID).ToList();
                int rank = Mathf.Max(0, guards.IndexOf(V));
                m_autoI = m_autoI < 0 && guards.Count > 1 ? rank * m_auto.Count / guards.Count : NearestAuto(V.transform.position);
            }
            m_autoLast = Time.time;
            Vector3 goal = m_auto[m_autoI];
            if (Geo.FlatLen(V.transform.position - goal) > 1.6f)
            {
                if (!Walk(goal, 1.2f, dt)) m_autoI = (m_autoI + 1) % m_auto.Count; // no dry way there: the next one
                V.SetStatus("on patrol round the settlement");
                return true;
            }
            m_noWay = 0;
            if (m_autoStop[m_autoI] && m_autoPausedAt != m_autoI)
            {
                m_autoPausedAt = m_autoI;
                m_autoPause = Time.time + VillagerConfig.PatrolPause.Value;
            }
            if (m_autoStop[m_autoI] && Time.time < m_autoPause)
            {
                V.StopMoving();
                if (Time.time >= m_lookAt)
                {
                    m_lookAt = Time.time + 1.5f;
                    V.m_ai.LookAt(V.transform.position + Quaternion.Euler(0f, UnityEngine.Random.Range(-150f, 150f), 0f) * V.transform.forward * 5f);
                }
                V.SetStatus("on patrol, keeping watch");
                return true;
            }
            m_autoI++;
            if (m_autoI >= m_auto.Count)
            {
                m_autoLap++;
                BuildAuto(map); // the next lap crosses somewhere else
                m_autoI = 0;
            }
            return true;
        }

        private int m_noWay;         // stops in a row they couldn't get to
        private float m_anyWayUntil; // cut off from the round (a fight took them over the water): any way back till then

        /// <summary>Toward a stop by dry, level ways. False when there's none: on to the next stop.</summary>
        private bool Walk(Vector3 goal, float reach, float dt)
        {
            if (Time.time < m_anyWayUntil) { V.MoveTo(goal, reach, dt); return true; }
            V.m_mover.OnRound = true;
            try { V.MoveTo(goal, reach, dt); }
            finally { V.m_mover.OnRound = false; }
            if (!V.m_mover.NoRound) return true;
            V.StopMoving(); // a new trip next time
            if (++m_noWay < 4) return false;
            m_noWay = 0;
            m_anyWayUntil = Time.time + 30f;
            return true;
        }

        private int NearestAuto(Vector3 pos)
        {
            int best = 0;
            float bd = float.MaxValue;
            for (int i = 0; i < m_auto.Count; i++)
            {
                float d = Geo.FlatLen(m_auto[i] - pos);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }
        private List<Vector3> m_curve = new List<Vector3>();
        private List<int> m_stops = new List<int>();
        private readonly List<bool> m_skip = new List<bool>(); // by point of the curve: in the water, on a cliff or cut off
        private object m_skipMap;
        private bool m_skipOld = true;
        private bool m_loop;
        private string m_builtFrom = "";
        private float m_builtAt = -100f;
        private int m_i = -1;
        private int m_dir = 1;
        private float m_pauseUntil = -1f;
        private int m_pausedAt = -1;
        private float m_lastTick = -100f;
        private float m_lookAt;

        /// <summary>How close to a light counts as being at that stop.</summary>
        private const float StopReach = 2.8f;

        public PatrolWalker(Villager v) { V = v; }

        /// <summary>Walks the route. False when there's no usable route (the game's own guard AI runs instead).</summary>
        public bool Tick(float dt)
        {
            string route = Patrol.RouteText(V);
            if (route != m_builtFrom || Time.time - m_builtAt > 10f) Build(route);
            if (m_curve.Count == 0) return false;
            Dry();
            if (m_skip.TrueForAll(s => s)) return false; // not one light they can get to dry

            // Coming back to the route after a fight or a break: rejoin at the nearest part of it.
            if (Time.time - m_lastTick > 2f || m_i < 0 || m_i >= m_curve.Count) m_i = Nearest(V.transform.position);
            m_lastTick = Time.time;

            for (int k = 0; k < m_curve.Count * 2 && m_skip[m_i]; k++) Advance();
            int stop = m_stops.IndexOf(m_i);
            Vector3 goal = m_curve[m_i];
            // A stop is a light: being within 3 m of it is enough, so the guard waits beside it, not on top of it.
            if (Geo.FlatLen(V.transform.position - goal) > (stop >= 0 ? StopReach : 1.4f))
            {
                if (!Walk(goal, stop >= 0 ? StopReach - 0.5f : 1.3f, dt)) { Advance(); return true; }
                int next = NextStop();
                V.SetStatus($"on patrol, heading for point {next + 1} of {m_stops.Count}");
                return true;
            }

            m_noWay = 0;
            if (stop >= 0 && m_pausedAt != m_i)
            {
                m_pausedAt = m_i;
                m_pauseUntil = Time.time + VillagerConfig.PatrolPause.Value;
                TopUp(stop);
            }
            if (stop >= 0 && Time.time < m_pauseUntil)
            {
                V.StopMoving();
                if (Time.time >= m_lookAt)
                {
                    m_lookAt = Time.time + 1.5f;
                    V.m_ai.LookAt(V.transform.position + Quaternion.Euler(0f, UnityEngine.Random.Range(-120f, 120f), 0f) * V.transform.forward * 5f);
                }
                V.SetStatus($"on patrol, watching at point {stop + 1}");
                return true;
            }
            Advance();
            return true;
        }

        private void Build(string route)
        {
            m_builtFrom = route;
            m_builtAt = Time.time;
            List<Vector3> pts = Patrol.Resolve(Patrol.Parse(route), out _);
            int oldCount = m_curve.Count;
            m_curve = Patrol.Curve(pts, out m_stops, out m_loop);
            m_skipOld = true;
            if (m_curve.Count == 0) { m_i = -1; return; }
            if (oldCount != m_curve.Count || m_i < 0)
            {
                // Two guards on one route start apart: each takes its share of the route from its rank among them.
                List<Villager> same = Villager.Instances
                    .Where(o => o != null && o.IsValid && Patrol.RouteText(o) == route)
                    .OrderBy(o => o.Zdo.m_uid.ID).ToList();
                int rank = Mathf.Max(0, same.IndexOf(V));
                int stopIdx = same.Count > 1 ? (rank * m_stops.Count / same.Count) % m_stops.Count : 0;
                m_i = same.Count > 1 ? m_stops[stopIdx] : Nearest(V.transform.position);
                m_pausedAt = -1;
            }
        }

        /// <summary>
        /// Moves the curve's points onto ground a guard can walk dry, all in one part of the settlement. One with none near is
        /// passed over: the way between the rest is planned round it. Points outside the settlement's map stay unless they're wet.
        /// </summary>
        private void Dry()
        {
            SettlementMap map = V.HasHome ? SettlementMap.For(V.Center, V.Radius) : null;
            object now = map != null && map.Ready ? map.Stamp : null;
            if (!m_skipOld && ReferenceEquals(now, m_skipMap)) return;
            m_skipOld = false;
            m_skipMap = now;
            m_skip.Clear();
            int part = now != null ? map.RoundPart() : -1;
            for (int i = 0; i < m_curve.Count; i++)
            {
                Vector3 p = m_curve[i];
                bool stop = m_stops.Contains(i), skip = false;
                if (now == null || Geo.FlatLen(p - V.Center) > V.Radius)
                    skip = !stop && ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(p, out float h) && !PatrolRules.IsDry(h, ZoneSystem.instance.m_waterLevel);
                else if (map.RoundNear(p, stop ? StopReach - 0.3f : 2f, stop ? 8f : 5f, part, out Vector3 at)) m_curve[i] = at;
                else skip = true;
                m_skip.Add(skip);
            }
        }

        private void Advance()
        {
            int n = m_curve.Count;
            if (n <= 1) return;
            if (m_loop) m_i = (m_i + 1) % n;
            else
            {
                if (m_i + m_dir >= n || m_i + m_dir < 0) m_dir = -m_dir;
                m_i += m_dir;
            }
            int next = NextStop();
            if (V.IsRunHere && V.Zdo.GetInt(Patrol.K_Next, 0) != next + 1) V.Zdo.Set(Patrol.K_Next, next + 1);
        }

        private int NextStop()
        {
            int n = m_curve.Count;
            int i = m_i;
            int dir = m_dir;
            for (int k = 0; k < n * 2; k++)
            {
                int s = m_stops.IndexOf(i);
                if (s >= 0) return s;
                if (m_loop) i = (i + 1) % n;
                else
                {
                    if (i + dir >= n || i + dir < 0) dir = -dir;
                    i += dir;
                }
            }
            return 0;
        }

        private int Nearest(Vector3 pos)
        {
            int best = 0;
            float bd = float.MaxValue;
            for (int i = 0; i < m_curve.Count; i++)
            {
                float d = Geo.FlatLen(m_curve[i] - pos);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>Tops up a light below 30% fuel: from the pack, else the Storehouse, else any settlement chest.</summary>
        private void TopUp(int stop)
        {
            if (!VillagerConfig.GuardFuelTopUp.Value || ZNetScene.instance == null) return;
            // stop counts only the points that still exist; find the matching light.
            int seen = -1;
            ZDO zdo = null;
            foreach (Patrol.Light l in Patrol.Parse(m_builtFrom))
            {
                ZDO z = Patrol.Find(l);
                if (z == null) continue;
                if (++seen == stop) { zdo = z; break; }
            }
            if (zdo == null) return;
            ZNetView inst = ZNetScene.instance.FindInstance(zdo);
            GameObject go = inst != null ? inst.gameObject : null;
            Fireplace f = go != null ? go.GetComponent<Fireplace>() : null;
            if (f == null || f.m_infiniteFuel || f.m_fuelItem == null || f.m_maxFuel <= 0f) return;
            ZNetView nv = f.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid()) return;
            float fuel = nv.GetZDO().GetFloat(ZDOVars.s_fuel, 0f);
            if (!Refuel.Dead(fuel)) return; // only a fire that has gone out

            string prefab = f.m_fuelItem.gameObject.name;
            int need = Mathf.FloorToInt(f.m_maxFuel - fuel);
            int added = 0;
            Settlement s = Settlement.For(V.Center, V.Radius);
            List<Container> chests = s.ChestsIn(RoleSign.Role.Storehouse).Concat(s.Chests()).Distinct().ToList();
            for (int k = 0; k < need; k++)
            {
                ItemDrop.ItemData mine = V.PackReady ? V.Pack.GetAllItems().FirstOrDefault(it => !it.m_equipped && ItemUtil.PrefabName(it) == prefab) : null;
                if (mine != null) V.Pack.RemoveItem(mine, 1);
                else if (!ChestUtil.TakeOne(chests, prefab)) break;
                nv.InvokeRPC("RPC_AddFuel");
                added++;
            }
            if (added > 0)
            {
                V.SetStatus($"on patrol, topped up a light ({added} {Localization.instance.Localize(f.m_fuelItem.m_itemData.m_shared.m_name)})");
            }
        }
    }

    [HarmonyPatch(typeof(Fireplace), nameof(Fireplace.Interact))]
    internal static class Fireplace_Interact_Patch
    {
        private static bool Prefix(Fireplace __instance, Humanoid __0, bool __1, ref bool __result)
        {
            if (!Patrol.OnLight(__instance, __0, __1)) return true;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Fireplace), nameof(Fireplace.GetHoverText))]
    internal static class Fireplace_GetHoverText_Patch
    {
        private static void Postfix(Fireplace __instance, ref string __result)
        {
            try
            {
                string extra = Patrol.LightHover(__instance);
                if (extra.Length > 0) __result += Localization.instance.Localize(extra);
            }
            catch { }
        }
    }
}
