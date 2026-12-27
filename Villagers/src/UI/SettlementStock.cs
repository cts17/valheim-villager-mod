using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// The settlement panel's Stock tab. Every item you've discovered or the settlement holds, a group at a time: by biome,
    /// as the traders have them, or by type. Each has two amounts with - and +: how many villagers leave in the chests, and
    /// how many crafters make up to (StockControl). What's only gathered has no such amount. A click changes one by 1, with Shift by 10, with Ctrl by 100.
    /// The first group holds only the items somebody has set.
    /// </summary>
    internal partial class SettlementPanel
    {
        // remembered while the game runs, whichever settlement's panel it is
        private static bool s_stockByType;
        private static int s_stockBiome = 1, s_stockType = 1; // 0 = the items with a rule

        private static readonly string[] s_typeNames =
            { "Ores and bars", "Building materials", "Animal drops", "Pickables", "Crops and seeds", "Food", "Meads", "Arrows and bolts", "Everything else" };
        private static readonly string[] s_typeIcons =
            { "Iron|Copper", "Wood", "LeatherScraps|DeerHide", "Raspberry", "Carrot", "CookedMeat", "MeadHealthMinor", "ArrowWood", "SurtlingCore" };

        private static readonly RoleSign.Role[] s_listRoles =
            { RoleSign.Role.Storehouse, RoleSign.Role.Tavern, RoleSign.Role.Brewery, RoleSign.Role.Market, RoleSign.Role.Blacksmith, RoleSign.Role.Tannery };

        // an item whose rule was just taken off stays in the first group while you're looking at it
        private readonly HashSet<string> m_stockSeen = new HashSet<string>();

        private static int StockGroup
        {
            get => s_stockByType ? s_stockType : s_stockBiome;
            set { if (s_stockByType) s_stockType = value; else s_stockBiome = value; }
        }

        private static int StockGroups => 1 + (s_stockByType ? s_typeNames.Length : BiomeInfo.Names.Length + 1);

        private static string StockGroupName(int g) =>
            g == 0 ? "Items you've set" : s_stockByType ? s_typeNames[g - 1] : g <= BiomeInfo.Names.Length ? BiomeInfo.Names[g - 1] : "Everything else";

        private static Sprite StockGroupIcon(int g)
        {
            if (g == 0) return VillagerIcons.Find("Hammer");
            if (s_stockByType) return VillagerIcons.Find(s_typeIcons[g - 1]);
            if (g > BiomeInfo.Names.Length) return VillagerIcons.Find("SurtlingCore");
            return VillagerIcons.Find(g <= BiomeInfo.BossTrophies.Length ? BiomeInfo.BossTrophies[g - 1] : "TrophyFrostTroll|FreezeGland");
        }

        /// <summary>The items of the group that's open, in the order they're shown.</summary>
        private List<StockItem> StockRows()
        {
            var list = new List<StockItem>();
            Player p = Player.m_localPlayer;
            Settlement place = Place;
            Dictionary<string, int> stock = place.Stock();
            Dictionary<string, StockRule> rules = StockControl.Rules(place);
            int g = StockGroup;
            foreach (StockItem i in StockItems.All)
            {
                bool set = rules.TryGetValue(i.Prefab, out StockRule rule) && (i.CanCraft || rule.Min > 0 || rule.Max == 0); // a maximum means nothing for what's only gathered
                if (g == 0)
                {
                    if (set) m_stockSeen.Add(i.Prefab);
                    if (m_stockSeen.Contains(i.Prefab)) list.Add(i);
                    continue;
                }
                bool here = s_stockByType ? (int)i.Kind == g - 1 : (i.Tier < 0 ? BiomeInfo.Names.Length : i.Tier) == g - 1;
                if (!here) continue;
                bool held = stock.TryGetValue(i.Prefab, out int n) && n > 0;
                if (set || held || (p != null && !TraderValues.IsRetired(i.Prefab) && (p.IsMaterialKnown(i.Shared) || CanBeMade(p, i)))) list.Add(i);
            }
            // by biome: like with like; by type: as you come across them
            return (s_stockByType ? list.OrderBy(Late) : list.OrderBy(i => (float)i.Kind)).ThenBy(i => UiKit.ItemName(i.Prefab), StringComparer.CurrentCulture).ToList();
        }

        /// <summary>Villagers may make it though you've never had one: you know the recipe, or it's a meal cooks keep made anyway.</summary>
        private static bool CanBeMade(Player p, StockItem i) => p.IsRecipeKnown(i.Shared) || VillagerConfig.DefaultMeals.ContainsKey(i.Prefab);

        private static float Late(StockItem i) => i.Tier < 0 ? 99f : i.Tier;

        private string StockShape()
        {
            var sb = new StringBuilder();
            sb.Append(s_stockByType ? 't' : 'b').Append(StockGroup).Append('|');
            foreach (StockItem i in StockRows()) sb.Append(i.Prefab).Append(';');
            foreach (RoleSign.Role role in s_listRoles)
            {
                RoleSign s = ListSign(Place, role);
                sb.Append(s != null ? s.GetInstanceID() : 0).Append(',');
            }
            return sb.ToString();
        }

        private void ShowStock(bool byType, int group)
        {
            s_stockByType = byType;
            StockGroup = group;
            m_stockSeen.Clear();
            m_scrollTop = true;
            ShowTab(true);
        }

        private void BuildStock()
        {
            Transform b = m_body;
            Settlement place = Place;

            // How it's sorted, then a slot for each group.
            Button biome = UiKit.Tab(b, "By biome", 0f, 4f, 106f, 36f, () => { if (s_stockByType) ShowStock(false, s_stockBiome); });
            Button type = UiKit.Tab(b, "By type", 112f, 4f, 106f, 36f, () => { if (!s_stockByType) ShowStock(true, s_stockType); });
            UiKit.SetTabSelected(biome, !s_stockByType);
            UiKit.SetTabSelected(type, s_stockByType);
            UiKit.Hint(biome, "Sort by biome\nAs the traders sell them");
            UiKit.Hint(type, "Sort by type\nOres and bars, animal drops, pickables...");
            const float gs = 44f, gg = 5f;
            for (int i = 0; i < StockGroups; i++)
            {
                int g = i;
                Button t = UiKit.IconTab(b, StockGroupIcon(g), StockGroupName(g), 234f + i * (gs + gg), 0f, gs, gs, () => { if (StockGroup != g) ShowStock(s_stockByType, g); });
                UiKit.SetTabSelected(t, g == StockGroup);
            }
            BuildingLists(b, place, gs);

            // The group's items, two to a row.
            List<StockItem> rows = StockRows();
            float cellW = (BodyW - 18f - 10f) / 2f;
            const float cellH = 54f, cg = 6f, top = 80f, foot = 38f;
            const float xMin = 256f, xMax = 378f, stepW = 116f;
            Text head = UiKit.Heading(b, StockGroupName(StockGroup), 0f, 50f, xMin - 8f, UiKit.SizeBody + 1);
            UiKit.Tip(head, StockGroupName(StockGroup) + "\nWhat you've discovered, know how to make, or the settlement holds.\n"
                + "Made per day while you're away: " + (VillagerConfig.CatchUp.Value ? VillagerConfig.CatchUpOutput.Value : "nothing (catch-up is off)"));
            for (int k = 0; k < 2; k++)
            {
                float x = k * (cellW + 10f);
                Text keep = UiKit.Label(b, "Keep at least", x + xMin, 54f, stepW, 22f, UiKit.SizeSmall - 1, TextAnchor.MiddleCenter);
                Text upTo = UiKit.Label(b, "Make up to", x + xMax, 54f, stepW, 22f, UiKit.SizeSmall - 1, TextAnchor.MiddleCenter);
                keep.color = upTo.color = UiKit.Dim;
                UiKit.Tip(keep, "Keep at least\nVillagers leave this many in the chests. They won't craft with them, burn them, eat them or sell them.");
                UiKit.Tip(upTo, "Make up to\nCrafters stop making it once the settlement has this many. It doesn't limit gathering, hunting or farming.\n"
                    + "\"off\" means nobody makes it by themselves. Click + to turn it on, or turn on the default crafts below.\n"
                    + "\"list\" means it's made to the amount on a building's own list.\n"
                    + "A dash means there's no limit. Go below 0 to take yours off.\nThe X beside an item means never: villagers don't make or gather any.");
            }

            RectTransform content = UiKit.ScrollArea(b, 0f, top, BodyW, BodyH - top - foot, out m_scroll);
            if (rows.Count == 0)
            {
                Text none = UiKit.Label(content, StockGroup == 0 ? "Nothing set yet. Pick a group above, then use + or - beside an item." : "You haven't discovered anything here yet.",
                    8f, 12f, BodyW - 40f, 30f, UiKit.SizeBody);
                none.color = UiKit.Dim;
            }
            for (int i = 0; i < rows.Count; i++)
                StockRow(UiKit.Group(content, (i % 2) * (cellW + 10f), (i / 2) * (cellH + cg), cellW, cellH), rows[i], cellW, cellH, xMin, xMax, stepW);
            UiKit.SetContentHeight(content, ((rows.Count + 1) / 2) * (cellH + cg));

            // everything crafters usually make, on or off in one click
            const float dw = 190f;
            Button usual = UiKit.Switch(b, "Default crafts", 0f, BodyH - 30f, dw, () =>
            {
                if (!MayStock()) return;
                StockControl.RequestDefaults(m_banner, !StockControl.Defaults(m_banner));
                StockSoon();
            }, "Default crafts\nOn: cooks, brewers, smiths, tanners and fishers make their usual things by themselves, and ore gets smelted.\n"
                + "Off: they make only what you've given an amount here, what's on a building's list, and what you approve on the Requests tab. Meals for the hungry don't wait.\nGathering, hunting and farming go on either way.");
            m_refreshers.Add(() => UiKit.SetSwitch(usual, StockControl.Defaults(m_banner)));
            Text how = UiKit.Label(b, "Click + or - to change by 1. Hold Shift for 10, Ctrl for 100. X: never make it.", dw, BodyH - 27f, BodyW - dw, 22f, UiKit.SizeSmall - 1, TextAnchor.MiddleCenter);
            how.color = UiKit.Dim;
        }

        private void StockRow(Transform c, StockItem item, float w, float h, float xMin, float xMax, float stepW)
        {
            string key = item.Prefab;
            string name = UiKit.ItemName(key);
            UiKit.Inset(c, 0f, 0f, w, h, 0.38f);
            UiKit.Icon(c, UiKit.ItemIcon(key), 6f, 7f, 40f);
            Button never = UiKit.Btn(c, "X", xMin - 38f, (h - 30f) / 2f, 30f, 30f, () => NeverStock(key), UiKit.SizeBody);
            Text cross = never.GetComponentInChildren<Text>();
            HoverHint neverTip = UiKit.Hint(never, "Never make this");
            Text title = UiKit.Label(c, name, 54f, 5f, xMin - 96f, 24f, UiKit.SizeSmall + 1);
            Text count = UiKit.Label(c, "", 54f, 29f, xMin - 96f, 20f, UiKit.SizeSmall - 1);
            HoverHint tip = UiKit.Tip(title, name);
            Text min = Stepper(c, key, false, xMin, h, stepW, "Keep at least");
            Text max;
            if (item.CanCraft) max = Stepper(c, key, true, xMax, h, stepW, "Make up to");
            else
            {
                max = UiKit.Label(c, "", xMax, (h - 30f) / 2f, stepW, 30f, UiKit.SizeSmall, TextAnchor.MiddleCenter);
                UiKit.Tip(max, "Gathered, not crafted\nVillagers go on until every chest labelled for it is full. With no labelled chest, until every chest is.");
            }
            m_refreshers.Add(() =>
            {
                Settlement place = Place;
                place.Stock().TryGetValue(key, out int have);
                StockRule r = StockControl.RuleOf(place, key);
                bool held = r.Min > 0 && have <= r.Min, full = (item.CanCraft || r.Max == 0) && StockRules.Full(have, r.Max);
                // crafted things nobody has turned on
                bool listed = item.Crafted && r.Max < 0 && StockControl.Listed(place, key);
                bool off = item.Crafted && r.Max < 0 && !listed && !StockControl.Defaults(m_banner);
                count.text = $"{have} in stock" + (r.Max == 0 ? ", never" : full ? ", enough" : held ? ", kept" : "");
                count.color = r.Max == 0 ? UiKit.Red : full ? UiKit.Green : held ? UiKit.Yellow : have > 0 ? UiKit.Beige : UiKit.Dim;
                min.text = r.Min.ToString();
                min.color = r.Min > 0 ? UiKit.Orange : UiKit.Dim;
                max.text = r.Max == 0 && !item.CanCraft ? "never" : !item.CanCraft ? "gathered" : r.Max >= 0 ? r.Max.ToString() : off ? "off" : listed ? "list" : "-";
                max.color = r.Max == 0 ? UiKit.Red : item.CanCraft && r.Max >= 0 ? UiKit.Orange : UiKit.Dim;
                if (cross != null) cross.color = r.Max == 0 ? UiKit.Red : UiKit.Dim;
                string neverText = r.Max == 0 ? "Let them make this again" : "Never make this\nVillagers don't make or gather any";
                if (neverTip != null && neverTip.Text != neverText) neverTip.Text = neverText;
                string text = name + (item.Tier >= 0 ? $"\n{BiomeInfo.Names[Mathf.Clamp(item.Tier, 0, BiomeInfo.Names.Length - 1)]}" : "");
                if (off) text += "\nOff: nobody makes it by themselves. Click + under Make up to, or turn on the default crafts.";
                if (listed) text += "\nMade to the amount on a building's own list.";
                if (held) text += "\nVillagers leave these alone until there are more than " + r.Min + ".";
                if (full) text += r.Max == 0 ? "\nVillagers never make or gather it." : "\nCrafters have stopped making it.";
                if (item.CanCraft && r.Max > 0 && r.Max < r.Min) text += "\nThey stop before there are any to use: the maximum is below the minimum.";
                if (place.Targets(out string from).TryGetValue(key, out int target)) text += $"\nStock target {target}, from {from}. Traders sell only what's above it.";
                if (tip.Text != text) tip.Text = text;
            });
        }

        /// <summary>One amount with its - and + buttons. Returns the number between them.</summary>
        private Text Stepper(Transform c, string key, bool max, float x, float h, float w, string what)
        {
            const float bs = 30f;
            float y = (h - bs) / 2f;
            Button less = UiKit.Btn(c, "-", x, y, bs, bs, () => StepStock(key, max, -1), UiKit.SizeBody);
            Button more = UiKit.Btn(c, "+", x + w - bs, y, bs, bs, () => StepStock(key, max, 1), UiKit.SizeBody);
            UiKit.Hint(less, what + "\n1 fewer. Shift: 10, Ctrl: 100" + (max ? ". Below 0: no maximum of your own" : ""));
            UiKit.Hint(more, what + "\n1 more. Shift: 10, Ctrl: 100");
            return UiKit.Label(c, "", x + bs, y, w - 2f * bs, bs, UiKit.SizeBody, TextAnchor.MiddleCenter);
        }

        private bool MayStock()
        {
            if (m_banner == null) return false;
            if (PrivateArea.CheckAccess(m_banner.transform.position, 0f, true, false)) return true;
            Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "You can't change that here (a ward keeps you out)");
            return false;
        }

        private void StepStock(string key, bool max, int sign)
        {
            if (!MayStock()) return;
            StockControl.Request(m_banner, key, max, sign * StockRules.Step(UiKit.Shift, UiKit.Ctrl));
            StockSoon();
        }

        private void NeverStock(string key)
        {
            if (!MayStock()) return;
            StockControl.RequestNever(m_banner, key, StockControl.Max(Place, key) != 0);
            StockSoon();
        }

        private void StockSoon()
        {
            m_refreshAt = 0f; // shown at the next look, or once the stone's owner has written it
            m_stockSoon = Time.time + 1.5f;
        }

        private float m_stockSoon = -1f; // a change is on its way until then: the numbers are read every moment

        /// <summary>The sign that holds a role's list. The brewer's is on the Tavern while there's no Brewery.</summary>
        private static RoleSign ListSign(Settlement place, RoleSign.Role role) =>
            place.SignOf(role) ?? (role == RoleSign.Role.Brewery ? place.SignOf(RoleSign.Role.Tavern) : null);

        /// <summary>The buildings' own lists, one icon each at the right; greyed when no such building has a sign yet.</summary>
        private void BuildingLists(Transform b, Settlement place, float size)
        {
            float x0 = BodyW - s_listRoles.Length * (size + 2f);
            for (int i = 0; i < s_listRoles.Length; i++)
            {
                RoleSign.Role role = s_listRoles[i];
                bool there = ListSign(place, role) != null;
                string what = RoleSign.ListAction(role);
                string hint = $"{RoleSign.RoleName(role)}\n" + (there ? "Open the " + what.ToLowerInvariant() : $"{what}: put up a {RoleSign.RoleName(role)} sign first");
                var ib = new UiKit.IconButton(b, VillagerIcons.Find(BuildingWindow.MenuIcon(role)), RoleSign.RoleName(role), x0 + i * (size + 2f), 0f, size, size, () =>
                {
                    RoleSign sg = ListSign(Place, role);
                    if (sg == null)
                    {
                        Player.m_localPlayer?.Message(MessageHud.MessageType.Center, $"Put up a {RoleSign.RoleName(role)} sign first");
                        return;
                    }
                    Close();
                    if (!(sg.CurrentRole == role ? sg.EditList() : sg.EditMeads())) Player.m_localPlayer?.Message(MessageHud.MessageType.Center, "You can't change that sign here (a ward keeps you out)");
                }, hint, UiKit.SizeSmall - 2);
                ib.Dim(!there);
            }
        }
    }
}
