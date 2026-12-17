using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.14.0: a trader villager's stall. Using an item on the trader opens it on the Sell tab with that item picked.
    /// If it can't be built, the game's shop window opens instead.
    /// 0.118.0: E on any working trader opens this, their owner too; the owner gets a button for the trader's own panel.
    /// 0.121.0: laid out like the game's crafting window. Two icon tabs, Buy and Sell. Buy is a list of item slots with
    /// their price; Sell is a grid of the item slots you carry that the trader buys. Click one and the pane on the right
    /// shows it large with one Buy button, or minus and plus (Shift with plus for all they'll take) and a Sell button.
    /// What used to be text (how many are left, the item of the week, prices dropping) is a corner mark on the slot and
    /// its tooltip. What happened shows in the game's message corner. Esc closes it.
    /// </summary>
    internal class TradeWindow : UiWindow<TradeWindow>
    {
        private const float W = 880f, H = 600f;
        private const float Pad = 28f;
        private const float BodyTop = 118f;
        private const float BodyH = H - BodyTop - 62f;
        private const float ListW = 500f;
        private const float PaneX = Pad + ListW + 20f;
        private const float PaneW = W - Pad - PaneX;
        private const float RowH = 58f, RowGap = 4f;
        private const float Cell = 64f, CellGap = 8f;
        private const int Cols = 6;

        private Villager m_villager;
        private string m_focus;              // the item used on the trader, picked on the Sell tab
        private bool m_selling;
        private string m_pickBuy, m_pickSell; // the picked line's key / prefab
        private int m_amount = 1;
        private Text m_coins;
        private Button m_buyTab, m_sellTab;
        private UiKit.IconButton m_biomeBtn;
        private RectTransform m_list;
        private ScrollRect m_scroll;
        private Transform m_pane;
        private float m_tick;
        private int m_invSig;
        private int m_biomeSeen = -1;
        private int m_fileSeen = -1;
        private List<ShopLine> m_lines = new List<ShopLine>();
        private List<TraderMarket.SellLine> m_sells = new List<TraderMarket.SellLine>();
        private int m_coinCount;

        // ---------- opening and closing ----------

        /// <summary>Opens the stall of a working trader. False when it can't be built (the caller falls back to the game's shop).</summary>
        public static bool Open(Villager v, Player p, string focusPrefab)
        {
            if (v == null || p == null) return false;
            if (Shown != null && Shown.m_villager == v)
            {
                if (!string.IsNullOrEmpty(focusPrefab)) { Shown.Focus(focusPrefab); Shown.Rebuild(); }
                return true;
            }
            return Show("VLG_TradeWindow", W, H, "trade window", tw => { tw.m_villager = v; tw.Focus(focusPrefab); }) != null;
        }

        private void Focus(string prefab)
        {
            m_focus = prefab;
            if (string.IsNullOrEmpty(prefab)) return;
            m_selling = true;
            m_pickSell = prefab;
            m_amount = 1;
        }

        protected override void Build() { BuildFrame(); Rebuild(); }

        protected override bool StillWanted(Player p)
        {
            Villager v = m_villager;
            return v != null && v.IsValid && v.CurrentMode == Villager.Mode.Work && v.Job == Villager.JobType.Trader
                && Vector3.Distance(p.transform.position, v.transform.position) <= 8f;
        }

        protected override void OnHide() => HoverHint.Hide();

        protected override void Tick(Player p)
        {
            Villager v = m_villager;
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
            UiKit.Title(t, m_villager.VName, Pad, 18f, W - 2f * Pad - 110f);

            // 0.18.0: for their owner, a button that steps through the biomes, and (0.118.0) one for their own panel.
            Player me = Player.m_localPlayer;
            if (m_villager.IsMine(me))
            {
                m_biomeBtn = new UiKit.IconButton(t, VillagerIcons.Find("BeechSeeds|PineCone|Wood"), "Biome", W - Pad - 96f, 18f, 44f, 40f, NextBiome, "", UiKit.SizeSmall);
                UiKit.IconBtn(t, "HelmetLeather|TrophyBoar", "Panel", W - Pad - 46f, 18f, 44f, 40f, OpenPanel,
                    $"{m_villager.VName}'s panel\nPack, gear and settings");
            }

            m_buyTab = UiKit.IconTab(t, VillagerIcons.Find("Coins"), "Buy", Pad, 66f, 64f, 44f, () => SwitchTab(false));
            m_sellTab = UiKit.IconTab(t, VillagerIcons.Find("Amber|Ruby|SilverNecklace"), "Sell", Pad + 70f, 66f, 64f, 44f, () => SwitchTab(true),
                "Sell\nPrices drop as you sell, and recover over a few days");

            m_list = UiKit.ScrollArea(t, Pad, BodyTop, ListW, BodyH, out m_scroll);

            // Your coins, bottom right, as the game's shop shows them.
            Image coin = UiKit.Icon(t, UiKit.ItemIcon("Coins") ?? UiKit.GameSprite("coins"), W - Pad - 130f, H - 50f, 32f);
            coin.raycastTarget = true;
            UiKit.Hint(coin, "Your coins");
            m_coins = UiKit.Label(t, "", W - Pad - 92f, H - 50f, 92f, 32f, UiKit.SizeHeading, TextAnchor.MiddleLeft);
            m_coins.color = UiKit.Yellow;
        }

        private void SwitchTab(bool selling)
        {
            if (m_selling == selling) return;
            m_selling = selling;
            m_amount = 1;
            m_list.anchoredPosition = new Vector2(m_list.anchoredPosition.x, 0f);
            Rebuild();
        }

        /// <summary>0.118.0: the owner's panel button: the trader's own panel, in place of the shop.</summary>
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
            string name = next == 0 ? TraderBiomes.NameOf(TraderBiomes.AutoId(m_villager.Center)) : TraderBiomes.Names[next - 1];
            Say($"{m_villager.VName} sells {name} goods from tomorrow", true);
        }

        /// <summary>0.121.0: what happened, in the game's message corner (a refusal in the middle of the screen).</summary>
        private static void Say(string s, bool ok)
        {
            Player p = Player.m_localPlayer;
            if (p != null && !string.IsNullOrEmpty(s)) p.Message(ok ? MessageHud.MessageType.TopLeft : MessageHud.MessageType.Center, s);
        }

        private void SetCoins(Player p)
        {
            m_coinCount = Coins(p);
            if (m_coins != null) m_coins.text = m_coinCount.ToString();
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

        private static string CoinsText(int n) => n <= 0 ? "part of a coin" : $"{n} coin{(n == 1 ? "" : "s")}";

        // ---------- the list and the pane ----------

        private void Rebuild()
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            float listY = m_list.anchoredPosition.y;
            for (int i = m_list.childCount - 1; i >= 0; i--) Destroy(m_list.GetChild(i).gameObject);
            SetCoins(p);
            m_invSig = InventorySig(p);
            UiKit.SetTabSelected(m_buyTab, !m_selling);
            UiKit.SetTabSelected(m_sellTab, m_selling);

            m_biomeSeen = BiomeSig(m_villager);
            m_lines = TraderShop.Lines(m_villager, p, out _)
                .OrderBy(l => l.From == TraderShop.Source.Weekly ? 0 : l.From == TraderShop.Source.Stock ? 1 : 2).ToList();
            m_fileSeen = TraderConfig.Version;
            m_sells = TraderMarket.SellLines(p);
            if (!string.IsNullOrEmpty(m_focus)) m_sells = m_sells.OrderBy(s => s.Prefab == m_focus ? 0 : 1).ToList();
            BiomeHint();

            if (m_selling) SellGrid();
            else BuyList();
            m_list.anchoredPosition = new Vector2(m_list.anchoredPosition.x, string.IsNullOrEmpty(m_focus) ? listY : 0f);
            Pane(p);
        }

        /// <summary>The owner's biome button says on hover which biome's goods they sell, and any change waiting for tomorrow.</summary>
        private void BiomeHint()
        {
            if (m_biomeBtn == null) return;
            string text = "Click to change biome. The new goods start tomorrow.";
            if (TraderBiomes.Pending(m_villager, out string later)) text = $"{later} from tomorrow. Click to change again.";
            string found = TraderBiomes.FullNote(TraderBiomes.IdOf(m_villager)); // 0.39.0
            if (found.Length > 0) text += "\n" + found;
            m_biomeBtn.Hint.Text = $"{TraderBiomes.Label(m_villager)} goods\n{text}";
        }

        private void BuyList()
        {
            float rowW = ListW - 22f;
            if (m_lines.Count == 0)
            {
                string locked = TraderBiomes.LockedNote(m_villager);
                Empty(locked.Length > 0 ? locked : "Nothing for sale today");
            }
            if (m_lines.Count > 0 && (m_pickBuy == null || m_lines.All(l => l.Key != m_pickBuy))) m_pickBuy = m_lines[0].Key;
            for (int i = 0; i < m_lines.Count; i++)
                BuyRow(UiKit.Group(m_list, 0f, i * (RowH + RowGap), rowW, RowH), m_lines[i], rowW);
            UiKit.SetContentHeight(m_list, Mathf.Max(1, m_lines.Count) * (RowH + RowGap));
        }

        private void Empty(string s)
        {
            Text t = UiKit.Label(m_list, s, 8f, 10f, ListW - 40f, RowH * 2f, UiKit.SizeBody);
            t.color = UiKit.Dim;
        }

        private void BuyRow(Transform r, ShopLine line, float w)
        {
            bool picked = line.Key == m_pickBuy;
            bool weekly = line.From == TraderShop.Source.Weekly;
            Image back = UiKit.Inset(r, 0f, 0f, w, RowH, picked ? 0.7f : 0.35f);
            if (picked) back.color = new Color(UiKit.Orange.r * 0.45f, UiKit.Orange.g * 0.35f, 0.05f, 0.85f);
            back.raycastTarget = true;
            string key = line.Key;
            Clicks(back.gameObject, () => { m_pickBuy = key; Rebuild(); });
            Transform rb = back.transform; // everything on the row is on its back, so a click anywhere picks it

            GameSlot slot = GameSlot.Make(rb, 5f, 5f, 48f);
            slot.SetItem(UiKit.ItemIcon(line.Prefab), line.Stack > 1 ? line.Stack.ToString() : "", "", -1f, Color.white);
            slot.Frame.raycastTarget = false;
            if (weekly) slot.Corner(UiKit.Ring(0f), 0, UiKit.Yellow);
            else if (line.From == TraderShop.Source.Storehouse) slot.Corner(VillagerIcons.Find("piece:piece_chest_wood|piece:piece_chest"), 0, Color.white);

            Text name = UiKit.Label(rb, line.Name, 62f, 0f, w - 62f - 96f, RowH, UiKit.SizeBody, TextAnchor.MiddleLeft);
            name.color = weekly ? UiKit.Yellow : picked ? UiKit.Orange : UiKit.Beige;

            UiKit.Icon(rb, UiKit.ItemIcon("Coins") ?? UiKit.GameSprite("coin"), w - 88f, (RowH - 24f) / 2f, 24f).raycastTarget = false;
            Text price = UiKit.Label(rb, line.Price.ToString(), w - 60f, 0f, 56f, RowH, UiKit.SizeBody, TextAnchor.MiddleLeft);
            price.color = m_coinCount >= line.Price ? UiKit.Yellow : UiKit.Red;

            // How many are left, and where it comes from: on hover, under the item's own stats.
            string tag;
            if (weekly) tag = $"Item of the week, {line.Left} left this week";
            else if (line.From == TraderShop.Source.Storehouse) tag = $"From the storehouse, {line.Left} spare";
            else tag = line.Left >= 0 ? $"{line.Left} left today" : "Always in stock";
            ItemDrop.ItemData data = line.Drop != null ? line.Drop.m_itemData : UiKit.ItemData(line.Prefab);
            string stats = "";
            try { stats = data != null ? data.GetTooltip() : ""; } catch { }
            UiKit.Hint(back, $"{line.Name}\n{(stats.Length > 0 ? stats + "\n\n" : "")}{tag}");
        }

        private void SellGrid()
        {
            if (m_sells.Count == 0) { Empty($"You carry nothing {m_villager.VName} buys"); UiKit.SetContentHeight(m_list, RowH * 2f); return; }
            if (m_pickSell == null || m_sells.All(s => s.Prefab != m_pickSell)) { m_pickSell = m_sells[0].Prefab; m_amount = 1; }
            for (int i = 0; i < m_sells.Count; i++)
            {
                TraderMarket.SellLine s = m_sells[i];
                float x = (i % Cols) * (Cell + CellGap), y = (i / Cols) * (Cell + CellGap);
                GameSlot slot = GameSlot.Make(m_list, x + 2f, y + 2f, Cell);
                slot.SetItem(UiKit.ItemIcon(s.Prefab), s.Carried.ToString(), "", -1f, Color.white);
                bool none = s.AllUnits <= 0;
                slot.Dim(none);
                slot.Select(s.Prefab == m_pickSell);
                if (s.Dropped) slot.Corner(UiKit.Ring(0f), 1, none ? UiKit.Dim : UiKit.Red);
                string offer = none ? $"{m_villager.VName} wants no more for now"
                    : $"Next one: {CoinsText(s.OneCoins)}\nFive for {CoinsText(s.FiveCoins)}"
                      + (s.AllUnits < s.Carried ? $"\nThey'll take {s.AllUnits} more" : "")
                      + (s.Dropped ? "\nThe price is down from earlier sales" : "");
                slot.Tip(s.Name, offer);
                string prefab = s.Prefab;
                slot.OnClick(b => { if (b != PointerEventData.InputButton.Left) return; if (m_pickSell != prefab) { m_pickSell = prefab; m_amount = 1; } m_focus = null; Rebuild(); });
            }
            int rows = (m_sells.Count + Cols - 1) / Cols;
            UiKit.SetContentHeight(m_list, rows * (Cell + CellGap) + 4f);
        }

        /// <summary>The pane on the right: the picked item large, and Buy, or the amount to sell and Sell.</summary>
        private void Pane(Player p)
        {
            if (m_pane != null) Destroy(m_pane.gameObject);
            Image box = UiKit.Inset(transform, PaneX, BodyTop, PaneW, BodyH, 0.35f);
            box.name = "pane";
            m_pane = box.transform;
            Transform t = m_pane;
            const float big = 84f;

            ShopLine line = m_selling ? null : m_lines.FirstOrDefault(l => l.Key == m_pickBuy);
            TraderMarket.SellLine sell = m_selling ? m_sells.FirstOrDefault(s => s.Prefab == m_pickSell) : null;
            if (line == null && sell == null) return;

            string prefab = line != null ? line.Prefab : sell.Prefab;
            ItemDrop.ItemData data = line != null && line.Drop != null ? line.Drop.m_itemData : UiKit.ItemData(prefab);
            GameSlot slot = GameSlot.Make(t, (PaneW - big) / 2f, 18f, big);
            slot.SetItem(UiKit.ItemIcon(prefab), line != null && line.Stack > 1 ? line.Stack.ToString() : sell != null ? sell.Carried.ToString() : "", "", -1f, Color.white);
            slot.TipItem(data, "");

            Text name = UiKit.Label(t, line != null ? line.Name : sell.Name, 12f, 112f, PaneW - 24f, 30f, UiKit.SizeHeading, TextAnchor.MiddleCenter);
            name.color = UiKit.Orange;
            Text blurb = UiKit.Label(t, UiKit.ItemBlurb(data), 16f, 146f, PaneW - 32f, 66f, UiKit.SizeSmall, TextAnchor.UpperCenter);
            blurb.color = UiKit.Dim;

            if (line != null) BuyPane(t, line);
            else SellPane(t, p, sell);
        }

        private void BuyPane(Transform t, ShopLine line)
        {
            bool afford = m_coinCount >= line.Price;
            CoinRow(t, 236f, line.Price, afford ? UiKit.Yellow : UiKit.Red);
            ShopLine captured = line;
            Button b = UiKit.Btn(t, "Buy", (PaneW - 160f) / 2f, BodyH - 66f, 160f, 46f, () => DoBuy(captured), UiKit.SizeHeading);
            b.interactable = afford && line.Left != 0;
            if (!afford) UiKit.Hint(b, $"You need {line.Price} coins");
        }

        private void SellPane(Transform t, Player p, TraderMarket.SellLine s)
        {
            int max = Mathf.Max(0, s.AllUnits);
            m_amount = Mathf.Clamp(m_amount, max > 0 ? 1 : 0, max);
            float y = 222f, bw = 42f, aw = 70f;
            float x0 = (PaneW - (2f * bw + aw + 16f)) / 2f;
            Button minus = UiKit.Btn(t, "-", x0, y, bw, 40f, () => Step(-1, max), UiKit.SizeHeading);
            minus.interactable = m_amount > 1;
            UiKit.Hint(minus, "One fewer\nShift: just one");
            Text amount = UiKit.Label(t, m_amount.ToString(), x0 + bw + 8f, y, aw, 40f, UiKit.SizeHeading, TextAnchor.MiddleCenter);
            amount.color = UiKit.Beige;
            Button plus = UiKit.Btn(t, "+", x0 + bw + aw + 16f, y, bw, 40f, () => Step(1, max), UiKit.SizeHeading);
            plus.interactable = m_amount < max;
            UiKit.Hint(plus, $"One more\nShift: all they'll take ({max})");

            int units = TraderMarket.QuoteFor(p, s.Prefab, m_amount, out int coins);
            CoinRow(t, 276f, coins, units > 0 ? UiKit.Yellow : UiKit.Dim);

            string prefab = s.Prefab;
            int count = m_amount;
            Button sell = UiKit.Btn(t, "Sell", (PaneW - 160f) / 2f, BodyH - 66f, 160f, 46f, () => DoSell(prefab, count), UiKit.SizeHeading);
            sell.interactable = units > 0;
            if (units <= 0) UiKit.Hint(sell, $"{m_villager.VName} wants no more for now");
        }

        /// <summary>Minus and plus: one at a time; with Shift, plus goes to all they'll take and minus back to one.</summary>
        private void Step(int dir, int max)
        {
            int limit = Mathf.Max(1, VillagerConfig.TraderSellAllLimit.Value);
            int top = Mathf.Min(max, limit);
            if (UiKit.Shift) m_amount = dir > 0 ? top : 1;
            else m_amount = Mathf.Clamp(m_amount + dir, 1, Mathf.Max(1, top));
            Rebuild();
        }

        private void CoinRow(Transform t, float y, int n, Color c)
        {
            const float icon = 28f, tw = 90f;
            float x0 = (PaneW - (icon + 8f + tw)) / 2f;
            UiKit.Icon(t, UiKit.ItemIcon("Coins") ?? UiKit.GameSprite("coins"), x0, y, icon).raycastTarget = false;
            Text price = UiKit.Label(t, n.ToString(), x0 + icon + 8f, y - 2f, tw, icon + 4f, UiKit.SizeHeading, TextAnchor.MiddleLeft);
            price.color = c;
        }

        private static void Clicks(GameObject go, Action onClick)
        {
            EventTrigger trig = go.GetComponent<EventTrigger>() ?? go.AddComponent<EventTrigger>();
            var e = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            e.callback.AddListener(_ => { try { onClick(); } catch (Exception ex) { VLog.Once("trade-click", "A trade window click failed: " + ex.Message); } });
            trig.triggers.Add(e);
        }

        // ---------- buying and selling ----------

        private void DoBuy(ShopLine line)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            try
            {
                bool ok = TraderShop.Buy(m_villager, p, line, out string msg);
                Say(msg, ok);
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
            if (p == null || count <= 0) return;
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
            m_focus = null;
            m_amount = 1;
            Rebuild();
        }
    }
}
