using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Villagers
{
    public class Villager : MonoBehaviour, Interactable
    {
        public enum Mode { Wild = 0, Follow = 1, Wait = 2, Work = 3 }
        public enum JobType { Guard = 0, Woodcutter = 1, Miner = 2, Gatherer = 3, Stoker = 4, Trader = 5, Farmer = 6, Cook = 7, Repairer = 8 }
        public const int JobCount = 9;

        public static readonly List<Villager> Instances = new List<Villager>();

        // Saved values (on the villager's ZDO)
        private const string K_Init = "vlg_init";
        private const string K_Name = "vlg_name";
        private const string K_Owner = "vlg_owner";
        private const string K_OwnerName = "vlg_ownername";
        private const string K_Mode = "vlg_mode";
        private const string K_Job = "vlg_job";
        private const string K_HasHome = "vlg_hashome";
        private const string K_Home = "vlg_home";
        private const string K_Model = "vlg_model";
        private const string K_Hair = "vlg_hair";
        private const string K_Beard = "vlg_beard";
        private const string K_Skin = "vlg_skin";
        private const string K_HairColor = "vlg_haircolor";
        private const string K_Status = "vlg_status";

        internal ZNetView m_nview;
        internal Humanoid m_humanoid;
        internal MonsterAI m_ai;
        internal Container m_pack;
        private VisEquipment m_vis;
        internal VillagerFood m_food;

        private VillagerJob m_job;
        private FoodErrand m_foodErrand;
        private float m_slowTick;
        private float m_equipTimer;
        private float m_enemyCheck;
        private bool m_packDirty;
        private bool m_wasOwner;

        // ---------- basic properties ----------

        internal ZDO Zdo => m_nview.GetZDO();
        public bool IsValid => m_nview != null && m_nview.IsValid();
        public string VName => IsValid ? Zdo.GetString(K_Name, "Villager") : "Villager";
        public long OwnerId => Zdo.GetLong(K_Owner, 0L);
        public string OwnerName => Zdo.GetString(K_OwnerName, "someone");
        public Mode CurrentMode => (Mode)Zdo.GetInt(K_Mode, 0);
        public JobType Job => (JobType)Zdo.GetInt(K_Job, 0);
        public bool HasHome => Zdo.GetBool(K_HasHome, false);
        public Vector3 HomePos => Zdo.GetVec3(K_Home, transform.position);
        public string Status => Zdo.GetString(K_Status, "");
        public Inventory Pack => m_pack.GetInventory();
        public Vector3 Center => HasHome ? HomePos : transform.position;
        public float Radius => VillagerConfig.SettlementRadius.Value;
        public bool InCombat => m_ai.GetTargetCreature() != null || m_ai.IsAlerted();

        public bool IsMine(Player p) => p != null && IsValid && OwnerId == p.GetPlayerID();

        // ---------- lifecycle ----------

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_humanoid = GetComponent<Humanoid>();
            m_ai = GetComponent<MonsterAI>();
            m_vis = GetComponent<VisEquipment>();
            m_pack = GetComponentInChildren<Container>(true);
            m_food = new VillagerFood(this);
            m_foodErrand = new FoodErrand(this);

            if (m_nview == null || m_nview.GetZDO() == null) return;
            Instances.Add(this);

            m_nview.Register<long, string>("VLG_Hire", RPC_Hire);
            m_nview.Register<int, Vector3>("VLG_SetMode", RPC_SetMode);
            m_nview.Register<int>("VLG_SetJob", RPC_SetJob);
            m_nview.Register<int>("VLG_TradeIncome", RPC_TradeIncome);
            m_nview.Register<Vector3, float>("VLG_Repair", RPC_Repair);
            m_humanoid.m_onDeath += OnDeath;
        }

        private void OnDestroy()
        {
            Instances.Remove(this);
        }

        private void Start()
        {
            if (!IsValid || m_pack == null || m_pack.GetInventory() == null) return;

            // The villager fights and dresses from the pack, so both use the same inventory.
            // m_inventory is readonly in the game's code, so set it through reflection.
            HarmonyLib.AccessTools.Field(typeof(Humanoid), "m_inventory").SetValue(m_humanoid, m_pack.GetInventory());
            m_pack.GetInventory().m_onChanged += () => m_packDirty = true;

            if (m_nview.IsOwner() && !Zdo.GetBool(K_Init, false)) FirstTimeSetup();
            ApplyLooks();
            m_pack.m_name = VName;

            if (m_nview.IsOwner())
            {
                foreach (ItemDrop.ItemData it in Pack.GetAllItems()) it.m_equipped = false;
                EquipBest();
                ApplyModeToAI();
                m_wasOwner = true;
            }
        }

        private void Update()
        {
            if (!IsValid) return;
            bool owner = m_nview.IsOwner();
            if (!owner)
            {
                if (m_wasOwner) { m_wasOwner = false; m_food.ForgetCache(); }
                return;
            }
            if (!m_wasOwner)
            {
                // We just became the one simulating this villager.
                m_wasOwner = true;
                ApplyLooks();
                EquipBest();
                ApplyModeToAI();
            }
            if (m_humanoid.IsDead()) return;

            m_slowTick += Time.deltaTime;
            if (m_slowTick >= 1f)
            {
                m_slowTick -= 1f;
                SlowTick();
            }
        }

        private void SlowTick()
        {
            m_food.Tick(1f);

            if (m_packDirty)
            {
                m_packDirty = false;
                ValidateEquipment();
                EquipBest();
            }

            m_equipTimer += 1f;
            if (m_equipTimer >= 10f && !InCombat)
            {
                m_equipTimer = 0f;
                EquipBest();
            }

            if (CurrentMode == Mode.Follow)
            {
                Player owner = FindOwnerPlayer();
                GameObject want = owner ? owner.gameObject : null;
                if (m_ai.GetFollowTarget() != want) m_ai.SetFollowTarget(want);
            }
        }

        // ---------- first spawn and looks ----------

        private static readonly Vector3[] HairColors =
        {
            new Vector3(0.95f, 0.80f, 0.50f), // blond
            new Vector3(0.55f, 0.35f, 0.18f), // brown
            new Vector3(0.22f, 0.14f, 0.08f), // dark
            new Vector3(0.70f, 0.28f, 0.10f), // red
            new Vector3(0.60f, 0.60f, 0.60f), // grey
        };

        private void FirstTimeSetup()
        {
            int model = Random.Range(0, 2);
            Zdo.Set(K_Init, true);
            Zdo.Set(K_Model, model);
            Zdo.Set(K_Name, Names.Random(model));
            Zdo.Set(K_Hair, ItemUtil.RandomCustomization("Hair"));
            Zdo.Set(K_Beard, model == 0 ? ItemUtil.RandomCustomization("Beard") : "");
            Zdo.Set(K_Skin, Vector3.Lerp(Vector3.one, new Vector3(0.55f, 0.42f, 0.33f), Random.value));
            Zdo.Set(K_HairColor, HairColors[Random.Range(0, HairColors.Length)]);
            Zdo.Set(K_Mode, (int)Mode.Wild);
            GiveStarterItems();
        }

        private void GiveStarterItems()
        {
            List<string> weapons = VillagerConfig.Split(VillagerConfig.StarterWeapons.Value).ToList();
            if (weapons.Count > 0) ItemUtil.Add(Pack, weapons[Random.Range(0, weapons.Count)], 1);
            foreach (string armor in VillagerConfig.Split(VillagerConfig.StarterArmor.Value))
                if (Random.value < 0.35f) ItemUtil.Add(Pack, armor, 1);
            foreach (var kv in VillagerConfig.ParseAmounts(VillagerConfig.StarterFood.Value))
                ItemUtil.Add(Pack, kv.Key, kv.Value);
        }

        private void ApplyLooks()
        {
            m_humanoid.m_hairItem = Zdo.GetString(K_Hair, "");
            m_humanoid.m_beardItem = Zdo.GetString(K_Beard, "");
            if (!m_nview.IsOwner() || m_vis == null) return;
            m_vis.SetModel(Zdo.GetInt(K_Model, 0));
            // VisEquipment now takes item name hashes, not names.
            m_vis.SetHairItem(string.IsNullOrEmpty(m_humanoid.m_hairItem) ? 0 : m_humanoid.m_hairItem.GetStableHashCode());
            m_vis.SetBeardItem(string.IsNullOrEmpty(m_humanoid.m_beardItem) ? 0 : m_humanoid.m_beardItem.GetStableHashCode());
            m_vis.SetSkinColor(Zdo.GetVec3(K_Skin, Vector3.one));
            m_vis.SetHairColor(Zdo.GetVec3(K_HairColor, Vector3.one));
        }

        internal void ApplyRecord(DeathRecord r)
        {
            Zdo.Set(K_Init, true);
            Zdo.Set(K_Name, r.Name);
            Zdo.Set(K_Model, r.Model);
            Zdo.Set(K_Hair, r.Hair);
            Zdo.Set(K_Beard, r.Beard);
            Zdo.Set(K_Skin, r.Skin);
            Zdo.Set(K_HairColor, r.HairColor);
            Zdo.Set(K_Owner, r.OwnerId);
            Zdo.Set(K_OwnerName, r.OwnerName);
            Zdo.Set(K_Job, r.Job);
            Zdo.Set(K_HasHome, r.HasHome);
            Zdo.Set(K_Home, r.Home);
            Zdo.Set(K_Mode, (int)(r.HasHome ? Mode.Work : Mode.Follow));
        }

        internal DeathRecord ToRecord()
        {
            return new DeathRecord
            {
                Name = VName,
                Model = Zdo.GetInt(K_Model, 0),
                Hair = Zdo.GetString(K_Hair, ""),
                Beard = Zdo.GetString(K_Beard, ""),
                Skin = Zdo.GetVec3(K_Skin, Vector3.one),
                HairColor = Zdo.GetVec3(K_HairColor, Vector3.one),
                Job = (int)Job,
                HasHome = HasHome,
                Home = HomePos,
                OwnerId = OwnerId,
                OwnerName = OwnerName
            };
        }

        // ---------- interaction ----------

        public static Villager FromHover(Player p)
        {
            GameObject h = p.GetHoverObject();
            return h ? h.GetComponentInParent<Villager>() : null;
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid) return false;
            Player p = user as Player;
            if (p == null) return false;

            if (CurrentMode == Mode.Wild)
            {
                if (!alt) TryHireWithCoins(p);
                return true;
            }
            // Traders and repairers serve anyone who walks up, not only their owner.
            if (!alt && CurrentMode == Mode.Work && Job == JobType.Trader)
            {
                TraderShop.Open(this, p);
                return true;
            }
            if (!alt && CurrentMode == Mode.Work && Job == JobType.Repairer)
            {
                int fixedCount = RepairUtil.RepairInventory(p.GetInventory(), Center, Radius);
                p.Message(MessageHud.MessageType.Center, fixedCount > 0
                    ? $"{VName} repaired {fixedCount} item{(fixedCount == 1 ? "" : "s")}"
                    : $"{VName} found nothing they can repair here");
                return true;
            }
            if (!IsMine(p))
            {
                p.Message(MessageHud.MessageType.Center, $"{VName} works for {OwnerName}");
                return true;
            }
            if (alt)
            {
                RequestNextMode(p);
                return true;
            }
            return m_pack.Interact(user, false, false);
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            Player p = user as Player;
            if (p == null || item == null || !IsValid) return false;
            if (CurrentMode == Mode.Wild && ItemUtil.IsFood(item))
            {
                TryHireWithFood(p, item);
                return true;
            }
            if (CurrentMode == Mode.Work && Job == JobType.Trader)
            {
                TraderMarket.UseItemOn(this, p, item);
                return true;
            }
            return false;
        }

        private bool CanLeadMore(Player p)
        {
            int following = Instances.Count(v => v != this && v.IsValid && v.OwnerId == p.GetPlayerID() && v.CurrentMode == Mode.Follow);
            return following < VillagerConfig.MaxFollowers.Value;
        }

        private void TryHireWithCoins(Player p)
        {
            int cost = VillagerConfig.HireCoinCost.Value;
            if (!CanLeadMore(p))
            {
                p.Message(MessageHud.MessageType.Center, $"You already lead {VillagerConfig.MaxFollowers.Value} villagers. Settle one at a banner first.");
                return;
            }
            Inventory inv = p.GetInventory();
            if (inv.CountItems("$item_coins") < cost)
            {
                p.Message(MessageHud.MessageType.Center, $"{VName} wants {cost} coins, or {VillagerConfig.HireFoodAmount.Value} of one food.");
                return;
            }
            inv.RemoveItem("$item_coins", cost);
            Hire(p);
        }

        private void TryHireWithFood(Player p, ItemDrop.ItemData food)
        {
            int need = VillagerConfig.HireFoodAmount.Value;
            if (!CanLeadMore(p))
            {
                p.Message(MessageHud.MessageType.Center, $"You already lead {VillagerConfig.MaxFollowers.Value} villagers. Settle one at a banner first.");
                return;
            }
            Inventory inv = p.GetInventory();
            string name = food.m_shared.m_name;
            if (inv.CountItems(name) < need)
            {
                p.Message(MessageHud.MessageType.Center, $"{VName} wants {need} of that food.");
                return;
            }
            inv.RemoveItem(name, need);
            Hire(p);
        }

        private void Hire(Player p)
        {
            m_nview.InvokeRPC("VLG_Hire", p.GetPlayerID(), p.GetPlayerName());
            p.Message(MessageHud.MessageType.Center, $"{VName} joins you");
        }

        private void RPC_Hire(long sender, long playerId, string playerName)
        {
            if (!m_nview.IsOwner() || CurrentMode != Mode.Wild) return;
            Zdo.Set(K_Owner, playerId);
            Zdo.Set(K_OwnerName, playerName);
            Zdo.Set(K_Mode, (int)Mode.Follow);
            ApplyModeToAI();
        }

        private void RequestNextMode(Player p)
        {
            Mode next = CurrentMode == Mode.Follow ? Mode.Wait : CurrentMode == Mode.Wait ? Mode.Work : Mode.Follow;
            Vector3 home = Vector3.zero;

            if (next == Mode.Work)
            {
                SettlementBanner banner = SettlementBanner.FindCovering(transform.position);
                if (banner == null)
                {
                    p.Message(MessageHud.MessageType.Center, $"{VName} needs to stand inside a settlement banner's area to work");
                    next = Mode.Follow;
                }
                else home = banner.transform.position;
            }
            if (next == Mode.Follow && !CanLeadMore(p))
            {
                p.Message(MessageHud.MessageType.Center, $"You already lead {VillagerConfig.MaxFollowers.Value} villagers");
                next = Mode.Wait;
            }

            m_nview.InvokeRPC("VLG_SetMode", (int)next, home);
            string msg = next == Mode.Follow ? "follows you"
                : next == Mode.Wait ? "waits here"
                : $"works at the settlement as {JobName(Job)}";
            p.Message(MessageHud.MessageType.Center, $"{VName} {msg}");
        }

        internal void RequestNextJob(Player p)
        {
            if (!IsMine(p) || CurrentMode == Mode.Wild) return;
            int next = ((int)Job + 1) % JobCount;
            m_nview.InvokeRPC("VLG_SetJob", next);
            string extra = CurrentMode == Mode.Work ? "" : " (starts when set to Work at a banner)";
            p.Message(MessageHud.MessageType.Center, $"{VName} is now a {JobName((JobType)next)}{extra}");
        }

        private void RPC_SetMode(long sender, int mode, Vector3 home)
        {
            if (!m_nview.IsOwner()) return;
            Zdo.Set(K_Mode, mode);
            if ((Mode)mode == Mode.Work)
            {
                Zdo.Set(K_HasHome, true);
                Zdo.Set(K_Home, home);
            }
            m_job = null;
            ApplyModeToAI();
        }

        /// <summary>Called on the buyer's game; the coins appear in the villager's pack on the villager's owner.</summary>
        internal void SendTradeIncome(int coins)
        {
            if (IsValid && coins > 0) m_nview.InvokeRPC("VLG_TradeIncome", coins);
        }

        private void RPC_TradeIncome(long sender, int coins)
        {
            if (!m_nview.IsOwner() || coins <= 0) return;
            ItemUtil.Add(Pack, "Coins", coins);
        }

        internal void RequestRepair(Vector3 center, float radius)
        {
            if (IsValid) m_nview.InvokeRPC("VLG_Repair", center, radius);
        }

        private void RPC_Repair(long sender, Vector3 center, float radius)
        {
            if (!m_nview.IsOwner()) return;
            RepairUtil.RepairInventory(Pack, center, radius);
        }

        private void RPC_SetJob(long sender, int job)
        {
            if (!m_nview.IsOwner()) return;
            Zdo.Set(K_Job, job);
            m_job = null;
            SetStatus("");
            ApplyModeToAI();
        }

        internal void ApplyModeToAI()
        {
            if (!m_nview.IsOwner()) return;
            switch (CurrentMode)
            {
                case Mode.Wild:
                    m_ai.SetFollowTarget(null);
                    m_ai.m_randomMoveRange = 20f;
                    break;
                case Mode.Follow:
                    Player owner = FindOwnerPlayer();
                    m_ai.SetFollowTarget(owner ? owner.gameObject : null);
                    m_ai.ResetPatrolPoint();
                    break;
                case Mode.Wait:
                    m_ai.SetFollowTarget(null);
                    m_ai.SetPatrolPoint();
                    m_ai.m_randomMoveRange = 2f;
                    break;
                case Mode.Work:
                    m_ai.SetFollowTarget(null);
                    m_ai.SetPatrolPoint(HomePos);
                    m_ai.m_randomMoveRange = Mathf.Min(Radius * 0.5f, 12f);
                    break;
            }
        }

        private Player FindOwnerPlayer()
        {
            long id = OwnerId;
            foreach (Player p in Player.GetAllPlayers())
                if (p && p.GetPlayerID() == id) return p;
            return null;
        }

        public static void RecallAll(Player p)
        {
            int n = 0;
            foreach (Villager v in Instances.ToList())
            {
                if (!v.IsMine(p) || v.CurrentMode != Mode.Follow) continue;
                if (Vector3.Distance(v.transform.position, p.transform.position) < 12f) continue;
                v.m_nview.ClaimOwnership();
                Vector3 pos = p.transform.position - p.transform.forward * 2f + Random.insideUnitSphere * 1.5f;
                pos.y = p.transform.position.y + 0.5f;
                v.transform.position = pos;
                Rigidbody body = v.GetComponent<Rigidbody>();
                if (body) body.position = pos;
                v.ApplyModeToAI();
                n++;
            }
            p.Message(MessageHud.MessageType.TopLeft, n > 0 ? $"Called {n} villager{(n == 1 ? "" : "s")} to you" : "Your followers are already here");
        }

        // ---------- hover text ----------

        public string GetHoverText()
        {
            if (!IsValid) return "";
            var sb = new StringBuilder();
            sb.Append(VName);
            if (CurrentMode == Mode.Wild)
            {
                sb.Append("\n<color=#bbbbbb>Wandering villager</color>");
                sb.Append($"\n[<color=yellow><b>$KEY_Use</b></color>] Hire for {VillagerConfig.HireCoinCost.Value} coins");
                sb.Append($"\nOr use {VillagerConfig.HireFoodAmount.Value} of one food on them");
                return Localization.instance.Localize(sb.ToString());
            }

            sb.Append($" <color=#bbbbbb>({ModeLabel()})</color>");
            if (CurrentMode == Mode.Work)
            {
                string status = Status;
                sb.Append($"\n{JobName(Job)}{(status.Length > 0 ? ": " + status : "")}");
            }
            sb.Append($"\n{m_humanoid.GetHealth():0}/{m_humanoid.GetMaxHealth():0} health");
            sb.Append($"\nFood: {m_food.Describe()}");

            Player local = Player.m_localPlayer;
            bool serving = CurrentMode == Mode.Work && (Job == JobType.Trader || Job == JobType.Repairer);
            if (serving)
                sb.Append(Job == JobType.Trader
                    ? "\n[<color=yellow><b>$KEY_Use</b></color>] Buy\nUse an item on them to sell it"
                    : "\n[<color=yellow><b>$KEY_Use</b></color>] Repair your gear");
            if (IsMine(local))
            {
                if (serving) sb.Append("\n<color=#bbbbbb>Change their job to open their pack</color>");
                else sb.Append("\n[<color=yellow><b>$KEY_Use</b></color>] Open pack");
                sb.Append("\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] Follow, wait or work");
                sb.Append($"\n[<color=yellow><b>{VillagerConfig.JobKey.Value}</b></color>] Change job");
            }
            else sb.Append($"\nWorks for {OwnerName}");
            return Localization.instance.Localize(sb.ToString());
        }

        private string ModeLabel()
        {
            switch (CurrentMode)
            {
                case Mode.Follow: return "following";
                case Mode.Wait: return "waiting";
                case Mode.Work: return "working";
                default: return "wandering";
            }
        }

        public static string JobName(JobType j)
        {
            switch (j)
            {
                case JobType.Woodcutter: return "Woodcutter";
                case JobType.Miner: return "Miner";
                case JobType.Gatherer: return "Gatherer";
                case JobType.Stoker: return "Stoker";
                case JobType.Trader: return "Trader";
                case JobType.Farmer: return "Farmer";
                case JobType.Cook: return "Cook";
                case JobType.Repairer: return "Repairer";
                default: return "Guard";
            }
        }

        internal void SetStatus(string s)
        {
            if (Zdo.GetString(K_Status, "") == s) return;
            Zdo.Set(K_Status, s);
            VLog.Job(this, "status", "status: " + (s.Length > 0 ? s : "(none)"));
        }

        // ---------- gear ----------

        private void ValidateEquipment()
        {
            Inventory inv = Pack;
            var slots = new[] { m_humanoid.m_rightItem, m_humanoid.m_leftItem, m_humanoid.m_chestItem, m_humanoid.m_legItem,
                                m_humanoid.m_helmetItem, m_humanoid.m_shoulderItem, m_humanoid.m_utilityItem, m_humanoid.m_ammoItem };
            foreach (ItemDrop.ItemData it in slots)
                if (it != null && !inv.ContainsItem(it)) m_humanoid.UnequipItem(it, false);
        }

        internal bool HoldingJobTool => CurrentMode == Mode.Work && m_job != null && m_job.HoldsTool;

        internal void EquipBest()
        {
            if (!m_nview.IsOwner()) return;
            List<ItemDrop.ItemData> items = Pack.GetAllItems();
            if (!HoldingJobTool) GearUtil.EquipBestWeapon(m_humanoid, items);
            GearUtil.EquipBestArmor(m_humanoid, items);
        }

        /// <summary>Equips the item with the best positive score. False if none scores above zero.</summary>
        internal bool EquipTool(System.Func<ItemDrop.ItemData, float> score)
        {
            ItemDrop.ItemData best = null;
            float bestScore = 0f;
            foreach (ItemDrop.ItemData it in Pack.GetAllItems())
            {
                if (it.m_shared.m_useDurability && it.m_durability <= 0f) continue;
                float s = score(it);
                if (s > bestScore) { bestScore = s; best = it; }
            }
            if (best == null) return false;
            if (!m_humanoid.IsItemEquiped(best)) m_humanoid.EquipItem(best, false);
            return true;
        }

        // ---------- work helpers used by jobs ----------

        internal bool PackNearlyFull()
        {
            Inventory inv = Pack;
            return inv.GetEmptySlots() <= 1 || inv.GetTotalWeight() >= VillagerConfig.MaxCarryWeight.Value;
        }

        internal bool HasItems(System.Func<ItemDrop.ItemData, bool> pred)
        {
            return Pack.GetAllItems().Any(it => !it.m_equipped && pred(it));
        }

        internal bool MoveTo(Vector3 pos, float dist, float dt) => m_ai.MoveTo(dt, pos, dist, false);

        internal void StopMoving() => m_ai.StopMoving();

        internal void SwingAt(Vector3 point)
        {
            m_ai.LookAt(point);
            Vector3 dir = point - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, dir) > 20f) return;
            if (!m_humanoid.InAttack()) m_humanoid.StartAttack(null, false);
        }

        internal float Reach()
        {
            ItemDrop.ItemData w = m_humanoid.GetCurrentWeapon();
            float range = w != null && w.m_shared.m_attack != null ? w.m_shared.m_attack.m_attackRange : 1.5f;
            return Mathf.Clamp(range, 1.2f, 2.5f);
        }

        internal bool TryPickup(ItemDrop drop)
        {
            if (drop == null || !drop.m_nview || !drop.m_nview.IsValid()) return false;
            if (!drop.CanPickup(false))
            {
                drop.RequestOwn();
                return false;
            }
            bool ok = m_humanoid.Pickup(drop.gameObject, false, false);
            VLog.Job(this, "pickup", ok ? $"picked up {drop.name}" : $"the game refused the pickup of {drop.name}");
            return ok;
        }

        internal void IdleNearHome(float dt)
        {
            Vector3 home = Center;
            if (Vector3.Distance(transform.position, home) > 8f) MoveTo(home, 5f, dt);
            else StopMoving();
        }

        // ---------- AI hook ----------

        /// <summary>
        /// Called from the MonsterAI.UpdateAI patch. Returns true to let the game's own AI run
        /// (fighting, following, idling), false when this villager is busy with its job.
        /// </summary>
        internal bool LetVanillaAIRun(float dt)
        {
            if (!IsValid || !m_nview.IsOwner()) return true;
            if (CurrentMode != Mode.Work || Job == JobType.Guard) return true;
            if (m_humanoid.IsDead()) return true;
            if (InCombat)
            {
                Character t = m_ai.GetTargetCreature();
                VLog.Job(this, "combat", $"not working: fighting {(t ? t.m_name : "nothing")} (alerted {m_ai.IsAlerted()})", 10f);
                return true;
            }

            m_enemyCheck -= dt;
            if (m_enemyCheck <= 0f)
            {
                m_enemyCheck = 1f;
                Character enemy = m_ai.FindEnemy();
                if (enemy != null)
                {
                    m_ai.m_targetCreature = enemy;
                    m_ai.SetAlerted(true);
                    return true;
                }
            }

            WorkTick(dt);
            return false;
        }

        private void WorkTick(float dt)
        {
            if (SettlementBanner.FindAtHome(HomePos) == null)
            {
                SetStatus("settlement banner is gone");
                IdleNearHome(dt);
                return;
            }

            if (VillagerConfig.WorkersNeedFood.Value && m_foodErrand.Needed())
            {
                if (m_foodErrand.Tick(dt)) return;
                if (m_food.IsHungry)
                {
                    VLog.Job(this, "hungry", "not working: out of food and none in the settlement chests", 30f);
                    SetStatus("hungry, no food in the chests");
                    IdleNearHome(dt);
                    return;
                }
            }

            if (m_job == null || m_job.Type != Job) m_job = VillagerJob.Create(this, Job);
            if (m_job == null) { IdleNearHome(dt); return; }
            m_job.Tick(dt);
        }

        // ---------- death ----------

        private void OnDeath()
        {
            if (!IsValid || CurrentMode == Mode.Wild) return;
            Inventory inv = Pack;
            m_humanoid.UnequipAllItems();

            if (inv.NrOfItems() > 0)
            {
                GameObject prefab = ZNetScene.instance.GetPrefab("Player_tombstone");
                if (prefab)
                {
                    GameObject tomb = Instantiate(prefab, transform.position + Vector3.up, transform.rotation);
                    tomb.GetComponent<Container>().GetInventory().MoveInventoryToGrave(inv);
                    tomb.GetComponent<TombStone>().Setup(VName, OwnerId);
                }
            }

            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, Respawner.RpcName, OwnerId, ToRecord().Serialize());
        }
    }
}
