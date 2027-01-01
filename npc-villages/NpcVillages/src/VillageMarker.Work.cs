using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>
    /// The people of a village at work, for all to see: a farmer in the field, a cook at the fire, a fisherman on the shore, and
    /// whoever builds (HammerSecond, with the building sites). Only
    /// the seeing is done here. What they make comes with the shares, by the clock (WorkRules), so it makes no difference whether
    /// anyone watched. The village says who does what where; Villagers walks them there and moves their hands (VillagersLink.Work).
    /// </summary>
    public sealed partial class VillageMarker
    {
        private static readonly int K_Field = "npcv_field".GetStableHashCode(); // FieldState, apart from the village's own state

        /// <summary>What one of them is at.</summary>
        private sealed class WorkRound
        {
            public bool On;            // Villagers has been told of something to do
            public Vector3 At, Look;
            public float Since;        // since when they've been going there
            public float ThereAt = -1f;
            public float Until, RestUntil;
            public bool Has;
        }

        private readonly Dictionary<string, WorkRound> m_rounds = new Dictionary<string, WorkRound>();
        private float m_workAt, m_anywayUntil;

        /// <summary>For the command: they work now, whatever the hour and the weather.</summary>
        private bool Anyway => Time.time < m_anywayUntil;

        private void WorkSecond(VillageDef d, double now, double day)
        {
            if ((d.Workers.Count == 0 && m_state.Land.Count == 0) || !m_settled || !m_state.Ground || Time.time < m_workAt) return;
            m_workAt = Time.time + 1f;
            ShoreSecond(d);
            LandWork2(d, now, day);
            foreach (WorkerDef w in d.Workers)
            {
                if (w.Kind == WorkKind.Field) RipenField(w, now, day);
                if (!m_rounds.TryGetValue(w.Slot, out WorkRound r)) m_rounds[w.Slot] = r = new WorkRound();
                if (!VillagersLink.CanWork) continue;
                if (MayWork(w) && VillageRules.Works(d, m_state, w, now) && m_state.Made.Contains(w.Slot))
                {
                    switch (w.Kind)
                    {
                        case WorkKind.Field: FarmSecond(d, w, r, now, day); break;
                        case WorkKind.Cook: CookSecond(d, w, r); break;
                        case WorkKind.Fish: FishSecond(d, w, r); break;
                        case WorkKind.Build: HammerSecond(w, r); break;
                    }
                }
                else Rest(w, r);
            }
        }

        private static readonly WorkerDef s_nobody = new WorkerDef { Kind = WorkKind.Field, Grows = 0.25f };
        /// <summary>Who works the fields; nobody in particular where a village has land but no farmer.</summary>
        private static WorkerDef Farmer(VillageDef d, VillageState s) => d.Workers.Find(x => x.Kind == WorkKind.Field) ?? (s != null && s.Land.Count > 0 ? s_nobody : null);
        private float m_growAt;

        /// <summary>A new field is sown along with the others when they're next sown. Where no farmer can be seen at work, the fields are worked all the same.</summary>
        private void LandWork2(VillageDef d, double now, double day)
        {
            WorkerDef w = Farmer(d, m_state);
            if (w == null) return;
            FieldState f = FieldState.Read(Zdo.GetString(K_Field, ""));
            if (f.Phase == FieldPhase.Sow && f.Done == 0 && m_state.Land.Exists(a => !a.Pasture && a.Laid && !a.Used))
            {
                foreach (Area a in m_state.Land.Where(a => !a.Pasture && a.Laid)) a.Used = true;
                Save();
            }
            if (w != s_nobody && VillagersLink.CanWork) return;
            if (w == s_nobody && f.Tick(now, Grows(w, day))) Zdo.Set(K_Field, f.Save());
            if (Time.time < m_growAt || (World.Night && !Anyway) || f.Phase == FieldPhase.Grow) return;
            m_growAt = Time.time + 3f;
            int all = Plants(d).Count;
            if (all == 0) return;
            for (int i = AtATime(all); i > 0; i--) f.One(all, now, Grows(w, day));
            Zdo.Set(K_Field, f.Save());
        }

        /// <summary>How many plants a farmer does in one go: a big field takes longer than a small one, but not all day.</summary>
        private static int AtATime(int all) => Mathf.Max(1, Mathf.CeilToInt(all / 30f));

        /// <summary>By day, with no raid on its way and no feast; out in the open not in a thunderstorm either.</summary>
        private bool MayWork(WorkerDef w)
        {
            if (m_state.Raid != RaidState.None || Feasting) return false;
            if (Anyway) return true;
            return !World.Night && (w.Kind == WorkKind.Cook || !World.Storm);
        }

        private void Rest(WorkerDef w, WorkRound r)
        {
            r.Has = false;
            if (!r.On) return;
            r.On = false;
            VillagersLink.Work(Id, w.Slot, Centre, Centre, "", 0f, 0f);
        }

        /// <summary>Something new to do, at a place.</summary>
        private static void Turn(WorkRound r, Vector3 at, Vector3 look, float until)
        {
            r.At = at;
            r.Look = look;
            r.Since = Time.time;
            r.ThereAt = -1f;
            r.Until = until;
            r.Has = true;
        }

        /// <summary>Keeps them at it. Gives for how long they've been there now; -1 while they're on their way.</summary>
        private float Go(WorkerDef w, WorkRound r, string hold, float every)
        {
            r.On = true;
            VillagersLink.Work(Id, w.Slot, r.At, r.Look, hold, every, 60f);
            Vector3 where = VillagersLink.Where(Id, w.Slot);
            if (where == Vector3.zero || Utils.DistanceXZ(where, r.At) > 1.6f) { r.ThereAt = -1f; return -1f; }
            if (r.ThereAt < 0f) r.ThereAt = Time.time;
            return Time.time - r.ThereAt;
        }

        // ---- the farmer ----

        private double Grows(WorkerDef w, double day) => w.Grows * day;

        /// <summary>Crops grow by the clock, also while nobody's there and with nobody to tend them.</summary>
        private void RipenField(WorkerDef w, double now, double day)
        {
            FieldState f = FieldState.Read(Zdo.GetString(K_Field, ""));
            if (f.Tick(now, Grows(w, day))) Zdo.Set(K_Field, f.Save());
        }

        private void FarmSecond(VillageDef d, WorkerDef w, WorkRound r, double now, double day)
        {
            List<Plant0> spots = Plants(d);
            if (spots.Count == 0) { Rest(w, r); return; }
            FieldState f = FieldState.Read(Zdo.GetString(K_Field, ""));
            if (f.Phase == FieldPhase.Grow)
            {
                // tending: here and there with the hoe, and a rest in between
                if (Time.time < r.RestUntil) { Rest(w, r); return; }
                if (!r.Has || Time.time > r.Until)
                {
                    if (r.Has && Random.value < 0.3f) { r.RestUntil = Time.time + Random.Range(15f, 30f); Rest(w, r); return; }
                    Beside(r, spots, Random.Range(0, spots.Count), Time.time + Random.Range(15f, 25f));
                }
                Go(w, r, "Hoe", 2.5f);
                return;
            }
            int i = Mathf.Min(f.Done, spots.Count - 1);
            if (!r.Has || r.Until != i) Beside(r, spots, i, i); // (until: the number of the plant they're at)
            float there = Go(w, r, f.Phase == FieldPhase.Sow ? "Cultivator" : "", 1.8f);
            // one that can't be got to doesn't hold up the rest
            if (there < 3f && Time.time - r.Since < 25f) return;
            FieldPhase was = f.Phase;
            for (int n = AtATime(spots.Count); n > 0 && f.Phase == was; n--) f.One(spots.Count, now, Grows(w, day));
            Zdo.Set(K_Field, f.Save());
            r.Has = false;
        }

        /// <summary>Beside a plant, on the side of the field's middle, looking at it.</summary>
        private static void Beside(WorkRound r, List<Plant0> spots, int i, float until)
        {
            Vector3 at = spots[i].At, to = spots[i].Mid - at;
            to.y = 0f;
            Turn(r, at + (to.sqrMagnitude < 0.5f ? Vector3.right : to.normalized) * 0.7f, at, until);
        }

        // ---- the cook ----

        private float m_potAt;
        private Vector3? m_pot, m_potStand;

        private void CookSecond(VillageDef d, WorkerDef w, WorkRound r)
        {
            if (Time.time >= m_potAt || !r.Has)
            {
                if (Time.time < r.RestUntil) { Rest(w, r); return; }
                if (Time.time >= m_potAt) { m_potAt = Time.time + 30f; FindPot(d, w); }
            }
            if (m_potStand == null) { Rest(w, r); return; }
            if (r.Has && (r.At - m_potStand.Value).sqrMagnitude > 0.1f) r.Has = false; // another one
            if (!r.Has) Turn(r, m_potStand.Value, m_pot.Value, Time.time + Random.Range(60f, 100f));
            float there = Go(w, r, "", 4f);
            if (there < 0f && Time.time - r.Since > 60f) { r.RestUntil = Time.time + 60f; m_potAt = 0f; Rest(w, r); return; } // no way there
            if (Time.time < r.Until) return;
            r.RestUntil = Time.time + Random.Range(12f, 25f); // off for more wood
            Rest(w, r);
        }

        /// <summary>
        /// What there is to cook at, wherever the building's file has it: a cauldron, else a cooking station or oven, else a fire.
        /// The last building of theirs that has one, and room to stand by it.
        /// </summary>
        private void FindPot(VillageDef d, WorkerDef w)
        {
            m_pot = m_potStand = null;
            foreach (string id in Enumerable.Reverse(w.In))
            {
                BuildDef b = VillageRules.Builds(d, m_state).FindLast(x => (x.Id == id || x.Of == id) && m_state.Built.Contains(x.Id));
                if (b == null) continue;
                var found = new List<KeyValuePair<int, Vector3>>();
                foreach (ZDO z in Pieces(PartRules.Id(b.Id)))
                {
                    GameObject go = ZNetScene.instance.FindInstance(z.m_uid);
                    if (go == null) continue;
                    int rank = Utils.GetPrefabName(go).IndexOf("cauldron", System.StringComparison.OrdinalIgnoreCase) >= 0 ? 0
                        : go.GetComponentInChildren<CookingStation>() != null ? 1 : go.GetComponentInChildren<Fireplace>() is Fireplace f && f != null && Burns(go) ? 2 : -1;
                    if (rank >= 0) found.Add(new KeyValuePair<int, Vector3>(rank, go.transform.position));
                }
                Vector3 mid = PlotSpot(b, new P3());
                foreach (KeyValuePair<int, Vector3> p in found.OrderBy(p => p.Key).ThenBy(p => Utils.DistanceXZ(p.Value, mid)).Take(8))
                {
                    if (!(StandBy(p.Value, mid) is Vector3 at)) continue;
                    m_pot = p.Value;
                    m_potStand = at;
                    return;
                }
            }
        }

        /// <summary>A fire to cook on, not a torch or a brazier: it can hurt who steps in it.</summary>
        private static bool Burns(GameObject go) => go.GetComponentsInChildren<EffectArea>(true).Any(a => (a.m_type & EffectArea.Type.Burning) != 0);

        private static int s_solid;

        /// <summary>Room for someone to stand near a thing, on its own floor; the side of the building's middle first.</summary>
        private static Vector3? StandBy(Vector3 thing, Vector3 mid)
        {
            if (s_solid == 0) s_solid = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain");
            Vector3? best = null;
            float near = float.MaxValue;
            foreach (float r in new[] { 1.5f, 1.9f, 1.2f })
            {
                foreach (P3 p in VillageRules.Ring(r, 12, 0))
                {
                    Vector3 from = thing + new Vector3(p.X, 0f, p.Z);
                    if (!Physics.Raycast(from + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 3f, s_solid, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 foot = hit.point;
                    if (Vector3.Angle(hit.normal, Vector3.up) > 35f || Mathf.Abs(foot.y - thing.y) > 1.6f) continue; // (a cauldron hangs over its floor)
                    if (Physics.CheckCapsule(foot + Vector3.up * 0.55f, foot + Vector3.up * 1.6f, 0.3f, s_solid, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 eye = foot + Vector3.up * 1.2f, to = thing + Vector3.up * 0.6f - eye;
                    if (Physics.Raycast(eye, to.normalized, out RaycastHit wall, Mathf.Max(0f, to.magnitude - 0.8f), s_solid, QueryTriggerInteraction.Ignore)) continue; // on the other side of a wall
                    float off = Utils.DistanceXZ(foot, mid);
                    if (off < near) { near = off; best = foot; }
                }
                if (best != null) return best;
            }
            return best;
        }

        // ---- the fisherman ----

        private const int Ways24 = 24;
        private int m_shoreWay;
        private bool m_shoreUnknown, m_shoreAgain;
        private float m_shoreWait, m_noFishUntil;
        private readonly List<KeyValuePair<float, Vector3[]>> m_shores = new List<KeyValuePair<float, Vector3[]>>();
        private readonly List<Vector3> m_badShores = new List<Vector3>();

        /// <summary>Looks for water once, one way out each second, as soon as there's to be someone who fishes.</summary>
        private void ShoreSecond(VillageDef d)
        {
            WorkerDef w = d.Workers.Find(x => x.Kind == WorkKind.Fish);
            if (w == null || (m_state.Shore != 0 && !m_shoreAgain) || Time.time < m_shoreWait) return;
            if (m_shoreWay == 0) { m_shores.Clear(); m_shoreUnknown = false; }
            Vector3 dir = Quaternion.Euler(0f, m_shoreWay * 360f / Ways24, 0f) * Vector3.forward;
            float? Ground(float r) => World.Ground(Centre + dir * r, out float y) ? y : (float?)null;
            bool found = VillageRules.ShoreOut(6f, w.Far, World.Water, Ground, out float stand, out float deep, out bool unknown);
            m_shoreUnknown |= unknown;
            if (found)
            {
                Vector3 at = Centre + dir * stand, look = Centre + dir * deep;
                if (EffectArea.IsPointInsideArea(at, EffectArea.Type.PlayerBase, 10f) == null && m_badShores.All(b => Utils.DistanceXZ(b, at) > 6f))
                    m_shores.Add(new KeyValuePair<float, Vector3[]>(stand, new[] { at, look }));
            }
            if (++m_shoreWay < Ways24) return;
            m_shoreWay = 0;
            if (m_shores.Count > 0)
            {
                Vector3[] best = m_shores.OrderBy(s => s.Key).First().Value;
                m_state.Shore = 1;
                m_state.ShoreAt = new P3(best[0].x, 0f, best[0].z);
                m_state.ShoreLook = new P3(best[1].x, 0f, best[1].z);
                m_shoreAgain = false;
                Save();
                m_peopleAt = 0f;
                Plugin.Log.LogInfo($"{d.Name}: there's fishing {Way(best[0].x, best[0].z)} of the village");
            }
            else if (m_state.Shore == 1) // the known one can't be got to, and there's no other
            {
                m_shoreAgain = false;
                m_badShores.Clear();
                m_noFishUntil = Time.time + 600f;
            }
            else if (m_shoreUnknown) m_shoreWait = Time.time + 20f; // not all of it is loaded yet
            else
            {
                m_shoreAgain = false;
                m_state.Shore = -1;
                Save();
                Plugin.Log.LogInfo($"{d.Name}: no water within {w.Far:0} m, so nobody fishes there");
            }
        }

        private void FishSecond(VillageDef d, WorkerDef w, WorkRound r)
        {
            if (m_shoreAgain || Time.time < m_noFishUntil) { Rest(w, r); return; }
            var at = new Vector3(m_state.ShoreAt.X, 0f, m_state.ShoreAt.Z);
            if (World.Ground(at, out float y)) at.y = y;
            var look = new Vector3(m_state.ShoreLook.X, World.Water, m_state.ShoreLook.Z);
            if (!r.Has || Utils.DistanceXZ(r.At, at) > 0.1f) Turn(r, at, look, 0f);
            if (Go(w, r, "FishingRod", 25f) >= 0f) { r.Since = Time.time; return; }
            if (Time.time - r.Since < 120f) return;
            m_badShores.Add(at); // no way there: is there another?
            m_shoreAgain = true;
            Rest(w, r);
        }

        // ---- for the commands ----

        /// <summary>npcv_now work: for five minutes they work whatever the hour, the crops are ripe, and water is looked for anew.</summary>
        private string WorkNow()
        {
            if (Def.Workers.Count == 0) return "Nobody works in this kind of village.";
            m_anywayUntil = Time.time + 300f;
            m_potAt = m_noFishUntil = 0f;
            m_badShores.Clear();
            m_shoreWay = 0;
            m_shoreWait = 0f;
            m_shoreAgain = true;
            if (m_state.Shore < 0) m_state.Shore = 0;
            foreach (WorkRound r in m_rounds.Values) r.RestUntil = 0f;
            FieldState f = FieldState.Read(Zdo.GetString(K_Field, ""));
            if (f.Phase == FieldPhase.Grow) { f.At = 0; Zdo.Set(K_Field, f.Save()); }
            return "For five minutes they work, whatever the hour and the weather. What grows is ripe now, and water is looked for again (half a minute). npcv_status says where each of them is."
                + (VillagersLink.CanWork ? "" : " But nobody will be seen at it: that takes the newest build of Villagers 1.7.0.");
        }

        /// <summary>For npcv_status: each of them, whether they make something now, and where they are.</summary>
        internal IEnumerable<string> WorkWords()
        {
            foreach (WorkerDef w in Def.Workers)
            {
                bool works = VillageRules.Works(Def, State, w, World.Now);
                string what = !works ? State.Shore != 1 && w.Kind == WorkKind.Fish ? State.Shore < 0 ? "no water near enough" : "water not looked for yet" : "not here"
                    : m_rounds.TryGetValue(w.Slot, out WorkRound r) && r.On ? $"at work {Way(r.At.x, r.At.z)}{(r.ThereAt >= 0f ? "" : ", on the way")}" : "off work";
                if (w.Kind == WorkKind.Field)
                {
                    FieldState f = FieldState.Read(Zdo.GetString(K_Field, ""));
                    what += $"; field: {(f.Phase == FieldPhase.Sow ? $"{f.Done} sown" : f.Phase == FieldPhase.Reap ? $"{f.Done} reaped" : $"ripe in {(f.At - World.Now) / World.Day:0.0} days")} of {Plants(Def).Count} plants";
                }
                yield return $"  {w.Slot}: {what}" + (w.Makes.Count > 0 ? $". Adds {string.Join(", ", w.Makes.Select(g => $"{g.Count} {g.Prefab}"))} to each share" : "");
            }
        }

        // ---- the field, on every game that has the village loaded ----

        /// <summary>One plant: where it is, and what.</summary>
        private struct Plant0 { public Vector3 At, Mid; public string Crop; public float Turn; } // Mid: of its field

        private List<Plant0> m_plants = new List<Plant0>();
        private readonly List<GameObject> m_shown = new List<GameObject>();
        private readonly List<int> m_shownAs = new List<int>();
        private string m_plantsOf = "";
        private float m_fieldLook;

        /// <summary>A crop's young plant: it grows into something to pick. (A young tree isn't one.)</summary>
        internal static bool IsCrop(string prefab)
        {
            GameObject go = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefab) : null;
            Plant p = go != null ? go.GetComponent<Plant>() : null;
            return p != null && p.m_grownPrefabs != null && p.m_grownPrefabs.Length > 0 && p.m_grownPrefabs[0] != null && p.m_grownPrefabs[0].GetComponent<Pickable>() != null;
        }

        private List<Plant0> Plants(VillageDef d)
        {
            WorkerDef w = Farmer(d, State);
            if (w == null || !State.Ground) { if (m_plants.Count > 0) { m_plantsOf = ""; m_plants = new List<Plant0>(); Clear(); } return m_plants; }
            List<BuildDef> places = VillageRules.FieldPlaces(d, State, w);
            string of = $"{VillageFiles.Version}:{State.GroundY}:" + string.Join("|", places.Select(b => b.Id + ":" + b.File)) + string.Join("|", State.Land.Where(a => a.Used).Select(a => $"{a.No}:{a.X}:{a.Z}:{a.L}"));
            if (of == m_plantsOf) return m_plants;
            var all = new List<Plant0>();
            void One(Vector3 at, string crop) => all.Add(new Plant0 { At = at, Crop = crop.Length > 0 ? crop : w.Crop, Turn = (all.Count * 137) % 360 });
            void Middle(int from)
            {
                if (all.Count == from) return;
                var mid = new Vector3(all.Skip(from).Average(p => p.At.x), 0f, all.Skip(from).Average(p => p.At.z));
                for (int i = from; i < all.Count; i++) { Plant0 p = all[i]; p.Mid = mid; all[i] = p; }
            }
            foreach (BuildDef b in places)
            {
                Blueprint plan = VillageFiles.Building(b.File);
                if (plan == null) continue;
                int from = all.Count;
                foreach (FieldSpot s in d.Building(b.Of)?.HasLand == true ? FarmPlan.Of(plan, IsCrop).Beds : VillageRules.FieldSpots(plan, IsCrop))
                {
                    Vector3 at = PlotSpot(b, s.Pos);
                    at.y = b.Out ? b.Y : State.GroundY;
                    One(at, s.Crop);
                }
                Middle(from);
            }
            foreach (Area a in State.Land.Where(a => a.Used && !a.Pasture))
            {
                int from = all.Count;
                foreach (P3 p in LandRules.Rows(a))
                {
                    if (!World.Ground(LandSpot(a, p.X, p.Z), out _)) return m_plants; // the land isn't here yet: as it was until then
                    One(LandSpot(a, p.X, p.Z), a.Crop);
                }
                Middle(from);
            }
            m_plantsOf = of;
            m_plants = all;
            Clear();
            return m_plants;
        }

        private void Clear()
        {
            foreach (GameObject go in m_shown) if (go != null) Destroy(go);
            m_shown.Clear();
            m_shownAs.Clear();
        }

        /// <summary>
        /// The crops are pictures of plants, drawn by each game for itself from how far the field is. There's nothing in them to
        /// pick, trample or pull out, so a village's harvest can't be taken, and nothing of it is saved twenty times over.
        /// </summary>
        private void ShowField()
        {
            if (Time.time < m_fieldLook) return;
            m_fieldLook = Time.time + 1f;
            VillageDef d = Def;
            if (d == null || State == null || !(Farmer(d, State) is WorkerDef w)) return;
            Player p = Player.m_localPlayer;
            if (p == null || Utils.DistanceXZ(p.transform.position, Centre) > (State.Land.Count > 0 ? 120f : 90f)) { if (m_shown.Count > 0) Clear(); return; }
            List<Plant0> plants = Plants(d);
            FieldState f = FieldState.Read(Zdo.GetString(K_Field, ""));
            while (m_shown.Count < plants.Count) { m_shown.Add(null); m_shownAs.Add(0); }
            int made = 0;
            for (int i = 0; i < plants.Count; i++)
            {
                float look = f.Look(i, World.Now, Grows(w, World.Day));
                int kind = look <= 0f ? 0 : look < 3f ? 1 : 2;
                if (kind != m_shownAs[i])
                {
                    if (kind != 0 && ++made > 12) { m_fieldLook = Time.time + 0.05f; break; } // the rest in the next frames
                    if (m_shown[i] != null) Destroy(m_shown[i]);
                    m_shown[i] = kind == 0 ? null : CropLooks.Make(plants[i].Crop, kind == 2, plants[i].At, plants[i].Turn);
                    m_shownAs[i] = kind;
                }
                if (kind == 1 && m_shown[i] != null) m_shown[i].transform.localScale = Vector3.one * (0.55f + 0.45f * (look - 1f));
            }
        }
    }

    /// <summary>What crops look like, copied from the game's own once and without anything that does something.</summary>
    internal static class CropLooks
    {
        private static readonly Dictionary<string, GameObject> s_looks = new Dictionary<string, GameObject>();

        public static GameObject Make(string sapling, bool ripe, Vector3 at, float turn)
        {
            string key = sapling + (ripe ? "+" : "");
            if (!s_looks.TryGetValue(key, out GameObject look) || look == null) s_looks[key] = look = Take(sapling, ripe);
            GameObject go = Object.Instantiate(look, at, Quaternion.Euler(0f, turn, 0f));
            go.SetActive(true);
            return go;
        }

        private static GameObject Take(string sapling, bool ripe)
        {
            var look = new GameObject("npcv_crop");
            look.SetActive(false);
            Object.DontDestroyOnLoad(look);
            GameObject young = ZNetScene.instance.GetPrefab(sapling);
            Plant p = young != null ? young.GetComponent<Plant>() : null;
            GameObject src = !ripe ? young : p != null && p.m_grownPrefabs != null && p.m_grownPrefabs.Length > 0 ? p.m_grownPrefabs[0] : null;
            if (src == null) { Plugin.WarnOnce($"This game has no crop called {sapling}: the field looks bare"); return look; }
            MarkerPrefab.Copy(src.name, src, src, look.transform, Vector3.zero, Quaternion.identity);
            if (ripe) return look;
            // of a plant's four looks, the healthy young one
            foreach (Transform t in look.GetComponentsInChildren<Transform>(true))
            {
                if (p.m_healthy != null && t.name == p.m_healthy.name) t.gameObject.SetActive(true);
                else if ((p.m_unhealthy != null && t.name == p.m_unhealthy.name) || (p.m_healthyGrown != null && t.name == p.m_healthyGrown.name) || (p.m_unhealthyGrown != null && t.name == p.m_unhealthyGrown.name))
                    t.gameObject.SetActive(false);
            }
            return look;
        }
    }
}
