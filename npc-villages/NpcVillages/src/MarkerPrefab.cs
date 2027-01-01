using System;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>The marker as a prefab, and the places in new worlds where villages are.</summary>
    internal static class MarkerPrefab
    {
        public const string Name = "npcv_village";
        private static GameObject s_prefab;

        public static void Register()
        {
            GameObject go = PrefabManager.Instance.CreateEmptyPrefab(Name, true); // a cube with a ZNetView that's saved
            foreach (Component c in new Component[] { go.GetComponent<MeshRenderer>(), go.GetComponent<MeshFilter>(), go.GetComponent<Collider>() })
                if (c != null) UnityEngine.Object.DestroyImmediate(c);
            go.transform.localScale = Vector3.one;
            go.transform.localPosition = Vector3.zero;

            var post = new GameObject("post");
            post.transform.SetParent(go.transform, false);
            Look("wood_pole2", post.transform, new Vector3(0f, 0.8f, 0f), Quaternion.identity);
            Look("sign", post.transform, new Vector3(0f, 1.35f, 0.16f), Quaternion.identity);
            BoxCollider box = post.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.95f, 0.05f);
            box.size = new Vector3(0.9f, 1.9f, 0.5f);
            int layer = LayerMask.NameToLayer("piece_nonsolid"); // to be pointed at, not walked into
            foreach (Transform t in post.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;

            go.AddComponent<VillageMarker>();
            PrefabManager.Instance.AddPrefab(new CustomPrefab(go, false));
            s_prefab = go;
        }

        public const string ThingName = "npcv_thing";

        /// <summary>What an errand has out there (ErrandThing).</summary>
        public static void RegisterThing()
        {
            GameObject go = PrefabManager.Instance.CreateEmptyPrefab(ThingName, true);
            foreach (Component c in new Component[] { go.GetComponent<MeshRenderer>(), go.GetComponent<MeshFilter>(), go.GetComponent<Collider>() })
                if (c != null) UnityEngine.Object.DestroyImmediate(c);
            go.transform.localScale = Vector3.one;
            go.transform.localPosition = Vector3.zero;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.5f, 0f);
            box.size = new Vector3(1.2f, 1f, 1f);
            ErrandThing thing = go.AddComponent<ErrandThing>();
            GameObject Part(string name)
            {
                var part = new GameObject(name);
                part.transform.SetParent(go.transform, false);
                part.SetActive(false); // which one shows is up to the errand
                return part;
            }
            Look("piece_chest_wood", (thing.m_goods = Part("goods")).transform, Vector3.zero, Quaternion.identity);
            Look("piece_chest_wood", (thing.m_small = Part("small")).transform, Vector3.zero, Quaternion.identity);
            thing.m_small.transform.localScale = Vector3.one * 0.5f;
            Look("fire_pit", (thing.m_fire = Part("fire")).transform, Vector3.zero, Quaternion.identity);
            Flame("fire_pit", (thing.m_flame = Part("flame")).transform, thing.m_fire.transform);
            Look("wood_pole2", (thing.m_post = Part("post")).transform, new Vector3(0f, 0.8f, 0f), Quaternion.identity);
            Look("sign", thing.m_post.transform, new Vector3(0f, 1.35f, 0.16f), Quaternion.identity);
            int layer = LayerMask.NameToLayer("piece_nonsolid");
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            PrefabManager.Instance.AddPrefab(new CustomPrefab(go, false));
        }

        /// <summary>A fire's flame on its own, so it can burn or not; and taken off the look of the fireplace itself.</summary>
        private static void Flame(string prefab, Transform parent, Transform fireplace)
        {
            GameObject src = PrefabManager.Cache.GetPrefab<GameObject>(prefab);
            Fireplace fire = src != null ? src.GetComponent<Fireplace>() : null;
            if (fire == null || fire.m_enabledObject == null) { Plugin.Log.LogWarning($"{prefab} has no flame in this game: signal fires don't show that they burn"); return; }
            foreach (GameObject on in new[] { fire.m_enabledObject, fire.m_enabledObjectLow, fire.m_enabledObjectHigh })
                if (on != null)
                    foreach (Transform t in fireplace.GetComponentsInChildren<Transform>(true))
                        if (t != null && t != fireplace && t.name == on.name) UnityEngine.Object.DestroyImmediate(t.gameObject);
            Copy(prefab, src, fire.m_enabledObject, parent, Vector3.zero, Quaternion.identity);
            // a big fire and a low one are parts of it, or stand beside it: the big one shows
            GameObject high = fire.m_enabledObjectHigh, low = fire.m_enabledObjectLow;
            if (high != null && !high.transform.IsChildOf(fire.m_enabledObject.transform)) Copy(prefab, src, high, parent, Vector3.zero, Quaternion.identity);
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            {
                if (high != null && t.name == high.name) t.gameObject.SetActive(true);
                else if (low != null && t.name == low.name) t.gameObject.SetActive(false);
            }
        }

        /// <summary>A piece's look only: no scripts, no colliders.</summary>
        internal static void Look(string prefab, Transform parent, Vector3 at, Quaternion rot)
        {
            GameObject src = PrefabManager.Cache.GetPrefab<GameObject>(prefab);
            if (src == null) { Plugin.Log.LogWarning($"No {prefab} in this game: the village's post goes without"); return; }
            WearNTear wear = src.GetComponent<WearNTear>();
            GameObject from = wear != null && wear.m_new != null ? wear.m_new : src;
            Copy(prefab, src, from, parent, at, rot);
        }

        internal static void Copy(string prefab, GameObject src, GameObject from, Transform parent, Vector3 at, Quaternion rot)
        {
            GameObject go = UnityEngine.Object.Instantiate(from, parent, false); // the parent isn't active: nothing on it wakes up
            foreach (MonoBehaviour m in go.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(m);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            go.name = prefab;
            // where the model sits inside its own piece, and then where the piece goes
            Vector3 pos = Vector3.zero, size = Vector3.one;
            Quaternion turn = Quaternion.identity;
            for (Transform t = from.transform; t != null && t != src.transform; t = t.parent)
            {
                pos = t.localPosition + t.localRotation * Vector3.Scale(t.localScale, pos);
                turn = t.localRotation * turn;
                size = Vector3.Scale(t.localScale, size);
            }
            go.transform.localPosition = at + rot * pos;
            go.transform.localRotation = rot * turn;
            go.transform.localScale = size;
            go.SetActive(true);
        }

        /// <summary>One place for each kind that wants to be in the world. It holds the marker only; the marker does the rest.</summary>
        public static void RegisterLocations()
        {
            if (s_prefab == null || ModConfig.PerWorld.Value <= 0) return;
            foreach (VillageDef d in VillageFiles.Kinds.Values)
            {
                if (!d.InWorld && d.Kind != "meadows") continue; // (worlds from before 2.2.0 have places for those that nobody has seen yet: they're still known, but no new ones come)
                if (!Enum.TryParse(d.Biome, true, out Heightmap.Biome biome) || biome == Heightmap.Biome.None) { Plugin.Log.LogWarning($"{d.Kind}.village: there's no biome called {d.Biome}: not placed in new worlds"); continue; }
                GameObject place = ZoneManager.Instance.CreateLocationContainer("NPCV_" + d.Kind);
                GameObject marker = UnityEngine.Object.Instantiate(s_prefab, place.transform, false);
                marker.name = Name; // the game finds the prefab by this name
                marker.transform.localPosition = Vector3.zero;
                marker.GetComponent<VillageMarker>().m_kind = d.Kind;
                ZoneManager.Instance.AddCustomLocation(new CustomLocation(place, false, new LocationConfig
                {
                    Biome = biome,
                    Quantity = d.InWorld ? ModConfig.PerWorld.Value : 0,
                    Priotized = true,
                    ExteriorRadius = Mathf.Min(31f, d.Radius + 3f), // a zone is 64 m across: more would run into the next one
                    ClearArea = true,
                    RandomRotation = true,
                    MinAltitude = 3f,
                    MaxTerrainDelta = 5f,
                    MinDistance = 300f,
                    Group = "npcv",
                    MinDistanceFromSimilar = 600f,
                }));
            }
        }

        /// <summary>For npcv_place.</summary>
        public static VillageMarker Make(string kind, Vector3 at, float yaw)
        {
            GameObject prefab = ZNetScene.instance.GetPrefab(Name);
            if (prefab == null) return null;
            VillageMarker m = UnityEngine.Object.Instantiate(prefab, at, Quaternion.Euler(0f, yaw, 0f)).GetComponent<VillageMarker>();
            m.Become(kind);
            return m;
        }
    }
}
