using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// The quest board's window, in the game's look: its wood panel, dark inset rows with item icons,
    /// orange headings and its buttons. Your quests on the left (ready ones first) with a progress bar, Hand in or Hand
    /// over, and Abandon (a second click within 5 s confirms; it costs half the reward); what's posted on the right, each
    /// with Take. Esc or walking away closes it.
    /// </summary>
    internal class QuestWindow : UiWindow<QuestWindow>
    {
        private const float W = 1080f, H = 720f;
        private const float Pad = 36f;
        private const float Gap = 28f;
        private const float ColW = (W - 2f * Pad - Gap) / 2f;
        private const float ListTop = 112f;
        private const float ListH = H - ListTop - 28f;
        private const float RowH = 84f;
        private const float RowGap = 6f;

        private QuestBoard m_board;
        private Text m_titleText;
        private string m_biomes = "";
        private RectTransform m_mine, m_posted;
        private Text m_mineNote, m_postedNote;
        private float m_tick;
        private int m_sig;
        private string m_confirmId;
        private bool m_villagers; // the Villagers tab (workers' requests), else Official
        private Button m_tabOfficial, m_tabVillagers;
        private float m_confirmUntil;

        public static bool Open(QuestBoard board, Player p)
        {
            if (board == null || p == null) return false;
            if (Shown != null && Shown.m_board == board) return true;
            // the side of the board you stand at picks the tab: the front official notices, the back villagers' requests
            Vector3 to = p.transform.position - board.transform.position;
            bool back = Vector3.Dot(to, board.transform.forward) < 0f;
            if (Shown != null) Shown.m_villagers = back;
            return Show("VLG_QuestWindow", W, H, "quest board window", qw => { qw.m_board = board; qw.m_villagers = back; }) != null;
        }

        protected override void Build() { BuildFrame(); Rebuild(); }

        protected override bool StillWanted(Player p) =>
            m_board != null && m_board.Usable(out _) && Vector3.Distance(p.transform.position, m_board.transform.position) <= 8f;

        protected override void Tick(Player p)
        {
            if (m_confirmId != null && Time.time > m_confirmUntil) { m_confirmId = null; Rebuild(); return; }
            if (Time.time < m_tick) return;
            m_tick = Time.time + 0.5f;
            // Kills, trophies picked up, a new day's quests: show them, but never mid-click.
            if (Sig(m_board.Notes(p)) != m_sig && !ZInput.GetMouseButton(0)) Rebuild();
        }

        private static int Sig(List<QuestBoard.Note> notes)
        {
            unchecked
            {
                int h = 17;
                foreach (QuestBoard.Note n in notes)
                    h = h * 31 + n.Id.GetHashCode() * 7 + n.Done * 131 + n.Carried * 1009 + (n.Taken ? 1 : 0);
                return h;
            }
        }

        // ---------- frame ----------

        private void BuildFrame()
        {
            Transform t = transform;
            Text title = UiKit.Title(t, "Quest board", Pad, 22f, 560f);
            m_titleText = title;
            title.color = UiKit.Orange;
            // two tabs: the settlement's official quests and its villagers' requests
            m_tabOfficial = UiKit.Tab(t, "Official", W - Pad - 2f * 200f - 8f, 18f, 200f, 42f, () => { m_villagers = false; Rebuild(); });
            m_tabVillagers = UiKit.Tab(t, "Villagers", W - Pad - 200f, 18f, 200f, 42f, () => { m_villagers = true; Rebuild(); });
            UiKit.Heading(t, "Your quests", Pad, 72f, 200f);
            m_mineNote = UiKit.Label(t, "", Pad + 160f, 76f, ColW - 160f, 26f, UiKit.SizeSmall, TextAnchor.MiddleRight);
            m_mineNote.color = UiKit.Dim;
            UiKit.Heading(t, "Posted", Pad + ColW + Gap, 72f, 200f);
            m_postedNote = UiKit.Label(t, "", Pad + ColW + Gap + 120f, 76f, ColW - 120f, 26f, UiKit.SizeSmall, TextAnchor.MiddleRight);
            m_postedNote.color = UiKit.Dim;

            m_mine = UiKit.ScrollArea(t, Pad, ListTop, ColW, ListH, out _);
            m_posted = UiKit.ScrollArea(t, Pad + ColW + Gap, ListTop, ColW, ListH, out _);

            ShowHint();
        }

        private void ShowHint()
        {
            // the biomes and the rules are on the title's hover; what just happened shows at the top left as the
            // game's own messages do. Esc closes the board.
            UiKit.Tip(m_titleText, "Quest board\n" + (m_biomes.Length > 0 ? m_biomes + "\n" : "") + $"Finishing a quest: {QuestBoard.RewardText()}.\n" +
                $"Kills count once a hunt is taken. Handed-over trophies are destroyed. Abandoning a quest {QuestBoard.AbandonCostText()}.\n" +
                $"{QuestBoard.NewPerDay} new quests are posted each day.");
        }

        private static void Say(string s, bool ok)
        {
            Player p = Player.m_localPlayer;
            if (p != null && !string.IsNullOrEmpty(s)) p.Message(ok ? MessageHud.MessageType.TopLeft : MessageHud.MessageType.Center, s);
        }

        // ---------- the two lists ----------

        private void Rebuild()
        {
            Player p = Player.m_localPlayer;
            if (p == null || m_mine == null) return;
            float mineY = m_mine.anchoredPosition.y, postedY = m_posted.anchoredPosition.y;
            for (int i = m_mine.childCount - 1; i >= 0; i--) Destroy(m_mine.GetChild(i).gameObject);
            for (int i = m_posted.childCount - 1; i >= 0; i--) Destroy(m_posted.GetChild(i).gameObject);

            List<QuestBoard.Note> all = m_board.Notes(p);
            m_sig = Sig(all);
            var notes = all.Where(n => n.Villager == m_villagers).ToList(); // this tab's
            int asked = all.Count(n => n.Villager);
            SetTab(m_tabOfficial, $"Official ({all.Count - asked})", !m_villagers);
            SetTab(m_tabVillagers, $"Villagers ({asked})", m_villagers);
            // (No tuples or LINQ sorting by tuple here: the game's runtime has no System.ValueTuple.)
            var mine = new List<QuestBoard.Note>();
            foreach (QuestBoard.Note n in notes) if (n.Ready) mine.Add(n);
            foreach (QuestBoard.Note n in notes) if (n.Taken && !n.Ready) mine.Add(n);
            var posted = new List<QuestBoard.Note>();
            foreach (QuestBoard.Note n in notes) if (!n.Taken) posted.Add(n);

            string biomes = QuestBoard.Biomes(p);
            if (biomes != m_biomes) { m_biomes = biomes; ShowHint(); }
            int ready = mine.Count(n => n.Ready);
            m_mineNote.text = ready > 0 ? UiKit.Col(UiKit.HexGreen, $"{ready} ready to hand in") : mine.Count > 0 ? $"{mine.Count} taken" : "";
            m_postedNote.text = posted.Count > 0 ? $"{posted.Count} to choose from" : "";

            float rowW = ColW - 22f;
            if (mine.Count == 0) Empty(m_mine, rowW, "You haven't taken any quests here. Pick one from the right.");
            for (int i = 0; i < mine.Count; i++)
                Row(UiKit.Group(m_mine, 0f, i * (RowH + RowGap), rowW, RowH), mine[i], rowW);
            UiKit.SetContentHeight(m_mine, Mathf.Max(1, mine.Count) * (RowH + RowGap));

            if (posted.Count == 0) Empty(m_posted, rowW, m_villagers
                ? "Nobody is asking for anything. While a Steward works here, workers above level 10 ask for a quest once a day."
                : $"Nothing more posted for you today. {QuestBoard.NewPerDay} new quests go up each day.");
            for (int i = 0; i < posted.Count; i++)
                Row(UiKit.Group(m_posted, 0f, i * (RowH + RowGap), rowW, RowH), posted[i], rowW);
            UiKit.SetContentHeight(m_posted, Mathf.Max(1, posted.Count) * (RowH + RowGap));

            m_mine.anchoredPosition = new Vector2(m_mine.anchoredPosition.x, mineY);
            m_posted.anchoredPosition = new Vector2(m_posted.anchoredPosition.x, postedY);
        }

        private static void SetTab(Button b, string label, bool on)
        {
            if (b == null) return;
            Text t = UiKit.ButtonText(b);
            if (t != null && t.text != label) t.text = label;
            UiKit.SetTabSelected(b, on);
        }

        private static void Empty(Transform list, float w, string s)
        {
            Text t = UiKit.Label(list, s, 8f, 10f, w - 16f, RowH, UiKit.SizeBody);
            t.color = UiKit.Dim;
        }

        private void Row(Transform r, QuestBoard.Note n, float w)
        {
            UiKit.Inset(r, 0f, 0f, w, RowH, n.Ready ? 0.55f : 0.38f);
            // the icon sits in the game's own item slot; what kind of quest it is, and how many you carry, is on its hover.
            GameSlot slot = GameSlot.Make(r, 8f, 10f, 64f);
            Sprite icon = string.IsNullOrEmpty(n.Icon) ? null : UiKit.ItemIcon(n.Icon);
            slot.SetItem(icon, "", "", -1f, Color.white);
            string kindTip = $"{n.Biome} {(n.Elite ? "elite " : "")}{(n.Hunt ? "hunt" : "trophies")}\nReward: {n.Reward}";
            slot.Tip(n.Title, n.Taken && !n.Hunt ? $"{kindTip}\nYou carry {n.Carried}" : kindTip);

            const float tx = 84f;
            float btnW = n.Taken ? 112f : 96f;
            float textW = w - tx - btnW - 18f;
            Text name = UiKit.Label(r, n.Elite ? UiKit.Col(UiKit.HexYellow, "Elite: ") + n.Title : n.Title, tx, 8f, textW, 28f, UiKit.SizeBody);
            name.color = n.Ready ? UiKit.Orange : UiKit.Beige;
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 12;
            name.resizeTextMaxSize = UiKit.SizeBody;

            string id = n.Id;
            if (!n.Taken)
            {
                UiKit.Label(r, n.Pay, tx, 42f, textW, 26f, UiKit.SizeSmall).color = UiKit.Dim;
                UiKit.Btn(r, "Take", w - btnW - 10f, (RowH - 40f) / 2f, btnW, 40f, () => Act(m_board.Take, id));
                return;
            }

            // Progress: a bar like the game's, and the count.
            float frac = n.Amount > 0 ? (float)n.Done / n.Amount : 0f;
            var bar = new UiKit.Bar(r, tx, 50f, textW - 96f, 12f, n.Done >= n.Amount ? UiKit.Green : UiKit.Orange);
            bar.Set(frac, n.Done >= n.Amount ? UiKit.Green : UiKit.Orange);
            Text count = UiKit.Label(r, $"{n.Done} / {n.Amount}", tx + textW - 90f, 42f, 90f, 26f, UiKit.SizeSmall, TextAnchor.MiddleRight);
            count.color = UiKit.Beige;

            Button hand = UiKit.Btn(r, n.Hunt ? "Hand in" : "Hand over", w - btnW - 10f, 8f, btnW, 34f, () => Act(m_board.HandIn, id), UiKit.SizeSmall);
            hand.interactable = n.Ready;
            bool confirming = m_confirmId == id && Time.time <= m_confirmUntil;
            Button ab = UiKit.Btn(r, confirming ? "Yes, abandon" : "Abandon", w - btnW - 10f, 46f, btnW, 30f, () => AskAbandon(id), UiKit.SizeSmall - 1);
            if (confirming) { Text bt = UiKit.ButtonText(ab); if (bt != null) bt.color = UiKit.Red; }
        }

        // ---------- buttons ----------

        private delegate bool BoardAct(Player p, string id, out string msg);

        private void Act(BoardAct what, string id)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            m_confirmId = null;
            try
            {
                bool ok = what(p, id, out string msg);
                Say(msg, ok);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: a quest board button failed: " + e);
                Say("That didn't work (see the log)", false);
            }
            Rebuild();
        }

        private void AskAbandon(string id)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            if (m_confirmId != id || Time.time > m_confirmUntil)
            {
                m_confirmId = id;
                m_confirmUntil = Time.time + 5f;
                Say($"Abandoning a quest {QuestBoard.AbandonCostText()}. Press Yes, abandon within 5 s to go ahead.", true);
                Rebuild();
                return;
            }
            m_confirmId = null;
            try
            {
                bool ok = m_board.Abandon(p, id, out string msg);
                Say(msg, ok);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: abandoning a quest failed: " + e);
                Say("That didn't work (see the log)", false);
            }
            Rebuild();
        }
    }
}
