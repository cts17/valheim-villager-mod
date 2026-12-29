using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A trader villager's stall: what they sell, what they buy of yours, then, for their owner, which goods they trade in.
    /// Using an item on the trader opens it on the Sell tab with that item picked. If it can't be built, the game's shop
    /// window opens instead.
    /// </summary>
    internal class TradeWindow : KitWindow<TradeWindow>
    {
        private enum Tab { Buy, Sell, Stall }

        private Villager m_v;
        private Tab m_tab;
        // null: the first one. "": none, so a second press of the button can't sell the next item.
        private readonly string[] m_picks = new string[3];
        private int m_buyMany = 1, m_sellMany = -1; // -1: all they'll take
        private List<ShopLine> m_lines;
        private float m_linesAt;

        /// <summary>Opens the stall of a working trader. False when it can't be built (the caller falls back to the game's shop).</summary>
        public static bool Open(Villager v, Player p, string focusPrefab)
        {
            if (v == null || p == null) return false;
            if (v.IsMine(p)) Hugin.Tip(Hugin.Trader);
            if (Shown != null && Shown.m_v == v)
            {
                Shown.Focus(focusPrefab);
                Shown.Redraw();
                return true;
            }
            return Open("VLG_Trade", "trade window", false, w => { w.m_v = v; w.Focus(focusPrefab); }) != null;
        }

        private void Focus(string prefab)
        {
            if (string.IsNullOrEmpty(prefab)) return;
            m_tab = Tab.Sell;
            Pick = prefab;
            m_sellMany = -1;
        }

        protected override bool StillWanted(Player p) =>
            m_v != null && m_v.IsValid && (m_v.IsResident ? TraderShop.OpenNow(m_v, null) : m_v.CurrentMode == Villager.Mode.Work && m_v.Holds(Villager.JobType.Trader)) && Vector3.Distance(p.transform.position, m_v.transform.position) <= 8f;

        protected override void Tick(Player p)
        {
            Approach.WindowOpen(m_v, p); // they stay while you trade
            base.Tick(p);
        }

        private string Pick { get => m_picks[(int)m_tab]; set => m_picks[(int)m_tab] = value; }

        private static int Coins(Player p)
        {
            ItemDrop coin = TraderShop.Drop("Coins");
            return coin != null ? p.GetInventory().CountItems(coin.m_itemData.m_shared.m_name) : 0;
        }

        private static void Say(string s, bool ok) => Player.m_localPlayer?.Message(ok ? MessageHud.MessageType.TopLeft : MessageHud.MessageType.Center, s);

        protected override void Describe(Page page)
        {
            Player p = Player.m_localPlayer;
            bool owner = m_v.IsMine(p);
            if (!owner && m_tab == Tab.Stall) m_tab = Tab.Buy;
            bool resident = m_v.IsResident; // of another mod's village: they only sell
            if (resident) m_tab = Tab.Buy;
            page.Id = m_tab.ToString();
            page.Icon = UiKit.ItemIcon("Coins");
            page.Title = m_v.VName;
            page.Level = Leveling.On ? Leveling.Level(m_v).ToString() : "";
            page.Sub = resident ? "Village goods" : $"{TraderBiomes.NameOf(TraderBiomes.IdOf(m_v))} goods";
            void T(string name, Tab t) => page.Tab(name, m_tab == t, () => { if (m_tab != t) { ClearFind(); m_tab = t; } });
            T("Buy", Tab.Buy);
            if (!resident) T("Sell", Tab.Sell);
            if (owner) T("Stall", Tab.Stall);
            if (m_tab == Tab.Buy) BuyTab(page, p);
            else if (m_tab == Tab.Sell) SellTab(page, p);
            else StallTab(page, p);
            page.PickId = Pick ?? "";
        }

        // ---------- Buy ----------

        private void BuyTab(Page page, Player p)
        {
            page.Find = "Find an item";
            if (m_lines == null || Time.unscaledTime > m_linesAt)
            {
                m_linesAt = Time.unscaledTime + 3f;
                m_lines = TraderShop.Lines(m_v, p, out _).OrderBy(l => l.From == TraderShop.Source.Weekly ? 0 : l.From == TraderShop.Source.Stock ? 1 : 2).ToList();
            }
            int coins = Coins(p);
            List<ShopLine> shown = m_lines.Where(l => Finds(l.Name)).ToList();
            ShopLine at = shown.Find(l => l.Key == Pick) ?? (Pick == "" ? null : shown.FirstOrDefault());
            if (at != null && Pick != at.Key) { Pick = at.Key; m_buyMany = 1; }
            TraderShop.Source? cap = null;
            foreach (ShopLine x in shown)
            {
                ShopLine l = x;
                if (cap != l.From) page.Left.Cap((cap = l.From) == TraderShop.Source.Weekly ? "Item of the week" : l.From == TraderShop.Source.Stock ? "Traders' goods" : "Your surplus");
                Row r = page.Left.Row(UiKit.ItemIcon(l.Prefab), Name(l), "", l.Price.ToString(), l == at, () => { if (Pick != l.Key) { Pick = l.Key; m_buyMany = 1; } });
                r.Star = l.From == TraderShop.Source.Weekly;
                if (coins < l.Price) { r.Grey = true; r.RightColor = KitLook.Bad; }
            }
            Parts b = page.Body, f = page.Foot;
            if (at == null)
            {
                b.Head(page.Icon, m_lines.Count == 0 ? "Nothing today" : shown.Count == 0 ? "No match" : "Buy", "");
                if (m_lines.Count == 0 && !m_v.IsResident) b.Text(TraderBiomes.LockedNote(m_v));
                b.Fact("Coins", coins.ToString());
                return;
            }
            string left = at.From == TraderShop.Source.Weekly ? $"Weekly, {at.Left} left" : at.From == TraderShop.Source.Storehouse ? $"Your surplus, {at.Left} to spare" : at.Left >= 0 ? $"{at.Left} left today" : "Always for sale";
            b.Head(UiKit.ItemIcon(at.Prefab), Name(at), left);
            About(b, at.Drop != null ? at.Drop.m_itemData : UiKit.ItemData(at.Prefab));

            // how many: no more than are left, nor than you can pay for (each one puts the price up a little)
            int top = 0, sum = 0, most = Mathf.Min(at.Left >= 0 ? at.Left : 50, 50);
            var totals = new List<int> { 0 };
            while (top < most && sum + TraderShop.PriceAfter(m_v, at, top) <= coins) { sum += TraderShop.PriceAfter(m_v, at, top); totals.Add(sum); top++; }
            m_buyMany = Mathf.Clamp(m_buyMany, 1, Mathf.Max(1, top));
            int many = m_buyMany, pay = top >= many ? totals[many] : at.Price;
            if (top > 1) b.Amount("How many", many, 1, top, v => m_buyMany = Mathf.RoundToInt(v), v => at.Stack > 1 ? $"{v * at.Stack:0}" : $"{v:0}");
            var c = new Cost { Label = "Cost" };
            c.Needs.Add(new Need { Icon = page.Icon, Name = "Coins", Count = $"{coins} / {pay}", Short = coins < pay });
            b.Add(c);
            if (many > 1 && pay != many * at.Price) b.More("Price rises with each");
            f.Big(top == 0 ? at.Left == 0 ? "None left" : "Too few coins" : $"Buy {many * at.Stack} for {pay}", () => DoBuy(p, at, many), top > 0);
        }

        private static string Name(ShopLine l) => l.Stack > 1 ? $"{l.Name} x{l.Stack}" : l.Name;

        /// <summary>What the game itself says of an item, its numbers left to the item's own tooltip once you have it.</summary>
        private static void About(Parts b, ItemDrop.ItemData d)
        {
            if (d == null) return;
            string about = Loc.Of(d.m_shared.m_description);
            if (!string.IsNullOrEmpty(about) && about[0] != '[') b.Text(about, true);
            ItemDrop.ItemData.SharedData s = d.m_shared;
            if (s.m_food > 0f) b.Fact("Health", $"{s.m_food:0}");
            if (s.m_foodStamina > 0f) b.Fact("Stamina", $"{s.m_foodStamina:0}");
            if (s.m_foodEitr > 0f) b.Fact("Eitr", $"{s.m_foodEitr:0}");
            if (s.m_armor > 0f && d.IsEquipable() && s.m_itemType != ItemDrop.ItemData.ItemType.Shield) b.Fact("Armor", $"{d.GetArmor():0}");
            float hit = d.IsWeapon() ? d.GetDamage().GetTotalDamage() : 0f;
            if (hit > 0f) b.Fact("Damage", $"{hit:0}");
        }

        private void DoBuy(Player p, ShopLine line, int many)
        {
            int got = 0, paid = 0;
            string msg = "";
            bool ok = true;
            var prices = new List<int>();
            for (int i = 0; i < many; i++) prices.Add(TraderShop.PriceAfter(m_v, line, i)); // before the first is booked
            try
            {
                for (int i = 0; i < many && ok; i++)
                {
                    line.Price = prices[i];
                    ok = TraderShop.Buy(m_v, p, line, out msg);
                    if (ok) { got += line.Stack; paid += line.Price; }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: buying from the trade window failed: " + e);
                ok = false;
                msg = "Failed (see the log)";
            }
            if (got > 0) Say($"{got} {line.Name}, -{paid} coin{(paid == 1 ? "" : "s")}", true);
            if (!ok) Say(msg, false);
            m_buyMany = 1;
            m_lines = null;
        }

        // ---------- Sell ----------

        private void SellTab(Page page, Player p)
        {
            page.Find = "Find an item";
            List<TraderMarket.SellLine> all = TraderMarket.SellLines(p);
            List<TraderMarket.SellLine> wants = all.Where(s => s.AllUnits > 0 && Finds(s.Name)).ToList();
            var others = new List<KeyValuePair<string, string>>(); // prefab, why not
            foreach (TraderMarket.SellLine s in all)
                if (s.AllUnits <= 0) others.Add(new KeyValuePair<string, string>(s.Prefab, s.Carried < s.Lot ? $"Sold by {s.Lot}, you have {s.Carried}" : "Full until tomorrow"));
            foreach (ItemDrop.ItemData it in p.GetInventory().GetAllItems())
            {
                string prefab = ItemUtil.PrefabName(it);
                if (prefab == "Coins" || all.Exists(s => s.Prefab == prefab) || others.Exists(o => o.Key == prefab)) continue;
                others.Add(new KeyValuePair<string, string>(prefab, it.m_equipped ? "Worn" : "Not bought here"));
            }
            others = others.Where(o => Finds(UiKit.ItemName(o.Key))).ToList();
            TraderMarket.SellLine at = wants.Find(s => s.Prefab == Pick);
            int no = at == null ? others.FindIndex(o => o.Key == Pick) : -1;
            if (at == null && no < 0 && Pick != "") { at = wants.FirstOrDefault(); if (at != null) { Pick = at.Prefab; m_sellMany = -1; } }

            if (wants.Count > 0) page.Left.Cap("Sell");
            foreach (TraderMarket.SellLine x in wants)
            {
                string prefab = x.Prefab;
                page.Left.Row(UiKit.ItemIcon(prefab), x.Name, "", x.Carried.ToString(), x == at, () => { if (Pick != prefab) { Pick = prefab; m_sellMany = -1; } });
            }
            if (others.Count > 0) page.Left.Cap("Not bought");
            for (int i = 0; i < others.Count; i++)
            {
                string prefab = others[i].Key;
                page.Left.Row(UiKit.ItemIcon(prefab), UiKit.ItemName(prefab), "", "", i == no, () => Pick = prefab).Grey = true;
            }

            Parts b = page.Body, f = page.Foot;
            int coins = Coins(p);
            if (at == null)
            {
                if (no >= 0) { b.Head(UiKit.ItemIcon(others[no].Key), UiKit.ItemName(others[no].Key), others[no].Value); }
                else { b.Head(page.Icon, "Sell", ""); if (wants.Count == 0) b.Text("Nothing to sell"); }
                b.Fact("Coins", coins.ToString());
                return;
            }
            int lot = Mathf.Max(1, at.Lot), top = Mathf.Min(at.AllUnits, Mathf.Max(lot, VillagerConfig.TraderSellAllLimit.Value));
            top -= top % lot;
            int many = m_sellMany < 0 ? top : Mathf.Clamp(m_sellMany - m_sellMany % lot, lot, top);
            int units = TraderMarket.QuoteFor(p, at.Prefab, many, out int get);
            b.Head(UiKit.ItemIcon(at.Prefab), at.Name, $"Have {at.Carried}");
            b.Fact("Room", at.Room.ToString());
            if (lot > 1) b.Fact("Lot", lot.ToString());
            b.More($"+{TraderMarket.RoomPerDay} room a day");
            if (top > lot) b.Amount("How many", many, lot, top, v => m_sellMany = Mathf.RoundToInt(v), null, lot);
            var c = new Cost { Label = "Pay" };
            c.Needs.Add(new Need { Icon = page.Icon, Name = "Coins", Count = get > 0 ? get.ToString() : "Part of one" });
            b.Add(c);
            b.Fact(lot > 1 ? $"The next {lot}" : "The next one", at.OneCoins > 0 ? at.OneCoins.ToString() : "Part of a coin");
            if (at.Dropped) b.Fact("Price", "Lowered by sales", KitLook.Needs);
            b.Fact("Coins", coins.ToString());
            string key = at.Prefab;
            f.Big(get > 0 ? $"Sell {units} for {get}" : $"Sell {units}", () => DoSell(p, key, many), units > 0);
        }

        private void DoSell(Player p, string prefab, int many)
        {
            try
            {
                bool ok = TraderMarket.Sell(m_v, p, prefab, many, out string msg);
                Say(msg, ok);
                if (ok) Pick = "";
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: selling from the trade window failed: " + e);
                Say("Failed (see the log)", false);
            }
            m_sellMany = -1;
        }

        // ---------- The stall ----------

        /// <summary>The goods of one biome, for whoever hired them to choose. 0 is where the settlement stands.</summary>
        private void StallTab(Page page, Player p)
        {
            int want = TraderBiomes.Wanted(m_v), now = TraderBiomes.Choice(m_v);
            Pick = want.ToString();
            page.Left.Cap("Biome");
            for (int i = 0; i <= TraderBiomes.Ids.Length; i++)
            {
                int n = i;
                string id = n == 0 ? TraderBiomes.AutoId(m_v.Center) : TraderBiomes.Ids[n - 1];
                page.Left.Row(Trophy(id), n == 0 ? "Auto" : TraderBiomes.Names[n - 1], "", n == now ? "Today" : n == want ? "Tomorrow" : "", n == want, () =>
                {
                    if (TraderBiomes.Wanted(m_v) != n) Orders.Set(p, m_v, TraderBiomes.K_Biome, n);
                }).RightColor = n == want && n != now ? KitLook.Needs : (Color?)null;
            }
            string at = want == 0 ? TraderBiomes.AutoId(m_v.Center) : TraderBiomes.Ids[want - 1];
            Parts b = page.Body;
            b.Head(Trophy(at), $"{TraderBiomes.NameOf(at)} goods", want == now ? "For sale today" : "From tomorrow");
            b.More("Changes at dawn");
            List<VillagerConfig.StockLine> all = TraderBiomes.Lines(at), open = all.Where(l => TraderBiomes.Open(l, p)).ToList();
            if (open.Count > 0)
            {
                foreach (VillagerConfig.StockLine l in open.Take(8)) b.Row(UiKit.ItemIcon(l.Prefab), UiKit.ItemName(l.Prefab), "", l.Price.ToString(), false, null);
                if (open.Count > 8) b.Text($"+{open.Count - 8}", true);
            }
            if (open.Count < all.Count) { b.Fact("Still to come", (all.Count - open.Count).ToString()); b.More(TraderBiomes.FullNote(at)); }
            page.Foot.Small("Open", () => { Villager v = m_v; Close(); v.OpenOwnPanel(p); });
        }

        /// <summary>The trophy of a biome's boss. The Deep North has none yet, and shows the last one.</summary>
        private static Sprite Trophy(string id)
        {
            int i = Array.IndexOf(BiomeInfo.Ids, id);
            return VillagerIcons.Find(BiomeInfo.BossTrophies[Mathf.Clamp(i, 0, BiomeInfo.BossTrophies.Length - 1)] + "|TrophyEikthyr");
        }
    }
}
