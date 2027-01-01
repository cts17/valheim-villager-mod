using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Doing = Villagers.ShopRules.Doing;

namespace Villagers
{
    /// <summary>
    /// A trader between customers, instead of standing in one spot all day: they straighten what's on show, take stock at the
    /// chests, sit down to the accounts, then wait at the stall a while. For show only: nothing is moved. It all happens in
    /// the Market, so the shop stays open. When someone comes up to them they stop (Approach), then go back to the stall.
    /// </summary>
    internal partial class TraderJob
    {
        private Doing m_doing = Doing.Wait;
        private float m_doingSince, m_doingUntil, m_actAt;
        private Chair m_desk;     // where they do the accounts

        /// <summary>True while they are at something away from the stall.</summary>
        private bool ShopLife(Vector3 stall, float dt)
        {
            if (!VillagerConfig.IdleLife.Value || !V.IsRunHere || !Players.AnyWithin(V.transform.position, Seen)) { BackToStall(20f); return false; }
            // a customer: from here on they wait at the stall again (or go on sitting)
            if (V.m_social.StoppedUntil > m_doingSince)
            {
                if (m_doing != Doing.Accounts) BackToStall(0f);
                m_doingSince = Time.time;
                m_doingUntil = Mathf.Max(m_doingUntil, Time.time + Random.Range(20f, 35f));
            }
            if (Time.time >= m_doingUntil || (m_doing != Doing.Wait && m_doing != Doing.Accounts && m_round.Count == 0)) Choose(stall);
            switch (m_doing)
            {
                case Doing.Tidy: RoundTick(dt, "tidying the shop", false); return true;
                case Doing.Stock: RoundTick(dt, "taking stock", true); return true;
                case Doing.Accounts: return Accounts(dt);
                default: return false;
            }
        }

        private void BackToStall(float seconds)
        {
            if (m_doing == Doing.Wait && Time.time < m_doingUntil) return;
            LeaveDesk();
            m_doing = Doing.Wait;
            m_doingSince = Time.time;
            m_doingUntil = Time.time + seconds;
            DropRound();
        }

        private void LeaveDesk()
        {
            if (m_desk != null && V.m_pose.On == m_desk && m_desk != Seats.SeatOf(V)) V.m_pose.Release(true);
            m_desk = null;
        }

        private void Choose(Vector3 stall)
        {
            LeaveDesk();
            DropRound();
            var goods = new List<Component>();
            var chests = new List<Component>();
            var chairs = new List<Chair>();
            RoleSign market = Here.SignOf(RoleSign.Role.Market);
            foreach (Piece p in market != null ? market.PiecesInside() : Here.Pieces)
            {
                // without a Market only what's right by the stall, or they'd be too far off to trade
                if (!p || Vector3.Distance(p.transform.position, stall) > (market != null ? 15f : 8f)) continue;
                if (!Mover.SameFloor(p.transform.position, stall) || Furniture.Skipped(V, p)) continue;
                if (p.TryGetComponent(out Chair chair))
                {
                    if (!Pose.Taken(chair, V) && (Seats.OwnerOf(chair) == null || Seats.OwnerOf(chair) == V)) chairs.Add(chair);
                }
                else if (p.TryGetComponent(out Container c)) { if (ChestUtil.IsChest(c)) chests.Add(p); }
                else if (OnShow(p)) goods.Add(p);
            }
            Chair own = Seats.SeatOf(V);
            m_doing = ShopRules.Next(m_doing, goods.Count + chests.Count > 0, chests.Count > 0, chairs.Count > 0, Talks.Rng);
            m_doingSince = Time.time;
            m_doingUntil = Time.time + 90f; // a round ends when it's done
            m_hands = 0;
            switch (m_doing)
            {
                case Doing.Tidy: Pick(goods.Count > 0 ? goods : chests, Random.Range(2, 5)); break;
                case Doing.Stock: Pick(chests, Random.Range(2, 4)); break;
                case Doing.Accounts:
                    m_desk = own != null && chairs.Contains(own) ? own : chairs.OrderBy(c => (c.transform.position - stall).sqrMagnitude).First();
                    m_doingUntil = Time.time + Random.Range(45f, 80f);
                    break;
                default: m_doingUntil = Time.time + Random.Range(25f, 50f); break;
            }
        }

        /// <summary>Stands with things on them, tables and shelves.</summary>
        private static bool OnShow(Piece p)
        {
            if (p.GetComponent<ItemStand>() != null || p.GetComponent<ArmorStand>() != null) return true;
            string n = p.gameObject.name.ToLowerInvariant();
            return n.Contains("table") || n.Contains("shelf") || n.Contains("barrel") || n.Contains("crate") || n.Contains("coinpile");
        }

        private bool Accounts(float dt)
        {
            if (!m_desk || Pose.Taken(m_desk, V)) { m_doingUntil = 0f; return true; }
            V.SetStatus("doing the accounts");
            if (V.m_pose.On != m_desk)
            {
                if (V.m_pose.Active) V.m_pose.Release(true);
                FurnitureWalk.Step step = V.m_furnWalk.Reach(V, m_desk, 1.4f, dt);
                if (step == FurnitureWalk.Step.Walking) return true;
                if (step == FurnitureWalk.Step.Blocked) { Furniture.Skip(V, m_desk); m_doingUntil = 0f; return true; }
            }
            V.StopMoving();
            if (!V.m_pose.HoldChair(m_desk)) { Furniture.Skip(V, m_desk); m_doingUntil = 0f; return true; }
            return true;
        }

        /// <summary>At the stall with nobody there: looks about, and shifts a little now and then.</summary>
        private void WaitAbout(Vector3 front)
        {
            if (Time.time < m_actAt || !VillagerConfig.IdleLife.Value || V.m_social.Held) return;
            m_actAt = Time.time + Random.Range(8f, 16f);
            V.TurnTo(V.transform.position + Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * front);
            if (Random.value < 0.5f) Social.Gesture(V, EmoteRules.Fidget(Social.Facts(V), Talks.Rng));
        }

        public override void Leave()
        {
            LeaveDesk();
            m_doing = Doing.Wait;
            m_doingUntil = 0f;
            DropRound();
            base.Leave();
        }

        protected override bool RoundIsWork => true;
        protected override string[] CountLines => Counting;

        private static readonly string[] Counting =
        {
            "Twenty-one, twenty-two... or was it thirty-two?",
            "We're low on these.",
            "Somebody's been at my shelves.",
            "All here. Good.",
            "Who buys this much resin?",
        };
    }
}
