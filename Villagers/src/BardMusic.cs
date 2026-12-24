using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Bard's music, played on each PC. The Bard's villager carries the song ("track#clip") and when it
    /// started; every PC that can hear it plays that clip from the game's own soundtrack on a sound source at the Bard, from
    /// the same point in the song, so everyone nearby hears the same thing. The game's own music is turned down while
    /// you can hear a Bard, and a playing Bard adds comfort nearby. Nothing here changes the world: it's sound and looks.
    /// </summary>
    internal static class BardMusic
    {
        private class Playing
        {
            public Villager Bard;
            public GameObject Go;
            public AudioSource Source;
            public string Song = "";
            public long At;
            public float Wanted; // the volume it goes to
        }

        private static readonly Dictionary<ZDOID, Playing> s_playing = new Dictionary<ZDOID, Playing>();
        private static float s_next;
        private static float s_heard; // the loudest Bard from here, 0 to 1

        // ---------- what the villagers see: who is playing (from the song on the Bard, not the sound) ----------

        internal static bool IsPlaying(Villager v) =>
            v && v.IsValid && v.Holds(Villager.JobType.Bard) && !v.IsDown && v.Zdo.GetString(BardJob.K_Song, "").Length > 0;

        /// <summary>The Bard playing for the settlement at this home, or null.</summary>
        public static Villager PlayingFor(Vector3 home) =>
            Requests.Around(home, SettlementBanner.RangeAt(home)).FirstOrDefault(IsPlaying);

        /// <summary>A Bard playing within this distance, or null.</summary>
        public static Villager PlayingNear(Vector3 pos, float range)
        {
            for (int i = 0; i < Villager.Instances.Count; i++)
            {
                Villager v = Villager.Instances[i];
                if (IsPlaying(v) && Vector3.Distance(v.transform.position, pos) <= range) return v;
            }
            return null;
        }

        // ---------- the game's soundtrack, read once ----------

        private static FieldInfo s_musicList, s_musicSource, s_name, s_clips, s_volume;
        private static bool s_logged;

        private static IEnumerable Tracks()
        {
            MusicMan mm = MusicMan.instance;
            if (mm == null) return null;
            if (s_musicList == null) s_musicList = AccessTools.Field(typeof(MusicMan), "m_music");
            return s_musicList?.GetValue(mm) as IEnumerable;
        }

        /// <summary>Every track of the game's soundtrack this PC has sound for, in the game's order (for the song picker).</summary>
        public static List<string> AllTracks()
        {
            var names = new List<string>();
            try
            {
                IEnumerable list = Tracks();
                if (list == null) return names;
                foreach (object t in list)
                {
                    if (t == null) continue;
                    if (s_name == null) Track(""); // finds the fields
                    string n = s_name?.GetValue(t) as string;
                    if (string.IsNullOrEmpty(n) || names.Contains(n)) continue;
                    AudioClip[] c = s_clips?.GetValue(t) as AudioClip[];
                    if (c != null && c.Any(x => x != null)) names.Add(n);
                }
            }
            catch (Exception e) { VLog.Once("bard-all-tracks", "Bard: could not list the soundtrack: " + e.Message); }
            return names;
        }

        /// <summary>A track the game has by that name; true where there's no music at all (a dedicated server).</summary>
        public static bool Known(string name)
        {
            IEnumerable list = Tracks();
            if (list == null) return true;
            return Track(name) != null;
        }

        private static object Track(string name)
        {
            IEnumerable list = Tracks();
            if (list == null) return null;
            foreach (object t in list)
            {
                if (t == null) continue;
                if (s_name == null)
                {
                    Type tt = t.GetType();
                    s_name = AccessTools.Field(tt, "m_name");
                    s_clips = AccessTools.Field(tt, "m_clips");
                    s_volume = AccessTools.Field(tt, "m_volume");
                }
                if (!s_logged) LogNames(list);
                if (s_name != null && (s_name.GetValue(t) as string) == name) return t;
            }
            return null;
        }

        private static void LogNames(IEnumerable list)
        {
            s_logged = true;
            try
            {
                var names = new List<string>();
                foreach (object t in list)
                {
                    if (t == null || s_name == null) continue;
                    AudioClip[] c = s_clips?.GetValue(t) as AudioClip[];
                    names.Add($"{s_name.GetValue(t)} ({(c != null ? c.Length : 0)})");
                }
                Plugin.Log.LogInfo($"Bard: the game's music tracks (for BardTracks): {string.Join(", ", names)}");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Bard: could not list the music tracks: {e.Message}"); }
        }

        private static AudioClip[] Clips(string track)
        {
            object t = Track(track);
            return t != null ? s_clips?.GetValue(t) as AudioClip[] : null;
        }

        /// <summary>How many clips a track has on this PC (0 with no sound, as on a dedicated server).</summary>
        public static int ClipCount(string track)
        {
            try { AudioClip[] c = Clips(track); return c != null ? c.Count(x => x != null) : 0; }
            catch { return 0; }
        }

        /// <summary>A clip's length in seconds, or 0 when this PC doesn't have it.</summary>
        public static float ClipLength(string track, int clip)
        {
            try
            {
                AudioClip c = Clip(track, clip);
                return c != null ? c.length : 0f;
            }
            catch { return 0f; }
        }

        private static AudioClip Clip(string track, int clip)
        {
            AudioClip[] all = Clips(track);
            if (all == null) return null;
            AudioClip[] real = all.Where(x => x != null).ToArray();
            return real.Length == 0 ? null : real[Mathf.Abs(clip) % real.Length];
        }

        private static float TrackVolume(string track)
        {
            try
            {
                object t = Track(track);
                if (t != null && s_volume != null && s_volume.GetValue(t) is float f) return f;
            }
            catch { }
            return 1f;
        }

        private static AudioSource GameMusic()
        {
            MusicMan mm = MusicMan.instance;
            if (mm == null) return null;
            if (s_musicSource == null) s_musicSource = AccessTools.Field(typeof(MusicMan), "m_musicSource");
            return s_musicSource?.GetValue(mm) as AudioSource;
        }

        // ---------- on this PC: the sound at each Bard ----------

        /// <summary>From Plugin.Update, for the local player: starts, syncs and stops the Bards' music twice a second.</summary>
        public static void Tick(Player p)
        {
            foreach (Playing pl in s_playing.Values) // evenly, as you walk nearer or away
                if (pl.Source != null) pl.Source.volume = Mathf.MoveTowards(pl.Source.volume, pl.Wanted, Time.deltaTime);
            if (Time.time < s_next) return;
            s_next = Time.time + 0.5f;
            BardLyre.Tick(p); // what they play it on
            try
            {
                Vector3 me = p.transform.position;
                float heard = 0f;
                var seen = new HashSet<ZDOID>();
                for (int i = 0; i < Villager.Instances.Count; i++)
                {
                    Villager v = Villager.Instances[i];
                    if (!IsPlaying(v)) continue;
                    float loud = LoudnessAt(v, me);
                    if (loud <= 0f) continue;
                    seen.Add(v.Zdo.m_uid);
                    Sync(v, loud);
                    if (s_playing.TryGetValue(v.Zdo.m_uid, out Playing pl) && pl.Source != null && pl.Source.isPlaying) heard = Mathf.Max(heard, loud);
                }
                foreach (ZDOID id in s_playing.Keys.Where(k => !seen.Contains(k)).ToList()) Stop(id);
                s_heard = heard;
            }
            catch (Exception e)
            {
                s_next = Time.time + 10f;
                Plugin.Log.LogWarning($"Bard music: {e.Message}");
            }
        }

        private static float LoudnessAt(Villager bard, Vector3 me)
        {
            SettlementBanner stone = SettlementBanner.FindAtHome(bard.HomePos);
            Vector3 middle = stone != null ? stone.transform.position : bard.Center;
            float toEdge = (stone != null ? stone.Range : bard.Radius) - Geo.FlatLen(me - middle);
            return MusicRules.Loudness(Vector3.Distance(bard.transform.position, me), Mathf.Max(5f, VillagerConfig.BardFullWithin.Value), toEdge);
        }

        private static void Sync(Villager v, float loud)
        {
            ZDOID id = v.Zdo.m_uid;
            string song = v.Zdo.GetString(BardJob.K_Song, "");
            long at = v.Zdo.GetLong(BardJob.K_SongAt, 0L);
            if (!s_playing.TryGetValue(id, out Playing pl) || pl.Go == null)
            {
                var go = new GameObject("vlg_bard_music");
                go.transform.SetParent(v.transform, false);
                go.transform.localPosition = Vector3.up * 1.2f;
                AudioSource src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 5000f; // only the direction is the game's; how loud is ours (LoudnessAt)
                src.maxDistance = 10000f;
                src.volume = 0f;
                src.dopplerLevel = 0f;
                AudioSource music = GameMusic();
                if (music != null) src.outputAudioMixerGroup = music.outputAudioMixerGroup; // follows the game's music volume
                pl = new Playing { Bard = v, Go = go, Source = src };
                s_playing[id] = pl;
            }
            string track = song.Split('#')[0];
            pl.Wanted = Mathf.Clamp01(VillagerConfig.BardVolume.Value) * TrackVolume(track) * loud;
            if (pl.Song == song && pl.At == at) return;

            pl.Song = song;
            pl.At = at;
            pl.Source.Stop();
            int clip = 0;
            string[] f = song.Split('#');
            if (f.Length > 1) int.TryParse(f[1], out clip);
            AudioClip c = Clip(track, clip);
            if (c == null)
            {
                return;
            }
            double elapsed = BardJob.NowSeconds() - at / 1000.0;
            if (elapsed < 0) elapsed = 0;
            if (elapsed >= c.length - 0.5f) return; // this song is over; the Bard picks the next one
            pl.Source.clip = c;
            pl.Source.time = (float)elapsed;
            pl.Source.Play();
        }

        private static void Stop(ZDOID id)
        {
            if (s_playing.TryGetValue(id, out Playing pl))
            {
                if (pl.Source != null) pl.Source.Stop();
                if (pl.Go != null) UnityEngine.Object.Destroy(pl.Go);
            }
            s_playing.Remove(id);
        }

        internal static void ResetWorld()
        {
            foreach (ZDOID id in s_playing.Keys.ToList()) Stop(id);
            BardLyre.ResetWorld();
            s_heard = 0f;
        }

        // ---------- the game's own music, turned down while a Bard plays ----------

        private static float s_natural = 1f, s_lastSet = -1f;
        private static bool s_ducked;

        private static void AfterMusicUpdate()
        {
            try
            {
                AudioSource s = GameMusic();
                if (s == null) return;
                float duck = Mathf.Lerp(1f, Mathf.Clamp01(VillagerConfig.BardMusicDuck.Value), s_heard); // comes back as the Bard fades
                if (duck < 0.999f)
                {
                    // The game sets the volume itself while fading; anything other than what we set last is its own value.
                    if (!s_ducked || Mathf.Abs(s.volume - s_lastSet) > 0.0001f) s_natural = s.volume;
                    s_lastSet = s_natural * duck;
                    s.volume = s_lastSet;
                    s_ducked = true;
                }
                else if (s_ducked)
                {
                    if (Mathf.Abs(s.volume - s_lastSet) <= 0.0001f) s.volume = s_natural;
                    s_ducked = false;
                    s_lastSet = -1f;
                }
            }
            catch { }
        }

        // ---------- comfort near a playing Bard ----------

        private static void AfterComfort(object[] __args, ref int __result)
        {
            try
            {
                int add = VillagerConfig.BardComfort.Value;
                if (add <= 0 || __args == null) return;
                Vector3? pos = null;
                foreach (object a in __args)
                {
                    if (a is Vector3 v3) { pos = v3; break; }
                    if (a is Player pl && pl != null) { pos = pl.transform.position; break; }
                }
                if (pos != null && PlayingNear(pos.Value, 15f) != null) __result += add;
            }
            catch { }
        }

        /// <summary>From Plugin.Awake. Each part is skipped (with a warning) when this game version lacks it.</summary>
        public static void Patch(Harmony h)
        {
            try
            {
                MethodInfo upd = AccessTools.Method(typeof(MusicMan), "Update") ?? AccessTools.Method(typeof(MusicMan), "UpdateMusic");
                if (upd != null) h.Patch(upd, postfix: new HarmonyMethod(typeof(BardMusic), nameof(AfterMusicUpdate)));
                else Plugin.Log.LogWarning("Bard: MusicMan.Update not found; the game's music won't be turned down for the Bard");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Bard: could not patch the game's music ({e.Message}); it won't be turned down for the Bard"); }
            try
            {
                MethodInfo comfort = AccessTools.Method(typeof(SE_Rested), "CalculateComfortLevel", new[] { typeof(bool), typeof(Vector3) })
                    ?? AccessTools.Method(typeof(SE_Rested), "CalculateComfortLevel", new[] { typeof(Player) });
                if (comfort != null) h.Patch(comfort, postfix: new HarmonyMethod(typeof(BardMusic), nameof(AfterComfort)));
                else Plugin.Log.LogWarning("Bard: SE_Rested.CalculateComfortLevel not found; a Bard adds no comfort");
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Bard: could not patch comfort ({e.Message}); a Bard adds no comfort"); }
        }
    }
}
