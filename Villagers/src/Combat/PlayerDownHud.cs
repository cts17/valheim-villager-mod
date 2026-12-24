using System;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>What you see while you're down: a darker screen, the seconds you have left, who's coming, and how to give up.</summary>
    internal static class PlayerDownHud
    {
        private static GameObject s_box;
        private static Image s_ring;
        private static Text s_seconds, s_help, s_giveUp;
        private static float s_lookAt;

        public static void Show(Player p, float left)
        {
            try
            {
                Transform root = UiKit.Root;
                if (root == null) return;
                if (s_box == null || s_box.transform.parent != root) Build(root);
                if (!s_box.activeSelf) { s_box.SetActive(true); s_lookAt = 0f; }
                s_ring.fillAmount = Mathf.Clamp01(left / Mathf.Max(1f, VillagerConfig.DownSeconds.Value));
                Set(s_seconds, Mathf.CeilToInt(left).ToString());
                float quit = PlayerDown.GivingUp;
                Set(s_giveUp, quit > 0f ? UiKit.Col(UiKit.HexRed, "Giving up" + new string('.', 1 + Mathf.FloorToInt(quit * 5f)))
                    : Localization.instance.Localize("Hold [<color=yellow><b>$KEY_Use</b></color>] to give up"));
                if (Time.time < s_lookAt) return;
                s_lookAt = Time.time + 0.5f;
                string who = PlayerDown.HelperOf(p, out bool beside);
                Set(s_help, who.Length > 0 ? UiKit.Col(UiKit.HexGreen, beside ? $"{who} is helping you up" : $"{who} is on their way")
                    : PlayerDown.HelpAbout(p) ? "Someone has to kneel beside you for a moment" : "There's nobody left to help you");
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
            s_giveUp = Line("", at - 98f, UiKit.SizeSmall);
        }

        private static Image Ring(Color c, float y)
        {
            Image i = UiKit.Box(s_box.transform, c).GetComponent<Image>();
            i.sprite = UiKit.Ring(0.82f);
            UiKit.PlaceCentered(i.gameObject, 0f, y, 96f, 96f);
            return i;
        }

        private static Text Line(string s, float y, int size)
        {
            Text t = UiKit.Label(s_box.transform, s, 0f, 0f, 600f, size + 14f, size, TextAnchor.MiddleCenter);
            UiKit.PlaceCentered(t.gameObject, 0f, y, 600f, size + 14f);
            return t;
        }
    }
}
