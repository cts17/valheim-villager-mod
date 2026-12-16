using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.79.0: the Job, 2nd job and 3rd job buttons on the Villagers tab open a picker with every choice at once (one click),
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

        /// <summary>slot 1 = the main job, 2 and 3 = the second and third jobs.</summary>
        private void OpenJobPicker(Villager v, int slot)
        {
            CloseJobPicker();
            Player p = Player.m_localPlayer;
            if (v == null || !v.IsValid || p == null) return;
            if (!v.IsMine(p)) { p.Message(MessageHud.MessageType.Center, $"{v.VName} works for {v.OwnerName}"); return; }

            // The choices.
            var jobs = new List<int>();
            if (slot == 1) { for (int i = 0; i < Villager.JobCount; i++) if (Villager.Offered(i)) jobs.Add(i); }
            else
            {
                jobs.Add(-1);
                foreach (Villager.JobType j in JobScheduler.Extras) jobs.Add((int)j);
            }
            int current = slot == 1 ? (int)v.Job : v.ExtraJob(slot);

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
            UiKit.Inset(box, 6f, 6f, boxW - 12f, boxH - 12f, 0.55f);
            string what = slot == 1 ? "job" : slot == 2 ? "second job" : "third job";
            Text title = UiKit.Label(box, $"Choose {v.VName}'s {what}", pad, 18f, boxW - 2f * pad, 36f, UiKit.SizeHeading);
            title.color = UiKit.Orange;

            for (int i = 0; i < jobs.Count; i++)
            {
                int job = jobs[i];
                float x = pad + (i % cols) * (bw + gx);
                float y = head + (i / cols) * (bh + gy);
                string name = job < 0 ? "None" : Villager.JobName((Villager.JobType)job);
                Button b = UiKit.Tab(box, name, x, y, bw, bh, () => PickJob(v, slot, job));
                UiKit.SetTabSelected(b, job == current);
                if (job >= 0 && !Tiers.JobOpen((Villager.JobType)job, Tiers.Of(v))) // 0.120.0
                {
                    UiKit.Greyed(b, true);
                    UiKit.Hint(b, Tiers.OpensAt(Tiers.JobTier((Villager.JobType)job)));
                }
                // 0.107.1: the icon through ButtonIcon, which moves the name over, instead of spaces in front of it.
                Sprite icon = job < 0 ? null : VillagerIcons.For((int)Villager.Mode.Work, job, 0);
                if (icon != null) UiKit.ButtonIcon(b, icon, bh - 12f);
            }
            UiKit.Btn(box, "Cancel", boxW - pad - 140f, boxH - 52f, 140f, 40f, CloseJobPicker, UiKit.SizeSmall);
            if (slot != 1)
            {
                Text note = UiKit.Label(box, "Second and third jobs are done when the main job (one that makes things) has nothing to do.",
                    pad, boxH - 48f, boxW - 2f * pad - 160f, 36f, UiKit.SizeSmall - 2);
                note.color = UiKit.Dim;
            }
        }

        private void PickJob(Villager v, int slot, int job)
        {
            CloseJobPicker();
            Player p = Player.m_localPlayer;
            if (v == null || !v.IsValid || p == null) return;
            if (slot == 1)
            {
                if (v.RequestJob(p, (Villager.JobType)job)) // 0.120.0: false when the tier hasn't opened it (it says why)
                    p.Message(MessageHud.MessageType.Center, $"{v.VName} is now a {Villager.JobName((Villager.JobType)job)}");
            }
            else
            {
                if (v.RequestExtraJobTo(p, slot, job)) p.Message(MessageHud.MessageType.Center, job < 0 ? $"{v.VName} has no {(slot == 2 ? "second" : "third")} job"
                    : $"{v.VName}'s {(slot == 2 ? "second" : "third")} job: {Villager.JobName((Villager.JobType)job)}");
            }
            Soon();
        }
    }
}
