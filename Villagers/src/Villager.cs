using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Villagers
{
    public class Villager : MonoBehaviour, Interactable
    {
        public enum Mode { Wild = 0, Follow = 1, Wait = 2, Work = 3 }
        public enum JobType { Guard = 0, Woodcutter = 1, Miner = 2, Gatherer = 3, Stoker = 4, Trader = 5, Farmer = 6, Cook = 7, Repairer = 8, Blacksmith = 9, Hunter = 10, Fisher = 11, Keeper = 12, Brewer = 13, Steward = 14, Healer = 15 } // 0.19.0: hunter and fisher; 0.22.0: animal keeper; 0.25.0: brewer
        public const int JobCount = 16; // 0.58.0: steward; 0.73.0: healer

        public static readonly List<Villager> Instances = new List<Villager>();

        // Saved values (on the villager's ZDO)
        private static readonly int K_Init = "vlg_init".GetStableHashCode();
        internal static readonly int K_Name = "vlg_name".GetStableHashCode();
        internal static readonly int K_Owner = "vlg_owner".GetStableHashCode();
        private static readonly int K_OwnerName = "vlg_ownername".GetStableHashCode();
        internal static readonly int K_Mode = "vlg_mode".GetStableHashCode();
        internal static readonly int K_Job = "vlg_job".GetStableHashCode();
        internal static readonly int K_HasHome = "vlg_hashome".GetStableHashCode();
        internal static readonly int K_Home = "vlg_home".GetStableHashCode();
        private static readonly int K_Model = "vlg_model".GetStableHashCode();
        private static readonly int K_Hair = "vlg_hair".GetStableHashCode();
        private static readonly int K_Beard = "vlg_beard".GetStableHashCode();
        private static readonly int K_Skin = "vlg_skin".GetStableHashCode();
        private static readonly int K_HairColor = "vlg_haircolor".GetStableHashCode();
        internal static readonly int K_Status = "vlg_status".GetStableHashCode();
        private const string K_Pack = "vlg_pack";          // link to the pack object (phase 1)
        private static readonly int K_CoinsDue = "vlg_coinsdue".GetStableHashCode();  // trade coins waiting while the pack is open
        internal const string K_Job2 = "vlg_job2";           // second and third jobs (phase 3), -1 = none
        internal const string K_Job3 = "vlg_job3";

        internal ZNetView m_nview;
        internal Humanoid m_humanoid;
        internal MonsterAI m_ai;
        internal Container m_legacyPack;   // the built-in pack: wanderers carry their things here until hired
        private VillagerPack m_packObj;    // a hired villager's own pack object
        private Inventory m_hookedInv;
        private Inventory m_placeholder;
        private float m_packCheck;
        private bool m_packWasReady;
        private int m_packMissing;
        private long m_lastOwnerSeen = -1L;
        internal int m_ownerChanges;
        private VisEquipment m_vis;
        internal VillagerFood m_food;
        internal Pose m_pose;            // 0.7.1: lying in bed, sitting on chairs
        internal CombatDriver m_combat;  // phase 6: player-like fighting
        internal PatrolWalker m_patrol;  // phase 6: guard patrol routes

        private VillagerJob m_job;
        internal FoodErrand m_foodErrand;
        internal PickupErrand m_pickupErrand; // 0.96.0
        internal RequestErrand m_requestErrand; // 0.100.3
        internal Mover m_mover;
        internal Brain m_brain;
        internal JobScheduler m_scheduler;
        private float m_slowTick;
        private float m_equipTimer;
        private bool m_looksDirty;   // 0.32.0: write worn gear again (see GearLooks)
        private float m_looksTimer;
        private float m_logTimer;    // 0.33.0
        private bool m_packDirty;
        private bool m_wasOwner;

        // ---------- basic properties ----------

        internal ZDO Zdo => m_nview.GetZDO();
        public bool IsValid => m_nview != null && m_nview.IsValid();
        public string VName => IsValid ? Zdo.GetString(K_Name, "Villager") : "Villager";
        /// <summary>0.70.0: the byname they've earned ("the Unbroken"), or empty.</summary>
        public string Byname => IsValid ? Zdo.GetString(Bynames.K_Byname, "") : "";
        /// <summary>0.70.0: name and byname: "Sigrid the Unbroken".</summary>
        public string FullName { get { string b = Byname; return string.IsNullOrEmpty(b) ? VName : VName + " " + b; } }
        public long OwnerId { get { Fresh(); return m_ownerC; } }
        public string OwnerName => Zdo.GetString(K_OwnerName, "someone");
        public Mode CurrentMode { get { Fresh(); return m_modeC; } }
        public JobType Job { get { Fresh(); return m_jobC; } }

        // 0.98.1: owner, mode and job are asked for all the time (often for every villager in a loop); they're read
        // from the saved data again only when that has changed (the game counts every change, here or sent to us).
        private ZDO m_cacheZdo;
        private uint m_cacheRev;
        private long m_ownerC;
        private Mode m_modeC;
        private JobType m_jobC;
        private readonly List<JobType> m_jobsC = new List<JobType>(3);
        private static readonly string[] s_jobKeys = { K_Job2, K_Job3 };

        private void Fresh()
        {
            ZDO z = Zdo;
            if (ReferenceEquals(z, m_cacheZdo) && z.DataRevision == m_cacheRev) return;
            m_ownerC = z.GetLong(K_Owner, 0L);
            m_modeC = (Mode)z.GetInt(K_Mode, 0);
            m_jobC = Choosable(z.GetInt(K_Job, 0));
            // 0.102.5: the job list too, into one list kept for this villager, so asking for it makes nothing new.
            m_jobsC.Clear();
            m_jobsC.Add(m_jobC);
            for (int i = 0; i < s_jobKeys.Length; i++)
            {
                int j = z.GetInt(s_jobKeys[i], -1);
                if (j >= 0 && j < JobCount && !m_jobsC.Contains(Choosable(j))) m_jobsC.Add(Choosable(j)); // 0.83.0: folded jobs
            }
            m_cacheZdo = z;
            m_cacheRev = z.DataRevision;
        }

        /// <summary>
        /// Healer, Repairer and Stoker are parts of other jobs, not jobs of their own: the Steward heals and repairs, and
        /// the Blacksmith keeps the fires fed. As a villager's job, each reads as the job it's part of.
        /// </summary>
        internal static JobType Choosable(int j) =>
            j == (int)JobType.Healer || j == (int)JobType.Repairer ? JobType.Steward : j == (int)JobType.Stoker ? JobType.Blacksmith : (JobType)j;

        /// <summary>The jobs offered in lists and pickers (none of the parts).</summary>
        internal static bool Offered(int j) => j >= 0 && j < JobCount && (int)Choosable(j) == j;

        /// <summary>Main job first, then the second and third jobs if set (phase 3).
        /// 0.102.5: the same list each time, read again only when the saved data changes; read it, never change it.</summary>
        public List<JobType> JobList
        {
            get
            {
                if (!IsValid) return new List<JobType> { Job };
                Fresh();
                return m_jobsC;
            }
        }

        /// <summary>The job being done right now: the scheduler's pick when there's more than one.</summary>
        public JobType ActiveJob
        {
            get
            {
                List<JobType> jobs = JobList;
                int a = IsValid ? Zdo.GetInt(JobScheduler.K_Active, -1) : -1;
                return a >= 0 && jobs.Contains((JobType)a) ? (JobType)a : jobs[0];
            }
        }

        internal bool IsRunHere => IsValid && m_nview.IsOwner();

        /// <summary>When the current job ran out of things to do (-1 while busy). Read by the scheduler.</summary>
        internal float IdleSince = -1f;
        /// <summary>0.49.0: where villager_goto sent them (this game only, not saved).</summary>
        internal Vector3? TestGoal;
        /// <summary>The last element it was hurt by, and when (for picking a resistance mead). Phase 4.</summary>
        internal HitData.DamageType LastElement;
        internal float LastElementAt = -100f;
        internal float m_reqTimer = 5f; // 0.29.0: next look at what it needs (Requests)
        private float m_houseTimer = 5f;
        public bool HasHome => Zdo.GetBool(K_HasHome, false);
        public Vector3 HomePos => Zdo.GetVec3(K_Home, transform.position);
        public string Status => m_statusLocal != null && m_nview.IsOwner() ? m_statusLocal : Zdo.GetString(K_Status, "");
        /// <summary>True once the villager has its own pack object (hired villagers).</summary>
        public bool HasPackLink => IsValid && !ZdoLinks.Get(Zdo, K_Pack).IsNone();

        /// <summary>
        /// The pack can be used by this game right now: it's loaded, this game runs it, and nobody has it open.
        /// Everything that takes from or adds to the pack waits while this is false.
        /// </summary>
        public bool PackReady => !HasPackLink || (m_packObj != null && m_packObj.OwnedHere && !m_packObj.IsOpen);

        /// <summary>The villager's things. While the pack isn't ready this is an empty stand-in, so nothing is lost.</summary>
        public Inventory Pack
        {
            get
            {
                if (!HasPackLink) return m_legacyPack.GetInventory();
                if (PackReady) return m_packObj.Inventory;
                return m_placeholder ?? (m_placeholder = new Inventory("Pack", null, 8, 4));
            }
        }
        public bool PackOpen => m_packObj != null && m_packObj.IsOpen;
        public Vector3 Center => HasHome ? HomePos : transform.position;
        public float Radius => VillagerConfig.SettlementRadius.Value;
        public bool InCombat => m_ai.GetTargetCreature() != null || m_ai.IsAlerted() || (m_combat != null && m_combat.Target != null);
        public bool IsDown => KnockOut.IsDown(this);   // phase 6: knocked out

        public bool IsMine(Player p) => p != null && IsValid && OwnerId == p.GetPlayerID();

        // ---------- lifecycle ----------

        private void Awake()
        {
            // 0.98.1: villagers loaded on the same frame don't all do their once-a-second checks on the same frame.
            m_packCheck = UnityEngine.Random.Range(0f, 1f);
            m_slowTick = UnityEngine.Random.Range(0f, 1f);
            // 0.104.1: the chores on longer timers fall on different slow ticks of each 10 s (looks at 3 and 8, houses at
            // 5, gear at 7, the work log, wages and needs at 9), so no single tick of a villager does them all at once.
            m_looksTimer = 2f;
            m_equipTimer = 3f;
            m_logTimer = 1f;
            m_nview = GetComponent<ZNetView>();
            m_humanoid = GetComponent<Humanoid>();
            m_ai = GetComponent<MonsterAI>();
            m_vis = GetComponent<VisEquipment>();
            m_legacyPack = GetComponentInChildren<Container>(true);
            m_food = new VillagerFood(this);
            m_pose = new Pose(this);
            m_combat = new CombatDriver(this);
            m_patrol = new PatrolWalker(this);
            m_foodErrand = new FoodErrand(this);
            m_pickupErrand = new PickupErrand(this);
            m_requestErrand = new RequestErrand(this); // 0.100.3
            m_mover = new Mover(this, m_ai, m_humanoid);
            m_brain = new Brain(this);
            m_scheduler = new JobScheduler(this);

            if (m_nview == null || m_nview.GetZDO() == null) return;
            Instances.Add(this);

            m_nview.Register<long, string>("VLG_Hire", RPC_Hire);
            m_nview.Register<long, int>("VLG_QuestStart", (s, id, n) => Errands.RPC_Start(this, id, n)); // 0.24.0
            m_nview.Register<int>("VLG_QuestGive", (s, n) => Errands.RPC_Give(this, n));                 // 0.24.0
            m_nview.Register<int, Vector3>("VLG_SetMode", RPC_SetMode);
            m_nview.Register<int>("VLG_SetJob", RPC_SetJob);
            m_nview.Register<Vector3, long, Vector3>(Expedition.EscortRpc, (s, camp, back, board) => Expedition.RPC_Escort(this, camp, back, board));
            m_nview.Register<string, string>(GearChoice.Rpc, (s, what, prefab) => GearChoice.RPC_Set(this, what, prefab)); // 0.79.0
            m_nview.Register<int>(Wages.PaidRpc, (s, n) => Wages.RPC_Paid(this, n)); // 0.58.0: the steward pays in person
            m_nview.Register<float>(Needs.CheerRpc, (s, n) => Needs.RPC_Cheer(this, n)); // 0.60.0: a finished quest
            m_nview.Register(Bynames.RaidedRpc, s => Bynames.RPC_Raided(this));          // 0.70.0: stood through a raid
            m_nview.Register<string>(Emotes.Rpc, (s, e) => Emotes.RPC_Play(this, e));      // 0.71.0
            m_nview.Register<float>(HealerJob.HealRpc, (s, hp) => HealerJob.RPC_Heal(this, hp)); // 0.73.0
            m_nview.Register<int, int>("VLG_SetExtraJob", RPC_SetExtraJob);
            m_nview.Register<int>("VLG_TradeIncome", RPC_TradeIncome);
            m_nview.Register<Vector3, float>("VLG_Repair", RPC_Repair);
            m_nview.Register<long, long>("VLG_SetBed", RPC_SetBed);
            m_nview.Register<long, long>("VLG_SetSeat", RPC_SetSeat);
            m_nview.Register<string, string>("VLG_TraderSold", RPC_TraderSold);
            m_nview.Register<int>("VLG_SetRole", RPC_SetRole);
            m_nview.Register<string>("VLG_SetPatrol", RPC_SetPatrol);
            m_nview.Register<int>("VLG_SetShift", RPC_SetShift);
            m_nview.Register<string>("VLG_Revive", RPC_Revive);
            m_nview.Register<int, long, long, Vector3>("VLG_Command", RPC_Command);
            m_nview.Register<string, int>("VLG_SetOrder", RPC_SetOrder);
            m_nview.Register<int>(Petition.Rpc, (s, yes) => Petition.RPC_Answer(this, yes)); // 0.100.3
            m_nview.Register<ZPackage>("VLG_Give", RPC_Give); // 0.29.0: an item brought by a worker another game runs
            m_nview.Register<int, string>(QuickSlots.Rpc, (sender, slot, prefab) => QuickSlots.RPC_Set(this, sender, slot, prefab)); // 0.31.0
            // 0.33.0: the villager panel's work log, gear choices and hire price
            m_nview.Register<string, int>(WorkLog.Rpc, (sender, key, n) => { if (m_nview.IsOwner()) WorkLog.Add(this, key, n); });
            m_nview.Register<int, string>(GearLocks.Rpc, RPC_SetLock);
            m_nview.Register<int, string>(Wages.HiredRpc, (sender, price, what) => { if (m_nview.IsOwner()) Wages.Hired(Zdo, price, what); });
            Leveling.Register(this); // 0.20.0: experience from hits that land on another game
            m_nview.Register(JobReport.AskRpc, sender => JobReport.RPC_Ask(this, sender));                                  // 0.41.0
            m_nview.Register<string>(Speech.SayRpc, (sender, text) => Speech.RPC_Say(this, text));                         // 0.44.0
            m_nview.Register<string, string>(JobReport.InfoRpc, (sender, text, line) => JobReport.RPC_Info(this, sender, text, line)); // 0.41.0
            m_nview.Register<int>("VLG_SetLevel", (sender, level) => Leveling.Set(this, level));   // phase 9: hold back, formation   // phase 8: orders from the panel and the wheel
            m_humanoid.m_onDeath += OnDeath;
        }

        private void OnDestroy()
        {
            Instances.Remove(this);
            KnockOut.Forget(this);
            GameRules.Track(m_humanoid, false);
            if (m_pose != null && m_pose.Active) m_pose.Release(false);
        }

        // 0.7.1: keeps a sleeping or seated villager on its bed or chair (only on the game that runs it).
        private void LateUpdate()
        {
            if (m_pose != null && m_pose.Active) m_pose.LateTick();
            else if (m_landHoldUntil > 0f) HoldForGround(); // 0.53.0
        }

        // 0.53.0: after a teleport (a dungeon door, a portal, a recall) the villager hangs where it was put until there is
        // ground under it, so it can't fall through a dungeon floor that hasn't loaded yet and vanish.
        private float m_landHoldUntil;
        private bool m_landHolding;

        internal void HoldUntilLanded(float seconds)
        {
            if (!VillagerConfig.LandingHold.Value) return;
            m_landHoldUntil = Time.time + seconds;
        }

        private void HoldForGround()
        {
            Rigidbody body = m_humanoid != null ? m_humanoid.m_body : null;
            if (body == null || !IsRunHere) { m_landHoldUntil = 0f; return; }
            bool ground = Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, 3.5f, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            if (ground || Time.time > m_landHoldUntil)
            {
                if (m_landHolding) body.useGravity = true;
                m_landHolding = false;
                m_landHoldUntil = 0f;
                return;
            }
            m_landHolding = true;
            body.useGravity = false;
            body.linearVelocity = Vector3.zero;
        }

        private void Start()
        {
            if (!IsValid || m_legacyPack == null || m_legacyPack.GetInventory() == null) return;
            GameRules.UndoWorldModifiers(this, true); // 0.26.0: on every game, so nobody sees them grown
            GameRules.Track(m_humanoid, true); // 0.60.1: world modifiers' speed is undone while they walk
            Traits.ApplySpeed(this); // 0.59.0: nimble and clumsy
            if (m_ai != null) m_ai.m_pathAgentType = VillagerNavMesh.For(m_ai.m_pathAgentType); // 0.66.0: the game's AI on our map too

            // The villager fights and dresses from its pack, so both use the same inventory.
            // Wanderers use the built-in pack; a hired villager switches to its own pack object once it's loaded.
            Hook(m_legacyPack.GetInventory());

            if (m_nview.IsOwner() && !Zdo.GetBool(K_Init, false)) FirstTimeSetup();
            ApplyLooks();
            m_legacyPack.m_name = VName;

            if (m_nview.IsOwner())
            {
                TombReclaim.EnsureUid(Zdo); // 0.32.0
                m_looksDirty = true;
                foreach (ItemDrop.ItemData it in Pack.GetAllItems()) it.m_equipped = false;
                EquipBest();
                ApplyModeToAI();
                m_pose.ClearStale(); // saved mid-sleep: the routine lays them down again if it's still night
                m_wasOwner = true;
            }
        }

        private void Update()
        {
            long t0 = PerfMeter.Begin(); // 0.63.0
            LooksTick();
            if (m_statusLocal != null && IsValid)
            {
                if (!m_nview.IsOwner()) { m_statusLocal = null; m_statusPending = false; } // run elsewhere now
                else if (m_statusPending && Time.time >= m_statusSyncAt) SyncStatus();
            }
            UpdateInner();
            PerfMeter.End(PerfMeter.Slot.Villagers, t0, this);
        }

        private void UpdateInner()
        {
            if (!IsValid) return;
            if (Time.time >= m_houseAt) // 0.91.0: housekeeping four times a second, not every frame
            {
                m_houseAt = Time.time + 0.25f;
                TrackOwner();
                KnockOut.Track(this);
                GameRules.UndoWorldModifiers(this, false);
                if (VillagerConfig.PathSpeed.Value && m_nview.IsOwner()) // 0.92.0: what they're walking on, for UsefulPaths' speeds
                    PathSpeed = m_humanoid.IsOnGround() ? PathGround.SpeedOn(PathGround.Under(transform.position)) : PathSpeed;
                else PathSpeed = 1f;
            }
            bool owner = m_nview.IsOwner();
            if (!owner)
            {
                if (m_wasOwner) { m_wasOwner = false; m_food.ForgetCache(); m_pose.Release(false); m_combat.Reset(); }
                return;
            }
            if (!m_wasOwner)
            {
                // We just became the one simulating this villager.
                m_wasOwner = true;
                m_brain.Reset();
                m_scheduler.Reset();
                m_pose.ClearStale();
                ApplyLooks();
                EquipBest();
                ApplyModeToAI();
                m_looksDirty = true; // 0.32.0: this PC may hold stale names for their worn gear
            }
            if (m_humanoid.IsDead()) return;
            TrackFall();

            m_packCheck -= Time.deltaTime;
            if (m_packCheck <= 0f)
            {
                m_packCheck = 1f;
                UpdatePack();
            }

            m_slowTick += Time.deltaTime;
            if (m_slowTick >= 1f)
            {
                m_slowTick -= 1f;
                long ts = PerfMeter.Begin();
                SlowTick();
                PerfMeter.End(PerfMeter.Slot.SlowTick, ts);
            }
        }

        // ---------- falling (0.26.0) ----------
        // The game only gives players fall damage. Same rule here: from the highest point of a fall, every metre past 4
        // takes a sixteenth of 100 damage (20 m or more: 100). A jump of more than 30 m in one frame is a teleport, a
        // portal or a carry, not a fall, so it starts the count again, as do water and being knocked out.

        private float m_fallTop = float.NaN;
        private Vector3 m_lastPos;

        private void TrackFall()
        {
            Vector3 p = transform.position;
            bool jumped = (p - m_lastPos).sqrMagnitude > 900f;
            m_lastPos = p;
            if (!VillagerConfig.FallDamage.Value || jumped || m_humanoid.InWater() || KnockOut.IsDown(this) || m_pose.Active)
            {
                m_fallTop = float.NaN;
                return;
            }
            if (!m_humanoid.IsOnGround())
            {
                if (float.IsNaN(m_fallTop) || p.y > m_fallTop) m_fallTop = p.y;
                return;
            }
            if (float.IsNaN(m_fallTop)) return;
            float fall = m_fallTop - p.y;
            m_fallTop = float.NaN;
            if (fall <= 4f) return;
            var hit = new HitData();
            hit.m_damage.m_damage = Mathf.Clamp01((fall - 4f) / 16f) * 100f;
            hit.m_hitType = HitData.HitType.Fall;
            hit.m_point = p;
            hit.m_dir = Vector3.down;
            m_humanoid.Damage(hit);
            if (VLog.On) VLog.Job(this, "combat", $"fell {fall:0.0} m, {hit.m_damage.m_damage:0} damage", 1f);
        }

        private void SlowTick()
        {
            m_food.Tick(1f);
            Leveling.Tick(this); // 0.20.0: writes experience that has waited
            long tq = PerfMeter.Begin();
            Requests.OwnerTick(this); // 0.29.0: posts what it needs, every 20 s
            PerfMeter.End(PerfMeter.Slot.Requests, tq);

            m_houseTimer -= 1f;
            if (m_houseTimer <= 0f)
            {
                m_houseTimer = 10f;
                long th = PerfMeter.Begin();
                Houses.Tick(this);
                PerfMeter.End(PerfMeter.Slot.Houses, th);
            }

            long te = PerfMeter.Begin();
            if (m_packDirty && PackReady)
            {
                m_packDirty = false;
                // 0.99.0: the pack changes on every fetch and store; dress again only when its gear changed (or something
                // worn left it, or a new role or lock asked for it).
                int sig = GearSig();
                if (m_gearForce || sig != m_gearSig || WornMissing())
                {
                    m_gearForce = false;
                    m_gearSig = sig;
                    ValidateEquipment();
                    EquipBest();
                }
            }

            m_equipTimer += 1f;
            if (m_equipTimer >= 10f && !InCombat && PackReady)
            {
                m_equipTimer = 0f;
                EquipBest();
            }
            PerfMeter.End(PerfMeter.Slot.Equip, te);

            // 0.32.0: what they have equipped shows on their body, for everyone. Only with the pack ready
            // (before that they hold nothing and would show bare).
            m_looksTimer += 1f;
            if (PackReady && !m_packDirty && m_vis != null && (m_looksDirty || m_looksTimer >= 5f))
            {
                m_looksTimer = 0f;
                if (m_looksDirty || GearLooks.OutOfStep(m_vis, Zdo)) GearLooks.Force(m_humanoid, m_vis);
                m_looksDirty = false;
            }
            // 0.33.0: time at work, the work log and wages.
            if (CurrentMode == Mode.Work && m_brain != null && m_brain.ActiveName == "work") WorkLog.Add(this, "#worksec", 1);
            m_logTimer += 1f;
            if (m_logTimer >= 10f)
            {
                m_logTimer = 0f;
                WorkLog.Flush(this);
                Wages.Tick(this);
                Needs.Tick(this); // 0.58.0
                Bynames.Tick(this, m_brain != null && m_brain.ActiveName == "work", 10f); // 0.70.0
            }
            // 0.32.0: the pack carries the villager's id, so a tombstone it turns into later is still theirs.
            if (PackReady && m_packObj != null) m_packObj.SetVillagerUid(TombReclaim.EnsureUid(Zdo));

            if (CurrentMode == Mode.Follow)
            {
                Player owner = FindOwnerPlayer();
                GameObject want = owner ? owner.gameObject : null;
                if (m_ai.GetFollowTarget() != want) m_ai.SetFollowTarget(want);
            }
        }

        // ---------- who runs it ----------
        // The server decides who runs each villager (see Ownership.cs). A villager keeps everything that matters
        // in its saved data and its pack, so it can change hands at any time; it only has to pick its job target again.

        /// <summary>The server's last reason for who runs this villager, for villager_debug.</summary>
        public string RunnerWhy => IsValid ? Ownership.WhyFor(Zdo.m_uid) : "";
        public string RunnerLabel => IsValid ? Net.RunnerLabel(Zdo.GetOwner()) : "nobody";

        private void TrackOwner()
        {
            long owner = Zdo.GetOwner();
            if (owner == m_lastOwnerSeen) return;
            if (m_lastOwnerSeen != -1L)
            {
                m_ownerChanges++;
                if (VLog.On) VLog.Job(this, "owner", $"now run by {Net.RunnerLabel(owner)}");
            }
            m_lastOwnerSeen = owner;
        }

        // ---------- the pack ----------

        private static readonly System.Reflection.FieldInfo s_invField = HarmonyLib.AccessTools.Field(typeof(Humanoid), "m_inventory");

        private void Hook(Inventory inv)
        {
            if (inv == null || m_hookedInv == inv) return;
            m_hookedInv = inv;
            inv.m_onChanged += () => { if (m_hookedInv == inv) m_packDirty = true; };
            // m_inventory is readonly in the game's code, so set it through reflection (fix found in the first real build of 0.2.1).
            s_invField.SetValue(m_humanoid, inv);
            m_packDirty = true;
            m_gearForce = true;
        }

        /// <summary>Once a second on whoever runs the villager: finds, makes or waits for its pack.</summary>
        private void UpdatePack()
        {
            if (!HasPackLink)
            {
                if (CurrentMode != Mode.Wild) CreatePack();
                return;
            }

            if (m_packObj == null || !m_packObj.IsValid)
            {
                ZDOID id = ZdoLinks.Get(Zdo, K_Pack);
                m_packObj = Net.Find<VillagerPack>(id);
                if (m_packObj != null)
                {
                    m_packMissing = 0;
                    Hook(m_packObj.Inventory);
                }
                else if (ZDOMan.instance.GetZDO(id) == null && ++m_packMissing >= 30)
                {
                    // The pack has been gone for 30 seconds (not just loading). Make a new, empty one.
                    Plugin.Log.LogWarning($"{VName}'s pack is missing. Giving them a new, empty one.");
                    ZdoLinks.Clear(Zdo, K_Pack);
                    m_packMissing = 0;
                    return;
                }
            }

            bool ready = PackReady;
            if (ready && !m_packWasReady)
            {
                // Back in our hands (first load, or you closed it). Fix stale equip marks, then dress again.
                foreach (ItemDrop.ItemData it in Pack.GetAllItems())
                    if (it.m_equipped && !m_humanoid.IsItemEquiped(it)) it.m_equipped = false;
                m_packDirty = true;
                m_gearForce = true;
                int due = Zdo.GetInt(K_CoinsDue, 0);
                if (due > 0)
                {
                    ItemUtil.AddOrDrop(Pack, "Coins", due, transform.position); // 0.60.1: over 999 or a full pack no longer loses coins
                    Zdo.Set(K_CoinsDue, 0);
                }
                if (VLog.On) VLog.Job(this, "pack", "pack ready");
            }
            else if (!ready && m_packWasReady)
                { if (VLog.On) VLog.Job(this, "pack", m_packObj != null && m_packObj.IsOpen ? "pack opened by a player; waiting" : "pack not usable here; waiting"); }
            m_packWasReady = ready;
        }

        /// <summary>Gives a hired villager its own pack object and moves its things into it.</summary>
        private void CreatePack()
        {
            GameObject prefab = ZNetScene.instance.GetPrefab(VillagerPack.PrefabName);
            if (prefab == null) return;
            GameObject go = Instantiate(prefab, transform.position + Vector3.up, Quaternion.identity);
            VillagerPack vp = go.GetComponent<VillagerPack>();
            if (vp == null || !vp.IsValid) { Plugin.Log.LogError("The villager pack prefab is broken"); return; }
            vp.Link(this);
            ZdoLinks.Set(Zdo, K_Pack, vp.ZdoId);

            Inventory old = m_legacyPack.GetInventory();
            m_humanoid.UnequipAllItems();
            vp.Inventory.MoveAll(old);
            m_packObj = vp;
            Hook(vp.Inventory);
            m_packWasReady = false;
            if (VLog.On) VLog.Job(this, "pack", $"got its own pack object ({vp.Inventory.NrOfItems()} stacks moved in, {old.NrOfItems()} left behind)");
        }

        /// <summary>Opens the pack for you. The server hands the pack (not the villager) to your PC while it's open.</summary>
        private bool OpenPack(Player p)
        {
            if (!HasPackLink)
            {
                p.Message(MessageHud.MessageType.Center, $"{VName} is still packing their things. Try again in a moment.");
                return true;
            }
            if (m_packObj == null || !m_packObj.IsValid)
            {
                m_packObj = Net.Find<VillagerPack>(ZdoLinks.Get(Zdo, K_Pack));
            }
            if (m_packObj == null)
            {
                p.Message(MessageHud.MessageType.Center, $"{VName}'s pack hasn't loaded yet. Try again in a moment.");
                return true;
            }
            m_packObj.SetTitle(VName);
            return m_packObj.Container.Interact(p, false, false);
        }

        internal string PackLabel
        {
            get
            {
                if (!HasPackLink) return "built-in (not hired yet)";
                if (m_packObj == null || !m_packObj.IsValid)
                {
                    m_packObj = Net.Find<VillagerPack>(ZdoLinks.Get(Zdo, K_Pack));
                }
                if (m_packObj == null) return "not loaded here";
                return $"{(m_packObj.IsOpen ? "open" : "closed")}, run by {Net.RunnerLabel(m_packObj.Owner)}, {m_packObj.Inventory.NrOfItems()} stacks";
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
            // 0.23.0: a wanderer belongs to the biome they spawned in: its levels, gear and food (the hiring file).
            int tier = HiringConfig.TierAt(transform.position);
            Zdo.Set(K_Biome, tier);
            BiomeHire b = HiringConfig.Current.Tier(tier);
            Leveling.Init(this, b.LevelMin, b.LevelMax); // 0.20.0, by biome from 0.23.0
            GiveStarterItems(b);
            Errands.Pick(this, b); // 0.24.0
        }

        internal static readonly int K_Biome = "vlg_biome".GetStableHashCode(); // 0.23.0: tier of the biome a wanderer spawned in (0 Meadows .. 7 Deep North)

        /// <summary>0.23.0: the tier of the biome this villager came from (0, Meadows, if not known).</summary>
        internal int BiomeTier => IsValid ? Mathf.Clamp(Zdo.GetInt(K_Biome, 0), 0, HiringConfig.Ids.Length - 1) : 0;

        private void GiveStarterItems(BiomeHire b)
        {
            if (b.Weapons.Count > 0) ItemUtil.Add(Pack, b.Weapons[Random.Range(0, b.Weapons.Count)], 1);
            foreach (string armor in b.Armor)
                if (Random.Range(0, 100) < b.ArmorChance) ItemUtil.Add(Pack, armor, 1);
            foreach (var kv in b.Extras) ItemUtil.Add(Pack, kv.Key, kv.Value);
            foreach (var kv in b.Food) ItemUtil.Add(Pack, kv.Key, kv.Value);
        }

        private void ApplyLooks()
        {
            m_humanoid.m_hairItem = Zdo.GetString(K_Hair, "");
            m_humanoid.m_beardItem = Zdo.GetString(K_Beard, "");
            if (!m_nview.IsOwner() || m_vis == null) return;
            m_vis.SetModel(Zdo.GetInt(K_Model, 0));
            // VisEquipment takes item name hashes, not names.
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
            // Phase 3 packs the second and third jobs into the same number (older records have none).
            Zdo.Set(K_Job, r.Job % 16);
            Zdo.Set(K_Job2, (r.Job / 16) % 16 - 1);
            Zdo.Set(K_Job3, (r.Job / 256) % 16 - 1);
            int level = Leveling.Unpack(r.Job); // 0.20.0: older records carry no level
            if (level > 0) Zdo.Set(Leveling.K_Level, level);
            Zdo.Set(K_HasHome, r.HasHome);
            Zdo.Set(K_Home, r.Home);
            Zdo.Set(K_Mode, (int)(r.HasHome ? Mode.Work : Mode.Follow));
            // 0.32.0: the same id as before, and the tombstone to get back.
            if (r.Uid != 0L) Zdo.Set(TombReclaim.K_Uid, r.Uid);
            if (r.HasTomb) TombReclaim.Remember(Zdo, r.TombPos);
            Carry.Unpack(Zdo, r.Extra); // 0.33.0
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
                Job = (int)Job + 16 * (Zdo.GetInt(K_Job2, -1) + 1) + 256 * (Zdo.GetInt(K_Job3, -1) + 1) + Leveling.Pack(this),
                HasHome = HasHome,
                Home = HomePos,
                OwnerId = OwnerId,
                OwnerName = OwnerName,
                Uid = Zdo.GetLong(TombReclaim.K_Uid, 0L), // 0.32.0
                Extra = Carry.Pack(Zdo) // 0.33.0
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

            // Phase 6: anyone can help a knocked-out villager up; finishing a patrol route.
            if (IsDown && CurrentMode != Mode.Wild)
            {
                RequestRevive(p.GetPlayerName());
                return true;
            }
            if (Patrol.IsEditing(this) && IsMine(p))
            {
                Patrol.Finish(p);
                return true;
            }

            if (CurrentMode == Mode.Wild && Petition.Asking(this)) // 0.100.3: asking to join
            {
                Petition.Answer(this, p, !alt);
                return true;
            }
            if (CurrentMode == Mode.Wild)
            {
                if (!alt) TryHireWithCoins(p);
                else Errands.TakeOn(this, p); // 0.24.0
                return true;
            }
            // Traders and repairers serve anyone who walks up, not only their owner.
            if (!alt && CurrentMode == Mode.Work && Job == JobType.Trader)
            {
                TraderShop.Open(this, p);
                return true;
            }
            if (!alt && CurrentMode == Mode.Work && Job == JobType.Steward) // 0.83.0: the steward repairs now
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
            return OpenPack(p);
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            Player p = user as Player;
            if (p == null || item == null || !IsValid) return false;
            if (CurrentMode == Mode.Wild && Petition.Asking(this)) return false; // 0.100.3
            if (CurrentMode == Mode.Wild && Errands.TryGive(this, p, item)) return true; // 0.24.0: their errand
            if (CurrentMode == Mode.Wild && ItemUtil.IsFood(item))
            {
                if (HiringConfig.Current.HireWithFood) TryHireWithFood(p, item);
                else p.Message(MessageHud.MessageType.Center, $"{VName} wants coins, not food");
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
            int cost = Errands.Cost(this, p); // 0.24.0: by biome, less once their errand is done
            if (!CanLeadMore(p))
            {
                p.Message(MessageHud.MessageType.Center, $"You already lead {VillagerConfig.MaxFollowers.Value} villagers. Settle one at a settlement stone first.");
                return;
            }
            Inventory inv = p.GetInventory();
            if (inv.CountItems("$item_coins") < cost)
            {
                p.Message(MessageHud.MessageType.Center, HiringConfig.Current.HireWithFood
                    ? $"{VName} wants {cost} coins, or {VillagerConfig.HireFoodAmount.Value} of one food."
                    : $"{VName} wants {cost} coins.");
                return;
            }
            inv.RemoveItem("$item_coins", cost);
            Hire(p);
            m_nview.InvokeRPC(Wages.HiredRpc, cost, "coins"); // 0.33.0
        }

        private void TryHireWithFood(Player p, ItemDrop.ItemData food)
        {
            int need = VillagerConfig.HireFoodAmount.Value;
            if (!CanLeadMore(p))
            {
                p.Message(MessageHud.MessageType.Center, $"You already lead {VillagerConfig.MaxFollowers.Value} villagers. Settle one at a settlement stone first.");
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
            m_nview.InvokeRPC(Wages.HiredRpc, need, ItemUtil.PrefabName(food)); // 0.33.0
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
                    p.Message(MessageHud.MessageType.Center, $"{VName} needs to stand inside a settlement stone's area to work");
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
            while (!Offered(next)) next = (next + 1) % JobCount;
            m_nview.InvokeRPC("VLG_SetJob", next);
            string extra = CurrentMode == Mode.Work ? "" : " (starts when set to Work at a settlement stone)";
            p.Message(MessageHud.MessageType.Center, $"{VName} is now a {JobName((JobType)next)}{extra}");
        }

        /// <summary>Cycles the second (slot 2) or third (slot 3) job through none and the jobs that make things.</summary>
        internal void RequestExtraJob(Player p, int slot)
        {
            if (!IsMine(p) || CurrentMode == Mode.Wild) return;
            string key = slot == 3 ? K_Job3 : K_Job2;
            int cur = Zdo.GetInt(key, -1);
            JobType[] extras = JobScheduler.Extras;
            int idx = System.Array.IndexOf(extras, (JobType)cur);
            int next = cur < 0 || idx < 0 ? (int)extras[0] : (idx + 1 < extras.Length ? (int)extras[idx + 1] : -1);
            m_nview.InvokeRPC("VLG_SetExtraJob", slot, next);
            string which = slot == 3 ? "third" : "second";
            string extra = Extras(Job) ? "" : $" (only used while their main job is one that makes things, not {JobName(Job)})";
            p.Message(MessageHud.MessageType.Center, next < 0 ? $"{VName} has no {which} job" : $"{VName}'s {which} job: {JobName((JobType)next)}{extra}");
        }

        private static bool Extras(JobType j) => System.Array.IndexOf(JobScheduler.Extras, j) >= 0;

        private void RPC_SetExtraJob(long sender, int slot, int job)
        {
            if (!m_nview.IsOwner()) return;
            Zdo.Set(slot == 3 ? K_Job3 : K_Job2, job);
            m_scheduler.Reset();
            m_job = null;
        }

        /// <summary>
        /// 0.69.0: a stranger moving into a settlement (on the game that made them, after their first-time setup):
        /// belongs to the owner, works at the settlement stone at 'home', with this job. Nothing to pay.
        /// </summary>
        internal void JoinAsNewcomer(long owner, string ownerName, Vector3 home, JobType job)
        {
            if (!IsValid || !m_nview.IsOwner()) return;
            RPC_Hire(0L, owner, ownerName);
            Wages.Hired(Zdo, 0, "a free bed");
            Zdo.Set(K_Job, (int)job);
            RPC_SetMode(0L, (int)Mode.Work, home);
        }

        internal bool SetUp => IsValid && Zdo.GetBool(K_Init, false);

        private void RPC_SetMode(long sender, int mode, Vector3 home)
        {
            if (!m_nview.IsOwner()) return;
            Pointing.Forget(this); // 0.52.0: a new mode ends a pointing order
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
            WorkLog.Add(this, "#coins", coins); // 0.33.0
            if (!PackReady) { Zdo.Set(K_CoinsDue, Zdo.GetInt(K_CoinsDue, 0) + coins); return; }
            ItemUtil.AddOrDrop(Pack, "Coins", coins, transform.position); // 0.60.1
        }

        internal void RequestRepair(Vector3 center, float radius)
        {
            if (IsValid) m_nview.InvokeRPC("VLG_Repair", center, radius);
        }

        /// <summary>0.29.0: hands an item to this villager through the game that runs it (the item's look and stats travel with it).</summary>
        internal void RequestGive(ItemDrop.ItemData it)
        {
            if (!IsValid || it == null) return;
            var pkg = new ZPackage();
            pkg.Write(ItemUtil.PrefabName(it));
            pkg.Write(it.m_stack);
            pkg.Write(it.m_quality);
            pkg.Write(it.m_durability);
            pkg.Write(it.m_variant);
            pkg.Write(it.m_crafterID);
            pkg.Write(it.m_crafterName ?? "");
            pkg.Write(Armory.ToRecycle(it)); // 0.100.0
            m_nview.InvokeRPC("VLG_Give", pkg);
        }

        private void RPC_Give(long sender, ZPackage pkg)
        {
            if (!m_nview.IsOwner()) return;
            string prefab = pkg.ReadString();
            int stack = pkg.ReadInt(), quality = pkg.ReadInt();
            float durability = pkg.ReadSingle();
            int variant = pkg.ReadInt();
            long crafterId = pkg.ReadLong();
            string crafter = pkg.ReadString();
            bool recycle = pkg.GetPos() < pkg.Size() && pkg.ReadBool();
            GameObject go = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            ItemDrop drop = go ? go.GetComponent<ItemDrop>() : null;
            if (drop == null) return;
            ItemDrop.ItemData it = drop.m_itemData.Clone();
            it.m_dropPrefab = go;
            it.m_stack = Mathf.Max(1, stack);
            it.m_quality = Mathf.Max(1, quality);
            it.m_durability = durability;
            it.m_variant = variant;
            it.m_crafterID = crafterId;
            it.m_crafterName = crafter;
            if (recycle) Armory.MarkRecycle(it);
            if (!PackReady || !Pack.AddItem(it))
                ItemDrop.DropItem(it, it.m_stack, transform.position + Vector3.up, Quaternion.identity);
        }

        private void RPC_Repair(long sender, Vector3 center, float radius)
        {
            if (!m_nview.IsOwner() || !PackReady) return;
            RepairUtil.RepairInventory(Pack, center, radius);
        }

        /// <summary>Move to: asks whoever runs this villager to give it this bed (phase 4).</summary>
        internal void RequestBed(ZDOID bed)
        {
            if (IsValid) m_nview.InvokeRPC("VLG_SetBed", bed.UserID, (long)bed.ID);
        }

        private void RPC_SetBed(long sender, long user, long id)
        {
            if (!m_nview.IsOwner()) return;
            Bed bed = Net.Find<Bed>(new ZDOID(user, (uint)id));
            if (bed == null || !Houses.IsBedFor(this, bed)) return;
            Houses.SetHome(this, bed, true);
        }

        /// <summary>Phase 5: the trader's seat, a chair in the Market.</summary>
        internal const string K_Seat = "vlg_seat";

        internal void RequestSeat(ZDOID chair)
        {
            if (IsValid) m_nview.InvokeRPC("VLG_SetSeat", chair.UserID, (long)chair.ID);
        }

        private void RPC_SetSeat(long sender, long user, long id)
        {
            if (!m_nview.IsOwner()) return;
            ZdoLinks.Set(Zdo, K_Seat, new ZDOID(user, (uint)id));
            if (VLog.On) VLog.Job(this, "trader", "got a seat in the Market");
        }

        /// <summary>Phase 5: a purchase from this trader, for its sales book (daily stock, rising prices).</summary>
        internal void RequestRecordSale(string key, string prefab)
        {
            if (IsValid) m_nview.InvokeRPC("VLG_TraderSold", key, prefab);
        }

        private void RPC_TraderSold(long sender, string key, string prefab)
        {
            if (!m_nview.IsOwner()) return;
            TraderBook.Record(this, key, prefab);
        }

        private void RPC_SetJob(long sender, int job)
        {
            if (!m_nview.IsOwner()) return;
            Zdo.Set(K_Job, job);
            m_job = null;
            m_scheduler.Reset();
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
                    if (Petition.Asking(this)) { m_ai.SetPatrolPoint(Petition.WaitSpot(this)); m_ai.m_randomMoveRange = 3f; } // 0.100.3
                    else { m_ai.ResetPatrolPoint(); m_ai.m_randomMoveRange = 20f; }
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

        internal Player FindOwnerPlayer()
        {
            long id = OwnerId;
            foreach (Player p in Player.GetAllPlayers())
                if (p && p.GetPlayerID() == id) return p;
            return null;
        }

        public const string RecallRpc = "VLG_Recall";

        /// <summary>
        /// The call key. Your PC only sends the request; whoever runs each follower moves it,
        /// and the server also moves followers in areas nobody has loaded.
        /// </summary>
        public static void RecallAll(Player p)
        {
            p.Message(MessageHud.MessageType.TopLeft, "Calling your followers");
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, RecallRpc,
                p.GetPlayerID(), p.transform.position, p.transform.forward);
        }

        internal static void RPC_Recall(long sender, long playerId, Vector3 pos, Vector3 forward)
        {
            int n = 0;
            foreach (Villager v in Instances.ToList())
            {
                if (!v || !v.IsValid || !v.m_nview.IsOwner()) continue;
                // 0.52.0: a follower you sent somewhere by pointing follows you again
                if (v.OwnerId == playerId && v.CurrentMode == Mode.Wait && Pointing.SentFromFollowing(v))
                {
                    Pointing.Forget(v);
                    v.SetModeHere(Mode.Follow);
                }
                if (v.OwnerId != playerId || v.CurrentMode != Mode.Follow) continue;
                if (VillagerConfig.BreakOffSeconds.Value > 0f && v.m_combat != null && v.m_combat.Target != null) v.BreakOffFight(); // 0.38.0
                if (Vector3.Distance(v.transform.position, pos) < 12f) continue;
                v.TeleportTo(SpotBehind(pos, forward));
                n++;
            }
            if (Net.IsServer) n += MoveUnloadedFollowers(playerId, pos, forward);
            if (n > 0) Net.Tell(playerId, $"{n} villager{(n == 1 ? "" : "s")} came to you");
        }

        internal static Vector3 SpotBehind(Vector3 pos, Vector3 forward)
        {
            Vector3 to = pos - forward * 2f + Random.insideUnitSphere * 1.5f;
            to.y = pos.y + 0.5f;
            return to;
        }

        internal void TeleportTo(Vector3 to)
        {
            transform.position = to;
            Rigidbody body = GetComponent<Rigidbody>();
            if (body) body.position = to;
            if (m_packObj != null && m_packObj.OwnedHere) m_packObj.transform.position = to + Vector3.up;
            ApplyModeToAI();
            HoldUntilLanded(VillagerConfig.LandingHoldSeconds.Value); // 0.53.0
        }

        /// <summary>Server only: followers whose area isn't loaded are moved in the save data, pack and all.</summary>
        private static int MoveUnloadedFollowers(long playerId, Vector3 pos, Vector3 forward)
        {
            int n = 0;
            foreach (ZDO z in ZdoScan.All(VillagerPrefab.PrefabName))
            {
                if (z == null || ZNetScene.instance.FindInstance(z.m_uid) != null) continue;
                if (z.GetLong(K_Owner, 0L) != playerId || z.GetInt(K_Mode, 0) != (int)Mode.Follow) continue;
                MoveZdo(z, SpotBehind(pos, forward));
                n++;
            }
            return n;
        }

        private static void MoveZdo(ZDO z, Vector3 to)
        {
            z.SetOwner(Net.MyUid);
            z.SetPosition(to);
            ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(z, K_Pack));
            if (pack != null)
            {
                pack.SetOwner(Net.MyUid);
                pack.SetPosition(to + Vector3.up);
            }
        }

        /// <summary>0.15.0, server only: moves one follower that nobody has loaded here (it came through a portal with its leader).</summary>
        internal static bool MoveUnloadedFollower(ZDOID id, long playerId, Vector3 pos, Vector3 forward)
        {
            if (ZNetScene.instance == null || ZDOMan.instance == null || ZNetScene.instance.FindInstance(id) != null) return false;
            ZDO z = ZDOMan.instance.GetZDO(id);
            if (z == null || z.GetLong(K_Owner, 0L) != playerId || z.GetInt(K_Mode, 0) != (int)Mode.Follow) return false;
            MoveZdo(z, SpotBehind(pos, forward));
            return true;
        }

        // ---------- hover text ----------

        /// <summary>0.29.0: what they ask for, and on a Blacksmith, Cook or Brewer, the key that shows what others ask of them.</summary>
        private string RequestLines()
        {
            if (!VillagerConfig.VillagerRequests.Value || CurrentMode != Mode.Work) return "";
            var sb = new StringBuilder();
            foreach (VillagerRequest r in Requests.Of(this))
                sb.Append($"\n<color=#e8c070>Wants {r.Label} from the {VillagerRequest.WorkerName(r.Kind).ToLowerInvariant()}</color>");
            if (FillsRequests(out _))
                sb.Append($"\n[<color=yellow><b>{VillagerConfig.PanelKey.Value}</b></color>] Talk about requests");
            return sb.ToString();
        }

        /// <summary>0.29.0: true for a worker who fills requests (by their first job), with the kind they fill.</summary>
        internal bool FillsRequests(out RequestKind kind)
        {
            kind = RequestKind.Gear;
            if (!IsValid || CurrentMode != Mode.Work) return false;
            switch (Job)
            {
                case JobType.Blacksmith: kind = RequestKind.Gear; return true;
                case JobType.Cook: kind = RequestKind.Food; return true;
                case JobType.Brewer: kind = RequestKind.Mead; return true;
                default: return false;
            }
        }

        public string GetHoverText()
        {
            if (!IsValid) return "";
            var sb = new StringBuilder();
            sb.Append(FullName); // 0.70.0: with their byname
            if (CurrentMode == Mode.Wild)
            {
                sb.Append($"\n<color=#bbbbbb>Wandering villager from the {HiringConfig.Names[BiomeTier]}, {Leveling.Label(this, false)}</color>"); // 0.23.0
                if (Traits.Of(this).Length > 0) sb.Append($"\n<color=#bbbbbb>{Traits.Names(this)}</color>"); // 0.59.0
                if (Petition.Asking(this)) return Localization.instance.Localize(sb.Append(Petition.Hover(this)).ToString()); // 0.100.3
                Player me = Player.m_localPlayer;
                int cost = me != null ? Errands.Cost(this, me) : HiringConfig.Current.Tier(BiomeTier).Cost; // 0.24.0
                sb.Append($"\n[<color=yellow><b>$KEY_Use</b></color>] Hire for {cost} coins");
                if (HiringConfig.Current.HireWithFood) sb.Append($"\nOr use {VillagerConfig.HireFoodAmount.Value} of one food on them");
                sb.Append(Errands.HoverLines(this, me));
                return Localization.instance.Localize(sb.ToString());
            }

            sb.Append($" <color=#bbbbbb>({ModeLabel()})</color>");
            if (IsDown)
            {
                sb.Append($"\n<color=#ff8080>Knocked out: {KnockOut.SecondsLeft(this):0} s left</color>");
                sb.Append("\n[<color=yellow><b>$KEY_Use</b></color>] Help up");
                return Localization.instance.Localize(sb.ToString());
            }
            if (CurrentMode == Mode.Work)
            {
                string status = Status;
                sb.Append($"\n{JobName(ActiveJob)}{(status.Length > 0 ? ": " + status : "")}");
                List<JobType> jobs = JobList;
                if (jobs.Count > 1) sb.Append($"\n<color=#bbbbbb>Jobs: {string.Join(", ", jobs.Select(JobName))}</color>");
            }
            if (Leveling.On) sb.Append($"\n{Leveling.Label(this, IsMine(Player.m_localPlayer))}"); // 0.20.0
            if (Traits.Of(this).Length > 0) sb.Append($"\n<color=#bbbbbb>{Traits.Names(this)}</color>"); // 0.59.0
            sb.Append($"\n{m_humanoid.GetHealth():0}/{m_humanoid.GetMaxHealth():0} health");
            sb.Append($"\nFood: {m_food.Describe()}");
            string stam = m_food.DescribeStamina();
            if (stam.Length > 0) sb.Append($"\n{stam}");
            if (CurrentMode == Mode.Work && VillagerConfig.Houses.Value) sb.Append($"\n{Houses.HomeLine(this)}");
            if (VillagerConfig.SmartCombat.Value) sb.Append($"\n{RoleLine()}");
            if (Stances.Applies(this)) sb.Append($"\nStance: {Stances.Name(Stances.Of(this))}"); // 0.30.0
            if (IsMine(Player.m_localPlayer)) sb.Append(TombReclaim.HoverLine(this)); // 0.32.0
            if (CurrentMode == Mode.Work && Job == JobType.Guard) sb.Append(Patrol.GuardLines(this));
            sb.Append(RequestLines()); // 0.29.0
            if (VillagerConfig.VillagerPanel.Value && IsMine(Player.m_localPlayer))
                sb.Append($"\n[<color=yellow><b>{VillagerConfig.VillagerPanelKey.Value}</b></color>] Villager panel"); // 0.33.0

            Player local = Player.m_localPlayer;
            bool serving = CurrentMode == Mode.Work && (Job == JobType.Trader || Job == JobType.Steward);
            if (serving)
                sb.Append(Job == JobType.Trader
                    ? "\n[<color=yellow><b>$KEY_Use</b></color>] Buy\nUse an item on them to sell it"
                    : "\n[<color=yellow><b>$KEY_Use</b></color>] Repair your gear");
            if (IsMine(local))
            {
                if (serving) sb.Append("\n<color=#bbbbbb>Their pack opens from the villager panel</color>");
                else sb.Append("\n[<color=yellow><b>$KEY_Use</b></color>] Open pack");
                sb.Append("\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] Follow, wait or work");
                sb.Append($"\n[<color=yellow><b>{VillagerConfig.JobKey.Value}</b></color>] Change job");
                sb.Append($"\n[<color=yellow><b>{VillagerConfig.Job2Key.Value}</b></color>] / [<color=yellow><b>{VillagerConfig.Job3Key.Value}</b></color>] Second / third job");
                if (CurrentMode == Mode.Work && VillagerConfig.Houses.Value)
                    sb.Append($"\n[<color=yellow><b>{VillagerConfig.MoveKey.Value}</b></color>] Move to another bed");
                if (VillagerConfig.SmartCombat.Value)
                    sb.Append($"\n[<color=yellow><b>{VillagerConfig.RoleKey.Value}</b></color>] Change fighting role");
                if (Job == JobType.Guard)
                    sb.Append($"\n[<color=yellow><b>{VillagerConfig.PatrolKey.Value}</b></color>] Set patrol route, [<color=yellow><b>{VillagerConfig.ShiftKey.Value}</b></color>] Change shift");
            }
            else sb.Append($"\nWorks for {OwnerName}");
            return Localization.instance.Localize(sb.ToString());
        }

        private string RoleLine()
        {
            CombatRole.Role chosen = CombatRole.Chosen(this);
            CombatRole.Role eff = CombatRole.Effective(this, out string why);
            string line = $"Role: {CombatRole.Name(chosen)}";
            if (eff != chosen) line += $" <color=#ff8080>({why}: fights as {CombatRole.Name(eff)})</color>";
            if (chosen == CombatRole.Role.Mage || m_food.MaxEitr > 0f) line += $", eitr {m_food.Eitr:0}/{m_food.MaxEitr:0}";
            return line;
        }

        // ---------- phase 6 requests ----------

        internal void RequestNextRole(Player p)
        {
            if (!IsMine(p)) { p.Message(MessageHud.MessageType.Center, $"{VName} works for {OwnerName}"); return; }
            int next = ((int)CombatRole.Chosen(this) + 1) % CombatRole.Count;
            m_nview.InvokeRPC("VLG_SetRole", next);
            CombatRole.Role r = (CombatRole.Role)next;
            p.Message(MessageHud.MessageType.Center, $"{VName}: {CombatRole.Name(r)}");
        }

        private void RPC_SetRole(long sender, int role)
        {
            if (!m_nview.IsOwner()) return;
            Zdo.Set(CombatRole.K_Role, Mathf.Clamp(role, 0, CombatRole.Count - 1));
            m_packDirty = true; // re-arm for the new role
            m_gearForce = true;
        }

        internal void RequestPatrol(string route) => m_nview.InvokeRPC("VLG_SetPatrol", route ?? "");

        private void RPC_SetPatrol(long sender, string route)
        {
            if (!m_nview.IsOwner()) return;
            Zdo.Set(Patrol.K_Route, route ?? "");
            Zdo.Set(Patrol.K_Next, 0);
        }

        internal void RequestNextShift(Player p)
        {
            if (!IsMine(p)) { p.Message(MessageHud.MessageType.Center, $"{VName} works for {OwnerName}"); return; }
            int next = ((int)Patrol.ShiftOf(this) + 1) % 3;
            m_nview.InvokeRPC("VLG_SetShift", next);
            p.Message(MessageHud.MessageType.Center, $"{VName}: {Patrol.ShiftName((Patrol.Shift)next)} shift");
        }

        private void RPC_SetShift(long sender, int shift)
        {
            if (!m_nview.IsOwner()) return;
            Zdo.Set(Patrol.K_Shift, Mathf.Clamp(shift, 0, 2));
        }

        internal void RequestRevive(string by) => m_nview.InvokeRPC("VLG_Revive", by ?? "someone");

        private void RPC_Revive(long sender, string by)
        {
            if (!m_nview.IsOwner()) return;
            KnockOut.Revive(this, by);
        }

        // ---------- phase 8 and 9: orders from the settlement panel and the companion wheel ----------

        private void RPC_Command(long sender, int cmd, long uid, long id, Vector3 pos)
        {
            if (!m_nview.IsOwner()) return;
            switch ((Orders.Cmd)cmd)
            {
                case Orders.Cmd.Gather:
                    Zdo.Set(Orders.K_GatherAt, Orders.Now);
                    Zdo.Set(Orders.K_GatherPos, pos);
                    m_brain.Reset();
                    break;
                default:
                    OnCommand((Orders.Cmd)cmd, new ZDOID(uid, (uint)id), pos);
                    break;
            }
        }

        /// <summary>Phase 9: the wheel's orders (attack what you point at, stop, drink a healing mead now).</summary>
        private void OnCommand(Orders.Cmd cmd, ZDOID target, Vector3 pos)
        {
            switch (cmd)
            {
                case Orders.Cmd.Attack:
                    Zdo.Set(Orders.K_BreakAt, 0L); // 0.38.0: a new attack order ends a break-off
                    Zdo.Set(Orders.K_AttackUser, target.UserID);
                    Zdo.Set(Orders.K_AttackId, (long)target.ID);
                    Zdo.Set(Orders.K_AttackAt, Orders.Now);
                    m_combat.Nudge();
                    break;
                case Orders.Cmd.ClearAttack:
                    Zdo.Set(Orders.K_AttackAt, 0L);
                    m_combat.Nudge();
                    break;
                case Orders.Cmd.DrinkHeal:
                    m_food.DrinkHealingSoon();
                    break;
                case Orders.Cmd.BreakOff:
                    BreakOffFight();
                    break;
                // 0.52.0: orders by pointing
                case Orders.Cmd.GoTo: Pointing.Receive(this, Pointing.Kind.Go, target, pos); break;
                case Orders.Cmd.Sit: Pointing.Receive(this, Pointing.Kind.Sit, target, pos); break;
                case Orders.Cmd.Store: Pointing.Receive(this, Pointing.Kind.Store, target, pos); break;
                case Orders.Cmd.Work: Pointing.Receive(this, Pointing.Kind.Work, target, pos); break; // 0.54.0
                // 0.55.0: "Do as I do": the same, but they follow you again when done
                case Orders.Cmd.CopyWork: Pointing.Receive(this, Pointing.Kind.Work, target, pos, true); break;
                case Orders.Cmd.CopyPick: Pointing.Receive(this, Pointing.Kind.Pick, target, pos, true); break;
            }
        }

        /// <summary>0.52.0: changes the mode on the game that runs the villager (a pointing order, or G after one).</summary>
        internal void SetModeHere(Mode next)
        {
            if (!m_nview.IsOwner() || next == Mode.Wild || next == Mode.Work) return;
            Zdo.Set(K_Mode, (int)next);
            m_job = null;
            ApplyModeToAI();
        }

        /// <summary>0.38.0: drop the fight and come back (the wheel's Break off, or G). Runs where the villager is run.</summary>
        internal void BreakOffFight()
        {
            if (!m_nview.IsOwner()) return;
            Zdo.Set(Orders.K_BreakAt, Orders.Now);
            Zdo.Set(Orders.K_AttackAt, 0L);
            m_combat.Nudge();
        }

        private void RPC_SetOrder(long sender, string key, int value)
        {
            if (!m_nview.IsOwner()) return;
            if (!Orders.Settable(key)) return;
            Zdo.Set(key, value);
            m_combat.Nudge();
        }

        /// <summary>Phase 9: picks a fighting role outright (the wheel; U still steps through them).</summary>
        internal void RequestRole(Player p, CombatRole.Role r)
        {
            if (!IsMine(p)) return;
            m_nview.InvokeRPC("VLG_SetRole", (int)r);
        }

        internal bool OpenPackFor(Player p) => IsMine(p) && OpenPack(p);

        /// <summary>Picks one mode outright (the panel and the wheel; Shift+E still steps through them).</summary>
        internal void RequestMode(Player p, Mode next, bool quiet = false)
        {
            if (!IsMine(p) || CurrentMode == Mode.Wild || next == Mode.Wild || next == CurrentMode) return;
            Vector3 home = Vector3.zero;
            if (next == Mode.Work)
            {
                SettlementBanner banner = HasHome ? SettlementBanner.FindAtHome(HomePos) : null;
                if (banner == null || Vector3.Distance(banner.transform.position, transform.position) > SettlementBanner.Radius + 5f)
                    banner = SettlementBanner.FindCovering(transform.position);
                if (banner == null)
                {
                    if (!quiet) p.Message(MessageHud.MessageType.Center, $"{VName} needs to stand inside a settlement stone's area to work");
                    return;
                }
                home = banner.transform.position;
            }
            if (next == Mode.Follow && !CanLeadMore(p))
            {
                if (!quiet) p.Message(MessageHud.MessageType.Center, $"You already lead {VillagerConfig.MaxFollowers.Value} villagers");
                return;
            }
            m_nview.InvokeRPC("VLG_SetMode", (int)next, home);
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

        public static string JobName(JobType j) => JobInfo.Of(j).Name;

        // 0.98.2: the status shows at once on the game running the villager, and goes out to the other players at most
        // every 2 s (each change re-sent the villager's saved data to everyone, and villagers change status a lot).
        private string m_statusLocal;
        private bool m_statusPending;
        private float m_statusSyncAt;

        internal void SetStatus(string s)
        {
            s = s ?? "";
            if (!m_nview.IsOwner())
            {
                m_statusLocal = null; // run elsewhere now: theirs counts until we run it again
                if (Zdo.GetString(K_Status, "") != s) Zdo.Set(K_Status, s);
                return;
            }
            if (m_statusLocal == s) return;
            m_statusLocal = s;
            if (VLog.On) VLog.Job(this, "status", "status: " + (s.Length > 0 ? s : "(none)"));
            if (Time.time >= m_statusSyncAt) SyncStatus();
            else m_statusPending = true;
        }

        // 0.98.2: simpler looks far from this PC's player (each PC decides for itself; nothing is sent).
        private float m_looksAt;
        private bool m_looksFar;
        private Animator m_anim;

        private void LooksTick()
        {
            if (Time.time < m_looksAt) return;
            m_looksAt = Time.time + (m_looksFar ? 4f : 1f) * UnityEngine.Random.Range(0.8f, 1.2f);
            float beyond = VillagerConfig.SimpleLooksBeyond.Value;
            Player me = Player.m_localPlayer;
            bool far = beyond > 0f && me != null && (me.transform.position - transform.position).sqrMagnitude > beyond * beyond;
            if (far == m_looksFar && !far) return;
            m_looksFar = far;
            try
            {
                if (m_anim == null) m_anim = GetComponentInChildren<Animator>();
                // Out of sight and far: the animation still runs (attacks still land), only the body isn't posed.
                if (m_anim != null) m_anim.cullingMode = far ? AnimatorCullingMode.CullUpdateTransforms : AnimatorCullingMode.AlwaysAnimate;
                // Far: capes hang still (looked at again each second, since changing gear makes new ones).
                foreach (Cloth c in GetComponentsInChildren<Cloth>(true)) if (c.enabled == far) c.enabled = !far;
                foreach (Behaviour b in GetComponentsInChildren<Behaviour>(true))
                    if (b != null && b.enabled == far && b.GetType().Name.StartsWith("MagicaCloth")) b.enabled = !far;
            }
            catch (System.Exception e) { VLog.Once("looks-lod", "Couldn't simplify a far villager's looks: " + e.Message); }
        }

        private void SyncStatus()
        {
            m_statusPending = false;
            m_statusSyncAt = Time.time + 2f;
            if (Zdo.GetString(K_Status, "") != m_statusLocal) Zdo.Set(K_Status, m_statusLocal);
        }

        // ---------- gear ----------

        private bool m_gearForce;
        private int m_gearSig;

        private ItemDrop.ItemData Worn(int i)
        {
            Humanoid h = m_humanoid;
            switch (i)
            {
                case 0: return h.m_rightItem; case 1: return h.m_leftItem; case 2: return h.m_chestItem; case 3: return h.m_legItem;
                case 4: return h.m_helmetItem; case 5: return h.m_shoulderItem; case 6: return h.m_utilityItem; default: return h.m_ammoItem;
            }
        }

        private void ValidateEquipment()
        {
            Inventory inv = Pack;
            for (int i = 0; i < 8; i++)
            {
                ItemDrop.ItemData it = Worn(i);
                if (it != null && !inv.ContainsItem(it)) m_humanoid.UnequipItem(it, false);
            }
        }

        /// <summary>0.99.0: something worn is no longer in the pack.</summary>
        private bool WornMissing()
        {
            Inventory inv = Pack;
            for (int i = 0; i < 8; i++)
            {
                ItemDrop.ItemData it = Worn(i);
                if (it != null && !inv.ContainsItem(it)) return true;
            }
            return false;
        }

        /// <summary>0.99.0: a fingerprint of the gear in the pack (what, how good, broken or not), in any order.</summary>
        private int GearSig()
        {
            int sig = 0;
            foreach (ItemDrop.ItemData it in Pack.GetAllItems())
            {
                if (it == null || !it.IsEquipable()) continue;
                unchecked
                {
                    int one = it.m_shared.m_name.GetHashCode() * 31 + it.m_quality * 7 + (it.m_shared.m_useDurability && it.m_durability <= 0f ? 1 : 0);
                    int magic = EpicLoot.MagicSig(it); // 0.101.1: a re-enchanted item counts as a change; plain items hash as before
                    if (magic != 0) one = one * 31 + magic;
                    sig += one * 16777619 ^ it.m_stack;
                }
            }
            return sig;
        }

        internal bool HoldingJobTool => CurrentMode == Mode.Work && m_job != null && m_job.HoldsTool;

        internal void EquipBest()
        {
            if (!m_nview.IsOwner() || !PackReady) return;
            List<ItemDrop.ItemData> items = Pack.GetAllItems();
            // Phase 6: the weapon that fits their fighting role (bow for archers, staff for mages, melee for the rest).
            if (!HoldingJobTool)
            {
                if (VillagerConfig.SmartCombat.Value) CombatDriver.EquipForRole(this);
                else GearUtil.EquipBestWeapon(m_humanoid, items);
            }
            GearUtil.EquipBestArmor(m_humanoid, items);
            GearLocks.Apply(this); // 0.33.0: what you picked in the villager panel
        }

        // ---------- 0.33.0: the villager panel ----------

        internal void SendLog(string key, int n) { if (IsValid) m_nview.InvokeRPC(WorkLog.Rpc, key, n); }
        internal void SendLock(int slot, string prefab) { if (IsValid) m_nview.InvokeRPC(GearLocks.Rpc, slot, prefab ?? ""); }

        private void RPC_SetLock(long sender, int slot, string prefab)
        {
            if (!m_nview.IsOwner() || slot < 0 || slot >= GearLocks.Count) return;
            prefab = (prefab ?? "").Replace(";", "");
            if (prefab.Length > 0 && (ObjectDB.instance == null || ObjectDB.instance.GetItemPrefab(prefab) == null)) return;
            Zdo.Set(GearLocks.Key((GearLocks.Slot)slot), prefab);
            m_packDirty = true; // dress again on the next slow tick
            m_gearForce = true;
        }

        internal void RequestJob(Player p, JobType j)
        {
            if (!IsMine(p) || CurrentMode == Mode.Wild) return;
            m_nview.InvokeRPC("VLG_SetJob", (int)j);
        }

        internal void RequestExtraJobTo(Player p, int slot, int job)
        {
            if (!IsMine(p) || CurrentMode == Mode.Wild) return;
            m_nview.InvokeRPC("VLG_SetExtraJob", slot, job);
        }

        internal int ExtraJob(int slot)
        {
            int j = IsValid ? Zdo.GetInt(slot == 3 ? K_Job3 : K_Job2, -1) : -1;
            return j >= 0 && j < JobCount ? (int)Choosable(j) : j; // 0.83.0: folded jobs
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

        /// <summary>Every trip goes through the mover (phase 2): path budget, fire, stuck check, doors.</summary>
        internal bool MoveTo(Vector3 pos, float dist, float dt) => m_mover.MoveTo(pos, dist, dt);

        /// <summary>0.90.0: until then, the work timer runs at the near rate (set while working at something).</summary>
        internal float HurryUntil;
        private float m_houseAt;
        /// <summary>0.92.0: UsefulPaths' speed for the ground underfoot (1 when off or not installed).</summary>
        internal float PathSpeed = 1f;
        /// <summary>0.91.0: set by a job run that found nothing to do (the brain then waits a few seconds).</summary>
        internal bool IdleRun;

        internal void StopMoving() => m_mover.Stop();

        /// <summary>
        /// Swings the equipped tool at a point. True when a swing started. 0.42.0: power = the weapon's second attack, which
        /// for an axe is the downward chop a player uses on stumps and on logs below them; a tool without one swings normally.
        /// </summary>
        internal bool SwingAt(Vector3 point, bool power = false)
        {
            m_ai.LookAt(point);
            Vector3 dir = point - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, dir) > 20f) return false;
            if (m_humanoid.InAttack()) return false;
            ItemDrop.ItemData w = m_humanoid.GetCurrentWeapon();
            if (power && (w == null || !w.HaveSecondaryAttack())) power = false;
            if (power && EpicLoot.IsThrowable(w)) power = false; // 0.101.1: Epic Loot's Throwable would throw the tool away
            // Phase 4: each swing uses stamina; when out, the villager waits for it to come back.
            float cost = VillagerConfig.SwingStamina.Value;
            if (power && w.m_shared.m_attack != null && w.m_shared.m_secondaryAttack != null && w.m_shared.m_attack.m_attackStamina > 0f)
                cost *= Mathf.Clamp(w.m_shared.m_secondaryAttack.m_attackStamina / w.m_shared.m_attack.m_attackStamina, 1f, 3f); // 0.42.0
            cost *= Needs.StaminaFactor(this) * Traits.StaminaFactor(this); // 0.58.0: a happy worker tires less; 0.59.0: weak
            if (VillagerConfig.Stamina.Value && m_food.Stamina < cost)
            {
                SetStatus("catching their breath");
                return false;
            }
            if (!m_humanoid.StartAttack(null, power)) return false;
            m_food.UseStamina(cost);
            return true;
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
            if (VLog.On) VLog.Job(this, "pickup", ok ? $"picked up {drop.name}" : $"the game refused the pickup of {drop.name}");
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
            if (m_humanoid.IsDead()) return true;
            if (Expedition.IsAway(this)) { Expedition.AwayTick(this); return false; } // 0.85.0: out at the work camp
            if (Expedition.State(this) == Expedition.Back) Expedition.Unload(this); // no longer a miner: into the pack
            long t0 = PerfMeter.Begin(); // 0.63.0
            bool vanilla = m_brain.Tick(dt);
            PerfMeter.End(PerfMeter.Slot.Brain, t0, this);
            if (vanilla) m_mover.VanillaDoors(dt); // 0.66.0: the game's AI walks our map through doors: open them for it
            else m_ai.m_timeSinceHurt += dt;       // 0.66.0: the game's AI keeps this only while it runs
            return vanilla;
        }

        /// <summary>
        /// 0.66.0: turn to face a way. The game turns creatures toward their look direction every tick, so setting the body
        /// alone was undone within a few frames.
        /// </summary>
        internal void Face(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            dir.Normalize();
            transform.rotation = Quaternion.LookRotation(dir);
            m_humanoid.SetLookDir(dir);
        }

        /// <summary>The work itself, called by the brain's work layer.</summary>
        internal void WorkTick(float dt)
        {
            if (SettlementBanner.FindAtHome(HomePos) == null)
            {
                SetStatus("settlement stone is gone");
                IdleNearHome(dt);
                return;
            }
            if (Wages.OnStrike(this)) // 0.33.0
            {
                SetStatus($"not working until I'm paid ({Wages.Owed(this)} coins owed)");
                IdleNearHome(dt);
                return;
            }
            if (Needs.OnBreak(this)) // 0.58.0: an unhappy worker stops now and then
            {
                SetStatus(Needs.BreakWhy(this)); // 0.60.4: or a lazy spell
                IdleNearHome(dt);
                return;
            }

            // 0.96.0: gear the Blacksmith left for them in the pickup chest.
            if (m_pickupErrand != null && m_pickupErrand.Tick(dt)) return;
            if (m_requestErrand != null && m_requestErrand.Tick(dt)) return; // 0.100.3: what they asked for, from the chests

            JobType now = m_scheduler.Choose();
            if (m_job == null || m_job.Type != now)
            {
                m_job?.Leave();
                m_job = VillagerJob.Create(this, now);
                IdleSince = -1f;
            }
            if (m_job == null) { IdleNearHome(dt); return; }
            m_job.Run(dt);
        }

        // ---------- death ----------

        private void OnDeath()
        {
            if (!IsValid || CurrentMode == Mode.Wild) return;
            m_humanoid.UnequipAllItems();
            long uid = TombReclaim.EnsureUid(Zdo); // 0.32.0: their tombstone is marked, so they can get it back
            bool hadGear;

            if (HasPackLink)
            {
                // A pack open elsewhere may still hold things; count it as holding some.
                hadGear = m_packObj == null || !m_packObj.OwnedHere || m_packObj.Inventory.NrOfItems() > 0;
                if (m_packObj != null && m_packObj.OwnedHere) m_packObj.SetVillagerUid(uid);
                // If this game holds the pack, it becomes a tombstone now. If not (someone has it open),
                // the pack turns itself into one about 15 seconds after it notices the villager is gone.
                if (m_packObj != null && m_packObj.OwnedHere) m_packObj.TurnIntoTombstone();
            }
            else
            {
                Inventory inv = m_legacyPack.GetInventory();
                hadGear = inv.NrOfItems() > 0;
                if (inv.NrOfItems() > 0)
                {
                    GameObject prefab = ZNetScene.instance.GetPrefab("Player_tombstone");
                    if (prefab)
                    {
                        GameObject tomb = Instantiate(prefab, transform.position + Vector3.up, transform.rotation);
                        tomb.GetComponent<Container>().GetInventory().MoveInventoryToGrave(inv);
                        tomb.GetComponent<TombStone>().Setup(VName, OwnerId);
                        TombReclaim.Tag(tomb, uid);
                    }
                }
            }

            // The server keeps the record and brings the villager back.
            WorkLog.Flush(this); // 0.33.0: so the record carries all of it
            if (HasHome) // 0.70.0: the saga
            {
                Character by = m_humanoid.m_lastHit != null ? m_humanoid.m_lastHit.GetAttacker() : null;
                Saga.Note(HomePos, $"{FullName} fell{(by != null && by != m_humanoid ? " to " + (by is Player pl ? pl.GetPlayerName() : Localization.instance.Localize(by.m_name)) : "")}");
            }
            DeathRecord rec = ToRecord();
            rec.HasTomb = hadGear;
            rec.TombPos = transform.position + Vector3.up;
            Respawner.ReportDeath(rec, transform.position);
        }
    }
}
