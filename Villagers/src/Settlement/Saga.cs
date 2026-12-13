using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.70.0: each settlement's saga, the Saga tab of its panel: raids it held off, villagers who fell, quests done,
    /// levels reached, newcomers, bynames earned and bosses slain, newest first, with the game day.
    ///
    /// Kept on the settlement stone (vlg_saga, at most SagaMax entries) and written only by the game that holds the
    /// stone: others send it their lines. Raids and boss news are watched by that game too, so each is told once.
    /// Our own code; the idea of a settlement chronicle is common to colony games.
    /// </summary>
    internal static class Saga
    {
        internal const string Rpc = "VLG_Saga";
        private static readonly int K_Saga = "vlg_saga".GetStableHashCode();
        private static readonly int K_Bosses = "vlg_sagaboss".GetStableHashCode();

        public struct Entry { public int Day; public string Text; }

        private class Raid { public bool On; public float Start; public string What; public readonly HashSet<Villager> Present = new HashSet<Villager>(); }
        private static readonly Dictionary<SettlementBanner, Raid> s_raids = new Dictionary<SettlementBanner, Raid>();
        private static float s_at;

        private static readonly string[] BossKeys = { "defeated_eikthyr", "defeated_gdking", "defeated_bonemass", "defeated_dragon", "defeated_goblinking", "defeated_queen", "defeated_fader" };
        private static readonly string[] BossNames = { "Eikthyr", "The Elder", "Bonemass", "Moder", "Yagluth", "The Queen", "Fader" };

        internal static void ResetWorld() { s_raids.Clear(); s_at = 0f; }

        private static int Today => EnvMan.instance != null ? EnvMan.instance.GetDay() : 0;

        /// <summary>A line for the saga of the settlement covering this spot (any game; the stone's game writes it).</summary>
        internal static void Note(Vector3 pos, string text)
        {
            if (!VillagerConfig.Saga.Value || string.IsNullOrEmpty(text)) return;
            SettlementBanner b = SettlementBanner.FindCovering(pos);
            if (b == null || b.NView == null || !b.NView.IsValid()) return;
            if (b.NView.IsOwner()) Append(b, text);
            else b.NView.InvokeRPC(Rpc, text);
        }

        internal static void RPC_Note(SettlementBanner b, string text)
        {
            if (b != null && b.NView != null && b.NView.IsValid() && b.NView.IsOwner()) Append(b, text);
        }

        private static void Append(SettlementBanner b, string text)
        {
            ZDO z = b.NView.GetZDO();
            string line = Today + "|" + text.Replace('\n', ' ').Replace('|', '/');
            string old = z.GetString(K_Saga, "");
            List<string> lines = old.Length == 0 ? new List<string>() : old.Split('\n').ToList();
            lines.Add(line);
            int max = Mathf.Clamp(VillagerConfig.SagaMax.Value, 10, 500);
            if (lines.Count > max) lines.RemoveRange(0, lines.Count - max);
            z.Set(K_Saga, string.Join("\n", lines));
        }

        /// <summary>Oldest first.</summary>
        internal static List<Entry> Entries(SettlementBanner b)
        {
            var list = new List<Entry>();
            if (b == null || b.NView == null || !b.NView.IsValid()) return list;
            foreach (string s in b.NView.GetZDO().GetString(K_Saga, "").Split('\n'))
            {
                int bar = s.IndexOf('|');
                if (bar <= 0 || !int.TryParse(s.Substring(0, bar), out int day)) continue;
                list.Add(new Entry { Day = day, Text = s.Substring(bar + 1) });
            }
            return list;
        }

        /// <summary>For the Saga tab: newest first, with the bynames of the villagers here at the top.</summary>
        internal static string Text(SettlementBanner b, out string summary)
        {
            List<Entry> all = Entries(b);
            summary = all.Count == 0 ? "" : $"{all.Count} entries, from day {all[0].Day}";
            var sb = new StringBuilder();
            if (b != null)
            {
                var named = Villager.Instances.Where(v => v && v.IsValid && v.HasHome && Vector3.Distance(v.HomePos, b.transform.position) < 1f
                    && !string.IsNullOrEmpty(v.Byname)).Select(v => v.FullName).OrderBy(n => n).ToList();
                if (named.Count > 0) sb.Append("<color=#ffb75c>Known as:</color> ").Append(string.Join(", ", named)).Append("\n\n");
            }
            if (all.Count == 0) sb.Append("<color=#bbbbbb>Nothing has happened here worth telling yet. Raids, deaths, quests, new levels, newcomers and slain bosses are written here.</color>");
            for (int i = all.Count - 1; i >= 0; i--)
                sb.Append("<color=#bbbbbb>Day ").Append(all[i].Day).Append("</color>   ").Append(all[i].Text).Append('\n');
            return sb.ToString();
        }

        /// <summary>The newest entries within 'days' days (for chatter).</summary>
        internal static List<Entry> Recent(SettlementBanner b, int days)
        {
            int today = Today;
            return Entries(b).Where(e => today - e.Day <= days).ToList();
        }

        // ---------- watching: raids and bosses, on the game that holds each stone ----------

        internal static void Tick()
        {
            if (Time.time < s_at) return;
            s_at = Time.time + 5f;
            if (!VillagerConfig.Saga.Value || EnvMan.instance == null) return;
            foreach (SettlementBanner b in SettlementBanner.All)
            {
                if (b == null || b.NView == null || !b.NView.IsValid() || !b.NView.IsOwner()) continue;
                try { WatchRaid(b); WatchBosses(b); }
                catch (Exception e) { VLog.Once("saga-watch", "Couldn't keep a settlement's saga: " + e.Message); }
            }
            foreach (SettlementBanner gone in s_raids.Keys.Where(k => k == null).ToList()) s_raids.Remove(gone);
        }

        private static void WatchRaid(SettlementBanner b)
        {
            Vector3 c = b.transform.position;
            float r = SettlementBanner.Radius;
            bool on = !b.ManualAlarm && RaidAlarm.On(c, r);
            if (!s_raids.TryGetValue(b, out Raid raid)) s_raids[b] = raid = new Raid();
            if (on)
            {
                if (!raid.On)
                {
                    raid.On = true;
                    raid.Start = Time.time;
                    raid.Present.Clear();
                    raid.What = Attackers(c, r + 10f);
                }
                foreach (Villager v in People(c))
                    if (Vector3.Distance(v.transform.position, c) < r + 10f) raid.Present.Add(v);
                return;
            }
            if (!raid.On) return;
            raid.On = false;
            float minutes = (Time.time - raid.Start) / 60f;
            if (Time.time - raid.Start < 20f) return; // a passing wolf, not a raid
            var stood = raid.Present.Where(v => v != null && v.IsValid && !v.m_humanoid.IsDead()).ToList();
            Append(b, $"A raid{(string.IsNullOrEmpty(raid.What) ? "" : " of " + raid.What)} was held off after {Mathf.Max(1f, minutes):0} minute{(minutes < 1.5f ? "" : "s")}" +
                      (stood.Count > 0 ? $"; {stood.Count} villager{(stood.Count == 1 ? "" : "s")} stood through it" : ""));
            foreach (Villager v in stood) v.m_nview.InvokeRPC(Bynames.RaidedRpc);
        }

        private static IEnumerable<Villager> People(Vector3 home) =>
            Villager.Instances.Where(v => v && v.IsValid && v.CurrentMode == Villager.Mode.Work && v.HasHome && Vector3.Distance(v.HomePos, home) < 1f);

        /// <summary>"7 Greydwarfs and others": the most common enemy about.</summary>
        private static string Attackers(Vector3 c, float r)
        {
            var counts = new Dictionary<string, int>();
            int total = 0;
            foreach (Character ch in Character.GetAllCharacters())
            {
                if (ch == null || ch.IsPlayer() || ch.IsTamed() || ch.IsDead() || ch.GetComponent<Villager>() != null) continue;
                if (!(ch.GetBaseAI() is MonsterAI) || ch.GetFaction() == Character.Faction.Players) continue;
                if (Vector3.Distance(ch.transform.position, c) > r) continue;
                string n = Localization.instance.Localize(ch.m_name);
                counts[n] = (counts.TryGetValue(n, out int k) ? k : 0) + 1;
                total++;
            }
            if (total == 0) return "";
            var top = counts.OrderByDescending(kv => kv.Value).First();
            return $"{top.Value} {top.Key}{(top.Value == 1 ? "" : "s")}{(total > top.Value ? " and others" : "")}";
        }

        private static void WatchBosses(SettlementBanner b)
        {
            if (ZoneSystem.instance == null) return;
            ZDO z = b.NView.GetZDO();
            string had = z.GetString(K_Bosses, null);
            var now = new List<string>();
            for (int i = 0; i < BossKeys.Length; i++) if (ZoneSystem.instance.GetGlobalKey(BossKeys[i])) now.Add(BossKeys[i]);
            string joined = string.Join(",", now);
            if (had == null) { z.Set(K_Bosses, joined); return; } // a new saga: what was slain before isn't news
            if (had == joined) return;
            var before = new HashSet<string>(had.Split(','));
            for (int i = 0; i < BossKeys.Length; i++)
                if (now.Contains(BossKeys[i]) && !before.Contains(BossKeys[i])) Append(b, $"Word came that {BossNames[i]} has been slain");
            z.Set(K_Bosses, joined);
        }

        internal static string BossOf(string sagaText)
        {
            foreach (string n in BossNames) if (sagaText.Contains(n + " has been slain")) return n;
            return null;
        }
    }

    /// <summary>
    /// 0.70.0: bynames. A villager earns one name to go after theirs, kept for good:
    ///   "the Unbroken"   after standing through BynameRaids (3) raids at home;
    ///   "the Slayer"     after 100 kills;
    ///   a job's name     after BynameHours (3) hours at work in one job: "the Woodsman", "the Delver"...
    /// Shown on their hover text, the panels and the saga. Counted on the game that runs them, kept on the villager.
    /// </summary>
    internal static class Bynames
    {
        internal const string RaidedRpc = "VLG_Raided";
        internal static readonly int K_Byname = "vlg_byname".GetStableHashCode();
        private static readonly int K_Raids = "vlg_raids".GetStableHashCode();
        private static readonly int[] K_JobSec = new int[32];

        static Bynames()
        {
            for (int i = 0; i < K_JobSec.Length; i++) K_JobSec[i] = ("vlg_jobsec" + i).GetStableHashCode();
        }

        public static int Raids(Villager v) => v.IsValid ? v.Zdo.GetInt(K_Raids, 0) : 0;
        public static float JobHours(Villager v, Villager.JobType j) =>
            v.IsValid && (int)j >= 0 && (int)j < K_JobSec.Length ? v.Zdo.GetFloat(K_JobSec[(int)j], 0f) / 3600f : 0f;

        internal static void RPC_Raided(Villager v)
        {
            if (!v.IsValid || !v.m_nview.IsOwner()) return;
            v.Zdo.Set(K_Raids, Raids(v) + 1);
            Check(v);
        }

        /// <summary>Every 10 s from the villager's update, on the game that runs them: time at work counts toward a job's byname.</summary>
        internal static void Tick(Villager v, bool working, float seconds)
        {
            if (!v.IsRunHere || v.CurrentMode != Villager.Mode.Work) return;
            int j = (int)v.ActiveJob;
            if (working && j >= 0 && j < K_JobSec.Length) v.Zdo.Set(K_JobSec[j], v.Zdo.GetFloat(K_JobSec[j], 0f) + seconds);
            Check(v);
        }

        private static void Check(Villager v)
        {
            if (!VillagerConfig.Bynames.Value || !string.IsNullOrEmpty(v.Byname)) return;
            string name = null, why = null;
            if (Raids(v) >= VillagerConfig.BynameRaids.Value) { name = "the Unbroken"; why = $"for standing through {Raids(v)} raids"; }
            else if (WorkLog.Count(v, "#kill") >= 100) { name = "the Slayer"; why = "for a hundred kills"; }
            else
            {
                float need = Mathf.Max(0.1f, VillagerConfig.BynameHours.Value);
                for (int j = 0; j < Villager.JobCount && name == null; j++)
                    if (JobHours(v, (Villager.JobType)j) >= need) { name = ForJob((Villager.JobType)j); why = $"for long service as a {Villager.JobName((Villager.JobType)j).ToLowerInvariant()}"; }
            }
            if (name == null) return;
            v.Zdo.Set(K_Byname, name);
            Speech.Say(v, $"They're calling me {v.VName} {name} now!");
            Saga.Note(v.HasHome ? v.HomePos : v.transform.position, $"{v.VName} became known as {v.VName} {name}, {why}");
            Player local = Player.m_localPlayer;
            if (local != null && local.GetPlayerID() == v.OwnerId) local.Message(MessageHud.MessageType.TopLeft, $"{v.VName} is now known as {v.VName} {name}");
        }

        public static string ForJob(Villager.JobType j)
        {
            switch (j)
            {
                case Villager.JobType.Woodcutter: return "the Woodsman";
                case Villager.JobType.Miner: return "the Delver";
                case Villager.JobType.Gatherer: return "the Forager";
                case Villager.JobType.Stoker: return "the Fire-keeper";
                case Villager.JobType.Trader: return "the Shrewd";
                case Villager.JobType.Farmer: return "the Sower";
                case Villager.JobType.Cook: return "the Hearth-cook";
                case Villager.JobType.Repairer: return "the Mender";
                case Villager.JobType.Blacksmith: return "the Smith";
                case Villager.JobType.Hunter: return "the Tracker";
                case Villager.JobType.Fisher: return "the Netcaster";
                case Villager.JobType.Keeper: return "the Herdsman";
                case Villager.JobType.Brewer: return "the Mead-maker";
                case Villager.JobType.Steward: return "the Steward";
                case Villager.JobType.Healer: return "the Kind-handed";
                default: return "the Watchful";
            }
        }
    }
}
