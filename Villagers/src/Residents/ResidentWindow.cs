using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>E on a resident their village has offered: who they are, and taking them along.</summary>
    internal class ResidentWindow : KitWindow<ResidentWindow>
    {
        private Villager m_v;

        public static bool Open(Villager v, Player p)
        {
            if (v == null || p == null || !v.ResidentOffered || v.IsDown) return false;
            return Open("VLG_Resident", "resident's window", false, w => w.m_v = v) != null;
        }

        protected override bool StillWanted(Player p) =>
            m_v != null && m_v.ResidentOffered && !m_v.IsDown && !HirePending.Has(m_v.Zdo.m_uid) && Vector3.Distance(p.transform.position, m_v.transform.position) <= 8f;

        protected override void Tick(Player p)
        {
            Approach.WindowOpen(m_v, p); // they stay while you talk
            base.Tick(p);
        }

        protected override void Describe(Page page)
        {
            Player p = Player.m_localPlayer;
            Villager v = m_v;
            int cost = v.ResidentCost, coins = p.GetInventory().CountItems("$item_coins");
            bool room = v.CanLeadMore(p);
            page.Icon = VillagerIcons.Find("ui:emote_wave|HelmetLeather|TrophyBoar");
            page.Title = v.VName;
            page.Level = Leveling.On ? Leveling.Level(v).ToString() : "";
            page.Sub = "Would come with you";
            page.PickId = "join";
            page.Left.Cap("Join");
            page.Left.Row(VillagerIcons.Find(VillagerIcons.Bed), "Take along", "", cost > 0 ? cost.ToString() : "Free", true, () => { });
            Parts b = page.Body;
            b.Head(VillagerIcons.Find(VillagerIcons.Bed), "Take along", "");
            b.Text("Their village can spare them");
            if (cost > 0)
            {
                var c = new Cost { Label = "Cost" };
                c.Needs.Add(new Need { Icon = UiKit.ItemIcon("Coins"), Name = "Coins", Count = $"{coins} / {cost}", Short = coins < cost });
                b.Add(c);
            }
            if (!room) b.Text(UiKit.Col(KitLook.HexBad, $"Party full ({VillagerConfig.MaxFollowers.Value})"));
            if (Traits.Of(v).Length > 0)
            {
                b.Line();
                b.Cap("Traits");
                foreach (Traits.T t in Traits.Of(v)) b.Row(VillagerIcons.Find("Thistle|Dandelion"), Traits.Name(t), "", "", false, null).About = VillagerPanel.Sure(Traits.Describe(t));
            }
            page.Foot.Big(cost > 0 ? $"Take along ({cost})" : "Take along", () => v.TakeOnResident(p), room && coins >= cost);
        }
    }
}
