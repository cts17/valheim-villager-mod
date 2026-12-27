using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Companions you've marked, and forming your party from them at the press of a key.
    ///
    /// Mark a villager once (the wolf's head on their panel, in the settlement's list or in the list of all your villagers)
    /// and the mark stays with them: at work, away, through death and the world being saved. As many can be marked as may
    /// follow you (MaxFollowers).
    ///
    /// FormPartyKey, or "Form my party" on the wheel, brings them all to you from wherever they are, asleep or at work,
    /// in a settlement nobody has loaded too. Only the server knows every villager, so your game asks it, with a landing spot
    /// for each place in the party (your game has the ground there). The server works out who comes (PartyRules.Plan) and
    /// has whoever runs each one move it, pack and all; those nobody has loaded it moves itself. One who can't come stays, and
    /// you're told why. The portal rule holds as for Send home: further off than CatchUpMaxDistance, one who carries
    /// something a portal won't take stays put.
    ///
    /// Pressed again within a few seconds of being told that everyone's with you, the key sends them home (SendHome), to
    /// their settlement and their shifts. At home they keep their job, shifts and bed; while they're away with you their
    /// place there is kept for them (no stranger moves into it).
    /// </summary>
    internal static class Party
    {
        internal const string K_MarkName = "vlg_companion"; // by name, for Carry
        internal static readonly int K_Mark = K_MarkName.GetStableHashCode();

        private const string MarkRpc = "VLG_PartyMark", SetRpc = "VLG_PartySet", AskRpc = "VLG_PartyAsk", JoinRpc = "VLG_PartyJoin", ToldRpc = "VLG_PartyTold";

        /// <summary>The picture of a marked companion, on every button and on the wheel.</summary>
        internal const string Icon = "TrophyWolf|WolfFang|TrophyDeer";

        private const float Beside = 20f;      // a follower this close is with you
        private const float TownMargin = 15f;  // as for a town visit

        public static void Register()
        {
            ZRoutedRpc.instance.Register<long, long, long, bool>(MarkRpc, RPC_Mark);
            ZRoutedRpc.instance.Register<long, long, bool>(SetRpc, RPC_Set);
            ZRoutedRpc.instance.Register<ZPackage>(AskRpc, RPC_Ask);
            ZRoutedRpc.instance.Register<long, long, Vector3>(JoinRpc, RPC_Join);
            ZRoutedRpc.instance.Register<int, string, string>(ToldRpc, RPC_Told);
        }

        internal static void ResetWorld()
        {
            s_fresh.Clear();
            s_homeFrom = s_homeUntil = s_askedAt = 0f;
        }

        private static int Max => Mathf.Max(0, VillagerConfig.MaxFollowers.Value);
        private static string KeyName => VillagerConfig.FormPartyKey.Value.ToString();

        // ---------- the mark ----------

        public static bool Marked(Villager v) => v != null && v.IsValid && v.Zdo.GetInt(K_Mark, 0) == 1;

        /// <summary>You have marked someone, near or far, as far as this game knows.</summary>
        public static bool Any(Player p)
        {
            if (p == null) return false;
            foreach (Villager v in Villager.Instances) if (v && Marked(v) && v.IsMine(p)) return true;
            foreach (Roster.Entry e in Roster.List) if (e.Companion) return true;
            return false;
        }

        /// <summary>Marks or unmarks one near you.</summary>
        public static void Toggle(Villager v)
        {
            Player p = Player.m_localPlayer;
            if (p == null || v == null || !v.IsValid || v.CurrentMode == Villager.Mode.Wild) return;
            if (!v.IsMine(p)) { p.Message(MessageHud.MessageType.Center, $"{v.VName} works for {v.OwnerName}"); return; }
            RequestMark(p, v.Zdo.m_uid, !Marked(v));
        }

        /// <summary>The same for anyone on the list of all your villagers, however far away, the fallen too.</summary>
        public static void Toggle(Roster.Entry e)
        {
            if (e != null) RequestMark(Player.m_localPlayer, e.Id, !e.Companion);
        }

        private static void RequestMark(Player p, ZDOID id, bool on)
        {
            if (p == null || ZRoutedRpc.instance == null || id.IsNone()) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, MarkRpc, p.GetPlayerID(), id.UserID, (long)id.ID, on);
            Roster.AskSoon();
        }

        // marks just given or taken, until the game that runs the villager has sent them back (two quick clicks)
        private struct Fresh { public bool On; public float Until; }
        private static readonly Dictionary<ZDOID, Fresh> s_fresh = new Dictionary<ZDOID, Fresh>();

        /// <summary>Server: whether this villager's record is marked.</summary>
        internal static bool Marked(ZDO z) =>
            s_fresh.TryGetValue(z.m_uid, out Fresh f) && Time.time < f.Until ? f.On : z.GetInt(K_Mark, 0) == 1;

        /// <summary>Server: this player's villagers, wild ones left out.</summary>
        private static List<ZDO> VillagersOf(long playerId)
        {
            int prefab = VillagerPrefab.PrefabName.GetStableHashCode();
            return (Ownership.AllVillagers ?? ZdoScan.All(VillagerPrefab.PrefabName))
                .Where(z => z != null && z.IsValid() && z.GetPrefab() == prefab && z.GetLong(Villager.K_Owner, 0L) == playerId
                    && z.GetInt(Villager.K_Mode, 0) != (int)Villager.Mode.Wild)
                .OrderBy(z => z.m_uid.UserID).ThenBy(z => z.m_uid.ID).ToList();
        }

        /// <summary>Server: how many follow this player now.</summary>
        internal static int Following(long playerId) => VillagersOf(playerId).Count(z => z.GetInt(Villager.K_Mode, 0) == (int)Villager.Mode.Follow);

        /// <summary>Server: this player's fallen who are marked, by their marker's record.</summary>
        private static List<KeyValuePair<ZDO, DeathRecord>> FallenOf(long playerId)
        {
            var list = new List<KeyValuePair<ZDO, DeathRecord>>();
            foreach (KeyValuePair<ZDO, DeathRecord> kv in Respawner.Waiting())
                if (kv.Value.OwnerId == playerId && Marked(kv.Value)) list.Add(kv);
            return list;
        }

        internal static bool Marked(DeathRecord rec) => rec != null && Carry.IntIn(rec.Extra, K_MarkName, 0) == 1;

        private static void RPC_Mark(long sender, long playerId, long user, long uid, bool on)
        {
            if (!Net.IsServer || ZDOMan.instance == null || !Net.SentBy(sender, playerId)) return; // only you mark your own
            var id = new ZDOID(user, (uint)uid);
            ZDO z = ZDOMan.instance.GetZDO(id);
            if (z == null) return;
            DeathRecord rec = Respawner.RecordOf(z); // one of the fallen
            string name;
            if (rec != null)
            {
                if (rec.OwnerId != playerId) return;
                name = rec.Name;
            }
            else
            {
                if (z.GetPrefab() != VillagerPrefab.PrefabName.GetStableHashCode() || z.GetLong(Villager.K_Owner, 0L) != playerId
                    || z.GetInt(Villager.K_Mode, 0) == (int)Villager.Mode.Wild) return;
                name = z.GetString(Villager.K_Name, "Villager");
            }
            if (on)
            {
                List<string> have = VillagersOf(playerId).Where(o => o.m_uid != id && Marked(o)).Select(o => o.GetString(Villager.K_Name, "Villager"))
                    .Concat(FallenOf(playerId).Where(o => o.Key.m_uid != id).Select(o => o.Value.Name)).ToList();
                if (!PartyRules.RoomToMark(have.Count, Max))
                {
                    Net.Tell(playerId, Max == 0 ? "Nobody can follow you on this server"
                        : $"You have {have.Count} companion{(have.Count == 1 ? "" : "s")} already: {PartyRules.Names(have)}. Unmark one first", true);
                    return;
                }
            }
            if (rec != null) Respawner.SetExtra(z, rec, Carry.WithInt(rec.Extra, K_MarkName, on ? 1 : 0));
            else
            {
                s_fresh[id] = new Fresh { On = on, Until = Time.time + 5f };
                if (Net.RunsThere(z)) ZRoutedRpc.instance.InvokeRoutedRPC(z.GetOwner(), SetRpc, user, uid, on);
                else Write(z, on);
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, ToldRpc, on ? (int)Told.MarkedOne : (int)Told.UnmarkedOne, name, "");
        }

        private static void RPC_Set(long sender, long user, long uid, bool on)
        {
            if (sender != Net.ServerUid || ZDOMan.instance == null) return;
            Write(ZDOMan.instance.GetZDO(new ZDOID(user, (uint)uid)), on);
        }

        private static void Write(ZDO z, bool on)
        {
            if (z == null || !z.IsValid()) return;
            if (!z.IsOwner()) z.SetOwner(Net.MyUid); // nobody runs it
            z.Set(K_Mark, on ? 1 : 0);
        }

        // ---------- the key ----------

        private static float s_homeFrom, s_homeUntil; // "again" sends them home between these two
        private static float s_askedAt;
        private const float AgainSeconds = 5f;

        /// <summary>FormPartyKey: forms the party, or sends it home when you've just been told that everyone's here.</summary>
        public static void Key(Player p)
        {
            if (Time.time < s_homeUntil)
            {
                if (Time.time < s_homeFrom) return; // the same press twice over
                s_homeUntil = 0f;
                SendHome.Ask(p, Villager.Instances.Where(v => v && Marked(v) && v.IsMine(p) && v.CurrentMode == Villager.Mode.Follow));
                return;
            }
            Form(p);
        }

        /// <summary>Asks the server to bring your marked companions.</summary>
        public static void Form(Player p)
        {
            if (p == null || p.IsDead() || PlayerDown.IsDown(p) || p.IsTeleporting() || ZRoutedRpc.instance == null || Time.time < s_askedAt + 0.5f) return;
            s_askedAt = Time.time;
            Vector3 pos = p.transform.position, forward = p.transform.forward;
            SettlementBanner town = pos.y < FollowerCatchUp.InteriorHeight ? SettlementBanner.FindCovering(pos) : null;
            int places = Mathf.Clamp(Max, 1, 32);
            var pkg = new ZPackage();
            pkg.Write(p.GetPlayerID());
            pkg.Write(pos);
            pkg.Write(town != null ? town.transform.position : Vector3.zero);
            pkg.Write(town != null ? town.Range + TownMargin : 0f);
            pkg.Write(places);
            for (int i = 0; i < places; i++) pkg.Write(Villager.SpotInFront(pos, forward, i)); // in sight, never through a wall
            ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, AskRpc, pkg);
        }

        // ---------- the server ----------

        private static void RPC_Ask(long sender, ZPackage pkg)
        {
            if (!Net.IsServer || ZDOMan.instance == null || pkg == null) return;
            long playerId;
            Vector3 pos, town;
            float range;
            var spots = new List<Vector3>();
            try
            {
                playerId = pkg.ReadLong();
                pos = pkg.ReadVector3();
                town = pkg.ReadVector3();
                range = pkg.ReadSingle();
                int n = Mathf.Clamp(pkg.ReadInt(), 0, 32);
                for (int i = 0; i < n; i++) spots.Add(pkg.ReadVector3());
            }
            catch { return; } // a malformed message
            if (spots.Count == 0 || !Net.SentBy(sender, playerId)) return; // only you call your own

            List<ZDO> yours = VillagersOf(playerId);
            List<ZDO> marked = yours.Where(z => Marked(z)).ToList();
            List<KeyValuePair<ZDO, DeathRecord>> fallen = FallenOf(playerId);
            if (marked.Count + fallen.Count == 0)
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(sender, ToldRpc, (int)Told.NobodyMarked, "", "");
                return;
            }
            bool Follows(ZDO z) => z.GetInt(Villager.K_Mode, 0) == (int)Villager.Mode.Follow;
            var all = new List<PartyRules.One>();
            foreach (ZDO z in marked) all.Add(Look(z, Follows(z), pos, town, range));
            foreach (KeyValuePair<ZDO, DeathRecord> f in fallen) all.Add(new PartyRules.One { Name = f.Value.Name, Fallen = true });

            int max = Max;
            PartyRules.Fate[] fates = PartyRules.Plan(all, max, yours.Count(z => Follows(z) && !Marked(z)));
            string watch = LeavesNoWatch(marked.Where((z, i) => fates[i] == PartyRules.Fate.Comes).ToList()); // before they leave
            int place = 0;
            for (int i = 0; i < marked.Count; i++)
            {
                if (fates[i] != PartyRules.Fate.Comes) continue;
                Vector3 to = spots[Mathf.Min(place++, spots.Count - 1)];
                ZDOID id = marked[i].m_uid;
                if (Net.RunsThere(marked[i]))
                    ZRoutedRpc.instance.InvokeRoutedRPC(marked[i].GetOwner(), JoinRpc, id.UserID, (long)id.ID, to);
                else Join(id, to);
            }
            var notes = new List<string>();
            for (int i = 0; i < all.Count; i++)
            {
                string why = PartyRules.Why(all[i], fates[i], max);
                if (why.Length > 0) notes.Add(why);
            }
            if (watch.Length > 0) notes.Add(watch);
            Told told = PartyRules.AllHere(fates) ? Told.AllHere : place > 0 ? Told.Came : Told.NobodyCame;
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, ToldRpc, (int)told, PartyRules.Came(all, fates), string.Join("; ", notes));
        }

        private static PartyRules.One Look(ZDO z, bool follows, Vector3 pos, Vector3 town, float range)
        {
            Vector3 at = z.GetPosition();
            float d = Vector3.Distance(at, pos);
            ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(z, Villager.K_Pack));
            // further than a companion left behind is fetched: they'd be skipping a portal
            bool portal = d > VillagerConfig.CatchUpMaxDistance.Value && VillagerConfig.FollowersObeyPortalRules.Value && !Travel.PortalsTakeEverything();
            return new PartyRules.One
            {
                Name = z.GetString(Villager.K_Name, "Villager"),
                Following = follows,
                Near = follows && (d <= Beside || (range > 0f && Vector3.Distance(at, town) <= range)), // about town: with you
                Down = z.GetLong(KnockOut.K_DownAt, 0L) != 0L,
                Away = z.GetInt(Expedition.K_State, Expedition.Home) == Expedition.Away,
                PackOpen = pack != null && VillagerPack.HeldOpen(pack),
                Carrying = portal ? Blocked(z, pack) : null,
            };
        }

        /// <summary>What they carry that a portal won't take (the game's own word for it, put in your language on your game), or null.</summary>
        internal static string Blocked(ZDO z, ZDO pack)
        {
            Villager v = Net.Find<Villager>(z.m_uid);
            Inventory here = v != null ? v.PackToRead : null;
            if (here != null) return Travel.BlockedIn(here);
            byte[] items = pack != null ? pack.GetByteArray(ZDOVars.s_items, null) : null;
            if (items == null || items.Length == 0) return null;
            try
            {
                var inv = new Inventory("Pack", null, GearSlots.Width, GearSlots.Height);
                inv.Load(new ZPackage(items));
                return Travel.BlockedIn(inv);
            }
            catch (System.Exception e)
            {
                VLog.Once("party-pack", "Couldn't look in a far companion's pack: " + e.Message);
                return null;
            }
        }

        private static void RPC_Join(long sender, long user, long id, Vector3 to)
        {
            if (sender == Net.ServerUid) Join(new ZDOID(user, (uint)id), to);
        }

        private static void Join(ZDOID id, Vector3 to)
        {
            Villager v = Net.Find<Villager>(id);
            if (v != null && v.IsValid)
            {
                if (!v.IsRunHere) v.m_nview.ClaimOwnership(); // loaded here, and nobody runs it
                v.JoinPartyHere(to);
            }
            else Villager.JoinPartyUnloaded(ZDOMan.instance?.GetZDO(id), to);
        }

        /// <summary>A word when the last night guard of a settlement that wants one comes along, else "".</summary>
        private static string LeavesNoWatch(List<ZDO> coming)
        {
            if (!Routine.Enabled || NightWatch.Penalty <= 0f) return "";
            bool Watch(ZDO z) => z.GetInt(Villager.K_Night, ShiftRules.None) == ShiftRules.Guard;
            bool Works(ZDO z) => z.GetInt(Villager.K_Mode, 0) == (int)Villager.Mode.Work && z.GetBool(Villager.K_HasHome, false);
            int prefab = VillagerPrefab.PrefabName.GetStableHashCode();
            foreach (ZDO g in coming)
            {
                if (!Works(g) || !Watch(g)) continue;
                Vector3 home = g.GetVec3(Villager.K_Home, Vector3.zero);
                List<ZDO> left = (Ownership.AllVillagers ?? new List<ZDO>()).Where(z => z != null && z.IsValid() && z.GetPrefab() == prefab && Works(z)
                    && Vector3.Distance(z.GetVec3(Villager.K_Home, Vector3.zero), home) < 3f && !coming.Contains(z)).ToList();
                if (left.Count < NightWatch.Enough || left.Any(Watch)) continue;
                ZDO stone = ZdoScan.All(SettlementBanner.PrefabName).FirstOrDefault(s => s != null && s.IsValid() && Vector3.Distance(s.GetPosition(), home) < 3f);
                if (stone == null || !Tiers.JobOpen(Villager.JobType.Guard, stone.GetInt(Tiers.K_Tier, Tiers.Camp))) continue;
                return $"with {g.GetString(Villager.K_Name, "Villager")} along, nobody is on the night watch at home";
            }
            return "";
        }

        // ---------- what you're told ----------

        private enum Told { Came = 0, AllHere = 1, NobodyCame = 2, NobodyMarked = 3, MarkedOne = 4, UnmarkedOne = 5 }

        private static void RPC_Told(long sender, int what, string text, string notes)
        {
            Player p = Player.m_localPlayer;
            if (p == null || sender != Net.ServerUid) return;
            void Say(string s) => p.Message(MessageHud.MessageType.Center, s);
            switch ((Told)what)
            {
                case Told.Came: Say(text); break;
                case Told.AllHere:
                    // in a fight, a key pressed over and over never sends them off
                    if (Villager.Instances.Any(v => v && Marked(v) && v.IsMine(p) && v.CurrentMode == Villager.Mode.Follow && v.InCombat)) { Say("Your companions are with you"); break; }
                    s_homeFrom = Time.time + 0.6f;
                    s_homeUntil = Time.time + AgainSeconds;
                    Say($"Your companions are with you. Press {KeyName} again to send them home");
                    break;
                case Told.NobodyCame: Say("None of your companions can come"); break;
                case Told.NobodyMarked: Say("You have no companions yet. Open a villager's panel and click the wolf's head"); break;
                case Told.MarkedOne:
                    Say($"{text} is your companion now. {KeyName} brings them to you");
                    Hugin.Tip(Hugin.Party);
                    break;
                case Told.UnmarkedOne: Say($"{text} is no longer your companion"); break;
            }
            if (notes.Length > 0) p.Message(MessageHud.MessageType.TopLeft, Localization.instance.Localize(char.ToUpperInvariant(notes[0]) + notes.Substring(1)));
        }

        // ---------- their place at home ----------

        private static bool AwayFromWork(int mode) => mode == (int)Villager.Mode.Follow || mode == (int)Villager.Mode.Wait;

        /// <summary>
        /// Marked companions of this settlement who are off with their leader. The server knows them all; another
        /// game only those near it.
        /// </summary>
        private static IEnumerable<ZDO> AwayFrom(Vector3 home)
        {
            int prefab = VillagerPrefab.PrefabName.GetStableHashCode();
            IEnumerable<ZDO> all = Net.IsServer && Ownership.AllVillagers != null ? Ownership.AllVillagers
                : Villager.Instances.Where(v => v && v.IsValid).Select(v => v.Zdo);
            return all.Where(z => z != null && z.IsValid() && z.GetPrefab() == prefab && z.GetInt(K_Mark, 0) == 1 && AwayFromWork(z.GetInt(Villager.K_Mode, 0))
                && z.GetBool(Villager.K_HasHome, false) && Vector3.Distance(z.GetVec3(Villager.K_Home, Vector3.zero), home) < 3f);
        }

        /// <summary>How many places here are kept for companions who are away.</summary>
        public static int PlacesKept(Vector3 home) => AwayFrom(home).Count();

        /// <summary>This bed here is kept for a companion who is away.</summary>
        public static bool BedKept(Vector3 home, ZDOID bed) => !bed.IsNone() && AwayFrom(home).Any(z => ZdoLinks.Get(z, Houses.K_Bed) == bed);

        /// <summary>Marked companions of this settlement who are in it with you: they count for its next tier.</summary>
        public static IEnumerable<Villager> Visiting(SettlementBanner b)
        {
            if (b == null) return Enumerable.Empty<Villager>();
            Vector3 at = b.transform.position;
            return Villager.Instances.Where(v => v && Marked(v) && AwayFromWork((int)v.CurrentMode) && v.HasHome
                && Vector3.Distance(v.HomePos, at) < 3f && Villager.InTownArea(b, v.transform.position, TownMargin));
        }
    }
}
