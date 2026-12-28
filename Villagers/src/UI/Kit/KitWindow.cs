using System;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>What every window built from parts shares: something changed, someone is typing, a plain button.</summary>
    internal static class KitWindows
    {
        private static int s_changed;

        /// <summary>Something was clicked or set: every open window describes itself again at once.</summary>
        public static void Changed() => s_changed++;
        public static int Count => s_changed;

        /// <summary>The search box being typed in, or null.</summary>
        public static InputField Typing { get; private set; }

        private static int s_listenTill = -1;

        /// <summary>A window waits for a key to be pressed, to use as a setting: nothing else may act on it.</summary>
        public static bool Listening { get; private set; }

        public static void Listen(bool on)
        {
            Listening = on;
            if (!on) s_listenTill = Time.frameCount + 1; // that press is spent
        }

        public static bool IsTyping
        {
            get
            {
                if (Listening || Time.frameCount <= s_listenTill) return true;
                if (Typing != null && Typing.isFocused && Typing.isActiveAndEnabled) return true;
                Typing = null;
                return false;
            }
        }

        public static void StartTyping(InputField f) { Typing = f; f.ActivateInputField(); }

        /// <summary>Leaves the search box, or stops waiting for a key. True when there was one to leave.</summary>
        public static bool StopTyping()
        {
            if (Listening) { Listen(false); Changed(); return true; }
            if (!IsTyping) return false;
            if (Typing == null) return true;
            Typing.DeactivateInputField();
            Typing = null;
            return true;
        }

        public static void Plain(Button b, Image img, Action click)
        {
            img.raycastTarget = true;
            b.targetGraphic = img;
            Navigation nav = b.navigation;
            nav.mode = Navigation.Mode.None;
            b.navigation = nav;
            b.onClick.AddListener(() =>
            {
                try { click(); }
                catch (Exception e) { Plugin.Log.LogWarning("Villagers: a button failed: " + e); }
                Changed();
            });
        }
    }

    /// <summary>
    /// A window drawn from its own description (Describe). Two shapes: a wide one with groups, things and the picked
    /// thing (the settlement), a small one with a list and the picked line (a villager, a sign, a board).
    /// Q or E turns the tabs of a wide one, F goes to its search box, Esc or Tab closes either.
    /// </summary>
    internal abstract class KitWindow<TSelf> : UiWindow<TSelf> where TSelf : KitWindow<TSelf>
    {
        private PageView m_view;
        private Page m_page;
        private float m_next;
        private int m_seen = -1, m_openedAt;
        private bool m_tabDown;

        /// <summary>What's typed in the search box, in small letters.</summary>
        protected string Find => m_view != null ? m_view.Find : "";
        protected bool Finds(string name) => Find.Length == 0 || (name != null && name.IndexOf(Find, StringComparison.OrdinalIgnoreCase) >= 0);
        protected void ClearFind() => m_view?.ClearFind();

        /// <summary>Writes down what the window shows now.</summary>
        protected abstract void Describe(Page page);

        /// <summary>How often it looks again by itself, in seconds.</summary>
        protected virtual float Every => 0.5f;

        protected virtual bool Wide => false;

        protected static TSelf Open(string name, string what, bool wide, Action<TSelf> setup, float w = 0f, float h = 0f) =>
            Show(name, w > 0f ? w : wide ? KitLook.WideW : KitLook.SmallW, h > 0f ? h : KitLook.TallH, what, setup);

        protected override void Build()
        {
            KitLook.Wood(gameObject);
            m_openedAt = Time.frameCount;
            m_view = new PageView((RectTransform)transform, Wide);
            Redraw();
        }

        protected void Redraw()
        {
            m_next = Time.unscaledTime + Every;
            m_seen = KitWindows.Count;
            m_page = new Page();
            try { Describe(m_page); }
            catch (Exception e)
            {
                VLog.Once("kit-" + GetType().Name, $"The {GetType().Name} couldn't show everything: " + e);
            }
            m_page.Finish();
            m_view.Show(m_page);
        }

        protected override void Tick(Player p)
        {
            Keys();
            if (this == null || Shown != this) return;
            if (m_seen != KitWindows.Count || Time.unscaledTime >= m_next) Redraw();
        }

        private void Keys()
        {
            if (!TakesKeys || Time.frameCount <= m_openedAt + 1 || KitWindows.IsTyping || Plugin.ChatOpen()) return;
            if (ZInput.GetKeyDown(KeyCode.Tab)) { m_tabDown = true; return; }
            if (m_view.HasFind && ZInput.GetKeyDown(KeyCode.F)) { m_view.StartFind(); return; }
            if (!Wide || m_page == null || m_page.Tabs.Count < 2) return;
            int turn = ZInput.GetKeyDown(KeyCode.Q) ? -1 : ZInput.GetKeyDown(KeyCode.E) ? 1 : 0;
            if (turn == 0) return;
            int at = m_page.Tabs.FindIndex(t => t.On);
            m_page.Tabs[(at + turn + m_page.Tabs.Count) % m_page.Tabs.Count].Open?.Invoke();
            KitWindows.Changed();
        }

        /// <summary>Tab closes it after the game has looked at its keys, so the inventory doesn't open on the same press.</summary>
        protected virtual void LateUpdate()
        {
            if (!m_tabDown) return;
            m_tabDown = false;
            Close();
        }

        protected override void OnHide()
        {
            KitWindows.StopTyping();
            HoverHint.Hide();
        }
    }
}
