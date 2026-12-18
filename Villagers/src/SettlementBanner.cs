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

        // 0.114.0: each stone has its own range (the slider in its panel); until one is set, the config's default.
        internal static readonly int K_Range = "vlg_range".GetStableHashCode();
        public const string RangeRpc = "VLG_SetRange";
        public const float MinRange = 15f, RangeStep = 5f;
        public static float MaxRange => Mathf.Max(MinRange, VillagerConfig.SettlementRadiusMax.Value);
        public static float DefaultRange => Mathf.Clamp(VillagerConfig.SettlementRadius.Value, MinRange, MaxRange);

        /// <summary>0.114.0: this stone's range: the radius of its area, in meters.</summary>
        public float Range
        {
            get
            {
                ZDO z = m_nview != null && m_nview.IsValid() ? m_nview.GetZDO() : null;
                float r = z != null ? z.GetFloat(K_Range, 0f) : 0f;
                float top = MaxRangeHere;
                return r > 0f ? Mathf.Clamp(r, MinRange, top) : Mathf.Min(DefaultRange, top);
            }
        }

        /// <summary>0.120.0: the top of this stone's Range slider: its tier's (Tiers.RangeCap), never past SettlementRadiusMax.</summary>
        public float MaxRangeHere => Tiers.RangeCap(Tiers.Of(this));

        /// <summary>
        /// 0.114.0: the range of the settlement at this spot: the stone standing there (a villager's home is its stone's
        /// spot), else the stone whose area covers it, else the default.
        /// </summary>
        public static float RangeAt(Vector3 pos)
        {
            SettlementBanner b = FindAtHome(pos) ?? FindCovering(pos);
            return b != null ? b.Range : DefaultRange;
        }

        /// <summary>0.114.0: the panel's slider. Anyone may move it; the stone's owner writes it.</summary>
        public void RequestRange(float r)
        {
            if (m_nview == null || !m_nview.IsValid()) return;
            r = Mathf.Clamp(Mathf.Round(r / RangeStep) * RangeStep, MinRange, MaxRangeHere);
            m_nview.InvokeRPC(ZNetView.Everybody, RangeRpc, r);
        }

        private void RPC_SetRange(long sender, float r)
        {
            if (m_nview == null || !m_nview.IsValid() || !m_nview.IsOwner()) return;
            m_nview.GetZDO().Set(K_Range, Mathf.Clamp(r, MinRange, MaxRangeHere));
        }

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
                HidePlacementBlock(go);
                GroundSettler g = GroundSettler.Add(go, "settlement stone", false, 0f, () => VillagerConfig.SettlementStoneLower.Value); // 0.118.0
                if (g != null) { g.FromPlaced = true; g.SinkKey = "SettlementStoneExtraDepth"; } // 0.120.1: lowered from where it's placed
                // 0.124.4: black marble again, as drawn (PolishedStone kept for a later try at another stone)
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

        /// <summary>
        /// 0.124.4: the marble post is drawn in the stone of the Plains rocks instead of black marble (the first of these
        /// rocks this game has; else the 2x2 stone floor's polished stone).
        /// </summary>
        private static void PolishedStone(GameObject go)
        {
            GameObject look = null;
            foreach (string name in new[] { "rock4_heath", "rock_heath", "rock2_heath", "HeathRockPillar", "stone_floor_2x2" })
            {
                GameObject pf = PrefabManager.Cache.GetPrefab<GameObject>(name);
                if (pf == null) continue;
                WearNTear wn = pf.GetComponent<WearNTear>();
                look = wn != null && wn.m_new != null ? wn.m_new : pf;
                if (look.GetComponentInChildren<MeshRenderer>(true) != null) break;
                look = null;
            }
            MeshRenderer src = look != null ? look.GetComponentInChildren<MeshRenderer>(true) : null;
            Material m = src != null ? src.sharedMaterial : null;
            if (m == null) { Plugin.Log.LogWarning("Villagers: no Plains rock or stone floor to take the stone from; the settlement stone stays black marble"); return; }
            int n = 0;
            foreach (Transform part in go.transform)
            {
                if (!part.name.StartsWith("blackmarble", System.StringComparison.Ordinal)) continue;
                foreach (MeshRenderer r in part.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = m;
                    r.sharedMaterials = mats;
                    n++;
                }
            }
            Plugin.Log.LogInfo($"Villagers: the settlement stone's post is drawn in stone ({m.name}, {n} renderers)");
        }

        /// <summary>
        /// 0.115.0: the stone block the piece is copied from is only there to place and hit it: its look is hidden, so
        /// what you see is the black marble lamppost (the post and its torch). Its boxes stay, to hover and to stand on.
        /// </summary>
        private static void HidePlacementBlock(GameObject go)
        {
            int hidden = 0;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                bool part = false;
                for (Transform t = r.transform; t != null && t != go.transform; t = t.parent)
                    if (t.name.EndsWith(" (part)", System.StringComparison.Ordinal)) { part = true; break; }
                if (part || r is ParticleSystemRenderer) continue;
                r.enabled = false;
                hidden++;
            }
            Plugin.Log.LogInfo($"Villagers: the settlement stone's placement block is hidden ({hidden} renderers); the lamppost shows");
        }

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            // The placement preview has a ZNetView with no ZDO.
            m_ghost = m_nview == null || m_nview.GetZDO() == null;
            if (m_marker != null)
            {
                m_marker.m_radius = m_ghost ? DefaultRange : Range;
                m_marker.gameObject.SetActive(m_ghost);
            }
            if (!m_ghost) All.Add(this);
            if (!m_ghost) m_nview.Register<string>(Saga.Rpc, (s, text) => Saga.RPC_Note(this, text)); // 0.70.0
            if (!m_ghost) m_nview.Register<bool>(KeepLoaded.Rpc, (s, off) => KeepLoaded.RPC_SetOff(this, off)); // 0.74.0
            if (!m_ghost) m_nview.Register<float>(RangeRpc, RPC_SetRange); // 0.114.0
            if (!m_ghost) m_nview.Register<int>(Tiers.RaiseRpc, (s, to) => Tiers.RPC_Raise(this, to)); // 0.120.0
            if (!m_ghost) m_nview.Register<int>(Feasts.Rpc, (s, day) => Feasts.RPC_Laid(this, day)); // 0.125.0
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
            // 0.114.0: also while its panel is open, so the ring follows the Range slider.
            bool show = (hover != null && hover.GetComponentInParent<SettlementBanner>() == this) || SettlementPanel.ShowsRing(this);
            if (show)
            {
                float r = Range;
                if (m_marker.m_radius != r) m_marker.m_radius = r;
            }
            if (m_marker.gameObject.activeSelf != show) m_marker.gameObject.SetActive(show);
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
                if (d <= b.Range && d < bestD) { best = b; bestD = d; }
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
            // 0.124.2: short, as the game's own hovers are: the range, the tier and what happened while you were away
            // are on the settlement panel.
            int n = Workers().Count;
            return Localization.instance.Localize(
                $"{DisplayName}\n{n} villager{(n == 1 ? "" : "s")} working here" +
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
                user.Message(MessageHud.MessageType.Center, "Nobody works here yet. Bring a villager inside the area, press Shift+E to let them leave your party, and they start work.");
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
