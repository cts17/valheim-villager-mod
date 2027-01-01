using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Homes. Every working villager gets a bed of its own in a House (guards prefer the Barracks),
    /// paired with the nearest free chest in the same building. The bed and chest are saved on the villager, so they
    /// stay its own until you move it or the bed is gone. Beds a player has claimed are never given to a villager.
    ///
    /// Whoever runs the villager hands out the bed. If two villagers ever hold the same bed (two games gave it out at
    /// once), the one moved there most recently keeps it, and the other looks for a new one.
    ///
    /// The Tavern is an inn: whoever has no bed elsewhere takes a free one there, and moves out once a House has room (not
    /// when you gave them the bed). A chest there is only theirs when it's set aside for guests (ChestLabels).
    ///
    /// "Move to": press Bed in your villager's panel, then press E on a bed in a House or the Tavern.
    /// </summary>
    internal static class Houses
    {
        public const string K_Bed = "vlg_bed";
        public const string K_Chest = "vlg_hchest";
        private static readonly int K_BedAt = "vlg_bedat".GetStableHashCode(); // when the bed was given (ticks), to settle two villagers holding one bed

        private static readonly int K_BedPlaced = "vlg_bedplaced".GetStableHashCode(); // you gave them this bed: they stay in it

        // ---------- lookups ----------

        public static ZDOID IdOf(Component c)
        {
            ZNetView nv = c ? c.GetComponentInParent<ZNetView>() : null;
            return nv != null && nv.GetZDO() != null ? nv.GetZDO().m_uid : ZDOID.None;
        }

        public static ZDOID BedId(Villager v) => v.IsValid ? ZdoLinks.Get(v.Zdo, K_Bed) : ZDOID.None;
        public static ZDOID ChestId(Villager v) => v.IsValid ? ZdoLinks.Get(v.Zdo, K_Chest) : ZDOID.None;
        public static Bed BedOf(Villager v) => Net.Find<Bed>(BedId(v));
        public static Container ChestOf(Villager v)
        {
            Container c = Net.Find<Container>(ChestId(v));
            return c != null && ChestUtil.IsUsableChest(c) ? c : null;
        }

        public static Villager OwnerOfBed(ZDOID bed)
        {
            if (bed.IsNone()) return null;
            Villager best = null;
            foreach (Villager v in Villager.Instances)
            {
                if (!v || !v.IsValid || BedId(v) != bed) continue;
                if (best == null || Wins(v, best)) best = v;
            }
            return best;
        }

        /// <summary>Whose chest this is, of the villagers loaded here (Kept has the rest).</summary>
        public static Villager OwnerOfChest(ZDOID chest)
        {
            if (chest.IsNone()) return null;
            Villager best = null;
            foreach (Villager v in Villager.Instances)
            {
                if (!v || !v.IsValid || ChestId(v) != chest) continue;
                if (best == null || Wins(v, best)) best = v;
            }
            return best;
        }

        /// <summary>a keeps the bed or chest over b: moved there more recently, or the lower id when given at the same moment.</summary>
        private static bool Wins(Villager a, Villager b)
        {
            long ta = a.Zdo.GetLong(K_BedAt, 0L), tb = b.Zdo.GetLong(K_BedAt, 0L);
            if (ta != tb) return ta > tb;
            ZDOID ia = a.Zdo.m_uid, ib = b.Zdo.m_uid;
            return ia.UserID != ib.UserID ? ia.UserID < ib.UserID : ia.ID < ib.ID;
        }

        private static long Now() => ZNet.instance != null ? ZNet.instance.GetTime().Ticks : System.DateTime.UtcNow.Ticks;

        public static bool IsHomeRole(RoleSign.Role r) => r == RoleSign.Role.House || r == RoleSign.Role.Barracks;

        /// <summary>The House or Barracks sign whose building holds this point, or null.</summary>
        public static RoleSign HomeBuildingAt(Vector3 pos)
        {
            RoleSign s = RoleSign.Owning(pos);
            return s != null && IsHomeRole(s.CurrentRole) ? s : null;
        }

        internal static bool PlayerOwned(Bed b)
        {
            try { return b.GetOwner() != 0L; }
            catch { return false; }
        }

        /// <summary>
        /// The buildings a job works in, whose beds its workers sleep in first (a smith over the forge, a cook
        /// above the tavern). The job's own comes first.
        /// </summary>
        public static RoleSign.Role[] WorkRoles(Villager.JobType j) => JobInfo.Of(j).WorkRoles;

        public static bool WorksIn(Villager.JobType j, RoleSign.Role r) => System.Array.IndexOf(WorkRoles(j), r) >= 0;

        /// <summary>The building a job works in here: of its own kind, else of the next kind it works in. Null when none stands.</summary>
        public static RoleSign WorkSign(Settlement s, Villager.JobType j)
        {
            if (s == null) return null;
            foreach (RoleSign.Role r in WorkRoles(j)) { RoleSign sign = s.SignOf(r); if (sign != null) return sign; }
            return null;
        }

        /// <summary>A work building whose beds its workers may have.</summary>
        public static bool IsWorkBedRole(RoleSign.Role r) =>
            !IsHomeRole(r);

        /// <summary>The building holding a villager bed: a House or Barracks, or a work building.</summary>
        public static RoleSign BedBuildingAt(Vector3 pos)
        {
            RoleSign s = RoleSign.Owning(pos);
            return s != null && (IsHomeRole(s.CurrentRole) || IsWorkBedRole(s.CurrentRole)) ? s : null;
        }

        /// <summary>A bed some villager may sleep in: in a House, Barracks or work building, and not claimed by a player.</summary>
        public static bool IsVillagerBed(Bed b) => b != null && BedBuildingAt(b.transform.position) != null && !PlayerOwned(b);

        /// <summary>A bed this villager may sleep in: in a House, the Barracks or the Tavern, or in the building of its own job.</summary>
        public static bool IsBedFor(Villager v, Bed b)
        {
            if (b == null || PlayerOwned(b)) return false;
            RoleSign s = BedBuildingAt(b.transform.position);
            if (s == null) return false;
            if (IsHomeRole(s.CurrentRole) || s.CurrentRole == RoleSign.Role.Tavern) return true;
            return v != null && WorksIn(v.MainJob, s.CurrentRole);
        }

        private static bool InWorkBuilding(Villager v, Bed b)
        {
            RoleSign s = b != null ? BedBuildingAt(b.transform.position) : null;
            return s != null && WorksIn(v.MainJob, s.CurrentRole);
        }

        // ---------- keeping each villager housed (runs on whoever runs the villager) ----------

        /// <summary>Checks the villager's bed and chest, and finds new ones when they're gone. Every 10 s or so.</summary>
        public static void Tick(Villager v)
        {
            if (!v.IsRunHere || v.CurrentMode != Villager.Mode.Work || !VillagerConfig.Houses.Value) return;

            ZDOID bedId = BedId(v);
            Bed bed = BedOf(v);
            if (!bedId.IsNone())
            {
                // Only judge a bed that is loaded. An unloaded one may simply be out of range;
                // gone from the world while the villager is at its settlement means it was broken.
                if (bed != null)
                {
                    // another villager has it, or a player claimed it: at once
                    Villager holder = OwnerOfBed(bedId);
                    bool lost = PlayerOwned(bed) || (holder != null && holder != v);
                    // no sign or roof for it: they may only be loading in, so it takes two looks in a row with all of it here
                    if (!lost) lost = StillLost(v, !IsBedFor(v, bed), bed.transform.position);
                    if (lost)
                    {
                        ClearHome(v);
                        bed = null;
                        bedId = ZDOID.None;
                    }
                }
                else if (ZDOMan.instance != null)
                {
                    bool gone = Vector3.Distance(v.transform.position, v.Center) < v.Radius && ZDOMan.instance.GetZDO(bedId) == null;
                    if (StillLost(v, gone, ZdoLinks.PlaceOf(v.Zdo, K_Bed, out Vector3 at) ? at : v.Center))
                    {
                        ClearHome(v);
                        bedId = ZDOID.None;
                    }
                }
            }

            if (bedId.IsNone())
            {
                Bed free = FindFreeBed(v);
                if (free != null) SetHome(v, free);
                return;
            }

            // a free bed in the building where it works comes first, even for a villager already housed, but not over the bed
            // you gave them.
            if (bed != null && !v.Zdo.GetBool(K_BedPlaced, false) && !InWorkBuilding(v, bed))
            {
                Bed better = FindFreeBed(v, true);
                if (better != null)
                {
                    SetHome(v, better);
                    return;
                }
            }

            // a guest at the Tavern moves out once a House or their own workplace has a bed, unless you put them there
            RoleSign sleepsIn = bed != null ? BedBuildingAt(bed.transform.position) : null;
            if (sleepsIn != null && sleepsIn.CurrentRole == RoleSign.Role.Tavern && !WorksInTavern(v) && !v.Zdo.GetBool(K_BedPlaced, false))
            {
                Bed better = FindFreeBed(v, false, true);
                if (better != null)
                {
                    SetHome(v, better);
                    return;
                }
            }

            // a Tavern chest no longer set aside for guests goes back to the settlement
            if (sleepsIn != null && sleepsIn.CurrentRole == RoleSign.Role.Tavern && Net.Find<Container>(ChestId(v)) is Container had && !ChestLabels.IsGuest(had))
                ZdoLinks.Clear(v.Zdo, K_Chest);

            // a new chest only when it has none or its own is gone, never because someone is just looking in it
            ZDOID chestId = ChestId(v);
            Villager with = OwnerOfChest(chestId);
            if (with != null && with != v) // given to two, in a world from before 1.6
            {
                ZdoLinks.Clear(v.Zdo, K_Chest);
                chestId = ZDOID.None;
            }
            if (bed != null && (chestId.IsNone() || (Net.Find<Container>(chestId) == null && Net.AreaLoaded(bed.transform.position, RoleSign.MaxSpread))))
                PairChest(v, bed);
        }

        /// <summary>The bed can't be used: true the second time in a row it's seen with the whole building's reach loaded.</summary>
        private static bool StillLost(Villager v, bool lost, Vector3 bedAt)
        {
            if (!lost) { v.m_bedLost = 0; return false; }
            if (!Net.AreaLoaded(bedAt, RoleSign.MaxSpread)) return false; // the sign can be this far off
            return ++v.m_bedLost >= 2;
        }

        private static bool WorksInTavern(Villager v) => WorksIn(v.MainJob, RoleSign.Role.Tavern);

        /// <summary>The bed they'd rather have (BedRules). workOnly: only where they work; movingOut: for a guest leaving the Tavern.</summary>
        public static Bed FindFreeBed(Villager v, bool workOnly = false, bool movingOut = false)
        {
            if (!Kept.Ready) return null; // who has which bed isn't known yet
            Settlement s = Settlement.For(v.Center, v.Radius);
            bool guard = v.MainJob == Villager.JobType.Guard;
            // one plain pass, each bed's building looked up once.
            // By BedRules' order, then the nearest.
            Bed best = null;
            int bestRank = int.MaxValue;
            float bestD = float.MaxValue;
            HashSet<RoleSign> rivals = Bonds.RivalHouses(v); // a House a rival sleeps in counts as 40 m further
            foreach (Bed b in s.PiecesWith<Bed>())
            {
                if (b == null || PlayerOwned(b)) continue;
                RoleSign home = BedBuildingAt(b.transform.position);
                if (home == null) continue;
                bool inWork = WorksIn(v.MainJob, home.CurrentRole);
                if (workOnly && !inWork) continue;
                bool tavern = home.CurrentRole == RoleSign.Role.Tavern;
                int rank = BedRules.Rank(inWork, IsHomeRole(home.CurrentRole), home.CurrentRole == RoleSign.Role.Barracks, guard, tavern);
                if (rank == BedRules.None || rank > bestRank) continue;
                if (movingOut && !BedRules.MovesOut(rank)) continue;
                float d = Vector3.Distance(b.transform.position, v.transform.position) + (rivals.Contains(home) ? 40f : 0f);
                if (rank == bestRank && d >= bestD) continue;
                if (Kept.BedOf(IdOf(b)) != null) continue; // someone who's away has it
                Villager holder = OwnerOfBed(IdOf(b)); // the dearest check last
                if (holder != null)
                {
                    if (workOnly || holder == v) continue;
                    // the guest finds the bed given away on their next look, and looks for another
                    rank = BedRules.RankTaken(WorksInTavern(v), WorksInTavern(holder), holder.Zdo.GetBool(K_BedPlaced, false), tavern);
                    if (rank == BedRules.None || rank > bestRank || (rank == bestRank && d >= bestD)) continue;
                }
                best = b; bestRank = rank; bestD = d;
            }
            return best;
        }

        /// <summary>Gives them this bed. placed: you chose it, so they stay even when it's in the Tavern.</summary>
        public static void SetHome(Villager v, Bed bed, bool placed = false)
        {
            if (!v.IsRunHere) return;
            ZdoLinks.Set(v.Zdo, K_Bed, IdOf(bed));
            ZdoLinks.Clear(v.Zdo, K_Chest);
            v.Zdo.Set(K_BedAt, Now());
            v.Zdo.Set(K_BedPlaced, placed);
            v.m_bedLost = 0;
            PairChest(v, bed);
        }

        /// <summary>A bed at the inn kept for a stranger who offers to join (Petition). Its chest is found once they live here.</summary>
        internal static void Keep(Villager v, Bed bed)
        {
            if (!v.IsRunHere) return;
            ZdoLinks.Set(v.Zdo, K_Bed, IdOf(bed));
            ZdoLinks.Clear(v.Zdo, K_Chest);
            v.Zdo.Set(K_BedAt, Now());
            v.Zdo.Set(K_BedPlaced, false);
            v.m_bedLost = 0;
        }

        public static void ClearHome(Villager v)
        {
            if (!v.IsRunHere) return;
            ZdoLinks.Clear(v.Zdo, K_Bed);
            ZdoLinks.Clear(v.Zdo, K_Chest);
            v.m_bedLost = 0;
        }

        /// <summary>The nearest chest in the bed's building that no other villager has.</summary>
        private static void PairChest(Villager v, Bed bed)
        {
            if (!Kept.Ready) return; // on a later look
            RoleSign home = BedBuildingAt(bed.transform.position);
            if (home == null) return;
            // a work building's chests are the work's, but the Tavern can set some aside for whoever sleeps there
            bool inn = home.CurrentRole == RoleSign.Role.Tavern;
            if (!inn && !IsHomeRole(home.CurrentRole)) return;
            Settlement s = Settlement.For(v.Center, v.Radius);
            Container chest = s.AllChests
                .Where(c => c != null && ChestUtil.IsUsableChest(c) && !ChestLabels.IsDropOff(c) && (!inn || ChestLabels.IsGuest(c)) && RoleSign.Owning(c.transform.position) == home)
                .Where(c => { ZDOID id = IdOf(c); Villager o = OwnerOfChest(id); return (o == null || o == v) && Kept.ChestOf(id) == null; })
                .OrderBy(c => Vector3.Distance(c.transform.position, bed.transform.position))
                .FirstOrDefault();
            if (chest == null) return;
            ZdoLinks.Set(v.Zdo, K_Chest, IdOf(chest));
        }

        public static string Describe(RoleSign home)
        {
            if (home == null) return "a house";
            string role = home.CurrentRole == RoleSign.Role.Barracks ? "the Barracks" : home.CurrentRole == RoleSign.Role.House ? "a House"
                : "the " + home.KindName; // a work building
            return home.BuildingName.Length > 0 ? $"{role} \"{home.BuildingName}\"" : role;
        }

        /// <summary>The name of whoever has this bed, here or away. Null when it's free.</summary>
        internal static string SleeperOf(ZDOID bed)
        {
            Villager v = OwnerOfBed(bed);
            return v != null ? v.VName : Kept.BedOf(bed);
        }

        /// <summary>The names of the villagers whose beds are in this building (players' beds left out).</summary>
        public static List<string> ResidentNames(RoleSign sign)
        {
            var names = new List<string>();
            if (sign == null) return names;
            foreach (Piece p in sign.PiecesInside())
            {
                if (!p) continue;
                Bed b = p.GetComponent<Bed>();
                if (b == null || RoleSign.Owning(b.transform.position) != sign || PlayerOwned(b)) continue;
                string who = SleeperOf(IdOf(b));
                if (who != null) names.Add(who);
            }
            return names;
        }

        /// <summary>For a House or Barracks sign: who lives there and how many beds are free.</summary>
        public static string Residents(RoleSign sign)
        {
            List<Piece> list = sign.PiecesInside(); // the whole connected building
            var names = new List<string>();
            int free = 0, players = 0;
            foreach (Piece p in list)
            {
                if (!p) continue;
                Bed b = p.GetComponent<Bed>();
                if (b == null || RoleSign.Owning(b.transform.position) != sign) continue;
                if (PlayerOwned(b)) { players++; continue; }
                string who = SleeperOf(IdOf(b));
                if (who != null) names.Add(who); else free++;
            }
            string live = names.Count > 0 ? "Residents: " + string.Join(", ", names) : "Nobody yet";
            string beds = free == 1 ? "1 free bed" : $"{free} free beds";
            string pl = players > 0 ? $", {players} player{(players == 1 ? "'s bed" : "s' beds")}" : "";
            return $"{live}\n{beds}{pl}";
        }

        // ---------- the villager's own chest ----------

        private static bool IsArmor(ItemDrop.ItemData it)
        {
            var t = it.m_shared.m_itemType;
            return t == ItemDrop.ItemData.ItemType.Helmet || t == ItemDrop.ItemData.ItemType.Chest || t == ItemDrop.ItemData.ItemType.Legs
                || t == ItemDrop.ItemData.ItemType.Shoulder || t == ItemDrop.ItemData.ItemType.Shield;
        }

        /// <summary>
        /// At bedtime, by its bed: spare armor and shields (not worn) go into its chest, food beyond what it carries goes in too,
        /// and it tops its food back up from the chest. Its worn gear, tools and weapons stay in the pack.
        /// </summary>
        public static void TidyAtHome(Villager v)
        {
            Container chest = ChestOf(v);
            if (chest == null || !v.PackReady || Vector3.Distance(chest.transform.position, v.transform.position) > 6f) return;
            Inventory pack = v.Pack;
            int keep = VillagerConfig.FoodCarried.Value;

            int stored = ChestUtil.Deposit(chest, pack, it => !it.m_equipped && IsArmor(it));

            int food = pack.GetAllItems().Where(ItemUtil.IsFood).Sum(it => it.m_stack);
            if (food > keep && ChestUtil.Claim(chest)) // only into a chest this PC may change
            {
                int extra = food - keep;
                // The food it has least of goes first, so it keeps its best few kinds.
                foreach (ItemDrop.ItemData it in pack.GetAllItems().Where(ItemUtil.IsFood).OrderBy(i => i.m_shared.m_food).ToList())
                {
                    if (extra <= 0) break;
                    int n = Mathf.Min(extra, it.m_stack);
                    ItemDrop.ItemData copy = it.Clone();
                    copy.m_stack = n;
                    if (!chest.GetInventory().CanAddItem(copy) || !chest.GetInventory().AddItem(copy)) continue;
                    pack.RemoveItem(it, n);
                    extra -= n;
                    stored += n;
                }
            }
            else if (food < keep && !v.m_food.TableOnly) // they eat at the table, not from what they carry
            {
                ChestUtil.Take(chest, pack, ItemUtil.IsFood, keep - food);
            }
        }

        // ---------- Move to ----------

        private static Villager s_moving;
        private static float s_movingUntil;

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_moving = null;
            s_movingUntil = 0f;
        }

        public static Villager Moving => s_moving != null && Time.time < s_movingUntil ? s_moving : null;
        public static void ClearMoving() => s_moving = null;

        /// <summary>The move key on your villager: the next E on a bed in a House or the Tavern gives it that bed.</summary>
        public static void StartMove(Player p, Villager v)
        {
            if (!v.IsMine(p) || v.CurrentMode == Villager.Mode.Wild) return;
            s_moving = v;
            s_movingUntil = Time.time + 30f;
            p.Message(MessageHud.MessageType.Center, v.Holds(Villager.JobType.Trader)
                ? "Press E on a chair or bed" : "Press E on a bed");
        }

        /// <summary>Called from the bed's Interact. True when the press was used for Move to.</summary>
        public static bool TryMoveHere(Bed bed, Humanoid who)
        {
            Villager v = Moving;
            if (v == null || !(who is Player p) || p != Player.m_localPlayer) return false;
            s_moving = null;
            if (!v || !v.IsValid) return true;
            if (!PlayerOwned(bed) && !IsBedFor(v, bed))
            {
                p.Message(MessageHud.MessageType.Center, BedBuildingAt(bed.transform.position) == null
                    ? "Not in a House or Tavern"
                    : "For that building's workers");
                return true;
            }
            if (PlayerOwned(bed))
            {
                p.Message(MessageHud.MessageType.Center, "A player's bed");
                return true;
            }
            ZDOID id = IdOf(bed);
            v.RequestBed(id);
            Villager old = OwnerOfBed(id);
            string note = old != null && old != v ? $" ({old.VName} moves)" : "";
            p.Message(MessageHud.MessageType.Center, $"Bed set{note}");
            return true;
        }
    }

    /// <summary>The trader's seat. K on your trader, then E on a chair in the Market or the Dock.</summary>
    internal static class Seats
    {
        public static Chair SeatOf(Villager v)
        {
            if (!v.IsValid) return null;
            return Net.Find<Chair>(ZdoLinks.Get(v.Zdo, Villager.K_Seat));
        }

        /// <summary>In a building a trader keeps shop in: the Market or the Dock.</summary>
        public static bool InShop(Component c)
        {
            RoleSign s = RoleSign.Owning(c.transform.position);
            return s != null && Houses.WorksIn(Villager.JobType.Trader, s.CurrentRole);
        }

        public static Villager OwnerOf(Chair c)
        {
            ZDOID id = Houses.IdOf(c);
            if (id.IsNone()) return null;
            return Villager.Instances.FirstOrDefault(v => v && v.IsValid && v.Holds(Villager.JobType.Trader) && ZdoLinks.Get(v.Zdo, Villager.K_Seat) == id);
        }

        /// <summary>From the chair's Interact. True when the press set a seat.</summary>
        public static bool TrySeatHere(Chair chair, Humanoid who)
        {
            Villager v = Houses.Moving;
            if (v == null || !(who is Player p) || p != Player.m_localPlayer) return false;
            Houses.ClearMoving();
            if (!v || !v.IsValid) return true;
            if (!v.Holds(Villager.JobType.Trader))
            {
                p.Message(MessageHud.MessageType.Center, "Traders only");
                return true;
            }
            if (!InShop(chair))
            {
                p.Message(MessageHud.MessageType.Center, "Not in a Market or Dock");
                return true;
            }
            v.RequestSeat(Houses.IdOf(chair));
            p.Message(MessageHud.MessageType.Center, "Seat set");
            return true;
        }
    }

    [HarmonyPatch(typeof(Chair), nameof(Chair.Interact))]
    internal static class Chair_Interact_Patch
    {
        private static bool Prefix(Chair __instance, Humanoid __0, bool __1, ref bool __result)
        {
            if (__1 || Houses.Moving == null) return true;
            if (!Seats.TrySeatHere(__instance, __0)) return true;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Chair), nameof(Chair.GetHoverText))]
    internal static class Chair_GetHoverText_Patch
    {
        private static void Postfix(Chair __instance, ref string __result)
        {
            Villager o = Seats.OwnerOf(__instance);
            if (o != null) __result += $"\n<color=#bbbbbb>{o.VName}'s trading seat</color>";
            Villager moving = Houses.Moving;
            if (moving != null && moving.Holds(Villager.JobType.Trader) && Seats.InShop(__instance))
                __result += $"\n[<color=yellow><b>{Localization.instance.Localize("$KEY_Use")}</b></color>] {moving.VName}'s seat";
        }
    }

    [HarmonyPatch(typeof(Bed), nameof(Bed.Interact))]
    internal static class Bed_Interact_Patch
    {
        // Arguments by position, so a renamed parameter in a game update can't break the patch.
        private static bool Prefix(Bed __instance, Humanoid __0, bool __1, ref bool __result)
        {
            if (__1 || Houses.Moving == null) return true;
            if (!Houses.TryMoveHere(__instance, __0)) return true;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Bed), nameof(Bed.GetHoverText))]
    internal static class Bed_GetHoverText_Patch
    {
        private static void Postfix(Bed __instance, ref string __result)
        {
            if (!VillagerConfig.Houses.Value || Houses.BedBuildingAt(__instance.transform.position) == null) return;
            string o = Houses.SleeperOf(Houses.IdOf(__instance));
            string line = o != null ? $"\n<color=#bbbbbb>{o}'s bed</color>" : "\n<color=#bbbbbb>Free bed</color>";
            Villager moving = Houses.Moving;
            if (moving != null) line += $"\n[<color=yellow><b>{Localization.instance.Localize("$KEY_Use")}</b></color>] {moving.VName}'s bed";
            __result += line;
        }
    }

    [HarmonyPatch(typeof(Container), nameof(Container.GetHoverText))]
    internal static class Container_GetHoverText_Patch
    {
        private static void Postfix(Container __instance, ref string __result)
        {
            if (!VillagerConfig.Houses.Value) return;
            ZDOID id = Houses.IdOf(__instance);
            Villager o = Houses.OwnerOfChest(id);
            string who = o != null ? o.VName : Kept.ChestOf(id);
            if (who != null) __result += $"\n<color=#bbbbbb>{who}'s chest</color>";
        }
    }
}
