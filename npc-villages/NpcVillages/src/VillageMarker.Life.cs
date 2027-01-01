using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NpcVillages
{
    /// <summary>
    /// What happens in a village besides growing, on the game that runs it: requests, errands, raids, feasts, and players' own
    /// villagers lending a hand. What each of them does to the village is in LifeRules; here is what's done in the world.
    /// </summary>
    public sealed partial class VillageMarker
    {
        private const string ActRpc = "NPCV_Act";
        internal static readonly int K_Thing = "npcv_thing".GetStableHashCode();     // on stolen goods: the village
        internal static readonly int K_ThingNo = "npcv_thingno".GetStableHashCode(); // and which errand of it

        internal static readonly int K_ThingPoint = "npcv_thingpoint".GetStableHashCode(); // which of its places

        private float m_noWinter = -1f; // since when it hasn't been winter, as far as this game saw
        private float m_calmSince = -1f, m_awaySince = -1f, m_errandAt, m_helpAt;
        private Vector3? m_raidSpot;
        private int m_noRaiders, m_noFoes, m_noWho;
        private bool m_feasting;

        private void LifeSecond(VillageDef d)
        {
            if (!m_state.Ground) return;
            double now = World.Now, day = World.Day;
            LaterSecond(d, now, day);
            bool winter = VillagersLink.WinterLeft() > 0;
            if (winter) m_noWinter = -1f;
            else if (m_noWinter < 0f) m_noWinter = Time.time;
            else if (Time.time - m_noWinter > 60f && VillageRules.WinterOver(d, m_state, now, day, ModConfig.RequestDays.Value)) Save(); // (just loaded, the season may not be known yet)
            // questions and errands come once there's a village to speak of
            if (m_settled && AllStands(d))
            {
                if (ModConfig.Requests.Value && VillageRules.AskTick(d, m_state, now, day, ModConfig.RequestDays.Value, winter))
                {
                    Save();
                    if (m_state.Asks.Length > 0) Messages.News(Centre, d.Text("request_new", "The elder of {village} wants to ask you something"));
                }
                if (ModConfig.Errands.Value && VillageRules.ErrandTick(d, m_state, now, day, ModConfig.ErrandDays.Value, VillagersLink.CanLead)) Save();
            }
            RaidSecond(d, now, day);
            if (Time.time >= m_errandAt) { m_errandAt = Time.time + 3f; ErrandSecond(d, now, day); }
            FeastSecond(now, day);
            if (m_settled && Time.time >= m_helpAt)
            {
                m_helpAt = Time.time + 10f;
                List<string> guests = ModConfig.Loans.Value && d.AllPeople.Any() ? VillagersLink.Guests(Centre, d.Radius) : null;
                int n = guests?.Count ?? 0;
                if (n != m_state.Helpers) { m_state.Helpers = n; Save(); }
            }
        }

        /// <summary>What earlier answers set going comes to something, whatever the settings say by now.</summary>
        private void LaterSecond(VillageDef d, double now, double day)
        {
            if (m_state.Later.Count == 0 && m_state.Away.Count == 0) return;
            List<string> there = VillageRules.LaterTick(d, m_state, now, day, out bool changed);
            if (!changed) return;
            Save();
            m_peopleAt = 0f;
            foreach (string id in there)
            {
                RequestDef r = d.Requests.Find(x => x.Id == id);
                string say = r.Choices[m_state.Did[id]].Later;
                if (say.Length > 0) Messages.News(Centre, say);
            }
        }

        /// <summary>For npcv_now: these, or the id of any request or errand.</summary>
        internal static readonly string[] Hurries = { "raid", "request", "errand", "feast", "share", "later", "clear", "work" };

        /// <summary>For npcv_now: what's next comes at once.</summary>
        internal string Hurry(string what)
        {
            if (!TakeOver()) return NotYet;
            const double soon = 1e-3;
            string say;
            switch (what)
            {
                case "raid":
                    if (VillageRules.RaidersOf(Def, m_state).Count == 0) return "Nobody raids a village at this stage.";
                    if (m_state.Raid != RaidState.None) return "There's one already.";
                    m_state.RaidAt = soon;
                    m_calmSince = 0f; // long enough ago
                    say = "They come in a few seconds, once all its buildings stand and no errand is under way.";
                    break;
                case "request": m_state.AskAt = soon; say = "The elder asks in a few seconds, if there's something to ask at this stage."; break;
                case "errand": m_state.ErrandAt = soon; say = "There's an errand in a few seconds, if there's one for this stage."; break;
                case "feast": m_state.FeastAt = m_state.FeastUntil = 0; say = "A feast can be held again."; break;
                case "share": VillageRules.AddShare(Def, m_state, World.Now); say = "One more share waits."; break;
                case "later":
                    if (m_state.Later.Count + m_state.Away.Count == 0) return "Nothing's on its way, and nobody's away.";
                    foreach (string id in m_state.Later.Keys.ToList()) m_state.Later[id] = soon;
                    foreach (string id in m_state.Away.Keys.ToList()) m_state.Away[id] = soon;
                    say = "What's on its way is there in a few seconds, and who's away comes back.";
                    break;
                case "work": say = WorkNow(); break;
                case "clear":
                    if (!VillageRules.TakeJob(Def, m_state)) return "The village doesn't need that now: it belongs to what it asks for its next stage.";
                    m_jobAt = 0f;
                    say = "The creatures are out there in a few seconds. The post says where.";
                    break;
                default:
                    if (Def.Requests.Find(r => r.Id.Equals(what, System.StringComparison.OrdinalIgnoreCase)) is RequestDef one)
                    {
                        if (!ModConfig.Requests.Value) return "Requests are off in the settings.";
                        if (!VillageRules.Ask(Def, m_state, one.Id, true)) return "What you answered to that still has to bring something. npcv_now later hurries it up.";
                        say = "The elder has that on their mind now.";
                    }
                    else if (Def.Errands.Find(e => e.Id.Equals(what, System.StringComparison.OrdinalIgnoreCase)) is ErrandDef errand)
                    {
                        if (!ModConfig.Errands.Value) return "Errands are off in the settings.";
                        if (errand.Who != null && !VillagersLink.CanLead) return "That one's about a person: it takes Villagers 1.7.0.";
                        if (!VillageRules.OfferErrand(Def, m_state, errand.Id)) return m_state.ErrandIs == ErrandState.Taken || m_state.ErrandIs == ErrandState.Back ? $"{m_state.Errand} is under way: finish that first." : "That one lives here by now.";
                        say = "The elder has that errand now.";
                    }
                    else return $"Which? {string.Join(", ", Hurries)}, or one of these: {string.Join(", ", Def.Requests.Select(r => r.Id).Concat(Def.Errands.Select(e => e.Id)))}.";
                    break;
            }
            Save();
            return say;
        }

        internal int SendThingsAway()
        {
            List<ZDO> things = Things();
            foreach (ZDO z in things) World.Destroy(z);
            return things.Count;
        }

        private int PlayersWithin(float radius) => Player.GetAllPlayers().Count(p => p != null && !p.IsDead() && Utils.DistanceXZ(p.transform.position, Centre) <= radius);

        // ---- what players answer and pick ----

        internal void Act(string what, string which)
        {
            if (Player.m_localPlayer != null) m_view.InvokeRPC(ActRpc, what, which, Player.m_localPlayer.GetPlayerID());
        }

        private void RPC_Act(long sender, string what, string which, long player)
        {
            if (!Running(out VillageDef d)) return;
            double now = World.Now, day = World.Day;
            bool did = false;
            if (what == "path") did = ModConfig.Paths.Value && VillageRules.Pick(d, m_state, which, now, day);
            else if (what == "errand") did = VillageRules.TakeErrand(d, m_state, which);
            else
            {
                string[] no = which.Split(':'); // the errand's number, and which of its places
                if (!int.TryParse(no[0], out int number)) return;
                int point = no.Length > 1 && int.TryParse(no[1], out int n) ? n : 0;
                ErrandDef e = VillageRules.ErrandOf(d, m_state);
                if (what == "reach")
                {
                    bool lit = m_state.ErrandGot.ContainsKey(point);
                    did = VillageRules.Reach(d, m_state, number, player, now, day, ModConfig.ErrandDays.Value, point, World.Night);
                    if (did && e.Kind == ErrandKind.Guard) { SendErrandFoesAway(); m_guardsGone = -1f; }
                    // a fire in the night is seen from afar: the first time each of them burns, something comes to look
                    else if (did && e.Kind == ErrandKind.Beacons && !lit && m_state.ErrandIs == ErrandState.Taken) FoesCome(d, e, PointAt(point), 0, 22f);
                    if (did && m_state.ErrandIs == ErrandState.None) Done(d, e, player);
                }
                else if (what == "carry" && (did = VillageRules.Carry(d, m_state, number, player, now)) && e.Foes.Count > 0)
                {
                    SendErrandFoesAway();
                    Vector3 to = ErrandSpot, half = Centre + (to - Centre) * 0.5f * (1f + d.Radius / Mathf.Max(d.Radius, Utils.DistanceXZ(to, Centre)));
                    if (Fits(ref half, 0f)) Creatures(VillageRules.ErrandFoeList(e), Enumerable.Range(0, VillageRules.ErrandFoeList(e).Count).ToList(), half, 6f, ErrandFoeMark, d.Kind);
                }
                else if (what == "spill" && number == m_state.ErrandNo && player == m_state.Carrier && e?.Kind == ErrandKind.Deliver) did = VillageRules.PutBack(m_state);
            }
            if (!did) return;
            Save();
            m_errandAt = 0f;
        }

        private List<Goods> AnswerFor(VillageDef d, long sender, string id, string request, int choice, List<Offered> items, out string said)
        {
            RequestDef r = VillageRules.Asked(d, m_state);
            List<Goods> took = VillageRules.Answer(d, m_state, id, request, choice, items, World.Now, World.Day, ModConfig.RequestDays.Value, out bool ok);
            said = ok && r != null ? r.Choices[choice].After : "";
            if (ok && r != null && r.Choices[choice].Needs.Count > 0 && r.Choices[choice].Goodwill >= 0) Thank(d, PlayerOf(sender), 1);
            return took;
        }

        // ---- feasts ----

        private List<Goods> FeastFor(VillageDef d, string id, List<Offered> items)
        {
            if (!ModConfig.Feasts.Value) return new List<Goods>();
            List<Goods> took = VillageRules.HoldFeast(d, m_state, id, items, World.Now, World.Day, ModConfig.FeastDays.Value, ModConfig.FeastMinutes.Value * 60.0, out bool ok);
            if (!ok) return took;
            Messages.News(Centre, d.Text("feast", "There's a feast in {village}!"));
            VillagersLink.Cheer(Centre, d.Radius, $"a feast in {d.Name}", 10f, 3f);
            m_peopleAt = 0f;
            return took;
        }

        private bool Feasting => m_state != null && World.Now < m_state.FeastUntil;

        private void FeastSecond(double now, double day)
        {
            if (VillageRules.FeastClock(m_state, now, day, ModConfig.FeastDays.Value, ModConfig.FeastMinutes.Value * 60.0)) Save();
            if (Feasting == m_feasting) return;
            m_feasting = !m_feasting;
            m_peopleAt = 0f; // round the fire, or back home
            if (!m_feasting) Messages.Feast(Centre, Radius); // who stayed until the end sets out rested
        }

        // ---- raids ----

        private void RaidSecond(VillageDef d, double now, double day)
        {
            float days = ModConfig.RaidDays.Value;
            int near = PlayersWithin(d.Radius + 25f);
            if (near == 0) m_calmSince = -1f;
            else if (m_calmSince < 0f) m_calmSince = Time.time;

            if (m_state.Raid == RaidState.None)
            {
                bool calm = ModConfig.Raids.Value && m_settled && near > 0 && Time.time - m_calmSince > 90f && AllStands(d) && !Feasting
                    && m_state.Job != JobState.Taken && m_state.ErrandIs != ErrandState.Taken && m_state.ErrandIs != ErrandState.Back;
                if (!ModConfig.Raids.Value || !VillageRules.RaidTick(d, m_state, now, day, days, calm)) return;
                Save();
                if (m_state.Raid != RaidState.Coming) return;
                m_raidSpot = Outside(d, new[] { 40f, 30f, 50f }, PartRules.Id(Id) + m_state.RaidNo * 131, 12f, out Vector3 at) ? at : (Vector3?)null;
                string from = m_raidSpot is Vector3 v ? $" ({Ways.Say(new P3(v.x - Centre.x, 0f, v.z - Centre.z))})" : "";
                Messages.News(Centre, d.Text("raid_coming", "Raiders are coming for {village}!") + from);
                return;
            }
            if (!ModConfig.Raids.Value) { EndRaid(d, now, day, days, VillageRules.RaidEnd.Over, false); return; }
            // everyone left: then there's no raid. What nobody sees doesn't happen, and costs nothing
            if (PlayersWithin(d.Radius + 70f) > 0) m_awaySince = -1f;
            else if (m_awaySince < 0f) m_awaySince = Time.time;
            else if (Time.time - m_awaySince > 30f) { EndRaid(d, now, day, days, VillageRules.RaidEnd.Over, false); return; }

            if (m_state.Raid == RaidState.Coming)
            {
                if (now < m_state.RaidAt && m_state.RaidAt < now + 60.0) return;
                Vector3 at;
                if (m_raidSpot is Vector3 known) at = known;
                else if (!Outside(d, new[] { 40f, 30f, 50f }, PartRules.Id(Id) + m_state.RaidNo * 131, 12f, out at)) { EndRaid(d, now, day, days, VillageRules.RaidEnd.Over, false); return; } // water all round
                List<string> who = VillageRules.RaiderList(d, m_state, Mathf.Max(1, near));
                VillageRules.RaidBegins(d, m_state, who.Count, now);
                foreach (int i in Creatures(who, m_state.Raiders.ToList(), at, 6f, VillageRules.RaidMark + m_state.RaidNo, d.Kind, Spot(0f, 0f))) m_state.Raiders.Remove(i);
                Save(); // in the same frame as they were made
                m_noRaiders = 0;
                return;
            }

            List<ZDO> raiders = World.Around(Centre, d.Radius + 130f).Where(z => z.GetString(K_Foe, "") == Id && z.GetInt(K_FoeStage, -1) == VillageRules.RaidMark + m_state.RaidNo).ToList();
            // gone without anyone hearing of it (fallen off somewhere): after a while that counts too
            m_noRaiders = raiders.Count == 0 && m_state.Raiders.Count > 0 && m_settled ? m_noRaiders + 1 : 0;
            if (m_noRaiders > 15) { m_state.Raiders.Clear(); m_noRaiders = 0; }
            int inside = raiders.Count(z => Utils.DistanceXZ(z.GetPosition(), Centre) < 10f);
            int looted = m_state.Looted;
            VillageRules.RaidEnd end = VillageRules.RaidSecond(d, m_state, inside, now, day, days, ModConfig.MostShares.Value);
            if (end != VillageRules.RaidEnd.NotYet) { EndRaid(d, now, day, days, end, true); return; }
            if (m_state.Looted / 25 != looted / 25) Save(); // now and then: another game that takes over goes on from about here
        }

        private void EndRaid(VillageDef d, double now, double day, double days, VillageRules.RaidEnd end, bool counted)
        {
            int no = m_state.RaidNo;
            if (!counted) VillageRules.CallOff(m_state, now, day, days);
            Save();
            m_raidSpot = null;
            m_awaySince = -1f;
            Messages.News(Centre, end == VillageRules.RaidEnd.Won ? d.Text("raid_won", "{village} held! They put a share aside for you")
                : end == VillageRules.RaidEnd.Lost ? d.Text("raid_lost", "The raiders got away with some of {village}'s things")
                : counted ? d.Text("raid_over", "The raiders have had enough of {village}") : "");
            // who's left goes off, and is an ordinary creature from now on
            foreach (ZDO z in World.Around(Centre, d.Radius + 130f).Where(z => z.GetString(K_Foe, "") == Id && z.GetInt(K_FoeStage, -1) == VillageRules.RaidMark + no))
            {
                GameObject go = ZNetScene.instance.FindInstance(z.m_uid);
                BaseAI ai = go != null ? go.GetComponent<BaseAI>() : null;
                if (ai == null) { World.Destroy(z); continue; }
                ai.m_nview.ClaimOwnership();
                z.Set(K_Foe, "");
                Vector3 off = go.transform.position - Centre;
                off.y = 0f;
                ai.SetPatrolPoint(Centre + (off.sqrMagnitude < 1f ? Vector3.forward : off.normalized) * (d.Radius + 80f));
            }
        }

        // ---- errands ----

        /// <summary>The number its creatures carry.</summary>
        private int ErrandFoeMark => VillageRules.ErrandMark + m_state.ErrandNo;
        private Vector3 ErrandSpot => new Vector3(m_state.ErrandX, World.Ground(new Vector3(m_state.ErrandX, 0f, m_state.ErrandZ), out float y) ? y : Centre.y, m_state.ErrandZ);

        /// <summary>For the window: "80 m NW".</summary>
        internal string ErrandWay => State != null && State.ErrandSet ? Way(State.ErrandX, State.ErrandZ) : "";
        internal string Way(float x, float z) => Ways.Say(new P3(x - Centre.x, 0f, z - Centre.z));

        private Vector3 PointAt(int i)
        {
            if (i < 0 || i >= m_state.ErrandPoints.Count) return ErrandSpot;
            var at = new Vector3(m_state.ErrandPoints[i].X, Centre.y, m_state.ErrandPoints[i].Z);
            if (World.Ground(at, out float y)) at.y = y;
            return at;
        }

        private void ErrandSecond(VillageDef d, double now, double day)
        {
            float days = ModConfig.ErrandDays.Value;
            ErrandDef e = VillageRules.ErrandOf(d, m_state);
            if (Time.time >= m_staleAt) { m_staleAt = Time.time + 30f; SendStaleFoesAway(); }
            if (e == null || m_state.ErrandIs == ErrandState.None || m_state.ErrandIs == ErrandState.Offered) return;
            if (!m_state.ErrandSet) { if (m_settled) SetErrandOut(d, e); return; }
            Vector3 spot = ErrandSpot;
            if (e.HasPoints && m_state.ErrandPoints.Count == 0) { m_state.ErrandSet = false; return; } // its file changed on the way
            KeepThings(e);
            if (e.HasPoints) return; // nothing to run: what's found or lit comes from who does it
            if (m_state.ErrandIs == ErrandState.Back && e.Kind == ErrandKind.Guard) { GuardSecond(d, e, spot, now, day, days); return; }
            if (m_state.ErrandIs == ErrandState.Back && e.Kind == ErrandKind.Deliver && VillageRules.ErrandClock(d, m_state, now, day, days) == VillageRules.Clock.TimeUp)
            {
                Save();
                Messages.News(Centre, d.Text("errand_late", "Too late. It takes another try: ask at the village again"));
                return;
            }

            if (m_state.ErrandIs == ErrandState.Taken)
            {
                bool there = Player.GetAllPlayers().Any(p => p != null && Utils.DistanceXZ(p.transform.position, spot) < 40f);
                if (!there || !World.Whole(spot, 30f)) { m_noFoes = m_noWho = 0; return; }
                if (m_state.ErrandFoes.Count > 0)
                {
                    bool any = World.Around(spot, 150f).Any(z => z.GetString(K_Foe, "") == Id && z.GetInt(K_FoeStage, -1) == ErrandFoeMark);
                    m_noFoes = any ? 0 : m_noFoes + 1;
                    if (m_noFoes >= 5) { m_state.ErrandFoes.Clear(); Save(); }
                }
                if (e.Who == null) return;
                List<string> here = VillagersLink.Slots(Id, Centre, 200f);
                m_noWho = here != null && !here.Contains(e.Who.Slot) ? m_noWho + 1 : 0;
                if (m_noWho >= 5) Fail(d, e, now, day, days);
                return;
            }

            // on the way home
            Player bearer = Player.GetAllPlayers().Find(p => p != null && p.GetPlayerID() == m_state.Carrier);
            if (bearer == null || bearer.IsDead())
            {
                if (m_bearerGone < 0f) m_bearerGone = Time.time;
                if (bearer == null && Time.time - m_bearerGone < 90f) return; // gone for a moment, or for good
                m_bearerGone = -1f;
                VillageRules.PutBack(m_state);
                if (e.Who != null) VillagersLink.Lead(Id, e.Who.Slot, 0L); // they go back to where they were waiting
                Save();
                return;
            }
            m_bearerGone = -1f;
            if (e.Kind == ErrandKind.Deliver) return; // they hand it over themselves
            if (e.Kind == ErrandKind.Stolen)
            {
                if (Utils.DistanceXZ(bearer.transform.position, Centre) > d.Radius * 0.7f) return;
            }
            else
            {
                VillagersLink.Lead(Id, e.Who.Slot, m_state.Carrier);
                List<string> home = VillagersLink.Slots(Id, Centre, d.Radius * 0.8f);
                if (home == null || !home.Contains(e.Who.Slot))
                {
                    List<string> any = VillagersLink.Slots(Id, Centre, 250f);
                    m_noWho = any != null && !any.Contains(e.Who.Slot) && World.Whole(bearer.transform.position, 30f) ? m_noWho + 1 : 0;
                    if (m_noWho >= 5) Fail(d, e, now, day, days);
                    return;
                }
                VillagersLink.Lead(Id, e.Who.Slot, 0L);
            }
            long by = m_state.Carrier;
            if (!VillageRules.Finish(d, m_state, now, day, days)) return;
            Save();
            Done(d, e, by);
        }

        private float m_bearerGone = -1f, m_guardsGone = -1f;

        /// <summary>
        /// Someone stands guard out there. Who comes heads for the place; nobody near it for a while (or nobody alive) and it's
        /// to be done again, from the start.
        /// </summary>
        private void GuardSecond(VillageDef d, ErrandDef e, Vector3 spot, double now, double day, double days)
        {
            if (Player.GetAllPlayers().Any(p => p != null && !p.IsDead() && Utils.DistanceXZ(p.transform.position, spot) <= GuardRange)) m_guardsGone = -1f;
            else if (m_guardsGone < 0f) m_guardsGone = Time.time;
            else if (Time.time - m_guardsGone > 15f)
            {
                m_guardsGone = -1f;
                VillageRules.PutBack(m_state);
                SendErrandFoesAway();
                Save();
                Messages.News(Centre, d.Text("errand_left", "Nobody held {place}. It takes another try").Replace("{place}", e.Place));
                return;
            }
            // gone without anyone hearing of it
            bool any = m_state.ErrandFoes.Count > 0 && ErrandFoes().Count > 0;
            m_noFoes = any || m_state.ErrandFoes.Count == 0 || !World.Whole(spot, 30f) ? 0 : m_noFoes + 1;
            if (m_noFoes >= 5) { m_noFoes = 0; m_state.ErrandFoes.Clear(); Save(); }
            long by = m_state.Carrier;
            switch (VillageRules.ErrandClock(d, m_state, now, day, days))
            {
                case VillageRules.Clock.Wave:
                    foreach (int i in FoesCome(d, e, spot, m_state.ErrandWave * 100, 20f)) m_state.ErrandFoes.Remove(i);
                    Save(); // in the same frame as they were made
                    break;
                case VillageRules.Clock.TimeUp: SendErrandFoesAway(); Save(); break;
                case VillageRules.Clock.Done: Save(); Done(d, e, by); break;
            }
        }

        /// <summary>How near the place someone has to stay.</summary>
        private const float GuardRange = 20f;

        /// <summary>The errand's creatures come at a place from one side, numbered from first on. Gives the numbers that couldn't be made.</summary>
        private List<int> FoesCome(VillageDef d, ErrandDef e, Vector3 to, int first, float from)
        {
            List<string> who = VillageRules.ErrandFoeList(e);
            List<int> all = Enumerable.Range(first, who.Count).ToList();
            foreach (float r in new[] { from, from * 0.7f, from * 0.4f })
                foreach (P3 p in VillageRules.Ring(r, 8, Random.Range(0, 360)))
                {
                    Vector3 at = to + new Vector3(p.X, 0f, p.Z);
                    if (Fits(ref at, 6f)) return Creatures(who, all, at, 3f, ErrandFoeMark, d.Kind, to, first);
                }
            return Creatures(who, all, to, 6f, ErrandFoeMark, d.Kind, to, first);
        }

        private List<ZDO> ErrandFoes() => World.Around(Centre, 250f).Where(z => z.GetString(K_Foe, "") == Id && z.GetInt(K_FoeStage, -1) == ErrandFoeMark).ToList();
        private void SendErrandFoesAway() { foreach (ZDO z in ErrandFoes()) World.Destroy(z); }

        private float m_staleAt;

        /// <summary>Creatures of errands that are over: some may have been out of reach when theirs ended.</summary>
        private void SendStaleFoesAway()
        {
            int now = VillageRules.ErrandUnderWay(m_state) ? ErrandFoeMark : -1;
            foreach (ZDO z in World.Around(Centre, 250f))
            {
                int mark = z.GetInt(K_FoeStage, -1);
                if (mark >= VillageRules.ErrandMark && mark != now && z.GetString(K_Foe, "") == Id) World.Destroy(z);
            }
        }

        /// <summary>What lies or stands out there for this errand, and nothing else: what's missing is made, what's too much goes.</summary>
        private void KeepThings(ErrandDef e)
        {
            var want = new List<int>();
            if (e.HasPoints) want.AddRange(Enumerable.Range(0, m_state.ErrandPoints.Count).Where(i => e.Kind == ErrandKind.Beacons || !m_state.ErrandGot.ContainsKey(i)));
            else if (e.Who == null && (e.Kind != ErrandKind.Stolen || m_state.ErrandIs == ErrandState.Taken)) want.Add(0);
            foreach (ZDO z in Things())
                if (z.GetInt(K_ThingNo, 0) != m_state.ErrandNo || !want.Remove(z.GetInt(K_ThingPoint, 0))) World.Destroy(z);
            foreach (int i in want) if (World.Whole(PointAt(i), 8f)) PutThing(PointAt(i), i);
        }

        /// <summary>
        /// A player helped the village: a delivery that's complete, an errand, a request paid for with goods. Villagers sees to what
        /// that does for their own settlement. 0: nobody can be named, so it's whoever is nearest.
        /// </summary>
        private void Thank(VillageDef d, long player, int times)
        {
            if (times <= 0) return;
            if (player == 0L)
            {
                Player near = Player.GetClosestPlayer(Centre, 200f);
                if (near != null) player = near.GetPlayerID();
            }
            VillagersLink.Helped(Centre, d.Name, player, times);
        }

        /// <summary>The player whose game sent a message, when they're near enough to be loaded here: who hands something over is.</summary>
        private static long PlayerOf(long sender)
        {
            Player p = Player.GetAllPlayers().Find(x => x != null && x.m_nview != null && x.m_nview.IsValid() && x.m_nview.GetZDO().GetOwner() == sender);
            return p != null ? p.GetPlayerID() : 0L;
        }

        private void Done(VillageDef d, ErrandDef e, long by)
        {
            Thank(d, by, 1);
            foreach (ZDO z in Things()) World.Destroy(z);
            SendErrandFoesAway();
            m_guardsGone = m_bearerGone = -1f;
            Messages.News(Centre, e.After.Length > 0 ? e.After : d.Text("errand_done", "{village} thanks you. There's something set aside for you"));
            m_peopleAt = 0f;
        }

        private void Fail(VillageDef d, ErrandDef e, double now, double day, double days)
        {
            m_noWho = 0;
            VillageRules.EndErrand(m_state, now, day, days);
            Save();
            SendErrandFoesAway();
            Messages.News(Centre, d.Text("errand_failed", "They didn't make it. {village} doesn't blame you"));
        }

        private bool ErrandPersonFell(string slot)
        {
            ErrandDef e = VillageRules.ErrandOf(Def, m_state);
            if (e?.Who == null || e.Who.Slot != slot || m_state.ErrandIs == ErrandState.Offered) return false;
            Fail(Def, e, World.Now, World.Day, ModConfig.ErrandDays.Value);
            return true;
        }

        private void SetErrandOut(VillageDef d, ErrandDef e)
        {
            float far = Mathf.Max(d.Radius + 15f, e.Far) - d.Radius;
            if (e.HasPoints)
            {
                List<Vector3> points = e.Kind == ErrandKind.Beacons ? Round(d, e, far) : Scattered(d, e, far);
                if (points.Count == 0) return; // nowhere yet: looked for again
                m_state.ErrandPoints.Clear();
                foreach (Vector3 p in points) m_state.ErrandPoints.Add(new P3(p.x, 0f, p.z));
                Vector3 mid = e.Kind == ErrandKind.Beacons ? points[0] : new Vector3(points.Average(p => p.x), Centre.y, points.Average(p => p.z));
                m_state.ErrandX = mid.x;
                m_state.ErrandZ = mid.z;
                m_state.ErrandSet = true;
                if (e.Kind == ErrandKind.Search && e.Foes.Count > 0) FoesCome(d, e, mid, 0, 5f);
                Save(); // in the same frame as they were made
                KeepThings(e);
                return;
            }
            if (!Outside(d, new[] { far, far - 12f, far - 24f }, PartRules.Id(Id) + m_state.ErrandNo * 53, 25f, out Vector3 at)) return; // nowhere yet: looked for again
            if (e.Who != null)
            {
                var who = new PersonDef { Slot = e.Who.Slot, Name = e.Who.Name, Role = PersonRole.Villager, Range = 2f };
                List<string> here = VillagersLink.Slots(Id, Centre, 250f);
                if (here == null) return;
                if (!here.Contains(who.Slot) && !VillagersLink.Make(Id, who, at, d.Tier)) return;
            }
            m_state.ErrandX = at.x;
            m_state.ErrandZ = at.z;
            m_state.ErrandSet = true;
            foreach (int i in Creatures(VillageRules.ErrandFoeList(e), m_state.ErrandFoes.ToList(), at, 5f, ErrandFoeMark, d.Kind)) m_state.ErrandFoes.Remove(i);
            Save(); // in the same frame as they were made
            KeepThings(e);
        }

        /// <summary>Places all round the village, well apart: each of them is seen from the next.</summary>
        private List<Vector3> Round(VillageDef d, ErrandDef e, float far)
        {
            var list = new List<Vector3>();
            float apart = 2f * (d.Radius + far) * Mathf.Sin(Mathf.PI / Mathf.Max(2, e.Count)) * 0.6f;
            foreach (float r in new[] { far, far - 8f, far + 8f, far - 16f })
                foreach (P3 p in VillageRules.Ring(d.Radius + Mathf.Clamp(r, 8f, 100f - d.Radius), 12, PartRules.Id(Id) + m_state.ErrandNo * 53))
                {
                    Vector3 at = Centre + new Vector3(p.X, 0f, p.Z);
                    if (list.Count < e.Count && list.All(x => Utils.DistanceXZ(x, at) >= apart) && Fits(ref at, 5f)) list.Add(at);
                }
            return list.Count < Mathf.Min(2, e.Count) ? new List<Vector3>() : list;
        }

        /// <summary>Places about one spot, some metres apart.</summary>
        private List<Vector3> Scattered(VillageDef d, ErrandDef e, float far)
        {
            var list = new List<Vector3>();
            if (!Outside(d, new[] { far, far - 12f, far - 24f }, PartRules.Id(Id) + m_state.ErrandNo * 53, 25f, out Vector3 mid)) return list;
            for (int i = 0; i < 80 && list.Count < e.Count; i++)
            {
                Vector2 off = Random.insideUnitCircle * 18f;
                Vector3 at = mid + new Vector3(off.x, 0f, off.y);
                if (Utils.DistanceXZ(at, Centre) <= 100f && list.All(x => Utils.DistanceXZ(x, at) >= 6f) && Fits(ref at, 5f)) list.Add(at);
            }
            if (list.Count == 0) list.Add(mid);
            return list;
        }

        private List<ZDO> Things() => World.Around(Centre, 200f).Where(z => z.GetString(K_Thing, "") == Id).ToList();

        private void PutThing(Vector3 at, int point)
        {
            GameObject prefab = ZNetScene.instance.GetPrefab(MarkerPrefab.ThingName);
            if (prefab == null) return;
            ZNetView v = Instantiate(prefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)).GetComponent<ZNetView>();
            v.GetZDO().Set(K_Thing, Id);
            v.GetZDO().Set(K_ThingNo, m_state.ErrandNo);
            v.GetZDO().Set(K_ThingPoint, point);
        }

        /// <summary>E on the one an errand is about, on the game of who pressed it. True when that was all there is to say.</summary>
        internal bool TalkOnErrand(string slot, Player p)
        {
            ErrandDef e = Def != null && State != null ? VillageRules.ErrandOf(Def, State) : null;
            if (e?.Who == null || e.Who.Slot != slot || State.ErrandIs == ErrandState.Offered) return false;
            string say = State.ErrandFoes.Count > 0 ? "Not while those things are about!"
                : State.ErrandIs == ErrandState.Back ? State.Carrier == p.GetPlayerID() ? "Lead the way" : "I'm on my way already"
                : e.Kind == ErrandKind.Find ? "You found me! I know the way home from here" : "I'll walk with you";
            if (State.ErrandFoes.Count == 0 && State.ErrandIs == ErrandState.Taken) Act("reach", State.ErrandNo.ToString());
            p.Message(MessageHud.MessageType.Center, say);
            return true;
        }

        // ---- creatures and places, for raids and errands ----

        /// <summary>Sets creatures down, each with its number; gives back the numbers this game has no creature for.</summary>
        private List<int> Creatures(List<string> who, List<int> numbers, Vector3 at, float spread, int mark, string kind, Vector3? goal = null, int first = 0)
        {
            var none = new List<int>();
            foreach (int i in numbers)
            {
                string name = i - first >= 0 && i - first < who.Count ? who[i - first] : "?"; // (numbers may start at first)
                GameObject prefab = ZNetScene.instance.GetPrefab(name);
                if (prefab == null || prefab.GetComponent<Character>() == null)
                {
                    Plugin.WarnOnce($"{kind}.village: this game has no creature called {name}; it's left out");
                    none.Add(i);
                    continue;
                }
                Vector2 off = Random.insideUnitCircle * spread;
                Vector3 spot = at + new Vector3(off.x, 0f, off.y);
                if (World.Ground(spot, out float y)) spot.y = y + 0.3f;
                GameObject go = Instantiate(prefab, spot, Quaternion.LookRotation(new Vector3(Centre.x - spot.x, 0f, Centre.z - spot.z)));
                ZNetView v = go.GetComponent<ZNetView>();
                if (v == null || !v.IsValid()) { none.Add(i); continue; }
                v.GetZDO().Set(K_Foe, Id);
                v.GetZDO().Set(K_FoeStage, mark);
                v.GetZDO().Set(K_FoeNumber, i + 1);
                BaseAI ai = go.GetComponent<BaseAI>();
                if (ai == null) continue;
                if (goal is Vector3 to)
                {
                    ai.SetPatrolPoint(to); // to the village's heart or the place that's guarded, and whoever they meet on the way
                    ai.m_randomMoveRange = 6f;
                }
                else ai.SetPatrolPoint();
            }
            return none;
        }

        /// <summary>A dry spot outside the village where nobody lives and no player stands.</summary>
        private bool Outside(VillageDef d, IEnumerable<float> rings, int seed, float clear, out Vector3 at)
        {
            at = Centre;
            foreach (float r in rings)
                foreach (P3 p in VillageRules.Ring(d.Radius + Mathf.Max(8f, r), 12, seed))
                {
                    at = Centre + new Vector3(p.X, 0f, p.Z);
                    if (Fits(ref at, clear)) return true;
                }
            return false;
        }

        /// <summary>Dry, loaded, no village, nobody's home, and no player within clear. Puts it on the ground.</summary>
        private static bool Fits(ref Vector3 at, float clear)
        {
            if (!World.Ground(at, out float y) || y < World.Water + 0.5f || !World.Whole(at, 8f)) return false;
            at.y = y;
            if ((clear > 0f && Player.GetClosestPlayer(at, clear) != null) || Covers(at)) return false;
            return EffectArea.IsPointInsideArea(at, EffectArea.Type.PlayerBase, 10f) == null;
        }
    }
}
