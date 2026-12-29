using System.Collections.Generic;
using System.Linq;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>The compost itself: a sack of dark soil. Not food, no recipe; it only comes out of a compost bin.</summary>
    internal static class CompostItem
    {
        public const string Prefab = CompostNames.Item, Name = "Compost";

        private static readonly FoodLook s_look = new FoodLook
        {
            Model = "BarleyFlour",
            Dabs = new[] { new Dab(0.3f, 0.5f, 0.68f, 0.81f, 0x3e3222, 0x7c6644), new Dab(0.58f, 0.81f, 0.8f, 1f, 0x1c140c, 0x4a3620) }
        };

        public static void Register()
        {
            GameObject go = HomeFoods.Copy(Prefab, s_look.Model, s_look);
            if (go != null) HomeFoods.Add(go, Name, "Rich black soil from a compost bin. Use it on a field gate for a bigger harvest.", 1, 50, 0.5f, s_look, null, null);
        }

        public static bool Is(string prefab) => prefab == Prefab;
        public static bool Is(ItemDrop.ItemData it) => it != null && Is(ItemUtil.PrefabName(it));

        /// <summary>May go in a bin: what the setting names, and every crop.</summary>
        public static bool MayRot(string prefab) =>
            !string.IsNullOrEmpty(prefab) && !Is(prefab) && (VillagerConfig.CompostSet.Contains(prefab) || PlantTable.Produce.Contains(prefab));
    }

    /// <summary>
    /// A bin where spare crops and scraps turn into compost, for a Farm. It holds a count of things rotting, a count of compost
    /// that's done and the world time the present batch began (CompostRules), so it goes on while nobody is near. Those are
    /// changed only by the game that owns the piece; the others ask it. Not a chest: nobody takes anything from it by mistake.
    /// One bin works for each Farm.
    /// </summary>
    public class CompostBin : MonoBehaviour, Hoverable, Interactable
    {
        public const string PrefabName = "VLG_CompostBin";
        private const string AddRpc = "VLG_BinAdd", TakeRpc = "VLG_BinTake";
        private static readonly int K_Waiting = "vlg_bin_waiting".GetStableHashCode();
        private static readonly int K_Ready = "vlg_bin_ready".GetStableHashCode();
        private static readonly int K_Since = "vlg_bin_since".GetStableHashCode(); // milliseconds of world time

        public static readonly List<CompostBin> All = new List<CompostBin>();

        private ZNetView m_nview;
        private bool m_ghost;
        private float m_heapAt;
        private Transform m_heap;

        internal static void ResetWorld() => All.RemoveAll(b => !b);

        public static bool On => VillagerConfig.Compost.Value;
        internal static int Per => Mathf.Max(1, VillagerConfig.CompostPer.Value);
        internal static double Seconds => Mathf.Max(0.1f, VillagerConfig.CompostMinutes.Value) * 60.0;
        internal static int Holds => Mathf.Max(Per, VillagerConfig.CompostHolds.Value);
        internal static int Covers => Mathf.Max(1, VillagerConfig.CompostCovers.Value);
        internal static double Clock => ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;

        public bool IsValid => m_nview != null && m_nview.IsValid();

        // ---------- the piece ----------

        public static void RegisterPiece()
        {
            List<Blueprint.Part> parts = Blueprint.Parse(Blueprint.FromFile("Compost_bin.blueprint"));
            if (parts.Count == 0 || PrefabManager.Cache.GetPrefab<GameObject>(parts[0].Prefab) == null) { Plugin.Log.LogError("Villagers: no compost bin, the game's wooden floor wasn't found"); return; }
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(PrefabName, parts[0].Prefab);
            try { Blueprint.Build(go, parts, 0, false); }
            catch (System.Exception e) { Plugin.Log.LogWarning("Villagers: the compost bin's sides didn't build: " + e); }
            AddHeap(go);
            go.AddComponent<CompostBin>();
            var config = new PieceConfig
            {
                Name = "Compost bin",
                Description = "Stands in a Farm. Turns spare crops into compost.",
                PieceTable = "Hammer",
                Category = "Misc",
                CraftingStation = CraftingStations.Workbench,
                Requirements = new[] { new RequirementConfig { Item = "Wood", Amount = 10, Recover = true } }
            };
            PieceKit.RenderIcon(go);
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, config));
        }

        /// <summary>The soil inside, drawn higher the fuller it is.</summary>
        private static void AddHeap(GameObject go)
        {
            Material soil = HomeFoods.PlainMaterial("vlg_compost_heap", new Color(0.16f, 0.11f, 0.07f));
            if (soil == null) return;
            var heap = new GameObject("heap") { layer = go.layer };
            heap.transform.SetParent(go.transform, false);
            heap.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            heap.transform.localScale = new Vector3(1f, 0.6f, 1f); // as the hammer's picture shows it
            heap.AddComponent<MeshFilter>().sharedMesh = HeapMesh();
            heap.AddComponent<MeshRenderer>().sharedMaterial = soil;
        }

        /// <summary>A lumpy mound as wide as the bin's inside, 1 m high at full size, in flat faces like the game's own models.</summary>
        private static Mesh HeapMesh()
        {
            const int n = 8;
            const float half = 0.47f;
            var at = new Vector3[n + 1, n + 1];
            for (int x = 0; x <= n; x++)
                for (int z = 0; z <= n; z++)
                {
                    float u = x * 2f / n - 1f, v = z * 2f / n - 1f;
                    float lump = Mathf.Abs(Mathf.Sin(x * 12.99f + z * 78.23f)) * 0.16f;
                    at[x, z] = new Vector3(u * half, 0.55f + 0.29f * (1f - Mathf.Max(u * u, v * v)) + lump, v * half);
                }
            var verts = new List<Vector3>();
            for (int x = 0; x < n; x++)
                for (int z = 0; z < n; z++)
                    verts.AddRange(new[] { at[x, z], at[x, z + 1], at[x + 1, z + 1], at[x, z], at[x + 1, z + 1], at[x + 1, z] });
            var mesh = new Mesh { name = "vlg_compost_heap" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(Enumerable.Range(0, verts.Count).ToList(), 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_ghost = m_nview == null || m_nview.GetZDO() == null;
            m_heap = transform.Find("heap");
            if (m_ghost) return;
            All.Add(this);
            m_nview.Register<int>(AddRpc, RPC_Add);
            m_nview.Register(TakeRpc, RPC_Take);
            WearNTear wear = GetComponent<WearNTear>();
            if (wear != null) wear.m_onDestroyed = (System.Action)System.Delegate.Combine(wear.m_onDestroyed, (System.Action)(() => { if (IsValid && m_nview.IsOwner()) Drop(Now.Ready); }));
        }

        private void OnDestroy() => All.Remove(this);

        private void Update()
        {
            if (m_ghost || m_heap == null || Time.time < m_heapAt) return;
            m_heapAt = Time.time + 2f;
            CompostRules.Bin b = Now;
            float full = Mathf.Clamp01((b.Waiting + b.Ready * Per) / (float)Holds);
            m_heap.gameObject.SetActive(full > 0f);
            m_heap.localScale = new Vector3(1f, Mathf.Lerp(0.12f, 0.75f, full), 1f);
        }

        // ---------- what's in it ----------

        private CompostRules.Bin Saved
        {
            get
            {
                ZDO z = m_nview.GetZDO();
                return new CompostRules.Bin { Waiting = z.GetInt(K_Waiting, 0), Ready = z.GetInt(K_Ready, 0), Since = z.GetLong(K_Since, 0L) / 1000.0 };
            }
        }

        /// <summary>The bin at this moment.</summary>
        internal CompostRules.Bin Now => IsValid ? CompostRules.At(Saved, Clock, Per, Seconds) : default;

        private void Save(CompostRules.Bin b)
        {
            ZDO z = m_nview.GetZDO();
            z.Set(K_Waiting, b.Waiting);
            z.Set(K_Ready, b.Ready);
            z.Set(K_Since, (long)(b.Since * 1000.0));
            m_heapAt = 0f;
        }

        /// <summary>Puts n things in. The caller has already taken them from a pack; all of them go in, even past what it holds.</summary>
        internal void RequestAdd(int n) { if (IsValid && n > 0) { Owned(); m_nview.InvokeRPC(ZNetView.Everybody, AddRpc, n); } }

        /// <summary>The finished compost falls out in front, for whoever is there to pick up.</summary>
        internal void RequestTake() { if (IsValid) { Owned(); m_nview.InvokeRPC(ZNetView.Everybody, TakeRpc); } }

        /// <summary>Nobody runs it: this game does, or the request would reach no one.</summary>
        private void Owned() { if (!m_nview.HasOwner()) m_nview.ClaimOwnership(); }

        private void RPC_Add(long sender, int n)
        {
            if (!IsValid || !m_nview.IsOwner() || n <= 0) return;
            Save(CompostRules.Add(Saved, n, Clock, Per, Seconds));
        }

        private void RPC_Take(long sender)
        {
            if (!IsValid || !m_nview.IsOwner()) return;
            CompostRules.Bin b = Now;
            if (b.Ready <= 0) return;
            int n = b.Ready;
            b.Ready = 0;
            Save(b);
            Drop(n);
        }

        private void Drop(int n) => ItemUtil.AddOrDrop(null, CompostItem.Prefab, n, transform.position - transform.forward * 0.9f);

        // ---------- which Farm it's for ----------

        /// <summary>The Farm it stands in, or null.</summary>
        internal RoleSign Farm
        {
            get
            {
                RoleSign s = RoleSign.Owning(transform.position);
                return s != null && s.CurrentRole == RoleSign.Role.Farm ? s : null;
            }
        }

        /// <summary>The bin that works for this Farm: the one with the lowest number, the same on every game. Null without one.</summary>
        internal static CompostBin Of(RoleSign farm)
        {
            CompostBin best = null;
            if (farm == null) return null;
            foreach (CompostBin b in All)
            {
                if (!b || !b.IsValid || b.Farm != farm) continue;
                if (best == null || Before(b.m_nview.GetZDO().m_uid, best.m_nview.GetZDO().m_uid)) best = b;
            }
            return best;
        }

        private static bool Before(ZDOID a, ZDOID b) => a.UserID != b.UserID ? a.UserID < b.UserID : a.ID < b.ID;

        /// <summary>Why nothing may be put in, or "".</summary>
        internal string Trouble
        {
            get
            {
                if (!On) return "Compost is off";
                RoleSign farm = Farm;
                return farm == null ? "Needs a Farm" : Of(farm) != this ? "This Farm already has a bin" : "";
            }
        }

        // ---------- players ----------

        public string GetHoverName() => "Compost bin";
        public float GetHoverOffset() => 0f;

        public string GetHoverText()
        {
            if (!IsValid) return "";
            CompostRules.Bin b = Now;
            var sb = new System.Text.StringBuilder($"Compost bin\n<color={KitLook.HexSoft}>{Says(b)}</color>");
            string bad = Trouble;
            if (bad.Length > 0) sb.Append($"\n<color={KitLook.HexNeeds}>{bad}</color>");
            if (b.Ready > 0) sb.Append($"\n[<color=yellow><b>$KEY_Use</b></color>] Take {b.Ready}");
            if (bad.Length == 0) sb.Append("\n[<color=yellow><b>1-8</b></color>] Add crops");
            return Localization.instance.Localize(sb.ToString());
        }

        /// <summary>"35/50 rotting, next in 3 min".</summary>
        internal static string Says(CompostRules.Bin b)
        {
            double left = CompostRules.Left(b, Clock, Per, Seconds);
            return $"{b.Waiting}/{Holds} rotting" + (left >= 0 ? $", next in {Mathf.CeilToInt((float)left / 60f)} min" : b.Waiting > 0 ? $", needs {Per - b.Waiting} more" : "");
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid) return false;
            if (!PrivateArea.CheckAccess(transform.position)) return true;
            if (Now.Ready > 0) RequestTake();
            else user.Message(MessageHud.MessageType.Center, "No compost yet");
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            if (!IsValid || item == null) return false;
            if (!PrivateArea.CheckAccess(transform.position)) return true;
            string bad = Trouble;
            int n = Mathf.Min(item.m_stack, CompostRules.Room(Now.Waiting, Holds));
            if (bad.Length == 0 && !CompostItem.MayRot(ItemUtil.PrefabName(item))) bad = "That won't rot";
            else if (bad.Length == 0 && n <= 0) bad = "The bin is full";
            if (bad.Length > 0) { user.Message(MessageHud.MessageType.Center, bad); return true; }
            string name = Loc.Of(item.m_shared.m_name);
            if (!user.GetInventory().RemoveItem(item, n)) return true;
            RequestAdd(n);
            user.Message(MessageHud.MessageType.Center, $"Added {n} {name}");
            return true;
        }
    }
}
