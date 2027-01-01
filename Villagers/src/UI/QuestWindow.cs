using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>The quest board's window: the notices up for everyone, what villagers ask for, then the quests you've taken.</summary>
    internal class QuestWindow : KitWindow<QuestWindow>
    {
        private enum Tab { Notices, Asked, Mine }

        private QuestBoard m_board;
        private Tab m_tab;
        // null: the first one. "": none, so a second press of the button can't act on the next quest.
        private readonly string[] m_picks = new string[3];

        public static bool Open(QuestBoard board, Player p)
        {
            if (board == null || p == null) return false;
            if (Shown != null && Shown.m_board == board) return true;
            // the side of the board you stand at picks the tab: the front the notices, the back what villagers ask for
            bool back = Vector3.Dot(p.transform.position - board.transform.position, board.transform.forward) < 0f;
            return Open("VLG_Quests", "quest board's window", false, w => { w.m_board = board; w.m_tab = back ? Tab.Asked : Tab.Notices; }) != null;
        }

        protected override bool StillWanted(Player p) =>
            m_board != null && m_board.Usable(out _) && Vector3.Distance(p.transform.position, m_board.transform.position) <= 8f;

        private string Pick { get => m_picks[(int)m_tab]; set => m_picks[(int)m_tab] = value; }

        protected override void Describe(Page page)
        {
            Player p = Player.m_localPlayer;
            List<QuestBoard.Note> all = m_board.Notes(p);
            List<QuestBoard.Note> notices = all.Where(n => !n.Taken && !n.Villager).ToList(), asked = all.Where(n => !n.Taken && n.Villager).ToList(), mine = all.Where(n => n.Taken).ToList();
            bool ready = mine.Exists(n => n.Ready);
            page.Id = m_tab.ToString();
            page.Icon = VillagerIcons.Find("piece:sign|Wood");
            page.Title = "Quest board";
            page.Sub = $"{QuestBoard.NewPerDay} a day";
            void T(string name, Tab t, int n, bool hot) => page.Tab(name, m_tab == t, () => m_tab = t, n == 0 ? "" : hot ? UiKit.Col(KitLook.HexGood, n.ToString()) : n.ToString());
            T("Notices", Tab.Notices, notices.Count, false);
            T("Villagers", Tab.Asked, asked.Count, false);
            T("My quests", Tab.Mine, mine.Count, ready);

            List<QuestBoard.Note> list = m_tab == Tab.Mine ? mine.OrderBy(n => n.Ready ? 0 : 1).ToList() : m_tab == Tab.Asked ? asked : notices.OrderBy(n => n.Hunt ? 0 : 1).ToList();
            int at = list.FindIndex(n => n.Id == Pick);
            if (at < 0 && Pick != "" && list.Count > 0) at = 0;
            if (at >= 0) Pick = list[at].Id;
            page.PickId = Pick ?? "";

            string cap = "";
            for (int i = 0; i < list.Count; i++)
            {
                QuestBoard.Note n = list[i];
                string c = m_tab == Tab.Mine ? n.Ready ? "Done" : "Active" : m_tab == Tab.Asked ? "Requests" : n.Hunt ? "Hunts" : "Trophies";
                if (c != cap) page.Left.Cap(cap = c);
                Row r = page.Left.Row(UiKit.ItemIcon(n.Icon), n.Name, "", m_tab == Tab.Mine ? $"{Have(n)}/{n.Amount}" : m_tab == Tab.Asked ? n.By : n.Amount.ToString(), i == at, () => Pick = n.Id);
                r.Star = n.Elite;
                if (n.Ready) r.RightColor = KitLook.Good;
            }
            Parts b = page.Body, f = page.Foot;
            if (list.Count == 0)
            {
                b.Head(page.Icon, m_tab == Tab.Mine ? "None taken" : m_tab == Tab.Asked ? "No requests" : "None left today", "");
                if (m_tab == Tab.Asked) b.More("Needs a Bailiff. Workers above level 10 ask, once a day each");
                return;
            }
            if (at < 0) { b.Head(page.Icon, "Quest board", ""); b.Text("Pick a quest"); return; }
            Quest(b, f, list[at]);
        }

        /// <summary>Killed so far, or handed over with what's in the pack.</summary>
        private static int Have(QuestBoard.Note n) => n.Hunt ? n.Done : Mathf.Min(n.Amount, n.Done + n.Carried);

        private void Quest(Parts b, Parts f, QuestBoard.Note n)
        {
            b.Head(UiKit.ItemIcon(n.Icon), n.Name, n.Villager ? $"From {n.By}" : $"{(n.Elite ? "Elite " : "")}{(n.Hunt ? "hunt" : "trophies")}, {n.Biome}");
            var c = new Cost { Label = n.Hunt ? "Kill" : "Bring" };
            c.Needs.Add(new Need { Icon = UiKit.ItemIcon(n.Icon), Name = n.Name, Count = n.Taken || !n.Hunt ? $"{Have(n)} / {n.Amount}" : n.Amount.ToString(), Short = n.Taken && Have(n) < n.Amount });
            b.Add(c);
            if (n.Villager)
            {
                b.Fact($"For {n.By}", $"Happier, learns {n.Xp:0}");
                b.More("No coins, just thanks");
            }
            else
            {
                var pay = new Cost { Label = "Pay" };
                pay.Needs.Add(new Need { Icon = UiKit.ItemIcon("Coins"), Name = "Coins", Count = n.Coins.ToString() });
                b.Add(pay);
                b.More("+ settlement happiness");
            }
            if (n.Elite) b.More("Elite: dangerous, pays more");
            string id = n.Id;
            if (!n.Taken)
            {
                if (n.Hunt) b.More("Kills count once taken");
                f.Big("Accept", () => Act(m_board.Take, id));
                return;
            }
            if (!n.Hunt && n.Done > 0) b.Fact("Delivered", n.Done.ToString());
            if (n.Ready) f.Big(n.Hunt ? "Deliver" : $"Deliver {Mathf.Min(n.Carried, n.Amount - n.Done)}", () => Act(m_board.HandIn, id));
            else f.Big(n.Hunt ? "Not done yet" : "None carried", null, false);
            string cost = Needs.On ? n.Villager ? $"Giving up costs {n.By} happiness" : "Giving up costs happiness" : "";
            b.Text(cost, true);
            f.Small("Give up", () => Act(m_board.Abandon, id), true, "Yes");
        }

        private delegate bool BoardAct(Player p, string id, out string msg);

        private void Act(BoardAct what, string id)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            try
            {
                bool ok = what(p, id, out string msg);
                if (ok && !m_board.Notes(p).Exists(n => n.Id == id && n.Taken == (m_tab == Tab.Mine))) Pick = "";
                if (!string.IsNullOrEmpty(msg)) p.Message(ok ? MessageHud.MessageType.TopLeft : MessageHud.MessageType.Center, msg);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Villagers: a quest board button failed: " + e);
                p.Message(MessageHud.MessageType.Center, "Failed (see the log)");
            }
        }
    }
}
