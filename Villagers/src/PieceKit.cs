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
            Strip(go);
            go.SetActive(true);
            return go;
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
        /// Turns and stretches a look so its long side runs from a to b (in its parent's space), keeping its thickness,
        /// and gives it a box collider to match when solid.
        /// </summary>
        public static bool FitBetween(GameObject look, Vector3 a, Vector3 b, bool solid)
        {
            if (look == null) return false;
            Transform t = look.transform;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            if (!MeshBounds(t, look, out Bounds lb)) return false;
            Vector3 size = lb.size;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            Vector3 along = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
            float length = (b - a).magnitude;
            if (length < 0.01f || size[axis] < 0.001f) return false;
            Quaternion rot = Quaternion.FromToRotation(along, (b - a) / length);
            Vector3 scale = Vector3.one;
            scale[axis] = length / size[axis];
            t.localRotation = rot;
            t.localScale = scale;
            t.localPosition = (a + b) / 2f - rot * Vector3.Scale(scale, lb.center);
            if (solid)
            {
                BoxCollider box = look.AddComponent<BoxCollider>();
                box.center = lb.center;
                box.size = lb.size;
            }
            return true;
        }

        /// <summary>A copy of a material, untextured and tinted: for paper, pins and the like.</summary>
        public static Material Plain(Material from, Color c, string name)
        {
            Material m = from != null ? new Material(from) : new Material(Shader.Find("Standard"));
            m.name = name;
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", Texture2D.whiteTexture);
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null);
            if (m.HasProperty("_MetallicGlossMap")) m.SetTexture("_MetallicGlossMap", null);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            return m;
        }

        /// <summary>A plain shape with no collider, under parent, on parent's layer.</summary>
        public static GameObject Shape(PrimitiveType type, Transform parent, Material mat, string name)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider c = go.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) { r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            return go;
        }

        /// <summary>The first material under go, to copy for plain shapes in the same lighting.</summary>
        public static Material FirstMaterial(GameObject go)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial != null) return r.sharedMaterial;
            return null;
        }
    }
}
