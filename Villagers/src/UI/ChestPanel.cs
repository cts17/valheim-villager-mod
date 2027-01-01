using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A settlement chest's own panel, beside the chest while you have it open (VillagerSide puts it there): who the chest is
    /// for, then what workers put in it. The inventory has the keys and closes it.
    /// </summary>
    internal class ChestPanel : KitWindow<ChestPanel>
    {
        internal const string Key = "VLG_Chest";
        private const string Add = "add";

        private Container m_c;
        private string m_pick = "who";

        internal static Container Of => Shown != null ? Shown.m_c : null;
        internal static RectTransform Rect => Shown != null ? (RectTransform)Shown.transform : null;

        internal static ChestPanel OpenBeside(Container c, RectTransform inventory)
        {
            ChestPanel w = Open(Key, "chest's panel", false, x => x.m_c = c);
            if (w == null) return null;
            w.transform.SetParent(inventory, false);
            PanelMover.Attach(w.gameObject, Key, false);
            return w;
        }

        protected override bool TakesKeys => false;
        protected override bool ClosesWithInventory => false;
        protected override bool StillWanted(Player p) => m_c != null && ChestLabels.CanLabel(m_c);

        protected override void Describe(Page page)
        {
            Player p = Player.m_localPlayer;
            Container c = m_c;
            Piece piece = c.GetComponent<Piece>();
            RoleSign sign = RoleSign.Owning(c.transform.position);
            bool theirs = ChestLabels.KeptByOther(c, p);
            page.Icon = piece != null ? piece.m_icon : VillagerIcons.Find("piece:piece_chest_wood");
            page.Title = "Chest";
            page.Sub = sign != null ? sign.BuildingName.Length > 0 ? sign.BuildingName : RoleSign.RoleName(sign.CurrentRole) : "";
            List<string> labels = ChestLabels.Labels(c);
            ChestLabels.Who who = ChestLabels.WhoFor(c);
            if (m_pick != "who" && m_pick != Add && !labels.Contains(m_pick)) m_pick = "who";
            page.PickId = m_pick;

            page.Left.Cap("For");
            void W(ChestLabels.Who w, string icon, string name, bool ok, string about)
            {
                Row r = page.Left.Row(VillagerIcons.Find(icon), name, "", "", who == w, () => { m_pick = "who"; if (ok && !theirs) ChestLabels.SetWho(c, p, w); });
                r.Grey = !ok || theirs;
                r.Hover = name + "\n" + about;
                if (who == w && m_pick == "who") r.About = about;
            }
            W(ChestLabels.Who.Everyone, VillagerIcons.TabVillagers, "Everyone", true, "Filled first with what you choose");
            W(ChestLabels.Who.Me, "ui:mapicon_player_32|HelmetLeather", "Me", true, "Villagers stay out");
            W(ChestLabels.Who.Guest, VillagerIcons.Bed, "Guest", ChestLabels.MayHaveGuest(c), "For a Tavern guest");
            W(ChestLabels.Who.DropOff, "piece:piece_chest|piece:piece_chest_wood", "Drop-off", ChestLabels.MayDropOff(c), "Empty your pack here. Idle villagers put it away");

            bool all = who == ChestLabels.Who.Everyone;
            if (all)
            {
                page.Left.Cap("Contents");
                foreach (string x in labels) { string l = x; page.Left.Row(UiKit.ItemIcon(l), UiKit.ItemName(l), "", "", m_pick == l, () => m_pick = l); }
                if (labels.Count == 0) page.Left.Row(page.Icon, "Anything", "", "", false, () => m_pick = Add);
                page.Left.Row(VillagerIcons.Find("Hammer"), labels.Count == 0 ? "Choose" : "Add another", "", $"{labels.Count}/{ChestLabels.Max}", m_pick == Add, () => m_pick = Add);
            }
            else m_pick = "who";

            Parts b = page.Body, f = page.Foot;
            if (m_pick == Add) AddBody(b, c, p, labels);
            else if (m_pick != "who")
            {
                string l = m_pick;
                b.Head(UiKit.ItemIcon(l), UiKit.ItemName(l), "Allowed");
                b.More("Goes here first. Nothing else goes in");
                f.Big("Remove", () => { ChestLabels.SetLabel(c, p, l, false); m_pick = Add; });
            }
            else if (who == ChestLabels.Who.DropOff)
            {
                b.Head(VillagerIcons.Find("piece:piece_chest|piece:piece_chest_wood"), "Drop-off", "Sorted for you");
                b.More("Things go to the chests chosen for them first, then to ones that hold some already. Close this chest so they can start");
                List<string> stuck = DropOff.Stuck(c);
                if (stuck.Count > 0) b.Cap("No room for");
                foreach (string x in stuck) b.Cell(UiKit.ItemIcon(x), "", false, null).Hover = UiKit.ItemName(x);
            }
            else
            {
                b.Head(VillagerIcons.Find(who == ChestLabels.Who.Everyone ? VillagerIcons.TabVillagers : who == ChestLabels.Who.Me ? "ui:mapicon_player_32|HelmetLeather" : VillagerIcons.Bed),
                    who == ChestLabels.Who.Everyone ? "Everyone" : who == ChestLabels.Who.Me ? theirs ? "Another player" : "Me" : "Guest",
                    who == ChestLabels.Who.Everyone ? "For workers" : who == ChestLabels.Who.Me ? "Off limits" : "For its sleeper");
            }
            if (m_pick == Add && labels.Count > 0) f.Small("Clear", () => ChestLabels.ClearLabels(c, p));
            f.Small("Crafting", () => VillagerSide.CraftBeside(c));
        }

        private void AddBody(Parts b, Container c, Player p, List<string> labels)
        {
            b.Head(VillagerIcons.Find("piece:piece_chest_wood"), "Contents", $"Up to {ChestLabels.Max}");
            SettlementBanner stone = SettlementBanner.FindCovering(c.transform.position);
            Dictionary<string, int> stock = stone != null ? Settlement.For(stone.transform.position, stone.Range).Stock() : new Dictionary<string, int>();
            List<string> inside = c.GetInventory().GetAllItems().Select(ItemUtil.PrefabName).Distinct().ToList();
            void Cells(string cap, IEnumerable<string> items)
            {
                List<string> l = items.ToList();
                if (l.Count == 0) return;
                b.Cap(cap);
                foreach (string x in l)
                {
                    string item = x;
                    bool on = labels.Contains(item);
                    stock.TryGetValue(item, out int n);
                    Cell cell = b.Cell(UiKit.ItemIcon(item), n > 0 ? n.ToString() : "", on, () =>
                    {
                        if (!ChestLabels.SetLabel(c, p, item, !on)) p.Message(MessageHud.MessageType.Center, $"{ChestLabels.Max} at most");
                    });
                    cell.Hover = UiKit.ItemName(item);
                }
            }
            Cells("Chosen", labels.Where(l => !inside.Contains(l)));
            Cells("In this chest", inside);
            Cells("In stock", stock.Where(kv => kv.Value > 0 && !inside.Contains(kv.Key) && !labels.Contains(kv.Key)).OrderByDescending(kv => kv.Value).Select(kv => kv.Key));
            b.More("Anything goes in");
        }
    }
}
