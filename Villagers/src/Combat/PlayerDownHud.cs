using System;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>What you see while you're down: a darker screen, the seconds you have left, who's coming, then two buttons: call your followers, give up.</summary>
    internal static class PlayerDownHud
    {
        private static GameObject s_box;
        private static Image s_ring;
        private static Text s_seconds, s_help;
        private static Text s_callSub, s_quitSub;
        private static Button s_call, s_quit;
        private static float s_lookAt, s_sureUntil;

        public static void Show(Player p, float left)
        {
            try
            {
                Transform root = UiKit.Root;
                if (root == null) return;
                if (s_box == null || s_box.transform.parent != root) Build(root);
                if (!s_box.activeSelf) { s_box.SetActive(true); s_lookAt = s_sureUntil = 0f; }
                s_ring.fillAmount = Mathf.Clamp01(left / Mathf.Max(1f, VillagerConfig.DownSeconds.Value));
                Set(s_seconds, Mathf.CeilToInt(left).ToString());
                float quit = PlayerDown.GivingUp;
                bool sure = Time.unscaledTime < s_sureUntil;
                Set(UiKit.ButtonText(s_quit), quit > 0f ? "Dying" + new string('.', 1 + Mathf.FloorToInt(quit * 5f)) : sure ? "Yes, give up" : "Give up");
                Set(s_quitSub, sure ? "Press again to die" : Localization.instance.Localize("You die here. Press twice, or hold [<color=yellow><b>$KEY_Use</b></color>]"));
                if (Time.time < s_lookAt) return;
                s_lookAt = Time.time + 0.5f;
                string who = PlayerDown.HelperOf(p, out bool beside);
                Set(s_help, who.Length > 0 ? UiKit.Col(UiKit.HexGreen, beside ? $"{who} is helping you up" : $"{who} is on their way")
                    : PlayerDown.HelpAbout(p) ? "Someone must help you up" : "Nobody can help");
                int n = PlayerDown.Followers(p);
                string key = LeftBehind.KeyText(VillagerConfig.RecallKey.Value);
                Set(s_callSub, (n == 0 ? "Nobody follows you" : n == 1 ? "1 of them can come" : $"{n} of them can come") + (key.Length > 0 && n > 0 ? $". Or press [<color=yellow><b>{key}</b></color>]" : ""));
                UiKit.Greyed(s_call, n == 0);
            }
            catch (Exception e) { VLog.Once("pdown-hud", "Couldn't draw the screen for a player who is down: " + e.Message); }
        }

        public static void Hide() { if (s_box != null) s_box.SetActive(false); }

        public static void Reset()
        {
            if (s_box != null) UnityEngine.Object.Destroy(s_box);
            s_box = null;
        }

        private static void Set(Text t, string s) { if (t.text != s) t.text = s; }

        private static void Build(Transform root)
        {
            Reset();
            s_box = new GameObject("vlg_playerdown", typeof(RectTransform));
            s_box.transform.SetParent(root, false);
            UiKit.Fill(s_box);
            s_box.transform.SetAsFirstSibling();
            UiKit.Fill(UiKit.Box(s_box.transform, new Color(0.12f, 0f, 0f, 0.38f)));

            const float at = 90f; // the ring's middle, above the crosshair
            Text title = Line("You're down", at + 78f, UiKit.SizeTitle + 8);
            title.font = UiKit.TitleFont;
            title.color = UiKit.Orange;
            Ring(new Color(0f, 0f, 0f, 0.55f), at);
            s_ring = Ring(UiKit.Red, at);
            s_ring.type = Image.Type.Filled;
            s_ring.fillMethod = Image.FillMethod.Radial360;
            s_ring.fillOrigin = (int)Image.Origin360.Top;
            s_ring.fillClockwise = false;
            s_seconds = Line("", at, UiKit.SizeTitle);
            s_help = Line("", at - 70f, UiKit.SizeBody + 1);

            const float w = 270f;
            s_call = Press("Call followers", -w / 2f - 6f, w, () => { if (Player.m_localPlayer != null) Villager.RecallAll(Player.m_localPlayer); });
            s_quit = Press("Give up", w / 2f + 6f, w, () =>
            {
                if (Time.unscaledTime < s_sureUntil) { s_sureUntil = 0f; PlayerDown.GiveUp(Player.m_localPlayer); }
                else s_sureUntil = Time.unscaledTime + 5f;
            });
            s_callSub = Line("", -172f, UiKit.SizeSmall, w, -w / 2f - 6f);
            s_quitSub = Line("", -172f, UiKit.SizeSmall, w, w / 2f + 6f);
            Text look = Line("Right mouse: look round", -206f, UiKit.SizeSmall);
            look.color = UiKit.Dim;
        }

        private static Image Ring(Color c, float y)
        {
            Image i = UiKit.Box(s_box.transform, c).GetComponent<Image>();
            i.sprite = UiKit.Ring(0.82f);
            UiKit.PlaceCentered(i.gameObject, 0f, y, 96f, 96f);
            return i;
        }

        private static Button Press(string s, float x, float w, UnityEngine.Events.UnityAction act)
        {
            Button b = UiKit.Btn(s_box.transform, s, 0f, 0f, w, 52f, () => act(), UiKit.SizeHeading);
            UiKit.PlaceCentered(b.gameObject, x, -124f, w, 52f);
            return b;
        }

        private static Text Line(string s, float y, int size, float w = 600f, float x = 0f)
        {
            Text t = UiKit.Label(s_box.transform, s, 0f, 0f, w, size + 14f, size, TextAnchor.MiddleCenter);
            UiKit.PlaceCentered(t.gameObject, x, y, w, size + 14f);
            t.raycastTarget = false;
            return t;
        }
    }
}
