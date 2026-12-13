using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>0.70.0: the settlement panel's Saga tab: what has happened at this settlement, newest first (see Saga).</summary>
    internal partial class SettlementPanel
    {
        private const int TabSaga = 6;

        private void BuildSaga()
        {
            Transform b = m_body;
            UiKit.Heading(b, "Saga", 0f, 0f, 300f);
            Text sub = UiKit.Label(b, "", 300f, 6f, BodyW - 300f, 22f, UiKit.SizeSmall - 1, TextAnchor.UpperRight);
            sub.color = UiKit.Dim;
            UiKit.Inset(b, 0f, 36f, BodyW, BodyH - 36f, 0.3f);
            Text text = UiKit.ScrollText(b, 8f, 42f, BodyW - 12f, BodyH - 48f);
            m_scroll = text.GetComponentInParent<ScrollRect>();
            string last = null;
            m_refreshers.Add(() =>
            {
                string s = Saga.Text(m_banner, out string summary);
                sub.text = summary;
                if (s != last) { last = s; UiKit.SetScrollText(text, s); }
            });
        }
    }
}
