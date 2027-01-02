using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Base for settlement jobs. Ticked from the AI hook while the villager is set to Work and not fighting.
    /// Shared pieces: walking with a give-up timer, picking up drops, and storing the haul in chests.
    /// </summary>
    internal abstract partial class VillagerJob
    {
        protected readonly Villager V;
        protected VillagerJob(Villager v) { V = v; }

        public abstract Villager.JobType Type { get; }
        public virtual bool HoldsTool => false;
        public abstract void Tick(float dt);

        // ---------- running a job (give-up timer, idle reasons, search budget) ----------

        private float m_lastProgress = Time.time;
        private bool m_idled;
        private int m_waitFrame = -1;
        public int GiveUps;

        /// <summary>Called by the villager instead of Tick: watches for a job stuck on one target.</summary>
        public void Run(float dt)
        {
            // called to the Blacksmith or Tanner (an upgrade, broken gear): that comes first
            if (!TripOrders.Leaving(V) && SmithyCall.Tick(V, dt)) // a trip comes before that
            {
                m_restUntil = -1f;
                m_lastProgress = Time.time; // not stuck on its own work
                StopIdleLife();
                return;
            }
            // what they carry from a drop-off chest is put away before anything else, but someone hurt can't wait for that
            if ((ChecksSlowly || !Sorts) && !TripOrders.Leaving(V) && PutAway(dt))
            {
                m_restUntil = V.IdleSince = -1f;
                m_lastProgress = Time.time;
                JobReport.Working(V);
                return;
            }
            // on a building's crew, or a free hand where one's going up
            if (!TripOrders.Leaving(V) && V.Building.Resident(dt, !ChecksSlowly))
            {
                m_restUntil = -1f;
                m_lastProgress = Time.time;
                StopIdleLife();
                JobReport.Working(V);
                return;
            }
            // idle: resting (in the Tavern) until it's time to look for work again
            if (Time.time < m_restUntil)
            {
                m_idled = true;
                V.IdleRun = true;
                Rest(dt, m_restWhy);
                JobReport.Watch(V, null, null, 0f, true);
                return;
            }
            m_idled = false;
            GiveUpWhenStuck();
            Tick(dt);
            if (!m_idled && !Waiting) { V.IdleSince = -1f; JobReport.Working(V); StopIdleLife(); }
            // what the job is on, and the stuck watcher
            JobReport.Watch(V, Busy ? BusyWith : null, WatchPos, Time.time - m_lastProgress, m_idled);
        }

        /// <summary>Drops what the job is on when nothing has come of it for too long. A job run as part of another asks this itself.</summary>
        protected void GiveUpWhenStuck()
        {
            if (!Busy || Time.time - m_lastProgress <= VillagerConfig.GiveUpSeconds.Value) return;
            GiveUps++;
            JobReport.Problem(V, $"gave up on {BusyWith}: no work done for {VillagerConfig.GiveUpSeconds.Value:0} s (left alone for 2 minutes)", true);
            Abandon();
            Progress();
        }

        /// <summary>Where the job is heading, for the report's distance (the current target, else where it last walked to).</summary>
        protected virtual Vector3? WatchPos => m_target ? m_target.transform.position : (m_trip.On ? m_goPos : (Vector3?)null);

        /// <summary>Called when the villager switches to another job or stops working.</summary>
        public virtual void Leave()
        {
            m_restUntil = -1f;
            StopIdleLife();
            DropRequest();
            DropSort();
            Claims.Release(V);
            V.StopMoving();
            V.HandsOff();
        }

        /// <summary>Something got done (a hit landed, an item picked up, stored, fetched or delivered).</summary>
        protected void Progress() { m_lastProgress = Time.time; m_noWorkSince = -1f; }

        /// <summary>True while the job is working toward a target (so the give-up timer applies).</summary>
        protected virtual bool Busy => m_target != null;
        protected virtual string BusyWith => m_target ? m_target.name : "a target";

        /// <summary>Drops whatever the job is stuck on and leaves it alone for 2 minutes.</summary>
        protected virtual void Abandon()
        {
            DropRequest();
            m_batch.Clear();
            if (m_target) Ignore(m_target, 120f);
            m_target = null;
            m_targetCollider = null;
            m_fetchFrom = null;
            if (m_hive) Ignore(m_hive, 120f);
            m_hive = null;
            Claims.Release(V);
        }

        /// <summary>
        /// Nothing to do: says why on the hover text, records when idling started (the scheduler reads it) and waits near home.
        /// Does nothing on a frame where a search was only put off by the search budget.
        /// </summary>
        protected void Idle(string reason, float dt)
        {
            if (Waiting) return;
            m_idled = true;
            V.IdleRun = true;
            V.SetStatus(reason);
            JobReport.Blocked(V, reason);
            if (V.IdleSince < 0f) V.IdleSince = Time.time;
            m_lastProgress = Time.time; // not stuck, but no work done either (see StoreWhenIdle)
            if (StoreGoods(dt)) return;  // what a job was carrying when it was cut short
            if (ReturnLoans(dt)) return; // borrowed tools go back after a while with nothing to do
            if (SortTick(dt)) { V.IdleSince = -1f; return; } // the drop-off chests
            // idle for a while: rest, and look for work again only now and then
            float every = VillagerConfig.IdleCheckSeconds.Value;
            if (ChecksSlowly && every > 0f && Time.time - V.IdleSince >= VillagerConfig.IdleStartSeconds.Value)
            {
                m_restUntil = Time.time + every * UnityEngine.Random.Range(2f / 3f, 4f / 3f);
                m_restWhy = reason;
            }
            Rest(dt, reason);
        }

        /// <summary>False for jobs that must notice work at once (healers, traders): they never rest between looks.</summary>
        protected virtual bool ChecksSlowly => true;

        /// <summary>Something turned up while they rested: they look for work again at once.</summary>
        protected void WakeUp()
        {
            m_restUntil = -1f;
            V.IdleSince = -1f;
            StopIdleLife();
        }

        private float m_restUntil = -1f;
        private string m_restWhy = "";

        /// <summary>Asks the search budget for one area search this frame.</summary>
        protected bool TakeSearch()
        {
            if (SearchBudget.TryTake()) return true;
            m_waitFrame = Time.frameCount;
            return false;
        }

        /// <summary>True on a frame where this job's search had to wait for the budget: not a reason to give up or idle.</summary>
        protected bool Waiting => m_waitFrame == Time.frameCount;

        /// <summary>Not ignored and not claimed by another villager.</summary>
        protected bool Free(Component c) => c != null && !IsIgnored(c) && !Claims.TakenByOther(V, c) && !Here.IsWarded(c); // wards

        private Settlement m_here;
        private int m_hereFrame = -1;
        /// <summary>This villager's settlement, looked up once a frame.</summary>
        protected Settlement Here
        {
            get
            {
                if (m_hereFrame != Time.frameCount || m_here == null) { m_here = Settlement.For(V.Center, V.Radius); m_hereFrame = Time.frameCount; }
                return m_here;
            }
        }

        public static VillagerJob Create(Villager v, Villager.JobType type) => JobInfo.Of(type).Make(v);

        // ---------- targets we gave up on ----------

        private readonly Dictionary<int, float> m_ignored = new Dictionary<int, float>();

        protected void Ignore(UnityEngine.Object o, float seconds)
        {
            if (!o) return;
            m_ignored[o.GetInstanceID()] = Time.time + seconds;
            if (o is Container) m_chestIgnored = Mathf.Max(m_chestIgnored, Time.time + seconds);
        }

        private float m_chestIgnored = -1f; // some chest is left alone until then

        /// <summary>How many of an item ($name) there are in the pack and in the settlement's chests, but for chests it couldn't get to.</summary>
        protected int InReach(string shared)
        {
            int n = CraftUtil.InChests(Here, shared);
            if (n > 0 && Time.time < m_chestIgnored)
                foreach (Container c in Here.Chests())
                    if (IsIgnored(c)) n -= c.GetInventory().CountItems(shared);
            if (n > 0) n = Mathf.Min(n, StockControl.Spare(Here, shared)); // the Stock tab's minimum stays
            return V.Pack.CountItems(shared) + Mathf.Max(0, n);
        }

        /// <summary>For idle reasons: there's none of an item ($name) to use, or only what the Stock tab keeps back.</summary>
        protected string NoneOf(string shared) => StockControl.HeldBack(Here, shared)
            ? $"only the {StockControl.MinOf(Here, shared)} {Loc.Of(shared)} the Stock tab keeps back" : $"no {Loc.Of(shared)} in the chests";

        /// <summary>The same for everything at once, without what's set aside for someone (what a craft may use).</summary>
        protected Dictionary<string, int> AllInReach()
        {
            Dictionary<string, int> have = CraftUtil.Available(Here, V.Pack);
            if (Time.time >= m_chestIgnored) return have;
            foreach (Container c in Here.Chests())
            {
                if (!IsIgnored(c)) continue;
                foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                    if (!Pickup.Reserved(it) && have.TryGetValue(it.m_shared.m_name, out int n)) have[it.m_shared.m_name] = Mathf.Max(0, n - it.m_stack);
            }
            return have;
        }

        protected bool IsIgnored(UnityEngine.Object o)
        {
            return o && m_ignored.TryGetValue(o.GetInstanceID(), out float until) && Time.time < until;
        }

        // ---------- walking ----------

        protected enum Go { Moving, Arrived, GaveUp }
        private TripClock m_trip;
        /// <summary>They've been elsewhere since: the next GoTo is a walk of its own, even to the same thing.</summary>
        protected void NewTrip() => m_trip.On = false;
        private Vector3 m_goPos;

        /// <summary>The highest tool tier among unbroken pack items that match, or -1 when there are none.</summary>
        protected int BestToolTier(Func<ItemDrop.ItemData, bool> kind)
        {
            int best = -1;
            foreach (ItemDrop.ItemData it in V.Pack.GetAllItems())
                if (kind(it) && !(it.m_shared.m_useDurability && it.m_durability <= 0f)) best = Mathf.Max(best, it.m_shared.m_toolTier);
            return best;
        }

        /// <summary>An object's name without the game's "(Clone)".</summary>
        protected static string Clean(string name) => string.IsNullOrEmpty(name) ? "something" : name.Replace("(Clone)", "").Trim();

        /// <summary>
        /// Walks to something (or, with no key, to a place) until within reach. Given up after 25 s without coming closer, and
        /// then left alone for 2 minutes. Each spot of a field is a trip of its own, with its own time and its own side to stand.
        /// </summary>
        protected Go GoTo(UnityEngine.Object key, Vector3 pos, float reach, float dt, bool spots = true)
        {
            Vector3 d = pos - V.transform.position;
            float flat = new Vector2(d.x, d.z).magnitude;
            if (TripRules.Begin(ref m_trip, key ? key.GetInstanceID() : 0, !key || key is AreaMarker, pos.x, pos.y, pos.z, flat, Time.time)) m_goSpot = null;
            m_goPos = pos;
            if (flat < 8f && key is Container near) ChestUtil.Prepare(near); // taken over on the way, so it's settled on arrival
            bool atSpot = false;
            if (m_goSpot.HasValue)
            {
                Vector3 ds = m_goSpot.Value - V.transform.position;
                atSpot = new Vector2(ds.x, ds.z).magnitude <= 0.6f && Mover.SameFloor(V.transform.position, m_goSpot.Value) && flat <= reach + 1f;
            }
            // a workstation, bed or chair is used from its own side: in sight, no wall or floor between
            bool sameFloor = Mover.SameFloor(V.transform.position, pos);
            bool sight = !(flat <= reach + 0.5f && sameFloor && key is Component used && Furniture.NeedsSight(key))
                || Furniture.InSight(V.transform.position, used, pos);
            bool walledOff = !sight && flat <= reach + 0.5f && sameFloor;
            if ((flat <= reach && sameFloor && sight) || atSpot // same floor, not one up or down
                || (key is Container chestKey && ChestWalk.InReach(V.transform.position, chestKey)))
            {
                V.StopMoving();
                TripRules.Arrived(ref m_trip, Time.time);
                if (key is Container at && !ChestUtil.Settled(at)) return Go.Moving; // it was closer than that: a second's wait
                return Go.Arrived;
            }
            // no closer for a while: stand somewhere else around it (once per trip).
            if (TripRules.Closer(ref m_trip, flat, Time.time)) m_lastProgress = Time.time; // a long walk that's going well isn't being stuck
            // a chest gets its spot at once (they're mostly against walls or among other pieces).
            bool chest = key is Container && flat < 12f;
            if (spots && !m_goSpot.HasValue && VillagerConfig.StandSpotTries.Value > 0
                && (chest || walledOff || (Time.time - m_trip.BestAt > VillagerConfig.StandSpotAfter.Value && flat < 6f)))
            {
                m_trip.BestAt = Time.time;
                m_goSpot = FindStandSpot(key as Component, pos, Mathf.Max(reach, 1.2f));
                if (!m_goSpot.HasValue) m_goSpot = pos + Vector3.up * 1000f; // none found: don't look again this trip
            }
            if (V.m_mover != null && V.m_mover.KeptOut)
            {
                JobReport.Problem(V, $"couldn't get to {(key ? Clean(key.name) : "a spot")}: a door closed to villagers is in the way (left alone for 2 minutes)", true);
                Ignore(key, 120f);
                m_trip.On = false;
                V.StopMoving();
                return Go.GaveUp;
            }
            if (TripRules.Overdue(m_trip, Time.time))
            {
                Mover mv = V.m_mover;
                string why = walledOff
                    ? $"couldn't use {(key ? Clean(key.name) : "it")}: a wall or another piece is between it and every spot to stand by it (left alone for 2 minutes)"
                    : mv != null && mv.ShortRoute
                    ? $"couldn't get to {(key ? Clean(key.name) : "a spot")}: the only way found ends {Mathf.Abs(mv.ShortBy):0.0} m {(mv.ShortBy > 0f ? "below" : "above")} it, so no stairs or ramp they can use reach its floor (left alone for 2 minutes)"
                    : $"couldn't get to {(key ? Clean(key.name) : "a spot")}: still {flat:0.0} m away and {d.y:0.0} m up after {Time.time - m_trip.Since:0} s (left alone for 2 minutes)";
                JobReport.Problem(V, why, true);
                Ignore(key, 120f);
                m_trip.On = false;
                V.StopMoving();
                return Go.GaveUp;
            }
            if (m_goSpot.HasValue && m_goSpot.Value.y < pos.y + 500f) V.MoveTo(m_goSpot.Value, 0.4f, dt);
            else V.MoveTo(pos, Mathf.Max(0.5f, reach * 0.7f), dt);
            return Go.Moving;
        }

        private Vector3? m_goSpot;

        // ---------- picking up drops ----------

        private ItemDrop m_pickTarget;
        protected float m_pickScan;
        private int m_pickTries;

        /// <summary>Walks to and picks up loose items that match. True while busy.</summary>
        protected bool HandlePickup(float dt, Func<string, bool> wanted)
        {
            if (V.PackNearlyFull()) return false;

            if (m_pickTarget == null || !m_pickTarget.m_nview || !m_pickTarget.m_nview.IsValid())
            {
                m_pickTarget = null;
                if (Time.time < m_pickScan || !TakeSearch()) return false;
                m_pickScan = Time.time + Perf.Wait(2f);
                Func<ItemDrop, bool> ok = d => ItemUtil.Loose(d) && !IsIgnored(d) && !KeeperJob.IsFeed(d) && wanted(ItemUtil.PrefabName(d))
                    && !Junked(ItemUtil.PrefabName(d)); // leave animal feed alone; And junk dropped because the chests are full
                m_pickTarget = Scan.Nearest<ItemDrop>(V.Center, V.Radius, V.transform.position, ok, out _);
                // also around this job's markers outside the settlement (mining markers past its edge)
                if (m_pickTarget == null)
                    foreach (AreaMarker m in ExtraAreas())
                    {
                        if (!m) continue;
                        m_pickTarget = Scan.Nearest<ItemDrop>(m.transform.position, m.Radius + 4f, V.transform.position, ok, out _);
                        if (m_pickTarget != null) break;
                    }
                m_pickTries = 0;
                if (m_pickTarget == null) return false;
            }

            V.SetStatus("picking up");
            Go g = GoTo(m_pickTarget, m_pickTarget.transform.position, 1.3f, dt);
            if (g == Go.GaveUp) { m_pickTarget = null; return false; }
            if (g == Go.Arrived)
            {
                if (V.TryPickup(m_pickTarget)) { m_pickTarget = null; Progress(); if (Perf.NextTaskAtOnce) m_pickScan = 0f; } // High: the next one at once
                else if (++m_pickTries > 40)
                {
                    Ignore(m_pickTarget, 120f);
                    m_pickTarget = null;
                }
            }
            return true;
        }

        // ---------- storing the haul ----------

        private bool m_storing;
        private Container m_storeChest;
        private float m_noChestUntil;
        private float m_noWorkSince = -1f;  // when the job last found nothing to do, with no work done since
        private double m_storedAt = -1.0;   // game time of the last trip to the chests

        private const float StoreIdleSeconds = 15f; // this long with nothing to do: the haul goes to the chests

        /// <summary>
        /// For a job that found nothing to do this moment: stores its haul only once there's been nothing to do for
        /// StoreIdleSeconds, or half a game day has gone by since the last trip to the chests (so twice a day at most
        /// for a busy worker). A full pack is stored at once anyway (HandleStore with force off, at the top of each job).
        /// A short wait between tasks (the next spot to plant, the next tree) no longer sends them off to the chests.
        /// </summary>
        protected bool StoreWhenIdle(float dt, Func<ItemDrop.ItemData, bool> pred)
        {
            if (m_storing) return HandleStore(dt, pred, true);
            if (!V.HasItems(pred)) return false;
            if (m_noWorkSince < 0f) m_noWorkSince = Time.time;
            double now = ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : Time.time;
            if (m_storedAt < 0.0) m_storedAt = now; // counted from when the job started
            float day = EnvMan.instance ? Mathf.Max(60f, (float)EnvMan.instance.m_dayLengthSec) : 1800f;
            bool due = Time.time - m_noWorkSince >= StoreIdleSeconds || now - m_storedAt >= day * 0.5f;
            return due && HandleStore(dt, pred, true);
        }

        /// <summary>
        /// Carries matching items to a chest with room. Starts when the pack is nearly full,
        /// or when force is set and there is anything to store. True while busy.
        /// </summary>
        protected bool HandleStore(float dt, Func<ItemDrop.ItemData, bool> pred, bool force)
        {
            if (!m_storing)
            {
                if (Time.time < m_noChestUntil) return false;
                if (!(force || V.PackNearlyFull()) || !V.HasItems(pred)) return false;
                m_storing = true;
                m_storeChest = null;
            }
            if (!V.HasItems(pred)) { m_storing = false; return false; }

            if (m_storeChest == null || !ChestUtil.IsUsableChest(m_storeChest))
            {
                m_storeChest = ChestUtil.FindChestWithRoom(V.Center, V.Radius, V.Pack, pred, V.transform.position, StoreIn, IsIgnored);
                if (m_storeChest == null && Time.time < m_chestIgnored
                    && ChestUtil.FindChestWithRoom(V.Center, V.Radius, V.Pack, pred, V.transform.position, StoreIn) != null)
                {
                    // there is room, but only where they couldn't get to: nothing is junk for that
                    V.SetStatus("can't get to a chest with room");
                    m_storing = false;
                    m_noChestUntil = Time.time + 20f;
                    return false;
                }
                if (m_storeChest == null)
                {
                    // every chest full: drop the junk and go on with the rest
                    if (DropJunk(pred) > 0 && !V.HasItems(pred)) { m_storing = false; Progress(); return false; }
                    V.SetStatus("no chest with room");
                    // which items, so it's clear whether chests are full or the signs send them nowhere
                    ItemDrop.ItemData first = V.Pack.GetAllItems().FirstOrDefault(it => !it.m_equipped && pred(it));
                    JobReport.Problem(V, $"no chest with room for {(first != null ? Loc.Of(first.m_shared.m_name) : "what they carry")}"
                        + $" in the settlement's {string.Join(" or ", StoreIn.Select(r => r.ToString()))} chests, or its other chests when it has no such sign (tries again in 20 s)");
                    m_storing = false;
                    m_noChestUntil = Time.time + 20f;
                    return false;
                }
            }

            V.SetStatus("storing");
            Go g = GoTo(m_storeChest, m_storeChest.transform.position, 2f, dt);
            if (g == Go.GaveUp) { m_storeChest = null; m_storing = false; return false; }
            if (g == Go.Arrived)
            {
                Dictionary<string, int> got = new Dictionary<string, int>(); // what went in, for the level bonus
                int stored = ChestUtil.Deposit(m_storeChest, V.Pack, pred, (prefab, n) =>
                {
                    WorkLog.Stored(V, prefab, n); // the work log
                    got[prefab] = (got.TryGetValue(prefab, out int had) ? had : 0) + n;
                });
                StoreBonus(m_storeChest, got);
                if (stored > 0) { Progress(); Leveling.Work(V, stored * 0.25f); Here.StockChanged(); } // counted in the chests from now on, not in the pack
                m_storedAt = ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : Time.time;
                m_storeChest = null;
                if (!V.HasItems(pred)) m_storing = false;
            }
            return true;
        }

        /// <summary>
        /// After HandleStore, in jobs that bring things in: the pack is as good as full still, so there's nowhere for more to
        /// go. They stop until a chest has room, rather than fell and hunt for nothing. True while waiting for that.
        /// </summary>
        protected bool NoRoomLeft(float dt, Func<ItemDrop.ItemData, bool> pred)
        {
            if (!V.PackReady || !V.PackNearlyFull()) return false;
            Claims.Release(V); // someone with room may have what they were at
            Idle(!V.HasItems(pred) ? "their pack is too full to bring anything in" : Time.time < m_chestIgnored ? "can't get to a chest with room" : "no chest with room", dt);
            return true;
        }

        /// <summary>The chance each item stored is matched by one more, from the villager's level (0 for most jobs).</summary>
        protected virtual float StoreBonusChance(string prefab) => 0f;

        /// <summary>The level bonus on what was just stored, put in the same chest (what doesn't fit is lost).</summary>
        private void StoreBonus(Container chest, Dictionary<string, int> got)
        {
            if (chest == null || got.Count == 0) return;
            foreach (KeyValuePair<string, int> kv in got)
            {
                int extra = LevelPerks.Extra(kv.Value, StoreBonusChance(kv.Key));
                if (extra <= 0) continue;
                int put = ChestUtil.Put(chest, kv.Key, extra);
                if (put > 0) WorkLog.Stored(V, kv.Key, put);
            }
        }

        /// <summary>Building roles whose chests this job stores in first (then the Storehouse, then any usable chest).</summary>
        protected virtual RoleSign.Role[] StoreIn => new[] { RoleSign.Role.Storehouse };

        // ---------- shared tool work (chopping and mining) ----------

        protected Component m_target;
        protected Collider m_targetCollider;
        private float m_targetScan;

        /// <summary>Walk up to the current target and swing at it with whatever is equipped.</summary>
        protected void WorkOnTarget(float dt, string status)
        {
            V.SetStatus(status);
            V.HurryUntil = Time.time + 1f; // swinging keeps the near rate, far from players too
            if (m_standFor != m_target.GetInstanceID()) ResetSpot(m_target);
            Vector3 from = m_stand ?? V.transform.position;
            Vector3 p = m_targetCollider ? m_targetCollider.ClosestPointOnBounds(from) : m_target.transform.position;
            float reach = V.Reach();

            // a stand spot, once the walk stops getting closer or swings don't land.
            Go g = m_stand.HasValue ? GoTo(m_target, m_stand.Value, 0.6f, dt, false) : GoTo(m_target, p, reach, dt, false);
            if (g == Go.GaveUp) { m_target = null; return; }
            if (g == Go.Moving)
            {
                if (!m_stand.HasValue && Time.time - m_approachSince > VillagerConfig.StandSpotAfter.Value)
                {
                    Vector3? s = FindStandSpot(m_target, p, reach);
                    m_approachSince = Time.time;
                    if (s.HasValue)
                    {
                        m_stand = s;
                    }
                }
                return;
            }

            // Arrived. Nothing else in the way of the swing (another rock, a wall, a fence)?
            if (VillagerConfig.StandSpotTries.Value > 0 && !ClearLine(m_target, V.transform.position, p))
            {
                NewSpot(p, "something is in the way of the swing");
                return;
            }
            bool swung = V.SwingAt(p, PowerSwing(p));
            Claims.Claim(V, m_target);
            // A target with saved health counts as progress only when the health goes down;
            // one without (some rocks keep it per piece) counts every swing.
            ZNetView nv = m_target ? m_target.GetComponentInParent<ZNetView>() : null;
            float health = nv != null && nv.IsValid() ? nv.GetZDO().GetFloat("health", -12345f) : -12345f;
            if (health == -12345f || health < m_lastHealth || m_lastHealthOf != m_target) Progress();
            if (health != -12345f && health < m_lastHealth && m_lastHealthOf == m_target) Leveling.Work(V, 1f);
            m_lastHealth = health;
            m_lastHealthOf = m_target;

            // swings that don't land. Each new swing checks whether the one before took any health off; rocks that
            // keep health per piece (MineRock5) can't be checked this way and are left to the stuck watcher.
            if (swung && !(m_target is MineRock5) && VillagerConfig.StandSpotTries.Value > 0)
            {
                if (m_swingOf == m_target && health >= m_healthAtSwing - 0.01f) m_drySwings++;
                else if (m_swingOf == m_target) m_drySwings = 0;
                m_healthAtSwing = health;
                m_swingOf = m_target;
                if (m_drySwings >= VillagerConfig.DrySwings.Value) NewSpot(p, $"{m_drySwings} swings in a row didn't land");
            }
        }

        private float m_lastHealth;
        private Component m_lastHealthOf;

        /// <summary>
        /// Keeps the current target while stillOk says so; otherwise runs scan right away.
        /// If a scan finds nothing, the next scan waits a few seconds.
        /// </summary>
        protected bool KeepOrFindTarget(Func<Component, bool> stillOk, Func<Component> scan)
        {
            if (m_target != null && m_target && !IsIgnored(m_target) && stillOk(m_target) && !LostClaim(m_target)) return true;
            if (m_target != null) Claims.Release(V);
            m_target = null;
            m_targetCollider = null;
            if (Time.time < m_targetScan || !TakeSearch()) return false;
            m_scanCollider = null;
            m_target = scan();
            m_targetCollider = m_target != null ? m_scanCollider : null;
            if (m_target == null) m_targetScan = Time.time + Perf.Wait(3f); // PerformanceMode
            else { Claims.Claim(V, m_target); Progress(); }
            return m_target != null;
        }

        private Collider m_scanCollider;

        /// <summary>
        /// Two villagers run on different PCs can claim the same target in the same moment.
        /// Then the one with the lower id keeps it and the other looks for another.
        /// </summary>
        private bool LostClaim(Component target) => Claims.TakenByOther(V, target) && Claims.OtherWins(V, target);

        /// <summary>Markers whose areas this job also works in (and picks up drops around). None by default.</summary>
        protected virtual List<AreaMarker> ExtraAreas() => s_noAreas;
        private static readonly List<AreaMarker> s_noAreas = new List<AreaMarker>();

        /// <summary>
        /// The nearest T on the settlement's work board for this rule: 'shared' is the job's test, the same for
        /// every worker (checked once for the settlement); this worker then skips only what's claimed, warded or given up.
        /// cached: from the settlement's 10 s scan (standing trees and rocks), else the shared one of a few seconds.
        /// </summary>
        protected Component NearestOnBoard<T>(string rule, Func<T, bool> shared, bool cached = true) where T : Component
        {
            string before = m_skipped;
            m_skipped = "";
            T found = Scan.NearestOnBoard(V.Center, V.Radius, V.transform.position, rule, shared, (T c) => Free(c), out Collider col, cached,
                                          () => m_skipped, out string note);
            m_skipped = note.Length > 0 ? note : before;
            if (found != null) { m_scanCollider = col; return found; }
            foreach (AreaMarker m in ExtraAreas()) // also inside this job's markers where they reach past the settlement's edge
            {
                if (!m || Vector3.Distance(m.transform.position, V.Center) + m.Radius <= V.Radius) continue;
                found = Scan.NearestOnBoard(m.transform.position, m.Radius, V.transform.position, rule, shared, (T c) => Free(c), out col, false, null, out _);
                if (found != null) { m_scanCollider = col; break; }
            }
            return found;
        }

        /// <summary>The nearest T on the board of any of these markers (the marker's own area is part of the rule).</summary>
        protected Component NearestOnBoardInMarkers<T>(List<AreaMarker> markers, string rule, Func<T, bool> shared) where T : Component
        {
            T best = null;
            Collider bestCol = null;
            float bestDist = float.MaxValue;
            foreach (AreaMarker m in markers)
            {
                if (!m) continue;
                AreaMarker mk = m;
                T found = Scan.NearestOnBoard(m.transform.position, m.Radius, V.transform.position, rule, (T c) => shared(c) && mk.Covers(c.transform.position),
                                              (T c) => Free(c), out Collider col, false, null, out _);
                if (found == null) continue;
                float d = Vector3.Distance(found.transform.position, V.transform.position);
                if (d < bestDist) { best = found; bestCol = col; bestDist = d; }
            }
            if (best != null) m_scanCollider = bestCol;
            return best;
        }

        // ---------- fetching from settlement chests ----------

        protected enum Trip { Walking, Took, Nothing, NoChest, Unreachable }

        /// <summary>
        /// One trip to a settlement chest: finds the nearest holding something wanted (unless one is already chosen),
        /// walks there and, on arriving, runs take (which says how many it took). Unreachable chests are left alone for
        /// ignoreFor seconds when that's above 0. The chest is forgotten once the trip is over, either way.
        /// </summary>
        protected Trip ChestTrip(float dt, ref Container chest, Func<ItemDrop.ItemData, bool> wanted, string status,
            Func<Container, int> take, float ignoreFor = 0f)
        {
            if (chest == null || !ChestUtil.IsUsableChest(chest))
            {
                chest = ChestUtil.FindChestWith(V.Center, V.Radius, wanted, V.transform.position, IsIgnored);
                if (chest == null) return Trip.NoChest;
            }
            V.SetStatus(status);
            Go g = GoTo(chest, chest.transform.position, 2f, dt);
            if (g == Go.GaveUp)
            {
                if (ignoreFor > 0f) Ignore(chest, ignoreFor);
                chest = null;
                return Trip.Unreachable;
            }
            if (g != Go.Arrived) return Trip.Walking;
            int took = take(chest);
            chest = null;
            if (took <= 0) return Trip.Nothing;
            Progress();
            return Trip.Took;
        }

        private Container m_fetchFrom;

        /// <summary>
        /// Walks to a settlement chest holding the item and takes up to 'amount'.
        /// True while busy or once some arrived in the pack; false when no chest has any.
        /// </summary>
        protected bool FetchFromChests(float dt, string sharedName, int amount)
        {
            bool Same(ItemDrop.ItemData it) => it.m_shared.m_name == sharedName;
            Trip t = ChestTrip(dt, ref m_fetchFrom, Same, "fetching " + Loc.Of(sharedName),
                c => ChestUtil.Take(c, V.Pack, Same, amount));
            if (t == Trip.Walking) return true;
            return (t == Trip.Took || t == Trip.Nothing) && V.Pack.CountItems(sharedName) > 0;
        }

        // ---------- planting inside field and forest markers ----------

        private class Spot
        {
            public AreaMarker Marker;
            public PlantInfo Info;
            public Vector3 Pos;
            public bool Cultivated;
            public float WaitUntil;
        }

        private Spot m_spot;
        private float m_spotScan;
        private readonly Dictionary<Vector3Int, float> m_badSpots = new Dictionary<Vector3Int, float>();

        /// <summary>
        /// Plants one free spot at a time inside this settlement's markers of the given kind,
        /// using seeds from the pack or the chests. True while busy.
        /// </summary>
        protected bool PlantInAreas(float dt, AreaMarker.Kind kind)
        {
            if (BatchTick()) return true; // the rest of a grid, planted from where they stand
            if (m_spot == null || !m_spot.Marker)
            {
                m_spot = null;
                if (Time.time < m_spotScan || !TakeSearch()) return false;
                m_spotScan = Time.time + Perf.Wait(5f);
                m_spot = FindSpot(kind);
                if (m_fsMore) m_spotScan = 0f; // out of time: the rest of the fields on the next run
                if (m_spot == null) return false;
            }

            PlantInfo info = m_spot.Info;
            if (V.Pack.CountItems(info.SeedShared) <= 0)
            {
                if (!FetchFromChests(dt, info.SeedShared, VillagerConfig.FarmerSeedFetch.Value))
                {
                    m_spot = null;
                    m_spotScan = Time.time + Perf.Wait(20f);
                    return false;
                }
                return true;
            }

            V.SetStatus(kind == AreaMarker.Kind.Field ? "planting " + info.Label : "planting a " + info.Label);
            Go g = GoTo(m_spot.Marker, m_spot.Pos, 1.4f, dt);
            if (g == Go.GaveUp) { MarkBad(m_spot.Pos); m_spot = null; return false; }
            if (g != Go.Arrived) return true;

            if (Time.time < m_spot.WaitUntil) return true;
            if (!PlantTable.HasRoom(m_spot.Pos, info)) { m_spot = null; return true; }

            if (info.Plant.m_needCultivatedGround && !PlantTable.IsCultivated(m_spot.Pos))
            {
                if (m_spot.Cultivated || !PlantTable.Cultivate(m_spot.Pos))
                {
                    MarkBad(m_spot.Pos); // the ground wouldn't take it
                    m_spot = null;
                    return true;
                }
                m_spot.Cultivated = true;
                m_spot.WaitUntil = Time.time + 0.7f;
                return true;
            }

            Vector3 pos = m_spot.Pos;
            if (PlantTable.Ground(ref pos))
            {
                PlantTable.Place(info, pos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), V.OwnerId);
                if (!LevelPerks.KeepSeed(V)) V.Pack.RemoveItem(info.SeedShared, 1); // a level 15 farmer now and then keeps the seed
                Progress();
                Leveling.Work(V, 0.5f);
                if (kind == AreaMarker.Kind.Field) StartBatch(m_spot.Marker, info, pos);
                m_spotScan = 0f; // straight on to the next free spot: a field is planted in one go
            }
            m_spot = null;
            return true;
        }

        // ---------- planting a grid at once ----------
        // Like the mods that plant many at once: after the first seed of a stop, the farmer plants the rest of a
        // square around it (GridSize: bigger with their level, up to FarmerGridMax) (at the crop's spacing, lined up with the field's grid) without
        // walking, a moment apart, cultivating as they go. Spots that don't fit (no room, outside the field, bad ground)
        // are skipped.

        private readonly Queue<Vector3> m_batch = new Queue<Vector3>();
        private AreaMarker m_batchMarker;
        private PlantInfo m_batchInfo;
        private float m_batchNext;

        /// <summary>The square a farmer plants at a stop, by level: 1-3 one, 4-7 two by two, 8-11 three by three...</summary>
        internal static int GridSize(Villager v) =>
            Mathf.Clamp(1 + Leveling.Level(v) / 4, 1, Mathf.Clamp(VillagerConfig.FarmerGrid.Value, 1, 7));

        private void StartBatch(AreaMarker marker, PlantInfo info, Vector3 at)
        {
            m_batch.Clear();
            int n = GridSize(V);
            if (n <= 1 || marker == null || info == null) return;
            int k = n / 2, lo = -k, hi = n - 1 - k;
            for (int dz = lo; dz <= hi; dz++)
                for (int dx = lo; dx <= hi; dx++)
                    if (dx != 0 || dz != 0) m_batch.Enqueue(at + new Vector3(dx * info.Spacing, 0f, dz * info.Spacing));
            m_batchMarker = marker;
            m_batchInfo = info;
            m_batchNext = Time.time + 0.35f;
        }

        private bool BatchTick()
        {
            if (m_batch.Count == 0) return false;
            if (!m_batchMarker || m_batchInfo == null || V.Pack.CountItems(m_batchInfo.SeedShared) <= 0) { m_batch.Clear(); return false; }
            if (Time.time < m_batchNext) return true;
            V.SetStatus("planting " + m_batchInfo.Label);
            Vector3 pos = m_batch.Dequeue();
            if (!SpotFits(m_batchMarker, m_batchInfo, ref pos)) return true; // skipped at once, next one on the next frame
            if (m_batchInfo.Plant.m_needCultivatedGround && !PlantTable.IsCultivated(pos) && !PlantTable.Cultivate(pos)) { MarkBad(pos); return true; }
            PlantTable.Place(m_batchInfo, pos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), V.OwnerId);
            if (!LevelPerks.KeepSeed(V)) V.Pack.RemoveItem(m_batchInfo.SeedShared, 1); // a level 15 farmer now and then keeps the seed
            Progress();
            Leveling.Work(V, 0.5f);
            Vector3 look = pos - V.transform.position; look.y = 0f;
            if (look.sqrMagnitude > 0.01f) V.Face(look); // and the look direction, or the game turns them back
            m_batchNext = Time.time + 0.35f;
            return true;
        }

        /// <summary>The same tests FindSpot makes: inside the field (and off its post or gate and fence), good ground, room.</summary>
        private bool SpotFits(AreaMarker marker, PlantInfo info, ref Vector3 pos)
        {
            Vector3 c = marker.transform.position;
            float dx = pos.x - c.x, dz = pos.z - c.z, r = marker.Radius - 0.3f;
            if (dx * dx + dz * dz > r * r || dx * dx + dz * dz < 1.5f * 1.5f) return false;
            if (marker.m_fenced ? !FencedSpot(marker, pos) : !marker.Covers(pos)) return false;
            if (IsBad(pos) || !PlantTable.Ground(ref pos)) return false;
            return PlantTable.HasRoom(pos, info);
        }

        // a search through full fields (a physics check at every spot) took 67 ms in one go; it now stops after
        // 3 ms and goes on from the same spot on the next run.
        private List<AreaMarker> m_fsMarkers;
        private AreaMarker.Kind m_fsKind;
        private int m_fsIdx;
        private float m_fsX, m_fsZ;
        private bool m_fsMore;

        private Spot FindSpot(AreaMarker.Kind kind)
        {
            if (!m_fsMore || m_fsMarkers == null || m_fsKind != kind)
            {
                m_fsMarkers = AreaMarker.In(kind, V.Center, V.Radius)
                    .OrderBy(m => Vector3.Distance(m.transform.position, V.transform.position)).ToList();
                m_fsKind = kind;
                m_fsIdx = 0;
                m_fsX = float.NaN;
            }
            m_fsMore = false;
            long until = System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency * 3 / 1000;
            for (; m_fsIdx < m_fsMarkers.Count; m_fsIdx++, m_fsX = float.NaN)
            {
                AreaMarker marker = m_fsMarkers[m_fsIdx];
                if (!marker) continue;
                PlantInfo info = ChooseCrop(marker, kind);
                if (info == null) continue;

                float r = marker.Radius - 0.3f;
                float step = info.Spacing;
                Vector3 c = marker.transform.position;
                bool resume = !float.IsNaN(m_fsX);
                for (float x = resume ? m_fsX : -r; x <= r; x += step)
                {
                    for (float z = resume ? m_fsZ : -r; z <= r; z += step)
                    {
                        resume = false;
                        if (x * x + z * z > r * r || x * x + z * z < 1.5f * 1.5f) continue; // inside the ring, clear of the post (or the gate)
                        if (System.Diagnostics.Stopwatch.GetTimestamp() > until)
                        {
                            m_fsX = x; m_fsZ = z; m_fsMore = true;
                            return null;
                        }
                        Vector3 pos = new Vector3(c.x + x, c.y, c.z + z);
                        if (marker.m_fenced && !FencedSpot(marker, pos)) continue; // inside the fence, off its edge
                        if (IsBad(pos) || !PlantTable.Ground(ref pos)) continue;
                        if (!PlantTable.HasRoom(pos, info)) continue;
                        return new Spot { Marker = marker, Info = info, Pos = pos };
                    }
                }
            }
            return null;
        }

        /// <summary>A spot in a field gate's field with fenced-in ground all round it (half a metre), so crops
        /// don't go right up against the fence.</summary>
        private static bool FencedSpot(AreaMarker marker, Vector3 pos)
        {
            const float m = FenceField.Cell;
            return marker.Covers(pos) && marker.Covers(pos + new Vector3(m, 0f, 0f)) && marker.Covers(pos - new Vector3(m, 0f, 0f))
                && marker.Covers(pos + new Vector3(0f, 0f, m)) && marker.Covers(pos - new Vector3(0f, 0f, m));
        }

        /// <summary>The marker's chosen seed, or else the fitting seed there's most of in the pack and chests.</summary>
        private PlantInfo ChooseCrop(AreaMarker marker, AreaMarker.Kind kind)
        {
            bool trees = kind == AreaMarker.Kind.Forest;
            string chosen = marker.Seed;
            if (chosen.Length > 0)
            {
                PlantInfo info = PlantTable.BySeed(chosen);
                if (Seasons.Kills(info)) return null; // winter would kill it
                if (info == null || EnoughGrown(info)) return null;
                return Available(info.SeedShared) > SeedReserve(info, trees) ? info : null;
            }
            // The plant with the most seeds to spare (a plain loop; the first best is kept).
            PlantInfo best = null;
            int bestN = 0;
            foreach (PlantInfo i in PlantTable.All)
            {
                if (i.IsTree != trees || !PlantTable.GrowsIn(i, marker.transform.position) || Seasons.Kills(i) || EnoughGrown(i)) continue;
                int n = Available(i.SeedShared);
                if (n <= SeedReserve(i, trees)) continue;
                if (n > bestN) { bestN = n; best = i; }
            }
            return best;
        }

        /// <summary>Seeds kept for replanting, on top of the Stock tab's minimum.</summary>
        private int SeedReserve(PlantInfo i, bool tree) =>
            tree ? 0 : StockRules.ExtraReserve(VillagerConfig.FarmerSeedReserve.Value, StockControl.MinOf(Here, i.SeedShared));

        /// <summary>The Stock tab says never to what this grows into: it isn't planted.</summary>
        protected bool EnoughGrown(PlantInfo i) => i.Yield.Length > 0 && StockControl.Max(Here, i.Yield) == 0;

        private int Available(string sharedName) => InReach(sharedName);

        private static Vector3Int Cell(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 2f), 0, Mathf.RoundToInt(p.z * 2f));
        private void MarkBad(Vector3 p) => m_badSpots[Cell(p)] = Time.time + 600f;
        private bool IsBad(Vector3 p) => m_badSpots.TryGetValue(Cell(p), out float until) && Time.time < until;

        protected static bool NearBuilding(Vector3 pos, float dist)
        {
            return PieceGrid.AnyWithin(pos, dist);
        }
    }
}
