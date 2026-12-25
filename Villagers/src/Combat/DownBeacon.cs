using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A beam of light over every knocked-out villager, a wanderer too, and every player who is down, so you can find them
    /// and help them up. Each game draws its own, from what their data says (KnockOut, PlayerDown); it goes out once
    /// they're up, or dead.
    /// </summary>
    internal static class DownBeacon
    {
        private const float Height = 40f, Width = 1.2f; // above the trees; soft-edged, so it looks about half as wide
        private static readonly Color Gold = new Color(1f, 0.82f, 0.4f, 0.75f);

        private static readonly Dictionary<Character, GameObject> s_beams = new Dictionary<Character, GameObject>();
        private static readonly HashSet<Character> s_down = new HashSet<Character>();
        private static readonly List<Character> s_out = new List<Character>();
        private static Material s_mat;
        private static bool s_noShader;
        private static float s_check;

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            foreach (GameObject go in s_beams.Values) if (go) Object.Destroy(go);
            s_beams.Clear();
            s_check = 0f;
        }

        public static void Tick()
        {
            if (Time.time >= s_check)
            {
                s_check = Time.time + 0.25f;
                s_down.Clear();
                if (VillagerConfig.DownBeacon.Value)
                {
                    foreach (Villager v in Villager.Instances) if (v && v.IsDown && v.m_humanoid) s_down.Add(v.m_humanoid);
                    foreach (Player p in Player.GetAllPlayers()) if (p && PlayerDown.IsDown(p)) s_down.Add(p);
                }
                foreach (KeyValuePair<Character, GameObject> kv in s_beams)
                    if (!kv.Key || !kv.Value || !s_down.Contains(kv.Key)) s_out.Add(kv.Key);
                foreach (Character c in s_out)
                {
                    if (s_beams[c]) Object.Destroy(s_beams[c]);
                    s_beams.Remove(c);
                }
                s_out.Clear();
                foreach (Character c in s_down)
                    if (!s_beams.ContainsKey(c)) s_beams[c] = Make();
            }
            foreach (KeyValuePair<Character, GameObject> kv in s_beams) // aboard a ship they move
                if (kv.Key && kv.Value) kv.Value.transform.position = kv.Key.transform.position;
        }

        private static GameObject Make()
        {
            var go = new GameObject("vlg_down_beacon");
            var lamp = new GameObject("light");
            lamp.transform.SetParent(go.transform, false);
            lamp.transform.localPosition = Vector3.up * 1.5f;
            Light light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Gold;
            light.range = 10f;
            light.intensity = 1.5f;
            light.shadows = LightShadows.None;

            Material mat = Beam();
            if (mat == null) return go; // the light alone
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.useWorldSpace = false;
            lr.widthMultiplier = Width;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.positionCount = 3;
            lr.SetPositions(new[] { Vector3.zero, Vector3.up * (Height / 2f), Vector3.up * Height });
            lr.startColor = Gold;
            lr.endColor = new Color(Gold.r, Gold.g, Gold.b, 0f); // fades out at the top
            return go;
        }

        /// <summary>Unlit, so it shows at night and in mist; brightest along the middle.</summary>
        private static Material Beam()
        {
            if (s_mat != null || s_noShader) return s_mat;
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) { s_noShader = true; Plugin.Log.LogWarning("No beam shader; villagers and players who are down get a light without a beam"); return null; }
            const int n = 32;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                float side = Mathf.Abs((y + 0.5f) / n * 2f - 1f); // across the beam: 0 in the middle, 1 at the edge
                var c = new Color32(255, 255, 255, (byte)(255f * (1f - side) * (1f - side)));
                for (int x = 0; x < n; x++) px[y * n + x] = c;
            }
            return s_mat = new Material(sh) { mainTexture = PaintedMaterial.Texture("vlg_beam", n, px, FilterMode.Bilinear) };
        }
    }
}
