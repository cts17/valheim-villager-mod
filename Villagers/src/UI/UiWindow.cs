using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>Every window of ours that's open now, whichever kind it is.</summary>
    internal static class OpenWindows
    {
        private class Entry { public object Win; public bool Keys; public Action Close; }

        private static readonly List<Entry> s_all = new List<Entry>();

        internal static void Add(object win, bool keys, Action close) => s_all.Add(new Entry { Win = win, Keys = keys, Close = close });
        internal static void Remove(object win) => s_all.RemoveAll(e => ReferenceEquals(e.Win, win));

        /// <summary>One is open that has the keys. (One beside the inventory leaves them to it.)</summary>
        public static bool Any => s_all.Exists(e => e.Keys);

        /// <summary>As Any, for windows of other kinds than T.</summary>
        public static bool AnyBut<T>() => s_all.Exists(e => e.Keys && !(e.Win is T));

        /// <summary>Closes them all when one of them has the keys. True when it did.</summary>
        public static bool CloseAll()
        {
            if (!Any) return false;
            foreach (Entry e in s_all.ToArray()) e.Close();
            return true;
        }
    }

    /// <summary>
    /// What every window and panel of ours does the same way: one open at a time per kind, game input blocked while
    /// it's up, closed when the player dies, a menu opens or (by default) the inventory does, or when the window no
    /// longer applies (StillWanted). A window is either built fresh each time (Show) or, with BuildWindowsOnce, built
    /// once and kept hidden between uses (Reusable, KeepBuilt, MarkShown).
    /// </summary>
    internal abstract class UiWindow<TSelf> : MonoBehaviour where TSelf : UiWindow<TSelf>
    {
        private static TSelf s_open, s_built;

        public static bool IsOpen => s_open != null;
        public static bool IsBuilt => s_built != null;
        protected static TSelf Shown => s_open;

        // ---------- opening ----------

        /// <summary>
        /// Builds and shows a new window of this kind (closing the one open). setup fills in its fields before Build.
        /// Null when it couldn't be built; the log says why.
        /// </summary>
        protected static TSelf Show(string name, float w, float h, string what, Action<TSelf> setup)
        {
            Close();
            GameObject root;
            try { root = UiKit.Window(name, w, h); }
            catch (Exception e) { VLog.Once(name, $"Couldn't open the {what}: " + e.Message); return null; }
            if (root == null) return null;
            TSelf win = root.AddComponent<TSelf>();
            try { setup?.Invoke(win); win.Build(); }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Villagers: the {what} failed to build: " + e);
                Destroy(root);
                return null;
            }
            MarkShown(win);
            return win;
        }

        /// <summary>This window is the one open now.</summary>
        protected static void MarkShown(TSelf win)
        {
            s_open = win;
            win.m_blocks = win.TakesKeys;
            if (win.m_blocks) UiKit.Block(true);
            OpenWindows.Remove(win);
            OpenWindows.Add(win, win.m_blocks, Close);
        }

        private bool m_blocks;

        /// <summary>Lets go of the keys, once.</summary>
        private void Unblock()
        {
            if (!m_blocks) return;
            m_blocks = false;
            UiKit.Block(false);
        }

        // ---------- kept between uses (BuildWindowsOnce) ----------

        /// <summary>The kept window, while it's still on the game's canvas; null otherwise (a stale one is thrown away).</summary>
        protected static TSelf Reusable()
        {
            Transform root = UiKit.Root;
            if (root == null) return null;
            if (s_built != null && VillagerConfig.UiBuildOnce.Value && s_built.transform.parent == root) return s_built;
            if (s_built != null) { Destroy(s_built.gameObject); s_built = null; }
            return null;
        }

        /// <summary>Keeps a window just built for the next use (when BuildWindowsOnce is on).</summary>
        protected static void KeepBuilt(TSelf win)
        {
            if (VillagerConfig.UiBuildOnce.Value) s_built = win;
        }

        /// <summary>Worth building ahead of time: nothing open or kept yet.</summary>
        protected static bool WantsPrewarm => s_open == null && s_built == null && VillagerConfig.UiBuildOnce.Value;

        // ---------- closing ----------

        public static void Close()
        {
            if (s_open == null) return;
            TSelf win = s_open;
            s_open = null;
            OpenWindows.Remove(win);
            win.Unblock();
            if (win) win.Hide();
        }

        /// <summary>Hides the kept window, or throws away one built just for this use.</summary>
        protected void Hide()
        {
            OnHide();
            if (VillagerConfig.UiBuildOnce.Value && s_built == this)
            {
                gameObject.SetActive(false);
                return;
            }
            if (s_built == this) s_built = null;
            Destroy(gameObject);
        }

        protected virtual void OnDestroy()
        {
            if (s_built == this) s_built = null;
            if (s_open == this) { s_open = null; Unblock(); }
            OpenWindows.Remove(this);
        }

        // ---------- each kind's own ----------

        /// <summary>Lays the window out (once per window object).</summary>
        protected abstract void Build();

        /// <summary>Still applies (the trader still trading, the board still near...). Asked every frame while open.</summary>
        protected virtual bool StillWanted(Player p) => true;

        /// <summary>Closes when the inventory opens.</summary>
        protected virtual bool ClosesWithInventory => true;

        /// <summary>The game's keys wait while it's open. Not for one that stands beside the inventory, which sees to them.</summary>
        protected virtual bool TakesKeys => true;

        /// <summary>Every frame while open and wanted.</summary>
        protected virtual void Tick(Player p) { }

        /// <summary>On closing, before it's hidden or thrown away.</summary>
        protected virtual void OnHide() { }

        private void Update()
        {
            if (s_open != this) return;
            Player p = Player.m_localPlayer;
            if (p == null || p.IsDead() || Menu.IsVisible() || (ClosesWithInventory && InventoryGui.IsVisible()) || !StillWanted(p))
            {
                Close();
                return;
            }
            Tick(p);
        }
    }
}
