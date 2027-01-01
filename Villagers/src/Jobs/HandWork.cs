using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Going round the shop, for show: from one thing to the next, a few movements of the hands at each, nothing moved.
    /// Traders do it between customers (ShopLife). Crafters and cooks do it now and then when they've run out of work: their
    /// station first, then a chest or two, then off to rest.
    /// </summary>
    internal abstract partial class VillagerJob
    {
        protected const float Seen = 40f; // with nobody this close there's no show

        protected readonly List<Component> m_round = new List<Component>(); // what they still go past this time
        protected int m_hands;    // things to do at the one they're at
        private float m_handsAt;

        /// <summary>True for a trader: going round the shop is how they work, not how they rest.</summary>
        protected virtual bool RoundIsWork => false;

        /// <summary>What they may say while counting, or null.</summary>
        protected virtual string[] CountLines => null;

        protected void Pick(List<Component> from, int n)
        {
            while (n-- > 0 && from.Count > 0)
            {
                int i = Random.Range(0, from.Count);
                m_round.Add(from[i]);
                from.RemoveAt(i);
            }
        }

        /// <summary>One step of the round (m_round isn't empty). Counting: they count instead of using their hands.
        /// At a crafting station they work it.</summary>
        protected void RoundTick(float dt, string status, bool counting)
        {
            Component at = m_round[0];
            if (!at) { NextOnRound(); return; }
            var station = at as CraftingStation;
            V.SetStatus(status);
            if (m_hands == 0)
            {
                if (V.m_pose.Active) V.m_pose.Release(true);
                FurnitureWalk.Step step = V.m_furnWalk.Reach(V, at, station ? 2f : 1.6f, dt);
                if (step == FurnitureWalk.Step.Blocked) { Furniture.Skip(V, at); NextOnRound(); return; }
                if (step == FurnitureWalk.Step.Walking) return;
                m_hands = counting || station ? 2 : Random.Range(2, 5);
                m_handsAt = Time.time + 0.6f; // turned round to it first
            }
            V.StopMoving();
            V.TurnTo(at.transform.position);
            if (Time.time < m_handsAt)
            {
                if (station && m_hands == 1) V.WorkAt(station);
                return;
            }
            if (--m_hands <= 0) { NextOnRound(); return; }
            if (station)
            {
                V.WorkAt(station);
                m_handsAt = Time.time + Random.Range(5f, 8f);
            }
            else if (counting)
            {
                Social.Gesture(V, "count", true);
                string[] lines = CountLines;
                if (lines != null && Random.value < 0.2f) Speech.Chat(V, lines[Random.Range(0, lines.Length)]);
                m_handsAt = Time.time + Random.Range(5f, 8f);
            }
            else
            {
                V.HandMove();
                m_handsAt = Time.time + Random.Range(1.8f, 3f);
            }
        }

        private void NextOnRound()
        {
            m_hands = 0;
            m_round.RemoveAt(0);
            V.HandsOff();
        }

        protected void DropRound()
        {
            if (m_round.Count == 0) return;
            m_round.Clear();
            m_hands = 0;
            V.HandsOff();
        }

        // ---------- out of work ----------

        /// <summary>The stations of this job's shop that they look over when out of work. None: this job doesn't.</summary>
        protected virtual IEnumerable<CraftingStation> ShopStations() => null;

        private const float ShopAfter = 3f; // seconds without work, before they go and rest
        private float m_shopNext, m_shopUntil;

        /// <summary>Out of work: once in a while a look round the shop first. True while at it.</summary>
        private bool ShopRound(float dt, string reason)
        {
            if (m_round.Count == 0)
            {
                // not from the Tavern: only before they go there
                if (!VillagerConfig.IdleLife.Value || Time.time < m_shopNext || m_tavernAt.HasValue
                    || V.IdleSince < 0f || Time.time - V.IdleSince < ShopAfter || !Sorts) return false;
                m_shopNext = Time.time + 20f;
                if (!Players.AnyWithin(V.transform.position, Seen) || !StartShopRound()) return false;
                m_shopNext = Time.time + Random.Range(240f, 420f);
                m_shopUntil = Time.time + 60f;
                ReleaseChair();
                m_act = IdleAct.None;
            }
            if (Time.time > m_shopUntil || !Sorts) { DropRound(); return false; }
            V.IdleRun = false; // or the next look is seconds away
            RoundTick(dt, reason + " (looking over the shop)", false);
            return m_round.Count > 0;
        }

        private bool StartShopRound()
        {
            IEnumerable<CraftingStation> stations = ShopStations();
            if (stations == null) return false;
            Vector3 me = V.transform.position;
            CraftingStation st = stations.Where(s => s && !s.m_upgrader && Free(s) && !Furniture.Skipped(V, s) && Vector3.Distance(s.transform.position, me) < 30f)
                .OrderBy(s => (s.transform.position - me).sqrMagnitude).FirstOrDefault();
            if (!st) return false;
            m_round.Add(st);
            Vector3 at = st.transform.position;
            Pick(Here.Chests().Where(c => c && Vector3.Distance(c.transform.position, at) < 8f && Mover.SameFloor(c.transform.position, at)
                && !Furniture.Skipped(V, c)).Cast<Component>().ToList(), Random.Range(1, 3));
            return true;
        }

        // ---------- at a station ----------

        private CraftingStation m_workedAt;
        private float m_workedFrom, m_workedLast;

        /// <summary>Works at a station they've reached for some seconds. True once that's done.</summary>
        protected bool Worked(CraftingStation st, float seconds)
        {
            if (m_workedAt != st || Time.time - m_workedLast > 3f) { m_workedAt = st; m_workedFrom = Time.time; }
            m_workedLast = Time.time;
            V.StopMoving();
            V.m_ai.LookAt(st.transform.position);
            if (Time.time - m_workedFrom < seconds) { V.WorkAt(st); return false; }
            m_workedAt = null;
            V.HandsOff();
            return true;
        }
    }
}
