using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// A slider with its name at the left and its number at the right. The number follows the handle; what it sets is
    /// sent once the handle rests, so one drag is one change. A click on the number asks for one in the game's text box.
    /// </summary>
    internal class AmountView : PartView
    {
        private Text m_name, m_value;
        private Slider m_slider;
        private Settle m_settle;
        private Amount m_p = new Amount();
        private bool m_quiet;

        protected override void Make()
        {
            m_name = KitLook.Line(Go.transform, UiKit.SizeButton, KitLook.Ink);
            m_value = KitLook.Words(Go.transform, UiKit.SizeBody, KitLook.Title, TextAnchor.MiddleRight);
            m_value.horizontalOverflow = HorizontalWrapMode.Overflow;
            m_value.raycastTarget = true;
            UiKit.Click(m_value.gameObject, b => { if (!m_p.Grey) NumberBox.Ask(m_p.Name, m_p.Value, v => { m_p.Set?.Invoke(m_p.Typed > 0f ? Mathf.Clamp(Mathf.Round(v), m_p.Min, m_p.Typed) : Snap(v)); KitWindows.Changed(); }); });
            UiKit.Hint(m_value, "Type a number");
            m_slider = UiKit.MakeSlider(Go.transform, 0f, 24f, 100f, 22f, 0f, 1f, 0f, false, OnSlide);
            Image h = m_slider.targetGraphic as Image;
            if (h != null) { h.sprite = null; h.color = KitLook.Handle; }
            m_settle = Go.AddComponent<Settle>();
        }

        private float Snap(float v)
        {
            float s = m_p.Step > 0f ? m_p.Step : 1f;
            return Mathf.Clamp(Mathf.Round(v / s) * s, m_p.Min, m_p.Max);
        }

        private string Words(float v) => m_p.Say != null ? m_p.Say(v) : Mathf.RoundToInt(v).ToString();

        private void OnSlide(float raw)
        {
            if (m_quiet || m_p.Grey) return;
            float v = Snap(raw);
            KitLook.Say(m_value, Words(v));
            m_settle.Value = v;
            m_settle.Set = m_p.Set;
            m_settle.At = Time.unscaledTime + 0.35f;
            m_p.Live?.Invoke(v);
        }

        public override float Show(Part part, float w)
        {
            m_p = (Amount)part;
            KitLook.Say(m_name, m_p.Name);
            m_name.color = m_p.Grey ? KitLook.Off : KitLook.Ink;
            m_value.color = m_p.Grey ? KitLook.Off : KitLook.Title;
            m_slider.interactable = !m_p.Grey;
            if (m_settle.At <= 0f)
            {
                KitLook.Say(m_value, Words(m_p.Value));
                m_quiet = true;
                m_slider.minValue = m_p.Min;
                m_slider.maxValue = Mathf.Max(m_p.Min + 0.001f, m_p.Max);
                m_slider.SetValueWithoutNotify(m_p.Value);
                m_quiet = false;
            }
            float vw = Mathf.Min(w * 0.55f, m_value.preferredWidth + 6f);
            UiKit.Place(m_name.gameObject, 2f, 0f, w - vw - 8f, 22f);
            UiKit.Place(m_value.gameObject, w - vw - 2f, 0f, vw, 22f);
            Wide(w - 4f);
            return 50f;
        }

        private float m_w;

        private void Wide(float w)
        {
            if (m_w == w) return;
            m_w = w;
            UiKit.Place(m_slider.gameObject, 2f, 24f, w, 22f);
            Transform track = m_slider.transform.Find("inset");
            if (track != null) UiKit.Place(track.gameObject, 0f, 7f, w, 8f);
        }

        /// <summary>Sends the number once the handle has rested a moment, or at once when the window goes.</summary>
        internal class Settle : MonoBehaviour
        {
            public float At, Value;
            public System.Action<float> Set; // of the thing that was slid, even if another is picked before it rests

            private void Update()
            {
                if (At > 0f && Time.unscaledTime >= At) Send();
            }

            private void OnDisable() { if (At > 0f) Send(); }

            private void Send()
            {
                At = 0f;
                Set?.Invoke(Value);
                KitWindows.Changed();
            }
        }
    }

    /// <summary>The game's own text box, asking for a number.</summary>
    internal class NumberBox : TextReceiver
    {
        private readonly float m_was;
        private readonly System.Action<float> m_set;

        private NumberBox(float was, System.Action<float> set) { m_was = was; m_set = set; }

        public static void Ask(string topic, float was, System.Action<float> set)
        {
            if (TextInput.instance != null) TextInput.instance.RequestText(new NumberBox(was, set), topic, 6);
        }

        public string GetText() => m_was.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        public void SetText(string text)
        {
            if (float.TryParse((text ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) m_set(v);
        }
    }
}
