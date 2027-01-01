using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Orders by pointing. Look at something and press the point key (V):
    /// - a creature: everyone with you goes after it (as the wheel's "Attack my target");
    /// - a chair, bench or throne: the nearest villager with you walks over and sits there until you call them;
    /// - a chest you may open: everyone with you walks over and puts in what they gathered (materials, trophies, fish),
    ///   keeping their gear, food, meads, ammo and coins;
    /// - the ground or a floor: everyone with you walks there, spread out a little, and waits.
    /// Look at one of your villagers and press it first to give the next order to that villager alone (for 15 s).
    /// "With you" is the same as on the wheel: followers, and your villagers waiting within WheelReach.
    /// A follower you sent somewhere waits there; G calls them back as a follower again.
    /// Idea from Offline Companions Reborn's point-to-command (MIT); our own code.
    /// </summary>
    internal static class Pointing
    {
        public enum Kind { None = 0, Go = 1, Sit = 2, Store = 3, Work = 4, Pick = 5 } // Work = chop or break; Pick

        public static readonly int K_Kind = "vlg_point_kind".GetStableHashCode();
        public static readonly int K_Pos = "vlg_point_pos".GetStableHashCode();
        public static readonly int K_U = "vlg_point_u".GetStableHashCode();
        public static readonly int K_I = "vlg_point_i".GetStableHashCode();
        public static readonly int K_At = "vlg_point_at".GetStableHashCode();       // ticks, when the order came
        public static readonly int K_There = "vlg_point_there".GetStableHashCode(); // got there (sitting now)
        public static readonly int K_WasFollowing = "vlg_point_follow".GetStableHashCode(); // G makes them a follower again
        public static readonly int K_ThenFollow = "vlg_point_then".GetStableHashCode();     // follow again when done
        public static readonly int K_Item = "vlg_point_item".GetStableHashCode();           // what the pickable gives

        /// <summary>Carrying out a pointing (or copying) order now.</summary>
        internal static bool Busy(Villager v) => v != null && v.IsValid && v.Zdo.GetInt(K_Kind, 0) != 0;

        private const float SelectSeconds = 15f;
        private static Villager s_selected;
        private static float s_selectedUntil;
        private static readonly RaycastHit[] s_hits = new RaycastHit[24];
        private static int s_mask;

        // ---------- your side: the key ----------

        /// <summary>Every frame from the plugin. blocked = a window, the wheel or the chat is open.</summary>
        public static void KeyTick(Player p, bool blocked)
        {
            if (blocked || !VillagerConfig.PointOrders.Value || !VillagerConfig.PointKey.Value.IsDown()) return;
            try { Press(p); }
            catch (Exception e) { VLog.Once("point", "Pointing failed: " + e.Message); }
        }

        private static void Say(Player p, string s) => p.Message(MessageHud.MessageType.Center, s);

        private static Villager Selected
        {
            get
            {
                if (s_selected != null && (!s_selected || !s_selected.IsValid || Time.time > s_selectedUntil)) s_selected = null;
                return s_selected;
            }
        }

        internal static bool Takes(Villager v, Player p) =>
            v && v.IsValid && v.IsMine(p) && (v.CurrentMode == Villager.Mode.Follow || v.CurrentMode == Villager.Mode.Wait);

        private static void Press(Player p)
        {
            // Your own villager under the crosshair: pick them for the next order.
            Villager hover = Villager.FromHover(p);
            if (hover != null && hover.IsMine(p))
            {
                Select(p, hover);
                return;
            }

            if (!Aim(p, out RaycastHit hit)) { Say(p, "Nothing to point at within reach"); return; }
            Collider col = hit.collider;
            Villager vill = col.GetComponentInParent<Villager>();
            if (vill != null)
            {
                if (vill.IsMine(p)) Select(p, vill);
                else Say(p, $"{vill.VName} isn't yours to order");
                return;
            }

            // a door: close it to villagers, or open it to them again (no villagers needed for this).
            Door door = col.GetComponentInParent<Door>();
            if (door != null && VillagerConfig.DoorKeepOut.Value) { KeepOut.Toggle(p, door); return; }

            Villager one = Selected;
            List<Villager> group = one != null ? new List<Villager> { one } : CompanionWheel.Companions(p);
            group = group.Where(v => Takes(v, p)).ToList();
            if (group.Count == 0)
            {
                Say(p, one != null ? $"{one.VName} isn't with you" : "Nobody with you");
                return;
            }

            Character c = col.GetComponentInParent<Character>();
            if (c != null)
            {
                if (c is Player || c.IsDead()) { Say(p, "Nothing to point at"); return; }
                if (c.IsTamed()) { Say(p, "That one is tame"); return; }
                Attack(p, group, c);
                return;
            }
            Chair chair = col.GetComponentInParent<Chair>();
            if (chair != null) { Sit(p, group, one, chair); return; }
            Container chest = col.GetComponentInParent<Container>();
            if (chest != null) { Store(p, group, chest); return; }
            Component work = Workable(col); // a tree, log, stump, rock or ore vein
            if (work != null) { Work(p, group, one, work); return; }
            if (hit.normal.y < 0.5f) { Say(p, "Point at the ground"); return; }
            GoTo(p, group, hit.point);
        }

        private static void Select(Player p, Villager v)
        {
            if (Selected == v) { s_selected = null; Say(p, "Unpicked"); return; }
            if (!Takes(v, p)) { Say(p, $"{v.VName} isn't with you"); return; }
            s_selected = v;
            s_selectedUntil = Time.time + SelectSeconds;
            Say(p, $"{v.VName} picked. Point, press {VillagerConfig.PointKey.Value}");
        }

        /// <summary>What the crosshair is on, within PointRange, skipping you.</summary>
        internal static bool Aim(Player p, out RaycastHit best)
        {
            best = default;
            Transform cam = GameCamera.instance != null ? GameCamera.instance.transform : null;
            if (cam == null) return false;
            if (s_mask == 0)
                s_mask = Mover.SolidMask | LayerMask.GetMask("character", "character_net", "character_noenv", "hitbox", "piece_nonsolid", "item");
            float range = Mathf.Max(2f, VillagerConfig.PointRange.Value) + Vector3.Distance(cam.position, p.transform.position);
            int n = Physics.RaycastNonAlloc(cam.position, cam.forward, s_hits, range, s_mask, QueryTriggerInteraction.Ignore);
            float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = s_hits[i];
                if (h.collider == null || h.distance >= bestD) continue;
                if (h.collider.GetComponentInParent<Player>() == p) continue;
                best = h;
                bestD = h.distance;
            }
            return bestD < float.MaxValue;
        }

        internal static ZDOID IdOf(Component c)
        {
            ZNetView nv = c != null ? c.GetComponentInParent<ZNetView>() : null;
            return nv != null && nv.IsValid() ? nv.GetZDO().m_uid : ZDOID.None;
        }

        internal static void Attack(Player p, List<Villager> group, Character c)
        {
            ZDOID id = IdOf(c);
            if (id.IsNone()) return;
            string name = Localization.instance.Localize(c.m_name);
            int n = group.Count(v => Orders.Send(p, v, Orders.Cmd.Attack, Vector3.zero, id));
            Say(p, n == 1 ? $"{group[0].VName} attacks {name}" : $"{n} attack {name}");
        }

        internal static void Sit(Player p, List<Villager> group, Villager one, Chair chair)
        {
            ZDOID id = IdOf(chair);
            if (id.IsNone()) return;
            Villager v = one ?? group.Where(x => !(x.m_pose != null && x.m_pose.On == chair))
                                     .OrderBy(x => Vector3.Distance(x.transform.position, chair.transform.position)).FirstOrDefault();
            if (v == null) { Say(p, "Seat taken"); return; }
            if (Orders.Send(p, v, Orders.Cmd.Sit, chair.transform.position, id)) Say(p, $"{v.VName} sits there");
        }

        internal static void Store(Player p, List<Villager> group, Container chest)
        {
            if (!ChestUtil.IsUsableChest(chest) || !chest.CheckAccess(p.GetPlayerID()) || !PrivateArea.CheckAccess(chest.transform.position, 0f, true, false))
            {
                Say(p, "Chest is private, open or warded");
                return;
            }
            ZDOID id = IdOf(chest);
            if (id.IsNone()) return;
            int n = group.Count(v => Orders.Send(p, v, Orders.Cmd.Store, chest.transform.position, id));
            Say(p, n == 1 ? $"{group[0].VName} stores their load" : $"{n} store their load");
        }

        // ---------- chop or break what you point at ----------

        /// <summary>A tree, felled log, stump, rock, ore vein or other breakable thing of the world (not something built).</summary>
        internal static Component Workable(Collider col)
        {
            if (col == null || col.GetComponentInParent<Piece>() != null) return null;
            Component c = col.GetComponentInParent<TreeBase>();
            if (!c) c = col.GetComponentInParent<TreeLog>();
            if (!c) c = col.GetComponentInParent<MineRock5>();
            if (!c) c = col.GetComponentInParent<MineRock>();
            if (!c) c = col.GetComponentInParent<Destructible>();
            if (!c) return null;
            ZNetView nv = c.GetComponentInParent<ZNetView>();
            return nv != null && nv.IsValid() ? c : null;
        }

        /// <summary>True for things an axe works on; the rest take a pickaxe.</summary>
        internal static bool Chopped(Component c)
        {
            if (c is TreeBase || c is TreeLog) return true;
            if (c is Destructible d)
            {
                if (d.m_destructibleType == DestructibleType.Tree) return true;
                return d.m_damages.m_chop != HitData.DamageModifier.Immune && d.m_damages.m_pickaxe == HitData.DamageModifier.Immune;
            }
            return false;
        }

        internal static int TierOf(Component c)
        {
            switch (c)
            {
                case TreeBase t: return t.m_minToolTier;
                case TreeLog l: return l.m_minToolTier;
                case MineRock5 r5: return r5.m_minToolTier;
                case MineRock r: return r.m_minToolTier;
                case Destructible d: return d.m_minToolTier;
                default: return 0;
            }
        }

        internal static void Work(Player p, List<Villager> group, Villager one, Component target)
        {
            Vector3 at = target.transform.position;
            if (Wards.Blocks(at, p.GetPlayerID())) { Say(p, "Warded"); return; }
            ZDOID id = IdOf(target);
            if (id.IsNone()) return;
            string what = Chopped(target) ? "chop" : "break";
            int most = Mathf.Max(1, VillagerConfig.PointWorkers.Value);
            IEnumerable<Villager> who = one != null ? group
                : group.OrderBy(x => Vector3.Distance(x.transform.position, at)).Take(most);
            var sent = who.Where(v => Orders.Send(p, v, Orders.Cmd.Work, at, id)).ToList();
            if (sent.Count == 0) return;
            Say(p, sent.Count == 1 ? $"{sent[0].VName} goes to {what} that" : $"{sent.Count} villagers go to {what} that");
        }

        internal static void GoTo(Player p, List<Villager> group, Vector3 spot)
        {
            int n = 0;
            foreach (Villager v in group)
            {
                float a = n * 2.4f;
                Vector3 to = group.Count == 1 ? spot : spot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (1.2f + 0.35f * n);
                if (Orders.Send(p, v, Orders.Cmd.GoTo, to, ZDOID.None)) n++;
            }
            Say(p, n == 1 ? $"{group[0].VName} goes there" : $"{n} go there");
        }

        // ---------- the villager's side (the game that runs it) ----------

        /// <summary>A pointing order arrived (Villager.OnCommand).</summary>
        internal static void Receive(Villager v, Kind kind, ZDOID target, Vector3 pos, bool thenFollow = false)
        {
            if (!v.IsRunHere || (v.CurrentMode != Villager.Mode.Follow && v.CurrentMode != Villager.Mode.Wait)) return;
            if (thenFollow && (v.CurrentMode != Villager.Mode.Follow || Busy(v))) return; // copying is for free followers only
            v.Zdo.Set(K_ThenFollow, thenFollow);
            v.Zdo.Set(K_Item, "");
            ReleaseSeat(v);
            ZDO z = v.Zdo;
            z.Set(K_Kind, (int)kind);
            z.Set(K_Pos, pos);
            z.Set(K_U, target.UserID);
            z.Set(K_I, (long)target.ID);
            z.Set(K_At, Orders.Now);
            z.Set(K_There, false);
            z.Set(Orders.K_GatherAt, 0L);   // a newer order than "gather around me"
            if (v.CurrentMode == Villager.Mode.Follow)
            {
                z.Set(K_WasFollowing, true);
                v.SetModeHere(Villager.Mode.Wait);
            }
            v.m_brain.Reset();
        }

        /// <summary>Drops any pointing order (a new mode, or called back). Runs where the villager is run.</summary>
        internal static void Forget(Villager v)
        {
            if (v == null || !v.IsRunHere) return;
            BuildWork.Forget(v); // and off a building site
            ReleaseSeat(v);
            if (v.Zdo.GetInt(K_Kind, 0) != 0) v.Zdo.Set(K_Kind, 0);
            if (v.Zdo.GetBool(K_WasFollowing, false)) v.Zdo.Set(K_WasFollowing, false);
        }

        /// <summary>True for a villager you sent somewhere from following; G makes them a follower again.</summary>
        internal static bool SentFromFollowing(Villager v) => v != null && v.IsValid && v.Zdo.GetBool(K_WasFollowing, false);

        private static void ReleaseSeat(Villager v)
        {
            if (v.m_pose != null && v.m_pose.Active && v.m_pose.On is Chair) v.m_pose.Release(true);
        }

        private static void Done(Villager v, string status)
        {
            if (v.Zdo.GetInt(K_Kind, 0) == (int)Kind.Work) v.EquipBest(); // weapon back in hand
            v.Zdo.Set(K_Kind, 0);
            if (v.Zdo.GetBool(K_ThenFollow, false)) // copying you: back to following
            {
                v.Zdo.Set(K_ThenFollow, false);
                if (v.Zdo.GetBool(K_WasFollowing, false))
                {
                    v.Zdo.Set(K_WasFollowing, false);
                    v.SetModeHere(Villager.Mode.Follow);
                    v.SetStatus("following you");
                    return;
                }
            }
            v.StopMoving();
            v.m_ai.SetPatrolPoint();   // wait here
            v.SetStatus(status);
        }

        private static T Find<T>(Villager v) where T : Component =>
            Net.Find<T>(new ZDOID(v.Zdo.GetLong(K_U, 0L), (uint)v.Zdo.GetLong(K_I, 0L)));

        /// <summary>From the orders layer while the villager waits. True while a pointing order is being carried out.</summary>
        internal static bool Tick(Villager v, float dt)
        {
            Kind kind = (Kind)v.Zdo.GetInt(K_Kind, 0);
            if (kind == Kind.None) return false;
            bool there = v.Zdo.GetBool(K_There, false);
            if (!there && Orders.SecondsSince(v.Zdo.GetLong(K_At, 0L)) > Mathf.Max(10f, VillagerConfig.PointGiveUpSeconds.Value))
            {
                Done(v, "couldn't get where you pointed");
                return false;
            }
            switch (kind)
            {
                case Kind.Go:
                {
                    Vector3 to = v.Zdo.GetVec3(K_Pos, v.transform.position);
                    if (v.m_mover.KeptOut) { Done(v, "a door closed to villagers is in the way"); return false; }
                    if (v.MoveTo(to, 1.2f, dt)) Done(v, "waiting where you pointed");
                    else v.SetStatus("going where you pointed");
                    return true;
                }
                case Kind.Sit:
                {
                    Chair chair = Find<Chair>(v);
                    if (chair == null) { Done(v, "the seat you pointed at is gone"); return false; }
                    if (Pose.Taken(chair, v)) { Done(v, "somebody else sits there"); return false; }
                    // Got up (a fight, or pushed off): walk back first rather than snap onto the seat.
                    if (there && !(v.m_pose.Active && v.m_pose.On == chair) && Vector3.Distance(v.transform.position, chair.transform.position) > 2.5f)
                    {
                        there = false;
                        v.Zdo.Set(K_There, false);
                        v.Zdo.Set(K_At, Orders.Now);
                    }
                    if (!there)
                    {
                        Vector3 seat = chair.transform.position;
                        if (Vector3.Distance(v.transform.position, seat) > 1.6f || !Mover.SameFloor(v.transform.position, seat))
                        {
                            if (v.m_mover.KeptOut) { Done(v, "a door closed to villagers is in the way"); return false; }
                            v.MoveTo(seat, 1.0f, dt);
                            v.SetStatus("going to sit where you pointed");
                            return true;
                        }
                        v.StopMoving();
                        v.Zdo.Set(K_There, true);
                    }
                    if (!v.m_pose.HoldChair(chair)) { Done(v, "couldn't sit there"); return false; }
                    v.SetStatus("sitting where you pointed");
                    return true;
                }
                case Kind.Work: return WorkTick(v, dt);
                case Kind.Pick: return PickTick(v, dt);
                case Kind.Store:
                {
                    Container chest = Find<Container>(v);
                    if (chest == null) { Done(v, "the chest you pointed at is gone"); return false; }
                    if (!v.PackReady) { v.StopMoving(); v.SetStatus("waiting for my pack"); return true; }
                    if (Vector3.Distance(v.transform.position, chest.transform.position) < 8f) ChestUtil.Prepare(chest); // settled on arrival
                    if (ChestWalk.InReach(v.transform.position, chest)) v.StopMoving();
                    else if (!v.MoveTo(chest.transform.position, 2f, dt)) { v.SetStatus("taking what I gathered to the chest"); return true; }
                    if (!ChestUtil.IsUsableChest(chest)) { Done(v, "couldn't use the chest (it's open or private)"); return false; }
                    if (!ChestUtil.Claim(chest)) { v.StopMoving(); v.SetStatus("waiting for the chest"); return true; } // another game had it last
                    int n = ChestUtil.Deposit(chest, v.Pack, Haul, (prefab, k) => WorkLog.Stored(v, prefab, k));
                    Done(v, n > 0 ? $"put {n} things in the chest you pointed at" : "had nothing to put in that chest");
                    return false;
                }
            }
            v.Zdo.Set(K_Kind, 0);
            return false;
        }

        /// <summary>What a worker's last look round found, kept for half a second: the order runs every time they think.</summary>
        private sealed class Look
        {
            public ItemDrop Drop;                      // what they're walking to
            public Component Target;                   // the tree or rock the rest is about
            public Vector3 Part;                       // its part nearest to them
            public float DropUntil, PartUntil, ToolUntil;
        }
        private const float LookEvery = 0.5f;
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Villager, Look> s_looks =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Villager, Look>();
        private static Look LookOf(Villager v) => s_looks.GetValue(v, _ => new Look());

        /// <summary>Still lying there, and looked for a moment ago.</summary>
        private static bool Fresh(Look l) => Time.time < l.DropUntil && l.Drop && ItemUtil.Loose(l.Drop);

        /// <summary>
        /// Chop or break what you pointed at. The villager takes the right tool from their pack (axe or pickaxe, of
        /// the tier the thing needs), walks up and swings until it's gone, then carries on with what it left behind within
        /// PointWorkArea (a tree's logs and stump, a rock's pieces), then picks up what dropped there.
        /// </summary>
        private static bool WorkTick(Villager v, float dt)
        {
            Component target = FindWorkTarget(v);
            Vector3 area = v.Zdo.GetVec3(K_Pos, v.transform.position);
            Look look = LookOf(v);
            if (target == null && !Fresh(look))
            {
                target = Leftover(v, area);
                if (target != null)
                {
                    ZDOID id = IdOf(target);
                    v.Zdo.Set(K_U, id.UserID);
                    v.Zdo.Set(K_I, (long)id.ID);
                    v.Zdo.Set(K_There, false);
                    v.Zdo.Set(K_At, Orders.Now);
                }
            }
            if (target == null)
            {
                if (VillagerConfig.PointPickup.Value && !v.PackNearlyFull())
                {
                    if (!Fresh(look))
                    {
                        look.Drop = Scan.Nearest<ItemDrop>(area, VillagerConfig.PointWorkArea.Value, v.transform.position,
                            d => ItemUtil.Loose(d) && Haul(d.m_itemData), out _);
                        look.DropUntil = Time.time + LookEvery;
                    }
                    ItemDrop drop = look.Drop;
                    if (drop != null)
                    {
                        v.Zdo.Set(K_At, Orders.Now);
                        v.SetStatus("picking up what dropped");
                        v.PickUpAround(d => Haul(d.m_itemData));
                        if (v.MoveTo(drop.transform.position, 1.3f, dt)) v.TryPickup(drop);
                        return true;
                    }
                }
                Done(v, "done with what you pointed at");
                return false;
            }

            bool chop = Chopped(target);
            int tier = TierOf(target);
            if (look.Target != target) { look.Target = target; look.PartUntil = look.ToolUntil = 0f; }
            if (Time.time >= look.ToolUntil)
            {
                look.ToolUntil = Time.time + LookEvery;
                bool have = v.EquipTool(it =>
                {
                    float dmg = chop ? it.m_shared.m_damages.m_chop : it.m_shared.m_damages.m_pickaxe;
                    return dmg > 0f && it.m_shared.m_toolTier >= tier ? dmg + it.m_shared.m_toolTier : 0f;
                });
                if (!have) { Done(v, chop ? $"needs an axe of tier {tier} or better for that" : $"needs a pickaxe of tier {tier} or better for that"); return false; }
            }

            if (Time.time >= look.PartUntil) { look.PartUntil = Time.time + LookEvery; look.Part = ClosestPart(target, v.transform.position); }
            Vector3 p = look.Part;
            if (!v.MoveTo(p, v.Reach(), dt))
            {
                v.SetStatus(chop ? "going to chop what you pointed at" : "going to break what you pointed at");
                return true;
            }
            v.StopMoving();
            if (!v.Zdo.GetBool(K_There, false)) v.Zdo.Set(K_There, true);
            bool power = chop && (target is TreeLog && p.y < v.transform.position.y + 0.6f
                                  || target is Destructible d && d.m_destructibleType == DestructibleType.Tree);
            if (v.SwingAt(p, power)) Leveling.Work(v, 0.5f);
            v.SetStatus(chop ? "chopping what you pointed at" : "breaking what you pointed at");
            return true;
        }

        /// <summary>Pick the pickable they were sent to, then pick up what it dropped.</summary>
        private static bool PickTick(Villager v, float dt)
        {
            string item = v.Zdo.GetString(K_Item, "");
            Vector3 at = v.Zdo.GetVec3(K_Pos, v.transform.position);
            if (!v.Zdo.GetBool(K_There, false))
            {
                Pickable pk = Find<Pickable>(v);
                if (pk == null || pk.m_picked || !pk.m_nview || !pk.m_nview.IsValid()) { Done(v, "somebody picked it first"); return false; }
                Collider col = pk.GetComponentInChildren<Collider>();
                Vector3 spot = col != null ? col.ClosestPointOnBounds(v.transform.position) : pk.transform.position;
                if (!v.MoveTo(spot, 1.8f, dt)) { v.SetStatus("going to pick that"); return true; }
                v.StopMoving();
                if (pk.m_itemPrefab != null) v.Zdo.Set(K_Item, pk.m_itemPrefab.name);
                WardIsLove.Pick(v, pk, out bool stopped);
                if (stopped) { Done(v, "couldn't pick that"); return false; }
                v.Zdo.Set(K_There, true);
                v.Zdo.Set(K_At, Orders.Now);
                return true;
            }
            if (!string.IsNullOrEmpty(item) && !v.PackNearlyFull())
            {
                Look look = LookOf(v);
                if (!Fresh(look) || ItemUtil.PrefabName(look.Drop) != item)
                {
                    look.Drop = Scan.Nearest<ItemDrop>(at, 4f, v.transform.position,
                        d => ItemUtil.Loose(d) && ItemUtil.PrefabName(d) == item, out _);
                    look.DropUntil = Time.time + LookEvery;
                }
                ItemDrop drop = look.Drop;
                if (drop != null && Orders.SecondsSince(v.Zdo.GetLong(K_At, 0L)) < 15f)
                {
                    v.SetStatus("picking up what dropped");
                    v.PickUpAround(d => ItemUtil.PrefabName(d) == item);
                    if (v.MoveTo(drop.transform.position, 1.3f, dt)) v.TryPickup(drop);
                    return true;
                }
            }
            if (Orders.SecondsSince(v.Zdo.GetLong(K_At, 0L)) < 1.5f) return true; // give the drop a moment to appear
            Done(v, "picked it");
            return false;
        }

        private static Component FindWorkTarget(Villager v)
        {
            var id = new ZDOID(v.Zdo.GetLong(K_U, 0L), (uint)v.Zdo.GetLong(K_I, 0L));
            GameObject go = Net.Find(id);
            if (!go) return null;
            Collider col = go.GetComponentInChildren<Collider>();
            return col != null ? Workable(col) : null;
        }

        /// <summary>What a felled tree or a broken rock left within the work area: logs, a stump, rock pieces.</summary>
        private static Component Leftover(Villager v, Vector3 area)
        {
            float r = VillagerConfig.PointWorkArea.Value;
            Vector3 me = v.transform.position;
            Component best = null;
            float bestD = float.MaxValue;
            void Take(Component c)
            {
                if (c == null) return;
                ZNetView nv = c.GetComponentInParent<ZNetView>();
                if (nv == null || !nv.IsValid() || c.GetComponentInParent<Piece>() != null) return;
                float d = Vector3.Distance(me, c.transform.position);
                if (d < bestD) { bestD = d; best = c; }
            }
            foreach (Collider col in Scan.Around(area, r))
            {
                TreeLog log = col.GetComponentInParent<TreeLog>();
                if (log != null) { Take(log); continue; }
                Destructible stump = col.GetComponentInParent<Destructible>();
                if (stump != null && stump.m_destructibleType == DestructibleType.Tree) { Take(stump); continue; }
                MineRock5 piece = col.GetComponentInParent<MineRock5>();
                if (piece != null) Take(piece);
            }
            return best;
        }

        private static Vector3 ClosestPart(Component target, Vector3 from)
        {
            Vector3 best = target.transform.position;
            float bestD = float.MaxValue;
            foreach (Collider c in target.GetComponentsInChildren<Collider>())
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                Vector3 p = c.ClosestPointOnBounds(from);
                float d = (p - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        /// <summary>What a villager hands over at a chest you point at: gathered things, never what they use.</summary>
        internal static bool Haul(ItemDrop.ItemData it)
        {
            if (it == null || it.m_equipped) return false;
            if (ItemUtil.PrefabName(it) == "Coins") return false;
            if (EirStaffs.TierOf(it) > 0) return false;
            ItemDrop.ItemData.ItemType t = it.m_shared.m_itemType;
            return t == ItemDrop.ItemData.ItemType.Material || t == ItemDrop.ItemData.ItemType.Trophy
                || t == ItemDrop.ItemData.ItemType.Misc || t == ItemDrop.ItemData.ItemType.Fish;
        }

        /// <summary>For WorldReset.</summary>
        public static void ResetWorld() { s_selected = null; s_mask = 0; }
    }
}
