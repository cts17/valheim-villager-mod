using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Villagers
{
    // 0.106.0: part of Villager, split out of Villager.cs unchanged: interaction and hover text.
    public partial class Villager
    {
        // ---------- interaction ----------

        public static Villager FromHover(Player p)
        {
            GameObject h = p.GetHoverObject();
            return h ? h.GetComponentInParent<Villager>() : null;
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid) return false;
            Player p = user as Player;
            if (p == null) return false;

            // Phase 6: anyone can help a knocked-out villager up; finishing a patrol route.
            if (IsDown && CurrentMode != Mode.Wild)
            {
                PlayerHelpUp.Begin(p, this); // 0.126.0: 3 s, unhit
                return true;
            }
            if (Patrol.IsEditing(this) && IsMine(p))
            {
                Patrol.Finish(p);
                return true;
            }

            if (CurrentMode == Mode.Wild && Petition.Asking(this)) // 0.100.3: asking to join
            {
                Petition.Answer(this, p, !alt);
                return true;
            }
            if (CurrentMode == Mode.Wild)
            {
                if (!alt) TryHireWithCoins(p);
                else Errands.TakeOn(this, p); // 0.24.0
                return true;
            }
            // Traders and repairers serve anyone else who walks up. 0.114.0: their owner gets their panel instead, which has
            // the shop and repair buttons. 0.118.0: a trader opens the shop for their owner too (the shop has a button
            // for their panel).
            bool mine = IsMine(p);
            if (!alt && CurrentMode == Mode.Work && Job == JobType.Trader)
            {
                if (mine && !TraderShop.OpenNow(this, null)) return OpenOwnPanel(p); // 0.126.0: shop shut (night, away): their panel
                TraderShop.Open(this, p);
                return true;
            }
            if (!alt && !mine && CurrentMode == Mode.Work && Job == JobType.Steward) // 0.83.0: the steward repairs now
            {
                RepairFor(p);
                return true;
            }
            if (!alt && !mine && CurrentMode == Mode.Work && Job == JobType.Priest) // 0.119.0: a blessing, once a day
            {
                Faith.Bless(p, this);
                return true;
            }
            if (!mine)
            {
                p.Message(MessageHud.MessageType.Center, $"{VName} works for {OwnerName}");
                return true;
            }
            if (alt)
            {
                RequestParty(p); // 0.114.0: Shift+E brings them into your party or lets them go
                return true;
            }
            // 0.114.0: E opens their panel: the pack, with their gear on one side and their settings on the other
            // (VillagerSide). With no pack to open yet, the big villager panel instead.
            return OpenOwnPanel(p);
        }

        /// <summary>Their own panel, for their owner: the pack with the sides, or the big villager panel with no pack yet.</summary>
        internal bool OpenOwnPanel(Player p)
        {
            if (p == null || !IsMine(p)) return false;
            if (!PackLoaded && VillagerPanel.Open(this)) return true;
            return OpenPack(p);
        }

        /// <summary>The steward mends what you carry (E from anyone else, the panel's button for their owner).</summary>
        internal void RepairFor(Player p)
        {
            int fixedCount = RepairUtil.RepairInventory(p.GetInventory(), Center, Radius);
            p.Message(MessageHud.MessageType.Center, fixedCount > 0
                ? $"{VName} repaired {fixedCount} item{(fixedCount == 1 ? "" : "s")}"
                : $"{VName} found nothing they can repair here");
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            Player p = user as Player;
            if (p == null || item == null || !IsValid) return false;
            if (CurrentMode == Mode.Wild && Petition.Asking(this)) return false; // 0.100.3
            if (CurrentMode == Mode.Wild && Errands.TryGive(this, p, item)) return true; // 0.24.0: their errand
            if (CurrentMode == Mode.Wild && ItemUtil.IsFood(item))
            {
                if (HiringConfig.Current.HireWithFood) TryHireWithFood(p, item);
                else p.Message(MessageHud.MessageType.Center, $"{VName} wants coins, not food");
                return true;
            }
            if (CurrentMode == Mode.Work && Job == JobType.Trader)
            {
                TraderMarket.UseItemOn(this, p, item);
                return true;
            }
            return false;
        }

        private bool CanLeadMore(Player p)
        {
            int following = Instances.Count(v => v != this && v.IsValid && v.OwnerId == p.GetPlayerID() && v.CurrentMode == Mode.Follow);
            return following < VillagerConfig.MaxFollowers.Value;
        }

        private void TryHireWithCoins(Player p)
        {
            int cost = Errands.Cost(this, p); // 0.24.0: by biome, less once their errand is done
            if (!CanLeadMore(p))
            {
                p.Message(MessageHud.MessageType.Center, $"You already lead {VillagerConfig.MaxFollowers.Value} villagers. Settle one at a settlement stone first.");
                return;
            }
            Inventory inv = p.GetInventory();
            if (inv.CountItems("$item_coins") < cost)
            {
                p.Message(MessageHud.MessageType.Center, HiringConfig.Current.HireWithFood
                    ? $"{VName} wants {cost} coins, or {VillagerConfig.HireFoodAmount.Value} of one food."
                    : $"{VName} wants {cost} coins.");
                return;
            }
            inv.RemoveItem("$item_coins", cost);
            Hire(p);
            m_nview.InvokeRPC(Wages.HiredRpc, cost, "coins"); // 0.33.0
        }

        private void TryHireWithFood(Player p, ItemDrop.ItemData food)
        {
            int need = VillagerConfig.HireFoodAmount.Value;
            if (!CanLeadMore(p))
            {
                p.Message(MessageHud.MessageType.Center, $"You already lead {VillagerConfig.MaxFollowers.Value} villagers. Settle one at a settlement stone first.");
                return;
            }
            Inventory inv = p.GetInventory();
            string name = food.m_shared.m_name;
            if (inv.CountItems(name) < need)
            {
                p.Message(MessageHud.MessageType.Center, $"{VName} wants {need} of that food.");
                return;
            }
            inv.RemoveItem(name, need);
            Hire(p);
            m_nview.InvokeRPC(Wages.HiredRpc, need, ItemUtil.PrefabName(food)); // 0.33.0
        }

        private void Hire(Player p)
        {
            m_nview.InvokeRPC("VLG_Hire", p.GetPlayerID(), p.GetPlayerName());
            p.Message(MessageHud.MessageType.Center, $"{VName} joins you");
        }

        private void RPC_Hire(long sender, long playerId, string playerName)
        {
            if (!m_nview.IsOwner() || CurrentMode != Mode.Wild) return;
            Zdo.Set(K_Owner, playerId);
            Zdo.Set(K_OwnerName, playerName);
            Zdo.Set(K_Mode, (int)Mode.Follow);
            ApplyModeToAI();
        }

        /// <summary>
        /// 0.114.0: Shift+E on your villager. Not in your party: they join it and follow you (up to MaxFollowers). In it:
        /// they leave it, and work if they stand inside a settlement stone's area, or wait where they are.
        /// </summary>
        internal void RequestParty(Player p)
        {
            if (!IsMine(p) || CurrentMode == Mode.Wild) return;
            if (CurrentMode == Mode.Follow)
            {
                bool work = SettlementBanner.FindCovering(transform.position) != null
                    || (HasHome && SettlementBanner.FindAtHome(HomePos) != null && Vector3.Distance(HomePos, transform.position) <= Radius + 5f);
                RequestMode(p, work ? Mode.Work : Mode.Wait, true);
                p.Message(MessageHud.MessageType.Center, work ? $"{VName} leaves your party and works at the settlement" : $"{VName} leaves your party and waits here");
                return;
            }
            if (!CanLeadMore(p))
            {
                p.Message(MessageHud.MessageType.Center, $"You already lead {VillagerConfig.MaxFollowers.Value} villagers. Shift+E on one of them lets them go.");
                return;
            }
            RequestMode(p, Mode.Follow, true);
            p.Message(MessageHud.MessageType.Center, $"{VName} joins your party");
        }

        private void RPC_SetExtraJob(long sender, int slot, int job)
        {
            if (!m_nview.IsOwner()) return;
            Zdo.Set(slot == 3 ? K_Job3 : K_Job2, job);
            m_scheduler.Reset();
            m_job = null;
        }

        /// <summary>
        /// 0.69.0: a stranger moving into a settlement (on the game that made them, after their first-time setup):
        /// belongs to the owner, works at the settlement stone at 'home', with this job. Nothing to pay.
        /// </summary>
        internal void JoinAsNewcomer(long owner, string ownerName, Vector3 home, JobType job)
        {
            if (!IsValid || !m_nview.IsOwner()) return;
            RPC_Hire(0L, owner, ownerName);
            Wages.Hired(Zdo, 0, "a free bed");
            Zdo.Set(K_Job, (int)job);
            RPC_SetMode(0L, (int)Mode.Work, home);
        }

        internal bool SetUp => IsValid && Zdo.GetBool(K_Init, false);

        private void RPC_SetMode(long sender, int mode, Vector3 home)
        {
            if (!m_nview.IsOwner()) return;
            Pointing.Forget(this); // 0.52.0: a new mode ends a pointing order
            Zdo.Set(K_Mode, mode);
            if ((Mode)mode == Mode.Work)
            {
                Zdo.Set(K_HasHome, true);
                Zdo.Set(K_Home, home);
            }
            m_job = null;
            ApplyModeToAI();
        }

        /// <summary>Called on the buyer's game; the coins appear in the villager's pack on the villager's owner.</summary>
        internal void SendTradeIncome(int coins)
        {
            if (IsValid && coins > 0) m_nview.InvokeRPC("VLG_TradeIncome", coins);
        }

        private void RPC_TradeIncome(long sender, int coins)
        {
            if (!m_nview.IsOwner() || coins <= 0) return;
            WorkLog.Add(this, "#coins", coins); // 0.33.0
            if (!PackReady) { Zdo.Set(K_CoinsDue, Zdo.GetInt(K_CoinsDue, 0) + coins); return; }
            ItemUtil.AddOrDrop(Pack, "Coins", coins, transform.position); // 0.60.1
        }

        internal void RequestRepair(Vector3 center, float radius)
        {
            if (IsValid) m_nview.InvokeRPC("VLG_Repair", center, radius);
        }

        /// <summary>0.29.0: hands an item to this villager through the game that runs it (the item's look and stats travel with it).</summary>
        internal void RequestGive(ItemDrop.ItemData it)
        {
            if (!IsValid || it == null) return;
            var pkg = new ZPackage();
            pkg.Write(ItemUtil.PrefabName(it));
            pkg.Write(it.m_stack);
            pkg.Write(it.m_quality);
            pkg.Write(it.m_durability);
            pkg.Write(it.m_variant);
            pkg.Write(it.m_crafterID);
            pkg.Write(it.m_crafterName ?? "");
            pkg.Write(Armory.ToRecycle(it)); // 0.100.0
            m_nview.InvokeRPC("VLG_Give", pkg);
        }

        private void RPC_Give(long sender, ZPackage pkg)
        {
            if (!m_nview.IsOwner()) return;
            string prefab = pkg.ReadString();
            int stack = pkg.ReadInt(), quality = pkg.ReadInt();
            float durability = pkg.ReadSingle();
            int variant = pkg.ReadInt();
            long crafterId = pkg.ReadLong();
            string crafter = pkg.ReadString();
            bool recycle = pkg.GetPos() < pkg.Size() && pkg.ReadBool();
            GameObject go = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefab) : null;
            ItemDrop drop = go ? go.GetComponent<ItemDrop>() : null;
            if (drop == null) return;
            ItemDrop.ItemData it = drop.m_itemData.Clone();
            it.m_dropPrefab = go;
            it.m_stack = Mathf.Max(1, stack);
            it.m_quality = Mathf.Max(1, quality);
            it.m_durability = durability;
            it.m_variant = variant;
            it.m_crafterID = crafterId;
            it.m_crafterName = crafter;
            if (recycle) Armory.MarkRecycle(it);
            if (!PackReady || !Pack.AddItem(it))
                ItemDrop.DropItem(it, it.m_stack, transform.position + Vector3.up, Quaternion.identity);
        }

        private void RPC_Repair(long sender, Vector3 center, float radius)
        {
            if (!m_nview.IsOwner() || !PackReady) return;
            RepairUtil.RepairInventory(Pack, center, radius);
        }

        /// <summary>Move to: asks whoever runs this villager to give it this bed (phase 4).</summary>
        internal void RequestBed(ZDOID bed)
        {
            if (IsValid) m_nview.InvokeRPC("VLG_SetBed", bed.UserID, (long)bed.ID);
        }

        private void RPC_SetBed(long sender, long user, long id)
        {
            if (!m_nview.IsOwner()) return;
            Bed bed = Net.Find<Bed>(new ZDOID(user, (uint)id));
            if (bed == null || !Houses.IsBedFor(this, bed)) return;
            Houses.SetHome(this, bed, true);
        }

        /// <summary>Phase 5: the trader's seat, a chair in the Market.</summary>
        internal const string K_Seat = "vlg_seat";

        internal void RequestSeat(ZDOID chair)
        {
            if (IsValid) m_nview.InvokeRPC("VLG_SetSeat", chair.UserID, (long)chair.ID);
        }

        private void RPC_SetSeat(long sender, long user, long id)
        {
            if (!m_nview.IsOwner()) return;
            ZdoLinks.Set(Zdo, K_Seat, new ZDOID(user, (uint)id));
            if (VLog.On) VLog.Job(this, "trader", "got a seat in the Market");
        }

        /// <summary>Phase 5: a purchase from this trader, for its sales book (daily stock, rising prices).</summary>
        internal void RequestRecordSale(string key, string prefab)
        {
            if (IsValid) m_nview.InvokeRPC("VLG_TraderSold", key, prefab);
        }

        private void RPC_TraderSold(long sender, string key, string prefab)
        {
            if (!m_nview.IsOwner()) return;
            TraderBook.Record(this, key, prefab);
        }

        private void RPC_SetJob(long sender, int job)
        {
            if (!m_nview.IsOwner()) return;
            Zdo.Set(K_Job, job);
            m_job = null;
            m_scheduler.Reset();
            SetStatus("");
            ApplyModeToAI();
        }

        internal void ApplyModeToAI()
        {
            if (!m_nview.IsOwner()) return;
            switch (CurrentMode)
            {
                case Mode.Wild:
                    m_ai.SetFollowTarget(null);
                    if (Petition.Asking(this)) { m_ai.SetPatrolPoint(Petition.WaitSpot(this)); m_ai.m_randomMoveRange = 3f; } // 0.100.3
                    else { m_ai.ResetPatrolPoint(); m_ai.m_randomMoveRange = 20f; }
                    break;
                case Mode.Follow:
                    Player owner = FindOwnerPlayer();
                    m_ai.SetFollowTarget(owner ? owner.gameObject : null);
                    m_ai.ResetPatrolPoint();
                    break;
                case Mode.Wait:
                    m_ai.SetFollowTarget(null);
                    m_ai.SetPatrolPoint();
                    m_ai.m_randomMoveRange = 2f;
                    break;
                case Mode.Work:
                    m_ai.SetFollowTarget(null);
                    m_ai.SetPatrolPoint(HomePos);
                    m_ai.m_randomMoveRange = Mathf.Min(Radius * 0.5f, 12f);
                    break;
            }
        }

        internal Player FindOwnerPlayer()
        {
            long id = OwnerId;
            foreach (Player p in Player.GetAllPlayers())
                if (p && p.GetPlayerID() == id) return p;
            return null;
        }

        public const string RecallRpc = "VLG_Recall";

        /// <summary>
        /// The call key. Your PC only sends the request; whoever runs each follower moves it,
        /// and the server also moves followers in areas nobody has loaded.
        /// </summary>
        public static void RecallAll(Player p)
        {
            p.Message(MessageHud.MessageType.TopLeft, "Calling your followers");
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, RecallRpc,
                p.GetPlayerID(), p.transform.position, p.transform.forward);
        }

        internal static void RPC_Recall(long sender, long playerId, Vector3 pos, Vector3 forward)
        {
            int n = 0;
            foreach (Villager v in Instances.ToList())
            {
                if (!v || !v.IsValid || !v.m_nview.IsOwner()) continue;
                // 0.52.0: a follower you sent somewhere by pointing follows you again
                if (v.OwnerId == playerId && v.CurrentMode == Mode.Wait && Pointing.SentFromFollowing(v))
                {
                    Pointing.Forget(v);
                    v.SetModeHere(Mode.Follow);
                }
                if (v.OwnerId != playerId || v.CurrentMode != Mode.Follow) continue;
                if (VillagerConfig.BreakOffSeconds.Value > 0f && v.m_combat != null && v.m_combat.Target != null) v.BreakOffFight(); // 0.38.0
                if (Vector3.Distance(v.transform.position, pos) < 12f) continue;
                v.TeleportTo(SlotSpot(pos, forward, FollowerSlot(v.Zdo.m_uid, playerId))); // 0.118.0: each to its own slot
                CatchUpSprint.Start(v); // 0.111.0
                v.StartDash(playerId); // 0.124.4
                n++;
            }
            if (Net.IsServer) n += MoveUnloadedFollowers(playerId, pos, forward);
            // 0.118.0: no message; you see them arrive
        }

        /// <summary>
        /// 0.118.0: each follower has its own landing slot, so they don't all arrive on one spot. Slot 0 is ahead of you
        /// and to the left, slot 1 ahead and to the right, slot 2 a little behind you on the left, slot 3 a little behind
        /// on the right. A fifth and later follower stands beside you, left then right, a step further out each time.
        /// </summary>
        internal static void SlotDir(int slot, out float angle, out float dist)
        {
            switch (slot)
            {
                case 0: angle = -45f; dist = AheadDistance; return;
                case 1: angle = 45f; dist = AheadDistance; return;
                case 2: angle = -135f; dist = BehindDistance; return;
                case 3: angle = 135f; dist = BehindDistance; return;
            }
            int extra = Mathf.Max(0, slot - 4);
            angle = extra % 2 == 0 ? -90f : 90f;
            dist = 3f + (extra / 2) * 1.5f;
        }

        /// <summary>Slot 0 and 1 also try 8 m and 6 m out; the slots behind you try 3 m and 2.5 m.</summary>
        internal static float[] SlotDistances(int slot)
        {
            SlotDir(slot, out _, out float dist);
            if (slot <= 1) return new[] { dist, 8f, 6f };
            return new[] { dist, Mathf.Max(2.5f, dist - 1f), 2.5f };
        }

        /// <summary>The ground at a follower's slot (at your height when that ground isn't loaded here).</summary>
        internal static Vector3 SlotSpot(Vector3 pos, Vector3 forward, int slot)
        {
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            SlotDir(slot, out float angle, out float dist);
            Vector3 at = pos + Quaternion.Euler(0f, angle, 0f) * forward * dist;
            if (Physics.Raycast(new Vector3(at.x, pos.y + 6f, at.z), Vector3.down, out RaycastHit hit, 14f, Mover.SolidMask, QueryTriggerInteraction.Ignore))
                at.y = hit.point.y + 0.3f;
            else at.y = pos.y + 0.5f;
            return at;
        }

        /// <summary>Kept for callers that land one follower with no slot: the first slot.</summary>
        internal static Vector3 SpotAhead(Vector3 pos, Vector3 forward) => SlotSpot(pos, forward, 0);

        private static readonly List<ZDOID> s_slotIds = new List<ZDOID>();

        /// <summary>
        /// 0.118.0: which slot this follower takes: its place among your followers, in a fixed order (by id), so the
        /// same companion lands on the same side each time.
        /// </summary>
        internal static int FollowerSlot(ZDOID id, long playerId)
        {
            s_slotIds.Clear();
            foreach (Villager v in Instances)
                if (v && v.IsValid && v.OwnerId == playerId && v.CurrentMode == Mode.Follow) s_slotIds.Add(v.Zdo.m_uid);
            List<ZDO> all = Ownership.AllVillagers;
            if (all != null)
                for (int i = 0; i < all.Count; i++)
                {
                    ZDO z = all[i];
                    if (z == null || s_slotIds.Contains(z.m_uid)) continue;
                    if (z.GetLong(K_Owner, 0L) == playerId && z.GetInt(K_Mode, 0) == (int)Mode.Follow) s_slotIds.Add(z.m_uid);
                }
            if (!s_slotIds.Contains(id)) s_slotIds.Add(id);
            s_slotIds.Sort((a, b) => a.UserID != b.UserID ? a.UserID.CompareTo(b.UserID) : a.ID.CompareTo(b.ID));
            return s_slotIds.IndexOf(id);
        }

        internal const float BehindDistance = 3.5f;
        internal const float AheadDistance = 10f;

        internal static Vector3 SpotBehind(Vector3 pos, Vector3 forward)
        {
            Vector3 to = pos - forward * 2f + Random.insideUnitSphere * 1.5f;
            to.y = pos.y + 0.5f;
            return to;
        }

        /// <summary>
        /// 0.126.0: where a follower lands after a portal or a dungeon door: in front of you, within sight, on the floor.
        /// Each follower has its own place in a short row across your path (the middle, then left and right of it, a step
        /// further out each time), tried from 2.5 m out down to 1 m, so none lands in a wall or behind you in a doorway.
        /// </summary>
        internal static Vector3 SpotInFront(Vector3 pos, Vector3 forward, int slot)
        {
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            slot = Mathf.Max(0, slot);
            float side = slot == 0 ? 0f : ((slot + 1) / 2) * 0.9f * (slot % 2 == 1 ? -1f : 1f);
            Vector3 eye = pos + Vector3.up * 1f;
            foreach (float s in new[] { side, side * 0.5f, 0f })
                foreach (float d in new[] { 2.5f, 1.8f, 1.2f })
                {
                    Vector3 at = pos + forward * d + right * s;
                    // in sight of you at waist height, and room to stand
                    if (Physics.Linecast(eye, at + Vector3.up * 1f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                    if (!Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 3f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 feet = hit.point;
                    if (Physics.CheckCapsule(feet + Vector3.up * 0.6f, feet + Vector3.up * 1.6f, 0.35f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                    return feet + Vector3.up * 0.2f;
                }
            return pos + forward * 1f + Vector3.up * 0.3f; // nothing better: a step in front of you
        }

        internal void TeleportTo(Vector3 to)
        {
            transform.position = to;
            Rigidbody body = GetComponent<Rigidbody>();
            if (body) body.position = to;
            if (m_packObj != null && m_packObj.OwnedHere) m_packObj.transform.position = to + Vector3.up;
            ApplyModeToAI();
            HoldUntilLanded(VillagerConfig.LandingHoldSeconds.Value); // 0.53.0
        }

        /// <summary>Server only: followers whose area isn't loaded are moved in the save data, pack and all.</summary>
        private static int MoveUnloadedFollowers(long playerId, Vector3 pos, Vector3 forward)
        {
            int n = 0;
            foreach (ZDO z in ZdoScan.All(VillagerPrefab.PrefabName))
            {
                if (z == null || ZNetScene.instance.FindInstance(z.m_uid) != null) continue;
                if (z.GetLong(K_Owner, 0L) != playerId || z.GetInt(K_Mode, 0) != (int)Mode.Follow) continue;
                MoveZdo(z, SlotSpot(pos, forward, FollowerSlot(z.m_uid, playerId))); // 0.118.0
                CatchUpSprint.Mark(z); // 0.111.0
                n++;
            }
            return n;
        }

        private static void MoveZdo(ZDO z, Vector3 to)
        {
            z.SetOwner(Net.MyUid);
            z.SetPosition(to);
            ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(z, K_Pack));
            if (pack != null)
            {
                pack.SetOwner(Net.MyUid);
                pack.SetPosition(to + Vector3.up);
            }
        }

        /// <summary>0.15.0, server only: moves one follower that nobody has loaded here (it came through a portal with its leader).</summary>
        internal static bool MoveUnloadedFollower(ZDOID id, long playerId, Vector3 pos, Vector3 forward) =>
            MoveUnloadedFollower(id, playerId, SpotInFront(pos, forward, FollowerSlot(id, playerId))); // 0.126.0: in front of you

        /// <summary>0.111.0: the same, to a spot already picked (the catch-up's landing spot).</summary>
        internal static bool MoveUnloadedFollower(ZDOID id, long playerId, Vector3 to)
        {
            if (ZNetScene.instance == null || ZDOMan.instance == null || ZNetScene.instance.FindInstance(id) != null) return false;
            ZDO z = ZDOMan.instance.GetZDO(id);
            if (z == null || z.GetLong(K_Owner, 0L) != playerId || z.GetInt(K_Mode, 0) != (int)Mode.Follow) return false;
            MoveZdo(z, to);
            return true;
        }

        // ---------- hover text ----------

        /// <summary>0.29.0: what they ask for, and on a Blacksmith, Cook or Brewer, the key that shows what others ask of them.</summary>
        /// <summary>0.120.1: the first thing they want, for the hover ("and 2 more" when there are more).</summary>
        private string FirstWant()
        {
            if (!VillagerConfig.VillagerRequests.Value || CurrentMode != Mode.Work) return "";
            string first = null;
            int more = 0;
            foreach (VillagerRequest r in Requests.Of(this))
            {
                if (first == null) first = $"Wants {r.Label}";
                else more++;
            }
            if (first == null) return "";
            return more > 0 ? $"{first} (and {more} more)" : first;
        }

        private string RequestLines()
        {
            if (!VillagerConfig.VillagerRequests.Value || CurrentMode != Mode.Work) return "";
            var sb = new StringBuilder();
            foreach (VillagerRequest r in Requests.Of(this))
                sb.Append($"\n<color=#e8c070>Wants {r.Label} from the {VillagerRequest.WorkerName(r.Kind).ToLowerInvariant()}</color>");
            if (FillsRequests(out _) && !IsMine(Player.m_localPlayer)) // 0.114.0: their owner has a Requests button in the panel
                sb.Append($"\n[<color=yellow><b>{VillagerConfig.PanelKey.Value}</b></color>] Talk about requests");
            return sb.ToString();
        }

        /// <summary>0.29.0: true for a worker who fills requests (by their first job), with the kind they fill.</summary>
        internal bool FillsRequests(out RequestKind kind)
        {
            kind = RequestKind.Gear;
            if (!IsValid || CurrentMode != Mode.Work) return false;
            switch (Job)
            {
                case JobType.Blacksmith:
                case JobType.Tanner: kind = RequestKind.Gear; return true; // 0.118.0
                case JobType.Cook: kind = RequestKind.Food; return true;
                case JobType.Brewer: kind = RequestKind.Mead; return true;
                default: return false;
            }
        }

        public string GetHoverText()
        {
            if (!IsValid) return "";
            var sb = new StringBuilder();
            sb.Append(FullName); // 0.70.0: with their byname
            if (CurrentMode == Mode.Wild)
            {
                sb.Append($"\n<color=#bbbbbb>Wandering villager from the {HiringConfig.Names[BiomeTier]}, {Leveling.Label(this, false)}</color>"); // 0.23.0
                if (Traits.Of(this).Length > 0) sb.Append($"\n<color=#bbbbbb>{Traits.Names(this)}</color>"); // 0.59.0
                if (Petition.Asking(this)) return Localization.instance.Localize(sb.Append(Petition.Hover(this)).ToString()); // 0.100.3
                Player me = Player.m_localPlayer;
                int cost = me != null ? Errands.Cost(this, me) : HiringConfig.Current.Tier(BiomeTier).Cost; // 0.24.0
                sb.Append($"\n[<color=yellow><b>$KEY_Use</b></color>] Hire for {cost} coins");
                if (HiringConfig.Current.HireWithFood) sb.Append($"\nOr use {VillagerConfig.HireFoodAmount.Value} of one food on them");
                sb.Append(Errands.HoverLines(this, me));
                return Localization.instance.Localize(sb.ToString());
            }

            if (IsDown)
            {
                sb.Append($"\n<color=#ff8080>Knocked out: {KnockOut.SecondsLeft(this):0} s left</color>");
                sb.Append("\n[<color=yellow><b>$KEY_Use</b></color>] Help up (stay 3 s, unhit)");
                return Localization.instance.Localize(sb.ToString());
            }
            // 0.120.1: only their role, what they're doing now and what they want; the rest is in their panel.
            string role = CurrentMode == Mode.Work ? JobName(ActiveJob)
                : VillagerConfig.SmartCombat.Value ? CombatRole.Label(this) : ModeLabel();
            string now = Status;
            if (now.Length == 0) now = ModeLabel();
            sb.Append($"\n<color=#bbbbbb>{role}:</color> {now}");
            string want = FirstWant();
            if (want.Length > 0) sb.Append($"\n<color=#e8c070>{want}</color>");
            // 0.114.0: two keys on your own villager; everything else is in their panel.
            Player local = Player.m_localPlayer;
            if (IsMine(local))
            {
                sb.Append("\n[<color=yellow><b>$KEY_Use</b></color>] Open their panel");
                sb.Append(CurrentMode == Mode.Follow
                    ? "\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] Leave your party"
                    : "\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] Join your party");
            }
            else
            {
                if (CurrentMode == Mode.Work && Job == JobType.Trader)
                    sb.Append("\n[<color=yellow><b>$KEY_Use</b></color>] Buy\nUse an item on them to sell it");
                else if (CurrentMode == Mode.Work && Job == JobType.Steward)
                    sb.Append("\n[<color=yellow><b>$KEY_Use</b></color>] Repair your gear");
                else if (CurrentMode == Mode.Work && Job == JobType.Priest) // 0.119.0
                    sb.Append("\n[<color=yellow><b>$KEY_Use</b></color>] Ask for a blessing");
                sb.Append($"\nWorks for {OwnerName}");
            }
            return Localization.instance.Localize(sb.ToString());
        }

        private string RoleLine()
        {
            CombatRole.Role chosen = CombatRole.Chosen(this);
            CombatRole.Role eff = CombatRole.Effective(this, out string why);
            string line = $"Role: {CombatRole.Label(this)}"; // 0.112.0: "Auto (Archer)" on Auto
            if (eff != chosen) line += $" <color=#ff8080>({why}: fights as {CombatRole.Name(eff)})</color>";
            if (chosen == CombatRole.Role.Mage || m_food.MaxEitr > 0f) line += $", eitr {m_food.Eitr:0}/{m_food.MaxEitr:0}";
            return line;
        }
    }
}
