using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Villagers
{
    /// <summary>
    /// Every villager you've hired, wherever they are in the world, with pins on your map.
    ///
    /// Only the server has every villager (most are in areas nobody has loaded), so your game asks it for your list:
    /// every RosterSeconds. The server answers from the list of villagers it
    /// already keeps for deciding who runs them (and from the fallen villagers waiting to come back), so asking costs
    /// it almost nothing. Positions are where each villager was last saved, which is live for anyone near a player.
    /// Pins are made by this mod and not saved into your map: they come back each time the list does.
    /// </summary>
    internal static class Roster
    {
        public const string AskRpc = "VLG_RosterAsk";
        public const string ListRpc = "VLG_RosterList";

        internal class Entry
        {
            public string Name = "";
            public int Job, Mode, Level, Role; // Role, the combat role, for the pin's icon
            public Vector3 Pos, Home;
            public bool HasHome, Fallen;
            public int BackInSeconds;            // -1 while they wait to be raised
            public string Status = "";
            public long SpiritUser, SpiritId;    // the fallen's marker, for the Raise button
            public int RaiseCost;
            public ZDOID Id;                     // the villager, or the fallen's marker
            public bool Companion;               // marked (Party)
            public bool HasShifts;               // the two below were sent (not for the fallen)
            public ShiftRules.Slots Shifts;
            public Traits.T[] Traits = new Traits.T[0]; // for the shifts they refuse
            public bool Held;                    // stopped at a portal by what they carry
            public string Why = "";              // following but far off: the item a portal won't take, or "down"
            public bool Waiting => Fallen && BackInSeconds < 0;
        }

        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;
        private static List<Entry> s_list = new List<Entry>();
        private static float s_askAt;
        private static float s_lastAnswer = -1f;
        private static readonly List<Minimap.PinData> s_pins = new List<Minimap.PinData>();
        private static string s_pinKey = "";

        public static IReadOnlyList<Entry> List => s_list;
        /// <summary>Seconds since the server last answered, or -1 before it has.</summary>
        public static float Age => s_lastAnswer < 0f ? -1f : Time.time - s_lastAnswer;

        public static void Register()
        {
            ZRoutedRpc.instance.Register<long>(AskRpc, RPC_Ask);
            ZRoutedRpc.instance.Register<string>(ListRpc, RPC_List);
        }

        internal static void ResetWorld()
        {
            ClearPins();
            s_list = new List<Entry>();
            s_askAt = 0f;
            s_lastAnswer = -1f;
        }

        // ---------- your game ----------

        /// <summary>From Plugin.Update: asks for the list, for the pins, the windows and companions left behind.</summary>
        public static void Tick(Player p)
        {
            if (Time.time >= s_askAt) Ask(p);
        }

        /// <summary>Asks now (the list's Refresh button too).</summary>
        public static void Ask(Player p)
        {
            if (p == null || ZRoutedRpc.instance == null) return;
            s_askAt = Time.time + Mathf.Max(3f, VillagerConfig.RosterSeconds.Value);
            ZRoutedRpc.instance.InvokeRoutedRPC(Net.ServerUid, AskRpc, p.GetPlayerID());
        }

        /// <summary>Asks again in a moment (something on the list was just changed).</summary>
        public static void AskSoon(float seconds = 0.6f) => s_askAt = Mathf.Min(s_askAt, Time.time + seconds);

        /// <summary>One of your villagers on the list as it is now, or null.</summary>
        public static Entry Find(ZDOID id) => s_list.Find(e => e.Id == id);

        private static void RPC_List(long sender, string data)
        {
            if (sender != Net.ServerUid && !Net.IsServer) return;
            s_list = Parse(data);
            s_lastAnswer = Time.time;
            LeftBehind.Listed();
            UpdatePins();
        }

        // ---------- the server ----------

        private static void RPC_Ask(long sender, long playerId)
        {
            if (!Net.IsServer || ZDOMan.instance == null) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, ListRpc, Build(playerId));
        }

        private static string Build(long playerId)
        {
            var sb = new StringBuilder();
            List<ZDO> all = Ownership.AllVillagers ?? ZdoScan.All(VillagerPrefab.PrefabName);
            bool known = Players.TryFind(playerId, out Vector3 asker);
            foreach (ZDO z in all)
            {
                if (z == null || z.GetLong(Villager.K_Owner, 0L) != playerId) continue;
                if (ZDOMan.instance.GetZDO(z.m_uid) == null) continue; // gone since the last pass
                int mode = z.GetInt(Villager.K_Mode, 0);
                if (mode == (int)Villager.Mode.Wild) continue;
                Row(sb, z.GetString(Villager.K_Name, "Villager"), z.GetInt(Villager.K_Job, 0), mode,
                    Mathf.Max(1, z.GetInt(Leveling.K_Level, VillagerConfig.StartLevel.Value)), z.GetPosition(),
                    z.GetBool(Villager.K_HasHome, false), z.GetVec3(Villager.K_Home, Vector3.zero), false, 0, z.GetString(Villager.K_Status, ""),
                    z.GetInt(CombatRole.K_Role, 0), ZDOID.None, 0, z.m_uid, Party.Marked(z), z, WhyBehind(z, mode, known, asker));
            }
            List<ZDO> spirits = Respawner.Spirits;
            if (spirits != null && ZNet.instance != null)
            {
                double now = ZNet.instance.GetTimeSeconds();
                foreach (ZDO z in spirits)
                {
                    if (z == null || ZDOMan.instance.GetZDO(z.m_uid) == null) continue;
                    DeathRecord rec = DeathRecord.Parse(z.GetString(Respawner.K_Record, ""));
                    if (rec == null || rec.OwnerId != playerId) continue;
                    int left = (int)Math.Max(0.0, z.GetLong(Respawner.K_Due, 0L) - now);
                    if (z.GetBool(Respawner.K_Wait, false)) left = z.GetBool(Respawner.K_Raised, false) ? 0 : -1;
                    int level = Leveling.Unpack(rec.Job);
                    if (!Respawner.HomeStands(rec)) rec.HasHome = false; // their stone is gone: raised at any other
                    Row(sb, rec.Name, rec.MainJob, (int)(rec.HasHome ? Villager.Mode.Work : Villager.Mode.Follow), Mathf.Max(1, level),
                        z.GetPosition(), rec.HasHome, rec.Home, true, left, "", 0, z.m_uid, Respawner.Cost, z.m_uid, Party.Marked(rec));
                }
            }
            return sb.ToString();
        }

        /// <summary>For one who follows but isn't near: what keeps them.</summary>
        private static string WhyBehind(ZDO z, int mode, bool known, Vector3 asker)
        {
            if (mode != (int)Villager.Mode.Follow && !LeftBehind.IsHeld(z)) return "";
            if (z.GetLong(KnockOut.K_DownAt, 0L) != 0L) return LeftBehind.Down;
            if (!known || !LeftBehind.PortalRule(z.GetPosition(), asker)) return "";
            return Party.Blocked(z, ZDOMan.instance.GetZDO(ZdoLinks.Get(z, Villager.K_Pack))) ?? "";
        }

        private static void Row(StringBuilder sb, string name, int job, int mode, int level, Vector3 pos, bool hasHome, Vector3 home,
            bool fallen, int backIn, string status, int role, ZDOID spirit, int cost, ZDOID id, bool companion, ZDO living = null, string why = "")
        {
            sb.Append(Clean(name)).Append('|').Append(job.ToString(CI)).Append('|').Append(mode.ToString(CI)).Append('|')
              .Append(level.ToString(CI)).Append('|').Append(V(pos)).Append('|').Append(hasHome ? "1" : "0").Append('|').Append(V(home))
              .Append('|').Append(fallen ? "1" : "0").Append('|').Append(backIn.ToString(CI)).Append('|').Append(Clean(status)).Append('|').Append(role.ToString(CI))
              .Append('|').Append(spirit.UserID.ToString(CI)).Append('|').Append(((long)spirit.ID).ToString(CI)).Append('|').Append(cost.ToString(CI))
              .Append('|').Append(id.UserID.ToString(CI)).Append('|').Append(((long)id.ID).ToString(CI)).Append('|').Append(companion ? "1" : "0");
            if (living != null)
            {
                ShiftRules.Slots s = Villager.ShiftsOf(living);
                sb.Append('|').Append(string.Join(",", new[] { s.Day, s.Evening, s.Night, s.Help }.Select(n => n.ToString(CI)).ToArray()))
                  .Append('|').Append(string.Join(",", Traits.Of(living).Select(t => ((int)t).ToString(CI)).ToArray()))
                  .Append('|').Append(LeftBehind.IsHeld(living) ? "1" : "0").Append('|').Append(Clean(why));
            }
            sb.Append('\n');
        }

        private static List<Entry> Parse(string data)
        {
            var list = new List<Entry>();
            foreach (string line in (data ?? "").Split('\n'))
            {
                string[] f = line.Split('|');
                if (f.Length < 17) continue;
                try
                {
                    var e = new Entry
                    {
                        Name = f[0],
                        Job = int.Parse(f[1], CI),
                        Mode = int.Parse(f[2], CI),
                        Level = int.Parse(f[3], CI),
                        Pos = PV(f[4]),
                        HasHome = f[5] == "1",
                        Home = PV(f[6]),
                        Fallen = f[7] == "1",
                        BackInSeconds = int.Parse(f[8], CI),
                        Status = f[9],
                        Role = int.Parse(f[10], CI),
                        SpiritUser = long.Parse(f[11], CI),
                        SpiritId = long.Parse(f[12], CI),
                        RaiseCost = int.Parse(f[13], CI),
                        Id = new ZDOID(long.Parse(f[14], CI), (uint)long.Parse(f[15], CI)),
                        Companion = f[16] == "1",
                    };
                    if (f.Length >= 19)
                    {
                        int[] s = f[17].Split(',').Select(n => int.Parse(n, CI)).ToArray();
                        e.Shifts = new ShiftRules.Slots { Day = s[0], Evening = s[1], Night = s[2], Help = s[3] };
                        e.Traits = f[18].Split(',').Where(n => n.Length > 0).Select(n => (Traits.T)int.Parse(n, CI)).ToArray();
                        e.HasShifts = true;
                        if (f.Length >= 21) { e.Held = f[19] == "1"; e.Why = f[20]; }
                    }
                    list.Add(e);
                }
                catch { }
            }
            return list.OrderBy(e => e.Fallen).ThenBy(e => e.Name).ToList();
        }

        private static string Clean(string s) => (s ?? "").Replace("|", "").Replace("\n", " ");
        private static string V(Vector3 v) => $"{v.x.ToString("0.0", CI)},{v.y.ToString("0.0", CI)},{v.z.ToString("0.0", CI)}";

        private static Vector3 PV(string s)
        {
            string[] p = s.Split(',');
            return p.Length < 3 ? Vector3.zero : new Vector3(float.Parse(p[0], CI), float.Parse(p[1], CI), float.Parse(p[2], CI));
        }

        // ---------- words ----------

        public static string JobOrMode(Entry e)
        {
            if (e.Fallen) return "fallen";
            if (e.Held) return "left behind";
            switch ((Villager.Mode)e.Mode)
            {
                case Villager.Mode.Follow: return "following";
                case Villager.Mode.Wait: return "waiting";
                case Villager.Mode.Work: return Villager.JobName((Villager.JobType)Mathf.Clamp(e.Job, 0, Villager.JobCount - 1));
                default: return "wandering";
            }
        }

        public static string BackIn(Entry e)
        {
            if (!e.Fallen) return "";
            if (e.Waiting) return "waiting to be raised";
            int m = Mathf.CeilToInt(e.BackInSeconds / 60f);
            return m <= 0 ? "back when someone is near" : $"back in about {m} min";
        }

        /// <summary>"120 m north-east" from you.</summary>
        public static string Where(Entry e, Vector3 from)
        {
            Vector3 d = e.Pos - from;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist < 15f) return "next to you";
            string[] dirs = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            float ang = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            if (ang < 0f) ang += 360f;
            string dir = dirs[Mathf.RoundToInt(ang / 45f) % 8];
            return dist >= 1000f ? $"{dist / 1000f:0.0} km {dir}" : $"{dist:0} m {dir}";
        }

        // ---------- map pins ----------

        private static void UpdatePins()
        {
            if (Minimap.instance == null) { ClearPins(); return; }
            // one left behind is on the map whatever MapPins says
            Player me = Player.m_localPlayer;
            var left = new HashSet<ZDOID>(s_list.Where(e => LeftBehind.Behind(e, me)).Select(e => e.Id));
            List<Entry> shown = VillagerConfig.MapPins.Value ? s_list : s_list.Where(e => left.Contains(e.Id)).ToList();
            if (shown.Count == 0) { ClearPins(); return; }
            // Only rebuild when something that shows changed (pins don't move on their own, so small moves are skipped).
            string key = string.Join(";", shown.Select(e => $"{left.Contains(e.Id)}{e.Name}{e.Job}{e.Mode}{e.Role}{e.Fallen}{Mathf.RoundToInt(e.Pos.x / 4f)},{Mathf.RoundToInt(e.Pos.z / 4f)}{BackIn(e)}"));
            if (key == s_pinKey && s_pins.Count > 0) return;
            ClearPins();
            s_pinKey = key;
            int icon = Mathf.Clamp(VillagerConfig.PinIcon.Value, 0, 4);
            // The enum runs Icon0, Icon1, Icon2, Icon3, Death, Bed, Icon4, so the fifth icon is named, not counted.
            Minimap.PinType type = icon == 4 ? Minimap.PinType.Icon4 : (Minimap.PinType)icon;
            foreach (Entry e in shown)
            {
                string label = e.Fallen ? $"{e.Name} (fallen, {BackIn(e)})" : $"{e.Name} ({JobOrMode(e)})";
                try
                {
                    // the job's or combat role's icon (the pin's picture is made from this on the map's next update).
                    Sprite look = VillagerConfig.PinJobIcons.Value && !e.Fallen ? VillagerIcons.For(e.Mode, e.Job, e.Role) : null;
                    if (look != null) label = e.Name; // the icon says the role; just the name
                    if (left.Contains(e.Id)) label = LeftBehind.Yellow($"{e.Name} (left behind)");
                    Minimap.PinData pin = Minimap.instance.AddPin(e.Pos, type, label, false, false);
                    if (look != null && pin != null) pin.m_icon = look;
                    s_pins.Add(pin);
                }
                catch (Exception ex) { VLog.Once("roster-pin", "Couldn't add a villager pin to the map: " + ex.Message); return; }
            }
        }

        public static void ClearPins()
        {
            if (s_pins.Count == 0) return;
            if (Minimap.instance != null)
                foreach (Minimap.PinData pin in s_pins)
                {
                    try { Minimap.instance.RemovePin(pin); }
                    catch { }
                }
            s_pins.Clear();
            s_pinKey = "";
        }

        /// <summary>Opens the big map on a point (the list's Map button).</summary>
        public static void ShowOnMap(Vector3 pos)
        {
            if (Minimap.instance == null) return;
            try
            {
                var m = AccessTools.Method(typeof(Minimap), "ShowPointOnMap");
                if (m != null) { m.Invoke(Minimap.instance, new object[] { pos }); return; }
            }
            catch (Exception e) { VLog.Once("roster-map", "Couldn't centre the map on a villager: " + e.Message); }
            try { Minimap.instance.SetMapMode(Minimap.MapMode.Large); }
            catch { }
        }
    }

    /// <summary>
    /// The villager list window (RosterKey, O by default, or the panel's "All my villagers" button).
    /// One row per villager you've hired: name, level, job or what they're doing, how far and which way from you,
    /// and a Map button. Fallen villagers show when they'll be back.
    /// </summary>
    internal class RosterWindow : UiWindow<RosterWindow>
    {
        private const float W = 900f, H = 640f, Pad = 30f;

        private RectTransform m_content;
        private Text m_title;
        private float m_refreshAt;
        private int m_shownCount = -1;
        private float m_shownAge = -2f;

        public static void Toggle(Player p)
        {
            if (IsOpen) { Close(); return; }
            if (Show("VLG_RosterWindow", W, H, "villager list", null) != null) Roster.Ask(p);
        }

        protected override bool ClosesWithInventory => false;

        protected override void Build()
        {
            Transform t = transform;
            m_title = UiKit.Title(t, "Your villagers", Pad, 20f, 600f);
            m_title.color = UiKit.Orange;
            // how many and how fresh the list is are on the title's hover; Esc closes it.
            UiKit.IconBtn(t, "Wishbone|YagluthDrop", "Refresh", W - Pad - 52f, 20f, 52f, 44f, () => Roster.Ask(Player.m_localPlayer), "Ask again where everyone is");
            m_content = UiKit.ScrollArea(t, Pad, 76f, W - 2f * Pad, H - 76f - 24f, out _);
        }

        protected override void Tick(Player p)
        {
            if (Time.time < m_refreshAt) return;
            m_refreshAt = Time.time + 1f;
            float age = Roster.Age;
            if (Roster.List.Count != m_shownCount || (age >= 0f && age < m_shownAge) || m_shownAge == -2f) Fill(p);
            m_shownAge = age;
            UiKit.Tip(m_title, "Your villagers\n" + (age < 0f ? "Asking the server..." : $"{Roster.List.Count} villager{(Roster.List.Count == 1 ? "" : "s")}, updated {age:0} s ago"));
        }

        private void Fill(Player p)
        {
            for (int i = m_content.childCount - 1; i >= 0; i--) Destroy(m_content.GetChild(i).gameObject);
            m_shownCount = Roster.List.Count;
            float rowW = W - 2f * Pad - 18f;
            const float rowH = 64f, gap = 5f;
            int row = 0;
            if (Roster.List.Count == 0)
            {
                Text none = UiKit.Label(m_content, Roster.Age < 0f ? "" : "You haven't hired anyone yet.", 10f, 10f, rowW - 20f, 30f);
                none.color = UiKit.Dim;
            }
            foreach (Roster.Entry e in Roster.List)
            {
                Transform r = UiKit.Group(m_content, 0f, row * (rowH + gap), rowW, rowH);
                UiKit.Inset(r, 0f, 0f, rowW, rowH, 0.38f);
                // their job's icon in an item slot (level in its corner), the name and where they are; what
                // they're doing is on the slot's hover.
                GameSlot slot = GameSlot.Make(r, 6f, 4f, 56f);
                slot.SetItem(VillagerIcons.For(e.Mode, e.Job, e.Role), "", Leveling.On ? e.Level.ToString() : "", -1f, Color.white);
                slot.Dim(e.Fallen);
                string lvl = Leveling.On ? $"Level {e.Level}, " : "";
                string doing = lvl + Roster.JobOrMode(e) + (e.Fallen ? ", " + Roster.BackIn(e) : "");
                string status = e.Fallen ? "" : (e.Status.Length > 0 ? e.Status : (e.HasHome ? "Lives at a settlement" : "No settlement"));
                slot.Tip(e.Name, char.ToUpperInvariant(doing[0]) + doing.Substring(1) + (status.Length > 0 ? "\n" + status : ""));
                Text name = UiKit.Label(r, $"<b>{e.Name}</b>", 74f, 18f, 300f, 28f, 19);
                name.color = e.Fallen ? UiKit.Red : UiKit.Orange;
                Text where = UiKit.Label(r, Roster.Where(e, p.transform.position), 380f, 20f, 260f, 24f, UiKit.SizeSmall);
                where.color = UiKit.Beige;
                PartyUi.Make(r, e, rowW - 168f, 8f, 48f); // your companion, or not
                Vector3 pos = e.Pos;
                // a map-table picture, named on hover.
                UiKit.IconBtn(r, "piece:piece_cartographytable|Wishbone", "Map", rowW - 58f, 12f, 46f, 38f, () => { Close(); Roster.ShowOnMap(pos); }, "Show where they are on the map");
                if (!e.Fallen) // their villager panel, when they're loaded near you
                {
                    string who = e.Name;
                    UiKit.IconBtn(r, VillagerIcons.TabVillagers, "Open", rowW - 110f, 12f, 46f, 38f, () =>
                    {
                        Player me = Player.m_localPlayer;
                        Villager v = Villager.Instances.Where(x => x && x.IsValid && x.IsMine(me) && (x.VName == who || x.FullName == who))
                            .OrderBy(x => Vector3.Distance(x.transform.position, pos)).FirstOrDefault();
                        if (v == null) { me?.Message(MessageHud.MessageType.Center, $"{who} is too far away to open their panel; Map shows where they are"); return; }
                        SettlementPanel.OpenVillager(v);
                    }, "Open their panel");
                }
                row++;
            }
            UiKit.SetContentHeight(m_content, Mathf.Max(1, row) * (rowH + gap));
        }
    }
}
