using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Mining expeditions. You build a Work camp near ore deposits somewhere you've travelled to. Whenever the camp's area
    /// is loaded, it notes the deposits around it and how much ore each holds. A miner whose owner has an open camp with ore
    /// their pickaxe can break needs a way there: a karve or longship moored at the settlement's Dock (a building sign set
    /// to Dock), or else a cart in the settlement. They walk to it and leave with it: they, their pack and the vehicle move
    /// out to the camp, where nobody's game runs them unless you go there. After ExpeditionMinutes the server brings them
    /// and the vehicle back to where they left, with a load of ore taken from the camp's deposits (a deposit worked out is
    /// removed from the world). The ore stays in the vehicle until the miner has carried it all to the chests.
    /// </summary>
    internal static class Expedition
    {
        public const string CampPrefab = "VLG_WorkCamp";
        private const string CampsRpc = "VLG_Camps";
        private const string K_PackLink = "vlg_pack";

        public const int Home = 0, Away = 1, Back = 2;
        internal static readonly int K_State = "vlg_exp".GetStableHashCode();
        internal static readonly int K_Camp = "vlg_exp_camp".GetStableHashCode();
        internal static readonly int K_BackAt = "vlg_exp_back".GetStableHashCode();
        internal static readonly int K_Load = "vlg_exp_load".GetStableHashCode();
        internal static readonly int K_Tier = "vlg_exp_tier".GetStableHashCode();
        internal static readonly int K_DockAt = "vlg_exp_dock".GetStableHashCode(); // where they left from, and come back to
        internal static readonly int K_Haul = "vlg_exp_haul".GetStableHashCode();   // the whole load, for the saga
        private const string K_VehicleLink = "vlg_exp_vehicle";
        internal static readonly int K_VehAway = "vlg_veh_away".GetStableHashCode();  // on the vehicle: out at a camp
        internal static readonly int K_VehHome = "vlg_veh_home".GetStableHashCode();
        internal static readonly int K_VehRot = "vlg_veh_rot".GetStableHashCode();
        internal static readonly int K_PackAway = "vlg_away".GetStableHashCode();
        internal static readonly int K_Escort = "vlg_exp_escort".GetStableHashCode(); // 0.86.0: a guard along on a crypt run
        internal static readonly int K_CryptTrip = "vlg_exp_crypt".GetStableHashCode();
        internal static readonly int K_Crypt = "vlg_camp_crypt".GetStableHashCode(); // 0.86.0: the camp stands by a sunken crypt
        internal const string EscortRpc = "VLG_Escort";

        internal static readonly int K_Veins = "vlg_camp_veins".GetStableHashCode();
        internal static readonly int K_Closed = "vlg_camp_closed".GetStableHashCode();

        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        public static bool On => VillagerConfig.Expeditions.Value;

        // ---------- a villager's state ----------

        public static int State(Villager v) => v != null && v.IsValid ? v.Zdo.GetInt(K_State, Home) : Home;
        public static bool IsAway(Villager v) => State(v) == Away;

        private static float MinutesLeft(ZDO z) =>
            Mathf.Max(0f, (z.GetLong(K_BackAt, 0L) - Orders.Now) / (float)TimeSpan.TicksPerMinute);

        // ---------- camps, as the server tells every game ----------

        internal class Camp
        {
            public Vector3 Pos;
            public long Creator;
            public bool Open;
            public int[] OreByTier = new int[8];
            public string Ores = "";
            public int Miners;
            public float NextBack = -1f;
            public bool Crypt; // 0.86.0

            public int OreFor(int tier)
            {
                int n = 0;
                for (int i = 0; i <= Mathf.Clamp(tier, 0, 7); i++) n += OreByTier[i];
                return n;
            }
        }

        private static List<Camp> s_camps = new List<Camp>();
        public static IReadOnlyList<Camp> Camps => s_camps;

        /// <summary>
        /// The nearest open camp of this villager's owner with ore their pickaxe tier can break, or (0.86.0) by a crypt
        /// when enough guards in bronze or better can go along.
        /// </summary>
        public static Camp CampFor(Villager v, int tier, bool guards)
        {
            if (!On || v == null) return null;
            Camp best = null;
            float bd = float.MaxValue;
            foreach (Camp c in s_camps)
            {
                if (!c.Open || c.Creator != v.OwnerId) continue;
                if (!(c.Crypt && guards) && c.OreFor(tier) <= 0) continue;
                float d = Vector3.Distance(c.Pos, v.Center);
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }

        public static bool AnyCampFor(Villager v) => On && v != null && s_camps.Any(c => c.Open && c.Creator == v.OwnerId && (c.Crypt || c.OreFor(7) > 0));

        // ---------- 0.86.0: crypt runs and their guards ----------

        private static float s_bronzeChest = -1f, s_bronzeLegs = -1f;

        private static float ArmorOf(int hash)
        {
            if (hash == 0 || ObjectDB.instance == null) return 0f;
            GameObject go = ObjectDB.instance.GetItemPrefab(hash);
            ItemDrop d = go ? go.GetComponent<ItemDrop>() : null;
            return d != null ? d.m_itemData.m_shared.m_armor : 0f;
        }

        /// <summary>A guard wearing a chest and legs of bronze or better (as much armor as the bronze ones, or more).</summary>
        public static bool InBronze(Villager g)
        {
            if (g == null || !g.IsValid) return false;
            if (s_bronzeChest < 0f) { s_bronzeChest = ArmorOf("ArmorBronzeChest".GetStableHashCode()); s_bronzeLegs = ArmorOf("ArmorBronzeLegs".GetStableHashCode()); }
            if (s_bronzeChest <= 0f) return false;
            return ArmorOf(g.Zdo.GetInt(ZDOVars.s_chestItem, 0)) >= s_bronzeChest && ArmorOf(g.Zdo.GetInt(ZDOVars.s_legItem, 0)) >= s_bronzeLegs;
        }

        /// <summary>Guards of this settlement who can go along on a crypt run: at work, at home, in bronze or better.</summary>
        public static List<Villager> Escorts(Villager miner) =>
            Villager.Instances.Where(g => g && g != miner && g.IsValid && g.Job == Villager.JobType.Guard && g.CurrentMode == Villager.Mode.Work
                    && g.HasHome && Vector3.Distance(g.HomePos, miner.Center) < 3f && State(g) == Home && !g.InCombat && InBronze(g))
                .OrderBy(g => Vector3.Distance(g.transform.position, miner.transform.position)).ToList();

        public static int GuardsNeeded => Mathf.Max(0, VillagerConfig.ExpeditionCryptGuards.Value);

        /// <summary>A guard told to go along: moves out to the camp with the miner (on the game that runs the guard).</summary>
        internal static void RPC_Escort(Villager g, Vector3 camp, long backAt, Vector3 board)
        {
            if (!g.IsRunHere || State(g) != Home) return;
            g.Zdo.Set(K_Escort, true);
            g.Zdo.Set(K_DockAt, board);
            Speech.Say(g, "I'll watch your back down there.");
            SendAway(g, camp, backAt);
        }

        public static Camp CampAt(Vector3 pos) => s_camps.FirstOrDefault(c => (c.Pos - pos).sqrMagnitude < 4f);

        // ---------- registration ----------

        internal static void Register()
        {
            ZRoutedRpc.instance.Register<string>(CampsRpc, RPC_Camps);
            ZRoutedRpc.instance.Register<ZDOID>(CampNoticeRpc, RPC_CampNotice); // 0.96.3
        }

        internal static void ResetWorld()
        {
            s_camps = new List<Camp>();
            s_campScan.Reset();
            s_campList.Clear();
            s_campListed = false;
            s_sendAt = 0f;
        }

        public static void RegisterPieces()
        {
            // The work camp: a banner by a campfire.
            GameObject camp = PrefabManager.Instance.CreateClonedPrefab(CampPrefab, "piece_banner01");
            if (camp != null)
            {
                try { Blueprint.Build(camp, Blueprint.Parse("piece_banner01;Misc;0;0;0;0;0;0;1;null;1;1;1\nfire_pit;Misc;1.8;0;0.4;0;0;0;1;null;1;1;1"), 0); }
                catch (Exception e) { Plugin.Log.LogWarning("Villagers: the work camp's fire didn't build: " + e.Message); }
                camp.AddComponent<WorkCamp>();
                PieceKit.RenderIcon(camp); // 0.94.0 (again once the tent is on)
                PieceManager.Instance.AddPiece(new CustomPiece(camp, false, new PieceConfig
                {
                    Name = "Work camp",
                    Description = "A camp for your miners, built near ore deposits anywhere in the world. Miners of yours go on expeditions to it " +
                                  "and come back with ore. Visit it once so it can see the deposits around it.",
                    PieceTable = "Hammer",
                    Category = "Misc",
                    Requirements = new[]
                    {
                        new RequirementConfig { Item = "Wood", Amount = 10, Recover = true },
                        new RequirementConfig { Item = "Stone", Amount = 4, Recover = true },
                    }
                }));
            }
            Plugin.Log.LogInfo("Work camp registered");
        }

        // ---------- 0.93.0: the camp's tent, from Hildir's or Haldor's camp ----------
        // The traders' tents aren't pieces of their own: each is part of its whole location, which the game only loads
        // with a world. So once the locations are known, the tent is copied out of the location (only what's drawn) onto
        // the work camp, the banner's own look is hidden, and the fire moves in front of the tent. Without one, the camp
        // stays a banner by a fire.

        private static bool s_tentTried;
        private static readonly string[] TentFrom = { "Hildir_camp", "Vendor_BlackForest" };

        internal static void AddTent()
        {
            if (s_tentTried) return;
            s_tentTried = true;
            try
            {
                GameObject camp = PrefabManager.Instance.GetPrefab(CampPrefab);
                if (camp == null || ZoneSystem.instance == null) return;
                foreach (string name in TentFrom)
                {
                    ZoneSystem.ZoneLocation loc = ZoneSystem.instance.m_locations.FirstOrDefault(l => l != null && l.m_prefabName == name);
                    if (loc == null || !loc.m_prefab.IsValid) continue;
                    loc.m_prefab.Load(); // kept loaded: the copy draws with the location's own meshes
                    GameObject src = loc.m_prefab.Asset;
                    if (src == null) continue;
                    Transform tent = null;
                    float best = 0f;
                    foreach (Transform t in src.GetComponentsInChildren<Transform>(true))
                    {
                        if (t == src.transform || t.name.IndexOf("tent", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (t.parent != null && t.parent != src.transform && t.parent.name.IndexOf("tent", StringComparison.OrdinalIgnoreCase) >= 0) continue; // the outermost
                        if (!PieceKit.MeshBounds(t, t.gameObject, out Bounds tb)) continue;
                        float size = tb.size.x * tb.size.z;
                        if (size > best) { best = size; tent = t; }
                    }
                    if (tent == null)
                    {
                        Plugin.Log.LogInfo($"Villagers: no tent found in {name}; its parts: " +
                            string.Join(", ", src.transform.Cast<Transform>().Select(t => t.name).Take(60)));
                        continue;
                    }
                    PutTent(camp, tent, name);
                    return;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Villagers: couldn't put a tent on the work camp, it stays a banner: " + e.Message); }
        }

        private static void PutTent(GameObject camp, Transform tent, string from)
        {
            GameObject look = UnityEngine.Object.Instantiate(tent.gameObject, camp.transform, false);
            look.name = "tent (look)";
            PieceKit.Strip(look);
            look.transform.localPosition = Vector3.zero;
            look.transform.localRotation = Quaternion.identity;
            look.transform.localScale = tent.lossyScale;
            look.SetActive(true);
            if (!PieceKit.MeshBounds(camp.transform, look, out Bounds b)) { UnityEngine.Object.DestroyImmediate(look); return; }
            // Standing on the ground, centred on the camp's spot.
            look.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            // Something to bump into: a box round the tent, on its own (the copy may be scaled).
            if (PieceKit.MeshBounds(camp.transform, look, out Bounds placed))
            {
                var solid = new GameObject("tent collider (look)");
                solid.transform.SetParent(camp.transform, false);
                BoxCollider box = solid.AddComponent<BoxCollider>();
                box.center = placed.center;
                box.size = placed.size;
            }
            // The banner's own look goes; the fire sits in front of the tent's opening side (its +z).
            foreach (Renderer r in camp.GetComponentsInChildren<Renderer>(true))
            {
                Transform t = r.transform;
                bool ours = false;
                for (Transform p = t; p != null && p != camp.transform; p = p.parent)
                    if (p.name.EndsWith("(look)", StringComparison.Ordinal)) { ours = true; break; }
                if (!ours) r.enabled = false;
            }
            Transform fire = camp.transform.Find("fire_pit (look)");
            if (fire != null) fire.localPosition = new Vector3(0f, fire.localPosition.y, b.size.z / 2f + 1.8f);
            PieceKit.RenderIcon(camp); // 0.94.0: the hammer menu shows the tent
            Plugin.Log.LogInfo($"Villagers: the work camp has {from}'s tent ({tent.name}, {b.size.x:0.0} x {b.size.z:0.0} m)");
        }

        // ---------- the miner's side (whoever runs the villager) ----------

        // ---------- vehicles: a karve or longship at the dock, or a cart ----------

        private static readonly int[] s_ships = { "Karve".GetStableHashCode(), "VikingShip".GetStableHashCode(), "VikingShip_Ashlands".GetStableHashCode() };
        private static readonly int s_cart = "Cart".GetStableHashCode();
        private static System.Reflection.FieldInfo s_carts;

        /// <summary>How a miner gets to the camp: the vehicle, where to board it, and what walking there times out on.</summary>
        internal class Ride
        {
            public ZNetView Vehicle;
            public bool Sea;
            public Vector3 Board;
            public UnityEngine.Object Key;
            public string Name => Sea ? (Vehicle.GetZDO().GetPrefab() == s_ships[0] ? "karve" : "longship") : "cart";
        }

        private static bool Free(ZNetView nv) => nv != null && nv.IsValid() && !nv.GetZDO().GetBool(K_VehAway, false);

        private static IEnumerable<Vagon> Carts()
        {
            if (s_carts == null) s_carts = HarmonyLib.AccessTools.Field(typeof(Vagon), "m_instances");
            return (s_carts?.GetValue(null) as List<Vagon>) ?? Enumerable.Empty<Vagon>();
        }

        /// <summary>A free karve or longship moored at one of the settlement's Docks, else a free cart in the settlement; or null.</summary>
        public static Ride FindRide(Villager v)
        {
            foreach (RoleSign sign in DockSigns.In(v.Center, v.Radius).OrderBy(x => Vector3.Distance(x.transform.position, v.transform.position)))
                foreach (IMonoUpdater u in Ship.Instances)
                {
                    if (!(u is Ship ship) || !ship || !ship.CanBeRemoved()) continue; // nobody aboard
                    ZNetView nv = ship.GetComponent<ZNetView>();
                    if (!Free(nv) || Array.IndexOf(s_ships, nv.GetZDO().GetPrefab()) < 0) continue;
                    if (Vector3.Distance(ship.transform.position, sign.transform.position) > sign.Reach + 15f) continue;
                    FishSpots.Spot edge = DockSigns.Spots(sign).OrderBy(e => Vector3.Distance(e.Stand, ship.transform.position)).FirstOrDefault();
                    return new Ride
                    {
                        Vehicle = nv, Sea = true,
                        Board = edge != null ? edge.Stand : sign.transform.position,
                        Key = edge != null && edge.Key ? (UnityEngine.Object)edge.Key : sign,
                    };
                }
            foreach (Vagon cart in Carts())
            {
                if (!cart || cart.InUse()) continue;
                ZNetView nv = cart.GetComponent<ZNetView>();
                if (!Free(nv) || nv.GetZDO().GetPrefab() != s_cart || Vector3.Distance(cart.transform.position, v.Center) > v.Radius) continue;
                return new Ride { Vehicle = nv, Sea = false, Board = cart.transform.position, Key = cart };
            }
            return null;
        }

        /// <summary>Still there, free and near where the miner boards it.</summary>
        public static bool StillOk(Ride r) =>
            r != null && Free(r.Vehicle) && Vector3.Distance(r.Vehicle.transform.position, r.Board) < (r.Sea ? 40f : 4f)
            && !(r.Sea && r.Vehicle.GetComponent<Ship>() is Ship s && !s.CanBeRemoved())
            && !(!r.Sea && r.Vehicle.GetComponent<Vagon>() is Vagon c && c.InUse());

        // ---------- 0.95.0: setting off ----------
        // Before vanishing to the camp, they're seen to go: a boat sails out about 30 m from the dock with the miner aboard
        // (stopping early before shallows), a cart is pulled about 30 m towards the camp. Runs every frame on the game that
        // runs the miner; the miner's job waits for it to finish, then departs as before.

        internal class Launch
        {
            public Villager V;
            public Ride Ride;
            public Vector3 Dir, Start, WalkTo;
            public Vector3 Deck;   // the boat's deck, in the boat's own space
            public float Speed, Began;
            public bool Done;
        }

        private static readonly List<Launch> s_launches = new List<Launch>();
        private const float LaunchDistance = 30f;

        public static Launch StartLaunch(Villager v, Ride ride, Vector3 campPos)
        {
            ZNetView nv = ride.Vehicle;
            nv.ClaimOwnership();
            Rigidbody rb = nv.GetComponent<Rigidbody>();
            if (rb != null) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true; }
            Transform t = nv.transform;
            var l = new Launch { V = v, Ride = ride, Start = t.position, Began = Time.time };
            Vector3 dir;
            if (ride.Sea)
            {
                dir = t.position - ride.Board; // out from the dock
                dir.y = 0f;
                if (dir.sqrMagnitude < 1f) { dir = t.forward; dir.y = 0f; }
                // The deck: the highest part of the boat under its middle.
                l.Deck = new Vector3(0f, 1f, 0f);
                float best = float.MinValue;
                foreach (RaycastHit h in Physics.RaycastAll(t.position + Vector3.up * 8f, Vector3.down, 12f))
                    if (h.collider != null && h.collider.GetComponentInParent<ZNetView>() == nv && !h.collider.isTrigger && h.point.y > best)
                    { best = h.point.y; l.Deck = t.InverseTransformPoint(h.point); }
            }
            else
            {
                dir = campPos - t.position;
                dir.y = 0f;
                l.WalkTo = v.transform.position + dir.normalized * LaunchDistance;
            }
            l.Dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
            s_launches.Add(l);
            return l;
        }

        private static void LaunchTick()
        {
            for (int i = s_launches.Count - 1; i >= 0; i--)
            {
                Launch l = s_launches[i];
                ZNetView nv = l.Ride != null ? l.Ride.Vehicle : null;
                if (l.Done || l.V == null || !l.V.IsRunHere || nv == null || !nv.IsValid()) { l.Done = true; s_launches.RemoveAt(i); continue; }
                try { if (l.Ride.Sea ? Sail(l, nv) : Pull(l, nv)) { l.Done = true; s_launches.RemoveAt(i); } }
                catch (Exception e) { VLog.Once("launch", "Villagers: setting off went wrong, they leave at once: " + e.Message); l.Done = true; s_launches.RemoveAt(i); }
            }
        }

        /// <summary>True when they're far enough out.</summary>
        private static bool Sail(Launch l, ZNetView nv)
        {
            float dt = Time.deltaTime;
            Transform t = nv.transform;
            l.Speed = Mathf.MoveTowards(l.Speed, 5f, 1.5f * dt);
            Vector3 next = t.position + l.Dir * l.Speed * dt;
            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : t.position.y;
            bool shallow = ZoneSystem.instance != null && ZoneSystem.instance.GetGroundHeight(next + l.Dir * 6f, out float g) && g > water - 1.2f;
            if (!shallow)
            {
                t.position = next;
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(l.Dir, Vector3.up), 25f * dt);
                nv.GetZDO().SetPosition(next);
                nv.GetZDO().SetRotation(t.rotation);
            }
            // The miner rides on the deck.
            Vector3 deck = t.TransformPoint(l.Deck) + Vector3.up * 0.1f;
            l.V.StopMoving();
            l.V.transform.position = deck;
            Rigidbody body = l.V.GetComponent<Rigidbody>();
            if (body) { body.position = deck; body.velocity = Vector3.zero; }
            Vector3 moved = t.position - l.Start; moved.y = 0f;
            return shallow || moved.magnitude >= LaunchDistance || Time.time - l.Began > 25f;
        }

        /// <summary>The cart follows the miner a couple of metres behind; true when they've walked far enough (or got stuck).</summary>
        private static bool Pull(Launch l, ZNetView nv)
        {
            Transform t = nv.transform;
            Vector3 me = l.V.transform.position;
            Vector3 behind = me - l.Dir * 2.4f;
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetSolidHeight(behind, out float h, 1000)) behind.y = h + 0.1f;
            t.position = Vector3.Lerp(t.position, behind, 8f * Time.deltaTime);
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(l.Dir, Vector3.up), 90f * Time.deltaTime);
            nv.GetZDO().SetPosition(t.position);
            nv.GetZDO().SetRotation(t.rotation);
            Vector3 moved = me - l.Start; moved.y = 0f;
            return moved.magnitude >= LaunchDistance - 3f || Time.time - l.Began > 30f;
        }

        /// <summary>Sends the villager, their pack and the vehicle to the camp. Runs on the game that runs the villager.</summary>
        public static bool Depart(Villager v, Camp camp, int tier, Ride ride, List<Villager> escorts, bool launched = false)
        {
            if (!v.IsRunHere || !(launched ? ride != null && ride.Vehicle != null && ride.Vehicle.IsValid() : StillOk(ride))) return false;
            ZDO z = v.Zdo;
            long backAt = Orders.Now + (long)(Mathf.Max(1f, VillagerConfig.ExpeditionMinutes.Value) * TimeSpan.TicksPerMinute);
            bool crypt = escorts != null;
            z.Set(K_Tier, tier);
            z.Set(K_Load, "");
            z.Set(K_Haul, "");
            z.Set(K_CryptTrip, crypt);
            z.Set(K_DockAt, ride.Board);

            // The vehicle goes too: noted where it stood, then out to the camp.
            ZNetView nv = ride.Vehicle;
            nv.ClaimOwnership();
            ZDO vz = nv.GetZDO();
            vz.Set(K_VehHome, nv.transform.position);
            vz.Set(K_VehRot, nv.transform.rotation.eulerAngles);
            vz.Set(K_VehAway, true);
            Vector3 park = camp.Pos + new Vector3(5f, 0.5f, 5f);
            Rigidbody rb = nv.GetComponent<Rigidbody>();
            if (rb != null) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true; }
            nv.transform.position = park;
            vz.SetPosition(park);
            ZdoLinks.Set(z, K_VehicleLink, vz.m_uid);
            vz.SetOwner(0L);

            Speech.Say(v, crypt ? $"Down into the crypt for iron. Guards, to the {ride.Name}!" : $"Off to the camp by {ride.Name}. Back with ore!");
            if (VLog.On) VLog.Job(v, "expedition", $"left for the work camp at {camp.Pos:F0} by {ride.Name}{(crypt ? $" (a crypt run, {escorts.Count} guards along)" : "")}");
            if (crypt) foreach (Villager g in escorts) g.m_nview.InvokeRPC(EscortRpc, camp.Pos, backAt, ride.Board);
            SendAway(v, camp.Pos, backAt);
            return true;
        }

        /// <summary>Moves a villager and their pack out to the camp, with nobody running them.</summary>
        private static void SendAway(Villager v, Vector3 campPos, long backAt)
        {
            ZDO z = v.Zdo;
            z.Set(K_State, Away);
            z.Set(K_Camp, campPos);
            z.Set(K_BackAt, backAt);
            Vector2 r = UnityEngine.Random.insideUnitCircle * 3f;
            Vector3 at = campPos + new Vector3(r.x, 0.2f, r.y);
            ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(z, K_PackLink));
            if (pack != null)
            {
                pack.Set(K_PackAway, true);
                pack.SetPosition(at + Vector3.up);
                GameObject pgo = ZNetScene.instance.FindInstance(pack.m_uid);
                if (pgo) pgo.transform.position = at + Vector3.up;
                pack.SetOwner(0L);
            }
            v.StopMoving();
            z.SetPosition(at);
            v.transform.position = at;
            z.SetOwner(0L); // nobody runs them out there unless a player goes to the camp
        }

        /// <summary>What's still in the vehicle, by item.</summary>
        public static Dictionary<string, int> LoadLeft(Villager v) => ParseLoad(v.Zdo.GetString(K_Load, "")).ToDictionary(kv => kv.Key, kv => kv.Value);

        public static void SetLoadLeft(Villager v, Dictionary<string, int> load) =>
            v.Zdo.Set(K_Load, string.Join(",", load.Where(kv => kv.Value > 0).Select(kv => kv.Key + ":" + kv.Value)));

        /// <summary>The vehicle they came back with, if it's loaded here (for walking to it).</summary>
        public static GameObject VehicleOf(Villager v)
        {
            ZDOID id = ZdoLinks.Get(v.Zdo, K_VehicleLink);
            return id.IsNone() || ZNetScene.instance == null ? null : ZNetScene.instance.FindInstance(id);
        }

        /// <summary>The trip is over: everything carried in. Says so and notes it in the saga.</summary>
        public static void FinishTrip(Villager v)
        {
            if (!v.IsRunHere || State(v) != Back) return;
            string haul = v.Zdo.GetString(K_Haul, "");
            var got = ParseLoad(haul).Select(kv => $"{kv.Value} {UiKit.ItemName(kv.Key)}").ToList();
            v.Zdo.Set(K_State, Home);
            v.Zdo.Set(K_Load, "");
            v.Zdo.Set(K_Haul, "");
            ZdoLinks.Clear(v.Zdo, K_VehicleLink);
            WorkLog.Add(v, "#expedition", 1);
            foreach (KeyValuePair<string, int> kv in ParseLoad(haul)) WorkLog.Add(v, "#expore", kv.Value);
            Leveling.Work(v, 3f);
            string what = got.Count > 0 ? string.Join(", ", got) : "nothing: the camp's deposits were worked out";
            Speech.Say(v, got.Count > 0 ? $"That's the last of it: {what}." : "The camp's dry. Nothing left out there.");
            Saga.Note(v.Center, $"{v.FullName} came back from the work camp with {what}");
        }

        /// <summary>Back with a different job than miner: the load goes into their pack (what doesn't fit, at their feet).</summary>
        public static void Unload(Villager v)
        {
            if (!v.IsRunHere || State(v) != Back || v.Job == Villager.JobType.Miner || !v.PackReady) return;
            foreach (KeyValuePair<string, int> kv in LoadLeft(v)) ItemUtil.AddOrDrop(v.Pack, kv.Key, kv.Value, v.transform.position);
            FinishTrip(v);
        }

        /// <summary>From the villager's AI while away (only when a player's game has the camp loaded): they work the camp.</summary>
        public static void AwayTick(Villager v)
        {
            v.StopMoving();
            float left = MinutesLeft(v.Zdo);
            v.SetStatus(left > 0f ? $"working the camp; back in {Mathf.CeilToInt(left)} min" : "packing up at the camp; sails home once you leave");
        }

        // ---------- the server ----------

        // 0.96.3: the server lists the camps once when the world starts (for camps from before a restart); after that each
        // camp tells it when it's placed or loaded and after it looks at its deposits (Notice), and camps taken down drop out.
        private static readonly ZdoScan s_campScan = new ZdoScan(CampPrefab, float.PositiveInfinity);
        private static readonly List<ZDO> s_campList = new List<ZDO>();
        private static bool s_campListed;
        private const string CampNoticeRpc = "VLG_CampNotice";

        /// <summary>0.96.3: from a camp's own game: this camp is here (or its deposits changed).</summary>
        internal static void Notice(ZNetView nv)
        {
            if (nv == null || !nv.IsValid() || ZRoutedRpc.instance == null) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.instance.GetServerPeerID(), CampNoticeRpc, nv.GetZDO().m_uid);
        }

        private static void RPC_CampNotice(long sender, ZDOID id)
        {
            if (!Net.IsServer || ZDOMan.instance == null) return;
            AddCamp(ZDOMan.instance.GetZDO(id));
            s_sendAt = Mathf.Min(s_sendAt, Time.time + 1f); // tell everyone soon
        }

        private static void AddCamp(ZDO z)
        {
            if (z == null || !z.IsValid()) return;
            for (int i = 0; i < s_campList.Count; i++) if (s_campList[i] == z) return;
            s_campList.Add(z);
        }
        private static float s_sendAt, s_returnAt;
        private static readonly List<ZDO> s_temp = new List<ZDO>();
        private static readonly HashSet<ZoneSystem.SectorIndex> s_visited = new HashSet<ZoneSystem.SectorIndex>();

        internal static void Tick()
        {
            ClientTick();
            LaunchTick(); // 0.95.0
            if (!Net.IsServer || ZDOMan.instance == null || ZRoutedRpc.instance == null) return;
            if (!s_campListed)
            {
                s_campScan.Step();
                if (!s_campScan.Ready) return;
                foreach (ZDO z in s_campScan.Last) AddCamp(z);
                s_campListed = true;
            }
            if (Time.time >= s_returnAt)
            {
                s_returnAt = Time.time + 2f;
                ReturnDue();
            }
            if (Time.time >= s_sendAt)
            {
                s_sendAt = Time.time + 10f;
                ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, CampsRpc, CampsText());
            }
        }

        private static string CampsText()
        {
            List<ZDO> villagers = Ownership.AllVillagers ?? new List<ZDO>();
            var sb = new StringBuilder();
            s_campList.RemoveAll(z => z == null || !z.IsValid()); // taken down
            foreach (ZDO c in s_campList)
            {
                if (c == null || !c.IsValid()) continue;
                Vector3 p = c.GetPosition();
                var byTier = new int[8];
                var ores = new Dictionary<string, int>();
                foreach (Vein vein in ParseVeins(c.GetString(K_Veins, "")))
                    foreach (KeyValuePair<string, float> kv in vein.Ore)
                    {
                        int n = Mathf.FloorToInt(kv.Value);
                        byTier[Mathf.Clamp(vein.Tier, 0, 7)] += n;
                        ores.TryGetValue(kv.Key, out int had);
                        ores[kv.Key] = had + n;
                    }
                int miners = 0;
                float next = -1f;
                foreach (ZDO v in villagers)
                {
                    if (v == null || !v.IsValid() || v.GetInt(K_State, Home) != Away || v.GetBool(K_Escort, false)
                        || (v.GetVec3(K_Camp, Vector3.zero) - p).sqrMagnitude > 4f) continue;
                    miners++;
                    float left = MinutesLeft(v);
                    if (next < 0f || left < next) next = left;
                }
                sb.Append(p.x.ToString("0.##", CI)).Append(',').Append(p.y.ToString("0.##", CI)).Append(',').Append(p.z.ToString("0.##", CI)).Append('|')
                  .Append(c.GetLong(ZDOVars.s_creator, 0L)).Append('|').Append(c.GetBool(K_Closed, false) ? 0 : 1).Append('|')
                  .Append(string.Join(",", byTier)).Append('|')
                  .Append(string.Join("+", ores.Where(kv => kv.Value > 0).Select(kv => kv.Key + "=" + kv.Value))).Append('|')
                  .Append(miners).Append('|').Append(next.ToString("0.#", CI)).Append('|').Append(c.GetBool(K_Crypt, false) ? 1 : 0).Append(';');
            }
            return sb.ToString();
        }

        private static void RPC_Camps(long sender, string text)
        {
            var list = new List<Camp>();
            foreach (string row in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = row.Split('|');
                if (f.Length < 7) continue;
                try
                {
                    string[] p = f[0].Split(',');
                    var c = new Camp
                    {
                        Pos = new Vector3(float.Parse(p[0], CI), float.Parse(p[1], CI), float.Parse(p[2], CI)),
                        Creator = long.Parse(f[1], CI),
                        Open = f[2] == "1",
                        Ores = f[4],
                        Miners = int.Parse(f[5], CI),
                        NextBack = float.Parse(f[6], CI),
                    };
                    c.Crypt = f.Length > 7 && f[7] == "1";
                    string[] t = f[3].Split(',');
                    for (int i = 0; i < t.Length && i < 8; i++) c.OreByTier[i] = int.Parse(t[i], CI);
                    list.Add(c);
                }
                catch (FormatException) { }
            }
            s_camps = list;
        }

        /// <summary>Brings home every miner whose time is up and whom no player's game is running out at the camp.</summary>
        private static void ReturnDue()
        {
            List<ZDO> villagers = Ownership.AllVillagers;
            if (villagers == null) return;
            long now = Orders.Now;
            foreach (ZDO v in villagers)
            {
                if (v == null || !v.IsValid() || v.GetInt(K_State, Home) != Away || v.GetLong(K_BackAt, 0L) > now) continue;
                long owner = v.GetOwner();
                bool free = owner == 0L || owner == Net.MyUid || ZNet.instance.GetPeer(owner) == null;
                if (!free) continue; // a player is at the camp with them: once they leave
                try { Return(v); }
                catch (Exception e) { VLog.Once("exp-return", "Villagers: an expedition couldn't come back: " + e.Message); }
            }
        }

        private static void Return(ZDO v)
        {
            Vector3 campPos = v.GetVec3(K_Camp, Vector3.zero);
            ZDO camp = s_campList.FirstOrDefault(c => c != null && c.IsValid() && (c.GetPosition() - campPos).sqrMagnitude < 4f);
            var load = new Dictionary<string, int>();
            bool escort = v.GetBool(K_Escort, false), crypt = v.GetBool(K_CryptTrip, false);
            if (escort) { } // 0.86.0: a guard brings nothing back
            else if (crypt && camp != null) // 0.86.0: a crypt run: scrap iron, and no deposit is touched
                load["IronScrap"] = Mathf.Max(1, Mathf.RoundToInt(VillagerConfig.ExpeditionCryptIron.Value));
            else if (camp != null)
            {
                int tier = v.GetInt(K_Tier, 0);
                int level = Mathf.Max(1, v.GetInt(Leveling.K_Level, 1));
                float want = Mathf.Max(1f, VillagerConfig.ExpeditionOre.Value) * (1f + 0.05f * (level - 1));
                List<Vein> veins = ParseVeins(camp.GetString(K_Veins, ""));
                foreach (Vein vein in veins)
                {
                    if (want <= 0f) break;
                    if (vein.Tier > tier) continue;
                    foreach (string ore in vein.Ore.Keys.ToList())
                    {
                        if (want <= 0f) break;
                        float take = Mathf.Min(want, vein.Ore[ore]);
                        if (take <= 0f) continue;
                        vein.Ore[ore] -= take;
                        want -= take;
                        load.TryGetValue(ore, out int had);
                        load[ore] = had + Mathf.RoundToInt(take);
                    }
                    if (vein.Ore.Values.All(x => x < 1f)) { vein.Done = true; RemoveDeposit(vein); }
                }
                if (!camp.IsOwner()) camp.SetOwner(Net.MyUid);
                camp.Set(K_Veins, VeinsText(veins.Where(x => !x.Done)));
                if (camp.GetOwner() == Net.MyUid) camp.SetOwner(0L);
            }

            // Back where they left (the dock's edge, or by the cart), else beside their stone.
            Vector3 dockAt = v.GetVec3(K_DockAt, Vector3.zero);
            Vector3 to = dockAt != Vector3.zero ? dockAt : v.GetVec3(Villager.K_Home, v.GetPosition()) + new Vector3(2.5f, 0f, 2.5f);
            Vector2 r = UnityEngine.Random.insideUnitCircle * 0.5f;
            to += new Vector3(r.x, 0.3f, r.y);

            // The vehicle comes back to where it stood.
            ZDO veh = escort ? null : ZDOMan.instance.GetZDO(ZdoLinks.Get(v, K_VehicleLink));
            if (veh != null)
            {
                veh.SetOwner(Net.MyUid);
                veh.SetPosition(veh.GetVec3(K_VehHome, to));
                veh.SetRotation(Quaternion.Euler(veh.GetVec3(K_VehRot, Vector3.zero)));
                veh.Set(K_VehAway, false);
                veh.SetOwner(0L);
                if (!v.IsOwner()) v.SetOwner(Net.MyUid);
                ZdoLinks.Set(v, K_VehicleLink, veh.m_uid); // now where it stands at home
            }

            v.SetOwner(Net.MyUid);
            v.Set(K_Escort, false);
            v.Set(K_CryptTrip, false);
            v.Set(K_State, escort ? Home : Back);
            string loadText = string.Join(",", load.Where(kv => kv.Value > 0).Select(kv => kv.Key + ":" + kv.Value));
            v.Set(K_Load, loadText);
            v.Set(K_Haul, loadText);
            v.SetPosition(to);
            ZDO pack = ZDOMan.instance.GetZDO(ZdoLinks.Get(v, K_PackLink));
            if (pack != null)
            {
                pack.SetOwner(Net.MyUid);
                pack.Set(K_PackAway, false);
                pack.SetPosition(to + Vector3.up);
                pack.SetOwner(0L);
            }
            v.SetOwner(0L);
            Plugin.Log.LogInfo($"Villagers: {v.GetString(Villager.K_Name, "a miner")} came back from the work camp with {(load.Count == 0 ? "nothing" : string.Join(", ", load.Select(kv => kv.Value + " " + kv.Key)))}");
        }

        private static void RemoveDeposit(Vein vein)
        {
            Vector2s sector = ZoneSystem.GetZone(vein.Pos);
            s_temp.Clear();
            s_visited.Clear();
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    ZDOMan.instance.FindObjects(new Vector2s(sector.x + dx, sector.y + dy), s_temp, s_visited);
            foreach (ZDO z in s_temp)
            {
                if (z == null || !z.IsValid() || z.GetPrefab() != vein.Prefab || (z.GetPosition() - vein.Pos).sqrMagnitude > 1f) continue;
                z.SetOwner(Net.MyUid);
                ZDOMan.instance.DestroyZDO(z);
                return;
            }
        }

        // ---------- veins (a camp's deposits) ----------

        internal class Vein
        {
            public int Prefab;
            public Vector3 Pos;
            public int Tier;
            public Dictionary<string, float> Ore = new Dictionary<string, float>();
            public bool Done;
        }

        internal static List<Vein> ParseVeins(string s)
        {
            var list = new List<Vein>();
            foreach (string row in (s ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] f = row.Split(',');
                if (f.Length < 6) continue;
                try
                {
                    var v = new Vein
                    {
                        Prefab = int.Parse(f[0], CI),
                        Pos = new Vector3(float.Parse(f[1], CI), float.Parse(f[2], CI), float.Parse(f[3], CI)),
                        Tier = int.Parse(f[4], CI),
                    };
                    foreach (string o in f[5].Split('+'))
                    {
                        string[] kv = o.Split('=');
                        if (kv.Length == 2) v.Ore[kv[0]] = float.Parse(kv[1], CI);
                    }
                    list.Add(v);
                }
                catch (FormatException) { }
            }
            return list;
        }

        internal static string VeinsText(IEnumerable<Vein> veins)
        {
            var sb = new StringBuilder();
            foreach (Vein v in veins)
            {
                sb.Append(v.Prefab).Append(',').Append(v.Pos.x.ToString("0.##", CI)).Append(',').Append(v.Pos.y.ToString("0.##", CI)).Append(',')
                  .Append(v.Pos.z.ToString("0.##", CI)).Append(',').Append(v.Tier).Append(',')
                  .Append(string.Join("+", v.Ore.Select(kv => kv.Key + "=" + kv.Value.ToString("0.#", CI)))).Append(';');
            }
            return sb.ToString();
        }

        private static IEnumerable<KeyValuePair<string, int>> ParseLoad(string s)
        {
            foreach (string part in (s ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = part.Split(':');
                if (kv.Length == 2 && int.TryParse(kv[1], NumberStyles.Integer, CI, out int n) && n > 0) yield return new KeyValuePair<string, int>(kv[0], n);
            }
        }

        /// <summary>The metal a deposit's drops count as (what miners store, less stone and flint).</summary>
        internal static bool IsOre(string prefab) =>
            VillagerConfig.MineSet.Contains(prefab) && prefab != "Stone" && prefab != "Flint";

        /// <summary>Roughly how much of each ore a drop table gives, times as many times as it drops.</summary>
        internal static void AddDrops(DropTable t, float times, Dictionary<string, float> into)
        {
            if (t == null || t.m_drops == null || t.m_drops.Count == 0 || times <= 0f) return;
            float rolls = (t.m_oneOfEach ? 1f : (t.m_dropMin + t.m_dropMax) / 2f) * Mathf.Clamp01(t.m_dropChance);
            float total = t.m_drops.Sum(d => Mathf.Max(0f, d.m_weight));
            foreach (DropTable.DropData d in t.m_drops)
            {
                if (d.m_item == null || !IsOre(d.m_item.name)) continue;
                float share = t.m_oneOfEach ? 1f : total > 0f ? Mathf.Max(0f, d.m_weight) / total : 0f;
                float stack = (Mathf.Max(1, d.m_stackMin) + Mathf.Max(1, d.m_stackMax)) / 2f;
                into.TryGetValue(d.m_item.name, out float had);
                into[d.m_item.name] = had + times * rolls * share * stack;
            }
        }

        // ---------- vehicles out at a camp ----------

        private static float s_clientAt;

        /// <summary>
        /// A vehicle parked out at a camp is held still while its area is loaded (a ship on dry land would otherwise slide
        /// and knock itself about); back home it's let go again.
        /// </summary>
        private static void ClientTick()
        {
            if (Time.time < s_clientAt) return;
            s_clientAt = Time.time + 1f;
            foreach (IMonoUpdater u in Ship.Instances)
                if (u is Ship ship && ship) Hold(ship.GetComponent<ZNetView>());
            foreach (Vagon cart in Carts())
                if (cart) Hold(cart.GetComponent<ZNetView>());
        }

        private static void Hold(ZNetView nv)
        {
            if (nv == null || !nv.IsValid()) return;
            Rigidbody rb = nv.GetComponent<Rigidbody>();
            if (rb == null) return;
            bool away = nv.GetZDO().GetBool(K_VehAway, false);
            if (rb.isKinematic != away) rb.isKinematic = away;
        }

        // ---------- villager_debug ----------

        internal static string Describe()
        {
            int away = 0, back = 0;
            List<ZDO> all = Ownership.AllVillagers;
            if (all != null)
                foreach (ZDO v in all)
                {
                    int st = v != null && v.IsValid() ? v.GetInt(K_State, Home) : Home;
                    if (st == Away) away++;
                    else if (st == Back) back++;
                }
            return $"Expeditions: {(On ? "on" : "off")}, {s_camps.Count} camp(s) known here, {away} miner(s) away, {back} back and unloading";
        }
    }

    /// <summary>
    /// The work camp: notes the ore deposits around it when its area is loaded: twice (once the nearest have loaded, and
    /// again once the rest of the area has), then not again until the next time the area loads.
    /// </summary>
    public class WorkCamp : MonoBehaviour, Hoverable, Interactable
    {
        private ZNetView m_nview;
        private Piece m_piece;
        private float m_scanAt;
        private int m_scans;
        private bool m_noticed;

        private bool IsValid => m_nview != null && m_nview.IsValid();

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
            m_piece = GetComponent<Piece>();
            m_scanAt = Time.time + 3f;
        }

        private void Update()
        {
            if (!m_noticed && IsValid) { m_noticed = true; Expedition.Notice(m_nview); } // 0.96.3: placed or loaded
            if (m_scans >= 2 || !IsValid || !m_nview.IsOwner() || Time.time < m_scanAt) return;
            m_scans++;
            m_scanAt = Time.time + 20f;
            try { Scan(); }
            catch (Exception e) { VLog.Once("camp-scan", "Villagers: the work camp couldn't look at its deposits: " + e.Message); }
        }

        /// <summary>The deposits within ExpeditionCampRadius, how much ore each holds; a deposit already worked keeps what's left.</summary>
        private void Scan()
        {
            float r = Mathf.Max(5f, VillagerConfig.ExpeditionCampRadius.Value);
            Vector3 c = transform.position;
            Dictionary<string, Expedition.Vein> old = Expedition.ParseVeins(m_nview.GetZDO().GetString(Expedition.K_Veins, ""))
                .GroupBy(v => VeinKey(v.Prefab, v.Pos)).ToDictionary(g => g.Key, g => g.First());
            var veins = new List<Expedition.Vein>();

            void Add(Component d, int tier, DropTable t, float times)
            {
                ZNetView nv = d.GetComponent<ZNetView>();
                if (nv == null || !nv.IsValid() || Vector3.Distance(d.transform.position, c) > r) return;
                var ore = new Dictionary<string, float>();
                Expedition.AddDrops(t, times, ore);
                if (ore.Count == 0 || ore.Values.Sum() < 1f) return;
                var vein = new Expedition.Vein { Prefab = nv.GetZDO().GetPrefab(), Pos = d.transform.position, Tier = tier, Ore = ore };
                if (old.TryGetValue(VeinKey(vein.Prefab, vein.Pos), out Expedition.Vein was))
                    foreach (string k in vein.Ore.Keys.ToList())
                        if (was.Ore.TryGetValue(k, out float left)) vein.Ore[k] = Mathf.Min(vein.Ore[k], left);
                veins.Add(vein);
            }
            foreach (MineRock5 m in FindObjectsByType<MineRock5>(FindObjectsSortMode.None))
                if (m && Vector3.Distance(m.transform.position, c) <= r) Add(m, m.m_minToolTier, m.m_dropItems, Mathf.Max(1, m.GetComponentsInChildren<Collider>().Length));
            foreach (MineRock m in FindObjectsByType<MineRock>(FindObjectsSortMode.None))
                if (m && Vector3.Distance(m.transform.position, c) <= r) Add(m, m.m_minToolTier, m.m_dropItems, Mathf.Max(1, m.GetComponentsInChildren<Collider>().Length));
            foreach (Destructible d in FindObjectsByType<Destructible>(FindObjectsSortMode.None))
            {
                if (!d || d.m_destructibleType == DestructibleType.Tree || d.GetComponent<Piece>() != null || Vector3.Distance(d.transform.position, c) > r) continue;
                DropOnDestroyed drop = d.GetComponent<DropOnDestroyed>();
                // 0.93.0: an untouched deposit (copper, tin, silver...) is a whole rock that turns into the minable one on
                // the first hit and drops no ore itself: count what the rock it turns into holds.
                GameObject next = d.m_spawnWhenDestroyed;
                MineRock5 m5 = next ? next.GetComponent<MineRock5>() : null;
                MineRock m1 = next && m5 == null ? next.GetComponent<MineRock>() : null;
                if (m5 != null) Add(d, Mathf.Max(d.m_minToolTier, m5.m_minToolTier), m5.m_dropItems, Mathf.Max(1, next.GetComponentsInChildren<Collider>(true).Length));
                else if (m1 != null) Add(d, Mathf.Max(d.m_minToolTier, m1.m_minToolTier), m1.m_dropItems, Mathf.Max(1, next.GetComponentsInChildren<Collider>(true).Length));
                else if (drop != null) Add(d, d.m_minToolTier, drop.m_dropWhenDestroyed, 1f);
            }
            veins = veins.OrderBy(v => Vector3.Distance(v.Pos, c)).Take(40).ToList();
            // 0.86.0: a sunken crypt's entrance close by (its inside is built far overhead, so its scrap piles aren't counted above).
            bool crypt = false;
            foreach (Location l in FindObjectsByType<Location>(FindObjectsSortMode.None))
            {
                if (!l || !l.name.StartsWith("SunkenCrypt", StringComparison.OrdinalIgnoreCase)) continue;
                Vector3 d = l.transform.position - c;
                d.y = 0f;
                if (d.magnitude <= Mathf.Max(30f, l.m_exteriorRadius + 10f)) { crypt = true; break; }
            }
            if (crypt != m_nview.GetZDO().GetBool(Expedition.K_Crypt, false)) m_nview.GetZDO().Set(Expedition.K_Crypt, crypt);
            string text = Expedition.VeinsText(veins);
            if (text != m_nview.GetZDO().GetString(Expedition.K_Veins, "")) m_nview.GetZDO().Set(Expedition.K_Veins, text);
            Expedition.Notice(m_nview); // 0.96.3: what it found reaches the server's list now
        }

        private static string VeinKey(int prefab, Vector3 p) => $"{prefab}:{Mathf.RoundToInt(p.x)}:{Mathf.RoundToInt(p.z)}";

        public string GetHoverName() => "Work camp";
        public float GetHoverOffset() => 0f;

        public string GetHoverText()
        {
            if (!IsValid) return "Work camp";
            var sb = new StringBuilder("Work camp");
            ZDO z = m_nview.GetZDO();
            bool closed = z.GetBool(Expedition.K_Closed, false);
            var ores = new Dictionary<string, float>();
            int veins = 0;
            foreach (Expedition.Vein v in Expedition.ParseVeins(z.GetString(Expedition.K_Veins, "")))
            {
                veins++;
                foreach (KeyValuePair<string, float> kv in v.Ore) { ores.TryGetValue(kv.Key, out float had); ores[kv.Key] = had + kv.Value; }
            }
            sb.Append(closed ? "\n<color=orange>Closed: no expeditions come here</color>" : "\nOpen for your miners' expeditions");
            if (z.GetBool(Expedition.K_Crypt, false)) // 0.86.0
                sb.Append($"\nBy a sunken crypt: each miner brings back {VillagerConfig.ExpeditionCryptIron.Value:0} scrap iron, " +
                          $"with {Expedition.GuardsNeeded} guards in bronze armor or better along");
            sb.Append(veins == 0 ? "\nNo ore deposits seen within " + VillagerConfig.ExpeditionCampRadius.Value.ToString("0") + " m"
                : $"\n{veins} deposit{(veins == 1 ? "" : "s")}: " + string.Join(", ", ores.Select(kv => $"about {kv.Value:0} {UiKit.ItemName(kv.Key)}")));
            Expedition.Camp camp = Expedition.CampAt(transform.position);
            if (camp != null && camp.Miners > 0)
                sb.Append($"\n{camp.Miners} miner{(camp.Miners == 1 ? "" : "s")} here, the next back in {Mathf.CeilToInt(Mathf.Max(0f, camp.NextBack))} min");
            if (!Expedition.On) sb.Append("\n<color=orange>Expeditions are off (Expeditions in the config)</color>");
            sb.Append($"\n[<color=yellow><b>$KEY_Use</b></color>] {(closed ? "Open" : "Close")} the camp");
            return Localization.instance.Localize(sb.ToString());
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold || !IsValid || !(user is Player p)) return false;
            if (m_piece != null && m_piece.GetCreator() != 0L && m_piece.GetCreator() != p.GetPlayerID())
            {
                p.Message(MessageHud.MessageType.Center, "Only whoever built this camp can open or close it");
                return true;
            }
            if (!m_nview.IsOwner()) m_nview.ClaimOwnership();
            bool closed = !m_nview.GetZDO().GetBool(Expedition.K_Closed, false);
            m_nview.GetZDO().Set(Expedition.K_Closed, closed);
            p.Message(MessageHud.MessageType.Center, closed ? "The work camp is closed" : "The work camp is open for your miners");
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;
    }
}
