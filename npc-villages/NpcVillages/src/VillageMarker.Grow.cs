using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace NpcVillages
{
    /// <summary>
    /// The building a village is adding by itself. Which one, where, and how far it is, is counted by the clock (GrowRules); here
    /// it's set down to match, piece by piece from the ground up, with poles round it and a pile of wood that gets used up. Come
    /// back after hours and it's brought up to where it should be, a few pieces each frame.
    /// </summary>
    public sealed partial class VillageMarker
    {
        /// <summary>The building site as this game has it. Lost when another game takes over: that one counts what stands.</summary>
        private sealed class SiteWork
        {
            public int No, Files;
            public BuildDef Def;
            public Blueprint Plan;
            public List<ZDO> Old;     // the building that was here, from the ground up, as far as it still stands
            public int OldAll;        // how many pieces that had, by its file
            public bool Bare;         // nothing was done to the ground yet
            public List<int> Order;   // of its pieces, in the order they go up
            public HashSet<int> Stands;
            public readonly Queue<ZDO> Away = new Queue<ZDO>(); // pieces of the old one that go now
            public int Upto;          // how many of that order were due when last looked at
            public readonly Queue<int> Ready = new Queue<int>();
            public readonly List<int> Held = new List<int>(); // someone stands there
            public readonly List<int> Last = new List<int>(); // the last few that went up
            public List<SiteRules.Prop> Props;
            public HashSet<int> PropsStand;
        }

        private const string SiteProps = "npcv site"; // (no building can be called that)

        private SiteWork m_site;
        private bool m_siteClean; // nothing's left of a site that's over
        private float m_takenAt, m_siteAt;

        private void GrowSecond(VillageDef d)
        {
            if (!d.Grows || !m_state.Ground) return;
            if (m_state.Taken.Count > 0 && Time.time > m_takenAt) { m_state.Taken.Clear(); m_takenAt = Time.time + 60f; }
            bool raises = m_state.Raising, buildsOn = raises && VillageRules.BuildsOn(d, m_state);
            bool save = VillageRules.Grow(d, m_state, World.Now, World.Day, m_settled && AllStands(d) ? (Func<BuildDef, string>)PlayersThings : null, out string what, out Placed which);
            if (save) Save();
            if (m_state.Taken.Count == 0) m_takenAt = Time.time + 60f;
            if (what == "picked")
            {
                bool why = VillageRules.WhySite(d, m_state, out Lack lack);
                if (m_state.Raising) Messages.News(Centre, $"{d.Name} would like to make its {Words(which.Kind)} better");
                else Messages.News(Centre, $"{d.Name} wants to build {A(which.Kind)}" + (why && lack.Need.Say.Length > 0 ? $": \"{lack.Need.Say}\"" : ""));
            }
            else if (what == "begun") Messages.News(Centre, buildsOn ? $"{d.Name} is building on to its {Words(which.Kind)}" : raises ? $"{d.Name} takes down its {Words(which.Kind)}, for a better one" : $"{d.Name} has started on {A(which.Kind)}");
            else if (what == "done")
            {
                Plugin.Log.LogInfo($"{d.Name} ({Id}): {which.Id} is done ({which.File})");
                Messages.News(Centre, raises ? $"{d.Name} has a better {Words(which.Kind)}" : $"{d.Name} has a new {Words(which.Kind)}");
                m_buildAt = 0f; // what's still missing of it goes up at once
            }
            if (!m_settled) return;
            if (!m_state.Building) { if (m_site != null || !m_siteClean) EndSite(); return; }
            m_siteClean = false;
            if ((m_site == null || m_site.No != m_state.SiteNo || m_site.Files != VillageFiles.Version) && !BeginSite(d)) return;
            SiteSecond();
        }

        // ---- making one better: the old one comes down first (RaiseRules) ----

        private const string LeftOver = "npcv left"; // chests of a building that's gone, kept for what's in them
        private const int MostAtOnce = 300;

        /// <summary>What still stands of the building as it was, from the ground up. Chests with things in them aren't part of it any more.</summary>
        private List<ZDO> OldPieces(BuildDef b, Blueprint plan)
        {
            List<ZDO> old = Pieces(PartRules.Id(b.Id)).Where(z => z.GetInt(K_Version, 0) != plan.Hash).OrderBy(z => z.GetInt(K_Part, 0)).ToList();
            LeaveChests(old);
            return old;
        }

        /// <summary>A chest with things in it stays where it stands when its building goes. It's nobody's then, and is taken away once it's empty.</summary>
        private static void LeaveChests(List<ZDO> pieces)
        {
            foreach (ZDO z in pieces.Where(HoldsThings).ToList())
            {
                z.SetOwner(ZDOMan.GetSessionID());
                z.Set(K_Building, PartRules.Id(LeftOver));
                pieces.Remove(z);
            }
        }

        private void ClearLeft()
        {
            foreach (ZDO z in Pieces(PartRules.Id(LeftOver))) if (!HoldsThings(z)) World.Destroy(z);
        }

        /// <summary>Takes the old one down as far as it should be by now, the roof first. True as long as some of it is there.</summary>
        private static bool ComeDown(SiteWork w, double part)
        {
            if (w.Old.Count == 0) return w.Away.Count > 0;
            // by the numbers the pieces have, so it comes out the same in whichever game goes on with it
            int left = RaiseRules.Left(Mathf.Max(w.Old[w.Old.Count - 1].GetInt(K_Part, 0), w.OldAll), part);
            while (w.Old.Count > 0 && w.Old[w.Old.Count - 1].GetInt(K_Part, 0) > left)
            {
                ZDO z = w.Old[w.Old.Count - 1];
                w.Old.RemoveAt(w.Old.Count - 1);
                if (!z.IsValid()) continue;
                var one = new List<ZDO> { z };
                LeaveChests(one); // someone may have put something in it just now
                if (one.Count > 0) w.Away.Enqueue(z);
            }
            return true;
        }

        private string PlayersThings(BuildDef b)
        {
            Blueprint plan = VillageFiles.Building(b.File);
            return plan == null ? null : InTheWay(b, plan, false);
        }

        /// <summary>For the window: why it isn't building though it's short of something.</summary>
        private string NoPlot(VillageDef d)
        {
            if (d == null || !d.Grows) return "";
            string better = m_state.Taken.FirstOrDefault(t => t.StartsWith("^")), plot = m_state.Taken.FirstOrDefault(t => !t.StartsWith("^"));
            if (VillageRules.HeldUp(d, m_state)) return $"They'd like to build, but something a player built stands on the plot \"{Words(plot)}\"";
            if (m_state.HasSite || VillageRules.Lacks(d, m_state).Count > 0) return "";
            return better != null ? $"They'd like to make the {Words(better.Substring(1))} better, but something a player built stands too close to it" : "";
        }

        private bool BeginSite(VillageDef d)
        {
            m_site = null;
            if (Time.time < m_siteAt) return false;
            BuildDef b = VillageRules.SiteBuild(d, m_state);
            Blueprint plan = b != null ? VillageFiles.Building(b.File) : null;
            if (plan == null) return false;
            if (m_state.Raising) Keep(b, plan);
            HouseCheck.Look(b.File);
            List<ZDO> old = m_state.Raising ? OldPieces(b, plan) : new List<ZDO>();
            // (a house that grows has most of its pieces already, also while some of the old ones still have to go)
            HashSet<int> stands = old.Count > 0 ? new HashSet<int>(Pieces(PartRules.Id(b.Id)).Where(z => z.GetInt(K_Version, 0) == plan.Hash).Select(z => z.GetInt(K_Part, 0) - 1)) : Count(b, plan);
            if (stands == null) { m_siteAt = Time.time + 2f; return false; } // counted afresh then
            List<ZDO> props = Pieces(PartRules.Id(SiteProps));
            foreach (ZDO z in props.Where(z => z.GetInt(K_Version, 0) != m_state.SiteNo)) World.Destroy(z);
            m_site = new SiteWork
            {
                No = m_state.SiteNo, Files = VillageFiles.Version, Def = b, Plan = plan, Stands = stands, Old = old, OldAll = old.Count > 0 ? VillageFiles.Building(VillageRules.AllBuilds(d, m_state).Find(x => x.Id == b.Id).File)?.Parts.Count ?? 0 : 0, Bare = stands.Count == 0 || VillageRules.BuildsOn(d, m_state), // (a side room comes on new ground)
               
                Order = SiteRules.Order(plan, Inside).Where(i => Prefab(plan.Parts[i].Prefab, b.File) != null).ToList(),
                Props = SiteRules.Props(plan, b.Around),
                PropsStand = new HashSet<int>(props.Where(z => z.GetInt(K_Version, 0) == m_state.SiteNo).Select(z => z.GetInt(K_Part, 0) - 1)),
            };
            return true;
        }

        /// <summary>What's put into a house once it's there.</summary>
        private static bool Inside(string prefab)
        {
            Piece p = ZNetScene.instance.GetPrefab(prefab)?.GetComponent<Piece>();
            return p != null && (p.m_category == Piece.PieceCategory.Furniture || p.m_category == Piece.PieceCategory.Crafting || p.GetComponent<Fireplace>() != null);
        }

        private void SiteSecond()
        {
            SiteWork w = m_site;
            double part = VillageRules.SitePart(m_state, World.Now);
            bool coming = m_state.Raising && ComeDown(w, part); // (the poles stand from the start)
            foreach (int i in w.Held) w.Ready.Enqueue(i);
            w.Held.Clear();
            if (!coming && w.Bare)
            {
                w.Bare = false;
                ClearSpot(w.Def, w.Plan);
                Ground.Paint(PlotSpot(w.Def, new P3()), w.Plan.Reach, w.Def.Ground);
            }
            for (int due = coming ? 0 : SiteRules.Due(w.Order.Count, m_state.Raising ? RaiseRules.Up(part) : part); w.Upto < due; w.Upto++)
                if (!w.Stands.Contains(w.Order[w.Upto])) w.Ready.Enqueue(w.Order[w.Upto]);
            for (int i = 0; i < w.Props.Count; i++)
            {
                bool should = part < w.Props[i].Until;
                if (should == w.PropsStand.Contains(i)) continue;
                if (!should)
                {
                    foreach (ZDO z in Pieces(PartRules.Id(SiteProps)).Where(z => z.GetInt(K_Part, 0) == i + 1)) World.Destroy(z);
                    w.PropsStand.Remove(i);
                    continue;
                }
                Vector3 at = PlotSpot(w.Def, w.Props[i].Part.Pos) + Vector3.up * w.Def.Sink; // (on the ground, however deep the building sits)
                if (Player.GetClosestPlayer(at, 1.3f) != null) continue; // next second, then
                Place(w.Def, w.Props[i].Part, SiteProps, w.No, i, at);
                w.PropsStand.Add(i); // also when this game has no such thing: it isn't tried again and again
            }
        }

        /// <summary>What's due goes up, within the limit for each frame.</summary>
        private void SiteFrame()
        {
            SiteWork w = m_site;
            if (w == null) return;
            while (w.Away.Count > 0 && MayPlace) World.Destroy(w.Away.Dequeue());
            while (w.Ready.Count > 0 && MayPlace)
            {
                int i = w.Ready.Dequeue();
                BlueprintPart part = w.Plan.Parts[i];
                Vector3 at = PlotSpot(w.Def, part.Pos);
                if (Player.GetClosestPlayer(at, 1.3f) != null) { w.Held.Add(i); continue; }
                GameObject go = Place(w.Def, part, w.Def.Id, w.Plan.Hash, i, at);
                w.Stands.Add(i);
                if (go == null) continue;
                w.Last.Add(i);
                if (w.Last.Count > 4) w.Last.RemoveAt(0);
                // to be heard at it; not when a whole wall has to be caught up with
                Piece p = w.Ready.Count < 3 ? go.GetComponent<Piece>() : null;
                if (p != null && p.m_placeEffect != null) p.m_placeEffect.Create(at, go.transform.rotation);
            }
        }

        private void EndSite()
        {
            m_site = null;
            m_siteClean = true;
            ClearLeft();
            foreach (ZDO z in Pieces(PartRules.Id(SiteProps))) World.Destroy(z);
        }

        // ---- the ground ----

        /// <summary>A tree, bush, rock or something to pick: nothing anyone made or owns.</summary>
        internal static bool Natural(GameObject go)
        {
            if (go.GetComponent<Piece>() != null || go.GetComponent<Character>() != null || go.GetComponent<ItemDrop>() != null || go.GetComponent<Container>() != null) return false;
            return go.GetComponent<TreeBase>() != null || go.GetComponent<TreeLog>() != null || go.GetComponent<MineRock>() != null || go.GetComponent<MineRock5>() != null
                || go.GetComponent<Destructible>() != null || go.GetComponent<Pickable>() != null;
        }

        /// <summary>Before they start, they cut down and carry off what grows where the building comes.</summary>
        private void ClearSpot(BuildDef b, Blueprint plan)
        {
            Vector3 mid = PlotSpot(b, new P3());
            List<Vector3> parts = b.Around ? plan.Parts.Select(p => PlotSpot(b, p.Pos)).ToList() : null;
            foreach (ZDO z in World.Around(mid, plan.Reach + 1f))
            {
                if (parts != null && !parts.Exists(p => Utils.DistanceXZ(p, z.GetPosition()) < 2f)) continue;
                GameObject go = ZNetScene.instance.FindInstance(z.m_uid);
                if (go != null && Natural(go)) World.Destroy(z);
            }
        }

        // ---- who builds ----

        /// <summary>One of the builders: beside the building, by what went up last, hammer in hand; now and then on to the next spot.</summary>
        private void HammerSecond(WorkerDef w, WorkRound r)
        {
            SiteWork site = m_site;
            if (site == null) { Rest(w, r); return; }
            if (!r.Has || Time.time > r.Until)
            {
                int i = site.Last.Count > 0 ? site.Last[Random.Range(0, site.Last.Count)] : site.Order.Count > 0 ? site.Order[0] : -1;
                if (i < 0) { Rest(w, r); return; }
                P3 piece = site.Plan.Parts[i].Pos;
                Vector3 at = PlotSpot(site.Def, SiteRules.Stand(site.Plan, piece, site.Def.Around));
                at.y = m_state.GroundY;
                Turn(r, at, PlotSpot(site.Def, piece), Time.time + Random.Range(14f, 24f));
            }
            if (Go(w, r, "Hammer", 2.2f) < 0f && Time.time - r.Since < 40f) r.Until = Mathf.Max(r.Until, Time.time + 5f); // still on the way
        }

        // ---- for the commands ----

        private static bool s_measuring;

        /// <summary>npcv_speed: this place with the game's checks on village buildings and without, in turns, so that the light or a passing deer counts the same for both.</summary>
        internal string Measure()
        {
            if (s_measuring) return "It's at it already.";
            if (ModConfig.Breakable.Value) return "With BuildingsCanBreak on the game does all its checks, so there's nothing to compare.";
            Plugin.Instance.StartCoroutine(MeasureRun()); // (not on the village: that could be unloaded halfway)
            return $"Stand still and look at the village for half a minute. {Pieces(0).Count} pieces stand here. (Turn off VSync and any frame limit first: they hide the difference.)";
        }

        private static IEnumerator MeasureRun()
        {
            s_measuring = true;
            var time = new float[2];
            var frames = new int[2];
            WearCheckPatch.Left = 0;
            try
            {
                for (int turn = 0; turn < 6; turn++)
                {
                    int which = turn % 2; // 0: the game does everything; 1: as this mod has it
                    WearCheckPatch.Everything = which == 0;
                    yield return new WaitForSecondsRealtime(0.5f);
                    for (float until = Time.realtimeSinceStartup + 4.5f; Time.realtimeSinceStartup < until;)
                    {
                        yield return null;
                        time[which] += Time.unscaledDeltaTime;
                        frames[which]++;
                    }
                }
            }
            finally { WearCheckPatch.Everything = false; s_measuring = false; }
            string One(int i) => frames[i] == 0 ? "?" : $"{time[i] / frames[i] * 1000f:0.00} ms a frame ({frames[i] / time[i]:0} a second)";
            string say = $"With the game's checks on village buildings: {One(0)}. Without: {One(1)}. {WearCheckPatch.Left} checks were left out in that time."
                + $" Most pieces set down in one frame, by all villages here together, since this was last asked: {Budget.Peak} (the limit is {ModConfig.PiecesPerFrame.Value}).";
            Budget.Forget();
            Plugin.Log.LogInfo(say);
            if (global::Console.instance != null) foreach (string line in say.Split(new[] { ". " }, StringSplitOptions.None)) global::Console.instance.Print(line);
        }
    }

    /// <summary>npcv_plots: poles round every plot and a sign at its front. Only this player sees them, and nothing of it is saved.</summary>
    internal static class PlotMarks
    {
        private static readonly List<GameObject> s_shown = new List<GameObject>();
        private static VillageMarker s_of;
        private static int s_files;
        private static float s_next;
        private static GameObject s_pole, s_sign;

        public static bool Toggle(VillageMarker m)
        {
            if (s_shown.Count > 0 && s_of == m) { Hide(); return false; }
            Show(m);
            return true;
        }

        public static void Show(VillageMarker m)
        {
            Hide();
            if (m == null || m.Def == null) return;
            s_of = m;
            s_files = VillageFiles.Version;
            if (s_pole == null) s_pole = Template(t => MarkerPrefab.Look("wood_pole", t, new Vector3(0f, 0.5f, 0f), Quaternion.identity));
            if (s_sign == null) s_sign = Template(t => { MarkerPrefab.Look("wood_pole2", t, new Vector3(0f, 0.8f, 0f), Quaternion.identity); MarkerPrefab.Look("sign", t, new Vector3(0f, 1.35f, 0.16f), Quaternion.identity); });
            foreach (PlotDef p in m.Def.Plots.Where(p => !p.Around))
            {
                float yaw = m.transform.eulerAngles.y + p.Turn;
                Vector3 mid = m.Spot(p.X, p.Z), front = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Put(s_sign, mid + front * (p.Size / 2f), yaw);
                int poles = Mathf.Clamp(Mathf.RoundToInt(p.Size * Mathf.PI / 2.5f), 6, 24);
                for (int i = 1; i < poles; i++) Put(s_pole, mid + Quaternion.Euler(0f, i * 360f / poles, 0f) * front * (p.Size / 2f), yaw);
            }
        }

        private static GameObject Template(Action<Transform> fill)
        {
            var go = new GameObject("npcv_plotmark");
            go.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(go);
            fill(go.transform);
            return go;
        }

        private static void Put(GameObject what, Vector3 at, float yaw)
        {
            if (World.Ground(at, out float y)) at.y = y;
            GameObject go = UnityEngine.Object.Instantiate(what, at, Quaternion.Euler(0f, yaw, 0f));
            go.SetActive(true);
            s_shown.Add(go);
        }

        private static void Hide()
        {
            foreach (GameObject go in s_shown) if (go != null) UnityEngine.Object.Destroy(go);
            s_shown.Clear();
            s_of = null;
        }

        /// <summary>Gone when their village is out of sight; drawn again when the files were read again.</summary>
        public static void Tick()
        {
            if (s_shown.Count == 0 || Time.time < s_next) return;
            s_next = Time.time + 1f;
            Player p = Player.m_localPlayer;
            if (s_of == null || p == null || Utils.DistanceXZ(p.transform.position, s_of.Centre) > 120f) Hide();
            else if (s_files != VillageFiles.Version && s_of.Def != null) Show(s_of);
        }
    }
}
