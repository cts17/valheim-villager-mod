using System;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// E on a villager nobody has hired: who they are, and what you can do about it. A wanderer can be hired, given a hand with
    /// their errand, or sent away. A stranger at your settlement stone who offers to join (Petition) can be taken in for less,
    /// or sent away. This is the only way to deal with them, apart from helping one up who's been knocked out.
    /// </summary>
    internal class WandererWindow : UiWindow<WandererWindow>
    {
        private const float W = 460f, Pad = 28f, BtnH = 42f, NoteH = 24f, RowH = BtnH + NoteH + 12f, Top = 146f;

        private Villager m_v;
        private RectTransform m_body;
        private string m_sig = "";
        private int m_rows;
        private float m_refreshAt, m_y;

        public static bool Open(Villager v, Player p)
        {
            if (v == null || p == null || !v.IsWanderer || v.IsDown) return false;
            if (HirePending.Has(v.Zdo.m_uid)) { p.Message(MessageHud.MessageType.Center, $"{v.VName} is just joining you"); return true; }
            int rows = Rows(v);
            return Show("VLG_WandererWindow", W, Top + rows * RowH + Pad - 8f, "wanderer's panel", w => { w.m_v = v; w.m_rows = rows; }) != null;
        }

        private static bool Food => HiringConfig.Current.HireWithFood;

        /// <summary>How many buttons they get, which sets the window's height.</summary>
        private static int Rows(Villager v) => Petition.Offers(v) ? 2 : 2 + (Food ? 1 : 0) + (Errands.Of(v).Valid ? 1 : 0);

        protected override bool StillWanted(Player p) =>
            m_v != null && m_v.IsWanderer && !m_v.IsDown && Vector3.Distance(p.transform.position, m_v.transform.position) <= 8f;

        protected override void Build()
        {
            var go = new GameObject("body", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            UiKit.Place(go, 0f, 0f, W, Top + m_rows * RowH + Pad - 8f);
            m_body = (RectTransform)go.transform;
            Redraw();
        }

        protected override void Tick(Player p)
        {
            Approach.WindowOpen(m_v, p); // they stay while you talk
            if (Time.time < m_refreshAt) return;
            m_refreshAt = Time.time + 0.25f;
            if (Rows(m_v) != m_rows) { Villager v = m_v; Close(); Open(v, p); return; } // they've just made an offer, or taken it back
            if (Sig(p) != m_sig && !ZInput.GetMouseButton(0)) Redraw(); // never mid-click
        }

        private string Sig(Player p)
        {
            Errands.ForPanel(m_v, p, out string quest, out string note, out bool can);
            return $"{Petition.Offers(m_v)}|{Petition.WouldJoinIf(m_v)}|{Petition.Cost(m_v)}|{Errands.Cost(m_v, p)}|{Coins(p)}|{quest}|{note}|{can}|{m_v.IsLeaving}|{m_v.CanLeadMore(p)}|{Food && m_v.FoodToHire(p) != null}";
        }

        private static int Coins(Player p) => p.GetInventory().CountItems("$item_coins");

        private void Redraw()
        {
            Player p = Player.m_localPlayer;
            if (p == null || m_v == null || !m_v.IsValid || m_body == null) return;
            for (int i = m_body.childCount - 1; i >= 0; i--) Destroy(m_body.GetChild(i).gameObject);
            m_sig = Sig(p);
            Transform t = m_body;
            Villager v = m_v;

            UiKit.Title(t, v.VName, Pad, 18f, W - 2f * Pad);
            Line(t, $"From the {HiringConfig.Names[v.BiomeTier]}, {Leveling.Label(v, false)}", 58f, 22f, UiKit.Beige);
            if (Traits.Of(v).Length > 0) Line(t, Traits.Names(v), 80f, 22f, UiKit.Dim);
            bool offers = Petition.Offers(v);
            bool mine = !Petition.Visiting(v) || Petition.MayAnswer(v, p);
            string says = offers ? $"Offers to join {(mine ? "the" : Petition.OwnerName(v) + "'s")} settlement as a {Villager.JobName(Petition.Job(v)).ToLowerInvariant()}."
                : mine ? Petition.WouldJoinIf(v) : "";
            if (says.Length > 0) Line(t, says, 102f, 42f, UiKit.Orange);

            m_y = Top;
            int coins = Coins(p);
            if (offers)
            {
                int cost = Petition.Cost(v);
                Row(t, $"Accept their offer: {cost} coins", !mine ? $"Only for {Petition.OwnerName(v)} to decide" : coins < cost ? $"You have {coins} coins" : "Moves in, with a bed at the inn",
                    mine && coins >= cost, () => { Petition.Accept(v, p); CloseIfPaid(); });
            }
            else
            {
                int cost = Errands.Cost(v, p);
                bool room = v.CanLeadMore(p);
                string full = "You can't lead any more villagers. Settle one first";
                Row(t, $"Hire: {cost} coins", !room ? full : coins < cost ? $"You have {coins} coins" : "Joins you as a companion",
                    room && coins >= cost, () => { v.HireFromPanel(p); CloseIfPaid(); });
                if (Food)
                {
                    int need = VillagerConfig.HireFoodAmount.Value;
                    ItemDrop.ItemData food = v.FoodToHire(p);
                    Row(t, $"Hire: {need} of one food", !room ? full : food == null ? "You don't carry enough of any" : $"Takes {need} {Localization.instance.Localize(food.m_shared.m_name)}",
                        room && food != null, () => { v.HireWithFoodFromPanel(p); CloseIfPaid(); });
                }
                if (Errands.Of(v).Valid)
                {
                    Errands.ForPanel(v, p, out string quest, out string note, out bool can);
                    Row(t, quest, note, can, () => { Errands.TakeOn(v, p); m_refreshAt = Time.time + 0.3f; });
                }
            }
            Row(t, "Send away", v.IsLeaving ? "Already leaving" : !mine ? $"Only for {Petition.OwnerName(v)} to decide" : "Walks off for good",
                mine && !v.IsLeaving, () => { v.AskToLeave(p); Close(); });
        }

        private static void Line(Transform t, string s, float y, float h, Color c)
        {
            Text l = UiKit.Label(t, s, Pad, y, W - 2f * Pad, h, UiKit.SizeSmall, TextAnchor.UpperCenter);
            l.color = c;
        }

        /// <summary>A button with a word about it below. A greyed one still answers a click, by saying why.</summary>
        private void Row(Transform t, string label, string note, bool can, Action act)
        {
            Button b = UiKit.Btn(t, label, Pad, m_y, W - 2f * Pad, BtnH, () =>
            {
                if (can) act();
                else Player.m_localPlayer?.Message(MessageHud.MessageType.Center, note);
            }, UiKit.SizeBody);
            UiKit.Greyed(b, !can);
            Line(t, note, m_y + BtnH + 2f, NoteH, UiKit.Dim);
            m_y += RowH;
        }

        private void CloseIfPaid()
        {
            if (m_v == null || !m_v.IsWanderer || HirePending.Has(m_v.Zdo.m_uid)) Close();
        }
    }
}
