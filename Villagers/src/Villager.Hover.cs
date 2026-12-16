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
                RequestRevive(p.GetPlayerName());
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
            // Traders and repairers serve anyone who walks up, not only their owner.
            if (!alt && CurrentMode == Mode.Work && Job == JobType.Trader)
            {
                TraderShop.Open(this, p);
                return true;
            }
            if (!alt && CurrentMode == Mode.Work && Job == JobType.Steward) // 0.83.0: the steward repairs now
            {
                int fixedCount = RepairUtil.RepairInventory(p.GetInventory(), Center, Radius);
                p.Message(MessageHud.MessageType.Center, fixedCount > 0
                    ? $"{VName} repaired {fixedCount} item{(fixedCount == 1 ? "" : "s")}"
                    : $"{VName} found nothing they can repair here");
                return true;
            }
            if (!IsMine(p))
            {
                p.Message(MessageHud.MessageType.Center, $"{VName} works for {OwnerName}");
                return true;
            }
            if (alt)
            {
                RequestNextMode(p);
                return true;
            }
            return OpenPack(p);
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

        private void RequestNextMode(Player p)
        {
            Mode next = CurrentMode == Mode.Follow ? Mode.Wait : CurrentMode == Mode.Wait ? Mode.Work : Mode.Follow;
            Vector3 home = Vector3.zero;

            if (next == Mode.Work)
            {
                SettlementBanner banner = SettlementBanner.FindCovering(transform.position);
                if (banner == null)
                {
                    p.Message(MessageHud.MessageType.Center, $"{VName} needs to stand inside a settlement stone's area to work");
                    next = Mode.Follow;
                }
                else home = banner.transform.position;
            }
            if (next == Mode.Follow && !CanLeadMore(p))
            {
                p.Message(MessageHud.MessageType.Center, $"You already lead {VillagerConfig.MaxFollowers.Value} villagers");
                next = Mode.Wait;
            }

            m_nview.InvokeRPC("VLG_SetMode", (int)next, home);
            string msg = next == Mode.Follow ? "follows you"
                : next == Mode.Wait ? "waits here"
                : $"works at the settlement as {JobName(Job)}";
            p.Message(MessageHud.MessageType.Center, $"{VName} {msg}");
        }

        internal void RequestNextJob(Player p)
        {
            if (!IsMine(p) || CurrentMode == Mode.Wild) return;
            int next = ((int)Job + 1) % JobCount;
            while (!Offered(next)) next = (next + 1) % JobCount;
            m_nview.InvokeRPC("VLG_SetJob", next);
            string extra = CurrentMode == Mode.Work ? "" : " (starts when set to Work at a settlement stone)";
            p.Message(MessageHud.MessageType.Center, $"{VName} is now a {JobName((JobType)next)}{extra}");
        }

        /// <summary>Cycles the second (slot 2) or third (slot 3) job through none and the jobs that make things.</summary>
        internal void RequestExtraJob(Player p, int slot)
        {
            if (!IsMine(p) || CurrentMode == Mode.Wild) return;
            string key = slot == 3 ? K_Job3 : K_Job2;
            int cur = Zdo.GetInt(key, -1);
            JobType[] extras = JobScheduler.Extras;
            int idx = System.Array.IndexOf(extras, (JobType)cur);
            int next = cur < 0 || idx < 0 ? (int)extras[0] : (idx + 1 < extras.Length ? (int)extras[idx + 1] : -1);
            m_nview.InvokeRPC("VLG_SetExtraJob", slot, next);
            string which = slot == 3 ? "third" : "second";
            string extra = Extras(Job) ? "" : $" (only used while their main job is one that makes things, not {JobName(Job)})";
            p.Message(MessageHud.MessageType.Center, next < 0 ? $"{VName} has no {which} job" : $"{VName}'s {which} job: {JobName((JobType)next)}{extra}");
        }

        private static bool Extras(JobType j) => System.Array.IndexOf(JobScheduler.Extras, j) >= 0;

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
                v.TeleportTo(SpotBehind(pos, forward));
                CatchUpSprint.Start(v); // 0.111.0
                n++;
            }
            if (Net.IsServer) n += MoveUnloadedFollowers(playerId, pos, forward);
            if (n > 0) Net.Tell(playerId, $"{n} villager{(n == 1 ? "" : "s")} came to you");
        }

        internal static Vector3 SpotBehind(Vector3 pos, Vector3 forward)
        {
            Vector3 to = pos - forward * 2f + Random.insideUnitSphere * 1.5f;
            to.y = pos.y + 0.5f;
            return to;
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
                MoveZdo(z, SpotBehind(pos, forward));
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
            MoveUnloadedFollower(id, playerId, SpotBehind(pos, forward));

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
        private string RequestLines()
        {
            if (!VillagerConfig.VillagerRequests.Value || CurrentMode != Mode.Work) return "";
            var sb = new StringBuilder();
            foreach (VillagerRequest r in Requests.Of(this))
                sb.Append($"\n<color=#e8c070>Wants {r.Label} from the {VillagerRequest.WorkerName(r.Kind).ToLowerInvariant()}</color>");
            if (FillsRequests(out _))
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
                case JobType.Blacksmith: kind = RequestKind.Gear; return true;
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

            sb.Append($" <color=#bbbbbb>({ModeLabel()})</color>");
            if (IsDown)
            {
                sb.Append($"\n<color=#ff8080>Knocked out: {KnockOut.SecondsLeft(this):0} s left</color>");
                sb.Append("\n[<color=yellow><b>$KEY_Use</b></color>] Help up");
                return Localization.instance.Localize(sb.ToString());
            }
            if (CurrentMode == Mode.Work)
            {
                string status = Status;
                sb.Append($"\n{JobName(ActiveJob)}{(status.Length > 0 ? ": " + status : "")}");
                List<JobType> jobs = JobList;
                if (jobs.Count > 1) sb.Append($"\n<color=#bbbbbb>Jobs: {string.Join(", ", jobs.Select(JobName))}</color>");
            }
            if (Leveling.On) sb.Append($"\n{Leveling.Label(this, IsMine(Player.m_localPlayer))}"); // 0.20.0
            if (Traits.Of(this).Length > 0) sb.Append($"\n<color=#bbbbbb>{Traits.Names(this)}</color>"); // 0.59.0
            sb.Append($"\n{m_humanoid.GetHealth():0}/{m_humanoid.GetMaxHealth():0} health");
            sb.Append($"\nFood: {m_food.Describe()}");
            string stam = m_food.DescribeStamina();
            if (stam.Length > 0) sb.Append($"\n{stam}");
            if (CurrentMode == Mode.Work && VillagerConfig.Houses.Value) sb.Append($"\n{Houses.HomeLine(this)}");
            if (VillagerConfig.SmartCombat.Value) sb.Append($"\n{RoleLine()}");
            if (Stances.Applies(this)) sb.Append($"\nStance: {Stances.Name(Stances.Of(this))}"); // 0.30.0
            if (IsMine(Player.m_localPlayer)) sb.Append(TombReclaim.HoverLine(this)); // 0.32.0
            if (CurrentMode == Mode.Work && Job == JobType.Guard) sb.Append(Patrol.GuardLines(this));
            sb.Append(RequestLines()); // 0.29.0
            if (VillagerConfig.VillagerPanel.Value && IsMine(Player.m_localPlayer))
                sb.Append($"\n[<color=yellow><b>{VillagerConfig.VillagerPanelKey.Value}</b></color>] Villager panel"); // 0.33.0

            Player local = Player.m_localPlayer;
            bool serving = CurrentMode == Mode.Work && (Job == JobType.Trader || Job == JobType.Steward);
            if (serving)
                sb.Append(Job == JobType.Trader
                    ? "\n[<color=yellow><b>$KEY_Use</b></color>] Buy\nUse an item on them to sell it"
                    : "\n[<color=yellow><b>$KEY_Use</b></color>] Repair your gear");
            if (IsMine(local))
            {
                if (serving) sb.Append("\n<color=#bbbbbb>Their pack opens from the villager panel</color>");
                else sb.Append("\n[<color=yellow><b>$KEY_Use</b></color>] Open pack");
                sb.Append("\n[<color=yellow><b>$KEY_AltPlace + $KEY_Use</b></color>] Follow, wait or work");
                sb.Append($"\n[<color=yellow><b>{VillagerConfig.JobKey.Value}</b></color>] Change job");
                sb.Append($"\n[<color=yellow><b>{VillagerConfig.Job2Key.Value}</b></color>] / [<color=yellow><b>{VillagerConfig.Job3Key.Value}</b></color>] Second / third job");
                if (CurrentMode == Mode.Work && VillagerConfig.Houses.Value)
                    sb.Append($"\n[<color=yellow><b>{VillagerConfig.MoveKey.Value}</b></color>] Move to another bed");
                if (VillagerConfig.SmartCombat.Value)
                    sb.Append($"\n[<color=yellow><b>{VillagerConfig.RoleKey.Value}</b></color>] Change fighting role");
                if (Job == JobType.Guard)
                    sb.Append($"\n[<color=yellow><b>{VillagerConfig.PatrolKey.Value}</b></color>] Set patrol route, [<color=yellow><b>{VillagerConfig.ShiftKey.Value}</b></color>] Change shift");
            }
            else sb.Append($"\nWorks for {OwnerName}");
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
