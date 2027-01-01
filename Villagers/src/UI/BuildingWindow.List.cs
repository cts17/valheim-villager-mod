using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A building's list: the Tavern's menu, the brewer's meads, the smith's or tanner's armory, the Market's goods, the
    /// Storehouse's amounts wanted. Each click makes its one change to the list as the sign has it then, so two players at
    /// the same list don't undo each other.
    /// </summary>
    internal partial class BuildingWindow
    {
        private RoleSign.Role m_list;
        private List<KeepEntry> m_entries;
        private float m_entriesAt;

        /// <summary>One line of the list: one item, or a whole armor set.</summary>
        private class Stocked
        {
            public string Id, Name, Status;
            public List<KeepEntry> Items = new List<KeepEntry>();
            public Color Color;
            public bool On, Set;
            public int Now, Amount;
        }

        private Dictionary<string, int> Kept() =>
            m_list == RoleSign.Role.Storehouse ? new Dictionary<string, int>(m_sign.ListOrDefault(), StringComparer.OrdinalIgnoreCase) : VillagerConfig.ParseTargets(m_sign.ListText(m_list));

        private void Change(Action<Dictionary<string, int>> change)
        {
            Dictionary<string, int> now = Kept();
            change(now);
            if (!m_sign.SetList(now, m_list)) Say(Ward);
        }

        private bool Market => m_list == RoleSign.Role.Market;
        private bool Store => m_list == RoleSign.Role.Storehouse;

        private void ListTab(Page page, RoleSign.Role list)
        {
            if (m_list != list) { m_list = list; m_entries = null; }
            Settlement place = TableMeals.PlaceOf(m_sign);
            if (RoleSign.IsArmory(list) && !Tree.Has(m_banner, Armory.Choice)) page.Mid.Text(UiKit.Col(KitLook.HexNeeds, Tree.Says(Armory.Choice)));
            Dictionary<string, int> kept = Kept(), all = place.Stock(), stock = RoleSign.IsArmory(list) ? KeepLists.ArmoryStock(place) : all;
            if (m_entries == null || Time.unscaledTime >= m_entriesAt) { m_entriesAt = Time.unscaledTime + 5f; m_entries = Entries(place, kept, all); }
            Dictionary<string, int> have = Market || Store ? all : CraftUtil.Available(place, Me.GetInventory());
            var lines = new List<Stocked>();
            foreach (KeepEntry e in m_entries)
            {
                bool set = RoleSign.IsArmory(list) && e.Group.EndsWith(" set", StringComparison.Ordinal);
                Stocked l = set ? lines.Find(x => x.Set && x.Id == e.Group) : null;
                if (l == null) lines.Add(l = new Stocked { Id = set ? e.Group : e.Prefab, Name = set ? e.Group.Substring(0, e.Group.Length - 4) + " armor" : e.Name, Set = set, On = true, Now = int.MaxValue, Amount = int.MaxValue, Color = UiKit.Green });
                l.Items.Add(e);
                bool on = kept.TryGetValue(e.Prefab, out int amount);
                stock.TryGetValue(e.Prefab, out int now);
                string status = "";
                Color c = UiKit.Green;
                if (!Store) status = KeepLists.Status(e, place, list, m_sign.transform.position, have, all, out c);
                if (l.Status == null || (l.Color == UiKit.Green && c != UiKit.Green) || c == UiKit.Red) { l.Status = status; l.Color = c; }
                l.On &= on;
                l.Now = Mathf.Min(l.Now, now);
                l.Amount = Mathf.Min(l.Amount, on ? amount : 0);
            }

            page.Find = "Find an item";
            List<Stocked> shown = lines.Where(l => Finds(l.Name) || l.Items.Exists(i => Finds(i.Name))).ToList();
            List<Stocked> on1 = shown.Where(l => l.On).ToList(), can = shown.Where(l => !l.On && l.Color == UiKit.Green).ToList(), not = shown.Where(l => !l.On && l.Color == UiKit.Yellow).ToList(), never = shown.Where(l => !l.On && l.Color != UiKit.Green && l.Color != UiKit.Yellow).ToList();
            Stocked at = shown.Find(l => l.Id == Pick) ?? on1.FirstOrDefault() ?? can.FirstOrDefault() ?? shown.FirstOrDefault();
            Pick = at?.Id;
            Rows(page.Left, OnName, on1, at);
            Rows(page.Left, Market || Store ? "In stock" : "Ready", can, at);
            Rows(page.Left, Market ? "None in stock" : "Short", not, at);
            Rows(page.Left, "No station", never, at);
            if (lines.Count == 0) page.Left.Text(Nothing);
            else if (shown.Count == 0) page.Left.Text("No match", true);
            Parts b = page.Body, f = page.Foot;
            if (at == null) { b.Head(VillagerIcons.Building(list), OnName, ""); b.More(How); return; }
            ItemBody(b, f, at, place, stock);
        }

        private string OnName => m_list == RoleSign.Role.Tavern ? "On the menu" : m_list == RoleSign.Role.Apothecary ? "To brew" : Market ? "For sale" : Store ? "Wanted" : "Kept in stock";

        private string Nothing
        {
            get
            {
                switch (m_list)
                {
                    case RoleSign.Role.Tavern: return "No recipes yet";
                    case RoleSign.Role.Apothecary: return "No recipes yet";
                    case RoleSign.Role.Market: return "Nothing to sell";
                    case RoleSign.Role.Storehouse: return "No goods yet";
                    default: return "No recipes yet";
                }
            }
        }

        private string How
        {
            get
            {
                switch (m_list)
                {
                    case RoleSign.Role.Tavern: return "Only these get cooked. Empty: home dishes if Auto-craft is on";
                    case RoleSign.Role.Apothecary: return "Only these get brewed. Empty: beers if Auto-craft is on.\nCooks brew beer in the Tavern, Apothecaries brew meads here, Brewers brew both";
                    case RoleSign.Role.Market: return "Sold to players. Empty: sells the surplus";
                    case RoleSign.Role.Storehouse: return "How many to hold. Traders leave these alone";
                    default: return "Made after requests. Villagers swap up from here";
                }
            }
        }

        private List<KeepEntry> Entries(Settlement place, Dictionary<string, int> kept, Dictionary<string, int> all)
        {
            switch (m_list)
            {
                case RoleSign.Role.Tavern: return KeepLists.Menu(Me);
                case RoleSign.Role.Apothecary: return KeepLists.Meads(Me);
                case RoleSign.Role.Market: return KeepLists.MarketGoods(place, kept.Keys);
                case RoleSign.Role.Storehouse:
                    return kept.Keys.Concat(all.Keys).Distinct(StringComparer.OrdinalIgnoreCase)
                        .Select(k => new KeepEntry { Prefab = k, Name = k == "AnyMeat" ? "Any meat" : k == "AnyFish" ? "Any fish" : UiKit.ItemName(k) }).OrderBy(e => e.Name, StringComparer.CurrentCulture).ToList();
                default: return KeepLists.Armory(Me, m_list == RoleSign.Role.Tannery);
            }
        }

        private void Rows(Parts p, string cap, List<Stocked> lines, Stocked at)
        {
            if (lines.Count == 0) return;
            p.Cap(cap);
            foreach (Stocked x in lines)
            {
                Stocked l = x;
                string right = l.On ? Market ? l.Amount > 0 ? $"keep {l.Amount}" : "All" : $"{Few(l.Now)} / {Few(l.Amount)}" : l.Now > 0 ? Few(l.Now) : "";
                Row r = p.Row(Picture(l), l.Name, "", right, l == at, () => Pick = l.Id);
                if (l.On && !Market) r.RightColor = l.Now >= l.Amount ? KitLook.Good : KitLook.Needs;
            }
        }

        private static string Few(int n) => n >= 10000 ? $"{n / 1000}k" : n.ToString();

        private static Sprite Picture(Stocked l)
        {
            KeepEntry e = l.Items.Find(i => i.Prefab.EndsWith("Chest", StringComparison.Ordinal)) ?? l.Items[0];
            return e.Prefab == "AnyMeat" ? UiKit.ItemIcon("RawMeat") : e.Prefab == "AnyFish" ? UiKit.ItemIcon("FishRaw") : UiKit.ItemIcon(e.Prefab);
        }

        private void ItemBody(Parts b, Parts f, Stocked l, Settlement place, Dictionary<string, int> stock)
        {
            KeepEntry e = l.Items[0];
            string held = l.Set ? $"{l.Now} set{(l.Now == 1 ? "" : "s")}" : $"{l.Now} in stock";
            b.Head(Picture(l), l.Name, held);
            if (!Market && !string.IsNullOrEmpty(l.Status)) b.Text(UiKit.Col(l.Color == UiKit.Green ? KitLook.HexGood : l.Color == UiKit.Yellow ? KitLook.HexNeeds : KitLook.HexBad, VillagerPanel.Sure(l.Status) + "."));
            if (l.Set)
            {
                Dictionary<string, int> kept = Kept();
                foreach (KeepEntry x in l.Items)
                {
                    KeepEntry i = x;
                    stock.TryGetValue(i.Prefab, out int n);
                    bool on = kept.ContainsKey(i.Prefab);
                    b.Row(UiKit.ItemIcon(i.Prefab), i.Name, "", n.ToString(), on, () => Change(d => { if (!d.Remove(i.Prefab)) d[i.Prefab] = l.Amount > 0 ? l.Amount : KeepLists.DefaultAmount(m_list); }));
                }
            }
            else Stats(b, e);
            Recipe r = e.Recipe ?? (e.RawPrefab != null ? CraftUtil.RecipeFor(e.RawPrefab) ?? HomeFoods.HandRecipe(e.RawPrefab) : null);
            if (l.Set) b.Add(SetCost(l, place));
            else if (r != null && !Market && !Store) b.Add(SettlementPanel.CostOf(r, place, e.Recipe != null ? "Made from" : "For the base"));
            if (l.On)
            {
                int max = Mathf.Max(m_list == RoleSign.Role.Market || Store ? 100 : RoleSign.IsArmory(m_list) ? 10 : 50, l.Amount);
                string label = Market ? "Keep" : Store ? "Want" : l.Set ? "Sets" : "Max";
                b.Space(4f);
                Amount a = b.Amount(label, l.Amount, KeepLists.MinAmount(m_list), max, v => Change(d => { foreach (KeepEntry i in l.Items) if (l.Set || d.ContainsKey(i.Prefab)) d[i.Prefab] = Mathf.RoundToInt(v); }), v => Market && v < 1f ? "None" : $"{v:0}", KeepLists.Step(m_list));
                a.Typed = 9999f;
                int stop = Market || Store || l.Set ? -1 : StockControl.Max(place, e.Prefab);
                if (stop >= 0 && stop < l.Amount) b.Text(UiKit.Col(KitLook.HexNeeds, stop == 0 ? "Off on the Stock tab" : $"Stock tab max: {stop}"));
                f.Big("Remove", () => Change(d => { foreach (KeepEntry i in l.Items) d.Remove(i.Prefab); }));
            }
            else
                f.Big(l.Set ? "Add set" : "Add",
                    () => Change(d => { foreach (KeepEntry i in l.Items) if (!d.ContainsKey(i.Prefab)) d[i.Prefab] = Store ? 20 : KeepLists.DefaultAmount(m_list); }));
            b.More(How);
        }

        /// <summary>What a food gives, what a mead does, what a piece of gear is for.</summary>
        private static void Stats(Parts b, KeepEntry e)
        {
            ItemDrop.ItemData d = UiKit.ItemData(e.Prefab);
            if (d == null) return;
            ItemDrop.ItemData.SharedData s = d.m_shared;
            if (s.m_food > 0f || s.m_foodStamina > 0f)
            {
                var gives = new List<string>();
                if (s.m_food > 0f) gives.Add($"{s.m_food:0} health");
                if (s.m_foodStamina > 0f) gives.Add($"{s.m_foodStamina:0} stamina");
                if (s.m_foodEitr > 0f) gives.Add($"{s.m_foodEitr:0} eitr");
                b.Text(VillagerPanel.Sure(string.Join(", ", gives)) + $", {s.m_foodBurnTime / 60f:0} min");
            }
            else if (s.m_armor > 0f && s.m_itemType != ItemDrop.ItemData.ItemType.Shield) b.Fact("Armor", $"{s.m_armor:0}");
            else if (!string.IsNullOrEmpty(e.Detail)) b.Text(VillagerPanel.Sure(e.Detail) + ".", true);
        }

        private static Cost SetCost(Stocked l, Settlement place)
        {
            var sum = new Dictionary<string, int>();
            foreach (KeepEntry e in l.Items)
                if (e.Recipe != null)
                    foreach (Piece.Requirement q in e.Recipe.m_resources)
                    {
                        if (!CraftUtil.Paid(q) || q.GetAmount(1) <= 0) continue;
                        string k = q.m_resItem.gameObject.name;
                        sum.TryGetValue(k, out int n);
                        sum[k] = n + q.GetAmount(1);
                    }
            var c = new Cost { Label = "Next set" };
            Dictionary<string, int> stock = place.Stock();
            foreach (KeyValuePair<string, int> kv in sum)
            {
                stock.TryGetValue(kv.Key, out int have);
                c.Needs.Add(new Need { Icon = UiKit.ItemIcon(kv.Key), Name = UiKit.ItemName(kv.Key), Count = $"{Few(have)} / {kv.Value}", Short = have < kv.Value });
            }
            return c;
        }
    }
}
