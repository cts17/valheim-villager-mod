using System.Linq;
using System.Text;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A hammer piece that marks your settlement: the settlement stone, drawn from its blueprint, 10 stone at a workbench
    /// (the prefab keeps its first name, VLG_SettlementBanner). Villagers set to Work inside its radius
    /// live and work there, store their haul in its chests and eat from them.
    /// </summary>
    public class SettlementBanner : MonoBehaviour, Hoverable, Interactable
    {
        public const string PrefabName = "VLG_SettlementBanner";
        public static readonly System.Collections.Generic.List<SettlementBanner> All = new System.Collections.Generic.List<SettlementBanner>();

        public CircleProjector m_marker;
        private ZNetView m_nview;
        private bool m_ghost;
        internal float m_cargoAt, m_stockAt; // when to look again for goods that came by ship, and at what there is to spare (CargoRun)

        // each stone has its own range (the slider in its panel); until one is set, the config's default.
        internal static readonly int K_Range = "vlg_range".GetStableHashCode();
        public const string RangeRpc = "VLG_SetRange";
        public const float MinRange = 15f, RangeStep = 5f;
        public static float MaxRange => Mathf.Max(MinRange, VillagerConfig.SettlementRadiusMax.Value);
        public static float DefaultRange => Mathf.Clamp(VillagerConfig.SettlementRadius.Value, MinRange, MaxRange);

        // ---------- the settlement's name ----------

        internal static readonly int K_Name = "vlg_settlement_name".GetStableHashCode();

        /// <summary>What you called this settlement, or "".</summary>
        public string GivenName => m_nview != null && m_nview.IsValid() ? m_nview.GetZDO().GetString(K_Name, "") : "";

        /// <summary>Its name, or this when it has none.</summary>
        public string NameOr(string none) { string s = GivenName; return s.Length > 0 ? s : none; }

        /// <summary>Anyone the wards here let in may name it. "" takes the name away.</summary>
        internal void GiveName(string name)
        {
            if (m_nview == null || !m_nview.IsValid() || !PrivateArea.CheckAccess(transform.position, 0f, false, false)) return;
            m_nview.ClaimOwnership();
            m_nview.GetZDO().Set(K_Name, NameRules.Clean(name));
        }

        /// <summary>This stone's range: the radius of its area, in meters.</summary>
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

        /// <summary>The top of this stone's Range slider: its tier's (Tiers.RangeCap), never past SettlementRadiusMax.</summary>
        public float MaxRangeHere => Tiers.RangeCap(Tiers.Of(this));

        /// <summary>
        /// The range of the settlement at this spot: the stone standing there (a villager's home is its stone's
        /// spot), else the stone whose area covers it, else the default.
        /// </summary>
        public static float RangeAt(Vector3 pos)
        {
            SettlementBanner b = FindAtHome(pos) ?? FindCovering(pos);
            return b != null ? b.Range : DefaultRange;
        }

        /// <summary>The panel's slider. Anyone may move it; the stone's owner writes it.</summary>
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

        public const string DisplayName = "Settlement stone";

        public static void RegisterPiece()
        {
            // read from blueprints/Tested_Settlement_Stone.blueprint, as drawn in game: a marble post, a stone block and a torch.
            System.Collections.Generic.List<Blueprint.Part> parts = Blueprint.Parse(Blueprint.FromFile("Tested_Settlement_Stone.blueprint"));
            // Copied from a part that's a real piece (the marble post isn't one in the base game: a copy of it has nothing
            // the hammer can build), with the rest drawn round it.
            int baseIndex = Blueprint.PieceIndex(parts);
            bool drawn = parts.Count > 0 && baseIndex >= 0 && parts.TrueForAll(x => PrefabManager.Cache.GetPrefab<GameObject>(x.Prefab) != null);
            if (!drawn) { Plugin.Log.LogError("Villagers: the settlement stone's blueprint names a piece this game doesn't have; no settlement stone"); return; }
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(PrefabName, parts[baseIndex].Prefab);
            try { Blueprint.Build(go, parts, baseIndex, false); } // exactly as the blueprint places each part round the stone block, no lifting or sinking
            catch (System.Exception e) { Plugin.Log.LogWarning("Villagers: the settlement stone didn't build fully, it may be only a post: " + e); }
            HidePlacementBlock(go);
            GroundSettler g = GroundSettler.Add(go, "settlement stone", false, 0f, () => VillagerConfig.SettlementStoneLower.Value);
            if (g != null) { g.FromPlaced = true; g.SinkKey = "SettlementStoneExtraDepth"; } // lowered from where it's placed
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
                Description = "Marks your settlement. Villagers work inside its ring.",
                PieceTable = "Hammer",
                Category = "Misc",
                CraftingStation = CraftingStations.Workbench,
                Requirements = new[] { new RequirementConfig { Item = "Stone", Amount = 10, Recover = true } }
            };
            PieceKit.RenderIcon(go); // its own picture in the hammer menu
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, config));
        }

        /// <summary>
        /// The stone block the piece is copied from is only there to place and hit it: its look is hidden, so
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
            WearNTear wear = m_ghost ? null : GetComponent<WearNTear>();
            if (wear != null) wear.m_onDestroyed = (System.Action)System.Delegate.Combine(wear.m_onDestroyed, (System.Action)(() => CargoRun.StoneGone(this, m_nview)));
            if (!m_ghost) m_nview.Register<string>(Saga.Rpc, (s, text) => Saga.RPC_Note(this, text));
            if (!m_ghost) m_nview.Register<bool>(KeepLoaded.Rpc, (s, off) => KeepLoaded.RPC_SetOff(this, s, off));
            if (!m_ghost) m_nview.Register<float>(RangeRpc, RPC_SetRange);
            if (!m_ghost) m_nview.Register<string>(StockControl.Rpc, (s, text) => StockControl.RPC_Set(this, text));
            if (!m_ghost) m_nview.Register<string>(HerdLimits.Rpc, (s, text) => HerdLimits.RPC_Set(this, text));
            if (!m_ghost) m_nview.Register<ZPackage>(RouteMemory.LearnedRpc, (s, pkg) => RouteMemory.RPC_Learned(this, pkg));
            if (!m_ghost) m_nview.Register<int>(Tiers.RaiseRpc, (s, to) => Tiers.RPC_Raise(this, to));
            if (!m_ghost) m_nview.Register<int>(Feasts.Rpc, (s, day) => Feasts.RPC_Laid(this, day));
            if (!m_ghost) m_nview.Register<int>(Reputation.Rpc, (s, what) => Reputation.RPC_Saw(this, what));
            if (!m_ghost) m_nview.Register<long, string, int>(Reputation.HelpedRpc, (s, player, name, times) => Reputation.RPC_Helped(this, s, player, name, times)); // from the server only
            if (!m_ghost) m_nview.Register<string, long, int>(Year.TestRpc, (s, what, id, n) => Year.RPC_Test(this, s, what, id, n)); // from the server only
            if (!m_ghost) m_nview.Register<long, int>(Tax.PayRpc, (s, player, coins) => Tax.RPC_Pay(this, s, player, coins));
            if (!m_ghost) m_nview.Register<int>(Reputation.SetRpc, (s, points) => Reputation.RPC_Set(this, s, points)); // from the server only
        }

        private void OnDestroy()
        {
            All.Remove(this);
            CatchUp.Forget(this);
            RouteMemory.Forget(this);   // writes any new routes first
        }

        private void Update()
        {
            if (m_ghost) return;
            CatchUp.Tick(this, m_nview); // notes the time, and catches up after a long time away
            NightWatch.Tick(this, m_nview); // villagers from before there were shifts
            CargoRun.StoneTick(this, m_nview); // goods that came by ship go into the chests
            RouteMemory.SaveTick(this);  // keeps remembered routes on the banner
            if (m_marker == null) return;
            Player p = Player.m_localPlayer;
            GameObject hover = p ? p.GetHoverObject() : null;
            // also while its panel is open, so the ring follows the Range slider.
            bool show = (hover != null && hover.GetComponentInParent<SettlementBanner>() == this) || SettlementPanel.ShowsRing(this);
            if (show)
            {
                float r = Range;
                if (m_marker.m_radius != r) m_marker.m_radius = r;
            }
            if (m_marker.gameObject.activeSelf != show) m_marker.gameObject.SetActive(show);
        }

        // ---------- the raid alarm sounded by hand from the settlement panel ----------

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

        // plain loops; both are asked for every villager, often every turn, and the lambdas made garbage each time.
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
            int n = Workers().Count, need = SettlementPanel.NeedCount(this);
            string at = $"{n} at work";
            return Localization.instance.Localize(
                $"{NameOr(DisplayName)}\n<color={KitLook.HexSoft}>{(Tiers.On ? $"{Tiers.Name(Tiers.Stored(this))}, {at}" : at)}</color>" +
                (need > 0 ? $"\n<color={KitLook.HexNeeds}>{(need == 1 ? "1 need" : $"{need} needs")}</color>" : "") +
                "\n[<color=yellow><b>$KEY_Use</b></color>] Open");
        }

        public string GetHoverName() => NameOr(DisplayName);

        // Required by Hoverable in current Valheim: extra height for the hover text.
        public float GetHoverOffset() => 0f;

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold) return false;
            // the settlement's window; the list below is what you get if it can't open.
            if (user == Player.m_localPlayer && SettlementPanel.Open(this)) return true;
            var workers = Workers();
            if (workers.Count == 0)
            {
                user.Message(MessageHud.MessageType.Center, "Nobody yet");
                return true;
            }
            var sb = new StringBuilder();
            foreach (Villager v in workers)
            {
                string status = StatusWords.Short(v.Status);
                sb.AppendLine($"{v.VName}: {Villager.JobName(v.ActiveJob)}{(status.Length > 0 ? ", " + status : "")}");
            }
            user.Message(MessageHud.MessageType.Center, sb.ToString().TrimEnd());
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;
    }
}
