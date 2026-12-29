using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    public partial class Villager
    {
        private bool m_childC; // read with owner and mode (Fresh)

        /// <summary>A child of the settlement (Families): not hired, not to be hired, hurt or courted.</summary>
        internal bool IsChild { get { if (!IsValid) return false; Fresh(); return m_childC; } }
    }

    /// <summary>
    /// How a child looks, on every game: the grown body made smaller, with a head a little large for it. Only what's drawn is
    /// scaled. The body itself, which walks, collides and fits through doors, stays as it is, so the walking map holds for it.
    /// </summary>
    internal static class ChildLook
    {
        internal static readonly int K_Size = "vlg_child_size".GetStableHashCode();

        private static readonly Dictionary<int, Transform> s_heads = new Dictionary<int, Transform>();

        /// <summary>Four times a second on every game, from the villager's housekeeping.</summary>
        internal static void Track(Villager v)
        {
            if (!v.IsChild) return;
            Humanoid h = v.m_humanoid;
            h.m_aiSkipTarget = true; // enemies look past them
            GameObject body = h.m_visual;
            if (body == null) return;
            float size = Mathf.Clamp(v.Zdo.GetFloat(K_Size, 0.6f), 0.4f, 1f);
            Vector3 want = Vector3.one * size;
            if ((body.transform.localScale - want).sqrMagnitude > 0.00001f) body.transform.localScale = want;
            Transform head = Head(v, body.transform);
            if (head == null) return;
            Vector3 big = Vector3.one * FamilyRules.Head(size);
            if ((head.localScale - big).sqrMagnitude > 0.00001f) head.localScale = big;
        }

        private static Transform Head(Villager v, Transform body)
        {
            int id = v.GetInstanceID();
            if (s_heads.TryGetValue(id, out Transform t) && t) return t;
            if (s_heads.Count > 200) s_heads.Clear();
            Transform found = Find(body, "Head"); // the player body's own name for it; without one the head keeps its size
            if (found == null) VLog.Once("childhead", "The player body has no bone called Head; children's heads keep their size");
            s_heads[id] = found;
            return found;
        }

        private static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) if (Find(t.GetChild(i), name) is Transform x) return x;
            return null;
        }

        /// <summary>Once a second on the game that runs them: name and size from the book, and simple clothes.</summary>
        internal static void RunnerTick(Villager v)
        {
            ZDO z = v.Zdo;
            FamilyPerson p = Families.Ready ? Families.Book.Find(z.GetLong(TombReclaim.K_Uid, 0L)) : null;
            if (p != null)
            {
                float size = FamilyRules.Size(p.Age, Families.ChildDays);
                if (Mathf.Abs(z.GetFloat(K_Size, 0f) - size) > 0.004f) z.Set(K_Size, size);
                if (z.GetString(Villager.K_Name, "") != p.Name) z.Set(Villager.K_Name, p.Name);
            }
            foreach (string rag in new[] { "ArmorRagsChest", "ArmorRagsLegs" })
                if (!v.Pack.GetAllItems().Exists(it => ItemUtil.PrefabName(it) == rag)) ItemUtil.Add(v.Pack, rag, 1);
        }

        /// <summary>A child's own speed: short legs.</summary>
        internal static float SpeedFactor(Villager v) => v.IsChild ? Mathf.Lerp(0.7f, 1f, Mathf.InverseLerp(0.5f, 0.95f, v.Zdo.GetFloat(K_Size, 0.6f))) : 1f;

        /// <summary>"Child, grown in 12 days", for their window and hover.</summary>
        internal static string AgeWords(FamilyPerson p)
        {
            int days = Families.ChildDays, left = Mathf.CeilToInt(days - p.Age);
            switch (FamilyRules.StageOf(p.Age, days))
            {
                case FamilyRules.Stage.Baby: return "Baby";
                case FamilyRules.Stage.Little: return "Child, grown in " + FamilyRules.Days(left);
                case FamilyRules.Stage.Youth: return "Youth, grown in " + FamilyRules.Days(left);
                default: return "Grown, waits for a place";
            }
        }
    }

    /// <summary>
    /// What a child does, on the game that runs them; it's the only layer of theirs. Asleep at night, indoors when the alarm
    /// sounds, near a parent of an evening. By day a little one plays and a youth keeps to the parent whose trade they're
    /// learning, or to whoever has that trade here.
    /// </summary>
    internal class ChildLayer : BrainLayer
    {
        public ChildLayer(Villager v) : base(v) { }
        public override string Name => "child";
        public override bool Throttled => true;
        public override bool Wants() => true;

        private enum Doing { Stand, Run, Chase, Follow }
        private Doing m_doing;
        private float m_until, m_bedAt, m_speakAt, m_emoteAt;
        private Vector3 m_goal;
        private Villager m_with;

        private FamilyPerson Me => Families.Ready ? Families.Book.Find(Bonds.Id(V)) : null;

        public override void Leave() { V.StopMoving(); if (V.m_pose.Active) V.m_pose.Release(true); }

        public override bool Tick(float dt)
        {
            // what the game's own AI left from before it was theirs
            V.m_ai.m_targetCreature = null;
            if (V.m_ai.IsAlerted()) V.m_ai.SetAlerted(false);

            FamilyPerson p = Me;
            Bed bed = MyBed(p);
            if (RaidAlarm.On(V.Center, V.Radius)) { Hide(p, bed, dt); return false; }
            float day = Routine.DayFraction();
            if (day >= Mathf.Min(0.88f, Routine.NightAt) || day < VillagerConfig.WakeAt.Value) { Sleep(p, bed, dt); return false; }
            if (V.m_pose.Active) V.m_pose.Release(true);
            if (V.m_humanoid.IsSwimming() || Vector3.Distance(V.transform.position, V.Center) > V.Radius) { Go(V.Center, 4f, dt, "going home"); return false; }
            if (p != null && p.Hungry > 0) Speak(FamilyLines.Hungry, 90f);
            bool youth = p != null && FamilyRules.StageOf(p.Age, Families.ChildDays) >= FamilyRules.Stage.Youth;
            if (day >= Routine.EveningAt) Beside(Parent(p), 2.2f, dt, "with their family");
            else if (youth && Teacher(p) is Villager t) Learn(t, p, dt);
            else Play(p, dt);
            return false;
        }

        private void Go(Vector3 to, float near, float dt, string status)
        {
            V.SetStatus(status);
            if (V.m_pose.Active) V.m_pose.Release(true);
            V.MoveTo(to, near, dt);
        }

        // ---------- bed and danger ----------

        /// <summary>A bed of their own in a House, their parents' first. Looked for every half minute.</summary>
        private Bed MyBed(FamilyPerson p)
        {
            Bed bed = Houses.BedOf(V);
            if (Time.time < m_bedAt) return bed;
            m_bedAt = Time.time + Random.Range(25f, 35f);
            ZDOID id = Houses.BedId(V);
            if (bed != null && (Houses.PlayerOwned(bed) || (Houses.OwnerOfBed(id) is Villager o && o != V) || (FamilyHome.HouseOf(bed) == null && Net.AreaLoaded(bed.transform.position, RoleSign.MaxSpread))))
            {
                Houses.ClearHome(V);
                bed = null;
            }
            else if (bed == null && !id.IsNone() && ZDOMan.instance.GetZDO(id) == null && Net.AreaLoaded(V.Center, 30f)) Houses.ClearHome(V);
            if (bed != null || !Houses.BedId(V).IsNone()) return bed;
            Bed theirs = Parent(p) is Villager v ? Houses.BedOf(v) : null;
            RoleSign house = FamilyHome.HouseOf(theirs);
            Vector3 at = theirs != null ? theirs.transform.position : V.Center;
            Bed free = (house != null ? FamilyHome.FreeBedNear(V, at, house) : null) ?? FamilyHome.FreeBedNear(V, at, null);
            if (free != null) Houses.Keep(V, free);
            return free;
        }

        private void Sleep(FamilyPerson p, Bed bed, float dt)
        {
            if (bed == null || Furniture.Skipped(V, bed))
            {
                Beside(Parent(p), 2f, dt, "resting");
                return;
            }
            if (V.m_pose.On != bed)
            {
                FurnitureWalk.Step step = V.m_furnWalk.Reach(V, bed, 1.6f, dt);
                if (step == FurnitureWalk.Step.Walking) { if (V.m_pose.Active) V.m_pose.Release(true); V.SetStatus("going to bed"); return; }
                if (step == FurnitureWalk.Step.Blocked) { Furniture.Skip(V, bed); return; }
            }
            V.StopMoving();
            V.m_pose.HoldBed(bed);
            V.SetStatus("asleep");
        }

        private void Hide(FamilyPerson p, Bed bed, float dt)
        {
            Vector3 to = bed != null ? bed.transform.position : Parent(p) is Villager v && Houses.BedOf(v) is Bed b ? b.transform.position : V.Center;
            if (Vector3.Distance(V.transform.position, to) > 3f) { Go(to, 2f, dt, "running indoors"); return; }
            V.StopMoving();
            V.SetStatus("hiding");
            Emote("cower|kneel", 25f);
        }

        // ---------- the day ----------

        private Villager Parent(FamilyPerson p)
        {
            if (p == null) return null;
            Villager a = Bonds.Find(p.Mother), b = Bonds.Find(p.Father);
            bool Home(Villager x) => x != null && x.CurrentMode == Villager.Mode.Work && !Expedition.IsAway(x) && Vector3.Distance(x.transform.position, V.Center) < V.Radius;
            if (!Home(a)) a = null;
            if (!Home(b)) b = null;
            if (a == null || b == null) return a ?? b;
            return ((Families.Today + (p.Id & 1L)) & 1L) == 0L ? a : b; // one today, the other tomorrow
        }

        /// <summary>The parent who has the trade they're learning, or anyone here who does; else a parent.</summary>
        private Villager Teacher(FamilyPerson p)
        {
            if (m_with != null && m_with.IsValid && m_doing == Doing.Follow && Time.time < m_until && !m_with.InCombat) return m_with;
            Villager Knows(Villager v) => v != null && v.CurrentMode == Villager.Mode.Work && (int)v.MainJob == p.Trade && !v.InCombat && !v.Guarding && !Expedition.IsAway(v)
                && Vector3.Distance(v.transform.position, V.Center) < V.Radius * 0.8f ? v : null;
            Villager t = Knows(Bonds.Find(p.Mother)) ?? Knows(Bonds.Find(p.Father));
            if (t == null)
                foreach (Villager o in Villager.Instances)
                    if (o != null && o.IsValid && o.HasHome && Vector3.Distance(o.HomePos, V.Center) < 3f && Knows(o) != null) { t = o; break; }
            m_with = t ?? Parent(p);
            m_doing = Doing.Follow;
            m_until = Time.time + Random.Range(90f, 180f);
            return m_with != null && !m_with.InCombat ? m_with : null;
        }

        private void Learn(Villager t, FamilyPerson p, float dt)
        {
            string trade = p.Trade >= 0 ? Villager.JobName((Villager.JobType)p.Trade).ToLowerInvariant() : "";
            Beside(t, 3f, dt, trade.Length > 0 && (int)t.MainJob == p.Trade ? $"learning to be a {trade}" : $"helping {t.VName}");
            if (V.m_mover.Walking) return;
            Emote("point|thumbsup", 60f);
            Speak(FamilyLines.Learn, 150f);
        }

        /// <summary>Near somebody, not on their heels: they set off once the other is well away.</summary>
        private void Beside(Villager who, float near, float dt, string status)
        {
            Vector3 to = who != null ? who.transform.position : V.Center;
            float d = Vector3.Distance(V.transform.position, to);
            if (d > near + 2.5f || (d > near && V.m_mover.Walking)) { Go(to, near, dt, status); return; }
            V.StopMoving();
            V.SetStatus(status);
            V.TurnTo(to);
        }

        private void Play(FamilyPerson p, float dt)
        {
            if (Time.time >= m_until) NextGame(p);
            switch (m_doing)
            {
                case Doing.Chase:
                    if (m_with == null || !m_with.IsValid) { m_until = 0f; return; }
                    if (Vector3.Distance(V.transform.position, m_with.transform.position) > 1.8f) { Go(m_with.transform.position, 1.4f, dt, "playing tag"); return; }
                    V.StopMoving();
                    Emote("laugh|cheer", 4f);
                    m_until = Time.time + 2f;
                    return;
                case Doing.Run:
                    if (Vector3.Distance(V.transform.position, m_goal) > 2f) { Go(m_goal, 1.4f, dt, "playing"); return; }
                    m_doing = Doing.Stand;
                    m_until = Time.time + Random.Range(4f, 12f);
                    Emote("cheer|dance", 20f);
                    Speak(FamilyLines.Play, 60f);
                    return;
                case Doing.Follow:
                    Beside(m_with, 2.5f, dt, m_with != null ? $"tagging along with {m_with.VName}" : "playing");
                    return;
                default:
                    V.StopMoving();
                    V.SetStatus("playing");
                    return;
            }
        }

        private void NextGame(FamilyPerson p)
        {
            m_with = null;
            float roll = Random.value;
            if (roll < 0.35f)
                foreach (Villager o in Villager.Instances)
                    if (o != null && o != V && o.IsValid && o.IsChild && !o.m_pose.Active && Vector3.Distance(o.transform.position, V.transform.position) < 40f)
                    {
                        m_with = o;
                        m_doing = Doing.Chase;
                        m_until = Time.time + 25f;
                        return;
                    }
            if (roll > 0.75f && Parent(p) is Villager v && !v.InCombat)
            {
                m_with = v;
                m_doing = Doing.Follow;
                m_until = Time.time + Random.Range(40f, 90f);
                return;
            }
            // round the middle of the settlement, or their parents' house
            Vector3 middle = Houses.BedOf(V) is Bed b && Random.value < 0.5f ? b.transform.position : V.Center;
            Vector2 r = Random.insideUnitCircle * Mathf.Min(12f, V.Radius * 0.4f);
            m_goal = middle + new Vector3(r.x, 0f, r.y);
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetSolidHeight(m_goal, out float y) && Mathf.Abs(y - middle.y) < 6f) m_goal.y = y;
            m_doing = Doing.Run;
            m_until = Time.time + 20f;
        }

        private void Emote(string what, float every)
        {
            if (Time.time < m_emoteAt || !Social.Standing(V)) return;
            m_emoteAt = Time.time + every * Random.Range(0.8f, 1.3f);
            Emotes.Play(V, what, 4f);
        }

        private void Speak(string[] lines, float every)
        {
            if (Time.time < m_speakAt) return;
            m_speakAt = Time.time + every * Random.Range(0.8f, 1.5f);
            if (VillagerConfig.Chatter.Value && Social.Heard(V.transform.position)) Speech.Chat(V, FamilyLines.Pick(lines, Random.Range(0, 1000)));
        }
    }
}
