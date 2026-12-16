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
    /// 0.120.1: every track of the game's soundtrack, as a grid of buttons: click plays it now, right-click queues it.
    /// No help text: the hover says what a click does.
    internal class SongWindow : UiWindow<SongWindow>
    {
        private const float W = 700f, Pad = 26f, Cols = 4, BtnH = 34f, Gap = 6f, Top = 96f;

        private Villager m_bard;
        private Vector3 m_from;
        private Text m_now, m_queue, m_status;
        private float m_refreshAt, m_statusUntil;
        private List<string> m_tracks;

        private static List<string> Songs()
        {
            List<string> all = BardMusic.AllTracks();
            if (all.Count == 0) all = BardJob.Tracks(); // no sound on this PC: the config's list
            return all;
        }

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
            List<string> songs = Songs();
            int rows = Mathf.CeilToInt(songs.Count / Cols);
            float h = Top + rows * (BtnH + Gap) + 90f;
            return Show("VLG_SongWindow", W, h, "song picker", w => { w.m_bard = bard; w.m_from = from; w.m_tracks = songs; }) != null;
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
            Text title = UiKit.Label(t, $"{m_bard.VName}'s songs", Pad, 18f, W - 2f * Pad - 130f, 36f, UiKit.SizeTitle);
            title.color = UiKit.Orange;
            UiKit.Btn(t, "Close", W - Pad - 110f, 20f, 110f, 40f, Close);
            m_now = UiKit.Label(t, "", Pad, 58f, W - 2f * Pad, 26f, UiKit.SizeSmall);
            m_now.color = UiKit.Dim;

            float bw = (W - 2f * Pad - (Cols - 1) * Gap) / Cols;
            for (int i = 0; i < m_tracks.Count; i++)
            {
                string track = m_tracks[i];
                float x = Pad + (i % (int)Cols) * (bw + Gap), y = Top + (i / (int)Cols) * (BtnH + Gap);
                Button b = UiKit.Btn(t, BardJob.TrackTitle(track), x, y, bw, BtnH, () => Pick(track, true), UiKit.SizeSmall);
                UiKit.Hint(b, "Click: play now. Right-click: queue");
                UnityEngine.EventSystems.EventTrigger trig = b.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                var e = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerClick };
                e.callback.AddListener(d =>
                {
                    if (d is UnityEngine.EventSystems.PointerEventData pd && pd.button == UnityEngine.EventSystems.PointerEventData.InputButton.Right) Pick(track, false);
                });
                trig.triggers.Add(e);
            }

            float yb = Top + Mathf.CeilToInt(m_tracks.Count / Cols) * (BtnH + Gap) + 8f;
            m_queue = UiKit.Label(t, "", Pad, yb + 6f, W - 2f * Pad - 150f, 26f, UiKit.SizeSmall);
            m_queue.color = UiKit.Dim;
            Button clear = UiKit.Btn(t, "Clear queue", W - Pad - 140f, yb, 140f, 36f, () => { m_bard.RequestSong("", false); Say("Queue cleared"); }, UiKit.SizeSmall);
            UiKit.Hint(clear, "Empty the queue");
            m_status = UiKit.Label(t, "", Pad, yb + 42f, W - 2f * Pad, 28f, UiKit.SizeSmall, TextAnchor.MiddleCenter);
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
                ? $"Playing: {BardJob.TrackTitle(song.Split('#')[0])}"
                : "Not playing";
            if (asked.Length > 0) line += $" · next: {BardJob.TrackTitle(asked)}";
            if (m_now.text != line) m_now.text = line;
            List<string> queue = BardJob.Queue(m_bard);
            string q = queue.Count == 0 ? "" : "Queued: " + string.Join(", ", queue.ConvertAll(BardJob.TrackTitle));
            if (m_queue.text != q) m_queue.text = q;
            if (m_status != null && m_status.text.Length > 0 && Time.time > m_statusUntil) m_status.text = "";
        }
    }
}
