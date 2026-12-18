using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.126.0 (gear kits and outfits, step 1): the tint check, and showing gear a villager isn't wearing.
    ///
    /// Shown gear: a villager can show another helmet, chest, legs or cape than the one equipped (vlg_show_*, the item's
    /// hash, on the villager). Whoever runs them puts that name where the game saves what's worn, so every player sees it;
    /// armour still comes from what's really equipped.
    ///
    /// Tint (this PC only, for now): the chest and legs are textures laid on the body, so a tinted copy of each is made
    /// (once per texture and colour). "dye" recolours only the piece's main colour and leaves trim, metal and stitching of
    /// other colours as they are; "all" recolours everything. Helmet and cape meshes get the same on their own texture.
    ///
    /// Console (F5): vlg_look show|tint|clear ..., on the villager you look at (or the nearest within 6 m), or "me".
    /// </summary>
    internal static class LookTest
    {
        internal static readonly string[] Slots = { "helmet", "chest", "legs", "cape" };
        internal static readonly int[] K_Show =
        {
            "vlg_show_helmet".GetStableHashCode(), "vlg_show_chest".GetStableHashCode(),
            "vlg_show_legs".GetStableHashCode(), "vlg_show_cape".GetStableHashCode(),
        };
        internal const string Rpc = "VLG_Show";

        // ---------- shown gear ----------

        private static int Shown(VisEquipment vis, int slot)
        {
            if (vis == null) return 0;
            Villager v = vis.GetComponent<Villager>();
            if (v == null || !v.IsValid) return 0;
            return v.Zdo.GetInt(K_Show[slot], 0);
        }

        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.SetHelmetItem))]
        private static class HelmetPatch { private static void Prefix(VisEquipment __instance, ref int __0) { int s = Shown(__instance, 0); if (s != 0) __0 = s; } }

        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.SetChestItem))]
        private static class ChestPatch { private static void Prefix(VisEquipment __instance, ref int __0) { int s = Shown(__instance, 1); if (s != 0) __0 = s; } }

        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.SetLegItem))]
        private static class LegPatch { private static void Prefix(VisEquipment __instance, ref int __0) { int s = Shown(__instance, 2); if (s != 0) __0 = s; } }

        [HarmonyPatch(typeof(VisEquipment), nameof(VisEquipment.SetShoulderItem))]
        private static class CapePatch
        {
            private static void Prefix(VisEquipment __instance, ref int __0, ref int __1)
            {
                int s = Shown(__instance, 3);
                if (s != 0 && s != __0) { __0 = s; __1 = 0; }
            }
        }

        /// <summary>On whoever runs the villager: show this item in this slot ("" for what's equipped), and draw it now.</summary>
        internal static void RPC_Show(Villager v, string slot, string prefab)
        {
            if (!v.IsRunHere) return;
            int i = Array.IndexOf(Slots, slot);
            if (i < 0) return;
            v.Zdo.Set(K_Show[i], string.IsNullOrEmpty(prefab) ? 0 : prefab.GetStableHashCode());
            VisEquipment vis = v.GetComponent<VisEquipment>();
            if (vis == null) return;
            // a slot back to its equipped item: the game writes it again only when the name changes
            if (string.IsNullOrEmpty(prefab))
                switch (i)
                {
                    case 0: vis.SetHelmetItem(-1); break;
                    case 1: vis.SetChestItem(-1); break;
                    case 2: vis.SetLegItem(-1); break;
                    default: vis.SetShoulderItem(-1, 0, 0); break;
                }
            GearLooks.Force(v.m_humanoid, vis);
        }

        // ---------- tint ----------

        internal class Tint : MonoBehaviour
        {
            public Color Color;
            public bool All;
            public float Next;
            public readonly HashSet<int> Done = new HashSet<int>(); // the textures this put on, to know when the game put its own back
            public string Report = "";
        }

        private static readonly Dictionary<string, Texture2D> s_cache = new Dictionary<string, Texture2D>();
        private static readonly HashSet<int> s_ours = new HashSet<int>();

        [HarmonyPatch(typeof(VisEquipment), "CustomUpdate")]
        private static class TintUpdate
        {
            private static void Postfix(VisEquipment __instance)
            {
                Tint t = __instance.GetComponent<Tint>();
                if (t == null || Time.time < t.Next) return;
                t.Next = Time.time + 0.5f;
                try { Apply(__instance, t); }
                catch (Exception e) { VLog.Once("looktest-tint", "Villagers: the tint test failed: " + e.Message); UnityEngine.Object.Destroy(t); }
            }
        }

        private static void Apply(VisEquipment vis, Tint t)
        {
            var notes = new List<string>();
            SkinnedMeshRenderer body = vis.m_bodyModel;
            if (body != null)
            {
                Material m = body.material;
                foreach (string prop in new[] { "_ChestTex", "_LegsTex" })
                {
                    if (!m.HasProperty(prop)) continue;
                    Texture tex = m.GetTexture(prop);
                    if (tex == null || s_ours.Contains(tex.GetInstanceID())) continue;
                    Texture2D dyed = Dyed(tex, t, out string note);
                    if (dyed != null) m.SetTexture(prop, dyed);
                    notes.Add($"{(prop == "_ChestTex" ? "chest" : "legs")}: {tex.name} {note}");
                }
            }
            var meshes = new List<GameObject>();
            if (vis.m_helmetItemInstance != null) meshes.Add(vis.m_helmetItemInstance);
            if (vis.m_shoulderItemInstances != null) meshes.AddRange(vis.m_shoulderItemInstances.Where(x => x != null));
            if (vis.m_chestItemInstances != null) meshes.AddRange(vis.m_chestItemInstances.Where(x => x != null));
            if (vis.m_legItemInstances != null) meshes.AddRange(vis.m_legItemInstances.Where(x => x != null));
            foreach (GameObject go in meshes)
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer) continue;
                    foreach (Material m in r.materials)
                    {
                        if (m == null || !m.HasProperty("_MainTex")) continue;
                        Texture tex = m.GetTexture("_MainTex");
                        if (tex == null || s_ours.Contains(tex.GetInstanceID())) continue;
                        Texture2D dyed = Dyed(tex, t, out string note);
                        if (dyed != null) m.SetTexture("_MainTex", dyed);
                        notes.Add($"{go.name.Replace("(Clone)", "")}/{r.name}: {tex.name} {note}");
                    }
                }
            if (notes.Count > 0)
            {
                t.Report = string.Join("\n", notes);
                Plugin.Log.LogInfo("Villagers tint test on " + vis.name + ":\n" + t.Report);
                Say(t.Report);
            }
        }

        private static Texture2D Dyed(Texture src, Tint t, out string note)
        {
            string key = src.GetInstanceID() + ":" + ColorUtility.ToHtmlStringRGB(t.Color) + (t.All ? "a" : "d");
            if (s_cache.TryGetValue(key, out Texture2D had) && had != null) { note = "(again)"; return had; }
            int w = src.width, h = src.height;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = src.name + " (vlg tint)", wrapMode = src.wrapMode, filterMode = src.filterMode, anisoLevel = src.anisoLevel };
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] px = copy.GetPixels32();

            // the piece's main colour: the hue most of its coloured, visible pixels have
            var bins = new float[36];
            double vSum = 0, sSum = 0, n = 0;
            for (int i = 0; i < px.Length; i += 3)
            {
                Color32 c = px[i];
                if (c.a < 25) continue;
                Color.RGBToHSV(c, out float hh, out float ss, out float vv);
                if (vv < 0.06f) continue;
                if (ss > 0.1f) bins[Mathf.Clamp((int)(hh * 36f), 0, 35)] += ss;
                vSum += vv; sSum += ss; n++;
            }
            int main = 0;
            for (int i = 1; i < 36; i++) if (bins[i] > bins[main]) main = i;
            float mainHue = (main + 0.5f) / 36f;
            float avgV = n > 0 ? (float)(vSum / n) : 0.5f, avgS = n > 0 ? (float)(sSum / n) : 0.3f;
            Color.RGBToHSV(t.Color, out float th, out float ts, out float tv);
            int changed = 0, seen = 0;
            for (int i = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                if (c.a < 8) continue;
                seen++;
                Color.RGBToHSV(c, out float hh, out float ss, out float vv);
                float weight = 1f;
                if (!t.All)
                {
                    float d = Mathf.Abs(hh - mainHue);
                    d = Mathf.Min(d, 1f - d) * 360f;
                    weight = Mathf.InverseLerp(45f, 20f, d) * Mathf.InverseLerp(0.06f, 0.18f, ss);
                }
                if (weight <= 0.01f) continue;
                float nv = Mathf.Clamp01(vv * (0.35f + tv) / Mathf.Max(0.15f, avgV + 0.35f) * 1.0f);
                float ns = Mathf.Clamp01(ts * Mathf.Clamp(ss / Mathf.Max(0.05f, avgS), 0.6f, 1.4f));
                Color dyed = Color.HSVToRGB(th, ns, nv);
                Color o = c;
                Color r = Color.Lerp(o, dyed, weight);
                r.a = o.a;
                px[i] = r;
                changed++;
            }
            copy.SetPixels32(px);
            copy.Apply(true);
            s_cache[key] = copy;
            s_ours.Add(copy.GetInstanceID());
            note = $"{w}x{h}, main hue {mainHue * 360f:0}, {(seen > 0 ? 100f * changed / seen : 0f):0}% recoloured";
            return copy;
        }

        /// <summary>Takes the tint off: the game draws each piece again from its own textures.</summary>
        private static void Untint(VisEquipment vis)
        {
            Tint t = vis.GetComponent<Tint>();
            if (t != null) UnityEngine.Object.DestroyImmediate(t);
            foreach (string f in new[] { "m_currentHelmetItemHash", "m_currentChestItemHash", "m_currentLegItemHash", "m_currentShoulderItemHash" })
                AccessTools.Field(typeof(VisEquipment), f)?.SetValue(vis, -1);
        }

        // ---------- the console command ----------

        private static readonly Dictionary<string, Color> Named = new Dictionary<string, Color>
        {
            ["red"] = new Color(0.62f, 0.12f, 0.10f), ["darkred"] = new Color(0.38f, 0.07f, 0.06f), ["orange"] = new Color(0.85f, 0.42f, 0.10f),
            ["amber"] = new Color(0.78f, 0.52f, 0.14f), ["yellow"] = new Color(0.88f, 0.74f, 0.20f), ["gold"] = new Color(0.80f, 0.62f, 0.18f),
            ["green"] = new Color(0.22f, 0.45f, 0.16f), ["palegreen"] = new Color(0.62f, 0.78f, 0.55f), ["teal"] = new Color(0.12f, 0.48f, 0.48f),
            ["blue"] = new Color(0.14f, 0.26f, 0.62f), ["darkblue"] = new Color(0.08f, 0.12f, 0.36f), ["purple"] = new Color(0.40f, 0.16f, 0.52f),
            ["brown"] = new Color(0.40f, 0.25f, 0.13f), ["black"] = new Color(0.10f, 0.10f, 0.10f), ["grey"] = new Color(0.50f, 0.50f, 0.50f),
            ["white"] = new Color(0.92f, 0.90f, 0.86f),
        };

        private static Terminal s_term;
        private static void Say(string s) { if (s_term != null) foreach (string l in s.Split('\n')) s_term.AddString(l); }

        [HarmonyPatch(typeof(Terminal), "InitTerminal")]
        private static class Register
        {
            private static void Postfix()
            {
                new Terminal.ConsoleCommand("vlg_look",
                    "[show <helmet|chest|legs|cape> <Item|->] [tint <colour|#rrggbb> [all]] [clear] [me]: Villagers' look test, on the villager you look at",
                    Run);
            }
        }

        private static void Run(Terminal.ConsoleEventArgs a)
        {
            s_term = a.Context;
            Player p = Player.m_localPlayer;
            if (p == null) return;
            List<string> args = a.Args.Skip(1).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            bool me = args.Remove("me");
            Villager v = me ? null : Villager.FromHover(p) ?? Villager.Instances
                .Where(o => o != null && o.IsValid && Vector3.Distance(o.transform.position, p.transform.position) < 6f)
                .OrderBy(o => Vector3.Distance(o.transform.position, p.transform.position)).FirstOrDefault();
            VisEquipment vis = me ? p.GetComponent<VisEquipment>() : v != null ? v.GetComponent<VisEquipment>() : null;
            if (vis == null) { Say("vlg_look: look at a villager (or stand within 6 m of one), or add \"me\""); return; }
            string who = me ? "you" : v.VName;
            if (args.Count == 0) { Say("vlg_look show chest ArmorTrollLeatherChest | vlg_look show cape - | vlg_look tint red | vlg_look tint blue all | vlg_look clear"); return; }
            switch (args[0].ToLowerInvariant())
            {
                case "show":
                {
                    if (me || args.Count < 3 || Array.IndexOf(Slots, args[1].ToLowerInvariant()) < 0) { Say("vlg_look show <helmet|chest|legs|cape> <ItemName|->, on a villager"); return; }
                    string item = args[2] == "-" ? "" : args[2];
                    if (item.Length > 0 && (ObjectDB.instance == null || ObjectDB.instance.GetItemPrefab(item) == null)) { Say($"vlg_look: no item called {item}"); return; }
                    if (v.IsRunHere) RPC_Show(v, args[1].ToLowerInvariant(), item);
                    else v.m_nview.InvokeRPC(Rpc, args[1].ToLowerInvariant(), item);
                    Say(item.Length > 0 ? $"{who} now shows {item} as their {args[1]}" : $"{who} shows their own {args[1]} again");
                    return;
                }
                case "tint":
                {
                    if (args.Count < 2) { Say("vlg_look tint <" + string.Join("|", Named.Keys) + "|#rrggbb> [all]"); return; }
                    string c = args[1].ToLowerInvariant();
                    if (!Named.TryGetValue(c, out Color col) && !ColorUtility.TryParseHtmlString(c.StartsWith("#") ? c : "#" + c, out col)) { Say($"vlg_look: no colour called {c}"); return; }
                    Untint(vis);
                    Tint t = vis.gameObject.AddComponent<Tint>();
                    t.Color = col;
                    t.All = args.Skip(2).Any(x => x.Equals("all", StringComparison.OrdinalIgnoreCase));
                    t.Next = Time.time + 0.3f;
                    Say($"Tinting what {who} wear{(me ? "" : "s")} {c} ({(t.All ? "everything" : "the main colour only")}), on this PC only. The log has the details.");
                    return;
                }
                case "clear":
                    Untint(vis);
                    if (!me) for (int i = 0; i < Slots.Length; i++)
                            if (v.Zdo.GetInt(K_Show[i], 0) != 0) { if (v.IsRunHere) RPC_Show(v, Slots[i], ""); else v.m_nview.InvokeRPC(Rpc, Slots[i], ""); }
                    Say($"{who}: tint off, and their own gear shows again");
                    return;
                default:
                    Say("vlg_look: show, tint or clear");
                    return;
            }
        }
    }
}
