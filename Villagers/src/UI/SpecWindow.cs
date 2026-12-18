using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.124.0: the Paths window: the four paths of a villager's chosen role, as four cards. A path is picked at
    /// SpecFirstLevel (7) and a second at SpecSecondLevel (14), and picks are for good, so Choose asks once more
    /// (Confirm) before it counts. Opened from Paths (the helmet) in the villager's settings beside the inventory.
    /// </summary>
    internal class SpecWindow : UiWindow<SpecWindow>
    {
        private const float W = 700f, Pad = 26f, Gap = 10f, Top = 92f, CardH = 214f, BtnW = 150f, BtnH = 36f;

        private Villager m_v;
        private CombatRole.Role m_role;
        private Text m_status;
        private readonly Button[] m_btns = new Button[Specialisations.PerRole];
        private int m_confirm = -1;
        private float m_refreshAt;

        public static bool Open(Villager v)
        {
            Player p = Player.m_localPlayer;
            if (p == null || v == null || !v.IsValid) return false;
            if (!Specialisations.On)
            {
                p.Message(MessageHud.MessageType.Center, "Specialisations are off (Smart combat, levels and Specialisations must be on in the config)");
                return false;
            }
            if (!Specialisations.ActiveRole(v, out CombatRole.Role r))
            {
                p.Message(MessageHud.MessageType.Center, $"Choose a fighting role for {v.VName} first: Auto has no paths");
                return false;
            }
            float h = Top + 2f * CardH + Gap + Pad;
            return Show("VLG_SpecWindow", W, h, "paths", w => { w.m_v = v; w.m_role = r; }) != null;
        }

        // While you're near them and they keep the same role.
        protected override bool StillWanted(Player p) =>
            m_v != null && m_v.IsValid && Vector3.Distance(p.transform.position, m_v.transform.position) < 30f
            && Specialisations.ActiveRole(m_v, out CombatRole.Role r) && r == m_role;

        protected override void Build()
        {
            Transform t = transform;
            Text title = UiKit.Title(t, $"{m_v.VName}: {CombatRole.Name(m_role)} paths", Pad, 18f, W - 2f * Pad);
            title.color = UiKit.Orange;
            m_status = UiKit.Label(t, "", Pad, 56f, W - 2f * Pad, 28f, UiKit.SizeSmall);
            m_status.color = UiKit.Dim;

            float cw = (W - 2f * Pad - Gap) / 2f;
            for (int i = 0; i < Specialisations.PerRole; i++)
            {
                int idx = i;
                Specialisations.Path p = Specialisations.PathOf(m_role, i);
                float x = Pad + (i % 2) * (cw + Gap), y = Top + (i / 2) * (CardH + Gap);
                UiKit.Inset(t, x, y, cw, CardH);
                Text name = UiKit.Label(t, Specialisations.Name(p), x + 12f, y + 8f, cw - 24f, 28f, UiKit.SizeHeading);
                name.color = UiKit.Orange;
                UiKit.Label(t, Specialisations.Does(p), x + 12f, y + 40f, cw - 24f, 58f, UiKit.SizeSmall);
                Text buff = UiKit.Label(t, Specialisations.Buff(p), x + 12f, y + 100f, cw - 24f, 64f, UiKit.SizeSmall);
                buff.color = UiKit.Green;
                m_btns[i] = UiKit.Btn(t, "", x + cw - BtnW - 12f, y + CardH - BtnH - 10f, BtnW, BtnH, () => Click(idx), UiKit.SizeSmall);
            }
            Refresh();
        }

        private int SlotOf(int path)
        {
            for (int s = 0; s < Specialisations.AllSlots; s++) // 0.126.0: kept ones too
                if (Specialisations.Picked(m_v, m_role, s) == path) return s;
            return -1;
        }

        private void Click(int i)
        {
            if (m_v == null || !m_v.IsValid) return;
            Specialisations.Path p = Specialisations.PathOf(m_role, i);
            if (SlotOf((int)p) >= 0 || Specialisations.OpenSlot(m_v) < 0) return;
            if (m_confirm != i) { m_confirm = i; Refresh(); return; }
            m_confirm = -1;
            Specialisations.Request(m_v, p);
            Player me = Player.m_localPlayer;
            if (me != null) me.Message(MessageHud.MessageType.Center, $"{m_v.VName} takes the {Specialisations.Name(p)} path");
            m_refreshAt = Time.time + 0.4f; // the villager's PC writes it; show it once it's back
        }

        protected override void Tick(Player p)
        {
            if (Time.time < m_refreshAt) return;
            m_refreshAt = Time.time + 0.5f;
            Refresh();
        }

        private void Refresh()
        {
            if (m_v == null || !m_v.IsValid) return;
            int level = Leveling.Level(m_v);
            int open = Specialisations.OpenSlot(m_v);
            int next = -1; // the next slot their level hasn't reached, for "opens at level N"
            for (int s = 0; s < Specialisations.Slots; s++)
                if (Specialisations.Picked(m_v, m_role, s) < 0 && level < Specialisations.SlotLevel(s)) { next = s; break; }

            string status = $"Level {level}. Picks at levels {Specialisations.SlotLevel(0)} and {Specialisations.SlotLevel(1)}. Picks are for good.";
            if (open >= 0) status += " A pick is open.";
            if (m_status.text != status) m_status.text = status;

            for (int i = 0; i < Specialisations.PerRole; i++)
            {
                Button b = m_btns[i];
                int path = (int)Specialisations.PathOf(m_role, i);
                int slot = SlotOf(path);
                string label;
                bool grey, lit = false;
                if (slot >= Specialisations.Slots) { label = "Kept for good"; grey = false; lit = true; } // 0.126.0: by a prestige
                else if (slot >= 0) { label = $"Chosen (level {Specialisations.SlotLevel(slot)})"; grey = false; lit = true; }
                else if (open >= 0) { label = m_confirm == i ? "Confirm" : "Choose"; grey = false; }
                else if (next >= 0) { label = $"Opens at level {Specialisations.SlotLevel(next)}"; grey = true; }
                else { label = "Not chosen"; grey = true; }
                Text bt = UiKit.ButtonText(b);
                if (bt != null && bt.text != label) bt.text = label;
                UiKit.Greyed(b, grey);
                UiKit.SetTabSelected(b, lit);
            }
            if (open < 0) m_confirm = -1;
        }
    }
}
