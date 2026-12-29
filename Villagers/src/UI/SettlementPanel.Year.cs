using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    // The Overview's Year page: the season, and what winter still needs.
    internal partial class SettlementPanel
    {
        private static Sprite SeasonIcon(int season) => VillagerIcons.Find(
            season == YearRules.Winter ? "FreezeGland|TrophyWolf" : season == YearRules.Fall ? "Barley|Mushroom" : season == YearRules.Summer ? "Honey|Raspberry" : "Dandelion|Thistle");
        private static Sprite FireIcon => VillagerIcons.Find("piece:hearth|piece:fire_pit|Wood");

        private void YearTag(Page page)
        {
            if (!Year.Shown) return;
            bool ok = Seasons.Year(out YearRules.Now now, out _);
            Tag(page, "year", "Year\nThe season, winter's stores, the tax", ok ? YearRules.Name(now.Season) : "", ok && YearIssues(now).Count > 0);
        }

        private void YearPage(Page page)
        {
            Parts m = page.Mid, b = page.Body;
            if (!Seasons.Year(out YearRules.Now now, out string why))
            {
                m.Text(why.Length > 0 ? why : "No season yet", true);
                b.Head(SeasonIcon(YearRules.Fall), "The year", "Waiting");
                b.Text("What hangs on the seasons is on hold. Nothing is lost.");
                b.More("It needs the Seasons mod on the server and on every PC, counting game days.");
                return;
            }
            Hugin.Tip(Winter.Wanted ? Hugin.Winter : Hugin.Tax);
            b.Head(SeasonIcon(now.Season), YearRules.Name(now.Season), $"Day {now.Day}/{now.Length}");
            int next = (now.Season + 1) % 4;
            b.Fact(YearRules.Name(next), now.Left == 1 ? "Tomorrow" : $"In {now.Left} days");
            if (now.Season != YearRules.Winter && next != YearRules.Winter) b.Fact("Winter", $"In {YearRules.DaysUntil(now, YearRules.Winter)} days");
            if (Reputation.On)
            {
                b.Fact("Reputation", Reputation.Of(m_banner).ToString()).About = Reputation.Earns();
                b.Fact("This season", Reputation.Season(m_banner)).About = Reputation.SeasonAbout();
            }
            if (Tax.Wanted) TaxParts(m, b, page.Foot, now);
            if (Winter.Wanted) WinterParts(m, b, now);
        }

        /// <summary>From the tax collector: the Year page.</summary>
        public static void OpenYear(SettlementBanner b) => OpenAt(b, Tab.Overview, "year");

        private void TaxParts(Parts m, Parts b, Parts f, YearRules.Now now)
        {
            TaxRules.Book k = Tax.BookOf(m_banner);
            m.Cap("Spring tax");
            Sprite coins = UiKit.ItemIcon("Coins");
            string each = $"{Tax.WorkersOf(m_banner)} workers and {Tax.BuildingsOf(m_banner)} buildings, {Tax.RateOf(m_banner)} coins each";
            if (now.Season == YearRules.Spring && k.Open)
            {
                Row r = m.Row(coins, k.Total == 0 ? "No tax this spring" : k.Left == 0 ? "Paid" : $"{k.Left} coins to pay",
                    k.Left > 0 ? now.Left == 1 ? "Last day" : $"{now.Left} days left" : k.Total == 0 ? "The first spring is free" : "", k.Total > 0 ? $"{k.Paid}/{k.Total}" : "", false, null);
                r.RightColor = k.Left == 0 ? KitLook.Good : KitLook.Needs;
                r.About = k.Debt > 0 ? $"{k.Tax} for this spring\n{k.Debt} from before" : "Billed on the first morning of spring";
                if (k.Left > 0)
                {
                    Hugin.Tip(Hugin.Tax);
                    int chests = Tax.InChests(m_banner), pack = Me != null ? Me.GetInventory().CountItems("$item_coins") : 0, mine = TaxRules.FromPack(k.Left, chests, pack), there = Mathf.Min(k.Left, chests);
                    b.Fact("From the chests", $"{there} coins").About = "The Market's first";
                    b.Fact("From you", $"{mine} coins", there + mine < k.Left ? KitLook.Needs : (Color?)null);
                    int pay = there + mine;
                    f.Big($"Pay {pay}\nPay {pay} coins of tax", () => Tax.Pay(Me, m_banner), pay > 0 && Tax.MayPay(Me, m_banner));
                    if (!Tax.MayPay(Me, m_banner)) f.Note("Builder or employers only");
                }
            }
            else
            {
                Row r = m.Row(coins, k.Met || k.Debt > 0 ? $"About {Tax.BillOf(m_banner) + k.Debt} coins" : "The first spring is free", k.Debt > 0 ? $"{k.Debt} still owed from before" : "Next spring", "", false, null);
                r.About = each;
                if (k.Debt > 0) r.SubColor = KitLook.Needs;
            }
            string steward = VillagerConfig.TaxSteward.Value ? " A Steward pays it on the last day if the chests hold enough." : "";
            b.More($"The tax asks {Tax.RateOf(m_banner)} coins for each worker and each building sign. Fields are free." + steward);
        }

        private void WinterParts(Parts m, Parts b, YearRules.Now now)
        {
            bool winter = now.Season == YearRules.Winter;
            Winter.Store s = Winter.StoreOf(m_banner, now);
            WinterRules.Book k = Winter.BookOf(m_banner);
            m.Cap(winter ? $"To the end of winter, {s.Days} day{(s.Days == 1 ? "" : "s")}" : $"For a winter of {s.Days} days");
            Row R(Sprite icon, string name, int have, int need, string about)
            {
                Row r = m.Row(icon, name, have >= need ? "Enough" : $"{need - have} more", $"{have}/{need}", false, null);
                r.RightColor = have >= need ? KitLook.Good : KitLook.Needs;
                r.About = about;
                return r;
            }
            R(VillagerIcons.Find("Wood"), "Firewood", s.Wood, s.WoodNeed, $"{s.Houses} house{(s.Houses == 1 ? "" : "s")} lived in, {Winter.WoodEach} wood each a day"
                + (s.WoodKept > 0 ? $"\n{s.WoodKept} more kept back by the Stock tab" : ""));
            R(VillagerIcons.Find("CookedMeat"), "Food ready to eat", s.Food, s.FoodNeed, "Three a day each, one for a child\nWhat's cooked meanwhile counts once it's made");
            foreach (Winter.House h in s.Lived)
            {
                Winter.House x = h;
                bool paid = k.Burnt.TryGetValue(h.Key, out int wood) && wood >= Winter.WoodEach || Winter.WoodEach == 0;
                Row r = m.Row(FireIcon, NameOf(h.Sign), !h.Fire ? "No fire inside" : string.Join(", ", h.People.Select(v => v.VName).ToArray()),
                    winter ? h.Fire && paid ? "Warm" : "Cold" : h.Fire ? "" : "Cold", false, () => Away(() => BuildingWindow.Open(x.Sign)));
                r.RightColor = winter && h.Fire && paid ? KitLook.Good : KitLook.Bad;
                if (!h.Fire) { r.SubColor = KitLook.Needs; r.About = "Build a hearth or a campfire in it"; }
            }
            if (s.NoBed > 0) m.Row(VillagerIcons.Find("piece:bed"), $"{s.NoBed} without a bed", "Always cold in winter", "", false, () => GoTo(Tab.Overview, "needs", "beds")).SubColor = KitLook.Needs;

            List<WinterRules.Body> ill = k.Bodies.Where(x => WinterRules.IsSick(x.Points, Winter.Amounts) && Bonds.Find(x.Id) != null).OrderByDescending(x => x.Points).ToList();
            if (ill.Count > 0) b.Cap("Ill");
            foreach (WinterRules.Body x in ill)
            {
                int left = WinterRules.DaysLeft(x.Points, x.Gain, Winter.Amounts);
                b.Fact(Bonds.Find(x.Id).VName, left == 1 ? "May die tomorrow" : left > 1 ? $"May die in {left} days" : x.Gain > 0 ? "Very ill" : "Getting better", x.Gain > 0 ? KitLook.Bad : KitLook.Good)
                    .About = x.Gain > 0 ? $"From {Winter.Why(x)}\nA warm house and food mend them" : "A Steward at work mends them faster";
            }
            if (Winter.Spared(k, now)) b.Text(winter ? "The first winter here: it's cold, but nobody falls ill" : "The coming winter is the first here: nobody will fall ill in it");
            WinterRules.Amounts a = Winter.Amounts;
            b.More($"A house with a fire inside and {Winter.WoodEach} wood each morning is warm. After {a.Sick} days cold or hungry villagers fall ill"
                + (a.Deaths ? $", after {a.Death} they die" : "") + ". A day of both counts twice. Days when none of you play don't count.");
        }

        /// <summary>For the Needs list, in winter and the last days before it.</summary>
        private List<Issue> YearIssues(YearRules.Now now)
        {
            var l = new List<Issue>();
            if (Tax.Wanted && now.Season == YearRules.Spring && Tax.BookOf(m_banner) is TaxRules.Book t && t.Open && t.Left > 0)
                l.Add(new Issue
                {
                    Id = "tax", Icon = UiKit.ItemIcon("Coins"), Name = "Spring tax", Sub = $"{t.Left} coins to pay", Right = now.Left == 1 ? "Today" : $"{now.Left} days", Color = now.Left <= 3 ? KitLook.Bad : KitLook.Needs,
                    Show = (b, f) =>
                    {
                        b.Head(UiKit.ItemIcon("Coins"), "Spring tax", $"{t.Left} coins to pay");
                        b.Text(now.Left == 1 ? "Today is the last day" : $"{now.Left} days left");
                        f.Big("Year", () => GoTo(Tab.Overview, "year"));
                    }
                });
            if (!Winter.Wanted) return l;
            WinterRules.Book k = Winter.BookOf(m_banner);
            foreach (WinterRules.Body x in k.Bodies.Where(x => WinterRules.IsSick(x.Points, Winter.Amounts) && x.Gain > 0).OrderByDescending(x => x.Points))
            {
                Villager v = Bonds.Find(x.Id);
                if (v == null) continue;
                int left = WinterRules.DaysLeft(x.Points, x.Gain, Winter.Amounts);
                l.Add(new Issue
                {
                    Id = "ill" + x.Id, Icon = VillagerIcons.For(v), Name = $"{v.VName} is ill", Sub = "From " + Winter.Why(x), Right = left > 0 ? $"{left} day{(left == 1 ? "" : "s")}" : "", Color = KitLook.Bad,
                    About = "A warm house and food mend them",
                    Show = (b, f) =>
                    {
                        b.Head(VillagerIcons.For(v), $"{v.VName} is ill", "From " + Winter.Why(x));
                        b.Text(left == 1 ? "May die tomorrow" : left > 1 ? $"May die in {left} days" : "Won't get better like this");
                        if (Winter.IsCold(v)) b.Text("Their house is cold today");
                        if (v.m_food.IsHungry) b.Text("Hungry now");
                        f.Big("Year", () => GoTo(Tab.Overview, "year"));
                    }
                });
            }
            bool winter = now.Season == YearRules.Winter;
            if (!winter && (now.Season != YearRules.Fall || now.Left > Mathf.Max(5, VillagerConfig.WinterWarnDays.Value))) return l;
            Winter.Store s = Winter.StoreOf(m_banner, now);
            var lacks = new List<string>();
            if (s.Wood < s.WoodNeed) lacks.Add($"{s.WoodNeed - s.Wood} wood");
            if (s.Food < s.FoodNeed) lacks.Add($"{s.FoodNeed - s.Food} food");
            if (s.NoFire.Count > 0) lacks.Add($"{s.NoFire.Count} fire{(s.NoFire.Count == 1 ? "" : "s")}");
            if (lacks.Count > 0)
                l.Add(new Issue
                {
                    Id = "winter", Icon = SeasonIcon(YearRules.Winter), Name = winter ? "Winter's stores" : "Winter is coming", Sub = "Lacks " + string.Join(", ", lacks.ToArray()), Right = $"{now.Left} day{(now.Left == 1 ? "" : "s")}",
                    Show = (b, f) =>
                    {
                        b.Head(SeasonIcon(YearRules.Winter), winter ? "Winter's stores" : "Winter is coming", winter ? $"{now.Left} left" : $"In {now.Left} days");
                        foreach (string x in lacks) b.Text(x);
                        f.Big("Year", () => GoTo(Tab.Overview, "year"));
                    }
                });
            return l;
        }
    }
}
