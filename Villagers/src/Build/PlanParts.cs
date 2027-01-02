using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>What this game knows of each kind of piece a building can name: whether villagers may build it, what it takes, its shape.</summary>
    internal static class PlanParts
    {
        internal sealed class Info
        {
            public string Prefab, Name;
            public GameObject Go;
            public Piece Piece;
            /// <summary>Why it's left out of a building, in a word or two; "" when it's built.</summary>
            public string Why = "";
            /// <summary>What it takes, by the items' $names. Empty for a free one.</summary>
            public readonly PlanCost Cost = new PlanCost();
            public readonly Dictionary<string, string> ItemPrefab = new Dictionary<string, string>();
            /// <summary>0 the building, 1 a door, 2 what's put in it.</summary>
            public int Phase;
            /// <summary>Its drawn size, from its own point.</summary>
            public Bounds Box = new Bounds(Vector3.zero, Vector3.one * 0.5f);
            public List<KeyValuePair<Matrix4x4, Bounds>> Shape;
            /// <summary>A slope's four corners, in turn, for drawing it as one; null for anything else.</summary>
            public Vector3[] Slab;
        }

        private static readonly Dictionary<string, Info> s_infos = new Dictionary<string, Info>();
        private static HashSet<string> s_menu;
        private static readonly Dictionary<string, float> s_weight = new Dictionary<string, float>();

        internal static void ResetWorld() { s_infos.Clear(); s_menu = null; s_weight.Clear(); }

        /// <summary>The game's lists are there to read.</summary>
        public static bool Ready => ZNetScene.instance != null && ObjectDB.instance != null && ObjectDB.instance.m_items.Count > 0;

        public static Info Of(string prefab)
        {
            if (s_infos.TryGetValue(prefab, out Info i)) return i;
            i = new Info { Prefab = prefab, Name = prefab };
            if (!Ready) { i.Why = "not loaded yet"; return i; } // not kept
            try { Fill(i); }
            catch (Exception e) { i.Why = "can't be read"; VLog.Once("plan-" + prefab, $"Villagers: couldn't read the piece {prefab}, buildings leave it out: {e.Message}"); }
            return s_infos[prefab] = i;
        }

        private static void Fill(Info i)
        {
            GameObject go = ZNetScene.instance.GetPrefab(i.Prefab);
            if (go == null) { i.Why = "not in this game"; return; }
            i.Go = go;
            i.Piece = go.GetComponent<Piece>();
            Measure(i);
            if (i.Piece == null || go.GetComponent<ZNetView>() == null) { i.Why = "no building piece"; return; }
            i.Name = Loc.Of(i.Piece.m_name);
            if (go.GetComponent<Plant>() != null) { i.Why = "plants"; return; }
            if (go.GetComponent<TerrainOp>() != null || go.GetComponent<TerrainModifier>() != null) { i.Why = "groundwork"; return; }
            if (go.GetComponent<Ship>() != null || go.GetComponent<Vagon>() != null) { i.Why = "ships and carts"; return; }
            if (go.GetComponent<PrivateArea>() != null) { i.Why = "wards"; return; }
            if (go.GetComponent<SettlementBanner>() != null || go.GetComponent<RoleSign>() != null || go.GetComponent<BuildSite>() != null
                || go.GetComponent<AreaMarker>() != null || go.GetComponent<QuestBoard>() != null || go.GetComponent<WorkCamp>() != null) { i.Why = "signs and markers"; return; }
            if (!Menu().Contains(i.Prefab)) { i.Why = "in no build menu"; return; }
            foreach (Piece.Requirement r in i.Piece.m_resources ?? new Piece.Requirement[0])
            {
                if (r == null || r.m_resItem == null || r.m_amount <= 0) continue;
                string shared = r.m_resItem.m_itemData.m_shared.m_name;
                i.Cost.Needs.Add(new KeyValuePair<string, int>(shared, r.m_amount));
                i.ItemPrefab[shared] = r.m_resItem.gameObject.name;
                s_weight[shared] = r.m_resItem.m_itemData.m_shared.m_weight;
            }
            i.Phase = go.GetComponent<Door>() != null ? 1 : Inside(go, i.Piece) ? 2 : 0;
        }

        /// <summary>What's put into a building once it's there.</summary>
        private static bool Inside(GameObject go, Piece p) =>
            p.m_category == Piece.PieceCategory.Furniture || p.m_category == Piece.PieceCategory.Crafting || go.GetComponent<Fireplace>() != null
            || go.GetComponent<Container>() != null || go.GetComponent<ItemStand>() != null || go.GetComponent<ArmorStand>() != null
            || go.GetComponent<Sign>() != null || go.GetComponent<Bed>() != null || go.GetComponent<Chair>() != null;

        /// <summary>Every piece some tool builds.</summary>
        private static HashSet<string> Menu()
        {
            if (s_menu != null) return s_menu;
            var set = new HashSet<string>();
            foreach (GameObject item in ObjectDB.instance.m_items)
            {
                ItemDrop d = item != null ? item.GetComponent<ItemDrop>() : null;
                PieceTable t = d != null ? d.m_itemData.m_shared.m_buildPieces : null;
                if (t == null || t.m_pieces == null) continue;
                foreach (GameObject p in t.m_pieces)
                {
                    Piece piece = p != null ? p.GetComponent<Piece>() : null;
                    if (piece != null && piece.m_enabled) set.Add(p.name);
                }
            }
            return s_menu = set;
        }

        public static float Weight(string shared) => s_weight.TryGetValue(shared, out float w) ? w : 1f;

        // ---------- may this player have it built? ----------

        /// <summary>BuildForMeUnlocks: what of a building has to be known to who orders it.</summary>
        public enum Unlocks { Materials, Hammer, Off }

        public static bool Knows(Player p, Info i)
        {
            if (i.Piece == null) return false;
            switch (VillagerConfig.BuildForMeUnlocks.Value)
            {
                case Unlocks.Off: return true;
                case Unlocks.Hammer: return p.m_knownRecipes != null && p.m_knownRecipes.Contains(i.Piece.m_name);
                default: return i.Cost.Needs.All(n => p.m_knownMaterial != null && p.m_knownMaterial.Contains(n.Key));
            }
        }

        // ---------- shape ----------

        private static GameObject Drawn(GameObject go)
        {
            WearNTear w = go.GetComponent<WearNTear>();
            return w != null && w.m_new != null ? w.m_new : go;
        }

        private static void Measure(Info i)
        {
            var list = new List<KeyValuePair<Matrix4x4, Bounds>>();
            Matrix4x4 to = i.Go.transform.worldToLocalMatrix;
            GameObject drawn = Drawn(i.Go);
            var far = new HashSet<Renderer>(); // the coarser looks for far away
            foreach (LODGroup g in i.Go.GetComponentsInChildren<LODGroup>(true))
            {
                LOD[] l = g.GetLODs();
                for (int k = 1; k < l.Length; k++) foreach (Renderer r in l[k].renderers) if (r != null) far.Add(r);
                if (l.Length > 0) foreach (Renderer r in l[0].renderers) if (r != null) far.Remove(r);
            }
            foreach (MeshFilter mf in drawn.GetComponentsInChildren<MeshFilter>(true))
            {
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || mr == null || far.Contains(mr)) continue;
                list.Add(new KeyValuePair<Matrix4x4, Bounds>(to * mf.transform.localToWorldMatrix, mf.sharedMesh.bounds));
            }
            bool any = false;
            foreach (KeyValuePair<Matrix4x4, Bounds> s in list)
                for (int c = 0; c < 8; c++)
                {
                    Vector3 p = s.Key.MultiplyPoint3x4(Corner(s.Value, c));
                    if (!any) { i.Box = new Bounds(p, Vector3.zero); any = true; } else i.Box.Encapsulate(p);
                }
            // a fire's flames or a chest's every hinge don't need showing: the six biggest parts say what it is
            i.Shape = list.OrderByDescending(s => Size(s)).Take(6).ToList();
            i.Slab = Slope(i.Go);
        }

        /// <summary>A roof piece's snap points are the corners of its slope: four of them, two higher than the others.</summary>
        private static Vector3[] Slope(GameObject go)
        {
            if (go.name.IndexOf("roof", StringComparison.OrdinalIgnoreCase) < 0) return null;
            var at = new List<Vector3>();
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                if (t == go.transform || !t.CompareTag("snappoint")) continue;
                Vector3 p = go.transform.InverseTransformPoint(t.position);
                if (!at.Exists(q => (q - p).sqrMagnitude < 0.01f)) at.Add(p);
            }
            if (at.Count != 4) return null;
            Vector3 mid = (at[0] + at[1] + at[2] + at[3]) / 4f;
            at = at.OrderBy(p => Mathf.Atan2(p.z - mid.z, p.x - mid.x)).ToList();
            return (at[0] + at[2] - at[1] - at[3]).sqrMagnitude < 0.05f && at.Max(p => p.y) - at.Min(p => p.y) > 0.2f ? at.ToArray() : null;
        }

        private static float Size(KeyValuePair<Matrix4x4, Bounds> s)
        {
            Vector3 v = Vector3.Scale(s.Value.size, s.Key.lossyScale);
            return Mathf.Abs(v.x * v.y) + Mathf.Abs(v.y * v.z) + Mathf.Abs(v.x * v.z);
        }

        public static Vector3 Corner(Bounds b, int i) =>
            b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));

        // ---------- a whole building ----------

        public static Vector3 Pos(PlanPart p) => new Vector3(p.X, p.Y, p.Z);
        public static Quaternion Rot(PlanPart p) => new Quaternion(p.Qx, p.Qy, p.Qz, p.Qw);
        public static Vector3 Scale(PlanPart p) => new Vector3(p.Sx, p.Sy, p.Sz);

        /// <summary>How low a piece reaches, and how high, in the building's own space.</summary>
        public static void Reach(PlanPart p, out float low, out float high)
        {
            Bounds b = Of(p.Prefab).Box;
            Quaternion q = Rot(p);
            Vector3 s = Scale(p);
            low = float.MaxValue; high = float.MinValue;
            for (int c = 0; c < 8; c++)
            {
                float y = p.Y + (q * Vector3.Scale(Corner(b, c), s)).y;
                low = Mathf.Min(low, y); high = Mathf.Max(high, y);
            }
        }

        public static List<PlanSpot> Spots(IList<PlanPart> parts)
        {
            var list = new List<PlanSpot>(parts.Count);
            foreach (PlanPart p in parts)
            {
                Reach(p, out float low, out float high);
                list.Add(new PlanSpot { X = p.X, Z = p.Z, Bottom = low, Top = high, Phase = Of(p.Prefab).Phase, Floor = p.Prefab.IndexOf("floor", StringComparison.OrdinalIgnoreCase) >= 0 });
            }
            PlanOrder.Ground(list);
            return list;
        }

        /// <summary>The ground each piece covers once the building stands at origin, turned by yaw.</summary>
        public static List<PlanBox> Boxes(IEnumerable<PlanPart> parts, Vector3 origin, float yaw)
        {
            var list = new List<PlanBox>();
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            foreach (PlanPart p in parts)
            {
                Info i = Of(p.Prefab);
                if (i.Why.Length > 0) continue;
                Quaternion q = turn * Rot(p);
                Vector3 at = origin + turn * Pos(p), s = Scale(p);
                // lying or leaning any way: the level box round it, in the directions it mostly lies in
                Vector3 f = q * Vector3.forward, r = q * Vector3.right;
                Vector3 along = new Vector2(f.x, f.z).sqrMagnitude > new Vector2(r.x, r.z).sqrMagnitude ? f : Quaternion.Euler(0f, -90f, 0f) * new Vector3(r.x, 0f, r.z);
                float a = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
                Quaternion back = Quaternion.Euler(0f, -a, 0f);
                Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 v = back * (q * Vector3.Scale(Corner(i.Box, c), s));
                    lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v);
                }
                Vector3 mid = at + Quaternion.Euler(0f, a, 0f) * ((lo + hi) * 0.5f);
                list.Add(new PlanBox { X = mid.x, Z = mid.z, HalfX = (hi.x - lo.x) / 2f, HalfZ = (hi.z - lo.z) / 2f, Bottom = at.y + lo.y, Top = at.y + hi.y, Yaw = a });
            }
            return list;
        }
    }
}
