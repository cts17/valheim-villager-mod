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

        // ---------- phase 3: running a job (give-up timer, idle reasons, search budget) ----------

        private float m_lastProgress = Time.time;
        private bool m_idled;
        private int m_waitFrame = -1;
        public int GiveUps;

        /// <summary>Called by the villager instead of Tick: watches for a job stuck on one target.</summary>
        public void Run(float dt)
        {
            m_idled = false;
            if (Busy && Time.time - m_lastProgress > VillagerConfig.GiveUpSeconds.Value)
            {
                GiveUps++;
                if (VLog.On) VLog.Job(V, "giveup", $"no progress for {VillagerConfig.GiveUpSeconds.Value:0} s on {BusyWith}; dropping it for 2 minutes");
                Abandon();
                Progress();
            }
            Tick(dt);
            if (!m_idled) V.IdleSince = -1f;
        }

        /// <summary>Called when the villager switches to another job or stops working.</summary>
        public virtual void Leave()
        {
            DropRequest(); // 0.29.0
            Claims.Release(V);
            V.StopMoving();
        }

        /// <summary>Something got done (a hit landed, an item picked up, stored, fetched or delivered).</summary>
        protected void Progress() => m_lastProgress = Time.time;

        /// <summary>True while the job is working toward a target (so the give-up timer applies).</summary>
        protected virtual bool Busy => m_target != null;
        protected virtual string BusyWith => m_target ? m_target.name : "a target";

        /// <summary>Drops whatever the job is stuck on and leaves it alone for 2 minutes.</summary>
        protected virtual void Abandon()
        {
            DropRequest(); // 0.29.0
            if (m_target) Ignore(m_target, 120f);
            m_target = null;
            m_targetCollider = null;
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
            V.SetStatus(reason);
            if (V.IdleSince < 0f) V.IdleSince = Time.time;
            Progress();
            V.IdleNearHome(dt);
        }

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
        protected bool Free(Component c) => c != null && !IsIgnored(c) && !Claims.TakenByOther(V, c);

        public static VillagerJob Create(Villager v, Villager.JobType type)
        {
            switch (type)
            {
                case Villager.JobType.Woodcutter: return new WoodcutterJob(v);
                case Villager.JobType.Miner: return new MinerJob(v);
                case Villager.JobType.Gatherer: return new GathererJob(v);
                case Villager.JobType.Stoker: return new StokerJob(v);
                case Villager.JobType.Trader: return new TraderJob(v);
                case Villager.JobType.Farmer: return new FarmerJob(v);
                case Villager.JobType.Cook: return new CookJob(v);
                case Villager.JobType.Repairer: return new RepairerJob(v);
                case Villager.JobType.Blacksmith: return new BlacksmithJob(v);
                case Villager.JobType.Hunter: return new HunterJob(v);   // 0.19.0
                case Villager.JobType.Fisher: return new FisherJob(v);   // 0.19.0
                case Villager.JobType.Keeper: return new KeeperJob(v);   // 0.22.0
                case Villager.JobType.Brewer: return new BrewerJob(v);   // 0.25.0
                default: return null; // Guard uses the game's own patrol AI
            }
        }

        // ---------- targets we gave up on ----------

        private readonly Dictionary<int, float> m_ignored = new Dictionary<int, float>();

        protected void Ignore(UnityEngine.Object o, float seconds)
        {
            if (o) m_ignored[o.GetInstanceID()] = Time.time + seconds;
        }

        protected bool IsIgnored(UnityEngine.Object o)
        {
            return o && m_ignored.TryGetValue(o.GetInstanceID(), out float until) && Time.time < until;
        }

        // ---------- walking ----------

        protected enum Go { Moving, Arrived, GaveUp }
        private int m_goId;
        private float m_goSince;

        protected Go GoTo(UnityEngine.Object key, Vector3 pos, float reach, float dt)
        {
            int id = key ? key.GetInstanceID() : 0;
            if (id != m_goId) { m_goId = id; m_goSince = Time.time; }

            Vector3 d = pos - V.transform.position;
            float flat = new Vector2(d.x, d.z).magnitude;
            if (flat <= reach && Mathf.Abs(d.y) < 2.5f)
            {
                V.StopMoving();
                m_goSince = Time.time;
                return Go.Arrived;
            }
            if (Time.time - m_goSince > 25f)
            {
                if (VLog.On) VLog.Job(V, "goto", $"gave up walking to {(key ? key.name : "a spot")} at {pos} ({flat:0.0} m away, {d.y:0.0} m up) after 25 s");
                Ignore(key, 120f);
                m_goId = 0;
                V.StopMoving();
                return Go.GaveUp;
            }
            V.MoveTo(pos, Mathf.Max(0.5f, reach * 0.7f), dt);
            return Go.Moving;
        }

        // ---------- picking up drops ----------

        private ItemDrop m_pickTarget;
        private float m_pickScan;
        private int m_pickTries;

        /// <summary>Walks to and picks up loose items that match. True while busy.</summary>
        protected bool HandlePickup(float dt, Func<string, bool> wanted)
        {
            if (V.PackNearlyFull()) return false;

            if (m_pickTarget == null || !m_pickTarget.m_nview || !m_pickTarget.m_nview.IsValid())
            {
                m_pickTarget = null;
                if (Time.time < m_pickScan || !TakeSearch()) return false;
                m_pickScan = Time.time + 2f;
                Func<ItemDrop, bool> ok = d => d.m_nview && d.m_nview.IsValid() && !IsIgnored(d) && !KeeperJob.IsFeed(d) && wanted(ItemUtil.PrefabName(d)); // 0.22.0: leave animal feed alone
                m_pickTarget = Scan.Nearest<ItemDrop>(V.Center, V.Radius, V.transform.position, ok, out _);
                // 0.25.0: also around this job's markers outside the settlement (mining markers past its edge)
                if (m_pickTarget == null)
                    foreach (AreaMarker m in ExtraAreas())
                    {
                        if (!m) continue;
                        m_pickTarget = Scan.Nearest<ItemDrop>(m.transform.position, m.Radius + 4f, V.transform.position, ok, out _);
                        if (m_pickTarget != null) break;
                    }
                m_pickTries = 0;
                if (m_pickTarget == null) return false;
                if (VLog.On) VLog.Job(V, "pickup", $"going to pick up {m_pickTarget.name} {Vector3.Distance(V.transform.position, m_pickTarget.transform.position):0.0} m away");
            }

            V.SetStatus("picking up");
            Go g = GoTo(m_pickTarget, m_pickTarget.transform.position, 1.3f, dt);
            if (g == Go.GaveUp) { m_pickTarget = null; return false; }
            if (g == Go.Arrived)
            {
                if (V.TryPickup(m_pickTarget)) { m_pickTarget = null; Progress(); }
                else if (++m_pickTries > 40)
                {
                    if (VLog.On) VLog.Job(V, "pickup", $"couldn't pick up {m_pickTarget.name} after 40 tries; skipping it for 2 minutes");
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
                m_storeChest = ChestUtil.FindChestWithRoom(V.Center, V.Radius, V.Pack, pred, V.transform.position, StoreIn);
                if (m_storeChest == null)
                {
                    if (VLog.On) VLog.Job(V, "store", "no chest with room inside the settlement");
                    V.SetStatus("no chest with room");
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
                int stored = ChestUtil.Deposit(m_storeChest, V.Pack, pred, (prefab, n) => WorkLog.Stored(V, prefab, n)); // 0.33.0: the work log
                if (VLog.On) VLog.Job(V, "store", $"stored {stored} items in a chest");
                if (stored > 0) { Progress(); Leveling.Work(V, stored * 0.25f); } // 0.20.0
                m_storeChest = null;
                if (!V.HasItems(pred)) m_storing = false;
            }
            return true;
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
            Vector3 p = m_targetCollider ? m_targetCollider.ClosestPointOnBounds(V.transform.position) : m_target.transform.position;
            Go g = GoTo(m_target, p, V.Reach(), dt);
            if (g == Go.GaveUp) { m_target = null; return; }
            if (g == Go.Arrived)
            {
                V.SwingAt(p);
                Claims.Claim(V, m_target);
                // A target with saved health counts as progress only when the health goes down;
                // one without (some rocks keep it per piece) counts every swing.
                ZNetView nv = m_target ? m_target.GetComponentInParent<ZNetView>() : null;
                float health = nv != null && nv.IsValid() ? nv.GetZDO().GetFloat("health", -12345f) : -12345f;
                if (health == -12345f || health < m_lastHealth || m_lastHealthOf != m_target) Progress();
                if (health != -12345f && health < m_lastHealth && m_lastHealthOf == m_target) Leveling.Work(V, 1f); // 0.20.0
                m_lastHealth = health;
                m_lastHealthOf = m_target;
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
            if (m_target == null) m_targetScan = Time.time + 3f;
            else { Claims.Claim(V, m_target); Progress(); }
            return m_target != null;
        }

        private Collider m_scanCollider;

        /// <summary>
        /// Two villagers run on different PCs can claim the same target in the same moment.
        /// Then the one with the lower id keeps it and the other looks for another.
        /// </summary>
        private bool LostClaim(Component target) => Claims.TakenByOther(V, target) && Claims.OtherWins(V, target);

        /// <summary>0.25.0: markers whose areas this job also works in (and picks up drops around). None by default.</summary>
        protected virtual List<AreaMarker> ExtraAreas() => s_noAreas;
        private static readonly List<AreaMarker> s_noAreas = new List<AreaMarker>();

        /// <summary>0.25.0: nearest matching T inside any of these markers (wherever they stand).</summary>
        protected Component NearestInMarkers<T>(List<AreaMarker> markers, Func<T, bool> ok) where T : Component
        {
            T best = null;
            Collider bestCol = null;
            float bestDist = float.MaxValue;
            foreach (AreaMarker m in markers)
            {
                if (!m) continue;
                T found = Scan.Nearest(m.transform.position, m.Radius, V.transform.position, (T c) => Free(c) && ok(c) && m.Covers(c.transform.position), out Collider col, false);
                if (found == null) continue;
                float d = Vector3.Distance(found.transform.position, V.transform.position);
                if (d < bestDist) { best = found; bestCol = col; bestDist = d; }
            }
            if (best != null) m_scanCollider = bestCol;
            return best;
        }

        /// <summary>Nearest matching T in the settlement; remembers its collider for KeepOrFindTarget.</summary>
        /// <summary>cached: reuse the settlement's 10 s scan (fine for standing trees and rocks, not for things that just appeared).</summary>
        protected Component Nearest<T>(Func<T, bool> ok, bool cached = true) where T : Component
        {
            T found = Scan.Nearest(V.Center, V.Radius, V.transform.position, (T c) => Free(c) && ok(c), out Collider col, cached);
            if (found != null) m_scanCollider = col;
            return found;
        }

        // ---------- fetching from settlement chests ----------

        private Container m_fetchFrom;

        /// <summary>
        /// Walks to a settlement chest holding the item and takes up to 'amount'.
        /// True while busy or once some arrived in the pack; false when no chest has any.
        /// </summary>
        protected bool FetchFromChests(float dt, string sharedName, int amount)
        {
            if (m_fetchFrom == null || !ChestUtil.IsUsableChest(m_fetchFrom))
            {
                m_fetchFrom = ChestUtil.FindChestWith(V.Center, V.Radius, it => it.m_shared.m_name == sharedName, V.transform.position);
                if (m_fetchFrom == null) return false;
            }
            V.SetStatus("fetching " + Localization.instance.Localize(sharedName));
            Go g = GoTo(m_fetchFrom, m_fetchFrom.transform.position, 2f, dt);
            if (g == Go.GaveUp) { m_fetchFrom = null; return false; }
            if (g == Go.Arrived)
            {
                if (ChestUtil.Take(m_fetchFrom, V.Pack, it => it.m_shared.m_name == sharedName, amount) > 0) Progress();
                m_fetchFrom = null;
                return V.Pack.CountItems(sharedName) > 0;
            }
            return true;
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
            if (m_spot == null || !m_spot.Marker)
            {
                m_spot = null;
                if (Time.time < m_spotScan || !TakeSearch()) return false;
                m_spotScan = Time.time + 5f;
                m_spot = FindSpot(kind);
                if (m_spot == null) return false;
            }

            PlantInfo info = m_spot.Info;
            if (V.Pack.CountItems(info.SeedShared) <= 0)
            {
                if (!FetchFromChests(dt, info.SeedShared, VillagerConfig.FarmerSeedFetch.Value))
                {
                    m_spot = null;
                    m_spotScan = Time.time + 20f;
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
                V.Pack.RemoveItem(info.SeedShared, 1);
                Progress();
                Leveling.Work(V, 0.5f); // 0.20.0
            }
            m_spot = null;
            return true;
        }

        private Spot FindSpot(AreaMarker.Kind kind)
        {
            foreach (AreaMarker marker in AreaMarker.In(kind, V.Center, V.Radius)
                         .OrderBy(m => Vector3.Distance(m.transform.position, V.transform.position)))
            {
                PlantInfo info = ChooseCrop(marker, kind);
                if (info == null) continue;

                float r = marker.Radius - 0.3f;
                float step = info.Spacing;
                Vector3 c = marker.transform.position;
                for (float x = -r; x <= r; x += step)
                {
                    for (float z = -r; z <= r; z += step)
                    {
                        if (x * x + z * z > r * r || x * x + z * z < 1.5f * 1.5f) continue; // inside the ring, clear of the post
                        Vector3 pos = new Vector3(c.x + x, c.y, c.z + z);
                        if (IsBad(pos) || !PlantTable.Ground(ref pos)) continue;
                        if (!PlantTable.HasRoom(pos, info)) continue;
                        return new Spot { Marker = marker, Info = info, Pos = pos };
                    }
                }
            }
            return null;
        }

        /// <summary>The marker's chosen seed, or else the fitting seed there's most of in the pack and chests.</summary>
        private PlantInfo ChooseCrop(AreaMarker marker, AreaMarker.Kind kind)
        {
            bool trees = kind == AreaMarker.Kind.Forest;
            string chosen = marker.Seed;
            if (chosen.Length > 0)
            {
                PlantInfo info = PlantTable.BySeed(chosen);
                return info != null && Available(info.SeedShared) > 0 ? info : null;
            }
            return PlantTable.All
                .Where(i => i.IsTree == trees && PlantTable.GrowsIn(i, marker.transform.position))
                .Select(i => new { i, n = Available(i.SeedShared) })
                .Where(x => x.n > 0)
                .OrderByDescending(x => x.n)
                .Select(x => x.i)
                .FirstOrDefault();
        }

        private int Available(string sharedName)
        {
            return V.Pack.CountItems(sharedName)
                + ChestUtil.CountInChests(V.Center, V.Radius, it => it.m_shared.m_name == sharedName);
        }

        private static Vector3Int Cell(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 2f), 0, Mathf.RoundToInt(p.z * 2f));
        private void MarkBad(Vector3 p) => m_badSpots[Cell(p)] = Time.time + 600f;
        private bool IsBad(Vector3 p) => m_badSpots.TryGetValue(Cell(p), out float until) && Time.time < until;

        protected static bool NearBuilding(Vector3 pos, float dist)
        {
            if (dist <= 0f) return false;
            var pieces = new List<Piece>();
            Piece.GetAllPiecesInRadius(pos, dist, pieces);
            return pieces.Count > 0;
        }
    }
}
