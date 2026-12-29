using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// A ship's course: the order a player gave, saved on the ship. Whichever game runs the ship steers by it (ShipSteering),
    /// as long as the companion it names is at the helm (HelmPost). The order goes to every game, and only the one running the
    /// ship writes it down; the player's game sends it again until it shows on the ship.
    /// </summary>
    internal static class ShipCourse
    {
        private const string Rpc = "VLG_Helm";
        private const int OpCourse = 1, OpSail = 2, OpLeave = 3, OpRoute = 4;

        // on the ship
        private static readonly int K_By = "vlg_helm_by".GetStableHashCode();        // the companion's lasting id; 0: no course
        private static readonly int K_For = "vlg_helm_for".GetStableHashCode();      // the player whose order it is
        private static readonly int K_Head = "vlg_helm_head".GetStableHashCode();    // the heading
        private static readonly int K_Sail = "vlg_helm_sail".GetStableHashCode();    // the most sail (HelmRules.Stop to Full)
        private static readonly int K_Stamp = "vlg_helm_stamp".GetStableHashCode();  // the last order dealt with, taken or refused
        private static readonly int K_Route = "vlg_helm_route".GetStableHashCode();  // the way to a pin; empty: only a heading
        private static readonly int K_RouteAt = "vlg_helm_routeat".GetStableHashCode(); // changes with every new way
        private static readonly int K_To = "vlg_helm_to".GetStableHashCode();        // the pin's name
        private static readonly int K_Blocks = "vlg_helm_blocks".GetStableHashCode(); // times something not on the map barred the way
        private static readonly int K_BlockAt = "vlg_helm_blockat".GetStableHashCode(); // where, the last time; it waits for a new way
        private static readonly int K_Barred = "vlg_helm_barred".GetStableHashCode();
        // on the companion, set by the game that runs them
        private static readonly int K_AtHelm = "vlg_at_helm".GetStableHashCode();

        public static bool On => VillagerConfig.CompanionsSteer != null && VillagerConfig.CompanionsSteer.Value && VillagerConfig.FollowOnShips.Value;

        public static ZDO ZdoOf(Ship ship) => ship != null && ship.m_nview != null && ship.m_nview.IsValid() ? ship.m_nview.GetZDO() : null;
        public static bool Has(ZDO z) => z != null && z.GetLong(K_By, 0L) != 0L;
        public static long By(ZDO z) => z.GetLong(K_By, 0L);
        public static long For(ZDO z) => z.GetLong(K_For, 0L);
        public static float Head(ZDO z) => z.GetFloat(K_Head, 0f);
        public static int Most(ZDO z) => z.GetInt(K_Sail, HelmRules.Full);
        public static long Stamp(ZDO z) => z.GetLong(K_Stamp, 0L);

        public static long RouteAt(ZDO z) => z.GetLong(K_RouteAt, 0L); // 0: no route
        public static string To(ZDO z) => z.GetString(K_To, "");
        public static int Blocks(ZDO z) => z.GetInt(K_Blocks, 0);
        public static Vector3 BlockAt(ZDO z) => z.GetVec3(K_BlockAt, Vector3.zero);
        /// <summary>Something bars the way: she waits for the player's game to plan another.</summary>
        public static bool Barred(ZDO z) => z.GetBool(K_Barred, false);

        /// <summary>The way she's to go, or null when there's none or it can't be read.</summary>
        public static List<SeaPoint> Route(ZDO z) => RouteAt(z) == 0L ? null : Unpack(z.GetByteArray(K_Route, null));

        private const int MostPoints = 400;

        internal static byte[] Pack(List<SeaPoint> route)
        {
            var pkg = new ZPackage();
            pkg.Write(route.Count);
            foreach (SeaPoint q in route) { pkg.Write(q.X); pkg.Write(q.Z); pkg.Write((int)q.Room); }
            return pkg.GetArray();
        }

        internal static List<SeaPoint> Unpack(byte[] data)
        {
            if (data == null || data.Length < 4 || data.Length > 4 + MostPoints * 12) return null;
            try
            {
                var pkg = new ZPackage(data);
                int n = pkg.ReadInt();
                if (n < 1 || n > MostPoints) return null;
                var route = new List<SeaPoint>(n);
                for (int i = 0; i < n; i++)
                {
                    var q = new SeaPoint(pkg.ReadSingle(), pkg.ReadSingle(), (byte)Mathf.Clamp(pkg.ReadInt(), 0, 6));
                    if (!(Mathf.Abs(q.X) < 20000f && Mathf.Abs(q.Z) < 20000f)) return null; // not a number, too
                    route.Add(q);
                }
                return route;
            }
            catch { return null; }
        }

        public static float Heading(Vector3 dir) => HelmRules.Wrap(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);

        /// <summary>A player has the rudder.</summary>
        public static bool PlayerSteers(Ship ship) => ship != null && ship.m_shipControlls != null && ship.m_shipControlls.HaveValidUser();

        // ---------- the companion's side ----------

        /// <summary>This villager is the one to be at this ship's helm.</summary>
        public static bool Wants(Ship ship, Villager v)
        {
            if (!On || v == null || !v.IsValid) return false;
            ZDO z = ZdoOf(ship);
            if (!Has(z) || For(z) != v.OwnerId || PlayerSteers(ship)) return false;
            return By(z) == Bonds.Id(v);
        }

        public static bool Flag(Villager v) => v != null && v.IsValid && v.Zdo.GetBool(K_AtHelm, false);

        public static void SetFlag(Villager v, bool on)
        {
            if (v != null && v.IsValid && v.IsRunHere && Flag(v) != on) v.Zdo.Set(K_AtHelm, on);
        }

        /// <summary>The ship this villager is steering now, on any game that shows both; otherwise null.</summary>
        public static Ship SteeredBy(Villager v)
        {
            if (!Flag(v)) return null;
            foreach (IMonoUpdater u in Ship.Instances)
                if (u is Ship ship && ship && AtHelm(ship, v) && By(ZdoOf(ship)) == v.Zdo.GetLong(TombReclaim.K_Uid, 0L)) return ship;
            return null;
        }

        /// <summary>At this ship's helm, as far as this game can see. One run by another game may lag behind a fast ship a little.</summary>
        public static bool AtHelm(Ship ship, Villager v)
        {
            Transform helm = ship.m_shipControlls != null ? ship.m_shipControlls.m_attachPoint : null;
            return helm != null && Flag(v) && !v.IsDown && Has(ZdoOf(ship)) && (v.transform.position - helm.position).sqrMagnitude < 36f;
        }

        /// <summary>Could steer for this player: theirs, following them, up, and on this ship.</summary>
        public static bool CanSteer(Ship ship, Villager v, long playerId) =>
            v != null && v.IsValid && v.OwnerId == playerId && v.CurrentMode == Villager.Mode.Follow && !v.IsDown
            && (v.transform.position - ship.transform.position).sqrMagnitude < 400f;

        /// <summary>The best helmsman of this player's companions near the ship, or null.</summary>
        public static Villager Pick(Ship ship, long playerId, bool aboardOnly)
        {
            Villager best = null;
            int bestRank = int.MaxValue;
            foreach (Villager v in Villager.Instances)
            {
                if (!CanSteer(ship, v, playerId) || v.Zdo.GetLong(TombReclaim.K_Uid, 0L) == 0L) continue;
                int rank = CourseRules.HelmRank((int)CombatRole.Effective(v));
                if (rank >= bestRank || (aboardOnly && Pose.ShipUnder(v.transform.position) != ship)) continue;
                best = v;
                bestRank = rank;
            }
            return best;
        }

        /// <summary>Who takes an order: the one looked at, else the one at the helm already, else the best aboard, else the best close by.</summary>
        public static Villager Choose(Ship ship, long playerId, Villager aimed)
        {
            if (CanSteer(ship, aimed, playerId)) return aimed;
            ZDO z = ZdoOf(ship);
            Villager now = Has(z) && For(z) == playerId ? Bonds.Find(By(z)) : null;
            return CanSteer(ship, now, playerId) ? now : Pick(ship, playerId, true) ?? Pick(ship, playerId, false);
        }

        // ---------- the order ----------

        private class Pending { public ZDOID Ship; public long Stamp; public int Op, Most, Sends; public float Heading, SentAt; public long By; public byte[] Route = new byte[0]; public string To = ""; }
        private static Pending s_pending;

        internal static void ResetWorld() { s_pending = null; }

        public static void Register() => ZRoutedRpc.instance.Register<ZPackage>(Rpc, RPC_Helm);

        /// <summary>Letting go of the rudder yourself, before the order: that message then gets there first.</summary>
        private static void LetGo(Player p, Ship ship)
        {
            if (p.GetDoodadController() is ShipControlls c && c == ship.m_shipControlls) p.StopDoodadControl();
        }

        /// <summary>Along this way to a pin.</summary>
        public static void Sail(Player p, Ship ship, Villager who, List<SeaPoint> route, string to, int most)
        {
            LetGo(p, ship);
            Send(p, ship, new Pending { Op = OpRoute, Most = most, By = who.Zdo.GetLong(TombReclaim.K_Uid, 0L), Route = Pack(route), To = to ?? "" });
        }

        public static void HoldCourse(Player p, Ship ship, Villager who, float heading, int most)
        {
            LetGo(p, ship);
            Send(p, ship, OpCourse, HelmRules.Wrap(heading), most, who.Zdo.GetLong(TombReclaim.K_Uid, 0L));
        }

        public static void SetSail(Player p, Ship ship, int most) => Send(p, ship, OpSail, 0f, most, 0L);
        public static void Leave(Player p, Ship ship) => Send(p, ship, OpLeave, 0f, 0, 0L);

        private static void Send(Player p, Ship ship, int op, float heading, int most, long by) =>
            Send(p, ship, new Pending { Op = op, Heading = heading, Most = most, By = by });

        private static void Send(Player p, Ship ship, Pending o)
        {
            ZDO z = ZdoOf(ship);
            if (p == null || z == null || ZRoutedRpc.instance == null) return;
            o.Ship = z.m_uid;
            o.Stamp = DateTime.UtcNow.Ticks;
            s_pending = o;
            Send(p, o);
        }

        private static void Send(Player p, Pending o)
        {
            o.Sends++;
            o.SentAt = Time.time;
            var pkg = new ZPackage();
            pkg.Write(o.Ship.UserID);
            pkg.Write((long)o.Ship.ID);
            pkg.Write(o.Stamp);
            pkg.Write(o.Op);
            pkg.Write(o.Heading);
            pkg.Write(o.Most);
            pkg.Write(o.By);
            pkg.Write(p.GetPlayerID());
            pkg.Write(o.Route);
            pkg.Write(o.To);
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, Rpc, pkg);
        }

        /// <summary>Every frame: an order that doesn't show on the ship yet is sent again, three times at most (the ship may be changing PCs).</summary>
        public static void Tick(Player p)
        {
            Pending o = s_pending;
            if (o == null || Time.time - o.SentAt < 1f) return;
            ZDO z = ZdoOf(Net.Find<Ship>(o.Ship));
            if (z == null || Stamp(z) == o.Stamp) { s_pending = null; return; }
            if (o.Sends < 3) { Send(p, o); return; }
            s_pending = null;
            p.Message(MessageHud.MessageType.Center, "The helm didn't get your order. Try again");
        }

        private static void RPC_Helm(long sender, ZPackage pkg)
        {
            ZDOID id;
            long stamp, by, player;
            int op, most;
            float heading;
            byte[] route;
            string to;
            try
            {
                long u = pkg.ReadLong();
                id = new ZDOID(u, (uint)pkg.ReadLong());
                stamp = pkg.ReadLong();
                op = pkg.ReadInt();
                heading = pkg.ReadSingle();
                most = Mathf.Clamp(pkg.ReadInt(), HelmRules.Stop, HelmRules.Full);
                by = pkg.ReadLong();
                player = pkg.ReadLong();
                route = pkg.ReadByteArray();
                to = pkg.ReadString();
            }
            catch { return; }
            Ship ship = Net.Find<Ship>(id);
            ZDO z = ZdoOf(ship);
            if (z == null || !z.IsOwner() || Stamp(z) == stamp || !Net.SentBy(sender, player)) return;
            if (float.IsNaN(heading) || float.IsInfinity(heading)) return;
            if (op == OpRoute && Unpack(route) == null) return;
            z.Set(K_Stamp, stamp);
            string no = Refuse(ship, z, op, by, player);
            if (no != null) { if (no.Length > 0) Net.Tell(player, no, true); return; }
            switch (op)
            {
                case OpCourse:
                    z.Set(K_For, player);
                    z.Set(K_Head, HelmRules.Wrap(heading));
                    z.Set(K_Sail, most);
                    DropRoute(z);
                    z.Set(K_By, by);
                    break;
                case OpRoute:
                    z.Set(K_For, player);
                    z.Set(K_Head, Heading(ship.transform.forward)); // held once she's there
                    z.Set(K_Sail, most);
                    z.Set(K_To, to.Length > 60 ? to.Substring(0, 60) : to);
                    z.Set(K_Route, route);
                    z.Set(K_RouteAt, stamp);
                    z.Set(K_Barred, false);
                    z.Set(K_By, by);
                    break;
                case OpSail:
                    z.Set(K_Sail, most);
                    break;
                case OpLeave:
                    ShipSteering.End(ship, z, true);
                    break;
            }
        }

        /// <summary>Why this order isn't carried out ("": nothing to say about it), or null when it is.</summary>
        private static string Refuse(Ship ship, ZDO z, int op, long by, long player)
        {
            if (!On) return "Companions don't take the helm here (CompanionsSteer is off)";
            if (!ship.IsPlayerInBoat(player)) return "You have to be aboard";
            long other = For(z);
            if (Has(z) && other != player && ship.IsPlayerInBoat(other)) return "Another player's companion has the helm";
            if (op != OpCourse && op != OpRoute) return Has(z) ? null : "";
            long user = ship.m_shipControlls != null ? ship.m_shipControlls.GetUser() : 0L;
            if (user != player && PlayerSteers(ship)) return "Another player has the rudder";
            Villager v = Bonds.Find(by);
            return CanSteer(ship, v, player) ? null : "None of your companions aboard can take the helm";
        }

        /// <summary>The next companion is to take the helm. On the game that runs the ship.</summary>
        public static void HandTo(ZDO z, Villager v) => z.Set(K_By, v.Zdo.GetLong(TombReclaim.K_Uid, 0L));

        /// <summary>Sails down until the player says otherwise; the companion stays at the helm. On the game that runs the ship.</summary>
        public static void HoldUp(ZDO z) => z.Set(K_Sail, HelmRules.Stop);

        /// <summary>Something not on the map bars the way here. On the game that runs the ship.</summary>
        public static void Bar(ZDO z, Vector3 at)
        {
            z.Set(K_BlockAt, at);
            z.Set(K_Blocks, Blocks(z) + 1);
            z.Set(K_Barred, true);
        }

        /// <summary>There, or given up: she keeps her companion at the helm and this heading. On the game that runs the ship.</summary>
        public static void DropRoute(ZDO z, float heading = float.NaN)
        {
            if (RouteAt(z) == 0L) return;
            z.Set(K_RouteAt, 0L);
            z.Set(K_Route, new byte[0]);
            z.Set(K_To, "");
            z.Set(K_Barred, false);
            if (!float.IsNaN(heading)) z.Set(K_Head, heading);
        }

        public static void Clear(ZDO z) { DropRoute(z); z.Set(K_By, 0L); z.Set(K_For, 0L); }
    }
}
