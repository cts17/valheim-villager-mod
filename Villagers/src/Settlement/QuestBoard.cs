using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The quest board (0.60.0; per player since 0.60.2; progression, daily quests and abandoning since 0.60.3).
    /// Built inside a settlement, it offers each player their own quests, of two kinds:
    ///   hunt:    kill N of a creature. Kills from the moment the quest was offered count.
    ///   trophy:  hand over N of a creature's trophies. E hands them over; handed-over trophies are destroyed.
    /// Quests follow the player's own progression: the biome of the last boss that player beat and the next one (Elder
    /// beaten: the Black Forest and the Swamp). With no boss beaten, the Meadows only. A boss counts as beaten when the game
    /// gave the player its defeat key (everyone near a boss when it dies gets it) or the player has had its trophy.
    /// A player is offered QuestsPerDay new quests the first time they look and again each game day, up to QuestBoardMax;
    /// when the list is full, the oldest quests with no progress make room. A finished quest leaves the list.
    /// Abandoning (QuestAbandonKey twice on the board) removes the picked quest for half the reward: half of QuestCoins
    /// from the player into a settlement chest, and the settlement's workers lose half of QuestHappiness.
    /// Each player's quests and progress are kept on their own character (Player.m_customData, saved with it), one entry per
    /// board, so players never share or overwrite each other's quests. Only that player's game reads or writes them; the
    /// board itself stores nothing but its face text.
    /// Finishing one cheers up every worker in the settlement (QuestHappiness) and teaches them a little (QuestXp), and
    /// can pay the player coins from the settlement's chests (QuestCoins, 0 by default). Shift+E picks the next quest; E
    /// acts on the picked one.
    /// The creatures come from a built-in list per biome plus the hiring file's slay lines (and its trophy fetch lines);
    /// a creature or trophy this game doesn't have is skipped. Idea from Vikings for Hire's quest board; our own code.
    /// </summary>
    public class QuestBoard : MonoBehaviour // hover and E come through the game sign (RoleSign.cs patches)
    {
        public const string PrefabName = "VLG_QuestBoard";
        private const string K_Player = "vlg_qb_";   // on the player's custom data, + board id: the player's quests here

        public static readonly List<QuestBoard> All = new List<QuestBoard>();
        private static readonly Dictionary<int, int> s_picked = new Dictionary<int, int>();

        private ZNetView m_nview;
        private Sign m_sign;
        private float m_nextTick;

        private enum Kind { Hunt, Trophy }

        private struct Quest
        {
            public Kind Kind;
            public string Target;  // a creature name prefix for a hunt, a trophy's item prefab for a trophy quest
            public int Amount;
            public int Count;      // a hunt: the player's kill count when it was offered; a trophy quest: trophies handed over
            public int Tier;       // the biome it's from (0 Meadows .. 7 Deep North)
            public bool Live => !string.IsNullOrEmpty(Target) && Amount > 0;
        }

        private static readonly string[] BiomeNames =
            { "Meadows", "Black Forest", "Swamp", "Mountain", "Plains", "Mistlands", "Ashlands", "Deep North" };

        // Each biome's boss, by tier: the game's defeat key and the boss's trophy.
        private static readonly string[] BossKeys =
            { "defeated_eikthyr", "defeated_gdking", "defeated_bonemass", "defeated_dragon", "defeated_goblinking", "defeated_queen", "defeated_fader" };
        private static readonly string[] BossTrophies =
            { "TrophyEikthyr", "TrophyTheElder", "TrophyBonemass", "TrophyDragonQueen", "TrophyGoblinKing", "TrophySeekerQueen", "TrophyFader" };

        /// <summary>Creatures a board posts by biome tier (0 Meadows .. 7 Deep North), "prefix:kills".</summary>
        private static readonly string[] DefaultHunts =
        {
            "Boar:6, Deer:5, Neck:6, Greyling:8",
            "Greydwarf:10, Troll:1, Skeleton:8, Ghost:2",
            "Draugr:8, Blob:6, Leech:5, Wraith:2, Abomination:1, Surtling:4",
            "Wolf:6, Hatchling:4, StoneGolem:1, Fenring:2, Ulv:3, Bat:6",
            "Goblin:8, Deathsquito:5, Lox:2, BlobTar:4",
            "Seeker:5, Tick:6, Gjall:1, Hare:4",
            "Charred:8, Morgen:1, Asksvin:4, Volture:4, FallenValkyrie:1",
            "Charred:8, Morgen:1, Asksvin:4, Volture:4, FallenValkyrie:1",
        };

        public static void RegisterPiece()
        {
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(PrefabName, "sign");
            go.AddComponent<QuestBoard>();
            var config = new PieceConfig
            {
                Name = "Quest board",
                Description = "Put it up in a settlement: it gives each player hunts and trophies to bring in. " +
                              "Finishing one cheers up and teaches the settlement's workers.",
                PieceTable = "Hammer",
                Category = "Misc",
                Requirements = new[] { new RequirementConfig { Item = "Wood", Amount = 4, Recover = true } }
            };
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, config));
            Plugin.Log.LogInfo("Quest board registered");
        }

        internal static void ResetWorld() { s_picked.Clear(); s_abandonAt.Clear(); }

        private bool IsValid => m_nview != null && m_nview.IsValid();
        private ZDO Zdo => m_nview.GetZDO();
        private static int Max => Mathf.Clamp(VillagerConfig.QuestBoardMax.Value, 1, 20);
        private static int PerDay => Mathf.Clamp(VillagerConfig.QuestsPerDay.Value, 0, 20);
        private static double Now => ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_sign = GetComponent<Sign>();
            if (m_nview != null && m_nview.GetZDO() != null) All.Add(this);
        }

        private void OnDestroy() => All.Remove(this);

        private SettlementBanner Banner => SettlementBanner.FindCovering(transform.position);

        /// <summary>Every few seconds on the board's owner: the face. Quests are each player's own, so it lists none.</summary>
        private void Update()
        {
            if (!IsValid || !m_nview.IsOwner() || Time.time < m_nextTick || !VillagerConfig.QuestBoardOn.Value) return;
            m_nextTick = Time.time + 5f;
            Face(Banner == null ? "Quest board\nPut me inside a settlement" : "Quest board\nHunts and trophies");
        }

        private void Face(string text)
        {
            if (m_sign == null) return;
            try { if (Zdo.GetString("text", "") != text) m_sign.SetText(text); }
            catch (Exception e) { VLog.Once("questface", "Couldn't write the quest board's face: " + e.Message); }
        }

        // ---------- the player's own quests at this board ----------
        // Kept as "d|<game day of the last refresh>;h|Greydwarf|10|<kills then>|1;t|TrophyBoar|2|<handed over>|0;..."

        private string Key
        {
            get { ZDOID id = Zdo.m_uid; return $"{K_Player}{id.UserID}_{id.ID}"; }
        }

        private static long Today
        {
            get
            {
                float len = EnvMan.instance != null && EnvMan.instance.m_dayLengthSec > 0 ? EnvMan.instance.m_dayLengthSec : 1800f;
                return (long)(Now / len);
            }
        }

        private List<Quest> Load(Player p, out long day)
        {
            day = -1;
            var list = new List<Quest>();
            if (p.m_customData == null || !p.m_customData.TryGetValue(Key, out string s)) return list;
            foreach (string part in s.Split(';'))
            {
                string[] f = part.Split('|');
                if (f.Length == 2 && f[0] == "d") { long.TryParse(f[1], out day); continue; }
                if (f.Length < 4 || (f[0] != "h" && f[0] != "t")) continue; // older entries (0.60.2 waiting places) are dropped
                var q = new Quest { Kind = f[0] == "h" ? Kind.Hunt : Kind.Trophy, Target = f[1] };
                int.TryParse(f[2], out q.Amount);
                int.TryParse(f[3], out q.Count);
                if (f.Length >= 5) int.TryParse(f[4], out q.Tier);
                if (q.Live) list.Add(q);
            }
            return list;
        }

        private void Save(Player p, List<Quest> list, long day)
        {
            p.m_customData[Key] = string.Join(";", new[] { "d|" + day }.Concat(list.Select(q =>
                $"{(q.Kind == Kind.Hunt ? "h" : "t")}|{q.Target}|{q.Amount}|{q.Count}|{q.Tier}")));
        }

        private void Save(Player p, List<Quest> list)
        {
            Load(p, out long day);
            Save(p, list, day);
        }

        /// <summary>The player's quests here, with the new ones due since their last look added.</summary>
        private List<Quest> Mine(Player p)
        {
            List<Quest> list = Load(p, out long day);
            long today = Today;
            if (day >= 0 && day >= today) return list;
            long days = day < 0 ? 1 : today - day;
            int add = (int)Math.Min((long)Max, days * PerDay);
            for (int k = 0; k < add; k++)
            {
                if (list.Count >= Max)
                {
                    int old = list.FindIndex(q => Done(q, p) == 0); // the oldest quest with no progress makes room
                    if (old < 0) break;
                    list.RemoveAt(old);
                }
                Quest n = Pick(p, list);
                if (!n.Live) break;
                list.Add(n);
            }
            Save(p, list, today);
            return list;
        }

        // ---------- progression ----------

        /// <summary>The highest boss tier this player has beaten, or -1 for none.</summary>
        private static int LastBoss(Player p)
        {
            int best = -1;
            for (int i = 0; i < BossKeys.Length; i++)
            {
                bool beaten = p.HaveUniqueKey(BossKeys[i]);
                if (!beaten)
                {
                    ItemDrop.ItemData.SharedData t = Errands.ItemShared(BossTrophies[i]);
                    beaten = t != null && p.m_knownMaterial != null && p.m_knownMaterial.Contains(t.m_name);
                }
                if (beaten) best = i;
            }
            return best;
        }

        /// <summary>The biome tiers this player gets quests from: the last boss's biome and the next.</summary>
        private static int[] TiersFor(Player p)
        {
            int b = LastBoss(p);
            if (b < 0) return new[] { 0 };
            return b + 1 < DefaultHunts.Length ? new[] { b, b + 1 } : new[] { b };
        }

        // ---------- picking quests ----------

        private Quest Pick(Player p, List<Quest> have)
        {
            var taken = new HashSet<string>(have.Select(q => q.Target), StringComparer.OrdinalIgnoreCase);
            var hunts = new List<Quest>();
            var trophies = new List<Quest>();
            foreach (int tier in TiersFor(p))
            {
                IEnumerable<Errands.Errand> lines = DefaultHunts[tier].Split(',').Select(x => Errands.ParseLine("slay " + x.Trim()))
                    .Concat(Errands.Lines(tier));
                foreach (Errands.Errand e in lines)
                {
                    if (!Errands.Usable(e)) continue;
                    if (e.Slay)
                    {
                        if (!taken.Contains(e.Target) && hunts.All(h => !h.Target.Equals(e.Target, StringComparison.OrdinalIgnoreCase)))
                            hunts.Add(new Quest { Kind = Kind.Hunt, Target = e.Target, Amount = e.Amount, Tier = tier });
                        string t = Errands.TrophyOf(e.Target);
                        if (t != null && !taken.Contains(t) && trophies.All(x => x.Target != t))
                            trophies.Add(new Quest { Kind = Kind.Trophy, Target = t, Amount = Mathf.Clamp(Mathf.CeilToInt(e.Amount / 4f), 1, 3), Tier = tier });
                    }
                    else if (!taken.Contains(e.Target) && trophies.All(x => x.Target != e.Target))
                        trophies.Add(new Quest { Kind = Kind.Trophy, Target = e.Target, Amount = Mathf.Clamp(e.Amount, 1, 3), Tier = tier });
                }
            }
            bool trophy = trophies.Count > 0 && (hunts.Count == 0 || UnityEngine.Random.value < 0.5f);
            List<Quest> from = trophy ? trophies : hunts;
            if (from.Count == 0) return new Quest();
            Quest q = from[UnityEngine.Random.Range(0, from.Count)];
            if (q.Kind == Kind.Hunt) q.Count = Errands.KillCount(p, q.Target);
            return q;
        }

        // ---------- hover and E ----------

        private static int Done(Quest q, Player p) =>
            q.Kind == Kind.Hunt ? Mathf.Clamp(Errands.KillCount(p, q.Target) - q.Count, 0, q.Amount) : Mathf.Min(q.Count, q.Amount);

        private static string Describe(Quest q) =>
            q.Kind == Kind.Hunt ? $"Kill {q.Amount} {Errands.CreatureName(q.Target)}"
            : $"Bring {q.Amount} {Errands.ItemName(q.Target)}";

        private static string Where(Quest q) => BiomeNames[Mathf.Clamp(q.Tier, 0, BiomeNames.Length - 1)];

        private int Picked(int count)
        {
            s_picked.TryGetValue(GetInstanceID(), out int i);
            return count <= 0 ? 0 : Mathf.Clamp(i, 0, count - 1);
        }

        public string GetHoverText()
        {
            if (!IsValid) return "";
            if (!VillagerConfig.QuestBoardOn.Value) return "Quest board\n<color=#bbbbbb>Quest boards are off (QuestBoardOn)</color>";
            if (Banner == null) return "Quest board\n<color=#ffd966>Put it inside a settlement (near its banner) to get quests</color>";
            Player p = Player.m_localPlayer;
            if (p == null) return "Quest board";
            List<Quest> live = Mine(p);
            var sb = new System.Text.StringBuilder($"Quest board: your quests ({string.Join(" and ", TiersFor(p).Select(t => BiomeNames[t]))})");
            if (live.Count == 0)
            {
                sb.Append($"\n<color=#bbbbbb>No quests for you right now; {PerDay} new ones come each day</color>");
                return Localization.instance.Localize(sb.ToString());
            }
            int pick = Picked(live.Count);
            for (int k = 0; k < live.Count; k++)
            {
                Quest q = live[k];
                string line = $"{Describe(q)} ({Done(q, p)} of {q.Amount}) <size=80%>{Where(q)}</size>";
                sb.Append(k == pick ? $"\n<color=yellow>> {line}</color>" : $"\n<color=#bbbbbb>  {line}</color>");
            }
            Quest sel = live[pick];
            string act = sel.Kind == Kind.Trophy ? "Hand over trophies" : Done(sel, p) >= sel.Amount ? "Hand in the hunt" : "Check the hunt";
            sb.Append($"\n[<color=yellow><b>$KEY_Use</b></color>] {act}");
            if (live.Count > 1) sb.Append("\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] Next quest");
            sb.Append($"\n[<color=yellow><b>{VillagerConfig.QuestAbandonKey.Value}</b></color>] Abandon ({AbandonCostText()})");
            sb.Append($"\n<color=#bbbbbb>Reward: {RewardText()}</color>");
            return Localization.instance.Localize(sb.ToString());
        }

        public string GetHoverName() => "Quest board";
        public float GetHoverOffset() => 0f;

        private static string RewardText()
        {
            var parts = new List<string>();
            if (VillagerConfig.QuestHappiness.Value > 0f) parts.Add("the settlement's workers cheer up");
            if (VillagerConfig.QuestXp.Value > 0f) parts.Add("and learn a little");
            int coins = VillagerConfig.QuestCoins.Value;
            if (coins > 0) parts.Add($"{coins} coins from the settlement's chests");
            return parts.Count > 0 ? string.Join(", ", parts) : "thanks";
        }

        // ---------- abandoning (0.60.3) ----------

        private static readonly Dictionary<int, float> s_abandonAt = new Dictionary<int, float>();
        private static int AbandonCoins => Mathf.CeilToInt(Mathf.Max(0, VillagerConfig.QuestCoins.Value) * 0.5f);
        private static float AbandonMood => Mathf.Max(0f, VillagerConfig.QuestHappiness.Value) * 0.5f;

        private static string AbandonCostText()
        {
            var parts = new List<string>();
            if (AbandonCoins > 0) parts.Add($"{AbandonCoins} coins");
            if (AbandonMood > 0f && Needs.On) parts.Add("the workers lose some cheer");
            return parts.Count > 0 ? "costs " + string.Join(", ", parts) : "free";
        }

        /// <summary>QuestAbandonKey on the board: the first press asks, a second within 5 s abandons the picked quest.</summary>
        public void AskAbandon(Player p)
        {
            if (!IsValid || !VillagerConfig.QuestBoardOn.Value || p == null || p != Player.m_localPlayer || Banner == null) return;
            List<Quest> all = Mine(p);
            if (all.Count == 0) { p.Message(MessageHud.MessageType.Center, "You have no quests here"); return; }
            int pick = Picked(all.Count);
            Quest q = all[pick];
            int id = GetInstanceID() * 31 + (q.Target ?? "").GetHashCode();
            if (!s_abandonAt.TryGetValue(id, out float at) || Time.time - at > 5f)
            {
                s_abandonAt[id] = Time.time;
                p.Message(MessageHud.MessageType.Center, $"Abandon \"{Describe(q)}\"? It {AbandonCostText()}. Press {VillagerConfig.QuestAbandonKey.Value} again");
                return;
            }
            s_abandonAt.Remove(id);
            int coins = AbandonCoins;
            Inventory inv = p.GetInventory();
            if (coins > 0 && inv.CountItems("$item_coins") < coins)
            {
                p.Message(MessageHud.MessageType.Center, $"Abandoning it costs {coins} coins, and you carry fewer");
                return;
            }
            SettlementBanner banner = Banner;
            Vector3 home = banner.transform.position;
            if (coins > 0)
            {
                inv.RemoveItem("$item_coins", coins);
                Settlement s = Settlement.For(home, SettlementBanner.Radius);
                int left = coins;
                foreach (Container c in s.ChestsIn(RoleSign.Role.Market).Concat(s.Chests()).Distinct())
                {
                    if (left <= 0) break;
                    left -= ChestUtil.Put(c, "Coins", left);
                }
            }
            if (AbandonMood > 0f)
                foreach (Villager v in Requests.Around(home, SettlementBanner.Radius).Where(v => v.CurrentMode == Villager.Mode.Work))
                    v.m_nview.InvokeRPC(Needs.CheerRpc, -AbandonMood);
            all.RemoveAt(pick);
            Save(p, all);
            p.Message(MessageHud.MessageType.Center, $"Quest abandoned: {Describe(q)}");
        }

        // ---------- E ----------

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid || !VillagerConfig.QuestBoardOn.Value || !(user is Player p) || p != Player.m_localPlayer) return false;
            if (Banner == null) { p.Message(MessageHud.MessageType.Center, "Put the quest board inside a settlement"); return true; }
            List<Quest> all = Mine(p);
            if (all.Count == 0) { p.Message(MessageHud.MessageType.Center, "No quests for you right now"); return true; }
            int pick = Picked(all.Count);
            if (alt) { s_picked[GetInstanceID()] = (pick + 1) % all.Count; return true; }
            Quest q = all[pick];

            if (q.Kind == Kind.Trophy)
            {
                ItemDrop.ItemData.SharedData shared = Errands.ItemShared(q.Target);
                if (shared == null) { all.RemoveAt(pick); Save(p, all); return true; }
                Inventory inv = p.GetInventory();
                List<ItemDrop.ItemData> mine = inv.GetAllItems().Where(it => !it.m_equipped && it.m_shared.m_name == shared.m_name).ToList();
                int give = Mathf.Min(mine.Sum(it => it.m_stack), q.Amount - q.Count);
                if (give <= 0) { p.Message(MessageHud.MessageType.Center, $"You have no {Localization.instance.Localize(shared.m_name)} to hand over"); return true; }
                int left = give;
                foreach (ItemDrop.ItemData it in mine) // handed-over trophies are destroyed, not stored
                {
                    if (left <= 0) break;
                    int n = Mathf.Min(left, it.m_stack);
                    inv.RemoveItem(it, n);
                    left -= n;
                }
                q.Count += give;
                if (q.Count < q.Amount)
                {
                    all[pick] = q;
                    Save(p, all);
                    p.Message(MessageHud.MessageType.Center, $"Handed over {give}: {q.Count} of {q.Amount}");
                    return true;
                }
            }
            else
            {
                int done = Done(q, p);
                if (done < q.Amount) { p.Message(MessageHud.MessageType.Center, $"{done} of {q.Amount} so far"); return true; }
            }

            all.RemoveAt(pick);
            Save(p, all);
            Finish(p, q);
            return true;
        }

        /// <summary>On the player's game: cheers up and teaches the workers, and pays the coins.</summary>
        private void Finish(Player p, Quest q)
        {
            SettlementBanner banner = Banner;
            Vector3 home = banner != null ? banner.transform.position : transform.position;
            foreach (Villager v in Requests.Around(home, SettlementBanner.Radius).Where(v => v.CurrentMode == Villager.Mode.Work))
            {
                if (VillagerConfig.QuestHappiness.Value > 0f) v.m_nview.InvokeRPC(Needs.CheerRpc, VillagerConfig.QuestHappiness.Value);
                if (VillagerConfig.QuestXp.Value > 0f) v.m_nview.InvokeRPC(Leveling.XpRpc, Mathf.Min(10f, VillagerConfig.QuestXp.Value));
            }
            int paid = 0;
            int coins = VillagerConfig.QuestCoins.Value;
            if (coins > 0 && banner != null)
            {
                Settlement s = Settlement.For(home, SettlementBanner.Radius);
                foreach (Container c in s.ChestsIn(RoleSign.Role.Market).Concat(s.Chests()).Distinct())
                {
                    if (paid >= coins) break;
                    paid += ChestUtil.Take(c, p.GetInventory(), it => it.m_shared.m_name == "$item_coins", coins - paid);
                }
            }
            p.Message(MessageHud.MessageType.Center, $"Quest done: {Describe(q)}{(paid > 0 ? $". {paid} coins" : "")}");
            if (VLog.On) Plugin.Log.LogInfo($"Villagers: quest done at a board: {Describe(q)}, {paid} coins paid");
        }
    }
}
