using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The small sign on a field or pen gate. It hangs on the outside: the ground behind it is the field or pen. On it is a
    /// picture of the crop chosen there (or, with none chosen, what grows there most), or of the animal there are most of.
    /// Drawn only: no hit box. It hangs on the part of the gate that swings, and opens with it.
    /// </summary>
    internal class GateSign : MonoBehaviour
    {
        private const float PictureSize = 0.32f, SeenFrom = 40f;

        public SpriteRenderer m_picture;
        private AreaMarker m_gate;
        private float m_next, m_look;
        private Sprite m_auto;
        private float m_light = 1f;

        /// <summary>Puts the sign on the gate's prefab.</summary>
        public static void AddTo(GameObject gate)
        {
            // the fence gate's leaf is its "door"; the pole beside it stays put
            Transform leaf = gate.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t != gate.transform && t.name == "door") ?? gate.transform;
            if (!PieceKit.MeshBounds(leaf, leaf.gameObject, out Bounds b)) { Plugin.Log.LogWarning($"Villagers: couldn't find where to hang the sign on {gate.name}"); return; }
            var hook = new GameObject("vlg_sign") { layer = gate.layer };
            hook.transform.SetParent(leaf, false);
            hook.transform.localPosition = new Vector3(b.center.x, b.center.y, b.max.z + 0.02f);

            GameObject board = PieceKit.Look("sign", hook.transform); // 1 m wide, 0.5 high and 0.1 thick
            if (board != null) board.transform.localScale = Vector3.Scale(board.transform.localScale, new Vector3(0.5f, 0.9f, 0.4f));

            var picture = new GameObject("picture") { layer = gate.layer };
            picture.transform.SetParent(hook.transform, false);
            picture.transform.localPosition = new Vector3(0f, 0f, 0.03f);
            picture.transform.localRotation = Quaternion.LookRotation(Vector3.back); // seen from outside
            gate.AddComponent<GateSign>().m_picture = picture.AddComponent<SpriteRenderer>();
        }

        private void Start()
        {
            if (ZNet.instance != null && ZNet.instance.IsDedicated()) { enabled = false; return; } // nobody looks at it there
            m_gate = GetComponent<AreaMarker>();
            if (m_gate != null) Show(AreaParts.Icon(m_gate)); // while placing it too
            m_next = Time.time + Random.Range(0f, 1f);
        }

        private void Update()
        {
            if (Time.time < m_next || m_gate == null || m_picture == null) return;
            m_next = Time.time + 1f;
            Camera cam = Utils.GetMainCamera();
            bool near = cam != null && Vector3.Distance(cam.transform.position, transform.position) < SeenFrom;
            m_picture.enabled = near;
            if (!near) return;
            // the picture takes no light of its own from the world, so it's dimmed for the night
            m_light = Mathf.MoveTowards(m_light, EnvMan.IsNight() ? 0.35f : 1f, 0.04f);
            m_picture.color = new Color(m_light, m_light, m_light, 1f);
            if (m_gate.IsValid) Show(Picture());
        }

        private void Show(Sprite s)
        {
            if (s == null || m_picture == null || m_picture.sprite == s) return;
            m_picture.sprite = s;
            Vector3 size = s.bounds.size;
            m_picture.transform.localScale = Vector3.one * (PictureSize / Mathf.Max(0.01f, Mathf.Max(size.x, size.y)));
        }

        private Sprite Picture()
        {
            PlantInfo chosen = m_gate.m_kind == AreaMarker.Kind.Field && m_gate.Seed.Length > 0 ? PlantTable.BySeed(m_gate.Seed) : null;
            if (chosen != null) { m_look = 0f; return AreaParts.Picture(chosen) ?? AreaParts.Icon(m_gate); }
            if (Time.time >= m_look)
            {
                m_look = Time.time + Random.Range(8f, 12f);
                m_auto = m_gate.m_field == null || !m_gate.m_field.Closed ? null : m_gate.m_kind == AreaMarker.Kind.Pen ? MostAnimals() : MostCrops();
            }
            return m_auto != null ? m_auto : AreaParts.Icon(m_gate);
        }

        private Sprite MostAnimals()
        {
            List<KeyValuePair<string, List<Character>>> kinds = KeeperJob.InPen(m_gate);
            return kinds.Count == 0 ? null : UiKit.ItemIcon(AreaWindow.Trophy(kinds.OrderByDescending(k => k.Value.Count).First().Value[0]));
        }

        private Sprite MostCrops()
        {
            PlantInfo most = FieldCrops.Most(m_gate);
            return most != null ? AreaParts.Picture(most) : null;
        }
    }
}
