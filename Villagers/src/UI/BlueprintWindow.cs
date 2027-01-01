using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Blueprints, as a tab of every building sign and as the window of a building site's board: the files on this PC by kind
    /// of building, then how the one going up is getting on, what it still takes and who builds it.
    /// </summary>
    internal sealed class BlueprintPages
    {
        private const string Site = ".site", Material = ".material", Crew = ".crew";
        private const int MostRows = 80;

        private string m_pick;
        private int m_kind = -1;      // the kind whose files are listed
        private bool m_others, m_changeKind;
        private bool? m_level;

        private static Player Me => Player.m_localPlayer;
        private static void Say(string s) => Me?.Message(MessageHud.MessageType.Center, s);
        private static Sprite PlanIcon => VillagerIcons.Find("piece:wood_wall_roof|piece:woodwall|Wood");

        /// <param name="role">The sign's kind, or -1 for a board, which takes any.</param>
        /// <param name="away">Closes the window, then does this.</param>
        public void Fill(Page page, BuildSite site, int role, Func<string, bool> finds, bool finding, Action clearFind, Action<Action> away)
        {
            page.Id += "|" + site.Now + m_changeKind;
            bool up = site.Now == BuildSite.State.Building || site.Now == BuildSite.State.Paused || site.Now == BuildSite.State.TakingDown;
            if (up) Going(page, site);
            else Files(page, site, role, finds, finding, clearFind, away);
            page.PickId = m_pick ?? "";
        }

        // ---------- the files ----------

        private void Files(Page page, BuildSite site, int role, Func<string, bool> finds, bool finding, Action clearFind, Action<Action> away)
        {
            List<PlanFile> all = PlanFiles.All;
            if (m_kind < 0) m_kind = role >= 0 ? role : all.Count > 0 ? all.GroupBy(f => f.Type).OrderByDescending(g => g.Count()).First().Key : 0;
            if (all.Count > 8) page.Find = "Find a blueprint";
            Parts l = page.Left;
            bool done = site.Now == BuildSite.State.Done;
            if (done) { l.Cap("Built"); l.Row(PlanFiles.KindIcon(site.Kind), site.PlanName, "", "Finished", m_pick == Site, () => m_pick = Site); }

            if (finding)
            {
                l.Cap("Found");
                List<PlanFile> hits = all.Where(f => finds(f.Name) || finds(f.Creator)).ToList();
                foreach (PlanFile f in hits.Take(MostRows)) FileRow(l, f, PlanFiles.KindName(f.Type));
                if (hits.Count == 0) l.Text("No match", true);
                if (hits.Count > MostRows) l.Text($"And {hits.Count - MostRows:N0} more", true);
            }
            else
            {
                var kinds = Enumerable.Range(0, PlanTypes.Names.Length).ToList();
                if (role >= 0) { kinds.Remove(role); kinds.Insert(0, role); if (!m_others) { kinds = new List<int> { role }; m_kind = role; } }
                l.Cap("Blueprints");
                foreach (int k in kinds)
                {
                    int kind = k;
                    List<PlanFile> of = all.Where(f => f.Type == kind).ToList();
                    Row r = l.Row(PlanFiles.KindIcon(kind), PlanFiles.KindName(kind), "", of.Count > 0 ? of.Count.ToString("N0") : "None", false, () => m_kind = kind);
                    r.Grey = of.Count == 0;
                    if (m_kind != kind) continue;
                    foreach (PlanFile f in of.Take(MostRows)) FileRow(l, f, "");
                    if (of.Count == 0) l.Text(PlanFiles.Busy.Length > 0 ? PlanFiles.Busy : $"No {PlanFiles.KindName(kind)} blueprints yet", true);
                    if (of.Count > MostRows) l.Text($"And {of.Count - MostRows:N0} more: use the search", true);
                    l.Space(4f);
                }
                if (role >= 0) page.LeftFoot.Small(m_others ? $"Only {PlanFiles.KindName(role)}\nOnly this sign's kind" : "Other kinds\nAlso blueprints of other kinds", () => m_others = !m_others);
            }
            page.LeftFoot.Small("Look again\nRead the folders again", () => PlanFiles.Look(), PlanFiles.Busy.Length == 0);

            Parts b = page.Body, foot = page.Foot;
            if (done && m_pick == Site) { SiteBody(b, site); DoneFoot(foot, site); return; }
            PlanFile at = all.Find(f => f.Id == m_pick && (finding || f.Type == m_kind || m_changeKind)) ?? (done ? null : all.Find(f => f.Type == m_kind));
            if (at == null)
            {
                if (done) { m_pick = Site; SiteBody(b, site); DoneFoot(foot, site); return; }
                m_pick = null;
                Empty(b, all.Count, role);
                return;
            }
            m_pick = at.Id;
            if (m_changeKind) { KindBody(b, foot, at); return; }
            FileBody(b, foot, at, site, clearFind, away);
        }

        private void FileRow(Parts l, PlanFile f, string right) => l.Row(PlanIcon, f.Name, "", right.Length > 0 ? right : f.Total.ToString("N0"), m_pick == f.Id, () => { m_pick = f.Id; m_changeKind = false; });

        private static void Empty(Parts b, int files, int role)
        {
            if (PlanFiles.Busy.Length > 0) { b.Head(PlanIcon, "Blueprints", PlanFiles.Busy); return; }
            if (files > 0)
            {
                b.Head(PlanIcon, "None of this kind", "");
                b.Text(role >= 0 ? "Pick one under Other kinds. You can change a blueprint's kind there" : "Pick another kind");
                return;
            }
            b.Head(PlanIcon, "No blueprints yet", "");
            b.Text("Put .blueprint files in the Blueprints folder of your mod profile, or in");
            b.Text(PlanFiles.OwnFolder, true);
            b.More("Files from PlanBuild and Infinity Hammer work. So do the folders PlanBuild is set to.");
        }

        /// <summary>A file's bill and what's left out, worked out when it's picked.</summary>
        private sealed class Sum { public readonly Dictionary<string, int> Bill = new Dictionary<string, int>(), Out = new Dictionary<string, int>(); public readonly HashSet<string> Unknown = new HashSet<string>(); public int Locked; }

        private string m_sumOf;
        private float m_sumAt;
        private Sum m_sum;

        private Sum SumOf(PlanFile f)
        {
            if (m_sumOf == f.Id && Time.time < m_sumAt) return m_sum;
            m_sumOf = f.Id;
            m_sumAt = Time.time + 5f;
            m_sum = new Sum();
            foreach (KeyValuePair<string, int> kv in f.Pieces)
            {
                PlanParts.Info i = PlanParts.Of(kv.Key);
                if (i.Why.Length > 0) { m_sum.Out.TryGetValue(i.Why, out int n); m_sum.Out[i.Why] = n + kv.Value; continue; }
                if (!PlanParts.Knows(Me, i))
                {
                    m_sum.Locked += kv.Value;
                    if (VillagerConfig.BlueprintUnlocks.Value == PlanParts.Unlocks.Hammer) m_sum.Unknown.Add(i.Name);
                    else foreach (KeyValuePair<string, int> n in i.Cost.Needs) if (Me.m_knownMaterial == null || !Me.m_knownMaterial.Contains(n.Key)) m_sum.Unknown.Add(Loc.Of(n.Key));
                }
                if (!VillagerConfig.BlueprintsCost.Value) continue;
                foreach (KeyValuePair<string, int> n in i.Cost.Needs) { m_sum.Bill.TryGetValue(n.Key, out int had); m_sum.Bill[n.Key] = had + n.Value * kv.Value; Remember(i, n.Key); }
            }
            return m_sum;
        }

        private static readonly Dictionary<string, string> s_prefab = new Dictionary<string, string>();
        private static void Remember(PlanParts.Info i, string shared) { if (i.ItemPrefab.TryGetValue(shared, out string p)) s_prefab[shared] = p; }

        private static void CostPart(Parts b, string label, Dictionary<string, int> bill, Dictionary<string, int> have)
        {
            var c = new Cost { Label = label };
            foreach (KeyValuePair<string, int> kv in bill.OrderByDescending(x => x.Value))
            {
                have.TryGetValue(kv.Key, out int h);
                c.Needs.Add(new Need { Icon = s_prefab.TryGetValue(kv.Key, out string p) ? UiKit.ItemIcon(p) : null, Name = $"{Loc.Of(kv.Key)}\n{h:N0} of {kv.Value:N0} in the chests", Count = kv.Value.ToString("N0"), Short = h < kv.Value });
            }
            if (c.Needs.Count > 0) b.Add(c);
        }

        private static string List(IEnumerable<string> names, int most)
        {
            List<string> l = names.OrderBy(x => x).ToList();
            return string.Join(", ", l.Take(most)) + (l.Count > most ? $" and {l.Count - most} more" : "");
        }

        private void FileBody(Parts b, Parts foot, PlanFile f, BuildSite site, Action clearFind, Action<Action> away)
        {
            Sum s = SumOf(f);
            b.Head(PlanFiles.KindIcon(f.Type), f.Name, PlanFiles.KindName(f.Type));
            b.Fact("Pieces", f.Total.ToString("N0"), f.Total > PlanText.Most ? KitLook.Bad : (Color?)null);
            b.Fact("Size", $"{f.Width + 2f:0} by {f.Depth + 2f:0} m, {f.Height + 1f:0} m high");
            if (f.Creator.Length > 0) b.Fact("By", f.Creator);
            if (f.Shipped) b.More("Comes with Villagers. To change it, keep your own copy under the same file name in " + PlanFiles.OwnFolder);
            int left = s.Out.Values.Sum();
            if (left > 0) { b.Fact("Left out", $"{left:N0} pieces", KitLook.Needs); b.More("Left out: " + string.Join(", ", s.Out.OrderByDescending(x => x.Value).Select(x => $"{x.Value:N0} {x.Key}"))); }
            if (s.Locked > 0) b.Text(UiKit.Col(KitLook.HexNeeds, $"{s.Locked:N0} pieces wait until you know {List(s.Unknown, 4)}"));
            if (VillagerConfig.BlueprintsCost.Value) CostPart(b, "Takes", s.Bill, site.InChests());
            bool level = m_level ?? (VillagerConfig.BlueprintsLevelGround.Value && f.Type != (int)RoleSign.Role.Dock);
            b.Check("Level the ground", "", level, () => m_level = !level).About = "Flat at the height you place it. Trees and bushes under it go either way";
            b.More("Anything over what the chests hold is waited for. The Stock tab's minimums stay.");

            bool ok = f.Total <= PlanText.Most && left < f.Total;
            if (!site.CanEdit) foot.Big("Warded", () => Say("Warded"), false);
            else foot.Big("Place\nPut it where you want it", () => { clearFind(); away(() => PlanPlacer.Start(site, f, level)); }, ok);
            foot.Small("Kind\nChange what kind of building it is", () => m_changeKind = true);
        }

        private void KindBody(Parts b, Parts foot, PlanFile f)
        {
            b.Head(PlanFiles.KindIcon(f.Type), f.Name, "What kind of building is it?");
            for (int i = 0; i < PlanTypes.Names.Length; i++)
            {
                int k = i;
                b.Row(PlanFiles.KindIcon(k), PlanFiles.KindName(k), "", "", f.Type == k, () => { PlanFiles.Choose(f, k); m_kind = k; m_changeKind = false; m_others = true; }).Across = 2;
            }
            foot.Small("Back", () => m_changeKind = false);
        }

        // ---------- the one going up ----------

        private bool Line(Page page, string id, Sprite icon, string name, string right, Color? c = null)
        {
            page.Left.Row(icon, name, "", right, m_pick == id, () => m_pick = id).RightColor = c;
            return m_pick == id;
        }

        private void Going(Page page, BuildSite site)
        {
            if (m_pick != Site && m_pick != Material && m_pick != Crew) m_pick = Site;
            string lacks = site.Lacks();
            List<Villager> crew = site.Crew.ToList();
            page.Left.Cap(site.PlanName);
            Line(page, Site, PlanFiles.KindIcon(site.Kind), "Progress", $"{Mathf.FloorToInt(site.Done01 * 100f)}%");
            if (VillagerConfig.BlueprintsCost.Value) Line(page, Material, VillagerIcons.Find("Wood"), "Material", lacks.Length > 0 ? "Out of " + lacks : "", KitLook.Needs);
            Line(page, Crew, VillagerIcons.Find("Hammer"), "Crew", crew.Count > 0 ? crew.Count.ToString() : site.FreeHands ? "Free hands" : "Nobody", crew.Count == 0 && !site.FreeHands ? KitLook.Needs : (Color?)null);
            Parts b = page.Body, f = page.Foot;
            if (m_pick == Crew) CrewBody(b, site);
            else if (m_pick == Material && VillagerConfig.BlueprintsCost.Value) MaterialBody(b, site);
            else SiteBody(b, site);
            if (site.Now == BuildSite.State.TakingDown) return;
            void Edit(Action a) { if (site.CanEdit) a(); else Say("Warded"); }
            bool paused = site.Now == BuildSite.State.Paused;
            f.Big(paused ? "Go on" : "Pause", () => Edit(() => site.Pause(!paused)));
            f.Small("Stop\nForget the blueprint. What stands, stays", () => Edit(site.Stop), true, "Stop building?");
            f.Small("Take down\nDown again, material back in the chests", () => Edit(site.TakeDown), true, "Take it all down?");
        }

        private void DoneFoot(Parts f, BuildSite site)
        {
            f.Small("Clear\nForget the blueprint. The building stays", () => { if (site.CanEdit) { site.Stop(); m_pick = null; } else Say("Warded"); }, true, "Forget it?");
            f.Small("Take down\nDown again, material back in the chests", () => { if (site.CanEdit) site.TakeDown(); else Say("Warded"); }, true, "Take it all down?");
        }

        private void SiteBody(Parts b, BuildSite site)
        {
            BuildSite.Count c = site.Counted;
            b.Head(PlanFiles.KindIcon(site.Kind), site.PlanName, BuildBoard.Says(site));
            b.Meter("Built", site.Progress, site.Done01, UiKit.Orange);
            if (c.Out > 0) b.Fact("Left out", $"{c.Out:N0} pieces");
            if (c.Locked > 0) b.Fact("Not known yet", $"{c.Locked:N0} pieces", KitLook.Needs);
            if (c.Locked > 0) b.More("Those go up once you, or someone else who opens this window, know what they're made of.");
            if (site.Now == BuildSite.State.Done || site.Now == BuildSite.State.TakingDown) return;
            bool help = site.FreeHands, shown = PlanPlacer.Shown == site;
            b.Check("Free hands help", "", help, () => { if (site.CanEdit) site.SetFreeHands(!help); else Say("Warded"); }).About = "Whoever has nothing to do lends a hand";
            b.Check("Show what's missing", "", shown, () => PlanPlacer.Show(shown ? null : site)).About = "Only you see it";
        }

        private static void MaterialBody(Parts b, BuildSite site)
        {
            b.Head(VillagerIcons.Find("Wood"), "Material", site.Stone != null ? "From the settlement's chests" : $"From chests within {BuildSite.BoardChests:0} m");
            foreach (PlanParts.Info i in site.Parts.Select(p => p.Prefab).Distinct().Select(PlanParts.Of)) foreach (KeyValuePair<string, int> n in i.Cost.Needs) Remember(i, n.Key);
            CostPart(b, "Still takes", site.StillTakes(), site.InChests());
            string lacks = site.Lacks();
            if (lacks.Length > 0) b.Text(UiKit.Col(KitLook.HexNeeds, $"Put {lacks} in the chests to go on"));
        }

        private static void CrewBody(Parts b, BuildSite site)
        {
            b.Head(VillagerIcons.Find("Hammer"), "Crew", "They leave their own work for it");
            List<Villager> hands = BuildWork.Hands(site, Me);
            if (hands.Count == 0) { b.Text(site.Stone != null ? "Nobody lives here yet" : "Nobody near. Bring companions, or put the board by a settlement"); return; }
            long id = site.Id;
            foreach (Villager x in hands)
            {
                Villager v = x;
                bool on = BuildWork.SiteOf(v) == id, mine = v.IsMine(Me), guard = !BuildWork.Companion(v) && v.MainJob == Villager.JobType.Guard;
                string what = BuildWork.Companion(v) ? "Companion" : Villager.JobName(v.MainJob);
                Check c = b.Check(v.VName, mine ? guard ? "Stays on guard" : what : $"{v.OwnerName}'s", on, () =>
                {
                    if (!mine) Say($"{v.VName} works for {v.OwnerName}");
                    else if (guard && !on) Say($"{v.VName} stays on guard");
                    else BuildWork.Send(v, on ? 0L : id);
                });
                c.Grey = !mine || (guard && !on);
            }
            b.More("They still eat, sleep and fight first. A companion you send follows you again when it's finished, or when you call.");
        }
    }

    /// <summary>The window of a building site's board.</summary>
    internal class BlueprintWindow : KitWindow<BlueprintWindow>
    {
        private BuildSite m_site;
        private Vector3 m_from;
        private readonly BlueprintPages m_pages = new BlueprintPages();

        public static bool Open(BuildSite site)
        {
            if (site == null || !site.IsValid || Player.m_localPlayer == null) return false;
            site.Learn(Player.m_localPlayer);
            return Open("VLG_Blueprints", "list of blueprints", false, w => { w.m_site = site; w.m_from = Player.m_localPlayer.transform.position; }) != null;
        }

        protected override bool StillWanted(Player p) => m_site && m_site.IsValid && (Vector3.Distance(p.transform.position, m_site.transform.position) < 12f || Vector3.Distance(p.transform.position, m_from) < 8f);

        protected override void Describe(Page page)
        {
            page.Icon = VillagerIcons.Find("Hammer");
            page.Title = m_site.Has ? m_site.PlanName : "Building site";
            SettlementBanner stone = m_site.Stone;
            page.Sub = BuildBoard.Says(m_site);
            m_pages.Fill(page, m_site, -1, Finds, Find.Length > 0, ClearFind, then => { Close(); then(); });
        }
    }
}
