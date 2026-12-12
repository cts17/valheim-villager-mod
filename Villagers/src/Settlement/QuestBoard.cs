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
    /// when the list is full, the oldest quests not taken make room. A finished quest leaves the list.
    /// 0.60.5: E opens the board's window (QuestWindow), where the player takes quests (a hunt counts kills from then),
    /// hands them in, and abandons taken ones for half the reward: half of QuestCoins from the player into a settlement
    /// chest, and the settlement's workers lose half of QuestHappiness.
    /// Each player's quests and progress are kept on their own character (Player.m_customData, saved with it), one entry per
    /// board, so players never share or overwrite each other's quests. Only that player's game reads or writes them; the
    /// board itself stores nothing but its face text.
    /// Finishing one cheers up every worker in the settlement (QuestHappiness) and teaches them a little (QuestXp), and
    /// can pay the player coins from the settlement's chests (QuestCoins, 0 by default).
    /// The creatures come from a built-in list per biome plus the hiring file's slay lines (and its trophy fetch lines);
    /// a creature or trophy this game doesn't have is skipped. Idea from Vikings for Hire's quest board; our own code.
    /// </summary>
    public class QuestBoard : MonoBehaviour, Hoverable, Interactable // 0.60.6: a notice board; on the old sign, hover and E came through RoleSign.cs's patches
    {
        public const string PrefabName = "VLG_QuestBoard";
        private const string K_Player = "vlg_qb_";   // on the player's custom data, + board id: the player's quests here

        public static readonly List<QuestBoard> All = new List<QuestBoard>();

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
            public bool Taken;     // 0.60.5: on offer until the player takes it; only a taken quest counts kills or can be abandoned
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
            // 0.60.6: a notice board, put together from a wood wall on two posts with a beam across the top and notes
            // pinned to both faces. Without the wall in this game, the small sign it was before.
            bool board = PrefabManager.Cache.GetPrefab<GameObject>("woodwall") != null;
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(PrefabName, board ? "woodwall" : "sign");
            if (board)
            {
                try { BuildNoticeBoard(go); }
                catch (Exception e) { Plugin.Log.LogWarning("Villagers: the notice board didn't build fully, it may look plain: " + e); }
            }
            go.AddComponent<QuestBoard>();
            var config = new PieceConfig
            {
                Name = "Quest board",
                Description = "A notice board for a settlement: it gives each player hunts and trophies to bring in. " +
                              "Finishing one cheers up and teaches the settlement's workers.",
                PieceTable = "Hammer",
                Category = "Misc",
                CraftingStation = board ? CraftingStations.Workbench : null,
                Requirements = new[] { new RequirementConfig { Item = "Wood", Amount = board ? 10 : 4, Recover = true } }
            };
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, config));
            Plugin.Log.LogInfo("Quest board registered");
        }

        private static void BuildNoticeBoard(GameObject go)
        {
            Transform root = go.transform;
            WearNTear wn = go.GetComponent<WearNTear>();
            GameObject panel = wn != null && wn.m_new != null ? wn.m_new : go;
            if (!PieceKit.MeshBounds(root, panel, out Bounds b)) throw new Exception("the wall has no meshes");

            // Which way the wall runs (its wide side) and which way it faces.
            bool alongX = b.size.x >= b.size.z;
            Vector3 right = alongX ? Vector3.right : Vector3.forward;
            Vector3 front = alongX ? Vector3.forward : Vector3.right;
            float half = (alongX ? b.size.x : b.size.z) / 2f;
            float thick = alongX ? b.size.z : b.size.x;
            float tall = b.size.y;

            // Lift the panel (with its worn and broken looks and its collider) off the ground, and drop its snap points.
            const float lift = 0.55f;
            float up = lift - b.min.y;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform c = root.GetChild(i);
                if (c.CompareTag("snappoint")) { DestroyImmediate(c.gameObject); continue; }
                c.localPosition += Vector3.up * up;
            }
            Vector3 mid = new Vector3(b.center.x, 0f, b.center.z);
            float top = lift + tall;

            // Two posts from the ground to above the panel, at its edges; a beam across the top.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 at = mid + right * (side * half);
                PieceKit.FitBetween(PieceKit.Look("wood_pole2", root), at, at + Vector3.up * (top + 0.3f), true);
            }
            Vector3 beamAt = mid + Vector3.up * (top + 0.12f) + front * 0f;
            PieceKit.FitBetween(PieceKit.Look("wood_beam", root), beamAt - right * (half + 0.35f), beamAt + right * (half + 0.35f), false);

            // Notes pinned to both faces.
            Material basis = PieceKit.FirstMaterial(panel);
            Material[] paper =
            {
                PieceKit.Plain(basis, new Color(0.93f, 0.88f, 0.74f), "notice paper"),
                PieceKit.Plain(basis, new Color(0.86f, 0.80f, 0.64f), "notice paper (old)"),
                PieceKit.Plain(basis, new Color(0.96f, 0.93f, 0.84f), "notice paper (new)"),
            };
            Material pin = PieceKit.Plain(basis, new Color(0.45f, 0.10f, 0.07f), "notice pin");
            var rng = new System.Random(1207);
            for (int face = -1; face <= 1; face += 2)
            {
                Vector3 n = front * face; // out of this face
                Quaternion facing = Quaternion.LookRotation(-n, Vector3.up); // a quad shows its face along -forward
                Vector3 surface = mid + n * (thick / 2f + 0.015f);
                for (int row = 0; row < 2; row++)
                    for (int col = 0; col < 3; col++)
                    {
                        if (rng.NextDouble() < 0.15) continue; // a gap here and there
                        float w = 0.34f + (float)rng.NextDouble() * 0.12f, h = 0.42f + (float)rng.NextDouble() * 0.14f;
                        float x = (col - 1) * half * 0.62f + ((float)rng.NextDouble() - 0.5f) * 0.12f;
                        float y = lift + tall * (row == 0 ? 0.70f : 0.32f) + ((float)rng.NextDouble() - 0.5f) * 0.1f;
                        float tilt = ((float)rng.NextDouble() - 0.5f) * 12f;
                        GameObject note = PieceKit.Shape(PrimitiveType.Quad, root, paper[rng.Next(paper.Length)], "note");
                        note.transform.localPosition = surface + right * x + Vector3.up * y + n * (0.002f * (row * 3 + col));
                        note.transform.localRotation = facing * Quaternion.Euler(0f, 0f, tilt);
                        note.transform.localScale = new Vector3(w, h, 1f);
                        GameObject p = PieceKit.Shape(PrimitiveType.Cube, root, pin, "pin");
                        p.transform.localPosition = note.transform.localPosition + note.transform.localRotation * new Vector3(0f, h * 0.42f, 0f) + n * 0.015f;
                        p.transform.localRotation = note.transform.localRotation;
                        p.transform.localScale = Vector3.one * 0.035f;
                    }
            }

            // It stands on its posts: never wear away for want of support, and nothing builds onto it.
            if (wn != null) { wn.m_noSupportWear = false; wn.m_supports = false; }
            Plugin.Log.LogInfo($"Villagers: notice board built from a {2f * half:0.0} x {tall:0.0} m wall");
        }

        internal static void ResetWorld() { QuestWindow.Close(); }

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
                q.Taken = f.Length >= 6 ? f[5] == "1" : q.Kind == Kind.Trophy ? q.Count > 0 : Errands.KillCount(p, q.Target) > q.Count; // 0.60.3 lists: taken if started
                if (q.Live) list.Add(q);
            }
            return list;
        }

        private void Save(Player p, List<Quest> list, long day)
        {
            p.m_customData[Key] = string.Join(";", new[] { "d|" + day }.Concat(list.Select(q =>
                $"{(q.Kind == Kind.Hunt ? "h" : "t")}|{q.Target}|{q.Amount}|{q.Count}|{q.Tier}|{(q.Taken ? 1 : 0)}")));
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
                    int old = list.FindIndex(q => !q.Taken); // the oldest quest not taken makes room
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

        // ---------- what the window shows (0.60.5) ----------

        private static int Done(Quest q, Player p) =>
            q.Kind == Kind.Hunt ? (q.Taken ? Mathf.Clamp(Errands.KillCount(p, q.Target) - q.Count, 0, q.Amount) : 0) : Mathf.Min(q.Count, q.Amount);

        private static string Describe(Quest q) =>
            q.Kind == Kind.Hunt ? $"Kill {q.Amount} {Errands.CreatureName(q.Target)}"
            : $"Bring {q.Amount} {Errands.ItemName(q.Target)}";

        private static string Where(Quest q) => BiomeNames[Mathf.Clamp(q.Tier, 0, BiomeNames.Length - 1)];

        private static string IdOf(Quest q) => (q.Kind == Kind.Hunt ? "h:" : "t:") + q.Target;

        /// <summary>One quest as the board window shows it.</summary>
        internal struct Note
        {
            public string Id, Title, Biome, Icon;
            public bool Hunt, Taken;
            public int Done, Amount, Carried; // Carried: a trophy quest's trophies in the player's pack
            public bool Ready => Taken && (Hunt ? Done >= Amount : Carried > 0);
        }

        private static List<ItemDrop.ItemData> Trophies(Player p, string prefab)
        {
            ItemDrop.ItemData.SharedData shared = Errands.ItemShared(prefab);
            if (shared == null) return new List<ItemDrop.ItemData>();
            return p.GetInventory().GetAllItems().Where(it => !it.m_equipped && it.m_shared.m_name == shared.m_name).ToList();
        }

        /// <summary>False with a reason when the board can't be used (off, or outside a settlement).</summary>
        internal bool Usable(out string why)
        {
            why = !IsValid ? "The board is gone" : !VillagerConfig.QuestBoardOn.Value ? "Quest boards are off (QuestBoardOn)"
                : Banner == null ? "Put the quest board inside a settlement (near its settlement stone) to get quests" : "";
            return why.Length == 0;
        }

        internal List<Note> Notes(Player p)
        {
            var notes = new List<Note>();
            if (!Usable(out _) || p == null) return notes;
            foreach (Quest q in Mine(p))
                notes.Add(new Note
                {
                    Id = IdOf(q), Title = Describe(q), Biome = Where(q), Hunt = q.Kind == Kind.Hunt, Taken = q.Taken,
                    Icon = q.Kind == Kind.Hunt ? Errands.TrophyOf(q.Target) : q.Target,
                    Done = Done(q, p), Amount = q.Amount, Carried = q.Kind == Kind.Trophy ? Trophies(p, q.Target).Sum(it => it.m_stack) : 0,
                });
            return notes;
        }

        internal static string Biomes(Player p) => string.Join(" and ", TiersFor(p).Select(t => BiomeNames[t]));
        internal static int NewPerDay => PerDay;

        private bool Find(Player p, string id, out List<Quest> all, out int i, out string msg)
        {
            all = null; i = -1;
            if (!Usable(out msg) || p == null || p != Player.m_localPlayer) return false;
            all = Mine(p);
            i = all.FindIndex(q => IdOf(q) == id);
            if (i < 0) { msg = "That quest isn't on the board any more"; return false; }
            return true;
        }

        /// <summary>Takes a quest off the board: a hunt counts kills from now on.</summary>
        internal bool Take(Player p, string id, out string msg)
        {
            if (!Find(p, id, out List<Quest> all, out int i, out msg)) return false;
            Quest q = all[i];
            if (q.Taken) { msg = "You already took that one"; return false; }
            q.Taken = true;
            if (q.Kind == Kind.Hunt) q.Count = Errands.KillCount(p, q.Target);
            all[i] = q;
            Save(p, all);
            msg = $"Taken: {Describe(q)}";
            return true;
        }

        /// <summary>A trophy quest: hands over what the player carries (destroyed). A hunt: hands it in when it's done.</summary>
        internal bool HandIn(Player p, string id, out string msg)
        {
            if (!Find(p, id, out List<Quest> all, out int i, out msg)) return false;
            Quest q = all[i];
            if (!q.Taken) { msg = "Take the quest first"; return false; }
            if (q.Kind == Kind.Trophy)
            {
                ItemDrop.ItemData.SharedData shared = Errands.ItemShared(q.Target);
                if (shared == null) { all.RemoveAt(i); Save(p, all); msg = "That trophy isn't in this game; the quest is gone"; return false; }
                List<ItemDrop.ItemData> mine = Trophies(p, q.Target);
                int give = Mathf.Min(mine.Sum(it => it.m_stack), q.Amount - q.Count);
                if (give <= 0) { msg = $"You have no {Localization.instance.Localize(shared.m_name)} to hand over"; return false; }
                int left = give;
                Inventory inv = p.GetInventory();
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
                    all[i] = q;
                    Save(p, all);
                    msg = $"Handed over {give}: {q.Count} of {q.Amount}";
                    return true;
                }
            }
            else
            {
                int done = Done(q, p);
                if (done < q.Amount) { msg = $"{done} of {q.Amount} so far"; return false; }
            }
            all.RemoveAt(i);
            Save(p, all);
            msg = Finish(p, q);
            return true;
        }

        // ---------- hover and E ----------

        public string GetHoverText()
        {
            if (!Usable(out string why)) return $"Quest board\n<color=#ffd966>{why}</color>";
            Player p = Player.m_localPlayer;
            if (p == null) return "Quest board";
            List<Quest> all = Mine(p);
            int taken = all.Count(q => q.Taken);
            int ready = all.Count(q => q.Taken && (q.Kind == Kind.Hunt ? Done(q, p) >= q.Amount : Trophies(p, q.Target).Count > 0));
            var sb = new System.Text.StringBuilder("Quest board");
            sb.Append($"\n<color=#bbbbbb>{all.Count - taken} on offer, {taken} taken{(ready > 0 ? $", <color=#88dd66>{ready} ready to hand in</color>" : "")}</color>");
            sb.Append("\n[<color=yellow><b>$KEY_Use</b></color>] Read the board");
            return Localization.instance.Localize(sb.ToString());
        }

        public string GetHoverName() => "Quest board";
        public float GetHoverOffset() => 0f;
        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;

        internal static string RewardText()
        {
            var parts = new List<string>();
            if (VillagerConfig.QuestHappiness.Value > 0f) parts.Add("the settlement's workers cheer up");
            if (VillagerConfig.QuestXp.Value > 0f) parts.Add("and learn a little");
            int coins = VillagerConfig.QuestCoins.Value;
            if (coins > 0) parts.Add($"{coins} coins from the settlement's chests");
            return parts.Count > 0 ? string.Join(", ", parts) : "thanks";
        }

        // ---------- abandoning (0.60.3; from the window since 0.60.5) ----------

        private static int AbandonCoins => Mathf.CeilToInt(Mathf.Max(0, VillagerConfig.QuestCoins.Value) * 0.5f);
        private static float AbandonMood => Mathf.Max(0f, VillagerConfig.QuestHappiness.Value) * 0.5f;

        internal static string AbandonCostText()
        {
            var parts = new List<string>();
            if (AbandonCoins > 0) parts.Add($"{AbandonCoins} coins");
            if (AbandonMood > 0f && Needs.On) parts.Add("the workers lose some cheer");
            return parts.Count > 0 ? "costs " + string.Join(", ", parts) : "free";
        }

        /// <summary>Gives up a taken quest, for half the reward: half of QuestCoins from the player into a settlement chest,
        /// half of QuestHappiness from the settlement's workers.</summary>
        internal bool Abandon(Player p, string id, out string msg)
        {
            if (!Find(p, id, out List<Quest> all, out int i, out msg)) return false;
            Quest q = all[i];
            if (!q.Taken) { msg = "You haven't taken that one"; return false; }
            int coins = AbandonCoins;
            Inventory inv = p.GetInventory();
            if (coins > 0 && inv.CountItems("$item_coins") < coins) { msg = $"Abandoning it costs {coins} coins, and you carry fewer"; return false; }
            Vector3 home = Banner.transform.position;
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
            all.RemoveAt(i);
            Save(p, all);
            msg = $"Quest abandoned: {Describe(q)}";
            return true;
        }

        // ---------- E ----------

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !(user is Player p) || p != Player.m_localPlayer) return false;
            if (!Usable(out string why)) { p.Message(MessageHud.MessageType.Center, why); return true; }
            if (!QuestWindow.Open(this, p)) p.Message(MessageHud.MessageType.Center, "The quest board's window couldn't open (see the log)");
            return true;
        }

        /// <summary>On the player's game: cheers up and teaches the workers, and pays the coins. Returns the message.</summary>
        private string Finish(Player p, Quest q)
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
            if (VLog.On) Plugin.Log.LogInfo($"Villagers: quest done at a board: {Describe(q)}, {paid} coins paid");
            return $"Quest done: {Describe(q)}{(paid > 0 ? $". {paid} coins" : "")}";
        }
    }
}
