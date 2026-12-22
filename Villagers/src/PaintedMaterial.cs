using System.Linq;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>Our own small texture on a copy of a wooden game item's material, so the game lights it like its own things.</summary>
    internal static class PaintedMaterial
    {
        /// <summary>'glow' is what shines by itself (null: nothing does). Null when there's no game item to go by.</summary>
        public static Material Make(string name, int size, Color32[] pixels, Color32[] glow = null)
        {
            foreach (string item in new[] { "Club", "ShieldWood", "Bow", "Torch" })
            {
                GameObject go = PrefabManager.Cache.GetPrefab<GameObject>(item);
                MeshRenderer r = go != null ? go.GetComponentsInChildren<MeshRenderer>(true)
                    .FirstOrDefault(x => x.sharedMaterial != null && x.sharedMaterial.HasProperty("_MainTex")) : null;
                if (r == null) continue;
                var m = new Material(r.sharedMaterial)
                {
                    name = name, mainTexture = Texture(name, size, pixels), mainTextureOffset = Vector2.zero, mainTextureScale = Vector2.one
                };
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
                if (glow != null && m.HasProperty("_EmissionMap") && m.HasProperty("_EmissionColor"))
                {
                    m.SetTexture("_EmissionMap", Texture(name + "_glow", size, glow));
                    m.SetColor("_EmissionColor", Color.white);
                    m.EnableKeyword("_EMISSION");
                }
                return m;
            }
            return null;
        }

        public static Texture2D Texture(string name, int size, Color32[] pixels, FilterMode filter = FilterMode.Point)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, filterMode = filter, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }
    }
}
