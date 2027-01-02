using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>
    /// The checks on the houses the mod draws (HouseChecks), with the pieces as this game has them. Their sizes are read here, on the
    /// game's own thread; the counting is done beside it, so nothing stutters. For now it only says what it finds: a house isn't
    /// held back for it.
    /// </summary>
    internal static class HouseCheck
    {
        private static readonly Dictionary<string, PieceShape> s_shapes = new Dictionary<string, PieceShape>();
        private static readonly HashSet<string> s_looked = new HashSet<string>();
        private static bool s_busy;

        /// <summary>A piece's solid parts and what it's made of. Null when the game has no such piece.</summary>
        private static PieceShape Shape(string name)
        {
            if (s_shapes.TryGetValue(name, out PieceShape had)) return had;
            GameObject go = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(name) : null;
            if (go == null || go.GetComponent<Piece>() == null) return s_shapes[name] = null;
            var s = new PieceShape().Named(name);
            WearNTear wear = go.GetComponent<WearNTear>();
            if (wear != null) { s.Material = (int)wear.m_materialType; s.Supports = wear.m_supports; }
            s.Door = go.GetComponent<Door>() != null;
            s.Bed = go.GetComponent<Bed>() != null;
            s.Used = s.Bed || go.GetComponent<Container>() != null;
            s.Fire = go.GetComponentInChildren<SmokeSpawner>(true) != null;
            foreach (EffectArea e in go.GetComponentsInChildren<EffectArea>(true))
                if ((e.m_type & EffectArea.Type.Heat) != 0 && e.GetComponent<SphereCollider>() is SphereCollider heat) s.Warms = Math.Max(s.Warms, heat.radius * heat.transform.lossyScale.x);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger || !c.enabled || !On(c.transform, go.transform)) continue;
                Matrix4x4 m = Matrix4x4.TRS(go.transform.position, go.transform.rotation, Vector3.one).inverse * c.transform.localToWorldMatrix;
                int layer = c.gameObject.layer;
                var b = new SolidBox { Solid = layer == 0 || layer == 10 || layer == 15 || layer == 20, Leaky = c.gameObject.tag == "leaky" };
                if (c is BoxCollider box)
                {
                    Vector3 x = m.MultiplyVector(Vector3.right), y = m.MultiplyVector(Vector3.up), z = m.MultiplyVector(Vector3.forward);
                    b.C = V(m.MultiplyPoint3x4(box.center));
                    b.H = new V3(Math.Abs(box.size.x) / 2 * x.magnitude, Math.Abs(box.size.y) / 2 * y.magnitude, Math.Abs(box.size.z) / 2 * z.magnitude);
                    b.A0 = V(x.normalized); b.A1 = V(y.normalized); b.A2 = V(z.normalized);
                }
                else
                {
                    // of the others only the block round them is used
                    List<Vector3> at = Corners(c);
                    if (at.Count == 0) continue;
                    Vector3 lo = m.MultiplyPoint3x4(at[0]), hi = lo;
                    foreach (Vector3 p in at) { Vector3 q = m.MultiplyPoint3x4(p); lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q); }
                    b.C = V((lo + hi) / 2f); b.H = V((hi - lo) / 2f);
                    b.A0 = new V3(1, 0, 0); b.A1 = new V3(0, 1, 0); b.A2 = new V3(0, 0, 1);
                    b.Mesh = true;
                }
                s.Boxes.Add(b.Ready());
            }
            return s_shapes[name] = s;
        }

        private static V3 V(Vector3 v) => new V3(v.x, v.y, v.z);

        private static bool On(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent) if (!t.gameObject.activeSelf) return false;
            return true;
        }

        private static List<Vector3> Corners(Collider c)
        {
            Vector3 mid, half;
            if (c is MeshCollider mesh)
            {
                if (mesh.sharedMesh == null) return new List<Vector3>();
                if (mesh.sharedMesh.isReadable) return mesh.sharedMesh.vertices.ToList();
                mid = mesh.sharedMesh.bounds.center; half = mesh.sharedMesh.bounds.extents;
            }
            else if (c is SphereCollider ball) { mid = ball.center; half = Vector3.one * ball.radius; }
            else if (c is CapsuleCollider cap) { mid = cap.center; half = Vector3.one * cap.radius; half[cap.direction] = Mathf.Max(cap.radius, cap.height / 2f); }
            else return new List<Vector3>();
            var at = new List<Vector3>();
            foreach (int x in HouseKit.Sides) foreach (int y in HouseKit.Sides) foreach (int z in HouseKit.Sides) at.Add(mid + new Vector3(x * half.x, y * half.y, z * half.z));
            return at;
        }

        private static List<string> Run(HouseRecipe r, List<HousePart> parts, Dictionary<string, PieceShape> shapes) => new HouseChecks(parts, n => shapes[n]).Problems(r);

        private static Dictionary<string, PieceShape> ShapesOf(IEnumerable<HousePart> parts) => parts.Select(p => p.Prefab).Distinct().ToDictionary(n => n, Shape);

        /// <summary>Looks over one house as it's begun on, once each; what's wrong goes in the log.</summary>
        public static void Look(string file)
        {
            HouseRecipe r = HouseLines.Recipe(file);
            if (r == null || !s_looked.Add(r.Name)) return;
            try
            {
                List<HousePart> parts = HouseOne.Build(r);
                Dictionary<string, PieceShape> shapes = ShapesOf(parts);
                Task.Run(() =>
                {
                    try
                    {
                        List<string> wrong = Run(r, parts, shapes);
                        if (wrong.Count == 0) Plugin.Log.LogInfo($"{file} ({r.Name}) passes all checks");
                        else Plugin.Log.LogWarning($"{file} ({r.Name}) is built, but: {string.Join("; ", wrong)}");
                    }
                    catch (Exception e) { Plugin.Log.LogError($"Looking over {file} failed: {e}"); }
                });
            }
            catch (Exception e) { Plugin.Log.LogError($"Looking over {file} failed: {e}"); }
        }

        /// <summary>npcv_housecheck</summary>
        public static string All()
        {
            if (s_busy) return "It's at it already.";
            Plugin.Instance.StartCoroutine(AllRun());
            return $"Looking over {HouseRecipe.All().Count} houses. This takes some seconds.";
        }

        private static IEnumerator AllRun()
        {
            s_busy = true;
            try
            {
                List<HouseRecipe> all = HouseRecipe.All();
                List<List<HousePart>> parts = all.Select(HouseOne.Build).ToList();
                Dictionary<string, PieceShape> shapes = ShapesOf(parts.SelectMany(p => p));
                Task<List<List<string>>> work = Task.Run(() => all.Select((r, i) => Run(r, parts[i], shapes)).ToList());
                while (!work.IsCompleted) yield return null;
                string say;
                if (work.IsFaulted) { Plugin.Log.LogError(work.Exception); say = "That went wrong; see the log."; }
                else
                {
                    string path = Path.Combine(VillageFiles.Folder, "house-check.txt");
                    File.WriteAllText(path, Report(all, work.Result, shapes));
                    int bad = work.Result.Count(w => w.Count > 0);
                    say = $"{all.Count - bad} of {all.Count} houses pass all checks. The list is in {path}";
                }
                Plugin.Log.LogInfo(say);
                if (global::Console.instance != null) global::Console.instance.Print(say);
            }
            finally { s_busy = false; }
        }

        private static string Report(List<HouseRecipe> all, List<List<string>> wrong, Dictionary<string, PieceShape> shapes)
        {
            string N(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);
            string T(V3 v) => N(v.X) + " " + N(v.Y) + " " + N(v.Z);
            var sb = new StringBuilder($"{Plugin.PluginName} {Plugin.PluginVersion}, game {(global::Version.GetVersionString())}\n\n");
            for (int i = 0; i < all.Count; i++) sb.Append(all[i].Name).Append(": ").Append(wrong[i].Count == 0 ? "passes" : string.Join("; ", wrong[i])).Append('\n');
            sb.Append("\nThe pieces as this game has them: name; material; supports; door, bed, used, smokes; warms; then each solid part: middle, half its size, its three axes, solid, leaky, only its outline\n");
            foreach (KeyValuePair<string, PieceShape> p in shapes.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                if (p.Value == null) { sb.Append(p.Key).Append("; not in this game\n"); continue; }
                PieceShape s = p.Value;
                sb.Append($"{p.Key};{s.Material};{s.Supports};{s.Door},{s.Bed},{s.Used},{s.Fire};{N(s.Warms)}");
                foreach (SolidBox b in s.Boxes) sb.Append($";{T(b.C)}|{T(b.H)}|{T(b.A0)}|{T(b.A1)}|{T(b.A2)}|{b.Solid}|{b.Leaky}|{b.Mesh}");
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
