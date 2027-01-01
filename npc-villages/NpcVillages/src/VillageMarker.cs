using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>
    /// The heart of a village: a post in its middle that holds everything it has to remember. The game that owns it runs the
    /// village: it alone changes the state, builds and makes people. Every other game reads. Everything a village does is asked
    /// of this one object, so there's never a second opinion on what was delivered or built.
    /// </summary>
    public sealed partial class VillageMarker : MonoBehaviour, Hoverable, Interactable
    {
        internal static readonly int K_State = "npcv_state".GetStableHashCode();
        internal static readonly int K_Kind = "npcv_kind".GetStableHashCode();
        private const string AskRpc = "NPCV_Ask", ReallyRpc = "NPCV_Really", JobRpc = "NPCV_Job";

        internal static readonly List<VillageMarker> All = new List<VillageMarker>();

        /// <summary>Which village this becomes: set on the copy inside a world location, and by the command.</summary>
        public string m_kind = "";

        private ZNetView m_view;
        private string m_text;
        private VillageState m_state;
        private VillageDef m_def;
        private int m_defVersion = -1;
        private bool m_unreadable;
        private float m_ownedSince = -1f, m_nextSecond;
        private Transform m_post;
        private Action m_run, m_show, m_graze;

        internal ZDO Zdo => m_view != null ? m_view.GetZDO() : null;
        private bool Valid => m_view != null && m_view.IsValid();
        internal string Kind => Valid ? Zdo.GetString(K_Kind, "") : "";
        internal string Id => State?.Id ?? "";
        internal bool Mine => Valid && m_view.IsOwner();
        internal Vector3 Centre => transform.position;
        internal float Radius => Def?.Radius ?? 28f;

        /// <summary>What it is, by its kind's file. Null while the files aren't here, or when there's no such file any more.</summary>
        internal VillageDef Def
        {
            get
            {
                if (m_defVersion == VillageFiles.Version && m_def != null) return m_def;
                if (!VillageFiles.Ready || !Valid) return null;
                m_defVersion = VillageFiles.Version;
                m_def = VillageFiles.Kind(Kind);
                if (m_def == null) Plugin.WarnOnce($"There's a village of the kind \"{Kind}\" here, but no {Kind}.village: it's left as it is");
                return m_def;
            }
        }

        /// <summary>What it remembers, as last saved by the game that runs it. Null before that, or when it can't be read.</summary>
        internal VillageState State
        {
            get
            {
                if (!Valid) return null;
                string text = Zdo.GetString(K_State, "");
                if (text == m_text) return m_state;
                m_text = text;
                m_state = VillageState.Read(text);
                m_unreadable = m_state == null && text.Length > 0;
                if (m_unreadable) Plugin.WarnOnce($"A village at {transform.position} was saved in a way this version can't read (made by a later one?): it's left alone");
                return m_state;
            }
        }

        private void Save()
        {
            if (!Mine || m_state == null) return;
            m_text = m_state.Save();
            Zdo.Set(K_State, m_text);
        }

        internal static VillageMarker Find(string id) => string.IsNullOrEmpty(id) ? null : All.Find(m => m && m.Id == id);
        internal static VillageMarker Nearest(Vector3 at, float within) =>
            All.Where(m => m && m.Valid && Utils.DistanceXZ(m.Centre, at) <= within).OrderBy(m => Utils.DistanceXZ(m.Centre, at)).FirstOrDefault();

        /// <summary>Inside a village.</summary>
        internal static bool Covers(Vector3 at)
        {
            foreach (VillageMarker m in All)
                if (m && m.Valid && (Utils.DistanceXZ(m.Centre, at) <= m.Radius || m.OnLand(at))) return true;
            return false;
        }

        private void Awake()
        {
            m_view = GetComponent<ZNetView>();
            m_post = transform.Find("post");
            if (!Valid) return; // the prefab itself, or a picture of it
            if (m_view.IsOwner() && Kind.Length == 0 && m_kind.Length > 0) Zdo.Set(K_Kind, m_kind);
            m_view.Register<ZPackage>(AskRpc, RPC_Ask);
            m_view.Register<string, string, int>(ReallyRpc, RPC_Really);
            m_view.Register(JobRpc, RPC_Job);
            m_view.Register<string, string, long>(ActRpc, RPC_Act);
            All.Add(this);
        }

        private void OnDestroy() { All.Remove(this); Clear(); ClearHerd(); }

        internal void Become(string kind) { m_kind = kind; if (Mine) Zdo.Set(K_Kind, kind); }

        // ---- running it ----

        private void Update()
        {
            if (!Valid || ZNet.instance == null) return;
            Plugin.Step("a village's field", m_show ?? (m_show = ShowField));
            Plugin.Step("a village's pasture", m_graze ?? (m_graze = ShowHerd));
            if (!m_view.IsOwner()) { m_ownedSince = -1f; StopWork(); return; }
            if (m_ownedSince < 0f) m_ownedSince = Time.time;
            Plugin.Step("a village", m_run ?? (m_run = Run));
        }

        private void Run()
        {
            VillageDef d = Def;
            if (d == null || m_unreadable) return;
            if (State == null)
            {
                if (m_unreadable || Time.time - m_ownedSince < 2f) return;
                m_state = VillageRules.Found(Guid.NewGuid().ToString("N").Substring(0, 10));
                Save();
                Plugin.Log.LogInfo($"A village: {d.Name}, at {Centre}");
            }
            // someone else ran it until a moment ago: their last changes may still be on the way
            if (Time.time - m_ownedSince < 3f) return;
            HearWaiting();
            BuildFrame(d);
            LandFrame(d);
            if (Time.time < m_nextSecond) return;
            m_nextSecond = Time.time + 1f;
            PlacePost(d);
            if (VillageRules.Tick(d, m_state, World.Now, World.Day, ModConfig.ShareDays.Value, ModConfig.MostShares.Value)) Save();
            if (m_mark >= 0 && m_state.Mark != m_mark) NewStage(d);
            m_mark = m_state.Mark;
            Settled(d);
            GroundSecond(d);
            LandSecond(d);
            GrowSecond(d);
            BuildSecond(d);
            TellNews();
            PeopleSecond(d);
            JobSecond(d);
            LifeSecond(d);
            WorkSecond(d, World.Now, World.Day);
        }

        private int m_mark = -1; // the stage last seen here: a new one is told once

        private void NewStage(VillageDef d)
        {
            Plugin.Log.LogInfo($"{d.Name} ({Id}) is now {VillageRules.Now(d, m_state).Name}");
            Messages.News(Centre, $"{d.Name} is growing: {VillageRules.Now(d, m_state).Name}");
            m_peopleAt = 0f;
        }

        private void StopWork() { m_mark = -1; m_waiting.Clear(); m_calmSince = m_awaySince = -1f; m_raidSpot = null; m_checked = false; m_job = null; m_site = null; m_siteClean = false; StopLand(); m_settled = false; m_rounds.Clear(); m_potAt = m_noFishUntil = 0f; m_shoreWay = 0; m_shoreAgain = false; m_badShores.Clear(); m_settle.Reset(); }

        /// <summary>A spot in the village's own measure (x to the right, z to the front) in the world, on its ground.</summary>
        internal Vector3 Spot(float x, float z, float up = 0f)
        {
            Vector3 v = Centre + Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * new Vector3(x, 0f, z);
            v.y = (m_state != null && m_state.Ground ? m_state.GroundY : Centre.y) + up;
            return v;
        }

        /// <summary>The post stands a little off the middle (where the fire usually is), on every game the same.</summary>
        private void PlacePost(VillageDef d)
        {
            if (m_post == null) return;
            Vector3 at = Spot(d.PostX, d.PostZ);
            if ((m_post.position - at).sqrMagnitude > 0.0025f) m_post.position = at;
        }

        private void LateUpdate()
        {
            if (!Valid || Mine || (Time.frameCount & 63) != 0) return;
            if (Def != null && State != null) PlacePost(Def);
        }

        // ---- what players ask ----

        internal void Ask(Handover h)
        {
            var pkg = new ZPackage();
            pkg.Write(h.Id);
            pkg.Write(h.Share ? "share" : h.For);
            pkg.Write(h.What);
            pkg.Write(h.Which);
            pkg.Write(h.Items.Count);
            foreach (Offered o in h.Items) { pkg.Write(o.Prefab); pkg.Write(o.Count); }
            m_view.InvokeRPC(AskRpc, pkg);
        }

        internal void Really(string delivery, string prefab, int gave) => m_view.InvokeRPC(ReallyRpc, delivery, prefab, gave);
        internal void AskJob() => m_view.InvokeRPC(JobRpc);

        /// <summary>Ready to change things here: owned for long enough that the state is the latest. Otherwise it's asked again.</summary>
        private bool Running(out VillageDef d)
        {
            d = Def;
            return Mine && d != null && State != null && !m_unreadable && m_ownedSince >= 0f && Time.time - m_ownedSince >= 3f;
        }

        private void RPC_Ask(long sender, ZPackage pkg)
        {
            if (!Running(out VillageDef d)) return;
            string id = pkg.ReadString();
            string what = pkg.ReadString(), which = pkg.ReadString();
            int answer = pkg.ReadInt();
            var items = new List<Offered>();
            for (int i = pkg.ReadInt(); i > 0 && items.Count < 200; i--)
            {
                string prefab = pkg.ReadString();
                items.Add(new Offered(prefab, Mathf.Clamp(pkg.ReadInt(), 0, 100000), Pack.Food(prefab))); // what it's worth is ours to say
            }
            if (what == "share")
            {
                List<Goods> goods = VillageRules.Collect(d, m_state, id, World.Now, World.Day, ModConfig.ShareDays.Value);
                Save(); // first saved, then said
                Messages.Answer(sender, id, goods);
                return;
            }
            if (what != "give")
            {
                string said = "";
                List<Goods> took = what == "answer" ? AnswerFor(d, sender, id, which, answer, items, out said) : what == "feast" ? FeastFor(d, id, items) : new List<Goods>();
                Save();
                Messages.Answer(sender, id, took, said);
                return;
            }
            Receipt r = VillageRules.Give(d, m_state, id, items, World.Now, World.Day, out int done);
            Save();
            Thank(d, PlayerOf(sender), done);
            Messages.Answer(sender, id, r.Lines.Select(l => new Goods(l.Prefab, l.Count)));
        }

        private void RPC_Really(long sender, string delivery, string prefab, int gave)
        {
            if (Running(out VillageDef d) && VillageRules.Really(d, m_state, delivery, prefab, gave)) Save();
        }

        private void RPC_Job(long sender)
        {
            if (!Running(out VillageDef d) || !VillageRules.TakeJob(d, m_state)) return;
            Save();
            m_jobAt = 0f;
        }

        /// <summary>News from another game (or this one): every game with this village loaded hears it, the one that runs it acts.</summary>
        internal void Heard(string what, string who, int a, int b)
        {
            if (!Mine || Def == null || State == null) return;
            if (!Running(out _))
            {
                // just taken over: saving now could write an older state over the last owner's changes, so it's kept until then
                if (!m_unreadable && m_waiting.Count < 100) m_waiting.Add(() => Heard(what, who, a, b));
                return;
            }
            bool changed = false;
            if (what == "fell" && ErrandPersonFell(who)) return;
            if (what == "foe" && a >= VillageRules.RaidMark)
            {
                changed = a >= VillageRules.ErrandMark ? VillageRules.ErrandFoeFell(m_state, a - VillageRules.ErrandMark, b) : VillageRules.RaiderFell(m_state, a - VillageRules.RaidMark, b);
                if (changed) Save();
                return;
            }
            if (what == "fell") changed = VillageRules.Left(m_state, who, World.Now, World.Day, ModConfig.ReplaceDays.Value);
            else if (what == "joined")
            {
                changed = !m_state.OfferTaken;
                m_state.OfferTaken = true;
                changed |= VillageRules.Left(m_state, who, World.Now, World.Day, ModConfig.ReplaceDays.Value);
            }
            else if (what == "foe") changed = VillageRules.FoeFell(Def, m_state, a, b, World.Now, World.Day);
            if (!changed) return;
            Save();
            if (what != "foe" || m_state.Job != JobState.Done) return;
            Messages.News(Centre, $"{Def.Name} is safe from them");
            Thank(Def, 0L, 1);
        }

        // ---- the commands (on the game that types them, which takes the village over first) ----

        internal const string NotYet = "Another game ran that village until now. Try again in a few seconds.";

        private readonly List<Action> m_waiting = new List<Action>(); // news that came just after it was taken over

        private void HearWaiting()
        {
            if (m_waiting.Count == 0) return;
            List<Action> news = m_waiting.ToList();
            m_waiting.Clear();
            foreach (Action one in news) one();
        }

        /// <summary>False when another game ran it until now: its last changes may still be on the way (NotYet).</summary>
        internal bool TakeOver()
        {
            if (!Valid) return false;
            if (!Mine) { m_view.ClaimOwnership(); m_ownedSince = -1f; }
            return Running(out _);
        }

        internal bool Command(Func<VillageDef, VillageState, bool> change)
        {
            if (!TakeOver()) return false;
            int mark = m_state.Mark;
            if (!change(Def, m_state)) return false;
            Save();
            if (m_state.Mark != mark) NewStage(Def);
            m_mark = m_state.Mark;
            return true;
        }

        // ---- the post ----

        public float GetHoverOffset() => 0f; // required by Hoverable in current Valheim
        public string GetHoverName() => Def?.Name ?? "Village";

        public string GetHoverText()
        {
            if (Def == null || State == null) return GetHoverName();
            string s = $"{Def.Name}\n{VillageRules.Now(Def, State).Name}\n[<color=yellow><b>$KEY_Use</b></color>] Talk";
            return Localization.instance != null ? Localization.instance.Localize(s) : s;
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || user != Player.m_localPlayer) return false;
            if (Def == null || State == null) { user.Message(MessageHud.MessageType.Center, "Nobody answers yet"); return true; }
            VillageWindow.Open(this);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;
    }
}
