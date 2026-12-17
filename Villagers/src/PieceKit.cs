using System;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.60.6: puts a piece together from the game's own parts: copies of a piece's look (no colliders or scripts),
    /// stretched and turned to run between two points, and plain shapes (notes, pins) in a tinted copy of a game
    /// material. Everything is measured from the meshes, so nothing depends on how a part is drawn or where its pivot is.
    /// </summary>
    internal static class PieceKit
    {
        /// <summary>The prefab's look: its "new" model if it's a building piece, else the whole thing. Null when missing.</summary>
        public static GameObject Look(string prefab, Transform parent)
        {
            GameObject src = PrefabManager.Cache.GetPrefab<GameObject>(prefab);
            if (src == null) { Plugin.Log.LogWarning($"Villagers: no {prefab} in this game; that part is left off"); return null; }
            WearNTear wn = src.GetComponent<WearNTear>();
            GameObject from = wn != null && wn.m_new != null ? wn.m_new : src;
            // The parent (a cloned prefab) is inactive, so nothing on the copy wakes up.
            GameObject go = UnityEngine.Object.Instantiate(from, parent, false);
            go.name = prefab + " (look)";
            PlaceAsInPiece(go.transform, src.transform, from.transform);
            Strip(go);
            go.SetActive(true);
            return go;
        }

        /// <summary>
        /// 0.94.0: a hammer-menu picture of the piece as it's really drawn (a copied piece otherwise keeps the picture of
        /// the game piece it was copied from), taken with Jötunn's renderer.
        /// </summary>
        public static void RenderIcon(GameObject prefab)
        {
            if (prefab == null) return;
            try
            {
                Piece piece = prefab.GetComponent<Piece>();
                if (piece == null) return;
                Sprite s = Jotunn.Managers.RenderManager.Instance.Render(prefab, Jotunn.Managers.RenderManager.IsometricRotation);
                if (s != null) piece.m_icon = s;
            }
            catch (System.Exception e) { Plugin.Log.LogWarning($"Villagers: couldn't draw a picture of {prefab.name}, it keeps the copied one: {e.Message}"); }
        }

        /// <summary>
        /// 0.96.2: puts a copy where it sits inside its own piece, whatever the prefab stored: a whole prefab at the
        /// holder's origin, unturned, at size 1 (as a built piece is); a model from inside one (its "new" look) at its offset,
        /// turn and size within that piece. A prefab's own stored place is not carried over (it put the stone's post and
        /// torch far up in the air).
        /// </summary>
        public static void PlaceAsInPiece(Transform copy, Transform pieceRoot, Transform model)
        {
            if (model == pieceRoot)
            {
                copy.localPosition = Vector3.zero;
                copy.localRotation = Quaternion.identity;
                copy.localScale = Vector3.one;
                return;
            }
            Vector3 pos = Vector3.zero;
            Quaternion rot = Quaternion.identity;
            Vector3 scale = Vector3.one;
            for (Transform t = model; t != null && t != pieceRoot; t = t.parent)
            {
                pos = t.localPosition + t.localRotation * Vector3.Scale(t.localScale, pos);
                rot = t.localRotation * rot;
                scale = Vector3.Scale(t.localScale, scale);
            }
            copy.localPosition = pos;
            copy.localRotation = rot;
            copy.localScale = scale;
        }

        /// <summary>Removes colliders and scripts, leaving only what's drawn.</summary>
        public static void Strip(GameObject go)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (MonoBehaviour m in go.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(m);
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                if (t != go.transform && t.CompareTag("snappoint")) UnityEngine.Object.DestroyImmediate(t.gameObject);
        }

        /// <summary>The bounds of the meshes under part, in space's own coordinates.</summary>
        public static bool MeshBounds(Transform space, GameObject part, out Bounds b)
        {
            b = default;
            bool any = false;
            Matrix4x4 toSpace = space.worldToLocalMatrix;
            foreach (MeshFilter mf in part.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = toSpace * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return any;
        }

        /// <summary>
        /// 0.117.0: on a piece just made in the world (placed, loaded or the build ghost): moves everything under root up
        /// or down so the lowest thing actually drawn sits at root's origin, which is where the hammer put it on the
        /// ground. Measured from what's shown in the world, not from the prefab, which left the quest board in the air.
        /// Nothing moves for less than 3 cm or more than 4 m (something odd: left as it is). The shift, or 0.
        /// </summary>
        public static float SettleOnOrigin(GameObject root, string logName)
        {
            if (root == null) return 0f;
            float low = float.MaxValue;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                low = Mathf.Min(low, r.bounds.min.y);
            }
            if (low == float.MaxValue) return 0f;
            float shift = root.transform.position.y - low;
            if (Mathf.Abs(shift) < 0.03f || Mathf.Abs(shift) > 4f) return 0f;
            Vector3 up = root.transform.InverseTransformVector(new Vector3(0f, shift, 0f));
            foreach (Transform t in root.transform) t.localPosition += up;
            VLog.Once("settle-" + logName, $"Villagers: the {logName} was moved {shift:0.00} m so it stands on the ground");
            return shift;
        }

    }
}

namespace Villagers
{
    /// <summary>
    /// 0.80.0: builds a piece from a PlanBuild blueprint (the settlement stone and quest board, as drawn in game):
    /// the piece is a copy of one part, and every other part's look is added at its place, each with a box to hover and
    /// stand on. Lit torches stay lit (for show; they need no fuel). The whole thing is then lifted so it stands on the
    /// ground where it is placed. The blueprint files are in the repository's Villagers/blueprints folder.
    /// </summary>
    internal static class Blueprint
    {
        public class Part
        {
            public string Prefab;
            public Vector3 Pos;
            public Quaternion Rot = Quaternion.identity;
            public Vector3 Scale = Vector3.one;
        }

        private static float F(string s) => float.Parse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// 0.96.0: a blueprint file from the repository's Villagers/blueprints folder, built into the mod as it is (so the
        /// piece is exactly what was drawn in game). Empty when it's missing.
        /// </summary>
        public static string FromFile(string file)
        {
            var asm = typeof(Blueprint).Assembly;
            using (var stream = asm.GetManifestResourceStream("Villagers.blueprints." + file))
            {
                if (stream == null) { Plugin.Log.LogWarning($"Villagers: the blueprint {file} isn't in the mod"); return ""; }
                using (var reader = new System.IO.StreamReader(stream)) return reader.ReadToEnd();
            }
        }

        /// <summary>The #Pieces lines: name;category;x;y;z;qx;qy;qz;qw;info;sx;sy;sz.</summary>
        public static System.Collections.Generic.List<Part> Parse(string text)
        {
            var list = new System.Collections.Generic.List<Part>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] f = line.Split(';');
                if (f.Length < 9) continue;
                try
                {
                    var p = new Part
                    {
                        Prefab = f[0],
                        Pos = new Vector3(F(f[2]), F(f[3]), F(f[4])),
                        Rot = new Quaternion(F(f[5]), F(f[6]), F(f[7]), F(f[8])).normalized,
                    };
                    if (f.Length >= 13) p.Scale = new Vector3(F(f[10]), F(f[11]), F(f[12]));
                    list.Add(p);
                }
                catch (FormatException) { }
            }
            return list;
        }

        /// <summary>Adds every part but the one at baseIndex (which root is a copy of) to root. False if a part was missing.</summary>
        /// <summary>The first part that is a buildable piece in this game (the one to copy as the piece itself), or -1.</summary>
        public static int PieceIndex(System.Collections.Generic.List<Part> parts) =>
            parts.FindIndex(x => PrefabManager.Cache.GetPrefab<GameObject>(x.Prefab) is GameObject g && g.GetComponent<Piece>() != null);

        public static bool Build(GameObject root, System.Collections.Generic.List<Part> parts, int baseIndex, bool ground = true, bool bySnaps = false)
        {
            Part b = parts[baseIndex];
            Quaternion inv = Quaternion.Inverse(b.Rot);
            // The extra parts reach into the ground and round the base, so the copied piece's "may not clip into anything"
            // test (banners and posts have it) would refuse every spot.
            Piece piece = root.GetComponent<Piece>();
            if (piece != null) piece.m_noClipping = false;
            bool all = true;
            for (int i = 0; i < parts.Count; i++)
            {
                if (i == baseIndex) continue;
                Part p = parts[i];
                // 0.96.0: each part sits in a holder placed as the blueprint says; the copied model keeps its own offset,
                // turn and size inside the game's piece (overwriting them is what made the quest board's wood oversized).
                var holder = new GameObject(p.Prefab + " (part)");
                holder.layer = root.layer;
                holder.transform.SetParent(root.transform, false);
                holder.transform.localPosition = inv * (p.Pos - b.Pos);
                holder.transform.localRotation = inv * p.Rot;
                holder.transform.localScale = p.Scale;
                GameObject look = LitLook(p.Prefab, holder.transform);
                if (look == null) { all = false; UnityEngine.Object.DestroyImmediate(holder); continue; }
                if (PieceKit.MeshBounds(look.transform, look, out Bounds lb))
                {
                    BoxCollider box = look.AddComponent<BoxCollider>();
                    box.center = lb.center;
                    box.size = lb.size;
                }
            }
            // Stand on the ground: lift (or lower) everything so the lowest point is at the piece's origin. 0.96.4: measured
            // from what's drawn: the blueprint's parts and the copied piece's own "new" model, not its hidden worn and broken
            // models or anything else it carries (something there reached lower and left the quest board floating).
            if (ground && DrawnBounds(root, out Bounds rb, out string parts2))
            {
                // 0.115.0: the pieces' own snap points (the ends of a pole, the corners of a wall) say where a piece
                // really ends; the meshes reached a metre lower on the quest board's bottom pole. Where there are snap
                // points they decide (the quest board asks for this), else the drawn meshes.
                float bottom = rb.min.y;
                string by = "meshes";
                if (bySnaps && SnapBottom(root, out float snapY, out string snapText))
                {
                    bottom = snapY;
                    by = "snap points (" + snapText + ")";
                }
                if (Mathf.Abs(bottom) > 0.05f)
                {
                    Vector3 up = new Vector3(0f, -bottom, 0f);
                    foreach (Transform t in root.transform) t.localPosition += up;
                }
                Plugin.Log.LogInfo($"Villagers: {root.name} built from its blueprint, lifted {-bottom:0.00} m so it stands on the ground, by its {by}; meshes: {parts2}");
            }
            ClipBelowBase(root);
            return all;
        }

        /// <summary>
        /// 0.124.4: no hit box reaches below the piece's base. The game places the build preview so its lowest hit box
        /// touches the ground where you aim (Player.UpdatePlacementGhost), and the piece is built where the preview stood.
        /// The parts that reach into the ground (the quest board's poles, about 1 m; the parts round the settlement stone,
        /// 2 m) lifted the preview, and the stone, that far into the air. What's drawn still reaches into the ground; only
        /// the boxes stop at the base. A box reaching below it is replaced by a level one from the base to its top.
        /// </summary>
        public static void ClipBelowBase(GameObject root)
        {
            int n = 0;
            Matrix4x4 toRoot = root.transform.worldToLocalMatrix;
            foreach (BoxCollider box in root.GetComponentsInChildren<BoxCollider>(true))
            {
                if (box == null || box.isTrigger) continue;
                Matrix4x4 m = toRoot * box.transform.localToWorldMatrix;
                Bounds b = default;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = box.center + Vector3.Scale(box.size * 0.5f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(c);
                    if (i == 0) b = new Bounds(p, Vector3.zero); else b.Encapsulate(p);
                }
                if (b.min.y >= -0.02f) continue;
                n++;
                bool enabled = box.enabled;
                UnityEngine.Object.DestroyImmediate(box);
                if (b.max.y <= 0.05f) continue; // all of it underground
                var hit = new GameObject("hitbox (above ground)");
                hit.layer = root.layer;
                hit.transform.SetParent(root.transform, false);
                BoxCollider nb = hit.AddComponent<BoxCollider>();
                nb.center = new Vector3(b.center.x, b.max.y * 0.5f, b.center.z);
                nb.size = new Vector3(b.size.x, b.max.y, b.size.z);
                nb.enabled = enabled;
            }
            if (n > 0) VLog.Once("clip-" + root.name, $"Villagers: {root.name}: {n} hit boxes reached below its base and now stop there (the build preview sat on them)");
        }

        /// <summary>
        /// 0.115.0: the lowest snap point of the piece and its parts, in root's space. A part's look sits in its holder as
        /// it does in its own prefab, so the prefab's snap points carry straight over.
        /// </summary>
        private static bool SnapBottom(GameObject root, out float minY, out string text)
        {
            float lowest = 0f;
            bool any = false;
            var sb = new System.Text.StringBuilder();
            void Take(float y, string name)
            {
                if (!any || y < lowest) lowest = y;
                any = true;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(name).Append(' ').Append(y.ToString("0.00"));
            }
            float baseLow = float.MaxValue;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t != root.transform && t.CompareTag("snappoint") && t.name.IndexOf("(part)", StringComparison.Ordinal) < 0)
                {
                    bool inPart = false;
                    for (Transform q = t.parent; q != null && q != root.transform; q = q.parent)
                        if (q.name.EndsWith(" (part)", StringComparison.Ordinal)) { inPart = true; break; }
                    if (!inPart) baseLow = Mathf.Min(baseLow, root.transform.InverseTransformPoint(t.position).y);
                }
            if (baseLow < float.MaxValue) Take(baseLow, "base");
            foreach (Transform holder in root.transform)
            {
                if (!holder.name.EndsWith(" (part)", StringComparison.Ordinal)) continue;
                GameObject src = PrefabManager.Cache.GetPrefab<GameObject>(holder.name.Substring(0, holder.name.Length - 7));
                if (src == null) continue;
                float low = float.MaxValue;
                foreach (Transform t in src.GetComponentsInChildren<Transform>(true))
                {
                    if (t == src.transform || !t.CompareTag("snappoint")) continue;
                    Vector3 local = src.transform.InverseTransformPoint(t.position);
                    Vector3 inRoot = holder.localPosition + holder.localRotation * Vector3.Scale(holder.localScale, local);
                    low = Mathf.Min(low, inRoot.y);
                }
                if (low < float.MaxValue) Take(low, holder.name.Substring(0, holder.name.Length - 7));
            }
            text = sb.ToString();
            minY = lowest;
            return any;
        }

        /// <summary>0.96.4: the bounds of what's drawn, in root's space, and each part's lowest point for the log.</summary>
        private static bool DrawnBounds(GameObject root, out Bounds all, out string text)
        {
            Bounds acc = default;
            bool any = false;
            var sb = new System.Text.StringBuilder();
            void Take(GameObject go, string name)
            {
                if (go == null || !PieceKit.MeshBounds(root.transform, go, out Bounds b)) return;
                if (!any) { acc = b; any = true; } else acc.Encapsulate(b);
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(name).Append(' ').Append(b.min.y.ToString("0.00")).Append("..").Append(b.max.y.ToString("0.00"));
            }
            WearNTear wn = root.GetComponent<WearNTear>();
            Take(wn != null && wn.m_new != null ? wn.m_new : null, "base");
            foreach (Transform t in root.transform)
                if (t.name.EndsWith(" (part)")) Take(t.gameObject, t.name.Substring(0, t.name.Length - 7));
            all = acc;
            if (!any) any = PieceKit.MeshBounds(root.transform, root, out all);
            text = sb.ToString();
            return any;
        }

        /// <summary>A part's look, as PieceKit.Look; a fire's whole prefab with its flame shown.</summary>
        private static GameObject LitLook(string prefab, Transform parent)
        {
            GameObject src = PrefabManager.Cache.GetPrefab<GameObject>(prefab);
            if (src == null || src.GetComponent<Fireplace>() == null) return PieceKit.Look(prefab, parent);
            GameObject go = UnityEngine.Object.Instantiate(src, parent, false);
            go.name = prefab + " (look)";
            PieceKit.PlaceAsInPiece(go.transform, src.transform, src.transform); // 0.96.2
            Fireplace fp = go.GetComponent<Fireplace>();
            void Set(GameObject o, bool on) { if (o != null) o.SetActive(on); }
            Set(fp.m_enabledObject, true); Set(fp.m_enabledObjectHigh, true); Set(fp.m_enabledObjectLow, false);
            Set(fp.m_fullObject, true); Set(fp.m_halfObject, false); Set(fp.m_emptyObject, false);
            Set(fp.m_playerBaseObject, false); Set(fp.m_snowMelter, false);
            WearNTear wn = go.GetComponent<WearNTear>();
            if (wn != null) { Set(wn.m_new, true); Set(wn.m_worn, false); Set(wn.m_broken, false); }
            PieceKit.Strip(go);
            go.SetActive(true);
            return go;
        }
    }
}
