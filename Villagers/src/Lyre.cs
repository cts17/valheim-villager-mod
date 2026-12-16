using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.119.0: the Bard's lyre, built from the game's own models (a wooden shield for the soundbox, two antlers for the
    /// arms, a stick of fine wood for the crossbar) with five strings drawn as thin lines. It's an item cloned from the
    /// wooden shield, so it sits on the left arm like one; it can't be crafted. While a Bard plays, each PC near them shows
    /// it in their left hand (instead of whatever they hold there). Its place, angle and size can be tuned in the config
    /// (LyrePosition, LyreRotation, LyreScale), and the change shows on a playing Bard right away.
    /// </summary>
    internal static class Lyre
    {
        public const string PrefabName = "VLG_Lyre";
        private static GameObject s_prefab;

        private class Part
        {
            public string Name, Prefab;
            public string[] Hints;
            public Vector3 Pos, Rot, Scale;
        }

        // Cody's layout. Angles and sizes are a starting point; the whole lyre can be moved and turned from the config.
        private static readonly Part[] Parts =
        {
            new Part { Name = "soundbox", Prefab = "ShieldWood", Hints = new[] { "shield", "wood" }, Pos = new Vector3(0f, 0.05f, 0f), Rot = Vector3.zero, Scale = new Vector3(0.28f, 0.35f, 0.12f) },
            new Part { Name = "arm_left", Prefab = "HardAntler", Hints = new[] { "antler", "horn" }, Pos = new Vector3(-0.11f, 0.32f, 0f), Rot = new Vector3(0f, 0f, 15f), Scale = new Vector3(0.35f, 0.45f, 0.35f) },
            new Part { Name = "arm_right", Prefab = "HardAntler", Hints = new[] { "antler", "horn" }, Pos = new Vector3(0.11f, 0.32f, 0f), Rot = new Vector3(0f, 180f, -15f), Scale = new Vector3(0.35f, 0.45f, 0.35f) },
            new Part { Name = "crossbar", Prefab = "FineWood", Hints = new[] { "finewood", "fine", "plank", "wood" }, Pos = new Vector3(0f, 0.56f, 0f), Rot = new Vector3(0f, 0f, 90f), Scale = new Vector3(0.06f, 0.16f, 0.06f) },
        };

        private const int Strings = 5;
        private const float StringGap = 0.032f, StringY = 0.32f, StringZ = 0.02f, StringHalf = 0.24f, StringWidth = 0.003f;
        private static readonly Color StringColour = new Color(0.12f, 0.1f, 0.08f, 1f);

        /// <summary>From OnVanillaPrefabsAvailable: the lyre item, built once the game's own models can be read.</summary>
        public static void Register()
        {
            GameObject shield = PrefabManager.Cache.GetPrefab<GameObject>("ShieldWood");
            if (shield == null) { Plugin.Log.LogWarning("Lyre: the game has no ShieldWood, so the Bard plays without a lyre"); return; }

            var item = new CustomItem(PrefabName, "ShieldWood");
            ItemDrop drop = item.ItemDrop;
            if (drop == null) { Plugin.Log.LogWarning("Lyre: the cloned shield has no ItemDrop, so the Bard plays without a lyre"); return; }
            ItemDrop.ItemData.SharedData sh = drop.m_itemData.m_shared;
            sh.m_name = "Viking Lyre";
            sh.m_description = "A carved wooden lyre strung with sinew.";
            sh.m_weight = 1.5f;
            sh.m_maxStackSize = 1;

            Transform attach = item.ItemPrefab.transform.Find("attach");
            if (attach == null) { Plugin.Log.LogWarning("Lyre: the cloned shield has no 'attach' model, so the Bard plays without a lyre"); return; }
            // The shield's own model is hidden; the lyre's parts go under one root that the config moves and turns.
            foreach (MeshRenderer r in attach.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
            var root = new GameObject("lyre");
            root.transform.SetParent(attach, false);

            int built = 0;
            foreach (Part p in Parts) if (AddPart(root.transform, p)) built++;
            AddStrings(root.transform);
            ItemManager.Instance.AddItem(item);
            s_prefab = item.ItemPrefab;
            Plugin.Log.LogInfo($"Lyre: built from {built} of {Parts.Length} parts and {Strings} strings");
        }

        private static bool AddPart(Transform root, Part p)
        {
            GameObject src = PrefabManager.Cache.GetPrefab<GameObject>(p.Prefab);
            if (src == null) { Plugin.Log.LogWarning($"Lyre: the game has no {p.Prefab}; the {p.Name} is left out"); return false; }
            MeshFilter mf = PickMesh(src, p.Hints, p.Name);
            if (mf == null) { Plugin.Log.LogWarning($"Lyre: {p.Prefab} has no model; the {p.Name} is left out"); return false; }
            var go = new GameObject(p.Name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = p.Pos;
            go.transform.localEulerAngles = p.Rot;
            go.transform.localScale = p.Scale;
            go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            MeshRenderer from = mf.GetComponent<MeshRenderer>();
            MeshRenderer to = go.AddComponent<MeshRenderer>();
            if (from != null) to.sharedMaterials = from.sharedMaterials;
            return true;
        }

        /// <summary>
        /// The model to use from an item: the first whose object or mesh name holds one of the hints (lower levels of
        /// detail skipped), else the one in its equipped ('attach') model, else the largest. Logs the names it chose from
        /// when no hint matched, so a better hint can be found.
        /// </summary>
        private static MeshFilter PickMesh(GameObject prefab, string[] hints, string part)
        {
            List<MeshFilter> all = prefab.GetComponentsInChildren<MeshFilter>(true)
                .Where(m => m != null && m.sharedMesh != null && !IsLowDetail(m)).ToList();
            if (all.Count == 0) return null;
            foreach (string h in hints)
            {
                MeshFilter hit = all.FirstOrDefault(m => Has(m.name, h) || Has(m.sharedMesh.name, h));
                if (hit != null) return hit;
            }
            Transform attach = prefab.transform.Find("attach");
            MeshFilter pick = (attach != null ? all.Where(m => m.transform.IsChildOf(attach)).OrderByDescending(Size).FirstOrDefault() : null)
                ?? all.OrderByDescending(Size).First();
            Plugin.Log.LogWarning($"Lyre: no model named like '{string.Join("/", hints)}' in {prefab.name} for the {part}; using '{pick.name}' "
                + $"(models there: {string.Join(", ", all.Select(m => $"{m.name}:{m.sharedMesh.name}"))})");
            return pick;
        }

        private static bool Has(string s, string h) => s != null && s.IndexOf(h, StringComparison.OrdinalIgnoreCase) >= 0;
        private static bool IsLowDetail(MeshFilter m) =>
            Has(m.name, "lod1") || Has(m.name, "lod2") || Has(m.name, "lod3") || Has(m.name, "_lod_1") || Has(m.name, "_lod_2");
        private static float Size(MeshFilter m) { Vector3 s = m.sharedMesh.bounds.size; return s.x * s.y * s.z; }

        private static Material s_stringMat;

        private static void AddStrings(Transform root)
        {
            if (s_stringMat == null)
            {
                Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
                if (sh == null) { Plugin.Log.LogWarning("Lyre: no shader for the strings; the lyre has none"); return; }
                s_stringMat = new Material(sh) { color = StringColour };
            }
            for (int i = 0; i < Strings; i++)
            {
                float x = (i - Strings / 2) * StringGap;
                var go = new GameObject($"string{i + 1}");
                go.transform.SetParent(root, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.positionCount = 2;
                lr.SetPosition(0, new Vector3(x, StringY - StringHalf, StringZ));
                lr.SetPosition(1, new Vector3(x, StringY + StringHalf, StringZ));
                lr.widthMultiplier = StringWidth;
                lr.material = s_stringMat;
                lr.startColor = lr.endColor = StringColour;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
            }
        }

        // ---------- in a playing Bard's left hand, on this PC ----------

        private class Held
        {
            public GameObject Lyre;
            public GameObject Hidden;
            public readonly List<Renderer> Off = new List<Renderer>();
        }

        private static readonly Dictionary<Villager, Held> s_held = new Dictionary<Villager, Held>();
        private static readonly HashSet<Villager> s_seen = new HashSet<Villager>();
        private static FieldInfo s_leftInstance;
        private static bool s_warned;

        /// <summary>From BardMusic.Tick, for each Bard playing near this PC's player.</summary>
        public static void Hold(Villager v)
        {
            if (s_prefab == null || v == null) return;
            s_seen.Add(v);
            VisEquipment vis = v.GetComponent<VisEquipment>();
            if (vis == null || vis.m_leftHand == null)
            {
                if (!s_warned) { s_warned = true; Plugin.Log.LogWarning("Lyre: a Bard has no left hand to hold it"); }
                return;
            }
            if (!s_held.TryGetValue(v, out Held h) || h.Lyre == null)
            {
                Transform attach = s_prefab.transform.Find("attach");
                if (attach == null) return;
                GameObject inst = UnityEngine.Object.Instantiate(attach.gameObject, vis.m_leftHand, false);
                inst.name = "vlg_lyre";
                inst.transform.localPosition = attach.localPosition;
                inst.transform.localRotation = attach.localRotation;
                h = new Held { Lyre = inst };
                s_held[v] = h;
            }
            HideLeftItem(vis, h);
            Tune(h.Lyre);
        }

        /// <summary>Whatever the Bard holds in the left hand (a shield, a torch) is hidden while the lyre is out.</summary>
        private static void HideLeftItem(VisEquipment vis, Held h)
        {
            if (s_leftInstance == null) s_leftInstance = AccessTools.Field(typeof(VisEquipment), "m_leftItemInstance");
            GameObject left = s_leftInstance?.GetValue(vis) as GameObject;
            if (left == h.Hidden) return;
            Show(h);
            h.Hidden = left;
            if (left == null) return;
            foreach (Renderer r in left.GetComponentsInChildren<Renderer>(true))
                if (r.enabled) { r.enabled = false; h.Off.Add(r); }
        }

        private static void Show(Held h)
        {
            foreach (Renderer r in h.Off) if (r != null) r.enabled = true;
            h.Off.Clear();
            h.Hidden = null;
        }

        private static void Tune(GameObject inst)
        {
            Transform root = inst.transform.Find("lyre");
            if (root == null) return;
            root.localPosition = ParseVec(VillagerConfig.LyrePosition.Value);
            root.localEulerAngles = ParseVec(VillagerConfig.LyreRotation.Value);
            root.localScale = Vector3.one * Mathf.Clamp(VillagerConfig.LyreScale.Value, 0.1f, 5f);
        }

        private static Vector3 ParseVec(string s)
        {
            string[] f = (s ?? "").Split(',');
            float Get(int i) => i < f.Length && float.TryParse(f[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ? x : 0f;
            return new Vector3(Get(0), Get(1), Get(2));
        }

        /// <summary>From BardMusic.Tick: the lyre is put away on Bards that stopped playing or went out of range.</summary>
        public static void Tidy()
        {
            foreach (Villager v in s_held.Keys.ToList())
            {
                if (v != null && s_seen.Contains(v)) continue;
                Drop(v);
            }
            s_seen.Clear();
        }

        private static void Drop(Villager v)
        {
            if (!s_held.TryGetValue(v, out Held h)) return;
            Show(h);
            if (h.Lyre != null) UnityEngine.Object.Destroy(h.Lyre);
            s_held.Remove(v);
        }

        internal static void ResetWorld()
        {
            foreach (Villager v in s_held.Keys.ToList()) Drop(v);
            s_seen.Clear();
        }
    }
}
