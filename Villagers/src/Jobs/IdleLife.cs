using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What a worker does when its job has nothing to do, so it doesn't look stuck. After IdleStartSeconds of
    /// nothing, it stays near where its job left it (IdleRadius) and, in turn: tidies up (picks up wood, stone, ore, berries
    /// and meat lying in the settlement and puts them in a chest), sits on a free chair or bench, or wanders about, sometimes
    /// over to a chest or station to look at it. It says why it's idle over its head when it starts, and again at most every
    /// IdleSpeechSeconds. All of it stops the moment the job has work again.
    /// Idea from Offline Companions Reborn's idle controller (MIT, Maddhattr); our own code.
    /// </summary>
    internal abstract partial class VillagerJob
    {
        private enum IdleAct { None, Pause, Tidy, Sit, Wander }

        private IdleAct m_act;
        private float m_actUntil;
        private bool m_haveAnchor;
        private Vector3 m_anchor;
        private Vector3 m_walkTo;
        private Vector3 m_lookAt;
        private Chair m_chair;
        private float m_nextTidy;
        private static readonly Dictionary<int, KeyValuePair<float, string>> s_said = new Dictionary<int, KeyValuePair<float, string>>();

        internal static void ResetIdle() => s_said.Clear();

        /// <summary>
        /// Nothing to do: now and then a look round the shop (HandWork). Once idle for IdleStartSeconds, to the Tavern to sit (IdleTavern), else the idle life near the job.
        /// </summary>
        private void Rest(float dt, string reason)
        {
            if (ShopRound(dt, reason)) return;
            if (VillagerConfig.IdleTavern.Value && V.IdleSince >= 0f && Time.time - V.IdleSince >= VillagerConfig.IdleStartSeconds.Value
                && TavernTick(dt, reason)) return;
            IdleLife(dt, reason);
        }

        private Vector3? m_tavernAt;
        private float m_tavernPick;

        /// <summary>Walks to the Tavern and sits on a free chair there (or stands by its sign). False when there's no Tavern.</summary>
        private bool TavernTick(float dt, string reason)
        {
            if (m_chair != null && (!m_chair || Pose.Taken(m_chair, V))) { ReleaseChair(); m_tavernAt = null; }
            if (!m_tavernAt.HasValue || (m_chair == null && Time.time >= m_tavernPick))
            {
                m_tavernPick = Time.time + 10f; // looked again now and then: a chair may have come free
                Vector3? spot = Routine.TavernSpot(V, out _, out Chair seat);
                if (!spot.HasValue) { m_tavernAt = null; return false; }
                if (seat != m_chair) ReleaseChair();
                m_chair = seat;
                m_tavernAt = spot;
                m_act = IdleAct.None;
            }
            string status = reason + " (resting in the Tavern)";
            if (m_chair != null)
            {
                if (V.m_pose.On != m_chair)
                {
                    FurnitureWalk.Step step = V.m_furnWalk.Reach(V, m_chair, 1.4f, dt);
                    if (step == FurnitureWalk.Step.Blocked) { Furniture.Skip(V, m_chair); m_chair = null; m_tavernAt = null; return true; }
                    if (step == FurnitureWalk.Step.Walking) { V.SetStatus(reason + " (going to the Tavern)"); return true; }
                }
                V.StopMoving();
                if (!V.m_pose.HoldChair(m_chair)) { m_chair = null; m_tavernAt = null; return true; }
                V.SetStatus(status);
                return true;
            }
            if (Vector3.Distance(V.transform.position, m_tavernAt.Value) > 3f)
            {
                V.SetStatus(reason + " (going to the Tavern)");
                V.MoveTo(m_tavernAt.Value, 2.5f, dt);
                return true;
            }
            V.StopMoving();
            V.SetStatus(status);
            return true;
        }

        /// <summary>Called from Rest every frame there's nothing to do (no Tavern, or IdleTavern off).</summary>
        private void IdleLife(float dt, string reason)
        {
            if (!VillagerConfig.IdleLife.Value || V.IdleSince < 0f || Time.time - V.IdleSince < VillagerConfig.IdleStartSeconds.Value)
            {
                V.IdleNearHome(dt);
                return;
            }
            float radius = VillagerConfig.IdleRadius.Value;
            if (!m_haveAnchor)
            {
                // Near where the job left it, so it's right there when work comes up again; home if that's outside the settlement.
                // Left up on a roof: home, so it doesn't idle about up there.
                m_anchor = Vector3.Distance(V.transform.position, V.Center) <= V.Radius && !Floors.OnRoof(V.transform.position) ? V.transform.position : V.Center;
                m_haveAnchor = true;
                m_act = IdleAct.None;
            }
            SayWhy(reason);

            if (m_act != IdleAct.Tidy && Vector3.Distance(V.transform.position, m_anchor) > radius + 6f)
            {
                ReleaseChair();
                V.MoveTo(m_anchor, 3f, dt);
                return;
            }

            switch (m_act)
            {
                case IdleAct.None:
                    NextIdle();
                    break;
                case IdleAct.Pause:
                    V.StopMoving();
                    if (m_lookAt != Vector3.zero) V.m_ai.LookAt(m_lookAt);
                    if (Time.time >= m_actUntil) m_act = IdleAct.None;
                    break;
                case IdleAct.Tidy:
                    V.SetStatus(reason + " (tidying up)");
                    if (!TidyTick(dt) || Time.time >= m_actUntil) { m_act = IdleAct.None; m_nextTidy = Time.time + 30f; }
                    break;
                case IdleAct.Sit:
                    SitTick(dt, reason);
                    break;
                case IdleAct.Wander:
                    WanderTick(dt);
                    break;
            }
        }

        /// <summary>Work again (or the job is left): stand up and forget the idle spot.</summary>
        private void StopIdleLife()
        {
            if (!RoundIsWork) DropRound();
            m_tavernAt = null;
            if (!m_haveAnchor && m_chair == null) return;
            ReleaseChair();
            m_act = IdleAct.None;
            m_haveAnchor = false;
        }

        private void ReleaseChair()
        {
            if (m_chair != null && V.m_pose.On == m_chair) V.m_pose.Release(true);
            m_chair = null;
        }

        private void NextIdle()
        {
            if (VillagerConfig.IdleChores.Value && Time.time >= m_nextTidy)
            {
                m_nextTidy = Time.time + 20f;
                if (HasTidying()) { m_act = IdleAct.Tidy; m_actUntil = Time.time + 90f; return; }
            }
            var pick = new List<IdleAct>();
            if (VillagerConfig.IdleWander.Value) { pick.Add(IdleAct.Wander); pick.Add(IdleAct.Wander); }
            if (VillagerConfig.IdleSit.Value) pick.Add(IdleAct.Sit);
            if (pick.Count == 0) { Pause(5f, 10f); return; }
            IdleAct a = pick[Random.Range(0, pick.Count)];
            bool started = a == IdleAct.Sit ? StartSit() : StartWander();
            if (!started) Pause(3f, 6f);
        }

        private void Pause(float min, float max)
        {
            m_act = IdleAct.Pause;
            m_actUntil = Time.time + Random.Range(min, max);
            Vector2 r = Random.insideUnitCircle.normalized * 4f;
            m_lookAt = V.transform.position + new Vector3(r.x, 1.4f, r.y);
        }

        // ---------- chores: tidying up ----------

        private static bool Tidy(string prefab) => !Junked(prefab) && (VillagerConfig.WoodSet.Contains(prefab) || VillagerConfig.MineSet.Contains(prefab)
            || VillagerConfig.GatherSet.Contains(prefab) || VillagerConfig.HuntSet.Contains(prefab));

        private bool HasTidying()
        {
            if (V.PackNearlyFull()) return false;
            ItemDrop d = Scan.Nearest<ItemDrop>(m_anchor, VillagerConfig.IdleChoreRadius.Value * Traits.SightFactor(V), V.transform.position,
                (ItemDrop x) => ItemUtil.Loose(x) && !IsIgnored(x) && !KeeperJob.IsFeed(x) && Tidy(ItemUtil.PrefabName(x)) && !Full(ItemUtil.PrefabName(x)), out _);
            return d != null;
        }

        private bool TidyTick(float dt)
        {
            bool Mine(ItemDrop.ItemData it) => Tidy(ItemUtil.PrefabName(it));
            if (HandleStore(dt, Mine, false)) return true;
            if (HandlePickup(dt, n => Tidy(n) && !Full(n))) return true;
            return HandleStore(dt, Mine, true);
        }

        // ---------- sitting ----------

        private bool StartSit()
        {
            float radius = VillagerConfig.IdleRadius.Value;
            m_chair = Here.PiecesWith<Chair>()
                .Where(c => c && Vector3.Distance(c.transform.position, m_anchor) <= radius && !Pose.Taken(c, V)
                    && Seats.OwnerOf(c) == null && c.GetComponentInParent<Ship>() == null && Mover.SameFloor(c.transform.position, m_anchor)
                    && !Furniture.Skipped(V, c))
                .OrderBy(c => Vector3.Distance(c.transform.position, V.transform.position))
                .FirstOrDefault();
            if (m_chair == null) return false;
            m_act = IdleAct.Sit;
            m_actUntil = Time.time + 15f + Random.Range(20f, 40f); // the first 15 s are for getting there
            return true;
        }

        private void SitTick(float dt, string reason)
        {
            if (m_chair == null || !m_chair || Time.time >= m_actUntil || Pose.Taken(m_chair, V)) { ReleaseChair(); m_act = IdleAct.None; return; }
            if (V.m_pose.On != m_chair)
            {
                FurnitureWalk.Step step = V.m_furnWalk.Reach(V, m_chair, 1.4f, dt);
                if (step == FurnitureWalk.Step.Blocked) { Furniture.Skip(V, m_chair); m_chair = null; m_act = IdleAct.None; return; }
                if (step == FurnitureWalk.Step.Walking) return;
            }
            V.StopMoving();
            if (!V.m_pose.HoldChair(m_chair)) { m_chair = null; m_act = IdleAct.None; return; }
            V.SetStatus(reason + " (sitting)");
        }

        // ---------- wandering ----------

        private bool StartWander()
        {
            float radius = VillagerConfig.IdleRadius.Value;
            Vector3 me = V.transform.position;
            if (Random.value < 0.4f)
            {
                // Over to a chest or station to look at it.
                List<Component> near = Here.Chests().Cast<Component>().Concat(Here.PiecesWith<CraftingStation>().Cast<Component>())
                    .Where(c => c && Vector3.Distance(c.transform.position, m_anchor) <= radius && Mover.SameFloor(c.transform.position, m_anchor)).ToList();
                if (near.Count > 0)
                {
                    Component c = near[Random.Range(0, near.Count)];
                    Vector3 d = me - c.transform.position;
                    d.y = 0f;
                    m_walkTo = c.transform.position + (d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward) * 1.8f;
                    m_lookAt = c.transform.position + Vector3.up * 0.8f;
                    m_act = IdleAct.Wander;
                    m_actUntil = Time.time + 20f;
                    return true;
                }
            }
            for (int i = 0; i < 8; i++)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                Vector3 p = m_anchor + new Vector3(r.x, 0f, r.y);
                if (!Floors.Down(p, 1.8f, 3f, out RaycastHit hit)) continue; // from below the ceiling, never a roof
                if (!Mover.SameFloor(hit.point, m_anchor)) continue;
                if (hit.normal.y < 0.7f || Mathf.Abs(hit.point.y - m_anchor.y) > 2f || Vector3.Distance(hit.point, me) < 2f) continue;
                if (FireZones.Inside(hit.point, out _)) continue;
                if (ZoneSystem.instance != null && hit.point.y < ZoneSystem.instance.m_waterLevel - 0.3f) continue;
                m_walkTo = hit.point;
                Vector3 d = hit.point - me;
                d.y = 0f;
                m_lookAt = hit.point + d.normalized * 3f + Vector3.up * 1.4f;
                m_act = IdleAct.Wander;
                m_actUntil = Time.time + 20f;
                return true;
            }
            return false;
        }

        private void WanderTick(float dt)
        {
            if (Time.time >= m_actUntil) { Pause(2f, 4f); return; }
            Vector3 d = m_walkTo - V.transform.position;
            if (new Vector2(d.x, d.z).magnitude > 1.2f)
            {
                V.MoveTo(m_walkTo, 1f, dt);
                return;
            }
            Pause(4f, 9f); // looks at what it walked over to (m_lookAt is kept)
        }

        // ---------- saying why ----------

        private void SayWhy(string reason)
        {
            if (!VillagerConfig.IdleSpeech.Value || string.IsNullOrEmpty(reason)) return;
            int id = V.GetInstanceID();
            float every = VillagerConfig.IdleSpeechSeconds.Value;
            if (s_said.TryGetValue(id, out var last))
            {
                float since = Time.time - last.Key;
                bool newReason = last.Value != reason;
                if (since < every && !(newReason && since > Mathf.Min(60f, every))) return;
            }
            if (!Speech.MayChat(V.transform.position) || Talks.Talking(V)) return; // not over a talk or right after one; in a moment
            s_said[id] = new KeyValuePair<float, string>(Time.time, reason);
            Speech.Say(V, Short(reason)); // a few words over their head; the full reason is on their hover
        }

        /// <summary>The reason cut to its first words ("needs Fishing Bait in their pack or a chest" becomes "Needs Fishing Bait").</summary>
        private static string Short(string reason)
        {
            string s = reason.Trim();
            foreach (string cut in new[] { " in their ", " in a ", " (", ";", ": ", ". ", " or a ", " near " })
            {
                int i = s.IndexOf(cut, System.StringComparison.Ordinal);
                if (i > 6) s = s.Substring(0, i);
            }
            return s.Length > 0 ? char.ToUpper(s[0]) + s.Substring(1) : s;
        }
    }
}
