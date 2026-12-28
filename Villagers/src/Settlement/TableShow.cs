using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Villagers
{
    /// <summary>
    /// What's in a dining table, seen on it, laid as TableSetting says. Only for show: nothing here can be bumped, picked up or
    /// saved, each game draws its own, and only for tables near the camera. Cleared while a feast is on the table.
    /// </summary>
    internal class TableShow
    {
        private const float Near = 45f, Far = 55f; // metres from the camera

        private readonly DiningTable m_table;
        private readonly TableSetting m_setting;
        private GameObject m_root; // stands by itself, so the table's own look, damage and highlight leave it alone
        private string[] m_foods, m_drinks;
        private bool m_any;

        public TableShow(DiningTable table)
        {
            m_table = table;
            m_setting = TableSetting.All[Mathf.Clamp(table.m_setting, 0, TableSetting.All.Length - 1)];
        }

        /// <summary>False on a server without a screen.</summary>
        public static bool Draws => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        public void Clear()
        {
            if (m_root) Object.Destroy(m_root);
            m_root = null;
            m_foods = m_drinks = null;
            m_any = false;
        }

        /// <summary>Once a second.</summary>
        public void Tick()
        {
            Camera cam = Utils.GetMainCamera();
            float d = cam != null ? Vector3.Distance(cam.transform.position, m_table.transform.position) : float.MaxValue;
            if (!VillagerConfig.TablesLookSet.Value || d > (m_any ? Far : Near) || Feasts.IsLaidOn(m_table))
            {
                if (m_any) Clear();
                return;
            }
            var foods = new List<TableStock>();
            var drinks = new List<TableStock>();
            foreach (ItemDrop.ItemData it in m_table.Box.GetInventory().GetAllItems())
            {
                bool drink = DiningTable.IsDrink(it);
                if (!drink && !ItemUtil.IsFood(it)) continue;
                string item = ItemUtil.PrefabName(it);
                if (ItemLook.Of(item) == null) continue; // nothing to show for it
                List<TableStock> to = drink ? drinks : foods;
                TableStock there = to.Find(x => x.Item == item);
                if (there == null) to.Add(there = new TableStock { Item = item });
                there.Amount += it.m_stack;
            }
            string[] f = TableSetting.Fill(m_foods, foods, m_setting.Foods.Count), b = TableSetting.Fill(m_drinks, drinks, m_setting.Drinks.Count);
            bool moved = m_root && (m_root.transform.position - m_table.transform.position).sqrMagnitude > 0.0001f;
            if (m_any && !moved && Same(f, m_foods) && Same(b, m_drinks)) return;
            Clear();
            m_foods = f;
            m_drinks = b;
            m_any = true;
            Lay();
        }

        private static bool Same(string[] a, string[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private void Lay()
        {
            Transform t = m_table.transform;
            float top = float.MinValue;
            foreach (MeshRenderer r in m_table.GetComponentsInChildren<MeshRenderer>()) if (r.enabled) top = Mathf.Max(top, r.bounds.max.y);
            if (top == float.MinValue) return;
            m_root = new GameObject("vlg_table_show");
            m_root.transform.SetPositionAndRotation(t.position, t.rotation);
            float up = top - t.position.y;

            for (int i = 0; i < m_setting.Foods.Count; i++)
                if (m_foods[i] != null) Stand(ItemLook.Of(m_foods[i]), m_setting.Foods[i], up, TableSetting.FoodWide, TableSetting.FoodHigh);
            for (int i = 0; i < m_setting.Drinks.Count; i++)
                if (m_drinks[i] != null) Stand(ItemLook.Of(m_drinks[i]), m_setting.Drinks[i], up, TableSetting.DrinkWide, TableSetting.DrinkHigh);
            foreach (TablePlace p in m_setting.Rest)
            {
                if (p.With >= 0 && m_foods[p.With] == null) continue;
                switch (p.Part)
                {
                    case TablePart.Plate: Stand(ItemLook.Plate, p, up, TableSetting.PlateWide, 1f); break;
                    case TablePart.Spoon: Stand(ItemLook.Spoon, p, up, 0.26f, 1f); break;
                    case TablePart.Knife: Stand(ItemLook.Of("KnifeCopper"), p, up, 0.27f, 0.2f); break;
                    case TablePart.Bones: Stand(ItemLook.Of("BoneFragments"), p, up + TableWare.PlateFloor, 0.27f, 0.2f); break;
                }
            }
        }

        private void Stand(ItemLook look, TablePlace p, float up, float wide, float high)
        {
            if (look == null) return;
            float size = Mathf.Min(1f, Mathf.Min(wide / Mathf.Max(0.01f, Mathf.Max(look.Size.x, look.Size.z)), high / Mathf.Max(0.01f, look.Size.y)));
            var go = new GameObject(p.Part.ToString());
            Quaternion turn = Quaternion.Euler(0f, p.Turn, 0f);
            go.transform.SetParent(m_root.transform, false);
            go.transform.localRotation = turn;
            go.transform.localScale = Vector3.one * size;
            go.transform.localPosition = new Vector3(p.X, up + (p.OnPlate ? TableWare.PlateFloor : 0f), p.Z) - turn * (look.Foot * size);
            look.Build(go.transform);
        }
    }

    /// <summary>The meshes of an item as it lies on the ground, without anything that makes it an item.</summary>
    internal class ItemLook
    {
        private class Part { public Mesh Mesh; public Material[] Materials; public Vector3 At, Scale; public Quaternion Turn; }

        private readonly List<Part> m_parts = new List<Part>();
        /// <summary>The middle of its underside, from its own origin.</summary>
        public Vector3 Foot { get; private set; }
        public Vector3 Size { get; private set; }

        private static readonly Dictionary<string, ItemLook> s_looks = new Dictionary<string, ItemLook>();
        private static ItemLook s_plate, s_spoon;

        internal static void ResetWorld() => s_looks.Clear();

        /// <summary>An item's look by its prefab name; null when it has none to show.</summary>
        public static ItemLook Of(string item)
        {
            if (string.IsNullOrEmpty(item)) return null;
            if (s_looks.TryGetValue(item, out ItemLook known)) return known;
            GameObject prefab = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(item) : null;
            if (prefab == null) return null;
            ItemLook look = Read(prefab);
            s_looks[item] = look;
            return look;
        }

        public static ItemLook Plate => s_plate ?? (s_plate = Ware("vlg_plate", TableWare.Plate(), new Color(0.50f, 0.33f, 0.19f)));
        public static ItemLook Spoon => s_spoon ?? (s_spoon = Ware("vlg_spoon", TableWare.Spoon(), new Color(0.60f, 0.43f, 0.26f)));

        private static ItemLook Ware(string name, TableWare w, Color color)
        {
            Material plain = HomeFoods.PlainMaterial(name, color);
            if (plain == null) return null;
            int n = w.Points.Count / 3;
            var verts = new List<Vector3>(n);
            var normals = new List<Vector3>(n);
            var tris = new List<int>(n);
            for (int i = 0; i < n; i++)
            {
                verts.Add(new Vector3(w.Points[i * 3], w.Points[i * 3 + 1], w.Points[i * 3 + 2]));
                normals.Add(new Vector3(w.Normals[i * 3], w.Normals[i * 3 + 1], w.Normals[i * 3 + 2]));
                tris.Add(i);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var look = new ItemLook();
            look.m_parts.Add(new Part { Mesh = mesh, Materials = new[] { plain }, Scale = Vector3.one, Turn = Quaternion.identity });
            look.Measure();
            return look;
        }

        /// <summary>One: only the first of its pieces, such as a single berry of a bunch.</summary>
        internal static ItemLook Read(GameObject prefab, bool one = false)
        {
            var far = new HashSet<Renderer>(); // the simpler models for a distance
            foreach (LODGroup g in prefab.GetComponentsInChildren<LODGroup>(true))
            {
                LOD[] lods = g.GetLODs();
                for (int i = 1; i < lods.Length; i++) foreach (Renderer r in lods[i].renderers) if (r) far.Add(r);
                if (lods.Length > 0) foreach (Renderer r in lods[0].renderers) if (r) far.Remove(r);
            }
            Transform root = prefab.transform;
            Quaternion back = Quaternion.Inverse(root.rotation);
            var look = new ItemLook();
            foreach (MeshRenderer r in prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (!r.enabled || f == null || f.sharedMesh == null || far.Contains(r) || !Shown(r.transform, root)) continue;
                look.m_parts.Add(new Part
                {
                    Mesh = f.sharedMesh, Materials = r.sharedMaterials,
                    At = back * (r.transform.position - root.position), Turn = back * r.transform.rotation, Scale = r.transform.lossyScale
                });
                if (one) break;
            }
            if (look.m_parts.Count == 0) return null;
            look.Measure();
            return look;
        }

        internal static bool Shown(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent) if (!t.gameObject.activeSelf) return false;
            return true;
        }

        private void Measure()
        {
            Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
            foreach (Part p in m_parts)
            {
                Matrix4x4 m = Matrix4x4.TRS(p.At, p.Turn, p.Scale);
                if (p.Mesh.isReadable)
                    foreach (Vector3 v in p.Mesh.vertices) { Vector3 q = m.MultiplyPoint3x4(v); min = Vector3.Min(min, q); max = Vector3.Max(max, q); }
                else
                    for (int i = 0; i < 8; i++)
                    {
                        Bounds b = p.Mesh.bounds;
                        Vector3 q = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                        min = Vector3.Min(min, q);
                        max = Vector3.Max(max, q);
                    }
            }
            Size = max - min;
            Foot = new Vector3((min.x + max.x) / 2f, min.y, (min.z + max.z) / 2f);
        }

        public void Build(Transform parent)
        {
            foreach (Part p in m_parts)
            {
                var go = new GameObject("part");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = p.At;
                go.transform.localRotation = p.Turn;
                go.transform.localScale = p.Scale;
                go.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = p.Materials;
            }
        }
    }
}
