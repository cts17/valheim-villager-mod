using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    // Villager is split over partial files: Villager.cs (identity, mode, job, lifecycle), Villager.Upkeep.cs,
    // Villager.Pack.cs, Villager.Hover.cs and Villager.Orders.cs. The code is moved, not changed.
    public partial class Villager : MonoBehaviour, Interactable
    {
        public enum Mode { Wild = 0, Follow = 1, Wait = 2, Work = 3 }
        public enum JobType { Guard = 0, Woodcutter = 1, Miner = 2, Gatherer = 3, Stoker = 4, Trader = 5, Farmer = 6, Cook = 7, Spare = 8, Blacksmith = 9, Hunter = 10, Fisher = 11, Keeper = 12, Brewer = 13, Steward = 14, Healer = 15, Tanner = 16, Priest = 17, Bard = 18 } // hunter and fisher; Animal keeper; Brewer
        public const int JobCount = 19; // steward; Healer; Tanner; Priest and bard

        public static readonly List<Villager> Instances = new List<Villager>();

        // Saved values (on the villager's ZDO)
        internal static readonly int K_Init = "vlg_init".GetStableHashCode();
        internal static readonly int K_Name = "vlg_name".GetStableHashCode();
        internal static readonly int K_Owner = "vlg_owner".GetStableHashCode();
        internal static readonly int K_OwnerName = "vlg_ownername".GetStableHashCode();
        internal static readonly int K_Mode = "vlg_mode".GetStableHashCode();
        internal static readonly int K_Job = "vlg_job".GetStableHashCode();
        internal static readonly int K_HasHome = "vlg_hashome".GetStableHashCode();
        internal static readonly int K_Home = "vlg_home".GetStableHashCode();
        internal static readonly int K_Model = "vlg_model".GetStableHashCode();
        internal static readonly int K_Hair = "vlg_hair".GetStableHashCode();
        internal static readonly int K_Beard = "vlg_beard".GetStableHashCode();
        internal static readonly int K_Skin = "vlg_skin".GetStableHashCode();
        internal static readonly int K_HairColor = "vlg_haircolor".GetStableHashCode();
        internal static readonly int K_Status = "vlg_status".GetStableHashCode();
        internal const string K_Pack = "vlg_pack";         // link to the pack object
        private static readonly int K_CoinsDue = "vlg_coinsdue".GetStableHashCode();  // trade coins waiting while the pack is open
        internal const string K_Job2 = "vlg_job2";           // second and third jobs from before there were shifts, -1 = none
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
        private VisEquipment m_vis;
        internal VillagerFood m_food;
        internal Pose m_pose;            // lying in bed, sitting on chairs
        internal Social m_social;        // whom they have stopped for, and what the chatter remembers
        internal readonly FurnitureWalk m_furnWalk = new FurnitureWalk(); // walking up to a bed or chair from its own side
        internal Boarding m_boarding;    // running and jumping aboard the leader's ship
        internal CombatDriver m_combat;  // player-like fighting
        internal PatrolWalker m_patrol;  // guard patrol routes
        internal Weaponmaster m_teach;   // the training yard, for a guard
        internal int m_bedLost;          // looks in a row that found no use for its bed (Houses)

        private VillagerJob m_job;
        internal FoodErrand m_foodErrand;
        internal PickupErrand m_pickupErrand;
        internal RequestErrand m_requestErrand;
        internal Mover m_mover;
        internal Brain m_brain;
        internal JobScheduler m_scheduler;
        private float m_slowTick;
        private float m_equipTimer;
        private bool m_looksDirty;   // write worn gear again (see GearLooks)
        private float m_looksTimer;
        private float m_logTimer;
        private bool m_packDirty;
        private bool m_wasOwner;
        private bool m_tombNow;          // raised at their tombstone: their things aren't in their pack yet
        private float m_tombMissing, m_tombLook;

        // ---------- basic properties ----------

        internal ZDO Zdo => m_nview.GetZDO();
        public bool IsValid => m_nview != null && m_nview.IsValid();
        public string VName => IsValid ? Zdo.GetString(K_Name, "Villager") : "Villager";
        /// <summary>The byname they've earned ("the Unbroken"), or empty.</summary>
        public string Byname => IsValid ? Zdo.GetString(Bynames.K_Byname, "") : "";
        /// <summary>Name and byname: "Sigrid the Unbroken".</summary>
        public string FullName { get { string b = Byname; string n = VName + Prestige.Mark(this); if (string.IsNullOrEmpty(b)) b = Families.Patronym(this); return string.IsNullOrEmpty(b) ? n : n + " " + b; } } // the prestige mark
        public long OwnerId { get { Fresh(); return m_ownerC; } }
        public string OwnerName => Zdo.GetString(K_OwnerName, "someone");
        public Mode CurrentMode { get { Fresh(); return m_modeC; } }

        // owner, mode and job are asked for all the time (often for every villager in a loop); they're read
        // from the saved data again only when that has changed (the game counts every change, here or sent to us).
        private ZDO m_cacheZdo;
        private uint m_cacheRev;
        private long m_ownerC;
        private Mode m_modeC;
        private JobType m_jobC;
        private readonly List<JobType> m_jobsC = new List<JobType>(3);

        private void Fresh()
        {
            ZDO z = Zdo;
            if (ReferenceEquals(z, m_cacheZdo) && z.DataRevision == m_cacheRev) return;
            m_ownerC = z.GetLong(K_Owner, 0L);
            m_modeC = (Mode)z.GetInt(K_Mode, 0);
            m_jobC = Choosable(z.GetInt(K_Job, 0));
            m_villageC = z.GetString(Residents.K_Village, "");
            m_childC = z.GetBool(Families.K_Child, false);
            ReadShifts(z); // and their day, evening and night (Villager.Shifts.cs)
            m_cacheZdo = z;
            m_cacheRev = z.DataRevision;
        }

        /// <summary>
        /// Healer and Stoker are parts of other jobs, not jobs of their own: the Steward heals, and the Blacksmith keeps the
        /// fires fed. As a villager's job, each reads as the job it's part of. Spare (8) is no job: the number is kept so the
        /// ones after it stay as saved, and it reads as Steward.
        /// </summary>
        internal static JobType Choosable(int j) =>
            j == (int)JobType.Healer || j == (int)JobType.Spare ? JobType.Steward : j == (int)JobType.Stoker ? JobType.Blacksmith : (JobType)j;

        /// <summary>The jobs offered in lists and pickers (none of the parts).</summary>
        internal static bool Offered(int j) => j >= 0 && j < JobCount && (int)Choosable(j) == j;

        internal bool IsRunHere => IsValid && m_nview.IsOwner();

        /// <summary>When the current job ran out of things to do (-1 while busy). Read by the scheduler.</summary>
        internal float IdleSince = -1f;
        /// <summary>The last element it was hurt by, and when (for picking a resistance mead).</summary>
        internal HitData.DamageType LastElement;
        internal float LastElementAt = -100f;
        internal float m_reqTimer = 5f; // next look at what it needs (Requests)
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

        /// <summary>
        /// The pack's real things for looking at only, also while another game runs the pack or it's open (Pack is
        /// an empty stand-in then). Null when the pack isn't loaded here at all.
        /// </summary>
        internal Inventory PackToRead => !HasPackLink ? m_legacyPack.GetInventory() : (m_packObj != null && m_packObj.IsValid ? m_packObj.Inventory : null);
        public Vector3 Center => HasHome ? HomePos : transform.position;
        // their settlement's own range (each stone has one now), looked up at most once a second.
        public float Radius
        {
            get
            {
                if (Time.time >= m_radiusAt)
                {
                    m_radiusAt = Time.time + 1f;
                    m_radius = SettlementBanner.RangeAt(Center);
                }
                return m_radius;
            }
        }
        private float m_radius = 60f, m_radiusAt;
        public bool InCombat => m_ai.GetTargetCreature() != null || m_ai.IsAlerted() || (m_combat != null && m_combat.Target != null);
        public bool IsDown => KnockOut.IsDown(this);   // knocked out
        internal readonly Formation.Footing Footing = new Formation.Footing(); // where it stands while following you
        internal float CalledAt = -1000f, MovedOnAt = -1000f; // you called it to you; it was moved on to a dungeon's main floor
        internal float RaisedAt = -1000f;              // when it was last helped up (or got up), this game's clock

        public bool IsMine(Player p) => p != null && IsValid && OwnerId == p.GetPlayerID();

        // ---------- lifecycle ----------

        private void Awake()
        {
            // villagers loaded on the same frame don't all do their once-a-second checks on the same frame.
            m_packCheck = UnityEngine.Random.Range(0f, 1f);
            m_slowTick = UnityEngine.Random.Range(0f, 1f);
            // the chores on longer timers fall on different slow ticks of each 10 s (looks at 3 and 8, houses at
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
            m_social = new Social(this);
            m_boarding = new Boarding(this);
            m_combat = new CombatDriver(this);
            m_patrol = new PatrolWalker(this);
            m_teach = new Weaponmaster(this);
            m_foodErrand = new FoodErrand(this);
            m_pickupErrand = new PickupErrand(this);
            m_requestErrand = new RequestErrand(this);
            m_mover = new Mover(this, m_ai, m_humanoid);
            m_brain = new Brain(this);
            m_scheduler = new JobScheduler(this);

            if (m_nview == null || m_nview.GetZDO() == null) return;
            Instances.Add(this);
            Pose.StandLocally(this); // a fresh copy starts on its feet, not in the player body's spawn sit-up

            m_nview.Register<long, string>("VLG_Hire", RPC_Hire);
            m_nview.Register<ZPackage>(Residents.KeepRpc, RPC_ResidentKeep); // a village another mod looks after
            m_nview.Register<long>(Residents.LeadRpc, RPC_ResidentLead);
            m_nview.Register<ZPackage>(Residents.WorkRpc, RPC_ResidentWork);
            m_nview.Register(LeaveRpc, RPC_WandererLeave); // a wanderer told to leave
            m_nview.Register<long, int>("VLG_QuestStart", (s, id, n) => Errands.RPC_Start(this, id, n));
            m_nview.Register<long, bool>(Approach.AttendRpc, (s, id, window) => Approach.RPC_Attend(this, id, window)); // a player looks at them
            m_nview.Register<int>("VLG_QuestGive", (s, n) => Errands.RPC_Give(this, n));
            m_nview.Register<int, Vector3>("VLG_SetMode", RPC_SetMode);
            m_nview.Register(LeftBehind.HeldRpc, RPC_HeldBack);
            m_nview.Register<int>("VLG_SetJob", RPC_SetJob);
            m_nview.Register<ZPackage>(Expedition.EscortRpc, (s, pkg) => Expedition.RPC_Escort(this, pkg));
            m_nview.Register<ZPackage>(TripOrders.GiveRpc, (s, pkg) => TripOrders.RPC_Give(this, s, pkg));
            m_nview.Register<long>(TripOrders.DropRpc, (s, id) => TripOrders.RPC_Drop(this, s, id));
            m_nview.Register<ZPackage>(Expedition.SailsRpc, (s, pkg) => Expedition.RPC_Sails(this, pkg));
            m_nview.Register<string, bool>(Requests.ApproveRpc, (s, key, on) => Requests.RPC_Approve(this, key, on));
            m_nview.Register<string, string>(GearChoice.Rpc, (s, what, prefab) => GearChoice.RPC_Set(this, what, prefab));
            m_nview.Register<int>(Wages.PaidRpc, (s, n) => Wages.RPC_Paid(this, n)); // the steward pays in person
            m_nview.Register<int>(Wages.PayRpc, (s, n) => Wages.RPC_Pay(this, s, n)); // you pay from the villager panel
            m_nview.Register<int, int>(Wages.PayAnswerRpc, (s, took, back) => Wages.RPC_PayAnswer(this, took, back));
            m_nview.Register<float>(Needs.CheerRpc, (s, n) => Needs.RPC_Cheer(this, n)); // a finished quest
            m_nview.Register<string, string, float, float>(Mood.Rpc, (s, k, l, n, d) => Mood.RPC_Add(this, k, l, n, d));
            m_nview.Register<string>(Winter.DieRpc, (s, of) => Winter.RPC_Die(this, of)); // cold or hunger, from the stone's game
            m_nview.Register<string>("VLG_TellOwner", (s, t) => Leaving.RPC_TellOwner(this, t));
            m_nview.Register<long, float>(Bonds.Rpc, (s, other, d) => Bonds.RPC_Bond(this, other, d));
            m_nview.Register<string, string>(Looks.PickRpc, (s, what, value) => Looks.RPC_Pick(this, what, value)); // the Looks window
            m_nview.Register(Bynames.RaidedRpc, s => Bynames.RPC_Raided(this));          // stood through a raid
            m_nview.Register<string>(Emotes.Rpc, (s, e) => Emotes.RPC_Play(this, e));
            m_nview.Register<float>(HealerJob.HealRpc, (s, hp) => HealerJob.RPC_Heal(this, hp));
            m_nview.Register<int>(EirStaffs.RaiseRpc, (s, tier) => EirStaffs.RPC_Raise(this, tier));
            RegisterShifts();
            m_nview.Register<string, bool>(BardJob.SongRpc, (s, track, now) => BardJob.RPC_Song(this, track, now));
            m_nview.Register<int>("VLG_TradeIncome", RPC_TradeIncome);
            m_nview.Register<Vector3, float>("VLG_RepairBroken", RPC_RepairBroken);
            m_nview.Register<long, long>("VLG_SetBed", RPC_SetBed);
            m_nview.Register<long, long>("VLG_SetSeat", RPC_SetSeat);
            m_nview.Register<string, string>("VLG_TraderSold", RPC_TraderSold);
            m_nview.Register<int>("VLG_SetRole", RPC_SetRole);
            m_nview.Register(TownOffRpc, s => { if (m_nview.IsOwner() && Net.SentBy(s, OwnerId)) TownOff(); }); // only you call your own out of the Tavern
            m_nview.Register<ZPackage>(SharedRest.Rpc, (s, pkg) => SharedRest.RPC_Share(this, s, pkg)); // your Rested bonus
            m_nview.Register<string>("VLG_SetPatrol", RPC_SetPatrol);
            m_nview.Register<string>("VLG_Revive", RPC_Revive);
            m_nview.Register<string, float>("VLG_ReviveAt", RPC_ReviveAt);                                             // a Reviver
            m_nview.Register<int>(Specialisations.PickRpc, (sender, path) => Specialisations.RPC_Pick(this, sender, path));
            m_nview.Register<int, int, int>(Prestige.Rpc, (sender, c, a, b) => Prestige.RPC_Prestige(this, sender, c, a, b));
            m_nview.Register<int, long, long, Vector3>("VLG_Command", RPC_Command);
            m_nview.Register<string, int>("VLG_SetOrder", RPC_SetOrder);
            m_nview.Register<long, int>(Petition.Rpc, (s, payer, paid) => Petition.RPC_Accept(this, payer, paid));
            m_nview.Register<ZPackage>("VLG_Give", RPC_Give); // an item brought by a worker another game runs
            m_nview.Register<int, string>(QuickSlots.Rpc, (sender, slot, prefab) => QuickSlots.RPC_Set(this, sender, slot, prefab));
            // the villager panel's work log, gear choices and hire price
            m_nview.Register<string, int>(WorkLog.Rpc, (sender, key, n) => { if (m_nview.IsOwner()) WorkLog.Add(this, key, n); });
            m_nview.Register<int, string>(GearLocks.Rpc, RPC_SetLock);
            m_nview.Register<int>(SaveKitRpc, RPC_SaveKit); // gear kits
            m_nview.Register<string>(FetchRpc, RPC_Fetch);
            m_nview.Register<int, string>(Wages.HiredRpc, (sender, price, what) => { if (m_nview.IsOwner()) Wages.Hired(Zdo, price, what); });
            Leveling.Register(this); // experience from hits that land on another game
            m_nview.Register(JobReport.AskRpc, sender => JobReport.RPC_Ask(this, sender));
            m_nview.Register<string>(Speech.SayRpc, (sender, text) => Speech.RPC_Say(this, text));
            m_nview.Register<string>(JobReport.InfoRpc, (sender, text) => JobReport.RPC_Info(this, text));
            m_nview.Register<int>(LevelAsk.SetRpc, (sender, level) => LevelAsk.RPC_Set(this, sender, level)); // from the server only
            m_humanoid.m_onDeath += OnDeath;
        }

        private void OnDestroy()
        {
            Instances.Remove(this);
            KnockOut.Forget(this);
            GameRules.Track(m_humanoid, false);
            if (m_pose != null && m_pose.Active) m_pose.Release(false);
            m_boarding?.Stop();
        }

        // keeps a sleeping or seated villager on its bed or chair (only on the game that runs it).
        private void LateUpdate()
        {
            if (m_pose != null && m_pose.Active) m_pose.LateTick();
            else if (m_boarding != null && m_boarding.Leaping) m_boarding.LateTick();
            else if (m_landHoldUntil > 0f) HoldForGround();
        }

        // after a teleport (a dungeon door, a portal, a recall) the villager hangs where it was put until there is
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
            GameRules.UndoWorldModifiers(this, true); // on every game, so nobody sees them grown
            GameRules.Track(m_humanoid, true); // world modifiers' speed is undone while they walk
            Traits.ApplySpeed(this); // nimble and clumsy
            ChildLook.Track(this);
            if (m_ai != null) m_ai.m_pathAgentType = VillagerNavMesh.For(m_ai.m_pathAgentType); // the game's AI on our map too

            // The villager fights and dresses from its pack, so both use the same inventory.
            // Wanderers use the built-in pack; a hired villager switches to its own pack object once it's loaded.
            Hook(m_legacyPack.GetInventory());

            if (m_nview.IsOwner() && !Zdo.GetBool(K_Init, false)) FirstTimeSetup();
            ApplyLooks();
            m_legacyPack.m_name = VName;

            if (m_nview.IsOwner())
            {
                TombReclaim.EnsureUid(Zdo);
                m_looksDirty = true;
                foreach (ItemDrop.ItemData it in Pack.GetAllItems()) it.m_equipped = false;
                EquipBest();
                ApplyModeToAI();
                m_pose.ClearStale(); // saved mid-sleep: the routine lays them down again if it's still night
                m_wasOwner = true;
                CheckRaised();
            }
        }

        /// <summary>This game starts running them: raised at their tombstone a moment ago, they still have to get their things.</summary>
        private void CheckRaised()
        {
            m_tombNow = Zdo.GetInt(TombReclaim.K_AtOnce, 0) == 1;
            m_tombMissing = m_tombLook = 0f;
            if (m_tombNow) m_packCheck = 0f; // makes or finds their pack this very frame
        }

        private void Update()
        {
            LooksTick();
            if (m_statusLocal != null && IsValid)
            {
                if (!m_nview.IsOwner()) { m_statusLocal = null; m_statusPending = false; } // run elsewhere now
                else if (m_statusPending && Time.time >= m_statusSyncAt) SyncStatus();
            }
            UpdateInner();
        }

        private void UpdateInner()
        {
            if (!IsValid) return;
            if (Time.time >= m_houseAt) // housekeeping four times a second, not every frame
            {
                m_houseAt = Time.time + 0.25f;
                KnockOut.Track(this);
                GameRules.UndoWorldModifiers(this, false);
                ChildLook.Track(this);
                if (VillagerConfig.PathSpeed.Value && m_nview.IsOwner()) // what they're walking on, for UsefulPaths' speeds
                    PathSpeed = m_humanoid.IsOnGround() ? PathGround.SpeedOn(PathGround.Under(transform.position)) : PathSpeed;
                else PathSpeed = 1f;
            }
            bool owner = m_nview.IsOwner();
            if (!owner)
            {
                if (m_wasOwner) { m_wasOwner = false; EpicLootShow.Drop(this); LoseReady(); m_food.ForgetCache(); m_pose.Release(false); m_combat.Reset(); }
                return;
            }
            if (!m_wasOwner)
            {
                // We just became the one simulating this villager.
                m_wasOwner = true;
                m_food.ForgetCache(); // read again: what this game had from looking at them may be hours old
                m_brain.Reset();
                m_scheduler.Reset();
                m_pose.ClearStale();
                ApplyLooks();
                EquipBest();
                ApplyModeToAI();
                m_looksDirty = true; // this PC may hold stale names for their worn gear
                CheckRaised();
            }
            if (m_humanoid.IsDead()) return;
            TrackFall();

            m_packCheck -= Time.deltaTime;
            if (m_packCheck <= 0f)
            {
                m_packCheck = 1f;
                UpdatePack();
            }
            if (m_tombNow && (m_tombLook -= Time.deltaTime) <= 0f)
            {
                m_tombLook = 0.25f;
                m_tombNow = !TombReclaim.TakeAtOnce(this, ref m_tombMissing, 0.25f);
            }

            m_slowTick += Time.deltaTime;
            if (m_slowTick >= 1f)
            {
                m_slowTick -= 1f;
                SlowTick();
            }
        }

        // ---------- who runs it ----------
        // The server decides who runs each villager (see Ownership.cs). A villager keeps everything that matters
        // in its saved data and its pack, so it can change hands at any time; it only has to pick its job target again.

        public string RunnerLabel => IsValid ? Net.RunnerLabel(Zdo.GetOwner()) : "nobody";

        // ---------- first spawn and looks ----------

        internal static readonly Vector3[] HairColors =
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
            // a wanderer belongs to the biome they spawned in: its levels, gear and food (the hiring file).
            // One who comes to a settlement was given theirs (ComesFrom).
            int from = Zdo.GetInt(K_From, 0);
            int tier = from > 0 ? from - 1 : HiringConfig.TierAt(transform.position);
            Zdo.Set(K_Biome, tier);
            BiomeHire b = HiringConfig.Current.Tier(tier);
            Leveling.Init(this, b.LevelMin, b.LevelMax); // by biome from
            GiveStarterItems(b);
            if (Zdo.GetString(Residents.K_Village, "").Length > 0) SettleResident(b); // no errand: they aren't for hire
            else Errands.Pick(this);
        }

        internal static readonly int K_Biome = "vlg_biome".GetStableHashCode(); // tier of the biome a wanderer spawned in (0 Meadows .. 7 Deep North)

        private static readonly int K_From = "vlg_from".GetStableHashCode(); // tier + 1, set before the first-time setup

        /// <summary>The biome a stranger just made comes from, whatever ground they stand on. Before their Start.</summary>
        internal void ComesFrom(int tier) => Zdo.Set(K_From, tier + 1);

        internal int m_collectorMisses; // looks in a row at which the tax collector had no stone or season to go by (Collector)
        internal int m_innMisses; // looks in a row at which the inn couldn't have them (Petition)

        /// <summary>The tier of the biome this villager came from (0, Meadows, if not known).</summary>
        internal int BiomeTier => IsValid ? Mathf.Clamp(Zdo.GetInt(K_Biome, 0), 0, HiringConfig.Ids.Length - 1) : 0;

        private void GiveStarterItems(BiomeHire b)
        {
            var gear = new List<KeyValuePair<string, int>>();
            int kit = LoadoutRules.Pick(b.Loadouts.Count, b.LoadoutChance, Random.Range(0f, 100f));
            if (kit >= 0) gear.AddRange(b.Loadouts[kit].Items);
            else
            {
                if (b.Weapons.Count > 0) gear.Add(new KeyValuePair<string, int>(b.Weapons[Random.Range(0, b.Weapons.Count)], 1));
                int chance = LoadoutRules.ArmorChance(b.Tier, b.ArmorChance);
                foreach (string armor in b.Armor)
                    if (Random.Range(0, 100) < chance) gear.Add(new KeyValuePair<string, int>(armor, 1));
                gear.AddRange(b.Extras);
            }
            bool fed = false, one = false, two = false;
            foreach (var kv in gear)
            {
                ItemDrop.ItemData it = ItemOf(kv.Key);
                if (it == null) continue;
                fed |= kit >= 0 && ItemUtil.IsFood(it); // a loadout's own food replaces the biome's
                one |= it.m_shared.m_itemType == ItemDrop.ItemData.ItemType.OneHandedWeapon;
                two |= CombatRole.TwoHanded(it);
            }
            bool shield = LoadoutRules.TakesShield(one, two);
            foreach (var kv in gear)
            {
                if (!shield && ItemOf(kv.Key)?.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Shield) continue;
                ItemUtil.Add(Pack, kv.Key, kv.Value);
            }
            if (!fed) foreach (var kv in b.Food) ItemUtil.Add(Pack, kv.Key, kv.Value);
            ItemUtil.Add(Pack, HomeMenu.Rye, Random.Range(HomeMenu.CarriedLeast, HomeMenu.CarriedMost + 1)); // how players come by their first
        }

        /// <summary>A child who has just grown up: tools and clothes as a Meadows wanderer has them.</summary>
        internal void GiveFirstThings()
        {
            GiveStarterItems(HiringConfig.Current.Tier(0));
            m_gearForce = m_packDirty = true;
        }

        private static ItemDrop.ItemData ItemOf(string prefabName)
        {
            GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefabName) : null;
            ItemDrop drop = prefab ? prefab.GetComponent<ItemDrop>() : null;
            return drop ? drop.m_itemData : null;
        }

        /// <summary>From the Looks window, on whoever runs them: their name, hair, beard, hair colour or skin.</summary>
        internal void SetLook(string what, string value)
        {
            if (!IsRunHere) return;
            switch (what)
            {
                case "name":
                {
                    string name = NameRules.Clean(value);
                    if (name.Length == 0) return;
                    Zdo.Set(K_Name, name);
                    if (m_packObj != null) m_packObj.Rename(name);
                    return;
                }
                case "hair": Zdo.Set(K_Hair, value ?? ""); break;
                case "beard": Zdo.Set(K_Beard, value ?? ""); break;
                case "haircolor": case "skin":
                {
                    string[] f = (value ?? "").Split(',');
                    if (f.Length != 3) return;
                    var ci = System.Globalization.CultureInfo.InvariantCulture;
                    if (!float.TryParse(f[0], System.Globalization.NumberStyles.Float, ci, out float r) || !float.TryParse(f[1], System.Globalization.NumberStyles.Float, ci, out float g)
                        || !float.TryParse(f[2], System.Globalization.NumberStyles.Float, ci, out float b)) return;
                    Zdo.Set(what == "skin" ? K_Skin : K_HairColor, new Vector3(r, g, b));
                    break;
                }
                default: return;
            }
            ApplyLooks();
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
            int[] jobs = DeathRecord.ParseJobs(r.Jobs) ?? new[] { 0, -1, -1 };
            Zdo.Set(K_Job, jobs[0]);
            Zdo.Set(K_Job2, jobs[1]);
            Zdo.Set(K_Job3, jobs[2]);
            if (r.Tier >= 0) Zdo.Set(K_Biome, r.Tier); // still from the same biome
            int level = Leveling.Unpack(r.Job);
            if (level > 0) Zdo.Set(Leveling.K_Level, level);
            Zdo.Set(K_HasHome, r.HasHome);
            Zdo.Set(K_Home, r.Home);
            Zdo.Set(K_Mode, (int)(r.HasHome ? Mode.Work : Mode.Follow));
            // the same id as before, and the tombstone to get back.
            if (r.Uid != 0L) Zdo.Set(TombReclaim.K_Uid, r.Uid);
            Bonds.Raised(this, r.Uid); // friends and rivals remember them
            if (r.HasTomb) TombReclaim.Remember(Zdo, r.TombPos, r.OlderTombs);
            Carry.Unpack(Zdo, r.Extra);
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
                Job = Leveling.Pack(this), // the level
                HasHome = HasHome,
                Home = HomePos,
                OwnerId = OwnerId,
                OwnerName = OwnerName,
                Uid = Zdo.GetLong(TombReclaim.K_Uid, 0L),
                Extra = Carry.Pack(Zdo),
                Tier = BiomeTier, // where they came from
                Jobs = $"{(int)MainJob},{Zdo.GetInt(K_Job2, -1)},{Zdo.GetInt(K_Job3, -1)}"
            };
        }

        // ---------- the villager panel ----------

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

        internal bool RequestJob(Player p, JobType j)
        {
            if (!IsMine(p) || CurrentMode == Mode.Wild) return false;
            if (!TierAllows(p, j)) return false;
            m_nview.InvokeRPC("VLG_SetJob", (int)j);
            return true;
        }

        /// <summary>
        /// A job a settlement has opened for them (JobOpen), and room for another trader in their own. Says why not. It's
        /// checked again when they work.
        /// </summary>
        internal bool TierAllows(Player p, JobType j)
        {
            if (!Tiers.On) return true;
            if (!JobOpen(j, out string why))
            {
                p?.Message(MessageHud.MessageType.Center, $"Not yet\n{why}");
                return false;
            }
            SettlementBanner home = Tiers.HomeOf(this);
            string full = j == JobType.Trader && !Holds(JobType.Trader) ? NoTraderRoom(home, this) : "";
            if (full.Length == 0) return true;
            p?.Message(MessageHud.MessageType.Center, full);
            return false;
        }

        /// <summary>Why this settlement has no room for another trader, or "".</summary>
        internal static string NoTraderRoom(SettlementBanner home, Villager except)
        {
            int tier = Tiers.Of(home);
            if (!Tiers.On || home == null || !Tiers.JobOpen(JobType.Trader, tier)) return "";
            int traders = 0;
            foreach (Villager w in Tiers.Workers(home)) if (w != except && w.Holds(JobType.Trader)) traders++;
            int cap = Tiers.TraderCap(tier);
            if (traders < cap) return "";
            return tier < Tiers.Top ? $"{Tiers.Name(tier)}: {cap} trader{(cap == 1 ? "" : "s")}. {Tiers.Name(tier + 1)}: {Tiers.TraderCap(tier + 1)}"
                : $"{Tiers.Name(tier)}: {cap} traders";
        }

        /// <summary>
        /// Whether they'd take this job, with what its button says on hover (the reason too when they wouldn't). At work in
        /// a settlement, that one's tier must have opened it. With you, waiting or never settled, one of your settlements
        /// must have; with no settlement they take none.
        /// </summary>
        internal bool JobOpen(JobType j, out string hint)
        {
            string why = JobClosed(j);
            hint = why.Length > 0 ? $"{JobName(j)}: {why}" : JobName(j);
            return why.Length == 0;
        }

        /// <summary>Why no settlement has opened this job for them yet, or "".</summary>
        internal string JobClosed(JobType j) => JobClosed(j, CurrentMode == Mode.Work ? Tiers.HomeOf(this) : null);

        /// <summary>The same by the settlement they're at work in, or null for one who isn't.</summary>
        internal static string JobClosed(JobType j, SettlementBanner home)
        {
            if (!Tiers.On) return "";
            int need = Tiers.JobTier(j);
            if (home != null) return Tiers.JobOpen(j, Tiers.Of(home)) ? "" : Tiers.OpensAt(need);
            int best = YourTiers.Best(Player.m_localPlayer);
            if (best >= need) return "";
            return best == YourTiers.None && need == Tiers.Camp ? "Needs a settlement"
                : $"opens once a settlement of yours is {(need == Tiers.Outpost ? "an" : "a")} {Tiers.Name(need)}";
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
            return GearSlots.EmptySlots(inv) <= 1 || inv.GetTotalWeight() >= GearSlots.CarryLimit(inv);
        }

        internal bool HasItems(System.Func<ItemDrop.ItemData, bool> pred)
        {
            return Pack.GetAllItems().Any(it => !it.m_equipped && pred(it));
        }

        /// <summary>Every trip goes through the mover: path budget, fire, stuck check, doors.</summary>
        internal bool MoveTo(Vector3 pos, float dist, float dt) => m_mover.MoveTo(pos, dist, dt);

        /// <summary>Until then, the work timer runs at the near rate (set while working at something).</summary>
        internal float HurryUntil;
        private float m_houseAt;
        /// <summary>UsefulPaths' speed for the ground underfoot (1 when off or not installed).</summary>
        internal float PathSpeed = 1f;

        /// <summary>Time.time until which this villager sprints after catching up (see CatchUpSprint).</summary>
        internal float SprintUntil;
        /// <summary>Set by a job run that found nothing to do (the brain then waits a few seconds).</summary>
        internal bool IdleRun;

        internal CampWork m_campWork; // what they're seen doing out at a work camp

        internal void StopMoving() => m_mover.Stop();

        /// <summary>
        /// Swings the equipped tool at a point. True when a swing started. Power = the weapon's second attack, which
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
            if (power && EpicLoot.IsThrowable(w)) power = false; // Epic Loot's Throwable would throw the tool away
            // each swing uses stamina; when out, the villager waits for it to come back.
            float cost = VillagerConfig.SwingStamina.Value;
            if (power && w.m_shared.m_attack != null && w.m_shared.m_secondaryAttack != null && w.m_shared.m_attack.m_attackStamina > 0f)
                cost *= Mathf.Clamp(w.m_shared.m_secondaryAttack.m_attackStamina / w.m_shared.m_attack.m_attackStamina, 1f, 3f);
            cost *= Needs.StaminaFactor(this) * Traits.StaminaFactor(this); // a happy worker tires less; Weak
            cost *= LevelPerks.StaminaUse(this); // levels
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
            // the weapon's own reach (spears and atgeirs up to 3.5 m; it was 2.5 m for everything).
            return WeaponKind.Reach(m_humanoid.GetCurrentWeapon());
        }

        internal bool TryPickup(ItemDrop drop)
        {
            if (!ItemUtil.Loose(drop)) return false;
            if (!drop.CanPickup(false))
            {
                drop.RequestOwn();
                return false;
            }
            bool ok = m_humanoid.Pickup(drop.gameObject, false, false);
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
            if (!Expedition.IsAway(this)) // out at a work camp, the brain runs only its layers for there (AtCamp)
            {
                m_campWork?.Reset();
                if (Expedition.State(this) == Expedition.Back) Expedition.Unload(this); // no longer a miner: into the pack
            }
            bool vanilla = m_brain.Tick(dt);
            if (vanilla) m_mover.VanillaDoors(dt); // the game's AI walks our map through doors: open them for it
            else m_ai.m_timeSinceHurt += dt;       // the game's AI keeps this only while it runs
            return vanilla;
        }

        /// <summary>
        /// Turn to face a way. The game turns creatures toward their look direction every tick, so setting the body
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

        /// <summary>Turns to look at a spot the way a creature turns, over a moment (Face does it at once).</summary>
        internal void TurnTo(Vector3 spot)
        {
            Vector3 dir = spot - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) m_humanoid.SetLookDir(dir.normalized);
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
            if (Wages.OnStrike(this))
            {
                SetStatus($"not working until I'm paid ({Wages.Owed(this)} coins owed{Settlement.For(Center, Radius).WhereCoinsAre()})");
                IdleNearHome(dt);
                return;
            }
            if (TripOrders.Resting(this)) // hurt on a trip: a day off
            {
                SetStatus("hurt on the trip, resting for a day");
                LeaveJob();
                IdleNearHome(dt);
                return;
            }
            if (!TripOrders.Has(this) && Winter.Rests(this)) // ill from the cold or from hunger
            {
                SetStatus("ill, keeping warm at home");
                LeaveJob();
                if (Winter.Hearth(this) is Vector3 hearth && Vector3.Distance(transform.position, hearth) < Radius * 2f)
                {
                    if (Vector3.Distance(transform.position, hearth) > 3.5f) MoveTo(hearth, 2.5f, dt); else StopMoving();
                }
                else IdleNearHome(dt);
                return;
            }
            if (!TripOrders.Has(this) && Needs.OnBreak(this)) // an unhappy worker stops now and then
            {
                SetStatus(Needs.BreakWhy(this)); // or a lazy spell
                IdleNearHome(dt);
                return;
            }

            // past the settlement's worker limit for its tier, they stay home and rest.
            string tierWhy = Tiers.Blocked(this, MainJob);
            if (tierWhy.StartsWith("one too many", System.StringComparison.Ordinal))
            {
                SetStatus(tierWhy + "; raise the settlement for more");
                LeaveJob();
                IdleNearHome(dt);
                return;
            }

            if (CollectTick(dt)) return;

            JobType now = m_scheduler.Choose();
            // a trip to a work camp is seen through (aboard, or back with a load) before an evening job.
            if (now != MainJob && Expedition.MidTrip(this)) now = MainJob;
            // a job the settlement's tier hasn't opened yet: their main job instead if that one is open, else rest.
            if (Tiers.Blocked(this, now).Length > 0 && now != MainJob && Tiers.Blocked(this, MainJob).Length == 0) now = MainJob;
            string locked = Tiers.Blocked(this, now);
            if (locked.Length > 0)
            {
                SetStatus(locked);
                LeaveJob();
                IdleNearHome(dt);
                return;
            }
            if (m_job == null || m_job.Type != now)
            {
                m_job?.Leave();
                m_job = VillagerJob.Create(this, now);
                IdleSince = -1f;
            }
            if (m_job == null) { IdleNearHome(dt); return; }
            m_job.Run(dt);
        }

        /// <summary>Gear the Blacksmith left for them in the pickup chest, then what they asked for, from the chests. True while busy.</summary>
        private bool CollectTick(float dt)
        {
            if (m_pickupErrand != null && m_pickupErrand.Tick(dt)) return true;
            return m_requestErrand != null && m_requestErrand.Tick(dt);
        }

        /// <summary>
        /// The same for a guard on duty, whom the orders layer runs, not the work layer: they go to the smith who calls them,
        /// and collect what was made for them. Fights still come first. True while busy.
        /// </summary>
        internal bool ServiceTick(float dt) => SmithyCall.Tick(this, dt) || CollectTick(dt);

        /// <summary>Spots a farmer has picked and not sown again yet.</summary>
        internal readonly List<FarmerJob.Replant> ToReplant = new List<FarmerJob.Replant>();
        internal string m_spotsText = ""; // as last read from or written on the villager (FarmerJob.KeepSpots)
        internal float m_spotsAt;

        /// <summary>On watch now: the job from an earlier shift lets go of what it was at.</summary>
        internal void LayDownWork() { if (m_job != null) LeaveJob(); }

        /// <summary>Stops the job they were doing (a tier limit sent them home, or a new job or order), and gives up their place on a ship.</summary>
        private void LeaveJob()
        {
            Expedition.GiveUpPlace(this);
            if (m_job == null) return;
            m_job.Leave();
            m_job = null;
        }

        // ---------- death ----------

        /// <summary>What winter killed them with (Winter.RPC_Die), "" for any other death.</summary>
        internal string DiedOf = "";

        private void OnDeath()
        {
            if (IsResident && !Collector.Is(this)) Residents.RaiseFell(Zdo.GetString(Residents.K_Village, ""), Zdo.GetString(Residents.K_Slot, ""), transform.position);
            if (!IsValid || CurrentMode == Mode.Wild) return;
            m_humanoid.UnequipAllItems();
            ClearExtras();
            long uid = TombReclaim.EnsureUid(Zdo); // their tombstone is marked, so they can get it back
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
            WorkLog.Flush(this); // so the record carries all of it
            if (HasHome) // the saga
            {
                Character by = m_humanoid.m_lastHit != null ? m_humanoid.m_lastHit.GetAttacker() : null;
                if (DiedOf.Length > 0) Saga.Note(HomePos, $"{FullName} died of {DiedOf}");
                else Saga.Note(HomePos, $"{FullName} fell{(by != null && by != m_humanoid ? " to " + (by is Player pl ? pl.GetPlayerName() : Localization.instance.Localize(by.m_name)) : "")}");
                Mood.AddAll(HomePos, Mood.Fell, $"{VName} fell", -10f, 2f, this);
                Bonds.Fell(this); // friends grieve
            }
            DeathRecord rec = ToRecord();
            TombReclaim.NoteFall(this, rec, hadGear, transform.position + Vector3.up);
            Respawner.ReportDeath(rec, transform.position);
        }
    }
}
