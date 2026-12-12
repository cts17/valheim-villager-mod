using System;
using System.Collections.Generic;
using System.Linq;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.60.0: the quest board. Built inside a settlement, it posts up to QuestBoardSlots jobs for players:
    ///   supply:  bring N of something the settlement is short of (its stock targets, the Storehouse sign's list or the
    ///            config's), handed over at the board and put in a settlement chest (the Storehouse's first). Anyone's
    ///            deliveries count. With nothing short, a fetch line from the hiring file for the board's biome.
    ///   hunt:    kill N of a creature from the hiring file's slay lines for the board's biome. E takes it on; only your
    ///            own kills after that count (counted the way wanderers' errands count them, 0.24.0).
    /// Finishing one cheers up every worker in the settlement (QuestHappiness) and teaches them a little (QuestXp), and
    /// can pay the player coins from the settlement's chests (QuestCoins, 0 by default). An empty slot gets a new quest
    /// after QuestRefreshMinutes. Shift+E picks the next quest; E acts on the picked one.
    /// The board is the game's sign with our component, like the building sign; its face lists the quests.
    /// Idea from Vikings for Hire's quest board; our own code. Overlaps: wanderers' errands (0.24.0) use the same
    /// fetch and slay lines and kill count, and villagers' own requests (0.29.0) stay in the settlement panel.
    /// </summary>
    public class QuestBoard : MonoBehaviour // hover and E come through the game sign (RoleSign.cs patches)
    {
        public const string PrefabName = "VLG_QuestBoard";
        private const string K_Slot = "vlg_qb_q";      // + slot: "fetch|Wood|50|have|id" or "slay|Greydwarf|10|0|id"
        private const string K_RefillAt = "vlg_qb_at"; // + slot: game time (seconds) it may get a new quest
        private const string K_NextId = "vlg_qb_id";
        private const string K_Start = "vlg_qb_s";     // + quest id + "_" + player id: kills when taken on, plus 1
        private const string K_Done = "vlg_qb_done";

        public static readonly List<QuestBoard> All = new List<QuestBoard>();
        private static readonly Dictionary<int, int> s_picked = new Dictionary<int, int>();

        private ZNetView m_nview;
        private Sign m_sign;
        private float m_nextTick;
        private string m_lastFace = "";

        private struct Quest
        {
            public bool Slay;
            public string Target;
            public int Amount, Have, Id;
            public bool Valid => !string.IsNullOrEmpty(Target) && Amount > 0;
            public Errands.Errand AsErrand => new Errands.Errand { Slay = Slay, Target = Target, Amount = Amount };
        }

        public static void RegisterPiece()
        {
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(PrefabName, "sign");
            go.AddComponent<QuestBoard>();
            var config = new PieceConfig
            {
                Name = "Quest board",
                Description = "Put it up in a settlement: it posts jobs for players, supplies the settlement is short of and creatures to hunt. " +
                              "Finishing one cheers up and teaches the settlement's workers.",
                PieceTable = "Hammer",
                Category = "Misc",
                Requirements = new[] { new RequirementConfig { Item = "Wood", Amount = 4, Recover = true } }
            };
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, config));
            Plugin.Log.LogInfo("Quest board registered");
        }

        internal static void ResetWorld() { s_picked.Clear(); }

        private bool IsValid => m_nview != null && m_nview.IsValid();
        private ZDO Zdo => m_nview.GetZDO();
        private static int Slots => Mathf.Clamp(VillagerConfig.QuestBoardSlots.Value, 1, 5);
        private static double Now => ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_sign = GetComponent<Sign>();
            if (m_nview != null && m_nview.GetZDO() != null) { All.Add(this); RegisterRpcs(); }
        }

        private void OnDestroy() => All.Remove(this);

        private SettlementBanner Banner => SettlementBanner.FindCovering(transform.position);

        // ---------- quests ----------

        private Quest Get(int slot)
        {
            var q = new Quest();
            string[] p = Zdo.GetString(K_Slot + slot, "").Split('|');
            if (p.Length < 5) return q;
            q.Slay = p[0] == "slay";
            q.Target = p[1];
            int.TryParse(p[2], out q.Amount);
            int.TryParse(p[3], out q.Have);
            int.TryParse(p[4], out q.Id);
            return q;
        }

        private void Set(int slot, Quest q)
        {
            if (!m_nview.IsOwner()) return; // 0.60.1: only the board's owner writes quests; players ask it by message
            Zdo.Set(K_Slot + slot, q.Valid ? $"{(q.Slay ? "slay" : "fetch")}|{q.Target}|{q.Amount}|{q.Have}|{q.Id}" : "");
        }

        private void Clear(int slot)
        {
            Set(slot, new Quest());
            Zdo.Set(K_RefillAt + slot, (float)(Now + VillagerConfig.QuestRefreshMinutes.Value * 60.0));
        }

        /// <summary>Every few seconds on the board's owner: fills empty slots and keeps the face up to date.</summary>
        private void Update()
        {
            if (!IsValid || !m_nview.IsOwner() || Time.time < m_nextTick || !VillagerConfig.QuestBoardOn.Value) return;
            m_nextTick = Time.time + 5f;
            SettlementBanner banner = Banner;
            if (banner == null) { Face("Quest board\nPut me inside a settlement"); return; }
            for (int i = 0; i < Slots; i++)
            {
                if (Get(i).Valid || Now < Zdo.GetFloat(K_RefillAt + i, 0f)) continue;
                Quest q = Pick(banner, i);
                if (!q.Valid) continue;
                q.Id = Zdo.GetInt(K_NextId, 0) + 1;
                Zdo.Set(K_NextId, q.Id);
                Set(i, q);
            }
            var lines = new List<string> { "Quests" };
            for (int i = 0; i < Slots; i++)
            {
                Quest q = Get(i);
                if (q.Valid) lines.Add($"{(q.Slay ? "Hunt" : "Bring")} {Left(q)} {Short(q)}");
            }
            Face(string.Join("\n", lines));
        }

        private void Face(string text)
        {
            if (m_sign == null || text == m_lastFace) return;
            m_lastFace = text;
            try { if (Zdo.GetString("text", "") != text) m_sign.SetText(text); }
            catch (Exception e) { VLog.Once("questface", "Couldn't write the quest board's face: " + e.Message); }
        }

        private static int Left(Quest q) => q.Slay ? q.Amount : Mathf.Max(0, q.Amount - q.Have);

        private static string Short(Quest q) => Errands.Describe(q.AsErrand).Split(new[] { ' ' }, 3).Last();

        /// <summary>A new quest for a slot: even slots ask for supplies, odd ones for a hunt; either falls back to the other.</summary>
        private Quest Pick(SettlementBanner banner, int slot)
        {
            var taken = new HashSet<string>(Enumerable.Range(0, Slots).Select(i => Get(i)).Where(x => x.Valid).Select(x => x.Target));
            Quest q = slot % 2 == 0 ? Supply(banner, taken) : Hunt(taken);
            if (!q.Valid) q = slot % 2 == 0 ? Hunt(taken) : Supply(banner, taken);
            return q;
        }

        private Quest Supply(SettlementBanner banner, HashSet<string> taken)
        {
            Settlement s = Settlement.For(banner.transform.position, SettlementBanner.Radius);
            Dictionary<string, int> stock = s.Stock();
            Dictionary<string, int> targets = s.Targets(out _);
            var short_ = targets.Where(kv => !taken.Contains(kv.Key) && ItemShared(kv.Key) != null)
                .Select(kv => new KeyValuePair<string, int>(kv.Key, kv.Value - (stock.TryGetValue(kv.Key, out int have) ? have : 0)))
                .Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).Take(3).ToList();
            if (short_.Count > 0)
            {
                var pick = short_[UnityEngine.Random.Range(0, short_.Count)];
                int amount = Mathf.Clamp(Mathf.CeilToInt(pick.Value / 5f) * 5, 5, 100);
                return new Quest { Slay = false, Target = pick.Key, Amount = amount };
            }
            return FromHiring(false, taken);
        }

        private Quest Hunt(HashSet<string> taken) => FromHiring(true, taken);

        private Quest FromHiring(bool slay, HashSet<string> taken)
        {
            BiomeHire b = HiringConfig.Current.Tier(HiringConfig.TierAt(transform.position));
            List<Errands.Errand> list = b.Quests.Select(Errands.ParseLine).Where(e => e.Valid && e.Slay == slay && !taken.Contains(e.Target)).ToList();
            if (list.Count == 0) return new Quest();
            Errands.Errand e2 = list[UnityEngine.Random.Range(0, list.Count)];
            return new Quest { Slay = e2.Slay, Target = e2.Target, Amount = e2.Amount };
        }

        private static ItemDrop.ItemData.SharedData ItemShared(string prefab)
        {
            GameObject go = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            ItemDrop d = go ? go.GetComponent<ItemDrop>() : null;
            return d ? d.m_itemData.m_shared : null;
        }

        // ---------- players ----------

        private int Picked(int count)
        {
            s_picked.TryGetValue(GetInstanceID(), out int i);
            return count <= 0 ? 0 : Mathf.Clamp(i, 0, count - 1);
        }

        private List<int> Live() => Enumerable.Range(0, Slots).Where(i => Get(i).Valid).ToList();

        private int MyKills(Quest q, Player p)
        {
            int start = Zdo.GetInt($"{K_Start}{q.Id}_{p.GetPlayerID()}", 0) - 1;
            if (start < 0) return -1;
            return Mathf.Max(0, Errands.KillCount(p, q.Target) - start);
        }

        public string GetHoverText()
        {
            if (!IsValid) return "";
            if (!VillagerConfig.QuestBoardOn.Value) return "Quest board\n<color=#bbbbbb>Quest boards are off (QuestBoardOn)</color>";
            if (Banner == null) return "Quest board\n<color=#ffd966>Put it inside a settlement (near its banner) to get quests</color>";
            Player p = Player.m_localPlayer;
            List<int> live = Live();
            var sb = new System.Text.StringBuilder("Quest board");
            if (live.Count == 0) sb.Append("\n<color=#bbbbbb>No quests right now; new ones come up every few minutes</color>");
            int pick = Picked(live.Count);
            for (int k = 0; k < live.Count; k++)
            {
                Quest q = Get(live[k]);
                string line = char.ToUpper(Errands.Describe(q.AsErrand)[0]) + Errands.Describe(q.AsErrand).Substring(1);
                if (!q.Slay) line += $" ({q.Have} of {q.Amount} brought)";
                else if (p != null)
                {
                    int mine = MyKills(q, p);
                    line += mine < 0 ? " (not taken on)" : $" (you: {Mathf.Min(mine, q.Amount)} of {q.Amount})";
                }
                sb.Append(k == pick ? $"\n<color=yellow>> {line}</color>" : $"\n<color=#bbbbbb>  {line}</color>");
            }
            if (live.Count > 0)
            {
                Quest q = Get(live[pick]);
                string act = !q.Slay ? "Hand over what you carry" : (p != null && MyKills(q, p) >= q.Amount ? "Hand in the hunt" : p != null && MyKills(q, p) >= 0 ? "Check the hunt" : "Take on the hunt");
                sb.Append($"\n[<color=yellow><b>$KEY_Use</b></color>] {act}");
                if (live.Count > 1) sb.Append("\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] Next quest");
                sb.Append($"\n<color=#bbbbbb>Reward: {RewardText()}</color>");
            }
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
            SettlementBanner banner = Banner;
            if (banner == null) { p.Message(MessageHud.MessageType.Center, "Put the quest board inside a settlement"); return true; }
            List<int> live = Live();
            if (live.Count == 0) { p.Message(MessageHud.MessageType.Center, "No quests right now"); return true; }
            int pick = Picked(live.Count);
            if (alt) { s_picked[GetInstanceID()] = (pick + 1) % live.Count; return true; }
            int slot = live[pick];
            Quest q = Get(slot);
            if (q.Slay) Hunt(p, slot, q, banner);
            else Deliver(p, slot, q, banner);
            return true;
        }

        // ---------- 0.60.1: players ask, the board's owner writes ----------
        // Up to 0.60.0 each player took over the board to write their progress, so two players using it at the same time
        // could overwrite each other (items taken, progress lost). Now a player's game does only its own part (moving the
        // items into the chests, counting its kills, paying itself the coins) and asks the board's owner, by message, to
        // record it. The owner checks the quest is still the same one (its id), writes it, and answers.

        private const string RpcTake = "VLG_QB_Take", RpcGive = "VLG_QB_Give", RpcHunted = "VLG_QB_Hunted", RpcAnswer = "VLG_QB_Ans";

        private void RegisterRpcs()
        {
            m_nview.Register<int, int, int>(RpcTake, RPC_Take);
            m_nview.Register<int, int, int>(RpcGive, RPC_Give);
            m_nview.Register<int, int>(RpcHunted, RPC_Hunted);
            m_nview.Register<string, bool>(RpcAnswer, RPC_Answer);
        }

        private void AskOwner(string rpc, params object[] args)
        {
            if (!m_nview.HasOwner()) m_nview.ClaimOwnership(); // nobody holds it yet: then it may as well be us
            m_nview.InvokeRPC(rpc, args);
        }

        private bool Still(int slot, int id, out Quest q)
        {
            q = slot >= 0 && slot < Slots ? Get(slot) : new Quest();
            return m_nview.IsOwner() && q.Valid && q.Id == id;
        }

        private void Answer(long to, string text, bool done) => m_nview.InvokeRPC(to, RpcAnswer, text, done);

        /// <summary>On the owner: a player takes on a hunt; start is their kill count at that moment.</summary>
        private void RPC_Take(long sender, int slot, int id, int start)
        {
            if (!Still(slot, id, out Quest q)) { Answer(sender, "That quest is gone", false); return; }
            long player = PlayerIdOf(sender);
            string key = $"{K_Start}{q.Id}_{player}";
            if (Zdo.GetInt(key, 0) == 0) Zdo.Set(key, start + 1);
            Answer(sender, $"Hunt taken on: {Errands.Describe(q.AsErrand)}", false);
        }

        /// <summary>On the owner: a player put n of the quest's item into the settlement's chests.</summary>
        private void RPC_Give(long sender, int slot, int id, int n)
        {
            if (!Still(slot, id, out Quest q)) { Answer(sender, "Someone finished that quest first; what you handed over stays in the settlement's chests", false); return; }
            q.Have = Mathf.Min(q.Amount, q.Have + Mathf.Max(0, n));
            if (q.Have >= q.Amount) { Complete(sender, slot, q); return; }
            Set(slot, q);
            Answer(sender, $"Handed over {n}: {q.Have} of {q.Amount}", false);
        }

        /// <summary>On the owner: a player's game counted enough kills for a hunt they took on.</summary>
        private void RPC_Hunted(long sender, int slot, int id)
        {
            if (!Still(slot, id, out Quest q)) { Answer(sender, "Someone finished that quest first", false); return; }
            Complete(sender, slot, q);
        }

        /// <summary>On the player who acted: what the owner made of it. A finished quest is paid here, into their inventory.</summary>
        private void RPC_Answer(long sender, string text, bool done)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return;
            if (!done) { p.Message(MessageHud.MessageType.Center, text); return; }
            int paid = PayCoins(p);
            p.Message(MessageHud.MessageType.Center, $"Quest done: {text}{(paid > 0 ? $". {paid} coins" : "")}");
            if (VLog.On) Plugin.Log.LogInfo($"Villagers: quest done at a board: {text}, {paid} coins paid");
        }

        /// <summary>The player id (as kills are kept) of the game that sent a message.</summary>
        private static long PlayerIdOf(long sender)
        {
            if (Player.m_localPlayer != null && sender == ZNet.GetUID()) return Player.m_localPlayer.GetPlayerID();
            foreach (Player pl in Player.GetAllPlayers())
                if (pl.m_nview != null && pl.m_nview.GetZDO() != null && pl.m_nview.GetZDO().GetOwner() == sender) return pl.GetPlayerID();
            return sender;
        }

        private void Hunt(Player p, int slot, Quest q, SettlementBanner banner)
        {
            int mine = MyKills(q, p);
            if (mine < 0) { AskOwner(RpcTake, slot, q.Id, Errands.KillCount(p, q.Target)); return; }
            if (mine < q.Amount) { p.Message(MessageHud.MessageType.Center, $"{mine} of {q.Amount} so far"); return; }
            AskOwner(RpcHunted, slot, q.Id);
        }

        private void Deliver(Player p, int slot, Quest q, SettlementBanner banner)
        {
            ItemDrop.ItemData.SharedData shared = ItemShared(q.Target);
            if (shared == null) { p.Message(MessageHud.MessageType.Center, "That quest asks for an item this world doesn't have"); return; }
            Inventory inv = p.GetInventory();
            // Only what isn't equipped counts, and only that is taken (the game's RemoveItem by name may take an equipped stack).
            List<ItemDrop.ItemData> loose = inv.GetAllItems().Where(it => !it.m_equipped && it.m_shared.m_name == shared.m_name).ToList();
            int give = Mathf.Min(loose.Sum(it => it.m_stack), q.Amount - q.Have);
            if (give <= 0) { p.Message(MessageHud.MessageType.Center, $"You have no {Localization.instance.Localize(shared.m_name)} to hand over"); return; }

            Settlement s = Settlement.For(banner.transform.position, SettlementBanner.Radius);
            List<Container> chests = s.ChestsIn(RoleSign.Role.Storehouse);
            chests.AddRange(s.Chests().Where(c => !chests.Contains(c)));
            int put = 0;
            foreach (Container c in chests)
            {
                if (put >= give) break;
                put += ChestUtil.Put(c, q.Target, give - put); // 0.60.1: counts what really went in
            }
            if (put <= 0) { p.Message(MessageHud.MessageType.Center, "The settlement's chests are full"); return; }
            int left = put;
            foreach (ItemDrop.ItemData it in loose)
            {
                if (left <= 0) break;
                int n = Mathf.Min(left, it.m_stack);
                inv.RemoveItem(it, n);
                left -= n;
            }
            AskOwner(RpcGive, slot, q.Id, put);
        }

        /// <summary>On the owner: closes the quest, cheers up and teaches the workers, and tells the player to collect.</summary>
        private void Complete(long sender, int slot, Quest q)
        {
            Clear(slot);
            Zdo.Set(K_Done, Zdo.GetInt(K_Done, 0) + 1);
            SettlementBanner b = Banner;
            Vector3 home = b != null ? b.transform.position : transform.position;
            foreach (Villager v in Requests.Around(home, SettlementBanner.Radius).Where(v => v.CurrentMode == Villager.Mode.Work))
            {
                if (VillagerConfig.QuestHappiness.Value > 0f) v.m_nview.InvokeRPC(Needs.CheerRpc, VillagerConfig.QuestHappiness.Value);
                if (VillagerConfig.QuestXp.Value > 0f) v.m_nview.InvokeRPC(Leveling.XpRpc, Mathf.Min(10f, VillagerConfig.QuestXp.Value));
            }
            Answer(sender, Errands.Describe(q.AsErrand), true);
        }

        /// <summary>On the player's own game: the reward coins, from the settlement's chests (the Market's first).</summary>
        private int PayCoins(Player p)
        {
            int coins = VillagerConfig.QuestCoins.Value;
            SettlementBanner banner = Banner;
            if (coins <= 0 || banner == null) return 0;
            int paid = 0;
            Settlement s = Settlement.For(banner.transform.position, SettlementBanner.Radius);
            foreach (Container c in s.ChestsIn(RoleSign.Role.Market).Concat(s.Chests()).Distinct())
            {
                if (paid >= coins) break;
                paid += ChestUtil.Take(c, p.GetInventory(), it => it.m_shared.m_name == "$item_coins", coins - paid);
            }
            return paid;
        }
    }
}
