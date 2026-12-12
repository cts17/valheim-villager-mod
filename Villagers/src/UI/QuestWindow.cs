using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.60.5: the quest board, read like a board: each of the player's quests is a note pinned up in a grid. A note on
    /// offer has Take; a taken one shows its progress, Hand in (or Hand over, for trophies) when there's something to
    /// hand in, and Abandon (a second click within 5 s confirms; it costs half the reward). Esc or walking away closes it.
    /// </summary>
    internal class QuestWindow : MonoBehaviour
    {
        private const float W = 1100f, H = 780f;
        private const float Pad = 36f;
        private const float ListTop = 112f;
        private const float ListH = H - ListTop - 74f;
        private const int Cols = 3;
        private const float NoteGap = 14f;
        private const float NoteH = 158f;

        private static QuestWindow s_open;
        public static bool IsOpen => s_open != null;

        private QuestBoard m_board;
        private Text m_sub, m_status;
        private RectTransform m_list;
        private float m_tick, m_statusUntil;
        private int m_sig;
        private string m_confirmId;
        private float m_confirmUntil;

        private static readonly Color Paper = new Color(0.86f, 0.78f, 0.62f, 0.97f);
        private static readonly Color PaperTaken = new Color(0.93f, 0.86f, 0.66f, 0.99f);
        private static readonly Color Ink = new Color(0.20f, 0.13f, 0.07f, 1f);
        private static readonly Color InkDim = new Color(0.38f, 0.29f, 0.19f, 1f);
        private static readonly Color InkGood = new Color(0.16f, 0.42f, 0.12f, 1f);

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
            m_sub = UiKit.Label(t, "", Pad, 60f, W - 2f * Pad - 140f, 26f, UiKit.SizeSmall);
            m_sub.color = UiKit.Dim;
            UiKit.Btn(t, "Close", W - Pad - 120f, 24f, 120f, 40f, Close);
            UiKit.Divider(t, Pad, 98f, W - 2f * Pad);

            // The board itself: a dark wood backing the notes are pinned to.
            UiKit.Inset(t, Pad - 6f, ListTop - 6f, W - 2f * Pad + 12f, ListH + 12f, 0.5f);
            m_list = UiKit.ScrollArea(t, Pad, ListTop, W - 2f * Pad, ListH, out _);

            UiKit.Divider(t, Pad, H - 66f, W - 2f * Pad);
            m_status = UiKit.Label(t, "", Pad, H - 58f, W - 2f * Pad, 40f, UiKit.SizeSmall, TextAnchor.MiddleCenter);
            ShowHint();
        }

        private void ShowHint()
        {
            if (m_status == null) return;
            m_status.color = UiKit.Dim;
            m_status.text = $"Finishing a quest: {QuestBoard.RewardText()}. Abandoning a taken quest {QuestBoard.AbandonCostText()}.\n" +
                            "Kills count once a hunt is taken. Handed-over trophies are destroyed.";
        }

        private void Say(string s, bool ok)
        {
            if (m_status == null) return;
            m_status.color = ok ? UiKit.Green : UiKit.Red;
            m_status.text = s;
            m_statusUntil = Time.time + 5f;
        }

        // ---------- the notes ----------

        private void Rebuild()
        {
            Player p = Player.m_localPlayer;
            if (p == null || m_list == null) return;
            float keepY = m_list.anchoredPosition.y;
            for (int i = m_list.childCount - 1; i >= 0; i--) Destroy(m_list.GetChild(i).gameObject);

            List<QuestBoard.Note> notes = m_board.Notes(p);
            m_sig = Sig(notes);
            int taken = notes.Count(n => n.Taken);
            m_sub.text = $"Your quests, from the {QuestBoard.Biomes(p)}: {notes.Count - taken} on offer, {taken} taken. " +
                         $"{QuestBoard.NewPerDay} new each day.";

            // Taken quests first (ready ones at the very top), then what's on offer, oldest first.
            // (No tuples here: the game's runtime has no System.ValueTuple, and the window fails to load with one.)
            var order = new List<QuestBoard.Note>();
            for (int rank = 0; rank < 3; rank++)
                foreach (QuestBoard.Note n in notes)
                    if ((n.Ready ? 0 : n.Taken ? 1 : 2) == rank) order.Add(n);
            notes = order;

            float listW = W - 2f * Pad - 22f;
            float noteW = (listW - (Cols - 1) * NoteGap) / Cols;
            if (notes.Count == 0)
            {
                Text empty = UiKit.Label(m_list, $"Nothing posted for you right now. {QuestBoard.NewPerDay} new quests go up each day.",
                    8f, 10f, listW - 16f, 60f, UiKit.SizeBody);
                empty.color = UiKit.Dim;
            }
            for (int i = 0; i < notes.Count; i++)
            {
                int row = i / Cols, col = i % Cols;
                NoteCard(UiKit.Group(m_list, col * (noteW + NoteGap), 6f + row * (NoteH + NoteGap), noteW, NoteH), notes[i], noteW);
            }
            int rows = (notes.Count + Cols - 1) / Cols;
            UiKit.SetContentHeight(m_list, 12f + Mathf.Max(1, rows) * (NoteH + NoteGap));
            m_list.anchoredPosition = new Vector2(m_list.anchoredPosition.x, keepY);
        }

        private void NoteCard(Transform r, QuestBoard.Note n, float w)
        {
            GameObject paper = UiKit.Box(r, n.Taken ? PaperTaken : Paper);
            UiKit.Place(paper, 0f, 0f, w, NoteH);
            // A pin at the top.
            GameObject pin = UiKit.Box(r, new Color(0.55f, 0.12f, 0.08f, 1f));
            UiKit.Place(pin, w / 2f - 6f, 4f, 12f, 12f);

            Sprite icon = string.IsNullOrEmpty(n.Icon) ? null : UiKit.ItemIcon(n.Icon);
            float textX = 14f;
            if (icon != null) { UiKit.Icon(r, icon, 12f, 26f, 52f); textX = 74f; }

            Text kind = UiKit.Label(r, $"{(n.Hunt ? "Hunt" : "Trophies")} · {n.Biome}", textX, 20f, w - textX - 10f, 22f, UiKit.SizeSmall);
            kind.color = InkDim;
            Text title = UiKit.Label(r, n.Title, textX, 42f, w - textX - 10f, 52f, UiKit.SizeBody);
            title.color = Ink;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 12;
            title.resizeTextMaxSize = UiKit.SizeBody;

            string state;
            if (!n.Taken) state = n.Hunt ? "On offer. Kills count once you take it" : "On offer";
            else if (n.Hunt) state = n.Done >= n.Amount ? $"Done: {n.Done} of {n.Amount}" : $"Taken: {n.Done} of {n.Amount} killed";
            else state = $"Taken: {n.Done} of {n.Amount} handed over, you carry {n.Carried}";
            Text st = UiKit.Label(r, state, 14f, 96f, w - 28f, 20f, UiKit.SizeSmall);
            st.color = n.Ready ? InkGood : InkDim;

            const float bh = 32f;
            float by = NoteH - bh - 8f;
            string id = n.Id;
            if (!n.Taken)
            {
                UiKit.Btn(r, "Take", w - 110f, by, 98f, bh, () => Act(m_board.Take, id), UiKit.SizeSmall);
                return;
            }
            Button hand = UiKit.Btn(r, n.Hunt ? "Hand in" : "Hand over", w - 124f, by, 112f, bh,
                () => Act(m_board.HandIn, id), UiKit.SizeSmall);
            hand.interactable = n.Ready;
            bool confirming = m_confirmId == id && Time.time <= m_confirmUntil;
            UiKit.Btn(r, confirming ? "Sure? Abandon" : "Abandon", 12f, by, confirming ? 150f : 104f, bh, () => AskAbandon(id), UiKit.SizeSmall);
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
