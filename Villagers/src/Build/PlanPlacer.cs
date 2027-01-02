using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace Villagers
{
    /// <summary>A building drawn in light: each piece as a see-through box with its edges, all of them in one mesh, so a big one costs two draws.</summary>
    internal sealed class PlanGlow
    {
        private const int MostBoxes = 7000;
        private static Material s_mat;
        private static bool s_none;
        private Mesh m_mesh;

        /// <summary>which: the numbers of the pieces to draw.</summary>
        public PlanGlow(IList<PlanPart> parts, IList<int> which)
        {
            int each = Mathf.Clamp(MostBoxes / Mathf.Max(1, which.Count), 1, 6);
            var at = new List<Vector3>();
            var tri = new List<int>();
            var line = new List<int>();
            foreach (int k in which)
            {
                PlanPart p = parts[k];
                PlanParts.Info i = PlanParts.Of(p.Prefab);
                if (i.Go == null) continue;
                Matrix4x4 m = Matrix4x4.TRS(PlanParts.Pos(p), PlanParts.Rot(p), PlanParts.Scale(p));
                if (i.Slab != null)
                {
                    int s = at.Count;
                    foreach (Vector3 c in i.Slab) at.Add(m.MultiplyPoint3x4(c));
                    tri.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
                    line.AddRange(new[] { s, s + 1, s + 1, s + 2, s + 2, s + 3, s + 3, s });
                    continue;
                }
                int n = 0;
                foreach (KeyValuePair<Matrix4x4, Bounds> part in i.Shape)
                {
                    if (n++ >= each) break;
                    int s = at.Count;
                    Matrix4x4 mm = m * part.Key;
                    for (int c = 0; c < 8; c++) at.Add(mm.MultiplyPoint3x4(PlanParts.Corner(part.Value, c)));
                    foreach (int t in s_faces) tri.Add(s + t);
                    foreach (int t in s_edges) line.Add(s + t);
                }
            }
            if (at.Count == 0) return;
            m_mesh = new Mesh { name = "vlg_plan", indexFormat = IndexFormat.UInt32 };
            m_mesh.SetVertices(at);
            m_mesh.subMeshCount = 2;
            m_mesh.SetIndices(tri.ToArray(), MeshTopology.Triangles, 0);
            m_mesh.SetIndices(line.ToArray(), MeshTopology.Lines, 1);
            m_mesh.SetColors(Enumerable.Repeat(Color.white, at.Count).ToList());
            m_mesh.RecalculateBounds();
        }

        // corner i has x, y, z high for its bits 1, 2, 4 (PlanParts.Corner)
        private static readonly int[] s_faces = { 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6, 0, 1, 5, 0, 5, 4, 2, 6, 7, 2, 7, 3, 0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5 };
        private static readonly int[] s_edges = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 2, 1, 3, 4, 6, 5, 7, 0, 4, 1, 5, 2, 6, 3, 7 };

        private static MaterialPropertyBlock s_face, s_edge;

        public void Draw(Vector3 at, float yaw, Color c)
        {
            if (m_mesh == null || s_none) return;
            if (s_mat == null)
            {
                Shader sh = Shader.Find("Sprites/Default");
                if (sh == null) { s_none = true; Plugin.Log.LogWarning("Villagers: no see-through shader, buildings can't be shown before they're built"); return; }
                s_mat = new Material(sh);
                s_face = new MaterialPropertyBlock();
                s_edge = new MaterialPropertyBlock();
            }
            Matrix4x4 m = Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            s_face.SetColor("_Color", new Color(c.r, c.g, c.b, 0.07f));
            s_edge.SetColor("_Color", new Color(c.r, c.g, c.b, 0.55f));
            Graphics.DrawMesh(m_mesh, m, s_mat, 0, null, 0, s_face, ShadowCastingMode.Off, false);
            Graphics.DrawMesh(m_mesh, m, s_mat, 0, null, 1, s_edge, ShadowCastingMode.Off, false);
        }

        public void Throw() { if (m_mesh != null) UnityEngine.Object.Destroy(m_mesh); m_mesh = null; }
    }

    /// <summary>
    /// Putting a building in the world, on the PC of who does it: it's drawn in light where you look, its front to you. The
    /// wheel turns it, Shift and the wheel raise or lower it, a click puts it there, a right-click or Esc leaves it.
    /// Also draws what's still missing of a site you asked to see.
    /// </summary>
    internal static class PlanPlacer
    {
        private static BuildSite s_site;
        private static Design s_design;
        private static List<PlanPart> s_parts;
        private static PlanGlow s_glow;
        private static bool s_level;
        private static int s_steps;
        private static float s_step = PlanTurn.GameStep, s_offset, s_fine, s_offsetAt;
        private static float s_yaw, s_up, s_startedAt, s_checkAt, s_stillAt, s_overAt = -10f;
        private static Vector3 s_at, s_checked;
        private static float s_checkedYaw;
        private static bool s_aims;
        private static string s_trouble = "";
        private static List<PlanBox> s_boxes;
        private static readonly Dictionary<int, Piece> s_same = new Dictionary<int, Piece>();

        public static bool On => s_parts != null;
        /// <summary>The mouse is ours: no swing, no zoom (and a moment after, for the click that ended it).</summary>
        private static bool Mouse => On || Time.time - s_overAt < 0.3f;

        internal static void ResetWorld() { Stop(); Show(null); }

        /// <summary>Takes a building in hand. Says why when it can't.</summary>
        public static void Start(BuildSite site, Design design, bool level)
        {
            Stop();
            Player p = Player.m_localPlayer;
            if (p == null || site == null || !site.IsValid) return;
            if (design == null || design.Parts.Count > PlanPart.Most || !PlanParts.Ready) return;
            if (!design.Parts.Any(x => PlanParts.Of(x.Prefab).Why.Length == 0)) { Say("Nothing of it can be built"); return; }
            List<int> order = PlanOrder.Make(PlanParts.Spots(design.Parts));
            s_parts = order.Select(i => design.Parts[i]).ToList();
            s_glow = new PlanGlow(s_parts, Enumerable.Range(0, s_parts.Count).Where(i => PlanParts.Of(s_parts[i].Prefab).Why.Length == 0).ToList());
            s_site = site; s_design = design; s_level = level;
            s_step = p.m_placeRotationDegrees >= 0.5f ? p.m_placeRotationDegrees : PlanTurn.GameStep;
            s_steps = PlanTurn.Nearest(GameCamera.instance != null ? GameCamera.instance.transform.eulerAngles.y : 0f, s_step);
            s_offset = s_fine = s_offsetAt = 0f;
            s_yaw = PlanTurn.Yaw(s_steps, s_step, 0f, 0f);
            s_up = 0f;
            s_startedAt = Time.time;
            s_trouble = "";
            s_boxes = null;
            s_checked = Vector3.one * 1e6f;
            PlayerDown.Call(p, "HideHandItems"); // with the hammer in hand a click would build that
            Say("Click to place, right-click to stop\nWheel turns, Shift and wheel lifts", MessageHud.MessageType.Center);
        }

        public static void Stop()
        {
            if (!On) return;
            s_glow?.Throw();
            s_glow = null; s_parts = null; s_site = null; s_design = null; s_boxes = null;
            s_same.Clear();
            s_overAt = Time.time;
        }

        private static void Say(string s, MessageHud.MessageType how = MessageHud.MessageType.Center) => Player.m_localPlayer?.Message(how, s);

        /// <summary>Every frame on a player's PC. busy: a window, the chat or a menu has the keys.</summary>
        public static void Tick(Player p, bool busy)
        {
            ShowTick();
            if (!On) return;
            if (!s_site || !s_site.IsValid || p.IsDead() || p.IsTeleporting() || (p.InPlaceMode() && Time.time - s_startedAt > 0.5f)) { Stop(); return; }
            if (!busy) Turn();
            Aim(p);
            if (!s_aims) return;
            LineUp();
            Check();
            bool sure = s_trouble.Length == 0 && s_boxes != null;
            s_glow.Draw(s_at, s_yaw, sure ? new Color(0.45f, 0.8f, 1f) : s_trouble.Length > 0 ? new Color(1f, 0.35f, 0.25f) : new Color(0.8f, 0.8f, 0.8f));
            if (busy || Time.time - s_startedAt < 0.4f) return;
            if (UnityInput.Current.GetMouseButtonDown(1)) { Stop(); return; }
            if (!UnityInput.Current.GetMouseButtonDown(0)) return;
            if (s_boxes == null || s_checked != s_at || s_checkedYaw != s_yaw) CheckNow();
            if (s_trouble.Length > 0) Say(s_trouble); else Place(p);
        }

        private static void Turn()
        {
            float wheel = UnityInput.Current.mouseScrollDelta.y;
            float by = wheel > 0.01f ? 1f : wheel < -0.01f ? -1f : 0f;
            if (UnityInput.Current.GetKeyDown(KeyCode.LeftArrow)) s_steps--;
            if (UnityInput.Current.GetKeyDown(KeyCode.RightArrow)) s_steps++;
            if (UnityInput.Current.GetKeyDown(KeyCode.UpArrow)) s_up += 0.1f;
            if (UnityInput.Current.GetKeyDown(KeyCode.DownArrow)) s_up -= 0.1f;
            if (UiKit.Shift) s_up = Mathf.Clamp(s_up + by * 0.1f, -4f, 8f);
            else if (UiKit.Ctrl) s_fine += by;
            else s_steps += (int)by;
            s_yaw = PlanTurn.Yaw(s_steps, s_step, s_offset, s_fine);
        }

        private static readonly List<Piece> s_near = new List<Piece>();

        /// <summary>Looks how what a player built near here is turned, so the building lines up with it. Not once they turn it by single degrees.</summary>
        private static void LineUp()
        {
            if (s_fine != 0f || Time.time < s_offsetAt) return;
            s_offsetAt = Time.time + 0.5f;
            var turned = new List<KeyValuePair<float, float>>();
            s_near.Clear();
            Piece.GetAllPiecesInRadius(s_at, 30f, s_near);
            foreach (Piece x in s_near)
            {
                if (!x || x.m_nview == null || !x.m_nview.IsValid() || !x.IsPlacedByPlayer() || x.transform.up.y < 0.99f) continue;
                ZDO z = x.m_nview.GetZDO();
                if (z.GetInt(BuildMarks.K_Part, 0) > 0 && !z.GetBool(BuildMarks.K_Before, false)) continue; // built for them
                PlanParts.Info i = PlanParts.Of(Utils.GetPrefabName(x.gameObject));
                if (i.Why.Length == 0 && i.Phase < 2) turned.Add(new KeyValuePair<float, float>(x.transform.eulerAngles.y, Vector3.Distance(x.transform.position, s_at)));
            }
            s_offset = PlanTurn.Offset(turned, s_step);
            s_yaw = PlanTurn.Yaw(s_steps, s_step, s_offset, s_fine);
        }

        private static readonly RaycastHit[] s_hits = new RaycastHit[32];

        private static void Aim(Player p)
        {
            Transform cam = GameCamera.instance != null ? GameCamera.instance.transform : null;
            s_aims = false;
            if (cam == null) return;
            int n = Physics.RaycastNonAlloc(cam.position, cam.forward, s_hits, 120f, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 at = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                if (s_hits[i].distance >= best || s_hits[i].collider.GetComponentInParent<Character>() != null) continue;
                if (s_hits[i].collider.GetComponentInParent<ZNetView>() is ZNetView v && v && v.GetComponent<Piece>() == null) continue; // through trees, which go
                best = s_hits[i].distance;
                at = s_hits[i].point;
            }
            if (best == float.MaxValue) return;
            at.y = Mathf.Max(at.y, BuildGround.Water) + s_up;
            at = new Vector3(Mathf.Round(at.x * 20f) / 20f, Mathf.Round(at.y * 20f) / 20f, Mathf.Round(at.z * 20f) / 20f); // steady in the hand
            if ((at - s_at).sqrMagnitude > 0.0001f) s_stillAt = Time.time;
            s_at = at;
            s_aims = true;
        }

        /// <summary>Whether there's room, once it's held still, and at most a few times a second: a big one takes some looking.</summary>
        private static void Check()
        {
            if (s_checked == s_at && s_checkedYaw == s_yaw && Time.time < s_checkAt + 2f) return;
            if (Time.time - s_stillAt < 0.15f || Time.time < s_checkAt + 0.25f) { if ((s_checked - s_at).sqrMagnitude > 1f) { s_trouble = ""; s_boxes = null; } return; }
            CheckNow();
        }

        private static void CheckNow()
        {
            s_checkAt = Time.time;
            s_checked = s_at;
            s_checkedYaw = s_yaw;
            s_boxes = PlanParts.Boxes(s_parts, s_at, s_yaw);
            try { s_trouble = BuildGround.Trouble(s_site, s_parts, s_boxes, s_at, s_yaw, s_same); }
            catch (Exception e) { VLog.Once("plan-room", "Villagers: couldn't look whether a building has room: " + e); s_trouble = ""; }
        }

        private static void Place(Player p)
        {
            BuildSite site = s_site;
            if (!PrivateArea.CheckAccess(site.transform.position)) { Stop(); return; }
            long id = BuildSite.NewId();
            site.Begin(p, s_parts, s_design.Name, s_design.Kind, s_at, s_yaw, id);
            foreach (KeyValuePair<int, Piece> kv in s_same) if (kv.Value) BuildMarks.Mark(kv.Value, id, kv.Key, true);
            RoleSign sign = site.Sign;
            if (sign != null)
            {
                HashSet<long> cells = PlanGround.Cells(s_boxes);
                PlanGround.Fill(cells);
                Vector3 hangs = sign.transform.position;
                cells.Add(PlanGround.Key(Mathf.FloorToInt(hangs.x), Mathf.FloorToInt(hangs.z)));
                sign.KeepOutline(PlanGround.Outline(cells, s_boxes.Min(b => b.Bottom), s_boxes.Max(b => b.Top)));
            }
            BuildGround.Ready(s_boxes, s_at.y, s_level);
            List<Villager> hands = BuildWork.Hands(site, p);
            bool some = hands.Any(v => !BuildWork.Companion(v)) && site.FreeHands;
            Say(BuildSite.ByItself ? $"{s_design.Name} placed" : some ? $"{s_design.Name} placed. Whoever has time builds it" : $"{s_design.Name} placed. Pick who builds it");
            Show(site);
            Stop();
        }

        // ---------- a site's missing pieces, on request ----------

        private static BuildSite s_shown;
        private static PlanGlow s_rest;
        private static int s_restOf = -1;
        private static float s_restAt;

        public static BuildSite Shown => s_shown;

        /// <summary>Draws what's still to come at this site, for you alone. Null, or the same again in the window, for no more.</summary>
        public static void Show(BuildSite s)
        {
            s_shown = s;
            s_rest?.Throw();
            s_rest = null;
            s_restOf = -1;
            s_restAt = 0f;
        }

        private static void ShowTick()
        {
            if (s_shown is null) return;
            if (!s_shown || (s_shown.Now != BuildSite.State.Building && s_shown.Now != BuildSite.State.Paused)) { Show(null); return; }
            BuildMarks.Set set = BuildMarks.Of(s_shown.Id);
            if (Time.time >= s_restAt && set.Version != s_restOf)
            {
                s_restAt = Time.time + 4f;
                s_restOf = set.Version;
                s_rest?.Throw();
                PlanCost[] costs = s_shown.Costs;
                s_rest = new PlanGlow(s_shown.Parts, Enumerable.Range(0, costs.Length).Where(i => costs[i] != null && !set.Stands.ContainsKey(i)).ToList());
            }
            s_rest?.Draw(s_shown.At, s_shown.Yaw, new Color(0.45f, 0.8f, 1f));
        }

        // ---------- the mouse ----------

        internal static void Patch(Harmony h)
        {
            Hook(h, typeof(Player), "PlayerAttackInput", nameof(AttackPrefix), null, "a click while placing a building also swings your weapon");
            Hook(h, typeof(ZInput), "GetMouseScrollWheel", null, nameof(WheelPostfix), "the wheel also zooms while you place a building");
            Hook(h, typeof(Player), "PlacePiece", null, nameof(BuildHelp.PlacePostfix), "what you place yourself doesn't count for a building that's going up", typeof(BuildHelp));
            Hook(h, typeof(ZInput), "GetButtonDown", null, nameof(BuildHelp.KeyPostfix), "the key that builds a missing piece also changes the snap point", typeof(BuildHelp));
            Hook(h, typeof(Hud), "UpdateCrosshair", null, nameof(BuildHelp.CrosshairPostfix), "no words at a missing piece you look at", typeof(BuildHelp));
        }

        private static void Hook(Harmony h, Type type, string name, string prefix, string postfix, string without, Type from = null)
        {
            MethodInfo m = AccessTools.Method(type, name);
            if (m == null) { Plugin.Log.LogWarning($"Villagers: {type.Name}.{name} not found; {without}"); return; }
            from = from ?? typeof(PlanPlacer);
            h.Patch(m, prefix: prefix != null ? new HarmonyMethod(from, prefix) : null, postfix: postfix != null ? new HarmonyMethod(from, postfix) : null);
        }

        private static bool AttackPrefix(Player __instance) => !(Mouse && __instance == Player.m_localPlayer);
        private static void WheelPostfix(ref float __result) { if (On) __result = 0f; }
    }
}
