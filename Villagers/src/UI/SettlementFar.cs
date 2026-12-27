using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// The Villagers tab's rows for those who live here but aren't near you: in your party and left somewhere, or out at a
    /// work camp. They stay on the list, from what the server knows of them (Roster), with their shifts, the companion's
    /// mark, the map and the way home.
    /// </summary>
    internal partial class SettlementPanel
    {
        /// <summary>Your villagers who live here and aren't loaded on your game.</summary>
        private List<Roster.Entry> Far()
        {
            var here = new HashSet<ZDOID>();
            foreach (Villager v in Villager.Instances) if (v && v.IsValid) here.Add(v.Zdo.m_uid);
            return Roster.List.Where(e => !e.Fallen && e.HasHome && Vector3.Distance(e.Home, Center) < 3f && !here.Contains(e.Id)).ToList();
        }

        private void BuildFarRow(Transform r, Roster.Entry first, float rowW, float rowH)
        {
            Roster.Entry Now() => Roster.Find(first.Id) ?? first; // each answer from the server is a new list
            Player Me() => Player.m_localPlayer;
            string who = first.Name;
            UiKit.Inset(r, 0f, 0f, rowW, rowH, 0.3f);

            const float face = 60f, tx = face + 18f;
            Image look = UiKit.Icon(r, VillagerIcons.For(first.Mode, first.Job, first.Role), 4f + 8f, (rowH - face) / 2f + 8f, face - 16f);
            look.raycastTarget = false;
            Text name = UiKit.Label(r, who, tx, 8f, 380f, 28f, 20);
            name.color = UiKit.Orange;
            HoverHint tip = UiKit.Tip(name, "");
            Text job = UiKit.Label(r, "", tx, 36f, 490f, 22f, UiKit.SizeSmall);
            m_refreshers.Add(() =>
            {
                Roster.Entry e = Now();
                look.sprite = VillagerIcons.For(e.Mode, e.Job, e.Role);
                string does = e.HasShifts ? Villager.ShiftText(e.Shifts, false) : Villager.JobName((Villager.JobType)Mathf.Clamp(e.Job, 0, Villager.JobCount - 1));
                string doing = e.Mode == (int)Villager.Mode.Follow ? "following" : e.Mode == (int)Villager.Mode.Wait ? "waiting" : "working";
                Player p = Me();
                string where = p != null ? ", " + Roster.Where(e, p.transform.position) : "";
                string line = does + "   " + UiKit.Col(UiKit.HexDim, doing + where);
                if (job.text != line) job.text = line;
                tip.Set(who, (Leveling.On ? $"Level {e.Level}\n" : "") + (e.Status.Length > 0 ? e.Status + "\n" : "") + "Not near you: their panel opens once they are");
            });

            // the same columns as the rows of those who are near
            const float S = 48f, step = 54f;
            float x0 = rowW - 7f * step, y = (rowH - S) / 2f;
            float X(int k) => x0 + k * step;
            PartyUi.Make(r, Now, X(0), y, S, Soon, out Action mark);
            mark();
            m_refreshers.Add(mark);
            if (first.HasShifts)
                for (int i = 0; i < ShiftUi.Three.Length; i++) FarSlot(r, Now, ShiftUi.Three[i], X(1 + i), y, S);
            UiKit.IconBtn(r, "piece:piece_cartographytable|Wishbone", "Map", X(4), y, S, S, () =>
            {
                Vector3 at = Now().Pos;
                Close();
                Roster.ShowOnMap(at);
            }, $"Show {who} on the map");
            if (first.Mode == (int)Villager.Mode.Work) return; // at a work camp: they come back by themselves
            UiKit.IconBtn(r, VillagerIcons.WorkHere, "Send home", X(5), y, S, S, () =>
            {
                SendHome.AskFar(Me(), first.Id);
                Roster.AskSoon(1.5f);
            }, $"Work here\n{who} leaves your party and starts their jobs at this settlement, wherever they are now");
        }

        /// <summary>One of their shifts: a click picks a job, or for the moon puts them on the night watch or back to bed.</summary>
        private void FarSlot(Transform r, Func<Roster.Entry> now, Villager.Slot slot, float x, float y, float size)
        {
            var b = new UiKit.IconButton(r, null, "", x, y, size, size, () =>
            {
                Roster.Entry e = now();
                if (slot == Villager.Slot.Night) { PickFar(e, slot, e.Shifts.NightWatch ? ShiftRules.None : ShiftRules.Guard); return; }
                ShowPicker(e.Name, slot, ShiftUi.JobIn(e.Shifts, slot), j => FarOrders.Why(e, m_banner, slot, j), j =>
                {
                    string why = FarOrders.Why(e, m_banner, slot, j);
                    return ShiftUi.ChoiceName(slot, j) + (why.Length > 0 ? "\n" + why : "");
                }, j => PickFar(e, slot, j));
            }, "", UiKit.SizeSmall);
            UiKit.Icon(r, ShiftUi.Mark(slot), x + 3f, y + 3f, Mathf.Round(size * 0.3f)).raycastTarget = false;
            Action refresh = () =>
            {
                ShiftRules.Slots s = now().Shifts;
                b.Set(ShiftUi.Picture(s, slot), Villager.SlotText(s, slot));
                b.Dim(ShiftUi.JobIn(s, slot) < 0 && slot != Villager.Slot.Evening);
                b.Hint.Set($"{ShiftUi.Name(slot)}: {Villager.SlotText(s, slot)}", slot != Villager.Slot.Night ? "Click to pick another"
                    : s.NightWatch ? "Click to give them their nights back" : "Click to put them on the night watch: they'd sleep by day");
            };
            refresh();
            m_refreshers.Add(refresh);
        }

        private void PickFar(Roster.Entry e, Villager.Slot slot, int job)
        {
            CloseJobPicker();
            Player p = Player.m_localPlayer;
            if (p == null || !FarOrders.RequestSlot(p, e, m_banner, slot, job)) return;
            p.Message(MessageHud.MessageType.Center, slot == Villager.Slot.Night
                    ? job >= 0 ? $"{e.Name} takes the night watch, and sleeps by day" : $"{e.Name} is off the night watch"
                : slot == Villager.Slot.Day ? $"{e.Name} is now a {Villager.JobName((Villager.JobType)job)}"
                : job < 0 ? $"{e.Name} has the evening off" : $"{e.Name} works as a {Villager.JobName((Villager.JobType)job)} in the evening");
        }
    }
}
