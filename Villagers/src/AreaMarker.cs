using System.Collections.Generic;
using System.Linq;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A marker post you build inside a settlement to give a job an area:
    /// a field marker for the farmer to plant crops, a forest marker for the woodcutter to cut and replant trees.
    /// Use a seed on it to choose what grows there; press E to let the worker choose by what's in the chests.
    /// </summary>
    public class AreaMarker : MonoBehaviour, Hoverable, Interactable
    {
        public enum Kind { Field = 0, Forest = 1, Fishing = 2, Hunting = 3, Mining = 4 } // 0.25.0: fishing, hunting, mining

        public const string FieldPrefab = "VLG_FieldMarker";
        public const string ForestPrefab = "VLG_ForestMarker";
        public const string FishingPrefab = "VLG_FishingMarker";
        public const string HuntingPrefab = "VLG_HuntingMarker";
        public const string MiningPrefab = "VLG_MiningMarker";
        private static readonly int K_Seed = "vlg_seed".GetStableHashCode();
        private static readonly int K_Radius = "vlg_radius".GetStableHashCode(); // 0.57.0: this marker's own size, 0 = the config's
        private static readonly int K_Paused = "vlg_paused".GetStableHashCode(); // 0.57.0: workers leave it alone

        public static readonly List<AreaMarker> All = new List<AreaMarker>();

        public Kind m_kind;
        public CircleProjector m_ring;
        private ZNetView m_nview;
        private bool m_ghost;

        public float Radius
        {
            get
            {
                if (IsValid) { float own = m_nview.GetZDO().GetFloat(K_Radius, 0f); if (own > 0f) return own; } // 0.57.0
                switch (m_kind)
                {
                    case Kind.Field: return VillagerConfig.FieldRadius.Value;
                    case Kind.Forest: return VillagerConfig.ForestRadius.Value;
                    case Kind.Fishing: return VillagerConfig.FishMarkerRadius.Value;
                    case Kind.Hunting: return VillagerConfig.HuntMarkerRadius.Value;
                    default: return VillagerConfig.MineMarkerRadius.Value;
                }
            }
        }

        private bool Plants => m_kind == Kind.Field || m_kind == Kind.Forest;

        /// <summary>
        /// 0.25.0: how far from the banner a marker of this kind counts. Fields and forests stand inside the settlement;
        /// fishing and hunting markers within FishRange and HuntRange of the banner; mining markers up to MineMarkerReach
        /// past the settlement's edge.
        /// </summary>
        public static float RangeFor(Kind kind, float settlementRadius)
        {
            switch (kind)
            {
                case Kind.Fishing: return Mathf.Max(settlementRadius, VillagerConfig.FishRange.Value);
                case Kind.Hunting: return Mathf.Max(settlementRadius, VillagerConfig.HuntRange.Value);
                case Kind.Mining: return settlementRadius + VillagerConfig.MineMarkerReach.Value;
                default: return settlementRadius;
            }
        }

        /// <summary>Markers of this kind that count for the settlement at center (see RangeFor).</summary>
        public static List<AreaMarker> For(Kind kind, Vector3 center, float settlementRadius) => In(kind, center, RangeFor(kind, settlementRadius));
        public bool IsValid => m_nview != null && m_nview.IsValid();

        // ---------- 0.57.0: set from the settlement panel's Zones tab ----------

        public ZDOID Id => IsValid ? m_nview.GetZDO().m_uid : ZDOID.None;
        public bool Paused => IsValid && m_nview.GetZDO().GetBool(K_Paused, false);
        public bool HasOwnRadius => IsValid && m_nview.GetZDO().GetFloat(K_Radius, 0f) > 0f;

        private void Own() { if (!m_nview.IsOwner()) m_nview.ClaimOwnership(); }

        public void SetPaused(bool paused) { if (!IsValid) return; Own(); m_nview.GetZDO().Set(K_Paused, paused); }

        /// <summary>0 goes back to the config's size for this kind.</summary>
        public void SetRadius(float r)
        {
            if (!IsValid) return;
            Own();
            m_nview.GetZDO().Set(K_Radius, r <= 0f ? 0f : Mathf.Clamp(r, 2f, 40f));
            if (m_ring != null) m_ring.m_radius = Radius;
        }

        /// <summary>Moves the post (on the ground there) for everyone: the save data first, then this game's copy.</summary>
        public void MoveTo(Vector3 pos)
        {
            if (!IsValid) return;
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
            Register(FieldPrefab, Kind.Field, "Field marker",
                "Marks a field inside your settlement. A farmer working there cultivates the ground and plants it, then harvests and replants.");
            Register(ForestPrefab, Kind.Forest, "Forest marker",
                "Marks a forest inside your settlement. A woodcutter working there only cuts trees inside it, and plants saplings where there's room.");
            // 0.25.0
            Register(FishingPrefab, Kind.Fishing, "Fishing marker",
                "Put it on a shore near your settlement. Fishers fish only from the shore around fishing markers when there are any.");
            Register(HuntingPrefab, Kind.Hunting, "Hunting marker",
                "Marks hunting grounds near your settlement. Hunters only hunt animals inside hunting markers when there are any.");
            Register(MiningPrefab, Kind.Mining, "Mining marker",
                "Marks rocks or ore to mine, inside your settlement or a little past its edge. Miners only mine inside mining markers when there are any.");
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
        }

        private void OnDestroy() => All.Remove(this);

        private void Update()
        {
            if (!m_ghost) FollowSavedPlace(); // 0.57.0
            if (m_ghost || m_ring == null) return;
            Player p = Player.m_localPlayer;
            GameObject hover = p ? p.GetHoverObject() : null;
            bool show = hover != null && hover.GetComponentInParent<AreaMarker>() == this;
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
            return All.Where(m => m && m.IsValid && m.m_kind == kind && !m.Paused // 0.57.0: paused areas don't count
                && Vector3.Distance(m.transform.position, center) <= radius).ToList();
        }

        public bool Covers(Vector3 pos)
        {
            Vector3 d = pos - transform.position;
            d.y = 0f;
            return d.magnitude <= Radius;
        }

        // ---------- player interaction ----------

        public string GetHoverName()
        {
            switch (m_kind)
            {
                case Kind.Field: return "Field marker";
                case Kind.Forest: return "Forest marker";
                case Kind.Fishing: return "Fishing marker";
                case Kind.Hunting: return "Hunting marker";
                default: return "Mining marker";
            }
        }

        // Required by Hoverable in current Valheim: extra height for the hover text.
        public float GetHoverOffset() => 0f;

        public string GetHoverText()
        {
            if (!Plants)
            {
                // 0.25.0: fishing, hunting and mining markers only mark an area.
                string job = m_kind == Kind.Fishing ? "Fishers fish from the shore" : m_kind == Kind.Hunting ? "Hunters hunt" : "Miners mine";
                string t = $"{GetHoverName()} ({Radius:0} m)\n{job} only inside markers like this one";
                if (SettlementBanner.FindCovering(transform.position) == null && !NearAnyBanner())
                    t += "\n<color=orange>Too far from any settlement, so nobody works here</color>";
                return Localization.instance.Localize(t);
            }
            string seed = Seed;
            PlantInfo info = seed.Length > 0 ? PlantTable.BySeed(seed) : null;
            string what = info != null ? info.Label : (m_kind == Kind.Field ? "any crop there are seeds for" : "any tree there are seeds for");
            string text = $"{GetHoverName()} ({Radius:0} m)\nPlants: {what}";
            if (SettlementBanner.FindCovering(transform.position) == null)
                text += "\n<color=orange>Not inside a settlement, so nobody works here</color>";
            text += "\nUse a seed on it to choose what grows here";
            if (seed.Length > 0) text += "\n[<color=yellow><b>$KEY_Use</b></color>] Let the worker choose";
            return Localization.instance.Localize(text);
        }

        private bool NearAnyBanner()
        {
            foreach (SettlementBanner b in SettlementBanner.All)
                if (b && Vector3.Distance(b.transform.position, transform.position) <= RangeFor(m_kind, SettlementBanner.Radius)) return true;
            return false;
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid || !Plants || Seed.Length == 0) return false;
            SetSeed("");
            user.Message(MessageHud.MessageType.Center, "The worker will plant whatever there are most seeds for");
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            if (!IsValid || item == null || !Plants) return false;
            PlantInfo info = PlantTable.BySeed(ItemUtil.PrefabName(item));
            bool fits = info != null && info.IsTree == (m_kind == Kind.Forest);
            if (!fits)
            {
                user.Message(MessageHud.MessageType.Center, m_kind == Kind.Field ? "That isn't a crop seed" : "That isn't a tree seed");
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

        private void SetSeed(string seed)
        {
            if (!m_nview.IsOwner()) m_nview.ClaimOwnership();
            m_nview.GetZDO().Set(K_Seed, seed);
        }
    }
}
