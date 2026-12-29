using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>E on a child: who they are, whose they are, and the trade they learn.</summary>
    internal class ChildWindow : KitWindow<ChildWindow>
    {
        private Villager m_v;

        public static bool Open(Villager v, Player p)
        {
            if (v == null || p == null || !v.IsChild) return false;
            Hugin.Tip(Hugin.Child);
            if (Families.PersonOf(v) == null) { p.Message(MessageHud.MessageType.Center, v.VName); return true; } // the book isn't here yet
            return Open("VLG_Child", "child's window", false, w => w.m_v = v) != null;
        }

        protected override bool StillWanted(Player p) =>
            m_v != null && m_v.IsChild && Families.PersonOf(m_v) != null && Vector3.Distance(p.transform.position, m_v.transform.position) <= 8f;

        protected override void Describe(Page page)
        {
            FamilyPerson p = Families.PersonOf(m_v);
            page.Icon = VillagerIcons.Find("ui:emote_wave|Dandelion");
            page.Title = p.Name;
            page.Sub = ChildLook.AgeWords(p);
            page.PickId = "child";
            page.Left.Cap("Child");
            page.Left.Row(VillagerIcons.Find("Dandelion|Thistle"), p.Name, "", "", true, () => { });
            FamilyParts.Child(page.Body, page.Foot, p);
        }
    }

    /// <summary>A child or a couple in a pane: the same in the child's window, the villager's and the settlement's.</summary>
    internal static class FamilyParts
    {
        private static Player Me => Player.m_localPlayer;

        internal static bool Mine(FamilyPerson p)
        {
            if (p == null || Me == null) return false;
            long me = Me.GetPlayerID();
            FamilyBook book = Families.Book;
            return p.Owner == me || p.Mother == me || p.Father == me || book.Find(p.Mother)?.Owner == me || book.Find(p.Father)?.Owner == me;
        }

        internal static void Child(Parts b, Parts foot, FamilyPerson p)
        {
            FamilyBook book = Families.Book;
            int days = Families.ChildDays;
            b.Head(VillagerIcons.Find("Dandelion|Thistle"), p.Name, ChildLook.AgeWords(p));
            if (p.State == FamilyPerson.Life.Child)
                b.Meter("Growing", $"{Mathf.FloorToInt(p.Age)}/{days} days", p.Age / days, p.Hungry > 0 ? UiKit.Yellow : UiKit.Green);
            if (p.Hungry > 0) { b.Text(UiKit.Col(KitLook.HexNeeds, "No meal, no growing")); b.More("Set food on a dining table, or in their parents' chest"); }
            if (p.State == FamilyPerson.Life.Grown) { b.Text(UiKit.Col(KitLook.HexNeeds, "No work for one more here")); b.More("Raise the settlement's tier, or let someone go"); }
            if (p.Mother != 0L) b.Fact("Mother", book.NameOf(p.Mother));
            if (p.Father != 0L) b.Fact("Father", book.NameOf(p.Father));
            if (Traits.On)
            {
                b.Cap("Traits");
                foreach (int t in FamilyRules.SplitNumbers(p.Traits)) b.Row(VillagerIcons.Find("Thistle|Dandelion"), Traits.Name((Traits.T)t), "", "", false, null).About = VillagerPanel.Sure(Traits.Describe((Traits.T)t));
            }
            b.Cap("Learns");
            bool mine = Mine(p);
            SettlementBanner home = SettlementBanner.All.FirstOrDefault(x => x && Families.HomeKey(x.transform.position) == p.Home);
            for (int j = 0; j < Villager.JobCount; j++)
            {
                if (!Villager.Offered(j)) continue;
                int job = j;
                string shut = Villager.JobClosed((Villager.JobType)j, home);
                if (shut.Length > 0 && p.Trade != j) continue; // not open here yet
                Cell c = b.Cell(VillagerIcons.Job((Villager.JobType)j), "", p.Trade == j, mine ? () => Families.Ask(Families.Do.Trade, p.Id, job.ToString()) : (System.Action)null);
                c.Hover = Villager.JobName((Villager.JobType)j) + (p.Trade == j ? "\nStarts with part of a parent's level" : "");
            }
            foot.Small("Rename", () => ChildNameBox.Ask(p), mine);
        }

        /// <summary>A couple: how they are, and what they'd like from you.</summary>
        internal static void Couple(Parts b, Parts foot, FamilyCouple c, bool mine)
        {
            FamilyBook book = Families.Book;
            int today = Families.Today;
            string a = book.NameOf(c.A), o = book.NameOf(c.B);
            b.Head(VillagerIcons.Find("ui:emote_blowkiss|SilverNecklace|Ruby"), $"{a} and {o}", StageWord(c));
            switch (c.Stage)
            {
                case FamilyCouple.Step.Courting: b.Fact("Since", Ago(c.Since, today)); break;
                case FamilyCouple.Step.Asking:
                    if (Families.Asks(c)) { b.Text("They ask for your blessing"); foot.Big("Bless\nThe wedding is this evening, or tomorrow's", () => Families.Ask(Families.Do.Bless, c.A), mine); foot.Small("Not yet\nThey ask again in some days", () => Families.Ask(Families.Do.NotYet, c.A), mine); }
                    else b.Fact("Ask again in", FamilyRules.Days(Mathf.Max(1, c.Next - today)));
                    break;
                case FamilyCouple.Step.Betrothed: b.Fact("Wedding", book.Wedding == c.A ? "Now" : FamilyLife.OneIsOut(book, c) ? "Once both are home" : c.Next <= today ? "This evening" : "Tomorrow evening"); b.More("At the Religious site, else the Tavern or the stone"); break;
                default:
                    b.Fact("Married", Ago(c.Since, today));
                    if (c.Quarrel >= 0) b.Text(UiKit.Col(KitLook.HexNeeds, "They've quarrelled"));
                    if (c.Low > 0) b.Text(UiKit.Col(KitLook.HexBad, "Unhappy together"));
                    if (FamilyLife.AtOdds(book, c)) foot.Big(c.Talk == today ? "Talked today" : "Talk with them\nMakes up a quarrel, once a day", () => Families.Ask(Families.Do.Counsel, c.A), mine && c.Talk != today);
                    if (VillagerConfig.FamilyChildren.Value && c.Why.Length > 0 && c.Why != "none") b.Fact("A child", c.Why);
                    break;
            }
            foreach (long id in new[] { c.A, c.B })
                if (book.Find(id) is FamilyPerson p && p.Out >= 0) b.Fact(p.Name, "Away on a trip");
            foreach (FamilyPerson p in book.ChildrenOf(c.A).Where(p => p.Mother == c.B || p.Father == c.B))
                b.Fact(p.Name, p.Young ? ChildLook.AgeWords(p) : StateWord(p));
        }

        internal static string StageWord(FamilyCouple c)
        {
            switch (c.Stage)
            {
                case FamilyCouple.Step.Courting: return "Courting";
                case FamilyCouple.Step.Asking: return "Want to marry";
                case FamilyCouple.Step.Betrothed: return "Betrothed";
                default: return "Married";
            }
        }

        internal static string StateWord(FamilyPerson p) =>
            p.State == FamilyPerson.Life.Fallen ? "Fallen" : p.State == FamilyPerson.Life.Gone ? "Left" : p.Young ? "Child" : p.Player ? "" : "Grown";

        private static string Ago(int day, int today) => today - day <= 0 ? "Today" : FamilyRules.Days(today - day);
    }

    /// <summary>The game's text box, asking for a child's name.</summary>
    internal class ChildNameBox : TextReceiver
    {
        private readonly long m_id;
        private ChildNameBox(long id) { m_id = id; }

        public static void Ask(FamilyPerson p)
        {
            if (FamilyParts.Mine(p) && TextInput.instance != null) UiKit.AskText(new ChildNameBox(p.Id), "Name", NameRules.MaxLength);
        }

        public string GetText() => Families.Book.Find(m_id)?.Name ?? "";

        public void SetText(string text)
        {
            string name = NameRules.Clean(text);
            if (name.Length > 0 && name != GetText()) Families.Ask(Families.Do.Rename, m_id, name);
        }
    }
}
