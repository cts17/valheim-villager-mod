using UnityEngine;

namespace Villagers
{
    /// <summary>The grave of a fallen villager: raise them here and now, take their things, or wait for the Priest.</summary>
    internal class GraveWindow : KitWindow<GraveWindow>
    {
        private GraveMark m_g;
        private TombStone m_t; // their tombstone, while it stands
        private string m_pick = "raise";

        internal static bool Open(GraveMark g, TombStone t) =>
            g != null && g.Open && Open("VLG_Grave", "grave's window", false, w => { w.m_g = g; w.m_t = t; }, 0f, 560f) != null;

        protected override bool StillWanted(Player p) =>
            m_g != null && m_g.Open && Vector3.Distance(p.transform.position, m_t != null ? m_t.transform.position : m_g.transform.position) <= 8f;

        internal static string JobOf(DeathRecord r) => r.Job > 0 ? Villager.JobName((Villager.JobType)r.Job) : "Companion";

        protected override void Describe(Page page)
        {
            Player p = Player.m_localPlayer;
            DeathRecord r = m_g.Rec;
            int cost = Respawner.TombCost, coins = p.GetInventory().CountItems("$item_coins");
            bool yours = r.OwnerId == p.GetPlayerID();
            Container c = m_t != null ? m_t.GetComponent<Container>() : null;
            int things = c != null && c.GetInventory() != null ? c.GetInventory().NrOfItems() : 0;
            page.Icon = VillagerIcons.Find("ui:mapicon_death|TrophySkeleton");
            page.Title = $"{r.Name}'s grave";
            page.Sub = yours ? JobOf(r) : $"{JobOf(r)}. Owner: {r.OwnerName}";
            page.PickId = m_pick;
            Sprite coin = UiKit.ItemIcon("Coins"), chest = VillagerIcons.Find("piece:piece_chest_wood"), rite = VillagerIcons.Building(RoleSign.Role.ReligiousSite);
            page.Left.Row(coin, $"Raise {r.Name}", "", cost.ToString(), m_pick == "raise", () => m_pick = "raise").About = "Or free at dusk";
            page.Left.Row(chest, "Take", "", things == 0 ? "None" : things == 1 ? "1 thing" : $"{things} things", m_pick == "take", () => m_pick = "take").Grey = things == 0;
            page.Left.Row(rite, "Wait", "", "Free", m_pick == "wait", () => m_pick = "wait").About = "Free at dusk. Needs a Priest at a Religious site";
            Parts b = page.Body, f = page.Foot;
            if (m_pick == "raise")
            {
                b.Head(coin, $"Raise {r.Name}");
                var need = new Cost { Label = "Cost" };
                need.Needs.Add(new Need { Icon = coin, Name = "Coins", Count = $"{coins} / {cost}", Short = coins < cost });
                b.Add(need);
                f.Big($"Raise for {cost}", () => { GraveMark g = m_g; Close(); g.Pay(p); }, coins >= cost);
            }
            else if (m_pick == "take")
            {
                b.Head(chest, "Take the things", things == 0 ? "Empty" : "");
                if (things > 0)
                {
                    foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems()) b.Cell(it.GetIcon(), it.m_stack > 1 ? it.m_stack.ToString() : "", false, null).Hover = Loc.Of(it.m_shared.m_name);
                    f.Big("Take", () => { TombStone t = m_t; Close(); if (t != null) t.Interact(p, false, false); });
                }
            }
            else
            {
                b.Head(rite, "Dusk rite", "At dusk");
                if (!r.HasHome) b.Text(UiKit.Col(KitLook.HexNeeds, "No home, no rite"));
            }
        }
    }
}
