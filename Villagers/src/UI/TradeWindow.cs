using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.14.0: a trader villager's stall. Using an item on the trader opens it on the Sell side with that item picked.
    /// If it can't be built, the game's shop window opens instead.
    /// 0.118.0: E on any working trader opens this, their owner too; the owner gets a button for the trader's own panel.
    /// 0.124.2: laid out as Haldor's store: a narrow panel in the store's own art with the trader's name over it, one
    /// list of the store's own rows (icon, name, price under it; the picked row lit, what you can't afford greyed), the
    /// game's Buy button under the list and your coins at the bottom. Selling is the coin slot beside the panel, as at
    /// Haldor: it turns the list into what you carry that they buy, with minus and plus (Shift for all they'll take)
    /// over a Sell button. An item's description and what's left are on its row's hover. The owner's Biome and Panel
    /// buttons are slots beside the panel too. Esc closes it.
    /// 0.124.4: twice as wide, Buy on the left and Sell on the right, side by side; the owner's Biome and Panel buttons
    /// stick out of the side as the armor and weight tabs do from your inventory.
    /// </summary>
    internal class TradeWindow : UiWindow<TradeWindow>
    {
        private const float Pad = 26f;
        private const float ListW = 328f;
        private const float W = 3f * Pad + 2f * ListW, H = 700f;
        private const float ListTop = 96f;
        private const float ListH = 420f;
        private const float AW = ListW + 2f * Pad;          // each side's width, for its buttons
        private const float ActY = ListTop + ListH + 10f;   // the amount row (selling) and the button under it
        private const float BtnW = 230f, BtnH = 48f;
        private const float Side = 58f;                    // the slots beside the panel

        private Villager m_villager;
        private string m_focus;              // the item used on the trader, picked on the Sell side
        private bool m_selling;
        private string m_pickBuy, m_pickSell; // the picked line's key / prefab
        private int m_amount = 1;
        private int m_lot = 1;
        private float m_rowH = 50f;
        private Text m_coins;
        private UiKit.IconButton m_sellBtn, m_biomeBtn;
        private GameUi.Jut m_biomeJut; // 0.126.0: its icon is the boss of the biome traded (or to be traded from tomorrow)
        private HoverHint m_biomeHint;
        private RectTransform m_list, m_buyList, m_sellList;
        private ScrollRect m_scroll;
        private Transform m_act, m_actSell;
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
            GameUi.DressPanel(gameObject, true); // Haldor's store art
            GameUi.Dump(); // once a game, the game's parts we borrow, for the log
            UiKit.Title(t, m_villager.VName, Pad, 16f, ListW);

            // 0.124.4: for their owner, Biome and their own panel stick out of the side, as the armor and weight tabs
            // stick out of your inventory; slots beside the panel when those tabs can't be copied.
            Player me = Player.m_localPlayer;
            if (m_villager.IsMine(me))
            {
                RectTransform rt = (RectTransform)t;
                string biomeIcon = BiomeIcon(m_villager), panelIcon = "HelmetLeather|TrophyBoar";
                GameUi.Jut jb = GameUi.MakeJutButton(rt, 0, VillagerIcons.Find(biomeIcon), NextBiome);
                m_biomeJut = jb;
                GameUi.Jut jp = jb != null ? GameUi.MakeJutButton(rt, 1, VillagerIcons.Find(panelIcon), OpenPanel) : null;
                if (jb != null && jp != null)
                {
                    m_biomeHint = jb.Go.GetComponent<HoverHint>() ?? jb.Go.AddComponent<HoverHint>();
                    HoverHint ph = jp.Go.GetComponent<HoverHint>() ?? jp.Go.AddComponent<HoverHint>();
                    ph.Set($"{m_villager.VName}'s panel", "Pack, gear and settings");
                }
                else
                {
                    if (jb != null) Destroy(jb.Go);
                    m_biomeJut = null;
                    float sx = W + 8f, sy = 24f;
                    m_biomeBtn = new UiKit.IconButton(t, VillagerIcons.Find(biomeIcon), "Biome", sx, sy, Side, Side, NextBiome, "", UiKit.SizeSmall);
                    new UiKit.IconButton(t, VillagerIcons.Find(panelIcon), "Panel", sx, sy + Side + 8f, Side, Side, OpenPanel,
                        $"{m_villager.VName}'s panel\nPack, gear and settings", UiKit.SizeSmall);
                }
            }

            UiKit.Heading(t, "Buy", Pad, ListTop - 34f, ListW);
            UiKit.Heading(t, "Sell", 2f * Pad + ListW, ListTop - 34f, ListW);
            m_buyList = UiKit.ScrollArea(t, Pad, ListTop, ListW, ListH, out m_scroll);
            m_sellList = UiKit.ScrollArea(t, 2f * Pad + ListW, ListTop, ListW, ListH, out _);
            m_list = m_buyList;
            RectTransform proto = GameUi.StoreRow != null ? GameUi.StoreRow.GetComponent<RectTransform>() : null;
            if (proto != null && proto.rect.height > 24f) m_rowH = Mathf.Clamp(proto.rect.height, 36f, 72f);

            // Your coins, at the bottom, large, as the store shows them.
            Image coin = UiKit.Icon(t, UiKit.ItemIcon("Coins") ?? UiKit.GameSprite("coins"), Pad + 4f, H - 70f, 46f);
            coin.raycastTarget = true;
            UiKit.Hint(coin, "Your coins");
            m_coins = UiKit.Label(t, "", Pad + 60f, H - 70f, 160f, 46f, UiKit.SizeTitle + 4, TextAnchor.MiddleLeft);
            m_coins.color = UiKit.Yellow;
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

        // ---------- the list ----------

        private void Rebuild()
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            float buyY = m_buyList.anchoredPosition.y, sellY = m_sellList.anchoredPosition.y;
            foreach (RectTransform l in new[] { m_buyList, m_sellList })
                for (int i = l.childCount - 1; i >= 0; i--) Destroy(l.GetChild(i).gameObject);
            SetCoins(p);
            m_invSig = InventorySig(p);

            m_biomeSeen = BiomeSig(m_villager);
            m_lines = TraderShop.Lines(m_villager, p, out _)
                .OrderBy(l => l.From == TraderShop.Source.Weekly ? 0 : l.From == TraderShop.Source.Stock ? 1 : 2).ToList();
            m_fileSeen = TraderConfig.Version;
            m_sells = TraderMarket.SellLines(p);
            if (!string.IsNullOrEmpty(m_focus)) m_sells = m_sells.OrderBy(s => s.Prefab == m_focus ? 0 : 1).ToList();
            BiomeHint();

            m_list = m_buyList;
            BuyList();
            m_list = m_sellList;
            SellList();
            m_buyList.anchoredPosition = new Vector2(m_buyList.anchoredPosition.x, buyY);
            m_sellList.anchoredPosition = new Vector2(m_sellList.anchoredPosition.x, string.IsNullOrEmpty(m_focus) ? sellY : 0f);
            m_selling = false;
            Actions(p);
            m_selling = true;
            Actions(p);
        }

        /// <summary>The owner's biome button says on hover which biome's goods they sell, and any change waiting for tomorrow.</summary>
        /// <summary>
        /// 0.126.0: the biome button's icon: the trophy of the boss of the biome they trade, or of the one they'll trade
        /// from tomorrow when it's been changed. The Ocean shows a serpent's; the Deep North (no boss yet) Fader's.
        /// </summary>
        private static string BiomeIcon(Villager v)
        {
            int want = TraderBiomes.Wanted(v);
            string id = want == 0 ? TraderBiomes.AutoId(v.Center) : TraderBiomes.Ids[want - 1];
            if (id == "ocean") return "TrophySerpent|TrophyBonemass";
            int i = System.Array.IndexOf(BiomeInfo.Ids, id);
            if (i < 0) return "TrophyEikthyr";
            return BiomeInfo.BossTrophies[Mathf.Min(i, BiomeInfo.BossTrophies.Length - 1)] + "|TrophyEikthyr";
        }

        private void BiomeHint()
        {
            if (m_biomeBtn == null && m_biomeHint == null) return;
            Sprite boss = VillagerIcons.Find(BiomeIcon(m_villager));
            if (boss != null)
            {
                if (m_biomeBtn != null) m_biomeBtn.Set(boss, "Biome");
                if (m_biomeJut != null && m_biomeJut.Icon != null && m_biomeJut.Icon.sprite != boss) m_biomeJut.Icon.sprite = boss;
            }
            string text = "Click to change biome. The new goods start tomorrow.";
            if (TraderBiomes.Pending(m_villager, out string later)) text = $"{later} from tomorrow. Click to change again.";
            string found = TraderBiomes.FullNote(TraderBiomes.IdOf(m_villager)); // 0.39.0
            if (found.Length > 0) text += "\n" + found;
            if (m_biomeBtn != null) m_biomeBtn.Hint.Text = $"{TraderBiomes.Label(m_villager)} goods\n{text}";
            else m_biomeHint.Set($"{TraderBiomes.Label(m_villager)} goods", text);
        }

        private float RowStep => m_rowH + 4f;

        private void BuyList()
        {
            if (m_lines.Count == 0)
            {
                string locked = TraderBiomes.LockedNote(m_villager);
                Empty(locked.Length > 0 ? locked : "Nothing for sale today");
            }
            if (m_lines.Count > 0 && (m_pickBuy == null || m_lines.All(l => l.Key != m_pickBuy))) m_pickBuy = m_lines[0].Key;
            for (int i = 0; i < m_lines.Count; i++)
            {
                ShopLine line = m_lines[i];
                bool weekly = line.From == TraderShop.Source.Weekly;
                bool can = m_coinCount >= line.Price && line.Left != 0;
                string name = line.Name + (line.Stack > 1 ? " x" + line.Stack : "");
                string tag;
                if (weekly) tag = $"Item of the week, {line.Left} left this week";
                else if (line.From == TraderShop.Source.Storehouse) tag = $"From the storehouse, {line.Left} spare";
                else tag = line.Left >= 0 ? $"{line.Left} left today" : "Always in stock";
                if (m_coinCount < line.Price) tag += $"\nYou need {line.Price} coins";
                ItemDrop.ItemData data = line.Drop != null ? line.Drop.m_itemData : UiKit.ItemData(line.Prefab);
                string key = line.Key;
                Row(i, line.Prefab, name, line.Price.ToString(), line.Key == m_pickBuy, can, weekly, line.Name, Stats(data, tag),
                    () => { m_pickBuy = key; Rebuild(); });
            }
            UiKit.SetContentHeight(m_list, Mathf.Max(1, m_lines.Count) * RowStep);
        }

        private void SellList()
        {
            if (m_sells.Count == 0) { Empty($"You carry nothing {m_villager.VName} buys"); UiKit.SetContentHeight(m_list, m_rowH * 2f); return; }
            if (m_pickSell == null || m_sells.All(s => s.Prefab != m_pickSell)) { m_pickSell = m_sells[0].Prefab; m_amount = 1; }
            for (int i = 0; i < m_sells.Count; i++)
            {
                TraderMarket.SellLine s = m_sells[i];
                bool none = s.AllUnits <= 0;
                bool few = none && s.Carried < s.Lot; // 0.126.0: fewer than they buy at a time
                string offer = few ? $"{m_villager.VName} buys these {s.Lot} at a time"
                    : none ? $"{m_villager.VName} wants no more for now"
                    : s.Lot > 1 ? $"{s.Lot} for {CoinsText(s.OneCoins)} (they buy these {s.Lot} at a time)\n{5 * s.Lot} for {CoinsText(s.FiveCoins)}"
                    : $"Next one: {CoinsText(s.OneCoins)}\nFive for {CoinsText(s.FiveCoins)}"
                      + (s.AllUnits < s.Carried ? $"\nThey'll take {s.AllUnits} more" : "")
                      + (s.Dropped ? "\nThe price is down from earlier sales" : "");
                string prefab = s.Prefab;
                Row(i, s.Prefab, $"{s.Name} ({s.Carried})", none ? "-" : s.OneCoins.ToString(), s.Prefab == m_pickSell, !none, false, s.Name,
                    Stats(UiKit.ItemData(s.Prefab), offer),
                    () => { if (m_pickSell != prefab) { m_pickSell = prefab; m_amount = 1; } m_focus = null; Rebuild(); });
            }
            UiKit.SetContentHeight(m_list, m_sells.Count * RowStep);
        }

        private static string Stats(ItemDrop.ItemData data, string tag)
        {
            string stats = "";
            try { stats = data != null ? data.GetTooltip() : ""; } catch { }
            return (stats.Length > 0 ? stats + "\n\n" : "") + tag;
        }

        private void Empty(string s)
        {
            Text t = UiKit.Label(m_list, s, 8f, 10f, ListW - 30f, m_rowH * 2f, UiKit.SizeBody);
            t.color = UiKit.Dim;
        }

        /// <summary>One line of the list: the store's own row when it's there, else ours drawn the same way.</summary>
        private void Row(int i, string prefab, string name, string price, bool picked, bool can, bool weekly, string topic, string tip, Action pick)
        {
            float w = ListW - 20f, y = i * RowStep;
            GameObject row = null;
            GameObject proto = GameUi.StoreRow;
            if (proto != null)
            {
                try { row = GameRow(proto, prefab, name, price, picked, can, weekly, w, y); }
                catch (Exception e) { VLog.Once("trade-row", "Couldn't use the store's row, using our own: " + e.Message); row = null; }
            }
            if (row == null) row = OurRow(prefab, name, price, picked, can, weekly, w, y);
            HoverHint h = row.GetComponent<HoverHint>() ?? row.AddComponent<HoverHint>();
            h.Set(topic, tip);
            UiKit.Click(row, b => { if (b == PointerEventData.InputButton.Left) pick(); });
        }

        private GameObject GameRow(GameObject proto, string prefab, string name, string price, bool picked, bool can, bool weekly, float w, float y)
        {
            GameObject row = GameUi.Borrow(proto, m_list);
            row.name = "VLG_storeRow";
            RectTransform rt = row.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.localScale = Vector3.one;
            rt.sizeDelta = new Vector2(w, m_rowH);
            rt.anchoredPosition = new Vector2(0f, -y);
            Image back = row.GetComponent<Image>();
            if (back == null) { back = row.AddComponent<Image>(); back.color = new Color(0f, 0f, 0f, 0f); }
            back.raycastTarget = true;

            Transform iconT = row.transform.Find("icon");
            Image icon = iconT != null ? iconT.GetComponent<Image>() : null;
            if (icon != null) { icon.sprite = UiKit.ItemIcon(prefab); icon.color = can ? Color.white : new Color(1f, 1f, 1f, 0.4f); }
            Component nameT = GameUi.TmpNamed(row.transform, "name");
            Component priceT = GameUi.TmpNamed(row.transform, "price");
            GameUi.SetTmp(nameT, name);
            GameUi.SetTmp(priceT, price);
            Color grey = new Color(0.55f, 0.55f, 0.55f, 1f);
            if (!can) { GameUi.SetTmpColor(nameT, grey); GameUi.SetTmpColor(priceT, grey); }
            else if (weekly) GameUi.SetTmpColor(nameT, UiKit.Yellow);
            Button b = row.GetComponent<Button>();
            if (b != null) b.interactable = can || picked;
            Transform sel = row.transform.Find("selected");
            if (sel != null) sel.gameObject.SetActive(picked);
            else if (picked) back.color = new Color(1f, 0.64f, 0.1f, 0.95f);
            return row;
        }

        /// <summary>Our row, as the store draws its own: icon, the name and the price with a coin under it, lit when picked.</summary>
        private GameObject OurRow(string prefab, string name, string price, bool picked, bool can, bool weekly, float w, float y)
        {
            Image back = UiKit.Inset(m_list, 0f, y, w, m_rowH, 0.45f);
            if (picked) { back.sprite = null; back.color = new Color(1f, 0.64f, 0.1f, 0.95f); }
            back.raycastTarget = true;
            Transform r = back.transform;
            float ic = m_rowH - 10f;
            Image icon = UiKit.Icon(r, UiKit.ItemIcon(prefab), 6f, 5f, ic);
            icon.color = can ? Color.white : new Color(1f, 1f, 1f, 0.4f);
            Text n = UiKit.Label(r, $"<b>{name}</b>", ic + 14f, 2f, w - ic - 20f, m_rowH / 2f, UiKit.SizeBody, TextAnchor.MiddleLeft);
            n.color = !can ? UiKit.Dim : picked ? Color.white : weekly ? UiKit.Yellow : UiKit.Beige;
            UiKit.Icon(r, UiKit.ItemIcon("Coins") ?? UiKit.GameSprite("coin"), ic + 14f, m_rowH / 2f + 1f, 18f).raycastTarget = false;
            Text pr = UiKit.Label(r, price, ic + 36f, m_rowH / 2f - 2f, 120f, m_rowH / 2f, UiKit.SizeSmall + 1, TextAnchor.MiddleLeft);
            pr.color = !can ? UiKit.Dim : picked ? Color.white : UiKit.Yellow;
            return back.gameObject;
        }

        // ---------- under the list: Buy, or the amount and Sell ----------

        private void Actions(Player p)
        {
            // 0.124.4: Buy under the left list, the amount and Sell under the right one.
            Transform t;
            if (!m_selling)
            {
                if (m_act != null) Destroy(m_act.gameObject);
                m_act = t = UiKit.Group(transform, 0f, ActY, AW, 110f);
            }
            else
            {
                if (m_actSell != null) Destroy(m_actSell.gameObject);
                m_actSell = t = UiKit.Group(transform, Pad + ListW, ActY, AW, 110f);
            }
            float bx = (AW - BtnW) / 2f, by = 46f;

            if (!m_selling)
            {
                ShopLine line = m_lines.FirstOrDefault(l => l.Key == m_pickBuy);
                if (line == null) return;
                bool afford = m_coinCount >= line.Price;
                ShopLine captured = line;
                Button b = UiKit.Btn(t, "Buy", bx, by - 18f, BtnW, BtnH, () => DoBuy(captured), UiKit.SizeHeading);
                b.interactable = afford && line.Left != 0;
                if (!afford) UiKit.Hint(b, $"You need {line.Price} coins");
                else if (line.Left == 0) UiKit.Hint(b, "None left");
                else UiKit.Hint(b, $"{line.Name} for {line.Price} coins");
                return;
            }

            TraderMarket.SellLine s = m_sells.FirstOrDefault(x => x.Prefab == m_pickSell);
            if (s == null) return;
            int max = Mathf.Max(0, s.AllUnits);
            m_lot = Mathf.Max(1, s.Lot); // 0.126.0: in tens for what's worth less than a coin
            m_amount = Mathf.Clamp(m_amount - m_amount % m_lot, max > 0 ? m_lot : 0, max);
            const float sw = 40f, aw = 64f;
            int units = TraderMarket.QuoteFor(p, s.Prefab, m_amount, out int coins);
            // The amount, then what it fetches: - 3 + = 24 coins.
            float x0 = (AW - (2f * sw + aw + 16f + 110f)) / 2f;
            Button minus = UiKit.Btn(t, "-", x0, 0f, sw, 36f, () => Step(-1, max), UiKit.SizeHeading);
            minus.interactable = m_amount > m_lot;
            UiKit.Hint(minus, m_lot > 1 ? $"{m_lot} fewer\nShift: just {m_lot}" : "One fewer\nShift: just one");
            Text amount = UiKit.Label(t, m_amount.ToString(), x0 + sw + 4f, 0f, aw, 36f, UiKit.SizeHeading, TextAnchor.MiddleCenter);
            amount.color = UiKit.Beige;
            Button plus = UiKit.Btn(t, "+", x0 + sw + aw + 8f, 0f, sw, 36f, () => Step(1, max), UiKit.SizeHeading);
            plus.interactable = m_amount < max;
            UiKit.Hint(plus, m_lot > 1 ? $"{m_lot} more\nShift: all they'll take ({max})" : $"One more\nShift: all they'll take ({max})");
            float cx = x0 + 2f * sw + aw + 24f;
            UiKit.Icon(t, UiKit.ItemIcon("Coins") ?? UiKit.GameSprite("coins"), cx, 5f, 26f).raycastTarget = false;
            Text fetch = UiKit.Label(t, coins.ToString(), cx + 32f, 0f, 80f, 36f, UiKit.SizeHeading, TextAnchor.MiddleLeft);
            fetch.color = units > 0 ? UiKit.Yellow : UiKit.Dim;

            string prefab = s.Prefab;
            int count = m_amount;
            Button sell = UiKit.Btn(t, "Sell", bx, by, BtnW, BtnH, () => DoSell(prefab, count), UiKit.SizeHeading);
            sell.interactable = units > 0;
            UiKit.Hint(sell, units > 0 ? $"{m_amount} {s.Name} for {CoinsText(coins)}"
                : s.Carried < m_lot ? $"{m_villager.VName} buys these {m_lot} at a time" : $"{m_villager.VName} wants no more for now");
        }

        /// <summary>Minus and plus: one at a time; with Shift, plus goes to all they'll take and minus back to one.</summary>
        private void Step(int dir, int max)
        {
            int limit = Mathf.Max(1, VillagerConfig.TraderSellAllLimit.Value);
            int top = Mathf.Min(max, limit);
            top -= top % m_lot; // 0.126.0: whole lots
            if (UiKit.Shift) m_amount = dir > 0 ? top : m_lot;
            else m_amount = Mathf.Clamp(m_amount + dir * m_lot, m_lot, Mathf.Max(m_lot, top));
            Rebuild();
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
