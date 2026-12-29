using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    // The Villagers tab's Families group: the couples and the children of the settlement.
    internal partial class SettlementPanel
    {
        private string HomeKey => Families.HomeKey(Center);

        private void FamiliesTag(Page page)
        {
            if (!Families.Ready) return;
            List<FamilyCouple> couples = Families.CouplesAt(HomeKey);
            Tag(page, "families", "Families", N(couples.Count + Young().Count), couples.Any(Families.Asks));
        }

        private List<FamilyPerson> Young() => Families.Book.People.Values.Where(p => p.Young && p.Home == HomeKey).OrderBy(p => p.Born).ThenBy(p => p.Id).ToList();

        private void FamiliesPage(Page page)
        {
            List<FamilyCouple> couples = Families.CouplesAt(HomeKey).Where(c => Finds(Families.Book.NameOf(c.A)) || Finds(Families.Book.NameOf(c.B))).ToList();
            List<FamilyPerson> young = Young().Where(p => Finds(p.Name)).ToList();
            Hugin.Tip(Hugin.Families);
            if (couples.Count + young.Count == 0) { page.Mid.Text(Find.Length > 0 ? "No match" : "No families yet. Close friends may court", true); Pick = null; return; }
            string Id(FamilyCouple c) => "c" + c.A;
            string IdOf(FamilyPerson p) => "k" + p.Id;
            if (!couples.Any(c => Id(c) == Pick) && !young.Any(p => IdOf(p) == Pick)) Pick = couples.Count > 0 ? Id(couples[0]) : IdOf(young[0]);
            if (couples.Count > 0) page.Mid.Cap("Couples");
            foreach (FamilyCouple c in couples)
            {
                FamilyCouple x = c;
                Row r = page.Mid.Row(VillagerIcons.Find("ui:emote_blowkiss|SilverNecklace|Ruby"), $"{Families.Book.NameOf(c.A)}, {Families.Book.NameOf(c.B)}",
                    Families.Asks(c) ? "Ask your blessing" : c.Low > 0 ? "Unhappy together" : c.Quarrel >= 0 ? "Quarrelled" : FamilyParts.StageWord(c), "", Pick == Id(c), () => Pick = Id(x));
                if (Pick != Id(c) && (Families.Asks(c) || c.Low > 0)) r.SubColor = KitLook.Needs;
            }
            if (young.Count > 0) page.Mid.Cap("Children");
            foreach (FamilyPerson p in young)
            {
                FamilyPerson x = p;
                Row r = page.Mid.Row(VillagerIcons.Find("Dandelion|Thistle"), p.Name, p.Hungry > 0 ? "Hungry" : ChildLook.AgeWords(p), "", Pick == IdOf(p), () => Pick = IdOf(x));
                if (Pick != IdOf(p) && p.Hungry > 0) r.SubColor = KitLook.Needs;
            }
            FamilyCouple at = couples.Find(c => Id(c) == Pick);
            if (at != null) FamilyParts.Couple(page.Body, page.Foot, at, MineIs(at));
            else FamilyParts.Child(page.Body, page.Foot, young.Find(p => IdOf(p) == Pick));
        }

        private static bool MineIs(FamilyCouple c)
        {
            long me = Me != null ? Me.GetPlayerID() : 0L;
            return me != 0L && (Families.Book.Find(c.A)?.Owner == me || Families.Book.Find(c.B)?.Owner == me);
        }

        /// <summary>For the Needs list: couples who wait for a blessing, marriages going wrong, hungry children.</summary>
        private void FamilyIssues(List<Issue> l)
        {
            if (!Families.Ready) return;
            foreach (FamilyCouple x in Families.CouplesAt(HomeKey))
            {
                FamilyCouple c = x;
                bool asks = Families.Asks(c);
                if ((!asks && c.Low == 0) || !MineIs(c)) continue;
                l.Add(new Issue
                {
                    Id = "couple" + c.A, Icon = VillagerIcons.Find("ui:emote_blowkiss|SilverNecklace|Ruby"), Name = $"{Families.Book.NameOf(c.A)}, {Families.Book.NameOf(c.B)}",
                    Sub = asks ? "Ask your blessing" : "Unhappy together", Show = (b, f) => FamilyParts.Couple(b, f, c, true),
                });
            }
            foreach (FamilyPerson x in Young().Where(p => p.Hungry > 0))
            {
                FamilyPerson p = x;
                l.Add(new Issue { Id = "child" + p.Id, Icon = VillagerIcons.Find("Dandelion|Thistle"), Name = p.Name, Sub = "No meal", Show = (b, f) => FamilyParts.Child(b, f, p) });
            }
        }
    }
}
