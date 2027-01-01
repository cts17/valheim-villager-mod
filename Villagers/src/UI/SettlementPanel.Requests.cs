using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>The Requests tab: what villagers ask of the Blacksmith, Cook and Brewer, first what waits for you, then the rest in the order it's made.</summary>
    internal partial class SettlementPanel
    {
        private static readonly RequestKind[] Kinds = { RequestKind.Gear, RequestKind.Food, RequestKind.Mead };
        private static readonly string[] KindIds = { "gear", "food", "mead" };
        private static readonly string[] KindTags = { "Blacksmith, Tanner", "Cook", "Brewer, Apothecary" };

        private List<VillagerRequest> Asked(RequestKind k) => Requests.Ranked(Center, Radius, k);
        private bool WaitsForYou(Settlement place, VillagerRequest q) =>
            Requests.NeedsApproval(place, q) && !Requests.IsApproved(q) && ChestUtil.FindChestWith(Center, Radius, q.Matches, Center) == null;

        /// <summary>Those that go no further until you approve them.</summary>
        private List<VillagerRequest> Waiting()
        {
            var l = new List<VillagerRequest>();
            if (!VillagerConfig.VillagerRequests.Value) return l;
            Settlement place = Place;
            foreach (RequestKind k in Kinds) l.AddRange(Asked(k).Where(q => WaitsForYou(place, q)));
            return l;
        }

        private void RequestsTab(Page page)
        {
            if (!VillagerConfig.VillagerRequests.Value) { page.Mid.Text("Requests are off (VillagerRequests)"); return; }
            page.Find = "Find a request";
            Settlement place = Place;
            var by = Kinds.ToDictionary(k => k, Asked);
            List<VillagerRequest> all = Kinds.SelectMany(k => by[k]).ToList(), wait = all.Where(q => WaitsForYou(place, q)).ToList(), going = all.Where(q => !wait.Contains(q)).ToList();
            Tag(page, "wait", "Waiting\nTo approve", N(wait.Count), wait.Count > 0);
            Tag(page, "going", "Active", N(going.Count));
            page.Left.Line();
            foreach (RequestKind k in Kinds) Tag(page, KindIds[(int)k], KindTags[(int)k], N(by[k].Count));

            int kind = Array.IndexOf(KindIds, Group);
            bool Fits(VillagerRequest q) => (kind < 0 || (int)q.Kind == kind) && (Finds(q.From.VName) || Finds(q.Label));
            List<VillagerRequest> first = Group == "going" ? new List<VillagerRequest>() : wait.Where(Fits).ToList(), then = going.Where(Fits).ToList();
            var shown = first.Concat(then).ToList();
            VillagerRequest at = Picked(shown, q => q.Key);
            if (kind >= 0)
            {
                Villager.JobType job = kind == 0 ? Villager.JobType.Blacksmith : kind == 1 ? Villager.JobType.Cook : Villager.JobType.Brewer;
                if (m_talker != null && m_talker.IsValid) page.Mid.Text(UiKit.Col(KitLook.HexTitle, Talk(m_talker, by[Kinds[kind]])));
                else if (!People().Any(v => v.CurrentMode == Villager.Mode.Work && (v.Holds(job) || (kind == 0 && v.Holds(Villager.JobType.Tanner)) || (kind == 2 && v.Holds(Villager.JobType.Apothecary)))))
                    page.Mid.Text(UiKit.Col(KitLook.HexNeeds, $"No {VillagerRequest.WorkerName(Kinds[kind])} here"));
            }
            if (wait.Count > 0) Hugin.Tip(Hugin.Requests);
            if (first.Count > 0) page.Mid.Cap("To approve");
            foreach (VillagerRequest q in first) RequestRow(page, q, "", q == at);
            if (then.Count > 0) page.Mid.Cap("Queue");
            var place1 = new Dictionary<RequestKind, int>();
            foreach (VillagerRequest q in then)
            {
                int n = by[q.Kind].IndexOf(q) + 1;
                RequestRow(page, q, Nth(n), q == at);
            }
            if (shown.Count == 0) page.Mid.Text(Find.Length > 0 ? "No match" : Group == "wait" ? "Nothing to approve" : "No requests", true);
            if (at != null) RequestPane(page.Body, page.Foot, place, at, by[at.Kind], wait.Contains(at));
        }

        private static string Nth(int n) => n % 100 >= 11 && n % 100 <= 13 ? n + "th" : n % 10 == 1 ? n + "st" : n % 10 == 2 ? n + "nd" : n % 10 == 3 ? n + "rd" : n + "th";

        private void RequestRow(Page page, VillagerRequest q, string right, bool on)
        {
            Row r = page.Mid.Row(VillagerIcons.Request(q), VillagerPanel.Sure(q.Label), $"{q.From.VName}, {Ago(q)}", right, on, () => Pick = q.Key);
            r.Star = Requests.IsPinned(m_banner, q);
        }

        private static string Ago(VillagerRequest q) => q.MinutesWaiting < 1f ? "Just now" : $"{q.MinutesWaiting:0} min";

        private void RequestPane(Parts b, Parts f, Settlement place, VillagerRequest q, List<VillagerRequest> kind, bool waits)
        {
            Villager from = q.From;
            string what = q.What;
            b.Head(VillagerIcons.Request(q), VillagerPanel.Sure(q.Label), $"{from.VName}, {Villager.JobName(from.DutyJob)}");
            if (q.Why.Length > 0) b.Text($"\"{VillagerPanel.Sure(q.Why)}.\"");
            string on = Requests.WhoIsOnIt(q);
            bool there = ChestUtil.FindChestWith(Center, Radius, q.Matches, Center) != null;
            b.Text(on != null ? UiKit.Col(KitLook.HexGood, $"By {on}")
                : there ? "In stock, on its way"
                : waits || what.StartsWith("upgrade:", StringComparison.Ordinal) ? ""
                : q.Kind == RequestKind.Mead ? "Brewed first" : "Waiting for materials");

            bool choose = q.Kind == RequestKind.Gear && GearChoice.Choosable(what);
            string made = choose ? GearChoice.Of(from, what) : what.StartsWith("item:", StringComparison.Ordinal) ? what.Substring(5) : "";
            Recipe recipe = made.Length > 0 ? CraftUtil.RecipeFor(made) : null;
            if (recipe != null && !there) b.Add(CostOf(recipe, place, "Cost"));
            bool mine = from.IsMine(Me);
            if (choose && mine)
            {
                b.Cap("Which one");
                b.Row(VillagerIcons.Find("Hammer"), "Best possible", "", "", made.Length == 0, () => from.m_nview.InvokeRPC(GearChoice.Rpc, what, ""));
                foreach (Recipe r in GearChoice.Options(from, what))
                {
                    string prefab = r.m_item.gameObject.name;
                    b.Row(UiKit.ItemIcon(prefab), UiKit.ItemName(prefab), "", "", prefab == made, () => from.m_nview.InvokeRPC(GearChoice.Rpc, what, prefab));
                }
            }
            if (!mine) b.Text($"{from.OwnerName}'s to approve", true);

            if (Requests.NeedsApproval(place, q))
            {
                bool ok = Requests.IsApproved(q);
                if (ok) f.Small("Undo\nUndo approval", () => Requests.Approve(q, false), mine);
                else f.Big("Approve", () => Requests.Approve(q, true), mine);
            }
            int i = kind.IndexOf(q);
            if (kind.Count > 1)
            {
                f.Small("First\nMake it first", () => Requests.Top(m_banner, q), i > 0);
                f.Small("Sooner", () => Requests.Move(m_banner, kind, i, -1), i > 0).Across = 2;
                f.Small("Later", () => Requests.Move(m_banner, kind, i, 1), i < kind.Count - 1).Across = 2;
            }
            if (Requests.IsPinned(m_banner, q)) f.Small("Auto\nAny order", () => Requests.Unpin(m_banner, q));
        }

        /// <summary>What the worker you opened this from says about their list.</summary>
        private static string Talk(Villager w, List<VillagerRequest> list)
        {
            if (list.Count == 0) return $"{w.VName}: \"Nothing asked\"";
            VillagerRequest first = list[0];
            string more = list.Count == 1 ? "" : $" (+{list.Count - 1})";
            return $"{w.VName}: \"Next: {first.Label} for {first.From.VName}{more}\"";
        }
    }
}
