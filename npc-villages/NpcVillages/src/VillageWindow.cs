using System;
using System.Collections.Generic;
using System.Linq;
using Jotunn.Managers;
using UnityEngine;
using UnityEngine.UI;

namespace NpcVillages
{
    /// <summary>
    /// What a village says when you talk to its elder or read its post: how it's doing, what it still needs, what you have of
    /// that, its errand, and what it has set aside. Drawn again whenever any of it changes.
    /// </summary>
    internal static class VillageWindow
    {
        private sealed class Line
        {
            public string Text, Button;
            public Action Do;
            public bool Head, Quiet;
        }

        private const float Width = 560f, Pad = 26f, Row = 30f, ButtonWidth = 190f;

        private static VillageMarker s_village;
        private static GameObject s_panel;
        private static string s_drawn = "";
        private static Vector3 s_from;
        private static float s_look;

        public static bool IsOpen => !ReferenceEquals(s_village, null);

        public static void Open(VillageMarker m)
        {
            if (m == null || Player.m_localPlayer == null || GUIManager.CustomGUIFront == null) return;
            if (!IsOpen) GUIManager.BlockInput(true);
            s_village = m;
            s_from = Player.m_localPlayer.transform.position;
            s_drawn = "";
            s_page = "";
            s_look = 0f;
        }

        public static void Close()
        {
            if (s_panel != null) UnityEngine.Object.Destroy(s_panel);
            s_panel = null;
            if (ReferenceEquals(s_village, null)) return;
            s_village = null;
            GUIManager.BlockInput(false);
        }

        public static void Tick()
        {
            if (ReferenceEquals(s_village, null)) return;
            Player p = Player.m_localPlayer;
            if (s_village == null || p == null || p.IsDead() || p.IsTeleporting() || s_village.Def == null || s_village.State == null
                || Vector3.Distance(p.transform.position, s_from) > 5f || InventoryGui.IsVisible()) { Close(); return; }
            if (Time.unscaledTime < s_look) return;
            s_look = Time.unscaledTime + 0.3f;
            List<Line> lines = Describe(s_village, p);
            string now = string.Join("\n", lines.Select(l => l.Text + "|" + l.Button));
            if (now == s_drawn && s_panel != null) return;
            s_drawn = now;
            Draw(s_village.Def.Name, lines);
        }

        /// <summary>A page of its own: "ask", "errand", "feast", "route", "path", or "path:" and a path's key. "": the first page.</summary>
        private static string s_page = "";

        private static void Turn(string page) { s_page = page; s_look = 0f; }

        private static List<Line> Describe(VillageMarker m, Player p)
        {
            var l = new List<Line>();
            VillageDef d = m.Def;
            VillageState s = m.State;
            bool busy = Deliveries.Busy(s.Id);
            string page = s_page;
            if (page.Length > 0)
            {
                if (page == "ask" && VillageRules.Asked(d, s) is RequestDef r) Ask(l, m, p, r, busy);
                else if (page == "errand" && s.ErrandIs == ErrandState.Offered && VillageRules.ErrandOf(d, s) is ErrandDef e) Errand(l, m, e);
                else if (page == "feast" && ModConfig.Feasts.Value && VillageRules.MayFeast(d, s, World.Now)) Feast(l, m, p, busy);
                else if (page == "route" && ModConfig.Routes.Value && VillageRules.RouteOf(d, s) is StageDef route) Route(l, m, p, route);
                else if (page.StartsWith("path", StringComparison.Ordinal) && ModConfig.Paths.Value && VillageRules.MayPick(d, s)) Paths(l, m, page);
                if (l.Count > 0) { l.Add(new Line { Text = "", Button = "Back", Do = () => Turn("") }); return l; }
                s_page = ""; // answered, or over
            }
            First(l, m, p, busy);
            return l;
        }

        private static string List(IEnumerable<Goods> goods) => string.Join(", ", goods.Select(g => $"{g.Count} {Pack.Name(g.Prefab)}"));
        private static bool Has(Player p, List<Goods> needs) => needs.All(g => Pack.Count(p, g.Prefab) >= g.Count);

        private static void Ask(List<Line> l, VillageMarker m, Player p, RequestDef r, bool busy)
        {
            VillageState s = m.State;
            l.Add(new Line { Text = r.Say });
            for (int i = 0; i < r.Choices.Count; i++)
            {
                ChoiceDef c = r.Choices[i];
                int n = i;
                var costs = new List<string>();
                if (c.Needs.Count > 0) costs.Add($"you give {List(c.Needs)}");
                if (c.LoseShares > 0) costs.Add(c.LoseShares == 1 ? "one of the shares that wait" : $"{c.LoseShares} of the shares that wait");
                if (c.Wait > 0f) costs.Add($"what they wait for takes {Days(c.Wait)} longer");
                if (c.Raid >= 0f && ModConfig.Raids.Value) costs.Add(c.Raid < 0.1f ? "raiders will come" : $"raiders will come within {Days(c.Raid)}");
                foreach (IGrouping<float, string> a in c.Away.GroupBy(x => x.Value, x => x.Key)) costs.Add($"{string.Join(" and ", a.Select(Who))} {(a.Count() == 1 ? "is" : "are")} away for {Days(a.Key)}");
                if (c.Goodwill < 0) costs.Add("they'll think less of you");
                if (c.Goodwill > 0) costs.Add("they'll think more of you");
                string when = c.Takes > 0f ? $"in {Days(c.Takes)} " : "";
                if (c.Gains.Count > 0) costs.Add($"{when}they set {List(c.Gains)} aside for you");
                if (c.Share.Count > 0) costs.Add($"{(when.Length > 0 ? "from " + Days(c.Takes) + " on" : "from now on")} there's {List(c.Share)} more in every share");
                if (c.Sells.Count > 0) costs.Add($"{when}their shop has {string.Join(", ", c.Sells.Select(x => Pack.Name(x.Prefab)))} too");
                string no = !Has(p, c.Needs) ? "You don't have that with you" : s.Shares < c.LoseShares ? "No share waits now" : null;
                l.Add(new Line { Text = $"\"{c.Text}\"", Head = true, Button = no == null && !busy ? "This" : null, Do = () => Deliveries.Pay(m, "answer", r.Id, n, c.Needs) });
                l.Add(new Line { Text = "   " + Capital(string.Join("; ", costs)) + (no != null ? $" ({no})" : ""), Quiet = true });
            }
        }

        /// <summary>"the cook, the farmer and the fisherman"</summary>
        private static string Together(List<string> who) => who.Count < 2 ? string.Concat(who) : string.Join(", ", who.Take(who.Count - 1)) + " and " + who[who.Count - 1];

        /// <summary>"gate_guard": the gate guard.</summary>
        private static string Who(string slot) => "the " + slot.Replace('_', ' ');

        private static string Days(float n) => Math.Abs(n - 0.5f) < 0.01f ? "half a day" : Math.Abs(n - 1f) < 0.01f ? "a day" : n.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " days";
        private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        private static void Errand(List<Line> l, VillageMarker m, ErrandDef e)
        {
            l.Add(new Line { Text = e.Say });
            string how = e.Kind == ErrandKind.Search ? $"{e.Count} of them, somewhere out there. Any of you can pick them up"
                : e.Kind == ErrandKind.Deliver ? $"You get {e.Seconds} seconds from when you set out, and you can't run or swim with it. When it goes wrong you can try again"
                : e.Kind == ErrandKind.Guard ? $"Someone has to stay there for {e.Seconds} seconds, and until the last of them is gone. They come {e.Waves} times"
                : e.Kind == ErrandKind.Beacons ? $"{e.Count} fires, and each burns for {e.Seconds} seconds. They have to burn at the same time" : "";
            if (how.Length > 0) l.Add(new Line { Text = how + (e.Night ? ". Only after dark" : ""), Quiet = true });
            if (e.Gains.Count > 0) l.Add(new Line { Text = $"They'd set {List(e.Gains)} aside for you", Quiet = true });
            l.Add(new Line { Text = "Will you go?", Head = true, Button = "I'll go", Do = () => { m.Act("errand", e.Id); Turn(""); } });
        }

        private static void Feast(List<Line> l, VillageMarker m, Player p, bool busy)
        {
            VillageDef d = m.Def;
            l.Add(new Line { Text = "Everyone comes to the fire. Whoever stays until the end sets out rested, and villagers of yours who are here remember it for days." });
            l.Add(new Line { Text = $"It takes {List(d.Feast)}", Head = true, Button = Has(p, d.Feast) && !busy ? "Hold a feast" : null, Do = () => { Deliveries.Pay(m, "feast", "", 0, d.Feast); Turn(""); } });
            if (!Has(p, d.Feast)) l.Add(new Line { Text = "You don't have all of that with you", Quiet = true });
        }

        private static void Route(List<Line> l, VillageMarker m, Player p, StageDef route)
        {
            l.Add(new Line { Text = $"A carter goes between here and a supply crate at your home. For each trip you leave {List(route.RoutePay)} in the crate, and the cart brings {List(route.RouteGet)}." });
            l.Add(new Line { Text = $"A trip takes {Days(m.Def.RouteDays)}, and half a day more for each kilometre. It goes on while you're away, five trips at most between two visits home.", Quiet = true });
            l.Add(new Line { Text = SupplyCrate.Agreed(p) ? "You have an agreement and still have to build its crate. This one would take its place." : "The next supply crate you build is its other end. One route with this village for each of you.", Button = "Agreed", Do = () => { SupplyCrate.Ask(m, route, p); Turn(""); } });
        }

        private static void Paths(List<Line> l, VillageMarker m, string page)
        {
            StageDef one = page.StartsWith("path:", StringComparison.Ordinal) ? m.Def.Paths.Find(x => x.Key == page.Substring(5)) : null;
            if (one == null)
            {
                l.Add(new Line { Text = "They can become one thing, and it stays that way." });
                foreach (StageDef x in m.Def.Paths) l.Add(new Line { Text = x.Name, Head = true, Button = "Hear more", Do = () => Turn("path:" + x.Key) });
                return;
            }
            l.Add(new Line { Text = one.Name, Head = true });
            if (one.Say.Length > 0) l.Add(new Line { Text = one.Say });
            var asks = one.Asks.Select(g => $"{g.Count} {Pack.Name(g.Prefab)}").ToList();
            if (one.Food > 0) asks.Insert(0, $"food for {one.Food} meals");
            if (one.Foes.Count > 0) asks.Add("someone to drive off " + string.Join(", ", one.Foes.Select(f => $"{f.Count} {Pack.Creature(f.Prefab)}")));
            if (asks.Count > 0) l.Add(new Line { Text = "It takes " + string.Join(", ", asks), Quiet = true });
            if (one.Sells.Count > 0) l.Add(new Line { Text = "They'd sell " + string.Join(", ", one.Sells.Select(x => Pack.Name(x.Prefab))), Quiet = true });
            l.Add(new Line { Text = "There's no going back on this.", Button = "This is it", Do = () => { m.Act("path", one.Key); Turn(""); } });
        }

        private static void First(List<Line> l, VillageMarker m, Player p, bool busy)
        {
            VillageDef d = m.Def;
            VillageState s = m.State;
            void Say(string text, string button = null, Action act = null) => l.Add(new Line { Text = text, Button = button, Do = act });
            StageDef next = VillageRules.Next(d, s);
            l.Add(new Line { Text = VillageRules.Now(d, s).Name + (d.KnownFor.Length > 0 ? $", known for {d.KnownFor}" : ""), Quiet = true });
            if (m.News.Length > 0) Say(m.News);

            if (s.Raid == RaidState.Coming) l.Add(new Line { Text = "Raiders are on their way!", Head = true });
            else if (s.Raid == RaidState.On) l.Add(new Line { Text = $"Raiders! {s.Raiders.Count} left, {Math.Min(99, s.Looted * 100 / d.RaidLoot)}% of what they came for in their hands", Head = true });
            if (VillageRules.Asked(d, s) != null && ModConfig.Requests.Value) l.Add(new Line { Text = "The elder wants to ask you something", Head = true, Button = "Listen", Do = () => Turn("ask") });
            if (VillageRules.ErrandOf(d, s) is ErrandDef e)
            {
                if (s.ErrandIs == ErrandState.Offered) l.Add(new Line { Text = "They need someone to go out for them", Head = true, Button = "Hear it", Do = () => Turn("errand") });
                else if (e.Kind == ErrandKind.Search) Say(Capital(e.Thing) + $": {s.ErrandGot.Count} of {(s.ErrandSet ? s.ErrandPoints.Count : e.Count)} found" + (s.ErrandSet ? $". They lie about {m.ErrandWay} of here" : ""));
                else if (e.Kind == ErrandKind.Beacons) Say($"{Capital(e.Place)}: " + (!s.ErrandSet ? "they're finding out where" : string.Join(", ", s.ErrandPoints.Select((x, i) => m.Way(x.X, x.Z) + (VillageRules.Burns(s, i, World.Now) ? " (burns)" : "")))));
                else if (e.Kind == ErrandKind.Deliver && s.ErrandIs == ErrandState.Back) Say($"Someone is on the way to {e.Place} with {e.Thing}");
                else if (e.Kind == ErrandKind.Deliver) Say($"{Capital(e.Thing)} has to go to {e.Place}" + (s.ErrandSet ? $", {m.ErrandWay} of here" : ""), s.ErrandSet ? "I'll take it" : null, () => { m.Act("carry", s.ErrandNo.ToString()); Close(); });
                else if (e.Kind == ErrandKind.Guard) Say(s.ErrandIs == ErrandState.Back ? $"{Capital(e.Place)}: someone stands guard there" : $"{Capital(e.Place)} is to be guarded" + (s.ErrandSet ? $", {m.ErrandWay} of here" : ""));
                else if (s.ErrandIs == ErrandState.Back) Say(e.Kind == ErrandKind.Stolen ? $"Someone is bringing {e.Thing} back" : "Someone is on the way here with a player");
                else Say((e.Kind == ErrandKind.Stolen ? Capital(e.Thing) : e.Kind == ErrandKind.Find ? "Whoever is missing" : "Whoever wants to come here") + (s.ErrandSet ? $": {m.ErrandWay} of here" + (s.ErrandFoes.Count > 0 ? $", {s.ErrandFoes.Count} creatures about" : "") : ": they're finding out where"));
            }

            Next(l, m, p, busy);
            if (next == null && ModConfig.Paths.Value && VillageRules.MayPick(d, s)) l.Add(new Line { Text = "What should this village become?", Head = true, Button = "Choose", Do = () => Turn("path") });
            else if (next == null) { if (!s.HasSite) Say("They have what they need. This village can look after itself now."); }
            else if (s.ReadyAt > 0)
            {
                int hours = Math.Max(1, (int)Math.Ceiling((s.ReadyAt - World.Now) / World.Day * 24.0));
                Say($"They have everything they need. \"{next.Name}\" starts in about {hours} {(hours == 1 ? "hour" : "hours")} of the day's 24.");
            }
            else
            {
                List<Lack> lacks = VillageRules.Lacks(d, s);
                bool goods = next.Food > 0 || next.Asks.Count > 0 || next.Foes.Count > 0;
                l.Add(new Line { Text = $"To get to \"{next.Name}\" they {(s.HasSite && !s.Raising ? "also " : "")}need:", Head = true });
                // what other buildings are for: it says why the next stage isn't there yet, also when everything else is
                List<Lack> later = lacks.Where(x => !s.HasSite || s.Raising || d.Building(s.Site.Kind)?.GivesOf(x.Need.Name) < x.Want - x.Have).ToList();
                if (later.Count > 0) l.Add(new Line { Text = "More buildings, for: " + string.Join(", ", later.Select(x => Short(x))), Quiet = true });
                else if (!goods) l.Add(new Line { Text = s.HasSite ? s.Raising ? "Nothing more: it begins any moment" : "Nothing more than that building" : "Nothing more: it begins any moment", Quiet = true });
                List<Offered> pack = busy ? new List<Offered>() : Pack.All(p);
                if (next.Food > 0)
                {
                    Say($"Food: {Tenths(Math.Min(s.Food, next.Food * 10))} of {next.Food} meals");
                    // each food on its own, so nobody gives away the dish they were saving
                    foreach (Offered f in pack.Where(o => o.Food > 0).OrderBy(o => o.Food).Take(6))
                    {
                        int n = VillageRules.Would(d, s, new[] { f }).Where(c => c.Each > 0).Sum(c => c.Count);
                        if (n > 0) Say($"      {Pack.Name(f.Prefab)}, worth {Tenths(f.Food)} each", $"Give {n}", () => Deliveries.Bring(m, new List<Offered> { new Offered(f.Prefab, n, f.Food) }));
                    }
                }
                foreach (Need n in VillageRules.Needs(d, s))
                {
                    int have = pack.Where(o => o.Prefab == n.Prefab).Sum(o => o.Count), give = Math.Min(have, n.Of - n.Have);
                    string prefab = n.Prefab;
                    Say($"{Pack.Name(prefab)}: {n.Have} of {n.Of}", give > 0 ? $"Give {give}" : null, () => Deliveries.Bring(m, new List<Offered> { new Offered(prefab, give, 0) }));
                }
                if (next.Foes.Count > 0)
                {
                    string who = string.Join(", ", next.Foes.Select(f => $"{f.Count} {Pack.Creature(f.Prefab)}"));
                    if (s.Job == JobState.None) Say($"Someone to drive off {who}", "I'll do it", m.AskJob);
                    else if (s.Job == JobState.Done) Say($"{who}: driven off");
                    else Say(s.FoesOut ? $"{who}: {m.JobWay} of here, {s.Foes.Count} left" : $"{who}: they're finding out where");
                }
            }

            foreach (KeyValuePair<string, double> a in s.Away) l.Add(new Line { Text = $"{Capital(Who(a.Key))} is away, for another {Hours(a.Value)}", Quiet = true });
            foreach (KeyValuePair<string, double> x in s.Later) l.Add(new Line { Text = $"What you said about \"{x.Key.Replace('_', ' ')}\" comes to something in {Hours(x.Value)}", Quiet = true });
            List<Goods> made = VillageRules.MakesOf(d, s, World.Now);
            if (made.Count > 0 && ModConfig.ShareDays.Value > 0f && VillageRules.ShareOf(d, s).Count > 0)
                l.Add(new Line { Text = $"{Capital(Together(d.Workers.Where(w => w.Makes.Count > 0 && VillageRules.Works(d, s, w, World.Now)).Select(w => Who(w.Slot)).ToList()))} add{(d.Workers.Count(w => w.Makes.Count > 0 && VillageRules.Works(d, s, w, World.Now)) == 1 ? "s" : "")} {List(made)} to each share", Quiet = true });
            List<Goods> waits = VillageRules.Waiting(d, s);
            if (waits.Count > 0) Say($"Set aside for whoever comes by: {List(waits)}", busy ? null : "Take it", () => Deliveries.PickUp(m));
            else if (ModConfig.ShareDays.Value > 0f && VillageRules.ShareOf(d, s).Count > 0) l.Add(new Line { Text = $"Now and then they set aside {List(VillageRules.ShareOf(d, s))}. Nothing yet.", Quiet = true });
            if (ModConfig.TopReward.Value && VillagersLink.Present && VillageRules.OfferSlot(d, s, ModConfig.Paths.Value) is string slot && slot.Length > 0) Say("One of them would like to go with you. Ask around.");
            if (ModConfig.Feasts.Value && VillageRules.MayFeast(d, s, World.Now)) Say("They'd love a feast", "A feast?", () => Turn("feast"));
            if (ModConfig.Routes.Value && VillageRules.RouteOf(d, s) != null) Say("Their carter could come to your home", "A supply route?", () => Turn("route"));
            if (s.Helpers > 0) Say($"{s.Helpers} of your own villagers {(s.Helpers == 1 ? "is" : "are")} lending a hand: things go quicker");
            else if (ModConfig.Loans.Value && VillagersLink.Present && s.Stage > 0 && d.AllPeople.Any()) l.Add(new Line { Text = "To lend them a hand, have a companion of yours wait inside the village.", Quiet = true });
            if (s.Goodwill != 0) l.Add(new Line { Text = $"They think {(s.Goodwill > 5 ? "the world" : s.Goodwill > 0 ? "well" : "little")} of you: prices are {Math.Abs(s.Goodwill) * 3}% {(s.Goodwill > 0 ? "lower" : "higher")}", Quiet = true });
        }

        private static string Short(Lack x) => $"{x.Need.Name.Replace('_', ' ')} ({x.Have} of {x.Want})";

        /// <summary>The building that's next: why, what it takes, or how far it is.</summary>
        private static void Next(List<Line> l, VillageMarker m, Player p, bool busy)
        {
            VillageDef d = m.Def;
            VillageState s = m.State;
            if (!d.Grows) return;
            if (!s.HasSite)
            {
                List<Lack> stuck = VillageRules.Stuck(d, s);
                if (stuck.Count > 0) l.Add(new Line { Text = $"They're short of {string.Join(", ", stuck.Select(Short))}, but {(VillageRules.HeldUp(d, s) ? "something a player built stands where it would go. They wait until it's gone" : "there's no plot left to build on for it")}", Quiet = true });
                return;
            }
            string what = VillageMarker.A(s.Site.Kind);
            string where = VillageMarker.Words(s.Site.Kind); // which of them: there may be several
            if (s.Raising && VillageRules.AllBuilds(d, s).Find(b => b.Id == s.Site.Id) is BuildDef old && m.Spot(old.X, old.Z) is Vector3 at && VillageRules.AllBuilds(d, s).Count(b => b.Of == old.Of) > 1) where += $" ({m.Way(at.x, at.z)} of the middle)";
            bool why = VillageRules.WhySite(d, s, out Lack lack);
            if (s.Building)
            {
                l.Add(new Line { Text = $"{(s.Raising ? $"They're making the {where} better" : $"They're building {what}")}: {VillageRules.SitePart(s, World.Now) * 100.0:0}% done, about {Hours(s.SiteTo)} to go", Head = true });
                return;
            }
            l.Add(new Line { Text = s.Raising ? $"They'd like to make the {where} better" : $"They want to build {what}", Head = true });
            if (s.Raising) l.Add(new Line { Text = $"Level {s.SiteLevel} of {VillageDef.MostLevel}. It can wait: nothing else waits for it", Quiet = true });
            if (why) l.Add(new Line { Text = (lack.Need.Say.Length > 0 ? $"\"{lack.Need.Say}\" " : "") + Capital(Short(lack)), Quiet = true });
            List<Offered> pack = busy ? new List<Offered>() : Pack.All(p);
            foreach (Need n in VillageRules.SiteNeeds(d, s))
            {
                int have = pack.Where(o => o.Prefab == n.Prefab).Sum(o => o.Count), give = Math.Min(have, n.Of - n.Have);
                string prefab = n.Prefab;
                l.Add(new Line { Text = $"{Pack.Name(prefab)}: {n.Have} of {n.Of}", Button = give > 0 ? $"Give {give}" : null, Do = () => Deliveries.Bring(m, new List<Offered> { new Offered(prefab, give, 0) }) });
            }
            if (VillageRules.SiteMet(d, s)) l.Add(new Line { Text = "Everything for it is here. They start any moment.", Quiet = true });
        }

        private static string Hours(double at)
        {
            int n = Math.Max(1, (int)Math.Ceiling((at - World.Now) / World.Day * 24.0));
            return n >= 36 ? $"{n / 24.0:0} days" : n == 1 ? "hour or less" : $"{n} hours of the day's 24";
        }

        private static string Tenths(int n) => (n / 10.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        private static void Draw(string title, List<Line> lines)
        {
            if (s_panel != null) UnityEngine.Object.Destroy(s_panel);
            GUIManager g = GUIManager.Instance;
            var mid = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);
            float High(Line l) => Row * (1 + (l.Text.Length - 1) / (l.Button != null ? 40 : 62));
            float height = 80f + lines.Sum(High) + 66f;
            s_panel = g.CreateWoodpanel(GUIManager.CustomGUIFront.transform, mid, mid, Vector2.zero, Width, height, false);

            GameObject Write(string text, float y, float h, float width, float x, int size, Color c)
            {
                GameObject t = g.CreateText(text, s_panel.transform, top, top, new Vector2(x, -y - h / 2f), g.AveriaSerifBold, size, c, true, Color.black, width, h, false);
                Text look = t.GetComponent<Text>();
                if (look != null) look.alignment = TextAnchor.MiddleLeft;
                return t;
            }

            float full = Width - 2 * Pad;
            Write(title, 22f, 40f, full, 0f, 26, g.ValheimOrange);
            float at = 68f;
            foreach (Line l in lines)
            {
                float h = High(l), w = l.Button != null ? full - ButtonWidth - 10f : full;
                Write(l.Text, at, h, w, -(full - w) / 2f, l.Head ? 19 : 17, l.Head ? g.ValheimYellow : l.Quiet ? g.ValheimBeige : Color.white);
                if (l.Button != null)
                {
                    GameObject b = g.CreateButton(l.Button, s_panel.transform, top, top, new Vector2(full / 2f - ButtonWidth / 2f, -at - h / 2f), ButtonWidth, Row - 2f);
                    Action act = l.Do;
                    b.GetComponent<Button>().onClick.AddListener(() => { act(); s_look = 0f; });
                }
                at += h;
            }
            GameObject close = g.CreateButton("Goodbye", s_panel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 38f), 160f, 36f);
            close.GetComponent<Button>().onClick.AddListener(Close);
        }
    }
}
