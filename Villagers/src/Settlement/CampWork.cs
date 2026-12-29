using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// What a worker out at a work camp is seen doing when a player comes by: miners swing at the camp's deposits,
    /// woodcutters at its trees, gatherers kneel at its plants, hunters look over the ground its game was seen on, and
    /// guards along with them keep watch. For looks only. The trip's load is worked out when it ends (Expedition.Return),
    /// so nothing here hits, picks or uses up anything: a real swing would have given the ore twice.
    /// Runs on the game that runs the villager.
    /// </summary>
    internal class CampWork
    {
        private readonly Villager V;
        private Vector3 m_pos;        // the source picked, as the camp noted it
        private Component m_source;   // it, when it's something that stands there (not game)
        private Collider m_col;
        private bool m_have, m_shaft; // m_shaft: at the camp's own shaft, where no rock stands
        private float m_pickAt, m_giveUpAt, m_until, m_nextAt, m_strikeAt = -1f;
        private Vector3 m_last;       // the source before this one: not the same twice running

        public CampWork(Villager v) { V = v; }

        /// <summary>Near the source they're working, which may lie a good way from the camp.</summary>
        public bool Near(Vector3 at) => m_have && Geo.FlatDist(at, m_pos) <= 25f;

        public void Tick(float dt, string left)
        {
            ZDO z = V.Zdo;
            int kind = z.GetInt(Expedition.K_Kind, Expedition.KindOre);
            Vector3 camp = z.GetVec3(Expedition.K_Camp, V.transform.position);
            if (z.GetBool(Expedition.K_Escort, false)) { Watch(camp, left, dt); return; }
            if (z.GetBool(Expedition.K_CryptTrip, false)) { Rest($"sorting the crypt's iron at the camp; {left}"); return; }

            if (!m_have || (!Open(kind) && !m_shaft && !m_source) || Time.time > m_until)
            {
                m_strikeAt = -1f;
                if (Time.time < m_pickAt) { Rest($"working the camp; {left}"); return; }
                m_pickAt = Time.time + 5f;
                if (!Pick(camp, kind, z.GetInt(Expedition.K_Tier, 0))) { Rest($"working the camp; {left}"); return; }
            }

            // a real rock or tree is worked at its side, not its middle
            Vector3 feet = V.transform.position;
            Vector3 at = m_col ? m_col.ClosestPointOnBounds(feet) : m_pos;
            float reach = kind == Expedition.KindOre || kind == Expedition.KindWood ? 1.8f : 1.3f;
            if (!V.MoveTo(at, reach, dt))
            {
                m_strikeAt = -1f;
                V.SetStatus($"{Doing(kind)}; {left}");
                if (Time.time > m_giveUpAt) { m_have = false; m_pickAt = 0f; V.StopMoving(); } // no way there: another one
                return;
            }
            m_giveUpAt = Time.time + 25f;
            V.StopMoving();
            V.SetStatus($"{Doing(kind)}; {left}");
            Vector3 to = at - V.transform.position;
            to.y = 0f;
            if (kind == Expedition.KindFish) { to = at - camp; to.y = 0f; } // out over the water
            if (to.sqrMagnitude > 0.01f) V.Face(to);

            if (kind == Expedition.KindOre || kind == Expedition.KindWood) Swing(kind, m_col ? m_col.ClosestPointOnBounds(feet + Vector3.up * 1.1f) : at + Vector3.up);
            else if (kind == Expedition.KindFish)
            {
                if (Time.time < m_nextAt || !V.PackReady) return;
                m_nextAt = Time.time + 5f;
                V.EquipTool(it => ItemUtil.PrefabName(it) == "FishingRod" ? 1f : 0f);
            }
            else if (Time.time >= m_nextAt)
            {
                m_nextAt = Time.time + Random.Range(5f, 8f); // a held emote lets go by itself after 3.5 s
                Emotes.Play(V, "kneel|comehere");
            }
        }

        /// <summary>Called when the villager is no longer away, so the next trip starts over.</summary>
        public void Reset() { m_have = m_shaft = false; m_source = null; m_col = null; m_strikeAt = -1f; m_pickAt = 0f; }

        /// <summary>Game and fish have no thing standing there to work on, only a place.</summary>
        private static bool Open(int kind) => kind == Expedition.KindGame || kind == Expedition.KindFish;

        private static string Doing(int kind) =>
            kind == Expedition.KindWood ? "felling timber at the camp" : kind == Expedition.KindGather ? "gathering at the camp"
            : kind == Expedition.KindGame ? "tracking game at the camp" : kind == Expedition.KindFish ? "fishing at the camp" : "mining at the camp";

        private void Rest(string status)
        {
            V.StopMoving();
            V.SetStatus(status);
        }

        /// <summary>A guard along on the trip: stands off from the fire, looking outward, another way every so often.</summary>
        private void Watch(Vector3 camp, string left, float dt)
        {
            if (Time.time >= m_nextAt || !m_have)
            {
                m_have = true;
                m_nextAt = Time.time + Random.Range(20f, 35f);
                Vector2 r = Random.insideUnitCircle.normalized * 5f;
                m_pos = camp + new Vector3(r.x, 0f, r.y);
                m_giveUpAt = Time.time + 10f;
            }
            V.SetStatus($"keeping watch at the camp; {left}");
            if (Time.time < m_giveUpAt && !V.MoveTo(m_pos, 1f, dt)) return;
            m_giveUpAt = 0f; // there, or near enough
            V.StopMoving();
            Vector3 away = V.transform.position - camp;
            away.y = 0f;
            if (away.sqrMagnitude > 0.01f) V.Face(away);
        }

        /// <summary>One of the camp's nearest few sources of this kind that still stands and nobody else is at.</summary>
        private bool Pick(Vector3 camp, int kind, int tier)
        {
            m_have = m_shaft = false;
            m_source = null;
            m_col = null;
            WorkCamp here = null;
            foreach (Collider c in Physics.OverlapSphere(camp, 3f, ~0, QueryTriggerInteraction.Collide))
                if ((here = c.GetComponentInParent<WorkCamp>()) != null) break;
            ZNetView nv = here != null ? here.GetComponent<ZNetView>() : null;
            if (nv == null || !nv.IsValid()) return false;

            List<Expedition.Vein> near = Expedition.ParseVeins(nv.GetZDO().GetString(Expedition.K_Veins, ""))
                .Where(x => x.Kind == kind && !x.Seam && (kind != Expedition.KindWood || !x.Renews) && (x.Tier <= tier || kind == Expedition.KindGame) && (x.Pos - m_last).sqrMagnitude > 1f)
                .OrderBy(x => (x.Pos - camp).sqrMagnitude).Take(8).OrderBy(x => Random.value).ToList();
            foreach (Expedition.Vein vein in near)
            {
                if (Villager.Instances.Any(o => o != null && o != V && o.m_campWork != null && o.m_campWork.m_have
                                                && (o.m_campWork.m_pos - vein.Pos).sqrMagnitude < 1f)) continue;
                if (Expedition.Sinks(vein.Prefab)) continue; // out in the lava: they stay by the camp
                if (!Open(kind) && !Find(vein)) continue;
                m_pos = vein.Pos;
                m_last = vein.Pos;
                m_have = true;
                m_until = Time.time + Random.Range(45f, 80f);
                m_giveUpAt = Time.time + 25f + Geo.FlatDist(V.transform.position, vein.Pos) * 0.7f;
                m_nextAt = 0f;
                return true;
            }
            if (kind == Expedition.KindOre && m_last == Vector3.zero && Expedition.ParseVeins(nv.GetZDO().GetString(Expedition.K_Veins, "")).Exists(x => x.Seam))
            {
                m_pos = CampLooks.Face(here.transform);
                m_have = m_shaft = true;
                m_until = Time.time + Random.Range(45f, 80f);
                m_giveUpAt = Time.time + 25f;
                m_nextAt = 0f;
                return true;
            }
            m_last = Vector3.zero; // with a single source, back to it next time
            return false;
        }

        /// <summary>The thing itself, standing where the camp noted it.</summary>
        private bool Find(Expedition.Vein vein)
        {
            foreach (Collider c in Physics.OverlapSphere(vein.Pos, 4f, ~0, QueryTriggerInteraction.Collide))
            {
                ZNetView nv = c.GetComponentInParent<ZNetView>();
                if (nv == null || !nv.IsValid() || !CampRocks.Same(vein.Prefab, nv.GetZDO().GetPrefab())) continue;
                if ((nv.transform.position - vein.Pos).sqrMagnitude > 1f) continue;
                m_source = nv;
                m_col = c;
                return true;
            }
            return false;
        }

        /// <summary>The tool's swing, as an animation alone, and the source's own hit effect when it lands.</summary>
        private void Swing(int kind, Vector3 at)
        {
            if (m_strikeAt > 0f && Time.time >= m_strikeAt)
            {
                m_strikeAt = -1f;
                HitEffect()?.Create(at, Quaternion.identity);
            }
            if (Time.time < m_nextAt || V.m_humanoid.InAttack()) return;
            m_nextAt = Time.time + Random.Range(2.2f, 3.2f);
            bool wood = kind == Expedition.KindWood;
            if (!V.PackReady || !V.EquipTool(it => Score(it, wood))) return; // no tool (it broke, say): stands by it
            Attack a = V.m_humanoid.GetCurrentWeapon()?.m_shared.m_attack;
            string anim = a != null ? a.m_attackAnimation : "";
            if (string.IsNullOrEmpty(anim) || V.m_humanoid.m_zanim == null) return;
            // the game numbers the swings of a combo, and of a tool with more than one swing
            if (a.m_attackChainLevels > 1 || a.m_attackRandomAnimations >= 2) anim += "0";
            V.m_humanoid.m_zanim.SetTrigger(anim);
            m_strikeAt = Time.time + 0.6f;
        }

        private static float Score(ItemDrop.ItemData it, bool wood)
        {
            float d = wood ? it.m_shared.m_damages.m_chop : it.m_shared.m_damages.m_pickaxe;
            return d > 0f ? d + 100f * it.m_shared.m_toolTier : 0f;
        }

        private EffectList HitEffect()
        {
            if (!m_source) return null;
            if (m_source.GetComponent<MineRock5>() is MineRock5 m5 && m5) return m5.m_hitEffect;
            if (m_source.GetComponent<MineRock>() is MineRock m && m) return m.m_hitEffect;
            if (m_source.GetComponent<TreeBase>() is TreeBase t && t) return t.m_hitEffect;
            if (m_source.GetComponent<Destructible>() is Destructible d && d) return d.m_hitEffect;
            return null;
        }
    }
}
