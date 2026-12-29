using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Friendships and rivalries. Each worker keeps a score with up to 8 others (vlg_bonds: uid~score~day|...,
    /// by the lasting id that survives death), from -100 to 100: friends at 40 and up, rivals at -40 and down.
    ///
    /// Working side by side, sparring, an evening at the same fire, a talk, a feast, a fight together and sharing a House
    /// move it; for a pair whose traits clash (or, for one pair in ten, for no reason) a moment can go sour instead. Each
    /// event is reported once, by the one of the pair with the lower id, and sent to both (Rpc). A day without contact
    /// takes a point back toward 0.
    /// </summary>
    internal static class Bonds
    {
        internal static readonly int K_Bonds = "vlg_bonds".GetStableHashCode();
        private static readonly int K_Raised = "vlg_bonds_back".GetStableHashCode(); // just raised: their bonds are still to be asked back
        internal const string Rpc = "VLG_Bond";
        public const float Friend = 40f, Rival = -40f;
        private const int Max = 8;
        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        public static bool On => VillagerConfig.Friendships == null || VillagerConfig.Friendships.Value;
        private static int Today => EnvMan.instance != null ? EnvMan.instance.GetDay() : 0;

        public enum Event { Work, Spar, Fire, Talk, Feast, Fight, House }
        private static readonly float[] Delta = { 1f, 4f, 2f, 1f, 2f, 3f, 1f };
        private static readonly int[] PerDay = { 3, 1, 1, 3, 1, 2, 1 };

        public class Bond { public long Uid; public float Score; public int Day; }

        public static long Id(Villager v) => v == null || !v.IsValid ? 0L : v.IsRunHere ? TombReclaim.EnsureUid(v.Zdo) : v.Zdo.GetLong(TombReclaim.K_Uid, 0L);

        // ---------- reading ----------

        private static readonly Dictionary<ZDOID, KeyValuePair<string, List<Bond>>> s_cache = new Dictionary<ZDOID, KeyValuePair<string, List<Bond>>>();

        public static List<Bond> Of(Villager v)
        {
            if (v == null || !v.IsValid) return new List<Bond>();
            string t = v.Zdo.GetString(K_Bonds, "");
            if (s_cache.TryGetValue(v.Zdo.m_uid, out KeyValuePair<string, List<Bond>> had) && had.Key == t) return had.Value;
            List<Bond> list = Read(t);
            if (s_cache.Count > 200) s_cache.Clear();
            s_cache[v.Zdo.m_uid] = new KeyValuePair<string, List<Bond>>(t, list);
            return list;
        }

        /// <summary>The bonds in a villager's saved text.</summary>
        internal static List<Bond> Read(string t)
        {
            var list = new List<Bond>();
            foreach (string part in t.Split(new[] { '|' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = part.Split('~');
                if (f.Length < 3) continue;
                if (long.TryParse(f[0], NumberStyles.Integer, CI, out long uid) && float.TryParse(f[1], NumberStyles.Float, CI, out float sc)
                    && int.TryParse(f[2], NumberStyles.Integer, CI, out int day))
                    list.Add(new Bond { Uid = uid, Score = sc, Day = day });
            }
            return list;
        }

        public static float Score(Villager a, Villager b)
        {
            long id = Id(b);
            if (id == 0L) return 0f;
            foreach (Bond x in Of(a)) if (x.Uid == id) return x.Score;
            return 0f;
        }

        public static bool IsFriend(Villager a, Villager b) => On && a != null && b != null && a != b && Score(a, b) >= Friend;
        public static bool IsRival(Villager a, Villager b) => On && a != null && b != null && a != b && Score(a, b) <= Rival;

        /// <summary>The loaded villager with this lasting id, or null.</summary>
        public static Villager Find(long uid)
        {
            if (uid == 0L) return null;
            foreach (Villager o in Villager.Instances)
                if (o != null && o.IsValid && o.Zdo.GetLong(TombReclaim.K_Uid, 0L) == uid) return o;
            return null;
        }

        public static IEnumerable<Villager> Friends(Villager v) =>
            On ? Of(v).Where(b => b.Score >= Friend).Select(b => Find(b.Uid)).Where(o => o != null) : Enumerable.Empty<Villager>();
        public static IEnumerable<Villager> Rivals(Villager v) =>
            On ? Of(v).Where(b => b.Score <= Rival).Select(b => Find(b.Uid)).Where(o => o != null) : Enumerable.Empty<Villager>();

        public static bool HasFriendHere(Villager v) => Friends(v).Any(o => o.CurrentMode == Villager.Mode.Work && o.HasHome && Vector3.Distance(o.HomePos, v.HomePos) < 1f);

        // ---------- writing ----------

        private static void Apply(Villager v, long other, float delta)
        {
            if (!v.IsRunHere || other == 0L) return;
            List<Bond> list = Of(v).Select(b => new Bond { Uid = b.Uid, Score = b.Score, Day = b.Day }).ToList();
            Bond x = list.FirstOrDefault(b => b.Uid == other);
            if (x == null)
            {
                if (list.Count >= Max) list.Remove(list.OrderBy(b => Mathf.Abs(b.Score)).First());
                list.Add(x = new Bond { Uid = other });
            }
            float cap = 100f;
            // a Loner keeps one friend at most
            if (delta > 0f && Traits.Has(v, Traits.T.Loner) && list.Any(b => b != x && b.Score >= Friend)) cap = Friend - 1f;
            x.Score = Mathf.Clamp(x.Score + delta, -100f, Mathf.Max(cap, Mathf.Min(x.Score, 100f)));
            x.Day = Today;
            Save(v, list);
        }

        private static void Save(Villager v, List<Bond> list)
        {
            var sb = new StringBuilder();
            foreach (Bond b in list)
            {
                if (sb.Length > 0) sb.Append('|');
                sb.Append(b.Uid.ToString(CI)).Append('~').Append(b.Score.ToString("0.#", CI)).Append('~').Append(b.Day.ToString(CI));
            }
            v.Zdo.Set(K_Bonds, sb.ToString());
        }

        internal static void RPC_Bond(Villager v, long other, float delta) => Apply(v, other, delta);

        private static void Send(Villager v, long other, float delta)
        {
            if (v.IsRunHere) Apply(v, other, delta);
            else v.m_nview.InvokeRPC(Rpc, other, delta);
        }

        // ---------- how a pair gets along ----------

        private static readonly Traits.T[][] Clashes =
        {
            new[] { Traits.T.Grumpy, Traits.T.Grumpy }, new[] { Traits.T.Grumpy, Traits.T.Cheerful }, new[] { Traits.T.Lazy, Traits.T.Hardworking },
            new[] { Traits.T.Greedy, Traits.T.Thrifty }, new[] { Traits.T.Loner, Traits.T.Sociable }, new[] { Traits.T.Confident, Traits.T.Confident },
            new[] { Traits.T.HeavyDrinker, Traits.T.Teetotal }, new[] { Traits.T.NightOwl, Traits.T.EarlyRiser },
        };
        private static readonly Traits.T[][] Matches =
        {
            new[] { Traits.T.Sociable, Traits.T.Sociable }, new[] { Traits.T.Cheerful, Traits.T.Cheerful }, new[] { Traits.T.Mentor, Traits.T.Curious },
        };

        /// <summary>How many of their traits clash, or match, from the traits alone (as numbers).</summary>
        internal static int ClashCount(int[] a, int[] b) => Clashes.Count(c => PairOf(a, b, (int)c[0], (int)c[1]));
        internal static int MatchCount(int[] a, int[] b) => Matches.Count(m => PairOf(a, b, (int)m[0], (int)m[1])) + (a.Concat(b).Contains((int)Traits.T.Patient) ? 1 : 0);
        private static bool PairOf(int[] a, int[] b, int x, int y) => (a.Contains(x) && b.Contains(y)) || (a.Contains(y) && b.Contains(x));

        private static bool Pair(Villager a, Villager b, Traits.T x, Traits.T y) =>
            (Traits.Has(a, x) && Traits.Has(b, y)) || (Traits.Has(a, y) && Traits.Has(b, x));

        /// <summary>The traits that clash between them ("Grumpy and Cheerful"), or "" (for the tooltip).</summary>
        public static string ClashText(Villager a, Villager b)
        {
            foreach (Traits.T[] c in Clashes)
                if (Pair(a, b, c[0], c[1])) return Traits.Has(a, c[0]) ? $"{c[0]} and {c[1]}" : $"{c[1]} and {c[0]}";
            return "";
        }

        /// <summary>The chance a shared moment goes sour for this pair (0 to 0.8).</summary>
        private static float Sour(Villager a, Villager b, long ia, long ib)
        {
            int clash = 0, match = 0;
            foreach (Traits.T[] c in Clashes) if (Pair(a, b, c[0], c[1])) clash++;
            foreach (Traits.T[] m in Matches) if (Pair(a, b, m[0], m[1])) match++;
            if (Traits.Has(a, Traits.T.Patient) || Traits.Has(b, Traits.T.Patient)) match++;
            if (((ulong)(ia ^ ib) % 10UL) == 0UL) clash++; // some pairs just don't get along
            return Mathf.Clamp(0.15f * clash - 0.05f * match, 0f, 0.8f);
        }

        private static float Scale(Villager v, bool good)
        {
            if (good) return Traits.Has(v, Traits.T.Sociable) ? 1.5f : Traits.Has(v, Traits.T.Loner) ? 0.5f : 1f;
            return Traits.Has(v, Traits.T.Grumpy) ? 1.5f : Traits.Has(v, Traits.T.Cheerful) ? 0.5f : 1f;
        }

        private static readonly Dictionary<string, int> s_today = new Dictionary<string, int>();
        private static int s_todayDay = -1;
        private static readonly HashSet<string> s_firsts = new HashSet<string>();

        /// <summary>A shared moment. Only the one with the lower id reports it; both get the same change.</summary>
        public static void Shared(Villager a, Villager b, Event e)
        {
            if (!On || a == null || b == null || a == b || !a.IsValid || !b.IsValid || !a.IsRunHere) return;
            if (a.CurrentMode != Villager.Mode.Work || b.CurrentMode != Villager.Mode.Work) return;
            long ia = Id(a), ib = Id(b);
            if (ia == 0L || ib == 0L || ia > ib) return;
            int day = Today;
            if (day != s_todayDay) { s_today.Clear(); s_todayDay = day; }
            string key = ia + ":" + ib + ":" + (int)e;
            s_today.TryGetValue(key, out int n);
            if (n >= PerDay[(int)e]) return;
            s_today[key] = n + 1;
            bool sour = Random.value < Sour(a, b, ia, ib);
            float d = Delta[(int)e] * (sour ? -1f : 1f) * Scale(a, !sour) * Scale(b, !sour);
            float before = Score(a, b);
            Send(a, ib, d);
            Send(b, ia, d);
            float after = before + d;
            if (before < Friend && after >= Friend) First(a, $"{a.VName} and {b.VName} became friends", true);
            else if (before > Rival && after <= Rival) First(a, $"{a.VName} and {b.VName} fell out", false);
        }

        // ---------- a Priest makes peace ----------

        private static readonly int K_Peace = "vlg_peace".GetStableHashCode(); // uid~day|...: when a Priest last talked them round

        /// <summary>Two who have fallen out, and nobody has talked them round lately.</summary>
        public static bool MayMend(Villager a, Villager b)
        {
            if (!IsRival(a, b)) return false;
            string id = Id(b).ToString(CI);
            foreach (string part in a.Zdo.GetString(K_Peace, "").Split('|'))
            {
                string[] f = part.Split('~');
                if (f.Length == 2 && f[0] == id && int.TryParse(f[1], NumberStyles.Integer, CI, out int day)) return Today - day >= FaithRules.MendDays;
            }
            return true;
        }

        /// <summary>A Priest talked them round: both think better of the other. It never goes sour, as a shared moment can.</summary>
        public static void Mend(Villager a, Villager b, float by)
        {
            long ia = Id(a), ib = Id(b);
            if (!On || by <= 0f || ia == 0L || ib == 0L) return;
            Send(a, ib, by);
            Send(b, ia, by);
            Peace(a, ib);
            Peace(b, ia);
        }

        private static void Peace(Villager v, long other)
        {
            if (!v.IsRunHere) return;
            var keep = new List<string> { other.ToString(CI) + "~" + Today.ToString(CI) };
            foreach (string part in v.Zdo.GetString(K_Peace, "").Split('|'))
            {
                string[] f = part.Split('~');
                if (f.Length == 2 && f[0] != other.ToString(CI) && int.TryParse(f[1], NumberStyles.Integer, CI, out int day) && Today - day < FaithRules.MendDays) keep.Add(part);
            }
            v.Zdo.Set(K_Peace, string.Join("|", keep.ToArray()));
        }

        private static void First(Villager a, string line, bool friends)
        {
            if (!s_firsts.Add(line)) return;
            Saga.Note(a.HomePos, line);
            if (friends)
            {
                Player p = Player.m_localPlayer;
                if (p != null && a.IsMine(p) && Vector3.Distance(p.transform.position, a.transform.position) < 60f) Hugin.Tip(Hugin.Friends);
            }
        }

        /// <summary>The same people, reordered so pairs (0-1, 2-3...) are friends where they can be and never rivals if avoidable.</summary>
        public static List<Villager> Pairs(List<Villager> list)
        {
            if (!On || list.Count < 3) return list;
            var left = new List<Villager>(list);
            var outList = new List<Villager>();
            while (left.Count > 0)
            {
                Villager a = left[0];
                left.RemoveAt(0);
                outList.Add(a);
                if (left.Count == 0) break;
                Villager b = left.OrderByDescending(o => Score(a, o)).First();
                if (IsRival(a, b)) b = left.FirstOrDefault(o => !IsRival(a, o)) ?? b;
                left.Remove(b);
                outList.Add(b);
            }
            return outList;
        }

        /// <summary>A chair beside a friend's in the Tavern comes first; 0 means no friend near it, less is closer.</summary>
        public static float SeatScore(Villager v, Vector3 chair)
        {
            float love = Families.SeatScore(v, chair);
            if (!On) return love;
            float best = 0f;
            foreach (Villager f in Friends(v))
            {
                float d = Vector3.Distance(f.transform.position, chair);
                if (d < 3f) best = Mathf.Min(best, d - 3f);
            }
            foreach (Villager r in Rivals(v))
                if (Vector3.Distance(r.transform.position, chair) < 3f) best += 2f;
            return best + love;
        }

        /// <summary>The Houses a villager's rivals sleep in, for choosing a bed.</summary>
        public static HashSet<RoleSign> RivalHouses(Villager v)
        {
            var set = new HashSet<RoleSign>();
            if (!On) return set;
            foreach (Villager r in Rivals(v))
                if (Houses.BedOf(r) is Bed b && Houses.BedBuildingAt(b.transform.position) is RoleSign h) set.Add(h);
            return set;
        }

        // ---------- every 10 s on the runner (Needs.Tick) ----------

        private static readonly Dictionary<string, float> s_side = new Dictionary<string, float>();
        private static readonly Dictionary<ZDOID, int> s_decayDay = new Dictionary<ZDOID, int>();

        public static void Tick(Villager v)
        {
            if (!On || !v.IsRunHere || v.CurrentMode != Villager.Mode.Work || !v.HasHome) return;
            Decay(v);
            long me = Id(v);
            bool working = Routine.PhaseOf(v) == Routine.Phase.Work;
            RoleSign myHouse = Houses.BedOf(v) is Bed bed ? Houses.BedBuildingAt(bed.transform.position) : null;
            foreach (Villager o in Requests.Around(v.Center, v.Radius))
            {
                if (o == null || o == v || !o.IsValid || o.CurrentMode != Villager.Mode.Work || o.IsDown || Id(o) < me) continue;
                float d = Vector3.Distance(o.transform.position, v.transform.position);
                // side by side at work for two minutes
                if (working && d < 10f && Routine.PhaseOf(o) == Routine.Phase.Work)
                {
                    string key = me + ":" + Id(o);
                    s_side.TryGetValue(key, out float t);
                    t += 10f;
                    if (t >= 120f) { Shared(v, o, Event.Work); t = 0f; }
                    s_side[key] = t;
                }
                if (v.InCombat && o.InCombat && d < 15f) Shared(v, o, Event.Fight);
                bool evening = v.Part == ShiftRules.Part.Evening && o.Part == ShiftRules.Part.Evening && Tiers.Of(v) >= Tiers.Outpost; // off, or both at a job for the evening
                if (evening && d < 5f) Shared(v, o, Event.Fire);
                if (evening && d < 8f && IsRival(v, o)) Argue(v, o);
                if (myHouse != null && Houses.BedOf(o) is Bed ob && Houses.BedBuildingAt(ob.transform.position) == myHouse) Shared(v, o, Event.House);
            }
            if (s_side.Count > 500) s_side.Clear();
        }

        private static readonly Dictionary<string, int> s_argued = new Dictionary<string, int>();
        private static readonly string[] Spats =
        {
            "Say that again, {0}.", "Nobody asked you, {0}.", "You'd know, {0}. You'd know.", "Sit somewhere else, {0}.", "Oh, it's you, {0}.",
        };

        /// <summary>Rivals in the same Tavern of an evening: one argument a day at most, a third of evenings.</summary>
        private static void Argue(Villager a, Villager b)
        {
            if (!VillagerConfig.RivalArguments.Value) return;
            if (RoleSign.Owning(a.transform.position) is RoleSign t && t.CurrentRole == RoleSign.Role.Tavern) { }
            else return;
            string key = Id(a) + ":" + Id(b);
            int day = Today;
            if (s_argued.TryGetValue(key, out int had) && had == day) return;
            s_argued[key] = day;
            if (Random.value > 0.33f) return;
            Speech.Chat(a, string.Format(Spats[Random.Range(0, Spats.Length)], b.VName));
            Mood.Add(a, "argued", $"argued with {b.VName}", -3f, 0.5f);
            Mood.Add(b, "argued", $"argued with {a.VName}", -3f, 0.5f);
        }

        /// <summary>Once a game day: each bond not touched since yesterday moves a point toward 0.</summary>
        private static void Decay(Villager v)
        {
            int day = Today;
            if (s_decayDay.TryGetValue(v.Zdo.m_uid, out int had) && had == day) return;
            s_decayDay[v.Zdo.m_uid] = day;
            List<Bond> list = Of(v).Select(b => new Bond { Uid = b.Uid, Score = b.Score, Day = b.Day }).ToList();
            bool changed = false;
            foreach (Bond b in list)
                if (b.Day < day - 1 && b.Score != 0f) { b.Score = Mathf.MoveTowards(b.Score, 0f, 1f); changed = true; }
            list.RemoveAll(b => Mathf.Abs(b.Score) < 0.5f && b.Day < day - 1);
            if (changed) Save(v, list);
        }

        // ---------- loss ----------

        /// <summary>A worker fell: their friends grieve, and the saga says so.</summary>
        public static void Fell(Villager v)
        {
            if (!On) return;
            var names = new List<string>();
            foreach (Villager f in Friends(v).ToList())
            {
                if (!IsFriend(f, v)) continue;
                Mood.Add(f, Mood.Grief, $"grieving {v.VName}", -12f, 2f);
                names.Add(f.VName);
            }
            if (names.Count > 0) Saga.Note(v.HomePos, $"{v.VName} fell; {string.Join(" and ", names.Take(2))} lost a friend");
        }

        /// <summary>
        /// Back after falling (a new body, the same lasting id). Their bonds come back a little later (BackTick): the server
        /// makes the new body, and a dedicated one doesn't have the neighbours loaded.
        /// </summary>
        public static void Raised(Villager v, long uid) { if (uid != 0L) v.Zdo.Set(K_Raised, true); }

        /// <summary>Each second on the game that runs them: once everything round them is loaded there, their bonds come back.</summary>
        public static void BackTick(Villager v)
        {
            if (!v.IsRunHere || !v.Zdo.GetBool(K_Raised, false)) return;
            if (On && !Net.AreaLoaded(v.Center, 40f)) return;
            v.Zdo.Set(K_Raised, false);
            Back(v, v.Zdo.GetLong(TombReclaim.K_Uid, 0L));
        }

        /// <summary>Their bonds, from what the others remember of them, and their friends are glad.</summary>
        private static void Back(Villager v, long uid)
        {
            if (!On || uid == 0L) return;
            var list = new List<Bond>();
            foreach (Villager o in Villager.Instances)
            {
                if (o == null || o == v || !o.IsValid) continue;
                Bond b = Of(o).FirstOrDefault(x => x.Uid == uid);
                long oid = o.Zdo.GetLong(TombReclaim.K_Uid, 0L);
                if (b == null || oid == 0L) continue;
                list.Add(new Bond { Uid = oid, Score = b.Score, Day = Today });
                if (b.Score >= Friend) Mood.Add(o, "reunited", $"{v.VName} is back", 6f, 1f);
            }
            if (list.Count > 0) Save(v, list.OrderByDescending(x => Mathf.Abs(x.Score)).Take(Max).ToList());
        }

        /// <summary>Left the settlement for good: their friends miss them.</summary>
        public static void Left(Villager v)
        {
            if (!On) return;
            foreach (Villager f in Friends(v).ToList())
                if (IsFriend(f, v)) Mood.Add(f, Mood.Missed, $"misses {v.VName}", -8f, 2f);
        }

        // ---------- for the panel ----------

        /// <summary>"Friends: Halvard (worked side by side)" style lines, friends then rivals.</summary>
        public static string Describe(Villager v, out int friends, out int rivals)
        {
            friends = rivals = 0;
            var sb = new StringBuilder();
            foreach (Bond b in Of(v).OrderByDescending(x => x.Score))
            {
                if (b.Score > Rival && b.Score < Friend) continue;
                Villager o = Find(b.Uid);
                string name = o != null ? o.VName : "someone away";
                if (b.Score >= Friend) { friends++; sb.Append($"<color={UiKit.HexGreen}>Friends</color> with {name}\n"); }
                else
                {
                    rivals++;
                    string why = o != null ? ClashText(v, o) : "";
                    sb.Append($"<color={UiKit.HexRed}>Rivals</color> with {name}{(why.Length > 0 ? " (" + why + ")" : "")}\n");
                }
            }
            return sb.ToString().TrimEnd('\n');
        }

        internal static void ResetWorld() { s_cache.Clear(); s_today.Clear(); s_firsts.Clear(); s_side.Clear(); s_decayDay.Clear(); s_argued.Clear(); s_todayDay = -1; }
    }
}
