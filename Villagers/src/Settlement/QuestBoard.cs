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
    /// The quest board (0.60.0; per-player hunts and trophies since 0.60.2). Built inside a settlement, it gives each
    /// player their own QuestBoardSlots quests, of two kinds:
    ///   hunt:    kill N of a creature of the board's biome. Kills from the moment the quest was given count.
    ///   trophy:  hand over N trophies of one of those creatures. E hands them over; handed-over trophies are destroyed.
    /// Each player's quests and progress are kept on their own character (Player.m_customData, saved with it), one entry per
    /// board, so players never share or overwrite each other's quests, and two players can work on quests at the same time.
    /// Only that player's game reads or writes them; the board itself stores nothing but its face text.
    /// Finishing one cheers up every worker in the settlement (QuestHappiness) and teaches them a little (QuestXp), and
    /// can pay the player coins from the settlement's chests (QuestCoins, 0 by default). A finished quest's place gets a new
    /// one after QuestRefreshMinutes. Shift+E picks the next quest; E acts on the picked one.
    /// The creatures come from a built-in list per biome plus the hiring file's slay lines (and its trophy fetch lines);
    /// a creature this game doesn't have is skipped. Supply quests (0.60.0) are gone: hunts and trophies only.
    /// Idea from Vikings for Hire's quest board; our own code.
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

        private enum Kind { Waiting, Hunt, Trophy }

        private struct Quest
        {
            public Kind Kind;
            public string Target;  // a creature name prefix for a hunt, a trophy's item prefab for a trophy quest
            public int Amount;
            public int Count;      // a hunt: the player's kill count when it was given; a trophy quest: trophies handed over
            public double At;      // waiting: game time (s) a new quest may come
            public bool Live => Kind != Kind.Waiting && !string.IsNullOrEmpty(Target) && Amount > 0;
        }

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

        internal static void ResetWorld() { s_picked.Clear(); s_creatures.Clear(); s_trophy.Clear(); }

        private bool IsValid => m_nview != null && m_nview.IsValid();
        private ZDO Zdo => m_nview.GetZDO();
        private static int Slots => Mathf.Clamp(VillagerConfig.QuestBoardSlots.Value, 1, 5);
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

        private string Key
        {
            get { ZDOID id = Zdo.m_uid; return $"{K_Player}{id.UserID}_{id.ID}"; }
        }

        private List<Quest> Load(Player p)
        {
            var list = new List<Quest>();
            if (p.m_customData != null && p.m_customData.TryGetValue(Key, out string s))
                foreach (string part in s.Split(';'))
                {
                    string[] f = part.Split('|');
                    var q = new Quest();
                    if (f.Length >= 4 && (f[0] == "h" || f[0] == "t"))
                    {
                        q.Kind = f[0] == "h" ? Kind.Hunt : Kind.Trophy;
                        q.Target = f[1];
                        int.TryParse(f[2], out q.Amount);
                        int.TryParse(f[3], out q.Count);
                    }
                    else if (f.Length >= 2 && f[0] == "w")
                        double.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out q.At);
                    else continue;
                    list.Add(q);
                }
            while (list.Count > Slots) list.RemoveAt(list.Count - 1);
            while (list.Count < Slots) list.Add(new Quest { Kind = Kind.Waiting, At = 0 });
            return list;
        }

        private void Save(Player p, List<Quest> list)
        {
            p.m_customData[Key] = string.Join(";", list.Select(q =>
                q.Kind == Kind.Waiting ? "w|" + q.At.ToString("R", CultureInfo.InvariantCulture)
                : $"{(q.Kind == Kind.Hunt ? "h" : "t")}|{q.Target}|{q.Amount}|{q.Count}"));
        }

        /// <summary>The player's quests here, with any place whose wait is over given a new quest.</summary>
        private List<Quest> Mine(Player p)
        {
            List<Quest> list = Load(p);
            bool changed = !p.m_customData.ContainsKey(Key);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Live) continue;
                if (list[i].Kind == Kind.Waiting && Now < list[i].At) continue;
                Quest q = Pick(p, list);
                if (q.Live) { list[i] = q; changed = true; }
            }
            if (changed) Save(p, list);
            return list;
        }

        // ---------- picking quests ----------

        private Quest Pick(Player p, List<Quest> have)
        {
            var taken = new HashSet<string>(have.Where(q => q.Live).Select(q => q.Target), StringComparer.OrdinalIgnoreCase);
            var hunts = new List<KeyValuePair<string, int>>();
            var trophies = new List<KeyValuePair<string, int>>();
            int tier = HiringConfig.TierAt(transform.position);

            IEnumerable<string> lines = DefaultHunts[Mathf.Clamp(tier, 0, DefaultHunts.Length - 1)].Split(',').Select(x => "slay " + x.Trim());
            BiomeHire b = HiringConfig.Current.Tier(tier);
            if (b != null) lines = lines.Concat(b.Quests);
            foreach (string line in lines)
            {
                Errands.Errand e = Errands.ParseLine(line);
                if (!e.Valid) continue;
                if (e.Slay)
                {
                    if (Creatures(e.Target).Count == 0) continue;
                    if (!taken.Contains(e.Target) && hunts.All(h => !h.Key.Equals(e.Target, StringComparison.OrdinalIgnoreCase)))
                        hunts.Add(new KeyValuePair<string, int>(e.Target, e.Amount));
                    string t = TrophyOf(e.Target);
                    if (t != null && !taken.Contains(t) && trophies.All(x => x.Key != t))
                        trophies.Add(new KeyValuePair<string, int>(t, Mathf.Clamp(Mathf.CeilToInt(e.Amount / 4f), 1, 3)));
                }
                else if (IsTrophy(e.Target) && !taken.Contains(e.Target) && trophies.All(x => x.Key != e.Target))
                    trophies.Add(new KeyValuePair<string, int>(e.Target, Mathf.Clamp(e.Amount, 1, 3)));
            }

            bool trophy = trophies.Count > 0 && (hunts.Count == 0 || UnityEngine.Random.value < 0.5f);
            if (trophy)
            {
                var t = trophies[UnityEngine.Random.Range(0, trophies.Count)];
                return new Quest { Kind = Kind.Trophy, Target = t.Key, Amount = t.Value, Count = 0 };
            }
            if (hunts.Count == 0) return new Quest();
            var h2 = hunts[UnityEngine.Random.Range(0, hunts.Count)];
            return new Quest { Kind = Kind.Hunt, Target = h2.Key, Amount = h2.Value, Count = Errands.KillCount(p, h2.Key) };
        }

        private static readonly Dictionary<string, List<GameObject>> s_creatures = new Dictionary<string, List<GameObject>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> s_trophy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The game's creatures whose name starts with prefix (the way kills are counted).</summary>
        private static List<GameObject> Creatures(string prefix)
        {
            if (s_creatures.TryGetValue(prefix, out List<GameObject> got)) return got;
            var list = new List<GameObject>();
            if (ZNetScene.instance == null) return list;
            foreach (GameObject go in ZNetScene.instance.m_prefabs)
                if (go != null && go.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && go.GetComponent<Character>() != null)
                    list.Add(go);
            s_creatures[prefix] = list;
            return list;
        }

        /// <summary>The trophy a creature drops (the creature named exactly first), or null.</summary>
        private static string TrophyOf(string prefix)
        {
            if (s_trophy.TryGetValue(prefix, out string got)) return got;
            string found = null;
            foreach (GameObject go in Creatures(prefix).OrderBy(g => g.name.Equals(prefix, StringComparison.OrdinalIgnoreCase) ? 0 : 1))
            {
                CharacterDrop cd = go.GetComponent<CharacterDrop>();
                if (cd == null) continue;
                foreach (CharacterDrop.Drop d in cd.m_drops)
                    if (d.m_prefab != null && IsTrophy(d.m_prefab.name)) { found = d.m_prefab.name; break; }
                if (found != null) break;
            }
            s_trophy[prefix] = found;
            return found;
        }

        private static ItemDrop.ItemData.SharedData ItemShared(string prefab)
        {
            GameObject go = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            ItemDrop d = go ? go.GetComponent<ItemDrop>() : null;
            return d ? d.m_itemData.m_shared : null;
        }

        private static bool IsTrophy(string prefab)
        {
            ItemDrop.ItemData.SharedData s = ItemShared(prefab);
            return s != null && s.m_itemType == ItemDrop.ItemData.ItemType.Trophy;
        }

        // ---------- hover and E ----------

        private static int Done(Quest q, Player p) =>
            q.Kind == Kind.Hunt ? Mathf.Clamp(Errands.KillCount(p, q.Target) - q.Count, 0, q.Amount) : Mathf.Min(q.Count, q.Amount);

        private static string Describe(Quest q) =>
            q.Kind == Kind.Hunt ? $"Kill {q.Amount} {Errands.CreatureName(q.Target)}"
            : $"Bring {q.Amount} {Errands.ItemName(q.Target)}";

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
            List<Quest> all = Mine(p);
            List<Quest> live = all.Where(q => q.Live).ToList();
            var sb = new System.Text.StringBuilder("Quest board: your quests");
            if (live.Count == 0)
            {
                double next = all.Where(q => q.Kind == Kind.Waiting).Select(q => q.At).DefaultIfEmpty(Now).Min();
                int min = Mathf.Max(1, Mathf.CeilToInt((float)((next - Now) / 60.0)));
                sb.Append($"\n<color=#bbbbbb>No quests for you right now; a new one in about {min} min</color>");
                return Localization.instance.Localize(sb.ToString());
            }
            int pick = Picked(live.Count);
            for (int k = 0; k < live.Count; k++)
            {
                Quest q = live[k];
                string line = $"{Describe(q)} ({Done(q, p)} of {q.Amount})";
                sb.Append(k == pick ? $"\n<color=yellow>> {line}</color>" : $"\n<color=#bbbbbb>  {line}</color>");
            }
            Quest sel = live[pick];
            string act = sel.Kind == Kind.Trophy ? "Hand over trophies" : Done(sel, p) >= sel.Amount ? "Hand in the hunt" : "Check the hunt";
            sb.Append($"\n[<color=yellow><b>$KEY_Use</b></color>] {act}");
            if (live.Count > 1) sb.Append("\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] Next quest");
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

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid || !VillagerConfig.QuestBoardOn.Value || !(user is Player p) || p != Player.m_localPlayer) return false;
            if (Banner == null) { p.Message(MessageHud.MessageType.Center, "Put the quest board inside a settlement"); return true; }
            List<Quest> all = Mine(p);
            List<int> live = Enumerable.Range(0, all.Count).Where(i => all[i].Live).ToList();
            if (live.Count == 0) { p.Message(MessageHud.MessageType.Center, "No quests for you right now"); return true; }
            int pick = Picked(live.Count);
            if (alt) { s_picked[GetInstanceID()] = (pick + 1) % live.Count; return true; }
            int slot = live[pick];
            Quest q = all[slot];

            if (q.Kind == Kind.Trophy)
            {
                ItemDrop.ItemData.SharedData shared = ItemShared(q.Target);
                if (shared == null) { all[slot] = Waiting(); Save(p, all); return true; }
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
                    all[slot] = q;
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

            all[slot] = Waiting();
            Save(p, all);
            Finish(p, q);
            return true;
        }

        private static Quest Waiting() => new Quest { Kind = Kind.Waiting, At = Now + VillagerConfig.QuestRefreshMinutes.Value * 60.0 };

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
