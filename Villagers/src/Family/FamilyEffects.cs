using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    // part of Families: what a marriage changes in the rest of the mod. Asked by every game, from the book it has. With families
    // off each of these gives the answer that changes nothing.
    internal static partial class Families
    {
        internal static FamilyCouple CoupleOf(Villager v) => Ready && v != null && v.IsValid ? Book.CoupleOf(v.Zdo.GetLong(TombReclaim.K_Uid, 0L)) : null;

        internal static FamilyPerson PersonOf(Villager v) => Ready && v != null && v.IsValid ? Book.Find(v.Zdo.GetLong(TombReclaim.K_Uid, 0L)) : null;

        internal static bool Wed(FamilyCouple c) => c != null && c.Stage == FamilyCouple.Step.Married;

        /// <summary>The villager they're married to, loaded here and at work in the same settlement. Null for a player's spouse.</summary>
        internal static Villager SpouseHere(Villager v)
        {
            FamilyCouple c = CoupleOf(v);
            if (!Wed(c)) return null;
            Villager o = Bonds.Find(c.Other(Bonds.Id(v)));
            return o != null && !o.IsChild && o.HasHome && v.HasHome && o.CurrentMode == Villager.Mode.Work && Vector3.Distance(o.HomePos, v.HomePos) < 3f ? o : null;
        }

        /// <summary>One line for the happiness list: a good marriage, or one spent apart.</summary>
        internal static KeyValuePair<string, float>? Happiness(Villager v)
        {
            FamilyCouple c = CoupleOf(v);
            if (!Wed(c)) return null;
            FamilyPerson o = Book.Find(c.Other(Bonds.Id(v)));
            if (o == null || o.State != FamilyPerson.Life.Here) return null; // grief is a mood of its own
            if (o.Player) return new KeyValuePair<string, float>($"married to {o.Name}", VillagerConfig.MarriedHappiness.Value);
            if (c.Quarrel >= 0) return null;
            Villager s = SpouseHere(v);
            FamilyPerson me = Book.Find(Bonds.Id(v));
            bool together = s != null ? KeepsHouse(v, s) : me != null && me.Home == o.Home;
            return together ? new KeyValuePair<string, float>($"married to {o.Name}", VillagerConfig.MarriedHappiness.Value)
                : new KeyValuePair<string, float>($"lives apart from {o.Name}", -VillagerConfig.ApartUnhappiness.Value);
        }

        private static bool KeepsHouse(Villager a, Villager b)
        {
            int x = a.Zdo.GetInt(FamilyHome.K_House, 0), y = b.Zdo.GetInt(FamilyHome.K_House, 0);
            return x != 0 && x == y;
        }

        /// <summary>Beside the one they love, at the Tavern: under 0 is better, as in Bonds.SeatScore.</summary>
        internal static float SeatScore(Villager v, Vector3 chair)
        {
            FamilyCouple c = CoupleOf(v);
            if (c == null || c.Quarrel >= 0) return 0f;
            Villager o = Bonds.Find(c.Other(Bonds.Id(v)));
            if (o == null) return 0f;
            float d = Vector3.Distance(o.transform.position, chair);
            return d < 3f ? (d - 3f) * 3f : 0f;
        }

        /// <summary>Married, or promised to each other: they come to each other's help in a fight as friends do.</summary>
        internal static bool Love(Villager a, Villager b)
        {
            FamilyCouple c = CoupleOf(a);
            return c != null && b != null && b.IsValid && c.Has(b.Zdo.GetLong(TombReclaim.K_Uid, 0L));
        }

        /// <summary>More damage to whatever just hurt their husband or wife.</summary>
        internal static float DefendFactor(Villager v, Character target)
        {
            if (!Wed(CoupleOf(v)) || target == null || !Traits.Hurt(target, out Villager victim) || victim == v || !Love(v, victim)) return 1f;
            return 1f + Mathf.Clamp(VillagerConfig.SpouseDefence.Value, 0, 100) / 100f;
        }

        /// <summary>Happily married workers learn a little faster.</summary>
        internal static float LearnFactor(Villager v)
        {
            FamilyCouple c = CoupleOf(v);
            return Wed(c) && c.Low == 0 && c.Quarrel < 0 ? 1f + Mathf.Clamp(VillagerConfig.MarriedLearning.Value, 0, 100) / 100f : 1f;
        }

        /// <summary>Married to the player they work for: they ask for no wage.</summary>
        internal static bool NoWage(Villager v)
        {
            FamilyCouple c = CoupleOf(v);
            return Wed(c) && c.B == v.OwnerId && Book.Find(c.B)?.Player == true;
        }

        // ---------- trips, visits and the Religious site ----------

        /// <summary>A married couple who've quarrelled or are unhappy together: the Priest goes to see them.</summary>
        internal static bool AtOdds(Villager a, Villager b) => CoupleOf(a) is FamilyCouple c && c.Has(Bonds.Id(b)) && FamilyLife.AtOdds(Book, c);

        /// <summary>Happiness of a wedding's guests, before the site adds to it.</summary>
        internal const float GuestJoy = 6f;

        /// <summary>What a wedding at this site gives on top, by how well it's kept: as much as a gathering there gets.</summary>
        internal static float SiteJoy(RoleSign site) => Mathf.Clamp(VillagerConfig.SiteGradeCheer.Value * (int)Faith.GradeOf(site), 0f, 24f);

        /// <summary>
        /// Why this villager stays home from trips now, in a word or two, or "": their wedding is this evening, or they look after
        /// the children while the other parent is out. For the windows trips are sent from.
        /// </summary>
        internal static string StaysHome(Villager v)
        {
            FamilyCouple c = CoupleOf(v);
            if (c == null) return "";
            bool yours = Book.Find(c.B)?.Player == true;
            if (FamilyLife.WeddingDue(c, Today) && (!yours || c.Fails <= 0)) return "marries this evening";
            if (yours || !VillagerConfig.OneParentStays.Value || !HasYoung(c)) return "";
            long other = c.Other(Bonds.Id(v));
            return Book.Find(other)?.Out >= 0 || (Bonds.Find(other) is Villager o && (Expedition.IsAway(o) || TripOrders.Has(o))) ? "stays with the children" : "";
        }

        private static bool HasYoung(FamilyCouple c)
        {
            foreach (FamilyPerson p in Book.People.Values) if (p.UnderAge && (p.Mother == c.A || p.Father == c.A) && (p.Mother == c.B || p.Father == c.B)) return true;
            return false;
        }

        /// <summary>The parents of children under age: one of them stays home, so the two aren't sent together.</summary>
        internal static bool NotBoth(Villager a, Villager b)
        {
            FamilyCouple c = CoupleOf(a);
            return c != null && b != a && c.Has(Bonds.Id(b)) && VillagerConfig.OneParentStays.Value && HasYoung(c);
        }

        /// <summary>Takes the second of two such parents out of a list of who could go.</summary>
        internal static List<Villager> OneOfEach(List<Villager> able)
        {
            if (Ready)
                for (int i = able.Count - 1; i > 0; i--)
                    if (able.Take(i).Any(v => NotBoth(v, able[i]))) able.RemoveAt(i);
            return able;
        }

        /// <summary>"Torvaldsson", for somebody born in a settlement, or "".</summary>
        internal static string Patronym(Villager v)
        {
            if (!On || !VillagerConfig.FamilyNames.Value) return "";
            FamilyPerson p = PersonOf(v);
            return p == null || (p.Father == 0L && p.Mother == 0L) ? "" : FamilyRules.Patronym(Book.Find(p.Father != 0L ? p.Father : p.Mother)?.Name, p.Male);
        }

        /// <summary>For the hire line in their panel.</summary>
        internal static string Born(Villager v)
        {
            FamilyPerson p = PersonOf(v);
            return p != null && (p.Father != 0L || p.Mother != 0L) ? $"Born here on day {p.Born + 1}" : "";
        }

        /// <summary>Facts for the chatter: "a:married", "a:sweetheart", "a:parent", "a:baby", "a:quarrel". Chatter adds "couple" for two who are one.</summary>
        internal static void Facts(Villager v, string who, HashSet<string> f)
        {
            if (!Ready) return;
            FamilyCouple c = CoupleOf(v);
            if (c != null)
            {
                f.Add(who + (Wed(c) ? "married" : "sweetheart"));
                if (c.Quarrel >= 0) f.Add(who + "quarrel");
            }
            long id = v.Zdo.GetLong(TombReclaim.K_Uid, 0L);
            foreach (FamilyPerson p in Book.People.Values)
                if (p.UnderAge && (p.Mother == id || p.Father == id))
                {
                    f.Add(who + "parent");
                    if (FamilyRules.StageOf(p.Age, ChildDays) == FamilyRules.Stage.Baby) f.Add(who + "baby");
                }
        }

        // ---------- words for the windows ----------

        /// <summary>"Married to Liv", "Courting Liv", or "".</summary>
        internal static string LoveWords(FamilyCouple c, long me)
        {
            if (c == null) return "";
            string o = Book.NameOf(c.Other(me));
            switch (c.Stage)
            {
                case FamilyCouple.Step.Courting: return $"Courting {o}";
                case FamilyCouple.Step.Asking: return $"Would marry {o}";
                case FamilyCouple.Step.Betrothed: return $"To marry {o}";
                default: return $"Married to {o}";
            }
        }

        /// <summary>The couples and children of a settlement, for its window: couples first, the ones who need you before the rest.</summary>
        internal static List<FamilyCouple> CouplesAt(string home) =>
            Book.Couples.Where(c => c.Living && Book.Find(c.A)?.Home == home).OrderByDescending(Asks).ThenByDescending(c => c.Low > 0 || c.Quarrel >= 0).ThenBy(c => c.Since).ToList();

        /// <summary>They wait for a blessing now.</summary>
        internal static bool Asks(FamilyCouple c) => c.Stage == FamilyCouple.Step.Asking && c.Next <= Today;
    }
}
