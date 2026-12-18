using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;

namespace Villagers
{
    /// <summary>A trader setting read from villagers.traders.yaml, used like a config entry (.Value).</summary>
    internal sealed class TraderValue<T>
    {
        private readonly Func<TraderConfig, T> m_get;
        public TraderValue(Func<TraderConfig, T> get) { m_get = get; }
        public T Value => m_get(TraderConfig.Current);
    }

    /// <summary>One biome's stock in the traders file.</summary>
    internal class BiomeStock
    {
        public string Id;       // normalised: lower case, no spaces
        public string Name;     // as written in the file
        public string Unlock = "";  // boss key that opens this biome's stock
        public string Full;         // 0.39.0: gate discovered: boss key that opens the whole list ("never": none). null = the built-in default
        public List<VillagerConfig.StockLine> Sells = new List<VillagerConfig.StockLine>();
    }

    /// <summary>
    /// 0.18.0: everything about traders lives in its own file, BepInEx/config/villagers.traders.yaml, instead of
    /// villagers.valheim.cfg: the settings, what each biome's trader sells, what traders buy, and which boss opens
    /// each item's age. The file is written with the defaults the first time the game starts with 0.18.0, and read
    /// again whenever it changes (checked every few seconds), so you can edit it while playing.
    ///
    /// In multiplayer the server's file counts: a player's game asks the server for its copy on joining, and the
    /// server sends it again to everyone when it changes. A player's own file is only used in their own worlds.
    ///
    /// The file is a small part of YAML: "key: value" lines, nested by indenting, # for comments. Lists of items are
    /// written on one line with commas. There's no YAML library in the game, so this is read by our own short reader;
    /// "- item" list lines and {braces} aren't understood (the log says which line it skipped).
    /// </summary>
    internal class TraderConfig
    {
        public const string FileName = "villagers.traders.yaml";
        public const string AskRpc = "VLG_TradersAsk";
        public const string TextRpc = "VLG_TradersText";

        // ---------- settings (defaults match the old .cfg) ----------
        public string Gate = "bosses"; // a file with no gate line keeps the old behaviour; the default file says discovered (0.39.0)
        public bool Window = true;
        public bool PaysOwner = true;
        public bool CoinsVanish = true; // 0.126.0: coins paid for goods go off to where the goods came from, as with Haldor
        public bool SkipsOwnGoods = true;
        public int DailyStock = 5;
        public bool ItemOfTheWeek = true;
        public int WeeklyStock = 2;
        public float WeeklyPrice = 0.75f;
        public float RisePerBuy = 0.1f;
        public float MaxRise = 0.5f;
        public bool SellsStorehouse = true;
        public float StorehouseMarkup = 2f;
        public bool BuysValuables = true;
        public int TrophyPrice = 10;
        public int DefaultDemand = 50;
        public float RecoveryDays = 3f;
        public int SellLimit = 200;        // 0.61.2: sales of one item that take its price to nothing (replaces each line's demand)
        public float SellLimitDays = 10f;  // 0.61.2: days for that to recover fully (replaces recoveryDays)

        public readonly Dictionary<string, BiomeStock> Biomes = new Dictionary<string, BiomeStock>();
        public readonly List<VillagerConfig.StockLine> Buys = new List<VillagerConfig.StockLine>();
        public readonly Dictionary<string, string> Ages = new Dictionary<string, string>(); // prefab lower case -> boss key
        public string Text = "";

        // ---------- the current copy ----------

        private static readonly ServerFile<TraderConfig> s_file = new ServerFile<TraderConfig>(FileName, "trader", AskRpc, TextRpc,
            () => DefaultText, Parse, c => c.Text,
            c => $"{c.Biomes.Count} biomes, {c.Biomes.Values.Sum(b => b.Sells.Count)} items for sale, {c.Buys.Count} bought");

        /// <summary>Goes up each time a new copy is read, so caches can tell.</summary>
        public static int Version => s_file.Version;
        public static string FilePath => s_file.FilePath;
        public static TraderConfig Current => s_file.Current;

        // ---------- multiplayer ----------

        public static void Register() => s_file.Register();
        public static void ServerTick() => s_file.ServerTick();
        public static void Tick() => s_file.Tick();
        internal static void ResetWorld() => s_file.ResetWorld();

        // ---------- reading ----------

        public static string NormBiome(string s) =>
            new string((s ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

        private static bool Bool(string v, bool fallback) => YamlLines.Bool(v, fallback);

        private static float Float(string v, float fallback) =>
            float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f) ? f : fallback;

        private static int Int(string v, int fallback) => int.TryParse(v, out int i) ? i : fallback;

        public static TraderConfig Parse(string text, string where)
        {
            var c = new TraderConfig { Text = text ?? "" };
            var stack = new List<KeyValuePair<int, string>>(); // (indent, key) of the open sections
            YamlLines.Read(c.Text, where, "traders", " (use 'Item: amount, price')", (indent, key, value, line) =>
            {
                while (stack.Count > 0 && stack[stack.Count - 1].Key >= indent) stack.RemoveAt(stack.Count - 1);
                if (value.Length == 0) { stack.Add(new KeyValuePair<int, string>(indent, key)); return; }
                c.Take(stack.Select(kv => kv.Value.ToLowerInvariant()).ToArray(), key, value, where, line);
            });
            return c;
        }

        private void Take(string[] path, string key, string value, string where, int line)
        {
            if (path.Length == 1 && path[0] == "settings") { Setting(key, value, where, line); return; }
            if (path.Length == 1 && path[0] == "ages")
            {
                string boss = VillagerConfig.BossKey(key);
                foreach (string item in value.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0))
                    Ages[item.ToLowerInvariant()] = boss;
                return;
            }
            if (path.Length == 1 && path[0] == "buys")
            {
                string[] f = value.Split(',').Select(x => x.Trim()).ToArray();
                Buys.Add(new VillagerConfig.StockLine
                {
                    Prefab = key,
                    Price = Mathf.Max(1, Int(f[0], 1)),
                    Stack = Mathf.Max(1, f.Length > 1 ? Int(f[1], DefaultDemand) : DefaultDemand),
                    GlobalKey = f.Length > 2 ? VillagerConfig.BossKey(f[2]) : ""
                });
                return;
            }
            if (path.Length == 2 && path[0] == "biomes")
            {
                BiomeStock b = Biome(path[1]);
                string k = key.ToLowerInvariant();
                if (k == "unlock") b.Unlock = value.ToLowerInvariant() == "none" ? "" : VillagerConfig.BossKey(value);
                else if (k == "full") b.Full = value.ToLowerInvariant() == "never" || value.ToLowerInvariant() == "none" ? TraderBiomes.Never : VillagerConfig.BossKey(value);
                else VLog.Once($"traders-line-{line}", $"{where}, line {line}: '{key}' isn't a biome setting (unlock, full, or a sells: list)");
                return;
            }
            if (path.Length == 3 && path[0] == "biomes" && path[2] == "sells")
            {
                BiomeStock b = Biome(path[1]);
                string[] f = value.Split(',').Select(x => x.Trim()).ToArray();
                if (f.Length < 2) throw new Exception($"'{key}: {value}' needs an amount and a price");
                b.Sells.Add(new VillagerConfig.StockLine
                {
                    Prefab = key,
                    Stack = Mathf.Max(1, Int(f[0], 1)),
                    Price = Mathf.Max(1, Int(f[1], 1)),
                    GlobalKey = f.Length > 2 ? VillagerConfig.BossKey(f[2]) : ""
                });
                return;
            }
            VLog.Once($"traders-line-{line}", $"{where}, line {line}: '{key}' isn't in a section this file knows (settings, biomes, buys, ages)");
        }

        private BiomeStock Biome(string name)
        {
            string id = NormBiome(name);
            if (!Biomes.TryGetValue(id, out BiomeStock b)) Biomes[id] = b = new BiomeStock { Id = id, Name = name };
            return b;
        }

        private void Setting(string key, string v, string where, int line)
        {
            switch (key.ToLowerInvariant())
            {
                case "gate": Gate = v.ToLowerInvariant(); break;
                case "window": Window = Bool(v, Window); break;
                case "paysowner": PaysOwner = Bool(v, PaysOwner); break;
                case "coinsvanish": CoinsVanish = Bool(v, CoinsVanish); break;
                case "skipsowngoods": SkipsOwnGoods = Bool(v, SkipsOwnGoods); break;
                case "dailystock": DailyStock = Int(v, DailyStock); break;
                case "itemoftheweek": ItemOfTheWeek = Bool(v, ItemOfTheWeek); break;
                case "weeklystock": WeeklyStock = Int(v, WeeklyStock); break;
                case "weeklyprice": WeeklyPrice = Float(v, WeeklyPrice); break;
                case "riseperbuy": RisePerBuy = Float(v, RisePerBuy); break;
                case "maxrise": MaxRise = Float(v, MaxRise); break;
                case "sellsstorehouse": SellsStorehouse = Bool(v, SellsStorehouse); break;
                case "storehousemarkup": StorehouseMarkup = Float(v, StorehouseMarkup); break;
                case "buysvaluables": BuysValuables = Bool(v, BuysValuables); break;
                case "trophyprice": TrophyPrice = Int(v, TrophyPrice); break;
                case "defaultdemand": DefaultDemand = Int(v, DefaultDemand); break;
                case "recoverydays": RecoveryDays = Float(v, RecoveryDays); break;
                case "selllimit": SellLimit = Int(v, SellLimit); break; // 0.61.2
                case "selllimitdays": SellLimitDays = Float(v, SellLimitDays); break;
                default: VLog.Once($"traders-line-{line}", $"{where}, line {line}: unknown setting '{key}'"); break;
            }
        }

        // ---------- the default file ----------

        public const string DefaultText =
@"# Villagers: what traders sell and buy (0.18.0).
# Edit this file while the game runs: changes are read within a few seconds. On a server, the server's copy counts,
# and players' games get it when they join or when it changes. Delete the file to get these defaults back.
#
# Each trader is set to one biome (in their trade window, the Change biome button; their owner only) and sells that
# biome's list below. A new trader sells the biome they stand in until you pick one. A change starts the next morning.
#
# Each biome has   unlock: boss   (gate: bosses opens the list then) and   full: boss   (gate: discovered opens the whole
# list then; before that only what you've found). full: never means only what you've found, ever.
#
# Lines are   Item: amount, price   or   Item: amount, price, boss
#   Item   = the game's item name (prefab), any case. A name the game doesn't know is skipped (the log says so).
#   amount = how many come per purchase; price = coins for that many.
#   boss   = optional: this item waits for that boss even after the biome is open.
# Bosses: eikthyr, elder, bonemass, moder, yagluth, queen, fader, or any game key like defeated_gdking.
# Indent with spaces (any number, but the same inside a list). '- item' lists aren't understood.

settings:
  gate: discovered        # when a biome's goods are for sale.
                          #   discovered (0.39.0): each item once you've found it yourself (picked it up or made it), and
                          #     the whole list once the biome's 'full' boss is beaten (the item's own boss and age below
                          #     still count then). Each boss opens its own biome: Eikthyr all of the Meadows, the Elder all
                          #     of the Black Forest, Bonemass the Swamp... (0.40.0)
                          #   bosses: once the biome's unlock boss is beaten (and the item's own boss and age below).
                          #   known: once you've had the item yourself. either: bosses or known. off: always, everything.
  window: true            # talking to a trader opens the mod's trade window (false: the game's shop window)
  coinsVanish: true       # coins paid for anything bought from your trader are gone, as with Haldor and Hildir: the
                          #   goods were bought from elsewhere in the world (false: they're kept, as below)
  paysOwner: true         # coins other players pay your trader go into your settlement's chests
  skipsOwnGoods: true     # don't sell what the settlement has in its chests or what its workers make
  dailyStock: 5           # how many times each item can be bought a day, refilled every morning (0 = no limit)
  itemOfTheWeek: true     # one item from the newest age you've reached, cheaper, changing every 7 days
  weeklyStock: 2          # how many times the item of the week can be bought that week
  weeklyPrice: 0.75       # its price, as a share of the normal price
  risePerBuy: 0.1         # each purchase raises that item's price this much (0.1 = 10%), easing back a step a day
  maxRise: 0.5            # the most a price can go up (0.5 = 50%)
  sellsStorehouse: true   # other players can buy your Storehouse surplus from your trader
  storehouseMarkup: 2     # Storehouse goods sell for this many times what the trader would pay for them
  buysValuables: true     # traders also buy anything with a value in the game (gems, amber...) and trophies
  trophyPrice: 10         # what a trader pays for a trophy
  sellLimit: 200          # each item you sell to a trader lowers its price; after this many it's worth nothing
  sellLimitDays: 10       # in-game days for a price you've sold down to come all the way back

biomes:
  Meadows:
    unlock: none
    full: eikthyr
    sells:
      Wood: 20, 20
      Stone: 20, 20
      Flint: 10, 20
      Resin: 10, 20
      Feathers: 10, 30
      LeatherScraps: 10, 30
      DeerHide: 5, 40
      RawMeat: 5, 30
      DeerMeat: 5, 40
      NeckTail: 5, 30
      Raspberry: 10, 20
      Mushroom: 10, 20
      Dandelion: 10, 20
      Honey: 5, 40
      QueenBee: 1, 150
      BeechSeeds: 10, 20
      Acorn: 5, 60
      ArrowWood: 20, 20
      ArrowFlint: 20, 40
      CookedMeat: 5, 50
      MeadHealthMinor: 1, 40
      MeadStaminaMinor: 1, 40
      HardAntler: 1, 200, eikthyr

  BlackForest:
    unlock: eikthyr
    full: elder
    sells:
      FineWood: 20, 40
      RoundLog: 20, 40
      PineCone: 10, 30
      FirCone: 10, 20
      BirchSeeds: 10, 30
      CopperOre: 10, 100
      TinOre: 10, 80
      Copper: 5, 120
      Tin: 5, 80
      Bronze: 5, 200
      BronzeNails: 20, 60
      Coal: 20, 40
      SurtlingCore: 2, 100
      BoneFragments: 10, 30
      GreydwarfEye: 10, 30
      AncientSeed: 1, 100
      TrollHide: 5, 150
      Blueberries: 10, 20
      Thistle: 10, 30
      MushroomYellow: 10, 30
      CarrotSeeds: 5, 40
      Carrot: 5, 40
      ArrowFire: 20, 60
      ArrowBronze: 20, 80
      CryptKey: 1, 300, elder

  Swamp:
    unlock: elder
    full: bonemass
    sells:
      ElderBark: 20, 60
      IronScrap: 10, 150
      Iron: 5, 250
      IronNails: 20, 120
      Chain: 1, 120
      Ooze: 10, 60
      Bloodbag: 10, 60
      Entrails: 10, 40
      WitheredBone: 5, 80
      Guck: 10, 60
      Root: 5, 80
      TurnipSeeds: 5, 60
      Turnip: 5, 60
      ArrowIron: 20, 120
      ArrowPoison: 20, 100
      MeadPoisonResist: 1, 80
      MeadHealthMedium: 1, 80
      Wishbone: 1, 400, bonemass

  Mountain:
    unlock: bonemass
    full: moder
    sells:
      SilverOre: 5, 250
      Silver: 5, 400
      WolfPelt: 5, 80
      WolfFang: 5, 60
      WolfClaw: 5, 60
      WolfMeat: 5, 60
      Obsidian: 10, 60
      FreezeGland: 5, 80
      Crystal: 5, 100
      JuteRed: 5, 80
      OnionSeeds: 5, 60
      Onion: 5, 60
      ArrowObsidian: 20, 100
      ArrowFrost: 20, 150
      MeadFrostResist: 1, 80
      DragonTear: 1, 400, moder

  Plains:
    unlock: moder
    full: yagluth
    sells:
      BlackMetalScrap: 10, 300
      BlackMetal: 5, 500
      Barley: 10, 100
      BarleyFlour: 10, 120
      Flax: 10, 100
      LinenThread: 10, 150
      LoxPelt: 5, 150
      LoxMeat: 5, 100
      Needle: 10, 80
      Tar: 10, 80
      Cloudberry: 10, 60
      GoblinTotem: 1, 150
      ArrowNeedle: 20, 150
      YagluthDrop: 1, 500, yagluth

  Mistlands:
    unlock: yagluth
    full: queen
    sells:
      YggdrasilWood: 20, 120
      Sap: 10, 120
      Eitr: 5, 300
      Softtissue: 10, 150
      BlackMarble: 20, 100
      BlackCore: 2, 400
      Carapace: 5, 250
      Mandible: 5, 150
      Bilebag: 5, 150
      RoyalJelly: 5, 150
      ScaleHide: 5, 200
      Wisp: 5, 150
      GiantBloodSack: 5, 120
      MushroomJotunPuffs: 5, 120
      MushroomMagecap: 5, 120
      JuteBlue: 5, 150
      HareMeat: 5, 80
      BugMeat: 5, 80
      ChickenEgg: 2, 150
      QueenDrop: 1, 600, queen

  Ashlands:
    unlock: queen
    full: fader
    sells:
      FlametalOreNew: 5, 600
      FlametalNew: 5, 800
      Blackwood: 20, 150
      Grausten: 20, 150
      AskHide: 5, 250
      AsksvinMeat: 5, 150
      VoltureMeat: 5, 120
      CharredBone: 10, 120
      CelestialFeather: 5, 300
      CharcoalResin: 10, 150
      MoltenCore: 2, 500
      MorgenSinew: 5, 300
      MorgenHeart: 1, 800
      ProustitePowder: 5, 300
      SulfurStone: 5, 250
      BonemawSerpentTooth: 2, 400
      Fiddleheadfern: 10, 150
      Vineberry: 10, 150
      MushroomSmokePuff: 5, 150

  Ocean:
    unlock: eikthyr
    full: elder
    sells:
      SerpentScale: 5, 200, elder
      SerpentMeat: 5, 150, elder
      Chitin: 10, 100, elder

  DeepNorth:
    unlock: fader
    full: never
    sells:
      # The game has little here yet. Add lines when there is.

buys:                     # Item: price, demand[, boss]. Each one you sell lowers the price; after sellLimit of them it's worth nothing until it recovers. (The demand number is no longer used since 0.61.2.)
  Wood: 1, 200
  Stone: 1, 200
  Coal: 1, 100
  Resin: 1, 50
  BoneFragments: 1, 50
  DeerHide: 2, 40
  TrollHide: 5, 20
  Raspberry: 1, 50
  Blueberries: 1, 50
  Mushroom: 1, 50
  Carrot: 2, 50
  Turnip: 3, 50
  Onion: 3, 50
  CarrotSeeds: 1, 30
  TurnipSeeds: 1, 30
  OnionSeeds: 1, 30
  Barley: 2, 60
  Flax: 2, 60
  Amber: 5, 20
  AmberPearl: 10, 20
  Ruby: 20, 10
  SilverNecklace: 30, 10

ages:                     # the boss each item's age opens with. A trader never sells an item before its boss is beaten (gate: bosses).
  eikthyr: CopperOre, Copper, TinOre, Tin, Bronze, BronzeNails, TrollHide, SurtlingCore, CarrotSeeds, Carrot
  elder: IronScrap, IronOre, Iron, IronNails, Chain, ElderBark, Ooze, WitheredBone, TurnipSeeds, Turnip
  bonemass: SilverOre, Silver, WolfPelt, WolfFang, WolfClaw, Obsidian, FreezeGland, Crystal, JuteRed, OnionSeeds, Onion
  moder: BlackMetalScrap, BlackMetal, Barley, BarleyFlour, Flax, LinenThread, LoxPelt, Needle, Tar, DragonTear
  yagluth: Eitr, Sap, Softtissue, Carapace, BlackMarble, BlackCore, Wisp, RoyalJelly, ScaleHide, Mandible, Bilebag, YggdrasilWood, JuteBlue, MushroomJotunPuffs, MushroomMagecap
  queen: FlametalOreNew, FlametalNew, FlametalOre, Flametal, AskHide, Grausten, MoltenCore, CelestialFeather, CharcoalResin
";
    }

    /// <summary>
    /// 0.18.0: which biome each trader sells from, and what that means for their stock. The choice is kept on the
    /// villager (vlg_tbiome: 0 = the biome their settlement stands in, else a place in Ids, plus one), set by their
    /// owner from the trade window through the order request the panel already uses.
    /// </summary>
    internal static class TraderBiomes
    {
        public const string K_Biome = "vlg_tbiome";         // the choice their owner made (maybe not in effect yet)
        public const string K_BiomePrev = "vlg_tbiome_prev"; // 0.118.0: the choice in effect on the day of a change
        public const string K_BiomeDay = "vlg_tbiome_day";   // 0.118.0: the day it was last changed
        // 0.118.0: one biome each; no "Mixed" (a trader set to it goes back to where they stand)
        public static readonly string[] Ids = BiomeInfo.Ids.Concat(new[] { "ocean" }).ToArray();
        public static readonly string[] Names = BiomeInfo.Names.Concat(new[] { "Ocean" }).ToArray();

        private static int Today => EnvMan.instance != null ? EnvMan.instance.GetDay() : 0;
        private static int Clean(int c) => c < 0 || c > Ids.Length ? 0 : c;

        /// <summary>The choice their owner made last, in effect or not.</summary>
        public static int Wanted(Villager v) => v != null && v.IsValid ? Clean(v.Zdo.GetInt(K_Biome, 0)) : 0;

        /// <summary>
        /// 0.118.0: the choice in effect today. A change takes effect once the trader has slept on it: until the next
        /// day, they sell what they were set to that morning.
        /// </summary>
        public static int Choice(Villager v)
        {
            if (v == null || !v.IsValid) return 0;
            int day = v.Zdo.GetInt(K_BiomeDay, -1);
            if (day < 0 || Today > day) return Wanted(v);
            return Clean(v.Zdo.GetInt(K_BiomePrev, 0));
        }

        /// <summary>True when a change is waiting for tomorrow; name is what they'll sell then.</summary>
        public static bool Pending(Villager v, out string name)
        {
            name = "";
            int want = Wanted(v), now = Choice(v);
            if (want == now) return false;
            name = want == 0 ? NameOf(AutoId(v.Center)) : Names[want - 1];
            return true;
        }

        /// <summary>
        /// 0.118.0: on the trader's runner, before the new choice is stored: remembers what's in effect today, so the
        /// change waits for the next day. A second change on the same day keeps today's.
        /// </summary>
        internal static void OnChange(ZDO z)
        {
            if (z == null) return;
            int today = Today;
            int day = z.GetInt(K_BiomeDay, -1);
            if (day < 0 || today > day) z.Set(K_BiomePrev, Clean(z.GetInt(K_Biome, 0)));
            z.Set(K_BiomeDay, today);
        }

        public static string IdOf(Villager v)
        {
            int c = Choice(v);
            return c > 0 ? Ids[c - 1] : AutoId(v != null ? v.Center : Vector3.zero);
        }

        public static string NameOf(string id)
        {
            int i = Array.IndexOf(Ids, id);
            return i >= 0 ? Names[i] : id;
        }

        /// <summary>The biome a settlement stands in.</summary>
        public static string AutoId(Vector3 pos)
        {
            if (WorldGenerator.instance == null) return "meadows";
            Heightmap.Biome b = WorldGenerator.instance.GetBiome(pos);
            string id = TraderConfig.NormBiome(b.ToString());
            return Array.IndexOf(Ids, id) >= 0 ? id : "meadows";
        }

        /// <summary>Label for the trade window: "Black Forest" or "Meadows (where they stand)".</summary>
        public static string Label(Villager v)
        {
            string name = NameOf(IdOf(v));
            return Choice(v) == 0 ? name + " (where they stand)" : name;
        }

        /// <summary>The next choice for the Biome button: auto, then each biome in turn (from the one they'll sell next).</summary>
        public static int Next(Villager v) => (Wanted(v) + 1) % (Ids.Length + 1);

        /// <summary>
        /// The stock lines a trader on this biome offers, before the gate: each line's boss is the later of its own and
        /// its biome's unlock boss.
        /// </summary>
        public static List<VillagerConfig.StockLine> Lines(string id)
        {
            TraderConfig c = TraderConfig.Current;
            var list = new List<VillagerConfig.StockLine>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            IEnumerable<BiomeStock> biomes = c.Biomes.Values.Where(b => b.Id == id);
            foreach (BiomeStock b in biomes)
                // 0.126.0: no retired items (every recipe switched off); modded items traced to this biome join the list
                foreach (VillagerConfig.StockLine l in b.Sells.Concat(TraderModded.AutoLines(b.Id)))
                {
                    if (TraderModded.IsRetired(l.Prefab)) continue;
                    if (!seen.Add(l.Prefab)) continue;
                    VillagerConfig.StockLine x = l;
                    x.GlobalKey = ItemAge.Later(l.GlobalKey, b.Unlock);
                    x.FullKey = FullOf(b);
                    x.ItemKey = l.GlobalKey ?? "";
                    list.Add(x);
                }
            return list;
        }

        /// <summary>The boss that opens a biome's goods, or "" (none, or no such biome in the file).</summary>
        public static string UnlockOf(string id)
        {
            return TraderConfig.Current.Biomes.TryGetValue(id, out BiomeStock b) ? b.Unlock : "";
        }

        /// <summary>0.39.0: a biome's 'full' boss that never comes.</summary>
        public const string Never = "never";

        /// <summary>
        /// 0.40.0: the built-in 'full' boss for each biome when the file has no full: line: the biome's own boss, the one
        /// you beat to overcome it. Eikthyr opens all of the Meadows, the Elder all of the Black Forest, and so on.
        /// (0.39.0 had it one biome later.)
        /// </summary>
        public static string DefaultFull(string id)
        {
            string key = BiomeInfo.BossKeyOf(id == "ocean" ? "blackforest" : id);
            return key.Length > 0 ? key : Never; // Deep North, and biomes the game doesn't have
        }

        public static string FullOf(BiomeStock b) => b.Full ?? DefaultFull(b.Id);

        /// <summary>Whether a line is for sale to this player under the file's gate.</summary>
        public static bool Open(VillagerConfig.StockLine line, Player p)
        {
            switch (TraderConfig.Current.Gate)
            {
                case "discovered": case "discovery": case "found":
                    // 0.39.0: what you've found yourself; everything once the biome's full boss is down (the item's own
                    // boss and age still count then).
                    if (Known(line.Prefab, p)) return true;
                    if (string.IsNullOrEmpty(line.FullKey) || line.FullKey == Never) return false;
                    return Progression.Has(line.FullKey) && ItemAge.Reached(line.Prefab, line.ItemKey ?? "");
                case "off": case "none": return true;
                case "known": case "crafted": return Known(line.Prefab, p);
                case "either": return ItemAge.Reached(line.Prefab, line.GlobalKey) || Known(line.Prefab, p);
                default: return ItemAge.Reached(line.Prefab, line.GlobalKey);
            }
        }

        private static bool Known(string prefab, Player p)
        {
            if (p == null) return false;
            ItemDrop d = TraderShop.Drop(prefab);
            return d != null && p.IsKnownMaterial(d.m_itemData.m_shared.m_name);
        }

        /// <summary>Why a trader's list is empty, when it's because their biome isn't open yet. "" otherwise.</summary>
        public static string LockedNote(Villager v)
        {
            string id = IdOf(v);
            if (!TraderConfig.Current.Biomes.ContainsKey(id)) return $"The trader file has no {NameOf(id)} list.";
            string g = TraderConfig.Current.Gate;
            if (IsDiscovered(g)) return $"{v.VName} only sells {NameOf(id)} goods you've found yourself. {FullNote(id)}";
            if (g != "bosses" && g != "either") return "";
            string key = UnlockOf(id);
            if (Progression.Has(key)) return "";
            return $"{v.VName} sells {NameOf(id)} goods once {BossName(key)} is beaten.";
        }

        public static bool IsDiscovered(string gate) => gate == "discovered" || gate == "discovery" || gate == "found";

        /// <summary>0.39.0: "Everything once The Elder is beaten." for the trade window, or "" when not under gate: discovered.</summary>
        public static string FullNote(string id)
        {
            if (!IsDiscovered(TraderConfig.Current.Gate)) return "";
            string key = TraderConfig.Current.Biomes.TryGetValue(id, out BiomeStock b) ? FullOf(b) : DefaultFull(id);
            if (key == Never || string.IsNullOrEmpty(key)) return "Only what you've found.";
            return Progression.Has(key) ? "" : $"Everything once {BossName(key)} is beaten.";
        }

        public static string BossName(string key)
        {
            return key == "defeated_queen" ? "the Queen" : BiomeInfo.BossName(key);
        }
    }
}
