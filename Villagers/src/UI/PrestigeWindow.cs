using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.126.0: the Prestige window, from the Prestige button (Ymir flesh) on a level 20 villager's panel. Says what a
    /// prestige does and what it needs, and offers the choice: keep one of their paths for good, or swap one trait (pick
    /// the trait, then what it becomes). Prestige asks once more (Confirm) before it happens.
    /// </summary>
    internal class PrestigeWindow : UiWindow<PrestigeWindow>
    {
        private const float W = 820f, H = 660f, Pad = 28f;

        private Villager m_v;
        private RectTransform m_body;
        private int m_path = -1, m_drop = -1, m_take = -1;
        private bool m_confirm;
        private string m_sig = "";
        private float m_refreshAt;

        public static bool Open(Villager v)
        {
            Player p = Player.m_localPlayer;
            if (p == null || v == null || !v.IsValid) return false;
            if (!Prestige.On) { p.Message(MessageHud.MessageType.Center, "Prestige is off (PrestigeOn)"); return false; }
            return Show("VLG_PrestigeWindow", W, H, "prestige", w => { w.m_v = v; }) != null;
        }

        protected override bool StillWanted(Player p) =>
            m_v != null && m_v.IsValid && Vector3.Distance(p.transform.position, m_v.transform.position) < 30f;

        protected override void Build()
        {
            var go = new GameObject("body", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            UiKit.Place(go, 0f, 0f, W, H);
            m_body = (RectTransform)go.transform;
            Redraw();
        }

        protected override void Tick(Player p)
        {
            if (Time.time < m_refreshAt) return;
            m_refreshAt = Time.time + 0.5f;
            if (Sig() != m_sig) Redraw();
        }

        private string Sig() => $"{Prestige.Count(m_v)}|{Leveling.Level(m_v)}|{Traits.Names(m_v)}|{Specialisations.KeptCount(m_v)}|{m_path}|{m_drop}|{m_take}|{m_confirm}";

        private void Redraw()
        {
            if (m_v == null || !m_v.IsValid || m_body == null) return;
            for (int i = m_body.childCount - 1; i >= 0; i--) Destroy(m_body.GetChild(i).gameObject);
            m_sig = Sig();
            Transform t = m_body;
            Player me = Player.m_localPlayer;
            int n = Prestige.Count(m_v);
            bool can = Prestige.Can(m_v, me, out string why);

            Text title = UiKit.Title(t, n >= Prestige.Max ? $"{m_v.FullName}" : $"{m_v.VName}: prestige {Prestige.Roman(n + 1)}", Pad, 18f, W - 2f * Pad);
            title.color = UiKit.Orange;
            int back = Mathf.Clamp(VillagerConfig.PrestigeLevel.Value, 1, Leveling.MaxLevel - 1);
            Text about = UiKit.Label(t, $"Back to level {back} with no experience, and each boss pays in full once more. In return, choose one:",
                Pad, 58f, W - 2f * Pad, 26f, UiKit.SizeSmall);
            about.color = UiKit.Dim;
            if (!can) { Text no = UiKit.Label(t, why, Pad, 84f, W - 2f * Pad, 26f, UiKit.SizeSmall); no.color = UiKit.Orange; }

            // keep a path
            float y = 118f;
            int maxKept = Mathf.Max(0, VillagerConfig.MaxKeptSpecs.Value), kept = Specialisations.KeptCount(m_v);
            UiKit.Heading(t, $"Keep a path for good ({kept} of {maxKept} kept)", Pad, y, W - 2f * Pad);
            y += 34f;
            List<Specialisations.Path> paths = Specialisations.Keepable(m_v);
            if (!Specialisations.On) Dim(t, "Specialisations are off.", y);
            else if (kept >= maxKept) Dim(t, "They keep as many paths as they can. Swap a trait instead.", y);
            else if (paths.Count == 0) Dim(t, "They have no path picked at level 7 or 14 to keep.", y);
            else
            {
                for (int i = 0; i < paths.Count; i++)
                {
                    int p = (int)paths[i];
                    Button b = UiKit.Btn(t, $"{Specialisations.Name(paths[i])} ({CombatRole.Name(Specialisations.RoleOf(paths[i]))})",
                        Pad + (i % 3) * 256f, y + (i / 3) * 42f, 248f, 36f, () => { m_path = m_path == p ? -1 : p; m_drop = m_take = -1; m_confirm = false; Redraw(); }, UiKit.SizeSmall);
                    UiKit.SetTabSelected(b, m_path == p);
                    HoverHint hh = b.gameObject.GetComponent<HoverHint>() ?? b.gameObject.AddComponent<HoverHint>();
                    hh.Set(Specialisations.Name(paths[i]), Specialisations.Does(paths[i]) + "\n" + Specialisations.Buff(paths[i]));
                }
                y += ((paths.Count + 2) / 3 - 1) * 42f;
            }
            y += 54f;

            // swap a trait
            UiKit.Heading(t, "Or swap a trait", Pad, y, W - 2f * Pad);
            y += 34f;
            Traits.T[] mine = Traits.Of(m_v);
            if (!Traits.On || mine.Length == 0) { Dim(t, "Traits are off.", y); y += 40f; }
            else
            {
                for (int i = 0; i < mine.Length; i++)
                {
                    int d = (int)mine[i];
                    Button b = UiKit.Btn(t, Traits.Name(mine[i]), Pad + i * 150f, y, 142f, 36f,
                        () => { m_drop = m_drop == d ? -1 : d; m_take = -1; m_path = -1; m_confirm = false; Redraw(); }, UiKit.SizeSmall);
                    UiKit.SetTabSelected(b, m_drop == d);
                }
                y += 44f;
                if (m_drop >= 0)
                {
                    Text into = UiKit.Label(t, $"{Traits.Name((Traits.T)m_drop)} becomes:", Pad, y, W - 2f * Pad, 24f, UiKit.SizeSmall);
                    into.color = UiKit.Dim;
                    y += 28f;
                    List<Traits.T> opts = Traits.Replacements(m_v, (Traits.T)m_drop);
                    for (int i = 0; i < opts.Count; i++)
                    {
                        int k = (int)opts[i];
                        Button b = UiKit.Btn(t, Traits.Name(opts[i]), Pad + (i % 6) * 128f, y + (i / 6) * 34f, 122f, 30f,
                            () => { m_take = k; m_confirm = false; Redraw(); }, UiKit.SizeSmall);
                        UiKit.SetTabSelected(b, m_take == k);
                    }
                }
            }

            // prestige
            string choice = m_path >= 0 ? $"Keep {Specialisations.Name((Specialisations.Path)m_path)} for good"
                : m_drop >= 0 && m_take >= 0 ? $"{Traits.Name((Traits.T)m_drop)} becomes {Traits.Name((Traits.T)m_take)}"
                : "Choose a path to keep or a trait to swap";
            Text c = UiKit.Label(t, choice, Pad, H - 62f, W - 2f * Pad - 200f, 30f, UiKit.SizeBody);
            c.color = m_path >= 0 || m_take >= 0 ? UiKit.Green : UiKit.Dim;
            bool ready = can && (m_path >= 0 || (m_drop >= 0 && m_take >= 0) || NothingToChoose());
            Button go = UiKit.Btn(t, m_confirm ? "Confirm" : "Prestige", W - Pad - 180f, H - 66f, 180f, 40f, Go, UiKit.SizeBody);
            UiKit.Greyed(go, !ready);
        }

        private bool NothingToChoose() =>
            (!Specialisations.On || Specialisations.KeptCount(m_v) >= VillagerConfig.MaxKeptSpecs.Value || Specialisations.Keepable(m_v).Count == 0)
            && (!Traits.On || Traits.Of(m_v).Length == 0);

        private static void Dim(Transform t, string s, float y)
        {
            Text l = UiKit.Label(t, s, Pad, y, W - 2f * Pad, 28f, UiKit.SizeSmall);
            l.color = UiKit.Dim;
        }

        private void Go()
        {
            Player me = Player.m_localPlayer;
            if (!Prestige.Can(m_v, me, out string why)) { if (me != null) me.Message(MessageHud.MessageType.Center, why); return; }
            bool chosen = m_path >= 0 || (m_drop >= 0 && m_take >= 0);
            if (!chosen && !NothingToChoose()) return;
            if (!m_confirm) { m_confirm = true; Redraw(); return; }
            if (m_path >= 0) Prestige.Request(m_v, Prestige.KeepPath, m_path, 0);
            else if (m_take >= 0) Prestige.Request(m_v, Prestige.SwapTrait, m_drop, m_take);
            else Prestige.Request(m_v, Prestige.Nothing, 0, 0);
            m_path = m_drop = m_take = -1;
            m_confirm = false;
            m_refreshAt = Time.time + 0.6f;
            Redraw();
        }
    }
}
