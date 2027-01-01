using System.Collections.Generic;
using System.Linq;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A marker post you build inside a settlement to give a job an area: a forest marker for the woodcutter to cut and
    /// replant trees, and markers for fishing, hunting, mining and pens. E opens its window (AreaWindow), and a seed used on a
    /// forest marker chooses what grows there.
    /// Fields are made with the field gate (m_fenced): the game's fence gate, whose field is the ground fenced in
    /// behind it (FenceField) instead of a circle; the sign on it is on the outside (GateSign). It opens like any gate; Shift+E opens its window.
    /// </summary>
    public class AreaMarker : MonoBehaviour, Hoverable, Interactable
    {
        public enum Kind { Field = 0, Forest = 1, Fishing = 2, Pen = 5 }

        public const string ForestPrefab = "VLG_ForestMarker";
        public const string FishingPrefab = "VLG_FishingMarker";
        public const string GatePrefab = "VLG_FieldGate";
        public const string PenGatePrefab = "VLG_PenGate";
        private static readonly int K_Seed = "vlg_seed".GetStableHashCode();
        private static readonly int K_Radius = "vlg_radius".GetStableHashCode(); // this marker's own size, 0 = the config's
        private static readonly int K_Paused = "vlg_paused".GetStableHashCode(); // workers leave it alone

        public static readonly List<AreaMarker> All = new List<AreaMarker>();

        public Kind m_kind;
        public CircleProjector m_ring;
        public bool m_fenced;           // a field gate
        public float m_gateHalf = 1f;   // half the gate's width, measured when it's made
        internal FenceField m_field;
        private ZNetView m_nview;
        private bool m_ghost;

        public float Radius
        {
            get
            {
                if (m_fenced) return m_field != null ? m_field.Reach : 2f; // reaches the far side of the field
                if (IsValid) { float own = m_nview.GetZDO().GetFloat(K_Radius, 0f); if (own > 0f) return own; }
                switch (m_kind)
                {
                    case Kind.Forest: return VillagerConfig.ForestRadius.Value;
                    default: return VillagerConfig.FishMarkerRadius.Value;
                }
            }
        }

        internal bool Plants => m_kind == Kind.Field || m_kind == Kind.Forest;

        /// <summary>
        /// How far from the banner a marker of this kind counts. Fields and forests stand inside the settlement;
        /// fishing markers within FishRange of the banner.
        /// </summary>
        public static float RangeFor(Kind kind, float settlementRadius)
        {
            switch (kind)
            {
                case Kind.Fishing: return Mathf.Max(settlementRadius, VillagerConfig.FishRange.Value);
                default: return settlementRadius;
            }
        }

        /// <summary>Markers of this kind that count for the settlement at center (see RangeFor).</summary>
        public static List<AreaMarker> For(Kind kind, Vector3 center, float settlementRadius) => In(kind, center, RangeFor(kind, settlementRadius));
        public bool IsValid => m_nview != null && m_nview.IsValid();

        // ---------- set from the settlement panel's Zones tab ----------

        public ZDOID Id => IsValid ? m_nview.GetZDO().m_uid : ZDOID.None;
        public bool Paused => IsValid && m_nview.GetZDO().GetBool(K_Paused, false);
        public bool HasOwnRadius => IsValid && m_nview.GetZDO().GetFloat(K_Radius, 0f) > 0f;

        private void Own() { if (!m_nview.IsOwner()) m_nview.ClaimOwnership(); }

        // ---------- compost (fields) ----------

        private static readonly int K_Compost = "vlg_compost_left".GetStableHashCode();  // picked crops the compost here still lasts
        private static readonly int K_UseCompost = "vlg_compost_use".GetStableHashCode(); // farmers spread compost here
        private const string CompostRpc = "VLG_FieldCompost";
        public const int MostCompost = 5000;

        private bool IsField => m_fenced && m_kind == Kind.Field;
        public bool UsesCompost => IsValid && IsField && m_nview.GetZDO().GetBool(K_UseCompost, false);
        public void SetUsesCompost(bool on) { if (!IsValid || !IsField) return; Own(); m_nview.GetZDO().Set(K_UseCompost, on); }

        /// <summary>How many more picked crops the compost on this gate lasts.</summary>
        public int CompostLeft => IsValid && IsField ? m_nview.GetZDO().GetInt(K_Compost, 0) : 0;

        /// <summary>The same for the whole field, which may have more gates than this one.</summary>
        internal int FieldCompost
        {
            get
            {
                int n = 0;
                foreach (AreaMarker m in FieldGates()) n += m.CompostLeft;
                return n;
            }
        }

        internal bool FieldUsesCompost => FieldGates().Exists(m => m.UsesCompost);
        internal void SetFieldUsesCompost(bool on) { foreach (AreaMarker m in FieldGates()) m.SetUsesCompost(on); }

        /// <summary>Every gate of this gate's field, in the same order whichever is asked.</summary>
        internal List<AreaMarker> FieldGates()
        {
            if (!IsField || m_field == null || !m_field.Closed) return new List<AreaMarker> { this };
            Vector3 mid = m_field.Middle();
            return All.FindAll(m => m && (m == this || (m.IsValid && m.IsField && m.Covers(mid))));
        }

        /// <summary>Compost spread (more) or used up by a picked crop (less), written by whichever game owns the gate.</summary>
        internal void RequestCompost(int by)
        {
            if (!IsValid || !IsField || by == 0) return;
            if (!m_nview.HasOwner()) m_nview.ClaimOwnership();
            m_nview.InvokeRPC(ZNetView.Everybody, CompostRpc, by);
        }

        private void RPC_Compost(long sender, int by)
        {
            if (!IsValid || !m_nview.IsOwner()) return;
            m_nview.GetZDO().Set(K_Compost, Mathf.Clamp(CompostLeft + by, 0, MostCompost));
        }

        public void SetPaused(bool paused) { if (!IsValid) return; Own(); m_nview.GetZDO().Set(K_Paused, paused); }

        /// <summary>0 goes back to the config's size for this kind.</summary>
        public void SetRadius(float r)
        {
            if (!IsValid || m_fenced) return; // a field gate's field is its fence
            Own();
            m_nview.GetZDO().Set(K_Radius, r <= 0f ? 0f : Mathf.Clamp(r, SmallestRadius, LargestRadius));
            if (m_ring != null) m_ring.m_radius = Radius;
        }

        /// <summary>Moves the post (on the ground there) for everyone: the save data first, then this game's copy.</summary>
        public void MoveTo(Vector3 pos)
        {
            if (!IsValid || m_fenced) return; // a gate stays in its fence
            Own();
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(pos, out float h)) pos.y = h;
            else pos.y = transform.position.y;
            m_nview.GetZDO().SetPosition(pos);
            transform.position = pos;
        }

        private float m_posCheck;

        /// <summary>Another game moved it: follow the save data (pieces don't sync their place by themselves).</summary>
        private void FollowSavedPlace()
        {
            if (Time.time < m_posCheck) return;
            m_posCheck = Time.time + 1f;
            if (!IsValid || m_nview.IsOwner()) return;
            Vector3 saved = m_nview.GetZDO().GetPosition();
            if ((saved - transform.position).sqrMagnitude > 0.04f) transform.position = saved;
        }

        /// <summary>The seed chosen for this area, or "" to let the worker choose.</summary>
        public string Seed => IsValid ? m_nview.GetZDO().GetString(K_Seed, "") : "";

        // ---------- registration ----------

        public static void RegisterPieces()
        {
            Register(ForestPrefab, Kind.Forest, "Forest marker",
                "Woodcutters fell, replant inside it.");
            Register(FishingPrefab, Kind.Fishing, "Fishing marker",
                "Put it on a shore. Fishers use only marked shores.");
            RegisterGate(GatePrefab, Kind.Field, "Field gate", "A gate for a fenced field. The side with the sign goes on the outside. Use a seed on it to choose the crop.");
            // pens for the herder
            RegisterGate(PenGatePrefab, Kind.Pen, "Pen gate", "A gate for a fenced pen. The side with the sign goes on the outside. Herders tend the animals inside.");
        }

        /// <summary>The field gate and the pen gate: the game's fence gate with a marker on it.</summary>
        private static void RegisterGate(string prefabName, Kind kind, string name, string description)
        {
            // the fence gate (it fits a fence), or the big wooden gate in a game without one.
            string from = PrefabManager.Cache.GetPrefab<GameObject>("wood_fence_gate") != null ? "wood_fence_gate" : "wood_gate";
            if (PrefabManager.Cache.GetPrefab<GameObject>(from) == null) { Plugin.Log.LogWarning($"Villagers: no wood_gate in this game, so no {name.ToLower()}"); return; }
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(prefabName, from);
            AreaMarker marker = go.AddComponent<AreaMarker>();
            marker.m_kind = kind;
            marker.m_fenced = true;
            if (PieceKit.MeshBounds(go.transform, go, out Bounds b)) marker.m_gateHalf = Mathf.Max(0.5f, b.extents.x);
            GateSign.AddTo(go);
            var config = new PieceConfig
            {
                Name = name,
                Description = description,
                PieceTable = "Hammer",
                Category = "Misc",
                CraftingStation = CraftingStations.Workbench,
                Requirements = new[] { new RequirementConfig { Item = "Wood", Amount = 4, Recover = true } }
            };
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, config));
        }

        private static void Register(string prefabName, Kind kind, string name, string description)
        {
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(prefabName, "wood_pole2")
                         ?? PrefabManager.Instance.CreateClonedPrefab(prefabName, "wood_pole");
            if (go == null)
            {
                Plugin.Log.LogWarning($"Couldn't make the {name}: no wooden pole to copy");
                return;
            }
            AreaMarker marker = go.AddComponent<AreaMarker>();
            marker.m_kind = kind;

            GameObject ward = PrefabManager.Cache.GetPrefab<GameObject>("guard_stone");
            PrivateArea area = ward ? ward.GetComponent<PrivateArea>() : null;
            if (area != null && area.m_areaMarker != null)
            {
                GameObject ring = Instantiate(area.m_areaMarker.gameObject, go.transform);
                ring.transform.localPosition = Vector3.zero;
                marker.m_ring = ring.GetComponent<CircleProjector>();
            }

            var config = new PieceConfig
            {
                Name = name,
                Description = description,
                PieceTable = "Hammer",
                Category = "Misc",
                Requirements = new[] { new RequirementConfig { Item = "Wood", Amount = 2, Recover = true } }
            };
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, config));
        }

        // ---------- lifecycle ----------

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_ghost = m_nview == null || m_nview.GetZDO() == null;
            if (m_ring != null)
            {
                m_ring.m_radius = Radius;
                m_ring.gameObject.SetActive(m_ghost);
            }
            if (!m_ghost) All.Add(this);
            if (m_fenced && !m_ghost) m_field = new FenceField(this);
            if (IsField && !m_ghost) m_nview.Register<int>(CompostRpc, RPC_Compost);
        }

        private void OnDestroy() => All.Remove(this);

        private void Update()
        {
            if (m_field != null) m_field.Tick(); // the fence changed: find the field again
            else if (!m_ghost) FollowSavedPlace();
            if (m_ghost || m_ring == null) return;
            Player p = Player.m_localPlayer;
            GameObject hover = p ? p.GetHoverObject() : null;
            bool show = AreaWindow.Of == this || (hover != null && hover.GetComponentInParent<AreaMarker>() == this);
            if (m_ring.gameObject.activeSelf != show)
            {
                m_ring.m_radius = Radius;
                m_ring.gameObject.SetActive(show);
            }
        }

        // ---------- lookups for jobs ----------

        /// <summary>Markers of this kind that stand inside the given settlement.</summary>
        public static List<AreaMarker> In(Kind kind, Vector3 center, float radius)
        {
            return All.Where(m => m && m.IsValid && m.m_kind == kind && !m.Paused // paused areas don't count
                && (!m.m_fenced || (m.m_field != null && m.m_field.Closed)) // a gate counts once its field is fenced in
                && Vector3.Distance(m.transform.position, center) <= radius).ToList();
        }

        public bool Covers(Vector3 pos)
        {
            if (m_fenced) return m_field != null && m_field.Contains(pos);
            Vector3 d = pos - transform.position;
            d.y = 0f;
            return d.magnitude <= Radius;
        }

        // ---------- player interaction ----------

        public string GetHoverName()
        {
            switch (m_kind)
            {
                case Kind.Field: return "Field gate";
                case Kind.Forest: return "Forest marker";
                case Kind.Fishing: return "Fishing marker";
                default: return "Pen gate";
            }
        }

        // Required by Hoverable in current Valheim: extra height for the hover text.
        public float GetHoverOffset() => 0f;

        public string GetHoverText()
        {
            var sb = new System.Text.StringBuilder($"{AreaParts.Name(this)}\n<color={KitLook.HexSoft}>");
            if (m_kind == Kind.Pen)
            {
                string animals = KeeperJob.PenSummary(this);
                sb.Append(animals.Length > 0 ? animals : "No tamed animals");
            }
            else if (Plants)
            {
                PlantInfo info = Seed.Length > 0 ? PlantTable.BySeed(Seed) : null;
                sb.Append(info != null ? info.Label : $"{AreaParts.Worker(this)} choose what grows");
                int compost = FieldCompost;
                if (compost > 0) sb.Append($"\nCompost: {compost} crops left");
            }
            else sb.Append("Fishers fish here");
            sb.Append("</color>");
            string bad = AreaParts.Trouble(this);
            if (bad.Length > 0) sb.Append($"\n<color={KitLook.HexNeeds}>{bad}</color>");
            else if (Paused) sb.Append($"\n<color={KitLook.HexNeeds}>Off</color>");
            sb.Append(m_fenced ? "\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] " : "\n[<color=yellow><b>$KEY_Use</b></color>] ").Append(m_fenced ? Plants ? "The field" : "The pen" : "Open");
            return Localization.instance.Localize(sb.ToString());
        }

        /// <summary>Its window. On a gate, Shift+E: E opens the gate.</summary>
        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid || user != Player.m_localPlayer) return false;
            if (!PrivateArea.CheckAccess(transform.position)) return true;
            return AreaWindow.Open(this);
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            if (!IsValid || item == null || !Plants) return false;
            if (!PrivateArea.CheckAccess(transform.position)) return true;
            if (IsField && CompostItem.Is(item)) return Spread(user, item);
            PlantInfo info = PlantTable.BySeed(ItemUtil.PrefabName(item));
            bool fits = info != null && info.IsTree == (m_kind == Kind.Forest);
            if (!fits)
            {
                user.Message(MessageHud.MessageType.Center, m_kind == Kind.Field ? "Not a crop seed" : "Not a tree seed");
                return true;
            }
            if (!PlantTable.GrowsIn(info, transform.position))
            {
                user.Message(MessageHud.MessageType.Center, $"{info.Label} won't grow here");
                return true;
            }
            SetSeed(info.SeedPrefab);
            user.Message(MessageHud.MessageType.Center, $"This {(m_kind == Kind.Field ? "field" : "forest")} will grow {info.Label}");
            return true;
        }

        /// <summary>A player puts one compost on the field.</summary>
        private bool Spread(Humanoid user, ItemDrop.ItemData item)
        {
            string bad = !CompostBin.On ? "Compost is off" : m_field == null || !m_field.Closed ? "The fence is open" : FieldCompost + CompostBin.Covers > MostCompost ? "Enough compost here" : "";
            if (bad.Length == 0 && user.GetInventory().RemoveItem(item, 1))
            {
                int left = FieldCompost + CompostBin.Covers;
                RequestCompost(CompostBin.Covers);
                bad = $"Compost: {left} crops left";
            }
            if (bad.Length > 0) user.Message(MessageHud.MessageType.Center, bad);
            return true;
        }

        /// <summary>From its panel: what grows here, or "" to let the worker choose. False when a ward keeps you out.</summary>
        internal bool Choose(string seed)
        {
            if (!IsValid || !Plants || !PrivateArea.CheckAccess(transform.position)) return false;
            SetSeed(seed ?? "");
            return true;
        }

        /// <summary>Takes the post down as the hammer would, with what it was built from. False when a ward keeps you out.</summary>
        internal bool TakeDown()
        {
            WearNTear w = GetComponent<WearNTear>();
            if (!IsValid || m_fenced || w == null || !PrivateArea.CheckAccess(transform.position)) return false;
            w.Remove(false);
            return true;
        }

        public const float SmallestRadius = 2f;
        public float LargestRadius => m_kind == Kind.Forest ? 80f : 40f;

        private void SetSeed(string seed)
        {
            if (!m_nview.IsOwner()) m_nview.ClaimOwnership();
            m_nview.GetZDO().Set(K_Seed, seed);
        }
    }
}
