using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>
    /// The land outside the wall: where the farm stands, and the fields and pastures the village lays out round it. Where all of it
    /// goes is worked out by LandRules on a map of the ground; here that map is drawn up, and the land made ready bit by bit: what
    /// grows wild cleared, the field hoed, the fence set up along the slope. None of it is levelled. The crops and the animals are
    /// pictures, as the crops of a field inside are.
    /// </summary>
    public sealed partial class VillageMarker
    {
        private const float LandFar = LandRules.Far;
        private static string LandName(int no) => "npcv land " + no; // (no building can be called that)

        private LandMap m_map;
        private LandRules.Look m_look;
        private string m_lookFor = ""; // the plot it's looking for; "": land
        private int m_mapAt;
        private float m_landAt, m_farmUntil;
        private bool m_landSwept;
        private readonly HashSet<string> m_nowhere = new HashSet<string>(); // looked for, and not found for now
        private readonly Dictionary<int, int> m_fenced = new Dictionary<int, int>(); // area, and the version of its fence that stands
        private LandWork m_lay;

        private sealed class LandWork
        {
            public Area A;
            public List<LandRules.Part> Fence;
            public int Version;
            public bool Cleared;
            public Queue<P3> Paint;
            public Queue<int> Left;
        }

        private static FarmPlan FarmOf(BuildDef b)
        {
            Blueprint plan = VillageFiles.Building(b.File);
            return plan == null ? null : FarmPlan.Of(plan, IsCrop);
        }

        private void StopLand() { m_map = null; m_look = null; m_lay = null; m_landSwept = false; m_fenced.Clear(); m_nowhere.Clear(); m_landAt = m_farmUntil = 0f; }

        /// <summary>A building outside is all here. (One inside is, once the village has settled.)</summary>
        private bool Here(BuildDef b, float reach) => b == null || !b.Out || World.Whole(PlotSpot(b, new P3()), reach + 4f);

        private Vector3 LandSpot(Area a, float x, float z, float up = 0f)
        {
            P3 p = a.Out(x, z);
            Vector3 v = Spot(p.X, p.Z);
            if (World.Ground(v, out float y)) v.y = y;
            v.y += up;
            return v;
        }

        /// <summary>On a village's land, or where one of its buildings outside stands.</summary>
        private bool OnLand(Vector3 at)
        {
            if (State == null || (m_state.Land.Count == 0 && m_state.Out.Count == 0)) return false;
            Vector3 v = Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f)) * (at - Centre);
            var p = new P3(v.x, 0f, v.z);
            if (p.Flat > LandFar + 10f) return false;
            foreach (Area a in m_state.Land) if (a.Holds(p, 1f)) return true;
            VillageDef d = Def;
            foreach (KeyValuePair<string, OutSpot> o in m_state.Out)
            {
                float far = new P3(o.Value.X - p.X, 0f, o.Value.Z - p.Z).Flat;
                if (d != null && d.Plot(o.Key) is PlotDef q && far <= q.Size / 2f + 1f && (m_state.Added.Exists(x => x.Plot == o.Key) || m_state.Site.Plot == o.Key)) return true;
            }
            return false;
        }

        // ---- the place for the farm ----

        private IEnumerable<PlotDef> Unplaced(VillageDef d) => d.Plots.Where(p => p.Outside && !m_state.Out.ContainsKey(p.Name) && !m_state.Added.Exists(a => a.Plot == p.Name));

        /// <summary>A place outside is still being looked for: nothing's picked until that's known, but never for long.</summary>
        internal bool Seeking(VillageDef d)
        {
            if (!d.Grows || !d.Plots.Exists(p => p.Outside)) return false;
            if (!m_settled) return true;
            if (!Unplaced(d).Any(p => !m_nowhere.Contains(p.Name))) return false;
            if (m_farmUntil == 0f) m_farmUntil = Time.time + 60f + 5f * d.Plots.Count(p => p.Outside);
            return Time.time < m_farmUntil;
        }

        /// <summary>A player built there before the village did: it looks for another place.</summary>
        private void ForgetTaken(VillageDef d)
        {
            foreach (PlotDef p in d.Plots.Where(p => p.Outside && m_state.Taken.Contains(p.Name) && m_state.Out.ContainsKey(p.Name) && m_state.Site.Plot != p.Name && !m_state.Added.Exists(a => a.Plot == p.Name)).ToList())
            {
                m_state.Out.Remove(p.Name);
                m_state.Taken.Remove(p.Name);
                m_farmUntil = 0f;
                m_landAt = 0f;
                Save();
            }
        }

        // ---- every second ----

        private void LandSecond(VillageDef d)
        {
            if (!m_state.Ground || !m_settled || (!LandRules.Any(d) && m_state.Land.Count == 0 && !d.Plots.Exists(p => p.Outside))) return;
            ForgetTaken(d);
            if (m_lay != null) { LayOn(); return; }
            if (m_look != null || Time.time < m_landAt) return;
            m_landAt = Time.time + 5f;
            if (!m_landSwept) { m_landSwept = true; Sweep(); }
            if (LandRules.Refit(d, m_state, FarmOf)) { Save(); Sweep(); m_landAt = Time.time + 2f; return; }
            foreach (Area a in m_state.Land.OrderBy(a => a.Laid ? 1 : 0))
            {
                if (!LayStart(d, a)) continue;
                m_landAt = Time.time + 1f;
                return;
            }
            PlotDef want = Unplaced(d).FirstOrDefault(p => !m_nowhere.Contains(p.Name));
            if (want == null && (m_nowhere.Contains("") || !LandRules.More(d, m_state, FarmOf))) return;
            if (!World.Whole(Centre, LandFar + 2f)) { m_landAt = Time.time + 2f; return; }
            m_lookFor = want?.Name ?? "";
            m_map = new LandMap(LandFar) { Water = World.Water };
            m_mapAt = 0;
            m_look = new LandRules.Look();
            Obstacles(m_map);
        }

        /// <summary>Every frame while it's looking: a part of the map, then a part of the search.</summary>
        private void LandFrame(VillageDef d)
        {
            if (m_look == null) return;
            try { LookOn(d); }
            catch (Exception) { m_look = null; m_map = null; m_nowhere.Add(m_lookFor); m_landAt = Time.time + 600f; throw; }
        }

        private void LookOn(VillageDef d)
        {
            if (m_mapAt < m_map.Count)
            {
                for (int n = 0; n < 500 && m_mapAt < m_map.Count; n++, m_mapAt++)
                {
                    P3 p = m_map.At(m_mapAt);
                    if (World.Ground(Spot(p.X, p.Z), out float y)) m_map.Set(m_mapAt, y);
                }
                if (m_mapAt < m_map.Count) return;
                if (m_lookFor.Length > 0)
                {
                    PlotDef p = d.Plot(m_lookFor);
                    List<FileDef> fit = p == null ? new List<FileDef>() : d.Buildings.Where(x => x.Most > 0 && VillageRules.MayStand(x, p)).SelectMany(x => VillageRules.Looks(d, m_state, x, p)).ToList();
                    // turned for the gates of the first level that has any; a dock for its biggest level
                    Blueprint plan = fit.Select(f => VillageFiles.Building(f.Name)).Where(f => f != null).OrderBy(f => p.Shore ? -f.Reach : FarmPlan.Of(f, IsCrop).Gates.Count > 0 ? 0f : 1f).FirstOrDefault();
                    if (plan == null) { LookDone(d, null); return; }
                    float reach = fit.Max(f => f.Reach);
                    m_look = p.Shore ? LandRules.Dock(d, m_state, m_map, FarmPlan.Of(plan, IsCrop), reach, fit.Min(f => VillageFiles.Building(f.Name)?.Sink ?? plan.Sink)) : LandRules.Farm(d, m_state, m_map, FarmPlan.Of(plan, IsCrop), reach);
                }
                else m_look = LandRules.Next(d, m_state, m_map, FarmOf);
                return;
            }
            if (!m_look.Step()) LookDone(d, m_look);
        }

        private void LookDone(VillageDef d, LandRules.Look found)
        {
            m_look = null;
            m_map = null;
            m_landAt = Time.time + 1f;
            if (found == null || !found.Found)
            {
                m_nowhere.Add(m_lookFor); // until the village is loaded anew; a wood may be gone by then
                Plugin.Log.LogInfo(m_lookFor.Length > 0 ? $"{d.Name}: no good ground outside for {m_lookFor}" : $"{d.Name}: no good ground for more land near the farm");
                return;
            }
            if (m_lookFor.Length > 0)
            {
                m_state.Out[m_lookFor] = found.Spot;
                Plugin.Log.LogInfo($"{d.Name}: {m_lookFor} is {Way(Spot(found.Spot.X, found.Spot.Z).x, Spot(found.Spot.X, found.Spot.Z).z)} of the village");
            }
            else
            {
                LandRules.Add(m_state, found.Area);
                Messages.News(Centre, $"{d.Name} lays out a new {(found.Area.Pasture ? "pasture" : "field")}");
            }
            Save();
        }

        /// <summary>What the village stays clear of: what anyone built, other places, and where something's going on. And the trees.</summary>
        private void Obstacles(LandMap m)
        {
            Quaternion back = Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            P3 Mine_(Vector3 at) { Vector3 v = back * (at - Centre); return new P3(v.x, 0f, v.z); }
            void Stop(Vector3 at, float r) { P3 p = Mine_(at); m.Stop(p.X, p.Z, r); }
            int of = PartRules.Id(Id);
            foreach (ZDO z in World.Around(Centre, LandFar + 45f))
            {
                if (z.GetInt(K_Of, 0) == of) continue;
                GameObject go = ZNetScene.instance.FindInstance(z.m_uid);
                if (go == null || go == gameObject) continue;
                PrivateArea ward = go.GetComponent<PrivateArea>();
                if (ward != null) { Stop(go.transform.position, ward.m_radius + 2f); continue; }
                if (go.GetComponent<Piece>() != null) { Stop(go.transform.position, 5f); continue; }
                if (go.GetComponent<MineRock>() != null || go.GetComponent<MineRock5>() != null) { Stop(go.transform.position, 4f); continue; }
                if (go.GetComponent<TreeBase>() != null) m.Trees.Add(Mine_(go.transform.position));
            }
            foreach (Location l in FindObjectsByType<Location>(FindObjectsSortMode.None))
                if (l != null && Utils.DistanceXZ(l.transform.position, Centre) is float far && far > 5f && far < 200f) Stop(l.transform.position, l.m_exteriorRadius + 2f);
            foreach (VillageMarker v in All) if (v && v != this && v.Valid) Stop(v.Centre, v.Radius + 8f);
            if (m_state.Shore == 1) Stop(new Vector3(m_state.ShoreAt.X, 0f, m_state.ShoreAt.Z), 5f);
            if (m_state.FoesOut && m_state.Job == JobState.Taken) Stop(new Vector3(m_state.FoesX, 0f, m_state.FoesZ), 8f);
            if (m_state.ErrandSet) Stop(ErrandSpot, 6f);
            foreach (P3 p in m_state.ErrandPoints) Stop(new Vector3(p.X, 0f, p.Z), 4f);
        }

        // ---- laying it out ----

        /// <summary>Fences of land that was given up go.</summary>
        private void Sweep()
        {
            var gone = new HashSet<int>(Enumerable.Range(1, m_state.LandNo).Where(n => !m_state.Land.Exists(a => a.No == n)).Select(n => PartRules.Id(LandName(n))));
            if (gone.Count == 0) return;
            foreach (ZDO z in Pieces(0)) if (gone.Contains(z.GetInt(K_Building, 0))) World.Destroy(z);
        }

        /// <summary>Begins on one that isn't as it should be. True when that takes this second.</summary>
        private bool LayStart(VillageDef d, Area a)
        {
            BuildDef farm = LandRules.Farms(d, m_state).Find(b => b.Id == a.Of);
            if (farm != null) farm = LandRules.Now(d, m_state, farm);
            List<LandRules.Part> fence = LandRules.Fence(a, farm, farm != null ? FarmOf(farm) : null);
            int version = LandRules.Version(a, fence);
            if (m_fenced.TryGetValue(a.No, out int stands) && stands == version) return false;
            if (!World.Whole(LandSpot(a, 0f, 0f), a.Reach + 6f)) return false;
            List<ZDO> pieces = Pieces(PartRules.Id(LandName(a.No))), old = pieces.Where(z => z.GetInt(K_Version, 0) != version).ToList();
            foreach (ZDO z in old) World.Destroy(z);
            if (old.Count > 0) return true; // counted afresh then
            if (!a.Laid && pieces.Count == 0 && SomeoneBuilt(a))
            {
                m_state.Land.Remove(a);
                Save();
                return true;
            }
            var there = new HashSet<int>(pieces.Select(z => z.GetInt(K_Part, 0) - 1));
            m_lay = new LandWork { A = a, Fence = fence, Version = version, Cleared = a.Laid, Paint = new Queue<P3>(a.Laid || a.Pasture ? new List<P3>() : LandRules.Brush(a, Brush)), Left = new Queue<int>(PartRules.Missing(fence.Count, there)) };
            return true;
        }

        private const float Brush = 1.6f;

        private bool SomeoneBuilt(Area a) => World.Around(LandSpot(a, 0f, 0f), a.Reach + 2f).Any(z =>
        {
            if (z.GetInt(K_Of, 0) != 0) return false;
            GameObject go = ZNetScene.instance.FindInstance(z.m_uid);
            if (go == null || go.GetComponent<Piece>() == null) return false;
            Vector3 v = Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f)) * (go.transform.position - Centre);
            return a.Holds(new P3(v.x, 0f, v.z), 1f);
        });

        /// <summary>A second's work: first the ground, then the fence, so there's something to see.</summary>
        private void LayOn()
        {
            LandWork w = m_lay;
            if (!m_state.Land.Contains(w.A)) { Area same = m_state.Land.Find(a => a.No == w.A.No); if (same == null) { m_lay = null; return; } w.A = same; } // (the state was read anew)
            if (!World.Whole(LandSpot(w.A, 0f, 0f), w.A.Reach + 6f)) { m_lay = null; return; }
            if (!w.Cleared)
            {
                w.Cleared = true;
                Quaternion back = Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
                foreach (ZDO z in World.Around(LandSpot(w.A, 0f, 0f), w.A.Reach + 2f))
                {
                    Vector3 v = back * (z.GetPosition() - Centre);
                    if (!w.A.Holds(new P3(v.x, 0f, v.z), 0.8f)) continue;
                    GameObject go = ZNetScene.instance.FindInstance(z.m_uid);
                    if (go != null && Natural(go)) World.Destroy(z);
                }
                return;
            }
            for (int i = 0; i < 4 && w.Paint.Count > 0; i++) { P3 p = w.Paint.Dequeue(); Ground.Brush(LandSpot(w.A, p.X, p.Z), VillageMarker.Brush, TerrainModifier.PaintType.Cultivate); }
            if (w.Paint.Count > 0) return;
            for (int i = 0; i < (w.A.Laid ? 30 : 3) && w.Left.Count > 0; i++)
            {
                int n = w.Left.Dequeue();
                LandRules.Part part = w.Fence[n];
                Vector3 at = LandSpot(w.A, part.X, part.Z, part.Y);
                if (Player.GetClosestPlayer(at, 1.3f) != null) { w.Left.Enqueue(n); break; }
                SetFence(w, part, n, at);
            }
            if (w.Left.Count > 0) return;
            m_lay = null;
            m_fenced[w.A.No] = w.Version;
            if (w.A.Laid) return;
            w.A.Laid = true;
            Save();
            Plugin.Log.LogInfo($"{Def.Name}: {(w.A.Pasture ? "pasture" : "field")} {w.A.No} is laid out ({w.A.W:0.#} by {w.A.L:0.#} m, {w.Fence.Count} pieces)");
        }

        private void SetFence(LandWork w, LandRules.Part part, int n, Vector3 at)
        {
            GameObject prefab = Prefab(part.Prefab, "(the fence of a field)");
            if (prefab == null) return;
            float tilt = 0f;
            if (part.Tilt)
            {
                P3 e = LandRules.Turned(1f, 0f, part.Turn);
                float a = LandSpot(w.A, part.X - e.X, part.Z - e.Z).y, b = LandSpot(w.A, part.X + e.X, part.Z + e.Z).y;
                tilt = Mathf.Clamp(Mathf.Atan2(b - a, 2f) * Mathf.Rad2Deg, -30f, 30f);
                at.y = (a + b) / 2f + part.Y;
            }
            GameObject go = Instantiate(prefab, at, Quaternion.Euler(0f, transform.eulerAngles.y + w.A.Turn + part.Turn, 0f) * Quaternion.Euler(0f, 0f, tilt));
            ZNetView v = go.GetComponent<ZNetView>();
            if (v == null || !v.IsValid()) { Destroy(go); return; }
            Mark(v.GetZDO(), LandName(w.A.No), w.Version, n);
            Piece p = go.GetComponent<Piece>();
            if (!w.A.Laid && p != null && p.m_placeEffect != null) p.m_placeEffect.Create(at, go.transform.rotation);
        }

        // ---- the animals, on every game that has the village loaded ----

        private sealed class Grazer { public Area In; public string Key; public int No; public GameObject Go; public Animator Anim; public bool Walks; }
        private readonly List<Grazer> m_herd = new List<Grazer>();
        private float m_herdLook;

        private void ClearHerd()
        {
            foreach (Grazer g in m_herd) if (g.Go != null) Destroy(g.Go);
            m_herd.Clear();
        }

        /// <summary>
        /// Pictures of animals. Where each is at any moment follows from the world's clock (LandRules.Graze), so every player sees the
        /// same one in the same place and nothing is sent or saved. They can't be hurt, tamed or bred, and drop nothing.
        /// </summary>
        private void ShowHerd()
        {
            VillageDef d = Def;
            if (Time.time >= m_herdLook)
            {
                m_herdLook = Time.time + 2f;
                Player p = Player.m_localPlayer;
                if (d == null || State == null || p == null || !LandRules.Any(d) || Utils.DistanceXZ(p.transform.position, Centre) > 130f) { if (m_herd.Count > 0) ClearHerd(); return; }
                // in the pastures, and in the yards of the farm's own file
                Dictionary<int, int> laid = LandRules.Herd(d, m_state, out string kind);
                List<KeyValuePair<Area, int>> herd = m_state.Land.Where(a => laid.ContainsKey(a.No)).Select(a => new KeyValuePair<Area, int>(a, laid[a.No])).Concat(LandRules.Pens(d, m_state, FarmOf)).ToList();
                var keys = herd.ToDictionary(h => h.Key.Save(), h => h.Value);
                foreach (Grazer g in m_herd.Where(g => !keys.TryGetValue(g.Key, out int n) || g.No >= n).ToList()) { if (g.Go != null) Destroy(g.Go); m_herd.Remove(g); }
                foreach (KeyValuePair<Area, int> h in herd)
                    for (int i = 0; i < h.Value; i++)
                        if (!m_herd.Exists(g => g.Key == h.Key.Save() && g.No == i))
                        {
                            GameObject go = AnimalLooks.Make(kind);
                            m_herd.Add(new Grazer { In = h.Key, Key = h.Key.Save(), No = i, Go = go, Anim = go != null ? go.GetComponentInChildren<Animator>() : null });
                        }
            }
            if (m_herd.Count == 0 || State == null) return;
            double now = World.Now;
            foreach (Grazer g in m_herd)
            {
                if (g.Go == null) continue;
                Area a = g.In;
                P3 p = LandRules.Graze(a, g.No, now, out float turn, out float speed);
                Vector3 to = LandSpot(a, p.X, p.Z), at = g.Go.transform.position;
                bool first = (to - at).sqrMagnitude > 9f; // just made, or the clock was put right
                g.Go.transform.position = first ? to : Vector3.MoveTowards(at, to, 2.5f * Time.deltaTime);
                Quaternion look = Quaternion.Euler(0f, transform.eulerAngles.y + a.Turn + turn, 0f);
                g.Go.transform.rotation = first ? look : Quaternion.RotateTowards(g.Go.transform.rotation, look, 120f * Time.deltaTime);
                if (g.Anim != null && (first || g.Walks != speed > 0f)) { g.Walks = speed > 0f; AnimalLooks.Walk(g.Anim, speed); }
            }
        }

        // ---- for the commands ----

        internal string LandWords() => string.Join("\n", LandRules.Words(Def, State, FarmOf))
            + (m_nowhere.Count > 0 ? "\nLooked for more and found no good ground. It looks again when the village is loaded anew, or with npcv_land again." : m_look != null ? "\nLooking for good ground now." : "");

        /// <summary>npcv_land again: its fields and pastures are given up and looked for anew, and so is the farm's place if it has none yet.</summary>
        internal string LandAgain()
        {
            if (!TakeOver()) return NotYet;
            int n = m_state.Land.Count;
            foreach (Area a in m_state.Land)
            {
                if (a.Pasture || !a.Laid || !World.Whole(LandSpot(a, 0f, 0f), a.Reach + 6f)) continue;
                foreach (P3 p in LandRules.Brush(a, Brush)) Ground.Brush(LandSpot(a, p.X, p.Z), Brush + 0.3f, TerrainModifier.PaintType.Reset);
            }
            m_state.Land.Clear();
            foreach (string plot in m_state.Out.Keys.Where(k => m_state.Site.Plot != k && !m_state.Added.Exists(a => a.Plot == k)).ToList()) m_state.Out.Remove(plot);
            Zdo.Set(K_Field, new FieldState().Save());
            Save();
            StopLand();
            Sweep();
            m_landAt = Time.time + 2f;
            return $"{n} fields and pastures given up. New ones are looked for in a few seconds, round the farm that stands. npcv_land says what comes of it.";
        }
    }

    /// <summary>What an animal looks like, copied from the game's own once: its body and how it moves, and nothing that thinks, bites or drops.</summary>
    internal static class AnimalLooks
    {
        private static readonly Dictionary<string, GameObject> s_looks = new Dictionary<string, GameObject>();

        public static GameObject Make(string animal)
        {
            if (!s_looks.TryGetValue(animal, out GameObject look) || look == null) s_looks[animal] = look = Take(animal);
            GameObject go = UnityEngine.Object.Instantiate(look, new Vector3(0f, -5000f, 0f), Quaternion.identity);
            go.SetActive(true);
            foreach (Animator a in go.GetComponentsInChildren<Animator>()) { a.fireEvents = false; a.applyRootMotion = false; Walk(a, 0f); }
            return go;
        }

        public static void Walk(Animator a, float speed)
        {
            foreach (AnimatorControllerParameter p in a.parameters)
            {
                if (p.name == "forward_speed") a.SetFloat(p.nameHash, speed);
                else if (p.name == "onGround") a.SetBool(p.nameHash, true);
            }
        }

        private static GameObject Take(string animal)
        {
            var look = new GameObject("npcv_animal");
            look.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(look);
            GameObject src = ZNetScene.instance.GetPrefab(animal);
            Animator body = src != null && src.GetComponent<Character>() != null ? src.GetComponentInChildren<Animator>(true) : null;
            if (body == null) { Plugin.WarnOnce($"This game has no animal called {animal}: the pastures stay empty"); return look; }
            MarkerPrefab.Copy(animal, src, body.gameObject, look.transform, Vector3.zero, Quaternion.identity);
            return look;
        }
    }
}
