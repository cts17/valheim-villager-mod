using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Part of the Apothecary's work: once a day, in daylight, a walk through the land just outside the settlement, each day
    /// another way. Berries and herbs, ore and dangers they come past are marked on their owner's map (RPC_Found), a few a day.
    /// They only go where the land is loaded, so somebody has to be about. A mark the player takes off stays off.
    /// </summary>
    internal class Scouting : VillagerJob
    {
        internal Scouting(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Apothecary;
        public override void Tick(float dt) => Scout(dt);

        private static readonly int K_Day = "vlg_scout_day".GetStableHashCode();
        private const string Rpc = "VLG_Scouted", Book = "vlg_scouted";
        private const float Sees = 25f;

        private readonly Queue<Vector3> m_way = new Queue<Vector3>();
        private readonly List<ScoutRules.Find> m_seen = new List<ScoutRules.Find>();
        private readonly HashSet<ZDOID> m_counted = new HashSet<ZDOID>(); // what they've seen from another spot already
        private Vector3 m_to;
        private bool m_out;
        private float m_planAt, m_lookAt, m_walkedAt;

        /// <summary>One step of the day's walk. False when it's done, or can't be done now.</summary>
        internal bool Scout(float dt)
        {
            if (!m_out)
            {
                if (Time.time < m_planAt) return false;
                m_planAt = Time.time + 30f;
                if (!Plan()) return false;
            }
            if (V.m_humanoid.GetHealthPercentage() < 0.5f) { Report(); return false; } // home to heal
            if (Time.time >= m_lookAt && TakeSearch())
            {
                m_lookAt = Time.time + 4f;
                Look();
            }
            if (Time.time - m_walkedAt > 2f) NewTrip(); // somebody hurt or a fight came between
            m_walkedAt = Time.time;
            V.SetStatus("scouting nearby");
            if (GoTo(null, m_to, 4f, dt, false) == Go.Moving) return true;
            // there, or there's no way there: on to the next
            NewTrip();
            if (m_way.Count == 0) { Report(); return false; }
            m_to = m_way.Dequeue();
            return true;
        }

        private bool Plan()
        {
            if (!VillagerConfig.ApothecaryScouts.Value || Game.m_noMap || EnvMan.instance == null || ZoneSystem.instance == null || !V.HasHome) return false;
            if (V.Part != ShiftRules.Part.Day || !EnvMan.IsDay() || V.m_humanoid.GetHealthPercentage() < 0.8f) return false;
            int day = EnvMan.instance.GetDay();
            if (V.Zdo.GetInt(K_Day, -1) == day) return false;
            m_way.Clear();
            float heading = ScoutRules.Heading(day, Mathf.RoundToInt(V.Center.x + V.Center.z)), far = V.Radius + Mathf.Max(10f, VillagerConfig.ScoutReach.Value);
            // that way if it can be walked, else the nearest way round that can
            for (int i = 0; i < 6 && m_way.Count < 2; i++)
            {
                m_way.Clear();
                float mid = heading + 60f * i;
                foreach (float turn in new[] { -25f, 0f, 25f })
                    if (Ground(V.Center + Quaternion.Euler(0f, mid + turn, 0f) * Vector3.forward * (turn == 0f ? far : (V.Radius + far) * 0.5f), out Vector3 at)) m_way.Enqueue(at);
            }
            if (m_way.Count < 2) return false; // the land isn't loaded, or it's all sea
            V.Zdo.Set(K_Day, day);
            m_seen.Clear();
            m_counted.Clear();
            m_to = m_way.Dequeue();
            m_out = true;
            NewTrip();
            return true;
        }

        private static bool Ground(Vector3 p, out Vector3 at)
        {
            at = p;
            if (!Net.AreaLoaded(p, 5f) || !ZoneSystem.instance.GetGroundHeight(p, out float y) || y < ZoneSystem.instance.m_waterLevel + 0.5f) return false;
            at.y = y;
            return !Lava.At(at);
        }

        // ---------- what they see ----------

        private void Look()
        {
            Vector3 me = V.transform.position;
            foreach (Collider c in Scan.Around(me, Sees))
            {
                if (!c) continue;
                ZNetView nv = c.GetComponentInParent<ZNetView>();
                if (nv == null || !nv.IsValid() || Inside(nv.transform.position) || !m_counted.Add(nv.GetZDO().m_uid)) continue;
                if (nv.GetComponent<Piece>() != null) continue; // somebody built or planted it
                Vector3 p = nv.transform.position;
                if (nv.TryGetComponent(out Pickable pick)) { if (Grows(pick)) Add(ScoutRules.Plant, pick.m_itemPrefab.GetComponent<ItemDrop>().m_itemData.m_shared.m_name, p); }
                else if (nv.TryGetComponent(out SpawnArea nest)) { m_seen.Add(new ScoutRules.Find { Kind = ScoutRules.Danger, Name = NestName(nest), Count = 3, X = p.x, Y = p.y, Z = p.z }); }
                else if (OreOf(nv) is string ore) Add(ScoutRules.Ore, ore, c.bounds.center);
            }
            // a pack of something by day has its home there
            foreach (Nearby.Entry e in Nearby.All)
            {
                if (e.C == null || e.Player || e.Villager || e.C.IsTamed() || e.C.GetHealth() <= 0f || Geo.FlatDist(e.Pos, me) > Sees + 10f || Inside(e.Pos)) continue;
                if (!BaseAI.IsEnemy(V.m_humanoid, e.C) || e.C.m_nview == null || !e.C.m_nview.IsValid() || !m_counted.Add(e.C.m_nview.GetZDO().m_uid)) continue;
                Add(ScoutRules.Danger, e.C.m_name, e.Pos);
            }
        }

        private bool Inside(Vector3 p) => Geo.FlatDist(p, V.Center) <= V.Radius;
        private void Add(int kind, string name, Vector3 p) => ScoutRules.Add(m_seen, kind, name, p.x, p.y, p.z);

        /// <summary>Food or a herb that grows back.</summary>
        private static bool Grows(Pickable p)
        {
            ItemDrop d = p.m_itemPrefab != null ? p.m_itemPrefab.GetComponent<ItemDrop>() : null;
            if (d == null || p.m_respawnTimeMinutes <= 0f) return false;
            return d.m_itemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Consumable || d.name == "Thistle" || d.name == "Dandelion" || d.name == "Fiddleheadfern";
        }

        private static string NestName(SpawnArea nest)
        {
            HoverText h = nest.GetComponent<HoverText>();
            if (h != null && !string.IsNullOrEmpty(h.m_text)) return h.m_text;
            SpawnArea.SpawnData first = nest.m_prefabs.FirstOrDefault(s => s.m_prefab != null);
            Character c = first != null ? first.m_prefab.GetComponent<Character>() : null;
            return c != null ? c.m_name : "$hud_danger";
        }

        private static readonly Dictionary<int, string> s_ores = new Dictionary<int, string>();

        private static bool WorthTelling(string ore) => Expedition.IsOre(ore) && ore != "SilverOre" && ore != "BlackMarble" && ore != "Grausten";

        /// <summary>The ore this rock gives, by its name, or null. Silver stays hidden: that takes a Wishbone. Building stone isn't ore.</summary>
        private static string OreOf(ZNetView nv)
        {
            int kind = nv.GetZDO().GetPrefab();
            if (s_ores.TryGetValue(kind, out string ore)) return ore;
            Component rock = nv.GetComponent<MineRock5>() ?? (Component)nv.GetComponent<MineRock>() ?? nv.GetComponent<Destructible>();
            DropTable t = rock != null ? DropsOf(rock) : null;
            if (t != null && t.m_drops != null)
                foreach (DropTable.DropData d in t.m_drops)
                    if (d.m_item != null && WorthTelling(d.m_item.name) && d.m_item.GetComponent<ItemDrop>() is ItemDrop item) { ore = item.m_itemData.m_shared.m_name; break; }
            // a whole deposit only turns into ore once it's hit: what it turns into says
            if (ore == null && rock is Destructible whole && whole.m_spawnWhenDestroyed != null && whole.m_spawnWhenDestroyed.GetComponent<MineRock5>() is MineRock5 r5 && DropsOf(r5) is DropTable t5 && t5.m_drops != null)
                foreach (DropTable.DropData d in t5.m_drops)
                    if (d.m_item != null && WorthTelling(d.m_item.name) && d.m_item.GetComponent<ItemDrop>() is ItemDrop item) { ore = item.m_itemData.m_shared.m_name; break; }
            return s_ores[kind] = ore;
        }

        // ---------- telling the player ----------

        private void Report()
        {
            m_out = false;
            m_way.Clear();
            List<ScoutRules.Find> best = ScoutRules.Best(m_seen);
            m_seen.Clear();
            m_counted.Clear();
            if (best.Count == 0 || ZRoutedRpc.instance == null) return;
            var pkg = new ZPackage();
            pkg.Write(V.OwnerId);
            pkg.Write(V.VName);
            pkg.Write(Mathf.Min(best.Count, 40));
            foreach (ScoutRules.Find f in best.Take(40))
            {
                pkg.Write(f.Kind);
                pkg.Write(f.Name);
                pkg.Write(new Vector3(f.X, f.Y, f.Z));
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, Rpc, pkg);
            WorkLog.Add(V, "#scouted", 1);
            Leveling.Work(V, 5f);
        }

        internal static void Register() => ZRoutedRpc.instance.Register<ZPackage>(Rpc, RPC_Found);

        /// <summary>On the owner's game: new marks on the map, MarksPerDay at most. What's marked there already is left as it is.</summary>
        private static void RPC_Found(long sender, ZPackage pkg)
        {
            Player p = Player.m_localPlayer;
            Minimap map = Minimap.instance;
            if (p == null || map == null || Game.m_noMap || pkg.ReadLong() != p.GetPlayerID()) return;
            string who = pkg.ReadString();
            int n = Mathf.Min(pkg.ReadInt(), 40);
            p.m_customData.TryGetValue(Book, out string book);
            var told = new List<string>();
            for (int i = 0; i < n && told.Count < VillagerConfig.ScoutMarks.Value; i++)
            {
                int kind = pkg.ReadInt();
                string name = pkg.ReadString();
                Vector3 at = pkg.ReadVector3();
                var f = new ScoutRules.Find { Kind = kind, Name = name, X = at.x, Y = at.y, Z = at.z };
                if (ScoutRules.Shown(book, f)) continue;
                book = ScoutRules.Show(book, f);
                if (map.m_pins.Any(x => x.m_save && Utils.DistanceXZ(x.m_pos, at) < 12f)) continue; // they've marked this spot themselves
                string says = (kind == ScoutRules.Danger ? "Danger: " : "") + Loc.Of(name);
                map.AddPin(at, kind == ScoutRules.Danger ? Minimap.PinType.Icon0 : kind == ScoutRules.Ore ? Minimap.PinType.Icon2 : Minimap.PinType.Icon3, says, true, false);
                told.Add(says);
            }
            p.m_customData[Book] = book ?? "";
            if (told.Count > 0) p.Message(MessageHud.MessageType.TopLeft, $"{who} marked on your map: {string.Join(", ", told.Distinct().ToArray())}");
        }

        public override void Leave()
        {
            if (m_out) Report();
            base.Leave();
        }
    }
}
