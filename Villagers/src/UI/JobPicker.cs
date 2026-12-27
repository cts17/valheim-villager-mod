using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// The Day and Evening buttons on the Villagers tab open a picker with every choice at once (one click),
    /// instead of stepping to the next job on each click. Drawn over the settlement panel; Cancel or a choice closes it.
    /// </summary>
    internal partial class SettlementPanel
    {
        private GameObject m_picker;

        private void CloseJobPicker()
        {
            if (m_picker != null) Destroy(m_picker);
            m_picker = null;
        }

        /// <summary>For the day or the evening. Jobs that aren't open yet, or that they won't do, are greyed and say why on hover.</summary>
        private void OpenJobPicker(Villager v, Villager.Slot slot)
        {
            CloseJobPicker();
            Player p = Player.m_localPlayer;
            if (v == null || !v.IsValid || p == null) return;
            if (!v.IsMine(p)) { p.Message(MessageHud.MessageType.Center, $"{v.VName} works for {v.OwnerName}"); return; }

            ShowPicker(v.VName, slot, ShiftUi.JobIn(v, slot), job => ShiftUi.Why(v, slot, job), job => ShiftUi.ChoiceTip(v, slot, job), job => PickJob(v, slot, job));
        }

        /// <summary>The picker itself: the job they have now, why one can't be picked (or ""), a choice's hover, and what a click does.</summary>
        private void ShowPicker(string who, Villager.Slot slot, int current, Func<int, string> why, Func<int, string> tip, Action<int> pick)
        {
            CloseJobPicker();
            List<int> jobs = ShiftUi.Choices(slot);

            // A shade over the whole panel that catches clicks, and a box in the middle.
            m_picker = UiKit.Box(transform, new Color(0f, 0f, 0f, 0.6f));
            m_picker.name = "job picker";
            m_picker.GetComponent<Image>().raycastTarget = true;
            UiKit.Place(m_picker, 0f, 0f, W, H);
            m_picker.transform.SetAsLastSibling();
            Transform pt = m_picker.transform;

            const int cols = 4;
            const float bw = 220f, bh = 48f, gx = 10f, gy = 8f, pad = 24f, head = 64f;
            int rows = (jobs.Count + cols - 1) / cols;
            float boxW = cols * bw + (cols - 1) * gx + 2f * pad;
            float boxH = head + rows * (bh + gy) + 64f;
            float bx = (W - boxW) / 2f, by = (H - boxH) / 2f;
            Transform box = UiKit.Group(pt, bx, by, boxW, boxH);
            Image back = UiKit.SpriteBox(box, "woodpanel_settings", Color.white, new Color(0.18f, 0.13f, 0.09f, 0.98f));
            UiKit.Place(back.gameObject, 0f, 0f, boxW, boxH);
            GameUi.DressPanel(back.gameObject); // the game's dark panel art, not the light settings wood
            UiKit.Inset(box, 6f, 6f, boxW - 12f, boxH - 12f, 0.55f);
            string what = slot == Villager.Slot.Evening ? "evening job" : "day job";
            Text title = UiKit.Label(box, $"Choose {who}'s {what}", pad, 18f, boxW - 2f * pad, 36f, UiKit.SizeHeading);
            title.color = UiKit.Orange;
            if (slot == Villager.Slot.Evening) UiKit.Tip(title, "Evening jobs run from the end of the day's work until bedtime. A villager who isn't keen on one misses their evening off, and it costs half a day's wage more");

            for (int i = 0; i < jobs.Count; i++)
            {
                int job = jobs[i];
                float x = pad + (i % cols) * (bw + gx);
                float y = head + (i / cols) * (bh + gy);
                string name = ShiftUi.ChoiceName(slot, job);
                Button b = UiKit.Tab(box, name, x, y, bw, bh, () => pick(job));
                UiKit.SetTabSelected(b, job == current);
                if (why(job).Length > 0) UiKit.Greyed(b, true);
                UiKit.Hint(b, tip(job));
                // the icon through ButtonIcon, which moves the name over, instead of spaces in front of it.
                Sprite icon = job < 0 ? null : VillagerIcons.For((int)Villager.Mode.Work, job, 0);
                if (icon != null) UiKit.ButtonIcon(b, icon, bh - 12f);
            }
            UiKit.Btn(box, "Cancel", boxW - pad - 140f, boxH - 52f, 140f, 40f, CloseJobPicker, UiKit.SizeSmall);
        }

        private void PickJob(Villager v, Villager.Slot slot, int job)
        {
            CloseJobPicker();
            Player p = Player.m_localPlayer;
            if (v == null || !v.IsValid || p == null) return;
            if (v.RequestSlot(p, slot, job)) // false when it isn't open yet or they won't (it says why)
                p.Message(MessageHud.MessageType.Center, slot == Villager.Slot.Day ? $"{v.VName} is now a {Villager.JobName((Villager.JobType)job)}"
                    : job < 0 ? $"{v.VName} has the evening off" : $"{v.VName} works as a {Villager.JobName((Villager.JobType)job)} in the evening");
            Soon();
        }
    }
}
