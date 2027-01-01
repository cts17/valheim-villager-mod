using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>Levels and paints the ground the way the hoe does it, so it's saved with the world like any hoeing.</summary>
    internal static class Ground
    {
        private static void Op(Vector3 at, Action<TerrainOp.Settings> set)
        {
            var go = new GameObject("npcv_ground");
            go.SetActive(false); // it works as soon as it wakes up: first everything has to be set
            go.transform.position = at;
            TerrainOp op = go.AddComponent<TerrainOp>();
            op.m_settings = new TerrainOp.Settings { m_level = false, m_raise = false, m_smooth = false, m_paintCleared = false };
            set(op.m_settings);
            op.m_onPlacedEffect = new EffectList();
            go.SetActive(true);
            if (go) UnityEngine.Object.Destroy(go, 0.1f);
        }

        public static void Flat(Vector3 at, float y, float radius) => Level(at, y, radius);

        private static void Level(Vector3 at, float y, float radius) =>
            Op(new Vector3(at.x, y, at.z), s => { s.m_level = true; s.m_levelRadius = radius; });

        /// <summary>
        /// One flat circle at the height most of it already has, and two rings of steps from there to the land around it. done
        /// gets the height; it isn't called when keepOn said no halfway (then it's done again from the start, which does no harm).
        /// </summary>
        public static IEnumerator Flatten(Vector3 centre, float radius, Func<bool> keepOn, Action<float> done)
        {
            var heights = new List<float>();
            foreach (float r in new[] { 0f, radius / 3f, radius * 2f / 3f, radius })
                foreach (P3 p in VillageRules.Ring(r, r == 0f ? 1 : 12, 0))
                    if (World.Ground(centre + new Vector3(p.X, 0f, p.Z), out float h)) heights.Add(h);
            if (heights.Count == 0) yield break;
            heights.Sort();
            float y = Mathf.Max(heights[heights.Count / 2], World.Water + 1f);

            // the land round it, before anything is changed
            List<P3> way = VillageRules.Ring(1f, Mathf.CeilToInt(radius * 2f * Mathf.PI / 3.5f), 0);
            var land = new float[way.Count];
            for (int i = 0; i < way.Count; i++)
                land[i] = World.Ground(centre + new Vector3(way[i].X, 0f, way[i].Z) * (radius + 9f), out float h) ? h : y;

            foreach (KeyValuePair<float, float> ring in new[] { new KeyValuePair<float, float>(6f, 0.67f), new KeyValuePair<float, float>(2f, 0.33f) })
                for (int i = 0; i < way.Count; i++)
                {
                    float to = Mathf.Lerp(y, land[i], ring.Value);
                    if (Mathf.Abs(land[i] - y) > 0.3f) Level(centre + new Vector3(way[i].X, 0f, way[i].Z) * (radius + ring.Key), to, 3f);
                    if (i % 4 != 3) continue;
                    yield return null;
                    if (!keepOn()) yield break;
                }
            Level(centre, y, radius);
            yield return new WaitForSeconds(1.5f);
            if (keepOn()) done(y);
        }

        /// <summary>One dab with the brush.</summary>
        public static void Brush(Vector3 at, float radius, TerrainModifier.PaintType kind) => Op(at, s => { s.m_paintCleared = true; s.m_paintType = kind; s.m_paintRadius = radius; });

        /// <summary>Level ground under one building outside, with one step to the land round it.</summary>
        public static void Under(Vector3 at, float y, float radius)
        {
            foreach (P3 p in VillageRules.Ring(radius + 1.5f, Mathf.CeilToInt(radius * 3f), 0))
            {
                Vector3 v = at + new Vector3(p.X, 0f, p.Z);
                if (World.Ground(v, out float h) && Mathf.Abs(h - y) > 0.3f) Level(v, (h + y) / 2f, 1.5f);
            }
            Level(at, y, radius);
        }

        /// <summary>Bare ground, a field or paving under a building; keeps the grass from growing through its floor.</summary>
        public static void Paint(Vector3 at, float reach, string kind)
        {
            if (kind.Length == 0) kind = reach > 12f ? "none" : "dirt"; // not under a whole wall round the village
            if (kind == "none") return;
            Op(at, s =>
            {
                s.m_paintCleared = true;
                s.m_paintType = kind == "cultivated" ? TerrainModifier.PaintType.Cultivate : kind == "paved" ? TerrainModifier.PaintType.Paved : TerrainModifier.PaintType.Dirt;
                s.m_paintRadius = Mathf.Max(1f, kind == "cultivated" ? reach * 0.85f : reach + 0.5f);
            });
        }
    }

    public sealed partial class VillageMarker
    {
        private bool m_levelling;

        private void GroundSecond(VillageDef d)
        {
            if (m_state.Ground || m_levelling || !m_settled) return;
            m_levelling = true;
            StartCoroutine(Flat(d));
        }

        private IEnumerator Flat(VillageDef d)
        {
            // a try can't hold a yield: whatever happens in there, the flag goes down again
            void Done(float y)
            {
                if (!Mine || State == null) return;
                m_state.Ground = true;
                m_state.GroundY = y;
                Save();
            }
            IEnumerator work = Ground.Flatten(Centre, d.Radius, () => Mine, Done);
            while (true)
            {
                bool more;
                try { more = work.MoveNext(); }
                catch (Exception e)
                {
                    Plugin.Log.LogError($"Levelling the ground failed; the village is built on it as it is: {e}");
                    Done(World.Ground(Centre, out float y) ? y : Centre.y);
                    break;
                }
                if (!more) break;
                yield return work.Current;
            }
            yield return new WaitForSeconds(5f);
            m_levelling = false;
        }
    }
}
