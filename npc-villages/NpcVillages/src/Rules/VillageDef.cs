using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NpcVillages
{
    public enum PersonRole { Villager = 0, Elder = 1, Guard = 2, Trader = 3 } // the numbers Villagers.Residents goes by

    /// <summary>A number of one thing.</summary>
    public struct Goods
    {
        public string Prefab;
        public int Count;
        public Goods(string prefab, int count) { Prefab = prefab; Count = count; }
        public override string ToString() => Prefab + " " + Count;
    }

    public sealed class BuildDef
    {
        public string Id = "", File = "";
        public float X, Z, Turn, Sink;
        public bool Worn;
        public string Ground = ""; // what's painted under it: dirt, cultivated, paved or none; empty: dirt under small ones
        public string Of = ""; // the kind of building it is, by its "building" heading; empty when there's none for it
        public bool Around; // it goes round the village: people stand inside it, not beside it
        public int Level = 1;
        public float Y = float.NaN; // how high its ground is, for one outside the village's own level ground
        public bool Out => !float.IsNaN(Y);
        public float Size; // how many metres across it may become. Left out: as much as there's room for (VillageDef.Measure)

        /// <summary>The same building in the same place, from another file.</summary>
        public BuildDef As(string file, int level, float sink) => new BuildDef { Id = Id, File = file, X = X, Z = Z, Turn = Turn, Sink = sink, Ground = Ground, Of = Of, Around = Around, Level = level, Size = Size, Y = Y };
    }

    /// <summary>One look of a building: its file, and how big that is. Reach: -1 when there's no such file.</summary>
    public sealed class FileDef
    {
        public string Name = "";
        public float Sink, Reach;
        public bool SinkSaid; // in the village's file; else the building's own file says it
        public int Level = 1;
        public bool Plain; // the file with the building's own name, as long as there's no other for level 1
    }

    /// <summary>What it takes to make a building better, and what it gives from then on. (What isn't said: see BuildingDef.)</summary>
    public sealed class LevelDef
    {
        public int Level;
        public readonly List<Goods> Gives = new List<Goods>(), Asks = new List<Goods>();
        public float Days = -1f;
        public LandDef Land; // null: as the level before
    }

    /// <summary>The land that goes with a building: fields, so many square metres for each who lives there, and animals to graze.</summary>
    public sealed class LandDef { public float Fields; public int Animals; public string Animal = "Boar"; }

    /// <summary>A building a village can add by itself, as often as it needs one: made once, set down on any plot it fits.</summary>
    public sealed class BuildingDef
    {
        public string Name = "", From = "", Ground = "";
        public readonly List<FileDef> Files = new List<FileDef>(); // more than one: they take turns
        public bool Own; // only the files its heading names, and the plain one: none are found by their names
        public FileDef Spare; // the plain one, for plots that none of the real ones fit on
        public readonly List<Goods> Gives = new List<Goods>(); // which need, and how much of it (Prefab: the need)
        public readonly List<Goods> Asks = new List<Goods>();
        public float Days = 0.5f;
        public int Most = 99; // of its kind in one village, those of the "build" lines included
        public readonly List<LevelDef> Levels = new List<LevelDef>(); // from 2 on
        public LandDef Land; // null: none
        public bool HasLand => Land != null || Levels.Exists(l => l.Land != null);
        public LandDef LandOf(int level) => Levels.Where(l => l.Level <= level && l.Land != null).OrderByDescending(l => l.Level).Select(l => l.Land).FirstOrDefault() ?? Land ?? new LandDef();
        /// <summary>At a level: what that one says of this need, or else the one before it.</summary>
        public int GivesOf(string need, int level = 1)
        {
            foreach (LevelDef l in Levels.Where(l => l.Level <= level).OrderByDescending(l => l.Level))
                if (l.Gives.Exists(g => g.Prefab == need)) return l.Gives.Find(g => g.Prefab == need).Count;
            return Gives.Where(g => g.Prefab == need).Sum(g => g.Count);
        }
        /// <summary>To get to a level. One that doesn't say: twice what the building itself takes for level 2, three times for level 3.</summary>
        public List<Goods> AsksOf(int level) => level <= 1 ? Asks : Levels.Find(l => l.Level == level) is LevelDef d && d.Asks.Count > 0 ? d.Asks : Asks.Select(a => new Goods(a.Prefab, a.Count * level)).ToList();
        public float DaysOf(int level) => level > 1 && Levels.Find(l => l.Level == level) is LevelDef d && d.Days >= 0f ? d.Days : Days;
    }

    /// <summary>Something a village can be short of: so much for each person, and what its stages want.</summary>
    public sealed class NeedDef { public string Name = "", Say = ""; public float Each; }

    /// <summary>A place for one building. Size: how many metres across a building on it can be.</summary>
    public sealed class PlotDef
    {
        public string Name = "";
        public float X, Z, Turn, Size = 10f;
        public bool Around; // it lies round everything else: for a wall
        public bool Outside; // beyond the wall: each village finds the spot itself (LandRules)
        public bool Shore; // and that on the water's edge, its front to the water
        public readonly List<string> For = new List<string>(); // only these buildings. Empty: any that fits
    }

    /// <summary>A building of a village from before 0.6.0: which kind it counts as now, and on which plot it stands.</summary>
    public struct WasDef { public string Id, Kind, Plot; }

    public sealed class PersonDef
    {
        public string Slot = "", Name = "";
        public PersonRole Role;
        public float X, Z, Range = 6f;
    }

    public sealed class SaleDef { public string Prefab = ""; public int Stack = 1, Price = 1, Daily; }

    /// <summary>What a village asks for before a stage, and what the stage brings. A path is one more stage, picked by a player.</summary>
    public sealed class StageDef
    {
        public string Key = "", Say = ""; // paths only: the word that's saved, and what the elder says about it
        public string Name = "";
        public int Food; // in whole meals; counted in tenths
        public readonly List<Goods> Asks = new List<Goods>();
        public readonly List<Goods> Foes = new List<Goods>(); // the job: clear these. Empty: no job
        public readonly List<BuildDef> Builds = new List<BuildDef>();
        public readonly List<string> Mends = new List<string>();
        public readonly List<PersonDef> People = new List<PersonDef>();
        public readonly List<PersonDef> Moves = new List<PersonDef>(); // Slot, X, Z, Range only
        public readonly List<SaleDef> Sells = new List<SaleDef>();
        public readonly List<Goods> Share = new List<Goods>();
        public string Offer = ""; // the slot of who may join a player
        public int Level; // how good its buildings can get from this stage on. 0: not said
        public readonly List<Goods> Raid = new List<Goods>(); // who comes when it's raided. Empty: as the stage before
        public readonly List<Goods> Wants = new List<Goods>(); // how much of a need the village has to have before it begins (Prefab: the need)
        public readonly List<Goods> RoutePay = new List<Goods>(), RouteGet = new List<Goods>(); // one trip of the supply route
    }

    /// <summary>One answer to a request: what it costs, and what comes of it.</summary>
    public sealed class ChoiceDef
    {
        public string Text = "", After = "";
        public readonly List<Goods> Needs = new List<Goods>(); // from the player's pack, all of it at once
        public readonly List<Goods> Gains = new List<Goods>(); // set aside for the player
        public int LoseShares, Goodwill;
        public float Takes; // days until what it brings is there (gain, share, sell); 0: at once
        public string Later = ""; // said when it is
        public readonly List<Goods> Share = new List<Goods>(); // in every share from then on
        public readonly List<SaleDef> Sells = new List<SaleDef>(); // in the shop from then on
        public readonly Dictionary<string, float> Away = new Dictionary<string, float>(); // who's gone for so many days
        public float Wait, Raid = -1f; // days the next thing they wait for takes longer; days until the next raid (-1: as it was)
        public readonly List<BuildDef> Builds = new List<BuildDef>();
        public readonly List<PersonDef> People = new List<PersonDef>();

        /// <summary>It takes something from someone.</summary>
        public bool Costs => Needs.Count > 0 || LoseShares > 0 || Goodwill < 0 || Wait > 0f || Raid >= 0f || Away.Count > 0;

        /// <summary>It changes the village for good, so its request comes only once.</summary>
        public bool Lasts => Share.Count > 0 || Sells.Count > 0 || Builds.Count > 0 || People.Count > 0;
    }

    /// <summary>A problem the elder brings to a player, with two answers or more.</summary>
    public sealed class RequestDef
    {
        public string Id = "", Say = "", From = "", About = ""; // about: not asked while that person is away
        public bool Again;
        public bool Winter; // only asked in a hard winter (Villagers' SettlementWinter)
        public readonly List<ChoiceDef> Choices = new List<ChoiceDef>();
    }

    /// <summary>
    /// Find: someone waits out there, and goes home alone once found. Escort: they walk with a player. Stolen: drive the thieves off
    /// and carry it back. Search: things lie about, nobody knows quite where. Deliver: take something there before time's up. Guard:
    /// stay at a place while they keep coming. Beacons: light them all, and have them burn at the same time.
    /// </summary>
    public enum ErrandKind { Find, Escort, Stolen, Search, Deliver, Guard, Beacons }

    /// <summary>Something to go out for.</summary>
    public sealed class ErrandDef
    {
        public string Id = "", Say = "", After = "", Thing = "their goods", Place = "the place", From = "";
        public int Count = 4, Seconds, Waves = 3; // how many things or beacons; time to deliver, to guard, or that a beacon burns
        public bool Night; // only after dark

        public bool HasPoints => Kind == ErrandKind.Search || Kind == ErrandKind.Beacons;
        /// <summary>Its creatures are there from the start, and have to go first. (Else they come while it's going on.)</summary>
        public bool FoesFirst => Kind == ErrandKind.Find || Kind == ErrandKind.Escort || Kind == ErrandKind.Stolen;
        public ErrandKind Kind;
        public bool Again;
        public float Far = 85f;
        public int Goodwill = 1;
        public PersonDef Who; // the one to find or to bring; lives at that place afterwards
        public readonly List<Goods> Foes = new List<Goods>();
        public readonly List<Goods> Gains = new List<Goods>();
        public readonly List<BuildDef> Builds = new List<BuildDef>();
    }

    public enum WorkKind { Field, Cook, Fish, Build }

    /// <summary>What one of the people does all day, and what comes of it for whoever comes by.</summary>
    public sealed class WorkerDef
    {
        public string Slot = "";
        public WorkKind Kind;
        public readonly List<string> In = new List<string>(); // the buildings they work in: the last one that stands
        public string Crop = "sapling_carrot";
        public float Grows = 1.5f, Far = 60f; // days; metres from the middle to look for a shore
        public readonly List<Goods> Makes = new List<Goods>(); // with every share
        public readonly List<SaleDef> Sells = new List<SaleDef>(); // in the shop, while they're there
    }

    /// <summary>
    /// One kind of village, read from its .village file: a line for each thing, its first word saying what. What can't be read is
    /// left out, with a note for the log. See the files themselves for the words.
    /// </summary>
    public sealed class VillageDef
    {
        public string Kind = "", Name = "", KnownFor = "", Biome = "Meadows";
        public float Radius = 28f, Days = 1f, PostX = 2.5f, PostZ = -2.5f;
        public bool InWorld = true; // placed in new worlds; not only by the command
        public int Tier; // whose levels and gear its people have (0 Meadows to 7 Deep North)
        public readonly List<StageDef> Stages = new List<StageDef>();
        public readonly List<StageDef> Paths = new List<StageDef>();
        public readonly List<BuildingDef> Buildings = new List<BuildingDef>();
        public readonly List<NeedDef> Needs = new List<NeedDef>();
        public readonly List<PlotDef> Plots = new List<PlotDef>();
        public readonly List<WasDef> Was = new List<WasDef>();
        public readonly List<WorkerDef> Workers = new List<WorkerDef>();
        public readonly List<RequestDef> Requests = new List<RequestDef>();
        public readonly List<ErrandDef> Errands = new List<ErrandDef>();
        public readonly List<Goods> Feast = new List<Goods>(); // what a feast takes. Empty: no feasts here
        public int FeastFrom = 1, RaidSeconds = 300, RaidLoot = 150; // stage numbers count from 0 inside
        public float RouteDays = 2f;
        public readonly Dictionary<string, string> Texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Problems = new List<string>();

        public bool Valid => Stages.Count > 0;
        /// <summary>It adds its buildings one by one. (Else: all of a stage's at once, from its "build" lines.)</summary>
        public bool Grows => Buildings.Count > 0 && Plots.Count > 0 && Needs.Count > 0;
        public BuildingDef Building(string name) => Buildings.Find(b => b.Name == name);
        public PlotDef Plot(string name) => Plots.Find(p => p.Name == name);

        /// <summary>What's said at some moment: the file's own words (text key "..."), else ours. {village} is its name.</summary>
        public string Text(string key, string ours) => (Texts.TryGetValue(key, out string t) ? t : ours).Replace("{village}", Name);

        private static readonly Dictionary<string, PersonRole> Roles = new Dictionary<string, PersonRole>(StringComparer.OrdinalIgnoreCase)
        {
            ["villager"] = PersonRole.Villager, ["elder"] = PersonRole.Elder, ["guard"] = PersonRole.Guard, ["trader"] = PersonRole.Trader,
        };

        private static readonly string[] Grounds = { "dirt", "cultivated", "paved", "none" };

        /// <summary>Words of a line; "quoted ones" stay together, # starts a comment.</summary>
        public static List<string> Words(string line)
        {
            var list = new List<string>();
            var sb = new System.Text.StringBuilder();
            bool quoted = false, any = false;
            foreach (char c in line ?? "")
            {
                if (c == '"') { quoted = !quoted; any = true; continue; }
                if (!quoted && c == '#') break;
                if (!quoted && char.IsWhiteSpace(c)) { if (any) { list.Add(sb.ToString()); sb.Clear(); any = false; } continue; }
                sb.Append(c);
                any = true;
            }
            if (any) list.Add(sb.ToString());
            return list;
        }

        private sealed class Line
        {
            private readonly List<string> m_w;
            public Line(List<string> w) { m_w = w; }
            public int Count => m_w.Count;
            public string At(int i) => i < m_w.Count ? m_w[i] : throw new FormatException("something is missing at the end");

            /// <summary>A name that's saved with the world: letters, digits, _ and - only.</summary>
            public string Id(int i)
            {
                string s = At(i);
                if (s.Length > 0 && s.All(c => (c < 128 && char.IsLetterOrDigit(c)) || c == '_' || c == '-')) return s;
                throw new FormatException($"\"{s}\" can only have letters, digits, _ and -");
            }

            /// <summary>All the names after a word, to the end of the line.</summary>
            public IEnumerable<string> Ids(string word)
            {
                if (!Has(word)) yield break;
                int i = Find(word) + 1;
                do yield return Id(i++); while (i < m_w.Count);
            }

            public bool Yes(int i) => At(i).Equals("yes", StringComparison.OrdinalIgnoreCase) || (At(i).Equals("no", StringComparison.OrdinalIgnoreCase) ? false : throw new FormatException($"\"{At(i)}\" should be yes or no"));

            public string Rest(int i) => i < m_w.Count ? string.Join(" ", m_w.Skip(i)) : throw new FormatException("something is missing at the end");
            public int Find(string word) => m_w.FindIndex(1, x => x.Equals(word, StringComparison.OrdinalIgnoreCase));
            public bool Has(string word) => m_w.Count > 1 && Find(word) >= 0;

            public float Num(int i)
            {
                string s = At(i);
                if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && !float.IsNaN(v) && !float.IsInfinity(v)) return v;
                throw new FormatException($"\"{s}\" should be a number");
            }

            public int Whole(int i, int least)
            {
                float v = Num(i);
                if (v != Math.Floor(v) || v < least || v > 100000) throw new FormatException($"\"{At(i)}\" should be a whole number from {least}");
                return (int)v;
            }

            /// <summary>The number after a word, or a default when the word isn't there.</summary>
            public float After(string word, float otherwise) => Has(word) ? Num(Find(word) + 1) : otherwise;

            public void Spot(out float x, out float z)
            {
                int i = Has("at") ? Find("at") : throw new FormatException("where is it? (at x z)");
                x = Num(i + 1);
                z = Num(i + 2);
            }
        }

        public static VillageDef Read(string kind, string text)
        {
            var d = new VillageDef { Kind = kind ?? "", Name = kind ?? "" };
            object at = null; // the stage, path, request, answer or errand the lines belong to
            int n = 0;
            foreach (string raw in (text ?? "").Replace("\uFEFF", "").Split('\n'))
            {
                n++;
                List<string> w = Words(raw);
                if (w.Count == 0) continue;
                var l = new Line(w);
                try
                {
                    string word = w[0].ToLowerInvariant();
                    switch (word)
                    {
                        // a heading that can't be read takes the lines under it with it
                        case "stage": at = s_lost; at = d.Add(d.Stages, new StageDef { Name = l.Rest(1) }); continue;
                        case "path": at = s_lost; at = d.Add(d.Paths, new StageDef { Key = d.New(l.Id(1), d.Paths.Select(p => p.Key)), Name = l.Id(1) }); continue;
                        case "request": at = s_lost; at = d.Add(d.Requests, new RequestDef { Id = d.New(l.Id(1), d.Deeds) }); continue;
                        case "errand": at = s_lost; at = d.Add(d.Errands, new ErrandDef { Id = d.New(l.Id(1), d.Deeds) }); continue;
                        case "building": at = s_lost; at = d.Add(d.Buildings, new BuildingDef { Name = d.New(l.Id(1), d.Buildings.Select(x => x.Name)) }); continue;
                        case "worker": at = s_lost; at = d.Add(d.Workers, new WorkerDef { Slot = d.New(l.Id(1), d.Workers.Select(x => x.Slot)) }); continue;
                        case "choice" when at is RequestDef || at is ChoiceDef: at = d.Add(d.Requests[d.Requests.Count - 1].Choices, new ChoiceDef { Text = l.Rest(1) }); continue;
                    }
                    if (at == null) d.ReadHead(word, l);
                    else if (at is StageDef st) d.ReadStage(st, word, l);
                    else if (at is RequestDef rq) ReadRequest(rq, word, l);
                    else if (at is ChoiceDef ch) d.ReadChoice(ch, word, l);
                    else if (at is ErrandDef er) d.ReadErrand(er, word, l);
                    else if (at is WorkerDef wk) ReadWorker(wk, word, l);
                    else if (at is BuildingDef bd) ReadBuilding(bd, word, l);
                }
                catch (FormatException e) { d.Problems.Add($"line {n}, \"{raw.Trim()}\": {e.Message}"); }
            }
            d.Check();
            return d;
        }

        private static readonly object s_lost = new object();
        private T Add<T>(List<T> list, T x) { list.Add(x); return x; }
        private IEnumerable<string> Deeds => Requests.Select(x => x.Id).Concat(Errands.Select(x => x.Id));
        private string New(string id, IEnumerable<string> had) => had.Contains(id) ? throw new FormatException($"there's a {id} already") : id;

        private static void ReadWorker(WorkerDef w, string word, Line l)
        {
            switch (word)
            {
                case "kind":
                    if (!Enum.TryParse(l.Id(1), true, out WorkKind k) || !Enum.IsDefined(typeof(WorkKind), k)) throw new FormatException($"\"{l.At(1)}\" should be field, cook, fish or build");
                    w.Kind = k;
                    break;
                case "in": w.In.Add(l.Id(1)); break;
                case "crop": w.Crop = l.Id(1); break;
                case "grows": w.Grows = Math.Max(0.1f, Math.Min(30f, l.Num(1))); break;
                case "far": w.Far = Math.Max(20f, Math.Min(80f, l.Num(1))); break;
                case "makes": Put(w.Makes, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "sell": w.Sells.Add(ReadSale(l)); break;
                default: throw new FormatException($"there's no \"{word}\" for a worker");
            }
        }

        private static void ReadBuilding(BuildingDef b, string word, Line l)
        {
            switch (word)
            {
                case "file":
                    if (b.Files.Exists(f => f.Name.Equals(l.Id(1), StringComparison.OrdinalIgnoreCase))) throw new FormatException($"{l.At(1)} is there already");
                    b.Files.Add(new FileDef { Name = l.Id(1), Sink = l.After("sink", 0f), SinkSaid = l.Has("sink"), Level = l.Has("level") ? ReadLevel(l, l.Find("level") + 1, 1) : Math.Max(1, LevelIn(b.Name, l.Id(1))) });
                    break;
                case "level":
                    int level = ReadLevel(l, 1, 2);
                    if (b.Levels.Exists(x => x.Level == level)) throw new FormatException($"there's a level {level} already");
                    b.Levels.Add(new LevelDef { Level = level });
                    break;
                // under a "level" line: for that level
                case "gives": Put(b.Levels.Count > 0 ? b.Levels[b.Levels.Count - 1].Gives : b.Gives, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "bring": Put(b.Levels.Count > 0 ? b.Levels[b.Levels.Count - 1].Asks : b.Asks, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "days":
                    float days = Math.Max(0f, Math.Min(30f, l.Num(1)));
                    if (b.Levels.Count > 0) b.Levels[b.Levels.Count - 1].Days = days; else b.Days = days;
                    break;
                case "most": b.Most = l.Whole(1, 0); break;
                case "own": b.Own = true; break;
                case "fields": LandAt(b).Fields = Math.Max(0f, Math.Min(100f, l.Num(1))); break;
                case "pasture": { LandDef a = LandAt(b); a.Animals = Math.Min(LandRules.MostAnimals, l.Whole(1, 0)); if (l.Count > 2) a.Animal = l.Id(2); break; }
                case "from": b.From = l.Rest(1); break;
                case "ground": b.Ground = ReadGround(l, 1); break;
                default: throw new FormatException($"there's no \"{word}\" for a building");
            }
        }

        /// <summary>The land of the level the lines are at; it begins as what the level before has.</summary>
        private static LandDef LandAt(BuildingDef b)
        {
            if (b.Levels.Count == 0) return b.Land ?? (b.Land = new LandDef());
            LevelDef at = b.Levels[b.Levels.Count - 1];
            LandDef was = b.LandOf(at.Level);
            return at.Land ?? (at.Land = new LandDef { Fields = was.Fields, Animals = was.Animals, Animal = was.Animal });
        }

        public const int MostLevel = 3;
        private static int ReadLevel(Line l, int i, int least)
        {
            int n = l.Whole(i, least);
            return n <= MostLevel ? n : throw new FormatException($"there are {MostLevel} levels");
        }

        /// <summary>Which level of a building a file is by its name: house_2, house_2_stone. 0: it isn't one.</summary>
        public static int LevelIn(string building, string file)
        {
            if (file.Length < building.Length + 2 || !file.StartsWith(building + "_", StringComparison.OrdinalIgnoreCase)) return 0;
            int n = file[building.Length + 1] - '0';
            return n >= 1 && n <= MostLevel && (file.Length == building.Length + 2 || file[building.Length + 2] == '_') ? n : 0;
        }

        /// <summary>
        /// Takes up the building files that are there, by their names: house_1, house_2 and house_3 are the levels of a house, and
        /// house_2_stone is another look of its second. Where there's a first level of its own, the plain "house" isn't used any more.
        /// </summary>
        public void Find(IEnumerable<string> files)
        {
            List<string> all = files.Where(f => f.All(c => (c < 128 && char.IsLetterOrDigit(c)) || c == '_' || c == '-')).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (BuildingDef b in Buildings.Where(b => !b.Own))
            {
                foreach (string f in all)
                    if (LevelIn(b.Name, f) is int n && n > 0 && Building(f) == null && !b.Files.Exists(x => x.Name.Equals(f, StringComparison.OrdinalIgnoreCase))) b.Files.Add(new FileDef { Name = f, Level = n });
                if (b.Files.Exists(f => f.Level == 1 && !f.Plain)) { b.Spare = b.Files.Find(f => f.Plain); b.Files.RemoveAll(f => f.Plain); }
            }
            // those of the "build" lines too, each look in turn
            var turn = new Dictionary<string, int>();
            foreach (BuildDef b in AllBuilds.Where(b => b.Of.Length > 0 && b.File == b.Of))
            {
                List<FileDef> first = Building(b.Of).Files.Where(f => f.Level == 1).ToList();
                if (first.Count == 0 || first.Exists(f => f.Name == b.File)) continue;
                int n = turn.TryGetValue(b.Of, out int had) ? had : 0;
                turn[b.Of] = n + 1;
                b.File = first[n % first.Count].Name;
                if (b.Sink == 0f) b.Sink = first[n % first.Count].Sink;
            }
        }

        /// <summary>One "plot" line, as npcv_plot writes it too.</summary>
        private static PlotDef ReadPlot(Line l)
        {
            var p = new PlotDef { Name = l.Id(1), Turn = l.After("turn", 0f), Size = Math.Max(1f, Math.Min(60f, l.After("size", 10f))), Around = l.Has("around"), Shore = l.Has("shore"), Outside = l.Has("outside") || l.Has("shore") };
            if (!p.Outside) l.Spot(out p.X, out p.Z);
            p.For.AddRange(l.Ids("for"));
            return p;
        }

        private static string ReadGround(Line l, int i)
        {
            string g = l.At(i).ToLowerInvariant();
            return Array.IndexOf(Grounds, g) >= 0 ? g : throw new FormatException($"\"{g}\" should be dirt, cultivated, paved or none");
        }

        private static void ReadRequest(RequestDef r, string word, Line l)
        {
            switch (word)
            {
                case "from": r.From = l.Rest(1); break;
                case "about": r.About = l.Id(1); break;
                case "say": r.Say = l.Rest(1); break;
                case "again": r.Again = l.Yes(1); break;
                case "winter": r.Winter = l.Yes(1); break;
                default: throw new FormatException($"there's no \"{word}\" in a request before its first choice");
            }
        }

        private void ReadChoice(ChoiceDef c, string word, Line l)
        {
            switch (word)
            {
                case "needs": Put(c.Needs, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "gain": Put(c.Gains, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "loseshares": c.LoseShares = l.Whole(1, 1); break;
                case "goodwill": c.Goodwill = l.Whole(1, -10); break;
                case "wait": c.Wait = Math.Max(0f, Math.Min(5f, l.Num(1))); break;
                case "raid": c.Raid = Math.Max(0f, Math.Min(30f, l.Num(1))); break;
                case "after": c.After = l.Rest(1); break;
                case "takes": c.Takes = Math.Max(0f, Math.Min(30f, l.Num(1))); break;
                case "later": c.Later = l.Rest(1); break;
                case "share": Put(c.Share, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "sell": c.Sells.Add(ReadSale(l)); break;
                case "away": c.Away[l.Id(1)] = Math.Max(0.1f, Math.Min(30f, l.Num(2))); break;
                case "build": c.Builds.Add(ReadBuild(l)); break;
                case "person": c.People.Add(ReadPerson(l)); break;
                default: throw new FormatException($"there's no \"{word}\" in a choice");
            }
        }

        private void ReadErrand(ErrandDef e, string word, Line l)
        {
            switch (word)
            {
                case "kind":
                    if (!Enum.TryParse(l.At(1), true, out ErrandKind k) || !Enum.IsDefined(typeof(ErrandKind), k)) throw new FormatException($"\"{l.At(1)}\" should be find, escort, stolen, search, deliver, guard or beacons");
                    e.Kind = k;
                    if (e.Seconds == 0) e.Seconds = k == ErrandKind.Deliver ? 60 : k == ErrandKind.Beacons ? 240 : 180;
                    break;
                case "from": e.From = l.Rest(1); break;
                case "say": e.Say = l.Rest(1); break;
                case "after": e.After = l.Rest(1); break;
                case "place": e.Place = l.Rest(1); break;
                case "count": e.Count = Math.Min(8, l.Whole(1, 1)); break;
                case "seconds": e.Seconds = Math.Min(1800, l.Whole(1, 10)); break;
                case "waves": e.Waves = Math.Min(6, l.Whole(1, 1)); break;
                case "night": e.Night = l.Yes(1); break;
                case "thing": e.Thing = l.Rest(1); break;
                case "again": e.Again = l.Yes(1); break;
                case "far": e.Far = Math.Max(45f, Math.Min(100f, l.Num(1))); break; // further off isn't loaded with the village
                case "goodwill": e.Goodwill = l.Whole(1, -10); break;
                case "foe": Put(e.Foes, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "gain": Put(e.Gains, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "person": if (e.Who != null) throw new FormatException("an errand has one person"); e.Who = ReadPerson(l); break;
                case "build": e.Builds.Add(ReadBuild(l)); break;
                default: throw new FormatException($"there's no \"{word}\" in an errand");
            }
        }

        private void ReadHead(string word, Line l)
        {
            switch (word)
            {
                case "name": Name = l.Rest(1); break;
                case "knownfor": KnownFor = l.Rest(1); break;
                case "biome": Biome = l.At(1); break;
                case "tier": Tier = Math.Min(7, l.Whole(1, 0)); break;
                case "radius": Radius = Math.Max(8f, Math.Min(30f, l.Num(1))); break;
                case "days": Days = Math.Max(0f, Math.Min(30f, l.Num(1))); break;
                case "post": l.Spot(out PostX, out PostZ); break;
                case "inworld": InWorld = l.Yes(1); break;
                case "feast": Put(Feast, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "feastfrom": FeastFrom = l.Whole(1, 1) - 1; break;
                case "raidminutes": RaidSeconds = (int)(Math.Max(1f, Math.Min(30f, l.Num(1))) * 60f); break;
                case "raidloot": RaidLoot = l.Whole(1, 10); break;
                case "routedays": RouteDays = Math.Max(0.1f, Math.Min(30f, l.Num(1))); break;
                case "need":
                    if (Needs.Exists(x => x.Name == l.Id(1))) throw new FormatException($"there's a need {l.At(1)} already");
                    Needs.Add(new NeedDef { Name = l.Id(1), Each = Math.Max(0f, Math.Min(10f, l.After("each", 0f))), Say = l.Has("say") ? l.At(l.Find("say") + 1) : "" });
                    break;
                case "plot":
                    if (Plots.Exists(x => x.Name.Equals(l.Id(1), StringComparison.OrdinalIgnoreCase))) throw new FormatException($"there's a plot {l.At(1)} already");
                    Plots.Add(ReadPlot(l));
                    break;
                case "was": Was.Add(new WasDef { Id = l.Id(1), Kind = l.Id(2), Plot = l.Id(3) }); break;
                case "text": Texts[l.Id(1)] = l.Rest(2); break;
                default: throw new FormatException($"there's no \"{word}\" before the first stage");
            }
        }

        private void ReadStage(StageDef s, string word, Line l)
        {
            switch (word)
            {
                case "food": s.Food = l.Whole(1, 1); break;
                case "bring": Put(s.Asks, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "level": s.Level = ReadLevel(l, 1, 1); break;
                case "want": Put(s.Wants, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "clear": Put(s.Foes, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "share": Put(s.Share, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "sell":
                    s.Sells.Add(ReadSale(l));
                    break;
                case "mend": s.Mends.Add(l.Id(1)); break;
                case "offer": s.Offer = l.Id(1); break;
                case "build": s.Builds.Add(ReadBuild(l)); break;
                case "person": s.People.Add(ReadPerson(l)); break;
                case "raid": Put(s.Raid, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "routepay": Put(s.RoutePay, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "routeget": Put(s.RouteGet, new Goods(l.Id(1), l.Whole(2, 1))); break;
                case "title" when s.Key.Length > 0: s.Name = l.Rest(1); break;
                case "say" when s.Key.Length > 0: s.Say = l.Rest(1); break;
                case "move":
                {
                    var p = new PersonDef { Slot = l.Id(1), Range = l.After("range", 0f) };
                    l.Spot(out p.X, out p.Z);
                    s.Moves.Add(p);
                    break;
                }
                default: throw new FormatException($"there's no \"{word}\" in a stage");
            }
        }

        private static SaleDef ReadSale(Line l) => new SaleDef { Prefab = l.Id(1), Stack = l.Whole(2, 1), Price = l.Whole(3, 1), Daily = l.Has("daily") ? l.Whole(l.Find("daily") + 1, 1) : 0 };

        private BuildDef ReadBuild(Line l)
        {
            var b = new BuildDef { File = l.At(1), Id = l.Has("as") ? l.Id(l.Find("as") + 1) : l.Id(1), Turn = l.After("turn", 0f), Sink = l.After("sink", 0f), Worn = l.Has("worn"), Size = Math.Max(0f, Math.Min(60f, l.After("size", 0f))), Ground = l.Has("ground") ? ReadGround(l, l.Find("ground") + 1) : "" };
            l.Spot(out b.X, out b.Z);
            if (AllBuilds.Any(x => x.Id.Equals(b.Id, StringComparison.OrdinalIgnoreCase))) throw new FormatException($"there's a {b.Id} already (name this one with: as other_name)");
            return b;
        }

        private PersonDef ReadPerson(Line l)
        {
            if (!Roles.TryGetValue(l.At(2), out PersonRole role)) throw new FormatException($"\"{l.At(2)}\" should be villager, elder, guard or trader");
            var p = new PersonDef { Slot = l.Id(1), Role = role, Range = l.After("range", role == PersonRole.Guard ? 10f : role == PersonRole.Villager ? 8f : 3f), Name = l.Has("named") ? l.At(l.Find("named") + 1) : "" };
            l.Spot(out p.X, out p.Z);
            if (AllPeople.Any(x => x.Slot.Equals(p.Slot, StringComparison.OrdinalIgnoreCase))) throw new FormatException($"there's a {p.Slot} already");
            return p;
        }

        private static void Put(List<Goods> list, Goods g)
        {
            if (list.Exists(x => x.Prefab.Equals(g.Prefab, StringComparison.OrdinalIgnoreCase))) throw new FormatException($"{g.Prefab} is there already");
            list.Add(g);
        }

        /// <summary>The stages, then the paths.</summary>
        public IEnumerable<StageDef> AllStages => Stages.Concat(Paths);
        /// <summary>Every building there can be, whoever or whatever brings it.</summary>
        public IEnumerable<BuildDef> AllBuilds => AllStages.SelectMany(s => s.Builds).Concat(Requests.SelectMany(r => r.Choices).SelectMany(c => c.Builds)).Concat(Errands.SelectMany(e => e.Builds));
        public IEnumerable<PersonDef> AllPeople => AllStages.SelectMany(s => s.People).Concat(Requests.SelectMany(r => r.Choices).SelectMany(c => c.People)).Concat(Errands.Where(e => e.Who != null).Select(e => e.Who));

        /// <summary>The files of all of them: what everyone in the game has to have. (Also the plain ones, that may still stand somewhere.)</summary>
        public IEnumerable<string> AllFiles => AllBuilds.Select(b => b.File).Concat(Buildings.SelectMany(b => b.Files).Select(f => f.Name)).Concat(Buildings.Select(b => b.Name)).Distinct(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// How big the building files are (the furthest a piece is from the middle; null: there's no such file), so a village only
        /// picks what fits. Gives what's wrong with that, in words.
        /// </summary>
        public List<string> Measure(Func<string, float?> reach, Func<string, float> sink = null)
        {
            if (sink != null)
            {
                foreach (FileDef f in Buildings.SelectMany(b => b.Files).Where(f => !f.SinkSaid)) f.Sink = sink(f.Name);
                foreach (BuildDef b in AllBuilds.Where(b => b.Sink == 0f)) b.Sink = sink(b.File);
            }
            foreach (BuildingDef b in Buildings.Where(b => b.Spare != null)) b.Spare.Reach = reach(b.Spare.Name) ?? -1f;
            var wrong = new List<string>();
            foreach (BuildingDef b in Buildings)
            {
                foreach (FileDef f in b.Files)
                {
                    f.Reach = reach(f.Name) ?? -1f;
                    if (f.Reach < 0f || b.Most == 0) continue;
                    List<PlotDef> may = Plots.Where(p => VillageRules.MayStand(b, p)).ToList();
                    if (may.Count > 0 && !may.Exists(p => VillageRules.Fits(f, p)))
                        wrong.Add($"{f.Name}.blueprint is {M(f.Reach * 2f)} m across, and the biggest plot for a {b.Name} is {M(may.Max(p => p.Size))}: it's left out");
                }
            }
            foreach (BuildDef b in AllBuilds.Where(b => b.Of.Length > 0))
            {
                if (b.Size <= 0f) b.Size = RoomFor(b, reach);
                foreach (FileDef f in Building(b.Of).Files.Where(f => f.Level > 1 && f.Reach >= 0f && f.Reach * 2f > b.Size + 0.25f))
                    wrong.Add($"{f.Name}.blueprint is {M(f.Reach * 2f)} m across, and there's room for {M(b.Size)} where the {b.Id} stands: that one can't become a {f.Name}");
            }
            return wrong;
        }

        private static string M(float v) => v.ToString("0.#", CultureInfo.InvariantCulture);

        /// <summary>How many metres across a building of a "build" line can become where it stands. Two that can both grow share what's between them.</summary>
        private float RoomFor(BuildDef me, Func<string, float?> reach)
        {
            float now = reach(me.File) ?? 0f;
            if (now >= 12f) return Radius * 2f; // a wall round the village
            float room = Radius - new P3(me.X, 0f, me.Z).Flat;
            foreach (PlotDef p in Plots.Where(p => !p.Around && !p.Outside)) room = Math.Min(room, new P3(p.X - me.X, 0f, p.Z - me.Z).Flat - p.Size / 2f);
            foreach (BuildDef b in AllBuilds.Where(b => b != me))
            {
                float r = reach(b.File) ?? 0f, far = new P3(b.X - me.X, 0f, b.Z - me.Z).Flat;
                if (r >= 12f) continue;
                room = Math.Min(room, far - r - 0.5f);
                if (b.Of.Length > 0 && Building(b.Of).Files.Exists(f => f.Level > 1)) room = Math.Min(room, far / 2f - 0.25f);
            }
            return Math.Max(now, room) * 2f;
        }

        /// <summary>The stage a request or errand starts to come in: by its name or its number (1 is the village as it's found). -1: no such stage.</summary>
        public int StageOf(string from)
        {
            if (from.Length == 0) return 0;
            if (int.TryParse(from, NumberStyles.None, CultureInfo.InvariantCulture, out int n)) return n >= 1 && n <= Stages.Count ? n - 1 : -1;
            return Stages.FindIndex(s => s.Name.Equals(from, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>What names something that isn't there is left out, so nothing later has to look.</summary>
        private void Check()
        {
            foreach (BuildDef b in AllBuilds)
            {
                BuildingDef kind = Building(b.File) ?? Buildings.Find(k => LevelIn(k.Name, b.File) > 0);
                if (kind == null) continue;
                b.Of = kind.Name;
                b.Level = Math.Max(1, LevelIn(kind.Name, b.File));
            }
            foreach (BuildingDef b in Buildings)
            {
                if (b.Files.Count == 0) b.Files.Add(new FileDef { Name = b.Name, Plain = true });
                foreach (LevelDef l in b.Levels)
                    foreach (Goods g in l.Gives.Where(g => !Needs.Exists(n => n.Name == g.Prefab)).ToList()) { Problems.Add($"building {b.Name}, level {l.Level}: there's no need {g.Prefab} (gives)"); l.Gives.Remove(g); }
                foreach (Goods g in b.Gives.Where(g => !Needs.Exists(n => n.Name == g.Prefab)).ToList()) { Problems.Add($"building {b.Name}: there's no need {g.Prefab} (gives)"); b.Gives.Remove(g); }
                if (b.Gives.Count == 0 && b.Most > 0) Problems.Add($"building {b.Name} gives nothing, so a village never picks it");
                if (b.From.Length > 0 && StageOf(b.From) < 0 && !Paths.Exists(p => p.Key == b.From)) { Problems.Add($"building {b.Name}: there's no stage or path {b.From}"); b.Most = 0; }
                if (b.Most > 0 && Plots.Count > 0 && !Plots.Exists(p => VillageRules.MayStand(b, p))) Problems.Add($"building {b.Name}: no plot is for it");
            }
            foreach (StageDef s in AllStages)
                foreach (Goods w in s.Wants.ToList())
                {
                    string why = !Needs.Exists(n => n.Name == w.Prefab) ? $"there's no need {w.Prefab}" : !Buildings.Exists(b => b.GivesOf(w.Prefab) > 0) ? $"no building gives {w.Prefab}" : null;
                    if (why == null) continue;
                    Problems.Add($"stage {s.Name}: {why} (want)");
                    s.Wants.Remove(w);
                }
            foreach (PlotDef p in Plots)
            {
                foreach (string f in p.For.Where(f => Building(f) == null)) Problems.Add($"plot {p.Name}: there's no building {f}");
                if (p.Around && p.For.Count == 0) Problems.Add($"plot {p.Name} goes round the village, so it has to say what it's for");
                if (p.Outside) { if (p.For.Count == 0) Problems.Add($"plot {p.Name} is outside the village, so it has to say what it's for"); continue; }
                if (new P3(p.X, 0f, p.Z).Flat + p.Size / 2f > Radius + 0.5f) Problems.Add($"plot {p.Name} reaches out of the village's radius of {Radius:0} m");
                foreach (PlotDef q in Plots.TakeWhile(q => q != p))
                    if (!p.Around && !q.Around && !q.Outside && new P3(p.X - q.X, 0f, p.Z - q.Z).Flat < (p.Size + q.Size) / 2f - 0.5f) Problems.Add($"plots {q.Name} and {p.Name} lie over each other");
            }
            foreach (WasDef w in Was.Where(w => Building(w.Kind) == null || Plot(w.Plot) == null).ToList()) { Problems.Add($"was {w.Id}: there's no building {w.Kind} or no plot {w.Plot}"); Was.Remove(w); }
            if (!Grows && Plots.Count + Needs.Count > 0) Problems.Add("to grow building by building, a village takes all three: building, need and plot");
            foreach (StageDef s in AllStages)
            {
                foreach (string m in s.Mends.Where(m => !AllBuilds.Any(b => b.Id == m)).ToList()) { Problems.Add($"stage {s.Name}: no building called {m} to mend"); s.Mends.Remove(m); }
                foreach (PersonDef m in s.Moves.Where(m => !AllPeople.Any(p => p.Slot == m.Slot)).ToList()) { Problems.Add($"stage {s.Name}: nobody called {m.Slot} to move"); s.Moves.Remove(m); }
                if (s.Offer.Length > 0 && !AllPeople.Any(p => p.Slot == s.Offer)) { Problems.Add($"stage {s.Name}: nobody called {s.Offer} to offer"); s.Offer = ""; }
                if (s.RoutePay.Count > 0 != s.RouteGet.Count > 0) { Problems.Add($"stage {s.Name}: a supply route takes both routepay and routeget"); s.RoutePay.Clear(); s.RouteGet.Clear(); }
            }
            foreach (BuildDef b in AllBuilds) if (new P3(b.X, 0f, b.Z).Flat > Radius) Problems.Add($"{b.Id} stands outside the village's radius of {Radius:0} m");
            foreach (WorkerDef w in Workers.ToList())
            {
                foreach (string b in w.In.Where(b => !AllBuilds.Any(x => x.Id == b) && Building(b) == null).ToList()) { Problems.Add($"worker {w.Slot}: no building called {b} (in)"); w.In.Remove(b); }
                PersonDef p = AllPeople.FirstOrDefault(x => x.Slot == w.Slot);
                string why = p == null ? "nobody's called that" : p.Role != PersonRole.Villager ? "only a villager can do it" : w.Kind != WorkKind.Fish && w.Kind != WorkKind.Build && w.In.Count == 0 ? "it takes a building to work in (in ...)" : null;
                if (why == null) continue;
                Problems.Add($"worker {w.Slot} is left out: {why}");
                Workers.Remove(w);
            }
            foreach (RequestDef r in Requests.ToList())
            {
                string why = StageOf(r.From) < 0 ? $"there's no stage {r.From}" : r.Say.Length == 0 ? "it says nothing (say ...)" : r.Choices.Count < 2 ? "it needs two choices or more" : null;
                foreach (ChoiceDef c in r.Choices)
                    foreach (string slot in c.Away.Keys.ToList())
                    {
                        PersonDef p = AllPeople.FirstOrDefault(x => x.Slot == slot);
                        if (p != null && p.Role != PersonRole.Elder) continue;
                        Problems.Add($"request {r.Id}: {(p == null ? $"nobody called {slot}" : "the elder can't go")} (away)");
                        c.Away.Remove(slot);
                    }
                if (r.Again && r.Choices.Any(c => c.Lasts)) { Problems.Add($"request {r.Id}: an answer changes the village for good, so it's asked once"); r.Again = false; }
                if (why == null) { foreach (ChoiceDef c in r.Choices.Where(c => !c.Costs)) Problems.Add($"request {r.Id}: \"{c.Text}\" costs nothing"); continue; } // a word of advice; it still works
                Problems.Add($"request {r.Id} is left out: {why}");
                Requests.Remove(r);
            }
            foreach (ErrandDef e in Errands.ToList())
            {
                string why = StageOf(e.From) < 0 ? $"there's no stage {e.From}" : e.Say.Length == 0 ? "it says nothing (say ...)"
                    : (e.Kind == ErrandKind.Find || e.Kind == ErrandKind.Escort) && e.Who == null ? "it needs a person" : e.Kind == ErrandKind.Stolen && e.Foes.Count == 0 ? "someone has to have it (foe ...)"
                    : e.Kind == ErrandKind.Guard && e.Foes.Count == 0 ? "someone has to come (foe ...)" : e.Who != null && e.Kind != ErrandKind.Find && e.Kind != ErrandKind.Escort ? "only find and escort are about a person" : null;
                if (why == null)
                {
                    if (e.Night && !e.HasPoints && e.Kind != ErrandKind.Guard) { Problems.Add($"errand {e.Id}: only search, beacons and guard can be for the night"); e.Night = false; }
                    if (e.Again && e.Who != null) { Problems.Add($"errand {e.Id}: the same person can't come twice: it's asked once"); e.Again = false; }
                    continue;
                }
                Problems.Add($"errand {e.Id} is left out: {why}");
                Errands.Remove(e);
            }
            if (Stages.Count == 0) Problems.Add("no stage in it");
            else if (Stages[0].Food > 0 || Stages[0].Asks.Count > 0 || Stages[0].Foes.Count > 0)
            {
                Problems.Add("the first stage is the village as it's found: it can't ask for anything");
                Stages[0].Food = 0; Stages[0].Asks.Clear(); Stages[0].Foes.Clear();
            }
        }

        /// <summary>Every amount asked for times this (the AmountFactor setting), never less than 1.</summary>
        public void Scale(float factor)
        {
            if (factor <= 0f || Math.Abs(factor - 1f) < 0.001f) return;
            int Of(int n) => Math.Max(1, (int)Math.Round(n * (double)factor));
            void All(List<Goods> l) { for (int i = 0; i < l.Count; i++) l[i] = new Goods(l[i].Prefab, Of(l[i].Count)); }
            foreach (StageDef s in AllStages)
            {
                if (s.Food > 0) s.Food = Of(s.Food);
                All(s.Asks);
            }
            foreach (BuildingDef b in Buildings) { All(b.Asks); foreach (LevelDef l in b.Levels) All(l.Asks); }
            foreach (ChoiceDef c in Requests.SelectMany(r => r.Choices)) All(c.Needs);
            All(Feast);
        }
    }
}
