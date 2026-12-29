using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// Party cards. A small card for each villager with you, at the left of the screen: their party role's picture, name,
    /// level, one word when there's something to know (down, low stamina, waiting), then bars for health, stamina, eitr
    /// (for one who has some) and a thin one for experience. Hidden with the game's HUD, or with FollowerHud off.
    /// Cards are made once and reused; they update five times a second.
    /// </summary>
    internal static class FollowerHud
    {
        private const float CardW = 270f, CardH = 66f, CardGap = 6f;
        private const float XpY = 51f, XpH = 5f;
        private const int MaxCards = 8;

        private class Card
        {
            public GameObject Root;
            public Image Icon;
            public Text Name, State;
            public UiKit.Bar Health, Stamina, Eitr, Xp;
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
            {
                CompanionWheel.CompanionsInto(p, s_shown); // the waiting ones near you too
                if (s_shown.Count > MaxCards) s_shown.RemoveRange(MaxCards, s_shown.Count - MaxCards);
            }
            if (s_shown.Count == 0) { Hide(); return; }

            if (s_root == null)
            {
                Transform parent = UiKit.Root;
                if (parent == null) return;
                s_root = new GameObject("VLG_FollowerHud", typeof(RectTransform));
                s_root.transform.SetParent(parent, false);
                s_root.transform.SetAsFirstSibling(); // under any window
                PanelMover.Attach(s_root, "VLG_FollowerHud", false); // drag the cards (with the inventory open, so the mouse shows)
            }
            if (!s_root.activeSelf) s_root.SetActive(true);
            RectTransform rt = (RectTransform)s_root.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(VillagerConfig.FollowerHudX.Value, -VillagerConfig.FollowerHudY.Value) + PanelMover.Offset("VLG_FollowerHud");
            rt.sizeDelta = new Vector2(CardW, s_shown.Count * (CardH + CardGap) - CardGap); // only the cards shown, so they can stand low on the screen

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
            back.raycastTarget = true; // something to grab, to drag the cards
            // the role as a large icon filling the card's height, and right next to it the name and the bars
            // for health, stamina and eitr (the eitr bar only for one who has eaten something that gives eitr).
            Image slot = UiKit.Inset(t, 3f, 3f, CardH - 6f, CardH - 6f, 0.45f);
            slot.raycastTarget = false;
            c.Icon = UiKit.Icon(t, null, 5f, 5f, CardH - 10f);
            c.Icon.raycastTarget = false;

            const float x = CardH + 2f, w = CardW - x - 6f;
            c.Name = UiKit.Label(t, "", x, 1f, w, 20f, UiKit.SizeSmall);
            c.Name.color = UiKit.Beige;
            c.Name.horizontalOverflow = HorizontalWrapMode.Overflow;
            c.State = UiKit.Label(t, "", x, 1f, w, 20f, UiKit.SizeSmall - 2, TextAnchor.MiddleRight);
            c.State.color = KitLook.Soft;

            c.Health = new UiKit.Bar(t, x, 23f, w, 13f, UiKit.HealthColor(1f));
            c.HealthText = UiKit.Label(c.Health.Root.transform, "", 0f, -2f, w - 4f, 16f, UiKit.SizeSmall - 3, TextAnchor.MiddleRight);
            c.Stamina = new UiKit.Bar(t, x, 40f, w, 9f, UiKit.StaminaColor);
            c.Eitr = new UiKit.Bar(t, x, 51f, w, 8f, UiKit.EitrColor);
            c.Xp = new UiKit.Bar(t, x, XpY, w, XpH, UiKit.Orange); // experience to the next level
            return c;
        }

        private static void Fill(Card c, Villager v)
        {
            CombatRole.Role role = CombatRole.Chosen(v);
            Sprite icon = ShipCourse.Flag(v) ? VillagerIcons.Find(CompanionWheel.IcoHelm) : null; // a ship while they steer
            if (icon == null) icon = VillagerIcons.For((int)Villager.Mode.Follow, 0, (int)role);
            if (c.Icon.sprite != icon) { c.Icon.sprite = icon; c.Icon.gameObject.SetActive(icon != null); }

            int level = Leveling.Level(v);
            string doing = Doing(v);
            string name = $"<b>{v.VName}</b> {(Leveling.On ? UiKit.Col(KitLook.HexSoft, level.ToString()) : "")}";
            if (c.Name.text != name) c.Name.text = name;
            if (c.State.text != doing) c.State.text = doing;

            float max = Mathf.Max(1f, v.m_humanoid.GetMaxHealth());
            float hp = Mathf.Max(0f, v.m_humanoid.GetHealth());
            c.Health.Set(hp / max, UiKit.HealthColor(hp / max));
            string ht = $"{Mathf.CeilToInt(hp)}/{Mathf.CeilToInt(max)}";
            if (c.HealthText.text != ht) c.HealthText.text = ht;

            bool stamina = VillagerConfig.Stamina.Value && v.m_food != null;
            c.Stamina.Show(stamina);
            if (stamina) c.Stamina.Set(v.m_food.Stamina / Mathf.Max(1f, v.m_food.MaxStamina), UiKit.StaminaColor);
            float maxEitr = v.m_food != null ? v.m_food.MaxEitr : 0f;
            c.Eitr.Show(maxEitr > 0f);
            if (maxEitr > 0f) c.Eitr.Set(v.m_food.Eitr / maxEitr, UiKit.EitrColor);

            // right under the stamina, or under the eitr for one who has some
            c.Xp.Show(Leveling.On);
            if (Leveling.On)
            {
                ((RectTransform)c.Xp.Root.transform).anchoredPosition = new Vector2(CardH + 2f, -(maxEitr > 0f ? XpY + 9f : XpY));
                c.Xp.Set(level >= Leveling.MaxLevel ? 1f : Leveling.Xp(v) / Mathf.Max(1f, Leveling.XpToNext(level)), UiKit.Orange);
            }
        }

        /// <summary>What there is to know about them now; "" when all is well.</summary>
        private static string Doing(Villager v)
        {
            if (v.IsDown) return UiKit.Col(KitLook.HexBad, $"Down, {KnockOut.SecondsLeft(v):0} s");
            if (v.CurrentMode == Villager.Mode.Wait) return "Waiting";
            CombatDriver cd = v.m_combat;
            bool foe = cd != null && cd.Target != null;
            if (VillagerConfig.Stamina.Value && v.m_food != null && v.m_food.MaxStamina > 0f && v.m_food.Stamina < v.m_food.MaxStamina * 0.2f) return UiKit.Col(KitLook.HexNeeds, "Low stamina");
            if (!foe && CatchUpSprint.Left(v) > 0f) return "Catching up";
            if (ShipCourse.Flag(v)) return SeaTrip.Card(v);
            if (!foe) return "";
            switch (cd.Now)
            {
                case CombatDriver.Stance.Retreat: return UiKit.Col(KitLook.HexNeeds, "Backing off");
                case CombatDriver.Stance.HoldBack: return "Holding back";
                case CombatDriver.Stance.Fight: return "Fighting";
                default: return "";
            }
        }
    }
}
