using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// The Bard's song picker, opened from the Bard (Songs), the Tavern sign or the settlement stone (its Saga tab). One row per track in
    /// BardTracks: Play now starts it straight away (or first thing when the evening music starts), Queue adds it to
    /// the list played next. The pick and the queue live on the Bard, so everyone sees and hears the same.
    /// </summary>
    /// Every track of the game's soundtrack, as a grid of buttons: click plays it now, right-click queues it.
    /// No help text: the hover says what a click does.
    internal class SongWindow : UiWindow<SongWindow>
    {
        private const float W = 700f, Pad = 26f, Cols = 4, BtnH = 34f, Gap = 6f, Top = 96f;

        private Villager m_bard;
        private Vector3 m_from;
        private float m_reach;
        private Text m_title, m_queue;
        private float m_refreshAt;
        private readonly Dictionary<string, Button> m_buttons = new Dictionary<string, Button>();
        private string m_lit = null;
        private List<string> m_tracks;

        private static List<string> Songs()
        {
            List<string> all = BardMusic.AllTracks();
            if (all.Count == 0) all = BardJob.Tracks(); // no sound on this PC: the config's list
            return all;
        }

        /// <summary>Opens the picker for this Bard; from the Tavern sign or the stone, for the settlement's Bard there. It stays open within 'reach' of where it was opened.</summary>
        public static bool Open(Villager bard, Vector3 from, float reach = 30f)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return false;
            if (bard == null || !bard.IsValid)
            {
                p.Message(MessageHud.MessageType.Center, $"No Bard is at work here. Hire one at {Tiers.Name(Tiers.JobTier(Villager.JobType.Bard))} to pick the songs");
                return false;
            }
            List<string> songs = Songs();
            int rows = Mathf.CeilToInt(songs.Count / Cols);
            float h = Top + rows * (BtnH + Gap) + 60f;
            return Show("VLG_SongWindow", W, h, "song picker", w => { w.m_bard = bard; w.m_from = from; w.m_reach = reach; w.m_tracks = songs; }) != null;
        }

        public static bool OpenAtTavern(RoleSign sign)
        {
            if (sign == null) return false;
            Vector3 at = sign.transform.position;
            return Open(BardJob.BardAt(at), at);
        }

        public static bool OpenAtStone(SettlementBanner stone)
        {
            if (stone == null) return false;
            Vector3 at = stone.transform.position;
            return Open(BardJob.BardAt(at), at, stone.Range + 30f); // as far as the settlement panel itself
        }

        /// <summary>"Ulf is playing Evening · next: Home", for the settlement stone.</summary>
        internal static string Now(Villager bard)
        {
            if (bard == null || !bard.IsValid) return "No Bard at work here";
            string song = bard.Zdo.GetString(BardJob.K_Song, ""), asked = BardJob.Asked(bard);
            string line = song.Length > 0 ? $"{bard.VName} is playing {BardJob.TrackTitle(song.Split('#')[0])}" : $"{bard.VName} isn't playing now";
            List<string> queue = BardJob.Queue(bard);
            string next = asked.Length > 0 ? asked : queue.Count > 0 ? queue[0] : "";
            return next.Length > 0 ? $"{line} · next: {BardJob.TrackTitle(next)}" : line;
        }

        // From the Bard: while you're near them; from the Tavern sign or the stone: while you're near that.
        protected override bool StillWanted(Player p) =>
            m_bard != null && m_bard.IsValid && (Vector3.Distance(p.transform.position, m_from) < m_reach || Vector3.Distance(p.transform.position, m_bard.transform.position) < 30f);

        protected override void Build()
        {
            Transform t = transform;
            // the song playing is the lit button; what plays next is on the title's hover. Esc closes it.
            m_title = UiKit.Title(t, $"{m_bard.VName}'s songs", Pad, 18f, W - 2f * Pad);
            m_title.color = UiKit.Orange;

            float bw = (W - 2f * Pad - (Cols - 1) * Gap) / Cols;
            for (int i = 0; i < m_tracks.Count; i++)
            {
                string track = m_tracks[i];
                float x = Pad + (i % (int)Cols) * (bw + Gap), y = Top + (i / (int)Cols) * (BtnH + Gap);
                Button b = UiKit.Btn(t, BardJob.TrackTitle(track), x, y, bw, BtnH, () => Pick(track, true), UiKit.SizeSmall);
                UiKit.Hint(b, BardJob.TrackTitle(track) + "\nClick: play now\nRight-click: queue");
                m_buttons[track] = b;
                UnityEngine.EventSystems.EventTrigger trig = b.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                var e = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerClick };
                e.callback.AddListener(d =>
                {
                    if (d is UnityEngine.EventSystems.PointerEventData pd && pd.button == UnityEngine.EventSystems.PointerEventData.InputButton.Right) Pick(track, false);
                });
                trig.triggers.Add(e);
            }

            float yb = Top + Mathf.CeilToInt(m_tracks.Count / Cols) * (BtnH + Gap) + 8f;
            m_queue = UiKit.Label(t, "", Pad, yb + 6f, W - 2f * Pad - 60f, 26f, UiKit.SizeSmall);
            m_queue.color = UiKit.Dim;
            UiKit.IconBtn(t, "Feathers|Tankard", "Clear", W - Pad - 52f, yb, 52f, 40f, () => { m_bard.RequestSong("", false); Say("Queue cleared"); }, "Clear the queue");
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

        private static void Say(string text, Color? color = null)
        {
            Player p = Player.m_localPlayer;
            if (p != null) p.Message(color == UiKit.Red ? MessageHud.MessageType.Center : MessageHud.MessageType.TopLeft, text);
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
            UiKit.Tip(m_title, $"{m_bard.VName}'s songs\n{line}");
            string lit = song.Length > 0 ? song.Split('#')[0] : null;
            if (lit != m_lit)
            {
                if (m_lit != null && m_buttons.TryGetValue(m_lit, out Button was)) UiKit.SetTabSelected(was, false);
                if (lit != null && m_buttons.TryGetValue(lit, out Button now)) UiKit.SetTabSelected(now, true);
                m_lit = lit;
            }
            List<string> queue = BardJob.Queue(m_bard);
            string q = queue.Count == 0 ? "" : "Queued: " + string.Join(", ", queue.ConvertAll(BardJob.TrackTitle));
            if (m_queue.text != q) m_queue.text = q;
        }
    }
}
