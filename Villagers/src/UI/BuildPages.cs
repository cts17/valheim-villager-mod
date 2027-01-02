using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Build tab of a building sign. First some buildings of the sign's kind to choose from, each with its picture, its size
    /// and what it takes. Then how the chosen one is getting on, what it still takes, who builds it.
    /// </summary>
    internal sealed class BuildPages
    {
        private const string Site = ".site", Material = ".material", Crew = ".crew";

        private string m_pick;
        private bool m_level = true;
        private int m_size = -1, m_hand, m_turn;
        private readonly int m_seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);

        private static Player Me => Player.m_localPlayer;
        private static void Say(string s) => Me?.Message(MessageHud.MessageType.Center, s);
        private static Sprite Icon(int kind) => VillagerIcons.Building((RoleSign.Role)Mathf.Clamp(kind, 0, RoleSign.RoleTotal - 1));

        /// <param name="away">Closes the window, then does this.</param>
        public void Fill(Page page, BuildSite site, RoleSign.Role role, Action<Action> away)
        {
            page.Id += "|" + site.Now;
            bool up = site.Now == BuildSite.State.Building || site.Now == BuildSite.State.Paused || site.Now == BuildSite.State.TakingDown;
            if (up) Going(page, site);
            else if (site.Now == BuildSite.State.Done) Finished(page, site);
            else Choose(page, site, role, away);
            page.PickId = m_pick ?? "";
        }

        // ---------- choosing ----------

        private void Choose(Page page, BuildSite site, RoleSign.Role role, Action<Action> away)
        {
            string kind = RoleSign.RoleName(role);
            Parts l = page.Left, b = page.Body, foot = page.Foot;
            if (!Designs.Any((int)role))
            {
                b.Head(VillagerIcons.Building(role), kind, "Not ready yet");
                b.Text("There are no designs for this kind of building yet. Only a House can be built for you so far");
                return;
            }
            if (!PlanParts.Ready) return;
            List<Design> all = Designs.Of((int)role), known = all.Where(d => SumOf(d).Unknown.Count == 0).ToList();
            if (known.Count == 0)
            {
                // the one they're nearest to
                Design near = all.OrderBy(d => SumOf(d).Unknown.Count).ThenBy(d => d.Parts.Count).First();
                b.Head(VillagerIcons.Building(role), kind, "Nothing to choose yet");
                b.Text($"For the first one you still have to find {List(SumOf(near).Unknown, 6)}");
                return;
            }
            void Size(string name, int size) => l.Choice(name, 2, m_size == size, () => { m_size = size; m_hand = 0; m_pick = null; PlanPicture.Forget(); });
            l.Cap("Size");
            Size("Any", -1);
            for (int i = 0; i < Designs.Sizes.Length; i++) Size(Designs.Sizes[i], i);
            l.Cap("Choose one");
            List<Design> some = known.Where(d => m_size < 0 || d.Size == m_size).ToList(), hand = Designs.Hand(some, m_seed, m_hand);
            if (hand.Count == 0) l.Text("None of this size yet", true);
            Design at = hand.Find(d => d.Id == m_pick) ?? hand.FirstOrDefault();
            if (at != null && m_pick != at.Id) { m_pick = at.Id; m_turn = 0; }
            if (at != null) PlanPicture.Of(at, m_turn, true);
            foreach (Design x in hand)
            {
                Design d = x;
                l.Row(PlanPicture.Of(d, 0, false) ?? VillagerIcons.Building(role), d.Name, d.Look, "", d == at, () => { m_pick = d.Id; m_turn = 0; });
            }
            if (some.Count > Designs.Shown) page.LeftFoot.Small($"Show others\n{some.Count} to choose from", () => { m_hand++; m_pick = null; PlanPicture.Forget(); });
            else if (hand.Count > 0) page.LeftFoot.Text(some.Count == 1 ? "The only one so far" : $"All {some.Count} so far", true);
            // what would open more of this size
            List<Design> rest = all.Where(d => (m_size < 0 || d.Size == m_size) && SumOf(d).Unknown.Count > 0).ToList();
            if (rest.Count > 0)
            {
                Design next = rest.OrderBy(d => SumOf(d).Unknown.Count).ThenBy(d => d.Parts.Count).First();
                page.LeftFoot.Text($"{rest.Count} more to find. Next: {List(SumOf(next).Unknown, 3)}", true);
            }
            if (at != null) DesignBody(b, foot, at, site, all.Count - known.Count, away);
        }

        /// <summary>What a building takes, and what this player can't make yet. Worked out now and then.</summary>
        private sealed class Sum
        {
            public readonly Dictionary<string, int> Bill = new Dictionary<string, int>(), Out = new Dictionary<string, int>();
            public readonly HashSet<string> Unknown = new HashSet<string>();
            public float Until;
        }

        private readonly Dictionary<string, Sum> m_sums = new Dictionary<string, Sum>();

        private Sum SumOf(Design d)
        {
            if (m_sums.TryGetValue(d.Id, out Sum s) && Time.time < s.Until) return s;
            s = m_sums[d.Id] = new Sum { Until = Time.time + 10f };
            foreach (KeyValuePair<string, int> kv in d.Pieces)
            {
                PlanParts.Info i = PlanParts.Of(kv.Key);
                if (i.Why.Length > 0) { s.Out[kv.Key + ", " + i.Why] = kv.Value; continue; }
                if (!PlanParts.Knows(Me, i))
                {
                    if (VillagerConfig.BuildForMeUnlocks.Value == PlanParts.Unlocks.Hammer) s.Unknown.Add(i.Name);
                    else foreach (KeyValuePair<string, int> n in i.Cost.Needs) if (Me.m_knownMaterial == null || !Me.m_knownMaterial.Contains(n.Key)) s.Unknown.Add(Loc.Of(n.Key));
                }
                if (!VillagerConfig.BuildForMeCost.Value) continue;
                foreach (KeyValuePair<string, int> n in i.Cost.Needs) { s.Bill.TryGetValue(n.Key, out int had); s.Bill[n.Key] = had + n.Value * kv.Value; Remember(i, n.Key); }
            }
            return s;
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
            return string.Join(", ", l.Take(most)) + (l.Count > most ? $", {l.Count - most} more" : "");
        }

        private void DesignBody(Parts b, Parts foot, Design d, BuildSite site, int locked, Action<Action> away)
        {
            Sum s = SumOf(d);
            b.Head(Icon(d.Kind), d.Name, d.Look);
            b.More("Everything it takes comes out of the chests. What isn't there yet is waited for. The Stock tab's minimums stay.");
            if (locked > 0) b.More($"{locked} more to choose from once you've found what they're made of.");
            b.Own(d.Id + "|" + m_turn, PlanPicture.Tall(PictureW), (t, w) => { int turn = m_turn; return PlanPicture.Show(t, Mathf.Min(w, PictureW), () => PlanPicture.Of(d, turn, true), () => PlanPicture.Failed(d, turn), () => m_turn = (m_turn + 1) % 4); });
            b.Note("Click it to look from another side");
            b.Fact("Size", $"{d.Width + 1f:0} by {d.Depth + 1f:0} m, {d.Height + 1f:0} m high");
            if (d.Beds > 0) b.Fact("Beds", d.Beds.ToString());
            b.Fact("Pieces", d.Parts.Count.ToString("N0"));
            if (s.Out.Count > 0) { b.Fact("Left out", $"{s.Out.Values.Sum():N0} pieces", KitLook.Needs); b.More("Left out: " + string.Join("; ", s.Out.Keys)); }
            if (VillagerConfig.BuildForMeCost.Value) CostPart(b, "Takes", s.Bill, site.InChests());
            b.Check("Level the ground", "", m_level, () => m_level = !m_level).About = "Flat at the height you place it. Trees and bushes under it go either way";
            bool level = m_level;
            if (!site.CanEdit) foot.Big("Warded", () => Say("Warded"), false);
            else foot.Big("Place\nPut it where you want it", () => away(() => PlanPlacer.Start(site, d, level)));
        }

        private const float PictureW = 288f;

        // ---------- the finished one ----------

        private void Finished(Page page, BuildSite site)
        {
            m_pick = Site;
            page.Left.Cap(site.PlanName);
            Line(page, Site, Icon(site.Kind), "Finished", "");
            SiteBody(page.Body, site);
            void Edit(Action a) { if (site.CanEdit) a(); else Say("Warded"); }
            page.Foot.Small("Build another\nThis one stays. The sign goes with the new one", () => Edit(() => { site.Stop(); m_pick = null; }), true, "Leave this one?");
            page.Foot.Small("Take down\nDown again, material back in the chests", () => Edit(site.TakeDown), true, "Take it all down?");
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
            Line(page, Site, Icon(site.Kind), "Progress", $"{Mathf.FloorToInt(site.Done01 * 100f)}%");
            if (VillagerConfig.BuildForMeCost.Value) Line(page, Material, VillagerIcons.Find("Wood"), "Material", lacks.Length > 0 ? "Out of " + lacks : "", KitLook.Needs);
            if (!BuildSite.ByItself) Line(page, Crew, VillagerIcons.Find("Hammer"), "Crew", crew.Count > 0 ? crew.Count.ToString() : site.FreeHands ? "Free hands" : "Nobody", crew.Count == 0 && !site.FreeHands ? KitLook.Needs : (Color?)null);
            Parts b = page.Body, f = page.Foot;
            if (m_pick == Crew && !BuildSite.ByItself) CrewBody(b, site);
            else if (m_pick == Material && VillagerConfig.BuildForMeCost.Value) MaterialBody(b, site);
            else SiteBody(b, site);
            if (site.Now == BuildSite.State.TakingDown) return;
            void Edit(Action a) { if (site.CanEdit) a(); else Say("Warded"); }
            bool paused = site.Now == BuildSite.State.Paused;
            f.Big(paused ? "Go on" : "Pause", () => Edit(() => site.Pause(!paused)));
            f.Small("Stop\nWhat stands, stays", () => Edit(site.Stop), true, "Stop building?");
            f.Small("Take down\nDown again, material back in the chests", () => Edit(site.TakeDown), true, "Take it all down?");
        }

        private static void SiteBody(Parts b, BuildSite site)
        {
            BuildSite.Count c = site.Counted;
            b.Head(Icon(site.Kind), site.PlanName, site.Says);
            b.Meter("Built", site.Progress, site.Done01, UiKit.Orange);
            if (c.Out > 0) b.Fact("Left out", $"{c.Out:N0} pieces");
            if (c.Locked > 0) b.Fact("Not known yet", $"{c.Locked:N0} pieces", KitLook.Needs);
            if (c.Locked > 0) b.More("Those go up once you, or someone else who opens this window, know what they're made of.");
            if (site.Now == BuildSite.State.Done || site.Now == BuildSite.State.TakingDown) return;
            bool help = site.FreeHands, shown = PlanPlacer.Shown == site;
            if (!BuildSite.ByItself) b.Check("Free hands help", "", help, () => { if (site.CanEdit) site.SetFreeHands(!help); else Say("Warded"); }).About = "Whoever has nothing to do lends a hand";
            if (site.Now == BuildSite.State.Building) b.Note("Take out your hammer to help. Look at a missing piece, then press the Use key");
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
            if (hands.Count == 0) { b.Text(site.Stone != null ? "Nobody lives here yet" : "Nobody near. Bring companions, or hang the sign in a settlement"); return; }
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
}
