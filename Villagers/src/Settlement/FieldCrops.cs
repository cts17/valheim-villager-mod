using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>What stands in a field: how many crops are planted there and how many of those are ripe. Counted when asked, and kept a few seconds.</summary>
    internal static class FieldCrops
    {
        internal struct Count { public int Planted, Ripe; }

        private struct Kept { public Count C; public float Until; }
        private static readonly Dictionary<int, Kept> s_kept = new Dictionary<int, Kept>();
        private const float KeepFor = 5f;

        internal static void ResetWorld() => s_kept.Clear();

        public static Count Of(AreaMarker m)
        {
            if (!m || !m.IsValid || m.m_field == null || !m.m_field.Closed) return default;
            int id = m.GetInstanceID();
            bool had = s_kept.TryGetValue(id, out Kept k);
            // one field a frame: a window that lists many fields shows the last count of the others meanwhile
            if (had && (Time.time < k.Until || s_frame == Time.frameCount)) return k.C;
            s_frame = Time.frameCount;
            var c = new Count();
            Vector3 at = m.transform.position;
            float r = m.Radius + 1f;
            foreach (Plant p in Scan.Of<Plant>(at, r, true))
                if (IsCrop(p.m_grownPrefabs) && m.Covers(p.transform.position)) c.Planted++;
            foreach (Pickable p in Scan.Of<Pickable>(at, r, true))
            {
                if (!p.m_nview || !p.m_nview.IsValid() || p.m_picked) continue;
                PlantInfo i = PlantTable.ByGrown(Utils.GetPrefabName(p.gameObject));
                if (i == null || i.IsTree || !m.Covers(p.transform.position)) continue;
                c.Planted++;
                c.Ripe++;
            }
            s_kept[id] = new Kept { C = c, Until = Time.time + KeepFor };
            return c;
        }

        /// <summary>What stands in the field most, or null. Counted when asked.</summary>
        public static PlantInfo Most(AreaMarker m)
        {
            var count = new Dictionary<PlantInfo, int>();
            void Add(PlantInfo i) { if (i == null || i.IsTree) return; count.TryGetValue(i, out int n); count[i] = n + 1; }
            Vector3 at = m.transform.position;
            float r = m.Radius + 1f;
            foreach (Plant p in Scan.Of<Plant>(at, r, true))
                if (p && m.Covers(p.transform.position)) Add(CropOf(p.m_grownPrefabs));
            foreach (Pickable p in Scan.Of<Pickable>(at, r, true))
                if (p && !p.m_picked && m.Covers(p.transform.position)) Add(PlantTable.ByGrown(Utils.GetPrefabName(p.gameObject)));
            PlantInfo most = null;
            foreach (KeyValuePair<PlantInfo, int> k in count) if (most == null || k.Value > count[most]) most = k.Key;
            return most;
        }

        private static PlantInfo CropOf(GameObject[] grown)
        {
            if (grown == null) return null;
            foreach (GameObject g in grown)
            {
                PlantInfo i = g ? PlantTable.ByGrown(g.name) : null;
                if (i != null) return i;
            }
            return null;
        }

        private static int s_frame = -1;

        private static bool IsCrop(GameObject[] grown)
        {
            PlantInfo i = CropOf(grown);
            return i != null && !i.IsTree;
        }

        /// <summary>The field gates of a settlement, also those switched off or with an open fence, nearest its stone first.</summary>
        public static List<AreaMarker> Fields(SettlementBanner b)
        {
            if (b == null) return new List<AreaMarker>();
            Vector3 at = b.transform.position;
            List<AreaMarker> list = AreaMarker.All.FindAll(m => m && m.IsValid && m.m_kind == AreaMarker.Kind.Field && Vector3.Distance(m.transform.position, at) <= b.Range);
            list.Sort((x, y) => (x.transform.position - at).sqrMagnitude.CompareTo((y.transform.position - at).sqrMagnitude));
            return list;
        }
    }
}
