using UnityEngine;

namespace Villagers
{
    // part of Villager, split out of Villager.cs unchanged: requests, and orders from the settlement panel and the companion wheel.
    public partial class Villager
    {
        // ---------- requests ----------

        internal void RequestNextRole(Player p)
        {
            if (!IsMine(p)) { p.Message(MessageHud.MessageType.Center, $"{VName} works for {OwnerName}"); return; }
            // Auto, Melee, Tank, Archer, Mage, Healer, then Auto again (no Auto when AutoRole is off).
            int raw = CombatRole.IsAuto(this) ? CombatRole.AutoValue : (int)CombatRole.Chosen(this);
            int next = raw + 1;
            if (next >= CombatRole.Count) next = VillagerConfig.AutoRole.Value ? CombatRole.AutoValue : 0;
            m_nview.InvokeRPC("VLG_SetRole", next);
            string name = next < 0 ? "Auto (picks from their gear)" : CombatRole.Name((CombatRole.Role)next);
            p.Message(MessageHud.MessageType.Center, $"{VName}: {name}");
        }

        private void RPC_SetRole(long sender, int role)
        {
            if (!m_nview.IsOwner()) return;
            int was = Zdo.GetInt(CombatRole.K_Role, CombatRole.AutoValue);
            Zdo.Set(CombatRole.K_Role, Mathf.Clamp(role, CombatRole.AutoValue, CombatRole.Count - 1)); // -1 = Auto
            if (role >= 0 && role != was) LoadKit(role); // the role's gear kit
            m_packDirty = true; // re-arm for the new role
            m_gearForce = true;
        }

        internal void RequestPatrol(string route) => m_nview.InvokeRPC("VLG_SetPatrol", route ?? "");

        /// <summary>A player picks the Bard's song: play it now, or queue it ("" with now false clears the queue).</summary>
        internal void RequestSong(string track, bool now) { if (IsValid) m_nview.InvokeRPC(BardJob.SongRpc, track ?? "", now); }

        private void RPC_SetPatrol(long sender, string route)
        {
            if (!m_nview.IsOwner()) return;
            Zdo.Set(Patrol.K_Route, route ?? "");
            Zdo.Set(Patrol.K_Next, 0);
        }

        internal void RequestNextShift(Player p)
        {
            if (!IsMine(p)) { p.Message(MessageHud.MessageType.Center, $"{VName} works for {OwnerName}"); return; }
            int next = ((int)Patrol.ShiftOf(this) + 1) % 3;
            m_nview.InvokeRPC("VLG_SetShift", next);
            p.Message(MessageHud.MessageType.Center, $"{VName}: {Patrol.ShiftName((Patrol.Shift)next)} shift");
        }

        private void RPC_SetShift(long sender, int shift)
        {
            if (!m_nview.IsOwner()) return;
            Zdo.Set(Patrol.K_Shift, Mathf.Clamp(shift, 0, 2));
        }

        internal void RequestRevive(string by) => m_nview.InvokeRPC("VLG_Revive", by ?? "someone");
        /// <summary>A Reviver's help: back up with this share of their health.</summary>
        internal void RequestRevive(string by, float share) => m_nview.InvokeRPC("VLG_ReviveAt", by ?? "someone", share);

        private void RPC_ReviveAt(long sender, string by, float share)
        {
            if (!m_nview.IsOwner()) return;
            KnockOut.Revive(this, by, Mathf.Clamp(share, 0f, 0.75f));
        }

        private void RPC_Revive(long sender, string by)
        {
            if (!m_nview.IsOwner()) return;
            KnockOut.Revive(this, by);
        }

        // ---------- orders from the settlement panel and the companion wheel ----------

        private void RPC_Command(long sender, int cmd, long uid, long id, Vector3 pos)
        {
            if (!m_nview.IsOwner()) return;
            m_social.Release();
            switch ((Orders.Cmd)cmd)
            {
                case Orders.Cmd.Gather:
                    Zdo.Set(Orders.K_GatherAt, Orders.Now);
                    Zdo.Set(Orders.K_GatherPos, pos);
                    m_brain.Reset();
                    break;
                default:
                    OnCommand((Orders.Cmd)cmd, new ZDOID(uid, (uint)id), pos);
                    break;
            }
        }

        /// <summary>The wheel's orders (attack what you point at, stop, drink a healing mead now).</summary>
        private void OnCommand(Orders.Cmd cmd, ZDOID target, Vector3 pos)
        {
            switch (cmd)
            {
                case Orders.Cmd.Attack:
                    Zdo.Set(Orders.K_BreakAt, 0L); // a new attack order ends a break-off
                    Zdo.Set(Orders.K_AttackUser, target.UserID);
                    Zdo.Set(Orders.K_AttackId, (long)target.ID);
                    Zdo.Set(Orders.K_AttackAt, Orders.Now);
                    m_combat.Nudge();
                    break;
                case Orders.Cmd.ClearAttack:
                    Zdo.Set(Orders.K_AttackAt, 0L);
                    m_combat.Nudge();
                    break;
                case Orders.Cmd.DrinkHeal:
                    m_food.DrinkHealingSoon();
                    break;
                case Orders.Cmd.BreakOff:
                    BreakOffFight();
                    break;
                case Orders.Cmd.GetReady: StartReady(Mathf.RoundToInt(pos.x)); break;
                // orders by pointing
                case Orders.Cmd.GoTo: Pointing.Receive(this, Pointing.Kind.Go, target, pos); break;
                case Orders.Cmd.Sit: Pointing.Receive(this, Pointing.Kind.Sit, target, pos); break;
                case Orders.Cmd.Store: Pointing.Receive(this, Pointing.Kind.Store, target, pos); break;
                case Orders.Cmd.Work: Pointing.Receive(this, Pointing.Kind.Work, target, pos); break;
                // "Do as I do": the same, but they follow you again when done
                case Orders.Cmd.CopyWork: Pointing.Receive(this, Pointing.Kind.Work, target, pos, true); break;
                case Orders.Cmd.CopyPick: Pointing.Receive(this, Pointing.Kind.Pick, target, pos, true); break;
            }
        }

        /// <summary>Changes the mode on the game that runs the villager (a pointing order, or G after one).</summary>
        internal void SetModeHere(Mode next)
        {
            if (!m_nview.IsOwner() || next == Mode.Wild || next == Mode.Work || Expedition.IsAway(this)) return;
            Zdo.Set(K_Mode, (int)next);
            if (next != Mode.Follow) CancelReady();
            LeaveJob();
            ApplyModeToAI();
        }

        /// <summary>Drop the fight and come back (the wheel's Break off, or G). Runs where the villager is run.</summary>
        internal void BreakOffFight()
        {
            if (!m_nview.IsOwner()) return;
            Zdo.Set(Orders.K_BreakAt, Orders.Now);
            Zdo.Set(Orders.K_AttackAt, 0L);
            m_combat.Nudge();
        }

        private void RPC_SetOrder(long sender, string key, int value)
        {
            if (!m_nview.IsOwner()) return;
            if (!Orders.Settable(key)) return;
            if (key == TraderBiomes.K_Biome) TraderBiomes.OnChange(Zdo); // takes effect the next day
            Zdo.Set(key, value);
            m_combat.Nudge();
        }

        /// <summary>Picks a fighting role outright (the wheel; U still steps through them).</summary>
        internal void RequestRole(Player p, CombatRole.Role r)
        {
            if (!IsMine(p)) return;
            m_nview.InvokeRPC("VLG_SetRole", (int)r);
        }

        /// <summary>Back to Auto, the role their gear suits.</summary>
        internal void RequestAutoRole(Player p)
        {
            if (!IsMine(p)) return;
            m_nview.InvokeRPC("VLG_SetRole", CombatRole.AutoValue);
        }

        internal bool OpenPackFor(Player p) => IsMine(p) && OpenPack(p);

        /// <summary>Picks one mode outright (the panel and the wheel; Shift+E still steps through them).</summary>
        internal void RequestMode(Player p, Mode next, bool quiet = false)
        {
            if (!IsMine(p) || CurrentMode == Mode.Wild || next == Mode.Wild || Expedition.Refuse(this, p)) return;
            if (next == CurrentMode)
            {
                // follow me, to one already following: out of the Tavern and with you round the settlement
                if (next == Mode.Follow && IsValid) m_nview.InvokeRPC(TownOffRpc);
                return;
            }
            Vector3 home = Vector3.zero;
            if (next == Mode.Work)
            {
                SettlementBanner banner = HasHome ? SettlementBanner.FindAtHome(HomePos) : null;
                if (banner == null || Vector3.Distance(banner.transform.position, transform.position) > banner.Range + 5f)
                    banner = SettlementBanner.FindCovering(transform.position);
                if (banner == null)
                {
                    if (!quiet) p.Message(MessageHud.MessageType.Center, $"{VName} needs to stand inside a settlement stone's area to work");
                    return;
                }
                home = banner.transform.position;
                // the settlement's tier sets how many may work there (hiring is never limited).
                if (Tiers.On)
                {
                    int tier = Tiers.Of(banner), cap = Tiers.WorkerCap(tier);
                    int working = 0;
                    foreach (Villager w in Tiers.Workers(banner)) if (w != this) working++;
                    if (working >= cap)
                    {
                        if (!quiet) p.Message(MessageHud.MessageType.Center, $"A {Tiers.Name(tier)} has work for {cap} villagers. Raise the settlement for more");
                        return;
                    }
                }
            }
            if (next == Mode.Follow && !CanLeadMore(p))
            {
                if (!quiet) p.Message(MessageHud.MessageType.Center, $"You already lead {VillagerConfig.MaxFollowers.Value} companions");
                return;
            }
            m_nview.InvokeRPC("VLG_SetMode", (int)next, home);
        }

        private string ModeLabel()
        {
            switch (CurrentMode)
            {
                case Mode.Follow: return "following";
                case Mode.Wait: return "waiting";
                case Mode.Work: return "working";
                default: return "wandering";
            }
        }

        public static string JobName(JobType j) => JobInfo.Of(j).Name;

        // the status shows at once on the game running the villager, and goes out to the other players at most
        // every 2 s (each change re-sent the villager's saved data to everyone, and villagers change status a lot).
        private string m_statusLocal;
        private bool m_statusPending;
        private float m_statusSyncAt;

        internal void SetStatus(string s)
        {
            s = s ?? "";
            if (!m_nview.IsOwner())
            {
                m_statusLocal = null; // run elsewhere now: theirs counts until we run it again
                if (Zdo.GetString(K_Status, "") != s) Zdo.Set(K_Status, s);
                return;
            }
            if (m_statusLocal == s) return;
            m_statusLocal = s;
            if (Time.time >= m_statusSyncAt) SyncStatus();
            else m_statusPending = true;
        }

        // simpler looks far from this PC's player (each PC decides for itself; nothing is sent).
        private float m_looksAt;
        private bool m_looksFar;
        private Animator m_anim;

        private void LooksTick()
        {
            if (Time.time < m_looksAt) return;
            m_looksAt = Time.time + (m_looksFar ? 4f : 1f) * UnityEngine.Random.Range(0.8f, 1.2f);
            float beyond = VillagerConfig.SimpleLooksBeyond.Value;
            Player me = Player.m_localPlayer;
            bool far = beyond > 0f && me != null && (me.transform.position - transform.position).sqrMagnitude > beyond * beyond;
            if (far == m_looksFar && !far) return;
            m_looksFar = far;
            try
            {
                if (m_anim == null) m_anim = GetComponentInChildren<Animator>();
                // Out of sight and far: the animation still runs (attacks still land), only the body isn't posed.
                if (m_anim != null) m_anim.cullingMode = far ? AnimatorCullingMode.CullUpdateTransforms : AnimatorCullingMode.AlwaysAnimate;
                // Far: capes hang still (looked at again each second, since changing gear makes new ones).
                foreach (Cloth c in GetComponentsInChildren<Cloth>(true)) if (c.enabled == far) c.enabled = !far;
                foreach (Behaviour b in GetComponentsInChildren<Behaviour>(true))
                    if (b != null && b.enabled == far && b.GetType().Name.StartsWith("MagicaCloth")) b.enabled = !far;
            }
            catch (System.Exception e) { VLog.Once("looks-lod", "Couldn't simplify a far villager's looks: " + e.Message); }
        }

        private void SyncStatus()
        {
            m_statusPending = false;
            m_statusSyncAt = Time.time + 2f;
            if (Zdo.GetString(K_Status, "") != m_statusLocal) Zdo.Set(K_Status, m_statusLocal);
        }
    }
}
