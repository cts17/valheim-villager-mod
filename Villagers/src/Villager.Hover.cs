using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Villagers
{
    // part of Villager, split out of Villager.cs unchanged: interaction and hover text.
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

            if (IsChild) return ChildWindow.Open(this, p);
            // anyone can help a knocked-out villager up, a wanderer too (before hiring them); finishing a patrol route.
            if (IsDown)
            {
                PlayerHelpUp.Begin(p, this); // while the key is held, for 3 s
                return true;
            }
            if (Patrol.IsEditing(this) && IsMine(p))
            {
                Patrol.Finish(p);
                return true;
            }

            // at a ship's helm: E hands you the rudder they're standing in front of. Their pack is on the wheel.
            Ship steered = ShipCourse.SteeredBy(this);
            if (steered != null && steered.IsPlayerInBoat(p)) return steered.m_shipControlls.Interact(p, false, false);

            if (IsResident) return TalkToResident(p);
            if (CurrentMode == Mode.Wild) return WandererWindow.Open(this, p); // everything about them is in there
            // Traders serve anyone else who walks up. Their owner gets their panel instead, which has the shop
            // button. A trader opens the shop for their owner too (the shop has a button for their panel).
            bool mine = IsMine(p);
            if (!alt && CurrentMode == Mode.Work && KeepsShop)
            {
                if (mine && !TraderShop.OpenNow(this, null)) return OpenOwnPanel(p); // shop shut (night, away): their panel
                TraderShop.Open(this, p);
                return true;
            }
            if (!alt && !mine && CurrentMode == Mode.Work && Holds(JobType.Priest)) // a blessing, once a day
            {
                Faith.Bless(p, this);
                return true;
            }
            if (!mine)
            {
                p.Message(MessageHud.MessageType.Center, $"{VName} works for {OwnerName}");
                return true;
            }
            if (alt) return false; // orders are on the wheel and in their panel, not on Shift+E
            // E opens their pack with their own window beside it (VillagerSide). With no pack to open yet, the window alone.
            return OpenOwnPanel(p);
        }

        /// <summary>Their own window, for their owner: beside their pack, or alone with no pack yet.</summary>
        internal bool OpenOwnPanel(Player p)
        {
            if (p == null || !IsMine(p)) return false;
            if (!PackLoaded && VillagerPanel.Open(this)) return true;
            return OpenPack(p);
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            Player p = user as Player;
            if (p == null || item == null || !IsValid) return false;
            if (CurrentMode == Mode.Work && KeepsShop)
            {
                TraderMarket.UseItemOn(this, p, item);
                return true;
            }
            return false;
        }

        internal bool CanLeadMore(Player p)
        {
            int following = Instances.Count(v => v != this && v.IsValid && v.OwnerId == p.GetPlayerID() && v.CurrentMode == Mode.Follow);
            return following < VillagerConfig.MaxFollowers.Value;
        }

        private void TryHireWithCoins(Player p)
        {
            if (HirePending.Has(Zdo.m_uid)) return; // just paid: they're on their way to joining you
            int cost = Errands.Cost(this, p); // by biome, less once their errand is done
            if (!CanLeadMore(p))
            {
                p.Message(MessageHud.MessageType.Center, $"Party full ({VillagerConfig.MaxFollowers.Value})");
                return;
            }
            Inventory inv = p.GetInventory();
            if (inv.CountItems("$item_coins") < cost)
            {
                p.Message(MessageHud.MessageType.Center, $"Costs {cost}");
                return;
            }
            inv.RemoveItem("$item_coins", cost);
            Hire(p);
            HirePending.Add(this, p, cost, "coins"); // the price is noted once they're yours, else the coins come back
        }

        private void TryHireWithFood(Player p, ItemDrop.ItemData food)
        {
            if (HirePending.Has(Zdo.m_uid)) return;
            int need = VillagerConfig.HireFoodAmount.Value;
            if (!CanLeadMore(p))
            {
                p.Message(MessageHud.MessageType.Center, $"Party full ({VillagerConfig.MaxFollowers.Value})");
                return;
            }
            Inventory inv = p.GetInventory();
            string name = food.m_shared.m_name;
            if (inv.CountItems(name) < need)
            {
                p.Message(MessageHud.MessageType.Center, $"{VName} wants {need} of that food.");
                return;
            }
            var stacks = ItemUtil.SameLoose(inv, food);
            int loose = 0;
            foreach (ItemDrop.ItemData it in stacks) loose += it.m_stack;
            if (loose < need) { p.Message(MessageHud.MessageType.Center, $"{VName} wants {need} of that food."); return; }
            ItemUtil.RemoveFrom(inv, stacks, need);
            Hire(p);
            HirePending.Add(this, p, need, ItemUtil.PrefabName(food)); // noted once they're yours, else the food comes back
        }

        private void Hire(Player p)
        {
            m_nview.InvokeRPC("VLG_Hire", p.GetPlayerID(), p.GetPlayerName());
            p.Message(MessageHud.MessageType.Center, $"{VName} joins you");
        }

        private void RPC_Hire(long sender, long playerId, string playerName)
        {
            if (!m_nview.IsOwner() || CurrentMode != Mode.Wild || IsChild) return;
            if (!ResidentRules.MayHire(IsResident, Zdo.GetInt(Residents.K_Offer, 0))) return; // their village needs them
            LeaveVillage(playerId, playerName);
            Petition.Forget(this); // hired while visiting a settlement
            Zdo.Set(K_Owner, playerId);
            Zdo.Set(K_OwnerName, playerName);
            Zdo.Set(K_Mode, (int)Mode.Follow);
            Zdo.Set(Stances.K_Stance, (int)Stances.Default); // also when an earlier employer had set another
            StayAfterAll();
            StartShifts();
            ApplyModeToAI();
            if (sender != 0L) Reactions.Hired(this, playerName); // not a newcomer moving in
        }

        /// <summary>
        /// A stranger moving into a settlement (on the game that made them, after their first-time setup):
        /// belongs to the owner, works at the settlement stone at 'home', with this job, for what they were paid to join.
        /// </summary>
        internal void JoinAsNewcomer(long owner, string ownerName, Vector3 home, JobType job, int price)
        {
            if (!IsValid || !m_nview.IsOwner()) return;
            RPC_Hire(0L, owner, ownerName);
            Wages.Hired(Zdo, price, "coins");
            SetDayJob((int)job);
            RPC_SetMode(0L, (int)Mode.Work, home);
        }

        internal bool SetUp => IsValid && Zdo.GetBool(K_Init, false);

        private void RPC_SetMode(long sender, int mode, Vector3 home)
        {
            if (!m_nview.IsOwner() || Expedition.IsAway(this)) return; // out at a camp: not before they're back
            Pointing.Forget(this); // a new mode ends a pointing order
            m_social.Release();
            if (sender != 0L && mode != (int)CurrentMode) Reactions.Order(this, (Mode)mode);
            Zdo.Set(K_Mode, mode);
            Zdo.Set(LeftBehind.K_Held, 0);
            if ((Mode)mode == Mode.Work)
            {
                Zdo.Set(K_HasHome, true);
                Zdo.Set(K_Home, home);
            }
            if ((Mode)mode != Mode.Follow)
            {
                CancelReady(); // another order: no longer getting ready to go with you
                Zdo.Set(K_FromWorkAt, 0L);
            }
            LeaveJob();
            ApplyModeToAI();
        }

        /// <summary>Called on the buyer's game; the coins appear in the villager's pack on the villager's owner.</summary>
        internal void SendTradeIncome(int coins)
        {
            if (!IsValid || coins <= 0) return;
            if (Zdo.GetOwner() == 0L) { ItemUtil.AddOrDrop(null, "Coins", coins, transform.position); return; } // see RequestGive
            m_nview.InvokeRPC("VLG_TradeIncome", coins);
        }

        private void RPC_TradeIncome(long sender, int coins)
        {
            if (coins <= 0) return;
            if (!m_nview.IsOwner())
            {
                // it changed hands while the coins were on their way: they land at its feet, not nowhere
                ItemUtil.AddOrDrop(null, "Coins", coins, transform.position);
                return;
            }
            WorkLog.Add(this, "#coins", coins);
            if (!PackReady) { Zdo.Set(K_CoinsDue, Zdo.GetInt(K_CoinsDue, 0) + coins); return; }
            ItemUtil.AddOrDrop(Pack, "Coins", coins, transform.position);
        }

        /// <summary>The Blacksmith's and Tanner's repairs: only what's fully broken.</summary>
        internal void RequestRepairBroken(Vector3 center, float radius)
        {
            if (IsValid) m_nview.InvokeRPC("VLG_RepairBroken", center, radius);
        }

        /// <summary>Hands an item to this villager through the game that runs it (the item's look and stats travel with it).</summary>
        internal void RequestGive(ItemDrop.ItemData it)
        {
            if (!IsValid || it == null) return;
            // Nobody runs them this moment (between two games): a message to nobody goes to everyone, and every game put its
            // own copy on the ground. It's put at their feet once, from here.
            if (Zdo.GetOwner() == 0L)
            {
                ItemDrop.DropItem(it.Clone(), it.m_stack, transform.position + Vector3.up, Quaternion.identity);
                return;
            }
            var pkg = new ZPackage();
            pkg.Write(ItemUtil.PrefabName(it));
            pkg.Write(it.m_stack);
            pkg.Write(it.m_quality);
            pkg.Write(it.m_durability);
            pkg.Write(it.m_variant);
            pkg.Write(it.m_crafterID);
            pkg.Write(it.m_crafterName ?? "");
            pkg.Write(Armory.ToRecycle(it));
            // from 1.1.0: what other mods keep on an item (Epic Loot's enchantment, for one) and its world level.
            // Last, so a game without this reads the rest as before.
            pkg.Write(it.m_worldLevel);
            pkg.Write(it.m_customData != null ? it.m_customData.Count : 0);
            if (it.m_customData != null)
                foreach (KeyValuePair<string, string> kv in it.m_customData)
                {
                    pkg.Write(kv.Key ?? "");
                    pkg.Write(kv.Value ?? "");
                }
            m_nview.InvokeRPC("VLG_Give", pkg);
        }

        private void RPC_Give(long sender, ZPackage pkg)
        {
            string prefab = pkg.ReadString();
            int stack = pkg.ReadInt(), quality = pkg.ReadInt();
            float durability = pkg.ReadSingle();
            int variant = pkg.ReadInt();
            long crafterId = pkg.ReadLong();
            string crafter = pkg.ReadString();
            bool recycle = pkg.GetPos() < pkg.Size() && pkg.ReadBool();
            int worldLevel = -1;
            Dictionary<string, string> custom = null;
            if (pkg.GetPos() < pkg.Size())
            {
                worldLevel = pkg.ReadInt();
                custom = new Dictionary<string, string>();
                for (int n = pkg.ReadInt(); n > 0 && pkg.GetPos() < pkg.Size(); n--)
                {
                    string key = pkg.ReadString();
                    custom[key] = pkg.ReadString();
                }
            }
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
            if (worldLevel >= 0) it.m_worldLevel = worldLevel;
            if (custom != null) it.m_customData = custom;
            if (recycle) Armory.MarkRecycle(it);
            // not ours any more (it changed hands while the item was on its way): at its feet, not nowhere
            if (!m_nview.IsOwner() || !PackReady || !ItemUtil.AddWhole(Pack, it))
                ItemDrop.DropItem(it, it.m_stack, transform.position + Vector3.up, Quaternion.identity);
        }

        private void RPC_RepairBroken(long sender, Vector3 center, float radius)
        {
            if (!m_nview.IsOwner() || !PackReady) return;
            if (RepairUtil.RepairInventory(Pack, center, radius, true) > 0) EquipBest(); // a mended weapon goes back in hand
        }

        /// <summary>Move to: asks whoever runs this villager to give it this bed.</summary>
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

        /// <summary>The trader's seat, a chair in the Market.</summary>
        internal const string K_Seat = "vlg_seat";

        internal void RequestSeat(ZDOID chair)
        {
            if (IsValid) m_nview.InvokeRPC("VLG_SetSeat", chair.UserID, (long)chair.ID);
        }

        private void RPC_SetSeat(long sender, long user, long id)
        {
            if (!m_nview.IsOwner()) return;
            ZdoLinks.Set(Zdo, K_Seat, new ZDOID(user, (uint)id));
        }

        /// <summary>A purchase from this trader, for its sales book (daily stock, rising prices).</summary>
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
            SetDayJob(job);
        }

        internal void ApplyModeToAI()
        {
            if (!m_nview.IsOwner()) return;
            switch (CurrentMode)
            {
                case Mode.Wild:
                    m_ai.SetFollowTarget(null);
                    if (IsResident) ApplyResidentToAI(); // round home, or after whoever leads them
                    else if (Petition.Visiting(this)) { m_ai.SetPatrolPoint(Petition.WaitSpot(this)); m_ai.m_randomMoveRange = 3f; }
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

        private static readonly SummonPresses s_presses = new SummonPresses();

        /// <summary>
        /// The call key: everyone following you comes to your side at once, however near or stuck they are, and fights on
        /// from there. Your PC only sends the request; whoever runs each follower moves it, and the server also moves
        /// followers in areas nobody has loaded. From further than a portal would be needed for, one carrying what a portal
        /// won't take stays, until you press it three times within 5 seconds: then it drops that and comes.
        /// </summary>
        public static void RecallAll(Player p) => RecallAll(p, s_presses.Press(Time.time));

        /// <summary>insist: whoever carries what a portal won't take drops it, then comes.</summary>
        internal static void RecallAll(Player p, bool insist)
        {
            int n = 0;
            foreach (Villager v in Instances)
                if (v && v.IsValid && v.OwnerId == p.GetPlayerID() && v.CurrentMode == Mode.Follow) n++;
            p.Message(MessageHud.MessageType.TopLeft, "Followers called");
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, RecallRpc,
                p.GetPlayerID(), p.transform.position, p.transform.forward, insist);
            Roster.AskSoon(2f); // the pins of those left behind
        }

        /// <summary>Stopped at a portal by what they carry, and waiting there.</summary>
        internal bool HeldBack => IsValid && LeftBehind.IsHeld(Zdo);

        /// <summary>Left at the portal, on the game that runs them.</summary>
        private void RPC_HeldBack(long sender)
        {
            if (!m_nview.IsOwner() || CurrentMode != Mode.Follow) return;
            SetModeHere(Mode.Wait);
            if (CurrentMode == Mode.Wait) Zdo.Set(LeftBehind.K_Held, 1);
        }

        internal static void RPC_Recall(long sender, long playerId, Vector3 pos, Vector3 forward, bool insist)
        {
            if (!Net.SentBy(sender, playerId)) return; // only you call your own followers
            var news = new List<string>(); // who can't come, and what was dropped
            foreach (Villager v in Instances.ToList())
            {
                if (!v || !v.IsValid || !v.m_nview.IsOwner()) continue;
                // a follower you sent somewhere by pointing follows you again
                if (v.OwnerId == playerId && v.CurrentMode == Mode.Wait && Pointing.SentFromFollowing(v))
                {
                    Pointing.Forget(v);
                    v.SetModeHere(Mode.Follow);
                }
                if (v.OwnerId != playerId || (v.CurrentMode != Mode.Follow && !v.HeldBack)) continue;
                if (v.IsDown) { if (insist) news.Add($"{v.VName} is down"); continue; }
                if (v.PackOpen) { if (insist) news.Add($"{v.VName}'s pack is open"); continue; }
                if (!v.PackReady && insist && v.m_packObj != null) v.m_packObj.TakeOver();
                if (!v.PackReady && !insist) continue;
                if (LeftBehind.PortalRule(v.transform.position, pos) && !LetGo(v.Zdo, v, insist, news)) continue;
                if (v.HeldBack) v.SetModeHere(Mode.Follow);
                v.TownOff(); // called out of the Tavern: with you round the settlement until you leave
                v.CalledAt = Time.time;
                if (Vector3.Distance(v.transform.position, pos) < 3f) continue; // beside you already
                v.Zdo.Set(Orders.K_AttackAt, 0L); // no longer after what you pointed at over there
                v.m_pose.Release(false);
                v.StopMoving();
                v.TeleportTo(SpotInFront(pos, forward, FollowerSlot(v.Zdo.m_uid, playerId))); // in sight, never through a wall
                v.m_combat?.Nudge();
                CatchUpSprint.Start(v);
                v.StartDash(playerId);
            }
            if (Net.IsServer) MoveUnloadedFollowers(playerId, pos, forward, insist, news);
            // no message for those who come; you see them arrive
            if (news.Count > 0) Net.Tell(playerId, LeftBehind.Yellow(string.Join("\n", news)), true);
        }

        /// <summary>Whether what they carry lets them come that far. Insisting, they drop what doesn't.</summary>
        private static bool LetGo(ZDO z, Villager v, bool insist, List<string> news)
        {
            ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(z, K_Pack));
            string blocked = Party.Blocked(z, pack);
            if (blocked == null) return true;
            string name = z.GetString(K_Name, "Villager");
            if (!insist) { news.Add($"{name} stays behind, carrying {blocked}"); return false; }
            string dropped = "";
            try { dropped = LeftBehind.Drop(z, v); }
            catch (System.Exception e) { VLog.Once("summon-drop", "A companion couldn't drop what a portal won't take: " + e); }
            if (dropped.Length > 0) news.Add($"{name} dropped {dropped} to come to you");
            return true; // come they must
        }

        /// <summary>
        /// Each follower has its own landing slot, so they don't all arrive on one spot. Slot 0 is ahead of you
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

        /// <summary>Slot 0 and 1 also try 8 m and 6 m out; the slots behind you try 2.5 m.</summary>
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

        private static readonly List<ZDOID> s_slotIds = new List<ZDOID>();

        /// <summary>
        /// Which slot this follower takes: its place among your followers, in a fixed order (by id), so the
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
        /// Where a follower lands after a portal or a dungeon door: in front of you, within sight, on the floor.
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
            // in front of you; facing a wall, the nearest open side instead
            bool ground = false;
            foreach (float turn in s_landTurns)
            {
                Quaternion q = Quaternion.Euler(0f, turn, 0f);
                if (OpenSpot(pos, q * forward, q * right, side, ref ground, out Vector3 spot)) return spot;
            }
            // no floor found at all: nothing is loaded round you on this game (the server moving followers nobody has
            // loaded), so each keeps its own place in the row and the game that loads them settles them on the ground
            if (!ground) return pos + forward * 1.5f + right * side + Vector3.up * 0.3f;
            return pos + Vector3.up * 0.3f; // no room anywhere: where you stand, never in a wall
        }

        private static readonly float[] s_landTurns = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };

        private static bool OpenSpot(Vector3 pos, Vector3 forward, Vector3 right, float side, ref bool ground, out Vector3 spot)
        {
            Vector3 eye = pos + Vector3.up * 1f;
            foreach (float s in new[] { side, side * 0.5f, 0f })
                foreach (float d in new[] { 2.5f, 1.8f, 1.2f })
                {
                    Vector3 at = pos + forward * d + right * s;
                    // in sight of you at waist height, and room to stand
                    if (Physics.Linecast(eye, at + Vector3.up * 1f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) { ground = true; continue; } // a wall: loaded here
                    if (!Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 3f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 feet = hit.point;
                    ground = true;
                    // about your own height: not down off a ledge or up on a shelf (a stair's step or two is fine)
                    if (Mathf.Abs(feet.y - pos.y) > 1.2f) continue;
                    if (Physics.CheckCapsule(feet + Vector3.up * 0.6f, feet + Vector3.up * 1.6f, 0.35f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                    spot = feet + Vector3.up * 0.2f;
                    return true;
                }
            spot = Vector3.zero;
            return false;
        }

        internal void TeleportTo(Vector3 to)
        {
            if (!m_pose.Active) // moved off a seat or bed: standing where it lands, on every game
            {
                Pose.StandLocally(this);
                if (IsValid && m_nview.IsOwner()) Pose.StandInSave(Zdo);
            }
            transform.position = to;
            Rigidbody body = GetComponent<Rigidbody>();
            if (body) body.position = to;
            if (m_packObj != null && m_packObj.OwnedHere) m_packObj.transform.position = to + Vector3.up;
            else BringPack(to);
            ApplyModeToAI();
            HoldUntilLanded(VillagerConfig.LandingHoldSeconds.Value);
        }

        /// <summary>
        /// Teleported far while another game still has the pack (just after a hand-over): it comes along anyway, unless a
        /// player has it open. Left behind, the villager got a new empty one and the old one became a tombstone.
        /// </summary>
        private void BringPack(Vector3 to)
        {
            if (!IsValid || !m_nview.IsOwner() || !HasPackLink || ZDOMan.instance == null) return;
            ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(Zdo, K_Pack));
            if (pack == null || VillagerPack.HeldOpen(pack) || Vector3.Distance(pack.GetPosition(), to) < 20f) return; // near: it follows by itself
            pack.SetOwner(Net.MyUid);
            pack.Set(VillagerPack.K_Open, 0);
            pack.SetPosition(to + Vector3.up);
            if (m_packObj != null && m_packObj.IsValid) m_packObj.transform.position = to + Vector3.up;
        }

        /// <summary>Server only: followers whose area isn't loaded are moved in the save data, pack and all.</summary>
        private static void MoveUnloadedFollowers(long playerId, Vector3 pos, Vector3 forward, bool insist, List<string> news)
        {
            int villager = VillagerPrefab.PrefabName.GetStableHashCode();
            foreach (ZDO z in (Ownership.AllVillagers ?? ZdoScan.All(VillagerPrefab.PrefabName)).ToList()) // the running list; reading the world at once was a hitch
            {
                if (z == null || !z.IsValid() || z.GetPrefab() != villager) continue; // gone since that pass
                if (ZNetScene.instance.FindInstance(z.m_uid) != null || Net.RunsThere(z)) continue; // the game running it moves it
                bool held = LeftBehind.IsHeld(z);
                if (z.GetLong(K_Owner, 0L) != playerId || (z.GetInt(K_Mode, 0) != (int)Mode.Follow && !held)) continue;
                string name = z.GetString(K_Name, "Villager");
                if (z.GetLong(KnockOut.K_DownAt, 0L) != 0L) { if (insist) news.Add($"{name} is down"); continue; }
                if (LeftBehind.PortalRule(z.GetPosition(), pos))
                {
                    ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(z, K_Pack));
                    if (pack != null && VillagerPack.HeldOpen(pack)) { if (insist) news.Add($"{name}'s pack is open"); continue; }
                    if (!LetGo(z, null, insist, news)) continue;
                }
                if (held) { z.Set(LeftBehind.K_Held, 0); z.Set(K_Mode, (int)Mode.Follow); }
                MoveZdo(z, SpotInFront(pos, forward, FollowerSlot(z.m_uid, playerId)));
                CatchUpSprint.Mark(z);
            }
        }

        /// <summary>Sent home (SendHome), on the game that runs it: works at that settlement from now on, and is there.</summary>
        internal void GoHomeHere(Vector3 home)
        {
            if (!m_nview.IsOwner() || IsDown || PackOpen || Expedition.IsAway(this)) return;
            SettlementBanner stone = SettlementBanner.FindAtHome(home);
            bool there = InTownArea(stone, transform.position, 0f); // in it already (at the Tavern, say): to work from where they are
            m_pose.Release(there);
            StopMoving();
            m_combat?.Reset();
            RPC_SetMode(0L, (int)Mode.Work, home);
            if (there) return;
            bool near = ZNetScene.instance != null && ZNetScene.instance.IsAreaReady(home);
            Vector3 to = near ? Mover.LandingNear(home, home + Random.insideUnitSphere * 3f) : HomeSpot(home);
            Land(to);
        }

        /// <summary>The same for one nobody has loaded.</summary>
        internal static void GoHomeUnloaded(ZDO z, Vector3 home)
        {
            if (z == null || !z.IsValid() || z.GetLong(KnockOut.K_DownAt, 0L) != 0L) return;
            if (z.GetInt(Expedition.K_State, Expedition.Home) == Expedition.Away) return; // comes back with their boat
            MoveZdo(z, HomeSpot(home));
            z.Set(K_HasHome, true);
            z.Set(K_Home, home);
            z.Set(K_Mode, (int)Mode.Work);
            z.Set(LeftBehind.K_Held, 0);
        }

        private static Vector3 HomeSpot(Vector3 home) => home + new Vector3(Random.Range(-2f, 2f), 0.5f, Random.Range(-2f, 2f));


        private static void MoveZdo(ZDO z, Vector3 to)
        {
            z.SetOwner(Net.MyUid);
            z.SetPosition(to);
            Pose.StandInSave(z); // its copy at the far end is made standing, not seated as it was left
            ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(z, K_Pack));
            if (pack == null) return;
            if (VillagerPack.HeldOpen(pack)) return; // someone has it open: theirs until they close it (it follows its villager after that)
            pack.SetOwner(Net.MyUid);
            pack.Set(VillagerPack.K_Open, 0);
            pack.SetPosition(to + Vector3.up);
        }

        /// <summary>
        /// Server only: moves one follower that nobody has loaded here (it came through a portal with its leader). When
        /// another player's game really runs it (on a dedicated server nothing is loaded), that game moves it itself on the
        /// same message; moving it here too took it off them.
        /// </summary>
        internal static bool MoveUnloadedFollower(ZDOID id, long playerId, Vector3 pos, Vector3 forward) =>
            MoveUnloadedFollower(id, playerId, SpotInFront(pos, forward, FollowerSlot(id, playerId))); // in front of you

        /// <summary>The same, to a spot already picked (the catch-up's landing spot).</summary>
        internal static bool MoveUnloadedFollower(ZDOID id, long playerId, Vector3 to)
        {
            if (ZNetScene.instance == null || ZDOMan.instance == null || ZNetScene.instance.FindInstance(id) != null) return false;
            ZDO z = ZDOMan.instance.GetZDO(id);
            if (z == null || Net.RunsThere(z) || z.GetLong(K_Owner, 0L) != playerId || z.GetInt(K_Mode, 0) != (int)Mode.Follow) return false;
            MoveZdo(z, to);
            return true;
        }

        // ---------- hover text ----------

        /// <summary>What they ask for, and on a Blacksmith, Cook or Brewer, the key that shows what others ask of them.</summary>
        /// <summary>The first thing they want, for the hover ("and 2 more" when there are more).</summary>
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
            return more > 0 ? $"{first}, {more} more" : first;
        }

        /// <summary>A trader by trade, or one for the evening while it lasts.</summary>
        private bool KeepsShop => MainJob == JobType.Trader || OnDuty(JobType.Trader);

        /// <summary>True for a worker who fills requests (by the job they're at), with the kind they fill.</summary>
        internal bool FillsRequests(out RequestKind kind)
        {
            kind = RequestKind.Gear;
            if (!IsValid || CurrentMode != Mode.Work) return false;
            switch (DutyJob)
            {
                case JobType.Blacksmith:
                case JobType.Tanner: kind = RequestKind.Gear; return true;
                case JobType.Cook: kind = RequestKind.Food; return true;
                case JobType.Brewer: kind = RequestKind.Mead; return true;
                default: return false;
            }
        }

        /// <summary>Who they are, what they do now, one line when something's wrong, then what E does.</summary>
        public string GetHoverText()
        {
            if (!IsValid) return "";
            Player local = Player.m_localPlayer;
            var sb = new StringBuilder();
            sb.Append(FullName); // with their byname
            void Dim(string s) => sb.Append($"\n<color={KitLook.HexSoft}>{s}</color>");
            void Note(string s) => sb.Append($"\n<color={KitLook.HexNeeds}>{s}</color>");
            void E(string s, string key = "$KEY_Use") => sb.Append($"\n[<color=yellow><b>{key}</b></color>] {s}");
            if (IsDown)
            {
                sb.Append($"\n<color={KitLook.HexBad}>Down, {KnockOut.SecondsLeft(this):0} s left</color>");
                E("Help up", "Hold $KEY_Use");
                return Localization.instance.Localize(sb.ToString());
            }
            if (IsChild)
            {
                FamilyPerson child = Families.PersonOf(this);
                if (child != null) Dim(ChildLook.AgeWords(child));
                string does2 = Status;
                if (does2.Length > 0) Dim(char.ToUpperInvariant(does2[0]) + does2.Substring(1));
                if (child != null && child.Hungry > 0) Note("Hungry");
                E("Talk");
                return Localization.instance.Localize(sb.ToString());
            }
            if (Collector.Is(this))
            {
                Dim("Tax collector");
                Note(Collector.About(this));
                E("Talk");
                return Localization.instance.Localize(sb.ToString());
            }
            if (IsResident)
            {
                string does = ResidentRole == Residents.Elder ? "Elder" : ResidentRole == Residents.Guard ? "Guard" : ResidentRole == Residents.Trader ? "Trader" : "Villager";
                Dim(ResidentRole == Residents.Trader && !TraderShop.ResidentOpen() ? does + ", closed until morning" : does);
                if (ResidentOffered) Note("Would come with you");
                E(ResidentRole == Residents.Trader && !ResidentOffered ? "Buy" : "Talk");
                return Localization.instance.Localize(sb.ToString());
            }
            if (CurrentMode == Mode.Wild)
            {
                Dim($"{HiringConfig.Names[BiomeTier]} wanderer, {Leveling.Label(this, false)}");
                if (Petition.Offers(this)) Note($"Wants to join {Petition.OwnerName(this)}");
                else if (IsLeaving) Dim("Leaving");
                E("Talk");
                return Localization.instance.Localize(sb.ToString());
            }
            bool mine = IsMine(local), shop = !mine && CurrentMode == Mode.Work && KeepsShop;
            string role = CurrentMode == Mode.Work ? TrainingYard.IsMaster(this) ? "Weaponmaster" : JobName(ActiveJob) : VillagerConfig.SmartCombat.Value ? CombatRole.Label(this) : "";
            string now = shop ? $"{TraderBiomes.NameOf(TraderBiomes.IdOf(this))} goods" : Status.Length > 0 ? StatusWords.Short(Status) : CurrentMode == Mode.Work ? "" : ModeLabel().ToLowerInvariant();
            Dim(role.Length == 0 ? VillagerPanel.Sure(now) : now.Length == 0 ? role : $"{role}, {now}");
            if (mine)
            {
                string want = FirstWant();
                if (CurrentMode == Mode.Work && m_food.IsHungry) Note("Hungry");
                else if (want.Length > 0) Note(want);
                Ship steered = local != null ? ShipCourse.SteeredBy(this) : null;
                E(steered != null && steered.IsPlayerInBoat(local) ? "Take the helm" : "Open");
            }
            else
            {
                Dim($"Owner: {OwnerName}");
                if (shop) E("Buy or sell");
                else if (CurrentMode == Mode.Work && Holds(JobType.Priest)) E("Blessing");
            }
            return Localization.instance.Localize(sb.ToString());
        }

    }
}
