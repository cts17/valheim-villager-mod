using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;

namespace Villagers
{
    /// <summary>What wanderers of one biome are like (0.23.0).</summary>
    internal class BiomeHire
    {
        public string Id;            // meadows, blackforest, ...
        public int Tier;             // 0 for Meadows up to 7 for the Deep North
        public bool Spawn = true;
        public int LevelMin = 1, LevelMax = 3;
        public List<string> Weapons = new List<string>();   // one of these
        public List<string> Armor = new List<string>();     // each piece with ArmorChance
        public int ArmorChance = 100;                       // percent
        public List<KeyValuePair<string, int>> Extras = new List<KeyValuePair<string, int>>(); // always (shield, arrows)
        public List<KeyValuePair<string, int>> Food = new List<KeyValuePair<string, int>>();
        public int Cost = 500;                              // 0.24.0: coins to hire
        public List<string> Quests = new List<string>();    // 0.24.0: "fetch Item:amount" or "slay Creature:count"
        public bool QuestsSet;                              // the file gave this biome's quests (replacing the defaults)
    }

    /// <summary>
    /// 0.23.0: the hiring file, BepInEx/config/villagers.hiring.yaml. One section per biome says whether wanderers
    /// spawn there, the levels they start at, and the weapons, armour and food they carry. Written with the defaults
    /// when it's missing, read again within 3 s of an edit, and on a server sent to every player (like the trader file).
    /// Whether a biome spawns wanderers at all is read when the game starts (the game sets its spawn list then).
    /// </summary>
    internal class HiringConfig
    {
        public const string FileName = "villagers.hiring.yaml";
        public const string AskRpc = "VLG_HiringAsk";
        public const string TextRpc = "VLG_HiringText";

        public static readonly string[] Ids = { "meadows", "blackforest", "swamp", "mountain", "plains", "mistlands", "ashlands", "deepnorth" };
        public static readonly string[] Names = { "Meadows", "Black Forest", "Swamp", "Mountain", "Plains", "Mistlands", "Ashlands", "Deep North" };
        public static readonly Heightmap.Biome[] GameBiomes =
        {
            Heightmap.Biome.Meadows, Heightmap.Biome.BlackForest, Heightmap.Biome.Swamp, Heightmap.Biome.Mountain,
            Heightmap.Biome.Plains, Heightmap.Biome.Mistlands, Heightmap.Biome.AshLands, Heightmap.Biome.DeepNorth
        };

        public readonly Dictionary<string, BiomeHire> Biomes = new Dictionary<string, BiomeHire>();
        public string Text = "";

        // 0.24.0: settings
        public bool HireWithFood = false;
        public int QuestDiscount = 50;   // percent off the coin cost once a wanderer's errand is done

        private static HiringConfig s_current;
        private static HiringConfig s_fromServer;
        private static DateTime s_fileTime = DateTime.MinValue;
        private static float s_nextCheck;
        private static bool s_asked;

        public static string FilePath => Path.Combine(Paths.ConfigPath, FileName);

        public static HiringConfig Current
        {
            get
            {
                if (s_fromServer != null && !Net.IsServer) return s_fromServer;
                if (s_current == null || Time.realtimeSinceStartup >= s_nextCheck) ReadFile();
                return s_current;
            }
        }

        /// <summary>The biome section for a tier (0 Meadows .. 7 Deep North), never null.</summary>
        public BiomeHire Tier(int tier)
        {
            tier = Mathf.Clamp(tier, 0, Ids.Length - 1);
            return Biomes.TryGetValue(Ids[tier], out BiomeHire b) ? b : Defaults(tier);
        }

        /// <summary>The tier of the biome at a position: 0 for the Meadows (and the ocean or anything unknown) up to 7.</summary>
        public static int TierAt(Vector3 pos)
        {
            if (WorldGenerator.instance == null) return 0;
            Heightmap.Biome b = WorldGenerator.instance.GetBiome(pos);
            int i = Array.IndexOf(GameBiomes, b);
            return i < 0 ? 0 : i;
        }

        /// <summary>Biomes wanderers spawn in, for the game's spawn list (read once at start).</summary>
        public static Heightmap.Biome SpawnMask()
        {
            HiringConfig c = Current;
            Heightmap.Biome mask = Heightmap.Biome.None;
            for (int t = 0; t < Ids.Length; t++)
                if (c.Tier(t).Spawn) mask |= GameBiomes[t];
            return mask;
        }

        private static void ReadFile()
        {
            s_nextCheck = Time.realtimeSinceStartup + 3f;
            try
            {
                string path = FilePath;
                if (!File.Exists(path))
                {
                    File.WriteAllText(path, DefaultText());
                    Plugin.Log.LogInfo($"Villagers: wrote the default hiring file to {path}");
                }
                DateTime t = File.GetLastWriteTimeUtc(path);
                if (s_current != null && t == s_fileTime) return;
                s_fileTime = t;
                HiringConfig c = Parse(File.ReadAllText(path), "the hiring file");
                bool changed = s_current != null;
                s_current = c;
                Plugin.Log.LogInfo($"Villagers: read {FileName}: wanderers spawn in {string.Join(", ", Enumerable.Range(0, Ids.Length).Where(i => c.Tier(i).Spawn).Select(i => Names[i]))}");
                if (changed && Net.IsServer) SendToAll();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Villagers: couldn't read {FileName}: {e.Message}");
                if (s_current == null) s_current = Parse(DefaultText(), "the built-in defaults");
            }
        }

        // ---------- multiplayer ----------

        public static void Register()
        {
            ZRoutedRpc.instance.Register(AskRpc, RPC_Ask);
            ZRoutedRpc.instance.Register<string>(TextRpc, RPC_Text);
        }

        public static void ServerTick()
        {
            if (s_current == null || Time.realtimeSinceStartup >= s_nextCheck) ReadFile();
        }

        public static void Tick()
        {
            if (s_asked || ZNet.instance == null || ZRoutedRpc.instance == null || Net.IsServer || Player.m_localPlayer == null) return;
            long server = Net.ServerUid;
            if (server == 0L) return;
            s_asked = true;
            ZRoutedRpc.instance.InvokeRoutedRPC(server, AskRpc);
        }

        private static void RPC_Ask(long sender)
        {
            if (!Net.IsServer) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, TextRpc, Current.Text);
        }

        private static void SendToAll()
        {
            if (ZRoutedRpc.instance == null || s_current == null) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, TextRpc, s_current.Text);
        }

        private static void RPC_Text(long sender, string text)
        {
            if (Net.IsServer || sender != Net.ServerUid || string.IsNullOrEmpty(text)) return;
            s_fromServer = Parse(text, "the server's hiring file");
            Plugin.Log.LogInfo("Villagers: using the server's hiring file");
        }

        internal static void ResetWorld()
        {
            s_fromServer = null;
            s_asked = false;
        }

        // ---------- reading ----------

        private static string Unquote(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length >= 2 && ((s[0] == '"' && s[s.Length - 1] == '"') || (s[0] == '\'' && s[s.Length - 1] == '\'')))
                s = s.Substring(1, s.Length - 2);
            return s.Trim();
        }

        private static bool Bool(string v, bool fallback)
        {
            switch (v.ToLowerInvariant())
            {
                case "true": case "yes": case "on": case "1": return true;
                case "false": case "no": case "off": case "0": return false;
                default: return fallback;
            }
        }

        private static List<string> Items(string v) =>
            v.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

        private static List<KeyValuePair<string, int>> Amounts(string v)
        {
            var list = new List<KeyValuePair<string, int>>();
            foreach (string part in Items(v))
            {
                int colon = part.IndexOf(':');
                if (colon < 0) { list.Add(new KeyValuePair<string, int>(part, 1)); continue; }
                int.TryParse(part.Substring(colon + 1).Trim(), out int n);
                list.Add(new KeyValuePair<string, int>(part.Substring(0, colon).Trim(), Mathf.Max(1, n)));
            }
            return list;
        }

        public static HiringConfig Parse(string text, string where)
        {
            var c = new HiringConfig { Text = text ?? "" };
            for (int t = 0; t < Ids.Length; t++) c.Biomes[Ids[t]] = Defaults(t);
            string section = null;
            string[] lines = c.Text.Replace("\r", "").Split('\n');
            for (int n = 0; n < lines.Length; n++)
            {
                string raw = lines[n].Replace("\t", "  ");
                int hash = raw.IndexOf('#');
                if (hash >= 0) raw = raw.Substring(0, hash);
                if (raw.Trim().Length == 0) continue;
                int indent = raw.Length - raw.TrimStart(' ').Length;
                string body = raw.Trim();
                int colon = body.IndexOf(':');
                if (colon <= 0)
                {
                    VLog.Once($"hiring-line-{n}", $"{where}, line {n + 1}: can't read '{body}'");
                    continue;
                }
                string key = Unquote(body.Substring(0, colon)).ToLowerInvariant();
                string value = Unquote(body.Substring(colon + 1));
                if (indent == 0) { section = TraderConfig.NormBiome(key); if (value.Length == 0) continue; }
                try { c.Take(section, key, value, where, n + 1); }
                catch (Exception e) { VLog.Once($"hiring-line-{n}", $"{where}, line {n + 1}: {e.Message}"); }
            }
            return c;
        }

        /// <summary>Reads one "key: value" line of a section. Settings and the 0.24.0 keys are read in the partial below.</summary>
        private void Take(string section, string key, string value, string where, int line)
        {
            if (section == null) return;
            if (TakeSetting(section, key, value)) return;
            if (!Biomes.TryGetValue(section, out BiomeHire b))
            {
                VLog.Once($"hiring-biome-{section}", $"{where}, line {line}: '{section}' isn't one of: {string.Join(", ", Ids)}");
                return;
            }
            switch (key)
            {
                case "spawn": b.Spawn = Bool(value, b.Spawn); break;
                case "levels":
                {
                    string[] parts = value.Split('-');
                    if (int.TryParse(parts[0].Trim(), out int lo))
                    {
                        int hi = parts.Length > 1 && int.TryParse(parts[1].Trim(), out int h) ? h : lo;
                        b.LevelMin = Mathf.Clamp(lo, 1, Leveling.MaxLevel);
                        b.LevelMax = Mathf.Clamp(hi, b.LevelMin, Leveling.MaxLevel);
                    }
                    break;
                }
                case "weapons": b.Weapons = Items(value); break;
                case "armor": case "armour": b.Armor = Items(value); break;
                case "armor_chance": case "armour_chance": if (int.TryParse(value, out int ch)) b.ArmorChance = Mathf.Clamp(ch, 0, 100); break;
                case "extras": b.Extras = Amounts(value); break;
                case "food": b.Food = Amounts(value); break;
                default:
                    if (!TakeMore(b, key, value)) VLog.Once($"hiring-key-{section}-{key}", $"{where}, line {line}: unknown setting '{key}'");
                    break;
            }
        }

        /// <summary>Settings section (0.24.0 adds to it). False when this isn't the settings section.</summary>
        private bool TakeSetting(string section, string key, string value) => section == "settings" && TakeSettingLine(key, value);

        private bool TakeSettingLine(string key, string value)
        {
            switch (key)
            {
                case "hire_with_food": HireWithFood = Bool(value, HireWithFood); break;
                case "quest_discount": if (int.TryParse(value, out int d)) QuestDiscount = Mathf.Clamp(d, 0, 100); break;
                default: VLog.Once($"hiring-setting-{key}", $"hiring file: unknown setting '{key}'"); break;
            }
            return true;
        }

        /// <summary>0.24.0: cost and errands. "quest" lines add up; the first one replaces the built-in list.</summary>
        private bool TakeMore(BiomeHire b, string key, string value)
        {
            switch (key)
            {
                case "cost": if (int.TryParse(value, out int c)) b.Cost = Mathf.Max(0, c); return true;
                case "quest":
                case "quests":
                    if (!b.QuestsSet) { b.Quests.Clear(); b.QuestsSet = true; }
                    foreach (string q in value.Split(';').Select(x => x.Trim()).Where(x => x.Length > 0)) b.Quests.Add(q);
                    return true;
                default: return false;
            }
        }

        /// <summary>The coins a wanderer of this tier costs: 500 in the Meadows and 500 more per biome after it.</summary>
        public static int DefaultCost(int tier) => 500 * (tier + 1);

        // 0.60.3: kills and trophies only (no "bring" errands for other items).
        private static readonly string[] DefaultQuests =
        {
            "slay Neck:4; slay Boar:5; fetch TrophyBoar:1; fetch TrophyDeer:1",
            "slay Greydwarf:10; slay Skeleton:6; fetch TrophyGreydwarfBrute:1; fetch TrophySkeleton:1",
            "slay Draugr:8; slay Blob:6; fetch TrophyDraugr:1; fetch TrophyLeech:1",
            "slay Wolf:6; slay Hatchling:4; fetch TrophyWolf:1; fetch TrophyHatchling:1",
            "slay Goblin:6; slay Deathsquito:4; fetch TrophyLox:1; fetch TrophyGoblin:1",
            "slay Seeker:5; slay Tick:6; fetch TrophySeeker:1; fetch TrophyTick:1",
            "slay Charred:6; slay Asksvin:4; fetch TrophyAsksvin:1; fetch TrophyCharredMelee:1",
            "slay Charred:6; slay Asksvin:4; fetch TrophyAsksvin:1; fetch TrophyCharredMelee:1",
        };

        /// <summary>The built-in errand lines of a biome tier (used when the hiring file's have none that can be used).</summary>
        internal static IEnumerable<string> BuiltInQuests(int tier) =>
            DefaultQuests[Mathf.Clamp(tier, 0, DefaultQuests.Length - 1)].Split(';').Select(x => x.Trim()).Where(x => x.Length > 0);

        // ---------- defaults ----------

        private static readonly string[][] DefaultWeapons =
        {
            new[] { "Club", "AxeStone", "KnifeFlint", "SpearFlint" },
            new[] { "SwordBronze", "AxeBronze", "MaceBronze", "SpearBronze", "AtgeirBronze" },
            new[] { "SwordIron", "AxeIron", "MaceIron", "AtgeirIron", "SpearElderbark" },
            new[] { "SwordSilver", "MaceSilver", "SpearWolfFang" },
            new[] { "SwordBlackmetal", "AxeBlackMetal", "MaceNeedle", "AtgeirBlackmetal" },
            new[] { "SwordMistwalker", "AxeJotunBane", "SpearCarapace", "AtgeirHimminAfl" },
            new[] { "SwordNiedhogg", "AxeBerzerkr", "MaceEldner", "SpearSplitner" },
            new[] { "SwordNiedhogg", "AxeBerzerkr", "MaceEldner", "SpearSplitner" },
        };
        private static readonly string[][] DefaultArmor =
        {
            new[] { "ArmorRagsChest", "ArmorRagsLegs", "ArmorLeatherChest", "ArmorLeatherLegs", "HelmetLeather" },
            new[] { "HelmetBronze", "ArmorBronzeChest", "ArmorBronzeLegs", "CapeDeerHide" },
            new[] { "HelmetIron", "ArmorIronChest", "ArmorIronLegs", "CapeTrollHide" },
            new[] { "HelmetDrake", "ArmorWolfChest", "ArmorWolfLegs", "CapeWolf" },
            new[] { "HelmetPadded", "ArmorPaddedCuirass", "ArmorPaddedGreaves", "CapeLinen" },
            new[] { "HelmetCarapace", "ArmorCarapaceChest", "ArmorCarapaceLegs", "CapeFeather" },
            new[] { "HelmetFlametal", "ArmorFlametalChest", "ArmorFlametalLegs", "CapeAsh" },
            new[] { "HelmetFlametal", "ArmorFlametalChest", "ArmorFlametalLegs", "CapeAsh" },
        };
        private static readonly int[] DefaultArmorChance = { 35, 60, 100, 100, 100, 100, 100, 100 };
        private static readonly string[] DefaultExtras =
        {
            "",
            "ShieldBronzeBuckler",
            "ShieldBanded",
            "ShieldSilver",
            "ShieldBlackmetal",
            "ShieldCarapace",
            "ShieldFlametal",
            "ShieldFlametal",
        };
        private static readonly string[] DefaultFood =
        {
            "Raspberry:5, CookedMeat:2",
            "QueensJam:3, DeerStew:3, CookedMeat:3",
            "Sausages:3, TurnipStew:3, BlackSoup:3",
            "OnionSoup:3, WolfMeatSkewer:3, Eyescream:3",
            "LoxPie:3, BloodPudding:3, FishWraps:3",
            "MeatPlatter:3, MisthareSupreme:3, Salad:3",
            "PiquantPie:3, ScorchingMedley:3, SizzlingBerryBroth:3",
            "PiquantPie:3, ScorchingMedley:3, SizzlingBerryBroth:3",
        };

        /// <summary>Levels 1-3 in the Meadows and 3 more for each biome after it, up to level 20.</summary>
        public static int DefaultLevelMin(int tier) => Mathf.Min(1 + 3 * tier, Leveling.MaxLevel);
        public static int DefaultLevelMax(int tier) => Mathf.Min(3 + 3 * tier, Leveling.MaxLevel);

        private static BiomeHire Defaults(int tier)
        {
            return new BiomeHire
            {
                Id = Ids[tier],
                Tier = tier,
                Spawn = true,
                LevelMin = DefaultLevelMin(tier),
                LevelMax = DefaultLevelMax(tier),
                Weapons = DefaultWeapons[tier].ToList(),
                Armor = DefaultArmor[tier].ToList(),
                ArmorChance = DefaultArmorChance[tier],
                Extras = Amounts(DefaultExtras[tier]),
                Food = Amounts(DefaultFood[tier]),
                Cost = DefaultCost(tier),
                Quests = DefaultQuests[tier].Split(';').Select(x => x.Trim()).Where(x => x.Length > 0).ToList(),
            };
        }

        public static string DefaultText()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("# Villagers hiring file (0.24.0). One section per biome, from the Meadows to the Deep North.\n");
            sb.Append("#   spawn:        whether wanderers spawn in this biome (read when the game starts)\n");
            sb.Append("#   levels:       the levels a new wanderer starts at, low-high (1 to 20)\n");
            sb.Append("#   weapons:      a wanderer carries one of these\n");
            sb.Append("#   armor:        and each of these pieces, with armor_chance percent chance each\n");
            sb.Append("#   extras:       always carried (shields, arrows), Item:amount\n");
            sb.Append("#   food:         always carried, Item:amount\n");
            sb.Append("#   cost:         coins to hire one (0.24.0)\n");
            sb.Append("#   quest:        an errand a wanderer can give, one per line: slay Creature:count, or fetch Trophy:amount\n");
            sb.Append("#                 (slay counts creatures whose game name starts with Creature; fetch takes trophies only,\n");
            sb.Append("#                 other items are ignored). Each wanderer picks one. Quest boards use the slay lines too.\n");
            sb.Append("# Names are the game's item and creature names. An unknown item is skipped with a line in the log.\n");
            sb.Append("# On a server, the server's copy is sent to everyone.\n\n");
            sb.Append("settings:\n");
            sb.Append("  hire_with_food: false   # true: a wanderer can also be hired with food (HireFoodAmount of one food), as before 0.24.0\n");
            sb.Append("  quest_discount: 50      # percent off the coins once you've done a wanderer's errand\n\n");
            for (int t = 0; t < Ids.Length; t++)
            {
                BiomeHire b = Defaults(t);
                sb.Append($"{Ids[t]}:   # {Names[t]}\n");
                sb.Append("  spawn: true\n");
                sb.Append($"  levels: {b.LevelMin}-{b.LevelMax}\n");
                sb.Append($"  weapons: {string.Join(", ", b.Weapons)}\n");
                sb.Append($"  armor: {string.Join(", ", b.Armor)}\n");
                sb.Append($"  armor_chance: {b.ArmorChance}\n");
                if (b.Extras.Count > 0) sb.Append($"  extras: {string.Join(", ", b.Extras.Select(kv => kv.Value > 1 ? $"{kv.Key}:{kv.Value}" : kv.Key))}\n");
                sb.Append($"  food: {string.Join(", ", b.Food.Select(kv => $"{kv.Key}:{kv.Value}"))}\n");
                sb.Append($"  cost: {b.Cost}\n");
                foreach (string q in b.Quests) sb.Append($"  quest: {q}\n");
                if (t == Ids.Length - 1) sb.Append("  # the game has no Deep North gear yet, so this uses the Ashlands set\n");
                sb.Append("\n");
            }
            return sb.ToString();
        }
    }
}
