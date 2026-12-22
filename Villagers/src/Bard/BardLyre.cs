using System;
using System.Collections.Generic;
using System.Linq;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The lyre in a playing Bard's hands, on each PC. It's only a thing to look at: it shows while the Bard's song
    /// is on (the same sign the music goes by), and isn't an item, so nothing is saved, sent or put in a pack.
    /// </summary>
    internal static class BardLyre
    {
        private const float SeenFrom = 60f;
        private static readonly Dictionary<ZDOID, LyreInHands> s_shown = new Dictionary<ZDOID, LyreInHands>();
        private static readonly List<ZDOID> s_drop = new List<ZDOID>();
        private static Mesh s_mesh;
        private static Material s_material;

        /// <summary>Twice a second, with the music: a lyre for each Bard playing in sight, and none for the rest.</summary>
        public static void Tick(Player p)
        {
            try
            {
                foreach (KeyValuePair<ZDOID, LyreInHands> kv in s_shown) if (kv.Value) kv.Value.Wanted = false;
                Vector3 me = p.transform.position;
                for (int i = 0; i < Villager.Instances.Count; i++)
                {
                    Villager v = Villager.Instances[i];
                    if (!BardMusic.IsPlaying(v) || Vector3.Distance(v.transform.position, me) > SeenFrom) continue;
                    ZDOID id = v.Zdo.m_uid;
                    if (!s_shown.TryGetValue(id, out LyreInHands l) || !l) s_shown[id] = l = Give(v);
                    if (l) l.Wanted = true;
                }
                s_drop.Clear();
                foreach (KeyValuePair<ZDOID, LyreInHands> kv in s_shown) if (!kv.Value) s_drop.Add(kv.Key); // put away
                foreach (ZDOID id in s_drop) s_shown.Remove(id);
            }
            catch (Exception e) { VLog.Once("bard-lyre", "Bard: couldn't show the lyre: " + e.Message); }
        }

        internal static void ResetWorld()
        {
            foreach (LyreInHands l in s_shown.Values) if (l) UnityEngine.Object.Destroy(l.gameObject);
            s_shown.Clear();
        }

        private static LyreInHands Give(Villager v)
        {
            Material mat = Look();
            if (mat == null) return null; // said why, once
            LyreArm left = LyreArm.Of(v, "Left"), right = LyreArm.Of(v, "Right");
            if (left == null || right == null)
            {
                VLog.Once("bard-lyre-arms", "Bard: couldn't find a villager's arms, so no lyre is shown");
                return null;
            }
            var go = new GameObject("vlg_lyre") { layer = v.gameObject.layer };
            go.transform.SetParent(v.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = Shape();
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            LyreInHands l = go.AddComponent<LyreInHands>();
            l.Body = v.transform;
            l.Left = left;
            l.Right = right;
            l.Offset = (v.Zdo.m_uid.ID % 97) * 0.37f; // two Bards don't move as one
            return l;
        }

        private static Mesh Shape()
        {
            if (s_mesh != null) return s_mesh;
            LyreShape.Make();
            s_mesh = new Mesh { name = "vlg_lyre" };
            s_mesh.SetVertices(LyreShape.Verts);
            s_mesh.SetNormals(LyreShape.Normals);
            s_mesh.SetUVs(0, LyreShape.Uvs);
            s_mesh.SetTriangles(LyreShape.Tris, 0);
            s_mesh.RecalculateBounds();
            return s_mesh;
        }

        /// <summary>Our own small texture on a copy of a wooden game item's material, so the game lights it like its own.</summary>
        private static Material Look()
        {
            if (s_material != null) return s_material;
            foreach (string item in new[] { "Club", "ShieldWood", "Bow", "Torch" })
            {
                GameObject go = PrefabManager.Cache.GetPrefab<GameObject>(item);
                MeshRenderer r = go != null ? go.GetComponentsInChildren<MeshRenderer>(true)
                    .FirstOrDefault(x => x.sharedMaterial != null && x.sharedMaterial.HasProperty("_MainTex")) : null;
                if (r == null) continue;
                var tex = new Texture2D(LyreShape.TexSize, LyreShape.TexSize, TextureFormat.RGBA32, false)
                {
                    name = "vlg_lyre", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
                };
                tex.SetPixels32(LyreShape.Pixels());
                tex.Apply();
                var m = new Material(r.sharedMaterial) { name = "vlg_lyre", mainTexture = tex, mainTextureOffset = Vector2.zero, mainTextureScale = Vector2.one };
                // the item's own bumps, shine and glow are drawn for its shape, not ours
                foreach (string map in new[] { "_BumpMap", "_MetallicGlossMap", "_EmissionMap", "_MetalTex" })
                    if (m.HasProperty(map)) m.SetTexture(map, null);
                if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.15f);
                m.DisableKeyword("_NORMALMAP");
                m.DisableKeyword("_METALLICGLOSSMAP");
                m.DisableKeyword("_EMISSION");
                return s_material = m;
            }
            VLog.Once("bard-lyre-look", "Bard: no wooden item to take a material from, so no lyre is shown");
            return null;
        }
    }

    /// <summary>One arm of the body: its bones, found by name under the body's animator.</summary>
    internal class LyreArm
    {
        private Transform m_upper, m_fore, m_hand, m_middle, m_index, m_little;

        public Vector3 Shoulder => m_upper.position;
        public bool Ok => m_upper && m_fore && m_hand;
        public float Length => Vector3.Distance(m_upper.position, m_fore.position) + Vector3.Distance(m_fore.position, m_hand.position);

        public static LyreArm Of(Villager v, string side)
        {
            Animator a = v.m_humanoid != null ? v.m_humanoid.m_animator : null;
            if (a == null) return null;
            foreach (Transform t in a.GetComponentsInChildren<Transform>(true))
            {
                // LeftArm > LeftForeArm > LeftHand, whatever comes before the names
                if (!t.name.EndsWith(side + "Hand", StringComparison.Ordinal)) continue;
                Transform fore = t.parent, upper = fore != null ? fore.parent : null;
                if (upper == null || !fore.name.EndsWith(side + "ForeArm", StringComparison.Ordinal)
                    || !upper.name.EndsWith(side + "Arm", StringComparison.Ordinal)) continue;
                return new LyreArm
                {
                    m_upper = upper, m_fore = fore, m_hand = t,
                    m_middle = Finger(t, side + "HandMiddle1"), m_index = Finger(t, side + "HandIndex1"), m_little = Finger(t, side + "HandPinky1")
                };
            }
            return null;
        }

        private static Transform Finger(Transform hand, string name)
        {
            foreach (Transform t in hand) if (t.name.EndsWith(name, StringComparison.Ordinal)) return t;
            return null;
        }

        /// <summary>
        /// Turns the arm so the hand is at the wrist's place, over what the body's own animation did this frame.
        /// Goes by where the bones are, not by how each is turned, so nothing depends on how the body was rigged.
        /// </summary>
        public void Reach(Vector3 wrist, Vector3 bend, Vector3 fingers, Vector3 knuckles, float weight)
        {
            Quaternion upper0 = m_upper.localRotation, fore0 = m_fore.localRotation, hand0 = m_hand.localRotation;
            float up = Vector3.Distance(m_upper.position, m_fore.position), down = Vector3.Distance(m_fore.position, m_hand.position);
            Vector3 elbow = LyreHold.Elbow(m_upper.position, ref wrist, up, down, bend);
            m_upper.rotation = Quaternion.FromToRotation(m_fore.position - m_upper.position, elbow - m_upper.position) * m_upper.rotation;
            m_fore.rotation = Quaternion.FromToRotation(m_hand.position - m_fore.position, wrist - m_fore.position) * m_fore.rotation;
            if (m_middle)
            {
                Vector3 along = m_middle.position - m_hand.position;
                if (m_index && m_little)
                    m_hand.rotation = Quaternion.LookRotation(fingers, knuckles)
                        * Quaternion.Inverse(Quaternion.LookRotation(along, m_index.position - m_little.position)) * m_hand.rotation;
                else m_hand.rotation = Quaternion.FromToRotation(along, fingers) * m_hand.rotation;
            }
            if (weight >= 0.999f) return;
            m_upper.localRotation = Quaternion.Slerp(upper0, m_upper.localRotation, weight);
            m_fore.localRotation = Quaternion.Slerp(fore0, m_fore.localRotation, weight);
            m_hand.localRotation = Quaternion.Slerp(hand0, m_hand.localRotation, weight);
        }
    }

    /// <summary>On the lyre itself: every frame, after the body's animation, holds it up and moves the hands.</summary>
    internal class LyreInHands : MonoBehaviour
    {
        private const float EaseSeconds = 0.4f; // the arms going to the lyre, and back to their own

        public Transform Body;
        public LyreArm Left, Right;
        public float Offset;
        public bool Wanted = true;
        private float m_weight;
        private MeshRenderer m_drawn;

        private void Awake() => m_drawn = GetComponent<MeshRenderer>();

        private void LateUpdate()
        {
            m_weight = Mathf.MoveTowards(m_weight, Wanted ? 1f : 0f, Time.deltaTime / EaseSeconds);
            if (!Body || !Left.Ok || !Right.Ok || (!Wanted && m_weight <= 0f))
            {
                Destroy(gameObject);
                return;
            }
            float w = Mathf.SmoothStep(0f, 1f, m_weight);
            LyreHold.Frame f = LyreHold.At(Left.Shoulder, Right.Shoulder, Body.right, Body.up, Body.forward,
                (Left.Length + Right.Length) * 0.5f, Time.time + Offset);
            transform.SetPositionAndRotation(f.Foot, Quaternion.LookRotation(f.Front, f.Up));
            Vector3 parent = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(f.Size / parent.x, f.Size / parent.y, f.Size / parent.z);
            m_drawn.enabled = m_weight > 0.5f; // appears as the hands get there
            Left.Reach(f.LeftWrist, f.LeftElbow, f.LeftFingers, f.LeftKnuckles, w);
            Right.Reach(f.RightWrist, f.RightElbow, f.RightFingers, f.RightKnuckles, w);
        }
    }
}
