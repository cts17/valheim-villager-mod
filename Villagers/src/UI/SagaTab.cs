using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>The settlement panel's Saga tab: what has happened at this settlement, newest first (see Saga).</summary>
    internal partial class SettlementPanel
    {
        private const int TabSaga = 6;

        private void BuildSaga()
        {
            Transform b = m_body;
            UiKit.Heading(b, "Saga", 0f, 0f, 300f);
            Text sub = UiKit.Label(b, "", 300f, 6f, BodyW - 300f, 22f, UiKit.SizeSmall - 1, TextAnchor.UpperRight);
            sub.color = UiKit.Dim;
            // the Bard's songs, picked from here too
            Button songs = UiKit.Btn(b, "Songs", 0f, 38f, 130f, 36f, () =>
            {
                SettlementBanner stone = m_banner;
                if (BardJob.BardAt(stone.transform.position) != null) Close(); // with no Bard it only says so
                SongWindow.OpenAtStone(stone);
            }, UiKit.SizeSmall);
            UiKit.Hint(songs, "Pick the song the Bard plays now, or queue the next ones");
            Text playing = UiKit.Label(b, "", 142f, 45f, BodyW - 142f, 24f, UiKit.SizeSmall);
            playing.color = UiKit.Dim;
            const float top = 82f;
            UiKit.Inset(b, 0f, top, BodyW, BodyH - top, 0.3f);
            Text text = UiKit.ScrollText(b, 8f, top + 6f, BodyW - 12f, BodyH - top - 12f);
            m_scroll = text.GetComponentInParent<ScrollRect>();
            string last = null;
            m_refreshers.Add(() =>
            {
                string s = Saga.Text(m_banner, out string summary);
                sub.text = summary;
                playing.text = SongWindow.Now(BardJob.BardAt(m_banner.transform.position));
                if (s != last) { last = s; UiKit.SetScrollText(text, s); }
            });
        }
    }
}
