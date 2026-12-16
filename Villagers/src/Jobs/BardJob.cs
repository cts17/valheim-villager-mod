using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Villagers
{
    /// <summary>
    /// 0.119.0: the Bard. By day they run errands for everyone: a meal, a mead or a piece of gear that someone has asked
    /// for is fetched from the chests and taken to them (the Cook, Brewer, Blacksmith and Tanner can stay at their work).
    /// In the evening they take a seat in the Tavern and play the game's own music there, heard by everyone nearby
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

        /// <summary>True when this settlement has a Bard at work.</summary>
        public static bool Present(Vector3 center, float radius) =>
            Requests.Around(center, radius).Any(v => v.CurrentMode == Villager.Mode.Work && v.Job == Villager.JobType.Bard && !v.IsDown);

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

            if (Routine.TavernSpot(V, out _) == null) { Idle("no errands to run (and no Tavern to wait in)", dt); return; }
            Idle("waiting at the Tavern for errands", dt);
            if (V.IsRunHere && Time.time > m_waitSay && Players.AnyWithin(V.transform.position, 8f))
            {
                m_waitSay = Time.time + Random.Range(120f, 240f);
                if (Random.value < 0.3f) Speech.Say(V, Sayings[Random.Range(0, Sayings.Length)]);
            }
        }

        protected override void Delivered(int n) { if (n > 0) WorkLog.Add(V, "#errand", 1); }

        private static readonly string[] Sayings =
        {
            "Need something fetched? I'm quick on my feet.",
            "Come by the Tavern tonight. I've a new tune.",
            "I'm saving my voice for the evening.",
        };

        // ---------- in the evening: music at the Tavern ----------

        private static readonly Dictionary<ZDOID, float> s_heardAt = new Dictionary<ZDOID, float>();

        /// <summary>
        /// From the evening routine: the Bard goes to a Tavern seat and plays. False when they can't or shouldn't
        /// (the raid alarm, a fight, badly hurt, nobody around for a minute, no Tavern, another Bard already leading),
        /// so the evening goes on as usual.
        /// </summary>
        public static bool Perform(Villager v, float dt, out string status)
        {
            status = "";
            if (!v.IsRunHere || !v.HasHome) return false;
            bool hurt = v.m_humanoid != null && v.m_humanoid.GetHealthPercentage() < 0.5f;
            if (v.InCombat || v.IsDown || hurt || RaidAlarm.On(v.Center, v.Radius) || !IsLeader(v)) { StopPlaying(v); return false; }
            Vector3? spot = Routine.TavernSpot(v, out string what, out Chair seat);
            if (spot == null) { StopPlaying(v); return false; }

            // Someone to play for: a player, or another villager, within 20 m in the last minute.
            ZDOID id = v.Zdo.m_uid;
            bool heard = Players.AnyWithin(spot.Value, 20f) || Requests.Around(v.Center, v.Radius).Any(o => o != v && !o.IsDown && Vector3.Distance(o.transform.position, spot.Value) < 20f);
            if (heard || !s_heardAt.ContainsKey(id)) s_heardAt[id] = Time.time;
            if (Time.time - s_heardAt[id] > 60f) { StopPlaying(v); return false; }

            if ((seat == null || v.m_pose.On != seat) && Vector3.Distance(v.transform.position, spot.Value) > 2.5f)
            {
                StopPlaying(v);
                if (v.m_pose.Active) v.m_pose.Release(true);
                v.MoveTo(spot.Value, 1.8f, dt);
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
            if (song.Length == 0 || now - started > len + 2.0) song = NextSong(v, now);
            status = $"evening: playing {TrackLabel(song)} at the Tavern";
            return true;
        }

        /// <summary>Picks a track from the config's list (a different one where it can) and writes it on the Bard.</summary>
        private static string NextSong(Villager v, double now)
        {
            string last = v.Zdo.GetString(K_Song, "");
            string lastTrack = last.Split('#')[0];
            List<string> tracks = (VillagerConfig.BardTracks.Value ?? "")
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).Where(t => t.Length > 0).ToList();
            if (tracks.Count == 0) tracks.Add("home");
            List<string> other = tracks.Where(t => t != lastTrack).ToList();
            string track = (other.Count > 0 ? other : tracks)[Random.Range(0, (other.Count > 0 ? other : tracks).Count)];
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

        /// <summary>The music stops (bedtime, a fight, the morning).</summary>
        public static void StopPlaying(Villager v)
        {
            if (v == null || !v.IsRunHere) return;
            if (v.Zdo.GetString(K_Song, "").Length > 0) v.Zdo.Set(K_Song, "");
        }

        /// <summary>The Bard with the lowest id plays; any other Bards in the settlement listen.</summary>
        public static bool IsLeader(Villager v)
        {
            ZDOID me = v.Zdo.m_uid;
            foreach (Villager o in Requests.Around(v.Center, v.Radius))
            {
                if (o == v || o.CurrentMode != Villager.Mode.Work || o.Job != Villager.JobType.Bard || o.IsDown) continue;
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

        internal static void ResetWorld() => s_heardAt.Clear();
    }
}
