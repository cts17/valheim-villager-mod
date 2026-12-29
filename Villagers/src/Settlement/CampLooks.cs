using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What stands round a work camp's fire, by how far it has grown, the work it's known for, its shaft and whether a crew is there.
    /// Only for the eye, on each game by itself: nothing to bump into, nothing saved.
    /// </summary>
    internal static class CampLooks
    {
        private struct Bit { public string Prefab; public float X, Z, Turn, Up; public Bit(string p, float x, float z, float turn, float up = 0f) { Prefab = p; X = x; Z = z; Turn = turn; Up = up; } }

        private static readonly Bit[] s_camp =
        {
            new Bit("bed", -3.4f, 0.6f, 80f), new Bit("piece_chest_wood", -2.6f, 2.8f, 135f), new Bit("piece_groundtorch_wood", 1.6f, 3.3f, 0f),
        };
        private static readonly Bit[] s_lodge =
        {
            new Bit("bed", -3.9f, -1.9f, 65f), new Bit("piece_table", 4.2f, -2.2f, 60f), new Bit("piece_bench01", 3.4f, -3.2f, 60f),
            new Bit("piece_chest_barrel", -1.2f, 4.0f, 0f), new Bit("piece_groundtorch_wood", -3.2f, -4.0f, 0f), new Bit("piece_groundtorch_wood", 4.6f, 1.6f, 0f),
        };
        // for the kind it's known for: one from the start, both at the last stage
        private static readonly Bit[][] s_known =
        {
            new[] { new Bit("stone_pile", 0.6f, 5.0f, 20f), new Bit("coal_pile", 2.6f, 5.2f, 0f) },
            new[] { new Bit("wood_stack", 0.6f, 5.0f, 10f), new Bit("wood_core_stack", 2.9f, 5.0f, 100f) },
            new[] { new Bit("piece_chest_barrel", 0.4f, 4.9f, 0f), new Bit("rug_straw", 2.4f, 5.0f, 30f) },
            new[] { new Bit("rug_deer", 0.8f, 4.9f, 40f), new Bit("bone_stack", 3.0f, 5.0f, 0f) },
            new[] { new Bit("piece_chest_barrel", 0.4f, 4.9f, 0f), new Bit("piece_chest_barrel", 1.5f, 5.3f, 60f) },
        };
        // the head of the shaft: a frame of poles before a heap of what came out
        private static readonly Bit[] s_shaft =
        {
            new Bit("wood_pole2", -6.5f, 0.5f, 0f), new Bit("wood_pole2", -6.5f, 2.5f, 0f), new Bit("wood_beam", -6.5f, 1.5f, 90f, 2f),
            new Bit("stone_pile", -7.7f, 1.5f, 15f), new Bit("piece_groundtorch_wood", -5.7f, 3.4f, 0f),
        };
        private static readonly Vector3 s_face = new Vector3(-7.2f, 0f, 1.5f);

        /// <summary>Where miners swing when the camp has only its shaft.</summary>
        public static Vector3 Face(Transform camp)
        {
            Vector3 at = camp.TransformPoint(s_face);
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(at, out float g)) at.y = g;
            return at;
        }

        private static readonly Bit[] s_crew = { new Bit("rug_straw", -1.9f, -3.4f, 20f), new Bit("rug_straw", 1.7f, -3.6f, -25f) };

        /// <summary>A name for how it looks now: another one means build it again.</summary>
        public static int Key(CampGrowth g, bool crew, bool shaft) => (shaft ? 64 : 0) + g.Stage * 16 + (g.Known + 1) * 2 + (crew ? 1 : 0);

        public static GameObject Build(Transform camp, CampGrowth g, bool crew, bool shaft)
        {
            var root = new GameObject("camp look");
            root.transform.SetParent(camp, false);
            var bits = new List<Bit>();
            if (g.Stage >= 1) bits.AddRange(s_camp);
            if (g.Stage >= 2) bits.AddRange(s_lodge);
            if (g.Known >= 0 && g.Stage >= 1) { bits.Add(s_known[g.Known][0]); if (g.Stage >= 2) bits.Add(s_known[g.Known][1]); }
            if (shaft) bits.AddRange(s_shaft);
            if (crew) bits.AddRange(s_crew);
            foreach (Bit b in bits)
            {
                try { Stand(root.transform, camp, b); }
                catch (Exception e) { VLog.Once("camp-look-" + b.Prefab, $"Villagers: a work camp's {b.Prefab} couldn't be shown: {e.Message}"); }
            }
            return root;
        }

        private static readonly Collider[] s_near = new Collider[16];

        private static void Stand(Transform root, Transform camp, Bit b)
        {
            Vector3 at = camp.TransformPoint(new Vector3(b.X, 0f, b.Z));
            if (ZoneSystem.instance == null || !ZoneSystem.instance.GetGroundHeight(at, out float ground)) return;
            if (Mathf.Abs(ground - camp.position.y) > 2f || ground < ZoneSystem.instance.m_waterLevel + 0.1f) return; // off a ledge, or in the water
            at.y = ground;
            int n = Physics.OverlapSphereNonAlloc(at + Vector3.up * 0.9f, 0.6f, s_near, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (s_near[i].GetComponentInParent<Heightmap>() == null && !s_near[i].transform.IsChildOf(camp)) return; // a tree, a rock or something of yours is there
            var holder = new GameObject(b.Prefab);
            holder.transform.SetParent(root, false);
            holder.transform.position = at;
            holder.transform.rotation = Quaternion.Euler(0f, camp.eulerAngles.y + b.Turn, 0f);
            GameObject look = Blueprint.Look(b.Prefab, holder.transform);
            if (look == null) { UnityEngine.Object.Destroy(holder); return; }
            foreach (Collider c in holder.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
            float low = float.MaxValue;
            foreach (Renderer r in holder.GetComponentsInChildren<Renderer>(false))
                if ((r is MeshRenderer || r is SkinnedMeshRenderer) && r.enabled) low = Mathf.Min(low, r.bounds.min.y);
            if (low < float.MaxValue) holder.transform.position += new Vector3(0f, Mathf.Clamp(ground - 0.03f - low, -1.5f, 1.5f) + b.Up, 0f);
        }
    }
}
