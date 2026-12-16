using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// 0.60.9: party frames. While villagers follow you, a small card for each sits at the left of the screen: their
    /// combat role's icon, name and level, role and stance, what they're doing in a fight, and bars for health and
    /// stamina like the game's. Hidden when the game's HUD is hidden, under the menu, or with FollowerHud off.
    /// Cards are made once and reused; they update five times a second.
    /// </summary>
    internal static class FollowerHud
    {
        private const float CardW = 270f, CardH = 66f, CardGap = 6f;
        private const int MaxCards = 8;

        private class Card
        {
            public GameObject Root;
            public Image Icon;
            public Text Name, Line;
            public UiKit.Bar Health, Stamina;
            public Text HealthText;
        }

        private static GameObject s_root;
        private static readonly List<Card> s_cards = new List<Card>();
        private static readonly List<Villager> s_shown = new List<Villager>();
        private static float s_next;

        /// <summary>Every frame from the plugin.</summary>
        public static void Tick(Player p)
        {
            if (Time.unscaledTime < s_next) return;
            s_next = Time.unscaledTime + 0.2f;
            try { Update(p); }
            catch (Exception e)
            {
                VLog.Once("follower-hud", "The followers' overlay failed, turning it off until a restart: " + e.Message);
                Hide();
                s_next = float.MaxValue;
            }
        }

        public static void Hide()
        {
            if (s_root != null && s_root.activeSelf) s_root.SetActive(false);
        }

        /// <summary>For WorldReset: drop the cards (the next world makes them again).</summary>
        public static void Reset()
        {
            if (s_root != null) UnityEngine.Object.Destroy(s_root);
            s_root = null;
            s_cards.Clear();
            s_shown.Clear();
            s_next = 0f;
        }

        private static void Update(Player p)
        {
            s_shown.Clear();
            if (VillagerConfig.FollowerHud.Value && p != null && !p.IsDead() && !Hud.IsUserHidden())
                foreach (Villager v in Villager.Instances)
                    if (v && v.IsValid && v.IsMine(p) && v.CurrentMode == Villager.Mode.Follow && s_shown.Count < MaxCards) s_shown.Add(v);
            if (s_shown.Count == 0) { Hide(); return; }

            if (s_root == null)
            {
                Transform parent = UiKit.Root;
                if (parent == null) return;
                s_root = new GameObject("VLG_FollowerHud", typeof(RectTransform));
                s_root.transform.SetParent(parent, false);
                s_root.transform.SetAsFirstSibling(); // under any window
            }
            if (!s_root.activeSelf) s_root.SetActive(true);
            RectTransform rt = (RectTransform)s_root.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(VillagerConfig.FollowerHudX.Value, -VillagerConfig.FollowerHudY.Value);
            rt.sizeDelta = new Vector2(CardW, MaxCards * (CardH + CardGap));

            while (s_cards.Count < s_shown.Count) s_cards.Add(MakeCard(s_root.transform, s_cards.Count));
            for (int i = 0; i < s_cards.Count; i++)
            {
                bool on = i < s_shown.Count;
                if (s_cards[i].Root.activeSelf != on) s_cards[i].Root.SetActive(on);
                if (on) Fill(s_cards[i], s_shown[i]);
            }
        }

        private static Card MakeCard(Transform parent, int index)
        {
            var c = new Card();
            c.Root = new GameObject("card", typeof(RectTransform));
            c.Root.transform.SetParent(parent, false);
            UiKit.Place(c.Root, 0f, index * (CardH + CardGap), CardW, CardH);
            Transform t = c.Root.transform;

            Image back = UiKit.Inset(t, 0f, 0f, CardW, CardH, 0.5f);
            back.raycastTarget = false;
            Image slot = UiKit.Inset(t, 6f, 7f, 52f, 52f, 0.45f);
            slot.raycastTarget = false;
            c.Icon = UiKit.Icon(t, null, 10f, 11f, 44f);
            c.Icon.raycastTarget = false;

            const float x = 66f, w = CardW - x - 8f;
            c.Name = UiKit.Label(t, "", x, 3f, w, 20f, UiKit.SizeSmall);
            c.Name.color = UiKit.Beige;
            c.Name.horizontalOverflow = HorizontalWrapMode.Overflow;
            c.Line = UiKit.Label(t, "", x, 21f, w, 18f, UiKit.SizeSmall - 2);   // 0.107.1: 13, was 12
            c.Line.color = UiKit.Dim;
            c.Line.horizontalOverflow = HorizontalWrapMode.Overflow;

            c.Health = new UiKit.Bar(t, x, 41f, w, 11f, UiKit.HealthColor(1f));
            c.HealthText = UiKit.Label(c.Health.Root.transform, "", 0f, -3f, w - 4f, 16f, UiKit.SizeSmall - 3, TextAnchor.MiddleRight);   // 0.107.1: 12, was 10
            c.Stamina = new UiKit.Bar(t, x, 55f, w, 6f, UiKit.StaminaColor);
            return c;
        }

        private static void Fill(Card c, Villager v)
        {
            CombatRole.Role role = CombatRole.Chosen(v);
            Sprite icon = VillagerIcons.For((int)Villager.Mode.Follow, 0, (int)role);
            if (c.Icon.sprite != icon) { c.Icon.sprite = icon; c.Icon.gameObject.SetActive(icon != null); }

            int level = Leveling.Level(v);
            string name = $"{v.FullName} <color={UiKit.HexDim}><size={UiKit.SizeSmall - 2}>lv {level}</size></color>";
            if (c.Name.text != name) c.Name.text = name;

            Stances.Stance stance = Stances.Active(v);
            string style = CombatRole.Name(role) + (stance != Stances.Stance.Normal ? ", " + Stances.Name(stance).ToLowerInvariant() : "");
            string doing = Doing(v);
            string line = doing.Length > 0 ? $"{style} · {doing}" : style;
            if (c.Line.text != line) c.Line.text = line;

            float max = Mathf.Max(1f, v.m_humanoid.GetMaxHealth());
            float hp = Mathf.Max(0f, v.m_humanoid.GetHealth());
            c.Health.Set(hp / max, UiKit.HealthColor(hp / max));
            string ht = $"{Mathf.CeilToInt(hp)}/{Mathf.CeilToInt(max)}";
            if (c.HealthText.text != ht) c.HealthText.text = ht;

            bool stamina = VillagerConfig.Stamina.Value && v.m_food != null;
            c.Stamina.Show(stamina);
            if (stamina) c.Stamina.Set(v.m_food.Stamina / Mathf.Max(1f, v.m_food.MaxStamina), UiKit.StaminaColor);
        }

        /// <summary>A few words on their state: knocked out, fighting, backing off.</summary>
        private static string Doing(Villager v)
        {
            if (v.IsDown) return UiKit.Col(UiKit.HexRed, "knocked out");
            CombatDriver cd = v.m_combat;
            if ((cd == null || cd.Target == null) && CatchUpSprint.Left(v) > 0f) return UiKit.Col(UiKit.HexGreen, "catching up"); // 0.111.0
            if (cd == null || cd.Target == null) return "";
            switch (cd.Now)
            {
                case CombatDriver.Stance.Retreat: return UiKit.Col(UiKit.HexYellow, "backing off");
                case CombatDriver.Stance.HoldBack: return "holding back";
                case CombatDriver.Stance.Fight: return UiKit.Col(UiKit.HexOrange, "fighting");
                default: return "";
            }
        }
    }
}
