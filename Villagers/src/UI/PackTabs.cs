using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Two tabs on the side of your own pack. The settlement you stand in sits at the top, above the game's armor, with its
    /// name. Your companions sit between the armor and the weight, with how many are with you. The way in to both without a key.
    /// </summary>
    internal static class PackTabs
    {
        private static GameUi.Jut s_companions, s_settlement;
        private static RectTransform s_on;
        private static float s_lookAt;
        private static bool s_failed;

        public static void Tick(Player p)
        {
            if (s_failed || !InventoryGui.IsVisible()) return;
            RectTransform pack = InventoryGui.instance.m_player;
            if (pack == null) return;
            if (s_on != pack || s_companions == null || s_companions.Go == null)
            {
                s_on = pack;
                s_companions = GameUi.MakeJutButton(pack, "VLG_CompanionsTab", VillagerIcons.Find("TrophyWolf"), () => VillagerSide.AfterClosing(() => CompanionsWindow.Open(Player.m_localPlayer)));
                s_settlement = GameUi.MakeJutButton(pack, "VLG_SettlementTab", VillagerIcons.Find("piece:guard_stone|piece:" + SettlementBanner.PrefabName), () => VillagerSide.AfterClosing(() =>
                {
                    SettlementBanner b = Player.m_localPlayer != null ? SettlementBanner.FindCovering(Player.m_localPlayer.transform.position) : null;
                    if (b != null) SettlementPanel.Open(b);
                }));
                if (s_companions == null || s_settlement == null) { s_failed = true; return; }
                Say(s_companions, "Companions", "Their orders, everyone you've hired, the keys");
                GameUi.NameOnJut(s_settlement);
                s_lookAt = 0f;
            }
            if (Time.unscaledTime < s_lookAt) return;
            s_lookAt = Time.unscaledTime + 0.5f;
            GameUi.PlaceJut(s_companions, false);
            GameUi.PlaceJut(s_settlement, true);
            s_companions.Set($"{WithYou(p)}/{VillagerConfig.MaxFollowers.Value}");
            SettlementBanner here = SettlementBanner.FindCovering(p.transform.position);
            bool home = here != null;
            if (home)
            {
                s_settlement.Set(here.NameOr("Settlement"));
                Say(s_settlement, here.NameOr("This settlement"), "Its villagers, buildings, stock");
            }
            if (s_settlement.Go.activeSelf != home) s_settlement.Go.SetActive(home);
        }

        private static int WithYou(Player p)
        {
            int n = 0;
            foreach (Villager v in Villager.Instances)
                if (v && v.IsValid && v.CurrentMode == Villager.Mode.Follow && v.IsMine(p)) n++;
            return n;
        }

        private static void Say(GameUi.Jut j, string name, string about) => (j.Go.GetComponent<HoverHint>() ?? j.Go.AddComponent<HoverHint>()).Set(name, about);
    }
}
