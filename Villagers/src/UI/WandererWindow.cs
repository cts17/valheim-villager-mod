using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// E on a villager nobody has hired: who they are, then each way to take them in, or send them away. A stranger at your
    /// settlement stone who asks to join (Petition) can be let in for less.
    /// </summary>
    internal class WandererWindow : KitWindow<WandererWindow>
    {
        private Villager m_v;
        private string m_pick;

        public static bool Open(Villager v, Player p)
        {
            if (v == null || p == null || !v.IsWanderer || v.IsDown) return false;
            if (HirePending.Has(v.Zdo.m_uid)) { p.Message(MessageHud.MessageType.Center, $"{v.VName} is just joining you"); return true; }
            return Open("VLG_Wanderer", "wanderer's window", false, w => w.m_v = v) != null;
        }

        protected override bool StillWanted(Player p) =>
            m_v != null && m_v.IsWanderer && !m_v.IsDown && !HirePending.Has(m_v.Zdo.m_uid) && Vector3.Distance(p.transform.position, m_v.transform.position) <= 8f;

        protected override void Tick(Player p)
        {
            Approach.WindowOpen(m_v, p); // they stay while you talk
            base.Tick(p);
        }

        private static int Coins(Player p) => p.GetInventory().CountItems("$item_coins");
        private static Sprite Coin => UiKit.ItemIcon("Coins");

        private static Cost Price(string label, int cost, int have)
        {
            var c = new Cost { Label = label };
            c.Needs.Add(new Need { Icon = Coin, Name = "Coins", Count = $"{have} / {cost}", Short = have < cost });
            return c;
        }

        protected override void Describe(Page page)
        {
            Player p = Player.m_localPlayer;
            Villager v = m_v;
            bool offers = Petition.Offers(v), mine = !Petition.Visiting(v) || Petition.MayAnswer(v, p);
            Errands.Errand errand = Errands.Of(v);
            page.Icon = VillagerIcons.Find("ui:emote_wave|HelmetLeather|TrophyBoar");
            page.Title = v.VName;
            page.Level = Leveling.On ? Leveling.Level(v).ToString() : "";
            page.Sub = $"{HiringConfig.Names[v.BiomeTier]} wanderer";

            var ids = new List<string>();
            int coins = Coins(p), cost = Errands.Cost(v, p), offer = offers ? Petition.Cost(v) : 0;
            if (offers) ids.Add("offer");
            else
            {
                ids.Add("coins");
                if (HiringConfig.Current.HireWithFood) ids.Add("food");
                if (errand.Valid) ids.Add("quest");
            }
            ids.Add("away");
            if (m_pick == null || !ids.Contains(m_pick)) m_pick = ids[0];
            page.PickId = m_pick;

            Row R(string id, Sprite icon, string name, string right) => page.Left.Row(icon, name, "", right, m_pick == id, () => m_pick = id);
            page.Left.Cap(offers ? "Wants to join" : "Hire");
            if (offers) R("offer", VillagerIcons.Find(VillagerIcons.Bed), "Move in", offer.ToString());
            else
            {
                R("coins", Coin, "For coins", cost.ToString());
                if (ids.Contains("food")) R("food", UiKit.ItemIcon("CookedMeat"), "For a meal", VillagerConfig.HireFoodAmount.Value.ToString());
                if (errand.Valid) R("quest", UiKit.ItemIcon(errand.Slay ? Errands.TrophyOf(errand.Target) : errand.Target), "After a quest", Errands.Price(v, true).ToString());
            }
            page.Left.Line();
            R("away", VillagerIcons.Find(VillagerIcons.Stop), "Send away", "");

            Parts b = page.Body, f = page.Foot;
            bool room = v.CanLeadMore(p);
            switch (m_pick)
            {
                case "offer":
                    b.Head(VillagerIcons.Job(Petition.Job(v)), "Move in", Villager.JobName(Petition.Job(v)));
                    if (mine) b.More("Wants to settle here");
                    else b.Text($"{Petition.OwnerName(v)}'s to answer");
                    b.Add(Price("Cost", offer, coins));
                    About(b, v);
                    f.Big("Let in", () => Petition.Accept(v, p), mine && coins >= offer);
                    break;
                case "coins":
                    b.Head(Coin, "For coins", "");
                    b.Add(Price("Cost", cost, coins));
                    if (errand.Valid && !Errands.Done(v, p)) b.Text($"{Errands.Price(v, true)} after their quest", true);
                    Full(b, room);
                    About(b, v);
                    f.Big($"Hire ({cost})", () => v.HireFromPanel(p), room && coins >= cost);
                    break;
                case "food": Food(b, f, v, p, room); break;
                case "quest": Quest(b, f, v, p, errand); break;
                case "away":
                    b.Head(VillagerIcons.Find(VillagerIcons.Stop), "Send away", v.IsLeaving ? "Already leaving" : "");
                    b.Text(mine ? UiKit.Col(KitLook.HexBad, "Gone for good") : $"{Petition.OwnerName(v)}'s to decide");
                    f.Big("Send away", () => { v.AskToLeave(p); Close(); }, mine && !v.IsLeaving, "Yes");
                    break;
            }
        }

        private static void Full(Parts b, bool room)
        {
            if (!room) b.Text(UiKit.Col(KitLook.HexBad, $"Party full ({VillagerConfig.MaxFollowers.Value})"));
        }

        private void Food(Parts b, Parts f, Villager v, Player p, bool room)
        {
            int need = VillagerConfig.HireFoodAmount.Value;
            ItemDrop.ItemData food = v.FoodToHire(p);
            b.Head(UiKit.ItemIcon("CookedMeat"), "For a meal", "");
            b.More($"{need} of one food");
            var have = new Dictionary<string, int>();
            var first = new Dictionary<string, ItemDrop.ItemData>();
            foreach (ItemDrop.ItemData it in p.GetInventory().GetAllItems())
            {
                if (!ItemUtil.IsFood(it)) continue;
                have.TryGetValue(it.m_shared.m_name, out int n);
                have[it.m_shared.m_name] = n + it.m_stack;
                first[it.m_shared.m_name] = it;
            }
            if (have.Count == 0) b.Text(UiKit.Col(KitLook.HexBad, "No food"));
            else
            {
                var c = new Cost { Label = have.Count == 1 ? "Have" : "Any one" };
                foreach (KeyValuePair<string, int> kv in have.OrderByDescending(x => x.Value).Take(4))
                    c.Needs.Add(new Need { Icon = first[kv.Key].GetIcon(), Name = Loc.Of(kv.Key), Count = $"{kv.Value} / {need}", Short = kv.Value < need });
                b.Add(c);
            }
            Full(b, room);
            About(b, v);
            f.Big(food != null ? $"Give {need} {Loc.Of(food.m_shared.m_name).ToLowerInvariant()}" : $"Bring {need} of one food", () => v.HireWithFoodFromPanel(p), room && food != null);
        }

        private void Quest(Parts b, Parts f, Villager v, Player p, Errands.Errand e)
        {
            Sprite icon = UiKit.ItemIcon(e.Slay ? Errands.TrophyOf(e.Target) : e.Target);
            Errands.ForPanel(v, p, out string label, out int so, out bool can);
            bool done = Errands.Done(v, p);
            b.Head(icon, "After a quest", done ? "Done" : VillagerPanel.Sure(Errands.Describe(e)));
            if (!done) b.More("Lowers their price");
            var c = new Cost { Label = e.Slay ? "Kill" : "Bring" };
            c.Needs.Add(new Need { Icon = icon, Name = e.Slay ? VillagerPanel.Sure(Errands.CreatureName(e.Target, e.Amount)) : Errands.ItemName(e.Target), Count = $"{(done ? e.Amount : so)} / {e.Amount}", Short = !done && so < e.Amount });
            b.Add(c);
            b.Fact("Now", Errands.Price(v, false).ToString());
            b.Fact("After", Errands.Price(v, true).ToString(), KitLook.Good);
            if (done) f.Big("Hire", () => m_pick = "coins");
            else f.Big(label, () => Errands.TakeOn(v, p), can);
        }

        private static void About(Parts b, Villager v)
        {
            string join = Petition.WouldJoinIf(v);
            if (join.Length > 0) b.Text(join, true);
            if (Traits.Of(v).Length == 0) return;
            b.Line();
            b.Cap("Traits");
            foreach (Traits.T t in Traits.Of(v)) b.Row(VillagerIcons.Find("Thistle|Dandelion"), Traits.Name(t), "", "", false, null).About = VillagerPanel.Sure(Traits.Describe(t));
        }
    }
}
