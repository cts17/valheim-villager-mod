using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The training yard: a training dummy in or beside the Barracks. By day the highest-level guard on duty is the
    /// Weaponmaster: they stay at the yard, off patrol, and train one villager at a time. One guard always patrols, so with
    /// only one on duty nobody teaches (TrainingRules).
    ///
    /// The Weaponmaster and the pupil may be run by different games. Every game works out who the Weaponmaster is, and
    /// that one's saved data names the pupil, so the pupil's own game knows to send them. Who has had a turn is on the sign.
    /// </summary>
    internal static class TrainingYard
    {
        private static readonly int K_Pupil = "vlg_yard_pupil".GetStableHashCode(); // on the Weaponmaster: the pupil's lasting id
        private static readonly int K_Left = "vlg_yard_left".GetStableHashCode();   // and the seconds left of the session
        private static readonly int K_Had = "vlg_yard_had".GetStableHashCode();     // on the sign: who has had their turn
        private static readonly int K_First = "vlg_yard_first".GetStableHashCode(); // and who you put first

        /// <summary>How far from the Barracks the dummy may stand.</summary>
        private const float Reach = 15f;

        public static bool On => VillagerConfig.TrainingYard.Value && Leveling.On;
        private static float Session => Mathf.Max(TrainingRules.Every, VillagerConfig.YardMinutes.Value * 60f);

        /// <summary>What there is at one settlement, looked at once a second.</summary>
        internal class Place
        {
            public Vector3 Home;
            public RoleSign Sign;     // the Barracks, null for none
            public Piece Dummy;
            public int Guards;        // on duty at home
            public bool Open;
            public Villager Master, Pupil;
            public bool Nobody;       // nobody there is of a lower level than the guard who'd teach
            internal float NextAt, LookAt;

            public Vector3 PupilSpot => Dummy.transform.position + Dummy.transform.forward * 1.6f;
            public Vector3 MasterSpot => PupilSpot + Dummy.transform.right * 1.8f;
        }

        private static readonly List<Place> s_places = new List<Place>();

        internal static void ResetWorld() => s_places.Clear();

        internal static bool IsDummy(Piece p) => p != null && p.gameObject.name.IndexOf("dummy", StringComparison.OrdinalIgnoreCase) >= 0;

        // ---------- guards on duty ----------

        /// <summary>Guards of this settlement on duty now, at home and on their feet: those there to keep watch.</summary>
        internal static List<Villager> OnWatch(Vector3 home) =>
            Villager.Instances.Where(g => g && g.IsValid && g.CurrentMode == Villager.Mode.Work && g.OnDuty(Villager.JobType.Guard)
                && g.HasHome && Vector3.Distance(g.HomePos, home) < 3f && !Expedition.IsAway(g) && !g.IsDown).ToList();

        // ---------- the yard ----------

        internal static Place At(Vector3 home, float radius)
        {
            Place p = null;
            foreach (Place x in s_places) if ((x.Home - home).sqrMagnitude < 9f) { p = x; break; }
            if (p == null) s_places.Add(p = new Place { Home = home });
            if (Time.time >= p.NextAt)
            {
                p.NextAt = Time.time + 1f;
                Refresh(p, radius);
            }
            return p;
        }

        private static Place Of(Villager v) =>
            On && v != null && v.IsValid && v.HasHome && v.CurrentMode == Villager.Mode.Work ? At(v.HomePos, v.Radius) : null;

        private static void Refresh(Place p, float radius)
        {
            p.Master = p.Pupil = null;
            p.Open = Tiers.Opens(SettlementBanner.FindAtHome(p.Home), "yard", Tiers.Hamlet);
            List<Villager> guards = OnWatch(p.Home).Where(g => !TripOrders.Has(g)).ToList(); // one who's told to go on a trip won't be here
            p.Guards = guards.Count;
            if (Time.time >= p.LookAt) { p.LookAt = Time.time + 10f; FindYard(p, radius); }
            p.Nobody = false;
            if (!p.Sign || !p.Dummy || !p.Open) return;
            int i = TrainingRules.Master(guards.Select(g => new TrainingRules.Guard
            {
                Id = Bonds.Id(g), Level = Leveling.Level(g), Day = g.Part == ShiftRules.Part.Day, Teaching = g.Zdo.GetLong(K_Pupil, 0L) != 0L
            }).ToList());
            if (i < 0) return;
            p.Master = guards[i];
            int level = Leveling.Level(p.Master);
            bool MayLearn(Villager x) => !x.OnDuty(Villager.JobType.Guard) || TrainingRules.GuardMayLearn(p.Guards);
            List<Villager> all = Pupils(p);
            long pupil = p.Master.Zdo.GetLong(K_Pupil, 0L);
            if (pupil != 0L) p.Pupil = all.Find(x => Bonds.Id(x) == pupil && MayLearn(x));
            // nobody of a lower level lives here: better on patrol than alone at the yard
            if (!p.Pupil && !all.Any(x => Leveling.Level(x) < level && MayLearn(x))) { p.Master = null; p.Nobody = true; }
        }

        /// <summary>The Barracks with a dummy in or near it, else any Barracks (the window says what's missing).</summary>
        private static void FindYard(Place p, float radius)
        {
            p.Sign = null;
            p.Dummy = null;
            Settlement s = Settlement.For(p.Home, radius);
            List<Piece> dummies = s.Pieces.Where(IsDummy).ToList();
            foreach (RoleSign sign in s.Signs.Where(x => x && x.IsValid && x.CurrentRole == RoleSign.Role.Barracks).OrderBy(x => x.Zdo.m_uid.ID))
            {
                if (!p.Sign) p.Sign = sign;
                if (dummies.Count == 0) return;
                List<Vector3> ground = sign.FootprintPoints();
                float near = Reach;
                foreach (Piece d in dummies)
                    foreach (Vector3 at in ground)
                    {
                        float m = Geo.FlatLen(d.transform.position - at);
                        if (m <= near) { near = m; p.Dummy = d; }
                    }
                if (p.Dummy) { p.Sign = sign; return; }
            }
        }

        /// <summary>Lives and works there by day, so has turns at the yard.</summary>
        private static bool Learns(Villager v, Place p) =>
            v && v.IsValid && v != p.Master && v.CurrentMode == Villager.Mode.Work && v.HasHome && Vector3.Distance(v.HomePos, p.Home) < 3f
            && v.Part == ShiftRules.Part.Day && Routine.PhaseOf(v) == Routine.Phase.Work && !Expedition.IsAway(v) && !Expedition.MidTrip(v)
            && Leveling.Level(v) < Leveling.MaxLevel && Vector3.Distance(v.transform.position, p.Home) < v.Radius + 20f
            && !Wages.OnStrike(v) && Tiers.Blocked(v, v.DutyJob).Length == 0;

        private static bool Ready(Villager v) => !v.IsDown && !v.InCombat && !v.m_food.IsHungry && !Faith.GatheringNow(v)
            && !(v.Holds(Villager.JobType.Priest) && Faith.PrayersDue(v));

        public static bool IsMaster(Villager v)
        {
            Place p = v != null && v.IsValid && v.Holds(Villager.JobType.Guard) ? Of(v) : null;
            return p != null && p.Master == v;
        }

        public static int SecondsLeft(Villager master) => master != null && master.IsValid ? master.Zdo.GetInt(K_Left, 0) : 0;

        /// <summary>What keeps the yard from being used, "" for nothing.</summary>
        public static string Lacks(Place p)
        {
            if (!p.Open) return Tree.On ? Tree.OnTheTree : Tiers.OpensAt(Tiers.Hamlet);
            if (!p.Dummy) return "No dummy";
            if (p.Master != null) return "";
            return p.Guards < 2 ? "Needs 2 guards" : p.Nobody ? "Nobody to teach" : "By day";
        }

        // ---------- turns ----------

        private static List<Villager> Pupils(Place p) => Villager.Instances.Where(v => Learns(v, p)).ToList();

        private static TrainingRules.Pupil As(Villager v) =>
            new TrainingRules.Pupil { Id = Bonds.Id(v), Level = Leveling.Level(v), Guard = v.OnDuty(Villager.JobType.Guard), Ready = Ready(v) };

        /// <summary>For the window: everyone still to be taught, the next one first.</summary>
        public static List<Villager> Queue(Place p)
        {
            var queue = new List<Villager>();
            if (p.Master == null) return queue;
            List<Villager> left = Pupils(p).Where(v => v != p.Pupil).ToList();
            HashSet<long> had = TrainingRules.Read(p.Sign.Zdo.GetString(K_Had, ""));
            long first = First(p);
            int level = Leveling.Level(p.Master);
            while (left.Count > 0)
            {
                // as if everyone could come: the window shows the order, not who's busy this minute
                int i = TrainingRules.Next(left.Select(v => { TrainingRules.Pupil x = As(v); x.Ready = true; return x; }).ToList(), had, first, level, p.Guards, out _);
                if (i < 0) break;
                queue.Add(left[i]);
                left.RemoveAt(i);
            }
            return queue;
        }

        public static long First(Place p) => p.Sign && p.Sign.IsValid ? p.Sign.Zdo.GetLong(K_First, 0L) : 0L;

        /// <summary>Puts someone at the front, or back in line when they were there already. False when a ward keeps the player out.</summary>
        public static bool PutFirst(Place p, Villager v)
        {
            if (!p.Sign || !p.Sign.CanEdit) return false;
            long id = Bonds.Id(v);
            p.Sign.Write(K_First, First(p) == id ? 0L : id);
            return true;
        }

        /// <summary>Picks the next pupil. On the game that runs the Weaponmaster.</summary>
        internal static bool Pick(Place p)
        {
            List<Villager> all = Pupils(p);
            HashSet<long> had = TrainingRules.Read(p.Sign.Zdo.GetString(K_Had, ""));
            int i = TrainingRules.Next(all.Select(As).ToList(), had, First(p), Leveling.Level(p.Master), p.Guards, out bool round);
            if (i < 0) return false;
            if (round) SaveHad(p, new HashSet<long>());
            p.Pupil = all[i];
            p.Master.Zdo.Set(K_Pupil, Bonds.Id(all[i]));
            p.Master.Zdo.Set(K_Left, Mathf.RoundToInt(Session));
            return true;
        }

        private static void SaveHad(Place p, HashSet<long> had) => p.Sign.Write(K_Had, TrainingRules.Save(had));

        /// <summary>The session is over. turn: they've had their turn, whether or not they made it to the end.</summary>
        internal static void End(Place p, bool turn)
        {
            long id = p.Master.Zdo.GetLong(K_Pupil, 0L);
            Forget(p.Master);
            p.Pupil = null;
            if (!turn || id == 0L) return;
            HashSet<long> had = TrainingRules.Read(p.Sign.Zdo.GetString(K_Had, ""));
            had.Add(id);
            SaveHad(p, had);
            if (First(p) == id) p.Sign.Write(K_First, 0L);
        }

        private static void Forget(Villager v)
        {
            if (!v.IsRunHere || v.Zdo.GetLong(K_Pupil, 0L) == 0L) return;
            v.Zdo.Set(K_Pupil, 0L);
            v.Zdo.Set(K_Left, 0);
        }

        /// <summary>Every 10 s: one who isn't the Weaponmaster any more (their shift is over, or the yard is gone) lets their pupil go.</summary>
        internal static void Tidy(Villager v)
        {
            if (v.IsRunHere && v.Zdo.GetLong(K_Pupil, 0L) != 0L && !IsMaster(v)) Forget(v);
        }

        internal static void Lesson(Place p, float seconds) =>
            p.Master.Zdo.Set(K_Left, Mathf.Max(0, SecondsLeft(p.Master) - Mathf.RoundToInt(seconds)));

        // ---------- the pupil ----------

        /// <summary>Their turn at the yard now. Not while the Weaponmaster is fighting: they get on with their work.</summary>
        internal static bool Called(Villager v, out Place p)
        {
            p = Of(v);
            return p != null && p.Pupil == v && !TripOrders.Has(v) && p.Master && p.Dummy && !p.Master.InCombat && Ready(v);
        }

        /// <summary>The pupil's part: to the dummy, then at it. True while it's their turn.</summary>
        internal static bool Learn(Villager v, float dt, ref float swingAt)
        {
            if (!Called(v, out Place p)) return false;
            v.LayDownWork();
            if (!GoTo(v, p.PupilSpot, 1.2f, dt)) { v.SetStatus("going to the training yard"); return true; }
            v.TurnTo(p.Dummy.transform.position);
            v.SetStatus($"training with {p.Master.VName}");
            Swing(v, ref swingAt, 1.6f, 3f);
            return true;
        }

        internal static bool GoTo(Villager v, Vector3 spot, float near, float dt)
        {
            if (Geo.FlatLen(v.transform.position - spot) <= near && Mathf.Abs(v.transform.position.y - spot.y) < 3f) { v.StopMoving(); return true; }
            if (v.m_pose.Active) v.m_pose.Release(true);
            v.MoveTo(spot, near * 0.7f, dt);
            return false;
        }

        /// <summary>The swing only, no hit.</summary>
        internal static void Swing(Villager v, ref float at, float min, float max)
        {
            if (Time.time < at || !v.IsRunHere) return;
            at = Time.time + UnityEngine.Random.Range(min, max);
            ItemDrop.ItemData w = v.m_humanoid.GetCurrentWeapon();
            string anim = w != null && w.m_shared.m_attack != null ? w.m_shared.m_attack.m_attackAnimation : "";
            if (v.m_humanoid.m_zanim != null && !string.IsNullOrEmpty(anim)) v.m_humanoid.m_zanim.SetTrigger(anim);
        }
    }

    /// <summary>One guard as the Weaponmaster, on the game that runs them.</summary>
    internal class Weaponmaster
    {
        private readonly Villager V;
        public Weaponmaster(Villager v) { V = v; }

        private float m_pickAt, m_swingAt, m_learnSwingAt, m_sayAt;
        private float m_taught;  // since the last helping of experience
        private float m_waited;  // for a pupil who isn't there
        private long m_for;      // the pupil those two are about

        /// <summary>Longest wait for a pupil on the way, or called off by something.</summary>
        private const float Patience = 120f;

        /// <summary>For a guard on duty, before their patrol. True while they teach or learn at the yard.</summary>
        public bool Tick(float dt)
        {
            if (!TrainingYard.On || !V.HasHome) return false;
            if (TrainingYard.Learn(V, dt, ref m_learnSwingAt)) return true;
            TrainingYard.Place p = TrainingYard.At(V.HomePos, V.Radius);
            if (p.Master != V || !p.Dummy || !p.Sign || !p.Sign.IsValid) return false;

            bool there = TrainingYard.GoTo(V, p.MasterSpot, 1.5f, dt);
            if (!p.Pupil)
            {
                TrainingYard.End(p, false); // one who left, or never was
                if (Time.time >= m_pickAt)
                {
                    m_pickAt = Time.time + 5f;
                    TrainingYard.Pick(p);
                }
            }
            if (!p.Pupil)
            {
                V.SetStatus(there ? "at the training yard" : "going to the training yard");
                if (there) { V.TurnTo(p.Dummy.transform.position); TrainingYard.Swing(V, ref m_swingAt, 4f, 9f); }
                return true;
            }

            Villager pupil = p.Pupil;
            long id = Bonds.Id(pupil);
            if (id != m_for) { m_for = id; m_taught = m_waited = 0f; m_sayAt = 0f; }
            if (Leveling.Level(pupil) >= Leveling.Level(V)) { TrainingYard.End(p, true); return true; } // nothing left to teach them

            bool with = there && !pupil.InCombat && !pupil.IsDown && Vector3.Distance(pupil.transform.position, p.PupilSpot) < 3f;
            if (!with)
            {
                V.SetStatus(there ? $"waiting for {pupil.VName} at the training yard" : "going to the training yard");
                m_waited += dt;
                if (m_waited > Patience) TrainingYard.End(p, true);
                return true;
            }
            m_waited = 0f;
            V.TurnTo(pupil.transform.position);
            int left = TrainingYard.SecondsLeft(V);
            V.SetStatus($"training {pupil.VName} ({Mathf.Max(1, Mathf.CeilToInt(left / 60f))} min left)");
            if (Time.time >= m_sayAt)
            {
                m_sayAt = Time.time + UnityEngine.Random.Range(40f, 70f);
                Emotes.Play(V, "point|comehere");
                Speech.Chat(V, Line(pupil.VName));
            }
            m_taught += dt;
            if (m_taught < TrainingRules.Every) return true;
            m_taught -= TrainingRules.Every;
            Leveling.Give(pupil, TrainingRules.Xp(Leveling.Level(V), VillagerConfig.YardXp.Value), Leveling.Source.Yard);
            WorkLog.Add(V, "#trained", Mathf.RoundToInt(TrainingRules.Every));
            TrainingYard.Lesson(p, TrainingRules.Every);
            if (TrainingYard.SecondsLeft(V) > 0) return true;
            Speech.Chat(V, $"That'll do for today, {pupil.VName}.");
            TrainingYard.End(p, true);
            return true;
        }

        private static string Line(string name)
        {
            switch (UnityEngine.Random.Range(0, 6))
            {
                case 0: return $"Feet, {name}. You have two. Use both.";
                case 1: return "The dummy isn't even moving, you know.";
                case 2: return "Shield up. No, up. That's down.";
                case 3: return "Again. This time with your eyes open.";
                case 4: return $"Better, {name}. It looked worried for a moment.";
                default: return "Slow is fine. Slow gets you home.";
            }
        }
    }

    /// <summary>A worker's turn at the training yard, instead of their work. Guards go from their watch (OrdersLayer).</summary>
    internal class TrainingLayer : BrainLayer
    {
        public TrainingLayer(Villager v) : base(v) { }
        public override string Name => "training";
        public override bool Throttled => true;
        private float m_swingAt;

        public override bool Wants() => V.CurrentMode == Villager.Mode.Work && TrainingYard.Called(V, out _);

        public override bool Tick(float dt)
        {
            TrainingYard.Learn(V, dt, ref m_swingAt);
            return false;
        }

        public override void Leave() => V.StopMoving();
    }
}
