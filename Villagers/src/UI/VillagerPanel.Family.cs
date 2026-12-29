using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    // The Life tab's Family line: whom they love, parents, children; and courting them yourself.
    internal partial class VillagerPanel
    {
        private string m_gift = "";

        private void FamilyLine(Page page)
        {
            long id = Bonds.Id(m_v);
            FamilyCouple c = Families.CoupleOf(m_v);
            int children = Families.Book.ChildrenOf(id).Count(p => p.State != FamilyPerson.Life.Gone);
            string word = c != null ? FamilyParts.StageWord(c) : children > 0 ? $"{children} child{(children == 1 ? "" : "ren")}" : "Single";
            Line(page, "family", "ui:emote_blowkiss|SilverNecklace|Ruby", "Family", word, c != null && Families.Asks(c) ? KitLook.Needs : (Color?)null, "Who they love, where they come from");
        }

        private void FamilyBody(Page page)
        {
            Villager v = m_v;
            Parts b = page.Body, f = page.Foot;
            FamilyBook book = Families.Book;
            long id = Bonds.Id(v), me = Me.GetPlayerID();
            FamilyPerson who = book.Find(id);
            FamilyCouple c = Families.CoupleOf(v);
            bool yours = c != null && c.B == me;
            if (c != null) FamilyParts.Couple(b, f, c, v.IsMine(Me));
            else b.Head(VillagerIcons.Find("ui:emote_blowkiss|SilverNecklace|Ruby"), "Family", "Single");

            if (who != null)
            {
                bool cap = false;
                void Kin(string what, FamilyPerson p)
                {
                    if (p == null) return;
                    if (!cap) { cap = true; b.Cap("Kin"); }
                    b.Fact(p.Name, what + (p.State == FamilyPerson.Life.Fallen ? ", fallen" : p.State == FamilyPerson.Life.Gone ? ", left" : ""));
                }
                Kin("Mother", book.Find(who.Mother));
                Kin("Father", book.Find(who.Father));
                foreach (FamilyPerson p in book.SiblingsOf(id)) Kin(p.Male ? "Brother" : "Sister", p);
                foreach (FamilyPerson p in book.ChildrenOf(id).Where(p => c == null || (p.Mother != c.Other(id) && p.Father != c.Other(id)))) Kin(p.Male ? "Son" : "Daughter", p);
                foreach (FamilyCouple was in book.Couples.Where(x => !x.Living && x.Has(id))) Kin(was.Stage == FamilyCouple.Step.Widowed ? "Was married" : "Parted", book.Find(was.Other(id)));
            }

            if (!VillagerConfig.PlayerMarriage.Value || !v.IsMine(Me)) return;
            if (yours) { Courting(b, f, c); return; }
            if (c != null) return;
            FamilyCouple mine = book.CoupleOf(me);
            if (mine != null) { b.Text($"You're {(Families.Wed(mine) ? "married to" : "courting")} {book.NameOf(mine.Other(me))}", true); return; }
            bool fits = FamilyRules.MayPair(v.Zdo.GetInt(Villager.K_Model, 0) == 0, Me.GetPlayerModel() == 0, VillagerConfig.Couples.Value == VillagerConfig.CouplesMode.Any);
            if (fits) f.Big("Court\nGifts, errands, talks and time together", () => Families.Ask(Families.Do.Court, id, Families.Describe(Me)), v.CurrentMode == Villager.Mode.Work && v.HasHome);
        }

        private void Courting(Parts b, Parts f, FamilyCouple c)
        {
            int today = Families.Today, need = Mathf.Max(1, VillagerConfig.PlayerCourtPoints.Value);
            bool courting = c.Stage == FamilyCouple.Step.Courting;
            if (courting) b.Meter("Fond of you", $"{Mathf.Min(c.Points, need)}/{need}", (float)c.Points / need, UiKit.Orange);
            b.Cap("Today");
            b.Done("Talk", c.Talk == today);
            b.Done("A gift", c.Gift == today);
            b.Done("Time together", c.Near == today);
            if (courting) b.More($"Errands of theirs from the board count too\nAsk after {FamilyRules.Days(Mathf.Max(1, VillagerConfig.PlayerCourtDays.Value))} at the earliest");
            if (c.Gift != today)
            {
                List<string> have = Families.GiftNames().Where(g => Me.GetInventory().GetAllItems().Exists(it => ItemUtil.PrefabName(it) == g && !it.m_equipped)).ToList();
                b.Cap("Gifts you carry");
                if (have.Count == 0) { b.Text("None", true); b.More("They like: " + string.Join(", ", Families.GiftNames().Select(UiKit.ItemName).ToArray())); }
                if (!have.Contains(m_gift)) m_gift = have.FirstOrDefault() ?? "";
                foreach (string g in have)
                {
                    string gift = g;
                    Cell cell = b.Cell(UiKit.ItemIcon(g), "", m_gift == g, () => m_gift = gift);
                    cell.Hover = UiKit.ItemName(g);
                }
            }
            long id = c.A;
            if (courting) f.Big("Ask to marry", () => Families.Ask(Families.Do.Propose, id, Families.Describe(Me)), c.Points >= need && !FamilyLife.OneIsOut(Families.Book, c), "Yes");
            f.Small("Talk", () => Families.Ask(Families.Do.Talk, id), c.Talk != today);
            f.Small("Give gift", () => Families.GiveGift(Me, id, m_gift), c.Gift != today && m_gift.Length > 0);
            f.Small(Families.Wed(c) ? "Part" : "End it", () => Families.Ask(Families.Do.CallOff, id), true, "Sure?");
        }
    }
}
