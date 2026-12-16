using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.120.0: the Bard's song picker, opened from the Bard (Songs) or from the Tavern sign. One row per track in
    /// BardTracks: Play now starts it straight away (or first thing when the evening music starts), Queue adds it to
    /// the list played next. The pick and the queue live on the Bard, so everyone sees and hears the same.
    /// </summary>
    internal class SongWindow : UiWindow<SongWindow>
    {
        private const float W = 640f, Pad = 30f, RowH = 44f;
        private const int MaxRows = 10;

        private Villager m_bard;
        private Vector3 m_from;
        private Text m_now, m_queue, m_status;
        private float m_refreshAt, m_statusUntil;

        /// <summary>Opens the picker for this Bard; from the Tavern sign, for the settlement's Bard there.</summary>
        public static bool Open(Villager bard, Vector3 from)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return false;
            if (bard == null || !bard.IsValid)
            {
                p.Message(MessageHud.MessageType.Center, "No Bard is at work here. Hire one at Town to pick the songs");
                return false;
            }
            int rows = Mathf.Min(BardJob.Tracks().Count, MaxRows);
            return Show("VLG_SongWindow", W, 250f + rows * RowH, "song picker", w => { w.m_bard = bard; w.m_from = from; }) != null;
        }

        public static bool OpenAtTavern(RoleSign sign)
        {
            if (sign == null) return false;
            Vector3 at = sign.transform.position;
            return Open(BardJob.BardAt(at), at);
        }

        // From the Bard: while you're near them; from the Tavern sign: while you're near the sign.
        protected override bool StillWanted(Player p) =>
            m_bard != null && m_bard.IsValid && (Vector3.Distance(p.transform.position, m_from) < 30f || Vector3.Distance(p.transform.position, m_bard.transform.position) < 30f);

        protected override void Build()
        {
            Transform t = transform;
            Text title = UiKit.Label(t, $"{m_bard.VName}'s songs", Pad, 20f, W - 2f * Pad - 130f, 36f, UiKit.SizeTitle);
            title.color = UiKit.Orange;
            UiKit.Btn(t, "Close", W - Pad - 110f, 22f, 110f, 40f, Close);
            m_now = UiKit.Label(t, "", Pad, 60f, W - 2f * Pad, 26f, UiKit.SizeSmall);
            m_now.color = UiKit.Dim;
            UiKit.Divider(t, Pad, 94f, W - 2f * Pad);

            List<string> tracks = BardJob.Tracks();
            float y = 106f;
            for (int i = 0; i < tracks.Count && i < MaxRows; i++)
            {
                string track = tracks[i];
                UiKit.Label(t, BardJob.TrackTitle(track), Pad, y + 8f, W - 2f * Pad - 260f, 28f, UiKit.SizeBody);
                Button now = UiKit.Btn(t, "Play now", W - Pad - 250f, y, 130f, 38f, () => Pick(track, true), UiKit.SizeSmall);
                UiKit.Hint(now, "The Bard switches to this song at once (or starts with it when the evening music begins)");
                Button queue = UiKit.Btn(t, "Queue", W - Pad - 110f, y, 110f, 38f, () => Pick(track, false), UiKit.SizeSmall);
                UiKit.Hint(queue, $"Play this one after the songs already waiting (up to {BardJob.QueueMax})");
                y += RowH;
            }

            UiKit.Divider(t, Pad, y + 4f, W - 2f * Pad);
            UiKit.Label(t, "Up next", Pad, y + 14f, 120f, 26f, UiKit.SizeBody).color = UiKit.Dim;
            m_queue = UiKit.Label(t, "", Pad + 120f, y + 14f, W - 2f * Pad - 120f - 150f, 52f, UiKit.SizeSmall);
            Button clear = UiKit.Btn(t, "Clear queue", W - Pad - 140f, y + 8f, 140f, 38f, () => { m_bard.RequestSong("", false); Say("Queue cleared"); }, UiKit.SizeSmall);
            UiKit.Hint(clear, "Empty the list of songs waiting to be played");
            m_status = UiKit.Label(t, "", Pad, y + 70f, W - 2f * Pad, 30f, UiKit.SizeSmall, TextAnchor.MiddleCenter);
            Refresh();
        }

        private void Pick(string track, bool now)
        {
            if (m_bard == null || !m_bard.IsValid) return;
            if (!now && BardJob.Queue(m_bard).Count >= BardJob.QueueMax) { Say($"The queue is full ({BardJob.QueueMax} songs)", UiKit.Red); return; }
            m_bard.RequestSong(track, now);
            string name = BardJob.TrackTitle(track);
            if (now) Say(BardJob.Playing(m_bard) ? $"{m_bard.VName} switches to {name}" : $"{m_bard.VName} starts with {name} when the evening music begins");
            else Say($"{name} is queued");
            m_refreshAt = Time.time + 0.4f; // the Bard's PC writes it; show it once it's back
        }

        private void Say(string text, Color? color = null)
        {
            if (m_status == null) return;
            m_status.text = text;
            m_status.color = color ?? UiKit.Beige;
            m_statusUntil = Time.time + 4f;
        }

        protected override void Tick(Player p)
        {
            if (Time.time < m_refreshAt) return;
            m_refreshAt = Time.time + 0.5f;
            Refresh();
        }

        private void Refresh()
        {
            if (m_bard == null || !m_bard.IsValid) return;
            string song = m_bard.Zdo.GetString(BardJob.K_Song, "");
            string asked = BardJob.Asked(m_bard);
            string line = song.Length > 0
                ? $"Now playing: {BardJob.TrackTitle(song.Split('#')[0])}"
                : "Not playing now. The Bard plays at the Tavern in the evening";
            if (asked.Length > 0) line += $". Starting next: {BardJob.TrackTitle(asked)}";
            if (m_now.text != line) m_now.text = line;
            List<string> queue = BardJob.Queue(m_bard);
            string q = queue.Count == 0 ? "Nothing queued. The Bard picks a song" : string.Join(", ", queue.ConvertAll(BardJob.TrackTitle));
            if (m_queue.text != q) m_queue.text = q;
            if (m_status != null && m_status.text.Length > 0 && Time.time > m_statusUntil) m_status.text = "";
        }
    }
}
