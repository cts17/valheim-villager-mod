using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.60.5: turns the purple of a cloned piece (the rune table, for the settlement stone) red or grey. Works on the
    /// clone's own copies of its materials, so the game's rune table keeps its colours: purple colour settings (tint,
    /// emission), purple pixels in its colour and glow textures, its lights and its particles. Everything that isn't
    /// purple is left as it is.
    /// </summary>
    internal static class StoneColour
    {
        private static readonly string[] ColourProps = { "_Color", "_EmissionColor", "_TintColor", "_BaseColor", "_EmissiveColor", "_RimColor", "_MossColor" };
        private static readonly string[] TextureProps = { "_MainTex", "_EmissionMap", "_EmissiveTex", "_BaseMap" };

        public static void Apply(GameObject go, string colour)
        {
            bool grey = !string.IsNullOrEmpty(colour) && colour.Trim().StartsWith("g", StringComparison.OrdinalIgnoreCase);
            var t0 = System.Diagnostics.Stopwatch.StartNew();
            var mats = new Dictionary<Material, Material>();
            var texs = new Dictionary<Texture, Texture>();
            int colours = 0, textures = 0, lights = 0, particles = 0;

            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] ms = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    Material m = ms[i];
                    if (m == null) continue;
                    if (!mats.TryGetValue(m, out Material copy))
                    {
                        copy = new Material(m) { name = m.name + " (settlement stone)" };
                        foreach (string prop in ColourProps)
                        {
                            if (!copy.HasProperty(prop)) continue;
                            Color c = copy.GetColor(prop);
                            if (Shift(ref c, grey)) { copy.SetColor(prop, c); colours++; }
                        }
                        foreach (string prop in TextureProps)
                        {
                            if (!copy.HasProperty(prop) || !(copy.GetTexture(prop) is Texture2D tex)) continue;
                            if (!texs.TryGetValue(tex, out Texture done)) texs[tex] = done = ShiftTexture(tex, grey);
                            if (done != tex) { copy.SetTexture(prop, done); textures++; }
                        }
                        if (VLog.On) Plugin.Log.LogInfo($"Villagers: settlement stone material {m.name} ({m.shader?.name})");
                        mats[m] = copy;
                    }
                    ms[i] = copy;
                    any = true;
                }
                if (any) r.sharedMaterials = ms;
            }

            foreach (Light l in go.GetComponentsInChildren<Light>(true))
            {
                Color c = l.color;
                if (Shift(ref c, grey)) { l.color = c; lights++; }
            }

            foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = ps.main;
                ParticleSystem.MinMaxGradient g = main.startColor;
                if (ShiftGradient(ref g, grey)) { main.startColor = g; particles++; }
                ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
                if (col.enabled)
                {
                    ParticleSystem.MinMaxGradient cg = col.color;
                    if (ShiftGradient(ref cg, grey)) { col.color = cg; particles++; }
                }
            }

            Plugin.Log.LogInfo($"Villagers: settlement stone made {(grey ? "grey" : "red")}: {colours} colours, {textures} textures, " +
                               $"{lights} lights, {particles} particle colours changed ({t0.ElapsedMilliseconds} ms)");
        }

        // ---------- colours ----------

        /// <summary>Purple: a hue from blue-violet to magenta, with some colour in it.</summary>
        private static bool IsPurple(float h, float s) => s >= 0.22f && h >= 0.66f && h <= 0.96f;

        private static bool Shift(ref Color c, bool grey)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (!IsPurple(h, s)) return false;
            Color n = grey ? Color.HSVToRGB(0f, 0f, v * 0.85f, true) : Color.HSVToRGB(0.995f, Mathf.Min(1f, s * 1.05f), v, true);
            n.a = c.a;
            c = n;
            return true;
        }

        private static Gradient ShiftGradient(Gradient g, bool grey, ref bool changed)
        {
            if (g == null) return null;
            GradientColorKey[] keys = g.colorKeys;
            bool any = false;
            for (int i = 0; i < keys.Length; i++)
            {
                Color c = keys[i].color;
                if (Shift(ref c, grey)) { keys[i].color = c; any = true; }
            }
            if (!any) return g;
            var n = new Gradient();
            n.SetKeys(keys, g.alphaKeys);
            n.mode = g.mode;
            changed = true;
            return n;
        }

        private static bool ShiftGradient(ref ParticleSystem.MinMaxGradient g, bool grey)
        {
            bool changed = false;
            switch (g.mode)
            {
                case ParticleSystemGradientMode.Color:
                {
                    Color c = g.color;
                    if (Shift(ref c, grey)) { g = new ParticleSystem.MinMaxGradient(c); changed = true; }
                    break;
                }
                case ParticleSystemGradientMode.TwoColors:
                {
                    Color a = g.colorMin, b = g.colorMax;
                    bool ca = Shift(ref a, grey), cb = Shift(ref b, grey);
                    if (ca || cb) { g = new ParticleSystem.MinMaxGradient(a, b); changed = true; }
                    break;
                }
                case ParticleSystemGradientMode.Gradient:
                case ParticleSystemGradientMode.RandomColor:
                {
                    Gradient n = ShiftGradient(g.gradient, grey, ref changed);
                    if (changed) { var mode = g.mode; g = new ParticleSystem.MinMaxGradient(n) { mode = mode }; }
                    break;
                }
                case ParticleSystemGradientMode.TwoGradients:
                {
                    Gradient a = ShiftGradient(g.gradientMin, grey, ref changed);
                    Gradient b = ShiftGradient(g.gradientMax, grey, ref changed);
                    if (changed) g = new ParticleSystem.MinMaxGradient(a, b);
                    break;
                }
            }
            return changed;
        }

        // ---------- textures ----------

        /// <summary>
        /// A copy of the texture with its purple pixels shifted, or the texture itself when it has hardly any purple. The
        /// game's textures can't be read directly, so it's drawn to a render texture and read back from that.
        /// </summary>
        private static Texture ShiftTexture(Texture2D src, bool grey)
        {
            int w = src.width, h = src.height;
            if (w <= 0 || h <= 0 || w * h > 4096 * 4096) return src;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            Texture2D copy;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                copy = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = src.name + " (settlement stone)" };
                copy.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }

            Color32[] px = copy.GetPixels32();
            int purple = 0;
            for (int i = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                int max = Math.Max(c.r, Math.Max(c.g, c.b)), min = Math.Min(c.r, Math.Min(c.g, c.b));
                if (max == 0 || (max - min) * 100 < max * 22) continue;        // not colourful enough
                if (c.b <= c.g || c.r < c.g) continue;                          // purple has blue over green, and red at least green
                Color f = c;
                Color.RGBToHSV(f, out float hue, out float s, out float v);
                if (!IsPurple(hue, s)) continue;
                Color n = grey ? Color.HSVToRGB(0f, 0f, v * 0.85f) : Color.HSVToRGB(0.995f, Mathf.Min(1f, s * 1.05f), v);
                px[i] = new Color32((byte)Mathf.RoundToInt(n.r * 255f), (byte)Mathf.RoundToInt(n.g * 255f), (byte)Mathf.RoundToInt(n.b * 255f), c.a);
                purple++;
            }
            if (purple * 1000 < px.Length * 2) // under 0.2% purple: not worth a copy
            {
                UnityEngine.Object.Destroy(copy);
                return src;
            }
            copy.SetPixels32(px);
            copy.wrapMode = src.wrapMode;
            copy.filterMode = src.filterMode;
            copy.anisoLevel = src.anisoLevel;
            copy.Apply(true, false);
            try { copy.Compress(true); } catch { } // keeps the memory down, as the game's own are compressed
            copy.Apply(false, true);
            if (VLog.On) Plugin.Log.LogInfo($"Villagers: settlement stone texture {src.name}: {purple} of {px.Length} pixels recoloured");
            return copy;
        }
    }
}
