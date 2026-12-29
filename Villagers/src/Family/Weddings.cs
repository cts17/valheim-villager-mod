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
            if (c == null || Book.Wedding != 0L || !HourFor(c) || !FamilyLife.WeddingDue(c, Today) || Going(c)) return;
            Book.Wedding = c.A;
            Book.WeddingAt = (long)ZNet.instance.GetTimeSeconds();
            Book.WedX = at.x; Book.WedY = at.y; Book.WedZ = at.z;
            s_weddingSeen = -1f;
            s_changed = true;
            foreach (long player in Concerns(c.A)) Net.Tell(player, $"{Book.NameOf(c.A)} and {Book.NameOf(c.B)}: the wedding is about to begin", true);
        }

        /// <summary>One of them is out on a trip, or was told to go on one.</summary>
        private static bool Going(FamilyCouple c)
        {
            bool Is(long id) => ZdoOf(id) is ZDO z && (z.GetInt(Expedition.K_State, Expedition.Home) == Expedition.Away || TripOrders.Ordered(z));
            return Is(c.A) || Is(c.B);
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
            if (Going(c)) // sent off in the middle of it: another evening, and it doesn't count as one missed
            {
                Book.Wedding = 0L;
                c.Next = Today + 1;
                s_changed = true;
                return;
            }
            if (since >= 0 && since <= WaitSeconds) return;
            Book.Wedding = 0L;
            FamilyLife.WeddingMissed(Book, c, Today, Settings(), news);
            CarryOut(news);
        }
    }
}
