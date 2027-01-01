using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Bard's songs, as a tab of the Tavern's sign and as a window of its own: every track of the game's soundtrack,
    /// to play now or after this one. The pick and the queue live on the Bard, so everyone sees and hears the same.
    /// </summary>
    internal static class SongParts
    {
        private static List<string> Tracks()
        {
            List<string> all = BardMusic.AllTracks();
            return all.Count > 0 ? all : BardJob.Tracks(); // no sound on this PC: the config's list
        }

        public static void Fill(Page page, Villager bard, string pick, Action<string> choose, Func<string, bool> finds)
        {
            Parts b = page.Body, f = page.Foot;
            if (bard == null || !bard.IsValid)
            {
                b.Head(VillagerIcons.Job(Villager.JobType.Bard), "No Bard", "");
                b.Text("Make someone a Bard");
                b.More(Tree.On ? Tree.Says("bard") : $"Bards open at {Tiers.Name(Tiers.JobTier(Villager.JobType.Bard))}");
                return;
            }
            page.Find = "Find a song";
            string playing = bard.Zdo.GetString(BardJob.K_Song, "").Split('#')[0], asked = BardJob.Asked(bard);
            List<string> queue = BardJob.Queue(bard), all = Tracks(), next = new List<string>();
            if (asked.Length > 0) next.Add(asked);
            next.AddRange(queue);
            List<string> shown = all.Where(t => finds(BardJob.TrackTitle(t))).OrderBy(BardJob.TrackTitle, StringComparer.CurrentCulture).ToList();
            string at = shown.Contains(pick) ? pick : shown.Contains(playing) ? playing : shown.FirstOrDefault();
            if (at != pick) choose(at);
            Sprite note = VillagerIcons.Job(Villager.JobType.Bard);
            if (playing.Length > 0 && finds(BardJob.TrackTitle(playing))) { page.Left.Cap("Now"); page.Left.Row(note, BardJob.TrackTitle(playing), "", "", at == playing, () => choose(playing)); }
            if (next.Count > 0)
            {
                page.Left.Cap("Next");
                for (int i = 0; i < next.Count; i++) { string t = next[i]; page.Left.Row(note, BardJob.TrackTitle(t), "", (i + 1).ToString(), false, () => choose(t)); }
            }
            page.Left.Cap("All songs");
            foreach (string x in shown) { string t = x; if (t != playing) page.Left.Row(note, BardJob.TrackTitle(t), "", "", at == t, () => choose(t)); }
            if (shown.Count == 0) page.Left.Text("No match", true);
            if (at == null) return;

            string name = BardJob.TrackTitle(at);
            b.Head(note, name, at == playing ? "Playing" : at == asked ? "Plays next" : queue.Contains(at) ? "Queued" : "");
            b.More("Plays dusk to bedtime");
            b.Fact("Next", next.Count > 0 ? BardJob.TrackTitle(next[0]) : "Their pick");
            f.Big("Play now", () =>
            {
                bard.RequestSong(at, true);
                Say(BardJob.Playing(bard) ? $"Now: {name}" : "Plays first tonight");
            }, at != playing);
            f.Small(queue.Count >= BardJob.QueueMax ? "Queue full" : "Queue", () => { bard.RequestSong(at, false); Say($"Next: {name}"); }, queue.Count < BardJob.QueueMax);
            if (queue.Count > 0) f.Small("Clear", () => bard.RequestSong("", false));
        }

        private static void Say(string s) => Player.m_localPlayer?.Message(MessageHud.MessageType.TopLeft, s);
    }

    /// <summary>The songs on their own, opened from the Bard or the settlement stone.</summary>
    internal class SongWindow : KitWindow<SongWindow>
    {
        private Villager m_bard;
        private Vector3 m_from;
        private float m_reach;
        private string m_pick;

        /// <summary>It stays open within 'reach' of where it was opened, or near the Bard.</summary>
        public static bool Open(Villager bard, Vector3 from, float reach = 30f)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return false;
            if (bard == null || !bard.IsValid)
            {
                p.Message(MessageHud.MessageType.Center, Tree.On ? "No Bard here" : $"No Bard. Bards open at {Tiers.Name(Tiers.JobTier(Villager.JobType.Bard))}");
                return false;
            }
            return Open("VLG_Songs", "song list", false, w => { w.m_bard = bard; w.m_from = from; w.m_reach = reach; }) != null;
        }

        public static bool OpenAtStone(SettlementBanner stone)
        {
            if (stone == null) return false;
            Vector3 at = stone.transform.position;
            return Open(BardJob.BardAt(at), at, stone.Range + 30f); // as far as the settlement's window itself
        }

        /// <summary>"Ulf is playing Evening, next: Home", for the settlement stone.</summary>
        internal static string Now(Villager bard)
        {
            if (bard == null || !bard.IsValid) return "No Bard";
            string song = bard.Zdo.GetString(BardJob.K_Song, ""), asked = BardJob.Asked(bard);
            string line = song.Length > 0 ? $"Playing {BardJob.TrackTitle(song.Split('#')[0])}" : "Not playing";
            List<string> queue = BardJob.Queue(bard);
            string next = asked.Length > 0 ? asked : queue.Count > 0 ? queue[0] : "";
            return next.Length > 0 ? $"{line}, next: {BardJob.TrackTitle(next)}" : line;
        }

        protected override bool StillWanted(Player p) =>
            m_bard != null && m_bard.IsValid && (Vector3.Distance(p.transform.position, m_from) < m_reach || Vector3.Distance(p.transform.position, m_bard.transform.position) < 30f);

        protected override void Describe(Page page)
        {
            page.Icon = VillagerIcons.Job(Villager.JobType.Bard);
            page.Title = $"{m_bard.VName}'s songs";
            page.Sub = Now(m_bard);
            SongParts.Fill(page, m_bard, m_pick, x => m_pick = x, Finds);
            page.PickId = m_pick ?? "";
        }
    }
}
