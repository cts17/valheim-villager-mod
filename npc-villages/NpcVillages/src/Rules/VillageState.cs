using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace NpcVillages
{
    public enum JobState { None = 0, Taken = 1, Done = 2 }

    /// <summary>What was counted from one delivery, so the same delivery sent twice counts once.</summary>
    public sealed class Receipt
    {
        public string Id = "";
        public int Stage; // the stage it was counted in
        public int Site; // and for which building (VillageState.SiteNo)
        public readonly List<Counted> Lines = new List<Counted>();

        public int Of(string prefab) => Lines.Where(l => l.Prefab == prefab).Sum(l => l.Count);
    }

    public enum RaidState { None = 0, Coming = 1, On = 2 }

    public enum ErrandState { None = 0, Offered = 1, Taken = 2, Back = 3 } // Back: on the way home, with who or what it was about

    /// <summary>Each: food tenths for one, 0 when it was counted as goods for the next stage, -1 when it only passed from hand to hand, -2 for the building that's next.</summary>
    public struct Counted { public string Prefab; public int Count, Each; }

    /// <summary>A building the village added by itself, and where. Id: what its pieces in the world are marked with.</summary>
    public struct Placed { public string Id, Kind, Plot, File; }

    /// <summary>A building that was made better: how good it is now, and from which file.</summary>
    public struct Raised { public int Level; public string File; }

    /// <summary>
    /// Everything a village has to remember, saved as one line of text on its marker. One line, so it's always whole: the stage,
    /// the counts and the receipts can never be from different moments. Names in it are letters, digits, _ and - only.
    /// </summary>
    public sealed class VillageState
    {
        public const int Version = 1;
        public const int MostReceipts = 24;

        public string Id = "";
        public int Stage;
        public bool Ground;
        public float GroundY;
        public int Food; // tenths of a meal
        public readonly Dictionary<string, int> Got = new Dictionary<string, int>();
        public JobState Job;
        public bool FoesOut; // they've been set down
        public float FoesX, FoesZ;
        public readonly SortedSet<int> Foes = new SortedSet<int>(); // the numbers of those still alive
        public double ReadyAt; // when the next stage stands; 0: it still needs things
        public readonly Dictionary<string, int> Begun = new Dictionary<string, int>(); // building, and which version of it
        public readonly HashSet<string> Built = new HashSet<string>();
        public readonly HashSet<string> Mended = new HashSet<string>();
        public double ShareAt;
        public int Shares; // waiting to be picked up
        public readonly HashSet<string> Made = new HashSet<string>(); // people who were given their place
        public readonly Dictionary<string, double> Gone = new Dictionary<string, double>(); // who's away, and until when
        public bool OfferTaken;
        public readonly List<Receipt> Receipts = new List<Receipt>();

        // from 0.2.0
        public string Path = ""; // picked by a player
        public bool PathStands;
        public int Goodwill;
        public int Helpers; // players' own villagers waiting here, when last looked at
        public readonly Dictionary<string, int> Aside = new Dictionary<string, int>(); // for whoever comes by, with the shares
        public readonly Dictionary<string, int> Did = new Dictionary<string, int>(); // requests and errands, and which answer it was
        public string Asks = ""; // the request that's open
        public double AskAt; // when the next one comes
        public RaidState Raid;
        public double RaidAt; // when the next comes; while one is coming or on: when that begins or ends
        public int RaidNo, Looted; // how many there were; how much of the village's things they have by now
        public readonly SortedSet<int> Raiders = new SortedSet<int>();
        public string Errand = "";
        public ErrandState ErrandIs;
        public double ErrandAt;
        public int ErrandNo;
        public bool ErrandSet; // its place is found, and who and what belongs there is there
        public float ErrandX, ErrandZ;
        public readonly SortedSet<int> ErrandFoes = new SortedSet<int>();
        public long Carrier; // the player who has what was stolen, or whom someone walks with
        // from 0.3.0
        public int AskNo; // how many requests and errands there were, together
        public string LastAsk = "", LastErrand = "";
        public bool LastAskNew, LastErrandNew; // it was the first time
        public readonly Dictionary<string, int> Seen = new Dictionary<string, int>(); // each one's last turn (AskNo)
        public readonly Dictionary<string, double> Later = new Dictionary<string, double>(); // requests whose answer still has to bring something, and when
        public readonly Dictionary<string, double> Away = new Dictionary<string, double>(); // who was sent somewhere, until when
        public readonly List<P3> ErrandPoints = new List<P3>(); // where the things or beacons of an errand are (no height)
        public readonly Dictionary<int, double> ErrandGot = new Dictionary<int, double>(); // which were found, or until when which burn
        public double ErrandEnds; // when time's up
        public int ErrandWave; // how many have come
        // from 0.4.0
        public int Shore; // 1: there's one to fish from; -1: there's none; 0: not looked for yet
        public P3 ShoreAt, ShoreLook; // where to stand, and the water (no height)
        public double FeastAt, FeastUntil; // when the next can be; until when this one lasts

        // from 0.5.0
        public bool AskKept; // npcv_now brought the open request up: it stays, whatever the season

        // from 0.6.0
        public bool Grows; // it was seen by a file with plots: what came before that is taken over
        public readonly List<Placed> Added = new List<Placed>(); // that stand, or are finished as soon as someone's there to see
        public Placed Site; // the one that's next. No Kind: none
        public int SiteNo; // goes up with each: goods brought for an earlier one can't be put right any more
        public double SiteFrom, SiteTo; // when work on it began, and is done; 0: it still needs things
        public readonly Dictionary<string, int> Stock = new Dictionary<string, int>(); // goods for buildings
        // from 2.1.0
        public int SiteLevel; // above 0: the site is a building that stands (Site.Id) and is made better, to this level
        public readonly Dictionary<string, Raised> Better = new Dictionary<string, Raised>(); // which were, by their id
        // from 2.2.0
        public readonly Dictionary<string, OutSpot> Out = new Dictionary<string, OutSpot>(); // where its plots outside the wall came to be
        public readonly List<Area> Land = new List<Area>(); // its fields and pastures
        public int LandNo;
        /// <summary>Plots a player has built on. Not saved: only the game that runs the village knows, and looks again now and then.</summary>
        public readonly HashSet<string> Taken = new HashSet<string>();

        public bool HasSite => !string.IsNullOrEmpty(Site.Kind);
        public bool Building => HasSite && SiteTo > 0;
        public bool Raising => HasSite && SiteLevel > 0;

        /// <summary>Goes up with each stage, the path's own included: what was meant for an earlier one doesn't count any more.</summary>
        public int Mark => Stage + (PathStands ? 1 : 0);

        private static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
        private static string N(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        public string Save()
        {
            var sb = new StringBuilder();
            void Put(string k, string v) { if (v.Length > 0) sb.Append(sb.Length > 0 ? ";" : "").Append(k).Append('=').Append(v); }
            string Join(IEnumerable<string> l) => string.Join(",", l);
            Put("v", Version.ToString(CultureInfo.InvariantCulture));
            Put("id", Id);
            Put("stage", N(Stage));
            if (Ground) Put("ground", N(GroundY));
            if (Food > 0) Put("food", N(Food));
            Put("got", Join(Got.Where(g => g.Value > 0).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + ":" + N(g.Value))));
            if (Job != JobState.None) Put("job", N((int)Job));
            if (FoesOut) Put("spot", N(FoesX) + ":" + N(FoesZ));
            Put("foes", Join(Foes.Select(f => N(f))));
            if (ReadyAt > 0) Put("ready", N(ReadyAt));
            Put("begun", Join(Begun.OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + ":" + N(g.Value))));
            Put("built", Join(Built.OrderBy(x => x, StringComparer.Ordinal)));
            Put("mended", Join(Mended.OrderBy(x => x, StringComparer.Ordinal)));
            if (ShareAt > 0) Put("shareat", N(ShareAt));
            if (Shares > 0) Put("shares", N(Shares));
            Put("made", Join(Made.OrderBy(x => x, StringComparer.Ordinal)));
            Put("gone", Join(Gone.OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + ":" + N(g.Value))));
            if (OfferTaken) Put("joined", "1");
            Put("path", Path);
            if (PathStands) Put("pathstands", "1");
            if (Goodwill != 0) Put("goodwill", N(Goodwill));
            if (Helpers != 0) Put("helpers", N(Helpers));
            Put("aside", Join(Aside.Where(g => g.Value > 0).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + ":" + N(g.Value))));
            Put("did", Join(Did.OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + ":" + N(g.Value))));
            Put("asks", Asks);
            if (AskAt > 0) Put("askat", N(AskAt));
            if (AskKept && Asks.Length > 0) Put("askkept", "1");
            if (Raid != RaidState.None) Put("raid", N((int)Raid));
            if (RaidAt > 0) Put("raidat", N(RaidAt));
            if (RaidNo > 0) Put("raidno", N(RaidNo));
            if (Looted > 0) Put("looted", N(Looted));
            Put("raiders", Join(Raiders.Select(f => N(f))));
            Put("errand", Errand);
            if (ErrandIs != ErrandState.None) Put("errandis", N((int)ErrandIs));
            if (ErrandAt > 0) Put("errandat", N(ErrandAt));
            if (ErrandNo > 0) Put("errandno", N(ErrandNo));
            if (ErrandSet) Put("errandspot", N(ErrandX) + ":" + N(ErrandZ));
            Put("errandfoes", Join(ErrandFoes.Select(f => N(f))));
            if (Carrier != 0) Put("carrier", Carrier.ToString(CultureInfo.InvariantCulture));
            if (AskNo > 0) Put("askno", N(AskNo));
            if (LastAsk.Length > 0) Put("lastask", LastAsk + ":" + (LastAskNew ? "1" : "0"));
            if (LastErrand.Length > 0) Put("lasterrand", LastErrand + ":" + (LastErrandNew ? "1" : "0"));
            Put("seen", Join(Seen.OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + ":" + N(g.Value))));
            Put("later", Join(Later.OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + ":" + N(g.Value))));
            Put("away", Join(Away.OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + ":" + N(g.Value))));
            Put("points", Join(ErrandPoints.Select(p => N(p.X) + ":" + N(p.Z))));
            Put("pointsgot", Join(ErrandGot.OrderBy(g => g.Key).Select(g => N(g.Key) + ":" + N(g.Value))));
            if (ErrandEnds > 0) Put("errandends", N(ErrandEnds));
            if (ErrandWave > 0) Put("errandwave", N(ErrandWave));
            if (Shore != 0) Put("shore", Shore < 0 ? "no" : string.Join(":", N(ShoreAt.X), N(ShoreAt.Z), N(ShoreLook.X), N(ShoreLook.Z)));
            if (FeastAt > 0) Put("feastat", N(FeastAt));
            if (FeastUntil > 0) Put("feastuntil", N(FeastUntil));
            if (Grows) Put("grows", "1");
            string One(Placed p) => string.Join(":", p.Id, p.Kind, p.Plot, p.File);
            Put("added", Join(Added.Select(One)));
            if (HasSite) Put("site", One(Site));
            if (SiteNo > 0) Put("siteno", N(SiteNo));
            if (HasSite && SiteLevel > 0) Put("sitelevel", N(SiteLevel));
            Put("better", Join(Better.OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + ":" + N(g.Value.Level) + ":" + g.Value.File)));
            Put("out", Join(Out.OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => string.Join(":", g.Key, N(g.Value.X), N(g.Value.Z), N(g.Value.Turn), N(g.Value.Y)))));
            Put("land", Join(Land.Select(a => a.Save())));
            if (LandNo > 0) Put("landno", N(LandNo));
            if (SiteTo > 0) Put("sitetime", N(SiteFrom) + ":" + N(SiteTo));
            Put("stock", Join(Stock.Where(g => g.Value > 0).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + ":" + N(g.Value))));
            Put("receipts", Join(Receipts.Select(r => r.Id + "*" + N(r.Stage) + (r.Site > 0 ? "*" + N(r.Site) : "") + string.Concat(r.Lines.Select(l => $":{l.Prefab}*{N(l.Count)}*{N(l.Each)}")))));
            return sb.ToString();
        }

        /// <summary>Null when it can't be read (from a later version, or damaged): then nothing may be written over it.</summary>
        public static VillageState Read(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            try
            {
                var s = new VillageState();
                int version = 0;
                CultureInfo inv = CultureInfo.InvariantCulture;
                foreach (string part in text.Split(';'))
                {
                    int eq = part.IndexOf('=');
                    if (eq < 0) return null;
                    string v = part.Substring(eq + 1);
                    string[] list = v.Split(',');
                    IEnumerable<string[]> Pairs() => list.Select(x => x.Split(':'));
                    Placed One(string[] p) => new Placed { Id = p[0], Kind = p[1], Plot = p[2], File = p[3] };
                    switch (part.Substring(0, eq))
                    {
                        case "v": version = int.Parse(v, inv); break;
                        case "id": s.Id = v; break;
                        case "stage": s.Stage = int.Parse(v, inv); break;
                        case "ground": s.Ground = true; s.GroundY = float.Parse(v, inv); break;
                        case "food": s.Food = int.Parse(v, inv); break;
                        case "got": foreach (string[] p in Pairs()) s.Got[p[0]] = int.Parse(p[1], inv); break;
                        case "job": s.Job = (JobState)int.Parse(v, inv); break;
                        case "spot": s.FoesOut = true; s.FoesX = float.Parse(v.Split(':')[0], inv); s.FoesZ = float.Parse(v.Split(':')[1], inv); break;
                        case "foes": foreach (string x in list) s.Foes.Add(int.Parse(x, inv)); break;
                        case "ready": s.ReadyAt = double.Parse(v, inv); break;
                        case "begun": foreach (string[] p in Pairs()) s.Begun[p[0]] = int.Parse(p[1], inv); break;
                        case "built": s.Built.UnionWith(list); break;
                        case "mended": s.Mended.UnionWith(list); break;
                        case "shareat": s.ShareAt = double.Parse(v, inv); break;
                        case "shares": s.Shares = int.Parse(v, inv); break;
                        case "made": s.Made.UnionWith(list); break;
                        case "gone": foreach (string[] p in Pairs()) s.Gone[p[0]] = double.Parse(p[1], inv); break;
                        case "joined": s.OfferTaken = v == "1"; break;
                        case "path": s.Path = v; break;
                        case "pathstands": s.PathStands = v == "1"; break;
                        case "goodwill": s.Goodwill = int.Parse(v, inv); break;
                        case "helpers": s.Helpers = int.Parse(v, inv); break;
                        case "aside": foreach (string[] p in Pairs()) s.Aside[p[0]] = int.Parse(p[1], inv); break;
                        case "did": foreach (string[] p in Pairs()) s.Did[p[0]] = int.Parse(p[1], inv); break;
                        case "asks": s.Asks = v; break;
                        case "askat": s.AskAt = double.Parse(v, inv); break;
                        case "askkept": s.AskKept = v == "1"; break;
                        case "raid": s.Raid = (RaidState)int.Parse(v, inv); break;
                        case "raidat": s.RaidAt = double.Parse(v, inv); break;
                        case "raidno": s.RaidNo = int.Parse(v, inv); break;
                        case "looted": s.Looted = int.Parse(v, inv); break;
                        case "raiders": foreach (string x in list) s.Raiders.Add(int.Parse(x, inv)); break;
                        case "errand": s.Errand = v; break;
                        case "errandis": s.ErrandIs = (ErrandState)int.Parse(v, inv); break;
                        case "errandat": s.ErrandAt = double.Parse(v, inv); break;
                        case "errandno": s.ErrandNo = int.Parse(v, inv); break;
                        case "errandspot": s.ErrandSet = true; s.ErrandX = float.Parse(v.Split(':')[0], inv); s.ErrandZ = float.Parse(v.Split(':')[1], inv); break;
                        case "errandfoes": foreach (string x in list) s.ErrandFoes.Add(int.Parse(x, inv)); break;
                        case "carrier": s.Carrier = long.Parse(v, inv); break;
                        case "askno": s.AskNo = int.Parse(v, inv); break;
                        case "lastask": s.LastAsk = v.Split(':')[0]; s.LastAskNew = v.Split(':')[1] == "1"; break;
                        case "lasterrand": s.LastErrand = v.Split(':')[0]; s.LastErrandNew = v.Split(':')[1] == "1"; break;
                        case "seen": foreach (string[] p in Pairs()) s.Seen[p[0]] = int.Parse(p[1], inv); break;
                        case "later": foreach (string[] p in Pairs()) s.Later[p[0]] = double.Parse(p[1], inv); break;
                        case "away": foreach (string[] p in Pairs()) s.Away[p[0]] = double.Parse(p[1], inv); break;
                        case "points": foreach (string[] p in Pairs()) s.ErrandPoints.Add(new P3(float.Parse(p[0], inv), 0f, float.Parse(p[1], inv))); break;
                        case "pointsgot": foreach (string[] p in Pairs()) s.ErrandGot[int.Parse(p[0], inv)] = double.Parse(p[1], inv); break;
                        case "errandends": s.ErrandEnds = double.Parse(v, inv); break;
                        case "errandwave": s.ErrandWave = int.Parse(v, inv); break;
                        case "shore":
                        {
                            string[] p = v.Split(':');
                            s.Shore = p.Length == 4 ? 1 : -1;
                            if (p.Length == 4) { s.ShoreAt = new P3(float.Parse(p[0], inv), 0f, float.Parse(p[1], inv)); s.ShoreLook = new P3(float.Parse(p[2], inv), 0f, float.Parse(p[3], inv)); }
                            break;
                        }
                        case "feastat": s.FeastAt = double.Parse(v, inv); break;
                        case "feastuntil": s.FeastUntil = double.Parse(v, inv); break;
                        case "grows": s.Grows = v == "1"; break;
                        case "added": foreach (string[] p in Pairs()) s.Added.Add(One(p)); break;
                        case "site": s.Site = One(v.Split(':')); break;
                        case "sitelevel": s.SiteLevel = int.Parse(v, inv); break;
                        case "better": foreach (string[] p in Pairs()) s.Better[p[0]] = new Raised { Level = int.Parse(p[1], inv), File = p[2] }; break;
                        case "out": foreach (string[] p in Pairs()) s.Out[p[0]] = new OutSpot { X = float.Parse(p[1], inv), Z = float.Parse(p[2], inv), Turn = float.Parse(p[3], inv), Y = float.Parse(p[4], inv) }; break;
                        case "land": foreach (string[] p in Pairs()) s.Land.Add(Area.Read(p)); break;
                        case "landno": s.LandNo = int.Parse(v, inv); break;
                        case "siteno": s.SiteNo = int.Parse(v, inv); break;
                        case "sitetime": s.SiteFrom = double.Parse(v.Split(':')[0], inv); s.SiteTo = double.Parse(v.Split(':')[1], inv); break;
                        case "stock": foreach (string[] p in Pairs()) s.Stock[p[0]] = int.Parse(p[1], inv); break;
                        case "receipts":
                            foreach (string[] p in Pairs())
                            {
                                string[] head = p[0].Split('*');
                                var r = new Receipt { Id = head[0], Stage = int.Parse(head[1], inv), Site = head.Length > 2 ? int.Parse(head[2], inv) : 0 };
                                foreach (string x in p.Skip(1))
                                {
                                    string[] c = x.Split('*');
                                    r.Lines.Add(new Counted { Prefab = c[0], Count = int.Parse(c[1], inv), Each = int.Parse(c[2], inv) });
                                }
                                s.Receipts.Add(r);
                            }
                            break;
                    }
                }
                return version == Version && s.Id.Length > 0 ? s : null;
            }
            catch (Exception e) when (e is FormatException || e is OverflowException || e is IndexOutOfRangeException) { return null; }
        }
    }
}
