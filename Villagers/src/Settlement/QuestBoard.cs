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
    /// The quest board: quests per player, following your boss progression, new ones daily, and abandoning.
    /// Built inside a settlement, it offers each player their own quests, of two kinds:
    ///   hunt:    kill N of a creature. Kills from the moment the quest was offered count.
    ///   trophy:  hand over N of a creature's trophies. E hands them over; handed-over trophies are destroyed.
    /// Quests follow the player's own progression: the biome of the last boss that player beat and the next one (Elder
    /// beaten: the Black Forest and the Swamp). With no boss beaten, the Meadows only. A boss counts as beaten when the game
    /// gave the player its defeat key (everyone near a boss when it dies gets it) or the player has had its trophy.
    /// A player is offered QuestsPerDay new quests the first time they look and again each game day, up to QuestBoardMax;
    /// when the list is full, the oldest quests not taken make room. A finished quest leaves the list.
    /// E opens the board's window (QuestWindow), where the player takes quests (a hunt counts kills from then),
    /// hands them in, and abandons taken ones for half the cheer they'd have given.
    /// Each player's quests and progress are kept on their own character (Player.m_customData, saved with it), one entry per
    /// board, so players never share or overwrite each other's quests. Only that player's game reads or writes them; the
    /// board itself stores nothing but its face text and a lasting id those entries go by.
    /// While a Steward works in the settlement, each worker above level 10 asks for a quest from the biome the
    /// player is working towards, once a game day (StewardQuests).
    /// Two kinds, in two tabs. An official quest (the daily ones) pays the player coins by its size, and by its creature's
    /// health, strongest hit and rarity (QuestRules; QuestCoinMultiplier, from the world like a trader's) and cheers every worker up a little (QuestHappiness). A
    /// villager's request cheers up the worker who asked (QuestAskerHappiness) and teaches them in the same way (QuestXpByBiome).
    /// Every third quest offered is elite: a dangerous creature, or one with two stars or more, with QuestEliteBonus on top.
    /// The creatures come from a built-in list per biome (QuestRules.Hunts) plus the hiring file's slay lines (and its trophy fetch lines);
    /// a creature or trophy this game doesn't have is skipped. Idea from Vikings for Hire's quest board; our own code.
    /// </summary>
    public class QuestBoard : MonoBehaviour, Hoverable, Interactable
    {
        public const string PrefabName = "VLG_QuestBoard";
        private const string K_Player = "vlg_board_"; // on the player's custom data, + the board's lasting id: the player's quests here
        // before 1.1.0, + the board's id in the game, which is new each time the world is loaded: nothing could find them again
        private const string K_PlayerOld = "vlg_qb_";
        private static readonly int K_Uid = "vlg_board_uid".GetStableHashCode();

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
            public bool Taken;     // on offer until the player takes it; only a taken quest counts kills or can be abandoned
            public string By;      // the worker who asked for it (a Steward's settlement), or empty
            public bool Live => !string.IsNullOrEmpty(Target) && Amount > 0;
        }

        /// <summary>
        /// A few sheets of paper on both faces of the board's wood wall, as if notices were up for the taking.
        /// Drawn only: no hit boxes, so they change nothing about placing or using the board.
        /// </summary>
        private static void Notices(GameObject go)
        {
            WearNTear wn = go.GetComponent<WearNTear>();
            GameObject wall = wn != null && wn.m_new != null ? wn.m_new : null;
            MeshRenderer wr = wall != null ? wall.GetComponentInChildren<MeshRenderer>(true) : null;
            if (wall == null || wr == null || wr.sharedMaterial == null || !PieceKit.MeshBounds(go.transform, wall, out Bounds b))
            {
                Plugin.Log.LogWarning("Villagers: couldn't find the quest board's wall to put notices on");
                return;
            }
            var mat = new Material(wr.sharedMaterial) { name = "VLG_notice" };
            mat.mainTexture = PaperTexture();
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", null);
            bool thinZ = b.size.z <= b.size.x;
            var holder = new GameObject("notices");
            holder.layer = go.layer;
            holder.transform.SetParent(go.transform, false);
            // Where on the wall (across, up, size, tilt): a loose spread, as notices go up one by one.
            float[,] spots = { { -0.55f, 0.62f, 1.0f, -4f }, { 0.05f, 0.70f, 0.9f, 3f }, { 0.55f, 0.58f, 1.05f, -2f }, { -0.25f, 0.32f, 0.85f, 5f }, { 0.35f, 0.28f, 0.95f, -6f } };
            float width = thinZ ? b.size.x : b.size.z;
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < spots.GetLength(0); i++)
                {
                    if (side == 1 && i == 4) continue;
                    float across = spots[i, 0] * width * 0.5f * (side == 0 ? 1f : -1f);
                    float up = b.min.y + spots[i, 1] * b.size.y;
                    float sc = spots[i, 2];
                    var n = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    UnityEngine.Object.DestroyImmediate(n.GetComponent<Collider>());
                    n.name = "notice";
                    n.layer = go.layer;
                    n.transform.SetParent(holder.transform, false);
                    n.transform.localScale = new Vector3(0.30f * sc, 0.40f * sc, 1f);
                    Vector3 pos; Quaternion face;
                    if (thinZ)
                    {
                        pos = new Vector3(b.center.x + across, up, side == 0 ? b.max.z + 0.012f : b.min.z - 0.012f);
                        face = Quaternion.LookRotation(side == 0 ? Vector3.back : Vector3.forward);
                    }
                    else
                    {
                        pos = new Vector3(side == 0 ? b.max.x + 0.012f : b.min.x - 0.012f, up, b.center.z + across);
                        face = Quaternion.LookRotation(side == 0 ? Vector3.left : Vector3.right);
                    }
                    n.transform.localPosition = pos;
                    n.transform.localRotation = face * Quaternion.Euler(0f, 0f, spots[i, 3]);
                    n.GetComponent<MeshRenderer>().sharedMaterial = mat;
                }
        }

        /// <summary>A sheet of old paper with lines of writing, for the notices.</summary>
        private static Texture2D PaperTexture()
        {
            const int w = 48, h = 64;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "VLG_notice", wrapMode = TextureWrapMode.Clamp };
            var rnd = new System.Random(1234);
            var px = new Color[w * h];
            var ink = new Color(0.28f, 0.22f, 0.16f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    float n = (float)rnd.NextDouble() * 0.05f - (edge < 2 ? 0.08f : 0f);
                    px[y * w + x] = new Color(0.84f + n, 0.78f + n, 0.62f + n);
                }
            // A heading and lines of writing.
            for (int row = 0; row < 9; row++)
            {
                int y = h - 9 - row * 6;
                if (y < 6) break;
                int start = 6, end = row == 0 ? w - 14 : w - 6 - rnd.Next(0, 14);
                int thick = row == 0 ? 2 : 1;
                for (int x = start; x < end; x++)
                {
                    if (rnd.NextDouble() < 0.18) continue; // gaps between words
                    for (int k = 0; k < thick; k++) px[(y - k) * w + x] = Color.Lerp(px[(y - k) * w + x], ink, 0.75f);
                }
            }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        public static void RegisterPiece()
        {
            // the board is read from blueprints/Tested_Quest_board.blueprint as drawn in game, nothing added or
            // changed: a wood wall between two posts, under a roof. Without the wall in this game, the small sign.
            bool board = PrefabManager.Cache.GetPrefab<GameObject>("woodwall") != null;
            GameObject go = PrefabManager.Instance.CreateClonedPrefab(PrefabName, board ? "woodwall" : "sign");
            if (board)
            {
                try
                {
                    System.Collections.Generic.List<Blueprint.Part> parts = Blueprint.Parse(Blueprint.FromFile("Tested_Quest_board.blueprint"));
                    int wall = parts.FindIndex(x => x.Prefab == "woodwall");
                    if (wall >= 0) Blueprint.Build(go, parts, wall, true, true); // stood on its poles' snap points
                    Notices(go); // the user asked for notices pinned to the board
                }
                catch (Exception e) { Plugin.Log.LogWarning("Villagers: the quest board's posts and roof didn't build: " + e); }
            }
            go.AddComponent<QuestBoard>();
            if (board) GroundSettler.Add(go, "quest board"); // measured where it's placed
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
            if (board) PieceKit.RenderIcon(go); // its own picture in the hammer menu
            PieceManager.Instance.AddPiece(new CustomPiece(go, false, config));
        }

        internal static void ResetWorld() { QuestWindow.Close(); s_tidied = null; }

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
            if (Uid == 0L) Zdo.Set(K_Uid, ((long)UnityEngine.Random.Range(1, int.MaxValue) << 31) ^ UnityEngine.Random.Range(1, int.MaxValue));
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

        /// <summary>The board's lasting id, made once by whoever has the board; 0 until then.</summary>
        private long Uid => Zdo.GetLong(K_Uid, 0L);

        private string Key => K_Player + Uid;

        private static Player s_tidied;

        /// <summary>Once per character: takes out quests kept the old way, which no board can find any more.</summary>
        private static void Tidy(Player p)
        {
            if (s_tidied == p || p.m_customData == null) return;
            s_tidied = p;
            foreach (string k in p.m_customData.Keys.Where(k => k.StartsWith(K_PlayerOld, StringComparison.Ordinal)).ToList()) p.m_customData.Remove(k);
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
                if (f.Length < 7 || (f[0] != "h" && f[0] != "t")) continue;
                var q = new Quest { Kind = f[0] == "h" ? Kind.Hunt : Kind.Trophy, Target = f[1] };
                int.TryParse(f[2], out q.Amount);
                int.TryParse(f[3], out q.Count);
                int.TryParse(f[4], out q.Tier);
                q.Taken = f[5] == "1";
                q.By = f[6];
                if (q.Live) list.Add(q);
            }
            return list;
        }

        private void Save(Player p, List<Quest> list, long day)
        {
            p.m_customData[Key] = string.Join(";", new[] { "d|" + day }.Concat(list.Select(q =>
                $"{(q.Kind == Kind.Hunt ? "h" : "t")}|{q.Target}|{q.Amount}|{q.Count}|{q.Tier}|{(q.Taken ? 1 : 0)}|{q.By ?? ""}")));
        }

        private void Save(Player p, List<Quest> list)
        {
            Load(p, out long day);
            Save(p, list, day);
        }

        /// <summary>The player's quests here, with the new ones due since their last look added.</summary>
        private List<Quest> Mine(Player p)
        {
            Tidy(p);
            List<Quest> list = Load(p, out long day);
            long today = Today;
            bool asked = Asked(p, list, today); // quests the settlement's workers ask for
            if (day >= 0 && day >= today) { if (asked) Save(p, list, day); return list; }
            long days = day < 0 ? 1 : today - day;
            int add = (int)Math.Min((long)Max, days * PerDay);
            for (int k = 0; k < add; k++)
            {
                if (list.Count(q => string.IsNullOrEmpty(q.By)) >= Max) // workers' requests don't take room
                {
                    int old = list.FindIndex(q => !q.Taken && string.IsNullOrEmpty(q.By)); // the oldest quest not taken makes room (not one a worker asked for)
                    if (old < 0) break;
                    list.RemoveAt(old);
                }
                Quest n = Pick(p, list, TiersFor(p), QuestRules.EliteTurn(today, PerDay, add, k));
                if (!n.Live) break;
                list.Add(n);
            }
            Save(p, list, today);
            return list;
        }

        // ---------- progression ----------

        /// <summary>The highest boss tier this player has beaten, or -1 for none.</summary>
        internal static int LastBoss(Player p)
        {
            int best = -1;
            for (int i = 0; i < BiomeInfo.BossKeys.Length; i++)
            {
                bool beaten = p.HaveUniqueKey(BiomeInfo.BossKeys[i]);
                if (!beaten)
                {
                    ItemDrop.ItemData.SharedData t = Errands.ItemShared(BiomeInfo.BossTrophies[i]);
                    beaten = t != null && p.m_knownMaterial != null && p.m_knownMaterial.Contains(t.m_name);
                }
                if (beaten) best = i;
            }
            return best;
        }

        /// <summary>The biome tiers this player gets quests from: the last boss's biome and the next.</summary>
        private static int[] TiersFor(Player p) => JoinRules.Tiers(LastBoss(p), QuestRules.Hunts.Length);

        // ---------- picking quests ----------

        // ---------- quests workers ask for ----------

        private static string Clean(string s) => (s ?? "").Replace("|", "").Replace(";", "").Replace("=", "").Replace(",", "");

        /// <summary>The biome this player is working towards: the one after their last boss (the Meadows with none).</summary>
        private static int Progressing(Player p) => Mathf.Clamp(LastBoss(p) + 1, 0, QuestRules.Hunts.Length - 1);

        /// <summary>
        /// While a Steward works in this board's settlement, each worker above level 10 asks for one quest a game day, from
        /// the biome the player is working towards. Their quest stays until it's done or abandoned, beside the daily ones.
        /// True when one was added. Who asked on which day is kept with the player's quests here.
        /// </summary>
        private bool Asked(Player p, List<Quest> list, long today)
        {
            if (!VillagerConfig.StewardQuests.Value) return false;
            SettlementBanner banner = Banner;
            if (banner == null) return false;
            Vector3 home = banner.transform.position;
            List<Villager> workers = Requests.Around(home, SettlementBanner.RangeAt(home)).Where(v => v.IsValid && v.CurrentMode == Villager.Mode.Work).ToList();
            if (!workers.Any(v => v.Holds(Villager.JobType.Steward))) return false;
            string key = Key + "_asked";
            var days = new Dictionary<string, long>();
            if (p.m_customData.TryGetValue(key, out string s))
                foreach (string part in s.Split(','))
                {
                    string[] f = part.Split('=');
                    if (f.Length == 2 && long.TryParse(f[1], out long d)) days[f[0]] = d;
                }
            bool added = false;
            foreach (Villager v in workers.Where(v => Leveling.Level(v) > 10).OrderBy(v => v.VName))
            {
                string name = Clean(v.VName);
                if (list.Any(q => q.By == name)) continue;
                if (days.TryGetValue(name, out long d) && d >= today) continue;
                Quest n = Pick(p, list, new[] { Progressing(p) }, UnityEngine.Random.value < 1f / 3f);
                if (!n.Live) break;
                n.By = name;
                list.Add(n);
                days[name] = today;
                added = true;
            }
            if (added) p.m_customData[key] = string.Join(",", days.Where(kv => kv.Value >= today - 3).Select(kv => kv.Key + "=" + kv.Value));
            return added;
        }

        private Quest Pick(Player p, List<Quest> have, int[] tiers, bool elite)
        {
            var taken = new HashSet<string>(have.Select(q => q.Target), StringComparer.OrdinalIgnoreCase);
            var hunts = new List<Quest>();
            var trophies = new List<Quest>();
            foreach (int tier in tiers)
            {
                IEnumerable<Errands.Errand> lines = QuestRules.Hunts[tier].Split(',').Select(x => Errands.ParseLine("slay " + x.Trim()))
                    .Concat(Errands.Lines(tier));
                foreach (Errands.Errand e in lines)
                {
                    if (!Errands.Usable(e)) continue;
                    if (e.Slay)
                    {
                        if (!have.Any(h => QuestRules.Same(h.Target, e.Target)) && !hunts.Any(h => QuestRules.Same(h.Target, e.Target)))
                            hunts.Add(new Quest { Kind = Kind.Hunt, Target = e.Target, Amount = e.Amount, Tier = tier });
                        if (QuestRules.Starred(e.Target)) continue; // a trophy doesn't show whether it had a star
                        string t = Errands.TrophyOf(e.Target);
                        if (t != null && !taken.Contains(t) && trophies.All(x => x.Target != t))
                            trophies.Add(new Quest { Kind = Kind.Trophy, Target = t, Amount = QuestRules.Trophies(e.Amount, CreatureWorth.Elite(e.Target, tier)), Tier = tier });
                    }
                    else if (!taken.Contains(e.Target) && trophies.All(x => x.Target != e.Target))
                        trophies.Add(new Quest { Kind = Kind.Trophy, Target = e.Target, Amount = Mathf.Clamp(e.Amount, 1, 3), Tier = tier });
                }
            }
            // the other sort when there are none of this one left to offer
            if (hunts.Concat(trophies).Any(q => IsElite(q) == elite))
            {
                hunts.RemoveAll(q => IsElite(q) != elite);
                trophies.RemoveAll(q => IsElite(q) != elite);
            }
            bool trophy = trophies.Count > 0 && (hunts.Count == 0 || UnityEngine.Random.value < 0.5f);
            List<Quest> from = trophy ? trophies : hunts;
            if (from.Count == 0) return new Quest();
            Quest picked = from[UnityEngine.Random.Range(0, from.Count)];
            if (picked.Kind == Kind.Hunt && QuestRules.Starred(picked.Target))
                picked.Amount = QuestRules.KillsToCap(picked.Amount, KillOf(picked), VillagerConfig.QuestCoinMultiplier.Value, VillagerConfig.QuestCoinCap.Value);
            if (picked.Kind == Kind.Hunt) picked.Count = Errands.KillCount(p, picked.Target);
            return picked;
        }

        // ---------- what the window shows ----------

        private static int Done(Quest q, Player p) =>
            q.Kind == Kind.Hunt ? (q.Taken ? Mathf.Clamp(Errands.KillCount(p, q.Target) - q.Count, 0, q.Amount) : 0) : Mathf.Min(q.Count, q.Amount);

        private static string Describe(Quest q) =>
            (string.IsNullOrEmpty(q.By) ? "" : q.By + " asks: ")
            + (q.Kind == Kind.Hunt ? $"Kill {q.Amount} {Errands.CreatureName(q.Target, q.Amount)}"
            : $"Bring {q.Amount} {Errands.ItemName(q.Target)}");

        private static string Where(Quest q) => BiomeInfo.Names[Mathf.Clamp(q.Tier, 0, BiomeInfo.Names.Length - 1)];

        private static string IdOf(Quest q) => (q.Kind == Kind.Hunt ? "h:" : "t:") + q.Target;

        /// <summary>One quest as the board window shows it.</summary>
        internal struct Note
        {
            public string Id, Title, Biome, Icon;
            public string Reward;  // what finishing it gives, for the row's hover
            public string Pay;     // the same in short, on the row
            public bool Elite;
            public bool Hunt, Taken;
            public bool Villager;  // a worker's request (the Villagers tab), else official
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
                : Banner == null ? "Put the quest board inside a settlement (near its settlement stone) to get quests"
                : Uid == 0L ? "The first notices are going up. Try again in a moment" : "";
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
                    Villager = !string.IsNullOrEmpty(q.By), Reward = RewardOf(q), Elite = IsElite(q),
                    Pay = string.IsNullOrEmpty(q.By) ? $"{CoinsFor(q)} coins" : $"{XpFor(q):0} experience",
                    Icon = q.Kind == Kind.Hunt ? Errands.TrophyOf(q.Target) : q.Target,
                    Done = Done(q, p), Amount = q.Amount, Carried = q.Kind == Kind.Trophy ? Trophies(p, q.Target).Sum(it => it.m_stack) : 0,
                });
            return notes;
        }

        internal static string Biomes(Player p) => string.Join(" and ", TiersFor(p).Select(t => BiomeInfo.Names[t]));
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

        internal static string RewardText() =>
            "an official quest pays coins and cheers the settlement up a little; a villager's request cheers that villager up and teaches them. " +
            "Tougher, harder-hitting and rarer creatures give more, as do bigger hunts. About one quest in three is elite: a dangerous creature or one with 2 stars or more, for a bonus on top";

        // ---------- rewards ----------

        /// <summary>The creature a quest is about: a trophy's is the one that drops it.</summary>
        private static string CreatureOf(Quest q) => (q.Kind == Kind.Hunt ? q.Target : Errands.DropperOf(q.Target, out _)) ?? "";

        private static bool IsElite(Quest q) => CreatureWorth.Elite(CreatureOf(q), q.Tier);

        /// <summary>What one kill of the quest's creature is worth, rarity and the elite bonus included.</summary>
        private static float KillOf(Quest q)
        {
            string creature = CreatureOf(q);
            return QuestRules.Total(1f, CreatureWorth.Of(creature, q.Tier), CreatureWorth.Rarity(creature), IsElite(q), VillagerConfig.QuestEliteBonus.Value);
        }

        /// <summary>What the whole quest is worth, which its coins and experience go by. A trophy adds what a trader would pay for it.</summary>
        private static float TotalOf(Quest q) => q.Kind == Kind.Hunt
            ? QuestRules.HuntTotal(q.Amount, KillOf(q), IsElite(q))
            : QuestRules.TrophyTotal(q.Amount, KillOf(q), CreatureWorth.Trophy(q.Target));

        private static readonly float[] DefaultXp = { 100f, 200f, 300f, 500f, 800f, 1200f, 2000f, 4000f };

        /// <summary>A biome's number in a setting's comma list; the built-in one where the list has none.</summary>
        private static float ByBiome(string setting, float[] fallback, int tier)
        {
            string[] parts = (setting ?? "").Split(',');
            int i = Mathf.Clamp(tier, 0, fallback.Length - 1);
            return i < parts.Length && float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ? Mathf.Max(0f, x) : fallback[i];
        }

        private static int CoinsFor(Quest q) => QuestRules.Coins(TotalOf(q), VillagerConfig.QuestCoinMultiplier.Value, VillagerConfig.QuestCoinCap.Value);
        private static float XpFor(Quest q) =>
            QuestRules.Xp(ByBiome(VillagerConfig.QuestXpByBiome.Value, DefaultXp, q.Tier), QuestRules.Size(TotalOf(q), CreatureWorth.Ordinary(q.Tier)));

        private static string RewardOf(Quest q) =>
            string.IsNullOrEmpty(q.By)
                ? $"{CoinsFor(q)} coins, and the settlement cheers up a little"
                : $"{q.By} cheers up and learns {XpFor(q):0} experience";

        /// <summary>The worker who asked for this quest, if they're about the settlement.</summary>
        private static Villager Asker(Vector3 home, string name) =>
            Requests.Around(home, SettlementBanner.RangeAt(home)).FirstOrDefault(v => v.IsValid && Clean(v.VName) == name);

        private static void GiveCoins(Player p, int n)
        {
            GameObject coin = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab("Coins") : null;
            if (coin == null || n <= 0) return;
            Inventory inv = p.GetInventory();
            if (inv.CanAddItem(coin, n)) { inv.AddItem(coin, n); return; }
            GameObject drop = Instantiate(coin, p.transform.position + p.transform.forward + Vector3.up, Quaternion.identity);
            ItemDrop d = drop.GetComponent<ItemDrop>();
            if (d != null) d.m_itemData.m_stack = n;
        }

        // ---------- abandoning ----------

        private static float OfficialMood => Mathf.Max(0f, VillagerConfig.QuestHappiness.Value);
        private static float AskerMood => Mathf.Max(0f, VillagerConfig.QuestAskerHappiness.Value);

        internal static string AbandonCostText() =>
            Needs.On ? "costs some cheer: the settlement's for an official quest, the asker's for a villager's request" : "costs nothing";

        /// <summary>Gives up a taken quest: the settlement's workers lose half an official quest's cheer, or the asker half of theirs.</summary>
        internal bool Abandon(Player p, string id, out string msg)
        {
            if (!Find(p, id, out List<Quest> all, out int i, out msg)) return false;
            Quest q = all[i];
            if (!q.Taken) { msg = "You haven't taken that one"; return false; }
            Vector3 home = Banner.transform.position;
            if (string.IsNullOrEmpty(q.By))
            {
                if (OfficialMood > 0f)
                    foreach (Villager v in Requests.Around(home, SettlementBanner.RangeAt(home)).Where(v => v.CurrentMode == Villager.Mode.Work))
                        v.m_nview.InvokeRPC(Needs.CheerRpc, -OfficialMood * 0.5f);
            }
            else
            {
                Villager asker = Asker(home, q.By);
                if (asker != null && AskerMood > 0f) asker.m_nview.InvokeRPC(Needs.CheerRpc, -AskerMood * 0.5f);
            }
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
            Saga.Note(home, $"{p.GetPlayerName()} finished a quest from the board: {Describe(q)}");
            Supplies.Tell(home, $"{p.GetPlayerName()} finished the quest: {Describe(q)}");
            string reward;
            if (string.IsNullOrEmpty(q.By))
            {
                // an official quest: coins (from the world, like Haldor's) and a little cheer for every worker
                int coins = CoinsFor(q);
                GiveCoins(p, coins);
                if (OfficialMood > 0f)
                    foreach (Villager v in Requests.Around(home, SettlementBanner.RangeAt(home)).Where(v => v.CurrentMode == Villager.Mode.Work))
                        v.m_nview.InvokeRPC(Needs.CheerRpc, OfficialMood);
                reward = coins > 0 ? $". {coins} coins" : "";
            }
            else
            {
                // a villager's request: cheer and experience for the one who asked
                Villager asker = Asker(home, q.By);
                float xp = XpFor(q);
                if (asker != null)
                {
                    if (AskerMood > 0f) asker.m_nview.InvokeRPC(Needs.CheerRpc, AskerMood);
                    Leveling.Give(asker, xp, Leveling.Source.Quest);
                    reward = $". {asker.VName} learns {xp:0} experience";
                }
                else reward = $". {q.By} isn't about the settlement to thank you";
            }
            return $"Quest done: {Describe(q)}{reward}";
        }
    }
}
