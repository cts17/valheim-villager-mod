using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>
    /// How a village's buildings go up. Every piece it sets down is an ordinary game piece with a mark saved on it: which village,
    /// which building, which version of it, and its number in the building. So after a reload or a crash halfway the pieces that
    /// stand are counted and only the missing ones are added. Nothing is counted before the whole place is loaded here.
    /// </summary>
    public sealed partial class VillageMarker
    {
        internal static readonly int K_Of = "npcv_of".GetStableHashCode();         // the village, as a number (PartRules.Id)
        internal static readonly int K_Building = "npcv_building".GetStableHashCode(); // the building's name, as a number
        internal static readonly int K_Version = "npcv_version".GetStableHashCode();   // Blueprint.Hash
        internal static readonly int K_Part = "npcv_part".GetStableHashCode();         // its number, from 1

        private static readonly int K_News = "npcv_news".GetStableHashCode();

        /// <summary>A building that's going up now.</summary>
        private sealed class Work
        {
            public BuildDef Def;
            public Blueprint Plan;
            public Queue<int> Left;
            public int Waited;
        }

        private readonly SettleWatch m_settle = new SettleWatch(3.0);
        private Work m_job;
        private float m_buildAt;
        private readonly Dictionary<string, string> m_blocked = new Dictionary<string, string>(); // building, and why it waits
        private readonly HashSet<string> m_noFile = new HashSet<string>(); // left out until its file is there

        /// <summary>For everyone's window: what's going up, or what keeps it from going up.</summary>
        internal string News => Valid ? Zdo.GetString(K_News, "") : "";

        private void TellNews()
        {
            string news = m_job != null ? $"They're building: {Words(m_job.Def.Id)}" + (m_job.Waited > 100 ? " (someone stands in the way)" : "")
                : m_blocked.Count > 0 ? m_blocked.First().Value
                : NoPlot(Def) is string no && no.Length > 0 ? no : m_nowhere.Contains("") ? "There's no good ground left near the farm for more fields" : "";
            if (news != News) Zdo.Set(K_News, news);
        }

        internal static string Words(string id) => id.Split('.')[0].Replace('_', ' ');
        /// <summary>"a house", "an inn"</summary>
        internal static string A(string id) => ("aeiou".IndexOf(char.ToLowerInvariant(id[0])) >= 0 ? "an " : "a ") + Words(id);

        /// <summary>Everything the village needs now stands (or can't be built).</summary>
        private bool AllStands(VillageDef d) => m_job == null && VillageRules.Builds(d, m_state).All(b => m_state.Built.Contains(b.Id) || m_noFile.Contains(b.Id) || m_blocked.ContainsKey(b.Id));

        private bool Settled(VillageDef d) => m_settled = m_settle.Look(World.Whole(Centre, d.Radius + 12f), 0, Time.time);
        private bool m_settled; // looked at every second: everything of the village is here, and has been for a while

        private void BuildSecond(VillageDef d)
        {
            if (m_job != null || Time.time < m_buildAt || !m_state.Ground || !m_settled) return;
            m_buildAt = Time.time + 5f;
            if (m_filesSeen != VillageFiles.Version) { m_filesSeen = VillageFiles.Version; m_noFile.Clear(); m_blocked.Clear(); }
            if (!m_checked) { m_checked = true; ClearLeft(); LookOver(d); }
            foreach (BuildDef b in VillageRules.Builds(d, m_state))
            {
                if (m_state.Built.Contains(b.Id)) continue;
                Blueprint plan = VillageFiles.Building(b.File);
                if (plan == null) { m_noFile.Add(b.Id); continue; }
                if (!Here(b, plan.Reach)) continue; // outside, and not loaded now
                if (Begin(b, plan)) { if (m_job == null) m_buildAt = Time.time + 2f; return; } // one at a time, in the order of the file
            }
            foreach (string id in VillageRules.Mends(d, m_state))
                if (!m_state.Mended.Contains(id) && m_state.Built.Contains(id) && Mend(id)) { m_state.Mended.Add(id); Save(); }
        }

        private int m_filesSeen;
        private bool m_checked;

        /// <summary>
        /// Once, when this game starts running the village: is all of what's called finished really there? The word that a building
        /// is finished can reach the server just before its last pieces do, and a crash right then would leave holes for good.
        /// Not when buildings can break: then a hole may be a raid's doing.
        /// </summary>
        private void LookOver(VillageDef d)
        {
            if (ModConfig.Breakable.Value) return;
            foreach (BuildDef b in VillageRules.Builds(d, m_state).Where(b => m_state.Built.Contains(b.Id)).ToList())
            {
                Blueprint plan = VillageFiles.Building(b.File);
                if (plan == null || !Here(b, plan.Reach)) continue;
                List<ZDO> stands = Pieces(PartRules.Id(b.Id));
                if (stands.Any(z => z.GetInt(K_Version, 0) != plan.Hash)) continue; // from an earlier file: it stays as it is
                var there = new HashSet<int>(stands.Select(z => z.GetInt(K_Part, 0) - 1));
                int holes = PartRules.Missing(plan.Parts.Count, there).Count(i => Prefab(plan.Parts[i].Prefab, b.File) != null);
                if (holes == 0) continue;
                Plugin.Log.LogInfo($"{d.Name}: {holes} pieces of the {b.Id} are missing; they're put back");
                m_state.Built.Remove(b.Id);
                Save();
            }
        }

        /// <summary>The village's own pieces of one building (or of all of them, with 0), wherever they are in the area.</summary>
        internal List<ZDO> Pieces(int building)
        {
            int of = PartRules.Id(Id);
            return World.Around(Centre, Mathf.Max(Radius + 40f, m_state != null && (m_state.Out.Count > 0 || m_state.LandNo > 0) ? LandFar + 12f : 0f)).Where(z => z.GetInt(K_Of, 0) == of && (building == 0 || z.GetInt(K_Building, 0) == building)).ToList();
        }

        /// <summary>Which pieces of a building stand (their numbers from 0). Null when some of an earlier file had to go first: count again next time.</summary>
        private HashSet<int> Count(BuildDef b, Blueprint plan)
        {
            List<ZDO> stands = Pieces(PartRules.Id(b.Id));
            // its file was changed while it was going up: what stands of the old one goes first
            List<ZDO> old = stands.Where(z => z.GetInt(K_Version, 0) != plan.Hash).ToList();
            stands.RemoveAll(z => z.GetInt(K_Version, 0) != plan.Hash);
            LeaveChests(old);
            old = old.Take(MostAtOnce).ToList(); // (the rest next time: a big one all in one frame would be felt)
            foreach (ZDO z in old) World.Destroy(z);
            if (old.Count > 0) return null;
            foreach (int i in PartRules.Doubles(stands.Select(z => z.GetInt(K_Part, 0)).ToList())) if (!HoldsThings(stands[i])) World.Destroy(stands[i]);
            return new HashSet<int>(stands.Select(z => z.GetInt(K_Part, 0) - 1));
        }

        private bool Begin(BuildDef b, Blueprint plan)
        {
            HashSet<int> stands = Count(b, plan);
            if (stands == null) return true;
            List<int> left = PartRules.Missing(plan.Parts.Count, stands).Where(i => Prefab(plan.Parts[i].Prefab, b.File) != null).ToList();
            if (stands.Count == 0 && left.Count > 0)
            {
                bool added = m_state.Added.Exists(a => a.Id == b.Id); // one of its own: it clears the ground for those itself
                string why = InTheWay(b, plan, !added);
                if (why != null)
                {
                    if (!m_blocked.ContainsKey(b.Id)) Plugin.Log.LogInfo($"{Def.Name}: {b.Id} can't be built yet: {why}");
                    m_blocked[b.Id] = $"No room for the {Words(b.Id)}: {why}";
                    return false; // the next one may have room
                }
                if (added) ClearSpot(b, plan);
                Dress(b, plan);
            }
            m_blocked.Remove(b.Id);
            if (!m_state.Begun.TryGetValue(b.Id, out int hash) || hash != plan.Hash) { m_state.Begun[b.Id] = plan.Hash; Save(); }
            m_job = new Work { Def = b, Plan = plan, Left = new Queue<int>(left) };
            return true;
        }

        private float PlotTurn(BuildDef b) => transform.eulerAngles.y + b.Turn;

        private Vector3 PlotSpot(BuildDef b, P3 part)
        {
            Vector3 v = Spot(b.X, b.Z, -b.Sink);
            if (b.Out) v.y = b.Y - b.Sink;
            Vector3 p = Quaternion.Euler(0f, PlotTurn(b), 0f) * new Vector3(part.X, part.Y, part.Z);
            return v + p;
        }

        private static GameObject Prefab(string name, string file)
        {
            GameObject go = ZNetScene.instance.GetPrefab(name);
            if (go != null && IsCrop(name)) return null; // it says where something grows (WorkRules.FieldSpots); a real one could be picked by anyone
            if (go != null && go.GetComponent<ZNetView>() != null && go.GetComponent<Piece>() != null) return go;
            Plugin.WarnOnce(go == null ? $"{file}.blueprint: this game has no {name}; it's left out" : $"{file}.blueprint: {name} isn't a building piece; it's left out");
            return null;
        }

        /// <summary>How many pieces go up in one frame: one limit for all villages in this game together.</summary>
        internal static readonly FrameBudget Budget = new FrameBudget();
        private static bool MayPlace => Budget.Take(Time.frameCount, ModConfig.PiecesPerFrame.Value);

        private readonly Queue<Action> m_dabs = new Queue<Action>(); // of the brush, one a frame

        /// <summary>
        /// The ground a building comes on: level where it's outside, and bare so no grass grows through its floors. A big one is
        /// painted only where something of it stands. What grows in its own beds gets hoed ground. On a shore the sea bed is left alone.
        /// </summary>
        private void Dress(BuildDef b, Blueprint plan)
        {
            Vector3 mid = PlotSpot(b, new P3());
            FarmPlan f = FarmPlan.Of(plan, IsCrop);
            if (b.Out && f.Wet.Count == 0) Ground.Under(mid, b.Y, plan.Reach + 1f);
            foreach (P3 p in b.Out ? f.Dry : new List<P3>()) { Vector3 v = PlotSpot(b, p); m_dabs.Enqueue(() => Ground.Flat(v, b.Y, 2.2f)); }
            if (b.Around || b.Ground.Length > 0 || plan.Reach < 6f) { Ground.Paint(mid, plan.Reach, b.Ground); return; }
            foreach (P3 p in (f.Wet.Count > 0 ? f.Dry : f.Low).GroupBy(p => Mathf.FloorToInt(p.X / 2f) * 1000 + Mathf.FloorToInt(p.Z / 2f)).Select(g => g.First())) { Vector3 v = PlotSpot(b, p); m_dabs.Enqueue(() => Ground.Brush(v, 1.7f, TerrainModifier.PaintType.Dirt)); }
            foreach (FieldSpot s in f.Beds) { Vector3 v = PlotSpot(b, s.Pos); m_dabs.Enqueue(() => Ground.Brush(v, 1f, TerrainModifier.PaintType.Cultivate)); }
        }

        /// <summary>A few pieces each frame, from the ground up.</summary>
        private void BuildFrame(VillageDef d)
        {
            if (m_dabs.Count > 0) m_dabs.Dequeue()();
            if (m_job == null) { SiteFrame(); return; }
            Work w = m_job;
            while (w.Left.Count > 0 && MayPlace)
            {
                int i = w.Left.Dequeue();
                BlueprintPart part = w.Plan.Parts[i];
                Vector3 at = PlotSpot(w.Def, part.Pos);
                // nobody gets walled in: a piece waits for whoever stands in its place (and for good if they never leave)
                if (Player.GetClosestPlayer(at, 1.3f) != null) { w.Left.Enqueue(i); w.Waited++; break; }
                Place(w.Def, part, w.Def.Id, w.Plan.Hash, i, at);
            }
            if (w.Left.Count > 0) return;
            m_job = null;
            m_state.Built.Add(w.Def.Id);
            m_state.Begun.Remove(w.Def.Id);
            Save();
            Plugin.Log.LogInfo($"{d.Name}: {w.Def.Id} stands ({w.Plan.Parts.Count} pieces)");
            m_buildAt = 0f;
        }

        /// <summary>Sets one piece down, marked as number i of that version of that building. Null when the game doesn't have it.</summary>
        private GameObject Place(BuildDef b, BlueprintPart part, string building, int version, int i, Vector3 at)
        {
            GameObject prefab = Prefab(part.Prefab, b.File);
            if (prefab == null) return null;
            Quaternion rot = Quaternion.Euler(0f, PlotTurn(b), 0f) * new Quaternion(part.Rot.X, part.Rot.Y, part.Rot.Z, part.Rot.W);
            GameObject go = Instantiate(prefab, at, rot);
            ZNetView v = go.GetComponent<ZNetView>();
            if (v == null || !v.IsValid()) { Destroy(go); return null; }
            ZDO z = v.GetZDO();
            Mark(z, building, version, i);
            if (Math.Abs(part.Scale.X - 1f) + Math.Abs(part.Scale.Y - 1f) + Math.Abs(part.Scale.Z - 1f) > 0.01f) v.SetLocalScale(new Vector3(part.Scale.X, part.Scale.Y, part.Scale.Z));
            WearNTear wear = go.GetComponent<WearNTear>();
            if (wear != null && b.Worn) z.Set(ZDOVars.s_health, wear.m_health * 0.5f);
            foreach (Fireplace f in go.GetComponentsInChildren<Fireplace>(true)) Burn(f);
            return go;
        }

        private void Mark(ZDO z, string building, int version, int i)
        {
            z.Set(K_Of, PartRules.Id(Id));
            z.Set(K_Building, PartRules.Id(building));
            z.Set(K_Version, version);
            z.Set(K_Part, i + 1);
        }

        /// <summary>One of a village's own pieces.</summary>
        internal static bool Ours(ZNetView v) => v != null && v.IsValid() && v.GetZDO().GetInt(K_Of, 0) != 0;

        /// <summary>The village a piece belongs to. Null for anything else, and for what's left of a village that was taken away.</summary>
        internal static VillageMarker OwnerOf(ZNetView v)
        {
            if (!Ours(v)) return null;
            int of = v.GetZDO().GetInt(K_Of, 0);
            return All.Find(m => m && m.Valid && PartRules.Id(m.Id) == of);
        }

        /// <summary>A village's fires and torches burn on their own.</summary>
        internal static void Burn(Fireplace f)
        {
            ZNetView v = f.m_nview != null ? f.m_nview : f.GetComponentInParent<ZNetView>();
            if (!Ours(v)) return;
            f.m_infiniteFuel = true;
            if (v.IsOwner() && v.GetZDO().GetFloat(ZDOVars.s_fuel, 0f) < 1f) v.GetZDO().Set(ZDOVars.s_fuel, Mathf.Max(1f, f.m_maxFuel));
        }

        /// <summary>A chest or rack of the village someone has put something in: never destroyed by us.</summary>
        internal static bool HoldsThings(ZDO z)
        {
            GameObject go = ZNetScene.instance.FindInstance(z.m_uid);
            if (go == null) return !string.IsNullOrEmpty(z.GetString(ZDOVars.s_items, "")); // not made here: better too careful
            Container c = go.GetComponentInChildren<Container>(true);
            return c != null && c.GetInventory() != null && c.GetInventory().NrOfItems() > 0;
        }

        /// <summary>Half worn until now: back to whole. False while some of it isn't here yet.</summary>
        private bool Mend(string id)
        {
            foreach (ZDO z in Pieces(PartRules.Id(id)))
            {
                GameObject go = ZNetScene.instance.FindInstance(z.m_uid);
                if (go == null) return false;
                WearNTear w = go.GetComponent<WearNTear>();
                if (w != null && w.GetHealthPercentage() < 1f) w.Repair();
            }
            return true;
        }

        private static readonly Collider[] s_hits = new Collider[64];

        /// <summary>What stands where a building should come, in words; null when there's room. Only things that stay: what players built, and (nature) trees and rocks.</summary>
        private string InTheWay(BuildDef b, Blueprint plan, bool nature)
        {
            int of = PartRules.Id(Id);
            foreach (BlueprintPart part in plan.Parts)
            {
                if (part.Pos.Y > 6f) break; // from the ground up: higher than that nothing's in the way that isn't lower too
                int n = Physics.OverlapSphereNonAlloc(PlotSpot(b, part.Pos) + Vector3.up * 0.4f, 0.7f, s_hits);
                for (int i = 0; i < n; i++)
                {
                    ZNetView v = s_hits[i].GetComponentInParent<ZNetView>();
                    if (v == null || !v.IsValid() || v.GetZDO().GetInt(K_Of, 0) == of || v.gameObject == gameObject) continue;
                    if (v.GetComponent<Piece>() != null) return "something a player built stands there";
                    if (!nature) continue;
                    if (v.GetComponent<TreeBase>() != null || v.GetComponent<TreeLog>() != null) return "a tree stands there";
                    if (v.GetComponent<MineRock>() != null || v.GetComponent<MineRock5>() != null || v.GetComponent<Destructible>() != null) return "a rock or a bush is in the way";
                }
            }
            return null;
        }

        /// <summary>Takes down one building (or all, with ""), so it's built again from its file. Chests with things in them stay.</summary>
        internal int TakeDown(string id)
        {
            int n = 0;
            m_job = null;
            m_site = null; // counted afresh, once what's taken down here is really gone
            m_siteAt = Time.time + 2f;
            m_lay = null;
            m_fenced.Clear();
            m_landAt = Time.time + 2f;
            foreach (BuildDef b in VillageRules.AllBuilds(Def, m_state).Where(b => id.Length == 0 || b.Id == id).ToList()) VillageRules.Renew(Def, m_state, b.Id);
            foreach (ZDO z in Pieces(id.Length == 0 ? 0 : PartRules.Id(id)))
            {
                if (HoldsThings(z)) continue;
                World.Destroy(z);
                n++;
            }
            if (id.Length == 0) { m_state.Built.Clear(); m_state.Begun.Clear(); m_state.Mended.Clear(); }
            else { m_state.Built.Remove(id); m_state.Begun.Remove(id); m_state.Mended.Remove(id); }
            Save();
            m_buildAt = Time.time + 2f;
            return n;
        }
    }
}
