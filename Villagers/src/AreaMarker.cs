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
        public enum Kind { Field = 0, Forest = 1 }

        public const string FieldPrefab = "VLG_FieldMarker";
        public const string ForestPrefab = "VLG_ForestMarker";
        private const string K_Seed = "vlg_seed";

        public static readonly List<AreaMarker> All = new List<AreaMarker>();

        public Kind m_kind;
        public CircleProjector m_ring;
        private ZNetView m_nview;
        private bool m_ghost;

        public float Radius => m_kind == Kind.Field ? VillagerConfig.FieldRadius.Value : VillagerConfig.ForestRadius.Value;
        public bool IsValid => m_nview != null && m_nview.IsValid();

        /// <summary>The seed chosen for this area, or "" to let the worker choose.</summary>
        public string Seed => IsValid ? m_nview.GetZDO().GetString(K_Seed, "") : "";

        // ---------- registration ----------

        public static void RegisterPieces()
        {
            Register(FieldPrefab, Kind.Field, "Field marker",
                "Marks a field inside your settlement. A farmer working there cultivates the ground and plants it, then harvests and replants.");
            Register(ForestPrefab, Kind.Forest, "Forest marker",
                "Marks a forest inside your settlement. A woodcutter working there only cuts trees inside it, and plants saplings where there's room.");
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
            return All.Where(m => m && m.IsValid && m.m_kind == kind
                && Vector3.Distance(m.transform.position, center) <= radius).ToList();
        }

        public bool Covers(Vector3 pos)
        {
            Vector3 d = pos - transform.position;
            d.y = 0f;
            return d.magnitude <= Radius;
        }

        // ---------- player interaction ----------

        public string GetHoverName() => m_kind == Kind.Field ? "Field marker" : "Forest marker";

        // Required by Hoverable in current Valheim: extra height for the hover text.
        public float GetHoverOffset() => 0f;

        public string GetHoverText()
        {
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

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid || Seed.Length == 0) return false;
            SetSeed("");
            user.Message(MessageHud.MessageType.Center, "The worker will plant whatever there are most seeds for");
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            if (!IsValid || item == null) return false;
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
