using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    // part of Families: the wedding going on, on the server, and where it is for everyone.
    internal static partial class Families
    {
        internal const int WaitSeconds = 240, PartySeconds = 75; // for the couple to get there; and after the vows
        private const float VowSeconds = 14f;

        private static float s_weddingSeen = -1f; // since when both were there

        internal static Vector3 WeddingPlace => new Vector3(Book.WedX, Book.WedY, Book.WedZ);

        private static void StartWedding(FamilyCouple c, Vector3 at)
        {
            if (Book.Wedding != 0L || !Evening || !FamilyLife.WeddingDue(c, Today)) return;
            Book.Wedding = c.A;
            Book.WeddingAt = (long)ZNet.instance.GetTimeSeconds();
            Book.WedX = at.x; Book.WedY = at.y; Book.WedZ = at.z;
            s_weddingSeen = -1f;
            s_changed = true;
            foreach (long player in Concerns(c.A)) Net.Tell(player, $"{Book.NameOf(c.A)} and {Book.NameOf(c.B)}: the wedding is about to begin", true);
        }

        private static bool Stands(long id, Vector3 at)
        {
            FamilyPerson p = Book.Find(id);
            if (p == null) return false;
            if (p.Player) return Players.TryFind(id, out Vector3 you) && Vector3.Distance(you, at) <= 9f;
            return ZdoOf(id) is ZDO z && Vector3.Distance(z.GetPosition(), at) <= 6f;
        }

        /// <summary>Each second: once both stand there a while, they're married. If they don't come, another evening.</summary>
        private static void WeddingLook()
        {
            if (Book.Wedding == 0L) return;
            FamilyCouple c = Book.CoupleOf(Book.Wedding);
            long now = (long)ZNet.instance.GetTimeSeconds(), since = now - Book.WeddingAt;
            if (c == null || (c.Stage != FamilyCouple.Step.Betrothed && c.Stage != FamilyCouple.Step.Married)) { Book.Wedding = 0L; s_changed = true; return; }
            if (c.Stage == FamilyCouple.Step.Married)
            {
                if (since >= 0 && since <= PartySeconds) return;
                Book.Wedding = 0L; // the party's over
                s_changed = true;
                return;
            }
            Vector3 at = WeddingPlace;
            var news = new FamilyNews();
            if (Stands(c.A, at) && Stands(c.B, at))
            {
                if (s_weddingSeen < 0f) s_weddingSeen = Time.time;
                if (Time.time - s_weddingSeen < VowSeconds) return;
                FamilyLife.Wed(Book, c, Today, Settings(), news, false);
                Book.WeddingAt = now;
                s_weddingSeen = -1f;
                CarryOut(news);
                return;
            }
            s_weddingSeen = -1f;
            if (since >= 0 && since <= WaitSeconds) return;
            Book.Wedding = 0L;
            FamilyLife.WeddingMissed(Book, c, Today, Settings(), news);
            CarryOut(news);
        }
    }

    /// <summary>Where a wedding is held, and who stands where: the Religious site with the Priest, else the Tavern, else the stone.</summary>
    internal static class Weddings
    {
        /// <summary>On the game that runs one of the couple, with the settlement loaded.</summary>
        internal static Vector3 Place(Villager v)
        {
            RoleSign site = Faith.SiteSign(v.Center, v.Radius);
            if (site != null) return Faith.Focal(site, out _);
            if (Routine.TavernSpot(v, out _) is Vector3 tavern) return tavern;
            SettlementBanner b = SettlementBanner.FindAtHome(v.HomePos);
            return b != null ? b.transform.position : v.HomePos;
        }

        /// <summary>Which way the couple stands from there, the same on every game that has the place loaded.</summary>
        internal static Vector3 Forward(Vector3 at)
        {
            RoleSign site = RoleSign.Owning(at);
            if (site != null && site.CurrentRole == RoleSign.Role.ReligiousSite && Vector3.Distance(Faith.Focal(site, out Vector3 fwd), at) < 1f) return fwd;
            return Vector3.forward;
        }
    }

    /// <summary>
    /// At a wedding: the couple before the focal point, the Priest between, whoever has the evening off round them. First the
    /// Priest's words and the vows, then cheers and dancing. On each villager's own game; the server says when they're married.
    /// </summary>
    internal class WeddingLayer : BrainLayer
    {
        public WeddingLayer(Villager v) : base(v) { }
        public override string Name => "wedding";
        public override bool Throttled => true;

        private float m_since = -1f, m_next;
        private int m_said;
        private bool m_cheered;

        private bool Couple(out FamilyCouple c)
        {
            c = Families.Book.CoupleOf(Families.Book.Wedding);
            return c != null && c.Has(Bonds.Id(V));
        }

        public override bool Wants()
        {
            if (!Families.Ready || Families.Book.Wedding == 0L || V.CurrentMode != Villager.Mode.Work || !V.HasHome || V.IsDown || V.InCombat) return false;
            FamilyPerson a = Families.Book.Find(Families.Book.Wedding);
            if (a == null || a.Home != Families.HomeKey(V.HomePos) || Expedition.IsAway(V) || RaidAlarm.On(V.Center, V.Radius)) return false;
            if (Couple(out _)) return true;
            return !V.Guarding && !V.KitBusy && (V.Phase == Routine.Phase.Evening || V.Holds(Villager.JobType.Priest)) && Vector3.Distance(V.transform.position, Families.WeddingPlace) < 200f;
        }

        public override void Leave()
        {
            V.StopMoving();
            Emotes.Stop(V);
            m_since = -1f;
            m_said = 0;
            m_cheered = false;
        }

        public override bool Tick(float dt)
        {
            Vector3 at = Families.WeddingPlace, fwd = Weddings.Forward(at), side = Vector3.Cross(Vector3.up, fwd);
            bool one = Couple(out FamilyCouple c), priest = !one && V.Holds(Villager.JobType.Priest) && PriestJob.IsLeader(V);
            if (c == null) return false;
            uint n = V.Zdo.m_uid.ID;
            Vector3 middle = at + fwd * 2.8f;
            Vector3 spot = one ? middle + side * (c.A == Bonds.Id(V) ? -0.8f : 0.8f)
                : priest ? at + fwd * 1.3f
                : middle + Quaternion.Euler(0f, (n % 9) * 22f - 88f, 0f) * fwd * (2.8f + (n % 3) * 1.1f);
            bool wed = c.Stage == FamilyCouple.Step.Married;
            V.SetStatus(one ? "at their own wedding" : "at a wedding");
            if (V.m_pose.Active) V.m_pose.Release(true);
            if (!Faith.At(V, spot) && Vector3.Distance(V.transform.position, at) > (one ? 4.5f : 7f) || (!wed && !Faith.At(V, spot) && V.m_mover.Walking))
            {
                V.MoveTo(spot, 0.9f, dt);
                return false;
            }
            V.StopMoving();
            V.TurnTo(one && Partner(c) is Vector3 them ? them : priest ? middle : middle - fwd * 0.5f);
            if (wed) Party(one, c);
            else Vows(one, priest, c, at);
            return false;
        }

        private Vector3? Partner(FamilyCouple c)
        {
            long other = c.Other(Bonds.Id(V));
            if (Bonds.Find(other) is Villager o) return o.transform.position;
            return Players.TryFind(other, out Vector3 you) ? you : (Vector3?)null;
        }

        private static bool There(long id, Vector3 at)
        {
            if (Bonds.Find(id) is Villager v) return Vector3.Distance(v.transform.position, at) < 6f;
            return Players.TryFind(id, out Vector3 you) && Vector3.Distance(you, at) < 9f;
        }

        private void Vows(bool one, bool priest, FamilyCouple c, Vector3 at)
        {
            if (!There(c.A, at) || !There(c.B, at)) { m_since = -1f; m_said = 0; return; }
            if (m_since < 0f) m_since = Time.time;
            float t = Time.time - m_since;
            if (priest && m_said == 0)
            {
                m_said = 1;
                RoleSign site = RoleSign.Owning(at);
                Speech.Say(V, FamilyLines.Pick(site != null && site.Style == Faith.Style.Church ? FamilyLines.PriestChurch : FamilyLines.PriestNordic, (int)(Bonds.Id(V) & 0xffff)));
            }
            // one after the other, and never the same words
            bool first = c.A == Bonds.Id(V);
            if (!one || m_said > 0 || t < (first ? 4f : 8.5f)) return;
            m_said = 1;
            Speech.Say(V, string.Format(FamilyLines.Pick(FamilyLines.Vow, (int)((c.A ^ c.B) & 0xffff) + (first ? 0 : 1)), Families.Book.NameOf(c.Other(Bonds.Id(V)))));
        }

        private void Party(bool one, FamilyCouple c)
        {
            if (!m_cheered)
            {
                m_cheered = true;
                m_next = Time.time + Random.Range(5f, 9f);
                Emotes.Play(V, one ? "blowkiss|cheer" : "cheer");
                if (!one)
                {
                    Mood.Add(V, "wedding", $"{Families.Book.NameOf(c.A)} and {Families.Book.NameOf(c.B)}'s wedding", 6f, 2f);
                    if (Random.value < 0.4f) Speech.Chat(V, FamilyLines.Pick(FamilyLines.Guests, Random.Range(0, 1000)));
                }
                return;
            }
            if (Time.time < m_next) return;
            m_next = Time.time + Random.Range(14f, 22f);
            Emotes.Play(V, "dance|cheer", 12f);
        }
    }
}
