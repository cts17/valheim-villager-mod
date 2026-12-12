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
            if (m_nview != null && m_nview.GetZDO() != null) All.Add(this);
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
            m_nview.ClaimOwnership();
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

        private void Hunt(Player p, int slot, Quest q, SettlementBanner banner)
        {
            int mine = MyKills(q, p);
            if (mine < 0)
            {
                m_nview.ClaimOwnership();
                Zdo.Set($"{K_Start}{q.Id}_{p.GetPlayerID()}", Errands.KillCount(p, q.Target) + 1);
                p.Message(MessageHud.MessageType.Center, $"Hunt taken on: {Errands.Describe(q.AsErrand)}");
                return;
            }
            if (mine < q.Amount) { p.Message(MessageHud.MessageType.Center, $"{mine} of {q.Amount} so far"); return; }
            Finish(p, slot, q, banner);
        }

        private void Deliver(Player p, int slot, Quest q, SettlementBanner banner)
        {
            ItemDrop.ItemData.SharedData shared = ItemShared(q.Target);
            if (shared == null) { Clear(slot); return; }
            Inventory inv = p.GetInventory();
            int carry = inv.GetAllItems().Where(it => !it.m_equipped && it.m_shared.m_name == shared.m_name).Sum(it => it.m_stack);
            int give = Mathf.Min(carry, q.Amount - q.Have);
            if (give <= 0) { p.Message(MessageHud.MessageType.Center, $"You have no {Localization.instance.Localize(shared.m_name)} to hand over"); return; }

            Settlement s = Settlement.For(banner.transform.position, SettlementBanner.Radius);
            List<Container> chests = s.ChestsIn(RoleSign.Role.Storehouse);
            chests.AddRange(s.Chests().Where(c => !chests.Contains(c)));
            int put = 0;
            foreach (Container c in chests)
            {
                if (put >= give) break;
                Inventory ci = c.GetInventory();
                int room = ci.GetAllItems().Where(i => i.m_shared.m_name == shared.m_name).Sum(i => i.m_shared.m_maxStackSize - i.m_stack)
                           + (ci.GetWidth() * ci.GetHeight() - ci.GetAllItems().Count) * shared.m_maxStackSize;
                int n = Mathf.Min(room, give - put);
                if (n <= 0 || !ChestUtil.AddTo(c, q.Target, n)) continue;
                put += n;
            }
            if (put <= 0) { p.Message(MessageHud.MessageType.Center, "The settlement's chests are full"); return; }
            inv.RemoveItem(shared.m_name, put);
            q.Have += put;
            if (q.Have >= q.Amount) { Finish(p, slot, q, banner); return; }
            Set(slot, q);
            p.Message(MessageHud.MessageType.Center, $"Handed over {put}: {q.Have} of {q.Amount}");
        }

        private void Finish(Player p, int slot, Quest q, SettlementBanner banner)
        {
            Clear(slot);
            m_nview.ClaimOwnership();
            Zdo.Set(K_Done, Zdo.GetInt(K_Done, 0) + 1);
            Vector3 home = banner.transform.position;
            foreach (Villager v in Requests.Around(home, SettlementBanner.Radius).Where(v => v.CurrentMode == Villager.Mode.Work))
            {
                if (VillagerConfig.QuestHappiness.Value > 0f) v.m_nview.InvokeRPC(Needs.CheerRpc, VillagerConfig.QuestHappiness.Value);
                if (VillagerConfig.QuestXp.Value > 0f) v.m_nview.InvokeRPC(Leveling.XpRpc, Mathf.Min(10f, VillagerConfig.QuestXp.Value));
            }
            int paid = 0;
            int coins = VillagerConfig.QuestCoins.Value;
            if (coins > 0)
            {
                Settlement s = Settlement.For(home, SettlementBanner.Radius);
                foreach (Container c in s.ChestsIn(RoleSign.Role.Market).Concat(s.Chests()).Distinct())
                {
                    if (paid >= coins) break;
                    int got = ChestUtil.Take(c, p.GetInventory(), it => it.m_shared.m_name == "$item_coins", coins - paid);
                    paid += got;
                }
            }
            p.Message(MessageHud.MessageType.Center, $"Quest done: {Errands.Describe(q.AsErrand)}{(paid > 0 ? $". {paid} coins" : "")}");
            if (VLog.On) Plugin.Log.LogInfo($"Villagers: quest done at a board: {Errands.Describe(q.AsErrand)}, {paid} coins paid");
        }
    }
}
