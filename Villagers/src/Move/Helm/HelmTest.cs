#if VILLAGERS_TEST
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// TEST BUILDS ONLY (built with -p:FightLog=true, which sets the VILLAGERS_TEST symbol; a release has none of this).
    /// vlg_helmtest: does a ship obey when no player holds the rudder? Nothing here is meant to stay as it is: it answers the
    /// questions the sailing plan rests on, before companions at the helm and camp voyages are built.
    ///
    /// The course is saved on the ship, and whichever game runs the ship steers by it, as the plan has it. The order goes to
    /// every game and only the one running the ship writes it down. The game that gave the order watches the ship, shows how
    /// it goes at the top of the screen, and says whether it passed.
    ///
    ///  a  sails up, you on deck, nobody at the rudder: holds north (or the nearest way with room and wind) for 2 minutes.
    ///  b  into the wind, nobody at the rudder: 10 s to see whether the game stops the oars by itself, then a minute of rowing.
    ///  c  two players aboard: the ship passes from one PC to the other when its owner jumps off.
    ///  d  nobody aboard: 5 s to see whether the game stops her by itself, then she sails 100 m and stops.
    ///  e  a voyage out of sight: she is put far out and moved toward you by the clock, in small steps while she's in view but too
    ///     far off for any game to run her, and sailed for real once she's close enough for that.
    ///  sea  whether the sea's depth can be read far away, from the world generator and from the map.
    ///
    /// The game's own names for things that this mod doesn't use elsewhere are looked up while the game runs. One that isn't
    /// there is named in the console and the log, with what the game has instead, and the build still works.
    /// </summary>
    internal static class HelmTest
    {
        private const string Rpc = "VLG_HelmTest";
        private const int A = 1, B = 2, C = 3, D = 4, E = 5;
        private const int OpSail = 1, OpStop = 2, OpBack = 3;
        // why a course ended
        private const int WhyStop = 1, WhyTime = 2, WhyTaken = 3, WhyAhead = 4, WhyThere = 5, WhyEmpty = 6, WhyBoarded = 7, WhyBroke = 8;

        // on the ship
        private static readonly int K_Mode = "vlg_ht_mode".GetStableHashCode();
        private static readonly int K_Head = "vlg_ht_head".GetStableHashCode();
        private static readonly int K_Began = "vlg_ht_began".GetStableHashCode();
        private static readonly int K_From = "vlg_ht_from".GetStableHashCode();   // where she was when the order came
        private static readonly int K_To = "vlg_ht_to".GetStableHashCode();       // e: where she's going
        private static readonly int K_By = "vlg_ht_by".GetStableHashCode();       // whose order
        private static readonly int K_Why = "vlg_ht_why".GetStableHashCode();
        private static readonly int K_HomeAt = "vlg_ht_homeat".GetStableHashCode(); // where she was moored before the tests
        private static readonly int K_HomePos = "vlg_ht_home".GetStableHashCode();
        private static readonly int K_HomeRot = "vlg_ht_homerot".GetStableHashCode();

        private const float RowTrickAt = 10f;   // b: before this the game is left to itself
        private const float EmptyTrickAt = 5f;  // d: the same
        private const float SailFar = 100f;     // d
        private const float ShortOf = 40f;      // e: stops this far from where she was moored
        private const float ClockSpeed = 6f, ClockEvery = 2f; // e, out of sight

        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;
        private static float Water => ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
        private static float Heading(Vector3 fwd) => HelmRules.Wrap(Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg);
        private static Vector3 Dir(float heading) => Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
        private static float Since(ZDO z) => (float)((Orders.Now - z.GetLong(K_Began, 0L)) / (double)TimeSpan.TicksPerSecond);

        // ---------- the game's own names, looked up ----------

        private static FieldInfo s_speed, s_rudder;                 // Ship
        private static MethodInfo s_step, s_haveControl, s_push;    // Ship
        private static MethodInfo s_validUser;                      // ShipControlls
        private static MethodInfo s_windDir, s_height, s_explored;  // EnvMan, WorldGenerator, Minimap
        private static string s_missing = "";                       // what the steering can't do without
        private static bool s_ok;

        public static void Patch(Harmony h)
        {
            var miss = new List<string>();
            s_speed = AccessTools.Field(typeof(Ship), "m_speed");
            s_rudder = AccessTools.Field(typeof(Ship), "m_rudderValue");
            s_step = AccessTools.Method(typeof(Ship), "CustomFixedUpdate") ?? AccessTools.Method(typeof(Ship), "FixedUpdate");
            s_haveControl = AccessTools.Method(typeof(Ship), "HaveControllingPlayer");
            s_push = AccessTools.Method(typeof(Ship), "GetWindAngleFactor");
            s_validUser = AccessTools.Method(typeof(ShipControlls), "HaveValidUser");
            s_windDir = AccessTools.Method(typeof(EnvMan), "GetWindDir");
            s_explored = AccessTools.Method(typeof(Minimap), "IsExplored", new[] { typeof(Vector3) });
            s_height = HeightMethod();
            if (s_speed == null || !s_speed.FieldType.IsEnum) miss.Add("Ship.m_speed");
            if (s_rudder == null || s_rudder.FieldType != typeof(float)) miss.Add("Ship.m_rudderValue");
            if (s_step == null) miss.Add("Ship.CustomFixedUpdate");
            if (s_haveControl == null) miss.Add("Ship.HaveControllingPlayer");
            if (s_validUser == null) miss.Add("ShipControlls.HaveValidUser");
            s_missing = string.Join(", ", miss);
            if (miss.Count == 0)
            {
                h.Patch(s_step, prefix: new HarmonyMethod(typeof(HelmTest), nameof(BeforeStep)),
                                finalizer: new HarmonyMethod(typeof(HelmTest), nameof(AfterStep)));
                h.Patch(s_haveControl, postfix: new HarmonyMethod(typeof(HelmTest), nameof(SomeoneSteers)));
                s_ok = true;
            }
            else
            {
                Plugin.Log.LogWarning("Helm test: this game has no " + s_missing + " as expected. What it has instead:\n" + Members(typeof(Ship)) + "\n" + Members(typeof(ShipControlls)));
            }
            Plugin.Log.LogInfo("Helm test: TEST BUILD. " + Names());
        }

        private static string Names() =>
            "Game names: " + (s_missing.Length == 0 ? "steering all found" : "MISSING " + s_missing)
            + $"; ship's wind push {Found(s_push)}, wind direction {Found(s_windDir)}, world heights {Found(s_height)}, explored map {Found(s_explored)}"
            + (s_speed != null && s_speed.FieldType.IsEnum ? "; speeds " + string.Join(", ", Enum.GetNames(s_speed.FieldType).Select(n => n + "=" + Convert.ToInt32(Enum.Parse(s_speed.FieldType, n)))) : "");

        private static string Found(object o) => o != null ? "found" : "MISSING";

        private static string Members(Type t)
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            return t.Name + " fields: " + string.Join(", ", t.GetFields(all).Select(f => f.FieldType.Name + " " + f.Name))
                 + "\n" + t.Name + " methods: " + string.Join(", ", t.GetMethods(all).Select(m => m.Name + "(" + string.Join(" ", m.GetParameters().Select(p => p.ParameterType.Name)) + ")"));
        }

        /// <summary>WorldGenerator's height at x, z, whatever else it hands back beside it.</summary>
        private static MethodInfo HeightMethod() =>
            typeof(WorldGenerator).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(m => m.Name == "GetHeight" && m.ReturnType == typeof(float) && m.GetParameters().Length >= 2
                            && m.GetParameters()[0].ParameterType == typeof(float) && m.GetParameters()[1].ParameterType == typeof(float)
                            && m.GetParameters().Skip(2).All(p => p.IsOut || p.IsOptional))
                .OrderBy(m => m.GetParameters().Length).FirstOrDefault();

        /// <summary>The bare ground there as the world is made, loaded or not; NaN when it can't be asked.</summary>
        private static float WorldHeight(float x, float z)
        {
            if (s_height == null || WorldGenerator.instance == null) return float.NaN;
            ParameterInfo[] ps = s_height.GetParameters();
            var args = new object[ps.Length];
            args[0] = x;
            args[1] = z;
            for (int i = 2; i < ps.Length; i++) args[i] = ps[i].IsOut ? null : ps[i].DefaultValue;
            return (float)s_height.Invoke(WorldGenerator.instance, args);
        }

        /// <summary>Where the wind blows to, as a heading; NaN when it can't be asked.</summary>
        private static float WindTo()
        {
            if (s_windDir == null || EnvMan.instance == null) return float.NaN;
            var d = (Vector3)s_windDir.Invoke(s_windDir.IsStatic ? null : EnvMan.instance, null);
            return Heading(d);
        }

        /// <summary>How hard the wind pushes this ship now, by the game's own sum; ours when that isn't there.</summary>
        private static float Push(Ship s)
        {
            if (s_push != null) return (float)s_push.Invoke(s, null);
            float w = WindTo();
            return float.IsNaN(w) ? 1f : HelmRules.WindPush(Heading(s.transform.forward), w);
        }

        /// <summary>The same with her bow on another heading: she is turned there and back while it's asked.</summary>
        private static float PushAt(Ship s, float heading)
        {
            Quaternion was = s.transform.rotation;
            try
            {
                s.transform.rotation = Quaternion.Euler(0f, heading, 0f);
                return Push(s);
            }
            finally { s.transform.rotation = was; }
        }

        private static int SpeedOf(Ship s) => Convert.ToInt32(s_speed.GetValue(s));
        private static void SetSpeed(Ship s, int v) => s_speed.SetValue(s, Enum.ToObject(s_speed.FieldType, v));
        private static float RudderOf(Ship s) => (float)s_rudder.GetValue(s);

        private static bool PlayerSteers(Ship s)
        {
            ShipControlls c = s.GetComponentInChildren<ShipControlls>();
            return c != null && (bool)s_validUser.Invoke(c, null);
        }

        private static string SpeedName(int v) => v == HelmRules.Stop ? "stopped" : v == HelmRules.Row ? "rowing" : v == HelmRules.Half ? "half sail" : v == HelmRules.Full ? "full sail" : "backing";

        // ---------- the water ----------

        /// <summary>How deep the water is there: the real ground where it's loaded, else as the world is made. Negative on land.</summary>
        private static float Depth(Vector3 at)
        {
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(at, out float g)) return Water - g;
            float h = WorldHeight(at.x, at.z);
            return float.IsNaN(h) ? 100f : Water - h;
        }

        /// <summary>Metres of water at least 'deep' on this heading, over a lane 24 m wide, starting 12 m out.</summary>
        private static float Room(Vector3 from, float heading, float most, float deep)
        {
            Vector3 dir = Dir(heading), side = Dir(heading + 90f);
            for (float d = 12f; d <= most; d += 12f)
                for (int k = -1; k <= 1; k++)
                    if (Depth(from + dir * d + side * (12f * k * Mathf.Min(1f, d / 48f))) < deep) return d - 12f;
            return most;
        }

        private static readonly RaycastHit[] s_hits = new RaycastHit[32];

        /// <summary>Shallows, rocks, docks or another ship close ahead: "" when the way is clear.</summary>
        private static string Ahead(Ship ship, float speed)
        {
            Vector3 at = ship.transform.position, fwd = ship.transform.forward;
            fwd.y = 0f;
            fwd.Normalize();
            float far = 18f + speed * 3f;
            for (float d = 12f; d <= far; d += 6f)
                if (Depth(at + fwd * d) < 1.5f) return $"shallow water {d:0} m ahead";
            Vector3 eye = new Vector3(at.x, Water + 0.8f, at.z);
            int n = Physics.SphereCastNonAlloc(eye, 1.5f, fwd, s_hits, far, Mover.SolidMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = s_hits[i].collider;
                if (c == null || s_hits[i].distance <= 0f || c.GetComponentInParent<Ship>() == ship || c.GetComponentInParent<Character>() != null) continue;
                return $"{c.transform.root.name.Replace("(Clone)", "")} {s_hits[i].distance:0} m ahead";
            }
            return "";
        }

        // ---------- the game that runs the ship: steering ----------

        private class Hands
        {
            public Ship Ship;
            public ZNetView View;
            public long Began;                  // the order these hands work on
            public float Was = float.NaN, Turning, Rudder, Sign = 1f, WrongFor, LookAt;
            public float AboardAt = -1f;        // when somebody was last aboard
            public int Sail, Asked = -1;
            public int StoppedAlone, StoppedHelped; // physics steps in which the game put her sail level back: before and with our help
            public string Seen = "";
        }

        private static readonly Dictionary<int, Hands> s_hands = new Dictionary<int, Hands>();
        private static Ship s_steering; // the ship in its physics step now, to be taken as steered

        private static Hands HandsOf(Ship s)
        {
            int id = s.GetInstanceID();
            if (s_hands.TryGetValue(id, out Hands h) && h.Ship == s) return h;
            if (s_hands.Count > 50) s_hands.Clear();
            return s_hands[id] = new Hands { Ship = s, View = s.GetComponent<ZNetView>() };
        }

        /// <summary>Before the game's own step for a ship. True in __state: a player was put on her list for this step only.</summary>
        private static void BeforeStep(Ship __instance, out bool __state)
        {
            __state = false;
            if (!s_ok) return;
            Hands h = HandsOf(__instance);
            if (h.View == null || !h.View.IsValid()) return;
            ZDO z = h.View.GetZDO();
            int mode = z.GetInt(K_Mode, 0);
            if (mode == 0) { h.Asked = -1; return; }
            if (!z.IsOwner()) { h.Asked = -1; h.Was = float.NaN; return; }
            try { Steer(h, z, mode, Time.fixedDeltaTime, out __state); }
            catch (Exception e)
            {
                Plugin.Log.LogError("Helm test: steering failed, the ship is given back: " + e);
                try { End(h.Ship, z, WhyBroke, e.Message); } catch { s_ok = false; }
            }
        }

        private static void Steer(Hands h, ZDO z, int mode, float dt, out bool lent)
        {
            lent = false;
            Ship ship = h.Ship;
            long began = z.GetLong(K_Began, 0L);
            float t = Since(z);
            bool empty = ship.m_players.Count == 0;
            Vector3 vel = ship.m_body.linearVelocity;
            Vector3 fwd = ship.transform.forward;
            float speed = vel.x * fwd.x + vel.z * fwd.z;
            if (h.Began != began)
            {
                h.Began = began;
                h.Was = float.NaN;
                h.Sign = 1f;
                h.WrongFor = 0f;
                h.Sail = SpeedOf(ship);      // as she is: another PC may have been steering a moment ago
                h.Rudder = RudderOf(ship);
                h.StoppedAlone = h.StoppedHelped = 0;
                h.AboardAt = -1f;
                // out of the clock's hands: she comes into view already sailing
                if (mode == E && t < 3f) ship.m_body.linearVelocity = new Vector3(fwd.x, 0f, fwd.z).normalized * ClockSpeed;
            }

            if (t < -5f || t > (mode == C || mode == E ? 420f : 260f)) { End(ship, z, WhyTime); return; }
            if (PlayerSteers(ship)) { End(ship, z, WhyTaken); return; }
            if ((mode == D || mode == E) && !empty) { End(ship, z, WhyBoarded); return; }
            if (mode <= C)
            {
                if (!empty) h.AboardAt = Time.time;
                else if (h.AboardAt > 0f && Time.time - h.AboardAt > 5f) { End(ship, z, WhyEmpty); return; }
                else if (h.AboardAt < 0f) h.AboardAt = Time.time;
            }
            Vector3 at = ship.transform.position;
            float left = float.MaxValue;
            if (mode == D) left = SailFar - Geo.FlatDist(at, z.GetVec3(K_From, at));
            if (mode == E) left = Geo.FlatDist(at, z.GetVec3(K_To, at)) - ShortOf;
            if (left <= 0f) { End(ship, z, WhyThere); return; }
            if (Time.time >= h.LookAt)
            {
                h.LookAt = Time.time + 0.5f;
                h.Seen = Ahead(ship, Mathf.Max(0f, speed));
                if (h.Seen.Length > 0) { End(ship, z, WhyAhead, h.Seen); return; }
            }

            // the course
            float bow = Heading(fwd), course = z.GetFloat(K_Head, 0f);
            if (mode == B) { float w = WindTo(); if (!float.IsNaN(w)) course = HelmRules.Wrap(w + 180f); }
            if (mode == E) course = Heading(z.GetVec3(K_To, at) - at);
            float off = HelmRules.Off(bow, course);
            if (!float.IsNaN(h.Was) && dt > 0f) h.Turning = Mathf.Lerp(h.Turning, HelmRules.Off(h.Was, bow) / dt, 0.2f);
            h.Was = bow;

            // a ship whose rudder works the other way round: hard over, making way, and turning away for 3 s
            if (Mathf.Abs(h.Rudder) > 0.6f && Mathf.Abs(speed) > 1f && Mathf.Sign(h.Turning) != Mathf.Sign(off) && Mathf.Abs(h.Turning) > 1f && Mathf.Abs(off) < 170f)
            {
                h.WrongFor += dt;
                if (h.WrongFor > 3f) { h.Sign = -h.Sign; h.WrongFor = 0f; Note($"the rudder works the other way round on this ship: turned about (now {h.Sign:+0;-0})"); }
            }
            else h.WrongFor = 0f;

            // sail or oars
            int want;
            float push = Push(ship);
            if (mode == A) want = t < 110f ? HelmRules.Half : HelmRules.Full; // sails only: this is what's being tested
            else if (mode == B) want = HelmRules.Row;
            else
            {
                want = HelmRules.SailOrRow(push, h.Sail);
                if (left < (mode == D ? 15f : 60f) || (Mathf.Abs(off) > 70f && speed < 1.5f)) want = HelmRules.Row; // coming in, or turning on the spot
            }
            h.Sail = want;
            h.Rudder = HelmRules.Rudder(off, h.Turning, h.Rudder, dt);

            SetSpeed(ship, want);
            s_rudder.SetValue(ship, h.Rudder * h.Sign);
            h.Asked = want;

            bool helped = mode == A || (mode == B ? t >= RowTrickAt : mode == C || mode == E || t >= EmptyTrickAt);
            if (mode != A && helped) s_steering = ship; // the oars go on without a player at the rudder
            if (empty && helped && (mode == D || mode == E) && Player.m_localPlayer != null)
            {
                ship.m_players.Add(Player.m_localPlayer); // the game stops a ship with nobody aboard; taken off again right after the step
                lent = true;
            }
        }

        private static void AfterStep(Ship __instance, bool __state)
        {
            s_steering = null;
            if (__state && __instance != null) __instance.m_players.Remove(Player.m_localPlayer);
            if (!s_ok || __instance == null || !s_hands.TryGetValue(__instance.GetInstanceID(), out Hands h) || h.Ship != __instance || h.Asked < 0) return;
            if (SpeedOf(__instance) != h.Asked)
            {
                ZDO z = h.View != null && h.View.IsValid() ? h.View.GetZDO() : null;
                if (z == null) return;
                int mode = z.GetInt(K_Mode, 0);
                bool alone = (mode == B && Since(z) < RowTrickAt) || (mode == D && Since(z) < EmptyTrickAt);
                if (alone) h.StoppedAlone++;
                else h.StoppedHelped++;
            }
            h.Asked = -1;
        }

        private static void SomeoneSteers(Ship __instance, ref bool __result)
        {
            if (s_steering != null && __instance == s_steering) __result = true;
        }

        /// <summary>The course is over: sails down, rudder straight, and the ship is the game's own again. On the game that runs her.</summary>
        private static void End(Ship ship, ZDO z, int why, string more = "")
        {
            z.Set(K_Mode, 0);
            z.Set(K_Why, why);
            z.Set(ZDOVars.s_forward, HelmRules.Stop); // a ship nobody runs shows what is saved
            z.Set(ZDOVars.s_rudder, 0f);
            if (ship != null && s_missing.Length == 0)
            {
                SetSpeed(ship, HelmRules.Stop);
                s_rudder.SetValue(ship, 0f);
                HandsOf(ship).Asked = -1;
            }
            Note("course over: " + WhyText(why) + (more.Length > 0 ? " (" + more + ")" : ""));
        }

        private static string WhyText(int why)
        {
            switch (why)
            {
                case WhyStop: return "stopped by you";
                case WhyTime: return "time was up";
                case WhyTaken: return "a player took the rudder";
                case WhyAhead: return "something was close ahead";
                case WhyThere: return "she got there";
                case WhyEmpty: return "nobody was aboard any more";
                case WhyBoarded: return "somebody came aboard";
                case WhyBroke: return "an error, see the log";
                default: return "not said";
            }
        }

        // ---------- the order ----------

        public static void Register() => ZRoutedRpc.instance.Register<ZPackage>(Rpc, RPC_Order);

        private static void Send(ZDOID ship, int op, int mode, float heading, Vector3 to)
        {
            var pkg = new ZPackage();
            pkg.Write(ship.UserID);
            pkg.Write((long)ship.ID);
            pkg.Write(op);
            pkg.Write(mode);
            pkg.Write(Mathf.RoundToInt(heading * 100f));
            pkg.Write(to);
            pkg.Write(Player.m_localPlayer != null ? Player.m_localPlayer.GetPlayerID() : 0L);
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, Rpc, pkg);
        }

        private static void RPC_Order(long sender, ZPackage pkg)
        {
            ZDOID id;
            int op, mode;
            float heading;
            Vector3 to;
            long by;
            try
            {
                long u = pkg.ReadLong();
                id = new ZDOID(u, (uint)pkg.ReadLong());
                op = pkg.ReadInt();
                mode = pkg.ReadInt();
                heading = pkg.ReadInt() / 100f;
                to = pkg.ReadVector3();
                by = pkg.ReadLong();
            }
            catch { return; }
            Ship ship = Net.Find<Ship>(id);
            ZNetView nv = ship != null ? ship.GetComponent<ZNetView>() : null;
            if (nv == null || !nv.IsValid()) { ship = null; nv = null; }
            ZDO z = nv != null ? nv.GetZDO() : Net.IsServer && ZDOMan.instance != null ? ZDOMan.instance.GetZDO(id) : null;
            if (z == null || !z.IsValid()) return;
            bool mine = nv != null && z.IsOwner();
            // whoever runs her writes it down. Out of sight, or in view but too far off to be run, nobody does: then the server
            if (!mine && (!Net.IsServer || Net.RunsThere(z))) return;
            if (op == OpStop || op == OpBack)
            {
                if (op == OpBack && (z.GetLong(K_HomeAt, 0L) == 0L || (ship != null && ship.m_players.Count > 0))) return;
                if (!mine) z.SetOwner(Net.MyUid); // so that other games are told
                if (!mine || z.GetInt(K_Mode, 0) != 0) End(ship, z, WhyStop);
                if (op == OpBack) PutBack(z, ship);
                if (!mine) z.SetOwner(0L);
                return;
            }
            if (!mine) return;
            if (op != OpSail || !s_ok || PlayerSteers(ship)) return;
            if (z.GetInt(K_Mode, 0) == mode && z.GetLong(K_By, 0L) == by && Since(z) < 6f) return; // the same order, sent again
            NoteHome(z, ship);
            z.Set(K_Head, heading);
            z.Set(K_From, ship.transform.position);
            z.Set(K_To, to);
            z.Set(K_By, by);
            z.Set(K_Why, 0);
            z.Set(K_Began, Orders.Now);
            z.Set(K_Mode, mode);
            Note($"this PC runs the ship and took the order: test {Letter(mode)}, course {heading:0}");
        }

        /// <summary>Where she was moored, for "back": kept over a round of tests, taken anew after half an hour without one.</summary>
        private static void NoteHome(ZDO z, Ship ship)
        {
            bool fresh = z.GetLong(K_HomeAt, 0L) != 0L && Orders.SecondsSince(z.GetLong(K_Began, 0L)) < 1800f;
            if (fresh) return;
            z.Set(K_HomePos, ship.transform.position);
            z.Set(K_HomeRot, ship.transform.rotation.eulerAngles);
            z.Set(K_HomeAt, Orders.Now);
        }

        /// <summary>This game must own her record while it does this.</summary>
        private static void PutBack(ZDO z, Ship ship)
        {
            Vector3 at = z.GetVec3(K_HomePos, z.GetPosition());
            Quaternion rot = Quaternion.Euler(z.GetVec3(K_HomeRot, Vector3.zero));
            if (ship != null)
            {
                ship.transform.position = at;
                ship.transform.rotation = rot;
                ship.m_body.position = at;
                ship.m_body.rotation = rot;
                ship.m_body.linearVelocity = Vector3.zero;
                ship.m_body.angularVelocity = Vector3.zero;
            }
            z.SetPosition(at);
            z.SetRotation(rot);
            SaveSpeed(z, Vector3.zero);
            z.Set(K_Mode, 0);
            z.Set(K_HomeAt, 0L);
            Note($"the ship is back where she was moored, at {at.x:0}, {at.z:0}");
        }

        /// <summary>The speed the game gives her body when it starts running her.</summary>
        private static void SaveSpeed(ZDO z, Vector3 v)
        {
            z.Set(ZDOVars.s_velHash, v);
            z.Set(ZDOVars.s_bodyVelHash, v);
            z.Set(ZDOVars.s_bodyAVelHash, Vector3.zero);
        }

        private static string Letter(int mode) => mode >= A && mode <= E ? "ABCDE"[mode - 1].ToString() : "?";

        // ---------- the game that gave the order: watching ----------

        private class Watch
        {
            public int Mode;
            public ZDOID Id;
            public float Heading, Start = -1f;          // Start: Time.time when the ship took the order
            public long First;                          // who ran her then
            public Vector3 To, From;
            public int Sends;
            public float SentAt, SampleAt, RowAt, SampleWas;
            public readonly CourseWatch Course = new CourseWatch();
            public readonly HopWatch Hops = new HopWatch();
            public float Speed;                         // over the ground, from where she is
            public Vector3 Last;
            public Mean Alone, Helped;                  // forward speed before and with our help (b, d)
            public BackOnCourse Back;
            public float ChangedAt = -1f, Bow, OffNow;
            public string NewRunner = "", Now = "";
            public float EndedAt = -1f;                 // d, e: she got there; then watched while she lies still
            public Vector3 EndedPos;
            public int EndedWhy;
            // e
            public bool Out, InView, Seen;              // Seen: close enough, and sailing for real
            public Vector3 ClockPos;
            public float ClockAt, ClockMoved, ClockFrom, ViewDist, SeenDist, SeenY, Tilt, Sink, Rise;
            public float Slowest = float.MaxValue;      // in the first 5 s of sailing for real
            public Mean AfterSeen;
            public Quaternion ClockRot;
        }

        private static Watch s_run;
        private static ZDOID s_last = ZDOID.None; // the ship last tested here, for "stop" and "back"
        private static readonly Dictionary<ZDOID, long> s_ranBy = new Dictionary<ZDOID, long>();
        private static float s_othersAt;

        /// <summary>Every frame (Plugin.Update), on every game with this build.</summary>
        public static void Tick()
        {
            PanelTick();
            OthersTick();
            if (s_run == null) return;
            if (Player.m_localPlayer == null || ZNet.instance == null) { s_run = null; return; }
            try { Look(s_run); }
            catch (Exception e)
            {
                Plugin.Log.LogError("Helm test: watching failed: " + e);
                Send(s_run.Id, OpStop, 0, 0f, Vector3.zero);
                Finish(false, "the test itself broke: " + e.Message);
            }
        }

        /// <summary>On a PC that didn't give the order: a line whenever a ship under test changes hands, for its own log.</summary>
        private static void OthersTick()
        {
            if (Time.time < s_othersAt) return;
            s_othersAt = Time.time + 0.25f;
            foreach (IMonoUpdater u in Ship.Instances)
            {
                if (!(u is Ship ship) || !ship) continue;
                ZNetView nv = ship.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid() || nv.GetZDO().GetInt(K_Mode, 0) == 0) continue;
                ZDO z = nv.GetZDO();
                long owner = z.GetOwner();
                if (!s_ranBy.TryGetValue(z.m_uid, out long was) || was != owner)
                {
                    s_ranBy[z.m_uid] = owner;
                    Note($"test {Letter(z.GetInt(K_Mode, 0))}: the ship is run by {Net.RunnerLabel(owner)}");
                }
            }
        }

        private static void Look(Watch r)
        {
            if (r.Mode == E && !r.Seen) { ClockTick(r); return; }
            Ship ship = Net.Find<Ship>(r.Id);
            ZNetView nv = ship != null ? ship.GetComponent<ZNetView>() : null;
            if (nv == null || !nv.IsValid())
            {
                ZDO gone = r.Mode == E && ZDOMan.instance != null ? ZDOMan.instance.GetZDO(r.Id) : null;
                if (gone != null && gone.IsValid() && r.EndedAt < 0f && gone.GetInt(K_Mode, 0) == E) ToClock(r, gone);
                else Finish(false, "the ship went out of view");
                return;
            }
            ZDO z = nv.GetZDO();
            if (r.Mode == E && TooFar(r, z)) { ToClock(r, z); return; }
            long me = Player.m_localPlayer.GetPlayerID();

            // until the game that runs her has taken the order
            if (r.Start < 0f)
            {
                if (z.GetInt(K_Mode, 0) == r.Mode && z.GetLong(K_By, 0L) == me && Since(z) < 10f)
                {
                    r.Start = Time.time;
                    r.First = z.GetOwner();
                    r.From = ship.transform.position;
                    r.SampleAt = 0f;
                    Note($"test {Letter(r.Mode)} begins: {ship.name.Replace("(Clone)", "")}, course {r.Heading:0}, bow {Heading(ship.transform.forward):0}, wind blows to {WindTo():0}, run by {Net.RunnerLabel(r.First)}");
                }
                else if (Time.time - r.SentAt > 1.5f)
                {
                    if (r.Sends >= 3)
                    {
                        Finish(false, $"the ship never took the order. She is run by {Net.RunnerLabel(z.GetOwner())}: that PC needs this test build too, and nobody may hold the rudder");
                        return;
                    }
                    r.Sends++;
                    r.SentAt = Time.time;
                    Send(r.Id, OpSail, r.Mode, r.Heading, r.To);
                }
                return;
            }

            if (Time.time < r.SampleAt) return;
            float dt = r.SampleWas > 0f ? Time.time - r.SampleWas : 0f;
            r.SampleAt = Time.time + 0.1f;
            r.SampleWas = Time.time;
            float t = Time.time - r.Start;
            Vector3 at = ship.transform.position;
            Vector3 fwd = ship.transform.forward;
            r.Bow = Heading(fwd);
            if (r.Mode == B) { float w = WindTo(); if (!float.IsNaN(w)) r.Heading = HelmRules.Wrap(w + 180f); }
            if (r.Mode == E) r.Heading = Heading(r.To - at);
            r.OffNow = HelmRules.Off(r.Bow, r.Heading);
            if (dt > 0f) { Vector3 d = at - r.Last; r.Speed = Mathf.Lerp(r.Speed, (d.x * fwd.x + d.z * fwd.z) / dt, 0.3f); }
            r.Last = at;
            r.Hops.Look(at.x, at.z, dt);
            int mode = z.GetInt(K_Mode, 0);
            if (mode != 0) r.Course.Look(t, r.OffNow);

            if (Time.time >= r.RowAt)
            {
                r.RowAt = Time.time + 1f;
                Row(r, ship, z, t);
            }
            if (mode == 0 && r.EndedAt < 0f)
            {
                r.EndedAt = Time.time;
                r.EndedPos = at;
                r.EndedWhy = z.GetInt(K_Why, 0);
            }
            switch (r.Mode)
            {
                case A: LookA(r, ship, t); break;
                case B: LookB(r, ship, t); break;
                case C: LookC(r, z, t); break;
                case D: LookD(r, ship, t); break;
                case E: LookE(r, ship, t); break;
            }
        }

        private static void Row(Watch r, Ship ship, ZDO z, float t)
        {
            Write(string.Format(CI, "{0} t={1:0} bow={2:0} course={3:0} off={4:+0;-0;0} speed={5:0.0} {6} rudder={7:+0.00;-0.00;0} push={8:0.00} hop={9:0.00} aboard={10} runs={11} at={12:0},{13:0}",
                Letter(r.Mode), t, r.Bow, r.Heading, r.OffNow, r.Speed, s_missing.Length == 0 ? SpeedName(SpeedOf(ship)).Replace(' ', '-') : "?",
                s_missing.Length == 0 ? RudderOf(ship) : 0f, Push(ship), r.Hops.Last, ship.m_players.Count,
                Net.RunnerLabel(z.GetOwner()).Replace(' ', '_'), ship.transform.position.x, ship.transform.position.z));
            string off = Mathf.Abs(r.OffNow) <= CourseWatch.Good ? UiKit.Col(UiKit.HexGreen, $"{Mathf.Abs(r.OffNow):0}\u00b0 off") : UiKit.Col(UiKit.HexYellow, $"{Mathf.Abs(r.OffNow):0}\u00b0 off");
            r.Now = $"Course {r.Heading:0}\u00b0, bow {r.Bow:0}\u00b0, {off}\n{r.Speed:0.0} m/s, {(s_missing.Length == 0 ? SpeedName(SpeedOf(ship)) : "")}, wind push {Push(ship):0.0}\nShip run by {Net.RunnerLabel(z.GetOwner())}";
        }

        /// <summary>Ended before the test was done, for a reason that isn't the test's own.</summary>
        private static bool CutShort(Watch r, params int[] fine)
        {
            if (r.EndedAt < 0f || fine.Contains(r.EndedWhy)) return false;
            string why = WhyText(r.EndedWhy);
            string so = r.Course.Settled ? $" So far she had held it {r.Course.Share:P0} of the time, worst {r.Course.Worst:0}\u00b0." : "";
            Finish(null, $"cut short: {why}.{so} Run it again with more room");
            return true;
        }

        private static void LookA(Watch r, Ship ship, float t)
        {
            if (CutShort(r)) return;
            if (!r.Course.Settled)
            {
                Show(r, t, "Turning onto the course");
                if (t > 75f) { Halt(r); Finish(false, $"she never settled on the course (now {Mathf.Abs(r.OffNow):0}\u00b0 off, {r.Speed:0.0} m/s)"); }
                return;
            }
            float held = t - r.Course.SettledAt;
            Show(r, t, $"Holding: {held:0} of 120 s, within 10\u00b0 {r.Course.Share:P0} of the time, worst {r.Course.Worst:0}\u00b0");
            if (held < 120f) return;
            string sails = RunHere(ship) && HandsOf(ship).StoppedHelped > 0 ? $". The game changed the sails by itself {HandsOf(ship).StoppedHelped} times" : "";
            Halt(r);
            Finish(r.Course.Held, $"settled after {r.Course.SettledAt:0} s, then within 10\u00b0 {r.Course.Share:P0} of the time, worst {r.Course.Worst:0}\u00b0 (needs 97%, and never past 20\u00b0){sails}");
        }

        private static void LookB(Watch r, Ship ship, float t)
        {
            if (CutShort(r)) return;
            if (t < RowTrickAt)
            {
                if (t > 4f) r.Alone.Add(r.Speed);
                Show(r, t, $"The game left to itself: {RowTrickAt - t:0} s more");
                return;
            }
            float rowed = t - RowTrickAt;
            if (rowed > 15f) r.Helped.Add(r.Speed);
            Show(r, t, $"Rowing with our help: {rowed:0} of 60 s, {r.Helped.Value:0.0} m/s on average");
            if (rowed < 60f) return;
            string left = Counts(ship, "the game stopped the oars by itself", "it let them row");
            Halt(r);
            Finish(r.Helped.Value >= 0.8, $"{r.Helped.Value:0.0} m/s into the wind on average (needs 0.8). Left alone: {r.Alone.Value:0.0} m/s{left}");
        }

        private static bool RunHere(Ship ship)
        {
            ZNetView nv = ship.GetComponent<ZNetView>();
            return nv != null && nv.IsValid() && nv.IsOwner();
        }

        /// <summary>What the game did in the part it was left alone, when this PC runs the ship and so could see it.</summary>
        private static string Counts(Ship ship, string stopped, string let)
        {
            if (!RunHere(ship)) return "";
            Hands h = HandsOf(ship);
            return $", {(h.StoppedAlone > 0 ? stopped : let)} ({h.StoppedAlone} steps; {h.StoppedHelped} with our help)";
        }

        private static void LookC(Watch r, ZDO z, float t)
        {
            if (CutShort(r)) return;
            long owner = z.GetOwner();
            if (r.ChangedAt < 0f)
            {
                if (owner != r.First && owner != 0L)
                {
                    r.ChangedAt = t;
                    r.NewRunner = Net.RunnerLabel(owner);
                    r.Back = new BackOnCourse(t);
                    r.Hops.Clear();
                    Note($"C: the ship changed hands at {t:0.0} s, from {Net.RunnerLabel(r.First)} to {r.NewRunner}");
                    if (!r.Course.Settled) { Halt(r); Finish(null, "she changed hands before she had settled on the course. Run it again, and wait for the word to jump"); }
                    return;
                }
                Show(r, t, r.Course.Settled ? UiKit.Col(UiKit.HexGreen, $"Now {Net.PeerName(r.First)} jumps off") : "Turning onto the course: nobody jumps yet");
                if (!r.Course.Settled && t > 75f) { Halt(r); Finish(false, "she never settled on the course"); }
                else if (t > 240f) { Halt(r); Finish(null, $"the ship never changed hands: {Net.RunnerLabel(owner)} still runs her"); }
                return;
            }
            r.Back.Look(t, r.OffNow);
            float after = t - r.ChangedAt;
            Show(r, t, $"Now run by {r.NewRunner}: {after:0} of 30 s, biggest hop {r.Hops.Biggest:0.0} m");
            if (after < 30f) return;
            Halt(r);
            bool ok = r.Back.Took >= 0f && r.Back.Took <= 3f && r.Hops.Biggest <= 1.5f;
            Finish(ok, $"run by {r.NewRunner} after the change, {(r.Back.Took < 0f ? "never back on course" : $"back on course after {r.Back.Took:0.0} s")} (needs 3), biggest hop {r.Hops.Biggest:0.0} m (needs 1.5 or less)");
        }

        private static void LookD(Watch r, Ship ship, float t)
        {
            if (CutShort(r, WhyThere)) return;
            float gone = Geo.FlatDist(r.Last, r.From);
            if (r.EndedAt < 0f)
            {
                if (t < EmptyTrickAt) { if (t > 2f) r.Alone.Add(r.Speed); Show(r, t, $"The game left to itself: {EmptyTrickAt - t:0} s more"); return; }
                r.Helped.Add(r.Speed);
                Show(r, t, $"Sailing with nobody aboard: {gone:0} of {SailFar:0} m, biggest hop {r.Hops.Biggest:0.0} m");
                if (t > 200f) { Halt(r); Finish(false, $"only {gone:0} m in 200 s"); }
                return;
            }
            float rest = Time.time - r.EndedAt;
            if (rest < 10f) { r.EndedPos = r.Last; Show(r, t, "There. Slowing down"); return; }
            float drift = Geo.FlatDist(r.Last, r.EndedPos);
            Show(r, t, $"Lying still? {rest - 10f:0} of 20 s, drifted {drift:0.0} m");
            if (rest < 30f) return;
            string left = Counts(ship, "the game stopped her by itself", "it let her sail");
            bool ok = r.Hops.Biggest <= 1f && drift <= 5f;
            Finish(ok, $"sailed {SailFar:0} m empty at {r.Helped.Value:0.0} m/s, biggest hop {r.Hops.Biggest:0.0} m (needs 1 or less), then drifted {drift:0.0} m in 20 s (needs 5 or less). Left alone: {r.Alone.Value:0.0} m/s{left}");
        }

        // ---------- e: a voyage by the clock ----------

        /// <summary>
        /// Out of sight she has no body: only her saved place moves, along her course at sailing speed, once every 2 seconds.
        /// In view but outside the area round a player where the game runs things (about 100 m), she has a body that nobody
        /// runs: it glides after her saved place, so that is moved every frame. Closer than that she sails for real.
        /// Only on the game that is the server (alone, or hosting): it has every ship, loaded or not.
        /// </summary>
        private static void ClockTick(Watch r)
        {
            ZDO z = ZDOMan.instance.GetZDO(r.Id);
            if (z == null || !z.IsValid()) { Finish(false, "the ship's saved record is gone"); return; }
            Ship ship = Net.Find<Ship>(r.Id);
            if (!r.Out)
            {
                if (ship == null) { r.Out = true; r.ClockAt = Time.time; r.ClockMoved = Time.time; Note("E: out of view, the clock moves her now"); }
                else if (Time.time - r.ClockFrom > 25f) { Send(r.Id, OpBack, 0, 0f, Vector3.zero); Finish(false, $"she never left view, {Geo.FlatDist(r.ClockPos, Player.m_localPlayer.transform.position):0} m off. She is put back"); }
                else Show(r, 0f, "Waiting for her to leave view");
                return;
            }
            if (Net.RunsThere(z)) { Finish(null, "another player's game runs her now. Run it with nobody else near her way"); return; }
            float left = Geo.FlatDist(r.ClockPos, r.To);
            ZNetView nv = ship != null ? ship.GetComponent<ZNetView>() : null;
            bool inView = nv != null && nv.IsValid();
            if (inView && ZNetScene.InActiveArea(ship.transform.position, ZNet.instance.GetReferencePosition())) { ToSea(r, ship, nv, z); return; }
            if (inView && !r.InView)
            {
                r.ViewDist = Geo.FlatDist(r.ClockPos, Player.m_localPlayer.transform.position);
                Note($"E: in view {r.ViewDist:0} m from you, still moved by the clock until she's close enough to be run");
            }
            r.InView = inView;
            Show(r, 0f, $"{(inView ? "In view, but too far off to sail for real" : "Out of view")}, moved by the clock: {left:0} m to go");
            if (!inView && Time.time < r.ClockAt) return;
            if (left < ShortOf) { Finish(false, "the clock brought her all the way and she never came close enough to sail for real. Use: vlg_helmtest back"); return; }
            r.ClockPos += Dir(r.Heading) * (ClockSpeed * (Time.time - r.ClockMoved));
            r.ClockMoved = Time.time;
            bool tell = Time.time >= r.ClockAt; // other games hear of it only from an owner, so now and then she has one for a moment
            if (tell)
            {
                r.ClockAt = Time.time + (inView ? 0.5f : ClockEvery);
                if (!z.IsOwner()) z.SetOwner(Net.MyUid);
                z.Set(ZDOVars.s_forward, HelmRules.Half); // sails up
            }
            z.SetPosition(r.ClockPos);
            z.SetRotation(r.ClockRot);
            if (tell) z.SetOwner(0L);
        }

        /// <summary>Close enough: this game runs her from here, where she is seen to be and at the speed the clock gave her.</summary>
        private static void ToSea(Watch r, Ship ship, ZNetView nv, ZDO z)
        {
            Vector3 at = ship.transform.position;
            nv.ClaimOwnership();
            z.SetPosition(at);
            SaveSpeed(z, Dir(r.Heading) * ClockSpeed);
            r.Seen = true;
            r.SeenDist = Geo.FlatDist(at, Player.m_localPlayer.transform.position);
            r.SeenY = at.y;
            r.Tilt = r.Sink = r.Rise = 0f;
            r.AfterSeen = default;
            r.Slowest = float.MaxValue;
            r.Speed = ClockSpeed;
            r.Last = at;
            r.Hops.Clear();
            r.Start = Time.time;
            r.SampleAt = r.SampleWas = 0f;
            r.First = z.GetOwner();
            z.Set(K_Head, r.Heading);
            z.Set(K_From, at);
            z.Set(K_To, r.To);
            z.Set(K_By, Player.m_localPlayer.GetPlayerID());
            z.Set(K_Why, 0);
            z.Set(K_Began, Orders.Now);
            z.Set(K_Mode, E);
            Note($"E: close enough, {r.SeenDist:0} m from you and {Vector3.Distance(at, r.ClockPos):0.0} m from where the clock had her; sailing for real from here at {ClockSpeed:0.0} m/s");
        }

        /// <summary>Under way, but nobody runs her any more: you went too far off.</summary>
        private static bool TooFar(Watch r, ZDO z) =>
            r.EndedAt < 0f && z.GetInt(K_Mode, 0) == E && !z.HasOwner()
            && !ZNetScene.InActiveArea(z.GetPosition(), ZNet.instance.GetReferencePosition());

        /// <summary>Back into the clock's hands, from where she is.</summary>
        private static void ToClock(Watch r, ZDO z)
        {
            r.Seen = r.InView = false;
            r.ClockPos = z.GetPosition();
            r.ClockPos.y = r.To.y;
            r.Heading = Heading(r.To - r.ClockPos);
            r.ClockRot = Quaternion.Euler(0f, r.Heading, 0f);
            r.ClockAt = r.ClockMoved = Time.time;
            z.Set(K_Mode, 0);
            Note("E: too far from you to be run, the clock moves her again");
        }

        private static void LookE(Watch r, Ship ship, float t)
        {
            float left = Geo.FlatDist(r.Last, r.To);
            if (!(r.EndedWhy == WhyAhead && left < 120f) && CutShort(r, WhyThere)) return; // the shore she comes to may stop her a little early
            if (r.EndedAt < 0f)
            {
                float y = ship.transform.position.y;
                if (t < 15f)
                {
                    r.Tilt = Mathf.Max(r.Tilt, Vector3.Angle(ship.transform.up, Vector3.up));
                    r.Sink = Mathf.Max(r.Sink, r.SeenY - y);
                    r.Rise = Mathf.Max(r.Rise, y - r.SeenY);
                }
                if (t > 0.5f && t < 5f) r.Slowest = Mathf.Min(r.Slowest, r.Speed);
                if (t > 3f && t < 20f) r.AfterSeen.Add(r.Speed);
                Show(r, t, $"In view and sailing for real: {left:0} m to go, biggest hop {r.Hops.Biggest:0.0} m");
                if (t > 400f) { Halt(r); Finish(false, $"still {left:0} m away after 400 s"); }
                return;
            }
            float rest = Time.time - r.EndedAt;
            Show(r, t, $"There. Watching her stop: {rest:0} of 15 s");
            if (rest < 15f) return;
            bool ok = r.Hops.Biggest <= 1.5f && r.Tilt <= 30f && r.Sink <= 3f && r.Rise <= 3f && r.AfterSeen.Value >= 1.0;
            Finish(ok, $"in view from {r.ViewDist:0} m, sailed for real from {r.SeenDist:0} m at {r.AfterSeen.Value:0.0} m/s (needs 1), slowest in the first 5 s {r.Slowest:0.0} m/s, biggest hop {r.Hops.Biggest:0.0} m (needs 1.5 or less), "
                       + $"sank {r.Sink:0.0} m and rose {r.Rise:0.0} m (needs 3 or less), leaned {r.Tilt:0}\u00b0 (needs 30 or less), stopped {left:0} m from her mooring");
        }

        // ---------- the end of a test ----------

        private static void Halt(Watch r) => Send(r.Id, OpStop, 0, 0f, Vector3.zero);

        /// <summary>passed: null when the test was cut short and says nothing either way.</summary>
        private static void Finish(bool? passed, string text)
        {
            Watch r = s_run;
            s_run = null;
            if (r == null) return;
            string word = passed == null ? "NO RESULT" : passed.Value ? "PASS" : "FAIL";
            string hex = passed == null ? UiKit.HexYellow : passed.Value ? UiKit.HexGreen : UiKit.HexRed;
            Note($"RESULT {Letter(r.Mode)}: {word}. {text}");
            Print($"Test {Letter(r.Mode)}: {word}. {text}");
            Panel($"Helm test {Letter(r.Mode)}: {UiKit.Col(hex, word)}", text, 60f);
        }

        // ---------- sea: depths far away ----------

        private static void Sea(Player p)
        {
            Vector3 me = p.transform.position;
            // close by: the world as made against the ground that's really there
            Mean near = default;
            float worst = 0f;
            for (int i = 0; i < 60; i++)
            {
                Vector3 q = me + Dir(i * 137.5f) * (5f + i);
                if (!ZoneSystem.instance.GetGroundHeight(q, out float real)) continue;
                float made = WorldHeight(q.x, q.z);
                if (float.IsNaN(made)) break;
                near.Add(Mathf.Abs(made - real));
                worst = Mathf.Max(worst, Mathf.Abs(made - real));
            }
            Print(near.N == 0 ? "World heights: can't be read here. " + Names()
                : $"World heights near you: {near.Value:0.0} m off the real ground on average, {worst:0.0} at most ({near.N} spots; dug or raised ground counts as off)");

            Minimap mm = Minimap.instance;
            Texture2D tex = mm != null && mm.m_heightTexture != null && mm.m_heightTexture.isReadable ? mm.m_heightTexture : null;
            float span = mm != null ? mm.m_textureSize * mm.m_pixelSize : 0f;
            Print(tex != null ? $"The map's heights can be read: {mm.m_textureSize} points across, {mm.m_pixelSize:0} m each" : "The map's heights can't be read");
            foreach (float ring in new[] { 300f, 1000f, 3000f, 8000f })
            {
                int read = 0, sea = 0, same = 0, both = 0, fog = 0;
                Mean apart = default;
                for (int i = 0; i < 24; i++)
                {
                    Vector3 q = me + Dir(i * 15f) * ring;
                    if (Geo.FlatLen(q) > 10000f) continue; // over the edge of the world
                    float made = WorldHeight(q.x, q.z);
                    float map = tex != null ? tex.GetPixelBilinear(q.x / span + 0.5f, q.z / span + 0.5f).r : float.NaN;
                    if (!float.IsNaN(made)) { read++; if (made < Water) sea++; }
                    if (float.IsNaN(made) || float.IsNaN(map)) continue;
                    both++;
                    apart.Add(Mathf.Abs(made - map));
                    if ((made < Water) == (map < Water)) same++;
                    if (s_explored != null && !(bool)s_explored.Invoke(mm, new object[] { q })) fog++;
                }
                Print($"{ring:0} m out: world heights at {read} of 24 spots, {sea} of them sea; the map agrees on land or sea at {same} of {both}, {apart.Value:0.0} m apart on average; {fog} of those spots are under fog");
            }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 2000; i++) WorldHeight(me.x + i * 3f, me.z);
            double made2k = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            if (tex != null) for (int i = 0; i < 2000; i++) tex.GetPixelBilinear(i / 2000f, 0.5f);
            Print($"2,000 readings: {made2k:0.0} ms from the world, {clock.Elapsed.TotalMilliseconds:0.0} ms from the map");
        }

        // ---------- the command ----------

        internal const string Usage =
            "vlg_helmtest a | b | c | d | e | sea, and stop, back, check, hide. a takes a heading too: vlg_helmtest a 90 (0 is north).";

        internal static void Command(string[] args)
        {
            Player p = Player.m_localPlayer;
            if (p == null || ZRoutedRpc.instance == null) { Print("Load a world first."); return; }
            string what = args.Length > 0 ? args[0].ToLowerInvariant() : "check";
            switch (what)
            {
                case "stop": StopNow(p); return;
                case "back": BackNow(p); return;
                case "hide": s_panelUntil = 0f; return;
                case "sea": Sea(p); return;
                case "check": Check(p); return;
                case "a": case "b": case "c": case "d": case "e": break;
                default: Print(Usage); return;
            }
            if (s_run != null) { Print($"Test {Letter(s_run.Mode)} is still running. vlg_helmtest stop ends it."); return; }
            if (!s_ok) { Print("This test can't steer in this version of the game: no " + s_missing + ". Send me BepInEx/LogOutput.log."); return; }
            int mode = what[0] - 'a' + 1;
            bool away = mode == D || mode == E;
            Ship ship = away ? NearestShip(p, 40f) : ShipSeats.LeaderShip(p);
            if (ship == null) { Print(away ? "No ship within 40 m of you." : "Stand on the ship first."); return; }
            ZNetView nv = ship.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid()) return;
            ZDO z = nv.GetZDO();
            if (z.GetBool(Expedition.K_VehAway, false) || Expedition.Crew(z.m_uid).Count > 0) { Print("That ship is going to a work camp. Use another one."); return; }
            if (PlayerSteers(ship)) { Print("Let go of the rudder first."); return; }
            if (away && ship.m_players.Count > 0) { Print("Somebody is aboard. Get off, stand on the dock or the shore, and run it again."); return; }
            if (mode == E && !Net.IsServer) { Print("Test e works in a world you play alone or host: only that game can move a ship out of sight."); return; }
            if (mode == C && ship.m_players.Count < 2) { Print("Test c needs two players aboard, both with this build."); return; }
            if (mode == C && nv.IsOwner()) { Print("This PC runs the ship. The other player should type it, and you jump off when it says so."); return; }

            var r = new Watch { Mode = mode, Id = z.m_uid };
            float bow = Heading(ship.transform.forward), wind = WindTo();
            Vector3 at = ship.transform.position;
            if (float.IsNaN(wind)) { Print("The wind's direction can't be read, so the way is picked without it."); wind = bow; }
            switch (mode)
            {
                case A:
                case C:
                {
                    float want = mode == C ? bow : 0f;
                    if (args.Length > 1 && !float.TryParse(args[1], NumberStyles.Float, CI, out want)) { Print("A heading is a number of degrees: 0 north, 90 east."); return; }
                    want = HelmRules.Wrap(want);
                    float need = mode == A ? 900f : 700f;
                    if (mode == A && Push(ship) < 0.2f) { Print("The bow points into the wind, and sails can't turn her out of it. Turn her across the wind by hand, let go, and run it again."); return; }
                    bool ok = HelmRules.PickWay(want, bow, h => PushAt(ship, h), mode == A, need, h => Room(at, h, need, 3f), out float way, out float got);
                    if (!ok && got < 250f) { Print($"Not enough deep water from here ({Mathf.Max(0f, got):0} m at most). Sail out to open sea first."); return; }
                    if (Mathf.Abs(HelmRules.Off(want, way)) > 1f) Print($"{way:0}\u00b0 instead of {want:0}\u00b0: the nearest way with room{(mode == A ? " and wind" : "")}.");
                    if (!ok) Print($"There's only about {got:0} m of deep water that way, so it may end early.");
                    r.Heading = way;
                    break;
                }
                case B:
                    r.Heading = HelmRules.Wrap(wind + 180f);
                    if (Room(at, r.Heading, 200f, 3f) < 150f) { Print("Not enough deep water into the wind from here. Sail out to open sea first."); return; }
                    break;
                case D:
                    if (!HelmRules.PickWay(bow, bow, wind, false, 170f, h => Room(at, h, 170f, 2.5f), out r.Heading, out _)) { Print("There's no 170 m of deep water in any direction from the ship."); return; }
                    break;
                case E:
                    if (!StartClock(p, ship, z, r)) return;
                    break;
            }
            s_last = r.Id;
            s_run = r;
            Print($"Test {Letter(mode)} started. {About(mode)} vlg_helmtest stop ends it at any time.");
            Panel($"Helm test {Letter(mode)}", About(mode), 20f);
            if (mode == E) return; // moved by the clock at first
            r.Sends = 1;
            r.SentAt = Time.time;
            Send(r.Id, OpSail, mode, r.Heading, Vector3.zero);
        }

        private static string About(int mode)
        {
            switch (mode)
            {
                case A: return "Stay on deck and keep off the rudder.";
                case B: return "Stay on deck and keep off the rudder. The first 10 s show what the game does by itself.";
                case C: return "Stay on deck. The other player jumps off when it says so.";
                case D: return "Stay ashore and watch her. The first 5 s show what the game does by itself.";
                default: return "Stay where you are and look out to sea.";
            }
        }

        /// <summary>Puts the ship far out on open water, bow toward where she was moored, for the clock to bring in.</summary>
        private static bool StartClock(Player p, Ship ship, ZDO z, Watch r)
        {
            ZNetView nv = ship.GetComponent<ZNetView>();
            Vector3 at = ship.transform.position;
            foreach (float far in new[] { 450f, 650f, 850f })
            {
                if (!HelmRules.PickWay(Heading(ship.transform.forward), 0f, 0f, false, far, h => Room(at, h, far, 2.5f), out float outward, out _)) break;
                Vector3 to = at + Dir(outward) * far;
                if (ZNetScene.InActiveArea(to, ZNet.instance.GetReferencePosition())) continue; // still loaded that far off
                nv.ClaimOwnership();
                NoteHome(z, ship);
                r.To = at;
                r.Heading = HelmRules.Wrap(outward + 180f);
                r.ClockPos = new Vector3(to.x, at.y, to.z);
                r.ClockRot = Quaternion.Euler(0f, r.Heading, 0f);
                r.ClockFrom = Time.time;
                z.Set(K_Began, Orders.Now); // so "back" knows a round of tests is on
                z.Set(K_Mode, 0);
                ship.m_body.linearVelocity = Vector3.zero;
                ship.m_body.angularVelocity = Vector3.zero;
                ship.transform.position = r.ClockPos;
                ship.transform.rotation = r.ClockRot;
                ship.m_body.position = r.ClockPos;
                ship.m_body.rotation = r.ClockRot;
                z.SetPosition(r.ClockPos);
                z.SetRotation(r.ClockRot);
                Note($"E begins: moored at {at.x:0}, {at.z:0}, put {far:0} m out at {to.x:0}, {to.z:0}");
                return true;
            }
            Print("There's no straight 450 m of deep water out from here, or the game keeps the sea loaded further than that. Try a more open shore.");
            return false;
        }

        private static Ship NearestShip(Player p, float within)
        {
            Ship best = null;
            float d = within;
            foreach (IMonoUpdater u in Ship.Instances)
                if (u is Ship s && s && Vector3.Distance(s.transform.position, p.transform.position) < d) { d = Vector3.Distance(s.transform.position, p.transform.position); best = s; }
            return best;
        }

        private static void StopNow(Player p)
        {
            Ship here = ShipSeats.LeaderShip(p);
            ZDOID id = s_run != null ? s_run.Id : here != null ? here.GetComponent<ZNetView>().GetZDO().m_uid : s_last;
            if (id.IsNone()) { Print("No test to stop."); return; }
            Send(id, OpStop, 0, 0f, Vector3.zero);
            bool far = s_run != null && s_run.Mode == E && !s_run.Seen;
            if (s_run != null) Finish(null, far ? "stopped by you while she was out of view. Use: vlg_helmtest back" : "stopped by you");
            else Print("Told her to stop.");
        }

        private static void BackNow(Player p)
        {
            if (s_run != null) StopNow(p);
            if (ShipSeats.LeaderShip(p) != null) { Print("Get off the ship first: she is moved with nobody aboard."); return; }
            ZDOID id = s_last;
            if (id.IsNone() && Net.IsServer) // after a restart
                foreach (string prefab in new[] { "Karve", "VikingShip", "VikingShip_Ashlands" })
                    foreach (ZDO z in ZdoScan.All(prefab))
                        if (z != null && z.IsValid() && z.GetLong(K_HomeAt, 0L) != 0L) id = z.m_uid;
            if (id.IsNone()) { Print("No tested ship to bring back."); return; }
            Send(id, OpBack, 0, 0f, Vector3.zero);
            Print("She goes back to where she was moored before the tests, if nobody is aboard.");
        }

        private static void Check(Player p)
        {
            Print(Usage);
            Print(Names());
            Ship ship = ShipSeats.LeaderShip(p) ?? NearestShip(p, 40f);
            if (ship == null) { Print("No ship within 40 m."); return; }
            ZNetView nv = ship.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid()) return;
            ZDO z = nv.GetZDO();
            Print($"{ship.name.Replace("(Clone)", "")}: run by {Net.RunnerLabel(z.GetOwner())}, {ship.m_players.Count} aboard, bow {Heading(ship.transform.forward):0}\u00b0, wind blows to {WindTo():0}\u00b0, "
                  + $"wind push {Push(ship):0.00} (ours says {HelmRules.WindPush(Heading(ship.transform.forward), WindTo()):0.00}), {Depth(ship.transform.position):0.0} m of water, "
                  + (z.GetInt(K_Mode, 0) != 0 ? $"test {Letter(z.GetInt(K_Mode, 0))} on" : "no test on"));
        }

        // ---------- what you see, and what's written down ----------

        private static string FilePath => Path.Combine(BepInEx.Paths.BepInExRootPath, "VillagersHelmTest.txt");
        private static bool s_fileFailed;

        /// <summary>A line in the test's own file only.</summary>
        private static void Write(string line)
        {
            if (s_fileFailed) return;
            try { File.AppendAllText(FilePath, DateTime.Now.ToString("HH:mm:ss", CI) + " " + line + Environment.NewLine); }
            catch (Exception e) { s_fileFailed = true; Plugin.Log.LogWarning("Helm test: couldn't write " + FilePath + ": " + e.Message); }
        }

        /// <summary>A line in the test's file and the BepInEx log.</summary>
        private static void Note(string line)
        {
            Plugin.Log.LogInfo("Helm test: " + line);
            Write("# " + line);
        }

        /// <summary>A line in the console, the test's file and the log.</summary>
        private static void Print(string line)
        {
            if (global::Console.instance != null) global::Console.instance.Print(line);
            Note(line);
        }

        private static GameObject s_panel;
        private static Text s_head, s_body;
        private static float s_panelUntil;

        private static void Show(Watch r, float t, string line) =>
            Panel($"Helm test {Letter(r.Mode)}, {Mathf.FloorToInt(t / 60f)}:{Mathf.FloorToInt(t % 60f):00}", line + (r.Now.Length > 0 ? "\n" + r.Now : ""), 5f);

        private static void Panel(string head, string body, float seconds)
        {
            Transform root = UiKit.Root;
            if (root == null) return;
            if (s_panel == null)
            {
                s_panel = UiKit.Box(root, new Color(0.07f, 0.05f, 0.035f, 0.88f));
                s_panel.name = "VLG_HelmTest";
                RectTransform rt = UiKit.Place(s_panel, 0f, 0f, 560f, 150f);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -90f);
                s_head = UiKit.Heading(s_panel.transform, "", 16f, 8f, 528f);
                s_body = UiKit.Label(s_panel.transform, "", 16f, 40f, 528f, 106f, UiKit.SizeSmall);
            }
            if (!s_panel.activeSelf) s_panel.SetActive(true);
            if (s_head.text != head) s_head.text = head;
            if (s_body.text != body) s_body.text = body;
            s_panelUntil = Time.time + seconds;
        }

        private static void PanelTick()
        {
            if (s_panel != null && s_panel.activeSelf && Time.time > s_panelUntil) s_panel.SetActive(false);
        }

        /// <summary>Leaving a world (see WorldReset).</summary>
        internal static void ResetWorld()
        {
            s_run = null;
            s_last = ZDOID.None;
            s_hands.Clear();
            s_ranBy.Clear();
            s_steering = null;
            if (s_panel != null) UnityEngine.Object.Destroy(s_panel);
            s_panel = null;
        }
    }

    /// <summary>The helm test, in test builds only.</summary>
    internal class HelmTestCommand : Jotunn.Entities.ConsoleCommand
    {
        public override string Name => "vlg_helmtest";
        public override string Help => "Test build: steers a ship with no player at the rudder. " + HelmTest.Usage;
        public override void Run(string[] args) => HelmTest.Command(args);
        public override List<string> CommandOptionList() => new List<string> { "a", "b", "c", "d", "e", "sea", "stop", "back", "check", "hide" };
    }
}
#endif
