using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.14.0: a trader villager's stall, in the same Valheim look as the settlement panel. Buying on the left
    /// (what TraderShop.Lines has today, from the ages you've reached), selling on the right (what you carry that
    /// TraderMarket buys, at its falling price), your coins at the top. Using an item on the trader opens it with
    /// that item at the top of the Sell side. If it can't be built, the game's shop window opens instead.
    /// 0.118.0: E on any working trader opens this, their owner too; the owner gets a "Their panel" button for the
    /// trader's own panel. Less text: what a row's line said (how many are left, what the next ones fetch) shows when
    /// you point at the row. Sell 1, Sell 5 and Sell all (up to TraderSellAllLimit). A biome change shows as starting
    /// tomorrow, and does then.
    /// </summary>
    internal class TradeWindow : UiWindow<TradeWindow>
    {
        private const float W = 1080f, H = 720f;
        private const float Pad = 36f;
        private const float Gap = 28f;
        private const float ColW = (W - 2f * Pad - Gap) / 2f;
        private const float ListTop = 146f;
        private const float ListH = H - ListTop - 66f;
        private const float RowH = 70f;
        private const float RowGap = 6f;

        private Villager m_villager;
        private string m_focus;              // the item used on the trader, shown first on the Sell side
        private Text m_coins;
        private Text m_buyNote;
        private Text m_status;
        private RectTransform m_buyList, m_sellList;
        private ScrollRect m_buyScroll, m_sellScroll;
        private float m_tick;
        private int m_invSig;
        private float m_statusUntil;
        private Text m_biome;            // 0.18.0: which biome this trader sells from
        private int m_biomeSeen = -1;
        private int m_fileSeen = -1;

        // ---------- opening and closing ----------

        /// <summary>Opens the stall of a working trader. False when it can't be built (the caller falls back to the game's shop).</summary>
        public static bool Open(Villager v, Player p, string focusPrefab)
        {
            if (v == null || p == null) return false;
            if (Shown != null && Shown.m_villager == v)
            {
                if (!string.IsNullOrEmpty(focusPrefab)) { Shown.m_focus = focusPrefab; Shown.Rebuild(); }
                return true;
            }
            return Show("VLG_TradeWindow", W, H, "trade window", tw => { tw.m_villager = v; tw.m_focus = focusPrefab; }) != null;
        }

        protected override void Build() { BuildFrame(); Rebuild(); }

        protected override bool StillWanted(Player p)
        {
            Villager v = m_villager;
            return v != null && v.IsValid && v.CurrentMode == Villager.Mode.Work && v.Job == Villager.JobType.Trader
                && Vector3.Distance(p.transform.position, v.transform.position) <= 8f;
        }

        protected override void Tick(Player p)
        {
            Villager v = m_villager;
            if (m_status != null && m_statusUntil > 0f && Time.time > m_statusUntil) { m_statusUntil = 0f; ShowHint(); }
            if (Time.time < m_tick) return;
            m_tick = Time.time + 0.5f;
            SetCoins(p);
            // 0.18.0: the biome was changed (here or by its owner elsewhere), or the trader file was edited.
            if (BiomeSig(v) != m_biomeSeen || TraderConfig.Version != m_fileSeen) { Rebuild(); return; }
            // Something picked up or dropped while the window is open: show the new lists, but never mid-click.
            if (InventorySig(p) != m_invSig && !ZInput.GetMouseButton(0)) Rebuild();
        }

        // ---------- frame ----------

        private void BuildFrame()
        {
            Transform t = transform;
            Text title = UiKit.Label(t, $"{m_villager.VName}'s stall", Pad, 22f, 560f, 36f, UiKit.SizeTitle);
            title.color = UiKit.Orange;
            // 0.18.0: the trader's biome, and for their owner a button that steps through the biomes.
            m_biome = UiKit.Label(t, "", Pad, 58f, 380f, 24f, UiKit.SizeSmall);
            m_biome.color = UiKit.Dim;
            Player me = Player.m_localPlayer;
            if (m_villager.IsMine(me))
            {
                Button biome = UiKit.Btn(t, "Change biome", Pad + 390f, 52f, 190f, 34f, NextBiome, UiKit.SizeSmall);
                UiKit.Hint(biome, "Steps through the biomes. The new one starts tomorrow; today they sell what they were set to this morning.");
                // 0.118.0: the shop comes first on E; their own panel is a button away
                Button panel = UiKit.Btn(t, "Their panel", Pad + 590f, 52f, 160f, 34f, OpenPanel, UiKit.SizeSmall);
                UiKit.Hint(panel, $"{m_villager.VName}'s own panel: pack, gear and settings");
            }

            UiKit.Icon(t, UiKit.GameSprite("coins") ?? UiKit.ItemIcon("Coins"), W - Pad - 330f, 30f, 32f);
            m_coins = UiKit.Label(t, "", W - Pad - 290f, 30f, 160f, 32f, UiKit.SizeHeading, TextAnchor.MiddleLeft);
            m_coins.color = UiKit.Yellow;
            UiKit.Btn(t, "Close", W - Pad - 120f, 24f, 120f, 40f, Close);

            UiKit.Divider(t, Pad, 94f, W - 2f * Pad);
            Text buyHead = UiKit.Heading(t, "Buy", Pad, 106f, 120f);
            m_buyNote = UiKit.Label(t, "", Pad + 80f, 110f, ColW - 80f, 26f, UiKit.SizeSmall, TextAnchor.MiddleRight);
            m_buyNote.color = UiKit.Yellow;
            Text sellHead = UiKit.Heading(t, "Sell", Pad + ColW + Gap, 106f, 120f);
            if (sellHead != null)
            {
                sellHead.raycastTarget = true;
                UiKit.Hint(sellHead, "Prices drop as you sell, and recover over a few days");
            }

            m_buyList = UiKit.ScrollArea(t, Pad, ListTop, ColW, ListH, out m_buyScroll);
            m_sellList = UiKit.ScrollArea(t, Pad + ColW + Gap, ListTop, ColW, ListH, out m_sellScroll);

            UiKit.Divider(t, Pad, H - 58f, W - 2f * Pad);
            m_status = UiKit.Label(t, "", Pad, H - 50f, W - 2f * Pad, 28f, UiKit.SizeSmall, TextAnchor.MiddleCenter);
            ShowHint();
        }

        /// <summary>0.118.0: the owner's "Their panel" button: the trader's own panel, in place of the shop.</summary>
        private void OpenPanel()
        {
            Villager v = m_villager;
            Player p = Player.m_localPlayer;
            if (v == null || p == null || !v.IsMine(p)) return;
            Close();
            v.OpenOwnPanel(p);
        }

        private static int BiomeSig(Villager v) => TraderBiomes.Choice(v) * 100 + TraderBiomes.Wanted(v);

        /// <summary>0.18.0: the owner's Biome button: the next biome (after the last, back to where the settlement is).</summary>
        private void NextBiome()
        {
            Player p = Player.m_localPlayer;
            if (p == null || m_villager == null || !m_villager.IsMine(p)) return;
            int next = TraderBiomes.Next(m_villager);
            Orders.Set(p, m_villager, TraderBiomes.K_Biome, next);
            string name = next == 0 ? TraderBiomes.NameOf(TraderBiomes.AutoId(m_villager.Center)) + " (where the settlement is)" : TraderBiomes.Names[next - 1];
            Say($"{m_villager.VName} will sell {name} goods from tomorrow", true);
        }

        private void ShowHint()
        {
            if (m_status == null) return;
            m_status.color = UiKit.Dim;
            m_status.text = "";
        }

        private void Say(string s, bool ok)
        {
            if (m_status == null) return;
            m_status.color = ok ? UiKit.Green : UiKit.Red;
            m_status.text = s;
            m_statusUntil = Time.time + 5f;
        }

        private void SetCoins(Player p)
        {
            if (m_coins != null) m_coins.text = $"{Coins(p)} coins";
        }

        private static int Coins(Player p)
        {
            ItemDrop coin = TraderShop.Drop("Coins");
            return coin != null ? p.GetInventory().CountItems(coin.m_itemData.m_shared.m_name) : 0;
        }

        private static int InventorySig(Player p)
        {
            unchecked
            {
                int h = 17;
                foreach (ItemDrop.ItemData it in p.GetInventory().GetAllItems())
                    h = h * 31 + (it.m_shared.m_name ?? "").GetHashCode() * 7 + it.m_stack + (it.m_equipped ? 1000003 : 0);
                return h;
            }
        }

        // ---------- the two lists ----------

        private void Rebuild()
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            float buyY = m_buyList.anchoredPosition.y, sellY = m_sellList.anchoredPosition.y;
            for (int i = m_buyList.childCount - 1; i >= 0; i--) Destroy(m_buyList.GetChild(i).gameObject);
            for (int i = m_sellList.childCount - 1; i >= 0; i--) Destroy(m_sellList.GetChild(i).gameObject);

            int coins = Coins(p);
            SetCoins(p);
            m_invSig = InventorySig(p);
            float rowW = ColW - 22f;

            // Buy
            m_biomeSeen = BiomeSig(m_villager);
            List<ShopLine> lines = TraderShop.Lines(m_villager, p, out string weekly);
            m_fileSeen = TraderConfig.Version;
            if (m_biome != null)
            {
                m_biome.text = $"{TraderBiomes.Label(m_villager)} goods"
                    + (TraderBiomes.Pending(m_villager, out string later) ? UiKit.Col(UiKit.HexYellow, $", {later} from tomorrow") : "");
                string found = TraderBiomes.FullNote(TraderBiomes.IdOf(m_villager)); // 0.39.0
                m_biome.raycastTarget = found.Length > 0;
                UiKit.Hint(m_biome, found.Length > 0 ? "Sells what you've found. " + found : "");
            }
            m_buyNote.text = weekly.Length > 0 ? $"Item of the week: {weekly}" : "";
            lines = lines.OrderBy(l => l.From == TraderShop.Source.Weekly ? 0 : l.From == TraderShop.Source.Stock ? 1 : 2).ToList();
            if (lines.Count == 0)
            {
                string locked = TraderBiomes.LockedNote(m_villager);
                Empty(m_buyList, rowW, locked.Length > 0 ? locked
                    : $"{m_villager.VName} has nothing to sell right now. The stock refills every morning, and more opens up with each boss you beat.");
            }
            for (int i = 0; i < lines.Count; i++)
                BuyRow(UiKit.Group(m_buyList, 0f, i * (RowH + RowGap), rowW, RowH), lines[i], rowW, coins, p);
            UiKit.SetContentHeight(m_buyList, Mathf.Max(1, lines.Count) * (RowH + RowGap));

            // Sell
            List<TraderMarket.SellLine> sells = TraderMarket.SellLines(p);
            if (!string.IsNullOrEmpty(m_focus))
                sells = sells.OrderBy(s => s.Prefab == m_focus ? 0 : 1).ToList();
            if (sells.Count == 0)
                Empty(m_sellList, rowW, $"You carry nothing {m_villager.VName} buys. They buy what's on the buys list in the trader file, valuables like amber and gems, and trophies.");
            for (int i = 0; i < sells.Count; i++)
                SellRow(UiKit.Group(m_sellList, 0f, i * (RowH + RowGap), rowW, RowH), sells[i], rowW);
            UiKit.SetContentHeight(m_sellList, Mathf.Max(1, sells.Count) * (RowH + RowGap));

            // Keep your place in each list, except when an item was just used on the trader (it's at the top).
            m_buyList.anchoredPosition = new Vector2(m_buyList.anchoredPosition.x, buyY);
            m_sellList.anchoredPosition = new Vector2(m_sellList.anchoredPosition.x, string.IsNullOrEmpty(m_focus) ? sellY : 0f);
        }

        private static void Empty(Transform list, float w, string s)
        {
            Text t = UiKit.Label(list, s, 8f, 10f, w - 16f, RowH * 2f, UiKit.SizeBody);
            t.color = UiKit.Dim;
        }

        private void BuyRow(Transform r, ShopLine line, float w, int coins, Player p)
        {
            Image back = UiKit.Inset(r, 0f, 0f, w, RowH, line.From == TraderShop.Source.Weekly ? 0.55f : 0.38f);
            UiKit.Icon(r, UiKit.ItemIcon(line.Prefab), 10f, 11f, 48f);

            Text name = UiKit.Label(r, line.Stack > 1 ? $"{line.Stack} {line.Name}" : line.Name, 68f, 19f, w - 68f - 210f, 32f, UiKit.SizeBody);
            name.horizontalOverflow = HorizontalWrapMode.Wrap;
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 12;
            name.resizeTextMaxSize = UiKit.SizeBody;

            // 0.118.0: how many are left shows on hover only
            string tag;
            if (line.From == TraderShop.Source.Weekly) tag = $"Item of the week, {line.Left} left this week";
            else if (line.From == TraderShop.Source.Storehouse) tag = $"From the Storehouse, {line.Left} spare";
            else tag = line.Left >= 0 ? $"{line.Left} left today" : "Always in stock";
            back.raycastTarget = true;
            UiKit.Hint(back, tag);
            name.raycastTarget = false;
            if (line.From == TraderShop.Source.Weekly) name.color = UiKit.Yellow;

            bool afford = coins >= line.Price;
            UiKit.Icon(r, UiKit.GameSprite("coin") ?? UiKit.ItemIcon("Coins"), w - 200f, 23f, 24f);
            Text price = UiKit.Label(r, line.Price.ToString(), w - 172f, 19f, 70f, 32f, UiKit.SizeBody, TextAnchor.MiddleLeft);
            price.color = afford ? UiKit.Yellow : UiKit.Red;

            ShopLine captured = line;
            Button b = UiKit.Btn(r, "Buy", w - 98f, 15f, 88f, 40f, () => DoBuy(captured));
            b.interactable = afford;
        }

        private void SellRow(Transform r, TraderMarket.SellLine s, float w)
        {
            bool focused = s.Prefab == m_focus;
            Image back = UiKit.Inset(r, 0f, 0f, w, RowH, focused ? 0.55f : 0.38f);
            UiKit.Icon(r, UiKit.ItemIcon(s.Prefab), 10f, 11f, 48f);

            const float Buttons = 264f;
            Text name = UiKit.Label(r, $"{s.Name} {UiKit.Col(UiKit.HexDim, $"x{s.Carried}")}", 68f, 19f, w - 68f - Buttons, 32f, UiKit.SizeBody);
            name.horizontalOverflow = HorizontalWrapMode.Wrap;
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 12;
            name.resizeTextMaxSize = UiKit.SizeBody;
            if (focused) name.color = UiKit.Orange;
            if (s.AllUnits <= 0) name.color = UiKit.Dim;

            // 0.118.0: what they pay shows on hover only
            string offer = s.AllUnits <= 0 ? $"{m_villager.VName} wants no more for now"
                : $"Next one {Coins(s.OneCoins)}, five for {Coins(s.FiveCoins)}" + (s.AllUnits < s.Carried ? $". They'll take {s.AllUnits} more" : "");
            back.raycastTarget = true;
            UiKit.Hint(back, offer);
            name.raycastTarget = false;

            // 0.61.1: sell 1 or 5, as often as you like; a button only greys out when they won't take any more.
            // 0.118.0: and Sell all, up to TraderSellAllLimit at a time.
            string prefab = s.Prefab;
            int limit = Mathf.Max(1, VillagerConfig.TraderSellAllLimit.Value);
            Button one = UiKit.Btn(r, "Sell 1", w - Buttons + 4f, 15f, 80f, 40f, () => DoSell(prefab, 1));
            one.interactable = s.OneUnits > 0;
            UiKit.Hint(one, s.OneUnits > 0 ? $"For {Coins(s.OneCoins)}" : offer);
            Button five = UiKit.Btn(r, "Sell 5", w - Buttons + 90f, 15f, 80f, 40f, () => DoSell(prefab, 5));
            five.interactable = s.FiveUnits > 0;
            UiKit.Hint(five, s.FiveUnits > 0 ? $"{s.FiveUnits} for {Coins(s.FiveCoins)}" : offer);
            Button all = UiKit.Btn(r, "Sell all", w - Buttons + 176f, 15f, 84f, 40f, () => DoSell(prefab, limit));
            all.interactable = s.AllUnits > 0;
            int allUnits = Mathf.Min(limit, s.AllUnits);
            UiKit.Hint(all, s.AllUnits > 0 ? $"Up to {limit} at a time: {allUnits} now" + (allUnits == s.AllUnits ? $" for {Coins(s.AllCoins)}" : "") : offer);
        }

        private static string Coins(int n) => n <= 0 ? "part of a coin" : $"{n} coin{(n == 1 ? "" : "s")}";

        // ---------- buttons ----------

        private void DoBuy(ShopLine line)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            try
            {
                bool ok = TraderShop.Buy(m_villager, p, line, out string msg);
                Say(ok ? $"{msg}. {m_villager.VName}: Thank you!" : msg, ok);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: buying from the trade window failed: " + e);
                Say("That didn't work (see the log)", false);
            }
            m_focus = null;
            Rebuild();
        }

        private void DoSell(string prefab, int count)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            try
            {
                bool ok = TraderMarket.Sell(m_villager, p, prefab, count, out string msg);
                Say(msg, ok);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: selling from the trade window failed: " + e);
                Say("That didn't work (see the log)", false);
            }
            Rebuild();
        }
    }
}
