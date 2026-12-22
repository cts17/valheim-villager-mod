using System.Collections.Generic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Eir's staffs: carried in a Healer's pack, each lets it pour its meads from further off. They aren't weapons and
    /// aren't worn: the healer keeps its weapon and shield, and lifts the staff for a moment when it pours from afar.
    /// </summary>
    internal static class EirStaffs
    {
        public const string RaiseRpc = "VLG_EirStaff";
        private const float ByHand = 8f;      // without a staff
        private const float SeenFrom = 80f;

        private class Kind
        {
            public string Prefab, Name, Text, Station;
            public float Reach;
            public RequirementConfig[] Needs;
            public Mesh Mesh;
            public Material Look;
        }

        private static readonly Kind[] s_kinds =
        {
            new Kind
            {
                Prefab = "vlg_staff_root", Name = "Eir's root", Reach = 16f, Station = CraftingStations.Forge,
                Text = "Swamp roots that closed round something living. A Healer who carries it pours meads from up to 16 m away.",
                Needs = new[] { new RequirementConfig("ElderBark", 10), new RequirementConfig("Iron", 8), new RequirementConfig("Guck", 5), new RequirementConfig("Bloodbag", 4) }
            },
            new Kind
            {
                Prefab = "vlg_staff_sheaf", Name = "Eir's sheaf", Reach = 24f, Station = CraftingStations.Forge,
                Text = "The last sheaf of the harvest, tied for the goddess of healing. A Healer who carries it pours meads from up to 24 m away.",
                Needs = new[] { new RequirementConfig("FineWood", 10), new RequirementConfig("BlackMetal", 8), new RequirementConfig("LinenThread", 10), new RequirementConfig("Cloudberry", 10) }
            },
            new Kind
            {
                Prefab = "vlg_staff_ember", Name = "Eir's ember", Reach = 32f, Station = CraftingStations.BlackForge,
                Text = "It burned with the rest of the Ashlands, and is warm still. A Healer who carries it pours meads from up to 32 m away.",
                Needs = new[] { new RequirementConfig("Blackwood", 10), new RequirementConfig("FlametalNew", 8), new RequirementConfig("CharredBone", 6), new RequirementConfig("GemstoneRed", 1) }
            }
        };

        // ---------- the items ----------

        public static void Register()
        {
            for (int tier = 1; tier <= s_kinds.Length; tier++)
            {
                Kind k = s_kinds[tier - 1];
                StaffShape shape = StaffShape.Make(tier);
                k.Mesh = new Mesh { name = k.Prefab };
                k.Mesh.SetVertices(shape.Verts);
                k.Mesh.SetNormals(shape.Normals);
                k.Mesh.SetUVs(0, shape.Uvs);
                k.Mesh.SetTriangles(shape.Tris, 0);
                k.Mesh.RecalculateBounds();
                k.Look = PaintedMaterial.Make(k.Prefab, StaffShape.TexSize, shape.Pixels(), shape.Glow());

                const int size = 128;
                Texture2D tex = PaintedMaterial.Texture(k.Prefab + "_icon", size, shape.Picture(size, 0.78f), FilterMode.Bilinear);
                Sprite icon = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);

                // a plain material to start from: it lies on the ground, floats, and is saved and sent like the game's own
                GameObject go = PrefabManager.Instance.CreateClonedPrefab(k.Prefab, "ElderBark");
                if (go == null) { VLog.Once(k.Prefab, $"Couldn't make {k.Name}: the game's ancient bark wasn't found"); continue; }
                Dress(go, k, shape.Height);
                ItemDrop.ItemData.SharedData sh = go.GetComponent<ItemDrop>().m_itemData.m_shared;
                sh.m_itemType = ItemDrop.ItemData.ItemType.Misc;
                sh.m_maxQuality = 1;
                sh.m_value = 0;
                sh.m_teleportable = true;
                ItemManager.Instance.AddItem(new CustomItem(go, true, new ItemConfig
                {
                    Name = k.Name, Description = k.Text, Amount = 1, StackSize = 1, Weight = 3f, Icon = icon,
                    CraftingStation = k.Station, MinStationLevel = 1, Requirements = k.Needs
                }));
            }
        }

        /// <summary>Our shape in place of the item's own, lying on its side with its middle at the item's.</summary>
        private static void Dress(GameObject go, Kind k, float height)
        {
            MeshRenderer own = go.GetComponentInChildren<MeshRenderer>(true);
            Material look = k.Look != null ? k.Look : own != null ? own.sharedMaterial : null; // a server without a screen may have no look to copy
            foreach (LODGroup g in go.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(g);
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true)) Object.DestroyImmediate(r);
            foreach (MeshFilter f in go.GetComponentsInChildren<MeshFilter>(true)) Object.DestroyImmediate(f);
            var body = new GameObject("model") { layer = go.layer };
            body.transform.SetParent(go.transform, false);
            body.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            body.transform.localPosition = new Vector3(-height * 0.5f, 0f, 0f);
            body.AddComponent<MeshFilter>().sharedMesh = k.Mesh;
            body.AddComponent<MeshRenderer>().sharedMaterial = look;
            CapsuleCollider hit = body.AddComponent<CapsuleCollider>();
            hit.direction = 1;
            hit.height = height;
            hit.radius = 0.06f;
            hit.center = new Vector3(0f, height * 0.5f, 0f);
        }

        // ---------- in a healer's pack ----------

        /// <summary>1 to 3 for one of these staffs, 0 for anything else.</summary>
        public static int TierOf(ItemDrop.ItemData it)
        {
            if (it == null) return 0;
            for (int i = 0; i < s_kinds.Length; i++) if (it.m_shared.m_name == s_kinds[i].Name) return i + 1;
            return 0;
        }

        private static int Best(Villager v)
        {
            int best = 0;
            if (v == null || !v.PackReady) return best;
            List<ItemDrop.ItemData> items = v.Pack.GetAllItems();
            for (int i = 0; i < items.Count; i++) best = Mathf.Max(best, TierOf(items[i]));
            return best;
        }

        /// <summary>How far off a healer can pour a mead into a friend it can see.</summary>
        public static float Reach(Villager v)
        {
            int tier = Best(v);
            return tier > 0 ? s_kinds[tier - 1].Reach : ByHand;
        }

        // ---------- lifted, to pour ----------

        /// <summary>The healer pours from this far: from beyond its own reach, everyone sees it lift the staff.</summary>
        public static void Raise(Villager v, float distance)
        {
            if (distance <= ByHand) return;
            int tier = Best(v);
            if (tier > 0) v.m_nview.InvokeRPC(ZNetView.Everybody, RaiseRpc, tier);
        }

        internal static void RPC_Raise(Villager v, int tier)
        {
            Player me = Player.m_localPlayer;
            if (me == null || v == null || !v.IsValid || v.IsDown || tier < 1 || tier > s_kinds.Length) return;
            if (Vector3.Distance(me.transform.position, v.transform.position) > SeenFrom) return;
            Kind k = s_kinds[tier - 1];
            if (k.Mesh == null || k.Look == null) return;
            StaffInHand held = v.GetComponentInChildren<StaffInHand>();
            if (held == null)
            {
                LyreArm arm = LyreArm.Of(v, "Right");
                if (arm == null) return;
                var go = new GameObject("vlg_staff") { layer = v.gameObject.layer };
                go.transform.SetParent(v.transform, false);
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>().enabled = false;
                held = go.AddComponent<StaffInHand>();
                held.Holder = v;
                held.Arm = arm;
            }
            held.GetComponent<MeshFilter>().sharedMesh = k.Mesh;
            held.GetComponent<MeshRenderer>().sharedMaterial = k.Look;
            held.Until = Time.time + 1.8f;
        }
    }

    /// <summary>On the lifted staff: every frame, after the body's animation, holds it up in the right hand, then puts it away.</summary>
    internal class StaffInHand : MonoBehaviour
    {
        private const float EaseSeconds = 0.3f;

        public Villager Holder;
        public LyreArm Arm;
        public float Until;
        private float m_weight;
        private MeshRenderer m_drawn;
        private GameObject m_hidden; // what the hand held, out of sight meanwhile

        private void Awake() => m_drawn = GetComponent<MeshRenderer>();

        private void LateUpdate()
        {
            bool wanted = Holder && Arm.Ok && !Holder.IsDown && Time.time < Until;
            m_weight = Mathf.MoveTowards(m_weight, wanted ? 1f : 0f, Time.deltaTime / EaseSeconds);
            if (!Holder || !Arm.Ok || (!wanted && m_weight <= 0f)) { Destroy(gameObject); return; }

            Transform body = Holder.transform;
            float w = Mathf.SmoothStep(0f, 1f, m_weight);
            Vector3 up = (body.up + body.forward * 0.18f).normalized;
            Vector3 wrist = Arm.Shoulder + (body.forward * 0.62f + body.up * 0.22f + body.right * 0.12f) * Arm.Length;
            Arm.Reach(wrist, body.right * 0.6f - body.up, body.forward, up, w); // a fist round an upright pole
            transform.rotation = Quaternion.LookRotation(Vector3.Cross(body.right, up), up);
            transform.position = Arm.Palm - transform.up * StaffShape.GripY;

            bool show = m_weight > 0.4f;
            m_drawn.enabled = show;
            HideHeld(show);
        }

        private void HideHeld(bool hide)
        {
            if (!hide) { ShowAgain(); return; }
            VisEquipment vis = Holder.m_humanoid != null ? Holder.m_humanoid.m_visEquipment : null;
            GameObject held = vis != null ? vis.m_rightItemInstance : null;
            if (held == m_hidden) return;
            ShowAgain();
            if (held == null || !held.activeSelf) return;
            held.SetActive(false);
            m_hidden = held;
        }

        private void ShowAgain()
        {
            if (m_hidden) m_hidden.SetActive(true);
            m_hidden = null;
        }

        private void OnDestroy() => ShowAgain();
    }
}
