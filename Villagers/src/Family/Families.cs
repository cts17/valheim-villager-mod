using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Marriage and children (Families, off by default). Friends in a settlement may court, ask your blessing, marry at the
    /// Religious site and have children, who grow up and take up work; you can court and marry a villager yourself.
    ///
    /// Everybody's family is in one book (FamilyBook), which the server keeps in an object of its own in the world, changes, and
    /// sends whole to every game when it changes. What happens is decided by FamilyLife, which has no game in it. This class
    /// gathers what that needs from the saved data of villagers and stones, so it works on a dedicated server that has nothing
    /// loaded, and carries out what comes of it: moods, friendships, the saga and messages.
    ///
    /// Other games only read the book and ask the server (Ask). With no answer from a server, or the setting off, nothing here
    /// does anything. What the server can't see from saved data the games that run a settlement leave on it (FamilyHome).
    /// </summary>
    internal static partial class Families
    {
        internal const string BookPrefab = "VLG_FamilyBook";
        private const string ListRpc = "VLG_Family", WantRpc = "VLG_FamilyWant", AskRpc = "VLG_FamilyAsk", BackRpc = "VLG_FamilyBack";
        private static readonly int K_Text = "vlg_families".GetStableHashCode();

        public static bool On => VillagerConfig.Families != null && VillagerConfig.Families.Value;

        /// <summary>The book as this game last had it. Read-only everywhere but on the server.</summary>
        internal static FamilyBook Book { get; private set; } = new FamilyBook();
        /// <summary>This game has the book, and families are on.</summary>
        internal static bool Ready => On && s_have;

        private static bool s_have;      // read, or here from the server
        private static bool s_locked;    // a book from a newer version: left as it is
        private static bool s_changed;   // to be saved and sent
        private static ZDO s_zdo;
        private static float s_at, s_lookAt, s_wantAt;
        private static readonly System.Random s_rng = new System.Random();

        internal static void ResetWorld()
        {
            Book = new FamilyBook();
            s_have = s_locked = s_changed = false;
            s_zdo = null;
            s_at = s_lookAt = s_wantAt = 0f;
            s_zdos.Clear();
            s_stones.Clear();
            s_queue.Clear();
            s_weddingSeen = -1f;
            ResetBodies();
            FamilyHome.ResetWorld();
        }

        internal static void RegisterPrefab()
        {
            GameObject go = Jotunn.Managers.PrefabManager.Instance.CreateEmptyPrefab(BookPrefab, true);
            VillagerPack.StripVisuals(go);
            ZNetView nview = go.GetComponent<ZNetView>();
            if (nview == null) nview = go.AddComponent<ZNetView>();
            nview.m_persistent = true;
            nview.m_distant = false;
            nview.m_type = ZDO.ObjectType.Default;
            Jotunn.Managers.PrefabManager.Instance.AddPrefab(new Jotunn.Entities.CustomPrefab(go, false));
        }

        internal static void Register()
        {
            ZRoutedRpc.instance.Register<string>(ListRpc, RPC_List);
            ZRoutedRpc.instance.Register(WantRpc, RPC_Want);
            ZRoutedRpc.instance.Register<ZPackage>(AskRpc, RPC_Ask);
            ZRoutedRpc.instance.Register<string>(BackRpc, RPC_Back);
        }

        // ---------- time ----------

        /// <summary>The family day: the world's, and the days vlg_family added.</summary>
        internal static int Today => (EnvMan.instance != null ? EnvMan.instance.GetDay() : 0) + Book.Ahead;

        /// <summary>Weddings are held from the end of the working day until people go to bed.</summary>
        internal static bool Evening
        {
            get
            {
                float f = Routine.DayFraction(), from = Mathf.Min(0.75f, Routine.EveningAt);
                return f >= from && f < Mathf.Max(from + 0.08f, Mathf.Min(0.9f, Routine.NightAt));
            }
        }

        /// <summary>It's the hour for this couple's wedding: any hour for one the test command asked for.</summary>
        internal static bool HourFor(FamilyCouple c) => Evening || c.Fails < 0;

        // ---------- the settings ----------

        internal static FamilySettings Settings()
        {
            return new FamilySettings
            {
                Children = VillagerConfig.FamilyChildren.Value,
                Blessing = VillagerConfig.MarriageBlessing.Value,
                AnyPair = VillagerConfig.Couples.Value == VillagerConfig.CouplesMode.Any,
                CourtBond = Mathf.Clamp(VillagerConfig.CourtFriendship.Value, 1, 100),
                CourtChance = Mathf.Clamp(VillagerConfig.CourtChance.Value, 0, 100),
                SweetDays = Mathf.Max(0, VillagerConfig.CourtDays.Value),
                QuarrelChance = Mathf.Clamp(VillagerConfig.QuarrelChance.Value, 0, 100),
                PartDays = Mathf.Max(0, VillagerConfig.PartDays.Value),
                GriefDays = Mathf.Max(1, VillagerConfig.GriefDays.Value),
                CourtNeeds = Mathf.Clamp(VillagerConfig.PlayerCourtPoints.Value, 1, 900),
                CourtDays = Mathf.Max(0, VillagerConfig.PlayerCourtDays.Value),
                GiftPoints = Mathf.Clamp(VillagerConfig.CourtGiftPoints.Value, 0, 900),
                TalkPoints = Mathf.Clamp(VillagerConfig.CourtTalkPoints.Value, 0, 900),
                NearPoints = Mathf.Clamp(VillagerConfig.CourtTimePoints.Value, 0, 900),
                ErrandPoints = Mathf.Clamp(VillagerConfig.CourtErrandPoints.Value, 0, 900),
                RefusalDays = Mathf.Max(1, VillagerConfig.RefusalDays.Value),
                AskAgain = Mathf.Max(1, VillagerConfig.AskAgainDays.Value),
                WeddingTries = Mathf.Max(1, VillagerConfig.WeddingTries.Value),
                ChildAfter = Mathf.Max(0, VillagerConfig.ChildAfterDays.Value),
                ChildChance = Mathf.Clamp(VillagerConfig.ChildChance.Value, 0, 100),
                ChildGap = Mathf.Max(0, VillagerConfig.ChildGapDays.Value),
                PerCouple = Mathf.Clamp(VillagerConfig.ChildrenPerCouple.Value, 0, 20),
                PerHome = Mathf.Clamp(VillagerConfig.ChildrenPerSettlement.Value, 0, 20),
                PerWorld = Mathf.Clamp(VillagerConfig.ChildrenPerWorld.Value, 0, 100),
                ChildDays = ChildDays,
                LevelShare = Mathf.Clamp(VillagerConfig.ChildLevelShare.Value, 0, 100),
                Married = Mathf.Clamp(VillagerConfig.MarriedHappiness.Value, 0f, 30f),
                Apart = -Mathf.Clamp(VillagerConfig.ApartUnhappiness.Value, 0f, 30f),
                Grief = Mathf.Clamp(VillagerConfig.GriefUnhappiness.Value, 0f, 50f),
                Quarrelled = Mathf.Clamp(VillagerConfig.QuarrelUnhappiness.Value, 0f, 30f),
            };
        }

        internal static int ChildDays => Mathf.Clamp(VillagerConfig.ChildDays.Value, 1, 1000);

        // ---------- the server: the book ----------

        internal static void Tick()
        {
            if (ZRoutedRpc.instance == null || ZNet.instance == null || ZDOMan.instance == null || EnvMan.instance == null || Time.time < s_at) return;
            s_at = Time.time + 1f;
            if (!Net.IsServer)
            {
                if (On && !s_have && Net.ServerUid != 0L && Time.time >= s_wantAt)
                {
                    s_wantAt = Time.time + 10f;
                    ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, WantRpc);
                }
                return;
            }
            if (Ownership.AllVillagers == null || !Respawner.Looked) return; // still looking round the world
            if (!On)
            {
                if (s_have) { s_have = false; s_zdo = null; Book = new FamilyBook(); }
                ClearBodies(); // children aren't seen while it's off, or they'd be strangers; the book keeps them
                return;
            }
            if (s_locked || (!s_have && !Load())) return;
            try { ServerLook(); }
            catch (Exception e) { VLog.Once("families", "Couldn't look after the families: " + e); }
            if (s_changed) SaveAndSend();
        }

        private static bool Load()
        {
            List<ZDO> all = ZdoScan.All(BookPrefab).Where(z => z != null && z.IsValid()).ToList();
            FamilyBook best = null;
            foreach (ZDO z in all)
            {
                string text = z.GetString(K_Text, "");
                if (text.Length == 0) continue;
                FamilyBook b = FamilyBook.Read(text);
                if (b == null)
                {
                    s_locked = true;
                    Plugin.Log.LogWarning("The world's families were written by a newer version of Villagers. They're left as they are, and nothing happens to them until the server has that version.");
                    return false;
                }
                if (best != null && b.Day <= best.Day) continue; // there should only be one
                best = b;
                s_zdo = z;
            }
            Book = best ?? new FamilyBook();
            if (Book.Day < 0) Book.Day = Today;
            s_have = true;
            s_changed = true; // the games that asked before hear of it now
            return true;
        }

        private static void SaveAndSend()
        {
            s_changed = false;
            string text = Book.Write();
            bool empty = Book.People.Count == 0;
            if (!(s_zdo != null && s_zdo.IsValid() && s_zdo.GetPrefab() == BookPrefab.GetStableHashCode() && ZDOMan.instance.GetZDO(s_zdo.m_uid) == s_zdo)) s_zdo = null;
            if (s_zdo == null && !empty) // the world gets the object with its first couple
            {
                GameObject prefab = ZNetScene.instance.GetPrefab(BookPrefab);
                if (prefab == null) VLog.Once("familybook", "The family book's prefab is missing; families won't be saved");
                else s_zdo = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity).GetComponent<ZNetView>().GetZDO();
            }
            if (s_zdo != null && s_zdo.GetString(K_Text, "") != text)
            {
                s_zdo.SetOwner(Net.MyUid);
                s_zdo.Set(K_Text, text);
            }
            if (ZNet.instance.GetPeers().Count > 0) ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, ListRpc, text);
        }

        private static void RPC_Want(long sender)
        {
            if (Net.IsServer && Ready) ZRoutedRpc.instance.InvokeRoutedRPC(sender, ListRpc, Book.Write());
        }

        private static void RPC_List(long sender, string text)
        {
            if (Net.IsServer || sender != Net.ServerUid) return;
            FamilyBook b = FamilyBook.Read(text);
            if (b == null) return;
            Book = b;
            s_have = true;
        }

        // ---------- the server: looking round ----------

        private static readonly Dictionary<long, ZDO> s_zdos = new Dictionary<long, ZDO>();       // hired villagers by lasting id
        private static readonly Dictionary<string, ZDO> s_stones = new Dictionary<string, ZDO>(); // settlement stones by home key

        internal static ZDO ZdoOf(long id) =>
            s_zdos.TryGetValue(id, out ZDO z) && z != null && z.IsValid() && z.GetLong(TombReclaim.K_Uid, 0L) == id ? z : null;

        internal static ZDO StoneOf(string home) => home != null && s_stones.TryGetValue(home, out ZDO z) && z != null && z.IsValid() ? z : null;

        internal static string HomeKey(Vector3 at) => FamilyRules.HomeKey(at.x, at.z);

        private static void ServerLook()
        {
            if (s_queue.Count > 0) Answer(); // what players asked for
            WeddingLook();
            if (Time.time < s_lookAt && !s_changed) return;
            s_lookAt = Time.time + 4f;

            FamilyWorld w = Look(false);
            var news = new FamilyNews();
            FamilyLife.Watch(Book, w, Settings(), news);
            CarryOut(news);

            int today = Today;
            if (today < Book.Day - 1) { Book.Day = today; s_changed = true; } // someone turned the world's clock back
            if (today > Book.Day && (Routine.DayFraction() >= 0.27f || today > Book.Day + 1)) NextDay(false);
            GrownUp();
            Bodies();
        }

        /// <summary>One day of family life, whatever number of days went by. forTest: everybody had a meal and somebody was there.</summary>
        private static void NextDay(bool forTest)
        {
            FamilyWorld w = Look(true);
            FamilySettings s = Settings();
            if (forTest)
                foreach (KeyValuePair<string, HomeFact> h in w.Homes)
                {
                    h.Value.Lived = true;
                    foreach (FamilyPerson p in Book.People.Values) if (p.UnderAge) h.Value.Fed.Add(p.Id);
                }
            var news = new FamilyNews();
            // an evening went by and nobody gathered them
            foreach (FamilyCouple c in Book.Couples.ToList())
                if (Book.Wedding != c.A && FamilyLife.WeddingDue(c, w.Day - 1) && Book.Find(c.A) is FamilyPerson p && w.Lived(p.Home))
                    FamilyLife.WeddingPassed(Book, c, w, s, news);
            FamilyLife.Day(Book, w, s, s_rng, news);
            CarryOut(news);
        }

        /// <summary>Villagers, the fallen, stones and the players who are in the book. full: with what a whole day needs.</summary>
        private static FamilyWorld Look(bool full)
        {
            var w = new FamilyWorld
            {
                Day = Today, Clash = (a, b) => Bonds.ClashCount(a.Traits, b.Traits), Match = (a, b) => Bonds.MatchCount(a.Traits, b.Traits),
                NewName = NewName, NewId = NewId, Opposite = Traits.Opposed, AllTraits = Traits.Count, TraitCount = Mathf.Clamp(VillagerConfig.TraitsPerVillager.Value, 0, 5),
            };
            int prefab = VillagerPrefab.PrefabName.GetStableHashCode();
            s_zdos.Clear();
            foreach (ZDO z in Ownership.AllVillagers)
            {
                if (z == null || !z.IsValid() || z.GetPrefab() != prefab || ZDOMan.instance.GetZDO(z.m_uid) != z) continue;
                long id = z.GetLong(TombReclaim.K_Uid, 0L);
                int mode = z.GetInt(Villager.K_Mode, 0);
                if (id == 0L || mode == (int)Villager.Mode.Wild || z.GetLong(Villager.K_Owner, 0L) == 0L || s_zdos.ContainsKey(id)) continue;
                s_zdos[id] = z;
                w.People[id] = Fact(z, id, mode, full);
            }
            foreach (KeyValuePair<ZDO, DeathRecord> f in Respawner.Waiting()) if (f.Value.Uid != 0L && !w.People.ContainsKey(f.Value.Uid)) w.Fallen.Add(f.Value.Uid);
            foreach (FamilyPerson p in Book.People.Values)
            {
                if (!p.Player) continue;
                ZDO me = Players.ZdoOf(p.Id);
                if (me != null) w.People[p.Id] = new FamilyFact { Id = p.Id, Name = p.Name, Male = p.Male, Player = true, Hair = p.Hair, Beard = p.Beard, Skin = p.Skin, HairColor = p.HairColor };
            }
            s_stones.Clear();
            foreach (ZDO z in Respawner.Stones)
            {
                if (z == null || !z.IsValid() || ZDOMan.instance.GetZDO(z.m_uid) != z || z.GetPrefab() != SettlementBanner.PrefabName.GetStableHashCode()) continue;
                string home = HomeKey(z.GetPosition());
                s_stones[home] = z;
                w.Homes[home] = FamilyHome.Read(z, w.Day - Book.Ahead);
            }
            return w;
        }

        private static FamilyFact Fact(ZDO z, long id, int mode, bool full)
        {
            bool home = z.GetBool(Villager.K_HasHome, false);
            var f = new FamilyFact
            {
                Id = id, Name = z.GetString(Villager.K_Name, "Villager"), Male = z.GetInt(Villager.K_Model, 0) == 0, Owner = z.GetLong(Villager.K_Owner, 0L),
                Home = home ? HomeKey(z.GetVec3(Villager.K_Home, Vector3.zero)) : "", Settled = home && mode == (int)Villager.Mode.Work,
                Away = z.GetInt(Expedition.K_State, Expedition.Home) == Expedition.Away, Called = TripOrders.Ordered(z),
            };
            if (!full) return f;
            f.Traits = Traits.Of(z).Select(t => (int)t).ToArray();
            foreach (Bonds.Bond b in Bonds.Read(z.GetString(Bonds.K_Bonds, ""))) f.Bonds[b.Uid] = b.Score;
            f.Mood = Needs.On ? z.GetFloat(Needs.K_Happy, 60f) : -1f;
            f.House = z.GetInt(FamilyHome.K_House, 0);
            f.Hair = z.GetString(Villager.K_Hair, "");
            f.Beard = z.GetString(Villager.K_Beard, "");
            Vector3 skin = z.GetVec3(Villager.K_Skin, Vector3.one), hair = z.GetVec3(Villager.K_HairColor, Vector3.one);
            f.Skin = FamilyRules.Colour(skin.x, skin.y, skin.z);
            f.HairColor = FamilyRules.Colour(hair.x, hair.y, hair.z);
            f.Trade = z.GetInt(Villager.K_Job, 0);
            f.Level = Mathf.Max(1, z.GetInt(Leveling.K_Level, 1));
            return f;
        }

        /// <summary>A name nobody at this settlement has, if there's one left.</summary>
        private static string NewName(bool male, string home)
        {
            var had = new HashSet<string>(s_zdos.Values.Where(z => z.IsValid()).Select(z => z.GetString(Villager.K_Name, "")));
            foreach (FamilyPerson p in Book.People.Values) had.Add(p.Name);
            string name = "";
            for (int i = 0; i < 40; i++) if (!had.Contains(name = Names.Random(male ? 0 : 1))) break;
            return name;
        }

        private static long NewId()
        {
            for (int i = 0; i < 20; i++)
            {
                long id = ((long)UnityEngine.Random.Range(1, int.MaxValue) << 31) ^ UnityEngine.Random.Range(1, int.MaxValue); // as TombReclaim.EnsureUid makes them
                if (id != 0L && Book.Find(id) == null && !s_zdos.ContainsKey(id)) return id;
            }
            return 0L;
        }

        // ---------- the server: what comes of it ----------

        private static void CarryOut(FamilyNews news)
        {
            if (news.Changed) s_changed = true;
            foreach (FamilyNews.Feeling f in news.Feelings)
                if (Needs.On && ZdoOf(f.Who) is ZDO z)
                {
                    if (z.GetOwner() != 0L) ZRoutedRpc.instance.InvokeRoutedRPC(z.GetOwner(), z.m_uid, Mood.Rpc, f.Key, f.Label, f.Value, f.Days);
                    else TellLater(z, f);
                }
            foreach (FamilyNews.Bond b in news.Bonds) { Bond(b.A, b.B, b.Change); Bond(b.B, b.A, b.Change); }
            foreach (FamilyNews.Note n in news.Notes)
            {
                if (n.Saga && VillagerConfig.Saga.Value && StoneOf(n.Home) is ZDO stone && stone.GetOwner() != 0L)
                    ZRoutedRpc.instance.InvokeRoutedRPC(stone.GetOwner(), stone.m_uid, Saga.Rpc, n.Text);
                if (n.Tell) foreach (long player in Concerns(n.About)) Net.Tell(player, n.Text);
            }
        }

        private static readonly int K_Later = "vlg_fam_later".GetStableHashCode(); // on a villager: news that waits for them (FamilyRules.AddLater)

        /// <summary>No game runs them now, as when they're out at sea: it's written on them, and they hear it once they're home.</summary>
        private static void TellLater(ZDO z, FamilyNews.Feeling f)
        {
            if (!ShipVoyage.Mine(z, out bool lend)) return;
            z.Set(K_Later, FamilyRules.AddLater(z.GetString(K_Later, ""), f.Key, f.Label, f.Value, f.Days));
            if (lend) z.SetOwner(0L);
        }

        /// <summary>On the game that runs them, at home: what happened in the family while nobody could tell them.</summary>
        internal static void HearNews(Villager v)
        {
            string later = v.Zdo.GetString(K_Later, "");
            if (later.Length == 0) return;
            v.Zdo.Set(K_Later, "");
            foreach (FamilyNews.Feeling f in FamilyRules.Later(later)) Mood.Add(v, f.Key, f.Label, f.Value, f.Days);
        }

        private static void Bond(long whose, long other, float change)
        {
            if (Bonds.On && ZdoOf(whose) is ZDO z && z.GetOwner() != 0L) ZRoutedRpc.instance.InvokeRoutedRPC(z.GetOwner(), z.m_uid, Bonds.Rpc, other, change);
        }

        /// <summary>The players somebody's news is for: the one they work for, the one their partner works for, and their partner when that's a player.</summary>
        private static HashSet<long> Concerns(long id)
        {
            var set = new HashSet<long>();
            void Add(FamilyPerson p) { if (p != null) set.Add(p.Player ? p.Id : p.Owner); }
            FamilyPerson who = Book.Find(id);
            Add(who);
            if (who != null && who.Young) { Add(Book.Find(who.Mother)); Add(Book.Find(who.Father)); }
            FamilyCouple c = Book.CoupleOf(id);
            if (c != null) Add(Book.Find(c.Other(id)));
            set.Remove(0L);
            return set;
        }

        // ---------- the server: what players ask ----------

        internal enum Do { Court, CallOff, Gift, Talk, Near, Errand, Propose, Bless, NotYet, Counsel, Rename, Trade, Gather, Test, Comfort }

        private struct Asked { public long Sender, Player, Who; public Do What; public string Text; public Vector3 At; }
        private static readonly List<Asked> s_queue = new List<Asked>();

        /// <summary>Your game asks the server for something. who: a villager's or child's lasting id.</summary>
        internal static void Ask(Do what, long who, string text = "", Vector3 at = default)
        {
            if (!Ready || ZRoutedRpc.instance == null) return;
            var pkg = new ZPackage();
            pkg.Write((int)what);
            pkg.Write(who);
            pkg.Write(text ?? "");
            pkg.Write(at);
            ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, AskRpc, pkg);
        }

        private static void RPC_Ask(long sender, ZPackage pkg)
        {
            if (!Net.IsServer || !Ready || pkg == null || s_queue.Count > 200) return;
            try { s_queue.Add(new Asked { Sender = sender, Player = Net.PlayerIdOf(sender), What = (Do)pkg.ReadInt(), Who = pkg.ReadLong(), Text = pkg.ReadString(), At = pkg.ReadVector3() }); }
            catch { return; } // a malformed message
            s_at = 0f; // answered on the next frame
        }

        private static void Answer()
        {
            List<Asked> all = s_queue.ToList();
            s_queue.Clear();
            Look(false); // who's where, for the answers
            foreach (Asked a in all)
            {
                try { One(a); }
                catch (Exception e) { VLog.Once("family-ask", "Couldn't do what a player asked about a family: " + e); }
            }
        }

        private static void One(Asked a)
        {
            FamilySettings s = Settings();
            var news = new FamilyNews();
            int day = Today;
            ZDO z = ZdoOf(a.Who);
            FamilyFact v = z != null ? Fact(z, a.Who, z.GetInt(Villager.K_Mode, 0), true) : null;
            FamilyPerson who = Book.Find(a.Who);
            bool admin = Net.SenderIsAdmin(a.Sender);
            FamilyCouple c = Book.CoupleOf(a.Who);
            bool mine = a.Player != 0L && ((v != null && v.Owner == a.Player) || (who != null && Concerns(a.Who).Contains(a.Player)));
            void Say(string text, bool center = true) { if (text.Length > 0) Net.Tell(a.Player, text, center); }
            switch (a.What)
            {
                case Do.Court:
                    if (!VillagerConfig.PlayerMarriage.Value || !mine || v == null) return;
                    FamilyFact me = PlayerFact(a.Player, a.Text);
                    if (me == null) return;
                    string no = FamilyLife.StartCourting(Book, v, me, day, s, news);
                    if (no.Length > 0) { Say(no); break; }
                    TakeLooks(a.Player, me);
                    Say($"You're courting {v.Name}");
                    break;
                case Do.CallOff:
                    if (FamilyLife.CallOff(Book, a.Who, a.Player, day, s, news)) Say("It's over between you");
                    break;
                case Do.Gift:
                    if (FamilyLife.Kind(Book, a.Who, a.Player, FamilyLife.Kindness.Gift, day, GiftWorth(a.Text), s, news)) Say($"{Book.NameOf(a.Who)} likes it");
                    else ZRoutedRpc.instance.InvokeRoutedRPC(a.Sender, BackRpc, a.Text); // it didn't count: back in your pack
                    break;
                case Do.Talk: FamilyLife.Kind(Book, a.Who, a.Player, FamilyLife.Kindness.Talk, day, 1f, s, news); break;
                case Do.Near: FamilyLife.Kind(Book, a.Who, a.Player, FamilyLife.Kindness.Near, day, 1f, s, news); break;
                case Do.Errand: FamilyLife.Kind(Book, a.Who, a.Player, FamilyLife.Kindness.Errand, day, 1f, s, news); break;
                case Do.Propose:
                    if (v == null || !VillagerConfig.PlayerMarriage.Value) return;
                    FamilyFact now = PlayerFact(a.Player, a.Text);
                    string answer = FamilyLife.Propose(Book, a.Who, a.Player, v.Owner == a.Player, v.Mood, day, s, news);
                    if (answer.Length == 0) { if (now != null) TakeLooks(a.Player, now); Say(Book.CoupleOf(a.Who).Stage == FamilyCouple.Step.Asking ? $"{v.Name} says yes, if {v.Name}'s settlement blesses it" : $"{v.Name} says yes!"); }
                    else Say(answer);
                    break;
                case Do.Bless:
                case Do.NotYet:
                    if (!mine && !admin) return;
                    FamilyLife.Bless(Book, a.Who, a.What == Do.Bless, day, s, news);
                    break;
                case Do.Counsel:
                    if (!mine && !admin) return;
                    if (FamilyLife.Counsel(Book, c, day, news)) Say($"{Book.NameOf(c.A)} and {Book.NameOf(c.B)} listen to you", false);
                    break;
                case Do.Rename:
                    string name = NameRules.Clean(a.Text);
                    if ((!mine && !admin) || who == null || !who.Young || name.Length == 0) return;
                    who.Name = name;
                    news.Changed = true;
                    break;
                case Do.Trade:
                    if ((!mine && !admin) || who == null || !who.Young || !int.TryParse(a.Text, out int job) || !Villager.Offered(job)) return;
                    who.Trade = job;
                    news.Changed = true;
                    break;
                case Do.Gather:
                    // from the game that runs one of the couple, which has the place loaded
                    if (z == null || (z.GetOwner() != a.Sender && !(a.Sender == Net.MyUid && z.GetOwner() == Net.MyUid))) return;
                    StartWedding(c, a.At);
                    break;
                case Do.Comfort:
                    // a Priest's visit, from the game that runs the two of them
                    if (z == null || z.GetOwner() != a.Sender) return;
                    FamilyLife.Comfort(Book, c, news);
                    break;
                case Do.Test:
                    if (!admin) { Plugin.Log.LogWarning($"Villagers: {Net.PeerName(a.Sender)} used vlg_family but isn't an admin"); return; }
                    Say(Test(a.Who, a.Text, a.Player, news), false);
                    break;
            }
            CarryOut(news);
        }

        /// <summary>A player as their own game describes them: "name|model|hair|beard|skin|hair colour".</summary>
        private static FamilyFact PlayerFact(long id, string text)
        {
            string[] f = (text ?? "").Split('|');
            if (id == 0L || f.Length < 6) return null;
            return new FamilyFact { Id = id, Player = true, Name = NameRules.Clean(f[0]), Male = f[1] != "1", Hair = f[2], Beard = f[3], Skin = f[4], HairColor = f[5] };
        }

        private static void TakeLooks(long id, FamilyFact f)
        {
            FamilyPerson p = Book.Find(id);
            if (p == null) return;
            p.Hair = f.Hair; p.Beard = f.Beard; p.Skin = f.Skin; p.HairColor = f.HairColor;
        }

        internal static string Describe(Player p)
        {
            Vector3 s = p.m_skinColor, h = p.m_hairColor;
            return string.Join("|", p.GetPlayerName().Replace("|", " "), p.GetPlayerModel() == 0 ? "0" : "1", p.GetHair(), p.GetBeard(), FamilyRules.Colour(s.x, s.y, s.z), FamilyRules.Colour(h.x, h.y, h.z));
        }

        /// <summary>On your game: a gift that didn't count comes back.</summary>
        private static void RPC_Back(long sender, string prefab)
        {
            Player p = Player.m_localPlayer;
            if (p == null || (sender != Net.ServerUid && !Net.IsServer) || string.IsNullOrEmpty(prefab)) return;
            TraderMarket.Give(p, prefab, 1);
            p.Message(MessageHud.MessageType.Center, "One gift a day");
        }

        // ---------- the server: grown ----------

        private static float s_grownAt;

        /// <summary>A grown child stands up as a worker once their settlement has work for one more, and somebody is near to see it.</summary>
        private static void GrownUp()
        {
            if (Time.time < s_grownAt) return;
            s_grownAt = Time.time + 5f;
            foreach (FamilyPerson p in Book.People.Values.Where(x => x.State == FamilyPerson.Life.Grown).ToList())
            {
                ZDO stone = StoneOf(p.Home);
                if (stone == null || !Players.AnyWithin(stone.GetPosition(), 80f)) continue;
                if (FamilyHome.Read(stone, Today - Book.Ahead).Places <= WorkersAt(p.Home))
                {
                    if (p.Told) continue;
                    p.Told = true;
                    s_changed = true;
                    foreach (long player in Concerns(p.Id)) Net.Tell(player, $"{p.Name} is grown, but the settlement has no work for one more");
                    continue;
                }
                if (!StandUp(p, stone)) continue;
                var news = new FamilyNews();
                FamilyLife.Joined(Book, p, Today, news);
                CarryOut(news);
                s_grownAt = Time.time + 25f;
                return; // one at a time, so the stone's game counts them before the next
            }
        }

        /// <summary>Everyone at work in a settlement, those out on a trip too: they aren't loaded there, but their places are taken.</summary>
        private static int WorkersAt(string home) =>
            s_zdos.Values.Count(z => z.IsValid() && z.GetInt(Villager.K_Mode, 0) == (int)Villager.Mode.Work && z.GetBool(Villager.K_HasHome, false) && HomeKey(z.GetVec3(Villager.K_Home, Vector3.zero)) == home);

        private static bool StandUp(FamilyPerson p, ZDO stone)
        {
            FamilyPerson mum = Book.Find(p.Mother), dad = Book.Find(p.Father);
            ZDO of(FamilyPerson x) => x != null && !x.Player ? ZdoOf(x.Id) : null;
            ZDO a = of(mum), b = of(dad);
            int trade = Mathf.Max(0, p.Trade), level = 1;
            foreach (ZDO parent in new[] { a, b })
                if (parent != null && (parent.GetInt(Villager.K_Job, -1) == trade || level == 1)) level = Mathf.Max(level, parent.GetInt(Leveling.K_Level, 1));
            long owner = p.Owner != 0L ? p.Owner : (a ?? b)?.GetLong(Villager.K_Owner, 0L) ?? 0L;
            if (owner == 0L) return false;
            string ownerName = new[] { a, b }.Where(x => x != null && x.GetLong(Villager.K_Owner, 0L) == owner).Select(x => x.GetString(Villager.K_OwnerName, "")).FirstOrDefault() ?? "";
            if (ownerName.Length == 0) ownerName = s_zdos.Values.Where(x => x.GetLong(Villager.K_Owner, 0L) == owner).Select(x => x.GetString(Villager.K_OwnerName, "")).FirstOrDefault(n => n.Length > 0) ?? "";
            var rec = new DeathRecord
            {
                Name = p.Name, Model = p.Male ? 0 : 1, Hair = p.Hair, Beard = p.Male ? p.Beard : "", Skin = Vec(p.Skin), HairColor = Vec(p.HairColor),
                Job = Leveling.PackLevel(FamilyRules.StartLevel(level, VillagerConfig.ChildLevelShare.Value, Leveling.WorkerSoftCap())),
                HasHome = true, Home = stone.GetPosition(), OwnerId = owner, OwnerName = ownerName, Uid = p.Id, Tier = 0, Jobs = trade + ",-1,-1",
                Extra = Carry.WithString(Carry.WithInt("", Wages.K_HireDay, Wages.Today), Traits.K_Given, p.Traits),
            };
            RemoveBody(p.Id);
            if (!Respawner.StandNew(rec, rec.Home + new Vector3(UnityEngine.Random.Range(-2f, 2f), 0.5f, UnityEngine.Random.Range(-2f, 2f)), out ZDO made)) return false;
            made.Set(FamilyHome.K_Fresh, true); // their first tools and clothes, from the game that runs them
            s_zdos[p.Id] = made;
            return true;
        }

        internal static Vector3 Vec(string colour)
        {
            float[] c = FamilyRules.Colour(colour);
            return new Vector3(c[0], c[1], c[2]);
        }
    }
}
