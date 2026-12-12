using System.Collections.Generic;
using System.Linq;
using Jotunn.Entities;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.49.0: tools for testing movement in the game.
    ///
    /// - villager_goto: the villager you look at (or the nearest of yours within 15 m) walks to the spot under your
    ///   crosshair, by the normal mover, for up to 60 s, and says how it went. villager_goto stop ends it.
    /// - villager_path: draws, for the villagers this game runs within 40 m, the way each is walking: yellow on the game's
    ///   walking map, cyan on a remembered route, green on the settlement map (magenta across a ladder), with a white post
    ///   at the goal. Again to turn off.
    /// - villager_map: draws the settlement map around you (12 m): green on a level, yellow up stairs and ramps, magenta
    ///   ladders, red safe drops. Again to turn off.
    /// Only on the game that runs the villagers (in single player and on the host, that's yours).
    /// </summary>
    internal static class MoveTests
    {
        internal static bool ShowPaths, ShowMap;
        private static float s_next;
        private static GameObject s_pathObj, s_mapObj;
        private static Mesh s_pathMesh, s_mapMesh;
        private static Material s_mat;
        private static bool s_noShader;

        internal static void ResetWorld()
        {
            ShowPaths = ShowMap = false;
            if (s_pathObj) Object.Destroy(s_pathObj);
            if (s_mapObj) Object.Destroy(s_mapObj);
            s_pathObj = s_mapObj = null;
            s_pathMesh = s_mapMesh = null;
        }

        /// <summary>From the plugin's update, on a game with a local player.</summary>
        internal static void Tick(Player p)
        {
            if ((!ShowPaths && !ShowMap && s_pathObj == null && s_mapObj == null) || Time.time < s_next) return;
            s_next = Time.time + 0.5f;
            try
            {
                Draw(ref s_pathObj, ref s_pathMesh, "vlg_move_paths", ShowPaths, (a, b, c) => FillPaths(p, a, b, c));
                Draw(ref s_mapObj, ref s_mapMesh, "vlg_move_map", ShowMap, (a, b, c) => FillMap(p, a, b, c));
            }
            catch (System.Exception e) { VLog.Once("move-draw", "Couldn't draw the movement overlay: " + e.Message); }
        }

        private delegate void Filler(List<Vector3> from, List<Vector3> to, List<Color> col);

        private static void Draw(ref GameObject obj, ref Mesh mesh, string name, bool on, Filler fill)
        {
            if (!on)
            {
                if (obj && obj.activeSelf) obj.SetActive(false);
                return;
            }
            if (obj == null)
            {
                if (s_noShader) return;
                if (s_mat == null)
                {
                    Shader sh = Shader.Find("Sprites/Default");
                    if (sh == null) { s_noShader = true; Plugin.Log.LogWarning("No line shader; the movement overlay can't be drawn"); return; }
                    s_mat = new Material(sh);
                }
                obj = new GameObject(name);
                Object.DontDestroyOnLoad(obj);
                mesh = new Mesh { name = name };
                mesh.MarkDynamic();
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterial = s_mat;
            }
            obj.SetActive(true);
            var a = new List<Vector3>();
            var b = new List<Vector3>();
            var c = new List<Color>();
            fill(a, b, c);
            var verts = new List<Vector3>(a.Count * 2);
            var cols = new List<Color>(a.Count * 2);
            var idx = new int[a.Count * 2];
            for (int i = 0; i < a.Count; i++)
            {
                verts.Add(a[i] + Vector3.up * 0.15f);
                verts.Add(b[i] + Vector3.up * 0.15f);
                cols.Add(c[i]);
                cols.Add(c[i]);
                idx[i * 2] = i * 2;
                idx[i * 2 + 1] = i * 2 + 1;
            }
            mesh.Clear();
            mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetIndices(idx, MeshTopology.Lines, 0);
            mesh.RecalculateBounds();
        }

        private static readonly Color Game = new Color(1f, 0.85f, 0.2f), Remembered = new Color(0.3f, 0.9f, 1f), Map = new Color(0.3f, 1f, 0.3f),
            LadderC = new Color(1f, 0.3f, 1f), Goal = Color.white, Stairs = new Color(1f, 0.85f, 0.2f), Drop = new Color(1f, 0.25f, 0.2f);

        private static void FillPaths(Player p, List<Vector3> a, List<Vector3> b, List<Color> c)
        {
            var pts = new List<Vector3>();
            var ladder = new List<bool>();
            foreach (Villager v in Villager.Instances)
            {
                if (v == null || !v.IsValid || !v.m_nview.IsOwner() || Vector3.Distance(v.transform.position, p.transform.position) > 40f) continue;
                if (!v.m_mover.CopyWay(pts, ladder, out Vector3 goal, out string source)) continue;
                Color col = source == "map" ? Map : source == "remembered" ? Remembered : Game;
                Vector3 prev = v.transform.position;
                for (int i = 0; i < pts.Count; i++)
                {
                    a.Add(prev);
                    b.Add(pts[i]);
                    c.Add(i > 0 && ladder[i - 1] ? LadderC : col);
                    prev = pts[i];
                }
                a.Add(goal);
                b.Add(goal + Vector3.up * 2.5f);
                c.Add(Goal);
            }
        }

        private static void FillMap(Player p, List<Vector3> a, List<Vector3> b, List<Color> c)
        {
            SettlementBanner banner = SettlementBanner.FindCovering(p.transform.position);
            if (banner == null) return;
            SettlementMap map = SettlementMap.For(banner.transform.position, SettlementBanner.Radius);
            map?.Lines(p.transform.position, 12f, a, b, c, Map, Stairs, LadderC, Drop);
        }

        // ---------- the test walk ----------

        internal static void Arrived(Villager v, bool ok, string how)
        {
            string text = $"{v.VName}: {(ok ? "got there" : "didn't get there")} {how}";
            Plugin.Log.LogInfo("[villager_goto] " + text);
            if (Player.m_localPlayer != null) Player.m_localPlayer.Message(MessageHud.MessageType.Center, text);
        }
    }

    /// <summary>0.49.0: the test walk sent by villager_goto. Ahead of orders, needs and work, below fights and safety.</summary>
    internal class TestWalkLayer : BrainLayer
    {
        public TestWalkLayer(Villager v) : base(v) { }
        public override string Name => "test walk";

        private float m_started;

        public override bool Wants() => V.TestGoal.HasValue;

        public override bool Tick(float dt)
        {
            if (!V.TestGoal.HasValue) return true;
            if (m_started <= 0f) m_started = Time.time;
            Vector3 goal = V.TestGoal.Value;
            float took = Time.time - m_started;
            if (V.MoveTo(goal, 1f, dt))
            {
                Finish(true, $"in {took:0} s ({V.m_mover.State}; stuck {V.m_mover.StuckEvents}, teleported {V.m_mover.Teleports})");
                return false;
            }
            V.SetStatus("test walk: " + V.m_mover.State);
            if (took > 60f) Finish(false, $"in 60 s: {V.m_mover.State}, {Vector3.Distance(V.transform.position, goal):0.0} m away");
            return false;
        }

        private void Finish(bool ok, string how)
        {
            V.TestGoal = null;
            m_started = 0f;
            V.StopMoving();
            MoveTests.Arrived(V, ok, how);
        }

        public override void Leave()
        {
            m_started = 0f;
            V.StopMoving();
        }
    }

    internal class GotoCommand : ConsoleCommand
    {
        public override string Name => "villager_goto";
        public override string Help => "Test: the villager you look at (or your nearest within 15 m) walks to the spot under your crosshair. villager_goto stop ends it.";

        public override void Run(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            if (args.Length > 0 && args[0] == "stop")
            {
                foreach (Villager x in Villager.Instances) if (x && x.TestGoal.HasValue) x.TestGoal = null;
                global::Console.instance.Print("Test walks stopped.");
                return;
            }
            Villager v = Villager.FromHover(p);
            if (v == null)
                v = Villager.Instances.Where(x => x && x.IsValid && x.IsMine(p) && Vector3.Distance(x.transform.position, p.transform.position) < 15f)
                    .OrderBy(x => Vector3.Distance(x.transform.position, p.transform.position)).FirstOrDefault();
            if (v == null || !v.IsMine(p)) { global::Console.instance.Print("Look at one of your villagers, or stand within 15 m of one."); return; }
            if (!v.m_nview.IsOwner()) { global::Console.instance.Print($"{v.VName} is run by another game, so this test can't steer them here."); return; }
            Camera cam = GameCamera.instance != null ? GameCamera.instance.GetComponent<Camera>() : Camera.main;
            if (cam == null) return;
            if (!Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit hit, 60f, Mover.SolidMask, QueryTriggerInteraction.Ignore))
            {
                global::Console.instance.Print("Look at the ground or a floor within 60 m.");
                return;
            }
            v.TestGoal = hit.point;
            global::Console.instance.Print($"{v.VName} walks to {hit.point:F1}. Watch it with villager_path.");
        }
    }

    internal class PathCommand : ConsoleCommand
    {
        public override string Name => "villager_path";
        public override string Help => "Test: draws the way each villager this game runs within 40 m is walking. Again to turn off.";

        public override void Run(string[] args)
        {
            MoveTests.ShowPaths = !MoveTests.ShowPaths;
            global::Console.instance.Print(MoveTests.ShowPaths
                ? "Drawing villagers' ways: yellow = the game's walking map, cyan = a remembered route, green = the settlement map, magenta = a ladder, white post = the goal."
                : "Stopped drawing villagers' ways.");
        }
    }

    internal class MapCommand : ConsoleCommand
    {
        public override string Name => "villager_map";
        public override string Help => "Test: draws the settlement map within 12 m of you. Again to turn off.";

        public override void Run(string[] args)
        {
            MoveTests.ShowMap = !MoveTests.ShowMap;
            Player p = Player.m_localPlayer;
            SettlementBanner b = p != null ? SettlementBanner.FindCovering(p.transform.position) : null;
            string text = b == null ? "Stand inside a settlement banner's area." : "Map: " + Settlement.For(b.transform.position, SettlementBanner.Radius).Map.Text;
            global::Console.instance.Print(MoveTests.ShowMap
                ? "Drawing the settlement map: green = level, yellow = stairs and ramps, magenta = ladders, red = safe drops. " + text
                : "Stopped drawing the settlement map.");
        }
    }
}
