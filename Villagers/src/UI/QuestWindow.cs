using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.60.5: the quest board's window, in the game's look (0.60.8): its wood panel, dark inset rows with item icons,
    /// orange headings and its buttons. Your quests on the left (ready ones first) with a progress bar, Hand in or Hand
    /// over, and Abandon (a second click within 5 s confirms; it costs half the reward); what's posted on the right, each
    /// with Take. Esc or walking away closes it.
    /// </summary>
    internal class QuestWindow : MonoBehaviour
    {
        private const float W = 1080f, H = 720f;
        private const float Pad = 36f;
        private const float Gap = 28f;
        private const float ColW = (W - 2f * Pad - Gap) / 2f;
        private const float ListTop = 146f;
        private const float ListH = H - ListTop - 78f;
        private const float RowH = 84f;
        private const float RowGap = 6f;

        private static QuestWindow s_open;
        public static bool IsOpen => s_open != null;

        private QuestBoard m_board;
        private Text m_sub, m_status;
        private RectTransform m_mine, m_posted;
        private Text m_mineNote, m_postedNote;
        private float m_tick, m_statusUntil;
        private int m_sig;
        private string m_confirmId;
        private float m_confirmUntil;

        public static bool Open(QuestBoard board, Player p)
        {
            if (board == null || p == null) return false;
            if (s_open != null && s_open.m_board == board) return true;
            Close();
            GameObject root;
            try { root = UiKit.Window("VLG_QuestWindow", W, H); }
            catch (Exception e) { VLog.Once("quest-open", "Couldn't open the quest board window: " + e.Message); return false; }
            if (root == null) return false;
            QuestWindow qw = root.AddComponent<QuestWindow>();
            qw.m_board = board;
            try { qw.BuildFrame(); qw.Rebuild(); }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: the quest board window failed to build: " + e);
                Destroy(root);
                return false;
            }
            s_open = qw;
            UiKit.Block(true);
            return true;
        }

        public static void Close()
        {
            if (s_open == null) return;
            QuestWindow qw = s_open;
            s_open = null;
            UiKit.Block(false);
            if (qw) Destroy(qw.gameObject);
        }

        private void OnDestroy()
        {
            if (s_open == this) { s_open = null; UiKit.Block(false); }
        }

        private void Update()
        {
            Player p = Player.m_localPlayer;
            if (p == null || p.IsDead() || Menu.IsVisible() || InventoryGui.IsVisible() || m_board == null || !m_board.Usable(out _)
                || Vector3.Distance(p.transform.position, m_board.transform.position) > 8f)
            {
                Close();
                return;
            }
            if (m_status != null && m_statusUntil > 0f && Time.time > m_statusUntil) { m_statusUntil = 0f; ShowHint(); }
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
            Text title = UiKit.Label(t, "Quest board", Pad, 22f, 560f, 36f, UiKit.SizeTitle);
            title.color = UiKit.Orange;
            m_sub = UiKit.Label(t, "", Pad, 58f, W - 2f * Pad - 140f, 24f, UiKit.SizeSmall);
            m_sub.color = UiKit.Dim;
            UiKit.Btn(t, "Close", W - Pad - 120f, 24f, 120f, 40f, Close);

            UiKit.Divider(t, Pad, 94f, W - 2f * Pad);
            UiKit.Heading(t, "Your quests", Pad, 106f, 200f);
            m_mineNote = UiKit.Label(t, "", Pad + 160f, 110f, ColW - 160f, 26f, UiKit.SizeSmall, TextAnchor.MiddleRight);
            m_mineNote.color = UiKit.Dim;
            UiKit.Heading(t, "Posted", Pad + ColW + Gap, 106f, 200f);
            m_postedNote = UiKit.Label(t, "", Pad + ColW + Gap + 120f, 110f, ColW - 120f, 26f, UiKit.SizeSmall, TextAnchor.MiddleRight);
            m_postedNote.color = UiKit.Dim;

            m_mine = UiKit.ScrollArea(t, Pad, ListTop, ColW, ListH, out _);
            m_posted = UiKit.ScrollArea(t, Pad + ColW + Gap, ListTop, ColW, ListH, out _);

            UiKit.Divider(t, Pad, H - 70f, W - 2f * Pad);
            m_status = UiKit.Label(t, "", Pad, H - 62f, W - 2f * Pad, 48f, UiKit.SizeSmall, TextAnchor.MiddleCenter);
            ShowHint();
        }

        private void ShowHint()
        {
            if (m_status == null) return;
            m_status.color = UiKit.Dim;
            m_status.text = $"Finishing a quest: {QuestBoard.RewardText()}.\n" +
                            $"Kills count once a hunt is taken. Handed-over trophies are destroyed. Abandoning a quest {QuestBoard.AbandonCostText()}.";
        }

        private void Say(string s, bool ok)
        {
            if (m_status == null) return;
            m_status.color = ok ? UiKit.Green : UiKit.Red;
            m_status.text = s;
            m_statusUntil = Time.time + 5f;
        }

        // ---------- the two lists ----------

        private void Rebuild()
        {
            Player p = Player.m_localPlayer;
            if (p == null || m_mine == null) return;
            float mineY = m_mine.anchoredPosition.y, postedY = m_posted.anchoredPosition.y;
            for (int i = m_mine.childCount - 1; i >= 0; i--) Destroy(m_mine.GetChild(i).gameObject);
            for (int i = m_posted.childCount - 1; i >= 0; i--) Destroy(m_posted.GetChild(i).gameObject);

            List<QuestBoard.Note> notes = m_board.Notes(p);
            m_sig = Sig(notes);
            // (No tuples or LINQ sorting by tuple here: the game's runtime has no System.ValueTuple.)
            var mine = new List<QuestBoard.Note>();
            foreach (QuestBoard.Note n in notes) if (n.Ready) mine.Add(n);
            foreach (QuestBoard.Note n in notes) if (n.Taken && !n.Ready) mine.Add(n);
            var posted = new List<QuestBoard.Note>();
            foreach (QuestBoard.Note n in notes) if (!n.Taken) posted.Add(n);

            m_sub.text = $"Hunts and trophies from the {QuestBoard.Biomes(p)}. {QuestBoard.NewPerDay} new quests are posted each day.";
            int ready = mine.Count(n => n.Ready);
            m_mineNote.text = ready > 0 ? UiKit.Col(UiKit.HexGreen, $"{ready} ready to hand in") : mine.Count > 0 ? $"{mine.Count} taken" : "";
            m_postedNote.text = posted.Count > 0 ? $"{posted.Count} to choose from" : "";

            float rowW = ColW - 22f;
            if (mine.Count == 0) Empty(m_mine, rowW, "You haven't taken any quests here. Pick one from the right.");
            for (int i = 0; i < mine.Count; i++)
                Row(UiKit.Group(m_mine, 0f, i * (RowH + RowGap), rowW, RowH), mine[i], rowW);
            UiKit.SetContentHeight(m_mine, Mathf.Max(1, mine.Count) * (RowH + RowGap));

            if (posted.Count == 0) Empty(m_posted, rowW, $"Nothing more posted for you today. {QuestBoard.NewPerDay} new quests go up each day.");
            for (int i = 0; i < posted.Count; i++)
                Row(UiKit.Group(m_posted, 0f, i * (RowH + RowGap), rowW, RowH), posted[i], rowW);
            UiKit.SetContentHeight(m_posted, Mathf.Max(1, posted.Count) * (RowH + RowGap));

            m_mine.anchoredPosition = new Vector2(m_mine.anchoredPosition.x, mineY);
            m_posted.anchoredPosition = new Vector2(m_posted.anchoredPosition.x, postedY);
        }

        private static void Empty(Transform list, float w, string s)
        {
            Text t = UiKit.Label(list, s, 8f, 10f, w - 16f, RowH, UiKit.SizeBody);
            t.color = UiKit.Dim;
        }

        private void Row(Transform r, QuestBoard.Note n, float w)
        {
            UiKit.Inset(r, 0f, 0f, w, RowH, n.Ready ? 0.55f : 0.38f);
            UiKit.Inset(r, 8f, 10f, 64f, 64f, 0.5f); // the icon's slot, as in the game's inventory
            Sprite icon = string.IsNullOrEmpty(n.Icon) ? null : UiKit.ItemIcon(n.Icon);
            UiKit.Icon(r, icon, 14f, 16f, 52f);

            const float tx = 84f;
            float btnW = n.Taken ? 112f : 96f;
            float textW = w - tx - btnW - 18f;
            Text name = UiKit.Label(r, n.Title, tx, 8f, textW, 28f, UiKit.SizeBody);
            name.color = n.Ready ? UiKit.Orange : UiKit.Beige;
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 12;
            name.resizeTextMaxSize = UiKit.SizeBody;

            string kind = $"{n.Biome} {(n.Hunt ? "hunt" : "trophies")}";
            string id = n.Id;
            if (!n.Taken)
            {
                Text sub = UiKit.Label(r, n.Hunt ? $"{kind}. Kills count once you take it" : kind, tx, 38f, textW, 24f, UiKit.SizeSmall);
                sub.color = UiKit.Dim;
                UiKit.Btn(r, "Take", w - btnW - 10f, (RowH - 40f) / 2f, btnW, 40f, () => Act(m_board.Take, id));
                return;
            }

            // Progress: a bar like the game's, and the count.
            float frac = n.Amount > 0 ? (float)n.Done / n.Amount : 0f;
            var bar = new UiKit.Bar(r, tx, 44f, textW - 96f, 12f, n.Done >= n.Amount ? UiKit.Green : UiKit.Orange);
            bar.Set(frac, n.Done >= n.Amount ? UiKit.Green : UiKit.Orange);
            Text count = UiKit.Label(r, $"{n.Done} / {n.Amount}", tx + textW - 90f, 36f, 90f, 26f, UiKit.SizeSmall, TextAnchor.MiddleRight);
            count.color = UiKit.Beige;
            Text sub2 = UiKit.Label(r, n.Hunt ? kind : $"{kind}, you carry {n.Carried}", tx, 58f, textW, 22f, UiKit.SizeSmall - 2);
            sub2.color = n.Ready ? UiKit.Green : UiKit.Dim;

            Button hand = UiKit.Btn(r, n.Hunt ? "Hand in" : "Hand over", w - btnW - 10f, 8f, btnW, 34f, () => Act(m_board.HandIn, id), UiKit.SizeSmall);
            hand.interactable = n.Ready;
            bool confirming = m_confirmId == id && Time.time <= m_confirmUntil;
            Button ab = UiKit.Btn(r, confirming ? "Sure?" : "Abandon", w - btnW - 10f, 46f, btnW, 30f, () => AskAbandon(id), UiKit.SizeSmall - 1);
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
                Say($"Abandoning a quest {QuestBoard.AbandonCostText()}. Click again to abandon it.", false);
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
