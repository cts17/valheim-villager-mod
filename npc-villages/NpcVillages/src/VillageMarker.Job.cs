using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>
    /// The one errand a village has: creatures that settled near it. They're set down once, each with its number saved on it;
    /// each number that dies is counted once, wherever it died.
    /// </summary>
    public sealed partial class VillageMarker
    {
        internal static readonly int K_Foe = "npcv_foe".GetStableHashCode();        // the village's id
        internal static readonly int K_FoeStage = "npcv_foestage".GetStableHashCode();
        internal static readonly int K_FoeNumber = "npcv_foenumber".GetStableHashCode(); // from 1
        private float m_jobAt;
        private int m_noneLeft;

        /// <summary>Where they are, from the village: "70 m NW".</summary>
        internal string JobWay => State != null && State.FoesOut ? Ways.Say(new P3(State.FoesX - Centre.x, 0f, State.FoesZ - Centre.z)) : "";

        private void JobSecond(VillageDef d)
        {
            if (m_state.Job != JobState.Taken || Time.time < m_jobAt || !m_settled) return;
            m_jobAt = Time.time + 5f;
            if (!m_state.FoesOut) SetFoesDown(d);
            else LookForFoes(d);
        }

        private void SetFoesDown(VillageDef d)
        {
            List<string> who = VillageRules.FoeList(VillageRules.Next(d, m_state));
            if (!FoeSpot(d, out Vector3 at)) { m_jobAt = Time.time + 10f; return; } // nowhere yet: water or land that isn't loaded all round
            m_state.FoesOut = true;
            m_state.FoesX = at.x;
            m_state.FoesZ = at.z;
            foreach (int i in m_state.Foes.ToList())
            {
                GameObject prefab = i < who.Count ? ZNetScene.instance.GetPrefab(who[i]) : null;
                if (prefab == null || prefab.GetComponent<Character>() == null)
                {
                    Plugin.WarnOnce($"{d.Kind}.village: this game has no creature called {(i < who.Count ? who[i] : "?")}; it's left out of the errand");
                    m_state.Foes.Remove(i);
                    continue;
                }
                Vector2 off = Random.insideUnitCircle * 5f;
                Vector3 spot = at + new Vector3(off.x, 0f, off.y);
                if (World.Ground(spot, out float y)) spot.y = y + 0.3f;
                GameObject go = Instantiate(prefab, spot, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                ZNetView v = go.GetComponent<ZNetView>();
                if (v == null || !v.IsValid()) { m_state.Foes.Remove(i); continue; }
                v.GetZDO().Set(K_Foe, Id);
                v.GetZDO().Set(K_FoeStage, m_state.Mark);
                v.GetZDO().Set(K_FoeNumber, i + 1);
                BaseAI ai = go.GetComponent<BaseAI>();
                if (ai != null) ai.SetPatrolPoint(); // they stay round there
            }
            if (m_state.Foes.Count == 0) VillageRules.FoesAreGone(d, m_state, World.Now, World.Day);
            Save(); // in the same frame as they were made: a saved world has both or neither
        }

        private bool FoeSpot(VillageDef d, out Vector3 at)
        {
            at = Centre;
            foreach (float r in new[] { 45f, 35f, 60f })
                foreach (P3 p in VillageRules.Ring(d.Radius + r, 12, PartRules.Id(Id) + m_state.Mark * 77))
                {
                    at = Centre + new Vector3(p.X, 0f, p.Z);
                    if (!World.Ground(at, out float y) || y < World.Water + 0.5f || !World.Whole(at, 8f)) continue;
                    at.y = y;
                    if (Player.GetClosestPlayer(at, 25f) != null || Covers(at)) continue;
                    if (EffectArea.IsPointInsideArea(at, EffectArea.Type.PlayerBase, 10f) != null) continue; // someone's home
                    return true;
                }
            return false;
        }

        /// <summary>
        /// When nobody told us (they died where this village wasn't loaded, or fell off the world): with a player at the place, all
        /// of it loaded and none of them left, it's done.
        /// </summary>
        private void LookForFoes(VillageDef d)
        {
            var spot = new Vector3(m_state.FoesX, Centre.y, m_state.FoesZ);
            bool there = Player.GetAllPlayers().Any(p => p != null && Utils.DistanceXZ(p.transform.position, spot) < 40f);
            if (!there || !World.Whole(spot, 60f)) { m_noneLeft = 0; return; }
            bool any = World.Around(spot, 200f).Any(z => z.GetString(K_Foe, "") == Id && z.GetInt(K_FoeStage, -1) == m_state.Mark);
            m_noneLeft = any ? 0 : m_noneLeft + 1;
            if (m_noneLeft < 3 || !VillageRules.FoesAreGone(d, m_state, World.Now, World.Day)) return;
            m_noneLeft = 0;
            Save();
            Messages.News(Centre, $"{d.Name} is safe from them");
            Thank(d, 0L, 1);
        }

        internal int SendFoesAway()
        {
            List<ZDO> foes = World.Around(Centre, 250f).Where(z => z.GetString(K_Foe, "") == Id).ToList();
            foreach (ZDO z in foes) World.Destroy(z);
            return foes.Count;
        }
    }
}
