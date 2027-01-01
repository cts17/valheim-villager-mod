using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Tree tab, there while SettlementTree is on: what this settlement unlocked, what it can unlock now, and the points
    /// it has for it. The web is TreeWeb; what anything costs or needs is TreeRules.
    /// </summary>
    internal partial class SettlementPanel
    {
        private readonly TreeWeb m_web = new TreeWeb();

        /// <summary>On its tree, with this choice picked: where a refusal leads.</summary>
        public static void OpenTree(SettlementBanner b, string id)
        {
            if (!Tree.On || !Open(b) || Shown == null) return;
            Shown.ToTree(id);
        }

        private void ToTree(string id)
        {
            m_web.Centre(id);
            GoTo(Tab.Tree, "all", id);
        }

        private void TreeTab(Page page)
        {
            TreeRules.Kept k = Tree.Kept(m_banner);
            int tier = Tiers.Stored(m_banner), left = Tree.Left(m_banner);
            TreeChoice c = Pick != null ? TreeRules.Find(Pick) : null;
            if (c == null) Pick = null;
            m_web.Look(new HashSet<string>(k.Owned), tier, left, Pick);
            m_web.OnPick = id => Pick = id;
            const float h = 496f; // as tall as the column, so that gets no bar
            page.Mid.Own("web", h, (t, w) => m_web.Build(t, w, h));
            if (c == null) TreePane(page.Body, k, tier, left);
            else ChoicePane(page.Body, page.Foot, c, k, tier, left);
        }

        private static string Points(int n) => $"{n} point{(n == 1 ? "" : "s")}";

        private void TreePane(Parts b, TreeRules.Kept k, int tier, int left)
        {
            b.Head(VillagerIcons.Piece(SettlementBanner.PrefabName), "Tech tree", left > 0 ? $"{Points(left)} to spend" : "No points to spend");
            b.Fact("Unlocked", $"{k.Owned.Count}/{TreeChoices.All.Count}");
            b.Fact("Points spent", TreeRules.Cost(k.Owned).ToString());
            int at = Tree.NextPointAt(m_banner);
            if (at > 0) b.Fact("Next point at renown", $"{Renown.Of(m_banner)}/{at}");
            if (tier < Tiers.Top) b.Fact($"At {Tiers.Name(tier + 1)}", $"+{TreeRules.OnArrival(tier + 1)}");
            b.Cap("Legend");
            TreeWeb.Legend(b);
            b.Text("Click one to see what it does");
            b.More("Each settlement has its own tree. Points come with each tier, along with a few as its renown grows. Anyone who may raise the tier can spend them.\nWheel: zoom. Drag: move");
        }

        private void ChoicePane(Parts b, Parts f, TreeChoice c, TreeRules.Kept k, int tier, int left)
        {
            b.Head(TreeWeb.IconOf(c), c.Name, $"{TreeWeb.KindName(c)}, {(c.Price == 0 ? "free" : TreeWeb.Price(c))}");
            b.Text(c.Text);
            if (c.Id != TreeRules.House)
            {
                b.Cap("Needs");
                b.Done(Tiers.Name(c.Tier), c.Tier <= tier);
                foreach (string id in c.All) b.Done(TreeRules.Find(id).Name, k.Has(id));
                if (c.OneOf.Length > 0)
                {
                    b.Cap(c.All.Length > 0 ? "And one of" : "One of");
                    foreach (string id in c.OneOf) b.Add(new Done { Text = TreeRules.Find(id).Name, Ok = k.Has(id), Maybe = true });
                }
            }
            List<TreeChoice> to = TreeChoices.All.Where(x => x.All.Contains(c.Id) || x.OneOf.Contains(c.Id)).ToList();
            if (to.Count > 0) b.Cap("Leads to");
            foreach (TreeChoice x in to)
            {
                string id = x.Id;
                b.Row(TreeWeb.IconOf(x), x.Name, "", "", false, () => Pick = id).Across = 2;
            }

            bool may = Tiers.CanRaise(Me, m_banner);
            if (k.Has(c.Id))
            {
                if (!Tree.IsFresh(m_banner, c.Id, out string held)) return;
                f.Big("Undo\nTake it back", () => Tree.Ask(Me, m_banner, c.Id, true), may && held.Length == 0);
                f.Note(!may ? "Builder or employers only" : held.Length > 0 ? held : "Until morning");
                return;
            }
            TreeRules.No why = Tree.WhyNot(m_banner, c.Id);
            f.Big("Unlock", () => Tree.Ask(Me, m_banner, c.Id, false), may && why == TreeRules.No.Nothing);
            f.Note(why == TreeRules.No.Tier ? Tiers.OpensAt(c.Tier) : why == TreeRules.No.Needs ? "Needs " + Missing(c, k)
                : why == TreeRules.No.Points ? $"{Points(c.Price - left)} short" : !may ? "Builder or employers only" : $"{left - c.Price} of {Points(left)} left after");
        }

        /// <summary>"the Farm", "the Tavern or the Market": what it still needs.</summary>
        private static string Missing(TreeChoice c, TreeRules.Kept k)
        {
            string Of(string id) { TreeChoice x = TreeRules.Find(id); return x.Kind == TreeKind.Feature ? x.Name : x.Kind == TreeKind.Job ? "a " + x.Name : "the " + x.Name; }
            string first = Array.Find(c.All, id => !k.Has(id));
            if (first != null) return Of(first);
            return c.OneOf.Length < 3 ? string.Join(" or ", c.OneOf.Select(Of).ToArray()) : "one of these";
        }
    }
}
