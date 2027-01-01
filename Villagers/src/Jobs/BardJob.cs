using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Villagers
{
    /// <summary>
    /// The Bard. Music is the job; by day, while there is none to play, they run errands for everyone: a meal, a mead or a piece of gear that someone has asked
    /// for is fetched from the chests and taken to them (the Cook, Brewer, Blacksmith and Tanner can stay at their work).
    /// An hour before the others stop work they take a seat in the Tavern and play the game's own music there, heard by everyone nearby
    /// (BardMusic does the sound on each PC, from the song written on the Bard).
    /// </summary>
    internal class BardJob : VillagerJob
    {
        public BardJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Bard;
        protected override RoleSign.Role[] StoreIn => new[] { RoleSign.Role.Tavern, RoleSign.Role.Storehouse };

        /// <summary>The song being played ("track#clip"), and when it started (server time, ms) and how long it runs (s).</summary>
        internal static readonly int K_Song = "vlg_song".GetStableHashCode();
        internal static readonly int K_SongAt = "vlg_song_at".GetStableHashCode();
        internal static readonly int K_SongLen = "vlg_song_len".GetStableHashCode();

        /// <summary>
        /// The song picker. A player's "play now" (a track, or "" for none waiting) and the queue of tracks to
        /// play next (comma-separated, oldest first), both on the Bard, written by whoever runs the Bard (SongRpc).
        /// </summary>
        internal static readonly int K_SongNow = "vlg_song_now".GetStableHashCode();
        internal static readonly int K_SongQueue = "vlg_song_q".GetStableHashCode();
        internal const string SongRpc = "VLG_BardSong";
        internal const int QueueMax = 6;

        /// <summary>True when this settlement has a Bard at work.</summary>
        public static bool Present(Vector3 center, float radius) =>
            Requests.Around(center, radius).Any(v => v.CurrentMode == Villager.Mode.Work && v.Holds(Villager.JobType.Bard) && !v.IsDown);

        // ---------- by day: errands ----------

        private float m_waitSay, m_turnAt;
        private int m_turn;
        private static readonly RequestKind[] Kinds = { RequestKind.Food, RequestKind.Mead, RequestKind.Gear };
        private static readonly int[] Takes = { 3, 2, 1 };

        public override void Tick(float dt)
        {
            if (V.IsRunHere && V.Zdo.GetString(K_Song, "").Length > 0) StopPlaying(V);
            // Meals (the Cook's), meads (the Brewer's) and gear (the smith's and tanner's), one kind per look: the
            // shared look-up only searches every few seconds, so the kinds take turns.
            if (HandleRequests(dt, Kinds[m_turn], Takes[m_turn])) { m_turnAt = Time.time + 7f; return; }
            if (Time.time > m_turnAt) { m_turn = (m_turn + 1) % Kinds.Length; m_turnAt = Time.time + 7f; }
            if (NewsTick(dt)) return;   // news to the Tavern
            if (SupplyTick(dt)) return; // materials to the crafters, goods back to the Storehouse

            if (Routine.TavernSpot(V, out _) == null) { Idle("no errands to run (and no Tavern to wait in)", dt); return; }
            Idle("waiting at the Tavern for errands", dt);
            if (V.IsRunHere && Time.time > m_waitSay && Players.AnyWithin(V.transform.position, 8f))
            {
                m_waitSay = Time.time + Random.Range(120f, 240f);
                if (Random.value < 0.3f) Speech.Chat(V, Sayings[Random.Range(0, Sayings.Length)]);
            }
        }

        protected override void Delivered(int n) { if (n > 0) WorkLog.Add(V, "#errand", 1); }

        // ---------- news ----------

        private Supplies.News m_news;

        private bool NewsTick(float dt)
        {
            if (!Supplies.On || !V.IsRunHere) return false;
            if (m_news == null)
            {
                m_news = Supplies.Next(V.Center, V.Radius);
                if (m_news == null) return false;
                Supplies.Told(m_news); // one Bard tells it
            }
            Vector3? spot = Routine.TavernSpot(V, out _);
            if (spot == null) { m_news = null; return false; }
            V.SetStatus("bringing news to the Tavern");
            if (Vector3.Distance(V.transform.position, spot.Value) > 3f) { V.MoveTo(spot.Value, 2.5f, dt); return true; }
            V.StopMoving();
            Speech.Chat(V, "News! " + m_news.Text + "!");
            Emotes.Play(V, "cheer|point");
            Mood.AddAll(V.Center, Mood.News, "news from the Bard", 4f, 1f);
            Saga.Note(V.Center, $"{V.FullName} brought news to the Tavern: {m_news.Text}");
            WorkLog.Add(V, "#errand", 1);
            Progress();
            m_news = null;
            return true;
        }

        // ---------- supplies ----------

        private static readonly RoleSign.Role[] Makers = { RoleSign.Role.Blacksmith, RoleSign.Role.Tannery, RoleSign.Role.Brewery, RoleSign.Role.Smelter };

        private float m_supplyLook;
        private Container m_from, m_to;
        private string m_carry, m_carryWhat;
        private int m_carryN;
        private bool m_carrying;

        private void DropSupply() { m_from = null; m_to = null; m_carry = null; m_carrying = false; }

        private bool SupplyTick(float dt)
        {
            if (!Supplies.On || !V.IsRunHere || !V.PackReady) return false;
            if (m_carry == null)
            {
                if (StoreGoods(dt)) return true; // an errand that was cut short
                if (V.Zdo.GetString(K_Goods, "").Length > 0) return false; // no room for it yet: nothing more on top
                if (Time.time < m_supplyLook) return false;
                m_supplyLook = Time.time + Perf.Wait(30f);
                if (!PlanSupply(Here)) return false;
            }
            bool Same(ItemDrop.ItemData it) => !it.m_equipped && it.m_shared.m_name == m_carry;
            if (!m_carrying)
            {
                if (!ChestUtil.IsUsableChest(m_from)) { DropSupply(); return false; }
                V.SetStatus($"fetching {m_carryWhat}");
                Go g = GoTo(m_from, m_from.transform.position, 2f, dt);
                if (g == Go.GaveUp) { Ignore(m_from, 120f); DropSupply(); return false; }
                if (g != Go.Arrived) return true;
                V.StopMoving();
                int took = TakeGoods(m_from, Same, m_carryN, moving: true); // to another chest here: nothing is used
                if (took <= 0) { DropSupply(); return true; }
                m_carrying = true;
                return true;
            }
            if (!ChestUtil.IsUsableChest(m_to)) m_to = ChestUtil.FindChestWithRoom(V.Center, V.Radius, V.Pack, Same, V.transform.position, skip: IsIgnored);
            if (m_to == null) { DropSupply(); return false; }
            V.SetStatus($"carrying {m_carryWhat}");
            Go g2 = GoTo(m_to, m_to.transform.position, 2f, dt);
            if (g2 == Go.GaveUp) { Ignore(m_to, 120f); m_to = null; return true; }
            if (g2 != Go.Arrived) return true;
            V.StopMoving();
            int n = ChestUtil.Deposit(m_to, V.Pack, Same);
            if (n > 0)
            {
                WorkLog.Add(V, "#errand", 1);
                Progress();
            }
            if (V.Pack.GetAllItems().Any(Same)) { m_to = null; return true; } // the rest somewhere with room
            GoodsDone();
            DropSupply();
            return true;
        }

        private static bool HasRoomFor(Container c, string shared, List<ItemDrop.ItemData> carrying)
        {
            if (!ChestUtil.IsUsableChest(c) || ChestLabels.IsDropOff(c) || (ChestLabels.On && ChestLabels.Fit(c, carrying) < 0)) return false;
            Inventory inv = c.GetInventory();
            return inv.HaveEmptySlot() || inv.GetAllItems().Any(it => it.m_shared.m_name == shared && it.m_stack < it.m_shared.m_maxStackSize);
        }

        /// <summary>One errand: what a crafter has had to fetch from elsewhere, to its building; else a full building's goods to the Storehouse.</summary>
        private bool PlanSupply(Settlement s)
        {
            Vector3 me = V.transform.position;
            // 1. Materials in
            foreach (Supplies.Want w in Supplies.For(V.Center))
            {
                List<Container> inside = s.ChestsIn(w.Role).Where(c => ChestUtil.IsUsableChest(c) && !ChestLabels.IsDropOff(c)).ToList();
                if (inside.Count == 0) continue;
                int there = inside.Sum(c => c.GetInventory().CountItems(w.Shared));
                if (there >= Supplies.Enough) continue;
                var set = new HashSet<Container>(inside);
                Container from = s.Chests().Where(c => !set.Contains(c) && ChestUtil.IsUsableChest(c) && !IsIgnored(c)
                        && c.GetInventory().CountItems(w.Shared) > 0)
                    .OrderBy(c => (s.BuildingOfChest(c)?.CurrentRole == RoleSign.Role.Storehouse ? 0f : 400f) + (c.transform.position - me).sqrMagnitude)
                    .FirstOrDefault();
                if (from == null) continue;
                ItemDrop.ItemData sample = from.GetInventory().GetAllItems().First(it => it.m_shared.m_name == w.Shared);
                var carrying = new List<ItemDrop.ItemData> { sample };
                Container to = inside.FirstOrDefault(c => !IsIgnored(c) && HasRoomFor(c, w.Shared, carrying));
                if (to == null) continue;
                m_from = from; m_to = to; m_carry = w.Shared; m_carrying = false;
                m_carryN = Mathf.Min(Supplies.Bring, Supplies.Enough * 2 - there);
                m_carryWhat = $"{Loc.Of(w.Shared)} to the {RoleSign.RoleName(w.Role)}";
                return true;
            }
            // 2. Goods out: a maker's building with every chest full sends its most plentiful thing nobody there needs.
            List<Container> store = s.ChestsIn(RoleSign.Role.Storehouse);
            if (store.Count == 0) return false;
            foreach (RoleSign.Role role in Makers)
            {
                List<Container> inside = s.ChestsIn(role).Where(c => ChestUtil.IsUsableChest(c) && !ChestLabels.IsDropOff(c)).ToList();
                if (inside.Count == 0 || inside.Any(c => c.GetInventory().HaveEmptySlot())) continue;
                var counts = new Dictionary<string, int>();
                var samples = new Dictionary<string, ItemDrop.ItemData>();
                foreach (Container c in inside)
                    foreach (ItemDrop.ItemData it in c.GetInventory().GetAllItems())
                    {
                        string sh = it.m_shared.m_name;
                        if (Supplies.Wanted(V.Center, role, sh) || ChestLabels.IsFor(c, it)) continue;
                        counts.TryGetValue(sh, out int had); counts[sh] = had + it.m_stack; samples[sh] = it;
                    }
                if (counts.Count == 0) continue;
                string pick = counts.OrderByDescending(kv => kv.Value).First().Key;
                var carrying = new List<ItemDrop.ItemData> { samples[pick] };
                Container to = store.FirstOrDefault(c => !IsIgnored(c) && HasRoomFor(c, pick, carrying));
                if (to == null) continue;
                Container full = inside.Where(c => !IsIgnored(c) && c.GetInventory().CountItems(pick) > 0).OrderBy(c => (c.transform.position - me).sqrMagnitude).FirstOrDefault();
                if (full == null) continue;
                m_from = full;
                m_to = to; m_carry = pick; m_carrying = false;
                m_carryN = samples[pick].m_shared.m_maxStackSize;
                m_carryWhat = $"{Loc.Of(pick)} to the Storehouse";
                return true;
            }
            return false;
        }

        private static readonly string[] Sayings =
        {
            "Need something fetched? I'm quick on my feet.",
            "Come by the Tavern tonight. I've a new tune.",
            "I'm saving my voice for the evening.",
        };

        // ---------- in the evening: music at the Tavern ----------

        /// <summary>
        /// Time to play: from an hour before the others stop work until the Bard's bedtime. Music is a Bard's work, and the
        /// day's errands only fill the time till then, so they drop everything for it: deliveries (what they carry waits
        /// till morning), meals, their tombstone, talks. Only danger, a friend who's down and your own orders come first.
        /// </summary>
        public static bool OnStage(Villager v)
        {
            if (!v.OnDuty(Villager.JobType.Bard) || TripOrders.Leaving(v) || v.CurrentMode != Villager.Mode.Work || !v.HasHome || Routine.PhaseOf(v) != Routine.Phase.Evening) return false;
            return CanPlay(v) && Tiers.Of(v) >= Tiers.Outpost && Settlement.For(v.Center, v.Radius).SignOf(RoleSign.Role.Tavern) != null;
        }

        /// <summary>Not in a fight, down or badly hurt, no raid on, and no other Bard leading.</summary>
        private static bool CanPlay(Villager v)
        {
            bool hurt = v.m_humanoid != null && v.m_humanoid.GetHealthPercentage() < 0.5f;
            return !v.InCombat && !v.IsDown && !hurt && !RaidAlarm.On(v.Center, v.Radius) && IsLeader(v);
        }

        /// <summary>
        /// From the evening routine: the Bard goes to a Tavern seat and plays. False when they can't or shouldn't
        /// (the raid alarm, a fight, badly hurt, no Tavern, another Bard already leading),
        /// so the evening goes on as usual.
        /// </summary>
        public static bool Perform(Villager v, float dt, out string status)
        {
            status = "";
            if (!v.IsRunHere || !v.HasHome) return false;
            if (!CanPlay(v)) { StopPlaying(v); return false; }
            Vector3? spot = Routine.TavernSpot(v, out string what, out Chair seat);
            if (spot == null) { StopPlaying(v); return false; }

            FurnitureWalk.Step step = seat == null || v.m_pose.On == seat ? FurnitureWalk.Step.There : v.m_furnWalk.Reach(v, seat, 1.8f, dt);
            if (step == FurnitureWalk.Step.Blocked) { Furniture.Skip(v, seat); seat = null; } // stands to play; another chair next time
            if (step == FurnitureWalk.Step.Walking || (seat == null && Vector3.Distance(v.transform.position, spot.Value) > 2.5f))
            {
                StopPlaying(v);
                if (v.m_pose.Active) v.m_pose.Release(true);
                if (step != FurnitureWalk.Step.Walking) v.MoveTo(spot.Value, 1.8f, dt);
                status = "evening: going to the Tavern to play";
                return true;
            }
            v.StopMoving();
            bool sitting = seat != null && v.m_pose.HoldChair(seat);
            if (!sitting) v.m_ai.LookAt(spot.Value);

            string song = v.Zdo.GetString(K_Song, "");
            double now = NowSeconds();
            double started = v.Zdo.GetLong(K_SongAt, 0L) / 1000.0;
            float len = v.Zdo.GetFloat(K_SongLen, 0f);
            string asked = v.Zdo.GetString(K_SongNow, "");
            if (asked.Length > 0)
            {
                v.Zdo.Set(K_SongNow, ""); // a player picked this one to play right away
                song = NextSong(v, now, asked);
            }
            else if (song.Length == 0 || now - started > len + 2.0)
            {
                List<string> queue = Queue(v);
                string next = null;
                if (queue.Count > 0) { next = queue[0]; queue.RemoveAt(0); v.Zdo.Set(K_SongQueue, string.Join(",", queue)); }
                song = NextSong(v, now, next);
            }
            status = $"evening: playing {TrackLabel(song)} at the Tavern";
            return true;
        }

        /// <summary>
        /// Picks a track from the config's list (a different one where it can), or plays the one a player picked
        /// (forced), and writes it on the Bard.
        /// </summary>
        private static string NextSong(Villager v, double now, string forced = null)
        {
            string last = v.Zdo.GetString(K_Song, "");
            string lastTrack = last.Split('#')[0];
            List<string> tracks = Tracks();
            List<string> other = tracks.Where(t => t != lastTrack).ToList();
            string track = !string.IsNullOrEmpty(forced) && (tracks.Contains(forced) || BardMusic.Known(forced)) ? forced
                : (other.Count > 0 ? other : tracks)[Random.Range(0, (other.Count > 0 ? other : tracks).Count)];
            int clips = BardMusic.ClipCount(track);
            int clip = clips > 0 ? Random.Range(0, clips) : 0;
            float len = BardMusic.ClipLength(track, clip);
            if (len <= 0f) len = 180f; // this PC has no sound for it: a song's worth of time, then the next
            string song = $"{track}#{clip}";
            v.Zdo.Set(K_Song, song);
            v.Zdo.Set(K_SongAt, (long)(now * 1000.0));
            v.Zdo.Set(K_SongLen, len);
            return song;
        }

        // ---------- the song picker ----------

        /// <summary>The tracks a Bard can play (the BardTracks setting).</summary>
        internal static List<string> Tracks()
        {
            List<string> tracks = (VillagerConfig.BardTracks.Value ?? "")
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).Where(t => t.Length > 0).Distinct().ToList();
            if (tracks.Count == 0) tracks.Add("home");
            return tracks;
        }

        /// <summary>The tracks waiting to be played next, oldest first.</summary>
        internal static List<string> Queue(Villager v) =>
            v == null || !v.IsValid ? new List<string>()
            : v.Zdo.GetString(K_SongQueue, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();

        /// <summary>The track a player picked to play right away, until the Bard starts it ("" when none).</summary>
        internal static string Asked(Villager v) => v == null || !v.IsValid ? "" : v.Zdo.GetString(K_SongNow, "");

        /// <summary>The Bard is playing right now.</summary>
        internal static bool Playing(Villager v) => v != null && v.IsValid && v.Zdo.GetString(K_Song, "").Length > 0;

        /// <summary>
        /// Whoever runs the Bard writes a player's pick: "now" plays it at once (or first thing when the music next
        /// starts), otherwise it joins the end of the queue. An empty track with now false clears the queue.
        /// </summary>
        internal static void RPC_Song(Villager v, string track, bool now)
        {
            if (v == null || !v.IsRunHere) return;
            track = (track ?? "").Trim();
            if (track.Length > 0 && !Tracks().Contains(track) && !BardMusic.Known(track)) return; // any track of the soundtrack
            if (now) { v.Zdo.Set(K_SongNow, track); return; }
            if (track.Length == 0) { v.Zdo.Set(K_SongQueue, ""); return; }
            List<string> queue = Queue(v);
            if (queue.Count >= QueueMax) return;
            queue.Add(track);
            v.Zdo.Set(K_SongQueue, string.Join(",", queue));
        }

        /// <summary>The Bard who plays for the settlement covering this spot (the leader, as IsLeader picks), if one is loaded.</summary>
        internal static Villager BardAt(Vector3 pos)
        {
            Villager best = null;
            foreach (Villager v in Villager.Instances)
            {
                if (!v || !v.IsValid || !v.Holds(Villager.JobType.Bard) || v.CurrentMode != Villager.Mode.Work || v.IsDown) continue;
                if (Vector3.Distance(v.Center, pos) > v.Radius + 5f) continue;
                if (IsLeader(v)) return v;
                if (best == null) best = v;
            }
            return best;
        }

        /// <summary>A track's name for the picker ("Home", "Evening").</summary>
        internal static string TrackTitle(string track)
        {
            track = (track ?? "").Trim();
            if (track.Length == 0) return "";
            return char.ToUpperInvariant(track[0]) + track.Substring(1).Replace('_', ' ');
        }

        /// <summary>The music stops (bedtime, a fight, the morning).</summary>
        public static void StopPlaying(Villager v)
        {
            if (v == null || !v.IsRunHere) return;
            if (v.Zdo.GetString(K_Song, "").Length > 0) v.Zdo.Set(K_Song, "");
        }

        /// <summary>Has the evening for music (a Bard by day alone only runs errands).</summary>
        private static bool Plays(Villager v) => v.Holds(Villager.JobType.Bard) && v.Shifts.Evening == ShiftRules.Bard;

        /// <summary>The Bard with the lowest id plays; any other Bards in the settlement listen.</summary>
        public static bool IsLeader(Villager v)
        {
            ZDOID me = v.Zdo.m_uid;
            foreach (Villager o in Requests.Around(v.Center, v.Radius))
            {
                if (o == v || o.CurrentMode != Villager.Mode.Work || !Plays(o) || o.IsDown) continue;
                ZDOID id = o.Zdo.m_uid;
                if (id.UserID < me.UserID || (id.UserID == me.UserID && id.ID < me.ID)) return false;
            }
            return true;
        }

        internal static double NowSeconds() => ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : Time.time;

        internal static string TrackLabel(string song)
        {
            string t = (song ?? "").Split('#')[0];
            switch (t)
            {
                case "home": return "a song of home";
                case "evening": return "an evening song";
                case "morning": return "a morning song";
                case "meadows": return "a song of the Meadows";
                case "": return "a song";
                default: return $"a {t} song";
            }
        }

    }
}
