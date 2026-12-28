using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Stock tab: every item you know, or that lies in the chests, a kind at a time. The picked one has its two
    /// amounts (how many crafters make up to, how many stay for you), what it's made from and the switch that says never.
    /// </summary>
    internal partial class SettlementPanel
    {
        // in the order of StockKind
        private static readonly string[] KindNames = { "Ores", "Building", "Animals", "Wild", "Crops", "Food", "Meads", "Ammo", "Other" };

        /// <summary>One item with its numbers, as the settlement has them now.</summary>
        private class Goods { public StockItem Item; public string Name; public int Have, Wanted; public StockRule Rule; public bool Set, Low; }

        private List<Goods> AllGoods(Settlement place, Dictionary<string, int> targets)
        {
            var list = new List<Goods>();
            Player p = Me;
            Dictionary<string, int> stock = place.Stock();
            Dictionary<string, StockRule> rules = StockControl.Rules(place);
            foreach (StockItem i in StockItems.All)
            {
                stock.TryGetValue(i.Prefab, out int have);
                bool ruled = rules.TryGetValue(i.Prefab, out StockRule r);
                if (!ruled) r = StockRule.None;
                bool set = ruled && (i.CanCraft || r.Min > 0 || r.Max == 0); // a maximum means nothing for what's only gathered
                if (!set && have <= 0 && (p == null || TraderValues.IsRetired(i.Prefab) || !(p.IsMaterialKnown(i.Shared) || p.IsRecipeKnown(i.Shared)))) continue;
                targets.TryGetValue(i.Prefab, out int wanted);
                list.Add(new Goods { Item = i, Name = UiKit.ItemName(i.Prefab), Have = have, Wanted = wanted, Rule = r, Set = set, Low = StockRules.Low(have, r.Min, i.CanCraft ? r.Max : r.Max == 0 ? 0 : StockRule.NoMax, wanted) });
            }
            return list.OrderBy(g => (int)g.Item.Kind).ThenBy(g => g.Item.Tier < 0 ? 99 : g.Item.Tier).ThenBy(g => g.Name, StringComparer.CurrentCulture).ToList();
        }

        private void StockTab(Page page)
        {
            Hugin.Tip(Hugin.Stock);
            page.Find = "Find an item";
            Settlement place = Place;
            Dictionary<string, int> targets = place.Targets(out string from);
            List<Goods> all = AllGoods(place, targets);
            int low = all.Count(g => g.Low), set = all.Count(g => g.Set);
            Tag(page, "all", "All", N(all.Count));
            Tag(page, "low", "Low", N(low), low > 0);
            Tag(page, "set", "Set", N(set));
            page.Left.Line();
            for (int k = 0; k < KindNames.Length; k++) Tag(page, "k" + k, KindNames[k], N(all.Count(g => (int)g.Item.Kind == k)));
            page.LeftFoot.Check("Auto-craft", "", StockControl.Defaults(m_banner), () => { if (Allowed()) StockControl.RequestDefaults(m_banner, !StockControl.Defaults(m_banner)); })
                .About = VillagerPanel.UsualAbout;

            List<Goods> shown = all.Where(g => Finds(g.Name) && (Find.Length > 0 || Group == "all" || (Group == "low" ? g.Low : Group == "set" ? g.Set : "k" + (int)g.Item.Kind == Group))).ToList();
            Goods at = all.Find(g => g.Item.Prefab == Pick) ?? (shown.Count > 0 ? shown[0] : null);
            Pick = at != null ? at.Item.Prefab : null;
            foreach (Goods x in shown)
            {
                Goods g = x;
                Cell c = page.Mid.Cell(UiKit.ItemIcon(g.Item.Prefab), Count(g.Have), g == at, () => Pick = g.Item.Prefab);
                c.Star = g.Set;
                c.Red = g.Low;
                c.Dim = g.Have <= 0;
                c.Hover = g.Name;
            }
            if (shown.Count == 0) page.Mid.Text(Find.Length > 0 ? "No match" : Group == "low" ? "None low" : Group == "set" ? "Nothing set yet" : "None discovered", true);
            if (at != null) GoodsPane(page.Body, place, at, from);
        }

        private static string Count(int n) => n >= 10000 ? $"{n / 1000}k" : n.ToString();

        private void GoodsPane(Parts b, Settlement place, Goods g, string from)
        {
            StockItem i = g.Item;
            string key = i.Prefab;
            StockRule r = g.Rule;
            bool never = r.Max == 0, listed = i.Crafted && StockControl.Listed(place, key);
            b.Head(UiKit.ItemIcon(key), g.Name, $"{KindNames[(int)i.Kind]}, {g.Have} in stock");
            bool byThemselves = StockControl.Usual(StockControl.Defaults(m_banner), key);
            int stack = Mathf.Max(1, UiKit.ItemData(key)?.m_shared.m_maxStackSize ?? 1);
            if (i.CanCraft)
            {
                string none = !i.Crafted ? "No limit" : listed ? "By list" : byThemselves ? "Auto" : "Not made";
                float top = StockRules.SliderTop(stack, r.Max);
                Amount up = b.Amount("Max", Mathf.Max(0, r.Max), 0f, top, v => { if (Allowed()) StockControl.RequestSet(m_banner, key, true, Mathf.RoundToInt(v)); }, v => v <= 0f ? none : $"{v:0}", top >= 1000f ? 10f : 1f);
                up.Typed = StockRules.Top;
                up.Grey = never;
                if (r.Max > 0 && g.Have >= r.Max) b.Text("Enough made", true);
                else if (!never && r.Max <= 0 && i.Crafted && !listed && !byThemselves) b.Text("Set an amount", true);
                b.More("Max: they stop at this many");
            }
            else b.More("Gathered until its chests are full");
            b.More("Villagers won't touch the last of these");

            float least = StockRules.SliderTop(stack, r.Min);
            Amount keep = b.Amount("Keep", r.Min, 0f, least, v => { if (Allowed()) StockControl.RequestSet(m_banner, key, false, Mathf.RoundToInt(v)); }, null, least >= 1000f ? 10f : 1f);
            keep.Typed = StockRules.Top;
            if (i.CanCraft && r.Max > 0 && r.Max < r.Min) b.Text(UiKit.Col(KitLook.HexNeeds, "Max is below Keep"));

            Recipe recipe = CraftUtil.RecipeFor(key) ?? HomeFoods.HandRecipe(key);
            if (recipe != null && i.CanCraft) b.Add(CostOf(recipe, place, "Made from"));
            if (g.Wanted > 0) b.Fact("Reserved", $"{g.Wanted}, from {from}");

            RoleSign.Role list = i.Kind == StockKind.Mead ? RoleSign.Role.Brewery : RoleSign.Role.Tavern;
            RoleSign sign = i.CanCraft && (i.Kind == StockKind.Mead || i.Kind == StockKind.Food) ? ListSign(place, list) : null;
            if (sign != null)
                b.Check(list == RoleSign.Role.Brewery ? $"{(sign.BuildingName.Length > 0 ? sign.BuildingName : RoleSign.RoleName(sign.CurrentRole))}'s list" : $"{(sign.BuildingName.Length > 0 ? sign.BuildingName : "Tavern")}'s menu", "", VillagerConfig.ParseTargets(sign.ListText(list)).ContainsKey(key), () =>
                {
                    Dictionary<string, int> now = VillagerConfig.ParseTargets(sign.ListText(list));
                    if (!now.Remove(key)) now[key] = r.Max > 0 ? r.Max : KeepLists.DefaultAmount(list);
                    if (!sign.SetList(now, list)) Say("Warded");
                });
            b.Check(i.CanCraft ? "Never make" : "Never gather", "", never, () => { if (Allowed()) StockControl.RequestNever(m_banner, key, !never); });
        }

        /// <summary>What a recipe takes, each with how many the settlement has.</summary>
        internal static Cost CostOf(Recipe r, Settlement place, string label)
        {
            var c = new Cost { Label = label };
            Dictionary<string, int> stock = place.Stock();
            foreach (Piece.Requirement q in r.m_resources)
            {
                if (q == null || q.m_resItem == null) continue;
                int n = q.GetAmount(1);
                if (n <= 0) continue;
                string prefab = q.m_resItem.gameObject.name;
                stock.TryGetValue(prefab, out int have);
                c.Needs.Add(new Need { Icon = UiKit.ItemIcon(prefab), Name = UiKit.ItemName(prefab), Count = $"{Count(have)} / {n}", Short = have < n });
            }
            return c;
        }

        /// <summary>The sign that holds a role's list. The brewer's is on the Tavern while there's no Brewery.</summary>
        private static RoleSign ListSign(Settlement place, RoleSign.Role role) =>
            place.SignOf(role) ?? (role == RoleSign.Role.Brewery ? place.SignOf(RoleSign.Role.Tavern) : null);
    }
}
