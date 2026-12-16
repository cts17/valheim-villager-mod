using System.Linq;
using System.Text;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A hammer piece that marks your settlement. 0.60.5: a settlement stone, the rune table with its purple made red or
    /// grey (SettlementStoneColour), 10 stone at a workbench; it was a banner before, and keeps the prefab name so placed
    /// ones carry over. Villagers set to Work inside its radius
    /// live and work there, store their haul in its chests and eat from them.
    /// </summary>
    public class SettlementBanner : MonoBehaviour, Hoverable, Interactable
    {
        public const string PrefabName = "VLG_SettlementBanner";
        public static readonly System.Collections.Generic.List<SettlementBanner> All = new System.Collections.Generic.List<SettlementBanner>();

        public CircleProjector m_marker;
        private ZNetView m_nview;
        private bool m_ghost;

        public static float Radius => VillagerConfig.SettlementRadius.Value;

        public const string Template = "piece_magetable_ext"; // 0.60.5: the rune table
        public const string DisplayName = "Settlement stone";

        public static void RegisterPiece()
        {
            // 0.96.0: read from blueprints/Tested_Settlement_Stone.blueprint, as drawn in game: a marble post, a stone block and a torch.
            System.Collections.Generic.List<Blueprint.Part> parts = Blueprint.Parse(Blueprint.FromFile("Tested_Settlement_Stone.blueprint"));
            // Copied from a part that's a real piece (the marble post isn't one in the base game: a copy of it has nothing
            // the hammer can build), with the rest drawn round it.
            int baseIndex = Blueprint.PieceIndex(parts);
            bool drawn = parts.Count > 0 && baseIndex >= 0 && parts.TrueForAll(x => PrefabManager.Cache.GetPrefab<GameObject>(x.Prefab) != null);
            bool stone = drawn || PrefabManager.Cache.GetPrefab<GameObject>(Template) != null;
            if (!stone) Plugin.Log.LogWarning($"Villagers: no {Template} in this game; the settlement stone is a banner instead");
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(PrefabName, drawn ? parts[baseIndex].Prefab : stone ? Template : "piece_banner01");
            if (drawn)
            {
                try { Blueprint.Build(go, parts, baseIndex, false); } // 0.96.1: exactly as the blueprint places each part round the stone block, no lifting or sinking
                catch (System.Exception e) { Plugin.Log.LogWarning("Villagers: the settlement stone didn't build fully, it may be only a post: " + e); }
            }
            else if (stone)
            {
                // A stone, not a rune table: nothing that makes it part of a crafting station.
                foreach (StationExtension x in go.GetComponentsInChildren<StationExtension>(true)) DestroyImmediate(x);
                foreach (CraftingStation x in go.GetComponentsInChildren<CraftingStation>(true)) DestroyImmediate(x);
                try { StoneColour.Apply(go, VillagerConfig.SettlementStoneColour.Value); }
                catch (System.Exception e) { Plugin.Log.LogWarning("Villagers: couldn't recolour the settlement stone, it keeps the rune table's colours: " + e.Message); }
            }
            SettlementBanner banner = go.AddComponent<SettlementBanner>();

            // Borrow the ward's ground ring to show the settlement radius.
            GameObject ward = PrefabManager.Cache.GetPrefab<GameObject>("guard_stone");
            PrivateArea area = ward ? ward.GetComponent<PrivateArea>() : null;
            if (area != null && area.m_areaMarker != null)
            {
                GameObject marker = Instantiate(area.m_areaMarker.gameObject, go.transform);
                marker.transform.localPosition = Vector3.zero;
                banner.m_marker = marker.GetComponent<CircleProjector>();
            }

            var config = new PieceConfig
            {
                Name = DisplayName,
                Description = "Marks your settlement. Villagers set to Work inside its area do their jobs here, store what they gather in its chests and eat from them.",
                PieceTable = "Hammer",
                Category = "Misc",
                CraftingStation = stone ? CraftingStations.Workbench : null,
                Requirements = stone
                    ? new[] { new RequirementConfig { Item = "Stone", Amount = 10, Recover = true } }
                    : new[]
                    {
                        new RequirementConfig { Item = "Wood", Amount = 10, Recover = true },
                        new RequirementConfig { Item = "LeatherScraps", Amount = 2, Recover = true }
                    }
            };
            if (drawn) PieceKit.RenderIcon(go); // 0.94.0: its own picture in the hammer menu
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, config));
            Plugin.Log.LogInfo("Settlement stone registered");
        }

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            // The placement preview has a ZNetView with no ZDO.
            m_ghost = m_nview == null || m_nview.GetZDO() == null;
            if (m_marker != null)
            {
                m_marker.m_radius = Radius;
                m_marker.gameObject.SetActive(m_ghost);
            }
            if (!m_ghost) All.Add(this);
            if (!m_ghost) m_nview.Register<string>(Saga.Rpc, (s, text) => Saga.RPC_Note(this, text)); // 0.70.0
            if (!m_ghost) m_nview.Register<bool>(KeepLoaded.Rpc, (s, off) => KeepLoaded.RPC_SetOff(this, off)); // 0.74.0
        }

        private void OnDestroy()
        {
            All.Remove(this);
            CatchUp.Forget(this);
            RouteMemory.Forget(this);   // phase 10: writes any new routes first
        }

        private void Update()
        {
            if (m_ghost) return;
            CatchUp.Tick(this, m_nview); // phase 7: notes the time, and catches up after a long time away
            RouteMemory.SaveTick(this);  // phase 10: keeps remembered routes on the banner
            if (m_marker == null) return;
            Player p = Player.m_localPlayer;
            GameObject hover = p ? p.GetHoverObject() : null;
            bool show = hover != null && hover.GetComponentInParent<SettlementBanner>() == this;
            if (m_marker.gameObject.activeSelf != show)
            {
                m_marker.m_radius = Radius;
                m_marker.gameObject.SetActive(show);
            }
        }

        // ---------- phase 8: the raid alarm sounded by hand from the settlement panel ----------

        internal static readonly int K_AlarmUntil = "vlg_alarm_until".GetStableHashCode();

        /// <summary>True while the alarm someone sounded from the panel is on (it lasts AlarmMinutes).</summary>
        public bool ManualAlarm => m_nview != null && m_nview.IsValid() && m_nview.GetZDO().GetLong(K_AlarmUntil, 0L) > Orders.Now;

        public void SetAlarm(bool on)
        {
            if (m_nview == null || !m_nview.IsValid()) return;
            m_nview.ClaimOwnership();
            long until = on ? Orders.Now + System.TimeSpan.FromMinutes(VillagerConfig.AlarmMinutes.Value).Ticks : 0L;
            m_nview.GetZDO().Set(K_AlarmUntil, until);
        }

        internal ZNetView NView => m_nview;

        // 0.102.5: plain loops; both are asked for every villager, often every turn, and the lambdas made garbage each time.
        public static SettlementBanner FindCovering(Vector3 pos)
        {
            SettlementBanner best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < All.Count; i++)
            {
                SettlementBanner b = All[i];
                if (!b) continue;
                float d = Vector3.Distance(b.transform.position, pos);
                if (d <= Radius && d < bestD) { best = b; bestD = d; }
            }
            return best;
        }

        public static SettlementBanner FindAtHome(Vector3 home)
        {
            for (int i = 0; i < All.Count; i++)
            {
                SettlementBanner b = All[i];
                if (b && Vector3.Distance(b.transform.position, home) < 3f) return b;
            }
            return null;
        }

        private System.Collections.Generic.List<Villager> Workers()
        {
            return Villager.Instances.Where(v => v && v.IsValid && v.CurrentMode == Villager.Mode.Work && v.HasHome
                && Vector3.Distance(v.HomePos, transform.position) < 3f).ToList();
        }

        public string GetHoverText()
        {
            int n = Workers().Count;
            return Localization.instance.Localize(
                $"{DisplayName}\nRadius {Radius:0} m, {n} villager{(n == 1 ? "" : "s")} working here" +
                (CatchUp.Summary(m_nview).Length > 0 ? $"\n<color=#bbbbbb>{CatchUp.Summary(m_nview)}</color>" : "") +
                "\n[<color=yellow><b>$KEY_Use</b></color>] Open the settlement panel");
        }

        public string GetHoverName() => DisplayName;

        // Required by Hoverable in current Valheim: extra height for the hover text.
        public float GetHoverOffset() => 0f;

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold) return false;
            // Phase 8: the settlement panel; the old list below is what you get if the panel can't open.
            if (user == Player.m_localPlayer && SettlementPanel.Open(this)) return true;
            var workers = Workers();
            if (workers.Count == 0)
            {
                user.Message(MessageHud.MessageType.Center, "Nobody works here yet. Bring a villager inside the area and press Shift+E until they work.");
                return true;
            }
            var sb = new StringBuilder();
            foreach (Villager v in workers)
            {
                string status = v.Status;
                sb.AppendLine($"{v.VName}: {Villager.JobName(v.ActiveJob)}{(status.Length > 0 ? ", " + status : "")}");
            }
            user.Message(MessageHud.MessageType.Center, sb.ToString().TrimEnd());
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;
    }
}
